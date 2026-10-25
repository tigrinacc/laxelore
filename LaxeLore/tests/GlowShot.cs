using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;

namespace LaxeLore.Tests
{
    /// <summary>Brilho do refino (IntensifyEffect): espada, machado, arco e cajado refinados. Capturas em screenshots/glow_*.png.</summary>
    public partial class GlowShot : SceneTree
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
            var c = Character.Create(db, "Refinado", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            FullCharacter.Apply(db, c);
            c.MapId = 40006;
            game.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2.5f);
            var sim = w.Sim;
            sim.GmInvisible = true;
            w.Rig.Dist = 3.2f; w.Rig.Pitch = Mathf.DegToRad(-12);
            var cases = new[] { ("1111208", 5, "espada5"), ("1111208", 11, "espada11"), ("1122208", 9, "machado2m9"), ("1142208", 7, "arco7"), ("1161208", 11, "cajado11") };
            foreach (var (bid, lv, name) in cases)
            {
                c.Equip["weapon"] = Intensify.Make(bid, lv, Intensify.TypesFor(db.Item(bid))[0]);
                c.Equip.Remove("shield");
                sim.Recalc(sim.Player);
                await Wait(1.6f);
                var glow = w.FindChildren("RefineGlow", "", true, false);
                Check(glow.Count > 0 && db.RefineGlowFx(c.Equip["weapon"]) != "", $"{db.Item(bid).Name} +{lv}: brilho {db.RefineGlowFx(c.Equip["weapon"])}");
                await Shot("glow_" + name);
            }
            GD.Print($"RESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
            Quit(fails == 0 ? 0 : 1);
        }
    }
}
