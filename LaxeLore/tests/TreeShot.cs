using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Janela de skills de 2008 (árvore): Fighter nível 25 (parte aprendida), Mechanician e Atalanta full; 3 abas.
    /// Capturas em screenshots/tree_&lt;classe&gt;_&lt;aba&gt;.png</summary>
    public partial class TreeShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var db = Game.I.Db;
            foreach (var (cls, full) in new[] { (1, false), (2, true), (6, true), (8, true) })
            {
                string gen = cls % 2 == 0 ? "woman" : "man";
                var c = Character.Create(db, "Arvore", gen, cls, db.Genders[gen].Faces[0], db.Genders[gen].Hairs[0]);
                if (full) FullCharacter.Apply(db, c);
                else
                {
                    c.Level = 25; c.ClassId = cls + 8;
                    foreach (var s in c.AvailableSkills(db).Take(6)) c.Skills[s.Id] = System.Math.Max(1, s.MaxLevel / 2);
                }
                c.MapId = 40006; c.X = -1; c.Z = -1;
                Game.I.Current = c;
                var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
                Root.AddChild(w);
                await Wait(1.8f);
                w.Hud.ToggleSkillTree();
                for (int tab = 0; tab < 3; tab++)
                {
                    w.Hud.GetType().GetField("treeTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(w.Hud, tab);
                    w.Hud.RefreshSkillTree();
                    await Wait(0.4f);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    var r = w.Hud.TreeWin.GetGlobalRect();
                    Root.GetViewport().GetTexture().GetImage().GetRegion(new Rect2I((int)r.Position.X, (int)r.Position.Y, 445, 515)).SavePng($"res://screenshots/tree_{cls}_{tab}.png");
                }
                w.QueueFree();
                await Wait(0.3f);
            }
            Quit();
        }
    }
}
