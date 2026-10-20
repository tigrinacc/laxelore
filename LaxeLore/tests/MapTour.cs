using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>
    /// Visita cada mapa (perto do porto ou do primeiro NPC) e tira duas capturas: perto e de cima.
    ///   xvfb-run godot --rendering-driver vulkan -s tests/MapTour.cs [-- 40001 40006]
    /// </summary>
    public partial class MapTour : SceneTree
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

        async void Run()
        {
            await Wait(0.2f);
            var game = Game.I;
            var db = game.Db;
            var only = OS.GetCmdlineUserArgs().Select(int.Parse).ToList();
            foreach (var m in db.Maps.Values.OrderBy(m => m.Id).Where(m => only.Count == 0 || only.Contains(m.Id)))
            {
                var c = Character.Create(db, "Tour", "woman", 6, db.Genders["woman"].Faces[0], db.Genders["woman"].Hairs[1], 2);
                c.MapId = m.Id;
                var grid = TerrainGrid.Load(System.IO.File.ReadAllBytes(ProjectSettings.GlobalizePath($"res://assets/maps/{m.Folder}.grid")));
                (float x, float z) at;
                if (m.Port != null) at = grid.CellCenter(m.Port.ArrivalX, m.Port.ArrivalY);
                else if (m.Npcs.Count > 0) at = grid.CellCenter(m.Npcs[0].CellX + 2, m.Npcs[0].CellY + 2);
                else
                {
                    // primeira célula andável perto do centro
                    int W = grid.Width, H = grid.Height;
                    at = grid.CellCenter(W / 2, H / 2);
                    for (int r = 0; r < W / 2 && !grid.Walkable(at.x, at.z); r += 2)
                        for (int k = 0; k < 8 && !grid.Walkable(at.x, at.z); k++)
                            at = grid.CellCenter(W / 2 + (int)(r * Mathf.Cos(k * 0.785f)), H / 2 + (int)(r * Mathf.Sin(k * 0.785f)));
                }
                c.X = at.x; c.Z = at.z;
                game.Current = c;
                var world = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
                Root.AddChild(world);
                await Wait(2.5f);
                var p = world.Sim.Player;
                Check(world.Sim.Map.Id == m.Id && grid.Walkable(p.X, p.Z), $"{m.Id} {m.Name}: {world.Sim.Entities.Values.OfType<NpcEntity>().Count()} NPCs, {world.Sim.Entities.Values.OfType<MonsterEntity>().Count()} monstros, chão {p.Y:0.0} m");
                world.Hud.CloseAll();
                world.Rig.Dist = 9; world.Rig.Pitch = Mathf.DegToRad(-25);
                await Wait(0.8f);
                await Shot($"map_{m.Id}_a");
                world.Rig.Dist = 60; world.Rig.Pitch = Mathf.DegToRad(-55);
                await Wait(0.8f);
                await Shot($"map_{m.Id}_b");
                world.QueueFree();
                await Wait(0.5f);
            }
            GD.Print($"\nRESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
            Quit(fails == 0 ? 0 : 1);
        }
    }
}
