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

            // armas que as outras skills da classe pedem (troca pelo inventário)
            foreach (var id in SkillWeapons(db, c)) c.Inventory.Add(id);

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
            // skills ativas nas teclas 1..6 e 9, 0 (7 e 8 = poções); o resto fica na janela de skills (K)
            var active = c.AvailableSkills(db).Where(s => !s.IsPassive && !s.IsGauge && s.ClassId != 0)
                          .OrderByDescending(s => s.Tier).ThenBy(s => s.Id).Take(8).ToList();
            int[] keys = { 0, 1, 2, 3, 4, 5, 8, 9 };
            for (int i = 0; i < active.Count; i++) c.Hotbar[keys[i]] = "skill:" + active[i].Id;
            if (hp != null) c.Hotbar[6] = "item:" + hp.Id;
            if (mp != null) c.Hotbar[7] = "item:" + mp.Id;
            c.Hp = c.Mp = -1;   // enche ao entrar
        }

        /// <summary>
        /// Só itens com arte no cliente (ícone e, para armas e escudos, modelo 3D).
        /// </summary>
        public static bool HasArt(ItemDef i) => i.Icon != "" && (i.Slot != "weapon" && i.Slot != "shield" || i.Model != "");

        /// <summary>
        /// O melhor item de cada parte que a classe pode vestir: mesmo tipo da arma inicial, maior nível exigido
        /// (até o nível do personagem), depois o maior valor.
        /// </summary>
        public static List<string> BestGear(GameDb db, ClassDef baseCls, int level = 100)
        {
            var outp = new List<string>();
            ItemDef Best(Func<ItemDef, bool> pick, Func<ItemDef, double> score)
                => db.Items.Values.Where(i => i.IsEquip && HasArt(i) && i.ReqLevel <= level &&
                                              (i.Classes.Count == 0 || i.Classes.Contains(baseCls.Id)) && pick(i))
                     .OrderByDescending(i => i.ReqLevel).ThenByDescending(score).ThenByDescending(i => i.Price).ThenBy(i => i.Id)
                     .FirstOrDefault();

            var start = baseCls.StartItems.Select(db.Item).Where(i => i != null && i.IsEquip).ToList();
            var w0 = start.FirstOrDefault(i => i.Slot == "weapon");
            var weapon = w0 != null ? Best(i => i.Slot == "weapon" && i.Kind == w0.Kind, i => i.AtkMax + i.AtkMin + i.Magic) : null;
            if (weapon != null) outp.Add(weapon.Id);
            // escudo: classes que começam com ele (Knight, Atalanta) e o Mechanician (maça de uma mão + escudo)
            bool shield = (start.Any(i => i.Slot == "shield") || baseCls.Id == 2) && weapon != null && !weapon.TwoHanded;
            if (shield && Best(i => i.Slot == "shield", i => i.Defense + i.Block) is ItemDef sh) outp.Add(sh.Id);
            foreach (var slot in new[] { "body", "arms", "feet", "head", "belt", "ring", "amulet", "sheltom" })
                if (Best(i => i.Slot == slot, i => i.Defense + i.Block + i.AddHp + i.Carry + i.HpRegen + i.Crit) is ItemDef it) outp.Add(it.Id);
            return outp;
        }

        /// <summary>
        /// Armas extras para o inventário do full: a melhor arma de cada tipo que alguma skill de 2008 da classe
        /// exige e a arma equipada não atende (ex.: Fighter com machado leva espada e maça; Blade Runner leva foice).
        /// </summary>
        public static List<string> SkillWeapons(GameDb db, Character c)
        {
            var outp = new List<string>();
            c.Equip.TryGetValue("shield", out var sid);
            var held = new List<ItemDef> { c.Weapon(db) };
            foreach (var s in c.AvailableSkills(db).Where(s => s.Is2008 && !s.IsPassive))
            {
                if (held.Any(w => Formulas.WeaponOk(s.WeaponMask, w, db.Item(sid)))) continue;
                var best = db.Items.Values.Where(i => i.Slot == "weapon" && HasArt(i) && i.ReqLevel <= c.Level && Formulas.WeaponOk(s.WeaponMask, i, null))
                             .OrderByDescending(i => i.ReqLevel).ThenByDescending(i => i.AtkMax + i.Magic).FirstOrDefault();
                if (best == null) continue;
                held.Add(best);
                outp.Add(best.Id);
            }
            return outp;
        }
    }
}
