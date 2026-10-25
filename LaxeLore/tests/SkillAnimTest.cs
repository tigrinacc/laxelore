using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Rules;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>
    /// Cada skill ativa de cada classe: a animação do personagem muda para a da skill e os efeitos aparecem.
    ///   xvfb-run godot --rendering-driver vulkan -s tests/SkillAnimTest.cs [-- shots]
    /// </summary>
    public partial class SkillAnimTest : SceneTree
    {
        int fails;
        bool shots;
        void Check(bool ok, string what) { GD.Print((ok ? "  OK    " : "  FALHA ") + what); if (!ok) fails++; }

        async Task Frame() => await ToSignal(this, SceneTree.SignalName.ProcessFrame);
        async Task Wait(float sec)
        {
            ulong t0 = Time.GetTicksMsec();
            while (Time.GetTicksMsec() - t0 < sec * 1000) await Frame();
        }

        public override void _Initialize() => CallDeferred(nameof(Run));

        async void Run()
        {
            shots = OS.GetCmdlineUserArgs().Contains("shots");
            await Wait(0.2f);
            var game = Game.I;
            var db = game.Db;
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            foreach (int cid in db.CreatableClasses)
            {
                var g = db.Genders[cid % 2 == 0 ? "woman" : "man"];
                var c = Character.Create(db, "Anim" + cid, cid % 2 == 0 ? "woman" : "man", cid, g.Faces[0], g.Hairs[0]);
                FullCharacter.Apply(db, c);
                game.Current = c;
                var world = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
                Root.AddChild(world);
                await Wait(1.2f);
                var sim = world.Sim;
                var p = sim.Player;
                var pv = (CharacterView)typeof(WorldView).GetField("playerView", bf).GetValue(world);
                int ok = 0, total = 0, spawned = 0;
                world.ChildEnteredTree += n => { if (n.GetScript().Obj is GDScript) spawned++; };
                var bad = new List<string>();
                foreach (var s in c.AvailableSkills(db).Where(s => !s.IsPassive).OrderBy(s => s.Id))
                {
                    var mon = sim.Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead).OrderBy(m => m.Dist(p)).FirstOrDefault();
                    if (mon == null) break;
                    // fica ao lado do alvo
                    p.X = mon.X + 1.2f; p.Z = mon.Z; p.Y = world.Grid.HeightAt(p.X, p.Z);
                    p.Action = "idle"; p.Cooldowns.Clear(); p.Mp = p.Sheet.MaxMp; p.PendingSkill = 0;
                    // skills de 2008 com arma própria (Double Crash: espada; Tornado: foice...): equipa uma que sirva
                    if (s.Is2008 && !Formulas.WeaponOk(s.WeaponMask, c.Weapon(db), db.Item(c.Equip.TryGetValue("shield", out var shId) ? shId : null)))
                    {
                        var wpn = db.Items.Values.Where(i => i.Slot == "weapon" && i.Model != "" && i.ReqLevel <= c.Level && Formulas.WeaponOk(s.WeaponMask, i, null))
                                    .OrderByDescending(i => i.ReqLevel).FirstOrDefault();
                        if (wpn != null) { c.Inventory.Add(wpn.Id); sim.CmdUseItem(c.Inventory.Count - 1); await Wait(0.3f); }
                    }
                    int fxBefore = spawned;
                    var why = sim.CmdSkill(s.Id, mon.Id);
                    string want = null; bool played = false; int fxMax = 0;
                    for (int i = 0; i < 400 && (i < 20 || p.Action == "skill" || p.PendingSkill != 0); i++)
                    {
                        await Frame();
                        if (p.Action == "skill" && want == null) want = p.Anim;
                        var cur = pv.Ap?.CurrentAnimation ?? "";
                        if (want != null && cur == want) played = true;
                        fxMax = spawned - fxBefore;
                    }
                    for (int i = 0; i < 10; i++) { await Frame(); fxMax = spawned - fxBefore; }
                    total++;
                    if (played && fxMax > 0) ok++;
                    else bad.Add($"{s.Id} {s.Name} (anim {want ?? "-"} {(pv.Ap != null && want != null && pv.Ap.HasAnimation(want) ? "existe" : "AUSENTE")}, tocou {played}, fx {fxMax}, {why})");
                    if (shots && s.Tier >= 3 && total % 4 == 1)
                    {
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/sk_{cid}_{s.Id}.png");
                    }
                    await Wait(0.4f);
                }
                Check(bad.Count == 0, $"{c.Class(db).Name}: {ok}/{total} skills com animação e efeito" + (bad.Count > 0 ? "\n        " + string.Join("\n        ", bad) : ""));
                world.QueueFree();
                await Wait(0.3f);
            }
            GD.Print($"\nRESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
            Quit(fails == 0 ? 0 : 1);
        }
    }
}
