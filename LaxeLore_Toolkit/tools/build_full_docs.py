#!/usr/bin/env python3
"""Documentação completa do LaxeLore (docs/DOCUMENTACAO.md + página HTML com as imagens).

Uso (na pasta LaxeLore):
    (cd core/tests && dotnet run -- ../.. --docdump /tmp/dump.json && dotnet run -- ../.. --catalog /tmp/cat.json)
    python3 ../LaxeLore_Toolkit/tools/build_full_docs.py /tmp/dump.json /tmp/cat.json . [pasta_html]

Separa sempre o que veio do LaxeLore original (clientes de 2007 e dez/2008) do que foi feito no projeto.
"""
import collections
import json
import os
import re
import shutil
import sys

dump = json.load(open(sys.argv[1], encoding="utf-8"))
cat = json.load(open(sys.argv[2], encoding="utf-8"))
root = sys.argv[3]
html_dir = sys.argv[4] if len(sys.argv) > 4 else None
items = json.load(open(os.path.join(root, "data/items.json"), encoding="utf-8"))
cat = cat if isinstance(cat, list) else list(cat.values())

O, N, M = "🟦 ORIGINAL", "🟧 NOSSO", "🟪 MISTO"
L = []   # linhas do markdown
w = L.append


def table(head, rows):
    w("| " + " | ".join(head) + " |")
    w("|" + "---|" * len(head))
    for r in rows:
        w("| " + " | ".join(str(x).replace("|", "/") for x in r) + " |")
    w("")


def img(path, alt=""):
    if not os.path.exists(os.path.join(root, "docs", path)):
        return
    w(f"![{alt}]({path})")
    w("")


def origin_item(iid):
    it = items.get(iid, {})
    if it.get("projeto") == "highlevel":
        return N
    ko = it.get("name_ko", "")
    if not ko:
        return N
    if re.match(r"^[A-Za-z]+\d*_\d+_\d+$", ko):
        return M
    return O


KIND_PT = {"one-hand sword": "Espada de uma mão", "two-hand sword": "Espada de duas mãos", "one-hand axe": "Machado de uma mão",
           "two-hand axe": "Machado de duas mãos", "one-hand mace": "Maça", "two-hand hammer": "Martelo de duas mãos", "claw": "Garra",
           "scythe": "Foice", "javelin": "Lança/dardo", "bow": "Arco", "staff": "Cajado", "shield": "Escudo", "armor": "Armadura",
           "light armor": "Armadura leve", "robe": "Robe", "gauntlet": "Manopla", "glove": "Luvas (robe)", "light gloves": "Luvas leves",
           "sabaton": "Sabatons", "boots": "Botas (robe)", "light boots": "Botas leves", "circlet": "Tiara", "belt": "Cinto",
           "ring": "Anel", "amulet": "Amuleto", "sheltom": "Sheltom", "gem": "Gema de refino", "summon crystal": "Cristal de invocação",
           "elixir": "Elixir", "scroll": "Pergaminho"}
CLS = {1: "Fighter", 2: "Mechanician", 3: "Blade Runner", 4: "Ranger", 5: "Knight", 6: "Atalanta", 7: "Magician", 8: "Priest"}

# ============================================================================ capa
w("# LaxeLore — documentação completa do projeto")
w("")
w("Remake do **LaxeLore** (MMORPG coreano derivado do *Priston Tale*) em **Godot 4.4 .NET**, com núcleo em C# separado "
  "da interface, servidor online próprio e um kit de ferramentas que converte o cliente original. Este documento junta "
  "tudo o que existe no projeto: classes, progressão do nível 1 ao 100, mundo, monstros, itens, sistemas, online, "
  "comandos de GM, visual e ferramentas — sempre separando o que é do jogo original do que nós criamos.")
w("")
w("## Legenda de origem")
w("")
table(["Marca", "Significado"], [
    [O, "veio do LaxeLore original: cliente coreano de dez/2008 (v1.0.337, \"LaxeLore-Big\") ou o instalador de 2007. Modelos, texturas, tabelas, textos, sons, mapas, interface"],
    [N, "criado no projeto (marcado PROJETO no código): regras que o cliente não tinha (o servidor original não existe), conteúdo acima do nível 40, sistemas novos, visual novo"],
    [M, "arte ou dados do original com regras nossas (ex.: variantes de item que o cliente trazia sem nome, nível nem preço; monstros com atributos estimados)"],
])
w("O cliente original **não tem servidor**: drops, fórmulas de dano, regras de missão, IA dos monstros e tudo o que o "
  "servidor decidia foram recriados (docs/FORMULAS.md). O jogo de 2008 terminava no nível 40; do 40 ao 100 é conteúdo nosso.")
w("")

# ============================================================================ resumo
items_tot = len(items)
by_origin = collections.Counter(origin_item(i) for i in items)
mons = dump["monsters"]
mon_orig = collections.Counter("elite" if m["elite"] else ("dummy" if m["dummy"] else "orig") for m in mons)
attrs_src = collections.Counter()
mjson = json.load(open(os.path.join(root, "data/monsters.json"), encoding="utf-8"))
for k, v in mjson.items():
    attrs_src[v.get("attrs_source", "?")] += 1
quests = dump["quests"]
q_ours = [q for q in quests if 19000 <= q["id"] < 20000]
w("## Resumo: original × nosso")
w("")
table(["Área", "Original", "Nosso", "Números"], [
    ["Classes", "8 classes, 5 estágios (nomes de 2007/2008), evolução nos níveis 20/40/60/80 (tabela Promotion)", "cores e peças de armadura por classe, Blade Runner com duas garras", "8 classes × 5 estágios = 40"],
    ["Skills", "86 de 2008 (SkillBase) + as de 2007 dos estágios 3–5", "barra de combate (2008, regras nossas), Basic Combination e Pet Control funcionando", f"{sum(len(c['skills']) for c in dump['classes'])} skills de classe"],
    ["Mundo", "6 mapas de 2008 (terreno, objetos, céu, luz, minimapa, música), 172 NPCs, 4 portos", "8 zonas de nível alto (40–100) em terrenos sem uso do cliente, rotas de navio novas, luzes à noite, grama viva, clima", f"{len(dump['maps'])} mapas/zonas"],
    ["Monstros", f"146 tipos com modelo e animação; {attrs_src.get('original', 0)} com atributos do cliente", f"{mon_orig['elite']} elites (40–100); {attrs_src.get('estimado', 0)} com atributos estimados pelo nível", f"{len(mons)} definições"],
    ["Itens", f"{by_origin[O]} itens do cliente (nomes traduzidos)", f"{by_origin[N]} itens novos (linhas do 40 ao 100, elixires, pergaminhos, cristais, gemas, armas inéditas)", f"{items_tot} itens; {by_origin[M]} variantes de arte original com status nossos"],
    ["Missões", f"{len(quests) - len(q_ours)} missões de 2008 (Quest, QuestContent, NPCDialog), textos traduzidos", f"{len(q_ours)} missões de coleta (Rachel) + exame de evolução ligado às classes sem exame", f"{len(quests)} missões"],
    ["Interface", "janelas do GameUI.UID de 2008 (todas as que o jogo usa)", "dicas, tooltips, raridades, combinação, ajustes de layout", ""],
    ["Servidor/online", "—", "servidor .NET inteiro: mapas compartilhados, grupo, troca, clã, amigos, chat, duelo, PK", ""],
    ["Regras", "tabelas (EXP, refino, criação, conjuntos)", "fórmulas de combate, drops, desgaste, chances de refino, curva de EXP, balanceamento", "data/balance.json"],
])

# ============================================================================ classes
w("## Classes")
w("")
w(f"{O} As 8 classes e os 5 estágios. Evolução: 1ª no nível 20 (exame do mestre da classe em Mioden), depois 40, 60 e 80. "
  f"{N} Fighter, Blade Runner, Ranger, Magician e Priest usam as skills de 2008 nos estágios 1–2 e as de 2007 do 3º ao 5º; "
  "Mechanician, Knight e Atalanta ficam com as de 2007 + as passivas de 2008 (o cliente de 2008 não tem skills novas para elas).")
w("")
rows = []
for c in dump["classes"]:
    sk = c["skills"]
    rows.append([CLS[c["base"]], " → ".join(c["tiers"]), c["tribe"], "/".join(map(str, c["attrs"])),
                 f"{sum(1 for s in sk if s['era'] == 2008)} de 2008 + {sum(1 for s in sk if s['era'] == 2007)} de 2007"])
table(["Classe", "Estágios (1º → 5º)", "Tribo", "FOR/VIT/AGI/ESP/SAÚ inicial", "Skills"], rows)
img("img/doc/classes.jpg", "As 8 classes no começo e no último estágio")
for c in dump["classes"]:
    w(f"### {CLS[c['base']]}")
    w("")
    table(["Skill", "Estágio", "Tipo", "Origem", "Nível exigido", "Nível máx."],
          [[s["name"], s["tier"], s["type"], f"{O} ({s['era']})", s["req"], s["max"]] for s in c["skills"]])

# ============================================================================ progressão
w("## Progressão do nível 1 ao 100")
w("")
w(f"{N} Curva de EXP: a tabela USEREXPERIENCE de 2008 ({O}) com um multiplicador por nível (data/balance.json, ×3 no "
  "começo até ×130 no 100). Fazendo as missões, são cerca de 6.300 monstros do 1 ao 100. O comando de GM /taxaexp multiplica por cima.")
w("")
bands = [(1, 10), (11, 20), (21, 30), (31, 40), (41, 50), (51, 60), (61, 70), (71, 80), (81, 90), (91, 100)]
maps = dump["maps"]
monby = {m["id"]: m for m in mons}
eq_kinds = {"one-hand sword", "two-hand sword", "one-hand axe", "two-hand axe", "one-hand mace", "two-hand hammer", "claw", "scythe",
            "javelin", "bow", "staff", "armor", "light armor", "robe", "shield"}
rows = []
for a, b in bands:
    where = []
    for mp in maps:
        if mp["gm_only"]:
            continue
        lv = [monby[s["id"]]["level"] for s in mp["spawns"] if s["id"] in monby and not monby[s["id"]]["dummy"]]
        if lv and any(a <= x <= b for x in lv):
            where.append(f"{mp['name']}{' (zona ' + str(mp['min_level']) + '+)' if mp['high_zone'] else ''}")
    gear = sorted({x["name"].split(" (")[0] for x in cat if x["kind"] in ("armor", "light armor", "robe") and a <= x["lvl"] <= b})
    qn = [q for q in quests if a <= max(1, q["level"]) <= b]
    tier = 1 if a < 20 else 2 if a < 40 else 3 if a < 60 else 4 if a < 80 else 5
    rows.append([f"{a}–{b}", f"{tier}º", "; ".join(where) or "—", ", ".join(gear[:6]) + ("…" if len(gear) > 6 else ""), len(qn),
                 O if b <= 40 else N])
table(["Níveis", "Estágio", "Onde caçar", "Armaduras da faixa", "Missões", "Origem do conteúdo"], rows)
w("EXP por nível (necessária para o próximo nível e o multiplicador dos monstros):")
w("")
ex = dump["exp"]
table(["Nível", "EXP", "×", "Nível", "EXP", "×", "Nível", "EXP", "×"],
      [[ex[i]["level"], f"{ex[i]['need']:,}".replace(",", "."), f"{ex[i]['rate']:.0f}",
        ex[i + 33]["level"], f"{ex[i + 33]['need']:,}".replace(",", "."), f"{ex[i + 33]['rate']:.0f}",
        ex[i + 66]["level"] if i + 66 < len(ex) else "", f"{ex[i + 66]['need']:,}".replace(",", ".") if i + 66 < len(ex) else "",
        f"{ex[i + 66]['rate']:.0f}" if i + 66 < len(ex) else ""] for i in range(33)])

# ============================================================================ mundo
w("## Mundo: mapas e zonas")
w("")
rows = []
for mp in maps:
    lv = [monby[s["id"]]["level"] for s in mp["spawns"] if s["id"] in monby and not monby[s["id"]]["dummy"]]
    rng = f"{min(lv)}–{max(lv)}" if lv else "—"
    org = N if mp["high_zone"] else (f"{O} (só GM)" if mp["gm_only"] else O)
    rows.append([mp["name"], mp["id"], rng, f"{mp['min_level']}+" if mp["min_level"] else "livre", sum(s["count"] for s in mp["spawns"]),
                 mp["npcs"], org])
table(["Mapa", "Id", "Nível dos monstros", "Entrada", "Monstros", "NPCs", "Origem"], rows)
w(f"{N} As zonas de nível alto usam terrenos do cliente que não tinham monstros nem entrada (Catacumbas, Passagens e "
  "Cavernas) e versões \"infernais\" dos mapas de 2008. Entrada pelo navio (nível exigido) ou pelo Guardião dos Abismos em Mioden.")
w("")
for f in sorted(os.listdir(os.path.join(root, "docs/img/doc"))) if os.path.isdir(os.path.join(root, "docs/img/doc")) else []:
    if f.startswith("mapa_"):
        img(f"img/doc/{f}", f[5:-4])

# ============================================================================ monstros
w("## Monstros")
w("")
w(f"{O} modelo, animação, nível, escala, falas e sons. Atributos: {attrs_src.get('original', 0)} do cliente inglês de ago/2008 ({O}), "
  f"{attrs_src.get('estimado', 0)} estimados pelo nível ({M}). {N} {mon_orig['elite']} elites (vida ×0,8, dano ×(1 + nível/10)) para o 40–100 e os chefes com vida/dano ajustáveis.")
w("")
img("img/doc/monstros.jpg", "Miniaturas dos monstros")
rows = []
for m in mons:
    if m["dummy"]:
        continue
    src = attrs_src_of = mjson.get(m["id"], {}).get("attrs_source", "")
    org = N if m["elite"] else (O if src == "original" else M)
    rows.append([m["name"] + (" (chefe)" if m["boss"] else ""), m["level"], m["hp"], m["dmg"], m["def"], m["exp"], ", ".join(m["maps"][:2]), org])
table(["Monstro", "Nível", "Vida", "Dano", "Defesa", "EXP base", "Onde", "Origem"], rows)

# ============================================================================ itens
w("## Itens")
w("")
table(["Origem", "Itens"], [[O, by_origin[O]], [N, by_origin[N]], [M, by_origin[M]], ["Total", items_tot]])
w(f"- {O} Até o nível 40 (armas) / 39 (armaduras) / 46 (anéis): os itens do cliente de 2008, com nome traduzido, ícone, modelo e status.")
w(f"- {M} 228 variantes que o cliente trazia só com nome técnico (Sword1_5_04…): arte original, nível e status nossos — viraram a progressão do 40 ao 100.")
w(f"- {N} 692 itens de nível alto (12 degraus por linha até o 100) com visual próprio por degrau (modelo da família + ícone tingido), "
  "linha leve até o 100, elixires, pergaminhos, cristais de invocação, gemas de refino, itens de missão, Orbe da Memória Superior, "
  "Pergaminho de Expansão da Memória e as três armas inéditas do cliente que nenhum item usava (Lâmina do Crepúsculo, Machado Áureo, "
  "Escudo do Sol Nascente), hoje os últimos itens do jogo (nível 100).")
w("- Lista completa, item por item: docs/ITENS.md. Equipamento por classe em ordem de nível: docs/EQUIPAMENTOS.md.")
w("")
kinds = collections.Counter(x["kind"] for x in cat)
rows = []
for k, n in kinds.most_common():
    xs = [x for x in cat if x["kind"] == k]
    o = collections.Counter(origin_item(x["id"]) for x in xs)
    rows.append([KIND_PT.get(k, k), n, f"{min(x['lvl'] for x in xs)}–{max(x['lvl'] for x in xs)}", o[O], o[M], o[N]])
table(["Tipo", "Itens", "Níveis", O, M, N], rows)
for f in sorted(os.listdir(os.path.join(root, "docs/img/itens"))):
    img(f"img/itens/{f}", f[:-4].replace("_", " "))
w("### Equipamento de cada classe (no personagem)")
w("")
for f in sorted(os.listdir(os.path.join(root, "docs/img/armaduras"))):
    img(f"img/armaduras/{f}", "armaduras " + f[:-4].replace("_", " "))
for f in sorted(os.listdir(os.path.join(root, "docs/img/armas"))):
    img(f"img/armas/{f}", "armas " + f[:-4].replace("_", " "))

# ============================================================================ missões
w("## Missões")
w("")
w(f"{O} {len(quests) - len(q_ours)} missões de 2008 com textos traduzidos, quadro do NPC, diário (L), rastreador, ! e ? nos NPCs. "
  f"{N} regras das missões (o servidor não existe), {len(q_ours)} missões de coleta da Rachel e o exame da 1ª evolução para Knight, Mechanician e Atalanta.")
w("")
table(["Id", "Missão", "Nível", "Classe", "Quem dá", "EXP", "Ouro", "Origem"],
      [[q["id"], q["title"], q["level"], CLS.get(q["class"], "todas"), q["giver"], q["exp"], q["gold"], N if 19000 <= q["id"] < 20000 else O] for q in quests])

# ============================================================================ sistemas
w("## Sistemas")
w("")
SYS = [
    ("Combate e skills", O, N, "animações, efeitos e tabelas de skill do cliente; fórmulas de acerto, dano, crítico, bloqueio e alcance recriadas (docs/FORMULAS.md)"),
    ("Barra de combate (lâmpadas)", O, N, "interface e skills de barra de 2008; quanto enche e o que cada lâmpada faz"),
    ("Evolução de classe", O, N, "níveis 20/40/60/80 e exame da tabela Promotion; exame para as classes que não tinham"),
    ("Refino (+1 a +11)", O, N, "Intensify e IntensifyMaterail, janela e brilho de 2008; chance, custo e falha (perde 1 nível)"),
    ("Gemas de refino", M, N, "ícones de 2008 sem item; aumentar chance / não perder nível"),
    ("Raridades (comum a lendário)", "—", N, "qualidade 0–99%, efeitos lendários, brilho no chão"),
    ("Desgaste e conserto", O, N, "durabilidade da tabela Item; ritmo do desgaste e preço"),
    ("Conjuntos (SetItem)", O, N, "4 conjuntos com bônus por peças"),
    ("Coleta e criação", O, N, "241 receitas (Crafting), pontos de coleta, janela de 2008; o que decompor devolve"),
    ("Comidas, chás e sopas", O, N, "itens de 2008; efeito de 10 min"),
    ("Elixires, pergaminhos de EXP/ouro, cristais de invocação", M, N, "arte de 2008 sem item → itens funcionais"),
    ("Memória de teleporte (V)", O, N, "janela INTER_WARP_MEMORY_WINDOW e item Viagem da Memória; 3 a 9 lugares, expansão"),
    ("Memorizar monstro + Transformação", O, N, "aba INTER_DISGUISE, Orbe da Memória, Pergaminho de Transformação; monstros iguais não atacam, 10 min"),
    ("Pet Control (mascote)", O, N, "skill marcada \"a implementar\" no cliente; o monstro memorizado vira mascote"),
    ("Basic Combination", O, N, "skill \"a implementar\"; 19 receitas (3 iguais → 1 melhor)"),
    ("Duelo e pontos PK", O, N, "janelas INTER_PVP/INTER_PK; tempo, rodadas, aposta, treino, campo; 10 pontos = Orbe da Vida"),
    ("Online (grupo, troca, clã, amigos, chat)", O, N, "janelas de 2008 e tabela de EXP do grupo; servidor inteiro nosso"),
    ("Conselheiro", O, N, "26 dicas da tabela Advise"),
    ("Monstros falando", O, N, "572 falas da tabela Speech, balões"),
    ("Zonas de nível alto, elites, chefes", "—", N, "do 40 ao 100"),
    ("Modo GM", "—", N, "/gm, CTRL corre 4×, ' voa, /taxaexp e ~40 comandos (docs/COMANDOS_GM.md)"),
    ("Pulo, 2ª barra de atalhos, troca de arma (Y), teclas configuráveis", "—", N, ""),
]
table(["Sistema", "Arte/dados", "Regras", "Detalhe"], SYS)
for f, t in [("memory_1_teleporte", "Memória de teleporte"), ("memory_2_aba_transformacao", "Aba de transformação"),
             ("memory_3_transformado", "Transformado"), ("memory_4_mascote", "Mascote"), ("memory_5_combinacao", "Combinação"),
             ("memory_6_pedido_duelo", "Pedido de duelo"), ("memory_7_resposta_duelo", "Resposta ao duelo"), ("memory_8_orbe_da_vida", "Orbe da Vida")]:
    if os.path.exists(os.path.join(root, f"docs/img/sistemas/{f}.jpg")):
        img(f"img/sistemas/{f}.jpg", t)
w("### Combinação (Basic Combination)")
w("")
table(["Receita", "Nível da skill"], [[f"{c['count']} × {c['in']} → {c['out']}", c["level"]] for c in dump["combinations"]])
w("### Criação (Artesão)")
w("")
table(["Grupo", "Receitas"], [[r["group"], r["count"]] for r in dump["recipes"]])

# ============================================================================ visual
w("## Visual")
w("")
table(["O quê", "Origem", "Detalhe"], [
    ["Modelos, texturas, animações, efeitos, céu, terreno", O, "convertidos de .nif/.kf/.DDS para glTF"],
    ["Cor da armadura por classe", N, "shaders/armor_class.gdshader + data/class_colors.json (as 8 classes), cruz no peito da última armadura do Knight"],
    ["Peças de classe", N, "capa do Knight, véus da Priest, máscaras/casaco do Blade Runner, núcleo e gerador do Mechanician"],
    ["Visual próprio por nível alto", N, "cada degrau do 40 ao 100 com modelo e ícone diferentes"],
    ["Grama viva, luzes à noite, clima, dia e noite", N, ""],
    ["Dano flutuante, golpe recebido em vermelho", N, ""],
])
ba_dir = os.path.join(root, "docs/img/antes_depois")
if os.path.isdir(ba_dir):
    w("### Antes e depois das armaduras")
    w("")
    w(f"Em cima, cada armadura como vem no cliente ({O}: textura original, sem cor de classe, sem peças de classe, sem o tom "
      f"do nível); embaixo, a versão final do projeto ({N}). Do nível 40 em diante o modelo de cada degrau já é a escolha nossa "
      "(o cliente só tinha cópias do nível 39), então o \"antes\" ali mostra a textura sem retoque desse modelo.")
    w("")
    for f in sorted(os.listdir(ba_dir)):
        if f.endswith(".jpg"):
            img(f"img/antes_depois/{f}", "antes e depois " + f[:-4].replace("_", " "))
gif_dir = os.path.join(root, "docs/img/gifs")
caps = json.load(open(os.path.join(gif_dir, "legendas.json"), encoding="utf-8")) if os.path.exists(os.path.join(gif_dir, "legendas.json")) else {}
if caps:
    w("### Skills em movimento")
    w("")
    w(f"Todas as skills ativas de cada classe no último estágio ({O} animação e efeito do cliente; {N} o efeito da barra de combate e as skills de 2007 nas classes de 2008).")
    w("")
    groups = collections.OrderedDict()
    for f, (grp, cap) in sorted(caps.items()):
        groups.setdefault(grp, []).append((f, cap))
    for grp, lst in groups.items():
        w(f"#### {grp}")
        w("")
        for f, cap in lst:
            img(f"img/gifs/{f}", cap)
for f in sorted(os.listdir(os.path.join(root, "docs/img/novidades"))):
    img(f"img/novidades/{f}", f[:-4].replace("_", " "))

# ============================================================================ técnico
w("## Estrutura técnica")
w("")
table(["Parte", "O que é"], [
    ["LaxeLore/core", "LaxeLore.Core (C#, netstandard2.1): dados, fórmulas, personagem, simulação (movimento, A*, IA, combate, skills, missões, sistemas)"],
    ["LaxeLore/scripts", "cliente Godot: mundo, personagens, efeitos, interface de 2008"],
    ["LaxeLore/server", "servidor online .NET"],
    ["LaxeLore/data", "tabelas em JSON (geradas do cliente + PROJETO)"],
    ["LaxeLore/assets", "modelos glTF, texturas, ícones, sons, mapas"],
    ["LaxeLore_Toolkit/tools", "conversores (nif2gltf, map2gltf, build_2008, build_items…) e geradores de conteúdo PROJETO"],
    ["Testes", "core/tests (regras + auditoria + progressão + tempo de caça), server/tests (online), tests/*.cs (cliente e capturas)"],
])
w("Rodar: abrir LaxeLore/project.godot no Godot 4.4.1 .NET e F5. Servidor: `cd LaxeLore/server && dotnet run`. "
  "Atualizar pelo GitHub Desktop: Discard all changes → Fetch origin → Pull origin → F5.")
w("")
w("## O que falta e limitações")
w("")
for t in ["Online: o servidor confia no cliente (bom para jogar entre amigos); transformação, mascote e aliado invocado só aparecem para o próprio jogador.",
          "Savana Fértil e Savana Selvagem não vieram no cliente (só na tabela Map).",
          "108 monstros com atributos estimados e todo o conteúdo do 40 ao 100 precisam de teste jogando para acertar o balanceamento.",
          "Armas repetidas do 40 ao 100 ainda só recoloridas (sem texturas próprias).",
          "Ranger, Atalanta e Magician sem peças de classe extras; meias bege nas armaduras leves simples da Ranger.",
          "Direitos autorais: modelos, texturas, sons e textos são do LaxeLore/Priston Tale (Triglow/Yedang). Servem para estudo e protótipo; para lançar é preciso trocar todos os assets e o nome (o código, os sistemas e as ferramentas são nossos)."]:
    w("- " + t)
w("")

md = "\n".join(L)
open(os.path.join(root, "docs/DOCUMENTACAO.md"), "w", encoding="utf-8").write(md)
print("docs/DOCUMENTACAO.md:", len(L), "linhas")

if html_dir:
    import markdown
    os.makedirs(html_dir, exist_ok=True)
    body = markdown.markdown(md, extensions=["tables", "toc"])
    body = body.replace(O, '<span class="b o">ORIGINAL</span>').replace(N, '<span class="b n">NOSSO</span>').replace(M, '<span class="b m">MISTO</span>')
    body = re.sub(r'<img alt="([^"]*)" src="([^"]+)" />', r'<figure><img loading="lazy" alt="\1" src="\2"><figcaption>\1</figcaption></figure>', body)
    toc = "".join(f'<a href="#{h[1]}" class="l{h[0]}">{h[2]}</a>' for h in re.findall(r'<h([23]) id="([^"]+)">(.*?)</h\1>', body))
    tpl = open(os.path.join(os.path.dirname(__file__), "full_docs_tpl.html"), encoding="utf-8").read()
    open(os.path.join(html_dir, "index.html"), "w", encoding="utf-8").write(tpl.replace("{{TOC}}", toc).replace("{{BODY}}", body))
    used = set(re.findall(r'src="(img/[^"]+)"', body))
    for u in used:
        src = os.path.join(root, "docs", u)
        dst = os.path.join(html_dir, u)
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        shutil.copy(src, dst)
    json.dump({u: u for u in sorted(used)}, open(os.path.join(html_dir, "files.json"), "w"))
    print("html:", len(used), "imagens")
