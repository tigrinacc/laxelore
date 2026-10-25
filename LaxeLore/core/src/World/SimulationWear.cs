using System;
using System.Linq;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;

namespace LaxeLore.Core.World
{
    /// <summary>
    /// Desgaste do equipamento (durabilidade da tabela Item; janela INTER_DUR_WARNING_WINDOW de 2008).
    /// PROJETO (o servidor decidia): a arma perde 1 a cada 20 golpes que acertam; uma peça de armadura
    /// (sorteada entre as vestidas) perde 1 a cada 12 golpes recebidos. Quebrada (0) não conta nos atributos.
    /// Conserto nos NPCs de loja de equipamento (preço original do Priston Tale).
    /// </summary>
    public sealed partial class Simulation
    {
        public const int WearPerWeaponHits = 20, WearPerArmorHits = 12;
        static readonly string[] ArmorSlots = { "body", "arms", "feet", "head", "shield" };

        void WearWeapon(PlayerEntity p)
        {
            if (p.God || ++p.WearDealt < WearPerWeaponHits) return;
            p.WearDealt = 0;
            Wear(p, "weapon", 1);
        }

        void WearArmor(PlayerEntity p)
        {
            if (p.God || ++p.WearTaken < WearPerArmorHits) return;
            p.WearTaken = 0;
            var worn = ArmorSlots.Where(s => p.C.Equip.ContainsKey(s) && ItemRef.Durability(Db, p.C.Equip[s]).max > 0).ToList();
            if (worn.Count > 0) Wear(p, worn[Rng.Next(worn.Count)], 1);
        }

        /// <summary>0 normal, 1 perigo (até 25%), 2 quebrada.</summary>
        public static int WearBand(int cur, int max) => max <= 0 ? 0 : cur <= 0 ? 2 : cur * 4 <= max ? 1 : 0;

        public void Wear(PlayerEntity p, string slot, int amount)
        {
            if (!p.C.Equip.TryGetValue(slot, out var id)) return;
            var (cur, max) = ItemRef.Durability(Db, id);
            if (max == 0 || cur <= 0) return;
            int band0 = WearBand(cur, max);
            int nc = Math.Max(0, cur - amount);
            p.C.Equip[slot] = ItemRef.WithDurability(Db, id, nc);
            int band = WearBand(nc, max);
            if (band != band0)
            {
                var name = Db.Item(id)?.Name;
                Emit(EvType.Durability, p.Id, text: slot, value: band);
                Emit(EvType.Message, p.Id, text: band == 2 ? $"{name} quebrou! Leve a um ferreiro para consertar." : $"{name} está se desgastando ({nc}/{max}).");
                if (band == 2) { Recalc(p); Emit(EvType.Stats, p.Id); }
            }
        }

        /// <summary>ORIGINAL do Priston Tale (GetInvenItemPrice): conserto = (preço − valor puro) / 8.</summary>
        public int RepairCost(string id)
        {
            var (cur, max) = ItemRef.Durability(Db, id);
            if (max == 0 || cur >= max) return 0;
            int price = Db.Item(id)?.Price ?? 0;
            return Math.Max(1, (int)((price - Character.PureSellPrice(Db, id)) / 8f));
        }

        public int RepairAllCost() => Player.C.Equip.Values.Sum(RepairCost);

        public string CmdRepairAll()
        {
            var p = Player;
            int cost = RepairAllCost();
            if (cost == 0) { Emit(EvType.Message, p.Id, text: "Nada para consertar."); return "nada"; }
            if (p.C.Gold < cost) { Emit(EvType.Message, p.Id, text: $"O conserto custa {cost} de ouro."); return "sem ouro"; }
            p.C.Gold -= cost;
            bool wasBroken = false;
            foreach (var slot in p.C.Equip.Keys.ToList())
            {
                var id = p.C.Equip[slot];
                if (ItemRef.Broken(Db, id)) wasBroken = true;
                var (_, max) = ItemRef.Durability(Db, id);
                if (max > 0) p.C.Equip[slot] = ItemRef.WithDurability(Db, id, max);
                Emit(EvType.Durability, p.Id, text: slot, value: 0);
            }
            if (wasBroken) Recalc(p);
            Emit(EvType.Message, p.Id, text: $"Equipamento consertado por {cost} de ouro.");
            Emit(EvType.Inventory, p.Id); Emit(EvType.Stats, p.Id);
            return "";
        }
    }
}
