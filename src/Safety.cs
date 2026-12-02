using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace XerifeDock
{
    /// <summary>
    /// Anota o que o dock mudou no Windows (barra de tarefas oculta, animação de minimizar).
    /// Se o dock fechar de repente, o "vigia" lê este arquivo e desfaz tudo.
    /// </summary>
    public static class SafetyState
    {
        static string FilePath { get { return Path.Combine(Settings.Dir, "estado_seguranca.txt"); } }
        static readonly object lk = new object();

        public static Dictionary<string, string> Read()
        {
            var d = new Dictionary<string, string>();
            try
            {
                if (File.Exists(FilePath))
                    foreach (var l in File.ReadAllLines(FilePath))
                    { int i = l.IndexOf('='); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1); }
            }
            catch { }
            return d;
        }

        static void Write(Dictionary<string, string> d)
        {
            try
            {
                Directory.CreateDirectory(Settings.Dir);
                if (d.Count == 0) { if (File.Exists(FilePath)) File.Delete(FilePath); return; }
                File.WriteAllLines(FilePath, d.Select(kv => kv.Key + "=" + kv.Value).ToArray());
            }
            catch { }
        }

        public static void Set(string k, string v) { lock (lk) { var d = Read(); d[k] = v; Write(d); } }
        public static void Remove(string k) { lock (lk) { var d = Read(); if (d.Remove(k)) Write(d); } }

        /// <summary>Desfaz tudo o que estiver anotado (usado pelo vigia e ao abrir depois de um travamento).</summary>
        public static void RestoreAll()
        {
            var d = Read();
            string v;
            if (d.TryGetValue("barra_estado", out v))
            {
                int st; int.TryParse(v, out st);
                IntPtr tray = Native.FindWindow("Shell_TrayWnd", null);
                if (tray != IntPtr.Zero) Native.ShowWindow(tray, Native.SW_SHOW);
                IntPtr s = IntPtr.Zero;
                while ((s = Native.FindWindowEx(IntPtr.Zero, s, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) Native.ShowWindow(s, Native.SW_SHOW);
                var ab = new APPBARDATA(); ab.cbSize = Marshal.SizeOf(ab); ab.hWnd = tray; ab.lParam = (IntPtr)st;
                SHAppBarMessage(10, ref ab);
            }
            if (d.TryGetValue("animacao_minimizar", out v)) Native.SetMinimizeAnimation(v == "1");
            if (d.TryGetValue("encaixe_windows", out v)) Snap.SetWindowsSnap(v == "1");
            if (d.ContainsKey("avisos_windows")) { Write(d); FocusMode.Restore(); d = Read(); }
            Write(new Dictionary<string, string>());
        }

        [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA d);

        /// <summary>Processo vigia: espera o dock fechar; se ficou algo anotado, desfaz.</summary>
        public static void RunWatchdog(int pid)
        {
            try
            {
                var p = Process.GetProcessById(pid);
                p.WaitForExit();
            }
            catch { }
            System.Threading.Thread.Sleep(400);
            if (Read().Count > 0) RestoreAll();
        }

        public static void StartWatchdog()
        {
            try
            {
                string exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                Process.Start(new ProcessStartInfo(exe, "--vigia " + Process.GetCurrentProcess().Id) { UseShellExecute = false, CreateNoWindow = true });
            }
            catch (Exception ex) { Program.Log("vigia: " + ex.Message); }
        }
    }
}
