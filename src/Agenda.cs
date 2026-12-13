using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace XerifeDock
{
    public class AgendaEvent { public DateTime When; public string Title = ""; public bool Warned; }

    /// <summary>Eventos da Agenda (ficam em "agenda.txt" na pasta de dados). Avisa 5 minutos antes, pela Central de Notificações.</summary>
    public static class AgendaStore
    {
        static List<AgendaEvent> evs;
        static DispatcherTimer timer;
        static string FilePath { get { return Path.Combine(Settings.Dir, "agenda.txt"); } }

        static List<AgendaEvent> All
        {
            get
            {
                if (evs != null) return evs;
                evs = new List<AgendaEvent>();
                try
                {
                    if (File.Exists(FilePath))
                        foreach (var l in File.ReadAllLines(FilePath, Encoding.UTF8))
                        {
                            var p = l.Split(new[] { '|' }, 3); DateTime d;
                            if (p.Length >= 2 && DateTime.TryParseExact(p[0], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                                evs.Add(new AgendaEvent { When = d, Title = p[1], Warned = p.Length > 2 && p[2] == "1" });
                        }
                }
                catch { }
                return evs;
            }
        }

        static void Save()
        {
            try
            {
                var keep = All.Where(e => e.When > DateTime.Now.AddDays(-2)).OrderBy(e => e.When).ToList();   // eventos velhos somem sozinhos
                evs = keep;
                File.WriteAllLines(FilePath, keep.Select(e => e.When.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "|" + e.Title.Replace("|", "/").Replace("\n", " ") + "|" + (e.Warned ? "1" : "0")), new UTF8Encoding(false));
            }
            catch (Exception ex) { Program.Log("Agenda: " + ex.Message); }
            Start();
        }

        public static List<AgendaEvent> Upcoming(int n)
        {
            var now = DateTime.Now;
            return All.Where(e => e.When >= now.AddMinutes(-30)).OrderBy(e => e.When).Take(n).ToList();
        }

        public static void Delete(AgendaEvent e) { All.Remove(e); Save(); }

        /// <summary>Lembrete: só fica um relógio ligado enquanto houver evento por vir.</summary>
        public static void Start()
        {
            bool any = All.Any(e => !e.Warned && e.When > DateTime.Now.AddMinutes(-5));
            if (!any) { if (timer != null) timer.Stop(); return; }
            if (timer == null)
            {
                timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
                timer.Tick += delegate
                {
                    var now = DateTime.Now; bool changed = false;
                    foreach (var e in All.Where(x => !x.Warned && x.When <= now.AddMinutes(5)).ToList())
                    {
                        e.Warned = true; changed = true;
                        if (e.When > now.AddMinutes(-10))
                            Notifications.Post("Agenda", e.Title, (e.When <= now ? "Agora" : "Em " + Math.Max(1, (int)Math.Ceiling((e.When - now).TotalMinutes)) + " min") + " · " + e.When.ToString("HH:mm"));
                    }
                    if (changed) Save();
                };
            }
            timer.Start();
        }

        /// <summary>Janela para criar ou editar um evento. Devolve true se salvou.</summary>
        public static bool Ask(AgendaEvent edit)
        {
            var w = new Window { Title = edit == null ? "Novo evento" : "Editar evento", Width = 340, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen, FontFamily = Theme.UiFont, Topmost = true };
            var sp = new StackPanel { Margin = new Thickness(16) };
            sp.Children.Add(new TextBlock { Text = "Título", Margin = new Thickness(0, 0, 0, 4) });
            var title = new TextBox { Text = edit != null ? edit.Title : "", Padding = new Thickness(4) };
            sp.Children.Add(title);
            sp.Children.Add(new TextBlock { Text = "Dia e hora", Margin = new Thickness(0, 12, 0, 4) });
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var next = DateTime.Now.AddHours(1);
            DateTime start = edit != null ? edit.When : next.Date.AddHours(next.Hour);
            var date = new DatePicker { SelectedDate = start.Date, Width = 150 };
            var time = new TextBox { Text = start.ToString("HH:mm"), Width = 70, Margin = new Thickness(10, 0, 0, 0), Padding = new Thickness(4), VerticalContentAlignment = VerticalAlignment.Center };
            row.Children.Add(date); row.Children.Add(time); sp.Children.Add(row);
            sp.Children.Add(new TextBlock { Text = "Você recebe um aviso 5 minutos antes.", Opacity = 0.6, FontSize = 11.5, Margin = new Thickness(0, 8, 0, 0) });
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            var cancel = new Button { Content = "Cancelar", Padding = new Thickness(14, 4, 14, 4), IsCancel = true };
            var ok = new Button { Content = "Salvar", Padding = new Thickness(14, 4, 14, 4), Margin = new Thickness(8, 0, 0, 0), IsDefault = true };
            buttons.Children.Add(cancel); buttons.Children.Add(ok); sp.Children.Add(buttons);
            w.Content = sp;
            bool saved = false;
            ok.Click += delegate
            {
                TimeSpan ts;
                if (title.Text.Trim().Length == 0) { title.Focus(); return; }
                if (!date.SelectedDate.HasValue || !TimeSpan.TryParse(time.Text.Trim().Replace('h', ':'), out ts) || ts.TotalHours >= 24) { MessageBox.Show(w, "Escreva a hora assim: 14:30", "Agenda"); return; }
                var when = date.SelectedDate.Value.Date + ts;
                if (edit != null) { edit.Title = title.Text.Trim(); edit.When = when; edit.Warned = false; }
                else All.Add(new AgendaEvent { Title = title.Text.Trim(), When = when });
                Save(); saved = true; w.Close();
            };
            w.Loaded += delegate { title.Focus(); };
            w.ShowDialog();
            return saved;
        }
    }

    /// <summary>Texto do widget Notas (fica em "notas.txt").</summary>
    public static class NotesStore
    {
        static string FilePath { get { return Path.Combine(Settings.Dir, "notas.txt"); } }
        static string cache;
        public static string Text { get { if (cache == null) { try { cache = File.Exists(FilePath) ? File.ReadAllText(FilePath, Encoding.UTF8) : ""; } catch { cache = ""; } } return cache; } }

        public static void Edit()
        {
            var w = new Window { Title = "Notas", Width = 360, Height = 320, WindowStartupLocation = WindowStartupLocation.CenterScreen, FontFamily = Theme.UiFont, Topmost = true };
            var tb = new TextBox { Text = Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontSize = 14, Padding = new Thickness(10), BorderThickness = new Thickness(0),
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 246, 180)), Foreground = System.Windows.Media.Brushes.Black };
            w.Content = tb;
            w.Loaded += delegate { tb.Focus(); tb.CaretIndex = tb.Text.Length; };
            w.Closed += delegate
            {
                cache = tb.Text;
                try { File.WriteAllText(FilePath, cache, new UTF8Encoding(false)); } catch (Exception ex) { Program.Log("Notas: " + ex.Message); }
            };
            w.ShowDialog();
        }
    }
}
