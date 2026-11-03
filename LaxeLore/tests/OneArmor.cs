using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
namespace LaxeLore.Tests
{
    /// <summary>Armaduras escolhidas (ids de corpo) numa classe, lado a lado, de frente. Args: classe, gênero, ids separados por vírgula. screenshots/one_armor.png</summary>
    public partial class OneArmor : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var a = OS.GetCmdlineUserArgs();
            int cls = int.Parse(a[0]); string gender = a[1]; var ids = a[2].Split(',');
            var db = Game.I.Db; var g = db.Genders[gender];
            var root = new Node3D(); Root.AddChild(root);
            root.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 20, 0), LightEnergy = 0.9f });
            root.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.9f, 0.9f, 0.9f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.75f, 0.75f, 0.75f) } });
            for (int k = 0; k < ids.Length; k++)
            {
                var c = Character.Create(db, "A", gender, cls, g.Faces[0], g.Hairs[0]);
                var body = db.Item(ids[k]);
                c.Equip["body"] = body.Id;
                if (System.Environment.GetEnvironmentVariable("LX_NOWEAPON") == "1") c.Equip.Remove("weapon");
                if (System.Environment.GetEnvironmentVariable("LX_WEAPON") is string wpn && wpn != "") { c.Equip["weapon"] = wpn; c.Equip.Remove("shield"); }
                if (System.Environment.GetEnvironmentVariable("LX_SHIELD") is string shd && shd != "") c.Equip["shield"] = shd;
                if (System.Environment.GetEnvironmentVariable("LX_NOSHIELD") == "1") c.Equip.Remove("shield");
                string set = body.PartCode.Length >= 3 ? body.PartCode.Substring(body.PartCode.Length - 2) : "";
                foreach (var slot in new[] { "arms", "feet" })
                {
                    var it = db.Items.Values.Where(i => i.Slot == slot && i.PartCode != "" && i.PartCode.EndsWith(set) && i.PartCode[0] == (slot == "arms" ? '4' : '6')).OrderBy(i => i.Id).FirstOrDefault();
                    if (it != null) c.Equip[slot] = it.Id;
                }
                var cv = new CharacterView(); root.AddChild(cv); cv.Build(db, c);
                cv.Position = new Vector3(k * 0.9f, 0, 0);
                if (System.Environment.GetEnvironmentVariable("LX_YAW") is string yw && yw != "") cv.RotationDegrees = new Vector3(0, float.Parse(yw), 0);
                // LX_ANIM: outra animação (id) ou "none" (pose de ligação, braços abertos: mostra o peito inteiro)
                string anim = System.Environment.GetEnvironmentVariable("LX_ANIM") ?? "";
                if (anim != "none") cv.Ap?.Play(anim != "" ? anim : "81100012");
                else { cv.Ap?.Stop(); ModelKit.Skeleton(cv.Model)?.ResetBonePoses(); }
            }
            var cam = new Camera3D { Current = true, Projection = Camera3D.ProjectionType.Orthogonal, Size = 2.0f };
            root.AddChild(cam);
            cam.Position = new Vector3((ids.Length - 1) * 0.45f, 0.95f, 6);
            if (System.Environment.GetEnvironmentVariable("LX_ZOOM") is string zm && zm != "") { cam.Size = 0.6f; cam.Position = new Vector3(0, 1.2f, 6); }
            // LX_CHEST: enquadra o peito de todas lado a lado
            if (System.Environment.GetEnvironmentVariable("LX_CHEST") == "1") { cam.Size = 1.0f; cam.Position = new Vector3((ids.Length - 1) * 0.45f, 1.25f, 6); }
            if (System.Environment.GetEnvironmentVariable("LX_CAMY") is string cy && cy != "") cam.Position = new Vector3(cam.Position.X, float.Parse(cy, System.Globalization.CultureInfo.InvariantCulture), cam.Position.Z);
            for (int i = 0; i < 30; i++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng("res://screenshots/one_armor.png");
            Quit();
        }
    }
}
