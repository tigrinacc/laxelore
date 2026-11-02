using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Grama viva: o jogador no meio de um tufo, duas fotos com meio segundo de diferença (vento). screenshots/grass_*.png</summary>
    public partial class GrassShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var a = OS.GetCmdlineUserArgs();
            var db = Game.I.Db;
            var c = Character.Create(db, "Grama", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            c.MapId = a.Length > 0 ? int.Parse(a[0]) : 40002; c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            w.SetHour(12);
            var p = w.Sim.Player; w.Sim.GmInvisible = true;
            var grass = w.MapGeoms.OfType<MeshInstance3D>().Where(m => m.Mesh != null && Enumerable.Range(0, m.Mesh.GetSurfaceCount()).Any(i => m.GetSurfaceOverrideMaterial(i) is ShaderMaterial))
                         .Select(m => m.GlobalPosition).Where(g => w.Grid.Walkable(g.X, g.Z)).ToList();
            GD.Print($"tufos de grama vivos: {grass.Count}");
            // o ponto com mais tufos por perto
            var best = grass.OrderByDescending(g => grass.Count(o => o.DistanceTo(g) < 4)).First();
            p.X = best.X; p.Z = best.Z; p.Y = w.Grid.HeightAt(p.X, p.Z);
            w.Rig.Dist = 5; w.Rig.Pitch = Mathf.DegToRad(-22);
            await Wait(1.5f);
            for (int k = 0; k < 2; k++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/grass_{k}.png");
                await Wait(0.6f);
            }
            Quit();
        }
    }
}
