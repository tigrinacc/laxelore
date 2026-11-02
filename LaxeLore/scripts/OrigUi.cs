using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using CoreJson = LaxeLore.Core.Data.Json;

namespace LaxeLore
{
    /// <summary>
    /// Um controle da interface original (GameUI.UID → data/ui.json, gerado por tools/build_ui.py).
    /// Coordenadas em pixels de uma tela 1024×768, relativas ao pai.
    /// </summary>
    public sealed class UiDef
    {
        public int Id, X, Y, W, H, Parent, Next, Child, Align, Sid = -1, FontHeight = 9, FontWeight = 400;
        public string Kind = "", Name = "", Note = "";
        public bool Visible, Toggle;
        public UiImg Img;
        public UiImg[] States = Array.Empty<UiImg>();
        public int[] Draw;
        public Color Color = Colors.White, Outline = new Color(0, 0, 0, 0);
        public float Value;
        public int GaugeW, GaugeH;
        public UiImg Nine;
        public int[] NineMargin;
    }

    public sealed class UiImg
    {
        public string File;
        public Rect2 Src;
    }

    /// <summary>Banco da interface original: definições, texturas e textos (em português).</summary>
    public static class OrigUiDb
    {
        static Dictionary<int, UiDef> byId;
        static Dictionary<string, UiDef> byName;
        static Dictionary<string, string> strings;
        static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();
        public static bool Loaded => byId != null && byId.Count > 0;

        public static void Load()
        {
            if (byId != null) return;
            byId = new Dictionary<int, UiDef>();
            byName = new Dictionary<string, UiDef>();
            strings = new Dictionary<string, string>();
            if (FileAccess.FileExists("res://data/ui_strings_pt.json"))
                foreach (var kv in J.Obj(CoreJson.Parse(FileAccess.GetFileAsString("res://data/ui_strings_pt.json")), "") ?? AsObj(CoreJson.Parse(FileAccess.GetFileAsString("res://data/ui_strings_pt.json"))))
                    strings[kv.Key] = kv.Value as string ?? "";
            if (!FileAccess.FileExists("res://data/ui.json")) { GD.PushWarning("data/ui.json não existe (rode tools/build_ui.py)"); return; }
            // ui.json: interface de 2007 (base); ui2008.json: só as janelas novas do cliente de 2008 (ids +100000)
            foreach (var file in new[] { "res://data/ui.json", "res://data/ui2008.json" })
            {
            if (!FileAccess.FileExists(file)) continue;
            var root = CoreJson.Parse(FileAccess.GetFileAsString(file));
            foreach (var o in J.Arr(root, "controls"))
            {
                var d = new UiDef
                {
                    Id = J.Int(o, "id"), Kind = J.Str(o, "kind"), Name = J.Str(o, "name"), Note = J.Str(o, "note"),
                    X = J.Int(o, "x"), Y = J.Int(o, "y"), W = J.Int(o, "w"), H = J.Int(o, "h"),
                    Visible = J.Bool(o, "visible"), Parent = J.Int(o, "parent", -1), Next = J.Int(o, "next", -1),
                    Child = J.Int(o, "child", -1), Align = J.Int(o, "align"), Sid = J.Int(o, "sid", -1),
                    Toggle = J.Bool(o, "toggle"), Value = (float)J.Num(o, "value"),
                    GaugeW = J.Int(o, "gw"), GaugeH = J.Int(o, "gh"),
                };
                d.Img = ReadImg(J.Obj(o, "img"));
                var nine = J.Obj(o, "nine");
                if (nine != null) { d.Nine = ReadImg(nine); d.NineMargin = J.Ints(nine, "margin").ToArray(); }
                var st = J.Arr(o, "states");
                if (st != null) d.States = st.Select(x => ReadImg(x as Dictionary<string, object>)).ToArray();
                var dr = J.Ints(o, "draw");
                if (dr.Count == 4) d.Draw = dr.ToArray();
                var f = J.Obj(o, "font");
                if (f != null) { d.FontHeight = J.Int(f, "height", 9); d.FontWeight = J.Int(f, "weight", 400); }
                d.Color = ReadColor(J.Arr(o, "color"), Colors.White);
                d.Outline = ReadColor(J.Arr(o, "outline"), new Color(0, 0, 0, 0));
                byId[d.Id] = d;
                if (!byName.ContainsKey(d.Name)) byName[d.Name] = d;
            }
            }
        }

        static Dictionary<string, object> AsObj(object o) => o as Dictionary<string, object>;

        static UiImg ReadImg(Dictionary<string, object> o)
        {
            if (o == null) return null;
            var s = J.Ints(o, "src");
            return new UiImg { File = J.Str(o, "file"), Src = s.Count == 4 ? new Rect2(s[0], s[1], s[2], s[3]) : new Rect2() };
        }

        static Color ReadColor(List<object> a, Color def)
        {
            if (a == null || a.Count < 4) return def;
            return new Color((float)(double)a[0] / 255f, (float)(double)a[1] / 255f, (float)(double)a[2] / 255f, (float)(double)a[3] / 255f);
        }

        public static UiDef Get(int id) { Load(); return byId.TryGetValue(id, out var d) ? d : null; }
        public static UiDef Get(string name) { Load(); return byName.TryGetValue(name, out var d) ? d : null; }

        /// <summary>Filhos na ordem original (o primeiro fica por cima).</summary>
        public static List<UiDef> Children(UiDef d)
        {
            var outp = new List<UiDef>();
            int k = d.Child;
            var seen = new HashSet<int>();
            while (k != -1 && byId.TryGetValue(k, out var c) && seen.Add(k)) { outp.Add(c); k = c.Next; }
            return outp;
        }

        public static string Text(int sid)
        {
            Load();
            return sid >= 0 && strings.TryGetValue(sid.ToString(), out var s) ? s : "";
        }

        public static Texture2D Tex(string file)
        {
            if (string.IsNullOrEmpty(file)) return null;
            if (texCache.TryGetValue(file, out var t)) return t;
            string dir = System.IO.Path.GetDirectoryName(file)?.Replace('\\', '/') ?? "";
            string p = $"res://assets/ui/orig/{(dir == "" ? "" : dir + "/")}{System.IO.Path.GetFileNameWithoutExtension(file)}.png";
            t = ResourceLoader.Exists(p) ? GD.Load<Texture2D>(p) : null;
            texCache[file] = t;
            return t;
        }

        /// <summary>Recorte da textura (src) como AtlasTexture; src vazio = textura inteira.</summary>
        public static Texture2D Region(UiImg img)
        {
            var t = Tex(img?.File);
            if (t == null) return null;
            var src = img.Src;
            if (src.Size.X <= 0 || src.Size.Y <= 0) return t;
            if (src.Position == Vector2.Zero && src.Size == t.GetSize()) return t;
            return new AtlasTexture { Atlas = t, Region = src };
        }

        public static int FontPx(int height) => Mathf.Max(9, Mathf.RoundToInt(height * 1.34f));
    }

    /// <summary>Botão original: desenha a textura do estado (normal, sobre, pressionado, desabilitado)
    /// no retângulo "draw" relativo ao botão; o tamanho do controle é a área clicável.</summary>
    public partial class UiButton : BaseButton
    {
        public override GodotObject _MakeCustomTooltip(string forText) => RichTip.Build(forText);
        public UiDef Def;
        Texture2D[] tex;
        public Texture2D Icon;   // ícone extra (ex.: item/skill), desenhado no tamanho do botão

        public override void _Ready()
        {
            tex = Def.States.Select(OrigUiDb.Region).ToArray();
            overlay = Def.States.Select(st => st != null && st.Src.Size.X <= 0).ToArray();
            // botões "marcáveis" têm os estados 4..6 (marcado); sem eles, a seleção é desenhada por fora
            ToggleMode = Def.Toggle && tex.Length > 4 && tex[4] != null;
            MouseFilter = MouseFilterEnum.Stop;
            FocusMode = FocusModeEnum.None;
            MouseEntered += QueueRedraw;
            MouseExited += QueueRedraw;
            ButtonDown += QueueRedraw;
            ButtonUp += QueueRedraw;
            Toggled += _ => QueueRedraw();
        }

        bool[] overlay;
        Texture2D State(int i) => i < tex.Length && tex[i] != null ? tex[i] : (tex.Length > 0 ? tex[0] : null);

        public override void _Draw()
        {
            int k;
            bool on = ToggleMode && ButtonPressed;
            if (Disabled) k = tex.Length > 3 && tex[3] != null && !overlay[3] ? 3 : 0;
            else if (IsPressed()) k = on ? 6 : 2;
            else if (IsHovered()) k = on ? 5 : 1;
            else k = on ? 4 : 0;
            var t = State(k);
            var r0 = Def.Draw != null && Def.Draw[2] > 0 ? new Rect2(Def.Draw[0], Def.Draw[1], Def.Draw[2], Def.Draw[3]) : (t != null ? new Rect2(Vector2.Zero, t.GetSize()) : new Rect2());
            // botão alargado pelo código (ex.: "Novo personagem"): a arte estica junto
            if (Def.W > 0 && Def.H > 0 && (Mathf.Abs(Size.X - Def.W) > 0.5f || Mathf.Abs(Size.Y - Def.H) > 0.5f))
            {
                var k2 = new Vector2(Size.X / Def.W, Size.Y / Def.H);
                r0 = new Rect2(r0.Position * k2, r0.Size * k2);
            }
            var mod = Disabled ? new Color(0.6f, 0.6f, 0.6f) : Colors.White;
            // estado sem recorte = moldura por cima da imagem normal (ícones de símbolo)
            if (k < overlay.Length && overlay[k] && k != 0 && State(0) != null) DrawTextureRect(State(0), r0, false, mod);
            if (t != null) DrawTextureRect(t, r0, false, mod);
            if (Icon != null) DrawTextureRect(Icon, new Rect2(Vector2.Zero, Size), false);
        }
    }

    /// <summary>Medidor original (HP, MP, EXP, carregamento): o 1º grupo filho é a parte cheia
    /// e é recortado na largura proporcional ao valor.</summary>
    public partial class UiGauge : Control
    {
        public Control Clip;
        public float Full = 1;
        float v = 1;
        public float Value
        {
            get => v;
            set { v = Mathf.Clamp(value, 0, 1); if (Clip != null) Clip.Size = new Vector2(Full * v, Clip.Size.Y); }
        }
    }

    /// <summary>Espaço de item/skill (32×32) da interface original.</summary>
    public partial class UiSlot : Control
    {
        public UiDef Def;
        public Texture2D Icon;
        public string Badge = "";
        public bool Dim;
        public float Cooldown;   // 0..1, parte coberta
        public event Action<UiSlot> LeftClick, RightClick;
        public object Tag;
        /// <summary>Arrastar e soltar: o que este espaço carrega ("inv:3", "skill:111", ...)
        /// e o que ele aceita.</summary>
        public Func<string> DragPayload;
        public Func<string, bool> Accepts;
        public Action<string> Dropped;

        public override void _Ready() { MouseFilter = MouseFilterEnum.Stop; }

        public override GodotObject _MakeCustomTooltip(string forText) => RichTip.Build(forText);

        public override Variant _GetDragData(Vector2 atPosition)
        {
            var d = DragPayload?.Invoke();
            if (string.IsNullOrEmpty(d) || Icon == null) return default;
            var prev = new TextureRect { Texture = Icon, Size = Size, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Modulate = new Color(1, 1, 1, 0.8f) };
            var holder = new Control();
            holder.AddChild(prev);
            prev.Position = -Size / 2;
            SetDragPreview(holder);
            return d;
        }

        public override bool _CanDropData(Vector2 atPosition, Variant data)
            => data.VariantType == Variant.Type.String && Accepts != null && Accepts((string)data);

        public override void _DropData(Vector2 atPosition, Variant data) => Dropped?.Invoke((string)data);

        public override void _GuiInput(InputEvent e)
        {
            if (e is InputEventMouseButton mb && mb.Pressed)
            {
                if (mb.ButtonIndex == MouseButton.Left) { if (mb.DoubleClick) RightClick?.Invoke(this); else LeftClick?.Invoke(this); AcceptEvent(); }
                else if (mb.ButtonIndex == MouseButton.Right) { RightClick?.Invoke(this); AcceptEvent(); }
            }
        }

        public override void _Draw()
        {
            if (Icon != null) DrawTextureRect(Icon, new Rect2(Vector2.Zero, Size), false, Dim ? new Color(1, 0.45f, 0.45f) : Colors.White);
            if (Cooldown > 0) DrawRect(new Rect2(0, 0, Size.X, Size.Y * Cooldown), new Color(0, 0, 0, 0.6f));
            if (Badge != "")
            {
                var f = ThemeDB.FallbackFont;
                DrawString(f, new Vector2(1, Size.Y - 2), Badge, HorizontalAlignment.Left, -1, 11, Colors.White);
            }
        }
    }

    /// <summary>
    /// Uma árvore da interface original montada em nós Godot. Acha controles pelo nome original
    /// (ex.: "INTER_LOGIN_START_BUTTON") com <see cref="N{T}"/>.
    /// </summary>
    public partial class OrigView : Control
    {
        public readonly Dictionary<string, List<Control>> Named = new Dictionary<string, List<Control>>();
        public readonly Dictionary<int, Control> ById = new Dictionary<int, Control>();
        public UiDef RootDef;
        static Font font;

        /// <summary>
        /// Fonte do texto comum (descrições, chat, falas, números das janelas): sem serifa, a mais fácil de ler.
        /// PROJETO, divisão das fontes: Morris Roman nos títulos (janelas, dicas, área) e nos números de combate;
        /// White Storm nos nomes (NPCs, jogadores, itens no chão, quem fala no diálogo); esta no resto.
        /// </summary>
        public static Font UiFont => font ??= new SystemFont { FontNames = new[] { "Noto Sans", "DejaVu Sans", "Arial", "Segoe UI", "Tahoma" }, Antialiasing = TextServer.FontAntialiasing.Gray };

        static Font deco;
        /// <summary>White Storm (do usuário) com os acentos de tools/fix_whitestorm.py, um pouco mais grossa e maior.</summary>
        public static Font NameFont
        {
            get
            {
                if (deco != null) return deco;
                if (ResourceLoader.Exists("res://assets/fonts/WhiteStormPT.ttf") && GD.Load<FontFile>("res://assets/fonts/WhiteStormPT.ttf") is FontFile ws)
                {
                    ws.Fallbacks = new Godot.Collections.Array<Font> { UiFont };
                    deco = new FontVariation { BaseFont = ws, VariationEmbolden = 0.45f, VariationTransform = new Transform2D(1.28f, 0, 0, 1.28f, 0, 0), SpacingGlyph = 1 };
                }
                else deco = UiFont;
                return deco;
            }
        }

        /// <summary>Monta a árvore do controle <paramref name="rootName"/> (com posição relativa à tela).</summary>
        public static OrigView Build(string rootName, bool forceVisible = true)
        {
            OrigUiDb.Load();
            var d = OrigUiDb.Get(rootName);
            var v = new OrigView { RootDef = d, Name = rootName, MouseFilter = MouseFilterEnum.Ignore };
            if (d == null) { GD.PushWarning("controle original não encontrado: " + rootName); return v; }
            var c = v.Make(d);
            if (forceVisible) c.Visible = true;
            v.AddChild(c);
            return v;
        }

        /// <summary>Todos os nós com esse nome original (há nomes repetidos, como INTER_NEW_IMAGE).</summary>
        public List<Control> All(string name) => Named.TryGetValue(name, out var l) ? l : new List<Control>();

        public T N<T>(string name) where T : Control => All(name).OfType<T>().FirstOrDefault();
        public Control N(string name) => All(name).FirstOrDefault();

        Control Make(UiDef d)
        {
            Control c;
            switch (d.Kind)
            {
                case "image":
                    var tr = new TextureRect
                    {
                        Texture = OrigUiDb.Region(d.Img), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore,
                    };
                    if (d.W == 0 && d.H == 0 && d.Img != null) tr.Size = d.Img.Src.Size;
                    // PROJETO: sem a linha de direitos do cliente original (Copyright.bmp)
                    if ((d.Note ?? "").Contains("Copyright", System.StringComparison.OrdinalIgnoreCase) || (d.Img?.File ?? "").Contains("Copyright", System.StringComparison.OrdinalIgnoreCase)) tr.Visible = false;
                    c = tr;
                    break;
                case "button":
                    c = new UiButton { Def = d };
                    break;
                case "text":
                    c = MakeLabel(d);
                    break;
                case "edit":
                    c = MakeEdit(d);
                    break;
                case "gauge":
                    c = new UiGauge { MouseFilter = MouseFilterEnum.Ignore };
                    break;
                case "slot":
                    c = new UiSlot { Def = d };
                    break;
                case "msgbox":
                    var np = new NinePatchRect { Texture = OrigUiDb.Tex(d.Nine?.File), MouseFilter = MouseFilterEnum.Stop };
                    if (d.Nine != null)
                    {
                        np.RegionRect = d.Nine.Src;
                        np.PatchMarginLeft = d.NineMargin[0]; np.PatchMarginTop = d.NineMargin[1];
                        np.PatchMarginRight = d.NineMargin[2]; np.PatchMarginBottom = d.NineMargin[3];
                    }
                    c = np;
                    break;
                case "window":
                    c = new Control { MouseFilter = MouseFilterEnum.Stop };
                    break;
                default:
                    c = new Control { MouseFilter = MouseFilterEnum.Ignore };
                    break;
            }
            c.Name = $"{d.Name}_{d.Id}";
            c.Position = new Vector2(d.X, d.Y);
            if (!(c is TextureRect t0 && d.W == 0 && d.H == 0)) c.Size = new Vector2(d.W, d.H);
            c.Visible = d.Visible;
            c.SetMeta("ui_id", d.Id);
            if (!Named.TryGetValue(d.Name, out var list)) Named[d.Name] = list = new List<Control>();
            list.Add(c);
            ById[d.Id] = c;
            // o primeiro filho da corrente fica por cima: adiciona do último para o primeiro
            var kids = OrigUiDb.Children(d);
            for (int i = kids.Count - 1; i >= 0; i--) c.AddChild(Make(kids[i]));
            if (c is UiGauge g) SetupGauge(g, d, kids);
            return c;
        }

        void SetupGauge(UiGauge g, UiDef d, List<UiDef> kids)
        {
            var groups = kids.Where(k => k.Kind == "group").ToList();
            var fillDef = groups.FirstOrDefault();
            if (fillDef == null || !ById.TryGetValue(fillDef.Id, out var fill)) return;
            float extent = 0, hh = d.H;
            foreach (var im in OrigUiDb.Children(fillDef))
            {
                extent = Mathf.Max(extent, im.X + im.W);
                hh = Mathf.Max(hh, im.Y + im.H);
            }
            float full = d.GaugeW > 0 ? d.GaugeW : Mathf.Max(d.W, extent);
            // barra com uma imagem curta (ex.: Gage_Red01 de 25 px): estica até o tamanho real
            if (extent > 0 && extent < full * 0.8f)
                foreach (var gd in groups)
                    if (ById.TryGetValue(gd.Id, out var gc))
                        foreach (var im in gc.GetChildren().OfType<Control>())
                        {
                            float k = full / extent;
                            im.Position = new Vector2(im.Position.X * k, im.Position.Y);
                            im.Size = new Vector2(im.Size.X * k, im.Size.Y);
                        }
            var clip = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore, Position = fill.Position, Size = new Vector2(full, hh), Name = "Clip" };
            int idx = fill.GetIndex();
            g.RemoveChild(fill);
            fill.Position = Vector2.Zero;
            clip.AddChild(fill);
            g.AddChild(clip);
            g.MoveChild(clip, idx);
            g.Clip = clip;
            g.Full = full;
            g.Value = d.Value > 0 ? d.Value : 1;
        }

        static Label MakeLabel(UiDef d)
        {
            var l = new FitLabel { MouseFilter = MouseFilterEnum.Ignore, ClipText = false };
            l.AddThemeFontOverride("font", UiFont);
            l.AddThemeFontSizeOverride("font_size", OrigUiDb.FontPx(d.FontHeight));
            l.AddThemeColorOverride("font_color", d.Color);
            if (d.Outline.A > 0)
            {
                l.AddThemeColorOverride("font_outline_color", d.Outline);
                l.AddThemeConstantOverride("outline_size", 3);
            }
            else
            {
                l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.7f));
                l.AddThemeConstantOverride("shadow_offset_x", 1);
                l.AddThemeConstantOverride("shadow_offset_y", 1);
            }
            switch (d.Align)
            {
                case 0:   // em cima, à esquerda, várias linhas
                    l.HorizontalAlignment = HorizontalAlignment.Left;
                    l.VerticalAlignment = VerticalAlignment.Top;
                    l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                    break;
                case 3: l.HorizontalAlignment = HorizontalAlignment.Left; l.VerticalAlignment = VerticalAlignment.Center; break;
                case 5: l.HorizontalAlignment = HorizontalAlignment.Right; l.VerticalAlignment = VerticalAlignment.Center; break;
                case 7: l.HorizontalAlignment = HorizontalAlignment.Center; l.VerticalAlignment = VerticalAlignment.Bottom; break;
                default: l.HorizontalAlignment = HorizontalAlignment.Center; l.VerticalAlignment = VerticalAlignment.Center; break;
            }
            l.Text = OrigUiDb.Text(d.Sid);
            // PROJETO: títulos das janelas (texto em negrito na faixa de cima de um *_WINDOW) na fonte Morris Roman
            if (d.FontWeight >= 700 && d.Y <= 16 && d.Name.EndsWith("_TEXT") && OrigUiDb.Get(d.Parent) is UiDef pd && pd.Name.EndsWith("_WINDOW"))
            {
                l.AddThemeFontOverride("font", RichTip.TitleFont);
                l.AddThemeFontSizeOverride("font_size", OrigUiDb.FontPx(d.FontHeight) + 3);
            }
            return l;
        }

        static LineEdit MakeEdit(UiDef d)
        {
            var e = new LineEdit { Flat = true, CaretBlink = true, ContextMenuEnabled = false };
            var empty = new StyleBoxEmpty();
            e.AddThemeStyleboxOverride("normal", empty);
            e.AddThemeStyleboxOverride("focus", empty);
            e.AddThemeStyleboxOverride("read_only", empty);
            e.AddThemeFontOverride("font", UiFont);
            e.AddThemeFontSizeOverride("font_size", OrigUiDb.FontPx(d.FontHeight));
            e.AddThemeColorOverride("font_color", new Color(0.95f, 0.92f, 0.85f));
            e.AddThemeColorOverride("caret_color", new Color(1, 0.9f, 0.6f));
            e.AddThemeConstantOverride("minimum_character_width", 0);
            // a caixa original é baixa para a fonte: o texto saía para baixo da caixa (chat). Ajusta a fonte à altura.
            int px = OrigUiDb.FontPx(d.FontHeight);
            e.Resized += () =>
            {
                int fit = Mathf.Max(9, Mathf.Min(px, (int)((e.Size.Y - 2) / 1.3f)));
                e.AddThemeFontSizeOverride("font_size", fit);
            };
            return e;
        }

        /// <summary>Atalho: texto de um rótulo original.</summary>
        public void SetText(string name, string text)
        {
            foreach (var l in All(name).OfType<Label>()) l.Text = text;
        }

        public void Show(string name, bool on)
        {
            foreach (var c in All(name)) c.Visible = on;
        }

        public void OnPress(string name, Action a)
        {
            foreach (var b in All(name).OfType<BaseButton>()) b.Pressed += () => { Sfx.I?.Ui("click", 0.6f); a(); };
        }
    }

    /// <summary>
    /// Rótulo de uma linha que diminui a fonte quando o texto (traduzido, mais comprido que o original)
    /// não cabe na caixa: "Novo personagem", abas, botões.
    /// </summary>
    public partial class FitLabel : Label
    {
        string fitted;
        int baseSize;
        public override void _Process(double delta)
        {
            if (fitted == Text || Size.X <= 4 || AutowrapMode != TextServer.AutowrapMode.Off) return;
            fitted = Text;
            if (baseSize == 0) baseSize = GetThemeFontSize("font_size");
            var font = GetThemeFont("font");
            int sz = baseSize;
            while (sz > 8 && font.GetStringSize(Text, HorizontalAlignment.Left, -1, sz).X > Size.X - 2) sz--;
            AddThemeFontSizeOverride("font_size", sz);
        }
    }
}
