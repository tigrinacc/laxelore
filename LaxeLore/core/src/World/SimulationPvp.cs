using System;
using System.Collections.Generic;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;

namespace LaxeLore.Core.World
{
    /// <summary>
    /// PvP de 2008 (janelas INTER_PVP_* e INTER_PK_*; o servidor é o do LaxeLore, server/Server.cs):
    /// · Duelo com opções: tempo (3 min ou sem limite), modo (normal, treino: não conta; aposta: o vencedor leva o
    ///   ouro apostado) e vitória (1 rodada ou melhor de 3). 4 s de contagem, campo de 30 m (sair = perder a rodada),
    ///   desistir, vitórias e derrotas no personagem.
    /// · Pontos PK (barra INTER_PKPOINTBAR_WINDOW). PROJETO: o cliente dá pontos por matar jogadores, mas o LaxeLore
    ///   não tem PvP livre; aqui cada duelo vencido valendo (normal ou aposta) dá 1 ponto. Com 10 pontos vem um
    ///   Orbe da Vida, que abre na janela INTER_PK_POINT_ITEM_WINDOW e dá de 1 a 3 itens (vira Orbe da Vida Quebrado).
    /// </summary>
    public sealed partial class Simulation
    {
        public const string ItemLifeOrb = "5199301", ItemLifeOrbBroken = "5199302";

        /// <summary>Itens que saíram do último Orbe da Vida aberto (a janela mostra).</summary>
        public List<string> LastLifeOrb = new List<string>();

        /// <summary>Opções do duelo: tempo em segundos (0 = sem limite), rodadas para vencer (1 ou 2), modo e aposta.</summary>
        public sealed class DuelRules
        {
            public int Time = 180, Wins = 1;
            public string Mode = "normal";   // normal | test | bet
            public long Bet;
            public string Text => $"{(Time > 0 ? "3 minutos" : "sem limite de tempo")}, {(Wins > 1 ? "melhor de 3" : "1 rodada")}, " +
                                  (Mode == "test" ? "treino (não conta)" : Mode == "bet" ? $"aposta de {Bet:N0} de ouro" : "normal");
        }

        /// <summary>Resultado do duelo (result 1 venceu, 0 empate, -1 perdeu). Aplica vitórias, pontos PK e aposta.</summary>
        public void NetDuelEnd(int result, string mode, long bet, string with)
        {
            var p = Player; var c = p?.C;
            DuelWith = 0;
            if (c == null) return;
            if (p.Hp < 1) p.Hp = 1;
            string msg = result > 0 ? $"Você venceu o duelo contra {with}!" : result < 0 ? $"Você perdeu o duelo contra {with}." : $"O duelo contra {with} terminou empatado.";
            if (mode != "test" && result != 0)
            {
                if (result > 0) c.DuelWins++; else c.DuelLosses++;
                if (mode == "bet" && bet > 0)
                {
                    long g = result > 0 ? bet : -Math.Min(bet, c.Gold);
                    c.Gold += g;
                    msg += result > 0 ? $" +{bet:N0} de ouro." : $" -{-g:N0} de ouro.";
                }
                if (result > 0)
                {
                    c.PkPoints++;
                    msg += $" Pontos PK {c.PkPoints}/{Character.PkMax}.";
                    if (c.PkPoints >= Character.PkMax)
                    {
                        c.PkPoints = 0;
                        c.Inventory.Add(ItemLifeOrb);
                        msg += " Você ganhou um Orbe da Vida!";
                    }
                }
                int tot = c.DuelWins + c.DuelLosses;
                msg += $" (Duelos: {c.DuelWins} vitórias, {c.DuelLosses} derrotas, {(tot > 0 ? c.DuelWins * 100 / tot : 0)}%)";
            }
            Emit(EvType.Message, p.Id, text: msg);
            Emit(EvType.Inventory, p.Id); Emit(EvType.Stats, p.Id);
        }

        /// <summary>Nova rodada do duelo: os dois voltam com a vida e a mana cheias.</summary>
        public void NetDuelRound(int my, int their, string with)
        {
            var p = Player;
            if (p == null) return;
            p.Hp = p.Sheet.MaxHp; p.Mp = p.Sheet.MaxMp;
            Emit(EvType.Message, p.Id, text: $"Próxima rodada contra {with}: {my} × {their}.");
            Emit(EvType.Stats, p.Id);
        }

        /// <summary>Abre o Orbe da Vida: de 1 a 3 itens da faixa de nível (elixires, pergaminhos, gemas, cristais).</summary>
        string OpenLifeOrb(PlayerEntity p, int index)
        {
            var c = p.C;
            int n = Rng.NextDouble() < 0.1 ? 3 : Rng.NextDouble() < 0.35 ? 2 : 1;
            var pool = Db.ExtraDrops.Where(x => c.Level >= x.DropMin - 5 && c.Level <= x.DropMax && (x.Kind != "summon crystal" || x.ReqLevel <= c.Level)).ToList();
            if (pool.Count == 0) pool = Db.ExtraDrops.ToList();
            if (pool.Count == 0) return Fail(p, "O orbe está vazio.");
            c.Inventory[index] = ItemLifeOrbBroken;
            LastLifeOrb = Enumerable.Range(0, n).Select(_ => pool[Rng.Next(pool.Count)].Id).ToList();
            foreach (var id in LastLifeOrb) c.Inventory.Add(id);
            Emit(EvType.Effect, p.Id, fx: "42108210");
            Emit(EvType.Message, p.Id, text: "Orbe da Vida: " + string.Join(", ", LastLifeOrb.Select(i => Db.Item(i)?.Name)) + ".");
            Emit(EvType.Inventory, p.Id);
            return "";
        }
    }
}
