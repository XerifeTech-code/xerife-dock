using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>Spotlight: busca de apps, arquivos, contas e conversões (Alt+Espaço).</summary>
    public class Spotlight : GlassPopup
    {
        class Result { public string Title, Sub, Group; public ImageSource Icon; public Action Run; }

        readonly TextBox box;
        readonly TextBlock placeholder;
        readonly StackPanel list = new StackPanel();
        readonly DispatcherTimer debounce;
        List<Result> results = new List<Result>();
        int sel;
        int query;
        static readonly CultureInfo pt = new CultureInfo("pt-BR");
        static readonly CompareInfo cmp = pt.CompareInfo;

        public Spotlight() : base("Spotlight")
        {
            Width = 680; SizeToContent = SizeToContent.Height;
            var stack = new StackPanel { Margin = new Thickness(0) };
            var g = new Grid { Height = 58, Margin = new Thickness(18, 0, 18, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new Viewbox { Width = 20, Height = 20, Child = Icones.Search(Sub), HorizontalAlignment = HorizontalAlignment.Left });
            box = new TextBox { FontSize = 22, Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center };
            placeholder = new TextBlock { Text = "Pesquisar ou Perguntar", FontSize = 22, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, Margin = new Thickness(2, 0, 0, 0) };
            var tg = new Grid(); tg.Children.Add(placeholder); tg.Children.Add(box);
            Grid.SetColumn(tg, 1); g.Children.Add(tg);
            stack.Children.Add(g);
            stack.Children.Add(pills);
            stack.Children.Add(list);
            Root.Children.Add(stack);

            debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) };
            debounce.Tick += delegate { debounce.Stop(); Search(); };
            box.TextChanged += delegate { placeholder.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; debounce.Stop(); debounce.Start(); };
            box.PreviewKeyDown += (s, e) =>
            {
                bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
                if (ctrl && e.Key >= Key.D1 && e.Key <= Key.D5) { SetFilter(e.Key - Key.D1); e.Handled = true; }
                else if (e.Key == Key.Tab && !clipMode) { SetFilter((Array.IndexOf(Filters, filter) + ((Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? Filters.Length - 1 : 1)) % Filters.Length); e.Handled = true; }
                else if (e.Key == Key.Down) { Select(sel + 1); e.Handled = true; }
                else if (e.Key == Key.Up) { Select(sel - 1); e.Handled = true; }
                else if (e.Key == Key.Enter && ctrl && !clipMode && box.Text.Trim().Length > 0) { var t = box.Text.Trim(); Dismiss(); AskAI.Ask(t); e.Handled = true; }   // Ctrl+Enter: perguntar direto
                else if (e.Key == Key.Enter) { RunSelected(); e.Handled = true; }
            };
        }

        Result AskResult(string text)
        {
            return new Result { Group = "Perguntar", Title = "Perguntar ao " + AskAI.Name + ": \"" + text + "\"", Sub = "Abre a resposta no navegador  ·  Ctrl+Enter pergunta direto", Icon = AskAI.Icon(), Run = () => AskAI.Ask(text) };
        }

        bool clipMode;
        IntPtr pasteTarget;

        // ───────── filtros (como no Spotlight do macOS Tahoe: Ctrl+1…5 ou Tab) ─────────
        static readonly string[] Filters = { "Tudo", "Apps", "Arquivos", "Ações", "Área de Transf." };
        string filter = "Tudo";
        readonly StackPanel pills = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 0, 18, 8), Visibility = Visibility.Collapsed };

        static bool InFilter(Result r, string f)
        {
            switch (f)
            {
                case "Apps": return r.Group == "Aplicativos";
                case "Arquivos": return r.Group == "Arquivos";
                case "Ações": return r.Group == "Ações" || r.Group == "Calculadora" || r.Group == "Conversão" || r.Group == "Relógio";
                case "Área de Transf.": return r.Group == "Área de Transferência";
                default: return true;
            }
        }

        List<Result> Visible() { return clipMode ? results : results.Where(r => InFilter(r, filter)).ToList(); }

        void SetFilter(int i)
        {
            if (clipMode) return;
            filter = Filters[Math.Max(0, Math.Min(Filters.Length - 1, i))];
            sel = 0; BuildPills(); Render();
        }

        void BuildPills()
        {
            pills.Children.Clear();
            pills.Visibility = !clipMode && box.Text.Trim().Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            for (int i = 0; i < Filters.Length; i++)
            {
                int idx = i;
                bool on = Filters[i] == filter;
                int count = Filters[i] == "Tudo" ? results.Count : results.Count(r => InFilter(r, Filters[idx]));
                var t = new TextBlock { Text = Filters[i] + (i > 0 && count > 0 ? "  " + count : ""), Foreground = on ? Brushes.White : Fg, FontSize = 12, Margin = new Thickness(10, 3, 10, 4) };
                var b = new Border { Child = t, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 6, 0), Cursor = Cursors.Hand,
                    Background = on ? (Brush)Theme.AccentBrush : new SolidColorBrush(Color.FromArgb(30, 128, 128, 128)), ToolTip = "Ctrl+" + (i + 1) };
                b.MouseLeftButtonUp += delegate { SetFilter(idx); box.Focus(); };
                pills.Children.Add(b);
            }
        }

        /// <param name="clipboard">true = histórico da área de transferência (Enter cola no app que estava na frente).</param>
        public void Open(RECT mon, double dpi, bool clipboard)
        {
            if (IsVisible) { Dismiss(); return; }
            clipMode = clipboard;
            pasteTarget = Native.GetForegroundWindow();
            placeholder.Text = clipboard ? "Área de transferência" : "Pesquisar ou Perguntar";
            box.Foreground = Fg; box.CaretBrush = Fg; placeholder.Foreground = Sub;
            box.Text = ""; list.Children.Clear(); results.Clear(); filter = "Tudo"; pills.Visibility = Visibility.Collapsed;
            if (clipboard) Dispatcher.BeginInvoke(new Action(Search), DispatcherPriority.Background);
            string demo = Program.TestMode ? Environment.GetEnvironmentVariable("XDOCK_BUSCA") : null;
            if (!string.IsNullOrEmpty(demo) && !clipboard) { box.Text = demo; box.CaretIndex = demo.Length; }
            double sw = (mon.Right - mon.Left) / dpi, sh = (mon.Bottom - mon.Top) / dpi;
            Width = Math.Min(sw * 0.9, 680 * UiScale);
            Left = mon.Left / dpi + (sw - Width) / 2;
            Top = mon.Top / dpi + sh * 0.2;
            AppCatalog.Get(Dispatcher, null);
            Present(new Point(0.5, 0.2));
            box.Focus();
        }

        // ───────── busca ─────────
        void Search()
        {
            int q = ++query;
            string text = box.Text.Trim();
            results = new List<Result>();
            if (clipMode)
            {
                foreach (var c in ClipboardHistory.Items.Where(c => text.Length == 0 || cmp.IndexOf(c, text, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0).Take(12))
                    results.Add(ClipResult(c, true));
                if (results.Count == 0)
                    results.Add(new Result { Group = "Área de Transferência", Title = ClipboardHistory.Items.Count == 0 ? "Nada copiado ainda" : "Nenhum item com esse texto", Sub = "Os textos que você copiar aparecem aqui (ficam só na memória).", Run = () => { } });
                sel = 0; Render();
                return;
            }
            if (text.Length > 0)
            {
                // "Pesquisar ou Perguntar" (macOS Golden Gate): pergunta vira o primeiro resultado
                bool question = AskAI.LooksLikeQuestion(text);
                if (question) results.Add(AskResult(text));
                // temporizador: "timer 5", "temporizador 10 min", "timer 30 s"
                var tm = Regex.Match(text.ToLowerInvariant(), @"^(timer|temporizador|alarme)\s+(\d+(?:[.,]\d+)?)\s*(s|seg|segundos?|m|min|minutos?|h|horas?)?$");
                if (tm.Success)
                {
                    double v = double.Parse(tm.Groups[2].Value.Replace(",", "."), CultureInfo.InvariantCulture);
                    string u = tm.Groups[3].Value;
                    var span = u.StartsWith("s") ? TimeSpan.FromSeconds(v) : u.StartsWith("h") ? TimeSpan.FromHours(v) : TimeSpan.FromMinutes(v);
                    string label = u.StartsWith("s") ? v + " s" : u.StartsWith("h") ? v + " h" : v + " min";
                    results.Add(new Result { Group = "Relógio", Title = "Iniciar temporizador de " + label, Sub = "Aparece na barra superior e avisa quando terminar", Run = () => LiveActivities.StartTimer(span) });
                }
                var acts = QuickActions();
                // código curto exato (ex.: "ms" = silenciar) vem primeiro
                foreach (var a in acts.Where(a => a.Short != null && string.Equals(a.Short, text, StringComparison.OrdinalIgnoreCase)))
                    results.Add(new Result { Group = "Ações", Title = a.Title, Sub = a.Sub + "  ·  código " + a.Short, Run = a.Run });
                foreach (var a in acts.Where(a => !(a.Short != null && string.Equals(a.Short, text, StringComparison.OrdinalIgnoreCase)) && a.Keys.Any(k => cmp.IsPrefix(k, text, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace)
                             || (text.Length >= 3 && cmp.IndexOf(k, text, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0))).Take(3))
                {
                    var act = a;
                    results.Add(new Result { Group = "Ações", Title = a.Title, Sub = a.Sub + (a.Short != null ? "  ·  código " + a.Short : ""), Run = act.Run });
                }
                string calc = Calc(text);
                if (calc != null) results.Add(new Result { Group = "Calculadora", Title = calc, Sub = text + "  ·  Enter copia o resultado", Run = () => Clipboard.SetText(calc.TrimStart('=', ' ')) });
                string conv = Units.Convert(text);
                if (conv != null) results.Add(new Result { Group = "Conversão", Title = conv, Sub = "Enter copia o resultado", Run = () => Clipboard.SetText(conv) });

                var apps = AppCatalog.Current ?? new List<AppEntry>();
                foreach (var a in apps.Where(a => cmp.IndexOf(a.Name, text, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
                                      .OrderBy(a => cmp.IsPrefix(a.Name, text, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) ? 0 : 1).Take(6))
                {
                    var app = a;
                    results.Add(new Result { Group = "Aplicativos", Title = a.Name, Sub = "Aplicativo", Icon = a.Icon, Run = () => Process.Start("explorer.exe", app.Target) });
                }
                if (text.Length >= 2)
                    foreach (var c in ClipboardHistory.Items.Where(c => cmp.IndexOf(c, text, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0).Take(2))
                        results.Add(ClipResult(c, false));
                string url = "https://www.google.com/search?q=" + Uri.EscapeDataString(text);
                results.Add(new Result { Group = "Web", Title = "Pesquisar na Web por \"" + text + "\"", Sub = "Abre no navegador", Run = () => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }) });
                if (!question && text.Length >= 3) results.Add(AskResult(text));

                if (text.Length >= 2)
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        var files = SearchFiles(text);
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (q != query || files.Count == 0) return;
                            int at = results.FindIndex(r => r.Group == "Web");
                            var add = files.Select(f => new Result
                            {
                                Group = "Arquivos", Title = Path.GetFileName(f), Sub = Path.GetDirectoryName(f), Icon = IconLoader.Load(f, 48),
                                Run = () => Process.Start(new ProcessStartInfo(f) { UseShellExecute = true })
                            }).ToList();
                            results.InsertRange(at < 0 ? results.Count : at, add);
                            Render();
                        }));
                    });
            }
            sel = 0;
            Render();
        }

        Result ClipResult(string text, bool paste)
        {
            string one = Regex.Replace(text.Trim(), @"\s+", " ");
            if (one.Length > 90) one = one.Substring(0, 88) + "…";
            return new Result
            {
                Group = "Área de Transferência", Title = one, Sub = (text.Length > 90 ? text.Length + " caracteres  ·  " : "") + (paste ? "Enter cola no app" : "Enter copia de novo"),
                Run = () =>
                {
                    ClipboardHistory.Copy(text);
                    if (!paste) return;
                    IntPtr target = pasteTarget;
                    var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) };
                    t.Tick += delegate { t.Stop(); if (target != IntPtr.Zero) Native.BringToFront(target); var t2 = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) }; t2.Tick += delegate { t2.Stop(); Keys.Press(Keys.Ctrl, (byte)'V'); }; t2.Start(); };
                    t.Start();
                }
            };
        }

        // ───────── ações rápidas ─────────
        class QuickAction { public string Title, Sub, Short; public string[] Keys; public Action Run; }

        static bool Sure(string text)
        {
            return MessageBox.Show(text + "\n\nSalve seus trabalhos antes.", "Xerife Dock", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        static void Shell(string exe, string args)
        {
            try { Process.Start(new ProcessStartInfo(exe, args) { CreateNoWindow = true, UseShellExecute = false }); } catch { }
        }

        static List<QuickAction> QuickActions()
        {
            var d = DockController.Instance;
            bool dark = ThemeMode.IsDark();
            return new List<QuickAction>
            {
                new QuickAction { Short = "me", Title = dark ? "Ativar o Modo Claro" : "Ativar o Modo Escuro", Sub = "Troca o tema do Windows", Keys = new[] { "modo escuro", "modo claro", "tema", "escuro", "claro", "dark" }, Run = () => ThemeMode.SetDark(!dark) },
                new QuickAction { Short = "bl", Title = "Bloquear a tela", Sub = "Win+L", Keys = new[] { "bloquear", "travar" }, Run = () => Power.LockWorkStation() },
                new QuickAction { Short = "su", Title = "Suspender", Sub = "Coloca o computador para dormir", Keys = new[] { "suspender", "dormir", "repouso" }, Run = () => Power.SetSuspendState(false, false, false) },
                new QuickAction { Title = "Reiniciar o computador…", Sub = "Pede confirmação", Keys = new[] { "reiniciar", "restart" }, Run = () => { if (Sure("Deseja reiniciar o computador agora?")) Shell("shutdown", "/r /t 0"); } },
                new QuickAction { Title = "Desligar o computador…", Sub = "Pede confirmação", Keys = new[] { "desligar", "shutdown" }, Run = () => { if (Sure("Deseja desligar o computador agora?")) Shell("shutdown", "/s /t 0"); } },
                new QuickAction { Title = "Encerrar sessão…", Sub = "Pede confirmação", Keys = new[] { "encerrar sessão", "sair da conta", "logoff" }, Run = () => { if (Sure("Deseja encerrar a sessão agora?")) Shell("shutdown", "/l"); } },
                new QuickAction { Short = "lx", Title = "Esvaziar a Lixeira…", Sub = "O Windows pede confirmação", Keys = new[] { "esvaziar lixeira", "lixeira", "limpar lixeira" }, Run = () => { bool had = Native.RecycleBinHasItems(); Native.SHEmptyRecycleBin(IntPtr.Zero, null, 0); if (had && !Native.RecycleBinHasItems()) Sounds.Play("lixeira"); } },
                new QuickAction { Short = "cp", Title = "Capturar a tela", Sub = "Win+Shift+S", Keys = new[] { "captura", "capturar tela", "print", "screenshot" }, Run = () => After(350, () => XerifeDock.Keys.Press(XerifeDock.Keys.Win, XerifeDock.Keys.Shift, (byte)'S')) },
                new QuickAction { Short = "ad", Title = "Mostrar a Área de Trabalho", Sub = "Win+D", Keys = new[] { "área de trabalho", "mostrar desktop", "desktop" }, Run = () => After(250, () => XerifeDock.Keys.Press(XerifeDock.Keys.Win, (byte)'D')) },
                new QuickAction { Short = "ms", Title = "Silenciar ou ativar o som", Sub = "Volume", Keys = new[] { "silenciar", "mudo", "mute", "som" }, Run = () => { bool m; Audio.GetVolume(out m); Audio.SetMute(!m); } },
                new QuickAction { Short = "at", Title = "Histórico da área de transferência", Sub = "Textos copiados", Keys = new[] { "área de transferência", "clipboard", "copiados", "histórico" }, Run = () => After(300, d.OpenClipboard) },
                new QuickAction { Short = "lp", Title = "Abrir o Launchpad", Sub = "Todos os apps", Keys = new[] { "launchpad", "apps", "aplicativos" }, Run = () => After(250, d.OpenLaunchpad) },
                new QuickAction { Short = "mc", Title = "Abrir o Mission Control", Sub = "Janelas e Mesas", Keys = new[] { "mission control", "janelas", "mesas" }, Run = () => After(250, d.OpenMission) },
                new QuickAction { Short = "cf", Title = "Configurações do Xerife Dock", Sub = "Dock, barra, widgets, atalhos…", Keys = new[] { "configurações do xerife dock", "xerife", "dock", "ajustes" }, Run = () => After(200, d.OpenSettings) },
                new QuickAction { Short = "np", Title = FocusMode.Active ? "Desligar o Foco (" + FocusMode.Name + ")" : "Ligar o Não Perturbe", Sub = "Avisos ficam na Central, sem banner", Keys = new[] { "não perturbe", "foco", "focus", "silenciar avisos" }, Run = () => FocusMode.Set(FocusMode.Active ? DockController.Instance.St.Focus : "nao_perturbe") },
                new QuickAction { Short = "cr", Title = LiveActivities.StopwatchRunning ? "Pausar o cronômetro" : "Iniciar o cronômetro", Sub = "Aparece na barra superior", Keys = new[] { "cronômetro", "cronometro", "stopwatch" }, Run = LiveActivities.ToggleStopwatch },
                new QuickAction { Short = "pt", Title = "Protetor de tela", Sub = "Relógio grande sobre o papel de parede", Keys = new[] { "protetor de tela", "screensaver", "relógio grande" }, Run = () => After(500, ScreenSaver.Show) },
                new QuickAction { Short = "nt", Title = "Central de Notificações", Sub = "Avisos e calendário", Keys = new[] { "notificações", "avisos", "central de notificações" }, Run = () => After(250, () => d.OpenNotifications(Rect.Empty)) },
                new QuickAction { Short = "gt", Title = "Gravar a tela", Sub = "Ferramenta de Captura · Win+Shift+R", Keys = new[] { "gravar tela", "gravação", "gravar" }, Run = () => After(350, () => XerifeDock.Keys.Press(XerifeDock.Keys.Win, XerifeDock.Keys.Shift, (byte)'R')) },
            };
        }

        static void After(int ms, Action a)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += delegate { t.Stop(); a(); };
            t.Start();
        }

        void Render()
        {
            list.Children.Clear();
            BuildPills();
            var results = Visible();
            if (results.Count == 0) return;
            var sv = new StackPanel { Margin = new Thickness(8, 0, 8, 10) };
            string group = null;
            for (int i = 0; i < results.Count; i++)
            {
                var r = results[i];
                if (r.Group != group)
                {
                    group = r.Group;
                    sv.Children.Add(new TextBlock { Text = group, Foreground = Sub, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(12, 8, 0, 4) });
                }
                var row = new Grid { Height = 40 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                if (r.Icon != null)
                {
                    var img = new Image { Source = r.Icon, Width = 26, Height = 26 };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    row.Children.Add(img);
                }
                var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                texts.Children.Add(new TextBlock { Text = r.Title, Foreground = i == sel ? Brushes.White : Fg, FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis });
                if (!string.IsNullOrEmpty(r.Sub)) texts.Children.Add(new TextBlock { Text = r.Sub, Foreground = i == sel ? new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)) : Sub, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis });
                Grid.SetColumn(texts, 1); row.Children.Add(texts);
                int idx = i;
                var b = new Border { Child = row, CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 0, 10, 0), Background = i == sel ? (Brush)Theme.AccentBrush : Brushes.Transparent };
                b.MouseLeftButtonUp += delegate { sel = idx; RunSelected(); };
                b.MouseEnter += delegate { if (sel != idx) { sel = idx; Render(); } };
                sv.Children.Add(b);
            }
            list.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128)) });
            list.Children.Add(sv);
        }

        void Select(int i)
        {
            var results = Visible();
            if (results.Count == 0) return;
            sel = (i + results.Count) % results.Count;
            Render();
        }

        void RunSelected()
        {
            var results = Visible();
            if (sel < 0 || sel >= results.Count) return;
            try { results[sel].Run(); } catch (Exception ex) { MessageBox.Show(ex.Message, "Spotlight"); }
            Dismiss();
        }

        // ───────── calculadora ─────────
        static string Calc(string t)
        {
            if (!Regex.IsMatch(t, @"^[\d\s\.,\+\-\*/\(\)%x×÷]+$") || !Regex.IsMatch(t, @"\d\s*[\+\-\*/x×÷%]\s*[\d\(]")) return null;
            try
            {
                string e = t.Replace(",", ".").Replace("x", "*").Replace("×", "*").Replace("÷", "/");
                object v = new DataTable().Compute(e, null);
                double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                if (double.IsInfinity(d) || double.IsNaN(d)) return null;
                return "= " + d.ToString("#,##0.##########", pt);
            }
            catch { return null; }
        }

        // ───────── arquivos (índice de pesquisa do Windows) ─────────
        static List<string> SearchFiles(string q)
        {
            var l = new List<string>();
            try
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).Replace("'", "''");
                string esc = q.Replace("'", "''").Replace("%", "").Replace("_", "");
                using (var con = new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties=\"Application=Windows\";"))
                {
                    con.Open();
                    // ItemUrl tem o caminho real (ItemPathDisplay vem traduzido, ex.: "Usuários"); AppData fica de fora
                    var cmd = new OleDbCommand("SELECT TOP 12 System.ItemUrl FROM SystemIndex WHERE SCOPE='file:" + home +
                        "' AND System.ItemNameDisplay LIKE '%" + esc + "%' AND NOT System.ItemUrl LIKE '%/AppData/%' ORDER BY System.DateModified DESC", con);
                    using (var r = cmd.ExecuteReader())
                        while (r.Read() && l.Count < 6)
                        {
                            var s = r[0] as string;
                            if (string.IsNullOrEmpty(s) || !s.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) continue;
                            s = Uri.UnescapeDataString(s.Substring(5)).Replace('/', '\\');
                            if (s.IndexOf(@"\AppData\", StringComparison.OrdinalIgnoreCase) >= 0 || s.Contains(@"\.")) continue;
                            if (File.Exists(s) || Directory.Exists(s)) l.Add(s);
                        }
                }
            }
            catch { }
            return l;
        }
    }

    /// <summary>
    /// Histórico da área de transferência: guarda os últimos textos copiados SÓ na memória (nada vai para o disco)
    /// e ignora o que os gerenciadores de senha marcam como sigiloso.
    /// </summary>
    public static class ClipboardHistory
    {
        public static Func<bool> Enabled = () => true;
        public static readonly List<string> Items = new List<string>();
        static System.Windows.Interop.HwndSource src;
        static bool selfCopy;
        const int Max = 30;

        public static void Start()
        {
            if (src != null) return;
            src = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("Xerife Dock (área de transferência)") { ParentWindow = new IntPtr(-3), Width = 0, Height = 0 });
            src.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) => { if (msg == 0x031D) OnChange(); return IntPtr.Zero; });
            Native.AddClipboardFormatListener(src.Handle);
        }

        public static void Stop()
        {
            if (src == null) return;
            Native.RemoveClipboardFormatListener(src.Handle); src.Dispose(); src = null; Items.Clear();
        }

        static void OnChange()
        {
            if (selfCopy) { selfCopy = false; return; }
            if (!Enabled()) { Items.Clear(); return; }
            try
            {
                var data = Clipboard.GetDataObject();
                if (data == null) return;
                // senhas: os gerenciadores marcam o conteúdo para não entrar em históricos
                if (data.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") || data.GetDataPresent("CanIncludeInClipboardHistory") || data.GetDataPresent("Clipboard Viewer Ignore")) return;
                if (!data.GetDataPresent(DataFormats.UnicodeText)) return;
                string t = data.GetData(DataFormats.UnicodeText) as string;
                if (string.IsNullOrWhiteSpace(t) || t.Length > 20000) return;
                Items.Remove(t);
                Items.Insert(0, t);
                while (Items.Count > Max) Items.RemoveAt(Items.Count - 1);
            }
            catch { }
        }

        public static void Copy(string text)
        {
            try { selfCopy = true; Clipboard.SetText(text); Items.Remove(text); Items.Insert(0, text); }
            catch { selfCopy = false; }
        }
    }

    /// <summary>Conversão simples de unidades: "10 km em mi", "70 kg para lb", "30 c em f".</summary>
    public static class Units
    {
        static readonly CultureInfo pt = new CultureInfo("pt-BR");
        static readonly Dictionary<string, KeyValuePair<string, double>> table = new Dictionary<string, KeyValuePair<string, double>>
        {
            { "km", new KeyValuePair<string,double>("len", 1000) }, { "m", new KeyValuePair<string,double>("len", 1) },
            { "cm", new KeyValuePair<string,double>("len", 0.01) }, { "mm", new KeyValuePair<string,double>("len", 0.001) },
            { "mi", new KeyValuePair<string,double>("len", 1609.344) }, { "milha", new KeyValuePair<string,double>("len", 1609.344) }, { "milhas", new KeyValuePair<string,double>("len", 1609.344) },
            { "ft", new KeyValuePair<string,double>("len", 0.3048) }, { "pe", new KeyValuePair<string,double>("len", 0.3048) }, { "pes", new KeyValuePair<string,double>("len", 0.3048) },
            { "in", new KeyValuePair<string,double>("len", 0.0254) }, { "pol", new KeyValuePair<string,double>("len", 0.0254) }, { "yd", new KeyValuePair<string,double>("len", 0.9144) },
            { "kg", new KeyValuePair<string,double>("mass", 1) }, { "g", new KeyValuePair<string,double>("mass", 0.001) }, { "t", new KeyValuePair<string,double>("mass", 1000) },
            { "lb", new KeyValuePair<string,double>("mass", 0.45359237) }, { "lbs", new KeyValuePair<string,double>("mass", 0.45359237) }, { "oz", new KeyValuePair<string,double>("mass", 0.028349523) },
            { "l", new KeyValuePair<string,double>("vol", 1) }, { "ml", new KeyValuePair<string,double>("vol", 0.001) }, { "gal", new KeyValuePair<string,double>("vol", 3.785411784) },
            { "kmh", new KeyValuePair<string,double>("spd", 1) }, { "km/h", new KeyValuePair<string,double>("spd", 1) }, { "mph", new KeyValuePair<string,double>("spd", 1.609344) },
            { "gb", new KeyValuePair<string,double>("data", 1024) }, { "mb", new KeyValuePair<string,double>("data", 1) }, { "tb", new KeyValuePair<string,double>("data", 1048576) },
        };

        public static string Convert(string text)
        {
            var m = Regex.Match(text.ToLowerInvariant(), @"^\s*(-?\d+(?:[.,]\d+)?)\s*(°?[a-zçé/]+)\s+(?:em|para|to|in|->)\s+(°?[a-zçé/]+)\s*$");
            if (!m.Success) return null;
            double v = double.Parse(m.Groups[1].Value.Replace(",", "."), CultureInfo.InvariantCulture);
            string a = Norm(m.Groups[2].Value), b = Norm(m.Groups[3].Value);
            double r;
            if (IsTemp(a) && IsTemp(b))
            {
                double c = a == "c" ? v : a == "f" ? (v - 32) * 5 / 9 : v - 273.15;
                r = b == "c" ? c : b == "f" ? c * 9 / 5 + 32 : c + 273.15;
            }
            else
            {
                KeyValuePair<string, double> ua, ub;
                if (!table.TryGetValue(a, out ua) || !table.TryGetValue(b, out ub) || ua.Key != ub.Key) return null;
                r = v * ua.Value / ub.Value;
            }
            return v.ToString("#,##0.####", pt) + " " + m.Groups[2].Value + " = " + r.ToString("#,##0.####", pt) + " " + m.Groups[3].Value;
        }

        static string Norm(string u) { u = u.Replace("°", "").Replace("é", "e"); return u == "celsius" ? "c" : u == "fahrenheit" ? "f" : u == "kelvin" ? "k" : u; }
        static bool IsTemp(string u) { return u == "c" || u == "f" || u == "k"; }
    }

    /// <summary>"Pesquisar ou Perguntar": manda a pergunta para o assistente de IA escolhido (no navegador).</summary>
    public static class AskAI
    {
        public static readonly string[] Ids = { "chatgpt", "copilot", "claude", "perplexity", "google" };
        public static readonly string[] Names = { "ChatGPT", "Copilot", "Claude", "Perplexity", "Google IA" };

        static string Id { get { string v = Theme.St != null ? Theme.St.AskAi : "chatgpt"; return Array.IndexOf(Ids, v) >= 0 ? v : "chatgpt"; } }
        public static string Name { get { return Names[Array.IndexOf(Ids, Id)]; } }

        static string Url(string q)
        {
            string e = Uri.EscapeDataString(q);
            switch (Id)
            {
                case "copilot": return "https://copilot.microsoft.com/?q=" + e;
                case "claude": return "https://claude.ai/new?q=" + e;
                case "perplexity": return "https://www.perplexity.ai/search?q=" + e;
                case "google": return "https://www.google.com/search?udm=50&q=" + e;   // Modo IA do Google
                default: return "https://chatgpt.com/?q=" + e;
            }
        }

        public static void Ask(string q)
        {
            try { Process.Start(new ProcessStartInfo(Url(q)) { UseShellExecute = true }); } catch { }
        }

        static readonly string[] Starts = { "como ", "o que ", "o quê", "qual ", "quais ", "quem ", "quando ", "onde ", "por que", "porque ", "pq ", "quanto", "quantos", "quantas",
            "explique", "explica", "resuma", "resume", "escreva", "escreve", "crie ", "cria ", "traduza", "traduz", "me ajude", "me ajuda", "me diga", "me fala", "me explica",
            "é possível", "da pra", "dá pra", "dá para", "posso ", "devo ", "existe ", "tem como", "compare", "diferença", "faça ", "faz ", "gere ", "gera ", "liste ", "lista de",
            "how ", "what ", "why ", "who ", "when ", "where ", "can ", "should ", "is ", "are ", "explain", "write " };

        /// <summary>Frase que parece pergunta ou pedido (vai para a IA antes da busca comum).</summary>
        public static bool LooksLikeQuestion(string t)
        {
            t = t.Trim().ToLowerInvariant();
            if (t.Length < 6) return false;
            if (t.EndsWith("?")) return true;
            foreach (var s in Starts) if (t.StartsWith(s)) return true;
            return t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length >= 6;
        }

        static ImageSource icon;
        /// <summary>Ícone de "brilho" (estrelas), no estilo do assistente do macOS.</summary>
        public static ImageSource Icon()
        {
            if (icon != null) return icon;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var bg = new LinearGradientBrush(Color.FromRgb(255, 94, 160), Color.FromRgb(90, 120, 255), 45);
                dc.DrawRoundedRectangle(bg, null, new Rect(0, 0, 64, 64), 15, 15);
                Action<double, double, double> star = (cx, cy, r) =>
                {
                    var g = new StreamGeometry();
                    using (var c = g.Open())
                    {
                        c.BeginFigure(new Point(cx, cy - r), true, true);
                        c.QuadraticBezierTo(new Point(cx, cy), new Point(cx + r, cy), true, false);
                        c.QuadraticBezierTo(new Point(cx, cy), new Point(cx, cy + r), true, false);
                        c.QuadraticBezierTo(new Point(cx, cy), new Point(cx - r, cy), true, false);
                        c.QuadraticBezierTo(new Point(cx, cy), new Point(cx, cy - r), true, false);
                    }
                    g.Freeze();
                    dc.DrawGeometry(Brushes.White, null, g);
                };
                star(28, 34, 17); star(46, 18, 8);
            }
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(dv); bmp.Freeze();
            return icon = bmp;
        }
    }
}
