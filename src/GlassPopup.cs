using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>
    /// Mola amortecida (como as animações "spring" do macOS): passa um pouquinho do ponto e assenta sem tremer.
    /// Bounce 0 = sem passar do ponto; 0.15 a 0.3 = o jeito do Mac.
    /// </summary>
    public class Spring : EasingFunctionBase
    {
        public double Bounce { get; set; }
        public Spring() { Bounce = 0.18; }
        protected override double EaseInCore(double t)
        {
            // resposta de um oscilador sub-amortecido normalizada para terminar exatamente em 1
            double zeta = 1 - Math.Max(0, Math.Min(0.9, Bounce)) * 1.4;
            if (zeta < 0.25) zeta = 0.25;
            double w = 9.5;
            double wd = w * Math.Sqrt(Math.Max(1e-6, 1 - zeta * zeta));
            Func<double, double> x = s => 1 - Math.Exp(-zeta * w * s) * (Math.Cos(wd * s) + zeta * w / wd * Math.Sin(wd * s));
            double end = x(1);
            return t >= 1 ? 1 : x(t) / end;
        }
        protected override Freezable CreateInstanceCore() { return new Spring { Bounce = Bounce }; }
        /// <summary>Mola pronta para usar como saída (EaseIn = curva acima, que é o que a mola já é).</summary>
        public static Spring Out(double bounce) { return new Spring { Bounce = bounce, EasingMode = EasingMode.EaseIn }; }
    }

    /// <summary>
    /// Painel flutuante com vidro acrílico nativo do Windows 11 (GPU), cantos arredondados,
    /// animação de entrada/saída e fechamento por Esc ou clique fora. Base do Spotlight, pilhas e prévias.
    /// </summary>
    public class GlassPopup : Window
    {
        protected readonly Grid Root;
        readonly ScaleTransform zoom = new ScaleTransform(1, 1);
        readonly DispatcherTimer keyWatch;
        bool closing, escWasDown;
        public IntPtr Hwnd { get; private set; }
        public event Action Dismissed;

        public GlassPopup(string title)
        {
            Title = title; ShowInTaskbar = false; Topmost = true;
            ResizeMode = ResizeMode.NoResize; WindowStyle = WindowStyle.SingleBorderWindow;
            Background = Brushes.Transparent;
            FontFamily = Theme.UiFont;
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, GlassFrameThickness = new Thickness(-1), ResizeBorderThickness = new Thickness(0), UseAeroCaptionButtons = false });
            SourceInitialized += delegate
            {
                Hwnd = new WindowInteropHelper(this).Handle;
                var src = HwndSource.FromHwnd(Hwnd);
                if (src != null) src.CompositionTarget.BackgroundColor = Colors.Transparent;
                Native.AddExStyle(Hwnd, Native.WS_EX_TOOLWINDOW);
                Native.SetWindowLong(Hwnd, -16, Native.GetWindowLong(Hwnd, -16) & ~0x80000);
                Native.NativeAcrylic(Hwnd, !Theme.Light);
            };
            Root = new Grid { RenderTransform = zoom, RenderTransformOrigin = new Point(0.5, 0.5) };
            Content = Root;
            Deactivated += delegate { if (IsVisible && !closing) Dismiss(); };
            keyWatch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            keyWatch.Tick += delegate
            {
                bool esc = (Native.GetAsyncKeyState(0x1B) & 0x8000) != 0;
                if (esc && !escWasDown && IsVisible && !closing) OnEscape();
                escWasDown = esc;
            };
        }

        protected Brush Fg { get { return new SolidColorBrush(Theme.Light ? Color.FromArgb(235, 0, 0, 0) : Color.FromArgb(245, 255, 255, 255)); } }
        protected Brush Sub { get { return new SolidColorBrush(Theme.Light ? Color.FromArgb(140, 0, 0, 0) : Color.FromArgb(150, 255, 255, 255)); } }
        // Windows 11: tinta leve sobre o acrílico nativo. Windows 10 (sem acrílico): fundo sólido.
        protected Brush Tint
        {
            get
            {
                if (!Native.IsWin11) return new SolidColorBrush(Theme.Light ? Color.FromArgb(250, 244, 244, 247) : Color.FromArgb(250, 32, 32, 36));
                if (Theme.Liquid) return Glass.Fill(Theme.Light, 0.62);   // vidro líquido: mais transparente, com reflexo no topo
                return new SolidColorBrush(Theme.Light ? Color.FromArgb(Glass.Alpha(60), 255, 255, 255) : Color.FromArgb(Glass.Alpha(70), 14, 14, 20));
            }
        }

        /// <summary>Escala da interface (resolução do monitor × escala manual).</summary>
        public static double UiScale = 1;
        protected Brush HoverBrush { get { return new SolidColorBrush(Theme.Light ? Color.FromArgb(28, 0, 0, 0) : Color.FromArgb(36, 255, 255, 255)); } }

        protected virtual void OnEscape() { Dismiss(); }

        /// <summary>Mostra com zoom suave a partir de "origin" (0–1 dentro do painel).</summary>
        public void Present(Point origin)
        {
            closing = false;
            escWasDown = true;
            if (Hwnd != IntPtr.Zero) Native.NativeAcrylic(Hwnd, !Theme.Light);
            Root.Background = Tint;
            Root.LayoutTransform = UiScale > 1.01 || UiScale < 0.99 ? new ScaleTransform(UiScale, UiScale) : null;
            Root.RenderTransformOrigin = origin;
            Root.Opacity = 0;
            Show();
            Activate();
            if (Hwnd != IntPtr.Zero) Native.ForceForeground(Hwnd);
            keyWatch.Start();
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            Root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });
            var z = new DoubleAnimation(0.9, 1, TimeSpan.FromMilliseconds(360)) { EasingFunction = Spring.Out(0.16) };
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, z);
            zoom.BeginAnimation(ScaleTransform.ScaleYProperty, z);
        }

        public void Dismiss()
        {
            if (closing || !IsVisible) return;
            closing = true;
            keyWatch.Stop();
            OnClosingAnim();
            var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(130)) { EasingFunction = ease };
            fade.Completed += delegate { Hide(); closing = false; if (Dismissed != null) Dismissed(); };
            var z = new DoubleAnimation(0.94, TimeSpan.FromMilliseconds(130)) { EasingFunction = ease };
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, z);
            zoom.BeginAnimation(ScaleTransform.ScaleYProperty, z);
            Root.BeginAnimation(OpacityProperty, fade);
        }

        protected virtual void OnClosingAnim() { }

        /// <summary>Linha clicável com destaque ao passar o mouse.</summary>
        protected Border Clickable(UIElement child, Action click, double radius = 8)
        {
            var b = new Border { Child = child, CornerRadius = new CornerRadius(radius), Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand };
            b.MouseEnter += delegate { b.Background = HoverBrush; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); };
            return b;
        }
    }
}
