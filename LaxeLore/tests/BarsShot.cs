using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Barra de EXP (nível 30 e 100) e barra de coleta: -s tests/BarsShot.cs --resolution 1280x800</summary>
    public partial class BarsShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/{n}.png"); GD.Print("shot ", n); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var g = db.Genders["man"];
            var c = Character.Create(db, "Barras", "man", 1, g.Faces[0], g.Hairs[0]);
            c.Level = 30; c.Exp = db.ExpNeeded(30) * 37 / 100; c.MapId = 40002; c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            await Shot("bars_exp30");
            var sim = w.Sim; var p = sim.Player;
            var node = sim.Entities.Values.OfType<CollectNode>().OrderBy(n => n.Dist(p)).FirstOrDefault();
            if (node != null)
            {
                p.X = node.X + 1f; p.Z = node.Z + 1f; p.Y = w.Grid.HeightAt(p.X, p.Z);
                sim.CmdInteract(node.Id);
                await Wait(1.2f);
                await Shot("bars_coleta");
            }
            else GD.Print("sem ponto de coleta");
            c.Level = 100; c.Exp = 0;
            await Wait(0.5f);
            await Shot("bars_exp100");
            Quit();
        }
    }
}
