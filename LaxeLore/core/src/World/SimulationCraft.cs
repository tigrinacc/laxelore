using System;
using System.Collections.Generic;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;

namespace LaxeLore.Core.World
{
    /// <summary>Ponto de coleta no chão (planta ou lenha). Some ao ser coletado e volta depois.</summary>
    public sealed class CollectNode : Entity
    {
        public CollectDef Def;
        public CollectArea Area;
        public override string Name => Def.Name;
    }

    /// <summary>
    /// Coleta e criação (cliente 2008: tabelas Collect e Crafting).
    /// Regras que o cliente não traz (o servidor decidia) estão marcadas PROJETO.
    /// </summary>
    public sealed partial class Simulation
    {
        public const float CollectRange = 1.6f;
        /// <summary>PROJETO: o "respawn" da tabela vem em dezenas de segundos (10 = 100 s).</summary>
        public const float CollectRespawnUnit = 10f;
        readonly List<(float t, CollectArea area)> collectQueue = new List<(float, CollectArea)>();

        void SpawnCollect()
        {
            foreach (var a in Map.Collect)
            {
                if (!Db.Collects.ContainsKey(a.Collect)) continue;
                for (int i = 0; i < Math.Max(1, Math.Min(a.Count, 2)); i++) SpawnCollectNode(a);
            }
        }

        void SpawnCollectNode(CollectArea a)
        {
            var def = Db.Collects[a.Collect];
            for (int tries = 0; tries < 12; tries++)
            {
                int cx = Rng.Next(a.X1, a.X2 + 1), cy = Rng.Next(a.Y1, a.Y2 + 1);
                var n = Grid.NearestWalkable(cx, cy, 3);
                if (n.x < 0) continue;
                var c = Grid.CellCenter(n.x, n.y);
                if (Entities.Values.OfType<CollectNode>().Any(o => o.Dist(c.x, c.z) < 1.2f)) continue;
                Add(new CollectNode { Def = def, Area = a, X = c.x, Z = c.z, Radius = 0.5f, Facing = (float)(Rng.NextDouble() * Math.PI * 2) });
                return;
            }
        }

        void TickCollectRespawn(float dt)
        {
            for (int i = collectQueue.Count - 1; i >= 0; i--)
            {
                var (t, a) = collectQueue[i];
                t -= dt;
                if (t > 0) { collectQueue[i] = (t, a); continue; }
                collectQueue.RemoveAt(i);
                SpawnCollectNode(a);
            }
        }

        void StartCollect(PlayerEntity p, CollectNode n)
        {
            p.Path.Clear();
            var st = StanceOf(p);
            p.Facing = (float)Math.Atan2(n.X - p.X, n.Z - p.Z);
            p.Action = "collect";
            p.ActionT = 0;
            p.ActionLen = Math.Max(1000, n.Def.TimeMs) / 1000f;
            p.Play(st.Pickup, true, 0.6f, true);
            Emit(EvType.Collect, p.Id, n.Id, text: n.Def.Name, value: (int)(p.ActionLen * 1000));
        }

        void UpdateCollect(PlayerEntity p, float dt, bool cancel)
        {
            var n = p.Target as CollectNode;
            if (cancel || n == null || !Entities.ContainsKey(n.Id))
            {
                p.Action = "idle"; p.Target = null;
                p.Play(StanceOf(p).Idle, true);
                Emit(EvType.Collect, p.Id, value: -1, text: "Coleta interrompida.");
                return;
            }
            p.ActionT += dt;
            if (p.ActionT < p.ActionLen) return;
            p.Action = "idle"; p.Target = null;
            p.Play(StanceOf(p).Idle, true);
            var got = CollectYield(n.Def);
            var names = new List<string>();
            foreach (var id in got)
            {
                if (p.C.Give(Db, id) != "") { Emit(EvType.Message, p.Id, text: "Inventário cheio."); break; }
                names.Add(Db.Item(id)?.Name ?? id);
            }
            Emit(EvType.Collect, p.Id, value: 0);
            if (names.Count > 0)
            {
                Emit(EvType.ItemPicked, p.Id, n.Id, item: got[0]);
                Emit(EvType.Message, p.Id, text: $"Coletou {string.Join(", ", names.GroupBy(x => x).Select(g => g.Count() > 1 ? $"{g.Key} x{g.Count()}" : g.Key))}.");
                Emit(EvType.Inventory, p.Id);
                Remove(n);
                collectQueue.Add((Math.Max(1, n.Area.Respawn) * CollectRespawnUnit, n.Area));
            }
        }

        /// <summary>PROJETO: 1 a 2 unidades; planta pequena 75%, normal 20%, rara 5%.</summary>
        List<string> CollectYield(CollectDef d)
        {
            var outp = new List<string>();
            int n = Rng.NextDouble() < 0.3 ? 2 : 1;
            for (int i = 0; i < n; i++)
            {
                string id = d.Item;
                if (int.TryParse(d.Item, out int baseId) && baseId % 10 == 0 && Db.Item((baseId + 1).ToString()) != null)
                {
                    double r = Rng.NextDouble();
                    if (r < 0.05) id = (baseId + 2).ToString();
                    else if (r < 0.25) id = (baseId + 1).ToString();
                }
                outp.Add(id);
            }
            return outp;
        }

        // ------------------------------------------------------------------ criação
        /// <summary>Quantos deste item há no inventário.</summary>
        public int CountItem(string id) => Player.C.Inventory.Count(x => x == id);

        /// <summary>Motivo de não poder criar (vazio = pode).</summary>
        public string CanCraft(RecipeDef r, int times = 1)
        {
            var c = Player.C;
            if (r.IsTechnique) return "é uma técnica";
            if (r.Group == "elements" && !c.CraftTechs.Contains(80201)) return "aprenda a técnica de juntar pó em fragmento";
            if (c.Level < r.Level) return $"precisa do nível {r.Level}";
            if (c.Gold < (long)r.Gold * times) return $"precisa de {r.Gold * times} de ouro";
            foreach (var (item, count) in r.Materials)
                if (CountItem(item) < count * times) return $"falta {Db.Item(item)?.Name ?? item} ({CountItem(item)}/{count * times})";
            return "";
        }

        public string CmdCraft(int recipeId, int times = 1)
        {
            var p = Player;
            if (p == null || !Db.Recipes.TryGetValue(recipeId, out var r)) return "Receita desconhecida.";
            times = Math.Max(1, times);
            var why = CanCraft(r, times);
            if (why != "") { Emit(EvType.Message, p.Id, text: $"{r.Name}: {why}."); return why; }
            var c = p.C;
            // espaço: remove os materiais numa cópia e testa se o resultado cabe
            var backup = c.Inventory.ToList();
            foreach (var (item, count) in r.Materials)
                for (int k = 0; k < count * times; k++) c.Inventory.Remove(item);
            for (int k = 0; k < times; k++)
                if (c.Give(Db, r.Result) != "")
                {
                    c.Inventory.Clear(); c.Inventory.AddRange(backup);
                    Emit(EvType.Message, p.Id, text: "Inventário cheio.");
                    return "Inventário cheio.";
                }
            c.Gold -= (long)r.Gold * times;
            Emit(EvType.Effect, p.Id, fx: "42108210");
            Emit(EvType.Message, p.Id, text: $"Criou {r.Name}{(times > 1 ? $" x{times}" : "")}.");
            Emit(EvType.Craft, p.Id, value: r.Id);
            Emit(EvType.Inventory, p.Id); Emit(EvType.Stats, p.Id);
            return "";
        }

        /// <summary>Técnica que falta antes desta (as de decompor vêm em ordem: 40 → 80 → 100).</summary>
        public string CanLearnTech(RecipeDef r)
        {
            var c = Player.C;
            if (!r.IsTechnique) return "não é uma técnica";
            if (c.CraftTechs.Contains(r.Id)) return "já aprendida";
            if (r.Group == "decompose" && r.Id > 80101 && !c.CraftTechs.Contains(r.Id - 1)) return "aprenda antes a técnica anterior";
            if (c.Gold < r.Gold) return $"precisa de {r.Gold} de ouro";
            return "";
        }

        public string CmdLearnTech(int recipeId)
        {
            var p = Player;
            if (p == null || !Db.Recipes.TryGetValue(recipeId, out var r)) return "Técnica desconhecida.";
            var why = CanLearnTech(r);
            if (why != "") { Emit(EvType.Message, p.Id, text: $"{TechName(r)}: {why}."); return why; }
            p.C.Gold -= r.Gold;
            p.C.CraftTechs.Add(r.Id);
            Emit(EvType.Effect, p.Id, fx: "42108210");
            Emit(EvType.Message, p.Id, text: $"Aprendeu: {TechName(r)}.");
            Emit(EvType.Craft, p.Id, value: r.Id);
            Emit(EvType.Stats, p.Id);
            return "";
        }

        public static string TechName(RecipeDef r) => r.Id switch
        {
            80101 => "Decompor itens até o nível 40",
            80102 => "Decompor itens até o nível 80",
            80103 => "Decompor itens até o nível 100",
            80201 => "Juntar pó em fragmento",
            80301 => "Desfazer fragmento em pó",
            _ => r.Name,
        };

        /// <summary>Nível máximo de item que o jogador consegue decompor (0 = nenhuma técnica).</summary>
        public int DecomposeLimit() => Db.Recipes.Values.Where(r => r.Group == "decompose" && Player.C.CraftTechs.Contains(r.Id)).Select(r => r.MaxItemLevel).DefaultIfEmpty(0).Max();

        static readonly string[] Powder = { "5310001", "5310011", "5310021", "5310031" };   // terra, água, fogo, vento

        /// <summary>
        /// PROJETO: o que a decomposição devolve (o servidor decidia). Pós de dois elementos conforme o tipo
        /// (arma: fogo e terra; armadura/escudo: terra e água; robe e cajado: água e vento; acessório: vento e fogo),
        /// 2 + nível/5 no total, e chance de um fragmento (nível/100) a partir do nível 20.
        /// </summary>
        public List<string> DecomposeResult(ItemDef it, Random rng)
        {
            int a, b;
            switch (it.Slot)
            {
                case "weapon": if (it.Kind == "staff") { a = 1; b = 3; } else { a = 2; b = 0; } break;
                case "body": case "arms": case "feet": case "head":
                    if (it.Kind == "robe" || it.Kind == "glove" || it.Kind == "boots" || it.Kind == "circlet") { a = 1; b = 3; } else { a = 0; b = 1; }
                    break;
                case "shield": a = 0; b = 1; break;
                default: a = 3; b = 2; break;
            }
            var outp = new List<string>();
            int n = 2 + it.ReqLevel / 5;
            for (int i = 0; i < n; i++) outp.Add(Powder[i % 2 == 0 ? a : b]);
            if (it.ReqLevel >= 20 && rng.NextDouble() < it.ReqLevel / 100.0) outp.Add(Powder[a][..6] + "2");
            return outp;
        }

        public string CmdDecompose(int invIndex)
        {
            var p = Player;
            var c = p.C;
            if (invIndex < 0 || invIndex >= c.Inventory.Count) return "";
            var it = Db.Item(c.Inventory[invIndex]);
            if (it == null || !it.IsEquip) { Emit(EvType.Message, p.Id, text: "Só dá para decompor equipamentos."); return "não é equipamento"; }
            int lim = DecomposeLimit();
            if (lim == 0) { Emit(EvType.Message, p.Id, text: "Aprenda a técnica de decompor com o Artesão."); return "sem técnica"; }
            if (it.ReqLevel > lim) { Emit(EvType.Message, p.Id, text: $"{it.Name}: sua técnica decompõe até o nível {lim}."); return "nível alto"; }
            var got = DecomposeResult(it, Rng);
            var backup = c.Inventory.ToList();
            c.Inventory.RemoveAt(invIndex);
            foreach (var id in got)
                if (c.Give(Db, id) != "")
                {
                    c.Inventory.Clear(); c.Inventory.AddRange(backup);
                    Emit(EvType.Message, p.Id, text: "Inventário cheio.");
                    return "Inventário cheio.";
                }
            Emit(EvType.Effect, p.Id, fx: "42108210");
            Emit(EvType.Message, p.Id, text: $"Decompôs {it.Name}: {string.Join(", ", got.GroupBy(x => x).Select(g => $"{Db.Item(g.Key)?.Name} x{g.Count()}"))}.");
            Emit(EvType.Craft, p.Id, value: 80100);
            Emit(EvType.Inventory, p.Id);
            return "";
        }

        /// <summary>Fragmento → 100 pós do mesmo elemento (técnica 80301).</summary>
        public string CmdSplitFragment(int invIndex)
        {
            var p = Player;
            var c = p.C;
            if (invIndex < 0 || invIndex >= c.Inventory.Count) return "";
            var id = c.Inventory[invIndex];
            int k = Array.FindIndex(Powder, x => x[..6] + "2" == id);
            if (k < 0) { Emit(EvType.Message, p.Id, text: "Só fragmentos de elemento se desfazem em pó."); return "não é fragmento"; }
            if (!c.CraftTechs.Contains(80301)) { Emit(EvType.Message, p.Id, text: "Aprenda a técnica de desfazer fragmento com o Artesão."); return "sem técnica"; }
            var backup = c.Inventory.ToList();
            c.Inventory.RemoveAt(invIndex);
            for (int i = 0; i < 100; i++)
                if (c.Give(Db, Powder[k]) != "")
                {
                    c.Inventory.Clear(); c.Inventory.AddRange(backup);
                    Emit(EvType.Message, p.Id, text: "Inventário cheio.");
                    return "Inventário cheio.";
                }
            Emit(EvType.Message, p.Id, text: $"{Db.Item(id)?.Name} virou 100 {Db.Item(Powder[k])?.Name}.");
            Emit(EvType.Inventory, p.Id);
            return "";
        }

        // ------------------------------------------------------------------ comida (chás e sopas)
        /// <summary>Duração de um item com efeito temporário, pela descrição do cliente ("지속 효과:10분"). 0 = não tem.</summary>
        public static float FoodSeconds(ItemDef it)
        {
            if (it == null || it.Effects.Count == 0 || it.IsEquip) return 0;
            if (it.DurationS > 0) return it.DurationS;   // PROJETO: elixires e pergaminhos
            var m = System.Text.RegularExpressions.Regex.Match(it.DescKo ?? "", @"지속\s*효과\s*:\s*(\d+)\s*분");
            return m.Success ? int.Parse(m.Groups[1].Value) * 60f : 0;
        }

        bool UseFood(PlayerEntity p, int index, ItemDef it)
        {
            float sec = FoodSeconds(it);
            if (sec <= 0) return false;
            int key = -int.Parse(p.C.Inventory[index]);
            p.Buffs.RemoveAll(b => b.SkillId == key);
            var b = new Buff { SkillId = key, Left = sec, States = it.Effects.Select(e => new[] { e[0], e[1], e[2], e.Length > 3 ? e[3] : 0, (int)(sec * 1000) }).ToList() };
            p.Buffs.Add(b);
            p.C.Inventory.RemoveAt(index);
            Recalc(p);
            Emit(EvType.BuffStart, p.Id, value: key, text: it.Name, fx: "42108310");
            Emit(EvType.Message, p.Id, text: $"{it.Name}: {it.Desc} ");
            Emit(EvType.Inventory, p.Id); Emit(EvType.Stats, p.Id);
            return true;
        }
    }
}

namespace LaxeLore.Core.World
{
    using LaxeLore.Core.Rules;

    /// <summary>Refinamento (cliente 2008: Intensify). Ver <see cref="Intensify"/>.</summary>
    public sealed partial class Simulation
    {
        /// <summary>Item de inventário ou equipado: "inv:3" ou "equip:weapon".</summary>
        string RefineRef(string where)
        {
            var c = Player.C;
            if (where.StartsWith("inv:") && int.TryParse(where.Substring(4), out int i) && i >= 0 && i < c.Inventory.Count) return c.Inventory[i];
            if (where.StartsWith("equip:") && c.Equip.TryGetValue(where.Substring(6), out var e)) return e;
            return null;
        }

        void SetRefineRef(string where, string id)
        {
            var c = Player.C;
            if (where.StartsWith("inv:")) c.Inventory[int.Parse(where.Substring(4))] = id;
            else c.Equip[where.Substring(6)] = id;
        }

        /// <summary>Materiais, ouro e chance do próximo refino (null = não dá: veja o motivo).</summary>
        /// <summary>
        /// PROJETO (arte de 2008 sem item): gemas de refino, uma por tentativa (gasta mesmo se falhar).
        /// Topázio (chance): +5/+10/+15% de sucesso. Safira (protect): grau 1 o item não se desfaz, 2 perde no máximo
        /// 1 nível, 3 não perde nada. Rubi (double): 10/20/30% de subir 2 níveis no sucesso. Diamante (gold): ouro
        /// 25/50/75% mais barato.
        /// </summary>
        public static (int chance, int gold) GemEffect(ItemDef gem, int chance, int gold)
        {
            if (gem == null) return (chance, gold);
            if (gem.GemType == "chance") chance = Math.Min(100, chance + 5 * gem.GemTier);
            if (gem.GemType == "gold") gold = (int)Math.Round(gold * (1 - 0.25 * gem.GemTier));
            return (chance, gold);
        }

        public (List<(string item, int count)> mats, int gold, int chance, string why) RefineNext(string where, int type, string gem = null)
        {
            var id = RefineRef(where);
            var it = Db.Item(id);
            if (it == null) return (null, 0, 0, "escolha um item");
            var (_, lv, ty) = Intensify.Parse(id);
            if (!Intensify.TypesFor(it).Contains(type)) return (null, 0, 0, "esse refino não serve para este item");
            if (lv > 0 && ty != type) return (null, 0, 0, $"o item já está refinado em {Db.RefineTypes[ty].Name}");
            if (lv >= Intensify.MaxLevel) return (null, 0, 0, "refino no máximo");
            int next = lv + 1;
            if (!Db.RefineMats.TryGetValue($"{next}:{type}", out var mats)) return (null, 0, 0, "sem receita de refino");
            int gold = Intensify.Gold(next);
            var gd = Db.Item(gem);
            (int ch, int g2) = GemEffect(gd?.GemType != "" ? gd : null, Intensify.Chance[next], gold);
            gold = g2;
            string why = "";
            foreach (var (m, n) in mats) if (CountItem(m) < n) { why = $"falta {Db.Item(m)?.Name ?? m} ({CountItem(m)}/{n})"; break; }
            if (why == "" && Player.C.Gold < gold) why = $"precisa de {gold} de ouro";
            if (why == "" && gd != null && CountItem(gem) < 1) why = $"falta {gd.Name}";
            return (mats, gold, ch, why);
        }

        /// <summary>Tenta refinar. Sucesso: +1. Falha (PROJETO): perde os materiais e o item cai 1 nível.</summary>
        /// <summary>Resultado do último refino (para a janela de resultado): item, nível antes e depois (−1 = se desfez), tipo.</summary>
        public (string baseId, int from, int to, int type, bool ok) LastRefine;

        public string CmdIntensify(string where, int type, double? roll = null, string gem = null)
        {
            var p = Player;
            var gd = Db.Item(gem);
            if (gd != null && gd.GemType == "") { gd = null; gem = null; }
            var (mats, gold, chance, why) = RefineNext(where, type, gem);
            if (mats == null || why != "") { Emit(EvType.Message, p.Id, text: $"Refino: {why}."); return why == "" ? "não dá" : why; }
            var id = RefineRef(where);
            var (bid, lv, _) = Intensify.Parse(id);
            foreach (var (m, n) in mats) for (int k = 0; k < n; k++) p.C.Inventory.Remove(m);
            if (gd != null) p.C.Inventory.Remove(gem);
            p.C.Gold -= gold;
            where = RefineRefAfterRemoval(where, id);
            bool ok = (roll ?? Rng.NextDouble()) * 100 < chance;
            int loss = ok ? 0 : Intensify.FailLoss(lv, Rng.Next(100));
            if (gd?.GemType == "protect")
                loss = gd.GemTier >= 3 ? 0 : gd.GemTier == 2 ? Math.Min(Math.Max(loss, 0), 1) : (loss < 0 ? 2 : loss);
            int up = ok && gd?.GemType == "double" && lv + 2 <= Intensify.MaxLevel && Rng.NextDouble() < 0.1 * gd.GemTier ? 2 : 1;
            int nl = ok ? lv + up : loss < 0 ? -1 : Math.Max(0, lv - loss);
            var name = Db.Item(bid)?.Name;
            LastRefine = (bid, lv, nl, type, ok);
            if (nl < 0)
            {
                // o item se desfaz (original do Priston Tale a partir do +8)
                if (where.StartsWith("inv:")) p.C.Inventory.RemoveAt(int.Parse(where.Substring(4)));
                else p.C.Equip.Remove(where.Substring(6));
            }
            else SetRefineRef(where, Intensify.Make(id, nl, type));
            Emit(EvType.Effect, p.Id, fx: ok ? "42108210" : "42103202");
            Emit(EvType.Message, p.Id, text: ok ? $"Refino com sucesso: {name} +{nl}!"
                : nl < 0 ? $"O refino falhou e {name} se desfez!"
                : $"O refino falhou: {name} {(nl > 0 ? "+" + nl : "voltou ao normal")}.");
            Emit(EvType.Craft, p.Id, value: ok ? 1 : 0);
            Recalc(p);
            Emit(EvType.Inventory, p.Id); Emit(EvType.Stats, p.Id);
            return ok ? "" : "falhou";
        }

        /// <summary>Tirar materiais do inventário pode mudar o índice do item que está sendo refinado.</summary>
        string RefineRefAfterRemoval(string where, string id)
        {
            if (!where.StartsWith("inv:")) return where;
            int i = int.Parse(where.Substring(4));
            var inv = Player.C.Inventory;
            if (i < inv.Count && inv[i] == id) return where;
            int j = inv.IndexOf(id);
            return "inv:" + j;
        }
    }
}
