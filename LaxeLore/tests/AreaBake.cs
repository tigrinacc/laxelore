using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>
    /// Acerta a grade (.grid) de um retângulo pela malha do mapa: para cada célula acha o piso mais alto com 1,7 m livre
    /// em cima, entre 0,6 m abaixo e 4,2 m acima da altura antiga (escadas e patamares que faltavam), e bloqueia a célula
    /// que fica dentro de um sólido (pilares, paredes) ou sem piso. Args: mapa x0 y0 x1 y1 [gravar].
    /// </summary>
    public partial class AreaBake : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        PhysicsDirectSpaceState3D space;

        List<(float y, Vector3 n)> DownHits(float x, float z, float top, float bottom)
        {
            var hits = new List<(float, Vector3)>();
            float from = top;
            for (int guard = 0; guard < 24 && from > bottom; guard++)
            {
                var q = PhysicsRayQueryParameters3D.Create(new Vector3(x, from, z), new Vector3(x, bottom, z));
                q.HitBackFaces = true;
                var r = space.IntersectRay(q);
                if (r.Count == 0) break;
                var p = (Vector3)r["position"]; var n = (Vector3)r["normal"];
                hits.Add((p.Y, n));
                from = p.Y - 0.02f;
            }
            return hits;
        }

        int Crossings(Vector3 a, Vector3 dir, float len)
        {
            int c = 0; var from = a; var to = a + dir * len;
            for (int guard = 0; guard < 40; guard++)
            {
                var q = PhysicsRayQueryParameters3D.Create(from, to);
                q.HitBackFaces = true;
                var r = space.IntersectRay(q);
                if (r.Count == 0) break;
                c++;
                from = (Vector3)r["position"] + dir * 0.02f;
            }
            return c;
        }

        async void Run()
        {
            await Wait(0.2f);
            var a = OS.GetCmdlineUserArgs();
            int map = int.Parse(a[0]); int x0 = int.Parse(a[1]), y0 = int.Parse(a[2]), x1 = int.Parse(a[3]), y1 = int.Parse(a[4]);
            bool write = a.Contains("gravar");
            bool onlyRaise = a.Contains("subir");
            float maxUp = a.FirstOrDefault(x => x.StartsWith("max=")) is string mx ? float.Parse(mx.Substring(4), System.Globalization.CultureInfo.InvariantCulture) : 4.2f;   // só sobe o piso (escadas e patamares que faltavam); não bloqueia nada
            var db = Game.I.Db;
            var c = Character.Create(db, "B", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            c.MapId = map; c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(1.5f);
            var rect = new Aabb(new Vector3(x0 - 8, -100, -(y1 + 8)), new Vector3(x1 - x0 + 16, 400, y1 - y0 + 16));
            int nb = 0;
            foreach (var g in w.MapGeoms.OfType<MeshInstance3D>())
            {
                if (g.Mesh == null) continue;
                var bb = g.GlobalTransform * g.GetAabb();
                if (!bb.Intersects(rect)) continue;
                // o terreno e a mistura (camadas transparentes) entram também: são o chão
                var shape = g.Mesh.CreateTrimeshShape();
                if (shape == null) continue;
                var body = new StaticBody3D();
                body.AddChild(new CollisionShape3D { Shape = shape });
                w.AddChild(body);
                body.GlobalTransform = g.GlobalTransform;
                nb++;
            }
            GD.Print($"corpos de colisão: {nb}");
            await ToSignal(this, SceneTree.SignalName.PhysicsFrame);
            await ToSignal(this, SceneTree.SignalName.PhysicsFrame);
            space = w.GetWorld3D().DirectSpaceState;
            var path = ProjectSettings.GlobalizePath($"res://assets/maps/{w.Sim.Map.Folder}.grid");
            var bytes = System.IO.File.ReadAllBytes(path);
            int W = BitConverter.ToInt32(bytes, 8), H = BitConverter.ToInt32(bytes, 12);
            int hOff = 20, wOff = 20 + 4 * W * H, bOff = 20 + 5 * W * H;
            bool hasBlocked = bytes.Length >= 20 + 6 * W * H;
            int changed = 0, blocked = 0, opened = 0;
            var sb = new System.Text.StringBuilder();
            for (int cy = y0; cy <= y1; cy++)
            {
                var row = new System.Text.StringBuilder($"{cy,4} ");
                for (int cx = x0; cx <= x1; cx++)
                {
                    int i = cy * W + cx;
                    float h0 = BitConverter.ToSingle(bytes, hOff + 4 * i);
                    bool wk = bytes[wOff + i] != 0 && (!hasBlocked || bytes[bOff + i] == 0);
                    float x = cx + 0.5f, z = -(cy + 0.5f);
                    var hits = DownHits(x, z, h0 + 12f, h0 - 1.5f);
                    float best = float.NaN;
                    foreach (var (hy, n) in hits.OrderByDescending(t => t.y))
                    {
                        if (n.Y < 0.55f || hy < h0 - 0.6f || hy > h0 + maxUp) continue;
                        if (hits.Any(o => o.y > hy + 0.05f && o.y < hy + 1.7f)) continue;     // sem espaço para ficar em pé
                        var mid = new Vector3(x, hy + 1.0f, z);
                        if (Crossings(mid, Vector3.Right, 40) % 2 == 1 && Crossings(mid, Vector3.Left, 40) % 2 == 1) continue;   // dentro de um sólido
                        best = hy; break;
                    }
                    if (cy == (y0 + y1) / 2 && cx % 3 == 0) GD.Print($"  x{cx}: antiga {h0:0.00} nova {best:0.00} hits {string.Join(" ", hits.Select(t => $"{t.y:0.0}/{t.n.Y:0.0}"))}");
                    char ch;
                    if (float.IsNaN(best))
                    {
                        if (wk && !onlyRaise) { blocked++; ch = '#'; if (write) { bytes[wOff + i] = 0; } } else ch = wk ? '.' : ' ';
                    }
                    else
                    {
                        float d = best - h0;
                        if (Math.Abs(d) > 0.25f && (!onlyRaise || d > 0)) { changed++; if (write) BitConverter.GetBytes(best).CopyTo(bytes, hOff + 4 * i); }
                        ch = !wk ? ' ' : Math.Abs(d) <= 0.25f ? '.' : d > 0 ? (d > 2 ? '^' : '+') : '-';
                    }
                    row.Append(ch);
                }
                sb.AppendLine(row.ToString());
            }
            GD.Print(sb.ToString());
            GD.Print($"alturas mudadas {changed}, células bloqueadas {blocked}");
            if (write) { System.IO.File.WriteAllBytes(path, bytes); GD.Print("gravado ", path); }
            Quit();
        }
    }
}
