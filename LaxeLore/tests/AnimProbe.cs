using System.Linq;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Lista as trilhas de uma animação do personagem e os ossos do esqueleto (diagnóstico). Args: gênero anim</summary>
    public partial class AnimProbe : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            var a = OS.GetCmdlineUserArgs();
            var db = Game.I.Db; var g = db.Genders[a[0]];
            var c = Character.Create(db, "A", a[0], 3, g.Faces[0], g.Hairs[0]);
            var cv = new CharacterView(); Root.AddChild(cv); cv.Build(db, c);
            var sk = ModelKit.Skeleton(cv.Model);
            for (int i = 0; i < sk.GetBoneCount(); i++) GD.Print("B ", i, " ", sk.GetBoneName(i), " p", sk.GetBoneParent(i), " rest ", sk.GetBoneRest(i).Basis.GetRotationQuaternion());
            var an = cv.Ap.GetAnimation(a[1]);
            GD.Print("root ", cv.Ap.RootNode, " len ", an.Length, " libs ", string.Join(",", cv.Ap.GetAnimationLibraryList()));
            for (int t = 0; t < an.GetTrackCount(); t++) GD.Print("T ", an.TrackGetPath(t), " ", an.TrackGetType(t), " keys ", an.TrackGetKeyCount(t));
            Quit();
        }
    }
}
