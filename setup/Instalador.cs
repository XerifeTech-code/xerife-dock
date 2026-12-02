using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: AssemblyTitle("Instalador do Xerife Dock")]
[assembly: AssemblyProduct("Xerife Dock")]
[assembly: AssemblyCompany("Xerife Tech")]
[assembly: AssemblyCopyright("Criado por Xerife Tech · youtube.com/@xerifetech")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace XerifeDockSetup
{
    /// <summary>Instalador do Xerife Dock (um único .exe com o programa embutido). Instala só para o usuário atual, sem pedir administrador.</summary>
    public static class Program
    {
        const string Version = "1.0.0";
        static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Xerife Dock");
        static string Exe { get { return Path.Combine(Dir, "XerifeDock.exe"); } }
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\XerifeDock";

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

        [STAThread]
        public static void Main()
        {
            var app = new Application();
            var w = new Window
            {
                Title = "Instalar Xerife Dock", Width = 460, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), FontSize = 13,
                Background = new SolidColorBrush(Color.FromRgb(28, 28, 32)), Foreground = Brushes.White
            };
            var logo = Logo();
            if (logo != null) w.Icon = logo;
            var sp = new StackPanel { Margin = new Thickness(28) };
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(new Image { Source = logo, Width = 64, Height = 64 });
            var ht = new StackPanel { Margin = new Thickness(16, 6, 0, 0) };
            ht.Children.Add(new TextBlock { Text = "Xerife Dock " + Version, FontSize = 20, FontWeight = FontWeights.SemiBold });
            ht.Children.Add(new TextBlock { Text = "Dock e barra no estilo dos Macs atuais", Opacity = 0.7 });
            head.Children.Add(ht);
            sp.Children.Add(head);
            sp.Children.Add(new TextBlock { Text = "Será instalado em:\n" + Dir, Opacity = 0.7, Margin = new Thickness(0, 20, 0, 12), TextWrapping = TextWrapping.Wrap });
            var desk = new CheckBox { Content = "Criar atalho na Área de Trabalho", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 4, 0, 4) };
            var auto = new CheckBox { Content = "Iniciar com o Windows", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 4, 0, 4) };
            var run = new CheckBox { Content = "Abrir o Xerife Dock ao terminar", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 4, 0, 4) };
            sp.Children.Add(desk); sp.Children.Add(auto); sp.Children.Add(run);
            var status = new TextBlock { Margin = new Thickness(0, 14, 0, 0), TextWrapping = TextWrapping.Wrap, Opacity = 0.85 };
            sp.Children.Add(status);
            var btn = new Button { Content = "Instalar", Width = 140, Height = 34, Margin = new Thickness(0, 16, 0, 0), HorizontalAlignment = HorizontalAlignment.Right, IsDefault = true };
            sp.Children.Add(btn);
            sp.Children.Add(new TextBlock { Text = "Criado por Xerife Tech · youtube.com/@xerifetech", Opacity = 0.5, FontSize = 11.5, Margin = new Thickness(0, 18, 0, 0) });
            w.Content = sp;

            // Windows 10 ou 11 obrigatório
            if (WindowsBuild() < 10240)
            {
                status.Text = "O Xerife Dock precisa do Windows 10 ou do Windows 11.";
                btn.IsEnabled = false;
            }
            else if (NetRelease() < 528040)
                status.Text = "Este computador vai receber o .NET Framework 4.8 (já incluído neste instalador). Pode ser preciso reiniciar no fim.";

            btn.Click += delegate
            {
                btn.IsEnabled = false;
                try
                {
                    // componente necessário: .NET Framework 4.8 (vem embutido; só instala se faltar)
                    if (NetRelease() < 528040)
                    {
                        status.Text = "Instalando o .NET Framework 4.8… (alguns minutos)";
                        DoEvents();
                        int code = InstallNet48();
                        if (code != 0 && code != 3010 && code != 1641)
                        {
                            status.Text = "Não foi possível instalar o .NET Framework 4.8 (código " + code + "). Tente de novo ou instale pelo site da Microsoft.";
                            btn.IsEnabled = true;
                            return;
                        }
                        if (code == 3010 || code == 1641) needsReboot = true;
                    }
                    status.Text = "Instalando…";
                    DoEvents();
                    CloseRunning();
                    Directory.CreateDirectory(Dir);
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("XerifeDock.exe"))
                    using (var f = File.Create(Exe)) s.CopyTo(f);

                    // papéis de parede (44, em 4K) que vêm dentro do instalador
                    status.Text = "Copiando os papéis de parede…";
                    DoEvents();
                    string papeis = Path.Combine(Dir, "Papeis de Parede");
                    Directory.CreateDirectory(papeis);
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("papeis.zip"))
                    using (var zip = new System.IO.Compression.ZipArchive(s, System.IO.Compression.ZipArchiveMode.Read))
                        foreach (var e in zip.Entries)
                        {
                            if (string.IsNullOrEmpty(e.Name)) continue;
                            using (var src = e.Open())
                            using (var dst = File.Create(Path.Combine(papeis, e.Name))) src.CopyTo(dst);
                            DoEvents();
                        }

                    Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Xerife Dock.lnk"));
                    if (desk.IsChecked == true) Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Xerife Dock.lnk"));
                    using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                    {
                        if (auto.IsChecked == true) k.SetValue("XerifeDock", "\"" + Exe + "\""); else k.DeleteValue("XerifeDock", false);
                    }
                    using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
                    {
                        k.SetValue("DisplayName", "Xerife Dock");
                        k.SetValue("DisplayVersion", Version);
                        k.SetValue("Publisher", "Xerife Tech");
                        k.SetValue("DisplayIcon", Exe);
                        k.SetValue("InstallLocation", Dir);
                        k.SetValue("UninstallString", "\"" + Exe + "\" --desinstalar");
                        k.SetValue("URLInfoAbout", "https://www.youtube.com/@xerifetech");
                        k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                        k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                        k.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024), RegistryValueKind.DWord);
                    }
                    status.Text = "Pronto! O Xerife Dock foi instalado.\nPara desinstalar: Configurações do Windows › Aplicativos instalados." +
                        (needsReboot ? "\n\nReinicie o computador para concluir a instalação do .NET Framework 4.8." : "");
                    if (needsReboot) run.IsChecked = false;
                    btn.Content = "Concluir"; btn.IsEnabled = true;
                    btn.Click += delegate
                    {
                        if (run.IsChecked == true) Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = true });
                        w.Close();
                    };
                }
                catch (Exception ex)
                {
                    status.Text = "Não foi possível instalar: " + ex.Message;
                    btn.IsEnabled = true;
                }
            };
            app.Run(w);
        }

        static bool needsReboot;

        static void DoEvents()
        {
            var frame = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() => frame.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
        }

        /// <summary>Versão do .NET Framework 4.x instalada (528040+ = 4.8).</summary>
        public static int NetRelease()
        {
            try
            {
                using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                { object v = k == null ? null : k.GetValue("Release"); return v is int ? (int)v : 0; }
            }
            catch { return 0; }
        }

        public static int WindowsBuild()
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                { int b; return k != null && int.TryParse(k.GetValue("CurrentBuildNumber") as string, out b) ? b : 0; }
            }
            catch { return 0; }
        }

        /// <summary>Extrai e roda o instalador oficial do .NET 4.8 (embutido), pedindo permissão de administrador.</summary>
        static int InstallNet48()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "XerifeDock-NDP48.exe");
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("NDP48-x86-x64-AllOS-ENU.exe"))
            using (var f = File.Create(tmp)) s.CopyTo(f);
            var p = Process.Start(new ProcessStartInfo(tmp, "/passive /norestart") { UseShellExecute = true, Verb = "runas" });
            while (!p.WaitForExit(200)) DoEvents();
            int code = p.ExitCode;
            try { File.Delete(tmp); } catch { }
            return code;
        }

        static void CloseRunning()
        {
            IntPtr h = FindWindow(null, "Xerife Dock");
            if (h != IntPtr.Zero) PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero);
            foreach (var p in Process.GetProcessesByName("XerifeDock")) try { p.WaitForExit(6000); } catch { }
            Thread.Sleep(300);
        }

        static void Shortcut(string lnk)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            Type st = sc.GetType();
            st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { Exe });
            st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Dir });
            st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "Xerife Dock — Dock no estilo Mac" });
            st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { Exe + ",0" });
            st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
            Marshal.ReleaseComObject(sc); Marshal.ReleaseComObject(sh);
        }

        static BitmapSource Logo()
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("icone.png"))
                {
                    var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = s; b.EndInit(); b.Freeze();
                    return b;
                }
            }
            catch { return null; }
        }
    }
}
