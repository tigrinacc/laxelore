using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Tira de quadros de animações do personagem: -s tests/AnimStrip.cs -- 81164004 81170006 ...
    /// Saída: screenshots/anim_&lt;clip&gt;_&lt;n&gt;.png (8 quadros ao longo do clipe).</summary>
    public partial class AnimStrip : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async Task Draw() { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); }
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var db = Game.I.Db;
            var g = db.Genders["man"];
            var c = Character.Create(db, "Anim", "man", 1, g.Faces[0], g.Hairs[0]);
            var root = new Node3D(); Root.AddChild(root);
            root.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-40, 30, 0) });
            root.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.25f, 0.3f, 0.35f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.6f, 0.6f, 0.6f) } });
            var cam = new Camera3D { Position = System.Environment.GetEnvironmentVariable("ANIM_FRONT") == "1" ? new Vector3(0, 1.5f, 4.6f) : new Vector3(2.6f, 1.1f, 1.2f), Current = true, Fov = 40 };
            root.AddChild(cam); cam.LookAt(new Vector3(0, 1.15f, 0));
            var cv = new CharacterView(); root.AddChild(cv); cv.Build(db, c);
            for (int i = 0; i < 5; i++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            foreach (var clip in OS.GetCmdlineUserArgs())
            {
                if (clip.StartsWith("jump"))
                {
                    // pose de pulo por cima da animação parada (jump) ou da corrida (jumprun)
                    string baseClip = clip == "jumprun" ? "81100028" : "81100012";
                    cv.Ap.Play(baseClip);
                    for (int f = 0; f < 8; f++)
                    {
                        cv.Jump.Progress = f / 7f;
                        cv.Jump.Moving = clip == "jumprun";
                        cv.Position = new Vector3(0, 0.6f * 4 * (f / 7f) * (1 - f / 7f), 0);
                        await Draw(); await Draw();
                        Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/anim_{clip}_{f}.png");
                    }
                    cv.Jump.Progress = -1; cv.Position = Vector3.Zero;
                    GD.Print(clip);
                    continue;
                }
                if (!cv.Ap.HasAnimation(clip)) { GD.Print("sem ", clip); continue; }
                cv.Ap.Play(clip); cv.Ap.Pause();
                float len = (float)cv.Ap.GetAnimation(clip).Length;
                for (int f = 0; f < 8; f++)
                {
                    cv.Ap.Seek(len * f / 7f, true);
                    await Draw(); await Draw();
                    Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/anim_{clip}_{f}.png");
                }
                GD.Print(clip, " ", len);
            }
            Quit();
        }
    }
}
