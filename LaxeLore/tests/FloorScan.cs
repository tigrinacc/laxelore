using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.World;
namespace LaxeLore.Tests
{
    /// <summary>Diagnóstico: pisos de objeto (pontes, conveses) acima da grade que ela não conhece. -s tests/FloorScan.cs -- Pasta</summary>
    public partial class FloorScan : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            string folder = OS.GetCmdlineUserArgs()[0];
            var grid = TerrainGrid.Load(System.IO.File.ReadAllBytes(ProjectSettings.GlobalizePath($"res://assets/maps/{folder}.grid")));
            var map = GD.Load<PackedScene>($"res://assets/maps/{folder}.glb").Instantiate<Node3D>();
            Root.AddChild(map);
            var objs = map.FindChild("Objects", true, false);
            foreach (var m in objs.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.Mesh != null && m.IsVisibleInTree()))
            {
                var body = new StaticBody3D(); body.SetMeta("src", m.GetParent().Name.ToString() + "/" + m.Name);
                body.AddChild(new CollisionShape3D { Shape = m.Mesh.CreateTrimeshShape() }); m.AddChild(body);
            }
            for (int i = 0; i < 3; i++) await ToSignal(this, SceneTree.SignalName.PhysicsFrame);
            var space = map.GetWorld3D().DirectSpaceState;
            var q = new PhysicsRayQueryParameters3D();
            var hits = new Dictionary<string, List<(int, int, float, float, bool)>>();
            for (int cy = 0; cy < grid.Height; cy += 1)
                for (int cx = 0; cx < grid.Width; cx += 1)
                {
                    var (x, z) = grid.CellCenter(cx, cy);
                    float h = grid.HeightAt(x, z);
                    q.From = new Vector3(x, h + 15, z); q.To = new Vector3(x, h + 1.5f, z);
                    var r = space.IntersectRay(q);
                    if (r.Count == 0 || ((Vector3)r["normal"]).Y < 0.85f) continue;
                    var src = (string)((Node)r["collider"]).GetMeta("src");
                    if (!hits.TryGetValue(src, out var l)) hits[src] = l = new();
                    l.Add((cx, cy, ((Vector3)r["position"]).Y, h, grid.WalkableCell(cx, cy)));
                }
            var a = OS.GetCmdlineUserArgs();
            if (a.Length > 1)
                foreach (var t in hits[a[1]].OrderBy(t => t.Item2).ThenBy(t => t.Item1)) if (t.Item1 % 3 == 0) GD.Print($"perfil {t.Item1},{t.Item2} piso {t.Item3:0.0} grade {t.Item4:0.0} {(t.Item5 ? "A" : "-")}");
            foreach (var kv in hits.Where(kv => kv.Value.Count >= 15).OrderByDescending(kv => kv.Value.Count).Take(40))
            {
                var l = kv.Value;
                GD.Print($"{kv.Key}: {l.Count} cél, x {l.Min(t => t.Item1)}-{l.Max(t => t.Item1)} y {l.Min(t => t.Item2)}-{l.Max(t => t.Item2)}, piso {l.Average(t => t.Item3):0.0} grade {l.Average(t => t.Item4):0.0}, andáveis {l.Count(t => t.Item5)}");
            }
            Quit();
        }
    }
}
