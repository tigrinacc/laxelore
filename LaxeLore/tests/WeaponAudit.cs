using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>
    /// Armas de uma classe equipadas no personagem, por tipo e em ordem de nível (linha base de cada família, do
    /// nível 1 ao 100, mais as armas raras). Cada personagem veste a melhor armadura da classe para o nível da arma.
    /// Args: classe (1..8), gênero. screenshots/weapons_{classe}_{gênero}.png
    /// </summary>
    public partial class WeaponAudit : SceneTree
    {
        public static readonly Dictionary<int, string[]> Kinds = new Dictionary<int, string[]>
        {
            [1] = new[] { "one-hand sword", "one-hand axe", "one-hand mace", "two-hand sword", "two-hand axe", "two-hand hammer", "shield" },
            [2] = new[] { "one-hand axe", "one-hand mace", "two-hand axe", "two-hand hammer", "shield" },
            [3] = new[] { "claw", "scythe" },
            [4] = new[] { "bow" },
            [5] = new[] { "one-hand sword", "two-hand sword", "one-hand mace", "shield" },
            [6] = new[] { "javelin", "shield" },
            [7] = new[] { "staff" },
            [8] = new[] { "staff", "one-hand mace" },
        };

        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var a = OS.GetCmdlineUserArgs();
            int cls = a.Length > 0 ? int.Parse(a[0]) : 1;
            string gender = a.Length > 1 ? a[1] : "man";
            var db = Game.I.Db; var g = db.Genders[gender];
            var probe = Character.Create(db, "A", gender, cls, g.Faces[0], g.Hairs[0]);
            int baseCls = probe.Class(db)?.BaseClass ?? cls;
            bool Fits(ItemDef i) => i.ReqLevel > 0 && (i.Classes.Count == 0 || i.Classes.Contains(baseCls));
            var root = new Node3D(); Root.AddChild(root);
            root.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 20, 0), LightEnergy = 0.9f });
            root.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.9f, 0.9f, 0.9f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.75f, 0.75f, 0.75f) } });
            const int cols = 10;
            int row = 0;
            float gap = 0;   // espaço do título de cada tipo
            var stances = new Dictionary<int, string>();
            foreach (var kind in Kinds[cls])
            {
                // linha base (dígito de qualidade 0) e as raras (ids 1129xxx/1199xxx)
                var list = db.Items.Values.Where(i => i.Kind == kind && Fits(i) && i.Id.Length == 7 && (i.Id[4] == '0' || i.Id.StartsWith("1129") || i.Id.StartsWith("1199")) && i.Model != "")
                                          .OrderBy(i => i.ReqLevel).ThenBy(i => i.Id).ToList();
                if (list.Count == 0) continue;
                var title = new Label3D { Text = UiKitName(kind), FontSize = 64, PixelSize = 0.004f, Modulate = new Color(0.15f, 0.1f, 0.05f), HorizontalAlignment = HorizontalAlignment.Left, Position = new Vector3(-0.4f, -row * 2.4f - gap + 1.55f, 0.3f) };
                gap += 0.6f;
                root.AddChild(title);
                for (int k = 0; k < list.Count; k++)
                {
                    var w = list[k];
                    var c = Character.Create(db, "A", gender, cls, g.Faces[0], g.Hairs[0]);
                    c.Equip.Remove("weapon"); c.Equip.Remove("shield");
                    // armadura da classe no nível da arma
                    foreach (var slot in new[] { "body", "arms", "feet" })
                    {
                        var arm = db.Items.Values.Where(i => i.Slot == slot && Fits(i) && i.ReqLevel <= w.ReqLevel && i.Id.Length == 7).OrderByDescending(i => i.ReqLevel).ThenBy(i => i.Id).FirstOrDefault();
                        if (arm != null) c.Equip[slot] = arm.Id;
                    }
                    c.Equip[w.Slot] = w.Id;
                    if (w.Slot == "shield")
                    {
                        var sw = db.Items.Values.Where(i => i.Kind == "one-hand sword" && i.Model != "" && i.ReqLevel > 0 && i.ReqLevel <= w.ReqLevel).OrderByDescending(i => i.ReqLevel).FirstOrDefault();
                        if (sw != null) c.Equip["weapon"] = sw.Id;
                    }
                    var cv = new CharacterView(); root.AddChild(cv); cv.Build(db, c);
                    int r = row + k / cols;
                    cv.Position = new Vector3((k % cols) * 1.0f, -r * 2.4f - gap, 0);
                    cv.RotationDegrees = new Vector3(0, 30, 0);
                    int st = c.StanceId(db);
                    string idle = db.Stances.TryGetValue(st, out var sd) ? sd.Idle : "81100012";
                    if (cv.Ap != null && cv.Ap.HasAnimation(idle)) cv.Ap.Play(idle); else cv.Ap?.Play("81100012");
                    root.AddChild(new Label3D { Text = $"nv {w.ReqLevel}\n{w.Name}", Width = 240, AutowrapMode = TextServer.AutowrapMode.WordSmart, FontSize = 26, PixelSize = 0.004f, Modulate = Colors.Black, Position = cv.Position + new Vector3(0, -0.2f, 0.4f) });
                }
                row += (list.Count + cols - 1) / cols;
            }
            var cam = new Camera3D { Current = true, Projection = Camera3D.ProjectionType.Orthogonal, KeepAspect = Camera3D.KeepAspectEnum.Width, Size = cols * 1.0f + 0.2f };
            root.AddChild(cam);
            float h = row * 2.4f + gap + 0.5f;
            cam.Position = new Vector3((cols - 1) * 0.5f, 2.6f - h / 2, 8);
            int hpx = (int)(1900 * h / cam.Size);
            DisplayServer.WindowSetSize(new Vector2I(1900, hpx)); Root.Size = new Vector2I(1900, hpx);
            for (int i = 0; i < 40; i++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/weapons_{cls}_{gender}.png");
            Quit();
        }

        static string UiKitName(string kind) => kind switch
        {
            "one-hand sword" => "Espadas de uma mão", "one-hand axe" => "Machados de uma mão", "one-hand mace" => "Maças",
            "two-hand sword" => "Espadas de duas mãos", "two-hand axe" => "Machados de duas mãos", "two-hand hammer" => "Martelos",
            "shield" => "Escudos", "claw" => "Garras", "scythe" => "Foices", "bow" => "Arcos", "javelin" => "Lanças", "staff" => "Cajados", _ => kind,
        };
    }
}
