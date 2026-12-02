using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XerifeDock
{
    /// <summary>
    /// Ícones originais desenhados por código no estilo do macOS (gradientes, squircle, brilho).
    /// Não copiam desenhos da Apple: são criações próprias para os apps do sistema.
    /// </summary>
    public static class DrawnIcons
    {
        static readonly CultureInfo pt = new CultureInfo("pt-BR");

        /// <summary>Ícone desenhado para este app, ou null. "live" = muda com o tempo (relógio/calendário).</summary>
        public static BitmapSource For(string target, string name, int px, out bool live)
        {
            live = false;
            string t = (target ?? "").ToLowerInvariant(), n = (name ?? "").ToLowerInvariant();
            if (t.EndsWith(@"\explorer.exe") || t.Contains("microsoft.windows.explorer")) return Files(px);
            if (t.Contains("immersivecontrolpanel")) return Gear(px);
            if (t.Contains("windowscalculator") || t.EndsWith(@"\calc.exe")) return Calculator(px);
            if (t.Contains("windowsnotepad") || t.EndsWith(@"\notepad.exe")) return Notes(px);
            if (t.Contains("windowsterminal") || t.EndsWith(@"\cmd.exe") || t.EndsWith(@"\powershell.exe") || t.EndsWith(@"\wt.exe")) return Terminal(px);
            if (t.Contains("windowsstore")) return Store(px);
            if (t.Contains("windows.photos")) return Photos(px);
            if (t.Contains("windowscamera")) return Camera(px);
            if (t.Contains("windowsalarms") || n == "relógio" || n == "alarmes e relógio") { live = true; return Clock(px, DateTime.Now); }
            if (t.Contains("calendar") || n == "calendário") { live = true; return Calendar(px, DateTime.Now); }
            if (t.Contains("windowslive.mail") || n == "email" || n == "mail") return Mail(px);
            if (t.Contains("microsoft.paint") || t.EndsWith(@"\mspaint.exe")) return Paint(px);
            if (t.Contains("zunemusic") || n == "reprodutor multimídia" || n == "media player") return Music(px);
            if (t.Contains("windowssoundrecorder") || n == "gravador de som") return Recorder(px);
            if (t.Contains("windowsmaps") || n == "mapas") return Maps(px);
            if (t.Contains("bingweather") || n == "clima") return Weather(px);
            if (t.Contains("screensketch") || t.EndsWith(@"\snippingtool.exe") || n == "ferramenta de captura") return Snip(px);
            if (t.EndsWith(@"\taskmgr.exe") || n == "gerenciador de tarefas") return Activity(px);
            return null;
        }

        public static bool IsLive(string target, string name)
        {
            string t = (target ?? "").ToLowerInvariant(), n = (name ?? "").ToLowerInvariant();
            return t.Contains("windowsalarms") || n == "relógio" || n == "alarmes e relógio" || t.Contains("calendar") || n == "calendário";
        }

        // ───────── auxiliares ─────────
        static Brush V(Color a, Color b) { return new LinearGradientBrush(a, b, 90); }
        static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        static Rect R(Rect r, double x0, double y0, double x1, double y1) { return new Rect(r.X + x0 * r.Width, r.Y + y0 * r.Height, (x1 - x0) * r.Width, (y1 - y0) * r.Height); }
        static Point P(Rect r, double x, double y) { return new Point(r.X + x * r.Width, r.Y + y * r.Height); }

        static void Text(DrawingContext dc, string s, Rect r, double cx, double cy, double size, Brush b, FontWeight w, string font = "Segoe UI")
        {
            var ft = new FormattedText(s, pt, FlowDirection.LeftToRight, new Typeface(new FontFamily(font), FontStyles.Normal, w, FontStretches.Normal), size * r.Width, b, 1.0);
            dc.DrawText(ft, new Point(r.X + cx * r.Width - ft.Width / 2, r.Y + cy * r.Height - ft.Height / 2));
        }

        // ───────── ícones ─────────
        public static BitmapSource Files(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#7CCBFF"), C("#1C78F0")), null, r);
                dc.DrawRoundedRectangle(new SolidColorBrush(C("#D4ECFF")), null, R(r, 0.17, 0.25, 0.47, 0.40), r.Width * 0.035, r.Width * 0.035);
                dc.DrawRoundedRectangle(new SolidColorBrush(C("#BFE1FF")), null, R(r, 0.17, 0.31, 0.83, 0.79), r.Width * 0.045, r.Width * 0.045);
                dc.DrawRoundedRectangle(V(C("#FFFFFF"), C("#DCEEFF")), null, R(r, 0.15, 0.39, 0.85, 0.81), r.Width * 0.05, r.Width * 0.05);
                var pen = new Pen(new SolidColorBrush(C("#7FB8F0")), r.Width * 0.02) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                dc.DrawLine(pen, P(r, 0.32, 0.53), P(r, 0.32, 0.62));
                dc.DrawLine(pen, P(r, 0.68, 0.53), P(r, 0.68, 0.62));
                var smile = new StreamGeometry();
                using (var g = smile.Open()) { g.BeginFigure(P(r, 0.34, 0.69), false, false); g.ArcTo(P(r, 0.66, 0.69), new Size(r.Width * 0.24, r.Width * 0.18), 0, false, SweepDirection.Counterclockwise, true, false); }
                dc.DrawGeometry(null, pen, smile);
            });
        }

        public static BitmapSource Gear(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#EDEDF1"), C("#A9ABB2")), null, r);
                var c = P(r, 0.5, 0.5); double R1 = r.Width * 0.36, R0 = r.Width * 0.29;
                var g = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    int teeth = 12;
                    for (int i = 0; i < teeth * 4; i++)
                    {
                        double a = Math.PI * 2 * i / (teeth * 4);
                        double rad = (i % 4 == 1 || i % 4 == 2) ? R1 : R0;
                        var p = new Point(c.X + rad * Math.Cos(a), c.Y + rad * Math.Sin(a));
                        if (i == 0) ctx.BeginFigure(p, true, true); else ctx.LineTo(p, true, true);
                    }
                }
                dc.DrawGeometry(V(C("#7A7D86"), C("#3B3D44")), null, g);
                dc.DrawEllipse(V(C("#E2E4E9"), C("#B8BBC2")), null, c, r.Width * 0.19, r.Width * 0.19);
                dc.DrawEllipse(V(C("#6E717A"), C("#45474E")), null, c, r.Width * 0.085, r.Width * 0.085);
            });
        }

        public static BitmapSource Calculator(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#3A3A3C"), C("#1C1C1E")), null, r);
                Text(dc, "42", r, 0.62, 0.22, 0.2, Brushes.White, FontWeights.Light);
                double[] xs = { 0.27, 0.5, 0.73 }, ys = { 0.46, 0.63, 0.8 };
                for (int row = 0; row < 3; row++)
                    for (int col = 0; col < 3; col++)
                    {
                        var b = col == 2 ? V(C("#FFB340"), C("#FF9500")) : row == 0 ? V(C("#C7C7CC"), C("#A5A5AA")) : V(C("#636366"), C("#4A4A4E"));
                        dc.DrawEllipse(b, null, P(r, xs[col], ys[row]), r.Width * 0.085, r.Width * 0.085);
                    }
            });
        }

        public static BitmapSource Notes(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#FFFFFF"), C("#F0F0F0")), null, r);
                dc.DrawRectangle(V(C("#FFDF5E"), C("#F5C21B")), null, R(r, 0, 0, 1, 0.27));
                var pen = new Pen(new SolidColorBrush(C("#D6D6D6")), r.Width * 0.014);
                foreach (var y in new[] { 0.43, 0.56, 0.69, 0.82 }) dc.DrawLine(pen, P(r, 0.12, y), P(r, 0.88, y));
                var dots = new SolidColorBrush(C("#C9A100"));
                for (int i = 0; i < 9; i++) dc.DrawEllipse(dots, null, P(r, 0.14 + i * 0.09, 0.275), r.Width * 0.01, r.Width * 0.01);
            });
        }

        public static BitmapSource Terminal(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#48484A"), C("#1C1C1E")), null, r);
                dc.DrawRectangle(new SolidColorBrush(C("#2C2C2E")), null, R(r, 0.08, 0.12, 0.92, 0.88));
                Text(dc, ">_", r, 0.36, 0.36, 0.3, new SolidColorBrush(C("#F2F2F7")), FontWeights.Bold, "Consolas");
            });
        }

        public static BitmapSource Store(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#2FC0FF"), C("#0A5FEA")), null, r);
                var pen = new Pen(Brushes.White, r.Width * 0.045) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                var handle = new StreamGeometry();
                using (var g = handle.Open()) { g.BeginFigure(P(r, 0.38, 0.42), false, false); g.ArcTo(P(r, 0.62, 0.42), new Size(r.Width * 0.12, r.Width * 0.14), 0, false, SweepDirection.Clockwise, true, false); }
                dc.DrawGeometry(null, pen, handle);
                dc.DrawRoundedRectangle(V(C("#FFFFFF"), C("#E3EEFF")), null, R(r, 0.25, 0.40, 0.75, 0.80), r.Width * 0.06, r.Width * 0.06);
                dc.DrawEllipse(new SolidColorBrush(C("#0A6CF0")), null, P(r, 0.5, 0.6), r.Width * 0.06, r.Width * 0.06);
            });
        }

        public static BitmapSource Photos(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#7FD4FF"), C("#2A8CFF")), null, r);
                dc.DrawEllipse(V(C("#FFE066"), C("#FFB300")), null, P(r, 0.70, 0.30), r.Width * 0.1, r.Width * 0.1);
                var hill1 = new StreamGeometry();
                using (var g = hill1.Open()) { g.BeginFigure(P(r, 0, 0.72), true, true); g.BezierTo(P(r, 0.25, 0.45), P(r, 0.45, 0.5), P(r, 0.62, 0.7), true, false); g.LineTo(P(r, 0.62, 1), true, false); g.LineTo(P(r, 0, 1), true, false); }
                var hill2 = new StreamGeometry();
                using (var g = hill2.Open()) { g.BeginFigure(P(r, 0.3, 1), true, true); g.BezierTo(P(r, 0.5, 0.55), P(r, 0.8, 0.5), P(r, 1, 0.62), true, false); g.LineTo(P(r, 1, 1), true, false); }
                dc.DrawGeometry(V(C("#5BD66E"), C("#2FA84A")), null, hill1);
                dc.DrawGeometry(V(C("#34C759"), C("#248A3D")), null, hill2);
            });
        }

        public static BitmapSource Camera(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#A1A1A6"), C("#58585C")), null, r);
                dc.DrawRoundedRectangle(new SolidColorBrush(C("#2C2C2E")), null, R(r, 0.36, 0.24, 0.58, 0.34), r.Width * 0.03, r.Width * 0.03);
                dc.DrawRoundedRectangle(V(C("#3A3A3C"), C("#1C1C1E")), null, R(r, 0.14, 0.31, 0.86, 0.77), r.Width * 0.07, r.Width * 0.07);
                var c = P(r, 0.5, 0.54);
                dc.DrawEllipse(new SolidColorBrush(C("#111113")), new Pen(new SolidColorBrush(C("#6E6E73")), r.Width * 0.02), c, r.Width * 0.19, r.Width * 0.19);
                dc.DrawEllipse(new RadialGradientBrush(C("#3D8BFF"), C("#06204A")), null, c, r.Width * 0.12, r.Width * 0.12);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), null, P(r, 0.45, 0.49), r.Width * 0.03, r.Width * 0.03);
            });
        }

        public static BitmapSource Mail(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#6CC3FF"), C("#0A68FF")), null, r);
                dc.DrawRoundedRectangle(V(C("#FFFFFF"), C("#E9F1FF")), null, R(r, 0.16, 0.30, 0.84, 0.72), r.Width * 0.04, r.Width * 0.04);
                var pen = new Pen(new SolidColorBrush(C("#9CC7FF")), r.Width * 0.03) { LineJoin = PenLineJoin.Round };
                var flap = new StreamGeometry();
                using (var g = flap.Open()) { g.BeginFigure(P(r, 0.17, 0.32), false, false); g.LineTo(P(r, 0.5, 0.55), true, false); g.LineTo(P(r, 0.83, 0.32), true, false); }
                dc.DrawGeometry(null, pen, flap);
            });
        }

        public static BitmapSource Paint(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#FFFFFF"), C("#ECECF1")), null, r);
                var pal = new StreamGeometry();
                using (var g = pal.Open())
                {
                    g.BeginFigure(P(r, 0.5, 0.16), true, true);
                    g.BezierTo(P(r, 0.92, 0.16), P(r, 0.92, 0.78), P(r, 0.62, 0.8), true, false);
                    g.BezierTo(P(r, 0.5, 0.82), P(r, 0.58, 0.66), P(r, 0.46, 0.68), true, false);
                    g.BezierTo(P(r, 0.3, 0.7), P(r, 0.1, 0.66), P(r, 0.12, 0.46), true, false);
                    g.BezierTo(P(r, 0.14, 0.26), P(r, 0.3, 0.16), P(r, 0.5, 0.16), true, false);
                }
                dc.DrawGeometry(V(C("#F7E3C1"), C("#E3C28F")), new Pen(new SolidColorBrush(C("#C9A36B")), r.Width * 0.012), pal);
                string[] cols = { "#FF3B30", "#FF9500", "#FFCC00", "#34C759", "#0A84FF", "#AF52DE" };
                double[,] pos = { { 0.32, 0.34 }, { 0.48, 0.26 }, { 0.65, 0.3 }, { 0.74, 0.45 }, { 0.27, 0.52 }, { 0.72, 0.62 } };
                for (int i = 0; i < 6; i++) dc.DrawEllipse(new SolidColorBrush(C(cols[i])), null, P(r, pos[i, 0], pos[i, 1]), r.Width * 0.055, r.Width * 0.055);
            });
        }

        public static BitmapSource Music(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#FF5F6D"), C("#FC2D55")), null, r);
                var note = new StreamGeometry();
                using (var g = note.Open())
                {
                    g.BeginFigure(P(r, 0.4, 0.66), true, true); g.LineTo(P(r, 0.4, 0.28), true, false); g.LineTo(P(r, 0.72, 0.22), true, false);
                    g.LineTo(P(r, 0.72, 0.6), true, false); g.LineTo(P(r, 0.66, 0.6), true, false); g.LineTo(P(r, 0.66, 0.33), true, false);
                    g.LineTo(P(r, 0.46, 0.37), true, false); g.LineTo(P(r, 0.46, 0.66), true, false);
                }
                dc.DrawGeometry(Brushes.White, null, note);
                dc.DrawEllipse(Brushes.White, null, P(r, 0.37, 0.68), r.Width * 0.09, r.Width * 0.07);
                dc.DrawEllipse(Brushes.White, null, P(r, 0.63, 0.62), r.Width * 0.09, r.Width * 0.07);
            });
        }

        public static BitmapSource Recorder(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#3A3A3C"), C("#1C1C1E")), null, r);
                var pen = new Pen(new SolidColorBrush(C("#FF453A")), r.Width * 0.045) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                double[] hs = { 0.12, 0.26, 0.4, 0.22, 0.34, 0.16, 0.28, 0.1 };
                for (int i = 0; i < hs.Length; i++) { double x = 0.2 + i * 0.086; dc.DrawLine(pen, P(r, x, 0.5 - hs[i] / 2), P(r, x, 0.5 + hs[i] / 2)); }
            });
        }

        public static BitmapSource Maps(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#BFEFC5"), C("#8EDC9A")), null, r);
                dc.DrawRectangle(new SolidColorBrush(C("#7EC8FF")), null, R(r, 0, 0, 0.35, 1));
                var road = new Pen(new SolidColorBrush(C("#FFFFFF")), r.Width * 0.06);
                dc.DrawLine(road, P(r, 0.2, 1), P(r, 1, 0.3));
                dc.DrawLine(new Pen(new SolidColorBrush(C("#FFD60A")), r.Width * 0.04), P(r, 0.55, 0), P(r, 0.75, 1));
                var pin = new StreamGeometry();
                using (var g = pin.Open()) { g.BeginFigure(P(r, 0.5, 0.72), true, true); g.BezierTo(P(r, 0.3, 0.48), P(r, 0.3, 0.24), P(r, 0.5, 0.24), true, false); g.BezierTo(P(r, 0.7, 0.24), P(r, 0.7, 0.48), P(r, 0.5, 0.72), true, false); }
                dc.DrawGeometry(V(C("#FF6B5E"), C("#E5352B")), null, pin);
                dc.DrawEllipse(Brushes.White, null, P(r, 0.5, 0.38), r.Width * 0.06, r.Width * 0.06);
            });
        }

        public static BitmapSource Weather(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#4FA8FF"), C("#1D6FE0")), null, r);
                dc.DrawEllipse(V(C("#FFE066"), C("#FFB300")), null, P(r, 0.38, 0.38), r.Width * 0.16, r.Width * 0.16);
                var w = Brushes.White;
                dc.DrawEllipse(w, null, P(r, 0.48, 0.62), r.Width * 0.16, r.Width * 0.12);
                dc.DrawEllipse(w, null, P(r, 0.66, 0.56), r.Width * 0.16, r.Width * 0.15);
                dc.DrawRoundedRectangle(w, null, R(r, 0.32, 0.6, 0.82, 0.74), r.Width * 0.07, r.Width * 0.07);
            });
        }

        public static BitmapSource Snip(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#FFFFFF"), C("#E9E9EE")), null, r);
                var dash = new Pen(new SolidColorBrush(C("#0A84FF")), r.Width * 0.035) { DashStyle = new DashStyle(new double[] { 2, 1.5 }, 0) };
                dc.DrawRoundedRectangle(null, dash, R(r, 0.18, 0.2, 0.82, 0.7), r.Width * 0.04, r.Width * 0.04);
                var blade = new Pen(new SolidColorBrush(C("#3A3A3C")), r.Width * 0.04) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                dc.DrawLine(blade, P(r, 0.42, 0.52), P(r, 0.74, 0.86));
                dc.DrawLine(blade, P(r, 0.58, 0.52), P(r, 0.26, 0.86));
                dc.DrawEllipse(null, new Pen(new SolidColorBrush(C("#FF3B30")), r.Width * 0.035), P(r, 0.3, 0.84), r.Width * 0.06, r.Width * 0.06);
                dc.DrawEllipse(null, new Pen(new SolidColorBrush(C("#FF3B30")), r.Width * 0.035), P(r, 0.7, 0.84), r.Width * 0.06, r.Width * 0.06);
            });
        }

        public static BitmapSource Activity(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#2C2C2E"), C("#111113")), null, r);
                var grid = new Pen(new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), r.Width * 0.01);
                for (int i = 1; i < 4; i++) dc.DrawLine(grid, P(r, 0.1, i * 0.25), P(r, 0.9, i * 0.25));
                var line = new StreamGeometry();
                using (var g = line.Open())
                {
                    g.BeginFigure(P(r, 0.1, 0.62), false, false);
                    double[] ys = { 0.62, 0.55, 0.6, 0.35, 0.5, 0.28, 0.45, 0.4, 0.2 };
                    for (int i = 1; i < ys.Length; i++) g.LineTo(P(r, 0.1 + i * 0.1, ys[i]), true, true);
                }
                dc.DrawGeometry(null, new Pen(new SolidColorBrush(C("#30D158")), r.Width * 0.04) { LineJoin = PenLineJoin.Round }, line);
            });
        }

        public static BitmapSource Clock(int px, DateTime now)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#2C2C2E"), C("#111113")), null, r);
                var c = P(r, 0.5, 0.5);
                dc.DrawEllipse(V(C("#FFFFFF"), C("#E9E9EE")), null, c, r.Width * 0.39, r.Width * 0.39);
                var tick = new Pen(new SolidColorBrush(C("#3A3A3C")), r.Width * 0.018) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                for (int i = 0; i < 12; i++)
                {
                    double a = Math.PI * 2 * i / 12;
                    dc.DrawLine(tick, new Point(c.X + Math.Sin(a) * r.Width * 0.31, c.Y - Math.Cos(a) * r.Width * 0.31), new Point(c.X + Math.Sin(a) * r.Width * 0.35, c.Y - Math.Cos(a) * r.Width * 0.35));
                }
                double ha = Math.PI * 2 * ((now.Hour % 12) + now.Minute / 60.0) / 12, ma = Math.PI * 2 * now.Minute / 60.0;
                var hp = new Pen(new SolidColorBrush(C("#1C1C1E")), r.Width * 0.04) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                var mp = new Pen(new SolidColorBrush(C("#1C1C1E")), r.Width * 0.026) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                dc.DrawLine(hp, c, new Point(c.X + Math.Sin(ha) * r.Width * 0.19, c.Y - Math.Cos(ha) * r.Width * 0.19));
                dc.DrawLine(mp, c, new Point(c.X + Math.Sin(ma) * r.Width * 0.29, c.Y - Math.Cos(ma) * r.Width * 0.29));
                dc.DrawEllipse(new SolidColorBrush(C("#FF9500")), null, c, r.Width * 0.035, r.Width * 0.035);
            });
        }

        public static BitmapSource Calendar(int px, DateTime now)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#FFFFFF"), C("#F2F2F7")), null, r);
                dc.DrawRectangle(V(C("#FF5A4F"), C("#F0372C")), null, R(r, 0, 0, 1, 0.28));
                string wd = now.ToString("ddd", pt).Replace(".", "").ToUpperInvariant();
                Text(dc, wd, r, 0.5, 0.14, 0.15, Brushes.White, FontWeights.SemiBold);
                Text(dc, now.Day.ToString(), r, 0.5, 0.62, 0.46, new SolidColorBrush(C("#1C1C1E")), FontWeights.Light);
            });
        }

        public static BitmapSource Launchpad(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawRectangle(V(C("#FAFAFC"), C("#D3D5DB")), null, r);
                string[] cols = { "#FF5E57", "#FFBD2E", "#28CD41", "#00C7BE", "#0A84FF", "#5E5CE6", "#BF5AF2", "#FF375F", "#FF9F0A" };
                for (int i = 0; i < 9; i++)
                {
                    double x = 0.22 + (i % 3) * 0.2, y = 0.22 + (i / 3) * 0.2;
                    dc.DrawRoundedRectangle(new SolidColorBrush(C(cols[i])), null, R(r, x, y, x + 0.16, y + 0.16), r.Width * 0.04, r.Width * 0.04);
                }
            });
        }

        /// <summary>Lixeira de tela metálica (cheia mostra papéis amassados).</summary>
        public static BitmapSource Trash(int px, bool full)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(70, 0, 0, 0), Color.FromArgb(0, 0, 0, 0)), null, P(r, 0.5, 0.95), r.Width * 0.3, r.Width * 0.05);
                if (full)
                {
                    var paper = new SolidColorBrush(C("#FAFAFA")); var edge = new Pen(new SolidColorBrush(C("#C7C7CC")), r.Width * 0.01);
                    dc.DrawEllipse(paper, edge, P(r, 0.38, 0.17), r.Width * 0.13, r.Width * 0.09);
                    dc.DrawEllipse(paper, edge, P(r, 0.6, 0.14), r.Width * 0.14, r.Width * 0.1);
                    dc.DrawEllipse(paper, edge, P(r, 0.5, 0.2), r.Width * 0.12, r.Width * 0.08);
                }
                var body = new StreamGeometry();
                using (var g = body.Open())
                {
                    g.BeginFigure(P(r, 0.22, 0.24), true, true);
                    g.LineTo(P(r, 0.78, 0.24), true, false);
                    g.LineTo(P(r, 0.71, 0.88), true, false);
                    g.QuadraticBezierTo(P(r, 0.7, 0.93), P(r, 0.64, 0.93), true, false);
                    g.LineTo(P(r, 0.36, 0.93), true, false);
                    g.QuadraticBezierTo(P(r, 0.3, 0.93), P(r, 0.29, 0.88), true, false);
                }
                dc.DrawGeometry(V(Color.FromArgb(235, 246, 246, 250), Color.FromArgb(235, 200, 204, 214)), new Pen(new SolidColorBrush(C("#8E8E93")), r.Width * 0.015), body);
                var rib = new Pen(new SolidColorBrush(Color.FromArgb(110, 120, 124, 134)), r.Width * 0.012);
                for (int i = 1; i < 8; i++)
                {
                    double f = i / 8.0;
                    dc.DrawLine(rib, P(r, 0.22 + 0.56 * f, 0.27), P(r, 0.29 + 0.42 * f, 0.9));
                }
                dc.DrawLine(rib, P(r, 0.24, 0.45), P(r, 0.76, 0.45));
                dc.DrawLine(rib, P(r, 0.26, 0.66), P(r, 0.74, 0.66));
                dc.DrawEllipse(V(C("#E5E5EA"), C("#AEAEB2")), new Pen(new SolidColorBrush(C("#8E8E93")), r.Width * 0.015), P(r, 0.5, 0.24), r.Width * 0.3, r.Width * 0.045);
            }, false);
        }

        /// <summary>Pasta azul do estilo macOS; glyph: "down" (Downloads), "doc" (Documentos) ou null.</summary>
        public static BitmapSource Folder(int px, string glyph)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(60, 0, 0, 0), Color.FromArgb(0, 0, 0, 0)), null, P(r, 0.5, 0.92), r.Width * 0.42, r.Width * 0.05);
                dc.DrawRoundedRectangle(new SolidColorBrush(C("#4AA3F7")), null, R(r, 0.07, 0.17, 0.43, 0.3), r.Width * 0.04, r.Width * 0.04);
                dc.DrawRoundedRectangle(new SolidColorBrush(C("#4AA3F7")), null, R(r, 0.07, 0.22, 0.93, 0.86), r.Width * 0.05, r.Width * 0.05);
                dc.DrawRoundedRectangle(V(C("#8FD0FF"), C("#3D9BF2")), null, R(r, 0.05, 0.33, 0.95, 0.89), r.Width * 0.05, r.Width * 0.05);
                var g = new SolidColorBrush(C("#1F6FCB"));
                var pen = new Pen(g, r.Width * 0.05) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                if (glyph == "down")
                {
                    dc.DrawLine(pen, P(r, 0.5, 0.45), P(r, 0.5, 0.73));
                    var arrow = new StreamGeometry();
                    using (var a = arrow.Open()) { a.BeginFigure(P(r, 0.39, 0.63), false, false); a.LineTo(P(r, 0.5, 0.75), true, false); a.LineTo(P(r, 0.61, 0.63), true, false); }
                    dc.DrawGeometry(null, pen, arrow);
                }
                else if (glyph == "doc")
                {
                    dc.DrawRoundedRectangle(null, new Pen(g, r.Width * 0.035), R(r, 0.4, 0.45, 0.6, 0.75), r.Width * 0.02, r.Width * 0.02);
                    var thin = new Pen(g, r.Width * 0.025);
                    dc.DrawLine(thin, P(r, 0.44, 0.55), P(r, 0.56, 0.55));
                    dc.DrawLine(thin, P(r, 0.44, 0.63), P(r, 0.56, 0.63));
                }
            }, false);
        }
    }
}
