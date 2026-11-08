using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Sistemas de 2008 no cliente: memória de teleporte (V), aba Transformação, transformação no mundo,
    /// mascote e combinação. Capturas em screenshots/memory_*.png.</summary>
    public partial class MemoryShot : SceneTree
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
            var c = Character.Create(db, "Viajante", "woman", 4, db.Genders["woman"].Faces[1], db.Genders["woman"].Hairs[2], 3);
            c.Level = 30; c.MapId = 40002; c.X = 0; c.Z = 0;
            c.Skills[Simulation.SkillPetControl] = 5; c.Skills[Simulation.SkillCombination] = 3;
            for (int i = 0; i < 3; i++) c.Inventory.Add(Simulation.ItemWarpGo);
            for (int i = 0; i < 2; i++) c.Inventory.Add(Simulation.ItemDisguise);
            for (int i = 0; i < 6; i++) c.Inventory.Add("5161001");
            for (int i = 0; i < 3; i++) c.Inventory.Add("5111011");
            c.Inventory.Add(Simulation.ItemMemOrb);
            game.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2.5f);
            var sim = w.Sim;
            Check(sim.CmdWarpSave(0) == "" && sim.CmdWarpSave(2) == "", "guardou dois lugares");
            w.Hud.ToggleWarp();
            await Wait(0.6f);
            Check(w.Hud.WarpWin.Visible, "janela da memória aberta (V)");
            await Shot("memory_1_teleporte");
            w.Hud.ToggleWarp();

            // memoriza o monstro mais perto e abre a aba Transformação
            var m = sim.Entities.Values.OfType<MonsterEntity>().Where(x => Simulation.Foe(x) && !x.Def.IsBoss && x.Def.Level <= c.Level).OrderBy(x => x.Dist(sim.Player)).First();
            sim.Player.X = m.X + 2; sim.Player.Z = m.Z; sim.Player.Y = m.Y; sim.Player.Target = m;
            sim.CmdUseItem(c.Inventory.IndexOf(Simulation.ItemMemOrb));
            Check(c.Memorized.Count == 1, $"memorizou {m.Def.Name}");
            sim.Player.Target = null;
            w.Hud.ToggleSkillTree();
            await Wait(0.3f);
            w.Hud.SkillInfoTab(1);
            await Wait(1.2f);
            await Shot("memory_2_aba_transformacao");
            Check(sim.CmdDisguise(c.Memorized[0]) == "" && sim.Disguise != null, $"transformou-se em {sim.Disguise?.Name}");
            w.Hud.ToggleSkillTree();
            w.Rig.Dist = 6f; w.Rig.Pitch = Mathf.DegToRad(-20);
            await Wait(1.5f);
            await Shot("memory_3_transformado");
            sim.CmdUndisguise();
            Check(sim.CmdCallPet(c.Memorized[0]) == "" && sim.Pet != null, "chamou o mascote");
            await Wait(2.0f);
            await Shot("memory_4_mascote");
            w.Hud.ToggleSkillTree();
            await Wait(0.2f);
            w.Hud.SkillInfoTab(2);
            await Wait(0.8f);
            await Shot("memory_5_combinacao");
            // PvP de 2008: pedido de duelo, resposta, pontos PK e Orbe da Vida
            w.Hud.CloseAll();
            w.Hud.OpenDuelRequest("Beta");
            await Wait(0.6f);
            await Shot("memory_6_pedido_duelo");
            w.Hud.CloseAll();
            w.Hud.ShowDuelAsk(new LaxeLore.Core.Net.OnlineClient.Ask { Kind = "duel", From = "Beta", Rules = new Simulation.DuelRules { Time = 180, Wins = 2, Mode = "bet", Bet = 1000 } });
            c.PkPoints = 9;
            sim.NetDuelEnd(1, "normal", 0, "Beta");
            Check(c.PkPoints == 0 && c.Inventory.Contains(Simulation.ItemLifeOrb) && c.DuelWins == 1, "10º ponto PK: ganhou um Orbe da Vida");
            await Wait(0.6f);
            await Shot("memory_7_resposta_duelo");
            c.PkPoints = 6;
            sim.CmdUseItem(c.Inventory.IndexOf(Simulation.ItemLifeOrb));
            Check(sim.LastLifeOrb.Count >= 1 && c.Inventory.Contains(Simulation.ItemLifeOrbBroken), $"Orbe da Vida: {sim.LastLifeOrb.Count} itens");
            await Wait(0.8f);
            await Shot("memory_8_orbe_da_vida");
            GD.Print(fails == 0 ? "RESULTADO: PASSOU" : $"RESULTADO: {fails} falhas");
            Quit(fails);
        }
    }
}
