using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace XerifeDock
{
    /// <summary>Caixinha simples para digitar um texto (ex.: nome de pasta).</summary>
    public static class InputBox
    {
        public static string Ask(Window owner, string title, string prompt, string initial)
        {
            bool light = Theme.Light;
            Brush fg = light ? Brushes.Black : Brushes.White;
            var w = new Window
            {
                Title = title, Width = 340, SizeToContent = SizeToContent.Height, WindowStyle = WindowStyle.ToolWindow,
                ResizeMode = ResizeMode.NoResize, Topmost = true, ShowInTaskbar = false,
                WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                Background = new SolidColorBrush(light ? Color.FromRgb(246, 246, 248) : Color.FromRgb(38, 38, 42)),
                FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI")
            };
            if (owner != null && owner.IsVisible) w.Owner = owner;
            var box = new TextBox { Text = initial ?? "", Margin = new Thickness(0, 8, 0, 12), Padding = new Thickness(6, 4, 6, 4), FontSize = 14 };
            var ok = new Button { Content = "OK", IsDefault = true, Width = 90, Padding = new Thickness(0, 4, 0, 4), HorizontalAlignment = HorizontalAlignment.Right };
            string result = null;
            ok.Click += delegate { result = box.Text; w.DialogResult = true; };
            var stack = new StackPanel { Margin = new Thickness(16) };
            stack.Children.Add(new TextBlock { Text = prompt, Foreground = fg });
            stack.Children.Add(box);
            stack.Children.Add(ok);
            w.Content = stack;
            w.Loaded += delegate { box.Focus(); box.SelectAll(); };
            w.KeyDown += (s, e) => { if (e.Key == Key.Escape) w.DialogResult = false; };
            return w.ShowDialog() == true ? result : null;
        }
    }
}
