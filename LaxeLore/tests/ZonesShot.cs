using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Nível alto (PROJETO): Guardião dos Abismos em Mioden, janela de zonas, Catacumbas com elites tingidas e itens novos. Capturas em screenshots/zones_*.png.</summary>
    public partial class ZonesShot : SceneTree
    {
        int fails;
        void Check(bool ok, string what) { GD.Print((ok ? "  OK    " : "  FALHA ") + what); if (!ok) fails++; }
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/{n}.png"); }
        public override void _Initialize() => CallDeferred(nameof(Run));

        async void Run()
        {
            try { await Body(); }
            catch (System.Exception e) { GD.PrintErr(e.ToString()); Quit(1); }
        }

        async Task Body()
        {
            await Wait(0.2f);
            var game = Game.I; var db = game.Db;
            var c = Character.Create(db, "Explorador", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[1], 2);
            FullCharacter.Apply(db, c);
            c.Level = 75;
            c.Equip.Clear();
            foreach (var id in FullCharacter.BestGear(db, db.Classes[1], 75)) c.Equip[db.Item(id).Slot] = id;
            c.Inventory.Clear();
            foreach (var id in db.Items.Values.Where(i => i.Tint != null && i.Slot == "weapon" && i.Kind == "one-hand axe").OrderBy(i => i.ReqLevel).Select(i => i.Id).Take(12)) c.Inventory.Add(id);
            c.MapId = 40006;
            game.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2.5f);
            var sim = w.Sim;
            var guard = sim.Entities.Values.OfType<NpcEntity>().FirstOrDefault(n => n.Def.Id == 49901);
            Check(guard != null, "Guardião dos Abismos em Mioden");
            sim.Player.X = guard.X + 1.4f; sim.Player.Z = guard.Z + 1.4f;
            w.Hud.ShowNpc(guard);
            await Wait(1.0f);
            await Shot("zones_0_guardiao");
            var shopBtn = w.Hud.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text == "Loja");
            Check(shopBtn != null, "guardião tem loja");
            shopBtn?.EmitSignal(BaseButton.SignalName.Pressed);
            await Wait(0.8f);
            Check(w.Hud.ShopWin.Visible, "loja de nível alto aberta");
            await Shot("zones_0b_loja");
            w.Hud.CloseNpcWindows();
            w.Hud.ShowNpc(guard);
            await Wait(0.6f);
            var btn = w.Hud.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text == "Zonas de nível alto");
            Check(btn != null, "guardião oferece \"Zonas de nível alto\"");
            btn?.EmitSignal(BaseButton.SignalName.Pressed);
            await Wait(0.6f);
            Check(w.Hud.ZonesOpen, "janela de zonas aberta");
            var zb = w.Hud.ZonesWin.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.Text.Contains("nível")).ToList();
            Check(zb.Count == 8 && zb.Count(b => !b.Disabled) == 3, $"{zb.Count} zonas, {zb.Count(b => !b.Disabled)} liberadas no nível 75");
            await Shot("zones_1_janela");
            zb.First(b => b.Text.StartsWith("Catacumbas — 1º")).EmitSignal(BaseButton.SignalName.Pressed);
            await Wait(0.3f);
            Check(c.MapId == 40004, "foi para as Catacumbas");
            foreach (var n in Root.GetChildren().OfType<WorldView>()) n.QueueFree();
            await Wait(0.8f);

            game.Current = c;
            w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(3.0f);
            sim = w.Sim;
            Check(sim.Map.Id == 40004, "mundo das Catacumbas carregado");
            sim.GmInvisible = true;
            var elite = sim.Entities.Values.OfType<MonsterEntity>().OrderBy(m => m.Dist(sim.Player)).First();
            Check(elite.Def.Elite && elite.Def.Level >= 70, $"elite perto: {elite.Def.Name} nv {elite.Def.Level}");
            sim.Player.X = elite.X + 2.2f; sim.Player.Z = elite.Z + 1.2f; sim.Player.Y = w.Grid.HeightAt(sim.Player.X, sim.Player.Z);
            await Wait(1.2f);
            int tinted = w.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Count(mi => mi.Mesh != null && mi.GetSurfaceOverrideMaterial(0) is StandardMaterial3D);
            Check(tinted > 0, $"{tinted} malhas tingidas (elites e equipamento)");
            w.Rig.Dist = 5.5f; w.Rig.Pitch = Mathf.DegToRad(-20);
            await Wait(0.8f);
            await Shot("zones_2_catacumbas");
            w.Hud.Toggle(w.Hud.InvWin);
            await Wait(0.6f);
            await Shot("zones_3_itens");
            GD.Print($"RESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
            Quit(fails == 0 ? 0 : 1);
        }
    }
}
