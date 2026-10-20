using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Folha: homem e mulher, sem armadura e com Training Suit (confere as partes por gênero).</summary>
    public partial class PartsSheet : SceneTree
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
            int i = 0;
            foreach (var g in new[] { "man", "woman" })
                foreach (bool armor in new[] { false, true })
                {
                    var c = Character.Create(db, "x", g, 1, db.Genders[g].Faces[0], db.Genders[g].Hairs[0]);
                    c.Equip.Clear();
                    if (armor) { c.Equip["body"] = "31104"; c.Equip["arms"] = "31204"; c.Equip["feet"] = "31304"; }
                    var v = new CharacterView();
                    scene.AddChild(v);
                    v.Position = new Vector3(i * 1.1f - 1.65f, 0, 0);
                    v.Build(db, c);
                    v.Sync("81100012", 1, true, 1);
                    i++;
                }
            var cam = new Camera3D { Fov = 40 };
            scene.AddChild(cam);
            cam.Position = new Vector3(0, 1.0f, 5.2f);
            cam.LookAt(new Vector3(0, 0.9f, 0));
            for (int k = 0; k < 10; k++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng("res://screenshots/partes_generos.png");
            Quit();
        }
    }
}
