using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace XerifeDock
{
    /// <summary>
    /// Terceira leva de papéis: minimalistas (desenho próprio, nada copiado da Apple). Poucas formas, cores calmas,
    /// degradês suaves com grão finíssimo. Cada um em versão clara e escura, na resolução exata do monitor.
    /// </summary>
    public static partial class WallpaperPack2
    {
        public static readonly string[] MinimalNames = { "Degradê Suave", "Dunas Mínimas", "Esfera", "Curvas de Nível", "Horizonte Calmo", "Vidro Fosco", "Arcos", "Tom Único" };

        static BitmapSource Finish(BitmapSource soft, Action<DrawingContext> sharp, bool dark, int w, int h, double vignette)
        {
            var final = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(final, BitmapScalingMode.HighQuality);
            using (var dc = final.RenderOpen())
            {
                if (soft != null) dc.DrawImage(soft, new Rect(0, 0, w, h));
                if (sharp != null) sharp(dc);
                if (vignette > 0)
                {
                    var vig = new RadialGradientBrush { Center = new Point(0.5, 0.45), GradientOrigin = new Point(0.5, 0.45), RadiusX = 0.85, RadiusY = 0.85 };
                    vig.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.6));
                    vig.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * vignette * (dark ? 1 : 0.35)), 0, 0, 0), 1));
                    dc.DrawRectangle(vig, null, new Rect(0, 0, w, h));
                }
                dc.DrawRectangle(Grain(dark), null, new Rect(0, 0, w, h));
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(final);
            rtb.Freeze();
            return rtb;
        }

        /// <summary>Camada desenhada em resolução cheia, com sombra suave opcional.</summary>
        static Geometry Wave(double w, double h, double y, double amp, double phase, double freq)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                const int N = 120;
                ctx.BeginFigure(new Point(-10, h + 10), true, true);
                for (int i = 0; i <= N; i++)
                {
                    double t = (double)i / N;
                    ctx.LineTo(new Point(-10 + (w + 20) * t, (y + amp * Math.Sin(phase + freq * Math.PI * 2 * t)) * h), true, true);
                }
                ctx.LineTo(new Point(w + 10, h + 10), true, false);
            }
            g.Freeze();
            return g;
        }

        public static BitmapSource RenderMinimal(int index, bool dark, int w, int h)
        {
            BitmapSource soft = null;
            Action<DrawingContext> sharp = null;
            double m = Math.Min(w, h), vig = 0.25;
            switch (index)
            {
                case 0: // Degradê Suave: três manchas de cor bem desfocadas
                {
                    string[] c = dark ? new[] { "#0B1026", "#3B1E6E", "#0E4D6E", "#7A2E5A" } : new[] { "#F6F1FF", "#C9D8FF", "#FFD6E7", "#C8F1E8" };
                    soft = Soft(w, h, 0.18, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(new SolidColorBrush(C(c[0])), null, new Rect(0, 0, lw, lh));
                        dc.DrawEllipse(new SolidColorBrush(C(c[1])), null, new Point(lw * 0.22, lh * 0.3), lw * 0.45, lh * 0.55);
                        dc.DrawEllipse(new SolidColorBrush(C(c[2])), null, new Point(lw * 0.85, lh * 0.75), lw * 0.45, lh * 0.5);
                        dc.DrawEllipse(new SolidColorBrush(C(c[3])), null, new Point(lw * 0.7, lh * 0.15), lw * 0.3, lh * 0.35);
                    });
                    vig = 0.15;
                    break;
                }
                case 1: // Dunas Mínimas: três camadas lisas, cores chapadas
                {
                    string[] c = dark ? new[] { "#120E1F", "#2A1E3D", "#3B2A52", "#4E3866", "#E8B4A0" } : new[] { "#FCE9DA", "#F4C7A8", "#E9A27E", "#D27C5C", "#FFF6EC" };
                    sharp = dc =>
                    {
                        dc.DrawRectangle(Lin(90, dark ? new[] { "#0D0A17", "#241A35" } : new[] { "#FFF4EA", "#FCE2CF" }), null, new Rect(0, 0, w, h));
                        dc.DrawEllipse(new SolidColorBrush(C(c[4])), null, new Point(w * 0.7, h * 0.36), m * 0.07, m * 0.07);
                        for (int i = 0; i < 3; i++)
                            dc.DrawGeometry(new SolidColorBrush(C(c[i + 1])), null, Wave(w, h, 0.55 + i * 0.13, 0.05 - i * 0.008, 1.2 + i * 2.1, 0.55 + i * 0.2));
                    };
                    vig = 0.1;
                    break;
                }
                case 2: // Esfera: uma bola de luz suave sobre fundo liso
                {
                    sharp = dc =>
                    {
                        dc.DrawRectangle(Lin(90, dark ? new[] { "#06070C", "#10131D" } : new[] { "#EEF0F5", "#DCE0EA" }), null, new Rect(0, 0, w, h));
                        double r = m * 0.28;
                        var c0 = new Point(w * 0.62, h * 0.52);
                        var shadow = new RadialGradientBrush();
                        shadow.GradientStops.Add(new GradientStop(Color.FromArgb(dark ? (byte)150 : (byte)70, 0, 0, 0), 0));
                        shadow.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1));
                        dc.DrawEllipse(shadow, null, new Point(c0.X + r * 0.15, c0.Y + r * 1.05), r * 1.1, r * 0.22);
                        var ball = new RadialGradientBrush { GradientOrigin = new Point(0.32, 0.28), Center = new Point(0.4, 0.38), RadiusX = 0.75, RadiusY = 0.75 };
                        foreach (var s in dark ? new[] { "#FFC6A8|0", "#F2608F|0.35", "#6B3FD1|0.75", "#1C1352|1" } : new[] { "#FFFFFF|0", "#BFD7FF|0.3", "#6E8BFF|0.7", "#3949C7|1" })
                            ball.GradientStops.Add(new GradientStop(C(s.Split('|')[0]), double.Parse(s.Split('|')[1], System.Globalization.CultureInfo.InvariantCulture)));
                        dc.DrawEllipse(ball, null, c0, r, r);
                    };
                    vig = 0.3;
                    break;
                }
                case 3: // Curvas de Nível: linhas finas paralelas, como um mapa
                {
                    sharp = dc =>
                    {
                        dc.DrawRectangle(new SolidColorBrush(C(dark ? "#0E1513" : "#EAF1EC")), null, new Rect(0, 0, w, h));
                        var pen = new Pen(new SolidColorBrush(dark ? Color.FromArgb(70, 120, 220, 180) : Color.FromArgb(90, 40, 110, 80)), Math.Max(1, m * 0.0016));
                        pen.Freeze();
                        var rnd = new Random(5);
                        for (int ring = 0; ring < 2; ring++)
                        {
                            var ctr = ring == 0 ? new Point(w * 0.3, h * 0.4) : new Point(w * 0.78, h * 0.7);
                            for (int k = 1; k < 26; k++)
                            {
                                var g = new StreamGeometry();
                                using (var ctx = g.Open())
                                {
                                    const int N = 90;
                                    double rr = m * 0.035 * k;
                                    for (int i = 0; i <= N; i++)
                                    {
                                        double a = Math.PI * 2 * i / N;
                                        double wob = 1 + 0.12 * Math.Sin(a * 3 + k * 0.35 + ring) + 0.06 * Math.Sin(a * 5 - k * 0.2);
                                        var p = new Point(ctr.X + Math.Cos(a) * rr * wob * 1.25, ctr.Y + Math.Sin(a) * rr * wob);
                                        if (i == 0) ctx.BeginFigure(p, false, true); else ctx.LineTo(p, true, true);
                                    }
                                }
                                g.Freeze();
                                dc.DrawGeometry(null, pen, g);
                            }
                        }
                    };
                    vig = 0.2;
                    break;
                }
                case 4: // Horizonte Calmo: céu, sol e mar em três faixas
                {
                    sharp = dc =>
                    {
                        dc.DrawRectangle(Lin(90, dark ? new[] { "#0B1030", "#2C2457", "#7B3F5E" } : new[] { "#FFE7D1", "#FFC9A8", "#FFB1A0" }), null, new Rect(0, 0, w, h * 0.62));
                        var sun = dark ? "#FFD2A6" : "#FF7A59";
                        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h * 0.62)));
                        dc.DrawEllipse(Glow(C(sun), dark ? 0.45 : 0.5), null, new Point(w * 0.5, h * 0.62), m * 0.32, m * 0.32);
                        dc.DrawEllipse(new SolidColorBrush(C(sun)), null, new Point(w * 0.5, h * 0.62), m * 0.11, m * 0.11);
                        dc.Pop();
                        dc.DrawRectangle(Lin(90, dark ? new[] { "#211A3E", "#0A0B1F" } : new[] { "#7FA7D9", "#3E6FB0" }), null, new Rect(0, h * 0.62, w, h * 0.38));
                        var refl = new SolidColorBrush(A(C(sun), dark ? 0.35 : 0.45));
                        for (int i = 0; i < 9; i++)
                        {
                            double y = h * (0.64 + i * 0.03), len = m * (0.2 - i * 0.017);
                            dc.DrawRoundedRectangle(refl, null, new Rect(w * 0.5 - len / 2, y, len, Math.Max(2, m * 0.006)), m * 0.003, m * 0.003);
                        }
                    };
                    vig = 0.2;
                    break;
                }
                case 5: // Vidro Fosco: placas de vidro arredondadas sobre cor
                {
                    soft = Soft(w, h, 0.12, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(new SolidColorBrush(C(dark ? "#0A0F1E" : "#E6ECFA")), null, new Rect(0, 0, lw, lh));
                        dc.DrawEllipse(new SolidColorBrush(C(dark ? "#2D5BFF" : "#8FB1FF")), null, new Point(lw * 0.3, lh * 0.65), lw * 0.28, lh * 0.38);
                        dc.DrawEllipse(new SolidColorBrush(C(dark ? "#FF4D8D" : "#FFB0CC")), null, new Point(lw * 0.75, lh * 0.35), lw * 0.24, lh * 0.34);
                    });
                    sharp = dc =>
                    {
                        var rects = new[] { new Rect(w * 0.16, h * 0.22, w * 0.34, h * 0.46), new Rect(w * 0.42, h * 0.36, w * 0.38, h * 0.42), new Rect(w * 0.6, h * 0.14, w * 0.22, h * 0.3) };
                        for (int i = 0; i < rects.Length; i++)
                        {
                            var fill = new LinearGradientBrush(Color.FromArgb(dark ? (byte)38 : (byte)90, 255, 255, 255), Color.FromArgb(dark ? (byte)10 : (byte)30, 255, 255, 255), 60);
                            var edge = new Pen(new LinearGradientBrush(Color.FromArgb(dark ? (byte)110 : (byte)200, 255, 255, 255), Color.FromArgb(10, 255, 255, 255), 60), Math.Max(1, m * 0.0018));
                            double rad = m * 0.04;
                            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(dark ? (byte)40 : (byte)18, 0, 0, 0)), null, new Rect(rects[i].X + m * 0.01, rects[i].Y + m * 0.018, rects[i].Width, rects[i].Height), rad, rad);
                            dc.DrawRoundedRectangle(fill, edge, rects[i], rad, rad);
                        }
                    };
                    vig = 0.2;
                    break;
                }
                case 6: // Arcos: arcos de cores terrosas, lado a lado
                {
                    string[] c = dark ? new[] { "#15110F", "#C2603F", "#E0A060", "#5E7F73", "#2F3D52" } : new[] { "#F7EFE4", "#D9774E", "#EBB873", "#7FA392", "#41587A" };
                    sharp = dc =>
                    {
                        dc.DrawRectangle(new SolidColorBrush(C(c[0])), null, new Rect(0, 0, w, h));
                        double baseY = h * 0.86, unit = m * 0.07;
                        Action<double, int, int> arch = (cx, rings, col) =>
                        {
                            for (int r = rings; r >= 1; r--)
                            {
                                double R = unit * r;
                                var g = new StreamGeometry();
                                using (var ctx = g.Open())
                                {
                                    ctx.BeginFigure(new Point(cx - R, baseY), true, true);
                                    ctx.ArcTo(new Point(cx + R, baseY), new Size(R, R), 0, false, SweepDirection.Clockwise, true, true);
                                }
                                g.Freeze();
                                dc.DrawGeometry(new SolidColorBrush(C(c[1 + (col + r) % 4])), null, g);
                            }
                        };
                        arch(w * 0.3, 5, 0);
                        arch(w * 0.62, 4, 2);
                        arch(w * 0.84, 3, 1);
                        dc.DrawEllipse(new SolidColorBrush(C(c[2])), null, new Point(w * 0.72, h * 0.28), m * 0.06, m * 0.06);
                    };
                    vig = 0.08;
                    break;
                }
                default: // Tom Único: degradê monocromático com luz lateral
                {
                    soft = Soft(w, h, 0.1, (dc, lw, lh) =>
                    {
                        dc.DrawRectangle(Lin(120, dark ? new[] { "#05080F", "#0C1A33", "#123A66" } : new[] { "#D9E7FF", "#A9C6F5", "#6F98DB" }), null, new Rect(0, 0, lw, lh));
                        dc.DrawEllipse(Glow(dark ? C("#4F8DFF") : C("#FFFFFF"), 0.55), null, new Point(lw * 0.15, lh * 0.2), lw * 0.6, lh * 0.7);
                    });
                    vig = 0.25;
                    break;
                }
            }
            return Finish(soft, sharp, dark, w, h, vig);
        }
    }
}
