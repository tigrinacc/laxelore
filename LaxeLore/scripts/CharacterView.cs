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
        string gender = "", sig = "";
        readonly Dictionary<string, List<MeshInstance3D>> parts = new Dictionary<string, List<MeshInstance3D>>();
        readonly List<Node> attachments = new List<Node>();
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
                sig = "";
            }
            string s = $"{c.Face}|{c.Hair}|{c.HairColor}|{string.Join(",", c.Equip.Values)}";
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
                if (c.Equip.TryGetValue(slot, out var iid) && db.Item(iid) is ItemDef it && it.PartCode != "")
                {
                    id = g.PartFor(it.PartCode);
                    if (!ResourceLoader.Exists($"res://assets/parts/{id}.glb")) id = "";
                }
                if (id == "" && g.Body.TryGetValue(slot, out var def)) id = def;
                SetPart(slot, id);
                // armaduras acima do nível 40 (PROJETO): a mesma peça tingida com a cor do nível
                float[] tint = c.Equip.TryGetValue(slot, out var tid) ? db.Item(tid)?.Tint : null;
                foreach (var mi in parts[slot])
                {
                    if (!IsInstanceValid(mi) || mi.Mesh == null) continue;
                    for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++) mi.SetSurfaceOverrideMaterial(i, null);
                    if (tint != null) ModelKit.Tint(mi, tint, 0.15f);
                }
            }
            foreach (var a in attachments) if (IsInstanceValid(a)) a.QueueFree();
            attachments.Clear();
            foreach (var slot in new[] { "weapon", "shield" })
            {
                if (!c.Equip.TryGetValue(slot, out var iid) || !(db.Item(iid) is ItemDef it) || it.Model == "" || it.Bone == "") continue;
                var m = ModelKit.LoadUnrooted($"res://assets/items/{it.Model}.glb");
                if (m == null) continue;
                var holder = ModelKit.Attach(Model, BoneOverride.TryGetValue(it.Bone, out var b) ? b : it.Bone, m);
                attachments.Add(holder is BoneAttachment3D ? holder : m);
                if (it.Tint != null) ModelKit.Tint(m, it.Tint, 0.4f);   // itens acima do nível 40 (PROJETO)
                // brilho do refino (IntensifyEffect de 2008): o efeito vai preso na arma e fica em loop
                if (slot == "weapon" && db.RefineGlowFx(iid) is string fx && fx != "")
                {
                    // o efeito foi feito no espaço da arma: a raiz dele já traz o giro e a escala (0,04) do conversor,
                    // iguais aos da raiz da arma; então desfaz a transformação da raiz da arma
                    var glow = Fx.Spawn(m, fx, m.GlobalPosition, null, 1f, true);
                    if (glow != null)
                    {
                        var rootT = new Transform3D(new Basis(new Quaternion(-0.70710678f, 0, 0, 0.70710678f)).Scaled(Vector3.One * 0.04f), Vector3.Zero);
                        glow.GlobalTransform = m.GlobalTransform * rootT.AffineInverse();
                        glow.Name = "RefineGlow";
                    }
                }
            }
            Ground();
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
