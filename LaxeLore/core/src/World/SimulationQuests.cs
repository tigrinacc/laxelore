using System;
using System.Collections.Generic;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;

namespace LaxeLore.Core.World
{
    /// <summary>
    /// Quests do cliente de 2008 (data/quests.json). ORIGINAL: quem dá, textos, passos, quantidades e recompensas.
    /// PROJETO (o servidor não existe): de quais monstros caem os itens de "juntar" e a chance (35%), a sequência de
    /// abates (até 10 s entre um e outro), e os passos de multijogador (inimigo registrado, duelo), que contam como feitos.
    /// </summary>
    public sealed partial class Simulation
    {
        public const float StreakWindow = 10f;
        int streak;
        float streakT;

        public enum QuestState { Unavailable, Available, Active, Ready, Done }

        public QuestState StateOf(int qid)
        {
            var c = Player?.C;
            if (c == null || !Db.Quests.TryGetValue(qid, out var q)) return QuestState.Unavailable;
            if (c.QuestDone.Contains(qid)) return QuestState.Done;
            if (c.QuestActive.ContainsKey(qid)) return QuestComplete(q) ? QuestState.Ready : QuestState.Active;
            return QuestAvailable(q) ? QuestState.Available : QuestState.Unavailable;
        }

        bool QuestAvailable(QuestDef q)
        {
            var c = Player.C;
            int baseClass = c.Class(Db)?.BaseClass ?? c.ClassId;
            if (!q.ClassOk(baseClass)) return false;
            if (q.MinLevel > 0 && c.Level < q.MinLevel) return false;
            if (q.Prev != 0 && Db.Quests.ContainsKey(q.Prev) && !c.QuestDone.Contains(q.Prev)) return false;
            // o exame de evolução é só para quem ainda está no 1º estágio
            if (q.Promote && (c.Class(Db)?.Tier ?? 1) > 1) return false;
            return true;
        }

        /// <summary>Quests que o NPC tem para o jogador: novas, para entregar e em andamento.</summary>
        public List<(QuestDef q, QuestState st)> QuestsAt(int npcDefId)
        {
            var r = new List<(QuestDef, QuestState)>();
            if (Player == null) return r;
            foreach (var q in Db.Quests.Values.OrderBy(q => q.Id))
            {
                var st = StateOf(q.Id);
                if (st == QuestState.Available && q.Giver == npcDefId) r.Add((q, st));
                else if (st == QuestState.Ready && q.End == npcDefId) r.Add((q, st));
                else if (st == QuestState.Active && (q.Giver == npcDefId || q.End == npcDefId)) r.Add((q, st));
            }
            return r;
        }

        int Counter(QuestDef q, int index) => Player.C.QuestActive.TryGetValue(q.Id, out var v) && index < v.Length ? v[index] : 0;

        int Have(string item) => Player.C.Inventory.Count(x => x == item);

        public bool QuestComplete(QuestDef q)
        {
            int ci = 0;
            foreach (var s in q.Steps)
            {
                switch (s.Type)
                {
                    case "kill":
                        foreach (var pr in s.Pairs) { if (Counter(q, ci) < pr[1]) return false; ci++; }
                        break;
                    case "collect":
                    case "deliver":
                        foreach (var pr in s.Pairs) if (Have(pr[0].ToString()) < pr[1]) return false;
                        break;
                    case "streak": case "use_skill": case "gauge":
                        if (Counter(q, ci) < Math.Max(1, s.Count)) return false;
                        ci++;
                        break;
                }
            }
            return true;
        }

        /// <summary>Linhas de progresso para o diário e o rastreador ("Espantalho 3/5").</summary>
        public List<string> QuestProgress(QuestDef q)
        {
            var r = new List<string>();
            int ci = 0;
            foreach (var s in q.Steps)
            {
                switch (s.Type)
                {
                    case "kill":
                        foreach (var pr in s.Pairs)
                        {
                            string n = Db.Monsters.TryGetValue(pr[0].ToString(), out var md) ? md.Name : $"monstro {pr[0]}";
                            r.Add($"{n}: {Math.Min(pr[1], Counter(q, ci))}/{pr[1]}");
                            ci++;
                        }
                        break;
                    case "collect":
                        foreach (var pr in s.Pairs)
                        {
                            // de onde vem: os monstros (nomes sem repetir) ou o ponto de coleta
                            string from = s.From.TryGetValue(pr[0], out var ms) && ms.Count > 0
                                ? " (" + string.Join(", ", ms.Select(x => Db.Monsters.TryGetValue(x.ToString(), out var md) ? md.Name : null).Where(x => x != null).Distinct().Take(3)) + ")"
                                : " (ponto de coleta)";
                            r.Add($"{Db.Item(pr[0].ToString())?.Name ?? "item"}: {Math.Min(pr[1], Have(pr[0].ToString()))}/{pr[1]}{from}");
                        }
                        break;
                    case "deliver":
                        if (q.Steps.Any(x => x.Type == "collect")) break;
                        foreach (var pr in s.Pairs)
                            r.Add($"Levar {Db.Item(pr[0].ToString())?.Name ?? "item"} a {NpcName(s.Npc)}{(Have(pr[0].ToString()) >= pr[1] ? "" : " (perdido: desista e pegue de novo)")}");
                        break;
                    case "talk": r.Add($"Falar com {NpcName(s.Npc)}"); break;
                    case "streak": r.Add($"Sequência de {s.Count} abates: {Math.Min(s.Count, Counter(q, ci))}/{s.Count}"); ci++; break;
                    case "gauge": r.Add($"Barra de combate no estágio {s.Count}: {Math.Min(s.Count, Counter(q, ci))}/{s.Count}"); ci++; break;
                    case "use_skill": r.Add($"Usar uma skill: {Math.Min(1, Counter(q, ci))}/1"); ci++; break;
                    case "enemy": r.Add("Registrar um inimigo (sem multijogador: já conta)"); break;
                    case "duel": r.Add("Desafiar para duelo (sem multijogador: já conta)"); break;
                }
            }
            if (QuestComplete(q)) r.Add($"Pronto: volte a {NpcName(q.End)}");
            return r;
        }

        public string NpcName(int npcDefId) => Db.Npcs.TryGetValue(npcDefId, out var n) ? n.Name : "?";

        /// <summary>Mapa onde fica um NPC (para o diário dizer onde ir).</summary>
        public int NpcMap(int npcDefId)
        {
            foreach (var m in Db.Maps.Values.Where(m => !m.GmOnly))
                if (m.Npcs.Any(p => p.Npc == npcDefId)) return m.Id;
            return 0;
        }

        bool NearNpc(int npcDefId) => Entities.Values.OfType<NpcEntity>().Any(n => n.Def.Id == npcDefId && Player.Dist(n) < TalkRange + 4f);

        public string CmdQuestAccept(int qid)
        {
            var c = Player.C;
            if (!Db.Quests.TryGetValue(qid, out var q)) return "Quest desconhecida.";
            if (StateOf(qid) != QuestState.Available) return "Esta quest não está disponível.";
            if (!NearNpc(q.Giver)) return $"Fale com {NpcName(q.Giver)}.";
            int need = q.Give.Count;
            if (c.SlotsUsed(Db) + need > Character.InventorySize) return "Inventário cheio.";
            c.QuestActive[qid] = new int[q.CounterCount];
            foreach (var g in q.Give) for (int k = 0; k < g[1]; k++) c.Give(Db, g[0].ToString());
            Emit(EvType.Message, Player.Id, text: $"Quest aceita: {q.Title}");
            Emit(EvType.Quest, Player.Id, value: qid);
            if (q.Give.Count > 0) Emit(EvType.Inventory, Player.Id);
            return "";
        }

        public string CmdQuestAbandon(int qid)
        {
            var c = Player.C;
            if (!c.QuestActive.Remove(qid)) return "";
            if (Db.Quests.TryGetValue(qid, out var q))
                foreach (var g in q.Give) for (int k = 0; k < g[1]; k++) c.Inventory.Remove(g[0].ToString());
            Emit(EvType.Message, Player.Id, text: $"Desistiu da quest {q?.Title}.");
            Emit(EvType.Quest, Player.Id, value: qid);
            Emit(EvType.Inventory, Player.Id);
            return "";
        }

        /// <summary>Entrega a quest no NPC final. <paramref name="choice"/> = índice da recompensa à escolha.</summary>
        public string CmdQuestComplete(int qid, int choice = 0)
        {
            var c = Player.C;
            if (!Db.Quests.TryGetValue(qid, out var q)) return "Quest desconhecida.";
            if (StateOf(qid) != QuestState.Ready) return "Ainda falta terminar a quest.";
            if (!NearNpc(q.End)) return $"Entregue a {NpcName(q.End)}.";
            // itens que saem: os juntados/entregues e os da lista "take"
            var remove = new Dictionary<string, int>();
            void Add(string id, int n) { remove[id] = Math.Max(remove.TryGetValue(id, out var x) ? x : 0, n); }
            foreach (var s in q.Steps.Where(s => s.Type == "collect" || s.Type == "deliver"))
                foreach (var pr in s.Pairs) Add(pr[0].ToString(), pr[1]);
            foreach (var t in q.Take) Add(t[0].ToString(), t[1]);
            var gain = new List<string>();
            foreach (var it in q.RewardItems) for (int k = 0; k < Math.Max(1, it[1]); k++) gain.Add(it[0].ToString());
            if (q.RewardChoice.Count > 0)
            {
                var ch = q.RewardChoice[Math.Max(0, Math.Min(q.RewardChoice.Count - 1, choice))];
                for (int k = 0; k < Math.Max(1, ch[1]); k++) gain.Add(ch[0].ToString());
            }
            if (q.ClassItems.Count > 0)
            {
                int baseClass = c.Class(Db)?.BaseClass ?? c.ClassId;
                var pick = q.ClassItems.Select(i => Db.Item(i.ToString())).Where(i => i != null)
                    .FirstOrDefault(i => Formulas.CanEquip(i, 999, new[] { 999, 999, 999, 999, 999 }, baseClass) == "") ?? Db.Item(q.ClassItems[0].ToString());
                if (pick != null) gain.Add(pick.Id);
            }
            foreach (var kv in remove) for (int k = 0; k < kv.Value; k++) c.Inventory.Remove(kv.Key);
            int free = Character.InventorySize - c.SlotsUsed(Db);
            if (gain.Count > 0 && free < gain.Select(g => g).Distinct().Count())
            {
                // devolve o que saiu: não dá para receber a recompensa
                foreach (var kv in remove) for (int k = 0; k < kv.Value; k++) c.Inventory.Add(kv.Key);
                return "Inventário cheio: abra espaço para a recompensa.";
            }
            foreach (var g in gain) c.Give(Db, g);
            c.QuestActive.Remove(qid);
            c.QuestDone.Add(qid);
            c.Gold += q.RewardGold;
            var parts = new List<string>();
            if (q.RewardExp > 0) parts.Add($"+{q.RewardExp} EXP");
            if (q.RewardGold > 0) parts.Add($"+{q.RewardGold} ouro");
            foreach (var g in gain.GroupBy(x => x)) parts.Add($"{Db.Item(g.Key)?.Name}{(g.Count() > 1 ? $" ×{g.Count()}" : "")}");
            Emit(EvType.Message, Player.Id, text: $"Quest concluída: {q.Title}{(parts.Count > 0 ? " (" + string.Join(", ", parts) + ")" : "")}");
            int ups = c.AddExp(Db, q.RewardExp);
            if (ups > 0)
            {
                Recalc(Player);
                Player.Hp = Player.Sheet.MaxHp; Player.Mp = Player.Sheet.MaxMp;
                Emit(EvType.LevelUp, Player.Id, value: c.Level, fx: "42108210");
                Emit(EvType.Message, Player.Id, text: $"Subiu para o nível {c.Level}!");
            }
            if (q.Promote && c.NextClass(Db) != null)
            {
                // o exame é a evolução: dispensa o mestre (o nível já foi exigido para pegar a quest)
                CmdPromote(true);
            }
            Emit(EvType.Quest, Player.Id, value: qid);
            Emit(EvType.Inventory, Player.Id);
            Emit(EvType.Stats, Player.Id);
            return "";
        }

        /// <summary>Conversa com um NPC: termina passos de "falar com" que acabam nele.</summary>
        void QuestTalk(NpcEntity npc)
        {
            // nada a fazer: "falar com" fica pronto assim que aceito; a entrega acontece no NPC final.
        }

        void QuestKill(PlayerEntity p, MonsterEntity m)
        {
            var c = p.C;
            if (c.QuestActive.Count == 0) { StreakKill(p); return; }
            bool inv = false;
            foreach (var kv in c.QuestActive.ToList())
            {
                if (!Db.Quests.TryGetValue(kv.Key, out var q)) continue;
                int ci = 0;
                bool was = QuestComplete(q);
                foreach (var s in q.Steps)
                {
                    if (s.Type == "kill")
                    {
                        foreach (var pr in s.Pairs)
                        {
                            if (Same(pr[0], m.Def) && kv.Value.Length > ci && kv.Value[ci] < pr[1])
                            {
                                kv.Value[ci]++;
                                Emit(EvType.Message, p.Id, text: $"{q.Title}: {m.Def.Name} {kv.Value[ci]}/{pr[1]}");
                            }
                            ci++;
                        }
                    }
                    else if (s.Type == "collect")
                    {
                        foreach (var pr in s.Pairs)
                        {
                            var id = pr[0].ToString();
                            if (!s.From.TryGetValue(pr[0], out var mons) || !mons.Any(x => Same(x, m.Def))) continue;
                            int have = Have(id);
                            if (have >= pr[1] || Rng.Next(100) >= s.Chance) continue;
                            if (c.Give(Db, id) != "") { Emit(EvType.Message, p.Id, text: "Inventário cheio: o item de quest se perdeu."); continue; }
                            inv = true;
                            Emit(EvType.Message, p.Id, text: $"{q.Title}: {Db.Item(id)?.Name} {have + 1}/{pr[1]}");
                        }
                    }
                    else if (s.Type == "streak" || s.Type == "gauge" || s.Type == "use_skill") ci++;
                }
                if (!was && QuestComplete(q)) Emit(EvType.Message, p.Id, text: $"{q.Title}: pronto! Volte a {NpcName(q.End)}.");
                Emit(EvType.Quest, p.Id, value: q.Id);
            }
            StreakKill(p);
            if (inv) Emit(EvType.Inventory, p.Id);
        }

        /// <summary>Monstro da tarefa: o id exato ou outro com o mesmo modelo e nome (a tabela repete monstros por nível).</summary>
        bool Same(int wanted, MonsterDef d)
        {
            if (d.Id == wanted.ToString()) return true;
            return Db.Monsters.TryGetValue(wanted.ToString(), out var w) && w.Name == d.Name;
        }

        void StreakKill(PlayerEntity p)
        {
            streak = streakT > 0 ? streak + 1 : 1;
            streakT = StreakWindow;
            if (streak >= 2) Emit(EvType.Message, p.Id, text: $"Sequência: {streak} abates");
            Bump("streak", streak);
        }

        /// <summary>Avança os passos especiais (sequência de abates, barra de combate, usar skill).</summary>
        public void Bump(string type, int value)
        {
            var c = Player?.C;
            if (c == null) return;
            foreach (var kv in c.QuestActive.ToList())
            {
                if (!Db.Quests.TryGetValue(kv.Key, out var q)) continue;
                int ci = 0;
                foreach (var s in q.Steps)
                {
                    if (s.Type == "kill") { ci += s.Pairs.Count; continue; }
                    if (s.Type != "streak" && s.Type != "gauge" && s.Type != "use_skill") continue;
                    if (s.Type == type && kv.Value.Length > ci)
                    {
                        int before = kv.Value[ci];
                        kv.Value[ci] = Math.Max(kv.Value[ci], type == "use_skill" ? 1 : value);
                        if (kv.Value[ci] != before) Emit(EvType.Quest, Player.Id, value: q.Id);
                    }
                    ci++;
                }
            }
        }

        void TickQuests(float dt)
        {
            if (streakT > 0) { streakT -= dt; if (streakT <= 0) streak = 0; }
        }

        public int Streak => streak;
        public float StreakLeft => Math.Max(0, streakT);
    }
}
