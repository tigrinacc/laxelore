using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.World;

namespace LaxeLore
{
    /// <summary>
    /// Desenho do minimapa e do mapa da região com as imagens originais (resource/UI/MiniMap).
    /// A conversão mundo ↔ imagem fica no núcleo (MapDef.MinimapUV), assim o Unity usa a mesma.
    /// As janelas em volta (moldura, botões, títulos) são as originais, montadas pelo Hud.
    /// </summary>
    public static class MapTex
    {
        public static Texture2D Load(string name)
        {
            string p = $"res://assets/ui/{name}.png";
            return ResourceLoader.Exists(p) ? GD.Load<Texture2D>(p) : null;
        }

        public static Texture2D MapImage(MapDef m)
        {
            if (m == null || string.IsNullOrEmpty(m.MinimapImage)) return null;
            string p = "res://" + m.MinimapImage;
            return ResourceLoader.Exists(p) ? GD.Load<Texture2D>(p) : null;
        }

        /// <summary>Recorte redondo: mostra um pedaço da imagem centrado no jogador.</summary>
        public const string CircleShader = @"
shader_type canvas_item;
uniform sampler2D map_tex : filter_linear, repeat_disable;
uniform vec2 center_uv = vec2(0.5);
uniform vec2 span_uv = vec2(0.2);
void fragment() {
    vec2 d = UV - vec2(0.5);
    vec2 uv = center_uv + d * span_uv;
    vec4 c = texture(map_tex, uv);
    if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) c = vec4(0.03, 0.07, 0.12, 1.0);
    float r = length(d);
    c.a = 1.0 - smoothstep(0.47, 0.5, r);
    COLOR = c;
}";

        /// <summary>A seta aponta para cima; no mapa, +Z do mundo é para baixo.</summary>
        public static float ArrowAngle(float facing) => Mathf.Pi - facing;
    }

    /// <summary>Minimapa redondo dentro da máscara original (INTER_MINIMAP_MASK_IMAGE, 128×128).</summary>
    public partial class MiniMapDraw : Control
    {
        public WorldView W;
        static readonly float[] Spans = { 60, 120, 240 };   // metros no diâmetro
        public int ZoomLevel = 1;
        ColorRect mapRect;
        ShaderMaterial mat;
        Texture2D icoPlayer, icoNpc, icoMon;
        public bool HasMap { get; private set; }
        Vector2 center, spanUv;

        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Stop;
            var tex = MapTex.MapImage(W.Sim.Map);
            HasMap = tex != null;
            icoPlayer = OrigUiDb.Tex("minimap_icon_player.tga");
            icoNpc = OrigUiDb.Tex("minimap_icon_npc.tga");
            icoMon = OrigUiDb.Tex("minimap_icon_monster.tga");
            mat = new ShaderMaterial { Shader = new Shader { Code = MapTex.CircleShader } };
            mat.SetShaderParameter("map_tex", tex);
            mapRect = new ColorRect { Material = mat, Size = Size, MouseFilter = MouseFilterEnum.Ignore, Visible = HasMap, ShowBehindParent = true };
            AddChild(mapRect);
            TooltipText = "Clique: mapa da região (M)";
        }

        public void Zoom(int dir) => ZoomLevel = Mathf.Clamp(ZoomLevel + dir, 0, Spans.Length - 1);

        public override void _Process(double delta)
        {
            var sim = W?.Sim;
            if (sim?.Player == null || !HasMap || !IsVisibleInTree()) return;
            var m = sim.Map;
            var (u, v) = m.MinimapUV(sim.Player.X, sim.Player.Z);
            var b = m.MinimapBounds;
            float span = Spans[ZoomLevel];
            spanUv = new Vector2(span / (b[2] - b[0]), span / (b[3] - b[1]));
            center = new Vector2(u, v);
            mat.SetShaderParameter("center_uv", center);
            mat.SetShaderParameter("span_uv", spanUv);
            QueueRedraw();
        }

        public override void _Draw()
        {
            var sim = W?.Sim;
            if (sim?.Player == null || !HasMap) return;
            var m = sim.Map;
            var half = Size / 2;
            foreach (var e in sim.Entities.Values)
            {
                if (e is PlayerEntity || e.Dead || !e.Visible) continue;
                var ico = e is NpcEntity ? icoNpc : e is MonsterEntity ? icoMon : null;
                if (ico == null) continue;
                var (u, v) = m.MinimapUV(e.X, e.Z);
                var d = new Vector2((u - center.X) / spanUv.X, (v - center.Y) / spanUv.Y);
                if (d.Length() > 0.46f) continue;
                DrawTextureRect(ico, new Rect2(half + d * Size - new Vector2(4, 4), new Vector2(8, 8)), false);
            }
            if (icoPlayer != null)
            {
                DrawSetTransform(half, MapTex.ArrowAngle(sim.Player.Facing), Vector2.One);
                DrawTextureRect(icoPlayer, new Rect2(-8, -8, 16, 16), false);
                DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            }
        }

        public override void _GuiInput(InputEvent e)
        {
            if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
            {
                W.Hud.ToggleMap();
                AcceptEvent();
            }
        }
    }

    /// <summary>
    /// Mapa da região (janela INTER_MAP_WINDOW, imagem 512×512): NPCs (nome com o mouse em cima),
    /// porto e jogador; clicar num ponto anda até lá.
    /// </summary>
    public partial class BigMapDraw : Control
    {
        public WorldView W;
        public Texture2D Tex;
        Texture2D icoPlayer, icoNpc;
        Vector2 mouse = new Vector2(-100, -100);

        public override void _Ready()
        {
            icoPlayer = OrigUiDb.Tex("minimap_icon_player.tga");
            icoNpc = OrigUiDb.Tex("minimap_icon_npc.tga");
            MouseFilter = MouseFilterEnum.Stop;
        }

        public override void _Process(double delta) { if (IsVisibleInTree()) QueueRedraw(); }

        public override void _GuiInput(InputEvent e)
        {
            if (e is InputEventMouseMotion mm) mouse = mm.Position;
            else if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left && Tex != null)
            {
                var m = W.Sim.Map;
                var (x, z) = m.MinimapWorld(mb.Position.X / Size.X, mb.Position.Y / Size.Y);
                var cell = W.Grid.CellOf(x, z);
                if (!W.Grid.Inside(cell.x, cell.y)) return;
                W.Sim.CmdMove(x, z, true);
                W.Hud.Log($"Indo para ({(int)x}, {(int)-z}).");
                AcceptEvent();
            }
        }

        Vector2 ToScreen(float x, float z)
        {
            var (u, v) = W.Sim.Map.MinimapUV(x, z);
            return new Vector2(u * Size.X, v * Size.Y);
        }

        public override void _Draw()
        {
            if (Tex == null) { DrawString(OrigView.UiFont, new Vector2(20, 40), "Este mapa não tem imagem.", HorizontalAlignment.Left, -1, 16); return; }
            DrawTextureRect(Tex, new Rect2(Vector2.Zero, Size), false);
            var sim = W.Sim;
            var font = OrigView.UiFont;
            NpcEntity hover = null;
            float best = 10;
            foreach (var n in sim.Entities.Values.OfType<NpcEntity>())
            {
                var s = ToScreen(n.X, n.Z);
                if (icoNpc != null) DrawTextureRect(icoNpc, new Rect2(s - new Vector2(4, 4), new Vector2(8, 8)), false);
                float d = s.DistanceTo(mouse);
                if (d < best) { best = d; hover = n; }
            }
            if (sim.Map.Port != null)
            {
                var (px, pz) = W.Grid.CellCenter(sim.Map.Port.ArrivalX, sim.Map.Port.ArrivalY);
                var s = ToScreen(px, pz);
                DrawCircle(s, 6, new Color(0.2f, 0.6f, 1f, 0.9f));
                DrawString(font, s + new Vector2(9, 5), "Porto", HorizontalAlignment.Left, -1, 13, new Color(0.7f, 0.9f, 1f));
            }
            var p = sim.Player;
            var ps = ToScreen(p.X, p.Z);
            if (icoPlayer != null)
            {
                DrawSetTransform(ps, MapTex.ArrowAngle(p.Facing), Vector2.One);
                DrawTextureRect(icoPlayer, new Rect2(-9, -9, 18, 18), false);
                DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            }
            if (p.Path != null && p.Path.Count > 0)
            {
                var last = p.Path[p.Path.Count - 1];
                DrawCircle(ToScreen(last.x, last.z), 4, new Color(1, 0.85f, 0.2f));
            }
            if (hover != null)
            {
                var s = ToScreen(hover.X, hover.Z);
                string txt = $"{hover.Def.Name} — {hover.Def.Title}";
                var sz = font.GetStringSize(txt, HorizontalAlignment.Left, -1, 13);
                var at = s + new Vector2(10, -10);
                if (at.X + sz.X > Size.X) at.X = s.X - sz.X - 10;
                DrawRect(new Rect2(at - new Vector2(4, sz.Y - 2), sz + new Vector2(8, 6)), new Color(0, 0, 0, 0.75f));
                DrawString(font, at, txt, HorizontalAlignment.Left, -1, 13, UiKit.Gold);
            }
        }

        public string PositionText()
        {
            if (mouse.X < 0 || Tex == null) return "";
            var (x, z) = W.Sim.Map.MinimapWorld(mouse.X / Size.X, mouse.Y / Size.Y);
            return $"{(int)x}, {(int)-z}";
        }
    }
}
