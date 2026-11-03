using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Blade Runner com duas garras: o golpe da mão direita e o espelhado (mão esquerda) em alguns instantes,
    /// e a pose parada. Args: gênero [animação]. screenshots/dualclaw_{gênero}.png</summary>
    public partial class DualClawShot : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var a = OS.GetCmdlineUserArgs();
            string gender = a.Length > 0 ? a[0] : "woman";
            string anim = a.Length > 1 ? a[1] : "81101550";
            var db = Game.I.Db; var g = db.Genders[gender];
            var root = new Node3D(); Root.AddChild(root);
            root.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 20, 0), LightEnergy = 0.9f });
            root.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.9f, 0.9f, 0.9f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.75f, 0.75f, 0.75f) } });
            var claw = db.Items.Values.Where(i => i.Kind == "claw" && i.Model != "" && i.ReqLevel <= 30).OrderByDescending(i => i.ReqLevel).First();
            float[] ts = { 0.0f, 0.3f, 0.45f, 0.6f };
            string[] names = { "", "", "", "", "", "", "", "", "" };
            int k = 0;
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < ts.Length + 1; col++)
                {
                    var c = Character.Create(db, "A", gender, 3, g.Faces[0], g.Hairs[0]);
                    c.Level = 40;
                    c.Equip["weapon"] = claw.Id; c.Equip["shield"] = claw.Id;
                    var cv = new CharacterView(); root.AddChild(cv); cv.Build(db, c);
                    cv.Position = new Vector3(col * 1.1f, -row * 2.3f, 0);
                    cv.RotationDegrees = new Vector3(0, System.Environment.GetEnvironmentVariable("LX_YAW") is string y && y != "" ? float.Parse(y) : 25, 0);
                    string an = col == 0 ? "81100012" : anim + (row == 1 ? GameDb.MirrorSuffix : "");
                    ModelKit.EnsureMirrored(cv.Ap, ModelKit.Skeleton(cv.Model), an, GameDb.MirrorSuffix);
                    cv.Ap.Play(an);
                    cv.Ap.Seek(col > 0 ? cv.Ap.GetAnimation(an).Length * ts[col - 1] : 0, true);
                    cv.Ap.Pause();
                    root.AddChild(new Label3D { Text = col == 0 ? (row == 0 ? "parada" : "parada") : $"{(row == 0 ? "direita" : "esquerda")} {ts[col - 1]:0.00}", FontSize = 40, PixelSize = 0.004f, Modulate = Colors.Black, Position = cv.Position + new Vector3(0, -0.15f, 0.3f) });
                    k++;
                }
            var cam = new Camera3D { Current = true, Projection = Camera3D.ProjectionType.Orthogonal, Size = 4.9f };
            root.AddChild(cam);
            cam.Position = new Vector3(2.2f, -0.3f, 6);
            for (int i = 0; i < 30; i++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/dualclaw_{gender}.png");
            GD.Print("DUAL ", claw.Name);
            Quit();
        }
    }
}
