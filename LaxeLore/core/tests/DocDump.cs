using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

/// <summary>
/// Extrato para a documentação completa (dotnet run -- ../.. --docdump saida.json): mapas e zonas com monstros,
/// monstros (origem dos atributos, vida, dano, EXP), classes e estágios, skills por classe, missões, curva de EXP,
/// receitas, combinações e lojas. LaxeLore_Toolkit/tools/build_full_docs.py transforma em docs/DOCUMENTACAO.md.
/// </summary>
static class DocDump
{
    public static int Run(string root, GameDb db, string outPath)
    {
        var o = new Dictionary<string, object>();
        o["maps"] = db.Maps.Values.OrderBy(m => m.GmOnly).ThenBy(m => m.MinLevel).ThenBy(m => m.Id).Select(m => (object)new Dictionary<string, object>
        {
            ["id"] = m.Id, ["name"] = m.Name, ["min_level"] = m.MinLevel, ["high_zone"] = m.HighZone, ["gm_only"] = m.GmOnly,
            ["port"] = m.Port != null, ["npcs"] = m.Npcs.Count, ["collect"] = m.Collect.Count,
            ["spawns"] = m.Spawns.Where(s => db.Monsters.ContainsKey(s.MonsterId)).GroupBy(s => s.MonsterId)
                .Select(g => (object)new Dictionary<string, object> { ["id"] = g.Key, ["count"] = g.Sum(x => x.Count) }).ToList(),
        }).ToList();
        o["monsters"] = db.Monsters.Values.OrderBy(m => m.Level).ThenBy(m => m.Id).Select(m =>
        {
            var eq = new Dictionary<string, string>();
            foreach (var kv in m.Equip) if (db.Items.ContainsKey(kv.Value)) eq[kv.Key] = kv.Value;
            var sh = LaxeLore.Core.Rules.Formulas.MakeMonster(db, m, eq);
            var rw = db.MonsterReward.TryGetValue(m.Level, out var x) ? (exp: x.Item1, gold: x.Item2) : (exp: 10 + m.Level * 4, gold: 5 + m.Level * 2);
            return (object)new Dictionary<string, object>
            {
                ["id"] = m.Id, ["name"] = m.Name, ["level"] = m.Level, ["elite"] = m.Elite, ["boss"] = m.IsBoss, ["dummy"] = m.IsDummy,
                ["hp"] = (int)sh.MaxHp, ["dmg"] = $"{sh.DmgMin:0}-{sh.DmgMax:0}", ["def"] = (int)sh.Defense, ["exp"] = rw.exp, ["gold"] = rw.gold,
                ["maps"] = db.Maps.Values.Where(mp => mp.Spawns.Any(s => s.MonsterId == m.Id)).Select(mp => (object)mp.Name).ToList(),
            };
        }).ToList();
        o["classes"] = Enumerable.Range(1, 8).Select(b => (object)new Dictionary<string, object>
        {
            ["base"] = b, ["tiers"] = Enumerable.Range(0, 5).Select(t => db.Classes.TryGetValue(b + 8 * t, out var c) ? (object)c.Name : "").ToList(),
            ["tribe"] = db.Classes[b].Tribe, ["attrs"] = db.Classes[b].Attrs.Select(x => (object)x).ToList(),
            ["uses2008"] = GameDb.Classes2008.Contains(b),
            ["skills"] = new Character { ClassId = b + 32, Level = 100 }.AvailableSkills(db).OrderBy(s => s.Tier).ThenBy(s => s.Id).Select(s => (object)new Dictionary<string, object>
            {
                ["id"] = s.Id, ["name"] = s.Name, ["tier"] = s.Tier, ["type"] = s.Type, ["era"] = s.Is2008 ? 2008 : 2007, ["max"] = s.MaxLevel,
                ["req"] = s.At(1).ReqLevel,
            }).ToList(),
        }).ToList();
        o["common_skills"] = db.Skills.Values.Where(s => s.ClassId == 0).OrderBy(s => s.Id).Select(s => (object)new Dictionary<string, object> { ["id"] = s.Id, ["name"] = s.Name, ["type"] = s.Type, ["gauge"] = s.IsGauge }).ToList();
        o["quests"] = db.Quests.Values.OrderBy(q => q.MinLevel).ThenBy(q => q.Id).Select(q => (object)new Dictionary<string, object>
        {
            ["id"] = q.Id, ["title"] = q.Title, ["level"] = q.MinLevel, ["class"] = q.Class, ["promote"] = q.Promote,
            ["giver"] = db.Npcs.TryGetValue(q.Giver, out var n) ? n.Name : "", ["steps"] = q.Steps.Select(s => (object)s.Type).ToList(),
            ["exp"] = q.RewardExp, ["gold"] = q.RewardGold,
        }).ToList();
        o["exp"] = Enumerable.Range(1, 99).Select(l => (object)new Dictionary<string, object> { ["level"] = l, ["need"] = db.ExpNeeded(l), ["rate"] = db.ExpRate(l) }).ToList();
        o["recipes"] = db.Recipes.Values.GroupBy(r => r.Group).Select(g => (object)new Dictionary<string, object> { ["group"] = g.Key, ["count"] = g.Count() }).ToList();
        o["combinations"] = db.Combinations.Select(r => (object)new Dictionary<string, object> { ["in"] = db.Item(r.In)?.Name, ["count"] = r.Count, ["out"] = db.Item(r.Out)?.Name, ["level"] = r.Level }).ToList();
        o["npcs"] = db.Npcs.Count;
        File.WriteAllText(outPath, Json.Write(o, true));
        Console.WriteLine($"extrato: {db.Maps.Count} mapas, {db.Monsters.Count} monstros, {db.Quests.Count} missões → {outPath}");
        return 0;
    }
}
