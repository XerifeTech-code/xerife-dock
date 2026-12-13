using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XerifeDock
{
    /// <summary>
    /// Paisagens com cara de foto (1.4), no clima dos papéis de lugares do Mac. Foram geradas com IA local
    /// (sem nenhuma foto da Apple) e ampliadas para 4K. Como são fotos, vêm como arquivo junto do programa
    /// (pasta "Papeis de Parede"); no projeto ficam em assets\paisagens.
    /// </summary>
    public static class Paisagens
    {
        public static readonly string[] Names = { "Montanhas ao Amanhecer", "Falésias", "Deserto", "Floresta na Neblina", "Lago Espelhado", "Cidade ao Longe" };
        static readonly string[] Files = { "1_montanhas", "2_falesias", "3_deserto", "4_floresta", "5_lago", "6_cidade" };

        /// <summary>Foto original (4K) da paisagem: a do pack que veio junto ou a do projeto.</summary>
        public static string Source(int i, bool dark)
        {
            string b = WallpaperPack.BundledFile(WallpaperPack.PhotoStart + i, dark);
            if (b != null) return b;
            string name = "paisagem_" + Files[i] + (dark ? "_escuro" : "_claro") + ".jpg";
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int up = 0; up < 4 && dir != null; up++)
            {
                string f = Path.Combine(dir, "assets", "paisagens", name);
                if (File.Exists(f)) return f;
                dir = Path.GetDirectoryName(dir.TrimEnd('\\'));
            }
            return null;
        }

        public static BitmapSource Render(int i, bool dark, int w, int h)
        {
            string f = Source(i, dark);
            if (f != null)
                try
                {
                    var src = new BitmapImage();
                    src.BeginInit();
                    src.UriSource = new Uri(f);
                    src.CacheOption = BitmapCacheOption.OnLoad;
                    src.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                    if (w < 1600) src.DecodePixelWidth = Math.Max(w, (int)(h * 16.0 / 9)) + 2;   // miniatura: decodifica pequeno
                    src.EndInit();
                    src.Freeze();
                    // preencher (cortando o que sobrar), como o Windows faz com o papel
                    double s = Math.Max((double)w / src.PixelWidth, (double)h / src.PixelHeight);
                    double dw = src.PixelWidth * s, dh = src.PixelHeight * s;
                    var dv = new DrawingVisual();
                    RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.HighQuality);
                    using (var dc = dv.RenderOpen()) dc.DrawImage(src, new Rect((w - dw) / 2, (h - dh) / 2, dw, dh));
                    var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                    rtb.Render(dv);
                    rtb.Freeze();
                    return rtb;
                }
                catch (Exception ex) { Program.Log("Paisagem: " + ex.Message); }
            // sem a foto: um céu simples no lugar
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen())
                dc.DrawRectangle(new LinearGradientBrush(dark ? Color.FromRgb(16, 24, 56) : Color.FromRgb(140, 196, 255), dark ? Color.FromRgb(60, 40, 90) : Color.FromRgb(255, 220, 190), 90), null, new Rect(0, 0, w, h));
            var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            r.Render(v);
            r.Freeze();
            return r;
        }
    }
}
