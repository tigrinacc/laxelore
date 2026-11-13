using System;
using System.IO;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;
using LaxeLore.Core.World;

// Testes do núcleo (rodam sem Godot/Unity): dotnet run --project core/tests -- <pasta do projeto>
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

    static int Main(string[] args)
    {
        string root = args.Length > 0 ? args[0] : "../..";
        var fs = new Disk(root);
        var db = GameDb.Load(fs);
        if (args.Contains("--audit")) return Audit.Run(root, db);
        if (args.Contains("--docdump")) return DocDump.Run(root, db, args[Array.IndexOf(args, "--docdump") + 1]);
        if (args.Contains("--killtime")) { int i = Array.IndexOf(args, "--killtime"); return KillTime.Run(root, db, i + 2 < args.Length ? new[] { args[i + 1], args[i + 2] } : null); }
        if (args.Contains("--buffs")) return BuffAudit.Run(root, db);
        if (args.Contains("--quests")) { int i = Array.IndexOf(args, "--quests"); return QuestAudit.Run(root, db, i + 1 < args.Length ? args[i + 1] : null); }
        if (args.Contains("--catalog"))
        {
            // catálogo de equipamentos (para docs/ITENS.md): os valores finais do jogo, já com as correções do GameDb
            int i0 = Array.IndexOf(args, "--catalog");
            string outp = i0 + 1 < args.Length ? args[i0 + 1] : "catalog.json";
            var rows = db.Items.Values.Where(i => i.IsEquip || i.Kind is "elixir" or "scroll" or "summon crystal" or "gem").OrderBy(i => i.Slot).ThenBy(i => i.Kind).ThenBy(i => i.ReqLevel).ThenBy(i => i.Id).Select(i => new System.Collections.Generic.Dictionary<string, object>
            {
                ["id"] = i.Id, ["name"] = i.Name, ["ko"] = i.NameKo, ["slot"] = i.Slot, ["kind"] = i.Kind, ["lvl"] = i.ReqLevel, ["str"] = i.ReqStr,
                ["atk"] = i.AtkMax > 0 ? $"{i.AtkMin}-{i.AtkMax}" : "", ["mag"] = i.Magic, ["def"] = i.Defense, ["block"] = i.Block, ["ar"] = i.AttackRating,
                ["spd"] = i.Speed, ["price"] = i.Price, ["icon"] = i.Icon ?? "", ["model"] = i.Model ?? "", ["part"] = i.PartCode ?? "",
                ["classes"] = string.Join(",", i.Classes), ["tint"] = i.Tint != null, ["effects"] = string.Join(";", i.Effects.Select(e => string.Join(",", e))),
                ["desc"] = i.Desc ?? "", ["duration"] = i.DurationS, ["summon"] = i.SummonMonster != "" && db.Monsters.TryGetValue(i.SummonMonster, out var smd) ? smd.Name : i.SummonPool.Count > 0 ? "aleatório" : "",
                ["drop"] = i.DropChance > 0 ? $"{i.DropMin}-{Math.Min(i.DropMax, 100)} ({i.DropChance * 100:0.##}%)" : "",
            }).ToList();
            System.IO.File.WriteAllText(outp, LaxeLore.Core.Data.Json.Write(rows.Cast<object>().ToList()));
            Console.WriteLine($"{rows.Count} itens em {outp}");
            return 0;
        }
        if (args.Contains("--progressao"))
        {
            // tabela da progressão para a documentação: onde caçar, estágio das classes e equipamento por nível
            Console.WriteLine("| Nível | Onde caçar (monstros do nível) | Estágio | Arma (Fighter) | Armadura (Fighter) | Arma (Magician) | Robe (Magician) |");
            Console.WriteLine("|---|---|---|---|---|---|---|");
            foreach (int L in new[] { 1, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60, 65, 70, 75, 80, 85, 90, 95, 100 })
            {
                var spots = db.Maps.Values.Where(m => !m.GmOnly && (!m.HighZone || m.MinLevel <= L) && (L < 40 ? !m.HighZone : m.HighZone))
                    .SelectMany(m => m.Spawns.Where(sp => db.Monsters.ContainsKey(sp.MonsterId)).Select(sp => (m, d: db.Monsters[sp.MonsterId])))
                    .Where(x => (L < 40 ? !x.d.Elite : x.d.Elite) && Math.Abs(x.d.Level - L) <= 3)
                    .GroupBy(x => x.m.Name).OrderByDescending(gq => gq.Count()).Take(2)
                    .Select(gq => $"{gq.Key} ({string.Join(", ", gq.Select(x => x.d.Name).Distinct().Take(3))})");
                int tier = L >= 80 ? 5 : L >= 60 ? 4 : L >= 40 ? 3 : L >= 20 ? 2 : 1;
                string stage = $"{tier}º ({db.Classes[1 + 8 * (tier - 1)].Name}, {db.Classes[7 + 8 * (tier - 1)].Name}…)";
                string G(int cls, string slot) { var g = FullCharacter.BestGear(db, db.Classes[cls], L).Select(db.Item).FirstOrDefault(i => i.Slot == slot); return g != null ? $"{g.Name} ({g.ReqLevel})" : "-"; }
                Console.WriteLine($"| {L} | {string.Join("; ", spots)} | {stage} | {G(1, "weapon")} | {G(1, "body")} | {G(7, "weapon")} | {G(7, "body")} |");
            }
            return 0;
        }
        if (args.Contains("--topbody"))
        {
            foreach (var it in db.Items.Values.Where(i => i.Slot == "body").OrderByDescending(i => i.Defense).ThenByDescending(i => i.ReqLevel).Take(8))
                Console.WriteLine($"{it.Id} | {it.Name} | nv {it.ReqLevel} | def {it.Defense} | {it.Kind} | classes {string.Join(",", it.Classes)}");
            return 0;
        }
        Console.WriteLine("== dados");
        Check(db.Items.Count > 500, $"itens {db.Items.Count}");
        var unnamed = db.Items.Values.Where(i => i.IsEquip && System.Text.RegularExpressions.Regex.IsMatch(i.Name, @"\d+-\d+$")).ToList();
        Check(unnamed.Count == 0, $"nenhum item com nome técnico (\"Espada 5-4\"): {unnamed.Count}" + (unnamed.Count > 0 ? " ex.: " + string.Join(", ", unnamed.Take(5).Select(i => i.Id + " " + i.Name)) : ""));
        if (args.Contains("--variantes"))
            foreach (var id in new[] { "1111401", "1111405", "1111408", "2111201", "2111208", "2131101", "2131108", "3121001", "3123008", "3131012", "1191408", "1142408" })
                if (db.Items.TryGetValue(id, out var vi)) Console.WriteLine($"   {id} {vi.Name} nv{vi.ReqLevel} R${vi.Price} atk {vi.AtkMin}-{vi.AtkMax} def {vi.Defense} ef {string.Join(";", vi.Effects.Select(e => string.Join(",", e)))}");
        Check(db.Classes.Count == 40 && db.CreatableClasses.Count == 8, $"classes {db.Classes.Count}, criáveis {db.CreatableClasses.Count}");
        Check(db.Skills.Count > 140, $"skills {db.Skills.Count}");
        Check(db.Npcs.Count >= 30, $"NPCs {db.Npcs.Count}");
        Check(db.Npcs.Values.All(n => !string.IsNullOrEmpty(n.Model) && fs.Exists($"assets/npcs/{n.Model}.glb")), "todo NPC tem modelo exportado");
        Check(db.Maps.Values.Count(m => !m.GmOnly) == 14 && db.Maps.Values.Count(m => m.GmOnly) == 1 && db.Ports.Count == 6 && db.HighZones.Count == 8 && db.HighZones.All(z => z.Port == null),
              $"mapas {db.Maps.Count} (6 normais com porto, 8 zonas de nível alto sem porto, 1 só de GM), portos {db.Ports.Count}");
        Check(db.Maps[50001].Spawns.Any(s => s.MonsterId == "10011") && !db.Maps[50001].HighZone && db.Maps[60001].Folder == db.Maps[50001].Folder
              && db.Maps[60001].Spawns.All(s => db.Monsters[s.MonsterId].Elite), "Ilha dos Espíritos Malignos com os monstros originais; a versão Infernal é outro mapa (mesmo cenário)");
        Check(db.Genders["man"].Faces.Count == 10 && db.Genders["woman"].Faces.Count == 10 && db.Genders["woman"].Hairs.Count >= 9, "10 rostos (cliente 2008) e 9 cabelos nos dois gêneros");

        Console.WriteLine("== criação");
        var c = Character.Create(db, "Teste", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
        Check(c.Equip.ContainsKey("weapon") && c.Attrs.SequenceEqual(db.Classes[1].Attrs), "Fighter nasce com arma e atributos da tabela");
        Check(c.MapId == 40001, "começa na Ilha dos Espíritos (40001)");
        var json = Json.Write(c.ToJson());
        var c2 = Character.FromJson(Json.Parse(json));
        Check(c2.Name == "Teste" && c2.Equip["weapon"] == c.Equip["weapon"], "salvar/carregar personagem");

        Console.WriteLine("== fórmulas");
        Check(Formulas.MagicSpread(10) == (7f, 13f), "dispersão mágica original 10 -> 7..13");
        var sh = c.MakeSheet(db);
        Check(sh.MaxHp > 40 && sh.DmgMax >= sh.DmgMin && sh.DmgMax > 0, $"ficha: HP {sh.MaxHp} dano {sh.DmgMin}-{sh.DmgMax}");

        Console.WriteLine("== simulação no mapa inicial");
        var map = db.Maps[c.MapId];
        var grid = TerrainGrid.Load(fs.ReadBytes($"assets/maps/{map.Folder}.grid"));
        var sim = new Simulation(db, map, grid, 42);
        var p = sim.AddPlayer(c);
        Check(sim.Entities.Values.OfType<NpcEntity>().Count() == map.Npcs.Count, $"NPCs no mapa: {map.Npcs.Count}");
        Check(sim.Entities.Values.OfType<MonsterEntity>().Any(), $"monstros: {sim.Entities.Values.OfType<MonsterEntity>().Count()}");
        Check(grid.Walkable(p.X, p.Z), "jogador em célula andável");
        // WASD: anda 1 s para "frente" (+X) e para quando solta
        float x0 = p.X, z0 = p.Z;
        sim.CmdDirect(1, 0);
        for (int i = 0; i < 60; i++) sim.Tick(1 / 60f);
        float moved = (float)Math.Sqrt((p.X - x0) * (p.X - x0) + (p.Z - z0) * (p.Z - z0));
        Check(moved > 1.0f && p.Action == "move", $"WASD: andou {moved:0.0} m em 1 s");
        sim.CmdDirect(0, 0);
        sim.Tick(1 / 60f);
        float x1 = p.X;
        for (int i = 0; i < 30; i++) sim.Tick(1 / 60f);
        Check(Math.Abs(p.X - x1) < 0.01f && p.Action == "idle", "WASD: soltou e parou");
        // anda até o NPC mais próximo e conversa
        var npc = sim.Entities.Values.OfType<NpcEntity>().OrderBy(n => n.Dist(p)).First();
        sim.CmdInteract(npc.Id);
        bool talked = false;
        for (int i = 0; i < 60 * 40 && !talked; i++) { sim.Tick(1 / 60f); talked = sim.Events.Any(e => e.Type == EvType.NpcDialog); sim.Events.Clear(); }
        Check(talked, $"conversou com {npc.Def.Name} ({npc.Def.Title}) a {npc.Dist(p):0.0} m");

        // loja
        c.Gold = 5000;
        var shopNpc = db.Npcs.Values.First(n => n.Shop.Count > 0);
        var buy = shopNpc.Shop.First(id => db.Item(id) != null);
        int inv = c.Inventory.Count;
        Check(sim.CmdBuy(buy) == "" && c.Inventory.Count == inv + 1, $"comprou {db.Item(buy).Name} de {shopNpc.Name}");
        Check(sim.CmdSell(c.Inventory.Count - 1) == "" && c.Inventory.Count == inv, "vendeu de volta");

        // skills (de 2007: o Fighter de 2008 aprende por livro; aqui o personagem vira Knight, que usa os mestres)
        c.ClassId = 5;
        var smash = db.Skills[512];
        Check(sim.CmdLearn(512) == "" && c.Skills[512] == 1, $"aprendeu {smash.Name} no mestre");
        // combate: luta até matar um monstro usando Smash
        var mon = sim.Entities.Values.OfType<MonsterEntity>().OrderBy(m => m.Def.Level).ThenBy(m => m.Dist(p)).First();
        p.X = mon.X + 1.0f; p.Z = mon.Z; p.Y = grid.HeightAt(p.X, p.Z);
        sim.CmdAttack(mon.Id);
        int casts = 0, hits = 0;
        for (int i = 0; i < 60 * 90 && !mon.Dead; i++)
        {
            if (i % 120 == 0 && sim.CmdSkill(512, mon.Id) == "") { }
            sim.Tick(1 / 60f);
            casts += sim.Events.Count(e => e.Type == EvType.SkillCast);
            hits += sim.Events.Count(e => e.Type == EvType.Hit && e.Entity == p.Id);
            sim.Events.Clear();
            if (p.Target == null && !mon.Dead) sim.CmdAttack(mon.Id);
            if (p.Hp < p.Sheet.MaxHp * 0.3f) p.Hp = p.Sheet.MaxHp;
        }
        Check(mon.Dead, $"matou {mon.Def.Name} (nível {mon.Def.Level}) com {hits} golpes, {casts} Smash");
        Check(casts > 0, "Smash usado em combate");

        // buff
        c.Level = 12; c.Gold = 99999;
        // Holly Shield pede escudo (campo de arma 6 da tabela de 2007)
        var hsShield = db.Items.Values.First(i => i.Slot == "shield" && i.ReqLevel <= 12 && i.Icon != "");
        if (c.Weapon(db)?.TwoHanded == true) c.Equip["weapon"] = db.Items.Values.First(i => i.Kind == "one-hand sword" && i.ReqLevel <= 12 && i.Model != "").Id;
        c.Equip["shield"] = hsShield.Id;
        sim.Recalc(p);
        var lr = sim.CmdLearn(511);
        var before = p.Sheet.DmgMax;
        var sr = sim.CmdSkill(511, 0);
        sim.Events.Clear();
        for (int i = 0; i < 60 * 6 && p.Buffs.Count == 0; i++) { sim.Tick(1 / 60f); }
        Check(p.Buffs.Count == 1 && p.Buffs[0].Left > 0, $"Holly Shield: fortalecimento por {(p.Buffs.Count > 0 ? p.Buffs[0].Left : 0):0} s {lr}{sr} buffs={p.Buffs.Count} ação={p.Action} mp={p.Mp:0} dead={p.Dead}");

        // viagem
        sim.Events.Clear();
        Check(sim.CmdTravel(50102) == "" && c.MapId == 40002, "capitão leva à Floresta Canção do Vento");

        // armazém (o personagem "c" agora está no Wind Forest, sem NPC de armazém)
        {
            var isl = db.Maps[40001];
            // armazém: o primeiro mapa que tem um NPC de armazém (na Ilha dos Espíritos de 2008 não há)
            var whMap = db.Maps.Values.First(mm => mm.Npcs.Any(pl => db.Npcs.TryGetValue(pl.Npc, out var nd) && nd.Role == "warehouse"));
            var sim2 = new Simulation(db, whMap, TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{whMap.Folder}.grid"))), 7);
            var islGrid = TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, "assets/maps/SpiritIsland.grid")));
            var wc = Character.Create(db, "Armazem", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            wc.Gold = 1000;
            sim2.AddPlayer(wc);
            var keeper = sim2.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Role == "warehouse");
            Check(sim2.CmdStore(0) != "", "longe do NPC o armazém não abre");
            sim2.Player.X = keeper.X + 1; sim2.Player.Z = keeper.Z + 1;
            int invBefore = wc.Inventory.Count;
            string first = wc.Inventory[0];
            Check(sim2.CmdStore(0) == "" && wc.Inventory.Count == invBefore - 1 && sim2.Storage.Items[0] == first, $"guardou {db.Item(first).Name} com {keeper.Def.Name}");
            Check(sim2.CmdDepositGold(600) == "" && wc.Gold == 400 && sim2.Storage.Gold == 600, "depositou 600 de ouro");
            Check(sim2.CmdWithdrawGold(5000) != "" && sim2.CmdWithdrawGold(100) == "" && wc.Gold == 500, "não retira mais do que tem; retirou 100");
            var whJson = Json.Write(sim2.Storage.ToJson());
            var back = Warehouse.FromJson(Json.Parse(whJson));
            Check(back.Gold == 500 && back.Items.Count == 1, "armazém salvo e carregado");
            Check(sim2.CmdTakeOut(0) == "" && wc.Inventory.Count == invBefore && sim2.Storage.Items.Count == 0, "retirou o item");
            // minimapa: imagem existe e a conversão ida-e-volta bate
            foreach (var mp in db.Maps.Values.Where(mm => mm.MinimapBounds != null))
            {
                var (u, v) = mp.MinimapUV(300, -400);
                var (x2, z2) = mp.MinimapWorld(u, v);
                Check(mp.MinimapImage != "" && File.Exists(Path.Combine(root, mp.MinimapImage)) && Math.Abs(x2 - 300) < 0.01 && Math.Abs(z2 + 400) < 0.01, $"minimapa de {mp.Name}");
            }
            var (pu, pv) = isl.MinimapUV(isl.Port != null ? islGrid.CellCenter(isl.Port.ArrivalX, isl.Port.ArrivalY).x : 0, isl.Port != null ? islGrid.CellCenter(isl.Port.ArrivalX, isl.Port.ArrivalY).z : 0);
            Check(pu > 0.8f && pv > 0.4f && pv < 0.65f, $"porto da ilha cai na borda direita do minimapa ({pu:0.00}, {pv:0.00})");
        }

        // criação: pontos livres (no máximo 5) e cor do cabelo
        {
            var mg = Character.Create(db, "Criada", "woman", 7, db.Genders["woman"].Faces[0], db.Genders["woman"].Hairs[0], 4, new[] { 0, 0, 0, 3, 9 });
            var baseA = db.Classes[7].Attrs;
            Check(mg.Attrs[3] == baseA[3] + 3 && mg.Attrs[4] == baseA[4] + 2 && mg.Points == 0 && mg.HairColor == 4,
                $"criação: +3 INT, +2 ESP (limite de {Character.CreationPoints}), cabelo cor {mg.HairColor}");
            var back2 = Character.FromJson(Json.Parse(Json.Write(mg.ToJson())));
            Check(back2.HairColor == 4 && back2.Hotbar.Length == Character.HotbarSize, "cor do cabelo e barra de 10 atalhos salvas");
        }

        // navio: de cada ponto de chegada dá para descer até a área principal do mapa
        foreach (var port in db.Ports.Values)
        {
            var pm = db.Maps[port.Map];
            var pg = TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{pm.Folder}.grid")));
            var ps = new Simulation(db, pm, pg, 3);
            var pc = Character.Create(db, "Navio", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            var a0 = pg.CellCenter(port.ArrivalX, port.ArrivalY);
            pc.MapId = pm.Id; pc.X = a0.x; pc.Z = a0.z;
            ps.AddPlayer(pc);
            var far = ps.Entities.Values.OfType<NpcEntity>().OrderByDescending(n => n.Dist(ps.Player)).First();
            var path = pg.FindPath(ps.Player.X, ps.Player.Z, far.X, far.Z, 400000);
            var end = path.Count > 0 ? path[path.Count - 1] : (ps.Player.X, ps.Player.Z);
            float left = (float)Math.Sqrt((end.Item1 - far.X) * (end.Item1 - far.X) + (end.Item2 - far.Z) * (end.Item2 - far.Z));
            Check(left < 4, $"{pm.Name}: desce do navio e chega até {far.Def.Name} (sobrou {left:0.0} m)");
        }

        // pulo: sobe ~1 m, avança e aterrissa no chão
        {
            var js = new Simulation(db, db.Maps[40001], TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, "assets/maps/SpiritIsland.grid"))), 5);
            var jc = Character.Create(db, "Pulo", "woman", 2, db.Genders["woman"].Faces[0], db.Genders["woman"].Hairs[0]);
            js.AddPlayer(jc);
            var jp = js.Player;
            float jx0 = jp.X, jz0 = jp.Z, peak = 0;
            js.CmdDirect(1, 0);
            js.CmdJump();
            for (int i = 0; i < 20; i++) { js.Tick(0.05f); peak = Math.Max(peak, jp.Y - js.Grid.HeightAt(jp.X, jp.Z)); }
            js.CmdDirect(0, 0);
            js.Tick(0.05f);
            float jmoved = (float)Math.Sqrt((jp.X - jx0) * (jp.X - jx0) + (jp.Z - jz0) * (jp.Z - jz0));
            Check(peak > 0.8f && jmoved > 1.5f && Math.Abs(jp.Y - js.Grid.HeightAt(jp.X, jp.Z)) < 0.01f && !jp.Jumping,
                  $"pulo: altura {peak:0.00} m, avançou {jmoved:0.0} m e voltou ao chão");
        }


        Console.WriteLine("== evolução de classe");
        {
            // Knight (classe que ficou com as skills de 2007): camadas 1-5
            var kc = Character.Create(db, "EvoK", "man", 5, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            int k3before = kc.AvailableSkills(db).Count(s => !s.Is2008 && s.Tier == 3);
            kc.Level = 20; kc.Promote(db);
            Check(k3before == 0 && kc.AvailableSkills(db).Any(s => !s.Is2008 && s.Tier == 3), "Knight: evolução libera a camada 3 de skills (2007)");
            kc.Level = 80; while (kc.Promote(db) == "") { }
            Check(kc.AvailableSkills(db).Any(s => s.Tier == 5), "Knight: último estágio tem a camada 5");
            Check(kc.AvailableSkills(db).Any(s => s.Is2008 && s.IsPassive) && !kc.AvailableSkills(db).Any(s => s.Is2008 && !s.IsPassive),
                  "Knight: recebe as passivas de 2008, não as skills de classe");
            var pc = Character.Create(db, "Evo", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            Check(pc.CanPromote(db) != "" && pc.Promote(db) != "", "nível 1 não evolui");
            int t2before = pc.AvailableSkills(db).Count(s => s.Is2008 && !s.IsPassive && s.Tier == 2);
            Check(pc.AvailableSkills(db).All(s => s.Is2008), "Fighter usa só skills de 2008");
            pc.Level = 20;
            int pts = pc.Points;
            Check(pc.Promote(db) == "" && pc.ClassId == 9 && pc.Points == pts + Character.PromotePoints, $"nível 20: Fighter → {pc.Class(db).Name}");
            Check(t2before == 0 && pc.AvailableSkills(db).Count(s => s.Is2008 && !s.IsPassive && s.Tier == 2) == 5, "evolução libera as 5 skills de 2008 do 2º estágio");
            Check(pc.Promote(db) != "", "não evolui duas vezes no mesmo nível");
            pc.Level = 79;
            while (pc.Promote(db) == "") { }
            Check(pc.ClassId == 25, $"nível 79: para no 4º estágio ({pc.Class(db).Name})");
            pc.Level = 80;
            while (pc.Promote(db) == "") { }
            Check(pc.ClassId == 33 && pc.NextClass(db) == null, $"nível 80: último estágio {pc.Class(db).Name}");
            Check(pc.AvailableSkills(db).Count(s => !s.IsPassive && s.Is2008) == 10 && pc.AvailableSkills(db).Count(s => !s.Is2008) == 11,
                  "Fighter no último estágio: 10 skills de 2008 + 11 de 2007 (3º a 5º estágio)");
            pc.ClassId = 17;
            Check(pc.AvailableSkills(db).Count(s => !s.Is2008) == 4 && pc.CanLearn(db, db.Skills.Values.First(s => !s.Is2008 && s.ClassId == 1 && s.Tier == 4)) != "", "3º estágio: só a camada 3 de 2007");
            pc.ClassId = 33;
            var reloaded = Character.FromJson(Json.Parse(Json.Write(pc.ToJson())));
            Check(reloaded.ClassId == 33 && !reloaded.Repair(db), "classe evoluída sobrevive ao save");
            pc.Level = db.MaxLevel; pc.Exp = 0;
            Check(pc.AddExp(db, 999999999) == 0 && pc.Level == db.MaxLevel, $"nível máximo {db.MaxLevel} não passa do limite");
        }

        Console.WriteLine("== personagem full");
        foreach (int cid in db.CreatableClasses)
        {
            var g = db.Genders["woman"];
            var fc = Character.Create(db, "Full", "woman", cid, g.Faces[0], g.Hairs[0]);
            FullCharacter.Apply(db, fc);
            var cls = fc.Class(db);
            bool skillsMax = fc.AvailableSkills(db).All(s => fc.Skills.TryGetValue(s.Id, out int l) && l == s.MaxLevel);
            bool equipOk = fc.Equip.Values.All(id => Formulas.CanEquip(db.Item(id), fc.Level, fc.Attrs) == "");
            var w = fc.Weapon(db);
            Check(cls.Tier == 5 && fc.Level == db.MaxLevel && fc.Gold == FullCharacter.MaxGold && skillsMax && equipOk && w != null && fc.Equip.Count >= 7,
                  $"{db.Classes[cid].Name} → {cls.Name}: {fc.Skills.Count} skills no máx., {fc.Equip.Count} itens (arma {w?.Name}, {fc.Points} pontos livres)");
        }


        // full usa as skills das camadas 3 a 5 sem erro (muitas não têm animação no cliente)
        foreach (int cid in db.CreatableClasses)
        {
            var g = db.Genders["man"];
            var fc = Character.Create(db, "FullSim", "man", cid, g.Faces[0], g.Hairs[0]);
            FullCharacter.Apply(db, fc);
            var fsim = new Simulation(db, db.Maps[40001], TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, "assets/maps/SpiritIsland.grid"))), 9);
            fsim.AddPlayer(fc);
            var fp = fsim.Player;
            int nCasts = 0; string err = "";
            try
            {
                foreach (var sk in fc.AvailableSkills(db).Where(x => !x.IsPassive && (x.Is2008 || x.Tier >= 3)))
                {
                    var tgt = fsim.Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead).OrderBy(m => m.Dist(fp)).FirstOrDefault();
                    if (tgt == null) break;
                    fp.Cooldowns.Clear(); fp.Mp = fp.Sheet.MaxMp;
                    if (fsim.CmdSkill(sk.Id, tgt.Id) != "") continue;   // ex.: arma errada para a skill
                    for (int i = 0; i < 80; i++) fsim.Tick(0.05f);
                    nCasts++;
                }
            }
            catch (Exception e) { err = e.GetType().Name + ": " + e.Message; }
            Check(err == "" && nCasts >= 4, $"{fc.Class(db).Name}: {nCasts} skills {(fc.Uses2008(db) ? "de 2008" : "das camadas 3-5")} usadas {err}");
        }


        Console.WriteLine("== itens de 2008");
        Check(db.Items.Count > 1500 && db.StatNames.ContainsKey(10000), $"{db.Items.Count} itens, {db.StatNames.Count} nomes de efeito");
        var shopNpcs = db.Npcs.Values.Where(n => n.Shop.Count > 0).ToList();
        Check(shopNpcs.Count >= 15 && shopNpcs.All(n => n.Shop.All(i => db.Item(i) != null)), $"{shopNpcs.Count} NPCs com loja, todos os itens existem");
        var heavy = db.Item("2111001");
        Check(heavy != null && Formulas.CanEquip(heavy, 1, db.Classes[1].Attrs, 1) == "" && Formulas.CanEquip(heavy, 1, db.Classes[7].Attrs, 7) != "",
              "armadura pesada: Fighter veste, Magician não");
        var high = db.Items.Values.FirstOrDefault(i => i.IsEquip && i.ReqLevel >= 30);
        Check(high != null && Formulas.CanEquip(high, 1, db.Classes[1].Attrs) != "", $"nível exigido respeitado ({high?.Name}, nível {high?.ReqLevel})");

        Console.WriteLine("== skills de 2008");
        {
            Check(db.Skills.Values.Count(x => x.Is2008) == 86 && db.BookSkill.Count == 810, $"{db.Skills.Values.Count(x => x.Is2008)} skills de 2008, {db.BookSkill.Count} livros");
            var g = db.Genders["man"];
            var f = Character.Create(db, "Livro", "man", 1, g.Faces[0], g.Hairs[0]);
            var smash8 = db.Skills[10200];
            string book1 = smash8.At(1).Book, book2 = smash8.At(2).Book;
            f.Inventory.Add(book2);
            Check(f.ReadBook(db, f.Inventory.Count - 1) != "", "livro do nível 2 antes do 1 não ensina");
            f.Inventory.Add(book1);
            Check(f.ReadBook(db, f.Inventory.Count - 1) == "" && f.Skills[10200] == 1 && f.Hotbar.Contains("skill:10200"), "livro ensina Smash nível 1 e põe na barra");
            f.Level = 2;
            int i2 = f.Inventory.IndexOf(book2);
            Check(f.CanRead(db, book2) == "requer nível 3" && f.ReadBook(db, i2) != "", "nível exigido do livro (Smash 2 pede nível 3)");
            var mageBook = db.Skills[10800].At(1).Book;
            Check(f.CanRead(db, mageBook) == "não é para a sua classe", "Fighter não lê livro de Magician");
            var promoBook = db.Skills[10205].At(1).Book;
            f.Level = 30;
            Check(f.CanRead(db, promoBook) == "requer a 1ª evolução", "skill do 2º estágio pede a evolução");
            // passiva: Physical Training soma ataque
            var before8 = f.MakeSheet(db);
            f.Skills[10100] = 10;
            var after = f.MakeSheet(db);
            Check(after.DmgMax >= before8.DmgMax + 25, $"Physical Training 10: dano {before8.DmgMax} → {after.DmgMax}");
            // maestria só com a arma certa (Fighter começa com machado; Sword Mastery não vale)
            f.Skills[10113] = 10;
            Check(f.MakeSheet(db).DmgMax == after.DmgMax, "Sword Mastery não vale com machado");
            // combate: Smash, Stun Mace (estado), Fire Ball (DoT), Heal, Battle Cry (fortalecimento)
            var sim2 = new Simulation(db, db.Maps[40001], TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, "assets/maps/SpiritIsland.grid"))), 11);
            f.Level = 30; f.Skills.Clear(); f.Skills[10200] = 10; f.Skills[10209] = 5; f.Hp = -1;
            sim2.AddPlayer(f);
            var fp2 = sim2.Player;
            var mon8 = sim2.Entities.Values.OfType<MonsterEntity>().OrderBy(m => m.Dist(fp2)).First();
            fp2.X = mon8.X + 1.2f; fp2.Z = mon8.Z; mon8.StunT = 99;
            float hp0 = mon8.Hp;
            Check(sim2.CmdSkill(10200, mon8.Id) == "", "Smash lançada");
            for (int i = 0; i < 80 && mon8.Hp == hp0; i++) sim2.Tick(0.05f);
            Check(mon8.Hp < hp0 || mon8.Dead, $"Smash causou dano ({hp0} → {mon8.Hp})");
            // Rage Burn: fortalecimento (+ataque, -vel. de ataque, gasta HP)
            fp2.Cooldowns.Clear(); fp2.Mp = fp2.Sheet.MaxMp; float dmgBefore = fp2.Sheet.DmgMax, hpB = fp2.Hp;
            sim2.CmdSkill(10209, 0);
            for (int i = 0; i < 80; i++) sim2.Tick(0.05f);
            Check(fp2.Buffs.Any(b => b.SkillId == 10209) && fp2.Sheet.DmgMax > dmgBefore, $"Rage Burn: dano {dmgBefore} → {fp2.Sheet.DmgMax}, HP {hpB:0} → {fp2.Hp:0}");
        }

        Console.WriteLine("== Curse: avança girando até o alvo");
        {
            var bc = Character.Create(db, "Giro", "man", 3, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            bc.Level = 60; bc.Skills[334] = 10; bc.Hp = -1;
            var ds = new Simulation(db, db.Maps[40001], TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, "assets/maps/SpiritIsland.grid"))), 12);
            ds.AddPlayer(bc);
            var dp = ds.Player;
            var dm = ds.Entities.Values.OfType<MonsterEntity>().OrderBy(m => m.Dist(dp)).First();
            dm.StunT = 99;
            // 6 m de distância, em linha livre
            float ang = 0; bool placed = false;
            for (int a = 0; a < 16 && !placed; a++)
            {
                ang = a * MathF.PI / 8; float x = dm.X + MathF.Cos(ang) * 6, z = dm.Z + MathF.Sin(ang) * 6;
                bool free = true;
                for (int k = 0; k <= 10; k++) free &= ds.Grid.Walkable(dm.X + MathF.Cos(ang) * 6 * k / 10f, dm.Z + MathF.Sin(ang) * 6 * k / 10f);
                if (free) { dp.X = x; dp.Z = z; dp.Y = ds.Grid.HeightAt(x, z); placed = true; }
            }
            dp.Mp = dp.Sheet.MaxMp * 0.2f;
            float d0 = dp.Dist(dm), hp0 = dm.Hp, mp0 = dp.Mp;
            string err = ds.CmdSkill(334, dm.Id);
            Check(placed && err == "", $"Curse lançada a {d0:0.0} m {err}");
            ds.Tick(0.05f);
            Check(dp.Action == "skill", "começou a girar de longe, sem andar antes");
            for (int i = 0; i < 60 && dp.Action == "skill"; i++) ds.Tick(0.05f);
            Check(dp.Dist(dm) < 2.6f + dm.Radius, $"chegou no alvo girando ({d0:0.0} → {dp.Dist(dm):0.0} m)");
            Check(dm.Hp < hp0 || dm.Dead, $"Curse causou dano ({hp0} → {dm.Hp})");
        }

        Console.WriteLine("== comandos de GM");
        {
            var g = db.Genders["man"];
            var gc = Character.Create(db, "GM", "man", 1, g.Faces[0], g.Hairs[0]);
            var gs = new Simulation(db, db.Maps[40001], TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, "assets/maps/SpiritIsland.grid"))), 5);
            gs.AddPlayer(gc);
            var gp = gs.Player;
            Check(gs.CmdGm("/nivel 50").Count == 1 && gc.Level == 1, "sem /gm os comandos não funcionam");
            Check(gs.CmdGm("/gm").Count == Simulation.GmHelp.Length + 1 && gc.GmOn, "/gm liga o modo GM e lista os comandos");
            Check(gs.CmdGm("/ajuda").Count == Simulation.GmHelp.Length + 1, "/ajuda lista os comandos");
            // CTRL: corre 4× mais rápido; voo: passa por cima do que não é chão
            gp.DirX = 1; gp.DirZ = 0; float gx0 = gp.X; gs.Tick(0.1f); float d1 = gp.X - gx0; gp.X = gx0;
            gp.GmBoost = true; gs.Tick(0.1f); float d4 = gp.X - gx0; gp.X = gx0; gp.GmBoost = false; gp.DirX = 0;
            Check(d4 > d1 * 3.5f, $"CTRL: {d1:0.00} m → {d4:0.00} m por passo");
            gs.SetFlying(true); float fy = gp.Y; gs.Tick(0.05f);
            Check(gp.Flying && gp.Y > gs.Grid.HeightAt(gp.X, gp.Z) + 5, "voando a 6 m do chão");
            gs.SetFlying(false);
            Check(!gp.Flying && gs.Grid.Walkable(gp.X, gp.Z), "pousou no chão");
            var gm0 = gs.Entities.Values.OfType<MonsterEntity>().First();
            gc.Level = 60; gc.Exp = 0;
            long ge0 = gc.Exp; gs.GiveReward(gp, gm0, 100, 0, false); long g1 = gc.Exp - ge0;
            gs.CmdGm("/taxaexp 5");
            ge0 = gc.Exp; gs.GiveReward(gp, gm0, 100, 0, false); long g5 = gc.Exp - ge0;
            Check(gc.ExpMult == 5 && Math.Abs(g5 - g1 * 5) <= 5, $"/taxaexp 5: {g1} → {g5} de EXP");
            gs.CmdGm("/taxaexp 1"); gc.Level = 1; gc.Exp = 0;
            Check(gs.CmdGm("/mapas").Count == db.Maps.Count, $"/mapas lista os {db.Maps.Count} mapas");
            gs.CmdGm("/nivel 50");
            Check(gc.Level == 50 && gc.Points > 0, "/nivel 50");
            int invGm = gc.Inventory.Count;
            gs.CmdGm("/item 5111011 5");
            gs.CmdGm("/item espada do aprendiz");
            Check(gc.Inventory.Count == invGm + 6, "/item por id (5 poções) e por nome");
            gs.CmdGm("/skill smash 4");
            Check(gc.Skills.TryGetValue(10200, out int smv) && smv == 4, "/skill smash 4");
            gs.CmdGm("/evoluir");
            Check(gc.Class(db).Tier == 2, $"/evoluir → {gc.Class(db).Name}");
            int beforeGm = gs.Entities.Values.OfType<MonsterEntity>().Count();
            gs.CmdGm("/monstro bring 3");
            Check(gs.Entities.Values.OfType<MonsterEntity>().Count() == beforeGm + 3, "/monstro bring 3");
            {
                var ids0 = gs.Entities.Values.OfType<MonsterEntity>().Select(m => m.Id).ToHashSet();
                gs.CmdGm("/monstro bring 2 passivo parado x5");
                var nw = gs.Entities.Values.OfType<MonsterEntity>().Where(m => !ids0.Contains(m.Id)).ToList();
                var refm = gs.Entities.Values.OfType<MonsterEntity>().First(m => ids0.Contains(m.Id) && m.Def == nw[0].Def);
                Check(nw.Count == 2 && nw.All(m => m.Passive && m.Fixed) && Math.Abs(nw[0].Sheet.MaxHp - refm.Sheet.MaxHp * 5) <= 1,
                      $"/monstro passivo parado x5: {nw.Count} criados, vida {refm.Sheet.MaxHp} → {nw[0].Sheet.MaxHp}");
            }
            var killed = gs.CmdGm("/matar 6");
            Check(killed.Count == 1 && killed[0].StartsWith("") && gs.Entities.Values.OfType<MonsterEntity>().Count(m => !m.Dead && m.Dist(gp) <= 6) == 0, "/matar 6: " + killed[0]);
            {
                long g0 = gp.C.Gold;
                var piles = gs.Entities.Values.OfType<GroundItem>().Where(g => g.ItemId == GameDb.GoldId).ToList();
                bool picked = false;
                if (piles.Count > 0)
                {
                    var pile = piles[0]; int amt = pile.Count;
                    gp.X = pile.X; gp.Z = pile.Z;
                    gs.CmdInteract(pile.Id);
                    for (int i = 0; i < 120 && gs.Entities.ContainsKey(pile.Id); i++) gs.Tick(1 / 30f);
                    picked = gp.C.Gold == g0 + amt;
                }
                Check(piles.Count > 0 && picked && gs.Entities.Values.OfType<GroundItem>().All(g => g.ItemId != GameDb.GoldId || g.Count > 0),
                      $"ouro cai no chão ({piles.Count} monte(s): {string.Join(", ", piles.Select(g => g.Count))}) e pegar soma no ouro ({g0} → {gp.C.Gold})");
            }
            gs.CmdGm("/tp 300 300");
            var cell = gs.Grid.CellOf(gp.X, gp.Z);
            Check(Math.Abs(cell.x - 300) < 41 && Math.Abs(cell.y - 300) < 41, $"/tp 300 300 → {cell.x} {cell.y}");
            if (gc.Equip.TryGetValue("weapon", out var gw))
            {
                float atk0 = gp.Sheet.DmgMax;
                gs.CmdGm("/refinar 8");
                var (_, rl, _) = LaxeLore.Core.Rules.Intensify.Parse(gc.Equip["weapon"]);
                Check(rl == 8 && gp.Sheet.DmgMax > atk0, $"/refinar 8: arma +{rl}, dano {atk0} → {gp.Sheet.DmgMax}");
                gs.CmdGm("/refinar 0");
                Check(LaxeLore.Core.Rules.Intensify.Parse(gc.Equip["weapon"]).level == 0, "/refinar 0 tira o refino");
            }
            else Check(false, "/refinar: personagem GM sem arma equipada");
            gs.CmdGm("/deus");
            Check(gp.God, "/deus liga");
            gs.CmdGm("/ir catacumbas");
            Check(gc.MapId == 40004 && gs.Events.Any(e => e.Type == EvType.Travel), "/ir catacumbas → 40004");
            // chega na catacumba: AddPlayer acha chão andável
            var cs = new Simulation(db, db.Maps[40004], TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, "assets/maps/Catacomb1.grid"))), 5);
            cs.AddPlayer(gc);
            Check(cs.Grid.Walkable(cs.Player.X, cs.Player.Z), "chegou num lugar andável da catacumba");
        }

        Console.WriteLine("== exigência de atributo por classe");
        {
            var sw = db.Items.Values.Where(i => i.Slot == "weapon" && (i.Classes.Count == 0 || i.Classes.Contains(1))).OrderBy(i => Math.Abs(i.ReqLevel - 30)).FirstOrDefault();
            var (at, need) = Formulas.AttrRequirement(sw, 1);
            var weak = new[] { 13, 11, 11, 10, 10 };
            var strong = new[] { need, 11, 11, 10, 10 };
            Check(sw != null && at == Attr.Str && need > 13 && Formulas.CanEquip(sw, 99, weak, 1).Contains("Força") && Formulas.CanEquip(sw, 99, strong, 1) == "",
                $"{sw?.Name} (nível {sw?.ReqLevel}) pede Força {need} ao Fighter");
            Check(Formulas.AttrRequirement(sw, 7).attr == Attr.Int && Formulas.AttrRequirement(sw, 8).attr == Attr.Spirit && Formulas.AttrRequirement(sw, 2).attr == Attr.Health,
                "Magician pede Inteligência, Priest Espírito, Mechanician Vitalidade");
            var ring = db.Items.Values.First(i => i.Slot == "ring" && i.ReqLevel > 20);
            Check(Formulas.AttrRequirement(ring, 1).value == 0, "anel não pede atributo");
            // personagem montado pelo /full (pontos pela proporção da classe) usa o melhor equipamento do nível
            foreach (int cls in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
            {
                var fc2 = Character.Create(db, "Req" + cls, cls % 2 == 0 ? "woman" : "man", cls, db.Genders[cls % 2 == 0 ? "woman" : "man"].Faces[0], db.Genders[cls % 2 == 0 ? "woman" : "man"].Hairs[0]);
                FullCharacter.Apply(db, fc2);
                var bad = fc2.Equip.Values.Where(id => Formulas.CanEquip(db.Item(id), fc2.Level, fc2.Attrs, fc2.Class(db).BaseClass) != "").ToList();
                Check(bad.Count == 0, $"{db.Classes[cls].Name} full: todo o equipamento serve ({string.Join(", ", bad.Select(b => db.Item(b)?.Name))})");
            }
        }

        Console.WriteLine("== raridade dos itens");
        {
            var R = LaxeLore.Core.Rules.Rarity.With("1111003+5.1~12", 3, 2);
            var pr = LaxeLore.Core.Rules.ItemRef.Parse(R);
            Check(R == "1111003+5.1*3.2~12" && pr.baseId == "1111003" && pr.level == 5 && pr.dur == 12 && LaxeLore.Core.Rules.Rarity.Of(R) == (3, 2), $"id com raridade: {R}");
            var r2 = LaxeLore.Core.Rules.Intensify.Make(R, 7, 1);
            var r3 = LaxeLore.Core.Rules.ItemRef.WithDurability(db, R, 5);
            Check(LaxeLore.Core.Rules.Rarity.Of(r2) == (3, 2) && LaxeLore.Core.Rules.Rarity.Of(r3) == (3, 2) && db.Item(R)?.Id == "1111003", $"refinar e gastar mantêm a raridade: {r2}, {r3}");
            var bon = LaxeLore.Core.Rules.Rarity.Bonus(db, R).ToList();
            Check(bon.Count >= 2 && bon.Any(e => e[0] == 10110 && e[1] == 1), $"lendário com Precisão: {string.Join(" ", bon.Select(e => string.Join(",", e)))}");
            var rng = new Random(5); var cnt = new int[4];
            for (int i = 0; i < 20000; i++) cnt[LaxeLore.Core.Rules.Rarity.Of(LaxeLore.Core.Rules.Rarity.Roll(db, "1111003", rng)).tier]++;
            Check(cnt[3] > 100 && cnt[3] < 400 && cnt[1] > cnt[2] && cnt[2] > cnt[3], $"sorteio comum/raro/épico/lendário: {string.Join("/", cnt)}");
            var ch = Character.Create(db, "Rar", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            ch.Equip["weapon"] = "1111003"; float d0 = ch.MakeSheet(db).DmgMax;
            ch.Equip["weapon"] = "1111003*2"; float d2 = ch.MakeSheet(db).DmgMax;
            Check(d2 > d0, $"épico bate mais: {d0} → {d2}");
            Check(ch.SellPrice(db, "1111003*3") >= ch.SellPrice(db, "1111003") * 4, "lendário vende por 5×");
        }

        Console.WriteLine("== troca de armas (Y)");
        {
            var ch = Character.Create(db, "Troca", "man", 3, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            ch.Level = 30; for (int i = 0; i < 5; i++) ch.Attrs[i] = 80;
            var claw = db.Items.Values.First(i => i.Kind == "claw" && i.ReqLevel <= 10 && i.Icon != "");
            var shield = db.Items.Values.First(i => i.Slot == "shield" && i.ReqLevel <= 10 && i.Icon != "");
            var scythe = db.Items.Values.First(i => i.Kind == "scythe" && i.ReqLevel <= 20 && i.Icon != "");
            ch.Equip["weapon"] = claw.Id; ch.Equip["shield"] = shield.Id;
            ch.OtherSet["weapon"] = scythe.Id;
            string w1 = ch.SwapWeapons(db);
            bool ok1 = w1 == "" && ch.ActiveSet == 2 && ch.Equip["weapon"] == scythe.Id && !ch.Equip.ContainsKey("shield") && ch.OtherSet["shield"] == shield.Id;
            string w2 = ch.SwapWeapons(db);
            bool ok2 = w2 == "" && ch.ActiveSet == 1 && ch.Equip["weapon"] == claw.Id && ch.Equip["shield"] == shield.Id && ch.OtherSet["weapon"] == scythe.Id;
            var back = Character.FromJson(Json.Parse(Json.Write(ch.ToJson())));
            Check(ok1 && ok2 && back.OtherSet.TryGetValue("weapon", out var bw) && bw == scythe.Id && back.ActiveSet == 1, $"garra+escudo ⇄ foice ({w1}{w2}), salva o outro conjunto");
        }

        Console.WriteLine("== pedra de retorno");
        {
            var ch = Character.Create(db, "Pedra", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            ch.MapId = 40002;
            var m2 = db.Maps[40002];
            var sim2 = new Simulation(db, m2, TerrainGrid.Load(System.IO.File.ReadAllBytes(System.IO.Path.Combine(root, "assets/maps/" + m2.Folder + ".grid"))), 3);
            var p2 = sim2.AddPlayer(ch);
            ch.Inventory.Add("5141999"); ch.Inventory.Add("5141005");
            string r1 = sim2.CmdUseItem(ch.Inventory.IndexOf("5141999"));
            bool same = !sim2.Events.Any(e => e.Type == EvType.Travel) && !ch.Inventory.Contains("5141999");
            sim2.Events.Clear();
            string r2 = sim2.CmdUseItem(ch.Inventory.IndexOf("5141005"));
            bool went = sim2.Events.Any(e => e.Type == EvType.Travel && e.Value == 40006) && ch.MapId == 40006;
            Check(r1 == "" && same && r2 == "" && went, $"pedra de retorno volta ao porto do mapa; pedra de viagem leva a Mioden ({r1}{r2})");
        }

        Console.WriteLine("== joias dos chefes");
        {
            var jew = db.Items.Values.Where(i => i.Id.StartsWith("3129") || i.Id.StartsWith("3139")).ToList();
            Check(jew.Count == 12 && jew.All(i => i.Icon != "" && File.Exists(Path.Combine(root, $"assets/icons/{i.Icon}.png"))), $"12 joias com ícone ({jew.Count})");
            Check(db.RareDrops.Count == 6 && db.RareDrops.Keys.All(k => db.Monsters.ContainsKey(k)), "drops raros nos 6 chefes");
            var boss = db.Monsters["20160"];
            var rr = new Random(3); int got = 0, n = 20000;
            for (int i = 0; i < n; i++) got += Formulas.RollDrops(db, boss, rr).Count(x => x == "3129005");
            Check(got > n * 0.015 && got < n * 0.025, $"Anel da Fênix cai em {100.0 * got / n:0.00}% dos abates do Chefe de Guerra Marid");
            var jc = Character.Create(db, "Joia", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            jc.Level = 40;
            float d0 = jc.MakeSheet(db).DmgMax;
            jc.Equip["ring"] = "3129005";
            float d1 = jc.MakeSheet(db).DmgMax;
            jc.Equip["amulet"] = "3139005";
            float d2 = jc.MakeSheet(db).DmgMax;
            Check(d1 > d0 && d2 > d1, $"Fênix: dano {d0} → anel {d1} → conjunto {d2}");
        }

        Console.WriteLine("== patrulha de NPC (Mioden)");
        {
            var md = db.Maps[40006];
            var ms = new Simulation(db, md, TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{md.Folder}.grid"))), 11);
            var pat = ms.Entities.Values.OfType<NpcEntity>().First(n => n.Path != null);
            float px0 = pat.X, pz0 = pat.Z;
            for (int i = 0; i < 60 * 8; i++) ms.Tick(1 / 60f);
            float pd = (float)Math.Sqrt((pat.X - px0) * (pat.X - px0) + (pat.Z - pz0) * (pat.Z - pz0));
            Check(pd > 2 && ms.Grid.Walkable(pat.X, pat.Z), $"{pat.Def.Name} {pat.Def.Title} patrulhou {pd:0.0} m");
            Check(ms.Entities.Values.OfType<NpcEntity>().Count(n => n.Path != null) >= 40, $"{ms.Entities.Values.OfType<NpcEntity>().Count(n => n.Path != null)} NPCs com patrulha");
        }

        Console.WriteLine("== quests (2008)");
        {
            Check(db.Quests.Count >= 170 && db.Quests.Values.All(q => q.Title != "" && db.Npcs.ContainsKey(q.Giver) && db.Npcs.ContainsKey(q.End)), $"{db.Quests.Count} quests com título e NPCs que existem");
            var md = db.Maps[40006];
            var qs = new Simulation(db, md, TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{md.Folder}.grid"))), 21);
            var qc = Character.Create(db, "Quest", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            qc.MapId = 40006;
            var nia = qs.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Id == 41325);
            qc.X = nia.X + 1; qc.Z = nia.Z;
            qs.AddPlayer(qc);
            var offered = qs.QuestsAt(41325).Select(x => x.q.Id).ToList();
            Check(offered.Contains(10010) && !offered.Contains(10020) && !offered.Contains(10080), $"Nia oferece a aula de Fighter, não a de Blade Runner nem a 10080 (anterior): {string.Join(",", offered)}");
            // aulas e tutoriais em sequência até o teste dos espantalhos
            foreach (int id in new[] { 10010, 10060, 10070 })
            {
                Check(qs.CmdQuestAccept(id) == "", $"aceitou {id} {db.Quests[id].Title}");
                if (id == 10070) qs.Bump("use_skill", 1);
                Check(qs.CmdQuestComplete(id, 1) == "", $"entregou {id}");
            }
            Check(qs.StateOf(10080) == Simulation.QuestState.Available && qs.CmdQuestAccept(10080) == "", "10080 liberada e aceita");
            var scare = qs.Entities.Values.OfType<MonsterEntity>().Where(m => m.Def.Name == "Espantalho").Take(5).ToList();
            foreach (var m in scare) { m.Hp = 1; qs.Player.Target = m; }
            foreach (var m in scare) typeof(Simulation).GetMethod("KillMonster", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(qs, new object[] { qs.Player, m });
            Check(qs.StateOf(10080) == Simulation.QuestState.Ready, "5 espantalhos: pronta (" + string.Join("; ", qs.QuestProgress(db.Quests[10080])) + ")");
            long gold0 = qc.Gold;
            Check(qs.CmdQuestComplete(10080) == "" && qc.Gold > gold0 && qc.QuestDone.Contains(10080), "10080 entregue com ouro");
            Check(qs.CmdQuestAccept(10090) == "" && qc.Inventory.Contains("6100009"), "10090 dá o certificado");
            Check(qs.CmdQuestComplete(10090) != "", "10090 só se entrega no Reynold");
            var rey = qs.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Id == 41222);
            qs.Player.X = rey.X + 1; qs.Player.Z = rey.Z;
            Check(qs.CmdQuestComplete(10090) == "" && !qc.Inventory.Contains("6100009"), "Reynold recebe o certificado");
            var back = Character.FromJson(Json.Parse(Json.Write(qc.ToJson())));
            Check(back.QuestDone.SetEquals(qc.QuestDone), "quests feitas salvam e voltam");
            // juntar: tinta de Bring (Ilha dos Espíritos) cai dos Brings
            var q450 = db.Quests[10450];
            Check(q450.Steps[0].From[6100038].Contains(10010), "tinta de Bring cai do Bring");
        }

        Console.WriteLine("== exame de evolução (2008)");
        {
            var md = db.Maps[40006];
            var es = new Simulation(db, md, TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{md.Folder}.grid"))), 5);
            var fc = Character.Create(db, "Exame", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            fc.MapId = 40006; fc.Level = 20;
            es.AddPlayer(fc);
            string why = es.CmdPromote();
            Check(why.Contains("exame") && fc.ClassId == 1, $"Fighter nível 20 sem o exame não evolui: {why}");
            var exam = db.Quests.Values.First(q => q.Promote && q.ClassOk(1));
            fc.QuestDone.Add(exam.Id);
            Check(es.CmdPromote() == "" && fc.ClassId == 9, $"com o exame feito evolui para {fc.Class(db).Name}");
            var kc = Character.Create(db, "Cavaleiro", "man", 5, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            kc.MapId = 40006; kc.Level = 20;
            var ks = new Simulation(db, md, es.Grid, 6);
            ks.AddPlayer(kc);
            Check(ks.CmdPromote() != "" && kc.ClassId == 5, "Knight usa o exame do Fighter (quests de 2008 por linha de classe)");
            kc.QuestDone.Add(exam.Id);
            Check(ks.CmdPromote() == "" && kc.ClassId == 13, "com o exame, o Knight evolui no mestre");
        }

        Console.WriteLine("== coleta e criação (2008)");
        {
            Check(db.Collects.Count >= 6 && db.Recipes.Count >= 230, $"{db.Collects.Count} tipos de coleta, {db.Recipes.Count} receitas");
            var md = db.Maps[40001];
            var cs = new Simulation(db, md, TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{md.Folder}.grid"))), 33);
            var nodes = cs.Entities.Values.OfType<CollectNode>().ToList();
            Check(nodes.Count >= 100 && nodes.All(n => cs.Grid.Walkable(n.X, n.Z)), $"{nodes.Count} pontos de coleta na Ilha, todos em chão andável");
            var cc = Character.Create(db, "Coleta", "woman", 4, db.Genders["woman"].Faces[0], db.Genders["woman"].Hairs[0]);
            var node = nodes.First(n => n.Def.Item.StartsWith("5317"));
            cc.MapId = 40001; cc.X = node.X + 0.8f; cc.Z = node.Z;
            cs.AddPlayer(cc);
            cs.CmdInteract(node.Id);
            for (int i = 0; i < 30 * 3 && cs.Player.Action != "collect"; i++) cs.Tick(1 / 30f);
            Check(cs.Player.Action == "collect", "clicar na planta começa a coleta");
            for (int i = 0; i < 30 * 8 && cs.Player.Action == "collect"; i++) cs.Tick(1 / 30f);
            Check(cc.Inventory.Any(x => x.StartsWith("5317")) && !cs.Entities.ContainsKey(node.Id), $"coletou {db.Item(cc.Inventory.Last())?.Name} e a planta sumiu");
            for (int i = 0; i < 30 * 101; i++) cs.Tick(1 / 30f);
            Check(cs.Entities.Values.OfType<CollectNode>().Count() == nodes.Count, "a planta volta depois");
            // andar cancela a coleta
            var node2 = cs.Entities.Values.OfType<CollectNode>().OrderBy(n => n.Dist(cs.Player)).First();
            cs.Player.X = node2.X + 0.8f; cs.Player.Z = node2.Z;
            cs.CmdInteract(node2.Id);
            for (int i = 0; i < 30 && cs.Player.Action != "collect"; i++) cs.Tick(1 / 30f);
            cs.CmdDirect(1, 0); cs.Tick(1 / 30f); cs.CmdDirect(0, 0);
            Check(cs.Player.Action != "collect" && cs.Entities.ContainsKey(node2.Id), "andar interrompe a coleta");

            // chá: 5 plantas pequenas -> chá (+28 de um atributo por 10 minutos)
            cc.Inventory.Clear();
            for (int i = 0; i < 5; i++) cc.Inventory.Add("5317010");
            Check(cs.CmdCraft(99001) == "" && cc.Inventory.Count == 1 && db.Item(cc.Inventory[0]).Name.StartsWith("Chá"), "criou Chá de Pomba-azul com 5 plantas");
            int str0 = cs.Player.Sheet.MaxHp > 0 ? (int)cs.Player.Sheet.DmgMax : 0;
            Check(cs.CmdUseItem(0) == "" && cs.Player.Buffs.Any(b => b.Left > 590) && cc.Inventory.Count == 0, "tomar o chá dá efeito por 10 minutos");
            Check(cs.Player.Sheet.DmgMax >= str0, "chá de Força não diminui o dano");
            // técnica e decomposição
            cc.Gold = 20000;
            var sword = db.Items.Values.First(i => i.Slot == "weapon" && i.ReqLevel >= 10 && i.ReqLevel <= 40);
            cc.Inventory.Add(sword.Id);
            Check(cs.CmdDecompose(0) != "", "sem técnica não decompõe");
            Check(cs.CmdLearnTech(80102) != "", "técnica de 80 exige a de 40 antes");
            Check(cs.CmdLearnTech(80101) == "" && cc.Gold == 19500 && cs.DecomposeLimit() == 40, "aprendeu decompor até 40 por 500 de ouro");
            Check(cs.CmdDecompose(0) == "" && cc.Inventory.Count >= 2 && cc.Inventory.All(x => x.StartsWith("5310")), $"decompôs {sword.Name} em {cc.Inventory.Count} pós");
            // material: algodão = pó de terra + pó de água
            cc.Inventory.Clear(); cc.Inventory.AddRange(new[] { "5310001", "5310011" });
            long g0 = cc.Gold;
            Check(cs.CmdCraft(90101) == "" && cc.Inventory.SequenceEqual(new[] { "5312001" }) && cc.Gold == g0 - 200, "criou Algodão (pós + 200 de ouro)");
            Check(cs.CmdCraft(90101) != "" && cc.Inventory.Count == 1, "sem material não cria nada");
            // juntar 100 pós num fragmento exige a técnica
            cc.Inventory.Clear(); for (int i = 0; i < 100; i++) cc.Inventory.Add("5310021");
            Check(cs.CmdCraft(90032) != "", "juntar pó exige a técnica");
            cs.CmdLearnTech(80201);
            Check(cs.CmdCraft(90032) == "" && cc.Inventory.SequenceEqual(new[] { "5310022" }), "100 Pó de Fogo -> Fragmento de Fogo");
            cs.CmdLearnTech(80301);
            Check(cs.CmdSplitFragment(0) == "" && cc.Inventory.Count == 100, "fragmento volta a ser 100 pós");
            var back = Character.FromJson(Json.Parse(Json.Write(cc.ToJson())));
            Check(back.CraftTechs.SetEquals(cc.CraftTechs) && back.CraftTechs.Count == 3, "técnicas salvam e voltam");
            // arma: Espada do Aprendiz
            var r = db.Recipes[10101];
            cc.Inventory.Clear();
            foreach (var (item, count) in r.Materials) for (int i = 0; i < count; i++) cc.Inventory.Add(item);
            Check(cs.CmdCraft(10101) == "" && cc.Inventory.SequenceEqual(new[] { r.Result }), $"criou {r.Name}");
        }

        Console.WriteLine("== arte de 2008 sem item (elixires, pergaminhos, cristais, gemas, missões)");
        {
            var md = db.Maps[40002];
            var xs = new Simulation(db, md, TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{md.Folder}.grid"))), 11);
            var xc = Character.Create(db, "Arte", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            xc.MapId = 40002; xc.Level = 30; xc.Gold = 100000;
            var xp = xs.AddPlayer(xc);
            // elixir: HP e MP juntos
            xp.Hp = 10; xp.Mp = 10;
            xc.Inventory.Clear(); xc.Inventory.Add("5119001");
            xs.CmdUseItem(0);
            Check(xp.Hp >= Math.Min(200, xp.Sheet.MaxHp) && xp.Mp >= Math.Min(200, xp.Sheet.MaxMp) && xc.Inventory.Count == 0, $"Elixir Menor: HP {xp.Hp:0} MP {xp.Mp:0}");
            // elixir de fortalecimento: ataque +10% por 5 min
            float dmg0 = xp.Sheet.DmgMax;
            xc.Inventory.Add("5119003"); xs.CmdUseItem(0);
            Check(xp.Buffs.Any(b => b.Left > 290) && xp.Sheet.DmgMax > dmg0, $"Elixir da Fúria: dano {dmg0:0} → {xp.Sheet.DmgMax:0}");
            // pergaminho de EXP
            xc.Inventory.Add("5149001"); xs.CmdUseItem(0);
            Check(Simulation.BuffSum(xp, Simulation.StateExpPct) == 30, "Pergaminho da Sabedoria: EXP +30%");
            long e0 = xc.Exp;
            var mon0 = xs.Entities.Values.OfType<MonsterEntity>().First();
            xs.GiveReward(xp, mon0, 100, 0, false);
            Check(xc.Exp - e0 >= (long)Math.Round(100 * db.ExpRate(30) * 1.3) - 1, $"EXP com pergaminho: +{xc.Exp - e0}");
            // cristal de invocação: aliado ataca um monstro e some no fim
            var foe = xs.Entities.Values.OfType<MonsterEntity>().Where(Simulation.Foe).OrderBy(m => m.Def.Level).First();
            xp.X = foe.X + 2; xp.Z = foe.Z; xp.Y = foe.Y;
            xc.Inventory.Clear(); xc.Inventory.Add("5191002");
            xs.CmdUseItem(0);
            var ally = xs.Entities.Values.OfType<MonsterEntity>().FirstOrDefault(m => m.Owner == xp);
            Check(ally != null && xc.Inventory.Count == 0 && ally.SummonLeft > 100, $"invocou {ally?.Name}");
            xp.Target = foe;
            float hpFoe = foe.Hp; bool hit = false;
            for (int i = 0; i < 60 * 20 && !hit; i++) { xs.Tick(1 / 60f); hit = foe.Hp < hpFoe || foe.Dead; }
            Check(hit, $"o aliado atacou {foe.Name}");
            Check(!xs.Entities.Values.OfType<MonsterEntity>().Where(Simulation.Foe).Contains(ally), "aliado não é alvo do jogador");
            ally.SummonLeft = 0.01f; xs.Tick(0.05f);
            Check(!xs.Entities.ContainsKey(ally.Id), "o aliado some no fim do tempo");
            // memória de teleporte: guarda, anda, volta gastando a Viagem da Memória; expansão abre mais um lugar
            xc.Inventory.Clear(); xp.Action = "idle"; xp.Target = null;
            float wx = xp.X, wz = xp.Z;
            Check(xs.CmdWarpSave(0) == "" && xc.WarpMarks.Count == 1, $"memória: guardou {xc.WarpMarks[0].Name}");
            Check(xs.CmdWarpSave(5) != "", "memória: espaço 6 fechado no começo");
            Check(xs.CmdWarpGo(0) != "", "memória: sem Viagem da Memória não vai");
            xp.X += 20; xc.Inventory.Add(Simulation.ItemWarpGo);
            Check(xs.CmdWarpGo(0) == "" && Math.Abs(xp.X - wx) < 0.5f && xc.Inventory.Count == 0, "memória: voltou ao lugar guardado");
            xc.Inventory.Add(Simulation.ItemWarpExpand); xs.CmdUseItem(0);
            Check(xc.WarpSlots == 4 && xc.Inventory.Count == 0, "memória: expandida para 4 lugares");
            var rt = Character.FromJson(Json.Parse(Json.Write(xc.ToJson())));
            Check(rt.WarpMarks.Count == 1 && rt.WarpSlots == 4, "memória: salva no personagem");
            // memorizar monstro e se transformar nele: monstros iguais não atacam
            var mfoe = xs.Entities.Values.OfType<MonsterEntity>().Where(m => Simulation.Foe(m) && !m.Def.IsBoss && m.Def.Level <= xc.Level).OrderBy(m => m.Dist(xp)).First();
            xp.X = mfoe.X + 2; xp.Z = mfoe.Z; xp.Y = mfoe.Y; xp.Action = "idle";
            xp.Target = mfoe; xc.Inventory.Add(Simulation.ItemMemOrb);
            xs.CmdUseItem(0);
            Check(xc.Memorized.Count == 1 && xc.Inventory.Count == 0, $"memorizou {mfoe.Def.Name}");
            string mid = xc.Memorized.FirstOrDefault() ?? mfoe.Def.Id; if (!xc.Memorized.Contains(mid)) xc.Memorized.Add(mid);
            Check(xs.CmdDisguise(mid) != "", "transformação pede o pergaminho");
            xc.Inventory.Add(Simulation.ItemDisguise);
            Check(xs.CmdDisguise(mid) == "" && xs.Disguise != null, $"transformou-se em {xs.Disguise?.Name}");
            int anySkill = xc.Skills.Keys.FirstOrDefault(k => !db.Skills[k].IsPassive);
            if (anySkill != 0) Check(xs.CmdSkill(anySkill, 0) == "transformado", "transformado não usa as próprias skills");
            xp.Target = null; xp.Action = "idle"; mfoe.State = "wander"; mfoe.Aggro = null; xp.X = mfoe.X + 2; xp.Z = mfoe.Z; xp.Y = mfoe.Y;
            for (int i = 0; i < 60; i++) xs.Tick(1 / 30f);
            Check(mfoe.State != "chase", "monstro igual não ataca quem está transformado");
            xs.CmdUndisguise();
            Check(xs.Disguise == null && xc.DisguiseId == "", "desfez a transformação");
            // Pet Control: o monstro memorizado vira mascote (nível limitado pela skill)
            Check(xs.CmdCallPet(mid) != "", "sem Pet Control não há mascote");
            xc.Skills[Simulation.SkillPetControl] = 10;
            Check(xs.CmdCallPet(mid) == "" && xs.Pet != null && xs.Pet.IsPet, $"mascote: {xs.Pet?.Name}");
            xs.Tick(100f);
            Check(xs.Pet != null, "mascote não some com o tempo");
            xs.CmdDismissPet();
            Check(xs.Pet == null && xc.PetId == "", "mascote dispensado");
            // Basic Combination: 3 fragmentos viram um Orbe da Memória
            xc.Inventory.Clear(); for (int i = 0; i < 3; i++) xc.Inventory.Add("5161001");
            Check(xs.CmdCombine(0) != "", "combinação pede a skill");
            xc.Skills[Simulation.SkillCombination] = 1;
            Check(xs.CmdCombine(0) == "" && xc.Inventory.SequenceEqual(new[] { Simulation.ItemMemOrb }), "Basic Combination: 3 fragmentos → Orbe da Memória");
            Check(db.Combinations.Count >= 15 && db.Combinations.All(r => db.Item(r.In) != null && db.Item(r.Out) != null), $"{db.Combinations.Count} receitas de combinação válidas");
            xc.Skills.Remove(Simulation.SkillCombination); xc.Skills.Remove(Simulation.SkillPetControl);
            // gema: Safira Perfeita não deixa perder nível na falha; Topázio aumenta a chance
            var sword = db.Items.Values.First(i => i.Slot == "weapon" && i.Kind == "one-hand sword" && i.ReqLevel >= 15 && i.ReqLevel <= 25);
            xc.Inventory.Clear(); xc.Inventory.Add(sword.Id + "+6.1");
            foreach (var (m, n) in db.RefineMats["7:1"]) for (int k = 0; k < n; k++) xc.Inventory.Add(m);
            int ch0 = xs.RefineNext("inv:0", 1).chance;
            xc.Inventory.Add("5192003"); xc.Inventory.Add("5192006");
            Check(xs.RefineNext("inv:0", 1, "5192003").chance == Math.Min(100, ch0 + 15), $"Topázio Perfeito: chance {ch0}% → {Math.Min(100, ch0 + 15)}%");
            Check(xs.CmdIntensify("inv:0", 1, 0.999, "5192006") == "falhou" && xc.Inventory[0] == sword.Id + "+6.1" && !xc.Inventory.Contains("5192006"),
                  "Safira Perfeita: falhou sem perder nível (gema gasta)");
            // missões novas da Rachel e drops próprios
            Check(new[] { 19010, 19050, 19090 }.All(q => db.Quests.TryGetValue(q, out var qd) && qd.Giver == 41311 && qd.Steps.Any(s => s.Type == "collect")), "9 missões de coleta da Rachel");
            Check(db.ExtraDrops.Count >= 30 && db.ExtraDrops.All(d => d.Icon != "" && d.DropChance > 0), $"{db.ExtraDrops.Count} itens com drop raro próprio");
            Check(db.Item("1129901").ReqLevel == 100 && db.Item("1129902").ReqLevel == 100 && db.Item("1199901").ReqLevel == 100, "armas inéditas são os últimos itens (nível 100)");
            Check(db.Item("5133018").Icon == "25133018" && db.Item("6100031").Icon != "", "chás e itens de missão com o ícone certo");
            // Poção da Identidade devolve os pontos; Poção da Forja conserta; Saco do Tesouro dá um item
            var start = db.Classes[1].Attrs; xc.Attrs = start.Select(v => v + 4).ToArray(); xc.Points = 0;
            xc.Inventory.Clear(); xc.Inventory.Add("5119007"); xs.CmdUseItem(0);
            Check(xc.Points == 20 && xc.Attrs.SequenceEqual(start), $"Poção da Identidade: {xc.Points} pontos devolvidos");
            var arm = db.Items.Values.First(i => i.Slot == "body" && i.ReqLevel > 0 && i.Durability > 10);
            xc.Equip["body"] = LaxeLore.Core.Rules.ItemRef.WithDurability(db, arm.Id, 1);
            xc.Inventory.Clear(); xc.Inventory.Add("5119006"); xs.CmdUseItem(0);
            Check(LaxeLore.Core.Rules.ItemRef.Durability(db, xc.Equip["body"]).cur == LaxeLore.Core.Rules.ItemRef.Durability(db, xc.Equip["body"]).max, "Poção da Forja: equipamento consertado");
            xc.Inventory.Clear(); xc.Inventory.Add("5119008"); xs.CmdUseItem(0);
            Check(xc.Inventory.Count == 1 && db.ExtraDrops.Any(d => d.Id == xc.Inventory[0]), $"Saco do Tesouro: {db.Item(xc.Inventory.FirstOrDefault())?.Name}");
            Check(new[] { "2121020", "2122020", "2123020" }.All(k => db.Item(k)?.ReqLevel >= 97 && db.Item(k).Classes.Contains(3)), "armadura leve vai até o nível ~100");
        }

        Console.WriteLine("== refinamento e conjuntos (2008)");
        {
            Check(db.RefineTypes.Count == 5 && db.RefineMats.Count == 55 && db.ItemSets.Count == 10, $"{db.RefineTypes.Count} tipos de refino, {db.RefineMats.Count} receitas, {db.ItemSets.Count} conjuntos (4 originais + 6 dos chefes)");
            var md = db.Maps[40006];
            var rs = new Simulation(db, md, TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{md.Folder}.grid"))), 9);
            var rc = Character.Create(db, "Refino", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            rc.MapId = 40006; rc.Level = 30; rc.Gold = 100000;
            rs.AddPlayer(rc);
            var sword = db.Items.Values.First(i => i.Slot == "weapon" && i.Kind == "one-hand sword" && i.ReqLevel >= 15 && i.ReqLevel <= 25);
            rc.Inventory.Clear(); rc.Inventory.Add(sword.Id);
            Check(rs.RefineNext("inv:0", 3).why != "" , "espada não aceita refino de defesa");
            Check(rs.CmdIntensify("inv:0", 1) != "" && rc.Inventory[0] == sword.Id, "sem pedra não refina");
            foreach (var (m, n) in db.RefineMats["1:1"]) for (int k = 0; k < n; k++) rc.Inventory.Add(m);
            Check(rs.CmdIntensify("inv:0", 1, 0.5) == "" && rc.Inventory.Contains(sword.Id + "+1.1") && rc.Inventory.Count == 1, $"refinou: {rc.Inventory[0]}");
            Check(db.Item(rc.Inventory[0]) == sword, "item refinado continua o mesmo item");
            rc.Equip.Remove("weapon");
            rs.CmdUseItem(0);
            float d1 = rs.Player.Sheet.DmgMax;
            rc.Equip["weapon"] = sword.Id + "+11.1";
            rs.CmdUnequip("shield");
            float d11 = rc.MakeSheet(db).DmgMax;
            Check(rc.Equip["weapon"].StartsWith(sword.Id) && d11 > d1 + 10, $"+11 dá mais dano: {d1:0} → {d11:0}");
            // falha volta 1 nível
            rc.Inventory.Clear(); rc.Inventory.Add(sword.Id + "+5.1");
            foreach (var (m, n) in db.RefineMats["6:1"]) for (int k = 0; k < n; k++) rc.Inventory.Add(m);
            Check(rs.CmdIntensify("inv:0", 1, 0.99) == "falhou" && rc.Inventory[0] == sword.Id + "+4.1", "falha: o item cai para +4");
            // conjunto
            var set = db.ItemSets[0];
            rc.Equip.Clear();
            float hp0 = rc.MakeSheet(db).MaxHp;
            foreach (var id in set.Items) { var it = db.Item(id); rc.Equip[it.Slot] = id; }
            float hp1 = rc.MakeSheet(db).MaxHp;
            rc.Equip.Remove(db.Item(set.Items[0]).Slot);
            Check(set.Bonus.Count == 3 && hp1 >= hp0 + 30, $"conjunto {set.Name} completo dá HP +30 (sem as peças: {hp0:0}, com: {hp1:0})");
            Check(Character.FromJson(Json.Parse(Json.Write(new Character { Name = "x", Inventory = { sword.Id + "+7.1" } }.ToJson()))).Inventory[0] == sword.Id + "+7.1", "refino salva no item");
        }

        Console.WriteLine("== regras do Priston Tale (motor de origem)");
        {
            Check(Formulas.AccuracyFromTable(0) == 69 && Formulas.AccuracyFromTable(-500) == 50 && Formulas.AccuracyFromTable(3000) == 95, "tabela de acerto original");
            var a = new Sheet { AttackRating = 100, Level = 10 }; var d = new Sheet { DefenseRating = 200, Level = 10, IsMonster = true };
            float h0 = Formulas.HitChance(a, d); d.Level = 60;
            Check(Formulas.HitChance(a, d) < h0 && Formulas.HitChance(a, d) >= 0.30f, $"alvo 50 níveis acima: acerto {h0:P0} → {Formulas.HitChance(a, d):P0}");
            a.Crit = 0.9f;
            Check(Formulas.CritChance(a, d) <= 0.70f, "crítico no máximo 70%");
            Check(Intensify.Chance[5] == 100 && Intensify.Chance[6] == 95 && Intensify.Chance[11] == 65, "chances de refino do Priston Tale (+6: 95%, +11: 65%)");
            Check(Intensify.FailLoss(3, 99) == 1 && Intensify.FailLoss(7, 85) == 2 && Intensify.FailLoss(9, 95) == -1, "falha: perde 1, 2 ou o item se desfaz (+8 em diante)");
            var sw = db.Items.Values.First(i => i.Slot == "weapon" && i.Price > 1000);
            var tmp = new Character();
            Check(tmp.SellPrice(db, sw.Id) == sw.Price / 5, $"loja paga 1/5 do preço ({sw.Price} → {tmp.SellPrice(db, sw.Id)})");
        }

        Console.WriteLine("== desgaste do equipamento");
        {
            var md = db.Maps[40001];
            var ws = new Simulation(db, md, TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{md.Folder}.grid"))), 4);
            var wc = Character.Create(db, "Gasto", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            wc.MapId = 40001; wc.Gold = 100000;
            ws.AddPlayer(wc);
            var wid = wc.Equip["weapon"];
            var (cur0, max0) = ItemRef.Durability(db, wid);
            Check(max0 > 0 && cur0 == max0, $"arma inicial {db.Item(wid).Name}: {cur0}/{max0}");
            float dmg0 = ws.Player.Sheet.DmgMax;
            ws.Wear(ws.Player, "weapon", max0 - 1);
            Check(ItemRef.Durability(db, wc.Equip["weapon"]).cur == 1 && db.Item(wc.Equip["weapon"]) != null, $"desgastou: {wc.Equip["weapon"]}");
            ws.Wear(ws.Player, "weapon", 5);
            var bare = new Character { Attrs = wc.Attrs, Level = wc.Level, ClassId = wc.ClassId, Gender = wc.Gender }.MakeSheet(db);
            Check(ItemRef.Broken(db, wc.Equip["weapon"]) && ws.Player.Sheet.DmgMax == bare.DmgMax, $"arma quebrada vale como mãos vazias (dano {dmg0:0} → {ws.Player.Sheet.DmgMax:0})");
            int cost = ws.RepairAllCost();
            Check(cost > 0 && ws.CmdRepairAll() == "" && wc.Equip["weapon"] == wid && ws.Player.Sheet.DmgMax == dmg0, $"conserto por {cost} de ouro volta ao normal");
            var back = Character.FromJson(Json.Parse(Json.Write(new Character { Name = "y", Equip = { ["weapon"] = wid + "+3.1~7" } }.ToJson())));
            Check(back.Equip["weapon"] == wid + "+3.1~7" && ItemRef.Parse(back.Equip["weapon"]).level == 3 && ItemRef.Durability(db, back.Equip["weapon"]).cur == 7, "refino e durabilidade salvam juntos");
        }

        Console.WriteLine("== barra de combate (2008)");
        {
            var md = db.Maps[40001];
            var gs = new Simulation(db, md, TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{md.Folder}.grid"))), 8);
            var gc = Character.Create(db, "Barra", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            gc.MapId = 40001;
            gs.AddPlayer(gc);
            Check(db.Skills.Values.Count(s => s.IsGauge) == 5, "5 skills de barra");
            Check(gs.CmdSkill(12001, 0) != "", "barra vazia não usa");
            var mons = gs.Entities.Values.OfType<MonsterEntity>().Take(12).ToList();
            foreach (var m in mons) { m.Hp = 1; gs.Player.Target = m; typeof(Simulation).GetMethod("KillMonster", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(gs, new object[] { gs.Player, m }); }
            Check(gs.Player.Lamps >= 2, $"12 monstros: {gs.Player.Lamps} lâmpadas ({gs.Player.Gauge:0} pontos)");
            int n = gs.Player.Lamps;
            Check(gs.CmdSkill(12001, 0) == "" && gs.Player.InvincibleT == 5 + 5 * n && gs.Player.Lamps == 0, $"Invencível por {gs.Player.InvincibleT} s gastou as lâmpadas");
            gs.Player.Gauge = 300;
            float mv = gs.Player.Sheet.MoveBonusPct;
            Check(gs.CmdGauge(12002) == "" && gs.Player.Sheet.MoveBonusPct >= mv + 50, $"Velocidade da Luz: movimento +{gs.Player.Sheet.MoveBonusPct - mv:0}");
            gs.Player.Gauge = 100;
            Check(gs.CmdGauge(12005) == "" && gs.Player.ExpBonusPct == 150, "Crescimento: EXP +150%");
        }

        Console.WriteLine("== monstros falando");
        {
            var withSpeech = db.Monsters.Values.Count(m => m.Speech.Count > 0);
            var lines = db.Monsters.Values.SelectMany(m => m.Speech.Values.SelectMany(x => x.lines)).Distinct().ToList();
            int tr = lines.Count(l => db.Text("ko:" + l, "") != "");
            Check(withSpeech > 100 && tr == lines.Count, $"{withSpeech} monstros com falas; {tr}/{lines.Count} falas traduzidas");
            var md = db.Maps[40001];
            var ss = new Simulation(db, md, TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{md.Folder}.grid"))), 12);
            var sc = Character.Create(db, "Ouvinte", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            var talker = ss.Entities.Values.OfType<MonsterEntity>().First(m => m.Def.Speech.ContainsKey(0));
            sc.MapId = 40001; sc.X = talker.X + 3; sc.Z = talker.Z;
            ss.AddPlayer(sc);
            ss.GmInvisible = true;
            ss.Events.Clear();
            for (int i = 0; i < 30 * 400 && !ss.Events.Any(e => e.Type == EvType.Speech); i++) ss.Tick(1 / 30f);
            var said = ss.Events.FirstOrDefault(e => e.Type == EvType.Speech);
            Check(said != null, $"monstro perto falou: {(said != null ? db.Text("ko:" + said.Text, said.Text) : "-")}");
        }

        Console.WriteLine("== nível alto (40 ao 100, PROJETO)");
        {
            var hi = db.Items.Values.Where(i => i.ReqLevel > 40 && i.Tint != null).ToList();
            Check(hi.Count > 600 && hi.Max(i => i.ReqLevel) <= 100 && hi.All(i => i.Icon != "" && File.Exists(Path.Combine(root, $"assets/icons/{i.Icon}.png"))),
                  $"{hi.Count} itens novos do 41 ao {hi.Max(i => i.ReqLevel)}, todos com ícone");
            bool mono = true;
            foreach (var g in db.Items.Values.Where(i => i.IsEquip && i.Id.Length == 7 && i.ReqLevel > 0).GroupBy(i => i.Id.Substring(0, 5)))
            {
                var l = g.OrderBy(i => i.ReqLevel).ToList();
                for (int i = 1; i < l.Count; i++) if (l[i].Tint != null && (l[i].AtkMax < l[i - 1].AtkMax || l[i].Defense < l[i - 1].Defense)) { mono = false; Console.WriteLine($"    {l[i].Id} {l[i].Name} cai"); }
            }
            Check(mono, "cada linha só melhora com o nível");
            Check(db.HighZones.Count == 8 && db.HighZones.All(z => !z.GmOnly && z.Spawns.Count > 0 && z.Spawns.All(s => db.Monsters[s.MonsterId].Elite)),
                  "8 zonas de nível alto, todas com monstros de elite: " + string.Join(", ", db.HighZones.Select(z => $"{z.Name} {z.MinLevel}+")));
            var el = db.Monsters.Values.Where(m => m.Elite).ToList();
            Check(el.Max(m => m.Level) == 100 && el.Min(m => m.Level) == 40 && el.All(m => m.Tint != null && db.Monsters.ContainsKey(m.BaseId)), $"{el.Count} monstros de elite do 40 ao 100");
            Check(el.Count(m => m.Speech.Count > 0) > 10, "elites herdam as falas do monstro original");

            // equilíbrio: guerreiro FULL do nível N com o melhor equipamento até N contra a elite mais forte perto de N
            var rng = new Random(5);
            foreach (int lv in new[] { 40, 60, 80, 100 })
            {
                var fc = Character.Create(db, "Teste" + lv, "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
                FullCharacter.Apply(db, fc);
                fc.Level = lv;
                fc.Attrs = (int[])db.Classes[1].Attrs.Clone();
                int pts = (lv - 1) * 5 + 4 * Character.PromotePoints;
                int[] w = { 4, 2, 2, 1, 1 };
                for (int i = 0; i < 5; i++) fc.Attrs[i] += pts * w[i] / 10;
                fc.Equip.Clear();
                foreach (var id in FullCharacter.BestGear(db, db.Classes[1], lv)) fc.Equip[db.Item(id).Slot] = id;
                var ps = fc.MakeSheet(db);
                var foe = db.Monsters.Values.Where(m => (lv == 40 ? !m.Elite : m.Elite) && m.Level <= lv).OrderByDescending(m => m.Level).First();
                var ms = Formulas.MakeMonster(db, foe, new System.Collections.Generic.Dictionary<string, string>());
                double pd = 0, md = 0;
                for (int i = 0; i < 4000; i++) { pd += Formulas.Roll(ps, ms, rng).Damage; md += Formulas.Roll(ms, ps, rng).Damage; }
                pd /= 4000; md /= 4000;
                double toKill = ms.MaxHp / Math.Max(0.01, pd), toDie = ps.MaxHp / Math.Max(0.01, md);
                Console.WriteLine($"    jogador dano {ps.DmgMin:0}-{ps.DmgMax:0} def {ps.Defense:0} abs {ps.Absorb:0} ar {ps.AttackRating:0} dr {ps.DefenseRating:0} | monstro dano {ms.DmgMin:0}-{ms.DmgMax:0} def {ms.Defense:0} abs {ms.Absorb:0} ar {ms.AttackRating:0} dr {ms.DefenseRating:0} | acerto {Formulas.HitChance(ps, ms):0.00}/{Formulas.HitChance(ms, ps):0.00}");
                Console.WriteLine($"    nv {lv}: {fc.Equip["weapon"]} {db.Item(fc.Equip["weapon"]).Name}, HP {ps.MaxHp:0} vs {foe.Name} nv {foe.Level} HP {ms.MaxHp:0}: mata em {toKill:0.0} golpes, morre em {toDie:0.0}");
                Check(toKill < 11 && toDie > toKill * 2 && (lv == 40 || toDie < 80), $"nível {lv}: luta equilibrada ({toKill:0.0} golpes para matar, {toDie:0.0} para morrer)");
            }

            // loja do guardião: o equipamento acompanha o nível
            var shop60 = Simulation.HighLevelShop(db, 60);
            var shop96 = Simulation.HighLevelShop(db, 96);
            Check(shop60.Count > 50 && shop60.All(id => db.Item(id).ReqLevel <= 64) && shop96.Any(id => db.Item(id).ReqLevel >= 96) && Simulation.HighLevelShop(db, 30).Count == 0,
                  $"loja do Guardião: {shop60.Count} itens no nível 60 (até nível {shop60.Max(id => db.Item(id).ReqLevel)}), {shop96.Count} no 96, nenhum no 30");

            // entrada pelo Guardião dos Abismos
            var hm = db.Maps[40006];
            var hs = new Simulation(db, hm, TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{hm.Folder}.grid"))), 3);
            var hc = Character.Create(db, "Viajante", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            hc.MapId = 40006; hs.AddPlayer(hc);
            Check(hs.Entities.Values.OfType<NpcEntity>().Any(n => n.Def.Id == 49901 && n.Def.Role == "zones"), "Guardião dos Abismos em Mioden");
            Check(hs.CmdEnterZone(40004) != "" && hc.MapId == 40006, "nível 1 não entra nas Catacumbas");
            hc.Level = 72;
            Check(hs.CmdEnterZone(40004) == "" && hc.MapId == 40004 && hs.Events.Any(e => e.Type == EvType.Travel && e.Value == 40004), "nível 72 entra nas Catacumbas");
            var ss2 = new Simulation(db, db.Maps[40004], TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, "assets/maps/Catacomb1.grid"))), 4);
            ss2.AddPlayer(hc);
            Check(ss2.Entities.Values.OfType<MonsterEntity>().Any() && ss2.Entities.Values.OfType<MonsterEntity>().All(m => m.Def.Elite && m.Def.Level >= 70)
                  && ss2.Entities.Values.OfType<NpcEntity>().Any(n => n.Def.Id == 49901), "Catacumbas: elites 70+ e o guardião na entrada");
            Check(ss2.CmdEnterZone(40006) == "" && hc.MapId == 40006, "volta para Mioden");
            hc.Level = 20; hc.MapId = 40001;
            Check(hs.CmdEnterZone(60002) != "", "nível 20 não entra na Floresta da Tempestade (zona alta, nível 55)");
            Check(hs.CmdTravel(50202) == "", "navio para a Floresta Canção da Tempestade normal é livre");
        }

        // save de versão antiga (rosto/cabelo/itens/mapa que não existem mais) é consertado
        var old = Character.FromJson(Json.Parse("{\"name\":\"Velho\",\"gender\":\"man\",\"face\":\"999\",\"hair\":\"888\",\"class\":1,\"map\":12345,\"equip\":{\"weapon\":\"NAOEXISTE\"},\"inventory\":[\"NAOEXISTE\"]}"));
        bool fixedSave = old.Repair(db);
        var gm = db.Genders["man"];
        Check(fixedSave && gm.Faces.Contains(old.Face) && gm.Hairs.Contains(old.Hair) && db.Maps.ContainsKey(old.MapId)
              && old.Equip.Count == 0 && old.Inventory.Count == 0, "save antigo consertado (rosto, cabelo, mapa, itens)");
        Check(!Character.Create(db, "Novo", "woman", 2, db.Genders["woman"].Faces[0], db.Genders["woman"].Hairs[0]).Repair(db), "personagem novo não precisa de conserto");

        // PROJETO: Blade Runner com duas garras (a segunda no espaço do escudo)
        {
            var claw = db.Items.Values.Where(i => i.Kind == "claw" && i.ReqLevel <= 1).OrderBy(i => i.Id).First();
            var shield = db.Items.Values.Where(i => i.Slot == "shield" && i.ReqLevel <= 1).OrderBy(i => i.Id).First();
            var gw = db.Genders["woman"];
            var br = Character.Create(db, "Garras", "woman", 3, gw.Faces[0], gw.Hairs[0]);
            br.Equip.Remove("weapon"); br.Equip.Remove("shield");
            br.Inventory.Add(claw.Id); br.Inventory.Add(claw.Id);
            float one = 0;
            br.EquipFromInventory(db, br.Inventory.IndexOf(claw.Id));
            one = br.MakeSheet(db).Speed;
            br.EquipFromInventory(db, br.Inventory.IndexOf(claw.Id));
            var sh2 = br.MakeSheet(db);
            Check(br.Equip.TryGetValue("shield", out var off) && off == claw.Id && br.DualClaw(db) && sh2.DualWield,
                  "Blade Runner: 2ª garra vai para a mão esquerda");
            Check(Math.Abs(sh2.Speed - one * (1 + Formulas.F.DualClawSpeedPct / 100f)) < 1e-4 && sh2.Block == 0 && br.Shield(db) == null,
                  $"duas garras: ataque {Formulas.F.DualClawSpeedPct}% mais rápido, sem bloqueio de escudo");
            br.Inventory.Add(shield.Id);
            br.EquipFromInventory(db, br.Inventory.IndexOf(shield.Id));
            Check(br.Shield(db)?.Id == shield.Id && !br.DualClaw(db) && br.Inventory.Contains(claw.Id), "escudo no lugar da garra da esquerda");
            var ft = Character.Create(db, "Garras", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            ft.Equip.Remove("weapon"); ft.Equip.Remove("shield");
            ft.Inventory.Add(claw.Id); ft.Inventory.Add(claw.Id);
            ft.EquipFromInventory(db, ft.Inventory.IndexOf(claw.Id)); ft.EquipFromInventory(db, ft.Inventory.IndexOf(claw.Id));
            Check(!ft.Equip.ContainsKey("shield") && !ft.DualClaw(db), "outras classes não usam duas garras");
        }

        Console.WriteLine($"\nRESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
        return fails == 0 ? 0 : 1;
    }
}
