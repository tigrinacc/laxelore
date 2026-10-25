using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>
    /// Evolução de classe no mestre de skills e personagem "full" (capturas em screenshots/p*.png):
    ///   xvfb-run godot --rendering-driver vulkan -s tests/PromoteShot.cs
    /// </summary>
    public partial class PromoteShot : SceneTree
    {
        int fails;
        void Check(bool ok, string what) { GD.Print((ok ? "  OK    " : "  FALHA ") + what); if (!ok) fails++; }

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

        static void CloseNpcMode(Hud hud) =>
            hud.GetType().GetMethod("CloseNpcMode", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(hud, null);

        async void Run()
        {
            await Wait(0.2f);
            var game = Game.I;
            var db = game.Db;

            // --- Knight nível 20 no mestre da própria classe
            var c = Character.Create(db, "Evolui", "man", 5, db.Genders["man"].Faces[1], db.Genders["man"].Hairs[2], 4);
            c.Level = 20; c.Gold = 50000;
            c.QuestDone.Add(20020);   // exame de evolução (quest; o Knight faz o do Fighter) já feito
            c.MapId = 40006;          // mestres de classe ficam em Mioden (cliente 2008)
            game.Current = c;
            var world = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(world);
            await Wait(1.5f);
            var sim = world.Sim;
            var hud = world.Hud;
            var p = sim.Player;
            var master = sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Role == "skill" && n.Def.SkillClass == 5);
            p.X = master.X + 1.4f; p.Z = master.Z + 1.4f; p.Y = world.Grid.HeightAt(p.X, p.Z);
            hud.ShowNpc(master);
            await Wait(1.2f);
            await Shot("p1_mestre_evoluir");
            var btn = hud.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text.StartsWith("Evoluir"));
            Check(btn != null && !btn.Disabled, $"opção \"{btn?.Text}\" no mestre {master.Def.Name}");
            btn?.EmitSignal(BaseButton.SignalName.Pressed);
            await Wait(0.8f);
            Check(c.ClassId == 13, $"evoluiu para {c.Class(db).Name}");
            var btn2 = hud.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text.StartsWith("Evoluir") && b.IsVisibleInTree());
            Check(btn2 != null && btn2.Disabled, $"próxima evolução bloqueada: \"{btn2?.Text}\"");
            await Shot("p2_evoluiu");
            hud.CloseAll();
            hud.ShowNpc(master);
            CloseNpcMode(hud);
            hud.MasterWin.Visible = true; hud.RefreshMaster();
            await Wait(0.6f);
            await Shot("p3_mestre_camada3");
            hud.CloseAll();
            hud.Toggle(hud.CharWin);
            await Wait(0.5f);
            await Shot("p4_ficha_templar");
            world.QueueFree();
            await Wait(0.5f);

            // --- personagem full
            var f = Character.Create(db, "Full", "woman", 6, db.Genders["woman"].Faces[0], db.Genders["woman"].Hairs[1], 2);
            FullCharacter.Apply(db, f);
            game.Current = f;
            var w2 = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w2);
            await Wait(2.0f);
            w2.Rig.Dist = 5; w2.Rig.Pitch = Mathf.DegToRad(-15);
            w2.Hud.Toggle(w2.Hud.InvWin);
            w2.Hud.Toggle(w2.Hud.CharWin);
            await Wait(1.0f);
            await Shot("p5_full_ficha");
            w2.Hud.CloseAll();
            w2.Hud.ToggleSkills();
            await Wait(0.6f);
            await Shot("p6_full_skills");
            w2.Hud.CloseAll();
            await Wait(0.3f);
            await Shot("p7_full_mundo");
            Check(w2.Sim.Player.Hp > 0 && w2.Sim.Player.Sheet.MaxHp > 0, $"full no mundo: HP {w2.Sim.Player.Sheet.MaxHp:0}, MP {w2.Sim.Player.Sheet.MaxMp:0}");
            GD.Print($"\nRESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
            Quit(fails == 0 ? 0 : 1);
        }
    }
}
