using System;
using System.Threading;
using System.Windows.Interop;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>
    /// Fundo de vidro (desfoque do Windows) numa thread própria.
    /// Redimensionar uma janela com desfoque pode levar 10–20 ms; aqui isso nunca trava a animação:
    /// a thread da interface só deixa o tamanho desejado e segue, e esta thread aplica o mais recente.
    /// </summary>
    public class GlassWindow
    {
        readonly Dispatcher disp;
        public readonly IntPtr Hwnd;
        readonly object lk = new object();
        int x, y, w, h, r;
        bool pending;
        HwndSource src;

        public GlassWindow(string title)
        {
            IntPtr hwnd = IntPtr.Zero; Dispatcher d = null;
            var ready = new ManualResetEvent(false);
            var th = new Thread(() =>
            {
                var p = new HwndSourceParameters(title)
                {
                    WindowStyle = unchecked((int)0x80000000),                                         // WS_POPUP
                    ExtendedWindowStyle = Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | 0x8,    // WS_EX_TOPMOST
                    PositionX = -300, PositionY = -300, Width = 10, Height = 10
                };
                src = new HwndSource(p);
                hwnd = src.Handle;
                Native.EnableBlur(hwnd);
                Native.ShowWindow(hwnd, 4);
                d = Dispatcher.CurrentDispatcher;
                ready.Set();
                Dispatcher.Run();
            });
            th.SetApartmentState(ApartmentState.STA);
            th.IsBackground = true;
            th.Name = "Vidro do dock";
            th.Start();
            ready.WaitOne();
            Hwnd = hwnd; disp = d;
        }

        public void Set(int nx, int ny, int nw, int nh, int radius)
        {
            lock (lk)
            {
                x = nx; y = ny; w = nw; h = nh; r = radius;
                if (pending) return;
                pending = true;
            }
            disp.BeginInvoke(new Action(Apply), DispatcherPriority.Render);
        }

        void Apply()
        {
            int ax, ay, aw, ah, ar;
            lock (lk) { ax = x; ay = y; aw = w; ah = h; ar = r; pending = false; }
            Native.SetWindowPos(Hwnd, IntPtr.Zero, ax, ay, aw, ah, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
            Native.SetWindowRgn(Hwnd, Native.CreateRoundRectRgn(0, 0, aw + 1, ah + 1, ar, ar), true);
        }

        public void SetVisible(bool v)
        {
            disp.BeginInvoke(new Action(() => Native.ShowWindow(Hwnd, v ? 4 : 0)));
        }

        public void Close()
        {
            try { disp.BeginInvoke(new Action(() => { src.Dispose(); Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Normal); })); } catch { }
        }
    }
}
