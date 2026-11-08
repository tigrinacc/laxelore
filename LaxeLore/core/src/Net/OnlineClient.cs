using System;
using System.Collections.Generic;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;
using LaxeLore.Core.World;

namespace LaxeLore.Core.Net
{
    /// <summary>
    /// Lado do cliente do jogo online: liga a Simulation do cliente (papel <see cref="SimRole.Client"/>) ao servidor.
    /// Manda a posição, o personagem e o que a Simulation pôs na saída; aplica o que chega (monstros, outros jogadores,
    /// dano, EXP, itens) e guarda o estado social (grupo, clã, amigos, troca, duelo, pedidos, chat) para a interface.
    /// Não depende de engine: os testes usam dois destes contra um servidor no mesmo processo.
    /// </summary>
    public sealed class OnlineClient : IDisposable
    {
        public sealed class Member { public int Id, Level, Cls, Map; public string Name = ""; public float Hp, MaxHp; public bool Online; public string MapName = ""; }
        public sealed class Ask { public string Kind = "", From = "", Text = ""; public Simulation.DuelRules Rules; }
        public sealed class TradeState
        {
            public string With = "";
            public List<string> Mine = new List<string>(), Theirs = new List<string>();
            public long MyGold, TheirGold;
            public bool MeOk, ThemOk;
        }

        public NetLink Link;
        public Simulation Sim;
        public readonly GameDb Db;
        public int MyId;
        public int Online;
        /// <summary>Golpes de monstro recebidos do servidor (acertos e erros).</summary>
        public int HurtCount;
        public string Status = "";
        /// <summary>Muda a cada atualização do estado social (a interface redesenha quando muda).</summary>
        public int Rev;

        public string PartyLeader = "";
        public List<Member> Party = new List<Member>();
        public string ClanName = "", ClanLeader = "";
        public List<Member> Clan = new List<Member>();
        public List<Member> Friends = new List<Member>();
        public readonly Queue<Ask> Asks = new Queue<Ask>();
        public TradeState Trade;
        public string DuelName = "";
        /// <summary>Duelo de 2008: regras, placar e quando o tempo acaba (segundos do relógio do jogo; 0 = sem limite).</summary>
        public Simulation.DuelRules DuelRules;
        public int DuelMine, DuelTheirs;
        public double DuelEnds;
        public double Clock;
        public readonly List<(string ch, string from, string text)> Chat = new List<(string, string, string)>();
        public List<Member> Who = new List<Member>();

        float posT, charT;
        string charSig = "";

        public OnlineClient(GameDb db) { Db = db; }

        public bool Connected => Link != null && Link.Connected;

        public string Connect(string host, int port, Character c)
        {
            try { Link = NetLink.Connect(host, port); }
            catch (Exception e) { Status = e.Message; return Status; }
            Link.Send("hello", "v", NetLink.Version, "char", c.ToJson());
            charSig = Sig(c);
            Status = "conectado";
            return "";
        }

        /// <summary>Espera o "welcome" (até timeoutMs). Devolve "" ou o motivo.</summary>
        public string WaitWelcome(int timeoutMs = 4000)
        {
            var t0 = DateTime.UtcNow;
            while ((DateTime.UtcNow - t0).TotalMilliseconds < timeoutMs)
            {
                while (Link.Poll(out var m))
                {
                    string t = J.Str(m, "t");
                    if (t == "welcome") { MyId = J.Int(m, "id"); Online = J.Int(m, "online"); return ""; }
                    if (t == "bye") return Status = J.Str(m, "why");
                    pending.Add(m);
                }
                if (!Link.Connected) return Status = "conexão caiu";
                System.Threading.Thread.Sleep(10);
            }
            return Status = "o servidor não respondeu";
        }
        readonly List<Dictionary<string, object>> pending = new List<Dictionary<string, object>>();

        /// <summary>Nova Simulation (entrou no jogo ou trocou de mapa). Avisa o servidor da troca de mapa.</summary>
        public void Attach(Simulation sim, bool mapChange)
        {
            Sim = sim;
            if (mapChange && Connected && sim.Player != null)
                Link.Send("map", "map", sim.Map.Id, "x", sim.Player.X, "z", sim.Player.Z);
            var keep = pending.ToList();
            pending.Clear();
            foreach (var m in keep) Apply(m);
        }

        static string Sig(Character c) => $"{c.Level}|{c.ClassId}|{string.Join(",", c.Equip.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value))}|{string.Join(",", c.Attrs)}|{c.Hair}|{c.HairColor}|{c.Face}";

        public void Update(float dt)
        {
            Clock += dt;
            if (Link == null) return;
            if (!Link.Connected) { if (Status != "desconectado") { Status = "desconectado"; Sim?.NetMessage("Conexão com o servidor perdida."); Rev++; } return; }
            var p = Sim?.Player;
            if (p != null)
            {
                posT -= dt;
                if (posT <= 0)
                {
                    posT = 0.1f;
                    Link.Send("pos", "x", p.X, "z", p.Z, "y", p.Y, "f", p.Facing, "a", p.Anim, "l", p.AnimLoop, "s", p.AnimSpeed, "n", p.AnimSerial,
                              "hp", p.Hp, "d", p.Dead, "hid", p.HiddenT > 0);
                }
                charT -= dt;
                if (charT <= 0)
                {
                    charT = 1f;
                    var sig = Sig(p.C);
                    if (sig != charSig) { charSig = sig; Link.Send("char", "char", p.C.ToJson()); }
                }
            }
            if (Sim != null)
            {
                foreach (var m in Sim.Outbox) Link.Send(m);
                Sim.Outbox.Clear();
            }
            while (Link.Poll(out var msg))
            {
                if (Sim == null) { pending.Add(msg); continue; }
                Apply(msg);
            }
        }

        static HitResult Hit(Dictionary<string, object> m) => new HitResult { Hit = J.Bool(m, "h"), Block = J.Bool(m, "b"), Crit = J.Bool(m, "c"), Damage = J.Int(m, "d") };

        static Member ToMember(object o) => new Member
        {
            Id = J.Int(o, "id"), Name = J.Str(o, "name"), Level = J.Int(o, "level"), Cls = J.Int(o, "cls"), Map = J.Int(o, "map"),
            Hp = (float)J.Num(o, "hp"), MaxHp = (float)J.Num(o, "mhp", 1), Online = J.Bool(o, "online", true), MapName = J.Str(o, "map"),
        };

        void Apply(Dictionary<string, object> m)
        {
            var sim = Sim;
            // mensagem de outro mapa (chegou durante a viagem): ignora
            if (m.ContainsKey("map") && J.Int(m, "map") != sim.Map.Id) return;
            switch (J.Str(m, "t"))
            {
                case "snap":
                    foreach (var o in J.Arr(m, "add") ?? new List<object>())
                    {
                        int id = J.Int(o, "id");
                        if (J.Str(o, "k") == "g") sim.NetItem(id, J.Str(o, "item"), (float)J.Num(o, "x"), (float)J.Num(o, "z"), J.Int(o, "n", 1));
                        else if (sim.NetMonster(id, J.Str(o, "def"), (float)J.Num(o, "x"), (float)J.Num(o, "z")) != null) Upd(sim.NetEntity(id), o);
                    }
                    foreach (var o in J.Arr(m, "upd") ?? new List<object>()) Upd(sim.NetEntity(J.Int(o, "id")), o);
                    foreach (var id in J.Ints(m, "rm")) sim.NetRemove(id);
                    foreach (var o in J.Arr(m, "pl") ?? new List<object>()) Upd(sim.NetPlayerEntity(J.Int(o, "id")), o);
                    break;
                case "pjoin":
                case "pchar":
                {
                    var c = Character.FromJson(J.Obj(m, "char"));
                    var pe = sim.NetPlayerEntity(J.Int(m, "id"));
                    sim.NetPlayer(J.Int(m, "id"), c, pe?.X ?? (float)J.Num(m, "x", c.X), pe?.Z ?? (float)J.Num(m, "z", c.Z), J.Str(m, "clan"));
                    break;
                }
                case "pleave": sim.NetRemovePlayer(J.Int(m, "id")); break;
                case "hurt": HurtCount++; sim.NetHurt(J.Int(m, "m"), Hit(m)); break;
                case "kill": sim.NetKill(J.Int(m, "m"), J.Int(m, "exp"), J.Int(m, "gold"), J.Bool(m, "own")); break;
                case "picked": sim.NetPicked(J.Int(m, "g"), J.Str(m, "item"), J.Int(m, "n", 1)); break;
                case "rmone": sim.NetRemove(J.Int(m, "id")); break;
                case "party_skill": sim.NetPartySkill(J.Str(m, "from"), J.Int(m, "skill"), J.Int(m, "lv")); break;
                case "res": sim.NetResurrect(J.Str(m, "from")); break;
                case "pvp_hurt": sim.NetPvpHurt(J.Int(m, "from"), Hit(m)); break;
                case "sys": sim.NetMessage(J.Str(m, "text")); Chat.Add(("sys", "", J.Str(m, "text"))); Rev++; break;
                case "chat":
                {
                    string ch = J.Str(m, "ch"), from = J.Str(m, "from"), text = J.Str(m, "text");
                    Chat.Add((ch, from, text));
                    if (Chat.Count > 200) Chat.RemoveAt(0);
                    Rev++;
                    break;
                }
                case "ask": Asks.Enqueue(new Ask { Kind = J.Str(m, "kind"), From = J.Str(m, "from"), Text = J.Str(m, "text"), Rules = J.Str(m, "kind") == "duel" ? RulesOf(m) : null }); Rev++; break;
                case "party":
                    PartyLeader = J.Str(m, "leader");
                    Party = (J.Arr(m, "members") ?? new List<object>()).Select(ToMember).ToList();
                    Rev++;
                    break;
                case "clan":
                    ClanName = J.Str(m, "name"); ClanLeader = J.Str(m, "leader");
                    Clan = (J.Arr(m, "members") ?? new List<object>()).Select(ToMember).ToList();
                    if (sim.Player != null) sim.Player.Clan = ClanName;
                    Rev++;
                    break;
                case "friends": Friends = (J.Arr(m, "list") ?? new List<object>()).Select(ToMember).ToList(); Rev++; break;
                case "who": Who = (J.Arr(m, "list") ?? new List<object>()).Select(ToMember).ToList(); Rev++; break;
                case "trade_open": Trade = new TradeState { With = J.Str(m, "with") }; Rev++; break;
                case "trade_offer": if (Trade != null) { Trade.Theirs = J.Strs(m, "items"); Trade.TheirGold = (long)J.Num(m, "gold"); Rev++; } break;
                case "trade_state": if (Trade != null) { Trade.MeOk = J.Bool(m, "me"); Trade.ThemOk = J.Bool(m, "them"); Rev++; } break;
                case "trade_done":
                    sim.NetTradeDone(J.Strs(m, "give"), J.Strs(m, "get"), (long)J.Num(m, "gold_give"), (long)J.Num(m, "gold_get"), J.Str(m, "with"));
                    Trade = null; Rev++;
                    break;
                case "trade_close": Trade = null; sim.NetMessage(J.Str(m, "why")); Rev++; break;
                case "duel_pending":
                    DuelName = J.Str(m, "name"); DuelRules = RulesOf(m); DuelMine = DuelTheirs = 0;
                    sim.DuelWith = J.Int(m, "with"); sim.DuelPaused = true;
                    sim.NetMessage($"4 segundos para o duelo contra {DuelName} começar ({DuelRules.Text}).");
                    Rev++;
                    break;
                case "duel_start":
                    sim.DuelWith = J.Int(m, "with"); DuelName = J.Str(m, "name"); sim.DuelPaused = false;
                    DuelRules ??= RulesOf(m);
                    DuelEnds = DuelRules.Time > 0 ? Clock + DuelRules.Time : 0;
                    sim.NetMessage($"O duelo começou! Fique a até 30 m de onde começou: quem sai do campo perde a rodada.");
                    Rev++;
                    break;
                case "duel_round":
                    DuelMine = J.Int(m, "mine"); DuelTheirs = J.Int(m, "theirs");
                    sim.DuelPaused = true;
                    sim.NetDuelRound(DuelMine, DuelTheirs, DuelName);
                    if (J.Str(m, "why") is string rw && rw != "") sim.NetMessage(rw);
                    Rev++;
                    break;
                case "duel_end":
                    if (J.Str(m, "why") is string ew && ew != "") sim.NetMessage(ew);
                    sim.NetDuelEnd(J.Int(m, "result", J.Bool(m, "won") ? 1 : -1), J.Str(m, "mode", "normal"), (long)J.Num(m, "bet"), J.Str(m, "name"));
                    sim.DuelPaused = false; DuelName = ""; DuelRules = null; DuelEnds = 0; Rev++;
                    break;
                case "bye": Status = J.Str(m, "why"); sim.NetMessage("Servidor: " + Status); Link.Dispose(); Rev++; break;
            }
        }

        void Upd(Entity e, object o)
        {
            if (e == null) return;
            Sim.NetUpdate(e, (float)J.Num(o, "x"), (float)J.Num(o, "z"), (float)J.Num(o, "f"), J.Str(o, "a"), J.Bool(o, "l", true),
                          (float)J.Num(o, "s", 1), J.Int(o, "n"), (float)J.Num(o, "hp"), J.Bool(o, "d"), J.Bool(o, "v", true));
        }

        // ------------------------------------------------------------------ comandos para a interface
        public void Say(string ch, string text, string to = "") => Link?.Send("chat", "ch", ch, "text", text, "to", to);
        public void PartyInvite(string name) => Link?.Send("party_invite", "to", name);
        public void PartyLeave() => Link?.Send("party_leave");
        public void PartyKick(string name) => Link?.Send("party_kick", "name", name);
        public void TradeRequest(string name) => Link?.Send("trade_req", "to", name);
        public void TradeOffer(List<string> items, long gold)
        {
            if (Trade == null) return;
            Trade.Mine = items.ToList(); Trade.MyGold = gold;
            Link?.Send("trade_offer", "items", items.Cast<object>().ToList(), "gold", gold);
            Rev++;
        }
        public void TradeOk() => Link?.Send("trade_ok");
        public void TradeCancel() => Link?.Send("trade_cancel");
        public void ClanCreate(string name) => Link?.Send("clan_create", "name", name);
        public void ClanInvite(string name) => Link?.Send("clan_invite", "to", name);
        public void ClanLeave() => Link?.Send("clan_leave");
        public void FriendAdd(string name) => Link?.Send("friend_add", "name", name);
        public void FriendDel(string name) => Link?.Send("friend_del", "name", name);
        public void DuelRequest(string name, Simulation.DuelRules r = null)
        {
            r ??= new Simulation.DuelRules();
            Link?.Send("duel_req", "to", name, "time", r.Time, "wins", r.Wins, "mode", r.Mode, "bet", r.Bet);
        }
        public void DuelGiveUp() => Link?.Send("duel_giveup");
        static Simulation.DuelRules RulesOf(object m) => new Simulation.DuelRules
            { Time = J.Int(m, "time", 180), Wins = J.Int(m, "wins", 1), Mode = J.Str(m, "mode", "normal"), Bet = (long)J.Num(m, "bet") };
        public void RequestWho() => Link?.Send("who");

        /// <summary>Responde ao pedido da vez (grupo, troca, clã, duelo).</summary>
        public void Answer(Ask a, bool yes)
        {
            if (a == null || !yes) return;
            Link?.Send(a.Kind + "_accept", "from", a.From);
        }

        public void Dispose() => Link?.Dispose();
    }
}
