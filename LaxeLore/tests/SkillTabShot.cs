using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Fighter full: janela de skills nas abas 1 a 5 (screenshots/skilltab_N.png).</summary>
    public partial class SkillTabShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            var c = Character.Create(db, "Guerreiro", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]);
            FullCharacter.Apply(db, c);
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2.5f);
            w.Hud.ToggleSkills();
            foreach (int k in new[] { 1, 3, 5 })
            {
                w.Hud.OpenSkillTab(k);
                await Wait(0.5f);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/skilltab_{k}.png");
            }
            GD.Print("skills ativas: ", c.Skills.Keys.Count(id => !db.Skills[id].IsPassive));
            Quit();
        }
    }
}
