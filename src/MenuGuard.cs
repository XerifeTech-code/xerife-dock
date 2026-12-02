using System;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace XerifeDock
{
    /// <summary>
    /// Menus abertos a partir de janelas que não recebem foco (dock/barra) não percebem cliques fora deles.
    /// Este vigia fecha o menu ao clicar fora, ao apertar Esc ou quando outro app vem para a frente.
    /// </summary>
    public static class MenuGuard
    {
        public static DateTime LastAutoClose = DateTime.MinValue;

        public static void Attach(ContextMenu cm)
        {
            IntPtr fgAtOpen = Native.GetForegroundWindow();
            bool armed = false;  // espera soltar o botão usado para abrir o menu
            var t = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(40) };
            t.Tick += delegate
            {
                if (!cm.IsOpen) { t.Stop(); return; }
                bool left = (Native.GetAsyncKeyState(0x01) & 0x8000) != 0;
                bool right = (Native.GetAsyncKeyState(0x02) & 0x8000) != 0;
                bool esc = (Native.GetAsyncKeyState(0x1B) & 0x8000) != 0;
                if (!left && !right) armed = true;
                bool close = esc;
                if (armed && (left || right) && !CursorOver(cm)) close = true;
                IntPtr fg = Native.GetForegroundWindow();
                if (fg != fgAtOpen && !IsOwn(fg)) close = true;
                if (close)
                {
                    t.Stop();
                    LastAutoClose = DateTime.Now;
                    cm.IsOpen = false;
                }
            };
            cm.Opened += delegate { t.Start(); };
            cm.Closed += delegate { t.Stop(); };
        }

        static bool CursorOver(ContextMenu cm)
        {
            var src = PresentationSourceOf(cm);
            if (src == IntPtr.Zero) return true;
            RECT r; POINT p;
            if (!Native.GetWindowRect(src, out r) || !Native.GetCursorPos(out p)) return true;
            return p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom;
        }

        static IntPtr PresentationSourceOf(ContextMenu cm)
        {
            var s = System.Windows.PresentationSource.FromVisual(cm) as HwndSource;
            return s == null ? IntPtr.Zero : s.Handle;
        }

        static readonly uint ownPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        static bool IsOwn(IntPtr h)
        {
            if (h == IntPtr.Zero) return true;
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            return pid == ownPid;
        }
    }
}
