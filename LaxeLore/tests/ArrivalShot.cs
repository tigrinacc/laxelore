using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Chegada de navio em cada porto (o personagem não pode afundar no cais): captura em cada um.</summary>
    public partial class ArrivalShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/{n}.png"); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var g = db.Genders["man"];
            var c = Character.Create(db, "Porto", "man", 1, g.Faces[0], g.Hairs[0]);
            foreach (var port in db.Ports.Values.OrderBy(p => p.Id))
            {
                c.MapId = port.Map;
                c.X = (port.ArrivalX + 0.5f); c.Z = -(port.ArrivalY + 0.5f);
                Game.I.Current = c;
                var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
                Root.AddChild(w);
                await Wait(2.5f);
                w.Rig.Dist = 5; w.Rig.Pitch = Mathf.DegToRad(-15);
                await Wait(1f);
                GD.Print($"porto {port.Id} mapa {port.Map} y={w.Sim.Player.Y:0.00}");
                await Shot($"porto_{port.Id}");
                w.QueueFree();
                await Wait(0.3f);
            }
            Quit();
        }
    }
}
