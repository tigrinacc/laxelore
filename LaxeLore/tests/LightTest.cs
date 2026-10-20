using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Capturas de iluminação: modo original x dinâmico, dia/entardecer/noite, perto de NPCs e monstros.</summary>
    public partial class LightTest : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        async Task Shot(string n)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://screenshots"));
            Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/{n}.png");
            GD.Print("shot ", n);
        }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var c = Character.Create(db, "Luz", "woman", 6, db.Genders["woman"].Faces[2], db.Genders["woman"].Hairs[1]);
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(1.0f);
            var p = w.Sim.Player;
            // perto de um grupo de NPCs (mestres de skill)
            var npc = w.Sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Id == 42105);
            p.X = npc.X + 2.5f; p.Z = npc.Z + 2.0f; p.Y = w.Grid.HeightAt(p.X, p.Z);
            w.Rig.Dist = 9; w.Rig.Pitch = Mathf.DegToRad(-28); w.Rig.Yaw = Mathf.DegToRad(30);
            foreach (bool dyn in new[] { false })
            {
                w.Rig.S.DynamicLight = dyn;
                w.ApplyLightMode();
                for (int ph = 0; ph < 3; ph++)
                {
                    if (ph > 0 && dyn) break;
                    w.ApplyPeriod(ph);
                    await Wait(0.8f);
                    await Shot($"luz_{(dyn ? "dinamica" : "original")}_{new[] { "dia", "tarde", "noite" }[ph]}");
                }
            }
            // vila dos comerciantes
            var g = w.Sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Id == 41102);
            p.X = g.X + 3f; p.Z = g.Z + 4f; p.Y = w.Grid.HeightAt(p.X, p.Z);
            w.Rig.Dist = 11; w.Rig.Pitch = Mathf.DegToRad(-25); w.Rig.Yaw = Mathf.DegToRad(20);
            await Wait(1.2f);
            await Shot("luz_vila_npcs");
            // perto de monstros
            w.Rig.S.DynamicLight = false; w.ApplyLightMode(); w.ApplyPeriod(0);
            var mon = w.Sim.Entities.Values.OfType<MonsterEntity>().OrderBy(m => m.Dist(p)).First();
            p.X = mon.X + 2f; p.Z = mon.Z + 1f; p.Y = w.Grid.HeightAt(p.X, p.Z);
            w.Rig.Dist = 7;
            await Wait(1.0f);
            await Shot("luz_original_monstros");
            w.Rig.Pitch = Mathf.DegToRad(-70); w.Rig.Dist = 5;
            await Wait(0.8f);
            await Shot("luz_original_cima");

            foreach (var mi in w.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().Where(m => m.Mesh is PlaneMesh).Take(3))
                GD.Print($"blob vis={mi.Visible} pos={mi.GlobalPosition} player={p.X},{p.Y},{p.Z} inside={mi.IsInsideTree()} top={mi.TopLevel}");
            Quit();
        }
    }
}
