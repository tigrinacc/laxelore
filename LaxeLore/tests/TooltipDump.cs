using System.Linq;
using Godot;

namespace LaxeLore.Tests
{
    /// <summary>Imprime alguns tooltips de item e skill: godot --headless -s tests/TooltipDump.cs</summary>
    public partial class TooltipDump : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        void Run()
        {
            var db = Game.I.Db;
            foreach (var id in new[] { "1111001", "1161000", "2111001", "2121001", "5111011", "5112011" }.Concat(db.Items.Values.Where(i => i.Kind is "ring" or "amulet" or "mantle" or "skillbook").GroupBy(i => i.Kind).Select(g => g.Last().Id)))
                GD.Print("----\n" + (db.Item(id) is { } it ? UiKit.ItemTooltip(it) : "SEM ITEM " + id));
            foreach (var (sid, lv) in new[] { (122, 3), (751, 1), (711, 10), (631, 0) })
                GD.Print("----\n" + UiKit.SkillTooltip(db.Skills[sid], lv));
            Quit();
        }
    }
}
