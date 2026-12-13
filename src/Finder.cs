using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XerifeDock
{
    /// <summary>
    /// Finder leve: barra lateral de Favoritos, Locais e Etiquetas coloridas; visualização em Ícones, Lista,
    /// Colunas e Galeria; voltar/avançar, busca na pasta, Espaço para Visualização Rápida. Os arquivos são os
    /// do Windows (abrir, mover para a Lixeira etc. usam o próprio Windows).
    /// </summary>
    public class Finder : Window
    {
        // ── etiquetas (ficam em "etiquetas.txt": cor|caminho) ──
        public static readonly string[] TagIds = { "vermelho", "laranja", "amarelo", "verde", "azul", "roxo", "cinza" };
        public static readonly string[] TagNames = { "Vermelho", "Laranja", "Amarelo", "Verde", "Azul", "Roxo", "Cinza" };
        static readonly Color[] TagColors = { Color.FromRgb(255, 69, 58), Color.FromRgb(255, 159, 10), Color.FromRgb(255, 214, 10), Color.FromRgb(48, 209, 88), Color.FromRgb(10, 132, 255), Color.FromRgb(191, 90, 242), Color.FromRgb(152, 152, 157) };
        static Dictionary<string, HashSet<string>> tags;
        static string TagFile { get { return Path.Combine(Settings.Dir, "etiquetas.txt"); } }

        static Dictionary<string, HashSet<string>> Tags
        {
            get
            {
                if (tags != null) return tags;
                tags = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    if (File.Exists(TagFile))
                        foreach (var line in File.ReadAllLines(TagFile, Encoding.UTF8))
                        {
                            int i = line.IndexOf('|'); if (i <= 0) continue;
                            string path = line.Substring(i + 1), tag = line.Substring(0, i);
                            HashSet<string> set; if (!tags.TryGetValue(path, out set)) tags[path] = set = new HashSet<string>();
                            set.Add(tag);
                        }
                }
                catch { }
                return tags;
            }
        }

        static void SaveTags()
        {
            try { Directory.CreateDirectory(Settings.Dir); File.WriteAllLines(TagFile, Tags.SelectMany(kv => kv.Value.Select(t => t + "|" + kv.Key)), new UTF8Encoding(false)); }
            catch (Exception ex) { Program.Log("Etiquetas: " + ex.Message); }
        }

        static void ToggleTag(string path, string tag)
        {
            HashSet<string> set; if (!Tags.TryGetValue(path, out set)) Tags[path] = set = new HashSet<string>();
            if (!set.Remove(tag)) set.Add(tag);
            if (set.Count == 0) Tags.Remove(path);
            SaveTags();
        }

        // ── ícones do Windows ──
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SHFILEINFO { public IntPtr hIcon; public int iIcon; public uint attr; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string path, uint attr, ref SHFILEINFO fi, uint size, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        static readonly Dictionary<string, ImageSource> iconCache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, string> typeCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        static ImageSource IconOf(string path, bool dir)
        {
            string ext = dir ? "<pasta>" : Path.GetExtension(path);
            bool unique = !dir && (ext == ".exe" || ext == ".lnk" || ext == ".ico" || ext == ".url");
            if (dir && path.Length <= 3) unique = true;   // unidades
            string key = unique ? path : ext;
            ImageSource img;
            if (iconCache.TryGetValue(key, out img)) return img;
            var fi = new SHFILEINFO();
            uint flags = 0x100 | 0x0;   // SHGFI_ICON | LARGEICON
            uint attr = 0;
            string q = path;
            if (!unique) { flags |= 0x10; attr = dir ? 0x10u : 0x80u; q = dir ? "pasta" : "a" + ext; }   // USEFILEATTRIBUTES: rápido, não toca no disco
            try
            {
                if (SHGetFileInfo(q, attr, ref fi, (uint)Marshal.SizeOf(fi), flags) != IntPtr.Zero && fi.hIcon != IntPtr.Zero)
                {
                    img = Imaging.CreateBitmapSourceFromHIcon(fi.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    img.Freeze();
                    DestroyIcon(fi.hIcon);
                }
            }
            catch { }
            iconCache[key] = img;
            return img;
        }

        static string TypeOf(string path, bool dir)
        {
            if (dir) return "Pasta";
            string ext = Path.GetExtension(path);
            string t;
            if (typeCache.TryGetValue(ext, out t)) return t;
            var fi = new SHFILEINFO();
            try { SHGetFileInfo("a" + ext, 0x80, ref fi, (uint)Marshal.SizeOf(fi), 0x400 | 0x10); t = fi.type; } catch { }
            if (string.IsNullOrEmpty(t)) t = ext.TrimStart('.').ToUpperInvariant() + " (arquivo)";
            typeCache[ext] = t;
            return t;
        }

        static readonly string[] imgExt = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".ico" };
        static bool IsImage(string p) { return imgExt.Contains(Path.GetExtension(p).ToLowerInvariant()); }

        static ImageSource Thumb(string path, int px)
        {
            try
            {
                var b = new BitmapImage();
                b.BeginInit(); b.UriSource = new Uri(path); b.DecodePixelWidth = px; b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.EndInit();
                b.Freeze();
                return b;
            }
            catch { return null; }
        }

        static string Size(long b)
        {
            if (b < 1024) return b + " bytes";
            if (b < 1024 * 1024) return (b / 1024.0).ToString("0") + " KB";
            if (b < 1024L * 1024 * 1024) return (b / 1024.0 / 1024).ToString("0.0") + " MB";
            return (b / 1024.0 / 1024 / 1024).ToString("0.00") + " GB";
        }

        // ── janela ──
        class Entry { public string Path, Name; public bool Dir; public DateTime Modified; public long Bytes; }

        readonly bool light = Theme.Light;
        readonly Brush fg, sub, line, sel, selText;
        List<string> back = new List<string>(), fwd = new List<string>();
        string folder;          // pasta atual (null quando mostra uma etiqueta)
        string tagView;         // etiqueta mostrada
        string view = "icones"; // icones | lista | colunas | galeria
        string filter = "";
        string selected;
        List<string> columns = new List<string>();   // visualização em colunas: as pastas abertas da esquerda para a direita
        string renaming;        // item sendo renomeado no lugar
        bool scanning;          // procurando arquivos para Recentes / Pastas Inteligentes

        // ── abas (como no Finder: Ctrl+T abre, Ctrl+W fecha, clique do meio numa pasta abre em aba) ──
        class Tab { public string Folder, TagView, Selected, View = "icones"; public List<string> Back = new List<string>(), Fwd = new List<string>(), Columns = new List<string>(); }
        readonly List<Tab> tabs = new List<Tab>();
        int curTab;
        readonly Grid tabStrip = new Grid { Height = 30, Visibility = Visibility.Collapsed };

        // ── cópia com barra de progresso ──
        readonly Grid progressRow = new Grid { Margin = new Thickness(14, 6, 14, 0), Visibility = Visibility.Collapsed };
        readonly TextBlock progressText = new TextBlock { FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4), TextTrimming = TextTrimming.CharacterEllipsis };
        readonly ProgressBar progressBar = new ProgressBar { Height = 5, Minimum = 0, Maximum = 1000, BorderThickness = new Thickness(0) };
        volatile bool cancelCopy;
        bool copying;
        readonly StackPanel sidebar = new StackPanel { Margin = new Thickness(10, 4, 10, 10) };
        readonly ContentControl content = new ContentControl();
        readonly TextBlock title = new TextBlock { FontWeight = FontWeights.Bold, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock status = new TextBlock { FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 5, 0, 6) };
        readonly StackPanel viewPills = new StackPanel { Orientation = Orientation.Horizontal };
        TextBlock backBtn, fwdBtn;
        List<Entry> entries = new List<Entry>();

        public static void Open(string path)
        {
            var f = new Finder();
            f.tabs.Add(new Tab()); f.curTab = 0; f.LoadTab(f.tabs[0]);
            f.Go(string.IsNullOrEmpty(path) || !Directory.Exists(path) ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : path, true);
            f.Show(); f.Activate();
        }

        /// <summary>Só para testes: Finder com duas abas, na Recentes, e um item sendo renomeado na outra.</summary>
        public static Finder TestOpen()
        {
            var f = new Finder();
            f.tabs.Add(new Tab()); f.curTab = 0; f.LoadTab(f.tabs[0]);
            f.Go(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), true);
            f.Show(); f.Activate();
            f.NewTab(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
            f.ShowTag("@recentes");
            return f;
        }

        Finder()
        {
            Title = "Finder";
            Width = 960; Height = 600; MinWidth = 640; MinHeight = 380;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = Theme.UiFont; FontSize = 12.5;
            fg = new SolidColorBrush(light ? Color.FromArgb(235, 0, 0, 0) : Color.FromArgb(245, 255, 255, 255));
            sub = new SolidColorBrush(light ? Color.FromArgb(140, 0, 0, 0) : Color.FromArgb(150, 255, 255, 255));
            line = new SolidColorBrush(light ? Color.FromArgb(22, 0, 0, 0) : Color.FromArgb(24, 255, 255, 255));
            sel = Theme.AccentBrush; selText = Brushes.White;
            Foreground = fg;
            Background = Native.IsWin11 ? Brushes.Transparent : new SolidColorBrush(light ? Color.FromRgb(243, 243, 246) : Color.FromRgb(32, 32, 36));
            System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome { CaptionHeight = 52, GlassFrameThickness = Native.IsWin11 ? new Thickness(-1) : new Thickness(0), ResizeBorderThickness = new Thickness(6), UseAeroCaptionButtons = true });
            SourceInitialized += delegate
            {
                var h = new WindowInteropHelper(this).Handle;
                var src = HwndSource.FromHwnd(h);
                if (src != null && Native.IsWin11) src.CompositionTarget.BackgroundColor = Colors.Transparent;
                int dark = light ? 0 : 1; Native.DwmSetWindowAttribute(h, 20, ref dark, 4);
                int mica = 2; Native.DwmSetWindowAttribute(h, 38, ref mica, 4);
            };
            var logo = Installer.Logo(); if (logo != null) Icon = logo;

            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
            root.ColumnDefinitions.Add(new ColumnDefinition());

            // barra lateral (com o vidro da janela por trás)
            var side = new DockPanel();
            side.Children.Add(new Border { Height = 52 });
            System.Windows.Controls.DockPanel.SetDock(side.Children[0], System.Windows.Controls.Dock.Top);
            side.Children.Add(new ScrollViewer { Content = sidebar, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            root.Children.Add(side);

            // área principal (um pouco mais opaca, como no Finder)
            var main = new DockPanel { Background = new SolidColorBrush(light ? Color.FromArgb(200, 255, 255, 255) : Color.FromArgb(120, 28, 28, 30)) };
            Grid.SetColumn(main, 1);
            var bar = new Grid { Height = 52, Margin = new Thickness(10, 0, 140, 0) };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var nav = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            backBtn = NavButton("‹", () => GoBack()); fwdBtn = NavButton("›", () => GoForward());
            nav.Children.Add(backBtn); nav.Children.Add(fwdBtn);
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(nav, true);
            bar.Children.Add(nav);
            title.Margin = new Thickness(10, 0, 10, 0);
            Grid.SetColumn(title, 1); bar.Children.Add(title);
            var pills = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(2), Child = viewPills, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0),
                Background = new SolidColorBrush(light ? Color.FromArgb(22, 0, 0, 0) : Color.FromArgb(36, 255, 255, 255)) };
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(pills, true);
            Grid.SetColumn(pills, 2); bar.Children.Add(pills);
            var search = new TextBox { Width = 170, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(24, 4, 6, 4), Foreground = fg, CaretBrush = fg, BorderThickness = new Thickness(0),
                Background = new SolidColorBrush(light ? Color.FromArgb(22, 0, 0, 0) : Color.FromArgb(36, 255, 255, 255)) };
            var searchBox = new Grid();
            searchBox.Children.Add(new Border { CornerRadius = new CornerRadius(7), ClipToBounds = true, Child = search });
            var ph = new TextBlock { Text = "Buscar", Foreground = sub, Margin = new Thickness(26, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            searchBox.Children.Add(ph);
            searchBox.Children.Add(new TextBlock { Text = "", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 11.5, Foreground = sub, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false });
            search.Tag = "busca";
            search.TextChanged += delegate { ph.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; filter = search.Text.Trim(); Render(); };
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(searchBox, true);
            Grid.SetColumn(searchBox, 3); bar.Children.Add(searchBox);
            main.Children.Add(bar);
            System.Windows.Controls.DockPanel.SetDock(bar, System.Windows.Controls.Dock.Top);
            var line1 = new Border { Height = 1, Background = line };
            main.Children.Add(line1);
            System.Windows.Controls.DockPanel.SetDock(line1, System.Windows.Controls.Dock.Top);
            status.Foreground = sub;
            // barra de baixo: progresso da cópia + contagem de itens
            progressText.Foreground = fg;
            progressRow.ColumnDefinitions.Add(new ColumnDefinition());
            progressRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var pstack = new StackPanel(); pstack.Children.Add(progressText);
            progressBar.Foreground = Theme.AccentBrush; progressBar.Background = new SolidColorBrush(light ? Color.FromArgb(30, 0, 0, 0) : Color.FromArgb(40, 255, 255, 255));
            pstack.Children.Add(new Border { CornerRadius = new CornerRadius(3), ClipToBounds = true, Child = progressBar });
            progressRow.Children.Add(pstack);
            var stopCopy = new TextBlock { Text = "\uE711", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 11, Foreground = sub, Cursor = Cursors.Hand, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Bottom, ToolTip = "Parar" };
            stopCopy.MouseLeftButtonUp += delegate { cancelCopy = true; };
            Grid.SetColumn(stopCopy, 1); progressRow.Children.Add(stopCopy);
            var bottom = new StackPanel(); bottom.Children.Add(progressRow); bottom.Children.Add(status);
            main.Children.Add(bottom);
            System.Windows.Controls.DockPanel.SetDock(bottom, System.Windows.Controls.Dock.Bottom);
            main.Children.Add(tabStrip);
            System.Windows.Controls.DockPanel.SetDock(tabStrip, System.Windows.Controls.Dock.Top);
            // soltar arquivos aqui: mesma unidade move, outra unidade copia (Ctrl força copiar, Shift força mover)
            content.AllowDrop = true;
            content.Drop += (s, a) =>
            {
                if (folder == null || tagView != null || !a.Data.GetDataPresent(DataFormats.FileDrop)) return;
                var files = a.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length == 0) return;
                if (files.All(x => string.Equals(Path.GetDirectoryName(x.TrimEnd('\\')), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) return;
                bool same = string.Equals(Path.GetPathRoot(files[0]), Path.GetPathRoot(folder), StringComparison.OrdinalIgnoreCase);
                bool move = (a.KeyStates & DragDropKeyStates.ShiftKey) != 0 || (same && (a.KeyStates & DragDropKeyStates.ControlKey) == 0);
                Transfer(files, folder, move);
                a.Handled = true;
            };
            content.MouseRightButtonUp += (s, a) => { if (a.Handled) return; BackgroundMenu().IsOpen = true; };
            main.Children.Add(content);
            root.Children.Add(main);
            Content = root;

            foreach (var v in new[] { "icones||Ícones", "lista||Lista", "colunas||Colunas", "galeria||Galeria" })
            {
                var p = v.Split('|');
                string id = p[0];
                var b = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 4, 10, 4), Cursor = Cursors.Hand, Tag = id, ToolTip = p[2],
                    Child = new TextBlock { Text = p[1], FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 13 } };
                b.MouseLeftButtonUp += delegate { view = id; if (view == "colunas") ResetColumns(); Render(); };
                viewPills.Children.Add(b);
            }

            BuildSidebar();
            KeyDown += OnKey;
        }

        TextBlock NavButton(string glyph, Action a)
        {
            var t = new TextBlock { Text = glyph, FontSize = 22, Padding = new Thickness(9, 0, 9, 3), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
            t.MouseLeftButtonUp += delegate { a(); };
            return t;
        }

        void BuildSidebar()
        {
            sidebar.Children.Clear();
            Action<string> head = s => sidebar.Children.Add(new TextBlock { Text = s, Foreground = sub, FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 12, 0, 4) });
            // tamanho dos ícones da barra lateral (Ajustes › Aparência): pequeno, médio ou grande
            int size = Theme.St != null ? Theme.St.SidebarIcons : 1;
            double gsz = size == 0 ? 12 : size == 2 ? 17.5 : 14, tsz = size == 0 ? 12 : size == 2 ? 14 : 12.5, pad = size == 0 ? 3 : size == 2 ? 7.5 : 5;
            Func<string, string, bool, Action, FrameworkElement> row = (glyph, name, on, click) =>
            {
                var g = new StackPanel { Orientation = Orientation.Horizontal };
                g.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = gsz, Foreground = on ? Brushes.White : Theme.AccentBrush, Width = gsz + 9, VerticalAlignment = VerticalAlignment.Center });
                g.Children.Add(new TextBlock { Text = name, FontSize = tsz, Foreground = on ? Brushes.White : fg, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                var b = new Border { Child = g, Padding = new Thickness(8, pad, 8, pad), CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand, Background = on ? sel : Brushes.Transparent };
                b.MouseLeftButtonUp += delegate { click(); };
                return b;
            };
            Func<string, string, string, FrameworkElement> place = (glyph, name, path) =>
            {
                bool on = tagView == null && string.Equals(folder, path, StringComparison.OrdinalIgnoreCase);
                var b = row(glyph, name, on, () => Go(path, true));
                b.MouseDown += (s, a) => { if (a.ChangedButton == MouseButton.Middle) NewTab(path); };
                return b;
            };
            head("Favoritos");
            sidebar.Children.Add(row("\uE81C", "Recentes", tagView == "@recentes", () => ShowTag("@recentes")));
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            sidebar.Children.Add(place("", Path.GetFileName(home), home));
            sidebar.Children.Add(place("", "Área de Trabalho", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)));
            sidebar.Children.Add(place("", "Documentos", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)));
            sidebar.Children.Add(place("", "Downloads", Path.Combine(home, "Downloads")));
            sidebar.Children.Add(place("", "Imagens", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)));
            sidebar.Children.Add(place("", "Músicas", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)));
            sidebar.Children.Add(place("", "Vídeos", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)));
            head("Locais");
            foreach (var d in DriveInfo.GetDrives().Where(d => { try { return d.IsReady; } catch { return false; } }))
            {
                string label = ""; try { label = d.VolumeLabel; } catch { }
                sidebar.Children.Add(place(d.DriveType == DriveType.Removable ? "" : d.DriveType == DriveType.Network ? "" : "", (string.IsNullOrEmpty(label) ? "Disco Local" : label) + " (" + d.Name.TrimEnd('\\') + ")", d.Name));
            }
            head("Pastas Inteligentes");
            foreach (var kv in SmartNames.Where(k => k.Key != "@recentes"))
            {
                string id = kv.Key;
                sidebar.Children.Add(row(SmartGlyph(id), kv.Value, tagView == id, () => ShowTag(id)));
            }
            head("Etiquetas");
            for (int i = 0; i < TagIds.Length; i++)
            {
                string id = TagIds[i];
                bool on = tagView == id;
                var g = new StackPanel { Orientation = Orientation.Horizontal };
                g.Children.Add(new Border { Width = 11, Height = 11, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(TagColors[i]), Margin = new Thickness(3, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
                g.Children.Add(new TextBlock { Text = TagNames[i], FontSize = tsz, Foreground = on ? Brushes.White : fg });
                var b = new Border { Child = g, Padding = new Thickness(8, pad, 8, pad), CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand, Background = on ? sel : Brushes.Transparent };
                b.MouseLeftButtonUp += delegate { ShowTag(id); };
                sidebar.Children.Add(b);
            }
        }

        // ── navegação ──
        void Go(string path, bool record)
        {
            if (!Directory.Exists(path)) return;
            string current = tagView != null ? "tag:" + tagView : folder;
            if (record && current != null && !string.Equals(current, path, StringComparison.OrdinalIgnoreCase)) { back.Add(current); fwd.Clear(); }
            folder = path; tagView = null; selected = null;
            ResetColumns();
            Load();
        }

        void ShowTag(string id)
        {
            string current = tagView != null ? "tag:" + tagView : folder;
            if (current != null && current != "tag:" + id) { back.Add(current); fwd.Clear(); }
            tagView = id; selected = null;
            Load();
        }

        void OpenKey(string key)
        {
            if (key.StartsWith("tag:")) { tagView = key.Substring(4); selected = null; Load(); }
            else { folder = key; tagView = null; selected = null; ResetColumns(); Load(); }
        }

        void GoBack() { if (back.Count == 0) return; fwd.Add(tagView != null ? "tag:" + tagView : folder); string k = back[back.Count - 1]; back.RemoveAt(back.Count - 1); OpenKey(k); }
        void GoForward() { if (fwd.Count == 0) return; back.Add(tagView != null ? "tag:" + tagView : folder); string k = fwd[fwd.Count - 1]; fwd.RemoveAt(fwd.Count - 1); OpenKey(k); }

        void ResetColumns() { columns.Clear(); if (folder != null) columns.Add(folder); }

        static List<Entry> List(string dir)
        {
            var l = new List<Entry>();
            try
            {
                var di = new DirectoryInfo(dir);
                foreach (var d in di.EnumerateDirectories())
                    if ((d.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && !d.Name.StartsWith(".")) l.Add(new Entry { Path = d.FullName, Name = d.Name, Dir = true, Modified = d.LastWriteTime });
                foreach (var f in di.EnumerateFiles())
                    if ((f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && !f.Name.StartsWith(".") && !f.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) l.Add(new Entry { Path = f.FullName, Name = f.Name, Modified = f.LastWriteTime, Bytes = f.Length });
            }
            catch { }
            return l.OrderByDescending(e => e.Dir).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        void Load()
        {
            renaming = null;
            if (tagView != null && tagView.StartsWith("@"))
            {
                string id = tagView;
                entries = new List<Entry>(); scanning = true;
                title.Text = SmartNames.ContainsKey(id) ? SmartNames[id] : "Busca";
                Task.Factory.StartNew(() => Smart(id)).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (tagView != id) return;
                    scanning = false; entries = t.Exception == null ? t.Result : new List<Entry>(); Render();
                })));
            }
            else if (tagView != null)
            {
                entries = Tags.Where(kv => kv.Value.Contains(tagView) && (File.Exists(kv.Key) || Directory.Exists(kv.Key)))
                    .Select(kv => { bool d = Directory.Exists(kv.Key); return new Entry { Path = kv.Key, Name = Path.GetFileName(kv.Key.TrimEnd('\\')), Dir = d, Modified = d ? Directory.GetLastWriteTime(kv.Key) : File.GetLastWriteTime(kv.Key), Bytes = d ? 0 : new FileInfo(kv.Key).Length }; })
                    .OrderBy(e => e.Name).ToList();
                title.Text = TagNames[Array.IndexOf(TagIds, tagView)];
            }
            else
            {
                entries = List(folder);
                title.Text = folder.Length <= 3 ? folder : Path.GetFileName(folder.TrimEnd('\\'));
            }
            Title = title.Text + " · Finder";
            BuildSidebar();
            BuildTabs();
            Render();
        }

        IEnumerable<Entry> Visible(List<Entry> l)
        {
            return filter.Length == 0 ? l : l.Where(e => e.Name.IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) >= 0);
        }

        // ── desenho ──
        void Render()
        {
            backBtn.Foreground = back.Count > 0 ? fg : sub; backBtn.Opacity = back.Count > 0 ? 1 : 0.5;
            fwdBtn.Foreground = fwd.Count > 0 ? fg : sub; fwdBtn.Opacity = fwd.Count > 0 ? 1 : 0.5;
            foreach (Border b in viewPills.Children)
            {
                bool on = (string)b.Tag == view;
                b.Background = on ? new SolidColorBrush(light ? Colors.White : Color.FromArgb(70, 255, 255, 255)) : Brushes.Transparent;
            }
            var vis = Visible(entries).ToList();
            status.Text = scanning ? "Procurando arquivos…" : vis.Count + (vis.Count == 1 ? " item" : " itens") + (folder != null && tagView == null ? FreeSpace(folder) : "");
            if (view == "lista") content.Content = ListView(vis);
            else if (view == "colunas" && tagView == null) content.Content = ColumnsView();
            else if (view == "galeria") content.Content = GalleryView(vis);
            else content.Content = IconsView(vis);
        }

        static string FreeSpace(string dir)
        {
            try { var d = new DriveInfo(Path.GetPathRoot(dir)); return ", " + Size(d.AvailableFreeSpace) + " disponíveis"; } catch { return ""; }
        }

        FrameworkElement Dots(string path)
        {
            HashSet<string> set;
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (Tags.TryGetValue(path, out set))
                foreach (var t in set) { int i = Array.IndexOf(TagIds, t); if (i >= 0) sp.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(TagColors[i]), Margin = new Thickness(0, 0, 3, 0) }); }
            return sp;
        }

        void Wire(FrameworkElement el, Entry e)
        {
            el.MouseLeftButtonDown += (s, a) =>
            {
                if (a.ClickCount == 2) { a.Handled = true; Activate(e); return; }
                selected = e.Path;
                if (view == "colunas") { int idx = columns.FindIndex(c => string.Equals(c, Path.GetDirectoryName(e.Path), StringComparison.OrdinalIgnoreCase)); if (idx >= 0) { columns.RemoveRange(idx + 1, columns.Count - idx - 1); if (e.Dir) columns.Add(e.Path); } }
                Render();
            };
            el.MouseRightButtonUp += (s, a) => { selected = e.Path; Render(); ItemMenu(e).IsOpen = true; a.Handled = true; };
            el.MouseDown += (s, a) => { if (a.ChangedButton == MouseButton.Middle && e.Dir) { NewTab(e.Path); a.Handled = true; } };
            // arrastar para fora (para outro app, a mesa, uma pasta do Explorador)
            Point start = new Point();
            el.PreviewMouseLeftButtonDown += (s, a) => start = a.GetPosition(this);
            el.MouseMove += (s, a) =>
            {
                if (a.LeftButton != MouseButtonState.Pressed) return;
                var p = a.GetPosition(this);
                if (Math.Abs(p.X - start.X) < 6 && Math.Abs(p.Y - start.Y) < 6) return;
                try { DragDrop.DoDragDrop(el, new DataObject(DataFormats.FileDrop, new[] { e.Path }), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); } catch { }
            };
        }

        void Activate(Entry e)
        {
            if (e.Dir) { Go(e.Path, true); return; }
            try { Process.Start(new ProcessStartInfo(e.Path) { UseShellExecute = true }); } catch (Exception ex) { MessageBox.Show(ex.Message, "Finder"); }
        }

        ContextMenu ItemMenu(Entry e)
        {
            var cm = Theme.NewMenu();
            Func<string, Action, MenuItem> item = (t, a) => { var mi = new MenuItem { Header = t }; mi.Click += delegate { a(); }; return mi; };
            cm.Items.Add(item("Abrir", () => Activate(e)));
            if (e.Dir) cm.Items.Add(item("Abrir em Nova Aba", () => NewTab(e.Path)));
            cm.Items.Add(item("Renomear", () => { renaming = e.Path; selected = e.Path; Render(); }));
            cm.Items.Add(item("Copiar", () => ToClipboard(new[] { e.Path }, false)));
            cm.Items.Add(item("Recortar", () => ToClipboard(new[] { e.Path }, true)));
            if (e.Dir && Clipboard.ContainsFileDropList()) cm.Items.Add(item("Colar dentro", () => Paste(e.Path)));
            if (tagView != null) cm.Items.Add(item("Mostrar na Pasta", () => { Go(Path.GetDirectoryName(e.Path.TrimEnd('\\')), true); selected = e.Path; Render(); }));
            if (!e.Dir) cm.Items.Add(item("Visualização Rápida", () => QuickLookFor(e.Path)));
            cm.Items.Add(item("Mostrar no Explorador", () => Process.Start("explorer.exe", "/select,\"" + e.Path + "\"")));
            cm.Items.Add(new Separator());
            var tagsMenu = new MenuItem { Header = "Etiquetas" };
            HashSet<string> has; Tags.TryGetValue(e.Path, out has);
            for (int i = 0; i < TagIds.Length; i++)
            {
                string id = TagIds[i];
                var mi = new MenuItem { Header = TagNames[i], IsCheckable = true, IsChecked = has != null && has.Contains(id),
                    Icon = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(TagColors[i]) } };
                mi.Click += delegate { ToggleTag(e.Path, id); if (tagView != null) Load(); else Render(); };
                tagsMenu.Items.Add(mi);
            }
            cm.Items.Add(tagsMenu);
            cm.Items.Add(item("Copiar caminho", () => { try { Clipboard.SetText(e.Path); } catch { } }));
            if (!e.Dir) cm.Items.Add(item("Compartilhar…", () => ShareSheet.File(e.Path)));
            cm.Items.Add(new Separator());
            cm.Items.Add(item("Mover para a Lixeira", () => { if (Native.Recycle(new[] { e.Path })) { Tags.Remove(e.Path); SaveTags(); Load(); } }));
            return cm;
        }

        static QuickLook ql;
        static void QuickLookFor(string path) { if (ql == null) ql = new QuickLook(); ql.ShowFile(path); }

        void OnKey(object s, KeyEventArgs e)
        {
            if (e.OriginalSource is TextBox && ((TextBox)e.OriginalSource).Tag as string != "busca") return;
            bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;
            if (ctrl && e.Key == Key.T) { NewTab(folder ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)); e.Handled = true; return; }
            if (ctrl && e.Key == Key.W) { CloseTab(curTab); e.Handled = true; return; }
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Tab && tabs.Count > 1) { SwitchTab((curTab + 1) % tabs.Count); e.Handled = true; return; }
            if (e.OriginalSource is TextBox) return;
            if (ctrl && e.Key == Key.C && selected != null) { ToClipboard(new[] { selected }, false); e.Handled = true; return; }
            if (ctrl && e.Key == Key.X && selected != null) { ToClipboard(new[] { selected }, true); e.Handled = true; return; }
            if (ctrl && e.Key == Key.V && folder != null && tagView == null) { Paste(folder); e.Handled = true; return; }
            if (e.Key == Key.F2 && selected != null) { renaming = selected; Render(); e.Handled = true; return; }
            if (e.Key == Key.Delete && selected != null) { string p0 = selected; if (Native.Recycle(new[] { p0 })) { Tags.Remove(p0); SaveTags(); Load(); } e.Handled = true; return; }
            if (ctrl && e.Key == Key.N && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && folder != null) { NewFolder(); e.Handled = true; return; }
            if (e.Key == Key.Space && selected != null && File.Exists(selected)) { QuickLookFor(selected); e.Handled = true; }
            else if (e.Key == Key.Enter && selected != null) { var en = entries.FirstOrDefault(x => x.Path == selected); if (en != null) Activate(en); e.Handled = true; }
            else if (e.Key == Key.Back || (e.Key == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt)) { GoBack(); e.Handled = true; }
            else if (e.Key == Key.Right && Keyboard.Modifiers == ModifierKeys.Alt) { GoForward(); e.Handled = true; }
            else if (e.Key == Key.Up && Keyboard.Modifiers == ModifierKeys.Alt && folder != null) { var p = Directory.GetParent(folder); if (p != null) Go(p.FullName, true); e.Handled = true; }
        }

        // ───────────── abas ─────────────
        void SaveTab(Tab t) { t.Folder = folder; t.TagView = tagView; t.Selected = selected; t.View = view; t.Back = back; t.Fwd = fwd; t.Columns = columns; }
        void LoadTab(Tab t) { folder = t.Folder; tagView = t.TagView; selected = t.Selected; view = t.View; back = t.Back; fwd = t.Fwd; columns = t.Columns; }

        void NewTab(string path)
        {
            if (!Directory.Exists(path)) return;
            SaveTab(tabs[curTab]);
            var t = new Tab { View = view };
            tabs.Insert(curTab + 1, t); curTab++;
            LoadTab(t);
            folder = null;
            Go(path, false);
        }

        void SwitchTab(int i)
        {
            if (i < 0 || i >= tabs.Count || i == curTab) return;
            SaveTab(tabs[curTab]); curTab = i; LoadTab(tabs[i]);
            if (tagView != null) Load(); else { if (columns.Count == 0) ResetColumns(); Load(); }
        }

        void CloseTab(int i)
        {
            if (tabs.Count <= 1) { Close(); return; }
            SaveTab(tabs[curTab]);
            tabs.RemoveAt(i);
            if (curTab >= tabs.Count) curTab = tabs.Count - 1; else if (i < curTab) curTab--;
            LoadTab(tabs[curTab]);
            Load();
        }

        string TabTitle(Tab t)
        {
            string tv = t == tabs[curTab] ? tagView : t.TagView, fo = t == tabs[curTab] ? folder : t.Folder;
            if (tv != null) return tv.StartsWith("@") ? (SmartNames.ContainsKey(tv) ? SmartNames[tv] : "Busca") : TagNames[Math.Max(0, Array.IndexOf(TagIds, tv))];
            return fo == null ? "" : fo.Length <= 3 ? fo : Path.GetFileName(fo.TrimEnd('\\'));
        }

        void BuildTabs()
        {
            tabStrip.Children.Clear(); tabStrip.ColumnDefinitions.Clear();
            tabStrip.Visibility = tabs.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            if (tabs.Count <= 1) return;
            tabStrip.Background = new SolidColorBrush(light ? Color.FromArgb(14, 0, 0, 0) : Color.FromArgb(18, 255, 255, 255));
            for (int i = 0; i < tabs.Count; i++)
            {
                int idx = i;
                tabStrip.ColumnDefinitions.Add(new ColumnDefinition());
                bool on = i == curTab;
                var x = new TextBlock { Text = "\uE711", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 9, Foreground = sub, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), ToolTip = "Fechar aba (Ctrl+W)" };
                x.MouseLeftButtonUp += (s, a) => { a.Handled = true; CloseTab(idx); };
                var dp = new DockPanel();
                System.Windows.Controls.DockPanel.SetDock(x, System.Windows.Controls.Dock.Left); dp.Children.Add(x);
                dp.Children.Add(new TextBlock { Text = TabTitle(tabs[i]), FontSize = 12, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, Foreground = on ? fg : sub, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 17, 0) });
                var b = new Border { Child = dp, Margin = new Thickness(i == 0 ? 6 : 2, 4, 2, 4), CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand,
                    Background = on ? new SolidColorBrush(light ? Color.FromArgb(235, 255, 255, 255) : Color.FromArgb(55, 255, 255, 255)) : Brushes.Transparent };
                b.MouseLeftButtonUp += delegate { SwitchTab(idx); };
                b.MouseDown += (s, a) => { if (a.ChangedButton == MouseButton.Middle) CloseTab(idx); };
                Grid.SetColumn(b, i); tabStrip.Children.Add(b);
            }
            tabStrip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            var plus = new TextBlock { Text = "+", FontSize = 17, Foreground = sub, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Nova aba (Ctrl+T)" };
            plus.MouseLeftButtonUp += delegate { NewTab(folder ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)); };
            Grid.SetColumn(plus, tabs.Count); tabStrip.Children.Add(plus);
        }

        // ───────────── Recentes e Pastas Inteligentes ─────────────
        static readonly KeyValuePair<string, string>[] SmartList =
        {
            new KeyValuePair<string, string>("@recentes", "Recentes"),
            new KeyValuePair<string, string>("@hoje", "Mexidos Hoje"),
            new KeyValuePair<string, string>("@imagens", "Todas as Imagens"),
            new KeyValuePair<string, string>("@documentos", "Documentos"),
            new KeyValuePair<string, string>("@videos", "Vídeos e Músicas"),
            new KeyValuePair<string, string>("@grandes", "Arquivos Grandes"),
        };
        static Dictionary<string, string> smartNames;
        static Dictionary<string, string> SmartNames { get { return smartNames ?? (smartNames = SmartList.ToDictionary(k => k.Key, k => k.Value)); } }

        static string SmartGlyph(string id)
        {
            switch (id) { case "@hoje": return "\uE787"; case "@imagens": return "\uEB9F"; case "@documentos": return "\uE8A5"; case "@videos": return "\uE8B2"; case "@grandes": return "\uEDA2"; default: return "\uE81C"; }
        }

        static readonly string[] docExt = { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".odt", ".ods", ".txt", ".rtf", ".md", ".csv" };
        static readonly string[] mediaExt = { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".mp3", ".wav", ".flac", ".m4a", ".ogg", ".aac" };

        /// <summary>Procura nas pastas do usuário (Área de Trabalho, Documentos, Downloads, Imagens, Músicas, Vídeos), sem ir fundo demais.</summary>
        static List<Entry> Smart(string id)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var roots = new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Path.Combine(home, "Downloads"),
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) }
                .Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            DateTime now = DateTime.Now;
            Func<FileInfo, bool> ok;
            switch (id)
            {
                case "@hoje": ok = f => f.LastWriteTime.Date == now.Date; break;
                case "@imagens": ok = f => imgExt.Contains(f.Extension.ToLowerInvariant()); break;
                case "@documentos": ok = f => docExt.Contains(f.Extension.ToLowerInvariant()); break;
                case "@videos": ok = f => mediaExt.Contains(f.Extension.ToLowerInvariant()); break;
                case "@grandes": ok = f => f.Length >= 200L * 1024 * 1024; break;
                default: ok = f => (now - f.LastWriteTime).TotalDays <= 30; break;
            }
            var found = new List<Entry>();
            int visited = 0;
            Action<DirectoryInfo, int> walk = null;
            walk = (d, depth) =>
            {
                if (visited > 40000) return;
                try
                {
                    foreach (var f in d.EnumerateFiles())
                    {
                        visited++;
                        if ((f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0 || f.Name.StartsWith(".") || f.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                        if (ok(f)) found.Add(new Entry { Path = f.FullName, Name = f.Name, Modified = f.LastWriteTime, Bytes = f.Length });
                    }
                    if (depth < 5)
                        foreach (var s in d.EnumerateDirectories())
                            if ((s.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) == 0 && !s.Name.StartsWith(".") && !s.Name.Equals("node_modules", StringComparison.OrdinalIgnoreCase))
                                walk(s, depth + 1);
                }
                catch { }
            };
            foreach (var r in roots) walk(new DirectoryInfo(r), 0);
            var l = id == "@grandes" ? found.OrderByDescending(e => e.Bytes) : found.OrderByDescending(e => e.Modified);
            return l.GroupBy(e => e.Path, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).Take(id == "@recentes" ? 300 : 1500).ToList();
        }

        // ───────────── renomear no lugar (F2 ou menu) ─────────────
        TextBox RenameBox(Entry e, double width)
        {
            var tb = new TextBox { Text = e.Name, MinWidth = 80, MaxWidth = width, FontSize = 12, Padding = new Thickness(2, 0, 2, 0), Foreground = fg, CaretBrush = fg,
                Background = new SolidColorBrush(light ? Colors.White : Color.FromRgb(40, 40, 44)), BorderBrush = Theme.AccentBrush, BorderThickness = new Thickness(2) };
            bool done = false;
            Action<bool> finish = commit => { if (done) return; done = true; if (commit) CommitRename(e, tb.Text); else { renaming = null; Render(); } };
            tb.Loaded += delegate
            {
                tb.Focus();
                int dot = e.Dir ? -1 : e.Name.LastIndexOf('.');
                tb.Select(0, dot > 0 ? dot : e.Name.Length);   // como no Mac: seleciona o nome sem a extensão
            };
            tb.KeyDown += (s, a) => { if (a.Key == Key.Enter) { a.Handled = true; finish(true); } else if (a.Key == Key.Escape) { a.Handled = true; finish(false); } };
            tb.LostKeyboardFocus += delegate { Dispatcher.BeginInvoke(new Action(() => finish(true))); };
            tb.PreviewMouseLeftButtonDown += (s, a) => a.Handled = false;
            return tb;
        }

        void CommitRename(Entry e, string name)
        {
            renaming = null;
            name = (name ?? "").Trim();
            if (name.Length == 0 || name == e.Name) { Render(); return; }
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { MessageBox.Show(this, "O nome não pode ter estes caracteres:  \\ / : * ? \" < > |", "Finder"); Render(); return; }
            string dest = Path.Combine(Path.GetDirectoryName(e.Path.TrimEnd('\\')), name);
            try
            {
                bool caseOnly = string.Equals(dest, e.Path, StringComparison.OrdinalIgnoreCase);
                if (!caseOnly && (File.Exists(dest) || Directory.Exists(dest))) { MessageBox.Show(this, "Já existe um item chamado \"" + name + "\" aqui.", "Finder"); Render(); return; }
                if (e.Dir) { if (caseOnly) { string tmp = e.Path.TrimEnd('\\') + ".xd~"; Directory.Move(e.Path, tmp); Directory.Move(tmp, dest); } else Directory.Move(e.Path, dest); }
                else { if (caseOnly) { string tmp = e.Path + ".xd~"; File.Move(e.Path, tmp); File.Move(tmp, dest); } else File.Move(e.Path, dest); }
                HashSet<string> tg; if (Tags.TryGetValue(e.Path, out tg)) { Tags.Remove(e.Path); Tags[dest] = tg; SaveTags(); }
                selected = dest;
            }
            catch (Exception ex) { MessageBox.Show(this, "Não deu para renomear: " + ex.Message, "Finder"); }
            Load();
        }

        // ───────────── copiar, recortar, colar e mover com barra de progresso ─────────────
        static void ToClipboard(string[] paths, bool cut)
        {
            try
            {
                var data = new DataObject();
                var list = new System.Collections.Specialized.StringCollection(); list.AddRange(paths);
                data.SetFileDropList(list);
                data.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes(cut ? 2 : 5)));
                Clipboard.SetDataObject(data, true);
            }
            catch { }
        }

        void Paste(string dest)
        {
            try
            {
                if (!Clipboard.ContainsFileDropList()) return;
                var files = Clipboard.GetFileDropList().Cast<string>().ToArray();
                bool move = false;
                var eff = Clipboard.GetData("Preferred DropEffect") as MemoryStream;
                if (eff != null) { var b = new byte[4]; eff.Read(b, 0, 4); move = (BitConverter.ToInt32(b, 0) & 2) != 0; }
                Transfer(files, dest, move);
                if (move) Clipboard.Clear();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Finder"); }
        }

        /// <summary>Nome livre no destino: "foto.jpg" → "foto 2.jpg", como no Mac.</summary>
        static string Unique(string path)
        {
            if (!File.Exists(path) && !Directory.Exists(path)) return path;
            string dir = Path.GetDirectoryName(path), name = Path.GetFileNameWithoutExtension(path), ext = Directory.Exists(path) ? "" : Path.GetExtension(path);
            if (Directory.Exists(path)) name = Path.GetFileName(path);
            for (int i = 2; ; i++) { string p = Path.Combine(dir, name + " " + i + ext); if (!File.Exists(p) && !Directory.Exists(p)) return p; }
        }

        void Transfer(string[] sources, string destDir, bool move)
        {
            if (copying) { MessageBox.Show(this, "Espere a cópia atual terminar.", "Finder"); return; }
            sources = sources.Where(s => (File.Exists(s) || Directory.Exists(s)) && !(destDir.TrimEnd('\\') + "\\").StartsWith(s.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (sources.Length == 0) return;
            copying = true; cancelCopy = false;
            string verb = move ? "Movendo" : "Copiando";
            progressRow.Visibility = Visibility.Visible; progressBar.Value = 0;
            progressText.Text = verb + " " + sources.Length + (sources.Length == 1 ? " item" : " itens") + " para \"" + Path.GetFileName(destDir.TrimEnd('\\')) + "\"…";
            string lastMade = null;
            Task.Factory.StartNew(() =>
            {
                // 1) lista o que copiar e soma o tamanho
                var jobs = new List<Tuple<string, string, long>>();
                var dirsToMake = new List<string>();
                var movedWhole = new List<string>();
                foreach (var s in sources)
                {
                    bool isDir = Directory.Exists(s);
                    string target = Unique(Path.Combine(destDir, Path.GetFileName(s.TrimEnd('\\'))));
                    lastMade = target;
                    if (move && string.Equals(Path.GetPathRoot(s), Path.GetPathRoot(destDir), StringComparison.OrdinalIgnoreCase))
                    {
                        try { if (isDir) Directory.Move(s, target); else File.Move(s, target); movedWhole.Add(s); continue; } catch { }
                    }
                    if (isDir)
                    {
                        dirsToMake.Add(target);
                        foreach (var d in Directory.EnumerateDirectories(s, "*", SearchOption.AllDirectories)) dirsToMake.Add(Path.Combine(target, d.Substring(s.TrimEnd('\\').Length + 1)));
                        foreach (var f in Directory.EnumerateFiles(s, "*", SearchOption.AllDirectories)) jobs.Add(Tuple.Create(f, Path.Combine(target, f.Substring(s.TrimEnd('\\').Length + 1)), new FileInfo(f).Length));
                    }
                    else jobs.Add(Tuple.Create(s, target, new FileInfo(s).Length));
                }
                long total = Math.Max(1, jobs.Sum(j => j.Item3)), doneBytes = 0;
                foreach (var d in dirsToMake) Directory.CreateDirectory(d);
                var buf = new byte[1 << 20];
                var sw = Stopwatch.StartNew(); long lastUi = 0;
                int n = 0;
                foreach (var j in jobs)
                {
                    if (cancelCopy) break;
                    n++;
                    using (var a = new FileStream(j.Item1, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16, FileOptions.SequentialScan))
                    using (var b = new FileStream(j.Item2, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16))
                    {
                        int r;
                        while ((r = a.Read(buf, 0, buf.Length)) > 0)
                        {
                            if (cancelCopy) break;
                            b.Write(buf, 0, r); doneBytes += r;
                            if (sw.ElapsedMilliseconds - lastUi > 120)
                            {
                                lastUi = sw.ElapsedMilliseconds;
                                double frac = doneBytes / (double)total, secs = sw.Elapsed.TotalSeconds;
                                string left = frac > 0.02 && secs > 1.5 ? " · falta " + Falta(secs / frac - secs) : "";
                                string txt = verb + " " + Path.GetFileName(j.Item1) + " (" + n + " de " + jobs.Count + ") · " + Size(doneBytes) + " de " + Size(total) + left;
                                Dispatcher.BeginInvoke(new Action(() => { progressBar.Value = frac * 1000; progressText.Text = txt; }));
                            }
                        }
                    }
                    if (cancelCopy) { try { File.Delete(j.Item2); } catch { } break; }
                    try { File.SetLastWriteTime(j.Item2, File.GetLastWriteTime(j.Item1)); } catch { }
                }
                // 2) mover entre unidades: apaga a origem só se tudo foi copiado
                if (move && !cancelCopy)
                    foreach (var s in sources.Except(movedWhole))
                        try { if (Directory.Exists(s)) Directory.Delete(s, true); else File.Delete(s); } catch { }
            }).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
            {
                copying = false;
                progressRow.Visibility = Visibility.Collapsed;
                if (t.Exception != null) MessageBox.Show(this, "A cópia parou: " + t.Exception.GetBaseException().Message, "Finder");
                else if (!cancelCopy) Sounds.Play("pop");
                if (lastMade != null) selected = lastMade;
                Load();
            })));
        }

        static string Falta(double s)
        {
            if (s < 60) return Math.Max(1, (int)s) + " s";
            if (s < 3600) return (int)(s / 60) + " min";
            return (int)(s / 3600) + " h " + (int)(s % 3600 / 60) + " min";
        }

        void NewFolder()
        {
            if (folder == null || tagView != null) return;
            string p = Unique(Path.Combine(folder, "nova pasta"));
            try { Directory.CreateDirectory(p); } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Finder"); return; }
            Load();
            selected = p; renaming = p; Render();
        }

        ContextMenu BackgroundMenu()
        {
            var cm = Theme.NewMenu();
            Func<string, Action, bool, MenuItem> item = (t, a, on) => { var mi = new MenuItem { Header = t, IsEnabled = on }; mi.Click += delegate { a(); }; return mi; };
            bool here = folder != null && tagView == null;
            cm.Items.Add(item("Nova Pasta", NewFolder, here));
            cm.Items.Add(item("Colar", () => Paste(folder), here && Clipboard.ContainsFileDropList()));
            cm.Items.Add(new Separator());
            cm.Items.Add(item("Nova Aba", () => NewTab(folder ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)), true));
            cm.Items.Add(item("Abrir no Explorador", () => { if (folder != null) Process.Start("explorer.exe", "\"" + folder + "\""); }, folder != null));
            return cm;
        }

        FrameworkElement IconsView(List<Entry> vis)        {
            var wrap = new WrapPanel { Margin = new Thickness(12) };
            foreach (var e in vis.Take(800))
            {
                bool on = e.Path == selected;
                var img = new Image { Width = 56, Height = 56, Stretch = Stretch.Uniform, Source = IconOf(e.Path, e.Dir) };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                if (!e.Dir && IsImage(e.Path))
                {
                    var en = e;
                    Dispatcher.BeginInvoke(new Action(() => { var t = Thumb(en.Path, 112); if (t != null) img.Source = t; }), System.Windows.Threading.DispatcherPriority.Background);
                }
                var name = new TextBlock { Text = e.Name, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxHeight = 34, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 12,
                    Foreground = on ? selText : fg };
                var label = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(4, 1, 4, 1), Background = on ? sel : Brushes.Transparent, Child = name, HorizontalAlignment = HorizontalAlignment.Center };
                if (renaming == e.Path) { label.Background = Brushes.Transparent; label.Child = RenameBox(e, 96); }
                var sp = new StackPanel { Width = 100, Margin = new Thickness(4, 4, 4, 10), Background = Brushes.Transparent };
                var imgBox = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(6), HorizontalAlignment = HorizontalAlignment.Center, Child = img,
                    Background = on ? new SolidColorBrush(light ? Color.FromArgb(28, 0, 0, 0) : Color.FromArgb(40, 255, 255, 255)) : Brushes.Transparent };
                sp.Children.Add(imgBox);
                sp.Children.Add(label);
                var dots = Dots(e.Path); ((StackPanel)dots).HorizontalAlignment = HorizontalAlignment.Center; dots.Margin = new Thickness(0, 3, 0, 0);
                sp.Children.Add(dots);
                Wire(sp, e);
                wrap.Children.Add(sp);
            }
            return new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        }

        FrameworkElement ListView(List<Entry> vis)
        {
            var sp = new StackPanel { Margin = new Thickness(10, 4, 10, 10) };
            Func<bool, Grid> rowGrid = h =>
            {
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
                return g;
            };
            var head = rowGrid(true); head.Margin = new Thickness(8, 4, 8, 6);
            string[] hs = { "Nome", "Data de Modificação", "Tamanho", "Tipo" };
            for (int i = 0; i < 4; i++) { var t = new TextBlock { Text = hs[i], Foreground = sub, FontSize = 11.5, FontWeight = FontWeights.SemiBold }; Grid.SetColumn(t, i); head.Children.Add(t); }
            sp.Children.Add(head);
            int n = 0;
            foreach (var e in vis.Take(1500))
            {
                bool on = e.Path == selected;
                Brush f = on ? selText : fg, s2 = on ? selText : sub;
                var g = rowGrid(false);
                var nm = new StackPanel { Orientation = Orientation.Horizontal };
                var img = new Image { Width = 16, Height = 16, Source = IconOf(e.Path, e.Dir), Margin = new Thickness(0, 0, 8, 0) };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                nm.Children.Add(img);
                if (renaming == e.Path) nm.Children.Add(RenameBox(e, 260));
                else nm.Children.Add(new TextBlock { Text = e.Name, Foreground = f, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 6, 0) });
                nm.Children.Add(Dots(e.Path));
                g.Children.Add(nm);
                var d = new TextBlock { Text = e.Modified.ToString("dd/MM/yyyy HH:mm"), Foreground = s2 }; Grid.SetColumn(d, 1); g.Children.Add(d);
                var z = new TextBlock { Text = e.Dir ? "--" : Size(e.Bytes), Foreground = s2 }; Grid.SetColumn(z, 2); g.Children.Add(z);
                var k = new TextBlock { Text = TypeOf(e.Path, e.Dir), Foreground = s2, TextTrimming = TextTrimming.CharacterEllipsis }; Grid.SetColumn(k, 3); g.Children.Add(k);
                var b = new Border { Child = g, Padding = new Thickness(8, 4, 8, 4), CornerRadius = new CornerRadius(6),
                    Background = on ? sel : n % 2 == 1 ? new SolidColorBrush(light ? Color.FromArgb(10, 0, 0, 0) : Color.FromArgb(10, 255, 255, 255)) : Brushes.Transparent };
                Wire(b, e);
                sp.Children.Add(b);
                n++;
            }
            return new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        }

        FrameworkElement ColumnsView()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            for (int c = 0; c < columns.Count; c++)
            {
                string dir = columns[c];
                var list = c == 0 ? Visible(entries).ToList() : List(dir);
                var sp = new StackPanel { Margin = new Thickness(6, 6, 6, 6) };
                foreach (var e in list.Take(1000))
                {
                    bool on = e.Path == selected || (c + 1 < columns.Count && string.Equals(columns[c + 1], e.Path, StringComparison.OrdinalIgnoreCase));
                    var g = new DockPanel();
                    if (e.Dir) { var arrow = new TextBlock { Text = "›", Foreground = on ? selText : sub, Margin = new Thickness(6, 0, 0, 0) }; System.Windows.Controls.DockPanel.SetDock(arrow, System.Windows.Controls.Dock.Right); g.Children.Add(arrow); }
                    var img = new Image { Width = 16, Height = 16, Source = IconOf(e.Path, e.Dir), Margin = new Thickness(0, 0, 7, 0) };
                    System.Windows.Controls.DockPanel.SetDock(img, System.Windows.Controls.Dock.Left);
                    g.Children.Add(img);
                    g.Children.Add(new TextBlock { Text = e.Name, Foreground = on ? selText : fg, TextTrimming = TextTrimming.CharacterEllipsis });
                    var b = new Border { Child = g, Padding = new Thickness(7, 3, 7, 3), CornerRadius = new CornerRadius(5), Background = on ? sel : Brushes.Transparent };
                    Wire(b, e);
                    sp.Children.Add(b);
                }
                var col = new Border { Width = 230, BorderBrush = line, BorderThickness = new Thickness(0, 0, 1, 0), Child = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
                row.Children.Add(col);
            }
            // última coluna: prévia do arquivo escolhido
            if (selected != null && File.Exists(selected)) row.Children.Add(Preview(selected, 260));
            var sv = new ScrollViewer { Content = row, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
            sv.Loaded += delegate { sv.ScrollToRightEnd(); };
            return sv;
        }

        FrameworkElement Preview(string path, double w)
        {
            var sp = new StackPanel { Width = w, Margin = new Thickness(16, 20, 16, 16) };
            var img = new Image { MaxHeight = 220, Stretch = Stretch.Uniform, Source = IsImage(path) ? (Thumb(path, (int)(w * 2)) ?? IconOf(path, false)) : IconOf(path, false) };
            if (!IsImage(path)) { img.Width = 96; img.Height = 96; }
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            sp.Children.Add(img);
            sp.Children.Add(new TextBlock { Text = Path.GetFileName(path), FontWeight = FontWeights.SemiBold, FontSize = 13.5, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 12, 0, 2) });
            try
            {
                var fi = new FileInfo(path);
                sp.Children.Add(new TextBlock { Text = TypeOf(path, false) + " · " + Size(fi.Length), Foreground = sub, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap });
                sp.Children.Add(new TextBlock { Text = "Criado " + fi.CreationTime.ToString("dd/MM/yyyy HH:mm") + "\nModificado " + fi.LastWriteTime.ToString("dd/MM/yyyy HH:mm"), Foreground = sub, FontSize = 11.5, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 8, 0, 0) });
            }
            catch { }
            return sp;
        }

        FrameworkElement GalleryView(List<Entry> vis)
        {
            var root = new DockPanel();
            var strip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 6, 10, 10) };
            var stripSv = new ScrollViewer { Content = strip, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Height = 96 };
            System.Windows.Controls.DockPanel.SetDock(stripSv, System.Windows.Controls.Dock.Bottom);
            root.Children.Add(stripSv);
            var files = vis.ToList();
            if (selected == null || !files.Any(f => f.Path == selected)) selected = files.Where(f => !f.Dir).Select(f => f.Path).FirstOrDefault() ?? files.Select(f => f.Path).FirstOrDefault();
            foreach (var e in files.Take(400))
            {
                bool on = e.Path == selected;
                var img = new Image { Width = 64, Height = 64, Stretch = Stretch.UniformToFill, Source = IconOf(e.Path, e.Dir) };
                if (!e.Dir && IsImage(e.Path)) { var en = e; Dispatcher.BeginInvoke(new Action(() => { var t = Thumb(en.Path, 128); if (t != null) img.Source = t; }), System.Windows.Threading.DispatcherPriority.Background); }
                var b = new Border { Margin = new Thickness(3), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(on ? 3 : 0), BorderBrush = sel, ClipToBounds = true, Child = img, ToolTip = e.Name };
                Wire(b, e);
                strip.Children.Add(b);
            }
            FrameworkElement big;
            if (selected != null && File.Exists(selected) && IsImage(selected))
            {
                var img = new Image { Source = Thumb(selected, 1600), Stretch = Stretch.Uniform, Margin = new Thickness(24) };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                big = img;
            }
            else if (selected != null) big = new Border { Child = Preview(selected, 320), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            else big = new TextBlock { Text = "Pasta vazia", Foreground = sub, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            root.Children.Add(big);
            return root;
        }
    }
}
