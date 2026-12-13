using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace XerifeDock
{
    /// <summary>
    /// Deixa todos os ícones no padrão do macOS atual: "squircle" do mesmo tamanho, com sombra suave.
    /// Ícones que já são um bloco cheio são recortados no formato; os demais ficam sobre uma placa clara
    /// (como o macOS faz com ícones antigos). Os resultados vão para um cache em disco (abre rápido).
    /// Ícones próprios: coloque PNGs em %APPDATA%\XerifeDock\icones\ com o nome do app (ex.: "Google Chrome.png").
    /// </summary>
    public static class IconStyle
    {
        public const int Px = 128;
        const string Version = "v2";
        public static readonly string OverrideDir = Path.Combine(Settings.Dir, "icones");
        static readonly string CacheDir = Path.Combine(Settings.Dir, "cache");

        public static bool UseDrawn = true;

        /// <summary>Desenha um ícone próprio: fundo squircle com sombra (shape=true) ou forma livre (Lixeira, pastas).</summary>
        public static BitmapSource Compose(int px, Action<DrawingContext, Rect> draw, bool shape = true)
        {
            double pad = Math.Round(px * 0.07), box = px - 2 * pad;
            var geo = Squircle(pad, pad, box);
            var root = new ContainerVisual();
            if (shape)
            {
                var shadow = new DrawingVisual { Effect = new BlurEffect { Radius = px * 0.045, RenderingBias = RenderingBias.Quality } };
                using (var dc = shadow.RenderOpen())
                    dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(95, 0, 0, 0)), null, Squircle(pad, pad + px * 0.02, box));
                root.Children.Add(shadow);
            }
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                if (shape) dc.PushClip(geo);
                draw(dc, new Rect(pad, pad, box, box));
                if (shape)
                {
                    dc.Pop();
                    dc.DrawGeometry(null, new Pen(new LinearGradientBrush(Color.FromArgb(90, 255, 255, 255), Color.FromArgb(40, 0, 0, 0), 90), Math.Max(1, px / 110.0)), geo);
                }
            }
            root.Children.Add(dv);
            var rtb = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            rtb.Freeze();
            return rtb;
        }

        public static BitmapSource MacIcon(string target, string name, int px = Px)
        {
            return IconLook.Apply(MacIconRaw(target, name, px));
        }

        /// <summary>O ícone já está pronto no cache do disco? (então carregar é rápido e pode ser na hora)</summary>
        public static bool IsCached(string target, int px = Px)
        {
            try { return File.Exists(Path.Combine(CacheDir, Hash(target + "|" + px + "|" + Version) + ".png")); } catch { return false; }
        }

        static BitmapSource MacIconRaw(string target, string name, int px)
        {
            var ov = Override(name, target);
            if (ov != null) return ov;
            if (UseDrawn)
            {
                bool live;
                var d = DrawnIcons.For(target, name, px, out live);
                if (d != null) return d;
            }
            string cache = null;
            try
            {
                Directory.CreateDirectory(CacheDir);
                cache = Path.Combine(CacheDir, Hash(target + "|" + px + "|" + Version) + ".png");
                if (File.Exists(cache)) return LoadPng(cache);
            }
            catch { }
            var raw = IconLoader.Load(target, 256);
            if (raw == null) return null;
            var styled = Style(raw, px);
            try
            {
                if (cache != null)
                    using (var fs = File.Create(cache)) { var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(styled)); enc.Save(fs); }
            }
            catch { }
            return styled;
        }

        static BitmapSource Override(string name, string target)
        {
            try
            {
                if (!Directory.Exists(OverrideDir)) return null;
                var keys = new[] { name, SafeName(target) };
                foreach (var k in keys)
                {
                    if (string.IsNullOrWhiteSpace(k)) continue;
                    string f = Path.Combine(OverrideDir, SafeName(k) + ".png");
                    if (File.Exists(f)) return LoadPng(f);
                }
            }
            catch { }
            return null;
        }

        static string SafeName(string s)
        {
            if (s == null) return null;
            if (s.Contains("\\")) s = Path.GetFileNameWithoutExtension(s.Split('!')[0]);
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Trim();
        }

        static BitmapSource LoadPng(string f)
        {
            var b = new BitmapImage();
            b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(f); b.EndInit();
            b.Freeze();
            return b;
        }

        static string Hash(string s)
        {
            using (var md5 = MD5.Create())
                return string.Concat(md5.ComputeHash(Encoding.UTF8.GetBytes(s)).Select(x => x.ToString("x2")));
        }

        /// <summary>Superelipse (n=5): o "quadrado arredondado contínuo" dos ícones da Apple.</summary>
        public static Geometry Squircle(double x, double y, double size)
        {
            const int N = 96; const double n = 5;
            double r = size / 2, cx = x + r, cy = y + r;
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                for (int i = 0; i <= N; i++)
                {
                    double t = 2 * Math.PI * i / N, c = Math.Cos(t), s = Math.Sin(t);
                    var p = new Point(cx + r * Math.Sign(c) * Math.Pow(Math.Abs(c), 2 / n), cy + r * Math.Sign(s) * Math.Pow(Math.Abs(s), 2 / n));
                    if (i == 0) ctx.BeginFigure(p, true, true); else ctx.LineTo(p, true, false);
                }
            }
            g.Freeze();
            return g;
        }

        public static BitmapSource Style(BitmapSource src, int px)
        {
            double pad = Math.Round(px * 0.07);
            double box = px - 2 * pad;
            var geo = Squircle(pad, pad, box);

            var shadow = new DrawingVisual { Effect = new BlurEffect { Radius = px * 0.045, RenderingBias = RenderingBias.Quality } };
            using (var dc = shadow.RenderOpen())
            {
                var sg = Squircle(pad, pad + px * 0.02, box);
                dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(95, 0, 0, 0)), null, sg);
            }

            var icon = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
            using (var dc = icon.RenderOpen())
            {
                Int32Rect bbox;
                if (Analyze(src, out bbox))
                {
                    double over = box * 0.05;
                    dc.PushClip(geo);
                    dc.DrawImage(src, new Rect(pad - over, pad - over, box + 2 * over, box + 2 * over));
                    dc.Pop();
                }
                else
                {
                    dc.DrawGeometry(new LinearGradientBrush(Color.FromRgb(255, 255, 255), Color.FromRgb(228, 229, 234), 90), null, geo);
                    // recorta a área desenhada (ícones pequenos no meio de uma área vazia) e centraliza
                    ImageSource art = src;
                    if (bbox.Width > 0 && (bbox.Width < src.PixelWidth * 0.8 || bbox.Height < src.PixelHeight * 0.8))
                    {
                        int side = Math.Max(bbox.Width, bbox.Height);
                        int cx = bbox.X + bbox.Width / 2, cy = bbox.Y + bbox.Height / 2;
                        int x0 = Math.Max(0, Math.Min(src.PixelWidth - side, cx - side / 2));
                        int y0 = Math.Max(0, Math.Min(src.PixelHeight - side, cy - side / 2));
                        art = new CroppedBitmap(src, new Int32Rect(x0, y0, Math.Min(side, src.PixelWidth), Math.Min(side, src.PixelHeight)));
                    }
                    double inner = box * 0.66;
                    dc.DrawImage(art, new Rect(pad + (box - inner) / 2, pad + (box - inner) / 2, inner, inner));
                }
                // brilho fino na borda, como o vidro dos ícones do macOS
                dc.DrawGeometry(null, new Pen(new LinearGradientBrush(Color.FromArgb(90, 255, 255, 255), Color.FromArgb(40, 0, 0, 0), 90), Math.Max(1, px / 110.0)), geo);
            }

            var root = new ContainerVisual();
            root.Children.Add(shadow);
            root.Children.Add(icon);
            var rtb = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            rtb.Freeze();
            return rtb;
        }

        /// <summary>O ícone já é um bloco cheio (quadrado/arredondado opaco)? Também devolve a área desenhada.</summary>
        static bool Analyze(BitmapSource src, out Int32Rect bbox)
        {
            bbox = new Int32Rect();
            try
            {
                var b = src.Format == PixelFormats.Pbgra32 || src.Format == PixelFormats.Bgra32 ? src : new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
                int w = b.PixelWidth, h = b.PixelHeight, stride = w * 4;
                var px = new byte[stride * h];
                b.CopyPixels(px, stride, 0);
                int minX = w, minY = h, maxX = -1, maxY = -1;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (px[y * stride + x * 4 + 3] > 16) { if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
                if (maxX < 0) return false;
                int bw = maxX - minX + 1, bh = maxY - minY + 1;
                bbox = new Int32Rect(minX, minY, bw, bh);
                if (bw < w * 0.72 || bh < h * 0.72 || Math.Abs(bw - bh) > Math.Max(bw, bh) * 0.12) return false;
                int solid = 0;
                for (int y = minY; y <= maxY; y++)
                    for (int x = minX; x <= maxX; x++)
                        if (px[y * stride + x * 4 + 3] > 200) solid++;
                return solid > bw * bh * 0.86;
            }
            catch { return false; }
        }
    }
}
