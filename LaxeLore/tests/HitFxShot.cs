using System.Threading.Tasks;
using Godot;

namespace LaxeLore.Tests
{
    /// <summary>Efeito de golpe dado (esquerda) e recebido (direita, vermelho e curto) em alguns instantes.
    /// screenshots/hitfx_{n}.png</summary>
    public partial class HitFxShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var root = new Node3D(); Root.AddChild(root);
            root.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.08f, 0.07f, 0.05f) } });
            var cam = new Camera3D { Current = true, Position = new Vector3(0, 1.2f, 4.5f) };
            root.AddChild(cam);
            float sp = 2.4f;
            Fx.Spawn(root, "42103202", new Vector3(-1.1f, 1.1f, 0), null, 1f, false, float.NaN, false, sp, 0.35f * sp, true);
            Fx.Spawn(root, "42103202", new Vector3(1.1f, 1.1f, 0), null, 0.85f, false, float.NaN, false, sp, 0.35f * sp, true, new Color(1f, 0.38f, 0.32f));
            float[] at = { 0.05f, 0.12f, 0.25f, 0.4f };
            float t = 0;
            for (int i = 0; i < at.Length; i++)
            {
                await Wait(at[i] - t); t = at[i];
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/hitfx_{i}.png");
            }
            Quit();
        }
    }
}
