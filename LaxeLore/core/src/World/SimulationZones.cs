using System.Collections.Generic;
using System.Linq;
using LaxeLore.Core.Data;

namespace LaxeLore.Core.World
{
    /// <summary>
    /// PROJETO (nível 40 ao 100): zonas de nível alto. O Guardião dos Abismos (NPC 49901, em Mioden e na
    /// entrada de cada zona) leva o jogador até elas se ele tiver o nível pedido, e traz de volta para Mioden.
    /// </summary>
    public partial class Simulation
    {
        public const int ZoneHub = 40006;   // Mioden

        /// <summary>
        /// PROJETO: loja do Guardião dos Abismos. De cada linha de equipamento de nível alto (41 a 100), vende o
        /// melhor item que o jogador já pode usar ou vai poder em até 4 níveis. Os itens mudam conforme o nível.
        /// </summary>
        public static List<string> HighLevelShop(GameDb db, int level)
        {
            return db.Items.Values
                .Where(i => i.Tint != null && i.ReqLevel <= level + 4 && i.Id.Length == 7)
                .GroupBy(i => i.Id.Substring(0, 5))
                .Select(g => g.OrderByDescending(i => i.ReqLevel).First())
                .OrderBy(i => SlotOrder(i.Slot)).ThenBy(i => i.Kind).ThenBy(i => i.Id)
                .Select(i => i.Id).Take(135).ToList();
        }

        static int SlotOrder(string slot) => slot switch
        {
            "weapon" => 0, "shield" => 1, "body" => 2, "head" => 3, "arms" => 4, "feet" => 5, "belt" => 6, "ring" => 7, "ring2" => 7, "amulet" => 8, _ => 9,
        };

        /// <summary>"" se pode entrar; senão o motivo.</summary>
        public string CanEnterZone(MapDef m)
        {
            if (m == null) return "Zona inválida.";
            if (Player.C.Level < m.MinLevel) return $"{m.Name}: só a partir do nível {m.MinLevel}.";
            return "";
        }

        public string CmdEnterZone(int mapId)
        {
            Db.Maps.TryGetValue(mapId, out var m);
            if (m != null && mapId == ZoneHub) return MoveTo(m, m.Port?.ArrivalX ?? 0, m.Port?.ArrivalY ?? 0, "Mioden");
            if (m == null || !m.HighZone) return "Zona inválida.";
            var why = CanEnterZone(m);
            if (why != "") { Emit(EvType.Message, Player.Id, text: why); return why; }
            int cx, cy;
            if (m.Port != null) { cx = m.Port.ArrivalX; cy = m.Port.ArrivalY; }
            else if (m.Entry != null) { cx = m.Entry[0]; cy = m.Entry[1]; }
            else return "Zona sem entrada.";
            return MoveTo(m, cx, cy, m.Name);
        }

        /// <summary>Conselheiro (Advise de 2008): a próxima dica para o nível e a % de EXP atuais (ou null). Marca como vista.</summary>
        public string NextAdvice()
        {
            var c = Player?.C;
            if (c == null || c.AdviseOff) return null;
            long need = Db.ExpNeeded(c.Level);
            int pct = need > 0 ? (int)(c.Exp * 100 / need) : 100;
            foreach (var t in Db.Advise)
                if (t.level == c.Level && t.pct <= pct && !c.AdviseSeen.Contains(t.id))
                {
                    c.AdviseSeen.Add(t.id);
                    return t.text;
                }
            return null;
        }

        string MoveTo(MapDef m, int cx, int cy, string name)
        {
            var c = Player.C;
            c.MapId = m.Id;
            var cc = Grid.CellCenter(cx, cy);   // o tamanho da célula é o mesmo em todos os mapas (como no CmdTravel)
            c.X = cc.x; c.Z = cc.z;
            c.Hp = Player.Hp; c.Mp = Player.Mp;
            Emit(EvType.Message, Player.Id, text: $"Indo para {name}...");
            Emit(EvType.Travel, Player.Id, value: m.Id);
            return "";
        }
    }
}
