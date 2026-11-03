using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.Data;

namespace LaxeLore.Tests
{
    /// <summary>Revisão das armaduras de classe: todas as armaduras (um conjunto por nível) de uma classe, de frente
    /// (e de costas com "costas"). Args: classe (1..8), gênero, [costas]. screenshots/audit_{classe}_{gênero}.png</summary>
    public partial class ArmorAudit : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var a = OS.GetCmdlineUserArgs();
            int cls = a.Length > 0 ? int.Parse(a[0]) : 1;
            string gender = a.Length > 1 ? a[1] : "man";
            bool back = a.Contains("costas");
            var db = Game.I.Db;
            var g = db.Genders[gender];
            var root = new Node3D(); Root.AddChild(root);
            root.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 20, 0), LightEnergy = 0.9f });
            root.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.9f, 0.9f, 0.9f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.75f, 0.75f, 0.75f) } });
            bool Has(ItemDef i) => i.PartCode != "" && ResourceLoader.Exists($"res://assets/parts/{g.PartFor(i.PartCode)}.glb");
            // "todas": cada armadura de corpo (com as luvas/botas do mesmo conjunto pelo código da peça)
            bool all = a.Contains("todas");
            // "usaveis": só as armaduras que a classe pode vestir, uma por nível, com luvas e botas da mesma linha
            bool usable = a.Contains("usaveis");
            int baseCls = Character.Create(db, "A", gender, cls, g.Faces[0], g.Hairs[0]).Class(db)?.BaseClass ?? cls;
            bool Fits(ItemDef i) => i.ReqLevel > 0 && (i.Classes.Count == 0 || i.Classes.Contains(baseCls));
            var bodies = db.Items.Values.Where(i => i.Slot == "body" && Has(i)).GroupBy(i => i.PartCode).Select(gr => gr.OrderBy(i => i.Id).First()).OrderBy(i => i.ReqLevel).ThenBy(i => i.Id).ToList();
            var levels = all ? bodies.Select(b => b.ReqLevel).ToList() : db.Items.Values.Where(i => i.Slot == "body" && Has(i)).Select(i => i.ReqLevel).Distinct().OrderBy(l => l).ToList();
            var bodyList = usable ? db.Items.Values.Where(i => i.Slot == "body" && Fits(i) && (Has(i) || (i.Kind ?? "").StartsWith("light"))).OrderBy(i => i.ReqLevel).ThenBy(i => i.Id).ToList() : null;
            if (usable) levels = bodyList.Select(b => b.ReqLevel).ToList();
            int cols = usable ? 10 : 8, n = levels.Count;
            int rows = (n + cols - 1) / cols;
            for (int k = 0; k < n; k++)
            {
                int lvl = levels[k];
                var c = Character.Create(db, "A", gender, cls, g.Faces[0], g.Hairs[0]);
                foreach (var slot in new[] { "body", "arms", "feet", "head" })
                {
                    ItemDef it = null;
                    if (usable)
                    {
                        var b = bodyList[k];
                        it = slot == "body" ? b : db.Items.Values.Where(i => i.Slot == slot && Fits(i) && i.ReqLevel <= b.ReqLevel && (i.Kind ?? "").StartsWith((b.Kind ?? "").StartsWith("light") ? "light" : "")).OrderByDescending(i => i.ReqLevel).ThenBy(i => i.Id).FirstOrDefault();
                        if (slot == "head") it = null;
                    }
                    else if (all)
                    {
                        string set = bodies[k].PartCode.Length > 5 ? bodies[k].PartCode.Substring(bodies[k].PartCode.Length - 3) : "";
                        it = slot == "body" ? bodies[k] : db.Items.Values.Where(i => i.Slot == slot && Has(i) && i.PartCode.EndsWith(set)).OrderBy(i => i.Id).FirstOrDefault();
                    }
                    if (!usable) it ??= db.Items.Values.Where(i => i.Slot == slot && Has(i) && i.ReqLevel <= lvl).OrderByDescending(i => i.ReqLevel).ThenBy(i => i.Id).FirstOrDefault();
                    if (it != null) c.Equip[slot] = it.Id;
                }
                c.Equip.Remove("weapon"); c.Equip.Remove("shield");
                var cv = new CharacterView(); root.AddChild(cv); cv.Build(db, c);
                cv.Position = new Vector3((k % cols) * 0.9f, -(k / cols) * 2.2f, 0);
                if (back) cv.RotationDegrees = new Vector3(0, 180, 0);
                cv.Ap?.Play("81100012");
                var lab = new Label3D { Text = usable ? $"nv {lvl}\n{bodyList[k].Name}" : all ? $"{bodies[k].PartCode}" : $"nv {lvl}", Width = 260, AutowrapMode = TextServer.AutowrapMode.WordSmart, FontSize = usable ? 26 : 40, PixelSize = 0.004f, Modulate = Colors.Black, Position = cv.Position + new Vector3(0, -0.18f, 0.3f) };
                root.AddChild(lab);
            }
            var cam = new Camera3D { Current = true, Projection = Camera3D.ProjectionType.Orthogonal, Size = rows * 2.2f + 0.3f };
            root.AddChild(cam);
            cam.Position = new Vector3((cols - 1) * 0.45f, 0.85f - (rows - 1) * 1.1f, 6); if (usable)
            {
                cam.KeepAspect = Camera3D.KeepAspectEnum.Width; cam.Size = cols * 0.9f + 0.1f;
                int hpx = (int)(1900 * (rows * 2.2f + 0.6f) / cam.Size);
                DisplayServer.WindowSetSize(new Vector2I(1900, hpx)); Root.Size = new Vector2I(1900, hpx);
            }
            for (int i = 0; i < 40; i++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/audit_{cls}_{gender}{(all ? "_todas" : usable ? "_usaveis" : "")}{(back ? "_costas" : "")}.png");
            GD.Print("AUDIT levels: ", string.Join(",", levels));
            Quit();
        }
    }
}
