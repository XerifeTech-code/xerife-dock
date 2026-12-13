using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>
    /// Animações de janela no estilo macOS:
    ///  • "genio": a janela escorre em funil até o ícone do dock ao minimizar (e volta ao restaurar pelo dock);
    ///  • "escala": encolhe/cresce em linha reta até o ícone.
    /// Usa as miniaturas ao vivo do próprio Windows (DWM) desenhadas numa camada transparente por cima de tudo.
    /// A janela é fatiada em faixas; cada faixa vai para um ponto diferente do funil.
    /// </summary>
    public class WindowFx
    {
        public Func<IntPtr, RECT?> IconRectFor;   // ícone do app no dock (tela, px)
        public Action Reveal;                      // mostra o dock (se estiver escondido)
        public Func<string> Mode;                  // genio | escala | nenhum
        public Func<int> Edge;                     // 0 baixo, 1 esquerda, 2 direita
        public Func<RECT> DockFallback;

        // Quantas faixas o PC aguenta sem pular quadro: começa no meio e se ajusta sozinho a cada animação
        // (mais faixas = laterais mais lisas; faixas demais = o Windows não compõe a tempo e a animação engasga).
        const int MinStrips = 10, MaxStrips = 56;
        int stripBudget = 24;
        GenieLayer layer;                                                    // gênio liso (malha na placa de vídeo)
        readonly Dictionary<IntPtr, System.Windows.Media.Imaging.BitmapSource> shots = new Dictionary<IntPtr, System.Windows.Media.Imaging.BitmapSource>();
        readonly List<IntPtr> shotOrder = new List<IntPtr>();
        long periodQpc;
        System.Windows.Window overlayWin;
        IntPtr ov;
        int vx, vy, vw, vh;
        Native.WinEventProc proc;
        IntPtr hook;
        bool changedAnim, origMinAnim, ticking;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly uint ownPid = (uint)Process.GetCurrentProcess().Id;
        readonly List<Anim> anims = new List<Anim>();

        class Anim
        {
            public IntPtr Src; public List<IntPtr> Th = new List<IntPtr>(); public SIZE Size;
            public RECT Win, Icon; public double Start, Dur, RemoveAt; public bool Restore, Finished; public Action Done; public int Edge; public bool Genie;
        }

        public void Start()
        {
            vx = Native.GetSystemMetrics(76); vy = Native.GetSystemMetrics(77);
            vw = Native.GetSystemMetrics(78); vh = Native.GetSystemMetrics(79);
            // camada transparente: janela comum com "vidro" estendido por toda a área (fundo invisível)
            double k = System.Windows.SystemParameters.VirtualScreenWidth / vw;
            overlayWin = new System.Windows.Window
            {
                WindowStyle = System.Windows.WindowStyle.None, AllowsTransparency = false, ResizeMode = System.Windows.ResizeMode.NoResize,
                ShowInTaskbar = false, Topmost = true, ShowActivated = false, Background = System.Windows.Media.Brushes.Transparent,
                Left = vx * k, Top = vy * k, Width = vw * k, Height = vh * k, Title = "Xerife Dock (animações)"
            };
            System.Windows.Shell.WindowChrome.SetWindowChrome(overlayWin, new System.Windows.Shell.WindowChrome
            { CaptionHeight = 0, GlassFrameThickness = new System.Windows.Thickness(-1), ResizeBorderThickness = new System.Windows.Thickness(0), CornerRadius = new System.Windows.CornerRadius(0) });
            overlayWin.SourceInitialized += delegate
            {
                ov = new WindowInteropHelper(overlayWin).Handle;
                var src = HwndSource.FromHwnd(ov);
                if (src != null) src.CompositionTarget.BackgroundColor = System.Windows.Media.Colors.Transparent;
                Native.AddExStyle(ov, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
                Native.SetWindowLong(ov, -16, Native.GetWindowLong(ov, -16) & ~0x80000);
                int noAnim = 1; Native.DwmSetWindowAttribute(ov, 3, ref noAnim, 4);    // sem animação do Windows ao mostrar
                int corner = 1; Native.DwmSetWindowAttribute(ov, 33, ref corner, 4);   // sem cantos arredondados
                int noBorder = unchecked((int)0xFFFFFFFE); Native.DwmSetWindowAttribute(ov, 34, ref noBorder, 4);   // sem borda
            };
            overlayWin.Show();
            overlayWin.Hide();
            if (Environment.GetEnvironmentVariable("XDOCK_FAIXAS") == null)
            {
                try { layer = new GenieLayer(); layer.Start(vx, vy, vw, vh); }
                catch (Exception ex) { Program.Log("Gênio (malha): " + ex.Message); layer = null; }
            }
            // aquece o código da animação já na abertura (a 1ª minimização sai tão lisa quanto as outras)
            try
            {
                foreach (var name in new[] { "Frame", "Loop", "Begin", "OnWinEvent" })
                {
                    var mi = typeof(WindowFx).GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    if (mi != null) System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(mi.MethodHandle);
                }
                Frame(new Anim { Win = new RECT { Right = 100, Bottom = 100 }, Icon = new RECT { Left = 40, Top = 200, Right = 60, Bottom = 220 }, Genie = true }, 0.5);
            }
            catch { }
            StartLoop();
            proc = OnWinEvent;
            hook = Native.SetWinEventHook(0x16, 0x16, IntPtr.Zero, proc, 0, 0, 0 | 2);   // MINIMIZESTART, fora do processo
            ApplyMode();
        }

        /// <summary>Desliga a animação de minimizar do Windows enquanto a nossa estiver ativa (volta ao sair).</summary>
        public void ApplyMode()
        {
            bool on = Mode() != "nenhum";
            if (on && !changedAnim)
            {
                origMinAnim = Native.GetMinimizeAnimation();
                SafetyState.Set("animacao_minimizar", origMinAnim ? "1" : "0");
                Native.SetMinimizeAnimation(false);
                changedAnim = true;
            }
            else if (!on && changedAnim)
            {
                Native.SetMinimizeAnimation(origMinAnim);
                SafetyState.Remove("animacao_minimizar");
                changedAnim = false;
            }
        }

        public void Stop()
        {
            try
            {
                if (hook != IntPtr.Zero) Native.UnhookWinEvent(hook);
                if (changedAnim) { Native.SetMinimizeAnimation(origMinAnim); SafetyState.Remove("animacao_minimizar"); changedAnim = false; }
                lock (lk) foreach (var a in anims) foreach (var t in a.Th) Native.DwmUnregisterThumbnail(t);
                if (overlayWin != null) overlayWin.Close();
            }
            catch { }
        }

        static readonly bool debug = Environment.GetEnvironmentVariable("XDOCK_DEBUG") == "1";

        void OnWinEvent(IntPtr h, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (debug) Program.Log("fx: evento " + ev.ToString("x") + " janela " + hwnd + " obj " + idObject + " '" + Native.TitleOf(hwnd) + "'");
            if (idObject != 0 || hwnd == IntPtr.Zero || Mode() == "nenhum") return;
            lock (lk) if (anims.Any(a => a.Src == hwnd)) return;
            int ex = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
            if ((ex & Native.WS_EX_TOOLWINDOW) != 0 || (Native.GetWindowTextLength(hwnd) == 0 && !Program.TestMode)) return;
            var win = Native.RestoredRect(hwnd);
            if (win.Right - win.Left < 40 || win.Bottom - win.Top < 40) return;
            if (Reveal != null) Reveal();
            Begin(hwnd, win, IconFor(hwnd), false, null);
        }

        RECT IconFor(IntPtr hwnd)
        {
            RECT? r = IconRectFor != null ? IconRectFor(hwnd) : null;
            return r.HasValue ? r.Value : DockFallback();
        }

        /// <summary>Restaura uma janela minimizada com a animação (chamado pelo dock). "done" restaura de fato no fim.</summary>
        public void Restore(IntPtr hwnd, Action done)
        {
            if (Mode() == "nenhum") { done(); return; }
            Begin(hwnd, Native.RestoredRect(hwnd), IconFor(hwnd), true, done);
        }

        void Begin(IntPtr src, RECT win, RECT icon, bool restore, Action done)
        {
            if (layer != null && !layer.Busy)
            {
                try { if (BeginSmooth(src, win, icon, restore, done)) return; }
                catch (Exception ex) { if (debug) Program.Log("fx: gênio liso falhou: " + ex.Message); }
            }
            bool genie = Mode() == "genio" || Mode() == "sugar";
            var a = new Anim { Src = src, Win = win, Icon = icon, Restore = restore, Done = done, Edge = Edge(), Genie = genie, Start = clock.Elapsed.TotalSeconds, Dur = restore ? 0.46 : 0.52 };
            int along = a.Edge == 0 ? win.Bottom - win.Top : win.Right - win.Left;
            int n = genie ? Math.Max(MinStrips, Math.Min(stripBudget, along / 8)) : 1;
            int forced; if (genie && debug && int.TryParse(Environment.GetEnvironmentVariable("XDOCK_FAIXAS"), out forced)) n = forced;
            for (int i = 0; i < n; i++)
            {
                IntPtr th;
                if (Native.DwmRegisterThumbnail(ov, src, out th) != 0) break;
                a.Th.Add(th);
            }
            if (a.Th.Count == n) { Native.DwmQueryThumbnailSourceSize(a.Th[0], out a.Size); a.Win = Visible(a.Win, a.Size); }
            if (debug) Program.Log("fx: inicio restore=" + restore + " miniaturas=" + a.Th.Count + "/" + n + " origem=" + a.Size.cx + "x" + a.Size.cy +
                " janela=" + win.Left + "," + win.Top + "-" + win.Right + "," + win.Bottom + " icone=" + icon.Left + "," + icon.Top + "-" + icon.Right + "," + icon.Bottom);
            if (a.Th.Count < n || a.Size.cx <= 0 || a.Size.cy <= 0)
            {
                foreach (var t in a.Th) Native.DwmUnregisterThumbnail(t);
                if (done != null) done();
                return;
            }
            Frame(a, restore ? 1 : 0);
            Native.ShowWindow(ov, 4);
            Native.SetWindowPos(ov, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40);   // por cima de tudo, sem ativar
            a.Start = clock.Elapsed.TotalSeconds;   // o relógio começa depois de mostrar a camada
            lock (lk) anims.Add(a);
            StartLoop();
            wake.Set();
        }

        /// <summary>
        /// A janela "de verdade" é menor que o retângulo do Windows (bordas invisíveis de redimensionar dos lados e embaixo).
        /// Usar o retângulo visível faz a animação começar exatamente em cima da janela, sem esticar nem pular pixels.
        /// </summary>
        static RECT Visible(RECT r, SIZE s)
        {
            int w = r.Right - r.Left, h = r.Bottom - r.Top;
            if (s.cx <= 0 || s.cy <= 0 || s.cx > w || s.cy > h || w - s.cx > 40 || h - s.cy > 40) return r;
            int dx = (w - s.cx) / 2;
            return new RECT { Left = r.Left + dx, Right = r.Left + dx + s.cx, Top = r.Top, Bottom = r.Top + s.cy };
        }

        bool BeginSmooth(IntPtr src, RECT win, RECT icon, bool restore, Action done)
        {
            IntPtr th;
            if (Native.DwmRegisterThumbnail(ov, src, out th) != 0) return false;
            SIZE size;
            Native.DwmQueryThumbnailSourceSize(th, out size);
            if (size.cx <= 0 || size.cy <= 0) { Native.DwmUnregisterThumbnail(th); return false; }
            win = Visible(win, size);
            int w = win.Right - win.Left, h = win.Bottom - win.Top;

            System.Windows.Media.Imaging.BitmapSource img;
            if (restore)
            {
                Native.DwmUnregisterThumbnail(th);
                // volta com a foto tirada ao minimizar (se a janela não mudou de tamanho)
                if (!shots.TryGetValue(src, out img) || img.PixelWidth != w || img.PixelHeight != h) return false;
            }
            else
            {
                // a miniatura aparece exatamente no lugar da janela; a foto é tirada da tela
                Push(th, new RECT { Left = win.Left - vx, Top = win.Top - vy, Right = win.Right - vx, Bottom = win.Bottom - vy }, new RECT { Left = 0, Top = 0, Right = size.cx, Bottom = size.cy });
                Native.ShowWindow(ov, 4);
                Native.SetWindowPos(ov, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40);
                DwmFlush(); DwmFlush();
                bool maxed = win.Left <= Native.MonitorOf(src).rcWork.Left && w >= Native.MonitorOf(src).rcWork.Right - Native.MonitorOf(src).rcWork.Left;
                int corner = 0;
                if (Native.IsWin11 && !maxed) { double sc = 1; try { sc = Native.GetDpiForWindow(ov) / 96.0; } catch { } corner = (int)Math.Round(8 * sc); }
                img = GenieLayer.Capture(win, corner);
                if (img == null)
                {
                    Native.DwmUnregisterThumbnail(th);
                    lock (lk) if (anims.Count == 0) Native.ShowWindow(ov, 0);
                    return false;
                }
                shots[src] = img; shotOrder.Remove(src); shotOrder.Add(src);
                while (shotOrder.Count > 6) { shots.Remove(shotOrder[0]); shotOrder.RemoveAt(0); }
            }

            int edge = Edge();
            string mode = Mode();
            bool genie = mode == "genio" || mode == "sugar", suck = mode == "sugar";
            RECT F = win, T = icon;
            Func<double, System.Windows.Point[]> shapeAt = p => suck ? Suck(F, T, edge, p) : Shape(F, T, edge, genie, p);
            IntPtr thumb = restore ? IntPtr.Zero : th;
            Action first = () =>
            {
                if (thumb != IntPtr.Zero) Native.DwmUnregisterThumbnail(thumb);
                lock (lk) if (anims.Count == 0) ShowWindowAsync(ov, 0);
            };
            Action fin = null;
            if (restore && done != null) { var d = done; fin = () => ui.BeginInvoke(d); }
            if (ui == null) ui = Dispatcher.CurrentDispatcher;
            bool ok = layer.Play(img, edge != 0, edge == 1, shapeAt, restore ? 0.46 : 0.52, restore, first, fin);
            if (!ok) { first(); return false; }
            if (debug) Program.Log("fx: gênio liso restore=" + restore + " janela=" + w + "x" + h + " foto=" + img.PixelWidth + "x" + img.PixelHeight);
            return true;
        }

        /// <summary>Contorno da janela no progresso p: dois pontos (lados) para cada linha da malha.</summary>
        static System.Windows.Point[] Shape(RECT F, RECT T, int edge, bool genie, double p)
        {
            int R = GenieLayer.Rows;
            var pts = new System.Windows.Point[2 * (R + 1)];
            double A0, A1, B0, B1, TA0, TA1, TB0, TB1;
            if (edge == 2) { A0 = F.Left; A1 = F.Right; B0 = F.Top; B1 = F.Bottom; TA0 = T.Left; TA1 = T.Right; TB0 = T.Top; TB1 = T.Bottom; }
            else if (edge == 1) { A0 = -F.Right; A1 = -F.Left; B0 = F.Top; B1 = F.Bottom; TA0 = -T.Right; TA1 = -T.Left; TB0 = T.Top; TB1 = T.Bottom; }
            else { A0 = F.Top; A1 = F.Bottom; B0 = F.Left; B1 = F.Right; TA0 = T.Top; TA1 = T.Bottom; TB0 = T.Left; TB1 = T.Right; }
            double bend = Smooth(p / 0.55), move = Smooth((p - 0.18) / 0.82);
            double span = Math.Max(1, TA0 - A0);
            for (int j = 0; j <= R; j++)
            {
                double s = (double)j / R, pa, k;
                if (genie)
                {
                    double m = Clamp(move * 1.6 - (1 - s) * 0.6);
                    pa = Lerp(A0 + s * (A1 - A0), TA0 + s * (TA1 - TA0), m);
                    k = Math.Max(bend * Smooth((pa - A0) / span), m);
                }
                else { pa = Lerp(A0 + s * (A1 - A0), TA0 + s * (TA1 - TA0), p); k = p; }
                double b0 = Lerp(B0, TB0, k), b1 = Lerp(B1, TB1, k);
                if (edge == 2) { pts[2 * j] = new System.Windows.Point(pa, b0); pts[2 * j + 1] = new System.Windows.Point(pa, b1); }
                else if (edge == 1) { pts[2 * j] = new System.Windows.Point(-pa, b0); pts[2 * j + 1] = new System.Windows.Point(-pa, b1); }
                else { pts[2 * j] = new System.Windows.Point(b0, pa); pts[2 * j + 1] = new System.Windows.Point(b1, pa); }
            }
            return pts;
        }

        /// <summary>
        /// Efeito "Sugar": a janela é sugada pelo ícone. Sem a fase de dobra do gênio: a ponta perto do dock
        /// afina e corre primeiro, o resto vem atrás esticando, como um líquido entrando num canudo.
        /// </summary>
        static System.Windows.Point[] Suck(RECT F, RECT T, int edge, double p)
        {
            int R = GenieLayer.Rows;
            var pts = new System.Windows.Point[2 * (R + 1)];
            double A0, A1, B0, B1, TA0, TA1, TB0, TB1;
            if (edge == 2) { A0 = F.Left; A1 = F.Right; B0 = F.Top; B1 = F.Bottom; TA0 = T.Left; TA1 = T.Right; TB0 = T.Top; TB1 = T.Bottom; }
            else if (edge == 1) { A0 = -F.Right; A1 = -F.Left; B0 = F.Top; B1 = F.Bottom; TA0 = -T.Right; TA1 = -T.Left; TB0 = T.Top; TB1 = T.Bottom; }
            else { A0 = F.Top; A1 = F.Bottom; B0 = F.Left; B1 = F.Right; TA0 = T.Top; TA1 = T.Bottom; TB0 = T.Left; TB1 = T.Right; }
            for (int j = 0; j <= R; j++)
            {
                double s = (double)j / R;
                double m = Smooth(p * 1.9 - (1 - s) * 0.9);        // perto do dock (s=1) anda antes
                double pa = Lerp(A0 + s * (A1 - A0), TA0 + s * (TA1 - TA0), m);
                double k = Math.Pow(m, 0.55);                       // afina antes de chegar: o "funil" é curto e forte
                double b0 = Lerp(B0, TB0, k), b1 = Lerp(B1, TB1, k);
                if (edge == 2) { pts[2 * j] = new System.Windows.Point(pa, b0); pts[2 * j + 1] = new System.Windows.Point(pa, b1); }
                else if (edge == 1) { pts[2 * j] = new System.Windows.Point(-pa, b0); pts[2 * j + 1] = new System.Windows.Point(-pa, b1); }
                else { pts[2 * j] = new System.Windows.Point(b0, pa); pts[2 * j + 1] = new System.Windows.Point(b1, pa); }
            }
            return pts;
        }

        static double Clamp(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static double Smooth(double t) { t = Clamp(t); return t * t * (3 - 2 * t); }
        static double EaseInOut(double t) { t = Clamp(t); return t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2; }
        static double Lerp(double a, double b, double t) { return a + (b - a) * t; }

        // ── laço da animação numa thread própria, sincronizado com a tela (DwmFlush) ──
        // Não depende da thread da interface (que pode estar ocupada com o Dock subindo, menus etc.).
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmFlush();
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
        readonly object lk = new object();
        readonly System.Threading.AutoResetEvent wake = new System.Threading.AutoResetEvent(false);
        System.Threading.Thread loop;
        Dispatcher ui;

        void StartLoop()
        {
            if (loop != null) return;
            ui = Dispatcher.CurrentDispatcher;
            loop = new System.Threading.Thread(Loop) { IsBackground = true, Name = "Animação de janelas", Priority = System.Threading.ThreadPriority.AboveNormal };
            loop.Start();
        }

        void Loop()
        {
            while (true)
            {
                wake.WaitOne();
                double last = 0, worst = 0, cost = 0, span = 0; int frames = 0;
                var gaps = new System.Text.StringBuilder();
                int missed = 0;
                while (true)
                {
                    List<Anim> list;
                    lock (lk) { if (anims.Count == 0) break; list = anims.ToList(); }
                    double now = clock.Elapsed.TotalSeconds, c0 = clock.Elapsed.TotalMilliseconds;
                    if (last > 0) { worst = Math.Max(worst, (now - last) * 1000); span += now - last; frames++; if (debug) gaps.Append(((now - last) * 1000).ToString("0") + " ");
                        if (periodQpc > 0 && (now - last) * Stopwatch.Frequency > periodQpc * 1.6) missed++; }
                    last = now;
                    foreach (var a in list)
                    {
                        if (!a.Finished)
                        {
                            double t = (ShowTime(now) - a.Start) / a.Dur;   // posição no instante em que o quadro aparece na tela
                            Frame(a, a.Restore ? 1 - EaseInOut(t) : EaseInOut(t));
                            if (t >= 1)
                            {
                                a.Finished = true;
                                a.RemoveAt = now + (a.Restore ? 0.09 : 0.01);   // restaurar: a janela real entra antes das miniaturas saírem
                                if (a.Restore && a.Done != null) { var d = a.Done; ui.BeginInvoke(d); }
                            }
                        }
                        else if (now >= a.RemoveAt)
                        {
                            foreach (var th in a.Th) Native.DwmUnregisterThumbnail(th);
                            lock (lk) { anims.Remove(a); if (anims.Count == 0) ShowWindowAsync(ov, 0); }
                        }
                    }
                    cost += clock.Elapsed.TotalMilliseconds - c0;
                    if (DwmFlush() != 0) System.Threading.Thread.Sleep(8);   // espera o próximo quadro da tela
                }
                // ajuste automático para a próxima animação
                if (frames >= 8)
                {
                    double per = periodQpc > 0 ? (double)periodQpc / Stopwatch.Frequency * 1000 : 16.7;
                    double late = (double)missed / frames;
                    if (late > 0.15) stripBudget = Math.Max(MinStrips, (int)(stripBudget * 0.75));
                    else if (late < 0.04) stripBudget = Math.Min(MaxStrips, stripBudget + 4);
                    if (debug) Program.Log("fx: quadros atrasados " + (late * 100).ToString("0") + "% (tela " + per.ToString("0.0") + " ms) -> próximas faixas: " + stripBudget);
                }
                if (debug && frames > 0)
                    Program.Log(string.Format("fx: {0} quadros, média {1:0.0} fps, pior intervalo {2:0.0} ms, custo médio {3:0.00} ms/quadro",
                        frames, frames / Math.Max(0.001, span), worst, cost / frames) + " | intervalos: " + gaps);
            }
        }
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmGetCompositionTimingInfo(IntPtr h, IntPtr info);
        IntPtr timing;

        /// <summary>
        /// Momento (no relógio da animação) em que o quadro enviado agora vai aparecer: o próximo "vblank" do monitor.
        /// Calcular a animação para esse instante, e não para "agora", deixa o passo entre quadros sempre igual.
        /// </summary>
        double ShowTime(double now)
        {
            try
            {
                if (timing == IntPtr.Zero) timing = System.Runtime.InteropServices.Marshal.AllocHGlobal(292);
                System.Runtime.InteropServices.Marshal.WriteInt32(timing, 0, 292);
                if (DwmGetCompositionTimingInfo(IntPtr.Zero, timing) != 0) return now;
                long period = System.Runtime.InteropServices.Marshal.ReadInt64(timing, 12);
                long vblank = System.Runtime.InteropServices.Marshal.ReadInt64(timing, 28);
                long qpc = Stopwatch.GetTimestamp();
                if (period <= 0 || period > Stopwatch.Frequency / 20) return now;
                periodQpc = period;
                long next = vblank;
                if (next < qpc + period / 5) next += ((qpc + period / 5 - next) / period + 1) * period;
                return now + (double)(next - qpc) / Stopwatch.Frequency;
            }
            catch { return now; }
        }

        /// <summary>Calcula e aplica a posição de cada faixa para o progresso p (0 = janela, 1 = ícone).</summary>
        void Frame(Anim a, double p)
        {
            // coordenadas "a" = em direção ao dock, "b" = transversal
            double A0, A1, B0, B1, TA0, TA1, TB0, TB1;
            RECT F = a.Win, T = a.Icon;
            if (a.Edge == 2) { A0 = F.Left; A1 = F.Right; B0 = F.Top; B1 = F.Bottom; TA0 = T.Left; TA1 = T.Right; TB0 = T.Top; TB1 = T.Bottom; }
            else if (a.Edge == 1) { A0 = -F.Right; A1 = -F.Left; B0 = F.Top; B1 = F.Bottom; TA0 = -T.Right; TA1 = -T.Left; TB0 = T.Top; TB1 = T.Bottom; }
            else { A0 = F.Top; A1 = F.Bottom; B0 = F.Left; B1 = F.Right; TA0 = T.Top; TA1 = T.Bottom; TB0 = T.Left; TB1 = T.Right; }

            int n = a.Th.Count;
            if (n == 0) return;
            int sw = a.Size.cx, sh = a.Size.cy;
            int len = Math.Max(1, a.Edge == 0 ? sh : sw);

            if (!a.Genie)
            {
                double e = p;
                var d = new RECT
                {
                    Left = (int)Math.Round(Lerp(F.Left, T.Left, e)) - vx, Top = (int)Math.Round(Lerp(F.Top, T.Top, e)) - vy,
                    Right = (int)Math.Round(Lerp(F.Right, T.Right, e)) - vx, Bottom = (int)Math.Round(Lerp(F.Bottom, T.Bottom, e)) - vy
                };
                if (d.Right <= d.Left) d.Right = d.Left + 1;
                if (d.Bottom <= d.Top) d.Bottom = d.Top + 1;
                Push(a.Th[0], d, new RECT { Left = 0, Top = 0, Right = sw, Bottom = sh });
                return;
            }

            // forma do gênio como função contínua de s (0 = ponta longe do dock, 1 = ponta perto)
            double bend = Smooth(p / 0.55), move = Smooth((p - 0.18) / 0.82);
            double span = Math.Max(1, TA0 - A0);
            double latPx = (Math.Abs(TB0 - B0) + Math.Abs(TB1 - B1)) / 2;   // quanto as laterais andam de ponta a ponta
            const int S = 240;
            var sA = new double[S + 1]; var sK = new double[S + 1];
            for (int j = 0; j <= S; j++)
            {
                double sj = (double)j / S;
                double m = Clamp(move * 1.6 - (1 - sj) * 0.6);   // a parte perto do dock anda primeiro
                double pa = Lerp(A0 + sj * (A1 - A0), TA0 + sj * (TA1 - TA0), m);
                sA[j] = pa;
                sK[j] = Math.Max(bend * Smooth((pa - A0) / span), m);
            }
            // As faixas se concentram onde as laterais fazem curva: cada degrau lateral fica com ~1 px
            // e a borda sai lisa, com o mesmo número de miniaturas.
            var cum = new double[S + 1];
            for (int j = 1; j <= S; j++)
                cum[j] = cum[j - 1] + Math.Abs(sA[j] - sA[j - 1]) * 0.35 + Math.Abs(sK[j] - sK[j - 1]) * latPx + 0.02;
            var rows = new int[n + 1];
            rows[0] = 0; rows[n] = len;
            int q = 0;
            for (int i = 1; i < n; i++)
            {
                double target = cum[S] * i / n;
                while (q < S - 1 && cum[q + 1] < target) q++;
                double f = (target - cum[q]) / Math.Max(1e-9, cum[q + 1] - cum[q]);
                rows[i] = (int)Math.Round((q + f) / S * len);
            }
            for (int i = 1; i <= n; i++) if (rows[i] <= rows[i - 1]) rows[i] = Math.Min(len, rows[i - 1] + 1);
            for (int i = n - 1; i >= 0; i--) if (rows[i] >= rows[i + 1]) rows[i] = Math.Max(0, rows[i + 1] - 1);

            Func<double, double> posAt = s => { double x = Clamp(s) * S; int j = Math.Min(S - 1, (int)x); return Lerp(sA[j], sA[j + 1], x - j); };
            Func<double, double> kAt = s => { double x = Clamp(s) * S; int j = Math.Min(S - 1, (int)x); return Lerp(sK[j], sK[j + 1], x - j); };
            var edge = new int[n + 1];   // cada limite arredondado uma vez só: faixas vizinhas encostam sem fresta nem sobra
            for (int j = 0; j <= n; j++) edge[j] = (int)Math.Round(posAt((double)rows[j] / len));
            for (int i = 0; i < n; i++)
            {
                double k = kAt((rows[i] + rows[i + 1]) / 2.0 / len);
                int ia0 = edge[i], ia1 = edge[i + 1];
                if (ia1 <= ia0) ia1 = ia0 + 1;
                int ib0 = (int)Math.Round(Lerp(B0, TB0, k)), ib1 = (int)Math.Round(Lerp(B1, TB1, k));
                if (ib1 <= ib0) ib1 = ib0 + 1;

                RECT dest, src;
                if (a.Edge == 2) { dest = new RECT { Left = ia0, Top = ib0, Right = ia1, Bottom = ib1 }; src = new RECT { Left = rows[i], Right = rows[i + 1], Top = 0, Bottom = sh }; }
                else if (a.Edge == 1) { dest = new RECT { Left = -ia1, Top = ib0, Right = -ia0, Bottom = ib1 }; src = new RECT { Left = sw - rows[i + 1], Right = sw - rows[i], Top = 0, Bottom = sh }; }
                else { dest = new RECT { Left = ib0, Top = ia0, Right = ib1, Bottom = ia1 }; src = new RECT { Left = 0, Right = sw, Top = rows[i], Bottom = rows[i + 1] }; }
                dest.Left -= vx; dest.Right -= vx; dest.Top -= vy; dest.Bottom -= vy;
                Push(a.Th[i], dest, src);
            }
        }

        static void Push(IntPtr th, RECT dest, RECT src)
        {
            var props = new Native.DWM_THUMBNAIL_PROPERTIES
            {
                dwFlags = 0x1 | 0x2 | 0x4 | 0x8 | 0x10,
                rcDestination = dest, rcSource = src, opacity = 255, fVisible = true, fSourceClientAreaOnly = false
            };
            Native.DwmUpdateThumbnailProperties(th, ref props);
        }

        static RECT Rc(double l, double t, double r, double b)
        {
            return new RECT { Left = (int)Math.Round(l), Top = (int)Math.Round(t), Right = (int)Math.Round(r), Bottom = (int)Math.Round(b) };
        }
    }
}
