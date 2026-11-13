using System;
using System.Collections.Generic;
using System.Linq;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;

namespace LaxeLore.Core.World
{
    public enum EvType
    {
        Spawned, Removed, Message, Hit, Died, Revived, LevelUp, Effect, ItemDropped, ItemPicked,
        NpcDialog, Stats, Inventory, Warehouse, SkillCast, BuffStart, BuffEnd, Travel, Speech, Quest,
        /// <summary>Coleta: value = duração em ms ao começar, 0 ao terminar, -1 se interrompida.</summary>
        Collect,
        /// <summary>Criou, decompôs ou aprendeu técnica (value = id da receita).</summary>
        Craft,
        /// <summary>Barra de combate mudou (value = lâmpadas acesas).</summary>
        Gauge,
        /// <summary>Durabilidade de uma peça equipada mudou de faixa (Text = slot; value 0 normal, 1 perigo, 2 quebrada).</summary>
        Durability,
        /// <summary>Arremesso de dardo (Atalanta, PROJETO): value = ms até o golpe acertar, target = alvo.</summary>
        Throw,
    }

    /// <summary>Evento que a simulação manda para quem desenha (cliente Godot hoje, Unity amanhã, rede depois).</summary>
    public sealed class SimEvent
    {
        public EvType Type;
        public int Entity, Target;
        public string Text = "", Fx = "", Item = "";
        public HitResult Hit;
        public int Value;
        public override string ToString() => $"{Type} e{Entity}->{Target} {Text}{Fx}{Item} {Hit}";
    }

    public abstract class Entity
    {
        public int Id;
        public float X, Z, Y, Facing;       // Facing em radianos (0 = olhando para +Z)
        public bool Dead;
        public bool Visible = true;
        public float Radius = 0.5f;
        /// <summary>Animação atual: nome do .kf, velocidade e um contador que muda quando ela recomeça.</summary>
        public string Anim = "";
        /// <summary>Jogo online: posição que veio do servidor (o cliente anda até ela suavemente).</summary>
        public float NetX, NetZ;
        public bool NetPos;
        public float AnimSpeed = 1f;
        public int AnimSerial;
        public bool AnimLoop = true;
        public virtual string Name => "";

        public void Play(string anim, bool loop, float speed = 1f, bool restart = false)
        {
            if (string.IsNullOrEmpty(anim)) return;
            if (anim == Anim && !restart && loop == AnimLoop) { AnimSpeed = speed; return; }
            Anim = anim; AnimLoop = loop; AnimSpeed = speed; AnimSerial++;
        }

        public float Dist(Entity o) => (float)Math.Sqrt((o.X - X) * (o.X - X) + (o.Z - Z) * (o.Z - Z));
        public float Dist(float x, float z) => (float)Math.Sqrt((x - X) * (x - X) + (z - Z) * (z - Z));
    }

    public sealed class Buff
    {
        public int SkillId;
        public float DmgPct, DefPct, Left;
        /// <summary>2008: efeitos StateEffect do fortalecimento (código, 0 fixo / 1 %, valor).</summary>
        public List<int[]> States = new List<int[]>();
    }

    public sealed class PlayerEntity : Entity
    {
        public Character C;
        public Sheet Sheet;
        public float Hp, Mp;
        /// <summary>2008: invisível (Shadow Hide: monstros não veem), invencível.</summary>
        public float HiddenT, InvincibleT;
        /// <summary>Comandos de GM: modo deus (sem dano, MP e recarga) e multiplicador de velocidade.</summary>
        public bool God;
        public float GmSpeed = 1f;
        /// <summary>Modo GM: CTRL segurado (corre 4× mais rápido) e voando (passa por cima de tudo).</summary>
        public bool GmBoost, Flying;
        public const float FlyHeight = 6f, BoostMult = 4f;
        public bool Running = true;
        public List<(float x, float z)> Path = new List<(float, float)>();
        /// <summary>Quantas vezes o caminho atual já foi refeito por ter empacado (FollowPath).</summary>
        public int Replans;
        /// <summary>Direção do teclado (WASD), já no espaço do mundo. (0,0) = solto.</summary>
        public float DirX, DirZ;
        public bool DirectMoving;
        public Entity Target;               // monstro, item ou NPC
        public int PendingSkill;            // skill esperando chegar ao alcance
        /// <summary>Skill com avanço (SkillDef.Dash): de onde sai, até onde vai e em quanto tempo.</summary>
        public float DashX0, DashZ0, DashX1, DashZ1, DashLen;
        public string Action = "idle";      // idle, move, attack, skill, pickup, dead
        public float ActionT, ActionLen;
        public List<float> HitTimes = new List<float>();
        public int HitIndex;
        public HitResult Pending;
        public SkillDef CastSkill;
        public int CastLevel;
        public Dictionary<int, float> Cooldowns = new Dictionary<int, float>();
        public List<Buff> Buffs = new List<Buff>();
        public float ReviveT;
        /// <summary>Golpes dados/recebidos desde o último desgaste (ver SimulationWear).</summary>
        public int WearDealt, WearTaken;
        /// <summary>Barra de combate (pontos 0..500; cada 100 = uma lâmpada) e bônus de EXP da skill Crescimento.</summary>
        public float Gauge, ExpBonusT, ExpBonusPct;
        public int Lamps => (int)(Gauge / 100f);
        public int AttackIndex;
        /// <summary>Pulo (não existe no original): tempo restante e velocidade horizontal.</summary>
        public float JumpT, JumpVX, JumpVZ;
        public bool Jumping => JumpT > 0;
        public override string Name => C.Name;
        /// <summary>Jogo online: outro jogador (só desenhado; quem simula é o cliente dele) e o que se sabe dele.</summary>
        public bool Remote;
        public string Clan = "";
        /// <summary>Jogo online: id do jogador no servidor (para grupo, troca, duelo).</summary>
        public int NetId;
    }

    public sealed class MonsterEntity : Entity
    {
        public MonsterDef Def;
        /// <summary>Jogador que o monstro está perseguindo (com vários jogadores no mapa).</summary>
        public PlayerEntity Aggro;
        public Sheet Sheet;
        public float Hp;
        public string State = "wander";
        public float HomeX, HomeZ, GoalX, GoalZ, Wait, Cool, ActT = -1, ActLen, DeadT, HurtT, StunT;
        /// <summary>Estados de skill de 2008: cego/enfraquecido (erra mais), lento, dano contínuo (dano/s, tempo).</summary>
        public float BlindT, WeakT, SlowT, WeakPct, DotAcc;
        /// <summary>Barra de combate: desarmado (bate com metade) e rugido (leva mais dano: RoarPct %).</summary>
        public float DisarmT, RoarT, RoarPct;
        /// <summary>Falas: espera até a próxima e o estado anterior (para falar ao começar a atacar).</summary>
        public float SpeechCd;
        public string LastState = "";
        public List<(float dps, float left, int by)> Dots = new List<(float, float, int)>();
        public bool HitDone;
        public HitResult Pending;
        public SpawnDef Zone;
        /// <summary>PROJETO (comando de GM /monstro): não ataca nem revida / fica parado no lugar.</summary>
        public bool Passive, Fixed;
        /// <summary>PROJETO: aliado invocado por cristal (dono, segundos que faltam e o monstro que ele está atacando).</summary>
        public PlayerEntity Owner;
        public float SummonLeft;
        public Entity Target;
        /// <summary>PROJETO (Pet Control): mascote; não some com o tempo.</summary>
        public bool IsPet;
        public override string Name => Owner != null ? $"{Def.Name} ({(IsPet ? "mascote" : "aliado")})" : Def.Name;
    }

    public sealed class NpcEntity : Entity
    {
        public NpcDef Def;
        public float SpeechT;
        /// <summary>Patrulha: pontos (x, z) em metros, índice do próximo e pausa em cada ponto.</summary>
        public List<(float x, float z)> Path;
        public int PathIndex;
        public float PathWait;
        public override string Name => Def.Name;
    }

    public sealed class GroundItem : Entity
    {
        public string ItemId;
        /// <summary>Quantidade (pilha jogada no chão pelo jogador; drop de monstro = 1).</summary>
        public int Count = 1;
        public float Life = 120f;
        public override string Name => ItemId;
    }

    /// <summary>
    /// Simulação autoritativa de um mapa: movimento na grade, IA dos monstros, combate,
    /// skills, drops, NPCs. Não conhece engine nenhuma: recebe comandos e emite eventos.
    /// Hoje roda dentro do cliente (modo offline); depois o mesmo código roda no servidor.
    /// </summary>
    public sealed partial class Simulation
    {
        public const float WalkSpeed = 2.3f, RunSpeed = 4.6f, TalkRange = 2.6f, PickRange = 1.2f;
        public const float Leash = 40f, AggroRange = 3.5f, WanderSpeed = 1.1f, ChaseSpeed = 3.4f;
        public const float CorpseTime = 4f, AttackAnimRate = 1.35f, AttackHitAt = 0.45f;
        public const float JumpTime = 0.7f, JumpHeight = 1.0f, JumpMaxStep = 1.4f;
        public const int MaxPerZone = 2;

        public readonly GameDb Db;
        public readonly MapDef Map;
        public readonly TerrainGrid Grid;
        public readonly Random Rng;
        public readonly Dictionary<int, Entity> Entities = new Dictionary<int, Entity>();
        public readonly List<SimEvent> Events = new List<SimEvent>();
        public PlayerEntity Player;
        /// <summary>Armazém da conta do jogador (o cliente carrega/salva; num servidor viria do banco).</summary>
        public LaxeLore.Core.Model.Warehouse Storage = new LaxeLore.Core.Model.Warehouse();
        int nextId = 1;

        public Simulation(GameDb db, MapDef map, TerrainGrid grid, int seed = 0, SimRole role = SimRole.Local)
        {
            Db = db; Map = map; Grid = grid; NetRole = role;
            Rng = seed == 0 ? new Random() : new Random(seed);
            if (role != SimRole.Server) foreach (var p in map.Npcs) SpawnNpc(p);
            if (role != SimRole.Server) SpawnCollect();
            // online, os monstros são do servidor: o cliente só recebe
            if (role != SimRole.Client)
            foreach (var s in map.Spawns)
            {
                if (!db.Monsters.ContainsKey(s.MonsterId)) continue;
                for (int i = 0; i < Math.Min(s.Count, MaxPerZone); i++) SpawnMonster(s);
            }
        }

        void Emit(EvType t, int e = 0, int target = 0, string text = "", string fx = "", string item = "", int value = 0)
            => Events.Add(new SimEvent { Type = t, Entity = e, Target = target, Text = text, Fx = fx, Item = item, Value = value });

        T Add<T>(T e) where T : Entity
        {
            e.Id = nextId++;
            e.Y = Grid.HeightAt(e.X, e.Z);
            Entities[e.Id] = e;
            Emit(EvType.Spawned, e.Id);
            return e;
        }

        // =============================================================== jogador
        public PlayerEntity AddPlayer(Character c)
        {
            if (!Grid.Walkable(c.X, c.Z))
            {
                // X < 0 = "qualquer lugar do mapa" (comando /ir do GM): procura a partir do centro da grade
                var cell = c.X < 0 ? (x: Grid.Width / 2, y: Grid.Height / 2) : Grid.CellOf(c.X, c.Z);
                var n = c.X < 0 ? Grid.NearestWalkableAnywhere(cell.x, cell.y) : Grid.NearestWalkable(cell.x, cell.y, 12);
                if (n.x < 0) n = Grid.NearestWalkableAnywhere(cell.x, cell.y);
                if (n.x >= 0) { var cc = Grid.CellCenter(n.x, n.y); c.X = cc.x; c.Z = cc.z; }
            }
            var p = new PlayerEntity { C = c, X = c.X, Z = c.Z };
            Player = Add(p);
            Recalc(p);
            p.Hp = c.Hp > 0 ? Math.Min(c.Hp, p.Sheet.MaxHp) : p.Sheet.MaxHp;
            p.Mp = c.Mp >= 0 ? Math.Min(c.Mp, p.Sheet.MaxMp) : p.Sheet.MaxMp;
            p.Play(StanceOf(p).Idle, true);
            // transformação e mascote continuam depois de trocar de mapa
            if (c.DisguiseId != "" && Db.Monsters.TryGetValue(c.DisguiseId, out var dg) && c.DisguiseLeft > 0) { Disguise = dg; DisguiseT = c.DisguiseLeft; }
            if (c.PetId != "" && NetRole != SimRole.Server) { var pet = c.PetId; c.PetId = ""; CmdCallPet(pet, quiet: true); }
            return p;
        }

        public void Recalc(PlayerEntity p)
        {
            float dmg = p.Buffs.Sum(b => b.DmgPct), def = p.Buffs.Sum(b => b.DefPct);
            p.Sheet = p.C.MakeSheet(Db, dmg, def, p.Buffs.SelectMany(b => b.States));
            p.Hp = Math.Min(p.Hp, p.Sheet.MaxHp);
            p.Mp = Math.Min(p.Mp, p.Sheet.MaxMp);
            Emit(EvType.Stats, p.Id);
        }

        public Stance StanceOf(PlayerEntity p)
        {
            if (Db.Stances.TryGetValue(p.C.StanceId(Db), out var s) && Db.AnimLength(p.C.Gender, s.Idle, -1) > 0) return s;
            return Db.Stances.TryGetValue(1, out var b) ? b : new Stance { Idle = "81100012", Walk = "81100020", Run = "81100028", Hit = "81108009", Die = "81108007", Pickup = "81108011" };
        }

        float Len(PlayerEntity p, string anim, float def = 1f) => Db.AnimLength(p.C.Gender, anim, def);

        // --------------------------------------------------------------- comandos do jogador
        /// <summary>Andar até (x, z). far = busca de caminho longa (clique no mapa completo).</summary>
        public void CmdMove(float x, float z, bool far = false)
        {
            var p = Player;
            if (p == null || p.Dead || p.Action == "skill" || p.Action == "pickup") return;
            if (p.Action == "collect") UpdateCollect(p, 0, true);
            p.Target = null; p.PendingSkill = 0;
            if (p.Action == "attack") p.Action = "idle";
            p.Path = Grid.FindPath(p.X, p.Z, x, z, far ? 150000 : 30000);
            p.Replans = 0;
        }

        /// <summary>
        /// Andar direto pelo teclado (WASD). (dx, dz) é a direção no mundo (o cliente
        /// converte a partir da câmera). Cancela clique-para-andar e alvo atual.
        /// </summary>
        public void CmdDirect(float dx, float dz)
        {
            var p = Player;
            if (p == null) return;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len > 1e-3f) { dx /= len; dz /= len; } else { dx = dz = 0; }
            p.DirX = dx; p.DirZ = dz;
        }

        public void CmdAttack(int targetId)
        {
            var p = Player;
            if (p == null || p.Dead || !Entities.TryGetValue(targetId, out var t)) return;
            p.Target = t; p.PendingSkill = 0; p.Path.Clear();
        }

        public void CmdInteract(int id)
        {
            var p = Player;
            if (p == null || p.Dead || !Entities.TryGetValue(id, out var t)) return;
            p.Target = t; p.PendingSkill = 0;
            p.Path = Grid.FindPath(p.X, p.Z, t.X, t.Z);
        }

        public string CmdSkill(int skillId, int targetId)
        {
            var p = Player;
            if (p == null || p.Dead) return "";
            if (!Db.Skills.TryGetValue(skillId, out var s)) return "Skill desconhecida.";
            if (s.IsGauge) return CmdGauge(skillId, targetId);
            if (Disguise != null && s.Type != "passive") { Emit(EvType.Message, p.Id, text: "Transformado, você não usa as próprias skills."); return "transformado"; }
            if (!p.C.Skills.TryGetValue(skillId, out int lv) || lv <= 0) return $"{s.Name}: ainda não aprendida.";
            if (s.IsPassive) return $"{s.Name} é passiva (sempre ativa).";
            if (s.Is2008 && !Formulas.WeaponOk(s.WeaponMask, p.C.Weapon(Db), p.C.Shield(Db)))
                return $"{s.Name}: precisa de {Formulas.WeaponNames(s.WeaponMask)}.";
            if (!s.Is2008 && Formulas.Weapon2007(s, p.C.Weapon(Db), p.C.Shield(Db)) is string need && need != "")
                return $"{s.Name}: precisa de {need}.";
            if (p.Cooldowns.TryGetValue(skillId, out float cd) && cd > 0) return $"{s.Name}: recarregando ({cd:0.0} s).";
            var L = s.At(lv);
            if (p.Mp < L.Mp) return $"MP insuficiente ({L.Mp}).";
            Entities.TryGetValue(targetId, out var t);
            if (p.Action == "skill" || p.Action == "pickup" || p.Action == "attack" || p.Action == "hurt")
            {
                // ocupado: a skill sai assim que a ação atual terminar
                if (NeedsEnemy(s) && t is MonsterEntity tm && Foe(tm)) p.Target = tm;
                p.PendingSkill = skillId;
                return "";
            }
            if (NeedsEnemy(s))
            {
                if (!(t is MonsterEntity m) || !Foe(m))
                {
                    if (p.Target is MonsterEntity cur && Foe(cur)) t = cur;
                    else
                    {
                        // sem alvo: pega o monstro vivo mais perto (até 15 m), como o Tab
                        t = Entities.Values.OfType<MonsterEntity>().Where(x => Foe(x) && x.Dist(p) < 15f).OrderBy(x => x.Dist(p)).FirstOrDefault();
                        if (t == null) return $"{s.Name}: nenhum monstro por perto.";
                    }
                }
                p.Target = t;
                p.PendingSkill = skillId;
                p.Path.Clear();
                return "";
            }
            StartSkill(p, s, lv, p);
            return "";
        }

        /// <summary>Skills sem nenhum efeito no cliente (ex.: Jet) usam o brilho de "speed up".</summary>
        public const string GenericCastFx = "42108540";

        static bool NeedsEnemy(SkillDef s) => s.Type == "melee" || s.Type == "magic" || s.Type == "ranged"
                                              || (s.Type == "debuff" && s.Area <= 0);

        public string CmdUseItem(int index)
        {
            var p = Player;
            if (p == null || p.Dead || index < 0 || index >= p.C.Inventory.Count) return "";
            var id = p.C.Inventory[index];
            var it = Db.Item(id);
            if (it == null) return "";
            if (Db.BookSkill.TryGetValue(id, out var book))
            {
                var bw = p.C.ReadBook(Db, index);
                var bs = Db.Skills[book.skill];
                if (bw != "") { Emit(EvType.Message, p.Id, text: $"{it.Name}: {bw}"); return bw; }
                Emit(EvType.Effect, p.Id, fx: "42108210");
                Emit(EvType.Message, p.Id, text: $"Aprendeu {bs.Name} nível {book.level}.");
                Emit(EvType.Inventory, p.Id);
                Recalc(p);
                return "";
            }
            if (id == ItemLifeOrb) return OpenLifeOrb(p, index);
            if (id == ItemMemOrb || id == ItemMemOrbHigh) return UseMemoryOrb(p, index, id == ItemMemOrbHigh);
            if (id == ItemWarpExpand) return UseWarpExpand(p, index);
            if (id == ItemWarpGo) { Emit(EvType.Message, p.Id, text: "Abra a memória de teleporte (tecla V) e escolha o lugar."); return "janela"; }
            if (id == ItemDisguise) { Emit(EvType.Message, p.Id, text: "Escolha o monstro na janela de skills, aba Transformação."); return "janela"; }
            if (it.SummonMonster != "" || it.SummonPool.Count > 0) return UseSummonCrystal(p, index, it);
            if (it.Effects.FirstOrDefault(e => e.Length > 2 && e[0] >= StateRepairAll && e[0] <= StateTreasure) is int[] sp) return UseSpecial(p, index, it, sp[0]);
            if (UseFood(p, index, it)) return "";
            if (it.Effects.FirstOrDefault(e => e.Length > 2 && e[0] == 11100) is int[] tp) return UseTeleportStone(p, index, it, tp[2]);
            if (it.IsPotion)
            {
                p.Hp = Math.Min(p.Sheet.MaxHp, p.Hp + it.Hp);
                p.Mp = Math.Min(p.Sheet.MaxMp, p.Mp + it.Mp);
                p.C.Inventory.RemoveAt(index);
                Emit(EvType.Effect, p.Id, fx: it.Hp > 0 ? "42108310" : "42108330");
                Emit(EvType.Message, p.Id, text: $"{it.Name}: +{it.Hp:0} HP +{it.Mp:0} MP");
                Emit(EvType.Inventory, p.Id); Emit(EvType.Stats, p.Id);
                return "";
            }
            var why = p.C.EquipFromInventory(Db, index);
            if (why != "") { Emit(EvType.Message, p.Id, text: why); return why; }
            Emit(EvType.Message, p.Id, text: $"Equipou {it.Name}.");
            AfterEquip(p);
            return "";
        }

        /// <summary>Equipa num espaço escolhido (o 2º anel, ao arrastar para ele).</summary>
        public string CmdEquipTo(int index, string slot)
        {
            var p = Player;
            if (p == null || p.Dead || index < 0 || index >= p.C.Inventory.Count) return "";
            var it = Db.Item(p.C.Inventory[index]);
            var why = p.C.EquipFromInventory(Db, index, slot);
            if (why != "") { Emit(EvType.Message, p.Id, text: why); return why; }
            Emit(EvType.Message, p.Id, text: $"Equipou {it?.Name}.");
            AfterEquip(p);
            return "";
        }

        /// <summary>PROJETO: tecla Y troca entre os dois conjuntos de arma e escudo (só fora de ação).</summary>
        public string CmdSwapWeapons()
        {
            var p = Player;
            if (p == null || p.Dead) return "";
            if (p.Action == "attack" || p.Action == "skill") return "";
            var why = p.C.SwapWeapons(Db);
            if (why != "") { Emit(EvType.Message, p.Id, text: why); return why; }
            p.C.Equip.TryGetValue("weapon", out var w);
            Emit(EvType.Message, p.Id, text: $"Conjunto de armas {p.C.ActiveSet}: {Db.Item(w)?.Name ?? "mãos livres"}.");
            AfterEquip(p);
            return "";
        }

        /// <summary>
        /// PROJETO: jogar um item do inventário no chão (arrastar para fora das janelas). Itens que se acumulam vão
        /// com a pilha inteira (todos iguais), num monte só; equipamento vai um por vez. Item de quest não sai.
        /// </summary>
        public string CmdDropItem(int index)
        {
            var p = Player;
            if (p == null || p.Dead || index < 0 || index >= p.C.Inventory.Count) return "";
            string id = p.C.Inventory[index];
            var it = Db.Item(id);
            if (it == null) return "";
            if (it.Kind == "quest") { Emit(EvType.Message, p.Id, text: $"{it.Name} é item de quest: não dá para jogar fora."); return "quest"; }
            int count = 1;
            if (it.Stack > 1)
            {
                count = 0;
                for (int i = p.C.Inventory.Count - 1; i >= 0 && count < it.Stack; i--)
                    if (p.C.Inventory[i] == id) { p.C.Inventory.RemoveAt(i); count++; }
            }
            else p.C.Inventory.RemoveAt(index);
            // um pouco à frente do personagem, num ponto andável
            float fx = p.X + (float)Math.Sin(p.Facing) * 0.9f + (float)(Rng.NextDouble() - 0.5) * 0.3f;
            float fz = p.Z + (float)Math.Cos(p.Facing) * 0.9f + (float)(Rng.NextDouble() - 0.5) * 0.3f;
            if (!Grid.Walkable(fx, fz)) { fx = p.X; fz = p.Z; }
            if (NetRole == SimRole.Client) NetSend("drop", "item", id, "x", fx, "z", fz, "n", count);
            else { var g = DropItem(id, fx, fz, count); g.Y = Grid.HeightAt(fx, fz); }
            Emit(EvType.Message, p.Id, text: $"Jogou no chão: {(count > 1 ? count + "× " : "")}{it.Name}.");
            Emit(EvType.Inventory, p.Id);
            return "";
        }

        public void CmdQuickPotion(string kind)
        {
            var p = Player;
            if (p == null) return;
            for (int i = 0; i < p.C.Inventory.Count; i++)
            {
                var it = Db.Item(p.C.Inventory[i]);
                if (it != null && it.IsPotion && (kind == "hp" ? it.Hp : it.Mp) > 0) { CmdUseItem(i); return; }
            }
            Emit(EvType.Message, p.Id, text: $"Sem poção de {kind.ToUpper()}.");
        }

        public void CmdUnequip(string slot)
        {
            var p = Player;
            var why = p.C.Unequip(slot);
            if (why != "") Emit(EvType.Message, p.Id, text: why);
            AfterEquip(p);
        }

        void AfterEquip(PlayerEntity p)
        {
            Recalc(p);
            if (p.Action == "idle") p.Play(StanceOf(p).Idle, true, 1f, true);
            Emit(EvType.Inventory, p.Id);
        }

        public void CmdAddPoint(int attr) { if (Player.C.AddPoint(attr)) Recalc(Player); }

        public string CmdBuy(string itemId)
        {
            var why = Player.C.Buy(Db, itemId);
            Emit(EvType.Message, Player.Id, text: why == "" ? $"Comprou {Db.Item(itemId)?.Name}." : why);
            Emit(EvType.Inventory, Player.Id);
            return why;
        }

        public string CmdSell(int index)
        {
            if (index < 0 || index >= Player.C.Inventory.Count) return "";
            var id = Player.C.Inventory[index];
            int price = Player.C.SellPrice(Db, id);
            Player.C.Sell(Db, index);
            Emit(EvType.Message, Player.Id, text: $"Vendeu {Db.Item(id)?.Name} por {price}.");
            Emit(EvType.Inventory, Player.Id);
            return "";
        }

        // ---------------------------------------------------------------- armazém
        /// <summary>O armazém só funciona perto de um NPC de armazém (qualquer cidade).</summary>
        public bool NearWarehouse()
        {
            foreach (var e in Entities.Values)
                if (e is NpcEntity n && n.Def.Role == "warehouse" && Player.Dist(n) < TalkRange + 3f) return true;
            return false;
        }

        string WarehouseResult(string why, string ok)
        {
            Emit(EvType.Message, Player.Id, text: why == "" ? ok : why);
            Emit(EvType.Inventory, Player.Id);
            Emit(EvType.Warehouse, Player.Id);
            return why;
        }

        public string CmdStore(int invIndex)
        {
            if (!NearWarehouse()) return WarehouseResult("Fale com o guardião do armazém.", "");
            string name = invIndex >= 0 && invIndex < Player.C.Inventory.Count ? Db.Item(Player.C.Inventory[invIndex])?.Name : "";
            return WarehouseResult(Storage.Store(Db, Player.C, invIndex), $"Guardou {name} no armazém.");
        }

        public string CmdTakeOut(int index)
        {
            if (!NearWarehouse()) return WarehouseResult("Fale com o guardião do armazém.", "");
            string name = index >= 0 && index < Storage.Items.Count ? Db.Item(Storage.Items[index])?.Name : "";
            return WarehouseResult(Storage.TakeOut(Player.C, index, Db), $"Retirou {name} do armazém.");
        }

        public string CmdDepositGold(long amount)
        {
            if (!NearWarehouse()) return WarehouseResult("Fale com o guardião do armazém.", "");
            return WarehouseResult(Storage.Deposit(Player.C, amount), $"Depositou {amount} de ouro.");
        }

        public string CmdWithdrawGold(long amount)
        {
            if (!NearWarehouse()) return WarehouseResult("Fale com o guardião do armazém.", "");
            return WarehouseResult(Storage.Withdraw(Player.C, amount), $"Retirou {amount} de ouro.");
        }

        /// <summary>1ª evolução (estágio 2): no cliente de 2008 é o exame de evolução (quest no mestre da classe).
        /// "" se não precisa ou já fez; senão o motivo.</summary>
        public string PromoteQuestNeeded()
        {
            var c = Player.C;
            var next = c.NextClass(Db);
            if (next == null || next.Tier != 2) return "";
            int baseClass = c.Class(Db)?.BaseClass ?? c.ClassId;
            var exam = Db.Quests.Values.Where(q => q.Promote && q.ClassOk(baseClass)).OrderBy(q => q.Id).ToList();
            if (exam.Count == 0 || exam.Any(q => c.QuestDone.Contains(q.Id))) return "";
            return $"faça o exame de evolução (\"{Db.Quests[exam[0].Prev != 0 ? exam[0].Prev : exam[0].Id].Title}\", com {NpcName(exam[0].Giver)})";
        }

        /// <summary>Evolução de classe (no mestre de skills da própria classe, ou ao entregar o exame).</summary>
        public string CmdPromote(bool byQuest = false)
        {
            var c = Player.C;
            var old = c.Class(Db)?.Name;
            var why = byQuest ? "" : PromoteQuestNeeded();
            if (why == "") why = c.Promote(Db);
            if (why != "") { Emit(EvType.Message, Player.Id, text: $"Evolução: {why}."); return why; }
            var cls = c.Class(Db);
            Recalc(Player);
            Player.Hp = Player.Sheet.MaxHp; Player.Mp = Player.Sheet.MaxMp;
            Emit(EvType.LevelUp, Player.Id, value: c.Level, fx: "42108210");
            Emit(EvType.Message, Player.Id, text: $"{old} evoluiu para {cls.Name}! (+{Character.PromotePoints} pontos, camada {Character.MaxSkillTier(cls.Tier)} de skills liberada)");
            Emit(EvType.Stats, Player.Id);
            Emit(EvType.Inventory, Player.Id);
            return "";
        }

        public string CmdLearn(int skillId)
        {
            var why = Player.C.Learn(Db, skillId);
            var s = Db.Skills.TryGetValue(skillId, out var sd) ? sd : null;
            Emit(EvType.Message, Player.Id, text: why == "" ? $"Aprendeu {s?.Name} nível {Player.C.Skills[skillId]}." : $"{s?.Name}: {why}");
            Recalc(Player);
            Emit(EvType.Inventory, Player.Id);
            return why;
        }

        /// <summary>
        /// Pedras de viagem (StateEffect 11100): vão para o porto/entrada do mapa da pedra. A Pedra de Retorno (mapa 0)
        /// volta para a cidade do mapa atual (o porto); em mapa sem porto (zonas de nível alto, masmorras), para Mioden.
        /// </summary>
        string UseTeleportStone(PlayerEntity p, int index, ItemDef it, int mapId)
        {
            if (p.Action == "attack" || p.Action == "skill") return "";
            if (mapId == 0) mapId = Map.Port != null && !Map.HighZone ? Map.Id : 40006;
            if (!Db.Maps.TryGetValue(mapId, out var dest)) { Emit(EvType.Message, p.Id, text: $"{it.Name}: destino indisponível."); return "destino"; }
            float x = -1, z = 1;
            if (dest.Port != null) { var cc = Grid.CellCenter(dest.Port.ArrivalX, dest.Port.ArrivalY); x = cc.x; z = cc.z; }
            else if (dest.Entry != null && dest.Entry.Length == 2) { var cc = Grid.CellCenter(dest.Entry[0], dest.Entry[1]); x = cc.x; z = cc.z; }
            p.C.Inventory.RemoveAt(index);
            Emit(EvType.Effect, p.Id, fx: "42108210");
            Emit(EvType.Message, p.Id, text: $"{it.Name}: indo para {dest.Name}.");
            Emit(EvType.Inventory, p.Id);
            if (dest.Id == Map.Id && x >= 0) { Teleport(p, x, z); return ""; }
            var c = p.C;
            c.MapId = dest.Id; c.X = x; c.Z = z; c.Hp = p.Hp; c.Mp = p.Mp;
            Emit(EvType.Travel, p.Id, value: dest.Id);
            return "";
        }

        public string CmdTravel(int portId)
        {
            if (!Db.Ports.TryGetValue(portId, out var port)) return "Destino inválido.";
            if (!Db.Maps.TryGetValue(port.Map, out var dest)) return "Mapa indisponível.";
            if (dest.HighZone && CanEnterZone(dest) is var why && why != "") { Emit(EvType.Message, Player.Id, text: why); return why; }
            var c = Player.C;
            c.MapId = port.Map;
            var cc = Grid.CellCenter(port.ArrivalX, port.ArrivalY);
            c.X = cc.x; c.Z = cc.z;
            c.Hp = Player.Hp; c.Mp = Player.Mp;
            Emit(EvType.Travel, Player.Id, value: port.Map);
            return "";
        }

        public void SaveState()
        {
            if (Player == null) return;
            Player.C.X = Player.X; Player.C.Z = Player.Z;
            Player.C.Hp = Player.Hp; Player.C.Mp = Player.Mp;
            Player.C.MapId = Map.Id;
        }

        // =============================================================== loop
        public void Tick(float dt)
        {
            if (Player != null && NetRole != SimRole.Server) { TickPlayer(Player, dt); if (Player.Flying) Player.Y = Grid.HeightAt(Player.X, Player.Z) + PlayerEntity.FlyHeight; }
            if (NetRole != SimRole.Server) { TickQuests(dt); TickCollectRespawn(dt); TickDisguise(dt); }
            foreach (var e in Entities.Values.ToList())
            {
                switch (e)
                {
                    case MonsterEntity sm when sm.Owner != null: TickSummon(sm, dt); break;
                    case MonsterEntity m: if (NetRole == SimRole.Client) TickMirror(m, dt); else TickMonster(m, dt); break;
                    case PlayerEntity rp when rp.Remote: TickMirror(rp, dt); break;
                    case GroundItem g:
                        g.Life -= dt;
                        if (g.Life <= 0) Remove(g);
                        break;
                    case NpcEntity n: TickNpc(n, dt); break;
                }
            }
        }

        void Remove(Entity e)
        {
            Entities.Remove(e.Id);
            Emit(EvType.Removed, e.Id);
        }

        // --------------------------------------------------------------- jogador
        void TickPlayer(PlayerEntity p, float dt)
        {
            foreach (var k in p.Cooldowns.Keys.ToList()) p.Cooldowns[k] = Math.Max(0, p.Cooldowns[k] - dt);
            if (GmInvisible) p.HiddenT = float.MaxValue;
            else if (p.HiddenT > 0) { p.HiddenT -= dt; if (p.HiddenT <= 0) Emit(EvType.Message, p.Id, text: "Você voltou a ficar visível."); }
            if (p.InvincibleT > 0) p.InvincibleT -= dt;
            if (p.ExpBonusT > 0) p.ExpBonusT -= dt;
            if (p.Buffs.Count > 0 && !p.Dead) TickBuffDrain(p, dt);
            if (p.Buffs.Count > 0)
            {
                bool changed = false;
                foreach (var b in p.Buffs.ToList())
                {
                    b.Left -= dt;
                    if (b.Left <= 0) { p.Buffs.Remove(b); changed = true; Emit(EvType.BuffEnd, p.Id, value: b.SkillId); }
                }
                if (changed) Recalc(p);
            }
            if (p.Dead)
            {
                p.ReviveT -= dt;
                if (p.ReviveT <= 0) Revive(p);
                return;
            }
            p.Hp = Math.Min(p.Sheet.MaxHp, p.Hp + p.Sheet.HpRegen * dt);
            p.Mp = Math.Min(p.Sheet.MaxMp, p.Mp + p.Sheet.MpRegen * dt);
            var st = StanceOf(p);
            if (p.Jumping) { TickJump(p, dt, st); return; }
            bool wantsDirect = p.DirX != 0 || p.DirZ != 0;
            if (wantsDirect && p.Action == "attack")
            {
                // teclado tem prioridade: interrompe o golpe e solta o alvo
                p.Action = "idle";
                p.Target = null;
            }
            switch (p.Action)
            {
                case "attack": UpdateAttack(p, dt); return;
                case "skill": UpdateSkill(p, dt); return;
                case "collect": UpdateCollect(p, dt, wantsDirect); return;
                case "pickup":
                    p.ActionT += dt;
                    if (p.ActionT >= p.ActionLen) FinishPickup(p);
                    return;
                case "hurt":
                    p.ActionT += dt;
                    if (p.ActionT >= p.ActionLen) p.Action = "idle";
                    return;
            }
            if (wantsDirect)
            {
                p.Path.Clear(); p.Target = null; p.PendingSkill = 0;
                DirectMove(p, dt, st);
                return;
            }
            if (p.DirectMoving)
            {
                p.DirectMoving = false;
                p.Action = "idle";
                p.Play(st.Idle, true);
            }
            var t = p.Target;
            if (t != null && (!Entities.ContainsKey(t.Id) || t.Dead)) { t = p.Target = null; }
            if (p.PendingSkill != 0 && Db.Skills.TryGetValue(p.PendingSkill, out var queued) && !NeedsEnemy(queued))
            {
                int qlv = p.C.Skills.TryGetValue(queued.Id, out var ql) ? ql : 1;
                p.PendingSkill = 0;
                if (p.Mp >= queued.At(qlv).Mp) { StartSkill(p, queued, qlv, p); return; }
            }
            if (p.PendingSkill != 0 && !(t is MonsterEntity)) p.PendingSkill = 0;
            if (t is GroundItem gi)
            {
                if (p.Dist(gi) < PickRange) { StartPickup(p, gi); return; }
            }
            else if (t is CollectNode cn)
            {
                if (p.Dist(cn) < CollectRange) { StartCollect(p, cn); return; }
            }
            else if (t is NpcEntity npc)
            {
                if (p.Dist(npc) < TalkRange)
                {
                    p.Path.Clear(); p.Target = null;
                    p.Facing = (float)Math.Atan2(npc.X - p.X, npc.Z - p.Z);
                    npc.Facing = (float)Math.Atan2(p.X - npc.X, p.Z - npc.Z);
                    Emit(EvType.NpcDialog, p.Id, npc.Id);
                    p.Play(st.Idle, true);
                    return;
                }
            }
            else if (t is MonsterEntity ally && ally.Owner != null) { p.Target = null; }
            else if (t is MonsterEntity mon)
            {
                SkillDef ps = null;
                if (p.PendingSkill != 0) Db.Skills.TryGetValue(p.PendingSkill, out ps);
                float reach = (ps != null && (ps.Type == "magic" || ps.Type == "debuff") ? Math.Max(p.Sheet.Range, 9f) : p.Sheet.Range) + mon.Radius;
                // skill "ao redor de si" (Arrow Shower, Tornado...): chega perto o bastante para o alvo ficar dentro da área
                if (ps != null && ps.Area > 0) reach = Math.Min(reach, AreaRadius(ps) + mon.Radius - 0.3f);
                // skill com avanço (Curse): sai de longe e chega girando
                if (ps != null && ps.Dash > 0) reach = Math.Max(reach, ps.Dash + mon.Radius);
                // monstro parado num lugar sem caminho (encosta, beira de objeto) mas quase ao alcance: bate assim mesmo
                // (antes o personagem ficava parado do lado dele, sem andar nem atacar)
                if (p.Dist(mon) > reach && p.Dist(mon) <= reach + 2.2f && p.Path.Count == 0 && Grid.FindPath(p.X, p.Z, mon.X, mon.Z).Count == 0) reach += 2.2f;
                if (p.Dist(mon) <= reach)
                {
                    p.Path.Clear();
                    if (ps != null)
                    {
                        int lv = p.C.Skills.TryGetValue(ps.Id, out var l) ? l : 1;
                        p.PendingSkill = 0;
                        if (p.Mp >= ps.At(lv).Mp && (!p.Cooldowns.TryGetValue(ps.Id, out var cd) || cd <= 0)) { StartSkill(p, ps, lv, mon); return; }
                    }
                    StartAttack(p, mon);
                    return;
                }
                if (p.Path.Count == 0 || Dist2(p.Path[p.Path.Count - 1], mon.X, mon.Z) > 1f + reach)
                {
                    p.Path = PathNear(p, mon.X, mon.Z);
                    if (p.Path.Count == 0) p.Target = null;
                }
            }
            else if (t is PlayerEntity foe && foe.Remote)
            {
                // duelo (online): só ataque normal, e só contra quem aceitou o duelo
                if (!CanPvp(foe)) { p.Target = null; p.Path.Clear(); }
                else if (p.Dist(foe) <= p.Sheet.Range + foe.Radius) { p.Path.Clear(); p.PendingSkill = 0; StartAttack(p, foe); return; }
                else if (p.Path.Count == 0 || Dist2(p.Path[p.Path.Count - 1], foe.X, foe.Z) > 1f)
                {
                    p.Path = Grid.FindPath(p.X, p.Z, foe.X, foe.Z);
                    if (p.Path.Count == 0) p.Target = null;
                }
            }
            FollowPath(p, dt, st);
        }

        /// <summary>Caminho até (x, z); se o ponto não tem caminho (monstro em cima de pedra, beira de parede), até a
        /// casa livre mais perto dele.</summary>
        List<(float x, float z)> PathNear(PlayerEntity p, float x, float z)
        {
            var path = Grid.FindPath(p.X, p.Z, x, z);
            if (path.Count > 0) return path;
            var cell = Grid.CellOf(x, z);
            var n = Grid.NearestWalkable(cell.x, cell.y, 4);
            if (n.x < 0) return path;
            var cc = Grid.CellCenter(n.x, n.y);
            return Grid.FindPath(p.X, p.Z, cc.x, cc.z);
        }

        static float Dist2((float x, float z) a, float x, float z) => (float)Math.Sqrt((a.x - x) * (a.x - x) + (a.z - z) * (a.z - z));

        void FollowPath(PlayerEntity p, float dt, Stance st)
        {
            if (p.Path.Count == 0) { p.Action = "idle"; p.Play(st.Idle, true); return; }
            var goal = p.Path[0];
            float dx = goal.x - p.X, dz = goal.z - p.Z;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d < 0.08f) { p.Path.RemoveAt(0); return; }
            float spd = (p.Running ? RunSpeed : WalkSpeed) * (1f + p.Sheet.MoveBonusPct / 100f) * p.GmSpeed * (p.GmBoost ? PlayerEntity.BoostMult : 1f) * (p.Flying ? 1.5f : 1f);
            float step = Math.Min(d, spd * dt);
            float nx = p.X + dx / d * step, nz = p.Z + dz / d * step;
            if (!Grid.Walkable(nx, nz))
            {
                // raspou num canto: desliza num eixo; se nem assim, refaz o caminho até o mesmo destino (até 3 vezes)
                if (Grid.Walkable(nx, p.Z)) nz = p.Z;
                else if (Grid.Walkable(p.X, nz)) nx = p.X;
                else
                {
                    var end = p.Path[p.Path.Count - 1];
                    if (p.Replans++ < 3) { p.Path = Grid.FindPath(p.X, p.Z, end.x, end.z, 30000); return; }
                    p.Path.Clear(); return;
                }
            }
            else if (d > 0.5f) p.Replans = 0;
            p.Facing = TurnTo(p.Facing, (float)Math.Atan2(dx, dz), 12f * dt);
            p.X = nx; p.Z = nz; p.Y = Grid.HeightAt(nx, nz);
            p.Action = "move";
            p.Play(p.Running ? st.Run : st.Walk, true);
        }

        void DirectMove(PlayerEntity p, float dt, Stance st)
        {
            float spd = (p.Running ? RunSpeed : WalkSpeed) * (1f + p.Sheet.MoveBonusPct / 100f) * p.GmSpeed * (p.GmBoost ? PlayerEntity.BoostMult : 1f) * (p.Flying ? 1.5f : 1f);
            float sx = p.DirX * spd * dt, sz = p.DirZ * spd * dt;
            float nx = p.X + sx, nz = p.Z + sz;
            // voando: passa por cima de tudo (só não sai do mapa)
            if (p.Flying)
            {
                var cc = Grid.CellOf(nx, nz);
                if (!Grid.Inside(cc.x, cc.y)) { nx = p.X; nz = p.Z; }
            }
            // desliza na parede: tenta o movimento inteiro, depois só X, depois só Z
            else if (!Grid.Walkable(nx, nz))
            {
                if (Grid.Walkable(p.X + sx, p.Z)) { nx = p.X + sx; nz = p.Z; }
                else if (Grid.Walkable(p.X, p.Z + sz)) { nx = p.X; nz = p.Z + sz; }
                else { nx = p.X; nz = p.Z; }
            }
            p.Facing = TurnTo(p.Facing, (float)Math.Atan2(p.DirX, p.DirZ), 14f * dt);
            p.X = nx; p.Z = nz; p.Y = Grid.HeightAt(nx, nz);
            p.Action = "move";
            p.DirectMoving = true;
            p.Play(p.Running ? st.Run : st.Walk, true);
        }

        // ---------------------------------------------------------------- pulo
        /// <summary>
        /// Pula na direção em que está andando (ou no lugar). No ar dá para passar por cima de
        /// obstáculos baixos (cercas, amuradas, pedrinhas): só não atravessa onde não há chão
        /// nem sobe degraus maiores que <see cref="JumpMaxStep"/>.
        /// </summary>
        public string CmdJump()
        {
            var p = Player;
            if (p == null || p.Dead) return "";
            if (p.Jumping || p.Flying) return "";
            if (p.Action == "skill" || p.Action == "pickup" || p.Action == "collect") return "Agora não dá para pular.";
            float dx = p.DirX, dz = p.DirZ;
            if (dx == 0 && dz == 0 && p.Action == "move" && p.Path.Count > 0)
            {
                dx = p.Path[0].x - p.X; dz = p.Path[0].z - p.Z;
                float l = (float)Math.Sqrt(dx * dx + dz * dz);
                if (l > 1e-3f) { dx /= l; dz /= l; } else { dx = dz = 0; }
            }
            float spd = (p.Running ? RunSpeed : WalkSpeed) * 1.15f;
            p.JumpVX = dx * spd; p.JumpVZ = dz * spd;
            p.JumpT = JumpTime;
            p.Path.Clear();
            p.Target = null; p.PendingSkill = 0;
            p.Action = "jump";
            var st = StanceOf(p);
            p.Play(dx != 0 || dz != 0 ? st.Run : st.Idle, true, 0.6f);
            return "";
        }

        void TickJump(PlayerEntity p, float dt, Stance st)
        {
            float ground0 = Grid.HeightAt(p.X, p.Z);
            float nx = p.X + p.JumpVX * dt, nz = p.Z + p.JumpVZ * dt;
            bool ok(float x, float z) => Grid.Floor(x, z) && Grid.HeightAt(x, z) - ground0 <= JumpMaxStep;
            if (!ok(nx, nz))
            {
                if (ok(nx, p.Z)) nz = p.Z;
                else if (ok(p.X, nz)) nx = p.X;
                else { nx = p.X; nz = p.Z; }
            }
            p.X = nx; p.Z = nz;
            if (p.JumpVX != 0 || p.JumpVZ != 0) p.Facing = TurnTo(p.Facing, (float)Math.Atan2(p.JumpVX, p.JumpVZ), 14f * dt);
            p.JumpT -= dt;
            float t = 1 - Math.Max(0, p.JumpT) / JumpTime;
            p.Y = Grid.HeightAt(p.X, p.Z) + 4 * JumpHeight * t * (1 - t);
            if (p.JumpT > 0) return;
            // aterrissou: se caiu em cima de um obstáculo, escorrega para o lugar livre mais perto
            p.JumpT = 0;
            if (!Grid.Walkable(p.X, p.Z))
            {
                var c = Grid.CellOf(p.X, p.Z);
                var n = Grid.NearestWalkable(c.x, c.y, 4);
                if (n.x >= 0) { var cc = Grid.CellCenter(n.x, n.y); p.X = cc.x; p.Z = cc.z; }
            }
            p.Y = Grid.HeightAt(p.X, p.Z);
            p.Action = "idle";
            p.Play(st.Idle, true);
        }

        static float TurnTo(float cur, float want, float k)
        {
            float diff = want - cur;
            while (diff > Math.PI) diff -= (float)(2 * Math.PI);
            while (diff < -Math.PI) diff += (float)(2 * Math.PI);
            return cur + diff * Math.Min(1f, k);
        }

        void StartAttack(PlayerEntity p, Entity m)
        {
            var defSheet = m is MonsterEntity mm ? mm.Sheet : (m as PlayerEntity)?.Sheet;
            Db.Attacks.TryGetValue(p.C.AttackType(Db), out var set);
            var anims = new List<string>();
            if (set != null) { anims.AddRange(set.Main); anims.AddRange(set.Sub); }
            anims = anims.Where(a => Len(p, a, -1) > 0).ToList();
            if (anims.Count == 0) anims.Add("81100510");
            string a = anims[p.AttackIndex % Math.Min(anims.Count, 2)];
            // PROJETO: garra nas duas mãos: um golpe com cada mão (o da esquerda é a mesma animação espelhada)
            bool left = p.Sheet.DualWield && p.AttackIndex % 2 == 1;
            p.AttackIndex++;
            p.Pending = Formulas.Roll(p.Sheet, defSheet, Rng);
            p.HiddenT = 0;
            if (p.Pending.Crit && set != null && Len(p, set.Critical, -1) > 0) a = set.Critical;
            if (left) a += GameDb.MirrorSuffix;
            float rate = AttackAnimRate * p.Sheet.Speed;
            p.Action = "attack";
            p.ActionT = 0;
            p.ActionLen = Len(p, a, 1f) / rate;
            p.HitTimes = new List<float> { p.ActionLen * AttackHitAt };
            p.HitIndex = 0;
            p.Facing = (float)Math.Atan2(m.X - p.X, m.Z - p.Z);
            p.Play(a, false, rate, true);
            // dardo: um espectro da arma voa até o alvo (o cliente desenha; o golpe continua no mesmo tempo)
            // arco/besta: uma flecha voa até o alvo (só visual)
            string wk = p.C.Weapon(Db)?.Kind;
            if (wk == "javelin" || wk == "bow" || wk == "crossbow") Emit(EvType.Throw, p.Id, m.Id, wk, value: (int)(p.HitTimes[0] * 1000));
        }

        void UpdateAttack(PlayerEntity p, float dt)
        {
            p.ActionT += dt;
            var m = p.Target as MonsterEntity;
            var rp = p.Target as PlayerEntity;
            if (m != null) p.Facing = TurnTo(p.Facing, (float)Math.Atan2(m.X - p.X, m.Z - p.Z), 10 * dt);
            if (rp != null) p.Facing = TurnTo(p.Facing, (float)Math.Atan2(rp.X - p.X, rp.Z - p.Z), 10 * dt);
            if (p.HitIndex < p.HitTimes.Count && p.ActionT >= p.HitTimes[p.HitIndex])
            {
                p.HitIndex++;
                if (m != null && !m.Dead) DamageMonster(p, m, p.Pending, "");
                if (rp != null && !rp.Dead) PvpHit(p, rp, p.Pending);
            }
            if (p.ActionT >= p.ActionLen)
            {
                p.Action = "idle";
                if (m != null && m.Dead) p.Target = null;   // alvo pode ter mudado para um NPC/item no meio do golpe
            }
        }

        // --------------------------------------------------------------- skills
        SkillAnim AnimFor(PlayerEntity p, SkillDef s)
        {
            if (s.Anims.Count == 0) return null;
            int stance = p.C.StanceId(Db);
            int idx = stance == 3 ? 1 : (stance == 4 ? 2 : 0);
            var a = idx < s.Anims.Count ? s.Anims[idx] : null;
            return a ?? s.Anims.FirstOrDefault(x => x != null);
        }

        void StartSkill(PlayerEntity p, SkillDef s, int lv, Entity target)
        {
            var L = s.At(lv);
            if (!p.God) { p.Mp -= L.Mp; p.Cooldowns[s.Id] = Math.Max(1f, L.Cooldown); }
            p.CastSkill = s; p.CastLevel = lv;
            p.Target = target;
            var an = AnimFor(p, s);
            float len = an != null ? Math.Max(an.Length, Len(p, an.Anim, an.Length)) : 1.2f;
            float rate = 1.15f;
            p.Action = "skill";
            p.ActionT = 0;
            p.ActionLen = len / rate;
            p.HitTimes = (an != null && an.HitFrames.Count > 0 ? an.HitFrames : new List<int> { (int)(len * 30 * 0.5f) })
                .Select(f => f / 30f / rate).ToList();
            p.HitIndex = 0;
            if (target != null && target != p) p.Facing = (float)Math.Atan2(target.X - p.X, target.Z - p.Z);
            p.DashLen = 0;
            if (s.Dash > 0 && target != null && target != p)
            {
                // avança até ficar colado no alvo, chegando um pouco antes do primeiro golpe
                float d = p.Dist(target), stop = target.Radius + 0.9f;
                if (d > stop)
                {
                    float k = Math.Min(d - stop, s.Dash) / d;
                    p.DashX0 = p.X; p.DashZ0 = p.Z;
                    p.DashX1 = p.X + (target.X - p.X) * k; p.DashZ1 = p.Z + (target.Z - p.Z) * k;
                    p.DashLen = Math.Max(0.15f, (p.HitTimes.Count > 0 ? p.HitTimes[0] : p.ActionLen * 0.5f) * 0.9f);
                    p.Path.Clear();
                }
            }
            p.Play(an?.Anim ?? StanceOf(p).Idle, false, rate, true);
            // efeito ao lançar: o do SkillInfo; fortalecimentos não têm, então usam a aura da skill (Skill +64)
            string castFx = an?.FxCast ?? "";
            if (castFx == "" && (s.Type == "self_buff" || s.Type == "target" || s.Type == "buff")) castFx = s.Fx;
            if (s.Is2008) p.HiddenT = 0;   // atacar ou usar skill revela
            if (castFx == "" && (an == null || an.FxHit == "") && s.Fx == "") castFx = GenericCastFx;
            Emit(EvType.SkillCast, p.Id, target?.Id ?? 0, s.Name, castFx, value: s.Id);
            // skills de ataque à distância com arco, besta ou dardo: flecha / espectro do dardo a cada acerto
            string wk = p.C.Weapon(Db)?.Kind;
            if (target is MonsterEntity && IsOffensive(s) && (wk == "bow" || wk == "crossbow" || (wk == "javelin" && p.Dist(target) > 2.2f)))
                foreach (var ht in p.HitTimes) Emit(EvType.Throw, p.Id, target.Id, wk, value: (int)(ht * 1000));
            Bump("use_skill", 1);
            Emit(EvType.Stats, p.Id);
        }

        void UpdateSkill(PlayerEntity p, float dt)
        {
            p.ActionT += dt;
            var s = p.CastSkill;
            if (p.DashLen > 0)
            {
                float u = Math.Min(1f, p.ActionT / p.DashLen);
                u = 1f - (1f - u) * (1f - u);   // sai rápido e freia perto do alvo
                float nx = p.DashX0 + (p.DashX1 - p.DashX0) * u, nz = p.DashZ0 + (p.DashZ1 - p.DashZ0) * u;
                if (Grid.Walkable(nx, nz)) { p.X = nx; p.Z = nz; p.Y = Grid.HeightAt(nx, nz); }
                else p.DashLen = 0;   // bateu em parede: para onde está
                if (u >= 1f) p.DashLen = 0;
            }
            while (p.HitIndex < p.HitTimes.Count && p.ActionT >= p.HitTimes[p.HitIndex])
            {
                p.HitIndex++;
                ApplySkill(p, s, p.CastLevel, p.HitIndex == p.HitTimes.Count);
            }
            if (p.ActionT >= p.ActionLen)
            {
                // quadro de acerto depois do fim da animação (dado do SkillInfo maior que o .kf, ex.: Arrow Shower): acerta no fim
                while (p.HitIndex < p.HitTimes.Count) { p.HitIndex++; ApplySkill(p, s, p.CastLevel, p.HitIndex == p.HitTimes.Count); }
                p.Action = "idle"; p.CastSkill = null;
            }
        }

        static bool IsOffensive(SkillDef s) =>
            s.Type == "melee" || s.Type == "ranged" || s.Type == "magic" || s.Type == "other" || s.Type == "throw_area" || s.Type == "melee_area";

        static bool IsDefensive(SkillDef s)
        {
            string n = s.Name.ToLowerInvariant();
            return n.Contains("shield") || n.Contains("guard") || n.Contains("armor") || n.Contains("barrier") || n.Contains("skin") || n.Contains("form")
                || n == "bless" || n.Contains("salvation") || n.Contains("aria") || n.Contains("wall") || n.Contains("body");
        }

        /// <summary>Tira os fortalecimentos do mesmo grupo (data/buff_groups.json) antes de pôr um novo.</summary>
        void RemoveConflicts(PlayerEntity p, SkillDef s)
        {
            var gone = Db.BuffConflicts(s).Select(c => c.Id).ToHashSet();
            if (gone.Count == 0) return;
            var removed = p.Buffs.Where(b => gone.Contains(b.SkillId)).ToList();
            if (removed.Count == 0) return;
            p.Buffs.RemoveAll(b => gone.Contains(b.SkillId));
            if (removed.Any(b => b.SkillId == 10404 || b.SkillId == 331)) p.HiddenT = 0;
            Emit(EvType.Message, p.Id, text: $"{s.Name} substitui {string.Join(", ", removed.Select(b => Db.Skills[b.SkillId].Name))} (não acumulam).");
            Recalc(p);
        }

        void ApplySkill(PlayerEntity p, SkillDef s, int lv, bool last)
        {
            if (s.Is2008) { ApplySkill2008(p, s, lv, p.HitIndex - 1, p.HitTimes.Count); return; }
            var L = s.At(lv);
            var an = AnimFor(p, s);
            string fxHit = an?.FxHit ?? "";
            switch (s.Type)
            {
                case "melee":
                case "melee_area":
                case "throw_area":
                {
                    float mult = 1f + L.Value / 100f;
                    var targets = new List<MonsterEntity>();
                    if (s.Type == "melee" && p.Target is MonsterEntity m && !m.Dead) targets.Add(m);
                    else
                    {
                        float cx = p.X, cz = p.Z;
                        if (p.Target is MonsterEntity c0) { cx = c0.X; cz = c0.Z; }
                        targets.AddRange(Entities.Values.OfType<MonsterEntity>().Where(x => Foe(x) && x.Dist(cx, cz) < 3.5f));
                    }
                    if (s.Dash > 0)
                    {
                        // Curse (PROJETO): o giro acerta o alvo e quem estiver colado nele, e rouba MP
                        foreach (var x in Entities.Values.OfType<MonsterEntity>().Where(x => Foe(x) && x.Dist(p) < 2.6f + x.Radius))
                            if (!targets.Contains(x)) targets.Add(x);
                        float stolen = 0, dmult = 1.6f + L.Value / 50f;
                        foreach (var t in targets)
                        {
                            var r = Formulas.Roll(p.Sheet, t.Sheet, Rng, dmult, alwaysHit: false, noBlock: true);
                            DamageMonster(p, t, r, fxHit);
                            if (r.Hit) stolen += r.Damage * L.Value / 100f;
                        }
                        if (stolen >= 1 && last)
                        {
                            float before = p.Mp;
                            p.Mp = Math.Min(p.Sheet.MaxMp, p.Mp + stolen);
                            if (p.Mp - before >= 1) Emit(EvType.Message, p.Id, text: $"{s.Name}: +{p.Mp - before:0} MP");
                            Emit(EvType.Stats, p.Id);
                        }
                        break;
                    }
                    foreach (var t in targets)
                    {
                        var r = Formulas.Roll(p.Sheet, t.Sheet, Rng, mult, alwaysHit: false, noBlock: true);
                        DamageMonster(p, t, r, fxHit);
                        if (r.Hit && L.Duration > 0 && last) { t.StunT = L.Duration; Emit(EvType.Message, p.Id, text: $"{t.Def.Name} atordoado por {L.Duration} s"); NetMonsterState(t); }
                    }
                    break;
                }
                case "magic":
                {
                    if (p.Target is MonsterEntity m && !m.Dead)
                    {
                        var r = Formulas.MagicRoll(L.Value, p.C.Attrs[Attr.Int], m.Sheet, Rng, p.Sheet.MagicPower);
                        DamageMonster(p, m, r, fxHit);
                    }
                    break;
                }
                case "self_buff":
                case "target":
                {
                    string n = s.Name.ToLowerInvariant();
                    if (n.Contains("heal") || n.Contains("recovery") || n.Contains("life"))
                    {
                        float heal = L.Value + p.C.Attrs[Attr.Spirit] * 0.5f;
                        p.Hp = Math.Min(p.Sheet.MaxHp, p.Hp + heal);
                        Emit(EvType.Effect, p.Id, fx: fxHit);
                        Emit(EvType.Message, p.Id, text: $"{s.Name}: +{heal:0} HP");
                    }
                    else if (L.Duration > 0)
                    {
                        p.Buffs.RemoveAll(b => b.SkillId == s.Id);
                        RemoveConflicts(p, s);
                        var b = new Buff { SkillId = s.Id, Left = L.Duration };
                        // valores da tabela em % de outra coisa (Striking 200%, Jihad 200%): no máximo 40% (PROJETO)
                        if (IsDefensive(s)) b.DefPct = Math.Clamp(L.Value, 5, 40); else b.DmgPct = Math.Clamp(L.Value, 5, 40);
                        p.Buffs.Add(b);
                        Recalc(p);
                        Emit(EvType.BuffStart, p.Id, value: s.Id, text: s.Name, fx: fxHit);
                        Emit(EvType.Message, p.Id, text: $"{s.Name}: +{(b.DmgPct > 0 ? b.DmgPct : b.DefPct):0}% {(b.DmgPct > 0 ? "de dano" : "de defesa")} por {L.Duration} s");
                    }
                    else Emit(EvType.Effect, p.Id, fx: fxHit);
                    break;
                }
                default:
                    Emit(EvType.Effect, p.Id, fx: fxHit);
                    break;
            }
        }

        // --------------------------------------------------------------- dano / morte
        void DamageMonster(PlayerEntity p, MonsterEntity m, HitResult r, string fx)
        {
            // PROJETO: balanceamento por classe (data/balance.json); online o cliente já aplicou antes de mandar
            if (r.Hit && r.Damage > 0 && NetRole != SimRole.Server)
            {
                float mult = Db.ClassDamageMult(p.C.Class(Db)?.BaseClass ?? p.C.ClassId);
                if (mult != 1f) r.Damage = Math.Max(1, (int)Math.Round(r.Damage * mult));
            }
            if (NetRole == SimRole.Client)
            {
                // online: o servidor é quem tira a vida do monstro; aqui só o golpe na tela e o desgaste da arma
                Events.Add(new SimEvent { Type = EvType.Hit, Entity = p.Id, Target = m.Id, Hit = r, Fx = fx });
                if (r.Hit && !r.Block) { WearWeapon(p); if (m.ActT < 0) m.Play(Role(m, "hit"), false, 1, true); }
                NetSend("hit", "m", m.Id - NetIdBase, "h", r.Hit, "b", r.Block, "c", r.Crit, "d", r.Damage, "fx", fx);
                return;
            }
            m.Aggro = p;
            if (m.State != "return") m.State = "chase";
            Events.Add(new SimEvent { Type = EvType.Hit, Entity = p.Id, Target = m.Id, Hit = r, Fx = fx });
            if (!r.Hit || r.Block) return;
            WearWeapon(p);
            if (m.RoarT > 0) r.Damage = (int)Math.Round(r.Damage * (1f + m.RoarPct / 100f));
            m.Hp -= r.Damage;
            if (m.Hp <= 0) { KillMonster(p, m); return; }
            if (m.SpeechCd <= 0 && Rng.NextDouble() * 100 < MonsterSpeechChance(m, 1)) MonsterSay(m, 1);
            if (m.ActT < 0) { m.HurtT = 0.3f; m.Play(Role(m, "hit"), false, 1, true); }
        }

        void KillMonster(PlayerEntity p, MonsterEntity m)
        {
            m.Hp = 0; m.Dead = true; m.State = "dead"; m.ActT = -1; m.DeadT = 0;
            m.Play(Role(m, "die"), false, 1, true);
            Emit(EvType.Died, m.Id);
            if (Rng.NextDouble() < 0.35) MonsterSay(m, 3);
            if (NetRole == SimRole.Server)
            {
                // online: a recompensa vai para o cliente de quem matou (e o grupo); os drops ficam no mapa do servidor
                OnServerKill?.Invoke(p, m);
                DropGold(m);
                foreach (var id in Formulas.RollDrops(Db, m.Def, Rng))
                    DropItem(id, m.X + (float)(Rng.NextDouble() - 0.5), m.Z + (float)(Rng.NextDouble() - 0.5));
                return;
            }
            var rw = Reward(m.Def.Level);
            if (p.ExpBonusT > 0) rw.exp = (int)(rw.exp * (1f + p.ExpBonusPct / 100f));
            GiveReward(p, m, rw.exp, 0, true);
            DropGold(m);
            foreach (var id in Formulas.RollDrops(Db, m.Def, Rng))
                DropItem(id, m.X + (float)(Rng.NextDouble() - 0.5), m.Z + (float)(Rng.NextDouble() - 0.5));
        }

        /// <summary>
        /// PROJETO: o ouro cai no chão num montinho em vez de ir direto para o inventário. 80% dos monstros deixam ouro;
        /// o valor varia de 60% a 190% do ouro da tabela pelo nível (média ~1,25×, então a média por abate fica igual à
        /// de antes); elite 2×, chefe 12× (sempre). Espantalhos não deixam.
        /// </summary>
        void DropGold(MonsterEntity m)
        {
            if (m.Def.IsDummy) return;
            bool boss = m.Def.IsBoss;
            if (!boss && Rng.NextDouble() > 0.8) return;
            int baseGold = Reward(m.Def.Level).gold;
            double k = 0.6 + Rng.NextDouble() * 1.3;
            if (m.Def.Elite) k *= 2;
            if (boss) k *= 12;
            int amount = Math.Max(1, (int)Math.Round(baseGold * k));
            var g = DropItem(GameDb.GoldId, m.X + (float)(Rng.NextDouble() - 0.5) * 0.8f, m.Z + (float)(Rng.NextDouble() - 0.5) * 0.8f, amount);
            g.Y = Grid.HeightAt(g.X, g.Z);
        }

        /// <summary>EXP e ouro de um monstro do nível (tabela do jogo).</summary>
        public (int exp, int gold) Reward(int lvl) => Db.MonsterReward.TryGetValue(lvl, out var x) ? (x.Item1, x.Item2) : (10 + lvl * 4, 5 + lvl * 2);

        /// <summary>Dá EXP e ouro ao jogador. own = foi ele que matou (barra de combate e quests contam só para quem matou).</summary>
        /// <summary>PROJETO: códigos de efeito próprios dos pergaminhos (arte de 2008 sem item): EXP e ouro em %.</summary>
        public const int StateExpPct = 19001, StateGoldPct = 19002;

        /// <summary>Soma de um efeito nos fortalecimentos ativos do jogador (comidas, elixires, pergaminhos).</summary>
        public static float BuffSum(PlayerEntity p, int code)
        {
            float s = 0;
            foreach (var b in p.Buffs) foreach (var e in b.States) if (e.Length > 2 && e[0] == code) s += e[2];
            return s;
        }

        public void GiveReward(PlayerEntity p, MonsterEntity m, int exp, int gold, bool own)
        {
            // PROJETO: taxa de EXP de monstros pelo nível do personagem (data/balance.json)
            exp = (int)Math.Round(exp * Db.ExpRate(p.C.Level) * (1f + BuffSum(p, StateExpPct) / 100f) * p.C.ExpMult);
            gold = (int)Math.Round(gold * (1f + BuffSum(p, StateGoldPct) / 100f));
            if (own && m != null) GaugeKill(p, m);
            p.C.Gold += gold;
            Emit(EvType.Message, p.Id, text: own ? $"{m?.Def.Name ?? "Monstro"} derrotado: +{exp} EXP{(gold > 0 ? $", +{gold} ouro" : "")}" : $"Grupo: +{exp} EXP");
            int ups = p.C.AddExp(Db, exp);
            if (ups > 0)
            {
                Recalc(p);
                p.Hp = p.Sheet.MaxHp; p.Mp = p.Sheet.MaxMp;
                Emit(EvType.LevelUp, p.Id, value: p.C.Level, fx: "42108210");
                Emit(EvType.Message, p.Id, text: $"Subiu para o nível {p.C.Level}! (+{(p.C.Class(Db)?.PointsPerLevel ?? 5) * ups} pontos — tecla C)");
            }
            if (own && m != null) QuestKill(p, m);
            Emit(EvType.Stats, p.Id);
        }

        public GroundItem DropItem(string id, float x, float z, int count = 1)
        {
            var g = Add(new GroundItem { ItemId = id, X = x, Z = z, Radius = 0.3f, Count = Math.Max(1, count) });
            Emit(EvType.ItemDropped, g.Id, item: id);
            return g;
        }

        void StartPickup(PlayerEntity p, GroundItem g)
        {
            p.Path.Clear();
            var st = StanceOf(p);
            p.Action = "pickup";
            p.ActionT = 0;
            p.ActionLen = Len(p, st.Pickup, 1f) * 0.8f / 1.2f;
            p.Play(st.Pickup, false, 1.2f, true);
        }

        void FinishPickup(PlayerEntity p)
        {
            p.Action = "idle";
            if (NetRole == SimRole.Client && p.Target is GroundItem ng && Entities.ContainsKey(ng.Id) && ng.Id >= NetIdBase)
            {
                NetSend("pickup", "g", ng.Id - NetIdBase);   // o servidor responde "picked" para quem pegou primeiro
                p.Target = null;
                return;
            }
            if (p.Target is GroundItem gg && Entities.ContainsKey(gg.Id) && gg.ItemId == GameDb.GoldId)
            {
                int amount = (int)Math.Round(gg.Count * (1f + BuffSum(p, StateGoldPct) / 100f));
                p.C.Gold += amount;
                Emit(EvType.Message, p.Id, text: $"+{amount} de ouro.");
                Emit(EvType.ItemPicked, p.Id, gg.Id, item: gg.ItemId);
                Remove(gg);
                Emit(EvType.Inventory, p.Id);
                Emit(EvType.Stats, p.Id);
            }
            else if (p.Target is GroundItem g && Entities.ContainsKey(g.Id))
            {
                // pilha: pega o quanto couber; o resto fica no chão
                int got = 0; string why = "";
                while (got < g.Count && (why = p.C.Give(Db, g.ItemId)) == "") got++;
                if (got == 0) Emit(EvType.Message, p.Id, text: why);
                else
                {
                    Emit(EvType.Message, p.Id, text: $"Pegou {(got > 1 ? got + "× " : "")}{Db.Item(g.ItemId)?.Name}." + (got < g.Count ? $" ({why})" : ""));
                    g.Count -= got;
                    if (g.Count <= 0) { Emit(EvType.ItemPicked, p.Id, g.Id, item: g.ItemId); Remove(g); }
                    Emit(EvType.Inventory, p.Id);
                }
            }
            p.Target = null;
        }

        void HurtPlayer(PlayerEntity p, HitResult r, MonsterEntity from)
        {
            if (NetRole == SimRole.Server)
            {
                Events.Add(new SimEvent { Type = EvType.Hit, Entity = from.Id, Target = p.Id, Hit = r, Fx = "42103202" });
                OnServerHurt?.Invoke(p, r, from);
                return;
            }
            if ((p.InvincibleT > 0 || p.God) && r.Hit) r.Damage = 0;
            if (from.DisarmT > 0 && r.Hit) r.Damage = (int)Math.Ceiling(r.Damage * 0.5f);
            Events.Add(new SimEvent { Type = EvType.Hit, Entity = from.Id, Target = p.Id, Hit = r, Fx = "42103202" });
            if (!r.Hit || r.Block || p.Dead) return;
            p.HiddenT = 0;
            OnPlayerHurt(p, from);
            WearArmor(p);
            p.Hp -= r.Damage;
            if (p.Hp <= 0)
            {
                p.Hp = 0; p.Dead = true; p.Action = "dead"; p.Target = null; p.Path.Clear(); p.ReviveT = NetRole == SimRole.Client ? 15f : 5f;
                p.Play(StanceOf(p).Die, false, 1, true);
                Emit(EvType.Died, p.Id);
                Emit(EvType.Message, p.Id, text: NetRole == SimRole.Client ? "Você foi derrotado. Voltando em 15 s (um sacerdote do grupo pode ressuscitar você)..." : "Você foi derrotado. Voltando em 5 s...");
            }
            else if (p.Action == "idle" && p.Path.Count == 0)
            {
                p.Action = "hurt"; p.ActionT = 0; p.ActionLen = 0.35f;
                p.Play(StanceOf(p).Hit, false, 1, true);
            }
            Emit(EvType.Stats, p.Id);
        }

        void Revive(PlayerEntity p)
        {
            p.Dead = false; p.Action = "idle";
            p.Hp = p.Sheet.MaxHp; p.Mp = p.Sheet.MaxMp;
            float x, z;
            if (Map.Port != null) { var c = Grid.CellCenter(Map.Port.ArrivalX, Map.Port.ArrivalY); x = c.x; z = c.z; }
            else if (Map.GmOnly) { x = p.X; z = p.Z; }
            else if (Map.Entry != null) { var c = Grid.CellCenter(Map.Entry[0], Map.Entry[1]); x = c.x; z = c.z; }
            else { var cls = p.C.Class(Db); var c = Grid.CellCenter(cls.StartX, cls.StartY); x = c.x; z = c.z; }
            if (Map.Id == p.C.Class(Db)?.StartMap) { var cls = p.C.Class(Db); var c = Grid.CellCenter(cls.StartX, cls.StartY); x = c.x; z = c.z; }
            p.X = x; p.Z = z; p.Y = Grid.HeightAt(x, z);
            p.Play(StanceOf(p).Idle, true, 1, true);
            Emit(EvType.Revived, p.Id);
            Emit(EvType.Stats, p.Id);
        }

        // =============================================================== monstros
        string Role(MonsterEntity m, string role) => m.Def.Roles.TryGetValue(role, out var a) ? a : "";
        float RoleLen(MonsterEntity m, string role) => m.Def.Lengths.TryGetValue(role, out var l) ? l : 1f;

        internal MonsterEntity SpawnMonster(SpawnDef s)
        {
            var def = Db.Monsters[s.MonsterId];
            var m = new MonsterEntity { Def = def, Zone = s };
            var eq = new Dictionary<string, string>();
            foreach (var kv in def.Equip) if (Db.Items.ContainsKey(kv.Value)) eq[kv.Key] = kv.Value;
            m.Sheet = Formulas.MakeMonster(Db, def, eq);
            m.Radius = Math.Max(0.4f, Math.Min(2.5f, 0.6f * def.Scale));
            PlaceInZone(m);
            Add(m);
            ResetMonster(m);
            return m;
        }

        void PlaceInZone(MonsterEntity m)
        {
            var s = m.Zone;
            for (int i = 0; i < 30; i++)
            {
                float x = s.X1 + (float)Rng.NextDouble() * (s.X2 - s.X1);
                float z = s.Z1 + (float)Rng.NextDouble() * (s.Z2 - s.Z1);
                if (Grid.Walkable(x, z)) { m.X = x; m.Z = z; return; }
            }
            m.X = (s.X1 + s.X2) / 2; m.Z = (s.Z1 + s.Z2) / 2;
        }

        void ResetMonster(MonsterEntity m)
        {
            m.Dead = false; m.Visible = true; m.Hp = m.Sheet.MaxHp; m.State = "wander";
            m.Y = Grid.HeightAt(m.X, m.Z);
            m.HomeX = m.X; m.HomeZ = m.Z; m.GoalX = m.X; m.GoalZ = m.Z;
            m.Wait = 0.5f + (float)Rng.NextDouble() * 2.5f;
            m.ActT = -1; m.StunT = 0; m.BlindT = 0; m.WeakT = 0; m.SlowT = 0; m.Dots.Clear();
            m.Play(Role(m, "idle"), true, 1, true);
        }

        void TickMonster(MonsterEntity m, float dt)
        {
            MonsterChatter(m, dt);
            if (m.Dead)
            {
                m.DeadT += dt;
                if (m.DeadT > CorpseTime && m.Visible) { m.Visible = false; }
                if (m.DeadT > Math.Max(8f, m.Zone.Respawn))
                {
                    PlaceInZone(m);
                    ResetMonster(m);
                    Emit(EvType.Revived, m.Id);
                }
                return;
            }
            TickMonsterStates(m, dt);
            if (m.Dead) return;
            if (m.StunT > 0) { m.StunT -= dt; m.Play(Role(m, "idle"), true); return; }
            if (m.HurtT > 0) { m.HurtT -= dt; return; }
            m.Cool -= dt;
            var p = TargetOf(m);
            if (m.ActT >= 0)
            {
                m.ActT += dt;
                if (!m.HitDone && m.ActT >= m.ActLen * 0.5f)
                {
                    m.HitDone = true;
                    if (p != null && !p.Dead && m.Dist(p) < m.Sheet.Range + m.Radius + 1.2f) HurtPlayer(p, m.Pending, m);
                }
                if (m.ActT >= m.ActLen) m.ActT = -1;
                return;
            }
            bool pdead = p == null || p.Dead;
            if (m.Passive && m.State != "wander") { m.State = "wander"; m.Aggro = null; }
            if (m.Fixed && m.State == "return") { m.State = "wander"; m.Hp = m.Sheet.MaxHp; }
            if (m.Fixed && m.State == "chase" && !pdead && p.HiddenT <= 0)
            {
                // parado: vira para o alvo e bate se ele estiver ao alcance; não sai do lugar
                float fx = p.X - m.X, fz = p.Z - m.Z, fd = (float)Math.Sqrt(fx * fx + fz * fz);
                if (fd > m.Sheet.Range + m.Radius + 6f) { m.State = "wander"; m.Aggro = null; m.Play(Role(m, "idle"), true); return; }
                m.Facing = TurnTo(m.Facing, (float)Math.Atan2(fx, fz), 8 * dt);
                if (fd <= m.Sheet.Range + m.Radius + 0.3f && m.Cool <= 0) StartMonsterAttack(m, p);
                else m.Play(Role(m, "idle"), true);
                return;
            }
            switch (m.State)
            {
                case "wander":
                    if (!m.Passive && !pdead && p.HiddenT <= 0 && !DisguisedAs(p, m) && m.Def.Level >= 6 && m.Dist(p) < AggroRange && !NearBoss(m)) { m.State = "chase"; m.Aggro = p; }
                    if (m.Fixed) m.Play(Role(m, "idle"), true); else Wander(m, dt);
                    break;
                case "chase":
                {
                    if (pdead || p.HiddenT > 0 || m.Dist(m.HomeX, m.HomeZ) > Leash) { m.State = "return"; return; }
                    float dx = p.X - m.X, dz = p.Z - m.Z, d = (float)Math.Sqrt(dx * dx + dz * dz);
                    float reach = m.Sheet.Range + m.Radius + 0.3f;
                    if (d <= reach)
                    {
                        m.Facing = TurnTo(m.Facing, (float)Math.Atan2(dx, dz), 8 * dt);
                        if (m.Cool <= 0) StartMonsterAttack(m, p);
                        else m.Play(Role(m, "idle"), true);
                    }
                    else Step(m, dx, dz, m.SlowT > 0 ? ChaseSpeed * 0.5f : ChaseSpeed, dt, Role(m, "run") != "" ? Role(m, "run") : Role(m, "walk"));
                    break;
                }
                case "return":
                {
                    float dx = m.HomeX - m.X, dz = m.HomeZ - m.Z;
                    if (Math.Sqrt(dx * dx + dz * dz) < 0.5f) { m.State = "wander"; m.Hp = m.Sheet.MaxHp; }
                    else Step(m, dx, dz, ChaseSpeed, dt, Role(m, "run") != "" ? Role(m, "run") : Role(m, "walk"));
                    break;
                }
            }
        }

        /// <summary>PROJETO: monstros comuns perto de um chefe não atacam primeiro (o chefe é o desafio da área).</summary>
        public const float BossCalmRadius = 22f;
        bool NearBoss(MonsterEntity m)
        {
            if (m.Def.IsBoss) return false;
            foreach (var e in Entities.Values)
                if (e is MonsterEntity b && b.Def.IsBoss && !b.Dead && m.Dist(b.X, b.Z) < BossCalmRadius) return true;
            return false;
        }

        void Wander(MonsterEntity m, float dt)
        {
            float dx = m.GoalX - m.X, dz = m.GoalZ - m.Z;
            if (Math.Sqrt(dx * dx + dz * dz) < 0.3f)
            {
                m.Wait -= dt;
                m.Play(Role(m, "idle"), true);
                if (m.Wait <= 0)
                {
                    var keepX = m.X; var keepZ = m.Z;
                    PlaceInZone(m);
                    m.GoalX = m.X; m.GoalZ = m.Z;
                    m.X = keepX; m.Z = keepZ;
                    m.Wait = 2f + (float)Rng.NextDouble() * 4f;
                }
                return;
            }
            Step(m, dx, dz, WanderSpeed, dt, Role(m, "walk"));
        }

        void Step(MonsterEntity m, float dx, float dz, float speed, float dt, string anim)
        {
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d < 0.001f) return;
            m.Facing = TurnTo(m.Facing, (float)Math.Atan2(dx, dz), 8 * dt);
            float s = Math.Min(d, speed * dt);
            float nx = m.X + dx / d * s, nz = m.Z + dz / d * s;
            if (!Grid.Walkable(nx, nz))
            {
                m.GoalX = m.X; m.GoalZ = m.Z;
                if (m.State == "return") { m.X = m.HomeX; m.Z = m.HomeZ; }
                return;
            }
            m.X = nx; m.Z = nz; m.Y = Grid.HeightAt(nx, nz);
            m.Play(anim, true);
        }

        void StartMonsterAttack(MonsterEntity m, PlayerEntity p)
        {
            m.ActT = 0;
            m.ActLen = RoleLen(m, "attack");
            m.HitDone = false;
            m.Pending = Formulas.Roll(m.Sheet, p.Sheet, Rng);
            // cego (Dust Blind, Shining Force): metade dos golpes erra; enfraquecido (Sand Storm): erra mais
            if (m.Pending.Hit && ((m.BlindT > 0 && Rng.NextDouble() < 0.5) || (m.WeakT > 0 && Rng.NextDouble() < m.WeakPct / 100f)))
                m.Pending = new HitResult();
            m.Cool = Formulas.F.MonAttackInterval * (m.SlowT > 0 ? 1.5f : 1f);
            m.Play(Role(m, "attack"), false, 1, true);
        }

        // =============================================================== NPCs
        void SpawnNpc(NpcPlacement pl)
        {
            if (!Db.Npcs.TryGetValue(pl.Npc, out var def)) return;
            var c = Grid.CellCenter(pl.CellX, pl.CellY);
            var n = new NpcEntity
            {
                Def = def, X = c.x, Z = c.z, Radius = 0.6f,
                // .cfg [NPC] guarda o ângulo em graus no sistema do Max (0 = olhando para -Y do mapa)
                Facing = (float)(pl.Angle * Math.PI / 180.0),
                SpeechT = 5f + (float)Rng.NextDouble() * 20f,
            };
            if (pl.Path != null)
            {
                n.Path = pl.Path.Select(pt => Grid.CellCenter(pt[0], pt[1])).ToList();
                n.PathIndex = 1;
            }
            // ferreiros que trabalham agachados (animação 8341120x): a posição do .cfg cai em cima da bancada;
            // recua para trás dela (PROJETO, medido no cais de Mioden)
            if (def.Animations.Count > 0 && def.Animations[0].StartsWith("834112"))
            {
                n.X -= (float)Math.Sin(n.Facing) * SmithBack; n.Z -= (float)Math.Cos(n.Facing) * SmithBack;
            }
            Add(n);
            // o chão de um NPC parado é a mediana das alturas em volta (5×5 células): a grade sobe em cima de
            // bigornas, balcões e caixotes (GroundBake pega o topo do objeto), e os ferreiros ficavam em cima da bigorna
            if (pl.Path == null)
            {
                var hs = new List<float>();
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        var cc = Grid.CellCenter(pl.CellX + dx, pl.CellY + dy);
                        if (Grid.Inside(pl.CellX + dx, pl.CellY + dy)) hs.Add(Grid.HeightAt(cc.x, cc.z));
                    }
                if (hs.Count > 0) { hs.Sort(); float med = hs[hs.Count / 2]; if (n.Y - med > 0.25f) n.Y = med; }
            }
            n.Play(def.Animations.Count > 0 ? def.Animations[0] : "", true);
        }

        public const float NpcWalkSpeed = 1.4f, NpcPathPause = 3f;
        public static float SmithBack = 0f;

        static string NpcWalkAnim(NpcDef d) => d.Animations.FirstOrDefault(a => a.EndsWith("11")) ?? "";

        void TickNpcPatrol(NpcEntity n, float dt)
        {
            if (n.Path == null || n.Path.Count < 2) return;
            string idle = n.Def.Animations.Count > 0 ? n.Def.Animations[0] : "";
            // para quando o jogador chega perto (para conversar)
            if (Player != null && n.Dist(Player) < 3.5f)
            {
                if (n.Anim != idle) n.Play(idle, true);
                n.Facing = (float)Math.Atan2(Player.X - n.X, Player.Z - n.Z);
                return;
            }
            if (n.PathWait > 0) { n.PathWait -= dt; return; }
            var (tx, tz) = n.Path[n.PathIndex];
            float dx = tx - n.X, dz = tz - n.Z, d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d < 0.2f)
            {
                n.PathIndex = (n.PathIndex + 1) % n.Path.Count;
                n.PathWait = NpcPathPause;
                n.Play(idle, true);
                return;
            }
            string walk = NpcWalkAnim(n.Def);
            if (walk != "" && n.Anim != walk) n.Play(walk, true);
            float step = Math.Min(d, NpcWalkSpeed * dt);
            n.X += dx / d * step; n.Z += dz / d * step;
            n.Y = Grid.HeightAt(n.X, n.Z);
            n.Facing = (float)Math.Atan2(dx, dz);
        }

        void TickNpc(NpcEntity n, float dt)
        {
            TickNpcPatrol(n, dt);
            n.SpeechT -= dt;
            if (n.SpeechT > 0) return;
            n.SpeechT = 20f + (float)Rng.NextDouble() * 25f;
            if (Player != null && n.Dist(Player) < 14f && n.Def.SpeechKo.Count > 0)
                Emit(EvType.Speech, n.Id, text: n.Def.SpeechKo[Rng.Next(n.Def.SpeechKo.Count)]);
        }
    }
}
