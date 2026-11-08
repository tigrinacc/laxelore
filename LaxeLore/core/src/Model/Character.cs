using System;
using System.Collections.Generic;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Rules;

namespace LaxeLore.Core.Model
{
    /// <summary>
    /// Personagem salvo (o que um servidor guardaria no banco): aparência, classe,
    /// nível, atributos, equipamento, inventário, ouro, skills aprendidas, onde está.
    /// </summary>
    public sealed class Character
    {
        public const int InventorySize = 60;          // 3 abas de 20 (interface original)
        public const int HotbarSize = 20;              // barra de atalhos: 1..0 e, PROJETO, a 2ª fileira (F1 abre; Shift+1..0)
        /// <summary>Pontos livres para distribuir na criação (tela original "Pontos restantes").</summary>
        public const int CreationPoints = 5;
        public static readonly string[] Slots = { "weapon", "shield", "body", "arms", "feet", "head", "belt", "ring", "ring2", "amulet" };

        public string Name = "Aventureiro";
        public string Gender = "woman";          // "man" | "woman"
        public string Face = "", Hair = "";
        public int ClassId = 1;
        public int Level = 1;
        public long Exp;
        public long Gold;
        public int Points;
        public int[] Attrs = { 10, 10, 10, 10, 10 };
        public Dictionary<string, string> Equip = new Dictionary<string, string>();
        /// <summary>PROJETO (troca de armas, tecla Y): o outro conjunto de arma e escudo, guardado fora das mãos, e qual está em uso (1 ou 2).</summary>
        public Dictionary<string, string> OtherSet = new Dictionary<string, string>();
        public int ActiveSet = 1;
        public static readonly string[] SetSlots = { "weapon", "shield" };
        public List<string> Inventory = new List<string>();
        public Dictionary<int, int> Skills = new Dictionary<int, int>();   // skill id -> nível aprendido
        public string[] Hotbar = new string[HotbarSize];                            // "skill:111" | "item:71111"
        public int MapId = 40001;
        /// <summary>Versão do mundo do save: 2008 = mapas do cliente v1.0.337. Saves de 2007 voltam ao início.</summary>
        public const int WorldVersion = 2008;
        public int World = WorldVersion;
        /// <summary>Cor do cabelo 1..9 (texturas 121g1t0c do original).</summary>
        public int HairColor = 1;
        public float X, Z;
        public float Hp = -1, Mp = -1;
        /// <summary>Quests em andamento: id -> contadores (um por alvo de "derrotar", na ordem dos passos).</summary>
        public Dictionary<int, int[]> QuestActive = new Dictionary<int, int[]>();
        public HashSet<int> QuestDone = new HashSet<int>();
        /// <summary>Técnicas de criação compradas no Artesão (ids da tabela Crafting: 80101..80103 decompor até o nível
        /// 40/80/100, 80201 juntar pó em fragmento, 80301 desfazer fragmento em pó).</summary>
        public HashSet<int> CraftTechs = new HashSet<int>();
        /// <summary>Conselheiro (tabela Advise): dicas já mostradas e se o jogador desligou as dicas.</summary>
        public HashSet<int> AdviseSeen = new HashSet<int>();
        public bool AdviseOff;
        /// <summary>2008: memória de teleporte (INTER_WARP_MEMORY_WINDOW): lugares guardados e quantos espaços estão
        /// abertos (3 de começo; o Pergaminho de Expansão da Memória abre mais, até 9).</summary>
        public List<WarpMark> WarpMarks = new List<WarpMark>();
        public int WarpSlots = 3;
        public const int WarpMax = 9;
        /// <summary>2008: monstros memorizados com o Orbe da Memória (transformação e, PROJETO, mascote). Até 20.</summary>
        public List<string> Memorized = new List<string>();
        public const int MemorizedMax = 20;
        /// <summary>2008: duelos (vitórias, derrotas) e pontos PK (vitórias valendo; cheio vira Orbe da Vida).</summary>
        public int DuelWins, DuelLosses, PkPoints;
        public const int PkMax = 10;
        /// <summary>Durante a sessão (não vai para o save): transformação e mascote passam de um mapa para o outro.</summary>
        public string DisguiseId = "", PetId = "";
        /// <summary>Modo GM (/gm): libera os comandos, CTRL corre e ' voa. Vale até sair do jogo.</summary>
        public bool GmOn;
        /// <summary>PROJETO (comando /taxaexp): multiplicador da EXP recebida (vai para o save).</summary>
        public float ExpMult = 1f;
        public float DisguiseLeft;

        // --------------------------------------------------------------- criação
        public static Character Create(GameDb db, string name, string gender, int classId, string face, string hair,
                                       int hairColor = 1, int[] bonus = null)
        {
            var cls = db.Classes[classId];
            var c = new Character
            {
                Name = name, Gender = gender, ClassId = classId, Face = face, Hair = hair,
                Attrs = (int[])cls.Attrs.Clone(), MapId = cls.StartMap, HairColor = Math.Max(1, Math.Min(9, hairColor)),
            };
            // pontos livres da criação: nunca negativos, no máximo CreationPoints no total
            if (bonus != null)
            {
                int left = CreationPoints;
                for (int i = 0; i < Math.Min(5, bonus.Length); i++)
                {
                    int b = Math.Max(0, Math.Min(left, bonus[i]));
                    c.Attrs[i] += b;
                    left -= b;
                }
                c.Points += left;   // o que sobrar fica para distribuir no jogo
            }
            c.X = (cls.StartX + 0.5f);
            c.Z = -(cls.StartY + 0.5f);
            foreach (var id in cls.StartItems)
            {
                var it = db.Item(id);
                if (it == null) continue;
                if (it.IsEquip && !c.Equip.ContainsKey(it.Slot) && Formulas.CanEquip(it, 1, c.Attrs, cls.BaseClass) == "")
                    c.Equip[it.Slot] = id;
                else c.Inventory.Add(id);
            }
            // masteries básicas e skills de nível 1 começam "conhecidas" no nível 0 (precisa aprender no mestre)
            var hpPot = c.Inventory.FirstOrDefault(i => db.Item(i) is ItemDef p && p.IsPotion && p.Hp > 0);
            var mpPot = c.Inventory.FirstOrDefault(i => db.Item(i) is ItemDef p && p.IsPotion && p.Mp > 0);
            if (hpPot != null) c.Hotbar[6] = "item:" + hpPot;
            if (mpPot != null) c.Hotbar[7] = "item:" + mpPot;
            return c;
        }

        public ClassDef Class(GameDb db) => db.Classes.TryGetValue(ClassId, out var c) ? c : null;

        // --------------------------------------------------------------- ficha
        public Sheet MakeSheet(GameDb db, float dmgBonusPct = 0, float defBonusPct = 0, IEnumerable<int[]> buffStates = null)
        {
            var states = PassiveStates(db);
            if (buffStates != null) states.AddRange(buffStates);
            foreach (var id in Equip.Values) if (!ItemRef.Broken(db, id)) { states.AddRange(Intensify.Bonus(db, id)); states.AddRange(Rarity.Bonus(db, id)); }
            states.AddRange(Intensify.SetBonus(db, Equip.Values));
            return Formulas.Make(db, Attrs, Level, Equip, false, dmgBonusPct, defBonusPct, MasteryBonus(db), states);
        }

        /// <summary>Efeitos das passivas de 2008 aprendidas (as de maestria só valem com a arma certa).</summary>
        public List<int[]> PassiveStates(GameDb db)
        {
            var outp = new List<int[]>();
            var w = Weapon(db); var sh = Shield(db);
            foreach (var kv in Skills)
            {
                if (kv.Value <= 0 || !db.Skills.TryGetValue(kv.Key, out var s) || !s.Is2008 || !s.IsPassive) continue;
                if (!Formulas.WeaponOk(s.WeaponMask, w, sh)) continue;
                outp.AddRange(s.At(kv.Value).States);
            }
            return outp;
        }

        /// <summary>Masteries (skills passivas 101..106, 411, 711...) somam % de dano com o tipo de arma.</summary>
        public float MasteryBonus(GameDb db)
        {
            Equip.TryGetValue("weapon", out var wid);
            var w = db.Item(wid);
            float pct = 0;
            foreach (var kv in Skills)
            {
                if (!db.Skills.TryGetValue(kv.Key, out var s) || !s.IsPassive || kv.Value <= 0) continue;
                if (MasteryMatches(s, w)) pct += s.At(kv.Value).Value * 0.5f;
            }
            return pct;
        }

        static bool MasteryMatches(SkillDef s, ItemDef w)
        {
            string n = s.Name.ToLowerInvariant();
            string k = w?.Kind ?? "";
            if (n.Contains("sword")) return k.Contains("sword");
            if (n.Contains("axe")) return k.Contains("axe");
            if (n.Contains("blunt") || n.Contains("mace")) return k.Contains("mace") || k.Contains("hammer");
            if (n.Contains("claw")) return k == "claw";
            if (n.Contains("bow")) return k == "bow" || k == "crossbow";
            if (n.Contains("staff")) return k == "staff";
            if (n.Contains("javelin") || n.Contains("spear")) return k == "javelin";
            if (n.Contains("scythe") || n.Contains("pike")) return k == "scythe";
            return false;
        }

        public ItemDef Weapon(GameDb db) => Equip.TryGetValue("weapon", out var w) ? db.Item(w) : null;

        /// <summary>Escudo de verdade na mão esquerda (a garra da mão esquerda do Blade Runner não conta).</summary>
        public ItemDef Shield(GameDb db) => Equip.TryGetValue("shield", out var s) && db.Item(s) is ItemDef i && i.Slot == "shield" ? i : null;

        /// <summary>PROJETO: o Blade Runner pode usar uma segunda garra na mão esquerda (no espaço do escudo).</summary>
        public bool CanOffhand(GameDb db, ItemDef it) => it != null && it.Kind == "claw" && (Class(db)?.BaseClass ?? 0) == 3;

        /// <summary>PROJETO: garra nas duas mãos (ataque mais rápido, golpes alternando as mãos).</summary>
        public bool DualClaw(GameDb db) => Weapon(db)?.Kind == "claw" && Equip.TryGetValue("shield", out var s) && db.Item(s)?.Kind == "claw";

        /// <summary>Postura (PCStateAni): 1 mãos vazias, 2 uma mão, 3 duas mãos, 5 dardo, 6 arco, 7 besta, 8 cajado.</summary>
        public int StanceId(GameDb db) => Weapon(db)?.Stance ?? 1;
        public int AttackType(GameDb db) => Weapon(db)?.AttackType ?? 1;

        // --------------------------------------------------------------- inventário
        /// <summary>Espaços ocupados na mochila: itens acumuláveis iguais dividem um espaço (até o limite de pilha).</summary>
        public int SlotsUsed(GameDb db)
        {
            int used = 0;
            var open = new Dictionary<string, int>();
            foreach (var id in Inventory)
            {
                int stack = db.Item(id)?.Stack ?? 1;
                if (stack > 1 && open.TryGetValue(id, out int n) && n < stack) { open[id] = n + 1; continue; }
                used++;
                if (stack > 1) open[id] = 1;
            }
            return used;
        }

        /// <summary>Cabe mais um deste item? (junta numa pilha aberta, ou há espaço livre)</summary>
        public bool CanTake(GameDb db, string id)
        {
            if (db == null) return Inventory.Count < InventorySize;
            int st = db.Item(id)?.Stack ?? 1;
            bool joins = st > 1 && Inventory.Count(x => x == id) % st != 0;
            return joins || SlotsUsed(db) < InventorySize;
        }

        public string Give(GameDb db, string id)
        {
            if (!CanTake(db, id)) return "Inventário cheio.";
            Inventory.Add(id);
            return "";
        }

        public string EquipFromInventory(GameDb db, int index, string toSlot = null)
        {
            if (index < 0 || index >= Inventory.Count) return "";
            var id = Inventory[index];
            var it = db.Item(id);
            var why = Formulas.CanEquip(it, Level, Attrs, Class(db)?.BaseClass ?? 0);
            if (why != "") return $"{it?.Name}: {why}";
            Inventory.RemoveAt(index);
            var w = Weapon(db);
            if (it.Slot == "weapon" && it.TwoHanded && Equip.ContainsKey("shield"))
            { Inventory.Add(Equip["shield"]); Equip.Remove("shield"); }
            if (it.Slot == "shield" && w != null && w.TwoHanded)
            { Inventory.Add(Equip["weapon"]); Equip.Remove("weapon"); }
            // dois anéis (PROJETO, o 2º espaço do inventário original): vai para o livre, ou para o pedido ao arrastar
            string slot = it.Slot;
            // garra na mão esquerda (Blade Runner): arrastada para o espaço do escudo, ou a 2ª garra com a mão esquerda livre
            if (CanOffhand(db, it) && (toSlot == "shield" || (toSlot == null && w?.Kind == "claw" && !Equip.ContainsKey("shield"))))
                slot = "shield";
            // arma que não é garra na mão direita: a garra da esquerda volta para a mochila
            if (slot == "weapon" && it.Kind != "claw" && Equip.TryGetValue("shield", out var offId) && db.Item(offId)?.Kind == "claw")
            { Inventory.Add(offId); Equip.Remove("shield"); }
            if (slot == "ring")
                slot = toSlot == "ring" || toSlot == "ring2" ? toSlot : Equip.ContainsKey("ring") && !Equip.ContainsKey("ring2") ? "ring2" : "ring";
            if (Equip.TryGetValue(slot, out var old)) Inventory.Add(old);
            Equip[slot] = id;
            return "";
        }

        public string Unequip(string slot)
        {
            if (!Equip.ContainsKey(slot)) return "";
            if (Inventory.Count >= InventorySize) return "Inventário cheio.";
            Inventory.Add(Equip[slot]);
            Equip.Remove(slot);
            return "";
        }

        // --------------------------------------------------------------- progressão
        /// <summary>Soma EXP; devolve quantos níveis subiu.</summary>
        public int AddExp(GameDb db, long amount)
        {
            int ups = 0;
            if (Level >= db.MaxLevel) { Exp = 0; return 0; }
            Exp += amount;
            while (Level < db.MaxLevel && Exp >= db.ExpNeeded(Level))
            {
                Exp -= db.ExpNeeded(Level);
                Level++;
                Points += Class(db)?.PointsPerLevel ?? 5;
                ups++;
            }
            if (Level >= db.MaxLevel) Exp = 0;
            return ups;
        }

        public bool AddPoint(int attr)
        {
            if (Points <= 0) return false;
            Points--;
            Attrs[attr]++;
            return true;
        }

        // --------------------------------------------------------------- skills
        /// <summary>Skills que esta classe pode aprender (classe base e promoções já alcançadas).</summary>
        public IEnumerable<SkillDef> AvailableSkills(GameDb db)
        {
            var cls = Class(db);
            int baseClass = cls?.BaseClass ?? ClassId;
            int tier = cls?.Tier ?? 1;
            bool uses2008 = Uses2008(db);
            foreach (var s in db.Skills.Values.OrderBy(s => s.Is2008 ? (s.IsPassive ? 2 : 1) * 100000 + s.Id : s.Id))
            {
                // HÍBRIDO (PROJETO): as 5 classes de 2008 usam só as skills de 2008; as outras 3 mantêm as de 2007
                // e também recebem as passivas de 2008 que a árvore libera para elas.
                if (s.Is2008)
                {
                    if (!s.IsGauge && s.AllowedFor(baseClass, tier) && (uses2008 || s.IsPassive)) yield return s;
                    continue;
                }
                if (uses2008)
                {
                    if (Late2007(s, baseClass, tier)) yield return s;
                    continue;
                }
                if (s.ClassId == baseClass && s.Tier <= MaxSkillTier(tier)) yield return s;
                else if (s.ClassId == 0 && s.Id >= 101 && s.Id <= 106 && GenericMasteryFor(baseClass, s.Id)) yield return s;
            }
        }

        /// <summary>
        /// HÍBRIDO (PROJETO): o cliente de 2008 só tem skills para a classe base e o 2º estágio (10 por classe).
        /// Do 3º estágio em diante, as classes de 2008 aprendem com o mestre as skills de 2007 da mesma classe:
        /// camada 3 no 3º estágio (nível 40), 4 no 4º (60) e 5 no 5º (80).
        /// </summary>
        public static bool Late2007(SkillDef s, int baseClass, int classTier)
            => !s.Is2008 && s.ClassId == baseClass && s.Tier >= 3 && s.Tier <= classTier;

        static bool GenericMasteryFor(int cls, int id)
        {
            // 101 espada, 102 machado, 103 maça, 104 garra, 105 ?, 106 ?: abertas às classes de combate corpo a corpo
            return cls == 1 || cls == 2 || cls == 3 || cls == 5;
        }

        /// <summary>Camada de skill mais alta que o estágio de classe libera: 1 (base) → 2, 2 → 3, 3 → 4, 4 e 5 → 5.</summary>
        public static int MaxSkillTier(int classTier) => Math.Min(5, Math.Max(1, classTier) + 1);

        /// <summary>Nível mínimo do personagem para cada camada de skill: igual à evolução que a libera (20/40/60).</summary>
        public static int TierLevel(int tier) => tier <= 1 ? 1 : (tier == 2 ? 10 : (tier - 2) * 20);

        // --------------------------------------------------------------- evolução de classe
        public int ClassTier(GameDb db) => Class(db)?.Tier ?? 1;

        /// <summary>A próxima classe (ou null se já está no último estágio).</summary>
        public ClassDef NextClass(GameDb db)
        {
            var cls = Class(db);
            return cls != null && db.Classes.TryGetValue(cls.NextId, out var n) ? n : null;
        }

        /// <summary>"" se pode evoluir agora; senão o motivo.</summary>
        public string CanPromote(GameDb db)
        {
            var next = NextClass(db);
            if (next == null) return "já está no último estágio";
            int need = ClassDef.PromoteLevel(next.Tier);
            if (Level < need) return $"requer nível {need}";
            return "";
        }

        /// <summary>Bônus de cada evolução (ESTIMATIVA): +5 pontos de atributo livres por estágio novo.</summary>
        public const int PromotePoints = 5;

        public string Promote(GameDb db)
        {
            var why = CanPromote(db);
            if (why != "") return why;
            var next = NextClass(db);
            ClassId = next.Id;
            Points += PromotePoints;
            return "";
        }

        /// <summary>Esta classe usa as skills de 2008 (Fighter, Blade Runner, Ranger, Magician, Priest)?</summary>
        public bool Uses2008(GameDb db) => GameDb.Classes2008.Contains(Class(db)?.BaseClass ?? ClassId);

        /// <summary>2008: todas as skills (do nível certo) que esta classe pode ler agora ou no futuro.</summary>
        public string CanRead(GameDb db, string bookId)
        {
            if (!db.BookSkill.TryGetValue(bookId ?? "", out var b) || !db.Skills.TryGetValue(b.skill, out var s)) return "não é um livro de skill";
            return CanReadLevel(db, s, b.level);
        }

        /// <summary>Regras do livro (nível n da skill s): classe, estágio, nível anterior e nível do personagem.</summary>
        public string CanReadLevel(GameDb db, SkillDef s, int level)
        {
            var cls = Class(db);
            if (s.IsGauge) return "não se aprende: use pela barra de combate";
            if (!s.AllowedFor(cls?.BaseClass ?? ClassId, cls?.Tier ?? 1))
                return s.Classes.Any(c => c[0] == (cls?.BaseClass ?? ClassId)) ? "requer a 1ª evolução" : "não é para a sua classe";
            if (!s.IsPassive && !Uses2008(db)) return "a sua classe usa as skills dos mestres";
            Skills.TryGetValue(s.Id, out int cur);
            if (level > s.MaxLevel) return "nível máximo";
            if (cur >= level) return $"já sabe {s.Name} nível {cur}";
            if (cur < level - 1) return $"leia antes o livro do nível {cur + 1}";
            int need = s.At(level).ReqLevel;
            if (Level < need) return $"requer nível {need}";
            return "";
        }

        /// <summary>Lê o livro de skill do inventário (some ao ler) e aprende o nível que ele ensina.</summary>
        public string ReadBook(GameDb db, int invIndex)
        {
            if (invIndex < 0 || invIndex >= Inventory.Count) return "item inválido";
            var id = Inventory[invIndex];
            var why = CanRead(db, id);
            if (why != "") return why;
            var b = db.BookSkill[id];
            Inventory.RemoveAt(invIndex);
            Skills[b.skill] = b.level;
            var s = db.Skills[b.skill];
            if (b.level == 1 && !s.IsPassive)
                for (int i = 0; i < 6; i++)
                    if (string.IsNullOrEmpty(Hotbar[i])) { Hotbar[i] = "skill:" + s.Id; break; }
            return "";
        }

        public string CanLearn(GameDb db, SkillDef s)
        {
            Skills.TryGetValue(s.Id, out int cur);
            if (s.Is2008)
            {
                // PROJETO: o mestre vende o livro do próximo nível e o personagem lê na hora
                var why = CanReadLevel(db, s, cur + 1);
                if (why != "") return why;
                int bp = s.At(cur + 1).Price;
                return Gold < bp ? $"o livro custa {bp} de ouro" : "";
            }
            if (cur >= s.MaxLevel) return "nível máximo";
            if (!AvailableSkills(db).Any(x => x.Id == s.Id)) return "não é para a sua classe neste estágio";
            int need = TierLevel(s.Tier) + cur * 2;
            if (Level < need) return $"requer nível {need}";
            int price = s.At(cur + 1).Price;
            if (Gold < price) return $"custa {price} de ouro";
            return "";
        }

        public string Learn(GameDb db, int skillId)
        {
            if (!db.Skills.TryGetValue(skillId, out var s)) return "skill desconhecida";
            var why = CanLearn(db, s);
            if (why != "") return why;
            Skills.TryGetValue(s.Id, out int cur);
            Gold -= s.At(cur + 1).Price;
            Skills[s.Id] = cur + 1;
            if (cur == 0 && !s.IsPassive)
                for (int i = 0; i < 6; i++)
                    if (string.IsNullOrEmpty(Hotbar[i])) { Hotbar[i] = "skill:" + s.Id; break; }
            return "";
        }

        // --------------------------------------------------------------- loja
        public string Buy(GameDb db, string itemId)
        {
            var it = db.Item(itemId);
            if (it == null) return "item inválido";
            if (Gold < it.Price) return $"Ouro insuficiente ({it.Price}).";
            if (!CanTake(db, itemId)) return "Inventário cheio.";
            Gold -= it.Price;
            Inventory.Add(itemId);
            return "";
        }

        /// <summary>
        /// ORIGINAL do Priston Tale (sinInvenTory.cpp, GetInvenItemPrice): valor "puro" = preço × d/D + (preço − preço × d/D) × 0,25,
        /// com d/D a durabilidade atual/máxima; a loja paga 1/5 dele (20% do preço com o item inteiro).
        /// </summary>
        public static float PureSellPrice(GameDb db, string itemId)
        {
            float price = db.Item(itemId)?.Price ?? 0;
            var (cur, max) = ItemRef.Durability(db, itemId);
            float f = max > 0 ? Math.Max(1, cur) / (float)max : 1f;
            return price * f + (price - price * f) * 0.25f;
        }

        public int SellPrice(GameDb db, string itemId) => (int)(PureSellPrice(db, itemId) / 5f * Rarity.PriceMult(itemId));

        public string Sell(GameDb db, int index)
        {
            if (index < 0 || index >= Inventory.Count) return "";
            Gold += SellPrice(db, Inventory[index]);
            Inventory.RemoveAt(index);
            return "";
        }

        /// <summary>
        /// Troca o conjunto de armas (arma e escudo) pelo outro. O que sai das mãos fica guardado no conjunto
        /// de fora; se o outro conjunto tiver uma peça que o personagem não pode usar, ela continua guardada.
        /// </summary>
        public string SwapWeapons(GameDb db)
        {
            var cur = new Dictionary<string, string>();
            foreach (var sl in SetSlots) if (Equip.TryGetValue(sl, out var id)) cur[sl] = id;
            var next = new Dictionary<string, string>(OtherSet);
            foreach (var kv in next)
            {
                var it = db.Item(kv.Value);
                string why = it == null ? "item desconhecido" : Formulas.CanEquip(it, Level, Attrs, Class(db)?.BaseClass ?? 0);
                if (why != "") return $"{it?.Name ?? kv.Value}: {why}";
            }
            foreach (var sl in SetSlots) Equip.Remove(sl);
            foreach (var kv in next) Equip[kv.Key] = kv.Value;
            OtherSet = cur;
            ActiveSet = ActiveSet == 1 ? 2 : 1;
            return "";
        }

        // --------------------------------------------------------------- salvar
        public Dictionary<string, object> ToJson()
        {
            return new Dictionary<string, object>
            {
                ["name"] = Name, ["gender"] = Gender, ["face"] = Face, ["hair"] = Hair, ["hair_color"] = HairColor, ["class"] = ClassId,
                ["level"] = Level, ["exp"] = Exp, ["gold"] = Gold, ["points"] = Points,
                ["attrs"] = Attrs.Select(x => (object)x).ToList(),
                ["equip"] = Equip.ToDictionary(k => k.Key, v => (object)v.Value),
                ["other_set"] = OtherSet.ToDictionary(k => k.Key, v => (object)v.Value), ["active_set"] = ActiveSet,
                ["inventory"] = Inventory.Select(x => (object)x).ToList(),
                ["skills"] = Skills.ToDictionary(k => k.Key.ToString(), v => (object)v.Value),
                ["hotbar"] = Hotbar.Select(x => (object)(x ?? "")).ToList(),
                ["map"] = MapId, ["x"] = X, ["z"] = Z, ["hp"] = Hp, ["mp"] = Mp, ["world"] = World,
                ["quests"] = new Dictionary<string, object>
                {
                    ["active"] = QuestActive.ToDictionary(k => k.Key.ToString(), v => (object)v.Value.Select(x => (object)x).ToList()),
                    ["done"] = QuestDone.OrderBy(x => x).Select(x => (object)x).ToList(),
                },
                ["craft_techs"] = CraftTechs.OrderBy(x => x).Select(x => (object)x).ToList(),
                ["advise_seen"] = AdviseSeen.OrderBy(x => x).Select(x => (object)x).ToList(),
                ["advise_off"] = AdviseOff,
                ["warp"] = WarpMarks.Select(w => (object)new Dictionary<string, object> { ["slot"] = w.Slot, ["name"] = w.Name, ["map"] = w.Map, ["x"] = w.X, ["z"] = w.Z }).ToList(),
                ["warp_slots"] = WarpSlots,
                ["memorized"] = Memorized.Select(x => (object)x).ToList(),
                ["duel"] = new List<object> { DuelWins, DuelLosses, PkPoints },
                ["exp_mult"] = ExpMult,
            };
        }

        public static Character FromJson(object o)
        {
            var c = new Character
            {
                Name = J.Str(o, "name"), Gender = J.Str(o, "gender", "woman"), Face = J.Str(o, "face"), Hair = J.Str(o, "hair"), HairColor = J.Int(o, "hair_color", 1),
                ClassId = J.Int(o, "class", 1), Level = J.Int(o, "level", 1), Exp = (long)J.Num(o, "exp"),
                Gold = (long)J.Num(o, "gold"), Points = J.Int(o, "points"), Attrs = J.Ints(o, "attrs").ToArray(),
                Inventory = J.Strs(o, "inventory"), MapId = J.Int(o, "map", 40001),
                X = (float)J.Num(o, "x"), Z = (float)J.Num(o, "z"), Hp = (float)J.Num(o, "hp", -1), Mp = (float)J.Num(o, "mp", -1),
                World = J.Int(o, "world", 2007),
            };
            var eq = J.Obj(o, "equip");
            if (eq != null) foreach (var kv in eq) c.Equip[kv.Key] = (string)kv.Value;
            var os = J.Obj(o, "other_set");
            if (os != null) foreach (var kv in os) if (kv.Value is string sv && sv != "") c.OtherSet[kv.Key] = sv;
            c.ActiveSet = J.Int(o, "active_set", 1) == 2 ? 2 : 1;
            var sk = J.Obj(o, "skills");
            if (sk != null) foreach (var kv in sk) c.Skills[int.Parse(kv.Key)] = (int)(double)kv.Value;
            var qs = J.Obj(o, "quests");
            if (qs != null)
            {
                var act = J.Obj(qs, "active");
                if (act != null) foreach (var kv in act) if (int.TryParse(kv.Key, out int qid)) c.QuestActive[qid] = J.IntsOf(kv.Value).ToArray();
                foreach (var d in J.Ints(qs, "done")) c.QuestDone.Add(d);
            }
            foreach (var t in J.Ints(o, "craft_techs")) c.CraftTechs.Add(t);
            foreach (var t in J.Ints(o, "advise_seen")) c.AdviseSeen.Add(t);
            c.AdviseOff = J.Bool(o, "advise_off");
            foreach (var w in J.Arr(o, "warp") ?? new List<object>())
                c.WarpMarks.Add(new WarpMark { Slot = J.Int(w, "slot"), Name = J.Str(w, "name"), Map = J.Int(w, "map"), X = (float)J.Num(w, "x"), Z = (float)J.Num(w, "z") });
            c.WarpSlots = Math.Max(3, Math.Min(WarpMax, J.Int(o, "warp_slots", 3)));
            c.Memorized = J.Strs(o, "memorized");
            c.ExpMult = Math.Max(0.1f, Math.Min(1000f, (float)J.Num(o, "exp_mult", 1)));
            var du = J.Ints(o, "duel");
            if (du.Count >= 3) { c.DuelWins = du[0]; c.DuelLosses = du[1]; c.PkPoints = du[2]; }
            var hb = J.Strs(o, "hotbar");
            for (int i = 0; i < Math.Min(HotbarSize, hb.Count); i++) c.Hotbar[i] = hb[i];
            return c;
        }

        /// <summary>
        /// Conserta saves de versões antigas (rosto/cabelo com id antigo, item que não existe mais,
        /// mapa inválido, atributos faltando). Devolve true se mudou algo.
        /// </summary>
        public bool Repair(GameDb db)
        {
            bool ch = false;
            if (!db.Genders.ContainsKey(Gender ?? "")) { Gender = db.Genders.ContainsKey("woman") ? "woman" : db.Genders.Keys.First(); ch = true; }
            var g = db.Genders[Gender];
            if (g.Faces.Count > 0 && !g.Faces.Contains(Face)) { Face = g.Faces[0]; ch = true; }
            if (g.Hairs.Count > 0 && !g.Hairs.Contains(Hair)) { Hair = g.Hairs[0]; ch = true; }
            if (HairColor < 1 || HairColor > 9) { HairColor = 1; ch = true; }
            if (!db.Classes.ContainsKey(ClassId)) { ClassId = db.CreatableClasses.First(); ch = true; }
            var cls = Class(db);
            if (Attrs == null || Attrs.Length < 5) { Attrs = (int[])cls.Attrs.Clone(); ch = true; }
            if (Level < 1) { Level = 1; ch = true; }
            if (World < WorldVersion || !db.Maps.ContainsKey(MapId)) { MapId = cls.StartMap; X = 0; Z = 0; World = WorldVersion; ch = true; }
            if (float.IsNaN(X) || float.IsNaN(Z) || (X == 0 && Z == 0))
            {
                X = cls.StartX + 0.5f; Z = -(cls.StartY + 0.5f); ch = true;
            }
            foreach (var k in Equip.Keys.ToList())
                if (db.Item(Equip[k]) == null) { Equip.Remove(k); ch = true; }
            int before = Inventory.Count;
            Inventory.RemoveAll(i => db.Item(i) == null);
            if (Inventory.Count != before) ch = true;
            foreach (var k in Skills.Keys.ToList())
                if (!db.Skills.ContainsKey(k)) { Skills.Remove(k); ch = true; }
            // 3.2: as classes de 2008 trocaram as skills de 2007 pelas de 2008 (o ouro gasto volta)
            if (Uses2008(db))
                foreach (var k in Skills.Keys.ToList())
                    if (!db.Skills[k].Is2008 && !Late2007(db.Skills[k], Class(db)?.BaseClass ?? ClassId, ClassTier(db)))
                    {
                        var s = db.Skills[k];
                        for (int l = 1; l <= Skills[k]; l++) Gold += s.At(l).Price;
                        Skills.Remove(k); ch = true;
                    }
            if (Memorized.RemoveAll(m => !db.Monsters.ContainsKey(m)) > 0) ch = true;
            if (WarpMarks.RemoveAll(w => !db.Maps.ContainsKey(w.Map)) > 0) ch = true;
            for (int i = 0; i < HotbarSize; i++)
                if (Hotbar[i] != null && Hotbar[i].StartsWith("skill:") && !Skills.ContainsKey(int.Parse(Hotbar[i].Substring(6)))) { Hotbar[i] = ""; ch = true; }
            return ch;
        }
    }

    /// <summary>Lugar guardado na memória de teleporte.</summary>
    public sealed class WarpMark
    {
        public int Slot, Map;
        public string Name = "";
        public float X, Z;
    }
}
