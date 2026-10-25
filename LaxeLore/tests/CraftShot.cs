using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Coleta e criação no cliente: planta no chão, barra de coleta, Artesão e janela de criação. Capturas em screenshots/craft_*.png.</summary>
    public partial class CraftShot : SceneTree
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
            var c = Character.Create(db, "Artesã", "woman", 4, db.Genders["woman"].Faces[1], db.Genders["woman"].Hairs[2], 3);
            c.MapId = 40001;
            var isl = db.Maps[40001];
            var area = isl.Collect.First(a => db.Collects[a.Collect].Item.StartsWith("5317"));
            c.X = area.X1 + 2.5f; c.Z = -(area.Y1 + 0.5f);
            game.Current = c;
            Root.AddChild(GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>());
            await Wait(2.5f);
            var w = Root.GetChildren().OfType<WorldView>().First();
            var sim = w.Sim;
            var node = sim.Entities.Values.OfType<CollectNode>().OrderBy(n => n.Dist(sim.Player)).First();
            sim.Player.X = node.X + 1.0f; sim.Player.Z = node.Z + 0.6f; sim.Player.Y = w.Grid.HeightAt(sim.Player.X, sim.Player.Z);
            w.Rig.Dist = 4.5f; w.Rig.Pitch = Mathf.DegToRad(-22);
            await Wait(1.0f);
            await Shot("craft_0_planta");
            sim.CmdInteract(node.Id);
            await Wait(2.5f);
            Check(sim.Player.Action == "collect" && w.Hud.GetChildren().Count > 0, "coletando");
            await Shot("craft_1_coletando");
            for (int i = 0; i < 200 && sim.Player.Action == "collect"; i++) await Wait(0.1f);
            Check(c.Inventory.Any(x => x.StartsWith("5317")), $"coletou: {string.Join(", ", c.Inventory.Where(x => x.StartsWith("5317")).Select(x => db.Item(x).Name))}");
            w.QueueFree();
            await Wait(0.5f);

            // --- Artesão em Mioden
            c.MapId = 40006; c.Gold = 30000;
            for (int i = 0; i < 5; i++) c.Inventory.Add("5317010");
            foreach (var id in new[] { "5313001", "5316001", "5316001", "5316001", "5310001", "5310011" }) c.Inventory.Add(id);
            var oldW = db.Items.Values.First(i => i.Slot == "weapon" && i.ReqLevel >= 8 && i.ReqLevel <= 30).Id;
            c.Inventory.Add(oldW);
            w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2.5f);
            sim = w.Sim;
            var dash = sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Role == "craft");
            sim.Player.X = dash.X + 1.4f; sim.Player.Z = dash.Z + 1.4f;
            w.Hud.ShowNpc(dash);
            await Wait(1.0f);
            var btn = w.Hud.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text == "Criar itens");
            Check(btn != null, "Artesão oferece \"Criar itens\"");
            btn?.EmitSignal(BaseButton.SignalName.Pressed);
            await Wait(0.8f);
            Check(w.Hud.CraftOpen, "janela de criação aberta");
            await Shot("craft_2_elementos");
            var hud = w.Hud;
            var t = typeof(Hud);
            void Set(string f, int v) => t.GetField(f, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(hud, v);
            Set("craftCat", 0); Set("craftSel", 0); hud.RefreshCraft();
            await Wait(0.3f);
            await Shot("craft_3_tecnica");
            Check(sim.CmdLearnTech(80101) == "", "aprendeu decompor até 40");
            Set("craftCat", 2); Set("craftSel", 0); hud.RefreshCraft();
            await Wait(0.4f);
            await Shot("craft_4_armas");
            Check(sim.CmdCraft(10101) == "", "criou Espada do Aprendiz pela regra");
            Set("craftCat", 5); Set("craftSel", 1); hud.RefreshCraft();
            await Wait(0.4f);
            await Shot("craft_5_culinaria");
            Check(sim.CmdCraft(99001) == "", "fez o chá");
            int idx = c.Inventory.IndexOf(oldW);
            Check(sim.CmdDecompose(idx) == "", "decompôs a arma");
            hud.RefreshInventory();
            await Wait(0.4f);
            await Shot("craft_6_inventario");
            // --- refino no Christopher
            hud.CloseAll();
            var chris = sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Role == "intensify");
            hud.ShowNpc(chris);
            await Wait(0.6f);
            var rb = hud.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text == "Refinar");
            Check(rb != null, "Christopher oferece \"Refinar\"");
            rb?.EmitSignal(BaseButton.SignalName.Pressed);
            await Wait(0.5f);
            var sw = db.Items.Values.First(i => i.Slot == "weapon" && i.Kind == "one-hand sword" && i.ReqLevel >= 15);
            c.Inventory.Add(sw.Id);
            foreach (var (m, n) in db.RefineMats["1:1"]) for (int k = 0; k < n; k++) c.Inventory.Add(m);
            hud.RefreshInventory();
            t.GetMethod("SetAgingItem", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(hud, new object[] { "inv:" + c.Inventory.IndexOf(sw.Id) });
            await Wait(0.4f);
            await Shot("craft_7_refino");
            t.GetMethod("DoAging", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(hud, null);
            await Wait(0.5f);
            Check(c.Inventory.Contains(sw.Id + "+1.1"), "refinou a espada para +1 pela janela");
            Check(hud.AgingResWin != null && hud.AgingResWin.Visible, "janela de resultado do refino aberta");
            await Shot("craft_8_refinado");
            // --- desgaste: arma quebrada e luvas gastas, conserto no ferreiro
            hud.CloseAll();
            foreach (var slot in new[] { "weapon", "arms" })
                if (c.Equip.TryGetValue(slot, out var eid)) sim.Wear(sim.Player, slot, slot == "weapon" ? 999 : LaxeLore.Core.Rules.ItemRef.Durability(db, eid).max - 1);
            hud.RefreshWear();
            await Wait(0.5f);
            await Shot("craft_9_desgaste");
            var smith = sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Role == "weapon");
            hud.ShowNpc(smith);
            await Wait(0.6f);
            var fix = hud.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text.StartsWith("Consertar"));
            Check(fix != null, $"ferreiro {smith.Def.Name} oferece \"{fix?.Text}\"");
            await Shot("craft_10_ferreiro");
            fix?.EmitSignal(BaseButton.SignalName.Pressed);
            await Wait(0.4f);
            Check(sim.RepairAllCost() == 0 && !LaxeLore.Core.Rules.ItemRef.Broken(db, c.Equip["weapon"]), "consertou tudo");
            // --- barra de combate
            hud.CloseAll();
            sim.Player.Gauge = 340;
            hud.RefreshGauge();
            await Wait(0.4f);
            await Shot("craft_11_barra");
            Check(sim.CmdGauge(12002) == "" && sim.Player.Lamps == 0, "usou Velocidade da Luz com 3 lâmpadas");
            GD.Print($"\nRESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
            Quit(fails == 0 ? 0 : 1);
        }
    }
}
