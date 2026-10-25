using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>As 8 classes (mulher) com equipamento full: confere saias, mantos e robes (ossos renomeados).</summary>
    public partial class PartsFull : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var db = Game.I.Db;
            var scene = new Node3D();
            Root.AddChild(scene);
            scene.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-30, 25, 0) });
            scene.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.2f, 0.22f, 0.26f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.6f, 0.6f, 0.6f) } });
            for (int cid = 1; cid <= 8; cid++)
            {
                var g = db.Genders["woman"];
                var c = Character.Create(db, "x", "woman", cid, g.Faces[0], g.Hairs[0]);
                FullCharacter.Apply(db, c);
                var v = new CharacterView();
                scene.AddChild(v);
                v.Position = new Vector3(cid * 1.0f - 4.5f, 0, 0);
                v.Build(db, c);
                v.Sync(IntroStage.IdleOf(db, c), 1, true, 1);
            }
            var cam = new Camera3D { Fov = 40 };
            scene.AddChild(cam);
            cam.Position = new Vector3(0, 1.0f, 8.5f);
            cam.LookAt(new Vector3(0, 0.9f, 0));
            for (int k = 0; k < 12; k++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng("res://screenshots/partes_full_mulher.png");
            Quit();
        }
    }
}
