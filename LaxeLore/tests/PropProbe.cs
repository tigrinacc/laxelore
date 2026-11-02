using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Diagnóstico: malhas e ossos de NPCs pelo nome (bigorna/caixa dos ferreiros). Captura screenshots/prop_N.png.</summary>
    public partial class PropProbe : SceneTree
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
            int k = 0;
            foreach (var n in sim.Entities.Values.OfType<NpcEntity>().Where(n => a.Skip(1).Any(x => n.Def.Name.Contains(x))))
            {
                p.X = n.X + Mathf.Sin(n.Facing) * 3f; p.Z = n.Z + Mathf.Cos(n.Facing) * 3f; p.Y = w.Grid.HeightAt(p.X, p.Z);
                w.Rig.Dist = 4.5f; w.Rig.Pitch = Mathf.DegToRad(-8); w.Rig.Yaw = n.Facing; p.Visible = false;
                await Wait(1.5f);
                var v = w.ViewOfPublic(n.Id) as ActorView;
                GD.Print($"== {n.Def.Name} model={n.Def.Model} anim={n.Anim} y={n.Y:0.00} grid={w.Grid.HeightAt(n.X, n.Z):0.00} modelY={v?.Model?.Position.Y:0.00}");
                if (v?.Model != null)
                {
                    foreach (var mi in v.Model.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
                    {
                        var bb = mi.GlobalTransform * mi.GetAabb();
                        var lc = v.GlobalTransform.AffineInverse() * bb.GetCenter();
                        GD.Print($"   mesh {mi.Name} skin={mi.Skin != null} y {bb.Position.Y:0.00}..{bb.End.Y:0.00} local({lc.X:0.00},{lc.Z:0.00}) size {bb.Size.X:0.00}x{bb.Size.Z:0.00}");
                    }
                    var sk = ModelKit.Skeleton(v.Model);
                    if (sk != null)
                        for (int i = 0; i < sk.GetBoneCount(); i++)
                        {
                            string bn = sk.GetBoneName(i);
                            var o = (sk.GlobalTransform * sk.GetBoneGlobalPose(i)).Origin;
                            var lo = v.GlobalTransform.AffineInverse() * o;
                            if (bn == "Bip01" || bn.Contains("Foot") || bn == "Bip01 Pelvis" || bn.Contains("Hand")) GD.Print($"   bone {bn} y={o.Y:0.00} local({lo.X:0.00},{lo.Z:0.00})");
                        }
                }
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/prop_{k++}.png");
            }
            Quit();
        }
    }
}
