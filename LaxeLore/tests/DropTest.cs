using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Arrasta um item do inventário para o mundo (mouse de verdade) e confere se ele foi para o chão.</summary>
    public partial class DropTest : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        void Mouse(Vector2 p, bool? press = null)
        {
            var vp = Root.GetViewport();
            var sp = vp.GetFinalTransform() * p;
            Input.WarpMouse(sp);
            if (press.HasValue) vp.PushInput(new InputEventMouseButton { Position = sp, GlobalPosition = sp, ButtonIndex = MouseButton.Left, Pressed = press.Value, ButtonMask = press.Value ? MouseButtonMask.Left : 0 });
            else vp.PushInput(new InputEventMouseMotion { Position = sp, GlobalPosition = sp, ButtonMask = MouseButtonMask.Left, Relative = new Vector2(12, 0) });
        }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var c = Character.Create(db, "Jogar", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            c.MapId = 40006;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            w.Hud.Toggle(w.Hud.InvWin);
            w.Hud.RefreshInventory();
            await Wait(0.5f);
            int before = c.Inventory.Count, ground0 = w.Sim.Entities.Values.OfType<GroundItem>().Count();
            string first = c.Inventory[0];
            var slot = w.Hud.BagSlots[0];
            var from = slot.GetGlobalRect().GetCenter();
            var to = new Vector2(200, 300);
            Mouse(from, true); await Wait(0.1f);
            for (int i = 1; i <= 10; i++) { Mouse(from.Lerp(to, i / 10f)); await Wait(0.05f); }
            GD.Print($"arrastando={Root.GetViewport().GuiIsDragging()} dados={Root.GetViewport().GuiGetDragData()} sobre={Root.GetViewport().GuiGetHoveredControl()?.Name} ({Root.GetViewport().GuiGetHoveredControl()?.GetType().Name})");
            Mouse(to, false); await Wait(0.5f);
            var g = w.Sim.Entities.Values.OfType<GroundItem>().LastOrDefault();
            GD.Print($"inventário {before} → {c.Inventory.Count}; no chão {ground0} → {w.Sim.Entities.Values.OfType<GroundItem>().Count()} ({g?.ItemId} ×{g?.Count}); item arrastado {first}");
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng("res://screenshots/drop_jogar.png");
            Quit();
        }
    }
}
