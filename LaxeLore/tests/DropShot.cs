using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Itens no chão (efeito de drop): captura logo depois de cair e 4 s depois (não pode ficar quicando).</summary>
    public partial class DropShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/{n}.png"); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var g = db.Genders["man"];
            Game.I.Current = Character.Create(db, "Drop", "man", 1, g.Faces[0], g.Hairs[0]);
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(1.5f);
            var p = w.Sim.Player;
            string[] ids = { "1111005", "2111003", "5111011", "3121001", "1142003", "2131002" };
            for (int i = 0; i < ids.Length; i++)
                if (db.Item(ids[i]) != null) w.Sim.DropItem(ids[i], p.X + 1.2f * (i % 3) - 1.2f, p.Z - 1.5f - 1.2f * (i / 3));
            await Wait(0.05f);
            w.Rig.Dist = 6; w.Rig.Pitch = Mathf.DegToRad(-35);
            await Wait(0.4f);
            await Shot("drop_a");
            await Wait(4f);
            await Shot("drop_b");
            await Wait(1.3f);
            await Shot("drop_c");
            Quit();
        }
    }
}
