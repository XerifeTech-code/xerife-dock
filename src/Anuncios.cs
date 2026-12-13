using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>
    /// Biblioteca do WebView2 (Edge) que vai dentro do .exe: na primeira vez é extraída para a pasta de dados.
    /// Precisa ser ligada no começo do Main, antes de qualquer tela que mostre anúncio.
    /// </summary>
    public static class WebViewLib
    {
        static string dir;
        static bool hooked;

        public static void Hook()
        {
            if (hooked) return;
            hooked = true;
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string name = new AssemblyName(e.Name).Name;
                if (!name.StartsWith("Microsoft.Web.WebView2.")) return null;
                string d = Dir();
                if (d == null) return null;
                string f = Path.Combine(d, name + ".dll");
                return File.Exists(f) ? Assembly.LoadFrom(f) : null;
            };
        }

        /// <summary>Pasta com as DLLs do WebView2 (extraídas de dentro do .exe). null se não tiver.</summary>
        public static string Dir()
        {
            if (dir != null) return dir;
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                string arch = !Environment.Is64BitProcess ? "x86" : (string.Equals(Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE"), "ARM64", StringComparison.OrdinalIgnoreCase) ? "arm64" : "x64");
                string d = Path.Combine(Settings.Dir, "webview2");
                Directory.CreateDirectory(d);
                var files = new Dictionary<string, string>
                {
                    { "wv2.Core.dll", "Microsoft.Web.WebView2.Core.dll" },
                    { "wv2.Wpf.dll", "Microsoft.Web.WebView2.Wpf.dll" },
                    { "wv2.Loader-" + arch + ".dll", "WebView2Loader.dll" },
                };
                foreach (var kv in files)
                {
                    using (var s = asm.GetManifestResourceStream(kv.Key))
                    {
                        if (s == null) return null;
                        string f = Path.Combine(d, kv.Value);
                        if (!File.Exists(f) || new FileInfo(f).Length != s.Length)
                            using (var o = File.Create(f)) s.CopyTo(o);
                    }
                }
                dir = d;
                return dir;
            }
            catch (Exception ex) { Program.Log("WebView2: " + ex.Message); return null; }
        }
    }

    /// <summary>JSON mínimo (objeto/lista/texto/número/booleano/null) para falar com o site.</summary>
    public static class JsonMini
    {
        public static string Serializar(Dictionary<string, object> d)
        {
            var sb = new StringBuilder("{");
            bool p = true;
            foreach (var kv in d)
            {
                if (!p) sb.Append(',');
                p = false;
                sb.Append(Txt(kv.Key)).Append(':');
                var v = kv.Value;
                if (v == null) sb.Append("null");
                else if (v is bool) sb.Append((bool)v ? "true" : "false");
                else if (v is int || v is long || v is double) sb.Append(Convert.ToString(v, CultureInfo.InvariantCulture));
                else sb.Append(Txt(v.ToString()));
            }
            return sb.Append('}').ToString();
        }

        static string Txt(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }

        public static object Ler(string s) { int i = 0; return Valor(s, ref i); }
        static void Pula(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static object Valor(string s, ref int i)
        {
            Pula(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON vazio");
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++; Pula(s, ref i);
                if (s[i] == '}') { i++; return d; }
                while (true)
                {
                    Pula(s, ref i);
                    string k = (string)Valor(s, ref i);
                    Pula(s, ref i); if (s[i] != ':') throw new FormatException(":"); i++;
                    d[k] = Valor(s, ref i);
                    Pula(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return d; }
                    throw new FormatException("objeto");
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++; Pula(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Valor(s, ref i));
                    Pula(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return l; }
                    throw new FormatException("lista");
                }
            }
            if (c == '"')
            {
                var sb = new StringBuilder();
                i++;
                while (s[i] != '"')
                {
                    if (s[i] == '\\')
                    {
                        i++;
                        char e = s[i];
                        if (e == 'u') { sb.Append((char)int.Parse(s.Substring(i + 1, 4), NumberStyles.HexNumber)); i += 4; }
                        else sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == 'r' ? '\r' : e == 'b' ? '\b' : e == 'f' ? '\f' : e);
                    }
                    else sb.Append(s[i]);
                    i++;
                }
                i++;
                return sb.ToString();
            }
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int ini = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (i == ini) throw new FormatException("valor");
            return double.Parse(s.Substring(ini, i - ini), CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// "Xerife Dock sem anúncios": Pix único de R$ 5 pelo Xerife Vendas (programa "Xerife Dock").
    /// O pagamento gera uma chave XRF-XXXX-XXXX-XXXX-XXXX (vale em até 10 computadores) e a venda aparece
    /// identificada na aba Vendas e no /painel do Xerife Vendas. Uma chave de outro programa da Xerife Tech
    /// já ativada neste PC (C:\ProgramData\XerifeTech\apoio-chave.ini) também tira os anúncios.
    /// Teste sem Pix real: XERIFE_APOIO_SIMULAR=1 (aprova sozinho em 8 s; chave de teste começa com XRF-TEST).
    /// </summary>
    public static class Apoio
    {
        public static string Site = (Environment.GetEnvironmentVariable("XERIFE_APOIO_SITE") ?? "https://xerifetech.com").TrimEnd('/');
        public static bool Simular = Environment.GetEnvironmentVariable("XERIFE_APOIO_SIMULAR") == "1";
        public const string Programa = "Xerife Dock";
        public const double Valor = 5.00;
        static readonly TimeSpan Rever = TimeSpan.FromDays(7);

        /// <summary>Avisa quando os anúncios somem ou voltam.</summary>
        public static event Action Changed;
        public static bool SemAnunciosAgora;

        static string Compartilhado { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "XerifeTech", "apoio-chave.ini"); } }
        static string Proprio { get { return Path.Combine(Settings.Dir, "sem-anuncios.ini"); } }

        static string idCache;
        public static string IdAparelho()
        {
            if (idCache != null) return idCache;
            string b = "";
            try
            {
                using (var k = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64).OpenSubKey(@"SOFTWARE\Microsoft\Cryptography"))
                    b = (k == null ? "" : (k.GetValue("MachineGuid") as string ?? "")).ToLowerInvariant();
            }
            catch { }
            if (b == "") b = Environment.MachineName;
            using (var s = SHA256.Create())
            {
                var h = s.ComputeHash(Encoding.UTF8.GetBytes("xerife-apoio|" + b));
                idCache = BitConverter.ToString(h).Replace("-", "").ToLowerInvariant().Substring(0, 48);
            }
            return idCache;
        }

        public static string Normalizar(string chave)
        {
            var c = Regex.Replace((chave ?? "").ToUpperInvariant(), "[^A-Z0-9]", "");
            if (c.StartsWith("XRF")) c = c.Substring(3);
            if (c.Length != 16) return null;
            return "XRF-" + c.Substring(0, 4) + "-" + c.Substring(4, 4) + "-" + c.Substring(8, 4) + "-" + c.Substring(12, 4);
        }

        static Dictionary<string, string> LerIni(string f)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(f))
                    foreach (var l in File.ReadAllLines(f, Encoding.UTF8))
                    {
                        int i = l.IndexOf('=');
                        if (i > 0) d[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim();
                    }
            }
            catch { }
            return d;
        }

        static void GravarIni(string f, Dictionary<string, string> d)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            var sb = new StringBuilder();
            foreach (var kv in d) sb.Append(kv.Key).Append('=').Append(kv.Value).Append("\r\n");
            File.WriteAllText(f, sb.ToString(), new UTF8Encoding(false));
        }

        /// <summary>Chave ativa neste PC (a do Dock ou a de outro programa da Xerife Tech). null se não tiver.</summary>
        public static Dictionary<string, string> Ler()
        {
            var d = LerIni(Proprio);
            string c;
            if (d.TryGetValue("chave", out c) && Normalizar(c) != null) return d;
            return null;
        }

        public static string ChaveAtiva()
        {
            var d = Ler();
            return d == null ? null : d["chave"];
        }

        static void Gravar(string chave, string token, bool teste)
        {
            var d = new Dictionary<string, string>
            {
                { "chave", chave }, { "token", token ?? "" }, { "conferido", DateTime.UtcNow.ToString("o") },
                { "teste", teste ? "1" : "0" }, { "programa", Programa },
            };
            try { GravarIni(Proprio, d); } catch { }
            if (!teste) try { GravarIni(Compartilhado, d); } catch { }   // vale também nos outros programas da Xerife Tech deste PC
            Mudou(true);
        }

        public static void Apagar()
        {
            try { File.Delete(Proprio); } catch { }
            Mudou(false);
        }

        static void Mudou(bool sem)
        {
            SemAnunciosAgora = sem;
            var app = Application.Current;
            if (app == null) return;
            app.Dispatcher.BeginInvoke(new Action(() => { var c = Changed; if (c != null) c(); }));
        }

        static async Task<Dictionary<string, object>> Post(string rota, Dictionary<string, object> corpo)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (var h = new HttpClient { Timeout = TimeSpan.FromSeconds(25) })
            {
                h.DefaultRequestHeaders.UserAgent.ParseAdd("XerifeDock/" + SettingsWindow.Version);
                var conteudo = new StringContent(JsonMini.Serializar(corpo), Encoding.UTF8, "application/json");
                var r = await h.PostAsync(Site + "/?rest_route=/xerife-vendas/v1/apoio/" + rota, conteudo).ConfigureAwait(false);
                string t = await r.Content.ReadAsStringAsync().ConfigureAwait(false);
                Dictionary<string, object> j = null;
                try { j = JsonMini.Ler(t) as Dictionary<string, object>; } catch { }
                if (j == null) throw new Exception("O site respondeu " + (int)r.StatusCode + ".");
                j["http"] = (int)r.StatusCode;
                return j;
            }
        }

        public static string S(Dictionary<string, object> j, string k) { object v; return j != null && j.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : ""; }
        public static bool B(Dictionary<string, object> j, string k) { object v; return j != null && j.TryGetValue(k, out v) && v is bool && (bool)v; }
        public static string Msg(Dictionary<string, object> j, string padrao) { string m = S(j, "mensagem"); if (m == "") m = S(j, "message"); return m == "" ? padrao : m; }

        /// <summary>Confere ao abrir o Dock. Sem internet, a chave continua valendo; só some se o painel desativou (403).</summary>
        public static async Task Conferir()
        {
            var d = Ler();
            if (d == null)
            {
                // chave que outro programa da Xerife Tech já ativou neste PC
                var ini = LerIni(Compartilhado);
                string c;
                if (!Simular && ini.TryGetValue("chave", out c) && Normalizar(c) != null)
                    try { var r = await Ativar(c).ConfigureAwait(false); if (B(r, "ok")) d = Ler(); } catch { }
            }
            if (d == null) { Mudou(false); return; }
            Mudou(true);
            string t, conf;
            if (Simular || (d.TryGetValue("teste", out t) && t == "1")) return;
            DateTime ult;
            if (d.TryGetValue("conferido", out conf) && DateTime.TryParse(conf, null, DateTimeStyles.RoundtripKind, out ult) && DateTime.UtcNow - ult < Rever) return;
            try
            {
                var j = await Ativar(d["chave"]).ConfigureAwait(false);
                object http;
                if (!B(j, "ok") && j.TryGetValue("http", out http) && Convert.ToInt32(http) == 403) Apagar();   // chave desativada no painel
            }
            catch { }
        }

        public static async Task<Dictionary<string, object>> Ativar(string chave)
        {
            string c = Normalizar(chave);
            if (c == null) return new Dictionary<string, object> { { "ok", false }, { "mensagem", "A chave tem o formato XRF-XXXX-XXXX-XXXX-XXXX." }, { "http", 400 } };
            if (Simular)
            {
                bool ok = c.StartsWith("XRF-TEST");
                if (ok) Gravar(c, "simulado", true);
                return new Dictionary<string, object> { { "ok", ok }, { "mensagem", ok ? "" : "Chave não encontrada ou desativada." }, { "http", ok ? 200 : 403 } };
            }
            var j = await Post("chave", new Dictionary<string, object> { { "chave", c }, { "aparelho", IdAparelho() }, { "nome", Environment.MachineName }, { "programa", Programa } }).ConfigureAwait(false);
            if (B(j, "ok")) Gravar(c, S(j, "token"), false);
            return j;
        }

        static DateTime simuladoDesde;
        public static async Task<Dictionary<string, object>> CriarPix()
        {
            if (Simular)
            {
                simuladoDesde = DateTime.UtcNow;
                await Task.Delay(600);
                return new Dictionary<string, object> { { "ok", true }, { "id", "SIMULADO" }, { "valor", Valor }, { "teste", true }, { "copia_cola", "00020126PIX-DE-TESTE-XERIFE-DOCK" }, { "qr", "" } };
            }
            return await Post("pix", new Dictionary<string, object> { { "aparelho", IdAparelho() }, { "nome", Environment.MachineName }, { "tipo", "chave" }, { "programa", Programa } }).ConfigureAwait(false);
        }

        public static async Task<Dictionary<string, object>> Status(string id)
        {
            if (Simular)
            {
                bool pago = id == "SIMULADO" && DateTime.UtcNow - simuladoDesde > TimeSpan.FromSeconds(8);
                var r = new Dictionary<string, object> { { "ok", true }, { "pago", pago } };
                if (pago) { r["chave"] = "XRF-TEST-7K4P-9QWE-2MZD"; Gravar("XRF-TEST-7K4P-9QWE-2MZD", "simulado", true); }
                return r;
            }
            var j = await Post("status", new Dictionary<string, object> { { "aparelho", IdAparelho() }, { "id", id } }).ConfigureAwait(false);
            if (B(j, "pago") && Normalizar(S(j, "chave")) != null) Gravar(Normalizar(S(j, "chave")), S(j, "token"), B(j, "teste"));
            return j;
        }
    }

    /// <summary>
    /// Anúncios dos patrocinadores (Adsterra), sempre discretos:
    ///  • um quadro que sobe perto da bandeja (relógio) depois de 5 horas de uso; fica até a pessoa fechar e volta 5 horas de uso depois;
    ///  • uma faixa no rodapé dos Ajustes do Sistema.
    /// O "✕" abre a oferta "Xerife Dock sem anúncios" (Pix R$ 5). Nunca em tela cheia (jogo/vídeo).
    /// Página nova do anunciante só abre no navegador se a pessoa clicou no anúncio (nada de popunder).
    /// Teste: XDOCK_ANUNCIO_JA=1 mostra o quadro 6 s depois de abrir.
    /// </summary>
    public static class Anuncios
    {
        public static readonly Dictionary<string, string> Chaves = new Dictionary<string, string>
        {
            { "728x90",  "b49762c04222fa5109e9c277a0524468" },
            { "468x60",  "f6338a90219643b710d72a2b7379518e" },
            { "320x50",  "34d238f25ea548637d6def7ba220d86d" },
            { "300x250", "243d8f21f0172bc4a01a154405f8991d" },
            { "160x600", "b2e893a6037b308bad217455bd8ca127" },
            { "160x300", "b94412343b4c3db6392592e3958c65cd" },
        };

        public const int PrimeiroDepoisMin = 300, IntervaloMin = 120;   // 5 h de uso para o 1º; depois de fechado, só volta após mais 2 h de uso
        static DispatcherTimer relogio;
        static DockController dock;
        static AdToast aberto;
        public static bool Disponivel = true;
        public static bool Ativos { get { return !Apoio.SemAnunciosAgora; } }

        static string Arquivo { get { return Path.Combine(Settings.Dir, "anuncios.ini"); } }

        public static void Start(DockController d)
        {
            dock = d;
            Apoio.Changed += delegate
            {
                if (Apoio.SemAnunciosAgora && aberto != null) aberto.Sair();
            };
            Task.Run(async () => { try { await Apoio.Conferir(); } catch { } });

            int uso, prox;
            Ler(out uso, out prox);
            relogio = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            relogio.Tick += delegate
            {
                Ler(out uso, out prox);
                uso++;
                // aberto: some em jogo/vídeo de tela cheia; e o relógio do próximo só começa a contar depois que fechar
                if (aberto != null) { bool cheia = TelaCheia(); aberto.Visibility = cheia ? Visibility.Hidden : Visibility.Visible; prox = uso + IntervaloMin; }
                else if (Ativos && uso >= prox && !TelaCheia())
                {
                    prox = uso + IntervaloMin;
                    Mostrar();
                }
                Gravar(uso, prox);
            };
            relogio.Start();
            if (Environment.GetEnvironmentVariable("XDOCK_ANUNCIO_JA") == "1")
            {
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
                t.Tick += delegate { t.Stop(); if (Ativos) Mostrar(); };
                t.Start();
            }
        }

        static void Ler(out int uso, out int prox)
        {
            uso = 0; prox = PrimeiroDepoisMin;
            try
            {
                if (!File.Exists(Arquivo)) return;
                foreach (var l in File.ReadAllLines(Arquivo))
                {
                    int i = l.IndexOf('='); if (i <= 0) continue;
                    int v; if (!int.TryParse(l.Substring(i + 1).Trim(), out v)) continue;
                    string k = l.Substring(0, i).Trim();
                    if (k == "uso_minutos") uso = v; else if (k == "proximo_aos") prox = v;
                }
            }
            catch { }
        }

        static void Gravar(int uso, int prox)
        {
            try { Directory.CreateDirectory(Settings.Dir); File.WriteAllText(Arquivo, "uso_minutos=" + uso + "\r\nproximo_aos=" + prox + "\r\n"); } catch { }
        }

        /// <summary>Jogo ou vídeo em tela cheia na janela da frente: não incomoda.</summary>
        static bool TelaCheia()
        {
            try
            {
                IntPtr fg = Native.GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                RECT r;
                if (!Native.GetWindowRect(fg, out r)) return false;
                RECT work; RECT mon = Native.PrimaryMonitor(out work);
                return r.Left <= mon.Left && r.Top <= mon.Top && r.Right >= mon.Right && r.Bottom >= mon.Bottom && Native.ClassOf(fg) != "Progman" && Native.ClassOf(fg) != "WorkerW";
            }
            catch { return false; }
        }

        public static void Mostrar()
        {
            if (aberto != null || !Ativos) return;
            bool topo = dock != null && dock.St.HideTaskbar && dock.St.ShowMenuBar;
            aberto = new AdToast(topo);
            aberto.Closed += delegate { aberto = null; };
            aberto.Entrar();
        }

        /// <summary>Abre a oferta "sem anúncios" (o ✕ dos anúncios leva para cá).</summary>
        public static void OfertaSemAnuncios()
        {
            foreach (Window w in Application.Current.Windows)
                if (w is ApoioWindow) { w.Activate(); return; }
            new ApoioWindow().Show();
        }

        // ── quadro do anúncio (WebView2 isolado) ──

        static object env;   // CoreWebView2Environment (guardado como object para o Dock abrir mesmo sem o WebView2)
        static DateTime ultimoClique = DateTime.MinValue;

        static string Html(int w, int h, string chave)
        {
            return "<!DOCTYPE html><html><head><meta charset='utf-8'><style>html,body{margin:0;padding:0;background:transparent;overflow:hidden}body{width:" + w + "px;height:" + h + "px}</style></head><body>" +
                   "<script>atOptions = {'key' : '" + chave + "','format' : 'iframe','height' : " + h + ",'width' : " + w + ",'params' : {}};</script>" +
                   "<script data-cfasync='false' src='https://bauval.org/22/" + chave + "'></script></body></html>";
        }

        const string ScriptClique =
            "window.addEventListener('pointerdown',function(){try{chrome.webview.postMessage('clique')}catch(e){}},true);" +
            "window.addEventListener('blur',function(){setTimeout(function(){var a=document.activeElement;if(a&&a.tagName==='IFRAME'){try{chrome.webview.postMessage('clique')}catch(e){};a.blur();}},0)});";

        /// <summary>Monta o anúncio dentro da moldura. Se não der (sem internet / sem WebView2), devolve false.</summary>
        public static async Task<bool> Montar(Border moldura, string formato)
        {
            if (moldura == null || !Disponivel) return false;
            string chave;
            if (!Chaves.TryGetValue(formato, out chave)) return false;
            try { return await MontarWv(moldura, formato, chave); }
            catch (Exception ex)
            {
                // janela fechada antes de o anúncio terminar de abrir (E_ABORT / já descartado): não é defeito do WebView2,
                // então os próximos anúncios continuam funcionando
                bool fechou = ex is ObjectDisposedException || ex is OperationCanceledException || (ex is System.Runtime.InteropServices.COMException && ((System.Runtime.InteropServices.COMException)ex).ErrorCode == unchecked((int)0x80004004));
                if (!fechou) Disponivel = false;
                Program.Log("Anúncio: " + ex.Message);
                return false;
            }
        }

        static async Task<bool> MontarWv(Border moldura, string formato, string chave)
        {
            var p = formato.Split('x');
            int w = int.Parse(p[0]), h = int.Parse(p[1]);
            if (env == null)
            {
                string d = WebViewLib.Dir();
                if (d == null) { Disponivel = false; return false; }
                Microsoft.Web.WebView2.Core.CoreWebView2Environment.SetLoaderDllFolderPath(d);
                try { Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString(); }
                catch { Disponivel = false; return false; }   // Windows sem o Edge WebView2: fica sem anúncio
                env = await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null, Path.Combine(Settings.Dir, "webview2-dados"));
            }
            var e = (Microsoft.Web.WebView2.Core.CoreWebView2Environment)env;
            var wv = new Microsoft.Web.WebView2.Wpf.WebView2 { Width = w, Height = h, DefaultBackgroundColor = System.Drawing.Color.Transparent };
            moldura.Child = wv;
            await wv.EnsureCoreWebView2Async(e);
            var c = wv.CoreWebView2;
            c.Settings.AreDefaultContextMenusEnabled = false;
            c.Settings.AreDevToolsEnabled = false;
            c.Settings.IsZoomControlEnabled = false;
            c.Settings.IsStatusBarEnabled = false;
            c.Settings.AreBrowserAcceleratorKeysEnabled = false;
            await c.AddScriptToExecuteOnDocumentCreatedAsync(ScriptClique);
            c.WebMessageReceived += (s, a) => ultimoClique = DateTime.UtcNow;
            c.NewWindowRequested += (s, a) =>
            {
                a.Handled = true;
                if (DateTime.UtcNow - ultimoClique < TimeSpan.FromSeconds(3)) { ultimoClique = DateTime.MinValue; Abrir(a.Uri); }
            };
            string pagina = Apoio.Site + "/anuncio-" + formato;
            bool reserva = false;
            c.NavigationStarting += (s, a) =>
            {
                var u = a.Uri ?? "";
                if (u.StartsWith("data:") || u.StartsWith("about:") || u.StartsWith(pagina)) return;
                a.Cancel = true;   // o anúncio tentou trocar a página inteira
                if (a.IsUserInitiated || DateTime.UtcNow - ultimoClique < TimeSpan.FromSeconds(3)) { ultimoClique = DateTime.MinValue; Abrir(u); }
            };
            c.NavigationCompleted += (s, a) =>
            {
                if (!reserva && (!a.IsSuccess || a.HttpStatusCode >= 400))
                {
                    reserva = true;   // página do site fora do ar? usa o código direto
                    c.NavigateToString(Html(w, h, chave));
                }
            };
            c.Navigate(pagina);
            return true;
        }

        /// <summary>Fecha o WebView2 de uma moldura (ao fechar a janela).</summary>
        public static void Soltar(Border moldura)
        {
            if (moldura == null || moldura.Child == null) return;
            try { var d = moldura.Child as IDisposable; if (d != null) d.Dispose(); } catch { }
            moldura.Child = null;
        }

        static void Abrir(string url)
        {
            if (string.IsNullOrEmpty(url) || !(url.StartsWith("http://") || url.StartsWith("https://"))) return;
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }

        // ── peças visuais reaproveitadas pelo quadro, pela faixa dos Ajustes e pela janela do Pix ──

        /// <summary>Botão redondo "✕" (como o de fechar avisos do macOS).</summary>
        public static Border BotaoX(bool light, Action clique, string dica)
        {
            var fg = new SolidColorBrush(light ? Color.FromArgb(200, 0, 0, 0) : Color.FromArgb(220, 255, 255, 255));
            var b = new Border
            {
                Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Cursor = Cursors.Hand, ToolTip = dica,
                Background = new SolidColorBrush(light ? Color.FromArgb(28, 0, 0, 0) : Color.FromArgb(40, 255, 255, 255)),
                Child = new TextBlock { Text = "✕", FontSize = 10.5, Foreground = fg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            var normal = b.Background;
            b.MouseEnter += delegate { b.Background = new SolidColorBrush(light ? Color.FromArgb(55, 0, 0, 0) : Color.FromArgb(75, 255, 255, 255)); };
            b.MouseLeave += delegate { b.Background = normal; };
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; clique(); };
            return b;
        }

        /// <summary>Lugar do anúncio enquanto carrega (ou se não carregar): um cartão com a oferta.</summary>
        public static FrameworkElement Reserva(int w, int h, bool light)
        {
            var fg = new SolidColorBrush(light ? Color.FromArgb(220, 0, 0, 0) : Color.FromArgb(235, 255, 255, 255));
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            if (h >= 120)
            {
                var logo = Installer.Logo();
                if (logo != null) sp.Children.Add(new Image { Source = logo, Width = 54, Height = 54, Margin = new Thickness(0, 0, 0, 10) });
                sp.Children.Add(new TextBlock { Text = "Espaço do patrocinador", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = fg, HorizontalAlignment = HorizontalAlignment.Center });
                sp.Children.Add(new TextBlock { Text = "Os anúncios mantêm o Xerife Dock grátis.", FontSize = 12, Foreground = fg, Opacity = 0.7, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
            }
            else sp.Children.Add(new TextBlock { Text = "Espaço do patrocinador · os anúncios mantêm o Xerife Dock grátis", FontSize = 11.5, Foreground = fg, Opacity = 0.75 });
            return new Border
            {
                Width = w, Height = h, CornerRadius = new CornerRadius(10), Child = sp,
                Background = new LinearGradientBrush(light ? Color.FromArgb(255, 238, 242, 250) : Color.FromArgb(255, 44, 48, 60), light ? Color.FromArgb(255, 226, 232, 245) : Color.FromArgb(255, 30, 33, 42), 90)
            };
        }
    }

    /// <summary>Quadro do anúncio que sobe perto da bandeja (ou desce do canto da barra superior, se a bandeja estiver lá).</summary>
    public class AdToast : Window
    {
        const int W = 300, H = 250;
        readonly bool topo;
        readonly Border moldura = new Border { Width = W, Height = H, CornerRadius = new CornerRadius(10), ClipToBounds = true };

        double alvoTop, foraTop;
        bool saindo;

        public AdToast(bool noTopo)
        {
            topo = noTopo;
            Title = "Xerife Dock (patrocinado)";
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight; FontFamily = Theme.UiFont; FontSize = 13;
            bool light = Theme.Light;
            Background = Native.IsWin11 ? Brushes.Transparent : new SolidColorBrush(light ? Color.FromRgb(246, 246, 248) : Color.FromRgb(36, 36, 40));
            System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome { CaptionHeight = 0, GlassFrameThickness = Native.IsWin11 ? new Thickness(-1) : new Thickness(0), ResizeBorderThickness = new Thickness(0), UseAeroCaptionButtons = false });
            SourceInitialized += delegate
            {
                var h = new WindowInteropHelper(this).Handle;
                Native.AddExStyle(h, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
                var src = HwndSource.FromHwnd(h);
                if (src != null && Native.IsWin11) src.CompositionTarget.BackgroundColor = Colors.Transparent;
                int dark = light ? 0 : 1; Native.DwmSetWindowAttribute(h, 20, ref dark, 4);
                int mica = 3; Native.DwmSetWindowAttribute(h, 38, ref mica, 4);    // vidro acrílico
                int round = 2; Native.DwmSetWindowAttribute(h, 33, ref round, 4);  // cantos arredondados
            };
            var fg = new SolidColorBrush(light ? Color.FromArgb(235, 0, 0, 0) : Color.FromArgb(245, 255, 255, 255));
            var sub = new SolidColorBrush(light ? Color.FromArgb(140, 0, 0, 0) : Color.FromArgb(150, 255, 255, 255));

            var raiz = new StackPanel { Margin = new Thickness(12, 10, 12, 12) };
            var topoLinha = new Grid { Margin = new Thickness(2, 0, 0, 8) };
            topoLinha.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topoLinha.ColumnDefinitions.Add(new ColumnDefinition());
            topoLinha.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var logo = Installer.Logo();
            if (logo != null) topoLinha.Children.Add(new Image { Source = logo, Width = 18, Height = 18, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center });
            var tit = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = sub, FontSize = 12 };
            tit.Inlines.Add(new System.Windows.Documents.Run("Xerife Dock") { Foreground = fg, FontWeight = FontWeights.SemiBold });
            tit.Inlines.Add(new System.Windows.Documents.Run("  ·  Patrocinado"));
            Grid.SetColumn(tit, 1); topoLinha.Children.Add(tit);
            var x = Anuncios.BotaoX(light, () => { Sair(); Anuncios.OfertaSemAnuncios(); }, "Fechar (se quiser tirar os anúncios dos patrocinadores: R$ 5 no Pix)");
            Grid.SetColumn(x, 2); topoLinha.Children.Add(x);
            raiz.Children.Add(topoLinha);

            var area = new Grid { Width = W, Height = H };
            area.Children.Add(Anuncios.Reserva(W, H, light));
            area.Children.Add(moldura);
            raiz.Children.Add(area);

            raiz.Children.Add(new TextBlock { Margin = new Thickness(2, 9, 2, 0), FontSize = 11.5, Foreground = sub, TextWrapping = TextWrapping.Wrap, MaxWidth = W,
                Text = "O Xerife Dock é grátis e completo, com tudo liberado. Este anúncio é de um patrocinador." });
            var oferta = new TextBlock { Margin = new Thickness(2, 4, 2, 0), FontSize = 12, Foreground = sub, TextWrapping = TextWrapping.Wrap, Cursor = Cursors.Hand, MaxWidth = W };
            oferta.Inlines.Add(new System.Windows.Documents.Run("Se quiser tirar os anúncios dos patrocinadores: "));
            oferta.Inlines.Add(new System.Windows.Documents.Run("R$ 5 no Pix") { Foreground = Theme.AccentBrush, FontWeight = FontWeights.SemiBold });
            oferta.MouseLeftButtonUp += delegate { Sair(); Anuncios.OfertaSemAnuncios(); };
            raiz.Children.Add(oferta);
            Content = raiz;

           Closed += delegate { Anuncios.Soltar(moldura); };
        }

        public async void Entrar()
        {
            RECT work; RECT mon = Native.PrimaryMonitor(out work);
            double dpi = (mon.Right - mon.Left) / SystemParameters.PrimaryScreenWidth;
            // mede antes de mostrar
            var raiz = (FrameworkElement)Content;
            raiz.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double w = raiz.DesiredSize.Width, h = raiz.DesiredSize.Height;
            Left = work.Right / dpi - w - 12;
            if (topo) { alvoTop = work.Top / dpi + 8; foraTop = alvoTop - 40; }
            else { alvoTop = work.Bottom / dpi - h - 12; foraTop = alvoTop + 40; }
            Top = foraTop; Opacity = 0;
            Show();
            BeginAnimation(TopProperty, new DoubleAnimation(foraTop, alvoTop, TimeSpan.FromMilliseconds(420)) { EasingFunction = Spring.Out(0.12) });
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
            bool ok = await Anuncios.Montar(moldura, "300x250");
            if (!ok) moldura.Visibility = Visibility.Collapsed;   // fica o cartão do patrocinador com a oferta
        }

        public void Sair()
        {
            if (saindo) return;
            saindo = true;
            var a = new DoubleAnimation(foraTop, TimeSpan.FromMilliseconds(240)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
            var o = new DoubleAnimation(0, TimeSpan.FromMilliseconds(240));
            o.Completed += delegate { Close(); };
            BeginAnimation(TopProperty, a);
            BeginAnimation(OpacityProperty, o);
        }
    }

    /// <summary>"Xerife Dock sem anúncios": Pix de R$ 5 (Xerife Vendas) ou "Tenho uma chave".</summary>
    public class ApoioWindow : Window
    {
        readonly bool light = Theme.Light;
        readonly Brush fg, sub, cardBg, line;
        readonly StackPanel corpo = new StackPanel { Margin = new Thickness(28, 46, 28, 24) };
        DispatcherTimer conferir;
        DateTime expira;

        public ApoioWindow()
        {
            Title = "Xerife Dock sem anúncios";
            Width = 440; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = Theme.UiFont; FontSize = 13; Topmost = true;
            var logoImg = Installer.Logo(); if (logoImg != null) Icon = logoImg;
            Background = Native.IsWin11 ? Brushes.Transparent : new SolidColorBrush(light ? Color.FromRgb(243, 243, 246) : Color.FromRgb(32, 32, 36));
            System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome { CaptionHeight = 38, GlassFrameThickness = Native.IsWin11 ? new Thickness(-1) : new Thickness(0), ResizeBorderThickness = new Thickness(0), UseAeroCaptionButtons = true });
            SourceInitialized += delegate
            {
                var h = new WindowInteropHelper(this).Handle;
                var src = HwndSource.FromHwnd(h);
                if (src != null && Native.IsWin11) src.CompositionTarget.BackgroundColor = Colors.Transparent;
                int dark = light ? 0 : 1; Native.DwmSetWindowAttribute(h, 20, ref dark, 4);
                int mica = 2; Native.DwmSetWindowAttribute(h, 38, ref mica, 4);
            };
            fg = new SolidColorBrush(light ? Color.FromArgb(235, 0, 0, 0) : Color.FromArgb(245, 255, 255, 255));
            sub = new SolidColorBrush(light ? Color.FromArgb(140, 0, 0, 0) : Color.FromArgb(150, 255, 255, 255));
            cardBg = new SolidColorBrush(light ? Color.FromArgb(170, 255, 255, 255) : Color.FromArgb(50, 255, 255, 255));
            line = new SolidColorBrush(light ? Color.FromArgb(25, 0, 0, 0) : Color.FromArgb(28, 255, 255, 255));
            Foreground = fg;
            Content = corpo;
            Closed += delegate { if (conferir != null) conferir.Stop(); };
            if (Apoio.SemAnunciosAgora) TelaPronto(Apoio.ChaveAtiva(), false); else TelaOferta();
        }

        TextBlock T(string s, double size, Brush b, FontWeight w, Thickness m)
        {
            return new TextBlock { Text = s, FontSize = size, Foreground = b, FontWeight = w, Margin = m, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        }

        Border Botao(string s, bool principal, Action a)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(9), Padding = new Thickness(18, 9, 18, 9), Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0),
                Background = principal ? Theme.AccentBrush : new SolidColorBrush(light ? Color.FromArgb(18, 0, 0, 0) : Color.FromArgb(30, 255, 255, 255)),
                Child = new TextBlock { Text = s, Foreground = principal ? Brushes.White : fg, FontWeight = principal ? FontWeights.SemiBold : FontWeights.Normal, HorizontalAlignment = HorizontalAlignment.Center }
            };
            b.MouseEnter += delegate { b.Opacity = 0.88; };
            b.MouseLeave += delegate { b.Opacity = 1; };
            b.MouseLeftButtonUp += (s2, e) => { e.Handled = true; a(); };
            return b;
        }

        TextBlock Link(string s, Action a)
        {
            var t = new TextBlock { Text = s, Foreground = Theme.AccentBrush, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
            t.MouseLeftButtonUp += delegate { a(); };
            return t;
        }

        void Cabecalho(string titulo)
        {
            corpo.Children.Clear();
            var logo = Installer.Logo();
            if (logo != null) corpo.Children.Add(new Image { Source = logo, Width = 64, Height = 64, HorizontalAlignment = HorizontalAlignment.Center });
            corpo.Children.Add(T(titulo, 20, fg, FontWeights.SemiBold, new Thickness(0, 10, 0, 0)));
        }

        void TelaOferta()
        {
            Cabecalho("Xerife Dock sem anúncios");
            corpo.Children.Add(T("O Xerife Dock é e continua gratuito e completo, com tudo liberado. Os anúncios são dos patrocinadores, que ajudam a manter o projeto. Se preferir, um Pix único de R$ 5,00 tira esses anúncios para sempre, em até 10 computadores seus.", 13.5, fg, FontWeights.Normal, new Thickness(0, 8, 0, 0)));
            var lista = new Border { CornerRadius = new CornerRadius(12), Background = cardBg, BorderBrush = line, BorderThickness = new Thickness(1), Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 16, 0, 10) };
            var sp = new StackPanel();
            foreach (var item in new[] { "Sem o quadro de anúncio perto do relógio", "Sem a faixa de anúncio nos Ajustes", "Nada muda no resto: o Dock já é completo e grátis", "Vale para sempre: a chave chega na hora" })
            {
                var l = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 3), Foreground = fg };
                l.Inlines.Add(new System.Windows.Documents.Run("✓  ") { Foreground = new SolidColorBrush(Color.FromRgb(52, 199, 89)), FontWeight = FontWeights.Bold });
                l.Inlines.Add(new System.Windows.Documents.Run(item));
                sp.Children.Add(l);
            }
            lista.Child = sp;
            corpo.Children.Add(lista);
            corpo.Children.Add(Botao("Pagar R$ 5,00 com Pix", true, () => GerarPix()));
            corpo.Children.Add(Botao("Agora não", false, () => Close()));
            corpo.Children.Add(Link("Já tenho uma chave", () => TelaChave()));
            corpo.Children.Add(T("O Xerife Dock é e continua gratuito e completo, com tudo liberado. Não existe versão paga: o Pix serve só para tirar os anúncios dos patrocinadores.", 11.5, sub, FontWeights.Normal, new Thickness(0, 14, 0, 0)));
        }

        public async void GerarPix()
        {
            Cabecalho("Gerando o Pix…");
            corpo.Children.Add(T("Só um instante.", 13, sub, FontWeights.Normal, new Thickness(0, 8, 0, 20)));
            Dictionary<string, object> j;
            try { j = await Apoio.CriarPix(); }
            catch { Erro("Sem conexão com o site agora. Confira a internet e tente de novo."); return; }
            if (Apoio.B(j, "pago")) { TelaPronto(Apoio.ChaveAtiva(), false); return; }
            if (!Apoio.B(j, "ok")) { Erro(Apoio.Msg(j, "O Pix não pôde ser gerado agora. Tente de novo mais tarde.")); return; }
            string id = Apoio.S(j, "id"), copia = Apoio.S(j, "copia_cola"), qr = Apoio.S(j, "qr");
            bool teste = Apoio.B(j, "teste");
            double exp; expira = double.TryParse(Apoio.S(j, "expira"), NumberStyles.Any, CultureInfo.InvariantCulture, out exp) && exp > 0 ? new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(exp) : DateTime.UtcNow.AddMinutes(30);
            TelaPix(id, copia, qr, teste);
        }

        void TelaPix(string id, string copia, string qr, bool teste)
        {
            Cabecalho("Pague R$ 5,00 com Pix");
            corpo.Children.Add(T(teste ? "PIX DE TESTE: aprova sozinho em alguns segundos." : "Abra o app do seu banco, escolha Pix e leia o código.", 13, teste ? new SolidColorBrush(Color.FromRgb(255, 149, 0)) : sub, FontWeights.Normal, new Thickness(0, 6, 0, 12)));
            var qrBox = new Border { Width = 220, Height = 220, CornerRadius = new CornerRadius(14), Background = Brushes.White, Padding = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Center };
            BitmapImage bmp = null;
            if (qr.Length > 0)
                try
                {
                    bmp = new BitmapImage();
                    bmp.BeginInit(); bmp.StreamSource = new MemoryStream(Convert.FromBase64String(qr)); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.EndInit(); bmp.Freeze();
                }
                catch { bmp = null; }
            if (bmp != null) { var im = new Image { Source = bmp }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.NearestNeighbor); qrBox.Child = im; }
            else qrBox.Child = new TextBlock { Text = "QR Code\n(teste)", Foreground = Brushes.Gray, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            corpo.Children.Add(qrBox);

            corpo.Children.Add(T("ou use o Pix copia e cola:", 12, sub, FontWeights.Normal, new Thickness(0, 14, 0, 4)));
            var linha = new Grid();
            linha.ColumnDefinitions.Add(new ColumnDefinition());
            linha.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var caixa = new TextBox { Text = copia, IsReadOnly = true, Foreground = fg, CaretBrush = fg, Background = cardBg, BorderBrush = line, Padding = new Thickness(8, 6, 8, 6), FontFamily = new FontFamily("Consolas"), FontSize = 11.5 };
            linha.Children.Add(caixa);
            var copiar = Botao("Copiar", true, () => { try { Clipboard.SetText(copia); } catch { } });
            copiar.Margin = new Thickness(8, 0, 0, 0); copiar.Padding = new Thickness(14, 6, 14, 6);
            Grid.SetColumn(copiar, 1); linha.Children.Add(copiar);
            corpo.Children.Add(linha);

            var status = T("⏳  Aguardando o pagamento…", 13, fg, FontWeights.SemiBold, new Thickness(0, 16, 0, 0));
            corpo.Children.Add(status);
            corpo.Children.Add(T("Assim que o banco confirmar, os anúncios somem sozinhos.", 12, sub, FontWeights.Normal, new Thickness(0, 4, 0, 0)));
            corpo.Children.Add(Link("Cancelar", () => Close()));

            conferir = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            bool ocupado = false;
            conferir.Tick += async delegate
            {
                if (ocupado) return;
                if (DateTime.UtcNow > expira) { conferir.Stop(); Erro("O Pix expirou. Gere outro quando quiser."); return; }
                ocupado = true;
                try
                {
                    var r = await Apoio.Status(id);
                    if (Apoio.B(r, "pago")) { conferir.Stop(); TelaPronto(Apoio.Normalizar(Apoio.S(r, "chave")) ?? Apoio.ChaveAtiva(), true); }
                }
                catch { status.Text = "⏳  Aguardando o pagamento… (sem conexão, tentando de novo)"; }
                ocupado = false;
            };
            conferir.Start();
        }

        void TelaChave()
        {
            Cabecalho("Ativar uma chave");
            corpo.Children.Add(T("Cole a chave que você recebeu (XRF-XXXX-XXXX-XXXX-XXXX). Chaves de outros programas da Xerife Tech também valem.", 13, sub, FontWeights.Normal, new Thickness(0, 8, 0, 14)));
            var caixa = new TextBox { Foreground = fg, CaretBrush = fg, Background = cardBg, BorderBrush = line, Padding = new Thickness(10, 8, 10, 8), FontFamily = new FontFamily("Consolas"), FontSize = 15, TextAlignment = TextAlignment.Center, CharacterCasing = CharacterCasing.Upper };
            corpo.Children.Add(caixa);
            var aviso = T("", 12.5, new SolidColorBrush(Color.FromRgb(255, 69, 58)), FontWeights.Normal, new Thickness(0, 8, 0, 0));
            corpo.Children.Add(aviso);
            corpo.Children.Add(Botao("Ativar", true, async () =>
            {
                aviso.Text = "Conferindo…"; aviso.Foreground = sub;
                try
                {
                    var r = await Apoio.Ativar(caixa.Text);
                    if (Apoio.B(r, "ok")) { TelaPronto(Apoio.ChaveAtiva(), true); return; }
                    aviso.Text = Apoio.Msg(r, "Chave não encontrada ou desativada.");
                }
                catch { aviso.Text = "Sem conexão com o site agora. Tente de novo em instantes."; }
                aviso.Foreground = new SolidColorBrush(Color.FromRgb(255, 69, 58));
            }));
            corpo.Children.Add(Link("Voltar", () => TelaOferta()));
            Loaded += delegate { caixa.Focus(); };
            caixa.Focus();
        }

        void TelaPronto(string chave, bool agora)
        {
            Cabecalho(agora ? "Pronto! Obrigado pelo apoio" : "O Xerife Dock está sem anúncios");
            corpo.Children.Add(T("Os anúncios sumiram e não voltam mais. Guarde a sua chave: ela tira os anúncios em até 10 computadores seus.", 13.5, fg, FontWeights.Normal, new Thickness(0, 8, 0, 14)));
            if (!string.IsNullOrEmpty(chave))
            {
                var c = new Border { CornerRadius = new CornerRadius(12), Background = cardBg, BorderBrush = line, BorderThickness = new Thickness(1), Padding = new Thickness(14, 12, 14, 12) };
                c.Child = new TextBlock { Text = chave, FontFamily = new FontFamily("Consolas"), FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = fg, HorizontalAlignment = HorizontalAlignment.Center };
                corpo.Children.Add(c);
                corpo.Children.Add(Botao("Copiar a chave", false, () => { try { Clipboard.SetText(chave); } catch { } }));
            }
            corpo.Children.Add(Botao("Fechar", true, () => Close()));
        }

        void Erro(string msg)
        {
            Cabecalho("Não deu certo");
            corpo.Children.Add(T(msg, 13.5, fg, FontWeights.Normal, new Thickness(0, 8, 0, 16)));
            corpo.Children.Add(Botao("Tentar de novo", true, () => GerarPix()));
            corpo.Children.Add(Botao("Fechar", false, () => Close()));
        }
    }

    public partial class SettingsWindow
    {
        /// <summary>Faixa do patrocinador no rodapé dos Ajustes (468×60). O ✕ leva para "Xerife Dock sem anúncios".</summary>
        FrameworkElement AdStrip()
        {
            var moldura = new Border { Width = 468, Height = 60, CornerRadius = new CornerRadius(8), ClipToBounds = true };
            var area = new Grid { Width = 468, Height = 60 };
            area.Children.Add(Anuncios.Reserva(468, 60, light));
            area.Children.Add(moldura);
            var g = new Grid { Margin = new Thickness(20, 8, 14, 10) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var rot = new TextBlock { Text = "Patrocinado" + Environment.NewLine + "O Dock é grátis", FontSize = 11, Foreground = sub, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 12, 0), ToolTip = "O Xerife Dock é e continua gratuito e completo. Os anúncios são dos patrocinadores." };
            g.Children.Add(rot);
            Grid.SetColumn(area, 1); g.Children.Add(area);
            var dir = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            dir.Children.Add(Anuncios.BotaoX(light, () => Anuncios.OfertaSemAnuncios(), "Se quiser tirar os anúncios dos patrocinadores: R$ 5 no Pix"));
            Grid.SetColumn(dir, 2); g.Children.Add(dir);
            var faixa = new Border { BorderBrush = line, BorderThickness = new Thickness(0, 1, 0, 0), Child = g, Visibility = Anuncios.Ativos ? Visibility.Visible : Visibility.Collapsed };
            bool montado = false;
            Action atualizar = () =>
            {
                faixa.Visibility = Anuncios.Ativos ? Visibility.Visible : Visibility.Collapsed;
                if (!Anuncios.Ativos) { Anuncios.Soltar(moldura); montado = false; }
                else if (!montado && IsLoaded) { montado = true; Montar(moldura); }
            };
            Action mudou = () => atualizar();
            Apoio.Changed += mudou;
            Loaded += delegate { atualizar(); };
            Closed += delegate { Apoio.Changed -= mudou; Anuncios.Soltar(moldura); };
            return faixa;
        }

        static async void Montar(Border moldura)
        {
            bool ok = await Anuncios.Montar(moldura, "468x60");
            if (!ok) moldura.Visibility = Visibility.Collapsed;
        }
    }
}