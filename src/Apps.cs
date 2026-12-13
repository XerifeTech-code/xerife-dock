using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Polygon = System.Windows.Shapes.Polygon;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>
    /// Monitor de Atividade no estilo do macOS: abas CPU, Memória, Disco e Rede, lista de processos com busca,
    /// encerrar processo e gráficos no rodapé. Atualiza a cada 2 s, só enquanto a janela está aberta.
    /// </summary>
    public class ActivityMonitor : Window
    {
        static ActivityMonitor open;
        public static void Open()
        {
            if (open != null && open.IsLoaded) { open.Activate(); return; }
            open = new ActivityMonitor(); open.Show(); open.Activate();
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SHFILEINFO { public IntPtr hIcon; public int iIcon; public uint attr; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string path, uint attr, ref SHFILEINFO fi, uint size, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool GetProcessIoCounters(IntPtr h, out IO_COUNTERS c);
        [StructLayout(LayoutKind.Sequential)] struct IO_COUNTERS { public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMSTATUS m);
        [StructLayout(LayoutKind.Sequential)] struct MEMSTATUS { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirt, AvailVirt, AvailExt; }

        class Row { public int Pid; public string Name, Exe; public double Cpu, MemMb, ReadKbs, WriteKbs; public int Threads; public TimeSpan LastCpu; public ulong LastRead, LastWrite; }
        readonly Dictionary<int, Row> rows = new Dictionary<int, Row>();
        readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        readonly Stopwatch clock = Stopwatch.StartNew();
        double lastT;
        string tab = "cpu", filter = "";
        int selPid = -1;
        readonly StackPanel list = new StackPanel();
        readonly Grid header = new Grid();
        readonly StackPanel footer = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 8, 16, 12) };
        readonly List<double> cpuHist = new List<double>(), memHist = new List<double>(), diskHist = new List<double>(), netHist = new List<double>();
        PerformanceCounter cpuAll, diskR, diskW;
        readonly List<PerformanceCounter> netIn = new List<PerformanceCounter>(), netOut = new List<PerformanceCounter>();
        readonly bool light = Theme.Light;
        Brush fg, sub, line, rowSel;
        readonly int cores = Environment.ProcessorCount;

        ActivityMonitor()
        {
            Title = "Monitor de Atividade";
            Width = 820; Height = 600; MinWidth = 600; MinHeight = 400;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = Theme.UiFont; FontSize = 12.5;
            fg = new SolidColorBrush(light ? Color.FromArgb(235, 0, 0, 0) : Color.FromArgb(245, 255, 255, 255));
            sub = new SolidColorBrush(light ? Color.FromArgb(140, 0, 0, 0) : Color.FromArgb(150, 255, 255, 255));
            line = new SolidColorBrush(light ? Color.FromArgb(22, 0, 0, 0) : Color.FromArgb(24, 255, 255, 255));
            rowSel = Theme.AccentBrush;
            Foreground = fg;
            Background = Native.IsWin11 ? Brushes.Transparent : new SolidColorBrush(light ? Color.FromRgb(243, 243, 246) : Color.FromRgb(32, 32, 36));
            System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome { CaptionHeight = 52, GlassFrameThickness = Native.IsWin11 ? new Thickness(-1) : new Thickness(0), ResizeBorderThickness = new Thickness(6), UseAeroCaptionButtons = true });
            SourceInitialized += delegate
            {
                var h = new WindowInteropHelper(this).Handle;
                var src = HwndSource.FromHwnd(h);
                if (src != null && Native.IsWin11) src.CompositionTarget.BackgroundColor = Colors.Transparent;
                int dark = light ? 0 : 1; Native.DwmSetWindowAttribute(h, 20, ref dark, 4);
                int mica = 2; Native.DwmSetWindowAttribute(h, 38, ref mica, 4);
            };
            var logo = Installer.Logo(); if (logo != null) Icon = logo;

            var root = new DockPanel();
            // barra de cima: título, abas e busca
            var top = new Grid { Height = 52, Margin = new Thickness(14, 0, 150, 0) };
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition());
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            title.Children.Add(new TextBlock { Text = "Monitor de Atividade", FontWeight = FontWeights.Bold, FontSize = 13 });
            subtitle = new TextBlock { Foreground = sub, FontSize = 11 };
            title.Children.Add(subtitle);
            top.Children.Add(title);
            var tabs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(tabs, true);
            var tabBg = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(2), Child = tabs, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(light ? Color.FromArgb(22, 0, 0, 0) : Color.FromArgb(36, 255, 255, 255)) };
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(tabBg, true);
            foreach (var t in new[] { "cpu|CPU", "mem|Memória", "disco|Disco", "rede|Rede" })
            {
                string id = t.Split('|')[0];
                var b = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(14, 4, 14, 4), Cursor = Cursors.Hand, Tag = id, Child = new TextBlock { Text = t.Split('|')[1] } };
                System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(b, true);
                b.MouseLeftButtonUp += delegate { tab = id; PaintTabs(tabs); Refresh(false); };
                tabs.Children.Add(b);
            }
            PaintTabs(tabs);
            Grid.SetColumn(tabBg, 1); top.Children.Add(tabBg);
            var search = new TextBox { Width = 160, Padding = new Thickness(6, 3, 6, 3), Foreground = fg, CaretBrush = fg, BorderThickness = new Thickness(0), VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(light ? Color.FromArgb(22, 0, 0, 0) : Color.FromArgb(36, 255, 255, 255)), ToolTip = "Pesquisar processo" };
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(search, true);
            search.TextChanged += delegate { filter = search.Text.Trim().ToLowerInvariant(); Refresh(false); };
            var sb = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var kill = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand, ToolTip = "Encerrar o processo escolhido",
                Background = new SolidColorBrush(light ? Color.FromArgb(22, 0, 0, 0) : Color.FromArgb(36, 255, 255, 255)), Child = new TextBlock { Text = "Encerrar" } };
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(kill, true);
            kill.MouseLeftButtonUp += delegate { KillSelected(); };
            sb.Children.Add(kill); sb.Children.Add(search);
            Grid.SetColumn(sb, 2); top.Children.Add(sb);
            DockPanel.SetDock(top, System.Windows.Controls.Dock.Top); root.Children.Add(top);

            DockPanel.SetDock(footer, System.Windows.Controls.Dock.Bottom); root.Children.Add(footer);
            DockPanel.SetDock(header, System.Windows.Controls.Dock.Top); root.Children.Add(header);
            root.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = root;

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    var c = new PerformanceCounter("Processor", "% Processor Time", "_Total"); c.NextValue();
                    var r = new PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total"); r.NextValue();
                    var w = new PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total"); w.NextValue();
                    var cat = new PerformanceCounterCategory("Network Interface");
                    var ins = new List<PerformanceCounter>(); var outs = new List<PerformanceCounter>();
                    foreach (var n in cat.GetInstanceNames())
                    {
                        var a = new PerformanceCounter("Network Interface", "Bytes Received/sec", n); a.NextValue(); ins.Add(a);
                        var b = new PerformanceCounter("Network Interface", "Bytes Sent/sec", n); b.NextValue(); outs.Add(b);
                    }
                    Dispatcher.BeginInvoke(new Action(() => { cpuAll = c; diskR = r; diskW = w; netIn.AddRange(ins); netOut.AddRange(outs); }));
                }
                catch (Exception ex) { Program.Log("monitor: contadores: " + ex.Message); }
            });
            timer.Tick += delegate { Refresh(true); };
            Loaded += delegate { Refresh(true); timer.Start(); };
            Closed += delegate { timer.Stop(); foreach (var p in new[] { cpuAll, diskR, diskW }.Concat(netIn).Concat(netOut)) if (p != null) p.Dispose(); };
            KeyDown += (s, e) => { if (e.Key == Key.Delete) KillSelected(); };
        }

        readonly TextBlock subtitle;

        void PaintTabs(StackPanel tabs)
        {
            foreach (Border b in tabs.Children)
            {
                bool sel = (string)b.Tag == tab;
                b.Background = sel ? (light ? Brushes.White : new SolidColorBrush(Color.FromArgb(90, 255, 255, 255))) : Brushes.Transparent;
                ((TextBlock)b.Child).FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal;
            }
            subtitle.Text = tab == "cpu" ? "Todos os processos · CPU" : tab == "mem" ? "Todos os processos · Memória" : tab == "disco" ? "Todos os processos · Disco" : "Rede do computador";
        }

        void Sample()
        {
            double now = clock.Elapsed.TotalSeconds, dt = lastT > 0 ? now - lastT : 0;
            lastT = now;
            var seen = new HashSet<int>();
            foreach (var p in Process.GetProcesses())
            {
                using (p)
                {
                    try
                    {
                        if (p.Id == 0) continue;
                        seen.Add(p.Id);
                        Row r;
                        if (!rows.TryGetValue(p.Id, out r)) { r = new Row { Pid = p.Id, Name = p.ProcessName }; rows[p.Id] = r; }
                        r.MemMb = p.WorkingSet64 / 1048576.0;
                        r.Threads = p.Threads.Count;
                        try
                        {
                            var cpu = p.TotalProcessorTime;
                            if (dt > 0 && r.LastCpu.Ticks > 0) r.Cpu = (cpu - r.LastCpu).TotalSeconds / dt * 100.0;
                            r.LastCpu = cpu;
                            IO_COUNTERS io;
                            if (GetProcessIoCounters(p.Handle, out io))
                            {
                                if (dt > 0 && r.LastRead > 0) { r.ReadKbs = (io.ReadBytes - r.LastRead) / dt / 1024; r.WriteKbs = (io.WriteBytes - r.LastWrite) / dt / 1024; }
                                r.LastRead = io.ReadBytes; r.LastWrite = io.WriteBytes;
                            }
                            if (r.Exe == null) { try { r.Exe = p.MainModule.FileName; } catch { r.Exe = ""; } }
                        }
                        catch { if (r.Exe == null) r.Exe = ""; }   // processos do sistema: sem acesso
                    }
                    catch { }
                }
            }
            foreach (var dead in rows.Keys.Where(k => !seen.Contains(k)).ToList()) rows.Remove(dead);
        }

        static void Push(List<double> h, double v) { h.Add(v); if (h.Count > 60) h.RemoveAt(0); }

        void Refresh(bool sample)
        {
            if (sample)
            {
                Sample();
                try { if (cpuAll != null) Push(cpuHist, cpuAll.NextValue()); } catch { }
                var ms = new MEMSTATUS { Length = (uint)Marshal.SizeOf(typeof(MEMSTATUS)) };
                if (GlobalMemoryStatusEx(ref ms)) Push(memHist, ms.Load);
                try { if (diskR != null) Push(diskHist, (diskR.NextValue() + diskW.NextValue()) / 1048576.0); } catch { }
                try { Push(netHist, (netIn.Sum(c => c.NextValue()) + netOut.Sum(c => c.NextValue())) / 1024.0); } catch { }
            }
            BuildList();
            BuildFooter();
        }

        string[] Columns()
        {
            switch (tab)
            {
                case "mem": return new[] { "Nome do Processo", "Memória", "Threads", "PID" };
                case "disco": return new[] { "Nome do Processo", "Lidos/s", "Gravados/s", "PID" };
                case "rede": return new[] { "Nome do Processo", "% CPU", "Memória", "PID" };
                default: return new[] { "Nome do Processo", "% CPU", "Threads", "PID" };
            }
        }

        Grid MakeRow(string[] cells, bool head, ImageSource icon)
        {
            var g = new Grid { Height = head ? 26 : 24 };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 1; i < cells.Length; i++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            for (int i = 0; i < cells.Length; i++)
            {
                FrameworkElement el;
                var t = new TextBlock { Text = cells[i], VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = head ? sub : fg, FontWeight = head ? FontWeights.SemiBold : FontWeights.Normal, FontSize = head ? 11.5 : 12.5 };
                if (i > 0) { t.HorizontalAlignment = HorizontalAlignment.Right; t.Margin = new Thickness(0, 0, 18, 0); }
                if (i == 0 && !head)
                {
                    var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 0, 0) };
                    sp.Children.Add(new Image { Source = icon, Width = 16, Height = 16, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
                    sp.Children.Add(t);
                    el = sp;
                }
                else { if (i == 0) t.Margin = new Thickness(40, 0, 0, 0); el = t; }
                Grid.SetColumn(el, i); g.Children.Add(el);
            }
            return g;
        }

        ImageSource IconOf(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return null;
            ImageSource img;
            if (icons.TryGetValue(exe, out img)) return img;
            try
            {
                var fi = new SHFILEINFO();
                if (SHGetFileInfo(exe, 0, ref fi, (uint)Marshal.SizeOf(fi), 0x100 | 0x1 /*ICON|SMALLICON*/) != IntPtr.Zero && fi.hIcon != IntPtr.Zero)
                {
                    img = Imaging.CreateBitmapSourceFromHIcon(fi.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    img.Freeze();
                    DestroyIcon(fi.hIcon);
                }
            }
            catch { img = null; }
            icons[exe] = img;
            return img;
        }

        void BuildList()
        {
            var cols = Columns();
            header.Children.Clear();
            var hr = MakeRow(cols, true, null);
            header.Children.Add(new Border { Child = hr, BorderBrush = line, BorderThickness = new Thickness(0, 0, 0, 1) });
            IEnumerable<Row> q = rows.Values;
            if (filter.Length > 0) q = q.Where(r => r.Name.ToLowerInvariant().Contains(filter) || r.Pid.ToString() == filter);
            if (tab == "mem") q = q.OrderByDescending(r => r.MemMb);
            else if (tab == "disco") q = q.OrderByDescending(r => r.ReadKbs + r.WriteKbs);
            else q = q.OrderByDescending(r => r.Cpu).ThenByDescending(r => r.MemMb);
            list.Children.Clear();
            int i = 0;
            foreach (var r in q.Take(120))
            {
                string[] cells;
                double cpu = r.Cpu / Math.Max(1, cores);
                if (tab == "mem") cells = new[] { r.Name, Mem(r.MemMb), r.Threads.ToString(), r.Pid.ToString() };
                else if (tab == "disco") cells = new[] { r.Name, Kb(r.ReadKbs), Kb(r.WriteKbs), r.Pid.ToString() };
                else if (tab == "rede") cells = new[] { r.Name, cpu.ToString("0.0"), Mem(r.MemMb), r.Pid.ToString() };
                else cells = new[] { r.Name, cpu.ToString("0.0"), r.Threads.ToString(), r.Pid.ToString() };
                var g = MakeRow(cells, false, IconOf(r.Exe));
                int pid = r.Pid;
                bool sel = pid == selPid;
                var b = new Border { Child = g, Background = sel ? rowSel : (i % 2 == 1 ? line : Brushes.Transparent) };
                if (sel) foreach (var t in FindTexts(g)) t.Foreground = Brushes.White;
                b.MouseLeftButtonDown += (s, e) =>
                {
                    selPid = pid; BuildList();
                    if (e.ClickCount == 2) Info(pid);
                };
                list.Children.Add(b);
                i++;
            }
        }

        static IEnumerable<TextBlock> FindTexts(DependencyObject d)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
            {
                var c = VisualTreeHelper.GetChild(d, i);
                if (c is TextBlock) yield return (TextBlock)c;
                foreach (var x in FindTexts(c)) yield return x;
            }
            var p = d as Panel;
            if (p != null && VisualTreeHelper.GetChildrenCount(d) == 0)
                foreach (UIElement c in p.Children) { if (c is TextBlock) yield return (TextBlock)c; foreach (var x in FindTexts(c)) yield return x; }
        }

        static string Mem(double mb) { return mb >= 1024 ? (mb / 1024).ToString("0.00") + " GB" : mb.ToString("0.0") + " MB"; }
        static string Kb(double kbs) { return kbs >= 1024 ? (kbs / 1024).ToString("0.0") + " MB" : kbs.ToString("0") + " KB"; }

        void Info(int pid)
        {
            Row r; if (!rows.TryGetValue(pid, out r)) return;
            if (!string.IsNullOrEmpty(r.Exe)) Process.Start("explorer.exe", "/select,\"" + r.Exe + "\"");
        }

        void KillSelected()
        {
            Row r; if (selPid < 0 || !rows.TryGetValue(selPid, out r)) return;
            if (MessageBox.Show(this, "Tem certeza de que deseja encerrar \"" + r.Name + "\" (PID " + r.Pid + ")?\n\nO que não estiver salvo nesse app será perdido.", "Encerrar processo", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try { using (var p = Process.GetProcessById(r.Pid)) p.Kill(); }
            catch (Exception ex) { MessageBox.Show(this, "Não foi possível encerrar: " + ex.Message, "Monitor de Atividade"); }
            selPid = -1; Refresh(true);
        }

        void BuildFooter()
        {
            footer.Children.Clear();
            if (tab == "cpu")
            {
                double c = cpuHist.Count > 0 ? cpuHist[cpuHist.Count - 1] : 0;
                footer.Children.Add(Stats(new[] { "Uso da CPU: " + c.ToString("0.0") + "%", "Processadores: " + cores, "Processos: " + rows.Count, "Threads: " + rows.Values.Sum(x => x.Threads) }));
                footer.Children.Add(Graph("CARGA DA CPU", cpuHist, 100, Color.FromRgb(52, 199, 89)));
            }
            else if (tab == "mem")
            {
                var ms = new MEMSTATUS { Length = (uint)Marshal.SizeOf(typeof(MEMSTATUS)) };
                GlobalMemoryStatusEx(ref ms);
                double tot = ms.TotalPhys / 1073741824.0, used = (ms.TotalPhys - ms.AvailPhys) / 1073741824.0;
                footer.Children.Add(Stats(new[] { "Memória física: " + tot.ToString("0.0") + " GB", "Memória usada: " + used.ToString("0.0") + " GB", "Disponível: " + (tot - used).ToString("0.0") + " GB", "Arquivo de paginação: " + ((ms.TotalPage - ms.TotalPhys) / 1073741824.0).ToString("0.0") + " GB" }));
                double load = memHist.Count > 0 ? memHist[memHist.Count - 1] : 0;
                footer.Children.Add(Graph("PRESSÃO DA MEMÓRIA", memHist, 100, load > 85 ? Color.FromRgb(255, 59, 48) : load > 70 ? Color.FromRgb(255, 204, 0) : Color.FromRgb(52, 199, 89)));
            }
            else if (tab == "disco")
            {
                double v = diskHist.Count > 0 ? diskHist[diskHist.Count - 1] : 0;
                footer.Children.Add(Stats(new[] { "Leitura + gravação agora: " + v.ToString("0.0") + " MB/s", "Pico (2 min): " + (diskHist.Count > 0 ? diskHist.Max() : 0).ToString("0.0") + " MB/s" }));
                footer.Children.Add(Graph("DISCO (MB/s)", diskHist, Math.Max(5, diskHist.Count > 0 ? diskHist.Max() : 5), Color.FromRgb(0, 122, 255)));
            }
            else
            {
                double v = netHist.Count > 0 ? netHist[netHist.Count - 1] : 0;
                footer.Children.Add(Stats(new[] { "Recebidos + enviados agora: " + Kb(v) + "/s", "Pico (2 min): " + Kb(netHist.Count > 0 ? netHist.Max() : 0) + "/s" }));
                footer.Children.Add(Graph("REDE", netHist, Math.Max(50, netHist.Count > 0 ? netHist.Max() : 50), Color.FromRgb(175, 82, 222)));
            }
        }

        FrameworkElement Stats(string[] lines)
        {
            var sp = new StackPanel { Width = 300, VerticalAlignment = VerticalAlignment.Center };
            foreach (var l in lines) sp.Children.Add(new TextBlock { Text = l, Margin = new Thickness(0, 2, 0, 2) });
            return sp;
        }

        FrameworkElement Graph(string title, List<double> h, double max, Color c)
        {
            double w = 260, ht = 70;
            var sp = new StackPanel { Margin = new Thickness(30, 0, 0, 0) };
            sp.Children.Add(new TextBlock { Text = title, Foreground = sub, FontSize = 10.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) });
            var cv = new Canvas { Width = w, Height = ht, Background = new SolidColorBrush(light ? Color.FromArgb(18, 0, 0, 0) : Color.FromArgb(30, 255, 255, 255)), ClipToBounds = true };
            if (h.Count >= 2)
            {
                var poly = new Polygon { Fill = new SolidColorBrush(Color.FromArgb(110, c.R, c.G, c.B)), Stroke = new SolidColorBrush(c), StrokeThickness = 1.2 };
                double step = w / 59.0, x0 = w - (h.Count - 1) * step;
                poly.Points.Add(new Point(x0, ht));
                for (int i = 0; i < h.Count; i++) poly.Points.Add(new Point(x0 + i * step, ht - Math.Min(1, h[i] / max) * (ht - 2)));
                poly.Points.Add(new Point(w, ht));
                cv.Children.Add(poly);
            }
            sp.Children.Add(new Border { CornerRadius = new CornerRadius(6), ClipToBounds = true, Child = cv });
            return sp;
        }
    }

    /// <summary>Itens Recentes do menu do logo: apps abertos pelo Dock e documentos recentes do Windows.</summary>
    public static class RecentItems
    {
        public static MenuItem Menu()
        {
            var root = new MenuItem { Header = "Itens Recentes" };
            root.Items.Add(new MenuItem { Header = "Aplicativos", IsEnabled = false });
            int n = 0;
            try
            {
                string f = Path.Combine(Settings.Dir, "recentes.txt");
                if (File.Exists(f))
                    foreach (var line in File.ReadAllLines(f, System.Text.Encoding.UTF8).Take(10))
                    {
                        var p = line.TrimStart('﻿').Split('|');
                        if (p.Length < 2) continue;
                        string target = p[1];
                        if (!target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) && !File.Exists(target)) continue;
                        var mi = new MenuItem { Header = p[0] };
                        try { mi.Icon = new Image { Source = IconStyle.MacIcon(target, p[0], 32), Width = 16, Height = 16 }; } catch { }
                        mi.Click += delegate { SysInfo.Open(target); };
                        root.Items.Add(mi); n++;
                    }
            }
            catch { }
            if (n == 0) root.Items.Add(new MenuItem { Header = "Nenhum", IsEnabled = false });
            root.Items.Add(new Separator());
            root.Items.Add(new MenuItem { Header = "Documentos", IsEnabled = false });
            int d = 0;
            foreach (var doc in Documents(10))
            {
                string path = doc;
                var mi = new MenuItem { Header = Path.GetFileName(path).Replace("_", "__"), ToolTip = path };
                mi.Click += delegate { SysInfo.Open(path); };
                root.Items.Add(mi); d++;
            }
            if (d == 0) root.Items.Add(new MenuItem { Header = "Nenhum", IsEnabled = false });
            return root;
        }

        /// <summary>Arquivos abertos há pouco (atalhos da pasta Recentes do Windows), sem pastas e sem os que sumiram.</summary>
        public static List<string> Documents(int max)
        {
            var list = new List<string>();
            try
            {
                string dir = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                object sh = Activator.CreateInstance(t);
                foreach (var lnk in new DirectoryInfo(dir).GetFiles("*.lnk").OrderByDescending(f => f.LastWriteTime).Take(60))
                {
                    try
                    {
                        object sc = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { lnk.FullName });
                        string target = (string)sc.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, sc, null);
                        Marshal.ReleaseComObject(sc);
                        if (string.IsNullOrEmpty(target) || !File.Exists(target)) continue;
                        if (list.Contains(target, StringComparer.OrdinalIgnoreCase)) continue;
                        list.Add(target);
                        if (list.Count >= max) break;
                    }
                    catch { }
                }
                Marshal.ReleaseComObject(sh);
            }
            catch (Exception ex) { Program.Log("recentes: " + ex.Message); }
            return list;
        }
    }

    /// <summary>Janela "Compartilhar" do Windows (Compartilhamento por Proximidade, e-mail, apps) para um arquivo.</summary>
    public static class ShareSheet
    {
        [ComImport, Guid("3A3DCD6C-3EAB-43DC-BCDE-45671CE800C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDataTransferManagerInterop
        {
            IntPtr GetForWindow(IntPtr appWindow, ref Guid riid);
            void ShowShareUIForWindow(IntPtr appWindow);
        }
        [DllImport("combase.dll", PreserveSig = false)] static extern void RoGetActivationFactory(IntPtr classId, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object factory);
        [DllImport("combase.dll", PreserveSig = false)] static extern void WindowsCreateString([MarshalAs(UnmanagedType.LPWStr)] string s, int len, out IntPtr h);
        [DllImport("combase.dll", PreserveSig = false)] static extern void WindowsDeleteString(IntPtr h);

        static Window host;

        public static void File(string path)
        {
            try
            {
                var file = WinRtWait.Await(Windows.Storage.StorageFile.GetFileFromPathAsync(path));
                if (host == null)
                {
                    host = new Window { Width = 1, Height = 1, Left = -10000, Top = -10000, ShowInTaskbar = false, WindowStyle = WindowStyle.None, Title = "Compartilhar" };
                    host.Show();
                }
                IntPtr hwnd = new WindowInteropHelper(host).Handle;
                string cls = "Windows.ApplicationModel.DataTransfer.DataTransferManager";
                IntPtr hs; WindowsCreateString(cls, cls.Length, out hs);
                object f;
                Guid iidInterop = typeof(IDataTransferManagerInterop).GUID;
                try { RoGetActivationFactory(hs, ref iidInterop, out f); } finally { WindowsDeleteString(hs); }
                var interop = (IDataTransferManagerInterop)f;
                Guid iidDtm = new Guid("A5CAEE9B-8708-49D1-8D36-67D25A8DA00C");
                IntPtr p = interop.GetForWindow(hwnd, ref iidDtm);
                var dtm = (Windows.ApplicationModel.DataTransfer.DataTransferManager)Marshal.GetObjectForIUnknown(p);
                Marshal.Release(p);
                dtm.DataRequested += (s, e) =>
                {
                    e.Request.Data.Properties.Title = System.IO.Path.GetFileName(path);
                    e.Request.Data.SetStorageItems(new Windows.Storage.IStorageItem[] { file });
                };
                interop.ShowShareUIForWindow(hwnd);
            }
            catch (Exception ex)
            {
                Program.Log("compartilhar: " + ex.Message);
                Process.Start("explorer.exe", "/select,\"" + path + "\"");
            }
        }
    }
}
