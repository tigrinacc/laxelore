using System.Linq;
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
            if (lift <= 0.15f) return;
            // o corpo desce até os pés tocarem o chão; os objetos soltos no chão do modelo (bigorna, caixa: malhas sem
            // pele com a base no chão) ficam onde estavam, na frente do NPC, e não afundam junto
            static bool OnBone(Node n) { for (var q = n.GetParent(); q != null; q = q.GetParent()) if (q is BoneAttachment3D) return true; return false; }
            var floorProps = Model.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
                .Where(mi => mi.Skin == null && mi.Mesh != null && !OnBone(mi) && (mi.GlobalTransform * mi.GetAabb()).Position.Y - GlobalPosition.Y < 1.2f)
                .Select(mi => (mi, mi.GlobalPosition)).ToList();
            Model.Position -= new Vector3(0, lift, 0);
            foreach (var (mi, gp) in floorProps) mi.GlobalPosition = gp;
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
    /// <summary>
    /// Item no chão. PROJETO: o nome fica meio apagado e acende por inteiro com o mouse em cima; respeita a
    /// profundidade (personagens e construções na frente cobrem o nome). Peças raras para cima ganham um brilho
    /// próprio da raridade: anel no chão (raro), anel e facho curto (épico), facho alto dourado e faíscas (lendário).
    /// </summary>
    public partial class ItemView : Node3D
    {
        Node3D still;
        Label3D label;
        float t, alpha = 0f;
        int tier;
        MeshInstance3D ring, beam;
        Color tint = new Color(1, 0.92f, 0.55f);
        const float BaseY = 0.62f;
        /// <summary>Tab segurado: mostra o nome de todos os itens no chão (WorldView).</summary>
        public static bool ShowAll;
        float lift, liftGoal;
        static readonly System.Collections.Generic.List<ItemView> all = new System.Collections.Generic.List<ItemView>();
        static ulong laidOut;

        public override void _EnterTree() => all.Add(this);
        public override void _ExitTree() => all.Remove(this);

        /// <summary>
        /// Os nomes não se encavalam: do mais perto da câmera para o mais longe, cada nome que bateria num já
        /// posto na tela sobe até ficar livre (uma vez por quadro, para todos os itens).
        /// </summary>
        static void Layout(Camera3D cam, Viewport vp)
        {
            var vs = vp.GetVisibleRect().Size;
            float tanH = Mathf.Tan(Mathf.DegToRad(cam.Fov * 0.5f));
            var placed = new System.Collections.Generic.List<Rect2>();
            var list = new System.Collections.Generic.List<(ItemView v, float d)>();
            foreach (var v in all) if (v.label != null && v.IsInsideTree() && (ShowAll || v.alpha > 0.01f)) list.Add((v, cam.GlobalPosition.DistanceTo(v.GlobalPosition)));
            list.Sort((a, b) => a.d.CompareTo(b.d));
            foreach (var (v, d) in list)
            {
                var anchor = v.GlobalPosition + Vector3.Up * BaseY;
                if (cam.IsPositionBehind(anchor) || d > 40) { v.liftGoal = 0; continue; }
                var sp = cam.UnprojectPosition(anchor);
                float w = v.label.Text.Length * 7.2f + 10, h = 17;
                var r = new Rect2(sp.X - w / 2, sp.Y - h / 2, w, h);
                float up = 0;
                for (int guard = 0; guard < 8; guard++)
                {
                    bool hit = false;
                    foreach (var q in placed) if (q.Intersects(r)) { float dy = r.End.Y - q.Position.Y + 1; r.Position -= new Vector2(0, dy); up += dy; hit = true; break; }
                    if (!hit) break;
                }
                placed.Add(r);
                float worldPerPx = d * 2 * tanH / Mathf.Max(1, vs.Y);
                v.liftGoal = up * worldPerPx;
            }
        }

        public void Setup(ItemDef it, string id = null, int count = 1)
        {
            tier = LaxeLore.Core.Rules.Rarity.Of(id ?? it?.Id).tier;
            if (it != null && it.Ground != "") Fx.Spawn(this, it.Ground, Vector3.Zero, null, 1f, false);
            still = new Node3D { Visible = false };
            AddChild(still);
            var tex = UiKit.ItemIcon(it);
            if (it?.Id == LaxeLore.Core.Data.GameDb.GoldId) { GoldPile(count); still.Visible = true; }
            else if (tex != null) still.AddChild(new Sprite3D { Texture = tex, PixelSize = 0.0075f, Billboard = BaseMaterial3D.BillboardModeEnum.FixedY, Position = new Vector3(0, 0.3f, 0), Shaded = false });
            else still.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.3f, 0.3f, 0.3f) }, Position = new Vector3(0, 0.2f, 0) });
            tint = tier > 0 ? UiKit.RarityColor(tier) : it != null && it.IsPotion ? new Color(0.85f, 1, 0.85f) : new Color(1, 0.92f, 0.55f);
            string name = it?.Name ?? "?";
            if (it?.Id == LaxeLore.Core.Data.GameDb.GoldId) name = $"{count} de ouro";
            else if (count > 1) name = $"{name} ×{count}";
            if (tier > 0) name = $"{name}  [{LaxeLore.Core.Rules.Rarity.Names[tier]}]";
            label = new Label3D
            {
                Text = name, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 34, Font = OrigView.NameFont,
                PixelSize = 0.00052f, FixedSize = true, OutlineSize = 8, Position = new Vector3(0, BaseY, 0), NoDepthTest = false,
                Modulate = new Color(tint, alpha), OutlineModulate = new Color(0, 0, 0, alpha * 0.9f), RenderPriority = 2, OutlineRenderPriority = 1,
            };
            AddChild(label);
            if (tier > 0) Glow();
        }

        static StandardMaterial3D coinMat;
        static CylinderMesh coinMesh;

        /// <summary>Montinho de moedas: mais moedas quanto mais ouro (de 3 a 16), empilhadas meio tortas.</summary>
        void GoldPile(int count)
        {
            coinMat ??= new StandardMaterial3D { AlbedoColor = new Color(1f, 0.78f, 0.25f), Metallic = 0.85f, Roughness = 0.3f, EmissionEnabled = true, Emission = new Color(0.35f, 0.24f, 0.05f) };
            coinMesh ??= new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.08f, Height = 0.018f, RadialSegments = 12, Rings = 1, Material = coinMat };
            int n = Mathf.Clamp(3 + (int)Mathf.Sqrt(count), 3, 16);
            var rng = new RandomNumberGenerator { Seed = (ulong)(count * 7919 + 13) };
            for (int i = 0; i < n; i++)
            {
                float r = 0.15f * Mathf.Sqrt(rng.Randf()), a = rng.Randf() * Mathf.Tau;
                float h = 0.008f + 0.012f * (n - i) / n * rng.Randf() * 3f;
                var coin = new MeshInstance3D { Mesh = coinMesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                coin.Position = new Vector3(Mathf.Cos(a) * r * (1 - i / (float)n * 0.6f), h + i * 0.006f, Mathf.Sin(a) * r * (1 - i / (float)n * 0.6f));
                coin.Rotation = new Vector3(rng.RandfRange(-0.35f, 0.35f), rng.Randf() * Mathf.Tau, rng.RandfRange(-0.35f, 0.35f));
                still.AddChild(coin);
            }
            still.AddChild(new OmniLight3D { LightColor = new Color(1f, 0.8f, 0.35f), LightEnergy = 0.35f, OmniRange = 1.2f, Position = new Vector3(0, 0.3f, 0), ShadowEnabled = false });
        }

        static readonly System.Collections.Generic.Dictionary<string, Texture2D> grad = new System.Collections.Generic.Dictionary<string, Texture2D>();
        static Texture2D Radial()
        {
            if (grad.TryGetValue("r", out var t)) return t;
            var g = new Gradient(); g.SetColor(0, new Color(1, 1, 1, 1)); g.SetColor(1, new Color(1, 1, 1, 0)); g.AddPoint(0.45f, new Color(1, 1, 1, 0.55f));
            return grad["r"] = new GradientTexture2D { Gradient = g, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0f), Width = 64, Height = 64 };
        }
        static Texture2D Vertical()
        {
            if (grad.TryGetValue("v", out var t)) return t;
            var g = new Gradient(); g.SetColor(0, new Color(1, 1, 1, 0)); g.SetColor(1, new Color(1, 1, 1, 0.9f)); g.AddPoint(0.75f, new Color(1, 1, 1, 0.5f));
            return grad["v"] = new GradientTexture2D { Gradient = g, FillFrom = new Vector2(0, 0), FillTo = new Vector2(0, 1), Width = 4, Height = 64 };
        }

        void Glow()
        {
            var add = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add, CullMode = BaseMaterial3D.CullModeEnum.Disabled, AlbedoTexture = Radial(),
                AlbedoColor = new Color(tint, 0.9f), DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            };
            float r = tier == 1 ? 0.55f : tier == 2 ? 0.7f : 0.9f;
            ring = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(r * 2, r * 2) }, Position = new Vector3(0, 0.04f, 0), MaterialOverride = add, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(ring);
            if (tier >= 2)
            {
                float h = tier == 2 ? 1.1f : 2.6f;
                var bm = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add, CullMode = BaseMaterial3D.CullModeEnum.Disabled, AlbedoTexture = Vertical(),
                    AlbedoColor = new Color(tint, tier == 2 ? 0.45f : 0.6f), DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
                };
                beam = new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = tier == 2 ? 0.12f : 0.2f, BottomRadius = tier == 2 ? 0.2f : 0.26f, Height = h, RadialSegments = 16, Rings = 1, CapTop = false, CapBottom = false },
                    Position = new Vector3(0, h * 0.5f, 0), MaterialOverride = bm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                AddChild(beam);
            }
            AddChild(new OmniLight3D { LightColor = tint, LightEnergy = tier == 3 ? 1.2f : 0.6f, OmniRange = tier == 3 ? 3.5f : 2.2f, Position = new Vector3(0, 0.5f, 0), ShadowEnabled = false });
            if (tier == 3)
            {
                var sp = new GpuParticles3D
                {
                    Amount = 18, Lifetime = 1.6f, Position = new Vector3(0, 0.2f, 0), LocalCoords = true,
                    ProcessMaterial = new ParticleProcessMaterial
                    {
                        EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingRadius = 0.45f, EmissionRingInnerRadius = 0.2f, EmissionRingHeight = 0.05f,
                        EmissionRingAxis = Vector3.Up, Direction = Vector3.Up, Spread = 12, InitialVelocityMin = 0.6f, InitialVelocityMax = 1.2f, Gravity = Vector3.Zero,
                        ScaleMin = 0.5f, ScaleMax = 1f,
                    },
                    DrawPass1 = new QuadMesh
                    {
                        Size = new Vector2(0.07f, 0.07f),
                        Material = new StandardMaterial3D
                        {
                            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, AlbedoTexture = Radial(), AlbedoColor = new Color(1f, 0.85f, 0.4f, 1f),
                        },
                    },
                };
                AddChild(sp);
            }
        }

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            t += dt;
            if (!still.Visible && t > 0.55f) still.Visible = true;   // aparece quando a queda termina
            // nome: meio apagado; aceso com o mouse perto (na tela)
            var cam = GetViewport()?.GetCamera3D();
            if (cam != null && laidOut != Engine.GetProcessFrames()) { laidOut = Engine.GetProcessFrames(); Layout(cam, GetViewport()); }
            lift = Mathf.Lerp(lift, liftGoal, Mathf.Min(1, dt * 10));
            if (label != null) label.Position = new Vector3(0, BaseY + lift, 0);
            bool hover = false;
            if (cam != null && label != null)
            {
                var p = GlobalPosition + Vector3.Up * 0.3f;
                var lp = GlobalPosition + Vector3.Up * (BaseY + lift);
                var m = GetViewport().GetMousePosition();
                if (!cam.IsPositionBehind(p))
                    hover = cam.UnprojectPosition(p).DistanceTo(m) < 34f
                         || (Mathf.Abs(cam.UnprojectPosition(lp).Y - m.Y) < 10 && Mathf.Abs(cam.UnprojectPosition(lp).X - m.X) < label.Text.Length * 3.6f + 6);
            }
            // PROJETO: o nome só aparece com o mouse em cima do item ou com Tab segurado
            float want = hover || ShowAll ? 1f : 0f;
            alpha = Mathf.MoveToward(alpha, want, dt * 6f);
            if (label != null) label.Visible = alpha > 0.01f;
            if (label != null) { label.Modulate = new Color(tint, alpha); label.OutlineModulate = new Color(0, 0, 0, alpha * 0.9f); }
            if (ring != null) { float k = 0.75f + 0.25f * Mathf.Sin(t * 2.4f); ring.Scale = new Vector3(k, 1, k); }
            if (beam != null && beam.MaterialOverride is StandardMaterial3D bm) bm.AlbedoColor = new Color(tint, (tier == 2 ? 0.35f : 0.5f) + 0.15f * Mathf.Sin(t * 1.7f));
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
                Text = n.Def.Name, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Font = OrigView.NameFont, FontSize = 30, PixelSize = 0.006f, OutlineSize = 6,
                Position = new Vector3(0, 1.0f, 0), Modulate = new Color(0.7f, 1f, 0.6f), VisibilityRangeEnd = 12f,
            });
        }
    }
}
