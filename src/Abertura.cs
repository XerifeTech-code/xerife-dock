using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace XerifeDock
{
    /// <summary>
    /// Abrir um app pelo Dock (1.4): um "fantasma" de vidro cresce do ícone até o lugar da janela nova
    /// e some, como no macOS. Não mexe na janela do outro programa: é só uma camada por cima, que não pega clique.
    /// </summary>
    public static class OpenZoom
    {
        public static void Play(RECT icon, RECT win)
        {
            try
            {
                if (win.Right - win.Left < 80 || win.Bottom - win.Top < 60) return;
                RECT work; RECT pm = Native.PrimaryMonitor(out work);
                double dpi = (pm.Right - pm.Left) / SystemParameters.PrimaryScreenWidth;
                if (dpi <= 0) dpi = 1;
                int L = Math.Min(icon.Left, win.Left), T = Math.Min(icon.Top, win.Top), R = Math.Max(icon.Right, win.Right), B = Math.Max(icon.Bottom, win.Bottom);
                bool light = Theme.Light;
                var box = new Border
                {
                    CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1.2),
                    BorderBrush = new SolidColorBrush(light ? Color.FromArgb(150, 255, 255, 255) : Color.FromArgb(120, 255, 255, 255)),
                    Background = new LinearGradientBrush(Color.FromArgb(light ? (byte)120 : (byte)90, 255, 255, 255), Color.FromArgb(light ? (byte)60 : (byte)40, Theme.Accent.R, Theme.Accent.G, Theme.Accent.B), 90),
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                    Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 30, ShadowDepth = 6, Opacity = 0.25 }
                };
                var canvas = new Grid(); canvas.Children.Add(box);
                var w = new Window
                {
                    WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = true, ShowActivated = false,
                    ResizeMode = ResizeMode.NoResize, Left = L / dpi, Top = T / dpi, Width = (R - L) / dpi, Height = (B - T) / dpi, Content = canvas, Title = "Xerife Dock (abrir)", IsHitTestVisible = false
                };
                w.SourceInitialized += delegate { Native.AddExStyle(new WindowInteropHelper(w).Handle, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | 0x20 /*TRANSPARENT*/); };
                var clock = System.Diagnostics.Stopwatch.StartNew();
                const double dur = 0.34;
                EventHandler tick = null;
                Action place = () =>
                {
                    double t = Math.Min(1, clock.Elapsed.TotalSeconds / dur);
                    double e = 1 - Math.Pow(1 - t, 3);   // sai rápido do ícone e assenta devagar
                    double l = icon.Left + (win.Left - icon.Left) * e, tp = icon.Top + (win.Top - icon.Top) * e;
                    double r = icon.Right + (win.Right - icon.Right) * e, b = icon.Bottom + (win.Bottom - icon.Bottom) * e;
                    box.Margin = new Thickness((l - L) / dpi, (tp - T) / dpi, 0, 0);
                    box.Width = Math.Max(4, (r - l) / dpi); box.Height = Math.Max(4, (b - tp) / dpi);
                    box.Opacity = t < 0.6 ? 1 : 1 - (t - 0.6) / 0.4;
                    if (t >= 1) { CompositionTarget.Rendering -= tick; w.Close(); }
                };
                tick = delegate { place(); };
                place();
                w.Show();
                CompositionTarget.Rendering += tick;
            }
            catch (Exception ex) { Program.Log("Abrir do ícone: " + ex.Message); }
        }
    }
}