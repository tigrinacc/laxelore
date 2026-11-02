using System.Collections.Generic;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;

namespace LaxeLore
{
    /// <summary>
    /// Cenário 3D original da seleção e da criação de personagem (resource/Object/map/Intro):
    /// Intro_MAP (acampamento), Intro_ground, Intro_sky, Intro_Pos (5 posições de seleção
    /// "Dummy_ch_select01..05" e "Dummy_ch_new") e Intro_Camera (câmera "font01_Camera01").
    /// </summary>
    public partial class IntroStage : Node3D
    {
        public Camera3D Cam;
        public readonly List<Transform3D> SelectSlots = new List<Transform3D>();
        public Transform3D NewSlot = Transform3D.Identity;
        Transform3D selectCam, createCam;
        Transform3D camFrom, camTo;
        float camT = 1;

        public override void _Ready()
        {
            foreach (var n in new[] { "Intro_MAP", "Intro_ground", "Intro_sky", "Intro_Pos", "Intro_Camera" })
            {
                var s = ModelKit.Instance($"res://assets/intro/{n}.glb");
                if (s == null) continue;
                s.Name = n;
                AddChild(s);
                ModelKit.FixMaterials(s);
                foreach (var l in s.FindChildren("*", "Light3D", true, false)) ((Light3D)l).Visible = false;
                if (n == "Intro_Pos")
                    foreach (var mi in s.FindChildren("*", "MeshInstance3D", true, false)) ((MeshInstance3D)mi).Visible = false;
            }
            // luz e névoa do Intro.cfg ([FOG] cor 0.30 0.63 0.85)
            AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-48, 28, 0), LightEnergy = 1.0f, ShadowEnabled = false });
            AddChild(new WorldEnvironment
            {
                Environment = new Godot.Environment
                {
                    BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.3f, 0.63f, 0.85f),
                    AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.52f, 0.52f, 0.56f),
                    TonemapMode = Godot.Environment.ToneMapper.Linear,
                    // névoa bem mais fraca e mais escura que a do Intro.cfg: a tela de escolha ficava esbranquiçada (PROJETO)
                    FogEnabled = true, FogLightColor = new Color(0.2f, 0.42f, 0.6f), FogDensity = 0.0015f, FogSkyAffect = 0,
                },
            });
            Cam = new Camera3D { Fov = 42, Near = 0.1f, Far = 2000, Current = true };
            AddChild(Cam);
            for (int i = 1; i <= 5; i++)
                if (FindChild($"Dummy_ch_select0{i}", true, false) is Node3D d) SelectSlots.Add(Flat(d.GlobalTransform));
            if (FindChild("Dummy_ch_new", true, false) is Node3D nw) NewSlot = Flat(nw.GlobalTransform);
            if (FindChild("font01_Camera01", true, false) is Node3D c) selectCam = c.GlobalTransform.Orthonormalized();
            else if (SelectSlots.Count > 0) selectCam = Transform3D.Identity.LookingAt(SelectSlots[0].Origin, Vector3.Up).Translated(SelectSlots[0].Origin + new Vector3(8, 3, 8));
            selectCam = FitSelect(selectCam);
            // a criação não tem câmera no arquivo: fica de frente para o personagem
            var front = NewSlot.Basis.Z.Normalized();
            var eye = NewSlot.Origin + front * 4.3f + Vector3.Up * 1.25f;
            createCam = Transform3D.Identity.Translated(eye).LookingAt(NewSlot.Origin + Vector3.Up * 0.95f, Vector3.Up);
            Cam.GlobalTransform = selectCam;
        }

        /// <summary>
        /// A câmera do arquivo mostra o cenário de longe: aproxima na mesma direção até os 5 lugares de personagem
        /// (dos pés à cabeça) ocuparem a tela com uma margem, mirando no centro deles.
        /// </summary>
        Transform3D FitSelect(Transform3D cam)
        {
            if (SelectSlots.Count == 0) return cam;
            var pts = new List<Vector3>();
            foreach (var t in SelectSlots) { pts.Add(t.Origin); pts.Add(t.Origin + Vector3.Up * 1.9f); }
            var center = Vector3.Zero;
            foreach (var p in pts) center += p;
            center /= pts.Count;
            var dir = (cam.Origin - center).Normalized();
            float aspect = 16f / 10f;
            var vs = GetViewport()?.GetVisibleRect().Size ?? Vector2.Zero;
            if (vs.Y > 0) aspect = vs.X / vs.Y;
            float tanV = Mathf.Tan(Mathf.DegToRad(Cam.Fov * 0.5f)), tanH = tanV * aspect;
            float best = (cam.Origin - center).Length();
            for (float d = best; d > 2f; d -= 0.1f)
            {
                var t = Transform3D.Identity.Translated(center + dir * d).LookingAt(center, Vector3.Up);
                var inv = t.AffineInverse();
                bool fits = true;
                foreach (var p in pts)
                {
                    var q = inv * p;
                    if (q.Z > -0.5f || Mathf.Abs(q.X / -q.Z) > tanH * 0.86f || Mathf.Abs(q.Y / -q.Z) > tanV * 0.8f) { fits = false; break; }
                }
                if (!fits) break;
                best = d;
            }
            return Transform3D.Identity.Translated(center + dir * best).LookingAt(center + Vector3.Up * 0.1f, Vector3.Up);
        }

        /// <summary>Tira escala e inclinação: fica só a posição e o giro em torno do eixo vertical.</summary>
        static Transform3D Flat(Transform3D t)
        {
            var z = t.Basis.Z;
            z.Y = 0;
            float yaw = z.LengthSquared() > 1e-6f ? Mathf.Atan2(z.X, z.Z) : 0;
            return new Transform3D(new Basis(Vector3.Up, yaw), t.Origin);
        }

        public void ToSelect(bool instant = false) => MoveCam(selectCam, instant);
        public void ToCreate(bool instant = false) => MoveCam(createCam, instant);

        void MoveCam(Transform3D to, bool instant)
        {
            camFrom = Cam.GlobalTransform;
            camTo = to;
            camT = instant ? 1 : 0;
            if (instant) Cam.GlobalTransform = to;
        }

        public override void _Process(double delta)
        {
            if (camT >= 1) return;
            camT = Mathf.Min(1, camT + (float)delta / 1.2f);
            float k = Mathf.SmoothStep(0, 1, camT);
            Cam.GlobalTransform = camFrom.InterpolateWith(camTo, k);
        }

        /// <summary>Posição na tela de um ponto 3D (para clicar nos personagens).</summary>
        public Vector2? Screen(Vector3 p) => Cam.IsPositionBehind(p) ? null : Cam.UnprojectPosition(p);

        /// <summary>Lugar de um personagem virado para a câmera (de seleção ou de criação).</summary>
        public Transform3D Facing(Transform3D slot, bool create)
        {
            var cam = create ? createCam.Origin : selectCam.Origin;
            float yaw = Mathf.Atan2(cam.X - slot.Origin.X, cam.Z - slot.Origin.Z);
            return new Transform3D(new Basis(Vector3.Up, yaw), slot.Origin);
        }

        public static string IdleOf(GameDb db, Character c)
        {
            if (db.Stances.TryGetValue(c.StanceId(db), out var s) && db.AnimLength(c.Gender, s.Idle, -1) > 0) return s.Idle;
            return "81100012";
        }
    }
}
