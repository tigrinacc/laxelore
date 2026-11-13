using System;
using System.Collections.Generic;
using System.Linq;

namespace LaxeLore.Core.Data
{
    /// <summary>Quem fornece o texto dos arquivos (Godot: FileAccess; Unity: Resources/StreamingAssets; servidor: File).</summary>
    public interface IFileSource
    {
        bool Exists(string relPath);
        string ReadText(string relPath);
        byte[] ReadBytes(string relPath);
    }

    public sealed class ItemDef
    {
        public string Id, Name, Kind, Slot, Model, Bone, Icon, Ground, PartCode;
        public int Weight, Price, Durability, Speed, Range, AtkMin, AtkMax, Defense, Block, Bonus;
        public int ReqLevel, ReqStr, Tier, AttackType, Stance;
        /// <summary>ITEM_S: taxa de acerto, ataque mágico, carga extra (cinto), absorção, evasão, HP/MP extra.</summary>
        public int AttackRating, Magic, Carry, Absorb, Avoid, AddHp, AddMp;
        /// <summary>Bônus especial: tipo 1 acerto, 2 velocidade de movimento, 4 crítico (%).</summary>
        public int BonusType, BonusValue;
        /// <summary>Resistências (terra, água, fogo, vento) — anéis.</summary>
        public int[] Resist = new int[4];
        /// <summary>Exigência do original (EquipLimitType/Value). Ainda não é aplicada: veja docs.</summary>
        public int LimitType, LimitValue;
        public float Hp, Mp;
        public bool TwoHanded;
        /// <summary>Cliente 2008 (ITEM_N): atributos extras (Força, Vitalidade, Agilidade, Inteligência, Espírito),
        /// crítico %, dano % e defesa % das opções, velocidade de movimento %, regeneração, mapa da pedra de viagem.</summary>
        public int[] AttrBonus = new int[5];
        public int Crit, DamagePct, DefensePct, MoveSpeed, HpRegen, MpRegen, TeleportMap, Stack = 1;
        /// <summary>Classes base que podem vestir (vazio = todas). PROJETO: linhas de armadura pesada/leve/robe.</summary>
        public List<int> Classes = new List<int>();
        /// <summary>Atributos como vêm do ITEM_N: [código StateEffect, 1 = opção em %, valor, 2º valor].</summary>
        public List<int[]> Effects = new List<int[]>();
        public string NameKo = "", DescKo = "", Desc = "";
        /// <summary>PROJETO (nível alto): cor do modelo e do brilho dos itens novos acima do nível 40.</summary>
        public float[] Tint;
        /// <summary>PROJETO (arte de 2008 sem item): duração do efeito de consumível (elixires, pergaminhos), em segundos.</summary>
        public int DurationS;
        /// <summary>PROJETO: cristal de invocação (monstro aliado por um tempo; "random" = um da lista).</summary>
        public string SummonMonster = "";
        public List<string> SummonPool = new List<string>();
        public int SummonSeconds;
        /// <summary>PROJETO: gema de refino (chance, protect, double, gold) e grau 1..3.</summary>
        public string GemType = "";
        public int GemTier;
        /// <summary>PROJETO: drop raro próprio (faixa de nível do monstro e chance por monstro morto).</summary>
        public int DropMin, DropMax;
        public float DropChance;
        public bool IsPotion => Slot == "potion";
        public bool IsEquip => Slot != "" && Slot != "potion";
    }

    public sealed class ClassDef
    {
        public int Id, PointsPerLevel, StartMap;
        public string Name, Tribe;
        public int[] Attrs;
        public int StartX, StartY;
        public List<string> StartItems = new List<string>();
        public int BaseClass => Id <= 8 ? Id : ((Id - 1) % 8) + 1;   // 9..40 são promoções de 1..8
        public int Tier => (Id - 1) / 8 + 1;
        /// <summary>Próxima evolução (mesma classe base, um estágio acima): 1→9→17→25→33.</summary>
        public int NextId => Id + 8;

        /// <summary>
        /// ORIGINAL (tabela Promotion do cliente 2008): níveis 20, 40, 60 e 80 para os estágios 2 a 5.
        /// A 1ª evolução é por quest com o mestre de skills da classe em Mioden (NPCs 41211..41218).
        /// </summary>
        public static int PromoteLevel(int tier) => tier <= 1 ? 1 : (tier - 1) * 20;
    }

    /// <summary>Receita de combinação: Count × In viram 1 Out (skill Basic Combination no nível Level).</summary>
    public sealed class CombineDef
    {
        public string In = "", Out = "";
        public int Count = 3, Level = 1;
    }

    public sealed class MonsterDef
    {
        public string Id, Name, Model;
        /// <summary>Espantalho de treino (10001/10002, 허수아비): não deixa item.</summary>
        public bool IsDummy => Id == "10001" || Id == "10002";
        /// <summary>Chefe: id de 5 dígitos começando com 2 (tabela Monster de 2008) ou a cópia de elite (22xxxx).</summary>
        public bool IsBoss => Id != null && ((Id.Length == 5 && Id[0] == '2') || (Id.Length == 6 && Id.StartsWith("22")));
        public int Level, Job;
        public float Scale = 1, Ground;
        public int[] Attrs;
        public Dictionary<string, string> Equip = new Dictionary<string, string>();
        public Dictionary<string, string> Roles = new Dictionary<string, string>();
        public Dictionary<string, float> Lengths = new Dictionary<string, float>();
        /// <summary>Falas (tabela Speech): situação (0 parado, 1 apanhando, 2 atacando, 3 morrendo) → falas em coreano e chance.</summary>
        public Dictionary<int, (List<string> lines, int chance)> Speech = new Dictionary<int, (List<string>, int)>();
        /// <summary>PROJETO (nível alto): versão de elite de outro monstro (id do original), cor do modelo.</summary>
        public string BaseId = "";
        public bool Elite;
        public float[] Tint;
        /// <summary>PROJETO (elites): multiplicadores do dano e da vida.</summary>
        public float DmgMult = 1, HpMult = 1;
    }

    public sealed class SkillLevel
    {
        public int Price, Mp, Extra, Cooldown, Duration, Value, Value2;
        /// <summary>Os 6 blocos de efeito do Skill_S (valor, 2º valor): a linha i da descrição usa o bloco i.</summary>
        public List<int[]> Effects = new List<int[]>();
        /// <summary>2008: (código StateEffect, 0 fixo / 1 %, valor, 2º valor, duração ms).</summary>
        public List<int[]> States = new List<int[]>();
        public int ReqLevel;
        public string Book = "";
    }

    public sealed class SkillAnim
    {
        public string Anim, FxCast, FxHit;
        public int Frames;
        public List<int> HitFrames = new List<int>();
        public float Length => Frames > 0 ? Frames / 30f : 1.2f;
    }

    public sealed class SkillDef
    {
        public int Id, ClassId, Tier, WeaponFlags, TypeRaw;
        public string Name, Type, Icon, Fx;
        /// <summary>Textos do Skill_SubInfo (traduzidos): descrição e linhas de efeito com %d.</summary>
        public string Desc = "";
        public List<string> Lines = new List<string>();
        public bool Magic;
        public List<SkillLevel> Levels = new List<SkillLevel>();
        public List<SkillAnim> Anims = new List<SkillAnim>();   // [1 mão, 2 mãos, duas armas]
        public bool IsPassive => Type == "passive";
        // ---- skills do cliente 2008 (ids 10000 + SkillBase): aprendidas por livro, efeitos StateEffect
        public int Era, BaseId, WeaponMask = 8191;
        /// <summary>Classes que usam: (classe base, estágio mínimo). 2008: bits 0-7 = classe, 8-15 = depois da 1ª evolução.</summary>
        public List<int[]> Classes = new List<int[]>();
        public string Target = "enemy";
        public float Area;
        /// <summary>PROJETO: avança até o alvo durante a animação (metros; 0 = parado). Ex.: Curse do Blade Runner.</summary>
        public float Dash;
        public bool Is2008 => Era == 2008;
        public bool IsGauge => Type == "gauge";
        public bool AllowedFor(int baseClass, int tier) => Classes.Any(c => c[0] == baseClass && tier >= c[1]);
        public int MaxLevel => Levels.Count;
        public SkillLevel At(int level) => Levels[Math.Max(0, Math.Min(Levels.Count - 1, level - 1))];
    }

    public sealed class NpcDef
    {
        public int Id, Icon, SkillClass;
        public string Name, Title, Role, Model;
        public float Ground;
        public List<string> Shop = new List<string>();
        public List<string> SpeechKo = new List<string>();
        public List<string> Animations = new List<string>();
    }

    public sealed class NpcPlacement
    {
        public int Npc, CellX, CellY;
        public float Angle;
        /// <summary>Patrulha (cliente 2008, .MON): células por onde o NPC anda, ida e volta.</summary>
        public List<int[]> Path;
    }

    public sealed class PortDef
    {
        public int Id, Npc, Map, ArrivalX, ArrivalY;
        public List<int> Destinations = new List<int>();
    }

    public sealed class SpawnDef
    {
        public string MonsterId;
        public int Count, Respawn;
        public float X1, X2, Z1, Z2;
    }

    public sealed class MapDef
    {
        public int Id;
        public string Folder, Name;
        /// <summary>Música do mapa (tabela Map do cliente 2008, BGM/<id>.mp3).</summary>
        public int Bgm;
        /// <summary>Mapa sem entrada no jogo (só os comandos de GM levam até ele).</summary>
        public bool GmOnly;
        /// <summary>Célula de entrada para o /ir do GM nos mapas sem porto (null = centro da grade).</summary>
        public int[] Entry;
        /// <summary>PROJETO: zona de nível alto (entrada pelo Guardião dos Abismos) e o nível para entrar.</summary>
        public bool HighZone;
        public int MinLevel;
        public List<NpcPlacement> Npcs = new List<NpcPlacement>();
        public PortDef Port;
        public List<SpawnDef> Spawns = new List<SpawnDef>();
        /// <summary>Áreas de pontos de coleta (plantas e lenha), cliente 2008.</summary>
        public List<CollectArea> Collect = new List<CollectArea>();
        public object Env;          // conteúdo de <mapa>_env.json (luz, névoa, céu)
        /// <summary>Imagem do minimapa original (vazio = não tem) e a área do mundo que ela cobre, em metros:
        /// x0, y0, x1, y1, com y = linha da grade (o topo da imagem é y1).</summary>
        public string MinimapImage = "";
        public float[] MinimapBounds;

        /// <summary>Posição do mundo (x, z do Godot/núcleo) → coordenada 0..1 na imagem do minimapa.</summary>
        public (float u, float v) MinimapUV(float x, float z)
        {
            var b = MinimapBounds;
            if (b == null) return (0.5f, 0.5f);
            float row = -z;
            return ((x - b[0]) / (b[2] - b[0]), (b[3] - row) / (b[3] - b[1]));
        }

        /// <summary>Inverso: 0..1 na imagem → posição (x, z) no mundo.</summary>
        public (float x, float z) MinimapWorld(float u, float v)
        {
            var b = MinimapBounds;
            if (b == null) return (0, 0);
            return (b[0] + u * (b[2] - b[0]), -(b[3] - v * (b[3] - b[1])));
        }
    }

    public sealed class GenderDef
    {
        public string Key, Model, PartPrefix;
        public List<string> Faces = new List<string>(), Hairs = new List<string>();
        public Dictionary<string, string> Body = new Dictionary<string, string>();
        public string PartFor(string partCode) => PartPrefix + partCode;
    }

    public sealed class Stance
    {
        public string Idle, Walk, Run, Hit, Die, Pickup;
    }

    public sealed class AttackSet
    {
        public List<string> Main = new List<string>(), Sub = new List<string>();
        public string Combo, Critical;
    }

    /// <summary>Todas as tabelas do jogo, lidas dos JSON gerados pelo LaxeLore_Toolkit.</summary>
    public sealed partial class GameDb
    {
        public Dictionary<string, ItemDef> Items = new Dictionary<string, ItemDef>();
        public Dictionary<int, ClassDef> Classes = new Dictionary<int, ClassDef>();
        public Dictionary<string, MonsterDef> Monsters = new Dictionary<string, MonsterDef>();
        public Dictionary<int, SkillDef> Skills = new Dictionary<int, SkillDef>();
        public Dictionary<int, NpcDef> Npcs = new Dictionary<int, NpcDef>();
        public Dictionary<int, MapDef> Maps = new Dictionary<int, MapDef>();
        public Dictionary<int, PortDef> Ports = new Dictionary<int, PortDef>();
        /// <summary>PROJETO: zonas de nível alto em ordem (world.json "high_zones").</summary>
        public List<MapDef> HighZones = new List<MapDef>();
        public Dictionary<string, GenderDef> Genders = new Dictionary<string, GenderDef>();
        public List<int> CreatableClasses = new List<int>();
        public Dictionary<int, Stance> Stances = new Dictionary<int, Stance>();
        public Dictionary<int, AttackSet> Attacks = new Dictionary<int, AttackSet>();
        public Dictionary<string, Dictionary<string, float>> AnimLengths = new Dictionary<string, Dictionary<string, float>>();
        public List<long> ExpToNext = new List<long>();
        public Dictionary<int, (int exp, int gold)> MonsterReward = new Dictionary<int, (int, int)>();
        public Dictionary<string, string> Texts = new Dictionary<string, string>();
        public List<string> EffectIds = new List<string>();
        public Dictionary<int, QuestDef> Quests = new Dictionary<int, QuestDef>();

        public static GameDb Load(IFileSource fs)
        {
            var db = new GameDb();
            db.LoadItems(Json.Parse(fs.ReadText("data/items.json")));
            if (fs.Exists("data/boss_jewels.json")) db.LoadBossJewels(Json.Parse(fs.ReadText("data/boss_jewels.json")));
            if (fs.Exists("data/skill_tree_ui.json"))
                foreach (var kv in (Dictionary<string, object>)Json.Parse(fs.ReadText("data/skill_tree_ui.json")))
                {
                    if (!int.TryParse(kv.Key, out int cls)) continue;
                    List<(int, int)> L(string k) => (J.Arr(kv.Value, k) ?? new List<object>()).Select(x => { var a = J.IntsOf(x); return (a[0], a[1]); }).ToList();
                    db.SkillTree[cls] = (L("passive"), L("active"));
                }
            if (fs.Exists("data/combination.json"))
                foreach (var o in J.Arr(Json.Parse(fs.ReadText("data/combination.json")), "recipes") ?? new List<object>())
                    db.Combinations.Add(new CombineDef { In = J.Str(o, "in"), Count = J.Int(o, "count", 3), Out = J.Str(o, "out"), Level = J.Int(o, "level", 1) });
            if (fs.Exists("data/stat_names.json"))
                foreach (var kv in (Dictionary<string, object>)Json.Parse(fs.ReadText("data/stat_names.json")))
                    if (int.TryParse(kv.Key, out int code)) db.StatNames[code] = (string)kv.Value;
            if (fs.Exists("data/state_texts.json"))
                foreach (var kv in (Dictionary<string, object>)Json.Parse(fs.ReadText("data/state_texts.json")))
                    if (int.TryParse(kv.Key, out int code)) db.StateTexts[code] = (string)kv.Value;
            db.LoadClasses(Json.Parse(fs.ReadText("data/classes.json")), Json.Parse(fs.ReadText("data/creation.json")));
            db.LoadMonsters(Json.Parse(fs.ReadText("data/monsters.json")));
            db.LoadSkills(Json.Parse(fs.ReadText("data/skills.json")));
            db.LoadNpcs(Json.Parse(fs.ReadText("data/npcs.json")));
            db.LoadWorld(Json.Parse(fs.ReadText("data/world.json")), fs);
            db.LoadAnims(Json.Parse(fs.ReadText("data/pc_animations.json")));
            db.LoadExp(Json.Parse(fs.ReadText("data/experience.json")));
            if (fs.Exists("data/texts_pt.json"))
                foreach (var kv in (Dictionary<string, object>)Json.Parse(fs.ReadText("data/texts_pt.json")))
                    if (kv.Value is string s) db.Texts[kv.Key] = s;
            if (fs.Exists("data/quests.json") && J.Obj(Json.Parse(fs.ReadText("data/quests.json")), "quests") is Dictionary<string, object> qs)
                foreach (var kv in qs) { var q = QuestDef.From(kv.Value); db.Quests[q.Id] = q; }
            db.LoadCraft(fs);
            // PROJETO: ouro no chão (monte de moedas). Não é item de inventário: pegar soma no ouro do personagem.
            db.Items[GoldId] = new ItemDef { Id = GoldId, Name = "Ouro", Kind = "gold", Slot = "", Model = "", Bone = "", Icon = "", Ground = "", PartCode = "" };
            db.FixZeroDurationBuffs();
            db.FixUnnamedVariants();
            if (fs.Exists("data/buff_groups.json"))
                foreach (var g in J.Arr(Json.Parse(fs.ReadText("data/buff_groups.json")), "groups") ?? new List<object>())
                {
                    var ids = J.Ints(g, "skills").ToList();
                    foreach (var id in ids) db.BuffGroups[id] = (J.Str(g, "name"), ids);
                }
            if (fs.Exists("data/balance.json")) db.LoadBalance(Json.Parse(fs.ReadText("data/balance.json")));
            if (fs.Exists("data/speech.json"))
                foreach (var kv in (Dictionary<string, object>)Json.Parse(fs.ReadText("data/speech.json")))
                    if (db.Monsters.TryGetValue(kv.Key, out var md) && kv.Value is Dictionary<string, object> groups)
                        foreach (var g in groups)
                            if (int.TryParse(g.Key, out int sit)) md.Speech[sit] = (J.Strs(g.Value, "lines_ko"), J.Int(g.Value, "chance"));
            foreach (var md in db.Monsters.Values)
                if (md.BaseId != "" && md.Speech.Count == 0 && db.Monsters.TryGetValue(md.BaseId, out var bm)) md.Speech = bm.Speech;
            if (fs.Exists("data/effects.json"))
                db.EffectIds = ((Dictionary<string, object>)Json.Parse(fs.ReadText("data/effects.json"))).Keys.ToList();
            return db;
        }

        // ---------------------------------------------------------------- balanceamento (data/balance.json, PROJETO)
        /// <summary>Multiplicador do dano em monstros por classe base.</summary>
        public Dictionary<int, float> ClassDamage = new Dictionary<int, float>();
        /// <summary>Pontos (nível, taxa) da taxa de EXP de monstros, interpolados.</summary>
        public List<(int level, float rate)> ExpRatePoints = new List<(int, float)>();

        void LoadBalance(object root)
        {
            var cd = J.Obj(root, "class_damage");
            if (cd != null) foreach (var kv in cd) if (int.TryParse(kv.Key, out int c)) ClassDamage[c] = (float)System.Convert.ToDouble(kv.Value);
            foreach (var pt in J.Arr(root, "exp_rate") ?? new List<object>())
                if (pt is List<object> a && a.Count == 2) ExpRatePoints.Add(((int)System.Convert.ToDouble(a[0]), (float)System.Convert.ToDouble(a[1])));
            ExpRatePoints.Sort((x, y) => x.level.CompareTo(y.level));
            float cdMult = (float)J.Num(root, "cooldown_mult", 1), buffMult = (float)J.Num(root, "buff_duration_mult", 1);
            if (cdMult != 1 || buffMult != 1) ScaleSkills(cdMult, buffMult);
            LaxeLore.Core.Rules.Formulas.F.DualClawSpeedPct = (float)J.Num(root, "dual_claw_speed_pct", LaxeLore.Core.Rules.Formulas.F.DualClawSpeedPct);
            float bossHp = (float)J.Num(root, "boss_hp_mult", 1), bossDmg = (float)J.Num(root, "boss_dmg_mult", 1);
            foreach (var m in Monsters.Values)
                if (m.IsBoss) { m.HpMult *= bossHp; m.DmgMult *= bossDmg; }
        }

        /// <summary>PROJETO: recarga de todas as skills e duração dos buffs (2007 e 2008) multiplicadas pelo balance.json.</summary>
        void ScaleSkills(float cdMult, float buffMult)
        {
            foreach (var s in Skills.Values)
            {
                if (s.IsPassive) continue;
                string n = (s.Name ?? "").ToLowerInvariant();
                bool buff2007 = (s.Type == "self_buff" || s.Type == "target") && !(n.Contains("heal") || n.Contains("recovery") || n.Contains("life"));
                bool buff2008 = s.Type == "buff";
                foreach (var L in s.Levels)
                {
                    if (L.Cooldown > 0) L.Cooldown = System.Math.Max(1, (int)System.Math.Round(L.Cooldown * cdMult));
                    if ((buff2007 || buff2008) && L.Duration > 0) L.Duration = (int)System.Math.Round(L.Duration * buffMult);
                    if (buff2008) foreach (var e in L.States) if (e.Length > 4 && e[4] > 0) e[4] = (int)System.Math.Round(e[4] * buffMult);
                }
            }
        }

        /// <summary>PROJETO: grupo de fortalecimentos que não acumulam (data/buff_groups.json): skill → (nome, ids do grupo).</summary>
        public Dictionary<int, (string name, List<int> skills)> BuffGroups = new Dictionary<int, (string, List<int>)>();

        /// <summary>Outros fortalecimentos que não acumulam com esta skill (só os que existem).</summary>
        public List<SkillDef> BuffConflicts(SkillDef s) =>
            BuffGroups.TryGetValue(s.Id, out var g) ? g.skills.Where(i => i != s.Id && Skills.ContainsKey(i)).Select(i => Skills[i]).ToList() : new List<SkillDef>();

        /// <summary>Skills de 2007 que só têm efeito (sem fortalecimento de verdade): não ganham duração.</summary>
        static readonly HashSet<int> UtilityBuffs = new HashSet<int> { 522, 544, 813, 823, 832, 851, 531 };

        /// <summary>
        /// PROJETO: o cliente de 2008 traz 228 itens de "variante" sem nome, nível nem preço (nome técnico do ITEM_N, como
        /// Sword1_5_04 → "Espada 5-4", Armor_03_02, Robe_02_01, Ring_4_02, Amulet_10_03), cada um com ícone e modelo
        /// próprios. Eles viram a progressão dos níveis altos (40–100), que antes só tinha cópias tingidas das peças do
        /// nível ~38: a variante k de uma linha (k = 1..N, pelos 2 últimos dígitos do id) ocupa, em ordem, os degraus de
        /// nível alto da mesma linha (o id da peça normal com outros 2 dígitos finais, nível ≥ 40) e copia dele nível,
        /// força, preço e status, com um pequeno bônus pela aparência (de Elite / Real / Imperial). Sem degraus altos na
        /// linha, a variante fica no nível da peça base com uma qualidade a mais. Os "Amuleto 9..12" da linha normal
        /// (sem nível) viram colares antigos entre os níveis 48 e 63.
        /// </summary>
        void FixUnnamedVariants()
        {
            var tech = new System.Text.RegularExpressions.Regex(@"^[A-Za-z]+\d*_\d+_\d+$");
            string[] titles = { "", "de Elite", "Real", "Imperial", "Imperial" };
            int n = 0;
            foreach (var id in new[] { "3130009", "3130010", "3130011", "3130012" })
            {
                n++;
                if (!Items.TryGetValue(id, out var a) || a.ReqLevel > 0) continue;
                a.Name = "Colar Antigo " + new[] { "I", "II", "III", "IV" }[n - 1];
                a.ReqLevel = 43 + 5 * n; a.Price = 40000 + 2600 * n;
            }
            var variants = Items.Values.Where(it => it.ReqLevel <= 0 && it.Price <= 0 && tech.IsMatch(it.NameKo ?? "") && it.Id.Length >= 7).ToList();
            // tamanho de cada família de variantes (mesmo id sem os 2 dígitos finais)
            var famMax = variants.GroupBy(v => v.Id.Substring(0, v.Id.Length - 2)).ToDictionary(g => g.Key, g => g.Max(v => int.TryParse(v.Id.Substring(v.Id.Length - 2), out var k) ? k : 1));
            foreach (var it in variants)
            {
                ItemDef baseIt = null, prev = null; int step = 0;
                foreach (int pos in new[] { 4, 3 })
                {
                    int d = it.Id[pos] - '0';
                    for (int k = d - 1; k >= 0 && baseIt == null; k--)
                    {
                        var cand = it.Id.Substring(0, pos) + k + it.Id.Substring(pos + 1);
                        if (Items.TryGetValue(cand, out var b) && !tech.IsMatch(b.NameKo ?? "") && b.ReqLevel > 0)
                        {
                            baseIt = b;
                            if (k > 0) Items.TryGetValue(it.Id.Substring(0, pos) + (k - 1) + it.Id.Substring(pos + 1), out prev);
                        }
                    }
                    if (baseIt != null) { step = it.Id[pos] - '0'; break; }
                }
                if (baseIt == null) continue;
                string title = titles[Math.Clamp(step, 0, titles.Length - 1)];
                // degraus de nível alto da mesma linha
                string pre = baseIt.Id.Substring(0, baseIt.Id.Length - 2);
                var highs = Items.Values.Where(h => h.Id.Length == baseIt.Id.Length && h.Id.StartsWith(pre) && h.ReqLevel >= 40 && !tech.IsMatch(h.NameKo ?? ""))
                                        .OrderBy(h => h.ReqLevel).ThenBy(h => h.Id).ToList();
                int kv = int.TryParse(it.Id.Substring(it.Id.Length - 2), out var kk) ? Math.Max(1, kk) : 1;
                int kMax = Math.Max(1, famMax.GetValueOrDefault(it.Id.Substring(0, it.Id.Length - 2), kv));
                var src = baseIt;
                float bonus;
                if (highs.Count > 0)
                {
                    int hi = kMax <= 1 ? highs.Count - 1 : (int)Math.Round((kv - 1) * (highs.Count - 1) / (float)(kMax - 1));
                    src = highs[Math.Clamp(hi, 0, highs.Count - 1)];
                    bonus = 1.04f + 0.02f * step;     // a variante é a versão especial do degrau
                    it.Name = src.Name + " " + title;
                }
                else
                {
                    bonus = 1.18f;
                    if (prev != null && prev.AtkMax > 0 && baseIt.AtkMax > 0) bonus = Math.Clamp((float)baseIt.AtkMax / prev.AtkMax, 1.05f, 1.4f);
                    if (it.Slot != "weapon" && it.Slot != "shield") bonus = 1f + 0.06f * step;
                    it.Name = baseIt.Name + " " + title;
                }
                it.ReqLevel = src.ReqLevel; it.ReqStr = src.ReqStr;
                it.Price = (int)(src.Price * (1.25f + 0.25f * step));
                it.Durability = Math.Max(it.Durability, src.Durability);
                it.Classes = new List<int>(src.Classes);
                it.LimitType = src.LimitType; it.LimitValue = src.LimitValue;
                it.Tint = null;   // tem modelo próprio
                if (string.IsNullOrEmpty(it.Desc)) it.Desc = src.Desc;
                int Up(int x) => x > 0 ? Math.Max(x + 1, (int)Math.Round(x * bonus)) : x;
                if (it.Slot == "ring" || it.Slot == "amulet")
                {
                    it.Effects = src.Effects.Select(e => { var c = (int[])e.Clone(); if (highs.Count > 0 && c.Length >= 3 && step >= 2) c[2] = Up(c[2]); return c; }).ToList();
                    it.Resist = (int[])src.Resist.Clone();
                    it.AddHp = src.AddHp; it.AddMp = src.AddMp;
                    continue;
                }
                it.AtkMin = Up(src.AtkMin); it.AtkMax = Up(src.AtkMax);
                it.Defense = it.Slot == "weapon" ? src.Defense : Up(Math.Max(src.Defense, 1));
                it.Magic = Up(src.Magic); it.AttackRating = Up(src.AttackRating);
                it.Block = src.Block > 0 ? src.Block + 1 : 0;
                it.Absorb = src.Absorb; it.Avoid = src.Avoid;
                if (it.Slot == "weapon") { it.Speed = src.Speed; it.Range = src.Range; }
                it.Effects = src.Effects.Select(e =>
                {
                    var c = (int[])e.Clone();
                    if ((c[0] == 13120 || c[0] == 13130) && c.Length >= 4) { c[2] = it.AtkMin; c[3] = it.AtkMax; }
                    else if (c[0] == 10060 && c.Length >= 3 && c[1] == 0) c[2] = it.Defense;
                    else if (c.Length >= 3 && c[2] > 0) c[2] = Up(c[2]);
                    return c;
                }).ToList();
            }
        }

        /// <summary>
        /// PROJETO: fortalecimentos de 2007 que vieram com duração 0 na tabela (Guard Form, Striking, Bless, Jihad, as canções
        /// do Ranger...) não faziam nada nem apareciam nos buffs: ganham 60 s (antes do multiplicador do balance.json).
        /// </summary>
        void FixZeroDurationBuffs()
        {
            foreach (var s in Skills.Values)
            {
                if (s.Is2008 || UtilityBuffs.Contains(s.Id) || !(s.Type == "self_buff" || s.Type == "target")) continue;
                string n = (s.Name ?? "").ToLowerInvariant();
                if (n.Contains("heal") || n.Contains("recovery") || n.Contains("cure")) continue;
                foreach (var L in s.Levels) if (L.Duration <= 0) L.Duration = 60;
            }
        }

        public float ClassDamageMult(int baseClass) => ClassDamage.TryGetValue(baseClass, out var m) ? m : 1f;

        /// <summary>Taxa de EXP de monstros para um personagem desse nível (1 sem balance.json).</summary>
        public float ExpRate(int level)
        {
            var p = ExpRatePoints;
            if (p.Count == 0) return 1f;
            if (level <= p[0].level) return p[0].rate;
            for (int i = 1; i < p.Count; i++)
                if (level <= p[i].level)
                {
                    float t = (level - p[i - 1].level) / (float)System.Math.Max(1, p[i].level - p[i - 1].level);
                    return p[i - 1].rate + (p[i].rate - p[i - 1].rate) * t;
                }
            return p[p.Count - 1].rate;
        }

        public string Text(string key, string fallback = "") => Texts.TryGetValue(key, out var s) ? s : fallback;

        /// <summary>Nomes dos códigos de atributo (StateEffect do cliente 2008), para os tooltips.</summary>
        public Dictionary<int, string> StatNames = new Dictionary<int, string>();
        /// <summary>Id do monte de ouro no chão (PROJETO).</summary>
        public const string GoldId = "gold";
        /// <summary>Textos dos efeitos de skill de 2008 ({v}, {v1}, {v2}, {d}).</summary>
        public Dictionary<int, string> StateTexts = new Dictionary<int, string>();
        /// <summary>Livro de skill (item) -> (skill, nível que ensina).</summary>
        public Dictionary<string, (int skill, int level)> BookSkill = new Dictionary<string, (int, int)>();
        /// <summary>Classes base que, no cliente de 2008, usam as skills de 2008 (as outras ficam com as de 2007).</summary>
        public static readonly HashSet<int> Classes2008 = new HashSet<int> { 1, 3, 4, 7, 8 };

        /// <summary>Árvore de skills de 2008 (data/skill_tree_ui.json): classe base → caixas (0..19, id) das abas passiva e ativa.</summary>
        public Dictionary<int, (List<(int slot, int skill)> passive, List<(int slot, int skill)> active)> SkillTree = new Dictionary<int, (List<(int, int)>, List<(int, int)>)>();

        /// <summary>Drops raros só de um monstro (joias dos chefes): id do monstro → (item, chance 0..1).</summary>
        public Dictionary<string, List<(string item, double chance)>> RareDrops = new Dictionary<string, List<(string, double)>>();
        List<object> pendingSets;

        /// <summary>PROJETO: anéis e colares dos chefes (data/boss_jewels.json): itens, drops e bônus de conjunto.</summary>
        void LoadBossJewels(object root)
        {
            var items = J.Obj(root, "items");
            if (items != null) LoadItems(items);
            foreach (var kv in J.Obj(root, "drops") ?? new Dictionary<string, object>())
                RareDrops[kv.Key] = ((List<object>)kv.Value).Select(x => { var l = (List<object>)x; return ((string)l[0], System.Convert.ToDouble(l[1])); }).ToList();
            pendingSets = J.Arr(root, "sets");
        }

        /// <summary>PROJETO: itens com drop raro próprio (gemas, cristais, elixires, pergaminhos).</summary>
        public List<ItemDef> ExtraDrops = new List<ItemDef>();
        /// <summary>PROJETO: receitas da skill Basic Combination (data/combination.json).</summary>
        public List<CombineDef> Combinations = new List<CombineDef>();

        void LoadItems(object root)
        {
            foreach (var kv in (Dictionary<string, object>)root)
            {
                var o = kv.Value;
                Items[kv.Key] = new ItemDef
                {
                    Id = kv.Key, Name = J.Str(o, "name"), Kind = J.Str(o, "kind"), Slot = J.Str(o, "slot"),
                    Model = J.Str(o, "model"), Bone = J.Str(o, "bone"), Icon = J.Str(o, "icon"),
                    Ground = J.Str(o, "ground"), PartCode = J.Str(o, "part_code"),
                    Weight = J.Int(o, "weight"), Price = J.Int(o, "price"), Durability = J.Int(o, "durability"),
                    Speed = J.Int(o, "speed"), Range = J.Int(o, "range"), AtkMin = J.Int(o, "atk_min"),
                    AtkMax = J.Int(o, "atk_max"), Defense = J.Int(o, "defense"), Block = J.Int(o, "block"),
                    Bonus = J.Int(o, "bonus"), ReqLevel = J.Int(o, "req_level"), ReqStr = J.Int(o, "req_str"),
                    Tier = J.Int(o, "tier"), AttackType = J.Int(o, "attack_type", 1), Stance = J.Int(o, "stance", 1),
                    Hp = (float)J.Num(o, "hp"), Mp = (float)J.Num(o, "mp"), TwoHanded = J.Bool(o, "two_handed"),
                    AttackRating = J.Int(o, "attack_rating"), Magic = J.Int(o, "magic"), Carry = J.Int(o, "carry"),
                    Absorb = J.Int(o, "absorb"), Avoid = J.Int(o, "avoid"), AddHp = J.Int(o, "add_hp"), AddMp = J.Int(o, "add_mp"),
                    BonusType = J.Int(o, "bonus_type"), BonusValue = J.Int(o, "bonus_value"),
                    LimitType = J.Int(o, "limit_type"), LimitValue = J.Int(o, "limit_value"),
                };
                var rs = J.Ints(o, "ring");
                var itd = Items[kv.Key];
                for (int i = 0; i < 4 && i < rs.Count; i++) itd.Resist[i] = rs[i];
                var ab = J.Ints(o, "attr_bonus");
                for (int i = 0; i < 5 && i < ab.Count; i++) itd.AttrBonus[i] = ab[i];
                itd.Crit = J.Int(o, "crit"); itd.DamagePct = J.Int(o, "damage_pct"); itd.DefensePct = J.Int(o, "defense_pct");
                itd.MoveSpeed = J.Int(o, "move_speed"); itd.HpRegen = J.Int(o, "hp_regen"); itd.MpRegen = J.Int(o, "mp_regen");
                itd.TeleportMap = J.Int(o, "teleport_map"); itd.Stack = Math.Max(1, J.Int(o, "stack", 1));
                itd.Classes = J.Ints(o, "classes");
                // PROJETO: consumíveis (poções, comidas, livros, materiais) se agrupam no mesmo espaço da mochila
                if (itd.Stack <= 1 && !itd.IsEquip) itd.Stack = 100;
                itd.Tint = Floats(o, "tint");
                itd.DurationS = J.Int(o, "duration_s");
                if (J.Obj(o, "summon") is Dictionary<string, object> so)
                {
                    itd.SummonMonster = J.Str(so, "monster"); itd.SummonSeconds = J.Int(so, "seconds", 90);
                    itd.SummonPool = J.Strs(so, "pool");
                }
                if (J.Obj(o, "gem") is Dictionary<string, object> go) { itd.GemType = J.Str(go, "type"); itd.GemTier = J.Int(go, "tier", 1); }
                if (J.Obj(o, "drop") is Dictionary<string, object> dr)
                {
                    itd.DropMin = J.Int(dr, "min"); itd.DropMax = J.Int(dr, "max", 200); itd.DropChance = (float)J.Num(dr, "chance");
                    ExtraDrops.Add(itd);
                }
                itd.NameKo = J.Str(o, "name_ko"); itd.DescKo = J.Str(o, "desc_ko"); itd.Desc = J.Str(o, "desc_pt");
                var ef = J.Arr(o, "effects");
                if (ef != null) foreach (var e in ef) itd.Effects.Add(J.IntsOf(e).ToArray());
            }
        }

        void LoadClasses(object classes, object creation)
        {
            foreach (var kv in (Dictionary<string, object>)classes)
            {
                var o = kv.Value;
                var cell = J.Ints(o, "start_cell");
                Classes[int.Parse(kv.Key)] = new ClassDef
                {
                    Id = int.Parse(kv.Key), Name = J.Str(o, "name"), Tribe = J.Str(o, "tribe"),
                    Attrs = J.Ints(o, "attrs").ToArray(), PointsPerLevel = J.Int(o, "points_per_level", 5),
                    StartMap = J.Int(o, "start_map", 40001),
                    StartX = cell.Count > 0 ? cell[0] : 181, StartY = cell.Count > 1 ? cell[1] : 507,
                };
            }
            foreach (var c in J.Arr(creation, "classes"))
            {
                int id = J.Int(c, "id");
                CreatableClasses.Add(id);
                if (Classes.TryGetValue(id, out var cd)) cd.StartItems = J.Strs(c, "start_items");
            }
            foreach (var kv in J.Obj(creation, "genders"))
            {
                var o = kv.Value;
                var g = new GenderDef
                {
                    Key = kv.Key, Model = J.Str(o, "model"), PartPrefix = J.Str(o, "part_prefix"),
                    Faces = J.Strs(o, "faces"), Hairs = J.Strs(o, "hairs"),
                };
                foreach (var b in J.Obj(o, "body")) g.Body[b.Key] = (string)b.Value;
                Genders[kv.Key] = g;
            }
        }

        static float[] Floats(object o, string key)
        {
            var a = J.Arr(o, key);
            return a != null && a.Count >= 3 ? a.Select(x => (float)(double)x).ToArray() : null;
        }

        void LoadMonsters(object root)
        {
            foreach (var kv in (Dictionary<string, object>)root)
            {
                var o = kv.Value;
                var m = new MonsterDef
                {
                    Id = kv.Key, Name = J.Str(o, "name"), Model = J.Str(o, "model"), Level = J.Int(o, "level", 1),
                    Job = J.Int(o, "job"), Scale = (float)J.Num(o, "scale", 1), Ground = (float)J.Num(o, "ground"),
                    Attrs = J.Ints(o, "attrs").ToArray(),
                };
                if (m.Attrs.Length < 5) m.Attrs = new[] { 8, 8, 8, 6, 6 };
                var eq = J.Obj(o, "equip");
                if (eq != null) foreach (var e in eq) if (e.Value is double d && d > 0) m.Equip[e.Key] = ((int)d).ToString();
                var roles = J.Obj(o, "roles");
                if (roles != null) foreach (var r in roles) m.Roles[r.Key] = (string)r.Value;
                var lens = J.Obj(o, "lengths");
                if (lens != null) foreach (var l in lens) m.Lengths[l.Key] = (float)(double)l.Value;
                m.BaseId = J.Str(o, "base"); m.Elite = J.Bool(o, "elite"); m.Tint = Floats(o, "tint");
                m.DmgMult = (float)J.Num(o, "dmg_mult", 1); m.HpMult = (float)J.Num(o, "hp_mult", 1);
                Monsters[kv.Key] = m;
            }
        }

        void LoadSkills(object root)
        {
            foreach (var kv in (Dictionary<string, object>)root)
            {
                var o = kv.Value;
                var s = new SkillDef
                {
                    Id = J.Int(o, "id"), Name = J.Str(o, "name"), ClassId = J.Int(o, "class"), Tier = J.Int(o, "tier"),
                    WeaponFlags = J.Int(o, "weapon_flags"), Magic = J.Bool(o, "magic"), Type = J.Str(o, "type"),
                    TypeRaw = J.Int(o, "type_raw"), Icon = J.Str(o, "icon"), Fx = J.Str(o, "fx"),
                    Desc = J.Str(o, "desc_pt", J.Str(o, "desc")),
                    Era = J.Int(o, "era"), BaseId = J.Int(o, "base_id"), WeaponMask = J.Int(o, "weapon_mask", 8191),
                    Target = J.Str(o, "target", "enemy"), Area = (float)J.Num(o, "area"), Dash = (float)J.Num(o, "dash"),
                };
                var cl = J.Arr(o, "classes");
                if (cl != null) foreach (var c in cl) s.Classes.Add(J.IntsOf(c).ToArray());
                s.Lines = J.Strs(o, "lines_pt");
                if (s.Lines.Count == 0) s.Lines = J.Strs(o, "lines");
                foreach (var l in J.Arr(o, "levels"))
                {
                    var sl = new SkillLevel
                    {
                        Price = J.Int(l, "price"), Mp = J.Int(l, "mp"), Extra = J.Int(l, "extra"),
                        Cooldown = J.Int(l, "cooldown"), Duration = J.Int(l, "duration"),
                        Value = J.Int(l, "value"), Value2 = J.Int(l, "value2"),
                    };
                    var fx = J.Arr(l, "effects");
                    if (fx != null) foreach (var e in fx) sl.Effects.Add(J.IntsOf(e).ToArray());
                    var st = J.Arr(l, "states");
                    if (st != null) foreach (var e in st) sl.States.Add(J.IntsOf(e).ToArray());
                    sl.ReqLevel = J.Int(l, "req_level"); sl.Book = J.Str(l, "book");
                    if (sl.Book != "") BookSkill[sl.Book] = (s.Id, s.Levels.Count + 1);
                    s.Levels.Add(sl);
                }
                var anims = J.Arr(o, "anims");
                if (anims != null)
                    foreach (var a in anims)
                    {
                        if (a == null) { s.Anims.Add(null); continue; }
                        s.Anims.Add(new SkillAnim
                        {
                            Anim = J.Str(a, "anim"), Frames = J.Int(a, "frames"), HitFrames = J.Ints(a, "hit_frames"),
                            FxCast = J.Str(a, "fx_cast"), FxHit = J.Str(a, "fx_hit"),
                        });
                    }
                Skills[s.Id] = s;
            }
        }

        void LoadNpcs(object root)
        {
            foreach (var kv in (Dictionary<string, object>)root)
            {
                var o = kv.Value;
                Npcs[int.Parse(kv.Key)] = new NpcDef
                {
                    Id = int.Parse(kv.Key), Name = J.Str(o, "name"), Title = J.Str(o, "title"), Role = J.Str(o, "role", "talk"),
                    Model = J.Str(o, "model"), Icon = J.Int(o, "icon"), SkillClass = J.Int(o, "skill_class"),
                    Ground = (float)J.Num(o, "ground"), Shop = J.Strs(o, "shop"), SpeechKo = J.Strs(o, "speech_ko"),
                    Animations = J.Strs(o, "animations"),
                };
            }
        }

        void LoadWorld(object root, IFileSource fs)
        {
            foreach (var kv in J.Obj(root, "portals"))
            {
                var o = kv.Value;
                var arr = J.Ints(o, "arrival");
                Ports[int.Parse(kv.Key)] = new PortDef
                {
                    Id = int.Parse(kv.Key), Npc = J.Int(o, "npc"), Map = J.Int(o, "map"),
                    ArrivalX = arr[0], ArrivalY = arr[1], Destinations = J.Ints(o, "destinations"),
                };
            }
            // "gm_maps": mapas do cliente sem entrada no jogo (Catacumbas, passagens, cavernas): só pelo /ir do GM
            var all = J.Obj(root, "maps").Select(kv => (kv, false)).ToList();
            var gm = J.Obj(root, "gm_maps");
            if (gm != null) all.AddRange(gm.Select(kv => (kv, true)));
            foreach (var (kv, gmOnly) in all)
            {
                var o = kv.Value;
                var m = new MapDef { Id = J.Int(o, "id"), Folder = J.Str(o, "folder"), Name = J.Str(o, "name"), Bgm = J.Int(o, "bgm"), GmOnly = gmOnly && !J.Bool(o, "high_zone"), Entry = J.Ints(o, "entry") is var en && en.Count == 2 ? en.ToArray() : null };
                foreach (var p in J.Arr(o, "npcs"))
                {
                    var c = J.Ints(p, "cell");
                    var pl = new NpcPlacement { Npc = J.Int(p, "npc"), CellX = c[0], CellY = c[1], Angle = (float)J.Num(p, "angle") };
                    var path = J.Arr(p, "path");
                    if (path != null && path.Count > 1) pl.Path = path.Select(pt => J.IntsOf(pt).ToArray()).Where(a => a.Length == 2).ToList();
                    m.Npcs.Add(pl);
                }
                m.Port = Ports.Values.FirstOrDefault(p => p.Map == m.Id);
                foreach (var c in J.Arr(o, "collect") ?? new List<object>())
                {
                    var a = J.Ints(c, "cell"); var b = J.Ints(c, "cell2");
                    if (a.Count < 2) continue;
                    if (b.Count < 2) b = a;
                    m.Collect.Add(new CollectArea
                    {
                        Collect = J.Int(c, "collect"), X1 = System.Math.Min(a[0], b[0]), Y1 = System.Math.Min(a[1], b[1]),
                        X2 = System.Math.Max(a[0], b[0]), Y2 = System.Math.Max(a[1], b[1]), Count = J.Int(c, "count", 1), Respawn = J.Int(c, "respawn", 10),
                    });
                }
                // "spawns": outro arquivo de monstros para a mesma pasta (zona de nível alto que reusa um mapa normal)
                string sp = $"data/{J.Str(o, "spawns", m.Folder)}_spawns.json";
                if (fs.Exists(sp))
                    foreach (var s in (List<object>)Json.Parse(fs.ReadText(sp)))
                        m.Spawns.Add(new SpawnDef
                        {
                            MonsterId = ((int)J.Num(s, "monster_id")).ToString(), Count = J.Int(s, "count"),
                            Respawn = J.Int(s, "respawn", 10), X1 = (float)J.Num(s, "x1"), X2 = (float)J.Num(s, "x2"),
                            Z1 = (float)J.Num(s, "z1"), Z2 = (float)J.Num(s, "z2"),
                        });
                var mm = J.Obj(o, "minimap");
                if (mm != null)
                {
                    m.MinimapImage = J.Str(mm, "image");
                    var bd = J.Arr(mm, "bounds");
                    if (bd != null && bd.Count == 4) m.MinimapBounds = bd.Select(x => (float)(double)x).ToArray();
                    if (m.MinimapBounds == null) m.MinimapImage = "";
                }
                string ep = $"data/{m.Folder}_env.json";
                if (fs.Exists(ep)) m.Env = Json.Parse(fs.ReadText(ep));
                Maps[m.Id] = m;
            }
            foreach (var z in J.Arr(root, "high_zones") ?? new List<object>())
                if (Maps.TryGetValue(J.Int(z, "map"), out var hz)) { hz.HighZone = true; hz.MinLevel = J.Int(z, "min_level"); HighZones.Add(hz); }
        }

        void LoadAnims(object root)
        {
            foreach (var kv in J.Obj(root, "stances"))
                Stances[int.Parse(kv.Key)] = new Stance
                {
                    Idle = J.Str(kv.Value, "idle"), Walk = J.Str(kv.Value, "walk"), Run = J.Str(kv.Value, "run"),
                    Hit = J.Str(kv.Value, "hit"), Die = J.Str(kv.Value, "die"), Pickup = J.Str(kv.Value, "pickup"),
                };
            foreach (var kv in J.Obj(root, "attacks"))
                Attacks[int.Parse(kv.Key)] = new AttackSet
                {
                    Main = J.Strs(kv.Value, "main"), Sub = J.Strs(kv.Value, "sub"),
                    Combo = J.Str(kv.Value, "combo"), Critical = J.Str(kv.Value, "critical"),
                };
            var lens = J.Obj(root, "lengths");
            if (lens != null)
                foreach (var g in lens)
                {
                    var d = new Dictionary<string, float>();
                    foreach (var a in (Dictionary<string, object>)g.Value) d[a.Key] = (float)(double)a.Value;
                    AnimLengths[g.Key] = d;
                }
        }

        void LoadExp(object root)
        {
            var levels = J.Arr(root, "player_levels").OrderBy(x => J.Num(x, "level")).ToList();
            foreach (var l in levels) ExpToNext.Add((long)J.Num(l, "to_next"));
            foreach (var kv in J.Obj(root, "monster_levels"))
                MonsterReward[int.Parse(kv.Key)] = (J.Int(kv.Value, "exp"), J.Int(kv.Value, "gold"));
        }

        /// <summary>Item pelo id; os sufixos de refino e durabilidade ("1111003+5.1~12", ver Rules/ItemRef) são ignorados.</summary>
        public ItemDef Item(string id)
        {
            if (id == null) return null;
            if (Items.TryGetValue(id, out var it)) return it;
            int p = id.IndexOfAny(new[] { '+', '~', '*' });
            return p > 0 && Items.TryGetValue(id.Substring(0, p), out it) ? it : null;
        }

        public float AnimLength(string gender, string anim, float def = 1f)
            => AnimLengths.TryGetValue(gender, out var d) && anim != null && d.TryGetValue(anim.EndsWith(MirrorSuffix) ? anim.Substring(0, anim.Length - MirrorSuffix.Length) : anim, out var v) ? v : def;

        /// <summary>PROJETO: animação espelhada (golpe com a mão esquerda): nome da original + este sufixo.</summary>
        public const string MirrorSuffix = "_L";

        /// <summary>Nível máximo (tabela USEREXPERIENCE: 100).</summary>
        public int MaxLevel => ExpToNext.Count > 0 ? ExpToNext.Count : 100;

        public long ExpNeeded(int level)
            => level >= 1 && level <= ExpToNext.Count ? Math.Max(1, ExpToNext[level - 1]) : 100L + level * level * 50L;
    }
}
