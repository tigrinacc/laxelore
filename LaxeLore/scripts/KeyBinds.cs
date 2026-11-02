using System.Collections.Generic;
using Godot;
using J = LaxeLore.Core.Data.J;
using CoreJson = LaxeLore.Core.Data.Json;

namespace LaxeLore
{
    /// <summary>
    /// PROJETO: teclas da barra de atalhos (opções → aba Atalhos, salvas em user://settings.json, "keys").
    /// Padrão: 1..0 na barra de baixo e F1..F9 na 2ª barra (o 10º espaço dela começa sem tecla).
    /// Cada tecla é o código do Godot com os modificadores (Shift, Ctrl, Alt).
    /// </summary>
    public static class KeyBinds
    {
        public const int Slots = LaxeLore.Core.Model.Character.HotbarSize;
        public static readonly long[] Hotbar = Defaults();

        static long[] Defaults()
        {
            var k = new long[Slots];
            for (int i = 0; i < 9; i++) k[i] = (long)Key.Key1 + i;
            k[9] = (long)Key.Key0;
            for (int i = 0; i < 9; i++) k[10 + i] = (long)Key.F1 + i;
            k[19] = 0;
            return k;
        }

        static KeyBinds() => Load();

        public static void Load()
        {
            try
            {
                const string path = "user://settings.json";
                if (!FileAccess.FileExists(path)) return;
                var o = J.Obj(CoreJson.Parse(FileAccess.GetFileAsString(path)), "keys");
                if (o == null) return;
                var list = J.Arr(o, "hotbar");
                if (list == null) return;
                for (int i = 0; i < Slots && i < list.Count; i++) Hotbar[i] = (long)System.Convert.ToDouble(list[i]);
            }
            catch { }
        }

        public static void Save()
        {
            var l = new List<object>();
            foreach (var k in Hotbar) l.Add(k);
            GraphicsSettings.WriteSection("keys", new Dictionary<string, object> { ["hotbar"] = l });
        }

        public static void Reset() { var d = Defaults(); for (int i = 0; i < Slots; i++) Hotbar[i] = d[i]; Save(); }

        /// <summary>Espaço da barra ligado a esta tecla (ou -1).</summary>
        public static int SlotOf(InputEventKey k)
        {
            long code = (long)k.GetKeycodeWithModifiers();
            for (int i = 0; i < Slots; i++) if (Hotbar[i] != 0 && Hotbar[i] == code) return i;
            return -1;
        }

        /// <summary>Nome curto para mostrar no espaço ("1", "F3", "⇧2", "^Q").</summary>
        public static string Short(long code)
        {
            if (code == 0) return "";
            var key = (Key)(code & (long)KeyModifierMask.CodeMask);
            string s = OS.GetKeycodeString(key);
            if (s.Length > 3) s = s.Substring(0, 3);
            if ((code & (long)KeyModifierMask.MaskShift) != 0) s = "⇧" + s;
            if ((code & (long)KeyModifierMask.MaskCtrl) != 0) s = "^" + s;
            if ((code & (long)KeyModifierMask.MaskAlt) != 0) s = "A" + s;
            return s;
        }

        /// <summary>Nome completo ("Shift+2", "F3").</summary>
        public static string Long(long code) => code == 0 ? "—" : OS.GetKeycodeString((Key)code);
    }
}
