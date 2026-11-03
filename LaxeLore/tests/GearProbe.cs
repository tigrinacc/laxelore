using System.Linq;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Lista as peças de classe (ClassGear) montadas numa armadura: malha, material e posição (diagnóstico).
    /// Args: classe gênero id_do_corpo</summary>
    public partial class GearProbe : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var a = OS.GetCmdlineUserArgs();
            var db = Game.I.Db; var g = db.Genders[a[1]];
            var c = Character.Create(db, "A", a[1], int.Parse(a[0]), g.Faces[0], g.Hairs[0]);
            c.Equip["body"] = a[2];
            var cv = new CharacterView(); Root.AddChild(cv); cv.Build(db, c);
            for (int i = 0; i < 5; i++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            foreach (var mi in cv.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.GetParent() is not Skeleton3D))
                GD.Print("G ", mi.GetPath().ToString().Split('/').Last(), " ", mi.Mesh?.GetType().Name, " vis ", mi.IsVisibleInTree(), " pos ", mi.GlobalPosition, " scale ", mi.GlobalTransform.Basis.Scale, " mat ", (mi.MaterialOverride as StandardMaterial3D)?.AlbedoColor);
            Quit();
        }
    }
}
