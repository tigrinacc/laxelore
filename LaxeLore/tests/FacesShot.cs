using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Os 10 rostos de cada gênero (cliente 2008) lado a lado: screenshots/rostos_man.png e rostos_woman.png.</summary>
    public partial class FacesShot : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            for (int i = 0; i < 3; i++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var db = Game.I.Db;
            foreach (var g in new[] { "man", "woman" })
            {
                var scene = new Node3D();
                Root.AddChild(scene);
                scene.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.18f, 0.2f, 0.24f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.8f, 0.8f, 0.8f) } });
                scene.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-20, 10, 0) });
                var gd = db.Genders[g];
                for (int k = 0; k < gd.Faces.Count; k++)
                {
                    var c = Character.Create(db, "R", g, g == "man" ? 1 : 4, gd.Faces[k], gd.Hairs[k % gd.Hairs.Count]);
                    var v = new CharacterView();
                    scene.AddChild(v);
                    v.Build(db, c);
                    v.Position = new Vector3((k % 5) * 0.55f - 1.1f, k < 5 ? 0.45f : -0.25f, 0);
                    v.Sync("81100012", 1, true, 1);
                }
                var cam = new Camera3D { Fov = 30 };
                scene.AddChild(cam);
                cam.Position = new Vector3(0, 1.62f, 3.2f);
                cam.LookAt(new Vector3(0, 1.4f, 0));
                for (int i = 0; i < 15; i++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/rostos_{g}.png");
                scene.QueueFree();
                await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            }
            Quit();
        }
    }
}
