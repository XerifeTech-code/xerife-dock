using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>Widgets na Área de Trabalho (relógio, calendário, sistema e clima), no estilo do macOS.</summary>
    public class DesktopWidgets
    {
        public static readonly string[] Ids = { "relogio", "relogio_digital", "calendario", "agenda", "notas", "sistema", "clima" };
        public static readonly string[] Names = { "Relógio", "Relógio Digital", "Calendário", "Agenda", "Notas", "Sistema", "Clima" };

        readonly Settings st;
        readonly Dictionary<string, WidgetWindow> open = new Dictionary<string, WidgetWindow>();
        readonly DispatcherTimer timer;
        int tick;

        public DesktopWidgets(Settings settings)
        {
            st = settings;
            timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += delegate
            {
                tick++;
                foreach (var kv in open) if (kv.Key == "relogio" || kv.Key == "relogio_digital" || tick % 5 == 0) kv.Value.Refresh();
            };
        }

        static string PosPath { get { return System.IO.Path.Combine(Settings.Dir, "widgets_posicao.txt"); } }

        static Dictionary<string, Point> LoadPos()
        {
            var d = new Dictionary<string, Point>();
            try
            {
                if (File.Exists(PosPath))
                    foreach (var l in File.ReadAllLines(PosPath))
                    {
                        var p = l.Split('|'); double x, y;
                        if (p.Length == 3 && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out x) && double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out y)) d[p[0]] = new Point(x, y);
                    }
            }
            catch { }
            return d;
        }

        public void SavePos()
        {
            try
            {
                var d = LoadPos();
                foreach (var kv in open) d[kv.Key] = new Point(kv.Value.Left, kv.Value.Top);
                File.WriteAllLines(PosPath, d.Select(kv => kv.Key + "|" + kv.Value.X.ToString("0", CultureInfo.InvariantCulture) + "|" + kv.Value.Y.ToString("0", CultureInfo.InvariantCulture)).ToArray());
            }
            catch { }
        }

        /// <summary>Abre/fecha conforme a configuração e reaplica tema, escala e posição.</summary>
        public void Apply(RECT mon, double dpi, double scale)
        {
            var want = (st.Widgets ?? "").Split(',').Select(x => x.Trim()).Where(x => Array.IndexOf(Ids, x) >= 0).Distinct().ToList();
            foreach (var id in open.Keys.Where(k => !want.Contains(k)).ToList()) { open[id].Close(); open.Remove(id); }
            var pos = LoadPos();
            double size = WidgetWindow.Size * scale + 24;
            for (int i = 0; i < want.Count; i++)
            {
                string id = want[i];
                WidgetWindow w;
                bool isNew = !open.TryGetValue(id, out w);
                if (isNew) { w = new WidgetWindow(id, st, this); open[id] = w; }
                w.Build(scale);
                if (isNew)
                {
                    Point p;
                    if (!pos.TryGetValue(id, out p))
                    {
                        // padrão: coluna no canto superior direito
                        int col = i / 3, row = i % 3;
                        p = new Point(mon.Right / dpi - (col + 1) * size - 12, mon.Top / dpi + 48 * scale + row * size);
                    }
                    // nunca fora da tela (monitor desligado, resolução menor…)
                    double vx = SystemParameters.VirtualScreenLeft, vy = SystemParameters.VirtualScreenTop;
                    p.X = Math.Max(vx, Math.Min(vx + SystemParameters.VirtualScreenWidth - size, p.X));
                    p.Y = Math.Max(vy, Math.Min(vy + SystemParameters.VirtualScreenHeight - size, p.Y));
                    w.Left = p.X; w.Top = p.Y;
                    w.Show();
                }
                w.Refresh();
            }
            if (open.Count > 0) timer.Start(); else timer.Stop();
        }

        public void Remove(string id)
        {
            st.Widgets = string.Join(",", (st.Widgets ?? "").Split(',').Where(x => x.Trim() != id && x.Trim().Length > 0).ToArray());
            st.Save();
            WidgetWindow w;
            if (open.TryGetValue(id, out w)) { w.Close(); open.Remove(id); }
            if (open.Count == 0) timer.Stop();
        }

        public void Close()
        {
            timer.Stop();
            foreach (var w in open.Values) w.Close();
            open.Clear();
        }
    }

    public class WidgetWindow : Window
    {
        public const double Size = 168;
        readonly string id;
        readonly Settings st;
        readonly DesktopWidgets owner;
        readonly ScaleTransform zoom = new ScaleTransform(1, 1);
        Action refresh;
        bool light;
        Brush fg, sub;

        public WidgetWindow(string widgetId, Settings settings, DesktopWidgets manager)
        {
            id = widgetId; st = settings; owner = manager;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false; ShowActivated = false; SizeToContent = SizeToContent.WidthAndHeight;
            Title = "Xerife Dock (widget)"; FontFamily = Theme.UiFont;
            SourceInitialized += delegate
            {
                IntPtr h = new WindowInteropHelper(this).Handle;
                Native.AddExStyle(h, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
                HwndSource.FromHwnd(h).AddHook(Hook);
                Native.SetWindowPos(h, (IntPtr)1, 0, 0, 0, 0, 0x1 | 0x2 | Native.SWP_NOACTIVATE);   // vai para trás de todas as janelas
            };
            MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch { } owner.SavePos(); };
            MouseRightButtonUp += (s, e) =>
            {
                e.Handled = true;
                var cm = Theme.NewMenu();
                var rem = new MenuItem { Header = "Remover este widget" }; rem.Click += delegate { owner.Remove(id); };
                var cfg = new MenuItem { Header = "Configurações do Xerife Dock…" }; cfg.Click += delegate { DockController.Instance.OpenSettings(); };
                cm.Items.Add(rem); cm.Items.Add(new Separator()); cm.Items.Add(cfg);
                cm.Placement = PlacementMode.MousePoint; MenuGuard.Attach(cm); cm.IsOpen = true;
            };
        }

        /// <summary>Mantém o widget colado na Área de Trabalho: sempre atrás das outras janelas.</summary>
        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x46 && l != IntPtr.Zero)   // WM_WINDOWPOSCHANGING
            {
                var wp = (Native.WINDOWPOS)Marshal.PtrToStructure(l, typeof(Native.WINDOWPOS));
                wp.hwndInsertAfter = (IntPtr)1; wp.flags &= ~0x4u;
                Marshal.StructureToPtr(wp, l, false);
            }
            return IntPtr.Zero;
        }

        public void Refresh() { if (refresh != null) try { refresh(); } catch { } }

        public void Build(double scale)
        {
            light = Theme.Light;
            fg = new SolidColorBrush(light ? Color.FromArgb(235, 0, 0, 0) : Color.FromArgb(245, 255, 255, 255));
            sub = new SolidColorBrush(light ? Color.FromArgb(140, 0, 0, 0) : Color.FromArgb(150, 255, 255, 255));
            zoom.ScaleX = zoom.ScaleY = scale;
            var card = new Border
            {
                Width = Size, Height = Size, CornerRadius = new CornerRadius(26), Margin = new Thickness(12), BorderThickness = new Thickness(1),
                Background = light ? new LinearGradientBrush(Color.FromArgb(236, 255, 255, 255), Color.FromArgb(226, 240, 240, 245), 90) : new LinearGradientBrush(Color.FromArgb(226, 52, 52, 58), Color.FromArgb(226, 26, 26, 30), 90),
                BorderBrush = Theme.Liquid ? Glass.Rim(light) : new SolidColorBrush(light ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(50, 255, 255, 255)),
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Opacity = 0.28, Direction = 270 },
                LayoutTransform = zoom, Cursor = System.Windows.Input.Cursors.SizeAll
            };
            switch (id)
            {
                case "relogio": card.Child = Clock(); break;
                case "calendario": card.Child = Calendar(); break;
                case "relogio_digital": card.Child = DigitalClock(); break;
                case "agenda": card.Child = AgendaView(); break;
                case "notas":
                    card.Child = NotesView();
                    card.Background = light ? new LinearGradientBrush(Color.FromArgb(245, 255, 244, 168), Color.FromArgb(240, 255, 231, 120), 90) : new LinearGradientBrush(Color.FromArgb(235, 70, 62, 30), Color.FromArgb(235, 52, 46, 22), 90);
                    break;
                case "sistema": card.Child = System_(); break;
                default: card.Child = WeatherView(); break;
            }
            Content = card;
        }

        // ───────── relógio analógico ─────────
        FrameworkElement Clock()
        {
            const double d = 144, c = d / 2;
            var cv = new Canvas { Width = d, Height = d, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            cv.Children.Add(new Ellipse { Width = d, Height = d, Fill = light ? Brushes.White : new SolidColorBrush(Color.FromRgb(20, 20, 22)), Stroke = new SolidColorBrush(Color.FromArgb(light ? (byte)30 : (byte)60, 128, 128, 128)), StrokeThickness = 1 });
            for (int i = 0; i < 60; i++)
            {
                bool hour = i % 5 == 0;
                double a = i * 6 * Math.PI / 180, r1 = c - 5, r2 = c - (hour ? 12 : 8);
                cv.Children.Add(new Line { X1 = c + Math.Sin(a) * r1, Y1 = c - Math.Cos(a) * r1, X2 = c + Math.Sin(a) * r2, Y2 = c - Math.Cos(a) * r2, Stroke = hour ? fg : sub, StrokeThickness = hour ? 1.6 : 0.8, Opacity = hour ? 0.85 : 0.6 });
            }
            foreach (int n in new[] { 12, 3, 6, 9 })
            {
                double a = n * 30 * Math.PI / 180, r = c - 23;
                var t = new TextBlock { Text = n.ToString(), Foreground = fg, FontSize = 14, FontWeight = FontWeights.SemiBold, Width = 24, TextAlignment = TextAlignment.Center };
                Canvas.SetLeft(t, c + Math.Sin(a) * r - 12); Canvas.SetTop(t, c - Math.Cos(a) * r - 10);
                cv.Children.Add(t);
            }
            var rh = new RotateTransform(0, c, c); var rm = new RotateTransform(0, c, c); var rs = new RotateTransform(0, c, c);
            cv.Children.Add(new Line { X1 = c, Y1 = c + 8, X2 = c, Y2 = c - 34, Stroke = fg, StrokeThickness = 4.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, RenderTransform = rh });
            cv.Children.Add(new Line { X1 = c, Y1 = c + 8, X2 = c, Y2 = c - 54, Stroke = fg, StrokeThickness = 3, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, RenderTransform = rm });
            var orange = new SolidColorBrush(Color.FromRgb(255, 149, 0));
            cv.Children.Add(new Line { X1 = c, Y1 = c + 14, X2 = c, Y2 = c - 58, Stroke = orange, StrokeThickness = 1.3, RenderTransform = rs });
            var hub = new Ellipse { Width = 7, Height = 7, Fill = orange }; Canvas.SetLeft(hub, c - 3.5); Canvas.SetTop(hub, c - 3.5); cv.Children.Add(hub);
            refresh = () =>
            {
                var n = DateTime.Now;
                rs.Angle = n.Second * 6; rm.Angle = n.Minute * 6 + n.Second * 0.1; rh.Angle = (n.Hour % 12) * 30 + n.Minute * 0.5;
            };
            return cv;
        }

        // ───────── calendário do mês ─────────
        FrameworkElement Calendar()
        {
            var pt = new CultureInfo("pt-BR");
            var root = new StackPanel { Margin = new Thickness(13, 11, 13, 8) };
            var title = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(255, 59, 48)), FontSize = 11.5, FontWeight = FontWeights.Bold, Margin = new Thickness(3, 0, 0, 5) };
            var grid = new UniformGrid { Columns = 7 };
            root.Children.Add(title); root.Children.Add(grid);
            int shownDay = -1;
            refresh = () =>
            {
                var today = DateTime.Today;
                if (today.Day == shownDay) return;
                shownDay = today.Day;
                title.Text = today.ToString("MMMM", pt).ToUpper(pt);
                grid.Children.Clear();
                foreach (var d in new[] { "D", "S", "T", "Q", "Q", "S", "S" })
                    grid.Children.Add(new TextBlock { Text = d, Foreground = sub, FontSize = 9.5, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 2) });
                var first = new DateTime(today.Year, today.Month, 1);
                for (int i = 0; i < (int)first.DayOfWeek; i++) grid.Children.Add(new Border());
                int days = DateTime.DaysInMonth(today.Year, today.Month);
                for (int d = 1; d <= days; d++)
                {
                    bool now = d == today.Day;
                    var t = new TextBlock { Text = d.ToString(), FontSize = 10.5, Foreground = now ? Brushes.White : fg, FontWeight = now ? FontWeights.Bold : FontWeights.Normal, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                    grid.Children.Add(new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = now ? (Brush)new SolidColorBrush(Color.FromRgb(255, 59, 48)) : Brushes.Transparent, Child = t, Margin = new Thickness(0, 0.5, 0, 0.5) });
                }
            };
            return root;
        }

        // ───────── relógio digital, com segundos e data ─────────
        FrameworkElement DigitalClock()
        {
            var pt = new CultureInfo("pt-BR");
            var root = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var day = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(255, 149, 0)), FontSize = 12, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center };
            var time = new TextBlock { Foreground = fg, FontSize = 46, FontWeight = FontWeights.Light, FontFamily = Theme.DisplayFont, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -2, 0, -4) };
            var secs = new TextBlock { Foreground = sub, FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center };
            var date = new TextBlock { Foreground = sub, FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
            root.Children.Add(day); root.Children.Add(time); root.Children.Add(secs); root.Children.Add(date);
            refresh = () =>
            {
                var n = DateTime.Now;
                day.Text = n.ToString("dddd", pt).ToUpper(pt);
                time.Text = n.ToString("HH:mm");
                secs.Text = n.ToString("ss") + " s";
                date.Text = n.ToString("d 'de' MMMM", pt);
            };
            return root;
        }

        // ───────── agenda: próximos eventos (com lembrete) ─────────
        FrameworkElement AgendaView()
        {
            var pt = new CultureInfo("pt-BR");
            var root = new DockPanel { Margin = new Thickness(14, 12, 12, 10) };
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var plus = new TextBlock { Text = "+", FontSize = 20, Foreground = Theme.AccentBrush, Cursor = System.Windows.Input.Cursors.Hand, Margin = new Thickness(0, -6, 0, 0), ToolTip = "Novo evento" };
            plus.MouseLeftButtonDown += (s, e) => { e.Handled = true; if (AgendaStore.Ask(null)) Refresh(); };
            DockPanel.SetDock(plus, Dock.Right); head.Children.Add(plus);
            var big = new StackPanel { Orientation = Orientation.Horizontal };
            var dayNum = new TextBlock { Foreground = fg, FontSize = 30, FontWeight = FontWeights.Light, Margin = new Thickness(0, -6, 8, 0) };
            var dayName = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(255, 59, 48)), FontSize = 11, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
            big.Children.Add(dayNum); big.Children.Add(dayName); head.Children.Add(big);
            DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);
            var list = new StackPanel(); root.Children.Add(list);
            string shown = null;
            refresh = () =>
            {
                var evs = AgendaStore.Upcoming(4);
                string key = DateTime.Today.ToString("yyyyMMdd") + "|" + string.Join(";", evs.Select(x => x.When.ToString("o") + x.Title));
                if (key == shown) return;
                shown = key;
                dayNum.Text = DateTime.Today.Day.ToString(); dayName.Text = DateTime.Today.ToString("dddd", pt).ToUpper(pt);
                list.Children.Clear();
                if (evs.Count == 0) list.Children.Add(new TextBlock { Text = "Nenhum evento.\nClique em + para marcar.", Foreground = sub, FontSize = 11.5, TextWrapping = TextWrapping.Wrap });
                foreach (var ev in evs)
                {
                    var e2 = ev;
                    var row = new DockPanel { Margin = new Thickness(0, 0, 0, 5), Background = Brushes.Transparent };
                    row.Children.Add(new Border { Width = 3, CornerRadius = new CornerRadius(1.5), Background = Theme.AccentBrush, Margin = new Thickness(0, 1, 6, 1) });
                    var txt = new StackPanel();
                    txt.Children.Add(new TextBlock { Text = e2.Title, Foreground = fg, FontSize = 11.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                    string when = e2.When.Date == DateTime.Today ? "Hoje" : e2.When.Date == DateTime.Today.AddDays(1) ? "Amanhã" : e2.When.ToString("ddd, d/MM", pt);
                    txt.Children.Add(new TextBlock { Text = when + " · " + e2.When.ToString("HH:mm"), Foreground = sub, FontSize = 10.5 });
                    row.Children.Add(txt);
                    row.MouseRightButtonUp += (s, a) =>
                    {
                        a.Handled = true;
                        var cm = Theme.NewMenu();
                        var ed = new MenuItem { Header = "Editar…" }; ed.Click += delegate { if (AgendaStore.Ask(e2)) Refresh(); };
                        var del = new MenuItem { Header = "Apagar evento" }; del.Click += delegate { AgendaStore.Delete(e2); Refresh(); };
                        cm.Items.Add(ed); cm.Items.Add(del); cm.Placement = PlacementMode.MousePoint; MenuGuard.Attach(cm); cm.IsOpen = true;
                    };
                    list.Children.Add(row);
                }
            };
            return root;
        }

        // ───────── notas (bilhete amarelo): dois cliques para escrever ─────────
        FrameworkElement NotesView()
        {
            var tb = new TextBlock { Foreground = light ? new SolidColorBrush(Color.FromArgb(230, 60, 50, 10)) : fg, FontSize = 13, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(16, 14, 14, 12) };
            var holder = new Border { Background = Brushes.Transparent, Child = tb, ToolTip = "Dois cliques para escrever" };
            holder.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { e.Handled = true; NotesStore.Edit(); Refresh(); } };
            string shown = null;
            refresh = () =>
            {
                string t = NotesStore.Text;
                if (t == shown) return;
                shown = t;
                bool empty = string.IsNullOrWhiteSpace(t);
                tb.Text = empty ? "Dois cliques para escrever uma nota." : t;
                tb.Opacity = empty ? 0.6 : 1;
            };
            return holder;
        }

        // ───────── sistema: processador, memória e bateria/disco ─────────
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [StructLayout(LayoutKind.Sequential)] struct MEMORYSTATUSEX { public uint dwLength, dwMemoryLoad; public ulong a, b, c, d, e, f, g; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
        long lastIdle, lastTotal;

        FrameworkElement System_()
        {
            var root = new StackPanel { Margin = new Thickness(16, 14, 16, 10), VerticalAlignment = VerticalAlignment.Center };
            var rows = new List<KeyValuePair<TextBlock, Border>>();
            var labels = new List<TextBlock>();
            for (int i = 0; i < 3; i++)
            {
                var name = new TextBlock { Foreground = fg, FontSize = 12, FontWeight = FontWeights.SemiBold };
                var val = new TextBlock { Foreground = sub, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right };
                var head = new Grid(); head.Children.Add(name); head.Children.Add(val);
                var fill = new Border { CornerRadius = new CornerRadius(3), Background = Theme.AccentBrush, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
                var track = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128)), Child = fill, Margin = new Thickness(0, 4, 0, 11) };
                root.Children.Add(head); root.Children.Add(track);
                labels.Add(name); rows.Add(new KeyValuePair<TextBlock, Border>(val, fill));
            }
            Action<int, string, double> set = (i, label, pct) =>
            {
                labels[i].Text = label; rows[i].Key.Text = pct.ToString("0") + "%";
                rows[i].Value.Width = Math.Max(0, Math.Min(1, pct / 100)) * (Size - 32);
            };
            refresh = () =>
            {
                long idle, kernel, user; double cpu = 0;
                if (GetSystemTimes(out idle, out kernel, out user))
                {
                    long total = kernel + user;
                    if (lastTotal != 0 && total > lastTotal) cpu = 100.0 * (1 - (double)(idle - lastIdle) / (total - lastTotal));
                    lastIdle = idle; lastTotal = total;
                }
                set(0, "Processador", Math.Max(0, cpu));
                var m = new MEMORYSTATUSEX(); m.dwLength = (uint)Marshal.SizeOf(m);
                if (GlobalMemoryStatusEx(ref m)) set(1, "Memória", m.dwMemoryLoad);
                int p, mins; bool ch;
                if (Power.Battery(out p, out ch, out mins)) set(2, ch ? "Carregando" : "Bateria", p);
                else
                {
                    try { var di = new DriveInfo(System.IO.Path.GetPathRoot(Environment.SystemDirectory)); set(2, "Disco " + di.Name.TrimEnd('\\'), 100.0 * (di.TotalSize - di.TotalFreeSpace) / di.TotalSize); } catch { }
                }
            };
            return root;
        }

        // ───────── clima (Open-Meteo, sem cadastro) ─────────
        FrameworkElement WeatherView()
        {
            var root = new StackPanel { Margin = new Thickness(16, 14, 16, 10) };
            var city = new TextBlock { Foreground = fg, FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            var temp = new TextBlock { Foreground = fg, FontSize = 44, FontWeight = FontWeights.Light, Margin = new Thickness(0, -4, 0, 0) };
            var desc = new TextBlock { Foreground = fg, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 2) };
            var range = new TextBlock { Foreground = sub, FontSize = 12 };
            root.Children.Add(city); root.Children.Add(temp); root.Children.Add(desc); root.Children.Add(range);
            refresh = () =>
            {
                if (string.IsNullOrWhiteSpace(st.WeatherCity))
                {
                    city.Text = "Clima"; temp.Text = "--°"; desc.Text = "Defina a cidade em Configurações › Widgets."; range.Text = "";
                    return;
                }
                var w = Weather.Get(st.WeatherCity, () => Dispatcher.BeginInvoke(new Action(Refresh)));
                if (w == null) { city.Text = st.WeatherCity; temp.Text = "--°"; desc.Text = "Carregando…"; range.Text = ""; return; }
                city.Text = w.City; temp.Text = w.Ok ? Math.Round(w.Temp) + "°" : "--°";
                desc.Text = w.Ok ? w.Desc : w.Desc; range.Text = w.Ok ? "Máx. " + Math.Round(w.Max) + "°  ·  Mín. " + Math.Round(w.Min) + "°" : "";
            };
            return root;
        }
    }

    public class WeatherInfo { public bool Ok; public string City = "", Desc = ""; public double Temp, Max, Min; public DateTime At; }

    /// <summary>Previsão pela Open-Meteo (gratuita, sem chave). Só envia o nome da cidade digitada pelo usuário.</summary>
    public static class Weather
    {
        static WeatherInfo last;
        static string lastCity;
        static int busy;

        public static WeatherInfo Get(string city, Action whenReady)
        {
            bool fresh = last != null && lastCity == city && (DateTime.Now - last.At).TotalMinutes < (last.Ok ? 30 : 2);
            if (!fresh && Interlocked.Exchange(ref busy, 1) == 0)
                ThreadPool.QueueUserWorkItem(delegate
                {
                    var w = Fetch(city);
                    last = w; lastCity = city; busy = 0;
                    if (whenReady != null) whenReady();
                });
            return lastCity == city ? last : null;
        }

        static double Num(string json, string pattern)
        {
            var m = Regex.Match(json, pattern);
            return m.Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : double.NaN;
        }

        static WeatherInfo Fetch(string city)
        {
            var w = new WeatherInfo { City = city, At = DateTime.Now };
            try
            {
                System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
                using (var wc = new System.Net.WebClient { Encoding = System.Text.Encoding.UTF8 })
                {
                    string geo = wc.DownloadString("https://geocoding-api.open-meteo.com/v1/search?count=1&language=pt&format=json&name=" + Uri.EscapeDataString(city));
                    double lat = Num(geo, "\"latitude\":(-?[\\d.]+)"), lon = Num(geo, "\"longitude\":(-?[\\d.]+)");
                    if (double.IsNaN(lat) || double.IsNaN(lon)) { w.Desc = "Cidade não encontrada."; return w; }
                    var nm = Regex.Match(geo, "\"name\":\"(.*?)\"");
                    if (nm.Success) w.City = Regex.Unescape(nm.Groups[1].Value);
                    string url = string.Format(CultureInfo.InvariantCulture,
                        "https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=temperature_2m,weather_code&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1", lat, lon);
                    string js = wc.DownloadString(url);
                    var cur = Regex.Match(js, "\"current\":\\{(.*?)\\}");
                    string c = cur.Success ? cur.Groups[1].Value : js;
                    w.Temp = Num(c, "\"temperature_2m\":(-?[\\d.]+)");
                    double code = Num(c, "\"weather_code\":(\\d+)");
                    w.Max = Num(js, "\"temperature_2m_max\":\\[(-?[\\d.]+)"); w.Min = Num(js, "\"temperature_2m_min\":\\[(-?[\\d.]+)");
                    if (double.IsNaN(w.Temp)) { w.Desc = "Sem dados agora."; return w; }
                    w.Desc = Describe(double.IsNaN(code) ? -1 : (int)code);
                    w.Ok = true;
                }
            }
            catch (Exception ex) { w.Desc = "Sem conexão com a Internet."; Program.Log("Clima: " + ex.Message + (ex.InnerException != null ? " | " + ex.InnerException.Message : "")); }
            return w;
        }

        static string Describe(int c)
        {
            if (c == 0) return "Céu limpo";
            if (c == 1) return "Poucas nuvens";
            if (c == 2) return "Parcialmente nublado";
            if (c == 3) return "Nublado";
            if (c == 45 || c == 48) return "Neblina";
            if (c >= 51 && c <= 57) return "Garoa";
            if (c >= 61 && c <= 67) return "Chuva";
            if (c >= 71 && c <= 77) return "Neve";
            if (c >= 80 && c <= 82) return "Pancadas de chuva";
            if (c == 85 || c == 86) return "Neve";
            if (c >= 95) return "Tempestade";
            return "";
        }
    }
}
