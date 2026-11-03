using System.Linq;
using Godot;

namespace LaxeLore.Tests
{
    /// <summary>Renderiza o modelo de um item (res://assets/items/&lt;modelo&gt;.glb) na diagonal, fundo transparente,
    /// para virar ícone (LaxeLore_Toolkit/tools/add_unused_weapons.py põe a moldura).
    /// Args: modelo, ângulo (graus), zoom (1 = peça inteira), deslocamento ao longo da peça (-0.5..0.5), giro (graus).
    /// screenshots/icon_&lt;modelo&gt;.png (256x256)</summary>
    public partial class IconRender : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var a = OS.GetCmdlineUserArgs();
            string model = a[0];
            float ang = a.Length > 1 ? float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture) : 45;
            float zoom = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 1;
            float shift = a.Length > 3 ? float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) : 0;
            float yaw = a.Length > 4 ? float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture) : 20;
            Root.TransparentBg = true;
            var root = new Node3D(); Root.AddChild(root);
            root.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-40, 35, 0), LightEnergy = 1.25f });
            root.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-10, -140, 0), LightEnergy = 0.45f });
            root.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.ClearColor, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.55f, 0.55f, 0.55f) } });
            var n = ModelKit.LoadUnrooted($"res://assets/items/{model}.glb");
            var holder = new Node3D(); var inner = new Node3D(); holder.AddChild(inner); inner.AddChild(n); root.AddChild(holder);
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var meshes = n.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().ToList();
            Aabb Box() { var bb = new Aabb(); bool f = true; foreach (var m in meshes) { var b = m.GlobalTransform * m.GetAabb(); if (f) { bb = b; f = false; } else bb = bb.Merge(b); } return bb; }
            var b0 = Box();
            // maior eixo vira o Y; depois gira na diagonal
            if (b0.Size.Z > b0.Size.Y && b0.Size.Z > b0.Size.X) inner.RotationDegrees = new Vector3(-90, 0, 0);
            else if (b0.Size.X > b0.Size.Y) inner.RotationDegrees = new Vector3(0, 0, 90);
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var b1 = Box();
            inner.Position = -b1.GetCenter() - new Vector3(0, b1.Size.Y * shift, 0);
            holder.RotationDegrees = new Vector3(0, yaw, -ang);
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var b2 = Box();
            float size = Mathf.Max(b2.Size.X, b2.Size.Y) / zoom * 1.05f;
            var cam = new Camera3D { Current = true, Projection = Camera3D.ProjectionType.Orthogonal, Size = size };
            root.AddChild(cam);
            cam.Position = new Vector3(0, 0, 10);
            DisplayServer.WindowSetSize(new Vector2I(256, 256)); Root.Size = new Vector2I(256, 256);
            for (int i = 0; i < 20; i++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/icon_{model}.png");
            Quit();
        }
    }
}
