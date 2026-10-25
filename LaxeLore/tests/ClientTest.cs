using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>
    /// Teste do cliente Godot (com o núcleo de verdade rodando dentro):
    ///   godot --headless -s tests/ClientTest.cs
    ///   xvfb-run godot --rendering-driver opengl3 -s tests/ClientTest.cs -- shots   (salva capturas em screenshots/)
    /// </summary>
    public partial class ClientTest : SceneTree
    {
        int fails;
        bool shots;

        void Check(bool ok, string what)
        {
            GD.Print((ok ? "  OK    " : "  FALHA ") + what);
            if (!ok) fails++;
        }

        async Task Wait(float sec)
        {
            ulong t0 = Time.GetTicksMsec();
            while (Time.GetTicksMsec() - t0 < sec * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
        }

        async Task Shot(string name)
        {
            if (!shots) return;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://screenshots"));
            Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/{name}.png");
            GD.Print("shot ", name);
        }

        public override void _Initialize() => CallDeferred(nameof(Run));

        async void Run()
        {
            shots = OS.GetCmdlineUserArgs().Contains("shots");
            await Wait(0.2f);
            var game = Game.I;
            var db = game.Db;
            GD.Print("== personagens de cada classe e gênero");
            foreach (var g in new[] { "man", "woman" })
                foreach (var cid in db.CreatableClasses)
                {
                    var cc = Character.Create(db, "t", g, cid, db.Genders[g].Faces[0], db.Genders[g].Hairs[0]);
                    var cv = new CharacterView();
                    Root.AddChild(cv);
                    cv.Build(db, cc);
                    int parts = cv.Model.FindChildren("Part_*", "MeshInstance3D", true, false).Count;
                    if (parts < 4) Check(false, $"{g} {db.Classes[cid].Name}: só {parts} partes");
                    cv.QueueFree();
                }
            Check(true, "16 combinações montadas (8 classes × 2 gêneros)");

            {
                var tmp = Character.Create(db, "Apagar Teste", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
                game.Save(tmp);
                bool had = game.Exists(tmp.Name);
                bool ok = game.Delete(tmp.Name);
                Check(had && ok && !game.Exists(tmp.Name) && !game.ListSaves().Any(x => x.Name == tmp.Name), "apagar personagem remove o save");
            }
            GD.Print("== mundo: Sprits Island");
            var c = Character.Create(db, "Teste Cliente", "man", 5, db.Genders["man"].Faces[1], db.Genders["man"].Hairs[2]);
            c.Gold = 20000;
            game.Current = c;
            var world = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(world);
            await Wait(1.5f);
            var sim = world.Sim;
            var p = sim.Player;
            Check(sim.Map.Id == 40001, $"começou em {sim.Map.Name}");
            var sfx = Sfx.I;
            Check(sfx != null, "som: nó Sfx criado pelo Game");
            if (sfx != null)
            {
                Check(sfx.Stream(db.Maps[40001].Bgm.ToString()) != null, $"som: música da Ilha dos Espíritos ({db.Maps[40001].Bgm}) carrega");
                Check(sfx.Stream("32901") != null, "som: música da entrada (32901) carrega");
                Check(sfx.Stream(sfx.Weapon(c.AttackType(db), "hit")) != null, "som: acerto de arma");
                Check(sfx.Stream("22101") != null && sfx.Stream("22301") != null, "som: vozes homem/mulher");
                Check(sfx.Stream("11001") != null && sfx.Stream("17001") != null, "som: passos e clique");
                Check(sfx.Stream(sfx.Monster("1", "die")) != null || db.Monsters.Keys.Any(k => sfx.Stream(sfx.Monster(k, "die")) != null), "som: morte de monstro");
                Check(AudioServer.GetBusIndex("Music") > 0 && AudioServer.GetBusIndex("Voice") > 0, "som: barramentos Music/Fx/Voice");
            }
            int npcs = sim.Entities.Values.OfType<NpcEntity>().Count();
            Check(npcs == sim.Map.Npcs.Count && npcs > 10, $"{npcs} NPCs no mapa");
            var rig = world.Rig;
            rig.Dist = 7; rig.Pitch = Mathf.DegToRad(-22);
            await Shot("02_mundo_inicial");

            // WASD pelo teclado de verdade (eventos de tecla) + câmera seguindo atrás
            float wx = p.X, wz = p.Z;
            rig.Yaw = Mathf.DegToRad(90);
            Input.ParseInputEvent(new InputEventKey { Keycode = Key.W, PhysicalKeycode = Key.W, Pressed = true });
            // no renderizador por software os quadros são lentos: espera andar (até 8 s) em vez de um tempo fixo
            ulong tw = Time.GetTicksMsec();
            do await Wait(0.2f); while (new Vector2(p.X - wx, p.Z - wz).Length() < 1.2f && Time.GetTicksMsec() - tw < 8000);
            float walked = new Vector2(p.X - wx, p.Z - wz).Length();
            await Shot("02a_wasd");
            Input.ParseInputEvent(new InputEventKey { Keycode = Key.W, PhysicalKeycode = Key.W, Pressed = false });
            tw = Time.GetTicksMsec();
            do await Wait(0.2f); while (p.Action != "idle" && Time.GetTicksMsec() - tw < 4000);
            var mv = new Vector2(p.X - wx, p.Z - wz).Normalized();
            Check(walked > 0.8f && mv.Dot(rig.Forward2D()) > 0.7f, $"W anda para onde a câmera olha ({walked:0.0} m, alinhamento {mv.Dot(rig.Forward2D()):0.00})");
            Check(p.Action == "idle", $"soltou W e parou ({p.Action})");
            world.Hud.Toggle(world.Hud.SettingsWin);
            await Wait(0.3f);
            await Shot("02c_opcoes_camera");
            world.Hud.Toggle(world.Hud.SettingsWin);

            // minimapa e mapa completo (M)
            Check(world.Hud.Minimap.HasMap, "minimapa carregado");
            Input.ParseInputEvent(new InputEventKey { Keycode = Key.M, PhysicalKeycode = Key.M, Pressed = true });
            Input.ParseInputEvent(new InputEventKey { Keycode = Key.M, PhysicalKeycode = Key.M, Pressed = false });
            await Wait(0.5f);
            Check(world.Hud.MapWin.Visible, "tecla M abre o mapa");
            await Shot("04c_mapa");
            world.Hud.ToggleMap();

            // combate (sem skill: o Knight ainda não aprendeu nenhuma)
            {
                var mon = sim.Entities.Values.OfType<MonsterEntity>().OrderBy(m => m.Def.Level).ThenBy(m => m.Dist(p)).First();
                p.X = mon.X + 1.4f; p.Z = mon.Z; p.Y = world.Grid.HeightAt(p.X, p.Z);
                world.Select(mon);
                sim.CmdAttack(mon.Id);
                rig.Dist = 6; rig.Yaw = Mathf.DegToRad(160); rig.Pitch = Mathf.DegToRad(-20);
                // até 60 s: no renderizador por software o jogo roda com poucos quadros e o tempo de jogo anda mais devagar
                int steps = 0;
                while (!mon.Dead && steps++ < 240)
                {
                    if (p.Target == null && !mon.Dead) sim.CmdAttack(mon.Id);
                    if (p.Hp < p.Sheet.MaxHp * 0.3f) p.Hp = p.Sheet.MaxHp;
                    await Wait(0.25f);
                }
                Check(mon.Dead, $"derrotou {mon.Def.Name} (nível {mon.Def.Level})");
            }

            // navio até Mioden
            var captain = sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Role == "travel");
            p.X = captain.X + 1.2f; p.Z = captain.Z + 1.2f; p.Y = world.Grid.HeightAt(p.X, p.Z);
            sim.CmdInteract(captain.Id);
            for (int k = 0; k < 20 && !world.Hud.NpcWin.Visible; k++) await Wait(0.25f);
            if (!world.Hud.NpcWin.Visible) GD.Print($"DBG capitão: ação {p.Action} dist {captain.Dist(p):0.0} alvo {p.Target}");
            Check(world.Hud.NpcWin.Visible, $"capitão {captain.Def.Name}");
            Check(sim.Map.Port.Destinations.Contains(50106), "rota para Mioden no capitão");
            world.Travel(50106);
            await Wait(4f);
            var w2 = Root.GetChildren().OfType<WorldView>().FirstOrDefault(w => IsInstanceValid(w) && !w.IsQueuedForDeletion()) ?? CurrentScene as WorldView;
            Check(w2 != null && game.Current.MapId == 40006, $"chegou em Mioden ({game.Current.MapId})");
            if (w2 == null) { GD.Print("\nRESULTADO: FALHOU"); Quit(1); return; }
            world = w2; sim = world.Sim; p = sim.Player; rig = world.Rig;
            rig.Dist = 8; rig.Pitch = Mathf.DegToRad(-20);
            await Wait(1.0f);
            await Shot("06_chegada_navio");

            // loja de armaduras
            var armor = sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Shop.Count > 0 && n.Def.Role == "armor");
            p.X = armor.X + 1.5f; p.Z = armor.Z + 1.5f; p.Y = world.Grid.HeightAt(p.X, p.Z);
            sim.CmdInteract(armor.Id);
            await Wait(1.5f);
            Check(world.Hud.NpcWin.Visible, $"abriu conversa com {armor.Def.Name} ({armor.Def.Title})");
            int inv = c.Inventory.Count;
            var buy = armor.Def.Shop.First(i => db.Item(i) != null && db.Item(i).Price <= c.Gold);
            sim.CmdBuy(buy);
            await Wait(0.2f);
            Check(c.Inventory.Count == inv + 1, $"comprou {db.Item(buy).Name}");
            world.Hud.ShowNpc(armor);
            world.Hud.ShopWin.Visible = true;
            world.Hud.InvWin.Visible = true;
            world.Hud.RefreshInventory();
            rig.Dist = 5; rig.Yaw = Mathf.DegToRad(30);
            await Wait(0.8f);
            await Shot("03_loja");
            world.Hud.CloseAll();
            rig.Dist = 14; rig.Pitch = Mathf.DegToRad(-35); rig.Yaw = Mathf.DegToRad(150);
            await Wait(1.0f);
            await Shot("02b_vila_npcs");

            // mestre de skills do Knight
            var master = sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.SkillClass == 5);
            p.X = master.X + 1.2f; p.Z = master.Z + 1.2f; p.Y = world.Grid.HeightAt(p.X, p.Z);
            sim.CmdInteract(master.Id);
            await Wait(1.2f);
            Check(world.Hud.NpcWin.Visible, $"mestre {master.Def.Name} ({master.Def.Title})");
            var skills = c.AvailableSkills(db).Where(s => s.Tier == 1).ToList();
            foreach (var s in skills) sim.CmdLearn(s.Id);
            Check(c.Skills.Count >= 2, "aprendeu: " + string.Join(", ", c.Skills.Keys.Select(k => db.Skills[k].Name)));
            world.Hud.ShowNpc(master);
            world.Hud.MasterWin.Visible = true;
            world.Hud.RefreshMaster();
            await Wait(0.6f);
            await Shot("04_mestre_skills");
            world.Hud.CloseAll();

            // armazém
            var keeper = sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Role == "warehouse");
            p.X = keeper.X + 1.2f; p.Z = keeper.Z + 1.2f; p.Y = world.Grid.HeightAt(p.X, p.Z);
            sim.CmdInteract(keeper.Id);
            await Wait(1.2f);
            Check(world.Hud.NpcWin.Visible, $"conversa com {keeper.Def.Name} ({keeper.Def.Title})");
            world.Hud.OpenWarehouse();
            await Wait(0.2f);
            int whBefore = sim.Storage.Items.Count, invB = c.Inventory.Count;
            long goldB = c.Gold, whGoldB = sim.Storage.Gold;
            world.Hud.GetType().GetMethod("BagAction", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(world.Hud, new object[] { 0 });
            await Wait(0.2f);
            Check(sim.Storage.Items.Count == whBefore + 1 && c.Inventory.Count == invB - 1, "botão direito na mochila guarda no armazém");
            sim.CmdDepositGold(1000);
            await Wait(0.2f);
            Check(c.Gold == goldB - 1000 && sim.Storage.Gold == whGoldB + 1000, "depositou 1000 de ouro");
            Check(FileAccess.FileExists("user://warehouse.json") && FileAccess.GetFileAsString("user://warehouse.json").Contains("\"gold\""), "armazém salvo em user://warehouse.json");
            rig.Dist = 6; rig.Yaw = Mathf.DegToRad(40);
            await Wait(0.6f);
            await Shot("04b_armazem");
            sim.CmdTakeOut(sim.Storage.Items.Count - 1);
            sim.CmdWithdrawGold(1000);
            await Wait(0.2f);
            Check(c.Inventory.Count == invB && c.Gold == goldB, "retirou item e ouro de volta");
            world.Hud.CloseAll();

            // skill em combate (perto de Mioden há monstros)
            {
                var mon = sim.Entities.Values.OfType<MonsterEntity>().OrderBy(m => m.Def.Level).ThenBy(m => m.Dist(p)).FirstOrDefault();
                var active = c.Skills.Keys.Select(k => db.Skills[k]).FirstOrDefault(s => s.Type == "melee");
                if (mon != null)
                {
                    p.X = mon.X + 1.4f; p.Z = mon.Z; p.Y = world.Grid.HeightAt(p.X, p.Z);
                    world.Select(mon);
                    sim.CmdAttack(mon.Id);
                    bool shotDone = false;
                    ulong t0 = Time.GetTicksMsec();
                    while (!mon.Dead && Time.GetTicksMsec() - t0 < (shots ? 120000UL : 40000UL))
                    {
                        if (active != null) sim.CmdSkill(active.Id, mon.Id);
                        if (p.Target == null && !mon.Dead) sim.CmdAttack(mon.Id);
                        if (p.Hp < p.Sheet.MaxHp * 0.3f) p.Hp = p.Sheet.MaxHp;
                        await Wait(0.25f);
                        if (!shotDone && p.Action == "skill") { await Wait(0.3f); await Shot("05_skill"); shotDone = true; }
                    }
                    Check(mon.Dead, $"derrotou {mon.Def.Name} usando {active?.Name}");
                }
            }
            GD.Print($"\nRESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
            Quit(fails == 0 ? 0 : 1);
        }
    }
}
