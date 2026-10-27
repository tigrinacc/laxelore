using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>
    /// Quadros de GIF de TODAS as skills ativas de cada classe (no último estágio, então inclui as do mestre) e do brilho
    /// de cada nível de refino por grupo de arma. Rodar com --fixed-fps 12:
    ///   xvfb-run godot --rendering-driver vulkan --resolution 640x360 --fixed-fps 12 -s tests/GifAll.cs -- skills 1 2 3 | refine
    /// Saída: screenshots/gifall/&lt;nome&gt;_NNN.png e screenshots/gifall/manifest_*.txt (nome|título).
    /// </summary>
    public partial class GifAll : SceneTree
    {
        const int Fps = 12;
        const string Dir = "res://screenshots/gifall";
        readonly List<string> manifest = new List<string>();
        async Task Frame() => await ToSignal(this, SceneTree.SignalName.ProcessFrame);
        async Task Wait(float s) { for (int i = 0; i < (int)(s * Fps); i++) await Frame(); }
        public override void _Initialize() => CallDeferred(nameof(Run));

        async Task Record(string name, string title, float seconds, System.Action<float> each = null)
        {
            int total = (int)(seconds * Fps);
            for (int i = 0; i < total; i++)
            {
                each?.Invoke((float)i / total);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Root.GetViewport().GetTexture().GetImage().SavePng($"{Dir}/{name}_{i:000}.png");
                await Frame();
            }
            manifest.Add($"{name}|{title}");
        }

        async void Run()
        {
            DirAccess.MakeDirRecursiveAbsolute(Dir);
            var args = OS.GetCmdlineUserArgs();
            string tag = string.Join("_", args);
            try
            {
                if (args.Length > 0 && args[0] == "refine") await Refine();
                else foreach (var a in args.Skip(1)) await Skills(int.Parse(a));
            }
            catch (System.Exception e) { GD.PrintErr(e.ToString()); }
            using (var f = FileAccess.Open($"{Dir}/manifest_{tag}.txt", FileAccess.ModeFlags.Write)) f.StoreString(string.Join("\n", manifest));
            GD.Print($"FEITO {manifest.Count}");
            Quit();
        }

        async Task<WorldView> World(Character c)
        {
            foreach (var old in Root.GetChildren().OfType<WorldView>()) old.QueueFree();
            await Wait(0.3f);
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            w.Hud.Visible = false;
            return w;
        }

        async Task Skills(int cls)
        {
            var db = Game.I.Db;
            var map = db.Maps[40002];
            var zone = map.Spawns.First(z => db.Monsters[z.MonsterId].Level >= 14 && db.Monsters[z.MonsterId].Scale <= 1.2f);
            string gender = cls % 2 == 0 ? "woman" : "man";
            var g = db.Genders[gender];
            var c = Character.Create(db, "Doc" + cls, gender, cls, g.Faces[1], g.Hairs[2], 3);
            FullCharacter.Apply(db, c);
            c.MapId = 40002; c.X = (zone.X1 + zone.X2) / 2; c.Z = (zone.Z1 + zone.Z2) / 2;
            var w = await World(c);
            var sim = w.Sim; var p = sim.Player;
            sim.GmInvisible = true; p.God = true;
            float ax = c.X, az = c.Z;   // fica sempre perto do mesmo lugar (campo aberto)
            var skills = c.AvailableSkills(db).Where(s => !s.IsPassive && !s.IsGauge).OrderBy(s => s.Is2008 ? 0 : 1).ThenBy(s => s.Tier).ThenBy(s => s.Id).ToList();
            foreach (var s in skills)
            {
                // arma certa para a skill
                if (s.Is2008 && !Formulas.WeaponOk(s.WeaponMask, c.Weapon(db), db.Item(c.Equip.TryGetValue("shield", out var sh) ? sh : null)))
                {
                    var wpn = db.Items.Values.Where(i => i.Slot == "weapon" && i.Model != "" && i.Icon != "" && i.ReqLevel <= 40 && Formulas.WeaponOk(s.WeaponMask, i, null))
                        .OrderByDescending(i => i.ReqLevel).FirstOrDefault();
                    if (wpn != null) { c.Equip["weapon"] = wpn.Id; if (wpn.TwoHanded) c.Equip.Remove("shield"); sim.Recalc(p); await Wait(0.3f); }
                }
                var mon = sim.Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead && m.Def.Scale <= 1.3f).OrderBy(m => m.Dist(ax, az)).FirstOrDefault();
                if (mon == null) break;
                mon.Hp = mon.Sheet.MaxHp;
                // skills à distância (arco 2008): de longe, para dar para ver onde o efeito cai
                float gap = s.Type == "ranged" ? 5.0f : 2.0f;
                p.X = mon.X + gap; p.Z = mon.Z + 0.5f; p.Y = w.Grid.HeightAt(p.X, p.Z);
                p.Action = "idle"; p.Target = null; p.Path.Clear(); p.PendingSkill = 0; p.Cooldowns.Clear(); p.Mp = p.Sheet.MaxMp;
                p.Facing = Mathf.Atan2(mon.X - p.X, mon.Z - p.Z);
                w.Rig.Dist = s.Type == "ranged" ? 8f : 5.5f; w.Rig.Pitch = Mathf.DegToRad(-24); w.Rig.Yaw = p.Facing + Mathf.Pi - 0.6f;
                await Wait(0.4f);
                bool self = !(s.Type == "melee" || s.Type == "magic" || s.Type == "ranged" || s.Type == "debuff" || s.Type == "melee_area" || s.Type == "throw_area");
                if (s.Type == "heal") p.Hp = p.Sheet.MaxHp * 0.4f;
                string why = sim.CmdSkill(s.Id, self ? 0 : mon.Id);
                string stage = s.Is2008 ? $"{s.Tier}º estágio (2008)" : $"{s.Tier}º estágio (2007, mestre)";
                await Record($"sk_{cls}_{s.Id}", $"{s.Name}|{stage}", 2.2f);
                GD.Print($"  {cls} {s.Id} {s.Name} {why}");
            }
        }

        async Task Refine()
        {
            var db = Game.I.Db;
            // um representante de cada grupo de brilho (IntensifyEffect): espada, espadão, machado/maça, duas mãos/cajado, arco
            var groups = new[] { ("1111208", "Espada"), ("1121208", "Espadão (e foice, lança)"), ("1112208", "Machado e maça de uma mão"), ("1122208", "Duas mãos e cajado"), ("1142208", "Arco") };
            var c = Character.Create(db, "Refino", "man", 1, db.Genders["man"].Faces[1], db.Genders["man"].Hairs[2], 3);
            FullCharacter.Apply(db, c);
            c.MapId = 40006; c.X = -1; c.Z = -1;
            c.Equip.Remove("shield");
            c.Equip["weapon"] = groups[0].Item1;
            var w = await World(c);
            w.Sim.GmInvisible = true;
            w.Rig.Dist = 2.6f; w.Rig.Pitch = Mathf.DegToRad(-6);
            float y0 = w.Rig.Yaw;
            foreach (var (bid, name) in groups)
                for (int lv = 1; lv <= Intensify.MaxLevel; lv++)
                {
                    c.Equip["weapon"] = Intensify.Make(bid, lv, Intensify.TypesFor(db.Item(bid))[0]);
                    w.Sim.Recalc(w.Sim.Player);
                    await Wait(0.6f);
                    await Record($"rf_{bid}_{lv:00}", $"{name} +{lv}|{db.RefineGlowFx(c.Equip["weapon"])}", 1.8f, k => w.Rig.Yaw = y0 + Mathf.Sin(k * Mathf.Tau) * 0.6f);
                    GD.Print($"  {bid} +{lv}");
                }
        }
    }
}
