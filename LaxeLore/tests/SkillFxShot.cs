using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Quadros de uma skill vista de cima e de frente, para ver se o efeito fica alinhado ao personagem.
    ///   -s tests/SkillFxShot.cs -- classe gênero skill [skill...]</summary>
    public partial class SkillFxShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/{n}.png"); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var a = OS.GetCmdlineUserArgs();
            int cid = int.Parse(a[0]); string gender = a[1];
            var db = Game.I.Db; var gd = db.Genders[gender];
            var c = Character.Create(db, "Fx", gender, cid, gd.Faces[0], gd.Hairs[0], 2);
            FullCharacter.Apply(db, c);
            c.MapId = 40001;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2.5f);
            w.Hud.Visible = false;
            var sim = w.Sim; var p = sim.Player; p.God = true;
            foreach (var sid in a.Skip(2).Select(int.Parse))
            {
                var s = db.Skills[sid];
                var mon = sim.Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead).OrderBy(m => m.Dist(p)).First();
                float off = s.Type == "ranged" || s.Type == "magic" ? 5f : 1.4f;
                p.X = mon.X + off; p.Z = mon.Z + 0.01f; p.Y = w.Grid.HeightAt(p.X, p.Z);
                mon.StunT = 30; mon.Hp = mon.Sheet.MaxHp * 50;
                w.Select(mon);
                foreach (var (yaw, pitch, nm) in new[] { (90f, -80f, "cima"), (0f, -12f, "lado") })
                {
                    w.Rig.Dist = 7; w.Rig.Pitch = Mathf.DegToRad(pitch); w.Rig.Yaw = Mathf.DegToRad(yaw);
                    await Wait(1.5f);
                    p.Cooldowns.Clear(); p.Mp = p.Sheet.MaxMp;
                    sim.CmdSkill(sid, s.Target == "enemy" ? mon.Id : p.Id);
                    for (int f = 0; f < 6; f++) { await Wait(0.2f); await Shot($"sk_{sid}_{nm}_{f}"); }
                    await Wait(1.5f);
                }
                GD.Print("skill ", s.Name);
            }
            Quit();
        }
    }
}
