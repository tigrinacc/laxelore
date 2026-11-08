using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;
using LaxeLore.Core.World;

/// <summary>
/// Auditoria de progressão (dotnet run -- ../.. --quests [saída.json]):
///  * joga TODAS as quests de cada uma das 8 classes, do nível 1 em diante, pelos comandos do jogo
///    (aceitar no NPC, derrotar os monstros do mapa onde eles aparecem, juntar o que cai, comprar, coletar, entregar);
///    quando não há quest para o nível, "upa" no mapa com monstros do nível e anota onde;
///  * pontos de coleta: toda área de coleta tem item, nasce no mapa e dá o item ao coletar;
///  * craft: toda receita tem resultado e materiais com fonte no jogo, e cria o item de verdade.
/// Grava um JSON com o caminho de cada classe (base do guia de progressão).
/// </summary>
static class QuestAudit
{
    static int fails;
    static readonly List<string> problems = new List<string>();
    static readonly List<string> notes = new List<string>();
    static void Bad(string s) { if (!problems.Contains(s)) { problems.Add(s); fails++; } }
    static void Note(string s) { if (!notes.Contains(s)) notes.Add(s); }

    static readonly Dictionary<int, TerrainGrid> grids = new Dictionary<int, TerrainGrid>();
    static string root;
    static TerrainGrid Grid(MapDef m)
    {
        if (!grids.TryGetValue(m.Id, out var g)) grids[m.Id] = g = TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{m.Folder}.grid")));
        return g;
    }

    public static int Run(string r, GameDb db, string outPath)
    {
        root = r;
        var report = new Dictionary<string, object>();
        Collect(db);
        Craft(db, report);
        Quests(db, report);
        report["problems"] = problems.ToList();
        report["notes"] = notes.ToList();
        if (outPath != null) File.WriteAllText(outPath, Json.Write(report));
        Console.WriteLine();
        foreach (var n in notes) Console.WriteLine("  nota " + n);
        foreach (var p in problems) Console.WriteLine("  PROBLEMA " + p);
        Console.WriteLine($"\nAUDITORIA DE PROGRESSÃO: {(fails == 0 ? "SEM PROBLEMAS" : fails + " problemas")}");
        return fails == 0 ? 0 : 1;
    }

    static IEnumerable<MapDef> PlayMaps(GameDb db) => db.Maps.Values.Where(m => !m.GmOnly);

    // ---------------------------------------------------------------- mundo
    sealed class World
    {
        public GameDb Db;
        public Character C;
        public Simulation Sim;
        public PlayerEntity P;
        public int Seed = 11;

        public void Go(int mapId, float x = -1, float z = -1)
        {
            if (Sim != null && Sim.Map.Id == mapId) { if (x >= 0 || z >= 0) Place(x, z); return; }
            Sim?.SaveState();
            var m = Db.Maps[mapId];
            C.MapId = mapId; C.X = x; C.Z = z;
            Sim = new Simulation(Db, m, Grid(m), Seed++);
            P = Sim.AddPlayer(C);
            P.God = true;
            Sim.GmInvisible = true;
        }

        public void Place(float x, float z)
        {
            var g = Sim.Grid;
            var cell = g.CellOf(x, z);
            var n = g.NearestWalkable(cell.x, cell.y, 6);
            if (n.x >= 0) { var cc = g.CellCenter(n.x, n.y); x = cc.x; z = cc.z; }
            P.X = x; P.Z = z; P.Y = g.HeightAt(x, z); P.Path.Clear(); P.Action = "idle"; P.Target = null;
        }

        /// <summary>Vai até o NPC (no mapa onde ele fica). Falso se ele não está em mapa nenhum.</summary>
        public bool ToNpc(int npcId)
        {
            int map = PlayMaps(Db).Where(m => m.Npcs.Any(n => n.Npc == npcId)).Select(m => m.Id).FirstOrDefault();
            if (map == 0) return false;
            Go(map);
            var e = Sim.Entities.Values.OfType<NpcEntity>().FirstOrDefault(n => n.Def.Id == npcId);
            if (e == null) return false;
            Place(e.X + 1.2f, e.Z);
            return true;
        }

        public void Tick(int frames) { for (int i = 0; i < frames; i++) Sim.Tick(1 / 30f); Sim.Events.Clear(); }
    }

    static bool Same(GameDb db, string wanted, MonsterDef d)
        => d.Id == wanted || (db.Monsters.TryGetValue(wanted, out var w) && w.Name == d.Name);

    /// <summary>Mapas (jogáveis) onde nasce o monstro (ou um igual, mesmo nome).</summary>
    static List<(MapDef map, MonsterDef def)> WhereMonster(GameDb db, string id)
        => PlayMaps(db).SelectMany(m => m.Spawns.Where(s => db.Monsters.TryGetValue(s.MonsterId, out var d) && Same(db, id, d))
                         .Select(s => (m, db.Monsters[s.MonsterId]))).ToList();

    /// <summary>Derrota um monstro do tipo pedido no mapa onde ele nasce (pelo /matar do jogo: EXP, drops e quests normais).</summary>
    static bool KillOne(World w, string id)
    {
        var where = WhereMonster(w.Db, id).OrderBy(x => x.map.HighZone ? 1 : 0).ThenBy(x => Math.Abs(x.def.Level - w.C.Level)).FirstOrDefault();
        if (where.map == null) return false;
        if (where.map.HighZone && where.map.MinLevel > w.C.Level) return false;
        w.Go(where.map.Id);
        var m = w.Sim.Entities.Values.OfType<MonsterEntity>().Where(x => !x.Dead && Same(w.Db, id, x.Def)).OrderBy(x => x.Dist(w.P)).FirstOrDefault();
        if (m == null)
        {
            // todos mortos: espera renascer (até 2 min de jogo)
            for (int t = 0; t < 60 && m == null; t++)
            {
                w.Tick(30);
                m = w.Sim.Entities.Values.OfType<MonsterEntity>().Where(x => !x.Dead && Same(w.Db, id, x.Def)).OrderBy(x => x.Dist(w.P)).FirstOrDefault();
            }
            if (m == null) return false;
        }
        w.Place(m.X + 1.5f, m.Z);
        w.P.Target = m;
        w.Sim.CmdGm("/matar");
        // pega o que caiu de quest/útil? só os itens pedidos são pegos (abaixo, por PickUp)
        return true;
    }

    /// <summary>Pega do chão os itens com esses ids (o drop do monstro).</summary>
    static void PickUp(World w, HashSet<string> ids)
    {
        foreach (var g in w.Sim.Entities.Values.OfType<GroundItem>().Where(g => ids.Contains(g.ItemId)).ToList())
        {
            w.Place(g.X + 0.4f, g.Z);
            w.Sim.CmdInteract(g.Id);
            w.Tick(60);
        }
    }

    // ---------------------------------------------------------------- coleta
    static void Collect(GameDb db)
    {
        Console.WriteLine("== pontos de coleta");
        int areas = 0, ok = 0;
        var placed = new HashSet<int>();
        foreach (var m in PlayMaps(db))
            foreach (var a in m.Collect)
            {
                areas++;
                placed.Add(a.Collect);
                if (!db.Collects.TryGetValue(a.Collect, out var def)) { Bad($"coleta: área em {m.Name} aponta para coleta {a.Collect} que não existe"); continue; }
                if (db.Item(def.Item) == null) { Bad($"coleta: {def.Name} dá o item {def.Item} que não existe"); continue; }
            }
        foreach (var d in db.Collects.Values.Where(d => !placed.Contains(d.Id)))
            Note($"coleta {d.Name} ({d.Id}) não tem área em nenhum mapa");
        // coleta de verdade em cada mapa
        foreach (var m in PlayMaps(db).Where(m => m.Collect.Count > 0))
        {
            var c = Character.Create(db, "Coleta", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            var w = new World { Db = db, C = c };
            w.Go(m.Id);
            var kinds = new HashSet<int>();
            foreach (var n in w.Sim.Entities.Values.OfType<CollectNode>().ToList())
            {
                if (!kinds.Add(n.Def.Id)) continue;
                int before = c.Inventory.Count;
                w.Place(n.X + 0.8f, n.Z);
                w.Sim.CmdInteract(n.Id);
                for (int i = 0; i < 30 * 12 && w.P.Action != "idle" || i < 5; i++) w.Sim.Tick(1 / 30f);
                w.Tick(30);
                if (c.Inventory.Count > before) ok++;
                else Bad($"coleta: {n.Def.Name} em {m.Name} não deu item (ação {w.P.Action})");
            }
            int missing = m.Collect.Select(a => a.Collect).Distinct().Count(id => db.Collects.ContainsKey(id) && !kinds.Contains(id));
            if (missing > 0) Bad($"coleta: {missing} tipo(s) de ponto de coleta de {m.Name} não nasceram no mapa");
        }
        Console.WriteLine($"  {areas} áreas de coleta, {db.Collects.Count} tipos; {ok} coletas feitas de verdade (um de cada tipo por mapa)");
    }

    // ---------------------------------------------------------------- craft
    static void Craft(GameDb db, Dictionary<string, object> report)
    {
        Console.WriteLine("== criação (craft)");
        // fontes de cada item
        var src = new Dictionary<string, HashSet<string>>();
        void S(string item, string from) { if (!src.TryGetValue(item, out var h)) src[item] = h = new HashSet<string>(); h.Add(from); }
        foreach (var m in PlayMaps(db))
            foreach (var a in m.Collect)
                if (db.Collects.TryGetValue(a.Collect, out var d) && int.TryParse(d.Item, out int b))
                {
                    S(d.Item, $"coleta: {d.Name} ({m.Name})");
                    if (b % 10 == 0) { S((b + 1).ToString(), $"coleta (às vezes): {d.Name} ({m.Name})"); S((b + 2).ToString(), $"coleta (raro): {d.Name} ({m.Name})"); }
                }
        foreach (var p in new[] { "5310001", "5310011", "5310021", "5310031" }) S(p, "decompor equipamento");
        foreach (var p in new[] { "5310002", "5310012", "5310022", "5310032" }) S(p, "decompor equipamento de nível 20+");
        foreach (var r in db.Recipes.Values.Where(r => !r.IsTechnique && r.Result != "")) S(r.Result, $"receita {r.Name}");
        foreach (var n in db.Npcs.Values) foreach (var s in n.Shop) S(s, $"loja: {n.Name}");
        S(Formulas.MemoryShard, "cai de qualquer monstro (2%)");
        int recipes = 0, made = 0;
        foreach (var r in db.Recipes.Values.OrderBy(r => r.Id))
        {
            if (r.IsTechnique) continue;
            recipes++;
            if (db.Item(r.Result) == null) { Bad($"craft: receita {r.Id} {r.Name} cria o item {r.Result} que não existe"); continue; }
            foreach (var (item, _) in r.Materials)
            {
                if (db.Item(item) == null) Bad($"craft: receita {r.Id} {r.Name} pede o material {item} que não existe");
                else if (!src.ContainsKey(item)) Bad($"craft: receita {r.Id} {r.Name} pede {db.Item(item).Name} ({item}) e não há como conseguir esse material no jogo");
            }
            // cria de verdade (personagem no nível da receita, com os materiais e o ouro)
            var c = Character.Create(db, "Craft", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            c.Level = Math.Max(1, r.Level); c.Inventory.Clear(); c.Gold = r.Gold + 10;
            if (r.Group == "elements") c.CraftTechs.Add(80201);
            foreach (var (item, n) in r.Materials) for (int k = 0; k < n; k++) c.Inventory.Add(item);
            var w = new World { Db = db, C = c };
            w.Go(c.MapId);
            var why = w.Sim.CmdCraft(r.Id);
            if (why != "") Bad($"craft: receita {r.Id} {r.Name} não criou: {why}");
            else if (!c.Inventory.Contains(r.Result) && !c.Equip.ContainsValue(r.Result)) Bad($"craft: receita {r.Id} {r.Name} não deu o item");
            else made++;
        }
        // técnicas
        foreach (var t in db.Recipes.Values.Where(r => r.IsTechnique))
        {
            var c = Character.Create(db, "Tec", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            c.Gold = 10_000_000;
            var w = new World { Db = db, C = c };
            w.Go(c.MapId);
            foreach (var pre in db.Recipes.Values.Where(x => x.Group == t.Group && x.IsTechnique && x.Id < t.Id)) c.CraftTechs.Add(pre.Id);
            var why = w.Sim.CmdLearnTech(t.Id);
            if (why != "") Bad($"craft: técnica {Simulation.TechName(t)} não foi aprendida: {why}");
        }
        // decompor de verdade: uma arma de nível 10
        {
            var c = Character.Create(db, "Dec", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            c.Gold = 1_000_000; c.Inventory.Clear();
            var w = new World { Db = db, C = c };
            w.Go(c.MapId);
            w.Sim.CmdLearnTech(80101);
            var it = db.Items.Values.Where(i => i.Slot == "weapon" && i.ReqLevel >= 5 && i.ReqLevel <= 30 && i.Icon != "").OrderBy(i => i.ReqLevel).First();
            c.Inventory.Add(it.Id);
            var why = w.Sim.CmdDecompose(0);
            if (why != "" || !c.Inventory.Any(x => x.StartsWith("5310"))) Bad($"craft: decompor {it.Name} não deu pó ({why})");
        }
        Console.WriteLine($"  {made}/{recipes} receitas criaram o item de verdade; técnicas e decompor testados");
        report["material_sources"] = src.ToDictionary(k => k.Key, k => (object)k.Value.OrderBy(x => x).ToList());
    }

    // ---------------------------------------------------------------- quests
    static void Quests(GameDb db, Dictionary<string, object> report)
    {
        Console.WriteLine("== quests: dados");
        var allNpcs = new HashSet<int>(PlayMaps(db).SelectMany(m => m.Npcs.Select(n => n.Npc)));
        var shopItems = new HashSet<string>(db.Npcs.Values.SelectMany(n => n.Shop));
        foreach (var q in db.Quests.Values.OrderBy(q => q.Id))
        {
            string Q = $"quest {q.Id} \"{q.Title}\"";
            if (!allNpcs.Contains(q.Giver)) Bad($"{Q}: quem dá ({q.Giver} {db.Npcs.GetValueOrDefault(q.Giver)?.Name}) não está em nenhum mapa");
            if (!allNpcs.Contains(q.End)) Bad($"{Q}: quem recebe ({q.End} {db.Npcs.GetValueOrDefault(q.End)?.Name}) não está em nenhum mapa");
            if (q.Prev != 0 && !db.Quests.ContainsKey(q.Prev)) Note($"{Q}: a anterior {q.Prev} não existe (fica liberada)");
            foreach (var s in q.Steps)
            {
                switch (s.Type)
                {
                    case "kill":
                        foreach (var pr in s.Pairs)
                            if (WhereMonster(db, pr[0].ToString()).Count == 0)
                                Bad($"{Q}: o monstro {pr[0]} {db.Monsters.GetValueOrDefault(pr[0].ToString())?.Name} não aparece em nenhum mapa");
                        break;
                    case "collect":
                        foreach (var pr in s.Pairs)
                        {
                            if (db.Item(pr[0].ToString()) == null) Bad($"{Q}: item {pr[0]} não existe");
                            bool node = PlayMaps(db).Any(m => m.Collect.Any(a => db.Collects.TryGetValue(a.Collect, out var cd) && cd.Item == pr[0].ToString()));
                            if (!s.From.TryGetValue(pr[0], out var mons) || mons.Count == 0) { if (!node) Bad($"{Q}: não diz de que monstro cai {db.Item(pr[0].ToString())?.Name} (e não é de ponto de coleta)"); }
                            else if (!mons.Any(x => WhereMonster(db, x.ToString()).Count > 0)) Bad($"{Q}: {db.Item(pr[0].ToString())?.Name} cai de monstros que não aparecem em nenhum mapa");
                            else
                            {
                                // o nome do item diz o monstro ("Presa de Goblin-urso Guerreiro")? então tem que cair dele
                                string iname = (db.Item(pr[0].ToString())?.Name ?? "").ToLowerInvariant();
                                var named = db.Monsters.Values.Where(md => !md.Elite && iname.Contains(md.Name.ToLowerInvariant())).OrderByDescending(md => md.Name.Length).FirstOrDefault();
                                if (named != null && !mons.Any(x => db.Monsters.TryGetValue(x.ToString(), out var fm) && fm.Name == named.Name))
                                    Bad($"{Q}: {db.Item(pr[0].ToString())?.Name} cai de {string.Join(", ", mons.Select(x => db.Monsters.GetValueOrDefault(x.ToString())?.Name).Distinct())}, não de {named.Name}");
                            }
                        }
                        break;
                    case "deliver":
                        foreach (var pr in s.Pairs)
                        {
                            string id = pr[0].ToString();
                            if (db.Item(id) == null) { Bad($"{Q}: item a entregar {id} não existe"); continue; }
                            bool given = q.Give.Any(g => g[0] == pr[0]);
                            bool collected = q.Steps.Any(x => x.Type == "collect" && x.Pairs.Any(p2 => p2[0] == pr[0]));
                            bool fromPrev = db.Quests.Values.Any(o => o.RewardItems.Any(i => i[0] == pr[0]) || o.Give.Any(i => i[0] == pr[0]));
                            if (!given && !collected && !shopItems.Contains(id) && !fromPrev)
                                Bad($"{Q}: pede {db.Item(id).Name} e não há como conseguir (não é dado, nem cai, nem vende)");
                        }
                        if (s.Npc != 0 && s.Npc != q.End) Note($"{Q}: a entrega é para {db.Npcs.GetValueOrDefault(s.Npc)?.Name}, mas a quest termina em {db.Npcs.GetValueOrDefault(q.End)?.Name}");
                        break;
                    case "talk":
                        if (!allNpcs.Contains(s.Npc)) Bad($"{Q}: falar com {s.Npc} {db.Npcs.GetValueOrDefault(s.Npc)?.Name}, que não está em nenhum mapa");
                        break;
                }
            }
            foreach (var it in q.RewardItems.Concat(q.RewardChoice).Concat(q.Give))
                if (db.Item(it[0].ToString()) == null) Bad($"{Q}: item {it[0]} (dado/recompensa) não existe");
        }

        Console.WriteLine("== quests: jogando cada classe do nível 1 ao fim");
        var classes = new Dictionary<string, object>();
        foreach (int cls in db.CreatableClasses.OrderBy(x => x))
        {
            var path = PlayClass(db, cls);
            classes[cls.ToString()] = path;
        }
        report["classes"] = classes;
        // zonas de upar por faixa de nível (para o guia)
        var spots = new List<object>();
        foreach (var m in PlayMaps(db))
            foreach (var g in m.Spawns.Where(s => db.Monsters.ContainsKey(s.MonsterId)).GroupBy(s => db.Monsters[s.MonsterId].Name))
            {
                var d = g.Select(s => db.Monsters[s.MonsterId]).OrderBy(x => x.Level).First();
                spots.Add(new Dictionary<string, object> { ["map"] = m.Id, ["map_name"] = m.Name, ["monster"] = d.Name, ["level"] = d.Level, ["elite"] = d.Elite, ["count"] = g.Sum(s => s.Count), ["high"] = m.HighZone, ["min_level"] = m.MinLevel });
            }
        report["spots"] = spots;
        var maps = new List<object>();
        foreach (var m in PlayMaps(db))
            maps.Add(new Dictionary<string, object> { ["id"] = m.Id, ["name"] = m.Name, ["high"] = m.HighZone, ["min_level"] = m.MinLevel, ["port"] = m.Port != null,
                ["npcs"] = m.Npcs.Select(n => db.Npcs.GetValueOrDefault(n.Npc)?.Name ?? "?").Distinct().ToList() });
        report["maps"] = maps;
    }

    static Dictionary<string, object> PlayClass(GameDb db, int cls)
    {
        var g = db.Genders["man"];
        var c = Character.Create(db, "Prog" + cls, "man", cls, g.Faces[0], g.Hairs[0]);
        var w = new World { Db = db, C = c };
        w.Go(c.MapId);
        var steps = new List<object>();
        string cname = db.Classes[cls].Name;
        int done = 0, kills = 0, grinds = 0;
        var tried = new HashSet<int>();
        int guard = 0;
        while (guard++ < 2000)
        {
            // promoção nos níveis de estágio (mestre de skills; o exame do 2º estágio é quest)
            var next = c.NextClass(db);
            if (next != null && c.Level >= ClassDef.PromoteLevel(next.Tier) && next.Tier > 2)
            {
                var why = w.Sim.CmdPromote();
                if (why == "") steps.Add(Ev("promote", c, $"{next.Name}"));
            }
            var avail = db.Quests.Values.Where(q => !tried.Contains(q.Id) && w.Sim.StateOf(q.Id) == Simulation.QuestState.Available)
                          .OrderBy(q => q.MinLevel).ThenBy(q => q.Id).FirstOrDefault();
            if (avail == null)
            {
                // nenhuma quest agora: a próxima que a classe pode fazer pede nível maior? upa até lá
                var blocked = db.Quests.Values.Where(q => !tried.Contains(q.Id) && !c.QuestDone.Contains(q.Id) && q.ClassOk(cls) && q.MinLevel > c.Level
                                                          && (q.Prev == 0 || !db.Quests.ContainsKey(q.Prev) || c.QuestDone.Contains(q.Prev)))
                              .OrderBy(q => q.MinLevel).FirstOrDefault();
                int target = blocked?.MinLevel ?? 0;
                // depois das quests: segue upando até 100 pelos mapas (para o guia)
                if (target == 0) target = Math.Min(100, ((c.Level / 10) + 1) * 10);
                if (c.Level >= 100) break;
                var spot = Grind(w, target, steps, ref kills);
                grinds++;
                if (spot == null) { Bad($"{cname}: sem lugar para upar do nível {c.Level} ao {target}"); break; }
                continue;
            }
            tried.Add(avail.Id);
            var res = DoQuest(w, avail, steps, ref kills);
            if (res == "") done++;
            else Bad($"{cname}: quest {avail.Id} \"{avail.Title}\" (nível {avail.MinLevel}): {res}");
            // limpa o inventário (vende o que não é de quest)
            var keep = new HashSet<string>(c.QuestActive.Keys.Where(db.Quests.ContainsKey).SelectMany(k => db.Quests[k].Steps.SelectMany(s => s.Pairs.Select(p => p[0].ToString()))));
            c.Inventory.RemoveAll(x => !keep.Contains(x) && db.Item(x)?.IsEquip == true);
        }
        int classQuests = db.Quests.Values.Count(q => q.ClassOk(cls));
        var never = db.Quests.Values.Where(q => q.ClassOk(cls) && !c.QuestDone.Contains(q.Id) && !tried.Contains(q.Id)).ToList();
        foreach (var q in never) Bad($"{cname}: a quest {q.Id} \"{q.Title}\" (nível {q.MinLevel}, anterior {q.Prev}) nunca ficou disponível");
        Console.WriteLine($"  {cname}: {done}/{classQuests} quests feitas, nível final {c.Level} ({db.Classes[c.ClassId].Name}), {kills} monstros, {grinds} paradas para upar");
        return new Dictionary<string, object> { ["class"] = cname, ["final_class"] = db.Classes[c.ClassId].Name, ["done"] = done, ["total"] = classQuests, ["steps"] = steps };
    }

    static Dictionary<string, object> Ev(string kind, Character c, string text, Dictionary<string, object> extra = null)
    {
        var d = new Dictionary<string, object> { ["kind"] = kind, ["level"] = c.Level, ["class_id"] = c.ClassId, ["text"] = text };
        if (extra != null) foreach (var kv in extra) d[kv.Key] = kv.Value;
        return d;
    }

    /// <summary>Upa no melhor lugar para o nível: monstros de nível ≈ o do personagem (elites só nas zonas altas).
    /// Cada lugar novo é testado com um abate de verdade; o resto da EXP é contado pela tabela (abates necessários).</summary>
    static readonly HashSet<string> tested = new HashSet<string>();
    static MapDef Grind(World w, int target, List<object> steps, ref int kills)
    {
        var db = w.Db; var c = w.C;
        int start = c.Level; long total = 0;
        var used = new Dictionary<string, long>();
        MapDef last = null;
        while (c.Level < target && c.Level < db.MaxLevel)
        {
            int L = c.Level;
            var cand = PlayMaps(db).Where(m => !m.HighZone || m.MinLevel <= L)
                .SelectMany(m => m.Spawns.Where(s => db.Monsters.ContainsKey(s.MonsterId)).Select(s => (m, d: db.Monsters[s.MonsterId], s.Count)))
                .Where(x => (!x.d.Elite || x.m.HighZone) && x.d.Level <= L + 3)
                .OrderBy(x => Math.Abs(x.d.Level - (L + 1))).ThenByDescending(x => x.Count).FirstOrDefault();
            if (cand.m == null) return null;
            string key = $"{cand.m.Name}|{cand.d.Name}|{cand.d.Level}";
            if (tested.Add(key) && !KillOne(w, cand.d.Id)) { Bad($"upar: {cand.d.Name} não foi encontrado em {cand.m.Name}"); return null; }
            if (c.Level != L) continue;   // o abate de teste já subiu de nível
            long need = db.ExpNeeded(L) - c.Exp;
            int per = Math.Max(1, (int)Math.Round(w.Sim.Reward(cand.d.Level).exp * db.ExpRate(L)));   // como no jogo (GiveReward)
            long n = (need + per - 1) / per;
            c.AddExp(db, n * per);
            total += n; kills += (int)Math.Min(int.MaxValue, n);
            used[key] = used.TryGetValue(key, out var k) ? k + n : n;
            last = cand.m;
        }
        w.Sim.Recalc(w.P);
        steps.Add(Ev("grind", c, $"upar {start}→{c.Level}", new Dictionary<string, object>
        {
            ["from"] = start, ["to"] = c.Level, ["kills"] = total,
            ["spots"] = used.Select(x => (object)(x.Key + "|" + x.Value)).ToList(),
        }));
        return last ?? db.Maps[c.MapId];
    }

    static string DoQuest(World w, QuestDef q, List<object> steps, ref int kills)
    {
        var db = w.Db; var c = w.C;
        int lv0 = c.Level;
        if (!w.ToNpc(q.Giver)) return $"quem dá a quest ({db.Npcs.GetValueOrDefault(q.Giver)?.Name}) não está em nenhum mapa";
        int giverMap = w.Sim.Map.Id;
        var why = w.Sim.CmdQuestAccept(q.Id);
        if (why != "") return "não aceitou: " + why;
        var targets = new List<object>();
        int guard = 0;
        foreach (var s in q.Steps)
        {
            switch (s.Type)
            {
                case "kill":
                    for (int i = 0; i < s.Pairs.Count; i++)
                    {
                        var pr = s.Pairs[i];
                        string id = pr[0].ToString();
                        var wh = WhereMonster(db, id).Select(x => x.map.Name).Distinct().ToList();
                        targets.Add($"derrotar {pr[1]} {db.Monsters.GetValueOrDefault(id)?.Name} ({string.Join(", ", wh)})");
                        int ci = q.Steps.TakeWhile(x => x != s).Sum(x => x.Type == "kill" ? x.Pairs.Count : (x.Type == "streak" || x.Type == "gauge" || x.Type == "use_skill") ? 1 : 0) + i;
                        while (c.QuestActive.TryGetValue(q.Id, out var cnt) && cnt[ci] < pr[1] && guard++ < 500)
                        {
                            if (!KillOne(w, id)) return $"não achou {db.Monsters.GetValueOrDefault(id)?.Name} para derrotar (nível {c.Level})";
                            kills++;
                        }
                    }
                    break;
                case "collect":
                    foreach (var pr in s.Pairs)
                    {
                        string id = pr[0].ToString();
                        var mons = s.From.TryGetValue(pr[0], out var ms) ? ms : new List<int>();
                        var wh = mons.SelectMany(x => WhereMonster(db, x.ToString())).Select(x => $"{x.def.Name} em {x.map.Name}").Distinct().ToList();
                        targets.Add($"juntar {pr[1]} {db.Item(id)?.Name} ({string.Join(", ", wh)})");
                        int tries = 0;
                        if (mons.Count == 0)
                        {
                            // de ponto de coleta (lenha): coleta de verdade nos mapas onde ele nasce
                            var cmaps = PlayMaps(db).Where(m => m.Collect.Any(a => db.Collects.TryGetValue(a.Collect, out var cd) && cd.Item == id)).ToList();
                            targets[targets.Count - 1] = $"coletar {pr[1]} {db.Item(id)?.Name} nos pontos de coleta ({string.Join(", ", cmaps.Select(m => m.Name))})";
                            foreach (var cm in cmaps)
                            {
                                w.Go(cm.Id);
                                for (int k = 0; k < 200 && c.Inventory.Count(x => x == id) < pr[1]; k++)
                                {
                                    var node = w.Sim.Entities.Values.OfType<CollectNode>().Where(n => n.Def.Item == id).OrderBy(n => n.Dist(w.P)).FirstOrDefault();
                                    if (node == null) { w.Tick(300); continue; }
                                    w.Place(node.X + 0.8f, node.Z);
                                    w.Sim.CmdInteract(node.Id);
                                    for (int i = 0; i < 30 * 12 && w.P.Action != "idle" || i < 5; i++) w.Sim.Tick(1 / 30f);
                                    w.Sim.Events.Clear();
                                }
                                if (c.Inventory.Count(x => x == id) >= pr[1]) break;
                            }
                            if (c.Inventory.Count(x => x == id) < pr[1]) return $"{db.Item(id)?.Name}: só {c.Inventory.Count(x => x == id)}/{pr[1]} nos pontos de coleta";
                            continue;
                        }
                        while (c.Inventory.Count(x => x == id) < pr[1] && tries++ < 400)
                        {
                            var mid = mons.Select(x => x.ToString()).FirstOrDefault(x => WhereMonster(db, x).Any());
                            if (mid == null || !KillOne(w, mid)) return $"não achou o monstro que dá {db.Item(id)?.Name}";
                            kills++;
                        }
                        if (c.Inventory.Count(x => x == id) < pr[1]) return $"{db.Item(id)?.Name}: só {c.Inventory.Count(x => x == id)}/{pr[1]} depois de {tries} monstros (chance {s.Chance}%)";
                    }
                    break;
                case "deliver":
                    foreach (var pr in s.Pairs)
                    {
                        string id = pr[0].ToString();
                        int have = c.Inventory.Count(x => x == id);
                        if (have >= pr[1]) { targets.Add($"levar {db.Item(id)?.Name} a {db.Npcs.GetValueOrDefault(s.Npc != 0 ? s.Npc : q.End)?.Name}"); continue; }
                        var seller = db.Npcs.Values.FirstOrDefault(n => n.Shop.Contains(id));
                        if (seller != null)
                        {
                            targets.Add($"comprar {pr[1]} {db.Item(id)?.Name} ({seller.Name}) e levar a {db.Npcs.GetValueOrDefault(q.End)?.Name}");
                            w.ToNpc(seller.Id);
                            c.Gold += (long)(db.Item(id).Price + 10) * pr[1];
                            for (int k = have; k < pr[1]; k++) { var b = w.Sim.CmdBuy(id); if (b != "") return $"não comprou {db.Item(id)?.Name}: {b}"; }
                        }
                        else return $"pede {db.Item(id)?.Name} ×{pr[1]}, tem {have}, e não há quem venda";
                    }
                    break;
                case "talk":
                    targets.Add($"falar com {db.Npcs.GetValueOrDefault(s.Npc)?.Name}");
                    if (!w.ToNpc(s.Npc)) return $"falar com {db.Npcs.GetValueOrDefault(s.Npc)?.Name}, que não está em nenhum mapa";
                    break;
                case "streak":
                    targets.Add($"sequência de {s.Count} abates");
                    w.Sim.Bump("streak", s.Count);
                    break;
                case "gauge":
                    targets.Add($"barra de combate no estágio {s.Count}");
                    w.Sim.Bump("gauge", s.Count);
                    break;
                case "use_skill":
                    targets.Add("usar uma skill");
                    w.Sim.Bump("use_skill", 1);
                    break;
                case "enemy": case "duel":
                    targets.Add(s.Type == "duel" ? "desafiar para duelo" : "registrar um inimigo");
                    break;
            }
        }
        if (w.Sim.StateOf(q.Id) != Simulation.QuestState.Ready) return "fez tudo e não ficou pronta: " + string.Join(" · ", w.Sim.QuestProgress(q));
        if (!w.ToNpc(q.End)) return $"quem recebe ({db.Npcs.GetValueOrDefault(q.End)?.Name}) não está em nenhum mapa";
        int endMap = w.Sim.Map.Id;
        long gold0 = c.Gold;
        why = w.Sim.CmdQuestComplete(q.Id);
        if (why != "") return "não entregou: " + why;
        steps.Add(Ev("quest", c, q.Title, new Dictionary<string, object>
        {
            ["id"] = q.Id, ["min_level"] = q.MinLevel, ["level_before"] = lv0,
            ["giver"] = db.Npcs.GetValueOrDefault(q.Giver)?.Name, ["giver_map"] = db.Maps[giverMap].Name,
            ["end"] = db.Npcs.GetValueOrDefault(q.End)?.Name, ["end_map"] = db.Maps[endMap].Name,
            ["exp"] = q.RewardExp, ["gold"] = q.RewardGold, ["promote"] = q.Promote,
            ["rewards"] = q.RewardItems.Concat(q.RewardChoice).Select(i => db.Item(i[0].ToString())?.Name ?? "?").ToList(),
            ["targets"] = targets,
        }));
        return "";
    }
}
