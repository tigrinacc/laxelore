using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Ilha dos Espíritos Malignos: a normal (monstros originais, nível 5–23) e a cópia Infernal (zona alta, elites 40+).
    /// Capturas em screenshots/island_normal.png e island_infernal.png.</summary>
    public partial class IslandShot : SceneTree
    {
        int fails;
        void Check(bool ok, string what) { GD.Print((ok ? "  OK    " : "  FALHA ") + what); if (!ok) fails++; }
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/{n}.png"); }
        public override void _Initialize() => CallDeferred(nameof(Run));

        async void Run()
        {
            try
            {
                foreach (var (map, lv, name) in new[] { (50001, 12, "island_normal"), (60001, 45, "island_infernal") })
                {
                    foreach (var old in Root.GetChildren().OfType<WorldView>()) old.QueueFree();
                    await Frames(3);
                    var db = Game.I.Db; var g = db.Genders["man"];
                    var c = Character.Create(db, "Ilha", "man", 1, g.Faces[1], g.Hairs[2], 3);
                    c.Level = lv; c.MapId = map; c.X = -1; c.Z = -1;
                    Game.I.Current = c;
                    var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
                    Root.AddChild(w);
                    await Frames(40);
                    var mons = w.Sim.Entities.Values.OfType<MonsterEntity>().ToList();
                    var near = mons.OrderBy(m => m.Dist(w.Sim.Player)).Take(6).Select(m => $"{m.Def.Name} {m.Def.Level}").ToList();
                    GD.Print($"  {db.Maps[map].Name}: {mons.Count} monstros; perto: {string.Join(", ", near)}");
                    if (map == 50001) Check(mons.Count > 100 && mons.All(m => !m.Def.Elite && m.Def.Level <= 25), "ilha normal: monstros originais (até nível 25)");
                    else Check(mons.Count > 100 && mons.All(m => m.Def.Elite && m.Def.Level >= 40), "ilha Infernal: elites 40+");
                    var m0 = mons.OrderBy(m => m.Dist(w.Sim.Player)).First();
                    w.Sim.Player.X = m0.X + 4; w.Sim.Player.Z = m0.Z + 2;
                    await Frames(20);
                    await Shot(name);
                }
            }
            catch (System.Exception e) { GD.PrintErr(e.ToString()); fails++; }
            GD.Print(fails == 0 ? "RESULTADO: PASSOU" : $"RESULTADO: {fails} falhas");
            Quit(fails == 0 ? 0 : 1);
        }
    }
}
