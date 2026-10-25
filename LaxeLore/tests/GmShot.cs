using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>
    /// Comandos de GM pelo chat (como o jogador digita) e visita aos 7 mapas só de GM, com captura de cada um.
    ///   xvfb-run godot --rendering-driver vulkan -s tests/GmShot.cs
    /// </summary>
    public partial class GmShot : SceneTree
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

        WorldView World() => Root.GetChildren().OfType<WorldView>().FirstOrDefault(w => IsInstanceValid(w) && !w.IsQueuedForDeletion());

        void Chat(WorldView w, string text)
            => typeof(Hud).GetMethod("SendChat", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(w.Hud, new object[] { text });

        public override void _Initialize() => CallDeferred(nameof(Run));

        async void Run()
        {
            await Wait(0.2f);
            var game = Game.I;
            var db = game.Db;
            var g = db.Genders["man"];
            var c = Character.Create(db, "Mestre", "man", 1, g.Faces[0], g.Hairs[0]);
            game.Current = c;
            Root.AddChild(GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>());
            await Wait(1.5f);
            var w = World();
            Chat(w, "/ajuda");
            Chat(w, "/full");
            Chat(w, "/deus");
            await Wait(0.5f);
            Check(c.Level == db.MaxLevel && w.Sim.Player.God, "/full e /deus pelo chat");
            w.Rig.Dist = 9; w.Rig.Pitch = Mathf.DegToRad(-30);
            await Shot("gm0_ajuda");
            foreach (var m in db.Maps.Values.Where(m => m.GmOnly).OrderBy(m => m.Id))
            {
                Chat(World(), $"/ir {m.Id}");
                await Wait(4f);
                w = World();
                Check(w != null && w.Sim.Map.Id == m.Id && w.Sim.Grid.Walkable(w.Sim.Player.X, w.Sim.Player.Z), $"/ir {m.Id} → {m.Name}");
                int nm = w?.Sim.Entities.Values.OfType<MonsterEntity>().Count() ?? 0;
                Check(nm >= 15, $"   {nm} monstros no mapa");
                if (w == null) break;
                w.Rig.Dist = 8; w.Rig.Pitch = Mathf.DegToRad(-40);
                await Wait(1.5f);
                await Shot($"gm_{m.Id}");
            }
            Chat(World(), "/ir mioden");
            await Wait(4f);
            Check(World()?.Sim.Map.Id == 40006, "/ir mioden (volta para um mapa normal)");
            GD.Print($"\nRESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
            Quit(fails == 0 ? 0 : 1);
        }
    }
}
