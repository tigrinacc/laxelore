using System;
using System.Collections.Generic;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;

namespace LaxeLore.Core.World
{
    /// <summary>
    /// Skills do cliente de 2008 (SKILL_N). Os efeitos vêm dos blocos StateEffect de cada nível:
    /// 1007x dano extra (fixo ou %), 1600x vários golpes, 16010 ignora defesa, 160xx estados no alvo
    /// (sangramento, veneno, queimadura, congelar, prender, atordoar, sono, cegueira, confusão), 16130 roubo de HP,
    /// 100xx atributos por um tempo (fortalecimentos), 11000/11010 cura, 11080 invisível, 12030/12040 escudos.
    /// ORIGINAL: os números e o que cada código faz (textos do StateEffect). PROJETO: as fórmulas abaixo
    /// (o servidor não existe): dano = golpe normal × % + fixo; cura = valor + Espírito/2; DoT = 2º valor no total.
    /// </summary>
    public sealed partial class Simulation
    {
        const float DefaultStatusSeconds = 1.5f;

        static int Sum(IEnumerable<int[]> st, int code, int pct) => st.Where(e => e[0] == code && e[1] == pct).Sum(e => e[2]);
        static int[] Find(IEnumerable<int[]> st, params int[] codes) => st.FirstOrDefault(e => codes.Contains(e[0]));

        void ApplySkill2008(PlayerEntity p, SkillDef s, int lv, int hitIdx, int hitCount)
        {
            var L = s.At(lv);
            var st = L.States;
            var an = AnimFor(p, s);
            string fxHit = an?.FxHit ?? "";
            bool last = hitIdx >= hitCount - 1;
            switch (s.Type)
            {
                case "melee":
                case "ranged":
                case "magic":
                    Attack2008(p, s, st, hitIdx, Math.Max(1, hitCount), fxHit);
                    break;
                case "heal":
                    if (last) { Heal2008(p, s, st, fxHit); if (s.Target == "party") NetPartySkillOut(s, lv); }
                    break;
                case "buff":
                    if (last) { Buff2008(p, s, st, fxHit); if (s.Target == "party") NetPartySkillOut(s, lv); }
                    break;
                case "debuff":
                    if (!last) break;
                    foreach (var m in Targets2008(p, s))
                    {
                        Emit(EvType.Effect, m.Id, fx: fxHit);
                        if (m.State != "return") m.State = "chase";
                        ApplyStatuses(p, m, st);
                        var weak = st.Where(e => (e[0] == 10110 || e[0] == 10100) && e[2] < 0 && e[4] > 0).ToList();
                        if (weak.Count > 0)
                        {
                            m.WeakT = weak.Max(e => e[4]) / 1000f; m.WeakPct = -weak.Min(e => e[2]);
                            Emit(EvType.Message, p.Id, text: $"{m.Def.Name}: acerto e crítico -{m.WeakPct:0}% por {m.WeakT:0} s");
                        }
                        NetMonsterState(m);
                    }
                    break;
                default:
                    Emit(EvType.Effect, p.Id, fx: fxHit);
                    break;
            }
        }

        /// <summary>PROJETO: raio das skills "ao redor de si" = metade do valor da tabela (mínimo 2,5 m).</summary>
        static float AreaRadius(SkillDef s) => Math.Max(2.5f, s.Area * 0.5f);

        /// <summary>Skill de área lançada de longe (Arrow Shower 2008): acerta e mostra o efeito ao redor do alvo, não do usuário.</summary>
        public static bool AreaAtTarget(SkillDef s) => s.Is2008 && s.Area > 0 && s.Target == "enemy" && (s.Type == "ranged" || s.Type == "magic");

        List<MonsterEntity> Targets2008(PlayerEntity p, SkillDef s)
        {
            if (s.Area > 0)
            {
                // Tornado e Sand Storm: ao redor de si. Arrow Shower (à distância): a chuva cai ao redor do alvo.
                // raio PROJETO = metade do valor da tabela (mínimo 2,5 m)
                float r = AreaRadius(s);
                float cx = p.X, cz = p.Z;
                if (AreaAtTarget(s) && p.Target is MonsterEntity c0) { cx = c0.X; cz = c0.Z; }
                return Entities.Values.OfType<MonsterEntity>().Where(x => !x.Dead && x.Dist(cx, cz) < r + x.Radius).ToList();
            }
            return p.Target is MonsterEntity m && !m.Dead ? new List<MonsterEntity> { m } : new List<MonsterEntity>();
        }

        void Attack2008(PlayerEntity p, SkillDef s, List<int[]> st, int hitIdx, int hitCount, string fx)
        {
            int[] dmgCodes = s.Type == "magic" ? new[] { 10074 } : s.Type == "ranged" ? new[] { 10073, 10072 } : new[] { 10072, 10073 };
            float flat = dmgCodes.Sum(c => Sum(st, c, 0));
            float mult = 1f + dmgCodes.Sum(c => Sum(st, c, 1)) / 100f;
            var multi = Find(st, 16000, 16001, 16002);
            var pierce = Find(st, 16010);
            int strikes = multi != null ? Math.Max(1, multi[2]) : 1;
            // golpes deste quadro: os N golpes são repartidos pelos quadros de acerto da animação
            int now = strikes * (hitIdx + 1) / hitCount - strikes * hitIdx / hitCount;
            bool last = hitIdx >= hitCount - 1;
            if (multi == null && !last) now = 0;
            if (now <= 0) return;
            float per = multi != null ? multi[3] / 100f : 1f;
            if (pierce != null) per *= pierce[2] / 100f;
            var steal = Find(st, 16130);
            var targets = Targets2008(p, s);
            if (targets.Count == 0 && last) Emit(EvType.Message, p.Id, text: $"{s.Name}: nenhum inimigo ao alcance.");
            foreach (var t in targets)
            {
                for (int k = 0; k < now; k++)
                {
                    HitResult r;
                    if (s.Type == "magic")
                    {
                        r = Formulas.MagicRoll(multi != null ? 0 : flat, p.C.Attrs[Attr.Int], t.Sheet, Rng, p.Sheet.MagicPower);
                        r.Damage = Math.Max(1, (int)Math.Round(r.Damage * mult * per + (multi != null ? flat / strikes : 0)));
                    }
                    else
                    {
                        var def = pierce != null ? new Sheet { Defense = 0, Absorb = 0, DefenseRating = 0 } : t.Sheet;
                        r = Formulas.Roll(p.Sheet, def, Rng, mult * per, alwaysHit: pierce != null, noBlock: true);
                        if (r.Hit) r.Damage += (int)Math.Round(flat / strikes);
                    }
                    if (t.Dead) break;
                    DamageMonster(p, t, r, fx);
                    if (r.Hit && steal != null && Rng.Next(100) < steal[2])
                    {
                        float heal = r.Damage * steal[3] / 100f;
                        p.Hp = Math.Min(p.Sheet.MaxHp, p.Hp + heal);
                        Emit(EvType.Message, p.Id, text: $"{s.Name}: +{heal:0} HP");
                    }
                }
                if (last && !t.Dead) ApplyStatuses(p, t, st);
            }
            Emit(EvType.Stats, p.Id);
        }

        /// <summary>Estados no monstro: chance (valor) e duração do bloco; DoT usa o 2º valor como dano total.</summary>
        void ApplyStatuses(PlayerEntity p, MonsterEntity m, List<int[]> st)
        {
            foreach (var e in st)
            {
                int code = e[0];
                if (code < 16020 || code > 16170 || code == 16130 || code == 16150 || code == 16160) continue;
                if (Rng.Next(100) >= e[2]) continue;
                float secs = e[4] > 0 ? e[4] / 1000f : DefaultStatusSeconds;
                string what = null;
                switch (code)
                {
                    case 16020:
                    {
                        float dx = m.X - p.X, dz = m.Z - p.Z, d = Math.Max(0.01f, (float)Math.Sqrt(dx * dx + dz * dz));
                        float nx = m.X + dx / d * 1.5f, nz = m.Z + dz / d * 1.5f;
                        if (Grid.Walkable(nx, nz)) { m.X = nx; m.Z = nz; m.Y = Grid.HeightAt(nx, nz); }
                        what = "empurrado"; break;
                    }
                    case 16030: case 16040: case 16050:
                        m.Dots.Add((Math.Max(1, e[3]) / secs, secs, p.Id));
                        what = code == 16030 ? "sangrando" : code == 16040 ? "envenenado" : "queimando"; break;
                    case 16060: m.StunT = Math.Max(m.StunT, secs); what = "congelado"; break;
                    case 16070: m.StunT = Math.Max(m.StunT, secs); what = "preso"; break;
                    case 16080: m.StunT = Math.Max(m.StunT, secs); what = "atordoado"; break;
                    case 16090: m.StunT = Math.Max(m.StunT, secs); what = "dormindo"; break;
                    case 16110: m.StunT = Math.Max(m.StunT, secs); m.State = "return"; what = "confuso"; break;
                    case 16100: m.BlindT = Math.Max(m.BlindT, secs); what = "cego"; break;
                    case 16170: m.WeakT = Math.Max(m.WeakT, secs); m.WeakPct = 100; what = "desarmado"; break;
                }
                if (what != null) Emit(EvType.Message, p.Id, text: $"{m.Def.Name} {what} por {secs:0.#} s");
            }
            NetMonsterState(m);
        }

        void Heal2008(PlayerEntity p, SkillDef s, List<int[]> st, string fx)
        {
            // sem grupo: "usuário" e "grupo" são o próprio jogador
            var parts = new List<string>();
            int hp = Sum(st, 11000, 0), mp = Sum(st, 11010, 0);
            if (st.Any(e => e[0] == 12020))
            {
                // Resurrection (online): levanta o jogador caído mais perto
                var dead = NetRole == SimRole.Client
                    ? Entities.Values.OfType<PlayerEntity>().Where(o => o.Remote && o.Dead && o.Dist(p) < 10f).OrderBy(o => o.Dist(p)).FirstOrDefault() : null;
                if (dead == null) { Emit(EvType.Message, p.Id, text: $"{s.Name}: ninguém caído por perto."); return; }
                NetSend("res", "to", dead.NetId);
                Emit(EvType.Effect, dead.Id, fx: fx);
                Emit(EvType.Message, p.Id, text: $"{s.Name}: {dead.Name} vai levantar.");
                return;
            }
            if (hp > 0)
            {
                float heal = hp + p.C.Attrs[Attr.Spirit] * 0.5f;
                p.Hp = Math.Min(p.Sheet.MaxHp, p.Hp + heal);
                parts.Add($"+{heal:0} HP");
            }
            if (mp > 0) { p.Mp = Math.Min(p.Sheet.MaxMp, p.Mp + mp); parts.Add($"+{mp} MP"); }
            if (st.Any(e => e[0] == 12000 || e[0] == 12010)) parts.Add("estados ruins removidos");
            Emit(EvType.Effect, p.Id, fx: fx);
            Emit(EvType.Message, p.Id, text: $"{s.Name}: {(parts.Count > 0 ? string.Join(", ", parts) : "sem efeito")}");
            Emit(EvType.Stats, p.Id);
        }

        void Buff2008(PlayerEntity p, SkillDef s, List<int[]> st, string fx)
        {
            var notes = new List<string>();
            foreach (var e in st)
            {
                switch (e[0])
                {
                    case 16150:
                        // com duração (Rage Burn): o HP vai sendo gasto ao longo do efeito; sem duração, de uma vez
                        if (e[4] <= 0) { p.Hp = Math.Max(1, p.Hp - e[2]); notes.Add($"-{e[2]} HP"); }
                        else notes.Add($"-{e[2]} HP em {e[4] / 1000} s");
                        break;
                    case 16160: p.Mp = Math.Max(0, p.Mp - e[2]); notes.Add($"-{e[2]} MP"); break;
                    case 11000: p.Hp = Math.Min(p.Sheet.MaxHp, p.Hp + e[2]); notes.Add($"+{e[2]} HP"); break;
                    case 11010: p.Mp = Math.Min(p.Sheet.MaxMp, p.Mp + e[2]); notes.Add($"+{e[2]} MP"); break;
                    case 11080: p.HiddenT = e[4] / 1000f; notes.Add($"invisível por {p.HiddenT:0} s"); break;
                    case 11090: p.InvincibleT = e[4] / 1000f; notes.Add($"invencível por {p.InvincibleT:0} s"); break;
                }
            }
            var timed = st.Where(e => e[4] > 0 && (e[0] < 11000 || e[0] == 12030 || e[0] == 12040 || e[0] == 16150)).ToList();
            if (timed.Count > 0)
            {
                p.Buffs.RemoveAll(b => b.SkillId == s.Id);
                RemoveConflicts(p, s);
                var b = new Buff { SkillId = s.Id, Left = timed.Max(e => e[4]) / 1000f, States = timed.Select(e => (int[])e.Clone()).ToList() };
                p.Buffs.Add(b);
                Recalc(p);
                Emit(EvType.BuffStart, p.Id, value: s.Id, text: s.Name, fx: fx);
                notes.Add($"{b.Left:0} s");
            }
            else Emit(EvType.Effect, p.Id, fx: fx);
            Emit(EvType.Message, p.Id, text: $"{s.Name}: {string.Join(", ", notes)}");
            Emit(EvType.Stats, p.Id);
        }

        /// <summary>Escudos de 2008 no jogador: Flame Shield queima quem bate, Frozen Armor deixa lento.</summary>
        void OnPlayerHurt(PlayerEntity p, MonsterEntity from)
        {
            foreach (var b in p.Buffs)
                foreach (var e in b.States)
                {
                    if (e[0] == 12030 && !from.Dead)
                    {
                        var r = new HitResult { Hit = true, Damage = Math.Max(1, e[2]) };
                        DamageMonster(p, from, r, "");
                    }
                    else if (e[0] == 12040) from.SlowT = Math.Max(from.SlowT, Math.Max(1000, e[3]) / 1000f);
                }
        }

        /// <summary>Custo de HP contínuo dos fortalecimentos (Rage Burn): valor total repartido pela duração.</summary>
        void TickBuffDrain(PlayerEntity p, float dt)
        {
            foreach (var b in p.Buffs)
                foreach (var e in b.States)
                    if (e[0] == 16150 && e[4] > 0) p.Hp = Math.Max(1, p.Hp - e[2] / (e[4] / 1000f) * dt);
        }

        void TickMonsterStates(MonsterEntity m, float dt)
        {
            if (m.BlindT > 0) m.BlindT -= dt;
            if (m.WeakT > 0) m.WeakT -= dt;
            if (m.SlowT > 0) m.SlowT -= dt;
            if (m.DisarmT > 0) m.DisarmT -= dt;
            if (m.RoarT > 0) m.RoarT -= dt;
            if (m.Dots.Count == 0) return;
            float total = 0;
            int by = 0;
            for (int i = m.Dots.Count - 1; i >= 0; i--)
            {
                var d = m.Dots[i];
                float t = Math.Min(dt, d.left);
                total += d.dps * t; by = d.by;
                d.left -= dt;
                if (d.left <= 0) m.Dots.RemoveAt(i); else m.Dots[i] = d;
            }
            m.DotAcc += total;
            if (m.DotAcc >= 1f || (m.Dots.Count == 0 && m.DotAcc > 0))
            {
                int dmg = Math.Max(1, (int)m.DotAcc);
                m.DotAcc -= dmg;
                if (m.DotAcc < 0) m.DotAcc = 0;
                var p = Entities.TryGetValue(by, out var e) ? e as PlayerEntity : Player;
                if (p != null) DamageMonster(p, m, new HitResult { Hit = true, Damage = dmg }, "");
            }
        }
    }
}
