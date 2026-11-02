using System;
using System.Collections.Generic;
using LaxeLore.Core.Data;

namespace LaxeLore.Core.Rules
{
    /// <summary>
    /// PROJETO: raridade dos equipamentos dropados (comum, raro, épico, lendário). Fica no próprio id da peça,
    /// depois do refino: "1111003*2" (épico), "1111003+5.1*3.4~12" (lendário com o efeito 4, refinado e gasto),
    /// "…*2.n.73" (épico, sem efeito, qualidade 73: os bônus variam de 0,75× a 1,25× conforme a qualidade sorteada).
    /// Cada nível soma uma porcentagem dos status base da peça; o lendário de arma ainda pode vir com um efeito.
    /// </summary>
    public static class Rarity
    {
        public const int Common = 0, Rare = 1, Epic = 2, Legendary = 3;
        public static readonly string[] Names = { "Comum", "Raro", "Épico", "Lendário" };
        /// <summary>Cores (RGB 0..1) de nome, moldura e brilho no chão.</summary>
        public static readonly float[][] Colors =
        {
            new[] { 0.92f, 0.9f, 0.85f }, new[] { 0.3f, 0.62f, 1f }, new[] { 0.72f, 0.36f, 1f }, new[] { 1f, 0.62f, 0.12f },
        };
        /// <summary>Quanto dos status base a peça ganha em cada nível.</summary>
        public static readonly float[] StatPct = { 0f, 0.12f, 0.25f, 0.42f };

        /// <summary>Efeitos aleatórios das armas lendárias: nome, descrição e o StateEffect que aplicam.</summary>
        public static readonly (string name, string desc, int[] state)[] Effects =
        {
            ("Fúria", "+6% de chance de crítico", new[] { 10100, 0, 6 }),
            ("Celeridade", "ataques 10% mais rápidos", new[] { 10160, 1, -10 }),
            ("Precisão", "+20% de taxa de acerto", new[] { 10110, 1, 20 }),
            ("Vigor", "+10% de HP máximo", new[] { 10190, 1, 10 }),
            ("Vendaval", "+10% de velocidade de movimento", new[] { 10170, 0, 10 }),
            ("Selvageria", "+8% de dano", new[] { 10050, 1, 8 }),
        };

        static readonly HashSet<string> Slots = new HashSet<string> { "weapon", "shield", "body", "arms", "feet", "head", "amulet", "ring", "belt" };
        public static bool CanHave(ItemDef it) => it != null && Slots.Contains(it.Slot);

        /// <summary>Qualidade sorteada (0..99) do trecho "*t.e.q", ou -1 (sem sorteio = bônus normal).</summary>
        public static int QualityOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            int a = id.IndexOf('*');
            if (a < 0) return -1;
            int b = id.IndexOf('~', a);
            var p = (b < 0 ? id.Substring(a + 1) : id.Substring(a + 1, b - a - 1)).Split('.');
            return p.Length > 2 && int.TryParse(p[2], out var q) ? Math.Clamp(q, 0, 99) : -1;
        }

        /// <summary>Multiplicador dos bônus pela qualidade: 0,75× (0) a 1,25× (99); sem qualidade = 1×.</summary>
        public static float QualityMult(int q) => q < 0 ? 1f : 0.75f + q / 99f * 0.5f;

        /// <summary>(nível, efeito lendário ou -1) de um id.</summary>
        public static (int tier, int effect) Of(string id)
        {
            var (_, t, e) = Split(id);
            return (t, e);
        }

        /// <summary>Separa o trecho "*n.e" do id: (id sem ele, nível, efeito).</summary>
        public static (string rest, int tier, int effect) Split(string id)
        {
            if (string.IsNullOrEmpty(id)) return (id, 0, -1);
            int a = id.IndexOf('*');
            if (a < 0) return (id, 0, -1);
            int b = id.IndexOf('~', a);
            string seg = b < 0 ? id.Substring(a + 1) : id.Substring(a + 1, b - a - 1);
            string rest = id.Substring(0, a) + (b < 0 ? "" : id.Substring(b));
            var p = seg.Split('.');
            int t = int.TryParse(p[0], out var tt) ? Math.Clamp(tt, 0, Legendary) : 0;
            int e = p.Length > 1 && int.TryParse(p[1], out var ee) && ee >= 0 && ee < Effects.Length ? ee : -1;
            return (rest, t, e);
        }

        public static string Suffix(int tier, int effect, int quality = -1)
            => tier <= 0 ? "" : "*" + tier + (effect >= 0 || quality >= 0 ? "." + (effect >= 0 ? effect.ToString() : "n") : "") + (quality >= 0 ? "." + quality : "");

        /// <summary>Mesmo item com outra raridade (põe o trecho antes da durabilidade).</summary>
        public static string With(string id, int tier, int effect = -1, int quality = -1)
        {
            var (rest, _, _) = Split(id);
            int d = rest.IndexOf('~');
            string suf = Suffix(tier, effect, quality);
            return d < 0 ? rest + suf : rest.Substring(0, d) + suf + rest.Substring(d);
        }

        /// <summary>Sorteia a raridade de uma peça que caiu (chefes e elites têm mais chance).</summary>
        public static string Roll(GameDb db, string id, Random rng, bool boss = false, bool elite = false)
        {
            if (!CanHave(db.Item(id))) return id;
            double r = rng.NextDouble();
            double leg = boss ? 0.08 : elite ? 0.03 : 0.012, epi = boss ? 0.22 : elite ? 0.1 : 0.05, rar = boss ? 0.45 : elite ? 0.3 : 0.2;
            int tier = r < leg ? Legendary : r < leg + epi ? Epic : r < leg + epi + rar ? Rare : Common;
            int fx = -1;
            if (tier == Legendary && db.Item(id)?.Slot == "weapon" && rng.NextDouble() < 0.7) fx = rng.Next(Effects.Length);
            return With(id, tier, fx, tier > 0 ? rng.Next(100) : -1);   // status sorteados (qualidade)
        }

        /// <summary>Bônus (StateEffect) da raridade: parte dos status base da peça e, no lendário, o efeito.</summary>
        public static IEnumerable<int[]> Bonus(GameDb db, string id)
        {
            var (tier, fx) = Of(id);
            if (tier <= 0) yield break;
            var it = db.Item(id);
            if (it == null) yield break;
            float k = StatPct[tier] * QualityMult(QualityOf(id));
            if (it.Slot == "weapon")
            {
                if (it.Kind == "staff" || it.Magic > 0) { int m = (int)Math.Round(Math.Max(it.Magic, (it.AtkMin + it.AtkMax) * 0.5f) * k); if (m > 0) yield return new[] { 10054, 0, m }; }
                if (it.Kind != "staff") { int d = (int)Math.Round((it.AtkMin + it.AtkMax) * 0.5f * k); if (d > 0) yield return new[] { 10051, 0, Math.Max(1, d) }; }
                int arb = (int)Math.Round(it.AttackRating * k);
                if (arb > 0) yield return new[] { 10110, 0, arb };
            }
            else if (it.Defense > 0 || it.Block > 0 || it.Absorb > 0)
            {
                int d = (int)Math.Round(Math.Max(it.Defense, 4 + it.ReqLevel * 0.6f) * k);
                if (d > 0) yield return new[] { 10061, 0, d };
                yield return new[] { 10190, 0, (int)Math.Round((10 + it.ReqLevel * 2) * k * 2) };
            }
            else
            {
                // acessórios: HP e MP pelo nível da peça
                yield return new[] { 10190, 0, (int)Math.Round((15 + it.ReqLevel * 3) * k * 2) };
                yield return new[] { 10200, 0, (int)Math.Round((10 + it.ReqLevel * 2) * k * 2) };
            }
            if (tier == Legendary && fx >= 0) yield return (int[])Effects[fx].state.Clone();
        }

        /// <summary>Linhas para a dica do item.</summary>
        public static List<string> Describe(GameDb db, string id)
        {
            var o = new List<string>();
            var (tier, fx) = Of(id);
            if (tier <= 0) return o;
            foreach (var e in Bonus(db, id))
            {
                if (tier == Legendary && fx >= 0 && e[0] == Effects[fx].state[0] && e[1] == Effects[fx].state[1] && e[2] == Effects[fx].state[2]) continue;
                o.Add($"{db.StatNames.GetValueOrDefault(e[0], e[0].ToString())} +{e[2]}{(e[1] == 1 ? "%" : "")}");
            }
            if (tier == Legendary && fx >= 0) o.Add($"★ {Effects[fx].name}: {Effects[fx].desc}");
            int q = QualityOf(id);
            if (q >= 0) o.Add($"Qualidade {q}% (bônus ×{QualityMult(q):0.00})");
            return o;
        }

        /// <summary>Preço de venda: raro 1,5×, épico 2,5×, lendário 5×.</summary>
        public static float PriceMult(string id) => Of(id).tier switch { 1 => 1.5f, 2 => 2.5f, 3 => 5f, _ => 1f };
    }
}
