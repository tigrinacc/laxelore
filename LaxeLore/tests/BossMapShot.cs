using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Chefes no mapa: Ilha dos Espíritos com o mapa aberto (um chefe vivo e outro morto). screenshots/bossmap.png</summary>
    public partial class BossMapShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var g = db.Genders["man"];
            var c = Character.Create(db, "Mapa", "man", 1, g.Faces[0], g.Hairs[0]);
            c.MapId = 40001; c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            var sim = w.Sim;
            var bosses = sim.Entities.Values.OfType<MonsterEntity>().Where(m => m.Def.IsBoss).ToList();
            GD.Print("chefes: " + string.Join(", ", bosses.Select(b => $"{b.Def.Name} ({(int)b.X},{(int)-b.Z})")));
            var p = sim.Player;
            // perto de um chefe (para aparecer no minimapa) e o outro derrotado
            var near = bosses.First();
            p.X = near.X + 25; p.Z = near.Z; p.Y = w.Grid.HeightAt(p.X, p.Z);
            if (bosses.Count > 1) { sim.Player.Target = bosses[1]; sim.CmdGm("/matar"); }
            await Wait(0.5f);
            w.Hud.ToggleMap();
            await Wait(0.8f);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng("res://screenshots/bossmap.png");
            Quit();
        }
    }
}
