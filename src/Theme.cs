using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using Microsoft.Win32;

namespace XerifeDock
{
    /// <summary>Tema claro/escuro (automático segue o Windows) e o estilo dos menus.</summary>
    public static class Theme
    {
        public static Settings St;
        static ResourceDictionary dark, lightRes;

        public static bool SystemLight()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object v = k == null ? null : k.GetValue("SystemUsesLightTheme");
                    return v is int && (int)v == 1;
                }
            }
            catch { return false; }
        }

        public static bool Light
        {
            get
            {
                string m = St == null ? "auto" : St.Theme;
                return m == "claro" || (m == "auto" && SystemLight());
            }
        }

        // ── cor de destaque (como em Ajustes › Aparência do macOS) ──
        public static readonly string[] AccentNames = { "azul", "roxo", "rosa", "vermelho", "laranja", "amarelo", "verde", "grafite" };
        static readonly System.Windows.Media.Color[] accentColors =
        {
            System.Windows.Media.Color.FromRgb(10, 132, 255), System.Windows.Media.Color.FromRgb(175, 82, 222), System.Windows.Media.Color.FromRgb(255, 55, 95),
            System.Windows.Media.Color.FromRgb(255, 59, 48), System.Windows.Media.Color.FromRgb(255, 140, 0), System.Windows.Media.Color.FromRgb(232, 170, 0),
            System.Windows.Media.Color.FromRgb(40, 180, 75), System.Windows.Media.Color.FromRgb(132, 132, 138)
        };
        public static System.Windows.Media.Color AccentOf(string name) { int i = Array.IndexOf(AccentNames, name); return accentColors[i < 0 ? 0 : i]; }
        public static System.Windows.Media.Color Accent { get { return AccentOf(St == null ? "azul" : St.Accent); } }
        public static System.Windows.Media.SolidColorBrush AccentBrush { get { return new System.Windows.Media.SolidColorBrush(Accent); } }
        /// <summary>Vidro "líquido": mais transparente, com brilho nas bordas.</summary>
        public static bool Liquid { get { return St == null || (St.GlassStyle == "liquido" && !St.Lite); } }
        /// <summary>Refaz o estilo dos menus (depois de trocar a cor de destaque).</summary>
        public static void ResetMenus() { dark = null; lightRes = null; }

        public static ResourceDictionary Menu
        {
            get
            {
                if (Light) return lightRes ?? (lightRes = (ResourceDictionary)XamlReader.Parse(MenuXaml(true)));
                return dark ?? (dark = (ResourceDictionary)XamlReader.Parse(MenuXaml(false)));
            }
        }

        public static ContextMenu NewMenu()
        {
            var cm = new ContextMenu();
            var res = Menu;
            cm.Resources.MergedDictionaries.Add(res);
            cm.Style = (Style)res[typeof(ContextMenu)];
            return cm;
        }

        static string MenuXaml(bool light)
        {
            string bg = light ? "#F7F6F6F8" : "#F2262628", border = light ? "#26000000" : "#38FFFFFF",
                   fg = light ? "#E6000000" : "#F2FFFFFF", off = light ? "#66000000" : "#8CFFFFFF", sep = light ? "#1A000000" : "#26FFFFFF";
            return @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='ContextMenu'>
    <Setter Property='OverridesDefaultStyle' Value='True'/>
    <Setter Property='SnapsToDevicePixels' Value='True'/>
    <Setter Property='HasDropShadow' Value='False'/>
    <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ContextMenu'>
          <Border x:Name='Root' Background='" + bg + @"' BorderBrush='" + border + @"' BorderThickness='1' CornerRadius='13' Padding='5' Margin='0,0,8,8' Opacity='0'>
            <Border.RenderTransform><TranslateTransform Y='-5'/></Border.RenderTransform>
            <Border.Effect><DropShadowEffect BlurRadius='16' ShadowDepth='3' Opacity='0.4'/></Border.Effect>
            <Border.Triggers>
              <EventTrigger RoutedEvent='FrameworkElement.Loaded'>
                <BeginStoryboard><Storyboard>
                  <DoubleAnimation Storyboard.TargetProperty='Opacity' From='0' To='1' Duration='0:0:0.13'/>
                  <DoubleAnimation Storyboard.TargetProperty='(UIElement.RenderTransform).(TranslateTransform.Y)' From='-5' To='0' Duration='0:0:0.16'>
                    <DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction>
                  </DoubleAnimation>
                </Storyboard></BeginStoryboard>
              </EventTrigger>
            </Border.Triggers>
            <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType='MenuItem'>
    <Setter Property='Foreground' Value='" + fg + @"'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='MenuItem'>
          <Grid>
            <Border x:Name='Bd' Background='Transparent' CornerRadius='8' Padding='6,5,12,6' MinWidth='230'>
              <Grid>
                <Grid.ColumnDefinitions><ColumnDefinition Width='20'/><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
                <TextBlock x:Name='Chk' Text='&#x2713;' Visibility='Hidden' VerticalAlignment='Center' FontWeight='Bold'/>
                <ContentPresenter Grid.Column='1' ContentSource='Header' RecognizesAccessKey='False' VerticalAlignment='Center'/>
                <TextBlock x:Name='Gest' Grid.Column='2' Text='{TemplateBinding InputGestureText}' Margin='28,0,4,0' Opacity='0.55' VerticalAlignment='Center'/>
                <TextBlock x:Name='Arrow' Grid.Column='3' Text='&#x203A;' FontSize='15' Margin='12,-2,0,0' Visibility='Collapsed' VerticalAlignment='Center'/>
              </Grid>
            </Border>
            <Popup x:Name='PART_Popup' Placement='Right' HorizontalOffset='-4' VerticalOffset='-6' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'
                   IsOpen='{Binding IsSubmenuOpen, RelativeSource={RelativeSource TemplatedParent}}'>
              <Border Background='" + bg + @"' BorderBrush='" + border + @"' BorderThickness='1' CornerRadius='13' Padding='5' Margin='0,0,8,8'>
                <Border.Effect><DropShadowEffect BlurRadius='16' ShadowDepth='3' Opacity='0.4'/></Border.Effect>
                <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>
              </Border>
            </Popup>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='Role' Value='SubmenuHeader'>
              <Setter TargetName='Arrow' Property='Visibility' Value='Visible'/>
              <Setter TargetName='Gest' Property='Visibility' Value='Collapsed'/>
            </Trigger>
            <Trigger Property='IsHighlighted' Value='True'>
              <Setter TargetName='Bd' Property='Background' Value='" + Accent.ToString() + @"'/>
              <Setter Property='Foreground' Value='White'/>
            </Trigger>
            <Trigger Property='IsChecked' Value='True'><Setter TargetName='Chk' Property='Visibility' Value='Visible'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter Property='Foreground' Value='" + off + @"'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='{x:Static MenuItem.SeparatorStyleKey}' TargetType='Separator'>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Separator'>
          <Border Height='1' Margin='10,4' Background='" + sep + @"'/>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>";
        }
    }
}
