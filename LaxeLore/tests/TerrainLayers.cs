using System.Linq;
using Godot;
namespace LaxeLore.Tests
{
    /// <summary>Diagnóstico: malhas de terreno sobrepostas (mesmo AABB) e o material de cada uma. -s tests/TerrainLayers.cs -- Pasta</summary>
    public partial class TerrainLayers : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        void Run()
        {
            string folder = OS.GetCmdlineUserArgs()[0];
            var map = GD.Load<PackedScene>($"res://assets/maps/{folder}.glb").Instantiate<Node3D>();
            Root.AddChild(map);
            var ms = map.FindChild("Terrain", true, false).FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.Mesh != null).ToList();
            string Desc(MeshInstance3D m)
            {
                var mat = m.GetActiveMaterial(0) as BaseMaterial3D;
                string tex = mat?.AlbedoTexture?.ResourcePath ?? mat?.AlbedoTexture?.ResourceName ?? "";
                return $"{m.Name} tr={mat?.Transparency} cull={mat?.CullMode} prio={mat?.RenderPriority} vis={m.Visible} tex={System.IO.Path.GetFileName(tex)} sub={m.Mesh.GetSurfaceCount()}";
            }
            int pairs = 0;
            for (int i = 0; i < ms.Count; i++)
                for (int j = i + 1; j < ms.Count; j++)
                {
                    var a = ms[i].GlobalTransform * ms[i].GetAabb(); var b = ms[j].GlobalTransform * ms[j].GetAabb();
                    var inter = a.Intersection(b);
                    if (inter.Size.X * inter.Size.Z < 0.5f * Mathf.Min(a.Size.X * a.Size.Z, b.Size.X * b.Size.Z)) continue;
                    if (Mathf.Abs(a.Position.Y - b.Position.Y) > 1 && Mathf.Abs(a.End.Y - b.End.Y) > 1) continue;
                    pairs++;
                    if (pairs <= 40) GD.Print($"{Desc(ms[i])}\n   x {Desc(ms[j])}  aabb {a.Position.Round()} {a.Size.Round()}");
                }
            GD.Print($"{ms.Count} malhas de terreno, {pairs} pares sobrepostos");
            Quit();
        }
    }
}
