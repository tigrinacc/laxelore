using System;
using System.Linq;
using System.Collections.Generic;
using LaxeLore.Core.Data;

namespace LaxeLore.Core.Rules
{
    /// <summary>Índices dos 5 atributos (mesma ordem no dCHARACTER_STATE e no MONSTER_S).</summary>
    public static class Attr
    {
        public const int Str = 0, Health = 1, Agi = 2, Int = 3, Spirit = 4;
        public static readonly string[] NamesPt = { "Força", "Vitalidade", "Agilidade", "Inteligência", "Espírito" };
    }

    /// <summary>Ficha de combate calculada (jogador ou monstro).</summary>
    public sealed class Sheet
    {
        public float MaxHp, MaxMp, DmgMin, DmgMax, Defense, AttackRating, DefenseRating;
        public float Crit, Block, Speed = 1, Range = 1.6f, HpRegen, MpRegen;
        /// <summary>Do equipamento: ataque mágico, absorção (tira dano fixo), evasão (%), carga, movimento (%).</summary>
        public float MagicPower, Absorb, Evasion, CarryLimit, MoveBonusPct;
        public float[] Resist = new float[4];
        // bônus temporários de skills (Battle Cry etc.) já somados
        public float DamageBonusPct, DefenseBonusPct;
    }

    public struct HitResult
    {
        public bool Hit, Crit, Block;
        public int Damage;
        public override string ToString() => Hit ? (Block ? "block" : $"{Damage}{(Crit ? "!" : "")}") : "miss";
    }

    /// <summary>
    /// Fórmulas de combate. ORIGINAL = veio do jogo; PROJETO = criado no LaxeLore porque o
    /// servidor original (que fazia essas contas) não existe mais. Veja docs/FORMULAS.md.
    /// Todos os coeficientes ficam em <see cref="F"/>.
    /// </summary>
    public static class Formulas
    {
        public static class F
        {
            public static float HpBase = 20, HpPerHealth = 3, HpPerStr = 1, HpPerLevel = 6;
            public static float MpBase = 10, MpPerInt = 2, MpPerSpirit = 2, MpPerLevel = 2;
            public static float MonHpBase = 10, MonHpPerHealth = 2, MonHpPerLevel = 6;
            public static float DmgAttrDiv = 4, DmgLevelDiv = 3, UnarmedMin = 1, UnarmedMax = 2;
            public static float DefK = 3, DefPerAgi = 0.2f, DefPerLevel = 1;
            public static float ArPerAgi = 2, ArPerLevel = 3, DrPerAgi = 1, DrPerLevel = 2, DrK = 0.5f;
            public static float HitMin = 0.30f, HitMax = 0.97f;
            public static float CritBase = 0.05f, CritPerAgi = 0.001f, CritMult = 1.5f;
            public static float BlockPerValue = 0.01f, BlockPerAgi = 0.0005f;
            public static float UnarmedSpeed = 1000, RangeMPerUnit = 0.55f, MeleeMinM = 1.6f;
            public static float MonAttackInterval = 1.7f;
            public static float HpRegen = 0.4f, HpRegenPerHealth = 0.04f, MpRegen = 0.5f, MpRegenPerSpirit = 0.08f;
            public static float DropChance = 0.35f, DropEquipShare = 0.30f, DropMpShare = 0.25f;
            public static float SellRatio = 0.25f;            // loja compra de volta por 25% do preço
            public static float MagicPerInt = 0.5f;            // magia: valor da skill + Int/2
            public static float CarryBase = 60, CarryPerStr = 2, CarryPerHealth = 1, CarryPerLevel = 2;   // limite de peso
            public static float EvasionMax = 0.5f;             // evasão dos amuletos: no máximo 50%
            public static float ItemRegenK = 0.1f;             // "Regeneração de HP/MP +N" dos anéis 2008: N/10 por segundo (PROJETO)
        }

        /// <summary>ORIGINAL (cliente, SC_bStatModifiedInfo): dispersão do dano mágico.</summary>
        public static (float min, float max) MagicSpread(float baseDmg)
        {
            int spread = (int)(baseDmg * 0.2f + 1f);
            return (Math.Max(1f, baseDmg - spread), baseDmg + spread);
        }

        public static int WeaponAttr(ItemDef w)
        {
            if (w == null) return Attr.Str;
            switch (w.Kind)
            {
                case "bow": case "crossbow": case "javelin": return Attr.Agi;
                case "staff": return Attr.Int;
                default: return Attr.Str;
            }
        }

        public static Sheet Make(GameDb db, int[] a, int level, IDictionary<string, string> equip, bool monster,
                                 float dmgBonusPct = 0, float defBonusPct = 0, float masteryPct = 0)
        {
            equip.TryGetValue("weapon", out var wid);
            equip.TryGetValue("shield", out var sid);
            var w = db.Item(wid);
            var sh = db.Item(sid);
            float defense = 0, hpBonus = 0, mpBonus = 0, ar = 0, magic = 0, absorb = 0, avoid = 0, carry = 0, crit = 0, move = 0;
            float hpRegen = 0, mpRegen = 0, itemDmgPct = 0, itemDefPct = 0;
            var resist = new float[4];
            // atributos extras do equipamento (cliente 2008) entram antes de tudo
            var eqAttrs = (int[])a.Clone();
            foreach (var kv in equip)
                if (db.Item(kv.Value) is ItemDef ia)
                    for (int i = 0; i < 5 && i < eqAttrs.Length; i++) eqAttrs[i] += ia.AttrBonus[i];
            a = eqAttrs;
            foreach (var kv in equip)
            {
                var it = db.Item(kv.Value);
                if (it == null) continue;
                defense += it.Defense;
                crit += it.Crit; move += it.MoveSpeed; hpRegen += it.HpRegen; mpRegen += it.MpRegen;
                itemDmgPct += it.DamagePct; itemDefPct += it.DefensePct;
                hpBonus += it.AddHp; mpBonus += it.AddMp;
                ar += it.AttackRating; magic += it.Magic; absorb += it.Absorb; avoid += it.Avoid; carry += it.Carry;
                for (int i = 0; i < 4; i++) resist[i] += it.Resist[i];
                switch (it.BonusType)
                {
                    case 1: ar += it.BonusValue; break;
                    case 2: move += it.BonusValue; break;
                    case 4: crit += it.BonusValue; break;
                }
            }
            var s = new Sheet();
            s.MagicPower = magic; s.Absorb = absorb; s.Evasion = avoid; s.Resist = resist; s.MoveBonusPct = move;
            s.CarryLimit = F.CarryBase + a[Attr.Str] * F.CarryPerStr + a[Attr.Health] * F.CarryPerHealth + level * F.CarryPerLevel + carry;
            if (monster)
                s.MaxHp = F.MonHpBase + a[Attr.Health] * F.MonHpPerHealth + level * F.MonHpPerLevel;
            else
                s.MaxHp = F.HpBase + a[Attr.Health] * F.HpPerHealth + a[Attr.Str] * F.HpPerStr + (level - 1) * F.HpPerLevel + hpBonus;
            s.MaxMp = F.MpBase + a[Attr.Int] * F.MpPerInt + a[Attr.Spirit] * F.MpPerSpirit + (level - 1) * F.MpPerLevel + mpBonus;
            float bonus = a[WeaponAttr(w)] / F.DmgAttrDiv + level / F.DmgLevelDiv;
            if (w == null) { s.DmgMin = F.UnarmedMin + bonus; s.DmgMax = F.UnarmedMax + bonus; }
            else if (w.Kind == "staff")
            {
                var mm = MagicSpread((w.AtkMin + w.AtkMax) * 0.5f + bonus);
                s.DmgMin = mm.min; s.DmgMax = mm.max;
            }
            else { s.DmgMin = w.AtkMin + bonus; s.DmgMax = w.AtkMax + bonus; }
            float mult = 1f + (dmgBonusPct + masteryPct + itemDmgPct) / 100f;
            s.DmgMin *= mult; s.DmgMax *= mult;
            s.DamageBonusPct = dmgBonusPct; s.DefenseBonusPct = defBonusPct;
            s.Defense = (defense + a[Attr.Agi] * F.DefPerAgi + level * F.DefPerLevel) * (1f + (defBonusPct + itemDefPct) / 100f);
            s.AttackRating = a[Attr.Agi] * F.ArPerAgi + level * F.ArPerLevel + ar;
            s.DefenseRating = a[Attr.Agi] * F.DrPerAgi + level * F.DrPerLevel + defense;
            s.Crit = F.CritBase + a[Attr.Agi] * F.CritPerAgi + crit / 100f;
            s.Block = sh != null ? sh.Block * F.BlockPerValue + a[Attr.Agi] * F.BlockPerAgi : 0f;
            s.Speed = (w != null && w.Speed > 0 ? w.Speed : F.UnarmedSpeed) / 1000f;
            s.Range = Math.Max(F.MeleeMinM, (w != null ? w.Range : 0) * F.RangeMPerUnit);
            s.HpRegen = F.HpRegen + a[Attr.Health] * F.HpRegenPerHealth + hpRegen * F.ItemRegenK;
            s.MpRegen = F.MpRegen + a[Attr.Spirit] * F.MpRegenPerSpirit + mpRegen * F.ItemRegenK;
            s.MaxHp = (float)Math.Round(s.MaxHp); s.MaxMp = (float)Math.Round(s.MaxMp);
            s.DmgMin = (float)Math.Round(s.DmgMin); s.DmgMax = (float)Math.Round(s.DmgMax);
            return s;
        }

        /// <summary>Resolve um golpe. damageMult multiplica o dano (skills: Smash = 1 + valor/100).</summary>
        public static HitResult Roll(Sheet att, Sheet def, Random rng, float damageMult = 1f, bool alwaysHit = false, bool noBlock = false)
        {
            var r = new HitResult();
            float ar = att.AttackRating, dr = def.DefenseRating * F.DrK;
            float chance = Math.Max(F.HitMin, Math.Min(F.HitMax, ar / Math.Max(ar + dr, 1f)));
            chance *= 1f - Math.Min(F.EvasionMax, def.Evasion / 100f);
            if (!alwaysHit && rng.NextDouble() > chance) return r;
            r.Hit = true;
            if (!noBlock && rng.NextDouble() < def.Block) { r.Block = true; return r; }
            float dmg = att.DmgMin + (float)rng.NextDouble() * (att.DmgMax - att.DmgMin);
            dmg *= damageMult;
            if (rng.NextDouble() < att.Crit) { r.Crit = true; dmg *= F.CritMult; }
            dmg = dmg * 100f / (100f + def.Defense * F.DefK) - def.Absorb;
            r.Damage = Math.Max(1, (int)Math.Round(dmg));
            return r;
        }

        /// <summary>Dano mágico de skill: valor da skill + Int/2, com a dispersão original, menos defesa.</summary>
        public static HitResult MagicRoll(float skillValue, int intel, Sheet def, Random rng, float magicPower = 0)
        {
            var mm = MagicSpread(skillValue + intel * F.MagicPerInt + magicPower);
            float dmg = mm.min + (float)rng.NextDouble() * (mm.max - mm.min);
            dmg = dmg * 100f / (100f + def.Defense * F.DefK * 0.5f);
            return new HitResult { Hit = true, Damage = Math.Max(1, (int)Math.Round(dmg)) };
        }

        /// <summary>
        /// ORIGINAL (ITEM_N +8): nível exigido. PROJETO: cada linha de armadura (pesada, leve, robe) é de um
        /// grupo de classes (ItemDef.Classes). baseClass = 0 ignora a classe.
        /// </summary>
        public static string CanEquip(ItemDef it, int level, int[] attrs, int baseClass = 0)
        {
            if (it == null || !it.IsEquip) return "não é equipável";
            if (level < it.ReqLevel) return $"requer nível {it.ReqLevel}";
            if (baseClass > 0 && it.Classes.Count > 0 && !it.Classes.Contains(baseClass)) return "não é para a sua classe";
            return "";
        }

        /// <summary>PROJETO: o MONSTER_S não tem tabela de drop (os itens em +60 são o que o monstro veste).</summary>
        public static List<string> RollDrops(GameDb db, MonsterDef m, Random rng)
        {
            var outp = new List<string>();
            if (rng.NextDouble() > F.DropChance) return outp;
            double roll = rng.NextDouble();
            int lvl = m.Level;
            if (roll < F.DropEquipShare)
            {
                var pool = new List<string>();
                foreach (var e in m.Equip.Values)
                    if (db.Items.TryGetValue(e, out var it) && it.Icon != "") pool.Add(e);
                if (pool.Count == 0)
                    foreach (var it in db.Items.Values)
                    {
                        if (!it.IsEquip || it.Slot == "sheltom" || it.Icon == "") continue;
                        bool cheap = it.Price <= 800 + lvl * 400;
                        if (it.ReqLevel <= lvl + 2 && it.ReqLevel >= lvl - 6 && (it.ReqLevel > 0 || cheap) &&
                            (it.Slot != "weapon" || it.Model != ""))
                            pool.Add(it.Id);
                    }
                if (pool.Count > 0) { outp.Add(pool[rng.Next(pool.Count)]); return outp; }
            }
            // poção pela faixa de nível (a mais barata, a média ou a melhor do tipo)
            int grade = lvl < 12 ? 0 : (lvl < 30 ? 1 : 2);
            string kind = roll < F.DropEquipShare + F.DropMpShare ? "mana potion" : "health potion";
            var pots = db.Items.Values.Where(i => i.IsPotion && i.Kind == kind && i.Icon != "").OrderBy(i => i.Price).ToList();
            if (pots.Count > 0) outp.Add(pots[Math.Min(grade, pots.Count - 1)].Id);
            return outp;
        }
    }
}
