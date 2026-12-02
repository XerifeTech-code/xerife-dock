using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace XerifeDock
{
    /// <summary>
    /// Pack de papéis de parede originais no estilo do macOS (12 temas, cada um em versão clara e escura).
    /// Tudo é desenhado por código na resolução exata do monitor (1080p, 1440p, 4K, 8K, ultrawide…).
    /// </summary>
    public static class WallpaperPack
    {
        static readonly string[] Base = { "Colinas", "Pétalas", "Ondas", "Costa", "Dunas", "Ilha", "Aurora", "Cores", "Esferas", "Horizonte", "Seda", "Grafite" };
        /// <summary>0–11: primeira leva (vetorial); 12–21: estilo macOS recente (profundidade, brilho, seda).</summary>
        public static readonly string[] Names = Base.Concat(WallpaperPack2.Names).ToArray();
        /// <summary>Ordem de exibição: os novos primeiro.</summary>
        public static int[] DisplayOrder { get { return Enumerable.Range(Base.Length, WallpaperPack2.Names.Length).Concat(Enumerable.Range(0, Base.Length)).ToArray(); } }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SystemParametersInfoW")] static extern bool SpiStr(uint a, uint p, StringBuilder s, uint w);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SystemParametersInfoW")] static extern bool SpiSet(uint a, uint p, string s, uint w);

        static string Folder { get { return Path.Combine(Settings.Dir, "papeis"); } }

        public static string CurrentWallpaper() { var sb = new StringBuilder(520); SpiStr(0x73, 520, sb, 0); return sb.ToString(); }

        public static bool DarkFor(Settings st)
        {
            if (st.WallpaperMode == "horario") { int h = DateTime.Now.Hour; return h < 7 || h >= 19; }   // claro de dia, escuro à noite
            return st.WallpaperMode == "escuro" || (st.WallpaperMode == "auto" && !Theme.Light);
        }

        /// <summary>Aplica o papel escolhido (se houver), na variante clara/escura certa.</summary>
        public static void Apply(Settings st)
        {
            if (st.WallpaperIndex < 0 || st.WallpaperIndex >= Names.Length) return;
            try
            {
                string cur = CurrentWallpaper();
                if (string.IsNullOrEmpty(st.WallpaperOriginal) && cur.IndexOf("xerife_papel", StringComparison.OrdinalIgnoreCase) < 0) { st.WallpaperOriginal = cur; st.Save(); }
                var mon = Native.Monitors().First().rcMonitor;
                int w = Math.Max(1280, mon.Right - mon.Left), h = Math.Max(720, mon.Bottom - mon.Top);
                string file = Ensure(st.WallpaperIndex, DarkFor(st), w, h, Folder);
                if (string.Equals(cur, file, StringComparison.OrdinalIgnoreCase)) return;
                using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
                    if (k != null) { k.SetValue("WallpaperStyle", "10"); k.SetValue("TileWallpaper", "0"); }   // preencher
                SpiSet(0x14, 0, file, 3);
            }
            catch (Exception ex) { Program.Log("Papel de parede: " + ex.Message); }
        }

        /// <summary>Volta o papel de parede que a pessoa usava antes.</summary>
        public static void RestoreOriginal(Settings st)
        {
            st.WallpaperIndex = -1; st.Save();
            if (!string.IsNullOrEmpty(st.WallpaperOriginal)) SpiSet(0x14, 0, st.WallpaperOriginal, 3);
        }

        /// <summary>Pasta com o pack em 4K que vem junto com o programa (instalador e portátil).</summary>
        public static string BundledFolder { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Papeis de Parede"); } }

        /// <summary>Papel pronto do pack que veio junto (se existir).</summary>
        static string Bundled(int index, bool dark)
        {
            try
            {
                if (!Directory.Exists(BundledFolder)) return null;
                string prefix = "xerife_papel_" + (index + 1).ToString("00") + "_" + Slug(Names[index]) + (dark ? "_escuro_" : "_claro_");
                return Directory.GetFiles(BundledFolder, prefix + "*.jpg").OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault();
            }
            catch { return null; }
        }

        public static string Ensure(int index, bool dark, int w, int h, string folder)
        {
            // usa o arquivo que veio com o programa (4K); só desenha na hora se ele não existir
            if (folder == Folder) { string b = Bundled(index, dark); if (b != null) return b; }
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "xerife_papel_" + (index + 1).ToString("00") + "_" + Slug(Names[index]) + (dark ? "_escuro_" : "_claro_") + w + "x" + h + ".jpg");
            if (File.Exists(file)) return file;
            var bmp = Render(index, dark, w, h);
            var opaque = new FormatConvertedBitmap(bmp, PixelFormats.Bgr24, null, 0);
            using (var fs = File.Create(file)) { var enc = new JpegBitmapEncoder { QualityLevel = 94 }; enc.Frames.Add(BitmapFrame.Create(opaque)); enc.Save(fs); }
            return file;
        }

        /// <summary>Salva o pack inteiro (claro e escuro) numa pasta.</summary>
        public static int Export(string folder, int w, int h)
        {
            int n = 0;
            for (int i = 0; i < Names.Length; i++) { Ensure(i, false, w, h, folder); Ensure(i, true, w, h, folder); n += 2; }
            return n;
        }

        static string Slug(string s)
        {
            var map = new[] { "á", "a", "à", "a", "ã", "a", "â", "a", "é", "e", "ê", "e", "í", "i", "ó", "o", "õ", "o", "ô", "o", "ú", "u", "ç", "c" };
            s = s.ToLowerInvariant().Replace(" ", "_");
            for (int i = 0; i < map.Length; i += 2) s = s.Replace(map[i], map[i + 1]);
            return s;
        }

        // ───────────────────────── desenho ─────────────────────────
        static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        static Color A(Color c, byte a) { return Color.FromArgb(a, c.R, c.G, c.B); }

        static LinearGradientBrush Lin(double angleDeg, params string[] stops)
        {
            double r = angleDeg * Math.PI / 180;
            var b = new LinearGradientBrush { StartPoint = new Point(0.5 - Math.Cos(r) / 2, 0.5 - Math.Sin(r) / 2), EndPoint = new Point(0.5 + Math.Cos(r) / 2, 0.5 + Math.Sin(r) / 2) };
            for (int i = 0; i < stops.Length; i++) b.GradientStops.Add(new GradientStop(C(stops[i]), stops.Length == 1 ? 0 : (double)i / (stops.Length - 1)));
            return b;
        }

        static RadialGradientBrush Glow(Color c, byte alpha)
        {
            var b = new RadialGradientBrush();
            b.GradientStops.Add(new GradientStop(A(c, alpha), 0));
            b.GradientStops.Add(new GradientStop(A(c, (byte)(alpha * 0.45)), 0.45));
            b.GradientStops.Add(new GradientStop(A(c, 0), 1));
            return b;
        }

        /// <summary>Faixa ondulada da esquerda à direita, fechada até "bottom".</summary>
        static Geometry Wave(double w, double h, double y, double amp, double phase, double freq, double bottom)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                const int N = 48;
                ctx.BeginFigure(new Point(-10, bottom), true, true);
                for (int i = 0; i <= N; i++)
                {
                    double x = -10 + (w + 20) * i / N;
                    double yy = y + amp * Math.Sin(phase + freq * Math.PI * 2 * i / N) + amp * 0.35 * Math.Sin(phase * 1.7 + freq * 2.3 * Math.PI * 2 * i / N);
                    ctx.LineTo(new Point(x, yy), true, true);
                }
                ctx.LineTo(new Point(w + 10, bottom), true, false);
            }
            g.Freeze();
            return g;
        }

        /// <summary>Faixa entre duas curvas (fita).</summary>
        static Geometry Ribbon(double w, double h, double y0, double y1, double amp, double phase, double tilt)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                const int N = 48;
                for (int pass = 0; pass < 2; pass++)
                    for (int k = 0; k <= N; k++)
                    {
                        int i = pass == 0 ? k : N - k;
                        double x = -20 + (w + 40) * i / N, t = (double)i / N;
                        double baseY = (pass == 0 ? y0 : y1) - tilt * h * t;
                        double yy = baseY + amp * Math.Sin(phase + Math.PI * 2 * t * 1.1 + (pass == 0 ? 0 : 0.6));
                        if (pass == 0 && k == 0) ctx.BeginFigure(new Point(x, yy), true, true); else ctx.LineTo(new Point(x, yy), true, true);
                    }
            }
            g.Freeze();
            return g;
        }

        public static BitmapSource Render(int index, bool dark, int w, int h)
        {
            if (index >= Base.Length) return WallpaperPack2.Render(index - Base.Length, dark, w, h);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var R = new Rect(0, 0, w, h);
                double m = Math.Min(w, h);
                switch (index)
                {
                    case 0: // Colinas
                    {
                        dc.DrawRectangle(dark ? Lin(90, "#0B1530", "#24365E", "#3C4C78") : Lin(90, "#A9D8FF", "#DDEFFF", "#FFF6E6"), null, R);
                        dc.DrawEllipse(Glow(dark ? C("#C9D6FF") : C("#FFF3D1"), dark ? (byte)110 : (byte)200), null, new Point(w * 0.72, h * 0.28), m * 0.28, m * 0.28);
                        string[] hills = dark ? new[] { "#22406A", "#1B3758", "#152D49", "#10243A", "#0A1A2C" } : new[] { "#A8E0CF", "#77C9B4", "#4BAF99", "#2F937F", "#1E7466" };
                        for (int i = 0; i < 5; i++)
                        {
                            var c = C(hills[i]);
                            var br = new LinearGradientBrush(Color.FromArgb(255, (byte)Math.Min(255, c.R + 22), (byte)Math.Min(255, c.G + 22), (byte)Math.Min(255, c.B + 22)), c, 90);
                            dc.DrawGeometry(br, null, Wave(w, h, h * (0.48 + i * 0.1), h * (0.07 - i * 0.008), i * 1.3 + 0.4, 0.75 + i * 0.12, h + 10));
                        }
                        break;
                    }
                    case 1: // Pétalas
                    {
                        dc.DrawRectangle(dark ? Lin(120, "#07060C", "#140B18", "#1E0E1A") : Lin(120, "#FFF7EE", "#FFE6CF", "#FFD3B4"), null, R);
                        var center = new Point(w * 0.36, h * 1.08);
                        string[][] pet = dark
                            ? new[] { new[] { "#FF7A18", "#AF002D" }, new[] { "#FF9A3D", "#C2185B" }, new[] { "#FFB347", "#8E24AA" }, new[] { "#FF6A3D", "#6A1B9A" }, new[] { "#FFC371", "#D81B60" }, new[] { "#FF8C42", "#4A148C" }, new[] { "#FFD29B", "#AD1457" } }
                            : new[] { new[] { "#FFB25B", "#FF5E62" }, new[] { "#FFC67A", "#FF7E5F" }, new[] { "#FFD59E", "#F76B8A" }, new[] { "#FFAF7A", "#E85D9B" }, new[] { "#FFE0B2", "#FF8A65" }, new[] { "#FFC1A1", "#D86FB0" }, new[] { "#FFE9C9", "#FF9E80" } };
                        for (int i = 0; i < pet.Length; i++)
                        {
                            double ang = -78 + i * 22;
                            dc.PushTransform(new RotateTransform(ang, center.X, center.Y));
                            var br = new LinearGradientBrush(C(pet[i][0]), C(pet[i][1]), 90) { Opacity = 0.82 };
                            dc.DrawEllipse(br, null, new Point(center.X, center.Y - h * 0.62), m * 0.2, h * 0.62);
                            dc.Pop();
                        }
                        break;
                    }
                    case 2: // Ondas
                    {
                        dc.DrawRectangle(dark ? Lin(135, "#0E0726", "#140C3A", "#081A33") : Lin(135, "#EBDDFF", "#D7E6FF", "#BFE7FF"), null, R);
                        string[][] bands = dark
                            ? new[] { new[] { "#3A1C71", "#D76D77" }, new[] { "#4E54C8", "#8F94FB" }, new[] { "#7F00FF", "#E100FF" }, new[] { "#1E3C72", "#2A5298" }, new[] { "#6A3093", "#A044FF" } }
                            : new[] { new[] { "#A18CD1", "#FBC2EB" }, new[] { "#8EC5FC", "#E0C3FC" }, new[] { "#B490CA", "#5EE7DF" }, new[] { "#C2E9FB", "#A1C4FD" }, new[] { "#FBC2EB", "#A6C1EE" } };
                        for (int i = 0; i < bands.Length; i++)
                        {
                            var br = new LinearGradientBrush(C(bands[i][0]), C(bands[i][1]), 0) { Opacity = dark ? 0.78 : 0.72 };
                            double y = h * (0.35 + i * 0.16);
                            dc.DrawGeometry(br, null, Ribbon(w, h, y, y + h * 0.22, h * 0.06, i * 1.1, 0.45));
                        }
                        break;
                    }
                    case 3: // Costa
                    {
                        dc.DrawRectangle(dark ? Lin(90, "#050B1E", "#0D1B3E") : Lin(90, "#FDEBD3", "#F9D3E1"), null, R);
                        string[][] layers = dark
                            ? new[] { new[] { "#1F2E6B", "#3B1E5A" }, new[] { "#2C3F8F", "#5A2378" }, new[] { "#3651B8", "#8A2B7E" }, new[] { "#2E7BD6", "#C2367A" }, new[] { "#1FA2E0", "#F05A5A" } }
                            : new[] { new[] { "#FFB199", "#FF0844" }, new[] { "#FF9A8B", "#FF6A88" }, new[] { "#FAD0C4", "#FF7EB3" }, new[] { "#7F7FD5", "#86A8E7" }, new[] { "#5EC6FF", "#4A6CF7" } };
                        for (int i = 0; i < layers.Length; i++)
                        {
                            var br = new LinearGradientBrush(C(layers[i][0]), C(layers[i][1]), 0);
                            dc.DrawGeometry(br, null, Wave(w, h, h * (0.22 + i * 0.15), h * 0.09, 2.1 + i * 0.7, 0.55, h + 10));
                        }
                        break;
                    }
                    case 4: // Dunas
                    {
                        dc.DrawRectangle(dark ? Lin(90, "#050816", "#1B1446", "#4B2C6B") : Lin(90, "#8DCBFF", "#CDE9FF", "#FFE7C7"), null, R);
                        if (dark)
                        {
                            var rnd = new Random(11);
                            for (int i = 0; i < 260; i++) dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)rnd.Next(70, 230), 255, 255, 255)), null, new Point(rnd.NextDouble() * w, rnd.NextDouble() * h * 0.55), m * 0.0012 + rnd.NextDouble() * m * 0.0016, m * 0.0012 + rnd.NextDouble() * m * 0.0016);
                        }
                        else dc.DrawEllipse(Glow(C("#FFF4D6"), 230), null, new Point(w * 0.28, h * 0.3), m * 0.24, m * 0.24);
                        string[] dunes = dark ? new[] { "#3A2147", "#2C1838", "#1E1028" } : new[] { "#F2C58E", "#E2A266", "#C98445" };
                        for (int i = 0; i < 3; i++)
                        {
                            var c = C(dunes[i]);
                            dc.DrawGeometry(new LinearGradientBrush(c, Color.Multiply(c, 0.78f), 90), null, Wave(w, h, h * (0.6 + i * 0.12), h * 0.05, 0.8 + i, 0.5, h + 10));
                        }
                        break;
                    }
                    case 5: // Ilha
                    {
                        dc.DrawRectangle(dark ? Lin(90, "#061229", "#18325A", "#2E4E7B") : Lin(90, "#6FB9FF", "#BFE2FF", "#FFE3C2"), null, R);
                        dc.DrawEllipse(Glow(dark ? C("#E6ECFF") : C("#FFF1C9"), dark ? (byte)150 : (byte)220), null, new Point(w * 0.66, h * 0.36), m * 0.18, m * 0.18);
                        var island = new StreamGeometry();
                        using (var ctx = island.Open())
                        {
                            ctx.BeginFigure(new Point(w * 0.12, h * 0.66), true, true);
                            ctx.BezierTo(new Point(w * 0.3, h * 0.5), new Point(w * 0.38, h * 0.26), new Point(w * 0.5, h * 0.3), true, true);
                            ctx.BezierTo(new Point(w * 0.6, h * 0.33), new Point(w * 0.7, h * 0.56), new Point(w * 0.9, h * 0.66), true, true);
                        }
                        dc.DrawGeometry(dark ? Lin(90, "#2B3B55", "#121B2B") : Lin(90, "#5C8A6B", "#2F4F3E"), null, island);
                        dc.DrawRectangle(dark ? Lin(90, "#1B3358", "#081426") : Lin(90, "#4FA3E0", "#1C5E9A"), null, new Rect(0, h * 0.66, w, h * 0.34));
                        for (int i = 0; i < 14; i++)
                        {
                            double y = h * (0.68 + i * 0.022), ww = w * (0.16 - i * 0.008);
                            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)(90 - i * 5), 255, 255, 255)), null, new Rect(w * 0.66 - ww / 2, y, ww, h * 0.004));
                        }
                        break;
                    }
                    case 6: // Aurora
                    {
                        dc.DrawRectangle(new SolidColorBrush(dark ? C("#060914") : C("#F4F7FB")), null, R);
                        string[] blobs = dark ? new[] { "#00C9A7", "#3D5AFE", "#7C4DFF", "#00B0FF", "#F50057" } : new[] { "#7FFFD4", "#9FA8FF", "#D1B3FF", "#8FD8FF", "#FFB3C8" };
                        double[,] pos = { { 0.2, 0.3 }, { 0.55, 0.2 }, { 0.85, 0.45 }, { 0.35, 0.75 }, { 0.75, 0.85 } };
                        for (int i = 0; i < blobs.Length; i++)
                            dc.DrawEllipse(Glow(C(blobs[i]), dark ? (byte)200 : (byte)230), null, new Point(w * pos[i, 0], h * pos[i, 1]), w * 0.42, h * 0.55);
                        var pen = new Pen(new SolidColorBrush(Color.FromArgb(dark ? (byte)22 : (byte)35, 255, 255, 255)), m * 0.0015);
                        for (int i = 0; i < 18; i++) dc.DrawGeometry(null, pen, Ribbon(w, h, h * (0.2 + i * 0.045), h * (0.2 + i * 0.045) + 1, h * 0.05, i * 0.25, 0.15));
                        break;
                    }
                    case 7: // Cores
                    {
                        dc.DrawRectangle(dark ? Lin(140, "#1A0B3D", "#3B1478", "#0E3B7A") : Lin(140, "#FFE259", "#FFA751", "#FF6A88"), null, R);
                        var sheen = new LinearGradientBrush(Color.FromArgb(dark ? (byte)90 : (byte)140, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90);
                        dc.DrawGeometry(sheen, null, Ribbon(w, h, h * 0.5, h * 0.78, h * 0.12, 0.3, 0.6));
                        dc.DrawGeometry(new LinearGradientBrush(Color.FromArgb(dark ? (byte)70 : (byte)110, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 0), null, Ribbon(w, h, h * 0.7, h * 0.86, h * 0.08, 1.4, 0.5));
                        break;
                    }
                    case 8: // Esferas
                    {
                        dc.DrawRectangle(dark ? Lin(120, "#0B0F1C", "#1B2138") : Lin(120, "#EEF2FF", "#D9E2FF"), null, R);
                        string[][] sph = dark
                            ? new[] { new[] { "#8E9BFF", "#2B2F8F" }, new[] { "#FF8EC7", "#7A1E5A" }, new[] { "#7FF0E0", "#0E5F66" }, new[] { "#FFD18E", "#8A4B12" } }
                            : new[] { new[] { "#B3C1FF", "#5A6CF0" }, new[] { "#FFC1E0", "#E0559E" }, new[] { "#B5FFF3", "#26B6A7" }, new[] { "#FFE6B5", "#F29E38" } };
                        double[,] sp = { { 0.3, 0.42, 0.22 }, { 0.62, 0.3, 0.14 }, { 0.72, 0.68, 0.18 }, { 0.42, 0.78, 0.1 } };
                        for (int i = 0; i < sph.Length; i++)
                        {
                            var c = new Point(w * sp[i, 0], h * sp[i, 1]); double r = m * sp[i, 2];
                            dc.DrawEllipse(Glow(Colors.Black, dark ? (byte)140 : (byte)60), null, new Point(c.X + r * 0.15, c.Y + r * 1.05), r * 1.0, r * 0.25);
                            var br = new RadialGradientBrush(C(sph[i][0]), C(sph[i][1])) { GradientOrigin = new Point(0.32, 0.28), Center = new Point(0.42, 0.38), RadiusX = 0.75, RadiusY = 0.75 };
                            dc.DrawEllipse(br, null, c, r, r);
                        }
                        break;
                    }
                    case 9: // Horizonte
                    {
                        dc.DrawRectangle(dark ? Lin(90, "#0F2027", "#203A43", "#2C5364") : Lin(90, "#FFC3A0", "#FF9A9E", "#FAD0C4"), null, new Rect(0, 0, w, h * 0.62));
                        dc.DrawEllipse(Glow(dark ? C("#FFE7A3") : C("#FFF0B3"), 255), null, new Point(w * 0.5, h * 0.6), m * 0.16, m * 0.16);
                        dc.DrawEllipse(new SolidColorBrush(dark ? C("#FFD27F") : C("#FFF4C2")), null, new Point(w * 0.5, h * 0.6), m * 0.06, m * 0.06);
                        dc.DrawRectangle(dark ? Lin(90, "#22414D", "#0B1A22") : Lin(90, "#F79B8F", "#7A6FD0"), null, new Rect(0, h * 0.62, w, h * 0.38));
                        for (int i = 0; i < 18; i++)
                        {
                            double y = h * (0.635 + i * 0.019), ww = m * (0.2 - i * 0.009);
                            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)(160 - i * 8), 255, 236, 190)), null, new Rect(w * 0.5 - ww / 2, y, ww, h * 0.0035));
                        }
                        break;
                    }
                    case 10: // Seda
                    {
                        dc.DrawRectangle(dark ? Lin(110, "#120F1F", "#24123A") : Lin(110, "#FDFBFB", "#EBEDEE"), null, R);
                        string[][] silk = dark
                            ? new[] { new[] { "#5B247A", "#1BCEDF" }, new[] { "#7F53AC", "#647DEE" }, new[] { "#C33764", "#1D2671" }, new[] { "#2B5876", "#4E4376" }, new[] { "#8E2DE2", "#4A00E0" }, new[] { "#B24592", "#F15F79" } }
                            : new[] { new[] { "#A1C4FD", "#C2E9FB" }, new[] { "#FBC2EB", "#A6C1EE" }, new[] { "#FDCBF1", "#E6DEE9" }, new[] { "#D4FC79", "#96E6A1" }, new[] { "#84FAB0", "#8FD3F4" }, new[] { "#FFECD2", "#FCB69F" } };
                        for (int i = 0; i < silk.Length; i++)
                        {
                            var br = new LinearGradientBrush(C(silk[i][0]), C(silk[i][1]), 20) { Opacity = dark ? 0.55 : 0.6 };
                            double y = h * (0.15 + i * 0.13);
                            dc.DrawGeometry(br, new Pen(new SolidColorBrush(Color.FromArgb(dark ? (byte)40 : (byte)90, 255, 255, 255)), m * 0.0012), Ribbon(w, h, y, y + h * 0.3, h * 0.1, i * 0.9, 0.25));
                        }
                        break;
                    }
                    default: // Grafite
                    {
                        dc.DrawRectangle(dark ? Lin(120, "#1C1D22", "#2B2D35", "#3A3D47") : Lin(120, "#F5F7FA", "#DDE3EE", "#C3CFE2"), null, R);
                        dc.DrawGeometry(new LinearGradientBrush(Color.FromArgb(dark ? (byte)40 : (byte)120, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90), null, Wave(w, h, h * 0.58, h * 0.08, 1.2, 0.45, h + 10));
                        dc.DrawGeometry(new LinearGradientBrush(Color.FromArgb(dark ? (byte)60 : (byte)40, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 270), null, Wave(w, h, h * 0.74, h * 0.06, 2.6, 0.5, h + 10));
                        break;
                    }
                }
                // vinheta suave (dá profundidade, como nos papéis do macOS)
                var vig = new RadialGradientBrush { Center = new Point(0.5, 0.45), GradientOrigin = new Point(0.5, 0.45), RadiusX = 0.85, RadiusY = 0.85 };
                vig.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.6));
                vig.GradientStops.Add(new GradientStop(Color.FromArgb(dark ? (byte)90 : (byte)35, 0, 0, 0), 1));
                dc.DrawRectangle(vig, null, R);
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }
    }
}
