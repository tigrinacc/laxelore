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
        /// <summary>PROJETO: garra nas duas mãos.</summary>
        public bool DualWield;
        /// <summary>Do equipamento: ataque mágico, absorção (tira dano fixo), evasão (%), carga, movimento (%).</summary>
        public float MagicPower, Absorb, Evasion, CarryLimit, MoveBonusPct;
        public float[] Resist = new float[4];
        // bônus temporários de skills (Battle Cry etc.) já somados
        public float DamageBonusPct, DefenseBonusPct;
        /// <summary>Nível e lado (monstro ou jogador): as tabelas do Priston Tale ajustam acerto, crítico e bloqueio pela diferença de nível.</summary>
        public int Level;
        public bool IsMonster;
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
            /// <summary>PROJETO: garra nas duas mãos (Blade Runner): ataque esse tanto % mais rápido.</summary>
            public static float DualClawSpeedPct = 25;
            public static float UnarmedSpeed = 1000, RangeMPerUnit = 0.55f, MeleeMinM = 1.6f;
            public static float RangedMPerUnit = 1.2f;          // arco 10 → 12 m, lança 7,5 → 9 m (PROJETO: o 0,55 deixava o arco com 5,5 m)
            public static float MonAttackInterval = 1.7f;
            public static float HpRegen = 0.4f, HpRegenPerHealth = 0.04f, MpRegen = 0.5f, MpRegenPerSpirit = 0.08f;
            public static float DropChance = 0.35f, DropEquipShare = 0.30f, DropMpShare = 0.25f;
            /// <summary>PROJETO: chance de um monstro deixar um Fragmento do Orbe da Memória (3 viram um Orbe no Artesão).</summary>
            public static float MemoryShardChance = 0.02f;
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

        /// <summary>Ficha de um monstro (com os multiplicadores das elites, PROJETO).</summary>
        public static Sheet MakeMonster(GameDb db, MonsterDef def, IDictionary<string, string> equip)
        {
            var s = Make(db, def.Attrs, def.Level, equip, true);
            if (def.DmgMult != 1) { s.DmgMin = (float)Math.Round(s.DmgMin * def.DmgMult); s.DmgMax = (float)Math.Round(s.DmgMax * def.DmgMult); }
            if (def.HpMult != 1) s.MaxHp = (float)Math.Round(s.MaxHp * def.HpMult);
            return s;
        }

        public static Sheet Make(GameDb db, int[] a, int level, IDictionary<string, string> equip, bool monster,
                                 float dmgBonusPct = 0, float defBonusPct = 0, float masteryPct = 0,
                                 IEnumerable<int[]> states = null)
        {
            equip.TryGetValue("weapon", out var wid);
            equip.TryGetValue("shield", out var sid);
            // peça quebrada (durabilidade 0) não conta
            var w = ItemRef.Broken(db, wid) ? null : db.Item(wid);
            var sh = ItemRef.Broken(db, sid) ? null : db.Item(sid);
            // PROJETO: garra na mão esquerda (Blade Runner): soma os status da peça, mas não é escudo (sem bloqueio)
            bool dualClaw = w?.Kind == "claw" && sh?.Kind == "claw";
            if (sh != null && sh.Slot != "shield") sh = null;
            float defense = 0, hpBonus = 0, mpBonus = 0, ar = 0, magic = 0, absorb = 0, avoid = 0, carry = 0, crit = 0, move = 0;
            float hpRegen = 0, mpRegen = 0, itemDmgPct = 0, itemDefPct = 0;
            var resist = new float[4];
            // atributos extras do equipamento (cliente 2008) entram antes de tudo
            var eqAttrs = (int[])a.Clone();
            foreach (var kv in equip)
                if (!ItemRef.Broken(db, kv.Value) && db.Item(kv.Value) is ItemDef ia)
                    for (int i = 0; i < 5 && i < eqAttrs.Length; i++) eqAttrs[i] += ia.AttrBonus[i];
            // atributos por efeito (comida de 2008: chás): 10000 Força, 10020 Vitalidade, 10010 Agilidade, 10030 Inteligência, 10040 Espírito
            if (states != null)
                foreach (var e in states)
                {
                    if (e == null || e.Length < 3) continue;
                    int ai = e[0] switch { 10000 => 0, 10020 => 1, 10010 => 2, 10030 => 3, 10040 => 4, _ => -1 };
                    if (ai >= 0 && ai < eqAttrs.Length) eqAttrs[ai] += e[2];
                }
            a = eqAttrs;
            foreach (var kv in equip)
            {
                var it = db.Item(kv.Value);
                if (it == null || ItemRef.Broken(db, kv.Value)) continue;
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
            // efeitos de skill de 2008 (passivas e fortalecimentos): (código StateEffect, 0 fixo / 1 %, valor)
            float dmgFlat = 0, magicPct = 0, arPct = 0, hpPct = 0, mpPct = 0, speedPct = 0, regenHpPct = 0, regenMpPct = 0, blockAdd = 0, rangeAdd = 0;
            if (states != null)
            {
                bool ranged = w != null && (w.Kind == "bow" || w.Kind == "crossbow" || w.Kind == "javelin");
                bool melee = w == null || (!ranged && w.Kind != "staff");
                foreach (var e in states)
                {
                    if (e == null || e.Length < 3) continue;
                    bool pct = e[1] == 1; float v = e[2];
                    switch (e[0])
                    {
                        case 10050: case 10051: if (pct) itemDmgPct += v; else dmgFlat += v; break;
                        case 10052: if (melee) { if (pct) itemDmgPct += v; else dmgFlat += v; } break;
                        case 10053: if (ranged) { if (pct) itemDmgPct += v; else dmgFlat += v; } break;
                        case 10054: if (pct) magicPct += v; else magic += v; break;
                        case 10060: case 10061: if (pct) itemDefPct += v; else defense += v; break;
                        case 10100: crit += v; break;
                        case 10110: if (pct) arPct += v; else ar += v; break;
                        case 10120: avoid += v; break;
                        case 10150: blockAdd += v / 100f; break;
                        case 10160: speedPct += v; break;
                        case 10170: move += v; break;
                        case 10180: rangeAdd += v * 0.3f; break;   // Hawk Eye: +0,3 m por ponto
                        case 10190: if (pct) hpPct += v; else hpBonus += v; break;
                        case 10200: if (pct) mpPct += v; else mpBonus += v; break;
                        case 10210: if (pct) regenHpPct += v; else hpRegen += v; break;
                        case 10220: if (pct) regenMpPct += v; else mpRegen += v; break;
                        case 10330: carry += v; break;
                    }
                }
            }
            var s = new Sheet { Level = level, IsMonster = monster };
            s.MagicPower = magic * (1f + magicPct / 100f); s.Absorb = absorb; s.Evasion = avoid; s.Resist = resist; s.MoveBonusPct = move;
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
            s.DmgMin += dmgFlat; s.DmgMax += dmgFlat;
            float mult = 1f + (dmgBonusPct + masteryPct + itemDmgPct) / 100f;
            s.DmgMin *= mult; s.DmgMax *= mult;
            s.DamageBonusPct = dmgBonusPct; s.DefenseBonusPct = defBonusPct;
            s.Defense = (defense + a[Attr.Agi] * F.DefPerAgi + level * F.DefPerLevel) * (1f + (defBonusPct + itemDefPct) / 100f);
            s.AttackRating = (a[Attr.Agi] * F.ArPerAgi + level * F.ArPerLevel + ar) * (1f + arPct / 100f);
            s.DefenseRating = a[Attr.Agi] * F.DrPerAgi + level * F.DrPerLevel + defense;
            s.Crit = F.CritBase + a[Attr.Agi] * F.CritPerAgi + crit / 100f;
            s.Block = (sh != null ? sh.Block * F.BlockPerValue + a[Attr.Agi] * F.BlockPerAgi : 0f) + (sh != null || (w?.TwoHanded ?? false) ? blockAdd : 0f);
            // 10160 é atraso de ataque: negativo = mais rápido (Two-Hand Sword Expert -1%, Rage Burn -10%)
            s.Speed = (w != null && w.Speed > 0 ? w.Speed : F.UnarmedSpeed) / 1000f * (1f - speedPct / 100f);
            if (dualClaw) s.Speed *= 1f + F.DualClawSpeedPct / 100f;
            s.DualWield = dualClaw;
            bool rangedW = w != null && (w.Kind == "bow" || w.Kind == "crossbow" || w.Kind == "javelin");
            s.Range = Math.Max(F.MeleeMinM, (w != null ? w.Range : 0) * (rangedW ? F.RangedMPerUnit : F.RangeMPerUnit)) + rangeAdd;
            s.HpRegen = (F.HpRegen + a[Attr.Health] * F.HpRegenPerHealth + hpRegen * F.ItemRegenK) * (1f + regenHpPct / 100f);
            s.MpRegen = (F.MpRegen + a[Attr.Spirit] * F.MpRegenPerSpirit + mpRegen * F.ItemRegenK) * (1f + regenMpPct / 100f);
            s.MaxHp *= 1f + hpPct / 100f; s.MaxMp *= 1f + mpPct / 100f;
            s.MaxHp = (float)Math.Round(s.MaxHp); s.MaxMp = (float)Math.Round(s.MaxMp);
            s.DmgMin = (float)Math.Round(s.DmgMin); s.DmgMax = (float)Math.Round(s.DmgMax);
            return s;
        }

        /// <summary>Resolve um golpe. damageMult multiplica o dano (skills: Smash = 1 + valor/100).</summary>
        /// <summary>
        /// ORIGINAL do Priston Tale (motor de origem do LaxeLore; sinbaram/sinTable.h): tabela de acerto.
        /// Entrada = (taxa de acerto − defesa) × fator; saída = % de acerto. Abaixo de −190 → 50%, acima de 2100 → 95%.
        /// </summary>
        public static readonly int[,] AccuracyTable =
        {
            { -380, 50 }, { -360, 51 }, { -340, 52 }, { -320, 53 }, { -300, 54 }, { -280, 55 }, { -260, 56 }, { -240, 57 },
            { -220, 58 }, { -200, 59 }, { -180, 60 }, { -160, 61 }, { -140, 62 }, { -120, 63 }, { -100, 64 }, { -80, 65 },
            { -60, 66 }, { -40, 67 }, { -20, 68 }, { 0, 69 }, { 10, 70 }, { 20, 71 }, { 30, 72 }, { 40, 73 }, { 50, 74 },
            { 60, 75 }, { 70, 76 }, { 80, 77 }, { 90, 78 }, { 100, 79 }, { 110, 80 }, { 120, 81 }, { 150, 82 }, { 190, 83 },
            { 240, 84 }, { 300, 85 }, { 370, 86 }, { 450, 87 }, { 540, 88 }, { 640, 89 }, { 750, 90 }, { 950, 91 },
            { 1300, 92 }, { 1600, 93 }, { 2000, 94 }, { 2500, 95 },
        };

        public static int AccuracyFromTable(float acr)
        {
            if (acr < -190) return 50;
            if (acr > 2100) return 95;
            for (int i = 0; i < AccuracyTable.GetLength(0) - 1; i++)
                if (acr >= AccuracyTable[i, 0] && acr <= AccuracyTable[i + 1, 0]) return AccuracyTable[i + 1, 1];
            return 50;
        }

        /// <summary>
        /// ORIGINAL do Priston Tale (sinGetAccuracy / sinGetMonsterAccuracy): chance de acerto em %.
        /// Jogador → alvo: tabela((acerto − defesa) × 1,4) − (nível do alvo − meu nível) × 0,28.
        /// Monstro → jogador: tabela((acerto − defesa) × 2) − (nível do jogador − nível do monstro) × 0,5. Sempre entre 30 e 95%.
        /// A escala de acerto/defesa é a do LaxeLore (PROJETO, ver F).
        /// </summary>
        public static float HitChance(Sheet att, Sheet def)
        {
            float diff = att.AttackRating - def.DefenseRating * F.DrK;
            float pct = att.IsMonster
                ? AccuracyFromTable(diff * 2f) - (def.Level - att.Level) * 0.5f
                : AccuracyFromTable(diff * 1.4f) - (def.Level - att.Level) * 0.28f;
            return Math.Max(30f, Math.Min(95f, pct)) / 100f;
        }

        /// <summary>ORIGINAL do Priston Tale (sinGetCritical): crítico + (meu nível − nível do alvo) × 0,25, no máximo 70%.</summary>
        public static float CritChance(Sheet att, Sheet def) => Math.Max(0f, Math.Min(0.70f, att.Crit + (att.Level - def.Level) * 0.0025f));

        /// <summary>ORIGINAL do Priston Tale (sinGetBlockRating): bloqueio + (meu nível − nível do atacante) × 0,25.</summary>
        public static float BlockChance(Sheet def, Sheet att) => def.Block <= 0 ? 0 : Math.Max(0f, def.Block + (def.Level - att.Level) * 0.0025f);

        public static HitResult Roll(Sheet att, Sheet def, Random rng, float damageMult = 1f, bool alwaysHit = false, bool noBlock = false)
        {
            var r = new HitResult();
            float chance = HitChance(att, def);
            chance *= 1f - Math.Min(F.EvasionMax, def.Evasion / 100f);
            if (!alwaysHit && rng.NextDouble() > chance) return r;
            r.Hit = true;
            if (!noBlock && rng.NextDouble() < BlockChance(def, att)) { r.Block = true; return r; }
            float dmg = att.DmgMin + (float)rng.NextDouble() * (att.DmgMax - att.DmgMin);
            dmg *= damageMult;
            if (rng.NextDouble() < CritChance(att, def)) { r.Crit = true; dmg *= F.CritMult; }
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
        /// <summary>
        /// Armas permitidas de uma skill de 2008 (SKILL_N +184): bits 1-3 mãos (uma, duas, duas armas),
        /// bits 4-12 tipo (espada, machado, maça/martelo, garra, foice, lança, arco, cajado, escudo).
        /// </summary>
        /// <summary>
        /// Skills de 2007: o campo de arma da tabela (1 espada, 2 machado, 3 maça/martelo, 4 garra, 5 foice, 6 escudo,
        /// 7 arco/besta, 8 cajado, 11 dardo; 13, 15 e 16 = qualquer arma corpo a corpo). PROJETO: na Atalanta, as skills
        /// de ataque sem campo de arma também pedem dardo (todas as dela são de lança).
        /// Devolve "" se pode usar, senão o que falta.
        /// </summary>
        public static string Weapon2007(SkillDef s, ItemDef w, ItemDef shield)
        {
            string k = w?.Kind ?? "";
            bool melee = w != null && !(k == "bow" || k == "crossbow" || k == "staff" || k == "javelin");
            int f = s.WeaponFlags;
            if (f == 0 && s.ClassId == 6 && (s.Type == "melee" || s.Type == "melee_area" || s.Type == "magic" || s.Type == "throw_area")) f = 11;
            switch (f)
            {
                case 1: return k.Contains("sword") ? "" : "uma espada";
                case 2: return k.Contains("axe") ? "" : "um machado";
                case 3: return k.Contains("mace") || k.Contains("hammer") ? "" : "uma maça ou martelo";
                case 4: return k == "claw" ? "" : "uma garra";
                case 5: return k == "scythe" ? "" : "uma foice";
                case 6: return shield != null ? "" : "um escudo equipado";
                case 7: return k == "bow" || k == "crossbow" ? "" : "um arco ou besta";
                case 8: return k == "staff" ? "" : "um cajado";
                case 11: return k == "javelin" ? "" : "uma lança (dardo)";
                case 13: case 15: case 16: return melee ? "" : "uma arma corpo a corpo";
                default: return "";
            }
        }

        public static bool WeaponOk(int mask, ItemDef w, ItemDef shield)
        {
            int types = (mask >> 4) & 0x1FF;
            if (types == 0x1FF || mask == 0) return true;
            int bit = -1;
            string k = w?.Kind ?? "";
            if (k.Contains("sword")) bit = 0; else if (k.Contains("axe")) bit = 1;
            else if (k.Contains("mace") || k.Contains("hammer")) bit = 2; else if (k == "claw") bit = 3;
            else if (k == "scythe") bit = 4; else if (k == "javelin") bit = 5; else if (k == "bow" || k == "crossbow") bit = 6;
            else if (k == "staff") bit = 7;
            bool typeOk = (bit >= 0 && (types & (1 << bit)) != 0) || (shield != null && (types & (1 << 8)) != 0);
            if (!typeOk) return false;
            int hands = mask & 0xE;
            if (hands == 0 || w == null || (types & (1 << 8)) != 0 && bit < 0) return true;
            return w.TwoHanded ? (hands & 4) != 0 : (hands & 2) != 0;
        }

        /// <summary>Nome das armas permitidas, para mensagens.</summary>
        public static string WeaponNames(int mask)
        {
            int types = (mask >> 4) & 0x1FF;
            if (types == 0x1FF || mask == 0) return "qualquer arma";
            var n = new[] { "espada", "machado", "maça ou martelo", "garra", "foice", "lança", "arco", "cajado", "escudo" };
            return string.Join(", ", Enumerable.Range(0, 9).Where(i => (types & (1 << i)) != 0).Select(i => n[i]));
        }

        public static string CanEquip(ItemDef it, int level, int[] attrs, int baseClass = 0)
        {
            if (it == null || !it.IsEquip) return "não é equipável";
            if (level < it.ReqLevel) return $"requer nível {it.ReqLevel}";
            if (baseClass > 0 && it.Classes.Count > 0 && !it.Classes.Contains(baseClass)) return "não é para a sua classe";
            var (attr, need) = AttrRequirement(it, baseClass);
            if (need > 0 && attrs != null && attr < attrs.Length && attrs[attr] < need) return $"requer {Attr.NamesPt[attr]} {need}";
            return "";
        }

        /// <summary>
        /// PROJETO: atributo principal de cada classe base para equipar armas e armaduras (o cliente de 2008 não traz
        /// a exigência). Fighter, Knight e Atalanta: Força; Mechanician: Vitalidade; Blade Runner e Ranger: Agilidade;
        /// Magician: Inteligência; Priest: Espírito.
        /// </summary>
        public static readonly int[] MainAttr = { -1, Attr.Str, Attr.Health, Attr.Agi, Attr.Agi, Attr.Str, Attr.Str, Attr.Int, Attr.Spirit };

        /// <summary>
        /// PROJETO: quanto do atributo principal da classe a peça pede. Arma e escudo: 10 + 1,2 por nível exigido;
        /// armaduras (corpo, luvas, botas, elmo): 10 + 0,9 por nível. Quem põe ao menos ~1/4 dos pontos no atributo
        /// principal sempre consegue usar o equipamento do próprio nível. Cinto, anel, colar e joia não pedem nada.
        /// </summary>
        public static (int attr, int value) AttrRequirement(ItemDef it, int baseClass)
        {
            if (it == null || baseClass <= 0 || baseClass >= MainAttr.Length || it.ReqLevel <= 1) return (-1, 0);
            float per = it.Slot is "weapon" or "shield" ? 1.2f : it.Slot is "body" or "arms" or "feet" or "head" ? 0.9f : 0f;
            if (per <= 0) return (-1, 0);
            return (MainAttr[baseClass], (int)(10 + per * (it.ReqLevel - 1)));
        }

        /// <summary>PROJETO: o MONSTER_S não tem tabela de drop (os itens em +60 são o que o monstro veste).</summary>
        public const string MemoryShard = "5161001";

        public static List<string> RollDrops(GameDb db, MonsterDef m, Random rng)
        {
            var outp = new List<string>();
            // espantalhos de treino (Mioden, 허수아비) não deixam nada
            if (m.IsDummy) return outp;
            if (rng.NextDouble() < F.MemoryShardChance && db.Items.ContainsKey(MemoryShard)) outp.Add(MemoryShard);
            // PROJETO: joias dos chefes, cada uma com chance própria e independente do drop comum
            if (db.RareDrops.TryGetValue(m.Id, out var rare))
                foreach (var (item, chance) in rare)
                    if (rng.NextDouble() < chance && db.Items.ContainsKey(item)) outp.Add(item);
            // PROJETO (arte de 2008 sem item): drops raros próprios pela faixa de nível do monstro (no máximo um)
            foreach (var ex in db.ExtraDrops)
                if (m.Level >= ex.DropMin && m.Level <= ex.DropMax && rng.NextDouble() < ex.DropChance * (m.IsBoss ? 6 : m.Elite ? 2 : 1))
                { outp.Add(ex.Id); break; }
            if (rng.NextDouble() > F.DropChance) return outp;
            double roll = rng.NextDouble();
            int lvl = m.Level;
            if (roll < F.DropEquipShare)
            {
                var pool = new List<string>();
                foreach (var e in m.Equip.Values)
                    if (db.Items.TryGetValue(e, out var it) && it.Icon != "" && (!m.Elite || it.ReqLevel >= lvl - 6)) pool.Add(e);
                if (pool.Count == 0)
                    foreach (var it in db.Items.Values)
                    {
                        if (!it.IsEquip || it.Slot == "sheltom" || it.Icon == "") continue;
                        bool cheap = it.Price <= 800 + lvl * 400;
                        if (it.ReqLevel <= lvl + 2 && it.ReqLevel >= lvl - 6 && (it.ReqLevel > 0 || cheap) &&
                            (it.Slot != "weapon" || it.Model != ""))
                            pool.Add(it.Id);
                    }
                if (pool.Count > 0) { outp.Add(Rarity.Roll(db, pool[rng.Next(pool.Count)], rng, m.IsBoss, m.Elite)); return outp; }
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
