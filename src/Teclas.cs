using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>
    /// Teclado no jeito do Mac. A tecla Alt da esquerda (que fica no lugar do ⌘ Command) passa a fazer o que o ⌘ faz:
    /// Alt+C/V/X/Z/A/S… viram Ctrl+…, Alt+Q encerra o app, Alt+W fecha a aba/janela, Alt+H oculta, Alt+M minimiza,
    /// Alt+← → vão para o começo/fim da linha. E o seletor de apps (Alt+Tab) fica igual ao ⌘Tab do macOS.
    /// O Alt da direita (AltGr, usado para @, €, etc.) nunca é mexido.
    /// </summary>
    public static class CmdKeys
    {
        delegate IntPtr LowLevelProc(int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, LowLevelProc cb, IntPtr mod, uint tid);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);

        static IntPtr hook;
        static LowLevelProc proc;
        public static bool AltAsCmd, Switcher;
        public static uint OwnPid;
        static bool leftAlt, usedWithAlt;
        static AppSwitcher sw;

        const byte VK_LMENU = 0xA4, VK_MENU = 0x12, MASK = 0xE8;

        public static void Apply(bool altAsCmd, bool switcher)
        {
            AltAsCmd = altAsCmd; Switcher = switcher;
            if ((altAsCmd || switcher) && hook == IntPtr.Zero)
            {
                proc = HookProc;
                hook = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0);
            }
            else if (!altAsCmd && !switcher && hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
        }

        public static void Uninstall() { Apply(false, false); }

        /// <summary>Só no modo de teste: 1 abre o seletor, 2 avança, 3 cancela, 4 tela inteira, 5 seleção, 6 barra de captura.</summary>
        public static void Test(int what)
        {
            if (sw == null) sw = new AppSwitcher();
            switch (what)
            {
                case 1: sw.Begin(false); break;
                case 2: sw.Step(1); break;
                case 3: sw.Cancel(); break;
                case 4: Screenshots.FullScreen(); break;
                case 5: Screenshots.Selection(false); break;
                case 6: Screenshots.Toolbar(); break;
                case 7: ActivityMonitor.Open(); break;
                case 8: DockController.Instance.OpenNotifications(Rect.Empty); break;
                case 9: DockController.Instance.OpenLaunchpad(); break;
                case 10: Finder.Open(null); break;
                case 11: Anuncios.OfertaSemAnuncios(); break;
                case 12: Anuncios.Mostrar(); break;
                case 13: { var aw = new ApoioWindow(); aw.Show(); aw.GerarPix(); } break;
                case 14: DockController.Instance.OpenSettings("Sobre"); break;
                case 15: DockController.Instance.OpenSettings("Papéis de Parede"); break;
                case 16: DockController.Instance.OpenSettings("Aparência"); break;
                case 17: DockController.Instance.OpenSettings("Widgets"); break;
                case 18: DockController.Instance.TestStack("leque"); break;
                case 19: DockController.Instance.TestStack("lista"); break;
                case 20: { var f = Finder.TestOpen(); } break;
                case 21: { var v = LiveWallpaper.Bundled(); if (v.Count > 0) { DockController.Instance.St.WallpaperVideo = v[0].Value; DockController.Instance.WallpaperChanged(); } } break;
                case 23: ScreenSaver.Show(); break;
                case 24: ScreenSaver.Hide(); break;
                case 22:DockController.Instance.St.WallpaperVideo = ""; DockController.Instance.WallpaperChanged(); break;
            }
        }

        static bool Down(int vk) { return (Native.GetAsyncKeyState(vk) & 0x8000) != 0; }

        static void Key(byte vk, bool up) { Native.keybd_event(vk, 0, (up ? 2u : 0u) | (Ext(vk) ? 1u : 0u), UIntPtr.Zero); }
        static bool Ext(byte vk) { return vk >= 0x21 && vk <= 0x2E; }

        /// <summary>Solta o Alt "por baixo dos panos" (sem abrir o menu do app), aperta a combinação e devolve o Alt.</summary>
        static void SendWithoutAlt(params byte[] keys)
        {
            Key(MASK, false); Key(MASK, true);   // tecla neutra: impede que soltar o Alt abra o menu do app
            Key(VK_LMENU, true);
            foreach (var k in keys) Key(k, false);
            for (int i = keys.Length - 1; i >= 0; i--) Key(keys[i], true);
            Key(VK_LMENU, false);
        }

        static IntPtr HookProc(int code, IntPtr w, IntPtr l)
        {
            try
            {
                if (code < 0) return CallNextHookEx(hook, code, w, l);
                int vk = Marshal.ReadInt32(l), flags = Marshal.ReadInt32(l, 8);
                if ((flags & 0x10) != 0) return CallNextHookEx(hook, code, w, l);   // nossas próprias teclas
                int msg = w.ToInt32();
                bool down = msg == 0x100 || msg == 0x104, up = msg == 0x101 || msg == 0x105;

                if (vk == VK_LMENU)
                {
                    if (down) { if (!leftAlt) usedWithAlt = false; leftAlt = true; }
                    if (up)
                    {
                        leftAlt = false;
                        if (sw != null && sw.Open) { var s = sw; Application.Current.Dispatcher.BeginInvoke(new Action(s.Commit)); }
                        if (usedWithAlt) { Key(MASK, false); Key(MASK, true); usedWithAlt = false; }
                    }
                    return CallNextHookEx(hook, code, w, l);
                }
                if (!leftAlt || !down) return CallNextHookEx(hook, code, w, l);
                if (Down(0x11) || Down(0x5B) || Down(0x5C)) return CallNextHookEx(hook, code, w, l);   // Ctrl (AltGr) ou Win junto: não é ⌘
                bool shift = Down(0x10);

                // ⌘Tab
                if (Switcher)
                {
                    bool open = sw != null && sw.Open;
                    if (vk == 0x09)
                    {
                        usedWithAlt = true;
                        Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (sw == null) sw = new AppSwitcher();
                            if (!sw.Open) sw.Begin(shift); else sw.Step(shift ? -1 : 1);
                        }));
                        return (IntPtr)1;
                    }
                    if (open)
                    {
                        usedWithAlt = true;
                        var s = sw;
                        if (vk == 0x1B) Application.Current.Dispatcher.BeginInvoke(new Action(s.Cancel));
                        else if (vk == 0x25 || vk == 0xC0) Application.Current.Dispatcher.BeginInvoke(new Action(() => s.Step(-1)));
                        else if (vk == 0x27) Application.Current.Dispatcher.BeginInvoke(new Action(() => s.Step(1)));
                        else if (vk == 'Q') Application.Current.Dispatcher.BeginInvoke(new Action(s.QuitSelected));
                        else if (vk == 'H') Application.Current.Dispatcher.BeginInvoke(new Action(s.HideSelected));
                        return (IntPtr)1;
                    }
                }
                if (!AltAsCmd) return CallNextHookEx(hook, code, w, l);

                Action act = null;
                byte[] send = null;
                switch (vk)
                {
                    case 'Q': act = QuitFront; break;
                    case 'H': act = HideFront; break;
                    case 'M': act = () => { var f = Front(); if (f != IntPtr.Zero) Native.ShowWindow(f, Native.SW_MINIMIZE); }; break;
                    case 0x25: send = shift ? new byte[] { 0x10, 0x24 } : new byte[] { 0x24 }; break;          // ← início da linha
                    case 0x27: send = shift ? new byte[] { 0x10, 0x23 } : new byte[] { 0x23 }; break;          // → fim da linha
                    case 0x26: send = shift ? new byte[] { 0x11, 0x10, 0x24 } : new byte[] { 0x11, 0x24 }; break;   // ↑ início do documento
                    case 0x28: send = shift ? new byte[] { 0x11, 0x10, 0x23 } : new byte[] { 0x11, 0x23 }; break;   // ↓ fim do documento
                    case 0x08: send = new byte[] { 0x10, 0x24, 0x2E }; break;                                    // ⌘⌫ apaga até o começo da linha
                    case 0xDB: send = new byte[] { 0x12, 0x25 }; break;                                          // ⌘[ voltar
                    case 0xDD: send = new byte[] { 0x12, 0x27 }; break;                                          // ⌘] avançar
                    case 0xBB: case 0xBD: case 0x30:                                                             // ⌘+ ⌘- ⌘0
                    case 'A': case 'B': case 'C': case 'D': case 'E': case 'F': case 'G': case 'I': case 'J': case 'K': case 'L':
                    case 'N': case 'O': case 'P': case 'R': case 'S': case 'T': case 'U': case 'V': case 'W': case 'X': case 'Y': case 'Z':
                    case 0x31: case 0x32: case 0x36: case 0x37: case 0x38: case 0x39:
                        send = shift ? new byte[] { 0x11, 0x10, (byte)vk } : new byte[] { 0x11, (byte)vk };
                        break;
                }
                if (act == null && send == null) return CallNextHookEx(hook, code, w, l);
                usedWithAlt = true;
                if (send != null)
                {
                    var keys = send;
                    // soltar o Shift físico não é preciso: o Ctrl+Shift já vai junto
                    Application.Current.Dispatcher.BeginInvoke(new Action(() => SendWithoutAlt(keys)));
                }
                else Application.Current.Dispatcher.BeginInvoke(act);
                return (IntPtr)1;
            }
            catch { return CallNextHookEx(hook, code, w, l); }
        }

        static IntPtr Front()
        {
            IntPtr f = Native.GetForegroundWindow();
            uint pid; Native.GetWindowThreadProcessId(f, out pid);
            string cls = Native.ClassOf(f);
            if (f == IntPtr.Zero || pid == OwnPid || cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") return IntPtr.Zero;
            return f;
        }

        static void QuitFront()
        {
            IntPtr f = Front(); if (f == IntPtr.Zero) return;
            uint pid; Native.GetWindowThreadProcessId(f, out pid);
            AppWindowsOf(Tracker.ExePath(pid)).ForEach(h => Native.PostMessage(h, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero));
        }

        static void HideFront()
        {
            IntPtr f = Front(); if (f == IntPtr.Zero) return;
            uint pid; Native.GetWindowThreadProcessId(f, out pid);
            AppWindowsOf(Tracker.ExePath(pid)).ForEach(h => Native.ShowWindow(h, Native.SW_MINIMIZE));
        }

        public static List<IntPtr> AppWindowsOf(string exe)
        {
            if (exe == null) return new List<IntPtr>();
            return Tracker.Scan(OwnPid).Where(x => x.Exe == exe).Select(x => x.Hwnd).ToList();
        }
    }

    /// <summary>Seletor de apps no estilo ⌘Tab: ícones grandes num painel de vidro no centro da tela.</summary>
    public class AppSwitcher : Window
    {
        class AppEntry { public string Exe, Name; public IntPtr Hwnd; }
        readonly List<AppEntry> apps = new List<AppEntry>();
        readonly StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        readonly TextBlock label = new TextBlock { FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
        readonly Border panel;
        int sel;
        public bool Open { get; private set; }
        IntPtr hwnd;
        readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();

        public AppSwitcher()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = false; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false;
            SizeToContent = SizeToContent.WidthAndHeight; Background = Brushes.Transparent; Title = "Xerife Dock (⌘Tab)";
            FontFamily = Theme.UiFont;
            System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome { CaptionHeight = 0, GlassFrameThickness = new Thickness(-1), ResizeBorderThickness = new Thickness(0) });
            SourceInitialized += delegate
            {
                hwnd = new WindowInteropHelper(this).Handle;
                var src = HwndSource.FromHwnd(hwnd);
                if (src != null) src.CompositionTarget.BackgroundColor = Colors.Transparent;
                Native.AddExStyle(hwnd, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
                Native.SetWindowLong(hwnd, -16, Native.GetWindowLong(hwnd, -16) & ~0x80000);
                Native.NativeAcrylic(hwnd, !Theme.Light);
                int corner = 2; Native.DwmSetWindowAttribute(hwnd, 33, ref corner, 4);
            };
            var sp = new StackPanel { Margin = new Thickness(14, 14, 14, 10) };
            sp.Children.Add(row); sp.Children.Add(label);
            panel = new Border { Child = sp, CornerRadius = new CornerRadius(22) };
            Content = panel;
        }

        ImageSource IconOf(string exe, string name)
        {
            ImageSource img;
            if (icons.TryGetValue(exe ?? "", out img)) return img;
            try { img = IconStyle.MacIcon(exe, name, 128); } catch { img = null; }
            icons[exe ?? ""] = img;
            return img;
        }

        public void Begin(bool reverse)
        {
            apps.Clear();
            foreach (var w in Tracker.Scan(CmdKeys.OwnPid))
            {
                if (w.Exe == null || apps.Any(a => a.Exe == w.Exe)) continue;
                string n = Tracker.FriendlyName(w.Exe);
                apps.Add(new AppEntry { Exe = w.Exe, Hwnd = w.Hwnd, Name = string.IsNullOrEmpty(n) ? w.Title : n });
            }
            if (apps.Count == 0) return;
            bool light = Theme.Light;
            label.Foreground = new SolidColorBrush(light ? Color.FromArgb(230, 0, 0, 0) : Color.FromArgb(240, 255, 255, 255));
            panel.Background = Native.IsWin11 ? Glass.Fill(light, 0.55) : new SolidColorBrush(light ? Color.FromArgb(245, 240, 240, 244) : Color.FromArgb(245, 34, 34, 38));
            // o app da frente é o primeiro; ⌘Tab começa no segundo (o anterior), como no macOS
            sel = apps.Count > 1 ? (reverse ? apps.Count - 1 : 1) : 0;
            double size = apps.Count > 12 ? 64 : 88;
            row.Children.Clear();
            foreach (var a in apps.Take(20))
            {
                var e = a;
                var img = new Image { Source = IconOf(a.Exe, a.Name), Width = size, Height = size };
                var cell = new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(10), Margin = new Thickness(2), Child = img, Background = Brushes.Transparent, Cursor = Cursors.Hand };
                cell.MouseLeftButtonUp += delegate { sel = apps.IndexOf(e); Commit(); };
                row.Children.Add(cell);
            }
            Paint();
            Open = true;
            Opacity = 0;
            Show();
            UpdateLayout();
            var mon = Screenshots.MonitorAtCursor();
            double k = Native.DpiScale();
            Left = (mon.Left + mon.Right) / 2.0 / k - ActualWidth / 2;
            Top = (mon.Top + mon.Bottom) / 2.0 / k - ActualHeight / 2;
            BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(90)));
        }

        void Paint()
        {
            var hl = new SolidColorBrush(Theme.Light ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(60, 255, 255, 255));
            for (int i = 0; i < row.Children.Count; i++) ((Border)row.Children[i]).Background = i == sel ? hl : Brushes.Transparent;
            label.Text = sel < apps.Count ? apps[sel].Name : "";
        }

        public void Step(int d)
        {
            if (!Open || apps.Count == 0) return;
            int n = Math.Min(apps.Count, row.Children.Count);
            sel = ((sel + d) % n + n) % n;
            Paint();
        }

        public void Commit()
        {
            if (!Open) return;
            Close0();
            if (sel < apps.Count)
            {
                var a = apps[sel];
                // traz todas as janelas do app (a mais recente por último, para ficar na frente)
                var wins = CmdKeys.AppWindowsOf(a.Exe);
                foreach (var h in Enumerable.Reverse(wins)) if (Native.IsIconic(h)) Native.ShowWindow(h, Native.SW_RESTORE);
                Native.BringToFront(a.Hwnd);
            }
        }

        public void Cancel() { Close0(); }

        public void QuitSelected()
        {
            if (sel >= apps.Count || sel == 0 && apps.Count == 1) return;
            CmdKeys.AppWindowsOf(apps[sel].Exe).ForEach(h => Native.PostMessage(h, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero));
            apps.RemoveAt(sel); row.Children.RemoveAt(sel);
            if (apps.Count == 0) { Close0(); return; }
            sel = Math.Min(sel, apps.Count - 1); Paint();
        }

        public void HideSelected()
        {
            if (sel >= apps.Count) return;
            CmdKeys.AppWindowsOf(apps[sel].Exe).ForEach(h => Native.ShowWindow(h, Native.SW_MINIMIZE));
        }

        void Close0() { Open = false; Hide(); }
    }

    // ───────────────────────── Capturas de tela estilo macOS ─────────────────────────

    /// <summary>
    /// ⇧⌘3 tela inteira, ⇧⌘4 seleção (Espaço troca para janela), ⇧⌘5 barra de captura.
    /// Salva como "Captura de Tela AAAA-MM-DD às HH.MM.SS.png" e mostra a miniatura flutuante no canto.
    /// </summary>
    public static class Screenshots
    {
        public static Settings St;

        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);

        public static RECT MonitorAtCursor()
        {
            POINT p; Native.GetCursorPos(out p);
            foreach (var m in Native.Monitors())
                if (p.X >= m.rcMonitor.Left && p.X < m.rcMonitor.Right && p.Y >= m.rcMonitor.Top && p.Y < m.rcMonitor.Bottom) return m.rcMonitor;
            return Native.Monitors()[0].rcMonitor;
        }

        public static void FullScreen()
        {
            var r = MonitorAtCursor();
            Delay(() => { var img = GenieLayer.Capture(r, 0); if (img != null) Done(img, r); });
        }

        public static void Selection(bool windowMode = false)
        {
            var r = MonitorAtCursor();
            var shot = GenieLayer.Capture(r, 0);
            if (shot == null) return;
            new SelectionOverlay(shot, r, windowMode).Show();
        }

        public static void Toolbar() { new ShotBar().ShowBar(); }

        static int delaySec;
        public static void SetTimer(int s) { delaySec = s; }
        static void Delay(Action a)
        {
            int s = delaySec;
            if (s <= 0) { a(); return; }
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(s) };
            t.Tick += delegate { t.Stop(); a(); };
            t.Start();
        }

        /// <summary>Foto de uma janela só (mesmo que outra esteja por cima), com os cantos do Windows 11 transparentes.</summary>
        public static BitmapSource WindowImage(IntPtr h)
        {
            RECT r;
            if (Native.DwmGetWindowAttributeRect(h, 9, out r, Marshal.SizeOf(typeof(RECT))) != 0) Native.GetWindowRect(h, out r);
            RECT full; Native.GetWindowRect(h, out full);
            int w = full.Right - full.Left, hh = full.Bottom - full.Top;
            if (w < 8 || hh < 8) return null;
            IntPtr sdc = GetDC(IntPtr.Zero), mdc = CreateCompatibleDC(sdc), bmp = CreateCompatibleBitmap(sdc, w, hh);
            try
            {
                IntPtr old = SelectObject(mdc, bmp);
                bool ok = PrintWindow(h, mdc, 2 /*PW_RENDERFULLCONTENT*/);
                SelectObject(mdc, old);
                if (!ok) return GenieLayer.Capture(r, Native.IsWin11 ? 8 : 0);
                var src = Imaging.CreateBitmapSourceFromHBitmap(bmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                int cx = r.Left - full.Left, cy = r.Top - full.Top, cw = r.Right - r.Left, ch = r.Bottom - r.Top;
                if (cx < 0 || cy < 0 || cx + cw > w || cy + ch > hh) { cx = 0; cy = 0; cw = w; ch = hh; }
                var crop = new CroppedBitmap(src, new Int32Rect(cx, cy, cw, ch));
                int stride = cw * 4; var px = new byte[stride * ch];
                new FormatConvertedBitmap(crop, PixelFormats.Bgra32, null, 0).CopyPixels(px, stride, 0);
                for (int i = 3; i < px.Length; i += 4) px[i] = 255;
                if (Native.IsWin11 && !Native.IsZoomed(h)) RoundCorners(px, cw, ch, 8);
                var outBmp = BitmapSource.Create(cw, ch, 96, 96, PixelFormats.Bgra32, null, px, stride);
                outBmp.Freeze();
                return outBmp;
            }
            catch { return null; }
            finally { DeleteObject(bmp); DeleteDC(mdc); ReleaseDC(IntPtr.Zero, sdc); }
        }

        static void RoundCorners(byte[] px, int w, int h, int rad)
        {
            for (int y = 0; y < rad; y++)
                for (int x = 0; x < rad; x++)
                {
                    double dx = rad - x - 0.5, dy = rad - y - 0.5, d = Math.Sqrt(dx * dx + dy * dy);
                    double cover = Math.Max(0, Math.Min(1, rad - d + 0.5));
                    if (cover >= 1) continue;
                    byte a = (byte)(255 * cover);
                    foreach (var p in new[] { (y * w + x), (y * w + w - 1 - x), ((h - 1 - y) * w + x), ((h - 1 - y) * w + w - 1 - x) }) px[p * 4 + 3] = a;
                }
        }

        public static string Folder()
        {
            string where = St == null ? "mesa" : St.ShotsDir;
            string dir = where == "imagens" ? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
                       : where == "documentos" ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
                       : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (where == "imagens") dir = System.IO.Path.Combine(dir, "Capturas de Tela");
            Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>Salva (ou copia), toca o obturador e mostra a miniatura flutuante.</summary>
        public static void Done(BitmapSource img, RECT monitor)
        {
            Sounds.Play("foto");
            if (St != null && St.ShotsDir == "copiar")
            {
                Clipboard.SetImage(img);
                Notifications.Post("Captura de Tela", "Copiada", "A captura foi para a área de transferência.", null, null);
                return;
            }
            string name = "Captura de Tela " + DateTime.Now.ToString("yyyy-MM-dd") + " às " + DateTime.Now.ToString("HH.mm.ss") + ".png";
            string path = System.IO.Path.Combine(Folder(), name);
            try
            {
                using (var fs = File.Create(path)) { var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(img)); enc.Save(fs); }
            }
            catch (Exception ex) { Program.Log("captura: " + ex.Message); return; }
            if (St == null || St.ShotThumb) new ShotThumb(img, path, monitor).Present();
        }
    }

    /// <summary>Tela "congelada" para escolher a área (⇧⌘4). Espaço alterna para escolher uma janela.</summary>
    public class SelectionOverlay : Window
    {
        readonly BitmapSource shot;
        readonly RECT mon;
        readonly double k;   // pixels por unidade WPF
        readonly Canvas canvas = new Canvas();
        readonly System.Windows.Shapes.Path dim = new System.Windows.Shapes.Path { Fill = new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)) };
        readonly Rectangle frame = new Rectangle { Stroke = Brushes.White, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 4, 3 } };
        readonly Border size = new Border { CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)), Padding = new Thickness(6, 2, 6, 2) };
        readonly TextBlock sizeText = new TextBlock { Foreground = Brushes.White, FontSize = 11 };
        Point? start;
        Rect sel;
        bool windowMode;
        List<KeyValuePair<IntPtr, Rect>> wins;
        IntPtr hoverWin;

        public SelectionOverlay(BitmapSource img, RECT monitor, bool winMode)
        {
            shot = img; mon = monitor; windowMode = winMode;
            int pw = mon.Right - mon.Left;
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; AllowsTransparency = false;
            Title = "Xerife Dock (captura)";
            k = Native.DpiScale();
            Left = mon.Left / k; Top = mon.Top / k; Width = pw / k; Height = (mon.Bottom - mon.Top) / k;
            Background = new ImageBrush(shot) { Stretch = Stretch.Fill };
            Cursor = Cursors.Cross;
            size.Child = sizeText;
            canvas.Children.Add(dim); canvas.Children.Add(frame); canvas.Children.Add(size);
            Content = canvas;
            frame.Visibility = Visibility.Collapsed; size.Visibility = Visibility.Collapsed;
            UpdateDim();
            MouseLeftButtonDown += (s, e) => { if (windowMode) return; start = e.GetPosition(canvas); CaptureMouse(); };
            MouseMove += (s, e) => { if (windowMode) HoverWindow(e.GetPosition(canvas)); else if (start.HasValue) Drag(e.GetPosition(canvas)); else ShowPos(e.GetPosition(canvas)); };
            MouseLeftButtonUp += (s, e) =>
            {
                ReleaseMouseCapture();
                if (windowMode) { if (hoverWin != IntPtr.Zero) { var hw = hoverWin; Close(); TakeWindow(hw); } return; }
                if (!start.HasValue) return;
                start = null;
                if (sel.Width * k < 4 || sel.Height * k < 4) { sel = Rect.Empty; UpdateDim(); return; }
                var r = sel; Close();
                int x = (int)Math.Round(r.X * k), y = (int)Math.Round(r.Y * k), w = (int)Math.Round(r.Width * k), h = (int)Math.Round(r.Height * k);
                x = Math.Max(0, Math.Min(shot.PixelWidth - 1, x)); y = Math.Max(0, Math.Min(shot.PixelHeight - 1, y));
                w = Math.Min(w, shot.PixelWidth - x); h = Math.Min(h, shot.PixelHeight - y);
                var crop = new CroppedBitmap(shot, new Int32Rect(x, y, w, h)); crop.Freeze();
                Screenshots.Done(crop, mon);
            };
            KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) Close();
                if (e.Key == Key.Space) { windowMode = !windowMode; start = null; sel = Rect.Empty; Cursor = windowMode ? Cursors.Hand : Cursors.Cross; UpdateDim(); if (windowMode) HoverWindow(Mouse.GetPosition(canvas)); }
            };
            Loaded += delegate { Activate(); Native.ForceForeground(new WindowInteropHelper(this).Handle); Keyboard.Focus(this); if (windowMode) HoverWindow(Mouse.GetPosition(canvas)); };
            Deactivated += delegate { if (IsVisible) Close(); };
        }

        void ShowPos(Point p)
        {
            size.Visibility = Visibility.Visible;
            sizeText.Text = (int)(p.X * k) + ", " + (int)(p.Y * k);
            Canvas.SetLeft(size, p.X + 14); Canvas.SetTop(size, p.Y + 14);
        }

        void Drag(Point p)
        {
            var a = start.Value;
            sel = new Rect(Math.Min(a.X, p.X), Math.Min(a.Y, p.Y), Math.Abs(p.X - a.X), Math.Abs(p.Y - a.Y));
            UpdateDim();
            size.Visibility = Visibility.Visible;
            sizeText.Text = (int)Math.Round(sel.Width * k) + " × " + (int)Math.Round(sel.Height * k);
            Canvas.SetLeft(size, p.X + 14); Canvas.SetTop(size, p.Y + 14);
        }

        void UpdateDim()
        {
            var all = new RectangleGeometry(new Rect(0, 0, Width, Height));
            if (sel.IsEmpty || sel.Width < 1)
            {
                dim.Data = windowMode ? (Geometry)all : null;
                frame.Visibility = Visibility.Collapsed;
                if (windowMode) dim.Fill = new SolidColorBrush(Color.FromArgb(60, 0, 0, 0));
                return;
            }
            dim.Fill = windowMode ? new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)) : new SolidColorBrush(Color.FromArgb(90, 0, 0, 0));
            dim.Data = new CombinedGeometry(GeometryCombineMode.Exclude, all, new RectangleGeometry(sel, windowMode ? 9 : 0, windowMode ? 9 : 0));
            frame.Visibility = windowMode ? Visibility.Collapsed : Visibility.Visible;
            Canvas.SetLeft(frame, sel.X); Canvas.SetTop(frame, sel.Y); frame.Width = sel.Width; frame.Height = sel.Height;
        }

        void HoverWindow(Point p)
        {
            if (wins == null)
            {
                wins = new List<KeyValuePair<IntPtr, Rect>>();
                foreach (var w in Tracker.Scan(CmdKeys.OwnPid))
                {
                    if (Native.IsIconic(w.Hwnd)) continue;
                    RECT r;
                    if (Native.DwmGetWindowAttributeRect(w.Hwnd, 9, out r, Marshal.SizeOf(typeof(RECT))) != 0) continue;
                    wins.Add(new KeyValuePair<IntPtr, Rect>(w.Hwnd, new Rect((r.Left - mon.Left) / k, (r.Top - mon.Top) / k, (r.Right - r.Left) / k, (r.Bottom - r.Top) / k)));
                }
            }
            var hit = wins.FirstOrDefault(x => x.Value.Contains(p));
            hoverWin = hit.Key;
            sel = hit.Key == IntPtr.Zero ? Rect.Empty : hit.Value;
            UpdateDim();
            size.Visibility = Visibility.Collapsed;
        }

        void TakeWindow(IntPtr h)
        {
            var img = Screenshots.WindowImage(h);
            if (img != null) Screenshots.Done(img, mon);
        }
    }

    /// <summary>Miniatura da captura no canto inferior direito: clique abre, arraste leva o arquivo, botão direito tem opções.</summary>
    public class ShotThumb : Window
    {
        readonly string path;
        readonly DispatcherTimer life = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        readonly TranslateTransform slide = new TranslateTransform();
        Point? down;

        public ShotThumb(BitmapSource img, string file, RECT mon)
        {
            path = file;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false; Topmost = true; ShowActivated = false; Title = "Xerife Dock (miniatura)";
            double k = Native.DpiScale();
            double w = 210, h = Math.Max(60, Math.Min(240, w * img.PixelHeight / Math.Max(1, img.PixelWidth)));
            Width = w + 24; Height = h + 24;
            RECT work = mon;
            foreach (var m in Native.Monitors()) if (m.rcMonitor.Left == mon.Left && m.rcMonitor.Top == mon.Top) work = m.rcWork;
            Left = work.Right / k - Width - 8; Top = work.Bottom / k - Height - 8;
            var pic = new Border
            {
                Width = w, Height = h, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)),
                Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill }, Cursor = Cursors.Hand,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Opacity = 0.45 },
                RenderTransform = slide
            };
            Content = new Grid { Children = { pic } };
            MouseEnter += delegate { life.Stop(); };
            MouseLeave += delegate { life.Start(); };
            life.Tick += delegate { life.Stop(); Leave(); };
            pic.MouseLeftButtonDown += (s, e) => { down = e.GetPosition(this); };
            pic.MouseMove += (s, e) =>
            {
                if (!down.HasValue || e.LeftButton != MouseButtonState.Pressed) return;
                var p = e.GetPosition(this);
                if (Math.Abs(p.X - down.Value.X) + Math.Abs(p.Y - down.Value.Y) < 6) return;
                down = null;
                life.Stop();
                var data = new DataObject(DataFormats.FileDrop, new[] { path });
                DragDrop.DoDragDrop(pic, data, DragDropEffects.Copy | DragDropEffects.Move);
                Close();
            };
            pic.MouseLeftButtonUp += (s, e) => { if (down.HasValue) { down = null; Close(); SysInfo.Open(path); } };
            pic.MouseRightButtonUp += (s, e) =>
            {
                life.Stop();
                var cm = Theme.NewMenu();
                Action<string, Action> add = (t, a) => { var mi = new MenuItem { Header = t }; mi.Click += delegate { a(); }; cm.Items.Add(mi); };
                add("Abrir", () => { Close(); SysInfo.Open(path); });
                add("Mostrar na Pasta", () => { Close(); Process.Start("explorer.exe", "/select,\"" + path + "\""); });
                add("Copiar", () => { Clipboard.SetImage(img); Close(); });
                add("Compartilhar…", () => { Close(); ShareSheet.File(path); });
                add("Editar (Ferramenta de Captura)", () => { Close(); SysInfo.Open("ms-screensketch:edit?source=Xerife&isTemporary=false&sharedAccessToken=&filePath=" + Uri.EscapeDataString(path)); });
                cm.Items.Add(new Separator());
                add("Apagar", () => { Native.Recycle(new[] { path }); Close(); });
                cm.Closed += delegate { if (IsVisible) life.Start(); };
                cm.IsOpen = true;
            };
            SourceInitialized += delegate { var hw = new WindowInteropHelper(this).Handle; Native.AddExStyle(hw, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE); };
        }

        public void Present()
        {
            slide.X = Width;
            Show();
            slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(Width, 0, TimeSpan.FromMilliseconds(420)) { EasingFunction = Spring.Out(0.12) });
            life.Start();
        }

        void Leave()
        {
            var a = new DoubleAnimation(Width, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
            a.Completed += delegate { Close(); };
            slide.BeginAnimation(TranslateTransform.XProperty, a);
        }
    }

    /// <summary>Barra de captura (⇧⌘5): tela inteira, janela, seleção, gravar e opções.</summary>
    public class ShotBar : GlassPopup
    {
        public ShotBar() : base("Captura de Tela") { SizeToContent = SizeToContent.WidthAndHeight; }

        public void ShowBar()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8) };
            Func<string, string, Action, FrameworkElement> btn = (glyph, tip, a) =>
            {
                var t = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 20, Foreground = Fg, Margin = new Thickness(12, 8, 12, 8) };
                var b = Clickable(t, () => { Dismiss(); var tm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) }; tm.Tick += delegate { tm.Stop(); a(); }; tm.Start(); });
                b.ToolTip = tip;
                return b;
            };
            Func<FrameworkElement> sep = () => new Border { Width = 1, Margin = new Thickness(6, 8, 6, 8), Background = Sub, Opacity = 0.4 };
            var close = new TextBlock { Text = "", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 13, Foreground = Sub, Margin = new Thickness(10, 10, 10, 10) };
            sp.Children.Add(Clickable(close, Dismiss));
            sp.Children.Add(sep());
            sp.Children.Add(btn("", "Capturar Tela Inteira", Screenshots.FullScreen));
            sp.Children.Add(btn("", "Capturar Janela", () => Screenshots.Selection(true)));
            sp.Children.Add(btn("", "Capturar Seleção", () => Screenshots.Selection(false)));
            sp.Children.Add(sep());
            sp.Children.Add(btn("", "Gravar a Tela (Ferramenta de Captura)", () => Keys.Press(Keys.Win, Keys.Shift, (byte)'R')));
            sp.Children.Add(sep());
            var opt = new TextBlock { Text = "Opções ▾", Foreground = Fg, Margin = new Thickness(10, 9, 10, 9), VerticalAlignment = VerticalAlignment.Center };
            Border ob = null;
            ob = Clickable(opt, () =>
            {
                var cm = Theme.NewMenu();
                var st = Screenshots.St;
                cm.Items.Add(new MenuItem { Header = "Salvar em", IsEnabled = false });
                foreach (var o in new[] { "mesa|Mesa (Área de Trabalho)", "documentos|Documentos", "imagens|Imagens › Capturas de Tela", "copiar|Área de Transferência" })
                {
                    string v = o.Split('|')[0];
                    var mi = new MenuItem { Header = o.Split('|')[1], IsChecked = st != null && st.ShotsDir == v };
                    mi.Click += delegate { if (st != null) { st.ShotsDir = v; st.Save(); } };
                    cm.Items.Add(mi);
                }
                cm.Items.Add(new Separator());
                cm.Items.Add(new MenuItem { Header = "Temporizador", IsEnabled = false });
                foreach (var s in new[] { 0, 5, 10 })
                {
                    int secs = s;
                    var mi = new MenuItem { Header = s == 0 ? "Nenhum" : s + " segundos" };
                    mi.Click += delegate { Screenshots.SetTimer(secs); };
                    cm.Items.Add(mi);
                }
                cm.Items.Add(new Separator());
                var th = new MenuItem { Header = "Mostrar Miniatura Flutuante", IsChecked = st == null || st.ShotThumb };
                th.Click += delegate { if (st != null) { st.ShotThumb = !st.ShotThumb; st.Save(); } };
                cm.Items.Add(th);
                cm.PlacementTarget = ob; cm.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
                cm.IsOpen = true;
            });
            sp.Children.Add(ob);
            Root.Children.Clear();
            Root.Children.Add(new Border { CornerRadius = new CornerRadius(14), Child = sp });
            var mon = Screenshots.MonitorAtCursor();
            double k = Native.DpiScale();
            Root.VerticalAlignment = VerticalAlignment.Top;
            Show(); UpdateLayout(); Hide();
            SizeToContent = SizeToContent.Manual;
            Width = Root.ActualWidth; Height = Root.ActualHeight;
            Left = (mon.Left + mon.Right) / 2.0 / k - ActualWidth / 2;
            Top = mon.Bottom / k - ActualHeight - 110;
            Present(new Point(0.5, 1));
        }
    }
}
