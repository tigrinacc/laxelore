using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Joias dos chefes no inventário e o texto de uma delas: -s tests/JewelShot.cs</summary>
    public partial class JewelShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var g = db.Genders["man"];
            var c = Character.Create(db, "Joias", "man", 1, g.Faces[0], g.Hairs[0]);
            c.Level = 70; c.MapId = 40006; c.X = -1; c.Z = -1;
            foreach (var id in db.Items.Keys.Where(k => k.StartsWith("3129") || k.StartsWith("3139")).OrderBy(k => k.Substring(4)).ThenBy(k => k)) c.Inventory.Add(id);
            c.Equip["ring"] = "3129006"; c.Equip["amulet"] = "3139006";
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            w.Hud.Toggle(w.Hud.InvWin);
            w.Hud.RefreshInventory();
            await Wait(0.8f);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng("res://screenshots/jewels_inv.png");
            GD.Print(UiKit.ItemTooltip(db.Item("3129006")));
            Quit();
        }
    }
}
