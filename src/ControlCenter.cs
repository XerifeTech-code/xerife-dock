using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>Painel "Central de Controle": blocos de atalhos, brilho e volume.</summary>
    public class ControlCenter : Window
    {
        public DateTime LastHidden = DateTime.MinValue;
        bool light;
        Brush fg, sub, tileBg, tileHover, iconOff;
        static readonly Brush Blue = new SolidColorBrush(Color.FromRgb(10, 132, 255));
        readonly DispatcherTimer brightTimer;
        int pendingBright = -1;
        bool loading;
        Slider vol;
        ContentControl volIcon;

        public ControlCenter()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Width = 360;
            SizeToContent = SizeToContent.Height; Title = "Central de Controle";
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize = 13;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(SliderXaml));
            SourceInitialized += delegate { Native.AddExStyle(new WindowInteropHelper(this).Handle, Native.WS_EX_TOOLWINDOW); };
            Deactivated += delegate { if (IsVisible) { Hide(); LastHidden = DateTime.Now; } };
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Hide(); };

            brightTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            brightTimer.Tick += delegate
            {
                if (pendingBright < 0) { brightTimer.Stop(); return; }
                int v = pendingBright; pendingBright = -1;
                ThreadPool.QueueUserWorkItem(delegate { Brightness.Set(v); });
            };
        }

        public static readonly string[] TileIds = { "wifi", "bluetooth", "foco", "modo_escuro", "luz_noturna", "espelhar", "captura", "gravar", "celular", "temporizador", "protetor" };
        public static readonly string[] TileNames = { "Wi-Fi", "Bluetooth", "Foco", "Modo Escuro", "Luz Noturna", "Espelhar Tela", "Captura de Tela", "Gravar Tela", "Celular", "Temporizador", "Protetor de Tela" };
        NetStatus lastNet;
        Brush Accent { get { return Theme.AccentBrush; } }

        static FrameworkElement Glyph(string g, Brush b, double size = 16)
        {
            return new TextBlock { Text = g, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = size, Foreground = b, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        }

        void Rebuild() { Dispatcher.BeginInvoke(new Action(() => { if (IsVisible) Build(lastNet); })); }

        static void Later(int ms, Action a)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += delegate { t.Stop(); a(); };
            t.Start();
        }

        public void ShowAt(double right, double top, bool isLight, NetStatus net)
        {
            Bluetooth.Refresh(Rebuild);
            light = isLight;
            fg = new SolidColorBrush(light ? Color.FromArgb(235, 0, 0, 0) : Color.FromArgb(245, 255, 255, 255));
            sub = new SolidColorBrush(light ? Color.FromArgb(140, 0, 0, 0) : Color.FromArgb(150, 255, 255, 255));
            tileBg = new SolidColorBrush(light ? Color.FromArgb(200, 255, 255, 255) : Color.FromArgb(255, 48, 48, 52));
            tileHover = new SolidColorBrush(light ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 62, 62, 66));
            iconOff = new SolidColorBrush(light ? Color.FromArgb(30, 0, 0, 0) : Color.FromArgb(60, 255, 255, 255));
            Foreground = fg;
            LayoutTransform = new ScaleTransform(GlassPopup.UiScale, GlassPopup.UiScale);
            Build(net);
            Left = right - Width + 10;   // +10: margem da sombra
            Top = top - 10;
            Show();
            Activate();
        }

        void Build(NetStatus net)
        {
            lastNet = net;
            loading = true;
            var root = new Border
            {
                CornerRadius = new CornerRadius(18), Margin = new Thickness(10), Padding = new Thickness(12),
                Background = new SolidColorBrush(light ? Color.FromArgb(245, 236, 236, 240) : Color.FromArgb(245, 28, 28, 30)),
                BorderBrush = new SolidColorBrush(light ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(55, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 4, Opacity = 0.35 }
            };
            var stack = new StackPanel();
            var st = DockController.Instance.St;

            // Tocando agora (módulo de música, como no macOS)
            var media = Media.Current;
            if (st.MediaControl && media != null && media.Has) stack.Children.Add(MediaModule(media));

            var grid = new UniformGrid { Columns = 2 };
            if (net == null) net = new NetStatus();
            bool online = net.WifiConnected || net.Ethernet;
            int bars = net.Signal >= 67 ? 3 : net.Signal >= 34 ? 2 : 1;
            string wifiSub = net.WifiConnected ? net.Ssid : net.Ethernet ? "Cabo de rede" : "Desconectado";
            wifiPanel = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(4, 6, 4, 0) };
            var extra = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(4, 6, 4, 0) };
            foreach (var raw in (st.CCItems ?? "").Split(','))
            {
                string id = raw.Trim();
                switch (id)
                {
                    case "wifi":
                        grid.Children.Add(Tile(b => net.Ethernet && !net.WifiConnected ? (FrameworkElement)Icones.Ethernet(b) : Icones.Wifi(b, net.WifiConnected ? bars : -1), "Wi-Fi", wifiSub, online, ToggleWifiList));
                        break;
                    case "bluetooth":
                        bool? bt = Bluetooth.On;
                        grid.Children.Add(Tile(b => Icones.Bluetooth(b), "Bluetooth", bt == null ? "Dispositivos" : bt.Value ? "Ativado" : "Desativado", bt == true,
                            () => { if (bt == null) Open("ms-settings:bluetooth"); else Bluetooth.Set(!bt.Value, Rebuild); }));
                        break;
                    case "foco":
                        grid.Children.Add(Tile(b => Glyph("\uE708", b), "Foco", FocusMode.Active ? FocusMode.Name : "Desativado", FocusMode.Active, () => TogglePanel(extra, FocusPanel)));
                        break;
                    case "modo_escuro":
                        bool dark = ThemeMode.IsDark();
                        grid.Children.Add(Tile(b => Icones.Moon(b), "Modo Escuro", dark ? "Ativado" : "Desativado", dark, () => { ThemeMode.SetDark(!dark); Hide(); }));
                        break;
                    case "luz_noturna":
                        grid.Children.Add(Tile(b => Icones.Sun(b), "Luz Noturna", "Configurações", false, () => Open("ms-settings:nightlight")));
                        break;
                    case "espelhar":
                        grid.Children.Add(Tile(b => Icones.Mirror(b), "Espelhar Tela", "Projetar · Win+P", false, () => { Hide(); Keys.Press(Keys.Win, (byte)'P'); }));
                        break;
                    case "captura":
                        grid.Children.Add(Tile(b => Icones.Screenshot(b), "Captura de Tela", "Win+Shift+S", false, () => { Hide(); Later(350, () => Keys.Press(Keys.Win, Keys.Shift, (byte)'S')); }));
                        break;
                    case "gravar":
                        grid.Children.Add(Tile(b => Glyph("\uE7C8", b), "Gravar Tela", "Win+Shift+R", false, () => { Hide(); Later(350, () => Keys.Press(Keys.Win, Keys.Shift, (byte)'R')); }));
                        break;
                    case "celular":
                        grid.Children.Add(Tile(b => Glyph("\uE8EA", b), "Celular", "Vincular ao Celular", false, () => Open(@"shell:AppsFolder\Microsoft.YourPhone_8wekyb3d8bbwe!App")));
                        break;
                    case "temporizador":
                        bool on = LiveActivities.TimerRunning || LiveActivities.StopwatchOn;
                        grid.Children.Add(Tile(b => Glyph("\uE916", b), "Temporizador", on ? (LiveActivities.Current.Count > 0 ? LiveActivities.Current[0].Text : "Ativo") : "Cronômetro", on, () => TogglePanel(extra, TimerPanel)));
                        break;
                    case "protetor":
                        grid.Children.Add(Tile(b => Glyph("\uE7F4", b), "Protetor de Tela", "Relógio grande", false, () => { Hide(); Later(400, ScreenSaver.Show); }));
                        break;
                }
            }
            stack.Children.Add(grid);
            stack.Children.Add(wifiPanel);
            stack.Children.Add(extra);

            int br = Brightness.Get();
            if (br >= 0)
            {
                stack.Children.Add(SectionTitle("Tela"));
                var s = MakeSlider(br);
                s.ValueChanged += (o, e) => { if (loading) return; pendingBright = (int)e.NewValue; if (!brightTimer.IsEnabled) brightTimer.Start(); };
                stack.Children.Add(SliderRow(new ContentControl { Content = Icones.Sun(fg) }, s));
            }

            bool mute; float v = Audio.GetVolume(out mute);
            if (v >= 0)
            {
                stack.Children.Add(SectionTitle("Som"));
                vol = MakeSlider(mute ? 0 : v * 100);
                volIcon = new ContentControl { Content = Icones.Speaker(fg, mute ? 0 : v, mute), Cursor = Cursors.Hand, ToolTip = "Silenciar / reativar" };
                vol.ValueChanged += (o, e) =>
                {
                    if (loading) return;
                    Audio.SetVolume((float)(e.NewValue / 100));
                    volIcon.Content = Icones.Speaker(fg, e.NewValue / 100, false);
                };
                volIcon.MouseLeftButtonUp += delegate
                {
                    bool m; float cur = Audio.GetVolume(out m);
                    Audio.SetMute(!m);
                    volIcon.Content = Icones.Speaker(fg, cur, !m);
                };
                stack.Children.Add(SliderRow(volIcon, vol));
            }

            var foot = new Grid { Margin = new Thickness(6, 12, 6, 2) };
            var footer = new TextBlock { Text = "Configurações do Sistema…", Foreground = sub, Cursor = Cursors.Hand };
            footer.MouseLeftButtonUp += delegate { Open("ms-settings:"); };
            var edit = new TextBlock { Text = "Editar controles…", Foreground = sub, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Right };
            edit.MouseLeftButtonUp += delegate { Hide(); DockController.Instance.OpenSettings("Central de Controle"); };
            foot.Children.Add(footer); foot.Children.Add(edit);
            stack.Children.Add(foot);

            root.Child = stack;
            Content = root;
            loading = false;
        }

        StackPanel wifiPanel;

        void TogglePanel(StackPanel p, Func<FrameworkElement> content)
        {
            wifiPanel.Visibility = Visibility.Collapsed;
            if (p.Visibility == Visibility.Visible) { p.Visibility = Visibility.Collapsed; return; }
            p.Children.Clear();
            p.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = tileBg, Padding = new Thickness(6), Child = content() });
            p.Visibility = Visibility.Visible;
        }

        FrameworkElement Row(string text, bool check, Action click, string glyph = null)
        {
            var g = new Grid { Height = 32 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            if (glyph != null) g.Children.Add(Glyph(glyph, fg, 14));
            var t = new TextBlock { Text = text, Foreground = fg, VerticalAlignment = VerticalAlignment.Center, FontWeight = check ? FontWeights.SemiBold : FontWeights.Normal };
            Grid.SetColumn(t, 1); g.Children.Add(t);
            if (check) { var c = new TextBlock { Text = "✓", Foreground = Accent, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 8, 0) }; Grid.SetColumn(c, 1); g.Children.Add(c); }
            var b = new Border { Child = g, CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 0, 4, 0), Background = Brushes.Transparent, Cursor = Cursors.Hand };
            b.MouseEnter += delegate { b.Background = tileHover; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonUp += delegate { click(); };
            return b;
        }

        FrameworkElement FocusPanel()
        {
            var sp = new StackPanel();
            string[] glyphs = { "\uE708", "\uE821", "\uE7FC", "\uE793", "\uE77B" };
            for (int i = 0; i < FocusMode.Ids.Length; i++)
            {
                string id = FocusMode.Ids[i];
                sp.Children.Add(Row(FocusMode.Names[i], DockController.Instance.St.Focus == id, () => { FocusMode.Set(id); Rebuild(); }, glyphs[i]));
            }
            var more = new TextBlock { Text = "Configurações de Foco…", Foreground = sub, Margin = new Thickness(8, 6, 0, 2), Cursor = Cursors.Hand };
            more.MouseLeftButtonUp += delegate { Hide(); DockController.Instance.OpenSettings("Notificações"); };
            sp.Children.Add(more);
            return sp;
        }

        FrameworkElement TimerPanel()
        {
            var sp = new StackPanel();
            if (LiveActivities.TimerRunning)
            {
                sp.Children.Add(Row(LiveActivities.TimerPaused ? "Continuar temporizador" : "Pausar temporizador", false, () => { LiveActivities.PauseTimer(); Rebuild(); }, "\uE769"));
                sp.Children.Add(Row("Cancelar temporizador", false, () => { LiveActivities.StopTimer(); Rebuild(); }, "\uE711"));
            }
            else
            {
                var row = new WrapPanel { Margin = new Thickness(4, 2, 4, 4) };
                foreach (int m in new[] { 1, 3, 5, 10, 15, 30, 60 })
                {
                    int mins = m;
                    var t = new TextBlock { Text = m < 60 ? m + " min" : "1 h", Foreground = fg, Margin = new Thickness(10, 5, 10, 5) };
                    var b = new Border { Child = t, CornerRadius = new CornerRadius(9), Background = iconOff, Margin = new Thickness(3), Cursor = Cursors.Hand };
                    b.MouseLeftButtonUp += delegate { LiveActivities.StartTimer(TimeSpan.FromMinutes(mins)); Hide(); };
                    row.Children.Add(b);
                }
                sp.Children.Add(row);
            }
            sp.Children.Add(Row(LiveActivities.StopwatchRunning ? "Pausar cronômetro" : LiveActivities.StopwatchOn ? "Continuar cronômetro" : "Iniciar cronômetro", false, () => { LiveActivities.ToggleStopwatch(); Rebuild(); }, "\uE916"));
            if (LiveActivities.StopwatchOn) sp.Children.Add(Row("Zerar cronômetro", false, () => { LiveActivities.ResetStopwatch(); Rebuild(); }, "\uE72C"));
            return sp;
        }

        FrameworkElement MediaModule(MediaState m)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var art = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(8), Background = iconOff, Margin = new Thickness(0, 0, 10, 0) };
            if (m.Art != null) art.Background = new ImageBrush(m.Art) { Stretch = Stretch.UniformToFill };
            else art.Child = Glyph("\uEC4F", fg, 18);
            g.Children.Add(art);
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(new TextBlock { Text = m.Title, Foreground = fg, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            texts.Children.Add(new TextBlock { Text = string.IsNullOrEmpty(m.Artist) ? m.App : m.Artist, Foreground = sub, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(texts, 1); g.Children.Add(texts);
            var ctl = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            TextBlock play = null;
            Func<string, string, FrameworkElement> btn = (gl, cmd) =>
            {
                var t = (TextBlock)Glyph(gl, fg, cmd == "alternar" ? 18 : 14);
                if (cmd == "alternar") play = t;
                var b = new Border { Width = 32, Height = 32, Background = Brushes.Transparent, Child = t, Cursor = Cursors.Hand };
                b.MouseLeftButtonUp += delegate { Media.Command(cmd); if (cmd == "alternar") play.Text = play.Text == "\uE769" ? "\uE768" : "\uE769"; };
                return b;
            };
            ctl.Children.Add(btn("\uE892", "anterior")); ctl.Children.Add(btn(m.Playing ? "\uE769" : "\uE768", "alternar")); ctl.Children.Add(btn("\uE893", "proxima"));
            Grid.SetColumn(ctl, 2); g.Children.Add(ctl);
            return new Border { CornerRadius = new CornerRadius(14), Background = tileBg, Padding = new Thickness(10), Margin = new Thickness(4, 0, 4, 4), Child = g };
        }

        /// <summary>Lista de redes Wi-Fi por perto, dentro do painel (como no Mac).</summary>
        void ToggleWifiList()
        {
            if (wifiPanel.Visibility == Visibility.Visible) { wifiPanel.Visibility = Visibility.Collapsed; return; }
            wifiPanel.Visibility = Visibility.Visible;
            wifiPanel.Children.Clear();
            wifiPanel.Children.Add(new TextBlock { Text = "Procurando redes…", Foreground = sub, Margin = new Thickness(6, 4, 0, 6) });
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                var nets = Wifi.Scan();
                Dispatcher.BeginInvoke(new Action(() => FillWifi(nets)));
            });
        }

        void FillWifi(System.Collections.Generic.List<WifiNet> nets)
        {
            wifiPanel.Children.Clear();
            var box = new StackPanel();
            if (nets.Count == 0) box.Children.Add(new TextBlock { Text = "Nenhuma rede encontrada", Foreground = sub, Margin = new Thickness(6, 4, 0, 6) });
            foreach (var n in nets.Take(8))
            {
                var net = n;
                var row = new Grid { Height = 32 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Children.Add(new Viewbox { Width = 15, Height = 15, Child = Icones.Wifi(fg, n.Signal >= 67 ? 3 : n.Signal >= 34 ? 2 : 1) });
                var t = new TextBlock { Text = n.Ssid, Foreground = fg, VerticalAlignment = VerticalAlignment.Center, FontWeight = n.Connected ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis };
                Grid.SetColumn(t, 1); row.Children.Add(t);
                var st = new TextBlock { Text = n.Connected ? "✓" : n.Known ? "Salva" : "", Foreground = n.Connected ? Blue : sub, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
                Grid.SetColumn(st, 2); row.Children.Add(st);
                var b = new Border { Child = row, CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 0, 4, 0), Background = Brushes.Transparent, Cursor = Cursors.Hand };
                b.MouseEnter += delegate { b.Background = tileHover; };
                b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
                b.MouseLeftButtonUp += delegate
                {
                    if (net.Connected) return;
                    if (!Wifi.Connect(net)) Open("ms-availablenetworks:");   // rede nova pede senha: usa o painel do Windows
                    else { st.Text = "Conectando…"; }
                };
                box.Children.Add(b);
            }
            var more = new TextBlock { Text = "Configurações de Wi-Fi…", Foreground = sub, Margin = new Thickness(8, 6, 0, 2), Cursor = Cursors.Hand };
            more.MouseLeftButtonUp += delegate { Open("ms-settings:network-wifi"); };
            box.Children.Add(more);
            wifiPanel.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = tileBg, Padding = new Thickness(6), Child = box });
        }

        FrameworkElement Tile(Func<Brush, FrameworkElement> icon, string title, string subtitle, bool active, Action click)
        {
            var circle = new Border
            {
                Width = 32, Height = 32, CornerRadius = new CornerRadius(16), Background = active ? Accent : iconOff,
                Child = new Viewbox { Width = 16, Height = 16, Child = icon(active ? Brushes.White : fg) }
            };
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            texts.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Foreground = fg, TextTrimming = TextTrimming.CharacterEllipsis });
            texts.Children.Add(new TextBlock { Text = subtitle ?? "", FontSize = 11.5, Foreground = sub, TextTrimming = TextTrimming.CharacterEllipsis });
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(circle);
            Grid.SetColumn(texts, 1); g.Children.Add(texts);
            var b = new Border { CornerRadius = new CornerRadius(14), Background = tileBg, Padding = new Thickness(10), Margin = new Thickness(4), Child = g, Cursor = Cursors.Hand };
            b.MouseEnter += delegate { b.Background = tileHover; };
            b.MouseLeave += delegate { b.Background = tileBg; };
            b.MouseLeftButtonUp += delegate { click(); };
            return b;
        }

        TextBlock SectionTitle(string t)
        {
            return new TextBlock { Text = t, FontWeight = FontWeights.SemiBold, Foreground = fg, Margin = new Thickness(6, 12, 0, 6) };
        }

        Slider MakeSlider(double value)
        {
            return new Slider
            {
                Minimum = 0, Maximum = 100, Value = value, VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(light ? Color.FromArgb(45, 0, 0, 0) : Color.FromArgb(55, 255, 255, 255)),
                Foreground = new SolidColorBrush(light ? Color.FromRgb(255, 255, 255) : Color.FromRgb(235, 235, 240))
            };
        }

        FrameworkElement SliderRow(ContentControl icon, Slider s)
        {
            var g = new Grid { Margin = new Thickness(4, 0, 4, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            icon.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(icon);
            Grid.SetColumn(s, 1); g.Children.Add(s);
            return new Border { CornerRadius = new CornerRadius(14), Background = tileBg, Padding = new Thickness(10, 10, 10, 10), Margin = new Thickness(4, 0, 4, 0), Child = g };
        }

        void Open(string target)
        {
            Hide();
            try
            {
                if (target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) Process.Start("explorer.exe", target);
                else Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            }
            catch { }
        }

        const string SliderXaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='SFill' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'>
      <Border Height='24' CornerRadius='12,0,0,12' Background='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Slider}}'/>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='SEmpty' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'>
      <Border Background='Transparent'/>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='SKnob' TargetType='Thumb'>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Thumb'>
      <Ellipse Width='24' Height='24' Fill='White' Stroke='#30000000' StrokeThickness='0.6'>
        <Ellipse.Effect><DropShadowEffect BlurRadius='5' ShadowDepth='1' Opacity='0.35'/></Ellipse.Effect>
      </Ellipse>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='Slider'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='IsMoveToPointEnabled' Value='True'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'>
      <Grid Height='24'>
        <Border CornerRadius='12' Background='{TemplateBinding Background}'/>
        <Track x:Name='PART_Track'>
          <Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource SFill}' Command='Slider.DecreaseLarge'/></Track.DecreaseRepeatButton>
          <Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource SEmpty}' Command='Slider.IncreaseLarge'/></Track.IncreaseRepeatButton>
          <Track.Thumb><Thumb Style='{StaticResource SKnob}'/></Track.Thumb>
        </Track>
      </Grid>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
</ResourceDictionary>";
    }
}
