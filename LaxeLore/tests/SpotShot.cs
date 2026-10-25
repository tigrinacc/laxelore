using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Captura num ponto do mapa: -s tests/SpotShot.cs -- mapa célulaX célulaY [yaw dist pitch nome] (vários pontos: separe com ";")</summary>
    public partial class SpotShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var g = db.Genders["man"];
            foreach (var spec in string.Join(" ", OS.GetCmdlineUserArgs()).Split(';'))
            {
                var a = spec.Trim().Split(' ');
                float F(int i, float d) => a.Length > i ? float.Parse(a[i], CultureInfo.InvariantCulture) : d;
                var c = Character.Create(db, "Teste", "man", 1, g.Faces[0], g.Hairs[0]);
                c.MapId = int.Parse(a[0]); c.X = F(1, 0) + 0.5f; c.Z = -(F(2, 0) + 0.5f);
                Game.I.Current = c;
                var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
                Root.AddChild(w);
                await Wait(2.5f);
                w.Sim.GmInvisible = true;
                w.Rig.Yaw = Mathf.DegToRad(F(3, 0)); w.Rig.Dist = F(4, 8); w.Rig.Pitch = Mathf.DegToRad(F(5, -25));
                await Wait(1.2f);
                string name = a.Length > 6 ? a[6] : $"spot_{a[0]}_{a[1]}_{a[2]}";
                GD.Print($"{name}: y={w.Sim.Player.Y:0.00} andável={w.Sim.Grid.Walkable(w.Sim.Player.X, w.Sim.Player.Z)}");
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/{name}.png");
                w.QueueFree();
                await Wait(0.3f);
            }
            Quit();
        }
    }
}
