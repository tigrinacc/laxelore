using System.Collections.Generic;
using System.Text;
using Godot;

namespace LaxeLore
{
    /// <summary>
    /// PROJETO: dicas (tooltips) estilizadas com peças da interface original: quadro escuro de borda dourada
    /// (messageboard01), faixa roxa do título (window_sc_top), ícone na moldura de item (window_pk_item_get_box)
    /// e linhas douradas entre as partes. O título usa a fonte Morris Roman (assets/fonts).
    ///
    /// Formato do texto (string, para caber no TooltipText): <c>\u0002cor\u001fícone\u001ftítulo\u001fsubtítulo\u001fcorpo</c>,
    /// corpo em BBCode. Um segundo bloco <c>\u0002…</c> no fim vira outra dica ao lado (comparação com o equipado).
    /// Texto sem o \u0002 ganha o mesmo quadro com o texto simples.
    /// </summary>
    public static class RichTip
    {
        public const char Mark = '\uE000', Sep = '\uE001';   // uso privado: o Godot tira controles (≤ 32) das pontas da dica
        public const string Line = "\uE002";   // separador (linha dourada) dentro do corpo
        static Font title, body;
        static bool themed;

        public static Font TitleFont => title ??= LoadFont("res://assets/fonts/MorrisRomanBlack.ttf");
        public static Font BodyFont => body ??= OrigView.UiFont;

        static Font LoadFont(string p) => ResourceLoader.Exists(p) ? GD.Load<FontFile>(p) : (Font)OrigView.UiFont;

        /// <summary>Monta o texto rico. <paramref name="icon"/>: "item:ID", "skill:ID" ou vazio.</summary>
        public static string Make(Color titleColor, string icon, string titleText, string sub, string bb)
            => $"{Mark}{titleColor.ToHtml(false)}{Sep}{icon}{Sep}{titleText}{Sep}{sub}{Sep}{bb}";

        /// <summary>Quebra o texto em linhas de até <paramref name="max"/> letras (nas palavras).</summary>
        public static string Wrap(string s, int max = 46)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var outp = new StringBuilder();
            foreach (var para in s.Split('\n'))
            {
                int col = 0;
                if (outp.Length > 0) outp.Append('\n');
                foreach (var w in para.Split(' '))
                {
                    if (w == "") continue;
                    if (col > 0 && col + 1 + w.Length > max) { outp.Append('\n'); col = 0; }
                    else if (col > 0) { outp.Append(' '); col++; }
                    outp.Append(w); col += w.Length;
                }
            }
            return outp.ToString();
        }

        public static string Esc(string s) => (s ?? "").Replace("[", "[lb]");

        public static string C(string hex, string s) => $"[color=#{hex}]{Esc(s)}[/color]";

        /// <summary>Para controles que não desenham a dica rica: tira a marcação e devolve texto simples.</summary>
        public static string Plain(string t)
        {
            if (string.IsNullOrEmpty(t) || t[0] != Mark && t.IndexOf(Mark) < 0) return t;
            var sb = new StringBuilder();
            foreach (var part in t.Split(Mark))
            {
                if (part == "") continue;
                var f = part.Split(Sep);
                if (f.Length < 5) { sb.Append(part); continue; }
                if (sb.Length > 0) sb.Append("\n\n");
                sb.Append(f[2]);
                if (f[3] != "") sb.Append("\n[").Append(f[3]).Append(']');
                sb.Append('\n').Append(StripBb(string.Join(Sep.ToString(), f, 4, f.Length - 4)).Replace(Line, "\n"));
            }
            return sb.ToString();
        }

        static string StripBb(string s)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '[')
                {
                    int j = s.IndexOf(']', i);
                    if (j > i) { string tag = s.Substring(i + 1, j - i - 1); if (tag == "lb") sb.Append('['); i = j; continue; }
                }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        /// <summary>
        /// O quadro da dica é o painel do próprio Godot (TooltipPanel) com a peça original: vale para as dicas
        /// simples também. Chame uma vez no começo (Hud).
        /// </summary>
        public static void Theme()
        {
            if (themed) return;
            themed = true;
            foreach (var th in new[] { ThemeDB.GetDefaultTheme(), ThemeDB.GetProjectTheme() })
            {
                if (th == null) continue;
                th.SetStylebox("panel", "TooltipPanel", Frame());
                th.SetColor("font_color", "TooltipLabel", new Color(0.93f, 0.89f, 0.8f));
                th.SetFont("font", "TooltipLabel", BodyFont);
                th.SetFontSize("font_size", "TooltipLabel", 12);
            }
        }

        static StyleBox Frame()
        {
            var t = OrigUiDb.Tex("messageboard01.bmp");   // só os 128×87 de cima têm o quadro
            if (t == null) return new StyleBoxFlat { BgColor = new Color(0.08f, 0.07f, 0.05f, 0.95f), BorderColor = new Color(0.8f, 0.62f, 0.3f), BorderWidthBottom = 1, BorderWidthTop = 1, BorderWidthLeft = 1, BorderWidthRight = 1, ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 8, ContentMarginBottom = 8 };
            var sb = new StyleBoxTexture { Texture = t, RegionRect = new Rect2(0, 0, 128, 87), ModulateColor = new Color(1, 1, 1, 0.96f) };
            sb.TextureMarginLeft = sb.TextureMarginRight = sb.TextureMarginTop = sb.TextureMarginBottom = 6;
            sb.ContentMarginLeft = sb.ContentMarginRight = 10; sb.ContentMarginTop = 7; sb.ContentMarginBottom = 9;
            return sb;
        }

        /// <summary>A dica pronta (Control) para _MakeCustomTooltip.</summary>
        public static Control Build(string text)
        {
            Theme();
            if (string.IsNullOrEmpty(text)) return null;
            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 10);
            var parts = new List<string>();
            if (text[0] != Mark) { int k = text.IndexOf(Mark); if (k < 0) parts.Add(text); else { parts.Add(text.Substring(0, k)); text = text.Substring(k); } }
            if (text.Length > 0 && text[0] == Mark) foreach (var p in text.Split(Mark)) if (p != "") parts.Add(Mark + p);
            for (int i = 0; i < parts.Count; i++)
            {
                var box = One(parts[i], i > 0);
                if (box != null) row.AddChild(box);
            }
            return row;
        }

        static Control One(string text, bool secondary)
        {
            var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = secondary ? new Color(1, 1, 1, 0.92f) : Colors.White };
            // o quadro é o do painel da dica (Theme); a 2ª dica (comparação) ganha uma linha dourada à esquerda
            panel.AddThemeStyleboxOverride("panel", secondary
                ? new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0), BorderColor = new Color(0.75f, 0.58f, 0.3f, 0.8f), BorderWidthLeft = 1, ContentMarginLeft = 10 }
                : new StyleBoxEmpty());
            var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            col.AddThemeConstantOverride("separation", 3);
            panel.AddChild(col);
            if (text.Length == 0 || text[0] != Mark)
            {
                col.AddChild(Body(Esc(Wrap(text.Trim(), 52)), 260));
                return panel;
            }
            var f = text.Substring(1).Split(Sep);
            if (f.Length < 5) { col.AddChild(Body(Esc(text), 260)); return panel; }
            var color = Color.FromHtml(f[0]);
            string bodyText = string.Join(Sep.ToString(), f, 4, f.Length - 4);

            // cabeçalho: ícone na moldura + título na faixa roxa + subtítulo
            var head = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            head.AddThemeConstantOverride("separation", 7);
            var icon = Icon(f[1]);
            if (icon != null)
            {
                var frame = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
                var bx = OrigUiDb.Tex("2008/window_pk_item_get_box.bmp");
                StyleBox fs = bx != null ? new StyleBoxTexture { Texture = bx, TextureMarginLeft = 6, TextureMarginRight = 6, TextureMarginTop = 6, TextureMarginBottom = 6, ContentMarginLeft = 4, ContentMarginRight = 4, ContentMarginTop = 4, ContentMarginBottom = 4 }
                                          : new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.6f), ContentMarginLeft = 4, ContentMarginRight = 4, ContentMarginTop = 4, ContentMarginBottom = 4 };
                frame.AddThemeStyleboxOverride("panel", fs);
                frame.AddChild(new TextureRect { Texture = icon, CustomMinimumSize = new Vector2(32, 32), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore });
                head.AddChild(frame);
            }
            var tcol = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
            tcol.AddThemeConstantOverride("separation", 0);
            var bar = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            var barTex = OrigUiDb.Tex("window_sc_top.bmp");
            if (barTex != null)
            {
                var sb = new StyleBoxTexture { Texture = barTex, RegionRect = new Rect2(0, 0, 256, 24), ModulateColor = new Color(0.85f, 0.8f, 0.9f) };
                sb.TextureMarginLeft = sb.TextureMarginRight = 10; sb.TextureMarginTop = sb.TextureMarginBottom = 4;
                sb.ContentMarginLeft = 10; sb.ContentMarginRight = 12; sb.ContentMarginTop = 4; sb.ContentMarginBottom = 2;
                bar.AddThemeStyleboxOverride("panel", sb);
            }
            // título no meio da faixa roxa: a Morris Roman tem a altura da linha maior que a das letras, então a
            // caixa do texto é fixa (20 px) e a letra fica centrada nela
            var tl = new Label { Text = f[2], MouseFilter = Control.MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(0, 20) };
            tl.AddThemeFontOverride("font", TitleFont);
            tl.AddThemeFontSizeOverride("font_size", 16);
            tl.AddThemeColorOverride("font_color", color);
            tl.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.9f));
            tl.AddThemeConstantOverride("outline_size", 4);
            bar.AddChild(tl);
            tcol.AddChild(bar);
            if (f[3] != "")
            {
                var sl = new Label { Text = f[3], MouseFilter = Control.MouseFilterEnum.Ignore };
                sl.AddThemeFontOverride("font", BodyFont);
                sl.AddThemeFontSizeOverride("font_size", 11);
                sl.AddThemeColorOverride("font_color", new Color(0.72f, 0.66f, 0.56f));
                tcol.AddChild(sl);
            }
            head.AddChild(tcol);
            col.AddChild(head);
            // corpo: partes separadas por linhas douradas
            foreach (var sec in bodyText.Split(Line))
            {
                string s = sec.Trim('\n');
                if (s.Trim() == "") continue;
                col.AddChild(Rule());
                col.AddChild(Body(s, 270));
            }
            return panel;
        }

        static Control Rule()
        {
            var t = OrigUiDb.Tex("line_long01.bmp");
            if (t == null) return new HSeparator();
            return new TextureRect { Texture = t, CustomMinimumSize = new Vector2(0, 4), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0.75f) };
        }

        static RichTextLabel Body(string bb, float width)
        {
            // sem quebra automática (a altura da RichTextLabel com quebra só sai depois do 1º quadro e a dica abriria
            // cortada): os textos longos já vêm quebrados por Wrap
            var r = new RichTextLabel
            {
                BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.Off,
                CustomMinimumSize = new Vector2(width, 0), MouseFilter = Control.MouseFilterEnum.Ignore, Text = bb,
            };
            r.AddThemeFontOverride("italics_font", BodyFont);
            r.AddThemeFontSizeOverride("italics_font_size", 12);
            r.AddThemeFontOverride("normal_font", BodyFont);
            r.AddThemeFontOverride("bold_font", TitleFont);
            r.AddThemeFontSizeOverride("normal_font_size", 12);
            r.AddThemeFontSizeOverride("bold_font_size", 14);
            r.AddThemeColorOverride("default_color", new Color(0.93f, 0.89f, 0.8f));
            r.AddThemeConstantOverride("line_separation", 1);
            // altura certa já na criação: a dica é medida uma vez só, quando abre
            r.Size = new Vector2(width, 10);
            int h = r.GetContentHeight();
            if (h > 0) r.CustomMinimumSize = new Vector2(Mathf.Max(width, r.GetContentWidth()), h);
            return r;
        }

        static Texture2D Icon(string key)
        {
            var db = Game.I?.Db;
            if (db == null || string.IsNullOrEmpty(key)) return null;
            if (key.StartsWith("item:")) return UiKit.ItemIcon(db.Item(key.Substring(5)));
            if (key.StartsWith("skill:") && int.TryParse(key.Substring(6), out int sid) && db.Skills.TryGetValue(sid, out var s)) return UiKit.SkillIcon(s);
            return null;
        }
    }

    /// <summary>Imagem com dica estilizada (ícones da janela de criação).</summary>
    public partial class TipRect : TextureRect
    {
        public override GodotObject _MakeCustomTooltip(string forText) => RichTip.Build(forText);
    }
}
