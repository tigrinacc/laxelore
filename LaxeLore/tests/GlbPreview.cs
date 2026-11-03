using System.Linq;
using Godot;

namespace LaxeLore.Tests
{
    /// <summary>Mostra lado a lado arquivos .glb soltos (fora do projeto, sem importar), para revisar modelos do
    /// cliente que ainda não viraram item. Args: caminhos dos .glb. screenshots/glb_preview.png</summary>
    public partial class GlbPreview : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var a = OS.GetCmdlineUserArgs();
            var root = new Node3D(); Root.AddChild(root);
            root.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 30, 0), LightEnergy = 1.0f });
            root.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.16f, 0.16f, 0.18f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.7f, 0.7f, 0.7f) } });
            float x = 0, maxH = 0;
            for (int i = 0; i < a.Length; i++)
            {
                var doc = new GltfDocument(); var st = new GltfState();
                if (doc.AppendFromFile(a[i], st) != Error.Ok) { GD.Print("falhou ", a[i]); continue; }
                var n = doc.GenerateScene(st) as Node3D;
                var holder = new Node3D(); holder.AddChild(n); root.AddChild(holder);
                var meshes = n.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().ToList();
                foreach (var ap in n.FindChildren("*", "AnimationPlayer", true, false).OfType<AnimationPlayer>())
                    if (ap.GetAnimationList().Length > 0) ap.Play(ap.GetAnimationList()[0]);
                var bb = new Aabb();
                bool first = true;
                foreach (var m in meshes) { var b = m.GlobalTransform * m.GetAabb(); if (first) { bb = b; first = false; } else bb = bb.Merge(b); }
                // deita a arma na vertical, maior eixo para cima
                float s = 1.6f / Mathf.Max(0.01f, Mathf.Max(bb.Size.X, Mathf.Max(bb.Size.Y, bb.Size.Z)));
                if (bb.Size.Z > bb.Size.Y && bb.Size.Z > bb.Size.X) holder.RotationDegrees = new Vector3(-90, 0, 0);
                else if (bb.Size.X > bb.Size.Y) holder.RotationDegrees = new Vector3(0, 0, 90);
                holder.Scale = Vector3.One * s;
                await ToSignal(this, SceneTree.SignalName.ProcessFrame);
                var b2 = new Aabb(); first = true;
                foreach (var m in meshes) { var b = m.GlobalTransform * m.GetAabb(); if (first) { b2 = b; first = false; } else b2 = b2.Merge(b); }
                holder.Position = new Vector3(x - b2.Position.X, -b2.Position.Y, -b2.GetCenter().Z);
                x += b2.Size.X + 0.35f;
                maxH = Mathf.Max(maxH, b2.Size.Y);
                root.AddChild(new Label3D { Text = a[i].GetFile().GetBaseName(), FontSize = 32, PixelSize = 0.004f, Modulate = Colors.White, Position = new Vector3(x - 0.35f - b2.Size.X / 2, -0.15f, 0.3f) });
            }
            var cam = new Camera3D { Current = true, Projection = Camera3D.ProjectionType.Orthogonal, Size = Mathf.Max(maxH + 0.6f, x * 9 / 16f + 0.3f) };
            root.AddChild(cam);
            cam.Position = new Vector3(x / 2, maxH / 2 - 0.05f, 6);
            for (int i = 0; i < 40; i++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng("res://screenshots/glb_preview.png");
            Quit();
        }
    }
}
