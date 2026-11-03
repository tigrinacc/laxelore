using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;
using LaxeLore.Core.World;

/// <summary>
/// Auditoria (dotnet run -- ../.. --audit): todas as skills ativas de todas as classes e estágios são usadas de verdade
/// contra um monstro; e a colisão de todos os mapas (NPCs, chegadas, monstros, coleta e caminhos até eles).
/// </summary>
static class Audit
{
    static int fails;
    static readonly List<string> problems = new List<string>();
    static void Bad(string s) { problems.Add(s); fails++; }

    public static int Run(string root, GameDb db)
    {
        Skills(root, db);
        Maps(root, db);
        Console.WriteLine();
        foreach (var p in problems) Console.WriteLine("  PROBLEMA " + p);
        Console.WriteLine($"\nAUDITORIA: {(fails == 0 ? "SEM PROBLEMAS" : fails + " problemas")}");
        return fails == 0 ? 0 : 1;
    }

    static TerrainGrid Grid(string root, MapDef m) => TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{m.Folder}.grid")));

    // ------------------------------------------------------------------ skills
    static void Skills(string root, GameDb db)
    {
        Console.WriteLine("== skills: todas as ativas de cada classe e estágio");
        var map = db.Maps[40002];
        var grid = Grid(root, map);
        int used = 0, total = 0;
        foreach (var cls in db.Classes.Values.OrderBy(c => c.Id))
        {
            var baseCls = db.Classes[cls.BaseClass];
            var c = Character.Create(db, "Audit" + cls.Id, "man", baseCls.Id, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            FullCharacter.Apply(db, c);
            c.ClassId = cls.Id;
            c.Level = Math.Max(c.Level, ClassDef.PromoteLevel(cls.Tier));
            c.Skills.Clear();
            foreach (var s in c.AvailableSkills(db)) c.Skills[s.Id] = s.MaxLevel;
            var sim = new Simulation(db, map, grid, 7);
            var zone = map.Spawns.First(z => db.Monsters[z.MonsterId].Level >= 20);
            c.X = (zone.X1 + zone.X2) / 2; c.Z = (zone.Z1 + zone.Z2) / 2;
            var p = sim.AddPlayer(c);
            p.God = true;
            var actives = c.AvailableSkills(db).Where(s => !s.IsPassive && !s.IsGauge).ToList();
            foreach (var s in actives)
            {
                total++;
                // arma certa para a skill (o personagem full leva as outras no inventário)
                if (s.Is2008 && !Formulas.WeaponOk(s.WeaponMask, c.Weapon(db), db.Item(c.Equip.TryGetValue("shield", out var sh) ? sh : null)))
                {
                    var w = db.Items.Values.Where(i => i.Slot == "weapon" && i.Model != "" && i.Icon != "" && i.ReqLevel <= c.Level && Formulas.WeaponOk(s.WeaponMask, i, null))
                        .OrderByDescending(i => i.ReqLevel).FirstOrDefault();
                    if (w == null) { Bad($"{cls.Name}: {s.Name} ({s.Id}) pede {Formulas.WeaponNames(s.WeaponMask)} e não há arma assim"); continue; }
                    c.Equip["weapon"] = w.Id; if (w.TwoHanded) c.Equip.Remove("shield");
                    sim.Recalc(p);
                }
                // skills de 2007: arma (ou escudo) que a tabela pede
                if (!s.Is2008 && Formulas.Weapon2007(s, c.Weapon(db), db.Item(c.Equip.TryGetValue("shield", out var sh7) ? sh7 : null)) is string need7 && need7 != "")
                {
                    var shield = db.Items.Values.Where(i => i.Slot == "shield" && i.Icon != "" && i.ReqLevel <= c.Level).OrderByDescending(i => i.ReqLevel).FirstOrDefault();
                    var w = db.Items.Values.Where(i => i.Slot == "weapon" && i.Model != "" && i.Icon != "" && i.ReqLevel <= c.Level && !i.TwoHanded && Formulas.Weapon2007(s, i, shield) == "")
                              .OrderByDescending(i => i.ReqLevel).FirstOrDefault()
                         ?? db.Items.Values.Where(i => i.Slot == "weapon" && i.Model != "" && i.Icon != "" && i.ReqLevel <= c.Level && Formulas.Weapon2007(s, i, null) == "")
                              .OrderByDescending(i => i.ReqLevel).FirstOrDefault();
                    if (w == null) { Bad($"{cls.Name}: {s.Name} ({s.Id}) pede {need7} e não há arma assim"); continue; }
                    c.Equip["weapon"] = w.Id;
                    if (!w.TwoHanded && shield != null) c.Equip["shield"] = shield.Id; else c.Equip.Remove("shield");
                    sim.Recalc(p);
                }
                // monstro vivo perto
                var m = sim.Entities.Values.OfType<MonsterEntity>().Where(x => !x.Dead).OrderBy(x => x.Dist(p)).FirstOrDefault();
                if (m == null) { Bad("sem monstro para testar"); break; }
                if (m.Dist(p) > 1.6f) { p.X = m.X + 1.2f; p.Z = m.Z; p.Y = grid.HeightAt(p.X, p.Z); }
                m.Hp = m.Sheet.MaxHp; m.StunT = 0;
                p.Mp = p.Sheet.MaxMp; p.Hp = p.Sheet.MaxHp; p.Cooldowns.Clear();
                p.Action = "idle"; p.Target = null; p.PendingSkill = 0; p.Path.Clear();
                sim.Events.Clear();
                float mp0 = p.Mp;
                string why;
                try { why = sim.CmdSkill(s.Id, m.Id); }
                catch (Exception e) { Bad($"{cls.Name}: {s.Name} ({s.Id}) erro ao usar: {e.Message}"); continue; }
                if (why != "") { Bad($"{cls.Name}: {s.Name} ({s.Id}) recusada: {why}"); continue; }
                bool cast = false;
                try
                {
                    for (int i = 0; i < 30 * 6; i++)
                    {
                        sim.Tick(1 / 30f);
                        if (p.Action == "skill") cast = true;
                        if (cast && p.Action != "skill") break;
                    }
                }
                catch (Exception e) { Bad($"{cls.Name}: {s.Name} ({s.Id}) erro durante a skill: {e.GetType().Name} {e.Message}"); continue; }
                bool did = sim.Events.Any(e => e.Type == EvType.Hit || e.Type == EvType.Effect || e.Type == EvType.BuffStart || e.Type == EvType.Message);
                if (cast && !did) Console.WriteLine($"    debug {cls.Name} {s.Name}: dist {m.Dist(p):0.0} alvo {(p.Target as MonsterEntity)?.Id} m {m.Id} mDead {m.Dead} eventos {string.Join(",", sim.Events.Select(e => e.Type))} arma {db.Item(c.Equip["weapon"])?.Kind} {c.Equip["weapon"]} alcance {p.Sheet.Range:0.0}");
                if (!cast) Bad($"{cls.Name}: {s.Name} ({s.Id}, {s.Type}) não saiu (ação {p.Action})");
                else if (p.Action == "skill") Bad($"{cls.Name}: {s.Name} ({s.Id}) travou o personagem na animação");
                else if (!did) Bad($"{cls.Name}: {s.Name} ({s.Id}, {s.Type}) saiu sem efeito nenhum");
                else if (p.Mp >= mp0 && s.At(s.MaxLevel).Mp > 0 && !p.God) Bad($"{cls.Name}: {s.Name} não gastou MP");
                else used++;
            }
        }
        Console.WriteLine($"  {used}/{total} usos de skill funcionaram (40 classes × estágios)");
    }

    // ------------------------------------------------------------------ colisão
    static void Maps(string root, GameDb db)
    {
        Console.WriteLine("== colisão: todos os mapas");
        foreach (var m in db.Maps.Values.OrderBy(m => m.Id))
        {
            var g = Grid(root, m);
            int walk = 0;
            for (int y = 0; y < g.Height; y++) for (int x = 0; x < g.Width; x++) if (g.WalkableCell(x, y)) walk++;
            // ponto de partida: chegada do navio, entrada da zona ou centro
            (float x, float z) start;
            if (m.Port != null) start = g.CellCenter(m.Port.ArrivalX, m.Port.ArrivalY);
            else if (m.Entry != null) start = g.CellCenter(m.Entry[0], m.Entry[1]);
            else { var n = g.NearestWalkableAnywhere(g.Width / 2, g.Height / 2); start = g.CellCenter(n.x, n.y); }
            string where = m.Port != null ? "chegada do navio" : m.Entry != null ? "entrada" : "centro";
            if (!g.Walkable(start.x, start.z)) Bad($"{m.Name}: {where} cai fora do chão");
            int npcBad = 0, npcFar = 0;
            foreach (var n in m.Npcs)
            {
                var c = g.CellCenter(n.CellX, n.CellY);
                var near = g.NearestWalkable(n.CellX, n.CellY, 3);
                if (near.x < 0) { npcBad++; continue; }
                var nc = g.CellCenter(near.x, near.y);
                if (g.FindPath(start.x, start.z, nc.x, nc.z, 400000).Count == 0 && Dist(start, nc) > 2) npcFar++;
            }
            if (npcBad > 0) Bad($"{m.Name}: {npcBad} NPCs sem chão por perto");
            if (npcFar > 0) Bad($"{m.Name}: {npcFar} NPCs que não dá para alcançar a pé a partir da {where}");
            int zoneBad = 0, zoneFar = 0, zones = 0;
            foreach (var s in m.Spawns.GroupBy(s => (s.X1, s.Z1)).Select(gr => gr.First()))
            {
                zones++;
                var cell = g.CellOf((s.X1 + s.X2) / 2, (s.Z1 + s.Z2) / 2);
                var near = g.NearestWalkable(cell.x, cell.y, 8);
                if (near.x < 0) { zoneBad++; continue; }
                if (zones % 7 == 0)   // amostra do caminho (os mapas grandes têm centenas de zonas)
                {
                    var nc = g.CellCenter(near.x, near.y);
                    if (g.FindPath(start.x, start.z, nc.x, nc.z, 400000).Count == 0 && Dist(start, nc) > 2) zoneFar++;
                }
            }
            if (zoneBad > 0) Bad($"{m.Name}: {zoneBad}/{zones} grupos de monstros nascem sem chão");
            if (zoneFar > 0) Bad($"{m.Name}: {zoneFar} grupos de monstros (amostra) inalcançáveis a pé");
            int colBad = m.Collect.Count(a => g.NearestWalkable((a.X1 + a.X2) / 2, (a.Y1 + a.Y2) / 2, 3).x < 0);
            if (colBad > 0) Bad($"{m.Name}: {colBad} pontos de coleta sem chão");
            // monstros de verdade: andam e voltam sem sair do chão
            var sim = new Simulation(db, m, g, 3);
            for (int i = 0; i < 30 * 20; i++) sim.Tick(1 / 30f);
            int off = sim.Entities.Values.OfType<MonsterEntity>().Count(x => !g.Walkable(x.X, x.Z));
            int mons = sim.Entities.Values.OfType<MonsterEntity>().Count();
            if (off > mons / 50 + 1) Bad($"{m.Name}: {off}/{mons} monstros fora do chão depois de 20 s");
            Console.WriteLine($"  {m.Name}: chão {walk * 100.0 / (g.Width * g.Height):0}% da grade, {m.Npcs.Count} NPCs, {zones} grupos de monstros, {m.Collect.Count} coletas, {off}/{mons} fora do chão");
        }
    }

    static float Dist((float x, float z) a, (float x, float z) b) => (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));
}
