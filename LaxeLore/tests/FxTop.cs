using System.Linq;
using System.Threading.Tasks;
using Godot;
namespace LaxeLore.Tests
{
    /// <summary>Diagnóstico: efeito sozinho visto de cima e de lado (eixos: +X vermelho, +Z azul), vários quadros. -s tests/FxTop.cs -- id [id...]</summary>
    public partial class FxTop : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            var scene = new Node3D(); Root.AddChild(scene);
            scene.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.1f, 0.1f, 0.12f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White } });
            void Bar(Vector3 dir, Color c)
            {
                var m = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.05f, 0.05f, 0.05f) + dir.Abs() * 3 } };
                m.MaterialOverride = new StandardMaterial3D { AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
                m.Position = dir * 1.5f; scene.AddChild(m);
            }
            Bar(Vector3.Right, Colors.Red); Bar(Vector3.Back, Colors.Blue); Bar(Vector3.Up, Colors.Green);
            var top = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 8 };
            scene.AddChild(top); top.Position = new Vector3(0, 30, 0); top.RotationDegrees = new Vector3(-90, 0, 0);
            var side = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 8 };
            scene.AddChild(side); side.Position = new Vector3(30, 2.5f, 0); side.RotationDegrees = new Vector3(0, 90, 0);
            foreach (var id in OS.GetCmdlineUserArgs())
            {
                foreach (var (cam, nm) in new[] { (top, "top"), (side, "side") })
                {
                    cam.Current = true;
                    var e = Fx.Spawn(scene, id, Vector3.Zero);
                    if (e == null) { GD.Print("sem efeito ", id); break; }
                    for (int f = 0; f < 6; f++)
                    {
                        await Wait(0.18f);
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/fx_{id}_{nm}_{f}.png");
                    }
                    if (IsInstanceValid(e)) e.QueueFree();
                    await Wait(0.2f);
                }
            }
            Quit();
        }
    }
}
