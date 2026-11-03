using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Blade Runner com duas garras atacando um monstro dentro do jogo: anota a animação de cada golpe e
    /// salva quadros em screenshots/dualgame_{n}.png. Args: gênero.</summary>
    public partial class DualClawGame : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var a = OS.GetCmdlineUserArgs();
            string gender = a.Length > 0 ? a[0] : "woman";
            var g = db.Genders[gender];
            var c = Character.Create(db, "Garras", gender, 3, g.Faces[0], g.Hairs[0]);
            c.Level = 30;
            var claw = db.Items.Values.Where(i => i.Kind == "claw" && i.Model != "" && i.ReqLevel <= 30).OrderByDescending(i => i.ReqLevel).First();
            c.Equip["weapon"] = claw.Id; c.Equip["shield"] = claw.Id; c.MapId = 40002; c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            var sim = w.Sim; var p = sim.Player;
            p.God = true;
            p.Sheet = p.C.MakeSheet(db);
            var mon = sim.Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead).OrderBy(m => m.Dist(p)).First();
            mon.Hp = 1e6f;
            p.X = mon.X + 1.3f; p.Z = mon.Z + 0.4f; p.Y = w.Grid.HeightAt(p.X, p.Z);
            w.Rig.Dist = 4; w.Rig.Pitch = Mathf.DegToRad(-12);
            w.Rig.Yaw = Mathf.Atan2(mon.X - p.X, mon.Z - p.Z) + Mathf.Pi * 0.75f;
            await Wait(0.4f);
            sim.CmdAttack(mon.Id);
            string last = ""; var seq = new System.Collections.Generic.List<string>();
            int n = 0;
            ulong t0 = Time.GetTicksMsec();
            while (Time.GetTicksMsec() - t0 < 20000)
            {
                string key = p.Action + ":" + p.Anim + ":" + p.AttackIndex;
                if (key != last) { last = key; seq.Add(key); }
                if (n < 16 && Time.GetTicksMsec() - t0 >= (ulong)(n * 1200))
                {
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/dualgame_{n++:00}.png");
                }
                await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            }
            GD.Print($"DUALGAME {claw.Name} speed {p.Sheet.Speed:0.00} dual {p.Sheet.DualWield} alvo {mon.Dead} hp {mon.Hp} golpes: {string.Join(" ", seq)}");
            Quit();
        }
    }
}
