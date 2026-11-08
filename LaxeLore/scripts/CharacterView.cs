using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;

namespace LaxeLore
{
    /// <summary>
    /// Desenha um personagem a partir do <see cref="Character"/> do núcleo: esqueleto e
    /// animações do gênero (man.glb / woman.glb), rosto, cabelo, partes de armadura e
    /// armas presas nos ossos originais.
    /// </summary>
    public partial class CharacterView : Node3D
    {
        /// <summary>A tabela Item manda o escudo para "Bip01 L armfixed", mas nesse osso ele atravessa a barriga.</summary>
        static readonly Dictionary<string, string> BoneOverride = new Dictionary<string, string> { ["Bip01 L armfixed"] = "Bip01 L armfixed01" };

        public Node3D Model;
        public AnimationPlayer Ap;
        /// <summary>Pose de pulo por cima da animação (PROJETO): Jump.Progress 0..1 durante o pulo.</summary>
        public JumpPose Jump;
        /// <summary>Modelo da arma na mão (para o espectro do dardo da Atalanta).</summary>
        public Node3D WeaponModel;
        string gender = "", sig = "";
        readonly Dictionary<string, List<MeshInstance3D>> parts = new Dictionary<string, List<MeshInstance3D>>();
        readonly List<Node> attachments = new List<Node>();
        readonly List<Node> gear = new List<Node>();
        int lastSerial = -1;

        public void Build(GameDb db, Character c)
        {
            if (gender != c.Gender)
            {
                Model?.QueueFree();
                parts.Clear();
                attachments.Clear();
                gender = c.Gender;
                Model = ModelKit.Instance($"res://assets/characters/{c.Gender}.glb");
                if (Model == null)
                {
                    // arquivo do personagem faltando/corrompido: mostra uma cápsula para o jogo não travar
                    GD.PushError($"Modelo do personagem não encontrado: res://assets/characters/{c.Gender}.glb (extraia o projeto completo)");
                    Model = new Node3D { Name = "Fallback" };
                    Model.AddChild(new MeshInstance3D { Mesh = new CapsuleMesh { Radius = 0.3f, Height = 1.7f }, Position = new Vector3(0, 0.85f, 0) });
                }
                AddChild(Model);
                Ap = ModelKit.Anim(Model);
                var skel = ModelKit.Skeleton(Model);
                if (skel != null) { Jump = new JumpPose { Name = "JumpPose" }; skel.AddChild(Jump); }
                sig = "";
            }
            string s = $"{c.Face}|{c.Hair}|{c.HairColor}|{c.ClassId}|{string.Join(",", c.Equip.Values)}";
            if (s == sig) return;
            sig = s;
            var g = db.Genders[c.Gender];
            void SetPart(string slot, string id)
            {
                if (parts.TryGetValue(slot, out var cur) && cur.Count > 0 && cur[0].Name == "Part_" + id) return;
                if (cur != null) foreach (var n in cur) n.QueueFree();
                parts[slot] = string.IsNullOrEmpty(id) ? new List<MeshInstance3D>() : ModelKit.BindPart(Model, $"res://assets/parts/{id}.glb");
            }
            SetPart("face", c.Face);
            SetPart("hair", c.Hair);
            ApplyHairColor(c);
            foreach (var slot in new[] { "body", "arms", "feet", "head" })
            {
                string id = "";
                if (c.Equip.TryGetValue(slot, out var iid) && db.Item(iid) is ItemDef it)
                {
                    // Blade Runner (PROJETO): a armadura leve continua leve (status), mas usa o modelo da armadura pesada
                    // do mesmo nível, como as das outras classes
                    string code = (OriginalLook ? null : HeavyLook(db, c.Class(db)?.BaseClass ?? 0, it)) ?? it.PartCode;
                    if (code != "")
                    {
                        id = g.PartFor(code);
                        if (!ResourceLoader.Exists($"res://assets/parts/{id}.glb")) id = "";
                    }
                    if (id == "" && it.PartCode != "" && code != it.PartCode)
                    {
                        id = g.PartFor(it.PartCode);
                        if (!ResourceLoader.Exists($"res://assets/parts/{id}.glb")) id = "";
                    }
                }
                if (id == "" && g.Body.TryGetValue(slot, out var def)) id = def;
                SetPart(slot, id);
                // armaduras acima do nível 40 (PROJETO): a mesma peça tingida com a cor do nível
                float[] tint = c.Equip.TryGetValue(slot, out var tid) ? db.Item(tid)?.Tint : null;
                // cor da classe (PROJETO, data/class_colors.json): só nas peças de armadura equipadas
                var pal = c.Equip.ContainsKey(slot) ? ClassPalette(c.Class(db)?.BaseClass ?? 0) : null;
                foreach (var mi in parts[slot])
                {
                    if (!IsInstanceValid(mi) || mi.Mesh == null) continue;
                    for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++) mi.SetSurfaceOverrideMaterial(i, null);
                    if (pal != null) ApplyClassColor(mi, pal, tint, PartStyle(c.Class(db)?.BaseClass ?? 0, c.Equip.TryGetValue(slot, out var pid) ? db.Item(pid)?.PartCode : null, slot, pid), id);
                    else if (tint != null && !OriginalLook) ApplyLevelTint(mi, tint);
                }
            }
            // peças extras da classe (PROJETO, ClassGear): com armadura no corpo
            foreach (var gnode in gear) if (IsInstanceValid(gnode)) gnode.QueueFree();
            gear.Clear();
            if (c.Equip.TryGetValue("body", out var bodyId) && db.Item(bodyId) is ItemDef bodyIt && ClassPalette(c.Class(db)?.BaseClass ?? 0) is Color[] gpal)
                gear.AddRange(ClassGear.Build(Model, c.Class(db)?.BaseClass ?? 0, gpal, bodyIt.ReqLevel, bodyIt.Id,
                    new[] { "body", "arms", "feet" }.Where(parts.ContainsKey).SelectMany(k => parts[k]).ToList()));
            // Blade Runner (PROJETO): máscara de Pikeman, o estilo segue a opção de rosto escolhida na criação
            if ((c.Class(db)?.BaseClass ?? 0) == 3 && ClassPalette(3) is Color[] mpal && parts.TryGetValue("face", out var faceParts))
                gear.AddRange(ClassGear.Mask(Model, mpal, Math.Max(0, g.Faces.IndexOf(c.Face)), faceParts));
            foreach (var a in attachments) if (IsInstanceValid(a)) a.QueueFree();
            attachments.Clear();
            WeaponModel = null;
            foreach (var slot in new[] { "weapon", "shield" })
            {
                if (!c.Equip.TryGetValue(slot, out var iid) || !(db.Item(iid) is ItemDef it) || it.Model == "" || it.Bone == "") continue;
                var m = ModelKit.LoadUnrooted($"res://assets/items/{it.Model}.glb");
                if (m == null) continue;
                // garra na mão esquerda (Blade Runner): espelho exato da posição da garra da mão direita
                var holder = slot == "shield" && it.Slot == "weapon" ? AttachMirrored(m, it.Bone)
                           : ModelKit.Attach(Model, BoneOverride.TryGetValue(it.Bone, out var b) ? b : it.Bone, m);
                if (holder == null) { m.QueueFree(); continue; }
                attachments.Add(holder is BoneAttachment3D ? holder : m);
                ModelKit.OpaqueWeapon(m);
                if (it.Tint != null) ModelKit.Tint(m, it.Tint, 0.4f);   // itens acima do nível 40 (PROJETO)
                // brilho do refino (PROJETO): toda a arma brilha na cor do nível, pulsando (ModelKit.ApplyRefineGlow).
                // Substitui o IntensifyEffect de 2008, que era um efeito solto preso perto do cabo.
                if (slot == "weapon") WeaponModel = m;
                ModelKit.ApplyRefineGlow(m, LaxeLore.Core.Rules.ItemRef.Parse(iid).level);   // arma e escudo
            }
            Ground();
        }

        /// <summary>
        /// PROJETO: prende a arma da mão direita na mão esquerda, espelhada. O osso da arma direita ("Bip01 R armfixed")
        /// fica numa pose fixa em relação ao antebraço; a mesma pose, refletida pelo eixo lateral do Biped (Z local),
        /// vai no antebraço esquerdo, e o modelo leva escala Z = -1.
        /// </summary>
        Node3D AttachMirrored(Node3D m, string bone)
        {
            var sk = ModelKit.Skeleton(Model);
            if (sk == null) return null;
            int rb = sk.FindBone(bone), lf = sk.FindBone("Bip01 L Forearm"), rf = sk.FindBone("Bip01 R Forearm");
            if (rb < 0 || lf < 0 || sk.GetBoneParent(rb) != rf) return null;
            var rest = sk.GetBoneRest(rb);
            Vector3 p = sk.GetBonePosePosition(rb); Quaternion q = sk.GetBonePoseRotation(rb);
            if (p == Vector3.Zero) { p = rest.Origin; q = rest.Basis.GetRotationQuaternion(); }
            var ba = new BoneAttachment3D { Name = "Att_OffHand", BoneIdx = lf };
            sk.AddChild(ba);
            var pivot = new Node3D { Transform = new Transform3D(new Basis(new Quaternion(-q.X, -q.Y, q.Z, q.W)), new Vector3(p.X, p.Y, -p.Z)) };
            ba.AddChild(pivot);
            pivot.AddChild(m);
            m.Scale = new Vector3(m.Scale.X, m.Scale.Y, -m.Scale.Z);
            return ba;
        }

        static Dictionary<int, Color[]> palettes;
        static readonly Dictionary<int, Dictionary<string, object>> styles = new Dictionary<int, Dictionary<string, object>>();
        static Shader armorShader;

        /// <summary>Paleta da classe (main, dark, trim, accent) ou null se a classe não tiver.</summary>
        /// <summary>Documentação (antes e depois): LX_ORIGINAL=1 desenha as armaduras como no cliente, sem cor de classe,
        /// sem peças de classe e sem o tom do nível.</summary>
        public static readonly bool OriginalLook = System.Environment.GetEnvironmentVariable("LX_ORIGINAL") == "1";

        public static Color[] ClassPalette(int baseClass)
        {
            if (OriginalLook) return null;
            if (palettes == null)
            {
                palettes = new Dictionary<int, Color[]>();
                if (FileAccess.FileExists("res://data/class_colors.json") && LaxeLore.Core.Data.Json.Parse(FileAccess.GetFileAsString("res://data/class_colors.json")) is Dictionary<string, object> d)
                    foreach (var kv in d)
                        if (int.TryParse(kv.Key, out int cls) && kv.Value is Dictionary<string, object> o)
                        {
                            palettes[cls] = new[] { "main", "dark", "trim", "accent" }.Select(k => new Color(o.TryGetValue(k, out var v) ? (string)v : "#ffffff")).ToArray();
                            styles[cls] = o;
                        }
            }
            return palettes.TryGetValue(baseClass, out var p) ? p : null;
        }

        static readonly Dictionary<Texture2D, bool> goldTex = new Dictionary<Texture2D, bool>();

        /// <summary>A textura é quase toda amarela/dourada (mais de 35% das partes coloridas, sem contar a pele)?</summary>
        static bool MostlyGold(Texture2D tex)
        {
            if (goldTex.TryGetValue(tex, out var r)) return r;
            r = false;
            try
            {
                var img = tex.GetImage();
                if (img != null)
                {
                    if (img.IsCompressed()) img.Decompress();
                    int gold = 0, colored = 0;
                    for (int y = 0; y < img.GetHeight(); y += 4)
                        for (int x = 0; x < img.GetWidth(); x += 4)
                        {
                            var c = img.GetPixel(x, y);
                            if (c.A < 0.5f) continue;
                            float h = c.H * 360, s = c.S, v = c.V;
                            bool skin = h > 8 && h < 40 && s > 0.18 && s < 0.58 && v > 0.56;
                            if (skin || s < 0.25) continue;
                            colored++;
                            if (h >= 36 && h <= 60 && s > 0.45) gold++;
                        }
                    r = colored > 0 && gold > colored * 0.35f;
                }
            }
            catch { }
            goldTex[tex] = r;
            return r;
        }

        /// <summary>Classes cuja armadura leve aparece com o modelo da pesada do mesmo nível (data/class_colors.json "heavy_look").</summary>
        static string HeavyLook(GameDb db, int baseClass, ItemDef it)
        {
            if (it == null || !(it.Kind ?? "").StartsWith("light")) return null;
            ClassPalette(baseClass);
            if (!styles.TryGetValue(baseClass, out var st) || !st.TryGetValue("heavy_look", out var hl) || !(hl is bool b && b)) return null;
            // posição da peça na linha leve (por nível) → mesma posição na linha pesada (x031, x033, x035...)
            var line = db.Items.Values.Where(i => i.Slot == it.Slot && (i.Kind ?? "") == it.Kind).OrderBy(i => i.ReqLevel).ThenBy(i => i.Id).ToList();
            int n = line.FindIndex(i => i.Id == it.Id);
            if (n < 0) return null;
            int baseCode = it.Slot switch { "body" => 2031, "arms" => 4031, "feet" => 6031, _ => 0 };
            if (baseCode == 0) return null;
            for (int k = n; k >= 0; k--)   // sem modelo nesse nível: o anterior que existir
            {
                string code = (baseCode + 2 * k).ToString();
                if (db.Items.Values.Any(i => i.PartCode == code)) return code;
            }
            return null;
        }

        /// <summary>Estilo da classe, com o ajuste próprio da peça quando existe ("parts": {"código da peça": {...}}).</summary>
        /// <summary>Estilo da classe com os ajustes do tipo de peça ("slots": arms, feet...) e da peça ("parts": código).</summary>
        static Dictionary<string, object> PartStyle(int baseClass, string partCode, string slot = null, string itemId = null)
        {
            var st = styles.GetValueOrDefault(baseClass);
            if (st == null) return null;
            Dictionary<string, object> m = null;
            void Merge(string group, string key)
            {
                if (string.IsNullOrEmpty(key) || !st.TryGetValue(group, out var go) || go is not Dictionary<string, object> gd
                    || !gd.TryGetValue(key, out var o) || o is not Dictionary<string, object> ov) return;
                m ??= new Dictionary<string, object>(st);
                foreach (var kv in ov) m[kv.Key] = kv.Value;
            }
            Merge("slots", slot);
            Merge("parts", partCode);
            // uma armadura específica (ex.: emblema no peito da última armadura do Knight); refino/raridade contam como a base
            Merge("items", LaxeLore.Core.Rules.ItemRef.BaseId(itemId ?? ""));
            return m ?? st;
        }

        static readonly Dictionary<Texture2D, ImageTexture> skinMasks = new Dictionary<Texture2D, ImageTexture>();

        /// <summary>
        /// Máscara de pele da textura: pixels com cor de pele, só onde formam áreas grandes (abertura morfológica: erode e
        /// depois dilata). Listras finas da mesma cor — tecido pêssego/laranja que na textura original é igual à pele —
        /// somem da máscara e recebem a cor da classe; braços, pernas e barriga continuam pele.
        /// </summary>
        static ImageTexture SkinMask(Texture2D tex)
        {
            if (skinMasks.TryGetValue(tex, out var have)) return have;
            ImageTexture outp = null;
            try
            {
                var img = tex.GetImage();
                if (img != null)
                {
                    img = (Image)img.Duplicate();
                    if (img.IsCompressed()) img.Decompress();
                    int w0 = img.GetWidth(), h0 = img.GetHeight();
                    float k = Mathf.Min(1f, 256f / Mathf.Max(w0, h0));
                    if (k < 1f) img.Resize(Mathf.Max(1, (int)(w0 * k)), Mathf.Max(1, (int)(h0 * k)), Image.Interpolation.Bilinear);
                    int W = img.GetWidth(), H = img.GetHeight();
                    var m = new bool[W * H];
                    for (int y = 0; y < H; y++)
                        for (int x = 0; x < W; x++)
                        {
                            var c = img.GetPixel(x, y);
                            float hh = c.H * 360, ss = c.S, vv = c.V, sum = c.R + c.G + c.B + 1e-4f, rgd = (c.R - c.G) / sum;
                            // classificação larga (pele clara, sombras e brilhos dela)
                            m[y * W + x] = c.A > 0.3f && hh > 2 && hh < 38f && ss > 0.08f && ss < 0.66f && vv > 0.24f && rgd > 0.005f && rgd < 0.22f;
                        }
                    int er = Mathf.Max(1, W / 96);          // ~2-3 px: tira o que é mais fino que isso (listras de tecido)
                    m = Morph(Morph(m, W, H, er, false), W, H, er + 1, true);
                    // fecha os buracos dentro da pele (pintas de sombra que viravam manchas da cor da classe)
                    int cr = Mathf.Max(2, W / 64);
                    m = Morph(Morph(m, W, H, cr, true), W, H, cr, false);
                    var mi = Image.CreateEmpty(W, H, false, Image.Format.L8);
                    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) mi.SetPixel(x, y, m[y * W + x] ? Colors.White : Colors.Black);
                    outp = ImageTexture.CreateFromImage(mi);
                }
            }
            catch { outp = null; }
            skinMasks[tex] = outp;
            return outp;
        }

        /// <summary>Erosão (dilate=false) ou dilatação com quadrado de raio r (separável: linhas e depois colunas).</summary>
        static bool[] Morph(bool[] m, int W, int H, int r, bool dilate)
        {
            var t = new bool[m.Length]; var o = new bool[m.Length];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    bool v = !dilate;
                    for (int d = -r; d <= r; d++) { int xx = Mathf.Clamp(x + d, 0, W - 1); bool b = m[y * W + xx]; if (dilate ? b : !b) { v = dilate; break; } }
                    t[y * W + x] = v;
                }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    bool v = !dilate;
                    for (int d = -r; d <= r; d++) { int yy = Mathf.Clamp(y + d, 0, H - 1); bool b = t[yy * W + x]; if (dilate ? b : !b) { v = dilate; break; } }
                    o[y * W + x] = v;
                }
            return o;
        }

        /// <summary>Classe sem cor própria: o tom do nível só na armadura, a pele fica como no original.</summary>
        static void ApplyLevelTint(MeshInstance3D mi, float[] tint)
        {
            armorShader ??= GD.Load<Shader>("res://shaders/armor_class.gdshader");
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                if (mi.Mesh.SurfaceGetMaterial(i) is not BaseMaterial3D bm || bm.AlbedoTexture == null) continue;
                var m = new ShaderMaterial { Shader = armorShader };
                m.SetShaderParameter("albedo_tex", bm.AlbedoTexture);
                m.SetShaderParameter("alpha_cut", bm.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor ? bm.AlphaScissorThreshold : 0.5f);
                if (SkinMask(bm.AlbedoTexture) is ImageTexture sm) { m.SetShaderParameter("skin_mask", sm); m.SetShaderParameter("has_skin_mask", true); }
                m.SetShaderParameter("tint_only", true);
                m.SetShaderParameter("tint_col", new Color(tint[0], tint[1], tint[2]));
                mi.SetSurfaceOverrideMaterial(i, m);
            }
        }

        static void ApplyClassColor(MeshInstance3D mi, Color[] pal, float[] tint, Dictionary<string, object> style = null, string partId = null)
        {
            armorShader ??= GD.Load<Shader>("res://shaders/armor_class.gdshader");
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                if (mi.Mesh.SurfaceGetMaterial(i) is not BaseMaterial3D bm || bm.AlbedoTexture == null) continue;
                var m = new ShaderMaterial { Shader = armorShader };
                m.SetShaderParameter("albedo_tex", bm.AlbedoTexture);
                // o estilo da peça pode trocar as cores da classe (ex.: luvas e botas mais escuras)
                Color P(string k, Color d) => style != null && style.TryGetValue(k, out var v) && v is string sv ? new Color(sv) : d;
                m.SetShaderParameter("c_main", P("main", pal[0])); m.SetShaderParameter("c_dark", P("dark", pal[1]));
                m.SetShaderParameter("c_trim", P("trim", pal[2])); m.SetShaderParameter("c_accent", P("accent", pal[3]));
                m.SetShaderParameter("alpha_cut", bm.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor ? bm.AlphaScissorThreshold : 0.5f);
                m.SetShaderParameter("gold_is_main", MostlyGold(bm.AlbedoTexture));
                if (SkinMask(bm.AlbedoTexture) is ImageTexture sm) { m.SetShaderParameter("skin_mask", sm); m.SetShaderParameter("has_skin_mask", true); }
                if (style != null)
                {
                    float F(string k) => style.TryGetValue(k, out var v) && v is double dv ? (float)dv : 0f;
                    if (style.TryGetValue("rim", out var rc) && rc is string rs) m.SetShaderParameter("rim_color", new Color(rs));
                    m.SetShaderParameter("rim_strength", F("rim_strength"));
                    m.SetShaderParameter("metal_amount", F("metal"));
                    m.SetShaderParameter("sheen", F("sheen"));
                    m.SetShaderParameter("gem_glow", F("gem"));
                    m.SetShaderParameter("dark_metal", F("dark_metal"));
                    m.SetShaderParameter("pastel", F("pastel"));
                    m.SetShaderParameter("skin_mail", F("mail"));
                    if (style.ContainsKey("shade")) m.SetShaderParameter("shade_mult", F("shade"));
                    m.SetShaderParameter("detail", F("detail"));
                    m.SetShaderParameter("wear", F("wear"));
                    m.SetShaderParameter("tech", F("tech"));
                    if (style.TryGetValue("tech_color", out var tcv) && tcv is string tcs) m.SetShaderParameter("tech_color", new Color(tcs));
                    m.SetShaderParameter("neutral_amt", F("neutral"));
                    m.SetShaderParameter("second_amt", F("second"));
                    m.SetShaderParameter("scales", F("scales"));
                    m.SetShaderParameter("weight_blur", F("weight_blur"));
                    m.SetShaderParameter("no_gold", F("no_gold") > 0);
                    if (style.ContainsKey("colored_mult")) m.SetShaderParameter("colored_mult", F("colored_mult"));
                    if (style.TryGetValue("sat_range", out var srg) && srg is List<object> sl && sl.Count == 2) m.SetShaderParameter("sat_range", new Vector2(Convert.ToSingle(sl[0]), Convert.ToSingle(sl[1])));
                    m.SetShaderParameter("strict_skin", F("strict_skin") > 0);
                    if (style.ContainsKey("skin_smin")) m.SetShaderParameter("skin_smin", F("skin_smin"));
                    if (style.ContainsKey("skin_hmax")) m.SetShaderParameter("skin_hmax", F("skin_hmax"));
                    if (style.TryGetValue("ember", out var ecv) && ecv is string ecs) m.SetShaderParameter("ember_color", new Color(ecs));
                    if (style.TryGetValue("second_color", out var scv) && scv is string scs) m.SetShaderParameter("c_second", new Color(scs));
                    if (style.ContainsKey("neutral_dark")) m.SetShaderParameter("neutral_dark", F("neutral_dark"));
                }
                // armaduras acima do nível 40: o tom do nível entra de leve por cima da cor da classe
                // retângulos de pele por peça (o tecido laranja/cor de pele de alguns roupões passava por pele)
                if (style != null && partId != null && style.TryGetValue("skin_rects", out var srv) && srv is Dictionary<string, object> srd
                    && srd.TryGetValue(partId, out var rl) && rl is List<object> rects)
                {
                    var arr = new Godot.Collections.Array<Vector4>();
                    foreach (var r in rects.Take(3))
                        if (r is List<object> q && q.Count == 4) arr.Add(new Vector4(Convert.ToSingle(q[0]), Convert.ToSingle(q[1]), Convert.ToSingle(q[2]), Convert.ToSingle(q[3])));
                    while (arr.Count < 3) arr.Add(Vector4.Zero);
                    m.SetShaderParameter("skin_rects", arr);
                    m.SetShaderParameter("skin_rect_n", Math.Min(3, rects.Count));
                }
                // emblema pintado por cima (assets/parts/emblems/{nome}_{peça}.png + _glow.png): desenho próprio de uma armadura
                if (style != null && style.TryGetValue("emblem", out var emv) && emv is string emn && partId != null
                    && ResourceLoader.Exists($"res://assets/parts/emblems/{emn}_{partId}.png"))
                {
                    m.SetShaderParameter("emblem_tex", GD.Load<Texture2D>($"res://assets/parts/emblems/{emn}_{partId}.png"));
                    if (ResourceLoader.Exists($"res://assets/parts/emblems/{emn}_{partId}_glow.png"))
                        m.SetShaderParameter("emblem_glow", GD.Load<Texture2D>($"res://assets/parts/emblems/{emn}_{partId}_glow.png"));
                    m.SetShaderParameter("has_emblem", true);
                    if (style.TryGetValue("emblem_glow_color", out var egc) && egc is string egs) m.SetShaderParameter("emblem_glow_color", new Color(egs));
                }
                if (tint != null && tint.Length >= 3) m.SetShaderParameter("level_tint", new Color(1, 1, 1).Lerp(new Color(tint[0], tint[1], tint[2]), 0.12f));
                mi.SetSurfaceOverrideMaterial(i, m);
            }
        }

        /// <summary>Cor do cabelo: troca a textura pela variação 121{g}1{t}0{cor} do original.</summary>
        void ApplyHairColor(Character c)
        {
            if (!parts.TryGetValue("hair", out var hair) || hair.Count == 0 || c.Hair.Length < 8) return;
            // cabelo 111{g}1{t}01 -> textura 121{g}1{t}0{c}
            string code = "12" + c.Hair.Substring(2, 4) + "0" + Mathf.Clamp(c.HairColor, 1, 9);
            string p = $"res://assets/parts/hair/{code}.png";
            Texture2D tex = c.HairColor > 1 && ResourceLoader.Exists(p) ? GD.Load<Texture2D>(p) : null;
            foreach (var mi in hair)
            {
                if (mi.Mesh == null) continue;
                for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                {
                    var baseMat = mi.Mesh.SurfaceGetMaterial(i) as StandardMaterial3D;
                    if (baseMat == null) continue;
                    if (tex == null) { mi.SetSurfaceOverrideMaterial(i, null); continue; }
                    var m = (StandardMaterial3D)baseMat.Duplicate();
                    m.AlbedoTexture = tex;
                    mi.SetSurfaceOverrideMaterial(i, m);
                }
            }
        }

        /// <summary>Os .nif de personagem deixam os pés ~0,96 m acima da origem: mede os dedos e desce.</summary>
        void Ground()
        {
            var sk = ModelKit.Skeleton(Model);
            if (sk == null || Ap == null) return;
            string idle = Ap.HasAnimation("81100012") ? "81100012" : "";
            if (idle == "") return;
            var keep = Ap.CurrentAnimation;
            Ap.Play(idle);
            Ap.Seek(0, true);
            float low = float.MaxValue;
            foreach (var bn in new[] { "Bip01 L Toe0", "Bip01 R Toe0", "Bip01 L Foot", "Bip01 R Foot" })
            {
                int i = sk.FindBone(bn);
                if (i < 0) continue;
                low = Mathf.Min(low, RelativeTo(sk, i).Y);
            }
            if (low < float.MaxValue) Model.Position = new Vector3(0, Model.Position.Y - (low - 0.03f), 0);
            if (!string.IsNullOrEmpty(keep)) Ap.Play(keep);
            lastSerial = -1;
        }

        Vector3 RelativeTo(Skeleton3D sk, int bone)
        {
            // fora da árvore: acumula transforms até este nó
            Transform3D t = sk.GetBoneGlobalPose(bone);
            Node n = sk;
            while (n != null && n != this)
            {
                if (n is Node3D n3) t = n3.Transform * t;
                n = n.GetParent();
            }
            return t.Origin;
        }

        /// <summary>Toca a animação que a simulação pediu (nome do .kf, velocidade, contador de recomeço).</summary>
        public void Sync(string anim, float speed, bool loop, int serial)
        {
            // golpe com a mão esquerda (duas garras): a animação espelhada é criada na primeira vez
            if (Ap != null && anim != null && anim.EndsWith(LaxeLore.Core.Data.GameDb.MirrorSuffix))
                ModelKit.EnsureMirrored(Ap, ModelKit.Skeleton(Model), anim, LaxeLore.Core.Data.GameDb.MirrorSuffix);
            if (Ap == null || string.IsNullOrEmpty(anim) || !Ap.HasAnimation(anim)) return;
            if (serial == lastSerial) { Ap.SpeedScale = speed; return; }
            lastSerial = serial;
            ModelKit.SetLoop(Ap, anim, loop);
            Ap.Play(anim, 0.12);
            Ap.SpeedScale = speed;
            if (!loop) Ap.Seek(0, true);
        }
    }
}
