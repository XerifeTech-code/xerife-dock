using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace XerifeDock
{
    /// <summary>Barra superior no estilo macOS: menu do sistema, app ativo, menus, status e relógio.</summary>
    public class MenuBar
    {
        public const double BarH = 30;

        Window bar;
        Settings st;
        readonly System.Collections.Generic.List<KeyValuePair<DateTime, int>> batteryLog = new System.Collections.Generic.List<KeyValuePair<DateTime, int>>();
        DateTime lastBatteryLog = DateTime.MinValue;
        readonly AppBar appBar = new AppBar(1);
        RECT mon;
        double dpi = 1;
        bool light, fullscreenHidden;
        readonly SolidColorBrush fg = new SolidColorBrush(Colors.White);
        Brush hoverBrush, pressBrush;

        TextBlock appName, clockText, batteryText;
        Border wifiItem, batteryItem, volumeItem;
        ContentControl wifiHost, batteryHost, volumeHost;
        string wifiKey, batteryKey, volumeKey;

        readonly List<Border> items = new List<Border>();
        Border lastMenuOwner;
        IntPtr barHwnd, lastApp;
        string lastExe;
        readonly uint ownPid = (uint)Process.GetCurrentProcess().Id;
        readonly Dictionary<string, string> names = new Dictionary<string, string>();
        readonly CultureInfo pt = new CultureInfo("pt-BR");

        DispatcherTimer timer;
        int tick;
        NetStatus net = new NetStatus();
        int netBusy;
        ControlCenter cc;
        EventHandler displayHandler;
        UserPreferenceChangedEventHandler prefHandler;

        public static bool ReadLight()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object v = k == null ? null : k.GetValue("SystemUsesLightTheme");
                    return v is int && (int)v == 1;
                }
            }
            catch { return false; }
        }

        /// <param name="monitor">Monitor desta barra (uma barra por monitor, como no macOS).</param>
        public void Start(Settings settings, RECT monitor)
        {
            st = settings;
            light = Theme.Light;
            RECT w;
            RECT pm = Native.PrimaryMonitor(out w);
            mon = monitor;
            dpi = (pm.Right - pm.Left) / SystemParameters.PrimaryScreenWidth;

            Build();
            ApplyTheme();
            ApplyLayout();
            bar.Show();
            ApplyTheme();
            Update();

            appBar.PositionChanged += delegate { bar.Dispatcher.BeginInvoke(new Action(Position)); };
            prefHandler = delegate { bar.Dispatcher.BeginInvoke(new Action(() => { RefreshTheme(); probeTick = 0; })); };
            SystemEvents.UserPreferenceChanged += prefHandler;

            timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += delegate { Update(); };
            timer.Start();
            reactTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            reactTimer.Tick += delegate { ReactTick(); };
            reactTimer.Start();
            ReactTick();
        }

        // ───────────────────────── barra reativa (transparente como no macOS) ─────────────────────────
        DispatcherTimer reactTimer;
        bool solidNow, wallLight;
        int probeTick, probeBusy;
        readonly SolidColorBrush bgBrush = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        Border mediaItem;
        TextBlock mediaGlyph;

        bool Reactive { get { return st != null && st.MenuBarStyle == "reativa" && !st.Lite; } }
        bool Clear { get { return Reactive && !solidNow; } }

        /// <summary>Transparente sobre o papel de parede; vira vidro quando uma janela maximizada encosta na barra.</summary>
        void ReactTick()
        {
            if (fullscreenHidden) return;
            bool s = Reactive && WindowTouchesBar();
            if (s != solidNow) { solidNow = s; ApplyTheme(); }
            if (!Clear) return;
            // o texto fica preto ou branco conforme o brilho do papel de parede atrás da barra
            if (probeTick++ % 7 != 0 || Interlocked.Exchange(ref probeBusy, 1) != 0) return;
            var r = new RECT { Left = mon.Left, Top = mon.Top, Right = mon.Right, Bottom = mon.Top + Math.Max(8, (int)Math.Round(BarHeight * dpi)) };
            ThreadPool.QueueUserWorkItem(delegate
            {
                double lum = ScreenProbe.Luminance(r);
                bar.Dispatcher.BeginInvoke(new Action(() =>
                {
                    probeBusy = 0;
                    if (lum < 0) return;
                    bool wl = wallLight ? lum > 0.50 : lum > 0.62;   // com folga, para não ficar trocando
                    if (wl != wallLight) { wallLight = wl; ApplyTheme(); }
                }));
            });
        }

        bool WindowTouchesBar()
        {
            int barBottom = mon.Top + (int)Math.Round(BarHeight * dpi);
            int monW = mon.Right - mon.Left;
            bool hit = false;
            Native.EnumWindows(delegate (IntPtr h, IntPtr l)
            {
                if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
                RECT r;
                if (!Native.GetWindowRect(h, out r) || r.Top > barBottom + 2 || r.Bottom < barBottom + 40) return true;
                int ow = Math.Min(r.Right, mon.Right) - Math.Max(r.Left, mon.Left);
                if (ow < monW * 0.9 && !(Native.IsZoomed(h) && ow > monW * 0.5)) return true;
                if ((Native.GetWindowLong(h, Native.GWL_EXSTYLE) & Native.WS_EX_TOOLWINDOW) != 0 || Native.GetWindowTextLength(h) == 0) return true;
                uint pid; Native.GetWindowThreadProcessId(h, out pid);
                if (pid == ownPid) return true;
                int cloaked;
                if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                string cls = Native.ClassOf(h);
                if (cls == "Progman" || cls == "WorkerW") return true;
                hit = true;
                return false;
            }, IntPtr.Zero);
            return hit;
        }

        public void Stop()
        {
            try
            {
                if (timer != null) timer.Stop();
                if (reactTimer != null) reactTimer.Stop();
                LiveActivities.Changed -= UpdateActivity;
                FocusMode.Changed -= UpdateFocus;
                SystemEvents.UserPreferenceChanged -= prefHandler;
                appBar.Remove();
                if (cc != null) cc.Close();
                if (bar != null) bar.Close();
            }
            catch { }
        }

        // ───────────────────────── montagem ─────────────────────────
        void Build()
        {
            bar = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false, Topmost = true, ShowActivated = false, Title = "Xerife Dock (barra superior)",
                FontFamily = Theme.UiFont, FontSize = 13, Foreground = fg, Background = bgBrush
            };
            TextOptions.SetTextFormattingMode(bar, TextFormattingMode.Display);
            bar.SourceInitialized += delegate
            {
                barHwnd = new WindowInteropHelper(bar).Handle;
                Native.AddExStyle(barHwnd, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
                ApplyTheme();
            };

            var dock = new DockPanel { LastChildFill = true, Margin = new Thickness(6, 0, 6, 0) };
            content = dock;
            right = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(right, Dock.Right);
            dock.Children.Add(right);
            var left = new StackPanel { Orientation = Orientation.Horizontal };
            dock.Children.Add(left);
            dock.LayoutTransform = barScale;
            bar.Content = dock;

            // esquerda
            var logo = Item(Icones.Windows(fg), b => ShowMenu(b, SystemMenu()));
            logo.Padding = new Thickness(12, 0, 12, 0);
            left.Children.Add(logo);
            appName = new TextBlock { FontWeight = FontWeights.Bold, Text = "Área de Trabalho" };
            left.Children.Add(Item(appName, b => ShowMenu(b, AppMenu())));
            left.Children.Add(menuTitles);
            SetMenus(null);

            // direita
            // ⌃ = ícones da bandeja do Windows (OneDrive, Discord, antivírus…), mesmo com a barra de tarefas oculta
            // atividades ao vivo (temporizador, cronômetro, downloads) e Foco
            activityText = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0) };
            activityGlyph = new TextBlock { FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            activityItem = Item(new StackPanel { Orientation = Orientation.Horizontal, Children = { activityGlyph, activityText } }, b => ShowMenu(b, ActivityMenu()));
            activityItem.Visibility = Visibility.Collapsed;
            rightItems["atividades"] = activityItem;
            focusItem = Item(new TextBlock { FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 14, Text = "\uE708" }, b => ShowMenu(b, FocusMenu()));
            focusItem.Visibility = Visibility.Collapsed;
            rightItems["foco"] = focusItem;
            rightItems["bandeja"] = Item(Icones.Chevron(fg), b => DockController.Instance.PeekTray());
            rightItems["busca"] = Item(Icones.Search(fg), b => DockController.Instance.OpenSpotlight());
            // "Tocando agora": aparece quando algum app está com música ou vídeo
            mediaGlyph = new TextBlock { FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 14, Text = "" };
            mediaItem = Item(mediaGlyph, b => ShowMenu(b, MediaMenu()));
            mediaItem.Visibility = Visibility.Collapsed;
            rightItems["midia"] = mediaItem;
            wifiHost = new ContentControl { Focusable = false };
            wifiItem = Item(wifiHost, b => ToggleCC());
            rightItems["wifi"] = wifiItem;
            batteryText = new TextBlock { FontSize = 12, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            batteryHost = new ContentControl { Focusable = false, VerticalAlignment = VerticalAlignment.Center };
            var bp = new StackPanel { Orientation = Orientation.Horizontal, Children = { batteryText, batteryHost } };
            batteryItem = Item(bp, b => ShowMenu(b, BatteryMenu()));
            rightItems["bateria"] = batteryItem;
            volumeHost = new ContentControl { Focusable = false };
            volumeItem = Item(volumeHost, b => ToggleCC());
            rightItems["som"] = volumeItem;
            rightItems["controle"] = Item(Icones.ControlCenter(fg), b => ToggleCC());
            clockText = new TextBlock();
            var clock = Item(clockText, b => DockController.Instance.OpenNotifications(new Rect(bar.Left + bar.Width - 360, bar.Top + bar.Height, 360, 0)));
            clock.Padding = new Thickness(9, 0, 4, 0);
            clockItem = clock;
            ArrangeItems();
            LiveActivities.Changed += UpdateActivity;
            FocusMode.Changed += UpdateFocus;
        }

        StackPanel right;
        readonly Dictionary<string, Border> rightItems = new Dictionary<string, Border>();
        Border clockItem, activityItem, focusItem;
        TextBlock activityText, activityGlyph;
        public static readonly string[] ItemIds = { "atividades", "bandeja", "busca", "midia", "foco", "wifi", "bateria", "som", "controle" };
        public static readonly string[] ItemNames = { "Atividades ao vivo (temporizador, downloads)", "Bandeja do Windows (⌃)", "Busca (Spotlight)", "Tocando agora", "Foco", "Wi-Fi", "Bateria", "Som", "Central de Controle" };

        /// <summary>Itens da direita na ordem escolhida em Configurações › Barra superior (o relógio fica sempre no fim).</summary>
        public void ArrangeItems()
        {
            right.Children.Clear();
            foreach (var raw in (st != null ? st.MenuBarItems : string.Join(",", ItemIds)).Split(','))
            {
                Border b;
                if (rightItems.TryGetValue(raw.Trim(), out b) && b.Parent == null) right.Children.Add(b);
            }
            right.Children.Add(clockItem);
            UpdateActivity(); UpdateFocus();
        }

        void UpdateActivity()
        {
            if (bar == null) return;
            if (!bar.Dispatcher.CheckAccess()) { bar.Dispatcher.BeginInvoke(new Action(UpdateActivity)); return; }
            var l = LiveActivities.Current;
            if (l.Count == 0) { activityItem.Visibility = Visibility.Collapsed; return; }
            var a = l[0];
            activityGlyph.Text = a.Glyph; activityText.Text = a.Text + (l.Count > 1 ? "  +" + (l.Count - 1) : "");
            activityItem.Visibility = Visibility.Visible;
        }

        void UpdateFocus()
        {
            if (bar == null) return;
            if (!bar.Dispatcher.CheckAccess()) { bar.Dispatcher.BeginInvoke(new Action(UpdateFocus)); return; }
            focusItem.Visibility = FocusMode.Active ? Visibility.Visible : Visibility.Collapsed;
            focusItem.ToolTip = FocusMode.Active ? "Foco: " + FocusMode.Name : null;
        }

        ContextMenu ActivityMenu()
        {
            var cm = NewMenu();
            if (LiveActivities.TimerRunning)
            {
                cm.Items.Add(MI("Temporizador", null, null, false));
                cm.Items.Add(MI(LiveActivities.TimerPaused ? "Continuar" : "Pausar", null, LiveActivities.PauseTimer));
                cm.Items.Add(MI("Cancelar", null, LiveActivities.StopTimer));
                cm.Items.Add(new Separator());
            }
            if (LiveActivities.StopwatchOn)
            {
                cm.Items.Add(MI("Cronômetro", null, null, false));
                cm.Items.Add(MI(LiveActivities.StopwatchRunning ? "Pausar" : "Continuar", null, LiveActivities.ToggleStopwatch));
                cm.Items.Add(MI("Zerar", null, LiveActivities.ResetStopwatch));
                cm.Items.Add(new Separator());
            }
            foreach (var a in LiveActivities.Current.Where(x => x.Kind == "download")) cm.Items.Add(MI("Baixando: " + a.Text, null, null, false));
            cm.Items.Add(MI("Abrir Downloads", null, () => Open(Native.KnownFolder(Native.FolderDownloads))));
            return cm;
        }

        ContextMenu FocusMenu()
        {
            var cm = NewMenu();
            for (int i = 0; i < FocusMode.Ids.Length; i++)
            {
                string id = FocusMode.Ids[i];
                var m = MI(FocusMode.Names[i], null, () => FocusMode.Set(id));
                m.IsChecked = st.Focus == id;
                cm.Items.Add(m);
            }
            cm.Items.Add(new Separator());
            cm.Items.Add(MI("Configurações de Foco…", null, () => DockController.Instance.OpenSettings("Notificações")));
            return cm;
        }

        Border Item(UIElement content, Action<Border> click)
        {
            var b = new Border
            {
                Child = content, Padding = new Thickness(9, 0, 9, 0), Margin = new Thickness(1, 3, 1, 3),
                CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Stretch
            };
            var fe = content as FrameworkElement;
            if (fe != null) fe.VerticalAlignment = VerticalAlignment.Center;
            b.MouseEnter += delegate { if (b.Tag == null) b.Background = hoverBrush; };
            b.MouseLeave += delegate { if (b.Tag == null) b.Background = Brushes.Transparent; };
            b.MouseLeftButtonDown += (s, e) => { b.Uid = "down"; e.Handled = true; };
            b.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                bool pressedHere = b.Uid == "down";
                b.Uid = "";
                if (!pressedHere) return;   // só conta clique que começou neste item
                // clique no mesmo título que acabou de fechar o menu: só fecha (como no macOS)
                if (b == lastMenuOwner && (DateTime.Now - MenuGuard.LastAutoClose).TotalMilliseconds < 400) return;
                try { click(b); } catch (Exception ex) { Program.Log("barra: " + ex); }
            };
            items.Add(b);
            return b;
        }

        // escala: altura e fonte configuráveis × escala automática da resolução (1080p, 1440p, 4K, 8K…)
        double scale = 1;
        readonly ScaleTransform barScale = new ScaleTransform(1, 1);
        double BarHeight { get { return (st != null ? st.MenuBarHeight : BarH) * scale; } }

        public void ApplyLayout()
        {
            scale = st != null ? st.Scale((mon.Bottom - mon.Top) / dpi) : 1;
            barScale.ScaleX = barScale.ScaleY = scale;
            bar.FontSize = st != null ? st.MenuBarFont : 13;
            Position();
        }

        void Position()
        {
            int hPx = (int)Math.Round(BarHeight * dpi);
            RECT r = appBar.Set(mon, hPx);
            bar.Left = r.Left / dpi; bar.Top = r.Top / dpi;
            bar.Width = (r.Right - r.Left) / dpi; bar.Height = hPx / dpi;
        }

        FrameworkElement content;

        public void ApplyTheme()
        {
            bool clear = Clear;
            bool solid = st != null && (st.MenuBarStyle == "solida" || st.Lite);
            bool textDark = clear ? wallLight : light;
            fg.Color = textDark ? Color.FromArgb(235, 0, 0, 0) : Color.FromArgb(245, 255, 255, 255);
            Color bg;
            if (clear) bg = Color.FromArgb(1, 0, 0, 0);   // 1/255: invisível, mas ainda recebe cliques
            else if (solid) bg = light ? Color.FromArgb(250, 244, 244, 247) : Color.FromArgb(250, 28, 28, 32);
            else if (Theme.Liquid) bg = light ? Color.FromArgb(Glass.Alpha(88), 250, 250, 252) : Color.FromArgb(Glass.Alpha(72), 18, 18, 22);
            else bg = light ? Color.FromArgb(Glass.Alpha(120), 246, 246, 248) : Color.FromArgb(Glass.Alpha(95), 16, 16, 20);
            bgBrush.BeginAnimation(SolidColorBrush.ColorProperty, new System.Windows.Media.Animation.ColorAnimation(bg, TimeSpan.FromMilliseconds(220)));
            if (barHwnd != IntPtr.Zero) { if (clear || solid) Native.DisableBlur(barHwnd); else Native.EnableBlur(barHwnd); }
            // sem fundo, uma sombra leve mantém o texto legível sobre qualquer papel de parede
            if (content != null)
                content.Effect = clear ? new System.Windows.Media.Effects.DropShadowEffect { Color = textDark ? Colors.White : Colors.Black, BlurRadius = 5, ShadowDepth = 0, Opacity = textDark ? 0.4 : 0.55 } : null;
            hoverBrush = new SolidColorBrush(textDark ? Color.FromArgb(30, 0, 0, 0) : Color.FromArgb(48, 255, 255, 255));
            pressBrush = new SolidColorBrush(textDark ? Color.FromArgb(50, 0, 0, 0) : Color.FromArgb(70, 255, 255, 255));
        }

        ContextMenu MediaMenu()
        {
            var cm = NewMenu();
            var m = Media.Current ?? new MediaState();
            var info = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
            var art = new Border { Width = 52, Height = 52, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 12, 0), Background = new SolidColorBrush(Color.FromArgb(50, 128, 128, 128)) };
            if (m.Art != null) art.Background = new ImageBrush(m.Art) { Stretch = Stretch.UniformToFill };
            else art.Child = new TextBlock { Text = "", FontFamily = mediaGlyph.FontFamily, FontSize = 22, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.7 };
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = 210 };
            texts.Children.Add(new TextBlock { Text = string.IsNullOrEmpty(m.Title) ? "Tocando agora" : m.Title, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            if (!string.IsNullOrEmpty(m.Artist)) texts.Children.Add(new TextBlock { Text = m.Artist, Opacity = 0.7, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
            if (!string.IsNullOrEmpty(m.App)) texts.Children.Add(new TextBlock { Text = m.App, Opacity = 0.5, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis });
            info.Children.Add(art); info.Children.Add(texts);
            cm.Items.Add(new MenuItem { Header = info, StaysOpenOnClick = true });

            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Width = 270 };
            TextBlock play = null;
            Func<string, string, double, FrameworkElement> btn = (glyph, cmd, size) =>
            {
                var t = new TextBlock { Text = glyph, FontFamily = mediaGlyph.FontFamily, FontSize = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                var b = new Border { Width = 90, Height = 34, Background = Brushes.Transparent, Child = t, Cursor = Cursors.Hand };
                b.MouseLeftButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    Media.Command(cmd);
                    if (cmd == "alternar" && play != null) play.Text = play.Text == "" ? "" : "";
                };
                if (cmd == "alternar") play = t;
                return b;
            };
            row.Children.Add(btn("", "anterior", 15));
            row.Children.Add(btn(m.Playing ? "" : "", "alternar", 19));
            row.Children.Add(btn("", "proxima", 15));
            cm.Items.Add(new MenuItem { Header = row, StaysOpenOnClick = true });
            return cm;
        }

        // ───────────────────────── atualização ─────────────────────────
        void Update()
        {
            tick++;
            // destaque de "passar o mouse" nunca fica preso
            foreach (var it in items)
                if (it.Tag == null && !it.IsMouseOver && it.Background != Brushes.Transparent) it.Background = Brushes.Transparent;
            string d = DateTime.Now.ToString("ddd d 'de' MMM", pt).Replace(".", "");
            clockText.Text = char.ToUpper(d[0]) + d.Substring(1) + "   " + DateTime.Now.ToString(st != null && st.ShowSeconds ? "HH:mm:ss" : "HH:mm", pt);

            UpdateApp();

            var media = st != null && st.MediaControl ? Media.Current : null;
            bool hasMedia = media != null && media.Has;
            if (mediaItem.Visibility != (hasMedia ? Visibility.Visible : Visibility.Collapsed)) mediaItem.Visibility = hasMedia ? Visibility.Visible : Visibility.Collapsed;
            if (hasMedia) mediaGlyph.Opacity = media.Playing ? 1 : 0.55;

            int p, mins; bool ch;
            bool hasBat = Power.Battery(out p, out ch, out mins);
            batteryItem.Visibility = hasBat ? Visibility.Visible : Visibility.Collapsed;
            string bk = p + "|" + ch;
            if (hasBat) LogBattery(p);
            if (hasBat && bk != batteryKey) { batteryKey = bk; batteryHost.Content = Icones.Battery(fg, p, ch); batteryText.Text = p + "%"; }

            bool mute; float v = Audio.GetVolume(out mute);
            volumeItem.Visibility = v >= 0 ? Visibility.Visible : Visibility.Collapsed;
            string vk = (mute || v <= 0.001 ? 0 : v < 0.34 ? 1 : v < 0.67 ? 2 : 3).ToString();
            if (v >= 0 && vk != volumeKey) { volumeKey = vk; volumeHost.Content = Icones.Speaker(fg, v, mute); }

            if ((tick == 1 || tick % 15 == 0) && Interlocked.Exchange(ref netBusy, 1) == 0)
                ThreadPool.QueueUserWorkItem(delegate
                {
                    var n = NetStatus.Read();
                    bar.Dispatcher.BeginInvoke(new Action(() => { net = n; netBusy = 0; UpdateWifi(); }));
                });
            UpdateWifi();
            CheckFullscreen();
        }

        void UpdateWifi()
        {
            string key = net.WifiConnected ? "w" + (net.Signal >= 67 ? 3 : net.Signal >= 34 ? 2 : 1) : net.Ethernet ? "e" : "x";
            if (key == wifiKey) return;
            wifiKey = key;
            wifiHost.Content = net.Ethernet && !net.WifiConnected ? (FrameworkElement)Icones.Ethernet(fg) : Icones.Wifi(fg, net.WifiConnected ? key[1] - '0' : -1);
        }

        void UpdateApp()
        {
            IntPtr h = Native.GetForegroundWindow();
            if (h == IntPtr.Zero) return;
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            if (pid == ownPid) return;
            lastApp = h;
            string cls = Native.ClassOf(h);
            string name;
            string exe = Tracker.ExePath(pid);
            lastExe = exe;
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") name = "Área de Trabalho";
            else if (exe == null) name = Native.TitleOf(h);
            else if (exe.EndsWith("applicationframehost.exe")) name = Native.TitleOf(h);
            else if (exe.EndsWith(@"\explorer.exe")) name = "Explorador de Arquivos";
            else if (!names.TryGetValue(exe, out name)) { name = Tracker.FriendlyName(exe); names[exe] = name; }
            if (string.IsNullOrWhiteSpace(name)) name = "Área de Trabalho";
            if (name.Length > 36) name = name.Substring(0, 34) + "…";
            if (appName.Text != name) appName.Text = name;
            if (h != menusFor) { menusFor = h; SetMenus(h); }
        }

        // ── menus do app: os de verdade (menu clássico do programa) ou os padrão ──
        readonly StackPanel menuTitles = new StackPanel { Orientation = Orientation.Horizontal };
        IntPtr menusFor;
        string menusKey;
        static readonly string[] StdTitles = { "Arquivo", "Editar", "Visualizar", "Janela", "Ajuda" };

        void SetMenus(IntPtr? h)
        {
            var real = h.HasValue && (st == null || st.RealMenus) ? AppMenus.Titles(h.Value) : new List<string>();
            string key = real.Count > 0 ? string.Join("|", real.ToArray()) : "";
            if (h.HasValue && Environment.GetEnvironmentVariable("XDOCK_DEBUG") == "1") Program.Log("menus: janela " + h.Value + " (" + Native.ClassOf(h.Value) + ") → " + (key.Length > 0 ? key : "sem menu clássico"));
            if (key == menusKey && menuTitles.Children.Count > 0) return;
            menusKey = key;
            menuTitles.Children.Clear();
            if (real.Count == 0)
            {
                foreach (var t in StdTitles)
                {
                    string title = t;
                    menuTitles.Children.Add(Item(new TextBlock { Text = title }, b => ShowMenu(b, StdMenu(title))));
                }
                return;
            }
            IntPtr win = h.Value;
            foreach (var t in real)
            {
                string title = t;
                menuTitles.Children.Add(Item(new TextBlock { Text = title }, b =>
                {
                    var cm = NewMenu();
                    if (!AppMenus.Fill(win, title, cm.Items, (w, id) => After(60, () => { Native.BringToFront(w); AppMenus.Command(w, id); })))
                        cm = StdMenu(title);
                    ShowMenu(b, cm);
                }));
            }
            // "Janela" do Dock sempre no fim (minimizar, encaixar…), como no macOS
            if (!real.Contains("Janela")) menuTitles.Children.Add(Item(new TextBlock { Text = "Janela" }, b => ShowMenu(b, StdMenu("Janela"))));
        }

        void CheckFullscreen()
        {
            IntPtr f = Native.GetForegroundWindow();
            bool full = false;
            if (f != IntPtr.Zero)
            {
                uint pid; Native.GetWindowThreadProcessId(f, out pid);
                string cls = Native.ClassOf(f);
                RECT r;
                if (pid != ownPid && cls != "Progman" && cls != "WorkerW" && Native.GetWindowRect(f, out r))
                    full = r.Left <= mon.Left && r.Top <= mon.Top && r.Right >= mon.Right && r.Bottom >= mon.Bottom;
            }
            if (full && !fullscreenHidden) { fullscreenHidden = true; bar.Hide(); }
            else if (!full && fullscreenHidden) { fullscreenHidden = false; bar.Show(); }
        }

        // ───────────────────────── menus ─────────────────────────
        static ContextMenu NewMenu() { return Theme.NewMenu(); }

        public void RefreshTheme()
        {
            bool l = Theme.Light;
            light = l; ApplyTheme();
        }

        void LogBattery(int p)
        {
            if ((DateTime.Now - lastBatteryLog).TotalSeconds < 60) return;
            lastBatteryLog = DateTime.Now;
            batteryLog.Add(new KeyValuePair<DateTime, int>(DateTime.Now, p));
            batteryLog.RemoveAll(x => (DateTime.Now - x.Key).TotalHours > 12);
        }

        /// <summary>Gráfico da carga da bateria desde que o dock abriu (até 12 h).</summary>
        FrameworkElement BatteryChart()
        {
            double w = 230, h = 60;
            var c = new Canvas { Width = w, Height = h, Margin = new Thickness(0, 4, 0, 4) };
            var grid = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128));
            for (int i = 0; i <= 4; i++) c.Children.Add(new System.Windows.Shapes.Line { X1 = 0, X2 = w, Y1 = h * i / 4, Y2 = h * i / 4, Stroke = grid, StrokeThickness = 1 });
            if (batteryLog.Count >= 2)
            {
                var t0 = batteryLog[0].Key; double span = Math.Max(1, (batteryLog[batteryLog.Count - 1].Key - t0).TotalMinutes);
                var poly = new System.Windows.Shapes.Polyline { Stroke = new SolidColorBrush(Color.FromRgb(48, 209, 88)), StrokeThickness = 2 };
                foreach (var kv in batteryLog) poly.Points.Add(new Point((kv.Key - t0).TotalMinutes / span * w, h - kv.Value / 100.0 * h));
                c.Children.Add(poly);
            }
            else c.Children.Add(new TextBlock { Text = "Coletando dados…", Opacity = 0.6, Margin = new Thickness(6, 20, 0, 0) });
            return c;
        }

        static MenuItem MI(string header, string gesture, Action a, bool enabled = true)
        {
            var m = new MenuItem { Header = header, InputGestureText = gesture ?? "", IsEnabled = enabled };
            if (a != null) m.Click += delegate { a(); };
            return m;
        }

        void ShowMenu(Border owner, ContextMenu cm)
        {
            cm.PlacementTarget = owner;
            cm.Placement = PlacementMode.Bottom;
            cm.VerticalOffset = 4;
            cm.HorizontalOffset = -6;
            owner.Tag = "open"; owner.Background = pressBrush;
            lastMenuOwner = owner;
            cm.Closed += delegate { owner.Tag = null; owner.Background = Brushes.Transparent; };
            MenuGuard.Attach(cm);
            cm.IsOpen = true;
        }

        /// <summary>Volta o foco para o app que estava ativo e envia o atalho de teclado.</summary>
        void ToApp(params byte[] keys)
        {
            IntPtr target = lastApp;
            After(60, () =>
            {
                if (target != IntPtr.Zero) Native.BringToFront(target);
                After(70, () => Keys.Press(keys));
            });
        }

        void WithApp(Action<IntPtr> a)
        {
            IntPtr target = lastApp;
            After(40, () => { if (target != IntPtr.Zero) a(target); });
        }

        static void After(int ms, Action a)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += delegate { t.Stop(); a(); };
            t.Start();
        }

        static void Open(string target)
        {
            try
            {
                if (target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) Process.Start("explorer.exe", target);
                else Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Xerife Dock", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        static bool Confirm(string text)
        {
            return MessageBox.Show(text, "Xerife Dock", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        static void Run(string exe, string args)
        {
            try { Process.Start(new ProcessStartInfo(exe, args) { CreateNoWindow = true, UseShellExecute = false }); } catch { }
        }

        ContextMenu SystemMenu()
        {
            var cm = NewMenu();
            cm.Items.Add(MI("Sobre este PC", null, () => AboutPc.Open(DockController.Instance)));
            cm.Items.Add(MI("Configurações do Xerife Dock…", null, () => DockController.Instance.OpenSettings()));
            cm.Items.Add(new Separator());
            cm.Items.Add(MI("Ajustes do Sistema…", null, () => DockController.Instance.OpenSettings("Geral")));
            cm.Items.Add(MI("Configurações do Windows…", null, () => Open("ms-settings:")));
            cm.Items.Add(MI("Microsoft Store…", null, () => Open(@"shell:AppsFolder\Microsoft.WindowsStore_8wekyb3d8bbwe!App")));
            cm.Items.Add(new Separator());
            cm.Items.Add(RecentItems.Menu());
            cm.Items.Add(new Separator());
            cm.Items.Add(MI("Finder", null, () => Finder.Open(null)));
            cm.Items.Add(MI("Monitor de Atividade", null, ActivityMonitor.Open));
            cm.Items.Add(MI("Forçar Encerrar…", "Ctrl+Shift+Esc", () => Open("taskmgr.exe")));
            cm.Items.Add(new Separator());
            cm.Items.Add(MI("Suspender", null, () => Power.SetSuspendState(false, false, false)));
            cm.Items.Add(MI("Reiniciar…", null, () => { if (Confirm("Deseja reiniciar o computador agora?\n\nSalve seus trabalhos antes.")) Run("shutdown", "/r /t 0"); }));
            cm.Items.Add(MI("Desligar…", null, () => { if (Confirm("Deseja desligar o computador agora?\n\nSalve seus trabalhos antes.")) Run("shutdown", "/s /t 0"); }));
            cm.Items.Add(new Separator());
            cm.Items.Add(MI("Bloquear Tela", "Win+L", () => Power.LockWorkStation()));
            cm.Items.Add(MI("Encerrar Sessão de " + Environment.UserName + "…", null, () => { if (Confirm("Deseja encerrar a sessão agora?\n\nSalve seus trabalhos antes.")) Run("shutdown", "/l"); }));
            return cm;
        }

        List<IntPtr> AppWindows(string exe, bool same)
        {
            return Tracker.Scan(ownPid).Where(w => (w.Exe == exe) == same).Select(w => w.Hwnd).ToList();
        }

        ContextMenu AppMenu()
        {
            var cm = NewMenu();
            string name = appName.Text, exe = lastExe;
            bool desktop = name == "Área de Trabalho";
            if (desktop)
            {
                cm.Items.Add(MI("Mostrar Área de Trabalho", "Win+D", () => Keys.Press(Keys.Win, (byte)'D')));
                cm.Items.Add(MI("Personalizar…", null, () => Open("ms-settings:personalization")));
                return cm;
            }
            cm.Items.Add(MI("Ocultar " + name, null, () => { foreach (var h in AppWindows(exe, true)) Native.ShowWindow(h, Native.SW_MINIMIZE); }));
            cm.Items.Add(MI("Ocultar os Demais", null, () => { foreach (var h in AppWindows(exe, false)) Native.ShowWindow(h, Native.SW_MINIMIZE); }));
            cm.Items.Add(new Separator());
            cm.Items.Add(MI("Encerrar " + name, "Alt+F4", () => { foreach (var h in AppWindows(exe, true)) Native.PostMessage(h, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); }));
            return cm;
        }

        ContextMenu StdMenu(string title)
        {
            var cm = NewMenu();
            const byte C = Keys.Ctrl, S = Keys.Shift, W = Keys.Win;
            switch (title)
            {
                case "Arquivo":
                    cm.Items.Add(MI("Nova Janela", "Ctrl+N", () => ToApp(C, (byte)'N')));
                    cm.Items.Add(MI("Abrir…", "Ctrl+O", () => ToApp(C, (byte)'O')));
                    cm.Items.Add(new Separator());
                    cm.Items.Add(MI("Salvar", "Ctrl+S", () => ToApp(C, (byte)'S')));
                    cm.Items.Add(MI("Salvar Como…", "Ctrl+Shift+S", () => ToApp(C, S, (byte)'S')));
                    cm.Items.Add(new Separator());
                    cm.Items.Add(MI("Imprimir…", "Ctrl+P", () => ToApp(C, (byte)'P')));
                    cm.Items.Add(new Separator());
                    cm.Items.Add(MI("Fechar Janela", "Ctrl+W", () => ToApp(C, (byte)'W')));
                    break;
                case "Editar":
                    cm.Items.Add(MI("Desfazer", "Ctrl+Z", () => ToApp(C, (byte)'Z')));
                    cm.Items.Add(MI("Refazer", "Ctrl+Y", () => ToApp(C, (byte)'Y')));
                    cm.Items.Add(new Separator());
                    cm.Items.Add(MI("Recortar", "Ctrl+X", () => ToApp(C, (byte)'X')));
                    cm.Items.Add(MI("Copiar", "Ctrl+C", () => ToApp(C, (byte)'C')));
                    cm.Items.Add(MI("Colar", "Ctrl+V", () => ToApp(C, (byte)'V')));
                    cm.Items.Add(MI("Selecionar Tudo", "Ctrl+A", () => ToApp(C, (byte)'A')));
                    cm.Items.Add(new Separator());
                    cm.Items.Add(MI("Localizar…", "Ctrl+F", () => ToApp(C, (byte)'F')));
                    cm.Items.Add(new Separator());
                    cm.Items.Add(MI("Emojis e Símbolos", "Win+.", () => ToApp(W, Keys.Period)));
                    break;
                case "Visualizar":
                    cm.Items.Add(MI("Atualizar", "F5", () => ToApp(Keys.F5)));
                    cm.Items.Add(MI("Tela Cheia", "F11", () => ToApp(Keys.F11)));
                    cm.Items.Add(new Separator());
                    cm.Items.Add(MI("Ampliar", "Ctrl++", () => ToApp(C, Keys.Plus)));
                    cm.Items.Add(MI("Reduzir", "Ctrl+-", () => ToApp(C, Keys.Minus)));
                    cm.Items.Add(MI("Tamanho Real", "Ctrl+0", () => ToApp(C, (byte)'0')));
                    break;
                case "Janela":
                    cm.Items.Add(MI("Minimizar", null, () => WithApp(h => Native.ShowWindow(h, Native.SW_MINIMIZE))));
                    cm.Items.Add(MI("Maximizar / Restaurar", null, () => WithApp(h => Native.ShowWindow(h, Native.IsZoomed(h) ? Native.SW_RESTORE : 3))));
                    cm.Items.Add(new Separator());
                    cm.Items.Add(MI("Preencher a Tela", null, () => WithApp(h => WindowTiler.Tile(h, "preencher"))));
                    cm.Items.Add(MI("Centralizar", null, () => WithApp(h => WindowTiler.Tile(h, "centro"))));
                    cm.Items.Add(new Separator());
                    cm.Items.Add(MI("Metade Esquerda", "Win+←", () => WithApp(h => WindowTiler.Tile(h, "esquerda"))));
                    cm.Items.Add(MI("Metade Direita", "Win+→", () => WithApp(h => WindowTiler.Tile(h, "direita"))));
                    cm.Items.Add(MI("Metade Superior", null, () => WithApp(h => WindowTiler.Tile(h, "cima"))));
                    cm.Items.Add(MI("Metade Inferior", null, () => WithApp(h => WindowTiler.Tile(h, "baixo"))));
                    cm.Items.Add(MI("Quarto Superior Esquerdo", null, () => WithApp(h => WindowTiler.Tile(h, "q1"))));
                    cm.Items.Add(MI("Quarto Superior Direito", null, () => WithApp(h => WindowTiler.Tile(h, "q2"))));
                    cm.Items.Add(MI("Quarto Inferior Esquerdo", null, () => WithApp(h => WindowTiler.Tile(h, "q3"))));
                    cm.Items.Add(MI("Quarto Inferior Direito", null, () => WithApp(h => WindowTiler.Tile(h, "q4"))));
                    cm.Items.Add(MI("Layouts de Encaixe", "Win+Z", () => ToApp(W, (byte)'Z')));
                    cm.Items.Add(new Separator());
                    cm.Items.Add(MI("Mission Control", "Alt+F3", () => DockController.Instance.OpenMission()));
                    cm.Items.Add(MI("Visão de Tarefas do Windows", "Win+Tab", () => Keys.Press(W, Keys.Tab)));
                    cm.Items.Add(MI("Mostrar Área de Trabalho", "Win+D", () => Keys.Press(W, (byte)'D')));
                    break;
                case "Ajuda":
                    cm.Items.Add(MI("Ajuda do Aplicativo", "F1", () => ToApp(Keys.F1)));
                    cm.Items.Add(MI("Obter Ajuda do Windows", null, () => Open(@"shell:AppsFolder\Microsoft.GetHelp_8wekyb3d8bbwe!App")));
                    cm.Items.Add(new Separator());
                    cm.Items.Add(MI("Criado por Xerife Tech  ·  @xerifetech", null, () => Open(DockController.Channel)));
                    break;
            }
            return cm;
        }

        ContextMenu BatteryMenu()
        {
            var cm = NewMenu();
            int p, mins; bool ch;
            Power.Battery(out p, out ch, out mins);
            cm.Items.Add(MI("Bateria: " + p + "%", null, null, false));
            string state = ch ? (p >= 100 ? "Totalmente carregada" : "Carregando")
                : mins > 0 ? "Cerca de " + (mins / 60) + " h " + (mins % 60) + " min restantes" : "Usando a bateria";
            cm.Items.Add(MI(state, null, null, false));
            cm.Items.Add(new MenuItem { Header = BatteryChart(), StaysOpenOnClick = true });
            cm.Items.Add(new Separator());
            cm.Items.Add(MI("Configurações de Bateria…", null, () => Open("ms-settings:batterysaver")));
            cm.Items.Add(MI("Energia e Suspensão…", null, () => Open("ms-settings:powersleep")));
            return cm;
        }

        // ───────────────────────── Central de Controle ─────────────────────────
        public void ToggleCC()
        {
            if (cc == null) cc = new ControlCenter();
            if ((DateTime.Now - cc.LastHidden).TotalMilliseconds < 350) return; // clique que acabou de fechar
            if (cc.IsVisible) { cc.Hide(); return; }
            double right = (mon.Right / dpi) - 6;
            double top = bar.Top + bar.Height + 2;
            cc.ShowAt(right, top, light, net);
        }
    }
}
