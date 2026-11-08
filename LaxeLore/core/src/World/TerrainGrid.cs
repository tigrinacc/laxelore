using System;
using System.Collections.Generic;
using System.IO;

namespace LaxeLore.Core.World
{
    /// <summary>
    /// Grade do mapa (.grid "LXGR" gerado pelo toolkit): altura por célula de 1 m,
    /// "andável" (camada original do .PCC) e "bloqueado por objeto".
    /// Coordenadas do mundo: X = coluna, Z = -linha (igual no Godot e no Unity).
    /// </summary>
    public sealed class TerrainGrid
    {
        public int Width, Height;
        public float Cell = 1f;
        float[] heights;
        byte[] walk, blocked;

        public static TerrainGrid Load(byte[] data)
        {
            var g = new TerrainGrid();
            using (var br = new BinaryReader(new MemoryStream(data)))
            {
                if (new string(br.ReadChars(4)) != "LXGR") throw new InvalidDataException("não é um .grid");
                uint ver = br.ReadUInt32();
                g.Width = (int)br.ReadUInt32();
                g.Height = (int)br.ReadUInt32();
                g.Cell = br.ReadSingle();
                int n = g.Width * g.Height;
                g.heights = new float[n];
                for (int i = 0; i < n; i++) g.heights[i] = br.ReadSingle();
                g.walk = br.ReadBytes(n);
                g.blocked = ver >= 2 ? br.ReadBytes(n) : new byte[n];
            }
            return g;
        }

        public (int x, int y) CellOf(float x, float z) => ((int)Math.Floor(x / Cell), (int)Math.Floor(-z / Cell));
        public bool Inside(int cx, int cy) => cx >= 0 && cy >= 0 && cx < Width && cy < Height;

        float H(int cx, int cy)
        {
            cx = Math.Max(0, Math.Min(Width - 1, cx));
            cy = Math.Max(0, Math.Min(Height - 1, cy));
            return heights[cy * Width + cx];
        }

        public float HeightAt(float x, float z)
        {
            float gx = x / Cell - 0.5f, gy = -z / Cell - 0.5f;
            int x0 = (int)Math.Floor(gx), y0 = (int)Math.Floor(gy);
            float u = gx - x0, v = gy - y0;
            float a = H(x0, y0) + (H(x0 + 1, y0) - H(x0, y0)) * u;
            float b = H(x0, y0 + 1) + (H(x0 + 1, y0 + 1) - H(x0, y0 + 1)) * u;
            return a + (b - a) * v;
        }

        public bool WalkableCell(int cx, int cy)
        {
            if (!Inside(cx, cy)) return false;
            int i = cy * Width + cx;
            return walk[i] == 1 && blocked[i] == 0;
        }

        public bool Walkable(float x, float z) { var c = CellOf(x, z); return WalkableCell(c.x, c.y); }

        /// <summary>Tem chão (andável no .PCC), mesmo que um objeto baixo (cerca, amurada) bloqueie a passagem.
        /// Usado pelo pulo: dá para pular por cima de obstáculos baixos.</summary>
        public bool Floor(float x, float z)
        {
            var c = CellOf(x, z);
            return Inside(c.x, c.y) && walk[c.y * Width + c.x] == 1;
        }

        public (float x, float z) CellCenter(int cx, int cy) => ((cx + 0.5f) * Cell, -(cy + 0.5f) * Cell);

        public bool LineWalkable(float ax, float az, float bx, float bz)
        {
            float dx = bx - ax, dz = bz - az;
            int n = (int)(Math.Sqrt(dx * dx + dz * dz) / (Cell * 0.4f)) + 1;
            for (int k = 1; k <= n; k++)
            {
                float t = (float)k / n;
                if (!Walkable(ax + dx * t, az + dz * t)) return false;
            }
            return true;
        }

        /// <summary>
        /// Linha "gorda" livre: a linha e duas paralelas a <paramref name="r"/> m de cada lado, amostradas a cada 20 cm.
        /// O atalho do caminho usa esta: a linha fina passava raspando nos cantos e o personagem empacava neles.
        /// </summary>
        public bool LineClear(float ax, float az, float bx, float bz, float r = 0.3f)
        {
            float dx = bx - ax, dz = bz - az;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len < 1e-4f) return Walkable(bx, bz);
            float px = -dz / len * r, pz = dx / len * r;
            int n = (int)(len / (Cell * 0.2f)) + 1;
            for (int k = 1; k <= n; k++)
            {
                float t = (float)k / n, x = ax + dx * t, z = az + dz * t;
                if (!Walkable(x, z) || !Walkable(x + px, z + pz) || !Walkable(x - px, z - pz)) return false;
            }
            return true;
        }

        /// <summary>Célula andável mais perto de (cx, cy) varrendo a grade inteira (para teletransporte).</summary>
        public (int x, int y) NearestWalkableAnywhere(int cx, int cy)
        {
            (int x, int y) best = (-1, -1);
            long bd = long.MaxValue;
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    long d = (long)(x - cx) * (x - cx) + (long)(y - cy) * (y - cy);
                    if (d < bd && WalkableCell(x, y)) { bd = d; best = (x, y); }
                }
            return best;
        }

        public (int x, int y) NearestWalkable(int cx, int cy, int radius)
        {
            if (WalkableCell(cx, cy)) return (cx, cy);
            for (int r = 1; r <= radius; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                        if (WalkableCell(cx + dx, cy + dy)) return (cx + dx, cy + dy);
            return (-1, -1);
        }

        /// <summary>A* em 8 direções, com o caminho suavizado. Devolve pontos (x, z) sem o inicial.</summary>
        public List<(float x, float z)> FindPath(float fx, float fz, float tx, float tz, int maxNodes = 80000)
        {
            var outp = new List<(float, float)>();
            var s = CellOf(fx, fz);
            var g = CellOf(tx, tz);
            if (!WalkableCell(g.x, g.y))
            {
                g = NearestWalkable(g.x, g.y, 6);
                if (g.x < 0) return outp;
                var c = CellCenter(g.x, g.y);
                tx = c.x; tz = c.z;
            }
            if (s == g || LineClear(fx, fz, tx, tz)) { outp.Add((tx, tz)); return outp; }
            var open = new SortedSet<(float f, int id)>();
            var cost = new Dictionary<int, float>();
            var came = new Dictionary<int, int>();
            var closed = new HashSet<int>();
            int Key(int x, int y) => y * Width + x;
            int sk = Key(s.x, s.y), gk = Key(g.x, g.y);
            open.Add((0, sk));
            cost[sk] = 0;
            int[] dxs = { 1, -1, 0, 0, 1, 1, -1, -1 }, dys = { 0, 0, 1, -1, 1, -1, 1, -1 };
            bool found = false;
            int visited = 0;
            int bestK = sk;
            float bestH = float.MaxValue;
            while (open.Count > 0 && visited < maxNodes)
            {
                var cur = open.Min;
                open.Remove(cur);
                int ck = cur.id;
                if (closed.Contains(ck)) continue;
                closed.Add(ck);
                visited++;
                if (ck == gk) { found = true; break; }
                int cx = ck % Width, cy = ck / Width;
                float hh = (cx - g.x) * (cx - g.x) + (cy - g.y) * (cy - g.y);
                if (hh < bestH) { bestH = hh; bestK = ck; }
                for (int d = 0; d < 8; d++)
                {
                    int nx = cx + dxs[d], ny = cy + dys[d];
                    if (!WalkableCell(nx, ny)) continue;
                    if (d >= 4 && (!WalkableCell(cx + dxs[d], cy) || !WalkableCell(cx, cy + dys[d]))) continue;
                    int nk = Key(nx, ny);
                    if (closed.Contains(nk)) continue;
                    float nc = cost[ck] + (d >= 4 ? 1.4142f : 1f);
                    if (!cost.TryGetValue(nk, out var old) || nc < old)
                    {
                        cost[nk] = nc;
                        came[nk] = ck;
                        float h = (float)Math.Sqrt((nx - g.x) * (nx - g.x) + (ny - g.y) * (ny - g.y));
                        open.Add((nc + h, nk));
                    }
                }
            }
            if (!found)
            {
                // não achou (longe demais ou sem caminho): vai até o ponto alcançável mais perto do destino
                if (bestK == sk) return outp;
                gk = bestK;
                var bc = CellCenter(gk % Width, gk / Width);
                tx = bc.x; tz = bc.z;
            }
            var cells = new List<int> { gk };
            int k2 = gk;
            while (came.TryGetValue(k2, out var p)) { k2 = p; cells.Insert(0, k2); }
            var pts = new List<(float x, float z)>();
            foreach (var c in cells) pts.Add(CellCenter(c % Width, c / Width));
            pts[pts.Count - 1] = (tx, tz);
            float px = fx, pz = fz;
            int i = 0;
            while (i < pts.Count)
            {
                int j = pts.Count - 1;
                while (j > i && !LineClear(px, pz, pts[j].x, pts[j].z)) j--;
                outp.Add(pts[j]);
                px = pts[j].x; pz = pts[j].z;
                i = j + 1;
            }
            return outp;
        }
    }
}
