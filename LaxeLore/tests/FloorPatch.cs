using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.World;
namespace LaxeLore.Tests
{
    /// <summary>
    /// Ferramenta: sobe a grade (.grid) até os pisos transparentes ou recortados que o GroundBake ignora (ele só usa malhas
    /// opacas para não pôr o personagem em cima da grama): o tapete do cais de Mioden, onde se desce do navio, e as faixas
    /// laterais das pranchas dos navios. Mexe só nas células andáveis sob esses modelos.
    ///   godot --headless -s tests/FloorPatch.cs
    /// </summary>
    public partial class FloorPatch : SceneTree
    {
        /// <summary>Modelo do mapa (nó logo abaixo de "Objects") → pastas onde ele aparece.</summary>
        public static readonly HashSet<string> SeeThroughFloors = new() { "31000509", "32000804", "32000805", "32000827", "32000828", "32000736" };

        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            foreach (var folder in Game.I.Db.Maps.Values.Select(m => m.Folder).Distinct())
            {
                string gpath = ProjectSettings.GlobalizePath($"res://assets/maps/{folder}.grid");
                byte[] data = System.IO.File.ReadAllBytes(gpath);
                var grid = TerrainGrid.Load(data);
                var map = GD.Load<PackedScene>($"res://assets/maps/{folder}.glb").Instantiate<Node3D>();
                Root.AddChild(map);
                int nm = 0;
                var objs = map.FindChild("Objects", true, false);
                if (objs != null)
                    foreach (var m in objs.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
                    {
                        if (m.Mesh == null || !m.IsVisibleInTree()) continue;
                        string model = ""; for (Node an = m; an != null && an != map; an = an.GetParent()) if (an.GetParent() == objs) model = an.Name;
                        if (!SeeThroughFloors.Contains(model)) continue;
                        var body = new StaticBody3D();
                        body.AddChild(new CollisionShape3D { Shape = m.Mesh.CreateTrimeshShape() }); m.AddChild(body); nm++;
                    }
                if (nm == 0) { map.QueueFree(); continue; }
                for (int i = 0; i < 3; i++) await ToSignal(this, SceneTree.SignalName.PhysicsFrame);
                var space = map.GetWorld3D().DirectSpaceState;
                int W = grid.Width, H = grid.Height, n = W * H, changed = 0;
                var heights = new float[n];
                System.Buffer.BlockCopy(data, 20, heights, 0, n * 4);
                var q = new PhysicsRayQueryParameters3D();
                float maxUp = 0; var hist = new int[10];
                for (int cy = 0; cy < H; cy++)
                    for (int cx = 0; cx < W; cx++)
                    {
                        if (!grid.WalkableCell(cx, cy)) continue;
                        int k = cy * W + cx;
                        var (x, z) = grid.CellCenter(cx, cy);
                        q.From = new Vector3(x, heights[k] + 1.4f, z); q.To = new Vector3(x, heights[k] + 0.1f, z);
                        var r = space.IntersectRay(q);
                        if (r.Count == 0 || ((Vector3)r["normal"]).Y < 0.7f) continue;
                        float y = ((Vector3)r["position"]).Y;
                        maxUp = Mathf.Max(maxUp, y - heights[k]);
                        hist[Mathf.Clamp((int)((y - heights[k]) * 5), 0, 9)]++;
                        heights[k] = y; changed++;
                    }
                System.Buffer.BlockCopy(heights, 0, data, 20, n * 4);
                System.IO.File.WriteAllBytes(gpath, data);
                GD.Print($"{folder}: {nm} malhas, {changed} células subiram (até {maxUp:0.00} m); por 20 cm: {string.Join(" ", hist)}");
                map.QueueFree();
                await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            }
            Quit();
        }
    }
}
