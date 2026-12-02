using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace XerifeDock
{
    public class Notice
    {
        public string Id = Guid.NewGuid().ToString("N"), App = "", Title = "", Body = "";
        public ImageSource Icon;
        public DateTime Time = DateTime.Now;
        public Action Click;
        public uint WinId; public bool FromWindows;
    }

    /// <summary>
    /// Notificações no estilo macOS: avisos do próprio Dock (temporizador, downloads, bateria…) e,
    /// opcionalmente, os dos outros apps (lidos da Central de Notificações do Windows).
    /// </summary>
    public static class Notifications
    {
        public static readonly List<Notice> Items = new List<Notice>();
        public static event Action Changed;
        public static Settings St;
        static Dispatcher ui;
        static Timer poll;
        static readonly HashSet<uint> seen = new HashSet<uint>();
        static bool firstPoll = true, unavailable;
        static int busy;

        public static void Start(Settings st, Dispatcher d)
        {
            St = st; ui = d;
            if (poll == null) poll = new Timer(delegate { Poll(); }, null, 2500, 2000);
        }

        public static void Stop() { if (poll != null) { poll.Dispose(); poll = null; } Banners.CloseAll(); }

        static void Raise() { var c = Changed; if (c != null) c(); }

        /// <summary>Novo aviso (chamar na thread da interface).</summary>
        public static void Post(Notice n, bool banner = true)
        {
            Items.Insert(0, n);
            while (Items.Count > 120) Items.RemoveAt(Items.Count - 1);
            Raise();
            if (!banner || St == null || !St.Banners) return;
            if (FocusMode.Active) return;   // Foco: guarda na Central, sem banner
            if (n.FromWindows && !St.AppBanners) return;
            Banners.Show(n);
            if (!n.FromWindows) Sounds.Play("aviso");
        }

        public static void Post(string app, string title, string body, Action click = null, ImageSource icon = null)
        {
            Action a = () => Post(new Notice { App = app, Title = title, Body = body ?? "", Click = click, Icon = icon ?? Installer.Logo() });
            if (ui != null && !ui.CheckAccess()) ui.BeginInvoke(a); else a();
        }

        public static void Remove(Notice n)
        {
            Items.Remove(n);
            Banners.Close(n);
            if (n.FromWindows) RemoveFromWindows(n.WinId);
            Raise();
        }

        public static void Clear(string app = null)
        {
            foreach (var n in Items.Where(x => app == null || x.App == app).ToList()) { Items.Remove(n); Banners.Close(n); if (n.FromWindows) RemoveFromWindows(n.WinId); }
            Raise();
        }

        public static void Open(Notice n)
        {
            Remove(n);
            try { if (n.Click != null) n.Click(); } catch (Exception ex) { Program.Log("aviso: " + ex.Message); }
        }

        // ───────── avisos dos outros apps (Central de Notificações do Windows) ─────────
        static void Poll()
        {
            if (unavailable || St == null || !St.AppNotifications || Interlocked.Exchange(ref busy, 1) != 0) return;
            try
            {
                var list = ReadWindows();
                var ids = new HashSet<uint>(list.Select(x => x.WinId));
                bool first = firstPoll; firstPoll = false;
                var fresh = list.Where(x => !seen.Contains(x.WinId)).ToList();
                foreach (var x in fresh) seen.Add(x.WinId);
                ui.BeginInvoke(new Action(() =>
                {
                    // o que foi apagado no Windows some daqui também
                    bool changed = Items.RemoveAll(x => x.FromWindows && !ids.Contains(x.WinId)) > 0;
                    foreach (var n in fresh.OrderBy(x => x.Time))
                    {
                        if (first || (DateTime.Now - n.Time).TotalMinutes > 2) { Items.Add(n); changed = true; }   // antigos: só na lista
                        else { Post(n); changed = false; }
                    }
                    Items.Sort((a, b) => b.Time.CompareTo(a.Time));
                    if (changed) Raise();
                }));
            }
            catch (Exception ex)
            {
                if (ex is TypeLoadException || ex is FileNotFoundException || ex is UnauthorizedAccessException || ex is InvalidCastException)
                { unavailable = true; Program.Log("Avisos dos apps indisponíveis: " + ex.Message); }
            }
            finally { busy = 0; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static List<Notice> ReadWindows()
        {
            var res = new List<Notice>();
            var l = Windows.UI.Notifications.Management.UserNotificationListener.Current;
            var access = WinRtWait.Await(l.RequestAccessAsync());
            if (access != Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus.Allowed) { unavailable = true; Program.Log("Avisos dos apps: acesso " + access); return res; }
            var all = WinRtWait.Await(l.GetNotificationsAsync(Windows.UI.Notifications.NotificationKinds.Toast));
            foreach (var x in all)
            {
                try
                {
                    var n = new Notice { WinId = x.Id, FromWindows = true, Time = x.CreationTime.LocalDateTime, Id = "win" + x.Id };
                    string aumid = null;
                    try { n.App = x.AppInfo.DisplayInfo.DisplayName; aumid = x.AppInfo.AppUserModelId; } catch { }
                    try
                    {
                        var b = x.Notification.Visual.GetBinding(Windows.UI.Notifications.KnownNotificationBindings.ToastGeneric);
                        if (b != null)
                        {
                            var texts = b.GetTextElements().Select(t => t.Text).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
                            if (texts.Count > 0) n.Title = texts[0];
                            if (texts.Count > 1) n.Body = string.Join("\n", texts.Skip(1).ToArray());
                        }
                    }
                    catch { }
                    if (string.IsNullOrEmpty(n.Title) && string.IsNullOrEmpty(n.Body)) continue;
                    if (string.IsNullOrEmpty(n.App)) n.App = "Aviso";
                    n.Icon = AppIcon(aumid, n.App);
                    string target = aumid;
                    n.Click = () => { try { if (!string.IsNullOrEmpty(target)) Process.Start("explorer.exe", @"shell:AppsFolder\" + target); } catch { } };
                    res.Add(n);
                }
                catch { }
            }
            return res;
        }

        static readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();
        static ImageSource AppIcon(string aumid, string app)
        {
            string key = aumid ?? app;
            ImageSource ic;
            lock (icons) if (icons.TryGetValue(key, out ic)) return ic;
            ic = null;
            try { if (!string.IsNullOrEmpty(aumid)) ic = IconStyle.MacIcon(@"shell:AppsFolder\" + aumid, app, 64); } catch { }
            if (ic == null) ic = Installer.Logo();
            lock (icons) icons[key] = ic;
            return ic;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void RemoveFromWindows(uint id)
        {
            if (unavailable) return;
            ThreadPool.QueueUserWorkItem(delegate { try { Windows.UI.Notifications.Management.UserNotificationListener.Current.RemoveNotification(id); } catch { } });
        }

        public static string Ago(DateTime t)
        {
            var d = DateTime.Now - t;
            if (d.TotalMinutes < 1) return "agora";
            if (d.TotalMinutes < 60) return (int)d.TotalMinutes + " min";
            if (d.TotalHours < 24) return (int)d.TotalHours + " h";
            return t.ToString("dd/MM", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Banners no canto superior direito, em vidro, empilhados (como no macOS).</summary>
    public static class Banners
    {
        static readonly List<KeyValuePair<Notice, BannerWindow>> open = new List<KeyValuePair<Notice, BannerWindow>>();
        public const double W = 356;

        public static void Show(Notice n)
        {
            var w = new BannerWindow(n);
            open.Insert(0, new KeyValuePair<Notice, BannerWindow>(n, w));
            while (open.Count > 3) { open[open.Count - 1].Value.Fade(); open.RemoveAt(open.Count - 1); }
            Layout(w);
        }

        public static void Close(Notice n)
        {
            var kv = open.FirstOrDefault(x => x.Key == n);
            if (kv.Value == null) return;
            open.Remove(kv); kv.Value.Fade(); Layout(null);
        }

        internal static void Gone(BannerWindow w)
        {
            var kv = open.FirstOrDefault(x => x.Value == w);
            if (kv.Value != null) { open.Remove(kv); Layout(null); }
        }

        public static void CloseAll() { foreach (var kv in open.ToList()) kv.Value.Fade(); open.Clear(); }

        static void Layout(BannerWindow fresh)
        {
            RECT work; RECT mon = Native.PrimaryMonitor(out work);
            double dpi = (mon.Right - mon.Left) / SystemParameters.PrimaryScreenWidth;
            double s = GlassPopup.UiScale;
            double right = mon.Right / dpi - 8, y = mon.Top / dpi + (Notifications.St != null && Notifications.St.ShowMenuBar ? Notifications.St.MenuBarHeight * s : 0) + 6;
            foreach (var kv in open)
            {
                var w = kv.Value;
                w.Place(right - (W * s + 24), y, w == fresh);
                y += w.CardHeight * s + 2;
            }
        }
    }

    public class BannerWindow : Window
    {
        readonly Notice n;
        readonly DispatcherTimer life;
        readonly TranslateTransform slide = new TranslateTransform();
        readonly Border card;
        bool fading, hover;
        public double CardHeight = 90;

        public BannerWindow(Notice notice)
        {
            n = notice;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false; ShowActivated = false; Topmost = true; SizeToContent = SizeToContent.WidthAndHeight;
            Title = "Xerife Dock (aviso)"; FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize = 13;
            SourceInitialized += delegate { Native.AddExStyle(new WindowInteropHelper(this).Handle, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE); };
            bool light = Theme.Light;
            var fg = new SolidColorBrush(light ? Color.FromArgb(235, 0, 0, 0) : Color.FromArgb(245, 255, 255, 255));
            var sub = new SolidColorBrush(light ? Color.FromArgb(150, 0, 0, 0) : Color.FromArgb(160, 255, 255, 255));

            var g = new Grid { Margin = new Thickness(14, 12, 14, 12) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var img = new Image { Source = n.Icon, Width = 38, Height = 38, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            g.Children.Add(img);
            var texts = new StackPanel();
            var head = new Grid();
            head.Children.Add(new TextBlock { Text = n.App, Foreground = sub, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 50, 0) });
            head.Children.Add(new TextBlock { Text = Notifications.Ago(n.Time), Foreground = sub, FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Right });
            texts.Children.Add(head);
            texts.Children.Add(new TextBlock { Text = n.Title, Foreground = fg, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0) });
            if (!string.IsNullOrEmpty(n.Body))
                texts.Children.Add(new TextBlock { Text = n.Body, Foreground = fg, Opacity = 0.85, TextWrapping = TextWrapping.Wrap, MaxHeight = 38, TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(texts, 1); g.Children.Add(texts);

            // botão fechar (aparece ao passar o mouse, no canto, como no macOS)
            var close = new Border
            {
                Width = 20, Height = 20, CornerRadius = new CornerRadius(10), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(-6, -6, 0, 0), Visibility = Visibility.Hidden, Cursor = Cursors.Hand,
                Background = new SolidColorBrush(light ? Color.FromArgb(250, 250, 250, 252) : Color.FromArgb(250, 70, 70, 76)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(50, 128, 128, 128)), BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = "✕", FontSize = 10, Foreground = fg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            close.MouseLeftButtonUp += (s, e) => { e.Handled = true; Notifications.Remove(n); };

            card = new Border
            {
                Width = Banners.W, CornerRadius = new CornerRadius(20), Child = g, BorderThickness = new Thickness(1), Cursor = Cursors.Hand,
                Background = light ? new LinearGradientBrush(Color.FromArgb(244, 252, 252, 254), Color.FromArgb(238, 238, 238, 243), 90) : new LinearGradientBrush(Color.FromArgb(240, 58, 58, 64), Color.FromArgb(238, 34, 34, 38), 90),
                BorderBrush = Theme.Liquid ? Glass.Rim(light) : new SolidColorBrush(light ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(55, 255, 255, 255)),
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.3, Direction = 270 }
            };
            var root = new Grid { Margin = new Thickness(12), RenderTransform = slide, LayoutTransform = new ScaleTransform(GlassPopup.UiScale, GlassPopup.UiScale) };
            root.Children.Add(card); root.Children.Add(close);
            Content = root;
            card.MouseLeftButtonUp += (s, e) => { e.Handled = true; Notifications.Open(n); };
            MouseEnter += delegate { hover = true; close.Visibility = Visibility.Visible; };
            MouseLeave += delegate { hover = false; close.Visibility = Visibility.Hidden; life.Stop(); life.Start(); };
            // arrastar para a direita dispensa
            double downX = 0; bool down = false;
            card.PreviewMouseLeftButtonDown += (s, e) => { down = true; downX = e.GetPosition(this).X; };
            card.PreviewMouseMove += (s, e) =>
            {
                if (!down || e.LeftButton != MouseButtonState.Pressed) return;
                double dx = e.GetPosition(this).X - downX;
                if (dx > 4) { slide.BeginAnimation(TranslateTransform.XProperty, null); slide.X = dx; }
                if (dx > 90) { down = false; Notifications.Remove(n); }
            };
            card.PreviewMouseLeftButtonUp += (s, e) => { if (down && slide.X > 8) { e.Handled = true; Animate(0); } down = false; };

            int secs = Notifications.St != null ? Notifications.St.BannerSeconds : 5;
            life = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(2, secs)) };
            life.Tick += delegate { if (hover) return; life.Stop(); Banners.Gone(this); Fade(); };
            root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (card.DesiredSize.Height > 0) CardHeight = card.DesiredSize.Height;
        }

        void Animate(double to)
        {
            slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        public void Place(double left, double top, bool isNew)
        {
            if (isNew)
            {
                Left = left; Top = top;
                slide.X = Banners.W + 40;
                Show();
                UpdateLayout();
                if (card.ActualHeight > 0) CardHeight = card.ActualHeight;
                Animate(0);
                life.Start();
                return;
            }
            BeginAnimation(TopProperty, new DoubleAnimation(top, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        public void Fade()
        {
            if (fading) return;
            fading = true; life.Stop();
            var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220));
            a.Completed += delegate { Close(); };
            BeginAnimation(OpacityProperty, a);
            slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(slide.X + 60, TimeSpan.FromMilliseconds(220)));
        }
    }

    /// <summary>
    /// Foco (como no macOS): guarda os avisos na Central sem banner. Opcionalmente silencia também os avisos do Windows
    /// e carrega o perfil do Dock com o mesmo nome do Foco (ex.: perfil "Trabalho").
    /// </summary>
    public static class FocusMode
    {
        public static readonly string[] Ids = { "nao_perturbe", "trabalho", "jogo", "dormir", "pessoal" };
        public static readonly string[] Names = { "Não Perturbe", "Trabalho", "Jogo", "Dormir", "Pessoal" };
        public static Settings St;
        public static event Action Changed;
        public static bool Active { get { return St != null && !string.IsNullOrEmpty(St.Focus); } }
        public static string Name { get { int i = St == null ? -1 : Array.IndexOf(Ids, St.Focus); return i < 0 ? "" : Names[i]; } }
        const string PushKey = @"Software\Microsoft\Windows\CurrentVersion\PushNotifications";

        public static void Set(string id)
        {
            if (St == null) return;
            if (id == St.Focus) id = "";
            St.Focus = id ?? ""; St.Save();
            ApplyWindows();
            var c = Changed; if (c != null) c();
            int i = Array.IndexOf(Ids, St.Focus);
            if (i >= 0 && St.FocusProfiles && Profiles.List().Any(p => string.Equals(p, Names[i], StringComparison.CurrentCultureIgnoreCase)))
                Profiles.Load(Profiles.List().First(p => string.Equals(p, Names[i], StringComparison.CurrentCultureIgnoreCase)), true);
        }

        /// <summary>Silenciar os avisos do Windows durante o Foco (volta sozinho ao desligar, ao sair do Dock ou se ele travar).</summary>
        public static void ApplyWindows()
        {
            bool mute = Active && St.FocusMutesWindows;
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(PushKey))
                {
                    if (mute)
                    {
                        if (!SafetyState.Read().ContainsKey("avisos_windows"))
                        {
                            object v = k.GetValue("ToastEnabled");
                            SafetyState.Set("avisos_windows", v is int ? v.ToString() : "");
                        }
                        k.SetValue("ToastEnabled", 0, RegistryValueKind.DWord);
                    }
                    else Restore();
                }
            }
            catch (Exception ex) { Program.Log("Foco: " + ex.Message); }
        }

        public static void Restore()
        {
            string v;
            if (!SafetyState.Read().TryGetValue("avisos_windows", out v)) return;
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(PushKey))
                {
                    if (string.IsNullOrEmpty(v)) k.DeleteValue("ToastEnabled", false);
                    else k.SetValue("ToastEnabled", int.Parse(v), RegistryValueKind.DWord);
                }
            }
            catch { }
            SafetyState.Remove("avisos_windows");
        }
    }

    // ───────────────────────── atividades ao vivo ─────────────────────────
    public class Activity { public string Kind, Text, Glyph; public double Progress = -1; }

    /// <summary>Atividades ao vivo na barra superior: temporizador, cronômetro e downloads em andamento.</summary>
    public static class LiveActivities
    {
        public static DateTime TimerEnd = DateTime.MinValue, StopwatchStart = DateTime.MinValue;
        public static TimeSpan TimerTotal, StopwatchAcc;
        public static bool StopwatchRunning;
        static TimeSpan timerLeftPaused = TimeSpan.Zero;
        static readonly Dictionary<string, long> dlSize = new Dictionary<string, long>();
        static readonly Dictionary<string, DateTime> dlSeen = new Dictionary<string, DateTime>();
        static List<Activity> current = new List<Activity>();
        static DispatcherTimer timer;
        static int tick;
        public static event Action Changed;
        static readonly string[] partial = { ".crdownload", ".part", ".partial", ".download", ".opdownload", ".tmp" };

        public static List<Activity> Current { get { return current; } }

        public static void Start()
        {
            if (timer != null) return;
            timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += delegate { Update(); };
            timer.Start();
        }

        public static bool TimerRunning { get { return TimerEnd != DateTime.MinValue; } }
        public static bool TimerPaused { get { return timerLeftPaused > TimeSpan.Zero; } }

        public static void StartTimer(TimeSpan t)
        {
            if (t.TotalSeconds < 1) return;
            TimerTotal = t; TimerEnd = DateTime.Now + t; timerLeftPaused = TimeSpan.Zero;
            Update();
        }

        public static void PauseTimer()
        {
            if (TimerPaused) { TimerEnd = DateTime.Now + timerLeftPaused; timerLeftPaused = TimeSpan.Zero; }
            else if (TimerRunning) { timerLeftPaused = TimerEnd - DateTime.Now; }
            Update();
        }

        public static void StopTimer() { TimerEnd = DateTime.MinValue; timerLeftPaused = TimeSpan.Zero; Update(); }

        public static void ToggleStopwatch()
        {
            if (StopwatchRunning) { StopwatchAcc += DateTime.Now - StopwatchStart; StopwatchRunning = false; }
            else { StopwatchStart = DateTime.Now; StopwatchRunning = true; }
            Update();
        }

        public static void ResetStopwatch() { StopwatchRunning = false; StopwatchAcc = TimeSpan.Zero; StopwatchStart = DateTime.MinValue; Update(); }

        public static TimeSpan StopwatchTime { get { return StopwatchAcc + (StopwatchRunning ? DateTime.Now - StopwatchStart : TimeSpan.Zero); } }
        public static bool StopwatchOn { get { return StopwatchRunning || StopwatchAcc > TimeSpan.Zero; } }

        static string Fmt(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return t.TotalHours >= 1 ? string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds) : string.Format("{0:00}:{1:00}", t.Minutes, t.Seconds);
        }

        static void Update()
        {
            tick++;
            var l = new List<Activity>();
            if (TimerRunning)
            {
                var left = TimerPaused ? timerLeftPaused : TimerEnd - DateTime.Now;
                if (!TimerPaused && left <= TimeSpan.Zero)
                {
                    TimerEnd = DateTime.MinValue;
                    Sounds.Play("alerta");
                    Notifications.Post("Relógio", "Temporizador", "O tempo de " + Fmt(TimerTotal) + " terminou.");
                }
                else l.Add(new Activity { Kind = "timer", Glyph = "", Text = Fmt(left), Progress = 1 - left.TotalSeconds / Math.Max(1, TimerTotal.TotalSeconds) });
            }
            if (StopwatchOn) l.Add(new Activity { Kind = "cronometro", Glyph = "", Text = Fmt(StopwatchTime) });
            if (tick % 2 == 0) ScanDownloads();
            foreach (var kv in dlSize)
                l.Add(new Activity { Kind = "download", Glyph = "", Text = Short(Path.GetFileNameWithoutExtension(kv.Key)) + " · " + Size(kv.Value) });
            current = l;
            var c = Changed; if (c != null) c();
        }

        static string Short(string s) { return s.Length > 22 ? s.Substring(0, 20) + "…" : s; }
        static string Size(long b) { return b >= 1L << 30 ? (b / (double)(1L << 30)).ToString("0.0") + " GB" : (b / (double)(1L << 20)).ToString("0") + " MB"; }

        static void ScanDownloads()
        {
            string dir = Native.KnownFolder(Native.FolderDownloads);
            if (dir == null || !Directory.Exists(dir)) return;
            var now = new Dictionary<string, long>();
            try
            {
                foreach (var f in Directory.EnumerateFiles(dir))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (Array.IndexOf(partial, ext) < 0) continue;
                    long size; try { size = new FileInfo(f).Length; } catch { continue; }
                    if (ext == ".tmp" && size < 1 << 20) continue;
                    now[f] = size;
                }
            }
            catch { return; }
            // só mostra o que está crescendo (arquivo parcial abandonado não conta)
            foreach (var f in dlSize.Keys.ToList()) if (!now.ContainsKey(f)) Finished(f);
            var keep = new Dictionary<string, long>();
            foreach (var kv in now)
            {
                long old;
                if (dlSize.TryGetValue(kv.Key, out old) || dlSeen.ContainsKey(kv.Key))
                {
                    if (kv.Value != old) dlSeen[kv.Key] = DateTime.Now;
                    DateTime last;
                    if (dlSeen.TryGetValue(kv.Key, out last) && (DateTime.Now - last).TotalSeconds < 30) keep[kv.Key] = kv.Value;
                }
                else dlSeen[kv.Key] = DateTime.Now.AddSeconds(-25);
            }
            foreach (var f in dlSeen.Keys.Where(k => !now.ContainsKey(k)).ToList()) dlSeen.Remove(f);
            dlSize.Clear();
            foreach (var kv in keep) dlSize[kv.Key] = kv.Value;
        }

        static void Finished(string partialFile)
        {
            string final = partialFile.Substring(0, partialFile.Length - Path.GetExtension(partialFile).Length);
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            t.Tick += delegate
            {
                t.Stop();
                string found = File.Exists(final) ? final : null;
                if (found == null)
                {
                    // Chrome/Edge: "Não confirmado 1234.crdownload" vira o nome real; pega o arquivo mais novo da pasta
                    try
                    {
                        var dir = new DirectoryInfo(Path.GetDirectoryName(partialFile));
                        var f = dir.GetFiles().Where(x => Array.IndexOf(partial, x.Extension.ToLowerInvariant()) < 0).OrderByDescending(x => x.LastWriteTime).FirstOrDefault();
                        if (f != null && (DateTime.Now - f.LastWriteTime).TotalSeconds < 20) found = f.FullName;
                    }
                    catch { }
                }
                if (found == null) return;
                string path = found;
                Notifications.Post("Downloads", "Download concluído", Path.GetFileName(path), () => { try { Process.Start("explorer.exe", "/select,\"" + path + "\""); } catch { } },
                    DrawnIcons.Folder(64, "down"));
            };
            t.Start();
        }
    }
}
