using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace XerifeDock
{
    /// <summary>
    /// Segunda leva de papéis de parede, na linha dos macOS mais recentes (Sequoia, Sonoma, Ventura, Tahoe e os
    /// coloridos dos iMac/MacBook): formas grandes com desfoque e profundidade, brilho, bordas de seda iluminadas e grão fino.
    /// Técnica: as formas são desenhadas em baixa resolução com desfoque forte, ampliadas com suavização,
    /// e por cima entram os detalhes nítidos (reflexos e bordas de luz) na resolução real.
    /// </summary>
    public static partial class WallpaperPack2
    {
        public static readonly string[] Names = { "Seda Azul", "Vinhedo", "Florescer", "Fluxo", "Bolhas", "Lago de Vidro", "Brilho", "Anéis", "Pôr do Sol", "Néon", "Ponte ao Pôr do Sol", "Ponte de Dia" };

        static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        static Color A(Color c, double a) { return Color.FromArgb((byte)Math.Max(0, Math.Min(255, a * 255)), c.R, c.G, c.B); }

        static LinearGradientBrush Lin(double angleDeg, params string[] stops)
        {
            double r = angleDeg * Math.PI / 180;
            var b = new LinearGradientBrush { StartPoint = new Point(0.5 - Math.Cos(r) / 2, 0.5 - Math.Sin(r) / 2), EndPoint = new Point(0.5 + Math.Cos(r) / 2, 0.5 + Math.Sin(r) / 2) };
            for (int i = 0; i < stops.Length; i++) b.GradientStops.Add(new GradientStop(C(stops[i]), stops.Length == 1 ? 0 : (double)i / (stops.Length - 1)));
            return b;
        }

        static RadialGradientBrush Glow(Color c, double a)
        {
            var b = new RadialGradientBrush();
            b.GradientStops.Add(new GradientStop(A(c, a), 0));
            b.GradientStops.Add(new GradientStop(A(c, a * 0.5), 0.4));
            b.GradientStops.Add(new GradientStop(A(c, 0), 1));
            return b;
        }

        /// <summary>Fita curva (área entre duas curvas senoidais), em coordenadas 0..1.</summary>
        static Geometry Ribbon(double w, double h, double y0, double thick, double amp, double phase, double freq, double tilt)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                const int N = 64;
                for (int pass = 0; pass < 2; pass++)
                    for (int k = 0; k <= N; k++)
                    {
                        int i = pass == 0 ? k : N - k;
                        double t = (double)i / N, x = -0.1 * w + 1.2 * w * t;
                        double center = y0 - tilt * t + amp * Math.Sin(phase + freq * Math.PI * 2 * t);
                        double half = thick * (0.55 + 0.45 * Math.Sin(phase * 0.7 + Math.PI * t));
                        double y = (center + (pass == 0 ? -half : half)) * h;
                        if (pass == 0 && k == 0) ctx.BeginFigure(new Point(x, y), true, true); else ctx.LineTo(new Point(x, y), true, true);
                    }
            }
            g.Freeze();
            return g;
        }

        /// <summary>Curva fina (para bordas de luz), coordenadas 0..1.</summary>
        static Geometry Line(double w, double h, double y0, double amp, double phase, double freq, double tilt)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                const int N = 80;
                for (int i = 0; i <= N; i++)
                {
                    double t = (double)i / N;
                    var p = new Point(-0.1 * w + 1.2 * w * t, (y0 - tilt * t + amp * Math.Sin(phase + freq * Math.PI * 2 * t)) * h);
                    if (i == 0) ctx.BeginFigure(p, false, false); else ctx.LineTo(p, true, true);
                }
            }
            g.Freeze();
            return g;
        }

        static Geometry Hill(double w, double h, double y, double amp, double phase, double freq)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                const int N = 64;
                ctx.BeginFigure(new Point(-10, h + 10), true, true);
                for (int i = 0; i <= N; i++)
                {
                    double t = (double)i / N;
                    ctx.LineTo(new Point(-10 + (w + 20) * t, (y + amp * Math.Sin(phase + freq * Math.PI * 2 * t) + amp * 0.3 * Math.Sin(phase * 2.1 + freq * 2.7 * Math.PI * 2 * t)) * h), true, true);
                }
                ctx.LineTo(new Point(w + 10, h + 10), true, false);
            }
            g.Freeze();
            return g;
        }

        /// <summary>Desenha em baixa resolução com desfoque e devolve ampliado (suave, sem serrilhado nem faixas).</summary>
        static BitmapSource Soft(int w, int h, double blur, Action<DrawingContext, double, double> draw)
        {
            int lw = Math.Max(160, w / 4), lh = Math.Max(90, h / 4);
            var dv = new DrawingVisual { Effect = new BlurEffect { Radius = Math.Max(1, blur * Math.Min(lw, lh)), KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Quality } };
            using (var dc = dv.RenderOpen())
            {
                double pad = 0.08;   // margem para o desfoque não escurecer as bordas
                dc.PushTransform(new TranslateTransform(-lw * pad, -lh * pad));
                dc.PushTransform(new ScaleTransform(1 + 2 * pad, 1 + 2 * pad));
                draw(dc, lw, lh);
                dc.Pop(); dc.Pop();
            }
            var rtb = new RenderTargetBitmap(lw, lh, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static ImageBrush grain;
        static Brush Grain(bool dark)
        {
            if (grain == null)
            {
                const int n = 256;
                var px = new byte[n * n * 4];
                var rnd = new Random(42);
                for (int i = 0; i < n * n; i++)
                {
                    byte v = (byte)rnd.Next(0, 256), a = (byte)rnd.Next(0, 14);
                    px[i * 4] = px[i * 4 + 1] = px[i * 4 + 2] = (byte)(v * a / 255); px[i * 4 + 3] = a;
                }
                var bmp = BitmapSource.Create(n, n, 96, 96, PixelFormats.Pbgra32, null, px, n * 4);
                bmp.Freeze();
                grain = new ImageBrush(bmp) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, n, n), ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
                grain.Freeze();
            }
            return grain;
        }

        public static BitmapSource Render(int index, bool dark, int w, int h)
        {
            BitmapSource soft = null;
            Action<DrawingContext> sharp = null;
            double m = Math.Min(w, h);
            switch (index)
            {
                case 10: RenderBridge(dark ? 3 : 1, w, h, out soft, out sharp); break;   // Ponte: pôr do sol / noite
                case 11: RenderBridge(dark ? 2 : 0, w, h, out soft, out sharp); break;   // Ponte: dia / fim de tarde
                case 0: // Seda Azul (Sequoia)
                {
                    string[] bg = dark ? new[] { "#030716", "#0A1640", "#120A33" } : new[] { "#DCE8FF", "#B9D0FF", "#E9DDFF" };
                    string[][] rib = dark
                        ? new[] { new[] { "#1D4ED8", "#7C3AED" }, new[] { "#2563EB", "#DB2777" }, new[] { "#0EA5E9", "#6366F1" }, new[] { "#F97316", "#DB2777" } }
                        : new[] { new[] { "#60A5FA", "#A78BFA" }, new[] { "#93C5FD", "#F9A8D4" }, new[] { "#7DD3FC", "#C4B5FD" }, new[] { "#FDBA74", "#F9A8D4" } };
                    soft = Soft(w, h, 0.035, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(Lin(110, bg), null, new Rect(0, 0, lw, lh));
                        for (int i = 0; i < rib.Length; i++)
                            dc.DrawGeometry(new LinearGradientBrush(C(rib[i][0]), C(rib[i][1]), 10) { Opacity = 0.85 }, null, Ribbon(lw, lh, 0.42 + i * 0.13, 0.09, 0.07, i * 1.3, 0.8, 0.35));
                        dc.DrawEllipse(Glow(dark ? C("#F472B6") : C("#FFFFFF"), dark ? 0.5 : 0.7), null, new Point(lw * 0.7, lh * 0.55), lw * 0.35, lh * 0.35);
                    });
                    sharp = dc =>
                    {
                        for (int i = 0; i < rib.Length; i++)
                            dc.DrawGeometry(null, new Pen(new LinearGradientBrush(A(Colors.White, dark ? 0.55 : 0.8), A(Colors.White, 0.05), 0), m * 0.0022), Line(w, h, 0.42 + i * 0.13 - 0.06, 0.07, i * 1.3, 0.8, 0.35));
                    };
                    break;
                }
                case 1: // Vinhedo (Sonoma)
                {
                    string[] sky = dark ? new[] { "#0A1230", "#23305E", "#5A4A7A" } : new[] { "#9CCBFF", "#D5E9FF", "#FFE9CF" };
                    string[] hills = dark ? new[] { "#2C3F66", "#22385A", "#1A2E4C", "#12233C", "#0B192D" } : new[] { "#B9DFC4", "#8CCB9D", "#5FB47B", "#3E9A60", "#277C48" };
                    soft = Soft(w, h, 0.012, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(Lin(90, sky), null, new Rect(0, 0, lw, lh));
                        dc.DrawEllipse(Glow(dark ? C("#D7DEFF") : C("#FFF4D6"), 0.9), null, new Point(lw * 0.3, lh * 0.32), lw * 0.3, lh * 0.35);
                        for (int i = 0; i < 3; i++)
                        {
                            var c = C(hills[i]);
                            dc.DrawGeometry(new LinearGradientBrush(A(c, 0.95), A(Color.Multiply(c, 0.85f), 1), 90), null, Hill(lw, lh, 0.48 + i * 0.07, 0.05, i * 1.7 + 0.5, 0.6 + i * 0.2));
                        }
                    });
                    sharp = dc =>
                    {
                        for (int i = 3; i < 5; i++)
                        {
                            var c = C(hills[i]);
                            var geo = Hill(w, h, 0.66 + (i - 3) * 0.12, 0.05, i * 1.7 + 0.5, 0.5 + i * 0.1);
                            dc.DrawGeometry(new LinearGradientBrush(Color.Multiply(c, 1.08f), Color.Multiply(c, 0.8f), 90), null, geo);
                            dc.DrawGeometry(null, new Pen(new SolidColorBrush(A(dark ? C("#9FB4FF") : C("#E9FFE0"), dark ? 0.35 : 0.6)), m * 0.002), geo);
                            // fileiras do vinhedo
                            var rows = new Pen(new SolidColorBrush(A(Colors.Black, dark ? 0.18 : 0.1)), m * 0.0018);
                            for (int r = 1; r < 9; r++) dc.DrawGeometry(null, rows, Line(w, h, 0.7 + (i - 3) * 0.12 + r * 0.03, 0.05 * (1 - r * 0.05), i * 1.7 + 0.5, 0.5 + i * 0.1, 0));
                        }
                    };
                    break;
                }
                case 2: // Florescer (Ventura)
                {
                    string bg0 = dark ? "#3A0E1E" : "#FFD9B8", bg1 = dark ? "#12040A" : "#FFC79E";
                    string[][] pet = dark
                        ? new[] { new[] { "#FFB347", "#FF3D00" }, new[] { "#FFCC70", "#E5005A" }, new[] { "#FF9A3C", "#9C27B0" }, new[] { "#FFD180", "#FF1744" }, new[] { "#FFAB40", "#C51162" } }
                        : new[] { new[] { "#FFD08A", "#FF6B3D" }, new[] { "#FFE0A8", "#FF5E8A" }, new[] { "#FFC27A", "#C86BFA" }, new[] { "#FFE7BA", "#FF4F64" }, new[] { "#FFD59A", "#F06292" } };
                    Point c0 = new Point(0.5, 1.18);
                    soft = Soft(w, h, 0.02, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(Lin(90, bg0, bg1), null, new Rect(0, 0, lw, lh));
                        dc.DrawEllipse(Glow(dark ? C("#FF6D00") : C("#FFB74D"), dark ? 0.55 : 0.6), null, new Point(lw * 0.5, lh * 0.85), lw * 0.6, lh * 0.7);
                        // calor no topo: nada de cunhas lisas entre as pétalas
                        dc.DrawEllipse(Glow(dark ? C("#B83280") : C("#FFB199"), dark ? 0.55 : 0.75), null, new Point(lw * 0.2, lh * 0.05), lw * 0.45, lh * 0.5);
                        dc.DrawEllipse(Glow(dark ? C("#7B2FF7") : C("#F7A1C4"), dark ? 0.5 : 0.7), null, new Point(lw * 0.82, lh * 0.08), lw * 0.45, lh * 0.5);
                        for (int ring = 0; ring < 2; ring++)
                            for (int i = 0; i < 9; i++)
                            {
                                double ang = -80 + i * 20 + ring * 10;
                                var p = pet[(i + ring) % pet.Length];
                                dc.PushTransform(new RotateTransform(ang, lw * c0.X, lh * c0.Y));
                                dc.DrawEllipse(new LinearGradientBrush(C(p[0]), C(p[1]), 90) { Opacity = ring == 0 ? 0.55 : 0.9 }, null,
                                    new Point(lw * c0.X, lh * (c0.Y - (ring == 0 ? 0.85 : 0.55))), lw * (ring == 0 ? 0.13 : 0.085), lh * (ring == 0 ? 0.85 : 0.55));
                                dc.Pop();
                            }
                    });
                    sharp = dc =>
                    {
                        for (int i = 0; i < 9; i++)
                        {
                            double ang = -70 + i * 20;
                            dc.PushTransform(new RotateTransform(ang, w * c0.X, h * c0.Y));
                            dc.DrawEllipse(null, new Pen(new LinearGradientBrush(A(Colors.White, dark ? 0.45 : 0.7), A(Colors.White, 0), 90), m * 0.0022),
                                new Point(w * c0.X, h * (c0.Y - 0.55)), w * 0.085 * h / w * (w / (double)h), h * 0.55);
                            dc.Pop();
                        }
                    };
                    break;
                }
                case 3: // Fluxo (Monterey)
                {
                    string[] bg = dark ? new[] { "#0B0420", "#1C0B45", "#071A3D" } : new[] { "#F1E6FF", "#DCCBFF", "#C9E4FF" };
                    string[][] wav = dark
                        ? new[] { new[] { "#7C3AED", "#2563EB" }, new[] { "#C026D3", "#7C3AED" }, new[] { "#4F46E5", "#06B6D4" }, new[] { "#DB2777", "#9333EA" } }
                        : new[] { new[] { "#A78BFA", "#60A5FA" }, new[] { "#E879F9", "#A78BFA" }, new[] { "#818CF8", "#67E8F9" }, new[] { "#F9A8D4", "#C4B5FD" } };
                    soft = Soft(w, h, 0.028, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(Lin(140, bg), null, new Rect(0, 0, lw, lh));
                        for (int i = 0; i < wav.Length; i++)
                            dc.DrawGeometry(new LinearGradientBrush(C(wav[i][0]), C(wav[i][1]), 0) { Opacity = 0.9 }, null, Ribbon(lw, lh, 0.75 - i * 0.05, 0.16, 0.1, 0.8 + i * 0.9, 0.55, 0.65));
                    });
                    sharp = dc =>
                    {
                        for (int i = 0; i < wav.Length; i++)
                            dc.DrawGeometry(null, new Pen(new LinearGradientBrush(A(Colors.White, 0.02), A(Colors.White, dark ? 0.5 : 0.75), 0), m * 0.0025), Line(w, h, 0.75 - i * 0.05 - 0.12, 0.1, 0.8 + i * 0.9, 0.55, 0.65));
                    };
                    break;
                }
                case 4: // Bolhas (iMac colorido)
                {
                    string[] bg = dark ? new[] { "#020617", "#0B1E3F" } : new[] { "#E0F2FE", "#F5F3FF" };
                    string[] cols = dark ? new[] { "#22D3EE", "#A855F7", "#F43F5E", "#F59E0B", "#10B981", "#3B82F6" } : new[] { "#7DD3FC", "#C4B5FD", "#FDA4AF", "#FCD34D", "#6EE7B7", "#93C5FD" };
                    double[,] pos = { { 0.22, 0.35, 0.22 }, { 0.48, 0.62, 0.3 }, { 0.78, 0.3, 0.24 }, { 0.12, 0.8, 0.16 }, { 0.86, 0.78, 0.2 }, { 0.6, 0.18, 0.13 } };
                    soft = Soft(w, h, 0.018, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(Lin(120, bg), null, new Rect(0, 0, lw, lh));
                        for (int i = 0; i < cols.Length; i++)
                        {
                            var c = C(cols[i]); double r = Math.Min(lw, lh) * pos[i, 2];
                            dc.DrawEllipse(Glow(c, 0.55), null, new Point(lw * pos[i, 0], lh * pos[i, 1]), r * 1.6, r * 1.6);
                        }
                    });
                    sharp = dc =>
                    {
                        for (int i = 0; i < cols.Length; i++)
                        {
                            var c = C(cols[i]); var ctr = new Point(w * pos[i, 0], h * pos[i, 1]); double r = m * pos[i, 2];
                            var body = new RadialGradientBrush { GradientOrigin = new Point(0.3, 0.25), Center = new Point(0.45, 0.4), RadiusX = 0.8, RadiusY = 0.8 };
                            body.GradientStops.Add(new GradientStop(A(Colors.White, dark ? 0.55 : 0.85), 0));
                            body.GradientStops.Add(new GradientStop(A(c, dark ? 0.75 : 0.85), 0.45));
                            body.GradientStops.Add(new GradientStop(A(Color.Multiply(c, 0.6f), 0.9), 1));
                            dc.DrawEllipse(body, new Pen(new SolidColorBrush(A(Colors.White, dark ? 0.25 : 0.5)), m * 0.002), ctr, r, r);
                            dc.DrawEllipse(Glow(Colors.White, dark ? 0.35 : 0.6), null, new Point(ctr.X - r * 0.35, ctr.Y - r * 0.4), r * 0.35, r * 0.22);
                        }
                    };
                    break;
                }
                case 5: // Lago de Vidro (Tahoe)
                {
                    string[] sky = dark ? new[] { "#081227", "#173158", "#3C5A87" } : new[] { "#8EC9F5", "#C6E4FA", "#EEF6FF" };
                    soft = Soft(w, h, 0.01, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(Lin(90, sky), null, new Rect(0, 0, lw, lh * 0.6));
                        dc.DrawEllipse(Glow(dark ? C("#E3EBFF") : C("#FFFFFF"), dark ? 0.6 : 0.9), null, new Point(lw * 0.62, lh * 0.3), lw * 0.25, lh * 0.25);
                        string[] mts = dark ? new[] { "#2D4268", "#1E3052" } : new[] { "#7DA3C7", "#5B83AC" };
                        for (int i = 0; i < 2; i++) dc.DrawGeometry(new SolidColorBrush(C(mts[i])), null, Hill(lw, lh, 0.5 + i * 0.05, 0.08 - i * 0.03, i * 2.3 + 1, 1.1 + i * 0.6));
                        dc.DrawRectangle(dark ? Lin(90, "#1B3358", "#06101F") : Lin(90, "#9CC6E8", "#3F7CB0"), null, new Rect(0, lh * 0.6, lw, lh * 0.4));
                    });
                    sharp = dc =>
                    {
                        // reflexo e "vidro" líquido sobre o lago
                        for (int i = 0; i < 26; i++)
                        {
                            double y = h * (0.62 + i * 0.014), ww = w * (0.3 - i * 0.009);
                            dc.DrawRectangle(new SolidColorBrush(A(Colors.White, 0.22 - i * 0.008)), null, new Rect(w * 0.62 - ww / 2, y, ww, Math.Max(1, h * 0.0025)));
                        }
                        double[,] bub = { { 0.24, 0.72, 0.09 }, { 0.38, 0.84, 0.05 }, { 0.82, 0.8, 0.07 } };
                        for (int i = 0; i < 3; i++)
                        {
                            var ctr = new Point(w * bub[i, 0], h * bub[i, 1]); double r = m * bub[i, 2];
                            var g = new RadialGradientBrush { GradientOrigin = new Point(0.35, 0.3) };
                            g.GradientStops.Add(new GradientStop(A(Colors.White, 0.35), 0)); g.GradientStops.Add(new GradientStop(A(Colors.White, 0.06), 0.7)); g.GradientStops.Add(new GradientStop(A(Colors.White, 0.22), 1));
                            dc.DrawEllipse(g, new Pen(new SolidColorBrush(A(Colors.White, 0.45)), m * 0.0018), ctr, r, r * 0.92);
                        }
                    };
                    break;
                }
                case 6: // Brilho (gradiente de malha)
                {
                    string bgc = dark ? "#04040A" : "#FAFAFF";
                    string[] cols = dark ? new[] { "#6D28D9", "#DB2777", "#F97316", "#0EA5E9", "#14B8A6" } : new[] { "#C4B5FD", "#F9A8D4", "#FDBA74", "#7DD3FC", "#99F6E4" };
                    double[,] pos = { { 0.15, 0.2 }, { 0.75, 0.15 }, { 0.9, 0.75 }, { 0.3, 0.85 }, { 0.55, 0.5 } };
                    soft = Soft(w, h, 0.06, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(new SolidColorBrush(C(bgc)), null, new Rect(0, 0, lw, lh));
                        for (int i = 0; i < cols.Length; i++) dc.DrawEllipse(Glow(C(cols[i]), 0.95), null, new Point(lw * pos[i, 0], lh * pos[i, 1]), lw * 0.45, lh * 0.6);
                    });
                    break;
                }
                case 7: // Anéis
                {
                    string[] bg = dark ? new[] { "#030712", "#111827" } : new[] { "#F8FAFC", "#E2E8F0" };
                    string[] cols = dark ? new[] { "#38BDF8", "#818CF8", "#C084FC", "#F472B6", "#FB923C" } : new[] { "#38BDF8", "#818CF8", "#C084FC", "#F472B6", "#FB923C" };
                    soft = Soft(w, h, 0.03, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(Lin(90, bg), null, new Rect(0, 0, lw, lh));
                        dc.DrawEllipse(Glow(C(cols[2]), dark ? 0.5 : 0.35), null, new Point(lw * 0.5, lh * 0.55), lw * 0.5, lh * 0.6);
                    });
                    sharp = dc =>
                    {
                        var ctr = new Point(w * 0.5, h * 0.58);
                        for (int i = 0; i < cols.Length; i++)
                        {
                            double r = m * (0.16 + i * 0.075);
                            var pen = new Pen(new LinearGradientBrush(A(C(cols[i]), 0.95), A(C(cols[(i + 2) % cols.Length]), 0.6), 45), m * 0.03) { };
                            dc.DrawEllipse(null, pen, ctr, r, r);
                            dc.DrawEllipse(null, new Pen(new SolidColorBrush(A(Colors.White, dark ? 0.35 : 0.6)), m * 0.002), ctr, r - m * 0.012, r - m * 0.012);
                        }
                    };
                    break;
                }
                case 8: // Pôr do Sol (Big Sur)
                {
                    string[] sky = dark ? new[] { "#0B1026", "#3B1D5A", "#B2456E", "#F28C4A" } : new[] { "#7AB8FF", "#C7A1F0", "#FF9DAA", "#FFC88A" };
                    string[][] lay = dark
                        ? new[] { new[] { "#5B2A6E", "#2A1B4A" }, new[] { "#3F2366", "#1A1440" }, new[] { "#2A1A54", "#120E30" }, new[] { "#170F38", "#0A0820" } }
                        : new[] { new[] { "#F4A3C0", "#B57BEA" }, new[] { "#D98BE0", "#8E6BE8" }, new[] { "#A77AE6", "#5E64D9" }, new[] { "#6A63D6", "#3D4CB8" } };
                    soft = Soft(w, h, 0.012, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(Lin(90, sky), null, new Rect(0, 0, lw, lh));
                        dc.DrawEllipse(Glow(C("#FFE3A3"), 0.9), null, new Point(lw * 0.68, lh * 0.55), lw * 0.3, lh * 0.3);
                        for (int i = 0; i < 2; i++) dc.DrawGeometry(new LinearGradientBrush(C(lay[i][0]), C(lay[i][1]), 90), null, Hill(lw, lh, 0.55 + i * 0.09, 0.07, i * 2 + 0.8, 0.7));
                    });
                    sharp = dc =>
                    {
                        for (int i = 2; i < 4; i++)
                        {
                            var geo = Hill(w, h, 0.72 + (i - 2) * 0.12, 0.06, i * 2 + 0.8, 0.6);
                            dc.DrawGeometry(new LinearGradientBrush(C(lay[i][0]), C(lay[i][1]), 90), null, geo);
                            dc.DrawGeometry(null, new Pen(new SolidColorBrush(A(C("#FFD6A5"), dark ? 0.45 : 0.7)), m * 0.002), geo);
                        }
                    };
                    break;
                }
                default: // Néon
                {
                    string[] bg = dark ? new[] { "#020008", "#0B0220" } : new[] { "#F5F0FF", "#E7F7FF" };
                    string[][] rib = dark
                        ? new[] { new[] { "#00F5D4", "#00BBF9" }, new[] { "#F15BB5", "#9B5DE5" }, new[] { "#FEE440", "#F15BB5" } }
                        : new[] { new[] { "#5EEAD4", "#60A5FA" }, new[] { "#F0ABFC", "#A78BFA" }, new[] { "#FDE68A", "#F9A8D4" } };
                    soft = Soft(w, h, 0.04, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(Lin(90, bg), null, new Rect(0, 0, lw, lh));
                        for (int i = 0; i < rib.Length; i++)
                            dc.DrawGeometry(new LinearGradientBrush(C(rib[i][0]), C(rib[i][1]), 0) { Opacity = dark ? 0.8 : 0.7 }, null, Ribbon(lw, lh, 0.45 + i * 0.12, 0.05, 0.12, i * 2.1, 0.9, 0.2));
                    });
                    sharp = dc =>
                    {
                        for (int i = 0; i < rib.Length; i++)
                        {
                            var br = new LinearGradientBrush(C(rib[i][0]), C(rib[i][1]), 0);
                            dc.DrawGeometry(null, new Pen(br, m * 0.004), Line(w, h, 0.45 + i * 0.12, 0.12, i * 2.1, 0.9, 0.2));
                            dc.DrawGeometry(null, new Pen(new SolidColorBrush(A(Colors.White, dark ? 0.7 : 0.9)), m * 0.0012), Line(w, h, 0.45 + i * 0.12, 0.12, i * 2.1, 0.9, 0.2));
                        }
                    };
                    break;
                }
            }

            var final = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(final, BitmapScalingMode.HighQuality);
            using (var dc = final.RenderOpen())
            {
                dc.DrawImage(soft, new Rect(0, 0, w, h));
                if (sharp != null) sharp(dc);
                var vig = new RadialGradientBrush { Center = new Point(0.5, 0.45), GradientOrigin = new Point(0.5, 0.45), RadiusX = 0.85, RadiusY = 0.85 };
                vig.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.6));
                vig.GradientStops.Add(new GradientStop(Color.FromArgb(dark ? (byte)80 : (byte)25, 0, 0, 0), 1));
                dc.DrawRectangle(vig, null, new Rect(0, 0, w, h));
                dc.DrawRectangle(Grain(dark), null, new Rect(0, 0, w, h));   // grão finíssimo: evita faixas no degradê
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(final);
            rtb.Freeze();
            return rtb;
        }
    }
}
