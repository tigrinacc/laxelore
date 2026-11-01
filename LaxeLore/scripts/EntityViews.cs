using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.World;

namespace LaxeLore
{
    /// <summary>Modelo de monstro ou NPC que só segue o que a simulação manda.</summary>
    public partial class ActorView : Node3D
    {
        public Node3D Model;
        public AnimationPlayer Ap;
        public float Height = 1.5f;
        int lastSerial = -1;

        /// <summary>Chame depois de adicionar a view na árvore (mede a altura no mundo).</summary>
        public void Load(string path, float scale, float ground)
        {
            Model = ModelKit.Instance(path);
            if (Model == null) return;
            AddChild(Model);
            Model.Scale = Vector3.One * scale;
            // "ground" = vértice mais baixo na pose parada (tools/ground_offset.py); negativos ficam (Digs vive enterrado)
            Model.Position = new Vector3(0, -Mathf.Max(0, ground) * scale, 0);
            ModelKit.FixMaterials(Model);
            ModelKit.Shadows(Model, true);
            Ap = ModelKit.Anim(Model);
            var box = new Aabb();
            bool first = true;
            foreach (var n in Model.FindChildren("*", "MeshInstance3D", true, false))
            {
                var mi = (MeshInstance3D)n;
                if (mi.Mesh == null || !mi.Visible) continue;
                var b = mi.GlobalTransform * mi.GetAabb();
                box = first ? b : box.Merge(b);
                first = false;
            }
            Height = Mathf.Clamp(box.Size.Y, 0.6f, 6f);
        }

        /// <summary>
        /// NPCs: depois que a animação começa, põe os pés no chão. Os ferreiros agachados (8341120x) vêm com o corpo
        /// "sentado" uns 70 cm acima da origem, como se houvesse um banquinho que o mapa não tem; ficavam flutuando
        /// em cima da bancada.
        /// </summary>
        public bool SnapFeet;
        float snapT;
        bool snapped;

        public override void _Process(double delta)
        {
            if (!SnapFeet || snapped || Model == null) return;
            snapT += (float)delta;
            if (snapT < 0.4f) return;
            snapped = true;
            var sk = ModelKit.Skeleton(Model);
            if (sk == null) return;
            float low = float.MaxValue;
            for (int i = 0; i < sk.GetBoneCount(); i++)
            {
                string n = sk.GetBoneName(i);
                if (!(n.Contains("Foot") || n.Contains("Toe"))) continue;
                low = Mathf.Min(low, (sk.GlobalTransform * sk.GetBoneGlobalPose(i)).Origin.Y);
            }
            if (low == float.MaxValue) return;
            float lift = low - GlobalPosition.Y - 0.06f;   // o osso do pé fica uns 6 cm acima da sola
            if (lift > 0.15f) Model.Position -= new Vector3(0, lift, 0);
        }

        /// <summary>Morte sem animação: o corpo tomba para trás (meio segundo), assenta no chão e para de animar.</summary>
        bool fallen;
        float fallBaseY;
        public void FallOver()
        {
            if (Model == null || fallen) return;
            fallen = true; fallBaseY = Model.Position.Y;
            Ap?.Pause();
            var tw = CreateTween();
            tw.TweenProperty(Model, "rotation:x", -Mathf.Pi / 2, 0.55f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tw.Parallel().TweenProperty(Model, "position:y", Model.Position.Y + Height * 0.12f, 0.55f);
        }

        public void Sync(string anim, float speed, bool loop, int serial)
        {
            if (Ap == null || string.IsNullOrEmpty(anim) || !Ap.HasAnimation(anim)) return;
            if (serial == lastSerial) return;
            lastSerial = serial;
            if (fallen && Model != null)
            {
                // renasceu: levanta de novo
                fallen = false;
                Model.Rotation = new Vector3(0, Model.Rotation.Y, Model.Rotation.Z);
                Model.Position = new Vector3(Model.Position.X, fallBaseY, Model.Position.Z);
                Ap?.Play();
            }
            ModelKit.SetLoop(Ap, anim, loop);
            Ap.Play(anim, 0.15);
            Ap.SpeedScale = speed;
            if (!loop) Ap.Seek(0, true);
        }
    }

    /// <summary>
    /// Item no chão: a animação original de drop (o item caindo e quicando) toca uma vez; depois fica
    /// o ícone do item em pé sobre o chão (lido de longe, como no original), com o nome em cima.
    /// </summary>
    public partial class ItemView : Node3D
    {
        Node3D still;
        float t;

        public void Setup(ItemDef it)
        {
            if (it != null && it.Ground != "") Fx.Spawn(this, it.Ground, Vector3.Zero, null, 1f, false);
            still = new Node3D { Visible = false };
            AddChild(still);
            var tex = UiKit.ItemIcon(it);
            if (tex != null) still.AddChild(new Sprite3D { Texture = tex, PixelSize = 0.0075f, Billboard = BaseMaterial3D.BillboardModeEnum.FixedY, Position = new Vector3(0, 0.3f, 0), Shaded = false });
            else still.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.3f, 0.3f, 0.3f) }, Position = new Vector3(0, 0.2f, 0) });
            AddChild(new Label3D
            {
                Text = it?.Name ?? "?", Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 28,
                PixelSize = 0.006f, OutlineSize = 6, Position = new Vector3(0, 0.75f, 0), NoDepthTest = true,
                Modulate = it != null && it.IsPotion ? new Color(0.85f, 1, 0.85f) : new Color(1, 0.92f, 0.55f),
            });
        }

        public override void _Process(double delta)
        {
            t += (float)delta;
            if (!still.Visible && t > 0.55f) still.Visible = true;   // aparece quando a queda termina
        }
    }
    /// <summary>Ponto de coleta (planta ou lenha, Object/Collect do cliente 2008) com o nome por perto.</summary>
    public partial class CollectView : Node3D
    {
        public void Setup(LaxeLore.Core.World.CollectNode n)
        {
            RotationDegrees = new Vector3(0, Mathf.RadToDeg(n.Facing), 0);
            string path = $"res://assets/collect/{n.Def.Model}.glb";
            if (ResourceLoader.Exists(path))
            {
                var m = ModelKit.Instance(path);
                AddChild(m);
                ModelKit.FixMaterials(m);
            }
            else AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.25f, Height = 0.5f }, Position = new Vector3(0, 0.25f, 0) });
            AddChild(new Label3D
            {
                Text = n.Def.Name, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 26, PixelSize = 0.006f, OutlineSize = 6,
                Position = new Vector3(0, 1.0f, 0), Modulate = new Color(0.7f, 1f, 0.6f), VisibilityRangeEnd = 12f,
            });
        }
    }
}
