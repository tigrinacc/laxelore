using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Números de dano, crítico e esquiva sobre um monstro (screenshots/float.png).</summary>
    public partial class FloatShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var c = Character.Create(db, "F", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            c.MapId = 40002; c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            w.SetHour(12);
            var p = w.Sim.Player;
            var mon = w.Sim.Entities.Values.OfType<MonsterEntity>().OrderBy(m => m.Dist(p)).First();
            p.X = mon.X + 3; p.Z = mon.Z; p.Y = w.Grid.HeightAt(p.X, p.Z);
            w.Rig.Dist = 6; w.Rig.Pitch = Mathf.DegToRad(-15); w.Rig.Yaw = Mathf.Atan2(mon.X - p.X, mon.Z - p.Z) + Mathf.Pi;
            await Wait(1f);
            var at = new Vector3(mon.X, mon.Y + 1.2f, mon.Z);
            w.FloatText(at + new Vector3(-0.8f, 0, 0), "196", new Color(1, 0.95f, 0.6f));
            w.FloatText(at + new Vector3(0.6f, 0.2f, 0), "412!", new Color(1, 0.55f, 0.1f), 1.4f);
            w.FloatText(at + new Vector3(0, -0.5f, 0), "Esquivou", new Color(0.8f, 0.8f, 0.8f));
            w.FloatText(at + new Vector3(-0.2f, 0.5f, 0), "32", new Color(1, 0.3f, 0.3f));
            Fx.Spawn(w, "42101312", at, null, 0.8f, false, float.NaN, false, 2.4f, 0.5f * 2.4f, true);
            Fx.Spawn(w, "42103202", at + new Vector3(-0.8f, 0, 0), null, 1f, false, float.NaN, false, 2.4f, 0.35f * 2.4f, true);
            // sequência: como o golpe aparece e some (0,1 / 0,25 / 0,45 / 0,7 s)
            ulong t0 = Time.GetTicksMsec(); int k = 0;
            foreach (var ms in new[] { 100, 250, 450, 700 })
            {
                while (Time.GetTicksMsec() - t0 < (ulong)ms) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/float_{k++}.png");
            }
            Root.GetViewport().GetTexture().GetImage().SavePng("res://screenshots/float.png");
            Quit();
        }
    }
}
