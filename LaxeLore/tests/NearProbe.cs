using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Diagnóstico: NPCs perto de outro (nome) com a altura da grade; foto de cima. Args: mapa nome raio [yaw pitch dist].</summary>
    public partial class NearProbe : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var a = OS.GetCmdlineUserArgs();
            var db = Game.I.Db;
            var c = Character.Create(db, "P", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            c.MapId = int.Parse(a[0]); c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            w.SetHour(12);
            var sim = w.Sim; var p = sim.Player; sim.GmInvisible = true;
            var center = sim.Entities.Values.OfType<NpcEntity>().First(n => n.Def.Name.Contains(a[1]) || n.Def.Id.ToString() == a[1]);
            float r = float.Parse(a[2]);
            foreach (var n in sim.Entities.Values.OfType<NpcEntity>().Where(n => n.Dist(center) < r).OrderBy(n => n.Dist(center)))
            {
                var cell = w.Grid.CellOf(n.X, n.Z);
                GD.Print($"{n.Def.Name} <{n.Def.Title}> id={n.Def.Id} pos=({n.X:0.0},{n.Z:0.0}) cell={cell.x},{cell.y} y={n.Y:0.00} grid={w.Grid.HeightAt(n.X, n.Z):0.00} walk={w.Grid.Walkable(n.X, n.Z)}");
            }
            p.X = center.X; p.Z = center.Z; p.Y = center.Y; p.Visible = false;
            w.Rig.Yaw = a.Length > 3 ? Mathf.DegToRad(float.Parse(a[3])) : 0;
            w.Rig.Pitch = a.Length > 4 ? Mathf.DegToRad(float.Parse(a[4])) : Mathf.DegToRad(-35);
            w.Rig.Dist = a.Length > 5 ? float.Parse(a[5]) : 18;
            await Wait(2f);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng("res://screenshots/near.png");
            Quit();
        }
    }
}
