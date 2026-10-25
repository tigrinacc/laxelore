using System;
using System.Collections.Generic;
using System.Linq;

namespace LaxeLore.Core.Data
{
    /// <summary>Um passo de quest (data/quests.json, montado por tools/build_quests_2008.py).</summary>
    public sealed class QuestStep
    {
        /// <summary>kill, collect, deliver, talk, streak, gauge, use_skill, enemy, duel</summary>
        public string Type = "";
        /// <summary>kill: [monstro, qtd]; collect/deliver: [item, qtd]</summary>
        public List<int[]> Pairs = new List<int[]>();
        public int Npc;
        /// <summary>collect: item -> monstros que podem deixar cair (PROJETO).</summary>
        public Dictionary<int, List<int>> From = new Dictionary<int, List<int>>();
        public int Chance = 35;
        public int Value, Count;
    }

    public sealed class QuestDef
    {
        public int Id, Class, MinLevel, Prev, Next, Giver, End;
        public List<int> AliasClasses = new List<int>();
        public List<QuestStep> Steps = new List<QuestStep>();
        public List<int[]> Give = new List<int[]>(), Take = new List<int[]>();
        public int RewardExp, RewardGold;
        public List<int[]> RewardItems = new List<int[]>(), RewardChoice = new List<int[]>();
        public List<int> ClassItems = new List<int>();
        public bool Promote;
        public string Title = "", Objective = "", Intro = "", Reminder = "", Missing = "", Done = "";

        /// <summary>Classe base que pode fazer (0 = todas). As classes só de 2007 seguem a linha mais parecida.</summary>
        public bool ClassOk(int baseClass) => Class == 0 || Class == baseClass || AliasClasses.Contains(baseClass);

        public bool HasCounters => Steps.Any(s => s.Type == "kill" || s.Type == "streak" || s.Type == "gauge" || s.Type == "use_skill");

        /// <summary>Índice no vetor de progresso de cada alvo de "derrotar" (um contador por par).</summary>
        public int CounterCount => Steps.Sum(s => s.Type == "kill" ? s.Pairs.Count : (s.Type == "streak" || s.Type == "gauge" || s.Type == "use_skill") ? 1 : 0);

        internal static QuestDef From(object o)
        {
            var q = new QuestDef
            {
                Id = J.Int(o, "id"), Class = J.Int(o, "class"), MinLevel = J.Int(o, "min_level"), Prev = J.Int(o, "prev"),
                Next = J.Int(o, "next"), Giver = J.Int(o, "giver"), End = J.Int(o, "end"), AliasClasses = J.Ints(o, "alias_classes"),
            };
            string T(string k) => J.Str(o, k, J.Str(o, k + "_ko"));
            q.Title = T("title"); q.Objective = T("objective"); q.Intro = T("intro");
            q.Reminder = T("reminder"); q.Missing = T("missing"); q.Done = T("done");
            List<int[]> Pairs(object a)
            {
                var r = new List<int[]>();
                if (a is List<object> l) foreach (var x in l) { var p = J.IntsOf(x); if (p.Count >= 2) r.Add(new[] { p[0], p[1] }); }
                return r;
            }
            foreach (var s in J.Arr(o, "steps") ?? new List<object>())
            {
                var st = new QuestStep { Type = J.Str(s, "type"), Npc = J.Int(s, "npc"), Chance = J.Int(s, "chance", 35), Value = J.Int(s, "value"), Count = J.Int(s, "count") };
                var d = s as Dictionary<string, object>;
                if (d != null && d.TryGetValue("targets", out var t)) st.Pairs = Pairs(t);
                if (d != null && d.TryGetValue("items", out var it)) st.Pairs = Pairs(it);
                var from = J.Obj(s, "from");
                if (from != null)
                    foreach (var kv in from)
                        if (int.TryParse(kv.Key, out int item)) st.From[item] = J.IntsOf(kv.Value);
                q.Steps.Add(st);
            }
            var dd = (Dictionary<string, object>)o;
            if (dd.TryGetValue("give", out var g)) q.Give = Pairs(g);
            if (dd.TryGetValue("take", out var tk)) q.Take = Pairs(tk);
            var rw = J.Obj(o, "reward");
            if (rw != null)
            {
                q.RewardExp = J.Int(rw, "exp"); q.RewardGold = J.Int(rw, "gold");
                if (rw.TryGetValue("items", out var ri)) q.RewardItems = Pairs(ri);
                if (rw.TryGetValue("choice", out var rc)) q.RewardChoice = Pairs(rc);
                q.ClassItems = J.Ints(rw, "class_items");
                q.Promote = J.Bool(rw, "promote");
            }
            return q;
        }
    }
}
