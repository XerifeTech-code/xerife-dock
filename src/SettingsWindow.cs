using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;

namespace XerifeDock
{
    /// <summary>Tela de Configurações do Xerife Dock (estilo Ajustes do macOS, tudo em pt-BR).</summary>
    public partial class SettingsWindow : Window
    {
        public const string Version = "1.4.1";
        readonly DockController dock;
        readonly Settings st;
        readonly StackPanel content = new StackPanel { Margin = new Thickness(28, 18, 28, 28) };
        readonly StackPanel nav = new StackPanel { Margin = new Thickness(10, 0, 10, 10) };
        readonly ScrollViewer scroll;
        Brush fg, sub, card, line, accent;
        string page = "Dock";
        string wallTarget = "todas";   // Papéis de Parede: aplicar em todas, nesta Mesa ou numa tela
        bool light;

        readonly bool welcome;

        public SettingsWindow(DockController d, bool welcomeMode = false)
        {
            dock = d; st = d.St; welcome = welcomeMode;
            accent = Theme.AccentBrush;
            if (welcome) page = "Bem-vindo";
            if (Program.TestMode) try { string f = Path.Combine(Settings.Dir, "pagina_teste.txt"); if (File.Exists(f)) page = File.ReadAllText(f, System.Text.Encoding.UTF8).Trim(); } catch { }
            Title = welcome ? "Bem-vindo ao Xerife Dock" : "Ajustes do Sistema";
            Width = 920; Height = 660; MinWidth = 760; MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = Theme.UiFont; FontSize = 13;
            light = Theme.Light;
            Background = Native.IsWin11 ? Brushes.Transparent : new SolidColorBrush(light ? Color.FromRgb(243, 243, 246) : Color.FromRgb(32, 32, 36));
            var logoImg = Installer.Logo(); if (logoImg != null) Icon = logoImg;
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 38, GlassFrameThickness = Native.IsWin11 ? new Thickness(-1) : new Thickness(0), ResizeBorderThickness = new Thickness(6), UseAeroCaptionButtons = true });
            SourceInitialized += delegate
            {
                var h = new WindowInteropHelper(this).Handle;
                var src = HwndSource.FromHwnd(h);
                if (src != null && Native.IsWin11) src.CompositionTarget.BackgroundColor = Colors.Transparent;
                int dark = light ? 0 : 1; Native.DwmSetWindowAttribute(h, 20, ref dark, 4);
                int mica = 2; Native.DwmSetWindowAttribute(h, 38, ref mica, 4);   // Mica (vidro do Windows 11)
            };

            fg = new SolidColorBrush(light ? Color.FromArgb(235, 0, 0, 0) : Color.FromArgb(245, 255, 255, 255));
            sub = new SolidColorBrush(light ? Color.FromArgb(140, 0, 0, 0) : Color.FromArgb(150, 255, 255, 255));
            card = new SolidColorBrush(light ? Color.FromArgb(170, 255, 255, 255) : Color.FromArgb(60, 255, 255, 255));
            line = new SolidColorBrush(light ? Color.FromArgb(25, 0, 0, 0) : Color.FromArgb(28, 255, 255, 255));
            Foreground = fg;

            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(236) });
            root.ColumnDefinitions.Add(new ColumnDefinition());
            var sideGrid = new DockPanel();
            var top = SidebarTop(); DockPanel.SetDock(top, System.Windows.Controls.Dock.Top); sideGrid.Children.Add(top);
            sideGrid.Children.Add(new ScrollViewer { Content = nav, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden });
            var side = new Border { Background = new SolidColorBrush(light ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(40, 0, 0, 0)), Child = sideGrid };
            root.Children.Add(side);
            scroll = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 30, 0, 0) };
            var right = new DockPanel();
            { var ad = AdStrip(); DockPanel.SetDock(ad, System.Windows.Controls.Dock.Bottom); right.Children.Add(ad); }   // faixa do patrocinador fixa, também na tela de boas-vindas
            right.Children.Add(scroll);
            Grid.SetColumn(right, 1);
            root.Children.Add(right);
            Content = root;
            BuildNav();
            Show(page);
            if (Environment.GetEnvironmentVariable("XDOCK_DEBUG") == "1")
            {
                PreviewMouseDown += (s, e) => Program.Log("config: apertou em " + e.GetPosition(this) + " alvo=" + e.OriginalSource + " captura=" + Mouse.Captured);
                PreviewMouseUp += (s, e) => Program.Log("config: soltou em " + e.GetPosition(this) + " alvo=" + e.OriginalSource);
                PreviewMouseMove += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed) Program.Log("config: arrastando " + e.GetPosition(this)); };
                LostMouseCapture += (s, e) => Program.Log("config: perdeu captura");
                Deactivated += (s, e) => Program.Log("config: desativada");
            }
        }


        /// <summary>Vai direto para uma página (ex.: aberta pelo menu da Área de Trabalho ou pela Central de Controle).</summary>
        public void GoTo(string p)
        {
            if (Array.IndexOf(Pages, p) < 0) return;
            page = p; BuildNav(); Show(p);
        }

        /// <summary>Lista para ligar/desligar itens e mudar a ordem (Central de Controle, itens da barra).</summary>
        FrameworkElement[] OrderList(string csv, string[] ids, string[] names, Action<string> set)
        {
            var on = (csv ?? "").Split(',').Select(x => x.Trim()).Where(x => Array.IndexOf(ids, x) >= 0).Distinct().ToList();
            var all = on.Concat(ids.Where(x => !on.Contains(x))).ToList();
            var rows = new List<FrameworkElement>();
            Action save = () => { set(string.Join(",", on.ToArray())); Show(page); };
            foreach (var id in all)
            {
                string cur = id;
                bool enabled = on.Contains(id);
                int idx = on.IndexOf(id);
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                Func<string, bool, Action, Border> btn = (txt, ok, a) =>
                {
                    var b = new Border { Width = 30, Height = 26, CornerRadius = new CornerRadius(7), Margin = new Thickness(0, 0, 6, 0), Cursor = ok ? Cursors.Hand : null, Opacity = ok ? 1 : 0.3,
                        Background = new SolidColorBrush(light ? Color.FromArgb(230, 255, 255, 255) : Color.FromArgb(60, 255, 255, 255)), BorderBrush = line, BorderThickness = new Thickness(1),
                        Child = new TextBlock { Text = txt, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                    if (ok) b.MouseLeftButtonUp += delegate { a(); };
                    return b;
                };
                sp.Children.Add(btn("↑", enabled && idx > 0, () => { on.RemoveAt(idx); on.Insert(idx - 1, cur); save(); }));
                sp.Children.Add(btn("↓", enabled && idx < on.Count - 1, () => { on.RemoveAt(idx); on.Insert(idx + 1, cur); save(); }));
                sp.Children.Add(Switch(enabled, v => { if (v) on.Add(cur); else on.Remove(cur); save(); }));
                rows.Add(Row(names[Array.IndexOf(ids, id)], null, sp));
            }
            return rows.ToArray();
        }

        bool HasWidget(string id) { return ("," + (st.Widgets ?? "") + ",").Contains("," + id + ","); }

        void SetWidget(string id, bool on)
        {
            var list = (st.Widgets ?? "").Split(',').Where(x => x.Trim().Length > 0 && x != id).ToList();
            if (on) list.Add(id);
            st.Widgets = string.Join(",", list.ToArray());
            dock.Apply("widgets");
        }

        /// <summary>Bolinhas de cor (cor de destaque), como em Ajustes › Aparência do macOS.</summary>
        Grid AccentRow()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var n in Theme.AccentNames)
            {
                string name = n;
                bool sel = st.Accent == name;
                var dot = new System.Windows.Shapes.Ellipse { Width = 18, Height = 18, Fill = new SolidColorBrush(Theme.AccentOf(name)) };
                var ring = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), BorderThickness = new Thickness(2), BorderBrush = sel ? fg : Brushes.Transparent, Child = dot,
                    Margin = new Thickness(2, 0, 2, 0), Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = char.ToUpper(name[0]) + name.Substring(1) };
                ring.MouseLeftButtonUp += delegate { st.Accent = name; dock.Apply("vidro"); accent = Theme.AccentBrush; BuildNav(); Show(page); };
                sp.Children.Add(ring);
            }
            return Row("Cor de destaque", "Usada nos menus, seleções, chaves e controles.", sp);
        }

        /// <summary>Cor de destaque própria para alguns programas (vale enquanto o programa está em primeiro plano).</summary>
        Grid AppAccentRow()
        {
            var map = Theme.AppAccentMap();
            string resumo = map.Count == 0 ? "Nenhum programa com cor própria." : string.Join(", ", map.Select(kv => kv.Key + " (" + kv.Value + ")"));
            return ButtonRow("Cor de destaque por app", "Menus e seleções mudam de cor quando o programa está na frente. " + resumo, map.Count == 0 ? "Escolher…" : "Mudar…", () =>
            {
                var menu = Theme.NewMenu();
                var apps = Process.GetProcesses().Where(pr => { try { return pr.MainWindowHandle != IntPtr.Zero && pr.Id != Process.GetCurrentProcess().Id; } catch { return false; } })
                    .Select(pr => pr.ProcessName.ToLowerInvariant()).Distinct().OrderBy(n => n).ToList();
                foreach (var a in apps)
                {
                    string app = a;
                    var item = new MenuItem { Header = app + (map.ContainsKey(app) ? "  •  " + map[app] : "") };
                    foreach (var cname in new[] { "padrão" }.Concat(Theme.AccentNames))
                    {
                        string cn = cname;
                        var sub = new MenuItem { Header = char.ToUpper(cn[0]) + cn.Substring(1), IsChecked = map.ContainsKey(app) ? map[app] == cn : cn == "padrão" };
                        if (cn != "padrão") sub.Icon = new System.Windows.Shapes.Ellipse { Width = 12, Height = 12, Fill = new SolidColorBrush(Theme.AccentOf(cn)) };
                        sub.Click += delegate
                        {
                            if (cn == "padrão") map.Remove(app); else map[app] = cn;
                            st.AppAccents = string.Join("|", map.Select(kv => kv.Key + "=" + kv.Value)); st.Save(); Show(page);
                        };
                        item.Items.Add(sub);
                    }
                    menu.Items.Add(item);
                }
                if (apps.Count == 0) menu.Items.Add(new MenuItem { Header = "Abra o programa primeiro", IsEnabled = false });
                menu.IsOpen = true;
            });
        }

        /// <summary>Atalho de teclado: clique e aperte a combinação nova. Backspace desativa, Esc cancela.</summary>
        Grid HotkeyRow(string label, string current, Action<string> set)
        {
            Func<string> text = () => string.IsNullOrEmpty(current) ? "Desativado" : current;
            var t = new TextBlock { Text = text(), HorizontalAlignment = HorizontalAlignment.Center };
            var b = new Border
            {
                CornerRadius = new CornerRadius(7), Padding = new Thickness(12, 5, 12, 5), Cursor = Cursors.Hand, MinWidth = 170, Focusable = true, FocusVisualStyle = null,
                Background = new SolidColorBrush(light ? Color.FromArgb(230, 255, 255, 255) : Color.FromArgb(70, 255, 255, 255)), BorderBrush = line, BorderThickness = new Thickness(1), Child = t
            };
            bool capturing = false;
            Action<bool> finish = changed =>
            {
                capturing = false; t.Text = text(); b.BorderBrush = line;
                if (changed) set(current);
                dock.Apply("atalhos");   // religa os atalhos
                if (changed) Dispatcher.BeginInvoke(new Action(() => Show(page)));   // atualiza a lista "em uso por outro programa"
            };
            b.MouseLeftButtonUp += delegate
            {
                if (capturing) return;
                capturing = true; t.Text = "Aperte o atalho…"; b.BorderBrush = accent;
                dock.SuspendHotkeys();
                Keyboard.Focus(b);
            };
            b.PreviewKeyDown += (s, e) =>
            {
                if (!capturing) return;
                e.Handled = true;
                var key = e.Key == Key.System ? e.SystemKey : e.Key;
                if (key == Key.Escape) { finish(false); return; }
                if (key == Key.Back || key == Key.Delete) { current = ""; finish(true); return; }
                string combo = Hotkeys.FromKey(key, Keyboard.Modifiers);
                if (combo == null) return;   // ainda só modificadores, ou tecla sem Ctrl/Alt/Shift/Win
                current = combo; finish(true);
            };
            b.LostKeyboardFocus += delegate { if (capturing) finish(false); };
            return Row(label, null, b);
        }

        static readonly string[] CornerOpts = { "nenhum|Nada", "launchpad|Launchpad", "mission|Mission Control", "desktop|Área de Trabalho", "spotlight|Spotlight", "notificacoes|Central de Notificações", "bloquear|Bloquear tela", "protetor|Protetor de tela" };

        void Show(string p)
        {
            content.Children.Clear();
            content.Children.Add(new TextBlock { Text = p, FontSize = 24, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 16) });
            switch (p)
            {
                case "Bem-vindo":
                    content.Children.Add(new TextBlock { Text = "Escolha como quer começar. Dá para mudar tudo depois aqui nas Configurações (botão direito no Dock).", Foreground = sub, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) });
                    Card(
                        Toggle("Iniciar com o Windows", Settings.Portable ? "Versão portátil: o Windows vai abrir o Xerife Dock a partir desta pasta." : null, DockController.IsAutostart(), v => DockController.SetAutostart(v)),
                        Toggle("Ocultar a barra de tarefas do Windows", "Fica travada oculta enquanto o Dock estiver aberto. Os ícones da bandeja continuam no botão ⌃ da barra superior.", st.HideTaskbar, v => { st.HideTaskbar = v; dock.Apply("barra_tarefas"); }),
                        Toggle("Barra superior no estilo macOS", null, st.ShowMenuBar, v => { st.ShowMenuBar = v; dock.Apply("barra"); }),
                        Segmented("Posição do Dock", new[] { "baixo|Embaixo", "esquerda|Esquerda", "direita|Direita" }, st.Position, v => { st.Position = v; dock.Apply("posicao"); }),
                        Segmented("Tema", new[] { "auto|Automático", "claro|Claro", "escuro|Escuro" }, st.Theme, v => { st.Theme = v; dock.Apply("tema"); }));
                    Card(ButtonRow("Tudo pronto!", "Atalhos: Alt+Espaço (Spotlight), Alt+F1 (Launchpad), Alt+F3 (Mission Control).", "Começar", () => { st.Save(); Close(); }));
                    break;
                case "Dock":
                    Card(
                        Segmented("Posição na tela", new[] { "baixo|Embaixo", "esquerda|Esquerda", "direita|Direita" }, st.Position, v => { st.Position = v; dock.Apply("posicao"); }),
                        Toggle("Ocultar e mostrar o Dock automaticamente", "O Dock desce quando uma janela cobre a área dele e volta ao encostar o mouse na borda.", st.AutoHide, v => { st.AutoHide = v; dock.Apply("posicao"); }),
                        Toggle("Ampliação ao passar o mouse", null, st.Magnify, v => { st.Magnify = v; dock.Apply("tamanho"); }),
                        Toggle("Finder no lugar do Explorador", "O ícone do Explorador de Arquivos no Dock abre o Finder do Xerife Dock (Ícones, Lista, Colunas, Galeria e Etiquetas). Também fica no menu do logo, na barra superior.", st.OwnFinder, v => { st.OwnFinder = v; st.Save(); }),
                        SliderRow("Tamanho da ampliação", 100, 240, st.MagnifyPct, v => v.ToString("0") + "%", v => { if ((int)v != st.MagnifyPct) { st.MagnifyPct = (int)v; dock.Apply("tamanho"); } }));
                    Card(Toggle("Mostrar apps recentes no Dock", "Os últimos apps que você fechou (e que não estão fixados) ficam ao lado dos abertos.", st.RecentApps, v => { st.RecentApps = v; dock.Apply("recentes"); }));
                    var mons = Native.Monitors();
                    if (mons.Count > 1)
                        Card(
                            Segmented("Monitor do Dock", mons.Select((m, i) => i + "|" + (i == 0 ? "Principal" : "Monitor " + (i + 1))).ToArray(), Math.Min(st.Monitor, mons.Count - 1).ToString(),
                                v => { st.Monitor = int.Parse(v); dock.Apply("posicao"); }),
                            Toggle("O Dock segue o mouse entre os monitores", "Encoste o mouse na borda da outra tela e segure um instante: o Dock passa para ela, como no macOS.", st.DockFollowsMouse, v => { st.DockFollowsMouse = v; st.Save(); }));
                    else
                        Hint("Com mais de um monitor, o Dock passa para a tela em que você encostar o mouse na borda, e a barra superior aparece em todas.");
                    Hint("Dica: arraste apps e pastas para o Dock para fixar. Solte um arquivo em cima de um app para abrir com ele, ou em cima da Lixeira para apagar. Arraste um ícone para fora para remover. Clique e segure um app para ver as janelas dele.");
                    break;
                case "Tamanho e escala":
                    var mon0 = Native.Monitors().First().rcMonitor;
                    int pw = mon0.Right - mon0.Left, ph = mon0.Bottom - mon0.Top;
                    Card(
                        Toggle("Ajustar automaticamente à tela", "Detectado: " + pw + "×" + ph + " (" + Aspect(pw, ph) + "), escala automática " + Settings.AutoFactor(ph / ((double)pw / SystemParameters.PrimaryScreenWidth)).ToString("0.00") + "×. Funciona em 1080p, 1440p, 4K, 8K, 21:9 e 32:9.", st.AutoScale, v => { st.AutoScale = v; dock.Apply("escala"); }),
                        SliderRow("Escala geral", 50, 250, st.UiScale, v => v.ToString("0") + "%", v => { if ((int)v != st.UiScale) { st.UiScale = (int)v; dock.Apply("escala"); } }));
                    Card(
                        SliderRow("Tamanho dos ícones", 24, 128, st.IconSize, v => v.ToString("0") + " px", v => { if ((int)v != st.IconSize) { st.IconSize = (int)v; dock.Apply("tamanho"); } }),
                        SliderRow("Espaçamento entre ícones", 0, 300, st.GapPct, v => v.ToString("0") + "%", v => { if ((int)v != st.GapPct) { st.GapPct = (int)v; dock.Apply("tamanho"); } }),
                        SliderRow("Altura do fundo (espessura)", 40, 220, st.PadPct, v => v.ToString("0") + "%", v => { if ((int)v != st.PadPct) { st.PadPct = (int)v; dock.Apply("tamanho"); } }),
                        SliderRow("Largura máxima do Dock", 30, 100, st.MaxLengthPct, v => v.ToString("0") + "% da tela", v => { if ((int)v != st.MaxLengthPct) { st.MaxLengthPct = (int)v; dock.Apply("tamanho"); } }),
                        SliderRow("Distância da borda da tela", 0, 60, st.EdgeMargin, v => v.ToString("0") + " px", v => { if ((int)v != st.EdgeMargin) { st.EdgeMargin = (int)v; dock.Apply("tamanho"); } }),
                        SliderRow("Arredondamento do fundo", 0, 150, st.CornerPct, v => v.ToString("0") + "%", v => { if ((int)v != st.CornerPct) { st.CornerPct = (int)v; dock.Apply("visual"); } }),
                        SliderRow("Opacidade do fundo", 0, 200, st.BgOpacityPct, v => v.ToString("0") + "%", v => { if ((int)v != st.BgOpacityPct) { st.BgOpacityPct = (int)v; dock.Apply("visual"); } }));
                    Card(ButtonRow("Restaurar tamanhos padrão", null, "Restaurar", () =>
                    {
                        st.AutoScale = true; st.UiScale = 100; st.IconSize = 52; st.GapPct = 100; st.PadPct = 100; st.MaxLengthPct = 100; st.EdgeMargin = 6; st.CornerPct = 100; st.BgOpacityPct = 100; st.MagnifyPct = 165;
                        st.MenuBarHeight = 30; st.MenuBarFont = 13; st.LaunchIconPct = 100; st.LaunchWidthPct = 84; st.LaunchHeightPct = 80;
                        dock.Apply("escala"); Show(page);
                    }));
                    break;
                case "Aparência":
                    Card(
                        Segmented("Tema", new[] { "auto|Automático", "claro|Claro", "escuro|Escuro" }, st.Theme, v => { st.Theme = v; dock.Apply("tema"); }),
                        Segmented("Estilo do vidro", new[] { "liquido|Líquido (macOS recente)", "classico|Clássico" }, st.GlassStyle, v => { st.GlassStyle = v; dock.Apply("vidro"); }),
                        SliderRow("Translucidez do vidro", 0, 100, st.GlassTint, v => v < 15 ? "Transparente" : v > 85 ? "Tingido" : v.ToString("0") + "%", v => { if ((int)v != st.GlassTint) { st.GlassTint = (int)v; dock.Apply("vidro"); } }),
                        AccentRow(),
                        AppAccentRow(),
                        Toggle("Contraste aumentado", "Bordas nítidas e vidro mais sólido no Dock, na barra superior, nos menus e nos painéis.", st.HighContrast, v => { st.HighContrast = v; dock.Apply("vidro"); }),
                        Toggle("Reduzir transparência", "Segue o Windows: troca o vidro por cores sólidas no Windows e no Dock.", !Native.TransparencyOn(), v => { SysInfo.SetTransparency(!v); }),
                        Segmented("Fonte", new[] { "segoe|Segoe UI (Windows)", "inter|Inter (estilo Mac)" }, st.UiFontName, v =>
                        {
                            if (v == st.UiFontName) return;
                            if (v == "inter" && !Theme.InterAvailable) { MessageBox.Show("A fonte Inter não veio junto com esta cópia do Xerife Dock.", "Xerife Dock"); Show(page); return; }
                            st.UiFontName = v; st.Save();
                            if (MessageBox.Show("A fonte nova aparece depois de reiniciar o Xerife Dock. Reiniciar agora?", "Xerife Dock", MessageBoxButton.YesNo) == MessageBoxResult.Yes) Backup.Restart();
                        }),
                        Toggle("Efeitos sonoros", "Sons curtos ao esvaziar a Lixeira, mandar um arquivo para ela, fixar e tirar um app do Dock.", st.Sounds, v => { st.Sounds = v; st.Save(); if (v) Sounds.Play("pop"); }),
                        Toggle("Sons do sistema no estilo Xerife", "Troca os sons do Windows (aviso, erro, notificação, conectar aparelho, Lixeira) por sons de vidro suaves, feitos pelo próprio Dock. Ao desligar, voltam os seus.", st.MacSounds, v => { st.MacSounds = v; st.Save(); SystemSounds2.Apply(v); if (v) Sounds.Play("vidro"); }),
                        Segmented("Ícones da barra lateral", new[] { "0|Pequenos", "1|Médios", "2|Grandes" }, st.SidebarIcons.ToString(), v => { st.SidebarIcons = int.Parse(v); st.Save(); }));
                    Card(
                        Toggle("Ícones desenhados no estilo Mac", "Arquivos, Ajustes, Calculadora, Notas, Terminal, Fotos, Mapas, Música, Paint, Calendário (mostra o dia), Relógio (mostra a hora)…", st.DrawnIcons, v => { st.DrawnIcons = v; dock.Apply("icones"); }),
                        Toggle("Cursor preto estilo Mac", "Seta preta com contorno branco, mão, texto, redimensionar e carregando no estilo do macOS. Nítido em qualquer resolução. Ao desligar, volta o cursor que você usava.", st.MacCursor, v => { st.MacCursor = v; dock.Apply("cursor"); }),
                        Toggle("Modo leve (PCs mais simples)", "Sem vidro desfocado e sem animação de janelas. Gasta menos placa de vídeo.", st.Lite, v => { st.Lite = v; dock.Apply("leve"); }));
                    content.Children.Add(new TextBlock { Text = "Estilo dos ícones", FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 4, 0, 8) });
                    var preview = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 10) };
                    foreach (var ic in new[] { DrawnIcons.Files(96), DrawnIcons.Gear(96), DrawnIcons.Notes(96), DrawnIcons.Photos(96), DrawnIcons.Music(96), DrawnIcons.Calculator(96), FolderArt.Folder(96, "down") })
                        preview.Children.Add(new Image { Source = IconLook.Apply(ic), Width = 48, Height = 48, Margin = new Thickness(4, 0, 4, 0) });
                    Card(
                        Segmented("Estilo", new[] { "padrao|Padrão", "escuro|Escuro", "transparente|Transparente", "tingido|Tingido" }, st.IconLook, v => { st.IconLook = v; dock.Apply("icones_estilo"); Show(page); }),
                        preview);
                    Hint("Como no macOS Tahoe: Escuro deixa as placas claras em grafite, Transparente vira vidro fosco e Tingido usa a cor de destaque. Vale para o Dock, o Launchpad, o Spotlight e os avisos.");
                    content.Children.Add(new TextBlock { Text = "Pastas", FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 4, 0, 8) });
                    bool allOn = WindowsIcons.AllFoldersOn();
                    Card(
                        Toggle("Ícones estilo Mac nas pastas do Windows", "Documentos, Downloads, Imagens, Músicas, Vídeos, Área de Trabalho, sua pasta pessoal, Lixeira e Este Computador. Ao desligar, voltam os ícones de antes.", st.MacFolderIcons, v => { st.MacFolderIcons = v; Cursor = Cursors.Wait; dock.Apply("icones_pastas"); Cursor = null; }),
                        ButtonRow("Pasta estilo Mac em todas as pastas", allOn ? "Ligado. Mudar de novo pede permissão de administrador." : "Troca o ícone padrão de pasta do Windows inteiro. Pede permissão de administrador.", allOn ? "Voltar ao normal…" : "Aplicar…", () => { WindowsIcons.AllFolders(!WindowsIcons.AllFoldersOn()); Show(page); }));
                    Hint("Pastas do Dock (pilhas): botão direito › Cor da pasta e Adicionar símbolo.");
                    Card(
                        ButtonRow("Ícones próprios", "Coloque PNGs com o nome do app (ex.: \"Google Chrome.png\").", "Abrir pasta", () => { Directory.CreateDirectory(IconStyle.OverrideDir); Process.Start("explorer.exe", "\"" + IconStyle.OverrideDir + "\""); }),
                        ButtonRow("Refazer ícones", "Apaga o cache e desenha os ícones de novo.", "Limpar cache", () =>
                        {
                            try { Directory.Delete(Path.Combine(Settings.Dir, "cache"), true); } catch { }
                            dock.Apply("icones");
                        }));
                    break;
                case "Papéis de Parede":
                    Card(Segmented("Versão", new[] { "auto|Automática (segue o tema)", "claro|Clara", "escuro|Escura", "horario|Dinâmico (segue o sol)" }, st.WallpaperMode, v => { st.WallpaperMode = v; st.Save(); if (st.WallpaperIndex >= 0) dock.Apply("papel"); Show(page); }));
                    Card(Segmented("Embaralhar", new[] { "nao|Não", "hora|A cada hora", "dia|Todo dia" }, st.WallpaperShuffle, v => { st.WallpaperShuffle = v; st.WallpaperShuffleKey = ""; st.Save(); if (v != "nao") { WallpaperPack.Shuffle(st); Show(page); } }));
                    Hint("Dinâmico: todos os papéis passam do claro para o escuro aos poucos, acompanhando o nascer e o pôr do sol. Os da ponte se revezam ao longo do dia: Dia, Pôr do Sol, Fim de Tarde com neblina e Noite com as luzes da ponte.");
                    Hint(WallpaperPack.Names.Length + " temas originais no estilo do macOS, de tablets e celulares, cada um em versão clara e escura, gerados na resolução exata do seu monitor. Clique para aplicar.");
                    // aplicar em: todas as Mesas e telas, só nesta Mesa ou só numa tela
                    var deskNow = VirtualDesktops.Current();
                    var screens = WallpaperPack.Screens();
                    var targets = new List<string> { "todas|Todas as Mesas e telas" };
                    if (deskNow.Id != Guid.Empty) targets.Add("mesa|Só nesta Mesa (" + deskNow.Name + ")");
                    if (screens.Count > 1) for (int s2 = 0; s2 < screens.Count; s2++) targets.Add("tela" + s2 + "|Só na " + screens[s2].Name);
                    if (!targets.Any(t => t.StartsWith(wallTarget + "|"))) wallTarget = "todas";
                    var deskMap = WallpaperPack.ParseMap(st.WallpaperDesks);
                    var screenMap = WallpaperPack.ParseMap(st.WallpaperScreens);
                    string deskKey = deskNow.Id.ToString("B");
                    string screenKey = wallTarget.StartsWith("tela") ? screens[int.Parse(wallTarget.Substring(4))].Id : null;
                    int selected;
                    if (wallTarget == "mesa") selected = deskMap.ContainsKey(deskKey) ? deskMap[deskKey] : -1;
                    else if (screenKey != null) selected = screenMap.ContainsKey(screenKey) ? screenMap[screenKey] : -1;
                    else selected = st.WallpaperIndex;
                    var targetRows = new List<FrameworkElement> { Picker("Aplicar o papel em", targets.ToArray(), wallTarget, v => { wallTarget = v; Show(page); }) };
                    if (deskMap.Count + screenMap.Count > 0)
                        targetRows.Add(ButtonRow("Papéis diferentes", deskMap.Count + " Mesa(s) e " + screenMap.Count + " tela(s) com papel próprio. As outras usam o papel geral.", "Usar o mesmo em tudo", () =>
                        { st.WallpaperDesks = ""; st.WallpaperScreens = ""; st.Save(); wallTarget = "todas"; dock.Apply("papel"); Show(page); }));
                    Card(targetRows.ToArray());
                    // em movimento, fotos da pasta e cor de destaque
                    var vids = LiveWallpaper.Bundled();
                    var vopts = new List<string> { "nada|Desligado" };
                    for (int k = 0; k < vids.Count; k++) vopts.Add("v" + k + "|" + vids[k].Key);
                    string vcur = string.IsNullOrEmpty(st.WallpaperVideo) ? "nada" : "meu";
                    for (int k = 0; k < vids.Count; k++) if (string.Equals(vids[k].Value, st.WallpaperVideo, StringComparison.OrdinalIgnoreCase)) vcur = "v" + k;
                    vopts.Add("meu|" + (vcur == "meu" ? "Meu vídeo: " + Path.GetFileName(st.WallpaperVideo) : "Um vídeo meu (MP4)…"));
                    var photosOn = !string.IsNullOrEmpty(st.WallpaperPhotos);
                    Hint("Protetor em movimento: um vídeo calmo toca no protetor de tela e, quando você volta, a imagem daquele momento vira o seu papel de parede (como o protetor aéreo do Mac).");
                    Card(
                        Picker("Protetor de tela em movimento", vopts.ToArray(), vcur, v =>
                        {
                            if (v == "nada") st.WallpaperVideo = "";
                            else if (v == "meu")
                            {
                                var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Escolha um vídeo calmo para o papel de parede", Filter = "Vídeos MP4|*.mp4;*.m4v;*.wmv|Todos os arquivos|*.*" };
                                if (dlg.ShowDialog(this) != true) { Show(page); return; }
                                st.WallpaperVideo = dlg.FileName;
                            }
                            else st.WallpaperVideo = vids[int.Parse(v.Substring(1))].Value;
                            st.Save(); dock.Apply("papel"); Show(page);
                        }),
                        ButtonRow("Fotos da minha pasta", photosOn ? st.WallpaperPhotos + " · " + WallpaperPack.PhotoFiles(st.WallpaperPhotos).Count + " fotos (trocam conforme \"Embaralhar\")" : "Use as suas fotos como papel de parede, trocando sozinhas.", photosOn ? "Parar de usar" : "Escolher pasta…", () =>
                        {
                            if (photosOn) st.WallpaperPhotos = "";
                            else
                            {
                                var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Abra qualquer foto da pasta que você quer usar", Filter = "Fotos|*.jpg;*.jpeg;*.png;*.bmp;*.webp" };
                                if (dlg.ShowDialog(this) != true) return;
                                st.WallpaperPhotos = Path.GetDirectoryName(dlg.FileName);
                                if (st.WallpaperShuffle == "nao") st.WallpaperShuffle = "hora";
                            }
                            st.WallpaperShuffleKey = ""; st.Save(); dock.Apply("papel"); Show(page);
                        }),
                        Toggle("Cor de destaque combina com o papel", "Ao trocar o papel, a cor dos menus, seleções e chaves acompanha a cor principal dele.", st.WallpaperAccent, v2 => { st.WallpaperAccent = v2; st.Save(); if (v2) dock.Apply("papel"); accent = Theme.AccentBrush; Show(page); }));
                    var grid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 8) };
                    bool darkV = WallpaperPack.DarkFor(st);
                    foreach (int i in WallpaperPack.DisplayOrder)
                    {
                        int idx = i;
                        var img = new Image { Source = WallpaperPack.Render(i, darkV, 320, 180), Stretch = Stretch.UniformToFill };
                        var frame = new Border { CornerRadius = new CornerRadius(10), ClipToBounds = true, Height = 108, Child = img,
                            BorderThickness = new Thickness(selected == i ? 3 : 0), BorderBrush = accent };
                        var cap = new TextBlock { Text = WallpaperPack.Names[i], HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0), FontWeight = selected == i ? FontWeights.SemiBold : FontWeights.Normal };
                        var cell = new StackPanel { Margin = new Thickness(6), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                        cell.Children.Add(frame); cell.Children.Add(cap);
                        cell.MouseLeftButtonUp += delegate
                        {
                            Cursor = Cursors.Wait;
                            if (wallTarget == "mesa") { deskMap[deskKey] = idx; st.WallpaperDesks = WallpaperPack.JoinMap(deskMap); if (st.WallpaperIndex < 0) st.WallpaperIndex = idx; }
                            else if (screenKey != null) { screenMap[screenKey] = idx; st.WallpaperScreens = WallpaperPack.JoinMap(screenMap); if (st.WallpaperIndex < 0) st.WallpaperIndex = idx; }
                            else st.WallpaperIndex = idx;
                            st.Save();
                            dock.Apply("papel");
                            Cursor = null;
                            Show(page);
                        };
                        grid.Children.Add(cell);
                    }
                    content.Children.Add(grid);
                    Card(
                        ButtonRow("Voltar ao meu papel de parede", string.IsNullOrEmpty(st.WallpaperOriginal) ? "O papel que você usava antes do Xerife Dock." : st.WallpaperOriginal, "Restaurar", () => { WallpaperPack.RestoreOriginal(st); Show(page); }),
                        ButtonRow("Salvar o pack completo", "Os " + (WallpaperPack.Names.Length * 2) + " papéis (" + WallpaperPack.Names.Length + " temas, claro e escuro) na resolução do seu monitor, na pasta Imagens.", "Salvar…", () =>
                        {
                            var mon1 = Native.Monitors().First().rcMonitor;
                            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Papéis de Parede Xerife Dock");
                            Cursor = Cursors.Wait;
                            int n = WallpaperPack.Export(dir, mon1.Right - mon1.Left, mon1.Bottom - mon1.Top);
                            Cursor = null;
                            Process.Start("explorer.exe", "\"" + dir + "\"");
                        }));
                    break;
                case "Barra superior":
                    Card(
                        Toggle("Mostrar a barra superior", "Menu do sistema, app ativo, menus, bandeja (⌃), Wi-Fi, bateria, som, Central de Controle e relógio.", st.ShowMenuBar, v => { st.ShowMenuBar = v; dock.Apply("barra"); }),
                        Toggle("Menus de verdade do app", "Mostra Arquivo, Editar… do próprio programa (quando ele tem menu clássico, como Bloco de Notas antigo, Notepad++, Paint.NET e o Painel de Controle). Nos outros ficam os menus padrão.", st.RealMenus, v => { st.RealMenus = v; st.Save(); dock.Apply("barra"); }),
                        Toggle("Mostrar segundos no relógio", null, st.ShowSeconds, v => { st.ShowSeconds = v; st.Save(); }),
                        SliderRow("Altura da barra", 20, 60, st.MenuBarHeight, v => v.ToString("0") + " px", v => { if ((int)v != st.MenuBarHeight) { st.MenuBarHeight = (int)v; dock.Apply("barra_layout"); } }),
                        SliderRow("Tamanho do texto", 9, 22, st.MenuBarFont, v => v.ToString("0") + " pt", v => { if ((int)v != st.MenuBarFont) { st.MenuBarFont = (int)v; dock.Apply("barra_layout"); } }));
                    Card(
                        Segmented("Fundo da barra", new[] { "reativa|Transparente", "vidro|Vidro", "solida|Sólido" }, st.MenuBarStyle, v => { st.MenuBarStyle = v; dock.Apply("barra_estilo"); }),
                        Toggle("Tocando agora", "Mostra um ícone de música quando algum app está tocando, com capa, pausar e pular faixa (Spotify, navegadores, players…).", st.MediaControl, v => { st.MediaControl = v; dock.Apply("midia"); }),
                        Toggle("Barra em todos os monitores", "Cada tela ganha a sua barra, como no macOS.", st.AllMonitors, v => { st.AllMonitors = v; dock.Apply("barras"); }));
                    Hint("Transparente (como no macOS): a barra não tem fundo sobre o papel de parede e o texto fica branco ou preto conforme a imagem. Quando uma janela é maximizada, a barra vira vidro para o texto continuar legível.");
                    content.Children.Add(new TextBlock { Text = "Itens da barra", FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 4, 0, 8) });
                    Card(OrderList(st.MenuBarItems, MenuBar.ItemIds, MenuBar.ItemNames, v => { st.MenuBarItems = v; dock.Apply("barra_itens"); }));
                    Hint("Ligue, desligue e mude a ordem (da esquerda para a direita). O relógio fica sempre no fim. Atividades e Foco só aparecem quando estão em uso.");
                    break;
                case "Central de Controle":
                    Hint("Escolha os controles e a ordem em que aparecem na Central de Controle (ícone ao lado do relógio). Os controles de tela e som e o \"Tocando agora\" ficam sempre.");
                    Card(OrderList(st.CCItems, ControlCenter.TileIds, ControlCenter.TileNames, v => { st.CCItems = v; st.Save(); }));
                    break;
                case "Notificações":
                    Card(
                        Toggle("Banners no estilo macOS", "Avisos de vidro no canto superior direito. Clique para abrir; arraste para a direita ou use o ✕ para dispensar.", st.Banners, v => { st.Banners = v; st.Save(); }),
                        Toggle("Widgets na Central", "Clima, bateria e lembretes do dia embaixo do calendário, como no macOS.", st.CenterWidgets, v => { st.CenterWidgets = v; st.Save(); }),
                        Toggle("Avisos dos outros apps na Central", "WhatsApp, e-mail, Discord, Windows… aparecem na Central de Notificações do Dock (clique no relógio). Apagar aqui apaga no Windows também.", st.AppNotifications, v => { st.AppNotifications = v; st.Save(); }),
                        Toggle("Banner também para os outros apps", "O Windows continua mostrando o aviso dele. Para ver só o do Dock, desligue os banners do Windows no botão abaixo.", st.AppBanners, v => { st.AppBanners = v; st.Save(); }),
                        SliderRow("Tempo do banner na tela", 2, 30, st.BannerSeconds, v => v.ToString("0") + " s", v => { st.BannerSeconds = (int)v; st.Save(); }));
                    Card(
                        ButtonRow("Ver um exemplo", null, "Mostrar aviso", () => Notifications.Post("Xerife Dock", "Assim ficam os avisos", "Clique para abrir, arraste para a direita ou passe o mouse e clique no ✕ para dispensar.")),
                        ButtonRow("Notificações do Windows", "Desligar os banners do Windows ou escolher quais apps avisam.", "Abrir", () => DockController.OpenUrl("ms-settings:notifications")));
                    content.Children.Add(new TextBlock { Text = "Foco", FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 4, 0, 8) });
                    Card(
                        Picker("Foco", new[] { "|Desligado" }.Concat(FocusMode.Ids.Select((id, i) => id + "|" + FocusMode.Names[i])).ToArray(), st.Focus, v => FocusMode.Set(v)),
                        Toggle("Silenciar também os avisos do Windows", "Durante o Foco o Windows não mostra avisos. Volta ao normal ao desligar o Foco ou sair do Dock.", st.FocusMutesWindows, v => { st.FocusMutesWindows = v; st.Save(); dock.Apply("foco"); }),
                        Toggle("Trocar de perfil junto com o Foco", "Se existir um perfil com o mesmo nome do Foco (ex.: \"Trabalho\" ou \"Jogo\", em Sistema › Perfis), ele é carregado ao ligar o Foco.", st.FocusProfiles, v => { st.FocusProfiles = v; st.Save(); }));
                    Hint("Com o Foco ligado, os avisos vão direto para a Central de Notificações, sem banner, e a barra superior mostra a lua. Também dá para ligar pela Central de Controle ou digitando \"np\" no Spotlight.");
                    break;
                case "Janelas":
                    Card(
                        Toggle("Encaixar ao arrastar (estilo macOS)", "Leve a janela até a borda esquerda ou direita (metade), a um canto (quarto) ou ao topo (preencher). Uma prévia mostra onde ela vai ficar. Com isso ligado, o encaixe ao arrastar do Windows fica desligado.", st.SnapDrag, v => { st.SnapDrag = v; dock.Apply("encaixe"); }),
                        Toggle("Espaço entre as janelas encaixadas", null, st.SnapMargins, v => { st.SnapMargins = v; dock.Apply("encaixe"); }),
                        Toggle("Atalhos de teclado", "Ctrl+Alt+← e → (metades), ↑ (preencher) e ↓ (centralizar).", st.SnapKeys, v => { st.SnapKeys = v; dock.Apply("encaixe"); }));
                    Hint("Também no menu Janela da barra superior: metades, quartos, preencher e centralizar. O efeito de minimizar fica em Animações.");
                    break;
                case "Área de Trabalho":
                    content.Children.Add(new TextBlock { Text = "Widgets", FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 0, 0, 8) });
                    Card(
                        Toggle("Relógio", "Relógio analógico.", HasWidget("relogio"), v => SetWidget("relogio", v)),
                        Toggle("Relógio Digital", "Hora grande, segundos, dia da semana e data.", HasWidget("relogio_digital"), v => SetWidget("relogio_digital", v)),
                        Toggle("Calendário", "O mês atual, com o dia de hoje em destaque.", HasWidget("calendario"), v => SetWidget("calendario", v)),
                        Toggle("Agenda", "Seus próximos eventos, com aviso 5 minutos antes. Clique em + para marcar.", HasWidget("agenda"), v => SetWidget("agenda", v)),
                        Toggle("Notas", "Um bilhete amarelo na Área de Trabalho. Dois cliques para escrever.", HasWidget("notas"), v => SetWidget("notas", v)),
                        Toggle("Sistema", "Uso do processador, da memória e bateria (ou disco).", HasWidget("sistema"), v => SetWidget("sistema", v)),
                        Toggle("Clima", "Temperatura agora, máxima e mínima da sua cidade.", HasWidget("clima"), v => SetWidget("clima", v)),
                        TextRow("Cidade do clima", "Ex.: São Paulo. A previsão vem do serviço gratuito Open-Meteo; só o nome da cidade é enviado.", st.WeatherCity, v => { if (v.Trim() != st.WeatherCity) { st.WeatherCity = v.Trim(); dock.Apply("widgets"); } }));
                    Hint("Os widgets ficam na Área de Trabalho, atrás das janelas. Arraste para mudar de lugar; botão direito para remover.");
                    content.Children.Add(new TextBlock { Text = "Stage Manager e Mesas", FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 4, 0, 8) });
                    Card(Toggle("Stage Manager", "As janelas que não estão em uso ficam em miniaturas ao vivo na lateral da tela. Clicar numa delas traz a janela para a frente e guarda a que estava aberta.", st.StageManager, v => { st.StageManager = v; dock.Apply("stage"); }));
                    content.Children.Add(new TextBlock { Text = "Protetor de tela e menu", FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 4, 0, 8) });
                    Card(
                        SliderRow("Protetor de tela depois de", 0, 60, st.ScreenSaverMin, v => v < 1 ? "Desligado" : v.ToString("0") + " min", v => { st.ScreenSaverMin = (int)v; st.Save(); }),
                        ButtonRow("Protetor de tela estilo macOS", "Papel de parede desfocado com data e relógio grandes. Não liga com vídeo ou música tocando. Mova o mouse ou aperte uma tecla para sair.", "Ver agora", () => { var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; t.Tick += delegate { t.Stop(); ScreenSaver.Show(); }; t.Start(); }),
                        Toggle("Menu do botão direito estilo macOS", "No espaço vazio da Área de Trabalho: Nova Pasta, Colar, Papel de Parede, Visualizar, Terminal… Shift + botão direito ou \"Mais opções do Windows\" abrem o menu original.", st.DesktopMenu, v => { st.DesktopMenu = v; st.Save(); if (v) DesktopMenu.Start(Dispatcher); else DesktopMenu.Stop(); }));
                    Card(ButtonRow("Mesas (áreas de trabalho virtuais)", "No Mission Control (" + (string.IsNullOrEmpty(st.HkMission) ? "sem atalho" : st.HkMission) + "), as Mesas aparecem no topo: clique para trocar, \"+\" para criar e botão direito para fechar.", "Abrir Mission Control", () => dock.OpenMission()));
                    break;
                case "Launchpad":
                    Card(
                        SliderRow("Tamanho dos ícones", 50, 200, st.LaunchIconPct, v => v.ToString("0") + "%", v => { st.LaunchIconPct = (int)v; st.Save(); }),
                        SliderRow("Largura do painel", 40, 100, st.LaunchWidthPct, v => v.ToString("0") + "% da tela", v => { st.LaunchWidthPct = (int)v; st.Save(); }),
                        SliderRow("Altura do painel", 40, 100, st.LaunchHeightPct, v => v.ToString("0") + "% da tela", v => { st.LaunchHeightPct = (int)v; st.Save(); }),
                        Segmented("Organização", new[] { "todos|Todos os apps", "categorias|Por categoria" }, st.LaunchView, v => { st.LaunchView = v; st.Save(); }));
                    Hint("Por categoria (como o \"Apps\" do macOS Tahoe): Internet, Comunicação, Produtividade, Criatividade, Desenvolvimento, Jogos, Entretenimento, Utilitários e Sistema. Também dá para trocar no topo do Launchpad.");
                    Card(ButtonRow("Ver como ficou", "Colunas e linhas se ajustam sozinhas ao tamanho do painel.", "Abrir Launchpad", () => dock.OpenLaunchpad()));
                    break;
                case "Animações":
                    Card(Segmented("Efeito ao minimizar janelas", new[] { "genio|Gênio", "sugar|Sugar", "escala|Escala", "nenhum|Nenhum" }, st.WindowFx, v => { st.WindowFx = v; dock.Apply("fx"); }));
                    Hint("O efeito vale ao minimizar qualquer janela e ao restaurar pelo Dock. Ao abrir e fechar, as janelas usam a animação nativa do Windows (esmaecer e zoom). Se \"Efeitos de animação\" estiver desligado no Windows (Acessibilidade) ou o Modo leve estiver ligado, as animações de janela ficam desativadas. Jogos e apps protegidos (DRM) não permitem a animação.");
                    break;
                case "Atalhos e cantos":
                    Card(
                        HotkeyRow("Spotlight", st.HkSpotlight, v => { st.HkSpotlight = v; st.Save(); }),
                        Segmented("Pesquisar ou Perguntar: assistente", AskAI.Ids.Select((id, i) => id + "|" + AskAI.Names[i]).ToArray(), st.AskAi, v => { st.AskAi = v; st.Save(); }),
                        HotkeyRow("Launchpad", st.HkLaunchpad, v => { st.HkLaunchpad = v; st.Save(); }),
                        HotkeyRow("Mission Control", st.HkMission, v => { st.HkMission = v; st.Save(); }),
                        HotkeyRow("Histórico da área de transferência", st.HkClipboard, v => { st.HkClipboard = v; st.Save(); }));
                    Hint("Clique no atalho e aperte a combinação nova (com Ctrl, Alt, Shift ou Win). Backspace desativa; Esc cancela. Se aparecer \"em uso por outro programa\" abaixo, escolha outra combinação.");
                    Card(Info(dock.HotkeyStatus));
                    Card(
                        Toggle("Histórico da área de transferência", "Guarda os últimos 30 textos copiados, só na memória (nada é gravado em disco e senhas de gerenciadores são ignoradas). Escolher um item cola no app.", st.ClipboardHistory, v => { st.ClipboardHistory = v; dock.Apply("atalhos"); Show(page); }),
                        Toggle("Atalhos estilo Mac", "Ctrl+Q encerra o app da frente (como Cmd+Q). Desligado por padrão porque alguns apps usam Ctrl+Q.", st.MacShortcuts, v => { st.MacShortcuts = v; dock.Apply("atalhos"); Show(page); }),
                        Toggle("Visualização Rápida (Espaço)", "Com um arquivo selecionado no Explorador, Espaço mostra imagem, texto ou detalhes. Espaço ou Esc fecha.", st.QuickLook, v => { st.QuickLook = v; dock.Apply("atalhos"); Show(page); }));
                    content.Children.Add(new TextBlock { Text = "Teclado de Mac", FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 4, 0, 8) });
                    Card(
                        Toggle("Alt funciona como ⌘ Command", "O Alt da esquerda fica no lugar do ⌘: Alt+C/V/X copia, cola e recorta, Alt+Z desfaz, Alt+S salva, Alt+W fecha, Alt+Q encerra o app, Alt+H oculta, Alt+← → vão ao começo/fim da linha. O AltGr (Alt da direita) continua normal.", st.AltCmd, v => { st.AltCmd = v; st.Save(); dock.Apply("atalhos"); }),
                        Toggle("Seletor de apps estilo ⌘Tab", "Alt+Tab mostra os apps abertos em ícones grandes, como no Mac. Com ele aberto: Q encerra o app escolhido, H oculta, Esc cancela.", st.MacSwitcher, v => { st.MacSwitcher = v; st.Save(); dock.Apply("atalhos"); }),
                        Toggle("Capturas de tela estilo Mac", "Alt+Shift+3: tela inteira · Alt+Shift+4: seleção (Espaço escolhe uma janela) · Alt+Shift+5: barra de captura. Aparece a miniatura no canto: clique para abrir, arraste para levar o arquivo.", st.MacShots, v => { st.MacShots = v; st.Save(); dock.Apply("atalhos"); }),
                        Picker("Salvar capturas em", new[] { "mesa|Mesa (Área de Trabalho)", "documentos|Documentos", "imagens|Imagens › Capturas de Tela", "copiar|Só copiar (área de transferência)" }, st.ShotsDir, v => { st.ShotsDir = v; st.Save(); }));
                    content.Children.Add(new TextBlock { Text = "Cantos ativos", FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 4, 0, 8) });
                    Card(
                        Picker("Canto superior esquerdo", CornerOpts, st.HotTL, v => { st.HotTL = v; st.Save(); }),
                        Picker("Canto superior direito", CornerOpts, st.HotTR, v => { st.HotTR = v; st.Save(); }),
                        Picker("Canto inferior esquerdo", CornerOpts, st.HotBL, v => { st.HotBL = v; st.Save(); }),
                        Picker("Canto inferior direito", CornerOpts, st.HotBR, v => { st.HotBR = v; st.Save(); }));
                    Hint("Encoste o mouse no canto da tela do Dock para disparar a ação.");
                    break;
                case "Sistema":
                    Card(
                        Toggle("Iniciar com o Windows", Settings.Portable ? "Versão portátil: abre a partir desta pasta." : null, DockController.IsAutostart(), v => DockController.SetAutostart(v)),
                        Toggle("Ocultar a barra de tarefas do Windows", "Fica travada oculta enquanto o Dock estiver aberto e volta ao sair. A bandeja fica no botão ⌃ da barra superior.", st.HideTaskbar, v => { st.HideTaskbar = v; dock.Apply("barra_tarefas"); }));
                    Card(
                        ButtonRow("Exportar configurações", "Apps fixados, pilhas, pastas do Launchpad, ícones próprios e ajustes.", "Exportar…", Backup.Export),
                        ButtonRow("Importar configurações", "De outro computador ou de um backup.", "Importar…", Backup.Import),
                        ButtonRow("Procurar atualizações", string.IsNullOrEmpty(st.UpdateUrl) ? "Nenhum link configurado." : st.UpdateUrl, "Verificar", () => Updater.Check(st, false)),
                        TextRow("Link de atualização", "Arquivo de texto com \"versão|link de download\" (ex.: GitHub Releases).", st.UpdateUrl, v => { st.UpdateUrl = v.Trim(); st.Save(); }));
                    var perfis = Profiles.List();
                    var rowsP = new List<FrameworkElement>
                    {
                        ButtonRow("Salvar como perfil", "Guarda os ajustes, os apps fixados, as pilhas e o Launchpad de agora (ex.: \"Trabalho\", \"Jogos\").", "Salvar…", () =>
                        {
                            string n = InputBox.Ask(this, "Salvar perfil", "Nome do perfil:", "Meu perfil");
                            if (string.IsNullOrWhiteSpace(n)) return;
                            st.Save(); Profiles.Save(n); Show(page);
                        })
                    };
                    if (perfis.Count > 0)
                    {
                        rowsP.Add(Picker("Carregar perfil", perfis.Select(x => x + "|" + x).Concat(new[] { "|Escolher…" }).ToArray(), "", v =>
                        {
                            if (v.Length == 0) return;
                            if (MessageBox.Show(this, "Carregar o perfil \"" + v + "\"?\n\nOs ajustes atuais serão trocados e o Xerife Dock vai reiniciar.", "Xerife Dock", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes) Profiles.Load(v);
                        }));
                        rowsP.Add(Picker("Apagar perfil", perfis.Select(x => x + "|" + x).Concat(new[] { "|Escolher…" }).ToArray(), "", v =>
                        {
                            if (v.Length == 0) return;
                            if (MessageBox.Show(this, "Apagar o perfil \"" + v + "\"?", "Xerife Dock", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes) { Profiles.Delete(v); Show(page); }
                        }));
                    }
                    content.Children.Add(new TextBlock { Text = "Perfis", FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 4, 0, 8) });
                    Card(rowsP.ToArray());
                    Card(
                        ButtonRow("Configurações e registros", Settings.Dir + (Settings.Portable ? "  (portátil)" : ""), "Abrir pasta", () => Process.Start("explorer.exe", "\"" + Settings.Dir + "\"")),
                        ButtonRow("Sair do Xerife Dock", "A barra de tarefas e as animações do Windows voltam ao normal.", "Sair", () => dock.Quit()));
                    if (Installer.IsInstalled() && !Settings.Portable)
                        Card(ButtonRow("Desinstalar", "Remove o Xerife Dock deste computador.", "Desinstalar…", () => Installer.Uninstall()));
                    break;
                case "Sobre":
                    var logo = new Image { Width = 96, Height = 96, Source = DrawnIcons.Launchpad(192), HorizontalAlignment = HorizontalAlignment.Left };
                    var lg = Installer.Logo(); if (lg != null) logo.Source = lg;
                    content.Children.Add(logo);
                    content.Children.Add(new TextBlock { Text = "Xerife Dock " + Version + (Settings.Portable ? " (portátil)" : ""), FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 2) });
                    content.Children.Add(new TextBlock { Text = "Dock, barra superior, Launchpad, Spotlight, Mission Control e Quick Look no estilo dos Macs atuais, para Windows 10 e 11.", Foreground = sub, TextWrapping = TextWrapping.Wrap });
                    content.Children.Add(new TextBlock { Text = "O Xerife Dock é e continua gratuito e completo, com tudo liberado. Não existe versão paga: o Pix serve só para tirar os anúncios dos patrocinadores.", Foreground = fg, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) });
                    var semAd = new TextBlock { Text = Apoio.SemAnunciosAgora ? "Sem anúncios neste PC ✓" : "Se quiser tirar os anúncios dos patrocinadores: R$ 5 no Pix (ou ative uma chave)", Foreground = accent, Cursor = Cursors.Hand, Margin = new Thickness(0, 6, 0, 0) };
                    semAd.MouseLeftButtonUp += delegate { Anuncios.OfertaSemAnuncios(); };
                    content.Children.Add(semAd);
                    content.Children.Add(new TextBlock { Text = "Criado por Xerife Tech", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 16, 0, 4) });
                    var link = new TextBlock { Text = "youtube.com/@xerifetech", Foreground = accent, Cursor = Cursors.Hand };
                    link.MouseLeftButtonUp += delegate { DockController.OpenUrl(DockController.Channel); };
                    content.Children.Add(link);
                    content.Children.Add(new TextBlock { Text = "Não é afiliado à Apple. macOS é marca registrada da Apple Inc. Os ícones e o visual são criações próprias inspiradas no estilo do macOS.", Foreground = sub, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 18, 0, 0) });
                    break;
                default:
                    ShowSystem(p);
                    break;
            }
        }

        static string Aspect(int w, int h)
        {
            double r = (double)w / h;
            if (Math.Abs(r - 32.0 / 9) < 0.08) return "32:9";
            if (Math.Abs(r - 21.0 / 9) < 0.1 || Math.Abs(r - 43.0 / 18) < 0.05) return "21:9";
            if (Math.Abs(r - 16.0 / 10) < 0.04) return "16:10";
            if (Math.Abs(r - 16.0 / 9) < 0.04) return "16:9";
            if (Math.Abs(r - 4.0 / 3) < 0.04) return "4:3";
            if (Math.Abs(r - 3.0 / 2) < 0.04) return "3:2";
            return r.ToString("0.00") + ":1";
        }

        /// <summary>Escolha por menu (para listas longas, como os cantos ativos).</summary>
        Grid Picker(string label, string[] options, string current, Action<string> set)
        {
            Func<string, string> textOf = v => { var o = options.FirstOrDefault(x => x.StartsWith(v + "|")); return o == null ? v : o.Substring(o.IndexOf('|') + 1); };
            var t = new TextBlock { Text = textOf(current) + "  ▾" };
            var b = new Border
            {
                CornerRadius = new CornerRadius(7), Padding = new Thickness(12, 5, 12, 5), Cursor = Cursors.Hand, MinWidth = 180,
                Background = new SolidColorBrush(light ? Color.FromArgb(230, 255, 255, 255) : Color.FromArgb(70, 255, 255, 255)),
                BorderBrush = line, BorderThickness = new Thickness(1), Child = t
            };
            b.MouseLeftButtonUp += delegate
            {
                var cm = Theme.NewMenu();
                foreach (var o in options)
                {
                    string val = o.Substring(0, o.IndexOf('|')), txt = o.Substring(o.IndexOf('|') + 1);
                    var mi = new MenuItem { Header = txt, IsChecked = val == current };
                    mi.Click += delegate { current = val; t.Text = txt + "  ▾"; set(val); };
                    cm.Items.Add(mi);
                }
                cm.PlacementTarget = b; cm.Placement = PlacementMode.Bottom; cm.IsOpen = true;
            };
            return Row(label, null, b);
        }

        Grid TextRow(string label, string desc, string value, Action<string> set)
        {
            var tb = new TextBox { Text = value ?? "", Width = 260, Padding = new Thickness(6, 3, 6, 3), Foreground = fg, CaretBrush = fg,
                Background = new SolidColorBrush(light ? Color.FromArgb(230, 255, 255, 255) : Color.FromArgb(50, 255, 255, 255)), BorderBrush = line };
            tb.LostFocus += delegate { set(tb.Text); };
            return Row(label, desc, tb);
        }
        // ───────── componentes ─────────
        void Card(params FrameworkElement[] rows)
        {
            var sp = new StackPanel();
            for (int i = 0; i < rows.Length; i++)
            {
                if (i > 0) sp.Children.Add(new Border { Height = 1, Background = line, Margin = new Thickness(14, 0, 14, 0) });
                sp.Children.Add(rows[i]);
            }
            content.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = card, Child = sp, Margin = new Thickness(0, 0, 0, 14) });
        }

        void Hint(string t) { content.Children.Add(new TextBlock { Text = t, Foreground = sub, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 0, 4, 14), FontSize = 12 }); }

        FrameworkElement Info(string t) { return new TextBlock { Text = t, Margin = new Thickness(16, 12, 16, 12), TextWrapping = TextWrapping.Wrap, LineHeight = 22 }; }

        Grid Row(string label, string desc, FrameworkElement control)
        {
            var g = new Grid { Margin = new Thickness(16, 10, 16, 10), MinHeight = 30 };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            texts.Children.Add(new TextBlock { Text = label });
            if (!string.IsNullOrEmpty(desc)) texts.Children.Add(new TextBlock { Text = desc, Foreground = sub, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
            g.Children.Add(texts);
            control.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(control, 1); g.Children.Add(control);
            return g;
        }

        /// <summary>Chave liga/desliga animada (estilo macOS).</summary>
        Grid Toggle(string label, string desc, bool value, Action<bool> set) { return Row(label, desc, Switch(value, set)); }

        Border Switch(bool value, Action<bool> set)
        {
            bool on = value;
            var knobT = new TranslateTransform(on ? 18 : 0, 0);
            var knob = new System.Windows.Shapes.Ellipse { Width = 20, Height = 20, Fill = Brushes.White, Margin = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = knobT,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 3, ShadowDepth = 1, Opacity = 0.3 } };
            var off = new SolidColorBrush(light ? Color.FromArgb(60, 0, 0, 0) : Color.FromArgb(70, 255, 255, 255));
            var green = st.Accent == "azul" ? new SolidColorBrush(Color.FromRgb(52, 199, 89)) : (SolidColorBrush)accent;   // azul (padrão): chaves verdes, como no macOS
            var track = new Border { Width = 42, Height = 24, CornerRadius = new CornerRadius(12), Background = on ? green : off, Child = knob, Cursor = Cursors.Hand };
            track.MouseLeftButtonUp += delegate
            {
                on = !on;
                track.Background = on ? green : off;
                knobT.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(on ? 18 : 0, TimeSpan.FromMilliseconds(160)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                set(on);
            };
            return track;
        }

        Grid Segmented(string label, string[] options, string current, Action<string> set)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var bg = new Border { CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(light ? Color.FromArgb(25, 0, 0, 0) : Color.FromArgb(40, 255, 255, 255)), Padding = new Thickness(2), Child = sp };
            var buttons = new List<Border>();
            foreach (var o in options)
            {
                string val = o.Substring(0, o.IndexOf('|')), text = o.Substring(o.IndexOf('|') + 1);
                var t = new TextBlock { Text = text, Margin = new Thickness(12, 4, 12, 4) };
                var b = new Border { Child = t, CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand, Tag = val };
                buttons.Add(b);
                sp.Children.Add(b);
            }
            Action paint = null;
            paint = () =>
            {
                foreach (var b in buttons)
                {
                    bool sel = (string)b.Tag == current;
                    b.Background = sel ? (light ? Brushes.White : new SolidColorBrush(Color.FromArgb(90, 255, 255, 255))) : Brushes.Transparent;
                    ((TextBlock)b.Child).FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal;
                }
            };
            foreach (var b in buttons)
            {
                var bb = b;
                bb.MouseLeftButtonUp += delegate { current = (string)bb.Tag; paint(); set(current); };
            }
            paint();
            return Row(label, null, bg);
        }

        Grid SliderRow(string label, double min, double max, double value, Func<double, string> fmt, Action<double> set)
        {
            var val = new TextBlock { Text = fmt(value), Foreground = sub, Width = 96, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var s = new Slider { Minimum = min, Maximum = max, Value = value, Width = 220, VerticalAlignment = VerticalAlignment.Center, IsSnapToTickEnabled = true, TickFrequency = 1,
                Background = new SolidColorBrush(light ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(50, 255, 255, 255)), Foreground = accent };
            s.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(SliderXaml));
            s.ValueChanged += (o, e) => { val.Text = fmt(e.NewValue); set(e.NewValue); };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(s); sp.Children.Add(val);
            return Row(label, null, sp);
        }

        Grid ButtonRow(string label, string desc, string button, Action click)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(7), Padding = new Thickness(14, 5, 14, 5), Cursor = Cursors.Hand,
                Background = new SolidColorBrush(light ? Color.FromArgb(230, 255, 255, 255) : Color.FromArgb(70, 255, 255, 255)),
                BorderBrush = line, BorderThickness = new Thickness(1), Child = new TextBlock { Text = button }
            };
            b.MouseLeftButtonUp += delegate { try { click(); } catch (Exception ex) { MessageBox.Show(ex.Message, "Xerife Dock"); } };
            return Row(label, desc, b);
        }

        const string SliderXaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='Slider'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='IsMoveToPointEnabled' Value='True'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'>
      <Grid Height='20'>
        <Border Height='4' CornerRadius='2' Background='{TemplateBinding Background}'/>
        <Track x:Name='PART_Track'>
          <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
            <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Height='4' CornerRadius='2' Background='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Slider}}'/></ControlTemplate></RepeatButton.Template>
          </RepeatButton></Track.DecreaseRepeatButton>
          <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>
            <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template>
          </RepeatButton></Track.IncreaseRepeatButton>
          <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
            <Ellipse Width='18' Height='18' Fill='White' Stroke='#30000000' StrokeThickness='0.6'>
              <Ellipse.Effect><DropShadowEffect BlurRadius='4' ShadowDepth='1' Opacity='0.3'/></Ellipse.Effect>
            </Ellipse>
          </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        </Track>
      </Grid>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
</ResourceDictionary>";
    }
}
