using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace XerifeDock
{
    /// <summary>"Pilha" de pasta (ex.: Downloads): grade com os arquivos mais recentes, aberta a partir do dock.</summary>
    public class StackPopup : GlassPopup
    {
        string folder;

        public StackPopup() : base("Pilha") { SizeToContent = SizeToContent.WidthAndHeight; }

        /// <param name="anchor">retângulo do ícone em DIPs</param>
        /// <param name="edge">0 baixo, 1 esquerda, 2 direita</param>
        public void ShowFor(string title, string path, Rect anchor, int edge)
        {
            folder = path;
            var stack = new StackPanel { Margin = new Thickness(14, 12, 14, 10) };
            stack.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 14, Foreground = Fg, Margin = new Thickness(4, 0, 0, 10) });

            var entries = new string[0];
            try
            {
                entries = Directory.EnumerateFileSystemEntries(path)
                    .Where(f => (File.GetAttributes(f) & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                    .OrderByDescending(f => File.GetLastWriteTime(f)).Take(16).ToArray();
            }
            catch { }

            if (entries.Length == 0)
                stack.Children.Add(new TextBlock { Text = "Pasta vazia", Foreground = Sub, Margin = new Thickness(4, 8, 4, 12) });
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
                    grid.Children.Add(Clickable(cell, () => { Open(file); Dismiss(); }));
                }
                stack.Children.Add(grid);
            }

            var footer = new TextBlock { Text = "Abrir no Explorador  ›", Foreground = Sub, Margin = new Thickness(8, 6, 8, 6) };
            stack.Children.Add(Clickable(footer, () => { Open(folder); Dismiss(); }, 6));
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

        static void Open(string p)
        {
            try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); } catch { }
        }
    }
}
