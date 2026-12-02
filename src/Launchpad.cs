using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>
    /// Launchpad no estilo do macOS atual: painel central com vidro acrílico nativo (GPU),
    /// grade de apps em páginas que deslizam, busca e animações suaves.
    /// </summary>
    public class Launchpad : Window
    {
        readonly Action<string, string> pin;
        Grid folderOverlay;
        bool modal;
        List<AppEntry> display = new List<AppEntry>();
        readonly Grid layer;
        readonly ScaleTransform zoom = new ScaleTransform(1, 1);
        readonly TranslateTransform stripX = new TranslateTransform();
        readonly StackPanel strip = new StackPanel { Orientation = Orientation.Horizontal };
        readonly Canvas pagesHost = new Canvas { ClipToBounds = true, Background = Brushes.Transparent };
        readonly StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        readonly TextBox search;
        readonly TextBlock placeholder, status;
        readonly DispatcherTimer keyWatch;
        List<AppEntry> apps = new List<AppEntry>(), shown = new List<AppEntry>();
        int page, pageCount = 1, cols = 7, rows = 5;
        double pageW, pageH;
        bool closing, mouseDownOnPages, dragged, escWasDown;
        double downX, dragBase;
        DateTime lastWheel;
        IntPtr hwnd;
        double iconFactor = 1;
        Border searchBox;
        static readonly CompareInfo cmp = new CultureInfo("pt-BR").CompareInfo;
        const double SearchH = 76, DotsH = 46;

        public Launchpad(Action<string, string> pinToDock)
        {
            pin = pinToDock;
            Title = "Launchpad"; ShowInTaskbar = false; Topmost = true;
            ResizeMode = ResizeMode.NoResize; WindowStyle = WindowStyle.SingleBorderWindow;
            Background = Brushes.Transparent;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 0, GlassFrameThickness = new Thickness(-1), ResizeBorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false
            });
            SourceInitialized += delegate
            {
                hwnd = new WindowInteropHelper(this).Handle;
                var src = HwndSource.FromHwnd(hwnd);
                if (src != null) src.CompositionTarget.BackgroundColor = Colors.Transparent;
                Native.AddExStyle(hwnd, Native.WS_EX_TOOLWINDOW);
                // sem menu de sistema = sem o botão "fechar" do Windows no canto
                Native.SetWindowLong(hwnd, -16, Native.GetWindowLong(hwnd, -16) & ~0x80000);
                Native.NativeAcrylic(hwnd, !Theme.Light);
            };

            layer = new Grid { RenderTransform = zoom, RenderTransformOrigin = new Point(0.5, 0.5), Background = new SolidColorBrush(Color.FromArgb(70, 12, 12, 18)) };
            layer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(SearchH) });
            layer.RowDefinitions.Add(new RowDefinition());
            layer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(DotsH) });

            // busca
            search = new TextBox
            {
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Brushes.White,
                CaretBrush = Brushes.White, FontSize = 14, VerticalContentAlignment = VerticalAlignment.Center
            };
            search.TextChanged += delegate { placeholder.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; Filter(); };
            search.PreviewKeyDown += OnSearchKey;
            placeholder = new TextBlock { Text = "Buscar", Foreground = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), FontSize = 14, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, Margin = new Thickness(2, 0, 0, 0) };
            var sg = new Grid();
            sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            sg.ColumnDefinitions.Add(new ColumnDefinition());
            sg.Children.Add(new Viewbox { Width = 13, Height = 13, Child = Icones.Search(new SolidColorBrush(Color.FromArgb(170, 255, 255, 255))), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left });
            var tg = new Grid(); tg.Children.Add(placeholder); tg.Children.Add(search);
            Grid.SetColumn(tg, 1); sg.Children.Add(tg);
            var box = new Border
            {
                Width = 280, Height = 34, CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 0, 10, 0),
                Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)), BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = sg
            };
            box.MouseLeftButtonUp += (s, e) => { search.Focus(); e.Handled = true; };
            searchBox = box;
            layer.Children.Add(box);
            // Todos / Categorias (como o "Apps" do macOS Tahoe)
            viewPills = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 26, 0) };
            layer.Children.Add(viewPills);

            strip.RenderTransform = stripX;
            pagesHost.Children.Add(strip);
            Grid.SetRow(pagesHost, 1);
            layer.Children.Add(pagesHost);
            status = new TextBlock { Foreground = Brushes.White, FontSize = 15, Opacity = 0.7, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            Grid.SetRow(status, 1);
            layer.Children.Add(status);
            Grid.SetRow(dots, 2);
            layer.Children.Add(dots);
            Content = layer;

            // arrastar para trocar de página (segue o dedo/mouse e encaixa com mola)
            pagesHost.MouseLeftButtonDown += (s, e) => { mouseDownOnPages = true; dragged = false; downX = e.GetPosition(this).X; };
            pagesHost.MouseMove += (s, e) =>
            {
                if (!mouseDownOnPages || e.LeftButton != MouseButtonState.Pressed) return;
                double dx = e.GetPosition(this).X - downX;
                if (!dragged && Math.Abs(dx) > 6)
                {
                    dragged = true;
                    dragBase = stripX.X;
                    stripX.BeginAnimation(TranslateTransform.XProperty, null);
                    stripX.X = dragBase;
                    pagesHost.CaptureMouse();
                }
                if (dragged)
                {
                    double x = dragBase + dx;
                    double min = -(pageCount - 1) * pageW;
                    if (x > 0) x *= 0.3; else if (x < min) x = min + (x - min) * 0.3;   // resistência nas pontas
                    stripX.X = x;
                }
            };
            pagesHost.MouseLeftButtonUp += (s, e) =>
            {
                if (!mouseDownOnPages) return;
                mouseDownOnPages = false;
                if (dragged)
                {
                    pagesHost.ReleaseMouseCapture();
                    double dx = e.GetPosition(this).X - downX;
                    if (dx < -pageW * 0.12) GoTo(page + 1);
                    else if (dx > pageW * 0.12) GoTo(page - 1);
                    else GoTo(page);
                }
                else Dismiss();   // clique no vazio fecha
            };
            MouseWheel += (s, e) =>
            {
                if ((DateTime.Now - lastWheel).TotalMilliseconds < 420) return;
                lastWheel = DateTime.Now;
                GoTo(page + (e.Delta < 0 ? 1 : -1));
            };
            Deactivated += delegate { if (moving != null) CancelReorder(); if (IsVisible && !closing && !modal) Dismiss(); };
            SetupReorder();

            // Esc lido direto do teclado: fecha mesmo se outra janela estiver com o foco
            keyWatch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            keyWatch.Tick += delegate
            {
                bool esc = (Native.GetAsyncKeyState(0x1B) & 0x8000) != 0;
                if (esc && !escWasDown && IsVisible && !closing)
                {
                    if (folderOverlay != null) CloseFolder();
                    else if (search.Text.Length > 0 && search.IsKeyboardFocusWithin) search.Text = "";
                    else Dismiss();
                }
                escWasDown = esc;
            };
        }

        // ───────────────────────── abrir / fechar ─────────────────────────
        public void Open(RECT mon, double dpi)
        {
            if (IsVisible) { Dismiss(); return; }
            double sw = (mon.Right - mon.Left) / dpi, sh = (mon.Bottom - mon.Top) / dpi;
            var st = DockController.Instance.St;
            double sc = GlassPopup.UiScale;
            Width = Math.Round(sw * st.LaunchWidthPct / 100.0);
            Height = Math.Round(sh * st.LaunchHeightPct / 100.0);
            iconFactor = st.LaunchIconPct / 100.0 * sc;
            layer.Background = Native.IsWin11 ? new SolidColorBrush(Color.FromArgb(70, 12, 12, 18)) : new SolidColorBrush(Color.FromArgb(248, 26, 26, 32));
            Left = mon.Left / dpi + (sw - Width) / 2;
            Top = mon.Top / dpi + (sh - Height) / 2 + 6;
            closing = false;
            escWasDown = true;   // ignora um Esc que já estava apertado
            search.Text = "";
            page = 0;
            searchBox.LayoutTransform = new ScaleTransform(Math.Max(1, GlassPopup.UiScale), Math.Max(1, GlassPopup.UiScale));
            Layout();
            BuildPills();
            AppCatalog.Get(Dispatcher, list => { apps = list; Filter(); });
            if (apps.Count == 0) status.Text = "Carregando apps…";

            layer.Opacity = 0;
            zoom.ScaleX = zoom.ScaleY = 0.94;
            Show();
            Activate();
            if (hwnd != IntPtr.Zero) Native.ForceForeground(hwnd);
            search.Focus();
            keyWatch.Start();

            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            layer.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
            var z = new DoubleAnimation(0.94, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 } };
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, z);
            zoom.BeginAnimation(ScaleTransform.ScaleYProperty, z);
        }

        public void Dismiss()
        {
            if (closing || !IsVisible) return;
            closing = true;
            keyWatch.Stop();
            var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease };
            fade.Completed += delegate { Hide(); closing = false; };
            var z = new DoubleAnimation(0.95, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease };
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, z);
            zoom.BeginAnimation(ScaleTransform.ScaleYProperty, z);
            layer.BeginAnimation(OpacityProperty, fade);
        }

        void OnSearchKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && shown.Count > 0) { Launch(shown[0]); e.Handled = true; }
            else if (e.Key == Key.Right && search.Text.Length == 0) { GoTo(page + 1); e.Handled = true; }
            else if (e.Key == Key.Left && search.Text.Length == 0) { GoTo(page - 1); e.Handled = true; }
        }

        // ───────────────────────── grade / páginas ─────────────────────────
        void Layout()
        {
            pageW = Width;
            pageH = Height - SearchH - DotsH;
            pagesHost.Width = pageW; pagesHost.Height = pageH;
            // colunas e linhas conforme o tamanho do painel (serve de 16:9 a 32:9 e de 1080p a 8K)
            cols = Math.Max(3, Math.Min(12, (int)(pageW / (140 * iconFactor))));
            rows = Math.Max(2, Math.Min(8, (int)(pageH / (118 * iconFactor))));
        }

        StackPanel viewPills;
        bool Categories { get { return DockController.Instance != null && DockController.Instance.St.LaunchView == "categorias"; } }

        void BuildPills()
        {
            viewPills.Children.Clear();
            foreach (var v in new[] { "todos|Todos", "categorias|Categorias" })
            {
                string id = v.Split('|')[0];
                bool sel = DockController.Instance.St.LaunchView == id;
                var t = new TextBlock { Text = v.Split('|')[1], Foreground = Brushes.White, FontSize = 12.5, FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(12, 5, 12, 6) };
                var b = new Border { Child = t, CornerRadius = new CornerRadius(9), Margin = new Thickness(2, 0, 2, 0), Cursor = Cursors.Hand,
                    Background = new SolidColorBrush(sel ? Color.FromArgb(70, 255, 255, 255) : Color.FromArgb(18, 255, 255, 255)) };
                b.MouseLeftButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    var st = DockController.Instance.St;
                    if (st.LaunchView == id) return;
                    st.LaunchView = id; st.Save();
                    BuildPills(); Filter();
                };
                viewPills.Children.Add(b);
            }
            viewPills.LayoutTransform = searchBox.LayoutTransform;
        }

        void Filter()
        {
            string q = search.Text.Trim();
            shown = q.Length == 0 ? apps : apps.Where(a => cmp.IndexOf(a.Name, q, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0).ToList();
            display = q.Length > 0 ? shown : Categories ? AppCategories.Group(apps) : LaunchOrder.Sort(Grouped(apps));
            status.Text = apps.Count == 0 ? "Carregando apps…" : shown.Count == 0 ? "Nenhum resultado" : "";
            BuildPages();
            page = 0;
            stripX.BeginAnimation(TranslateTransform.XProperty, null);
            stripX.X = 0;
            UpdateDots();
        }

        void BuildPages()
        {
            foreach (var a in apps) a.IconChanged = null;
            strip.Children.Clear();
            int per = cols * rows;
            pageCount = Math.Max(1, (display.Count + per - 1) / per);
            double side = 36;
            double cellW = (pageW - 2 * side) / cols, cellH = pageH / rows;
            double icon = Math.Round(Math.Min(76 * iconFactor, Math.Min(cellW, cellH) * 0.64));
            for (int p = 0; p < pageCount; p++)
            {
                var grid = new UniformGrid { Columns = cols, Rows = rows, Width = pageW - 2 * side, Height = pageH };
                foreach (var a in display.Skip(p * per).Take(per)) grid.Children.Add(a.IsFolder ? FolderTile(a, icon, cellW) : Tile(a, icon, cellW));
                // a página vira uma imagem na GPU enquanto desliza: animação lisa mesmo com dezenas de ícones
                var holder = new Border { Width = pageW, Height = pageH, Padding = new Thickness(side, 0, side, 0), Child = grid, CacheMode = new BitmapCache(1.0) };
                strip.Children.Add(holder);
            }
        }

        FrameworkElement Tile(AppEntry a, double icon, double cellW)
        {
            var img = new Image { Source = a.Icon, Width = icon, Height = icon, HorizontalAlignment = HorizontalAlignment.Center };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            a.IconChanged = () => img.Source = a.Icon;
            var txt = new TextBlock
            {
                Text = a.Name, Foreground = Brushes.White, FontSize = 12 * Math.Max(1, iconFactor * 0.8), TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = cellW - 12, Margin = new Thickness(0, 6, 0, 0)
            };
            var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Background = Brushes.Transparent };
            st.Children.Add(img); st.Children.Add(txt);
            var press = new ScaleTransform(1, 1);
            img.RenderTransform = press; img.RenderTransformOrigin = new Point(0.5, 0.5);
            st.MouseLeftButtonDown += delegate { Animate(press, 0.9, 90); ArmReorder(a); };
            st.MouseLeave += delegate { Animate(press, 1, 140); };
            st.MouseLeftButtonUp += (s, e) =>
            {
                Animate(press, 1, 140);
                holdTimer.Stop();
                if (!dragged) { e.Handled = true; mouseDownOnPages = false; Launch(a); }
            };
            st.MouseRightButtonUp += (s, e) => { e.Handled = true; ShowTileMenu(a); };
            return st;
        }

        // ───────────────────────── pastas ─────────────────────────
        static List<AppEntry> Grouped(List<AppEntry> list)
        {
            var loose = new List<AppEntry>();
            var folders = new Dictionary<string, AppEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in list)
            {
                string f = LaunchFolders.FolderOf(a);
                if (f == null) { loose.Add(a); continue; }
                AppEntry fe;
                if (!folders.TryGetValue(f, out fe)) { fe = new AppEntry { IsFolder = true, Name = f, Id = "pasta:" + f, Children = new List<AppEntry>() }; folders[f] = fe; }
                fe.Children.Add(a);
            }
            loose.AddRange(folders.Values.OrderBy(x => x.Name == "Outros" ? 1 : 0).ThenBy(x => x.Name));
            return loose;
        }

        FrameworkElement FolderTile(AppEntry f, double icon, double cellW)
        {
            var mini = new UniformGrid { Columns = 3, Rows = 3, Margin = new Thickness(icon * 0.1) };
            foreach (var c in f.Children.Take(9))
            {
                var img = new Image { Source = c.Icon, Margin = new Thickness(icon * 0.025) };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                var child = c;
                child.IconChanged = () => img.Source = child.Icon;
                mini.Children.Add(img);
            }
            var box = new Border
            {
                Width = icon, Height = icon, CornerRadius = new CornerRadius(icon * 0.24), Child = mini,
                Background = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), BorderThickness = new Thickness(1)
            };
            var txt = new TextBlock { Text = f.Name, Foreground = Brushes.White, FontSize = 12 * Math.Max(1, iconFactor * 0.8), TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = cellW - 12, Margin = new Thickness(0, 6, 0, 0) };
            var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Background = Brushes.Transparent };
            st.Children.Add(box); st.Children.Add(txt);
            var press = new ScaleTransform(1, 1);
            box.RenderTransform = press; box.RenderTransformOrigin = new Point(0.5, 0.5);
            st.MouseLeftButtonDown += delegate { Animate(press, 0.9, 90); ArmReorder(f); };
            st.MouseLeave += delegate { Animate(press, 1, 140); };
            st.MouseLeftButtonUp += (s, e) => { Animate(press, 1, 140); holdTimer.Stop(); if (!dragged) { e.Handled = true; mouseDownOnPages = false; OpenFolder(f); } };
            st.MouseRightButtonUp += (s, e) =>
            {
                e.Handled = true;
                if (f.Id.StartsWith("cat:")) return;   // categorias são automáticas
                var cm = Theme.NewMenu();
                var ren = new MenuItem { Header = "Renomear pasta…" };
                ren.Click += delegate
                {
                    modal = true;
                    string n = InputBox.Ask(this, "Renomear pasta", "Nome da pasta:", f.Name);
                    modal = false; Activate();
                    if (string.IsNullOrWhiteSpace(n) || n.Trim() == f.Name) return;
                    RenameInOrder(f.Id, "pasta:" + n.Trim());
                    foreach (var c in f.Children) LaunchFolders.Set(c, n);
                    Refill();
                };
                var undo = new MenuItem { Header = "Desfazer pasta" };
                undo.Click += delegate { foreach (var c in f.Children) LaunchFolders.Set(c, null); Refill(); };
                cm.Items.Add(ren); cm.Items.Add(undo);
                cm.Placement = PlacementMode.MousePoint; cm.IsOpen = true;
            };
            return st;
        }

        // ───────────────────────── arrastar para reorganizar ─────────────────────────
        // Clicar e segurar um ícone "solta" ele: arraste para outro lugar, para a borda (troca de página),
        // em cima de outro app (cria uma pasta) ou em cima de uma pasta (entra nela).
        DispatcherTimer holdTimer;
        AppEntry armed, moving;
        Image ghost;
        Canvas dragLayer;
        DateTime lastFlip;

        void SetupReorder()
        {
            holdTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) };
            holdTimer.Tick += delegate
            {
                holdTimer.Stop();
                if (armed == null || dragged || Mouse.LeftButton != MouseButtonState.Pressed || folderOverlay != null || search.Text.Trim().Length > 0) return;
                BeginReorder(armed);
            };
            dragLayer = new Canvas { IsHitTestVisible = false };
            Grid.SetRowSpan(dragLayer, 3);
            Panel.SetZIndex(dragLayer, 50);
            layer.Children.Add(dragLayer);
            MouseMove += (s, e) =>
            {
                if (moving == null) return;
                var p = e.GetPosition(layer);
                Canvas.SetLeft(ghost, p.X - ghost.Width / 2); Canvas.SetTop(ghost, p.Y - ghost.Height / 2);
                if ((DateTime.Now - lastFlip).TotalMilliseconds > 750)
                {
                    if (p.X < 30 && page > 0) { lastFlip = DateTime.Now; GoTo(page - 1); }
                    else if (p.X > Width - 30 && page < pageCount - 1) { lastFlip = DateTime.Now; GoTo(page + 1); }
                }
            };
            PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (moving == null) return;
                e.Handled = true;
                EndReorder(e.GetPosition(pagesHost));
            };
            LostMouseCapture += delegate { if (moving != null) CancelReorder(); };
        }

        void ArmReorder(AppEntry a) { if (Categories) return; armed = a; holdTimer.Stop(); holdTimer.Start(); }

        void BeginReorder(AppEntry a)
        {
            moving = a; dragged = true; mouseDownOnPages = false;
            double size = Math.Round(Math.Min(76 * iconFactor, Math.Min((pageW - 72) / cols, pageH / rows) * 0.64)) * 1.12;
            ImageSource src = a.IsFolder ? (a.Children.Count > 0 ? a.Children[0].Icon : null) : a.Icon;
            ghost = new Image { Source = src, Width = size, Height = size, Opacity = 0.85 };
            RenderOptions.SetBitmapScalingMode(ghost, BitmapScalingMode.HighQuality);
            var p = Mouse.GetPosition(layer);
            Canvas.SetLeft(ghost, p.X - size / 2); Canvas.SetTop(ghost, p.Y - size / 2);
            dragLayer.Children.Add(ghost);
            CaptureMouse();
        }

        void CancelReorder()
        {
            moving = null; dragged = false; armed = null;
            dragLayer.Children.Clear();
            if (IsMouseCaptured) ReleaseMouseCapture();
        }

        void EndReorder(Point p)
        {
            var a = moving;
            CancelReorder();
            const double side = 36;
            int per = cols * rows;
            double cellW = (pageW - 2 * side) / cols, cellH = pageH / rows;
            double cx = (p.X - side) / cellW;
            int col = Math.Max(0, Math.Min(cols - 1, (int)Math.Floor(cx)));
            int row = Math.Max(0, Math.Min(rows - 1, (int)Math.Floor(p.Y / cellH)));
            double frac = Math.Max(0, Math.Min(1, cx - col));
            int idx = page * per + row * cols + col;
            var ids = display.Select(x => x.Id).ToList();
            int keepPage = page;
            if (idx >= display.Count)
            {
                ids.Remove(a.Id); ids.Add(a.Id);
            }
            else
            {
                var target = display[idx];
                if (target == a) return;
                bool center = frac > 0.27 && frac < 0.73;
                if (center && !a.IsFolder && target.IsFolder) { LaunchFolders.Set(a, target.Name); ids.Remove(a.Id); }
                else if (center && !a.IsFolder && !target.IsFolder)
                {
                    // soltar um app em cima de outro cria uma pasta com os dois (dá para renomear pelo botão direito)
                    string name = "Nova pasta";
                    for (int n = 2; display.Any(x => x.IsFolder && x.Name == name); n++) name = "Nova pasta " + n;
                    LaunchFolders.Set(a, name); LaunchFolders.Set(target, name);
                    ids.Remove(a.Id);
                    ids[ids.IndexOf(target.Id)] = "pasta:" + name;
                }
                else
                {
                    ids.Remove(a.Id);
                    int at = ids.IndexOf(target.Id) + (frac >= 0.5 ? 1 : 0);
                    ids.Insert(Math.Max(0, Math.Min(ids.Count, at)), a.Id);
                }
            }
            LaunchOrder.Save(ids);
            Refill(keepPage);
        }

        void RenameInOrder(string oldId, string newId)
        {
            var ids = display.Select(x => x.Id == oldId ? newId : x.Id).ToList();
            LaunchOrder.Save(ids);
        }

        /// <summary>Refaz a grade mantendo a página atual.</summary>
        void Refill(int keepPage = -1)
        {
            if (keepPage < 0) keepPage = page;
            CloseFolder();
            Filter();
            page = Math.Max(0, Math.Min(pageCount - 1, keepPage));
            stripX.X = -page * pageW;
            UpdateDots();
        }

        // ───────────────────────── desinstalar ─────────────────────────
        void Uninstall(AppEntry a)
        {
            string id = a.Id;
            int bang = id.IndexOf('!');
            string family = bang > 0 ? id.Substring(0, bang) : "";
            // apps da Microsoft Store: remove direto (com confirmação). Os demais: abre a tela do Windows.
            if (System.Text.RegularExpressions.Regex.IsMatch(family, @"^[A-Za-z0-9\.\-]+_[a-z0-9]{13}$"))
            {
                modal = true;
                var r = MessageBox.Show(this, "Desinstalar \"" + a.Name + "\"?\n\nO app e os dados dele serão removidos da sua conta do Windows.", "Xerife Dock", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                modal = false; Activate();
                if (r != MessageBoxResult.Yes) return;
                try
                {
                    var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -WindowStyle Hidden -Command \"Get-AppxPackage | Where-Object { $_.PackageFamilyName -eq '" + family + "' } | Remove-AppxPackage\"") { CreateNoWindow = true, UseShellExecute = false };
                    var proc = Process.Start(psi);
                    status.Text = "Desinstalando " + a.Name + "…";
                    System.Threading.ThreadPool.QueueUserWorkItem(delegate
                    {
                        proc.WaitForExit(120000);
                        Dispatcher.BeginInvoke(new Action(() => { AppCatalog.Invalidate(); AppCatalog.Get(Dispatcher, list => { apps = list; if (IsVisible) Refill(); }); status.Text = ""; }));
                    });
                }
                catch (Exception ex) { MessageBox.Show(ex.Message, "Xerife Dock"); }
                return;
            }
            try { Process.Start(new ProcessStartInfo("ms-settings:appsfeatures") { UseShellExecute = true }); } catch { }
            Dismiss();
        }

        /// <summary>Abre a pasta por cima da grade, com fundo escurecido (como no Mac).</summary>
        void OpenFolder(AppEntry f)
        {
            CloseFolder();
            double icon = Math.Round(Math.Min(76, pageH / rows * 0.64)), cellW = Math.Max(110, (pageW - 72) / cols);
            var wrap = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var a in f.Children)
            {
                var t = Tile(a, icon, cellW);
                ((FrameworkElement)t).Width = cellW; ((FrameworkElement)t).Height = pageH / rows;
                wrap.Children.Add(t);
            }
            var title = new TextBlock { Text = f.Name, Foreground = Brushes.White, FontSize = 22, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 10) };
            var inner = new DockPanel();
            DockPanel.SetDock(title, Dock.Top);
            inner.Children.Add(title);
            inner.Children.Add(new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var panel = new Border
            {
                Width = pageW * 0.78, Height = (Height - 40) * 0.78, CornerRadius = new CornerRadius(26), Padding = new Thickness(16),
                Background = new SolidColorBrush(Color.FromArgb(150, 40, 40, 46)), Child = inner,
                RenderTransform = new ScaleTransform(0.85, 0.85), RenderTransformOrigin = new Point(0.5, 0.5)
            };
            panel.MouseLeftButtonUp += (s, e) => e.Handled = true;
            folderOverlay = new Grid { Background = new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)), Opacity = 0 };
            Grid.SetRowSpan(folderOverlay, 3);
            folderOverlay.Children.Add(panel);
            folderOverlay.MouseLeftButtonUp += delegate { CloseFolder(); };
            layer.Children.Add(folderOverlay);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            folderOverlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            var z = new DoubleAnimation(0.85, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 } };
            ((ScaleTransform)panel.RenderTransform).BeginAnimation(ScaleTransform.ScaleXProperty, z);
            ((ScaleTransform)panel.RenderTransform).BeginAnimation(ScaleTransform.ScaleYProperty, z);
        }

        void CloseFolder()
        {
            if (folderOverlay == null) return;
            var ov = folderOverlay; folderOverlay = null;
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(130));
            fade.Completed += delegate { layer.Children.Remove(ov); };
            ov.BeginAnimation(OpacityProperty, fade);
        }

        void ShowFolderMenu(AppEntry a)
        {
            var cm = Theme.NewMenu();
            var names = apps.Select(x => LaunchFolders.FolderOf(x)).Where(x => x != null).Distinct().OrderBy(x => x).ToList();
            foreach (var n in names)
            {
                string folder = n;
                var mi = new MenuItem { Header = folder, IsChecked = LaunchFolders.FolderOf(a) == folder };
                mi.Click += delegate { LaunchFolders.Set(a, folder); CloseFolder(); Filter(); };
                cm.Items.Add(mi);
            }
            if (names.Count > 0) cm.Items.Add(new Separator());
            var create = new MenuItem { Header = "Nova pasta…" };
            create.Click += delegate
            {
                modal = true;
                string n = InputBox.Ask(this, "Nova pasta", "Nome da pasta:", "Minha pasta");
                modal = false; Activate();
                if (!string.IsNullOrWhiteSpace(n)) { LaunchFolders.Set(a, n); CloseFolder(); Filter(); }
            };
            cm.Items.Add(create);
            cm.Placement = PlacementMode.MousePoint;
            cm.IsOpen = true;
        }

        static void Animate(ScaleTransform t, double to, int ms)
        {
            var an = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            t.BeginAnimation(ScaleTransform.ScaleXProperty, an);
            t.BeginAnimation(ScaleTransform.ScaleYProperty, an);
        }

        void ShowTileMenu(AppEntry a)
        {
            var cm = Theme.NewMenu();
            var open = new MenuItem { Header = "Abrir" }; open.Click += delegate { Launch(a); };
            var keep = new MenuItem { Header = "Manter no Dock" }; keep.Click += delegate { if (pin != null) pin(a.Name, a.Target); };
            cm.Items.Add(open); cm.Items.Add(keep);
            cm.Items.Add(new Separator());
            var move = new MenuItem { Header = "Mover para pasta…" }; move.Click += delegate { Dispatcher.BeginInvoke(new Action(() => ShowFolderMenu(a))); };
            cm.Items.Add(move);
            if (LaunchFolders.FolderOf(a) != null)
            {
                var rem = new MenuItem { Header = "Tirar da pasta" }; rem.Click += delegate { LaunchFolders.Set(a, null); CloseFolder(); Filter(); };
                cm.Items.Add(rem);
            }
            cm.Items.Add(new Separator());
            bool store = a.Id.IndexOf('!') > 0 && a.Id.IndexOf('_') > 0 && a.Id.IndexOf('\\') < 0;
            var un = new MenuItem { Header = store ? "Desinstalar…" : "Desinstalar… (abre os Aplicativos do Windows)" };
            un.Click += delegate { Dispatcher.BeginInvoke(new Action(() => Uninstall(a))); };
            cm.Items.Add(un);
            cm.Placement = PlacementMode.MousePoint;
            cm.IsOpen = true;
        }

        void GoTo(int p)
        {
            p = Math.Max(0, Math.Min(pageCount - 1, p));
            page = p;
            var an = new DoubleAnimation(-p * pageW, TimeSpan.FromMilliseconds(480)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } };
            stripX.BeginAnimation(TranslateTransform.XProperty, an);
            UpdateDots();
        }

        void UpdateDots()
        {
            dots.Children.Clear();
            if (pageCount < 2) return;
            for (int i = 0; i < pageCount; i++)
            {
                int idx = i;
                var d = new Ellipse { Width = 7, Height = 7, Margin = new Thickness(5), Fill = Brushes.White, Opacity = i == page ? 0.95 : 0.32, Cursor = Cursors.Hand };
                d.MouseLeftButtonUp += (s, e) => { e.Handled = true; GoTo(idx); };
                dots.Children.Add(d);
            }
        }

        void Launch(AppEntry a)
        {
            try { Process.Start("explorer.exe", a.Target); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Xerife Dock"); }
            Dismiss();
        }
    }
}
