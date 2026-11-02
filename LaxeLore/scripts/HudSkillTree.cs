using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;

namespace LaxeLore
{
    /// <summary>
    /// Janela de skills de 2008 (INTER_SKILLINFO_WINDOW, data/ui2008.json) com a árvore da tabela SkillTreeUI
    /// (data/skill_tree_ui.json): 20 caixas (5 × 4) no fundo com o brasão da classe, abas Passivas e Ativas.
    /// PROJETO: Mechanician, Knight e Atalanta não têm árvore no cliente (as caixas são preenchidas em ordem) e a
    /// 3ª aba, "3º ao 5º", mostra as skills dos estágios que o cliente de 2008 não tem. Skills ainda não aprendidas
    /// ficam apagadas; o ícone vai para a barra de atalhos arrastando.
    /// </summary>
    public partial class Hud
    {
        public Control TreeWin;
        OrigView treeView;
        int treeTab;
        readonly List<UiButton> treeTabs = new List<UiButton>();
        static readonly Dictionary<int, string> TreeBack = new Dictionary<int, string>
            { [1] = "FT", [2] = "MK", [3] = "BR", [4] = "RG", [5] = "NT", [6] = "AT", [7] = "MG", [8] = "PR" };

        void BuildSkillTree()
        {
            treeView = OrigView.Build("INTER_SKILLINFO_WINDOW");
            root.AddChild(treeView);
            TreeWin = treeView.N("INTER_SKILLINFO_WINDOW");
            if (TreeWin == null) return;
            TreeWin.Visible = false;
            treeView.SetText("INTER_SKILLINFO_TEXT", "Skills");
            foreach (var n in new[] { "INTER_SKILLINFO_CREATE_GROUP", "INTER_DISGUISE_GROUP", "INTER_SKILLINFO_INFO_TAB_02", "INTER_SKILLINFO_INFO_TAB_03",
                                      "INTER_SKILLINFO_INFO_TAB_04", "INTER_SKILLINFO_SKILLPOINT_COUNT_TEXT", "INTER_SKILLINFO_SKILLPOINT_TEXT", "INTER_SKILLINFO_HELP_BUTTON" })
                treeView.Show(n, false);
            treeView.Show("INTER_SKILLINFO_SKILLTREE_GROUP", true);
            treeView.SetText("INTER_SKILLINFO_INFO_TAB_02_TEXT", "Skills");
            treeView.OnPress("INTER_SKILLINFO_EXIT_BUTTON", () => { TreeWin.Visible = false; });
            string[] titles = { "Passivas", "Ativas", "3º ao 5º" };
            var t1 = treeView.N<UiButton>("INTER_SKILLINFO_SKILLTREE_TAB_01");
            var t2 = treeView.N<UiButton>("INTER_SKILLINFO_SKILLTREE_TAB_02");
            if (t1 != null && t2 != null)
            {
                treeTabs.Add(t1); treeTabs.Add(t2);
                var t3 = new UiButton { Def = t2.Def, Position = t2.Position + new Vector2(t2.Position.X - t1.Position.X, 0), Size = t2.Size, Name = "TreeTab3" };
                t2.GetParent().AddChild(t3);
                var l3 = (Label)treeView.N<Label>("INTER_SKILLINFO_SKILLTREE_TAB_02_TEXT").Duplicate();
                t3.AddChild(l3);
                treeTabs.Add(t3);
                for (int i = 0; i < 3; i++)
                {
                    int k = i;
                    treeTabs[i].Pressed += () => { treeTab = k; RefreshSkillTree(); };
                    foreach (var l in treeTabs[i].GetChildren().OfType<Label>()) l.Text = titles[i];
                }
            }
            for (int i = 0; i < 20; i++)
            {
                string idx = i.ToString("000");
                treeView.Show($"INTER_SKILLINFO_PULS_BUTTON_{idx}", false);
                if (treeView.N($"INTER_SKILLINFO_SLOTIMAGE_{idx}") is TextureRect img)
                {
                    img.Texture = null;
                    img.AddChild(new UiSlot { Size = new Vector2(40, 40), Name = "Icon" });
                }
            }
            Place(TreeWin, false);
        }

        /// <summary>Todas as skills da linha da classe (até o 5º estágio), para mostrar as ainda não liberadas.</summary>
        List<SkillDef> LineSkills()
        {
            int bc = C.Class(Db)?.BaseClass ?? C.ClassId;
            var full = new Character { ClassId = bc + 32, Level = 100 };
            return full.AvailableSkills(Db).ToList();
        }

        public void ToggleSkillTree()
        {
            if (TreeWin == null) { ToggleSkills(); return; }
            TreeWin.Visible = !TreeWin.Visible;
            if (TreeWin.Visible) { TreeWin.MoveToFront(); RefreshSkillTree(); }
        }

        public void RefreshSkillTree()
        {
            if (TreeWin == null || !TreeWin.Visible) return;
            int bc = C.Class(Db)?.BaseClass ?? C.ClassId;
            foreach (var kv in TreeBack) treeView.Show($"INTER_SKILLTREE_BACK_IMAGE_{kv.Value}", kv.Key == bc);
            for (int i = 0; i < treeTabs.Count; i++) { treeTabs[i].ToggleMode = true; treeTabs[i].SetPressedNoSignal(i == treeTab); }
            var line = LineSkills();
            var mine = C.AvailableSkills(Db).Select(s => s.Id).ToHashSet();
            var slots = new SkillDef[20];
            bool HighTier(SkillDef s) => !s.Is2008 && s.Tier >= 3;
            if (treeTab < 2 && Db.SkillTree.TryGetValue(bc, out var tree))
            {
                foreach (var (slot, id) in treeTab == 0 ? tree.passive : tree.active)
                    if (slot < 20 && Db.Skills.TryGetValue(id, out var s)) slots[slot] = s;
            }
            else
            {
                IEnumerable<SkillDef> pick = treeTab switch
                {
                    0 => line.Where(s => s.IsPassive && !HighTier(s)),
                    1 => line.Where(s => !s.IsPassive && !HighTier(s)).Concat(Db.Skills.Values.Where(s => s.IsGauge).OrderBy(s => s.Id)),
                    _ => line.Where(HighTier),
                };
                int n = 0;
                foreach (var s in pick.OrderBy(s => s.Tier).ThenBy(s => s.Id)) { if (n >= 20) break; slots[n++] = s; }
            }
            for (int i = 0; i < 20; i++)
            {
                string idx = i.ToString("000");
                var s = slots[i];
                treeView.Show($"INTER_SKILLINFO_SLOT_{idx}", s != null);
                if (s == null) continue;
                C.Skills.TryGetValue(s.Id, out int lv);
                var us = treeView.N($"INTER_SKILLINFO_SLOTIMAGE_{idx}")?.GetNodeOrNull<UiSlot>("Icon");
                if (us != null)
                {
                    us.Icon = UiKit.SkillIcon(s);
                    us.Dim = lv <= 0 && !s.IsGauge;
                    string state = lv > 0 ? "" : s.IsGauge ? "" : UiKit.Hint(mine.Contains(s.Id) ? "Ainda não aprendida (livro ou mestre de skills)." : "Libera num estágio mais alto da classe.");
                    us.TooltipText = UiKit.SkillTooltip(s, Mathf.Max(1, lv)) + state + (lv > 0 && !s.IsPassive ? UiKit.Hint("Arraste para a barra de atalhos.") : "");
                    int sid = s.Id;
                    us.DragPayload = () => (C.Skills.TryGetValue(sid, out int l2) && l2 > 0 || Db.Skills[sid].IsGauge) && !Db.Skills[sid].IsPassive ? "skill:" + sid : null;
                    us.QueueRedraw();
                }
                treeView.SetText($"INTER_SKILLINFO_LEVEL_TEXT_{idx}", s.IsGauge ? "" : lv.ToString());
                treeView.Show($"INTER_SKILLINFO_LEVEL_{idx}", !s.IsGauge);
                treeView.SetText($"INTER_SKILLINFO_SP_TEXT_{idx}", s.IsGauge ? "barra" : $"{lv}/{s.MaxLevel}");
            }
        }
    }
}
