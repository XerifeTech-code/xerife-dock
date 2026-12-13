using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;

namespace XerifeDock
{
    /// <summary>Mesas (áreas de trabalho virtuais do Windows): lista, troca, cria e fecha.</summary>
    public static class VirtualDesktops
    {
        public class Desk { public string Name; public bool Current; public Guid Id; }
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";

        public static List<Desk> Read()
        {
            var l = new List<Desk>();
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Key))
                {
                    var ids = k == null ? null : k.GetValue("VirtualDesktopIDs") as byte[];
                    var cur = k == null ? null : k.GetValue("CurrentVirtualDesktop") as byte[];
                    if (cur == null)   // Windows 10 guarda a mesa atual por sessão
                        using (var s = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\SessionInfo\" + Process.GetCurrentProcess().SessionId + @"\VirtualDesktops"))
                            if (s != null) cur = s.GetValue("CurrentVirtualDesktop") as byte[];
                    Guid curId = cur != null && cur.Length == 16 ? new Guid(cur) : Guid.Empty;
                    for (int i = 0; ids != null && i + 16 <= ids.Length; i += 16)
                    {
                        var b = new byte[16]; Buffer.BlockCopy(ids, i, b, 0, 16);
                        var g = new Guid(b);
                        string name = null;
                        using (var d = k.OpenSubKey(@"Desktops\" + g.ToString("B"))) if (d != null) name = d.GetValue("Name") as string;
                        l.Add(new Desk { Name = string.IsNullOrWhiteSpace(name) ? "Mesa " + (l.Count + 1) : name, Current = g == curId, Id = g });
                    }
                }
            }
            catch { }
            if (l.Count == 0) l.Add(new Desk { Name = "Mesa 1", Current = true });
            if (!l.Any(d => d.Current)) l[0].Current = true;
            return l;
        }

        public static void SwitchTo(int index)
        {
            var l = Read();
            int n = index - l.FindIndex(d => d.Current);
            if (n == 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                // passo a passo, emendando cada deslize no fim do anterior (sem pausa fixa: não perde tecla nem dá tranco)
                for (int i = 0; i < Math.Abs(n); i++)
                {
                    Guid before = Current().Id;
                    Keys.Press(Keys.Ctrl, Keys.Win, n > 0 ? Keys.Right : Keys.Left);
                    var sw = Stopwatch.StartNew();
                    while (sw.ElapsedMilliseconds < 450 && Current().Id == before) Thread.Sleep(15);
                    if (i < Math.Abs(n) - 1) Thread.Sleep(60);
                }
            });
        }

        /// <summary>A Mesa atual (Guid.Empty se o Windows ainda não criou nenhuma).</summary>
        public static Desk Current() { return Read().First(d => d.Current); }

        // ── aviso quando a Mesa muda (o Windows grava a atual no registro; esperamos a mudança sem timer) ──
        [System.Runtime.InteropServices.DllImport("advapi32.dll")] static extern int RegNotifyChangeKeyValue(IntPtr key, bool subtree, int filter, IntPtr ev, bool async);
        static Thread watcher;
        /// <summary>Chamado (numa thread de fundo) quando a Mesa atual muda.</summary>
        public static event Action<Guid> Switched;

        public static void Watch()
        {
            if (watcher != null) return;
            watcher = new Thread(() =>
            {
                Guid last = Current().Id;
                var paths = new[] { Key, @"Software\Microsoft\Windows\CurrentVersion\Explorer\SessionInfo\" + Process.GetCurrentProcess().SessionId + @"\VirtualDesktops" };
                while (true)
                {
                    try
                    {
                        using (var ev = new AutoResetEvent(false))
                        {
                            var keys = paths.Select(p => Registry.CurrentUser.OpenSubKey(p)).Where(k => k != null).ToList();
                            foreach (var k in keys) RegNotifyChangeKeyValue(k.Handle.DangerousGetHandle(), false, 4, ev.SafeWaitHandle.DangerousGetHandle(), true);
                            if (keys.Count == 0) { Thread.Sleep(5000); continue; }
                            ev.WaitOne(30000);
                            foreach (var k in keys) k.Dispose();
                        }
                        Guid now = Current().Id;
                        if (now != last) { last = now; var h = Switched; if (h != null) h(now); }
                    }
                    catch { Thread.Sleep(2000); }
                }
            }) { IsBackground = true, Name = "Mesas" };
            watcher.Start();
        }

        public static void New() { Keys.Press(Keys.Ctrl, Keys.Win, (byte)'D'); }
        public static void CloseCurrent() { Keys.Press(Keys.Ctrl, Keys.Win, 0x73); }
    }

    /// <summary>
    /// Stage Manager: as janelas que não estão em uso ficam em miniaturas ao vivo na lateral.
    /// Clicar numa miniatura traz essa janela para o centro e guarda a que estava na frente.
    /// </summary>
    public class StageManager
    {
        class Card { public Window W; public IntPtr H, Thumb, Src; public bool Shown; }

        readonly List<Card> cards = new List<Card>();
        readonly List<IntPtr> mru = new List<IntPtr>();
        readonly uint ownPid = (uint)Process.GetCurrentProcess().Id;
        DispatcherTimer timer;
        bool enabled, visible;
        IntPtr active;
        RECT mon; double dpi = 1, scale = 1; bool rightSide;
        DateTime revealUntil = DateTime.MinValue;
        const int Max = 4;

        public void Apply(bool on)
        {
            enabled = on;
            if (!on)
            {
                if (timer != null) timer.Stop();
                foreach (var c in cards) Hide(c);
                return;
            }
            if (timer == null) { timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) }; timer.Tick += delegate { VisibilityTick(); }; }
            timer.Start();
        }

        Card NewCard()
        {
            var c = new Card();
            var w = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = false, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true,
                ShowActivated = false, Background = Brushes.Transparent, Title = "Xerife Dock (Stage Manager)", Width = 40, Height = 40, Left = -4000, Top = -4000
            };
            WindowChrome.SetWindowChrome(w, new WindowChrome { CaptionHeight = 0, GlassFrameThickness = new Thickness(-1), ResizeBorderThickness = new Thickness(0) });
            w.SourceInitialized += delegate
            {
                c.H = new WindowInteropHelper(w).Handle;
                var src = HwndSource.FromHwnd(c.H);
                if (src != null) src.CompositionTarget.BackgroundColor = Colors.Transparent;
                Native.AddExStyle(c.H, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
                Native.SetWindowLong(c.H, -16, Native.GetWindowLong(c.H, -16) & ~0x80000);
                int noAnim = 1; Native.DwmSetWindowAttribute(c.H, 3, ref noAnim, 4);
                int corner = 2; Native.DwmSetWindowAttribute(c.H, 33, ref corner, 4);
            };
            w.Content = new Border { Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)), Cursor = System.Windows.Input.Cursors.Hand };
            w.MouseLeftButtonUp += delegate { Activate(c.Src); };
            w.Show();
            Native.ShowWindow(c.H, Native.SW_HIDE);
            c.W = w;
            return c;
        }

        void Hide(Card c)
        {
            if (c.Thumb != IntPtr.Zero) { Native.DwmUnregisterThumbnail(c.Thumb); c.Thumb = IntPtr.Zero; }
            c.Src = IntPtr.Zero;
            if (c.Shown) { Native.ShowWindow(c.H, Native.SW_HIDE); c.Shown = false; }
        }

        void Activate(IntPtr target)
        {
            if (target == IntPtr.Zero) return;
            IntPtr prev = active;
            Native.BringToFront(target);
            // a janela que estava no centro vai para a lateral (fica guardada)
            if (prev != IntPtr.Zero && prev != target && !Native.IsIconic(prev) && Native.MonitorFromWindow(prev, 2) == Native.MonitorFromWindow(target, 2))
                Native.ShowWindow(prev, Native.SW_MINIMIZE);
            active = target;
            mru.Remove(target); mru.Insert(0, target);
        }

        /// <summary>Chamado pelo Dock a cada varredura das janelas abertas.</summary>
        public void Update(List<WinInfo> wins, RECT monitor, double dpiScale, double uiScale, int dockEdge)
        {
            if (!enabled) return;
            mon = monitor; dpi = dpiScale; scale = uiScale; rightSide = dockEdge == 1;
            mru.RemoveAll(h => !wins.Any(w => w.Hwnd == h));
            foreach (var w in wins) if (!mru.Contains(w.Hwnd)) mru.Add(w.Hwnd);
            IntPtr fg = Native.GetForegroundWindow();
            if (mru.Contains(fg)) { mru.Remove(fg); mru.Insert(0, fg); active = fg; }
            else if (!mru.Contains(active)) active = IntPtr.Zero;
            var side = mru.Where(h => h != active).Take(Max).ToList();

            while (cards.Count < side.Count) cards.Add(NewCard());
            int cw = (int)Math.Round(150 * scale * dpi), gap = (int)Math.Round(16 * scale * dpi);
            var sizes = new List<int>();
            for (int i = 0; i < side.Count; i++)
            {
                var c = cards[i];
                if (c.Src != side[i])
                {
                    if (c.Thumb != IntPtr.Zero) { Native.DwmUnregisterThumbnail(c.Thumb); c.Thumb = IntPtr.Zero; }
                    c.Src = side[i];
                    if (Native.DwmRegisterThumbnail(c.H, c.Src, out c.Thumb) != 0) c.Thumb = IntPtr.Zero;
                }
                SIZE s = new SIZE(16, 10);
                if (c.Thumb != IntPtr.Zero) Native.DwmQueryThumbnailSourceSize(c.Thumb, out s);
                double ratio = s.cx > 0 && s.cy > 0 ? (double)s.cy / s.cx : 0.62;
                sizes.Add((int)Math.Round(cw * Math.Max(0.45, Math.Min(0.8, ratio))));
            }
            int total = sizes.Sum() + gap * Math.Max(0, side.Count - 1);
            int y = mon.Top + ((mon.Bottom - mon.Top) - total) / 2;
            int x = rightSide ? mon.Right - cw - (int)Math.Round(14 * scale * dpi) : mon.Left + (int)Math.Round(14 * scale * dpi);
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i];
                if (i >= side.Count) { Hide(c); continue; }
                Native.SetWindowPos(c.H, IntPtr.Zero, x, y, cw, sizes[i], Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
                if (c.Thumb != IntPtr.Zero)
                {
                    var p = new Native.DWM_THUMBNAIL_PROPERTIES
                    {
                        dwFlags = 0x1 | 0x4 | 0x8 | 0x10, rcDestination = new RECT { Left = 0, Top = 0, Right = cw, Bottom = sizes[i] },
                        opacity = 255, fVisible = true, fSourceClientAreaOnly = false
                    };
                    Native.DwmUpdateThumbnailProperties(c.Thumb, ref p);
                }
                if (visible && !c.Shown) { Native.ShowWindow(c.H, 4); c.Shown = true; }
                y += sizes[i] + gap;
            }
        }

        /// <summary>Some quando a janela da frente cobre a lateral; volta ao encostar o mouse na borda.</summary>
        void VisibilityTick()
        {
            if (!enabled || mon.Right == mon.Left) return;
            int strip = (int)Math.Round(180 * scale * dpi);
            POINT p; Native.GetCursorPos(out p);
            bool inMon = p.Y >= mon.Top && p.Y < mon.Bottom;
            bool atEdge = inMon && (rightSide ? p.X >= mon.Right - 2 : p.X <= mon.Left + 1);
            bool overStrip = inMon && (rightSide ? p.X >= mon.Right - strip : p.X < mon.Left + strip);
            if (atEdge || (overStrip && DateTime.Now < revealUntil)) revealUntil = DateTime.Now.AddMilliseconds(900);
            bool covered = false;
            IntPtr f = Native.GetForegroundWindow();
            uint pid; Native.GetWindowThreadProcessId(f, out pid);
            if (pid == ownPid && f != IntPtr.Zero) return;   // foco numa janela nossa (menu, painel): mantém como está
            string cls = f == IntPtr.Zero ? "" : Native.ClassOf(f);
            RECT r;
            if (f != IntPtr.Zero && pid != ownPid && cls != "Progman" && cls != "WorkerW" && cls != "Shell_TrayWnd" && !Native.IsIconic(f) && Native.GetWindowRect(f, out r))
            {
                bool full = r.Left <= mon.Left && r.Top <= mon.Top && r.Right >= mon.Right && r.Bottom >= mon.Bottom;
                covered = r.Top < mon.Bottom && r.Bottom > mon.Top && (rightSide ? r.Right > mon.Right - strip && r.Left < mon.Right : r.Left < mon.Left + strip && r.Right > mon.Left);
                if (full) revealUntil = DateTime.MinValue;   // tela cheia (jogo/vídeo): nunca aparece
            }
            bool show = !covered || DateTime.Now < revealUntil;
            if (show == visible) return;
            visible = show;
            foreach (var c in cards)
            {
                if (c.Src == IntPtr.Zero) continue;
                Native.ShowWindow(c.H, show ? 4 : Native.SW_HIDE);
                c.Shown = show;
            }
        }
    }
}
