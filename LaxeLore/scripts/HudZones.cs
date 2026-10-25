using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.World;

namespace LaxeLore
{
    /// <summary>
    /// PROJETO (nível 40 ao 100): janela do Guardião dos Abismos (NPC 49901). Lista as zonas de nível alto
    /// com o nível pedido; nas zonas, também leva de volta para Mioden.
    /// </summary>
    public partial class Hud
    {
        public PanelContainer ZonesWin;
        VBoxContainer zonesList;
        public bool ZonesOpen => ZonesWin != null && ZonesWin.Visible;

        void BuildZones()
        {
            ZonesWin = UiKit.Window(root, "Zonas de nível alto", new Vector2(420, 150), 380, AfterWindowChange);
            var body = UiKit.Body(ZonesWin);
            var info = UiKit.Text("Terras além do nível 40, cheias de monstros de elite. (PROJETO do LaxeLore)", 12);
            info.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            info.CustomMinimumSize = new Vector2(360, 0);
            body.AddChild(info);
            zonesList = new VBoxContainer();
            zonesList.AddThemeConstantOverride("separation", 4);
            body.AddChild(zonesList);
            WireDragOn(null, ZonesWin);
        }

        public void OpenZones()
        {
            if (ZonesWin == null) return;
            CloseNpcMode();
            foreach (var c in zonesList.GetChildren()) c.QueueFree();
            if (Sim.Map.Id != Simulation.ZoneHub && Db.Maps.TryGetValue(Simulation.ZoneHub, out var hub))
                zonesList.AddChild(ZoneButton($"Voltar para {hub.Name}", "", Simulation.ZoneHub));
            foreach (var z in Db.HighZones)
            {
                string why = Sim.CanEnterZone(z);
                var lv = Db.Monsters.Values.Where(m => m.Elite && z.Spawns.Any(s => s.MonsterId == m.Id)).Select(m => m.Level).DefaultIfEmpty(0);
                string range = $"monstros {lv.Min()}–{lv.Max()}";
                var b = ZoneButton($"{z.Name}  (nível {z.MinLevel}+)", z.Id == Sim.Map.Id ? "você está aqui" : why != "" ? why : range, z.Id);
                b.Disabled = why != "" || z.Id == Sim.Map.Id;
                zonesList.AddChild(b);
            }
            ZonesWin.Visible = true;
            ZonesWin.MoveToFront();
        }

        Button ZoneButton(string text, string tip, int mapId)
        {
            var b = UiKit.Btn(text, () => { ZonesWin.Visible = false; if (Sim.CmdEnterZone(mapId) != "") AfterWindowChange(); }, 14);
            b.TooltipText = tip;
            b.Alignment = HorizontalAlignment.Left;
            b.CustomMinimumSize = new Vector2(360, 28);
            return b;
        }
    }
}
