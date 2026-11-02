using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;

namespace LaxeLore.Tests
{
    /// <summary>Dicas estilizadas (RichTip): item lendário refinado comparado com o equipado, item comum, skill de 2008
    /// e skill antiga. Captura em screenshots/tips.png.</summary>
    public partial class TipShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var c = Character.Create(db, "Dica", "man", 3, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            c.Level = 20;
            Game.I.Current = c;
            Root.AddChild(new ColorRect { Color = new Color(0.22f, 0.3f, 0.2f), Size = new Vector2(1600, 900) });
            var w = db.Items.Values.Where(i => i.Slot == "weapon" && i.Kind == "claw" && i.ReqLevel >= 30 && i.Icon != "").OrderBy(i => i.ReqLevel).First();
            var cur = db.Items.Values.Where(i => i.Slot == "weapon" && i.Kind == "claw" && i.ReqLevel <= 18 && i.Icon != "").OrderByDescending(i => i.ReqLevel).First();
            c.Equip["weapon"] = cur.Id;
            string leg = Rarity.With(Intensify.Make(w.Id, 6, Intensify.TypesFor(w)[0]), 3, 1);
            string t1 = UiKit.ItemTooltip(w, leg) + UiKit.Hint("(botão direito ou arrastar: equipar)") + UiKit.ItemTooltip(cur, Rarity.With(cur.Id, 1), "Equipado agora");
            var armor = db.Items.Values.First(i => i.Slot == "body" && i.ReqLevel >= 10 && i.ReqLevel <= 20 && i.Icon != "");
            string t2 = UiKit.ItemTooltip(armor, Rarity.With(armor.Id, 2));
            var sk = db.Skills.Values.Where(s => s.Is2008 && !s.IsPassive && s.Type == "buff").OrderBy(s => s.Id).First();
            c.Skills[sk.Id] = 2;
            string t3 = UiKit.SkillTooltip(sk, 2);
            var x = 10f;
            foreach (var t in new[] { t1, t2, t3 })
            {
                var ctl = RichTip.Build(t);
                var m0 = ctl.GetCombinedMinimumSize();
                Root.AddChild(ctl);
                var m1 = ctl.GetCombinedMinimumSize();
                ctl.Position = new Vector2(x, 10);
                await Wait(0.2f);
                var m2 = ctl.GetCombinedMinimumSize();
                GD.Print($"tamanho mínimo: fora da árvore {m0}, ao entrar {m1}, depois {m2}");
                ctl.Size = m1;
                await Wait(0.1f);
                foreach (var ch in ctl.GetChildren().OfType<Control>()) { var sb = ch.GetThemeStylebox("panel"); GD.Print($"  sb {sb.GetType().Name} min {sb.GetMinimumSize()} tex {(sb as StyleBoxTexture)?.Texture?.GetSize()} region {(sb as StyleBoxTexture)?.RegionRect}"); }
                foreach (var ch in ctl.GetChildren().OfType<Control>()) GD.Print($"  painel {ch.Size} pos {ch.Position}; filhos: " + string.Join(" ", ch.GetChildren().OfType<Control>().Select(k => k.Size.ToString())));
                x += ctl.Size.X + 14;
            }
            await Wait(0.5f);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng("res://screenshots/tips.png");
            Quit();
        }
    }
}
