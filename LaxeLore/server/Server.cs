using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.Net;
using LaxeLore.Core.Rules;
using LaxeLore.Core.World;

namespace LaxeLore.Server
{
    sealed class Disk : IFileSource
    {
        readonly string root;
        public Disk(string r) { root = r; }
        public bool Exists(string p) => File.Exists(Path.Combine(root, p));
        public string ReadText(string p) => File.ReadAllText(Path.Combine(root, p));
        public byte[] ReadBytes(string p) => File.ReadAllBytes(Path.Combine(root, p));
    }

    /// <summary>Um jogador conectado.</summary>
    sealed class Session
    {
        public int Id;
        public NetLink Link;
        public Character C;
        public string Name => C?.Name ?? "?";
        public MapWorld World;
        public PlayerEntity Proxy;
        public Party Party;
        public Session PartyAsk, TradeAsk, DuelAsk, ClanAsk;
        public Trade Trade;
        public Session Duel;
        public DuelMatch Match;
        /// <summary>Regras do pedido de duelo que este jogador recebeu.</summary>
        public Simulation.DuelRules AskRules;
        /// <summary>O que este cliente já sabe de cada entidade (assinatura do último envio).</summary>
        public readonly Dictionary<int, string> Known = new Dictionary<int, string>();
        public bool InGame => C != null && World != null;
        public void Send(string t, params object[] kv) => Link.Send(t, kv);
        public void Msg(string text) => Send("sys", "text", text);
    }

    /// <summary>Um mapa vivo no servidor: a Simulation com os monstros e os representantes dos jogadores.</summary>
    sealed class MapWorld
    {
        public MapDef Map;
        public Simulation Sim;
        public readonly List<Session> Players = new List<Session>();
    }

    /// <summary>Duelo de 2008: regras, placar, contagem, tempo e o centro do campo (30 m).</summary>
    sealed class DuelMatch
    {
        public Session A, B;
        public Simulation.DuelRules Rules;
        public int WinsA, WinsB, Rounds;
        public float Countdown = 4f, Left, Pause;
        public float Cx, Cz;
        public bool Started;
        public const float Field = 30f;
    }

    sealed class Party
    {
        public Session Leader;
        public readonly List<Session> Members = new List<Session>();
    }

    sealed class Trade
    {
        public Session A, B;
        public List<string> ItemsA = new List<string>(), ItemsB = new List<string>();
        public long GoldA, GoldB;
        public bool OkA, OkB;
        public Session Other(Session s) => s == A ? B : A;
    }

    /// <summary>
    /// Servidor do LaxeLore (PROJETO: o servidor original nunca foi publicado). Mapas com monstros e itens no chão,
    /// grupo (EXP dividida pela tabela do Priston Tale), troca, clã, amigos, duelo e chat. Os personagens ficam
    /// salvos nos clientes; o servidor guarda só clãs e listas de amigos (pasta server_data).
    /// </summary>
    public sealed class GameServer
    {
        public const float Tick = 0.05f;          // 20 por segundo
        public const float ViewRange = 80f;       // monstros e itens mandados ao cliente
        public const float PartyRange = 45f;      // PT: PARTY_GETTING_DIST (17·64 unidades)
        public const int PartyMax = 6;
        /// <summary>ORIGINAL do Priston Tale (SrcServer/PartySever.cpp, PartyExpTable): % da EXP para quem matou e para cada colega, por tamanho do grupo.</summary>
        public static readonly int[,] PartyExpTable = { { 100, 0 }, { 65, 65 }, { 50, 50 }, { 45, 45 }, { 40, 40 }, { 37, 37 }, { 22, 21 }, { 20, 20 } };

        readonly GameDb db;
        readonly IFileSource fs;
        readonly string dataDir;
        readonly TcpListener listener;
        readonly List<Session> sessions = new List<Session>();
        readonly Dictionary<int, MapWorld> worlds = new Dictionary<int, MapWorld>();
        int nextSession = 1;
        float snapT, partyT;
        public int Port { get; }
        public Action<string> Log = Console.WriteLine;

        // persistência: clãs e amigos
        readonly Dictionary<string, (string leader, List<string> members)> clans = new Dictionary<string, (string, List<string>)>();
        readonly Dictionary<string, HashSet<string>> friends = new Dictionary<string, HashSet<string>>();

        public GameServer(string projectDir, int port = NetLink.DefaultPort)
        {
            fs = new Disk(projectDir);
            db = GameDb.Load(fs);
            dataDir = Path.Combine(projectDir, "server", "server_data");
            Directory.CreateDirectory(dataDir);
            LoadSocial();
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        volatile bool stopping;

        public void Stop()
        {
            stopping = true;
            System.Threading.Thread.Sleep(100);
            foreach (var s in sessions) s.Link.Dispose();
            listener.Stop();
        }

        /// <summary>Roda para sempre (Ctrl+C para parar).</summary>
        public void Run()
        {
            Log($"LaxeLore servidor na porta {Port}. {db.Maps.Count} mapas, {db.Monsters.Count} monstros.");
            var sw = Stopwatch.StartNew();
            double last = 0;
            while (!stopping)
            {
                double now = sw.Elapsed.TotalSeconds;
                if (now - last < Tick) { System.Threading.Thread.Sleep(2); continue; }
                Step((float)Math.Min(0.25, now - last));
                last = now;
            }
        }

        /// <summary>Um passo do servidor: conexões, mensagens, mapas e o que mandar para cada cliente.</summary>
        public void Step(float dt)
        {
            while (listener.Pending())
            {
                var s = new Session { Id = nextSession++, Link = new NetLink(listener.AcceptTcpClient()) };
                s.Link.Tag = s;
                sessions.Add(s);
            }
            foreach (var s in sessions.ToList())
            {
                while (s.Link.Poll(out var m))
                {
                    try { Handle(s, m); }
                    catch (Exception e) { Log($"[{s.Name}] erro em {J.Str(m, "t")}: {e.Message}"); }
                }
                if (!s.Link.Connected) Drop(s);
            }
            TickDuels(dt);
            foreach (var w in worlds.Values.Where(w => w.Players.Count > 0).ToList())
            {
                w.Sim.Tick(dt);
                w.Sim.Events.Clear();
            }
            snapT -= dt;
            if (snapT <= 0)
            {
                snapT = 0.1f;
                foreach (var s in sessions.Where(x => x.InGame)) Snapshot(s);
            }
            partyT -= dt;
            if (partyT <= 0)
            {
                partyT = 1f;
                foreach (var p in sessions.Where(x => x.Party != null && x.Party.Leader == x).Select(x => x.Party)) PushParty(p);
            }
        }

        // ================================================================== mapas
        MapWorld World(int mapId)
        {
            if (worlds.TryGetValue(mapId, out var w)) return w;
            if (!db.Maps.TryGetValue(mapId, out var map)) return null;
            var grid = TerrainGrid.Load(fs.ReadBytes($"assets/maps/{map.Folder}.grid"));
            w = new MapWorld { Map = map, Sim = new Simulation(db, map, grid, 0, SimRole.Server) };
            w.Sim.OnServerKill = (p, m) => OnKill(w, p, m);
            w.Sim.OnServerHurt = (p, r, m) => BySession(w, p)?.Send("hurt", "m", m.Id, "h", r.Hit, "b", r.Block, "c", r.Crit, "d", r.Damage);
            worlds[mapId] = w;
            Log($"mapa {map.Name} carregado ({w.Sim.Entities.Count} entidades)");
            return w;
        }

        Session BySession(MapWorld w, PlayerEntity p) => w.Players.FirstOrDefault(s => s.Proxy == p);

        void Enter(Session s, int mapId, float x, float z)
        {
            Leave(s);
            var w = World(mapId) ?? World(40001);
            s.C.MapId = w.Map.Id; s.C.X = x; s.C.Z = z;
            s.World = w;
            s.Proxy = w.Sim.AddProxy(s.C, s.Id);
            s.Known.Clear();
            w.Players.Add(s);
            foreach (var o in w.Players.Where(o => o != s))
            {
                o.Send("pjoin", "id", s.Id, "char", s.C.ToJson(), "x", s.Proxy.X, "z", s.Proxy.Z, "clan", ClanOf(s.Name) ?? "", "map", w.Map.Id);
                s.Send("pjoin", "id", o.Id, "char", o.C.ToJson(), "x", o.Proxy.X, "z", o.Proxy.Z, "clan", ClanOf(o.Name) ?? "", "map", w.Map.Id);
            }
        }

        void Leave(Session s)
        {
            var w = s.World;
            if (w == null) return;
            w.Players.Remove(s);
            if (s.Proxy != null) w.Sim.RemoveProxy(s.Proxy);
            foreach (var o in w.Players) o.Send("pleave", "id", s.Id);
            s.World = null; s.Proxy = null;
            if (s.Duel != null) EndDuel(s.Duel, s.Duel, s);
        }

        /// <summary>Monstros e itens perto do jogador: novos, mudados e os que sumiram.</summary>
        void Snapshot(Session s)
        {
            var sim = s.World.Sim;
            var p = s.Proxy;
            var add = new List<object>();
            var upd = new List<object>();
            var seen = new HashSet<int>();
            foreach (var e in sim.Entities.Values)
            {
                if (e is MonsterEntity m)
                {
                    if (p.Dist(m) > ViewRange) continue;
                    seen.Add(m.Id);
                    string sig = $"{m.X:0.0}|{m.Z:0.0}|{m.Facing:0.0}|{m.Anim}|{m.AnimSerial}|{(int)m.Hp}|{m.Dead}|{m.Visible}";
                    if (s.Known.TryGetValue(m.Id, out var old) && old == sig) continue;
                    var o = new Dictionary<string, object>
                    {
                        ["id"] = (double)m.Id, ["x"] = (double)m.X, ["z"] = (double)m.Z, ["f"] = (double)m.Facing, ["a"] = m.Anim,
                        ["l"] = m.AnimLoop, ["s"] = (double)m.AnimSpeed, ["n"] = (double)m.AnimSerial, ["hp"] = (double)m.Hp,
                        ["d"] = m.Dead, ["v"] = m.Visible,
                    };
                    if (!s.Known.ContainsKey(m.Id)) { o["k"] = "m"; o["def"] = m.Def.Id; add.Add(o); }
                    else upd.Add(o);
                    s.Known[m.Id] = sig;
                }
                else if (e is GroundItem g)
                {
                    if (p.Dist(g) > ViewRange) continue;
                    seen.Add(g.Id);
                    if (s.Known.ContainsKey(g.Id)) continue;
                    s.Known[g.Id] = "g";
                    add.Add(new Dictionary<string, object> { ["k"] = "g", ["id"] = (double)g.Id, ["item"] = g.ItemId, ["x"] = (double)g.X, ["z"] = (double)g.Z, ["n"] = (double)g.Count });
                }
            }
            var gone = s.Known.Keys.Where(k => !seen.Contains(k)).ToList();
            foreach (var k in gone) s.Known.Remove(k);
            // outros jogadores do mapa
            var pls = new List<object>();
            foreach (var o in s.World.Players)
            {
                if (o == s || o.Proxy == null) continue;
                var q = o.Proxy;
                pls.Add(new Dictionary<string, object>
                {
                    ["id"] = (double)o.Id, ["x"] = (double)q.X, ["z"] = (double)q.Z, ["f"] = (double)q.Facing, ["a"] = q.Anim, ["l"] = q.AnimLoop,
                    ["s"] = (double)q.AnimSpeed, ["n"] = (double)q.AnimSerial, ["hp"] = (double)q.Hp, ["d"] = q.Dead, ["v"] = q.HiddenT <= 0,
                });
            }
            if (add.Count == 0 && upd.Count == 0 && gone.Count == 0 && pls.Count == 0) return;
            s.Link.Send(new Dictionary<string, object>
            {
                ["t"] = "snap", ["map"] = (double)s.World.Map.Id, ["add"] = add, ["upd"] = upd, ["rm"] = gone.Select(x => (object)(double)x).ToList(), ["pl"] = pls,
            });
        }

        // ================================================================== mensagens
        void Handle(Session s, Dictionary<string, object> m)
        {
            string t = J.Str(m, "t");
            if (t == "hello") { Hello(s, m); return; }
            if (!s.InGame) return;
            switch (t)
            {
                case "pos":
                {
                    var p = s.Proxy;
                    p.X = (float)J.Num(m, "x"); p.Z = (float)J.Num(m, "z"); p.Y = (float)J.Num(m, "y");
                    p.Facing = (float)J.Num(m, "f");
                    string a = J.Str(m, "a");
                    if (a != "") { p.Anim = a; p.AnimLoop = J.Bool(m, "l", true); p.AnimSpeed = (float)J.Num(m, "s", 1); p.AnimSerial = J.Int(m, "n"); }
                    p.Hp = (float)J.Num(m, "hp", p.Hp);
                    p.Dead = J.Bool(m, "d");
                    p.HiddenT = J.Bool(m, "hid") ? 1f : 0f;
                    s.C.X = p.X; s.C.Z = p.Z;
                    break;
                }
                case "char":
                {
                    var c = Character.FromJson(J.Obj(m, "char"));
                    c.MapId = s.C.MapId; c.X = s.C.X; c.Z = s.C.Z;
                    s.C = c; s.Proxy.C = c;
                    s.World.Sim.Recalc(s.Proxy);
                    foreach (var o in s.World.Players.Where(o => o != s)) o.Send("pchar", "id", s.Id, "char", c.ToJson(), "clan", ClanOf(s.Name) ?? "");
                    break;
                }
                case "map":
                    Enter(s, J.Int(m, "map"), (float)J.Num(m, "x"), (float)J.Num(m, "z"));
                    break;
                case "hit":
                    s.World.Sim.ServerHit(s.Proxy, J.Int(m, "m"), new HitResult { Hit = J.Bool(m, "h"), Block = J.Bool(m, "b"), Crit = J.Bool(m, "c"), Damage = J.Int(m, "d") }, J.Str(m, "fx"));
                    break;
                case "pickup":
                {
                    int g = J.Int(m, "g");
                    var item = s.World.Sim.ServerPickup(s.Proxy, g, out int n);
                    if (item != null) s.Send("picked", "g", g, "item", item, "n", n);
                    else s.Send("rmone", "id", g);
                    break;
                }
                case "mstate":
                    s.World.Sim.ServerMonsterState(s.Proxy, J.Int(m, "m"), m);
                    break;
                case "party_skill":
                    if (s.Party != null)
                        foreach (var o in s.Party.Members.Where(o => o != s && o.World == s.World && o.Proxy != null && o.Proxy.Dist(s.Proxy) < 25f))
                            o.Send("party_skill", "from", s.Name, "skill", J.Int(m, "skill"), "lv", J.Int(m, "lv"));
                    break;
                case "res":
                {
                    var o = Find(J.Int(m, "to"));
                    if (o != null && o.World == s.World && o.Proxy.Dead && o.Proxy.Dist(s.Proxy) < 15f) o.Send("res", "from", s.Name);
                    break;
                }
                case "drop":
                    s.World.Sim.DropItem(J.Str(m, "item"), (float)J.Num(m, "x"), (float)J.Num(m, "z"), Math.Clamp(J.Int(m, "n", 1), 1, 100));
                    break;
                case "chat": Chat(s, J.Str(m, "ch", "all"), J.Str(m, "text"), J.Str(m, "to")); break;
                case "party_invite": PartyInvite(s, Find(J.Str(m, "to"))); break;
                case "party_accept": PartyAccept(s); break;
                case "party_leave": PartyLeave(s); break;
                case "party_kick": if (s.Party?.Leader == s) PartyLeave(Find(J.Str(m, "name")), "foi tirado do grupo"); break;
                case "trade_req": TradeRequest(s, Find(J.Str(m, "to"))); break;
                case "trade_accept": TradeAccept(s); break;
                case "trade_offer": TradeOffer(s, J.Strs(m, "items"), (long)J.Num(m, "gold")); break;
                case "trade_ok": TradeOk(s); break;
                case "trade_cancel": TradeClose(s.Trade, $"{s.Name} cancelou a troca."); break;
                case "clan_create": ClanCreate(s, J.Str(m, "name").Trim()); break;
                case "clan_invite": ClanInvite(s, Find(J.Str(m, "to"))); break;
                case "clan_accept": ClanAccept(s); break;
                case "clan_leave": ClanLeave(s.Name); break;
                case "clan_kick": if (ClanOf(s.Name) is string cn && clans[cn].leader == s.Name) ClanLeave(J.Str(m, "name")); break;
                case "friend_add": FriendAdd(s, J.Str(m, "name").Trim()); break;
                case "friend_del": FriendDel(s, J.Str(m, "name")); break;
                case "duel_req":
                    DuelRequest(s, Find(J.Str(m, "to")), new Simulation.DuelRules
                    {
                        Time = J.Int(m, "time", 180) > 0 ? 180 : 0, Wins = J.Int(m, "wins", 1) > 1 ? 2 : 1,
                        Mode = J.Str(m, "mode", "normal") is var md && (md == "test" || md == "bet") ? md : "normal",
                        Bet = Math.Max(0, Math.Min(100_000_000, (long)J.Num(m, "bet"))),
                    });
                    break;
                case "duel_giveup": if (s.Match != null) RoundLost(s.Match, s, $"{s.Name} desistiu do duelo.", giveUp: true); break;
                case "duel_accept": DuelAccept(s); break;
                case "pvp":
                {
                    var o = Find(J.Int(m, "to"));
                    if (o != null && s.Duel == o && o.Duel == s)
                        o.Send("pvp_hurt", "from", s.Id, "h", J.Bool(m, "h"), "b", J.Bool(m, "b"), "c", J.Bool(m, "c"), "d", J.Int(m, "d"));
                    break;
                }
                case "duel_lost": if (s.Match != null && s.Match.Started && s.Match.Pause <= 0) RoundLost(s.Match, s, ""); break;
                case "who":
                    s.Send("who", "list", sessions.Where(x => x.InGame).Select(x => (object)new Dictionary<string, object>
                    { ["name"] = x.Name, ["level"] = (double)x.C.Level, ["map"] = x.World.Map.Name }).ToList());
                    break;
            }
        }

        void Hello(Session s, Dictionary<string, object> m)
        {
            if (J.Int(m, "v") != NetLink.Version) { s.Send("bye", "why", "Versão diferente do servidor."); s.Link.Dispose(); return; }
            var c = Character.FromJson(J.Obj(m, "char"));
            if (string.IsNullOrWhiteSpace(c.Name)) { s.Send("bye", "why", "Personagem sem nome."); s.Link.Dispose(); return; }
            if (sessions.Any(o => o != s && o.InGame && o.Name.Equals(c.Name, StringComparison.OrdinalIgnoreCase)))
            { s.Send("bye", "why", $"{c.Name} já está no jogo."); s.Link.Dispose(); return; }
            c.Repair(db);
            s.C = c;
            s.Send("welcome", "id", s.Id, "online", sessions.Count(x => x.InGame) + 1);
            Enter(s, c.MapId, c.X, c.Z);
            Log($"{c.Name} (nível {c.Level}) entrou em {s.World.Map.Name}");
            foreach (var o in sessions.Where(o => o != s && o.InGame)) o.Msg($"{c.Name} entrou no jogo.");
            PushClan(ClanOf(c.Name));
            PushFriends(s);
            foreach (var o in sessions.Where(o => o != s && o.InGame && friends.TryGetValue(o.Name, out var f) && f.Contains(c.Name))) PushFriends(o);
        }

        void Drop(Session s)
        {
            sessions.Remove(s);
            if (s.C == null) return;
            Log($"{s.Name} saiu");
            TradeClose(s.Trade, $"{s.Name} saiu do jogo.");
            PartyLeave(s);
            Leave(s);
            foreach (var o in sessions.Where(o => o.InGame)) o.Msg($"{s.Name} saiu do jogo.");
            PushClan(ClanOf(s.Name));
            foreach (var o in sessions.Where(o => o.InGame && friends.TryGetValue(o.Name, out var f) && f.Contains(s.Name))) PushFriends(o);
            s.Link.Dispose();
        }

        Session Find(string name) => string.IsNullOrEmpty(name) ? null : sessions.FirstOrDefault(o => o.InGame && o.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        Session Find(int id) => sessions.FirstOrDefault(o => o.InGame && o.Id == id);

        // ================================================================== EXP e grupo
        void OnKill(MapWorld w, PlayerEntity killer, MonsterEntity m)
        {
            var s = BySession(w, killer);
            if (s == null) return;
            var (exp, gold) = w.Sim.Reward(m.Def.Level);
            var near = s.Party == null ? new List<Session> { s }
                : s.Party.Members.Where(o => o.World == w && o.Proxy != null && !o.Proxy.Dead && (o == s || o.Proxy.Dist(killer) < PartyRange)).ToList();
            int n = Math.Max(1, Math.Min(8, s.Party?.Members.Count ?? 1));
            int own = s.Party == null ? 100 : PartyExpTable[n - 1, 0], share = s.Party == null ? 0 : PartyExpTable[n - 1, 1];
            s.Send("kill", "m", m.Id, "exp", exp * own / 100, "gold", gold, "own", true);
            foreach (var o in near.Where(o => o != s))
                if (share > 0) o.Send("kill", "m", m.Id, "exp", exp * share / 100, "gold", 0, "own", false);
        }

        void PartyInvite(Session s, Session o)
        {
            if (o == null || o == s) { s.Msg("Jogador não encontrado."); return; }
            if (o.Party != null) { s.Msg($"{o.Name} já está em um grupo."); return; }
            if (s.Party != null && s.Party.Leader != s) { s.Msg("Só o líder convida."); return; }
            if (s.Party != null && s.Party.Members.Count >= PartyMax) { s.Msg("O grupo está cheio (6)."); return; }
            o.PartyAsk = s;
            o.Send("ask", "kind", "party", "from", s.Name, "text", $"{s.Name} convidou você para o grupo.");
            s.Msg($"Convite de grupo enviado para {o.Name}.");
        }

        void PartyAccept(Session s)
        {
            var from = s.PartyAsk;
            s.PartyAsk = null;
            if (from == null || !from.InGame || s.Party != null) return;
            if (from.Party == null) { from.Party = new Party { Leader = from }; from.Party.Members.Add(from); }
            if (from.Party.Members.Count >= PartyMax) { s.Msg("O grupo está cheio."); return; }
            s.Party = from.Party;
            s.Party.Members.Add(s);
            foreach (var o in s.Party.Members) o.Msg($"{s.Name} entrou no grupo.");
            PushParty(s.Party);
        }

        void PartyLeave(Session s, string why = "saiu do grupo")
        {
            var p = s?.Party;
            if (p == null) return;
            p.Members.Remove(s);
            s.Party = null;
            s.Send("party", "leader", "", "members", new List<object>());
            foreach (var o in p.Members) o.Msg($"{s.Name} {why}.");
            if (p.Members.Count <= 1)
            {
                foreach (var o in p.Members) { o.Party = null; o.Send("party", "leader", "", "members", new List<object>()); o.Msg("O grupo acabou."); }
                return;
            }
            if (p.Leader == s) { p.Leader = p.Members[0]; foreach (var o in p.Members) o.Msg($"{p.Leader.Name} agora é o líder."); }
            PushParty(p);
        }

        void PushParty(Party p)
        {
            var list = p.Members.Select(o => (object)new Dictionary<string, object>
            {
                ["id"] = (double)o.Id, ["name"] = o.Name, ["level"] = (double)o.C.Level, ["cls"] = (double)o.C.ClassId,
                ["hp"] = (double)(o.Proxy?.Hp ?? 0), ["mhp"] = (double)(o.Proxy?.Sheet?.MaxHp ?? 1), ["map"] = (double)(o.World?.Map.Id ?? 0),
            }).ToList();
            foreach (var o in p.Members) o.Send("party", "leader", p.Leader.Name, "members", list);
        }

        // ================================================================== chat
        void Chat(Session s, string ch, string text, string to)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return;
            if (text.Length > 200) text = text.Substring(0, 200);
            IEnumerable<Session> who;
            switch (ch)
            {
                case "party": if (s.Party == null) { s.Msg("Você não está em um grupo."); return; } who = s.Party.Members; break;
                case "clan": var cn = ClanOf(s.Name); if (cn == null) { s.Msg("Você não está em um clã."); return; } who = sessions.Where(o => o.InGame && ClanOf(o.Name) == cn); break;
                case "whisper":
                    var o = Find(to);
                    if (o == null) { s.Msg($"{to} não está no jogo."); return; }
                    who = new[] { s, o };
                    break;
                case "global": who = sessions.Where(x => x.InGame); break;
                default: ch = "all"; who = s.World.Players; break;
            }
            foreach (var o in who.Distinct()) o.Send("chat", "ch", ch, "from", s.Name, "to", to ?? "", "text", text);
        }

        // ================================================================== troca
        void TradeRequest(Session s, Session o)
        {
            if (o == null || o == s) { s.Msg("Jogador não encontrado."); return; }
            if (o.World != s.World || o.Proxy.Dist(s.Proxy) > 10f) { s.Msg("Chegue mais perto para trocar."); return; }
            if (o.Trade != null || s.Trade != null) { s.Msg("Alguém já está trocando."); return; }
            o.TradeAsk = s;
            o.Send("ask", "kind", "trade", "from", s.Name, "text", $"{s.Name} quer trocar itens com você.");
        }

        void TradeAccept(Session s)
        {
            var from = s.TradeAsk;
            s.TradeAsk = null;
            if (from == null || !from.InGame || from.Trade != null || s.Trade != null) return;
            var t = new Trade { A = from, B = s };
            from.Trade = s.Trade = t;
            from.Send("trade_open", "with", s.Name);
            s.Send("trade_open", "with", from.Name);
        }

        void TradeOffer(Session s, List<string> items, long gold)
        {
            var t = s.Trade;
            if (t == null) return;
            items = items.Take(15).ToList();
            gold = Math.Max(0, gold);   // o personagem fica no cliente: ele confere o próprio ouro na hora de concluir
            if (s == t.A) { t.ItemsA = items; t.GoldA = gold; } else { t.ItemsB = items; t.GoldB = gold; }
            t.OkA = t.OkB = false;
            t.Other(s).Send("trade_offer", "items", items.Cast<object>().ToList(), "gold", gold);
            foreach (var x in new[] { t.A, t.B }) x.Send("trade_state", "me", false, "them", false);
        }

        void TradeOk(Session s)
        {
            var t = s.Trade;
            if (t == null) return;
            if (s == t.A) t.OkA = true; else t.OkB = true;
            t.A.Send("trade_state", "me", t.OkA, "them", t.OkB);
            t.B.Send("trade_state", "me", t.OkB, "them", t.OkA);
            if (!(t.OkA && t.OkB)) return;
            t.A.Send("trade_done", "give", t.ItemsA.Cast<object>().ToList(), "get", t.ItemsB.Cast<object>().ToList(), "gold_give", t.GoldA, "gold_get", t.GoldB, "with", t.B.Name);
            t.B.Send("trade_done", "give", t.ItemsB.Cast<object>().ToList(), "get", t.ItemsA.Cast<object>().ToList(), "gold_give", t.GoldB, "gold_get", t.GoldA, "with", t.A.Name);
            Log($"troca: {t.A.Name} ({t.ItemsA.Count} itens, {t.GoldA} ouro) ↔ {t.B.Name} ({t.ItemsB.Count} itens, {t.GoldB} ouro)");
            t.A.Trade = t.B.Trade = null;
        }

        void TradeClose(Trade t, string why)
        {
            if (t == null) return;
            foreach (var x in new[] { t.A, t.B }) { x.Trade = null; if (x.Link.Connected) x.Send("trade_close", "why", why); }
        }

        // ================================================================== duelo
        void DuelRequest(Session s, Session o, Simulation.DuelRules r)
        {
            if (o == null || o == s) { s.Msg("Você não pode desafiar a si mesmo."); return; }
            if (o.World != s.World) { s.Msg($"{o.Name} está em outro mapa."); return; }
            if (s.Duel != null) { s.Msg("Durante o duelo não dá para desafiar outro jogador."); return; }
            if (o.Duel != null) { s.Msg($"{o.Name} já está em duelo."); return; }
            if (o.Proxy != null && s.Proxy != null && o.Proxy.Dist(s.Proxy) > DuelMatch.Field) { s.Msg($"{o.Name} não está perto o bastante para o duelo."); return; }
            if (r.Mode == "bet" && r.Bet <= 0) { s.Msg("Diga quanto ouro vale a aposta."); return; }
            o.DuelAsk = s; o.AskRules = r;
            o.Send("ask", "kind", "duel", "from", s.Name, "text", $"{s.Name} desafiou você para um duelo: {r.Text}.",
                   "time", r.Time, "wins", r.Wins, "mode", r.Mode, "bet", r.Bet);
            s.Msg($"Você desafiou {o.Name} para um duelo ({r.Text}).");
        }

        void DuelAccept(Session s)
        {
            var from = s.DuelAsk; var r = s.AskRules ?? new Simulation.DuelRules();
            s.DuelAsk = null; s.AskRules = null;
            if (from == null || !from.InGame || from.Duel != null || s.Duel != null || from.World != s.World) { s.Msg("O duelo não pôde começar."); return; }
            var d = new DuelMatch { A = from, B = s, Rules = r };
            if (from.Proxy != null && s.Proxy != null) { d.Cx = (from.Proxy.X + s.Proxy.X) / 2; d.Cz = (from.Proxy.Z + s.Proxy.Z) / 2; }
            from.Duel = s; s.Duel = from; from.Match = s.Match = d;
            duels.Add(d);
            foreach (var (me, them) in new[] { (from, s), (s, from) })
                me.Send("duel_pending", "with", them.Id, "name", them.Name, "time", r.Time, "wins", r.Wins, "mode", r.Mode, "bet", r.Bet);
        }

        readonly List<DuelMatch> duels = new List<DuelMatch>();

        /// <summary>Contagem, tempo, campo e pausa entre rodadas de cada duelo.</summary>
        void TickDuels(float dt)
        {
            foreach (var d in duels.ToList())
            {
                if (d.Pause > 0) { d.Pause -= dt; if (d.Pause <= 0) StartRound(d); continue; }
                if (!d.Started)
                {
                    d.Countdown -= dt;
                    if (d.Countdown <= 0) { d.Started = true; StartRound(d); }
                    continue;
                }
                if (d.Rules.Time > 0)
                {
                    d.Left -= dt;
                    if (d.Left <= 0) { RoundDraw(d); continue; }
                }
                foreach (var x in new[] { d.A, d.B })
                    if (x.Proxy != null && d.Cx != 0 && Math.Sqrt((x.Proxy.X - d.Cx) * (x.Proxy.X - d.Cx) + (x.Proxy.Z - d.Cz) * (x.Proxy.Z - d.Cz)) > DuelMatch.Field)
                    {
                        RoundLost(d, x, $"{x.Name} saiu do campo do duelo e perdeu a rodada.");
                        break;
                    }
            }
        }

        void StartRound(DuelMatch d)
        {
            d.Left = d.Rules.Time;
            d.Rounds++;
            foreach (var (me, them) in new[] { (d.A, d.B), (d.B, d.A) })
                if (me.Link.Connected) me.Send("duel_start", "with", them.Id, "name", them.Name, "time", d.Rules.Time, "wins", d.Rules.Wins, "mode", d.Rules.Mode, "bet", d.Rules.Bet);
        }

        void RoundLost(DuelMatch d, Session loser, string why, bool giveUp = false)
        {
            var winner = loser == d.A ? d.B : d.A;
            if (winner == d.A) d.WinsA++; else d.WinsB++;
            int ww = winner == d.A ? d.WinsA : d.WinsB;
            if (giveUp || ww >= d.Rules.Wins) { FinishDuel(d, winner, loser, why); return; }
            NextRound(d, why);
        }

        void RoundDraw(DuelMatch d)
        {
            if (d.Rules.Wins == 1 || d.Rounds >= 5) { FinishDuel(d, null, null, "O tempo acabou: o duelo terminou empatado."); return; }
            NextRound(d, "O tempo acabou: rodada empatada.");
        }

        void NextRound(DuelMatch d, string why)
        {
            d.Pause = 4f;
            foreach (var me in new[] { d.A, d.B })
                if (me.Link.Connected) me.Send("duel_round", "mine", me == d.A ? d.WinsA : d.WinsB, "theirs", me == d.A ? d.WinsB : d.WinsA, "why", why + " Próxima rodada em 4 segundos.");
        }

        void FinishDuel(DuelMatch d, Session winner, Session loser, string why)
        {
            duels.Remove(d);
            foreach (var me in new[] { d.A, d.B })
            {
                me.Duel = null; me.Match = null;
                if (!me.Link.Connected) continue;
                var them = me == d.A ? d.B : d.A;
                int res = winner == null ? 0 : me == winner ? 1 : -1;
                me.Send("duel_end", "result", res, "won", res > 0, "mode", d.Rules.Mode, "bet", d.Rules.Bet, "name", them.Name, "why", why);
            }
            string all = winner != null ? $"{winner.Name} venceu o duelo contra {loser.Name}!" : $"O duelo entre {d.A.Name} e {d.B.Name} terminou empatado.";
            foreach (var o in (d.A.World ?? d.B.World)?.Players ?? new List<Session>()) o.Msg(all);
        }

        void EndDuel(Session a, Session winner, Session loser)
        {
            // saiu do jogo no meio do duelo: o outro vence
            var d = loser?.Match ?? winner?.Match;
            if (d != null) FinishDuel(d, winner, loser, $"{loser?.Name} saiu do jogo; vitória de {winner?.Name}.");
        }

        // ================================================================== clã e amigos
        string ClanOf(string name) => clans.FirstOrDefault(kv => kv.Value.members.Contains(name)).Key;

        void ClanCreate(Session s, string name)
        {
            if (ClanOf(s.Name) != null) { s.Msg("Você já está em um clã."); return; }
            if (name.Length < 2 || name.Length > 16) { s.Msg("Nome do clã: 2 a 16 letras."); return; }
            if (clans.ContainsKey(name)) { s.Msg("Já existe um clã com esse nome."); return; }
            clans[name] = (s.Name, new List<string> { s.Name });
            SaveSocial();
            s.Msg($"Clã {name} criado!");
            PushClan(name);
        }

        void ClanInvite(Session s, Session o)
        {
            var cn = ClanOf(s.Name);
            if (cn == null) { s.Msg("Você não está em um clã."); return; }
            if (clans[cn].leader != s.Name) { s.Msg("Só o líder do clã convida."); return; }
            if (o == null) { s.Msg("Jogador não encontrado."); return; }
            if (ClanOf(o.Name) != null) { s.Msg($"{o.Name} já está em um clã."); return; }
            o.ClanAsk = s;
            o.Send("ask", "kind", "clan", "from", s.Name, "text", $"{s.Name} convidou você para o clã {cn}.");
        }

        void ClanAccept(Session s)
        {
            var from = s.ClanAsk;
            s.ClanAsk = null;
            var cn = from != null ? ClanOf(from.Name) : null;
            if (cn == null || ClanOf(s.Name) != null) return;
            clans[cn].members.Add(s.Name);
            SaveSocial();
            PushClan(cn);
            RefreshClanTag(s);
        }

        void ClanLeave(string name)
        {
            var cn = ClanOf(name);
            if (cn == null) return;
            var c = clans[cn];
            c.members.Remove(name);
            Find(name)?.Send("clan", "name", "", "leader", "", "members", new List<object>());
            if (c.members.Count == 0) clans.Remove(cn);
            else if (c.leader == name) clans[cn] = (c.members[0], c.members);
            SaveSocial();
            PushClan(cn);
            if (Find(name) is Session s) RefreshClanTag(s);
        }

        void RefreshClanTag(Session s)
        {
            if (s.World == null) return;
            foreach (var o in s.World.Players.Where(o => o != s)) o.Send("pchar", "id", s.Id, "char", s.C.ToJson(), "clan", ClanOf(s.Name) ?? "");
        }

        void PushClan(string cn)
        {
            if (cn == null || !clans.TryGetValue(cn, out var c)) return;
            var list = c.members.Select(n => { var o = Find(n); return (object)new Dictionary<string, object>
            { ["name"] = n, ["online"] = o != null, ["level"] = (double)(o?.C.Level ?? 0), ["map"] = o?.World?.Map.Name ?? "" }; }).ToList();
            foreach (var n in c.members) Find(n)?.Send("clan", "name", cn, "leader", c.leader, "members", list);
        }

        void FriendAdd(Session s, string name)
        {
            if (name.Length == 0 || name.Equals(s.Name, StringComparison.OrdinalIgnoreCase)) return;
            if (!friends.TryGetValue(s.Name, out var f)) friends[s.Name] = f = new HashSet<string>();
            var real = Find(name)?.Name ?? name;
            f.Add(real);
            SaveSocial();
            PushFriends(s);
            s.Msg($"{real} adicionado aos amigos.");
        }

        void FriendDel(Session s, string name)
        {
            if (friends.TryGetValue(s.Name, out var f) && f.Remove(name)) { SaveSocial(); PushFriends(s); }
        }

        void PushFriends(Session s)
        {
            friends.TryGetValue(s.Name, out var f);
            var list = (f ?? new HashSet<string>()).OrderBy(x => x).Select(n => { var o = Find(n); return (object)new Dictionary<string, object>
            { ["name"] = n, ["online"] = o != null, ["level"] = (double)(o?.C.Level ?? 0), ["map"] = o?.World?.Map.Name ?? "" }; }).ToList();
            s.Send("friends", "list", list);
        }

        void LoadSocial()
        {
            string cp = Path.Combine(dataDir, "clans.json"), fp = Path.Combine(dataDir, "friends.json");
            if (File.Exists(cp))
                foreach (var kv in (Dictionary<string, object>)Json.Parse(File.ReadAllText(cp)))
                    clans[kv.Key] = (J.Str(kv.Value, "leader"), J.Strs(kv.Value, "members"));
            if (File.Exists(fp))
                foreach (var kv in (Dictionary<string, object>)Json.Parse(File.ReadAllText(fp)))
                    friends[kv.Key] = new HashSet<string>(((List<object>)kv.Value).Select(x => (string)x));
        }

        void SaveSocial()
        {
            File.WriteAllText(Path.Combine(dataDir, "clans.json"), Json.Write(clans.ToDictionary(kv => kv.Key, kv => (object)new Dictionary<string, object>
            { ["leader"] = kv.Value.leader, ["members"] = kv.Value.members.Cast<object>().ToList() }), true));
            File.WriteAllText(Path.Combine(dataDir, "friends.json"), Json.Write(friends.ToDictionary(kv => kv.Key, kv => (object)kv.Value.Cast<object>().ToList()), true));
        }
    }

    public static class Program
    {
        public static void Main(string[] args)
        {
            string dir = args.Length > 0 ? args[0] : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));
            int port = args.Length > 1 ? int.Parse(args[1]) : NetLink.DefaultPort;
            if (!File.Exists(Path.Combine(dir, "data", "items.json"))) dir = Path.GetFullPath("..");
            new GameServer(dir, port).Run();
        }
    }
}
