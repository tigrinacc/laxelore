using System.Collections.Generic;
using Godot;

namespace LaxeLore
{
    /// <summary>
    /// PROJETO: peças extras de armadura por classe, presas nos ossos e pintadas com a paleta da classe
    /// (data/class_colors.json). Aparecem quando o personagem veste uma armadura (corpo) e crescem com o nível dela.
    ///  · Fighter: armadura pesada — ombreiras grandes com borda dourada, joelheiras e braçadeiras de aço escuro.
    ///  · Blade Runner: espinhos escuros com a ponta magenta acesa (ombros, antebraços, joelhos e costas).
    ///  · Knight: capa com física simples (cai pelas costas, balança ao andar e com o vento).
    ///  · Priest: véus transparentes nos ombros e na cintura, que flutuam com o movimento.
    /// </summary>
    public static class ClassGear
    {
        static NoiseTexture2D grain;

        /// <summary>Granulado de metal (a "textura" das peças, para não ficarem lisas).</summary>
        static Texture2D Grain()
        {
            grain ??= new NoiseTexture2D { Width = 128, Height = 128, Seamless = true, Noise = new FastNoiseLite { Frequency = 0.08f, FractalOctaves = 3 } };
            return grain;
        }

        static StandardMaterial3D Metal(Color c, float metallic = 0.7f, float rough = 0.4f) => new StandardMaterial3D
        {
            AlbedoColor = c, AlbedoTexture = Grain(), Metallic = metallic, Roughness = rough, MetallicSpecular = 0.6f,
            Uv1Scale = new Vector3(3, 3, 3),
        };

        static StandardMaterial3D Glow(Color c, float e) => new StandardMaterial3D
        {
            AlbedoColor = c, EmissionEnabled = true, Emission = c, EmissionEnergyMultiplier = e, Roughness = 0.3f,
        };

        /// <summary>Monta as peças da classe. Devolve os nós criados (para tirar quando trocar a armadura).</summary>
        public static List<Node> Build(Node3D model, int baseClass, Color[] pal, int armorLevel)
        {
            var made = new List<Node>();
            var sk = ModelKit.Skeleton(model);
            if (sk == null || pal == null) return made;
            var rig = Rig.From(sk);
            if (rig == null) return made;
            float grow = Mathf.Clamp(0.85f + armorLevel / 100f * 0.5f, 0.85f, 1.35f);   // nível 1 → 0,85; 100 → 1,35
            switch (baseClass)
            {
                case 1: Fighter(rig, pal, grow, made); break;
                case 3: BladeRunner(rig, pal, grow, armorLevel, made); break;
                case 5: Knight(rig, pal, grow, made); break;
                case 8: Priest(rig, pal, grow, made); break;
            }
            return made;
        }

        // ------------------------------------------------------------------ esqueleto
        /// <summary>Eixos do corpo (no espaço do esqueleto, pela pose de descanso) e a escala de 1 metro.</summary>
        sealed class Rig
        {
            public Skeleton3D Sk;
            public Vector3 Side, Up, Fwd;
            public float M;
            public static Rig From(Skeleton3D sk)
            {
                int B(string n) => sk.FindBone(n);
                int pel = B("Bip01 Pelvis"), head = B("Bip01 Head"), lt = B("Bip01 L Thigh"), rt = B("Bip01 R Thigh"), lf = B("Bip01 L Foot");
                if (pel < 0 || head < 0 || lt < 0 || rt < 0 || lf < 0) return null;
                Vector3 P(int b) => sk.GetBoneGlobalRest(b).Origin;
                var r = new Rig { Sk = sk };
                r.Side = (P(lt) - P(rt)).Normalized();
                r.Up = (P(head) - P(pel)).Normalized();
                r.Fwd = r.Side.Cross(r.Up).Normalized();
                r.Up = r.Fwd.Cross(r.Side).Normalized();
                // pés até a cabeça ~1,55 m: dá a escala do metro no espaço do esqueleto
                r.M = (P(head) - P(lf)).Dot(r.Up) / 1.55f;
                return r;
            }
            public Vector3 Pos(string bone) { int b = Sk.FindBone(bone); return b < 0 ? Vector3.Zero : Sk.GetBoneGlobalRest(b).Origin; }

            /// <summary>Prende <paramref name="part"/> no osso, na posição (espaço do esqueleto) com a base dada (eixos do corpo).</summary>
            public Node Attach(string bone, Node3D part, Vector3 at, Basis basis, List<Node> made)
            {
                int b = Sk.FindBone(bone);
                if (b < 0) return null;
                var ba = new BoneAttachment3D { Name = "Gear_" + bone.Replace(" ", "_"), BoneIdx = b };
                Sk.AddChild(ba);
                ba.AddChild(part);
                var want = new Transform3D(basis.Scaled(Vector3.One * M), at);
                part.Transform = Sk.GetBoneGlobalRest(b).AffineInverse() * want;
                made.Add(ba);
                return ba;
            }

            /// <summary>Base com o eixo Y apontando para <paramref name="dir"/> (espaço do esqueleto).</summary>
            public Basis Toward(Vector3 dir, float roll = 0)
            {
                var y = dir.Normalized();
                var x = (Mathf.Abs(y.Dot(Up)) > 0.95f ? Side : Up).Cross(y).Normalized();
                var z = x.Cross(y).Normalized();
                return new Basis(x, y, z).Rotated(y, roll);
            }
            public Basis Body => new Basis(Side, Up, Fwd);
        }

        // ------------------------------------------------------------------ Fighter: armadura pesada
        static void Fighter(Rig r, Color[] pal, float g, List<Node> made)
        {
            var steel = Metal(pal[1].Lerp(new Color(0.42f, 0.42f, 0.45f), 0.55f), 0.85f, 0.32f);
            var red = Metal(pal[0], 0.55f, 0.4f);
            var gold = Metal(pal[2], 0.9f, 0.25f);
            foreach (var sd in new[] { 1, -1 })
            {
                string L = sd > 0 ? "L" : "R";
                // ombreira pesada: 3 lâminas sobrepostas descendo pelo braço (vermelho com borda dourada) e um cravo no topo
                var sh = r.Pos($"Bip01 {L} UpperArm");
                var pa = new Node3D();
                for (int i = 0; i < 3; i++)
                {
                    float rad = (0.17f - i * 0.025f) * g;
                    var lame = new MeshInstance3D { Mesh = new SphereMesh { Radius = rad, Height = rad * 1.1f, IsHemisphere = true, RadialSegments = 22, Rings = 8 }, MaterialOverride = i == 0 ? red : steel,
                        Position = new Vector3(0.03f * i * g, -0.055f * i * g, 0), Scale = new Vector3(1.15f, 0.85f, 1.05f), RotationDegrees = new Vector3(0, 0, -12 * i) };
                    pa.AddChild(lame);
                    pa.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = rad * 0.93f, OuterRadius = rad * 1.06f, Rings = 26, RingSegments = 6 }, MaterialOverride = gold,
                        Position = lame.Position, Scale = new Vector3(1.15f, 0.45f, 1.05f), RotationDegrees = lame.RotationDegrees });
                }
                pa.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = 0.03f * g, Height = 0.09f * g, RadialSegments = 8 }, MaterialOverride = gold, Position = new Vector3(0, 0.12f * g, 0) });
                // a ombreira inclina para fora do corpo (o eixo X local aponta para fora)
                var bas = new Basis(r.Side * sd, r.Up, r.Fwd * sd).Rotated(r.Fwd, -sd * 0.35f);
                r.Attach($"Bip01 {L} UpperArm", pa, sh + (r.Up * 0.04f + r.Side * sd * 0.02f) * r.M, bas, made);
                // braçadeira larga no antebraço com dois anéis dourados
                var fa = r.Pos($"Bip01 {L} Forearm"); var hd = r.Pos($"Bip01 {L} Hand");
                var br = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.055f * g, BottomRadius = 0.068f * g, Height = 0.18f, RadialSegments = 14 }, MaterialOverride = steel };
                r.Attach($"Bip01 {L} Forearm", br, fa.Lerp(hd, 0.55f), r.Toward(hd - fa), made);
                foreach (var f in new[] { 0.3f, 0.85f })
                    r.Attach($"Bip01 {L} Forearm", new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.058f * g, OuterRadius = 0.072f * g, Rings = 16, RingSegments = 6 }, MaterialOverride = gold }, fa.Lerp(hd, f), r.Toward(hd - fa), made);
                // joelheira com cravo
                var kn = r.Pos($"Bip01 {L} Calf");
                var kp = new Node3D();
                kp.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.075f * g, Height = 0.075f * g, IsHemisphere = true, RadialSegments = 14, Rings = 5 }, MaterialOverride = red, Scale = new Vector3(1, 1.35f, 1) });
                kp.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = 0.022f * g, Height = 0.06f * g, RadialSegments = 8 }, MaterialOverride = gold, Position = new Vector3(0, 0.08f * g, 0) });
                r.Attach($"Bip01 {L} Calf", kp, kn + r.Fwd * 0.06f * r.M, r.Toward(r.Fwd), made);
            }
            // placa do peito: escudo em cima do esterno com a pedra da classe no meio
            var ch = r.Pos("Bip01 Spine1");
            var plate = new Node3D();
            plate.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.13f * g, Height = 0.06f * g, IsHemisphere = true, RadialSegments = 20, Rings = 4 }, MaterialOverride = steel, Scale = new Vector3(1.2f, 1, 1.3f) });
            plate.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.125f * g, OuterRadius = 0.14f * g, Rings = 24, RingSegments = 6 }, MaterialOverride = gold, Scale = new Vector3(1.2f, 0.4f, 1.3f) });
            plate.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.035f * g, Height = 0.035f * g, IsHemisphere = true }, MaterialOverride = Glow(pal[3], 1.5f), Position = new Vector3(0, 0.055f * g, 0) });
            r.Attach("Bip01 Spine1", plate, ch + (r.Fwd * 0.13f + r.Up * 0.08f) * r.M, r.Toward(r.Fwd), made);
        }

        // ------------------------------------------------------------------ Blade Runner: espinhos
        static void BladeRunner(Rig r, Color[] pal, float g, int lvl, List<Node> made)
        {
            var dark = Metal(pal[1].Lerp(new Color(0.08f, 0.06f, 0.1f), 0.5f), 0.9f, 0.25f);
            var tip = Glow(pal[3], 3.0f);
            int extra = lvl >= 40 ? 1 : 0;
            Node3D Spike(float len, float rad)
            {
                var n = new Node3D();
                n.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = rad * 0.3f, BottomRadius = rad, Height = len * 0.75f, RadialSegments = 8 }, MaterialOverride = dark, Position = new Vector3(0, len * 0.375f, 0) });
                n.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = rad * 0.3f, Height = len * 0.25f, RadialSegments = 8 }, MaterialOverride = tip, Position = new Vector3(0, len * 0.875f, 0) });
                return n;
            }
            foreach (var sd in new[] { 1, -1 })
            {
                string L = sd > 0 ? "L" : "R";
                var sh = r.Pos($"Bip01 {L} UpperArm");
                // ombro: leque de 3 (4 no nível alto) espinhos para cima e para fora
                int n = 3 + extra;
                for (int i = 0; i < n; i++)
                {
                    float f = (i - (n - 1) / 2f) / Mathf.Max(1, n - 1);
                    var dir = (r.Up * 1.0f + r.Side * sd * 0.7f + r.Fwd * f * 0.9f).Normalized();
                    r.Attach($"Bip01 {L} UpperArm", Spike(0.27f * g * (1 - Mathf.Abs(f) * 0.35f), 0.04f * g), sh + (r.Up * 0.05f + r.Fwd * f * 0.05f) * r.M, r.Toward(dir), made);
                }
                // antebraço: 2 para trás e para fora
                var fa = r.Pos($"Bip01 {L} Forearm"); var hd = r.Pos($"Bip01 {L} Hand");
                for (int i = 0; i < 2; i++)
                {
                    var at = fa.Lerp(hd, 0.35f + 0.3f * i);
                    var dir = (-r.Fwd * 0.8f + r.Side * sd * 0.6f + (hd - fa).Normalized() * 0.3f).Normalized();
                    r.Attach($"Bip01 {L} Forearm", Spike(0.22f * g, 0.034f * g), at, r.Toward(dir), made);
                }
                // joelho: 1 para a frente e para cima
                var kn = r.Pos($"Bip01 {L} Calf");
                r.Attach($"Bip01 {L} Calf", Spike(0.2f * g, 0.038f * g), kn + r.Fwd * 0.06f * r.M, r.Toward(r.Fwd + r.Up * 0.5f), made);
            }
            // costas: fileira de espinhos ao longo da coluna
            var sp = r.Pos("Bip01 Spine"); var nk = r.Pos("Bip01 Neck");
            int nb = 3 + extra;
            for (int i = 0; i < nb; i++)
            {
                var at = sp.Lerp(nk, 0.15f + 0.75f * i / Mathf.Max(1, nb - 1)) - r.Fwd * 0.1f * r.M;
                r.Attach(i < nb / 2 ? "Bip01 Spine" : "Bip01 Spine1", Spike(0.3f * g, 0.045f * g), at, r.Toward(-r.Fwd + r.Up * 0.6f), made);
            }
        }

        // ------------------------------------------------------------------ Knight: capa
        static void Knight(Rig r, Color[] pal, float g, List<Node> made)
        {
            var nk = r.Pos("Bip01 Neck");
            var cape = new Cloth
            {
                Cols = 7, Rows = 11, Width = 0.5f * g, Length = 0.82f * g, Behind = true, Stiff = 0.9f,
                Mat = new StandardMaterial3D
                {
                    AlbedoColor = Colors.White, AlbedoTexture = CapeTexture(pal), CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.85f,
                },
            };
            // pontos de apoio: ombros (um pouco atrás), presos no osso do pescoço/clavícula
            foreach (var (bone, pos) in new[] { ("Bip01 L Clavicle", r.Pos("Bip01 L UpperArm")), ("Bip01 R Clavicle", r.Pos("Bip01 R UpperArm")), ("Bip01 Spine1", r.Pos("Bip01 Spine1")) })
            {
                var mk = new Node3D { Name = "CapeAnchor" };
                var p = bone == "Bip01 Spine1" ? pos - r.Fwd * 0.12f * r.M : pos.Lerp(nk, 0.3f) - r.Fwd * 0.08f * r.M + r.Up * 0.02f * r.M;
                r.Attach(bone, mk, p, r.Body, made);
                cape.Anchors.Add(mk);
            }
            r.Sk.AddChild(cape);
            made.Add(cape);
        }

        static Texture2D CapeTexture(Color[] pal)
        {
            var img = Image.CreateEmpty(64, 128, false, Image.Format.Rgba8);
            var rng = new RandomNumberGenerator { Seed = 7 };
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 64; x++)
                {
                    bool border = x < 4 || x > 59 || y > 121;
                    bool stripe = !border && (x == 7 || x == 56);
                    var c = border ? pal[2] : stripe ? pal[2].Darkened(0.2f) : pal[0].Darkened(0.15f + 0.25f * y / 128f);
                    c = c.Darkened(rng.Randf() * 0.06f);
                    img.SetPixel(x, y, c);
                }
            // brasão no meio das costas: losango dourado
            for (int y = 30; y < 62; y++)
                for (int x = 20; x < 44; x++)
                    if (Mathf.Abs(x - 32) / 12f + Mathf.Abs(y - 46) / 16f < 1) img.SetPixel(x, y, Mathf.Abs(x - 32) / 12f + Mathf.Abs(y - 46) / 16f > 0.75f ? pal[2] : pal[3].Lerp(pal[0], 0.4f));
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        // ------------------------------------------------------------------ Priest: véus
        static void Priest(Rig r, Color[] pal, float g, List<Node> made)
        {
            var veilMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(pal[0].Lerp(pal[3], 0.25f), 0.45f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.6f, EmissionEnabled = true, Emission = pal[0], EmissionEnergyMultiplier = 0.3f,
                AlbedoTexture = VeilTexture(pal),
            };
            // véu longo nas costas (dos ombros até abaixo do joelho) e dois véus curtos dos lados da cintura
            var back = new Cloth { Cols = 6, Rows = 10, Width = 0.36f * g, Length = 0.8f * g, Behind = true, Stiff = 0.7f, Light = true, Mat = veilMat };
            foreach (var (bone, pos) in new[] { ("Bip01 L Clavicle", r.Pos("Bip01 L UpperArm")), ("Bip01 R Clavicle", r.Pos("Bip01 R UpperArm")), ("Bip01 Spine1", r.Pos("Bip01 Spine1")) })
            {
                var mk = new Node3D();
                var at = bone == "Bip01 Spine1" ? pos - r.Fwd * 0.12f * r.M : pos - r.Fwd * 0.07f * r.M + r.Up * 0.03f * r.M;
                r.Attach(bone, mk, at, r.Body, made);
                back.Anchors.Add(mk);
            }
            r.Sk.AddChild(back); made.Add(back);
            foreach (var sd in new[] { 1, -1 })
            {
                var hip = r.Pos(sd > 0 ? "Bip01 L Thigh" : "Bip01 R Thigh");
                var v = new Cloth { Cols = 4, Rows = 8, Width = 0.22f * g, Length = 0.6f * g, Behind = false, Stiff = 0.6f, Light = true, Mat = veilMat };
                foreach (var f in new[] { 0.1f, -0.1f })
                {
                    var mk = new Node3D();
                    r.Attach("Bip01 Pelvis", mk, hip + (r.Side * sd * 0.16f + r.Fwd * f + r.Up * 0.1f) * r.M, r.Body, made);
                    v.Anchors.Add(mk);
                }
                r.Sk.AddChild(v); made.Add(v);
            }
        }

        static Texture2D VeilTexture(Color[] pal)
        {
            var img = Image.CreateEmpty(32, 64, false, Image.Format.Rgba8);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 32; x++)
                {
                    bool hem = y > 58 || x < 2 || x > 29;
                    float fade = 1f - 0.5f * y / 64f;
                    var c = hem ? new Color(pal[2], 1f) : new Color(1, 1, 1, fade);
                    img.SetPixel(x, y, c);
                }
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }
    }

    /// <summary>
    /// Pano com física simples (verlet): a primeira fileira presa nos pontos de apoio (interpolados), gravidade, vento
    /// (o mesmo da grama) e o corpo empurrando: com Behind, o pano não entra na frente do plano das costas.
    /// </summary>
    public partial class Cloth : MeshInstance3D
    {
        public int Cols = 6, Rows = 8;
        public float Width = 0.4f, Length = 0.9f, Stiff = 0.85f;
        public bool Behind = true, Light;
        public Material Mat;
        public readonly List<Node3D> Anchors = new List<Node3D>();
        Vector3[] p, prev;
        bool init;
        ImmediateMesh im;

        public override void _Ready()
        {
            TopLevel = true;
            CastShadow = ShadowCastingSetting.Off;
            im = new ImmediateMesh();
            Mesh = im;
            GlobalTransform = Transform3D.Identity;
        }

        Vector3 AnchorAt(float u)
        {
            if (Anchors.Count == 0) return Vector3.Zero;
            // 2 apoios: ombro esquerdo → direito; 3: o 3º (costas) só puxa o meio para trás
            var a = Anchors[0].GlobalPosition; var b = Anchors[Mathf.Min(1, Anchors.Count - 1)].GlobalPosition;
            var q = a.Lerp(b, u);
            if (Anchors.Count > 2) q = q.Lerp(Anchors[2].GlobalPosition, 0.35f * Mathf.Sin(u * Mathf.Pi));
            return q;
        }

        public override void _Process(double delta)
        {
            if (Anchors.Count < 2 || !IsInstanceValid(Anchors[0])) return;
            float dt = Mathf.Clamp((float)delta, 0.001f, 0.05f);
            var owner = GetParent() as Node3D;
            var body = owner?.GetParent() as Node3D;
            // eixos do corpo no mundo (pelo personagem: frente = +Z dele)
            var root = Anchors[0].GetParent()?.GetParent() as Node3D;   // Skeleton3D
            var basis = (root ?? this).GlobalTransform.Basis.Orthonormalized();
            Vector3 down = Vector3.Down;
            Vector3 left = (Anchors[0].GlobalPosition - Anchors[1].GlobalPosition).Normalized();
            Vector3 fwd = left.Cross(Vector3.Up).Normalized();
            if (Behind && Anchors.Count > 2) { var back = Anchors[2].GlobalPosition - AnchorAt(0.5f); if (back.Dot(fwd) > 0) fwd = -fwd; }
            else if (Behind) { }
            float seg = Length / (Rows - 1);
            int n = Cols * Rows;
            if (!init)
            {
                p = new Vector3[n]; prev = new Vector3[n];
                for (int r = 0; r < Rows; r++)
                    for (int c = 0; c < Cols; c++)
                    {
                        var top = AnchorAt(c / (float)(Cols - 1));
                        p[r * Cols + c] = prev[r * Cols + c] = top + down * seg * r - fwd * 0.02f * r;
                    }
                init = true;
            }
            // vento (o mesmo da grama), um pouco de agito
            Vector4 wind = new Vector4(1, 0.3f, 0.06f, 0);
            try { var w = RenderingServer.GlobalShaderParameterGet("lx_wind"); if (w.VariantType == Variant.Type.Vector4) wind = (Vector4)w; } catch { }
            float t = (float)(Time.GetTicksMsec() / 1000.0);
            var windF = new Vector3(wind.X, 0, wind.Y) * wind.Z * (Light ? 22f : 9f) * (0.6f + 0.4f * Mathf.Sin(t * 1.7f));
            var g = new Vector3(0, Light ? -4.5f : -9.8f, 0);
            float damp = Light ? 0.94f : 0.97f;
            for (int i = Cols; i < n; i++)
            {
                var v = (p[i] - prev[i]) * damp;
                prev[i] = p[i];
                float flutter = Light ? Mathf.Sin(t * 3.1f + i * 0.7f) * 0.6f : 0;
                p[i] += v + (g + windF + new Vector3(flutter, 0, flutter * 0.5f)) * dt * dt;
            }
            for (int c = 0; c < Cols; c++) { p[c] = prev[c] = AnchorAt(c / (float)(Cols - 1)); }
            float colSeg = Width / (Cols - 1);
            var topMid = AnchorAt(0.5f);
            for (int it = 0; it < 4; it++)
            {
                for (int r = 0; r < Rows; r++)
                    for (int c = 0; c < Cols; c++)
                    {
                        int i = r * Cols + c;
                        if (c + 1 < Cols) Keep(i, i + 1, colSeg, r == 0);
                        if (r + 1 < Rows) Keep(i, i + Cols, seg, r == 0);
                        if (r + 1 < Rows && c + 1 < Cols) Keep(i, i + Cols + 1, Mathf.Sqrt(seg * seg + colSeg * colSeg), r == 0, 0.5f);
                    }
                // corpo: o pano não passa para a frente do plano das costas
                if (Behind)
                    for (int i = Cols; i < n; i++)
                    {
                        float d = (p[i] - topMid).Dot(fwd);
                        float lim = -0.04f;
                        if (d > lim) p[i] -= fwd * (d - lim);
                    }
            }
            Rebuild();
        }

        void Keep(int a, int b, float rest, bool aPinned, float k = 1f)
        {
            var d = p[b] - p[a];
            float len = d.Length();
            if (len < 1e-5f) return;
            var corr = d * ((len - rest) / len) * Stiff * k;
            if (aPinned) p[b] -= corr;
            else { p[a] += corr * 0.5f; p[b] -= corr * 0.5f; }
        }

        void Rebuild()
        {
            im.ClearSurfaces();
            im.SurfaceBegin(Mesh.PrimitiveType.Triangles, Mat);
            for (int r = 0; r + 1 < Rows; r++)
                for (int c = 0; c + 1 < Cols; c++)
                {
                    int i = r * Cols + c;
                    Vector2 Uv(int rr, int cc) => new Vector2(cc / (float)(Cols - 1), rr / (float)(Rows - 1));
                    var nrm = (p[i + 1] - p[i]).Cross(p[i + Cols] - p[i]).Normalized();
                    void V(int rr, int cc) { im.SurfaceSetNormal(nrm); im.SurfaceSetUV(Uv(rr, cc)); im.SurfaceAddVertex(p[rr * Cols + cc]); }
                    V(r, c); V(r, c + 1); V(r + 1, c + 1);
                    V(r, c); V(r + 1, c + 1); V(r + 1, c);
                }
            im.SurfaceEnd();
        }
    }
}
