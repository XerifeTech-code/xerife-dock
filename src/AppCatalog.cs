using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>Pastas do Launchpad: "Outros" automática para utilitários do Windows + pastas criadas pelo usuário.</summary>
    public static class LaunchFolders
    {
        static Dictionary<string, string> map;
        static string FilePath { get { return System.IO.Path.Combine(Settings.Dir, "pastas_launchpad.txt"); } }
        static readonly string[] sysGuids = { "{1ac14e77-02e7-4e5d-b744-2eb1ae5198b7}", "{d65231b0-b2f1-4857-a4ce-a8e7c6ea7d27}", "{f38bf404-1d43-42f2-9305-67de0b28fc23}" };
        static readonly string[] sysNames = { "odbc", "desfragment", "diagnóstico de memória", "editor do registro", "configuração do sistema", "gerenciamento do computador",
            "informações do sistema", "monitor de recursos", "monitor de desempenho", "serviços", "visualizador de eventos", "agendador de tarefas", "limpeza de disco",
            "unidade de recuperação", "iscsi", "política de segurança", "painel de controle", "mapa de caracteres", "gravador de passos", "teclado virtual",
            "powershell ise", "ferramentas do windows", "executar", "gerenciamento de impress" };

        static void Load()
        {
            if (map != null) return;
            map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (System.IO.File.Exists(FilePath))
                    foreach (var l in System.IO.File.ReadAllLines(FilePath, System.Text.Encoding.UTF8))
                    { int i = l.LastIndexOf('|'); if (i > 0) map[l.Substring(0, i)] = l.Substring(i + 1); }
            }
            catch { }
        }

        public static string FolderOf(AppEntry a)
        {
            Load();
            string f;
            if (map.TryGetValue(a.Id, out f)) return f == "-" ? null : f;
            string id = a.Id.ToLowerInvariant(), n = a.Name.ToLowerInvariant();
            if (sysGuids.Any(g => id.StartsWith(g)) || sysNames.Any(s => n.Contains(s))) return "Outros";
            return null;
        }

        public static void Set(AppEntry a, string folder)
        {
            Load();
            map[a.Id] = string.IsNullOrWhiteSpace(folder) ? "-" : folder.Trim();
            try { System.IO.File.WriteAllLines(FilePath, map.Select(kv => kv.Key + "|" + kv.Value).ToArray(), System.Text.Encoding.UTF8); } catch { }
        }
    }

    /// <summary>Ordem dos ícones do Launchpad escolhida pelo usuário (arrastar para reorganizar).</summary>
    public static class LaunchOrder
    {
        static List<string> ids;
        static string FilePath { get { return System.IO.Path.Combine(Settings.Dir, "launchpad_ordem.txt"); } }

        static void Load()
        {
            if (ids != null) return;
            ids = new List<string>();
            try { if (System.IO.File.Exists(FilePath)) ids.AddRange(System.IO.File.ReadAllLines(FilePath, System.Text.Encoding.UTF8)); } catch { }
        }

        /// <summary>Quem não está na lista (apps novos) vai para o fim, na ordem alfabética de sempre.</summary>
        public static List<AppEntry> Sort(List<AppEntry> list)
        {
            Load();
            if (ids.Count == 0) return list;
            var pos = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < ids.Count; i++) pos[ids[i]] = i;
            return list.OrderBy(a => { int p; return pos.TryGetValue(a.Id, out p) ? p : int.MaxValue; }).ToList();
        }

        public static void Save(IEnumerable<string> order)
        {
            ids = order.ToList();
            try { System.IO.File.WriteAllLines(FilePath, ids.ToArray(), System.Text.Encoding.UTF8); } catch { }
        }
    }

    /// <summary>Categorias do "Apps" do macOS Tahoe, adivinhadas pelo nome do app.</summary>
    public static class AppCategories
    {
        static readonly string[][] rules =
        {
            new[] { "Internet", "chrome", "edge", "firefox", "opera", "brave", "vivaldi", "navegador", "browser", "tor browser", "internet" },
            new[] { "Comunicação", "whatsapp", "telegram", "discord", "teams", "zoom", "skype", "slack", "outlook", "mail", "e-mail", "email", "signal", "messenger", "thunderbird", "vincular ao celular", "phone link" },
            new[] { "Produtividade", "word", "excel", "powerpoint", "onenote", "office", "notion", "bloco de notas", "notepad", "notas", "acrobat", "pdf", "calendário", "calendar", "to do", "tarefas", "libreoffice", "obsidian", "claude", "chatgpt", "copilot", "gemini", "evernote", "trello", "access", "publisher", "wordpad" },
            new[] { "Criatividade", "photoshop", "premiere", "illustrator", "lightroom", "after effects", "audition", "capcut", "davinci", "resolve", "obs", "paint", "gimp", "blender", "krita", "audacity", "figma", "canva", "clipchamp", "fotos", "photos", "câmera", "camera", "gravador", "vegas", "filmora", "inkscape", "handbrake", "fl studio", "ableton", "comfyui", "affinity" },
            new[] { "Desenvolvimento", "visual studio", "vs code", "code", "git", "python", "idle", "node", "terminal", "powershell", "prompt de comando", "android studio", "intellij", "pycharm", "docker", "wsl", "ubuntu", "sql", "postman", "dev home", "unity", "unreal", "notepad++", "sublime", "github" },
            new[] { "Jogos", "steam", "epic games", "xbox", "game", "jogo", "riot", "valorant", "league of legends", "battle.net", "ubisoft", "ea app", "gog", "roblox", "minecraft", "solitaire", "paciência", "fortnite", "emulador", "bluestacks" },
            new[] { "Entretenimento", "spotify", "netflix", "prime video", "disney", "youtube", "vlc", "media player", "música", "music", "filmes", "movies", "tv", "deezer", "twitch", "kodi", "plex", "itunes", "apple tv", "globoplay", "max" },
            new[] { "Utilitários", "7-zip", "winrar", "calculadora", "calculator", "relógio", "clock", "captura", "snip", "everything", "sharex", "powertoys", "ccleaner", "backup", "anydesk", "teamviewer", "vpn", "nvidia", "amd", "radeon", "intel", "lenovo", "dell", "hp ", "logitech", "razer", "realtek", "dolby", "sandisk", "dispositivos apple", "icloud", "onedrive", "google drive", "dropbox", "microsoft store", "loja", "clima", "weather", "mapas", "maps", "notas autoadesivas", "sticky", "ação com um clique", "assistência rápida", "xerife" },
            new[] { "Sistema", "configurações", "painel de controle", "gerenciador", "ferramentas do windows", "segurança do windows", "windows security", "editor do registro", "conexão de área de trabalho remota", "console", "monitor de", "serviços", "visualizador de eventos", "limpeza de disco", "desfragment", "informações do sistema", "teclado virtual", "lupa", "narrador", "introdução", "get started", "dicas", "backup do windows", "windows" },
        };

        public static string Of(AppEntry a)
        {
            string n = " " + (a.Name ?? "").ToLowerInvariant() + " ";
            foreach (var r in rules)
                for (int i = 1; i < r.Length; i++)
                {
                    string k = r[i];
                    // palavras curtas ("tv", "max", "code") só contam como palavra inteira
                    bool hit = k.Length <= 4 ? n.Contains(" " + k + " ") || n.StartsWith(" " + k + " ") : n.Contains(k);
                    if (hit) return r[0];
                }
            if (LaunchFolders.FolderOf(a) == "Outros") return "Sistema";
            return "Outros";
        }

        /// <summary>Lista de "pastas" de categoria, na ordem do macOS, só com as que têm apps.</summary>
        public static List<AppEntry> Group(List<AppEntry> apps)
        {
            var order = rules.Select(r => r[0]).Concat(new[] { "Outros" }).ToList();
            return apps.GroupBy(Of).OrderBy(g => order.IndexOf(g.Key))
                .Select(g => new AppEntry { IsFolder = true, Name = g.Key, Id = "cat:" + g.Key, Children = g.ToList() }).ToList();
        }
    }

    public class AppEntry
    {
        public bool IsFolder;
        public List<AppEntry> Children;
        public string Name, Id;          // Id = caminho dentro de shell:AppsFolder
        public BitmapSource Icon;
        public Action IconChanged;   // avisado (na thread da interface) quando o ícone fica pronto
        public string Target { get { return @"shell:AppsFolder\" + Id; } }
    }

    /// <summary>Todos os apps instalados (mesma lista do menu Iniciar, inclusive da Microsoft Store).</summary>
    public static class AppCatalog
    {
        static List<AppEntry> apps;
        static DateTime loadedAt = DateTime.MinValue;
        static bool loading;
        static readonly List<Action<List<AppEntry>>> waiting = new List<Action<List<AppEntry>>>();
        public const int IconSize = 128;

        public static List<AppEntry> Current { get { return apps; } }

        public static void Preload(Dispatcher d) { Get(d, null); }

        /// <summary>Força recarregar a lista na próxima vez (depois de desinstalar um app).</summary>
        public static void Invalidate() { loadedAt = DateTime.MinValue; }

        /// <summary>Joga fora a lista e os ícones (depois de trocar o estilo dos ícones).</summary>
        public static void Reset() { if (!loading) apps = null; loadedAt = DateTime.MinValue; }

        /// <summary>Entrega a lista (na thread da interface). Recarrega em segundo plano se tiver mais de 2 min.</summary>
        public static void Get(Dispatcher d, Action<List<AppEntry>> done)
        {
            if (apps != null && done != null) done(apps);
            bool stale = (DateTime.Now - loadedAt).TotalMinutes > 2;
            if (apps != null && !stale) return;
            if (apps == null && done != null) waiting.Add(done);
            if (loading) return;
            loading = true;
            var th = new Thread(() =>
            {
                // 1) só os nomes (rápido) → o Launchpad já aparece
                List<AppEntry> list;
                try { list = Enumerate(); } catch (Exception ex) { Program.Log("Launchpad: " + ex); list = new List<AppEntry>(); }
                var old = apps;
                if (old != null)   // reaproveita ícones já prontos
                    foreach (var a in list) { var o = old.FirstOrDefault(x => x.Id == a.Id); if (o != null) a.Icon = o.Icon; }
                d.BeginInvoke(new Action(() =>
                {
                    apps = list; loadedAt = DateTime.Now;
                    var w = waiting.ToList(); waiting.Clear();
                    foreach (var a in w) a(list);
                }));
                // 2) ícones no estilo macOS (com cache em disco), entregues aos poucos
                var batch = new List<KeyValuePair<AppEntry, BitmapSource>>();
                foreach (var a in list)
                {
                    if (a.Icon != null) continue;
                    BitmapSource ic = null;
                    try { ic = IconStyle.MacIcon(a.Target, a.Name, IconSize); } catch { }
                    if (ic == null) continue;
                    batch.Add(new KeyValuePair<AppEntry, BitmapSource>(a, ic));
                    if (batch.Count >= 12) { Deliver(d, batch); batch = new List<KeyValuePair<AppEntry, BitmapSource>>(); }
                }
                Deliver(d, batch);
                d.BeginInvoke(new Action(() => loading = false));
            });
            th.SetApartmentState(ApartmentState.STA);
            th.IsBackground = true;
            th.Start();
        }

        static void Deliver(Dispatcher d, List<KeyValuePair<AppEntry, BitmapSource>> batch)
        {
            if (batch.Count == 0) return;
            d.BeginInvoke(new Action(() =>
            {
                foreach (var kv in batch) { kv.Key.Icon = kv.Value; if (kv.Key.IconChanged != null) kv.Key.IconChanged(); }
            }), DispatcherPriority.Background);
        }

        static readonly string[] skipWords = { "desinstalar", "uninstall", "leia-me", "readme", "read me", "help", "ajuda de", "documentation", "documentação", "release notes", "license", "licença", "website", "site da web" };
        static readonly string[] skipExt = { ".txt", ".chm", ".url", ".html", ".htm", ".pdf", ".rtf", ".ini", ".log", ".md" };

        static List<AppEntry> Enumerate()
        {
            Type t = Type.GetTypeFromProgID("Shell.Application");
            object sh = Activator.CreateInstance(t);
            object folder = t.InvokeMember("NameSpace", BindingFlags.InvokeMethod, null, sh, new object[] { "shell:AppsFolder" });
            object items = folder.GetType().InvokeMember("Items", BindingFlags.InvokeMethod, null, folder, null);
            int count = (int)items.GetType().InvokeMember("Count", BindingFlags.GetProperty, null, items, null);
            var list = new List<AppEntry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < count; i++)
            {
                object it = null;
                try
                {
                    it = items.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, items, new object[] { i });
                    string name = (string)it.GetType().InvokeMember("Name", BindingFlags.GetProperty, null, it, null);
                    string path = (string)it.GetType().InvokeMember("Path", BindingFlags.GetProperty, null, it, null);
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(path)) continue;
                    string ln = name.ToLowerInvariant(), lp = path.ToLowerInvariant();
                    if (skipWords.Any(w => ln.Contains(w))) continue;
                    if (skipExt.Any(e => lp.EndsWith(e))) continue;
                    if (lp.StartsWith("http")) continue;
                    if (!seen.Add(name)) continue;
                    list.Add(new AppEntry { Name = name, Id = path });
                }
                catch { }
                finally { if (it != null && Marshal.IsComObject(it)) Marshal.ReleaseComObject(it); }
            }
            Marshal.ReleaseComObject(items); Marshal.ReleaseComObject(folder); Marshal.ReleaseComObject(sh);

            var cmp = new CultureInfo("pt-BR").CompareInfo;
            list.Sort((a, b) => cmp.Compare(a.Name, b.Name, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace));
            return list;
        }
    }
}
