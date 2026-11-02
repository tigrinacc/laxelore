using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.Data;

namespace LaxeLore
{
    /// <summary>
    /// PROJETO: postes, lanternas, castiçais e o farol dos mapas acendem uma luz leve à noite.
    /// As peças vêm de data/lamps.json (parte do nome da textura). Para achar onde fica a lâmpada em cada peça, os vértices
    /// das superfícies com essa textura são testados na própria textura: os que caem no "vidro" (âmbar/laranja claro) viram
    /// pontos de luz, juntados por proximidade (uma luz por lanterna). O mapa é sem iluminação dinâmica (luz gravada), então
    /// cada ponto ganha: um brilho em volta da lâmpada (halo), uma mancha de luz no chão e uma luz de verdade que ilumina
    /// personagens e monstros por perto. Tudo some de dia e acende devagar no entardecer.
    /// </summary>
    public partial class MapLamps : Node3D
    {
        sealed class Spec { public string Match; public Color Color; public float Halo = 0.9f, Pool = 3.5f, Range = 6f; public bool Top; public float Merge = 0.9f; }
        sealed class Lamp { public Vector3 Pos; public Sprite3D Halo; public MeshInstance3D Pool; public OmniLight3D Light; public float Phase; public float Energy; }

        readonly List<Lamp> lamps = new List<Lamp>();
        WorldView w;
        float t;
        static Texture2D haloTex, poolTex;
        public int Count => lamps.Count;

        public static MapLamps Build(WorldView world, Node mapNode, GameDb db)
        {
            var specs = LoadSpecs();
            var ml = new MapLamps { Name = "MapLamps", w = world };
            world.AddChild(ml);
            var imgs = new Dictionary<Texture2D, Image>();
            foreach (var mi in mapNode.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            {
                if (mi.Mesh == null) continue;
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                {
                    if (mi.Mesh.SurfaceGetMaterial(s) is not BaseMaterial3D mat || mat.AlbedoTexture == null) continue;
                    string tn = (mat.AlbedoTexture.ResourcePath + " " + mat.AlbedoTexture.ResourceName).ToLowerInvariant();
                    var sp = specs.FirstOrDefault(x => tn.Contains(x.Match));
                    if (sp == null) continue;
                    var arr = mi.Mesh.SurfaceGetArrays(s);
                    var vtx = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                    var uv = arr[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                    var xf = mi.GlobalTransform;
                    var pts = new List<Vector3>();
                    if (sp.Top)
                    {
                        // a chama/lâmpada fica no alto da peça (castiçal, farol)
                        if (vtx.Length == 0) continue;
                        var world_ = vtx.Select(v => xf * v).ToList();
                        float top = world_.Max(p => p.Y);
                        var high = world_.Where(p => p.Y > top - 0.15f).ToList();
                        pts.Add(new Vector3(high.Average(p => p.X), top + 0.1f, high.Average(p => p.Z)));
                    }
                    else
                    {
                        if (uv.Length != vtx.Length) continue;
                        if (!imgs.TryGetValue(mat.AlbedoTexture, out var img))
                        {
                            img = mat.AlbedoTexture.GetImage();
                            if (img != null) { img = (Image)img.Duplicate(); if (img.IsCompressed()) img.Decompress(); }
                            imgs[mat.AlbedoTexture] = img;
                        }
                        if (img == null) continue;
                        int W = img.GetWidth(), H = img.GetHeight();
                        // o centro de cada triângulo (os cantos ficam na moldura escura do vidro)
                        var idx = arr[(int)Mesh.ArrayType.Index].AsInt32Array();
                        if (idx.Length == 0) { idx = new int[vtx.Length]; for (int i = 0; i < idx.Length; i++) idx[i] = i; }
                        for (int i = 0; i + 2 < idx.Length; i += 3)
                        {
                            var u = (uv[idx[i]] + uv[idx[i + 1]] + uv[idx[i + 2]]) / 3f;
                            int x = Mathf.Clamp((int)(Mathf.PosMod(u.X, 1f) * W), 0, W - 1), y = Mathf.Clamp((int)(Mathf.PosMod(u.Y, 1f) * H), 0, H - 1);
                            if (IsGlass(img.GetPixel(x, y))) pts.Add(xf * ((vtx[idx[i]] + vtx[idx[i + 1]] + vtx[idx[i + 2]]) / 3f));
                        }
                    }
                    if (OS.IsDebugBuild() && System.Environment.GetEnvironmentVariable("LX_LAMPDBG") == "1") GD.Print("  lamp surf ", mi.Name, " pts ", pts.Count, " clusters ", string.Join(" ", Cluster(pts, sp.Merge).Select(c => c.ToString("F1"))));
                    var cl = Cluster(pts, sp.Merge);
                    // vidro de cima da mesma lanterna (topo/coroa): fica só a lanterna de baixo, sem luz solta no alto
                    cl = cl.Where(c => !cl.Any(d => d != c && new Vector2(d.X - c.X, d.Z - c.Z).Length() < 0.9f && d.Y < c.Y - 0.6f)).ToList();
                    foreach (var c in cl) ml.Add(c, sp);
                }
            }
            ml.Update(true);
            GD.Print($"MapLamps: {specs.Count} tipos, {ml.lamps.Count} luzes");
            return ml;
        }

        /// <summary>Vidro aceso da lanterna: âmbar/laranja claro (o resto da peça é metal escuro).</summary>
        static bool IsGlass(Color c) => c.V > 0.45f && c.S > 0.35f && c.H * 360 > 18 && c.H * 360 < 55 && c.R > c.B + 0.25f;

        static List<Vector3> Cluster(List<Vector3> pts, float r)
        {
            var outp = new List<(Vector3 sum, int n)>();
            foreach (var p in pts)
            {
                int k = outp.FindIndex(c => (c.sum / c.n).DistanceTo(p) < r);
                if (k < 0) outp.Add((p, 1)); else outp[k] = (outp[k].sum + p, outp[k].n + 1);
            }
            return outp.Where(c => c.n >= 3 || pts.Count < 3).Select(c => c.sum / c.n).ToList();
        }

        static List<Spec> LoadSpecs()
        {
            var list = new List<Spec>();
            try
            {
                if (FileAccess.FileExists("res://data/lamps.json") && LaxeLore.Core.Data.Json.Parse(FileAccess.GetFileAsString("res://data/lamps.json")) is Dictionary<string, object> d
                    && d.TryGetValue("lamps", out var arr) && arr is List<object> l)
                    foreach (var o in l.OfType<Dictionary<string, object>>())
                    {
                        float F(string k, float def) => o.TryGetValue(k, out var v) && v is double dv ? (float)dv : def;
                        list.Add(new Spec
                        {
                            Match = ((string)o["match"]).ToLowerInvariant(),
                            Color = o.TryGetValue("color", out var c) && c is string cs ? new Color(cs) : new Color(1f, 0.75f, 0.42f),
                            Halo = F("halo", 0.9f), Pool = F("pool", 3.5f), Range = F("range", 6f), Merge = F("merge", 0.9f),
                            Top = o.TryGetValue("top", out var tp) && tp is bool b && b,
                        });
                    }
            }
            catch { }
            return list;
        }

        void Add(Vector3 at, Spec sp)
        {
            if (lamps.Any(l => l.Pos.DistanceTo(at) < sp.Merge)) return;
            haloTex ??= Radial(64, 2.2f);
            poolTex ??= Radial(64, 1.25f);
            var lamp = new Lamp { Pos = at, Phase = (float)GD.RandRange(0, 10), Energy = sp.Range / 6f };
            lamp.Halo = new Sprite3D
            {
                Texture = haloTex, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, PixelSize = sp.Halo * 2f / 64f, Modulate = new Color(sp.Color, 0),
                Shaded = false, AlphaCut = SpriteBase3D.AlphaCutMode.Disabled, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            lamp.Halo.MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BlendMode = BaseMaterial3D.BlendModeEnum.Add, AlbedoTexture = haloTex,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, VertexColorUseAsAlbedo = true,
                NoDepthTest = false, DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            };
            AddChild(lamp.Halo);
            lamp.Halo.GlobalPosition = at;
            // mancha de luz no chão (o mapa não reage a luz de verdade)
            float gy = w.Grid != null ? w.Grid.HeightAt(at.X, at.Z) : at.Y - 2;
            if (sp.Pool > 0 && at.Y - gy < 8 && at.Y - gy > -0.5f)
            {
                var pm = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BlendMode = BaseMaterial3D.BlendModeEnum.Add, AlbedoTexture = poolTex,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(sp.Color, 0), DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                };
                lamp.Pool = new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One * sp.Pool * 2 }, MaterialOverride = pm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                AddChild(lamp.Pool);
                lamp.Pool.GlobalPosition = new Vector3(at.X, gy + 0.06f, at.Z);
            }
            lamp.Light = new OmniLight3D { LightColor = sp.Color, OmniRange = sp.Range, LightEnergy = 0, ShadowEnabled = false, OmniAttenuation = 1.4f, Visible = false };
            AddChild(lamp.Light);
            lamp.Light.GlobalPosition = at;
            lamps.Add(lamp);
        }

        static Texture2D Radial(int n, float pow)
        {
            var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).Length() / (n / 2f);
                    float a = Mathf.Pow(Mathf.Clamp(1 - d, 0, 1), pow);
                    img.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        /// <summary>0 de dia, 1 de noite: acende das 17h30 às 19h30 e apaga das 5h às 7h.</summary>
        public static float NightAmount(float h)
        {
            if (h >= 19.5f || h < 5f) return 1;
            if (h >= 17.5f) return Mathf.SmoothStep(0, 1, (h - 17.5f) / 2f);
            if (h < 7f) return 1 - Mathf.SmoothStep(0, 1, (h - 5f) / 2f);
            return 0;
        }

        public override void _Process(double delta)
        {
            t += (float)delta;
            Update(false);
        }

        void Update(bool force)
        {
            if (w == null) return;
            float night = NightAmount(w.Hour);
            var cam = GetViewport()?.GetCamera3D();
            var cp = cam != null ? cam.GlobalPosition : Vector3.Zero;
            // só as luzes de verdade mais perto da câmera (as outras ficam só com o brilho, que é barato)
            int lit = 0;
            foreach (var l in lamps.OrderBy(l => l.Pos.DistanceSquaredTo(cp)))
            {
                float fl = 0.92f + 0.08f * Mathf.Sin(t * 7.3f + l.Phase) * Mathf.Sin(t * 3.1f + l.Phase * 2);
                float k = night * fl;
                var hc = l.Halo.Modulate; hc.A = 0.7f * k; l.Halo.Modulate = hc;
                l.Halo.Visible = k > 0.01f;
                if (l.Pool != null)
                {
                    var pm = (StandardMaterial3D)l.Pool.MaterialOverride;
                    var pc = pm.AlbedoColor; pc.A = 0.45f * k; pm.AlbedoColor = pc;
                    l.Pool.Visible = k > 0.01f;
                }
                bool near = lit < 16 && l.Pos.DistanceTo(cp) < 60;
                if (near && k > 0.01f) lit++;
                l.Light.Visible = near && k > 0.01f;
                l.Light.LightEnergy = 2.6f * l.Energy * k;
            }
        }
    }
}
