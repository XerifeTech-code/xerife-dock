using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>
    /// Desenha o efeito "gênio" como uma malha 3D lisa (placa de vídeo, com antisserrilhado), a partir de uma
    /// foto da janela. Ao contrário das faixas de miniatura do Windows, as laterais saem curvas e sem degraus,
    /// e o custo é o mesmo em qualquer tamanho de janela. Roda numa thread própria, no ritmo da tela.
    /// </summary>
    public class GenieLayer
    {
        public const int Rows = 96;
        Dispatcher disp;
        Window win;
        MeshGeometry3D mesh;
        DiffuseMaterial mat;
        int vx, vy, vw, vh;
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

        // animação atual (só uma por vez; outra que chegue no meio usa as faixas)
        public bool Busy { get; private set; }
        Func<double, Point[]> shape;   // progresso 0..1 → contorno (2 pontos por linha)
        double start, dur;
        bool restore;
        Action firstFrame, done;
        bool shownFirst, finished;
        double removeAt;
        int frames, late;
        double lastT;

        public void Start(int x, int y, int w, int h)
        {
            vx = x; vy = y; vw = w; vh = h;
            var ready = new ManualResetEvent(false);
            var th = new Thread(() =>
            {
                double k = SystemParameters.VirtualScreenWidth / vw;
                win = new Window
                {
                    WindowStyle = WindowStyle.None, AllowsTransparency = false, ResizeMode = ResizeMode.NoResize,
                    ShowInTaskbar = false, Topmost = true, ShowActivated = false, Background = Brushes.Transparent,
                    Left = vx * k, Top = vy * k, Width = vw * k, Height = vh * k, Title = "Xerife Dock (gênio)", IsHitTestVisible = false
                };
                System.Windows.Shell.WindowChrome.SetWindowChrome(win, new System.Windows.Shell.WindowChrome
                { CaptionHeight = 0, GlassFrameThickness = new Thickness(-1), ResizeBorderThickness = new Thickness(0), CornerRadius = new CornerRadius(0) });
                win.SourceInitialized += delegate
                {
                    IntPtr hw = new WindowInteropHelper(win).Handle;
                    var src = HwndSource.FromHwnd(hw);
                    if (src != null) src.CompositionTarget.BackgroundColor = Colors.Transparent;
                    Native.AddExStyle(hw, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | 0x20 /*TRANSPARENT*/);
                    Native.SetWindowLong(hw, -16, Native.GetWindowLong(hw, -16) & ~0x80000);
                    int noAnim = 1; Native.DwmSetWindowAttribute(hw, 3, ref noAnim, 4);
                    int corner = 1; Native.DwmSetWindowAttribute(hw, 33, ref corner, 4);
                    int noBorder = unchecked((int)0xFFFFFFFE); Native.DwmSetWindowAttribute(hw, 34, ref noBorder, 4);
                };
                mesh = new MeshGeometry3D();
                var tex = new PointCollection(); var idx = new System.Windows.Media.Int32Collection();
                for (int j = 0; j <= Rows; j++)
                {
                    double v = (double)j / Rows;
                    tex.Add(new Point(0, v)); tex.Add(new Point(1, v));
                    if (j < Rows) { int a = j * 2; idx.Add(a); idx.Add(a + 2); idx.Add(a + 1); idx.Add(a + 1); idx.Add(a + 2); idx.Add(a + 3); }
                }
                mesh.TextureCoordinates = tex; mesh.TriangleIndices = idx;
                mat = new DiffuseMaterial();
                var model = new GeometryModel3D(mesh, mat) { BackMaterial = mat };
                var group = new Model3DGroup();
                group.Children.Add(new AmbientLight(Colors.White));
                group.Children.Add(model);
                // câmera ortográfica: 1 unidade = 1 pixel da tela, y para baixo
                var cam = new OrthographicCamera(new Point3D(vw / 2.0, vh / 2.0, -10), new Vector3D(0, 0, 1), new Vector3D(0, -1, 0), vw);
                var vp = new System.Windows.Controls.Viewport3D { Camera = cam, IsHitTestVisible = false };
                vp.Children.Add(new ModelVisual3D { Content = group });
                win.Content = vp;
                win.Show();
                win.Hide();
                disp = Dispatcher.CurrentDispatcher;
                ready.Set();
                Dispatcher.Run();
            });
            th.SetApartmentState(ApartmentState.STA);
            th.IsBackground = true;
            th.Name = "Gênio";
            th.Priority = ThreadPriority.AboveNormal;
            th.Start();
            ready.WaitOne(5000);
        }

        /// <summary>
        /// Toca a animação. "shapeAt(p)" devolve, para cada uma das Rows+1 linhas da imagem, o ponto esquerdo e o
        /// direito (ou de cima/baixo, conforme o lado do dock) na tela. p vai de 0 (janela) a 1 (ícone).
        /// </summary>
        public bool Play(BitmapSource img, bool horizontalTexture, bool flipTexture, Func<double, Point[]> shapeAt,
                         double seconds, bool isRestore, Action onFirstFrame, Action onDone)
        {
            if (disp == null || Busy) return false;
            Busy = true;
            disp.BeginInvoke(new Action(() =>
            {
                // textura: as linhas da malha correm de cima para baixo (dock embaixo) ou da esquerda para a direita (dock ao lado)
                var tex = new PointCollection(mesh.TextureCoordinates.Count);
                for (int j = 0; j <= Rows; j++)
                {
                    double s = (double)j / Rows; if (flipTexture) s = 1 - s;
                    if (horizontalTexture) { tex.Add(new Point(s, 0)); tex.Add(new Point(s, 1)); }
                    else { tex.Add(new Point(0, s)); tex.Add(new Point(1, s)); }
                }
                mesh.TextureCoordinates = tex;
                var brush = new ImageBrush(img) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1), Stretch = Stretch.Fill };
                RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
                brush.Freeze();
                mat.Brush = brush;
                shape = shapeAt; dur = seconds; restore = isRestore; firstFrame = onFirstFrame; done = onDone;
                shownFirst = false; finished = false; frames = 0; late = 0; lastT = 0;
                Apply(isRestore ? 1 : 0);
                win.Show();
                start = clock.Elapsed.TotalSeconds;
                CompositionTarget.Rendering += OnRender;
            }));
            return true;
        }

        void Apply(double p)
        {
            var pts = shape(p);
            var pos = new Point3DCollection(pts.Length);
            foreach (var q in pts) pos.Add(new Point3D(q.X - vx, q.Y - vy, 0));
            mesh.Positions = pos;
        }

        static double EaseInOut(double t) { t = t < 0 ? 0 : t > 1 ? 1 : t; return t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2; }

        void OnRender(object sender, EventArgs e)
        {
            double now = clock.Elapsed.TotalSeconds;
            if (!shownFirst)
            {
                // o primeiro quadro já está na tela: agora a camada de miniaturas pode sair
                shownFirst = true;
                start = now;
                if (firstFrame != null) firstFrame();
                return;
            }
            if (lastT > 0) { frames++; if (now - lastT > 0.026) late++; }
            lastT = now;
            if (!finished)
            {
                double t = (now - start) / dur;
                double ez = EaseInOut(t);
                Apply(restore ? 1 - ez : ez);
                if (t >= 1)
                {
                    finished = true;
                    removeAt = now + (restore ? 0.09 : 0.0);
                    if (restore && done != null) done();
                }
            }
            else if (now >= removeAt)
            {
                CompositionTarget.Rendering -= OnRender;
                win.Hide();
                mat.Brush = null;
                if (!restore && done != null) done();
                if (Environment.GetEnvironmentVariable("XDOCK_DEBUG") == "1")
                    Program.Log("fx: gênio " + frames + " quadros, " + late + " atrasados");
                Busy = false;
            }
        }

        // ── foto da janela (pega da tela, com a miniatura do Windows no lugar dela) ──
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int rop);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);

        /// <summary>Copia um retângulo da tela. Com "cornerPx" &gt; 0, apaga os cantos (janelas arredondadas do Windows 11).</summary>
        public static BitmapSource Capture(RECT r, int cornerPx)
        {
            int w = r.Right - r.Left, h = r.Bottom - r.Top;
            if (w < 8 || h < 8 || w > 16384 || h > 16384) return null;
            IntPtr sdc = GetDC(IntPtr.Zero), mdc = CreateCompatibleDC(sdc), bmp = CreateCompatibleBitmap(sdc, w, h);
            try
            {
                IntPtr old = SelectObject(mdc, bmp);
                bool ok = BitBlt(mdc, 0, 0, w, h, sdc, r.Left, r.Top, 0x00CC0020 /*SRCCOPY*/);
                SelectObject(mdc, old);
                if (!ok) return null;
                var src = Imaging.CreateBitmapSourceFromHBitmap(bmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                int stride = w * 4;
                var px = new byte[stride * h];
                new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0).CopyPixels(px, stride, 0);
                for (int i = 3; i < px.Length; i += 4) px[i] = 255;
                if (cornerPx > 1) ClearCorners(px, w, h, Math.Min(cornerPx, Math.Min(w, h) / 2));
                var outBmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, stride);
                outBmp.Freeze();
                return outBmp;
            }
            catch { return null; }
            finally { DeleteObject(bmp); DeleteDC(mdc); ReleaseDC(IntPtr.Zero, sdc); }
        }

        static void ClearCorners(byte[] px, int w, int h, int rad)
        {
            for (int y = 0; y < rad; y++)
                for (int x = 0; x < rad; x++)
                {
                    double dx = rad - x - 0.5, dy = rad - y - 0.5, d = Math.Sqrt(dx * dx + dy * dy);
                    double cover = Math.Max(0, Math.Min(1, rad - d + 0.5));
                    if (cover >= 1) continue;
                    byte a = (byte)(255 * cover);
                    SetA(px, w, x, y, a); SetA(px, w, w - 1 - x, y, a); SetA(px, w, x, h - 1 - y, a); SetA(px, w, w - 1 - x, h - 1 - y, a);
                }
        }
        static void SetA(byte[] px, int w, int x, int y, byte a)
        {
            int i = (y * w + x) * 4;
            // pré-multiplicado não: Bgra32 é alfa direto
            px[i + 3] = a;
        }
    }
}
