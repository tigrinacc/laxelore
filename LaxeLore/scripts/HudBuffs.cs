using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.World;

namespace LaxeLore
{
    /// <summary>
    /// PROJETO: fortalecimentos ativos embaixo do retrato (skills, comidas, barra de combate, Crescimento,
    /// invencibilidade). Cada ícone mostra o tempo que falta; passando o mouse aparece o que ele faz.
    /// </summary>
    public partial class Hud
    {
        GridContainer buffBar;
        float buffT;
        readonly List<(Control box, TextureRect icon, Label time)> buffSlots = new List<(Control, TextureRect, Label)>();

        void BuildBuffs()
        {
            if (mainChar == null) return;
            // embaixo das barras de HP/MP, 5 por linha (a 6ª desce): não chega no retrato do alvo
            buffBar = new GridContainer { Columns = 5, Position = new Vector2(8, 120), MouseFilter = Control.MouseFilterEnum.Ignore, Name = "BuffBar" };
            buffBar.AddThemeConstantOverride("h_separation", 3);
            buffBar.AddThemeConstantOverride("v_separation", 2);
            mainChar.AddChild(buffBar);
        }

        struct BuffInfo { public Texture2D Icon; public string Name, Text; public float Left; }

        List<BuffInfo> ActiveBuffs()
        {
            var p = Sim.Player;
            var list = new List<BuffInfo>();
            if (p == null) return list;
            foreach (var b in p.Buffs.Where(b => b.Left > 0))
            {
                Texture2D icon = null; string name;
                if (b.SkillId < 0 && Db.Item((-b.SkillId).ToString()) is ItemDef it) { icon = UiKit.ItemIcon(it); name = it.Name; }
                else if (Db.Skills.TryGetValue(b.SkillId, out var s)) { icon = UiKit.SkillIcon(s); name = s.Name; }
                else name = "Fortalecimento";
                var lines = new List<string>();
                if (b.DmgPct > 0) lines.Add($"Dano +{b.DmgPct:0}%");
                if (b.DefPct > 0) lines.Add($"Defesa +{b.DefPct:0}%");
                foreach (var e in b.States)
                {
                    if (e == null || e.Length < 3) continue;
                    string sn = Db.StatNames.TryGetValue(e[0], out var n) ? n : $"Efeito {e[0]}";
                    lines.Add($"{sn} {(e[2] >= 0 ? "+" : "")}{e[2]}{(e[1] == 1 ? "%" : "")}");
                }
                list.Add(new BuffInfo { Icon = icon, Name = name, Text = string.Join("\n", lines), Left = b.Left });
            }
            if (p.ExpBonusT > 0)
                list.Add(new BuffInfo { Icon = Db.Skills.Values.Where(s => s.Name.Contains("Crescimento") || s.Name.Contains("Growth")).Select(UiKit.SkillIcon).FirstOrDefault(),
                    Name = "Bônus de EXP", Text = $"Experiência +{p.ExpBonusPct:0}%", Left = p.ExpBonusT });
            if (p.HiddenT > 0 && !p.Buffs.Any(b => b.SkillId == 10404 || b.SkillId == 331))
                list.Add(new BuffInfo { Icon = Db.Skills.TryGetValue(10404, out var hid) ? UiKit.SkillIcon(hid) : null, Name = "Invisível", Text = "Os monstros não veem você (atacar revela)", Left = p.HiddenT });
            if (p.InvincibleT > 0)
                list.Add(new BuffInfo { Icon = Db.Skills.TryGetValue(12001, out var inv) ? UiKit.SkillIcon(inv) : null, Name = "Invencível", Text = "Não recebe dano", Left = p.InvincibleT });
            return list;
        }

        static string Clock(float s) => s >= 60 ? $"{(int)(s / 60)}m" : $"{Mathf.CeilToInt(s)}s";

        void TickBuffs(float dt)
        {
            if (buffBar == null) return;
            buffT -= dt;
            if (buffT > 0) return;
            buffT = 0.25f;
            if (TreeWin != null && TreeWin.Visible && ((int)(t * 4)) % 4 == 0) RefreshSkillTree();
            var list = ActiveBuffs();
            while (buffSlots.Count < list.Count)
            {
                var box = new Control { CustomMinimumSize = new Vector2(26, 34), MouseFilter = Control.MouseFilterEnum.Stop };
                var frame = new Panel { Size = new Vector2(26, 26), MouseFilter = Control.MouseFilterEnum.Ignore };
                var sb = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.55f), BorderColor = new Color(0.85f, 0.7f, 0.35f), BorderWidthBottom = 1, BorderWidthTop = 1, BorderWidthLeft = 1, BorderWidthRight = 1 };
                frame.AddThemeStyleboxOverride("panel", sb);
                box.AddChild(frame);
                var icon = new TextureRect { Position = new Vector2(1, 1), Size = new Vector2(24, 24), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore };
                box.AddChild(icon);
                var time = new Label { Position = new Vector2(-4, 24), Size = new Vector2(34, 11), HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
                time.AddThemeFontOverride("font", OrigView.UiFont);
                time.AddThemeFontSizeOverride("font_size", 9);
                time.AddThemeColorOverride("font_color", new Color(1f, 0.95f, 0.75f));
                time.AddThemeColorOverride("font_outline_color", Colors.Black);
                time.AddThemeConstantOverride("outline_size", 3);
                box.AddChild(time);
                buffBar.AddChild(box);
                buffSlots.Add((box, icon, time));
            }
            for (int i = 0; i < buffSlots.Count; i++)
            {
                var (box, icon, time) = buffSlots[i];
                box.Visible = i < list.Count;
                if (i >= list.Count) continue;
                var b = list[i];
                icon.Texture = b.Icon;
                // pisca nos últimos 5 segundos
                icon.Modulate = b.Left < 5 && ((int)(t * 4)) % 2 == 0 ? new Color(1, 1, 1, 0.35f) : Colors.White;
                time.Text = Clock(b.Left);
                box.TooltipText = $"{b.Name}\n{b.Text}\nRestam {(b.Left >= 60 ? $"{(int)(b.Left / 60)} min {(int)(b.Left % 60)} s" : $"{Mathf.CeilToInt(b.Left)} s")}";
            }
        }
    }
}
