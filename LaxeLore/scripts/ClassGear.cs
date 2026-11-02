using System;
using System.Collections.Generic;
using Godot;

namespace LaxeLore
{
    /// <summary>
    /// PROJETO: peças extras de armadura por classe, presas nos ossos e pintadas com a paleta da classe
    /// (data/class_colors.json). Aparecem quando o personagem veste uma armadura (corpo) e crescem com o nível dela.
    /// Todas usam texturas pintadas na hora (degradê de cima para baixo, reflexo, sombra na borda, filete de acabamento,
    /// gravações e rebites, com relevo em normal map) — ver <see cref="Painted"/>.
    ///  · Fighter: armadura pesada — ombreiras compactas e pontiagudas (casco + 2 lâminas + crista de lâminas),
    ///    braçadeiras gravadas e joelheiras pontudas.
    ///  · Blade Runner: gótica — placas quase pretas com arcos ogivais gravados e acesos, acabamento prateado e
    ///    pináculos pequenos (discretos) nos ombros, cotovelos e joelhos (meio-termo com o modelo do Fighter).
    ///  · Knight (celestial): capa firme e longa, um estilo por armadura (clássica, asas, cauda dupla, real), forro de
    ///    outra cor, bordado e emblema; broches nos ombros.
    ///  · Priest: dois véus transparentes em camadas nas costas, encostados no corpo, com degradê e barra bordada.
    /// </summary>
    public static class ClassGear
    {
        [Flags] enum Pat { None = 0, Trim = 1, Rivets = 2, Filigree = 4, Gothic = 8, Facets = 16 }

        static readonly Dictionary<string, StandardMaterial3D> mats = new Dictionary<string, StandardMaterial3D>();

        /// <summary>
        /// Material de metal pintado: degradê <paramref name="hi"/> (em cima, com reflexo) → <paramref name="lo"/> (embaixo,
        /// com sombra na borda), mais os enfeites de <paramref name="pat"/> nas cores <paramref name="trim"/> e
        /// <paramref name="line"/>. Com <paramref name="glow"/>, as gravações acendem (textura de emissão).
        /// Nas malhas de esfera/cilindro o V vai de cima para baixo, então o degradê acompanha a peça.
        /// </summary>
        static StandardMaterial3D Painted(Color hi, Color lo, Color trim, Color line, Pat pat, float metallic, float rough, Color? glow = null, float glowE = 1.6f)
        {
            string key = $"{hi.ToHtml()}{lo.ToHtml()}{trim.ToHtml()}{line.ToHtml()}{(int)pat}{metallic}{rough}{glow?.ToHtml()}{glowE}";
            if (mats.TryGetValue(key, out var have) && GodotObject.IsInstanceValid(have)) return have;
            const int S = 128;
            var alb = Image.CreateEmpty(S, S, false, Image.Format.Rgba8);
            var em = glow.HasValue ? Image.CreateEmpty(S, S, false, Image.Format.Rgba8) : null;
            var rng = new RandomNumberGenerator { Seed = (ulong)(uint)key.GetHashCode() };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (S - 1f), v = y / (S - 1f);
                    float sv = v * v * (3 - 2 * v);
                    var c = hi.Lerp(lo, sv);
                    c = c.Lightened(0.22f * Mathf.Exp(-Mathf.Pow((v - 0.2f) / 0.09f, 2)));      // reflexo de cima
                    if (v > 0.78f) c = c.Darkened((v - 0.78f) / 0.22f * 0.45f);                  // sombra na borda
                    float h = 0.5f; bool lit = false;
                    if (pat.HasFlag(Pat.Facets))
                    {
                        // facetas: cada face clareia de um lado e escurece do outro, aresta clara
                        float f = Mathf.PosMod(u * 6, 1);
                        c = f < 0.5f ? c.Lightened(0.2f * (0.5f - f)) : c.Darkened(0.5f * (f - 0.5f));
                        if (f < 0.05f || f > 0.97f) { c = c.Lerp(trim, 0.6f).Lightened(0.25f); h = 0.7f; }
                    }
                    if (pat.HasFlag(Pat.Filigree))
                    {
                        // duas ondas gravadas e losangos entre elas
                        float s8 = Mathf.Sin(u * Mathf.Tau * 8);
                        float w1 = 0.46f + 0.06f * s8, w2 = 0.6f - 0.06f * s8;
                        float dx = (Mathf.PosMod(u * 8, 1) - 0.75f) / 8 * S, dy = (v - 0.53f) * S;
                        if (Mathf.Abs(v - w1) * S < 1.1f || Mathf.Abs(v - w2) * S < 1.1f || Mathf.Abs(dx) + Mathf.Abs(dy) < 4f)
                        { c = line; h = 0.25f; lit = true; }
                    }
                    if (pat.HasFlag(Pat.Gothic))
                    {
                        // arcos ogivais (janela gótica) em 6 colunas: dois pés, o arco em ponta e uma rosácea dentro
                        float cw = S / 6f;
                        float X = (Mathf.PosMod(u * 6, 1) - 0.5f) * cw, Y = v * S, Y0 = 0.42f * S;
                        bool ln = false;
                        if (Y >= Y0 && Y <= 0.74f * S && Mathf.Abs(Mathf.Abs(X) - 7) < 1.1f) ln = true;
                        if (Y < Y0)
                        {
                            float cx = X <= 0 ? 7 : -7;
                            float d = new Vector2(X - cx, Y - Y0).Length();
                            if (Mathf.Abs(d - 14) < 1.1f && Mathf.Abs(X) <= 7.5f) ln = true;
                        }
                        float rd = new Vector2(X, Y - (Y0 - 1)).Length();
                        if (Mathf.Abs(rd - 3.6f) < 0.9f) ln = true;
                        if (Mathf.Abs(Y - 0.74f * S) < 1f) ln = true;                               // peitoril
                        if (Mathf.Abs(Mathf.Abs(X) - cw / 2) < 0.8f && Y > 0.3f * S && Y < 0.74f * S) ln = true;  // pináculo entre arcos
                        if (ln) { c = line.Darkened(0.15f); h = 0.2f; lit = true; }
                        else if (Mathf.Abs(X) < 6 && Y > 0.3f * S && Y < 0.74f * S) c = c.Darkened(0.18f);   // fundo da janela mais fundo
                    }
                    if (pat.HasFlag(Pat.Trim) && v > 0.84f && v < 0.92f)
                    {
                        float tv = (v - 0.84f) / 0.08f;
                        c = trim.Lightened(0.3f * (1 - tv)).Darkened(0.35f * tv); h = 0.78f; lit = false;
                    }
                    if (pat.HasFlag(Pat.Rivets))
                    {
                        float dx = (Mathf.PosMod(u * 10, 1) - 0.5f) * S / 10f, dy = (v - 0.79f) * S;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d < 2.6f) { float k = 1 - d / 2.6f; c = trim.Lightened(0.4f * k).Darkened(dy > 0 ? 0.3f * (1 - k) : 0); h = 0.5f + 0.45f * k; lit = false; }
                    }
                    c = c.Darkened(rng.Randf() * 0.05f);
                    alb.SetPixel(x, y, new Color(c, 1));
                    em?.SetPixel(x, y, lit ? glow.Value : Colors.Black);
                }
            alb.GenerateMipmaps();
            var m = new StandardMaterial3D
            {
                // fosco como as armaduras do jogo (sem reflexo de metal nem relevo): o volume fica pintado na textura
                AlbedoTexture = ImageTexture.CreateFromImage(alb), Metallic = 0, Roughness = 1, MetallicSpecular = 0.15f,
            };
            if (em != null)
            {
                em.GenerateMipmaps();
                m.EmissionEnabled = true; m.Emission = Colors.Black; m.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Add;
                m.EmissionTexture = ImageTexture.CreateFromImage(em); m.EmissionEnergyMultiplier = glowE;
            }
            mats[key] = m;
            return m;
        }

        static StandardMaterial3D Glow(Color c, float e) => new StandardMaterial3D
        {
            AlbedoColor = c, EmissionEnabled = true, Emission = c, EmissionEnergyMultiplier = e, Roughness = 1f, MetallicSpecular = 0.15f,
        };

        static MeshInstance3D Mi(Mesh mesh, Material mat, Vector3 pos = default, Vector3? scale = null, Vector3 rotDeg = default) =>
            new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Position = pos, Scale = scale ?? Vector3.One, RotationDegrees = rotDeg };

        static Mesh Dome(float r, float h, int seg = 24) => new SphereMesh { Radius = r, Height = h, IsHemisphere = true, RadialSegments = seg, Rings = 8 };
        static Mesh Ring(float a, float b) => new TorusMesh { InnerRadius = a, OuterRadius = b, Rings = 28, RingSegments = 8 };

        /// <summary>Lâmina pontuda (pirâmide achatada) com a base na origem, apontando para +Y.</summary>
        static Node3D Blade(float h, float w, Material mat, float flat = 0.32f)
        {
            var n = new Node3D();
            n.AddChild(Mi(new CylinderMesh { TopRadius = 0, BottomRadius = w, Height = h, RadialSegments = 4, Rings = 1 }, mat, new Vector3(0, h / 2, 0), new Vector3(flat, 1, 1), new Vector3(0, 45, 0)));
            return n;
        }

        /// <summary>Pináculo gótico pequeno: base quadrada prateada e agulha de quatro faces.</summary>
        static Node3D Spire(float h, float w, Material body, Material baseMat)
        {
            var n = new Node3D();
            n.AddChild(Mi(new BoxMesh { Size = new Vector3(w * 1.9f, w * 0.9f, w * 1.9f) }, baseMat, new Vector3(0, w * 0.45f, 0), null, new Vector3(0, 45, 0)));
            n.AddChild(Mi(new CylinderMesh { TopRadius = 0, BottomRadius = w, Height = h, RadialSegments = 4, Rings = 1 }, body, new Vector3(0, w * 0.9f + h / 2, 0)));
            return n;
        }

        /// <summary>Pedra com aro (broche): a pedra acesa e o aro de metal.</summary>
        static Node3D Gem(float r, Color c, Material bezel, float e = 0.35f)
        {
            var n = new Node3D();
            n.AddChild(Mi(Dome(r, r * 1.1f, 16), Glow(c, e)));
            n.AddChild(Mi(Ring(r * 0.95f, r * 1.35f), bezel, default, new Vector3(1, 0.5f, 1)));
            return n;
        }

        /// <summary>Base com Y para cima e o lado de fora no X (para o lado <paramref name="sd"/>).</summary>
        static Basis Outward(Rig r, int sd, float tilt) => new Basis(r.Side * sd, r.Up, r.Fwd * sd).Rotated(r.Fwd, -sd * tilt);

        /// <summary>Monta as peças da classe. Devolve os nós criados (para tirar quando trocar a armadura).</summary>
        public static List<Node> Build(Node3D model, int baseClass, Color[] pal, int armorLevel, string armorId = "")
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
                case 5: Knight(rig, pal, grow, Variant(armorId), made); break;
                case 8: Priest(rig, pal, grow, made); break;
            }
            return made;
        }

        /// <summary>Variante estável por armadura (0..3): cada armadura do Knight tem a sua capa.</summary>
        static int Variant(string id)
        {
            int h = 0;
            foreach (var ch in id ?? "") { if (ch == '+' || ch == '*' || ch == '~') break; h = h * 31 + ch; }
            return (int)((uint)h % 4);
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

            /// <summary>Direção "para fora" perpendicular ao osso (para enfeites no lado de fora do braço).</summary>
            public Vector3 OutOf(Vector3 along, int sd)
            {
                var a = along.Normalized();
                var o = Side * sd - a * a.Dot(Side * sd);
                if (o.Length() < 0.3f) o = -Fwd - a * a.Dot(-Fwd);
                return o.Normalized();
            }
        }

        // ------------------------------------------------------------------ Fighter: armadura pesada
        static void Fighter(Rig r, Color[] pal, float g, List<Node> made)
        {
            var steelC = pal[1].Lerp(pal[0], 0.25f).Lerp(new Color(0.3f, 0.29f, 0.3f), 0.45f);
            var shell = Painted(pal[0].Lightened(0.2f), pal[0].Darkened(0.55f), pal[2], pal[0].Darkened(0.7f), Pat.Trim | Pat.Rivets | Pat.Filigree, 0.55f, 0.36f);
            var steel = Painted(steelC.Lightened(0.2f), steelC.Darkened(0.5f), pal[2], steelC.Darkened(0.6f), Pat.Trim | Pat.Rivets, 0.85f, 0.3f);
            var etched = Painted(pal[0].Darkened(0.1f), pal[0].Darkened(0.6f), pal[2], pal[1], Pat.Trim | Pat.Filigree, 0.85f, 0.3f);
            var gold = Painted(pal[2].Lightened(0.35f), pal[2].Darkened(0.45f), pal[2], pal[2], Pat.None, 0.9f, 0.25f);
            var edge = Painted(pal[2].Lightened(0.15f), pal[2].Darkened(0.5f), pal[2], pal[2], Pat.Facets, 0.95f, 0.2f);
            foreach (var sd in new[] { 1, -1 })
            {
                string L = sd > 0 ? "L" : "R";
                // ombreira compacta: casco vermelho gravado, 2 lâminas de aço por baixo, crista de 3 lâminas pontudas e uma ponta para fora
                var sh = r.Pos($"Bip01 {L} UpperArm");
                var pa = new Node3D();
                float R = 0.095f * g;
                for (int i = 2; i >= 1; i--)
                {
                    float rad = R * (1 - 0.1f * i);
                    var pos = new Vector3(0.02f * i * g, -0.03f * i * g, 0); var rot = new Vector3(0, 0, -16 * i);
                    pa.AddChild(Mi(Dome(rad, rad * 0.95f), steel, pos, new Vector3(1.1f, 0.72f, 1.0f), rot));
                    pa.AddChild(Mi(Ring(rad * 0.96f, rad * 1.03f), gold, pos, new Vector3(1.1f, 0.35f, 1.0f), rot));
                }
                pa.AddChild(Mi(Dome(R, R * 1.0f), shell, default, new Vector3(1.12f, 0.72f, 1.02f)));
                pa.AddChild(Mi(Ring(R * 0.97f, R * 1.045f), gold, default, new Vector3(1.12f, 0.3f, 1.02f)));
                for (int k = -1; k <= 1; k++)
                {
                    var fin = Blade(k == 0 ? 0.095f * g : 0.065f * g, 0.024f * g, edge);
                    fin.Position = new Vector3(0.008f * g, R * 0.3f, k * 0.032f * g);
                    fin.RotationDegrees = new Vector3(k * 24, 0, -18);
                    pa.AddChild(fin);
                }
                var tipOut = Blade(0.045f * g, 0.018f * g, edge);
                tipOut.Position = new Vector3(R * 1.02f, -0.004f, 0); tipOut.RotationDegrees = new Vector3(0, 0, -100);
                pa.AddChild(tipOut);
                r.Attach($"Bip01 {L} UpperArm", pa, sh + (r.Up * 0.03f + r.Side * sd * 0.015f) * r.M, Outward(r, sd, 0.3f), made);

                // braçadeira gravada com dois anéis dourados e uma lâmina para o cotovelo
                var fa = r.Pos($"Bip01 {L} Forearm"); var hd = r.Pos($"Bip01 {L} Hand");
                var arm = hd - fa;
                r.Attach($"Bip01 {L} Forearm", Mi(new CylinderMesh { TopRadius = 0.05f * g, BottomRadius = 0.062f * g, Height = 0.17f, RadialSegments = 16 }, etched), fa.Lerp(hd, 0.55f), r.Toward(arm), made);
                foreach (var f in new[] { 0.3f, 0.82f })
                    r.Attach($"Bip01 {L} Forearm", Mi(Ring(0.053f * g, 0.066f * g), gold), fa.Lerp(hd, f), r.Toward(arm), made);
                var o = r.OutOf(arm, sd);
                r.Attach($"Bip01 {L} Forearm", Blade(0.06f * g, 0.016f * g, edge), fa.Lerp(hd, 0.3f) + o * 0.05f * r.M, r.Toward(o * 0.7f - arm.Normalized() * 0.7f), made);

                // joelheira pontuda: casco alongado, filete dourado e uma lâmina para cima
                var kn = r.Pos($"Bip01 {L} Calf");
                var kp = new Node3D();
                kp.AddChild(Mi(Dome(0.05f * g, 0.05f * g, 18), shell, default, new Vector3(1, 0.5f, 1.4f)));
                kp.AddChild(Mi(Ring(0.048f * g, 0.055f * g), gold, default, new Vector3(1, 0.3f, 1.4f)));
                var kb = Blade(0.045f * g, 0.014f * g, edge, 0.4f); kb.Position = new Vector3(0, 0.012f * g, 0.06f * g); kb.RotationDegrees = new Vector3(70, 0, 0);
                kp.AddChild(kb);
                r.Attach($"Bip01 {L} Calf", kp, kn + r.Fwd * 0.06f * r.M, r.Toward(r.Fwd, 0) * Basis.Identity, made);
            }
        }

        // ------------------------------------------------------------------ Blade Runner: gótico
        static void BladeRunner(Rig r, Color[] pal, float g, int lvl, List<Node> made)
        {
            var darkC = pal[1].Lerp(new Color(0.05f, 0.04f, 0.07f), 0.3f);
            // placa: roxo profundo → quase preto, janelas góticas gravadas e acesas no magenta, filete prateado
            var plateM = Painted(pal[0].Darkened(0.3f), darkC, pal[2], pal[3], Pat.Gothic | Pat.Trim, 0.8f, 0.32f, pal[3], 0.35f);
            var silver = Painted(pal[2].Lightened(0.35f), pal[2].Darkened(0.5f), pal[2], pal[2], Pat.None, 0.92f, 0.22f);
            var spireM = Painted(darkC.Lightened(0.3f), darkC, pal[2], pal[2], Pat.Facets, 0.9f, 0.22f);
            bool high = lvl >= 40;
            foreach (var sd in new[] { 1, -1 })
            {
                string L = sd > 0 ? "L" : "R";
                // ombreira gótica: casco com janelas, uma lâmina embaixo e uma fileira de pináculos pequenos
                var sh = r.Pos($"Bip01 {L} UpperArm");
                var pa = new Node3D();
                float R = 0.088f * g;
                pa.AddChild(Mi(Dome(R * 0.76f, R * 0.75f), plateM, new Vector3(0.036f * g, -0.056f * g, 0), new Vector3(1.1f, 0.72f, 1), new Vector3(0, 0, -30)));
                pa.AddChild(Mi(Ring(R * 0.73f, R * 0.8f), silver, new Vector3(0.036f * g, -0.056f * g, 0), new Vector3(1.1f, 0.35f, 1), new Vector3(0, 0, -30)));
                pa.AddChild(Mi(Dome(R * 0.88f, R * 0.85f), plateM, new Vector3(0.02f * g, -0.03f * g, 0), new Vector3(1.1f, 0.72f, 1), new Vector3(0, 0, -16)));
                pa.AddChild(Mi(Ring(R * 0.85f, R * 0.92f), silver, new Vector3(0.02f * g, -0.03f * g, 0), new Vector3(1.1f, 0.35f, 1), new Vector3(0, 0, -16)));
                pa.AddChild(Mi(Dome(R, R * 1.05f), plateM, default, new Vector3(1.1f, 0.75f, 1.05f)));
                pa.AddChild(Mi(Ring(R * 0.97f, R * 1.04f), silver, default, new Vector3(1.1f, 0.35f, 1.05f)));
                int n = high ? 3 : 2;
                for (int i = 0; i < n; i++)
                {
                    float f = n == 1 ? 0 : (i - (n - 1) / 2f) / (n - 1);
                    var s = Spire((Mathf.Abs(f) < 0.01f ? 0.06f : 0.045f) * g, 0.011f * g, spireM, silver);
                    s.Position = new Vector3(0.01f * g, R * 0.45f, f * 0.06f * g);
                    s.RotationDegrees = new Vector3(f * 20, 0, -14);
                    pa.AddChild(s);
                }
                r.Attach($"Bip01 {L} UpperArm", pa, sh + (r.Up * 0.03f + r.Side * sd * 0.012f) * r.M, Outward(r, sd, 0.3f), made);

                // avambraço gótico com aros prateados e um pináculo pequeno no cotovelo
                var fa = r.Pos($"Bip01 {L} Forearm"); var hd = r.Pos($"Bip01 {L} Hand");
                var arm = hd - fa;
                r.Attach($"Bip01 {L} Forearm", Mi(new CylinderMesh { TopRadius = 0.048f * g, BottomRadius = 0.058f * g, Height = 0.17f, RadialSegments = 16 }, plateM), fa.Lerp(hd, 0.55f), r.Toward(arm), made);
                foreach (var f in new[] { 0.3f, 0.82f })
                    r.Attach($"Bip01 {L} Forearm", Mi(Ring(0.05f * g, 0.06f * g), silver), fa.Lerp(hd, f), r.Toward(arm), made);
                var o = r.OutOf(arm, sd);
                r.Attach($"Bip01 {L} Forearm", Spire(0.04f * g, 0.01f * g, spireM, silver), fa.Lerp(hd, 0.12f) + o * 0.04f * r.M, r.Toward(o * 0.6f - arm.Normalized() * 0.8f), made);

                // joelheira gótica com pináculo
                var kn = r.Pos($"Bip01 {L} Calf");
                var kp = new Node3D();
                kp.AddChild(Mi(Dome(0.048f * g, 0.048f * g, 18), plateM, default, new Vector3(1, 0.5f, 1.4f)));
                kp.AddChild(Mi(Ring(0.046f * g, 0.053f * g), silver, default, new Vector3(1, 0.3f, 1.4f)));
                var ks = Spire(0.035f * g, 0.009f * g, spireM, silver); ks.Position = new Vector3(0, 0.012f * g, 0.06f * g); ks.RotationDegrees = new Vector3(70, 0, 0);
                kp.AddChild(ks);
                r.Attach($"Bip01 {L} Calf", kp, kn + r.Fwd * 0.055f * r.M, r.Toward(r.Fwd), made);
            }
        }

        // ------------------------------------------------------------------ Knight: capa (celestial)
        static readonly string[] CapeNames = { "Clássica", "Asas", "Cauda dupla", "Real" };

        static void Knight(Rig r, Color[] pal, float g, int variant, List<Node> made)
        {
            var nk = r.Pos("Bip01 Neck");
            var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/cloth.gdshader") };
            mat.SetShaderParameter("tex", CapeTexture(pal, variant));
            // forro: branco perolado nas capas escuras, azul nas claras
            mat.SetShaderParameter("lining", variant == 1 ? pal[1].Lightened(0.15f) : pal[3].Lerp(pal[1], 0.55f));
            mat.SetShaderParameter("sheen", 0f);
            float len = variant switch { 1 => 1.05f, 2 => 1.1f, 3 => 0.98f, _ => 1.02f };
            float wid = variant switch { 1 => 0.66f, 3 => 0.64f, _ => 0.6f };
            // capa pesada: pano firme (dobra pouco, balança devagar)
            var cape = new Cloth { Cols = 8, Rows = 13, Width = wid * g, Length = len * g, Behind = true, Stiff = 1f, Bend = 0.7f, Mat = mat };
            var gold = Painted(pal[2].Lightened(0.3f), pal[2].Darkened(0.4f), pal[2], pal[2], Pat.None, 0.5f, 0.45f);
            // pontos de apoio: ombros (um pouco atrás), presos no osso do pescoço/clavícula; broche dourado com pedra em cada ombro
            foreach (var (bone, pos) in new[] { ("Bip01 L Clavicle", r.Pos("Bip01 L UpperArm")), ("Bip01 R Clavicle", r.Pos("Bip01 R UpperArm")), ("Bip01 Spine1", r.Pos("Bip01 Spine1")) })
            {
                var mk = new Node3D { Name = "CapeAnchor" };
                var p = bone == "Bip01 Spine1" ? pos - r.Fwd * 0.12f * r.M : pos.Lerp(nk, 0.15f) - r.Fwd * 0.08f * r.M + r.Up * 0.03f * r.M;
                r.Attach(bone, mk, p, r.Body, made);
                cape.Anchors.Add(mk);
                if (bone != "Bip01 Spine1")
                    r.Attach(bone, Gem(0.024f * g, pal[3], gold), pos.Lerp(nk, 0.3f) + (r.Up * 0.05f - r.Fwd * 0.01f) * r.M, r.Toward(r.Up + r.Fwd * 0.6f), made);
            }
            cape.Body = r.Sk; cape.FwdLocal = r.Fwd; r.Sk.AddChild(cape);
            made.Add(cape);
        }

        /// <summary>Capa do Knight (4 estilos, um por armadura): 0 clássica (barra em pontas, escudo), 1 asas (penas
        /// brancas → azul, sol dourado), 2 cauda dupla (céu estrelado, estrela de 8 pontas), 3 real (gola de arminho,
        /// franja dourada, cruz no círculo). Todas com degradê, dobras, trama e faixa dourada com bisel.
        /// Alfa: 1 = tecido, 0,8 = dourado (aparece no avesso), 0 = recorte.</summary>
        static Texture2D CapeTexture(Color[] pal, int variant)
        {
            const int W = 128, H = 256;
            var img = Image.CreateEmpty(W, H, false, Image.Format.Rgba8);
            var rng = new RandomNumberGenerator { Seed = (ulong)(7 + variant) };
            var cTop = variant switch { 1 => pal[0].Lightened(0.1f), 2 => pal[1].Darkened(0.25f), _ => pal[1].Lightened(0.12f) };
            var cBot = variant switch { 1 => pal[3].Lerp(pal[1], 0.35f), 2 => pal[1].Darkened(0.6f), _ => pal[1].Darkened(0.45f) };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (W - 1f), v = y / (H - 1f);
                    float hemY; float cut = 999;
                    switch (variant)
                    {
                        case 1: hemY = 0.9f + 0.075f * Mathf.Sin(Mathf.Pi * Mathf.PosMod(u * 5, 1)); break;
                        case 2:
                            hemY = 0.88f + 0.1f * (1 - Mathf.Abs(Mathf.PosMod(u * 2, 1) - 0.5f) * 2);
                            if (v > 0.45f) cut = (Mathf.Abs(u - 0.5f) - (v - 0.45f) * 0.16f) * W;     // abertura do meio
                            break;
                        case 3: hemY = 0.975f; break;
                        default: hemY = 0.9f + 0.085f * (1 - Mathf.Abs(Mathf.PosMod(u * 6, 1) - 0.5f) * 2); break;
                    }
                    bool fringe = variant == 3 && v > 0.935f && x % 3 == 0;
                    if (v > hemY || cut < 0 || fringe) { img.SetPixel(x, y, new Color(0, 0, 0, 0)); continue; }
                    // tecido: degradê, dobras (mais fundas embaixo), sombra dos ombros e trama
                    var c = cTop.Lerp(cBot, v * v * (3 - 2 * v));
                    if (variant == 1)
                    {
                        // penas: fileiras de escamas arredondadas com contorno azul e brilho em cima de cada uma
                        float fy = v * 11, row = Mathf.Floor(fy);
                        float lx = Mathf.PosMod(u * 7 + row * 0.5f, 1);
                        float edge = 1 - 0.75f * Mathf.Sin(Mathf.Pi * lx);
                        float d = Mathf.PosMod(fy, 1) - edge;
                        if (Mathf.Abs(d) < 0.07f) c = c.Lerp(pal[1], 0.45f);
                        else if (d < 0) c = c.Lightened(0.1f * (1 + d));
                        else c = c.Darkened(0.12f * d);
                    }
                    if (variant == 2)
                    {
                        float rr = rng.Randf();
                        if (rr < 0.005f) c = Colors.White;
                        else if (rr < 0.009f) c = pal[3].Lightened(0.3f);
                    }
                    float fold = Mathf.Sin(u * Mathf.Pi * 7 + Mathf.Sin(v * 6) * 0.5f);
                    float depth = 0.3f + v * 0.7f;
                    c = fold > 0 ? c.Lightened(0.1f * fold * depth) : c.Darkened(-0.2f * fold * depth);
                    if (v < 0.07f) c = c.Darkened((0.07f - v) / 0.07f * 0.3f);
                    if (((x + y) & 1) == 0) c = c.Darkened(0.03f);
                    c = c.Darkened(rng.Randf() * 0.035f);
                    float a = 1f;
                    // gola de arminho (real): faixa branca com pintinhas douradas
                    if (variant == 3 && v < 0.1f)
                    {
                        c = pal[0].Lightened(0.15f).Darkened(v * 1.5f);
                        if (Mathf.PosMod(x + (y / 8) * 4, 8) < 1.5f && Mathf.PosMod(y, 8) < 3) c = pal[2];
                        if (v > 0.09f) c = pal[2].Darkened(0.2f);
                    }
                    // faixa dourada (lados, barra e abertura) com bisel e linha escura por dentro
                    float fromHem = (hemY - v) * H;
                    int side = Mathf.Min(x, W - 1 - x);
                    float band = Mathf.Min(Mathf.Min(side, fromHem), cut);
                    if (variant == 3 && v > 0.935f) band = 0;   // franja toda dourada
                    if (band < 5) { float k = band / 5f; c = pal[2].Lightened(0.3f * (1 - k)).Darkened(0.3f * k); a = 0.8f; }
                    else if (band < 6.5f) c = c.Darkened(0.45f);
                    else if (band >= 8 && band < 13 && variant != 1)
                    {
                        float along = side <= Mathf.Min(fromHem, cut) ? y : x;
                        float dd = Mathf.Abs(Mathf.PosMod(along, 10) - 5) + Mathf.Abs(band - 10.5f);
                        if (dd < 2.4f) { c = (dd < 1.1f ? pal[3] : pal[2]).Lightened(0.1f); a = 0.8f; }
                    }
                    img.SetPixel(x, y, new Color(c, a));
                }
            Emblem(img, pal, variant);
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        /// <summary>Emblema no meio das costas da capa (um por estilo), com sombra em volta.</summary>
        static void Emblem(Image img, Color[] pal, int variant)
        {
            int W = img.GetWidth(), cx = W / 2;
            int cy = variant == 3 ? 70 : 62;
            for (int y = cy - 36; y < cy + 40; y++)
                for (int x = cx - 30; x < cx + 30; x++)
                {
                    var cur = img.GetPixel(x, y);
                    if (cur.A < 0.5f) continue;
                    float X = x - cx, Y = y - cy, ax = Mathf.Abs(X), ay = Mathf.Abs(Y);
                    float dist = Mathf.Sqrt(X * X + Y * Y), ang = Mathf.Atan2(Y, X);
                    Color? c = null; bool shadow = false;
                    switch (variant)
                    {
                        case 1:   // sol: disco com raios alternados
                        {
                            float ray = 15 + 9 * Mathf.Max(0, Mathf.Cos(ang * 12)) + 4 * Mathf.Max(0, Mathf.Cos(ang * 12 + Mathf.Pi));
                            if (dist < 9) c = pal[2].Lightened(0.35f * (1 - dist / 9));
                            else if (dist < 10.5f) c = pal[2].Darkened(0.3f);
                            else if (dist < ray) c = pal[2].Lerp(pal[0], 0.2f).Darkened((dist - 10) / 24 * 0.3f);
                            else if (dist < ray + 1.5f) shadow = true;
                            break;
                        }
                        case 2:   // estrela de 8 pontas
                        {
                            float k = Mathf.Abs(Mathf.Cos(ang * 4));
                            float rad = 7 + 22 * Mathf.Pow(k, 6) + 8 * Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 4 + Mathf.Pi / 4 * 4 / 4 + Mathf.Pi / 8 * 2)), 8);
                            if (dist < rad - 1.5f) c = (dist < 5 ? pal[3].Lightened(0.4f) : pal[2].Lightened(0.25f * (1 - dist / rad)));
                            else if (dist < rad) c = pal[2].Darkened(0.35f);
                            else if (dist < rad + 1.5f) shadow = true;
                            break;
                        }
                        case 3:   // cruz dentro do círculo
                        {
                            if (Mathf.Abs(dist - 20) < 2.2f) c = pal[2].Lightened(Y < 0 ? 0.25f : 0);
                            else if (dist < 18 && (ax < 3 || ay < 3)) c = pal[2].Lightened(0.15f);
                            else if (dist < 18) c = pal[0].Lerp(pal[3], 0.3f).Darkened((Y + 18) / 36 * 0.25f);
                            else if (dist < 23.5f) shadow = true;
                            break;
                        }
                        default:  // escudo esquartelado com cruz
                        {
                            float Yt = Y + 30, hh = 62;
                            float half = Yt < 36 ? 21 : 21 * (1 - (Yt - 36) / (hh - 36));
                            bool inside = Yt >= 0 && Yt < hh && ax < half;
                            if (inside)
                            {
                                if (ax > half - 2.5f || Yt < 2.5f) c = pal[2].Lightened(0.25f);
                                else if (ax < 2.2f || Mathf.Abs(Yt - 27) < 2.2f) c = pal[2].Lightened(0.1f);
                                else c = ((X < 0) ^ (Yt < 27)) ? pal[0] : pal[3].Lerp(pal[1], 0.4f);
                                c = c.Value.Darkened(Yt / hh * 0.3f);
                            }
                            else if (Yt >= -2 && Yt < hh + 2 && ax < half + 2) shadow = true;
                            break;
                        }
                    }
                    if (c.HasValue) img.SetPixel(x, y, new Color(c.Value, 0.8f));
                    else if (shadow) img.SetPixel(x, y, new Color(cur.Darkened(0.35f), cur.A));
                }
        }

        // ------------------------------------------------------------------ Priest: véus
        static void Priest(Rig r, Color[] pal, float g, List<Node> made)
        {
            var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/veil.gdshader") };
            mat.SetShaderParameter("tex", VeilTexture(pal, true));
            mat.SetShaderParameter("inner", pal[0].Lightened(0.35f));
            mat.SetShaderParameter("shimmer_a", pal[3].Lightened(0.3f));
            mat.SetShaderParameter("shimmer_b", new Color(0.7f, 0.9f, 1f));
            var hipMat = (ShaderMaterial)mat.Duplicate();
            hipMat.SetShaderParameter("tex", VeilTexture(pal, false));
            var gold = Painted(pal[2].Lightened(0.35f), pal[2].Darkened(0.45f), pal[2], pal[2], Pat.None, 0.9f, 0.25f);
            // véu longo nas costas (dos ombros até abaixo do joelho) e dois véus curtos dos lados da cintura
            var back = new Cloth { Cols = 6, Rows = 10, Width = 0.34f * g, Length = 0.8f * g, Behind = true, Stiff = 0.75f, Light = true, Cling = 0.25f, BackGap = 0.025f, Mat = mat };
            foreach (var (bone, pos) in new[] { ("Bip01 L Clavicle", r.Pos("Bip01 L UpperArm")), ("Bip01 R Clavicle", r.Pos("Bip01 R UpperArm")), ("Bip01 Spine1", r.Pos("Bip01 Spine1")) })
            {
                var mk = new Node3D();
                var at = bone == "Bip01 Spine1" ? pos - r.Fwd * 0.1f * r.M : pos - r.Fwd * 0.055f * r.M + r.Up * 0.03f * r.M;
                r.Attach(bone, mk, at, r.Body, made);
                back.Anchors.Add(mk);
                if (bone != "Bip01 Spine1")
                    r.Attach(bone, Gem(0.018f * g, pal[3], gold), pos + (r.Up * 0.05f - r.Fwd * 0.02f) * r.M, r.Toward(r.Up + r.Fwd * 0.4f), made);
            }
            back.Body = r.Sk; back.FwdLocal = r.Fwd; r.Sk.AddChild(back); made.Add(back);
            // segundo véu por cima, mais curto e estreito, de outro tom (camadas)
            var over = new Cloth { Cols = 5, Rows = 8, Width = 0.26f * g, Length = 0.5f * g, Behind = true, Stiff = 0.75f, Light = true, Cling = 0.25f, BackGap = 0.035f, Mat = hipMat };
            foreach (var (bone, pos) in new[] { ("Bip01 L Clavicle", r.Pos("Bip01 L Clavicle")), ("Bip01 R Clavicle", r.Pos("Bip01 R Clavicle")), ("Bip01 Spine1", r.Pos("Bip01 Spine1")) })
            {
                var mk = new Node3D();
                var at = bone == "Bip01 Spine1" ? pos - r.Fwd * 0.11f * r.M : pos - r.Fwd * 0.07f * r.M + r.Up * 0.02f * r.M;
                r.Attach(bone, mk, at, r.Body, made);
                over.Anchors.Add(mk);
            }
            over.Body = r.Sk; over.FwdLocal = r.Fwd; r.Sk.AddChild(over); made.Add(over);
        }

        /// <summary>Véu: cor em degradê (lilás → destaque claro), transparência que diminui para baixo com dobras,
        /// brilhinhos, barra recortada em ondas com filete e bordado dourados; o das costas leva uma estrela.
        /// Alfa &gt; 0,9 = dourado opaco (o shader trata como metal).</summary>
        static Texture2D VeilTexture(Color[] pal, bool star)
        {
            const int W = 64, H = 128;
            var img = Image.CreateEmpty(W, H, false, Image.Format.Rgba8);
            var rng = new RandomNumberGenerator { Seed = 11 };
            var top = pal[0].Lerp(pal[3], 0.15f).Lightened(0.15f);
            var bot = pal[3].Lerp(Colors.White, 0.35f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (W - 1f), v = y / (H - 1f);
                    float hemY = 0.91f + 0.07f * Mathf.Sin(Mathf.Pi * Mathf.PosMod(u * 4, 1));
                    if (v > hemY) { img.SetPixel(x, y, new Color(0, 0, 0, 0)); continue; }
                    float fold = Mathf.Sin(u * Mathf.Pi * 6 + v * 2);
                    var c = top.Lerp(bot, v).Lightened(0.08f * Mathf.Max(0, fold));
                    float a = Mathf.Lerp(0.62f, 0.22f, v) + 0.08f * fold;
                    float fromHem = (hemY - v) * H;
                    if (fromHem < 3.5f || x < 2 || x > W - 3) { c = pal[2].Lightened(0.25f * fromHem / 3.5f); a = 1f; }
                    else if (fromHem >= 6 && fromHem < 11)
                    {
                        // bordado: florzinhas (4 pétalas) ao longo da barra
                        float px = Mathf.PosMod(x, 8) - 4, py = fromHem - 8.5f;
                        float d = Mathf.Sqrt(px * px + py * py);
                        if (d < 1.2f) { c = pal[3]; a = 1f; }
                        else if (Mathf.Abs(d - 2.2f) < 0.7f && (Mathf.Abs(px) < 0.8f || Mathf.Abs(py) < 0.8f)) { c = pal[2].Lightened(0.15f); a = 1f; }
                    }
                    else if (rng.Randf() < 0.006f) { c = Colors.White; a = 0.85f; }
                    if (star)
                    {
                        float sx = Mathf.Abs(x - W / 2f), sy = Mathf.Abs(y - 24f);
                        float s = sx * sy;
                        if ((sx < 1.3f && sy < 9) || (sy < 1.3f && sx < 7) || (s < 4 && sx + sy < 9)) { c = pal[2].Lightened(0.2f); a = 1f; }
                    }
                    img.SetPixel(x, y, new Color(c, a));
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
        public float Width = 0.4f, Length = 0.9f, Stiff = 0.85f, Bend = 0f, Cling = 0f, BackGap = 0.04f;
        public bool Behind = true, Light;
        public Material Mat;
        public readonly List<Node3D> Anchors = new List<Node3D>();
        Vector3[] p, prev;
        public Vector3[] Points => p;
        /// <summary>Esqueleto e a frente do corpo no espaço dele (Rig.Fwd).</summary>
        public Node3D Body; public Vector3 FwdLocal = Vector3.Back;
        public Vector3 DebugFwd;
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
            // frente do corpo: pelo esqueleto (a pose não engana); sem ele, pelo 3º apoio (que fica nas costas)
            if (Body != null && IsInstanceValid(Body))
            {
                var f = Body.GlobalTransform.Basis * FwdLocal; f.Y = 0;
                if (f.LengthSquared() > 1e-6f) fwd = f.Normalized();
            }
            else if (Behind && Anchors.Count > 2) { var back = Anchors[2].GlobalPosition - AnchorAt(0.5f); if (back.Dot(fwd) > 0) fwd = -fwd; }
            DebugFwd = fwd;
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
            var windF = new Vector3(wind.X, 0, wind.Y) * wind.Z * (Light ? 22f : 9f * (1 - Bend * 0.65f)) * (0.6f + 0.4f * Mathf.Sin(t * 1.7f));
            var g = new Vector3(0, Light ? -4.5f : -9.8f, 0);
            float damp = Light ? 0.94f : Bend > 0 ? 0.92f : 0.97f;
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
            for (int it = 0; it < (Bend > 0 ? 7 : 4); it++)
            {
                for (int r = 0; r < Rows; r++)
                    for (int c = 0; c < Cols; c++)
                    {
                        int i = r * Cols + c;
                        if (c + 1 < Cols) Keep(i, i + 1, colSeg, r == 0);
                        if (r + 1 < Rows) Keep(i, i + Cols, seg, r == 0);
                        if (r + 1 < Rows && c + 1 < Cols) Keep(i, i + Cols + 1, Mathf.Sqrt(seg * seg + colSeg * colSeg), r == 0, 0.5f);
                        // dobra: liga de 2 em 2 (pano firme, não amassa)
                        if (Bend > 0 && r + 2 < Rows) Keep(i, i + 2 * Cols, seg * 2, r == 0, Bend);
                        if (Bend > 0 && c + 2 < Cols) Keep(i, i + 2, colSeg * 2, r == 0, Bend);
                    }
                // corpo: o pano não passa para a frente do plano das costas
                if (Behind)
                    for (int i = Cols; i < n; i++)
                    {
                        float d = (p[i] - topMid).Dot(fwd);
                        float lim = -BackGap;
                        if (d > lim) p[i] -= fwd * (d - lim);
                        else if (Cling > 0) p[i] += fwd * (lim - d) * Cling;   // encosta no corpo (véus)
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
