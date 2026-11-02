using System.Collections.Generic;
using Godot;
using CoreJson = LaxeLore.Core.Data.Json;
using J = LaxeLore.Core.Data.J;

namespace LaxeLore
{
    /// <summary>Preferências da câmera (salvas em user://settings.json, só no cliente).</summary>
    public sealed class CameraSettings
    {
        public float Distance = 9f, Pitch = -32f, Fov = 55f, Sensitivity = 1f, Height = 1.3f, Smooth = 12f;
        public bool InvertY, FollowBehind = true;
        /// <summary>false = iluminação original (lightmap do mapa + sombra redonda), true = sombras em tempo real.</summary>
        public bool DynamicLight;
        const string Path = "user://settings.json";

        public static CameraSettings Load()
        {
            var s = new CameraSettings();
            if (!FileAccess.FileExists(Path)) return s;
            try
            {
                var o = CoreJson.Parse(FileAccess.GetFileAsString(Path));
                var c = J.Obj(o, "camera");
                if (c == null) return s;
                s.Distance = (float)J.Num(c, "distance", s.Distance);
                s.Pitch = (float)J.Num(c, "pitch", s.Pitch);
                s.Fov = (float)J.Num(c, "fov", s.Fov);
                s.Sensitivity = (float)J.Num(c, "sensitivity", s.Sensitivity);
                s.Height = (float)J.Num(c, "height", s.Height);
                s.Smooth = (float)J.Num(c, "smooth", s.Smooth);
                s.InvertY = J.Bool(c, "invert_y", s.InvertY);
                s.FollowBehind = J.Bool(c, "follow_behind", s.FollowBehind);
                s.DynamicLight = J.Bool(c, "dynamic_light", s.DynamicLight);
            }
            catch { }
            return s;
        }

        public void Save()
        {
            GraphicsSettings.WriteSection("camera", new Dictionary<string, object>
            {
                ["distance"] = Distance, ["pitch"] = Pitch, ["fov"] = Fov, ["sensitivity"] = Sensitivity,
                ["height"] = Height, ["smooth"] = Smooth, ["invert_y"] = InvertY, ["follow_behind"] = FollowBehind, ["dynamic_light"] = DynamicLight,
            });
        }
    }

    /// <summary>
    /// Câmera em órbita estilo Priston Tale, ajustável:
    ///  botão direito/do meio arrastando = girar · roda = zoom · Q/E = girar · PageUp/PageDown = altura
    ///  Home = voltar ao padrão · V = liga/desliga "seguir atrás" (gira sozinha quando anda com WASD).
    /// </summary>
    public partial class CameraRig : Node3D
    {
        public Node3D Target;
        public Camera3D Cam;
        public CameraSettings S = CameraSettings.Load();
        public float Yaw = Mathf.DegToRad(200), Pitch, Dist;
        /// <summary>Quando o jogador está andando no teclado para a frente, a câmera se alinha atrás dele.</summary>
        public bool PlayerWalkingForward;
        bool drag;
        float curDist;

        public override void _Ready()
        {
            Cam = new Camera3D { Fov = S.Fov, Near = 0.25f, Far = 1500, Current = true };
            AddChild(Cam);
            ResetView();
        }

        public void ResetView()
        {
            Pitch = Mathf.DegToRad(S.Pitch);
            Dist = curDist = S.Distance;
            Cam.Fov = S.Fov;
        }

        public void ApplySettings()
        {
            Cam.Fov = S.Fov;
            S.Save();
        }

        /// <summary>Direção "para frente" da câmera no chão (para o WASD).</summary>
        public Vector2 Forward2D() => new Vector2(-Mathf.Sin(Yaw), -Mathf.Cos(Yaw));

        public override void _UnhandledInput(InputEvent e)
        {
            if (e is InputEventMouseButton mb)
            {
                if (mb.ButtonIndex == MouseButton.Right || mb.ButtonIndex == MouseButton.Middle) drag = mb.Pressed;
                else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp) Dist = Mathf.Max(2.5f, Dist * 0.9f);
                else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown) Dist = Mathf.Min(40, Dist * 1.1f);
            }
            else if (e is InputEventMouseMotion mm && drag)
            {
                Yaw -= mm.Relative.X * 0.006f * S.Sensitivity;
                float dy = mm.Relative.Y * 0.004f * S.Sensitivity * (S.InvertY ? -1 : 1);
                Pitch = Mathf.Clamp(Pitch - dy, Mathf.DegToRad(-80), Mathf.DegToRad(-3));
            }
            else if (e is InputEventKey k && k.Pressed && !k.Echo)
            {
                if (k.Keycode == Key.Home) ResetView();
                else if (k.Keycode == Key.V)
                {
                    S.FollowBehind = !S.FollowBehind;
                    S.Save();
                }
            }
        }

        /// <summary>Modo NPC (conversa): a câmera vai para a frente do NPC e enquadra o rosto, como no original.</summary>
        public (Vector3 eye, Vector3 look)? CloseUp;
        Vector3 closeLook;

        public override void _Process(double delta)
        {
            if (Target == null) return;
            float dt = (float)delta;
            if (CloseUp is (Vector3 eye, Vector3 look))
            {
                float k = 1 - Mathf.Exp(-dt * 5f);
                if (Cam.GlobalPosition.DistanceTo(eye) > 8) { Cam.GlobalPosition = eye; closeLook = look; }
                Cam.GlobalPosition = Cam.GlobalPosition.Lerp(eye, k);
                closeLook = closeLook.Lerp(look, k);
                Cam.LookAt(closeLook, Vector3.Up);
                return;
            }
            closeLook = Target.GlobalPosition + new Vector3(0, S.Height, 0);
            // teclas de câmera (contínuas)
            bool typing = GetViewport().GuiGetFocusOwner() is LineEdit;
            float rot = typing ? 0 : (Input.IsKeyPressed(Key.Q) ? 1 : 0) - (Input.IsKeyPressed(Key.E) ? 1 : 0);
            Yaw += rot * 2.2f * dt * S.Sensitivity;
            float tilt = typing ? 0 : (Input.IsKeyPressed(Key.Pageup) ? 1 : 0) - (Input.IsKeyPressed(Key.Pagedown) ? 1 : 0);
            Pitch = Mathf.Clamp(Pitch - tilt * 1.2f * dt, Mathf.DegToRad(-80), Mathf.DegToRad(-3));
            // seguir atrás: gira suavemente para as costas do personagem enquanto ele anda para a frente
            if (S.FollowBehind && PlayerWalkingForward && !drag && rot == 0)
            {
                float want = Target.Rotation.Y + Mathf.Pi;
                Yaw = Mathf.LerpAngle(Yaw, want, Mathf.Min(1, dt * 2.5f));
            }
            curDist = Mathf.Lerp(curDist, Dist, Mathf.Min(1, dt * S.Smooth));
            var focus = Target.GlobalPosition + new Vector3(0, S.Height, 0);
            var off = new Vector3(0, 0, curDist).Rotated(Vector3.Right, Pitch).Rotated(Vector3.Up, Yaw);
            GlobalPosition = focus;
            var want3 = focus + off;
            Cam.GlobalPosition = Cam.GlobalPosition.DistanceTo(want3) > 6 ? want3 : Cam.GlobalPosition.Lerp(want3, Mathf.Min(1, dt * S.Smooth));
            Cam.LookAt(focus, Vector3.Up);
        }
    }

    /// <summary>Céus originais do mapa (dia, entardecer, noite), presos na câmera.</summary>
    public partial class SkyDome : Node3D
    {
        readonly List<Node3D> skies = new List<Node3D>();

        public void LoadSkies(IEnumerable<string> ids)
        {
            foreach (var id in ids)
            {
                var s = ModelKit.Instance($"res://assets/sky/{id}.glb");
                if (s == null) continue;
                s.Scale *= 8f;
                foreach (var n in s.FindChildren("*", "MeshInstance3D", true, false))
                {
                    var mi = (MeshInstance3D)n;
                    mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                    if (mi.Mesh == null) continue;
                    for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                        if (mi.Mesh.SurfaceGetMaterial(i) is StandardMaterial3D m)
                        {
                            m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
                            m.DisableFog = true;
                            m.VertexColorUseAsAlbedo = false;
                            m.RenderPriority = -10;
                        }
                }
                foreach (var l in s.FindChildren("*", "Light3D", true, false)) l.QueueFree();
                AddChild(s);
                skies.Add(s);
            }
            SetPhase(0);
        }

        public void SetPhase(int p) => SetBlend(p, p, 0);

        /// <summary>Cor multiplicada no céu (PROJETO: vermelho nos mapas de grind final).</summary>
        public Color Tint = Colors.White;

        readonly Dictionary<Node3D, List<StandardMaterial3D>> mats = new Dictionary<Node3D, List<StandardMaterial3D>>();
        readonly Dictionary<StandardMaterial3D, BaseMaterial3D.TransparencyEnum> orig = new Dictionary<StandardMaterial3D, BaseMaterial3D.TransparencyEnum>();

        /// <summary>Céu a por baixo e céu b por cima com opacidade t (passagem suave do dia para a noite).</summary>
        public void SetBlend(int a, int b, float t)
        {
            if (skies.Count == 0) return;
            a = Mathf.Min(a, skies.Count - 1); b = Mathf.Min(b, skies.Count - 1);
            for (int i = 0; i < skies.Count; i++)
            {
                bool under = i == a, over = i == b && b != a && t > 0.01f;
                skies[i].Visible = under || over;
                float alpha = over ? t : 1f;
                if (!mats.TryGetValue(skies[i], out var ms))
                {
                    ms = new List<StandardMaterial3D>();
                    foreach (var n in skies[i].FindChildren("*", "MeshInstance3D", true, false))
                    {
                        var mi = (MeshInstance3D)n;
                        if (mi.Mesh == null) continue;
                        for (int k = 0; k < mi.Mesh.GetSurfaceCount(); k++)
                            if (mi.Mesh.SurfaceGetMaterial(k) is StandardMaterial3D m) ms.Add(m);
                    }
                    mats[skies[i]] = ms;
                }
                foreach (var m in ms)
                {
                    if (!orig.ContainsKey(m)) orig[m] = m.Transparency;
                    m.Transparency = alpha < 0.999f ? BaseMaterial3D.TransparencyEnum.Alpha : orig[m];
                    m.RenderPriority = over ? -9 : -10;
                    m.AlbedoColor = new Color(Tint.R, Tint.G, Tint.B, alpha);
                }
            }
        }

        public override void _Process(double delta)
        {
            var cam = GetViewport().GetCamera3D();
            if (cam != null) GlobalPosition = cam.GlobalPosition;
        }
    }
}
