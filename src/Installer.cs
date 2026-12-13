using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace XerifeDock
{
    /// <summary>Desinstalação (chamada por "Aplicativos instalados" do Windows ou pelas Configurações) e o logo do app.</summary>
    public static class Installer
    {
        public static readonly string InstallDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Xerife Dock");
        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\XerifeDock";

        public static bool IsInstalled()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(UninstallKey)) return k != null;
        }

        public static BitmapSource Logo()
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("icone.png"))
                {
                    if (s == null) return null;
                    var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = s; b.EndInit(); b.Freeze();
                    return b;
                }
            }
            catch { return null; }
        }

        public static void Uninstall()
        {
            if (MessageBox.Show("Deseja desinstalar o Xerife Dock deste computador?", "Desinstalar Xerife Dock", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            bool removeData = MessageBox.Show("Remover também as suas configurações (apps fixados, pastas do Launchpad, ícones próprios)?",
                "Desinstalar Xerife Dock", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

            bool insideDock = DockController.Instance != null;
            if (!insideDock)
            {
                // fecha o dock aberto (ele mesmo devolve a barra de tarefas e as animações do Windows)
                IntPtr h = Native.FindWindow(null, "Xerife Dock");
                if (h != IntPtr.Zero) Native.PostMessage(h, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                int me = Process.GetCurrentProcess().Id;
                foreach (var p in Process.GetProcessesByName("XerifeDock").Where(p => p.Id != me))
                    try { p.WaitForExit(6000); } catch { }
            }

            try { DockController.SetAutostart(false); } catch { }
            SystemSounds2.Apply(false);   // devolve os sons do Windows que a pessoa usava
            TryDelete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Xerife Dock.lnk"));
            TryDelete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Xerife Dock.lnk"));
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }

            // apaga a pasta do programa depois que este processo fechar
            string cmd = "/c timeout /t 2 /nobreak >nul & rmdir /s /q \"" + InstallDir + "\"";
            if (removeData) cmd += " & rmdir /s /q \"" + Settings.Dir + "\"";
            try { Process.Start(new ProcessStartInfo("cmd.exe", cmd) { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() }); } catch { }

            MessageBox.Show("O Xerife Dock foi desinstalado.", "Xerife Dock", MessageBoxButton.OK, MessageBoxImage.Information);
            if (insideDock) Application.Current.Shutdown();
        }

        static void TryDelete(string f) { try { if (File.Exists(f)) File.Delete(f); } catch { } }
    }
}
