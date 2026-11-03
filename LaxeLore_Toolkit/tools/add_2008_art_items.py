#!/usr/bin/env python3
"""PROJETO: itens para a arte do cliente de 2008 que não tinha item (ícones na tabela IconImage sem linha no Item).

O cliente traz os ícones, mas nenhuma tabela dá nome ou status; aqui eles viram itens funcionais:

- 5 frascos (2335020x) → elixires: 2 recuperam HP e MP juntos, 3 dão fortalecimento de 5 minutos.
- 5 pergaminhos (2336020x) → fortalecimentos longos: EXP, ouro, proteção, caça e vigor.
- 11 cristais com monstro (233701xx) → cristais de invocação (monstro aliado por 2 minutos; SimulationSummon.cs).
- 12 gemas (2338x10x) → gemas de refino: Topázio (chance), Safira (proteção), Rubi (salto duplo), Diamante (ouro).
- 23 objetos de missão (233900xx) → 5 viram os ícones de itens de missão que não tinham ícone; 18 viram itens
  das 9 missões novas da Rachel, a Colecionadora (Ilha dos Espíritos).
- 4 tigelas (2513301x) → os ícones certos dos chás 5133017-020 (todos usavam o 25133016).

Gemas, cristais, elixires e pergaminhos caem raramente dos monstros da faixa de nível (campo "drop"); os elixires
básicos e o Pergaminho da Sabedoria também estão no Mercador (잡화 상인).

Uso: python3 add_2008_art_items.py BIG_ROOT GODOT_PROJECT_DIR
"""
import json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from build_2008 import Tables, u32   # noqa: E402
from map2gltf import find_ci   # noqa: E402
from PIL import Image

big, proj = sys.argv[1], sys.argv[2]
res = os.path.join(big, "resource")
T = Tables(res)
cells = {}
for r in T.rows("IconImage"):
    c = u32(r, 8)
    cells[u32(r, 0)] = (u32(r, 12), c & 0xFFFF, c >> 16)
udir = find_ci(os.path.join(res, "UI"), "Item")
sheets = {}


def export(ic):
    sheet, col, row = cells[int(ic)]
    if sheet not in sheets:
        sheets[sheet] = Image.open(find_ci(udir, f"{sheet}.DDS")).convert("RGBA")
    sheets[sheet].crop((col * 64, row * 64, col * 64 + 64, row * 64 + 64)).save(os.path.join(proj, "assets/icons", f"{ic}.png"))


ITEMS = os.path.join(proj, "data/items.json")
QUESTS = os.path.join(proj, "data/quests.json")
SHOPS = os.path.join(proj, "data/shops_by_title.json")
items = json.load(open(ITEMS, encoding="utf-8"))
qdoc = json.load(open(QUESTS, encoding="utf-8"))
shops = json.load(open(SHOPS, encoding="utf-8"))


def consumable(name, icon, price, desc, kind, **kw):
    it = {"name": name, "name_ko": "", "desc_ko": "0", "desc_pt": desc, "req_level": 0, "durability": 10000,
          "stack": 20, "price": price, "weight": 1, "category": 70100, "group": 2, "class_code": 11, "type_code": 18,
          "kind": kind, "slot": "", "two_handed": False, "ring": [0, 0, 0, 0], "effects": [], "icon": str(icon),
          "ground": "42108621"}
    it.update(kw)
    export(icon)
    return it


NEW = {}
# ---------------------------------------------------------------- elixires
NEW["5119001"] = consumable("Elixir Menor", 23350201, 300, "Recupera 250 de HP e 250 de MP.", "elixir",
                            slot="potion", hp=250.0, mp=250.0, effects=[[11000, 0, 250, 0]], drop={"min": 10, "max": 45, "chance": 0.004})
NEW["5119002"] = consumable("Elixir Maior", 23350202, 900, "Recupera 700 de HP e 700 de MP.", "elixir",
                            slot="potion", hp=700.0, mp=700.0, effects=[[11000, 0, 700, 0]], drop={"min": 30, "max": 200, "chance": 0.004})
NEW["5119003"] = consumable("Elixir da Fúria", 23350203, 1500, "Ataque +10% por 5 minutos.", "elixir",
                            effects=[[10050, 1, 10, 0]], duration_s=300, drop={"min": 15, "max": 200, "chance": 0.003})
NEW["5119004"] = consumable("Elixir da Pele de Pedra", 23350204, 1500, "Defesa +15% por 5 minutos.", "elixir",
                            effects=[[10060, 1, 15, 0]], duration_s=300, drop={"min": 15, "max": 200, "chance": 0.003})
NEW["5119005"] = consumable("Elixir do Vento", 23350205, 1500, "Ataque 10% mais rápido e movimento +8% por 5 minutos.", "elixir",
                            effects=[[10160, 1, -10, 0], [10170, 0, 8, 0]], duration_s=300, drop={"min": 15, "max": 200, "chance": 0.003})
# poções especiais e o saco (os 3 ícones que sobraram; 19003-19005 em SimulationSummon.cs)
NEW["5119006"] = consumable("Poção da Forja", 23320901, 2500, "Conserta na hora todo o equipamento vestido.", "elixir",
                            effects=[[19003, 0, 1, 0]], drop={"min": 10, "max": 200, "chance": 0.002})
NEW["5119007"] = consumable("Poção da Identidade", 23321001, 20000, "Devolve todos os pontos de atributo para distribuir de novo.", "elixir",
                            stack=5, effects=[[19004, 0, 1, 0]], drop={"min": 20, "max": 200, "chance": 0.0006})
NEW["5119008"] = consumable("Saco do Tesouro", 23378012, 1000, "Abra para ganhar um elixir, pergaminho, gema ou cristal da sua faixa de nível.", "elixir",
                            stack=20, effects=[[19005, 0, 1, 0]], drop={"min": 5, "max": 200, "chance": 0.003})
# ---------------------------------------------------------------- pergaminhos (19001 EXP %, 19002 ouro %)
NEW["5149001"] = consumable("Pergaminho da Sabedoria", 23360201, 3000, "EXP de monstros +30% por 30 minutos.", "scroll",
                            effects=[[19001, 1, 30, 0]], duration_s=1800, drop={"min": 8, "max": 200, "chance": 0.002})
NEW["5149002"] = consumable("Pergaminho da Fortuna", 23360202, 3000, "Ouro +50% por 30 minutos.", "scroll",
                            effects=[[19002, 1, 50, 0]], duration_s=1800, drop={"min": 8, "max": 200, "chance": 0.002})
NEW["5149003"] = consumable("Pergaminho de Proteção", 23360203, 2000, "Defesa +12% e HP máximo +8% por 15 minutos.", "scroll",
                            effects=[[10060, 1, 12, 0], [10190, 1, 8, 0]], duration_s=900, drop={"min": 12, "max": 200, "chance": 0.002})
NEW["5149004"] = consumable("Pergaminho da Caça", 23360204, 2000, "Acerto +15% e crítico +3% por 15 minutos.", "scroll",
                            effects=[[10110, 1, 15, 0], [10100, 0, 3, 0]], duration_s=900, drop={"min": 12, "max": 200, "chance": 0.002})
NEW["5149005"] = consumable("Pergaminho do Vigor", 23360205, 2000, "Regeneração de HP e MP +50% por 15 minutos.", "scroll",
                            effects=[[10210, 1, 50, 0], [10220, 1, 50, 0]], duration_s=900, drop={"min": 12, "max": 200, "chance": 0.002})
# ---------------------------------------------------------------- cristais de invocação
CRYSTALS = [  # (ícone, monstro, nível, nome)
    (23370101, "10031", 7, "Cristal do Dix Sombrio"),
    (23370102, "10190", 11, "Cristal do Goblin-urso"),
    (23370103, "10111", 13, "Cristal do Gibão Sombrio"),
    (23370104, "10070", 17, "Cristal do Cogumelo Venenoso"),
    (23370105, "10156", 20, "Cristal do Marid Guerreiro"),
    (23370106, "10230", 22, "Cristal do Espírito de Pedra"),
    (23370107, "10130", 27, "Cristal do Gorila Feroz"),
    (23370108, "10270", 37, "Cristal do Crocodilo"),
    (23370110, "10300", 34, "Cristal do Selvagem Berserker"),
    (23370111, "10200", 21, "Cristal Espiritual"),
]
for i, (ic, mon, lvl, name) in enumerate(CRYSTALS, 1):
    NEW[f"51910{i:02d}"] = consumable(name, ic, 600 + lvl * 120, "Invoca um aliado que luta ao seu lado por 2 minutos.", "summon crystal",
                                      req_level=lvl, stack=10, summon={"monster": mon, "seconds": 120},
                                      drop={"min": lvl, "max": lvl + 30, "chance": 0.002})
NEW["5191011"] = consumable("Cristal Misterioso", 23370112, 1500, "Invoca um aliado qualquer por 2 minutos.", "summon crystal",
                            req_level=10, stack=10, summon={"pool": [c[1] for c in CRYSTALS], "seconds": 120},
                            drop={"min": 10, "max": 200, "chance": 0.0015})
# ---------------------------------------------------------------- gemas de refino
GEMS = [("Topázio", "chance", 23380100, "chance de sucesso do refino +{0}%", (5, 10, 15)),
        ("Safira", "protect", 23380200, "{0}", ("na falha o item não se desfaz", "na falha perde no máximo 1 nível", "na falha não perde nada")),
        ("Rubi", "double", 23380300, "{0}% de chance de subir 2 níveis no sucesso", (10, 20, 30)),
        ("Diamante", "gold", 23380400, "ouro do refino {0}% mais barato", (25, 50, 75))]
n = 0
for name, typ, base, txt, vals in GEMS:
    for tier, title in enumerate(("Lascado", "", "Perfeito"), 1):
        n += 1
        nm = name + (" " + title if title else "")
        if name in ("Safira",) and title:
            nm = name + (" Lascada" if tier == 1 else " Perfeita")
        lo, hi, ch = [(10, 45, 0.004), (25, 75, 0.003), (45, 200, 0.002)][tier - 1]
        NEW[f"51920{n:02d}"] = consumable(nm, base + tier, 2000 * tier * tier, "Gema de refino: " + txt.format(vals[tier - 1]) +
                                          ". No refino, clique nela com o botão direito.", "gem", stack=50,
                                          gem={"type": typ, "tier": tier}, drop={"min": lo, "max": hi, "chance": ch})
# ---------------------------------------------------------------- itens de missão
qbase = dict(items["6100044"])
QITEMS = {  # id: (ícone, nome)
    "6100101": (23390001, "Carta Extraviada"), "6100102": (23390002, "Semente de Fogo"),
    "6100103": (23390003, "Bolsa de Moedas Roubada"), "6100104": (23390004, "Chave Enferrujada"),
    "6100105": (23390005, "Ordem Selada dos Marid"), "6100106": (23390007, "Grimório Vermelho"),
    "6100107": (23390008, "Olho de Fantasma"), "6100108": (23390018, "Coluna de Esqueleto"),
    "6100109": (23390009, "Essência de Slime"), "6100110": (23390011, "Página Antiga"),
    "6100111": (23390014, "Carta de Amor Perdida"), "6100112": (23390016, "Máscara de Gremlin"),
    "6100113": (23390019, "Relatório Roubado"), "6100114": (23390021, "Pergaminho dos Mimesis"),
    "6100115": (23390017, "Crânio Chifrudo"), "6100116": (23390012, "Mapa dos Selvagens"),
    "6100117": (23390020, "Mapa do Pântano"), "6100118": (23390022, "Sangue de Crocodilo"),
}
for k, (ic, name) in QITEMS.items():
    it = dict(qbase)
    it.update(name=name, name_ko="", icon=str(ic), price=10)
    export(ic)
    NEW[k] = it
# itens de missão que existiam sem ícone
for k, ic in {"6100031": 23390006, "6100066": 23390010, "6100023": 23390013, "6100024": 23390015, "6100029": 23390023}.items():
    export(ic)
    items[k]["icon"] = str(ic)
for k in ("6100067", "6100069", "6100071"):
    items[k]["icon"] = "23381026"   # Cauda de Marid (mesmo ícone da 6100063)
for k in ("6100068", "6100070"):
    items[k]["icon"] = "23381025"   # Barba de Gremlin Mago (ícone da Unha de Gremlin Mago)
# chás: cada um com a sua tigela
for k in ("5133017", "5133018", "5133019", "5133020"):
    ic = "2513" + k[3:]
    export(ic)
    items[k]["icon"] = ic
items.update(NEW)

# ---------------------------------------------------------------- missões da Rachel (Colecionadora)
RACHEL, MAP = 41311, 40001
QUESTS_NEW = [
    # (id, nível, título, [(item, qtd, [monstros])], texto, recompensa extra)
    (19010, 4, "Correspondência extraviada", [("6100101", 6, [10011, 10021]), ("6100102", 6, [10060, 10061])],
     "Os Brings e Purings Sombrios andam rasgando cartas dos viajantes, e as Rafflesias guardam umas sementes que brilham como brasa.", [["5119001", 3]]),
    (19020, 11, "Ladrões da floresta", [("6100103", 5, [10190, 10191, 10192]), ("6100104", 1, [10111])],
     "Os Goblins-urso roubaram as bolsas de moedas de uma caravana, e um Gibão Sombrio fugiu com a chave do baú.", [["5192001", 1]]),
    (19030, 14, "Ordens dos Marid", [("6100105", 6, [10380, 10381, 10382]), ("6100106", 1, [10157])],
     "Os Marids Vis carregam ordens seladas, e dizem que um Marid Bruxo Sombrio guarda um grimório vermelho.", [["5191005", 1]]),
    (19040, 20, "O olhar dos mortos", [("6100107", 10, [10200]), ("6100108", 8, [10210, 10211])],
     "Quero estudar os olhos dos Fantasmas e as colunas dos Esqueletos. Não me pergunte por quê!", [["5119003", 2]]),
    (19050, 23, "Essência e saber", [("6100109", 8, [10140, 10141]), ("6100110", 10, [10212])],
     "As Slimes deixam uma essência azul preciosa, e os Esqueletos Cabalistas carregam páginas de livros antigos.", [["5149001", 1]]),
    (19060, 31, "Travessuras dos Gremlins", [("6100111", 1, [10240]), ("6100112", 5, [10241, 10242])],
     "Um Gremlin Ladrão pegou uma carta de amor de uma moça de Mioden. E as máscaras dos Gremlins dariam uma bela coleção.", [["5192005", 1]]),
    (19070, 33, "Segredos dos Mimesis", [("6100113", 1, [10252]), ("6100114", 6, [10250, 10251])],
     "Os Mimesis roubaram um relatório da guarda e copiam pergaminhos que ninguém consegue ler.", [["5191009", 1]]),
    (19080, 34, "Troféus selvagens", [("6100115", 5, [10300, 10301, 10302, 10303]), ("6100116", 1, [10303])],
     "Os Selvagens usam crânios chifrudos como troféu, e um Selvagem Ladino tem o mapa dos acampamentos deles.", [["5119002", 3]]),
    (19090, 37, "O pântano", [("6100117", 1, [10270]), ("6100118", 10, [10280])],
     "Um Crocodilo do Pântano engoliu o mapa de um explorador, e o sangue dos Crocodilos Couraçados serve de tinta para mapas.", [["5192008", 1], ["5191008", 1]]),
]
for qid, lvl, title, needs, story, extra in QUESTS_NEW:
    names = " e ".join(f"<C0xfffcaae8>{q} {items[i]['name']}</C>" for i, q, _ in needs)
    steps = [{"type": "collect", "items": [[int(i), q] for i, q, _ in needs],
              "from": {i: m for i, _, m in needs}, "chance": 35 if all(q > 1 for _, q, _ in needs) else 30},
             {"type": "deliver", "items": [[int(i), q] for i, q, _ in needs], "npc": RACHEL}]
    qdoc["quests"][str(qid)] = {
        "id": qid, "class": 0, "min_level": lvl, "next": 0, "prev": 0, "giver": RACHEL,
        "title_ko": "", "title": title, "objective_ko": "", "objective": "Trazer " + " e ".join(f"{q} {items[i]['name']}" for i, q, _ in needs),
        "intro_ko": "", "intro": f"Eu coleciono coisas raras de toda a ilha.<BR> {story}<BR> Pode me trazer {names}?",
        "missing": f"Ainda faltam {names}. Não desista!", "reminder": f"Ainda faltam {names}. Não desista!",
        "done_ko": "", "done": "Que maravilha! Vão ficar lindos na minha coleção. Tome, você mereceu.",
        "text_ids": [], "steps": steps, "give": [], "take": [[int(i), q] for i, q, _ in needs],
        "reward": {"exp": int(9 * lvl ** 1.7), "gold": 40 * lvl, "items": [[int(i), c] for i, c in extra], "choice": []},
        "end": RACHEL, "giver_map": MAP, "end_map": MAP, "alias_classes": [],
    }

# ---------------------------------------------------------------- loja do Mercador
loja = shops["잡화 상인"]
for i in ("5119001", "5119002", "5149001", "5119006"):
    if i not in loja:
        loja.append(i)

json.dump(items, open(ITEMS, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
json.dump(qdoc, open(QUESTS, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
json.dump(shops, open(SHOPS, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print(f"{len(NEW)} itens novos, {len(QUESTS_NEW)} missões")
