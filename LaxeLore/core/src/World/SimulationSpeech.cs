using System;

namespace LaxeLore.Core.World
{
    /// <summary>
    /// Monstros falando (tabela Speech do cliente 2008: data/speech.json; textos em data/texts_pt.json "ko:...").
    /// PROJETO (a regra do servidor não veio): só perto do jogador (20 m); parado: chance/20000 por segundo
    /// (200 → 1% por segundo); apanhando: chance % por golpe (mín. 5%); começando a atacar: 25%; morrendo: 35%.
    /// </summary>
    public sealed partial class Simulation
    {
        public const float SpeechRange = 20f;

        float MonsterSpeechChance(MonsterEntity m, int sit)
            => m.Def.Speech.TryGetValue(sit, out var s) ? Math.Max(5, Math.Min(s.chance, 50)) : 0;

        void MonsterSay(MonsterEntity m, int sit)
        {
            if (Player == null || m.Dist(Player) > SpeechRange || !m.Def.Speech.TryGetValue(sit, out var s) || s.lines.Count == 0) return;
            var line = s.lines[Rng.Next(s.lines.Count)];
            if (line.Trim('…', '.', ' ') == "") return;
            m.SpeechCd = 6f;
            Emit(EvType.Speech, m.Id, text: line);
        }

        void MonsterChatter(MonsterEntity m, float dt)
        {
            if (m.SpeechCd > 0) m.SpeechCd -= dt;
            if (m.Dead || m.SpeechCd > 0) { m.LastState = m.State; return; }
            if (m.State == "chase" && m.LastState != "chase" && Rng.NextDouble() < 0.25) MonsterSay(m, 2);
            else if (m.State == "wander" && m.Def.Speech.TryGetValue(0, out var idle) && Rng.NextDouble() < idle.chance / 20000.0 * dt) MonsterSay(m, 0);
            m.LastState = m.State;
        }
    }
}
