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

        const int Strips = 28;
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
            if ((ex & Native.WS_EX_TOOLWINDOW) != 0 || Native.GetWindowTextLength(hwnd) == 0) return;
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
            bool genie = Mode() == "genio";
            var a = new Anim { Src = src, Win = win, Icon = icon, Restore = restore, Done = done, Edge = Edge(), Genie = genie, Start = clock.Elapsed.TotalSeconds, Dur = restore ? 0.46 : 0.52 };
            int n = genie ? Strips : 1;
            for (int i = 0; i < n; i++)
            {
                IntPtr th;
                if (Native.DwmRegisterThumbnail(ov, src, out th) != 0) break;
                a.Th.Add(th);
            }
            if (a.Th.Count == n) Native.DwmQueryThumbnailSourceSize(a.Th[0], out a.Size);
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
                while (true)
                {
                    List<Anim> list;
                    lock (lk) { if (anims.Count == 0) break; list = anims.ToList(); }
                    double now = clock.Elapsed.TotalSeconds, c0 = clock.Elapsed.TotalMilliseconds;
                    if (last > 0) { worst = Math.Max(worst, (now - last) * 1000); span += now - last; frames++; }
                    last = now;
                    foreach (var a in list)
                    {
                        if (!a.Finished)
                        {
                            double t = (now - a.Start) / a.Dur;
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
                if (debug && frames > 0)
                    Program.Log(string.Format("fx: {0} quadros, média {1:0.0} fps, pior intervalo {2:0.0} ms, custo médio {3:0.00} ms/quadro",
                        frames, frames / Math.Max(0.001, span), worst, cost / frames));
            }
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
            double bend = Smooth(p / 0.55), move = Smooth((p - 0.18) / 0.82);
            double span = Math.Max(1, TA0 - A0);
            // bordas compartilhadas entre faixas vizinhas: nenhuma fresta entre elas
            var edgeA = new double[n + 1];
            var edgeM = new double[n + 1];
            for (int j = 0; j <= n; j++)
            {
                double sj = (double)j / n;
                double m = Clamp(move * 1.6 - (1 - sj) * 0.6);           // a parte perto do dock anda primeiro
                edgeM[j] = m;
                edgeA[j] = Lerp(A0 + sj * (A1 - A0), TA0 + sj * (TA1 - TA0), m);
            }
            for (int i = 0; i < n; i++)
            {
                double s0 = (double)i / n, s1 = (double)(i + 1) / n;
                double na0, na1, nb0, nb1;
                if (a.Genie)
                {
                    na0 = edgeA[i]; na1 = edgeA[i + 1];
                    double m = (edgeM[i] + edgeM[i + 1]) / 2;
                    double f = Smooth(((na0 + na1) / 2 - A0) / span);
                    double k = Math.Max(bend * f, m);
                    nb0 = Lerp(B0, TB0, k); nb1 = Lerp(B1, TB1, k);
                }
                else
                {
                    double e = p;
                    na0 = Lerp(A0, TA0, e); na1 = Lerp(A1, TA1, e); nb0 = Lerp(B0, TB0, e); nb1 = Lerp(B1, TB1, e);
                }
                if (na1 - na0 < 1) na1 = na0 + 1;
                if (nb1 - nb0 < 1) nb1 = nb0 + 1;
                na1 += 1;   // 1 px de sobra para não aparecer fresta entre faixas

                RECT dest;
                if (a.Edge == 2) dest = Rc(na0, nb0, na1, nb1);
                else if (a.Edge == 1) dest = Rc(-na1, nb0, -na0, nb1);
                else dest = Rc(nb0, na0, nb1, na1);
                dest.Left -= vx; dest.Right -= vx; dest.Top -= vy; dest.Bottom -= vy;

                RECT src;
                int sw = a.Size.cx, sh = a.Size.cy;
                if (!a.Genie) src = new RECT { Left = 0, Top = 0, Right = sw, Bottom = sh };
                else if (a.Edge == 2) src = new RECT { Left = (int)(s0 * sw), Right = (int)Math.Ceiling(s1 * sw), Top = 0, Bottom = sh };
                else if (a.Edge == 1) src = new RECT { Left = (int)(sw - s1 * sw), Right = (int)Math.Ceiling(sw - s0 * sw), Top = 0, Bottom = sh };
                else src = new RECT { Left = 0, Right = sw, Top = (int)(s0 * sh), Bottom = (int)Math.Ceiling(s1 * sh) };

                var props = new Native.DWM_THUMBNAIL_PROPERTIES
                {
                    dwFlags = 0x1 | 0x2 | 0x4 | 0x8 | 0x10,
                    rcDestination = dest, rcSource = src, opacity = 255, fVisible = true, fSourceClientAreaOnly = false
                };
                Native.DwmUpdateThumbnailProperties(a.Th[i], ref props);
            }
        }

        static RECT Rc(double l, double t, double r, double b)
        {
            return new RECT { Left = (int)Math.Round(l), Top = (int)Math.Round(t), Right = (int)Math.Round(r), Bottom = (int)Math.Round(b) };
        }
    }
}
