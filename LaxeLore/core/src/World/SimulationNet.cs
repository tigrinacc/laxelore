using System;
using System.Collections.Generic;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;

namespace LaxeLore.Core.World
{
    /// <summary>Papel da simulação: jogo sozinho, cliente de um servidor ou o próprio servidor.</summary>
    public enum SimRole { Local, Client, Server }

    /// <summary>
    /// Jogo online (PROJETO: o servidor original não existe). O servidor (pasta server/) roda uma Simulation por
    /// mapa com os monstros, os itens no chão e um "representante" de cada jogador. O cliente roda a própria
    /// Simulation com o personagem dele (inventário, skills, quests, lojas) e espelha o que o servidor manda:
    /// <list type="bullet">
    /// <item>monstros e itens no chão vêm do servidor (ids a partir de <see cref="NetIdBase"/>); o cliente não roda a IA deles;</item>
    /// <item>o golpe do jogador é sorteado no cliente e mandado ao servidor ("hit"), que tira a vida do monstro;</item>
    /// <item>quem matou recebe "kill" com a EXP (o grupo divide pela tabela do Priston Tale); itens no chão: "pickup" → "picked";</item>
    /// <item>o golpe do monstro é sorteado no servidor e chega como "hurt";</item>
    /// <item>outros jogadores aparecem como <see cref="PlayerEntity.Remote"/>, andando até a posição recebida.</item>
    /// </list>
    /// </summary>
    public partial class Simulation
    {
        public SimRole NetRole = SimRole.Local;
        /// <summary>No cliente, ids das entidades que vieram do servidor = id no servidor + NetIdBase.</summary>
        public const int NetIdBase = 1_000_000;
        /// <summary>No cliente, ids dos outros jogadores = id da sessão no servidor + PlayerIdBase.</summary>
        public const int PlayerIdBase = 2_000_000;
        /// <summary>Cliente: mensagens para o servidor (a camada de rede esvazia).</summary>
        public readonly List<Dictionary<string, object>> Outbox = new List<Dictionary<string, object>>();
        /// <summary>Servidor: um monstro morreu por golpe de um jogador (a recompensa é mandada ao cliente).</summary>
        public Action<PlayerEntity, MonsterEntity> OnServerKill;
        /// <summary>Servidor: um monstro acertou um jogador (o dano é mandado ao cliente dele).</summary>
        public Action<PlayerEntity, HitResult, MonsterEntity> OnServerHurt;
        /// <summary>Servidor: os representantes dos jogadores neste mapa.</summary>
        public readonly List<PlayerEntity> Proxies = new List<PlayerEntity>();
        /// <summary>Cliente: id (no servidor) do jogador com quem está em duelo (0 = nenhum).</summary>
        public int DuelWith;
        /// <summary>Cliente: entre rodadas (ou na contagem) ninguém bate.</summary>
        public bool DuelPaused;

        public void NetSend(string type, params object[] kv)
        {
            var m = new Dictionary<string, object> { ["t"] = type };
            for (int i = 0; i + 1 < kv.Length; i += 2) m[(string)kv[i]] = kv[i + 1] is int n ? (double)n : kv[i + 1] is float f ? (double)f : kv[i + 1];
            Outbox.Add(m);
        }

        /// <summary>Quem o monstro persegue: o jogador que bateu nele, senão o mais perto (no jogo sozinho, o jogador).</summary>
        PlayerEntity TargetOf(MonsterEntity m)
        {
            var a = m.Aggro;
            if (a != null && Entities.ContainsKey(a.Id) && !a.Dead && a.HiddenT <= 0) return a;
            m.Aggro = null;
            if (NetRole != SimRole.Server) return Player;
            PlayerEntity best = null;
            float bd = float.MaxValue;
            foreach (var q in Proxies)
            {
                if (q.Dead || q.HiddenT > 0) continue;
                float d = m.Dist(q);
                if (d < bd) { bd = d; best = q; }
            }
            return best;
        }

        /// <summary>Cliente: entidade espelhada anda até a posição do servidor.</summary>
        void TickMirror(Entity e, float dt)
        {
            if (e is MonsterEntity m) MonsterChatter(m, dt);
            if (!e.NetPos) return;
            float k = Math.Min(1f, dt * 8f);
            float dx = e.NetX - e.X, dz = e.NetZ - e.Z;
            if (dx * dx + dz * dz > 400) { e.X = e.NetX; e.Z = e.NetZ; }
            else { e.X += dx * k; e.Z += dz * k; }
            e.Y = Grid.HeightAt(e.X, e.Z);
        }

        T AddNet<T>(T e, int netId, int idBase = NetIdBase) where T : Entity
        {
            e.Id = idBase + netId;
            e.Y = Grid.HeightAt(e.X, e.Z);
            e.NetX = e.X; e.NetZ = e.Z; e.NetPos = true;
            Entities[e.Id] = e;
            Emit(EvType.Spawned, e.Id);
            return e;
        }

        // ------------------------------------------------------------------ cliente: o que chega do servidor
        public Entity NetEntity(int netId) => Entities.TryGetValue(NetIdBase + netId, out var e) ? e : null;
        public PlayerEntity NetPlayerEntity(int sessionId) => Entities.TryGetValue(PlayerIdBase + sessionId, out var e) ? e as PlayerEntity : null;

        public MonsterEntity NetMonster(int netId, string defId, float x, float z)
        {
            if (NetEntity(netId) is MonsterEntity old) return old;
            if (!Db.Monsters.TryGetValue(defId, out var def)) return null;
            var m = new MonsterEntity { Def = def, X = x, Z = z, HomeX = x, HomeZ = z, State = "net" };
            m.Sheet = Formulas.MakeMonster(Db, def, new Dictionary<string, string>());
            m.Hp = m.Sheet.MaxHp;
            m.Radius = Math.Max(0.4f, Math.Min(2.5f, 0.6f * def.Scale));
            return AddNet(m, netId);
        }

        public void NetUpdate(int netId, float x, float z, float facing, string anim, bool loop, float speed, int serial, float hp, bool dead, bool visible)
            => NetUpdate(NetEntity(netId), x, z, facing, anim, loop, speed, serial, hp, dead, visible);

        public void NetUpdate(Entity e, float x, float z, float facing, string anim, bool loop, float speed, int serial, float hp, bool dead, bool visible)
        {
            if (e == null) return;
            e.NetX = x; e.NetZ = z; e.NetPos = true;
            e.Facing = facing;
            if (!string.IsNullOrEmpty(anim) && (anim != e.Anim || serial != e.AnimSerial))
            {
                e.Anim = anim; e.AnimLoop = loop; e.AnimSpeed = speed; e.AnimSerial = serial;
            }
            bool wasDead = e.Dead;
            e.Dead = dead; e.Visible = visible;
            if (e is MonsterEntity m) { m.Hp = hp; if (dead && !wasDead) Emit(EvType.Died, m.Id); if (!dead && wasDead) Emit(EvType.Revived, m.Id); }
            if (e is PlayerEntity p && p.Remote) p.Hp = hp;
        }

        public GroundItem NetItem(int netId, string itemId, float x, float z, int count = 1)
        {
            if (NetEntity(netId) is GroundItem old) return old;
            var g = AddNet(new GroundItem { ItemId = itemId, X = x, Z = z, Radius = 0.3f, Count = Math.Max(1, count) }, netId);
            Emit(EvType.ItemDropped, g.Id, item: itemId);
            return g;
        }

        /// <summary>Outro jogador entrou no mapa (o personagem vem do servidor só para a aparência e a ficha).</summary>
        public PlayerEntity NetPlayer(int netId, Character c, float x, float z, string clan = "")
        {
            if (NetPlayerEntity(netId) is PlayerEntity old) { old.C = c; old.Clan = clan; Recalc(old); Emit(EvType.Inventory, old.Id); return old; }
            var p = new PlayerEntity { C = c, X = x, Z = z, Remote = true, NetId = netId, Clan = clan };
            Recalc(p);
            p.Hp = p.Sheet.MaxHp;
            p.Play(StanceOf(p).Idle, true);
            return AddNet(p, netId, PlayerIdBase);
        }

        public void NetRemove(int netId) => NetRemove(NetEntity(netId));
        public void NetRemovePlayer(int sessionId) => NetRemove(NetPlayerEntity(sessionId));

        void NetRemove(Entity e)
        {
            if (e == null) return;
            Remove(e);
            if (Player?.Target == e) Player.Target = null;
        }

        /// <summary>O monstro do servidor acertou (ou errou) o meu personagem.</summary>
        public void NetHurt(int monsterNetId, HitResult r)
        {
            if (Player == null || !(NetEntity(monsterNetId) is MonsterEntity m)) return;
            m.Facing = (float)Math.Atan2(Player.X - m.X, Player.Z - m.Z);
            HurtPlayerLocal(Player, r, m);
        }

        void HurtPlayerLocal(PlayerEntity p, HitResult r, MonsterEntity from)
        {
            var keep = NetRole;
            NetRole = SimRole.Local;   // HurtPlayer completo (no cliente)
            try { HurtPlayer(p, r, from); } finally { NetRole = keep; }
        }

        /// <summary>Recompensa que o servidor mandou (eu matei, ou parte do grupo).</summary>
        public void NetKill(int monsterNetId, int exp, int gold, bool own)
        {
            if (Player == null) return;
            var m = NetEntity(monsterNetId) as MonsterEntity;
            if (own && Player.ExpBonusT > 0) exp = (int)(exp * (1f + Player.ExpBonusPct / 100f));
            GiveReward(Player, m, exp, 0, own);   // o ouro agora cai no chão (DropGold no servidor)
        }

        /// <summary>O servidor confirmou que eu peguei o item do chão.</summary>
        public void NetPicked(int groundNetId, string itemId, int count = 1)
        {
            var p = Player;
            if (p == null) return;
            if (itemId == GameDb.GoldId)
            {
                count = (int)Math.Round(Math.Max(1, count) * (1f + BuffSum(p, StateGoldPct) / 100f));
                p.C.Gold += Math.Max(1, count);
                Emit(EvType.ItemPicked, p.Id, NetIdBase + groundNetId, item: itemId);
                Emit(EvType.Message, p.Id, text: $"+{Math.Max(1, count)} de ouro.");
                Emit(EvType.Inventory, p.Id); Emit(EvType.Stats, p.Id);
                NetRemove(groundNetId);
                return;
            }
            int got = 0; string why = "";
            while (got < count && (why = p.C.Give(Db, itemId)) == "") got++;
            if (got < count) NetSend("drop", "item", itemId, "x", p.X, "z", p.Z, "n", count - got);   // sem espaço: o resto volta para o chão
            if (got == 0) Emit(EvType.Message, p.Id, text: why);
            else
            {
                Emit(EvType.ItemPicked, p.Id, NetIdBase + groundNetId, item: itemId);
                Emit(EvType.Message, p.Id, text: $"Pegou {(got > 1 ? got + "× " : "")}{Db.Item(itemId)?.Name}.");
                Emit(EvType.Inventory, p.Id);
            }
            NetRemove(groundNetId);
        }

        /// <summary>Troca concluída no servidor: sai o que eu ofereci, entra o que recebi.</summary>
        public void NetTradeDone(List<string> give, List<string> get, long goldGive, long goldGet, string with)
        {
            var c = Player?.C;
            if (c == null) return;
            foreach (var id in give) { int i = c.Inventory.IndexOf(id); if (i >= 0) c.Inventory.RemoveAt(i); }
            c.Gold = Math.Max(0, c.Gold - goldGive) + goldGet;
            foreach (var id in get)
                if (c.Give(Db, id) != "") NetSend("drop", "item", id, "x", Player.X, "z", Player.Z);
            Emit(EvType.Message, Player.Id, text: $"Troca com {with} concluída.");
            Emit(EvType.Inventory, Player.Id);
            Emit(EvType.Stats, Player.Id);
        }

        /// <summary>Mensagem para a janela de chat (o cliente online manda o que veio do servidor).</summary>
        public void NetMessage(string text) { if (Player != null) Emit(EvType.Message, Player.Id, text: text); }

        // ------------------------------------------------------------------ estados de monstro e skills de grupo
        /// <summary>Cliente: estados que a skill pôs no monstro (atordoado, cego, lento, DoT...) vão para o servidor.</summary>
        void NetMonsterState(MonsterEntity m)
        {
            if (NetRole != SimRole.Client || m == null || m.Id < NetIdBase) return;
            var dots = m.Dots.Select(d => (object)new List<object> { (double)d.dps, (double)d.left }).ToList();
            Outbox.Add(new Dictionary<string, object>
            {
                ["t"] = "mstate", ["m"] = (double)(m.Id - NetIdBase), ["stun"] = (double)m.StunT, ["blind"] = (double)m.BlindT, ["weak"] = (double)m.WeakT,
                ["wpct"] = (double)m.WeakPct, ["slow"] = (double)m.SlowT, ["disarm"] = (double)m.DisarmT, ["roar"] = (double)m.RoarT, ["rpct"] = (double)m.RoarPct,
                ["dots"] = dots,
            });
            m.Dots.Clear();   // o servidor é quem tira a vida
        }

        /// <summary>Servidor: aplica os estados que o cliente mandou (o maior tempo vale; DoT conta para quem usou).</summary>
        public void ServerMonsterState(PlayerEntity p, int monsterId, Dictionary<string, object> s)
        {
            if (!Entities.TryGetValue(monsterId, out var e) || !(e is MonsterEntity m) || m.Dead) return;
            m.StunT = Math.Max(m.StunT, (float)J.Num(s, "stun")); m.BlindT = Math.Max(m.BlindT, (float)J.Num(s, "blind"));
            float w = (float)J.Num(s, "weak"); if (w > m.WeakT) { m.WeakT = w; m.WeakPct = (float)J.Num(s, "wpct"); }
            m.SlowT = Math.Max(m.SlowT, (float)J.Num(s, "slow")); m.DisarmT = Math.Max(m.DisarmT, (float)J.Num(s, "disarm"));
            float r = (float)J.Num(s, "roar"); if (r > m.RoarT) { m.RoarT = r; m.RoarPct = (float)J.Num(s, "rpct"); }
            foreach (var d in J.Arr(s, "dots") ?? new List<object>())
                if (d is List<object> l && l.Count >= 2) m.Dots.Add(((float)(double)l[0], (float)(double)l[1], p.Id));
            m.Aggro = p;
            if (m.State != "return") m.State = "chase";
        }

        /// <summary>Cliente: skill de grupo (fortalecimento ou cura) vale também para os colegas perto.</summary>
        void NetPartySkillOut(SkillDef s, int lv)
        {
            if (NetRole == SimRole.Client) NetSend("party_skill", "skill", s.Id, "lv", lv);
        }

        /// <summary>Skill de grupo de um colega chegou: aplica em mim.</summary>
        public void NetPartySkill(string from, int skillId, int lv)
        {
            var p = Player;
            if (p == null || p.Dead || !Db.Skills.TryGetValue(skillId, out var s)) return;
            var st = s.At(lv).States;
            if (s.Type == "heal") Heal2008(p, s, st, "");
            else Buff2008(p, s, st, "");
            Emit(EvType.Message, p.Id, text: $"{from} usou {s.Name} no grupo.");
        }

        /// <summary>Um sacerdote me ressuscitou: levanto aqui mesmo com 30% da vida.</summary>
        public void NetResurrect(string from)
        {
            var p = Player;
            if (p == null || !p.Dead) return;
            p.Dead = false; p.Action = "idle"; p.ReviveT = 0;
            p.Hp = Math.Max(1, p.Sheet.MaxHp * 0.3f); p.Mp = Math.Max(p.Mp, p.Sheet.MaxMp * 0.3f);
            p.Play(StanceOf(p).Idle, true, 1, true);
            Emit(EvType.Revived, p.Id);
            Emit(EvType.Message, p.Id, text: $"{from} ressuscitou você!");
            Emit(EvType.Stats, p.Id);
        }

        // ------------------------------------------------------------------ duelo (PvP)
        public bool CanPvp(PlayerEntity foe) => foe != null && foe.Remote && DuelWith != 0 && !DuelPaused && foe.NetId == DuelWith && !foe.Dead;

        void PvpHit(PlayerEntity p, PlayerEntity foe, HitResult r)
        {
            Events.Add(new SimEvent { Type = EvType.Hit, Entity = p.Id, Target = foe.Id, Hit = r });
            if (r.Hit && !r.Block) WearWeapon(p);
            NetSend("pvp", "to", foe.NetId, "h", r.Hit, "b", r.Block, "c", r.Crit, "d", r.Damage);
        }

        /// <summary>Golpe de duelo recebido. No duelo ninguém morre: quem chega a 0 perde o duelo com 1 de vida.</summary>
        public void NetPvpHurt(int fromNetId, HitResult r)
        {
            var p = Player;
            if (p == null || p.Dead) return;
            var from = NetPlayerEntity(fromNetId);
            Events.Add(new SimEvent { Type = EvType.Hit, Entity = from?.Id ?? 0, Target = p.Id, Hit = r, Fx = "42103202" });
            if (!r.Hit || r.Block || DuelWith == 0 || DuelPaused) return;
            if (p.InvincibleT > 0 || p.God) r.Damage = 0;
            WearArmor(p);
            p.Hp -= r.Damage;
            if (p.Hp <= 0)
            {
                p.Hp = 1;
                DuelPaused = true;
                NetSend("duel_lost");   // o servidor decide: próxima rodada ou fim (duel_round / duel_end)
                Emit(EvType.Message, p.Id, text: "Você perdeu a rodada.");
            }
            else if (p.Action == "idle" && p.Path.Count == 0)
            {
                p.Action = "hurt"; p.ActionT = 0; p.ActionLen = 0.35f;
                p.Play(StanceOf(p).Hit, false, 1, true);
            }
            Emit(EvType.Stats, p.Id);
        }

        // ------------------------------------------------------------------ servidor
        /// <summary>Servidor: representante de um jogador que entrou no mapa.</summary>
        public PlayerEntity AddProxy(Character c, int netId)
        {
            var p = new PlayerEntity { C = c, X = c.X, Z = c.Z, NetId = netId };
            Add(p);
            Recalc(p);
            p.Hp = p.Sheet.MaxHp;
            Proxies.Add(p);
            return p;
        }

        public void RemoveProxy(PlayerEntity p)
        {
            Proxies.Remove(p);
            foreach (var m in Entities.Values.OfType<MonsterEntity>()) if (m.Aggro == p) m.Aggro = null;
            if (Entities.ContainsKey(p.Id)) Remove(p);
        }

        /// <summary>Servidor: golpe que o cliente sorteou contra um monstro.</summary>
        public void ServerHit(PlayerEntity p, int monsterId, HitResult r, string fx)
        {
            if (!Entities.TryGetValue(monsterId, out var e) || !(e is MonsterEntity m) || m.Dead) return;
            if (p.Dist(m) > 30f) return;   // longe demais: ignora
            DamageMonster(p, m, r, fx);
        }

        /// <summary>Servidor: quem pegou o item primeiro leva (devolve o id do item ou null).</summary>
        public string ServerPickup(PlayerEntity p, int groundId) => ServerPickup(p, groundId, out _);

        public string ServerPickup(PlayerEntity p, int groundId, out int count)
        {
            count = 0;
            if (!Entities.TryGetValue(groundId, out var e) || !(e is GroundItem g) || p.Dist(g) > 6f) return null;
            Remove(g);
            count = g.Count;
            return g.ItemId;
        }
    }
}
