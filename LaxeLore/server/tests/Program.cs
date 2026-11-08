using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.Net;
using LaxeLore.Core.World;
using LaxeLore.Server;

class Disk : IFileSource
{
    readonly string root;
    public Disk(string r) { root = r; }
    public bool Exists(string p) => File.Exists(Path.Combine(root, p));
    public string ReadText(string p) => File.ReadAllText(Path.Combine(root, p));
    public byte[] ReadBytes(string p) => File.ReadAllBytes(Path.Combine(root, p));
}

static class Program
{
    static int fails;
    static void Check(bool ok, string what) { Console.WriteLine((ok ? "  OK    " : "  FALHA ") + what); if (!ok) fails++; }

    sealed class Player
    {
        public Character C;
        public Simulation Sim;
        public OnlineClient Net;
    }

    static GameDb db;
    static string root;
    static readonly List<Player> all = new List<Player>();

    static Player Join(string name, int cls, int level, int map, float x, float z)
    {
        var c = Character.Create(db, name, "man", cls, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
        c.Level = level; c.MapId = map; c.X = x; c.Z = z;
        var md = db.Maps[map];
        var sim = new Simulation(db, md, TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{md.Folder}.grid"))), 0, SimRole.Client);
        sim.AddPlayer(c);
        var net = new OnlineClient(db);
        var why = net.Connect("127.0.0.1", port, c);
        if (why == "") why = net.WaitWelcome();
        Check(why == "" && net.MyId > 0, $"{name} entrou no servidor (id {net.MyId}) {why}");
        net.Attach(sim, false);
        var p = new Player { C = c, Sim = sim, Net = net };
        all.Add(p);
        return p;
    }

    static void Pump(float seconds, Func<bool> until = null)
    {
        int frames = (int)(seconds / 0.033f);
        for (int i = 0; i < frames; i++)
        {
            foreach (var p in all) { p.Net.Update(0.033f); p.Sim.Tick(0.033f); p.Sim.Events.Clear(); }
            Thread.Sleep(8);
            if (until != null && until()) return;
        }
    }

    static int port;

    static int Main(string[] args)
    {
        root = args.Length > 0 ? args[0] : "../..";
        db = GameDb.Load(new Disk(root));
        try { Directory.Delete(Path.Combine(root, "server", "server_data"), true); } catch { }   // começa sem clãs/amigos de outros testes
        var server = new GameServer(root, 0) { Log = s => Console.WriteLine("    [servidor] " + s) };
        port = server.Port;
        var th = new Thread(server.Run) { IsBackground = true };
        th.Start();

        Console.WriteLine("== entrada");
        var map = db.Maps[40002];
        var zone = map.Spawns.Where(s => db.Monsters[s.MonsterId].Level >= 9 && db.Monsters[s.MonsterId].Level <= 14).OrderBy(s => s.X1).First();
        float zx = (zone.X1 + zone.X2) / 2, zz = (zone.Z1 + zone.Z2) / 2;
        var a = Join("Alfa", 1, 30, 40002, zx, zz);
        var b = Join("Beta", 5, 30, 40002, zx + 1.5f, zz);
        Pump(1.5f);
        Check(a.Sim.Entities.Values.OfType<PlayerEntity>().Any(p => p.Remote && p.Name == "Beta") && b.Sim.Entities.Values.OfType<PlayerEntity>().Any(p => p.Remote && p.Name == "Alfa"),
              "cada um vê o outro jogador");
        var mons = a.Sim.Entities.Values.OfType<MonsterEntity>().ToList();
        Check(mons.Count > 0 && mons.All(m => m.Id >= Simulation.NetIdBase), $"Alfa vê {mons.Count} monstros do servidor");
        var bx = a.Sim.Entities.Values.OfType<PlayerEntity>().First(p => p.Remote);
        Check(Math.Abs(bx.X - b.Sim.Player.X) < 1.5f, "posição do outro jogador chega");

        Console.WriteLine("== combate e EXP");
        long exp0 = a.C.Exp; int lv0 = a.C.Level;
        MonsterEntity target = null;
        for (int k = 0; k < 6 && a.C.Exp == exp0 && a.C.Level == lv0; k++)
        {
            target = a.Sim.Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead).OrderBy(m => m.Dist(a.Sim.Player)).FirstOrDefault();
            if (target == null) break;
            a.Sim.CmdAttack(target.Id);
            Pump(12f, () => target.Dead || a.C.Exp != exp0);
        }
        Check(a.C.Exp > exp0 || a.C.Level > lv0, $"Alfa matou {target?.Def.Name} e ganhou EXP ({exp0} → {a.C.Exp})");
        Pump(1f);
        bool hurt = a.Sim.Player.Hp < a.Sim.Player.Sheet.MaxHp;
        Check(a.Net.HurtCount > 0, $"monstros do servidor atacaram o Alfa {a.Net.HurtCount} vezes (HP {a.Sim.Player.Hp:0}/{a.Sim.Player.Sheet.MaxHp:0})");

        Console.WriteLine("== grupo");
        a.Net.PartyInvite("Beta");
        Pump(1f, () => b.Net.Asks.Count > 0);
        Check(b.Net.Asks.Count > 0 && b.Net.Asks.Peek().Kind == "party", "Beta recebeu o convite de grupo");
        b.Net.Answer(b.Net.Asks.Dequeue(), true);
        Pump(1.5f, () => a.Net.Party.Count == 2 && b.Net.Party.Count == 2);
        Check(a.Net.Party.Count == 2 && b.Net.Party.Count == 2 && a.Net.PartyLeader == "Alfa", "grupo Alfa + Beta");
        long bexp = b.C.Exp; int blv = b.C.Level;
        exp0 = a.C.Exp;
        for (int k = 0; k < 6 && b.C.Exp == bexp && b.C.Level == blv; k++)
        {
            b.Sim.Player.X = a.Sim.Player.X + 1; b.Sim.Player.Z = a.Sim.Player.Z;
            target = a.Sim.Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead).OrderBy(m => m.Dist(a.Sim.Player)).FirstOrDefault();
            if (target == null) break;
            a.Sim.CmdAttack(target.Id);
            Pump(12f, () => b.C.Exp != bexp);
        }
        Check(b.C.Exp > bexp || b.C.Level > blv, $"Beta ganhou a parte do grupo ({bexp} → {b.C.Exp}; tabela do PT: 65% para cada um)");
        a.Net.Say("party", "Bora!");
        Pump(1f, () => b.Net.Chat.Any(x => x.ch == "party" && x.text == "Bora!"));
        Check(b.Net.Chat.Any(x => x.ch == "party" && x.from == "Alfa" && x.text == "Bora!"), "chat do grupo");

        Console.WriteLine("== skills de grupo e Resurrection");
        var g = Join("Gama", 8, 30, 40002, a.Sim.Player.X + 1f, a.Sim.Player.Z + 1f);
        g.C.Skills[10903] = 1; g.C.Skills[10907] = 1;
        g.Sim.Recalc(g.Sim.Player); g.Sim.Player.Mp = g.Sim.Player.Sheet.MaxMp;
        a.Net.PartyInvite("Gama");
        Pump(1f, () => g.Net.Asks.Count > 0);
        g.Net.Answer(g.Net.Asks.Dequeue(), true);
        Pump(1.5f, () => g.Net.Party.Count == 3);
        Check(a.Net.Party.Count == 3, "Gama (sacerdotisa) entrou no grupo");
        g.Sim.Player.X = a.Sim.Player.X + 1; g.Sim.Player.Z = a.Sim.Player.Z;
        Pump(0.5f);
        var why = g.Sim.CmdSkill(10903, 0);
        Pump(3f, () => a.Sim.Player.Buffs.Any(x => x.SkillId == 10903));
        Check(a.Sim.Player.Buffs.Any(x => x.SkillId == 10903), $"Bless Power da Gama vale para o Alfa {why}");
        var ap = a.Sim.Player;
        ap.Hp = 0; ap.Dead = true; ap.Action = "dead"; ap.ReviveT = 15f;
        Pump(0.6f);
        g.Sim.Player.Mp = g.Sim.Player.Sheet.MaxMp;
        g.Sim.Player.Cooldowns.Clear();
        why = g.Sim.CmdSkill(10907, 0);
        Pump(4f, () => !ap.Dead);
        Check(!ap.Dead && ap.Hp > 0, $"Resurrection levantou o Alfa ({ap.Hp:0} HP) {why}");
        g.Net.Dispose(); all.Remove(g);
        Pump(1f);

        Console.WriteLine("== troca");
        string item = a.C.Inventory.FirstOrDefault() ?? a.C.Equip.Values.First();
        if (!a.C.Inventory.Contains(item)) a.C.Inventory.Add(item);
        a.C.Gold = 5000; long bgold = b.C.Gold;
        int bHas = b.C.Inventory.Count(x => x == item), aHas = a.C.Inventory.Count(x => x == item);
        a.Net.TradeRequest("Beta");
        Pump(1f, () => b.Net.Asks.Count > 0);
        b.Net.Answer(b.Net.Asks.Dequeue(), true);
        Pump(1f, () => a.Net.Trade != null && b.Net.Trade != null);
        Check(a.Net.Trade != null && b.Net.Trade != null, "janela de troca aberta nos dois");
        a.Net.TradeOffer(new List<string> { item }, 100);
        Pump(1f, () => b.Net.Trade?.Theirs.Count == 1);
        Check(b.Net.Trade?.Theirs.FirstOrDefault() == item && b.Net.Trade.TheirGold == 100, $"Beta vê a oferta: {db.Item(item)?.Name} + 100 de ouro");
        a.Net.TradeOk(); b.Net.TradeOk();
        Pump(1.5f, () => a.Net.Trade == null && b.Net.Trade == null);
        Check(b.C.Inventory.Count(x => x == item) == bHas + 1 && a.C.Inventory.Count(x => x == item) == aHas - 1 && b.C.Gold == bgold + 100 && a.C.Gold == 4900,
              "troca feita: item e ouro mudaram de dono");

        Console.WriteLine("== clã e amigos");
        a.Net.ClanCreate("Lendas");
        Pump(1f, () => a.Net.ClanName == "Lendas");
        a.Net.ClanInvite("Beta");
        Pump(1f, () => b.Net.Asks.Count > 0);
        b.Net.Answer(b.Net.Asks.Dequeue(), true);
        Pump(1.5f, () => b.Net.ClanName == "Lendas" && a.Net.Clan.Count == 2);
        Check(a.Net.ClanName == "Lendas" && b.Net.ClanName == "Lendas" && a.Net.Clan.Count == 2 && a.Net.ClanLeader == "Alfa", "clã Lendas com Alfa (líder) e Beta");
        Pump(0.5f);
        Check(a.Sim.Entities.Values.OfType<PlayerEntity>().Any(p => p.Remote && p.Clan == "Lendas"), "o nome do clã aparece no outro jogador");
        b.Net.Say("clan", "Salve o clã");
        Pump(1f, () => a.Net.Chat.Any(x => x.ch == "clan"));
        Check(a.Net.Chat.Any(x => x.ch == "clan" && x.text == "Salve o clã"), "chat do clã");
        a.Net.FriendAdd("Beta");
        Pump(1f, () => a.Net.Friends.Count > 0);
        Check(a.Net.Friends.Any(f => f.Name == "Beta" && f.Online), "Beta na lista de amigos (online)");
        a.Net.Say("whisper", "psiu", "Beta");
        Pump(1f, () => b.Net.Chat.Any(x => x.ch == "whisper"));
        Check(b.Net.Chat.Any(x => x.ch == "whisper" && x.from == "Alfa"), "cochicho");

        Console.WriteLine("== duelo");
        a.Net.DuelRequest("Beta");
        Pump(1f, () => b.Net.Asks.Count > 0);
        b.Net.Answer(b.Net.Asks.Dequeue(), true);
        Pump(1f, () => a.Sim.DuelWith != 0 && b.Sim.DuelWith != 0);
        Check(a.Sim.DuelWith == b.Net.MyId && b.Sim.DuelWith == a.Net.MyId && a.Sim.DuelPaused, "duelo marcado: 4 segundos de contagem");
        Pump(30f, () => !a.Sim.DuelPaused && !b.Sim.DuelPaused);
        Check(!a.Sim.DuelPaused && a.Net.DuelEnds > 0, "duelo começou (3 minutos)");
        b.Sim.Player.Hp = Math.Min(b.Sim.Player.Hp, 30);
        var foe = a.Sim.Entities.Values.OfType<PlayerEntity>().First(p => p.Remote);
        a.Sim.CmdAttack(foe.Id);
        Pump(45f, () => a.Sim.DuelWith == 0);
        Check(a.Sim.DuelWith == 0 && b.Sim.DuelWith == 0 && b.Sim.Player.Hp >= 1 && !b.Sim.Player.Dead, $"Alfa venceu o duelo; Beta ficou com {b.Sim.Player.Hp:0} de vida");
        Check(a.Sim.Player.C.DuelWins == 1 && b.Sim.Player.C.DuelLosses == 1 && a.Sim.Player.C.PkPoints == 1, "vitória, derrota e ponto PK contados");

        Console.WriteLine("== duelo com aposta, melhor de 3, desistência");
        a.Sim.Player.C.Gold = 5000; b.Sim.Player.C.Gold = 5000;
        a.Net.DuelRequest("Beta", new Simulation.DuelRules { Time = 0, Wins = 2, Mode = "bet", Bet = 1000 });
        Pump(1f, () => b.Net.Asks.Count > 0);
        var ask = b.Net.Asks.Dequeue();
        Check(ask.Rules != null && ask.Rules.Mode == "bet" && ask.Rules.Bet == 1000 && ask.Rules.Wins == 2, $"pedido com regras: {ask.Rules?.Text}");
        b.Net.Answer(ask, true);
        Pump(30f, () => !b.Sim.DuelPaused && b.Sim.DuelWith != 0);
        b.Sim.Player.Hp = 5;
        var foe2 = a.Sim.Entities.Values.OfType<PlayerEntity>().First(p => p.Remote);
        a.Sim.CmdAttack(foe2.Id);
        Pump(30f, () => a.Net.DuelMine == 1);
        Check(a.Net.DuelMine == 1 && a.Net.DuelTheirs == 0 && a.Sim.DuelWith != 0, "rodada 1 para Alfa; duelo continua");
        Check(b.Sim.Player.Hp >= b.Sim.Player.Sheet.MaxHp - 1, "Beta volta com a vida cheia na rodada seguinte");
        b.Net.DuelGiveUp();
        Pump(10f, () => a.Sim.DuelWith == 0 && b.Sim.DuelWith == 0);
        Check(a.Sim.Player.C.Gold == 6000 && b.Sim.Player.C.Gold == 4000, $"aposta: Alfa {a.Sim.Player.C.Gold}, Beta {b.Sim.Player.C.Gold}");
        Check(a.Sim.Player.C.DuelWins == 2 && a.Sim.Player.C.PkPoints == 2, "Beta desistiu: vitória de Alfa");

        Console.WriteLine("== saída");
        b.Net.Dispose();
        Pump(2f, () => !a.Sim.Entities.Values.OfType<PlayerEntity>().Any(p => p.Remote));
        Check(!a.Sim.Entities.Values.OfType<PlayerEntity>().Any(p => p.Remote) && a.Net.Party.Count == 0, "Beta saiu: some do mapa e o grupo acaba");

        server.Stop();
        try { Directory.Delete(Path.Combine(root, "server", "server_data"), true); } catch { }
        Console.WriteLine($"\nRESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
        return fails == 0 ? 0 : 1;
    }
}
