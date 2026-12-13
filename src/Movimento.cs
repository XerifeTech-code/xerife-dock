using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>
    /// Papel de parede em movimento (1.4): um vídeo calmo (MP4) tocando atrás dos ícones da Área de Trabalho,
    /// sem som. Pausa sozinho quando um programa cobre a tela inteira (jogo/vídeo) e no modo leve.
    /// O protetor de tela usa o mesmo vídeo: ao desbloquear, ele "vira" o papel de parede.
    /// Vídeos que vêm junto: pasta "Papeis de Parede\Movimento"; a pessoa também pode escolher um MP4 dela.
    /// </summary>
    public static class LiveWallpaper
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string c, string t);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr res);
        [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr child, IntPtr parent);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h, ref POINTI p);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")] static extern IntPtr GetLong(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")] static extern IntPtr SetLong(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] struct POINTI { public int X, Y; }

        static Window win;
        static MediaElement media;
        static DispatcherTimer watch;
        public static string CurrentFile { get; private set; }

        /// <summary>Pasta com os vídeos que vêm junto do programa.</summary>
        public static string BundledFolder { get { return Path.Combine(WallpaperPack.BundledFolder, "Movimento"); } }

        /// <summary>Vídeos que vêm junto (nome bonito → arquivo).</summary>
        public static List<KeyValuePair<string, string>> Bundled()
        {
            var l = new List<KeyValuePair<string, string>>();
            try
            {
                // os vídeos vêm junto dos papéis (o instalador põe tudo na mesma pasta); "Movimento" fica para vídeos extras
                var dirs = new[] { WallpaperPack.BundledFolder, BundledFolder, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\Papeis de Parede (4K)"), Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\Papeis de Parede (4K)") };   // os dois últimos: rodando de dentro do projeto
                foreach (var f in dirs.Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "xerife_movimento_*.mp4"))
                    .GroupBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).OrderBy(x => x))
                    {
                        string n = Path.GetFileNameWithoutExtension(f).Replace("xerife_movimento_", "").Replace('_', ' ');
                        l.Add(new KeyValuePair<string, string>(char.ToUpper(n[0]) + n.Substring(1), f));
                    }
            }
            catch { }
            return l;
        }

        /// <summary>
        /// Vídeo tocando atrás dos ícones: só em teste (XDOCK_VIDEO_MESA=1). No Windows 11 recente a camada
        /// atrás dos ícones não mostra janelas de outro programa, então o vídeo vai para o protetor de tela.
        /// </summary>
        static bool BehindIcons { get { return Environment.GetEnvironmentVariable("XDOCK_VIDEO_MESA") == "1"; } }

        public static void Apply(Settings st)
        {
            string f = st.WallpaperVideo;
            if (!BehindIcons || string.IsNullOrEmpty(f) || !File.Exists(f) || st.Lite) { Stop(); return; }
            if (win != null && string.Equals(CurrentFile, f, StringComparison.OrdinalIgnoreCase)) return;
            Stop();
            try { Start(f); }
            catch (Exception ex) { Program.Log("Papel em movimento: " + ex.Message); Stop(); }
        }

        /// <summary>A janela "atrás dos ícones" (WorkerW). Funciona no Windows 10 e no 11 (inclusive 24H2).</summary>
        static IntPtr DesktopHost()
        {
            IntPtr progman = FindWindow("Progman", null), res;
            SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(0x1), 0x2, 1000, out res);
            SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0x2, 1000, out res);
            IntPtr inner = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);   // Windows 11 24H2: WorkerW dentro do Progman
            if (inner != IntPtr.Zero) return inner;
            IntPtr target = IntPtr.Zero;
            EnumWindows((h, l) =>
            {
                if (FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) target = FindWindowEx(IntPtr.Zero, h, "WorkerW", null);
                return true;
            }, IntPtr.Zero);
            return target != IntPtr.Zero ? target : progman;
        }

        static void Start(string file)
        {
            IntPtr host = DesktopHost();
            if (host == IntPtr.Zero) return;
            media = new MediaElement { Source = new Uri(file), LoadedBehavior = System.Windows.Controls.MediaState.Manual, UnloadedBehavior = System.Windows.Controls.MediaState.Manual, IsMuted = true, Stretch = Stretch.UniformToFill, ScrubbingEnabled = false };
            media.MediaEnded += delegate { media.Position = TimeSpan.Zero; media.Play(); };
            media.MediaFailed += (s, e) => { Program.Log("Papel em movimento: " + (e.ErrorException != null ? e.ErrorException.Message : "falhou")); Stop(); };
            // a janela já nasce do tamanho do monitor (o WPF desenha no tamanho que ele conhece)
            RECT work0; RECT mon0 = Native.PrimaryMonitor(out work0);
            double dpi = (mon0.Right - mon0.Left) / SystemParameters.PrimaryScreenWidth; if (dpi <= 0) dpi = 1;
            win = new Window
            {
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Background = Brushes.Black,
                Title = "Xerife Dock (papel em movimento)", Content = media, Left = mon0.Left / dpi, Top = mon0.Top / dpi, Width = (mon0.Right - mon0.Left) / dpi, Height = (mon0.Bottom - mon0.Top) / dpi
            };
            win.SourceInitialized += delegate
            {
                IntPtr h = new WindowInteropHelper(win).Handle;
                long style = GetLong(h, -16).ToInt64();
                style = (style & ~0x80000000L & ~0x00C00000L) | 0x40000000L;   // WS_CHILD, sem borda
                SetLong(h, -16, new IntPtr(style));
                SetParent(h, host);
                // Windows 11 24H2: a Área de Trabalho não tem superfície própria (NOREDIRECTIONBITMAP); a janela filha
                // precisa ser "em camada" para ter a sua e aparecer
                SetLong(h, -20, new IntPtr(GetLong(h, -20).ToInt64() | 0x80000));
                SetLayeredWindowAttributes(h, 0, 255, 2);
                // dentro da janela do Explorer, o desenho pela placa de vídeo do WPF não aparece: desenha por software
                var src = HwndSource.FromHwnd(h);
                if (src != null && Environment.GetEnvironmentVariable("XDOCK_VIDEO_SOFT") == "1") src.CompositionTarget.RenderMode = RenderMode.SoftwareOnly;
                // cobre o monitor principal, em coordenadas da janela-mãe
                RECT work; RECT mon = Native.PrimaryMonitor(out work);
                var p = new POINTI { X = mon.Left, Y = mon.Top };
                ScreenToClient(host, ref p);
                SetWindowPos(h, IntPtr.Zero, p.X, p.Y, mon.Right - mon.Left, mon.Bottom - mon.Top, 0x0010 | 0x0040);   // NOACTIVATE | SHOWWINDOW
            };
            win.Show();
            media.Play();
            CurrentFile = file;
            // jogo/vídeo em tela cheia: pausa (economiza placa de vídeo e bateria)
            bool paused = false;
            watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            watch.Tick += delegate
            {
                bool cover = CoveredByApp();
                if (cover && !paused) { media.Pause(); paused = true; }
                else if (!cover && paused) { media.Play(); paused = false; }
            };
            watch.Start();
        }

        static bool CoveredByApp()
        {
            try
            {
                IntPtr fg = Native.GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                string c = Native.ClassOf(fg);
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") return false;
                RECT r; if (!Native.GetWindowRect(fg, out r)) return false;
                RECT work; RECT mon = Native.PrimaryMonitor(out work);
                return r.Left <= work.Left + 2 && r.Top <= work.Top + 2 && r.Right >= work.Right - 2 && r.Bottom >= work.Bottom - 2;   // maximizada ou tela cheia
            }
            catch { return false; }
        }

        public static void Stop()
        {
            if (watch != null) { watch.Stop(); watch = null; }
            if (media != null) { try { media.Stop(); media.Close(); } catch { } media = null; }
            if (win != null)
            {
                try { win.Close(); } catch { }
                win = null;
                // repinta o papel de parede normal por baixo
                try { var cur = WallpaperPack.CurrentWallpaper(); if (!string.IsNullOrEmpty(cur)) WallpaperPack.Reapply(cur); } catch { }
            }
            CurrentFile = null;
        }

        /// <summary>O mesmo vídeo para o protetor de tela (null se não houver papel em movimento).</summary>
        static readonly List<MediaElement> saverPlayers = new List<MediaElement>();

        /// <summary>O vídeo escolhido para o protetor de tela (null = protetor normal, com o papel desfocado).</summary>
        public static UIElement ScreenSaverLayer()
        {
            string f = CurrentFile ?? (Theme.St != null ? Theme.St.WallpaperVideo : null);
            if (string.IsNullOrEmpty(f) || !File.Exists(f)) return null;
            var m = new MediaElement { Source = new Uri(f), LoadedBehavior = System.Windows.Controls.MediaState.Manual, UnloadedBehavior = System.Windows.Controls.MediaState.Manual, IsMuted = true, Stretch = Stretch.UniformToFill };
            m.MediaEnded += delegate { m.Position = TimeSpan.Zero; m.Play(); };
            m.Loaded += delegate { try { if (media != null) m.Position = media.Position; } catch { } m.Play(); };
            saverPlayers.Add(m);
            return m;
        }

        /// <summary>
        /// O protetor está fechando: o quadro do vídeo que estava na tela vira o papel de parede
        /// (como o protetor aéreo do Mac, que "pousa" na Área de Trabalho ao desbloquear).
        /// </summary>
        public static void ScreenSaverClosing()
        {
            var m = saverPlayers.FirstOrDefault(x => x.IsLoaded && x.ActualWidth > 0);
            try
            {
                if (m != null && Theme.St != null && !string.IsNullOrEmpty(Theme.St.WallpaperVideo))
                {
                    RECT work; RECT mon = Native.PrimaryMonitor(out work);
                    int w = mon.Right - mon.Left, h = mon.Bottom - mon.Top;
                    var rtb = new RenderTargetBitmap(w, h, 96 * w / Math.Max(1, m.ActualWidth), 96 * h / Math.Max(1, m.ActualHeight), PixelFormats.Pbgra32);
                    rtb.Render(m);
                    string file = Path.Combine(Settings.Dir, "papel_do_video_" + DateTime.Now.ToString("HHmmss") + ".jpg");
                    foreach (var old in Directory.GetFiles(Settings.Dir, "papel_do_video_*.jpg")) try { File.Delete(old); } catch { }
                    using (var fs = File.Create(file)) { var enc = new JpegBitmapEncoder { QualityLevel = 94 }; enc.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(rtb, PixelFormats.Bgr24, null, 0))); enc.Save(fs); }
                    WallpaperPack.Reapply(file);
                }
            }
            catch (Exception ex) { Program.Log("Protetor em movimento: " + ex.Message); }
            foreach (var p in saverPlayers) try { p.Stop(); p.Close(); } catch { }
            saverPlayers.Clear();
        }
    }
}
