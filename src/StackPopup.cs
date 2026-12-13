using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace XerifeDock
{
    /// <summary>Coisas comuns das pilhas: lista ordenada da pasta e o menu de cada arquivo (com Compartilhar).</summary>
    public static class StackItems
    {
        public static string[] Entries(string path, string sort, int max)
        {
            try
            {
                var l = Directory.EnumerateFileSystemEntries(path)
                    .Where(f => { try { return (File.GetAttributes(f) & (FileAttributes.Hidden | FileAttributes.System)) == 0 && !Path.GetFileName(f).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase); } catch { return false; } });
                if (sort == "nome") l = l.OrderBy(f => Path.GetFileName(f), StringComparer.CurrentCultureIgnoreCase);
                else if (sort == "tipo") l = l.OrderBy(f => Directory.Exists(f) ? "" : Path.GetExtension(f).ToLowerInvariant()).ThenBy(f => Path.GetFileName(f), StringComparer.CurrentCultureIgnoreCase);
                else l = l.OrderByDescending(f => { try { return File.GetLastWriteTime(f); } catch { return DateTime.MinValue; } });
                return l.Take(max).ToArray();
            }
            catch { return new string[0]; }
        }

        public static void Open(string p)
        {
            try
            {
                if (Directory.Exists(p) && Theme.St != null && Theme.St.OwnFinder) { Finder.Open(p); return; }
                Process.Start(new ProcessStartInfo(p) { UseShellExecute = true });
            }
            catch { }
        }

        /// <summary>Menu do botão direito num arquivo da pilha. "before" fecha a pilha antes da ação.</summary>
        public static ContextMenu Menu(string file, Action before)
        {
            var cm = Theme.NewMenu();
            Action<string, Action> add = (t, a) => { var mi = new MenuItem { Header = t }; mi.Click += delegate { if (before != null) before(); a(); }; cm.Items.Add(mi); };
            add("Abrir", () => Open(file));
            add("Mostrar na pasta", () => Process.Start("explorer.exe", "/select,\"" + file + "\""));
            if (File.Exists(file)) add("Compartilhar…", () => ShareSheet.File(file));
            add("Copiar", () =>
            {
                try { var sc = new System.Collections.Specialized.StringCollection(); sc.Add(file); Clipboard.SetFileDropList(sc); } catch { }
            });
            cm.Items.Add(new Separator());
            add("Mover para a Lixeira", () => Native.Recycle(new[] { file }));
            return cm;
        }
    }

    /// <summary>"Pilha" de pasta (ex.: Downloads) em grade ou lista, aberta a partir do dock.</summary>
    public class StackPopup : GlassPopup
    {
        string folder;
        bool menuOpen;

        public StackPopup() : base("Pilha") { SizeToContent = SizeToContent.WidthAndHeight; Deactivated += delegate { }; }

        /// <param name="anchor">retângulo do ícone em DIPs</param>
        /// <param name="edge">0 baixo, 1 esquerda, 2 direita</param>
        /// <param name="mode">grade | lista</param>
        public void ShowFor(string title, string path, Rect anchor, int edge, string mode, string sort)
        {
            folder = path;
            var stack = new StackPanel { Margin = new Thickness(14, 12, 14, 10) };
            stack.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 14, Foreground = Fg, Margin = new Thickness(4, 0, 0, 10) });

            var entries = StackItems.Entries(path, sort, mode == "lista" ? 20 : 16);
            if (entries.Length == 0)
                stack.Children.Add(new TextBlock { Text = "Pasta vazia", Foreground = Sub, Margin = new Thickness(4, 8, 4, 12) });
            else if (mode == "lista")
            {
                var list = new StackPanel { Width = 300 };
                foreach (var f in entries)
                {
                    string file = f;
                    var img = new Image { Width = 20, Height = 20, Source = IconLoader.Load(file, 40), Margin = new Thickness(0, 0, 9, 0) };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    var row = new DockPanel { Margin = new Thickness(6, 4, 6, 4) };
                    if (Directory.Exists(file)) { var arrow = new TextBlock { Text = "›", Foreground = Sub, Margin = new Thickness(6, 0, 0, 0) }; DockPanel.SetDock(arrow, Dock.Right); row.Children.Add(arrow); }
                    DockPanel.SetDock(img, Dock.Left); row.Children.Add(img);
                    row.Children.Add(new TextBlock { Text = Path.GetFileName(file), Foreground = Fg, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                    list.Children.Add(Wire(Clickable(row, () => { StackItems.Open(file); Dismiss(); }, 6), file));
                }
                stack.Children.Add(new ScrollViewer { Content = list, MaxHeight = 440, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            }
            else
            {
                var grid = new UniformGrid { Columns = Math.Min(4, entries.Length) };
                foreach (var f in entries)
                {
                    string file = f;
                    var img = new Image { Width = 48, Height = 48, Source = IconLoader.Load(file, 96) };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    var name = new TextBlock
                    {
                        Text = Path.GetFileName(file), Foreground = Fg, FontSize = 11.5, TextAlignment = TextAlignment.Center,
                        TextWrapping = TextWrapping.Wrap, MaxHeight = 32, TextTrimming = TextTrimming.CharacterEllipsis, Width = 92, Margin = new Thickness(0, 4, 0, 0)
                    };
                    var cell = new StackPanel { Margin = new Thickness(6), Width = 96 };
                    cell.Children.Add(img); cell.Children.Add(name);
                    grid.Children.Add(Wire(Clickable(cell, () => { StackItems.Open(file); Dismiss(); }), file));
                }
                stack.Children.Add(grid);
            }

            var footer = new TextBlock { Text = "Abrir na pasta  ›", Foreground = Sub, Margin = new Thickness(8, 6, 8, 6) };
            stack.Children.Add(Clickable(footer, () => { StackItems.Open(folder); Dismiss(); }, 6));
            Root.Children.Clear();
            Root.Children.Add(stack);

            // tamanho primeiro, depois posição junto ao ícone
            Root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var sz = Root.DesiredSize;
            Point origin;
            if (edge == 1) { Left = anchor.Right + 12; Top = anchor.Top + anchor.Height / 2 - sz.Height / 2; origin = new Point(0, 0.5); }
            else if (edge == 2) { Left = anchor.Left - sz.Width - 12; Top = anchor.Top + anchor.Height / 2 - sz.Height / 2; origin = new Point(1, 0.5); }
            else { Left = anchor.Left + anchor.Width / 2 - sz.Width / 2; Top = anchor.Top - sz.Height - 14; origin = new Point(0.5, 1); }
            Left = Math.Max(SystemParameters.VirtualScreenLeft + 4, Left);
            Top = Math.Max(SystemParameters.VirtualScreenTop + 34, Top);
            Present(origin);
        }

        /// <summary>Botão direito: menu do arquivo (Abrir, Compartilhar…). Arrastar: leva o arquivo para outro lugar.</summary>
        FrameworkElement Wire(FrameworkElement el, string file)
        {
            el.ToolTip = Path.GetFileName(file);
            el.MouseRightButtonUp += (s, e) =>
            {
                e.Handled = true;
                var cm = StackItems.Menu(file, Dismiss);
                cm.Placement = PlacementMode.MousePoint;
                cm.IsOpen = true;
            };
            Point start = new Point(); bool down = false;
            el.PreviewMouseLeftButtonDown += (s, e) => { start = e.GetPosition(this); down = true; };
            el.PreviewMouseLeftButtonUp += delegate { down = false; };
            el.MouseMove += (s, e) =>
            {
                if (!down || e.LeftButton != MouseButtonState.Pressed) return;
                var p = e.GetPosition(this);
                if (Math.Abs(p.X - start.X) < 6 && Math.Abs(p.Y - start.Y) < 6) return;
                down = false;
                try { DragDrop.DoDragDrop(el, new DataObject(DataFormats.FileDrop, new[] { file }), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); } catch { }
                Dismiss();
            };
            return el;
        }
    }

    /// <summary>
    /// Pilha em leque (como no macOS): os arquivos sobem do ícone em arco, o mais novo embaixo,
    /// cada um com o nome numa etiqueta. Sem painel de fundo. Clique fora ou Esc fecha.
    /// </summary>
    public class StackFan : Window
    {
        readonly Canvas canvas = new Canvas();
        bool closing, menuOpen;
        public const int MaxItems = 10;

        public StackFan()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
            Title = "Pilha"; FontFamily = Theme.UiFont; Content = canvas;
            SourceInitialized += delegate { Native.AddExStyle(new WindowInteropHelper(this).Handle, Native.WS_EX_TOOLWINDOW); };
            Deactivated += delegate { if (!menuOpen) Dismiss(); };
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Dismiss(); };
            canvas.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));   // pega o clique no vazio
            canvas.MouseLeftButtonUp += (s, e) => { if (e.OriginalSource == canvas) Dismiss(); };
        }

        public void ShowFor(string path, Rect anchor, string sort)
        {
            canvas.Children.Clear();
            var files = StackItems.Entries(path, sort, MaxItems);
            const double step = 58, icon = 52;
            int n = files.Length + 1;   // +1 = "Abrir na pasta"
            double W = 560, H = n * step + 40;
            double ax = 330;                         // centro do ícone dentro da janela (o arco curva para a direita)
            Width = W; Height = H;
            Left = anchor.Left + anchor.Width / 2 - ax;
            Top = anchor.Top - H - 4;
            Top = Math.Max(SystemParameters.VirtualScreenTop + 30, Top);
            bool light = Theme.Light;
            for (int i = 0; i < n; i++)
            {
                bool more = i == files.Length;
                string file = more ? path : files[i];
                // arco: sobe e curva para a direita, cada vez mais inclinado
                double t = (double)(i + 1) / Math.Max(n, 6);
                double cx = ax + 70 * t * t * 1.6, cy = H - (i + 1) * step + 8;
                double angle = 14 * t * t;
                var item = new StackPanel { Orientation = Orientation.Horizontal };
                var label = new Border
                {
                    CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 3, 9, 4), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 250,
                    Background = new SolidColorBrush(light ? Color.FromArgb(225, 255, 255, 255) : Color.FromArgb(215, 36, 36, 40)),
                    Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 10, ShadowDepth = 1, Opacity = 0.25 },
                    Child = new TextBlock { Text = more ? "Abrir na pasta" : Path.GetFileName(file), FontSize = 12.5, Foreground = new SolidColorBrush(light ? Color.FromArgb(235, 0, 0, 0) : Colors.White), TextTrimming = TextTrimming.CharacterEllipsis }
                };
                FrameworkElement pic;
                if (more)
                    pic = new Border { Width = icon * 0.78, Height = icon * 0.78, Margin = new Thickness(icon * 0.11), CornerRadius = new CornerRadius(icon), Background = new SolidColorBrush(Color.FromArgb(200, 120, 120, 128)),
                        Child = new TextBlock { Text = "→", Foreground = Brushes.White, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -3, 0, 0) } };
                else
                {
                    var img = new Image { Width = icon, Height = icon, Source = IconLoader.Load(file, 128), Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 8, ShadowDepth = 2, Opacity = 0.3 } };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    pic = img;
                }
                item.Children.Add(label); item.Children.Add(pic);
                item.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double iw = item.DesiredSize.Width, ih = item.DesiredSize.Height;
                Canvas.SetLeft(item, cx + icon / 2 - iw); Canvas.SetTop(item, cy - ih / 2);
                // gira em volta do centro do ícone (lado direito do item)
                var rot = new RotateTransform(angle, iw - icon / 2, ih / 2);
                var move = new TranslateTransform();
                var scale = new ScaleTransform(1, 1, iw - icon / 2, ih / 2);
                var tg = new TransformGroup(); tg.Children.Add(scale); tg.Children.Add(rot); tg.Children.Add(move);
                item.RenderTransform = tg;
                item.Cursor = Cursors.Hand;
                item.Background = Brushes.Transparent;
                item.MouseEnter += delegate { scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.08, TimeSpan.FromMilliseconds(120))); scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.08, TimeSpan.FromMilliseconds(120))); };
                item.MouseLeave += delegate { scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(120))); scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(120))); };
                item.MouseLeftButtonUp += (s, e) => { e.Handled = true; Dismiss(); StackItems.Open(file); };
                if (!more)
                    item.MouseRightButtonUp += (s, e) =>
                    {
                        e.Handled = true;
                        menuOpen = true;
                        var cm = StackItems.Menu(file, Dismiss);
                        cm.Closed += delegate { menuOpen = false; };
                        cm.Placement = PlacementMode.MousePoint; cm.IsOpen = true;
                    };
                // entrada: cada item sai do ícone, um logo depois do outro, com mola
                double fromX = ax - (cx), fromY = H - cy + 10;
                var dur = TimeSpan.FromMilliseconds(380);
                var delay = TimeSpan.FromMilliseconds(18 * i);
                move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(fromX, 0, dur) { BeginTime = delay, EasingFunction = Spring.Out(0.14) });
                move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(fromY, 0, dur) { BeginTime = delay, EasingFunction = Spring.Out(0.14) });
                item.Opacity = 0;
                item.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)) { BeginTime = delay });
                canvas.Children.Add(item);
            }
            closing = false;
            Show(); Activate();
            var h = new WindowInteropHelper(this).Handle;
            if (h != IntPtr.Zero) Native.ForceForeground(h);
        }

        public void Dismiss()
        {
            if (closing || !IsVisible) return;
            closing = true;
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(120));
            fade.Completed += delegate { Hide(); canvas.Opacity = 1; canvas.BeginAnimation(OpacityProperty, null); closing = false; };
            canvas.BeginAnimation(OpacityProperty, fade);
        }
    }
}
