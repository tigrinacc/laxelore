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

        public static Texture2D ItemIcon(ItemDef it) => it != null && it.Icon != "" ? Icon($"res://assets/icons/{it.Icon}.png") : null;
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
            b.TooltipText = it != null ? ItemTooltip(it) + extra : "";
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
        };

        /// <summary>
        /// Tooltip no estilo do original. Itens de 2008 trazem a lista de efeitos (ITEM_N: código StateEffect,
        /// base ou %, valor mínimo e máximo); os nomes vêm de data/stat_names.json. Itens antigos usam os campos fixos.
        /// </summary>
        public static string ItemTooltip(ItemDef it)
        {
            var db = Game.I?.Db;
            var t = $"{it.Name}\n[{(KindPt.TryGetValue(it.Kind, out var k) ? k : it.Kind)}]";
            if (it.Desc != "") t += "\n" + it.Desc;
            if (it.Effects.Count > 0 && db != null)
            {
                if (it.AtkMax > 0) t += $"\nVel. ataque: {it.Speed / 100f:0.0}   Alcance: {it.Range}";
                foreach (var e in it.Effects)
                {
                    if (e.Length < 3) continue;
                    if (e[0] == 13200)
                    {
                        if (db.BookSkill.TryGetValue(it.Id, out var bk) && db.Skills.TryGetValue(bk.skill, out var bs))
                            t += $"\nEnsina: {bs.Name} nível {bk.level}\nRequer nível {bs.At(bk.level).ReqLevel}" + (bk.level > 1 ? $" e o nível {bk.level - 1} da skill" : "")
                               + "\n(botão direito: ler)";
                        continue;
                    }
                    string name = db.StatNames.TryGetValue(e[0], out var n) ? n : $"Efeito {e[0]}";
                    bool pct = e.Length > 1 && e[1] == 1;
                    int v1 = e[2], v2 = e.Length > 3 ? e[3] : 0;
                    if (e[0] == 11100) { t += $"\nTeleporte: {(db.Maps.TryGetValue(v1, out var md) ? md.Name : v1.ToString())}"; continue; }
                    string val = v2 > v1 ? $"{v1}-{v2}" : (v1 >= 0 && !(e[0] >= 13120 && e[0] <= 13140) && e[0] < 11000 ? "+" : "") + v1;
                    t += $"\n{name}: {val}{(pct ? "%" : "")}";
                }
            }
            else
            {
                if (it.AtkMax > 0) t += $"\nDano: {it.AtkMin}-{it.AtkMax}\nVel. ataque: {it.Speed / 100f:0.0}\nAlcance: {it.Range}";
                if (it.AttackRating > 0) t += $"\nAcerto: +{it.AttackRating}";
                if (it.Magic > 0) t += $"\nAtaque mágico: +{it.Magic}";
                if (it.Defense > 0) t += $"\nDefesa: {it.Defense}";
                if (it.Absorb > 0) t += $"\nAbsorção: {it.Absorb}";
                if (it.Block > 0) t += $"\nBloqueio: {it.Block}%";
                if (it.AddHp > 0) t += $"\nHP adicional: +{it.AddHp}";
                if (it.AddMp > 0) t += $"\nMP adicional: +{it.AddMp}";
                if (it.Avoid > 0) t += $"\nEvasão: +{it.Avoid}%";
                if (it.BonusValue > 0)
                    t += it.BonusType switch
                    {
                        1 => $"\nAcerto adicional: +{it.BonusValue}",
                        2 => $"\nVelocidade de movimento: +{it.BonusValue}%",
                        4 => $"\nCrítico: +{it.BonusValue}%",
                        _ => "",
                    };
                if (it.Carry > 0) t += $"\nLimite de peso: +{it.Carry}";
                if (it.Resist.Any(r => r > 0))
                    t += $"\nResistência: terra {it.Resist[0]} · água {it.Resist[1]} · fogo {it.Resist[2]} · vento {it.Resist[3]}";
                if (it.Hp > 0) t += $"\nRecupera HP: {it.Hp:0}";
                if (it.Mp > 0) t += $"\nRecupera MP: {it.Mp:0}";
            }
            if (it.Durability > 0 && !it.IsPotion && it.Stack <= 1) t += $"\nDurabilidade: {it.Durability}/{it.Durability}";
            if (it.ReqLevel > 1) t += $"\nNível necessário: {it.ReqLevel}";
            if (Game.I?.Current is LaxeLore.Core.Model.Character who && db != null)
            {
                var (attr, need) = Formulas.AttrRequirement(it, who.Class(db)?.BaseClass ?? 0);
                if (need > 0) t += $"\n{Attr.NamesPt[attr]} necessária: {need}" + (who.Attrs[attr] < need ? $"  (você tem {who.Attrs[attr]})" : "");
            }
            if (it.Classes.Count > 0 && db != null)
                t += "\nClasses: " + string.Join(", ", it.Classes.Select(c => db.Classes.TryGetValue(c, out var cd) ? cd.Name : c.ToString()));
            if (it.Stack > 1) t += $"\nAcumula até {it.Stack}";
            if (db != null)
                foreach (var set in db.ItemSets.Where(st => st.Items.Contains(it.Id)))
                {
                    t += $"\n\n{set.Name} ({set.Items.Count} peças)";
                    foreach (var (pieces, code, value) in set.Bonus)
                    {
                        string name = db.StatNames.TryGetValue(code, out var sn) ? sn : $"Efeito {code}";
                        t += code == 10050 ? $"\n  {pieces} peças: {name} +{value / 10f:0.#}%" : $"\n  {pieces} peças: {name} +{value}";
                    }
                }
            t += $"\nPeso: {it.Weight}   Preço: {it.Price}";
            return t;
        }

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
            var t = $"{s.Name}  (nível {level}/{s.MaxLevel})\n[{type} · {grp}]";
            if (s.Desc != "") t += "\n" + s.Desc;
            if (!s.IsPassive) t += $"\nAlvo: {target}" + (s.Area > 0 ? " (em área)" : "");
            if (s.WeaponMask != 8191 && s.WeaponMask != 8190 && s.WeaponMask != 0) t += $"\nArmas: {Formulas.WeaponNames(s.WeaponMask)}";
            if (db != null)
            {
                t += "\n\n" + (level <= 0 ? "No nível 1:" : $"Nível {lv}:") + "\n• " + string.Join("\n• ", L.States.Select(e => StateLine(db, e)));
                if (!s.IsPassive) t += $"\nMP: {L.Mp}   Recarga: {L.Cooldown} s";
                if (level > 0 && level < s.MaxLevel)
                {
                    var nx = s.At(level + 1);
                    t += $"\n\nPróximo nível ({level + 1}): livro {nx.Price} de ouro, nível {nx.ReqLevel}\n• " + string.Join("\n• ", nx.States.Select(e => StateLine(db, e)));
                }
                else if (level <= 0) t += $"\n\nAprende-se com o livro (nível {L.ReqLevel}, {L.Price} de ouro no mestre).";
            }
            return t;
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
            var t = $"{s.Name}  (nível {level}/{s.MaxLevel})\n[{type} · camada {Math.Max(1, s.Tier)}]";
            if (s.Desc != "") t += "\n" + s.Desc;
            var fx = SkillEffects(s, lv);
            if (fx.Count > 0) t += "\n\n" + (level <= 0 ? "No nível 1:" : $"Nível {lv}:") + "\n• " + string.Join("\n• ", fx);
            else if (L.Value > 0) t += $"\nValor: {L.Value}" + (L.Value2 > 0 ? $" / {L.Value2}" : "");
            if (!s.IsPassive) t += $"\nMP: {L.Mp}   Recarga: {L.Cooldown} s";
            if (L.Duration > 0) t += $"   Duração: {L.Duration} s";
            if (level > 0 && level < s.MaxLevel)
            {
                var nx = SkillEffects(s, level + 1);
                if (nx.Count > 0) t += $"\n\nPróximo nível ({level + 1}):\n• " + string.Join("\n• ", nx) + $"\nMP: {s.At(level + 1).Mp}";
            }
            return t;
        }
    }
}
