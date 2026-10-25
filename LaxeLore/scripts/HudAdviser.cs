using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;

namespace LaxeLore
{
    /// <summary>
    /// Conselheiro de 2008: o balão INTER_ADVISER_WINDOW mostra as dicas da tabela Advise conforme o nível e a
    /// % de EXP (data/advise.json). No nível de evolução de classe, o balão de evolução (INTER_PROMOTION_ADVISE_IMAGE)
    /// lembra de falar com o mestre. O X fecha a dica; as dicas podem ser desligadas nas opções (O).
    /// </summary>
    public partial class Hud
    {
        OrigView adviserView;
        public Control AdviserWin;
        float adviserT, adviserCheckT;
        int promoteAdvised;

        void BuildAdviser()
        {
            adviserView = OrigView.Build("INTER_ADVISER_WINDOW");
            root.AddChild(adviserView);
            AdviserWin = adviserView.N("INTER_ADVISER_WINDOW");
            if (AdviserWin == null) return;
            AdviserWin.Visible = false;
            AdviserWin.MouseFilter = Control.MouseFilterEnum.Ignore;
            foreach (var l in adviserView.All("INTER_ADVISER_TEXT").OfType<Label>())
            {
                l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                l.Size = new Vector2(148, 84);
                l.Position = new Vector2(12, 34);
                l.VerticalAlignment = VerticalAlignment.Top;
                l.HorizontalAlignment = HorizontalAlignment.Left;
                l.AddThemeColorOverride("font_color", new Color(0.95f, 0.92f, 0.82f));
                l.AddThemeFontSizeOverride("font_size", 11);
            }
            adviserView.OnPress("INTER_ADVISER_EXIT_BUTTON", () => AdviserWin.Visible = false);
            // em cima da barra de atalhos, à direita (posição do original)
            AdviserWin.Position = new Vector2(root.Size.X > 0 ? root.Size.X - 290 : 990, (root.Size.Y > 0 ? root.Size.Y : 720) - 230);
        }

        public void ShowAdvice(string text, bool promotion = false)
        {
            if (AdviserWin == null || string.IsNullOrEmpty(text)) return;
            adviserView.SetText("INTER_ADVISER_TEXT", text);
            adviserView.Show("INTER_NORMAL_ADVISE_IMAGE", !promotion);
            adviserView.Show("INTER_PROMOTION_ADVISE_IMAGE", promotion);
            AdviserWin.Visible = true;
            adviserT = 14f;
        }

        void TickAdviser(float dt)
        {
            if (AdviserWin == null) return;
            if (AdviserWin.Visible && (adviserT -= dt) <= 0) AdviserWin.Visible = false;
            if ((adviserCheckT -= dt) > 0 || AdviserWin.Visible) return;
            adviserCheckT = 2f;
            if (C.AdviseOff) return;
            // evolução de classe disponível: lembra uma vez por nível de evolução
            if (C.NextClass(Db) is ClassDef next && C.Level >= ClassDef.PromoteLevel(next.Tier) && promoteAdvised != next.Id)
            {
                promoteAdvised = next.Id;
                ShowAdvice($"Você já pode evoluir para {next.Name}! Fale com o mestre de skills da sua classe em Mioden.", true);
                return;
            }
            var tip = Sim.NextAdvice();
            if (tip != null) ShowAdvice(tip);
        }
    }
}
