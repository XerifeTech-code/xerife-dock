using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>
    /// Encaixe de janelas ao arrastar (macOS Sequoia): leve a janela até a borda esquerda/direita (metade),
    /// a um canto (quarto) ou ao topo (preencher). Uma prévia de vidro mostra onde ela vai ficar.
    /// </summary>
    public static class Snap
    {
        public static Func<bool> Enabled = () => true;
        static Native.WinEventProc proc;
        static IntPtr hook, dragWin;
        static RECT startRect;
        static DispatcherTimer timer;
        static string zone;
        static RECT zoneRect;
        static Window preview;
        static Border box;
        static bool resizing;

        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfo")] static extern bool Spi(uint a, uint u, IntPtr p, uint w);
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfo")] static extern bool SpiGet(uint a, uint u, out int p, uint w);

        public static void Start()
        {
            if (hook != IntPtr.Zero) return;
            proc = OnEvent;
            hook = Native.SetWinEventHook(0x000A, 0x000B, IntPtr.Zero, proc, 0, 0, 0 | 2);   // MOVESIZESTART/END, fora do processo
            timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
            timer.Tick += delegate { Track(); };
            ApplyWindowsSnap();
        }

        public static void Stop()
        {
            if (hook != IntPtr.Zero) { Native.UnhookWinEvent(hook); hook = IntPtr.Zero; }
            RestoreWindowsSnap();
        }

        /// <summary>Com o nosso encaixe ligado, o "encaixar ao arrastar" do Windows fica desligado (só nesta sessão).</summary>
        public static void ApplyWindowsSnap()
        {
            if (Enabled())
            {
                int cur;
                if (!SafetyState.Read().ContainsKey("encaixe_windows") && SpiGet(0x0090 /*GETDOCKMOVING*/, 0, out cur, 0))
                    SafetyState.Set("encaixe_windows", cur != 0 ? "1" : "0");
                SetWindowsSnap(false);
            }
            else RestoreWindowsSnap();
        }

        static void RestoreWindowsSnap()
        {
            string v;
            if (!SafetyState.Read().TryGetValue("encaixe_windows", out v)) return;
            SetWindowsSnap(v == "1");
            SafetyState.Remove("encaixe_windows");
        }

        public static void SetWindowsSnap(bool on)
        {
            Spi(0x0091 /*SETDOCKMOVING*/, on ? 1u : 0u, on ? (IntPtr)1 : IntPtr.Zero, 0);
        }

        static void OnEvent(IntPtr h, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time)
        {
            if (obj != 0 || hwnd == IntPtr.Zero) return;
            if (ev == 0x000A)
            {
                if (!Enabled()) return;
                dragWin = GetAncestor(hwnd, 2);
                if (dragWin == IntPtr.Zero) dragWin = hwnd;
                Native.GetWindowRect(dragWin, out startRect);
                zone = null; resizing = false;
                timer.Start();
            }
            else if (ev == 0x000B && dragWin != IntPtr.Zero)
            {
                timer.Stop();
                string z = zone; IntPtr w = dragWin;
                zone = null; dragWin = IntPtr.Zero;
                HidePreview();
                if (z == null || resizing) return;
                var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
                t.Tick += delegate { t.Stop(); WindowTiler.Tile(w, z); };
                t.Start();
            }
        }

        static void Track()
        {
            if (dragWin == IntPtr.Zero) { timer.Stop(); return; }
            RECT r;
            if (!Native.GetWindowRect(dragWin, out r)) return;
            POINT c0; Native.GetCursorPos(out c0);
            bool sizeChanged = Math.Abs((r.Right - r.Left) - (startRect.Right - startRect.Left)) > 2 || Math.Abs((r.Bottom - r.Top) - (startRect.Bottom - startRect.Top)) > 2;
            // redimensionar: o tamanho muda com o cursor numa borda. Mover (até de uma janela maximizada) deixa o cursor na barra de título.
            bool atBorder = c0.X <= r.Left + 10 || c0.X >= r.Right - 10 || c0.Y <= r.Top + 6 || c0.Y >= r.Bottom - 10;
            if (sizeChanged && atBorder && zone == null) { resizing = true; HidePreview(); return; }
            if (resizing) return;
            POINT p; Native.GetCursorPos(out p);
            var mi = new MONITORINFO(); mi.cbSize = Marshal.SizeOf(mi);
            Native.GetMonitorInfo(Native.MonitorFromPoint(p, 2), ref mi);
            var m = mi.rcMonitor;
            int h = m.Bottom - m.Top, cornerH = (int)(h * 0.2);
            bool left = p.X <= m.Left + 1, right = p.X >= m.Right - 2, top = p.Y <= m.Top + 1;
            string z = null;
            if (left) z = p.Y < m.Top + cornerH ? "q1" : p.Y > m.Bottom - cornerH ? "q3" : "esquerda";
            else if (right) z = p.Y < m.Top + cornerH ? "q2" : p.Y > m.Bottom - cornerH ? "q4" : "direita";
            else if (top) z = "preencher";
            if (z == zone) return;
            zone = z;
            if (z == null) { HidePreview(); return; }
            zoneRect = WindowTiler.Target(mi.rcWork, z, r);
            ShowPreview(zoneRect, p);
        }

        static void ShowPreview(RECT t, POINT from)
        {
            RECT pm; RECT work; pm = Native.PrimaryMonitor(out work);
            double dpi = (pm.Right - pm.Left) / SystemParameters.PrimaryScreenWidth;
            if (preview == null)
            {
                box = new Border { CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(2) };
                preview = new Window
                {
                    WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize,
                    ShowInTaskbar = false, ShowActivated = false, Topmost = true, Title = "Xerife Dock (encaixe)", Content = box
                };
                preview.SourceInitialized += delegate { Native.AddExStyle(new WindowInteropHelper(preview).Handle, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | 0x20 /*TRANSPARENT*/); };
            }
            var acc = Theme.Accent;
            box.Background = new SolidColorBrush(Theme.Light ? Color.FromArgb(70, 255, 255, 255) : Color.FromArgb(60, 120, 120, 130));
            box.BorderBrush = new SolidColorBrush(Color.FromArgb(200, acc.R, acc.G, acc.B));
            box.Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 0, Opacity = 0.35 };
            double x = t.Left / dpi + 6, y = t.Top / dpi + 6, w = (t.Right - t.Left) / dpi - 12, hh = (t.Bottom - t.Top) / dpi - 12;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var d = TimeSpan.FromMilliseconds(180);
            if (!preview.IsVisible)
            {
                preview.Left = from.X / dpi - 20; preview.Top = from.Y / dpi - 20; preview.Width = 40; preview.Height = 40; preview.Opacity = 0;
                preview.Show();
            }
            preview.BeginAnimation(Window.LeftProperty, new DoubleAnimation(x, d) { EasingFunction = ease });
            preview.BeginAnimation(Window.TopProperty, new DoubleAnimation(y, d) { EasingFunction = ease });
            preview.BeginAnimation(FrameworkElement.WidthProperty, new DoubleAnimation(w, d) { EasingFunction = ease });
            preview.BeginAnimation(FrameworkElement.HeightProperty, new DoubleAnimation(hh, d) { EasingFunction = ease });
            preview.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(120)));
        }

        static void HidePreview()
        {
            if (preview == null || !preview.IsVisible) return;
            var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(120));
            a.Completed += delegate { if (zone == null) { preview.Hide(); foreach (var p in new[] { Window.LeftProperty, Window.TopProperty, FrameworkElement.WidthProperty, FrameworkElement.HeightProperty }) preview.BeginAnimation(p, null); } };
            preview.BeginAnimation(UIElement.OpacityProperty, a);
        }
    }

    /// <summary>Protetor de tela no estilo da tela de bloqueio do macOS: papel de parede desfocado e relógio grande.</summary>
    public static class ScreenSaver
    {
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public int cbSize; public uint dwTime; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO i);
        static readonly List<Window> wins = new List<Window>();
        static DispatcherTimer watch;
        static uint startInput;
        static DateTime shownAt;
        static readonly CultureInfo pt = new CultureInfo("pt-BR");

        public static bool Showing { get { return wins.Count > 0; } }

        static uint LastInput() { var i = new LASTINPUTINFO(); i.cbSize = Marshal.SizeOf(i); GetLastInputInfo(ref i); return i.dwTime; }

        public static double IdleSeconds() { return unchecked((uint)Environment.TickCount - LastInput()) / 1000.0; }

        public static void Show()
        {
            if (Showing) return;
            ImageSource wall = null;
            try
            {
                string f = WallpaperPack.CurrentWallpaper();
                if (File.Exists(f)) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 1600; b.UriSource = new Uri(f); b.EndInit(); b.Freeze(); wall = b; }
            }
            catch { }
            RECT pm; RECT work; pm = Native.PrimaryMonitor(out work);
            double dpi = (pm.Right - pm.Left) / SystemParameters.PrimaryScreenWidth;
            foreach (var m in Native.Monitors())
            {
                var r = m.rcMonitor;
                double W = (r.Right - r.Left) / dpi, H = (r.Bottom - r.Top) / dpi;
                var grid = new Grid { Background = Brushes.Black, ClipToBounds = true };
                var live = LiveWallpaper.ScreenSaverLayer();
                if (live != null) grid.Children.Add(live);   // papel em movimento: o protetor vira o papel ao desbloquear
                else if (wall != null)
                    grid.Children.Add(new Image { Source = wall, Stretch = Stretch.UniformToFill, Effect = new BlurEffect { Radius = 36, RenderingBias = RenderingBias.Performance }, RenderTransform = new ScaleTransform(1.08, 1.08), RenderTransformOrigin = new Point(0.5, 0.5) });
                grid.Children.Add(new Border { Background = new LinearGradientBrush(Color.FromArgb(70, 0, 0, 0), Color.FromArgb(20, 0, 0, 0), 90) });
                var date = new TextBlock { Foreground = new SolidColorBrush(Color.FromArgb(235, 255, 255, 255)), FontSize = Math.Max(18, H * 0.026), FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
                var time = new TextBlock { Foreground = new SolidColorBrush(Color.FromArgb(225, 255, 255, 255)), FontSize = Math.Max(80, H * 0.19), FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -H * 0.02, 0, 0),
                    FontFamily = Theme.DisplayFont, Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 0, Opacity = 0.25 } };
                var top = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, H * 0.09, 0, 0) };
                top.Children.Add(date); top.Children.Add(time);
                grid.Children.Add(top);
                var hint = new TextBlock { Text = "Mova o mouse ou aperte uma tecla", Foreground = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), FontSize = Math.Max(12, H * 0.016), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, H * 0.06) };
                grid.Children.Add(hint);
                Action tick = () =>
                {
                    var n = DateTime.Now;
                    string d = n.ToString("dddd, d 'de' MMMM", pt);
                    date.Text = char.ToUpper(d[0]) + d.Substring(1);
                    time.Text = n.ToString("H:mm", pt);
                };
                tick();
                var w = new Window
                {
                    WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true, Background = Brushes.Black,
                    Left = r.Left / dpi, Top = r.Top / dpi, Width = W, Height = H, Content = grid, Cursor = Cursors.None, Opacity = 0, Title = "Xerife Dock (protetor de tela)",
                    FontFamily = Theme.UiFont, Tag = tick
                };
                w.SourceInitialized += delegate { Native.AddExStyle(new WindowInteropHelper(w).Handle, Native.WS_EX_TOOLWINDOW); };
                w.Show();
                w.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(700)));
                wins.Add(w);
            }
            if (wins.Count > 0) { wins[0].Activate(); Native.ForceForeground(new WindowInteropHelper(wins[0]).Handle); }
            shownAt = DateTime.Now;
            startInput = LastInput();
            if (watch == null)
            {
                watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
                int n = 0;
                watch.Tick += delegate
                {
                    if (++n % 10 == 0) foreach (var w in wins) ((Action)w.Tag)();
                    // ignora o que acontecer logo ao abrir (o próprio clique/atalho que abriu)
                    if ((DateTime.Now - shownAt).TotalMilliseconds < 900) { startInput = LastInput(); return; }
                    if (LastInput() != startInput) Hide();
                };
            }
            watch.Start();
        }

        public static void Hide()
        {
            if (watch != null) watch.Stop();
            LiveWallpaper.ScreenSaverClosing();   // protetor em movimento: o quadro atual vira o papel de parede
            foreach (var w in wins.ToList())
            {
                var win = w;
                var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(260));
                a.Completed += delegate { win.Close(); };
                win.BeginAnimation(UIElement.OpacityProperty, a);
            }
            wins.Clear();
        }
    }

    /// <summary>
    /// Menu do botão direito na Área de Trabalho no estilo do Finder. Só no espaço vazio (ícones mantêm o menu do Windows);
    /// Shift + botão direito ou "Mais opções do Windows" abrem o menu original.
    /// </summary>
    public static class DesktopMenu
    {
        public static Func<bool> Enabled = () => true;
        delegate IntPtr LowLevelProc(int code, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] struct MSLL { public POINT pt; public uint data, flags, time; public IntPtr extra; }
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, LowLevelProc proc, IntPtr mod, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
        [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr res);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] static extern IntPtr VirtualAllocEx(IntPtr p, IntPtr a, UIntPtr size, uint type, uint prot);
        [DllImport("kernel32.dll")] static extern bool VirtualFreeEx(IntPtr p, IntPtr a, UIntPtr size, uint type);
        [DllImport("kernel32.dll")] static extern bool WriteProcessMemory(IntPtr p, IntPtr a, byte[] b, UIntPtr n, out UIntPtr w);
        [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr p, IntPtr a, byte[] b, UIntPtr n, out UIntPtr r);
        [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, UIntPtr e);

        static LowLevelProc proc;
        static IntPtr hook;
        static bool swallowUp;
        static Dispatcher ui;

        public static void Start(Dispatcher d)
        {
            if (hook != IntPtr.Zero) return;
            ui = d;
            proc = Hook;
            hook = SetWindowsHookEx(14 /*WH_MOUSE_LL*/, proc, GetModuleHandle(null), 0);
        }

        public static void Stop() { if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; } }

        static IntPtr Hook(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                int msg = w.ToInt32();
                if (msg == 0x204 || msg == 0x205)
                {
                    var m = (MSLL)Marshal.PtrToStructure(l, typeof(MSLL));
                    bool injected = (m.flags & 1) != 0;
                    if (msg == 0x204 && !injected && Enabled() && (Native.GetAsyncKeyState(0x10) & 0x8000) == 0 && EmptyDesktopAt(m.pt))
                    { swallowUp = true; return (IntPtr)1; }
                    if (msg == 0x205 && swallowUp)
                    {
                        swallowUp = false;
                        var pt = m.pt;
                        ui.BeginInvoke(new Action(() => Show(pt)));
                        return (IntPtr)1;
                    }
                }
            }
            return CallNextHookEx(hook, code, w, l);
        }

        static IntPtr DefView(POINT p, out IntPtr list)
        {
            list = WindowFromPoint(p);
            if (list == IntPtr.Zero) return IntPtr.Zero;
            string cls = Native.ClassOf(list);
            IntPtr view;
            if (cls == "SHELLDLL_DefView") { view = list; list = IntPtr.Zero; }   // ícones da mesa ocultos: só a "vista" vazia
            else if (cls == "SysListView32") view = GetParent(list);
            else return IntPtr.Zero;
            if (view == IntPtr.Zero || Native.ClassOf(view) != "SHELLDLL_DefView") return IntPtr.Zero;
            IntPtr top = GetParent(view);
            string c = top == IntPtr.Zero ? "" : Native.ClassOf(top);
            return c == "Progman" || c == "WorkerW" ? view : IntPtr.Zero;
        }

        /// <summary>O ponto está na Área de Trabalho e fora de qualquer ícone?</summary>
        static bool EmptyDesktopAt(POINT p)
        {
            IntPtr list;
            if (DefView(p, out list) == IntPtr.Zero) return false;
            if (list == IntPtr.Zero) return true;   // sem ícones visíveis: é tudo espaço vazio
            uint pid; Native.GetWindowThreadProcessId(list, out pid);
            IntPtr proc = Native.OpenProcess(0x0008 | 0x0010 | 0x0020, false, pid);
            if (proc == IntPtr.Zero) return false;
            IntPtr mem = IntPtr.Zero;
            try
            {
                var c = p; ScreenToClient(list, ref c);
                var buf = new byte[24];
                BitConverter.GetBytes(c.X).CopyTo(buf, 0); BitConverter.GetBytes(c.Y).CopyTo(buf, 4);
                mem = VirtualAllocEx(proc, IntPtr.Zero, (UIntPtr)24, 0x3000, 0x04);
                if (mem == IntPtr.Zero) return false;
                UIntPtr n;
                if (!WriteProcessMemory(proc, mem, buf, (UIntPtr)24, out n)) return false;
                IntPtr res;
                if (SendMessageTimeout(list, 0x1012 /*LVM_HITTEST*/, IntPtr.Zero, mem, 0x2 /*ABORTIFHUNG*/, 150, out res) == IntPtr.Zero) return false;
                return res.ToInt64() == -1 || (int)res.ToInt64() == -1;
            }
            catch { return false; }
            finally { if (mem != IntPtr.Zero) VirtualFreeEx(proc, mem, UIntPtr.Zero, 0x8000); Native.CloseHandle(proc); }
        }

        static void Command(POINT p, int cmd)
        {
            IntPtr list, view = DefView(p, out list);
            if (view == IntPtr.Zero)
            {
                IntPtr pg = Native.FindWindow("Progman", null);
                view = Native.FindWindowEx(pg, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (view == IntPtr.Zero)
                {
                    IntPtr ww = IntPtr.Zero;
                    while ((ww = Native.FindWindowEx(IntPtr.Zero, ww, "WorkerW", null)) != IntPtr.Zero)
                    { view = Native.FindWindowEx(ww, IntPtr.Zero, "SHELLDLL_DefView", null); if (view != IntPtr.Zero) break; }
                }
            }
            if (view != IntPtr.Zero) SendMessage(view, 0x0111 /*WM_COMMAND*/, (IntPtr)cmd, IntPtr.Zero);
        }

        /// <summary>Só para testes (XDOCK_TESTE): registra se o ponto é espaço vazio da mesa e mostra o menu ali.</summary>
        public static void Test(int x, int y)
        {
            var p = new POINT { X = x, Y = y };
            IntPtr list;
            Program.Log("Teste menu da mesa: mesa=" + (DefView(p, out list) != IntPtr.Zero) + " vazio=" + EmptyDesktopAt(p));
            Show(p);
        }

        static void Show(POINT p)
        {
            var dock = DockController.Instance;
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var cm = Theme.NewMenu();
            Func<string, string, Action, MenuItem> mi = (h, g, a) => { var x = new MenuItem { Header = h, InputGestureText = g ?? "" }; if (a != null) x.Click += delegate { try { a(); } catch (Exception ex) { Program.Log("Menu da mesa: " + ex.Message); } }; return x; };
            cm.Items.Add(mi("Nova Pasta", null, () =>
            {
                string n = InputBox.Ask(null, "Nova Pasta", "Nome da pasta:", "Nova pasta");
                if (string.IsNullOrWhiteSpace(n)) return;
                string f = Unique(Path.Combine(desk, Clean(n)));
                Directory.CreateDirectory(f);
            }));
            cm.Items.Add(mi("Novo Documento de Texto", null, () => File.WriteAllText(Unique(Path.Combine(desk, "Novo documento.txt")), "")));
            bool canPaste = false; try { canPaste = Clipboard.ContainsFileDropList(); } catch { }
            var paste = mi("Colar Item", "Ctrl+V", () =>
            {
                var files = Clipboard.GetFileDropList().Cast<string>().ToArray();
                if (files.Length > 0) Native.CopyTo(files, desk);
            });
            paste.IsEnabled = canPaste;
            cm.Items.Add(paste);
            cm.Items.Add(new Separator());
            cm.Items.Add(mi("Alterar Papel de Parede…", null, () => dock.OpenSettings("Papéis de Parede")));
            cm.Items.Add(mi("Widgets e Área de Trabalho…", null, () => dock.OpenSettings("Área de Trabalho")));
            var view = new MenuItem { Header = "Visualizar" };
            view.Items.Add(mi("Ocultar ou Mostrar Ícones", null, () => Command(p, 0x7402)));
            view.Items.Add(mi("Atualizar", "F5", () => Command(p, 0x7103)));
            view.Items.Add(new Separator());
            view.Items.Add(mi("Personalizar…", null, () => Process.Start(new ProcessStartInfo("ms-settings:personalization") { UseShellExecute = true })));
            view.Items.Add(mi("Configurações de Tela…", null, () => Process.Start(new ProcessStartInfo("ms-settings:display") { UseShellExecute = true })));
            cm.Items.Add(view);
            cm.Items.Add(new Separator());
            cm.Items.Add(mi("Abrir no Terminal", null, () =>
            {
                try { Process.Start(new ProcessStartInfo("wt.exe", "-d \"" + desk + "\"") { UseShellExecute = true }); }
                catch { Process.Start(new ProcessStartInfo("powershell.exe") { WorkingDirectory = desk, UseShellExecute = true }); }
            }));
            cm.Items.Add(mi("Mostrar no Explorador", null, () => Process.Start("explorer.exe", "\"" + desk + "\"")));
            cm.Items.Add(new Separator());
            cm.Items.Add(mi("Mais opções do Windows", "Shift+clique", () =>
            {
                var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
                t.Tick += delegate { t.Stop(); Native.SetCursorPos(p.X, p.Y); mouse_event(0x0008, 0, 0, 0, UIntPtr.Zero); mouse_event(0x0010, 0, 0, 0, UIntPtr.Zero); };
                t.Start();
            }));
            RECT pm; RECT work; pm = Native.PrimaryMonitor(out work);
            double dpi = (pm.Right - pm.Left) / SystemParameters.PrimaryScreenWidth;
            cm.Placement = PlacementMode.AbsolutePoint;
            cm.HorizontalOffset = p.X / dpi; cm.VerticalOffset = p.Y / dpi;
            MenuGuard.Attach(cm);
            cm.IsOpen = true;
        }

        static string Clean(string n) { foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, ' '); return n.Trim(); }

        static string Unique(string path)
        {
            if (!File.Exists(path) && !Directory.Exists(path)) return path;
            string dir = Path.GetDirectoryName(path), name = Path.GetFileNameWithoutExtension(path), ext = Path.GetExtension(path);
            if (Directory.Exists(path)) { name = Path.GetFileName(path); ext = ""; }
            for (int i = 2; ; i++) { string p = Path.Combine(dir, name + " " + i + ext); if (!File.Exists(p) && !Directory.Exists(p)) return p; }
        }
    }
}
