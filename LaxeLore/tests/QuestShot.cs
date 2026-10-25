using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Quests no cliente: quadro do NPC, conversa, aceitar, rastreador, diário (L) e entrega. Capturas em screenshots/quest_*.png.</summary>
    public partial class QuestShot : SceneTree
    {
        int fails;
        void Check(bool ok, string what) { GD.Print((ok ? "  OK    " : "  FALHA ") + what); if (!ok) fails++; }
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/quest_{n}.png"); }
        public override void _Initialize() => CallDeferred(nameof(Run));

        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var g = db.Genders["woman"];
            var c = Character.Create(db, "Aprendiz", "woman", 1, g.Faces[0], g.Hairs[0]);
            c.MapId = 40006;
            Game.I.Current = c;
            var place = db.Maps[40006].Npcs.First(p => p.Npc == 41325);
            c.X = place.CellX + 2.5f; c.Z = -(place.CellY + 0.5f);
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2.5f);
            var sim = w.Sim;
            var nia = sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Id == 41325);
            await Wait(0.5f);
            await Shot("0_marca");
            sim.CmdInteract(nia.Id);
            await Wait(1.5f);
            Check(w.Hud.NpcWin.Visible && w.Hud.NpcQuestWin.Visible, "conversa com Nia mostra o quadro de quests");
            w.Hud.ShowQuestTalk(nia, db.Quests[10010]);
            await Wait(0.5f);
            await Shot("1_conversa");
            Check(sim.CmdQuestAccept(10010) == "", "aceitou a aula");
            w.Hud.ShowNpc(nia);
            await Wait(0.5f);
            await Shot("2_concluir");
            Check(sim.CmdQuestComplete(10010, 0) == "" && c.QuestDone.Contains(10010), "concluiu a aula");
            sim.CmdQuestAccept(10060); sim.CmdQuestComplete(10060);
            sim.CmdQuestAccept(10070); sim.Bump("use_skill", 1); sim.CmdQuestComplete(10070);
            Check(sim.CmdQuestAccept(10080) == "", "aceitou o teste dos espantalhos");
            w.Hud.CloseNpcWindows();
            await Wait(0.5f);
            w.Hud.RefreshQuests();
            w.Hud.ToggleQuests();
            await Wait(0.6f);
            await Shot("3_diario");
            Check(w.Hud.QuestWin.Visible, "diário de quests (L)");
            w.Hud.ToggleQuests();
            await Wait(0.4f);
            await Shot("4_rastreador");
            GD.Print($"\nRESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
            Quit(fails == 0 ? 0 : 1);
        }
    }
}
