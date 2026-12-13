using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XerifeDock
{
    /// <summary>Ícones em alta resolução (256 px) pelo Shell do Windows, inclusive apps da Store.</summary>
    public static class IconLoader
    {
        static readonly Dictionary<string, BitmapSource> cache = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);

        public static BitmapSource Load(string name) { return Load(name, 256); }

        /// <summary>Seguro para chamar de outras threads (STA); a imagem volta congelada.</summary>
        public static BitmapSource Load(string name, int size)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string key = size + "|" + name;
            BitmapSource b;
            lock (cache) { if (cache.TryGetValue(key, out b)) return b; }
            b = LoadUncached(name, size);
            if (b != null) lock (cache) cache[key] = b;
            return b;
        }

        public static void Forget(string name) { if (name != null) lock (cache) cache.Remove("256|" + name); }

        public static bool Exists(string name)
        {
            IShellItemImageFactory f = null;
            try
            {
                Guid iid = typeof(IShellItemImageFactory).GUID;
                return Native.SHCreateItemFromParsingName(name, IntPtr.Zero, ref iid, out f) == 0 && f != null;
            }
            catch { return false; }
            finally { if (f != null) Marshal.ReleaseComObject(f); }
        }

        static BitmapSource LoadUncached(string name, int size)
        {
            IShellItemImageFactory f = null; IntPtr hbm = IntPtr.Zero;
            try
            {
                Guid iid = typeof(IShellItemImageFactory).GUID;
                if (Native.SHCreateItemFromParsingName(name, IntPtr.Zero, ref iid, out f) != 0 || f == null) return null;
                if (f.GetImage(new SIZE(size, size), 0x4 /*ICONONLY*/, out hbm) != 0 || hbm == IntPtr.Zero) return null;
                return FromHBitmap(hbm);
            }
            catch { return null; }
            finally
            {
                if (hbm != IntPtr.Zero) Native.DeleteObject(hbm);
                if (f != null) Marshal.ReleaseComObject(f);
            }
        }

        static BitmapSource FromHBitmap(IntPtr hbm)
        {
            DIBSECTION ds;
            int r = Native.GetObjectDib(hbm, Marshal.SizeOf(typeof(DIBSECTION)), out ds);
            if (r == 0 || ds.dsBm.bmBits == IntPtr.Zero || ds.dsBm.bmBitsPixel != 32)
            {
                var b0 = Imaging.CreateBitmapSourceFromHBitmap(hbm, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                b0.Freeze(); return b0;
            }
            int w = ds.dsBm.bmWidth, h = Math.Abs(ds.dsBm.bmHeight), stride = ds.dsBm.bmWidthBytes;
            byte[] px = new byte[stride * h];
            Marshal.Copy(ds.dsBm.bmBits, px, 0, px.Length);
            if (ds.dsBmih.biHeight > 0)
            {
                byte[] flip = new byte[px.Length];
                for (int y = 0; y < h; y++) Buffer.BlockCopy(px, y * stride, flip, (h - 1 - y) * stride, stride);
                px = flip;
            }
            bool alpha = false;
            for (int i = 3; i < px.Length; i += 4) if (px[i] != 0) { alpha = true; break; }
            var bs = BitmapSource.Create(w, h, 96, 96, alpha ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, px, stride);
            bs.Freeze();
            return bs;
        }
    }

    public class WinInfo { public IntPtr Hwnd; public string Exe; public string Aumid; public string Title; }

    /// <summary>Lista as janelas que o Windows mostraria na barra de tarefas.</summary>
    public static class Tracker
    {
        static readonly PROPERTYKEY AumidKey = new PROPERTYKEY(new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), 5);
        static readonly HashSet<string> skipClasses = new HashSet<string> {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow" };

        public static List<WinInfo> Scan(uint ownPid)
        {
            var list = new List<WinInfo>();
            Native.EnumWindows(delegate (IntPtr h, IntPtr l)
            {
                if (!IsTaskWindow(h)) return true;
                uint pid; Native.GetWindowThreadProcessId(h, out pid);
                if (pid == ownPid) return true;
                string exe = ExePath(pid);
                if (exe != null && exe.EndsWith(@"\xerifedock.exe")) return true;   // outra cópia do próprio Dock (ex.: versão portátil aberta junto)
                list.Add(new WinInfo { Hwnd = h, Exe = exe, Aumid = Aumid(h), Title = Native.TitleOf(h) });
                return true;
            }, IntPtr.Zero);
            return list;
        }

        static bool IsTaskWindow(IntPtr h)
        {
            if (!Native.IsWindowVisible(h)) return false;
            int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
            bool appWin = (ex & Native.WS_EX_APPWINDOW) != 0;
            if (!appWin)
            {
                if (Native.GetWindow(h, Native.GW_OWNER) != IntPtr.Zero) return false;
                if ((ex & Native.WS_EX_TOOLWINDOW) != 0) return false;
                if ((ex & Native.WS_EX_NOACTIVATE) != 0) return false;
            }
            if (Native.GetWindowTextLength(h) == 0) return false;
            int cloaked;
            if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return false;
            if (skipClasses.Contains(Native.ClassOf(h))) return false;
            return true;
        }

        public static string ExePath(uint pid)
        {
            IntPtr hp = Native.OpenProcess(0x1000, false, pid);
            if (hp == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024); int n = sb.Capacity;
                return Native.QueryFullProcessImageName(hp, 0, sb, ref n) ? sb.ToString().ToLowerInvariant() : null;
            }
            finally { Native.CloseHandle(hp); }
        }

        static string Aumid(IntPtr h)
        {
            IPropertyStore ps = null;
            try
            {
                Guid iid = typeof(IPropertyStore).GUID;
                if (Native.SHGetPropertyStoreForWindow(h, ref iid, out ps) != 0 || ps == null) return null;
                PROPERTYKEY k = AumidKey; PROPVARIANT pv;
                if (ps.GetValue(ref k, out pv) != 0) return null;
                string s = pv.vt == 31 ? Marshal.PtrToStringUni(pv.p) : null;
                Native.PropVariantClear(ref pv);
                return string.IsNullOrEmpty(s) ? null : s.ToLowerInvariant();
            }
            catch { return null; }
            finally { if (ps != null) Marshal.ReleaseComObject(ps); }
        }

        public static string ResolveShortcut(string lnk)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                object sh = Activator.CreateInstance(t);
                object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                string target = (string)sc.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null);
                Marshal.ReleaseComObject(sc); Marshal.ReleaseComObject(sh);
                return string.IsNullOrEmpty(target) ? null : target;
            }
            catch { return null; }
        }

        public static string FriendlyName(string exe)
        {
            try
            {
                var vi = FileVersionInfo.GetVersionInfo(exe);
                if (!string.IsNullOrWhiteSpace(vi.FileDescription)) return vi.FileDescription.Trim();
            }
            catch { }
            return Path.GetFileNameWithoutExtension(exe ?? "App");
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge; public RECT rc; public IntPtr lParam; }

    /// <summary>Reserva uma faixa na borda inferior (igual à barra de tarefas) para janelas maximizadas não ficarem atrás do dock.</summary>
    public class AppBar
    {
        [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA d);
        const uint ABM_NEW = 0, ABM_REMOVE = 1, ABM_QUERYPOS = 2, ABM_SETPOS = 3, ABE_BOTTOM = 3;
        public const uint CallbackMsg = 0x8000 + 77;

        HwndSource src;
        bool registered;
        RECT last;
        readonly uint edgeCode;
        public event Action PositionChanged;

        /// <param name="edge">0 esquerda, 1 topo (barra superior), 2 direita, 3 embaixo (dock).</param>
        public AppBar(int edge) { edgeCode = (uint)edge; }

        APPBARDATA New()
        {
            var d = new APPBARDATA(); d.cbSize = Marshal.SizeOf(d); d.hWnd = src.Handle; return d;
        }

        /// <summary>Reserva <paramref name="heightPx"/> acima da borda inferior e devolve a faixa final.</summary>
        public RECT Set(RECT mon, int heightPx)
        {
            if (src == null)
            {
                var p = new HwndSourceParameters("Xerife Dock (reserva)");
                p.WindowStyle = unchecked((int)0x80000000); p.ExtendedWindowStyle = 0x80; p.Width = 0; p.Height = 0;
                src = new HwndSource(p);
                src.AddHook(Hook);
            }
            var d = Consultar(mon, heightPx);
            // Depois de reiniciar a placa de vídeo/trocar a resolução, o Windows às vezes guarda a reserva antiga
            // desta mesma barra e empurra a nova para baixo dela (barra "descolada" da borda).
            // Se a faixa não encostou na borda do monitor, refaz o registro uma vez.
            if (!Encostada(d.rc, mon))
            {
                var r = New(); SHAppBarMessage(ABM_REMOVE, ref r); registered = false; last = new RECT();
                d = Consultar(mon, heightPx);
            }
            // só reposiciona se mudou: ABM_SETPOS avisa todas as barras e poderia virar um laço
            if (d.rc.Top != last.Top || d.rc.Bottom != last.Bottom || d.rc.Left != last.Left || d.rc.Right != last.Right)
            {
                SHAppBarMessage(ABM_SETPOS, ref d);
                last = d.rc;
            }
            return d.rc;
        }

        bool Encostada(RECT rc, RECT mon)
        {
            switch (edgeCode)
            {
                case 1: return rc.Top == mon.Top;
                case 0: return rc.Left == mon.Left;
                case 2: return rc.Right == mon.Right;
                default: return rc.Bottom == mon.Bottom;
            }
        }

        APPBARDATA Consultar(RECT mon, int heightPx)
        {
            var d = New();
            if (!registered) { d.uCallbackMessage = CallbackMsg; SHAppBarMessage(ABM_NEW, ref d); registered = true; }
            d.uEdge = edgeCode;
            switch (edgeCode)
            {
                case 1:
                    d.rc = new RECT { Left = mon.Left, Right = mon.Right, Top = mon.Top, Bottom = mon.Top + heightPx };
                    SHAppBarMessage(ABM_QUERYPOS, ref d); d.rc.Bottom = d.rc.Top + heightPx; break;
                case 0:
                    d.rc = new RECT { Left = mon.Left, Right = mon.Left + heightPx, Top = mon.Top, Bottom = mon.Bottom };
                    SHAppBarMessage(ABM_QUERYPOS, ref d); d.rc.Right = d.rc.Left + heightPx; break;
                case 2:
                    d.rc = new RECT { Left = mon.Right - heightPx, Right = mon.Right, Top = mon.Top, Bottom = mon.Bottom };
                    SHAppBarMessage(ABM_QUERYPOS, ref d); d.rc.Left = d.rc.Right - heightPx; break;
                default:
                    d.rc = new RECT { Left = mon.Left, Right = mon.Right, Top = mon.Bottom - heightPx, Bottom = mon.Bottom };
                    SHAppBarMessage(ABM_QUERYPOS, ref d); d.rc.Top = d.rc.Bottom - heightPx; break;
            }
            return d;
        }

        IntPtr Hook(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == (int)CallbackMsg && w.ToInt32() == 1 /*ABN_POSCHANGED*/ && PositionChanged != null) PositionChanged();
            return IntPtr.Zero;
        }

        public void Remove()
        {
            if (!registered || src == null) return;
            var d = New(); SHAppBarMessage(ABM_REMOVE, ref d); registered = false; last = new RECT();
        }
    }

    /// <summary>Esconde/mostra a barra de tarefas (deixa em ocultar automaticamente para liberar o espaço dela).</summary>
    public static class Taskbar
    {
        [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA d);
        public static bool Hidden;
        static int? originalState;

        static void SetAutoHide(bool on)
        {
            var d = new APPBARDATA(); d.cbSize = Marshal.SizeOf(d);
            d.hWnd = Native.FindWindow("Shell_TrayWnd", null);
            int cur = (int)SHAppBarMessage(4 /*ABM_GETSTATE*/, ref d);
            if (on)
            {
                if (!originalState.HasValue) { originalState = cur; SafetyState.Set("barra_estado", cur.ToString()); }
                d.lParam = (IntPtr)(cur | 1);
            }
            else
            {
                if (!originalState.HasValue) return;
                d.lParam = (IntPtr)originalState.Value; originalState = null;
                SafetyState.Remove("barra_estado");
            }
            SHAppBarMessage(10 /*ABM_SETSTATE*/, ref d);
        }

        static List<IntPtr> Trays()
        {
            var l = new List<IntPtr>();
            IntPtr h = Native.FindWindow("Shell_TrayWnd", null);
            if (h != IntPtr.Zero) l.Add(h);
            IntPtr s = IntPtr.Zero;
            while ((s = Native.FindWindowEx(IntPtr.Zero, s, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) l.Add(s);
            return l;
        }

        public static void SetVisible(bool visible)
        {
            if (visible && !Hidden) return;   // não fomos nós que ocultamos: não mexe (outra instância pode estar travando a barra)
            if (!visible && !Hidden) SetAutoHide(true);
            if (visible && Hidden) SetAutoHide(false);
            foreach (var h in Trays())
            {
                bool now = Native.IsWindowVisible(h);
                if (visible && !now) Native.ShowWindow(h, Native.SW_SHOW);
                if (!visible && now) Native.ShowWindow(h, Native.SW_HIDE);
            }
            Hidden = !visible;
        }

        public static void RestoreAll()
        {
            try { if (Hidden) SetVisible(true); } catch { }
        }

        /// <summary>Hide-only re-check (o Explorer às vezes reexibe a barra).</summary>
        public static void KeepHidden()
        {
            foreach (var h in Trays()) if (Native.IsWindowVisible(h)) Native.ShowWindow(h, Native.SW_HIDE);
        }
    }

    public class Settings
    {
        /// <summary>Modo portátil: com "portatil.txt" ao lado do .exe, os dados ficam na pasta "dados" ao lado dele.</summary>
        public static readonly bool Portable = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "portatil.txt"));
        public static readonly string Dir = Portable
            ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dados")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XerifeDock");
        static string FilePath { get { return Path.Combine(Dir, "config.ini"); } }
        static string PinnedPath { get { return Path.Combine(Dir, "fixados.txt"); } }
        public static bool FirstRun;

        // Dock
        public int IconSize = 52;              // tamanho base dos ícones (antes da escala)
        public bool Magnify = true;
        public int MagnifyPct = 165;           // tamanho máximo da ampliação (% do ícone)
        public string Position = "baixo";      // baixo | esquerda | direita
        public bool AutoHide = true;
        public int Monitor = 0;                // 0 = principal
        public int GapPct = 100;               // espaçamento entre ícones
        public int PadPct = 100;               // espessura do fundo em volta dos ícones
        public int EdgeMargin = 6;             // distância da borda da tela (px)
        public int MaxLengthPct = 100;         // comprimento máximo do Dock (% da tela)
        public int CornerPct = 100;            // arredondamento do fundo
        public int BgOpacityPct = 100;         // opacidade do fundo
        public int GlassTint = 35;
        public string AskAi = "chatgpt";       // assistente do "Pesquisar ou Perguntar" no Spotlight             // translucidez do vidro: 0 transparente … 100 tingido
        // Escala
        public bool AutoScale = true;          // ajusta tudo à resolução do monitor (1080p, 1440p, 4K, 8K, ultrawide…)
        public int UiScale = 100;              // escala manual (%)
        // Barra superior
        public bool ShowMenuBar = true;
        public bool ShowSeconds = false;
        public int MenuBarHeight = 30;
        public int MenuBarFont = 13;
        // Launchpad
        public int LaunchIconPct = 100, LaunchWidthPct = 84, LaunchHeightPct = 80;
        // Aparência / animação
        public string Theme = "auto";          // auto | claro | escuro
        public bool DrawnIcons = true;
        public string WindowFx = "genio";      // genio | escala | nenhum
        public bool Lite = false;              // modo leve (PCs fracos): sem vidro e sem animação de janela
        public bool DynamicWallpaper = false;  // (antigo, não usado)
        public int WallpaperIndex = -1;        // papel do pack aplicado (-1 = nenhum)
        public string WallpaperMode = "auto";  // auto (segue o tema) | claro | escuro
        public bool MacCursor = false;         // cursor preto estilo Mac
        // Cantos ativos: nenhum | launchpad | mission | desktop | spotlight | notificacoes | bloquear
        public string HotTL = "nenhum", HotTR = "nenhum", HotBL = "nenhum", HotBR = "nenhum";
        public bool MacShortcuts = false;      // Ctrl+Q encerra o app da frente
        public bool RealMenus = true;
        public string WallpaperShuffle = "nao";  // nao | hora | dia: troca o papel sozinho
        public string WallpaperShuffleKey = "";
        public bool CenterWidgets = true;
        public bool Gestures = false;
        public string UiFontName = "segoe";
        public bool OwnFinder = false;           // o ícone do Explorador no Dock abre o Finder do Xerife Dock     // segoe | inter            // gestos de três dedos no touchpad        // widgets (clima, bateria, lembretes) na Central de Notificações
        public string WallpaperDesks = "";       // papel por Mesa: "guid>indice|guid>indice"
        public string StackView = "auto";      // pilhas: auto | leque | grade | lista
        public string StackSort = "data";      // pilhas: data | nome | tipo
        public bool HighContrast = false;     // contraste aumentado: bordas fortes e vidro mais sólido
        public string AppAccents = "";         // cor de destaque por app: "processo=cor|..."
        public int SidebarIcons = 1;           // tamanho dos ícones da barra lateral do Finder: 0 pequeno, 1 médio, 2 grande
        public bool MacSounds = false;         // sons do sistema no estilo Xerife (esquema de sons)
        public string WallpaperVideo = "";       // papel em movimento: caminho do MP4 (vazio = desligado)
        public bool WallpaperAccent = false;    // cor de destaque acompanha o papel
        public string WallpaperPhotos = "";      // pasta de fotos da pessoa (vazio = não usa)
        public string WallpaperScreens = "";     // papel por tela: "caminho do monitor>indice|..."
        public bool AltCmd = false;            // Alt da esquerda funciona como ⌘ Command
        public bool MacSwitcher = false;       // Alt+Tab vira o seletor de apps estilo ⌘Tab
        public bool MacShots = true;           // Alt+Shift+3/4/5 = capturas estilo macOS
        public string ShotsDir = "mesa";       // mesa | documentos | imagens | copiar
        public bool ShotThumb = true;          // miniatura flutuante depois da captura          // barra superior com os menus de verdade do app (quando ele tem menu clássico)
        public bool QuickLook = true;          // Espaço no Explorador mostra a visualização rápida
        // Sistema
        public bool HideTaskbar = false;
        public bool ChannelOpened = false;
        public string UpdateUrl = "";
        public string WallpaperOriginal = "";
        // Novidades 1.1
        public string MenuBarStyle = "reativa";   // reativa (transparente, vira vidro com janela maximizada) | vidro | solida
        public bool AllMonitors = true;           // barra superior em todos os monitores
        public bool DockFollowsMouse = true;      // o Dock muda para o monitor em que o mouse encosta na borda
        public string GlassStyle = "liquido";     // liquido | classico
        public string Accent = "azul";            // cor de destaque
        public bool Sounds = true;
        public bool MediaControl = true;          // "Tocando agora" na barra superior
        public string Widgets = "";               // relogio,calendario,sistema,clima
        public string WeatherCity = "";
        public bool StageManager = false;
        public bool RecentApps = true;
        public bool ClipboardHistory = true;
        // Novidades 1.2
        public bool Banners = true, AppNotifications = true, AppBanners = false;
        public int BannerSeconds = 5;
        public string Focus = "";
        public bool FocusMutesWindows = false, FocusProfiles = true;
        public string CCItems = "wifi,bluetooth,foco,modo_escuro,captura,gravar,espelhar,luz_noturna,celular,temporizador";
        public string MenuBarItems = "atividades,bandeja,busca,midia,foco,wifi,bateria,som,controle";
        public string IconLook = "padrao";        // padrao | escuro | transparente | tingido
        public bool SnapDrag = true, SnapMargins = false, SnapKeys = true;
        public string LaunchView = "todos";       // todos | categorias
        public int ScreenSaverMin = 0;            // 0 = desligado
        public bool DesktopMenu = true;
        public bool MacFolderIcons = false;
        public string HkSpotlight = "Alt+Espaço", HkLaunchpad = "Alt+F1", HkMission = "Alt+F3", HkClipboard = "Alt+V";

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                Directory.CreateDirectory(Dir);
                if (!File.Exists(FilePath)) { FirstRun = true; return s; }
                var d = new Dictionary<string, string>();
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int i = line.IndexOf('='); if (i < 0) continue;
                    d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
                Func<string, int, int, int, int> I = (k, def, min, max) => { string v; int n; return d.TryGetValue(k, out v) && int.TryParse(v, out n) ? Math.Max(min, Math.Min(max, n)) : def; };
                Func<string, bool, bool> B = (k, def) => { string v; return d.TryGetValue(k, out v) ? v == "1" : def; };
                Func<string, string, string[], string> S = (k, def, ok) => { string v; return d.TryGetValue(k, out v) && (ok == null || Array.IndexOf(ok, v) >= 0) ? v : def; };
                string[] corners = { "nenhum", "launchpad", "mission", "desktop", "spotlight", "notificacoes", "bloquear", "protetor" };

                s.IconSize = I("tamanho", 52, 24, 128); s.Magnify = B("ampliacao", true); s.MagnifyPct = I("ampliacao_pct", 165, 100, 240);
                s.Position = S("posicao", "baixo", new[] { "baixo", "esquerda", "direita" }); s.AutoHide = B("auto_ocultar", true);
                s.Monitor = I("monitor", 0, 0, 16); s.GapPct = I("espacamento", 100, 0, 300); s.PadPct = I("espessura", 100, 40, 220);
                s.EdgeMargin = I("margem_borda", 6, 0, 60); s.MaxLengthPct = I("comprimento_max", 100, 30, 100);
                s.CornerPct = I("arredondamento", 100, 0, 150); s.BgOpacityPct = I("opacidade_fundo", 100, 0, 200);
                s.AutoScale = B("escala_auto", true); s.UiScale = I("escala", 100, 50, 250);
                s.ShowMenuBar = B("barra_superior", true); s.ShowSeconds = B("segundos", false);
                s.MenuBarHeight = I("barra_altura", 30, 20, 60); s.MenuBarFont = I("barra_fonte", 13, 9, 22);
                s.LaunchIconPct = I("launchpad_icones", 100, 50, 200); s.LaunchWidthPct = I("launchpad_largura", 84, 40, 100); s.LaunchHeightPct = I("launchpad_altura", 80, 40, 100);
                s.Theme = S("tema", "auto", new[] { "auto", "claro", "escuro" }); s.DrawnIcons = B("icones_desenhados", true);
                s.WindowFx = S("animacao_janelas", "genio", new[] { "genio", "sugar", "escala", "nenhum" }); s.Lite = B("modo_leve", false);
                s.WallpaperIndex = I("papel_pack", -1, -1, 400); s.WallpaperMode = S("papel_modo", "auto", new[] { "auto", "claro", "escuro", "horario" });
                s.MacCursor = B("cursor_mac", false);
                s.HotTL = S("canto_sup_esq", "nenhum", corners); s.HotTR = S("canto_sup_dir", "nenhum", corners);
                s.HotBL = S("canto_inf_esq", "nenhum", corners); s.HotBR = S("canto_inf_dir", "nenhum", corners);
                s.MacShortcuts = B("atalhos_mac", false); s.RealMenus = B("menus_reais", true); s.WallpaperShuffle = S("papel_embaralhar", "nao", new[] { "nao", "hora", "dia" }); s.WallpaperShuffleKey = S("papel_embaralhar_chave", "", null); s.WallpaperDesks = S("papel_mesas", "", null); s.CenterWidgets = B("central_widgets", true); s.Gestures = B("gestos_touchpad", false); s.UiFontName = S("fonte", "segoe", new[] { "segoe", "inter" }); s.OwnFinder = B("finder_proprio", false); s.WallpaperScreens = S("papel_telas", "", null); s.WallpaperVideo = S("papel_video", "", null); s.HighContrast = B("contraste", false); s.StackView = S("pilha_ver", "auto", new[] { "auto", "leque", "grade", "lista" }); s.StackSort = S("pilha_ordem", "data", new[] { "data", "nome", "tipo" }); s.AppAccents = S("cor_por_app", "", null); s.SidebarIcons = I("icones_lateral", 1, 0, 2); s.MacSounds = B("sons_sistema", false); s.WallpaperAccent = B("papel_cor_destaque", false); s.WallpaperPhotos = S("papel_fotos", "", null); s.AltCmd = B("alt_comando", false); s.MacSwitcher = B("seletor_apps", false); s.MacShots = B("capturas_mac", true); s.ShotsDir = S("capturas_pasta", "mesa", new[] { "mesa", "documentos", "imagens", "copiar" }); s.ShotThumb = B("capturas_miniatura", true); s.QuickLook = B("visualizacao_rapida", true);
                s.HideTaskbar = B("ocultar_barra", false); s.ChannelOpened = B("canal_aberto", false);
                s.UpdateUrl = S("url_atualizacao", "", null); s.WallpaperOriginal = S("papel_original", "", null);
                s.MenuBarStyle = S("barra_estilo", "reativa", new[] { "reativa", "vidro", "solida" });
                s.AllMonitors = B("barra_todos_monitores", true); s.DockFollowsMouse = B("dock_segue_mouse", true);
                s.GlassStyle = S("vidro", "liquido", new[] { "liquido", "classico" }); s.GlassTint = I("vidro_tinta", 35, 0, 100); s.AskAi = S("ia_perguntar", "chatgpt", AskAI.Ids);
                s.Accent = S("cor_destaque", "azul", XerifeDock.Theme.AccentNames);
                s.Sounds = B("sons", true); s.MediaControl = B("midia", true);
                s.Widgets = S("widgets", "", null); s.WeatherCity = S("clima_cidade", "", null);
                s.StageManager = B("stage_manager", false); s.RecentApps = B("apps_recentes", true); s.ClipboardHistory = B("historico_clip", true);
                s.HkSpotlight = S("atalho_spotlight", "Alt+Espaço", null); s.HkLaunchpad = S("atalho_launchpad", "Alt+F1", null);
                s.HkMission = S("atalho_mission", "Alt+F3", null); s.HkClipboard = S("atalho_clip", "Alt+V", null);
                s.Banners = B("banners", true); s.AppNotifications = B("avisos_apps", true); s.AppBanners = B("banners_apps", false);
                s.BannerSeconds = I("banner_segundos", 5, 2, 30); s.Focus = S("foco", "", null);
                s.FocusMutesWindows = B("foco_silencia_windows", false); s.FocusProfiles = B("foco_perfis", true);
                s.CCItems = S("central_itens", s.CCItems, null); s.MenuBarItems = S("barra_itens", s.MenuBarItems, null);
                s.IconLook = S("icones_estilo", "padrao", new[] { "padrao", "escuro", "transparente", "tingido" });
                s.SnapDrag = B("encaixe_arrastar", true); s.SnapMargins = B("encaixe_margens", false); s.SnapKeys = B("encaixe_teclas", true);
                s.LaunchView = S("launchpad_vista", "todos", new[] { "todos", "categorias" });
                s.ScreenSaverMin = I("protetor_min", 0, 0, 120); s.DesktopMenu = B("menu_mesa", true); s.MacFolderIcons = B("icones_pastas", false);
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                Func<bool, string> b = x => x ? "1" : "0";
                var sb = new StringBuilder();
                Action<string, object> w = (k, v) => sb.Append(k).Append('=').Append(v).Append("\r\n");
                w("tamanho", IconSize); w("ampliacao", b(Magnify)); w("ampliacao_pct", MagnifyPct); w("posicao", Position); w("auto_ocultar", b(AutoHide));
                w("monitor", Monitor); w("espacamento", GapPct); w("espessura", PadPct); w("margem_borda", EdgeMargin); w("comprimento_max", MaxLengthPct);
                w("arredondamento", CornerPct); w("opacidade_fundo", BgOpacityPct); w("escala_auto", b(AutoScale)); w("escala", UiScale);
                w("barra_superior", b(ShowMenuBar)); w("segundos", b(ShowSeconds)); w("barra_altura", MenuBarHeight); w("barra_fonte", MenuBarFont);
                w("launchpad_icones", LaunchIconPct); w("launchpad_largura", LaunchWidthPct); w("launchpad_altura", LaunchHeightPct);
                w("tema", Theme); w("icones_desenhados", b(DrawnIcons)); w("animacao_janelas", WindowFx); w("modo_leve", b(Lite)); w("papel_pack", WallpaperIndex); w("papel_modo", WallpaperMode); w("cursor_mac", b(MacCursor));
                w("canto_sup_esq", HotTL); w("canto_sup_dir", HotTR); w("canto_inf_esq", HotBL); w("canto_inf_dir", HotBR);
                w("atalhos_mac", b(MacShortcuts)); w("menus_reais", b(RealMenus)); w("papel_embaralhar", WallpaperShuffle); w("papel_embaralhar_chave", WallpaperShuffleKey); w("papel_mesas", WallpaperDesks); w("central_widgets", b(CenterWidgets)); w("gestos_touchpad", b(Gestures)); w("fonte", UiFontName); w("finder_proprio", b(OwnFinder)); w("papel_telas", WallpaperScreens); w("papel_video", WallpaperVideo); w("contraste", b(HighContrast)); w("pilha_ver", StackView); w("pilha_ordem", StackSort); w("cor_por_app", AppAccents); w("icones_lateral", SidebarIcons.ToString()); w("sons_sistema", b(MacSounds)); w("papel_cor_destaque", b(WallpaperAccent)); w("papel_fotos", WallpaperPhotos); w("alt_comando", b(AltCmd)); w("seletor_apps", b(MacSwitcher)); w("capturas_mac", b(MacShots)); w("capturas_pasta", ShotsDir); w("capturas_miniatura", b(ShotThumb)); w("visualizacao_rapida", b(QuickLook));
                w("ocultar_barra", b(HideTaskbar)); w("canal_aberto", b(ChannelOpened)); w("url_atualizacao", UpdateUrl); w("papel_original", WallpaperOriginal);
                w("barra_estilo", MenuBarStyle); w("barra_todos_monitores", b(AllMonitors)); w("dock_segue_mouse", b(DockFollowsMouse));
                w("vidro", GlassStyle); w("vidro_tinta", GlassTint); w("ia_perguntar", AskAi); w("cor_destaque", Accent); w("sons", b(Sounds)); w("midia", b(MediaControl));
                w("widgets", Widgets); w("clima_cidade", WeatherCity); w("stage_manager", b(StageManager)); w("apps_recentes", b(RecentApps)); w("historico_clip", b(ClipboardHistory));
                w("atalho_spotlight", HkSpotlight); w("atalho_launchpad", HkLaunchpad); w("atalho_mission", HkMission); w("atalho_clip", HkClipboard);
                w("banners", b(Banners)); w("avisos_apps", b(AppNotifications)); w("banners_apps", b(AppBanners)); w("banner_segundos", BannerSeconds);
                w("foco", Focus); w("foco_silencia_windows", b(FocusMutesWindows)); w("foco_perfis", b(FocusProfiles));
                w("central_itens", CCItems); w("barra_itens", MenuBarItems); w("icones_estilo", IconLook);
                w("encaixe_arrastar", b(SnapDrag)); w("encaixe_margens", b(SnapMargins)); w("encaixe_teclas", b(SnapKeys));
                w("launchpad_vista", LaunchView); w("protetor_min", ScreenSaverMin); w("menu_mesa", b(DesktopMenu)); w("icones_pastas", b(MacFolderIcons));
                File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        // ── escala automática por monitor ──
        /// <summary>
        /// Fator para que tudo tenha o mesmo tamanho "visual" em qualquer monitor:
        /// baseado na altura útil em DIPs (1080p≈1,08 · 1440p≈1,44 · 4K a 100%≈2,16 · 8K≈4,3; telas até ~1000 px de altura = 1).
        /// A largura (16:9, 21:9, 32:9) não muda o tamanho dos ícones: só o espaço disponível para o Dock e os painéis.
        /// </summary>
        public static double AutoFactor(double monitorHeightDip)
        {
            return Math.Max(1.0, Math.Min(4.5, monitorHeightDip / 1000.0));
        }

        public double Scale(double monitorHeightDip)
        {
            return (AutoScale ? AutoFactor(monitorHeightDip) : 1.0) * UiScale / 100.0;
        }

        /// <summary>Cada linha: Nome|Destino. Null se o arquivo ainda não existe.</summary>
        public static List<string[]> LoadPinned()
        {
            try
            {
                if (!File.Exists(PinnedPath)) return null;
                var l = new List<string[]>();
                foreach (var line in File.ReadAllLines(PinnedPath, Encoding.UTF8))
                {
                    int i = line.IndexOf('|'); if (i <= 0) continue;
                    l.Add(new[] { line.Substring(0, i), line.Substring(i + 1) });
                }
                return l;
            }
            catch { return null; }
        }

        public static void SavePinned(IEnumerable<DockItem> items)
        {
            try
            {
                var sb = new StringBuilder();
                foreach (var it in items) sb.Append(it.Name).Append('|').Append(it.Target).Append("\r\n");
                Directory.CreateDirectory(Dir);
                File.WriteAllText(PinnedPath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        static string StacksPath { get { return Path.Combine(Dir, "pilhas.txt"); } }

        /// <summary>Pastas mostradas como "pilha" ao lado da Lixeira (padrão: Downloads).</summary>
        public static List<string[]> LoadStacks()
        {
            try
            {
                if (File.Exists(StacksPath))
                    return File.ReadAllLines(StacksPath, Encoding.UTF8).Where(l => l.Contains("|"))
                        .Select(l => l.Split('|')).Select(p => new[] { p[0], p[1], p.Length > 2 && p[2].Length > 0 ? p[2] : null, p.Length > 3 && p[3].Length > 0 ? p[3] : null }).ToList();
            }
            catch { }
            var d = new List<string[]>();
            string dl = Native.KnownFolder(Native.FolderDownloads);
            if (dl != null && Directory.Exists(dl)) d.Add(new[] { "Downloads", dl });
            return d;
        }

        public static void SaveStacks(IEnumerable<DockItem> items)
        {
            try { Directory.CreateDirectory(Dir); File.WriteAllLines(StacksPath, items.Select(i => i.Name + "|" + i.Target + "|" + (i.FolderColor ?? "") + "|" + (i.Symbol ?? "").Replace("|", "")).ToArray(), Encoding.UTF8); } catch { }
        }

        public static List<string[]> DefaultPinned()
        {
            var l = new List<string[]>();
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

            l.Add(new[] { "Explorador de Arquivos", Path.Combine(win, "explorer.exe") });
            AddFirst(l, "Google Chrome", Path.Combine(pf, @"Google\Chrome\Application\chrome.exe"), Path.Combine(pf86, @"Google\Chrome\Application\chrome.exe"), Path.Combine(local, @"Google\Chrome\Application\chrome.exe"));
            AddFirst(l, "Microsoft Edge", Path.Combine(pf86, @"Microsoft\Edge\Application\msedge.exe"), Path.Combine(pf, @"Microsoft\Edge\Application\msedge.exe"));
            AddApp(l, "WhatsApp", "5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App");
            AddFirst(l, "Spotify", Path.Combine(roaming, @"Spotify\Spotify.exe"));
            AddApp(l, "Spotify", "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify");
            AddFirst(l, "Visual Studio Code", Path.Combine(local, @"Programs\Microsoft VS Code\Code.exe"));
            AddApp(l, "Fotos", "Microsoft.Windows.Photos_8wekyb3d8bbwe!App");
            AddApp(l, "Microsoft Store", "Microsoft.WindowsStore_8wekyb3d8bbwe!App");
            if (!AddApp(l, "Bloco de Notas", "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App"))
                AddFirst(l, "Bloco de Notas", Path.Combine(win, "notepad.exe"));
            AddApp(l, "Calculadora", "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App");
            AddApp(l, "Configurações", "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel");
            return l;
        }

        static void AddFirst(List<string[]> l, string name, params string[] paths)
        {
            foreach (var p in paths)
                if (File.Exists(p)) { if (!l.Exists(x => x[0] == name)) l.Add(new[] { name, p }); return; }
        }

        static bool AddApp(List<string[]> l, string name, string aumid)
        {
            if (l.Exists(x => x[0] == name)) return true;
            string t = @"shell:AppsFolder\" + aumid;
            if (!IconLoader.Exists(t)) return false;
            l.Add(new[] { name, t });
            return true;
        }
    }
}
