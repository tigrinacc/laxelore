using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Conselheiro de 2008: dica do nível 1 e lembrete de evolução no nível 20. Capturas em screenshots/adviser_*.png.</summary>
    public partial class AdviserShot : SceneTree
    {
        int fails;
        void Check(bool ok, string what) { GD.Print((ok ? "  OK    " : "  FALHA ") + what); if (!ok) fails++; }
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/{n}.png"); }
        public override void _Initialize() => CallDeferred(nameof(Run));

        async void Run()
        {
            try { await Body(); }
            catch (System.Exception e) { GD.PrintErr(e.ToString()); Quit(1); }
        }

        async Task Body()
        {
            await Wait(0.2f);
            var game = Game.I; var db = game.Db;
            var c = Character.Create(db, "Novato", "woman", 3, db.Genders["woman"].Faces[0], db.Genders["woman"].Hairs[0]);
            game.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(4.5f);
            var txt = () => w.Hud.AdviserWin?.FindChildren("*", "Label", true, false).OfType<Label>().Select(l => l.Text).OrderByDescending(t => t.Length).FirstOrDefault() ?? "";
            Check(w.Hud.AdviserWin != null && w.Hud.AdviserWin.Visible && c.AdviseSeen.Contains(100), $"dica do nível 1: {txt()}");
            await Shot("adviser_0_dica");
            w.Hud.AdviserWin.Visible = false;
            c.Level = 20;
            await Wait(4.5f);
            Check(w.Hud.AdviserWin.Visible && txt().Contains("evoluir"), $"lembrete de evolução: {txt()}");
            await Shot("adviser_1_evolucao");
            var j = Character.FromJson(LaxeLore.Core.Data.Json.Parse(LaxeLore.Core.Data.Json.Write(c.ToJson())));
            Check(j.AdviseSeen.Contains(100), "dicas vistas ficam no save");
            GD.Print($"RESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
            Quit(fails == 0 ? 0 : 1);
        }
    }
}
