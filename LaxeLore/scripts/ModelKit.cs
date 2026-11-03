using System.Linq;
using System.Collections.Generic;
using Godot;

namespace LaxeLore
{
    /// <summary>Ajudantes para os modelos convertidos do jogo original (.nif -> .glb).</summary>
    public static class ModelKit
    {
        static readonly Dictionary<string, PackedScene> cache = new Dictionary<string, PackedScene>();

        public static PackedScene Scene(string path)
        {
            if (cache.TryGetValue(path, out var s)) return s;
            s = ResourceLoader.Exists(path) ? GD.Load<PackedScene>(path) : null;
            cache[path] = s;
            return s;
        }

        public static Node3D Instance(string path) => Scene(path)?.Instantiate<Node3D>();

        /// <summary>Materiais parecidos com o Gamebryo: cor de vértice (lightmap) sRGB, sem brilho metálico.</summary>
        public static void FixMaterials(Node root, float emission = 0.22f)
        {
            foreach (var n in root.FindChildren("*", "MeshInstance3D", true, false))
            {
                var m = ((MeshInstance3D)n).Mesh;
                if (m == null) continue;
                for (int i = 0; i < m.GetSurfaceCount(); i++)
                {
                    if (m.SurfaceGetMaterial(i) is not StandardMaterial3D mat) continue;
                    mat.VertexColorIsSrgb = true;
                    mat.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;   // nítido de longe
                    mat.Roughness = 1f;
                    mat.MetallicSpecular = 0.15f;
                    if (mat.EmissionEnabled && mat.EmissionTexture != null) mat.EmissionEnergyMultiplier = emission;
                    if (mat.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor)
                        mat.AlphaAntialiasingMode = BaseMaterial3D.AlphaAntiAliasing.AlphaToCoverage;
                }
            }
        }

        /// <summary>
        /// Armas e escudos marcados como semitransparentes (alfa com pré-passada de profundidade) ficavam vazados: o alfa
        /// dessas texturas é máscara de brilho do original, não transparência, e a arma aparecia furada e translúcida.
        /// Viram opacas (as de recorte, como penas e franjas, continuam recortadas).
        /// </summary>
        public static void OpaqueWeapon(Node root)
        {
            var list = root.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().ToList();
            if (root is MeshInstance3D self) list.Add(self);
            foreach (var mi in list)
            {
                if (mi.Mesh == null) continue;
                for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                {
                    if ((mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh.SurfaceGetMaterial(i)) is not BaseMaterial3D m) continue;
                    if (m.Transparency != BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass && m.Transparency != BaseMaterial3D.TransparencyEnum.Alpha) continue;
                    var d = (BaseMaterial3D)m.Duplicate();
                    d.Transparency = BaseMaterial3D.TransparencyEnum.Disabled;
                    d.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                    mi.SetSurfaceOverrideMaterial(i, d);
                }
            }
        }

        /// <summary>
        /// Terreno: cada bloco do mapa vem em par, a camada de base (opaca) e a de mistura (transparente, alfa pela cor de
        /// vértice) com exatamente os mesmos vértices. No Gamebryo a segunda passada ganhava no empate de profundidade; em
        /// algumas placas de vídeo o empate às vezes perde, e triângulos inteiros da mistura somem e voltam conforme a câmera
        /// anda (grama e areia "piscando"). A camada de mistura sobe 3 cm pela normal (Grow) e é desenhada antes dos outros
        /// transparentes, então sempre fica por cima da base sem mudar o visual.
        /// </summary>
        public static void FixTerrainLayers(Node mapNode)
        {
            // 1) terreno: blocos com várias camadas de mistura em cima da mesma base. Cada camada sobe um pouco mais que a
            //    anterior (3, 5, 7 cm…) e é desenhada depois dela, então nenhuma empata com outra
            var terrain = mapNode.FindChild("Terrain", true, false);
            var seen = new HashSet<StandardMaterial3D>();
            if (terrain != null)
            {
                var groups = new Dictionary<(int, int, int), int>();
                foreach (var n in terrain.FindChildren("*", "MeshInstance3D", true, false))
                {
                    var mi = (MeshInstance3D)n;
                    if (mi.Mesh == null) continue;
                    var bb = mi.GlobalTransform * mi.GetAabb();
                    var key = ((int)Mathf.Round(bb.Position.X), (int)Mathf.Round(bb.Position.Z), (int)Mathf.Round(bb.Size.X + bb.Size.Z));
                    for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                    {
                        if (mi.Mesh.SurfaceGetMaterial(i) is not StandardMaterial3D mat || mat.Transparency != BaseMaterial3D.TransparencyEnum.Alpha) continue;
                        groups.TryGetValue(key, out int layer);
                        groups[key] = layer + 1;
                        // material compartilhado entre blocos: cópia própria para a camada
                        if (!seen.Add(mat)) { mat = (StandardMaterial3D)mat.Duplicate(); mi.SetSurfaceOverrideMaterial(i, mat); seen.Add(mat); }
                        mat.Grow = true;
                        mat.GrowAmount = 0.03f + 0.02f * layer;
                        mat.RenderPriority = -4 + Mathf.Min(layer, 3);
                    }
                }
            }
            // 2) objetos chatos colados no chão (caminhos, tapetes, manchas, sombras pintadas): a mesma coisa, acima do terreno.
            //    Eram eles a "junção" que piscava em Mioden e nas florestas
            foreach (var n in mapNode.FindChildren("*", "MeshInstance3D", true, false))
            {
                var mi = (MeshInstance3D)n;
                if (mi.Mesh == null || (terrain != null && terrain.IsAncestorOf(mi))) continue;
                var bb = mi.GlobalTransform * mi.GetAabb();
                if (bb.Size.Y > 0.35f || bb.Size.X + bb.Size.Z < 0.5f) continue;
                for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                {
                    if ((mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh.SurfaceGetMaterial(i)) is not StandardMaterial3D mat) continue;
                    if (mat.Transparency == BaseMaterial3D.TransparencyEnum.Disabled && !mat.Grow) { mat.Grow = true; mat.GrowAmount = 0.015f; continue; }
                    if (mat.Transparency == BaseMaterial3D.TransparencyEnum.Disabled) continue;
                    mat.Grow = true;
                    mat.GrowAmount = Mathf.Max(mat.GrowAmount, 0.1f);
                    mat.RenderPriority = 0;
                }
            }
        }

        /// <summary>PROJETO: cor do brilho do refino por nível (+1..+11). O último é um roxo forte.</summary>
        public static readonly Color[] RefineColors =
        {
            new Color("#7cff4f"), new Color("#00f0ff"), new Color("#2f7bff"), new Color("#ffe83a"), new Color("#ff8a1f"),
            new Color("#ff2a2a"), new Color("#ff3fc8"), new Color("#00ff9c"), new Color("#e8f4ff"), new Color("#c24dff"), new Color("#8a00ff"),
        };
        static Shader refineShader;
        public static float RefineStrength(int lv) => 0.6f + 1.0f * (lv - 1) / 10f + (lv >= 11 ? 0.4f : 0);
        public static float RefinePeriod(int lv) => 3.6f - 1.0f * (lv - 1) / 10f;

        /// <summary>
        /// PROJETO: brilho do refino em toda a arma, seguindo o formato dela (shaders/refine_glow.gdshader como segunda
        /// passada de cada superfície). Cada nível tem sua cor; a força e o tamanho do brilho crescem com o nível.
        /// </summary>
        public static void ApplyRefineGlow(Node root, int level)
        {
            if (root == null || level <= 0) return;
            refineShader ??= GD.Load<Shader>("res://shaders/refine_glow.gdshader");
            int lv = Mathf.Clamp(level, 1, RefineColors.Length);
            float k = (lv - 1) / (float)(RefineColors.Length - 1);
            var meshes = root.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().ToList();
            if (root is MeshInstance3D self) meshes.Add(self);
            var pulse = new System.Collections.Generic.List<BaseMaterial3D>();
            foreach (var mi in meshes)
            {
                if (mi.Mesh == null) continue;
                for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                {
                    if ((mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh.SurfaceGetMaterial(i)) is not BaseMaterial3D mat) continue;
                    var d = (BaseMaterial3D)mat.Duplicate();
                    var g = new ShaderMaterial { Shader = refineShader };
                    g.SetShaderParameter("glow_color", RefineColors[lv - 1]);
                    g.SetShaderParameter("strength", RefineStrength(lv));
                    g.SetShaderParameter("grow", 0.006f + 0.014f * k);
                    g.SetShaderParameter("period", RefinePeriod(lv));
                    if (d.AlbedoTexture != null) g.SetShaderParameter("albedo_tex", d.AlbedoTexture);
                    if (d.AlbedoTexture != null && d.Transparency != BaseMaterial3D.TransparencyEnum.Disabled) g.SetShaderParameter("use_alpha", true);
                    // a cor do nível entra no próprio material (emissão guiada pela textura: as partes claras pegam mais
                    // cor) e respira pelo RefinePulse; por cima, só o halo do contorno. Uma 2ª passada colada na superfície
                    // brigava pela profundidade com a arma e piscava a peça inteira em algumas placas de vídeo.
                    d.EmissionEnabled = true;
                    d.Emission = RefineColors[lv - 1];
                    d.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Add;
                    if (d.AlbedoTexture != null) d.EmissionTexture = d.AlbedoTexture;
                    d.EmissionEnergyMultiplier = 0;
                    pulse.Add(d);
                    // sem a 2ª passada (o halo do contorno): numa lâmina fina, a casca crescida pela normal abria e fechava
                    // conforme a câmera e o personagem se mexiam, e a borda cintilava. Fica só a cor no próprio material.
                    // A cor sobe um pouco para compensar o halo
                    d.EmissionEnergyMultiplier = 0;
                    mi.SetSurfaceOverrideMaterial(i, d);
                }
            }
            if (pulse.Count > 0) root.AddChild(new RefinePulse { Mats = pulse, Strength = RefineStrength(lv), Period = RefinePeriod(lv) });
        }

        /// <summary>
        /// PROJETO (nível alto): tinge o modelo (elites e itens novos acima do 40). Cada malha ganha uma cópia
        /// do material com a cor multiplicada e um leve brilho da mesma cor; o material original não muda.
        /// </summary>
        public static void Tint(Node root, float[] tint, float glow = 0.12f)
        {
            if (root == null || tint == null || tint.Length < 3) return;
            var c = new Color(tint[0], tint[1], tint[2]);
            var meshes = root.FindChildren("*", "MeshInstance3D", true, false).ToList();
            if (root is MeshInstance3D self) meshes.Add(self);
            foreach (var n in meshes)
            {
                var mi = (MeshInstance3D)n;
                if (mi.Mesh == null) continue;
                for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                {
                    if ((mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh.SurfaceGetMaterial(i)) is not StandardMaterial3D mat) continue;
                    var d = (StandardMaterial3D)mat.Duplicate();
                    d.AlbedoColor = d.AlbedoColor * c;
                    if (glow > 0)
                    {
                        d.EmissionEnabled = true;
                        d.Emission = new Color(Mathf.Min(1, c.R * 0.7f), Mathf.Min(1, c.G * 0.7f), Mathf.Min(1, c.B * 0.7f));
                        d.EmissionEnergyMultiplier = glow;
                        if (d.EmissionTexture == null && d.AlbedoTexture != null) { d.EmissionTexture = d.AlbedoTexture; d.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply; }
                    }
                    mi.SetSurfaceOverrideMaterial(i, d);
                }
            }
        }

        public static AnimationPlayer Anim(Node root)
        {
            var l = root.FindChildren("*", "AnimationPlayer", true, false);
            return l.Count > 0 ? (AnimationPlayer)l[0] : null;
        }

        public static Skeleton3D Skeleton(Node root)
        {
            var l = root.FindChildren("*", "Skeleton3D", true, false);
            return l.Count > 0 ? (Skeleton3D)l[0] : null;
        }

        public static void Shadows(Node root, bool on)
        {
            foreach (var n in root.FindChildren("*", "GeometryInstance3D", true, false))
                ((GeometryInstance3D)n).CastShadow = on ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
        }

        /// <summary>Prende um objeto num osso (ex.: "Bip01 R fixed"). O objeto deve estar no espaço do .nif.</summary>
        public static Node3D Attach(Node root, string bone, Node3D child)
        {
            var sk = Skeleton(root);
            if (sk != null)
            {
                int idx = sk.FindBone(bone);
                if (idx < 0) idx = sk.FindBone(bone.Replace(":", "_"));
                if (idx >= 0)
                {
                    var ba = new BoneAttachment3D { Name = "Att_" + bone.Replace(" ", "_") };
                    sk.AddChild(ba);
                    ba.BoneIdx = idx;
                    ba.AddChild(child);
                    return ba;
                }
            }
            var n = root.FindChild(bone, true, false) as Node3D;
            n?.AddChild(child);
            return n;
        }

        /// <summary>Instancia um .glb sem a raiz (rotação Z-up -> Y-up e escala 0.04), para prender num osso.</summary>
        public static Node3D LoadUnrooted(string path)
        {
            var inst = Instance(path);
            if (inst == null) return null;
            var holder = new Node3D { Name = path.GetFile().GetBaseName() };
            Node top = inst;
            if (inst.GetChildCount() == 1 && inst.GetChild(0) is Node3D) top = inst.GetChild(0);
            foreach (var c in top.GetChildren())
            {
                foreach (var d in c.FindChildren("*", "", true, false)) d.Owner = null;
                c.Owner = null;
                top.RemoveChild(c);
                holder.AddChild(c);
            }
            inst.Free();
            FixMaterials(holder);
            Shadows(holder, true);
            return holder;
        }

        /// <summary>
        /// Usa as malhas skinadas de uma "parte" (rosto, cabelo, armadura) no esqueleto do personagem.
        /// As partes foram exportadas sozinhas, mas com os mesmos nomes de ossos.
        /// </summary>
        public static List<MeshInstance3D> BindPart(Node charRoot, string partPath)
        {
            var outp = new List<MeshInstance3D>();
            var sk = Skeleton(charRoot);
            if (sk == null) return outp;
            var inst = Instance(partPath);
            if (inst == null) return outp;
            foreach (var n in inst.FindChildren("*", "MeshInstance3D", true, false))
            {
                var m = (MeshInstance3D)n;
                if (m.Mesh == null || !m.Visible || m.Skin == null) continue;
                var nm = new MeshInstance3D { Mesh = m.Mesh, Skin = FixBinds(m.Skin, sk), Name = "Part_" + partPath.GetFile().GetBaseName() };
                sk.AddChild(nm);
                nm.Skeleton = new NodePath("..");
                outp.Add(nm);
            }
            inst.Free();
            foreach (var nm in outp) { FixMaterials(nm); nm.CastShadow = GeometryInstance3D.ShadowCastingSetting.On; }
            return outp;
        }

        /// <summary>
        /// A importação do glb renomeia ossos de nome repetido (fskirt01 → fskirt01_2, mantle01_2, breast01_2...).
        /// Sem consertar, esses vértices ficam presos na origem e viram "fitas" esticadas (saias, mantos, robe da Priest).
        /// Aqui cada nome que o esqueleto do personagem não tem volta para o nome original.
        /// </summary>
        static Skin FixBinds(Skin skin, Skeleton3D sk)
        {
            if (skin == null) return null;
            Skin outp = null;
            for (int i = 0; i < skin.GetBindCount(); i++)
            {
                string n = skin.GetBindName(i);
                if (string.IsNullOrEmpty(n) || sk.FindBone(n) >= 0) continue;
                var m = System.Text.RegularExpressions.Regex.Match(n, @"^(.*)_\d+$");
                if (!m.Success || sk.FindBone(m.Groups[1].Value) < 0) continue;
                outp ??= (Skin)skin.Duplicate();
                outp.SetBindName(i, m.Groups[1].Value);
            }
            return outp ?? skin;
        }

        public static void SetLoop(AnimationPlayer ap, string anim, bool loop)
        {
            if (ap == null || string.IsNullOrEmpty(anim) || !ap.HasAnimation(anim)) return;
            var a = ap.GetAnimation(anim);
            var mode = loop ? Animation.LoopModeEnum.Linear : Animation.LoopModeEnum.None;
            if (a.LoopMode != mode) a.LoopMode = mode;
        }

        /// <summary>
        /// PROJETO: cria (uma vez) a versão espelhada de uma animação, com o nome da original + sufixo
        /// (golpe com a mão esquerda do Blade Runner com duas garras). O esqueleto Biped é simétrico: os ossos
        /// "Bip01 L ..." e "Bip01 R ..." trocam de trilha e cada pose local é refletida pelo plano do meio do corpo.
        /// Sendo M a reflexão no espaço do esqueleto e K_b = G_par(b)⁻¹·M·G_b (bases de descanso globais), a pose local
        /// espelhada do osso b vem do seu par a: L'_b = K_pai⁻¹ · L_a · K_b.
        /// </summary>
        public static bool EnsureMirrored(AnimationPlayer ap, Skeleton3D sk, string name, string suffix)
        {
            if (ap == null || sk == null || !name.EndsWith(suffix)) return false;
            if (ap.HasAnimation(name)) return true;
            string srcName = name.Substring(0, name.Length - suffix.Length);
            if (!ap.HasAnimation(srcName)) return false;
            var src = ap.GetAnimation(srcName);
            int n = sk.GetBoneCount();
            var g = new Basis[n];
            for (int i = 0; i < n; i++) g[i] = sk.GetBoneGlobalRest(i).Basis.Orthonormalized();
            int lc = sk.FindBone("Bip01 L Clavicle"), rc = sk.FindBone("Bip01 R Clavicle");
            if (lc < 0 || rc < 0) return false;
            var lat = (sk.GetBoneGlobalRest(lc).Origin - sk.GetBoneGlobalRest(rc).Origin).Normalized();
            // reflexão pelo plano perpendicular ao eixo lateral: I - 2·n·nᵀ
            var M = new Basis(
                new Vector3(1 - 2 * lat.X * lat.X, -2 * lat.X * lat.Y, -2 * lat.X * lat.Z),
                new Vector3(-2 * lat.Y * lat.X, 1 - 2 * lat.Y * lat.Y, -2 * lat.Y * lat.Z),
                new Vector3(-2 * lat.Z * lat.X, -2 * lat.Z * lat.Y, 1 - 2 * lat.Z * lat.Z));
            int Partner(int i)
            {
                string bn = sk.GetBoneName(i);
                string other = bn.Contains(" L ") ? bn.Replace(" L ", " R ") : bn.Contains(" R ") ? bn.Replace(" R ", " L ") : bn;
                int j = other == bn ? i : sk.FindBone(other);
                return j >= 0 ? j : i;
            }
            var K = new Basis[n];
            for (int i = 0; i < n; i++) K[i] = g[Partner(i)].Inverse() * M * g[i];
            Basis KParentInv(int b) { int p = sk.GetBoneParent(b); return p < 0 ? M : K[p].Inverse(); }
            var dst = (Animation)src.Duplicate(true);
            for (int t = 0; t < src.GetTrackCount(); t++)
            {
                var path = src.TrackGetPath(t);
                string bone = path.GetConcatenatedSubNames();
                int a = sk.FindBone(bone);
                // só o corpo Biped: rosto (olhos e boca sem L/R no nome) e ossos de arma ("fixed") ficam como estão,
                // seguindo o osso pai já espelhado
                if (a < 0 || !bone.StartsWith("Bip01") || bone.Contains("fixed")) continue;
                int b = Partner(a);
                var type = src.TrackGetType(t);
                if (type != Animation.TrackType.Position3D && type != Animation.TrackType.Rotation3D) continue;
                string basePath = path.ToString();
                dst.TrackSetPath(t, basePath.Substring(0, basePath.Length - bone.Length) + sk.GetBoneName(b));
                var kp = KParentInv(b);
                for (int k = 0; k < src.TrackGetKeyCount(t); k++)
                {
                    var v = src.TrackGetKeyValue(t, k);
                    if (type == Animation.TrackType.Position3D)
                        dst.TrackSetKeyValue(t, k, kp * v.AsVector3());
                    else
                        dst.TrackSetKeyValue(t, k, (kp * new Basis(v.AsQuaternion()) * K[b]).Orthonormalized().GetRotationQuaternion());
                }
            }
            var lib = ap.GetAnimationLibrary(ap.FindAnimationLibrary(src));
            lib.AddAnimation(name, dst);
            return true;
        }
    }

    /// <summary>Efeitos originais (.nif de efeito) tocados pelo effect_player.gd.</summary>
    public static class Fx
    {
        static GDScript script;
        /// <summary>
        /// PROJETO: tempo máximo de um efeito que toca uma vez. Os de skill do original duram de 4 a 12 s (as auras dos
        /// fortalecimentos chegam a 12) e ficavam muito tempo na tela; passam a sumir em até 2 s.
        /// </summary>
        public const float DefaultMaxTime = 2.5f;

        public static bool Available(string id)
            => !string.IsNullOrEmpty(id) && ResourceLoader.Exists($"res://assets/effects/{id}.glb") && FileAccess.FileExists($"res://assets/effects/{id}.json");

        /// <param name="yaw">giro (rad) em Y: efeitos de skill são feitos no espaço do personagem (frente = +Z),
        /// então giram junto com ele; NaN = sem giro. Com <paramref name="follow"/>, <paramref name="turn"/> faz o efeito
        /// continuar girando com quem ele segue.</param>
        public static Node3D Spawn(Node parent, string id, Vector3 pos, Node3D follow = null, float scale = 1f, bool loop = false,
                                   float yaw = float.NaN, bool turn = false, float speed = 1f, float maxTime = DefaultMaxTime, bool punch = false, Color? tint = null)
        {
            if (!Available(id) || parent == null) return null;
            script ??= GD.Load<GDScript>("res://scripts/effect_player.gd");
            var e = (Node3D)script.New();
            e.Set("effect_id", id);
            if (follow != null) e.Set("follow", follow);
            e.Set("effect_scale", scale);
            e.Set("loop", loop);
            if (speed != 1f) e.Set("time_scale", speed);
            if (maxTime > 0 && !loop) e.Set("max_time", maxTime);
            if (punch) e.Set("punch", true);
            if (tint.HasValue) e.Set("tint", tint.Value);
            parent.AddChild(e);
            e.GlobalPosition = pos;
            if (!float.IsNaN(yaw)) e.Rotation = new Vector3(0, yaw, 0);
            if (follow != null) e.Set("follow_offset", pos - follow.GlobalPosition);
            if (follow != null && turn) e.Set("follow_turn", true);
            return e;
        }
    }

    /// <summary>Faz a cor do refino respirar: sobe e desce em seno, devagar, sem apagar de vez (PROJETO).</summary>
    public partial class RefinePulse : Node
    {
        public System.Collections.Generic.List<BaseMaterial3D> Mats;
        public float Strength = 1, Period = 3;
        /// <summary>Todas as peças refinadas pulsam juntas (relógio do jogo e o mesmo ciclo para todos os níveis).</summary>
        public const float SharedPeriod = 3.0f;
        public override void _Process(double delta)
        {
            float t = (float)(Time.GetTicksMsec() / 1000.0);
            float w = 0.5f - 0.5f * Mathf.Cos(Mathf.Tau * t / SharedPeriod);
            float e = Strength * 0.17f * (0.05f + 0.95f * w * w * (3 - 2 * w));   // apaga até ~5% e acende de novo
            foreach (var m in Mats) if (m != null) m.EmissionEnergyMultiplier = e;
        }
    }
}
