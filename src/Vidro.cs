using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;

namespace XerifeDock
{
    /// <summary>Mede o brilho médio de uma faixa da tela (para o texto da barra superior reagir ao papel de parede).</summary>
    public static class ScreenProbe
    {
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int mode);
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, uint rop);
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr bmp, uint start, uint lines, byte[] bits, ref BITMAPINFOHEADER bi, uint usage);

        /// <summary>Brilho médio (0 = preto, 1 = branco) da faixa; -1 se não deu para ler.</summary>
        public static double Luminance(RECT r)
        {
            const int W = 48, H = 4;
            IntPtr screen = IntPtr.Zero, mem = IntPtr.Zero, bmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                screen = GetDC(IntPtr.Zero);
                if (screen == IntPtr.Zero) return -1;
                mem = CreateCompatibleDC(screen);
                bmp = CreateCompatibleBitmap(screen, W, H);
                old = SelectObject(mem, bmp);
                SetStretchBltMode(mem, 4);   // HALFTONE: média real dos pixels
                if (!StretchBlt(mem, 0, 0, W, H, screen, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, 0x00CC0020)) return -1;
                SelectObject(mem, old); old = IntPtr.Zero;
                var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = W, biHeight = -H, biPlanes = 1, biBitCount = 32 };
                var px = new byte[W * H * 4];
                if (GetDIBits(mem, bmp, 0, H, px, ref bi, 0) == 0) return -1;
                double sum = 0;
                for (int i = 0; i < px.Length; i += 4) sum += 0.114 * px[i] + 0.587 * px[i + 1] + 0.299 * px[i + 2];
                return sum / (W * H) / 255.0;
            }
            catch { return -1; }
            finally
            {
                if (old != IntPtr.Zero) SelectObject(mem, old);
                if (bmp != IntPtr.Zero) Native.DeleteObject(bmp);
                if (mem != IntPtr.Zero) DeleteDC(mem);
                if (screen != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screen);
            }
        }
    }

    /// <summary>Pincéis do vidro "líquido" (macOS recente): fundo bem transparente e brilho nas bordas.</summary>
    public static class Glass
    {
        /// <summary>Borda com brilho: forte em cima à esquerda e embaixo à direita, quase nada no meio.</summary>
        public static Brush Rim(bool light)
        { if (Theme.HighContrast) { var hc = new SolidColorBrush(light ? Color.FromArgb(150, 0, 0, 0) : Color.FromArgb(200, 255, 255, 255)); hc.Freeze(); return hc; }   // contraste aumentado: borda sólida
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            byte hi = (byte)(light ? 255 : 210), mid = (byte)(light ? 90 : 34), lo = (byte)(light ? 160 : 90);
            b.GradientStops.Add(new GradientStop(Color.FromArgb(hi, 255, 255, 255), 0));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(mid, 255, 255, 255), 0.32));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(mid, 255, 255, 255), 0.68));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(lo, 255, 255, 255), 1));
            b.Freeze();
            return b;
        }

        /// <summary>
        /// "Translucidez do vidro" (macOS Golden Gate): 0 = bem transparente, 100 = tingido quase sólido.
        /// O padrão (35) é o visual de antes. Vale para o Dock, a barra superior, os painéis e os widgets.
        /// </summary>
        public static double TintFactor
        {
            get
            {
                double t = Theme.St != null ? Theme.St.GlassTint : 35;
                if (Theme.HighContrast) t = Math.Max(t, 80);   // contraste aumentado: vidro bem mais sólido
                return t <= 35 ? 0.3 + 0.7 * (t / 35.0) : 1 + 3.6 * ((t - 35) / 65.0);
            }
        }

        /// <summary>Aplica a translucidez escolhida a um alfa de fundo.</summary>
        public static byte Alpha(int a) { return (byte)Math.Max(0, Math.Min(255, a * TintFactor)); }

        /// <summary>Fundo: reflexo claro no topo que some para baixo.</summary>
        public static Brush Fill(bool light, double k)
        {
            k *= TintFactor;
            Func<int, byte> A = a => (byte)Math.Max(0, Math.Min(255, a * k));
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            if (light)
            {
                b.GradientStops.Add(new GradientStop(Color.FromArgb(A(120), 255, 255, 255), 0));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(A(52), 255, 255, 255), 0.45));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(A(78), 246, 246, 250), 1));
            }
            else
            {
                b.GradientStops.Add(new GradientStop(Color.FromArgb(A(66), 170, 170, 184), 0));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(A(34), 60, 60, 70), 0.45));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(A(52), 24, 24, 30), 1));
            }
            b.Freeze();
            return b;
        }
    }
}
