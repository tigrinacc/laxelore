using System.Linq;
using Godot;
namespace LaxeLore.Tests
{
    /// <summary>Vista de cima (ortográfica) do terreno do mapa: -s tests/TopDown.cs -- Pasta [semObjetos]</summary>
    public partial class TopDown : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            var a = OS.GetCmdlineUserArgs();
            var map = GD.Load<PackedScene>($"res://assets/maps/{a[0]}.glb").Instantiate<Node3D>();
            Root.AddChild(map);
            if (a.Contains("x")) { var o = map.FindChild("Objects", true, false) as Node3D; if (o != null) o.Visible = false; }
            bool nolod = a.Contains("semlod");
            if (nolod) foreach (var m in map.FindChild("Terrain", true, false).FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) m.LodBias = 1000;
            var aabb = new Aabb(); bool first = true;
            foreach (var m in map.FindChild("Terrain", true, false).FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.Mesh != null))
            { var b = m.GlobalTransform * m.GetAabb(); aabb = first ? b : aabb.Merge(b); first = false; }
            Root.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = 1 } });
            var cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = Mathf.Max(aabb.Size.X, aabb.Size.Z), Far = 5000 };
            Root.AddChild(cam);
            var c = aabb.GetCenter();
            cam.Position = new Vector3(c.X, aabb.End.Y + 100, c.Z);
            GD.Print($"BOUNDS {c.X - cam.Size / 2} {c.Z - cam.Size / 2} {cam.Size}");
            cam.RotationDegrees = new Vector3(-90, 0, 0);
            for (int i = 0; i < 20; i++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/top_{a[0]}{(nolod ? "_semlod" : "")}.png");
            Quit();
        }
    }
}
