using System.Linq;
using Godot;
namespace LaxeLore.Tests
{
    /// <summary>Diagnóstico: lista todas as superfícies (malha, altura, transparência) numa coluna do mapa.  -s tests/RayProbe.cs -- Pasta x z</summary>
    public partial class RayProbe : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            var a = OS.GetCmdlineUserArgs();
            var map = GD.Load<PackedScene>($"res://assets/maps/{a[0]}.glb").Instantiate<Node3D>();
            Root.AddChild(map);
            float x = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture), z = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture);
            foreach (var m in map.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.Mesh != null))
            {
                var body = new StaticBody3D();
                body.AddChild(new CollisionShape3D { Shape = m.Mesh.CreateTrimeshShape() });
                body.SetMeta("src", m.GetPath().ToString());
                bool tr = false;
                for (int i = 0; i < m.Mesh.GetSurfaceCount(); i++) if (m.GetActiveMaterial(i) is BaseMaterial3D bm && bm.Transparency != BaseMaterial3D.TransparencyEnum.Disabled) tr = true;
                body.SetMeta("tr", tr); body.SetMeta("vis", m.IsVisibleInTree());
                m.AddChild(body);
            }
            for (int i = 0; i < 3; i++) await ToSignal(this, SceneTree.SignalName.PhysicsFrame);
            var space = map.GetWorld3D().DirectSpaceState;
            var from = new Vector3(x, 2000, z);
            var ex = new Godot.Collections.Array<Rid>();
            for (int k = 0; k < 12; k++)
            {
                var q = PhysicsRayQueryParameters3D.Create(from, new Vector3(x, -500, z));
                q.Exclude = ex; q.HitBackFaces = true;
                var h = space.IntersectRay(q);
                if (h.Count == 0) break;
                var co = (CollisionObject3D)h["collider"];
                GD.Print($"f={h["face_index"]} y={((Vector3)h["position"]).Y:0.00} n={((Vector3)h["normal"]).Y:0.00} tr={co.GetMeta("tr")} vis={co.GetMeta("vis")} {co.GetMeta("src")}");
                ex.Add((Rid)h["rid"]);
            }
            Quit();
        }
    }
}
