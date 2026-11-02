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
        /// <summary>Marca de quest no mapa: "!" ou "?" com contorno preto (PROJETO).</summary>
        public static void DrawQuestMark(CanvasItem c, Vector2 at, string mark, Color col, int size)
        {
            // bolinha da cor da marca com borda escura e o sinal em preto por dentro: aparece em qualquer fundo
            float r = size * 0.45f;
            c.DrawCircle(at, r + 1.5f, new Color(0, 0, 0, 0.85f));
            c.DrawCircle(at, r, col);
            var f = OrigView.UiFont;
            int fs = Mathf.RoundToInt(size * 0.8f);
            var sz = f.GetStringSize(mark, HorizontalAlignment.Left, -1, fs);
            c.DrawString(f, at + new Vector2(-sz.X / 2, fs * 0.36f), mark, HorizontalAlignment.Left, -1, fs, new Color(0.1f, 0.07f, 0f));
        }

        /// <summary>Marca de chefe (PROJETO): círculo vermelho com borda dourada e um halo que pulsa.</summary>
        public static void DrawBoss(CanvasItem c, Vector2 at, float r, float pulse)
        {
            c.DrawCircle(at, r * (1.4f + 0.5f * pulse), new Color(1f, 0.15f, 0.1f, 0.25f + 0.25f * pulse));
            c.DrawCircle(at, r, new Color(0.85f, 0.1f, 0.08f));
            c.DrawArc(at, r, 0, Mathf.Tau, 20, new Color(1f, 0.85f, 0.3f), 1.5f);
            // "chifres": dois triângulos em cima, para não confundir com monstro comum
            c.DrawColoredPolygon(new[] { at + new Vector2(-r * 0.8f, -r * 0.5f), at + new Vector2(-r * 0.3f, -r * 0.8f), at + new Vector2(-r * 1.1f, -r * 1.5f) }, new Color(1f, 0.85f, 0.3f));
            c.DrawColoredPolygon(new[] { at + new Vector2(r * 0.8f, -r * 0.5f), at + new Vector2(r * 0.3f, -r * 0.8f), at + new Vector2(r * 1.1f, -r * 1.5f) }, new Color(1f, 0.85f, 0.3f));
        }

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
                if (e is MonsterEntity bm && bm.Def.IsBoss) continue;   // chefes vêm depois, por cima
                var ico = e is NpcEntity ? icoNpc : e is MonsterEntity ? icoMon : null;
                if (ico == null) continue;
                var (u, v) = m.MinimapUV(e.X, e.Z);
                var d = new Vector2((u - center.X) / spanUv.X, (v - center.Y) / spanUv.Y);
                if (d.Length() > 0.46f) continue;
                DrawTextureRect(ico, new Rect2(half + d * Size - new Vector2(4, 4), new Vector2(8, 8)), false);
                if (e is NpcEntity qn && W.QuestMark(qn) is var (qm, qc) && qm != "") MapTex.DrawQuestMark(this, half + d * Size - new Vector2(0, 6), qm, qc, 10);
            }
            // chefes vivos: marca vermelha pulsando; fora do alcance do minimapa fica presa na borda, apontando
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 180f);
            foreach (var b in sim.Entities.Values.OfType<MonsterEntity>().Where(x => x.Def.IsBoss && !x.Dead))
            {
                var (u, v) = m.MinimapUV(b.X, b.Z);
                var d = new Vector2((u - center.X) / spanUv.X, (v - center.Y) / spanUv.Y);
                bool edge = d.Length() > 0.42f;
                if (edge) d = d.Normalized() * 0.42f;
                var at = half + d * Size;
                MapTex.DrawBoss(this, at, edge ? 4.5f : 6f, pulse);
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
            // NPCs: ícone, nome pequeno embaixo (sem encavalar) e a marca de quest por cima
            var placed = new System.Collections.Generic.List<Rect2>();
            var npcs = sim.Entities.Values.OfType<NpcEntity>().Where(n => n.Visible).ToList();
            foreach (var n in npcs)
            {
                var s = ToScreen(n.X, n.Z);
                if (icoNpc != null) DrawTextureRect(icoNpc, new Rect2(s - new Vector2(4, 4), new Vector2(8, 8)), false);
                placed.Add(new Rect2(s - new Vector2(4, 4), new Vector2(8, 8)));
                float d = s.DistanceTo(mouse);
                if (d < best) { best = d; hover = n; }
            }
            foreach (var n in npcs.OrderByDescending(n => W.QuestMark(n).mark != ""))
            {
                var s = ToScreen(n.X, n.Z);
                var (qm, qc) = W.QuestMark(n);
                string name = n.Def.Name;
                if (qm == "" && (name.StartsWith("Guarda") || (n.Def.Title ?? "").Contains("Guarda"))) continue;   // guardas: só o ponto
                var sz = font.GetStringSize(name, HorizontalAlignment.Left, -1, 10);
                var r = new Rect2(s.X - sz.X / 2, s.Y + 5, sz.X, sz.Y - 2);
                if (r.Position.X < 0) r.Position = new Vector2(0, r.Position.Y);
                if (r.End.X > Size.X) r.Position = new Vector2(Size.X - r.Size.X, r.Position.Y);
                if (!placed.Any(q => q.Intersects(r)))
                {
                    placed.Add(r);
                    var col = qm != "" ? new Color(1f, 0.9f, 0.55f) : new Color(0.92f, 0.88f, 0.75f, 0.85f);
                    DrawString(font, r.Position + new Vector2(1, sz.Y - 3), name, HorizontalAlignment.Left, -1, 10, new Color(0, 0, 0, 0.8f));
                    DrawString(font, r.Position + new Vector2(0, sz.Y - 4), name, HorizontalAlignment.Left, -1, 10, col);
                }
                if (qm != "") MapTex.DrawQuestMark(this, s + new Vector2(0, -11), qm, qc, 15);
            }
            // legenda
            {
                string lg = "! quest nova    ? entregar quest    ? (cinza) em andamento";
                var lsz = font.GetStringSize(lg, HorizontalAlignment.Left, -1, 11);
                var at = new Vector2(6, Size.Y - 8);
                DrawRect(new Rect2(at - new Vector2(4, lsz.Y - 2), lsz + new Vector2(8, 4)), new Color(0, 0, 0, 0.55f));
                DrawString(font, at, lg, HorizontalAlignment.Left, -1, 11, new Color(1f, 0.88f, 0.5f));
            }
            if (sim.Map.Port != null)
            {
                var (px, pz) = W.Grid.CellCenter(sim.Map.Port.ArrivalX, sim.Map.Port.ArrivalY);
                var s = ToScreen(px, pz);
                DrawCircle(s, 6, new Color(0.2f, 0.6f, 1f, 0.9f));
                DrawString(font, s + new Vector2(9, 5), "Porto", HorizontalAlignment.Left, -1, 13, new Color(0.7f, 0.9f, 1f));
            }
            // chefes: vivo = marca vermelha com o nome; morto = cinza com o tempo para voltar
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 180f);
            foreach (var b in sim.Entities.Values.OfType<MonsterEntity>().Where(x => x.Def.IsBoss))
            {
                var s = ToScreen(b.X, b.Z);
                string label;
                Color col;
                if (!b.Dead) { MapTex.DrawBoss(this, s, 8, pulse); label = $"{b.Def.Name} (nv {b.Def.Level})"; col = new Color(1f, 0.45f, 0.4f); }
                else
                {
                    DrawCircle(s, 5, new Color(0.5f, 0.5f, 0.5f, 0.8f));
                    float left = b.Zone != null ? Mathf.Max(0, Mathf.Max(8f, b.Zone.Respawn) - b.DeadT) : 0;
                    label = $"{b.Def.Name}: volta em {Mathf.CeilToInt(left)} s"; col = new Color(0.75f, 0.75f, 0.75f);
                }
                var sz = font.GetStringSize(label, HorizontalAlignment.Left, -1, 12);
                var at = s + new Vector2(11, 5);
                if (at.X + sz.X > Size.X) at.X = s.X - sz.X - 11;
                DrawRect(new Rect2(at - new Vector2(3, sz.Y - 3), sz + new Vector2(6, 4)), new Color(0, 0, 0, 0.6f));
                DrawString(font, at, label, HorizontalAlignment.Left, -1, 12, col);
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
