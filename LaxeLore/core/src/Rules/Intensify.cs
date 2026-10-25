using System;
using System.Collections.Generic;
using System.Linq;
using LaxeLore.Core.Data;

namespace LaxeLore.Core.Rules
{
    /// <summary>Tipo de refino (tabela Intensify): o que a pedra melhora.</summary>
    public sealed class RefineType
    {
        public int Id, Code;
        public string Name = "", Target = "";
        /// <summary>Por nível exigido do item (1..78): bônus no refino máximo (mín., máx.).</summary>
        public Dictionary<int, (int a, int b)> Values = new Dictionary<int, (int, int)>();
    }

    public sealed class ItemSet
    {
        public int Id;
        public string Name = "";
        public List<string> Items = new List<string>();
        public List<(int pieces, int code, int value)> Bonus = new List<(int, int, int)>();
    }

    /// <summary>
    /// Refinamento de 2008 (Intensify + IntensifyMaterail) e conjuntos (SetItem).
    /// O nível de refino fica no próprio id do item no inventário/equipamento: "1111003+5.1"
    /// = item 1111003 refinado +5 em ataque físico (tipo 1). <see cref="GameDb.Item"/> ignora o sufixo.
    /// PROJETO (o servidor decidia): chance, custo em ouro, o que acontece na falha e como o bônus cresce.
    /// </summary>
    public static class Intensify
    {
        public const int MaxLevel = 11;
        /// <summary>PROJETO: chance de sucesso (%) para chegar a cada nível 1..11.</summary>
        public static readonly int[] Chance = { 0, 100, 100, 100, 90, 80, 70, 60, 50, 40, 30, 20 };
        /// <summary>PROJETO: ouro para refinar até o nível n.</summary>
        public static int Gold(int next) => 500 * next * next;

        public static (string baseId, int level, int type) Parse(string id)
        {
            var r = ItemRef.Parse(id);
            return (r.baseId, r.level, r.type);
        }

        /// <summary>Mesmo item com outro nível de refino (a durabilidade continua a mesma).</summary>
        public static string Make(string id, int level, int type)
        {
            var r = ItemRef.Parse(id);
            return ItemRef.Build(r.baseId, level, type, r.dur);
        }

        /// <summary>Tipos de refino que servem para o item (arma: ataque físico; cajado: mágico; armaduras e escudo: defesa, HP, MP).</summary>
        public static List<int> TypesFor(ItemDef it)
        {
            if (it == null) return new List<int>();
            if (it.Slot == "weapon") return new List<int> { it.Kind == "staff" ? 2 : 1 };
            if (it.Slot is "body" or "arms" or "feet" or "head" or "shield") return new List<int> { 3, 4, 5 };
            return new List<int>();
        }

        /// <summary>Bônus (código StateEffect, 0 fixo, valor) de um item refinado.</summary>
        public static IEnumerable<int[]> Bonus(GameDb db, string id)
        {
            var (bid, lv, ty) = Parse(id);
            if (lv <= 0 || !db.RefineTypes.TryGetValue(ty, out var rt)) yield break;
            var it = db.Item(bid);
            int key = Math.Clamp(it?.ReqLevel ?? 1, 1, 78);
            if (!rt.Values.TryGetValue(key, out var v)) yield break;
            float k = (float)lv / MaxLevel;
            switch (rt.Code)
            {
                case 13110: yield return new[] { 10051, 0, (int)Math.Round((v.a + v.b) * 0.5f * k) }; break;   // ataque físico
                case 13140: yield return new[] { 10054, 0, (int)Math.Round((v.a + v.b) * 0.5f * k) }; break;   // ataque mágico
                default: yield return new[] { rt.Code, 0, (int)Math.Round(v.a * k * (rt.Code == 10060 ? 1f : 3f)) }; break;   // defesa; HP/MP x3
            }
        }

        /// <summary>Bônus de conjunto pelas peças equipadas. PROJETO: ataque vem em décimos de %.</summary>
        public static IEnumerable<int[]> SetBonus(GameDb db, IEnumerable<string> equipped)
        {
            var ids = new HashSet<string>(equipped.Select(x => Parse(x).baseId));
            foreach (var s in db.ItemSets)
            {
                int n = s.Items.Count(ids.Contains);
                foreach (var b in s.Bonus.Where(b => n >= b.pieces))
                    yield return b.code == 10050 ? new[] { 10050, 1, Math.Max(1, b.value / 10) } : new[] { b.code, 0, b.value };
            }
        }

        public static string Describe(GameDb db, string id)
        {
            var (_, lv, ty) = Parse(id);
            if (lv <= 0) return "";
            var names = db.RefineTypes.TryGetValue(ty, out var rt) ? rt.Name : "?";
            var parts = Bonus(db, id).Select(e => $"{db.StatNames.GetValueOrDefault(e[0], e[0].ToString())} +{e[2]}");
            return $"Refino +{lv} ({names}): {string.Join(", ", parts)}";
        }
    }
}
