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

        /// <summary>Pontes altas (bem acima do vale que cruzam): a varredura comum não as alcança. Pasta → nó-pai da malha da ponte.</summary>
        static readonly Dictionary<string, string[]> Bridges = new()
        {
            ["WindSongForest"] = new[] { "Object52" },
            ["StormSongForest"] = new[] { "Object52" },
        };

        /// <summary>Masmorras e cavernas (mapas só de GM): o .PCC delas é incompleto. Espalha o andável por todo piso contínuo
        /// (salas laterais que ficavam de fora) e tira as ilhas pequenas soltas (o /ir caía fora do mapa).</summary>
        static readonly HashSet<string> Dungeons = new() { "Catacomb1", "Catacomb2", "SpiritPassage", "SpiritCave", "WindSongPassage", "EvilPassage", "EvilCave" };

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
                // sempre parte da grade original (assim rodar de novo dá o mesmo resultado)
                byte[] data = System.IO.File.ReadAllBytes(System.IO.File.Exists(gpath + ".orig") ? gpath + ".orig" : gpath);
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
                // conveses de navio que são objetos bem acima do terreno (Ilha dos Espíritos Malignos): a varredura acima
                // só olha 2,2 m para cima. Partindo da chegada de cada porto, espalha pelo piso contínuo do objeto.
                var mdef = Game.I.Db.Maps.Values.First(m => m.Folder == folder);
                foreach (var port in Game.I.Db.Ports.Values.Where(p => p.Map == mdef.Id))
                {
                    int sx = port.ArrivalX, sy = port.ArrivalY;
                    var (ax, az) = grid.CellCenter(sx, sy);
                    q.From = new Vector3(ax, 2000, az); q.To = new Vector3(ax, -500, az); q.CollisionMask = 3;
                    var top0 = space.IntersectRay(q);
                    if (top0.Count == 0) continue;
                    float y0 = ((Vector3)top0["position"]).Y;
                    if (y0 < heights[sy * W + sx] + 0.5f) continue;
                    var seen = new HashSet<int> { sy * W + sx };
                    var queue = new Queue<(int, int, float)>();
                    queue.Enqueue((sx, sy, y0)); heights[sy * W + sx] = y0;
                    int deck = 0;
                    while (queue.Count > 0 && deck < 20000)
                    {
                        var (cx, cy, cyH) = queue.Dequeue();
                        deck++;
                        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        {
                            int nx = cx + dx, ny = cy + dy;
                            if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                            int k = ny * W + nx;
                            if (!seen.Add(k)) continue;
                            var (x, z) = grid.CellCenter(nx, ny);
                            q.From = new Vector3(x, cyH + 1.0f, z); q.To = new Vector3(x, cyH - 1.0f, z); q.CollisionMask = 2;
                            var hit = space.IntersectRay(q);
                            if (hit.Count == 0) continue;
                            float hy = ((Vector3)hit["position"]).Y;
                            if (Mathf.Abs(hy - cyH) > 0.6f || hy < heights[k] + 0.5f) continue;
                            heights[k] = hy; changed++; raised++;
                            queue.Enqueue((nx, ny, hy));
                        }
                    }
                    GD.Print($"   porto {port.Id}: convés com {deck} células em y={y0:0.00}");
                }
                // pontes: a partir das cabeceiras (onde o piso encosta no chão), segue pelo tabuleiro; as células do vale
                // coladas na lateral da ponte viram parede (senão o personagem "despenca" ou sobe 10 m de uma vez)
                if (Bridges.TryGetValue(folder, out var bnames))
                {
                    var bspace = new Node3D();
                    map.AddChild(bspace);
                    foreach (var bm in objs.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => bnames.Contains(m.GetParent().Name.ToString())))
                    {
                        var body = new StaticBody3D { CollisionLayer = 4, CollisionMask = 0 };
                        body.AddChild(new CollisionShape3D { Shape = bm.Mesh.CreateTrimeshShape() });
                        bm.AddChild(body);
                    }
                    for (int i = 0; i < 2; i++) await ToSignal(this, SceneTree.SignalName.PhysicsFrame);
                    var walk = new byte[n]; System.Buffer.BlockCopy(data, 20 + 4 * n, walk, 0, n);
                    var top = new float[n];
                    for (int k = 0; k < n; k++) top[k] = float.NaN;
                    for (int cy = 0; cy < H; cy++)
                        for (int cx = 0; cx < W; cx++)
                        {
                            var (x, z) = grid.CellCenter(cx, cy);
                            q.From = new Vector3(x, 2000, z); q.To = new Vector3(x, -500, z); q.CollisionMask = 4;
                            var hit = space.IntersectRay(q);
                            if (hit.Count > 0 && ((Vector3)hit["normal"]).Y > 0.8f) top[cy * W + cx] = ((Vector3)hit["position"]).Y;
                        }
                    var on = new HashSet<int>();
                    var queue = new Queue<int>();
                    for (int k = 0; k < n; k++)
                        if (!float.IsNaN(top[k]) && walk[k] == 1 && Mathf.Abs(top[k] - heights[k]) < 0.8f) { on.Add(k); queue.Enqueue(k); }
                    while (queue.Count > 0)
                    {
                        int k = queue.Dequeue();
                        int cx = k % W, cy = k / W;
                        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        {
                            int nx = cx + dx, ny = cy + dy;
                            if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                            int k2 = ny * W + nx;
                            if (on.Contains(k2) || float.IsNaN(top[k2]) || Mathf.Abs(top[k2] - top[k]) > 0.6f) continue;
                            on.Add(k2); queue.Enqueue(k2);
                        }
                    }
                    int bridged = 0, walled = 0;
                    foreach (int k in on)
                    {
                        if (heights[k] < top[k] - 0.05f) { heights[k] = top[k]; bridged++; }
                        walk[k] = 1;
                    }
                    foreach (int k in on)
                    {
                        int cx = k % W, cy = k / W;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = cx + dx, ny = cy + dy;
                                if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                                int k2 = ny * W + nx;
                                if (on.Contains(k2) || walk[k2] == 0) continue;
                                if (Mathf.Abs(heights[k2] - heights[k]) > 2.5f) { walk[k2] = 0; walled++; }
                            }
                    }
                    System.Buffer.BlockCopy(walk, 0, data, 20 + 4 * n, n);
                    GD.Print($"   pontes {string.Join(",", bnames)}: {on.Count} células no tabuleiro, {bridged} subiram, {walled} viraram parede");
                }
                if (Dungeons.Contains(folder))
                {
                    var walk = new byte[n]; System.Buffer.BlockCopy(data, 20 + 4 * n, walk, 0, n);
                    var blk = new byte[n]; System.Buffer.BlockCopy(data, 20 + 5 * n, blk, 0, n);
                    bool Free(int k) => walk[k] == 1 && blk[k] == 0;
                    // andável sem piso nenhum embaixo (vazio do .PCC) sai
                    int voidc = 0;
                    for (int k = 0; k < n; k++)
                    {
                        if (walk[k] == 0) continue;
                        var (x, z) = grid.CellCenter(k % W, k / W);
                        q.From = new Vector3(x, heights[k] + 1.6f, z); q.To = new Vector3(x, heights[k] - 1.5f, z); q.CollisionMask = 3;
                        var hit = space.IntersectRay(q);
                        if (hit.Count == 0) { walk[k] = 0; voidc++; }
                    }
                    GD.Print($"   masmorra: {voidc} células andáveis sem piso tiradas");
                    var queue = new Queue<int>();
                    for (int k = 0; k < n; k++) if (Free(k)) queue.Enqueue(k);
                    int grown = 0;
                    while (queue.Count > 0)
                    {
                        int k = queue.Dequeue();
                        int cx = k % W, cy = k / W;
                        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        {
                            int nx = cx + dx, ny = cy + dy;
                            if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                            int k2 = ny * W + nx;
                            if (walk[k2] == 1) continue;
                            var (x, z) = grid.CellCenter(nx, ny);
                            float h0 = heights[k];
                            q.From = new Vector3(x, h0 + 1.6f, z); q.To = new Vector3(x, h0 - 1.0f, z); q.CollisionMask = 3;
                            var hit = space.IntersectRay(q);
                            if (hit.Count == 0 || ((Vector3)hit["normal"]).Y < 0.8f) continue;
                            float hy = ((Vector3)hit["position"]).Y;
                            if (Mathf.Abs(hy - h0) > 0.6f) continue;
                            // precisa de espaço livre acima (não entra debaixo de parede/teto baixo)
                            q.From = new Vector3(x, hy + 0.2f, z); q.To = new Vector3(x, hy + 1.8f, z);
                            if (space.IntersectRay(q).Count > 0) continue;
                            walk[k2] = 1; blk[k2] = 0; heights[k2] = hy; grown++;
                            queue.Enqueue(k2);
                        }
                    }
                    // componentes conexos: some com as ilhas pequenas
                    var lab = new int[n]; int nl = 0, dropped = 0;
                    var sizes = new List<int> { 0 };
                    for (int k = 0; k < n; k++)
                    {
                        if (!Free(k) || lab[k] != 0) continue;
                        nl++; int cnt = 0;
                        var st = new Stack<int>(); st.Push(k); lab[k] = nl;
                        while (st.Count > 0)
                        {
                            int c = st.Pop(); cnt++;
                            int cx = c % W, cy = c / W;
                            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                            {
                                int nx = cx + dx, ny = cy + dy;
                                if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                                int k2 = ny * W + nx;
                                if (Free(k2) && lab[k2] == 0) { lab[k2] = nl; st.Push(k2); }
                            }
                        }
                        sizes.Add(cnt);
                    }
                    int biggest = sizes.Max();
                    for (int k = 0; k < n; k++)
                        if (lab[k] != 0 && sizes[lab[k]] < System.Math.Max(150, biggest / 50)) { walk[k] = 0; dropped++; }
                    System.Buffer.BlockCopy(walk, 0, data, 20 + 4 * n, n);
                    System.Buffer.BlockCopy(blk, 0, data, 20 + 5 * n, n);
                    GD.Print($"   masmorra: +{grown} células de piso, {dropped} células em ilhas soltas tiradas; maior área {biggest}, {sizes.Count(z => z >= System.Math.Max(150, biggest / 50))} áreas");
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
