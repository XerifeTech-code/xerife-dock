using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace XerifeDock
{
    /// <summary>
    /// Sons do sistema no estilo Xerife (Ajustes › Aparência): troca os sons do Windows (aviso, erro, notificação,
    /// conectar/desconectar aparelho, esvaziar a Lixeira) por sons próprios, gerados pelo programa (nada copiado).
    /// Ao desligar, volta exatamente o que estava antes.
    /// </summary>
    public static class SystemSounds2
    {
        static readonly string[][] Map =
        {
            new[] { @".Default\.Default", "batida" },
            new[] { @".Default\SystemAsterisk", "vidro" },
            new[] { @".Default\SystemNotification", "vidro" },
            new[] { @".Default\SystemExclamation", "aviso" },
            new[] { @".Default\Notification.Default", "aviso" },
            new[] { @".Default\SystemHand", "erro" },
            new[] { @".Default\DeviceConnect", "conectar" },
            new[] { @".Default\DeviceDisconnect", "desconectar" },
            new[] { @".Default\DeviceFail", "erro" },
            new[] { @"Explorer\EmptyRecycleBin", "lixeira" },
        };
        const string Root = @"AppEvents\Schemes\Apps\";
        static string Dir { get { return Path.Combine(Settings.Dir, "sons"); } }
        static string BackupFile { get { return Path.Combine(Dir, "sons-originais.txt"); } }

        public static void Apply(bool on)
        {
            try { if (on) TurnOn(); else TurnOff(); }
            catch (Exception ex) { Program.Log("Sons do sistema: " + ex.Message); }
        }

        static void TurnOn()
        {
            Directory.CreateDirectory(Dir);
            if (!File.Exists(BackupFile))
            {
                var lines = new List<string>();
                foreach (var m in Map)
                    using (var k = Registry.CurrentUser.OpenSubKey(Root + m[0] + @"\.Current"))
                        lines.Add(m[0] + "|" + (k == null ? "" : (k.GetValue("") as string ?? "")));
                File.WriteAllLines(BackupFile, lines, new UTF8Encoding(false));
            }
            foreach (var m in Map)
            {
                string wav = Path.Combine(Dir, "xerife_" + m[1] + ".wav");
                if (!File.Exists(wav)) File.WriteAllBytes(wav, Sounds.Wav(m[1]));
                using (var k = Registry.CurrentUser.CreateSubKey(Root + m[0] + @"\.Current")) k.SetValue("", wav, RegistryValueKind.ExpandString);
            }
        }

        static void TurnOff()
        {
            if (!File.Exists(BackupFile)) return;
            foreach (var line in File.ReadAllLines(BackupFile, Encoding.UTF8))
            {
                int i = line.IndexOf('|'); if (i <= 0) continue;
                using (var k = Registry.CurrentUser.CreateSubKey(Root + line.Substring(0, i) + @"\.Current")) k.SetValue("", line.Substring(i + 1), RegistryValueKind.ExpandString);
            }
            try { File.Delete(BackupFile); } catch { }
        }
    }
}