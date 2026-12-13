using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace XerifeDock
{
    /// <summary>
    /// Gestos de três dedos no touchpad de precisão, como no Mac: ↑ Mission Control, ↓ janelas do app,
    /// ← → troca de Mesa. Lê os dedos direto do touchpad (Raw Input, HID "Digitizer/Touch Pad"), sem driver extra.
    /// O Windows continua fazendo os gestos dele: em Ajustes, a pessoa põe os de três dedos do Windows em "Nada".
    /// </summary>
    public static class TouchpadGestures
    {
        [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICE { public ushort UsagePage, Usage; public uint Flags; public IntPtr Target; }
        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint size);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr data, ref uint size, uint headerSize);
        [DllImport("user32.dll")] static extern uint GetRawInputDeviceInfo(IntPtr dev, uint cmd, IntPtr data, ref uint size);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr pp, IntPtr caps);
        [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int type, IntPtr caps, ref ushort len, IntPtr pp);
        [DllImport("hid.dll")] static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint value, IntPtr pp, IntPtr report, uint len);
        [DllImport("hid.dll")] static extern int HidP_GetUsages(int type, ushort page, ushort link, [Out] ushort[] list, ref uint len, IntPtr pp, IntPtr report, uint len2);
        const int HIDP_OK = 0x00110000;
        const uint RID_INPUT = 0x10000003, RIDI_PREPARSEDDATA = 0x20000005, RIDEV_INPUTSINK = 0x100, RIDEV_REMOVE = 0x1;

        class Device { public IntPtr Pp; public List<ushort> Fingers = new List<ushort>(); public int XMax = 1, YMax = 1; }
        class Touch { public double X, Y; public int Tick; }

        static HwndSource src;
        static readonly Dictionary<IntPtr, Device> devices = new Dictionary<IntPtr, Device>();
        static readonly Dictionary<int, Touch> touches = new Dictionary<int, Touch>();
        static Action<string> fire;
        static bool tracking, fired;
        static double sx, sy;
        public static bool Debug;

        /// <summary>Liga/desliga. "on" recebe "cima", "baixo", "esquerda" ou "direita" (sentido em que os dedos andaram).</summary>
        public static void Apply(bool enabled, Action<string> on)
        {
            fire = on;
            if (enabled && src == null)
            {
                var p = new HwndSourceParameters("Xerife Dock (gestos)") { WindowStyle = 0, Width = 0, Height = 0, ParentWindow = new IntPtr(-3) };   // janela só de mensagens
                src = new HwndSource(p);
                src.AddHook(Hook);
                var d = new[] { new RAWINPUTDEVICE { UsagePage = 0x0D, Usage = 0x05, Flags = RIDEV_INPUTSINK, Target = src.Handle } };
                if (!RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE))))
                    Program.Log("Gestos: o Windows não deixou ler o touchpad (erro " + Marshal.GetLastWin32Error() + ")");
            }
            else if (!enabled && src != null)
            {
                var d = new[] { new RAWINPUTDEVICE { UsagePage = 0x0D, Usage = 0x05, Flags = RIDEV_REMOVE, Target = IntPtr.Zero } };
                RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
                src.Dispose(); src = null;
                foreach (var dv in devices.Values) Marshal.FreeHGlobal(dv.Pp);
                devices.Clear(); touches.Clear(); tracking = false;
            }
        }

        static IntPtr Hook(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x00FF) { try { OnInput(l); } catch (Exception ex) { if (Debug) Program.Log("Gestos: " + ex.Message); } }
            return IntPtr.Zero;
        }

        static Device DeviceFor(IntPtr h)
        {
            Device d;
            if (devices.TryGetValue(h, out d)) return d;
            d = new Device();
            uint size = 0;
            GetRawInputDeviceInfo(h, RIDI_PREPARSEDDATA, IntPtr.Zero, ref size);
            if (size == 0) { devices[h] = d; return d; }
            d.Pp = Marshal.AllocHGlobal((int)size);
            GetRawInputDeviceInfo(h, RIDI_PREPARSEDDATA, d.Pp, ref size);
            IntPtr caps = Marshal.AllocHGlobal(64);
            try
            {
                if (HidP_GetCaps(d.Pp, caps) == HIDP_OK)
                {
                    ushort n = (ushort)Marshal.ReadInt16(caps, 48);   // NumberInputValueCaps
                    IntPtr vc = Marshal.AllocHGlobal(Math.Max(1, (int)n) * 72);
                    try
                    {
                        if (n > 0 && HidP_GetValueCaps(0, vc, ref n, d.Pp) == HIDP_OK)
                            for (int i = 0; i < n; i++)
                            {
                                int o = i * 72;
                                ushort page = (ushort)Marshal.ReadInt16(vc, o), link = (ushort)Marshal.ReadInt16(vc, o + 6), usage = (ushort)Marshal.ReadInt16(vc, o + 56);
                                int max = Marshal.ReadInt32(vc, o + 44);
                                if (page == 0x01 && usage == 0x30) { if (!d.Fingers.Contains(link)) d.Fingers.Add(link); d.XMax = Math.Max(1, max); }
                                if (page == 0x01 && usage == 0x31) d.YMax = Math.Max(1, max);
                            }
                    }
                    finally { Marshal.FreeHGlobal(vc); }
                }
            }
            finally { Marshal.FreeHGlobal(caps); }
            if (Debug) Program.Log("Gestos: touchpad com " + d.Fingers.Count + " dedos, área " + d.XMax + "x" + d.YMax);
            devices[h] = d;
            return d;
        }

        static void OnInput(IntPtr l)
        {
            uint size = 0, head = (uint)(8 + 2 * IntPtr.Size);
            GetRawInputData(l, RID_INPUT, IntPtr.Zero, ref size, head);
            if (size == 0) return;
            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                if (GetRawInputData(l, RID_INPUT, buf, ref size, head) != size) return;
                if (Marshal.ReadInt32(buf, 0) != 2) return;   // RIM_TYPEHID
                var dev = DeviceFor(Marshal.ReadIntPtr(buf, 8));
                if (dev.Pp == IntPtr.Zero || dev.Fingers.Count == 0) return;
                int sizeHid = Marshal.ReadInt32(buf, (int)head), count = Marshal.ReadInt32(buf, (int)head + 4);
                int now = Environment.TickCount;
                for (int r = 0; r < count; r++)
                {
                    IntPtr rep = buf + (int)head + 8 + r * sizeHid;
                    foreach (var link in dev.Fingers)
                    {
                        uint x, y, id;
                        if (HidP_GetUsageValue(0, 0x01, link, 0x30, out x, dev.Pp, rep, (uint)sizeHid) != HIDP_OK) continue;
                        if (HidP_GetUsageValue(0, 0x01, link, 0x31, out y, dev.Pp, rep, (uint)sizeHid) != HIDP_OK) continue;
                        if (HidP_GetUsageValue(0, 0x0D, link, 0x51, out id, dev.Pp, rep, (uint)sizeHid) != HIDP_OK) id = link;
                        var us = new ushort[16]; uint n = 16;
                        bool tip = HidP_GetUsages(0, 0x0D, link, us, ref n, dev.Pp, rep, (uint)sizeHid) == HIDP_OK && us.Take((int)n).Contains((ushort)0x42);
                        if (tip) touches[(int)id] = new Touch { X = (double)x / dev.XMax, Y = (double)y / dev.YMax, Tick = now };
                        else touches.Remove((int)id);
                    }
                }
                foreach (var k in touches.Where(t => now - t.Value.Tick > 160).Select(t => t.Key).ToList()) touches.Remove(k);
                Track();
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        static void Track()
        {
            int fingers = touches.Count;
            if (fingers != 3) { if (fingers < 3) fired = false; tracking = false; return; }
            double cx = touches.Values.Average(t => t.X), cy = touches.Values.Average(t => t.Y);
            if (!tracking) { tracking = true; sx = cx; sy = cy; return; }
            if (fired) return;
            double dx = cx - sx, dy = (cy - sy) * 0.75;   // o touchpad é mais largo que alto
            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) < 0.13) return;
            fired = true;
            string dir = Math.Abs(dx) > Math.Abs(dy) ? (dx < 0 ? "esquerda" : "direita") : (dy < 0 ? "cima" : "baixo");
            if (Debug) Program.Log("Gestos: três dedos para " + dir);
            if (fire != null) fire(dir);
        }
    }
}
