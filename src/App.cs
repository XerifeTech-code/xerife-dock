using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Reflection;

[assembly: AssemblyTitle("Xerife Dock")]
[assembly: AssemblyDescription("Dock e barra no estilo dos Macs atuais para Windows")]
[assembly: AssemblyProduct("Xerife Dock")]
[assembly: AssemblyCompany("Xerife Tech")]
[assembly: AssemblyCopyright("Criado por Xerife Tech · youtube.com/@xerifetech")]
[assembly: AssemblyVersion("1.4.1.0")]
[assembly: AssemblyFileVersion("1.4.1.0")]

namespace XerifeDock
{
    public static class Program
    {
        /// <summary>XDOCK_TESTE=1: instância separada para testes, que pode abrir ao lado da instalada.</summary>
        public static readonly bool TestMode = Environment.GetEnvironmentVariable("XDOCK_TESTE") == "1";
        public static readonly string WindowTitle = TestMode ? "Xerife Dock Teste" : "Xerife Dock";

        [STAThread]
        public static void Main()
        {
#if NET5_0_OR_GREATER
            // .NET 8: habilita a página de código 850 (saída do netsh)
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
#endif
            WebViewLib.Hook();   // DLLs do WebView2 (anúncios) vêm de dentro do .exe
            var args = Environment.GetCommandLineArgs();
            Func<string, bool> has = a => Array.Exists(args, x => x == a);

            // vigia: espera o dock fechar e desfaz o que tiver ficado alterado no Windows
            int vi = Array.IndexOf(args, "--vigia");
            if (vi >= 0 && vi + 1 < args.Length) { int pid; if (int.TryParse(args[vi + 1], out pid)) SafetyState.RunWatchdog(pid); return; }

            if (has("--desinstalar")) { new Application(); Installer.Uninstall(); return; }

            // processo de administrador pedido pelas Configurações: ícone de pasta estilo Mac em todas as pastas
            int ip = Array.IndexOf(args, "--icones-sistema");
            if (ip >= 0 && ip + 3 < args.Length) { try { WindowsIcons.AdminApply(args[ip + 1] == "on", args[ip + 2], args[ip + 3]); } catch (Exception ex) { Log("Ícones do sistema: " + ex); } return; }

            // "XerifeDock.exe --gerar-papeis <pasta> [largura altura]": exporta o pack (e uma prévia dos cursores)
            int gp = Array.IndexOf(args, "--gerar-papeis");
            if (gp >= 0 && gp + 1 < args.Length)
            {
                int w = 1920, h = 1080;
                if (gp + 3 < args.Length) { int.TryParse(args[gp + 2], out w); int.TryParse(args[gp + 3], out h); }
                WallpaperPack.Export(args[gp + 1], w, h);
                var prev = MacCursors.Preview(64);
                using (var fs = File.Create(Path.Combine(args[gp + 1], "previa_cursores.png"))) { var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(prev)); enc.Save(fs); }
                return;
            }

            // "--icones-usuario on|off": ícones estilo Mac nas pastas do usuário, sem abrir o Dock
            int iu = Array.IndexOf(args, "--icones-usuario");
            if (iu >= 0 && iu + 1 < args.Length) { try { WindowsIcons.Apply(args[iu + 1] == "on"); } catch (Exception ex) { Log("Ícones: " + ex); } return; }

            if (!CheckRequirements()) return;

            bool created;
            var mutex = new Mutex(true, TestMode ? "XerifeDock_Teste" : "XerifeDock_InstanciaUnica", out created);
            if (!created || has("--sair"))
            {
                // comandos para o dock que já está aberto
                IntPtr h = Native.FindWindow(null, WindowTitle);
                if (h != IntPtr.Zero)
                {
                    if (has("--sair")) Native.PostMessage(h, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                    else if (has("--launchpad")) Native.PostMessage(h, DockController.MsgLaunchpad, IntPtr.Zero, IntPtr.Zero);
                    else if (has("--spotlight")) Native.PostMessage(h, DockController.MsgSpotlight, IntPtr.Zero, IntPtr.Zero);
                    else if (has("--mission")) Native.PostMessage(h, DockController.MsgMission, IntPtr.Zero, IntPtr.Zero);
                    else if (has("--notificacoes")) Native.PostMessage(h, DockController.MsgNotif, IntPtr.Zero, IntPtr.Zero);
                    else if (has("--central")) Native.PostMessage(h, DockController.MsgCC, IntPtr.Zero, IntPtr.Zero);
                    else if (has("--protetor")) Native.PostMessage(h, DockController.MsgSaver, IntPtr.Zero, IntPtr.Zero);
                    else if (has("--area-transferencia")) Native.PostMessage(h, DockController.MsgClip, IntPtr.Zero, IntPtr.Zero);
                    else if (has("--bandeja")) Native.PostMessage(h, DockController.MsgTray, IntPtr.Zero, IntPtr.Zero);
                    else Native.PostMessage(h, DockController.MsgSettings, IntPtr.Zero, IntPtr.Zero);   // abrir de novo = Configurações
                }
                return;
            }

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            DockController dock = null;
            app.DispatcherUnhandledException += (s, e) => { Log(e.Exception.ToString()); e.Handled = true; };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { Log(e.ExceptionObject.ToString()); Taskbar.RestoreAll(); SafetyState.RestoreAll(); };
            AppDomain.CurrentDomain.ProcessExit += delegate { Taskbar.RestoreAll(); };
            app.SessionEnding += delegate { if (dock != null) dock.Cleanup(); };
            app.Startup += delegate
            {
                dock = new DockController();
                dock.Start();
                if (has("--config")) dock.OpenSettings();
            };
            app.Exit += delegate { if (dock != null) dock.Cleanup(); };
            app.Run();
            GC.KeepAlive(mutex);
        }

        /// <summary>
        /// Windows 10/11 obrigatório. Se faltar o .NET Framework 4.8 (só em Windows 10 antigos, de antes de 2019),
        /// oferece instalar o instalador oficial que vem junto (pasta "componentes" da versão portátil).
        /// </summary>
        static bool CheckRequirements()
        {
            int build = 0, release = 0;
            try
            {
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    if (k != null) int.TryParse(k.GetValue("CurrentBuildNumber") as string, out build);
                using (var k = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64).OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                    if (k != null && k.GetValue("Release") is int) release = (int)k.GetValue("Release");
            }
            catch { }
            if (build > 0 && build < 10240)
            {
                MessageBox.Show("O Xerife Dock precisa do Windows 10 ou do Windows 11.", "Xerife Dock", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            if (release > 0 && release < 528040)
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                string ndp = Path.Combine(dir, "componentes", "NDP48-x86-x64-AllOS-ENU.exe");
                if (File.Exists(ndp))
                {
                    if (MessageBox.Show("Este Windows precisa do .NET Framework 4.8 (componente da Microsoft) para o Xerife Dock funcionar 100%.\n\nInstalar agora? Ele já está incluído no Xerife Dock.",
                        "Xerife Dock", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    {
                        try
                        {
                            var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ndp, "/passive /norestart") { UseShellExecute = true, Verb = "runas" });
                            p.WaitForExit();
                            if (p.ExitCode == 3010 || p.ExitCode == 1641)
                            {
                                MessageBox.Show("Pronto! Reinicie o computador e abra o Xerife Dock de novo.", "Xerife Dock");
                                return false;
                            }
                        }
                        catch (Exception ex) { MessageBox.Show("Não foi possível instalar: " + ex.Message, "Xerife Dock"); }
                    }
                }
                else MessageBox.Show("Este Windows não tem o .NET Framework 4.8. Algumas funções podem falhar.\nInstale pelo site da Microsoft ou use o instalador do Xerife Dock, que já inclui esse componente.", "Xerife Dock");
            }
            return true;
        }

        public static void Log(string text)
        {
            try
            {
                Directory.CreateDirectory(Settings.Dir);
                File.AppendAllText(Path.Combine(Settings.Dir, "erros.log"), DateTime.Now + "  " + text + "\r\n\r\n");
            }
            catch { }
        }
    }
}
