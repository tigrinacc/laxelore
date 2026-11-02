using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Revisão das armaduras de classe DENTRO do jogo (mapa, luz e câmera do jogo): para cada classe com
    /// cor e cada faixa de nível, troca a armadura do jogador e fotografa de frente e de costas.
    /// Args: gênero [classes separadas por vírgula] [níveis separados por vírgula].
    /// screenshots/wa_{gênero}_{classe}_{nível}_{f|c}.png</summary>
    public partial class WorldArmorShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var a = OS.GetCmdlineUserArgs();
            string gender = a.Length > 0 ? a[0] : "man";
            var classes = (a.Length > 1 ? a[1] : "1,2,3,5,8").Split(',').Select(int.Parse).ToArray();
            var levels = (a.Length > 2 ? a[2] : "1,14,35,60").Split(',').Select(int.Parse).ToArray();
            var db = Game.I.Db;
            var g = db.Genders[gender];
            var c = Character.Create(db, "Teste", gender, classes[0], g.Faces[0], g.Hairs[0]);
            c.MapId = 40002; c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2.5f);
            w.SetHour(12);
            var pc = w.Sim.Player.C;
            var pv = w.ViewOfPublic(w.Sim.Player.Id) as CharacterView;
            foreach (int cls in classes)
                foreach (int lvl in levels)
                {
                    var tmp = Character.Create(db, "Teste", gender, cls, g.Faces[0], g.Hairs[0]);
                    pc.ClassId = tmp.ClassId;
                    pc.Equip.Remove("body"); pc.Equip.Remove("arms"); pc.Equip.Remove("feet"); pc.Equip.Remove("head");
                    foreach (var slot in new[] { "body", "arms", "feet", "head" })
                    {
                        int bc = tmp.Class(db)?.BaseClass ?? cls;
                        var it = db.Items.Values.Where(i => i.Slot == slot && i.ReqLevel <= lvl && i.ReqLevel > 0 && (i.Classes.Count == 0 || i.Classes.Contains(bc)))
                                    .OrderByDescending(i => i.ReqLevel).ThenBy(i => i.Id).FirstOrDefault();
                        if (it != null) pc.Equip[slot] = it.Id;
                    }
                    pv?.Build(db, pc);
                    for (int k = 0; k < 2; k++)
                    {
                        w.Rig.Dist = System.Environment.GetEnvironmentVariable("LX_CLOSE") == "1" ? 1.3f : 3.0f; w.Rig.Pitch = Mathf.DegToRad(-10);
                        float yaw = pv != null ? pv.GlobalRotation.Y : 0;
                        w.Rig.Yaw = yaw + (k == 0 ? 0 : Mathf.Pi);
                        await Wait(0.6f);
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/wa_{gender}_{cls}_{lvl}_{(k == 0 ? "f" : "c")}.png");
                    }
                }
            Quit();
        }
    }
}
