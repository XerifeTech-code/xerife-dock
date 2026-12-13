using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Controls;

namespace XerifeDock
{
    /// <summary>
    /// Menus de verdade do app da frente (Arquivo, Editar… do próprio programa), lidos do menu clássico do Windows.
    /// Clicar num item manda o comando para o app, como se você tivesse usado o menu dele.
    /// Apps sem menu clássico (a maioria dos modernos) continuam com os menus padrão da barra.
    /// </summary>
    public static class AppMenus
    {
        [DllImport("user32.dll")] static extern IntPtr GetMenu(IntPtr h);
        [DllImport("user32.dll")] static extern int GetMenuItemCount(IntPtr m);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetMenuString(IntPtr m, uint pos, StringBuilder s, int max, uint flags);
        [DllImport("user32.dll")] static extern uint GetMenuState(IntPtr m, uint pos, uint flags);
        [DllImport("user32.dll")] static extern uint GetMenuItemID(IntPtr m, int pos);
        [DllImport("user32.dll")] static extern IntPtr GetSubMenu(IntPtr m, int pos);
        [DllImport("user32.dll")] static extern bool IsMenu(IntPtr m);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr res);
        const uint ByPos = 0x400, Grayed = 0x1, Disabled = 0x2, Checked = 0x8, Separator = 0x800;
        const uint WM_COMMAND = 0x111, WM_INITMENU = 0x116, WM_INITMENUPOPUP = 0x117;

        static string Text(IntPtr m, int i)
        {
            var sb = new StringBuilder(256);
            GetMenuString(m, (uint)i, sb, 256, ByPos);
            return sb.ToString();
        }

        /// <summary>Títulos do menu principal da janela (sem o "&amp;"), ou lista vazia se ela não tiver menu clássico.</summary>
        public static List<string> Titles(IntPtr hwnd)
        {
            var list = new List<string>();
            try
            {
                IntPtr m = GetMenu(hwnd);
                if (m == IntPtr.Zero || !IsMenu(m)) return list;
                int n = GetMenuItemCount(m);
                for (int i = 0; i < n && i < 14; i++)
                {
                    string t = Clean(Text(m, i));
                    if (t.Length == 0 || GetSubMenu(m, i) == IntPtr.Zero) continue;   // botões soltos no menu (ex.: "?") ficam de fora
                    list.Add(t);
                }
            }
            catch { }
            return list;
        }

        static string Clean(string s)
        {
            int tab = s.IndexOf('\t');
            if (tab >= 0) s = s.Substring(0, tab);
            return s.Replace("&&", "\u0001").Replace("&", "").Replace("\u0001", "&").Trim();
        }

        static string Shortcut(string s)
        {
            int tab = s.IndexOf('\t');
            return tab >= 0 ? s.Substring(tab + 1).Trim() : "";
        }

        /// <summary>Monta o menu "title" do app como menu da barra. send(id) recebe o comando escolhido.</summary>
        public static bool Fill(IntPtr hwnd, string title, ItemCollection into, Action<IntPtr, uint> send)
        {
            try
            {
                IntPtr m = GetMenu(hwnd);
                if (m == IntPtr.Zero) return false;
                IntPtr r;
                SendMessageTimeout(hwnd, WM_INITMENU, m, IntPtr.Zero, 2, 300, out r);
                int n = GetMenuItemCount(m);
                for (int i = 0; i < n; i++)
                {
                    if (Clean(Text(m, i)) != title) continue;
                    IntPtr sub = GetSubMenu(m, i);
                    if (sub == IntPtr.Zero) return false;
                    Add(hwnd, sub, i, into, send, 0);
                    return into.Count > 0;
                }
            }
            catch { }
            return false;
        }

        static void Add(IntPtr hwnd, IntPtr menu, int index, ItemCollection into, Action<IntPtr, uint> send, int depth)
        {
            IntPtr r;
            // deixa o app atualizar o menu (itens ligados/desligados, marcados, listas de recentes…)
            SendMessageTimeout(hwnd, WM_INITMENUPOPUP, menu, (IntPtr)index, 2, 300, out r);
            int n = GetMenuItemCount(menu);
            bool lastSep = true;
            for (int i = 0; i < n && i < 80; i++)
            {
                uint state = GetMenuState(menu, (uint)i, ByPos);
                if ((state & Separator) != 0)
                {
                    if (!lastSep) { into.Add(new Separator()); lastSep = true; }
                    continue;
                }
                string raw = Text(menu, i);
                string label = Clean(raw);
                if (label.Length == 0) continue;   // itens desenhados pelo próprio app (sem texto)
                var mi = new MenuItem { Header = label, InputGestureText = Shortcut(raw), IsEnabled = (state & (Grayed | Disabled)) == 0, IsCheckable = false, IsChecked = (state & Checked) != 0 };
                IntPtr sub = GetSubMenu(menu, i);
                if (sub != IntPtr.Zero)
                {
                    if (depth < 4) Add(hwnd, sub, i, mi.Items, send, depth + 1);
                    if (mi.Items.Count == 0) mi.IsEnabled = false;
                }
                else
                {
                    uint id = GetMenuItemID(menu, i);
                    mi.Click += delegate { send(hwnd, id); };
                }
                into.Add(mi);
                lastSep = false;
            }
            if (into.Count > 0 && into[into.Count - 1] is Separator) into.RemoveAt(into.Count - 1);
        }

        /// <summary>Executa o comando no app (como clicar no menu dele).</summary>
        public static void Command(IntPtr hwnd, uint id)
        {
            Native.PostMessage(hwnd, WM_COMMAND, (IntPtr)(id & 0xFFFF), IntPtr.Zero);
        }
    }
}
