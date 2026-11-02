using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;

namespace LaxeLore.Tests
{
    /// <summary>Itens no chão: comum, raro, épico e lendário (brilho da raridade) e uma poção; o mouse em cima do
    /// lendário acende o nome. Capturas em screenshots/drop_dia.png e drop_noite.png.</summary>
    public partial class DropShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var c = Character.Create(db, "Chao", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            c.MapId = 40002; c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            var sim = w.Sim; var p = sim.Player;
            sim.GmInvisible = true;
            var sword = db.Items.Values.First(i => i.Slot == "weapon" && i.Kind == "one-hand sword" && i.ReqLevel >= 10 && i.Icon != "");
            var ids = new[] { sword.Id, Rarity.With(sword.Id, 1), Rarity.With(sword.Id, 2), Rarity.With(sword.Id, 3, 0) };
            float yaw = w.Rig.Yaw;
            var fwd = new Vector2(-Mathf.Sin(yaw), -Mathf.Cos(yaw));
            var side = new Vector2(fwd.Y, -fwd.X);
            for (int i = 0; i < ids.Length; i++)
            {
                var off = fwd * 3.2f + side * ((i - 1.5f) * 1.6f);
                var g = sim.DropItem(ids[i], p.X + off.X, p.Z + off.Y);
                g.Y = w.Grid.HeightAt(g.X, g.Z);
            }
            var gold = sim.DropItem("gold", p.X + fwd.X * 2f - side.X * 1.5f, p.Z + fwd.Y * 2f - side.Y * 1.5f, 137); gold.Y = w.Grid.HeightAt(gold.X, gold.Z);
            var pot = db.Items.Values.First(i => i.IsPotion && i.Icon != "");
            var gp = sim.DropItem(pot.Id, p.X + fwd.X * 5.5f, p.Z + fwd.Y * 5.5f); gp.Y = w.Grid.HeightAt(gp.X, gp.Z);
            w.Rig.Dist = 7; w.Rig.Pitch = Mathf.DegToRad(-22);
            await Wait(1.5f);
            // mouse no lendário
            var cam = Root.GetViewport().GetCamera3D();
            var leg = sim.Entities.Values.OfType<LaxeLore.Core.World.GroundItem>().First(g => g.ItemId == ids[3]);
            var sp = cam.UnprojectPosition(new Vector3(leg.X, leg.Y + 0.45f, leg.Z));
            Root.GetViewport().WarpMouse(sp);
            Input.WarpMouse(sp);
            w.ShowGroundNames = true;
            await Wait(0.8f);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng("res://screenshots/drop_dia.png");
            Quit();
        }
    }
}
