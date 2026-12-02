using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace XerifeDock
{
    /// <summary>
    /// Cursores pretos no estilo do macOS (desenho próprio), em vários tamanhos para ficar nítido em 1080p, 4K e 8K.
    /// Ligar troca o esquema de cursores do Windows; desligar devolve exatamente o que estava antes.
    /// </summary>
    public static class MacCursors
    {
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint p, IntPtr v, uint w);
        const string Key = @"Control Panel\Cursors";
        static readonly string[] Roles = { "Arrow", "Hand", "IBeam", "Wait", "AppStarting", "Crosshair", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "No", "Help", "UpArrow" };
        static string Folder { get { return Path.Combine(Settings.Dir, "cursores"); } }
        static string BackupFile { get { return Path.Combine(Settings.Dir, "cursores_originais.txt"); } }
        static readonly int[] Sizes = { 32, 48, 64, 96, 128 };

        public static void Apply(bool on)
        {
            try { if (on) Enable(); else Disable(); }
            catch (Exception ex) { Program.Log("Cursor: " + ex.Message); }
        }

        static void Enable()
        {
            Directory.CreateDirectory(Folder);
            using (var k = Registry.CurrentUser.CreateSubKey(Key))
            {
                // guarda o esquema atual (uma vez só)
                if (!File.Exists(BackupFile))
                {
                    var lines = new List<string> { "(padrão)=" + (k.GetValue("") as string ?? "") };
                    foreach (var r in Roles) lines.Add(r + "=" + (k.GetValue(r) as string ?? ""));
                    File.WriteAllLines(BackupFile, lines.ToArray());
                }
                foreach (var r in Roles)
                {
                    string f = Path.Combine(Folder, "xerife_" + r.ToLowerInvariant() + ".cur");
                    if (!File.Exists(f)) WriteCur(f, r);
                    k.SetValue(r, f, RegistryValueKind.ExpandString);
                }
                k.SetValue("", "Xerife Dock (preto)");
            }
            SystemParametersInfo(0x57, 0, IntPtr.Zero, 3);   // SPI_SETCURSORS: recarrega na hora
        }

        static void Disable()
        {
            if (!File.Exists(BackupFile)) return;
            using (var k = Registry.CurrentUser.CreateSubKey(Key))
                foreach (var line in File.ReadAllLines(BackupFile))
                {
                    int i = line.IndexOf('='); if (i < 0) continue;
                    string name = line.Substring(0, i), val = line.Substring(i + 1);
                    if (name == "(padrão)") k.SetValue("", val); else k.SetValue(name, val, RegistryValueKind.ExpandString);
                }
            File.Delete(BackupFile);
            SystemParametersInfo(0x57, 0, IntPtr.Zero, 3);
        }

        // ───────── arquivo .cur (vários tamanhos, 32 bits com transparência) ─────────
        static void WriteCur(string file, string role)
        {
            var images = new List<byte[]>();
            var hot = new List<Point>();
            foreach (int s in Sizes)
            {
                Point hs;
                var bmp = Draw(role, s, out hs);
                images.Add(Dib(bmp));
                hot.Add(hs);
            }
            using (var fs = File.Create(file))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write((ushort)0); bw.Write((ushort)2); bw.Write((ushort)Sizes.Length);
                int offset = 6 + 16 * Sizes.Length;
                for (int i = 0; i < Sizes.Length; i++)
                {
                    int s = Sizes[i];
                    bw.Write((byte)(s >= 256 ? 0 : s)); bw.Write((byte)(s >= 256 ? 0 : s)); bw.Write((byte)0); bw.Write((byte)0);
                    bw.Write((ushort)Math.Round(hot[i].X)); bw.Write((ushort)Math.Round(hot[i].Y));
                    bw.Write(images[i].Length); bw.Write(offset);
                    offset += images[i].Length;
                }
                foreach (var img in images) bw.Write(img);
            }
        }

        static byte[] Dib(BitmapSource bmp)
        {
            int w = bmp.PixelWidth, h = bmp.PixelHeight, stride = w * 4;
            var px = new byte[stride * h];
            new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0).CopyPixels(px, stride, 0);
            int maskStride = ((w + 31) / 32) * 4;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(40); bw.Write(w); bw.Write(h * 2); bw.Write((ushort)1); bw.Write((ushort)32);
                bw.Write(0); bw.Write(stride * h + maskStride * h); bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);
                for (int y = h - 1; y >= 0; y--) bw.Write(px, y * stride, stride);   // de baixo para cima
                bw.Write(new byte[maskStride * h]);                                     // máscara AND vazia (usa o alfa)
                return ms.ToArray();
            }
        }

        // ───────── desenho (coordenadas numa grade de 32×32) ─────────
        static Geometry G(string d) { return Geometry.Parse(d).Clone(); }   // cópia editável (algumas recebem rotação)

        public static BitmapSource Draw(string role, int size, out Point hotspot)
        {
            double k = size / 32.0;
            var black = Brushes.Black; var white = Brushes.White;
            Geometry shape; Brush fill = black; Brush edge = white; double edgeW = 1.5; Point hs = new Point(16, 16);
            Action<DrawingContext> extra = null;
            switch (role)
            {
                case "Arrow":
                    shape = G("M4,2 L4,24.5 L9.4,19.6 L13.2,28.2 L17,26.6 L13.3,18.2 L20.6,18.2 Z"); hs = new Point(4, 2); break;
                case "UpArrow":
                    shape = G("M16,3 L24,13 L19,13 L19,28 L13,28 L13,13 L8,13 Z"); hs = new Point(16, 3); break;
                case "Hand":
                {
                    var g = new GeometryGroup { FillRule = FillRule.Nonzero };
                    g.Children.Add(new RectangleGeometry(new Rect(11, 3, 4.6, 15), 2.3, 2.3));
                    g.Children.Add(new RectangleGeometry(new Rect(15.2, 9, 4.2, 10), 2.1, 2.1));
                    g.Children.Add(new RectangleGeometry(new Rect(19, 10.5, 4.2, 9), 2.1, 2.1));
                    g.Children.Add(new RectangleGeometry(new Rect(22.6, 12.5, 3.8, 8), 1.9, 1.9));
                    g.Children.Add(new RectangleGeometry(new Rect(10.5, 14, 15.9, 14.5), 5, 5));
                    var thumb = new RectangleGeometry(new Rect(5.5, 14.5, 4.2, 10), 2.1, 2.1) { Transform = new RotateTransform(-35, 7.6, 19.5) };
                    g.Children.Add(thumb);
                    shape = Geometry.Combine(Geometry.Combine(Geometry.Combine(g.Children[0], g.Children[1], GeometryCombineMode.Union, null),
                        Geometry.Combine(g.Children[2], g.Children[3], GeometryCombineMode.Union, null), GeometryCombineMode.Union, null),
                        Geometry.Combine(g.Children[4], g.Children[5], GeometryCombineMode.Union, null), GeometryCombineMode.Union, null);
                    fill = white; edge = black; edgeW = 1.4; hs = new Point(13.3, 3);   // como no Mac: mão branca com contorno preto
                    break;
                }
                case "IBeam":
                    shape = G("M10,4 L14.5,4 Q16,4 16,5.5 Q16,4 17.5,4 L22,4 L22,6 L17.2,6 L17.2,15 L19.5,15 L19.5,17 L17.2,17 L17.2,26 L22,26 L22,28 L17.5,28 Q16,28 16,26.5 Q16,28 14.5,28 L10,28 L10,26 L14.8,26 L14.8,17 L12.5,17 L12.5,15 L14.8,15 L14.8,6 L10,6 Z");
                    hs = new Point(16, 16); edgeW = 1.3; break;
                case "Crosshair":
                    shape = G("M15,3 L17,3 L17,15 L29,15 L29,17 L17,17 L17,29 L15,29 L15,17 L3,17 L3,15 L15,15 Z"); hs = new Point(16, 16); break;
                case "SizeWE":
                    shape = G("M2,16 L9,9 L9,13.5 L23,13.5 L23,9 L30,16 L23,23 L23,18.5 L9,18.5 L9,23 Z"); break;
                case "SizeNS":
                    shape = G("M2,16 L9,9 L9,13.5 L23,13.5 L23,9 L30,16 L23,23 L23,18.5 L9,18.5 L9,23 Z"); shape.Transform = new RotateTransform(90, 16, 16); break;
                case "SizeNWSE":
                    shape = G("M2,16 L9,9 L9,13.5 L23,13.5 L23,9 L30,16 L23,23 L23,18.5 L9,18.5 L9,23 Z"); shape.Transform = new RotateTransform(45, 16, 16); break;
                case "SizeNESW":
                    shape = G("M2,16 L9,9 L9,13.5 L23,13.5 L23,9 L30,16 L23,23 L23,18.5 L9,18.5 L9,23 Z"); shape.Transform = new RotateTransform(-45, 16, 16); break;
                case "SizeAll":
                    shape = G("M16,2 L21,7.5 L17.6,7.5 L17.6,14.4 L24.5,14.4 L24.5,11 L30,16 L24.5,21 L24.5,17.6 L17.6,17.6 L17.6,24.5 L21,24.5 L16,30 L11,24.5 L14.4,24.5 L14.4,17.6 L7.5,17.6 L7.5,21 L2,16 L7.5,11 L7.5,14.4 L14.4,14.4 L14.4,7.5 L11,7.5 Z"); break;
                case "No":
                    shape = Geometry.Combine(new EllipseGeometry(new Point(16, 16), 12, 12), new EllipseGeometry(new Point(16, 16), 8.6, 8.6), GeometryCombineMode.Exclude, null);
                    shape = Geometry.Combine(shape, new RectangleGeometry(new Rect(6, 14.4, 20, 3.2)) { Transform = new RotateTransform(45, 16, 16) }, GeometryCombineMode.Union, null);
                    fill = new SolidColorBrush(Color.FromRgb(30, 30, 30)); break;
                case "Help":
                    shape = G("M4,2 L4,24.5 L9.4,19.6 L13.2,28.2 L17,26.6 L13.3,18.2 L20.6,18.2 Z"); hs = new Point(4, 2);
                    extra = dc =>
                    {
                        dc.DrawEllipse(Brushes.Black, new Pen(Brushes.White, 1.2), new Point(24, 25), 6.2, 6.2);
                        var ft = new FormattedText("?", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Bold"), 9, Brushes.White, 1.0);
                        dc.DrawText(ft, new Point(24 - ft.Width / 2, 25 - ft.Height / 2));
                    };
                    break;
                case "Wait":
                case "AppStarting":
                {
                    // roda colorida própria (8 segmentos) — "carregando"
                    bool small = role == "AppStarting";
                    Point c = small ? new Point(24, 24) : new Point(16, 16); double r = small ? 6.5 : 11.5, ri = r * 0.38;
                    string[] cols = { "#FF3B30", "#FF9500", "#FFCC00", "#34C759", "#00C7BE", "#0A84FF", "#5E5CE6", "#BF5AF2" };
                    Action<DrawingContext> wheel = dc =>
                    {
                        dc.DrawEllipse(Brushes.White, null, c, r + 1.3, r + 1.3);
                        for (int i = 0; i < 8; i++)
                        {
                            double a0 = Math.PI * 2 * i / 8, a1 = Math.PI * 2 * (i + 1) / 8;
                            var seg = new StreamGeometry();
                            using (var ctx = seg.Open())
                            {
                                ctx.BeginFigure(new Point(c.X + ri * Math.Cos(a0), c.Y + ri * Math.Sin(a0)), true, true);
                                ctx.LineTo(new Point(c.X + r * Math.Cos(a0), c.Y + r * Math.Sin(a0)), true, false);
                                ctx.ArcTo(new Point(c.X + r * Math.Cos(a1), c.Y + r * Math.Sin(a1)), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                                ctx.LineTo(new Point(c.X + ri * Math.Cos(a1), c.Y + ri * Math.Sin(a1)), true, false);
                                ctx.ArcTo(new Point(c.X + ri * Math.Cos(a0), c.Y + ri * Math.Sin(a0)), new Size(ri, ri), 0, false, SweepDirection.Counterclockwise, true, false);
                            }
                            dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString(cols[i])), null, seg);
                        }
                    };
                    if (small) { shape = G("M4,2 L4,24.5 L9.4,19.6 L13.2,28.2 L17,26.6 L13.3,18.2 L20.6,18.2 Z"); hs = new Point(4, 2); extra = wheel; }
                    else { shape = Geometry.Empty; extra = wheel; hs = new Point(16, 16); }
                    break;
                }
                default:
                    shape = G("M4,2 L4,24.5 L9.4,19.6 L13.2,28.2 L17,26.6 L13.3,18.2 L20.6,18.2 Z"); hs = new Point(4, 2); break;
            }

            var root = new ContainerVisual();
            var shadow = new DrawingVisual { Effect = new BlurEffect { Radius = 1.6 * k } };
            using (var dc = shadow.RenderOpen())
            {
                dc.PushTransform(new ScaleTransform(k, k));
                dc.PushTransform(new TranslateTransform(0.6, 1.2));
                if (!shape.IsEmpty()) dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)), null, shape);
                dc.Pop(); dc.Pop();
            }
            var main = new DrawingVisual();
            using (var dc = main.RenderOpen())
            {
                dc.PushTransform(new ScaleTransform(k, k));
                if (!shape.IsEmpty())
                {
                    dc.DrawGeometry(null, new Pen(edge, edgeW * 2) { LineJoin = PenLineJoin.Round }, shape);   // contorno por fora
                    dc.DrawGeometry(fill, null, shape);
                }
                if (extra != null) extra(dc);
                dc.Pop();
            }
            root.Children.Add(shadow);
            root.Children.Add(main);
            var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            rtb.Freeze();
            hotspot = new Point(hs.X * k, hs.Y * k);
            return rtb;
        }

        /// <summary>Prévia de todos os cursores numa imagem (para conferir o desenho).</summary>
        public static BitmapSource Preview(int size)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(230, 236, 245), Color.FromRgb(160, 175, 200), 0), null, new Rect(0, 0, Roles.Length * (size + 16), size + 16));
                for (int i = 0; i < Roles.Length; i++) { Point hs; dc.DrawImage(Draw(Roles[i], size, out hs), new Rect(8 + i * (size + 16), 8, size, size)); }
            }
            var rtb = new RenderTargetBitmap(Roles.Length * (size + 16), size + 16, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv); rtb.Freeze();
            return rtb;
        }
    }
}
