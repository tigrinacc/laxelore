using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.World;
namespace LaxeLore.Tests
{
    /// <summary>Compara a altura da grade com a malha do terreno (raycast). godot --headless -s tests/GroundCheck.cs</summary>
    public partial class GroundCheck : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var only = OS.GetCmdlineUserArgs();
            foreach (var folder in Game.I.Db.Maps.Values.OrderBy(m => m.Id).Select(m => m.Folder).Where(f => only.Length == 0 || only.Contains(f)))
            {
                var grid = TerrainGrid.Load(FileAccess.GetFileAsBytes($"res://assets/maps/{folder}.grid"));
                var map = GD.Load<PackedScene>($"res://assets/maps/{folder}.glb").Instantiate<Node3D>();
                Root.AddChild(map);
                var meshes = map.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().ToList();
                var terr = meshes.Where(m => m.Mesh != null).OrderByDescending(m => m.GetAabb().Size.X * m.GetAabb().Size.Z * m.GlobalTransform.Basis.Scale.X).Take(6).ToList();
                GD.Print(folder, " terrain candidates: ", string.Join(", ", terr.Select(t => t.Name + " " + t.GetParent().Name)));
                var terrRoot = map.FindChild("Terrain", true, false);
                foreach (var t in terrRoot.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.Mesh != null))
                {
                    var body = new StaticBody3D();
                    body.AddChild(new CollisionShape3D { Shape = t.Mesh.CreateTrimeshShape() });
                    t.AddChild(body);
                }
                await ToSignal(this, SceneTree.SignalName.PhysicsFrame);
                await ToSignal(this, SceneTree.SignalName.PhysicsFrame);
                var space = map.GetWorld3D().DirectSpaceState;
                var rng = new RandomNumberGenerator { Seed = 7 };
                double s0 = 0, s1 = 0, worst0 = 0; int n = 0, under = 0;
                for (int i = 0; i < 4000 && n < 600; i++)
                {
                    float x = rng.RandfRange(50, grid.Width - 50), z = -rng.RandfRange(50, grid.Height - 50);
                    if (!grid.Walkable(x, z)) continue;
                    var q = PhysicsRayQueryParameters3D.Create(new Vector3(x, 500, z), new Vector3(x, -200, z));
                    var hit = space.IntersectRay(q);
                    if (hit.Count == 0) continue;
                    float my = ((Vector3)hit["position"]).Y;
                    float g0 = grid.HeightAt(x, z);
                    float g1 = grid.HeightAt(x + 0.5f, z - 0.5f);   // amostra deslocada meia célula
                    s0 += System.Math.Abs(g0 - my); s1 += System.Math.Abs(g1 - my);
                    worst0 = System.Math.Max(worst0, my - g0);
                    if (my - g0 > 0.25f) under++;
                    n++;
                }
                GD.Print($"{folder}: n={n} erro médio atual={s0 / n:0.000} m, deslocado={s1 / n:0.000} m, pior (abaixo)={worst0:0.00} m, pontos >25cm abaixo={under}");
                map.QueueFree();
                await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            }
            Quit(0);
        }
    }
}
