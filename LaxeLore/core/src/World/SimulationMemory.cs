using System;
using System.Collections.Generic;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;

namespace LaxeLore.Core.World
{
    /// <summary>
    /// Sistemas de 2008 que o cliente tinha só pela metade (janelas e mensagens prontas, sem servidor):
    ///
    /// · Memória de teleporte (INTER_WARP_MEMORY_WINDOW): guarda o lugar onde está num dos espaços (3 abertos, até 9
    ///   com o Pergaminho de Expansão da Memória) e volta para ele gastando uma Viagem da Memória.
    /// · Memorizar monstro: Orbe da Memória com um monstro como alvo (nível até o seu; chefe precisa do Orbe da Memória
    ///   Superior). Até 20 monstros, na aba de transformação da janela de skills (INTER_DISGUISE_*).
    /// · Transformação (변신): vira o monstro memorizado gastando um Pergaminho de Transformação. Transformado não usa
    ///   as próprias skills. PROJETO: dura 10 minutos e os monstros iguais não atacam quem está disfarçado de um deles.
    /// · Pet Control (skill 10130, "a implementar" no cliente). PROJETO: chama um monstro memorizado como mascote, que
    ///   segue e luta junto até ser dispensado; nível do monstro até 10 × nível da skill, força 50% + 10% por nível.
    /// · Basic Combination (skill 10129, "a implementar" no cliente). PROJETO: junta itens iguais num melhor
    ///   (data/combination.json): fragmentos viram orbe, poções pequenas viram médias, etc. Cada receita pede um nível.
    /// </summary>
    public sealed partial class Simulation
    {
        public const string ItemWarpGo = "5141000", ItemWarpExpand = "5141006", ItemMemOrb = "5161002", ItemMemOrbHigh = "5161018",
                            ItemDisguise = "5123004";
        public const int SkillCombination = 10129, SkillPetControl = 10130;
        public const float DisguiseSeconds = 600f;

        /// <summary>Monstro em que o jogador está transformado (null = normal) e o tempo que falta.</summary>
        public MonsterDef Disguise;
        public float DisguiseT;

        // ================================================================ memória de teleporte
        public string CmdWarpSave(int slot)
        {
            var p = Player; var c = p?.C;
            if (c == null || p.Dead) return "";
            if (slot < 0 || slot >= c.WarpSlots) return Fail(p, "Esse espaço da memória ainda está fechado.");
            if (Map.HighZone && Map.Port == null) return Fail(p, "Este lugar não pode ser guardado na memória.");
            c.WarpMarks.RemoveAll(w => w.Slot == slot);
            var name = $"{Map.Name} ({Math.Round(p.X)}, {Math.Round(-p.Z)})";
            c.WarpMarks.Add(new WarpMark { Slot = slot, Name = name, Map = Map.Id, X = p.X, Z = p.Z });
            Emit(EvType.Message, p.Id, text: $"{name} - guardado na memória.");
            Emit(EvType.Inventory, p.Id);
            return "";
        }

        public string CmdWarpDelete(int slot)
        {
            var c = Player?.C;
            if (c == null) return "";
            c.WarpMarks.RemoveAll(w => w.Slot == slot);
            Emit(EvType.Inventory, Player.Id);
            return "";
        }

        public string CmdWarpGo(int slot)
        {
            var p = Player; var c = p?.C;
            if (c == null || p.Dead) return "";
            if (p.Action == "attack" || p.Action == "skill") return Fail(p, "Termine o ataque antes de usar a memória.");
            var w = c.WarpMarks.FirstOrDefault(x => x.Slot == slot);
            if (w == null) return Fail(p, "Não há lugar guardado nesse espaço.");
            int idx = c.Inventory.IndexOf(ItemWarpGo);
            if (idx < 0) return Fail(p, "Você não tem Viagem da Memória (vende no Mercador de Variedades).");
            if (!Db.Maps.TryGetValue(w.Map, out var dest)) return Fail(p, "Lugar indisponível.");
            if (dest.HighZone && CanEnterZone(dest) is var why && why != "") return Fail(p, why);
            c.Inventory.RemoveAt(idx);
            Emit(EvType.Effect, p.Id, fx: "42108210");
            Emit(EvType.Message, p.Id, text: $"{w.Name} - indo para o lugar da memória.");
            Emit(EvType.Inventory, p.Id);
            if (dest.Id == Map.Id) { Teleport(p, w.X, w.Z); return ""; }
            c.MapId = dest.Id; c.X = w.X; c.Z = w.Z; c.Hp = p.Hp; c.Mp = p.Mp;
            Emit(EvType.Travel, p.Id, value: dest.Id);
            return "";
        }

        string UseWarpExpand(PlayerEntity p, int index)
        {
            var c = p.C;
            if (c.WarpSlots >= Character.WarpMax) return Fail(p, "A memória já está no máximo.");
            c.Inventory.RemoveAt(index);
            c.WarpSlots++;
            Emit(EvType.Effect, p.Id, fx: "42108210");
            Emit(EvType.Message, p.Id, text: $"A memória foi expandida: {c.WarpSlots} lugares.");
            Emit(EvType.Inventory, p.Id);
            return "";
        }

        // ================================================================ memorizar monstro
        string UseMemoryOrb(PlayerEntity p, int index, bool high)
        {
            var c = p.C;
            if (!(p.Target is MonsterEntity m) || m.Owner != null) return Fail(p, "Escolha um monstro (clique nele) antes de usar o orbe.");
            if (m.Dist(p) > 12) return Fail(p, "O monstro está longe demais.");
            var def = Db.Monsters.TryGetValue(m.Def.BaseId != "" ? m.Def.BaseId : m.Def.Id, out var bd) ? bd : m.Def;
            if (def.IsDummy) return Fail(p, "Não dá para memorizar esse monstro.");
            if (def.Level > c.Level) return Fail(p, "O nível do monstro é alto demais para memorizar.");
            if (def.IsBoss && !high) return Fail(p, "Chefes precisam do Orbe da Memória Superior.");
            if (c.Memorized.Contains(def.Id)) return Fail(p, "Esse monstro já está memorizado.");
            if (c.Memorized.Count >= Character.MemorizedMax) return Fail(p, "Não cabe mais nenhum monstro na memória.");
            c.Inventory.RemoveAt(index);
            c.Memorized.Add(def.Id);
            Emit(EvType.Effect, m.Id, fx: "42108210");
            Emit(EvType.Message, p.Id, text: $"{def.Name} foi memorizado (janela de skills, aba Transformação).");
            Emit(EvType.Inventory, p.Id);
            return "";
        }

        public string CmdForget(string monsterId)
        {
            var c = Player?.C;
            if (c == null || !c.Memorized.Remove(monsterId)) return "";
            Emit(EvType.Message, Player.Id, text: $"A memória de \"{Db.Monsters[monsterId].Name}\" foi apagada.");
            Emit(EvType.Inventory, Player.Id);
            return "";
        }

        // ================================================================ transformação
        public string CmdDisguise(string monsterId)
        {
            var p = Player; var c = p?.C;
            if (c == null || p.Dead) return "";
            if (!c.Memorized.Contains(monsterId) || !Db.Monsters.TryGetValue(monsterId, out var def)) return Fail(p, "Não há monstro para se transformar.");
            int idx = c.Inventory.IndexOf(ItemDisguise);
            if (idx < 0) return Fail(p, "Você não tem Pergaminho de Transformação.");
            c.Inventory.RemoveAt(idx);
            Disguise = def; DisguiseT = DisguiseSeconds; c.DisguiseId = def.Id; c.DisguiseLeft = DisguiseT;
            Emit(EvType.Effect, p.Id, fx: "42108210");
            Emit(EvType.Message, p.Id, text: $"Transformou-se em \"{def.Name}\". Monstros iguais não atacam você (10 min).");
            Emit(EvType.Inventory, p.Id); Emit(EvType.Stats, p.Id);
            return "";
        }

        public string CmdUndisguise(string why = null)
        {
            var p = Player;
            if (p == null || Disguise == null) return "";
            Disguise = null; DisguiseT = 0; p.C.DisguiseId = ""; p.C.DisguiseLeft = 0;
            Emit(EvType.Effect, p.Id, fx: "42108210");
            Emit(EvType.Message, p.Id, text: why ?? "A transformação acabou.");
            Emit(EvType.Stats, p.Id);
            return "";
        }

        /// <summary>O monstro não enxerga como inimigo quem está transformado num monstro igual (mesmo modelo).</summary>
        bool DisguisedAs(PlayerEntity p, MonsterEntity m) => p == Player && Disguise != null && m.Def.Model == Disguise.Model && m.Aggro != p;

        void TickDisguise(float dt)
        {
            if (Disguise == null) return;
            DisguiseT -= dt;
            if (Player != null) Player.C.DisguiseLeft = DisguiseT;
            if (DisguiseT <= 0 || Player == null || Player.Dead) CmdUndisguise();
        }

        // ================================================================ mascote (Pet Control)
        public MonsterEntity Pet => Entities.Values.OfType<MonsterEntity>().FirstOrDefault(m => m.Owner == Player && m.IsPet);

        public string CmdCallPet(string monsterId, bool quiet = false)
        {
            var p = Player; var c = p?.C;
            if (c == null || p.Dead) return "";
            int lv = c.Skills.TryGetValue(SkillPetControl, out var l) ? l : 0;
            if (lv <= 0) return Fail(p, "Aprenda a skill Pet Control para ter um mascote.");
            if (!c.Memorized.Contains(monsterId) || !Db.Monsters.TryGetValue(monsterId, out var def)) return Fail(p, "Memorize o monstro antes.");
            if (def.IsBoss) return Fail(p, "Chefes não viram mascote.");
            if (def.Level > lv * 10) return Fail(p, $"Pet Control nível {lv} só controla monstros até o nível {lv * 10}.");
            foreach (var old in Entities.Values.OfType<MonsterEntity>().Where(x => x.Owner == p).ToList()) Remove(old);
            var m = new MonsterEntity { Def = def, Owner = p, SummonLeft = float.MaxValue, IsPet = true };
            var eq = new Dictionary<string, string>();
            foreach (var kv in def.Equip) if (Db.Items.ContainsKey(kv.Value)) eq[kv.Key] = kv.Value;
            m.Sheet = Formulas.MakeMonster(Db, def, eq);
            float k = 0.5f + 0.1f * lv;
            m.Sheet.MaxHp *= k; m.Sheet.DmgMin *= k; m.Sheet.DmgMax *= k;
            m.Radius = Math.Max(0.4f, Math.Min(2.5f, 0.6f * def.Scale));
            m.X = p.X + 1.2f; m.Z = p.Z + 1.2f;
            if (!Grid.Walkable(m.X, m.Z)) { m.X = p.X; m.Z = p.Z; }
            m.Y = Grid.HeightAt(m.X, m.Z);
            m.Hp = m.Sheet.MaxHp; m.State = "follow"; m.Facing = p.Facing; m.HomeX = m.X; m.HomeZ = m.Z;
            Add(m);
            m.Play(Role(m, "idle"), true, 1, true);
            Emit(EvType.Effect, m.Id, fx: "42108210");
            c.PetId = def.Id;
            if (!quiet) Emit(EvType.Message, p.Id, text: $"{def.Name} agora é o seu mascote.");
            return "";
        }

        public string CmdDismissPet()
        {
            var pet = Pet;
            if (pet == null) return "";
            Emit(EvType.Effect, pet.Id, fx: "42108210");
            Remove(pet);
            Player.C.PetId = "";
            Emit(EvType.Message, Player.Id, text: "O mascote foi dispensado.");
            return "";
        }

        // ================================================================ combinação (Basic Combination)
        /// <summary>Receitas que o nível atual da skill permite e se dá para fazer agora (itens na mochila).</summary>
        public IEnumerable<(CombineDef r, bool can)> Combinations()
        {
            var c = Player?.C;
            int lv = c != null && c.Skills.TryGetValue(SkillCombination, out var l) ? l : 0;
            foreach (var r in Db.Combinations)
                yield return (r, lv >= r.Level && c.Inventory.Count(x => x == r.In) >= r.Count);
        }

        public string CmdCombine(int index)
        {
            var p = Player; var c = p?.C;
            if (c == null || index < 0 || index >= Db.Combinations.Count) return "";
            var r = Db.Combinations[index];
            int lv = c.Skills.TryGetValue(SkillCombination, out var l) ? l : 0;
            if (lv < r.Level) return Fail(p, $"Precisa de Basic Combination nível {r.Level}.");
            if (c.Inventory.Count(x => x == r.In) < r.Count) return Fail(p, $"Precisa de {r.Count} × {Db.Item(r.In)?.Name}.");
            for (int i = 0; i < r.Count; i++) c.Inventory.Remove(r.In);
            c.Inventory.Add(r.Out);
            Emit(EvType.Effect, p.Id, fx: "42108210");
            Emit(EvType.Message, p.Id, text: $"Combinou {r.Count} × {Db.Item(r.In)?.Name} em {Db.Item(r.Out)?.Name}.");
            Emit(EvType.Inventory, p.Id);
            return "";
        }

        string Fail(PlayerEntity p, string text)
        {
            Emit(EvType.Message, p.Id, text: text);
            return text;
        }
    }
}
