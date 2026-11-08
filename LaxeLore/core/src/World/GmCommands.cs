using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;

namespace LaxeLore.Core.World
{
    /// <summary>
    /// Comandos de GM digitados no chat (começam com "/"). Servem para testar e explorar o jogo todo.
    /// Devolvem as linhas de resposta; quem chama mostra no chat.
    /// </summary>
    public sealed partial class Simulation
    {
        public static readonly (string cmd, string args, string help)[] GmHelp =
        {
            ("/gm", "", "liga/desliga o modo GM (libera estes comandos; CTRL segurado corre 4× mais rápido; ' liga/desliga o voo)"),
            ("/ajuda", "", "esta lista"),
            ("/taxaexp", "[x]", "multiplica a EXP recebida dos monstros (1 = normal, até 1000; sem número mostra a taxa atual)"),
            ("/voar", "", "liga/desliga o voo (o mesmo que a tecla ')"),
            ("/mapas", "", "todos os mapas, com o id (os marcados [GM] não têm entrada no jogo)"),
            ("/ir", "<mapa> [x y]", "vai para um mapa (id ou parte do nome), opcionalmente numa célula"),
            ("/tp", "<x> <y>", "vai para a célula (x, y) do mapa atual"),
            ("/pos", "", "mostra o mapa e a célula onde você está"),
            ("/npcs", "[texto]", "NPCs do mapa atual (com célula)"),
            ("/npc", "<nome>", "vai até o NPC do mapa atual"),
            ("/nivel", "<n>", "muda o nível (1-100)"),
            ("/exp", "<n>", "ganha experiência"),
            ("/ouro", "<n>", "ganha ouro"),
            ("/pontos", "<n>", "ganha pontos de atributo"),
            ("/itens", "<texto>", "procura itens pelo nome (mostra o id)"),
            ("/item", "<id ou nome> [qtd] [raro|epico|lendario]", "ganha o item (com raridade, se for equipamento)"),
            ("/item", "<categoria> [nível]", "ganha todos os itens da categoria: armas, armaduras, luvas, botas, elmos, escudos, aneis, amuletos, cintos (com nível: só os desse nível)"),
            ("/raridade", "<comum|raro|epico|lendario> [peça]", "muda a raridade do equipamento (peça: arma, armadura, luvas, botas, elmo, escudo, anel, amuleto, cinto ou tudo; padrão arma)"),
            ("/randomizar", "[peça]", "sorteia de novo os status (qualidade 0–99%) e o efeito lendário da peça (padrão arma; tudo = todas)"),
            ("/skill", "<id ou nome> [nível]", "aprende a skill (padrão: nível máximo)"),
            ("/skills", "", "aprende todas as skills da sua classe no nível máximo"),
            ("/classe", "[id ou nome]", "muda de classe (sem argumento: lista as classes)"),
            ("/evoluir", "", "passa para o próximo estágio da classe (sobe o nível se precisar)"),
            ("/full", "", "personagem full: último estágio, nível 100, tudo no máximo"),
            ("/cura", "", "enche HP e MP"),
            ("/deus", "", "liga/desliga: não leva dano, skills sem MP e sem recarga"),
            ("/invisivel", "", "liga/desliga: os monstros não veem você"),
            ("/velocidade", "<x>", "multiplica a velocidade de movimento (1 = normal, até 10)"),
            ("/monstros", "[texto]", "procura monstros pelo nome (mostra o id e o nível)"),
            ("/monstro", "<id ou nome> [qtd] [passivo] [parado] [forte|x5]", "cria monstros perto de você: passivo não ataca nem revida, parado não sai do lugar, forte = 3× vida e dano (x5, x10… escolhe o multiplicador)"),
            ("/matar", "[raio]", "derrota o alvo, ou todos os monstros no raio (padrão 10 m)"),
            ("/limpar", "", "esvazia o inventário"),
            ("/barra", "[0-5]", "acende lâmpadas da barra de combate (padrão: 5)"),
            ("/tecnicas", "", "aprende todas as técnicas do Artesão (decompor, juntar e desfazer pó)"),
            ("/materiais", "[qtd]", "ganha materiais de criação e de refino (padrão: 20 de cada)"),
            ("/consertar", "", "conserta todo o equipamento de graça"),
            ("/refinar", "[nível] [peça]", "refina o equipamento sem custo nem falha (padrão: +11 na arma; peça: arma, armadura, luvas, botas, elmo, escudo ou tudo)"),
        };

        public bool GmInvisible;

        /// <summary>Modo GM: liga/desliga o voo. Ao pousar num lugar sem chão, desce na casa livre mais perto.</summary>
        public string SetFlying(bool on)
        {
            var p = Player;
            if (p == null) return "";
            if (on && !p.C.GmOn) return "Voar é do modo GM (/gm).";
            p.Flying = on;
            if (on) { p.Path.Clear(); p.Target = null; p.PendingSkill = 0; return "Voando: anda por cima de tudo (tecla ' para pousar)."; }
            if (!Grid.Walkable(p.X, p.Z))
            {
                var cell = Grid.CellOf(p.X, p.Z);
                var n = Grid.NearestWalkable(cell.x, cell.y, 30);
                if (n.x < 0) n = Grid.NearestWalkableAnywhere(cell.x, cell.y);
                if (n.x >= 0) { var cc = Grid.CellCenter(n.x, n.y); p.X = cc.x; p.Z = cc.z; }
            }
            p.Y = Grid.HeightAt(p.X, p.Z);
            return "Pousou.";
        }

        static string Norm(string s)
        {
            var d = (s ?? "").ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (var ch in d) if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
            return sb.ToString();
        }

        static int ArgInt(string[] a, int i, int def)
            => i < a.Length && int.TryParse(a[i], out var v) ? v : def;

        static readonly Dictionary<string, string> GmSlots = new Dictionary<string, string>
        {
            ["arma"] = "weapon", ["armadura"] = "body", ["luvas"] = "arms", ["botas"] = "feet", ["elmo"] = "head", ["escudo"] = "shield",
            ["anel"] = "ring", ["amuleto"] = "amulet", ["cinto"] = "belt",
        };
        static readonly Dictionary<string, string> GmCategories = new Dictionary<string, string>
        {
            ["armas"] = "weapon", ["armaduras"] = "body", ["luvas"] = "arms", ["botas"] = "feet", ["elmos"] = "head", ["capacetes"] = "head",
            ["escudos"] = "shield", ["aneis"] = "ring", ["amuletos"] = "amulet", ["cintos"] = "belt",
        };

        /// <summary>Peças equipadas que um comando de GM pega ("tudo" = todas as que podem ter raridade).</summary>
        List<string> GmTargets(Character c, string which)
        {
            if (which == "tudo") return c.Equip.Keys.Where(k => LaxeLore.Core.Rules.Rarity.CanHave(Db.Item(c.Equip[k]))).ToList();
            var key = GmSlots.Keys.FirstOrDefault(k => k == which || k.StartsWith(which));
            if (key == null) return null;
            string slot = GmSlots[key];
            if (c.Equip.ContainsKey(slot)) return new List<string> { slot };
            var alt = c.Equip.Keys.FirstOrDefault(k => k.StartsWith(slot));   // anel 1/2, por exemplo
            return alt != null ? new List<string> { alt } : new List<string>();
        }

        /// <summary>Executa um comando de GM. Devolve as linhas para o chat (vazio se não for comando).</summary>
        public List<string> CmdGm(string line)
        {
            var o = new List<string>();
            var p = Player;
            if (p == null || string.IsNullOrWhiteSpace(line) || !line.StartsWith("/")) return o;
            var parts = line.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string cmd = Norm(parts[0]);
            var a = parts.Skip(1).ToArray();
            string rest = string.Join(" ", a);
            var c = p.C;
            if (cmd == "/gm")
            {
                c.GmOn = !c.GmOn;
                if (c.GmOn)
                {
                    o.Add("Modo GM ligado. CTRL segurado: corre 4× mais rápido. Tecla ': voar. Comandos:");
                    foreach (var (k, args, help) in GmHelp) o.Add($"{k} {args} — {help}".Replace("  ", " "));
                }
                else
                {
                    p.God = false; p.GmSpeed = 1f; p.GmBoost = false; GmInvisible = false; if (p.HiddenT > 1e6f) p.HiddenT = 0;
                    if (p.Flying) SetFlying(false);
                    o.Add("Modo GM desligado.");
                }
                Emit(EvType.Stats, p.Id);
                return o;
            }
            if (!c.GmOn)
            {
                o.Add("Comandos de GM: digite /gm para entrar no modo GM.");
                return o;
            }
            switch (cmd)
            {
                case "/voar":
                    o.Add(SetFlying(!p.Flying));
                    break;

                case "/taxaexp":
                {
                    if (a.Length > 0 && float.TryParse(a[0].Replace(',', '.').TrimStart('x', 'X'), NumberStyles.Float, CultureInfo.InvariantCulture, out var em))
                        c.ExpMult = Math.Max(0.1f, Math.Min(1000f, em));
                    o.Add($"EXP dos monstros ×{c.ExpMult:0.##} (por cima da taxa do jogo, ×{Db.ExpRate(c.Level):0.#} no nível {c.Level}).");
                    break;
                }

                case "/ajuda": case "/help":
                    o.Add("Comandos de GM:");
                    foreach (var (k, args, help) in GmHelp) o.Add($"{k} {args} — {help}".Replace("  ", " "));
                    break;

                case "/mapas":
                    foreach (var m in Db.Maps.Values.OrderBy(m => m.GmOnly).ThenBy(m => m.Id))
                        o.Add($"{m.Id}  {m.Name}{(m.GmOnly ? "  [GM]" : "")}{(m.Id == Map.Id ? "  ← você" : "")}");
                    break;

                case "/ir":
                {
                    if (a.Length == 0) { o.Add("Use: /ir <mapa> [x y]  (veja /mapas)"); break; }
                    bool hasXY = a.Length >= 3 && int.TryParse(a[a.Length - 2], out _) && int.TryParse(a[a.Length - 1], out _);
                    string q = hasXY ? string.Join(" ", a.Take(a.Length - 2)) : rest;
                    var map = int.TryParse(q, out int mid) && Db.Maps.TryGetValue(mid, out var mm) ? mm
                              : Db.Maps.Values.OrderBy(m => m.Id).FirstOrDefault(m => Norm(m.Name).Contains(Norm(q)) || Norm(m.Folder).Contains(Norm(q)));
                    if (map == null) { o.Add($"Mapa \"{q}\" não encontrado (veja /mapas)."); break; }
                    float x = -1, z = 1;
                    if (hasXY) { var cc = Grid.CellCenter(ArgInt(a, a.Length - 2, 0), ArgInt(a, a.Length - 1, 0)); x = cc.x; z = cc.z; }
                    else if (map.Port != null) { var cc = Grid.CellCenter(map.Port.ArrivalX, map.Port.ArrivalY); x = cc.x; z = cc.z; }
                    else if (map.Entry != null && map.Entry.Length == 2) { var cc = Grid.CellCenter(map.Entry[0], map.Entry[1]); x = cc.x; z = cc.z; }
                    else if (map.Id == c.Class(Db)?.StartMap) { var cls = c.Class(Db); var cc = Grid.CellCenter(cls.StartX, cls.StartY); x = cc.x; z = cc.z; }
                    if (map.Id == Map.Id && x >= 0) { Teleport(p, x, z); o.Add($"Teletransportado em {map.Name}."); break; }
                    c.MapId = map.Id; c.X = x; c.Z = z; c.Hp = p.Hp; c.Mp = p.Mp;
                    Emit(EvType.Travel, p.Id, value: map.Id);
                    o.Add($"Indo para {map.Name}...");
                    break;
                }

                case "/tp":
                {
                    if (a.Length < 2 || !int.TryParse(a[0], out int cx) || !int.TryParse(a[1], out int cy)) { o.Add("Use: /tp <x> <y>"); break; }
                    var cc = Grid.CellCenter(cx, cy);
                    if (!Grid.Walkable(cc.x, cc.z))
                    {
                        var n = Grid.NearestWalkable(cx, cy, 40);
                        if (n.x < 0) { o.Add("Não há chão andável perto dessa célula."); break; }
                        cc = Grid.CellCenter(n.x, n.y); cx = n.x; cy = n.y;
                    }
                    Teleport(p, cc.x, cc.z);
                    o.Add($"Teletransportado para ({cx}, {cy}).");
                    break;
                }

                case "/pos":
                {
                    var cell = Grid.CellOf(p.X, p.Z);
                    o.Add($"{Map.Name} ({Map.Id}) — célula {cell.x} {cell.y}, metros {p.X:0.0} {-p.Z:0.0}");
                    break;
                }

                case "/npcs":
                    foreach (var n in Entities.Values.OfType<NpcEntity>().Where(n => rest == "" || Norm(n.Def.Name + " " + n.Def.Title).Contains(Norm(rest))).OrderBy(n => n.Def.Name))
                    {
                        var cell = Grid.CellOf(n.X, n.Z);
                        o.Add($"{n.Def.Name} <{n.Def.Title}>  célula {cell.x} {cell.y}");
                    }
                    if (o.Count == 0) o.Add("Nenhum NPC.");
                    break;

                case "/npc":
                {
                    var n = Entities.Values.OfType<NpcEntity>().FirstOrDefault(x => Norm(x.Def.Name + " " + x.Def.Title).Contains(Norm(rest)));
                    if (n == null || rest == "") { o.Add("NPC não encontrado neste mapa (veja /npcs)."); break; }
                    Teleport(p, n.X + 1.5f, n.Z + 1.5f);
                    o.Add($"Ao lado de {n.Def.Name}.");
                    break;
                }

                case "/nivel":
                {
                    int lv = Math.Max(1, Math.Min(Db.MaxLevel, ArgInt(a, 0, c.Level)));
                    int diff = lv - c.Level;
                    if (diff > 0) c.Points += diff * (c.Class(Db)?.PointsPerLevel ?? 5);
                    c.Level = lv; c.Exp = 0;
                    Recalc(p); p.Hp = p.Sheet.MaxHp; p.Mp = p.Sheet.MaxMp;
                    Emit(EvType.LevelUp, p.Id, value: lv, fx: "42108210");
                    o.Add($"Nível {lv}." + (diff > 0 ? $" (+{diff * (c.Class(Db)?.PointsPerLevel ?? 5)} pontos)" : ""));
                    break;
                }

                case "/exp":
                {
                    int ups = c.AddExp(Db, ArgInt(a, 0, 0));
                    if (ups > 0) { Recalc(p); p.Hp = p.Sheet.MaxHp; p.Mp = p.Sheet.MaxMp; Emit(EvType.LevelUp, p.Id, value: c.Level, fx: "42108210"); }
                    o.Add($"EXP adicionada. Nível {c.Level}.");
                    break;
                }

                case "/ouro":
                    c.Gold += ArgInt(a, 0, 0);
                    o.Add($"Ouro: {c.Gold}.");
                    break;

                case "/pontos":
                    c.Points += ArgInt(a, 0, 0);
                    o.Add($"Pontos livres: {c.Points} (tecla C).");
                    break;

                case "/itens":
                {
                    if (rest == "") { o.Add("Use: /itens <texto>"); break; }
                    var found = Db.Items.Values.Where(i => Norm(i.Name).Contains(Norm(rest)) || i.Id == rest).OrderBy(i => i.ReqLevel).ThenBy(i => i.Id).ToList();
                    foreach (var i in found.Take(25)) o.Add($"{i.Id}  {i.Name}  (nível {i.ReqLevel}, {i.Kind})");
                    o.Add(found.Count == 0 ? "Nenhum item." : found.Count > 25 ? $"... {found.Count} no total; refine a busca." : $"{found.Count} item(ns).");
                    break;
                }

                case "/item":
                {
                    if (a.Length == 0) { o.Add("Use: /item <id ou nome> [qtd] [raro|epico|lendario]  ou  /item <categoria> [nível]"); break; }
                    // categoria inteira: /item armaduras [nível]
                    if (GmCategories.TryGetValue(Norm(a[0]), out var catSlot))
                    {
                        int lvF = a.Length > 1 && int.TryParse(a[1], out int lf) ? lf : -1;
                        var list = Db.Items.Values.Where(i => i.Slot == catSlot && (lvF < 0 || i.ReqLevel == lvF)).OrderBy(i => i.ReqLevel).ThenBy(i => i.Id).ToList();
                        if (list.Count == 0) { o.Add("Nenhum item nessa categoria" + (lvF >= 0 ? $" no nível {lvF}." : ".")); break; }
                        int gotN = 0;
                        foreach (var it2 in list) { if (c.Give(Db, it2.Id) != "") break; gotN++; }
                        Emit(EvType.Inventory, p.Id);
                        o.Add($"Recebeu {gotN} de {list.Count} itens ({a[0]})." + (gotN < list.Count ? " Inventário cheio: use /limpar e repita com o nível (/item " + a[0] + " <nível>)." : ""));
                        break;
                    }
                    // raridade (PROJETO): última palavra raro/épico/lendário (lendário de arma: efeito sorteado)
                    int rtier = 0;
                    if (a.Length > 1)
                    {
                        string lw = Norm(a[a.Length - 1]);
                        rtier = lw == "raro" ? 1 : lw == "epico" ? 2 : lw == "lendario" ? 3 : 0;
                        if (rtier > 0) { a = a.Take(a.Length - 1).ToArray(); rest = string.Join(" ", a); }
                    }
                    int qty = a.Length > 1 && int.TryParse(a[a.Length - 1], out int qn) ? Math.Max(1, Math.Min(60, qn)) : 1;
                    string q = a.Length > 1 && int.TryParse(a[a.Length - 1], out _) && Db.Item(rest) == null ? string.Join(" ", a.Take(a.Length - 1)) : rest;
                    var it = Db.Item(q) ?? Db.Items.Values.Where(i => Norm(i.Name) == Norm(q)).FirstOrDefault()
                             ?? Db.Items.Values.Where(i => Norm(i.Name).Contains(Norm(q))).OrderBy(i => i.Name.Length).FirstOrDefault();
                    if (it == null) { o.Add($"Item \"{q}\" não encontrado (use /itens)."); break; }
                    int got = 0;
                    for (int k = 0; k < qty; k++)
                    {
                        string gid = it.Id;
                        if (rtier > 0 && Rarity.CanHave(it)) gid = Rarity.With(gid, rtier, rtier == 3 && it.Slot == "weapon" ? Rng.Next(Rarity.Effects.Length) : -1);
                        if (c.Give(Db, gid) == "") got++;
                    }
                    Emit(EvType.Inventory, p.Id);
                    o.Add(got > 0 ? $"Recebeu {got}× {it.Name} ({it.Id})." : "Inventário cheio.");
                    break;
                }

                case "/skill":
                {
                    if (a.Length == 0) { o.Add("Use: /skill <id ou nome> [nível]"); break; }
                    int lvArg = a.Length > 1 && int.TryParse(a[a.Length - 1], out int ln) ? ln : 0;
                    string q = lvArg > 0 ? string.Join(" ", a.Take(a.Length - 1)) : rest;
                    var s = int.TryParse(q, out int sid) && Db.Skills.TryGetValue(sid, out var sd) ? sd
                            : c.AvailableSkills(Db).FirstOrDefault(x => Norm(x.Name).Contains(Norm(q)))
                              ?? Db.Skills.Values.FirstOrDefault(x => Norm(x.Name).Contains(Norm(q)));
                    if (s == null) { o.Add($"Skill \"{q}\" não encontrada."); break; }
                    int lv = lvArg > 0 ? Math.Min(lvArg, s.MaxLevel) : s.MaxLevel;
                    c.Skills[s.Id] = lv;
                    if (!s.IsPassive && !c.Hotbar.Contains("skill:" + s.Id))
                        for (int i = 0; i < Character.HotbarSize; i++) if (string.IsNullOrEmpty(c.Hotbar[i])) { c.Hotbar[i] = "skill:" + s.Id; break; }
                    Recalc(p);
                    o.Add($"{s.Name} nível {lv}." + (c.AvailableSkills(Db).Any(x => x.Id == s.Id) ? "" : " (não é da sua classe: pode não funcionar direito)"));
                    break;
                }

                case "/skills":
                {
                    int n = 0;
                    foreach (var s in c.AvailableSkills(Db)) { c.Skills[s.Id] = s.MaxLevel; n++; }
                    Recalc(p);
                    o.Add($"{n} skills no nível máximo (janela K; arraste para a barra).");
                    break;
                }

                case "/classe":
                {
                    if (a.Length == 0)
                    {
                        foreach (var cl in Db.Classes.Values.OrderBy(x => x.Id)) o.Add($"{cl.Id}  {cl.Name} (estágio {cl.Tier})");
                        break;
                    }
                    var cd = int.TryParse(rest, out int cid) && Db.Classes.TryGetValue(cid, out var cx2) ? cx2
                             : Db.Classes.Values.FirstOrDefault(x => Norm(x.Name) == Norm(rest)) ?? Db.Classes.Values.FirstOrDefault(x => Norm(x.Name).Contains(Norm(rest)));
                    if (cd == null) { o.Add("Classe não encontrada (use /classe sem argumento)."); break; }
                    c.ClassId = cd.Id;
                    c.Repair(Db);
                    AfterEquip(p);
                    o.Add($"Agora é {cd.Name}. As skills que não são da classe nova foram ajustadas.");
                    break;
                }

                case "/evoluir":
                {
                    var next = c.NextClass(Db);
                    if (next == null) { o.Add("Já está no último estágio."); break; }
                    c.Level = Math.Max(c.Level, ClassDef.PromoteLevel(next.Tier));
                    var why = c.Promote(Db);
                    Recalc(p);
                    o.Add(why == "" ? $"Evoluiu para {c.Class(Db).Name} (nível {c.Level})." : why);
                    break;
                }

                case "/full":
                    FullCharacter.Apply(Db, c);
                    Recalc(p); p.Hp = p.Sheet.MaxHp; p.Mp = p.Sheet.MaxMp;
                    AfterEquip(p);
                    Emit(EvType.Inventory, p.Id);
                    o.Add($"Personagem full: {c.Class(Db).Name}, nível {c.Level}.");
                    break;

                case "/cura":
                    if (p.Dead) Revive(p);
                    p.Hp = p.Sheet.MaxHp; p.Mp = p.Sheet.MaxMp;
                    o.Add("HP e MP cheios.");
                    break;

                case "/deus":
                    p.God = !p.God;
                    if (p.God) p.Cooldowns.Clear();
                    o.Add(p.God ? "Modo deus ligado: sem dano, sem custo de MP e sem recarga." : "Modo deus desligado.");
                    break;

                case "/invisivel":
                    GmInvisible = !GmInvisible;
                    p.HiddenT = GmInvisible ? float.MaxValue : 0;
                    if (GmInvisible) foreach (var m in Entities.Values.OfType<MonsterEntity>()) if (m.State == "chase") m.State = "return";
                    o.Add(GmInvisible ? "Invisível: os monstros não veem você (atacar não revela)." : "Visível de novo.");
                    break;

                case "/velocidade":
                {
                    float v = a.Length > 0 && float.TryParse(a[0].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : 1f;
                    p.GmSpeed = Math.Max(0.2f, Math.Min(10f, v));
                    o.Add($"Velocidade ×{p.GmSpeed:0.##}.");
                    break;
                }

                case "/monstros":
                {
                    var found = Db.Monsters.Values.Where(m => rest == "" || Norm(m.Name).Contains(Norm(rest)) || m.Id == rest)
                                  .OrderBy(m => m.Level).ThenBy(m => m.Id).ToList();
                    foreach (var m in found.Take(30)) o.Add($"{m.Id}  {m.Name}  (nível {m.Level})");
                    o.Add(found.Count > 30 ? $"... {found.Count} no total; refine a busca." : $"{found.Count} monstro(s).");
                    break;
                }

                case "/monstro":
                {
                    if (a.Length == 0) { o.Add("Use: /monstro <id ou nome> [qtd] [passivo] [parado] [forte|x5]"); break; }
                    // modos (em qualquer ordem depois do nome): passivo, parado, forte [N]
                    bool passive = false, fixedPos = false; float power = 1;
                    var words = new List<string>();
                    int qty = 1;
                    for (int w = 0; w < a.Length; w++)
                    {
                        string t = Norm(a[w]);
                        if (t == "passivo" || t == "pacifico" || t == "manso") passive = true;
                        else if (t == "parado" || t == "fixo") fixedPos = true;
                        else if (t.StartsWith("forte") || (t.Length > 1 && (t[0] == 'x' || t[0] == '×') && char.IsDigit(t[1])))
                        {
                            string num = t.StartsWith("forte") ? t.Substring(5).TrimStart('x', '×') : t.Substring(1);
                            power = num != "" && float.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out var pw) ? Math.Clamp(pw, 1, 50) : 3;
                        }
                        else words.Add(a[w]);
                    }
                    if (words.Count > 1 && int.TryParse(words[words.Count - 1], out int qn)) { qty = Math.Max(1, Math.Min(30, qn)); words.RemoveAt(words.Count - 1); }
                    string q = string.Join(" ", words);
                    var def = Db.Monsters.TryGetValue(q, out var md) ? md
                              : Db.Monsters.Values.Where(m => Norm(m.Name).Contains(Norm(q))).OrderBy(m => m.Level).FirstOrDefault();
                    if (def == null) { o.Add($"Monstro \"{q}\" não encontrado (use /monstros)."); break; }
                    var zone = new SpawnDef { MonsterId = def.Id, Count = qty, Respawn = 1000000, X1 = p.X - 3, X2 = p.X + 3, Z1 = p.Z - 3, Z2 = p.Z + 3 };
                    for (int k = 0; k < qty; k++)
                    {
                        var m = SpawnMonster(zone);
                        m.Passive = passive; m.Fixed = fixedPos;
                        if (power != 1)
                        {
                            m.Sheet.MaxHp = (float)Math.Round(m.Sheet.MaxHp * power); m.Hp = m.Sheet.MaxHp;
                            m.Sheet.DmgMin = (float)Math.Round(m.Sheet.DmgMin * power); m.Sheet.DmgMax = (float)Math.Round(m.Sheet.DmgMax * power);
                            NetMonsterState(m);
                        }
                    }
                    var modes = new List<string>();
                    if (passive) modes.Add("passivo"); if (fixedPos) modes.Add("parado"); if (power != 1) modes.Add($"forte ×{power:0.#}");
                    o.Add($"{qty}× {def.Name} (nível {def.Level}) criado(s){(modes.Count > 0 ? " — " + string.Join(", ", modes) : "")}.");
                    break;
                }

                case "/matar":
                {
                    float r = a.Length > 0 && float.TryParse(a[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var rr) ? rr : 10f;
                    var list = a.Length == 0 && p.Target is MonsterEntity t && !t.Dead ? new List<MonsterEntity> { t }
                               : Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead && m.Dist(p) <= r).ToList();
                    foreach (var m in list) KillMonster(p, m);
                    o.Add($"{list.Count} monstro(s) derrotado(s).");
                    break;
                }

                case "/barra":
                {
                    int n = parts.Length > 1 && int.TryParse(parts[1], out var bn) ? Math.Clamp(bn, 0, 5) : 5;
                    p.Gauge = n * GaugePerLamp;
                    Emit(EvType.Gauge, p.Id, value: p.Lamps);
                    o.Add($"Barra de combate: {n} lâmpadas.");
                    break;
                }

                case "/tecnicas":
                    foreach (var r in Db.Recipes.Values.Where(r => r.IsTechnique)) c.CraftTechs.Add(r.Id);
                    o.Add("Técnicas do Artesão aprendidas.");
                    break;

                case "/materiais":
                {
                    int q = parts.Length > 1 && int.TryParse(parts[1], out var mq) ? Math.Clamp(mq, 1, 250) : 20;
                    var ids = Db.Items.Keys.Where(k => k.StartsWith("531") || k.StartsWith("5151") || k.StartsWith("314")).OrderBy(k => k).ToList();
                    int given = 0;
                    foreach (var id in ids)
                        for (int k = 0; k < q; k++) { if (c.Give(Db, id) != "") break; given++; }
                    Emit(EvType.Inventory, p.Id);
                    o.Add($"Ganhou {given} materiais ({ids.Count} tipos; o inventário pode ter enchido).");
                    break;
                }

                case "/raridade":
                {
                    string[] names = { "comum", "raro", "epico", "lendario" };
                    int tierR = a.Length > 0 ? Array.IndexOf(names, Norm(a[0])) : -1;
                    if (tierR < 0) { o.Add("Use: /raridade <comum|raro|epico|lendario> [peça]"); break; }
                    var targets = GmTargets(c, a.Length > 1 ? Norm(a[1]) : "arma");
                    if (targets == null) { o.Add("Peça: arma, armadura, luvas, botas, elmo, escudo, anel, amuleto, cinto ou tudo."); break; }
                    int done = 0;
                    foreach (var slot in targets)
                    {
                        var it = Db.Item(c.Equip[slot]);
                        if (!LaxeLore.Core.Rules.Rarity.CanHave(it)) continue;
                        int fx = tierR == 3 && it.Slot == "weapon" ? Rng.Next(LaxeLore.Core.Rules.Rarity.Effects.Length) : -1;
                        c.Equip[slot] = LaxeLore.Core.Rules.Rarity.With(c.Equip[slot], tierR, fx, tierR > 0 ? Rng.Next(100) : -1);
                        o.Add($"{it.Name}: {LaxeLore.Core.Rules.Rarity.Names[tierR]}.");
                        done++;
                    }
                    if (done == 0) { o.Add("Nada equipado nessa peça."); break; }
                    Recalc(p);
                    Emit(EvType.Inventory, p.Id); Emit(EvType.Stats, p.Id);
                    break;
                }

                case "/randomizar":
                {
                    var targets = GmTargets(c, a.Length > 0 ? Norm(a[0]) : "arma");
                    if (targets == null) { o.Add("Peça: arma, armadura, luvas, botas, elmo, escudo, anel, amuleto, cinto ou tudo."); break; }
                    int done = 0;
                    foreach (var slot in targets)
                    {
                        var it = Db.Item(c.Equip[slot]);
                        var (tierN, fxN) = LaxeLore.Core.Rules.Rarity.Of(c.Equip[slot]);
                        if (it == null) continue;
                        if (tierN <= 0) { o.Add($"{it.Name} é comum (sem bônus): mude antes com /raridade."); continue; }
                        if (tierN == 3 && it.Slot == "weapon") fxN = Rng.Next(LaxeLore.Core.Rules.Rarity.Effects.Length);
                        int q = Rng.Next(100);
                        c.Equip[slot] = LaxeLore.Core.Rules.Rarity.With(c.Equip[slot], tierN, fxN, q);
                        o.Add($"{it.Name}: qualidade {q}%" + (tierN == 3 && fxN >= 0 ? $", ★ {LaxeLore.Core.Rules.Rarity.Effects[fxN].name}" : "") + ".");
                        done++;
                    }
                    if (done == 0 && o.Count == 0) o.Add("Nada equipado nessa peça.");
                    Recalc(p);
                    Emit(EvType.Inventory, p.Id); Emit(EvType.Stats, p.Id);
                    break;
                }

                case "/refinar":
                {
                    int lvl = Math.Clamp(ArgInt(a, 0, LaxeLore.Core.Rules.Intensify.MaxLevel), 0, LaxeLore.Core.Rules.Intensify.MaxLevel);
                    string which = a.Length > 1 ? Norm(a[1]) : "arma";
                    var slots = new Dictionary<string, string> { ["arma"] = "weapon", ["armadura"] = "body", ["luvas"] = "arms", ["botas"] = "feet", ["elmo"] = "head", ["escudo"] = "shield" };
                    var targets = which == "tudo" ? slots.Values.ToList() : slots.TryGetValue(which, out var sl) ? new List<string> { sl } : null;
                    if (targets == null) { o.Add("Peça: arma, armadura, luvas, botas, elmo, escudo ou tudo."); break; }
                    int done = 0;
                    foreach (var slot in targets)
                    {
                        if (!c.Equip.TryGetValue(slot, out var eid)) continue;
                        var it = Db.Item(eid);
                        var types = LaxeLore.Core.Rules.Intensify.TypesFor(it);
                        if (types.Count == 0) continue;
                        var (_, _, cur) = LaxeLore.Core.Rules.Intensify.Parse(eid);
                        int ty = types.Contains(cur) ? cur : types[0];
                        c.Equip[slot] = LaxeLore.Core.Rules.Intensify.Make(eid, lvl, ty);
                        o.Add($"{it.Name} +{lvl} ({Db.RefineTypes[ty].Name}).");
                        done++;
                    }
                    if (done == 0) { o.Add("Nada equipado nessa peça para refinar."); break; }
                    Recalc(p);
                    Emit(EvType.Inventory, p.Id); Emit(EvType.Stats, p.Id);
                    break;
                }

                case "/consertar":
                    foreach (var slot in c.Equip.Keys.ToList())
                    {
                        var (_, max) = LaxeLore.Core.Rules.ItemRef.Durability(Db, c.Equip[slot]);
                        if (max > 0) c.Equip[slot] = LaxeLore.Core.Rules.ItemRef.WithDurability(Db, c.Equip[slot], max);
                        Emit(EvType.Durability, p.Id, text: slot, value: 0);
                    }
                    Recalc(p);
                    Emit(EvType.Inventory, p.Id); Emit(EvType.Stats, p.Id);
                    o.Add("Equipamento consertado.");
                    break;

                case "/limpar":
                    c.Inventory.Clear();
                    Emit(EvType.Inventory, p.Id);
                    o.Add("Inventário vazio.");
                    break;

                default:
                    o.Add($"Comando desconhecido: {parts[0]}. Digite /ajuda.");
                    break;
            }
            Emit(EvType.Stats, p.Id);
            return o;
        }

        void Teleport(PlayerEntity p, float x, float z)
        {
            p.Path.Clear(); p.Target = null; p.PendingSkill = 0;
            if (p.Action != "dead") p.Action = "idle";
            p.X = x; p.Z = z; p.Y = Grid.HeightAt(x, z);
        }
    }
}
