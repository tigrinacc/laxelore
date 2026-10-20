using System.Threading.Tasks;
using Godot;
namespace LaxeLore.Tests
{
    public partial class IntroShot : SceneTree
    {
        async Task Wait(float s){ ulong t0=Time.GetTicksMsec(); while(Time.GetTicksMsec()-t0<s*1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        async Task Shot(string n){ await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://screenshots")); Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/{n}.png"); GD.Print("shot ",n); }
        public override void _Initialize()=>CallDeferred(nameof(Run));
        async void Run()
        {
            var root=new Node3D(); Root.AddChild(root);
            foreach(var n in new[]{"Intro_MAP","Intro_ground","Intro_sky","Intro_Pos","Intro_Camera"})
            { var s=GD.Load<PackedScene>($"res://assets/intro/{n}.glb").Instantiate<Node3D>(); s.Name=n; root.AddChild(s); ModelKit.FixMaterials(s); GD.Print("loaded ",n); }
            root.AddChild(new DirectionalLight3D{RotationDegrees=new Vector3(-50,30,0)});
            root.AddChild(new WorldEnvironment{Environment=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new Color(0.3f,0.6f,0.85f),AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new Color(0.6f,0.6f,0.6f)}});
            var camNode=root.FindChild("font01_Camera01",true,false) as Node3D;
            var cam=new Camera3D{Fov=45,Far=3000}; root.AddChild(cam); cam.Current=true;
            cam.GlobalTransform=camNode.GlobalTransform.Orthonormalized();
            await Wait(0.3f); await Shot("intro_select");
            var nw=(root.FindChild("Dummy_ch_new",true,false) as Node3D).GlobalTransform;
            GD.Print("new basis ", nw.Basis.Orthonormalized());
            cam.GlobalPosition=nw.Origin+new Vector3(0,1.3f,4.5f); cam.LookAt(nw.Origin+Vector3.Up*0.9f, Vector3.Up); await Wait(0.3f); await Shot("intro_new_a");
            cam.GlobalPosition=nw.Origin+new Vector3(0,1.3f,-4.5f); cam.LookAt(nw.Origin+Vector3.Up*0.9f, Vector3.Up); await Wait(0.3f); await Shot("intro_new_b");
            Quit();
        }
    }
}
