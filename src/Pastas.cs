using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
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
    /// <summary>Estilos de ícone do macOS Tahoe: padrão, escuro, transparente (vidro) e tingido com a cor de destaque.</summary>
    public static class IconLook
    {
        public static string Mode = "padrao";

        public static BitmapSource Apply(BitmapSource src)
        {
            if (src == null || Mode == "padrao") return src;
            try
            {
                var b = src.Format == PixelFormats.Pbgra32 ? src : new FormatConvertedBitmap(src, PixelFormats.Pbgra32, null, 0);
                int w = b.PixelWidth, h = b.PixelHeight, stride = w * 4;
                var px = new byte[stride * h];
                b.CopyPixels(px, stride, 0);
                var acc = Theme.Accent;
                bool light = Theme.Light;
                for (int i = 0; i < px.Length; i += 4)
                {
                    int a = px[i + 3];
                    if (a < 110) continue;   // sombra e bordas suaves ficam como estão
                    double k = 255.0 / a;
                    double bl = px[i] * k / 255, gr = px[i + 1] * k / 255, rd = px[i + 2] * k / 255;
                    double max = Math.Max(rd, Math.Max(gr, bl)), min = Math.Min(rd, Math.Min(gr, bl));
                    double lum = 0.299 * rd + 0.587 * gr + 0.114 * bl, sat = max <= 0 ? 0 : (max - min) / max;
                    double nr, ng, nb, na = a;
                    switch (Mode)
                    {
                        case "escuro":
                            if (sat < 0.2 && lum > 0.5) { double d = 0.11 + (1 - lum) * 0.55; nr = ng = nb = d; }   // placas claras ficam grafite
                            else if (sat < 0.2 && lum <= 0.5) { double d = Math.Min(1, 0.55 + (0.5 - lum) * 0.9); nr = ng = nb = d; }   // traços escuros ficam claros
                            else { nr = rd * 0.92; ng = gr * 0.92; nb = bl * 0.92; }
                            break;
                        case "tingido":
                            double t = Math.Pow(lum, 0.9);
                            double dark = light ? 0.32 : 0.16;
                            nr = Lerp(acc.R / 255.0 * dark, Math.Min(1, acc.R / 255.0 * 0.55 + 0.45), t);
                            ng = Lerp(acc.G / 255.0 * dark, Math.Min(1, acc.G / 255.0 * 0.55 + 0.45), t);
                            nb = Lerp(acc.B / 255.0 * dark, Math.Min(1, acc.B / 255.0 * 0.55 + 0.45), t);
                            break;
                        default:   // transparente: vidro fosco, só a forma em tons claros
                            double g2 = light ? 0.72 + lum * 0.28 : 0.5 + lum * 0.5;
                            nr = ng = nb = g2;
                            na = a * (light ? 0.62 : 0.55);
                            break;
                    }
                    double f = na / 255.0;
                    px[i] = (byte)Clamp(nb * 255 * f); px[i + 1] = (byte)Clamp(ng * 255 * f); px[i + 2] = (byte)Clamp(nr * 255 * f); px[i + 3] = (byte)Clamp(na);
                }
                var res = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, stride);
                res.Freeze();
                return res;
            }
            catch { return src; }
        }

        static double Lerp(double a, double b, double t) { return a + (b - a) * t; }
        static double Clamp(double v) { return v < 0 ? 0 : v > 255 ? 255 : v; }
    }

    /// <summary>Pastas do macOS (azul por padrão), com cor e símbolo à escolha, e o pacote de ícones para as pastas do Windows.</summary>
    public static class FolderArt
    {
        public static readonly string[] ColorNames = { "azul", "roxo", "rosa", "vermelho", "laranja", "amarelo", "verde", "cinza" };
        public static readonly string[] ColorLabels = { "Azul", "Roxo", "Rosa", "Vermelho", "Laranja", "Amarelo", "Verde", "Cinza" };
        static readonly string[] hex = { "#4AA3F7", "#B57BEE", "#F27BB4", "#F2645B", "#F5A23C", "#F2CA3A", "#5BC66A", "#9C9CA4" };

        public static Color Base(string name) { int i = Array.IndexOf(ColorNames, name ?? ""); return (Color)ColorConverter.ConvertFromString(hex[i < 0 ? 0 : i]); }

        static Color Mix(Color a, Color b, double t) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }

        /// <param name="glyph">down, doc, desk, pics, music, video, home, apps ou null</param>
        /// <param name="symbol">emoji ou letra gravada na frente (pastas do Dock)</param>
        public static BitmapSource Folder(int px, string glyph, string color = null, string symbol = null)
        {
            Color c = Base(color);
            Color back = c, front0 = Mix(c, Colors.White, 0.42), front1 = Mix(c, Colors.Black, 0.04), ink = Mix(c, Colors.Black, 0.42);
            return IconStyle.Compose(px, (dc, r) =>
            {
                Func<double, double, Point> P = (x, y) => new Point(r.X + r.Width * x, r.Y + r.Height * y);
                Func<double, double, double, double, Rect> R = (x0, y0, x1, y1) => new Rect(P(x0, y0), P(x1, y1));
                dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(60, 0, 0, 0), Color.FromArgb(0, 0, 0, 0)), null, P(0.5, 0.92), r.Width * 0.42, r.Width * 0.05);
                dc.DrawRoundedRectangle(new SolidColorBrush(back), null, R(0.07, 0.17, 0.43, 0.3), r.Width * 0.04, r.Width * 0.04);
                dc.DrawRoundedRectangle(new SolidColorBrush(back), null, R(0.07, 0.22, 0.93, 0.86), r.Width * 0.05, r.Width * 0.05);
                dc.DrawRoundedRectangle(new LinearGradientBrush(front0, front1, 90), null, R(0.05, 0.33, 0.95, 0.89), r.Width * 0.05, r.Width * 0.05);
                dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(110, 255, 255, 255)), r.Width * 0.012), P(0.08, 0.335), P(0.92, 0.335));
                var g = new SolidColorBrush(Color.FromArgb(210, ink.R, ink.G, ink.B));
                var pen = new Pen(g, r.Width * 0.045) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                var thin = new Pen(g, r.Width * 0.03) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                if (!string.IsNullOrEmpty(symbol))
                {
                    var ft = new FormattedText(symbol, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI Emoji, Segoe UI Symbol, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), r.Width * 0.27, g, 1.0);
                    dc.DrawText(ft, new Point(r.X + (r.Width - ft.Width) / 2, r.Y + r.Height * 0.61 - ft.Height / 2));
                    return;
                }
                switch (glyph)
                {
                    case "down":
                        dc.DrawLine(pen, P(0.5, 0.45), P(0.5, 0.73));
                        Poly(dc, pen, P(0.39, 0.63), P(0.5, 0.75), P(0.61, 0.63));
                        break;
                    case "doc":
                        dc.DrawRoundedRectangle(null, thin, R(0.4, 0.45, 0.6, 0.76), r.Width * 0.02, r.Width * 0.02);
                        dc.DrawLine(thin, P(0.45, 0.55), P(0.55, 0.55)); dc.DrawLine(thin, P(0.45, 0.62), P(0.55, 0.62)); dc.DrawLine(thin, P(0.45, 0.69), P(0.52, 0.69));
                        break;
                    case "desk":   // monitor
                        dc.DrawRoundedRectangle(null, thin, R(0.34, 0.46, 0.66, 0.68), r.Width * 0.02, r.Width * 0.02);
                        dc.DrawLine(thin, P(0.5, 0.68), P(0.5, 0.74)); dc.DrawLine(thin, P(0.42, 0.75), P(0.58, 0.75));
                        break;
                    case "pics":   // foto
                        dc.DrawRoundedRectangle(null, thin, R(0.35, 0.46, 0.65, 0.74), r.Width * 0.025, r.Width * 0.025);
                        Poly(dc, thin, P(0.37, 0.71), P(0.46, 0.6), P(0.53, 0.67), P(0.57, 0.63), P(0.64, 0.71));
                        dc.DrawEllipse(g, null, P(0.57, 0.53), r.Width * 0.022, r.Width * 0.022);
                        break;
                    case "music":  // nota
                        dc.DrawEllipse(g, null, P(0.44, 0.71), r.Width * 0.045, r.Width * 0.035);
                        dc.DrawEllipse(g, null, P(0.6, 0.67), r.Width * 0.045, r.Width * 0.035);
                        Poly(dc, thin, P(0.48, 0.71), P(0.48, 0.49), P(0.64, 0.45), P(0.64, 0.67));
                        break;
                    case "video":  // filme
                        dc.DrawRoundedRectangle(null, thin, R(0.36, 0.47, 0.64, 0.73), r.Width * 0.025, r.Width * 0.025);
                        var tri = new StreamGeometry();
                        using (var t = tri.Open()) { t.BeginFigure(P(0.46, 0.53), true, true); t.LineTo(P(0.56, 0.6), true, false); t.LineTo(P(0.46, 0.67), true, false); }
                        dc.DrawGeometry(g, null, tri);
                        break;
                    case "home":   // casa
                        Poly(dc, thin, P(0.36, 0.59), P(0.5, 0.47), P(0.64, 0.59));
                        Poly(dc, thin, P(0.4, 0.56), P(0.4, 0.74), P(0.6, 0.74), P(0.6, 0.56));
                        dc.DrawLine(thin, P(0.5, 0.74), P(0.5, 0.66));
                        break;
                    case "apps":   // "A" dos Aplicativos
                        Poly(dc, thin, P(0.4, 0.74), P(0.5, 0.47), P(0.6, 0.74));
                        dc.DrawLine(thin, P(0.36, 0.66), P(0.64, 0.66));
                        break;
                }
            }, false);
        }

        static void Poly(DrawingContext dc, Pen pen, params Point[] pts)
        {
            var geo = new StreamGeometry();
            using (var g = geo.Open()) { g.BeginFigure(pts[0], false, false); for (int i = 1; i < pts.Length; i++) g.LineTo(pts[i], true, false); }
            dc.DrawGeometry(null, pen, geo);
        }

        /// <summary>"Disco" do computador (Este Computador), no estilo do HD do macOS.</summary>
        public static BitmapSource Disk(int px)
        {
            return IconStyle.Compose(px, (dc, r) =>
            {
                Func<double, double, Point> P = (x, y) => new Point(r.X + r.Width * x, r.Y + r.Height * y);
                dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(60, 0, 0, 0), Color.FromArgb(0, 0, 0, 0)), null, P(0.5, 0.82), r.Width * 0.44, r.Width * 0.05);
                dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(236, 237, 241), Color.FromRgb(176, 179, 188), 90), new Pen(new SolidColorBrush(Color.FromRgb(140, 142, 150)), r.Width * 0.012),
                    new Rect(P(0.08, 0.3), P(0.92, 0.78)), r.Width * 0.07, r.Width * 0.07);
                dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(70, 72, 80), Color.FromRgb(40, 42, 48), 90), null, new Rect(P(0.14, 0.62), P(0.86, 0.71)), r.Width * 0.02, r.Width * 0.02);
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(90, 210, 110)), null, P(0.8, 0.43), r.Width * 0.025, r.Width * 0.025);
                for (int i = 0; i < 6; i++) dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), r.Width * 0.01), P(0.2 + i * 0.1, 0.645), P(0.2 + i * 0.1, 0.685));
            }, false);
        }

        // ───────── arquivo .ico (vários tamanhos em PNG, Windows Vista+) ─────────
        public static void SaveIco(string file, Func<int, BitmapSource> draw)
        {
            int[] sizes = { 256, 128, 64, 48, 32, 24, 16 };
            var pngs = sizes.Select(s =>
            {
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(draw(s)));
                var ms = new MemoryStream(); enc.Save(ms); return ms.ToArray();
            }).ToList();
            using (var fs = File.Create(file))
            using (var w = new BinaryWriter(fs))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
                    w.Write(pngs[i].Length); w.Write(offset);
                    offset += pngs[i].Length;
                }
                foreach (var p in pngs) w.Write(p);
            }
        }
    }

    /// <summary>
    /// Pacote de ícones estilo macOS no Windows: pastas do usuário (Documentos, Downloads, Imagens…), Lixeira, Este Computador
    /// e a pasta do usuário. Tudo só na conta do usuário, com cópia dos ícones originais para voltar ao normal.
    /// "Todas as pastas" muda o ícone padrão de pasta do Windows e pede permissão de administrador.
    /// </summary>
    public static class WindowsIcons
    {
        static string Dir { get { return Path.Combine(Settings.Dir, "icones_windows"); } }
        static string BackupFile { get { return Path.Combine(Settings.Dir, "icones_windows_originais.txt"); } }
        const string Clsid = @"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\";
        const string Bin = "{645FF040-5081-101B-9F08-00AA002F954E}", PC = "{20D04FE0-3AEA-1069-A2D8-08002B30309D}", User = "{59031a47-3f72-44a7-89c5-5595fe6b30ee}";

        static readonly KeyValuePair<string, string>[] known =
        {
            new KeyValuePair<string, string>("B4BFCC3A-DB2C-424C-B029-7FE99A87C641", "desk"),   // Área de Trabalho
            new KeyValuePair<string, string>("FDD39AD0-238F-46AF-ADB4-6C85480369C7", "doc"),    // Documentos
            new KeyValuePair<string, string>("374DE290-123F-4565-9164-39C4925E467B", "down"),   // Downloads
            new KeyValuePair<string, string>("33E28130-4E1E-4676-835A-98395C3BC3BB", "pics"),   // Imagens
            new KeyValuePair<string, string>("4BD8D571-6D19-48D3-BE97-422220080E43", "music"),  // Músicas
            new KeyValuePair<string, string>("18989B1D-99B5-455B-841C-AB7C74E4DDFC", "video"),  // Vídeos
        };

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool WritePrivateProfileString(string sec, string key, string val, string file);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetPrivateProfileString(string sec, string key, string def, StringBuilder ret, int size, string file);
        [DllImport("shell32.dll")] static extern void SHChangeNotify(int ev, uint flags, IntPtr a, IntPtr b);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern void SHChangeNotify(int ev, uint flags, string a, IntPtr b);

        static string Ini(string file, string key)
        {
            var sb = new StringBuilder(1024);
            GetPrivateProfileString(".ShellClassInfo", key, "\u0001", sb, 1024, file);
            return sb.ToString() == "\u0001" ? null : sb.ToString();
        }

        static string Ico(string name, Func<int, BitmapSource> draw)
        {
            Directory.CreateDirectory(Dir);
            string f = Path.Combine(Dir, name + ".ico");
            FolderArt.SaveIco(f, draw);
            return f;
        }

        public static void Apply(bool on)
        {
            if (on) Install(); else Uninstall();
            Refresh();
        }

        static void Install()
        {
            var backup = new List<string>();
            if (File.Exists(BackupFile)) backup.AddRange(File.ReadAllLines(BackupFile, Encoding.UTF8));
            Func<string, bool> has = k => backup.Any(l => l.StartsWith(k + "\t"));
            foreach (var kv in known)
            {
                string folder = Native.KnownFolder(kv.Key);
                if (folder == null || !Directory.Exists(folder)) continue;
                string ini = Path.Combine(folder, "desktop.ini");
                string ico = Ico("pasta_" + kv.Value, s => FolderArt.Folder(s, kv.Value));
                if (!has("ini:" + folder)) backup.Add("ini:" + folder + "\t" + (Ini(ini, "IconResource") ?? "\u0002"));
                try
                {
                    var attr = File.Exists(ini) ? File.GetAttributes(ini) : FileAttributes.Normal;
                    if (File.Exists(ini)) File.SetAttributes(ini, FileAttributes.Normal);
                    WritePrivateProfileString(".ShellClassInfo", "IconResource", ico + ",0", ini);
                    File.SetAttributes(ini, attr == FileAttributes.Normal ? FileAttributes.Hidden | FileAttributes.System : attr);
                    var da = File.GetAttributes(folder);
                    if ((da & (FileAttributes.ReadOnly | FileAttributes.System)) == 0) File.SetAttributes(folder, da | FileAttributes.ReadOnly);   // o Windows só lê o desktop.ini assim
                    SHChangeNotify(0x1000 /*UPDATEDIR*/, 0x0005 /*PATHW*/, folder, IntPtr.Zero);
                }
                catch (Exception ex) { Program.Log("Ícone de pasta " + folder + ": " + ex.Message); }
            }
            string empty = Ico("lixeira_vazia", s => DrawnIcons.Trash(s, false)), full = Ico("lixeira_cheia", s => DrawnIcons.Trash(s, true));
            SetReg(backup, Bin, "", empty + ",0"); SetReg(backup, Bin, "empty", empty + ",0"); SetReg(backup, Bin, "full", full + ",0");
            SetReg(backup, PC, "", Ico("computador", FolderArt.Disk) + ",0");
            SetReg(backup, User, "", Ico("pasta_home", s => FolderArt.Folder(s, "home")) + ",0");
            File.WriteAllLines(BackupFile, backup.ToArray(), Encoding.UTF8);
        }

        static void SetReg(List<string> backup, string clsid, string name, string value)
        {
            string key = Clsid + clsid + @"\DefaultIcon";
            string tag = "reg:" + clsid + "|" + name;
            using (var k = Registry.CurrentUser.CreateSubKey(key))
            {
                if (!backup.Any(l => l.StartsWith(tag + "\t"))) { var v = k.GetValue(name) as string; backup.Add(tag + "\t" + (v ?? "\u0002")); }
                k.SetValue(name, value, RegistryValueKind.ExpandString);
            }
        }

        static void Uninstall()
        {
            if (!File.Exists(BackupFile)) return;
            foreach (var line in File.ReadAllLines(BackupFile, Encoding.UTF8))
            {
                int tab = line.IndexOf('\t'); if (tab < 0) continue;
                string tag = line.Substring(0, tab), val = line.Substring(tab + 1);
                try
                {
                    if (tag.StartsWith("ini:"))
                    {
                        string folder = tag.Substring(4), ini = Path.Combine(folder, "desktop.ini");
                        if (!File.Exists(ini)) continue;
                        var attr = File.GetAttributes(ini);
                        File.SetAttributes(ini, FileAttributes.Normal);
                        WritePrivateProfileString(".ShellClassInfo", "IconResource", val == "\u0002" ? null : val, ini);
                        File.SetAttributes(ini, attr);
                        SHChangeNotify(0x1000, 0x0005, folder, IntPtr.Zero);
                    }
                    else if (tag.StartsWith("reg:"))
                    {
                        var p = tag.Substring(4).Split('|');
                        using (var k = Registry.CurrentUser.CreateSubKey(Clsid + p[0] + @"\DefaultIcon"))
                        {
                            if (val == "\u0002") k.DeleteValue(p[1], false); else k.SetValue(p[1], val, RegistryValueKind.ExpandString);
                            if (k.ValueCount == 0 && k.SubKeyCount == 0) { k.Close(); Registry.CurrentUser.DeleteSubKeyTree(Clsid + p[0], false); }
                        }
                    }
                }
                catch (Exception ex) { Program.Log("Restaurar ícone: " + ex.Message); }
            }
            File.Delete(BackupFile);
        }

        /// <summary>Faz o Explorador redesenhar os ícones na hora.</summary>
        public static void Refresh()
        {
            SHChangeNotify(0x08000000 /*ASSOCCHANGED*/, 0, IntPtr.Zero, IntPtr.Zero);
            try { Process.Start(new ProcessStartInfo("ie4uinit.exe", "-show") { CreateNoWindow = true, UseShellExecute = false }); } catch { }
        }

        // ───────── todas as pastas (precisa de administrador) ─────────
        const string ShellIcons = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons";
        public static bool AllFoldersOn()
        {
            try { using (var k = Registry.LocalMachine.OpenSubKey(ShellIcons)) return k != null && (k.GetValue("3") as string ?? "").IndexOf("XerifeDock", StringComparison.OrdinalIgnoreCase) >= 0; }
            catch { return false; }
        }

        /// <summary>Pede administrador e roda "XerifeDock.exe --icones-sistema on|off".</summary>
        public static void AllFolders(bool on)
        {
            string ico = Ico("pasta", s => FolderArt.Folder(s, null));
            // o ícone geral fica numa pasta que todos os usuários leem
            string common = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "XerifeDock");
            try
            {
                var p = Process.Start(new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "--icones-sistema " + (on ? "on" : "off") + " \"" + ico + "\" \"" + common + "\"") { UseShellExecute = true, Verb = "runas" });
                p.WaitForExit(30000);
            }
            catch (System.ComponentModel.Win32Exception) { return; }   // cancelou o pedido de permissão
            Refresh();
        }

        /// <summary>Roda como administrador (processo separado, sem janela).</summary>
        public static void AdminApply(bool on, string ico, string common)
        {
            using (var k = Registry.LocalMachine.CreateSubKey(ShellIcons))
            {
                if (on)
                {
                    Directory.CreateDirectory(common);
                    string dst = Path.Combine(common, "pasta_XerifeDock.ico");
                    File.Copy(ico, dst, true);
                    k.SetValue("3", dst + ",0"); k.SetValue("4", dst + ",0");
                }
                else
                {
                    k.DeleteValue("3", false); k.DeleteValue("4", false);
                    try { File.Delete(Path.Combine(common, "pasta_XerifeDock.ico")); } catch { }
                }
            }
        }
    }
}
