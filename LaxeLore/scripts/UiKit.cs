using System.Linq;
using System;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.Rules;

namespace LaxeLore
{
    /// <summary>Peças de interface com o visual do protótipo (painel escuro com borda dourada).</summary>
    public static class UiKit
    {
        public static readonly Color Gold = new Color(1f, 0.85f, 0.5f);
        public static readonly Color Border = new Color(0.6f, 0.48f, 0.25f);

        public static void Style(Label l, int size, Color? color = null)
        {
            l.AddThemeFontSizeOverride("font_size", size);
            l.AddThemeColorOverride("font_outline_color", Colors.Black);
            l.AddThemeConstantOverride("outline_size", 5);
            if (color.HasValue) l.AddThemeColorOverride("font_color", color.Value);
        }

        public static Label Text(string t, int size = 14, Color? color = null)
        {
            var l = new Label { Text = t };
            Style(l, size, color);
            return l;
        }

        public static StyleBoxFlat Box(Color bg, Color border, int bw = 2, int radius = 4, int margin = 10)
        {
            var sb = new StyleBoxFlat { BgColor = bg, BorderColor = border };
            sb.SetBorderWidthAll(bw);
            sb.SetCornerRadiusAll(radius);
            sb.SetContentMarginAll(margin);
            return sb;
        }

        /// <summary>Janela: painel + coluna "V" + título com botão de fechar.</summary>
        public static PanelContainer Window(Control root, string title, Vector2 pos, float width, Action onClose = null)
        {
            var w = new PanelContainer { Position = pos, CustomMinimumSize = new Vector2(width, 0), Visible = false };
            w.AddThemeStyleboxOverride("panel", Box(new Color(0.07f, 0.06f, 0.05f, 0.93f), Border));
            root.AddChild(w);
            var v = new VBoxContainer { Name = "V" };
            v.AddThemeConstantOverride("separation", 6);
            w.AddChild(v);
            var head = new HBoxContainer();
            v.AddChild(head);
            var t = Text(title, 17, Gold);
            t.AddThemeFontOverride("font", RichTip.TitleFont);
            t.Name = "Title";
            t.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            head.AddChild(t);
            var x = new Button { Text = "✕", FocusMode = Control.FocusModeEnum.None, Flat = true };
            x.Pressed += () => { Sfx.I?.Ui("close", 0.6f); w.Visible = false; onClose?.Invoke(); };
            head.AddChild(x);
            return w;
        }

        public static VBoxContainer Body(PanelContainer w) => w.GetNode<VBoxContainer>("V");

        public static ProgressBar Bar(Color c, float width = 280, float height = 18)
        {
            var b = new ProgressBar { CustomMinimumSize = new Vector2(width, height), ShowPercentage = false };
            b.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = c });
            b.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.55f) });
            var l = new Label { Name = "Text", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            l.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            Style(l, 12);
            b.AddChild(l);
            return b;
        }

        public static void SetBar(ProgressBar b, double v, double max, string text)
        {
            b.MaxValue = Math.Max(max, 1);
            b.Value = v;
            b.GetNode<Label>("Text").Text = text;
        }

        public static Button Slot(int size = 48)
        {
            var b = new Button
            {
                CustomMinimumSize = new Vector2(size, size), FocusMode = Control.FocusModeEnum.None,
                ExpandIcon = true, IconAlignment = HorizontalAlignment.Center, ClipText = true,
            };
            var sb = Box(new Color(0.12f, 0.1f, 0.08f, 0.95f), new Color(0.42f, 0.34f, 0.2f), 1, 3, 2);
            b.AddThemeStyleboxOverride("normal", sb);
            var hov = (StyleBoxFlat)sb.Duplicate();
            hov.BorderColor = new Color(1, 0.82f, 0.45f);
            b.AddThemeStyleboxOverride("hover", hov);
            b.AddThemeStyleboxOverride("pressed", hov);
            b.AddThemeFontSizeOverride("font_size", 10);
            return b;
        }

        /// <summary>Botão com a textura dos botões de menu do original (button_menu01).</summary>
        public static Button OrigButton(string text, System.Action a, Vector2 minSize)
        {
            var b = new Button { Text = text, CustomMinimumSize = minSize, FocusMode = Control.FocusModeEnum.None };
            var tex = OrigUiDb.Tex("button_menu01_normal.tga");
            if (tex != null)
            {
                foreach (var (st, file) in new[] { ("normal", "button_menu01_normal.tga"), ("hover", "button_menu01_over.tga"), ("pressed", "button_menu01_push.tga") })
                {
                    var sb = new StyleBoxTexture { Texture = OrigUiDb.Tex(file), RegionRect = new Rect2(0, 0, 91, 22), TextureMarginLeft = 12, TextureMarginRight = 12, TextureMarginTop = 6, TextureMarginBottom = 6 };
                    b.AddThemeStyleboxOverride(st, sb);
                    if (st == "normal") b.AddThemeStyleboxOverride("disabled", sb);
                }
            }
            b.AddThemeColorOverride("font_disabled_color", new Color(0.55f, 0.52f, 0.52f));
            b.AddThemeFontOverride("font", OrigView.UiFont);
            b.AddThemeFontSizeOverride("font_size", 12);
            b.AddThemeColorOverride("font_color", new Color(0.88f, 0.84f, 0.84f));
            b.AddThemeColorOverride("font_hover_color", new Color(1, 0.9f, 0.6f));
            b.Pressed += () => { Sfx.I?.Ui("click", 0.6f); a(); };
            return b;
        }

        public static Button Btn(string text, Action onClick, int size = 14)
        {
            var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
            b.AddThemeFontSizeOverride("font_size", size);
            b.Pressed += () => { Sfx.I?.Ui("click", 0.6f); onClick(); };
            return b;
        }

        /// <summary>Liga botão direito (e duplo clique esquerdo) a uma ação.</summary>
        public static void OnRight(Control c, Action a)
        {
            c.GuiInput += e =>
            {
                if (e is InputEventMouseButton mb && mb.Pressed &&
                    (mb.ButtonIndex == MouseButton.Right || (mb.ButtonIndex == MouseButton.Left && mb.DoubleClick)))
                {
                    a();
                    c.AcceptEvent();
                }
            };
        }

        static readonly System.Collections.Generic.Dictionary<string, Texture2D> icons = new System.Collections.Generic.Dictionary<string, Texture2D>();

        public static Texture2D Icon(string path)
        {
            if (icons.TryGetValue(path, out var t)) return t;
            t = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
            icons[path] = t;
            return t;
        }

        /// <summary>
        /// Ícone do item. Peças de armadura (ícone 1321xxxx) têm a versão feminina 1322xxxx no cliente de 2008: com a
        /// personagem atual mulher, mostra a feminina quando existe.
        /// </summary>
        public static Texture2D ItemIcon(ItemDef it)
        {
            if (it == null || it.Icon == "") return null;
            if (it.Icon.Length == 8 && it.Icon.StartsWith("1321") && Game.I?.Current?.Gender == "woman"
                && Icon($"res://assets/icons/1322{it.Icon.Substring(4)}.png") is Texture2D fem) return fem;
            return Icon($"res://assets/icons/{it.Icon}.png");
        }
        /// <summary>
        /// Ícone da skill. A maioria das skills das camadas 3 a 5 não tem ícone no cliente original;
        /// para elas o ícone é gerado a partir de um ícone da mesma classe, em tons por camada
        /// (3 dourado, 4 violeta, 5 vermelho), para não ficar um espaço vazio.
        /// </summary>
        public static Texture2D SkillIcon(SkillDef s)
        {
            if (s == null) return null;
            var t = s.Icon != "" ? Icon($"res://assets/skills/{s.Icon}.png") : null;
            if (t != null) return t;
            string key = "fallback:" + s.Id;
            if (icons.TryGetValue(key, out t)) return t;
            var db = Game.I?.Db;
            var donors = db == null ? new System.Collections.Generic.List<Texture2D>()
                : db.Skills.Values.Where(x => x.ClassId == s.ClassId && x.Id != s.Id && x.Icon != "").OrderBy(x => x.Id)
                    .Select(x => Icon($"res://assets/skills/{x.Icon}.png")).Where(x => x != null).ToList();
            if (donors.Count > 0)
            {
                var img = donors[s.Id % donors.Count].GetImage();
                if (img != null)
                {
                    img = (Image)img.Duplicate();
                    if (img.IsCompressed()) img.Decompress();
                    img.Convert(Image.Format.Rgba8);
                    var tint = s.Tier >= 5 ? new Color(1f, 0.42f, 0.35f) : s.Tier == 4 ? new Color(0.78f, 0.55f, 1f) : new Color(1f, 0.82f, 0.38f);
                    for (int y = 0; y < img.GetHeight(); y++)
                        for (int x = 0; x < img.GetWidth(); x++)
                        {
                            var c = img.GetPixel(x, y);
                            float g = Mathf.Clamp((c.R * 0.3f + c.G * 0.59f + c.B * 0.11f) * 1.35f, 0, 1);
                            img.SetPixel(x, y, new Color(tint.R * g, tint.G * g, tint.B * g, c.A));
                        }
                    t = ImageTexture.CreateFromImage(img);
                }
            }
            icons[key] = t;
            return t;
        }

        public static void SetItem(Button b, ItemDef it, string extra = "")
        {
            b.Icon = ItemIcon(it);
            b.Text = it != null && b.Icon == null ? it.Name.Substring(0, Math.Min(4, it.Name.Length)) : "";
            b.TooltipText = it != null ? RichTip.Plain(ItemTooltip(it)) + extra : "";
            b.Modulate = Colors.White;
        }

        static readonly System.Collections.Generic.Dictionary<string, string> KindPt = new System.Collections.Generic.Dictionary<string, string>
        {
            ["one-hand sword"] = "espada de uma mão", ["one-hand axe"] = "machado de uma mão", ["one-hand mace"] = "maça de uma mão",
            ["claw"] = "garra", ["javelin"] = "lança", ["two-hand sword"] = "espada de duas mãos", ["two-hand axe"] = "machado de duas mãos",
            ["two-hand hammer"] = "martelo de duas mãos", ["scythe"] = "foice", ["bow"] = "arco", ["crossbow"] = "besta", ["staff"] = "cajado",
            ["shield"] = "escudo", ["armor"] = "armadura pesada", ["robe"] = "robe", ["gauntlet"] = "manopla", ["glove"] = "luvas de tecido",
            ["sabaton"] = "sabaton", ["boots"] = "botas de tecido", ["circlet"] = "tiara", ["belt"] = "cinto", ["ring"] = "anel",
            ["light armor"] = "armadura leve", ["light gloves"] = "luvas leves", ["light boots"] = "botas leves", ["mantle"] = "manto",
            ["amulet"] = "amuleto", ["sheltom"] = "sheltom", ["health potion"] = "poção de HP", ["mana potion"] = "poção de MP",
            ["skillbook"] = "livro de skill", ["material"] = "material", ["quest"] = "item de missão", ["misc"] = "outro",
            ["elixir"] = "elixir", ["scroll"] = "pergaminho", ["summon crystal"] = "cristal de invocação", ["gem"] = "gema de refino",
        };

        const string CStat = "efe6d4", CDim = "a39882", CDesc = "c9bb9c", CRefine = "7fe0ff", CSet = "8fe388", CReqOk = "ffd75e", CReqBad = "ff5a4a", CMagic = "b7a6ff";

        /// <summary>Cor do título pela raridade (PROJETO; comum = dourado claro).</summary>
        public static Color RarityColor(int tier)
        {
            if (tier <= 0) return new Color(1f, 0.86f, 0.55f);
            var c = Rarity.Colors[tier];
            return new Color(c[0], c[1], c[2]);
        }

        /// <summary>
        /// Dica estilizada do item (<see cref="RichTip"/>). Com <paramref name="id"/> (o id da peça, com refino, raridade e
        /// durabilidade) mostra também esses estados. Atributos exigidos ficam numa parte à parte: amarelo se você tem,
        /// vermelho se não. Itens de 2008 trazem a lista de efeitos (StateEffect); os antigos usam os campos fixos.
        /// </summary>
        public static string ItemTooltip(ItemDef it, string id = null, string tag = null)
        {
            var db = Game.I?.Db;
            id ??= it.Id;
            var (tier, _) = Rarity.Of(id);
            var (_, rlv, _) = Intensify.Parse(id);
            string kind = KindPt.TryGetValue(it.Kind, out var k) ? k : it.Kind;
            string sub = (tag != null ? tag + " · " : "") + (tier > 0 ? Rarity.Names[tier] + " · " : "") + kind;
            string title = it.Name + (rlv > 0 ? $" +{rlv}" : "");
            var b = new System.Text.StringBuilder();
            void L(string hex, string text) { if (b.Length > 0 && b[b.Length - 1] != '\n' && b[b.Length - 1] != RichTip.Line[0]) b.Append('\n'); b.Append(RichTip.C(hex, text)); }
            void Sec() => b.Append(RichTip.Line);
            if (it.Desc != "") { b.Append("[i]").Append(RichTip.C(CDesc, RichTip.Wrap(it.Desc))).Append("[/i]"); Sec(); }
            // status da peça
            if (it.Effects.Count > 0 && db != null)
            {
                if (it.AtkMax > 0) L(CStat, $"Vel. ataque: {it.Speed / 100f:0.0}   Alcance: {it.Range}");
                foreach (var e in it.Effects)
                {
                    if (e.Length < 3) continue;
                    if (e[0] == 13200)
                    {
                        if (db.BookSkill.TryGetValue(it.Id, out var bk) && db.Skills.TryGetValue(bk.skill, out var bs))
                        {
                            L(CMagic, $"Ensina: {bs.Name} nível {bk.level}");
                            var who0 = Game.I?.Current as LaxeLore.Core.Model.Character;
                            int need = bs.At(bk.level).ReqLevel;
                            L(who0 == null || who0.Level >= need ? CReqOk : CReqBad, $"Requer nível {need}" + (bk.level > 1 ? $" e o nível {bk.level - 1} da skill" : ""));
                            L(CDim, "(botão direito: ler)");
                        }
                        continue;
                    }
                    string name = db.StatNames.TryGetValue(e[0], out var n) ? n : $"Efeito {e[0]}";
                    bool pct = e.Length > 1 && e[1] == 1;
                    int v1 = e[2], v2 = e.Length > 3 ? e[3] : 0;
                    if (e[0] == 11100) { L(CStat, $"Teleporte: {(db.Maps.TryGetValue(v1, out var md) ? md.Name : v1.ToString())}"); continue; }
                    // 10160 é atraso de ataque: negativo = mais rápido
                    if (e[0] == 10160 && v1 < 0) { L(CStat, $"Velocidade de ataque: +{-v1}%"); continue; }
                    if (e[0] == 19001 || e[0] == 19002) { L(CStat, $"{name}: +{v1}%"); continue; }
                    string val = v2 > v1 ? $"{v1}-{v2}" : (v1 >= 0 && !(e[0] >= 13120 && e[0] <= 13140) && e[0] < 11000 ? "+" : "") + v1;
                    L(CStat, $"{name}: {val}{(pct ? "%" : "")}");
                }
                if (it.DurationS > 0) L(CStat, $"Duração: {(it.DurationS >= 60 ? $"{it.DurationS / 60} min" : $"{it.DurationS} s")}");
            }
            if (db != null && (it.SummonMonster != "" || it.SummonPool.Count > 0))
                L(CMagic, $"Invoca: {(db.Monsters.TryGetValue(it.SummonMonster, out var smd) ? smd.Name : "um aliado qualquer")} por {it.SummonSeconds / 60f:0.#} min (força pelo seu nível)");
            else
            {
                if (it.AtkMax > 0) { L(CStat, $"Dano: {it.AtkMin}-{it.AtkMax}"); L(CStat, $"Vel. ataque: {it.Speed / 100f:0.0}   Alcance: {it.Range}"); }
                if (it.AttackRating > 0) L(CStat, $"Acerto: +{it.AttackRating}");
                if (it.Magic > 0) L(CStat, $"Ataque mágico: +{it.Magic}");
                if (it.Defense > 0) L(CStat, $"Defesa: {it.Defense}");
                if (it.Absorb > 0) L(CStat, $"Absorção: {it.Absorb}");
                if (it.Block > 0) L(CStat, $"Bloqueio: {it.Block}%");
                if (it.AddHp > 0) L(CStat, $"HP adicional: +{it.AddHp}");
                if (it.AddMp > 0) L(CStat, $"MP adicional: +{it.AddMp}");
                if (it.Avoid > 0) L(CStat, $"Evasão: +{it.Avoid}%");
                if (it.BonusValue > 0)
                {
                    string bt = it.BonusType switch { 1 => $"Acerto adicional: +{it.BonusValue}", 2 => $"Velocidade de movimento: +{it.BonusValue}%", 4 => $"Crítico: +{it.BonusValue}%", _ => "" };
                    if (bt != "") L(CStat, bt);
                }
                if (it.Carry > 0) L(CStat, $"Limite de peso: +{it.Carry}");
                if (it.Resist.Any(r => r > 0)) L(CStat, $"Resistência: terra {it.Resist[0]} · água {it.Resist[1]} · fogo {it.Resist[2]} · vento {it.Resist[3]}");
                if (it.Hp > 0) L(CStat, $"Recupera HP: {it.Hp:0}");
                if (it.Mp > 0) L(CStat, $"Recupera MP: {it.Mp:0}");
            }
            if (it.Stack > 1) L(CDim, $"Acumula até {it.Stack}");
            // raridade e refino da peça
            if (db != null && (tier > 0 || rlv > 0))
            {
                Sec();
                if (tier > 0)
                {
                    string hex = RarityColor(tier).ToHtml(false);
                    foreach (var line in Rarity.Describe(db, id)) L(hex, line);
                }
                if (rlv > 0) L(CRefine, Intensify.Describe(db, id));
            }
            var (dcur, dmax) = db != null ? ItemRef.Durability(db, id) : (0, 0);
            if (dmax > 0 && !it.IsPotion && it.Stack <= 1) L(dcur <= 0 ? CReqBad : dcur * 4 < dmax ? "ffa04a" : CStat, $"Durabilidade: {dcur}/{dmax}{(dcur <= 0 ? "  (QUEBRADO)" : "")}");
            // requisitos
            var who = Game.I?.Current as LaxeLore.Core.Model.Character;
            var req = new System.Text.StringBuilder();
            void R(bool ok, string text) { if (req.Length > 0) req.Append('\n'); req.Append(RichTip.C(ok ? CReqOk : CReqBad, text)); }
            if (it.ReqLevel > 1) R(who == null || who.Level >= it.ReqLevel, $"Nível necessário: {it.ReqLevel}" + (who != null && who.Level < it.ReqLevel ? $"  (você: {who.Level})" : ""));
            if (who != null && db != null)
            {
                var (attr, need) = Formulas.AttrRequirement(it, who.Class(db)?.BaseClass ?? 0);
                if (need > 0) R(who.Attrs[attr] >= need, $"{Attr.NamesPt[attr]} necessária: {need}" + (who.Attrs[attr] < need ? $"  (você tem {who.Attrs[attr]})" : ""));
            }
            if (it.Classes.Count > 0 && db != null)
            {
                int mine = who?.Class(db)?.BaseClass ?? 0;
                bool okc = who == null || it.Classes.Contains(mine) || it.Classes.Contains(who.ClassId);
                R(okc, "Classes: " + string.Join(", ", it.Classes.Select(c => db.Classes.TryGetValue(c, out var cd) ? cd.Name : c.ToString())));
            }
            if (req.Length > 0) { Sec(); b.Append("[b]").Append(RichTip.C("d9b46a", "Requisitos")).Append("[/b]\n").Append(req); }
            if (db != null)
                foreach (var set in db.ItemSets.Where(st => st.Items.Contains(it.Id)))
                {
                    Sec();
                    b.Append("[b]").Append(RichTip.C(CSet, $"{set.Name} ({set.Items.Count} peças)")).Append("[/b]");
                    foreach (var (pieces, code, value) in set.Bonus)
                    {
                        string name = db.StatNames.TryGetValue(code, out var sn) ? sn : $"Efeito {code}";
                        L(CSet, code == 10050 ? $"  {pieces} peças: {name} +{value / 10f:0.#}%" : $"  {pieces} peças: {name} +{value}");
                    }
                }
            Sec();
            int price = it.Price;
            if (tier > 0) price = (int)(price * Rarity.PriceMult(id));
            b.Append("[font_size=11]").Append(RichTip.C(CDim, $"Peso: {it.Weight}   Preço: {price}")).Append("[/font_size]");
            return RichTip.Make(RarityColor(tier), "item:" + id, title, sub, b.ToString());
        }

        /// <summary>Linha de dica (ação do clique etc.) no fim do corpo, em cinza.</summary>
        public static string Hint(string text) => RichTip.Line + "[font_size=11]" + RichTip.C(CDim, RichTip.Wrap(text.Trim('\n'), 52)) + "[/font_size]";

        static string Fill(string line, int[] v, int duration = 0)
        {
            // %d recebe o valor e depois o 2º valor do bloco; %% vira %
            int n = 0;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] == '%' && i + 1 < line.Length && line[i + 1] == 'd')
                {
                    int x = v != null && n < v.Length ? v[n] : 0;
                    // tempo que fica no campo de duração da skill (Hawk Form: "por %d segundos")
                    if (x == 0 && duration > 0 && line.Substring(i + 2).TrimStart().StartsWith("segundo")) x = duration;
                    sb.Append(x); n++; i++;
                }
                else if (line[i] == '%' && i + 1 < line.Length && line[i + 1] == '%') { sb.Append('%'); i++; }
                else sb.Append(line[i]);
            }
            return sb.ToString();
        }

        /// <summary>Linhas de efeito do Skill_SubInfo preenchidas com os valores do nível.</summary>
        public static System.Collections.Generic.List<string> SkillEffects(SkillDef s, int level)
        {
            var L = s.At(Math.Max(1, level));
            var r = new System.Collections.Generic.List<string>();
            for (int i = 0; i < s.Lines.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(s.Lines[i])) continue;
                r.Add(Fill(s.Lines[i], i < L.Effects.Count ? L.Effects[i] : null, L.Duration));
            }
            return r;
        }

        /// <summary>Texto de um efeito de skill de 2008 (state_texts.json).</summary>
        public static string StateLine(GameDb db, int[] e)
        {
            int code = e[0], v1 = e.Length > 2 ? e[2] : 0, v2 = e.Length > 3 ? e[3] : 0, ms = e.Length > 4 ? e[4] : 0;
            bool pct = e.Length > 1 && e[1] == 1;
            int shown = code == 10160 ? -v1 : v1;          // 10160 é atraso: negativo = mais rápido
            string v = (shown >= 0 ? "+" : "") + shown + (pct ? "%" : "");
            string d = ms > 0 ? $"{ms / 1000f:0.#} s" : "";
            string tpl = db.StateTexts.TryGetValue(code, out var t) ? t : (db.StatNames.TryGetValue(code, out var n) ? n + " {v}" : $"Efeito {code} {{v}}");
            string line = tpl.Replace("{v}", v).Replace("{v1}", v1.ToString()).Replace("{v2}", v2.ToString()).Replace("{d}", d);
            if (ms > 0 && !tpl.Contains("{d}")) line += $" por {d}";
            return line;
        }

        static string Skill2008Tooltip(SkillDef s, int level)
        {
            var db = Game.I?.Db;
            int lv = Math.Max(1, level);
            var L = s.At(lv);
            string type = s.Type switch
            {
                "melee" => "golpe corpo a corpo", "ranged" => "ataque à distância", "magic" => "magia de ataque",
                "heal" => "cura", "buff" => "fortalecimento", "debuff" => "enfraquecimento", "passive" => "passiva",
                "gauge" => "barra de combate", _ => s.Type,
            };
            string target = s.Target switch { "self" => "si mesmo", "user" => "jogador", "party" => "grupo", "dead" => "jogador caído", _ => "inimigo" };
            string grp = s.IsPassive ? "comum" : s.Tier >= 2 ? "2º estágio" : "classe";
            var b = new System.Text.StringBuilder();
            if (s.Desc != "") b.Append("[i]").Append(RichTip.C(CDesc, RichTip.Wrap(s.Desc))).Append("[/i]");
            var info = new System.Collections.Generic.List<string>();
            if (!s.IsPassive) info.Add($"Alvo: {target}" + (s.Area > 0 ? " (em área)" : ""));
            if (s.WeaponMask != 8191 && s.WeaponMask != 8190 && s.WeaponMask != 0) info.Add($"Armas: {Formulas.WeaponNames(s.WeaponMask)}");
            if (info.Count > 0) b.Append(RichTip.Line).Append(RichTip.C(CStat, string.Join("\n", info)));
            if (db != null)
            {
                b.Append(RichTip.Line).Append("[b]").Append(RichTip.C("d9b46a", level <= 0 ? "No nível 1" : $"Nível {lv}")).Append("[/b]");
                foreach (var e in L.States) b.Append('\n').Append(RichTip.C(CMagic, "• " + StateLine(db, e)));
                if (!s.IsPassive) b.Append('\n').Append(RichTip.C(CRefine, $"MP {L.Mp}   ·   Recarga {L.Cooldown} s" + (L.Duration > 0 && s.Type == "buff" ? $"   ·   Duração {L.Duration} s" : "")));
                var who = Game.I?.Current as LaxeLore.Core.Model.Character;
                if (level > 0 && level < s.MaxLevel)
                {
                    var nx = s.At(level + 1);
                    b.Append(RichTip.Line).Append("[b]").Append(RichTip.C("d9b46a", $"Próximo nível ({level + 1})")).Append("[/b]");
                    foreach (var e in nx.States) b.Append('\n').Append(RichTip.C(CDim, "• " + StateLine(db, e)));
                    b.Append('\n').Append(RichTip.C(who == null || who.Level >= nx.ReqLevel ? CReqOk : CReqBad, $"Requer nível {nx.ReqLevel}")).Append(RichTip.C(CDim, $"   ·   livro: {nx.Price} de ouro"));
                }
                else if (level <= 0)
                    b.Append(RichTip.Line).Append(RichTip.C(who == null || who.Level >= L.ReqLevel ? CReqOk : CReqBad, $"Requer nível {L.ReqLevel}")).Append(RichTip.C(CDim, $"\nAprende-se com o livro ({L.Price} de ouro no mestre)."));
            }
            b.Append(ConflictLine(s));
            return RichTip.Make(new Color(1f, 0.86f, 0.55f), "skill:" + s.Id, s.Name, $"{type} · {grp} · " + (level <= 0 ? $"não aprendida (máx. {s.MaxLevel})" : $"nível {level}/{s.MaxLevel}"), b.ToString());
        }

        /// <summary>Linha "não acumula com" (data/buff_groups.json), só com as skills que a classe do personagem usa.</summary>
        static string ConflictLine(SkillDef s)
        {
            var db = Game.I?.Db;
            if (db == null) return "";
            var list = db.BuffConflicts(s);
            if (Game.I?.Current is LaxeLore.Core.Model.Character who)
            {
                var mine = who.AvailableSkills(db).Select(x => x.Id).ToHashSet();
                var own = list.Where(x => mine.Contains(x.Id)).ToList();
                if (own.Count > 0) list = own;
            }
            if (list.Count == 0) return "";
            var names = list.Select(x => x.Name).Distinct();
            return RichTip.Line + RichTip.C("ff9a5a", RichTip.Wrap($"Não acumula com: {string.Join(", ", names)} ({db.BuffGroups[s.Id].name})", 50));
        }

        public static string SkillTooltip(SkillDef s, int level)
        {
            if (s.Is2008) return Skill2008Tooltip(s, level);
            int lv = Math.Max(1, level);
            var L = s.At(lv);
            string type = s.Type switch
            {
                "melee" => "golpe corpo a corpo", "melee_area" => "golpe em área", "magic" => "magia de ataque",
                "throw_area" => "arremesso em área", "self_buff" => "fortalecimento", "passive" => "passiva",
                "target" => "suporte", "resurrect" => "ressurreição", _ => s.Type,
            };
            var b = new System.Text.StringBuilder();
            if (s.Desc != "") b.Append("[i]").Append(RichTip.C(CDesc, RichTip.Wrap(s.Desc))).Append("[/i]");
            // arma exigida (amarelo: você está com ela; vermelho: falta)
            string reqW = Formulas.Weapon2007(s, null, null);
            if (reqW != "" && Game.I?.Current is LaxeLore.Core.Model.Character wc && Game.I.Db is GameDb wdb)
            {
                bool okW = Formulas.Weapon2007(s, wc.Weapon(wdb), wdb.Item(wc.Equip.TryGetValue("shield", out var wsh) ? wsh : null)) == "";
                b.Append(RichTip.Line).Append(RichTip.C(okW ? CReqOk : CReqBad, "Precisa de " + reqW));
            }
            var fx = SkillEffects(s, lv);
            b.Append(RichTip.Line).Append("[b]").Append(RichTip.C("d9b46a", level <= 0 ? "No nível 1" : $"Nível {lv}")).Append("[/b]");
            if (fx.Count > 0) foreach (var f in fx) b.Append('\n').Append(RichTip.C(CMagic, "• " + f));
            else if (L.Value > 0) b.Append('\n').Append(RichTip.C(CMagic, $"Valor: {L.Value}" + (L.Value2 > 0 ? $" / {L.Value2}" : "")));
            if (!s.IsPassive) b.Append('\n').Append(RichTip.C(CRefine, $"MP {L.Mp}   ·   Recarga {L.Cooldown} s" + (L.Duration > 0 ? $"   ·   Duração {L.Duration} s" : "")));
            if (level > 0 && level < s.MaxLevel)
            {
                var nx = SkillEffects(s, level + 1);
                if (nx.Count > 0)
                {
                    b.Append(RichTip.Line).Append("[b]").Append(RichTip.C("d9b46a", $"Próximo nível ({level + 1})")).Append("[/b]");
                    foreach (var f in nx) b.Append('\n').Append(RichTip.C(CDim, "• " + f));
                    b.Append('\n').Append(RichTip.C(CDim, $"MP {s.At(level + 1).Mp}"));
                }
            }
            b.Append(ConflictLine(s));
            return RichTip.Make(new Color(1f, 0.86f, 0.55f), "skill:" + s.Id, s.Name, $"{type} · camada {Math.Max(1, s.Tier)} · " + (level <= 0 ? $"não aprendida (máx. {s.MaxLevel})" : $"nível {level}/{s.MaxLevel}"), b.ToString());
        }
    }
}
