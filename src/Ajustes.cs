using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace XerifeDock
{
    /// <summary>
    /// "Ajustes do Sistema": as páginas do sistema (Wi-Fi, Som, Telas, Bateria, Geral…) que ficam ao lado das do Dock,
    /// com controles de verdade onde o Windows deixa e atalhos para a tela certa do Windows no resto.
    /// </summary>
    public partial class SettingsWindow
    {
        // grupos da barra lateral, como no macOS (uma linha divisória entre eles)
        static readonly string[][] Groups =
        {
            new[] { "Wi-Fi", "Bluetooth", "Rede" },
            new[] { "Notificações", "Som" },
            new[] { "Geral", "Aparência", "Acessibilidade", "Central de Controle", "Barra superior", "Dock", "Tamanho e escala", "Área de Trabalho", "Janelas", "Launchpad", "Animações", "Telas", "Papéis de Parede", "Bateria" },
            new[] { "Atalhos e cantos", "Privacidade e Segurança", "Usuários" },
            new[] { "Teclado", "Mouse e Trackpad", "Impressoras" },
            new[] { "Sistema", "Sobre" },
        };
        static readonly string[] Pages = Groups.SelectMany(g => g).ToArray();

        // ícone (Segoe Fluent/MDL2) e cor do quadradinho de cada página
        static readonly Dictionary<string, string[]> NavIcon = new Dictionary<string, string[]>
        {
            { "Bem-vindo", new[] { "", "#007AFF" } },
            { "Wi-Fi", new[] { "", "#007AFF" } }, { "Bluetooth", new[] { "", "#007AFF" } }, { "Rede", new[] { "", "#007AFF" } },
            { "Notificações", new[] { "", "#FF3B30" } }, { "Som", new[] { "", "#FF2D55" } },
            { "Geral", new[] { "", "#8E8E93" } }, { "Aparência", new[] { "", "#1C1C1E" } }, { "Acessibilidade", new[] { "", "#007AFF" } },
            { "Central de Controle", new[] { "", "#8E8E93" } }, { "Barra superior", new[] { "", "#5856D6" } }, { "Dock", new[] { "", "#1C1C1E" } },
            { "Tamanho e escala", new[] { "", "#30B0C7" } }, { "Área de Trabalho", new[] { "", "#34C759" } }, { "Janelas", new[] { "", "#5856D6" } },
            { "Launchpad", new[] { "", "#FF9500" } }, { "Animações", new[] { "", "#AF52DE" } }, { "Telas", new[] { "", "#007AFF" } },
            { "Papéis de Parede", new[] { "", "#30B0C7" } }, { "Bateria", new[] { "", "#34C759" } },
            { "Atalhos e cantos", new[] { "", "#8E8E93" } }, { "Privacidade e Segurança", new[] { "", "#007AFF" } }, { "Usuários", new[] { "", "#8E8E93" } },
            { "Teclado", new[] { "", "#8E8E93" } }, { "Mouse e Trackpad", new[] { "", "#8E8E93" } }, { "Impressoras", new[] { "", "#8E8E93" } },
            { "Sistema", new[] { "", "#8E8E93" } }, { "Sobre", new[] { "", "#8E8E93" } },
        };

        // palavras que a busca também encontra
        static readonly Dictionary<string, string> NavWords = new Dictionary<string, string>
        {
            { "Wi-Fi", "internet rede sem fio wifi senha conectar" }, { "Bluetooth", "fone mouse teclado sem fio parear dispositivos" },
            { "Rede", "ip ethernet cabo vpn proxy internet" }, { "Notificações", "avisos banners foco não perturbe" },
            { "Som", "volume áudio alto-falante fone mudo microfone saída entrada efeitos" },
            { "Geral", "sobre armazenamento disco itens de início inicialização data hora idioma atualização restaurar" },
            { "Aparência", "tema escuro claro cor destaque vidro translucidez ícones cursor" },
            { "Acessibilidade", "movimento transparência contraste zoom lupa narrador texto legendas" },
            { "Telas", "monitor brilho resolução escala luz noturna hdr" }, { "Papéis de Parede", "fundo plano de fundo papel parede" },
            { "Bateria", "energia economia desempenho modo de energia carregar" }, { "Atalhos e cantos", "teclas atalho cantos ativos spotlight" },
            { "Privacidade e Segurança", "localização câmera microfone antivírus firewall segurança bloqueio" },
            { "Usuários", "conta senha login foto pin" }, { "Teclado", "repetição tecla digitação layout idioma ditado emoji" },
            { "Mouse e Trackpad", "ponteiro velocidade rolagem botão touchpad clique duplo" }, { "Impressoras", "imprimir scanner impressora padrão" },
            { "Área de Trabalho", "widgets relógio clima stage manager protetor mesas" }, { "Animações", "gênio minimizar efeito" },
        };

        readonly TextBox search = new TextBox();
        string query = "";

        /// <summary>Topo da barra lateral: busca + cartão da conta (como em Ajustes do Sistema do macOS).</summary>
        FrameworkElement SidebarTop()
        {
            var sp = new StackPanel { Margin = new Thickness(10, 40, 10, 6) };
            search.Padding = new Thickness(26, 4, 8, 4); search.Foreground = fg; search.CaretBrush = fg; search.BorderThickness = new Thickness(0);
            search.Background = Brushes.Transparent; search.VerticalContentAlignment = VerticalAlignment.Center;
            var hint = new TextBlock { Text = "Pesquisar", Foreground = sub, Margin = new Thickness(27, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            var glass = new TextBlock { Text = "", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 12, Foreground = sub, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            var g = new Grid { Height = 28 };
            g.Children.Add(search); g.Children.Add(hint); g.Children.Add(glass);
            search.TextChanged += delegate { query = search.Text.Trim(); hint.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed; BuildNav(); };
            search.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { var first = Visible().FirstOrDefault(); if (first != null) { page = first; BuildNav(); Show(first); } }
                if (e.Key == Key.Escape) search.Text = "";
            };
            sp.Children.Add(new Border { CornerRadius = new CornerRadius(7), Child = g, Margin = new Thickness(0, 0, 0, 10),
                Background = new SolidColorBrush(light ? Color.FromArgb(22, 0, 0, 0) : Color.FromArgb(30, 255, 255, 255)) });

            // conta
            var acc = new Grid { Cursor = Cursors.Hand, Background = Brushes.Transparent, Margin = new Thickness(2, 0, 2, 4) };
            acc.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            acc.ColumnDefinitions.Add(new ColumnDefinition());
            acc.Children.Add(Avatar(38));
            var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            names.Children.Add(new TextBlock { Text = SysInfo.UserName, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            names.Children.Add(new TextBlock { Text = "Conta do Windows", Foreground = sub, FontSize = 11.5 });
            Grid.SetColumn(names, 1); acc.Children.Add(names);
            acc.MouseLeftButtonUp += delegate { page = "Usuários"; BuildNav(); Show(page); };
            sp.Children.Add(acc);
            return sp;
        }

        /// <summary>Foto da conta do Windows (ou as iniciais num círculo, se não houver foto).</summary>
        FrameworkElement Avatar(double size)
        {
            var img = SysInfo.AccountPicture();
            if (img != null)
                return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), ClipToBounds = true,
                    Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill } };
            string n = SysInfo.UserName.Trim();
            string ini = n.Length == 0 ? "?" : string.Concat(n.Split(new[] { ' ', '.', '_' }, StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpper(w[0])));
            return new Border
            {
                Width = size, Height = size, CornerRadius = new CornerRadius(size / 2),
                Background = new LinearGradientBrush(Color.FromRgb(160, 165, 175), Color.FromRgb(110, 115, 125), 90),
                Child = new TextBlock { Text = ini, Foreground = Brushes.White, FontSize = size * 0.4, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
        }

        IEnumerable<string> Visible()
        {
            var list = welcome ? new[] { "Bem-vindo" }.Concat(Pages) : Pages;
            if (query.Length == 0) return list;
            string q = Fold(query);
            return list.Where(p => Fold(p).Contains(q) || (NavWords.ContainsKey(p) && Fold(NavWords[p]).Contains(q)));
        }

        static string Fold(string s)
        {
            var n = s.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
            return new string(n.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
        }

        void BuildNav()
        {
            nav.Children.Clear();
            var vis = new HashSet<string>(Visible());
            var groups = welcome ? new[] { new[] { "Bem-vindo" } }.Concat(Groups) : Groups;
            bool any = false;
            foreach (var grp in groups)
            {
                var items = grp.Where(vis.Contains).ToList();
                if (items.Count == 0) continue;
                if (any) nav.Children.Add(new Border { Height = 1, Background = line, Margin = new Thickness(10, 6, 10, 6) });
                any = true;
                foreach (var p in items) nav.Children.Add(NavItem(p));
            }
            if (!any) nav.Children.Add(new TextBlock { Text = "Nenhum resultado", Foreground = sub, Margin = new Thickness(12, 8, 0, 0) });
        }

        Border NavItem(string name)
        {
            bool sel = name == page;
            var ic = NavIcon.ContainsKey(name) ? NavIcon[name] : new[] { "", "#8E8E93" };
            var col = (Color)ColorConverter.ConvertFromString(ic[1]);
            var square = new Border
            {
                Width = 22, Height = 22, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 9, 0),
                Background = new LinearGradientBrush(Lighten(col, 0.18), col, 90),
                Child = new TextBlock { Text = ic[0], FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 12.5, Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(7, 4, 10, 4) };
            sp.Children.Add(square);
            sp.Children.Add(new TextBlock { Text = name, Foreground = sel ? Brushes.White : fg, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            var b = new Border { Child = sp, CornerRadius = new CornerRadius(7), Background = sel ? accent : Brushes.Transparent, Margin = new Thickness(0, 1, 0, 1), Cursor = Cursors.Hand };
            b.MouseLeftButtonUp += delegate { page = name; BuildNav(); Show(name); };
            return b;
        }

        static Color Lighten(Color c, double k)
        {
            return Color.FromRgb((byte)(c.R + (255 - c.R) * k), (byte)(c.G + (255 - c.G) * k), (byte)(c.B + (255 - c.B) * k));
        }

        // ───────── trabalho em segundo plano (WMI, netsh…) sem travar a janela ─────────
        void Async<T>(Func<T> work, Action<T> ui)
        {
            string at = page;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                T r = default(T);
                try { r = work(); } catch (Exception ex) { Program.Log("ajustes: " + ex.Message); }
                Dispatcher.BeginInvoke(new Action(() => { if (page == at && IsLoaded) try { ui(r); } catch (Exception ex) { Program.Log("ajustes: " + ex.Message); } }));
            });
        }

        /// <summary>Um cartão cujo conteúdo chega depois (mostra "Carregando…" enquanto isso).</summary>
        StackPanel LazyCard()
        {
            var sp = new StackPanel();
            sp.Children.Add(Info("Carregando…"));
            content.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = card, Child = sp, Margin = new Thickness(0, 0, 0, 14) });
            return sp;
        }

        void Fill(StackPanel sp, IList<FrameworkElement> rows)
        {
            sp.Children.Clear();
            for (int i = 0; i < rows.Count; i++)
            {
                if (i > 0) sp.Children.Add(new Border { Height = 1, Background = line, Margin = new Thickness(14, 0, 14, 0) });
                sp.Children.Add(rows[i]);
            }
        }

        Grid Link(string label, string desc, string target)
        {
            return ButtonRow(label, desc, "Abrir…", () => SysInfo.Open(target));
        }

        void Section(string t) { content.Children.Add(new TextBlock { Text = t, FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 4, 0, 8) }); }

        Border Bar(double frac, Color c, double width)
        {
            var g = new Grid { Width = width, Height = 8 };
            g.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(light ? Color.FromArgb(30, 0, 0, 0) : Color.FromArgb(40, 255, 255, 255)) });
            g.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(c), Width = Math.Max(8, width * Math.Max(0, Math.Min(1, frac))), HorizontalAlignment = HorizontalAlignment.Left });
            return new Border { Child = g };
        }

        /// <summary>Páginas do sistema. Devolve false se a página não for daqui.</summary>
        bool ShowSystem(string p)
        {
            switch (p)
            {
                case "Wi-Fi": PageWifi(); return true;
                case "Bluetooth": PageBluetooth(); return true;
                case "Rede": PageNetwork(); return true;
                case "Som": PageSound(); return true;
                case "Geral": PageGeneral(); return true;
                case "Acessibilidade": PageAccessibility(); return true;
                case "Telas": PageDisplays(); return true;
                case "Bateria": PageBattery(); return true;
                case "Privacidade e Segurança": PagePrivacy(); return true;
                case "Usuários": PageUsers(); return true;
                case "Teclado": PageKeyboard(); return true;
                case "Mouse e Trackpad": PageMouse(); return true;
                case "Impressoras": PagePrinters(); return true;
            }
            return false;
        }

        // ───────── Wi-Fi ─────────
        void PageWifi()
        {
            var top = LazyCard();
            var list = LazyCard();
            Async(() => new object[] { Radios.Get("wifi"), NetStatus.Read() }, r =>
            {
                bool? on = (bool?)r[0]; var net = (NetStatus)r[1];
                var rows = new List<FrameworkElement>();
                if (on == null) rows.Add(Info("Este computador não tem Wi-Fi (ou o adaptador está desativado)."));
                else rows.Add(Toggle("Wi-Fi", net.WifiConnected ? "Conectado a " + net.Ssid + " · sinal " + net.Signal + "%" : (on.Value ? "Ligado, sem rede conectada" : "Desligado"),
                    on.Value, v => Radios.Set("wifi", v, () => Dispatcher.BeginInvoke(new Action(() => { if (page == "Wi-Fi") Show(page); })))));
                if (net.Ethernet) rows.Add(Info("Cabo de rede conectado (Ethernet)."));
                Fill(top, rows);
                if (on != true) { Fill(list, new FrameworkElement[] { Info("Ligue o Wi-Fi para ver as redes por perto.") }); return; }
                Async(() => Wifi.Scan(), nets =>
                {
                    var rr = new List<FrameworkElement>();
                    foreach (var n in (nets ?? new List<WifiNet>()).Take(14))
                    {
                        var nn = n;
                        string desc = (n.Connected ? "Conectado · " : n.Known ? "Rede conhecida · " : "") + "sinal " + n.Signal + "%";
                        if (n.Connected) rr.Add(Row("✓  " + n.Ssid, desc, new TextBlock { Text = "" }));
                        else rr.Add(ButtonRow(n.Ssid, desc, "Conectar", () =>
                        {
                            if (!Wifi.Connect(nn)) SysInfo.Open("ms-availablenetworks:");
                            else Async(() => { System.Threading.Thread.Sleep(3500); return 0; }, x => Show("Wi-Fi"));
                        }));
                    }
                    if (rr.Count == 0) rr.Add(Info("Nenhuma rede encontrada."));
                    Fill(list, rr);
                });
            });
            Hint("Redes novas (com senha) abrem a lista do Windows para digitar a senha.");
            Card(Link("Redes conhecidas", "Esquecer redes salvas e mudar as opções de cada uma.", "ms-settings:network-wifisettings"),
                 Link("Configurações avançadas", "Endereço, DNS, uso de dados e hardware.", "ms-settings:network-advancedsettings"));
        }

        // ───────── Bluetooth ─────────
        void PageBluetooth()
        {
            var top = LazyCard();
            Async(() => Radios.Get("bluetooth"), on =>
            {
                if (on == null) { Fill(top, new FrameworkElement[] { Info("Este computador não tem Bluetooth (ou ele está desativado no Gerenciador de Dispositivos).") }); return; }
                Fill(top, new FrameworkElement[] { Toggle("Bluetooth", on.Value ? "Ligado. Visível como \"" + Environment.MachineName + "\"." : "Desligado", on.Value,
                    v => Radios.Set("bluetooth", v, () => Dispatcher.BeginInvoke(new Action(() => { if (page == "Bluetooth") Show(page); })))) });
            });
            var devs = LazyCard();
            Async(() => SysInfo.PairedDevices(), list =>
            {
                var rows = new List<FrameworkElement>();
                foreach (var d in list ?? new List<string[]>()) rows.Add(Row(d[0], d[1], new TextBlock { Text = "" }));
                if (rows.Count == 0) rows.Add(Info("Nenhum dispositivo emparelhado."));
                Fill(devs, rows);
            });
            Card(Link("Adicionar dispositivo", "Fones, mouses, teclados, controles e celulares.", "ms-settings:bluetooth"));
        }

        // ───────── Rede ─────────
        void PageNetwork()
        {
            var sp = LazyCard();
            Async(() => NetworkInterface.GetAllNetworkInterfaces().Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .OrderByDescending(n => n.OperationalStatus == OperationalStatus.Up).ToList(), list =>
            {
                var rows = new List<FrameworkElement>();
                foreach (var n in list)
                {
                    bool up = n.OperationalStatus == OperationalStatus.Up;
                    string ip = "";
                    try { var a = n.GetIPProperties().UnicastAddresses.FirstOrDefault(x => x.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork); if (a != null) ip = a.Address.ToString(); } catch { }
                    string kind = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : n.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? "Ethernet" : n.NetworkInterfaceType.ToString();
                    var dot = new System.Windows.Shapes.Ellipse { Width = 10, Height = 10, Fill = new SolidColorBrush(up ? Color.FromRgb(52, 199, 89) : Color.FromRgb(142, 142, 147)) };
                    var t = new StackPanel { Orientation = Orientation.Horizontal };
                    t.Children.Add(dot); t.Children.Add(new TextBlock { Text = up ? "  Conectado" : "  Desconectado", Foreground = sub });
                    rows.Add(Row(n.Name + "  (" + kind + ")", n.Description + (ip.Length > 0 ? "\nEndereço IP: " + ip : ""), t));
                }
                if (rows.Count == 0) rows.Add(Info("Nenhum adaptador de rede encontrado."));
                Fill(sp, rows);
            });
            Card(Link("VPN", "Adicionar e conectar VPNs.", "ms-settings:network-vpn"),
                 Link("Proxy", "Servidor proxy manual ou automático.", "ms-settings:network-proxy"),
                 Link("Firewall", "Proteção de rede do Windows.", "windowsdefender://network"),
                 Link("Avançado", "DNS, adaptadores e redefinir a rede.", "ms-settings:network-advancedsettings"));
        }

        // ───────── Som ─────────
        void PageSound()
        {
            bool mute;
            float vol = Audio.GetVolume(out mute);
            Section("Saída");
            if (vol < 0) Card(Info("Nenhuma saída de som encontrada."));
            else Card(
                SliderRow("Volume de saída", 0, 100, Math.Round(vol * 100), v => v.ToString("0") + "%", v => Audio.SetVolume((float)(v / 100))),
                Toggle("Sem som", null, mute, v => Audio.SetMute(v)),
                Link("Dispositivo de saída", "Alto-falantes, fones e saída HDMI.", "ms-settings:sound"));
            Section("Efeitos sonoros");
            Card(
                Toggle("Efeitos sonoros do Dock", "Sons curtos ao esvaziar a Lixeira, mandar um arquivo para ela, fixar e tirar um app do Dock.", st.Sounds, v => { st.Sounds = v; st.Save(); if (v) Sounds.Play("pop"); }),
                Link("Sons de alerta do Windows", "Esquema de sons do sistema.", "mmsys.cpl,,2"),
                Link("Volume por app", "Mixer: volume de cada aplicativo.", "ms-settings:apps-volume"));
            Section("Entrada");
            Card(Link("Microfone", "Escolher o microfone e ajustar o volume de entrada.", "ms-settings:sound"));
        }

        // ───────── Geral ─────────
        void PageGeneral()
        {
            Card(
                ButtonRow("Sobre", "Nome, processador, memória, gráficos e versão do Windows.", "Abrir…", () => AboutPc.Open(dock)),
                Link("Atualização de Software", "Windows Update.", "ms-settings:windowsupdate"),
                ButtonRow("Atualizar o Xerife Dock", "Versão " + Version + ".", "Verificar", () => Updater.Check(st, false)));
            Section("Armazenamento");
            var disks = new List<FrameworkElement>();
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (!d.IsReady || d.DriveType != DriveType.Fixed) continue;
                    double total = d.TotalSize, free = d.TotalFreeSpace;
                    string lbl = (string.IsNullOrEmpty(d.VolumeLabel) ? "Disco Local" : d.VolumeLabel) + " (" + d.Name.TrimEnd('\\') + ")";
                    var sp = new StackPanel();
                    double used = 1 - free / total;
                    sp.Children.Add(Bar(used, used > 0.9 ? Color.FromRgb(255, 59, 48) : used > 0.75 ? Color.FromRgb(255, 149, 0) : ((SolidColorBrush)accent).Color, 220));
                    disks.Add(Row(lbl, SysInfo.Size(free) + " disponíveis de " + SysInfo.Size(total), sp));
                }
                catch { }
            }
            disks.Add(Link("Gerenciar armazenamento", "Limpeza, Sensor de Armazenamento e apps grandes.", "ms-settings:storagesense"));
            Card(disks.ToArray());

            Section("Itens de Início");
            var items = StartupItems.List();
            var rowsS = new List<FrameworkElement>();
            foreach (var it in items)
            {
                var item = it;
                if (item.CanToggle) rowsS.Add(Toggle(item.Name, item.Where, item.Enabled, v => StartupItems.Set(item, v)));
                else rowsS.Add(Row(item.Name, item.Where + (item.Enabled ? "" : " · desativado"), new TextBlock { Text = item.Enabled ? "Ativo" : "", Foreground = sub }));
            }
            rowsS.Add(Link("Todos os apps de inicialização", "Lista completa do Windows (inclui apps da Microsoft Store).", "ms-settings:startupapps"));
            Card(rowsS.ToArray());
            Hint("Os itens do seu usuário podem ser ligados e desligados aqui. Os do computador todo precisam da lista do Windows (pede administrador).");

            Section("Mais");
            Card(
                Row("Data e Hora", DateTime.Now.ToString("dddd, d 'de' MMMM 'de' yyyy, HH:mm"), new TextBlock()),
                Link("Ajustar data, hora e fuso", null, "ms-settings:dateandtime"),
                Link("Idioma e Região", "Idioma do Windows, formatos e teclado.", "ms-settings:regionlanguage"),
                Link("Compartilhamento", "Compartilhamento por Proximidade e dispositivos próximos.", "ms-settings:crossdevice"),
                Link("Transferir ou Redefinir", "Recuperação e restaurar o Windows.", "ms-settings:recovery"));
        }

        // ───────── Acessibilidade ─────────
        void PageAccessibility()
        {
            Section("Visão");
            Card(
                Toggle("Reduzir movimento", "Desliga as animações do Windows e do Dock (gênio, ampliação e transições).", !SysInfo.ClientAnimations, v => { SysInfo.ClientAnimations = !v; dock.Apply("fx"); }),
                Toggle("Reduzir transparência", "Troca o vidro por cores sólidas no Windows e no Dock.", !Native.TransparencyOn(), v => { SysInfo.SetTransparency(!v); }),
                Toggle("Contraste aumentado", "Bordas nítidas e vidro mais sólido no Dock, na barra superior, nos menus e nos painéis.", st.HighContrast, v => { st.HighContrast = v; dock.Apply("vidro"); }),
                Link("Temas de alto contraste", "Temas de contraste do Windows (o Dock acompanha).", "ms-settings:easeofaccess-highcontrast"),
                Link("Tamanho do texto", "Deixa o texto maior em todo o Windows.", "ms-settings:easeofaccess-display"),
                ButtonRow("Zoom (Lupa)", "Win + e Win − para aproximar e afastar.", "Ligar", () => SysInfo.Run("magnify.exe", "")),
                Link("Filtros de cor", "Para daltonismo e tons de cinza.", "ms-settings:easeofaccess-colorfilter"),
                ButtonRow("Narrador", "Lê a tela em voz alta (Ctrl+Win+Enter).", "Ligar", () => SysInfo.Run("narrator.exe", "")));
            Section("Audição");
            Card(ButtonRow("Legendas ao Vivo", "Legenda qualquer áudio do PC (Windows 11).", "Ligar", () => Keys.Press(Keys.Win, Keys.Ctrl, (byte)'L')),
                 Link("Áudio mono", "Junta os canais esquerdo e direito.", "ms-settings:easeofaccess-audio"));
            Section("Motor");
            Card(ButtonRow("Teclado na Tela", null, "Abrir", () => SysInfo.Run("osk.exe", "")),
                 Link("Controle por voz", "Comandos de voz para o Windows.", "ms-settings:easeofaccess-speechrecognition"),
                 Link("Teclas de aderência e filtro", null, "ms-settings:easeofaccess-keyboard"));
        }

        // ───────── Telas ─────────
        void PageDisplays()
        {
            int br = Brightness.Get();
            var rows = new List<FrameworkElement>();
            if (br >= 0) rows.Add(SliderRow("Brilho", 0, 100, br, v => v.ToString("0") + "%", v => Brightness.Set((int)v)));
            rows.Add(Link("Luz Noturna", "Cores mais quentes à noite (como o Night Shift).", "ms-settings:nightlight"));
            rows.Add(Link("HDR", "Cores e brilho de alto alcance (se o monitor suportar).", "ms-settings:display-hdr"));
            Card(rows.ToArray());
            Section("Monitores");
            var mons = new List<FrameworkElement>();
            var dpi = VisualTreeHelper.GetDpi(this);
            int i = 1;
            foreach (var m in Native.Monitors())
            {
                int w = m.rcMonitor.Right - m.rcMonitor.Left, h = m.rcMonitor.Bottom - m.rcMonitor.Top;
                mons.Add(Row("Monitor " + i + ((m.dwFlags & 1) != 0 ? " (principal)" : ""), w + " × " + h + " · " + Aspect(w, h), new TextBlock { Text = i == 1 ? "Escala " + Math.Round(dpi.DpiScaleX * 100) + "%" : "", Foreground = sub }));
                i++;
            }
            mons.Add(Link("Organizar, resolução e escala", null, "ms-settings:display"));
            mons.Add(ButtonRow("Espelhar ou estender", "Win+P", "Abrir", () => Keys.Press(Keys.Win, (byte)'P')));
            Card(mons.ToArray());
        }

        // ───────── Bateria / Energia ─────────
        void PageBattery()
        {
            int pct, mins; bool chg;
            if (Power.Battery(out pct, out chg, out mins))
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(Bar(pct / 100.0, pct <= 20 ? Color.FromRgb(255, 59, 48) : Color.FromRgb(52, 199, 89), 160));
                sp.Children.Add(new TextBlock { Text = "  " + pct + "%", VerticalAlignment = VerticalAlignment.Center });
                Card(Row("Nível da bateria", chg ? "Carregando (na tomada)" : mins > 0 ? "Cerca de " + (mins / 60) + " h " + (mins % 60) + " min restantes" : "Na bateria", sp),
                     Link("Economia de bateria", "Liga sozinha com pouca carga.", "ms-settings:batterysaver"),
                     Link("Uso da bateria por app", null, "ms-settings:batterysaver-usagedetails"));
            }
            else Card(Info("Computador de mesa: sem bateria. Os modos de energia abaixo continuam valendo."));

            var mode = PowerMode.Get();
            if (mode != null)
                Card(Segmented("Modo de Energia", new[] { "baixo|Economia", "auto|Equilibrado", "alto|Desempenho" }, mode, v => PowerMode.Set(v)));
            Hint("Economia gasta menos energia; Desempenho deixa o processador mais rápido e gasta mais.");
            Card(Link("Tela e suspensão", "Quando desligar a tela e suspender.", "ms-settings:powersleep"),
                 Link("Opções de energia avançadas", "Planos de energia do Painel de Controle.", "powercfg.cpl"));
        }

        // ───────── Privacidade e Segurança ─────────
        void PagePrivacy()
        {
            Section("Privacidade");
            Card(Link("Serviços de Localização", null, "ms-settings:privacy-location"),
                 Link("Câmera", "Quais apps podem usar a câmera.", "ms-settings:privacy-webcam"),
                 Link("Microfone", "Quais apps podem usar o microfone.", "ms-settings:privacy-microphone"),
                 Link("Arquivos e pastas", "Documentos, imagens e downloads.", "ms-settings:privacy-documents"),
                 Link("Análise e melhorias", "Diagnóstico enviado à Microsoft.", "ms-settings:privacy-feedback"));
            Section("Segurança");
            Card(Link("Segurança do Windows", "Antivírus, firewall e proteção de apps.", "windowsdefender:"),
                 Link("Bloqueio de Tela", "Imagem, tempo e aplicativos na tela de bloqueio.", "ms-settings:lockscreen"),
                 Link("Opções de entrada", "Senha, PIN, Windows Hello e bloqueio dinâmico.", "ms-settings:signinoptions"),
                 Link("Encontrar Meu Dispositivo", null, "ms-settings:findmydevice"),
                 Link("Criptografia do dispositivo", "BitLocker / criptografia do disco.", "ms-settings:deviceencryption"));
        }

        // ───────── Usuários ─────────
        void PageUsers()
        {
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16) };
            head.Children.Add(Avatar(64));
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            t.Children.Add(new TextBlock { Text = SysInfo.UserName, FontSize = 18, FontWeight = FontWeights.SemiBold });
            t.Children.Add(new TextBlock { Text = (SysInfo.IsAdmin ? "Administrador" : "Usuário padrão") + " · " + Environment.MachineName, Foreground = sub });
            head.Children.Add(t);
            Card(head);
            Card(Link("Suas informações", "Foto e conta.", "ms-settings:yourinfo"),
                 Link("Senha e opções de entrada", null, "ms-settings:signinoptions"),
                 Link("Outros usuários", "Adicionar pessoas a este computador.", "ms-settings:otherusers"),
                 Link("Família", null, "ms-settings:family-group"),
                 Link("Contas de e-mail", null, "ms-settings:emailandaccounts"));
        }

        // ───────── Teclado ─────────
        void PageKeyboard()
        {
            Card(
                SliderRow("Repetição de tecla", 0, 31, SysInfo.KeyRepeat, v => v <= 4 ? "Lenta" : v >= 27 ? "Rápida" : Math.Round(v / 31 * 100) + "%", v => SysInfo.KeyRepeat = (int)v),
                SliderRow("Espera para repetir", 0, 3, 3 - SysInfo.KeyDelay, v => v == 0 ? "Longa" : v == 3 ? "Curta" : "Média", v => SysInfo.KeyDelay = 3 - (int)v));
            Card(ButtonRow("Atalhos do Dock", "Spotlight, Launchpad, Mission Control e cantos ativos.", "Abrir", () => GoTo("Atalhos e cantos")),
                 Link("Layout e idioma do teclado", "ABNT2, US-Internacional…", "ms-settings:regionlanguage"),
                 ButtonRow("Ditado", "Fale para digitar (Win+H).", "Iniciar", () => Keys.Press(Keys.Win, (byte)'H')),
                 ButtonRow("Emojis e Símbolos", "Win + .", "Abrir", () => Keys.Press(Keys.Win, Keys.Period)),
                 Link("Digitação", "Correção automática e sugestões.", "ms-settings:typing"));
        }

        // ───────── Mouse e Trackpad ─────────
        void PageMouse()
        {
            Section("Mouse");
            Card(
                SliderRow("Velocidade do ponteiro", 1, 20, SysInfo.MouseSpeed, v => v.ToString("0"), v => SysInfo.MouseSpeed = (int)v),
                SliderRow("Linhas por rolagem", 1, 15, SysInfo.WheelLines, v => v.ToString("0"), v => SysInfo.WheelLines = (int)v),
                SliderRow("Velocidade do clique duplo", 200, 900, 1100 - SysInfo.DoubleClick, v => (1100 - v).ToString("0") + " ms", v => SysInfo.DoubleClick = 1100 - (int)v),
                Toggle("Botão principal à direita", "Para canhotos.", SysInfo.SwapButtons, v => SysInfo.SwapButtons = v),
                Toggle("Cursor preto estilo Mac", null, st.MacCursor, v => { st.MacCursor = v; dock.Apply("cursor"); }));
            Section("Trackpad");
            Card(
                Toggle("Gestos de três dedos do Mac", "↑ Mission Control · ↓ janelas do app da frente · ← → troca de Mesa. Precisa de touchpad de precisão.", st.Gestures, v => { st.Gestures = v; st.Save(); dock.Apply("gestos"); }),
                Link("Desligar os gestos de três dedos do Windows", "Em \"Gestos com três dedos\", escolha \"Nada\" para não acontecerem as duas coisas juntas.", "ms-settings:devices-touchpad"));
            Card(Link("Gestos e rolagem do touchpad", "Rolagem natural (direção), toque para clicar e gestos com 4 dedos.", "ms-settings:devices-touchpad"));
        }

        // ───────── Impressoras ─────────
        void PagePrinters()
        {
            var sp = LazyCard();
            Async(() => SysInfo.Printers(), list =>
            {
                var rows = new List<FrameworkElement>();
                foreach (var pr in list ?? new List<string[]>())
                {
                    string name = pr[0];
                    if (pr[1] == "1") rows.Add(Row(name, "Impressora padrão", new TextBlock { Text = "✓", Foreground = accent }));
                    else rows.Add(ButtonRow(name, pr[2] == "1" ? "Offline" : null, "Tornar padrão", () => { SysInfo.SetDefaultPrinter(name); Show("Impressoras"); }));
                }
                if (rows.Count == 0) rows.Add(Info("Nenhuma impressora instalada."));
                Fill(sp, rows);
            });
            Card(Link("Adicionar impressora ou scanner", null, "ms-settings:printers"));
        }
    }

    // ───────── Informações e ajustes do sistema ─────────
    public static class SysInfo
    {
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfo")] static extern bool SpiGet(uint a, uint p, ref int v, uint w);
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfo")] static extern bool SpiSet(uint a, uint p, IntPtr v, uint w);
        [DllImport("user32.dll")] static extern uint GetDoubleClickTime();
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        const uint Save = 3;   // SPIF_UPDATEINIFILE | SPIF_SENDCHANGE

        static int GetI(uint a) { int v = 0; SpiGet(a, 0, ref v, 0); return v; }

        public static int KeyRepeat { get { return GetI(0x000A); } set { SpiSet(0x000B, (uint)value, IntPtr.Zero, Save); } }
        public static int KeyDelay { get { return GetI(0x0016); } set { SpiSet(0x0017, (uint)value, IntPtr.Zero, Save); } }
        public static int MouseSpeed { get { int v = GetI(0x0070); return v < 1 ? 10 : v; } set { SpiSet(0x0071, 0, (IntPtr)value, Save); } }
        public static int WheelLines { get { int v = GetI(0x0068); return v < 1 ? 3 : v; } set { SpiSet(0x0069, (uint)value, IntPtr.Zero, Save); } }
        public static int DoubleClick { get { return (int)GetDoubleClickTime(); } set { SpiSet(0x0020, (uint)value, IntPtr.Zero, Save); } }
        public static bool SwapButtons { get { return GetSystemMetrics(23) != 0; } set { SpiSet(0x0021, value ? 1u : 0u, IntPtr.Zero, Save); } }
        public static bool ClientAnimations { get { return GetI(0x1042) != 0; } set { SpiSet(0x1043, 0, (IntPtr)(value ? 1 : 0), Save); } }

        public static void SetTransparency(bool on)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    k.SetValue("EnableTransparency", on ? 1 : 0, RegistryValueKind.DWord);
                ThemeMode.Broadcast();
            }
            catch { }
        }

        public static bool IsAdmin
        {
            get { try { return new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator) || AdminGroup(); } catch { return false; } }
        }
        static bool AdminGroup()
        {
            var id = System.Security.Principal.WindowsIdentity.GetCurrent();
            return id.Groups != null && id.Groups.Any(g => g.Value == "S-1-5-32-544");
        }

        static string userName;
        /// <summary>Nome de exibição do usuário (o nome completo, quando o Windows tiver).</summary>
        public static string UserName
        {
            get
            {
                if (userName != null) return userName;
                userName = Environment.UserName;
                try
                {
                    var sb = new System.Text.StringBuilder(256); int n = 256;
                    if (GetUserNameEx(3 /*NameDisplay*/, sb, ref n) && sb.Length > 0) userName = sb.ToString();
                }
                catch { }
                return userName;
            }
        }
        [DllImport("secur32.dll", CharSet = CharSet.Unicode)] static extern bool GetUserNameEx(int fmt, System.Text.StringBuilder name, ref int size);

        static BitmapSource picture; static bool pictureTried;
        public static BitmapSource AccountPicture()
        {
            if (pictureTried) return picture;
            pictureTried = true;
            try
            {
                string sid = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
                string path = null;
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\" + sid))
                    if (k != null) foreach (var n in new[] { "Image192", "Image240", "Image96", "Image448" }) { var v = k.GetValue(n) as string; if (v != null && File.Exists(v)) { path = v; break; } }
                if (path == null)
                {
                    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\AccountPictures");
                    if (Directory.Exists(dir)) path = Directory.GetFiles(dir).Where(f => f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)).OrderByDescending(File.GetLastWriteTime).FirstOrDefault();
                }
                if (path == null) return null;
                var bi = new BitmapImage();
                bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelWidth = 192; bi.UriSource = new Uri(path); bi.EndInit(); bi.Freeze();
                picture = bi;
            }
            catch { picture = null; }
            return picture;
        }

        public static string Size(double bytes)
        {
            double gb = bytes / 1e9;
            return gb >= 1000 ? (gb / 1000).ToString("0.##") + " TB" : gb >= 100 ? gb.ToString("0") + " GB" : gb.ToString("0.#") + " GB";
        }

        public static void Open(string target)
        {
            try
            {
                if (target.EndsWith(".cpl") || target.Contains(".cpl,")) Process.Start("control.exe", target);
                else Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            }
            catch (Exception ex) { Program.Log("abrir " + target + ": " + ex.Message); }
        }

        public static void Run(string exe, string args)
        {
            try { Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true }); } catch (Exception ex) { Program.Log(exe + ": " + ex.Message); }
        }

        static string Wmi(string cls, string prop, string where = null)
        {
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT " + prop + " FROM " + cls + (where == null ? "" : " WHERE " + where)))
                    foreach (ManagementObject o in s.Get()) { var v = o[prop]; if (v != null && v.ToString().Trim().Length > 0) return v.ToString().Trim(); }
            }
            catch { }
            return "";
        }

        /// <summary>Ficha do computador (lenta: rodar fora da thread da interface).</summary>
        public class Spec { public string Model = "", Cpu = "", Gpu = "", Os = "", Serial = "", Disk = ""; public double RamGb; }
        static Spec spec;
        public static Spec Read()
        {
            if (spec != null) return spec;
            var s = new Spec();
            string maker = Wmi("Win32_ComputerSystem", "Manufacturer"), model = Wmi("Win32_ComputerSystem", "Model");
            if (maker.ToLowerInvariant().Contains("to be filled") || maker.ToLowerInvariant().Contains("system manufacturer")) maker = "";
            if (model.ToLowerInvariant().Contains("to be filled") || model.ToLowerInvariant().Contains("system product")) model = Wmi("Win32_BaseBoard", "Product");
            s.Model = (maker.Length > 0 && !model.StartsWith(maker) ? maker + " " : "") + model;
            s.Cpu = System.Text.RegularExpressions.Regex.Replace(Wmi("Win32_Processor", "Name"), @"\s+", " ").Replace("(R)", "").Replace("(TM)", "").Replace(" CPU", "");
            try
            {
                using (var q = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                    s.Gpu = string.Join(" + ", q.Get().Cast<ManagementObject>().Select(o => (o["Name"] ?? "").ToString()).Where(n => n.Length > 0 && !n.Contains("Basic") && !n.Contains("Virtual") && !n.Contains("Parsec")).Distinct().ToArray());
            }
            catch { }
            double ram; if (double.TryParse(Wmi("Win32_ComputerSystem", "TotalPhysicalMemory"), out ram)) s.RamGb = ram / (1024.0 * 1024 * 1024);
            string cap = Wmi("Win32_OperatingSystem", "Caption").Replace("Microsoft ", "");
            string disp = "";
            try { using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) if (k != null) disp = (k.GetValue("DisplayVersion") ?? "").ToString(); } catch { }
            int build = Environment.OSVersion.Version.Build;
            if (build >= 22000) cap = cap.Replace("Windows 10", "Windows 11");
            s.Os = cap + (disp.Length > 0 ? " " + disp : "") + " (build " + build + ")";
            s.Serial = Wmi("Win32_BIOS", "SerialNumber");
            if (s.Serial.ToLowerInvariant().Contains("filled") || s.Serial.ToLowerInvariant().Contains("default") || s.Serial == "0") s.Serial = "";
            try
            {
                var sys = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                s.Disk = (string.IsNullOrEmpty(sys.VolumeLabel) ? "Disco Local" : sys.VolumeLabel) + " (" + sys.Name.TrimEnd('\\') + ")";
            }
            catch { }
            spec = s;
            return s;
        }

        public static List<string[]> PairedDevices()
        {
            var list = new List<string[]>();
            using (var s = new ManagementObjectSearcher("SELECT Name, Status, PNPClass FROM Win32_PnPEntity WHERE PNPClass = 'Bluetooth' OR PNPClass = 'AudioEndpoint'"))
                foreach (ManagementObject o in s.Get())
                {
                    string n = (o["Name"] ?? "").ToString(), cls = (o["PNPClass"] ?? "").ToString(), st = (o["Status"] ?? "").ToString();
                    if (cls == "AudioEndpoint") continue;
                    if (n.Length == 0 || n.Contains("Bluetooth") || n.Contains("Enumerator") || n.Contains("Microsoft") || n.Contains("Adapter") || n.Contains("Radio") || n.Contains("RFCOMM") || n.Contains("LE ") || n.Contains("Generic")) continue;
                    list.Add(new[] { n, st == "OK" ? "Emparelhado" : "Não conectado" });
                }
            return list.GroupBy(x => x[0]).Select(g => g.First()).ToList();
        }

        public static List<string[]> Printers()
        {
            var list = new List<string[]>();
            using (var s = new ManagementObjectSearcher("SELECT Name, Default, WorkOffline FROM Win32_Printer"))
                foreach (ManagementObject o in s.Get())
                    list.Add(new[] { (o["Name"] ?? "").ToString(), true.Equals(o["Default"]) ? "1" : "0", true.Equals(o["WorkOffline"]) ? "1" : "0" });
            return list.OrderByDescending(x => x[1]).ToList();
        }

        public static void SetDefaultPrinter(string name)
        {
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT * FROM Win32_Printer WHERE Name = '" + name.Replace("\\", "\\\\").Replace("'", "\\'") + "'"))
                    foreach (ManagementObject o in s.Get()) o.InvokeMethod("SetDefaultPrinter", null);
            }
            catch (Exception ex) { Program.Log("impressora: " + ex.Message); }
        }
    }

    /// <summary>Rádios do Windows (Wi-Fi e Bluetooth) ligar/desligar.</summary>
    public static class Radios
    {
        public static bool? Get(string kind)
        {
            try { return Read(kind); } catch { return null; }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static bool? Read(string kind)
        {
            var k = kind == "wifi" ? Windows.Devices.Radios.RadioKind.WiFi : Windows.Devices.Radios.RadioKind.Bluetooth;
            foreach (var r in WinRtWait.Await(Windows.Devices.Radios.Radio.GetRadiosAsync()))
                if (r.Kind == k) return r.State == Windows.Devices.Radios.RadioState.On;
            return null;
        }

        public static void Set(string kind, bool on, Action done)
        {
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try { Write(kind, on); } catch (Exception ex) { Program.Log("rádio " + kind + ": " + ex.Message); }
                if (kind == "bluetooth") Bluetooth.On = Get("bluetooth");
                if (done != null) done();
            });
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Write(string kind, bool on)
        {
            var k = kind == "wifi" ? Windows.Devices.Radios.RadioKind.WiFi : Windows.Devices.Radios.RadioKind.Bluetooth;
            WinRtWait.Await(Windows.Devices.Radios.Radio.RequestAccessAsync());
            foreach (var r in WinRtWait.Await(Windows.Devices.Radios.Radio.GetRadiosAsync()))
                if (r.Kind == k) WinRtWait.Await(r.SetStateAsync(on ? Windows.Devices.Radios.RadioState.On : Windows.Devices.Radios.RadioState.Off));
        }
    }

    /// <summary>Modo de energia do Windows 10/11 (Economia / Equilibrado / Desempenho), o mesmo da tela de Energia.</summary>
    public static class PowerMode
    {
        [DllImport("powrprof.dll")] static extern uint PowerGetEffectiveOverlayScheme(out Guid g);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveOverlayScheme(Guid g);
        static readonly Guid Low = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a"), High = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");

        /// <summary>"baixo" | "auto" | "alto", ou null se o Windows não tiver modos de energia.</summary>
        public static string Get()
        {
            try { Guid g; if (PowerGetEffectiveOverlayScheme(out g) != 0) return "auto"; return g == Low ? "baixo" : g == High ? "alto" : "auto"; }
            catch { return null; }
        }

        public static void Set(string v)
        {
            try { PowerSetActiveOverlayScheme(v == "baixo" ? Low : v == "alto" ? High : Guid.Empty); }
            catch (Exception ex) { Program.Log("modo de energia: " + ex.Message); }
        }
    }

    /// <summary>Apps que abrem com o Windows (Executar do registro e pasta Inicializar).</summary>
    public static class StartupItems
    {
        public class Item { public string Name, Where, Key; public bool Enabled, CanToggle, Folder; }
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ApprovedRun = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string ApprovedFolder = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

        static bool Approved(RegistryKey root, string path, string name)
        {
            try
            {
                using (var k = root.OpenSubKey(path))
                {
                    var b = k == null ? null : k.GetValue(name) as byte[];
                    return b == null || b.Length == 0 || (b[0] & 1) == 0;   // 02 = ligado, 03 = desligado
                }
            }
            catch { return true; }
        }

        public static List<Item> List()
        {
            var list = new List<Item>();
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Run))
                    if (k != null) foreach (var n in k.GetValueNames()) if (n.Length > 0) list.Add(new Item { Name = n, Where = "Seu usuário", Key = n, CanToggle = true, Enabled = Approved(Registry.CurrentUser, ApprovedRun, n) });
            }
            catch { }
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(Run))
                    if (k != null) foreach (var n in k.GetValueNames()) if (n.Length > 0) list.Add(new Item { Name = n, Where = "Todos os usuários", Key = n, Enabled = Approved(Registry.LocalMachine, ApprovedRun, n) });
            }
            catch { }
            try
            {
                string dir = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                foreach (var f in Directory.GetFiles(dir).Where(f => !f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)))
                {
                    string fn = Path.GetFileName(f);
                    list.Add(new Item { Name = Path.GetFileNameWithoutExtension(f), Where = "Pasta Inicializar", Key = fn, Folder = true, CanToggle = true, Enabled = Approved(Registry.CurrentUser, ApprovedFolder, fn) });
                }
            }
            catch { }
            return list.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static void Set(Item it, bool on)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(it.Folder ? ApprovedFolder : ApprovedRun))
                {
                    var b = new byte[12];
                    b[0] = (byte)(on ? 2 : 3);
                    if (!on) { var ft = BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()); Array.Copy(ft, 0, b, 4, 8); }
                    k.SetValue(it.Key, b, RegistryValueKind.Binary);
                }
                it.Enabled = on;
            }
            catch (Exception ex) { Program.Log("inicialização: " + ex.Message); }
        }
    }

    /// <summary>"Sobre este PC" no estilo "Sobre Este Mac": janela pequena com a ficha do computador.</summary>
    public class AboutPc : Window
    {
        static AboutPc open;

        public static void Open(DockController dock)
        {
            if (open != null && open.IsLoaded) { open.Activate(); return; }
            open = new AboutPc(dock);
            open.Show();
            open.Activate();
        }

        readonly StackPanel body = new StackPanel { Margin = new Thickness(28, 8, 28, 22) };

        AboutPc(DockController dock)
        {
            bool light = Theme.Light;
            Title = "Sobre este PC";
            Width = 300; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = Theme.UiFont; FontSize = 12;
            var fg = new SolidColorBrush(light ? Color.FromArgb(235, 0, 0, 0) : Color.FromArgb(245, 255, 255, 255));
            var sub = new SolidColorBrush(light ? Color.FromArgb(140, 0, 0, 0) : Color.FromArgb(150, 255, 255, 255));
            Foreground = fg;
            Background = Native.IsWin11 ? Brushes.Transparent : new SolidColorBrush(light ? Color.FromRgb(243, 243, 246) : Color.FromRgb(32, 32, 36));
            System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome { CaptionHeight = 32, GlassFrameThickness = Native.IsWin11 ? new Thickness(-1) : new Thickness(0), ResizeBorderThickness = new Thickness(0), UseAeroCaptionButtons = true });
            SourceInitialized += delegate
            {
                var h = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                var src = System.Windows.Interop.HwndSource.FromHwnd(h);
                if (src != null && Native.IsWin11) src.CompositionTarget.BackgroundColor = Colors.Transparent;
                int dark = light ? 0 : 1; Native.DwmSetWindowAttribute(h, 20, ref dark, 4);
                int mica = 2; Native.DwmSetWindowAttribute(h, 38, ref mica, 4);
                Native.SetWindowLong(h, -16, Native.GetWindowLong(h, -16) & ~0x10000 & ~0x20000);   // sem maximizar/minimizar
            };
            Content = body;

            // computador desenhado (tela com o papel de parede do Dock)
            var screen = new Border { Width = 132, Height = 84, CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(4), BorderBrush = new SolidColorBrush(Color.FromRgb(30, 30, 32)), ClipToBounds = true };
            try { screen.Background = new ImageBrush(WallpaperPack.Render(Math.Max(0, dock.St.WallpaperIndex), WallpaperPack.DarkFor(dock.St), 264, 168)) { Stretch = Stretch.UniformToFill }; }
            catch { screen.Background = new LinearGradientBrush(Color.FromRgb(0, 122, 255), Color.FromRgb(175, 82, 222), 45); }
            var standLeg = new Border { Width = 26, Height = 12, Background = new SolidColorBrush(Color.FromRgb(190, 192, 198)) };
            var standFoot = new Border { Width = 54, Height = 4, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Color.FromRgb(170, 172, 178)) };
            var pc = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 14) };
            pc.Children.Add(screen); pc.Children.Add(standLeg); pc.Children.Add(standFoot);
            body.Children.Add(pc);

            var name = new TextBlock { Text = Environment.MachineName, FontSize = 20, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
            var model = new TextBlock { Text = "", Foreground = sub, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 16) };
            body.Children.Add(name); body.Children.Add(model);
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            body.Children.Add(grid);
            Action<string, string> add = (k, v) =>
            {
                if (string.IsNullOrEmpty(v)) return;
                int r = grid.RowDefinitions.Count;
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var a = new TextBlock { Text = k, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 2, 10, 2) };
                var b = new TextBlock { Text = v, Foreground = sub, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) };
                Grid.SetRow(a, r); Grid.SetRow(b, r); Grid.SetColumn(b, 1);
                grid.Children.Add(a); grid.Children.Add(b);
            };
            add("Carregando", "…");
            var more = new Border { CornerRadius = new CornerRadius(7), Padding = new Thickness(14, 5, 14, 5), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0), Cursor = Cursors.Hand,
                Background = new SolidColorBrush(light ? Color.FromArgb(230, 255, 255, 255) : Color.FromArgb(70, 255, 255, 255)), BorderBrush = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128)), BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = "Mais Informações…" } };
            more.MouseLeftButtonUp += delegate { Close(); dock.OpenSettings("Geral"); };
            body.Children.Add(more);
            body.Children.Add(new TextBlock { Text = "Xerife Dock " + SettingsWindow.Version, Foreground = sub, FontSize = 10.5, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0) });

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                var s = SysInfo.Read();
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    grid.Children.Clear(); grid.RowDefinitions.Clear();
                    model.Text = s.Model.Length > 0 ? s.Model : "Computador com Windows";
                    add("Processador", s.Cpu);
                    add("Gráficos", s.Gpu);
                    add("Memória", s.RamGb > 0 ? Math.Round(s.RamGb) + " GB" : "");
                    add("Disco", s.Disk);
                    add("Nº de série", s.Serial);
                    add("Windows", s.Os);
                }));
            });
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
        }
    }
}
