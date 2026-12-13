using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XerifeDock
{
    /// <summary>
    /// Quinta leva (1.4): papéis "vívidos", mais chamativos, no clima dos Macs, tablets e celulares atuais.
    /// Desenho próprio (nenhuma imagem da Apple, Samsung ou outra marca). Técnica: fundo em baixa resolução com
    /// desfoque (profundidade e sombras macias), formas da frente nítidas com luz e brilho na borda, vinheta e grão.
    /// </summary>
    public static partial class WallpaperPack2
    {
        public static readonly string[] VividNames = { "Vidro Líquido", "Ondas 3D", "Neon Suave", "Gotas de Cor", "Morros em Camadas", "Formas Flutuantes", "Gradiente de Malha", "Papel Dobrado", "Pôr do Sol em Faixas", "Escuro OLED" };

        public static Brush GrainBrush(bool dark) { return Grain(dark); }

        /// <summary>Forma orgânica fechada (bolha) com borda ondulada suave.</summary>
        static Geometry Blob(double cx, double cy, double rx, double ry, double wob, int lobes, double phase)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                const int N = 140;
                for (int i = 0; i <= N; i++)
                {
                    double a = Math.PI * 2 * i / N;
                    double k = 1 + wob * Math.Sin(lobes * a + phase) + wob * 0.45 * Math.Sin((lobes + 1) * a - phase * 1.7);
                    var p = new Point(cx + Math.Cos(a) * rx * k, cy + Math.Sin(a) * ry * k);
                    if (i == 0) ctx.BeginFigure(p, true, true); else ctx.LineTo(p, true, true);
                }
            }
            g.Freeze();
            return g;
        }

        /// <summary>Cápsula (pílula) girada.</summary>
        static Geometry Pill(double cx, double cy, double len, double thick, double angle)
        {
            var g = new RectangleGeometry(new Rect(cx - len / 2, cy - thick / 2, len, thick), thick / 2, thick / 2, new RotateTransform(angle, cx, cy));
            g.Freeze();
            return g;
        }

        /// <summary>A borda de cima de uma Wave (mesmo traçado), para a luz da crista.</summary>
        static Geometry Crest(double w, double h, double y, double amp, double phase, double freq)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                const int N = 120;
                for (int i = 0; i <= N; i++)
                {
                    double t = (double)i / N;
                    var p = new Point(-10 + (w + 20) * t, (y + amp * Math.Sin(phase + freq * Math.PI * 2 * t)) * h);
                    if (i == 0) ctx.BeginFigure(p, false, false); else ctx.LineTo(p, true, true);
                }
            }
            g.Freeze();
            return g;
        }

        static Color Mix(Color a, Color b, double t)
        {
            return Color.FromArgb((byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        }

        static Color Shade(Color c, double k) { return Color.FromArgb(c.A, (byte)Math.Min(255, c.R * k), (byte)Math.Min(255, c.G * k), (byte)Math.Min(255, c.B * k)); }

        static SolidColorBrush Sb(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        public static BitmapSource RenderVivid(int index, bool dark, int w, int h)
        {
            BitmapSource soft = null;
            Action<DrawingContext> sharp = null;
            double m = Math.Min(w, h), vig = 0.22;
            switch (index)
            {
                case 0: // Vidro Líquido: cores vivas ao fundo e grandes peças de vidro com borda de luz
                {
                    string[] blobs = dark ? new[] { "#FF2D87", "#7B2FF7", "#00B3FF", "#FF7A00", "#1B2CC1" } : new[] { "#FF7AB6", "#9B7BFF", "#4CC8FF", "#FFB25B", "#6E8BFF" };
                    double[,] bp = { { 0.18, 0.28, 0.42 }, { 0.62, 0.18, 0.46 }, { 0.86, 0.62, 0.4 }, { 0.3, 0.85, 0.42 }, { 0.6, 0.7, 0.3 } };
                    var glass = new[] { new[] { 0.34, 0.42, 0.26, 0.22, 0.4 }, new[] { 0.7, 0.46, 0.2, 0.26, 2.1 }, new[] { 0.52, 0.74, 0.16, 0.12, 4.0 } };
                    soft = Soft(w, h, 0.05, (dc, lw, lh) =>
                    {
                        double mm = Math.Min(lw, lh);
                        dc.DrawRectangle(Lin(120, dark ? new[] { "#090418", "#180A35" } : new[] { "#F4EEFF", "#E7F1FF" }), null, new Rect(0, 0, lw, lh));
                        for (int i = 0; i < blobs.Length; i++) dc.DrawEllipse(Glow(C(blobs[i]), dark ? 0.95 : 0.9), null, new Point(lw * bp[i, 0], lh * bp[i, 1]), mm * bp[i, 2] * 1.6, mm * bp[i, 2] * 1.4);
                        foreach (var gl in glass)   // sombra macia de cada peça de vidro
                            dc.DrawGeometry(Sb(Color.FromArgb(dark ? (byte)120 : (byte)55, 10, 0, 40)), null, Blob(lw * gl[0] + mm * 0.02, lh * gl[1] + mm * 0.05, mm * gl[2] * 1.05, mm * gl[3] * 1.05, 0.08, 3, gl[4]));
                    });
                    sharp = dc =>
                    {
                        foreach (var gl in glass)
                        {
                            var g = Blob(w * gl[0], h * gl[1], m * gl[2], m * gl[3], 0.08, 3, gl[4]);
                            var fill = new LinearGradientBrush { StartPoint = new Point(0.1, 0), EndPoint = new Point(0.9, 1) };
                            fill.GradientStops.Add(new GradientStop(Color.FromArgb(dark ? (byte)70 : (byte)120, 255, 255, 255), 0));
                            fill.GradientStops.Add(new GradientStop(Color.FromArgb(dark ? (byte)18 : (byte)40, 255, 255, 255), 0.55));
                            fill.GradientStops.Add(new GradientStop(Color.FromArgb(dark ? (byte)40 : (byte)70, 255, 255, 255), 1));
                            var rim = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
                            rim.GradientStops.Add(new GradientStop(Color.FromArgb(235, 255, 255, 255), 0));
                            rim.GradientStops.Add(new GradientStop(Color.FromArgb(30, 255, 255, 255), 0.5));
                            rim.GradientStops.Add(new GradientStop(Color.FromArgb(150, 255, 255, 255), 1));
                            dc.DrawGeometry(fill, new Pen(rim, m * 0.0035), g);
                            // reflexo curvo no alto da peça
                            dc.PushClip(g);
                            dc.DrawEllipse(Glow(Colors.White, dark ? 0.35 : 0.55), null, new Point(w * gl[0] - m * gl[2] * 0.35, h * gl[1] - m * gl[3] * 0.45), m * gl[2] * 0.7, m * gl[3] * 0.5);
                            dc.Pop();
                        }
                    };
                    vig = 0.2;
                    break;
                }
                case 1: // Ondas 3D: dobras coloridas com luz na crista e sombra embaixo
                {
                    string[][] c = dark
                        ? new[] { new[] { "#FF3CAC", "#784BA0" }, new[] { "#FF6A3D", "#C2185B" }, new[] { "#2B86C5", "#5B2C9F" }, new[] { "#00D2C1", "#1A4FC4" }, new[] { "#8E2DE2", "#3A0CA3" } }
                        : new[] { new[] { "#FF8FC7", "#B47CFF" }, new[] { "#FFA36B", "#FF5E8A" }, new[] { "#6FB8FF", "#8C6BFF" }, new[] { "#4FE3D2", "#4F86FF" }, new[] { "#C59BFF", "#7B5CFF" } };
                    soft = Soft(w, h, 0.03, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(Lin(100, dark ? new[] { "#0A0520", "#22093D" } : new[] { "#FFF0F7", "#EDEBFF" }), null, new Rect(0, 0, lw, lh));
                        for (int i = 0; i < c.Length; i++)
                        {
                            dc.PushTransform(new TranslateTransform(0, Math.Min(lw, lh) * 0.035));
                            dc.DrawGeometry(Sb(Color.FromArgb(dark ? (byte)150 : (byte)70, 20, 0, 40)), null, Wave(lw, lh, 0.26 + i * 0.13, 0.07, 0.6 + i * 1.1, 0.7 + i * 0.1));
                            dc.Pop();
                        }
                    });
                    sharp = dc =>
                    {
                        for (int i = 0; i < c.Length; i++)
                        {
                            var g = Wave(w, h, 0.26 + i * 0.13, 0.07, 0.6 + i * 1.1, 0.7 + i * 0.1);
                            var bounds = g.Bounds;
                            var br = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.25, 1) };
                            br.GradientStops.Add(new GradientStop(Shade(C(c[i][0]), 1.12), 0));
                            br.GradientStops.Add(new GradientStop(C(c[i][1]), 0.35));
                            br.GradientStops.Add(new GradientStop(Shade(C(c[i][1]), 0.55), 1));
                            dc.DrawGeometry(br, null, g);
                            dc.PushTransform(new TranslateTransform(0, m * 0.004));
                            dc.DrawGeometry(null, new Pen(new LinearGradientBrush(Color.FromArgb(dark ? (byte)150 : (byte)210, 255, 255, 255), Color.FromArgb(10, 255, 255, 255), 0), m * 0.004), Crest(w, h, 0.26 + i * 0.13, 0.07, 0.6 + i * 1.1, 0.7 + i * 0.1));
                            dc.Pop();
                        }
                    };
                    vig = 0.18;
                    break;
                }
                case 2: // Neon Suave: linhas de luz com brilho em volta
                {
                    string[] neon = dark ? new[] { "#FF2EC4", "#00E5FF", "#8C52FF", "#FF9E2C" } : new[] { "#FF4FB8", "#00B8E6", "#7A5CFF", "#FF8A3D" };
                    Func<double, double, int, Geometry> curve = (ww, hh, i) =>
                    {
                        var g = new StreamGeometry();
                        using (var ctx = g.Open())
                        {
                            ctx.BeginFigure(new Point(-ww * 0.1, hh * (1.0 - i * 0.16)), false, false);
                            ctx.BezierTo(new Point(ww * (0.25 + i * 0.06), hh * (0.15 + i * 0.16)), new Point(ww * (0.6 - i * 0.04), hh * (1.1 - i * 0.12)), new Point(ww * 1.1, hh * (0.2 + i * 0.2)), true, true);
                        }
                        g.Freeze();
                        return g;
                    };
                    soft = Soft(w, h, 0.03, (dc, lw, lh) =>
                    {
                        double mm = Math.Min(lw, lh);
                        dc.DrawRectangle(Lin(90, dark ? new[] { "#03020C", "#0B0624" } : new[] { "#F6F3FF", "#EEF4FF" }), null, new Rect(0, 0, lw, lh));
                        for (int i = 0; i < neon.Length; i++) dc.DrawGeometry(null, new Pen(Sb(A(C(neon[i]), dark ? 0.85 : 0.55)), mm * 0.06) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, curve(lw, lh, i));
                    });
                    sharp = dc =>
                    {
                        for (int i = 0; i < neon.Length; i++)
                        {
                            var g = curve(w, h, i);
                            dc.DrawGeometry(null, new Pen(Sb(A(C(neon[i]), 0.9)), m * 0.009) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
                            dc.DrawGeometry(null, new Pen(Sb(Color.FromArgb(dark ? (byte)230 : (byte)200, 255, 255, 255)), m * 0.0028) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
                        }
                    };
                    vig = 0.35;
                    break;
                }
                case 3: // Gotas de Cor: nuvens de tinta se espalhando na água, com fios finos de cor
                {
                    var rnd = new Random(5);
                    var drops = new List<double[]>();
                    double[,] spots = { { 0.18, 0.3 }, { 0.42, 0.62 }, { 0.7, 0.32 }, { 0.88, 0.72 }, { 0.28, 0.85 }, { 0.58, 0.12 }, { 0.08, 0.68 }, { 0.8, 0.05 } };
                    for (int i = 0; i < spots.GetLength(0); i++) drops.Add(new[] { spots[i, 0], spots[i, 1], 0.16 + rnd.NextDouble() * 0.12, 190 + i * 22, rnd.NextDouble() * 6 });
                    soft = Soft(w, h, 0.035, (dc, lw, lh) =>
                    {
                        double mm = Math.Min(lw, lh);
                        dc.DrawRectangle(Lin(90, dark ? new[] { "#06051A", "#120A2C" } : new[] { "#FFFFFF", "#F4F2FB" }), null, new Rect(0, 0, lw, lh));
                        foreach (var d in drops)
                            for (int k = 0; k < 5; k++)
                            {
                                var br = new RadialGradientBrush();
                                br.GradientStops.Add(new GradientStop(Hsv(d[3] + k * 12, dark ? 0.85 : 0.65, 1, dark ? 0.6 : 0.5), 0));
                                br.GradientStops.Add(new GradientStop(Hsv(d[3] + k * 12 + 20, dark ? 0.9 : 0.7, 1, 0), 1));
                                dc.DrawGeometry(br, null, Blob(lw * d[0] + Math.Cos(k * 1.7) * mm * 0.06, lh * d[1] + Math.Sin(k * 1.3) * mm * 0.05, mm * d[2] * (1.1 - k * 0.12), mm * d[2] * (0.9 - k * 0.1), 0.18, 3 + k, d[4] + k));
                            }
                    });
                    sharp = dc =>
                    {
                        foreach (var d in drops)
                            for (int k = 0; k < 4; k++)
                            {
                                var g = new StreamGeometry();
                                using (var ctx = g.Open())
                                {
                                    double cx = w * d[0], cy = h * d[1], r = m * d[2] * (0.5 + k * 0.18);
                                    ctx.BeginFigure(new Point(cx - r, cy + r * 0.2), false, false);
                                    ctx.BezierTo(new Point(cx - r * 0.3, cy - r * (0.9 + k * 0.1)), new Point(cx + r * 0.6, cy + r * 0.8), new Point(cx + r * 1.2, cy - r * 0.3), true, true);
                                }
                                g.Freeze();
                                dc.DrawGeometry(null, new Pen(Sb(Hsv(d[3] + k * 15, 0.5, 1, dark ? 0.35 : 0.4)), m * 0.0016) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
                            }
                    };
                    vig = dark ? 0.3 : 0.08;
                    break;
                }                case 4: // Morros em Camadas: perspectiva atmosférica, do longe (claro e borrado) ao perto (nítido)
                {
                    string[] sky = dark ? new[] { "#0B1035", "#2E1B5C", "#8A3B6E", "#F08A5D" } : new[] { "#7EC8FF", "#B9DCFF", "#FFD6C2", "#FFB38A" };
                    string[] layer = dark ? new[] { "#5A3E7E", "#46306E", "#33245A", "#231946", "#140E2E" } : new[] { "#8FB8E8", "#6E9AD8", "#5677C4", "#3F57A6", "#2A3A80" };
                    soft = Soft(w, h, 0.012, (dc, lw, lh) =>
                    {
                        double mm = Math.Min(lw, lh);
                        dc.DrawRectangle(Lin(90, sky), null, new Rect(0, 0, lw, lh));
                        dc.DrawEllipse(Glow(dark ? C("#FFC59E") : C("#FFF3D6"), 1), null, new Point(lw * 0.62, lh * 0.5), mm * 0.5, mm * 0.42);
                        for (int i = 0; i < 2; i++) dc.DrawGeometry(Sb(Mix(C(layer[i]), C(sky[2]), 0.45 - i * 0.15)), null, Wave(lw, lh, 0.5 + i * 0.07, 0.06, 1.1 + i * 1.6, 0.9 + i * 0.3));
                    });
                    sharp = dc =>
                    {
                        dc.DrawEllipse(Sb(dark ? C("#FFE2C4") : C("#FFFFFF")), null, new Point(w * 0.62, h * 0.5), m * 0.055, m * 0.055);
                        for (int i = 2; i < layer.Length; i++)
                        {
                            var g = Wave(w, h, 0.5 + i * 0.09, 0.07 - i * 0.008, 1.1 + i * 1.6, 0.9 + i * 0.25);
                            var col = C(layer[i]);
                            dc.DrawGeometry(new LinearGradientBrush(Shade(col, 1.18), Shade(col, 0.8), 90), null, g);
                            dc.DrawGeometry(null, new Pen(Sb(Color.FromArgb(dark ? (byte)60 : (byte)90, 255, 225, 200)), m * 0.002), Crest(w, h, 0.5 + i * 0.09, 0.07 - i * 0.008, 1.1 + i * 1.6, 0.9 + i * 0.25));
                        }
                    };
                    vig = 0.18;
                    break;
                }
                case 5: // Formas Flutuantes: esferas e pílulas 3D sobre fundo macio
                {
                    var shapes = new[]
                    {
                        new[] { 0.0, 0.26, 0.36, 0.15, 0, 330 }, new[] { 1.0, 0.62, 0.3, 0.34, 0.09, 200 }, new[] { 0.0, 0.78, 0.66, 0.1, 0, 30 },
                        new[] { 1.0, 0.44, 0.74, 0.28, 0.08, 265 }, new[] { 0.0, 0.84, 0.24, 0.07, 0, 170 }, new[] { 0.0, 0.12, 0.72, 0.06, 0, 50 },
                    };   // tipo (0 esfera, 1 pílula), x, y, tamanho, espessura, cor
                    soft = Soft(w, h, 0.04, (dc, lw, lh) =>
                    {
                        double mm = Math.Min(lw, lh);
                        dc.DrawRectangle(Lin(135, dark ? new[] { "#121020", "#231A3D" } : new[] { "#FDF1F7", "#ECEBFF" }), null, new Rect(0, 0, lw, lh));
                        dc.DrawEllipse(Glow(dark ? C("#5B3FD9") : C("#FFFFFF"), dark ? 0.5 : 0.9), null, new Point(lw * 0.35, lh * 0.3), mm * 0.7, mm * 0.6);
                        foreach (var s in shapes)
                        {
                            var p = new Point(lw * s[1] + mm * 0.03, lh * s[2] + mm * 0.07);
                            if (s[0] == 0) dc.DrawEllipse(Sb(Color.FromArgb(dark ? (byte)150 : (byte)70, 30, 10, 60)), null, p, mm * s[3], mm * s[3] * 0.9);
                            else dc.DrawGeometry(Sb(Color.FromArgb(dark ? (byte)150 : (byte)70, 30, 10, 60)), null, Pill(p.X, p.Y, mm * s[3], mm * s[4], -28));
                        }
                    });
                    sharp = dc =>
                    {
                        foreach (var s in shapes)
                        {
                            var p = new Point(w * s[1], h * s[2]);
                            var ball = new RadialGradientBrush { GradientOrigin = new Point(0.32, 0.26), Center = new Point(0.42, 0.38), RadiusX = 0.75, RadiusY = 0.75 };
                            ball.GradientStops.Add(new GradientStop(Hsv(s[5], 0.18, 1, 1), 0));
                            ball.GradientStops.Add(new GradientStop(Hsv(s[5], dark ? 0.75 : 0.55, 1, 1), 0.5));
                            ball.GradientStops.Add(new GradientStop(Hsv(s[5] + 20, 0.85, dark ? 0.5 : 0.72, 1), 1));
                            if (s[0] == 0) dc.DrawEllipse(ball, null, p, m * s[3], m * s[3]);
                            else
                            {
                                var g = Pill(p.X, p.Y, m * s[3], m * s[4], -28);
                                var lin = new LinearGradientBrush { StartPoint = new Point(0.3, 0), EndPoint = new Point(0.7, 1) };
                                lin.GradientStops.Add(new GradientStop(Hsv(s[5], 0.2, 1, 1), 0));
                                lin.GradientStops.Add(new GradientStop(Hsv(s[5], dark ? 0.75 : 0.55, 1, 1), 0.45));
                                lin.GradientStops.Add(new GradientStop(Hsv(s[5] + 20, 0.85, dark ? 0.45 : 0.7, 1), 1));
                                dc.DrawGeometry(lin, new Pen(Sb(Color.FromArgb(90, 255, 255, 255)), m * 0.0015), g);
                            }
                        }
                    };
                    vig = 0.15;
                    break;
                }
                case 6: // Gradiente de Malha: cores que se misturam devagar, como nos tablets
                {
                    string[] c = dark ? new[] { "#3A0CA3", "#F72585", "#4361EE", "#FF8C42", "#06D6A0", "#7209B7" } : new[] { "#FFB3C7", "#B8C0FF", "#9EE6FF", "#FFD6A5", "#C3F0CA", "#E4C1F9" };
                    double[,] p = { { 0.1, 0.15 }, { 0.85, 0.12 }, { 0.5, 0.5 }, { 0.15, 0.9 }, { 0.9, 0.85 }, { 0.55, 0.05 } };
                    soft = Soft(w, h, 0.17, (dc, lw, lh) =>
                    {
                        double mm = Math.Min(lw, lh);
                        dc.DrawRectangle(Sb(dark ? C("#140A2E") : C("#F6F0FF")), null, new Rect(0, 0, lw, lh));
                        for (int i = 0; i < c.Length; i++) dc.DrawEllipse(Glow(C(c[i]), 1), null, new Point(lw * p[i, 0], lh * p[i, 1]), mm * 0.95, mm * 0.8);
                    });
                    sharp = dc => dc.DrawRectangle(new LinearGradientBrush(Color.FromArgb(dark ? (byte)0 : (byte)40, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 45), null, new Rect(0, 0, w, h));
                    vig = dark ? 0.25 : 0.05;
                    break;
                }
                case 7: // Papel Dobrado: camadas de papel recortado com sombra
                {
                    string[] c = dark ? new[] { "#3B1C6B", "#4C2386", "#5E2BA0", "#7333B8", "#8A3ECF", "#A64BE0" } : new[] { "#FFE1E8", "#FFC8D6", "#FFADC4", "#FF91B0", "#FF759C", "#F65C8A" };
                    soft = Soft(w, h, 0.02, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(Sb(dark ? C("#1C0D38") : C("#FFF3F6")), null, new Rect(0, 0, lw, lh));
                        for (int i = 0; i < c.Length; i++)
                        {
                            dc.PushTransform(new TranslateTransform(0, Math.Min(lw, lh) * 0.03));
                            dc.DrawGeometry(Sb(Color.FromArgb(dark ? (byte)170 : (byte)60, dark ? (byte)20 : (byte)150, 0, dark ? (byte)40 : (byte)60)), null, Wave(lw, lh, 0.18 + i * 0.13, 0.05, 2.0 + i * 0.9, 0.55 + i * 0.12));
                            dc.Pop();
                        }
                    });
                    sharp = dc =>
                    {
                        for (int i = 0; i < c.Length; i++)
                        {
                            var col = C(c[i]);
                            dc.DrawGeometry(new LinearGradientBrush(Shade(col, 1.06), Shade(col, 0.94), 90), null, Wave(w, h, 0.18 + i * 0.13, 0.05, 2.0 + i * 0.9, 0.55 + i * 0.12));
                        }
                    };
                    vig = 0.15;
                    break;
                }
                case 8: // Pôr do Sol em Faixas: céu em camadas de laranja, rosa e roxo, sol com faixas e reflexo
                {
                    string[] sky = dark ? new[] { "#120B33", "#3D1460", "#8A1F6E", "#D9435E", "#FF8A4C" } : new[] { "#FFB86B", "#FF8F70", "#FF6F91", "#C86DD7", "#7F7FD5" };
                    sharp = dc =>
                    {
                        double hz = h * 0.66;
                        dc.DrawRectangle(Lin(90, dark ? sky : new[] { sky[4], sky[3], sky[2], sky[1], sky[0] }), null, new Rect(0, 0, w, hz));
                        var sunC = new Point(w * 0.5, hz);
                        dc.DrawEllipse(Glow(dark ? C("#FFB36B") : C("#FFF1C1"), 0.8), null, sunC, m * 0.45, m * 0.4);
                        var sun = new EllipseGeometry(sunC, m * 0.2, m * 0.2);
                        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, hz)));
                        dc.DrawGeometry(new LinearGradientBrush(C("#FFE66D"), C("#FF5E62"), 90), null, sun);
                        dc.PushClip(sun);
                        for (int i = 0; i < 6; i++)   // faixas cortando o sol
                        {
                            double y = hz - m * 0.025 - i * m * 0.03, th = m * (0.006 + i * 0.002);
                            dc.DrawRectangle(Lin(90, dark ? new[] { sky[3], sky[4] } : new[] { sky[1], sky[0] }), null, new Rect(sunC.X - m * 0.22, y - th, m * 0.44, th));
                        }
                        dc.Pop();
                        dc.Pop();
                        // nuvens em faixas
                        for (int i = 0; i < 4; i++)
                        {
                            double y = h * (0.18 + i * 0.09), x = w * (0.08 + (i % 2) * 0.55);
                            var cloud = new RadialGradientBrush(Color.FromArgb(dark ? (byte)70 : (byte)120, 255, 240, 235), Color.FromArgb(0, 255, 240, 235)); dc.DrawEllipse(cloud, null, new Point(x + w * 0.12, y), w * (0.16 - i * 0.015), m * 0.03);
                        }
                        dc.DrawRectangle(Lin(90, dark ? new[] { "#2A1450", "#0A0620" } : new[] { "#8C7FD9", "#3E3A8C" }), null, new Rect(0, hz, w, h - hz));
                        for (int i = 0; i < 22; i++)
                        {
                            double y = hz + h * 0.012 + i * h * 0.014, ww = m * (0.42 - i * 0.017);
                            if (ww <= 0) break;
                            dc.DrawRectangle(Sb(Color.FromArgb((byte)(170 - i * 7), 255, 200, 120)), null, new Rect(sunC.X - ww / 2, y, ww, h * 0.004));
                        }
                    };
                    vig = 0.22;
                    break;
                }
                default: // Escuro OLED: preto de verdade com um só arco de luz (o claro é a versão "papel")
                {
                    soft = Soft(w, h, 0.045, (dc, lw, lh) =>
                    {
                        double mm = Math.Min(lw, lh);
                        dc.DrawRectangle(Sb(dark ? Colors.Black : C("#F7F7FA")), null, new Rect(0, 0, lw, lh));
                        var g = new StreamGeometry();
                        using (var ctx = g.Open())
                        {
                            ctx.BeginFigure(new Point(-lw * 0.1, lh * 1.05), false, false);
                            ctx.BezierTo(new Point(lw * 0.25, lh * 0.55), new Point(lw * 0.75, lh * 0.55), new Point(lw * 1.1, lh * 1.05), true, true);
                        }
                        g.Freeze();
                        var pen = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
                        pen.GradientStops.Add(new GradientStop(C("#00C2FF"), 0));
                        pen.GradientStops.Add(new GradientStop(C("#7B5CFF"), 0.5));
                        pen.GradientStops.Add(new GradientStop(C("#FF3DA1"), 1));
                        dc.DrawGeometry(null, new Pen(pen, mm * 0.12) { Brush = pen }, g);
                    });
                    sharp = dc =>
                    {
                        var g = new StreamGeometry();
                        using (var ctx = g.Open())
                        {
                            ctx.BeginFigure(new Point(-w * 0.1, h * 1.05), false, false);
                            ctx.BezierTo(new Point(w * 0.25, h * 0.55), new Point(w * 0.75, h * 0.55), new Point(w * 1.1, h * 1.05), true, true);
                        }
                        g.Freeze();
                        dc.DrawGeometry(null, new Pen(Sb(Color.FromArgb(dark ? (byte)210 : (byte)255, 255, 255, 255)), m * 0.0035), g);
                    };
                    vig = 0;
                    break;
                }
            }
            return Finish(soft, sharp, dark, w, h, vig);
        }
    }
}
