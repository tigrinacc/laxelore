using System.Linq;
using Godot;
using LaxeLore.Core.World;

namespace LaxeLore
{
    /// <summary>
    /// Barra de combate (cliente 2008): arco GAGE_BT_MAIN_* ao lado do retrato, com as 5 lâmpadas, e as
    /// 5 skills de barra logo abaixo (clique para usar; gastam todas as lâmpadas acesas).
    /// </summary>
    public partial class Hud
    {
        Control gaugeBox;
        TextureRect gaugeLit, gaugeNum;
        readonly System.Collections.Generic.List<UiKitIconButton> gaugeBtns = new System.Collections.Generic.List<UiKitIconButton>();

        static Texture2D G08(string n) => OrigUiDb.Tex($"2008/gage_bt_main_{n}.tga");

        void BuildGauge()
        {
            gaugeBox = new Control { Position = new Vector2(214, 4), Size = new Vector2(150, 110), MouseFilter = Control.MouseFilterEnum.Ignore, Name = "BattleGauge" };
            root.AddChild(gaugeBox);
            gaugeBox.AddChild(new TextureRect { Texture = G08("bg"), Size = new Vector2(110, 74), MouseFilter = Control.MouseFilterEnum.Ignore });
            gaugeLit = new TextureRect { Size = new Vector2(110, 74), MouseFilter = Control.MouseFilterEnum.Ignore };
            gaugeBox.AddChild(gaugeLit);
            gaugeNum = new TextureRect { Position = new Vector2(40, 14), Size = new Vector2(39, 42), MouseFilter = Control.MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
            gaugeBox.AddChild(gaugeNum);
            var row = new HBoxContainer { Position = new Vector2(2, 74), MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 2);
            gaugeBox.AddChild(row);
            foreach (var s in Db.Skills.Values.Where(s => s.IsGauge).OrderBy(s => s.Id))
            {
                var sid = s.Id;
                var b = new UiKitIconButton { Icon = UiKit.SkillIcon(s), CustomMinimumSize = new Vector2(26, 26), SkillId = sid };
                b.Pressed += () => { Sim.CmdGauge(sid); RefreshGauge(); };
                row.AddChild(b);
                gaugeBtns.Add(b);
            }
            Place(gaugeBox, false);
            RefreshGauge();
        }

        public void RefreshGauge()
        {
            if (gaugeBox == null || W?.Sim?.Player == null) return;
            var p = Sim.Player;
            int n = p.Lamps;
            gaugeLit.Texture = n > 0 ? G08("get" + System.Math.Min(5, n)) : null;
            gaugeNum.Texture = n >= 5 ? G08("fullb") : n > 0 ? G08("0" + n) : null;
            gaugeBox.TooltipText = $"Barra de combate: {n}/5 lâmpadas ({p.Gauge % Simulation.GaugePerLamp:0}% para a próxima). Derrote monstros para acender.";
            foreach (var b in gaugeBtns)
            {
                var s = Db.Skills[b.SkillId];
                b.Disabled = n < 1;
                b.TooltipText = $"{s.Name}\n{s.Desc}\n\nAgora ({n} lâmpada{(n == 1 ? "" : "s")}): {(n > 0 ? Simulation.GaugeEffect(s.Id, n) : "barra vazia")}";
                b.QueueRedraw();
            }
        }
    }

    /// <summary>Botão quadrado só com ícone (escurece quando desabilitado).</summary>
    public partial class UiKitIconButton : BaseButton
    {
        public Texture2D Icon;
        public int SkillId;
        public override void _Ready() { FocusMode = FocusModeEnum.None; MouseEntered += QueueRedraw; MouseExited += QueueRedraw; }
        public override void _Draw()
        {
            var r = new Rect2(Vector2.Zero, Size);
            DrawRect(r, new Color(0, 0, 0, 0.6f));
            if (Icon != null) DrawTextureRect(Icon, r.Grow(-1), false, Disabled ? new Color(0.35f, 0.35f, 0.35f) : Colors.White);
            DrawRect(r, IsHovered() && !Disabled ? new Color(1f, 0.85f, 0.4f) : new Color(0.55f, 0.45f, 0.25f), false, 1);
        }
    }
}
