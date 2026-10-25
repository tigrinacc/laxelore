using System;
using System.Linq;

namespace LaxeLore.Core.World
{
    /// <summary>
    /// Barra de combate (전투게이지, cliente 2008): até 5 lâmpadas (배틀램프). As 5 skills de barra (12001..12005,
    /// todas as classes) gastam todas as lâmpadas acesas, e o efeito cresce com elas (números da descrição do cliente).
    /// PROJETO (o servidor decidia): como a barra enche — +20 por monstro de nível parecido ou maior, +8 pelos mais
    /// fracos (5 níveis abaixo), 100 por lâmpada.
    /// </summary>
    public sealed partial class Simulation
    {
        public const float GaugePerLamp = 100f, GaugeMax = 500f;

        void GaugeKill(PlayerEntity p, MonsterEntity m)
        {
            int before = p.Lamps;
            p.Gauge = Math.Min(GaugeMax, p.Gauge + (m.Def.Level >= p.C.Level - 5 ? 20f : 8f));
            if (p.Lamps != before)
            {
                Emit(EvType.Gauge, p.Id, value: p.Lamps);
                Emit(EvType.Message, p.Id, text: p.Lamps >= 5 ? "Barra de combate cheia (5 lâmpadas)!" : $"Barra de combate: {p.Lamps} lâmpada{(p.Lamps > 1 ? "s" : "")}.");
                Bump("gauge", p.Lamps);
            }
            else Emit(EvType.Gauge, p.Id, value: p.Lamps);
        }

        public static string GaugeEffect(int skillId, int n) => skillId switch
        {
            12001 => $"Invencível por {5 + 5 * n} s",
            12002 => $"Velocidade de movimento +{35 + 5 * n} por {15 + 15 * n} s",
            12003 => $"Inimigos perto ficam lentos (-{5 + 5 * n}%) e levam +{10 * n}% de dano por {10 * n} s",
            12004 => $"Inimigos perto batem com metade da força por {10 * n} s",
            12005 => $"EXP dos monstros +{125 + 25 * n}% por {65 - 5 * n} s",
            _ => "",
        };

        public string CmdGauge(int skillId, int targetId = 0)
        {
            var p = Player;
            if (p == null || p.Dead) return "";
            if (!Db.Skills.TryGetValue(skillId, out var s) || !s.IsGauge) return "não é uma skill de barra";
            int n = p.Lamps;
            if (n < 1) { Emit(EvType.Message, p.Id, text: $"{s.Name}: a barra de combate está vazia (derrote monstros para acender as lâmpadas)."); return "barra vazia"; }
            p.Gauge -= n * GaugePerLamp;
            string fx = s.Anims.FirstOrDefault()?.FxCast ?? "42101010";
            switch (skillId)
            {
                case 12001: p.InvincibleT = 5 + 5 * n; break;
                case 12002:
                {
                    float dur = 15 + 15 * n;
                    p.Buffs.RemoveAll(b => b.SkillId == skillId);
                    p.Buffs.Add(new Buff { SkillId = skillId, Left = dur, States = { new[] { 10170, 0, 35 + 5 * n, 0, (int)(dur * 1000) } } });
                    Recalc(p);
                    Emit(EvType.Stats, p.Id);
                    break;
                }
                case 12003:
                case 12004:
                    foreach (var m in Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead && m.Dist(p) < 8f))
                    {
                        if (skillId == 12003) { m.SlowT = Math.Max(m.SlowT, 10 * n); m.RoarT = 10 * n; m.RoarPct = 10 * n; }
                        else m.DisarmT = 10 * n;
                        NetMonsterState(m);
                        if (m.State != "return") m.State = "chase";
                        Emit(EvType.Effect, m.Id, fx: "42103202");
                    }
                    break;
                case 12005: p.ExpBonusT = 65 - 5 * n; p.ExpBonusPct = 125 + 25 * n; break;
            }
            Emit(EvType.BuffStart, p.Id, value: skillId, text: s.Name, fx: fx);
            Emit(EvType.Message, p.Id, text: $"{s.Name} ({n} lâmpada{(n > 1 ? "s" : "")}): {GaugeEffect(skillId, n)}.");
            Emit(EvType.Gauge, p.Id, value: p.Lamps);
            return "";
        }
    }
}
