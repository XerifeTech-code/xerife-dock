using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Path = System.IO.Path;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace XerifeDock
{
    public class DockItem
    {
        public string Kind = "app"; // start | app | stack | trash | sep
        public string Name = "", Target = "", IconName;
        public bool Pinned, Live, Attention, LaunchPending;
        public string MatchExe, MatchAumid, Key;
        public List<IntPtr> Windows = new List<IntPtr>();
        public FrameworkElement Vis;
        public Ellipse Dot, Badge;
        public double Scale = 1, Appear = 0, TargetAppear = 1, U, Len;
        public DateTime BounceStart = DateTime.MinValue;
        public double BounceEnd;
        public int LaunchWinCount;
        public string FolderColor, Symbol;   // pilhas: cor e símbolo da pasta (macOS Tahoe)
        public bool IsSep { get { return Kind == "sep"; } }
    }

    /// <summary>
    /// O dock. Coordenadas internas: "u" = ao longo do dock, "v" = distância a partir da borda da tela.
    /// Assim o mesmo código serve para dock embaixo, à esquerda ou à direita.
    /// </summary>
    public class DockController
    {
        public const string Channel = "https://www.youtube.com/@xerifetech";
        public const uint MsgLaunchpad = 0x8000 + 21, MsgSpotlight = 0x8000 + 22, MsgSettings = 0x8000 + 23, MsgMission = 0x8000 + 24, MsgNotif = 0x8000 + 25, MsgTray = 0x8000 + 26, MsgClip = 0x8000 + 27, MsgCC = 0x8000 + 28, MsgSaver = 0x8000 + 29;
        public static DockController Instance;

        public Settings St { get { return st; } }
        Settings st;
        Window win;
        GlassWindow pill;
        Canvas canvas;
        Rectangle hit;
        Border pillBg, label;
        TextBlock labelText;

        readonly List<DockItem> pinned = new List<DockItem>(), stacks = new List<DockItem>();
        List<DockItem> extras = new List<DockItem>();
        List<DockItem> all = new List<DockItem>();
        DockItem start, trash, sep1, sep2;

        RECT mon, work;
        AppBar appBar;
        int edge;                 // 0 baixo, 1 esquerda, 2 direita
        double dpi = 1, AL, AC;   // AL = comprimento ao longo do dock, AC = espessura da janela
        int winTopPx, winLeftPx, lastEdgePx = int.MinValue, lastAcPx;
        IntPtr pillHwnd, winHwnd;
        bool hovering, animating, light, fullscreenHidden, menuOpen, suppressClick;
        double mouseU, mouseV, anchorU = -1;
        DockItem pressItem; Point pressPt; bool dragging;
        int lastPx = int.MinValue, lastPy, lastPw, lastPh;
        DispatcherTimer scanTimer, holdTimer;
        uint shellMsg;
        bool trashFull;
        readonly uint ownPid = (uint)Process.GetCurrentProcess().Id;

        WindowFx fx;
        Hotkeys hotkeys;
        public string HotkeyStatus = "";
        readonly List<MenuBar> menuBars = new List<MenuBar>();
        readonly List<DockItem> recents = new List<DockItem>();   // apps usados há pouco (não fixados e já fechados)
        DesktopWidgets widgets;
        StageManager stage;
        int monitorCount = 1;
        Launchpad launchpad;
        Spotlight spotlight;
        StackPopup stackPopup;
        StackFan stackFan;
        Expose expose;
        SettingsWindow settingsWin;

        double fit = 1;   // encolhe os ícones quando não cabem na tela (como no macOS)
        double uiScale = 1;   // escala automática pela resolução × escala manual
        public double UiScale { get { return uiScale; } }
        double S { get { return Math.Round(st.IconSize * uiScale * fit); } }
        double M { get { return st.Magnify ? Math.Round(S * st.MagnifyPct / 100.0) : S; } }
        double Pad { get { return Math.Round(S * 0.16 * st.PadPct / 100.0); } }
        double Gap { get { return Math.Round(S * 0.09 * st.GapPct / 100.0); } }
        double SepW { get { return Math.Round(S * 0.24 * Math.Max(0.5, st.GapPct / 100.0)); } }
        double Margin { get { return Math.Round(st.EdgeMargin * uiScale); } }
        double PillH { get { return S + 2 * Pad; } }
        double IconV { get { return Margin + Pad; } }    // borda do ícone mais perto da tela

        // ───────────────────────── inicialização ─────────────────────────
        public void Start()
        {
            Instance = this;
            if (SafetyState.Read().Count > 0) SafetyState.RestoreAll();   // sobras de um travamento anterior
            SafetyState.StartWatchdog();

            st = Settings.Load();
            try { Theme.LoadFont(st.UiFontName); } catch (Exception ex) { Program.Log("Fonte: " + ex.Message); }
            Theme.St = st;
            IconStyle.UseDrawn = st.DrawnIcons;
            IconLook.Mode = st.IconLook;
            FocusMode.St = st;
            WindowTiler.Margin = st.SnapMargins ? 14 : 0;
            light = Theme.Light;
            edge = EdgeOf(st.Position);
            appBar = new AppBar(AppBarEdge());
            PickMonitor();
            appBar.PositionChanged += delegate { win.Dispatcher.BeginInvoke(new Action(() => Reposition())); };

            start = new DockItem { Kind = "start", Name = "Launchpad", Key = "::start", Pinned = true, Appear = 1 };
            start.Vis = MakeImage(IconLook.Apply(DrawnIcons.Launchpad(IconStyle.Px)));
            trash = new DockItem { Kind = "trash", Name = "Lixeira", Target = "shell:RecycleBinFolder", IconName = "shell:RecycleBinFolder", Key = "::trash", Pinned = true, Appear = 1 };
            trashFull = Native.RecycleBinHasItems();
            trash.Vis = MakeImage(TrashIcon());
            sep1 = new DockItem { Kind = "sep", Key = "::sep1", Appear = 0 };
            sep2 = new DockItem { Kind = "sep", Key = "::sep2", Appear = 1 };

            var saved = Settings.LoadPinned();
            bool first = saved == null;
            foreach (var p in saved ?? Settings.DefaultPinned()) { var it = MakeAppItem(p[0], p[1], true); it.Appear = 1; pinned.Add(it); }
            if (first) Settings.SavePinned(pinned);
            foreach (var s in Settings.LoadStacks()) { var it = MakeStackItem(s[0], s[1], s.Length > 2 ? s[2] : null, s.Length > 3 ? s[3] : null); it.Appear = 1; stacks.Add(it); }
            if (st.RecentApps) LoadRecents();

            Sounds.Enabled = () => st.Sounds;
            if (st.MediaControl) Media.Start();
            ClipboardHistory.Enabled = () => st.ClipboardHistory;
            try { ClipboardHistory.Start(); } catch (Exception ex) { Program.Log("Área de transferência: " + ex.Message); }

            BuildWindows();
            ApplyTheme();
            ApplyTaskbarMode();
            if (st.ShowMenuBar) StartMenuBar();
            Rebuild();
            try { widgets = new DesktopWidgets(st); widgets.Apply(mon, dpi, uiScale); } catch (Exception ex) { Program.Log("Widgets: " + ex); }
            try { stage = new StageManager(); stage.Apply(st.StageManager); } catch (Exception ex) { Program.Log("Stage Manager: " + ex); stage = null; }
            Scan();

            scanTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            scanTimer.Tick += delegate
            {
                Scan();
                // leveza: com o PC parado (ninguém mexendo), confere as janelas com menos frequência
                var want = TimeSpan.FromMilliseconds(ScreenSaver.IdleSeconds() > 30 ? 3000 : 900);
                if (scanTimer.Interval != want) scanTimer.Interval = want;
            };
            scanTimer.Start();

            var lockTimer = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(40) };   // trava: se o Windows reexibir a barra, some de novo na hora
            lockTimer.Tick += delegate
            {
                if (st.HideTaskbar && !Peeking()) Taskbar.KeepHidden();
                // barra do Windows à mostra: não precisa vigiar 25 vezes por segundo
                var want = TimeSpan.FromMilliseconds(st.HideTaskbar ? 40 : 1000);
                if (lockTimer.Interval != want) lockTimer.Interval = want;
            };
            lockTimer.Start();

            var hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            POINT lastMouse = new POINT(); int still = 0;
            hideTimer.Tick += delegate
            {
                AutoHideTick(); HotCornerTick(); FollowMouseTick();
                // mouse parado há uns segundos: confere 4x por segundo em vez de 20 (volta na hora que mexer)
                POINT m; Native.GetCursorPos(out m);
                if (m.X == lastMouse.X && m.Y == lastMouse.Y) still++; else { still = 0; lastMouse = m; }
                var want = TimeSpan.FromMilliseconds(still > 60 && !animating ? 250 : 50);
                if (hideTimer.Interval != want) hideTimer.Interval = want;
            };
            hideTimer.Start();

            // ícones vivos (relógio, calendário) e lixeira cheia/vazia
            var liveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            liveTimer.Tick += delegate { RefreshLiveIcons(); BatteryWatch(); if (!WallpaperPack.Shuffle(st) && st.WallpaperMode == "horario") WallpaperPack.Apply(st); };

            // notificações, Foco, atividades ao vivo, encaixe de janelas, menu da mesa e protetor de tela
            try { Notifications.Start(st, win.Dispatcher); FocusMode.ApplyWindows(); LiveActivities.Start(); } catch (Exception ex) { Program.Log("Avisos: " + ex); }
            Snap.Enabled = () => st.SnapDrag;
            try { Snap.Start(); } catch (Exception ex) { Program.Log("Encaixe: " + ex); }
            DesktopMenu.Enabled = () => st.DesktopMenu;
            try { if (st.DesktopMenu) DesktopMenu.Start(win.Dispatcher); } catch (Exception ex) { Program.Log("Menu da mesa: " + ex); }
            var idleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            idleTimer.Tick += delegate
            {
                if (st.ScreenSaverMin <= 0 || ScreenSaver.Showing || fullscreenHidden) return;
                var m = Media.Current;
                if (m != null && m.Has && m.Playing) return;   // vídeo ou música tocando
                if (ScreenSaver.IdleSeconds() >= st.ScreenSaverMin * 60) ScreenSaver.Show();
            };
            idleTimer.Start();
            if (Program.TestMode && Environment.GetEnvironmentVariable("XDOCK_DEMO") == "1")
            {
                var demo = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                demo.Tick += delegate
                {
                    demo.Stop();
                    LiveActivities.StartTimer(TimeSpan.FromMinutes(4));
                    Notifications.Post("Mensagens", "Ana Souza", "Oi! Você viu o vídeo novo do canal? Ficou muito bom.");
                    Notifications.Post("Xerife Dock", "Assim ficam os avisos", "Clique para abrir, arraste para a direita ou passe o mouse e clique no ✕.");
                };
                demo.Start();
            }
            liveTimer.Start();
            // papel por Mesa: ao trocar de Mesa, aplica o papel escolhido para ela
            VirtualDesktops.Switched += g => win.Dispatcher.BeginInvoke(new Action(() => { if (st.WallpaperDesks.Length > 0) WallpaperPack.Apply(st); }));
            VirtualDesktops.Watch();
            try { AgendaStore.Start(); } catch (Exception ex) { Program.Log("Agenda: " + ex.Message); }
            try { Anuncios.Start(this); } catch (Exception ex) { Program.Log("Anúncios: " + ex.Message); }

            holdTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(480) };
            holdTimer.Tick += delegate { holdTimer.Stop(); OnHold(); };

            fx = new WindowFx
            {
                Mode = () => st.Lite || !SystemParameters.ClientAreaAnimation ? "nenhum" : st.WindowFx, Edge = () => edge, Reveal = RevealBriefly,
                IconRectFor = IconRectForWindow, DockFallback = () => ToScreenPx(PillCanvasRect(true))
            };
            try { fx.Start(); } catch (Exception ex) { Program.Log("Animações: " + ex); fx = null; }

            hotkeys = new Hotkeys();
            RegisterHotkeys();

            QuickLook.Enabled = () => st.QuickLook;
            try { QuickLook.Install(); } catch (Exception ex) { Program.Log("Quick Look: " + ex.Message); }

            WallpaperChanged();
            if (st.MacCursor) MacCursors.Apply(true);

            var upd = new DispatcherTimer { Interval = TimeSpan.FromSeconds(25) };
            upd.Tick += delegate { upd.Stop(); Updater.Check(st, true); };
            upd.Start();

            if (Settings.FirstRun) win.Dispatcher.BeginInvoke(new Action(() => OpenSettings(true)), DispatcherPriority.ApplicationIdle);

            AppCatalog.Preload(win.Dispatcher);

            if (Environment.GetEnvironmentVariable("XDOCK_BENCH") == "1")
            {
                var bt = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                bt.Tick += delegate { bt.Stop(); benchStart = clock.Elapsed.TotalSeconds; benchUntil = benchStart + 5; StartAnim(); };
                bt.Start();
            }

            // memória: depois de abrir (e de tempos em tempos, parado) devolve ao Windows o que não está em uso
            try { Program.Log("Abertura em " + (int)(DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds + " ms"); } catch { }
            var memTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            int memTicks = 0;
            memTimer.Tick += delegate
            {
                if (animating || menuOpen || dragging) return;
                bool panel = (launchpad != null && launchpad.IsVisible) || (spotlight != null && spotlight.IsVisible) || (settingsWin != null && settingsWin.IsVisible) || (expose != null && expose.IsVisible);
                if (panel) return;
                if (memTicks++ == 0) { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); }
                try { using (var me = Process.GetCurrentProcess()) if (me.WorkingSet64 > 70L * 1024 * 1024) Native.EmptyWorkingSet(me.Handle); } catch { }
                memTimer.Interval = TimeSpan.FromSeconds(90);
            };
            memTimer.Start();

            SystemEvents.DisplaySettingsChanged += delegate { win.Dispatcher.BeginInvoke(new Action(OnDisplayChanged)); };
            SystemEvents.UserPreferenceChanged += delegate { win.Dispatcher.BeginInvoke(new Action(CheckTheme)); };
            StartAnim();
        }

        void RegisterHotkeys()
        {
            hotkeys.Clear();
            var ok = new List<string>();
            ok.Add(hotkeys.RegisterText("Spotlight", st.HkSpotlight, OpenSpotlight));
            ok.Add(hotkeys.RegisterText("Launchpad", st.HkLaunchpad, OpenLaunchpad));
            ok.Add(hotkeys.RegisterText("Mission Control", st.HkMission, OpenMission));
            if (st.ClipboardHistory) ok.Add(hotkeys.RegisterText("Histórico da área de transferência", st.HkClipboard, OpenClipboard));
            if (st.SnapKeys)
            {
                var snaps = new[] { new KeyValuePair<uint, string>(0x25, "esquerda"), new KeyValuePair<uint, string>(0x27, "direita"), new KeyValuePair<uint, string>(0x26, "preencher"), new KeyValuePair<uint, string>(0x28, "centro") };
                int okSnap = 0;
                foreach (var kv in snaps) { string how = kv.Value; if (hotkeys.Register(Hotkeys.Ctrl | Hotkeys.Alt, kv.Key, () => TileForeground(how))) okSnap++; }
                ok.Add("Encaixar janela: Ctrl+Alt+← → (metades), ↑ (preencher), ↓ (centralizar)" + (okSnap < 4 ? " (alguma em uso por outro programa)" : ""));
            }
            if (st.MacShortcuts)
            {
                if (hotkeys.Register(Hotkeys.Ctrl, 0x51, CloseForegroundApp)) ok.Add("Encerrar app da frente: Ctrl+Q"); else ok.Add("Ctrl+Q (em uso por outro programa)");
            }
            if (st.QuickLook) ok.Add("Visualização Rápida: Espaço com um arquivo selecionado no Explorador");
            Screenshots.St = st;
            if (st.MacShots)
            {
                int okShot = 0;
                if (hotkeys.Register(Hotkeys.Alt | Hotkeys.Shift, 0x33, Screenshots.FullScreen)) okShot++;
                if (hotkeys.Register(Hotkeys.Alt | Hotkeys.Shift, 0x34, () => Screenshots.Selection(false))) okShot++;
                if (hotkeys.Register(Hotkeys.Alt | Hotkeys.Shift, 0x35, Screenshots.Toolbar)) okShot++;
                ok.Add("Capturas: Alt+Shift+3 (tela), 4 (seleção), 5 (barra)" + (okShot < 3 ? " (alguma em uso por outro programa)" : ""));
            }
            CmdKeys.OwnPid = ownPid;
            try { CmdKeys.Apply(st.AltCmd, st.MacSwitcher); } catch (Exception ex) { Program.Log("Teclas ⌘: " + ex.Message); }
            ApplyGestures();
            if (st.AltCmd) ok.Add("Alt da esquerda = ⌘ Command (Alt+C/V/X/Z/S/W/Q…)");
            if (st.MacSwitcher) ok.Add("Alt+Tab: seletor de apps estilo ⌘Tab");
            HotkeyStatus = string.Join("\n", ok);
            Program.Log("Atalhos: " + HotkeyStatus.Replace("\n", " | "));
        }

        /// <summary>Solta os atalhos enquanto a tela de Configurações captura uma combinação nova.</summary>
        public void SuspendHotkeys() { if (hotkeys != null) hotkeys.Clear(); }

        void TileForeground(string how)
        {
            IntPtr fg = Native.GetForegroundWindow();
            uint pid; Native.GetWindowThreadProcessId(fg, out pid);
            string cls = Native.ClassOf(fg);
            if (fg == IntPtr.Zero || pid == ownPid || cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") return;
            WindowTiler.Tile(fg, how);
        }

        bool batteryWarned;
        void BatteryWatch()
        {
            int p, mins; bool ch;
            if (!Power.Battery(out p, out ch, out mins)) return;
            if (ch || p > 25) { batteryWarned = false; return; }
            if (p <= 20 && !batteryWarned)
            {
                batteryWarned = true;
                Notifications.Post("Bateria", "Bateria fraca", p + "% restantes. Conecte o carregador.", () => OpenUrl("ms-settings:batterysaver"), DrawnIcons.Activity(64));
            }
        }

        static int EdgeOf(string pos) { return pos == "esquerda" ? 1 : pos == "direita" ? 2 : 0; }
        int AppBarEdge() { return edge == 1 ? 0 : edge == 2 ? 2 : 3; }

        void PickMonitor()
        {
            var list = Native.Monitors();
            monitorCount = Math.Max(1, list.Count);
            if (list.Count == 0) { mon = Native.PrimaryMonitor(out work); }
            else
            {
                var mi = list[Math.Min(st.Monitor, list.Count - 1)];
                mon = mi.rcMonitor; work = mi.rcWork;
                dpi = (list[0].rcMonitor.Right - list[0].rcMonitor.Left) / SystemParameters.PrimaryScreenWidth;
            }
            uiScale = st.Scale((mon.Bottom - mon.Top) / dpi);
            GlassPopup.UiScale = uiScale;
        }

        void BuildWindows()
        {
            pill = new GlassWindow("Xerife Dock (fundo)");
            pillHwnd = pill.Hwnd;

            win = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, ResizeMode = ResizeMode.NoResize,
                Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = true, ShowActivated = false,
                AllowDrop = true, Title = Program.WindowTitle, Width = 100, Height = 100,
                FontFamily = Theme.UiFont
            };
            canvas = new Canvas { RenderTransform = slide };
            win.Content = canvas;
            hit = new Rectangle { Fill = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) };
            canvas.Children.Add(hit);
            pillBg = new Border { BorderThickness = new Thickness(1), IsHitTestVisible = false };
            canvas.Children.Add(pillBg);
            labelText = new TextBlock { FontSize = 13 };
            label = new Border { LayoutTransform = labelScale, Child = labelText, CornerRadius = new CornerRadius(7), Padding = new Thickness(11, 4, 11, 5), BorderThickness = new Thickness(1), IsHitTestVisible = false, Visibility = Visibility.Hidden };
            Panel.SetZIndex(label, 100);
            canvas.Children.Add(label);

            win.SourceInitialized += delegate
            {
                winHwnd = new WindowInteropHelper(win).Handle;
                Native.AddExStyle(winHwnd, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
                shellMsg = Native.RegisterWindowMessage("SHELLHOOK");
                Native.RegisterShellHookWindow(winHwnd);
                HwndSource.FromHwnd(winHwnd).AddHook(WndHook);
            };
            win.Closed += delegate { Application.Current.Shutdown(); };
            win.MouseMove += OnMouseMove;
            win.MouseLeave += delegate { if (!dragging) { hovering = false; StartAnim(); } };
            win.MouseLeftButtonDown += OnLeftDown;
            win.MouseLeftButtonUp += OnLeftUp;
            win.MouseRightButtonUp += OnRightUp;
            win.MouseDown += (s, e) => { if (e.ChangedButton == MouseButton.Middle) { var it = ItemAt(e.GetPosition(canvas)); if (it != null && it.Kind == "app") Launch(it); } };
            win.DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link : DragDropEffects.None; SetMouse(e.GetPosition(canvas)); hovering = true; StartAnim(); e.Handled = true; };
            win.DragLeave += delegate { hovering = false; StartAnim(); };
            win.Drop += OnDrop;
            Reposition();
            win.Show();
        }

        IntPtr WndHook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == (int)MsgLaunchpad) { handled = true; win.Dispatcher.BeginInvoke(new Action(OpenLaunchpad)); }
            else if (msg == (int)MsgSpotlight) { handled = true; win.Dispatcher.BeginInvoke(new Action(OpenSpotlight)); }
            else if (msg == (int)MsgSettings) { handled = true; win.Dispatcher.BeginInvoke(new Action(() => OpenSettings(false))); }
            else if (msg == (int)MsgMission) { handled = true; win.Dispatcher.BeginInvoke(new Action(OpenMission)); }
            else if (msg == (int)MsgNotif) { handled = true; win.Dispatcher.BeginInvoke(new Action(() => OpenNotifications(new Rect(mon.Right / dpi - 360, mon.Top / dpi + 30, 360, 0)))); }
            else if (msg == (int)MsgCC) { handled = true; win.Dispatcher.BeginInvoke(new Action(() => { if (menuBars.Count > 0) menuBars[0].ToggleCC(); })); }
            else if (msg == (int)MsgSaver) { handled = true; win.Dispatcher.BeginInvoke(new Action(ScreenSaver.Show)); }
            else if (msg == 0x8000 + 31 && Program.TestMode && fx != null) { handled = true; IntPtr t = w; win.Dispatcher.BeginInvoke(new Action(() => fx.Restore(t, () => Native.BringToFront(t)))); }
            else if (msg == 0x8000 + 32 && Program.TestMode) { handled = true; int what = (int)w.ToInt64(); win.Dispatcher.BeginInvoke(new Action(() => CmdKeys.Test(what))); }
            else if (msg == 0x8000 + 30 && Program.TestMode) { handled = true; int x = (int)w.ToInt64(), y = (int)l.ToInt64(); win.Dispatcher.BeginInvoke(new Action(() => DesktopMenu.Test(x, y))); }
            else if (msg == (int)MsgClip) { handled = true; win.Dispatcher.BeginInvoke(new Action(OpenClipboard)); }
            else if (msg == (int)MsgTray) { handled = true; win.Dispatcher.BeginInvoke(new Action(PeekTray)); }
            else if (shellMsg != 0 && msg == (int)shellMsg)
            {
                int code = w.ToInt32();
                if (code == 0x8006) OnFlash(l);                         // app pedindo atenção (piscando)
                else if (code == 4 || code == 0x8004) ClearAttention(l); // janela ativada
            }
            return IntPtr.Zero;
        }

        // ───────────────────────── coordenadas u/v ─────────────────────────
        double WinW { get { return edge == 0 ? AL : AC; } }
        double WinH { get { return edge == 0 ? AC : AL; } }

        Rect CanvasRect(double u, double ul, double v, double vl)
        {
            if (edge == 0) return new Rect(u, AC - v - vl, ul, vl);
            if (edge == 1) return new Rect(v, u, vl, ul);
            return new Rect(AC - v - vl, u, vl, ul);
        }

        void Place(FrameworkElement el, double u, double ul, double v, double vl)
        {
            var r = CanvasRect(u, ul, v, vl);
            Canvas.SetLeft(el, r.X); Canvas.SetTop(el, r.Y);
            el.Width = Math.Max(0, r.Width); el.Height = Math.Max(0, r.Height);
        }

        void SetMouse(Point p)
        {
            if (edge == 0) { mouseU = p.X; mouseV = AC - p.Y; }
            else if (edge == 1) { mouseU = p.Y; mouseV = p.X; }
            else { mouseU = p.Y; mouseV = AC - p.X; }
        }

        RECT ToScreenPx(Rect canvasRect)
        {
            return new RECT
            {
                Left = winLeftPx + (int)Math.Round(canvasRect.X * dpi), Top = winTopPx + (int)Math.Round(canvasRect.Y * dpi),
                Right = winLeftPx + (int)Math.Round((canvasRect.X + canvasRect.Width) * dpi), Bottom = winTopPx + (int)Math.Round((canvasRect.Y + canvasRect.Height) * dpi)
            };
        }

        Rect ToScreenDip(Rect canvasRect)
        {
            var r = ToScreenPx(canvasRect);
            return new Rect(r.Left / dpi, r.Top / dpi, (r.Right - r.Left) / dpi, (r.Bottom - r.Top) / dpi);
        }

        Rect PillCanvasRect(bool rest)
        {
            return rest ? CanvasRect(restLeft, restRight - restLeft, Margin, PillH) : CanvasRect(curPillU, curPillLen, Margin, PillH);
        }

        Rect IconCanvasRect(DockItem it) { return CanvasRect(it.U, Math.Max(it.Len, S * 0.5), IconV, S); }

        // ───────────────────────── posição / barra de tarefas ─────────────────────────
        /// <summary>A janela transparente só cobre o comprimento que o dock pode ocupar (menos pixels por quadro).</summary>
        readonly ScaleTransform labelScale = new ScaleTransform(1, 1);

        void FitWindow(bool force = false)
        {
            if (win == null) return;
            labelScale.ScaleX = labelScale.ScaleY = Math.Max(1, uiScale);
            double est = 0;
            foreach (var it in all) if (it.TargetAppear > 0) est += (it.IsSep ? SepW : S) + Gap;
            if (est == 0) est = 14 * (S + Gap);
            double need = est + (M - S) * 3.4 + 2 * Pad + (edge == 0 ? 220 : 120);
            double full = edge == 0 ? (mon.Right - mon.Left) / dpi : (work.Bottom - work.Top) / dpi;
            double al = Math.Min(full, Math.Ceiling(need / 60) * 60);
            if (!force && Math.Abs(al - AL) < 1) return;
            int alPx = (int)Math.Round(al * dpi);
            AL = alPx / dpi;
            if (edge == 0) { winLeftPx = mon.Left + ((mon.Right - mon.Left) - alPx) / 2; win.Left = winLeftPx / dpi; win.Width = AL; }
            else { winTopPx = work.Top + ((work.Bottom - work.Top) - alPx) / 2; win.Top = winTopPx / dpi; win.Height = AL; }
            lastPx = int.MinValue;
            StartAnim();
        }

        /// <summary>Calcula se os ícones cabem no comprimento disponível; se não, diminui todos por igual.</summary>
        bool UpdateFit()
        {
            double raw = 0;
            foreach (var it in all) if (it.TargetAppear > 0) raw += (it.IsSep ? 0.24 : 1) + 0.09;
            if (raw == 0) return false;
            double full = edge == 0 ? (mon.Right - mon.Left) / dpi : (work.Bottom - work.Top) / dpi;
            double avail = full * st.MaxLengthPct / 100.0 - 40 - 2 * st.IconSize * uiScale * 0.16;
            double gapK = 0.09 * st.GapPct / 100.0;
            raw = 0;
            foreach (var it in all) if (it.TargetAppear > 0) raw += (it.IsSep ? 0.24 : 1) + gapK;
            double nf = Math.Max(0.3, Math.Min(1, avail / (raw * st.IconSize * uiScale)));
            if (Math.Abs(nf - fit) < 0.01) return false;
            fit = nf;
            return true;
        }

        void Reposition()
        {
            if (win == null) return;
            UpdateFit();
            double ac = M + Pad + Margin + (edge == 0 ? 80 : 200);
            int acPx = (int)Math.Ceiling(ac * dpi);
            int reserve = (int)Math.Ceiling((PillH + Margin + 4) * dpi);
            RECT bar;
            if (st.AutoHide)
            {
                appBar.Remove();
                PickMonitor();
                bar = work;
            }
            else { bar = appBar.Set(mon, reserve); PickMonitor(); }
            int edgePx = edge == 0 ? bar.Bottom : edge == 1 ? bar.Left : bar.Right;
            if (edgePx == lastEdgePx && acPx == lastAcPx && win.IsVisible) { FitWindow(); StartAnim(); return; }
            lastEdgePx = edgePx; lastAcPx = acPx;
            AC = acPx / dpi;
            if (edge == 0) { winTopPx = edgePx - acPx; win.Top = winTopPx / dpi; win.Height = AC; }
            else if (edge == 1) { winLeftPx = edgePx; win.Left = winLeftPx / dpi; win.Width = AC; }
            else { winLeftPx = edgePx - acPx; win.Left = winLeftPx / dpi; win.Width = AC; }
            FitWindow(true);
            lastPx = int.MinValue;
            StartAnim();
        }

        void ApplyTaskbarMode()
        {
            Taskbar.SetVisible(!st.HideTaskbar);
            Reposition();
        }

        void OnDisplayChanged()
        {
            PickMonitor();
            lastEdgePx = int.MinValue;
            Reposition();
            if (st.ShowMenuBar) { StopMenuBars(); StartMenuBar(); }   // uma barra por monitor: refaz ao ligar/desligar telas
            if (widgets != null) widgets.Apply(mon, dpi, uiScale);
        }

        // ── o Dock segue o mouse entre monitores (como no macOS): encoste na borda da outra tela e segure ──
        DateTime followSince = DateTime.MinValue;
        int followTarget = -1;
        void FollowMouseTick()
        {
            if (!st.DockFollowsMouse || monitorCount < 2 || dragging || menuOpen) return;
            POINT p; Native.GetCursorPos(out p);
            if (p.X >= mon.Left && p.X < mon.Right && p.Y >= mon.Top && p.Y < mon.Bottom) { followTarget = -1; return; }
            var list = Native.Monitors();
            int idx = list.FindIndex(m => p.X >= m.rcMonitor.Left && p.X < m.rcMonitor.Right && p.Y >= m.rcMonitor.Top && p.Y < m.rcMonitor.Bottom);
            if (idx < 0) { followTarget = -1; return; }
            var r = list[idx].rcMonitor;
            bool atEdge = edge == 0 ? p.Y >= r.Bottom - 2 : edge == 1 ? p.X <= r.Left + 1 : p.X >= r.Right - 2;
            if (!atEdge) { followTarget = -1; return; }
            if (followTarget != idx) { followTarget = idx; followSince = DateTime.Now; return; }
            if ((DateTime.Now - followSince).TotalMilliseconds < 450) return;
            followTarget = -1;
            st.Monitor = idx;
            Apply("posicao");
            RevealBriefly();
        }

        // ───────────────────────── itens ─────────────────────────
        DockItem MakeAppItem(string name, string target, bool isPinned)
        {
            var it = new DockItem { Name = name, Target = target, Pinned = isPinned, IconName = target };
            string low = target.ToLowerInvariant();
            if (low.StartsWith(@"shell:appsfolder\")) it.MatchAumid = low.Substring(17);
            else if (low.EndsWith(".lnk"))
            {
                string t = Tracker.ResolveShortcut(target);
                if (t != null && t.ToLowerInvariant().EndsWith(".exe")) it.MatchExe = t.ToLowerInvariant();
            }
            else if (low.EndsWith(".exe")) it.MatchExe = low;
            it.Key = "pin:" + low;
            it.Live = IconStyle.UseDrawn && DrawnIcons.IsLive(target, name);
            it.Vis = MakeImage(IconStyle.MacIcon(it.IconName, name) ?? GenericIcon(name));
            return it;
        }

        DockItem MakeStackItem(string name, string path, string color = null, string symbol = null)
        {
            var it = new DockItem { Kind = "stack", Name = name, Target = path, Pinned = true, Key = "stack:" + path.ToLowerInvariant(), FolderColor = color, Symbol = symbol };
            it.Vis = MakeImage(StackIcon(it));
            return it;
        }

        static BitmapSource StackIcon(DockItem it)
        {
            string path = it.Target;
            string dl = Native.KnownFolder(Native.FolderDownloads), docs = Native.KnownFolder(Native.FolderDocuments);
            string glyph = string.Equals(path, dl, StringComparison.OrdinalIgnoreCase) ? "down" : string.Equals(path, docs, StringComparison.OrdinalIgnoreCase) ? "doc" : null;
            return IconLook.Apply(FolderArt.Folder(IconStyle.Px, glyph, it.FolderColor, it.Symbol));
        }

        void SetStackLook(DockItem it, string color, string symbol)
        {
            it.FolderColor = color; it.Symbol = symbol;
            ((Image)it.Vis).Source = StackIcon(it);
            Settings.SaveStacks(stacks);
        }

        BitmapSource TrashIcon()
        {
            if (IconStyle.UseDrawn) return IconLook.Apply(DrawnIcons.Trash(IconStyle.Px, trashFull));
            IconLoader.Forget(trash.IconName);
            var raw = IconLoader.Load(trash.IconName, 256);
            return raw != null ? IconStyle.Style(raw, IconStyle.Px) : GenericIcon("L");
        }

        void RefreshLiveIcons()
        {
            bool full = Native.RecycleBinHasItems();
            if (full != trashFull) { trashFull = full; ((Image)trash.Vis).Source = TrashIcon(); }
            foreach (var it in pinned.Concat(extras).Where(i => i.Live))
            {
                bool live;
                var b = DrawnIcons.For(it.Target, it.Name, IconStyle.Px, out live);
                if (b != null) ((Image)it.Vis).Source = IconLook.Apply(b);
            }
        }

        /// <summary>Recria todos os ícones (ao ligar/desligar os ícones desenhados).</summary>
        void RebuildIcons()
        {
            foreach (var it in pinned.Concat(extras).Concat(recents))
            {
                it.Live = IconStyle.UseDrawn && DrawnIcons.IsLive(it.Target, it.Name);
                ((Image)it.Vis).Source = IconStyle.MacIcon(it.IconName, it.Name) ?? GenericIcon(it.Name);
            }
            ((Image)trash.Vis).Source = TrashIcon();
            ((Image)start.Vis).Source = IconLook.Apply(DrawnIcons.Launchpad(IconStyle.Px));
            foreach (var s in stacks) ((Image)s.Vis).Source = StackIcon(s);
        }

        /// <summary>
        /// Ícone de um app que acabou de abrir. Se ainda não está no cache, mostra o genérico na hora e
        /// desenha o de verdade numa thread de fundo (o Dock não trava esperando o Windows entregar o ícone).
        /// </summary>
        Image IconVisual(string target, string name)
        {
            if (IconStyle.IsCached(target)) return MakeImage(IconStyle.MacIcon(target, name) ?? GenericIcon(name));
            var img = MakeImage(GenericIcon(name));
            var th = new System.Threading.Thread(() =>
            {
                BitmapSource b = null;
                try { b = IconStyle.MacIcon(target, name); if (b != null && !b.IsFrozen && b.CanFreeze) b.Freeze(); } catch { b = null; }
                if (b != null && b.IsFrozen) img.Dispatcher.BeginInvoke(new Action(() => img.Source = b));
                else img.Dispatcher.BeginInvoke(new Action(() => { var s = IconStyle.MacIcon(target, name); if (s != null) img.Source = s; }), DispatcherPriority.Background);
            }) { IsBackground = true, Name = "Ícone" };
            th.SetApartmentState(System.Threading.ApartmentState.STA);
            th.Start();
            return img;
        }

        Image MakeImage(ImageSource src)
        {
            var img = new Image { Source = src, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.Linear);
            return img;
        }

        static bool Matches(DockItem it, WinInfo w)
        {
            return (it.MatchAumid != null && w.Aumid != null && w.Aumid == it.MatchAumid)
                || (it.MatchExe != null && w.Exe != null && w.Exe == it.MatchExe);
        }

        void Scan()
        {
            List<WinInfo> wins;
            try { wins = Tracker.Scan(ownPid); } catch { return; }

            foreach (var it in pinned) it.Windows.Clear();
            var groups = new List<KeyValuePair<string, List<WinInfo>>>();
            foreach (var w in wins)
            {
                var m = pinned.FirstOrDefault(p => Matches(p, w));
                if (m != null) { m.Windows.Add(w.Hwnd); continue; }
                string key = "run:" + (w.Aumid ?? w.Exe ?? "?");
                var g = groups.FirstOrDefault(x => x.Key == key);
                if (g.Key == null) { g = new KeyValuePair<string, List<WinInfo>>(key, new List<WinInfo>()); groups.Add(g); }
                g.Value.Add(w);
            }

            var newExtras = new List<DockItem>();
            foreach (var g in groups)
            {
                var it = extras.FirstOrDefault(x => x.Key == g.Key);
                if (it == null)
                {
                    it = recents.FirstOrDefault(x => x.Key == g.Key);   // voltou a abrir: sai dos recentes
                    if (it != null) { recents.Remove(it); SaveRecents(); }
                }
                if (it == null)
                {
                    var w = g.Value[0];
                    bool packaged = w.Aumid != null && (w.Exe == null || w.Exe.EndsWith("applicationframehost.exe") || w.Exe.Contains(@"\windowsapps\"));
                    string target = packaged ? @"shell:AppsFolder\" + w.Aumid : w.Exe;
                    string name = packaged ? w.Title : Tracker.FriendlyName(w.Exe);
                    if (target == null) continue;
                    it = new DockItem { Name = name, Target = target, IconName = target, Key = g.Key, MatchAumid = w.Aumid, MatchExe = packaged ? null : w.Exe };
                    it.Live = IconStyle.UseDrawn && DrawnIcons.IsLive(target, name);
                    it.Vis = IconVisual(target, name);
                }
                it.Windows = g.Value.Select(x => x.Hwnd).ToList();
                newExtras.Add(it);
            }

            bool changed = newExtras.Count != extras.Count || newExtras.Where((x, i) => x != extras[i]).Any();
            if (changed && st.RecentApps && scannedOnce)
            {
                // app não fixado que acabou de fechar: fica um tempo no Dock como "recente" (até 3)
                bool any = false;
                foreach (var gone in extras.Where(x => !newExtras.Contains(x) && !string.IsNullOrEmpty(x.Target)))
                {
                    gone.Windows.Clear(); gone.Attention = false; gone.LaunchPending = false;
                    recents.RemoveAll(x => x.Key == gone.Key);
                    recents.Insert(0, gone); any = true;
                }
                while (recents.Count > 3) recents.RemoveAt(recents.Count - 1);
                if (any) SaveRecents();
            }
            scannedOnce = true;
            extras = newExtras;
            if (changed) Rebuild();
            if (stage != null) stage.Update(wins, mon, dpi, uiScale, edge);

            // pulo do ícone: termina o pulo atual assim que a janela do app aparece
            foreach (var it in pinned.Concat(extras))
                if (it.LaunchPending && it.Windows.Count > it.LaunchWinCount)
                {
                    it.LaunchPending = false;
                    double bt = (DateTime.Now - it.BounceStart).TotalSeconds;
                    // a janela nova "sai" do ícone (só quando ela aparece logo depois do clique)
                    if (bt < 6 && !st.Lite && SystemParameters.ClientAreaAnimation && st.WindowFx != "nenhum")
                        try
                        {
                            IntPtr nw = it.Windows[it.Windows.Count - 1]; RECT wr;
                            RECT? ir = IconRectForWindow(nw);
                            if (ir.HasValue && Native.GetWindowRect(nw, out wr) && !Native.IsIconic(nw)) OpenZoom.Play(ir.Value, wr);
                        }
                        catch { }
                    it.BounceEnd = Math.Ceiling(bt / 0.55) * 0.55;
                }

            if (st.HideTaskbar && !Peeking()) Taskbar.KeepHidden();
            CheckFullscreen();
            StartAnim();
        }

        bool scannedOnce;
        static string RecentsPath { get { return Path.Combine(Settings.Dir, "recentes.txt"); } }

        void LoadRecents()
        {
            try
            {
                if (!File.Exists(RecentsPath)) return;
                foreach (var line in File.ReadAllLines(RecentsPath, System.Text.Encoding.UTF8).Take(3))
                {
                    var p = line.Split('|');
                    if (p.Length < 3 || pinned.Any(x => string.Equals(x.Target, p[1], StringComparison.OrdinalIgnoreCase))) continue;
                    if (!p[1].StartsWith("shell:", StringComparison.OrdinalIgnoreCase) && !File.Exists(p[1])) continue;   // programa que não existe mais
                    var it = new DockItem { Name = p[0], Target = p[1], IconName = p[1], Key = p[2], Appear = 1 };
                    string low = p[1].ToLowerInvariant();
                    if (low.StartsWith(@"shell:appsfolder\")) it.MatchAumid = low.Substring(17); else it.MatchExe = low;
                    it.Vis = MakeImage(IconStyle.MacIcon(it.IconName, it.Name) ?? GenericIcon(it.Name));
                    recents.Add(it);
                }
            }
            catch { }
        }

        void SaveRecents()
        {
            try { File.WriteAllLines(RecentsPath, recents.Select(r => r.Name.Replace("|", " ") + "|" + r.Target + "|" + r.Key).ToArray(), System.Text.Encoding.UTF8); } catch { }
        }

        /// <summary>Ordem: Launchpad | fixados | (separador | abertos | recentes) | separador | pilhas | Lixeira.</summary>
        void Rebuild()
        {
            var order = new List<DockItem> { start };
            order.AddRange(pinned);
            var shownRecents = st.RecentApps ? recents.Where(r => !pinned.Any(p => string.Equals(p.Target, r.Target, StringComparison.OrdinalIgnoreCase))).ToList() : new List<DockItem>();
            if (extras.Count + shownRecents.Count > 0) { order.Add(sep1); order.AddRange(extras); order.AddRange(shownRecents); }
            order.Add(sep2);
            order.AddRange(stacks);
            order.Add(trash);

            for (int i = 0; i < all.Count; i++)
            {
                var old = all[i];
                if (!order.Contains(old)) { old.TargetAppear = 0; order.Insert(Math.Min(i, order.Count - 1), old); }
            }
            foreach (var it in order)
            {
                if (pinned.Contains(it) || extras.Contains(it) || shownRecents.Contains(it) || stacks.Contains(it) || it == start || it == trash || it == sep2 || (it == sep1 && extras.Count + shownRecents.Count > 0))
                    it.TargetAppear = 1;
                EnsureVisual(it);
            }
            all = order;
            if (UpdateFit()) { lastEdgePx = int.MinValue; Reposition(); }
            FitWindow();
            StartAnim();
        }

        void EnsureVisual(DockItem it)
        {
            if (it.IsSep && it.Vis == null) it.Vis = new Rectangle { Fill = SepBrush() };
            if (it.Vis != null && it.Vis.Parent == null) { it.Vis.IsHitTestVisible = false; canvas.Children.Add(it.Vis); }
            if (it.Dot == null && !it.IsSep)
            {
                it.Dot = new Ellipse { Width = 4, Height = 4, Fill = DotBrush(), IsHitTestVisible = false, Visibility = Visibility.Hidden };
                canvas.Children.Add(it.Dot);
            }
            if (it.Badge == null && it.Kind == "app")
            {
                it.Badge = new Ellipse { Fill = new SolidColorBrush(Color.FromRgb(255, 59, 48)), Stroke = Brushes.White, StrokeThickness = 1.5, IsHitTestVisible = false, Visibility = Visibility.Hidden };
                Panel.SetZIndex(it.Badge, 50);
                canvas.Children.Add(it.Badge);
            }
        }

        // ───────────────────────── animação ─────────────────────────
        readonly Stopwatch clock = Stopwatch.StartNew();
        double lastFrameT;
        double hideH, hideTarget, restLeft, restRight, curPillU, curPillLen;
        DateTime revealUntil;
        bool lastCovered;
        readonly TranslateTransform slide = new TranslateTransform();
        bool hqIcons = true;

        void SetIconQuality(bool hq)
        {
            if (hq == hqIcons) return;
            hqIcons = hq;
            var mode = hq ? BitmapScalingMode.HighQuality : BitmapScalingMode.Linear;
            foreach (var it in all) if (it.Vis is Image) RenderOptions.SetBitmapScalingMode(it.Vis, mode);
        }

        double benchStart = -1, benchUntil = -1;
        readonly List<double> benchDt = new List<double>(), benchCost = new List<double>();

        void StartAnim()
        {
            SetIconQuality(false);
            if (animating) return;
            animating = true;
            lastFrameT = clock.Elapsed.TotalSeconds - 1.0 / 60;
            CompositionTarget.Rendering += Tick;
        }

        void Tick(object sender, EventArgs e)
        {
            bool busy = false;
            double nowT = clock.Elapsed.TotalSeconds;
            double dt = Math.Min(0.05, Math.Max(0.001, nowT - lastFrameT));
            lastFrameT = nowT;
            double tickStart = clock.Elapsed.TotalMilliseconds;
            bool bench = nowT < benchUntil;
            if (bench)
            {
                hovering = true; hideTarget = 0;
                mouseV = IconV + 10;
                mouseU = AL / 2 + Math.Sin((nowT - benchStart) * 2.4) * (restRight - restLeft) * 0.45;
                if (nowT - benchStart > 0.3) benchDt.Add(dt);
            }
            double kScale = 1 - Math.Exp(-dt * 22), kAppear = 1 - Math.Exp(-dt * 13), kHide = 1 - Math.Exp(-dt * 12);

            double dh = hideTarget - hideH;
            if (Math.Abs(dh) > 0.002) { hideH += dh * kHide; busy = true; } else hideH = hideTarget;
            double hideOff = hideH * (PillH + Margin + 14);
            slide.X = edge == 1 ? -hideOff : edge == 2 ? hideOff : 0;
            slide.Y = edge == 0 ? hideOff : 0;

            double s = S, gap = Gap, ratio = M / S - 1, range = s * 2.7, cu = AL / 2;

            // layout "em repouso" (sem ampliação)
            double baseTotal = 0;
            foreach (var it in all) baseTotal += ((it.IsSep ? SepW : s) + gap) * it.Appear;
            baseTotal = Math.Max(baseTotal - gap, s);
            double baseLeft = cu - baseTotal / 2;
            restLeft = baseLeft - Pad; restRight = baseLeft + baseTotal + Pad;
            bool magnify = hovering && st.Magnify && !dragging && !menuOpen && hideH < 0.3 && mouseV <= Margin + PillH + M;

            double l0 = baseLeft;
            foreach (var it in all)
            {
                double slot = ((it.IsSep ? SepW : s) + gap) * it.Appear;
                double center = l0 + (slot - gap * it.Appear) / 2;
                l0 += slot;
                double target = 1;
                if (magnify && !it.IsSep)
                {
                    double d = Math.Abs(mouseU - center) / range;
                    if (d < 1) target = 1 + ratio * (Math.Cos(d * Math.PI) + 1) / 2;
                }
                double ds = target - it.Scale;
                if (Math.Abs(ds) > 0.002) { it.Scale += ds * kScale; busy = true; } else it.Scale = target;
                double da = it.TargetAppear - it.Appear;
                if (Math.Abs(da) > 0.01) { it.Appear += da * kAppear; busy = true; } else it.Appear = it.TargetAppear;
            }

            // âncora: o ponto sob o cursor fica parado e o dock cresce para os dois lados (igual ao macOS)
            if (anchorU < 0) anchorU = cu;
            if (hovering && !dragging) anchorU = Math.Max(baseLeft, Math.Min(baseLeft + baseTotal - 0.01, mouseU));
            double acc = baseLeft, before = 0, aslotK = 0, frac = 0.5, actual = 0;
            bool found = false;
            foreach (var it in all)
            {
                double bslot = ((it.IsSep ? SepW : s) + gap) * it.Appear;
                double aslot = ((it.IsSep ? SepW : s * it.Scale) + gap) * it.Appear;
                if (!found && bslot > 0 && anchorU < acc + bslot) { frac = (anchorU - acc) / bslot; before = actual; aslotK = aslot; found = true; }
                acc += bslot; actual += aslot;
            }
            double total = Math.Max(actual - gap, s);
            double left = found ? anchorU - before - frac * aslotK : cu - total / 2;
            double startU = left;

            DateTime now = DateTime.Now;
            DockItem hover = null;
            double hoverSize = 0;
            foreach (var it in all)
            {
                double len = (it.IsSep ? SepW : s * it.Scale) * it.Appear;
                it.U = left; it.Len = len;
                if (it.IsSep)
                {
                    double sh = s * 0.72;
                    Place(it.Vis, left + len / 2 - 0.5, 1, IconV + s / 2 - sh / 2, sh);
                    it.Vis.Opacity = it.Appear;
                }
                else
                {
                    double size = s * it.Scale * it.Appear, off = 0;
                    double bt = (now - it.BounceStart).TotalSeconds;
                    if (it.LaunchPending && bt > 8) it.LaunchPending = false;
                    if (bt >= 0 && (it.LaunchPending || bt < it.BounceEnd))
                    {
                        off = Math.Abs(Math.Sin(bt * Math.PI / 0.55)) * s * 0.45;
                        busy = true;
                    }
                    Place(it.Vis, left, size, IconV + off, size);
                    it.Vis.Opacity = Math.Min(1, it.Appear * 1.2);
                    if (it == pressItem && dragging) it.Vis.Opacity = 0.55;

                    bool running = it.Windows.Count > 0 && it.Appear > 0.5;
                    it.Dot.Visibility = running ? Visibility.Visible : Visibility.Hidden;
                    Place(it.Dot, left + len / 2 - 2, 4, Margin + Pad / 2 - 2, 4);
                    if (it.Badge != null)
                    {
                        it.Badge.Visibility = it.Attention && it.Appear > 0.5 ? Visibility.Visible : Visibility.Hidden;
                        double bsz = Math.Round(s * 0.26);
                        Place(it.Badge, left + size * 0.82 - bsz / 2, bsz, IconV + off + size * 0.82 - bsz / 2, bsz);
                    }
                    if (hovering && !menuOpen && mouseU >= left - gap / 2 && mouseU < left + len + gap / 2 && mouseV <= IconV + size + 6)
                    { hover = it; hoverSize = size + off; }
                }
                left += len + gap * it.Appear;
            }

            for (int i = all.Count - 1; i >= 0; i--)
            {
                var it = all[i];
                if (it.TargetAppear == 0 && it.Appear <= 0.001)
                {
                    all.RemoveAt(i);
                    if (it.Vis != null) canvas.Children.Remove(it.Vis);
                    if (it.Dot != null) { canvas.Children.Remove(it.Dot); it.Dot = null; }
                    if (it.Badge != null) { canvas.Children.Remove(it.Badge); it.Badge = null; }
                    if (it.IsSep) it.Vis = null;
                }
            }

            // fundo de vidro
            curPillU = startU - Pad; curPillLen = total + 2 * Pad;
            double radius = Math.Round(Math.Min(PillH / 2, PillH * 0.34 * st.CornerPct / 100.0));
            Place(pillBg, curPillU, curPillLen, Margin, PillH);
            pillBg.CornerRadius = new CornerRadius(radius);
            Place(hit, curPillU, curPillLen, 0, hovering ? Margin + Pad + M + 8 : Margin + PillH);

            var pr = CanvasRect(curPillU, curPillLen, Margin, PillH);
            UpdatePillWindow(pr.X + slide.X, pr.Y + slide.Y, pr.Width, pr.Height, radius);

            // etiqueta com o nome
            if (hover != null && !dragging && hover.Name.Length > 0 && hideH < 0.05)
            {
                labelText.Text = hover.Name;
                label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                var ds = label.DesiredSize;
                double c = hover.U + hover.Len / 2, v = IconV + hoverSize + 10;
                double x, y;
                if (edge == 0) { x = Math.Max(4, Math.Min(WinW - ds.Width - 4, c - ds.Width / 2)); y = AC - v - ds.Height; }
                else
                {
                    y = Math.Max(4, Math.Min(WinH - ds.Height - 4, c - ds.Height / 2));
                    x = edge == 1 ? v : AC - v - ds.Width;
                }
                Canvas.SetLeft(label, x); Canvas.SetTop(label, y);
                label.Visibility = Visibility.Visible;
            }
            else label.Visibility = Visibility.Hidden;

            if (bench) { busy = true; benchCost.Add(clock.Elapsed.TotalMilliseconds - tickStart); }
            else if (benchUntil > 0 && benchDt.Count > 0)
            {
                var d = benchDt.OrderBy(x => x).ToList();
                Program.Log(string.Format("TESTE DOCK: {0} quadros, média {1:0.0} fps, pior quadro {2:0.0} ms, 95% dos quadros < {3:0.0} ms, custo médio do Tick {4:0.00} ms, janela {5:0}x{6:0}",
                    d.Count, 1 / d.Average(), d.Last() * 1000, d[(int)(d.Count * 0.95)] * 1000, benchCost.Average(), WinW, WinH));
                benchDt.Clear(); benchCost.Clear(); benchUntil = -1; hovering = false;
            }

            if (!busy)
            {
                CompositionTarget.Rendering -= Tick;
                animating = false;
                SetIconQuality(true);
            }
        }

        void UpdatePillWindow(double x, double y, double w, double h, double radius)
        {
            if (pillHwnd == IntPtr.Zero) return;
            int px = winLeftPx + (int)Math.Round(x * dpi), py = winTopPx + (int)Math.Round(y * dpi);
            int pw = (int)Math.Round(w * dpi), ph = (int)Math.Round(h * dpi);
            if (px == lastPx && py == lastPy && pw == lastPw && ph == lastPh) return;
            lastPx = px; lastPy = py; lastPw = pw; lastPh = ph;
            pill.Set(px, py, pw, ph, (int)Math.Round(radius * 2 * dpi));
        }

        // ───────────────────────── ocultar automático ─────────────────────────
        void AutoHideTick()
        {
            double target = 0;
            if (clock.Elapsed.TotalSeconds < benchUntil) return;
            bool popupOpen = (launchpad != null && launchpad.IsVisible) || (stackPopup != null && stackPopup.IsVisible) || (expose != null && expose.IsVisible);
            if (st.AutoHide && !dragging && !menuOpen && !fullscreenHidden && !popupOpen)
            {
                POINT p; Native.GetCursorPos(out p);
                bool atEdge;
                int acPx = (int)Math.Round(AC * dpi);
                if (edge == 0) atEdge = p.Y >= winTopPx + acPx - 2 && p.X >= mon.Left && p.X < mon.Right;
                else if (edge == 1) atEdge = p.X <= winLeftPx + 1 && p.Y >= mon.Top && p.Y < mon.Bottom;
                else atEdge = p.X >= winLeftPx + acPx - 2 && p.Y >= mon.Top && p.Y < mon.Bottom;
                if (atEdge || (hovering && hideH < 0.5)) revealUntil = DateTime.Now.AddMilliseconds(650);
                lastCovered = ForegroundCoversDock();
                if (lastCovered && DateTime.Now > revealUntil) target = 1;
            }
            if (target != hideTarget)
            {
                hideTarget = target;
                if (target == 1) hovering = false;
                StartAnim();
            }
        }

        void RevealBriefly()
        {
            revealUntil = DateTime.Now.AddMilliseconds(1300);
            if (hideTarget != 0) { hideTarget = 0; StartAnim(); }
        }

        bool ForegroundCoversDock()
        {
            IntPtr f = Native.GetForegroundWindow();
            if (f == IntPtr.Zero) return false;
            uint pid; Native.GetWindowThreadProcessId(f, out pid);
            if (pid == ownPid) return lastCovered;
            string cls = Native.ClassOf(f);
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") return false;
            if (!Native.IsWindowVisible(f) || Native.IsIconic(f)) return false;
            RECT r;
            if (Native.DwmGetWindowAttributeRect(f, 9, out r, System.Runtime.InteropServices.Marshal.SizeOf(typeof(RECT))) != 0)
                Native.GetWindowRect(f, out r);
            var band = ToScreenPx(PillCanvasRect(true));
            return r.Bottom > band.Top && r.Top < band.Bottom && r.Left < band.Right && r.Right > band.Left;
        }

        RECT? IconRectForWindow(IntPtr hwnd)
        {
            var it = pinned.Concat(extras).FirstOrDefault(i => i.Windows.Contains(hwnd));
            if (it == null || it.Appear < 0.5) return null;
            return ToScreenPx(IconCanvasRect(it));
        }

        // ───────────────────────── mouse ─────────────────────────
        DockItem ItemAt(Point p)
        {
            double u, v;
            if (edge == 0) { u = p.X; v = AC - p.Y; } else if (edge == 1) { u = p.Y; v = p.X; } else { u = p.Y; v = AC - p.X; }
            foreach (var it in all)
            {
                if (it.IsSep || it.TargetAppear == 0) continue;
                if (u >= it.U - Gap / 2 && u < it.U + it.Len + Gap / 2 && v <= IconV + S * it.Scale + 6) return it;
            }
            return null;
        }

        void OnMouseMove(object sender, MouseEventArgs e)
        {
            var p = e.GetPosition(canvas);
            SetMouse(p);
            hovering = true;
            if (pressItem != null && e.LeftButton == MouseButtonState.Pressed)
            {
                if (!dragging && pressItem.Pinned && (pressItem.Kind == "app" || pressItem.Kind == "stack") && (Math.Abs(p.X - pressPt.X) > 8 || Math.Abs(p.Y - pressPt.Y) > 8))
                {
                    dragging = true; holdTimer.Stop(); win.CaptureMouse();
                }
                if (dragging) DragReorder();
            }
            StartAnim();
        }

        void DragReorder()
        {
            var list = pressItem.Kind == "stack" ? stacks : pinned;
            int idx = list.IndexOf(pressItem);
            if (idx < 0) return;
            int target = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == pressItem) continue;
                if (mouseU > list[i].U + list[i].Len / 2) target++;
            }
            if (target != idx)
            {
                list.RemoveAt(idx);
                list.Insert(Math.Min(target, list.Count), pressItem);
                Rebuild();
            }
        }

        void OnLeftDown(object sender, MouseButtonEventArgs e)
        {
            pressPt = e.GetPosition(canvas);
            pressItem = ItemAt(pressPt);
            suppressClick = false;
            if (pressItem != null && pressItem.Kind == "app") { holdTimer.Stop(); holdTimer.Start(); }
        }

        /// <summary>Clicar e segurar: prévia das janelas do app.</summary>
        void OnHold()
        {
            if (pressItem == null || dragging || Mouse.LeftButton != MouseButtonState.Pressed) return;
            if (pressItem.Windows.Count == 0) return;
            suppressClick = true;
            ShowExpose(pressItem);
        }

        void OnLeftUp(object sender, MouseButtonEventArgs e)
        {
            holdTimer.Stop();
            var p = e.GetPosition(canvas);
            var item = pressItem; pressItem = null;
            if (dragging)
            {
                dragging = false; win.ReleaseMouseCapture();
                if (mouseV > IconV + S * 2.2) { Sounds.Play("poof"); if (item.Kind == "stack") RemoveStack(item); else Unpin(item); }   // arrastou para fora: remove
                else { Settings.SavePinned(pinned); Settings.SaveStacks(stacks); }
                StartAnim();
                return;
            }
            if (suppressClick) { suppressClick = false; return; }
            if (item != null && ItemAt(p) == item) Activate(item);
        }

        void OnRightUp(object sender, MouseButtonEventArgs e)
        {
            ShowMenu(ItemAt(e.GetPosition(canvas)));
            e.Handled = true;
        }

        void OnDrop(object sender, DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null) return;
            hovering = false;
            // soltar em cima da Lixeira apaga (vai para a Lixeira); em cima de um app, abre o arquivo com ele
            var over = ItemAt(e.GetPosition(canvas));
            bool centered = over != null && Math.Abs(mouseU - (over.U + over.Len / 2)) < over.Len * 0.36;
            if (over != null && over.Kind == "trash")
            {
                if (Native.Recycle(files)) Sounds.Play("mover");
                RefreshLiveIcons(); StartAnim();
                return;
            }
            if (over != null && over.Kind == "stack" && centered)
            {
                foreach (var f in files) CopyInto(f, over.Target);
                Sounds.Play("pop"); StartAnim();
                return;
            }
            bool allDocs = files.All(f => File.Exists(f) && !f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase));
            if (over != null && over.Kind == "app" && centered && allDocs)
            {
                OpenWith(over, files); StartAnim();
                return;
            }
            int idx = 0;
            foreach (var it in pinned) if (mouseU > it.U + it.Len / 2) idx++;
            foreach (var f in files)
            {
                if (Directory.Exists(f))
                {
                    // pastas viram "pilhas" ao lado da Lixeira, como no Mac
                    if (stacks.Any(x => string.Equals(x.Target, f, StringComparison.OrdinalIgnoreCase))) continue;
                    stacks.Add(MakeStackItem(Path.GetFileName(f.TrimEnd('\\')), f));
                    continue;
                }
                if (pinned.Any(x => string.Equals(x.Target, f, StringComparison.OrdinalIgnoreCase))) continue;
                string name = Path.GetFileNameWithoutExtension(f);
                if (string.IsNullOrEmpty(name)) name = f;
                if (f.ToLowerInvariant().EndsWith(".exe")) name = Tracker.FriendlyName(f);
                pinned.Insert(Math.Min(idx++, pinned.Count), MakeAppItem(name, f, true));
            }
            Settings.SavePinned(pinned);
            Settings.SaveStacks(stacks);
            Rebuild(); Scan();
        }

        void OpenWith(DockItem app, string[] files)
        {
            string exe = app.MatchExe ?? (app.Target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? app.Target : null);
            app.BounceStart = DateTime.Now; app.LaunchPending = false; app.BounceEnd = 0.55;
            try
            {
                if (exe != null && File.Exists(exe))
                    Process.Start(new ProcessStartInfo(exe, string.Join(" ", files.Select(f => "\"" + f + "\""))) { UseShellExecute = true });
                else
                    foreach (var f in files) Process.Start(new ProcessStartInfo(f) { UseShellExecute = true });   // app da Store: abre com o programa padrão
            }
            catch (Exception ex) { MessageBox.Show("Não foi possível abrir com \"" + app.Name + "\".\n\n" + ex.Message, "Xerife Dock", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        static void CopyInto(string path, string folder)
        {
            try
            {
                string name = Path.GetFileName(path.TrimEnd('\\'));
                if (string.Equals(Path.GetDirectoryName(path.TrimEnd('\\')), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
                string dest = Path.Combine(folder, name);
                for (int i = 2; File.Exists(dest) || Directory.Exists(dest); i++)
                    dest = Path.Combine(folder, Path.GetFileNameWithoutExtension(name) + " (" + i + ")" + Path.GetExtension(name));
                if (File.Exists(path)) File.Copy(path, dest);
            }
            catch (Exception ex) { Program.Log("Copiar para a pilha: " + ex.Message); }
        }

        // ───────────────────────── avisos (bolinha vermelha) ─────────────────────────
        void OnFlash(IntPtr hwnd)
        {
            var it = pinned.Concat(extras).FirstOrDefault(i => i.Windows.Contains(hwnd));
            if (it == null || it.Attention) return;
            it.Attention = true;
            it.BounceStart = DateTime.Now; it.BounceEnd = 1.1; it.LaunchPending = false;   // dois pulos, como no Mac
            StartAnim();
        }

        void ClearAttention(IntPtr hwnd)
        {
            foreach (var it in pinned.Concat(extras).Where(i => i.Attention && i.Windows.Contains(hwnd))) { it.Attention = false; StartAnim(); }
        }

        // ───────────────────────── ações ─────────────────────────
        void Activate(DockItem it)
        {
            if (it.Kind == "start") { OpenLaunchpad(); return; }
            if (it.Kind == "trash") { Launch(it); return; }
            if (it.Kind == "stack") { ShowStack(it); return; }
            it.Attention = false;
            var live = it.Windows.Where(h => Native.IsWindowVisible(h)).ToList();
            if (live.Count == 0) { Launch(it); return; }
            IntPtr fg = Native.GetForegroundWindow();
            if (live.Contains(fg) && !Native.IsIconic(fg)) { Native.ShowWindow(fg, Native.SW_MINIMIZE); return; }   // a animação gênio entra sozinha
            var target = live[0];
            if (Native.IsIconic(target) && fx != null) fx.Restore(target, () => Native.BringToFront(target));
            else Native.BringToFront(target);
        }

        void Launch(DockItem it)
        {
            string t = it.Target;
            if (st.OwnFinder && it.Kind == "app" && string.Equals(Path.GetFileName(t), "explorer.exe", StringComparison.OrdinalIgnoreCase)) { Finder.Open(null); return; }
            if (it.Kind == "app")
            {
                it.BounceStart = DateTime.Now; it.LaunchPending = true; it.LaunchWinCount = it.Windows.Count; it.BounceEnd = 0;
                StartAnim();
            }
            try
            {
                if (t.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) Process.Start("explorer.exe", t);
                else
                {
                    var psi = new ProcessStartInfo(t) { UseShellExecute = true };
                    try { string dir = Path.GetDirectoryName(t); if (Directory.Exists(dir)) psi.WorkingDirectory = dir; } catch { }
                    Process.Start(psi);
                }
            }
            catch (Exception ex)
            {
                it.LaunchPending = false; it.BounceStart = DateTime.MinValue;
                MessageBox.Show("Não foi possível abrir \"" + it.Name + "\".\n\n" + ex.Message, "Xerife Dock", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        void Pin(DockItem it)
        {
            var p = MakeAppItem(it.Name, it.Target, true);
            p.Appear = 0;
            pinned.Add(p);
            Settings.SavePinned(pinned);
            Scan(); Rebuild();
        }

        void Unpin(DockItem it)
        {
            if (it == null || !pinned.Contains(it)) return;
            pinned.Remove(it);
            Settings.SavePinned(pinned);
            Rebuild(); Scan();
        }

        void RemoveStack(DockItem it)
        {
            stacks.Remove(it);
            Settings.SaveStacks(stacks);
            Rebuild();
        }

        public void PinFromLaunchpad(string name, string target)
        {
            if (pinned.Any(p => string.Equals(p.Target, target, StringComparison.OrdinalIgnoreCase))) return;
            pinned.Add(MakeAppItem(name, target, true));
            Settings.SavePinned(pinned);
            Rebuild(); Scan();
        }

        void CloseWindows(DockItem it)
        {
            foreach (var h in it.Windows) Native.PostMessage(h, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        }

        void CheckFullscreen()
        {
            IntPtr fg = Native.GetForegroundWindow();
            bool full = false;
            if (fg != IntPtr.Zero && fg != winHwnd && fg != pillHwnd)
            {
                uint pid; Native.GetWindowThreadProcessId(fg, out pid);
                string cls = Native.ClassOf(fg);
                RECT r;
                if (pid != ownPid && cls != "Progman" && cls != "WorkerW" && Native.GetWindowRect(fg, out r))
                    full = r.Left <= mon.Left && r.Top <= mon.Top && r.Right >= mon.Right && r.Bottom >= mon.Bottom;
            }
            if (full && !fullscreenHidden) { fullscreenHidden = true; win.Hide(); pill.SetVisible(false); }
            else if (!full && fullscreenHidden) { fullscreenHidden = false; pill.SetVisible(UseGlass()); win.Show(); lastPx = int.MinValue; StartAnim(); }
        }

        // ───────────────────────── painéis ─────────────────────────
        public void OpenLaunchpad()
        {
            if (launchpad == null) launchpad = new Launchpad(PinFromLaunchpad);
            launchpad.Open(mon, dpi);
        }

        public void OpenSpotlight()
        {
            if (spotlight == null) spotlight = new Spotlight();
            spotlight.Open(mon, dpi, false);
        }

        /// <summary>Histórico da área de transferência (Alt+V): escolher um item cola no app que estava na frente.</summary>
        public void OpenClipboard()
        {
            if (spotlight == null) spotlight = new Spotlight();
            spotlight.Open(mon, dpi, true);
        }

        public void OpenSettings() { OpenSettings(false); }

        /// <summary>Abre as Configurações já na página pedida (ex.: "Notificações").</summary>
        public void OpenSettings(string page)
        {
            OpenSettings(false);
            if (settingsWin != null) settingsWin.GoTo(page);
        }

        public void OpenSettings(bool welcome)
        {
            if (Program.TestMode && settingsWin != null && settingsWin.IsLoaded) { settingsWin.Close(); settingsWin = null; }   // testes: reabre na página pedida
            if (settingsWin == null || !settingsWin.IsLoaded) settingsWin = new SettingsWindow(this, welcome);
            settingsWin.Show();
            if (settingsWin.WindowState == WindowState.Minimized) settingsWin.WindowState = WindowState.Normal;
            settingsWin.Activate();
            Native.ForceForeground(new WindowInteropHelper(settingsWin).Handle);   // sempre na frente, mesmo aberta por atalho/comando
            if (Environment.GetEnvironmentVariable("XDOCK_DEBUG") == "1")
                Program.Log("config aberta; captura do mouse no dock: " + Mouse.Captured + " | win capturado=" + win.IsMouseCaptured);
        }

        // ── bandeja do sistema (ícones do OneDrive, Discord, antivírus…) ──
        DateTime peekUntil = DateTime.MinValue;

        bool Peeking()
        {
            if (DateTime.Now < peekUntil) return true;
            // continua aberta enquanto o mouse estiver sobre a barra de tarefas
            IntPtr tray = Native.FindWindow("Shell_TrayWnd", null);
            RECT r; POINT p;
            if (peekUntil != DateTime.MinValue && tray != IntPtr.Zero && Native.GetWindowRect(tray, out r) && Native.GetCursorPos(out p)
                && p.X >= r.Left && p.X < r.Right && p.Y >= r.Top - 10 && p.Y < r.Bottom) return true;
            peekUntil = DateTime.MinValue;
            return false;
        }

        /// <summary>Mostra a barra de tarefas do Windows por alguns segundos com o foco na bandeja (Win+B).</summary>
        public void PeekTray()
        {
            peekUntil = DateTime.Now.AddSeconds(12);
            IntPtr tray = Native.FindWindow("Shell_TrayWnd", null);
            if (tray != IntPtr.Zero) Native.ShowWindow(tray, Native.SW_SHOW);
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            t.Tick += delegate { t.Stop(); Keys.Press(Keys.Win, (byte)'B'); };
            t.Start();
        }

        NotificationCenter notif;
        public void OpenNotifications(Rect anchor)
        {
            if (anchor.IsEmpty) anchor = new Rect(mon.Right / dpi - 360, mon.Top / dpi + (st.ShowMenuBar ? st.MenuBarHeight * uiScale : 0), 360, 0);
            if (notif == null) notif = new NotificationCenter();
            if (notif.IsVisible) { notif.Dismiss(); return; }
            notif.ShowAt(anchor);
        }

        /// <summary>Mission Control: todas as janelas abertas, ao vivo, lado a lado.</summary>
        public void OpenMission()
        {
            if (expose == null) expose = new Expose();
            if (expose.IsVisible) { expose.Dismiss(); return; }
            var wins = Tracker.Scan(ownPid).Select(w => w.Hwnd).Where(h => !Native.IsIconic(h)).ToList();
            if (wins.Count == 0 && VirtualDesktops.Read().Count < 2) return;
            var center = new Rect(mon.Left / dpi, mon.Top / dpi, (mon.Right - mon.Left) / dpi, (mon.Bottom - mon.Top) / dpi);
            expose.ShowFor("Mission Control", wins, center, -1, dpi);
        }

        /// <summary>App Exposé: só as janelas do app da frente.</summary>
        /// <summary>Papel novo: aplica, liga/desliga o vídeo e (se pedido) ajusta a cor de destaque.</summary>
        public void WallpaperChanged()
        {
            WallpaperPack.Apply(st);
            try { LiveWallpaper.Apply(st); } catch (Exception ex) { Program.Log("Papel em movimento: " + ex.Message); }
            if (st.WallpaperAccent && string.IsNullOrEmpty(st.WallpaperVideo))
            {
                string a = WallpaperPack.AccentFromWallpaper();
                if (a != null && a != st.Accent) { st.Accent = a; st.Save(); Apply("vidro"); }
            }
        }

        public void OpenAppExpose()
        {
            if (expose == null) expose = new Expose();
            if (expose.IsVisible) { expose.Dismiss(); return; }
            IntPtr fg = Native.GetForegroundWindow();
            uint pid; Native.GetWindowThreadProcessId(fg, out pid);
            string exe = Tracker.ExePath(pid);
            var all = Tracker.Scan(ownPid);
            var mine = all.Where(w => string.Equals(w.Exe, exe, StringComparison.OrdinalIgnoreCase)).ToList();
            if (mine.Count == 0) { OpenMission(); return; }
            var center = new Rect(mon.Left / dpi, mon.Top / dpi, (mon.Right - mon.Left) / dpi, (mon.Bottom - mon.Top) / dpi);
            string name = System.IO.Path.GetFileNameWithoutExtension(exe ?? "");
            try { var fi = System.Diagnostics.FileVersionInfo.GetVersionInfo(exe); if (!string.IsNullOrWhiteSpace(fi.FileDescription)) name = fi.FileDescription; } catch { }
            expose.ShowFor(name, mine.Select(w => w.Hwnd).ToList(), center, -1, dpi);
        }

        /// <summary>Gestos de três dedos no touchpad (opcional).</summary>
        void ApplyGestures()
        {
            try
            {
                TouchpadGestures.Debug = Environment.GetEnvironmentVariable("XDOCK_DEBUG") == "1";
                TouchpadGestures.Apply(st.Gestures, dir => win.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (dir == "cima") { if (expose == null || !expose.IsVisible) OpenMission(); }
                    else if (dir == "baixo") { if (expose != null && expose.IsVisible) expose.Dismiss(); else OpenAppExpose(); }
                    else if (dir == "esquerda") Keys.Press(Keys.Ctrl, Keys.Win, Keys.Right);   // dedos para a esquerda: vai para a Mesa da direita (como no Mac)
                    else if (dir == "direita") Keys.Press(Keys.Ctrl, Keys.Win, Keys.Left);
                })));
            }
            catch (Exception ex) { Program.Log("Gestos: " + ex.Message); }
        }

        /// <summary>Ctrl+Q (opcional): encerra o app da frente, como Cmd+Q no Mac.</summary>
        void CloseForegroundApp()
        {
            IntPtr fg = Native.GetForegroundWindow();
            uint pid; Native.GetWindowThreadProcessId(fg, out pid);
            if (pid == ownPid || Native.ClassOf(fg) == "Progman" || Native.ClassOf(fg) == "WorkerW") return;
            string exe = Tracker.ExePath(pid);
            foreach (var w in Tracker.Scan(ownPid).Where(x => x.Exe == exe)) Native.PostMessage(w.Hwnd, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        }

        // ── cantos ativos ──
        string cornerArmed;
        DateTime cornerSince;
        void HotCornerTick()
        {
            if (st.HotTL == "nenhum" && st.HotTR == "nenhum" && st.HotBL == "nenhum" && st.HotBR == "nenhum") return;
            POINT p; Native.GetCursorPos(out p);
            string corner = null;
            const int z = 2;
            if (p.X <= mon.Left + z && p.Y <= mon.Top + z) corner = "tl";
            else if (p.X >= mon.Right - 1 - z && p.Y <= mon.Top + z) corner = "tr";
            else if (p.X <= mon.Left + z && p.Y >= mon.Bottom - 1 - z) corner = "bl";
            else if (p.X >= mon.Right - 1 - z && p.Y >= mon.Bottom - 1 - z) corner = "br";
            if (corner == null)
            {
                // só rearma depois de sair de perto do canto
                if (cornerArmed != null && (p.X > mon.Left + 40 && p.X < mon.Right - 40 || p.Y > mon.Top + 40 && p.Y < mon.Bottom - 40)) cornerArmed = null;
                cornerSince = DateTime.MinValue;
                return;
            }
            if (cornerArmed == corner) return;
            if (cornerSince == DateTime.MinValue) { cornerSince = DateTime.Now; return; }
            if ((DateTime.Now - cornerSince).TotalMilliseconds < 220) return;
            cornerArmed = corner; cornerSince = DateTime.MinValue;
            string act = corner == "tl" ? st.HotTL : corner == "tr" ? st.HotTR : corner == "bl" ? st.HotBL : st.HotBR;
            switch (act)
            {
                case "launchpad": OpenLaunchpad(); break;
                case "mission": OpenMission(); break;
                case "desktop": Keys.Press(Keys.Win, (byte)'D'); break;
                case "spotlight": OpenSpotlight(); break;
                case "notificacoes": OpenNotifications(new Rect(mon.Right / dpi - 360, mon.Top / dpi + 30, 360, 0)); break;
                case "bloquear": Power.LockWorkStation(); break;
                case "protetor": ScreenSaver.Show(); break;
            }
        }

        /// <summary>Só para testes: abre a primeira pilha do Dock no modo pedido.</summary>
        public void TestStack(string mode)
        {
            var it = stacks.FirstOrDefault();
            if (it == null) return;
            string old = st.StackView; st.StackView = mode;
            if (stackPopup != null && stackPopup.IsVisible) stackPopup.Dismiss();
            if (stackFan != null && stackFan.IsVisible) stackFan.Dismiss();
            ShowStack(it);
            st.StackView = old;
        }

        void ShowStack(DockItem it)
        {
            if (stackPopup == null) stackPopup = new StackPopup();
            if (stackFan == null) stackFan = new StackFan();
            if (stackPopup.IsVisible) { stackPopup.Dismiss(); return; }
            if (stackFan.IsVisible) { stackFan.Dismiss(); return; }
            // automático (como no Mac): leque com poucos itens e Dock embaixo; grade com muitos
            string mode = st.StackView;
            if (mode == "auto")
            {
                int count = 0; try { count = Directory.EnumerateFileSystemEntries(it.Target).Take(StackFan.MaxItems + 1).Count(); } catch { }
                mode = edge == 0 && count > 0 && count <= StackFan.MaxItems ? "leque" : "grade";
            }
            if (mode == "leque" && edge != 0) mode = "grade";   // leque só sobe: com o Dock do lado, usa grade
            if (mode == "leque") stackFan.ShowFor(it.Target, ToScreenDip(IconCanvasRect(it)), st.StackSort);
            else stackPopup.ShowFor(it.Name, it.Target, ToScreenDip(IconCanvasRect(it)), edge, mode, st.StackSort);
        }

        void ShowExpose(DockItem it)
        {
            if (expose == null) expose = new Expose();
            var wins = it.Windows.Where(h => Native.IsWindowVisible(h)).ToList();
            if (wins.Count == 0) return;
            expose.ShowFor(it.Name, wins, ToScreenDip(IconCanvasRect(it)), edge, dpi);
        }

        // ───────────────────────── menus ─────────────────────────
        MenuItem Item(string header, Action click, bool isChecked = false, bool enabled = true)
        {
            var mi = new MenuItem { Header = header, IsChecked = isChecked, IsEnabled = enabled };
            if (click != null) mi.Click += delegate { click(); };
            return mi;
        }

        MenuItem Title(string text) { return new MenuItem { Header = text, IsEnabled = false, FontWeight = FontWeights.SemiBold }; }

        void ShowMenu(DockItem it)
        {
            var cm = Theme.NewMenu();
            if (it != null && it.Kind == "app")
            {
                var target = it;
                cm.Items.Add(Title(it.Name));
                if (it.Windows.Count > 0)
                {
                    cm.Items.Add(Item("Mostrar", () => Native.BringToFront(target.Windows[0])));
                    cm.Items.Add(Item("Mostrar todas as janelas", () => ShowExpose(target)));
                    cm.Items.Add(Item("Nova janela", () => Launch(target)));
                }
                else cm.Items.Add(Item("Abrir", () => Launch(target)));
                cm.Items.Add(new Separator());
                if (it.Pinned) cm.Items.Add(Item("Remover do Dock", () => Unpin(target)));
                else cm.Items.Add(Item("Manter no Dock", () => { recents.Remove(target); SaveRecents(); Pin(target); Sounds.Play("pop"); }));
                if (recents.Contains(it)) cm.Items.Add(Item("Remover dos recentes", () => { recents.Remove(target); SaveRecents(); Rebuild(); }));
                if (File.Exists(it.Target) || Directory.Exists(it.Target))
                    cm.Items.Add(Item("Mostrar no Explorador", () => Process.Start("explorer.exe", "/select,\"" + target.Target + "\"")));
                if (it.Windows.Count > 0)
                {
                    cm.Items.Add(new Separator());
                    cm.Items.Add(Item(it.Windows.Count > 1 ? "Fechar todas as janelas (" + it.Windows.Count + ")" : "Fechar", () => CloseWindows(target)));
                }
            }
            else if (it != null && it.Kind == "stack")
            {
                var target = it;
                cm.Items.Add(Title(it.Name));
                cm.Items.Add(Item("Abrir pilha", () => ShowStack(target)));
                var viewAs = new MenuItem { Header = "Ver como" };
                foreach (var v in new[] { "auto|Automático", "leque|Leque", "grade|Grade", "lista|Lista" })
                {
                    var p = v.Split('|'); string id = p[0];
                    viewAs.Items.Add(Item(p[1], () => { st.StackView = id; st.Save(); }, st.StackView == id));
                }
                cm.Items.Add(viewAs);
                var sortBy = new MenuItem { Header = "Ordenar por" };
                foreach (var v in new[] { "data|Data de modificação", "nome|Nome", "tipo|Tipo" })
                {
                    var p = v.Split('|'); string id = p[0];
                    sortBy.Items.Add(Item(p[1], () => { st.StackSort = id; st.Save(); }, st.StackSort == id));
                }
                cm.Items.Add(sortBy);
                if (Directory.Exists(it.Target)) cm.Items.Add(Item("Compartilhar o arquivo mais novo…", () =>
                {
                    var newest = StackItems.Entries(target.Target, "data", 5).FirstOrDefault(File.Exists);
                    if (newest != null) ShareSheet.File(newest);
                }));
                cm.Items.Add(Item("Abrir no Explorador", () => Process.Start("explorer.exe", "\"" + target.Target + "\"")));
                cm.Items.Add(new Separator());
                var colors = new MenuItem { Header = "Cor da pasta" };
                for (int i = 0; i < FolderArt.ColorNames.Length; i++)
                {
                    string c = FolderArt.ColorNames[i];
                    var dot = new Ellipse { Width = 11, Height = 11, Fill = new SolidColorBrush(FolderArt.Base(c)), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                    var head = new StackPanel { Orientation = Orientation.Horizontal, Children = { dot, new TextBlock { Text = FolderArt.ColorLabels[i] } } };
                    var mi = new MenuItem { Header = head, IsChecked = (target.FolderColor ?? "azul") == c };
                    mi.Click += delegate { SetStackLook(target, c == "azul" ? null : c, target.Symbol); };
                    colors.Items.Add(mi);
                }
                cm.Items.Add(colors);
                cm.Items.Add(Item(string.IsNullOrEmpty(it.Symbol) ? "Adicionar símbolo…" : "Trocar símbolo…", () =>
                {
                    string sym = InputBox.Ask(null, "Símbolo da pasta", "Um emoji ou até 2 letras (ex.: 🎬, 📷, ★, JS):", target.Symbol ?? "");
                    if (sym == null) return;
                    sym = sym.Trim();
                    if (sym.Length > 4) sym = sym.Substring(0, 4);
                    SetStackLook(target, target.FolderColor, sym.Length == 0 ? null : sym);
                }));
                if (!string.IsNullOrEmpty(it.Symbol)) cm.Items.Add(Item("Tirar símbolo", () => SetStackLook(target, target.FolderColor, null)));
                cm.Items.Add(new Separator());
                cm.Items.Add(Item("Remover do Dock", () => RemoveStack(target)));
            }
            else if (it != null && it.Kind == "trash")
            {
                cm.Items.Add(Title("Lixeira"));
                cm.Items.Add(Item("Abrir", () => Launch(trash)));
                cm.Items.Add(Item("Esvaziar Lixeira…", () => { bool had = Native.RecycleBinHasItems(); Native.SHEmptyRecycleBin(IntPtr.Zero, null, 0); RefreshLiveIcons(); if (had && !trashFull) Sounds.Play("lixeira"); }));
            }
            else
            {
                if (it != null && it.Kind == "start")
                {
                    cm.Items.Add(Item("Abrir Launchpad", OpenLaunchpad));
                    cm.Items.Add(Item("Abrir menu Iniciar do Windows", Native.PressWinKey));
                    cm.Items.Add(new Separator());
                }
                cm.Items.Add(Title("Xerife Dock"));
                cm.Items.Add(Item("Ocultar o Dock automaticamente", () => { st.AutoHide = !st.AutoHide; st.Save(); Apply("posicao"); }, st.AutoHide));
                cm.Items.Add(Item("Ampliação ao passar o mouse", () => { st.Magnify = !st.Magnify; st.Save(); Apply("tamanho"); }, st.Magnify));
                cm.Items.Add(new Separator());
                cm.Items.Add(Item("Configurações do Xerife Dock…", OpenSettings));
                cm.Items.Add(new Separator());
                cm.Items.Add(Item("Criado por Xerife Tech  ·  @xerifetech", () => OpenUrl(Channel)));
                cm.Items.Add(Item("Sair do Xerife Dock", Quit));
            }

            if (it != null && it.Kind != "start" && it.Kind != "sep")
            {
                cm.Items.Add(new Separator());
                cm.Items.Add(Item("Configurações do Xerife Dock…", OpenSettings));
            }
            menuOpen = true;
            cm.Closed += delegate { menuOpen = false; hovering = false; StartAnim(); };
            cm.Placement = PlacementMode.MousePoint;
            MenuGuard.Attach(cm);
            cm.IsOpen = true;
            StartAnim();
        }

        // ───────────────────────── configurações (aplicar ao vivo) ─────────────────────────
        /// <summary>Aplica uma mudança feita na tela de Configurações.</summary>
        public void Apply(string what)
        {
            st.Save();
            switch (what)
            {
                case "tamanho":
                case "escala":
                    PickMonitor(); fit = 1; UpdateFit(); lastEdgePx = int.MinValue; Reposition(); ApplyTheme();
                    foreach (var mb in menuBars) mb.ApplyLayout();
                    if (widgets != null) widgets.Apply(mon, dpi, uiScale);
                    break;
                case "visual":
                    ApplyTheme(); lastPx = int.MinValue; break;
                case "leve":
                    ApplyTheme(); if (fx != null) fx.ApplyMode(); lastPx = int.MinValue;
                    foreach (var mb in menuBars) mb.ApplyTheme();
                    break;
                case "barra_layout":
                    foreach (var mb in menuBars) mb.ApplyLayout(); break;
                case "barra_estilo":
                    foreach (var mb in menuBars) mb.ApplyTheme(); break;
                case "barras":
                    StopMenuBars(); if (st.ShowMenuBar) StartMenuBar(); break;
                case "vidro":
                    Theme.ResetMenus(); ApplyTheme(); lastPx = int.MinValue;
                    foreach (var mb in menuBars) mb.ApplyTheme();
                    if (widgets != null) widgets.Apply(mon, dpi, uiScale);
                    break;
                case "midia":
                    if (st.MediaControl) Media.Start(); else Media.Stop(); break;
                case "widgets":
                    if (widgets != null) widgets.Apply(mon, dpi, uiScale); break;
                case "stage":
                    if (stage != null) stage.Apply(st.StageManager); break;
                case "recentes":
                    if (!st.RecentApps) { recents.Clear(); SaveRecents(); }
                    Rebuild(); break;
                case "atalhos":
                    RegisterHotkeys(); break;
                case "papel":
                    WallpaperChanged(); break;
                case "cursor":
                    MacCursors.Apply(st.MacCursor); break;
                case "posicao":
                    int ne = EdgeOf(st.Position);
                    appBar.Remove();
                    if (ne != edge) { edge = ne; appBar = new AppBar(AppBarEdge()); appBar.PositionChanged += delegate { win.Dispatcher.BeginInvoke(new Action(() => Reposition())); }; }
                    PickMonitor();
                    lastEdgePx = int.MinValue; AL = 0; anchorU = -1;
                    Reposition();
                    break;
                case "tema":
                    light = Theme.Light; ApplyTheme();
                    foreach (var mb in menuBars) mb.RefreshTheme();
                    if (widgets != null) widgets.Apply(mon, dpi, uiScale);
                    break;
                case "icones":
                    IconStyle.UseDrawn = st.DrawnIcons; RebuildIcons(); AppCatalog.Reset(); break;
                case "icones_estilo":
                    IconLook.Mode = st.IconLook; RebuildIcons(); AppCatalog.Reset(); break;
                case "barra_itens":
                    foreach (var mb in menuBars) mb.ArrangeItems(); break;
                case "foco":
                    FocusMode.ApplyWindows(); break;
                case "encaixe":
                    WindowTiler.Margin = st.SnapMargins ? 14 : 0; Snap.ApplyWindowsSnap(); RegisterHotkeys(); break;
                case "icones_pastas":
                    try { WindowsIcons.Apply(st.MacFolderIcons); } catch (Exception ex) { Program.Log("Ícones do Windows: " + ex); MessageBox.Show("Não foi possível trocar os ícones: " + ex.Message, "Xerife Dock"); }
                    break;
                case "barra":
                    if (st.ShowMenuBar && menuBars.Count == 0) StartMenuBar();
                    else if (!st.ShowMenuBar) StopMenuBars();
                    break;
                case "barra_tarefas":
                    ApplyTaskbarMode(); break;
                case "fx":
                    if (fx != null) fx.ApplyMode(); break;
                case "gestos":
                    ApplyGestures(); break;
            }
            StartAnim();
        }

        public static bool IsAutostart()
        {
            // ligado só se a entrada apontar para ESTE .exe (instalado e portátil podem coexistir)
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                string v = k == null ? null : k.GetValue("XerifeDock") as string;
                if (string.IsNullOrEmpty(v)) return false;
                string me = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                try { return string.Equals(Path.GetFullPath(v.Trim('"')), Path.GetFullPath(me), StringComparison.OrdinalIgnoreCase); } catch { return false; }
            }
        }

        public static void SetAutostart(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (!on) k.DeleteValue("XerifeDock", false);
                else k.SetValue("XerifeDock", "\"" + System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName + "\"");
            }
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        /// <summary>Uma barra superior por monitor (ou só no principal, conforme a opção).</summary>
        void StartMenuBar()
        {
            var list = Native.Monitors();
            if (list.Count == 0) { RECT w; list.Add(new MONITORINFO { rcMonitor = Native.PrimaryMonitor(out w) }); }
            foreach (var m in st.AllMonitors ? list : list.Take(1).ToList())
            {
                try { var mb = new MenuBar(); mb.Start(st, m.rcMonitor); menuBars.Add(mb); }
                catch (Exception ex) { Program.Log("Barra superior: " + ex); }
            }
        }

        void StopMenuBars()
        {
            foreach (var mb in menuBars) mb.Stop();
            menuBars.Clear();
        }

        public static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }

        public void Quit()
        {
            if (!st.ChannelOpened) { st.ChannelOpened = true; st.Save(); OpenUrl(Channel); }
            Application.Current.Shutdown();
        }

        public void Cleanup()
        {
            try { if (scanTimer != null) scanTimer.Stop(); } catch { }
            try { appBar.Remove(); } catch { }
            try { if (hotkeys != null) hotkeys.Clear(); } catch { }
            if (fx != null) fx.Stop();
            try { QuickLook.Uninstall(); } catch { }
            try { CmdKeys.Uninstall(); } catch { }
            try { TouchpadGestures.Apply(false, null); } catch { }  try { LiveWallpaper.Stop(); } catch { }
            StopMenuBars();
            try { Notifications.Stop(); Snap.Stop(); DesktopMenu.Stop(); FocusMode.Restore(); ScreenSaver.Hide(); } catch { }
            try { Media.Stop(); ClipboardHistory.Stop(); if (widgets != null) widgets.Close(); if (stage != null) stage.Apply(false); } catch { }
            if (pill != null) pill.Close();
            Taskbar.RestoreAll();
        }

        // ───────────────────────── tema ─────────────────────────
        bool transp = Native.TransparencyOn();
        bool UseGlass() { return !st.Lite && transp; }

        void CheckTheme()
        {
            bool l = Theme.Light, g = Native.TransparencyOn();
            if (g != transp) { transp = g; if (l == light) ApplyTheme(); }
            if (l != light)
            {
                light = l; ApplyTheme();
                if (st.WallpaperMode == "auto") WallpaperPack.Apply(st);   // papel claro/escuro acompanha o tema
            }
        }

        Brush DotBrush() { return new SolidColorBrush(light ? Color.FromArgb(200, 0, 0, 0) : Color.FromArgb(230, 255, 255, 255)); }
        Brush SepBrush() { return new SolidColorBrush(light ? Color.FromArgb(60, 0, 0, 0) : Color.FromArgb(70, 255, 255, 255)); }

        void ApplyTheme()
        {
            // opacidade ajustável; no modo leve (sem vidro) o fundo fica mais sólido
            double k = st.BgOpacityPct / 100.0 * (UseGlass() ? 1.0 : 1.8);
            Func<int, byte> A = a => (byte)Math.Max(0, Math.Min(255, a * k * Glass.TintFactor));
            if (pill != null) pill.SetVisible(UseGlass() && !fullscreenHidden);
            bool liquid = Theme.Liquid;
            pillBg.BorderThickness = new Thickness(liquid ? 1.2 : 1);
            if (light)
            {
                pillBg.Background = liquid ? Glass.Fill(true, k) : new LinearGradientBrush(Color.FromArgb(A(150), 255, 255, 255), Color.FromArgb(A(110), 240, 240, 245), 90);
                pillBg.BorderBrush = liquid ? Glass.Rim(true) : new LinearGradientBrush(Color.FromArgb(230, 255, 255, 255), Color.FromArgb(90, 255, 255, 255), 90);
                label.Background = new SolidColorBrush(Color.FromArgb(240, 246, 246, 248));
                label.BorderBrush = new SolidColorBrush(Color.FromArgb(30, 0, 0, 0));
                labelText.Foreground = new SolidColorBrush(Color.FromArgb(230, 0, 0, 0));
            }
            else
            {
                pillBg.Background = liquid ? Glass.Fill(false, k) : new LinearGradientBrush(Color.FromArgb(A(120), 70, 70, 74), Color.FromArgb(A(110), 30, 30, 32), 90);
                pillBg.BorderBrush = liquid ? Glass.Rim(false) : new LinearGradientBrush(Color.FromArgb(110, 255, 255, 255), Color.FromArgb(35, 255, 255, 255), 90);
                label.Background = new SolidColorBrush(Color.FromArgb(235, 40, 40, 42));
                label.BorderBrush = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255));
                labelText.Foreground = new SolidColorBrush(Color.FromArgb(245, 255, 255, 255));
            }
            foreach (var it in all)
            {
                if (it.Dot != null) it.Dot.Fill = DotBrush();
                if (it.IsSep && it.Vis is Rectangle) ((Rectangle)it.Vis).Fill = SepBrush();
            }
        }

        static BitmapSource GenericIcon(string name)
        {
            string letter = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
            return IconStyle.Compose(IconStyle.Px, (dc, r) =>
            {
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(140, 146, 160), Color.FromRgb(80, 84, 96), 90), null, r);
                var ft = new FormattedText(letter, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Semibold"), r.Width * 0.5, Brushes.White, 1.0);
                dc.DrawText(ft, new Point(r.X + (r.Width - ft.Width) / 2, r.Y + (r.Height - ft.Height) / 2));
            });
        }
    }
}
