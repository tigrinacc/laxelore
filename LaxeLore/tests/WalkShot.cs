using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Capturas ao longo de uma linha de células (afundar no chão): -s tests/WalkShot.cs -- mapa x0 y0 x1 y1 n [yaw]. screenshots/walk_*.png</summary>
    public partial class WalkShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var a = OS.GetCmdlineUserArgs().Select(float.Parse).ToArray();
            var db = Game.I.Db;
            var g = db.Genders["woman"];
            var c = Character.Create(db, "Passo", "woman", 4, g.Faces[0], g.Hairs[0]);
            c.MapId = (int)a[0]; c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            int n = (int)a[5];
            w.Rig.Dist = a.Length > 7 ? a[7] : 4.5f; w.Rig.Pitch = Mathf.DegToRad(a.Length > 8 ? a[8] : -8); w.Rig.Yaw = Mathf.DegToRad(a.Length > 6 ? a[6] : 90);
            for (int i = 0; i < n; i++)
            {
                float f = n == 1 ? 0 : i / (float)(n - 1);
                int cx = (int)Mathf.Round(a[1] + (a[3] - a[1]) * f), cy = (int)Mathf.Round(a[2] + (a[4] - a[2]) * f);
                var cc = w.Grid.CellCenter(cx, cy);
                var p = w.Sim.Player;
                p.X = cc.x; p.Z = cc.z; p.Y = w.Grid.HeightAt(p.X, p.Z);
                await Wait(0.5f);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/walk_{i:00}.png");
                GD.Print($"walk_{i:00} {cx},{cy} y={p.Y:0.00} walk={w.Grid.WalkableCell(cx, cy)}");
            }
            Quit();
        }
    }
}
