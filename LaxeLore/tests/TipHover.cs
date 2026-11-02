using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;

namespace LaxeLore.Tests
{
    /// <summary>Dica de verdade (mouse parado em cima): item do inventário, item da janela de criação.
    /// Capturas em screenshots/tiphover_*.png.</summary>
    public partial class TipHover : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        async Task Hover(Control c, string name)
        {
            var at = c.GetGlobalRect().GetCenter();
            var vp = Root.GetViewport();
            var screen = vp.GetFinalTransform() * at;   // posição na janela
            Input.WarpMouse(screen);
            for (int i = 0; i < 3; i++)
            {
                Input.ParseInputEvent(new InputEventMouseMotion { Position = screen + new Vector2(i, 0), GlobalPosition = screen + new Vector2(i, 0) });
                await Wait(0.15f);
            }
            await Wait(1.6f);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            vp.GetTexture().GetImage().SavePng($"res://screenshots/tiphover_{name}.png");
            GD.Print("shot ", name);
        }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var c = Character.Create(db, "Dica", "man", 3, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            c.Level = 20; c.MapId = 40006;
            var w0 = db.Items.Values.First(i => i.Slot == "weapon" && i.Kind == "claw" && i.ReqLevel >= 30 && i.Icon != "");
            c.Inventory.Insert(0, Rarity.With(Intensify.Make(w0.Id, 6, Intensify.TypesFor(w0)[0]), 3, 1));
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            w.Hud.Toggle(w.Hud.InvWin);
            w.Hud.RefreshInventory();
            await Wait(0.5f);
            Control slot = w.Hud.BagSlots.FirstOrDefault();
            GD.Print("slot ", slot?.GetType().Name, " tip ", slot?.TooltipText?.Length);
            if (slot != null) await Hover(slot, "inventario");
            w.Hud.Toggle(w.Hud.InvWin);
            // árvore de skills (K): a 1ª skill
            w.Hud.ToggleSkillTree();
            await Wait(0.8f);
            var ss = w.Hud.TreeWin.FindChildren("*", "", true, false).OfType<UiSlot>().FirstOrDefault(u => u.IsVisibleInTree() && u.Icon != null && u.TooltipText != "");
            GD.Print("skill: ", ss != null);
            if (ss != null) await Hover(ss, "skill");
            w.Hud.ToggleSkillTree();
            // janela de criação: ícone do item da receita
            w.Hud.OpenCraft();
            await Wait(0.8f);
            var tr = w.Hud.CraftWin.FindChildren("*", "TextureRect", true, false).OfType<TipRect>().FirstOrDefault(t => t.TooltipText != "" && t.IsVisibleInTree());
            GD.Print("criação: ", tr != null);
            if (tr != null) await Hover(tr, "criacao");
            Quit();
        }
    }
}
