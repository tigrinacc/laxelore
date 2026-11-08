using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;
using LaxeLore.Core.World;

/// <summary>
/// Tempo de caça (dotnet run -- ../.. --killtime): personagem de cada classe no nível N, com o melhor equipamento
/// até o nível, atributos no perfil da classe e skills de dano do estágio, caça monstros do seu nível no mapa
/// do guia (combate de verdade: andar, atacar, skills, levar dano). Mede segundos por abate, contando a ida até o
/// próximo monstro e o descanso para recuperar vida/mana.
/// </summary>
static class KillTime
{
    public static int Run(string root, GameDb db, string[] only = null)
    {
        if (only != null && only.Length == 2)
        {
            Debug = true;
            var gg = new Dictionary<int, TerrainGrid>();
            TerrainGrid GG(MapDef m) => gg.TryGetValue(m.Id, out var g) ? g : gg[m.Id] = TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{m.Folder}.grid")));
            foreach (var cl in only[0].Split(',')) foreach (var lv in only[1].Split(',')) Console.WriteLine($"{Measure(db, GG, int.Parse(cl), int.Parse(lv)):0.0} s/abate");
            return 0;
        }
        var grids = new Dictionary<int, TerrainGrid>();
        TerrainGrid G(MapDef m) => grids.TryGetValue(m.Id, out var g) ? g : grids[m.Id] = TerrainGrid.Load(File.ReadAllBytes(Path.Combine(root, $"assets/maps/{m.Folder}.grid")));
        var levels = new[] { 5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60, 65, 70, 75, 80, 85, 90, 95, 99 };
        Console.WriteLine("nível | " + string.Join(" | ", db.CreatableClasses.Select(c => db.Classes[c].Name)));
        var all = new Dictionary<int, List<double>>();
        foreach (int L in levels)
        {
            var row = new List<string>();
            foreach (int cls in db.CreatableClasses.OrderBy(x => x))
            {
                double s = Measure(db, G, cls, L);
                row.Add(double.IsNaN(s) ? "-" : s.ToString("0.0"));
                if (!all.ContainsKey(L)) all[L] = new List<double>();
                if (!double.IsNaN(s)) all[L].Add(s);
            }
            Console.WriteLine($"{L} | " + string.Join(" | ", row) + $" | média {all[L].DefaultIfEmpty(double.NaN).Average():0.0}");
        }
        return 0;
    }

    public static bool Debug;
    public static double Measure(GameDb db, Func<MapDef, TerrainGrid> G, int baseCls, int L)
    {
        var reasons = new Dictionary<string, int>();
        float rest = 0; int swings = 0; int hits = 0, skillsUsed = 0; long dmgSum = 0, dmgTaken = 0;
        var g = db.Genders["man"];
        var c = Character.Create(db, "T", "man", baseCls, g.Faces[0], g.Hairs[0]);
        int tier = L >= 80 ? 5 : L >= 60 ? 4 : L >= 40 ? 3 : L >= 20 ? 2 : 1;
        var cls = db.Classes[baseCls + 8 * (tier - 1)];
        c.ClassId = cls.Id; c.Level = L;
        c.Points = (L - 1) * cls.PointsPerLevel + (tier - 1) * Character.PromotePoints;
        var wts = db.Classes[baseCls].Attrs.Select(a => Math.Max(1, a - 9)).ToArray();
        int total = wts.Sum(), pool = c.Points;
        for (int i = 0; i < 5; i++) { int share = pool * wts[i] / total; c.Attrs[i] += share; c.Points -= share; }
        c.Equip.Clear(); c.Inventory.Clear();
        foreach (var id in FullCharacter.BestGear(db, db.Classes[baseCls], L)) c.Equip[db.Item(id).Slot] = id;
        foreach (var s in c.AvailableSkills(db)) c.Skills[s.Id] = Math.Max(1, Math.Min(s.MaxLevel, (L - s.Tier * 5) / 4 + 1));
        // lugar: monstros do nível (elites nas zonas altas do 40 em diante)
        var spot = db.Maps.Values.Where(m => !m.GmOnly && (!m.HighZone || m.MinLevel <= L) && (L < 40 ? !m.HighZone : m.HighZone))
            .SelectMany(m => m.Spawns.Where(s => db.Monsters.ContainsKey(s.MonsterId)).Select(s => (m, d: db.Monsters[s.MonsterId], s)))
            .Where(x => (L < 40 ? !x.d.Elite : x.d.Elite) && x.d.Level <= L + 1 && x.m.Spawns.Where(o => db.Monsters.TryGetValue(o.MonsterId, out var od) && od.Name == x.d.Name).Sum(o => o.Count) >= 5)
            .OrderBy(x => Math.Abs(x.d.Level - L)).ThenByDescending(x => x.s.Count).FirstOrDefault();
        if (spot.m == null) return double.NaN;
        var sim = new Simulation(db, spot.m, G(spot.m), 7);
        c.MapId = spot.m.Id; c.X = (spot.s.X1 + spot.s.X2) / 2; c.Z = (spot.s.Z1 + spot.s.Z2) / 2;
        var p = sim.AddPlayer(c);
        var dmgSkills = c.AvailableSkills(db).Where(s => !s.IsPassive && !s.IsGauge && (s.Type == "melee" || s.Type == "magic" || s.Type == "ranged" || s.Type == "melee_area" || s.Type == "throw_area"))
                         .OrderByDescending(s => s.Tier).ToList();
        string name = spot.d.Name;
        int kills = 0, deaths = 0; float t = 0, dt = 1 / 15f, tStart = 0;
        var per = new List<float>();
        MonsterEntity target = null;
        while (kills < 25 && t < 3600)
        {
            // alvo inalcançável (preso atrás de algo): desiste dele depois de 45 s
            if (target != null && t - tStart > 45) { target = null; p.Target = null; p.Path.Clear(); }
            float hp0 = p.Hp;
            sim.Tick(dt); t += dt;
            foreach (var ev in sim.Events) { if (ev.Type == EvType.Hit && ev.Entity == p.Id) swings++; if (ev.Type == EvType.Hit && ev.Entity == p.Id && ev.Hit.Hit) { hits++; dmgSum += ev.Hit.Damage; } }
            if (p.Hp < hp0) dmgTaken += (long)(hp0 - p.Hp);
            sim.Events.Clear();
            if (p.Dead || p.Hp <= 0) { deaths++; t += 30; p.Dead = false; p.Hp = p.Sheet.MaxHp; p.Mp = p.Sheet.MaxMp; p.Action = "idle"; target = null; continue; }
            // descansa quando a vida ou a mana cai (sem poção: tempo de regeneração)
            if (target == null && (p.Hp < p.Sheet.MaxHp * 0.4f || p.Mp < p.Sheet.MaxMp * 0.15f))
            {
                float hpRate = Math.Max(0.5f, Formulas.F.HpRegen + c.Attrs[3] * Formulas.F.HpRegenPerHealth);
                float mpRate = Math.Max(0.5f, Formulas.F.MpRegen + c.Attrs[2] * Formulas.F.MpRegenPerSpirit);
                float r = Math.Max((p.Sheet.MaxHp * 0.9f - p.Hp) / hpRate, (p.Sheet.MaxMp * 0.6f - p.Mp) / mpRate) * 0.25f;   // poções baratas encurtam
                t += r; rest += r;
                p.Hp = p.Sheet.MaxHp; p.Mp = p.Sheet.MaxMp;
            }
            if (target != null && (target.Dead || !sim.Entities.ContainsKey(target.Id))) { kills++; per.Add(t - tStart); target = null; }
            if (target == null)
            {
                target = sim.Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead && m.Def.Name == name).OrderBy(m => m.Dist(p)).FirstOrDefault();
                if (target == null) continue;
                tStart = t;
                sim.CmdAttack(target.Id);
                if (Debug && kills < 4) Console.WriteLine($"    alvo {target.Def.Name} a {p.Dist(target):0.0} m, caminho {sim.Grid.FindPath(p.X, p.Z, target.X, target.Z).Count} (sem limite {sim.Grid.FindPath(p.X, p.Z, target.X, target.Z, 2000000).Count}), livre no alvo {sim.Grid.Walkable(target.X, target.Z)}, livre no jogador {sim.Grid.Walkable(p.X, p.Z)}");
            }
            if (p.Action != "skill" && target != null && p.Dist(target) < 6)
            {
                bool cast = false;
                foreach (var sk in dmgSkills.Where(s => c.Skills.ContainsKey(s.Id) && (!p.Cooldowns.TryGetValue(s.Id, out var cdv) || cdv <= 0) && p.Mp >= s.At(c.Skills[s.Id]).Mp))
                {
                    var why = sim.CmdSkill(sk.Id, target.Id);
                    if (why == "") { skillsUsed++; cast = true; if (Debug && skillsUsed < 6) Console.WriteLine($"    cast {sk.Name}: ação {p.Action} pend {p.PendingSkill} dist {p.Dist(target):0.0} arma {c.Weapon(db)?.Kind}/{(c.Equip.TryGetValue("shield", out var sh) ? db.Item(sh)?.Kind : "-")} alcance {p.Sheet.Range}"); break; }
                    if (Debug) { reasons[$"{sk.Name}: {why}"] = reasons.TryGetValue($"{sk.Name}: {why}", out var rc) ? rc + 1 : 1; }
                }
                if (!cast && p.Target != target) sim.CmdAttack(target.Id);
            }
        }
        if (Debug) Console.WriteLine($"  {db.Classes[cls.Id].Name} nv{L} em {spot.m.Name} vs {name} (nv {spot.d.Level}, HP {spot.d.Id}): abates {kills} em {t:0}s, descanso {rest:0}s, mortes {deaths}, golpes {swings} acertos {hits} AR {p.Sheet.AttackRating:0} defMon {target?.Sheet.Defense ?? 0:0} ação {p.Action} t {p.ActionT:0.00}/{p.ActionLen:0.00} hits [{string.Join(",", p.HitTimes.Select(h => h.ToString("0.00")))}] idx {p.HitIndex} anim {p.Anim} alvo {(p.Target as MonsterEntity)?.Def.Name}@{(p.Target != null ? p.Dist(p.Target) : -1):0.0} dano médio {(hits > 0 ? dmgSum / hits : 0)} ({(kills > 0 ? (double)hits / kills : 0):0.0}/abate), skills {skillsUsed}, dano levado {dmgTaken}, HP {p.Sheet.MaxHp:0} MP {p.Sheet.MaxMp:0} dano {p.Sheet.DmgMin}-{p.Sheet.DmgMax} magia {p.Sheet.MagicPower:0} vel {p.Sheet.Speed}");
        if (Debug) Console.WriteLine("    recusas: " + string.Join("; ", reasons.OrderByDescending(r => r.Value).Take(6).Select(r => $"{r.Key} ×{r.Value}")) + " | skills de dano: " + string.Join(", ", dmgSkills.Select(d => $"{d.Name}({d.Type},nv{(c.Skills.TryGetValue(d.Id, out var sl) ? sl : 0)},mp{(c.Skills.ContainsKey(d.Id) ? d.At(c.Skills[d.Id]).Mp : 0)})")));
        if (per.Count == 0) return double.NaN;
        per.Sort();
        // mediana do abate + o tempo médio parado (descanso e mortes) repartido pelos abates
        float busy = per.Sum();
        return per[per.Count / 2] + Math.Max(0, t - busy - (per.Count < kills ? 0 : 0)) / Math.Max(1, per.Count) * 0 + (t - busy) / per.Count;
    }
}
