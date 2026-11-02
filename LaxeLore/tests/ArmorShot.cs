using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Cor da armadura por classe: a mesma armadura na cor original e nas classes com paleta.
    /// Args: nível da armadura (padrão 30), gênero. screenshots/armor_classes.png</summary>
    public partial class ArmorShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var a = OS.GetCmdlineUserArgs();
            int lvl = a.Length > 0 ? int.Parse(a[0]) : 30;
            string gender = a.Length > 1 ? a[1] : "man";
            var db = Game.I.Db;
            var root = new Node3D(); Root.AddChild(root);
            root.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 20, 0), LightEnergy = 0.9f });
            root.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.9f, 0.9f, 0.9f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.75f, 0.75f, 0.75f) } });
            var classes = new[] { 2, 1, 3, 4, 5, 6, 7, 8 }.Where(k => k == 2 || CharacterView.ClassPalette(k) != null).ToList();
            var cam = new Camera3D { Current = true, Fov = 30 };
            root.AddChild(cam);
            float spacing = 1.1f;
            float mid = (classes.Count - 1) * spacing / 2;
            cam.Position = new Vector3(mid, 1.0f, 2.6f + classes.Count * 0.9f); cam.LookAt(new Vector3(mid, 0.9f, 0));
            var g = db.Genders[gender];
            for (int k = 0; k < classes.Count; k++)
            {
                var c = Character.Create(db, "A", gender, classes[k], g.Faces[0], g.Hairs[0]);
                foreach (var slot in new[] { "body", "arms", "feet", "head" })
                {
                    var it = db.Items.Values.Where(i => i.Slot == slot && i.PartCode != "" && i.ReqLevel <= lvl && ResourceLoader.Exists($"res://assets/parts/{g.PartFor(i.PartCode)}.glb"))
                                .OrderByDescending(i => i.ReqLevel).ThenBy(i => i.Id).FirstOrDefault();
                    if (it != null) c.Equip[slot] = it.Id;
                }
                var cv = new CharacterView(); root.AddChild(cv); cv.Build(db, c);
                cv.Position = new Vector3(k * spacing, 0, 0);
                if (a.Contains("costas")) cv.RotationDegrees = new Vector3(0, 180, 0);
                else if (a.Contains("lado")) cv.RotationDegrees = new Vector3(0, 90, 0);
                cv.Ap?.Play("81100012");
            }
            float wait = 2.5f; foreach (var x in a) if (x.StartsWith("espera=")) wait = float.Parse(x.Substring(7), System.Globalization.CultureInfo.InvariantCulture);
            await Wait(wait);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/armor_classes{(a.Contains("costas") ? "_costas" : a.Contains("lado") ? "_lado" : "")}.png");
            foreach (var n in root.FindChildren("*", "", true, false)) { if (n is not Cloth cl) continue; var P = cl.Points; if (P != null) GD.Print("CLOTH top=", P[cl.Cols / 2], " bot=", P[P.Length - cl.Cols / 2 - 1], " fwd=", cl.DebugFwd); }
            GD.Print("classes: ", string.Join(",", classes));
            Quit();
        }
    }
}
