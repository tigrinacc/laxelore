using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.Rules;
using LaxeLore.Core.World;

namespace LaxeLore
{
    /// <summary>
    /// Aviso de desgaste (INTER_DUR_WARNING_WINDOW, cliente 2008): o boneco no canto mostra em amarelo a peça
    /// gasta e em vermelho a quebrada. Conserto nos NPCs de arma, armadura e acessório.
    /// </summary>
    public partial class Hud
    {
        OrigView durView;
        Control durWin;
        /// <summary>Slot do jogo → nome da peça na janela original.</summary>
        static readonly Dictionary<string, string> DurParts = new Dictionary<string, string>
        {
            ["head"] = "HEAD", ["body"] = "BODY", ["feet"] = "SHOES", ["arms"] = "GLOVE", ["weapon"] = "R_WEAPON", ["shield"] = "L_WEAPON",
        };

        void BuildWear()
        {
            durView = OrigView.Build("INTER_DUR_WARNING_WINDOW");
            root.AddChild(durView);
            durWin = durView.N("INTER_DUR_WARNING_WINDOW");
            if (durWin == null) return;
            durWin.MouseFilter = Control.MouseFilterEnum.Ignore;
            Place(durWin, false);
            RefreshWear();
        }

        string DurLine(string id)
        {
            var (cur, max) = ItemRef.Durability(Db, id);
            return max > 0 ? $"\nDurabilidade {cur}/{max}{(cur <= 0 ? "  (QUEBRADO)" : "")}" : "";
        }

        public void RefreshWear()
        {
            if (durWin == null || W?.Sim?.Player == null) return;
            bool any = false;
            foreach (var (slot, part) in DurParts)
            {
                int band = 0;
                if (C.Equip.TryGetValue(slot, out var id)) { var (cur, max) = ItemRef.Durability(Db, id); band = Simulation.WearBand(cur, max); }
                // no original os nomes têm erros (NORNAL, R/L trocados): procura pelos dois jeitos
                foreach (var (b, word) in new[] { (0, "NORMAL"), (1, "DANGER"), (2, "BREAK") })
                {
                    bool on = band == b && band > 0;
                    durView.Show($"INTER_DUR_ICON_{part}_{word}_IMAGE", on);
                    if (word == "NORMAL") durView.Show($"INTER_DUR_ICON_{part}_NORNAL_IMAGE", false);
                    any |= on;
                }
            }
            durWin.Visible = any;
        }

        void AddRepairOption(LaxeLore.Core.Data.NpcDef d)
        {
            if (d.Role != "weapon" && d.Role != "armor" && d.Role != "accessory") return;
            int cost = Sim.RepairAllCost();
            if (cost <= 0) return;
            var b = NpcOption($"Consertar ({cost} de ouro)", () => { Sim.CmdRepairAll(); RefreshWear(); if (OpenNpc != null) ShowNpc(OpenNpc); });
            b.CustomMinimumSize = new Vector2(190, 26);
            b.Disabled = C.Gold < cost;
            npcButtons.AddChild(b);
        }
    }
}
