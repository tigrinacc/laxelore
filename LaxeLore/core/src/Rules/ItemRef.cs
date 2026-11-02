using System;
using LaxeLore.Core.Data;

namespace LaxeLore.Core.Rules
{
    /// <summary>
    /// Id de um item no inventário/equipamento com o estado da própria peça:
    /// "1111003" (novo), "1111003+5.1" (refinado +5 em ataque físico), "1111003~12" (durabilidade 12),
    /// "1111003+5.1~12" (os dois). PROJETO: "*n.e" antes do "~" é a raridade (<see cref="Rarity"/>). <see cref="GameDb.Item"/> ignora os sufixos.
    /// </summary>
    public static class ItemRef
    {
        public static (string baseId, int level, int type, int dur) Parse(string id)
        {
            if (string.IsNullOrEmpty(id)) return (id, 0, 0, -1);
            id = Rarity.Split(id).rest;   // raridade (PROJETO) não entra aqui: Rarity.Of
            int dur = -1;
            int t = id.IndexOf('~');
            if (t >= 0)
            {
                if (!int.TryParse(id.Substring(t + 1), out dur)) dur = -1;
                id = id.Substring(0, t);
            }
            int p = id.IndexOf('+');
            if (p < 0) return (id, 0, 0, dur);
            var rest = id.Substring(p + 1).Split('.');
            int lv = int.TryParse(rest[0], out var l) ? l : 0;
            int ty = rest.Length > 1 && int.TryParse(rest[1], out var tt) ? tt : 0;
            return (id.Substring(0, p), lv, ty, dur);
        }

        public static string Build(string baseId, int level, int type, int dur)
            => baseId + (level > 0 ? $"+{level}.{type}" : "") + (dur >= 0 ? $"~{dur}" : "");

        public static string BaseId(string id) => Parse(id).baseId;

        /// <summary>Durabilidade atual e máxima (máxima 0 = o item não gasta).</summary>
        public static (int cur, int max) Durability(GameDb db, string id)
        {
            var it = db.Item(id);
            int max = it != null && it.IsEquip && it.Durability > 0 && it.Durability < 10000 ? it.Durability : 0;
            if (max == 0) return (0, 0);
            int d = Parse(id).dur;
            return (d < 0 ? max : Math.Min(d, max), max);
        }

        public static bool Broken(GameDb db, string id)
        {
            var (cur, max) = Durability(db, id);
            return max > 0 && cur <= 0;
        }

        /// <summary>Mesmo item com outra durabilidade (cheia = sem sufixo).</summary>
        public static string WithDurability(GameDb db, string id, int cur)
        {
            var (b, lv, ty, _) = Parse(id);
            var (_, max) = Durability(db, id);
            var (rt, rf) = Rarity.Of(id);
            return Rarity.With(Build(b, lv, ty, max == 0 || cur >= max ? -1 : Math.Max(0, cur)), rt, rf);
        }
    }
}
