using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XerifeDock
{
    public class MediaState { public bool Has, Playing; public string Title = "", Artist = "", App = ""; public ImageSource Art; }

    /// <summary>
    /// "Tocando agora": lê a música/vídeo em reprodução (Spotify, navegadores, players…) pela API de mídia do Windows 10 1809+ / 11.
    /// Em Windows mais antigos a API não existe: o item some e os botões usam as teclas de mídia.
    /// </summary>
    public static class Media
    {
        public static volatile MediaState Current;
        static Timer timer;
        static bool unavailable;
        static string artKey;
        static ImageSource art;

        public static void Start()
        {
            if (timer != null) return;
            timer = new Timer(delegate { Poll(); }, null, 1500, 2000);
        }

        public static void Stop() { if (timer != null) { timer.Dispose(); timer = null; } Current = null; }

        static int busy;
        static void Poll()
        {
            if (unavailable || Interlocked.Exchange(ref busy, 1) != 0) return;
            try { Current = Read(); }
            catch (Exception ex)
            {
                // API ausente (Windows 10 antigo): não tenta de novo
                if (ex is TypeLoadException || ex is FileNotFoundException || ex is MissingMethodException || ex is InvalidCastException) { unavailable = true; Program.Log("Mídia indisponível: " + ex.Message); }
                Current = null;
            }
            finally { busy = 0; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static MediaState Read()
        {
            var mgr = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync().Await();
            var s = mgr.GetCurrentSession();
            var st = new MediaState();
            if (s == null) return st;
            var info = s.GetPlaybackInfo();
            var status = info.PlaybackStatus;
            if (status == Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed
                || status == Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped) return st;
            var p = s.TryGetMediaPropertiesAsync().Await();
            if (p == null) return st;
            st.Title = p.Title ?? ""; st.Artist = p.Artist ?? "";
            if (st.Title.Length == 0 && st.Artist.Length == 0) return st;
            st.Has = true;
            st.Playing = status == Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            try { st.App = AppName(s.SourceAppUserModelId); } catch { }
            string key = st.Title + "|" + st.Artist;
            if (key != artKey)
            {
                artKey = key; art = null;
                try
                {
                    if (p.Thumbnail != null)
                    {
                        var ras = p.Thumbnail.OpenReadAsync().Await();
                        uint size = (uint)Math.Min(ras.Size, 8 * 1024 * 1024);
                        var reader = new Windows.Storage.Streams.DataReader(ras.GetInputStreamAt(0));
                        reader.LoadAsync(size).Await();
                        var bytes = new byte[size];
                        reader.ReadBytes(bytes);
                        var bi = new BitmapImage();
                        bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelWidth = 120; bi.StreamSource = new MemoryStream(bytes); bi.EndInit();
                        bi.Freeze();
                        art = bi;
                    }
                }
                catch { }
            }
            st.Art = art;
            return st;
        }

        static string AppName(string aumid)
        {
            if (string.IsNullOrEmpty(aumid)) return "";
            string a = aumid;
            if (a.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) a = Path.GetFileNameWithoutExtension(a);
            int bang = a.IndexOf('!'); if (bang > 0) a = a.Substring(0, bang);
            int us = a.IndexOf('_'); if (us > 0) a = a.Substring(0, us);
            int dot = a.LastIndexOf('.'); if (dot >= 0 && dot < a.Length - 1) a = a.Substring(dot + 1);
            return a.Length > 0 ? char.ToUpper(a[0]) + a.Substring(1) : a;
        }

        /// <summary>alternar | proxima | anterior</summary>
        public static void Command(string cmd)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool done = false;
                if (!unavailable) try { done = SessionCommand(cmd); } catch { }
                if (!done) Keys.Press(cmd == "proxima" ? (byte)0xB0 : cmd == "anterior" ? (byte)0xB1 : (byte)0xB3);   // teclas de mídia
                Thread.Sleep(350);
                Poll();
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool SessionCommand(string cmd)
        {
            var mgr = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync().Await();
            var s = mgr.GetCurrentSession();
            if (s == null) return false;
            if (cmd == "proxima") return s.TrySkipNextAsync().Await();
            if (cmd == "anterior") return s.TrySkipPreviousAsync().Await();
            return s.TryTogglePlayPauseAsync().Await();
        }
    }

    static class WinRtWait
    {
        /// <summary>Espera uma operação assíncrona do Windows terminar (chamado sempre fora da thread da interface).</summary>
        public static T Await<T>(this Windows.Foundation.IAsyncOperation<T> op)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (op.Status == Windows.Foundation.AsyncStatus.Started && sw.ElapsedMilliseconds < 4000) Thread.Sleep(12);
            if (op.Status != Windows.Foundation.AsyncStatus.Completed) throw new TimeoutException();
            return op.GetResults();
        }
    }

    /// <summary>Efeitos sonoros curtos, sintetizados na hora (nenhum arquivo de áudio).</summary>
    public static class Sounds
    {
        public static Func<bool> Enabled = () => true;
        static readonly System.Collections.Generic.Dictionary<string, byte[]> cache = new System.Collections.Generic.Dictionary<string, byte[]>();
        static System.Media.SoundPlayer player;   // mantém a referência enquanto toca

        /// <summary>poof (tirar do Dock) | lixeira (esvaziar) | mover (para a Lixeira) | pop (fixar)</summary>
        public static void Play(string name)
        {
            if (!Enabled()) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    byte[] wav;
                    lock (cache) { if (!cache.TryGetValue(name, out wav)) cache[name] = wav = Build(name); }
                    var p = new System.Media.SoundPlayer(new MemoryStream(wav));
                    player = p;
                    p.Play();
                }
                catch { }
            });
        }

        public static byte[] Wav(string name) { return Build(name); }

        static byte[] Build(string name)
        {
            const int rate = 44100;
            var rnd = new Random(7);
            double dur = name == "foto" ? 0.2 : name == "lixeira" ? 0.75 : name == "poof" ? 0.3 : name == "mover" ? 0.22 : name == "alerta" ? 1.6 : name == "aviso" ? 0.45 : name == "vidro" ? 0.7 : name == "batida" ? 0.22 : name == "erro" ? 0.38 : name == "conectar" || name == "desconectar" ? 0.4 : 0.09;
            int n = (int)(rate * dur);
            var s = new double[n];
            double lp = 0, phase = 0;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)rate, x = t / dur, v = 0;
                double noise = rnd.NextDouble() * 2 - 1;
                switch (name)
                {
                    case "poof":      // sopro: ruído filtrado que some rápido
                        lp += (noise - lp) * (0.28 - 0.2 * x);
                        v = lp * Math.Exp(-x * 5.5) * 1.6;
                        break;
                    case "lixeira":   // papel amassado: estalos de ruído em rajadas
                        lp += (noise - lp) * 0.55;
                        double burst = Math.Pow(Math.Abs(Math.Sin(t * 46 + Math.Sin(t * 13) * 2.4)), 6);
                        v = lp * (0.25 + burst) * Math.Exp(-x * 2.6) * 1.1;
                        break;
                    case "mover":     // batida grave e curta
                        phase += 2 * Math.PI * (150 - 85 * x) / rate;
                        lp += (noise - lp) * 0.08;
                        v = (Math.Sin(phase) * 0.9 + lp * 0.8) * Math.Exp(-x * 6);
                        break;
                    case "aviso":     // duas notas suaves (sino de vidro)
                        double f1 = t < 0.12 ? 880 : 1318.5;
                        phase += 2 * Math.PI * f1 / rate;
                        v = (Math.Sin(phase) + 0.3 * Math.Sin(phase * 2.01)) * Math.Exp(-(t < 0.12 ? t : t - 0.12) * 9) * 0.55;
                        break;
                    case "alerta":    // temporizador: três toques
                        double tt = t % 0.5;
                        phase += 2 * Math.PI * 1046.5 / rate;
                        v = (Math.Sin(phase) + 0.4 * Math.Sin(phase * 3)) * Math.Exp(-tt * 10) * 0.6;
                        break;
                    case "foto":      // obturador: dois estalos curtos
                        lp += (noise - lp) * 0.6;
                        double c1 = Math.Exp(-t * 110), c2 = t > 0.075 ? Math.Exp(-(t - 0.075) * 80) : 0;
                        v = lp * (c1 + c2 * 0.8) * 1.4;
                        break;
                    case "vidro":     // toque em copo de vidro: nota aguda com parciais que somem devagar
                        phase += 2 * Math.PI * 1567.98 / rate;
                        v = (Math.Sin(phase) * 0.7 + Math.Sin(phase * 2.76) * 0.22 * Math.Exp(-x * 9) + Math.Sin(phase * 5.4) * 0.08 * Math.Exp(-x * 20)) * Math.Exp(-x * 5.5) * 0.75;
                        break;
                    case "batida":    // "tink": toque metálico curtinho
                        phase += 2 * Math.PI * 2093 / rate;
                        v = (Math.Sin(phase) + 0.35 * Math.Sin(phase * 2.4)) * Math.Exp(-x * 11) * 0.6;
                        break;
                    case "erro":      // "funk": duas notas graves e abafadas
                        double fe = t < 0.13 ? 233 : 196;
                        phase += 2 * Math.PI * fe / rate;
                        v = (Math.Sin(phase) + 0.5 * Math.Sin(phase * 2) + 0.2 * Math.Sin(phase * 3)) * Math.Exp(-(t < 0.13 ? t : t - 0.13) * 12) * 0.55;
                        break;
                    case "conectar":
                    case "desconectar":   // duas notas subindo (conectar) ou descendo (desconectar)
                        bool up = name == "conectar";
                        double fc = (t < 0.14) == up ? 659.25 : 987.77;
                        phase += 2 * Math.PI * fc / rate;
                        v = (Math.Sin(phase) + 0.25 * Math.Sin(phase * 2)) * Math.Exp(-(t < 0.14 ? t : t - 0.14) * 8) * 0.55;
                        break;
                    default:          // pop
                        phase += 2 * Math.PI * (520 + 420 * x) / rate;
                        v = Math.Sin(phase) * Math.Sin(Math.PI * x) * 0.7;
                        break;
                }
                double fade = Math.Min(1, i / 120.0) * Math.Min(1, (n - i) / 400.0);
                s[i] = v * fade * 0.32;
            }
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + n * 2); w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(n * 2);
            foreach (var d in s) w.Write((short)(Math.Max(-1, Math.Min(1, d)) * 32767));
            w.Flush();
            return ms.ToArray();
        }
    }
}
