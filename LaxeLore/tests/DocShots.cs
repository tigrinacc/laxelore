using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>
    /// Imagens para a documentação (saem em screenshots/doc/):
    ///   xvfb-run godot --rendering-driver vulkan -s tests/DocShots.cs -- maps|classes|monsters|gifs
    /// maps: vista de cada mapa sem interface · classes: as 8 classes no início e no último estágio ·
    /// monsters: miniatura de cada monstro · gifs: quadros de 2 skills de cada classe de 2008 (montados em GIF fora).
    /// </summary>
    public partial class DocShots : SceneTree
    {
        string Dir => ProjectSettings.GlobalizePath("res://screenshots/doc");

        async Task Wait(float sec)
        {
            ulong t0 = Time.GetTicksMsec();
            while (Time.GetTicksMsec() - t0 < sec * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
        }

        async Task Shot(string name)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng($"{Dir}/{name}.png");
        }

        WorldView World() => Root.GetChildren().OfType<WorldView>().FirstOrDefault(w => IsInstanceValid(w) && !w.IsQueuedForDeletion());

        public override void _Initialize() => CallDeferred(nameof(Run));

        async void Run()
        {
            DirAccess.MakeDirRecursiveAbsolute(Dir);
            await Wait(0.2f);
            var args = OS.GetCmdlineUserArgs();
            string mode = args.Length > 0 ? args[0] : "maps";
            if (mode == "maps") await Maps();
            if (mode == "classes") await Classes();
            if (mode == "monsters") await Monsters();
            if (mode == "gifs") await Gifs(args.Skip(1).ToArray());
            Quit(0);
        }

        async Task<WorldView> Enter(Character c)
        {
            Game.I.Current = c;
            foreach (var old in Root.GetChildren().OfType<WorldView>()) old.QueueFree();
            await Wait(0.2f);
            Root.AddChild(GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>());
            await Wait(2.5f);
            return World();
        }

        // ------------------------------------------------------------ mapas
        async Task Maps()
        {
            var db = Game.I.Db;
            var g = db.Genders["woman"];
            foreach (var m in db.Maps.Values.Where(m => !m.GmOnly).OrderBy(m => m.Id))
            {
                var c = Character.Create(db, "Doc", "woman", 4, g.Faces[0], g.Hairs[2], 3);
                c.MapId = m.Id;
                float x, z;
                if (m.Spawns.Count > 0)
                {
                    var s = m.Spawns.OrderByDescending(s => s.Count).First();
                    x = (s.X1 + s.X2) / 2; z = (s.Z1 + s.Z2) / 2;
                }
                else
                {
                    var t = m.Npcs.OrderBy(n => n.CellX).ElementAt(m.Npcs.Count / 2);
                    x = t.CellX + 0.5f; z = -(t.CellY + 0.5f);
                }
                c.X = x; c.Z = z;
                var w = await Enter(c);
                w.Hud.Visible = false;
                w.Sim.GmInvisible = true;
                w.Rig.Dist = 22; w.Rig.Pitch = Mathf.DegToRad(-28);
                for (int k = 0; k < 2; k++)
                {
                    w.Rig.Yaw = Mathf.DegToRad(40 + 150 * k);
                    await Wait(2.0f);
                    await Shot($"map_{m.Id}_{k}");
                }
                GD.Print("mapa ", m.Id);
            }
        }

        // ------------------------------------------------------------ classes
        async Task Classes()
        {
            var db = Game.I.Db;
            var scene = new Node3D();
            Root.AddChild(scene);
            scene.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-30, 25, 0) });
            scene.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.16f, 0.17f, 0.2f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.65f, 0.65f, 0.65f) } });
            var cam = new Camera3D { Fov = 30 };
            scene.AddChild(cam);
            cam.Position = new Vector3(0, 1.0f, 4.2f);
            cam.LookAt(new Vector3(0, 0.95f, 0));
            foreach (bool full in new[] { false, true })
                for (int cid = 1; cid <= 8; cid++)
                {
                    string gender = cid == 6 || cid == 7 || cid == 4 ? "woman" : "man";
                    var gd = db.Genders[gender];
                    var c = Character.Create(db, "x", gender, cid, gd.Faces[cid % gd.Faces.Count], gd.Hairs[cid % gd.Hairs.Count], 1 + cid % 9);
                    if (full) FullCharacter.Apply(db, c);
                    var v = new CharacterView();
                    scene.AddChild(v);
                    v.Build(db, c);
                    var st = db.Stances.TryGetValue(c.StanceId(db), out var s) && db.AnimLength(c.Gender, s.Idle, -1) > 0 ? s.Idle : "81100012";
                    v.Sync(st, 1, true, 1);
                    v.RotationDegrees = new Vector3(0, 20, 0);
                    for (int k = 0; k < 12; k++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
                    await Shot($"class_{cid}_{(full ? "full" : "start")}");
                    v.QueueFree();
                    await ToSignal(this, SceneTree.SignalName.ProcessFrame);
                }
        }

        // ------------------------------------------------------------ monstros
        async Task Monsters()
        {
            var db = Game.I.Db;
            var scene = new Node3D();
            Root.AddChild(scene);
            scene.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 30, 0) });
            scene.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.16f, 0.17f, 0.2f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.7f, 0.7f, 0.7f) } });
            var cam = new Camera3D { Fov = 30 };
            scene.AddChild(cam);
            foreach (var m in db.Monsters.Values.OrderBy(m => m.Level).ThenBy(m => m.Id))
            {
                var v = new ActorView();
                scene.AddChild(v);
                v.Load($"res://assets/monsters/{m.Model}.glb", m.Scale, m.Ground);
                if (v.Model == null) { v.QueueFree(); continue; }
                v.RotationDegrees = new Vector3(0, 25, 0);
                if (m.Roles.TryGetValue("idle", out var idle)) v.Sync(idle, 1, true, 1);
                // câmera larga pela altura medida; o recorte justo é feito depois (PIL), pela cor do fundo
                float h = Mathf.Max(0.8f, v.Height);
                cam.Position = new Vector3(0, h * 0.75f, h * 3.2f + 2.5f);
                cam.LookAt(new Vector3(0, h * 0.45f, 0));
                for (int k = 0; k < 10; k++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
                await Shot($"mon_{m.Id}");
                v.QueueFree();
                await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            }
        }

        // ------------------------------------------------------------ GIFs de skill
        async Task Gifs(string[] only)
        {
            var db = Game.I.Db;
            var plan = new Dictionary<int, int[]>
            {
                [1] = new[] { 10206, 10209 }, [3] = new[] { 10400, 10407 }, [4] = new[] { 10506, 10505 },
                [7] = new[] { 10801, 10805 }, [8] = new[] { 10902, 10900 },
            };
            foreach (var (cid, skills) in plan.Select(kv => (kv.Key, kv.Value)))
            {
                if (only.Length > 0 && !only.Contains(cid.ToString())) continue;
                string gender = cid == 4 || cid == 7 ? "woman" : "man";
                var gd = db.Genders[gender];
                var c = Character.Create(db, "Doc", gender, cid, gd.Faces[1], gd.Hairs[1], 2);
                FullCharacter.Apply(db, c);
                c.MapId = 40001;
                var w = await Enter(c);
                w.Hud.Visible = false;
                var sim = w.Sim; var p = sim.Player;
                p.God = true;
                foreach (var sid in skills)
                {
                    var s = db.Skills[sid];
                    // arma certa para a skill
                    if (!LaxeLore.Core.Rules.Formulas.WeaponOk(s.WeaponMask, c.Weapon(db), null))
                    {
                        var wpn = db.Items.Values.Where(i => i.Slot == "weapon" && i.Model != "" && LaxeLore.Core.Rules.Formulas.WeaponOk(s.WeaponMask, i, null)).OrderByDescending(i => i.ReqLevel).FirstOrDefault();
                        if (wpn != null) { c.Inventory.Add(wpn.Id); sim.CmdUseItem(c.Inventory.Count - 1); await Wait(0.4f); }
                    }
                    var mon = sim.Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead).OrderBy(m => m.Dist(p)).First();
                    float off = s.Type == "ranged" || s.Type == "magic" ? 5f : 1.4f;
                    p.X = mon.X + off; p.Z = mon.Z; p.Y = w.Grid.HeightAt(p.X, p.Z);
                    mon.StunT = 30; mon.Hp = mon.Sheet.MaxHp * 50;
                    w.Select(mon);
                    w.Rig.Dist = 7; w.Rig.Pitch = Mathf.DegToRad(-18); w.Rig.Yaw = Mathf.DegToRad(205);
                    await Wait(1.2f);
                    p.Cooldowns.Clear(); p.Mp = p.Sheet.MaxMp;
                    sim.CmdSkill(sid, mon.Id);
                    for (int f = 0; f < 28; f++)
                    {
                        await Shot($"gif_{cid}_{sid}_{f:00}");
                        await Wait(0.1f);
                    }
                    GD.Print("gif ", cid, " ", s.Name);
                    await Wait(1.0f);
                }
            }
        }
    }
}
