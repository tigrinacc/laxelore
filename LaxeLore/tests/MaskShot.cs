using System.Linq;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Máscaras do Blade Runner: um personagem por rosto (estilo da máscara), de frente e de lado.
    /// Args: gênero. screenshots/mascaras_{gênero}.png</summary>
    public partial class MaskShot : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var a = OS.GetCmdlineUserArgs();
            string gender = a.Length > 0 ? a[0] : "man";
            var db = Game.I.Db;
            var g = db.Genders[gender];
            var root = new Node3D(); Root.AddChild(root);
            root.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-30, 25, 0), LightEnergy = 0.9f });
            root.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.85f, 0.85f, 0.88f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.75f, 0.75f, 0.75f) } });
            int n = System.Math.Min(5, g.Faces.Count);
            for (int k = 0; k < n * 2; k++)
            {
                int f = k % n;
                var c = Character.Create(db, "M", gender, 3, g.Faces[f], g.Hairs[0]);
                var cv = new CharacterView(); root.AddChild(cv); cv.Build(db, c);
                cv.Position = new Vector3(f * 0.5f, k < n ? 0 : -0.36f, 0);
                if (k >= n) cv.RotationDegrees = new Vector3(0, 70, 0);
                cv.Ap?.Play("81100012");
            }
            var cam = new Camera3D { Current = true, Projection = Camera3D.ProjectionType.Orthogonal, Size = 1.0f, KeepAspect = Camera3D.KeepAspectEnum.Height };
            root.AddChild(cam);
            cam.Position = new Vector3((n - 1) * 0.25f, 1.25f, 3);
            for (int i = 0; i < 30; i++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/mascaras_{gender}.png");
            Quit();
        }
    }
}
