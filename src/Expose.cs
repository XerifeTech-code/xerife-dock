using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>Prévia ao vivo das janelas de um app (clicar e segurar o ícone no dock).</summary>
    public class Expose : GlassPopup
    {
        readonly List<IntPtr> thumbs = new List<IntPtr>();
        readonly List<KeyValuePair<FrameworkElement, IntPtr>> slots = new List<KeyValuePair<FrameworkElement, IntPtr>>();
        double dpi = 1;

        public Expose() : base("Janelas do app") { SizeToContent = SizeToContent.WidthAndHeight; }

        public void ShowFor(string appName, List<IntPtr> windows, Rect anchor, int edge, double scale)
        {
            dpi = scale;
            Clear();
            var stack = new StackPanel { Margin = new Thickness(16, 12, 16, 14) };
            if (edge < 0) stack.Children.Add(SpacesRow());   // Mission Control: as Mesas ficam no topo, como no macOS
            stack.Children.Add(new TextBlock { Text = appName, FontWeight = FontWeights.SemiBold, FontSize = 14, Foreground = Fg, Margin = new Thickness(4, 0, 0, 10) });
            if (windows.Count == 0) stack.Children.Add(new TextBlock { Text = "Nenhuma janela aberta nesta mesa.", Foreground = Sub, Margin = new Thickness(4, 6, 40, 10) });
            var wrap = new WrapPanel { MaxWidth = SystemParameters.PrimaryScreenWidth * 0.85 / Math.Max(1, UiScale) };
            foreach (var w in windows)
            {
                IntPtr hw = w;
                var box = new Border { Width = 260, Height = 168, CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(Color.FromArgb(30, 128, 128, 128)) };
                var title = new TextBlock { Text = Native.TitleOf(hw), Foreground = Fg, FontSize = 12, Width = 260, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 6, 0, 0), TextAlignment = TextAlignment.Center };
                var cell = new StackPanel { Margin = new Thickness(8) };
                cell.Children.Add(box); cell.Children.Add(title);
                wrap.Children.Add(Clickable(cell, () => { Dismiss(); Native.BringToFront(hw); }, 10));
                slots.Add(new KeyValuePair<FrameworkElement, IntPtr>(box, hw));
            }
            stack.Children.Add(wrap);
            Root.Children.Clear();
            Root.Children.Add(stack);
            Root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var sz = Root.DesiredSize;
            Point origin;
            if (edge < 0) { Left = anchor.Left + anchor.Width / 2 - sz.Width / 2; Top = anchor.Top + anchor.Height / 2 - sz.Height / 2; origin = new Point(0.5, 0.5); }
            else if (edge == 1) { Left = anchor.Right + 12; Top = anchor.Top + anchor.Height / 2 - sz.Height / 2; origin = new Point(0, 0.5); }
            else if (edge == 2) { Left = anchor.Left - sz.Width - 12; Top = anchor.Top + anchor.Height / 2 - sz.Height / 2; origin = new Point(1, 0.5); }
            else { Left = anchor.Left + anchor.Width / 2 - sz.Width / 2; Top = anchor.Top - sz.Height - 14; origin = new Point(0.5, 1); }
            Left = Math.Max(SystemParameters.VirtualScreenLeft + 4, Math.Min(SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - sz.Width - 4, Left));
            Top = Math.Max(SystemParameters.VirtualScreenTop + 34, Top);
            Present(origin);
            // as miniaturas do Windows entram depois que a animação de entrada termina (posições já estáveis)
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            t.Tick += delegate { t.Stop(); PlaceThumbs(); };
            t.Start();
        }

        /// <summary>Mesas (áreas de trabalho virtuais do Windows): clique troca, "+" cria, botão direito fecha a atual.</summary>
        FrameworkElement SpacesRow()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) };
            var desks = VirtualDesktops.Read();
            Func<string, bool, Action, Border> pill = (text, current, click) =>
            {
                var t = new TextBlock { Text = text, Foreground = current ? Brushes.White : Fg, FontSize = 12.5, FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(16, 6, 16, 7) };
                var normal = current ? (Brush)Theme.AccentBrush : new SolidColorBrush(Color.FromArgb(34, 128, 128, 128));
                var b = new Border { Child = t, CornerRadius = new CornerRadius(9), Margin = new Thickness(4, 0, 4, 0), Background = normal, Cursor = System.Windows.Input.Cursors.Hand };
                if (!current) { b.MouseEnter += delegate { b.Background = HoverBrush; }; b.MouseLeave += delegate { b.Background = normal; }; }
                b.MouseLeftButtonUp += (s, e) => { e.Handled = true; Dismiss(); After(200, click); };
                return b;
            };
            for (int i = 0; i < desks.Count; i++)
            {
                int idx = i;
                var b = pill(desks[i].Name, desks[i].Current, () => VirtualDesktops.SwitchTo(idx));
                if (desks[i].Current && desks.Count > 1)
                    b.MouseRightButtonUp += (s, e) =>
                    {
                        e.Handled = true;
                        var cm = Theme.NewMenu();
                        var mi = new MenuItem { Header = "Fechar esta mesa" };
                        mi.Click += delegate { Dismiss(); After(200, VirtualDesktops.CloseCurrent); };
                        cm.Items.Add(mi);
                        cm.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint; cm.IsOpen = true;
                    };
                row.Children.Add(b);
            }
            row.Children.Add(pill("+", false, VirtualDesktops.New));
            return row;
        }

        static void After(int ms, Action a)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += delegate { t.Stop(); a(); };
            t.Start();
        }

        void PlaceThumbs()
        {
            if (!IsVisible || Hwnd == IntPtr.Zero) return;
            foreach (var s in slots)
            {
                IntPtr th;
                if (Native.DwmRegisterThumbnail(Hwnd, s.Value, out th) != 0) continue;
                thumbs.Add(th);
                SIZE src; Native.DwmQueryThumbnailSourceSize(th, out src);
                var p = s.Key.TranslatePoint(new Point(0, 0), this);
                double bw = s.Key.ActualWidth * dpi * UiScale, bh = s.Key.ActualHeight * dpi * UiScale;
                double k = src.cx > 0 && src.cy > 0 ? Math.Min(bw / src.cx, bh / src.cy) : 1;
                double w = src.cx * k, h = src.cy * k;
                double x = p.X * dpi + (bw - w) / 2, y = p.Y * dpi + (bh - h) / 2;
                var props = new Native.DWM_THUMBNAIL_PROPERTIES
                {
                    dwFlags = 0x1 | 0x4 | 0x8 | 0x10,
                    rcDestination = new RECT { Left = (int)x, Top = (int)y, Right = (int)(x + w), Bottom = (int)(y + h) },
                    opacity = 255, fVisible = true, fSourceClientAreaOnly = false
                };
                Native.DwmUpdateThumbnailProperties(th, ref props);
            }
        }

        void Clear()
        {
            foreach (var t in thumbs) Native.DwmUnregisterThumbnail(t);
            thumbs.Clear(); slots.Clear();
        }

        protected override void OnClosingAnim() { Clear(); }
    }
}
