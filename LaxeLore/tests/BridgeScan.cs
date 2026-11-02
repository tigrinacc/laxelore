using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Procura pontes/plataformas: malhas compridas e chatas cujo topo fica acima da grade embaixo. Args: mapa.</summary>
    public partial class BridgeScan : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var a = OS.GetCmdlineUserArgs();
            var db = Game.I.Db;
            var c = Character.Create(db, "B", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            c.MapId = int.Parse(a[0]); c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(1.5f);
            foreach (var mi in w.MapGeoms.OfType<MeshInstance3D>())
            {
                if (mi.Mesh == null) continue;
                bool opaque = Enumerable.Range(0, mi.Mesh.GetSurfaceCount()).All(i => (mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh.SurfaceGetMaterial(i)) is not BaseMaterial3D m || m.Transparency == BaseMaterial3D.TransparencyEnum.Disabled);
                if (!opaque) continue;
                var bb = mi.GlobalTransform * mi.GetAabb();
                float len = Mathf.Max(bb.Size.X, bb.Size.Z), wid = Mathf.Min(bb.Size.X, bb.Size.Z);
                if (len < 10 || len > 80 || wid < 1.5f || bb.Size.Y > 8 || len < 2.2f * wid) continue;
                var ctr = bb.GetCenter();
                var cell = w.Grid.CellOf(ctr.X, ctr.Z);
                float gh = w.Grid.HeightAt(ctr.X, ctr.Z);
                if (bb.End.Y - gh < 1.0f) continue;
                // grade embaixo: quantas células no meio da ponte estão andáveis e muito abaixo do topo
                int low = 0, n = 0, blocked = 0;
                for (float t = 0.2f; t <= 0.8f; t += 0.1f)
                {
                    var p = bb.Size.X > bb.Size.Z ? new Vector3(bb.Position.X + bb.Size.X * t, 0, ctr.Z) : new Vector3(ctr.X, 0, bb.Position.Z + bb.Size.Z * t);
                    n++;
                    if (!w.Grid.Walkable(p.X, p.Z)) blocked++;
                    else if (bb.End.Y - w.Grid.HeightAt(p.X, p.Z) > 2.0f) low++;
                }
                if (low + blocked < n / 2) continue;
                GD.Print($"{mi.Name} {mi.GetParent()?.Name} centro célula {cell.x},{cell.y} topo {bb.End.Y:0.0} grade {gh:0.0} tam {bb.Size.X:0}x{bb.Size.Z:0}x{bb.Size.Y:0.0} baixo {low}/{n} bloq {blocked}");
            }
            Quit();
        }
    }
}
