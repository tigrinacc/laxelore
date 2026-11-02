using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Quanto tempo os efeitos de uma skill ficam na tela. Args: classe skillId. Conta os efeitos vivos a cada 0,5 s.</summary>
    public partial class SkillFxShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var a = OS.GetCmdlineUserArgs();
            int cls = int.Parse(a[0]), sid = int.Parse(a[1]);
            var db = Game.I.Db;
            var c = Character.Create(db, "Fx", "man", cls, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            FullCharacter.Apply(db, c);
            c.MapId = 40002; c.X = -1; c.Z = -1;
            c.Skills[sid] = db.Skills[sid].MaxLevel;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            var sim = w.Sim; var p = sim.Player; p.God = true;
            var mon = sim.Entities.Values.OfType<MonsterEntity>().OrderBy(m => m.Dist(p)).First();
            p.X = mon.X + 2; p.Z = mon.Z; p.Y = w.Grid.HeightAt(p.X, p.Z);
            await Wait(0.5f);
            int Live() => w.FindChildren("*", "Node3D", true, false).Count(n => n.GetScript().Obj is GDScript gs && gs.ResourcePath.EndsWith("effect_player.gd"));
            int before = Live();
            GD.Print("skill: ", sim.CmdSkill(sid, mon.Id), " efeitos antes ", before);
            for (int i = 1; i <= 10; i++) { await Wait(0.5f); GD.Print($"  {i * 0.5f:0.0} s: {Live() - before} efeito(s) fps {Engine.GetFramesPerSecond()}"); }
            Quit();
        }
    }
}
