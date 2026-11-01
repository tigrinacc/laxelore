using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Atalanta (dardo: espectro) ou Ranger ("bow": flecha) atacando. Quadros em screenshots/throw_*.png.</summary>
    public partial class ThrowShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var g = db.Genders["woman"];
            var args = OS.GetCmdlineUserArgs();
            string kind = args.Length > 0 ? args[0] : "javelin";
            int cls = kind == "javelin" ? 6 : 4;
            var c = Character.Create(db, "Atalanta", "woman", cls, g.Faces[0], g.Hairs[0]);
            c.Level = 30;
            var jav = db.Items.Values.Where(i => i.Kind == kind && i.Model != "" && i.ReqLevel <= 30).OrderByDescending(i => i.ReqLevel).First();
            c.Equip["weapon"] = jav.Id; c.MapId = 40002; c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            var sim = w.Sim; var p = sim.Player;
            p.God = true;
            var mon = sim.Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead).OrderBy(m => m.Dist(p)).First();
            p.X = mon.X + 5f; p.Z = mon.Z + 1; p.Y = w.Grid.HeightAt(p.X, p.Z);
            w.Rig.Dist = 7; w.Rig.Pitch = Mathf.DegToRad(-18);
            w.Rig.Yaw = Mathf.Atan2(mon.X - p.X, mon.Z - p.Z) + Mathf.Pi / 2;
            await Wait(0.5f);
            int throws = 0;
            sim.CmdAttack(mon.Id);
            for (int f = 0; f < 14; f++)
            {
                throws += sim.Events.Count(e => e.Type == EvType.Throw);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/throw_{f:00}.png");
                await Wait(0.07f);
            }
            GD.Print($"arma {jav.Name}; arremessos vistos: {throws}");
            Quit();
        }
    }
}
