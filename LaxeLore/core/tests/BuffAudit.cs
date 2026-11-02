using System;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;
using LaxeLore.Core.World;

/// <summary>Usa cada skill de fortalecimento de cada classe e confere se ela entra na lista de buffs ativos.</summary>
static class BuffAudit
{
    public static int Run(string root, GameDb db)
    {
        var map = db.Maps[40002];
        var grid = TerrainGrid.Load(System.IO.File.ReadAllBytes(System.IO.Path.Combine(root, "assets/maps/" + map.Folder + ".grid")));
        int bad = 0, ok = 0;
        var seen = new System.Collections.Generic.HashSet<int>();
        foreach (var cls in db.Classes.Values.OrderBy(c => c.Id))
        {
            var c = Character.Create(db, "B" + cls.Id, "man", cls.BaseClass, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            FullCharacter.Apply(db, c);
            c.ClassId = cls.Id; c.Level = Math.Max(c.Level, ClassDef.PromoteLevel(cls.Tier));
            c.Skills.Clear();
            foreach (var s in c.AvailableSkills(db)) c.Skills[s.Id] = s.MaxLevel;
            var sim = new Simulation(db, map, grid, 7);
            var p = sim.AddPlayer(c); p.God = true;
            foreach (var s in c.AvailableSkills(db).Where(s => !s.IsPassive && !s.IsGauge && (s.Type == "buff" || s.Type == "self_buff" || (s.Type == "target" && !s.Name.ToLower().Contains("heal")))))
            {
                if (!seen.Add(s.Id)) continue;
                if (new[] { 522, 531, 544, 832, 851, 10809 }.Contains(s.Id)) continue;   // efeito na hora (cura, troca HP por MP, limpeza): não é buff
                // arma/escudo que a skill pede
                var sh = db.Items.Values.Where(i => i.Slot == "shield" && i.Icon != "" && i.ReqLevel <= c.Level).OrderByDescending(i => i.ReqLevel).FirstOrDefault();
                var w = db.Items.Values.Where(i => i.Slot == "weapon" && i.Model != "" && i.ReqLevel <= c.Level && (s.Is2008 ? Formulas.WeaponOk(s.WeaponMask, i, sh) : Formulas.Weapon2007(s, i, sh) == ""))
                          .OrderBy(i => i.TwoHanded).ThenByDescending(i => i.ReqLevel).FirstOrDefault();
                if (w != null) { c.Equip["weapon"] = w.Id; if (!w.TwoHanded && sh != null) c.Equip["shield"] = sh.Id; else c.Equip.Remove("shield"); sim.Recalc(p); }
                p.Buffs.Clear(); p.HiddenT = 0; p.InvincibleT = 0; p.Cooldowns.Clear(); p.Action = "idle"; p.Mp = p.Sheet.MaxMp;
                sim.Events.Clear();
                string why = sim.CmdSkill(s.Id, p.Id);
                for (int i = 0; i < 30 * 6 && p.Action != "idle" || i < 3; i++) sim.Tick(1 / 30f);
                bool shown = p.Buffs.Any(b => b.Left > 0) || p.InvincibleT > 0 || p.HiddenT > 0;
                string msg = string.Join(" | ", sim.Events.Where(e => e.Type == EvType.Message).Select(e => e.Text));
                if (!shown) { bad++; Console.WriteLine($"  SEM BUFF  {cls.Name}: {s.Name} ({s.Id}, {s.Type}, 2008={s.Is2008}) {why} {msg}"); }
                else ok++;
            }
        }
        // grupos que não acumulam
        {
            var c = Character.Create(db, "Forma", "woman", 6, db.Genders["woman"].Faces[0], db.Genders["woman"].Hairs[0]);
            FullCharacter.Apply(db, c);
            foreach (var id in new[] { 631, 632 }) c.Skills[id] = db.Skills[id].MaxLevel;
            var sim = new Simulation(db, map, grid, 7);
            var p = sim.AddPlayer(c); p.God = true;
            foreach (var id in new[] { 631, 632 })
            {
                p.Cooldowns.Clear(); p.Action = "idle";
                sim.CmdSkill(id, p.Id);
                for (int i = 0; i < 30 * 6 && p.Action != "idle" || i < 3; i++) sim.Tick(1 / 30f);
            }
            bool one = p.Buffs.Count(b => b.SkillId == 631 || b.SkillId == 632) == 1 && p.Buffs.Any(b => b.SkillId == 632);
            Console.WriteLine($"  {(one ? "OK  " : "FALHA")} Hawk Form e Wolf Form não acumulam (fica a última)");
            if (!one) bad++;
        }
        Console.WriteLine($"buffs: {ok} aparecem, {bad} não");
        return bad == 0 ? 0 : 1;
    }
}
