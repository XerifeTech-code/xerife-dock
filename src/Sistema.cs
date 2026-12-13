using System;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace XerifeDock
{
    // ───────────── Volume (Core Audio) ─────────────
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCom { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int mask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice dev);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr p);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr p);
        [PreserveSig] int GetChannelCount(out uint c);
        [PreserveSig] int SetMasterVolumeLevel(float l, ref Guid ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float l, ref Guid ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float l);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float l);
        [PreserveSig] int SetChannelVolumeLevel(uint ch, float l, ref Guid ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint ch, float l, ref Guid ctx);
        [PreserveSig] int GetChannelVolumeLevel(uint ch, out float l);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint ch, out float l);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
    }

    public static class Audio
    {
        static T WithEndpoint<T>(Func<IAudioEndpointVolume, T> f, T fallback)
        {
            IMMDeviceEnumerator en = null; IMMDevice dev = null; object o = null;
            try
            {
                en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                if (en.GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev == null) return fallback;
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                if (dev.Activate(ref iid, 23, IntPtr.Zero, out o) != 0 || o == null) return fallback;
                return f((IAudioEndpointVolume)o);
            }
            catch { return fallback; }
            finally
            {
                if (o != null) Marshal.ReleaseComObject(o);
                if (dev != null) Marshal.ReleaseComObject(dev);
                if (en != null) Marshal.ReleaseComObject(en);
            }
        }

        /// <summary>Volume 0–1, ou -1 se não houver saída de som.</summary>
        public static float GetVolume(out bool mute)
        {
            bool m = false;
            float v = WithEndpoint(ep => { float x; bool mm; ep.GetMute(out mm); m = mm; return ep.GetMasterVolumeLevelScalar(out x) == 0 ? x : -1f; }, -1f);
            mute = m;
            return v;
        }

        public static void SetVolume(float v)
        {
            WithEndpoint(ep => { Guid g = Guid.Empty; ep.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(1, v)), ref g); if (v > 0) ep.SetMute(false, ref g); return 0; }, 0);
        }

        public static void SetMute(bool m)
        {
            WithEndpoint(ep => { Guid g = Guid.Empty; ep.SetMute(m, ref g); return 0; }, 0);
        }
    }

    // ───────────── Bateria ─────────────
    public static class Power
    {
        [StructLayout(LayoutKind.Sequential)]
        struct SYSTEM_POWER_STATUS { public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag; public int BatteryLifeTime, BatteryFullLifeTime; }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS s);
        [DllImport("powrprof.dll")] public static extern bool SetSuspendState(bool hibernate, bool force, bool disableWake);
        [DllImport("user32.dll")] public static extern bool LockWorkStation();

        /// <summary>false se o PC não tem bateria.</summary>
        public static bool Battery(out int percent, out bool charging, out int minutesLeft)
        {
            percent = 0; charging = false; minutesLeft = -1;
            SYSTEM_POWER_STATUS s;
            if (!GetSystemPowerStatus(out s) || s.BatteryFlag == 128 || s.BatteryFlag == 255 || s.BatteryLifePercent > 100) return false;
            percent = s.BatteryLifePercent;
            charging = s.ACLineStatus == 1;
            minutesLeft = s.BatteryLifeTime > 0 ? s.BatteryLifeTime / 60 : -1;
            return true;
        }
    }

    // ───────────── Brilho (notebooks, via WMI) ─────────────
    public static class Brightness
    {
        public static int Get()
        {
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                    foreach (ManagementObject o in s.Get()) return Convert.ToInt32(o["CurrentBrightness"]);
            }
            catch { }
            return -1;
        }

        public static void Set(int value)
        {
            try
            {
                using (var mc = new ManagementClass(@"root\WMI", "WmiMonitorBrightnessMethods", null))
                    foreach (ManagementObject o in mc.GetInstances())
                        o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)Math.Max(0, Math.Min(100, value)) });
            }
            catch { }
        }
    }

    // ───────────── Rede ─────────────
    public class NetStatus
    {
        public bool WifiConnected, Ethernet;
        public string Ssid;
        public int Signal = -1;

        /// <summary>Lento (chama netsh): rodar fora da thread da interface.</summary>
        public static NetStatus Read()
        {
            var n = new NetStatus();
            try
            {
                var psi = new ProcessStartInfo("netsh", "wlan show interfaces")
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
                    StandardOutputEncoding = Encoding.GetEncoding(850)
                };
                using (var p = Process.Start(psi))
                {
                    string txt = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(3000);
                    var ssid = Regex.Match(txt, @"^\s*SSID\s*:\s*(.+?)\s*$", RegexOptions.Multiline);
                    var sig = Regex.Match(txt, @"^\s*(Sinal|Signal)\s*:\s*(\d+)\s*%", RegexOptions.Multiline);
                    if (ssid.Success && sig.Success)
                    {
                        n.WifiConnected = true; n.Ssid = ssid.Groups[1].Value; n.Signal = int.Parse(sig.Groups[2].Value);
                    }
                }
            }
            catch { }
            if (!n.WifiConnected)
            {
                try
                {
                    foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                        if (ni.OperationalStatus == OperationalStatus.Up && ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet && !ni.Description.ToLowerInvariant().Contains("virtual"))
                            n.Ethernet = true;
                }
                catch { }
            }
            return n;
        }
    }

    public class WifiNet { public string Ssid; public int Signal; public bool Known, Connected; }

    public static class Wifi
    {
        static string Netsh(string args)
        {
            var psi = new ProcessStartInfo("netsh", args)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.GetEncoding(850)
            };
            using (var p = Process.Start(psi)) { string s = p.StandardOutput.ReadToEnd(); p.WaitForExit(5000); return s; }
        }

        /// <summary>Redes por perto (lento: rodar fora da thread da interface).</summary>
        public static System.Collections.Generic.List<WifiNet> Scan()
        {
            var list = new System.Collections.Generic.List<WifiNet>();
            try
            {
                var now = NetStatus.Read();
                var profiles = new System.Collections.Generic.HashSet<string>(
                    Regex.Matches(Netsh("wlan show profiles"), @":\s*(.+?)\s*$", RegexOptions.Multiline).Cast<Match>()
                         .Select(m => m.Groups[1].Value).Where(s => s.Length > 0));
                WifiNet cur = null;
                foreach (var raw in Netsh("wlan show networks mode=bssid").Split('\n'))
                {
                    string line = raw.TrimEnd('\r');
                    var ms = Regex.Match(line, @"^SSID\s+\d+\s*:\s*(.*)$");
                    if (ms.Success)
                    {
                        cur = new WifiNet { Ssid = ms.Groups[1].Value.Trim() };
                        if (cur.Ssid.Length > 0) list.Add(cur);
                        continue;
                    }
                    var sg = Regex.Match(line, @"^\s*(Sinal|Signal)\s*:\s*(\d+)\s*%");
                    if (sg.Success && cur != null) cur.Signal = Math.Max(cur.Signal, int.Parse(sg.Groups[2].Value));
                }
                foreach (var n in list) { n.Known = profiles.Contains(n.Ssid); n.Connected = now.WifiConnected && n.Ssid == now.Ssid; }
                list = list.GroupBy(n => n.Ssid).Select(g => g.OrderByDescending(x => x.Signal).First())
                           .OrderByDescending(n => n.Connected).ThenByDescending(n => n.Signal).ToList();
            }
            catch { }
            return list;
        }

        /// <summary>Conecta a uma rede já salva. Retorna false se não houver perfil salvo.</summary>
        public static bool Connect(WifiNet n)
        {
            if (!n.Known) return false;
            try { Netsh("wlan connect name=\"" + n.Ssid.Replace("\"", "") + "\""); return true; } catch { return false; }
        }
    }

    // ───────────── Bluetooth (rádio do Windows 10/11) ─────────────
    public static class Bluetooth
    {
        /// <summary>null = sem Bluetooth (ou indisponível); true/false = ligado/desligado. Atualizado por Refresh().</summary>
        public static bool? On;

        public static void Refresh(Action done)
        {
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try { On = Read(); } catch { On = null; }
                if (done != null) done();
            });
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static bool? Read()
        {
            foreach (var r in WinRtWait.Await(Windows.Devices.Radios.Radio.GetRadiosAsync()))
                if (r.Kind == Windows.Devices.Radios.RadioKind.Bluetooth) return r.State == Windows.Devices.Radios.RadioState.On;
            return null;
        }

        public static void Set(bool on, Action done)
        {
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try { Write(on); On = Read(); } catch (Exception ex) { Program.Log("Bluetooth: " + ex.Message); }
                if (done != null) done();
            });
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Write(bool on)
        {
            WinRtWait.Await(Windows.Devices.Radios.Radio.RequestAccessAsync());
            foreach (var r in WinRtWait.Await(Windows.Devices.Radios.Radio.GetRadiosAsync()))
                if (r.Kind == Windows.Devices.Radios.RadioKind.Bluetooth)
                    WinRtWait.Await(r.SetStateAsync(on ? Windows.Devices.Radios.RadioState.On : Windows.Devices.Radios.RadioState.Off));
        }
    }

    // ───────────── Modo escuro ─────────────
    public static class ThemeMode
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, string l, uint flags, uint timeout, out IntPtr res);
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        public static bool IsDark()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Key))
            {
                object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                return v is int && (int)v == 0;
            }
        }

        public static void SetDark(bool dark)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Key))
            {
                k.SetValue("AppsUseLightTheme", dark ? 0 : 1, RegistryValueKind.DWord);
                k.SetValue("SystemUsesLightTheme", dark ? 0 : 1, RegistryValueKind.DWord);
            }
            Broadcast();
        }

        /// <summary>Avisa todos os programas que o tema/transparência mudou.</summary>
        public static void Broadcast()
        {
            IntPtr r;
            SendMessageTimeout((IntPtr)0xFFFF, 0x1A, IntPtr.Zero, "ImmersiveColorSet", 2, 1000, out r);
        }
    }

    // ───────────── Teclado ─────────────
    public static class Keys
    {
        public const byte Ctrl = 0x11, Shift = 0x10, Alt = 0x12, Win = 0x5B, Tab = 0x09,
            Left = 0x25, Up = 0x26, Right = 0x27, Down = 0x28, F1 = 0x70, F5 = 0x74, F11 = 0x7A,
            Plus = 0xBB, Minus = 0xBD, Period = 0xBE;

        public static void Press(params byte[] keys)
        {
            foreach (var k in keys) Native.keybd_event(k, 0, Ext(k), UIntPtr.Zero);
            for (int i = keys.Length - 1; i >= 0; i--) Native.keybd_event(keys[i], 0, Ext(keys[i]) | 2, UIntPtr.Zero);
        }

        static uint Ext(byte k) { return (k >= 0x21 && k <= 0x2E) ? 1u : 0u; }
    }
}
