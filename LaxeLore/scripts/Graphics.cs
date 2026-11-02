using System.Collections.Generic;
using Godot;
using CoreJson = LaxeLore.Core.Data.Json;
using J = LaxeLore.Core.Data.J;

namespace LaxeLore
{
    /// <summary>
    /// PROJETO: opções gráficas (user://settings.json, "graphics"): resolução da janela até 1920×1080, tela cheia e
    /// a qualidade "melhorada" (um leve upgrade: antisserrilhado 4× + FXAA, filtro anisotrópico, brilho suave nas luzes
    /// fortes e um pouco mais de contraste e cor). "Original" deixa como o jogo era.
    /// </summary>
    public sealed class GraphicsSettings
    {
        public static readonly Vector2I[] Resolutions = { new(1024, 768), new(1280, 800), new(1366, 768), new(1600, 900), new(1920, 1080) };
        public int Res = 1;
        public bool Fullscreen, Enhanced = true;
        /// <summary>Resolução interna do 3D: 1 = a da tela; 1,5 = desenha 50% maior e reduz (supersampling, bem mais nítido).</summary>
        public static readonly float[] Scales = { 1f, 1.25f, 1.5f, 2f };
        public int Scale = 1;
        const string Path = "user://settings.json";
        public static GraphicsSettings I { get; private set; } = Load();

        static Dictionary<string, object> ReadAll()
        {
            try
            {
                if (FileAccess.FileExists(Path) && CoreJson.Parse(FileAccess.GetFileAsString(Path)) is Dictionary<string, object> d) return d;
            }
            catch { }
            return new Dictionary<string, object>();
        }

        /// <summary>Grava uma parte do settings.json sem apagar as outras (câmera, gráficos).</summary>
        public static void WriteSection(string key, object value)
        {
            var all = ReadAll();
            all[key] = value;
            using var f = FileAccess.Open(Path, FileAccess.ModeFlags.Write);
            f?.StoreString(CoreJson.Write(all, true));
        }

        static GraphicsSettings Load()
        {
            var s = new GraphicsSettings();
            var g = J.Obj(ReadAll(), "graphics");
            if (g == null) return s;
            s.Res = Mathf.Clamp(J.Int(g, "resolution", s.Res), 0, Resolutions.Length - 1);
            s.Fullscreen = J.Bool(g, "fullscreen", s.Fullscreen);
            s.Enhanced = J.Bool(g, "enhanced", s.Enhanced);
            s.Scale = Mathf.Clamp(J.Int(g, "scale_3d", s.Scale), 0, Scales.Length - 1);
            return s;
        }

        public void Save() => WriteSection("graphics", new Dictionary<string, object> { ["resolution"] = Res, ["fullscreen"] = Fullscreen, ["enhanced"] = Enhanced, ["scale_3d"] = Scale });

        /// <summary>Janela e antisserrilhado (chame no começo do jogo e quando mudar).</summary>
        public void ApplyWindow(Viewport vp)
        {
            if (DisplayServer.GetName() == "headless") return;
            if (Fullscreen) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
            else
            {
                if (DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                var size = Resolutions[Res];
                var screen = DisplayServer.ScreenGetUsableRect();
                if (screen.Size.X > 0) size = new Vector2I(Mathf.Min(size.X, screen.Size.X), Mathf.Min(size.Y, screen.Size.Y));
                DisplayServer.WindowSetSize(size);
                if (screen.Size.X > 0) DisplayServer.WindowSetPosition(screen.Position + (screen.Size - size) / 2);
            }
            if (vp != null)
            {
                vp.Msaa3D = Enhanced ? Viewport.Msaa.Msaa4X : Viewport.Msaa.Msaa2X;
                vp.ScreenSpaceAA = Enhanced ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
                vp.AnisotropicFilteringLevel = Enhanced ? Viewport.AnisotropicFiltering.Anisotropy16X : Viewport.AnisotropicFiltering.Anisotropy2X;
                vp.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear;
                vp.Scaling3DScale = Scales[Scale];
                vp.TextureMipmapBias = Enhanced ? -0.5f : 0f;   // texturas mais nítidas de longe
            }
        }

        /// <summary>Ambiente 3D: brilho suave e um pouco mais de contraste/cor no modo melhorado.</summary>
        public void ApplyEnv(Environment e, float weatherSat = 1f)
        {
            e.GlowEnabled = Enhanced;
            if (Enhanced)
            {
                e.GlowIntensity = 0.45f; e.GlowStrength = 0.9f; e.GlowBloom = 0.02f; e.GlowHdrThreshold = 1.2f;
                e.GlowBlendMode = Environment.GlowBlendModeEnum.Softlight;
            }
            e.AdjustmentEnabled = true;
            e.AdjustmentContrast = Enhanced ? 1.06f : 1f;
            e.AdjustmentSaturation = (Enhanced ? 1.08f : 1f) * weatherSat;
        }
    }
}
