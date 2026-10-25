using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace LaxeLore.Tests
{
    /// <summary>Mostra janelas originais pelo nome (sem o jogo): -s tests/UiWinShot.cs -- NOME [NOME...] → screenshots/uiwin.png</summary>
    public partial class UiWinShot : SceneTree
    {
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            var bg = new ColorRect { Color = new Color(0.25f, 0.3f, 0.25f), Size = new Vector2(1280, 720) };
            Root.AddChild(bg);
            foreach (var n in OS.GetCmdlineUserArgs())
            {
                var v = OrigView.Build(n.Split(':')[0]);
                if (n.Contains(':')) foreach (var show in n.Split(':').Skip(1)) v.Show(show, true);
                bg.AddChild(v);
                GD.Print(n, " ", v.RootDef?.X, ",", v.RootDef?.Y, " ", v.RootDef?.W, "x", v.RootDef?.H);
            }
            for (int i = 0; i < 6; i++) await ToSignal(this, SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Root.GetViewport().GetTexture().GetImage().SavePng("res://screenshots/uiwin.png");
            Quit();
        }
    }
}
