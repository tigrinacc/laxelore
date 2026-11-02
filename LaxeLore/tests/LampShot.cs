using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Luminárias à noite: entra no mapa, acha as malhas cuja textura contém o texto dado e fotografa a câmera
    /// do jogo perto de algumas. Args: mapa, texto da textura, [hora]. screenshots/lamp_{mapa}_{n}.png</summary>
    public partial class LampShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var a = OS.GetCmdlineUserArgs();
            int map = a.Length > 0 ? int.Parse(a[0]) : 40003;
            string key = (a.Length > 1 ? a[1] : "lamp").ToLowerInvariant();
            float hour = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 23;
            var db = Game.I.Db;
            var c = Character.Create(db, "Luz", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            c.MapId = map; c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2.5f);
            w.SetHour(hour);
            w.Sim.GmInvisible = true;
            var hits = w.MapGeoms.OfType<MeshInstance3D>().Where(m => m.Mesh != null && Enumerable.Range(0, m.Mesh.GetSurfaceCount())
                            .Any(i => (m.Mesh.SurfaceGetMaterial(i) as BaseMaterial3D)?.AlbedoTexture?.ResourcePath.ToLowerInvariant().Contains(key) == true))
                        .Select(m => m.GetAabb() is var bb ? m.GlobalTransform * bb.GetCenter() : m.GlobalPosition).ToList();
            foreach (var m in w.MapGeoms.OfType<MeshInstance3D>().Where(m => m.Mesh != null && Enumerable.Range(0, m.Mesh.GetSurfaceCount()).Any(i => (m.Mesh.SurfaceGetMaterial(i) as BaseMaterial3D)?.AlbedoTexture?.ResourcePath.ToLowerInvariant().Contains(key) == true)).Take(12))
                GD.Print("  M ", m.Name, " aabb ", m.GlobalTransform * m.GetAabb().GetCenter(), " size ", m.GetAabb().Size * m.GlobalTransform.Basis.Scale, " surf ", m.Mesh.GetSurfaceCount(), " ", string.Join(",", Enumerable.Range(0, m.Mesh.GetSurfaceCount()).Select(i => (m.Mesh.SurfaceGetMaterial(i) as BaseMaterial3D)?.AlbedoTexture?.ResourcePath.GetFile())));
            GD.Print($"LAMPS {key}: {hits.Count} acesas {w.Lamps?.Count}  luzes {w.FindChildren("*", "OmniLight3D", true, false).Count}");
            var p = w.Sim.Player;
            int n = 0;
            var targets = hits.Where((_, i) => i % System.Math.Max(1, hits.Count / 3) == 0).Take(3).ToList();
            var pts = System.Environment.GetEnvironmentVariable("LX_AT");
            if (!string.IsNullOrEmpty(pts))
                targets = pts.Split(';').Select(t => t.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray()).Select(f => new Vector3(f[0], f[1], f[2])).ToList();
            foreach (var h in targets)
            {
                p.X = h.X + 3.5f; p.Z = h.Z + 1.5f; p.Y = w.Grid.HeightAt(p.X, p.Z);
                await Wait(0.8f);
                var cam = new Camera3D { Fov = 55 };
                w.AddChild(cam);
                var off = System.Environment.GetEnvironmentVariable("LX_OFF") is string os && os != "" ? os.Split(",").Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray() : new[] { 4.5f, 0.5f, 4.5f };
                cam.GlobalPosition = h + new Vector3(off[0], off[1], off[2]);
                cam.LookAt(h, Vector3.Up);
                cam.MakeCurrent();
                await Wait(0.6f);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/lamp_{map}_{n++}.png");
                cam.QueueFree();
            }
            Quit();
        }
    }
}
