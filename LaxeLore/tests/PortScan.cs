using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.World;
namespace LaxeLore.Tests
{
    /// <summary>Diagnóstico: em volta da chegada de cada porto, células andáveis onde o piso visível (qualquer malha, inclusive
    /// recortada) fica acima da altura da grade, isto é, onde o personagem afunda. -s tests/PortScan.cs [-- raio]</summary>
    public partial class PortScan : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var a = OS.GetCmdlineUserArgs();
            bool all = a.Length > 0 && a[0] == "all";
            int R = a.Length > 0 && !all ? int.Parse(a[0]) : 60;
            var db = Game.I.Db;
            var groups = all
                ? db.Maps.Values.GroupBy(m => m.Folder).Select(gm => (gm.Key, new[] { new LaxeLore.Core.Data.PortDef { Id = 0, Map = gm.First().Id, ArrivalX = -1 } }.AsEnumerable()))
                : db.Ports.Values.GroupBy(p => db.Maps[p.Map].Folder).Select(gp => (gp.Key, gp.AsEnumerable()));
            foreach (var (folder, grp) in groups)
            {
                var grid = TerrainGrid.Load(System.IO.File.ReadAllBytes(ProjectSettings.GlobalizePath($"res://assets/maps/{folder}.grid")));
                var map = GD.Load<PackedScene>($"res://assets/maps/{folder}.glb").Instantiate<Node3D>();
                Root.AddChild(map);
                foreach (var m in map.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.Mesh != null && m.IsVisibleInTree()))
                {
                    string kind = "opaco";
                    for (int i = 0; i < m.Mesh.GetSurfaceCount(); i++)
                        if (m.GetActiveMaterial(i) is BaseMaterial3D bm && bm.Transparency != BaseMaterial3D.TransparencyEnum.Disabled)
                            kind = bm.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor ? "recorte" : "transp";
                    var body = new StaticBody3D();
                    string model = ""; for (Node an = m; an != null && an != map; an = an.GetParent()) if (an.GetParent()?.Name == "Objects") model = an.Name;
                    body.SetMeta("src", all ? $"{model}/{m.GetParent().Name} [{kind}]" : $"{m.GetParent().GetParent()?.Name}/{m.GetParent().Name}/{m.Name} [{kind}]");
                    body.AddChild(new CollisionShape3D { Shape = m.Mesh.CreateTrimeshShape() }); m.AddChild(body);
                }
                for (int i = 0; i < 3; i++) await ToSignal(this, SceneTree.SignalName.PhysicsFrame);
                var space = map.GetWorld3D().DirectSpaceState;
                var q = new PhysicsRayQueryParameters3D();
                foreach (var port in grp)
                {
                    var bySrc = new Dictionary<string, List<(int cx, int cy, float d)>>();
                    int sunk = 0, tot = 0;
                    int y0 = all ? 0 : port.ArrivalY - R, y1 = all ? grid.Height - 1 : port.ArrivalY + R;
                    int x0 = all ? 0 : port.ArrivalX - R, x1 = all ? grid.Width - 1 : port.ArrivalX + R;
                    for (int cy = y0; cy <= y1; cy++)
                        for (int cx = x0; cx <= x1; cx++)
                        {
                            if (cx < 0 || cy < 0 || cx >= grid.Width || cy >= grid.Height || !grid.WalkableCell(cx, cy)) continue;
                            tot++;
                            var (x, z) = grid.CellCenter(cx, cy);
                            float h = grid.HeightAt(x, z);
                            q.From = new Vector3(x, h + 1.6f, z); q.To = new Vector3(x, h - 0.05f, z);
                            var r = space.IntersectRay(q);
                            if (r.Count == 0) continue;
                            float y = ((Vector3)r["position"]).Y;
                            if (((Vector3)r["normal"]).Y < 0.7f || y - h < 0.2f) continue;
                            sunk++;
                            string src = (string)((Node)r["collider"]).GetMeta("src");
                            if (!bySrc.TryGetValue(src, out var l)) bySrc[src] = l = new();
                            l.Add((cx, cy, y - h));
                        }
                    GD.Print($"porto {port.Id} ({folder}, chegada {port.ArrivalX},{port.ArrivalY}): {sunk} de {tot} células andáveis abaixo do piso visível");
                    foreach (var kv in bySrc.Where(k => !all || (k.Value.Count >= 8 && !k.Key.ToLower().Contains("grass"))).OrderByDescending(k => k.Value.Count).Take(all ? 30 : 12))
                    {
                        var l = kv.Value;
                        GD.Print($"   {l.Count,5} {kv.Key}  afunda {l.Average(t => t.d):0.00} m (máx {l.Max(t => t.d):0.00})  células {l.Min(t => t.cx)}..{l.Max(t => t.cx)}, {l.Min(t => t.cy)}..{l.Max(t => t.cy)}");
                    }
                }
                map.QueueFree();
                await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            }
            Quit();
        }
    }
}
