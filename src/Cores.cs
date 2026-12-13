using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XerifeDock
{
    /// <summary>
    /// Quarta leva de papéis: coloridos e vibrantes, no clima dos papéis de Mac, tablets e celulares atuais
    /// (desenho próprio: nenhuma imagem da Apple, Samsung ou outra marca). Claro e escuro, na resolução do monitor.
    /// </summary>
    public static partial class WallpaperPack2
    {
        public static readonly string[] ColorNames = { "Ondas de Cor", "Pétalas", "Fitas", "Aurora", "Bolhas", "Prisma", "Montanhas Coloridas", "Redemoinho" };

        static Color Hsv(double hue, double s, double v, double a)
        {
            hue = ((hue % 360) + 360) % 360;
            double c = v * s, x = c * (1 - Math.Abs(hue / 60 % 2 - 1)), mm = v - c, r = 0, g = 0, b = 0;
            if (hue < 60) { r = c; g = x; } else if (hue < 120) { r = x; g = c; } else if (hue < 180) { g = c; b = x; }
            else if (hue < 240) { g = x; b = c; } else if (hue < 300) { r = x; b = c; } else { r = c; b = x; }
            return Color.FromArgb((byte)(a * 255), (byte)((r + mm) * 255), (byte)((g + mm) * 255), (byte)((b + mm) * 255));
        }

        static Geometry Ribbon(double w, double h, double y0, double y1, double c1, double c2)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(-w * 0.15, y0 * h), false, false);
                ctx.BezierTo(new Point(w * 0.3, c1 * h), new Point(w * 0.65, c2 * h), new Point(w * 1.15, y1 * h), true, true);
            }
            g.Freeze();
            return g;
        }

        public static BitmapSource RenderColor(int index, bool dark, int w, int h)
        {
            BitmapSource soft = null;
            Action<DrawingContext> sharp = null;
            double m = Math.Min(w, h), vig = 0.2;
            var full = new Rect(0, 0, w, h);
            switch (index)
            {
                case 0: // Ondas de Cor: faixas onduladas sobrepostas, cada uma com seu degradê
                {
                    string[][] c = dark
                        ? new[] { new[] { "#FF4E8A", "#B0249B" }, new[] { "#FF8A3D", "#E8336B" }, new[] { "#7B2FF7", "#3D1FD1" }, new[] { "#2F80ED", "#5B21B6" }, new[] { "#00C2A8", "#1F4FD1" } }
                        : new[] { new[] { "#FF9A8B", "#FF6A88" }, new[] { "#FFB86B", "#FF7EB3" }, new[] { "#A18CFF", "#6E7BFF" }, new[] { "#4FC3F7", "#7C4DFF" }, new[] { "#36D1C4", "#5B86E5" } };
                    sharp = dc =>
                    {
                        dc.DrawRectangle(Lin(110, dark ? new[] { "#12052E", "#3A0F5C" } : new[] { "#FFE9F3", "#E7E4FF" }), null, full);
                        var shadow = new SolidColorBrush(Color.FromArgb(dark ? (byte)70 : (byte)35, 0, 0, 0));
                        for (int i = 0; i < c.Length; i++)
                        {
                            var g = Wave(w, h, 0.34 + i * 0.12, 0.06 - i * 0.006, 0.8 + i * 1.3, 0.65 + i * 0.12);
                            dc.PushTransform(new TranslateTransform(0, -m * 0.012));
                            dc.DrawGeometry(shadow, null, g);
                            dc.Pop();
                            dc.DrawGeometry(Lin(0, c[i]), null, g);
                        }
                    };
                    vig = 0.15;
                    break;
                }
                case 1: // Pétalas: uma flor de pétalas translúcidas que se misturam
                {
                    sharp = dc =>
                    {
                        dc.DrawRectangle(Lin(90, dark ? new[] { "#0C0A1A", "#1A1033" } : new[] { "#FFF7F0", "#FDEBF3" }), null, full);
                        var ctr = new Point(w * 0.5, h * 0.55);
                        double R = m * 0.46;
                        dc.DrawEllipse(Glow(dark ? C("#7B3FF2") : C("#FFFFFF"), dark ? 0.35 : 0.8), null, ctr, R * 1.5, R * 1.5);
                        for (int i = 0; i < 12; i++)
                        {
                            double ang = i * 30;
                            var top = Hsv(320 + i * 22, dark ? 0.75 : 0.55, 1, dark ? 0.55 : 0.5);
                            var bottom = Hsv(320 + i * 22 + 40, dark ? 0.9 : 0.7, dark ? 0.75 : 0.95, dark ? 0.15 : 0.12);
                            var br = new LinearGradientBrush(top, bottom, 90);
                            dc.PushTransform(new RotateTransform(ang, ctr.X, ctr.Y));
                            dc.DrawEllipse(br, null, new Point(ctr.X, ctr.Y - R * 0.52), R * 0.2, R * 0.52);
                            dc.Pop();
                        }
                        dc.DrawEllipse(Glow(dark ? C("#FFD1E8") : C("#FFFFFF"), 0.9), null, ctr, R * 0.14, R * 0.14);
                    };
                    vig = 0.25;
                    break;
                }
                case 2: // Fitas: fitas largas de cor cruzando a tela
                {
                    string[][] c = dark
                        ? new[] { new[] { "#3A7BFF", "#8A3FFC", "#FF3D9A" }, new[] { "#00D1B2", "#2F6BFF" }, new[] { "#FF8A00", "#FF2E63" } }
                        : new[] { new[] { "#7FB2FF", "#B28BFF", "#FF9CCB" }, new[] { "#6FE3D0", "#7FA8FF" }, new[] { "#FFC36B", "#FF7B9C" } };
                    sharp = dc =>
                    {
                        dc.DrawRectangle(Lin(100, dark ? new[] { "#070A18", "#111735" } : new[] { "#F6F7FC", "#E9ECF8" }), null, full);
                        var paths = new[] { Ribbon(w, h, 0.85, 0.15, 0.2, 0.95), Ribbon(w, h, 0.2, 0.75, 0.9, 0.05), Ribbon(w, h, 1.0, 0.55, 0.45, 1.05) };
                        double[] thick = { 0.2, 0.13, 0.1 };
                        for (int i = 0; i < paths.Length; i++)
                        {
                            var shadowPen = new Pen(new SolidColorBrush(Color.FromArgb(dark ? (byte)90 : (byte)40, 0, 0, 0)), m * thick[i]) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                            dc.PushTransform(new TranslateTransform(m * 0.01, m * 0.02));
                            dc.DrawGeometry(null, shadowPen, paths[i]);
                            dc.Pop();
                            dc.DrawGeometry(null, new Pen(Lin(20, c[i]), m * thick[i]) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, paths[i]);
                            var shine = new Pen(new SolidColorBrush(Color.FromArgb(dark ? (byte)45 : (byte)80, 255, 255, 255)), m * thick[i] * 0.18);
                            dc.PushTransform(new TranslateTransform(0, -m * thick[i] * 0.28));
                            dc.DrawGeometry(null, shine, paths[i]);
                            dc.Pop();
                        }
                    };
                    vig = 0.18;
                    break;
                }
                case 3: // Aurora: véus de luz colorida no céu
                {
                    soft = Soft(w, h, 0.06, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(Lin(90, dark ? new[] { "#030712", "#081A2E", "#0B1A24" } : new[] { "#DDEBFF", "#EAF6FF", "#F7F3FF" }), null, new Rect(0, 0, lw, lh));
                        string[] c = dark ? new[] { "#19E6A2", "#1BB5E0", "#8A4DFF", "#E04DB5" } : new[] { "#7FF0C8", "#7FD3F5", "#B59CFF", "#FFA6D8" };
                        for (int i = 0; i < c.Length; i++)
                        {
                            var g = Ribbon(lw, lh, 0.55 + i * 0.07, 0.25 + i * 0.1, 0.05 + i * 0.12, 0.7 - i * 0.05);
                            dc.DrawGeometry(null, new Pen(new SolidColorBrush(A(C(c[i]), dark ? 0.7 : 0.75)), Math.Min(lw, lh) * (0.16 - i * 0.02)), g);
                        }
                    });
                    if (dark)
                        sharp = dc =>
                        {
                            var rnd = new Random(11);
                            for (int i = 0; i < 160; i++)
                            {
                                double r = m * (0.0008 + rnd.NextDouble() * 0.0014);
                                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)rnd.Next(80, 220), 255, 255, 255)), null, new Point(rnd.NextDouble() * w, rnd.NextDouble() * h * 0.6), r, r);
                            }
                        };
                    vig = 0.3;
                    break;
                }
                case 4: // Bolhas: bolhas de cor, as do fundo desfocadas e as da frente com brilho
                {
                    var rnd = new Random(7);
                    var back = new List<Tuple<double, double, double, double>>();
                    var front = new List<Tuple<double, double, double, double>>();
                    for (int i = 0; i < 14; i++) back.Add(Tuple.Create(rnd.NextDouble(), rnd.NextDouble(), 0.08 + rnd.NextDouble() * 0.18, 190 + rnd.NextDouble() * 160));
                    for (int i = 0; i < 9; i++) front.Add(Tuple.Create(rnd.NextDouble(), rnd.NextDouble(), 0.03 + rnd.NextDouble() * 0.08, 190 + rnd.NextDouble() * 160));
                    soft = Soft(w, h, 0.05, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(Lin(135, dark ? new[] { "#0A0820", "#1B0F3A" } : new[] { "#F2F0FF", "#FFEFF7" }), null, new Rect(0, 0, lw, lh));
                        double mm = Math.Min(lw, lh);
                        foreach (var b in back) dc.DrawEllipse(new SolidColorBrush(Hsv(b.Item4, dark ? 0.8 : 0.45, 1, dark ? 0.55 : 0.6)), null, new Point(b.Item1 * lw, b.Item2 * lh), b.Item3 * mm, b.Item3 * mm);
                    });
                    sharp = dc =>
                    {
                        foreach (var b in front)
                        {
                            double r = b.Item3 * m;
                            var p = new Point(b.Item1 * w, b.Item2 * h);
                            var ball = new RadialGradientBrush { GradientOrigin = new Point(0.35, 0.3), Center = new Point(0.45, 0.42), RadiusX = 0.7, RadiusY = 0.7 };
                            ball.GradientStops.Add(new GradientStop(Hsv(b.Item4, 0.25, 1, 0.95), 0));
                            ball.GradientStops.Add(new GradientStop(Hsv(b.Item4, dark ? 0.85 : 0.6, dark ? 0.95 : 1, 0.9), 0.55));
                            ball.GradientStops.Add(new GradientStop(Hsv(b.Item4 + 25, 0.9, dark ? 0.55 : 0.8, 0.9), 1));
                            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(dark ? (byte)80 : (byte)30, 0, 0, 0)), null, new Point(p.X + r * 0.08, p.Y + r * 0.12), r, r);
                            dc.DrawEllipse(ball, null, p, r, r);
                        }
                    };
                    vig = 0.18;
                    break;
                }
                case 5: // Prisma: triângulos de vidro em degradê
                {
                    string[] c = dark ? new[] { "#141E30", "#283E73", "#6A3093", "#B33771" } : new[] { "#A1C4FD", "#C2E9FB", "#FBC2EB", "#FFD8A8" };
                    sharp = dc =>
                    {
                        int cols = 16, rows = 9;
                        var rnd = new Random(3);
                        var pts = new Point[cols + 1, rows + 1];
                        for (int x = 0; x <= cols; x++)
                            for (int y = 0; y <= rows; y++)
                            {
                                double jx = x == 0 || x == cols ? 0 : (rnd.NextDouble() - 0.5) * 0.7, jy = y == 0 || y == rows ? 0 : (rnd.NextDouble() - 0.5) * 0.7;
                                pts[x, y] = new Point((x + jx) * w / cols, (y + jy) * h / rows);
                            }
                        Func<double, double, Color> at = (u, v) =>
                        {
                            double t = Math.Max(0, Math.Min(1, u * 0.7 + v * 0.3)) * (c.Length - 1);
                            int i0 = Math.Min(c.Length - 2, (int)t); double f = t - i0;
                            Color a = C(c[i0]), b = C(c[i0 + 1]);
                            return Color.FromRgb((byte)(a.R + (b.R - a.R) * f), (byte)(a.G + (b.G - a.G) * f), (byte)(a.B + (b.B - a.B) * f));
                        };
                        Action<Point, Point, Point> tri = (p1, p2, p3) =>
                        {
                            double cx = (p1.X + p2.X + p3.X) / 3 / w, cy = (p1.Y + p2.Y + p3.Y) / 3 / h;
                            var col = at(cx, cy);
                            double k = 0.88 + rnd.NextDouble() * 0.24;
                            col = Color.FromRgb((byte)Math.Min(255, col.R * k), (byte)Math.Min(255, col.G * k), (byte)Math.Min(255, col.B * k));
                            var g = new StreamGeometry();
                            using (var ctx = g.Open()) { ctx.BeginFigure(p1, true, true); ctx.LineTo(p2, true, true); ctx.LineTo(p3, true, true); }
                            g.Freeze();
                            var br = new SolidColorBrush(col);
                            dc.DrawGeometry(br, new Pen(br, 1), g);   // contorno da mesma cor: sem frestas entre os triângulos
                        };
                        for (int x = 0; x < cols; x++)
                            for (int y = 0; y < rows; y++)
                            {
                                if ((x + y) % 2 == 0) { tri(pts[x, y], pts[x + 1, y], pts[x, y + 1]); tri(pts[x + 1, y], pts[x + 1, y + 1], pts[x, y + 1]); }
                                else { tri(pts[x, y], pts[x + 1, y + 1], pts[x, y + 1]); tri(pts[x, y], pts[x + 1, y], pts[x + 1, y + 1]); }
                            }
                        dc.DrawRectangle(Glow(Colors.White, dark ? 0.12 : 0.35), null, new Rect(-w * 0.2, -h * 0.4, w * 0.9, h * 1.1));
                    };
                    vig = 0.2;
                    break;
                }
                case 6: // Montanhas Coloridas: camadas de serra, do claro (longe) ao forte (perto)
                {
                    string[] layers = dark ? new[] { "#5B3A8E", "#47307A", "#352563", "#241A4A", "#150F30" } : new[] { "#F7B8CF", "#EE93B6", "#C97AB8", "#9A64B3", "#6A479C" };
                    sharp = dc =>
                    {
                        dc.DrawRectangle(Lin(90, dark ? new[] { "#0B0F2E", "#2A1850", "#6B2F6B" } : new[] { "#FFD1DC", "#FFE3CC", "#FFF1D6" }), null, full);
                        var sun = dark ? C("#FFE7C2") : C("#FF8E6E");
                        dc.DrawEllipse(Glow(sun, 0.5), null, new Point(w * 0.68, h * 0.38), m * 0.3, m * 0.3);
                        dc.DrawEllipse(new SolidColorBrush(sun), null, new Point(w * 0.68, h * 0.38), m * 0.075, m * 0.075);
                        var rnd = new Random(21);
                        for (int L = 0; L < layers.Length; L++)
                        {
                            var g = new StreamGeometry();
                            using (var ctx = g.Open())
                            {
                                double baseY = h * (0.5 + L * 0.1);
                                ctx.BeginFigure(new Point(-10, h + 10), true, true);
                                int peaks = 6 + L * 2;
                                for (int i = 0; i <= peaks; i++)
                                {
                                    double x = -10 + (w + 20) * i / peaks;
                                    double y = baseY - (i % 2 == 0 ? rnd.NextDouble() * 0.06 + 0.07 : rnd.NextDouble() * 0.03) * h * (1.2 - L * 0.12);
                                    ctx.LineTo(new Point(x, y), true, true);
                                }
                                ctx.LineTo(new Point(w + 10, h + 10), true, false);
                            }
                            g.Freeze();
                            var col = C(layers[L]);
                            dc.DrawGeometry(new LinearGradientBrush(col, Color.FromRgb((byte)(col.R * 0.8), (byte)(col.G * 0.8), (byte)(col.B * 0.85)), 90), null, g);
                        }
                    };
                    vig = 0.15;
                    break;
                }
                default: // Redemoinho: anéis ondulados de cores vivas partindo de um canto
                {
                    string[] pal = dark ? new[] { "#3A0CA3", "#7209B7", "#F72585", "#4361EE", "#4CC9F0" } : new[] { "#FF8A80", "#FFC46B", "#7ED6A5", "#6FA8FF", "#B18CFF" };
                    sharp = dc =>
                    {
                        dc.DrawRectangle(new SolidColorBrush(C(pal[0])), null, full);
                        var ctr = new Point(-w * 0.04, h * 1.04);
                        double step = m * 0.12;
                        int n = (int)(Math.Sqrt(w * w + h * h) / step) + 3;
                        for (int k = n; k >= 1; k--)
                        {
                            var g = new StreamGeometry();
                            using (var ctx = g.Open())
                            {
                                const int N = 160;
                                double rr = step * k;
                                for (int i = 0; i <= N; i++)
                                {
                                    double a = Math.PI * 2 * i / N;
                                    double wob = 1 + 0.045 * Math.Sin(a * 3 + k * 0.5) + 0.02 * Math.Sin(a * 5 - k * 0.3);
                                    var p = new Point(ctr.X + Math.Cos(a) * rr * wob, ctr.Y + Math.Sin(a) * rr * wob);
                                    if (i == 0) ctx.BeginFigure(p, true, true); else ctx.LineTo(p, true, true);
                                }
                            }
                            g.Freeze();
                            var col = C(pal[k % pal.Length]);
                            if (dark) col = Color.FromRgb((byte)(col.R * 0.85), (byte)(col.G * 0.85), (byte)(col.B * 0.9));
                            dc.DrawGeometry(new SolidColorBrush(col), null, g);
                        }
                        dc.DrawRectangle(Glow(Colors.White, dark ? 0.08 : 0.25), null, new Rect(w * 0.3, -h * 0.5, w, h * 1.2));
                    };
                    vig = 0.22;
                    break;
                }
            }
            return Finish(soft, sharp, dark, w, h, vig);
        }
    }
}
