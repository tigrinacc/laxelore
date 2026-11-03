using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Cristal de invocação dentro do jogo: usa o cristal perto de um monstro e fotografa o aliado lutando.
    /// Args: id do cristal. screenshots/summon_{n}.png</summary>
    public partial class SummonShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var a = OS.GetCmdlineUserArgs();
            string crystal = a.Length > 0 ? a[0] : "5191007";
            var db = Game.I.Db; var g = db.Genders["woman"];
            var c = Character.Create(db, "Invocadora", "woman", 8, g.Faces[0], g.Hairs[0]);
            c.Level = 30; c.MapId = 40002; c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            var sim = w.Sim; var p = sim.Player; p.God = true;
            var mon = sim.Entities.Values.OfType<MonsterEntity>().Where(Simulation.Foe).OrderBy(m => m.Dist(p)).First();
            mon.Hp = 1e6f;
            p.X = mon.X + 4f; p.Z = mon.Z + 1; p.Y = w.Grid.HeightAt(p.X, p.Z);
            w.Rig.Dist = 7; w.Rig.Pitch = Mathf.DegToRad(-20);
            w.Rig.Yaw = Mathf.Atan2(mon.X - p.X, mon.Z - p.Z) + Mathf.Pi * 0.6f;
            await Wait(0.5f);
            c.Inventory.Add(crystal);
            sim.CmdUseItem(c.Inventory.Count - 1);
            p.Target = mon;
            var ally = sim.Entities.Values.OfType<MonsterEntity>().FirstOrDefault(m => m.Owner == p);
            for (int n = 0; n < 4; n++)
            {
                await Wait(n == 0 ? 0.3f : 1.6f);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/summon_{n}.png");
            }
            GD.Print($"SUMMON {ally?.Name} alvo {mon.Name} hp {mon.Hp:0} estado {ally?.State}");
            Quit();
        }
    }
}
