using System.Linq;
using Godot;

namespace LaxeLore.Tests
{
    /// <summary>Todos os NPCs lado a lado num chão plano: godot -s tests/NpcSheet.cs</summary>
    public partial class NpcSheet : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var db = Game.I.Db;
            var scene = new Node3D();
            Root.AddChild(scene);
            scene.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 30, 0), ShadowEnabled = true });
            scene.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.3f, 0.34f, 0.4f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.6f, 0.6f, 0.6f) } });
            var floor = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(40, 20) } };
            scene.AddChild(floor);
            var npcs = db.Npcs.Values.Where(n => !string.IsNullOrEmpty(n.Model)).OrderBy(n => n.Id).ToList();
            int i = 0;
            foreach (var n in npcs)
            {
                var v = new ActorView();
                scene.AddChild(v);
                v.Position = new Vector3((i % 11) * 1.8f - 9f, 0, -(i / 11) * 2.5f);
                v.Load($"res://assets/npcs/{n.Model}.glb", 1f, n.Ground);
                if (n.Animations.Count > 0) v.Sync(n.Animations[0], 1, true, 1);
                GD.Print($"{n.Id} {n.Name} model={(v.Model != null)} h={v.Height:0.00} ground={n.Ground} anims={n.Animations.Count}");
                i++;
            }
            var cam = new Camera3D { Fov = 50 };
            scene.AddChild(cam);
            cam.Position = new Vector3(0, 4, 9);
            cam.LookAt(new Vector3(0, 0.8f, -2.5f));
            for (int k = 0; k < 15; k++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng("res://screenshots/npcs.png");
            Quit();
        }
    }
}
