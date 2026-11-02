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
        /// <summary>
        /// ORIGINAL do Priston Tale (sinTrade.cpp, AgingOkPercent de 2008): chance de FALHA (%) pelo nível atual do item.
        /// Do +0 ao +4 nunca falha; depois 5, 10, 15, 20, 30, 35%. Chance[n] = sucesso (%) para chegar ao nível n.
        /// </summary>
        public static readonly int[] FailPct = { 0, 0, 0, 0, 0, 5, 10, 15, 20, 30, 35 };
        public static readonly int[] Chance = Enumerable.Range(0, MaxLevel + 1).Select(n => n == 0 ? 0 : 100 - FailPct[n - 1]).ToArray();

        /// <summary>
        /// ORIGINAL do Priston Tale: o que acontece na falha, pelo nível atual e um sorteio 0..99.
        /// Até +5 perde 1 nível; +6: 90% perde 1, senão 2; +7: 80% / 20%; +8: 70% perde 1, 15% perde 2, 15% o item se desfaz;
        /// +9: 60 / 20 / 20; +10: 50 / 20 / 30. Devolve quantos níveis perde (−1 = o item se desfaz).
        /// </summary>
        public static int FailLoss(int cur, int roll)
        {
            int one, two;
            switch (cur)
            {
                case 6: one = 90; two = 100; break;
                case 7: one = 80; two = 100; break;
                case 8: one = 70; two = 85; break;
                case 9: one = 60; two = 80; break;
                case 10: one = 50; two = 70; break;
                default: return 1;
            }
            return roll < one ? 1 : roll < two ? 2 : -1;
        }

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
            var (rt, rf) = Rarity.Of(id);
            return Rarity.With(ItemRef.Build(r.baseId, level, type, r.dur), rt, rf);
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
