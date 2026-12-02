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
                src.CompositionTarget.BackgroundColor = System.Windows.Media.Colors.Transparent;   // sem fundo preto por baixo do vidro
                int noAnim = 1; Native.DwmSetWindowAttribute(hwnd, 3, ref noAnim, 4);             // sem animação/transição do Windows
                if (Native.IsWin11)
                {
                    // No Windows 11 o desfoque nem sempre respeita a região recortada (em alguns PCs aparece
                    // um quadrado escuro nos cantos). Lá quem arredonda é o próprio Windows, e o vidro fica
                    // um pouco para dentro da pílula, de modo que nenhum canto reto sobra para fora.
                    int corner = 2; Native.DwmSetWindowAttribute(hwnd, 33, ref corner, 4);       // cantos arredondados do Windows
                    int noBorder = unchecked((int)0xFFFFFFFE); Native.DwmSetWindowAttribute(hwnd, 34, ref noBorder, 4);   // sem borda
                }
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
            if (Native.IsWin11)
            {
                // canto do Windows (8 px a 100%) encaixado dentro do canto da pílula (raio ar/2)
                double scale = 1;
                try { scale = Native.GetDpiForWindow(Hwnd) / 96.0; } catch { }
                double winR = 8 * scale, pillR = ar / 2.0;
                int d = (int)Math.Ceiling(Math.Max(0, pillR - winR) * 0.2929) + 1;
                d = Math.Min(d, Math.Min(aw, ah) / 2 - 1);
                if (d < 0) d = 0;
                Native.SetWindowPos(Hwnd, IntPtr.Zero, ax + d, ay + d, aw - 2 * d, ah - 2 * d, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
            }
            else
            {
                Native.SetWindowPos(Hwnd, IntPtr.Zero, ax, ay, aw, ah, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
                Native.SetWindowRgn(Hwnd, Native.CreateRoundRectRgn(0, 0, aw + 1, ah + 1, ar, ar), true);
            }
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
