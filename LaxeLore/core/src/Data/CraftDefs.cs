using System.Collections.Generic;
using System.Linq;

namespace LaxeLore.Core.Data
{
    /// <summary>Tipo de ponto de coleta (tabela Collect do cliente 2008 → data/collect.json): planta ou lenha.</summary>
    public sealed class CollectDef
    {
        public int Id, Level;
        public string Name = "", Model = "", Item = "";
        /// <summary>Tempo para coletar (ms). No original, a barra INTER_COLLECT_GAGE_WINDOW enche nesse tempo.</summary>
        public int TimeMs = 6000;
    }

    /// <summary>Área de pontos de coleta num mapa (world.json → maps.*.collect).</summary>
    public sealed class CollectArea
    {
        public int Collect, X1, Y1, X2, Y2, Count, Respawn;
    }

    /// <summary>
    /// Receita da tabela Crafting (data/crafting.json, tools/build_craft_2008.py).
    /// group: decompose (técnica de decompor até um nível), elements (juntar pó em fragmento e o contrário),
    /// materials (pós → tecidos, couros, metais), equipment (armas, armaduras, acessórios), cooking (chás, sopas, orbe).
    /// </summary>
    public sealed class RecipeDef
    {
        public int Id, Gold, Level, MaxItemLevel;
        public string Group = "", Result = "", Name = "", DescKo = "";
        public List<(string item, int count)> Materials = new List<(string, int)>();
        /// <summary>Técnica (id de receita 801xx/80201/80301) que se compra no Artesão, não um item criado.</summary>
        public bool IsTechnique => Group == "decompose" || (Group == "elements" && Result == "");

        public static RecipeDef From(object o)
        {
            var r = new RecipeDef
            {
                Id = J.Int(o, "id"), Group = J.Str(o, "group"), Result = J.Str(o, "result"), Name = J.Str(o, "name"),
                Gold = J.Int(o, "gold"), Level = J.Int(o, "level"), MaxItemLevel = J.Int(o, "max_item_level"), DescKo = J.Str(o, "desc_ko"),
            };
            foreach (var m in J.Arr(o, "materials") ?? new List<object>())
            {
                var a = (List<object>)m;
                r.Materials.Add(((string)a[0], (int)(double)a[1]));
            }
            return r;
        }
    }

    public sealed partial class GameDb
    {
        public Dictionary<int, CollectDef> Collects = new Dictionary<int, CollectDef>();
        public Dictionary<int, RecipeDef> Recipes = new Dictionary<int, RecipeDef>();
        /// <summary>Refinamento (data/intensify.json): tipos, materiais por "nível:tipo" e conjuntos.</summary>
        public Dictionary<int, LaxeLore.Core.Rules.RefineType> RefineTypes = new Dictionary<int, LaxeLore.Core.Rules.RefineType>();
        public Dictionary<string, List<(string item, int count)>> RefineMats = new Dictionary<string, List<(string, int)>>();
        public List<LaxeLore.Core.Rules.ItemSet> ItemSets = new List<LaxeLore.Core.Rules.ItemSet>();

        void LoadCraft(IFileSource fs)
        {
            if (fs.Exists("data/collect.json"))
                foreach (var kv in (Dictionary<string, object>)Json.Parse(fs.ReadText("data/collect.json")))
                {
                    if (!int.TryParse(kv.Key, out int id)) continue;
                    var o = kv.Value;
                    Collects[id] = new CollectDef
                    {
                        Id = id, Name = J.Str(o, "name"), Model = J.Str(o, "model"), Level = J.Int(o, "level"),
                        TimeMs = J.Int(o, "time_ms", 6000), Item = J.Str(o, "item"),
                    };
                }
            if (fs.Exists("data/crafting.json") && J.Obj(Json.Parse(fs.ReadText("data/crafting.json")), "recipes") is Dictionary<string, object> rs)
                foreach (var kv in rs) { var r = RecipeDef.From(kv.Value); Recipes[r.Id] = r; }
            if (fs.Exists("data/intensify.json"))
            {
                var root = Json.Parse(fs.ReadText("data/intensify.json"));
                foreach (var kv in J.Obj(root, "types") ?? new Dictionary<string, object>())
                {
                    var t = new LaxeLore.Core.Rules.RefineType { Id = int.Parse(kv.Key), Name = J.Str(kv.Value, "name"), Target = J.Str(kv.Value, "target"), Code = J.Int(kv.Value, "code") };
                    foreach (var v in J.Obj(kv.Value, "values") ?? new Dictionary<string, object>())
                    {
                        var a = J.IntsOf(v.Value);
                        if (a.Count >= 2) t.Values[int.Parse(v.Key)] = (a[0], a[1]);
                    }
                    RefineTypes[t.Id] = t;
                }
                foreach (var kv in J.Obj(root, "materials") ?? new Dictionary<string, object>())
                    RefineMats[kv.Key] = ((List<object>)kv.Value).Select(x => { var l = (List<object>)x; return ((string)l[0], (int)(double)l[1]); }).ToList();
                foreach (var so in J.Arr(root, "sets") ?? new List<object>())
                {
                    var set = new LaxeLore.Core.Rules.ItemSet { Id = J.Int(so, "id"), Name = J.Str(so, "name", J.Str(so, "name_ko")), Items = J.Strs(so, "items") };
                    foreach (var b in J.Arr(so, "bonus") ?? new List<object>()) set.Bonus.Add((J.Int(b, "pieces"), J.Int(b, "code"), J.Int(b, "value")));
                    ItemSets.Add(set);
                }
            }
        }

        /// <summary>Receitas de uma categoria da janela de criação, na ordem do id.</summary>
        public List<RecipeDef> RecipesOf(string group) => Recipes.Values.Where(r => r.Group == group).OrderBy(r => r.Id).ToList();
    }
}
