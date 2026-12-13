using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace XerifeDock
{
    // ───────────────────────── encaixe de janelas (estilo macOS Sequoia) ─────────────────────────
    public static class WindowTiler
    {
        /// <summary>preencher | centro | esquerda | direita | cima | baixo | q1 q2 q3 q4 (quartos)</summary>
        public static void Tile(IntPtr h, string how)
        {
            if (h == IntPtr.Zero) return;
            if (Native.IsZoomed(h) || Native.IsIconic(h)) Native.ShowWindow(h, Native.SW_RESTORE);
            var w = Native.MonitorOf(h).rcWork;
            RECT cur; Native.GetWindowRect(h, out cur);
            var t = Target(w, how, cur);
            int x = t.Left, y = t.Top, cw = t.Right - t.Left, ch = t.Bottom - t.Top;
            // compensa a borda invisível do Windows 10/11 para encostar de verdade
            RECT vis;
            if (how != "centro" && Native.DwmGetWindowAttributeRect(h, 9, out vis, Marshal.SizeOf(typeof(RECT))) == 0)
            {
                x -= vis.Left - cur.Left; y -= vis.Top - cur.Top;
                cw += (vis.Left - cur.Left) + (cur.Right - vis.Right); ch += (vis.Top - cur.Top) + (cur.Bottom - vis.Bottom);
            }
            Native.SetWindowPos(h, IntPtr.Zero, x, y, cw, ch, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        }

        /// <summary>Espaço entre as janelas encaixadas (px; 0 = encostadas, como no Windows).</summary>
        public static int Margin = 0;

        /// <summary>Retângulo visível da janela encaixada dentro da área de trabalho "w".</summary>
        public static RECT Target(RECT w, string how, RECT cur)
        {
            int W = w.Right - w.Left, H = w.Bottom - w.Top, x = w.Left, y = w.Top, cw = W, ch = H;
            switch (how)
            {
                case "esquerda": cw = W / 2; break;
                case "direita": x += W / 2; cw = W - W / 2; break;
                case "cima": ch = H / 2; break;
                case "baixo": y += H / 2; ch = H - H / 2; break;
                case "q1": cw = W / 2; ch = H / 2; break;
                case "q2": x += W / 2; cw = W - W / 2; ch = H / 2; break;
                case "q3": y += H / 2; cw = W / 2; ch = H - H / 2; break;
                case "q4": x += W / 2; y += H / 2; cw = W - W / 2; ch = H - H / 2; break;
                case "centro":
                    cw = Math.Min(cur.Right - cur.Left, W); ch = Math.Min(cur.Bottom - cur.Top, H);
                    x = w.Left + (W - cw) / 2; y = w.Top + (H - ch) / 2; break;
            }
            int m = how == "centro" ? 0 : Margin / 2;
            return new RECT { Left = x + m, Top = y + m, Right = x + cw - m, Bottom = y + ch - m };
        }
    }

    // ───────────────────────── atualizações ─────────────────────────
    /// <summary>Lê um arquivo de texto no link configurado: "1.0.1|https://link-do-download".</summary>
    public static class Updater
    {
        public static void Check(Settings st, bool silent)
        {
            if (string.IsNullOrWhiteSpace(st.UpdateUrl))
            {
                if (!silent) MessageBox.Show("Nenhum link de atualização configurado ainda.\n\nQuando houver um lugar onde as versões novas forem publicadas, coloque o link em Configurações › Sistema.", "Xerife Dock");
                return;
            }
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                string text = null;
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    using (var wc = new WebClient { Encoding = Encoding.UTF8 }) text = wc.DownloadString(st.UpdateUrl);
                }
                catch (Exception ex) { if (!silent) Application.Current.Dispatcher.BeginInvoke(new Action(() => MessageBox.Show("Não foi possível verificar: " + ex.Message, "Xerife Dock"))); return; }
                Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                {
                    var parts = (text ?? "").Trim().Split('|');
                    Version remote, local = new Version(SettingsWindow.Version);
                    if (parts.Length >= 1 && Version.TryParse(parts[0].Trim(), out remote) && remote > local)
                    {
                        if (MessageBox.Show("Há uma versão nova do Xerife Dock: " + remote + "\n\nAbrir a página de download?", "Atualização disponível", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes && parts.Length > 1)
                            DockController.OpenUrl(parts[1].Trim());
                    }
                    else if (!silent) MessageBox.Show("Você já está com a versão mais nova (" + local + ").", "Xerife Dock");
                }));
            });
        }
    }

    // ───────────────────────── exportar / importar ─────────────────────────
    public static class Backup
    {
        public static void Export()
        {
            var dlg = new Microsoft.Win32.SaveFileDialog { FileName = "XerifeDock-config.zip", Filter = "Configurações do Xerife Dock (*.zip)|*.zip" };
            if (dlg.ShowDialog() != true) return;
            if (File.Exists(dlg.FileName)) File.Delete(dlg.FileName);
            using (var zip = ZipFile.Open(dlg.FileName, ZipArchiveMode.Create))
                foreach (var f in Directory.GetFiles(Settings.Dir, "*", SearchOption.AllDirectories))
                {
                    string rel = f.Substring(Settings.Dir.Length).TrimStart('\\');
                    if (rel.StartsWith("cache") || rel.StartsWith("papel_dinamico") || rel.EndsWith(".log") || rel.StartsWith("estado_")) continue;
                    zip.CreateEntryFromFile(f, rel);
                }
            MessageBox.Show("Configurações exportadas para:\n" + dlg.FileName, "Xerife Dock");
        }

        public static void Import()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Configurações do Xerife Dock (*.zip)|*.zip" };
            if (dlg.ShowDialog() != true) return;
            using (var zip = ZipFile.OpenRead(dlg.FileName))
                foreach (var e in zip.Entries)
                {
                    if (string.IsNullOrEmpty(e.Name)) continue;
                    string dest = Path.GetFullPath(Path.Combine(Settings.Dir, e.FullName));
                    if (!dest.StartsWith(Path.GetFullPath(Settings.Dir), StringComparison.OrdinalIgnoreCase)) continue;   // segurança: só dentro da pasta
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    e.ExtractToFile(dest, true);
                }
            MessageBox.Show("Configurações importadas. O Xerife Dock vai reiniciar.", "Xerife Dock");
            Restart();
        }

        public static void Restart()
        {
            string exe = Process.GetCurrentProcess().MainModule.FileName;
            Process.Start(new ProcessStartInfo("cmd.exe", "/c timeout /t 2 /nobreak >nul & start \"\" \"" + exe + "\"") { CreateNoWindow = true, UseShellExecute = false });
            Application.Current.Shutdown();
        }
    }

    // ───────────────────────── perfis ─────────────────────────
    /// <summary>Conjuntos de ajustes salvos com nome ("Trabalho", "Jogos"…), para trocar tudo de uma vez.</summary>
    public static class Profiles
    {
        static string Root { get { return Path.Combine(Settings.Dir, "perfis"); } }
        static readonly string[] files = { "config.ini", "fixados.txt", "pilhas.txt", "pastas_launchpad.txt", "launchpad_ordem.txt", "widgets_posicao.txt" };

        static string Clean(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, ' ');
            name = name.Replace('|', ' ').Trim().TrimEnd('.');
            return name.Length > 40 ? name.Substring(0, 40).Trim() : name;
        }

        public static System.Collections.Generic.List<string> List()
        {
            var l = new System.Collections.Generic.List<string>();
            try { if (Directory.Exists(Root)) foreach (var d in Directory.GetDirectories(Root)) l.Add(Path.GetFileName(d)); } catch { }
            l.Sort(StringComparer.CurrentCultureIgnoreCase);
            return l;
        }

        public static void Save(string name)
        {
            name = Clean(name);
            if (name.Length == 0) return;
            string dir = Path.Combine(Root, name);
            Directory.CreateDirectory(dir);
            foreach (var f in files)
            {
                string src = Path.Combine(Settings.Dir, f), dst = Path.Combine(dir, f);
                if (File.Exists(src)) File.Copy(src, dst, true); else if (File.Exists(dst)) File.Delete(dst);
            }
        }

        public static void Load(string name) { Load(name, false); }

        /// <param name="keepFocus">true ao trocar de Foco: o perfil novo mantém o Foco ligado.</param>
        public static void Load(string name, bool keepFocus)
        {
            string focus = DockController.Instance != null ? DockController.Instance.St.Focus : "";
            string dir = Path.Combine(Root, Clean(name));
            if (!File.Exists(Path.Combine(dir, "config.ini"))) { MessageBox.Show("Perfil não encontrado.", "Xerife Dock"); return; }
            foreach (var f in files)
            {
                string src = Path.Combine(dir, f), dst = Path.Combine(Settings.Dir, f);
                if (File.Exists(src)) File.Copy(src, dst, true); else if (File.Exists(dst)) File.Delete(dst);
            }
            if (keepFocus) { var s = Settings.Load(); s.Focus = focus; s.Save(); }
            Backup.Restart();
        }

        public static void Delete(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(Root, Clean(name)));
            if (!dir.StartsWith(Path.GetFullPath(Root) + "\\", StringComparison.OrdinalIgnoreCase)) return;   // só dentro da pasta de perfis
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
    }

    // ───────────────────────── Central de Notificações ─────────────────────────
    /// <summary>Painel do relógio: data grande, calendário do mês e atalhos (notificações e widgets do Windows).</summary>
    public class NotificationCenter : GlassPopup
    {
        DateTime month;
        static readonly CultureInfo pt = new CultureInfo("pt-BR");

        readonly HashSet<string> expanded = new HashSet<string>();

        public NotificationCenter() : base("Central de Notificações")
        {
            Width = 380; SizeToContent = SizeToContent.Height;
            Notifications.Changed += delegate { Dispatcher.BeginInvoke(new Action(() => { if (IsVisible) Build(); })); };
        }

        public void ShowAt(Rect anchor)
        {
            month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            Build();
            Left = Math.Max(SystemParameters.VirtualScreenLeft, anchor.Right - Width - 8);
            Top = anchor.Top + 6;
            Present(new Point(1, 0));
        }

        /// <summary>Avisos agrupados por app (o mais recente em cima, os outros "empilhados" até clicar).</summary>
        FrameworkElement NoticeList()
        {
            var sp = new StackPanel();
            var head = new Grid { Margin = new Thickness(4, 0, 4, 8) };
            head.Children.Add(new TextBlock { Text = FocusMode.Active ? "Notificações · Foco: " + FocusMode.Name : "Notificações", Foreground = Fg, FontWeight = FontWeights.SemiBold, FontSize = 14 });
            if (Notifications.Items.Count > 0)
                head.Children.Add(new Border { HorizontalAlignment = HorizontalAlignment.Right, Child = Clickable(new TextBlock { Text = "Limpar tudo", Foreground = Sub, Margin = new Thickness(8, 2, 8, 2) }, () => { expanded.Clear(); Notifications.Clear(); }, 7) });
            sp.Children.Add(head);
            if (Notifications.Items.Count == 0)
            {
                sp.Children.Add(new TextBlock { Text = "Nenhuma notificação", Foreground = Sub, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 14) });
                return sp;
            }
            foreach (var g in Notifications.Items.GroupBy(n => n.App).OrderByDescending(g => g.Max(n => n.Time)).Take(8))
            {
                var list = g.OrderByDescending(n => n.Time).ToList();
                bool open = expanded.Contains(g.Key) || list.Count == 1;
                if (list.Count > 1 && open)
                {
                    var gh = new Grid { Margin = new Thickness(6, 2, 4, 4) };
                    gh.Children.Add(new TextBlock { Text = g.Key, Foreground = Fg, FontWeight = FontWeights.SemiBold, FontSize = 12 });
                    string app = g.Key;
                    var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                    btns.Children.Add(Clickable(new TextBlock { Text = "Mostrar menos", Foreground = Sub, FontSize = 11.5, Margin = new Thickness(6, 1, 6, 1) }, () => { expanded.Remove(app); Build(); }, 6));
                    btns.Children.Add(Clickable(new TextBlock { Text = "✕", Foreground = Sub, FontSize = 11, Margin = new Thickness(6, 1, 6, 1) }, () => { expanded.Remove(app); Notifications.Clear(app); }, 6));
                    gh.Children.Add(btns);
                    sp.Children.Add(gh);
                }
                foreach (var n in open ? list.Take(10) : list.Take(1))
                {
                    var card = Card(n);
                    if (!open)
                    {
                        // pilha: mostra a ponta das outras notificações por baixo
                        var stack = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                        stack.Children.Add(new Border { Margin = new Thickness(14, 14, 14, -7), CornerRadius = new CornerRadius(16), Background = new SolidColorBrush(Color.FromArgb(28, 128, 128, 128)) });
                        card.Margin = new Thickness(0); card.Tag = "pilha";
                        stack.Children.Add(card);
                        string app = g.Key;
                        sp.Children.Add(Clickable(stack, () => { expanded.Add(app); Build(); }, 18));
                        sp.Children.Add(new TextBlock { Text = (list.Count - 1) + (list.Count == 2 ? " notificação a mais" : " notificações a mais"), Foreground = Sub, FontSize = 11, Margin = new Thickness(14, -4, 0, 8) });
                    }
                    else sp.Children.Add(card);
                }
            }
            return sp;
        }

        Border Card(Notice n)
        {
            var g = new Grid { Margin = new Thickness(12, 10, 12, 10) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var img = new Image { Source = n.Icon, Width = 32, Height = 32, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            g.Children.Add(img);
            var t = new StackPanel();
            var h = new Grid();
            h.Children.Add(new TextBlock { Text = n.App, Foreground = Sub, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 70, 0) });
            var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            right.Children.Add(new TextBlock { Text = Notifications.Ago(n.Time), Foreground = Sub, FontSize = 11 });
            var x = new TextBlock { Text = "✕", Foreground = Sub, FontSize = 10.5, Margin = new Thickness(8, 0, 0, 0), Cursor = Cursors.Hand };
            x.MouseLeftButtonUp += (s, e) => { e.Handled = true; Notifications.Remove(n); };
            right.Children.Add(x);
            h.Children.Add(right);
            t.Children.Add(h);
            t.Children.Add(new TextBlock { Text = n.Title, Foreground = Fg, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            if (!string.IsNullOrEmpty(n.Body)) t.Children.Add(new TextBlock { Text = n.Body, Foreground = Fg, Opacity = 0.85, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, MaxHeight = 52, TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(t, 1); g.Children.Add(t);
            var b = new Border { CornerRadius = new CornerRadius(16), Child = g, Margin = new Thickness(0, 0, 0, 8), Cursor = Cursors.Hand,
                Background = new SolidColorBrush(Theme.Light ? Color.FromArgb(150, 255, 255, 255) : Color.FromArgb(46, 255, 255, 255)) };
            b.MouseLeftButtonUp += (s, e) => { if (e.Handled || (b.Tag as string) == "pilha") return; e.Handled = true; Dismiss(); Notifications.Open(n); };
            return b;
        }

        void Build()
        {
            var outer = new StackPanel { Margin = new Thickness(14, 14, 14, 10) };
            outer.Children.Add(NoticeList());
            var sp = new StackPanel { Margin = new Thickness(4, 4, 4, 0) };
            outer.Children.Add(new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 12, 14, 8), Child = sp,
                Background = new SolidColorBrush(Theme.Light ? Color.FromArgb(120, 255, 255, 255) : Color.FromArgb(34, 255, 255, 255)) });
            var today = DateTime.Now;
            string wd = today.ToString("dddd", pt);
            sp.Children.Add(new TextBlock { Text = char.ToUpper(wd[0]) + wd.Substring(1), Foreground = new SolidColorBrush(Color.FromRgb(255, 69, 58)), FontWeight = FontWeights.SemiBold });
            sp.Children.Add(new TextBlock { Text = today.ToString("d 'de' MMMM 'de' yyyy", pt), Foreground = Fg, FontSize = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) });

            var head = new Grid { Margin = new Thickness(0, 4, 0, 6) };
            string mt = month.ToString("MMMM yyyy", pt);
            head.Children.Add(new TextBlock { Text = char.ToUpper(mt[0]) + mt.Substring(1), Foreground = Fg, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            var nav = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            nav.Children.Add(Clickable(new TextBlock { Text = "‹", Foreground = Fg, FontSize = 18, Margin = new Thickness(10, 0, 10, 2) }, () => { month = month.AddMonths(-1); Build(); }));
            nav.Children.Add(Clickable(new TextBlock { Text = "Hoje", Foreground = Sub, Margin = new Thickness(6, 3, 6, 3) }, () => { month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1); Build(); }));
            nav.Children.Add(Clickable(new TextBlock { Text = "›", Foreground = Fg, FontSize = 18, Margin = new Thickness(10, 0, 10, 2) }, () => { month = month.AddMonths(1); Build(); }));
            head.Children.Add(nav);
            sp.Children.Add(head);

            var grid = new UniformGrid { Columns = 7 };
            foreach (var d in new[] { "D", "S", "T", "Q", "Q", "S", "S" })
                grid.Children.Add(new TextBlock { Text = d, Foreground = Sub, FontSize = 11, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 4) });
            int skip = (int)month.DayOfWeek;
            for (int i = 0; i < skip; i++) grid.Children.Add(new Border());
            for (int d = 1; d <= DateTime.DaysInMonth(month.Year, month.Month); d++)
            {
                bool isToday = month.Year == today.Year && month.Month == today.Month && d == today.Day;
                var t = new TextBlock { Text = d.ToString(), Foreground = isToday ? Brushes.White : Fg, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                grid.Children.Add(new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = isToday ? new SolidColorBrush(Color.FromRgb(255, 69, 58)) : Brushes.Transparent, Child = t, Margin = new Thickness(1) });
            }
            sp.Children.Add(grid);

            if (DockController.Instance == null || DockController.Instance.St.CenterWidgets) outer.Children.Add(Widgets());

            var more = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            more.Children.Add(Row("Notificações do Windows", "Win+N", () => { Dismiss(); Keys.Press(Keys.Win, (byte)'N'); }));
            more.Children.Add(Row("Configurações de notificações…", null, () => { Dismiss(); DockController.Instance.OpenSettings("Notificações"); }));
            more.Children.Add(Row("Ajustar data e hora…", null, () => { Dismiss(); Process.Start(new ProcessStartInfo("ms-settings:dateandtime") { UseShellExecute = true }); }));
            outer.Children.Add(more);
            Root.Children.Clear();
            RECT w; RECT m = Native.PrimaryMonitor(out w);
            double dpi = (m.Right - m.Left) / SystemParameters.PrimaryScreenWidth;
            Root.Children.Add(new ScrollViewer { Content = outer, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = (w.Bottom - w.Top) / dpi / Math.Max(1, UiScale) * 0.86 });
        }

        // ── widgets da Central (como no macOS): clima, bateria e lembretes do dia ──
        Brush WidgetBg { get { return new SolidColorBrush(Theme.Light ? Color.FromArgb(120, 255, 255, 255) : Color.FromArgb(34, 255, 255, 255)); } }

        Border Tile(UIElement child, double h)
        {
            return new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 10, 14, 10), Height = h, Background = WidgetBg, Child = child };
        }

        FrameworkElement Widgets()
        {
            var st = DockController.Instance.St;
            var root = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) }); row.ColumnDefinitions.Add(new ColumnDefinition());

            // clima: cor do céu conforme o tempo
            var wsp = new StackPanel();
            Brush sky = new LinearGradientBrush(Color.FromRgb(72, 139, 230), Color.FromRgb(38, 92, 184), 90);
            if (string.IsNullOrWhiteSpace(st.WeatherCity))
            {
                wsp.Children.Add(new TextBlock { Text = "Clima", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold });
                wsp.Children.Add(new TextBlock { Text = "Clique para escolher a cidade", Foreground = Brushes.White, Opacity = 0.85, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });
            }
            else
            {
                var wi = Weather.Get(st.WeatherCity, () => Dispatcher.BeginInvoke(new Action(() => { if (IsVisible) Build(); })));
                bool night = DateTime.Now.Hour < 6 || DateTime.Now.Hour >= 18;
                if (night) sky = new LinearGradientBrush(Color.FromRgb(36, 44, 92), Color.FromRgb(14, 18, 44), 90);
                else if (wi != null && wi.Ok && (wi.Desc.Contains("Chuva") || wi.Desc.Contains("Nublado") || wi.Desc.Contains("Garoa"))) sky = new LinearGradientBrush(Color.FromRgb(120, 134, 156), Color.FromRgb(74, 86, 108), 90);
                wsp.Children.Add(new TextBlock { Text = wi != null && wi.Ok ? wi.City : st.WeatherCity, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                wsp.Children.Add(new TextBlock { Text = wi != null && wi.Ok ? Math.Round(wi.Temp) + "°" : "…", Foreground = Brushes.White, FontSize = 32, FontWeight = FontWeights.Light, Margin = new Thickness(0, -2, 0, -2) });
                wsp.Children.Add(new TextBlock { Text = wi == null ? "Carregando" : wi.Ok ? wi.Desc + " · " + Math.Round(wi.Max) + "° " + Math.Round(wi.Min) + "°" : wi.Desc, Foreground = Brushes.White, Opacity = 0.9, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis });
            }
            var weather = Tile(wsp, 108); weather.Background = sky;
            row.Children.Add(Clickable(weather, () =>
            {
                string c = InputBox.Ask(this, "Clima", "Cidade para o clima:", st.WeatherCity);
                if (c != null) { st.WeatherCity = c.Trim(); st.Save(); Build(); }
            }, 16));

            // bateria (ou energia na tomada)
            var bsp = new StackPanel();
            int pct; bool chg; int left;
            bool hasBat = Power.Battery(out pct, out chg, out left);
            bsp.Children.Add(new TextBlock { Text = hasBat ? "Bateria" : "Energia", Foreground = Fg, FontWeight = FontWeights.SemiBold });
            var ring = new Grid { Width = 52, Height = 52, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) };
            ring.Children.Add(new System.Windows.Shapes.Ellipse { Stroke = new SolidColorBrush(Color.FromArgb(50, 128, 128, 128)), StrokeThickness = 5 });
            double frac = hasBat ? pct / 100.0 : 1;
            var arcColor = !hasBat || chg ? Color.FromRgb(48, 209, 88) : pct <= 20 ? Color.FromRgb(255, 69, 58) : Color.FromRgb(48, 209, 88);
            var arc = new System.Windows.Shapes.Path { Stroke = new SolidColorBrush(arcColor), StrokeThickness = 5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            double a = Math.Min(359.9, frac * 360) * Math.PI / 180, r = 23.5;
            var fig = new PathFigure { StartPoint = new Point(26, 26 - r) };
            fig.Segments.Add(new ArcSegment(new Point(26 + r * Math.Sin(a), 26 - r * Math.Cos(a)), new Size(r, r), 0, a > Math.PI, SweepDirection.Clockwise, true));
            arc.Data = new PathGeometry(new[] { fig });
            ring.Children.Add(arc);
            ring.Children.Add(new TextBlock { Text = hasBat ? (chg ? "⚡" : pct + "%") : "🔌", Foreground = Fg, FontSize = hasBat && !chg ? 12 : 16, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            var brow = new StackPanel { Orientation = Orientation.Horizontal };
            brow.Children.Add(ring);
            brow.Children.Add(new TextBlock { Text = !hasBat ? "Na tomada" : chg ? pct + "%\nCarregando" : left > 0 ? pct + "%\n" + (left / 60) + "h" + (left % 60).ToString("00") + " restantes" : pct + "%", Foreground = Sub, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 6, 0, 0) });
            bsp.Children.Add(brow);
            var bat = Tile(bsp, 108);
            Grid.SetColumn(bat, 2);
            row.Children.Add(bat);
            root.Children.Add(row);

            // lembretes do dia
            var rsp = new StackPanel();
            var rh = new Grid();
            rh.Children.Add(new TextBlock { Text = "Lembretes", Foreground = new SolidColorBrush(Color.FromRgb(255, 159, 10)), FontWeight = FontWeights.SemiBold });
            rh.Children.Add(new Border { HorizontalAlignment = HorizontalAlignment.Right, Child = Clickable(new TextBlock { Text = "+ Novo", Foreground = Sub, Margin = new Thickness(6, 1, 6, 1) }, () =>
            {
                string t = InputBox.Ask(this, "Lembretes", "Novo lembrete:", "");
                if (!string.IsNullOrWhiteSpace(t)) { var l = Reminders.Load(); l.Add(new Reminders.Item { Text = t.Trim() }); Reminders.Save(l); Build(); }
            }, 6) });
            rsp.Children.Add(rh);
            var items = Reminders.Load();
            if (items.Count == 0) rsp.Children.Add(new TextBlock { Text = "Nada para hoje.", Foreground = Sub, FontSize = 12, Margin = new Thickness(0, 6, 0, 2) });
            foreach (var it in items.Take(8))
            {
                var item = it;
                var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
                var dot = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1.5), Margin = new Thickness(0, 0, 8, 0),
                    BorderBrush = new SolidColorBrush(item.Done ? Color.FromRgb(255, 159, 10) : Color.FromArgb(150, 128, 128, 128)),
                    Background = item.Done ? new SolidColorBrush(Color.FromRgb(255, 159, 10)) : Brushes.Transparent };
                line.Children.Add(dot);
                var tb = new TextBlock { Text = item.Text, Foreground = Fg, Opacity = item.Done ? 0.5 : 1, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 280 };
                if (item.Done) tb.TextDecorations = TextDecorations.Strikethrough;
                line.Children.Add(tb);
                rsp.Children.Add(Clickable(line, () => { item.Done = !item.Done; Reminders.Save(items); Build(); }, 6));
            }
            if (items.Any(i => i.Done))
                rsp.Children.Add(new Border { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0), Child = Clickable(new TextBlock { Text = "Limpar concluídos", Foreground = Sub, FontSize = 11.5, Margin = new Thickness(4, 1, 4, 1) }, () => { Reminders.Save(items.Where(i => !i.Done).ToList()); Build(); }, 6) });
            root.Children.Add(new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 10, 14, 12), Background = WidgetBg, Child = rsp });
            return root;
        }

        FrameworkElement Row(string text, string hint, Action a)
        {
            var g = new Grid { Margin = new Thickness(8, 6, 8, 6) };
            g.Children.Add(new TextBlock { Text = text, Foreground = Fg });
            if (hint != null) g.Children.Add(new TextBlock { Text = hint, Foreground = Sub, HorizontalAlignment = HorizontalAlignment.Right });
            return Clickable(g, a, 7);
        }
    }

    /// <summary>Lembretes simples da Central de Notificações (ficam em "lembretes.txt" na pasta de dados).</summary>
    public static class Reminders
    {
        public class Item { public string Text = ""; public bool Done; }
        static string File_ { get { return Path.Combine(Settings.Dir, "lembretes.txt"); } }

        public static List<Item> Load()
        {
            var l = new List<Item>();
            try
            {
                if (File.Exists(File_))
                    foreach (var line in File.ReadAllLines(File_, Encoding.UTF8))
                        if (line.Length > 2 && line[1] == '|') l.Add(new Item { Done = line[0] == '1', Text = line.Substring(2) });
            }
            catch { }
            return l;
        }

        public static void Save(List<Item> l)
        {
            try { Directory.CreateDirectory(Settings.Dir); File.WriteAllLines(File_, l.Select(i => (i.Done ? "1|" : "0|") + i.Text.Replace("\r", " ").Replace("\n", " ")), new UTF8Encoding(false)); }
            catch (Exception ex) { Program.Log("Lembretes: " + ex.Message); }
        }
    }

    // ───────────────────────── Quick Look ─────────────────────────
    /// <summary>Visualização rápida: Espaço com um arquivo selecionado no Explorador (imagem, texto ou detalhes).</summary>
    public class QuickLook : GlassPopup
    {
        static readonly string[] imgExt = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tif", ".tiff", ".ico", ".webp", ".heic" };
        static readonly string[] txtExt = { ".txt", ".md", ".log", ".ini", ".csv", ".json", ".xml", ".html", ".htm", ".css", ".js", ".ts", ".cs", ".py", ".bat", ".ps1", ".cmd", ".yml", ".yaml", ".srt", ".cfg" };
        string path;

        public QuickLook() : base("Visualização Rápida") { }

        public void ShowFile(string p)
        {
            path = p;
            var mon = Native.Monitors().First().rcMonitor;
            double dpi = (mon.Right - mon.Left) / SystemParameters.PrimaryScreenWidth;
            double sw = (mon.Right - mon.Left) / dpi, sh = (mon.Bottom - mon.Top) / dpi;
            Width = Math.Round(sw * 0.55); Height = Math.Round(sh * 0.7);
            Left = mon.Left / dpi + (sw - Width) / 2; Top = mon.Top / dpi + (sh - Height) / 2;

            var dock = new DockPanel { Margin = new Thickness(14) };
            var top = new Grid { Margin = new Thickness(4, 0, 4, 10) };
            top.Children.Add(new TextBlock { Text = Path.GetFileName(p.TrimEnd('\\')), Foreground = Fg, FontWeight = FontWeights.SemiBold, FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 160, 0) });
            var open = Clickable(new TextBlock { Text = "Abrir com o app padrão", Foreground = Fg, Margin = new Thickness(10, 4, 10, 4) }, () => { Dismiss(); try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { } }, 7);
            open.HorizontalAlignment = HorizontalAlignment.Right;
            open.Background = HoverBrush;
            top.Children.Add(open);
            DockPanel.SetDock(top, Dock.Top);
            dock.Children.Add(top);
            dock.Children.Add(Body(p));
            Root.Children.Clear();
            Root.Children.Add(dock);
            Present(new Point(0.5, 0.5));
        }

        FrameworkElement Body(string p)
        {
            string ext = Path.GetExtension(p).ToLowerInvariant();
            try
            {
                if (File.Exists(p) && imgExt.Contains(ext))
                {
                    BitmapSource b;
                    if (ext == ".ico")
                    {
                        // .ico tem várias resoluções: usa a maior
                        var dec = BitmapDecoder.Create(new Uri(p), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                        b = dec.Frames.OrderByDescending(f => f.PixelWidth).First();
                    }
                    else
                    {
                        var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelWidth = 1600; bi.UriSource = new Uri(p); bi.EndInit();
                        b = bi;
                    }
                    b.Freeze();
                    // imagens pequenas ficam no tamanho real (sem esticar e borrar), como no macOS
                    var img = new Image { Source = b, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    return img;
                }
                if (File.Exists(p) && txtExt.Contains(ext))
                {
                    string text;
                    using (var r = new StreamReader(p, Encoding.UTF8, true)) { var buf = new char[65536]; int n = r.Read(buf, 0, buf.Length); text = new string(buf, 0, n); }
                    return new ScrollViewer
                    {
                        Content = new TextBlock { Text = text, Foreground = Fg, FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6) },
                        VerticalScrollBarVisibility = ScrollBarVisibility.Auto
                    };
                }
            }
            catch { }
            // detalhes: ícone grande, tamanho e data
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new Image { Source = IconLoader.Load(p, 256), Width = 160, Height = 160 });
            string info;
            if (Directory.Exists(p)) info = "Pasta · " + SafeCount(p) + " itens";
            else { var fi = new FileInfo(p); info = Size(fi.Length) + " · modificado em " + fi.LastWriteTime.ToString("g", new CultureInfo("pt-BR")); }
            sp.Children.Add(new TextBlock { Text = info, Foreground = Sub, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) });
            return sp;
        }

        static int SafeCount(string p) { try { return Directory.EnumerateFileSystemEntries(p).Count(); } catch { return 0; } }
        static string Size(long b) { string[] u = { "bytes", "KB", "MB", "GB", "TB" }; double v = b; int i = 0; while (v >= 1024 && i < 4) { v /= 1024; i++; } return v.ToString(i == 0 ? "0" : "0.#", new CultureInfo("pt-BR")) + " " + u[i]; }

        // ── tecla Espaço no Explorador (gancho de teclado de baixo nível) ──
        delegate IntPtr LowLevelProc(int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, LowLevelProc cb, IntPtr mod, uint tid);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
        [StructLayout(LayoutKind.Sequential)] struct GUITHREADINFO { public int cbSize, flags; public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret; public RECT rcCaret; }
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint tid, ref GUITHREADINFO gi);

        static IntPtr hook;
        static LowLevelProc proc;
        static QuickLook window;
        public static Func<bool> Enabled = () => true;

        public static void Install()
        {
            if (hook != IntPtr.Zero) return;
            proc = HookProc;
            hook = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0);
        }

        public static void Uninstall() { if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; } }

        static IntPtr HookProc(int code, IntPtr w, IntPtr l)
        {
            // WM_KEYDOWN, tecla Espaço, sem Ctrl/Alt/Shift
            if (code >= 0 && w.ToInt32() == 0x100 && Marshal.ReadInt32(l) == 0x20 && Enabled()
                && (Native.GetAsyncKeyState(0x11) & 0x8000) == 0 && (Native.GetAsyncKeyState(0x12) & 0x8000) == 0 && (Native.GetAsyncKeyState(0x10) & 0x8000) == 0)
            {
                if (window != null && window.IsVisible) { window.Dispatcher.BeginInvoke(new Action(window.Dismiss)); return (IntPtr)1; }
                IntPtr fg = Native.GetForegroundWindow();
                if (Native.ClassOf(fg) == "CabinetWClass")
                {
                    uint pid; uint tid = Native.GetWindowThreadProcessId(fg, out pid);
                    var gi = new GUITHREADINFO(); gi.cbSize = Marshal.SizeOf(gi);
                    if (GetGUIThreadInfo(tid, ref gi) && Native.ClassOf(gi.hwndFocus) == "DirectUIHWND")
                    {
                        Application.Current.Dispatcher.BeginInvoke(new Action(() => OpenFor(fg)));
                        return (IntPtr)1;   // engole o Espaço (como o Finder)
                    }
                }
            }
            return CallNextHookEx(hook, code, w, l);
        }

        static void OpenFor(IntPtr explorer)
        {
            string p = SelectedIn(explorer);
            if (p == null) return;
            if (window == null) window = new QuickLook();
            window.ShowFile(p);
        }

        /// <summary>Arquivo selecionado na janela do Explorador (via Shell.Application).</summary>
        static string SelectedIn(IntPtr hwnd)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("Shell.Application");
                object sh = Activator.CreateInstance(t);
                object wins = t.InvokeMember("Windows", BindingFlags.InvokeMethod, null, sh, null);
                int n = (int)wins.GetType().InvokeMember("Count", BindingFlags.GetProperty, null, wins, null);
                for (int i = 0; i < n; i++)
                {
                    object w = wins.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, wins, new object[] { i });
                    if (w == null) continue;
                    long hw = Convert.ToInt64(w.GetType().InvokeMember("HWND", BindingFlags.GetProperty, null, w, null));
                    if (hw != hwnd.ToInt64()) continue;
                    object doc = w.GetType().InvokeMember("Document", BindingFlags.GetProperty, null, w, null);
                    object sel = doc.GetType().InvokeMember("SelectedItems", BindingFlags.InvokeMethod, null, doc, null);
                    int c = (int)sel.GetType().InvokeMember("Count", BindingFlags.GetProperty, null, sel, null);
                    if (c == 0) return null;
                    object it = sel.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, sel, new object[] { 0 });
                    return (string)it.GetType().InvokeMember("Path", BindingFlags.GetProperty, null, it, null);
                }
            }
            catch (Exception ex) { Program.Log("Quick Look: " + ex.Message); }
            return null;
        }
    }
}
