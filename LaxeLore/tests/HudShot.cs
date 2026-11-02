using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>
    /// Capturas da interface original no jogo (HUD, janelas, conversa com NPC, loja, armazém...):
    ///   xvfb-run godot --rendering-driver opengl3 -s tests/HudShot.cs
    /// </summary>
    public partial class HudShot : SceneTree
    {
        async Task Wait(float sec)
        {
            ulong t0 = Time.GetTicksMsec();
            while (Time.GetTicksMsec() - t0 < sec * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
        }

        async Task Shot(string name)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://screenshots"));
            Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/{name}.png");
            GD.Print("shot ", name);
        }

        public override void _Initialize() => CallDeferred(nameof(Run));

        async void Run()
        {
            await Wait(0.2f);
            var game = Game.I;
            var db = game.Db;
            var c = Character.Create(db, "Hud", "woman", 6, db.Genders["woman"].Faces[0], db.Genders["woman"].Hairs[1], 2);
            c.Gold = 25000;
            c.Level = 4; c.Points = 15;
            c.MapId = 40006;   // Mioden: tem armazém, lojas e mestres
            foreach (var id in new[] { "1131003", "2121003", "2122003", "2123003", "3111001", "3121001", "7111001" })
                if (db.Item(id) != null) c.Inventory.Add(id);
            game.Current = c;
            var world = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(world);
            await Wait(1.5f);
            var sim = world.Sim;
            var hud = world.Hud;
            var p = sim.Player;
            world.Rig.Dist = 8; world.Rig.Pitch = Mathf.DegToRad(-25); world.Rig.Yaw = Mathf.DegToRad(200);
            var mon = sim.Entities.Values.OfType<MonsterEntity>().OrderBy(m => m.Dist(p)).First();
            world.Select(mon);
            await Wait(1.0f);
            await Shot("h1_hud");
            hud.ToggleHotbar();
            c.Hotbar[12] = "item:" + c.Inventory.FirstOrDefault(i => db.Item(i)?.IsPotion == true);
            hud.RefreshHotbar();
            await Wait(0.5f);
            await Shot("h1b_barra_dupla");
            hud.ToggleHotbar();
            hud.Toggle(hud.InvWin);
            hud.Toggle(hud.CharWin);
            await Wait(0.8f);
            await Shot("h2_inventario_info");
            hud.ToggleSkills();
            await Wait(0.5f);
            await Shot("h3_skills");
            hud.CloseAll();
            var keeper = sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Role == "warehouse");
            p.X = keeper.X + 1.4f; p.Z = keeper.Z + 1.4f; p.Y = world.Grid.HeightAt(p.X, p.Z);
            sim.CmdInteract(keeper.Id);
            await Wait(1.2f);
            await Shot("h4_npc");
            hud.OpenWarehouse();
            sim.CmdStore(0); sim.CmdStore(0); sim.CmdDepositGold(5000);
            await Wait(0.6f);
            await Shot("h5_armazem");
            hud.CloseAll();
            var armor = sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Shop.Count > 0);
            p.X = armor.X + 1.4f; p.Z = armor.Z + 1.4f;
            hud.ShowNpc(armor);
            hud.GetType().GetMethod("CloseNpcMode", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(hud, null);
            hud.ShopWin.Visible = true; hud.InvWin.Visible = true; hud.RefreshInventory();
            await Wait(0.6f);
            await Shot("h6_loja");
            hud.CloseAll();
            var master = sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.SkillClass == 6);
            p.X = master.X + 1.4f; p.Z = master.Z + 1.4f;
            hud.ShowNpc(master);
            hud.GetType().GetMethod("CloseNpcMode", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(hud, null);
            hud.MasterWin.Visible = true; hud.RefreshMaster();
            await Wait(0.6f);
            await Shot("h7_mestre");
            hud.CloseAll();
            hud.ToggleMap();
            await Wait(0.6f);
            await Shot("h8_mapa");
            hud.CloseAll();
            var captain = sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Role == "travel");
            p.X = captain.X + 1.4f; p.Z = captain.Z + 1.4f;
            hud.ShowNpc(captain);
            hud.GetType().GetMethod("OpenPortal", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(hud, null);
            await Wait(0.6f);
            await Shot("h9_navio");
            hud.CloseAll();
            hud.Escape();
            await Wait(0.4f);
            await Shot("h10_sistema");
            hud.CloseAll();
            hud.SettingsWin.Visible = true;
            await Wait(0.4f);
            await Shot("h11_opcoes");
            if (hud.SettingsWin.FindChildren("*", "TabContainer", true, false).FirstOrDefault() is TabContainer tc) tc.CurrentTab = 1;
            await Wait(0.4f);
            await Shot("h12_atalhos");
            Quit(0);
        }
    }
}
