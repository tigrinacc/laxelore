using System;
using System.Collections.Generic;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Rules;

namespace LaxeLore.Core.Model
{
    /// <summary>
    /// "CRIAR PERSONAGEM FULL" (para testes): pega um personagem recém-criado e leva ao máximo —
    /// último estágio da classe, nível máximo, ouro máximo, todas as skills no nível máximo e o
    /// melhor equipamento do jogo para o tipo de arma da classe.
    /// </summary>
    public static class FullCharacter
    {
        /// <summary>Ouro máximo (cabe no int de 32 bits que o cliente original usava).</summary>
        public const long MaxGold = 2_000_000_000;

        public static void Apply(GameDb db, Character c)
        {
            var baseCls = db.Classes[c.Class(db)?.BaseClass ?? c.ClassId];

            // último estágio da classe
            var cls = baseCls;
            while (db.Classes.TryGetValue(cls.NextId, out var n)) cls = n;
            c.ClassId = cls.Id;

            // nível máximo: pontos de cada nível + bônus de cada evolução
            c.Level = db.MaxLevel;
            c.Exp = 0;
            c.Points += (c.Level - 1) * cls.PointsPerLevel + (cls.Tier - 1) * Character.PromotePoints;
            c.Gold = MaxGold;

            // todas as skills que a classe pode aprender, no nível máximo
            foreach (var s in c.AvailableSkills(db)) c.Skills[s.Id] = s.MaxLevel;

            // equipamento
            c.Equip.Clear();
            c.Inventory.Clear();
            foreach (var id in BestGear(db, baseCls)) c.Equip[db.Item(id).Slot] = id;
            // o resto é distribuído no perfil da classe (atributos iniciais acima de 9 viram pesos: Fighter 4/2/2/1/1)
            var wts = baseCls.Attrs.Select(a => Math.Max(1, a - 9)).ToArray();
            int total = wts.Sum(), pool = c.Points;
            for (int i = 0; i < 5; i++) { int share = pool * wts[i] / total; c.Attrs[i] += share; c.Points -= share; }
            for (int i = 0; c.Points > 0; i = (i + 1) % 5) { c.Attrs[i]++; c.Points--; }

            // poções mais fortes
            var hp = db.Items.Values.Where(i => i.IsPotion && i.Hp > 0).OrderByDescending(i => i.Hp).FirstOrDefault();
            var mp = db.Items.Values.Where(i => i.IsPotion && i.Mp > 0).OrderByDescending(i => i.Mp).FirstOrDefault();
            for (int i = 0; i < 10; i++)
            {
                if (hp != null) c.Inventory.Add(hp.Id);
                if (mp != null) c.Inventory.Add(mp.Id);
            }

            // barra de atalhos: skills ativas mais altas nas teclas 1..6, poções no 7 e 8
            for (int i = 0; i < c.Hotbar.Length; i++) c.Hotbar[i] = null;
            var active = c.AvailableSkills(db).Where(s => !s.IsPassive && s.ClassId != 0)
                          .OrderByDescending(s => s.Tier).ThenBy(s => s.Id).Take(6).ToList();
            for (int i = 0; i < active.Count; i++) c.Hotbar[i] = "skill:" + active[i].Id;
            if (hp != null) c.Hotbar[6] = "item:" + hp.Id;
            if (mp != null) c.Hotbar[7] = "item:" + mp.Id;
            c.Hp = c.Mp = -1;   // enche ao entrar
        }

        /// <summary>Prefixo do id (id/100) da arma inicial da classe: 112 machado, 115 garra, 127 arco, 128 cajado...</summary>
        static string Family(string id) => id != null && id.Length >= 3 ? id.Substring(0, 3) : "";

        /// <summary>
        /// Só itens com arte no cliente: muitos itens de nível alto (Sword1_11, Bow20, Armor_20...) existem
        /// só na tabela ITEM_S, sem ícone nem modelo 3D, e ficariam invisíveis.
        /// </summary>
        public static bool HasArt(ItemDef i) => i.Icon != "" && (i.Slot != "weapon" && i.Slot != "shield" || i.Model != "");

        static bool Caster(ClassDef baseCls) => baseCls.Id == 7 || baseCls.Id == 8;

        /// <summary>O melhor item de cada parte, pela "família" (tipo) e pelo maior tier/nível exigido.</summary>
        public static List<string> BestGear(GameDb db, ClassDef baseCls)
        {
            var outp = new List<string>();
            ItemDef Best(Func<ItemDef, bool> pick, Func<ItemDef, double> score)
                => db.Items.Values.Where(i => i.IsEquip && HasArt(i) && pick(i))
                     .OrderByDescending(i => i.Tier).ThenByDescending(i => i.Price).ThenByDescending(score).ThenBy(i => i.Id)
                     .FirstOrDefault();

            var start = baseCls.StartItems.Select(db.Item).Where(i => i != null && i.IsEquip).ToList();
            var w0 = start.FirstOrDefault(i => i.Slot == "weapon");
            var weapon = w0 != null ? Best(i => i.Slot == "weapon" && Family(i.Id) == Family(w0.Id), i => i.AtkMax + i.AtkMin) : null;
            if (weapon != null) outp.Add(weapon.Id);
            bool shield = start.Any(i => i.Slot == "shield") && weapon != null && !weapon.TwoHanded;
            if (shield && Best(i => i.Slot == "shield", i => i.Defense + i.Block) is ItemDef sh) outp.Add(sh.Id);

            bool caster = Caster(baseCls);
            var body = Best(i => i.Slot == "body" && i.Kind == (caster ? "robe" : "armor"), i => i.Defense)
                       ?? Best(i => i.Slot == "body", i => i.Defense);
            if (body != null) outp.Add(body.Id);
            foreach (var (slot, melee, magic) in new[] { ("arms", "gauntlet", "glove"), ("feet", "sabaton", "boots") })
            {
                var it = Best(i => i.Slot == slot && i.Kind == (caster ? magic : melee), i => i.Defense) ?? Best(i => i.Slot == slot, i => i.Defense);
                if (it != null) outp.Add(it.Id);
            }
            foreach (var slot in new[] { "head", "belt", "ring", "amulet" })
                if (Best(i => i.Slot == slot, i => i.Defense + i.Bonus) is ItemDef it) outp.Add(it.Id);
            return outp;
        }
    }
}
