using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;

namespace LaxeLore.Tests
{
    /// <summary>Brilho do refino (PROJETO, shaders/refine_glow.gdshader): espada do +1 ao +11 e machado, arco e cajado no +11.
    /// Capturas em screenshots/glow_*.png (duas por caso: aceso e apagando).</summary>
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
            w.SetHour(12);
            w.Weather.Force = false; w.Weather.ApplyNow();
            w.Rig.Dist = 3.2f; w.Rig.Pitch = Mathf.DegToRad(-12);
            var cases = Enumerable.Range(1, 11).Select(l => ("1111208", l, $"espada{l:00}")).Concat(new[] { ("1122208", 11, "machado2m11"), ("1142208", 11, "arco11"), ("1161208", 11, "cajado11") }).ToList();
            var only = OS.GetCmdlineUserArgs();
            cases.Add(("1111208", 7, "escudo07")); cases.Add(("1111208", 11, "escudo11"));
            if (only.Length > 0) cases = cases.Where(cs => only.Any(o => cs.Item3.StartsWith(o))).ToList();
            foreach (var (bid, lv, name) in cases)
            {
                c.Equip["weapon"] = Intensify.Make(bid, lv, Intensify.TypesFor(db.Item(bid))[0]);
                c.Equip.Remove("shield");
                if (name.StartsWith("escudo")) c.Equip["shield"] = Intensify.Make("1191006", lv, Intensify.TypesFor(db.Item("1191006"))[0]);
                sim.Recalc(sim.Player);
                await Wait(0.8f);
                int glowing = w.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
                    .Count(mi => mi.Mesh != null && Enumerable.Range(0, mi.Mesh.GetSurfaceCount()).Any(i => mi.GetSurfaceOverrideMaterial(i) is BaseMaterial3D bm && bm.NextPass is ShaderMaterial));
                Check(glowing > 0, $"{db.Item(bid).Name} +{lv}: {glowing} malha(s) com brilho");
                // o ciclo começa aceso: captura perto do pico e depois apagando
                // ciclo: 8 quadros ao longo de um período (o shader usa TIME; aqui só espaça as capturas)
                float period = ModelKit.RefinePeriod(lv);
                for (int f = 0; f < 8; f++) { await Shot($"glow_{name}_{f}"); await Wait(period / 8f); }
            }
            GD.Print($"RESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
            Quit(fails == 0 ? 0 : 1);
        }
    }
}
