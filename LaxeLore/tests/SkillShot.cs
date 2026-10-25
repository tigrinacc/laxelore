using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>
    /// Skills de 2008 no jogo: janela de skills de um Ranger evoluído, mestre vendendo livro, livro lido pelo
    /// inventário e skills usadas num monstro (com captura no meio da animação). Imprime OK/FALHA.
    ///   xvfb-run godot --rendering-driver vulkan -s tests/SkillShot.cs
    /// </summary>
    public partial class SkillShot : SceneTree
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
        }

        public override void _Initialize() => CallDeferred(nameof(Run));

        async void Run()
        {
            await Wait(0.2f);
            var game = Game.I;
            var db = game.Db;
            var g = db.Genders["woman"];
            var c = Character.Create(db, "Arqueira", "woman", 4, g.Faces[1], g.Hairs[2], 3);
            c.Level = 30; c.Gold = 200000;
            Check(c.Promote(db) == "", $"Ranger evolui para {c.Class(db).Name}");
            // aprende pelo mestre (compra o livro) até o nível 3 das skills de classe; passivas pelo livro no inventário
            foreach (var s in c.AvailableSkills(db).Where(s => !s.IsPassive).ToList())
                for (int i = 0; i < 3 && c.CanLearn(db, s) == ""; i++) c.Learn(db, s.Id);
            Check(c.Skills.Count(kv => db.Skills[kv.Key].Is2008 && !db.Skills[kv.Key].IsPassive) == 10, $"10 skills de classe aprendidas ({c.Skills.Count})");
            c.Inventory.Add(db.Skills[10116].At(1).Book);   // Bow Mastery 1
            c.Inventory.Add(db.Skills[10100].At(1).Book);   // Physical Training 1
            c.MapId = 40001;
            game.Current = c;
            var world = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(world);
            await Wait(1.5f);
            var sim = world.Sim; var hud = world.Hud; var p = sim.Player;
            float dmg0 = p.Sheet.DmgMax;
            int idx = c.Inventory.IndexOf(db.Skills[10116].At(1).Book);
            sim.CmdUseItem(idx);
            await Wait(0.2f);
            Check(c.Skills.TryGetValue(10116, out int bm) && bm == 1 && p.Sheet.DmgMax > dmg0, $"livro lido no inventário: Bow Mastery 1 (dano {dmg0} → {p.Sheet.DmgMax})");

            hud.Toggle(hud.InvWin);
            await Wait(0.6f);
            await Shot("k0_inventario_livro");
            hud.CloseAll();
            hud.ToggleSkills();
            await Wait(0.6f);
            await Shot("k1_skills_classe");
            // abas: 0 passivas, 1 classe, 2 segundo estágio
            hud.OpenSkillTab(2);
            await Wait(0.4f);
            await Shot("k2_skills_estagio2");
            hud.OpenSkillTab(0);
            await Wait(0.4f);
            await Shot("k3_skills_passivas");
            hud.CloseAll();

            // combate: Aimed Shot, Fatal Shot (sangramento), Arrow Shower (área), Battle Song (fortalecimento)
            var mon = sim.Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead).OrderBy(m => m.Dist(p)).First();
            p.X = mon.X + 4f; p.Z = mon.Z; p.Y = world.Grid.HeightAt(p.X, p.Z);
            world.Select(mon);
            world.Rig.Dist = 6; world.Rig.Yaw = Mathf.DegToRad(100); world.Rig.Pitch = Mathf.DegToRad(-18);
            mon.StunT = 30;
            float hp0 = mon.Hp;
            Check(sim.CmdSkill(10500, mon.Id) == "", "Aimed Shot lançada");
            await Wait(0.9f);
            await Shot("k4_aimed_shot");
            for (int i = 0; i < 20 && p.Action == "skill"; i++) await Wait(0.2f);
            Check(mon.Hp < hp0 || mon.Dead, $"Aimed Shot acertou ({hp0} → {mon.Hp})");
            p.Cooldowns.Clear(); p.Mp = p.Sheet.MaxMp;
            Check(sim.CmdSkill(10508, 0) == "", "Battle Song lançada");
            await Wait(0.8f);
            await Shot("k5_battle_song");
            for (int i = 0; i < 20 && p.Action == "skill"; i++) await Wait(0.2f);
            Check(p.Buffs.Any(b => b.SkillId == 10508), "Battle Song ativa (fortalecimento)");
            if (!mon.Dead)
            {
                p.Cooldowns.Clear(); p.Mp = p.Sheet.MaxMp;
                sim.CmdSkill(10506, mon.Id);
                await Wait(1.6f);
                await Shot("k6_arrow_shower");
            }
            GD.Print($"\nRESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
            Quit(fails == 0 ? 0 : 1);
        }
    }
}
