using System.Collections.Generic;
using LaxeLore.Core.Data;

namespace LaxeLore.Core.Model
{
    /// <summary>
    /// Armazém da conta (regra do original: "guarda itens e ouro; o que foi guardado num
    /// armazém pode ser retirado em qualquer NPC de armazém, de qualquer cidade").
    /// É da conta, não do personagem: todos os personagens do mesmo jogador compartilham.
    /// Num servidor, isto vira uma tabela por conta.
    /// </summary>
    public sealed class Warehouse
    {
        public const int Size = 135;          // 3 abas de 45 (janela original do armazém)
        public const int PerTab = 45;
        public const long MaxGold = 2_000_000_000;
        public List<string> Items = new List<string>();
        public long Gold;

        /// <summary>Itens que não podem ir para o armazém ("창고에 저장 할 수 없는 아이템입니다").</summary>
        public static bool CanStore(ItemDef it) => it != null && it.Kind != "quest";

        public string Store(GameDb db, Character c, int invIndex)
        {
            if (invIndex < 0 || invIndex >= c.Inventory.Count) return "Item inválido.";
            var it = db.Item(c.Inventory[invIndex]);
            if (!CanStore(it)) return "Este item não pode ser guardado no armazém.";
            if (Items.Count >= Size) return "Armazém cheio.";
            Items.Add(c.Inventory[invIndex]);
            c.Inventory.RemoveAt(invIndex);
            return "";
        }

        public string TakeOut(Character c, int index, GameDb db = null)
        {
            if (index < 0 || index >= Items.Count) return "Item inválido.";
            if (!c.CanTake(db, Items[index])) return "Inventário cheio.";
            c.Inventory.Add(Items[index]);
            Items.RemoveAt(index);
            return "";
        }

        public string Deposit(Character c, long amount)
        {
            if (amount <= 0) return "Valor inválido.";
            if (amount > c.Gold) return "Você não tem esse ouro.";
            if (Gold + amount > MaxGold) return "O armazém não comporta tanto ouro.";
            c.Gold -= amount; Gold += amount;
            return "";
        }

        public string Withdraw(Character c, long amount)
        {
            if (amount <= 0) return "Valor inválido.";
            if (amount > Gold) return "Não há esse ouro no armazém.";
            Gold -= amount; c.Gold += amount;
            return "";
        }

        public object ToJson() => new Dictionary<string, object> { ["gold"] = Gold, ["items"] = new List<object>(Items) };

        public static Warehouse FromJson(object o)
        {
            var w = new Warehouse { Gold = (long)J.Num(o, "gold"), Items = J.Strs(o, "items") };
            if (w.Gold < 0) w.Gold = 0;
            return w;
        }

        /// <summary>Remove itens que não existem mais no banco de dados (saves antigos).</summary>
        public bool Repair(GameDb db) => Items.RemoveAll(i => db.Item(i) == null) > 0;
    }
}
