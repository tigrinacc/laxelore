using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Fortalecimentos ativos embaixo do retrato: screenshots/buffs.png e o texto de cada um.</summary>
    public partial class BuffShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var g = db.Genders["man"];
            var c = Character.Create(db, "Buffs", "man", 1, g.Faces[0], g.Hairs[0]);
            c.Level = 40; c.MapId = 40002; c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            var p = w.Sim.Player;
            var skill = db.Skills.Values.Where(s => !s.IsPassive && s.Icon != "" && s.Levels.Count > 0 && s.Levels[0].Duration > 0).OrderBy(s => s.Id).First();
            p.Buffs.Add(new Buff { SkillId = skill.Id, Left = 95, DmgPct = 15 });
            var food = db.Items.Values.First(i => !i.IsEquip && i.Effects.Count > 0 && Simulation.FoodSeconds(i) > 0);
            p.Buffs.Add(new Buff { SkillId = -int.Parse(food.Id), Left = 540, States = food.Effects.Select(e => new[] { e[0], e[1], e[2], 0, 0 }).ToList() });
            p.Buffs.Add(new Buff { SkillId = 12002, Left = 4, States = { new[] { 10170, 0, 45, 0, 0 } } });
            p.ExpBonusT = 300; p.ExpBonusPct = 20;
            await Wait(0.8f);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().GetRegion(new Rect2I(0, 0, 420, 200)).SavePng("res://screenshots/buffs.png");
            foreach (var box in w.Hud.FindChildren("BuffBar", "", true, false)[0].GetChildren().OfType<Control>().Where(b => b.Visible))
                GD.Print("---\n" + box.TooltipText);
            Quit();
        }
    }
}
