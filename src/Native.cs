using System;
using System.Runtime.InteropServices;
using System.Text;

namespace XerifeDock
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct SIZE { public int cx, cy; public SIZE(int x, int y) { cx = x; cy = y; } }

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAP
    {
        public int bmType, bmWidth, bmHeight, bmWidthBytes;
        public ushort bmPlanes, bmBitsPixel;
        public IntPtr bmBits;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFOHEADER
    {
        public uint biSize; public int biWidth, biHeight; public ushort biPlanes, biBitCount;
        public uint biCompression, biSizeImage; public int biXPelsPerMeter, biYPelsPerMeter;
        public uint biClrUsed, biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DIBSECTION
    {
        public BITMAP dsBm; public BITMAPINFOHEADER dsBmih;
        public uint bf0, bf1, bf2; public IntPtr dshSection; public uint dsOffset;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PROPERTYKEY { public Guid fmtid; public uint pid; public PROPERTYKEY(Guid g, uint p) { fmtid = g; pid = p; } }

    [StructLayout(LayoutKind.Sequential)]
    public struct PROPVARIANT { public ushort vt, r1, r2, r3; public IntPtr p, p2; }

    [StructLayout(LayoutKind.Sequential)]
    public struct AccentPolicy { public int AccentState, AccentFlags; public uint GradientColor; public int AnimationId; }

    [StructLayout(LayoutKind.Sequential)]
    public struct WindowCompositionAttribData { public int Attribute; public IntPtr Data; public int SizeOfData; }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint c);
        [PreserveSig] int GetAt(uint i, out PROPERTYKEY k);
        [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
        [PreserveSig] int SetValue(ref PROPERTYKEY k, ref PROPVARIANT v);
        [PreserveSig] int Commit();
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr phbm);
    }

    public static class Native
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, WS_EX_APPWINDOW = 0x40000;
        public const uint GW_OWNER = 4;
        public const int SW_HIDE = 0, SW_SHOW = 5, SW_MINIMIZE = 6, SW_RESTORE = 9;
        public const uint WM_CLOSE = 0x10;
        public const uint SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_NOOWNERZORDER = 0x200;

        public delegate bool EnumWindowsProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr l);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int idx);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int idx, int v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr h, bool altTab);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] public static extern int SetWindowCompositionAttribute(IntPtr h, ref WindowCompositionAttribData d);
        [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint action, uint param, ref RECT r, uint winIni);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
        [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFO mi);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int w, int h);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll", EntryPoint = "GetObjectW")] public static extern int GetObjectDib(IntPtr h, int size, out DIBSECTION ds);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);
        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] public static extern int DwmGetWindowAttributeRect(IntPtr h, int attr, out RECT r, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
        [StructLayout(LayoutKind.Sequential)] public struct MARGINS { public int L, R, T, B; }
        [DllImport("dwmapi.dll")] public static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref MARGINS m);

        /// <summary>Vidro acrílico nativo do Windows 11 + cantos arredondados + modo escuro (janela comum, acelerada pela GPU).</summary>
        public static void NativeAcrylic(IntPtr h, bool dark)
        {
            int on = dark ? 1 : 0; DwmSetWindowAttribute(h, 20, ref on, 4);        // modo escuro
            int corner = 2; DwmSetWindowAttribute(h, 33, ref corner, 4);           // cantos arredondados
            var m = new MARGINS { L = -1, R = -1, T = -1, B = -1 }; DwmExtendFrameIntoClientArea(h, ref m);
            int bd = 3; DwmSetWindowAttribute(h, 38, ref bd, 4);                    // acrílico
        }
        [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);
        [DllImport("shell32.dll")] public static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory f);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBin(IntPtr hwnd, string root, uint flags);
        [DllImport("ole32.dll")] public static extern int PropVariantClear(ref PROPVARIANT pv);

        // ── monitores ──
        delegate bool MonitorEnumProc(IntPtr mon, IntPtr hdc, ref RECT r, IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc cb, IntPtr data);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);

        /// <summary>Todos os monitores, com o principal primeiro.</summary>
        public static System.Collections.Generic.List<MONITORINFO> Monitors()
        {
            var l = new System.Collections.Generic.List<MONITORINFO>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate (IntPtr m, IntPtr hdc, ref RECT r, IntPtr d)
            {
                var mi = new MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                if (GetMonitorInfo(m, ref mi)) { if ((mi.dwFlags & 1) != 0) l.Insert(0, mi); else l.Add(mi); }
                return true;
            }, IntPtr.Zero);
            return l;
        }

        public static MONITORINFO MonitorOf(IntPtr h)
        {
            var mi = new MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            GetMonitorInfo(MonitorFromWindow(h, 2), ref mi);
            return mi;
        }

        // ── miniaturas ao vivo (DWM) ──
        [StructLayout(LayoutKind.Sequential)]
        public struct DWM_THUMBNAIL_PROPERTIES
        {
            public uint dwFlags; public RECT rcDestination; public RECT rcSource; public byte opacity;
            [MarshalAs(UnmanagedType.Bool)] public bool fVisible;
            [MarshalAs(UnmanagedType.Bool)] public bool fSourceClientAreaOnly;
        }
        [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
        [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr thumb);
        [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DWM_THUMBNAIL_PROPERTIES p);
        [DllImport("dwmapi.dll")] public static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out SIZE size);

        // ── eventos de janela (minimizar/restaurar) ──
        public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc cb, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hook);

        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPLACEMENT { public int length, flags, showCmd; public POINT ptMin, ptMax; public RECT rcNormal; }
        [DllImport("user32.dll")] public static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);

        /// <summary>Retângulo "normal" (não minimizado) da janela, em coordenadas de tela.</summary>
        public static RECT RestoredRect(IntPtr h)
        {
            var wp = new WINDOWPLACEMENT(); wp.length = Marshal.SizeOf(wp);
            GetWindowPlacement(h, ref wp);
            var mi = MonitorOf(h);
            if ((wp.flags & 2) != 0 || (wp.showCmd == 3)) return mi.rcWork;      // volta maximizada
            int ex = GetWindowLong(h, GWL_EXSTYLE);
            var r = wp.rcNormal;
            if ((ex & WS_EX_TOOLWINDOW) == 0)
            {
                int dx = mi.rcWork.Left - mi.rcMonitor.Left, dy = mi.rcWork.Top - mi.rcMonitor.Top;
                r.Left += dx; r.Right += dx; r.Top += dy; r.Bottom += dy;
            }
            return r;
        }

        // ── janela "sobreposição" transparente (cor-chave preta) ──
        [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        [DllImport("user32.dll", EntryPoint = "SetClassLongPtrW")] public static extern IntPtr SetClassLongPtr(IntPtr h, int idx, IntPtr v);
        [DllImport("gdi32.dll")] public static extern IntPtr GetStockObject(int i);
        [DllImport("user32.dll")] public static extern bool InvalidateRect(IntPtr h, IntPtr r, bool erase);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);

        // ── teclas de atalho globais ──
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);

        // ── avisos de apps (janela piscando) ──
        [DllImport("user32.dll")] public static extern bool RegisterShellHookWindow(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);

        // ── pastas do sistema / lixeira ──
        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
        public static string KnownFolder(string guid)
        {
            IntPtr p; Guid g = new Guid(guid);
            if (SHGetKnownFolderPath(ref g, 0, IntPtr.Zero, out p) != 0) return null;
            string s = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); return s;
        }
        public const string FolderDownloads = "374DE290-123F-4565-9164-39C4925E467B", FolderDocuments = "FDD39AD0-238F-46AF-ADB4-6C85480369C7";

        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct SHQUERYRBINFO { public int cbSize; public long i64Size, i64NumItems; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, ref SHQUERYRBINFO info);
        public static bool RecycleBinHasItems()
        {
            var q = new SHQUERYRBINFO(); q.cbSize = Marshal.SizeOf(q);
            return SHQueryRecycleBin(null, ref q) == 0 && q.i64NumItems > 0;
        }

        // ── animação de minimizar do Windows ──
        [StructLayout(LayoutKind.Sequential)] struct ANIMATIONINFO { public int cbSize, iMinAnimate; }
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfo")] static extern bool SpiAnim(uint a, uint p, ref ANIMATIONINFO ai, uint w);
        public static bool GetMinimizeAnimation()
        {
            var ai = new ANIMATIONINFO(); ai.cbSize = Marshal.SizeOf(ai);
            SpiAnim(0x48, (uint)ai.cbSize, ref ai, 0); return ai.iMinAnimate != 0;
        }
        /// <summary>Só para esta sessão (não grava no perfil): volta sozinho no próximo login.</summary>
        public static void SetMinimizeAnimation(bool on)
        {
            var ai = new ANIMATIONINFO(); ai.cbSize = Marshal.SizeOf(ai); ai.iMinAnimate = on ? 1 : 0;
            SpiAnim(0x49, (uint)ai.cbSize, ref ai, 2);
        }

        public static string ClassOf(IntPtr h)
        {
            var sb = new StringBuilder(256); GetClassName(h, sb, 256); return sb.ToString();
        }

        public static string TitleOf(IntPtr h)
        {
            int n = GetWindowTextLength(h); if (n <= 0) return "";
            var sb = new StringBuilder(n + 2); GetWindowText(h, sb, n + 2); return sb.ToString();
        }

        public static void AddExStyle(IntPtr h, int flags)
        {
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | flags);
        }

        public static void EnableBlur(IntPtr h)
        {
            var accent = new AccentPolicy { AccentState = 3 }; // ACCENT_ENABLE_BLURBEHIND
            int size = Marshal.SizeOf(accent);
            IntPtr p = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(accent, p, false);
                var d = new WindowCompositionAttribData { Attribute = 19, Data = p, SizeOfData = size };
                SetWindowCompositionAttribute(h, ref d);
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        /// <summary>Desliga o desfoque ligado por EnableBlur (a janela volta a ser só o que o WPF desenha).</summary>
        public static void DisableBlur(IntPtr h)
        {
            var accent = new AccentPolicy { AccentState = 0 };
            int size = Marshal.SizeOf(accent);
            IntPtr p = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(accent, p, false);
                var d = new WindowCompositionAttribData { Attribute = 19, Data = p, SizeOfData = size };
                SetWindowCompositionAttribute(h, ref d);
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        // ── arquivos para a Lixeira ──
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd; public uint wFunc; public string pFrom, pTo; public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted; public IntPtr hNameMappings; public string lpszProgressTitle;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
        [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);

        /// <summary>Copia arquivos/pastas para uma pasta, com a janela de progresso do Windows.</summary>
        public static bool CopyTo(string[] paths, string folder)
        {
            var op = new SHFILEOPSTRUCT { wFunc = 2 /*FO_COPY*/, pFrom = string.Join("\0", paths) + "\0\0", pTo = folder + "\0\0", fFlags = 0x40 | 0x8 /*ALLOWUNDO|RENAMEONCOLLISION*/ };
            return SHFileOperation(ref op) == 0;
        }

        /// <summary>Move arquivos/pastas para a Lixeira (dá para desfazer).</summary>
        public static bool Recycle(string[] paths)
        {
            var op = new SHFILEOPSTRUCT { wFunc = 3 /*FO_DELETE*/, pFrom = string.Join("\0", paths) + "\0\0", fFlags = 0x40 | 0x10 | 0x400 /*ALLOWUNDO|NOCONFIRMATION|NOERRORUI*/ };
            return SHFileOperation(ref op) == 0 && !op.fAnyOperationsAborted;
        }

        // ── área de transferência / memória ──
        [DllImport("user32.dll")] public static extern bool AddClipboardFormatListener(IntPtr h);
        [DllImport("user32.dll")] public static extern bool RemoveClipboardFormatListener(IntPtr h);
        [DllImport("psapi.dll")] public static extern bool EmptyWorkingSet(IntPtr process);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromRect(ref RECT r, uint flags);
        [StructLayout(LayoutKind.Sequential)] public struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }

        [StructLayout(LayoutKind.Sequential)]
        struct DWM_BLURBEHIND { public uint dwFlags; [MarshalAs(UnmanagedType.Bool)] public bool fEnable; public IntPtr hRgnBlur; [MarshalAs(UnmanagedType.Bool)] public bool fTransition; }
        [DllImport("dwmapi.dll")] static extern int DwmEnableBlurBehindWindow(IntPtr h, ref DWM_BLURBEHIND b);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);

        /// <summary>Janela comum com fundo 100% transparente: "desfoque" ligado numa região vazia (o preto vira nada).</summary>
        public static void EnableClear(IntPtr h)
        {
            var bb = new DWM_BLURBEHIND { dwFlags = 1 | 2, fEnable = true, hRgnBlur = CreateRectRgn(0, 0, -1, -1) };
            DwmEnableBlurBehindWindow(h, ref bb);
        }

        public static void EnableClearAccent(IntPtr h)
        {
            var accent = new AccentPolicy { AccentState = 2, AccentFlags = 2, GradientColor = 0x00000000 }; // TRANSPARENTGRADIENT
            int size = Marshal.SizeOf(accent);
            IntPtr p = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(accent, p, false);
                var d = new WindowCompositionAttribData { Attribute = 19, Data = p, SizeOfData = size };
                SetWindowCompositionAttribute(h, ref d);
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        public static void PressWinKey()
        {
            keybd_event(0x5B, 0, 0, UIntPtr.Zero);
            keybd_event(0x5B, 0, 2, UIntPtr.Zero);
        }

        /// <summary>Windows 11 (build 22000+)? No Windows 10 não há acrílico/Mica nativos: os painéis usam fundo sólido.</summary>
        public static readonly bool IsWin11 = ReadBuild() >= 22000;
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);

        /// <summary>"Efeitos de transparência" do Windows ligados? Desligados, o desfoque vira um bloco sólido.</summary>
        public static bool TransparencyOn()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                { object v = k == null ? null : k.GetValue("EnableTransparency"); return !(v is int) || (int)v != 0; }
            }
            catch { return true; }
        }
        static int ReadBuild()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                { int b; return k != null && int.TryParse(k.GetValue("CurrentBuildNumber") as string, out b) ? b : 0; }
            }
            catch { return 0; }
        }

        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);

        /// <summary>Traz uma janela NOSSA para a frente com foco do teclado, mesmo sem clique recente.</summary>
        public static void ForceForeground(IntPtr h)
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == h) return;
            uint pid; uint fgThread = GetWindowThreadProcessId(fg, out pid), me = GetCurrentThreadId();
            bool attached = fgThread != 0 && fgThread != me && AttachThreadInput(me, fgThread, true);
            try { BringWindowToTop(h); SetForegroundWindow(h); }
            finally { if (attached) AttachThreadInput(me, fgThread, false); }
        }

        public static void BringToFront(IntPtr h)
        {
            if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
            SetForegroundWindow(h);
            if (GetForegroundWindow() != h) SwitchToThisWindow(h, true);
        }

        /// <summary>Pixels de tela por unidade do WPF (1,0 = 100%; 1,5 = 150%…).</summary>
        public static double DpiScale()
        {
            RECT w; var p = PrimaryMonitor(out w);
            return Math.Max(0.5, (p.Right - p.Left) / System.Windows.SystemParameters.PrimaryScreenWidth);
        }

        public static RECT PrimaryMonitor(out RECT work)
        {
            var mi = new MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            GetMonitorInfo(MonitorFromPoint(new POINT(), 1), ref mi);
            work = mi.rcWork; return mi.rcMonitor;
        }
    }
}
