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
            foreach (var id in new[] { "11108", "32108", "51108", "51208", "51308", "11905", "31308" })
                GD.Print("----\n" + UiKit.ItemTooltip(db.Item(id)));
            foreach (var (sid, lv) in new[] { (122, 3), (751, 1), (711, 10), (631, 0) })
                GD.Print("----\n" + UiKit.SkillTooltip(db.Skills[sid], lv));
            Quit();
        }
    }
}
