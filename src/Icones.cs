using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace XerifeDock
{
    /// <summary>Ícones vetoriais simples (16×16) no estilo dos símbolos do macOS.</summary>
    public static class Icones
    {
        static Path P(string data, Brush b, bool fill, double stroke = 1.6)
        {
            var p = new Path { Data = Geometry.Parse(data), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
            if (fill) p.Fill = b; else { p.Stroke = b; p.StrokeThickness = stroke; }
            return p;
        }

        static Canvas Box(double w = 16, double h = 16) { return new Canvas { Width = w, Height = h, SnapsToDevicePixels = true }; }

        public static FrameworkElement Windows(Brush b)
        {
            var c = Box(14, 14);
            c.Children.Add(P("M0,0 H6.4 V6.4 H0 Z M7.6,0 H14 V6.4 H7.6 Z M0,7.6 H6.4 V14 H0 Z M7.6,7.6 H14 V14 H7.6 Z", b, true));
            return c;
        }

        /// <summary>Wi-Fi com 0–3 barras acesas (bars &lt; 0 = desconectado).</summary>
        public static Canvas Wifi(Brush b, int bars)
        {
            var c = Box();
            string[] arcs = { "M5.3,10.2 A3.7,3.7 0 0 1 10.7,10.2", "M3.0,7.9 A6.9,6.9 0 0 1 13.0,7.9", "M0.8,5.6 A9.9,9.9 0 0 1 15.2,5.6" };
            for (int i = 0; i < 3; i++)
            {
                var a = P(arcs[i], b, false, 1.7);
                a.Opacity = bars > i ? 1 : 0.28;
                c.Children.Add(a);
            }
            var dot = P("M8,11.4 A1.35,1.35 0 1 1 7.99,11.4 Z", b, true);
            dot.Opacity = bars >= 0 ? 1 : 0.28;
            c.Children.Add(dot);
            return c;
        }

        public static Canvas Ethernet(Brush b)
        {
            var c = Box();
            c.Children.Add(P("M2.5,2.5 H13.5 V10 H2.5 Z M8,10 V13.5 M4,13.8 H12", b, false, 1.4));
            return c;
        }

        public static Canvas Speaker(Brush b, double level, bool mute)
        {
            var c = Box(18, 16);
            c.Children.Add(P("M1.5,5.8 H4.6 L8.6,2.4 V13.6 L4.6,10.2 H1.5 Z", b, true));
            if (mute || level <= 0.001)
            {
                c.Children.Add(P("M11.5,5.5 L16,10 M16,5.5 L11.5,10", b, false, 1.5));
                return c;
            }
            string[] waves = { "M10.9,5.9 A2.9,2.9 0 0 1 10.9,10.1", "M12.7,4.0 A5.6,5.6 0 0 1 12.7,12.0", "M14.6,2.1 A8.3,8.3 0 0 1 14.6,13.9" };
            int n = level < 0.34 ? 1 : level < 0.67 ? 2 : 3;
            for (int i = 0; i < 3; i++)
            {
                var w = P(waves[i], b, false, 1.5);
                w.Opacity = i < n ? 1 : 0.28;
                c.Children.Add(w);
            }
            return c;
        }

        public static Canvas Battery(Brush b, int percent, bool charging)
        {
            var c = Box(27, 13);
            var outline = new Rectangle { Width = 23, Height = 12, RadiusX = 3.5, RadiusY = 3.5, Stroke = b, StrokeThickness = 1, Opacity = 0.5 };
            Canvas.SetTop(outline, 0.5); c.Children.Add(outline);
            Brush fillBrush = charging ? new SolidColorBrush(Color.FromRgb(48, 209, 88))
                : percent <= 20 ? new SolidColorBrush(Color.FromRgb(255, 69, 58)) : b;
            var fill = new Rectangle { Width = Math.Max(1.5, 19 * percent / 100.0), Height = 8, RadiusX = 1.8, RadiusY = 1.8, Fill = fillBrush };
            Canvas.SetLeft(fill, 2); Canvas.SetTop(fill, 2.5); c.Children.Add(fill);
            var tip = new Rectangle { Width = 1.8, Height = 4.5, RadiusX = 0.9, RadiusY = 0.9, Fill = b, Opacity = 0.5 };
            Canvas.SetLeft(tip, 24); Canvas.SetTop(tip, 4.2); c.Children.Add(tip);
            if (charging)
            {
                var bolt = P("M12.8,1.2 L8.2,7.4 H11.3 L10.4,11.8 L15,5.6 H11.9 Z", Brushes.White, true);
                bolt.Stroke = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)); bolt.StrokeThickness = 0.6;
                c.Children.Add(bolt);
            }
            return c;
        }

        public static Canvas ControlCenter(Brush b)
        {
            var c = Box();
            c.Children.Add(P("M3.3,1.8 H12.7 A2.4,2.4 0 0 1 12.7,6.6 H3.3 A2.4,2.4 0 0 1 3.3,1.8 Z", b, false, 1.3));
            c.Children.Add(P("M12.7,2.6 A1.6,1.6 0 1 1 12.69,2.6 Z", b, true));
            c.Children.Add(P("M3.3,9.4 H12.7 A2.4,2.4 0 0 1 12.7,14.2 H3.3 A2.4,2.4 0 0 1 3.3,9.4 Z", b, false, 1.3));
            c.Children.Add(P("M3.3,10.2 A1.6,1.6 0 1 1 3.29,10.2 Z", b, true));
            return c;
        }

        public static Canvas Chevron(Brush b)
        {
            var c = Box();
            c.Children.Add(P("M3.5,10.5 L8,6 L12.5,10.5", b, false, 1.7));
            return c;
        }

        public static Canvas Search(Brush b)
        {
            var c = Box();
            c.Children.Add(P("M6.6,1.6 A5,5 0 1 1 6.59,1.6 Z M10.3,10.3 L14.6,14.6", b, false, 1.6));
            return c;
        }

        public static Canvas Bluetooth(Brush b)
        {
            var c = Box();
            c.Children.Add(P("M4.2,4.6 L11.4,11 L7.8,14.2 V1.8 L11.4,5 L4.2,11.4", b, false, 1.5));
            return c;
        }

        public static Canvas Moon(Brush b)
        {
            var c = Box();
            c.Children.Add(P("M12.8,10.4 A6,6 0 1 1 6.2,2 A4.8,4.8 0 0 0 12.8,10.4 Z", b, true));
            return c;
        }

        public static Canvas Sun(Brush b, double size = 16)
        {
            var c = Box();
            c.Children.Add(P("M8,4.9 A3.1,3.1 0 1 1 7.99,4.9 Z", b, true));
            c.Children.Add(P("M8,0.8 V2.4 M8,13.6 V15.2 M0.8,8 H2.4 M13.6,8 H15.2 M2.9,2.9 L4,4 M12,12 L13.1,13.1 M2.9,13.1 L4,12 M12,4 L13.1,2.9", b, false, 1.4));
            return c;
        }

        public static Canvas Mirror(Brush b)
        {
            var c = Box();
            c.Children.Add(P("M1.5,2.5 H14.5 V11 H1.5 Z M5,14 H11", b, false, 1.4));
            c.Children.Add(P("M5.8,6.8 L8,4.8 L10.2,6.8", b, false, 1.3));
            return c;
        }

        public static Canvas Screenshot(Brush b)
        {
            var c = Box();
            c.Children.Add(P("M1.5,5 V1.5 H5 M11,1.5 H14.5 V5 M14.5,11 V14.5 H11 M5,14.5 H1.5 V11", b, false, 1.5));
            c.Children.Add(P("M8,5.6 A2.4,2.4 0 1 1 7.99,5.6 Z", b, true));
            return c;
        }

        public static Canvas Gear(Brush b)
        {
            var c = Box();
            c.Children.Add(P("M8,5.2 A2.8,2.8 0 1 1 7.99,5.2 Z", b, false, 1.5));
            c.Children.Add(P("M8,0.9 V3 M8,13 V15.1 M0.9,8 H3 M13,8 H15.1 M3,3 L4.5,4.5 M11.5,11.5 L13,13 M3,13 L4.5,11.5 M11.5,4.5 L13,3", b, false, 1.7));
            return c;
        }
    }
}
