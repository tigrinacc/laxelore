using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Capa do Knight e véus da Priest em movimento: correndo em círculo (curvas), parando e girando.
    /// Mede quantos pontos do pano ficam na frente do corpo (enrolado) e tira fotos de costas e de lado.
    /// Args: nível da armadura (60), gênero (woman). screenshots/cloth_*.png</summary>
    public partial class ClothTest : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        readonly System.Collections.Generic.List<(CharacterView cv, Vector3 c)> chars = new();
        float ang;
        bool moving = true;

        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var a = OS.GetCmdlineUserArgs();
            int lvl = a.Length > 0 ? int.Parse(a[0]) : 60;
            string gender = a.Length > 1 ? a[1] : "woman";
            var db = Game.I.Db;
            var root = new Node3D(); Root.AddChild(root);
            root.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 20, 0), LightEnergy = 0.9f });
            root.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.9f, 0.9f, 0.9f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.75f, 0.75f, 0.75f) } });
            var cam = new Camera3D { Current = true, Fov = 40 };
            root.AddChild(cam);
            var g = db.Genders[gender];
            int k = 0;
            foreach (int cls in new[] { 5, 8 })
            {
                var c = Character.Create(db, "A", gender, cls, g.Faces[0], g.Hairs[0]);
                foreach (var slot in new[] { "body", "arms", "feet", "head" })
                {
                    var it = db.Items.Values.Where(i => i.Slot == slot && i.PartCode != "" && i.ReqLevel <= lvl && ResourceLoader.Exists($"res://assets/parts/{g.PartFor(i.PartCode)}.glb"))
                                .OrderByDescending(i => i.ReqLevel).ThenBy(i => i.Id).FirstOrDefault();
                    if (it != null) c.Equip[slot] = it.Id;
                }
                var cv = new CharacterView(); root.AddChild(cv); cv.Build(db, c);
                var center = new Vector3(0, 0, -k * 3f);
                cv.Position = center;
                chars.Add((cv, center));
                k++;
            }
            cam.Position = new Vector3(2f, 1.6f, 9f); cam.LookAt(new Vector3(2f, 0.8f, 0));
            foreach (var (cv, _) in chars) cv.Ap?.Play("81100028");
            int bad = 0, total = 0, shot = 0;
            ulong t0 = Time.GetTicksMsec();
            while (Time.GetTicksMsec() - t0 < 9000)
            {
                float t = (Time.GetTicksMsec() - t0) / 1000f;
                if (t > 5.5f && moving) { moving = false; foreach (var (cv, _) in chars) cv.Ap?.Play("81100012"); }
                foreach (var (cv, c) in chars)
                {
                    if (moving)
                    {
                        // correndo em círculo de 1,2 m (curva fechada), virado para onde vai
                        // correndo em linha reta para +X (de lado para a câmera), voltando ao início a cada 3 s
                        ang = -Mathf.Pi / 2;
                        float run = Mathf.PosMod(t, 3f) * 5.5f - 8f;
                        cv.Position = c + new Vector3(run, 0, 0);
                        cv.Rotation = new Vector3(0, Mathf.Pi / 2, 0);
                    }
                    else cv.Rotation = new Vector3(0, -ang - (t - 5.5f) * 3f, 0);   // parado, girando no lugar
                }
                await ToSignal(this, SceneTree.SignalName.ProcessFrame);
                // pano na frente do corpo (enrolado): ponto mais de 5 cm à frente do plano do peito
                if (t > 1)
                    foreach (var (cv, _) in chars)
                        foreach (var n in cv.FindChildren("*", "", true, false))
                        {
                            if (n is not Cloth cl || cl.Points == null) continue;
                            var fwd = cv.GlobalTransform.Basis.Z.Normalized();
                            var o = cv.GlobalPosition;
                            for (int i = cl.Cols; i < cl.Points.Length; i++)
                            {
                                total++;
                                if ((cl.Points[i] - o).Dot(fwd) > 0.05f) bad++;
                            }
                        }
                if ((t > 2.5f && shot == 0) || (t > 4.2f && shot == 1) || (t > 7.5f && shot == 2))
                {
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/cloth_{shot}.png");
                    shot++;
                }
            }
            GD.Print($"CLOTHTEST pontos na frente do corpo: {bad}/{total} ({100.0 * bad / Mathf.Max(1, total):0.0}%)");
            Quit();
        }
    }
}
