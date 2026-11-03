using System;
using System.Collections.Generic;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Rules;

namespace LaxeLore.Core.World
{
    /// <summary>
    /// PROJETO (arte de 2008 sem item): cristais de invocação. O cristal chama um monstro aliado por um tempo: ele segue
    /// o dono, ataca o alvo do dono (ou o monstro mais perto que esteja brigando com ele) e some no fim. A força acompanha
    /// o nível do dono (vida e dano do monstro escalados do nível dele para o do dono). Um aliado por vez. Os monstros
    /// não atacam o aliado e os golpes e as áreas do jogador não o acertam. Online o aliado existe só para o dono
    /// (os golpes dele vão ao servidor como golpes do dono).
    /// </summary>
    public sealed partial class Simulation
    {
        public const float SummonFollow = 2.2f, SummonSeek = 9f;

        /// <summary>PROJETO (arte de 2008 sem item): Poção da Forja (conserta tudo), Poção da Identidade (devolve os
        /// pontos de atributo) e Saco do Tesouro (um elixir, pergaminho, gema ou cristal pela faixa de nível).</summary>
        public const int StateRepairAll = 19003, StateResetAttrs = 19004, StateTreasure = 19005;

        string UseSpecial(PlayerEntity p, int index, ItemDef it, int code)
        {
            var c = p.C;
            string msg;
            if (code == StateRepairAll)
            {
                bool any = false;
                foreach (var slot in c.Equip.Keys.ToList())
                {
                    var (cur, max) = ItemRef.Durability(Db, c.Equip[slot]);
                    if (max > 0 && cur < max) { c.Equip[slot] = ItemRef.WithDurability(Db, c.Equip[slot], max); any = true; Emit(EvType.Durability, p.Id, text: slot, value: 0); }
                }
                if (!any) { Emit(EvType.Message, p.Id, text: $"{it.Name}: nada para consertar."); return "nada"; }
                msg = "todo o equipamento foi consertado.";
            }
            else if (code == StateResetAttrs)
            {
                int bc = c.Class(Db)?.BaseClass ?? c.ClassId;
                var start = Db.Classes.TryGetValue(bc, out var cd) && cd.Attrs != null ? cd.Attrs : new[] { 10, 10, 10, 10, 10 };
                int spent = 0;
                for (int i = 0; i < c.Attrs.Length && i < start.Length; i++) spent += Math.Max(0, c.Attrs[i] - start[i]);
                if (spent == 0) { Emit(EvType.Message, p.Id, text: $"{it.Name}: nenhum ponto para devolver."); return "nada"; }
                for (int i = 0; i < c.Attrs.Length && i < start.Length; i++) c.Attrs[i] = Math.Min(c.Attrs[i], start[i]);
                c.Points += spent;
                msg = $"{spent} pontos de atributo devolvidos (tecla C para distribuir).";
            }
            else
            {
                int lvl = c.Level;
                var pool = Db.ExtraDrops.Where(x => x.Kind != "summon crystal" || x.ReqLevel <= lvl).Where(x => lvl >= x.DropMin - 5 && lvl <= x.DropMax).ToList();
                if (pool.Count == 0) pool = Db.ExtraDrops.ToList();
                var got = pool[Rng.Next(pool.Count)];
                c.Inventory.RemoveAt(index);
                c.Inventory.Add(got.Id);
                Emit(EvType.Effect, p.Id, fx: "42108210");
                Emit(EvType.Message, p.Id, text: $"{it.Name}: você encontrou {got.Name}!");
                Emit(EvType.Inventory, p.Id);
                return "";
            }
            c.Inventory.RemoveAt(index);
            Recalc(p);
            Emit(EvType.Effect, p.Id, fx: "42108210");
            Emit(EvType.Message, p.Id, text: $"{it.Name}: {msg}");
            Emit(EvType.Inventory, p.Id); Emit(EvType.Stats, p.Id);
            return "";
        }

        /// <summary>Monstro inimigo (vivo e que não é aliado de ninguém).</summary>
        public static bool Foe(MonsterEntity m) => m != null && !m.Dead && m.Owner == null;

        string UseSummonCrystal(PlayerEntity p, int index, ItemDef it)
        {
            if (p.C.Level < it.ReqLevel) { Emit(EvType.Message, p.Id, text: $"{it.Name}: requer nível {it.ReqLevel}."); return "nível"; }
            string mid = it.SummonMonster;
            if (it.SummonPool.Count > 0) mid = it.SummonPool[Rng.Next(it.SummonPool.Count)];
            if (!Db.Monsters.TryGetValue(mid ?? "", out var def)) { Emit(EvType.Message, p.Id, text: $"{it.Name}: o cristal está vazio."); return "vazio"; }
            foreach (var old in Entities.Values.OfType<MonsterEntity>().Where(x => x.Owner == p).ToList()) Remove(old);
            var m = new MonsterEntity { Def = def, Owner = p, SummonLeft = Math.Max(10, it.SummonSeconds) };
            var eq = new Dictionary<string, string>();
            foreach (var kv in def.Equip) if (Db.Items.ContainsKey(kv.Value)) eq[kv.Key] = kv.Value;
            m.Sheet = Formulas.MakeMonster(Db, def, eq);
            // força pelo nível do dono: vida e dano crescem com a razão dos níveis (o aliado nunca fica mais fraco)
            float k = Math.Max(1f, (float)p.C.Level / Math.Max(1, def.Level));
            m.Sheet.MaxHp *= k; m.Sheet.DmgMin *= k; m.Sheet.DmgMax *= k;
            m.Sheet.AttackRating = Math.Max(m.Sheet.AttackRating, p.Sheet.AttackRating);
            m.Radius = Math.Max(0.4f, Math.Min(2.5f, 0.6f * def.Scale));
            float a = p.Facing + (float)Math.PI * 0.75f;
            m.X = p.X + (float)Math.Sin(a) * 1.6f; m.Z = p.Z + (float)Math.Cos(a) * 1.6f;
            if (!Grid.Walkable(m.X, m.Z)) { m.X = p.X; m.Z = p.Z; }
            m.Y = Grid.HeightAt(m.X, m.Z);
            m.Hp = m.Sheet.MaxHp; m.State = "follow"; m.Facing = p.Facing;
            m.HomeX = m.X; m.HomeZ = m.Z;
            Add(m);
            m.Play(Role(m, "idle"), true, 1, true);
            p.C.Inventory.RemoveAt(index);
            Emit(EvType.Effect, m.Id, fx: "42108210");
            Emit(EvType.Message, p.Id, text: $"{it.Name}: {def.Name} veio lutar ao seu lado por {m.SummonLeft:0} s.");
            Emit(EvType.Inventory, p.Id);
            return "";
        }

        void TickSummon(MonsterEntity m, float dt)
        {
            var p = m.Owner;
            m.SummonLeft -= dt;
            if (p == null || !Entities.ContainsKey(p.Id) || p.Dead || m.SummonLeft <= 0)
            {
                Emit(EvType.Effect, m.Id, fx: "42108210");
                Remove(m);
                return;
            }
            // longe demais (o dono correu ou trocou de lugar): aparece do lado dele
            if (m.Dist(p) > 25f) { m.X = p.X + 1; m.Z = p.Z + 1; m.Y = Grid.HeightAt(m.X, m.Z); m.Target = null; }
            m.Cool -= dt;
            var foe = m.Target as MonsterEntity;
            if (m.ActT >= 0)
            {
                m.ActT += dt;
                if (!m.HitDone && m.ActT >= m.ActLen * 0.5f)
                {
                    m.HitDone = true;
                    if (Foe(foe) && m.Dist(foe) < m.Sheet.Range + m.Radius + foe.Radius + 1.2f)
                    {
                        var r = Formulas.Roll(m.Sheet, foe.Sheet, Rng);
                        DamageMonster(p, foe, r, "");
                    }
                }
                if (m.ActT >= m.ActLen) m.ActT = -1;
                return;
            }
            // alvo: o do dono; senão o monstro mais perto do dono que esteja brigando
            if (!Foe(foe) || foe.Dist(p) > SummonSeek * 1.6f)
            {
                foe = p.Target as MonsterEntity;
                if (!Foe(foe) || foe.Dist(p) > SummonSeek)
                    foe = Entities.Values.OfType<MonsterEntity>().Where(x => Foe(x) && x.Dist(p) < SummonSeek && (x.State == "chase" || x.Aggro == p))
                                      .OrderBy(x => x.Dist(p)).FirstOrDefault();
                m.Target = foe;
            }
            if (Foe(foe))
            {
                float dx = foe.X - m.X, dz = foe.Z - m.Z, d = (float)Math.Sqrt(dx * dx + dz * dz);
                float reach = m.Sheet.Range + m.Radius + foe.Radius + 0.3f;
                if (d <= reach)
                {
                    m.Facing = TurnTo(m.Facing, (float)Math.Atan2(dx, dz), 8 * dt);
                    if (m.Cool <= 0)
                    {
                        m.ActT = 0; m.ActLen = RoleLen(m, "attack"); m.HitDone = false;
                        m.Cool = Formulas.F.MonAttackInterval * 0.8f;
                        m.Play(Role(m, "attack"), false, 1, true);
                    }
                    else m.Play(Role(m, "idle"), true);
                }
                else Step(m, dx, dz, ChaseSpeed * 1.1f, dt, Role(m, "run") != "" ? Role(m, "run") : Role(m, "walk"));
                return;
            }
            // sem briga: segue o dono
            float fx = p.X - m.X, fz = p.Z - m.Z, fd = (float)Math.Sqrt(fx * fx + fz * fz);
            if (fd > SummonFollow)
                Step(m, fx, fz, fd > 6 ? ChaseSpeed * 1.2f : WanderSpeed * 1.6f, dt, Role(m, fd > 6 && Role(m, "run") != "" ? "run" : "walk"));
            else m.Play(Role(m, "idle"), true);
        }
    }
}
