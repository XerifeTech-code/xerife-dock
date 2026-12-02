using System;
using System.Collections.Generic;
using System.Windows.Interop;

namespace XerifeDock
{
    /// <summary>Teclas de atalho globais (funcionam em qualquer app).</summary>
    public class Hotkeys
    {
        public const uint Alt = 1, Ctrl = 2, Shift = 4, Win = 8;
        readonly HwndSource src;
        readonly Dictionary<int, Action> map = new Dictionary<int, Action>();
        int next = 1;

        public Hotkeys()
        {
            var p = new HwndSourceParameters("Xerife Dock (atalhos)") { ParentWindow = new IntPtr(-3), Width = 0, Height = 0 };
            src = new HwndSource(p);
            src.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
            {
                Action a;
                if (msg == 0x312 && map.TryGetValue(w.ToInt32(), out a)) { handled = true; a(); }
                return IntPtr.Zero;
            });
        }

        /// <summary>false se outro programa já usa a combinação.</summary>
        public bool Register(uint mods, uint vk, Action action)
        {
            int id = next++;
            if (!Native.RegisterHotKey(src.Handle, id, mods | 0x4000, vk)) return false;
            map[id] = action;
            return true;
        }

        /// <summary>Registra um atalho escrito como "Alt+Espaço", "Ctrl+Shift+F2"… Vazio = desativado.</summary>
        public string RegisterText(string label, string combo, Action action)
        {
            uint mods, vk;
            if (string.IsNullOrWhiteSpace(combo)) return label + ": desativado";
            if (!Parse(combo, out mods, out vk)) return label + ": \"" + combo + "\" não é um atalho válido";
            return label + ": " + combo + (Register(mods, vk, action) ? "" : " (em uso por outro programa)");
        }

        public static bool Parse(string combo, out uint mods, out uint vk)
        {
            mods = 0; vk = 0;
            foreach (var raw in (combo ?? "").Split('+'))
            {
                string p = raw.Trim().ToLowerInvariant();
                if (p.Length == 0) continue;
                if (p == "alt") mods |= Alt;
                else if (p == "ctrl" || p == "control") mods |= Ctrl;
                else if (p == "shift") mods |= Shift;
                else if (p == "win") mods |= Win;
                else if (p == "espaço" || p == "espaco" || p == "space") vk = 0x20;
                else if (p == "tab") vk = 0x09;
                else if (p == "enter") vk = 0x0D;
                else if (p.Length == 1 && (char.IsLetterOrDigit(p[0]))) vk = char.ToUpperInvariant(p[0]);
                else if (p[0] == 'f' && p.Length <= 3) { int n; if (int.TryParse(p.Substring(1), out n) && n >= 1 && n <= 24) vk = (uint)(0x6F + n); else return false; }
                else return false;
            }
            return vk != 0 && mods != 0;
        }

        /// <summary>Texto do atalho a partir das teclas apertadas (null enquanto só houver modificadores).</summary>
        public static string FromKey(System.Windows.Input.Key key, System.Windows.Input.ModifierKeys m)
        {
            string k;
            if (key >= System.Windows.Input.Key.A && key <= System.Windows.Input.Key.Z) k = key.ToString();
            else if (key >= System.Windows.Input.Key.D0 && key <= System.Windows.Input.Key.D9) k = ((int)(key - System.Windows.Input.Key.D0)).ToString();
            else if (key >= System.Windows.Input.Key.F1 && key <= System.Windows.Input.Key.F24) k = key.ToString();
            else if (key == System.Windows.Input.Key.Space) k = "Espaço";
            else if (key == System.Windows.Input.Key.Tab) k = "Tab";
            else return null;
            string s = "";
            if ((m & System.Windows.Input.ModifierKeys.Control) != 0) s += "Ctrl+";
            if ((m & System.Windows.Input.ModifierKeys.Alt) != 0) s += "Alt+";
            if ((m & System.Windows.Input.ModifierKeys.Shift) != 0) s += "Shift+";
            if ((m & System.Windows.Input.ModifierKeys.Windows) != 0) s += "Win+";
            return s.Length == 0 ? null : s + k;
        }

        public void Clear()
        {
            foreach (var id in map.Keys) Native.UnregisterHotKey(src.Handle, id);
            map.Clear();
        }
    }
}
