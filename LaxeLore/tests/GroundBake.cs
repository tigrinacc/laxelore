using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using LaxeLore.Core.World;
namespace LaxeLore.Tests
{
    /// <summary>
    /// Ferramenta: acerta as alturas da grade (.grid) pela malha visível do mapa.
    /// A altura do .PCC original às vezes fica abaixo do terreno desenhado (o personagem "afunda")
    /// e não conhece pisos de objetos (palcos, escadas, pontes). Para cada célula andável,
    /// lança um raio de cima e pega a primeira superfície opaca até 2,2 m acima da altura antiga.
    ///   godot --headless -s tests/GroundBake.cs              (todos os mapas)
    /// </summary>
    public partial class GroundBake : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));

        static bool Opaque(MeshInstance3D m)
        {
            if (m.Mesh == null) return false;
            for (int i = 0; i < m.Mesh.GetSurfaceCount(); i++)
            {
                var mat = m.GetActiveMaterial(i) as BaseMaterial3D;
                if (mat != null && mat.Transparency != BaseMaterial3D.TransparencyEnum.Disabled) return false;
            }
            return true;
        }

        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var only = OS.GetCmdlineUserArgs();
            foreach (var folder in Game.I.Db.Maps.Values.OrderBy(m => m.Id).Select(m => m.Folder).Where(f => only.Length == 0 || only.Contains(f)))
            {
                string gpath = ProjectSettings.GlobalizePath($"res://assets/maps/{folder}.grid");
                byte[] data = System.IO.File.ReadAllBytes(gpath);
                var grid = TerrainGrid.Load(data);
                var map = GD.Load<PackedScene>($"res://assets/maps/{folder}.glb").Instantiate<Node3D>();
                Root.AddChild(map);
                int nT = 0, nO = 0;
                void Add(MeshInstance3D m, uint layer)
                {
                    var body = new StaticBody3D { CollisionLayer = layer, CollisionMask = 0 };
                    body.AddChild(new CollisionShape3D { Shape = m.Mesh.CreateTrimeshShape() });
                    m.AddChild(body);
                }
                foreach (var m in map.FindChild("Terrain", true, false).FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.Mesh != null))
                { Add(m, 1); nT++; }
                var objs = map.FindChild("Objects", true, false);
                if (objs != null)
                    foreach (var m in objs.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
                        if (m.IsVisibleInTree() && Opaque(m)) { Add(m, 2); nO++; }
                for (int i = 0; i < 3; i++) await ToSignal(this, SceneTree.SignalName.PhysicsFrame);
                var space = map.GetWorld3D().DirectSpaceState;

                // cabeçalho do .grid: "LXGR" u32 versão, u32 W, u32 H, f32 célula, f32 alturas[W*H], ...
                int W = grid.Width, H = grid.Height, n = W * H;
                var heights = new float[n];
                System.Buffer.BlockCopy(data, 20, heights, 0, n * 4);
                int changed = 0, raised = 0, lowered = 0;
                var q = new PhysicsRayQueryParameters3D();
                for (int cy = 0; cy < H; cy++)
                    for (int cx = 0; cx < W; cx++)
                    {
                        int k = cy * W + cx;
                        var (x, z) = grid.CellCenter(cx, cy);
                        float old = heights[k];
                        q.From = new Vector3(x, 2000, z); q.To = new Vector3(x, -500, z); q.CollisionMask = 1;
                        var th = space.IntersectRay(q);
                        float terr = th.Count > 0 ? ((Vector3)th["position"]).Y : old;
                        float best = terr;
                        if (grid.WalkableCell(cx, cy))
                        {
                            float top = Mathf.Max(old, terr) + 2.2f;
                            q.From = new Vector3(x, top, z); q.To = new Vector3(x, Mathf.Min(old, terr) - 0.5f, z); q.CollisionMask = 3;
                            var hit = space.IntersectRay(q);
                            if (hit.Count > 0) best = ((Vector3)hit["position"]).Y;
                            else if (th.Count == 0) best = old;
                        }
                        if (System.Math.Abs(best - old) > 0.05f)
                        {
                            changed++;
                            if (best > old) raised++; else lowered++;
                        }
                        heights[k] = best;
                    }
                System.Buffer.BlockCopy(heights, 0, data, 20, n * 4);
                if (!System.IO.File.Exists(gpath + ".orig")) System.IO.File.Copy(gpath, gpath + ".orig");
                System.IO.File.WriteAllBytes(gpath, data);
                GD.Print($"{folder}: terreno {nT} malhas, objetos opacos {nO}; {changed} células mudaram ({raised} subiram, {lowered} desceram)");
                map.QueueFree();
                await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            }
            Quit(0);
        }
    }
}
