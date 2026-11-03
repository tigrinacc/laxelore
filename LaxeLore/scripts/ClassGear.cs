using System.Linq;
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
    ///    pináculos pequenos (discretos); ombreira alongada com bico atrás e guarda alta no pescoço.
    ///  · Knight (celestial): capa firme e longa, um estilo por armadura (clássica, asas, cauda dupla, real), forro de
    ///    outra cor, bordado e emblema; broches nos ombros.
    ///  · Priest: dois véus transparentes em camadas nas costas, encostados no corpo, com degradê e barra bordada.
    /// </summary>
    public static class ClassGear
    {
        [Flags] enum Pat { None = 0, Trim = 1, Rivets = 2, Filigree = 4, Gothic = 8, Facets = 16 }

        static readonly FastNoiseLite mottleN = new FastNoiseLite { Frequency = 0.035f, FractalOctaves = 4, Seed = 3 };
        static readonly FastNoiseLite scratchN = new FastNoiseLite { Frequency = 0.25f, FractalOctaves = 2, Seed = 9, NoiseType = FastNoiseLite.NoiseTypeEnum.Cellular };
        /// <summary>Desgaste pintado (manchas grandes, arranhões finos e pontinhos): tira o aspecto liso das texturas
        /// novas, no estilo das pinturas originais.</summary>
        static Color Wear(Color c, int x, int y, float amount = 1f)
        {
            float m = mottleN.GetNoise2D(x, y);                       // -1..1
            c = m > 0 ? c.Darkened(m * 0.22f * amount) : c.Lightened(-m * 0.1f * amount);
            float sc = scratchN.GetNoise2D(x * 1.3f, y * 0.4f);
            if (sc > 0.85f) c = c.Lightened(0.18f * amount);              // arranhão claro
            else if (sc < -0.92f) c = c.Darkened(0.25f * amount);
            return c;
        }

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
                    c = Wear(c, x, y).Darkened(rng.Randf() * 0.07f);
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

        /// <summary>Liga a colisão do corpo no pano: marcas no pescoço e abaixo da bacia (coxas).</summary>
        static void BodyCollider(Rig r, Cloth cl, List<Node> made, float rx = 0.2f, float rz = 0.16f)
        {
            var top = new Node3D(); var bot = new Node3D();
            r.Attach("Bip01 Neck", top, r.Pos("Bip01 Neck") - r.Up * 0.04f * r.M, r.Body, made);
            r.Attach("Bip01 Pelvis", bot, r.Pos("Bip01 Pelvis") - r.Up * 0.45f * r.M, r.Body, made);
            cl.ColTop = top; cl.ColBot = bot; cl.ColRx = rx; cl.ColRz = rz;
            cl.Body = r.Sk; cl.FwdLocal = r.Fwd;
        }

        /// <summary>Monta as peças da classe. Devolve os nós criados (para tirar quando trocar a armadura).</summary>
        public static List<Node> Build(Node3D model, int baseClass, Color[] pal, int armorLevel, string armorId = "", List<MeshInstance3D> armor = null)
        {
            var made = new List<Node>();
            var sk = ModelKit.Skeleton(model);
            if (sk == null || pal == null) return made;
            var rig = Rig.From(sk);
            if (rig == null) return made;
            armorMeshes = armor ?? new List<MeshInstance3D>();
            covered.Clear(); deforms.Clear();
            float grow = Mathf.Clamp(0.85f + armorLevel / 100f * 0.5f, 0.85f, 1.35f);   // nível 1 → 0,85; 100 → 1,35
            // cada faixa de nível tem sua característica: iniciais (até o 13) ficam como no original; 14–34 detalhes leves;
            // 35–59 médios; 60+ completos. Dentro da faixa, cada armadura (de 5 em 5 níveis) muda o desenho (look 0..3).
            int tier = armorLevel < 14 ? 0 : armorLevel < 35 ? 1 : armorLevel < 60 ? 2 : 3;
            int look = (armorLevel / 5) % 4;
            switch (baseClass)
            {
                case 1: Fighter(rig, pal, grow, tier, look, made); break;
                case 2: Mechanician(rig, pal, grow, tier, look, made); break;
                case 3: BladeRunner(rig, pal, grow, tier, look, made); break;
                case 5: Knight(rig, pal, grow, Variant(armorId), tier, made); break;
                case 8: Priest(rig, pal, grow, tier, made); break;
            }
            CarveCovered();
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

        // ------------------------------------------------------------------ encaixe na armadura original
        /// <summary>Pedaço da armadura original medido pelos vértices (pose de descanso): caixa nos eixos do corpo
        /// (em metros, relativa à <see cref="C"/>) e o material da própria armadura (cor da classe) recortado no
        /// trecho da textura dessa parte. As peças novas cobrem esse pedaço e usam a mesma pintura.</summary>
        sealed class Patch
        {
            public Vector3 C;                 // centro (espaço do esqueleto)
            public float X0, X1, Y0, Y1, Z0, Z1;   // limites em metros nos eixos Side/Up/Fwd, relativos a C
            public ShaderMaterial Mat;
            public float Hx => (X1 - X0) / 2; public float Hy => (Y1 - Y0) / 2; public float Hz => (Z1 - Z0) / 2;
            /// <summary>Mesmo material com outro tom (lâminas mais escuras, por exemplo).</summary>
            public Material Tone(float k)
            {
                if (Mat == null) return null;
                var m = (ShaderMaterial)Mat.Duplicate();
                var lt = Mat.GetShaderParameter("level_tint");
                var c = lt.VariantType == Godot.Variant.Type.Color ? (Color)lt : Colors.White;
                m.SetShaderParameter("level_tint", new Color(c.R * k, c.G * k, c.B * k));
                return m;
            }
        }

        static List<MeshInstance3D> armorMeshes = new List<MeshInstance3D>();

        /// <summary>Malha original da peça (antes de recortar o que as peças novas cobrem).</summary>
        static Mesh OrigMesh(MeshInstance3D mi)
        {
            if (!GodotObject.IsInstanceValid(mi) || mi.Mesh == null || mi.Skin == null) return null;
            return mi.HasMeta("lx_orig_mesh") ? (Mesh)mi.GetMeta("lx_orig_mesh") : mi.Mesh;
        }

        /// <summary>Posição de descanso (espaço do esqueleto) de cada vértice da superfície, pelo osso de maior peso.
        /// Vértice sem osso válido = NaN.</summary>
        static Vector3[] RestPositions(MeshInstance3D mi, Mesh mesh, int surf, out Godot.Collections.Array arr) => RestPositions(mi, mesh, surf, out arr, out _);

        static Vector3[] RestPositions(MeshInstance3D mi, Mesh mesh, int surf, out Godot.Collections.Array arr, out Transform3D[] vbind)
        {
            vbind = null;
            arr = mesh.SurfaceGetArrays(surf);
            var sk = mi.GetParent() as Skeleton3D;
            var skin = mi.Skin;
            if (sk == null || skin == null) return null;
            var vtx = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var bones = arr[(int)Mesh.ArrayType.Bones].AsInt32Array();
            var wts = arr[(int)Mesh.ArrayType.Weights].AsFloat32Array();
            if (vtx.Length == 0 || bones.Length < vtx.Length || wts.Length != bones.Length) return null;
            int nb = skin.GetBindCount();
            var bindOk = new bool[nb]; var bindMat = new Transform3D[nb];
            for (int i = 0; i < nb; i++)
            {
                string n = skin.GetBindName(i);
                int b = string.IsNullOrEmpty(n) ? skin.GetBindBone(i) : sk.FindBone(n);
                bindOk[i] = b >= 0;
                bindMat[i] = b >= 0 ? sk.GetBoneGlobalRest(b) * skin.GetBindPose(i) : Transform3D.Identity;
            }
            int per = bones.Length / vtx.Length;
            var outp = new Vector3[vtx.Length];
            vbind = new Transform3D[vtx.Length];
            for (int v = 0; v < vtx.Length; v++)
            {
                int best = -1; float bw = -1;
                for (int k = 0; k < per; k++) if (wts[v * per + k] > bw) { bw = wts[v * per + k]; best = bones[v * per + k]; }
                bool ok = best >= 0 && best < nb && bindOk[best];
                outp[v] = ok ? bindMat[best] * vtx[v] : new Vector3(float.NaN, 0, 0);
                vbind[v] = ok ? bindMat[best] : Transform3D.Identity;
            }
            return outp;
        }

        /// <summary>Partes da armadura original que as peças novas cobrem (testes na pose de descanso).</summary>
        static readonly List<Func<Vector3, bool>> covered = new List<Func<Vector3, bool>>();
        /// <summary>Remodelagem das peças originais: deslocamento (espaço do esqueleto, pose de descanso) por vértice.
        /// A ombreira/joelheira da própria armadura cresce e muda de forma — mesma textura, nada sobrepondo.</summary>
        static readonly List<Func<Vector3, Vector3>> deforms = new List<Func<Vector3, Vector3>>();

        /// <summary>Tira das peças originais os triângulos que ficam por baixo das peças novas (a ombreira original
        /// atravessava a nova). Guarda a malha original para refazer quando trocar de armadura/classe.</summary>
        static void CarveCovered()
        {
            foreach (var mi in armorMeshes)
            {
                var orig = OrigMesh(mi);
                if (orig == null) continue;
                if (orig is ArrayMesh om && om.GetBlendShapeCount() > 0) continue;
                var am = new ArrayMesh();
                bool any = false;
                for (int surf = 0; surf < orig.GetSurfaceCount(); surf++)
                {
                    Godot.Collections.Array arr = null; Transform3D[] vb = null;
                    var rest = covered.Count > 0 || deforms.Count > 0 ? RestPositions(mi, orig, surf, out arr, out vb) : null;
                    if (rest == null) arr = orig.SurfaceGetArrays(surf);
                    if (rest != null && deforms.Count > 0)
                    {
                        var vtx = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                        bool moved = false;
                        for (int v = 0; v < vtx.Length; v++)
                        {
                            var q = rest[v];
                            if (float.IsNaN(q.X)) continue;
                            var dq = Vector3.Zero;
                            foreach (var f in deforms) dq += f(q);
                            if (dq.LengthSquared() < 1e-12f) continue;
                            vtx[v] = vb[v].AffineInverse() * (q + dq);
                            moved = true;
                        }
                        if (moved) { arr[(int)Mesh.ArrayType.Vertex] = vtx; any = true; }
                    }
                    var idx = arr[(int)Mesh.ArrayType.Index].AsInt32Array();
                    if (idx.Length == 0) { idx = new int[arr[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length]; for (int i = 0; i < idx.Length; i++) idx[i] = i; }
                    if (rest != null)
                    {
                        var hid = new bool[rest.Length];
                        for (int v = 0; v < rest.Length; v++) { var q = rest[v]; if (float.IsNaN(q.X)) continue; foreach (var f in covered) if (f(q)) { hid[v] = true; break; } }
                        var keep = new List<int>(idx.Length);
                        for (int t = 0; t + 2 < idx.Length; t += 3)
                        {
                            if (hid[idx[t]] && hid[idx[t + 1]] && hid[idx[t + 2]]) { any = true; continue; }
                            keep.Add(idx[t]); keep.Add(idx[t + 1]); keep.Add(idx[t + 2]);
                        }
                        idx = keep.ToArray();
                    }
                    arr[(int)Mesh.ArrayType.Index] = idx;
                    var bones = arr[(int)Mesh.ArrayType.Bones].AsInt32Array();
                    int nv = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length;
                    var flags = nv > 0 && bones.Length / nv == 8 ? Mesh.ArrayFormat.FlagUse8BoneWeights : 0;
                    am.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr, null, null, flags);
                    am.SurfaceSetMaterial(surf, orig.SurfaceGetMaterial(surf));
                }
                var ov = new Material[orig.GetSurfaceCount()];
                for (int i = 0; i < ov.Length; i++) ov[i] = mi.GetSurfaceOverrideMaterial(i);
                if (any) { mi.SetMeta("lx_orig_mesh", orig); mi.Mesh = am; }
                else if (mi.Mesh != orig) mi.Mesh = orig;
                for (int i = 0; i < ov.Length; i++) mi.SetSurfaceOverrideMaterial(i, ov[i]);
            }
        }

        /// <summary>Junta os vértices das peças de armadura (posição de descanso) que passam no filtro.</summary>
        static Patch Measure(Rig r, Func<Vector3, bool> keep, Vector3 center)
        {
            var sk = r.Sk;
            var pts = new List<Vector3>();
            var votes = new Dictionary<(MeshInstance3D, int), List<Vector2>>();
            foreach (var mi in armorMeshes)
            {
                var mesh = OrigMesh(mi);
                if (mesh == null) continue;
                for (int surf = 0; surf < mesh.GetSurfaceCount(); surf++)
                {
                    var rest = RestPositions(mi, mesh, surf, out var arr);
                    if (rest == null) continue;
                    var uv = arr[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                    if (uv.Length != rest.Length) continue;
                    for (int v = 0; v < rest.Length; v++)
                    {
                        if (float.IsNaN(rest[v].X) || !keep(rest[v])) continue;
                        pts.Add(rest[v]);
                        if (!votes.TryGetValue((mi, surf), out var l)) votes[(mi, surf)] = l = new List<Vector2>();
                        l.Add(uv[v]);
                    }
                }
            }
            if (pts.Count < 8) return null;
            var pt = new Patch();
            // limites sem as pontas soltas (5% de cada lado)
            float Q(List<float> xs, float q) { xs.Sort(); return xs[Mathf.Clamp((int)(q * (xs.Count - 1)), 0, xs.Count - 1)]; }
            var xsL = new List<float>(); var ysL = new List<float>(); var zsL = new List<float>();
            foreach (var q in pts) { var d = (q - center) / r.M; xsL.Add(d.Dot(r.Side)); ysL.Add(d.Dot(r.Up)); zsL.Add(d.Dot(r.Fwd)); }
            pt.X0 = Q(xsL, 0.03f); pt.X1 = Q(xsL, 0.97f); pt.Y0 = Q(ysL, 0.03f); pt.Y1 = Q(ysL, 0.97f); pt.Z0 = Q(zsL, 0.03f); pt.Z1 = Q(zsL, 0.97f);
            pt.C = center;
            // material: a superfície com mais vértices no pedaço, recortada no trecho da textura dele
            (MeshInstance3D mi, int surf) top = default; int most = 0;
            foreach (var kv in votes) if (kv.Value.Count > most) { most = kv.Value.Count; top = kv.Key; }
            if (top.mi != null && top.mi.GetSurfaceOverrideMaterial(top.surf) is ShaderMaterial sm)
            {
                var us = votes[top].ConvertAll(u => u.X); var vs = votes[top].ConvertAll(u => u.Y);
                float u0 = Q(us, 0.1f), u1 = Q(us, 0.9f), v0 = Q(vs, 0.1f), v1 = Q(vs, 0.9f);
                if (u1 - u0 < 0.02f) { u0 -= 0.02f; u1 += 0.02f; }
                if (v1 - v0 < 0.02f) { v0 -= 0.02f; v1 += 0.02f; }
                pt.Mat = (ShaderMaterial)sm.Duplicate();
                pt.Mat.SetShaderParameter("uv_rect", new Vector4(u0, v0, u1 - u0, v1 - v0));
            }
            return pt;
        }

        /// <summary>Ombreira original do lado <paramref name="sd"/>: em cima e por fora da junta do ombro.</summary>
        static Patch ShoulderPatch(Rig r, int sd)
        {
            string L = sd > 0 ? "L" : "R";
            var sh = r.Pos($"Bip01 {L} UpperArm");
            return Measure(r, q =>
            {
                var d = (q - sh) / r.M;
                return d.Length() < 0.16f && d.Dot(r.Up) > -0.07f && d.Dot(r.Side * sd) > -0.03f;
            }, sh);
        }

        /// <summary>Joelheira original: em volta e na frente da junta do joelho.</summary>
        static Patch KneePatch(Rig r, int sd)
        {
            var kn = r.Pos(sd > 0 ? "Bip01 L Calf" : "Bip01 R Calf");
            return Measure(r, q => { var d = (q - kn) / r.M; return d.Length() < 0.11f && d.Dot(r.Fwd) > 0.0f; }, kn);
        }

        /// <summary>Raio do antebraço da armadura (para a braçadeira cobrir a de baixo) e o material dele.</summary>
        static (float rad, Material mat) ForearmFit(Rig r, int sd)
        {
            string L = sd > 0 ? "L" : "R";
            var fa = r.Pos($"Bip01 {L} Forearm"); var hd = r.Pos($"Bip01 {L} Hand");
            var ax = (hd - fa); float len2 = ax.LengthSquared();
            var radii = new List<float>();
            var pt = Measure(r, q =>
            {
                float t = (q - fa).Dot(ax) / len2;
                if (t < 0.3f || t > 0.85f) return false;
                float rr = (q - (fa + ax * t)).Length() / r.M;
                if (rr > 0.1f) return false;
                radii.Add(rr);
                return true;
            }, fa);
            if (pt == null || radii.Count < 8) return (0, null);
            radii.Sort();
            return (radii[(int)(radii.Count * 0.95f)], pt.Mat);
        }

        /// <summary>Registra o volume de uma ombreira nova (base em <paramref name="at"/>, eixos de <paramref name="b"/>,
        /// largura x profundidade em metros): o que da armadura original estiver em cima dessa base, dentro da elipse, some.</summary>
        static void Cover(Rig r, Vector3 at, Basis b, float w, float dp, float h)
        {
            var bx = b.X.Normalized(); var by = b.Y.Normalized(); var bz = b.Z.Normalized(); float m = r.M;
            float ax = w * 0.5f, az = dp * 0.5f;
            covered.Add(q =>
            {
                var d = (q - at) / m;
                float ly = d.Dot(by);
                if (ly < -0.015f || ly > h + 0.08f) return false;
                float lx = d.Dot(bx) / ax, lz = d.Dot(bz) / az;
                return lx * lx + lz * lz < 1.0f;
            });
        }

        static void CoverKnee(Rig r, Vector3 at, Basis b, float kw, float kh)
        {
            var bx = b.X.Normalized(); var by = b.Y.Normalized(); var bz = b.Z.Normalized(); float m = r.M;
            covered.Add(q =>
            {
                var d = (q - at) / m;
                float ly = d.Dot(by);
                if (ly < -0.012f || ly > 0.08f) return false;
                float lx = d.Dot(bx) / (kw * 0.5f), lz = d.Dot(bz) / (kh * 0.5f);
                return lx * lx + lz * lz < 1.0f;
            });
        }

        /// <summary>Malha em meia-esfera ajustada para cobrir a caixa (largura x, altura y, profundidade z em metros).</summary>
        static MeshInstance3D DomeFit(Material mat, float w, float h, float dpt, Vector3 pos = default, Vector3 rot = default, int seg = 24)
        {
            var mesh = Dome(0.5f, 0.5f, seg);
            var sz = mesh.GetAabb().Size;
            return Mi(mesh, mat, pos, new Vector3(w / sz.X, h / Mathf.Max(sz.Y, 1e-3f), dpt / sz.Z), rot);
        }

        // ------------------------------------------------------------------ remodelagem das peças originais
        /// <summary>Peso suave (1 no meio da peça, 0 na borda da esfera de raio <paramref name="rad"/> m).</summary>
        static float Falloff(float dist, float rad) { float t = Mathf.Clamp((dist - rad * 0.45f) / (rad * 0.55f), 0, 1); return 1 - t * t * (3 - 2 * t); }

        /// <summary>
        /// Remodela a ombreira original do lado <paramref name="sd"/>: <paramref name="grow"/> = quanto cresce a partir do
        /// meio, <paramref name="lift"/>/<paramref name="outw"/> = quanto sobe/sai para fora, <paramref name="back"/> = quanto
        /// a parte de trás estica para trás (bico gótico), <paramref name="peak"/> = quanto o topo vira uma crista em ponta.
        /// Devolve o topo da peça já remodelada (espaço do esqueleto) e o raio, para os enfeites.
        /// </summary>
        static (Vector3 top, Vector3 tail, float rad) ReshapeShoulder(Rig r, int sd, Patch pt, float grow, float lift, float outw, float back, float peak)
        {
            var sh = r.Pos(sd > 0 ? "Bip01 L UpperArm" : "Bip01 R UpperArm");
            var outv = r.Side * sd;
            float M = r.M;
            var c = sh + (r.Side * ((pt.X0 + pt.X1) / 2) + r.Up * ((pt.Y0 + pt.Y1) / 2) + r.Fwd * ((pt.Z0 + pt.Z1) / 2)) * M;
            float rad = Mathf.Clamp(Mathf.Max(pt.Hx, Mathf.Max(pt.Hy, pt.Hz)) * 1.35f, 0.08f, 0.2f);
            float topY = pt.Y1 - (pt.Y0 + pt.Y1) / 2;
            float halfZ = Mathf.Max(pt.Hz, 0.03f);
            deforms.Add(q =>
            {
                var d = (q - c) / M;
                float w = Falloff(d.Length(), rad);
                // só a peça do ombro: por fora e de cima (o tronco e o pescoço ficam como estão)
                float dOut = (q - sh).Dot(outv) / M, dUp = (q - sh).Dot(r.Up) / M;
                w *= Mathf.Clamp((dOut + 0.035f) / 0.03f, 0, 1) * Mathf.Clamp((dUp + 0.09f) / 0.04f, 0, 1);
                if (w <= 0) return Vector3.Zero;
                float up = d.Dot(r.Up), fz = d.Dot(r.Fwd);
                var dq = d * grow + r.Up * lift + outv * outw;
                if (back > 0 && fz < 0) dq += -r.Fwd * (-fz / halfZ) * back;                       // estica para trás
                if (peak > 0 && up > 0) dq += r.Up * peak * Mathf.Max(0, 1 - Mathf.Abs(fz) / halfZ) * (up / Mathf.Max(topY, 0.01f));   // crista
                return dq * w * M;
            });
            var top = c + (r.Up * (topY * (1 + grow) + lift + peak) + outv * outw) * M;
            var tail = c + (-r.Fwd * (halfZ * (1 + grow) + back) + r.Up * lift) * M;
            return (top, tail, rad);
        }

        /// <summary>Remodela a joelheira original: sai para a frente e o topo vira ponta.</summary>
        static Vector3 ReshapeKnee(Rig r, int sd, Patch kp, float push, float point, float grow)
        {
            var kn = r.Pos(sd > 0 ? "Bip01 L Calf" : "Bip01 R Calf");
            float M = r.M;
            var c = kn + (r.Side * ((kp.X0 + kp.X1) / 2) + r.Up * ((kp.Y0 + kp.Y1) / 2) + r.Fwd * ((kp.Z0 + kp.Z1) / 2)) * M;
            float rad = Mathf.Clamp(Mathf.Max(kp.Hx, kp.Hy) * 1.3f, 0.06f, 0.14f);
            float hy = Mathf.Max(kp.Hy, 0.02f);
            deforms.Add(q =>
            {
                var d = (q - c) / M;
                float w = Falloff(d.Length(), rad) * Mathf.Clamp(((q - kn).Dot(r.Fwd) / M + 0.005f) / 0.025f, 0, 1);
                if (w <= 0) return Vector3.Zero;
                float up = d.Dot(r.Up);
                var dq = r.Fwd * push + d * grow;
                if (up > 0) dq += r.Up * point * (up / hy) + r.Fwd * point * 0.5f * (up / hy);
                return dq * w * M;
            });
            return c + (r.Fwd * (kp.Hz + push) + r.Up * (hy + point)) * M;
        }

        // ------------------------------------------------------------------ Fighter: armadura pesada
        static void Fighter(Rig r, Color[] pal, float g, int tier, int look, List<Node> made)
        {
            // sem lâminas/espinhos: só a ombreira e a joelheira da própria armadura ficam mais pesadas (maiores, mais
            // altas, com uma crista suave), mais conforme o nível; o desenho muda de 5 em 5 níveis
            if (tier == 0) return;
            float growS = tier switch { 1 => 0.14f, 2 => 0.22f, _ => 0.3f };
            float peakS = tier switch { 1 => 0.006f, 2 => 0.01f, _ => 0.014f } * (look == 3 ? 1.5f : 1f);
            foreach (var sd in new[] { 1, -1 })
            {
                var pt = ShoulderPatch(r, sd);
                if (pt != null) ReshapeShoulder(r, sd, pt, grow: growS, lift: 0.006f * tier, outw: 0.005f * tier, back: look == 1 ? 0.02f : 0, peak: peakS);
                var kpt = KneePatch(r, sd);
                if (kpt != null) ReshapeKnee(r, sd, kpt, push: 0.008f * tier, point: 0.006f * tier, grow: 0.05f * tier);
            }
        }

        // ------------------------------------------------------------------ Mechanician: tecnológico
        /// <summary>
        /// Peças de máquina encaixadas na superfície da armadura (medida pelos vértices): núcleo de energia no peito,
        /// gerador nas costas com aletas acesas (exaustores no nível médio para cima) e medidor aceso no antebraço.
        /// Aço fosco pintado com rebites; a luz é verde-ciano. Nada preso na ombreira: ela deforma na animação e a peça soltaria.
        /// </summary>
        static void Mechanician(Rig r, Color[] pal, float g, int tier, int look, List<Node> made)
        {
            if (tier == 0) return;
            var techC = new Color("4dffb8");
            var steel = Painted(pal[2].Lightened(0.1f), pal[2].Darkened(0.6f), pal[2].Lightened(0.2f), pal[2], Pat.Rivets, 0, 1);
            var plate = Painted(pal[1].Lightened(0.3f), pal[1].Darkened(0.2f), pal[2], techC.Darkened(0.3f), Pat.Trim | Pat.Rivets, 0, 1);
            var glow = Glow(techC, 1.3f);
            var pipeM = Painted(pal[2].Darkened(0.2f), pal[1].Darkened(0.1f), pal[2], pal[2], Pat.Rivets, 0, 1);
            var glowDim = Glow(techC.Darkened(0.25f), 0.7f);
            float k = 1f + 0.12f * (tier - 1);
            var sp = r.Pos("Bip01 Spine1"); var nk = r.Pos("Bip01 Neck");
            var chestC = sp.Lerp(nk, 0.45f);
            var coreC = sp.Lerp(nk, 0.75f);

            // peito: superfície da couraça no meio do peito
            var front = Measure(r, q => { var d = (q - coreC) / r.M; return Mathf.Abs(d.Dot(r.Side)) < 0.12f && Mathf.Abs(d.Dot(r.Up)) < 0.05f && d.Dot(r.Fwd) > 0; }, coreC);
            float fz = front != null ? front.Z1 : 0.13f;
            var core = new Node3D();
            float cr = 0.022f * k;
            core.AddChild(Mi(new CylinderMesh { TopRadius = cr * 1.25f, BottomRadius = cr * 1.4f, Height = 0.008f, RadialSegments = 20 }, plate, new Vector3(0, 0.002f, 0)));
            core.AddChild(Mi(Ring(cr * 0.85f, cr * 1.2f), steel, new Vector3(0, 0.007f, 0), new Vector3(1, 0.6f, 1)));
            core.AddChild(Mi(Dome(cr * 0.8f, cr * 0.5f, 18), glow, new Vector3(0, 0.006f, 0)));
            if (tier >= 2)   // parafusos em volta do aro
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.Tau / 6 + 0.26f;
                    core.AddChild(Mi(new SphereMesh { Radius = 0.0028f, Height = 0.0035f, RadialSegments = 8, Rings = 4 }, steel, new Vector3(Mathf.Cos(a) * cr * 1.35f, 0.008f, Mathf.Sin(a) * cr * 1.35f)));
                }
            r.Attach("Bip01 Spine1", core, coreC + r.Fwd * (fz - 0.002f) * r.M, r.Toward(r.Fwd), made);

            // costas: gerador (caixa com aletas acesas); exaustores no nível médio para cima
            var back = Measure(r, q => { var d = (q - chestC) / r.M; return Mathf.Abs(d.Dot(r.Side)) < 0.12f && Mathf.Abs(d.Dot(r.Up)) < 0.1f && d.Dot(r.Fwd) < 0; }, chestC);
            float bz = back != null ? back.Z0 : -0.09f;
            var gen = new Node3D();
            float bw = 0.13f * k, bh = 0.15f * k, bd = 0.04f;
            gen.AddChild(Mi(new BoxMesh { Size = new Vector3(bw, bd, bh) }, plate, new Vector3(0, bd / 2, 0)));
            // moldura de aço em volta da tampa
            foreach (var sx in new[] { -1, 1 })
            {
                gen.AddChild(Mi(new BoxMesh { Size = new Vector3(0.008f, bd + 0.006f, bh + 0.008f) }, steel, new Vector3(sx * bw / 2, bd / 2 + 0.002f, 0)));
                gen.AddChild(Mi(new BoxMesh { Size = new Vector3(bw + 0.008f, bd + 0.006f, 0.008f) }, steel, new Vector3(0, bd / 2 + 0.002f, sx * bh / 2)));
            }
            for (int i = 0; i < 4; i++)   // aletas de ventilação acesas
                gen.AddChild(Mi(new BoxMesh { Size = new Vector3(bw * 0.6f, 0.004f, 0.007f) }, glow, new Vector3(0, bd + 0.001f, (i - 1.5f) * bh * 0.15f - bh * 0.08f)));
            // visor redondo embaixo
            gen.AddChild(Mi(Ring(0.009f, 0.015f), steel, new Vector3(0, bd + 0.001f, bh * 0.3f), new Vector3(1, 0.6f, 1)));
            gen.AddChild(Mi(Dome(0.009f, 0.006f, 12), glow, new Vector3(0, bd, bh * 0.3f)));
            if (tier >= 2)
                foreach (var sx in new[] { -1, 1 })
                {
                    // exaustor: cano de aço com a boca acesa, saindo da borda de cima do gerador
                    // para cima e um pouco para fora das costas, abrindo para os lados
                    var pipe = new Node3D { Position = new Vector3(sx * bw * 0.32f, bd * 0.5f, -bh * 0.36f), RotationDegrees = new Vector3(-80, 0, sx * 10) };
                    float ph = (tier >= 3 ? 0.1f : 0.075f) * k;
                    pipe.AddChild(Mi(new CylinderMesh { TopRadius = 0.014f, BottomRadius = 0.016f, Height = ph, RadialSegments = 12 }, pipeM, new Vector3(0, ph / 2, 0)));
                    pipe.AddChild(Mi(Ring(0.009f, 0.016f), steel, new Vector3(0, ph * 0.55f, 0), new Vector3(1, 0.8f, 1)));
                    pipe.AddChild(Mi(Ring(0.01f, 0.0165f), steel, new Vector3(0, ph, 0), new Vector3(1, 1.1f, 1)));
                    pipe.AddChild(Mi(new CylinderMesh { TopRadius = 0.0095f, BottomRadius = 0.0095f, Height = 0.002f, RadialSegments = 12 }, glow, new Vector3(0, ph - 0.002f, 0)));
                    gen.AddChild(pipe);
                }
            // eixos do gerador: Y para trás (para fora das costas), Z para baixo (X do outro lado para a base não espelhar)
            var gb = new Basis(-r.Side, -r.Fwd, -r.Up);
            r.Attach("Bip01 Spine1", gen, chestC + (r.Fwd * (bz - 0.004f) - r.Up * 0.04f) * r.M, gb, made);

            foreach (var sd in new[] { 1, -1 })
            {
                string L = sd > 0 ? "L" : "R";
                // antebraço: medidor (placa com tela acesa) do lado de fora
                var fa = r.Pos($"Bip01 {L} Forearm"); var hd = r.Pos($"Bip01 {L} Hand");
                var arm = hd - fa;
                var (frad, _) = ForearmFit(r, sd);
                float br = frad > 0 ? Mathf.Clamp(frad, 0.03f, 0.075f) : 0.045f;
                var o = r.OutOf(arm, sd);
                var az = arm.Normalized(); var ay = (o - az * az.Dot(o)).Normalized(); var ax = ay.Cross(az).Normalized();
                var gauge = new Node3D();
                gauge.AddChild(Mi(new BoxMesh { Size = new Vector3(0.028f, 0.007f, 0.05f) }, plate, new Vector3(0, 0.0035f, 0)));
                gauge.AddChild(Mi(new BoxMesh { Size = new Vector3(0.016f, 0.002f, 0.03f) }, tier >= 2 ? glow : glowDim, new Vector3(0, 0.0075f, 0)));
                r.Attach($"Bip01 {L} Forearm", gauge, fa.Lerp(hd, 0.5f) + o * (br - 0.002f) * r.M, new Basis(ax, ay, az), made);

            }
        }

        // ------------------------------------------------------------------ Blade Runner: gótico
        static void BladeRunner(Rig r, Color[] pal, float g, int tier, int look, List<Node> made)
        {
            if (tier == 0) return;
            var darkC = pal[1].Lerp(new Color(0.05f, 0.04f, 0.07f), 0.3f);
            var silver = Painted(pal[2].Lightened(0.35f), pal[2].Darkened(0.5f), pal[2], pal[2], Pat.None, 0, 1);
            var spireM = Painted(darkC.Lightened(0.3f), darkC, pal[2], pal[2], Pat.Facets, 0, 1);
            foreach (var sd in new[] { 1, -1 })
            {
                string L = sd > 0 ? "L" : "R";
                // ombreira gótica: a da própria armadura estica para trás em bico e sobe em crista estreita (mais conforme o
                // nível; o desenho escolhe bico longo, crista alta ou os dois); pináculos pequenos só do nível médio para cima
                var pt = ShoulderPatch(r, sd);
                if (pt != null)
                {
                    float backS = 0.02f * tier * (look == 2 ? 0.4f : 1f);
                    float peakS = 0.01f * tier * (look == 2 ? 1.6f : look == 1 ? 0.5f : 1f);
                    var (top, _, _) = ReshapeShoulder(r, sd, pt, grow: 0.04f * tier, lift: 0.004f * tier, outw: 0.003f * tier, back: backS, peak: peakS);
                    int n = tier == 1 ? 0 : tier == 2 ? 1 : (look == 3 ? 3 : 2);
                    for (int i = 0; i < n; i++)
                    {
                        float fz = n == 1 ? 0 : (i - (n - 1) / 2f) * 0.025f;
                        r.Attach($"Bip01 {L} UpperArm", Spire(0.04f * g, 0.009f * g, spireM, silver), top + (r.Fwd * fz - r.Up * 0.008f) * r.M, r.Toward(r.Up + r.Side * sd * 0.3f - r.Fwd * (look == 0 ? 0.3f : 0)), made);
                    }
                }
                if (tier >= 2)
                {
                    // pináculo pequeno no cotovelo, na borda do avambraço original
                    var fa = r.Pos($"Bip01 {L} Forearm"); var hd = r.Pos($"Bip01 {L} Hand");
                    var arm = hd - fa;
                    var (frad, _) = ForearmFit(r, sd);
                    float br = frad > 0 ? Mathf.Clamp(frad, 0.03f, 0.075f) : 0.05f;
                    var o = r.OutOf(arm, sd);
                    r.Attach($"Bip01 {L} Forearm", Spire(0.035f * g, 0.009f * g, spireM, silver), fa.Lerp(hd, 0.14f) + o * br * 0.8f * r.M, r.Toward(o * 0.6f - arm.Normalized() * 0.8f), made);
                }
                // joelheira: a original sai para a frente em ponta (como a do Fighter); lâmina escura no nível alto
                var kpt = KneePatch(r, sd);
                if (kpt != null)
                {
                    var ktop = ReshapeKnee(r, sd, kpt, push: 0.007f * tier, point: 0.011f * tier, grow: 0.03f * tier);
                    if (tier == 3)
                        r.Attach($"Bip01 {L} Calf", Blade(0.035f * g, 0.012f * g, spireM, 0.4f), ktop - r.Fwd * 0.01f * r.M, r.Toward(r.Up + r.Fwd * 0.6f), made);
                }
            }
            PikemanCoat(r, pal, g, tier, made);
            PikemanTabard(r, pal, g, tier, made);
            PikemanSpikes(r, pal, g, tier, silver, made);
        }

        /// <summary>Espinhos do Pikeman: chifres curvos de prata nas ombreiras, cravos no avambraço e uma pedra
        /// magenta na joelheira (as referências do Priston Tale). Mais espinhos nos níveis altos.</summary>
        static void PikemanSpikes(Rig r, Color[] pal, float g, int tier, Material silver, List<Node> made)
        {
            var steel = Painted(pal[2].Lightened(0.4f), pal[2].Darkened(0.35f), pal[2], pal[2], Pat.Facets, 0, 1);
            foreach (var sd in new[] { 1, -1 })
            {
                string L = sd > 0 ? "L" : "R";
                var pt = ShoulderPatch(r, sd);
                var sh = r.Pos($"Bip01 {L} UpperArm");
                var top = pt != null ? sh + (r.Side * ((pt.X0 + pt.X1) / 2) + r.Up * (pt.Y1 + 0.02f) + r.Fwd * ((pt.Z0 + pt.Z1) / 2)) * r.M : sh + r.Up * 0.08f * r.M;
                // chifres: um grande para cima e para fora, curvado para trás; no nível alto, mais um de cada lado
                int n = tier >= 3 ? 3 : tier >= 2 ? 2 : 1;
                for (int i = 0; i < n; i++)
                {
                    float f = n == 1 ? 0 : (i - (n - 1) / 2f) / (n - 1);
                    var dir = r.Up * 1f + r.Side * sd * 0.55f - r.Fwd * (0.25f + f * 0.5f);
                    float h = (i == (n - 1) / 2 ? 0.085f : 0.06f) * g;
                    r.Attach($"Bip01 {L} UpperArm", Spire(h, 0.016f * g, steel, silver), top + (r.Fwd * f * 0.05f - r.Up * 0.012f) * r.M, r.Toward(dir), made);
                }
                // cravos no avambraço (para fora), 2 ou 3
                var fa = r.Pos($"Bip01 {L} Forearm"); var hdp = r.Pos($"Bip01 {L} Hand");
                var arm = hdp - fa;
                var (frad, _) = ForearmFit(r, sd);
                float br = frad > 0 ? Mathf.Clamp(frad, 0.03f, 0.075f) : 0.05f;
                var o = r.OutOf(arm, sd);
                int ns = tier >= 2 ? 3 : 2;
                for (int i = 0; i < ns; i++)
                    r.Attach($"Bip01 {L} Forearm", Spire(0.03f * g, 0.009f * g, steel, silver), fa.Lerp(hdp, 0.35f + 0.18f * i) + o * br * 0.95f * r.M, r.Toward(o - arm.Normalized() * 0.25f), made);
                // pedra na joelheira
                var kpt = KneePatch(r, sd);
                var kn = r.Pos($"Bip01 {L} Calf");
                var kc = kpt != null ? kn + (r.Side * (kpt.X0 + kpt.X1) / 2 + r.Up * ((kpt.Y0 + kpt.Y1) / 2) + r.Fwd * (kpt.Z1 + 0.012f)) * r.M : kn + r.Fwd * 0.07f * r.M;
                var gem = Gem(0.02f * g, pal[3], silver, 0.5f);
                gem.Scale = new Vector3(0.9f, 1.4f, 0.9f);
                r.Attach($"Bip01 {L} Calf", gem, kc, r.Toward(r.Fwd), made);
            }
        }

        /// <summary>Tabardo do Pikeman: duas abas na frente, da cintura até o joelho, azul com filete dourado e um
        /// símbolo bordado em cada aba (como nas referências).</summary>
        static void PikemanTabard(Rig r, Color[] pal, float g, int tier, List<Node> made)
        {
            var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/cloth.gdshader") };
            mat.SetShaderParameter("tex", TabardTexture(pal));
            mat.SetShaderParameter("lining", pal[1].Lightened(0.05f));
            mat.SetShaderParameter("sway", 0.01f);
            var mid = (r.Pos("Bip01 L UpperArm") + r.Pos("Bip01 R UpperArm")) / 2;
            float waist = (r.Pos("Bip01 Pelvis") - mid).Dot(r.Up) / r.M;
            float len = tier switch { 1 => 0.36f, 2 => 0.45f, _ => 0.52f } * g;
            var mi = Drape(r, new DrapeSpec { Front = true, TopW = 0.24f * g, BotW = 0.3f * g, Len = len, TopUp = waist + 0.06f, Gap = 0.025f, Flare = 0.06f, Wrap = 0.03f, Folds = 0.006f, ThighFollow = 0.55f, Rows = 10, Cols = 10 }, mat, made);
            mi.AddChild(new CapeMotion { Mat = mat, Body = r.Sk, Side = r.Side, Up = r.Up, Fwd = -r.Fwd, M = r.M * 0.4f });
        }

        static Texture2D TabardTexture(Color[] pal)
        {
            const int W = 96, H = 160;
            var img = Image.CreateEmpty(W, H, false, Image.Format.Rgba8);
            var rng = new RandomNumberGenerator { Seed = 41 };
            var baseC = pal[0].Lightened(0.08f);
            var gold = new Color(0.86f, 0.7f, 0.32f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (W - 1f), v = y / (H - 1f);
                    bool left = u < 0.5f;
                    float half = left ? u * 2 : (u - 0.5f) * 2;
                    float gap = Mathf.Abs(u - 0.5f) * W;
                    float hemY = 0.9f + 0.09f * (left ? 1 - half : half);                     // ponta para o meio
                    if (v > hemY || (v > 0.08f && gap < 3.5f)) { img.SetPixel(x, y, new Color(0, 0, 0, 0)); continue; }
                    var c = baseC.Lerp(baseC.Darkened(0.4f), v);
                    float fold = Mathf.Sin(half * Mathf.Pi * 3 + v * 2);
                    c = fold > 0 ? c.Lightened(0.1f * fold) : c.Darkened(-0.25f * fold);
                    if (v < 0.07f) c = c.Darkened((0.07f - v) / 0.07f * 0.4f);
                    if (((x + y) & 1) == 0) c = c.Darkened(0.03f);
                    c = Wear(c, x, y, 0.6f).Darkened(rng.Randf() * 0.04f);
                    float a = 1f;
                    float fromHem = (hemY - v) * H;
                    int side = Mathf.Min(x, W - 1 - x);
                    float band = Mathf.Min(Mathf.Min(side, fromHem), v > 0.08f ? gap - 3.5f : 999);
                    if (band < 3f) { float k = band / 3f; c = gold.Lightened(0.25f * (1 - k)).Darkened(0.35f * k); a = 0.8f; }
                    else if (band < 4f) c = c.Darkened(0.5f);
                    // símbolo bordado em cada aba (losango com cruz), dourado
                    float cx = (left ? 0.25f : 0.75f) * W, cy = 0.5f * H;
                    float X = Mathf.Abs(x - cx), Y = Mathf.Abs(y - cy);
                    float dd = X / 10f + Y / 18f;
                    if ((dd < 1f && dd > 0.78f) || (dd < 0.78f && (X < 1.3f || Y < 1.3f) && dd < 0.6f)) { c = gold.Darkened(0.1f); a = 0.8f; }
                    img.SetPixel(x, y, new Color(c, a));
                }
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        /// <summary>
        /// Pikeman (Priston Tale) no Blade Runner: casaco longo aberto da cintura para baixo, em duas abas pontudas
        /// (escuro com filete prateado e bordado gótico), um pouco afastado das pernas e com balanço leve.
        /// Mais comprido conforme o nível.
        /// </summary>
        static void PikemanCoat(Rig r, Color[] pal, float g, int tier, List<Node> made)
        {
            var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/cloth.gdshader") };
            mat.SetShaderParameter("tex", CoatTexture(pal));
            mat.SetShaderParameter("lining", pal[0].Darkened(0.45f));
            mat.SetShaderParameter("sheen", 0f);
            mat.SetShaderParameter("sway", 0.012f);
            var mid = (r.Pos("Bip01 L UpperArm") + r.Pos("Bip01 R UpperArm")) / 2;
            float waist = (r.Pos("Bip01 Pelvis") - mid).Dot(r.Up) / r.M;           // negativo: abaixo dos ombros
            float len = tier switch { 1 => 0.42f, 2 => 0.55f, _ => 0.66f } * g;
            var mi = Drape(r, new DrapeSpec { TopW = 0.34f * g, BotW = 0.46f * g, Len = len, TopUp = waist + 0.08f, Gap = 0.03f, Flare = 0.1f, Wrap = 0.12f, Folds = 0.01f, ThighFollow = 0.45f, Rows = 12, Cols = 12 }, mat, made);
            mi.AddChild(new CapeMotion { Mat = mat, Body = r.Sk, Side = r.Side, Up = r.Up, Fwd = r.Fwd, M = r.M * 0.6f });
        }

        /// <summary>Gola alta do Pikeman: protetor de pescoço em placas pontudas que sobem dos lados (escuro e prata).</summary>
        static void PikemanCollar(Rig r, Color[] pal, float g, int tier, Material silver, List<Node> made)
        {
            var nk = r.Pos("Bip01 Neck");
            var darkC = pal[1].Lerp(new Color(0.05f, 0.04f, 0.07f), 0.2f);
            var plate = Painted(pal[0].Darkened(0.25f), darkC, pal[2], pal[3].Darkened(0.2f), Pat.Gothic | Pat.Trim, 0, 1);
            var col = new Node3D();
            // anel do pescoço (aberto na frente)
            col.AddChild(Mi(new CylinderMesh { TopRadius = 0.075f * g, BottomRadius = 0.095f * g, Height = 0.06f * g, RadialSegments = 18 }, plate, new Vector3(0, 0.0f, -0.01f * g), new Vector3(1.15f, 1, 0.95f)));
            col.AddChild(Mi(Ring(0.074f * g, 0.084f * g), silver, new Vector3(0, 0.03f * g, -0.01f * g), new Vector3(1.15f, 0.5f, 0.95f)));
            // placas pontudas dos lados e de trás, inclinadas para fora
            foreach (var (ang, h) in new[] { (60f, 0.09f), (-60f, 0.09f), (120f, 0.11f), (-120f, 0.11f), (180f, 0.12f) })
            {
                var piv = new Node3D { RotationDegrees = new Vector3(0, ang, 0) };
                var bl = Blade(h * g * (tier >= 3 ? 1.15f : 1f), 0.035f * g, plate, 0.18f);
                bl.Position = new Vector3(0, 0.0f, 0.085f * g);
                bl.RotationDegrees = new Vector3(14, 0, 0);
                piv.AddChild(bl);
                col.AddChild(piv);
            }
            r.Attach("Bip01 Neck", col, nk - r.Up * 0.06f * r.M, r.Body, made);
        }

        /// <summary>Casaco do Pikeman: tecido escuro com dobras e trama, filete prateado nas bordas, bordado de arcos
        /// góticos na barra, aberto no meio (duas abas) e com as pontas recortadas. Alfa 0,8 = prata (aparece no avesso).</summary>
        static Texture2D CoatTexture(Color[] pal)
        {
            const int W = 128, H = 192;
            var img = Image.CreateEmpty(W, H, false, Image.Format.Rgba8);
            var rng = new RandomNumberGenerator { Seed = 33 };
            var baseC = pal[0].Lerp(pal[1], 0.25f);
            var trim = new Color(0.86f, 0.7f, 0.32f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (W - 1f), v = y / (H - 1f);
                    float half = u < 0.5f ? u * 2 : (u - 0.5f) * 2;                     // 0..1 dentro de cada aba
                    float hemY = 0.86f + 0.13f * (u < 0.5f ? half : 1 - half);              // ponta de cada aba para fora
                    float cut = (Mathf.Abs(u - 0.5f) - 0.015f - Mathf.Max(0, v - 0.12f) * 0.05f) * W;   // abertura do meio
                    if (v > hemY || (v > 0.1f && cut < 0)) { img.SetPixel(x, y, new Color(0, 0, 0, 0)); continue; }
                    float fold = Mathf.Sin(half * Mathf.Pi * 4 + v * 2) * 0.6f + Mathf.Sin(half * Mathf.Pi * 9 + 1) * 0.25f;
                    var c = baseC.Lightened(0.05f).Lerp(baseC.Darkened(0.45f), v);
                    c = fold > 0 ? c.Lightened(0.12f * fold) : c.Darkened(-0.28f * fold);
                    if (v < 0.06f) c = c.Darkened((0.06f - v) / 0.06f * 0.4f);              // cinto faz sombra
                    if (((x + y) & 1) == 0) c = c.Darkened(0.03f);
                    c = Wear(c, x, y, 0.7f).Darkened(rng.Randf() * 0.05f);
                    float a = 1f;
                    float fromHem = (hemY - v) * H;
                    int side = Mathf.Min(x, W - 1 - x);
                    float band = Mathf.Min(Mathf.Min(side, fromHem), v > 0.1f ? Mathf.Abs(cut) : 999);
                    if (band < 3.5f) { float k = band / 3.5f; c = trim.Lightened(0.25f * (1 - k)).Darkened(0.35f * k); a = 0.8f; }
                    else if (band < 4.5f) c = c.Darkened(0.5f);
                    else if (fromHem > 7 && fromHem < 22)
                    {
                        // bordado na barra: arcos ogivais pequenos, em prata apagada
                        float X = (Mathf.PosMod(x, 16) - 8f), Y = fromHem - 8;
                        float d1 = new Vector2(X + 4, Y).Length(), d2 = new Vector2(X - 4, Y).Length();
                        bool arc = (Mathf.Abs(d1 - 8) < 0.8f && X <= 0.3f) || (Mathf.Abs(d2 - 8) < 0.8f && X >= -0.3f);
                        if (arc && Y >= 0) { c = trim.Darkened(0.35f); a = 0.8f; }
                    }
                    img.SetPixel(x, y, new Color(c, a));
                }
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        // ------------------------------------------------------------------ máscara do Blade Runner
        static readonly string[] MaskNames = { "Pano", "Guarda de aço", "Pano com placa", "Mandíbula", "Véu longo" };

        /// <summary>
        /// Máscara do Blade Runner (como a do Pikeman): moldada no rosto do personagem (mede o contorno da malha do
        /// rosto em volta da cabeça, faixa por faixa) e cobre do nariz até embaixo do queixo. Um estilo para cada
        /// opção de rosto da criação (<paramref name="style"/> = índice do rosto): pano escuro com a ponta no nariz,
        /// guarda de aço com frestas, pano com placa prateada, mandíbula de metal com dentes e pedra, véu longo.
        /// Não depende da armadura: aparece sempre nessa classe.
        /// </summary>
        public static List<Node> Mask(Node3D model, Color[] pal, int style, List<MeshInstance3D> face)
        {
            var made = new List<Node>();
            var sk = ModelKit.Skeleton(model);
            if (sk == null || pal == null) return made;
            var r = Rig.From(sk);
            if (r == null) return made;
            style = ((style % MaskNames.Length) + MaskNames.Length) % MaskNames.Length;
            float M = r.M;
            var hd = r.Pos("Bip01 Head");
            // contorno do rosto: pontos da malha do rosto (pose de descanso), relativos à cabeça, em metros
            var pts = new List<Vector3>();
            foreach (var mi in face)
            {
                if (!GodotObject.IsInstanceValid(mi) || mi.Mesh == null) continue;
                for (int sf = 0; sf < mi.Mesh.GetSurfaceCount(); sf++)
                {
                    var rest = RestPositions(mi, mi.Mesh, sf, out _);
                    if (rest == null) continue;
                    foreach (var q in rest) if (!float.IsNaN(q.X)) { var d = (q - hd) / M; pts.Add(new Vector3(d.Dot(r.Side), d.Dot(r.Up), d.Dot(r.Fwd))); }
                }
            }
            if (pts.Count < 50) return made;
            // nariz = ponto mais à frente; queixo = o mais baixo entre os da frente
            var nose = pts.OrderByDescending(p => p.Z).First();
            float zMax = nose.Z;
            float chin = pts.Where(p => p.Z > zMax * 0.45f && Mathf.Abs(p.X) < 0.03f).Select(p => p.Y).DefaultIfEmpty(nose.Y - 0.08f).Min();
            float yTop = nose.Y + 0.012f, yBot = chin - 0.022f;
            // eixo da cabeça para medir o raio em volta: um pouco atrás do nariz
            var cz = new Vector2(0, zMax - 0.09f);
            const int C = 41, R = 13;
            float a0 = -Mathf.DegToRad(108), a1 = Mathf.DegToRad(108);
            float Radius(float ang, float y)
            {
                var dir = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang));
                float best = 0;
                foreach (var p in pts)
                {
                    if (Mathf.Abs(p.Y - y) > 0.01f) continue;
                    var v = new Vector2(p.X, p.Z) - cz;
                    float len = v.Length();
                    if (len < 1e-4f || v.Dot(dir) / len < 0.99f) continue;
                    best = Mathf.Max(best, len);
                }
                return best;
            }
            var verts = new List<Vector3>(); var uvs = new List<Vector2>();
            var grid = new float[R, C];
            for (int ri = 0; ri < R; ri++)
                for (int ci = 0; ci < C; ci++)
                {
                    float y = Mathf.Lerp(yTop, yBot, ri / (R - 1f));
                    grid[ri, ci] = Radius(Mathf.Lerp(a0, a1, ci / (C - 1f)), Mathf.Max(y, chin + 0.004f));
                }
            // furos no contorno (sem pontos naquele ângulo): vizinho mais próximo; bordas suaves
            for (int ri = 0; ri < R; ri++)
            {
                float last = 0;
                for (int ci = 0; ci < C; ci++) { if (grid[ri, ci] <= 0) grid[ri, ci] = last; else last = grid[ri, ci]; }
                last = 0;
                for (int ci = C - 1; ci >= 0; ci--) { if (grid[ri, ci] <= 0) grid[ri, ci] = last; else last = Mathf.Max(last, 0); if (grid[ri, ci] > 0) last = grid[ri, ci]; }
            }
            // suaviza (média com os vizinhos, sem passar de dentro do rosto): tira degraus sem descolar
            for (int pass = 0; pass < 2; pass++)
            {
                var sm = (float[,])grid.Clone();
                for (int ri = 0; ri < R; ri++)
                    for (int ci = 1; ci + 1 < C; ci++)
                        sm[ri, ci] = Mathf.Max(grid[ri, ci] * 0.5f + (grid[ri, ci - 1] + grid[ri, ci + 1]) * 0.25f, grid[ri, ci] - 0.002f);
                grid = sm;
            }
            float off = style == 1 || style == 3 ? 0.0065f : 0.005f;   // colada no rosto
            for (int ri = 0; ri < R; ri++)
                for (int ci = 0; ci < C; ci++)
                {
                    float u = ci / (C - 1f), v = ri / (R - 1f);
                    float ang = Mathf.Lerp(a0, a1, u);
                    float y = Mathf.Lerp(yTop, yBot, v);
                    float side = Mathf.Abs(u * 2 - 1);
                    // borda de cima: em ponta no nariz (pano), reta nos de metal; embaixo, o véu longo desce mais
                    if (ri == 0 && (style == 0 || style == 2 || style == 4)) y += 0.022f * Mathf.Max(0, 1 - side * 3.5f);
                    if (ri == R - 1 && style == 1) y -= 0.02f * Mathf.Max(0, 1 - side * 2.5f);
                    if (ri == R - 1 && style == 4) y -= 0.06f * (1 - side * 0.5f);
                    float rad = grid[ri, ci] + off;
                    // embaixo do queixo o pano se fecha um pouco em direção ao pescoço
                    if (y < chin) rad -= (chin - y) * 1.1f;
                    var p2 = cz + new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * rad;
                    verts.Add(hd + (r.Side * p2.X + r.Up * y + r.Fwd * p2.Y) * M);
                    uvs.Add(new Vector2(u, v));
                }
            var idx = new List<int>();
            for (int ri = 0; ri + 1 < R; ri++)
                for (int ci = 0; ci + 1 < C; ci++)
                {
                    int a = ri * C + ci, b = a + 1, c = a + C, e = c + 1;
                    idx.AddRange(new[] { a, b, c, b, e, c });
                }
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            for (int i = 0; i < verts.Count; i++) { st.SetUV(uvs[i]); st.AddVertex(verts[i]); }
            foreach (var i in idx) st.AddIndex(i);
            st.GenerateNormals();
            var mesh = st.Commit();
            var mat = new StandardMaterial3D
            {
                AlbedoTexture = MaskTexture(pal, style), CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 1, MetallicSpecular = 0.2f,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor, AlphaScissorThreshold = 0.5f,
            };
            var node = new MeshInstance3D { Name = "Gear_Mask", Mesh = mesh, MaterialOverride = mat };
            int hb = sk.FindBone("Bip01 Head");
            var ba = new BoneAttachment3D { Name = "Gear_Mask_Head", BoneIdx = hb };
            sk.AddChild(ba);
            ba.AddChild(node);
            node.Transform = sk.GetBoneGlobalRest(hb).AffineInverse();
            made.Add(ba);
            // mandíbula: pedra no meio do queixo
            if (style == 3)
            {
                var silver = Painted(pal[2].Lightened(0.3f), pal[2].Darkened(0.5f), pal[2], pal[2], Pat.None, 0, 1);
                var gem = Gem(0.009f, pal[3], silver, 0.6f);
                var gp = verts[(R / 2) * C + C / 2];
                var gb = new BoneAttachment3D { Name = "Gear_Mask_Gem", BoneIdx = hb };
                sk.AddChild(gb); gb.AddChild(gem);
                gem.Transform = sk.GetBoneGlobalRest(hb).AffineInverse() * new Transform3D(r.Toward(r.Fwd).Scaled(Vector3.One * M), gp + r.Fwd * 0.004f * M);
                made.Add(gb);
            }
            return made;
        }

        /// <summary>Textura da máscara por estilo (u = em volta do rosto, v = do nariz ao queixo).</summary>
        static Texture2D MaskTexture(Color[] pal, int style)
        {
            const int W = 128, H = 64;
            var img = Image.CreateEmpty(W, H, false, Image.Format.Rgba8);
            var rng = new RandomNumberGenerator { Seed = (ulong)(70 + style) };
            var cloth = pal[1].Lerp(pal[0], 0.25f);
            var metal = pal[2];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (W - 1f), v = y / (H - 1f), side = Mathf.Abs(u * 2 - 1);
                    Color c; float a = 1;
                    bool isMetal = style == 1 || style == 3;
                    if (isMetal)
                    {
                        // aço escovado com degradê, frestas verticais (guarda) ou dentes (mandíbula)
                        c = metal.Lightened(0.15f).Lerp(pal[1].Lightened(0.1f), v * 0.8f + side * 0.3f);
                        c = c.Lightened(0.18f * Mathf.Exp(-Mathf.Pow((u - 0.42f) / 0.08f, 2)));
                        if (style == 1)
                        {
                            float sl = Mathf.Abs(Mathf.PosMod(u * 9, 1) - 0.5f);
                            if (side < 0.55f && v > 0.25f && v < 0.85f && sl < 0.07f) c = new Color(0.04f, 0.03f, 0.05f);
                        }
                        else
                        {
                            float tooth = Mathf.Abs(Mathf.PosMod(u * 14, 1) - 0.5f) * 2;
                            if (side < 0.6f && Mathf.Abs(v - 0.55f) < 0.12f * (1 - tooth)) c = new Color(0.92f, 0.9f, 0.85f);
                            if (side < 0.6f && Mathf.Abs(v - 0.55f) < 0.02f) c = new Color(0.05f, 0.03f, 0.05f);
                        }
                        if (v < 0.08f || v > 0.92f || side > 0.94f) c = pal[3].Darkened(0.3f).Lerp(c, 0.35f);   // filete
                    }
                    else
                    {
                        // pano: dobras horizontais, trama, sombra embaixo
                        c = cloth.Lerp(cloth.Darkened(0.4f), v * 0.7f);
                        float fold = Mathf.Sin(v * Mathf.Pi * 5 + Mathf.Sin(u * 9) * 0.6f);
                        c = fold > 0 ? c.Lightened(0.1f * fold) : c.Darkened(-0.25f * fold);
                        if (((x + y) & 1) == 0) c = c.Darkened(0.04f);
                        if (style == 2 && side < 0.3f && v > 0.15f && v < 0.7f)
                        {
                            c = metal.Lightened(0.2f).Lerp(metal.Darkened(0.4f), v);
                            if (side > 0.25f || v < 0.2f || v > 0.65f) c = c.Darkened(0.45f);
                        }
                        if (style == 4 && (v > 0.88f || side > 0.95f)) c = new Color(0.86f, 0.7f, 0.32f);   // filete dourado no véu
                        if (style == 0 && Mathf.Abs(u - 0.5f) < 0.006f) c = c.Darkened(0.35f);             // costura do meio
                    }
                    c = Wear(c, x, y, 0.6f).Darkened(rng.Randf() * 0.05f);
                    img.SetPixel(x, y, new Color(c, a));
                }
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }

        // ------------------------------------------------------------------ pano fixo (capa, véus)
        sealed class DrapeSpec
        {
            public float TopW, BotW, Len;          // larguras em cima/embaixo e comprimento (m)
            public float Gap = 0.02f;              // folga das costas
            public float Flare = 0.05f;            // quanto a barra se afasta do corpo
            public float Wrap = 0.05f;             // quanto as laterais vêm para a frente (envolve o corpo)
            public float Folds = 0.012f;           // dobras verticais (mais fundas embaixo)
            public float TopUp = 0.03f;            // altura da borda de cima acima dos ombros
            public int Cols = 14, Rows = 20;
            public float ThighFollow = 0.3f;
            public bool Front;                   // na frente do corpo (tabardo) em vez das costas     // quanto as laterais de baixo acompanham as coxas (0 = só o quadril)
        }

        /// <summary>
        /// Pano fixo (sem física) moldado nas costas: mede o contorno das costas do personagem com a armadura (vértices
        /// na pose de descanso, faixa por faixa de altura), passa a um dedo dele e desce reto depois do ponto mais
        /// saliente (como um pano pendurado), abrindo um pouco na barra. É uma malha com ossos: a parte de cima segue o
        /// tronco, a de baixo o quadril, e as laterais de baixo acompanham um pouco as coxas.
        /// </summary>
        static MeshInstance3D Drape(Rig r, DrapeSpec d, Material mat, List<Node> made)
        {
            var sk = r.Sk; float M = r.M;
            // na frente: espelha frente/trás (e o lado, para não inverter os triângulos)
            var FW = d.Front ? -r.Fwd : r.Fwd; var SD = d.Front ? -r.Side : r.Side;
            var lsh = r.Pos("Bip01 L UpperArm"); var rsh = r.Pos("Bip01 R UpperArm");
            var origin = (lsh + rsh) / 2;
            const float band = 0.02f;
            float y0 = d.TopUp + 0.04f;
            int nb = (int)((d.Len + 0.1f) / band) + 2;
            var prof = new float[nb];
            for (int i = 0; i < nb; i++) prof[i] = float.PositiveInfinity;
            float halfW = Mathf.Max(d.TopW, d.BotW) * 0.5f + 0.03f;
            foreach (var n in sk.GetChildren())
            {
                if (n is not MeshInstance3D mi || mi.Skin == null || mi.IsQueuedForDeletion()) continue;
                var mesh = OrigMesh(mi);
                if (mesh == null) continue;
                for (int surf = 0; surf < mesh.GetSurfaceCount(); surf++)
                {
                    var rest = RestPositions(mi, mesh, surf, out _);
                    if (rest == null) continue;
                    foreach (var q in rest)
                    {
                        if (float.IsNaN(q.X)) continue;
                        var rel = (q - origin) / M;
                        float x = rel.Dot(SD), y = rel.Dot(r.Up), z = rel.Dot(FW);
                        if (Mathf.Abs(x) > halfW) continue;
                        int bi = (int)((y0 - y) / band);
                        if (bi < 0 || bi >= nb) continue;
                        if (z < prof[bi]) prof[bi] = z;
                    }
                }
            }
            // descendo: nunca volta para perto do corpo (desce reto depois do ponto mais saliente)
            float cur = float.PositiveInfinity;
            for (int i = 0; i < nb; i++) { if (prof[i] < cur) cur = prof[i]; prof[i] = cur; }
            float firstZ = 0; for (int i = 0; i < nb; i++) if (!float.IsInfinity(prof[i])) { firstZ = prof[i]; break; }
            for (int i = 0; i < nb; i++) if (float.IsInfinity(prof[i])) prof[i] = firstZ; else break;
            float Prof(float y) { float f = (y0 - y) / band; int i = Mathf.Clamp((int)f, 0, nb - 1), j = Mathf.Min(i + 1, nb - 1); float t = Mathf.Clamp(f - i, 0, 1); var a = prof[i]; var b = prof[j]; return float.IsInfinity(a) ? -0.12f : float.IsInfinity(b) ? a : Mathf.Lerp(a, b, t); }

            // ossos: tronco em cima, quadril embaixo, coxas nas laterais de baixo
            string spineName = sk.FindBone("Bip01 Spine1") >= 0 ? "Bip01 Spine1" : "Bip01 Spine";
            var names = new[] { spineName, "Bip01 Pelvis", "Bip01 L Thigh", "Bip01 R Thigh" };
            var skin = new Skin();
            foreach (var nm in names) { int b = sk.FindBone(nm); skin.AddNamedBind(nm, b >= 0 ? sk.GetBoneGlobalRest(b).AffineInverse() : Transform3D.Identity); }
            float ySpine = (r.Pos(spineName) - origin).Dot(r.Up) / M, yPel = (r.Pos("Bip01 Pelvis") - origin).Dot(r.Up) / M;

            int C = d.Cols, R = d.Rows;
            var verts = new Vector3[C * R]; var uvs = new Vector2[C * R];
            var bones = new int[C * R * 4]; var wts = new float[C * R * 4];
            for (int ri = 0; ri < R; ri++)
                for (int ci = 0; ci < C; ci++)
                {
                    float u = ci / (C - 1f), v = ri / (R - 1f);
                    float y = d.TopUp - v * d.Len;
                    float w = Mathf.Lerp(d.TopW, d.BotW, Mathf.Sqrt(v));
                    float x = (u - 0.5f) * w;
                    float side = 2 * u - 1;
                    float z = Prof(y) - d.Gap - d.Flare * v * v + d.Wrap * side * side * (1 - 0.4f * v) + d.Folds * Mathf.Sin(u * Mathf.Pi * 7) * v;
                    if (ri == 0) z += 0.01f;   // a borda de cima dobra por cima dos ombros
                    int k = ri * C + ci;
                    verts[k] = origin + (SD * x + r.Up * y + FW * z) * M;
                    uvs[k] = new Vector2(u, v);
                    float tLow = Mathf.Clamp((ySpine - y) / Mathf.Max(ySpine - yPel, 0.05f), 0, 1);
                    tLow = tLow * tLow * (3 - 2 * tLow);
                    float thigh = d.ThighFollow * Mathf.Clamp((yPel - y) / 0.4f, 0, 1) * Mathf.Abs(side);
                    bones[k * 4] = 0; bones[k * 4 + 1] = 1; bones[k * 4 + 2] = (d.Front ? -x : x) > 0 ? 2 : 3; bones[k * 4 + 3] = 0;
                    wts[k * 4] = 1 - tLow; wts[k * 4 + 1] = tLow * (1 - thigh); wts[k * 4 + 2] = tLow * thigh; wts[k * 4 + 3] = 0;
                }
            var idx = new List<int>();
            for (int ri = 0; ri + 1 < R; ri++)
                for (int ci = 0; ci + 1 < C; ci++)
                {
                    int a = ri * C + ci, b = a + 1, c = a + C, e = c + 1;
                    idx.AddRange(new[] { a, c, b, b, c, e });
                }
            var nrm = new Vector3[verts.Length];
            for (int t = 0; t < idx.Count; t += 3)
            {
                var fn = (verts[idx[t + 1]] - verts[idx[t]]).Cross(verts[idx[t + 2]] - verts[idx[t]]);
                nrm[idx[t]] += fn; nrm[idx[t + 1]] += fn; nrm[idx[t + 2]] += fn;
            }
            for (int i = 0; i < nrm.Length; i++) nrm[i] = nrm[i].Normalized();
            var arr = new Godot.Collections.Array();
            arr.Resize((int)Mesh.ArrayType.Max);
            arr[(int)Mesh.ArrayType.Vertex] = verts; arr[(int)Mesh.ArrayType.Normal] = nrm; arr[(int)Mesh.ArrayType.TexUV] = uvs;
            arr[(int)Mesh.ArrayType.Bones] = bones; arr[(int)Mesh.ArrayType.Weights] = wts; arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
            var am = new ArrayMesh();
            am.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
            var drape = new MeshInstance3D { Name = "Gear_Drape", Mesh = am, Skin = skin, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            sk.AddChild(drape);
            drape.Skeleton = new NodePath("..");
            made.Add(drape);
            return drape;
        }

        // ------------------------------------------------------------------ Knight: capa (celestial)
        static readonly string[] CapeNames = { "Clássica", "Asas", "Cauda dupla", "Real" };

        static void Knight(Rig r, Color[] pal, float g, int variant, int tier, List<Node> made)
        {
            KnightWings(r, pal, g, made);
            if (tier == 0) return;
            var nk = r.Pos("Bip01 Neck");
            var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/cloth.gdshader") };
            mat.SetShaderParameter("tex", CapeTexture(pal, variant));
            // forro: branco perolado nas capas escuras, azul nas claras
            mat.SetShaderParameter("lining", variant == 1 ? pal[1].Lightened(0.15f) : pal[3].Lerp(pal[1], 0.55f));
            mat.SetShaderParameter("sheen", 0f);
            float len = variant switch { 1 => 1.05f, 2 => 1.1f, 3 => 0.98f, _ => 1.02f } * (tier == 1 ? 0.62f : tier == 2 ? 0.85f : 1f);   // nível baixo: capa curta
            float wid = variant switch { 1 => 0.66f, 3 => 0.64f, _ => 0.6f };
            var gold = Painted(pal[2].Lightened(0.3f), pal[2].Darkened(0.4f), pal[2], pal[2], Pat.None, 0.5f, 0.45f);
            // capa fixa (sem física): moldada nas costas da armadura, presa no tronco e no quadril
            var capeMi = Drape(r, new DrapeSpec { TopW = 0.36f * g, BotW = wid * g, Len = len * g, Gap = 0.025f, Flare = 0.13f, Wrap = 0.05f, Folds = 0.016f, ThighFollow = 0f }, mat, made);
            // um pouco de física: a capa fica para trás ao andar/correr, balança ao parar e ao virar (mola no shader)
            var motion = new CapeMotion { Mat = mat, Body = r.Sk, Side = r.Side, Up = r.Up, Fwd = r.Fwd, M = r.M };
            capeMi.AddChild(motion);
            // broche dourado com pedra em cada ombro, onde a capa prende
            foreach (var L in new[] { "L", "R" })
            {
                var pos = r.Pos($"Bip01 {L} UpperArm");
                r.Attach($"Bip01 {L} Clavicle", Gem(0.024f * g, pal[3], gold), pos.Lerp(nk, 0.35f) + (r.Up * 0.05f - r.Fwd * 0.02f) * r.M, r.Toward(r.Up + r.Fwd * 0.6f), made);
            }
        }

        /// <summary>
        /// Marca do Knight em todas as armaduras, no mesmo desenho das peças originais (é a própria armadura remodelada,
        /// com a mesma textura): a ombreira fica mais arredondada e cheia, com a borda de baixo virada para fora em
        /// aba (como nas armaduras de cavaleiro), e a joelheira fica um pouco maior e redonda. Sem peças por cima.
        /// </summary>
        static void KnightWings(Rig r, Color[] pal, float g, List<Node> made)
        {
            foreach (var sd in new[] { 1, -1 })
            {
                var pt = ShoulderPatch(r, sd);
                if (pt != null)
                {
                    string L = sd > 0 ? "L" : "R";
                    var sh = r.Pos($"Bip01 {L} UpperArm");
                    var outv = r.Side * sd;
                    float M = r.M;
                    var c = sh + (r.Side * ((pt.X0 + pt.X1) / 2) + r.Up * ((pt.Y0 + pt.Y1) / 2) + r.Fwd * ((pt.Z0 + pt.Z1) / 2)) * M;
                    float rad = Mathf.Clamp(Mathf.Max(pt.Hx, Mathf.Max(pt.Hy, pt.Hz)) * 1.35f, 0.08f, 0.2f);
                    float hy = Mathf.Max(pt.Hy, 0.02f);
                    deforms.Add(q =>
                    {
                        var d = (q - c) / M;
                        float w = Falloff(d.Length(), rad);
                        float dOut = (q - sh).Dot(outv) / M, dUp = (q - sh).Dot(r.Up) / M;
                        w *= Mathf.Clamp((dOut + 0.02f) / 0.03f, 0, 1) * Mathf.Clamp((dUp + 0.08f) / 0.04f, 0, 1);
                        if (w <= 0) return Vector3.Zero;
                        float up = d.Dot(r.Up) / hy;                        // -1 embaixo .. 1 em cima
                        var dq = d * 0.14f;                                    // mais cheia
                        if (up < -0.2f) dq += outv * (0.016f * Mathf.Clamp(-up - 0.2f, 0, 1));   // aba de baixo para fora
                        return dq * w * M;
                    });
                }
                var kpt = KneePatch(r, sd);
                if (kpt != null) ReshapeKnee(r, sd, kpt, push: 0.006f, point: 0f, grow: 0.12f);
            }
        }

        /// <summary>Capa do Knight (4 estilos, um por armadura): 0 clássica (barra em pontas, escudo), 1 asas (penas
        /// brancas → azul, sol dourado), 2 cauda dupla (céu estrelado, estrela de 8 pontas), 3 real (gola de arminho,
        /// franja dourada, cruz no círculo). Todas com degradê, dobras, trama e faixa dourada com bisel.
        /// Alfa: 1 = tecido, 0,8 = dourado (aparece no avesso), 0 = recorte.</summary>
        static Texture2D CapeTexture(Color[] pal, int variant)
        {
            // discreta: tecido escuro de uma cor só (tom por estilo), sombreado de dobras em camadas, oclusão nos ombros
            // e entre as dobras, trama, desgaste; filete fino e apagado na borda; emblema pequeno e meio desbotado
            const int W = 128, H = 256;
            var img = Image.CreateEmpty(W, H, false, Image.Format.Rgba8);
            var rng = new RandomNumberGenerator { Seed = (ulong)(7 + variant) };
            var baseC = variant switch { 1 => pal[1].Lerp(pal[3], 0.12f), 2 => pal[1].Darkened(0.2f), 3 => pal[1].Lerp(new Color(0.35f, 0.1f, 0.12f), 0.35f), _ => pal[1] };
            // faixa dourada como nas primeiras capas (dourado envelhecido, não o metal da armadura)
            var trim = new Color(0.86f, 0.68f, 0.32f).Lerp(pal[2], 0.25f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (W - 1f), v = y / (H - 1f);
                    float hemY; float cut = 999;
                    switch (variant)
                    {
                        case 1: hemY = 0.93f + 0.045f * Mathf.Sin(Mathf.Pi * Mathf.PosMod(u * 4, 1)); break;
                        case 2:
                            hemY = 0.92f + 0.06f * (1 - Mathf.Abs(Mathf.PosMod(u * 2, 1) - 0.5f) * 2);
                            if (v > 0.55f) cut = (Mathf.Abs(u - 0.5f) - (v - 0.55f) * 0.12f) * W;
                            break;
                        case 3: hemY = 0.975f; break;
                        default: hemY = 0.93f + 0.05f * (1 - Mathf.Abs(Mathf.PosMod(u * 5, 1) - 0.5f) * 2); break;
                    }
                    if (v > hemY || cut < 0) { img.SetPixel(x, y, new Color(0, 0, 0, 0)); continue; }
                    // dobras: três frequências; o fundo de cada dobra recebe sombra (oclusão), a crista um brilho suave
                    float f1 = Mathf.Sin(u * Mathf.Pi * 6 + Mathf.Sin(v * 5) * 0.6f);
                    float f2 = Mathf.Sin(u * Mathf.Pi * 13 + v * 3 + 1.3f) * 0.45f;
                    float f3 = Mathf.Sin(u * Mathf.Pi * 27 + v * 9) * 0.15f;
                    float fold = (f1 + f2 + f3) / 1.6f;
                    float depth = 0.25f + v * 0.75f;                                  // dobras mais fundas embaixo
                    var c = baseC.Lightened(0.06f).Lerp(baseC.Darkened(0.4f), v * 0.85f);
                    c = fold > 0 ? c.Lightened(0.13f * fold * depth) : c.Darkened(-0.32f * fold * depth);
                    float creaseAo = Mathf.Clamp(-fold - 0.55f, 0, 1);
                    c = c.Darkened(creaseAo * 0.35f * depth);
                    if (v < 0.1f) c = c.Darkened((0.1f - v) / 0.1f * 0.35f);           // sombra embaixo dos ombros
                    float edgeAo = Mathf.Min(u, 1 - u);
                    if (edgeAo < 0.08f) c = c.Darkened((0.08f - edgeAo) / 0.08f * 0.18f);
                    if (((x + y) & 1) == 0) c = c.Darkened(0.03f);
                    if ((y % 3) == 0) c = c.Darkened(0.02f);
                    c = Wear(c, x, y, 0.7f).Darkened(rng.Randf() * 0.04f);
                    float a = 1f;
                    // filete fino na borda (lados, barra e abertura), sem brilho
                    float fromHem = (hemY - v) * H;
                    int side = Mathf.Min(x, W - 1 - x);
                    float band = Mathf.Min(Mathf.Min(side, fromHem), cut);
                    // faixa dourada com bisel, linha escura por dentro e bordado de losangos ao longo da borda
                    if (band < 5) { float k = band / 5f; c = Wear(trim.Lightened(0.25f * (1 - k)).Darkened(0.3f * k), x, y, 0.6f); a = 0.8f; }
                    else if (band < 6.5f) c = c.Darkened(0.45f);
                    else if (band >= 8 && band < 13)
                    {
                        float along = side <= Mathf.Min(fromHem, cut) ? y : x;
                        float dd = Mathf.Abs(Mathf.PosMod(along, 10) - 5) + Mathf.Abs(band - 10.5f);
                        if (dd < 2.4f) { c = (dd < 1.1f ? pal[3].Darkened(0.2f) : trim).Darkened(0.1f); a = 0.8f; }
                    }
                    img.SetPixel(x, y, new Color(c, a));
                }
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
                    float X = (x - cx) * 1.5f, Y = (y - cy) * 1.5f, ax = Mathf.Abs(X), ay = Mathf.Abs(Y);   // emblema menor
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
                    if (c.HasValue) img.SetPixel(x, y, new Color(cur.Lerp(c.Value.Darkened(0.25f), 0.45f), cur.A));   // desbotado, faz parte do tecido
                    else if (shadow) img.SetPixel(x, y, new Color(cur.Darkened(0.15f), cur.A));
                }
        }

        // ------------------------------------------------------------------ Priest: véus
        static void Priest(Rig r, Color[] pal, float g, int tier, List<Node> made)
        {
            if (tier == 0) return;
            var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/veil.gdshader") };
            mat.SetShaderParameter("tex", VeilTexture(pal, true));
            mat.SetShaderParameter("inner", pal[0].Lightened(0.35f));
            mat.SetShaderParameter("shimmer_a", pal[3].Lightened(0.3f));
            mat.SetShaderParameter("shimmer_b", new Color(0.7f, 0.9f, 1f));
            var hipMat = (ShaderMaterial)mat.Duplicate();
            hipMat.SetShaderParameter("tex", VeilTexture(pal, false));
            var gold = Painted(pal[2].Lightened(0.35f), pal[2].Darkened(0.45f), pal[2], pal[2], Pat.None, 0.9f, 0.25f);
            // véus fixos (sem física) moldados nas costas: um longo e, por cima, um mais curto de outro tom
            // nível baixo: só o véu curto; médio: só o longo; alto: os dois em camadas
            if (tier >= 2) Drape(r, new DrapeSpec { TopW = 0.24f * g, BotW = 0.34f * g, Len = 0.85f * g, Gap = 0.015f, Flare = 0.05f, Wrap = 0.05f, Folds = 0.012f }, mat, made);
            if (tier != 2) Drape(r, new DrapeSpec { TopW = 0.2f * g, BotW = 0.27f * g, Len = 0.5f * g, Gap = 0.03f, Flare = 0.04f, Wrap = 0.04f, Folds = 0.01f, TopUp = 0.02f }, hipMat, made);
            foreach (var L in new[] { "L", "R" })
            {
                var pos = r.Pos($"Bip01 {L} UpperArm");
                r.Attach($"Bip01 {L} Clavicle", Gem(0.018f * g, pal[3], gold), pos + (r.Up * 0.05f - r.Fwd * 0.03f) * r.M, r.Toward(r.Up + r.Fwd * 0.4f), made);
            }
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
                    var c = Wear(top.Lerp(bot, v).Lightened(0.08f * Mathf.Max(0, fold)), x * 2, y * 2, 0.5f);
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
    /// "Física" leve da capa sem simulação de pano: uma mola guarda um deslocamento da barra (espaço do esqueleto) que
    /// fica para trás quando o personagem anda, sobe um pouco correndo e balança (passa e volta) quando para ou vira.
    /// O shader (cloth.gdshader) aplica o deslocamento só na parte de baixo — não tem como enroscar no corpo.
    /// </summary>
    public partial class CapeMotion : Node
    {
        public ShaderMaterial Mat;
        public Node3D Body;
        public Vector3 Side, Up, Fwd;
        public float M = 1;
        Vector3 lastPos, off, vel; float lastYaw; bool init;

        public override void _Process(double delta)
        {
            if (Mat == null || Body == null || !IsInstanceValid(Body)) return;
            float dt = Mathf.Clamp((float)delta, 0.001f, 0.05f);
            var gt = Body.GlobalTransform;
            var pos = gt.Origin;
            float yaw = gt.Basis.GetEuler().Y;
            if (!init) { lastPos = pos; lastYaw = yaw; init = true; }
            var wv = (pos - lastPos) / dt;
            if (wv.Length() > 30) wv = Vector3.Zero;                  // teleporte
            float wyaw = Mathf.Wrap(yaw - lastYaw, -Mathf.Pi, Mathf.Pi) / dt;
            lastPos = pos; lastYaw = yaw;
            // velocidade no espaço do esqueleto (já na escala dele)
            var lv = gt.Basis.Inverse() * new Vector3(wv.X, 0, wv.Z);
            float sideV = lv.Dot(Side), fwdV = lv.Dot(Fwd);
            // alvo: a barra fica para trás (oposto ao movimento) e de lado ao virar; limitado
            var target = (-Fwd * Mathf.Clamp(fwdV * 0.12f, -0.1f * M, 0.5f * M) - Side * Mathf.Clamp(sideV * 0.08f, -0.2f * M, 0.2f * M)
                          + Side * Mathf.Clamp(wyaw * 0.06f * M, -0.18f * M, 0.18f * M));
            // mola pouco amortecida: passa um pouco do ponto e volta (balanço)
            var acc = (target - off) * 38f - vel * 6.5f;
            vel += acc * dt;
            off += vel * dt;
            if (off.Length() > 0.6f * M) off = off.Normalized() * 0.6f * M;
            // nunca vem para a frente além de um pouco (os pés não passam a capa)
            float fw = off.Dot(Fwd); if (fw > 0.04f * M) off -= Fwd * (fw - 0.04f * M);
            float speed = Mathf.Clamp(new Vector2(wv.X, wv.Z).Length() / 6f, 0, 1);
            Mat.SetShaderParameter("swing", off);
            Mat.SetShaderParameter("lift", Up * Mathf.Max(0, -off.Dot(Fwd)) * 0.55f);
            Mat.SetShaderParameter("move", speed);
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
        /// <summary>Quanto do movimento do personagem o pano "atrasa" (balanço): 0 = colado, 1 = solto no mundo.</summary>
        public float Inertia = 0.15f;
        Transform3D lastFrame; bool hasFrame; Vector3 moveVel;
        /// <summary>Esqueleto e a frente do corpo no espaço dele (Rig.Fwd).</summary>
        public Node3D Body; public Vector3 FwdLocal = Vector3.Back;
        /// <summary>Corpo (colisão): cilindro de seção elíptica entre <see cref="ColBot"/> e <see cref="ColTop"/> (marcas presas
        /// na bacia e no pescoço). O pano não entra nele; com <see cref="Cling"/>, é puxado até encostar.</summary>
        public Node3D ColTop, ColBot; public float ColRx = 0.2f, ColRz = 0.16f;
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
            // o pano acompanha o personagem (andar, virar, teleporte) como se fosse preso nele; só uma parte do
            // movimento (Inertia) fica "para trás" e vira balanço. Sem isso, virar rápido enrolava a capa no corpo.
            Transform3D frame = Body != null && IsInstanceValid(Body) ? Body.GlobalTransform.Orthonormalized() : Transform3D.Identity;
            if (init && hasFrame)
            {
                var D = frame * lastFrame.AffineInverse();
                bool jump = D.Origin.Length() > 3f;
                // atraso só de posição (p e prev juntos): não vira velocidade acumulada (a capa virava bandeira)
                for (int i = 0; i < n; i++)
                {
                    var np = D * p[i]; var nq = D * prev[i];
                    p[i] = jump ? np : np.Lerp(p[i], Inertia);
                    prev[i] = jump ? nq : nq.Lerp(prev[i], Inertia);
                }
                // velocidade do personagem: correndo, o pano levanta um pouco para trás
                if (!jump) moveVel = moveVel.Lerp(D.Origin / dt, 0.2f);
            }
            lastFrame = frame; hasFrame = true;
            // segurança: ponto muito longe do apoio (travou, quadro muito longo) → recomeça pendurado
            if (init)
                for (int i = Cols; i < n; i++)
                    if ((p[i] - AnchorAt((i % Cols) / (float)(Cols - 1))).Length() > Length * 1.6f) { init = false; break; }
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
            var g = new Vector3(0, Light ? -4.5f : -9.8f, 0) - new Vector3(moveVel.X, 0, moveVel.Z) * (Light ? 1.0f : 1.3f);
            float damp = Light ? 0.94f : Bend > 0 ? 0.92f : 0.97f;
            for (int i = Cols; i < n; i++)
            {
                var v = (p[i] - prev[i]) * damp;
                if (v.LengthSquared() > 0.0025f) v = v.Normalized() * 0.05f;   // no máximo 5 cm por quadro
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
                    }
                Collide(left, fwd);
            }
            Rebuild();
        }

        /// <summary>Empurra o pano para fora do corpo (elipse em volta da coluna) e, com Cling, encosta nele.</summary>
        void Collide(Vector3 left, Vector3 fwd)
        {
            if (ColTop == null || ColBot == null || !IsInstanceValid(ColTop) || !IsInstanceValid(ColBot)) return;
            var a = ColBot.GlobalPosition; var ax = ColTop.GlobalPosition - a;
            float l2 = ax.LengthSquared();
            if (l2 < 1e-6f) return;
            var an = ax / Mathf.Sqrt(l2);
            for (int i = Cols; i < p.Length; i++)
            {
                float t = Mathf.Clamp((p[i] - a).Dot(ax) / l2, 0, 1);
                var c = a + ax * t;
                var d = p[i] - c; d -= an * d.Dot(an);
                float dx = d.Dot(left), dz = d.Dot(fwd);
                float e = dx * dx / (ColRx * ColRx) + dz * dz / (ColRz * ColRz);
                if (e < 1e-6f) { p[i] = c - fwd * ColRz; continue; }
                float k = 1 / Mathf.Sqrt(e);
                if (e < 1) p[i] += d * (k - 1);                       // dentro: sai até a borda
                else if (Cling > 0) p[i] += d * (k - 1) * Cling;     // fora: encosta (véus)
            }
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
