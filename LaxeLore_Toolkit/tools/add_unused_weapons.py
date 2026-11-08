#!/usr/bin/env python3
"""PROJETO: armas do cliente de 2008 que têm modelo pronto (Object/Item) mas nenhum item usava.

- 21110004 (e 21110007, a mesma com luz): espadão largo de lâmina escura gravada e guarda dourada → Lâmina do Crepúsculo
- 21110005 (e 21110008, com luz): machado de duas mãos de lâmina em meia-lua e enfeite dourado → Machado Áureo
- 21110006: escudo dourado com pontas e pedras → Escudo do Sol Nascente

São os últimos itens do jogo (nível 100, acima das Supremas): caem só dos monstros do fim. Status ~6% acima
do degrau mais alto da linha, com um bônus pequeno. O ícone do escudo é virado (o render saía de ponta-cabeça). Os ícones são gerados do próprio modelo
(tests/IconRender.cs) com a moldura dos ícones originais (jewel_icon_frame.frame).

Uso (na pasta LaxeLore, depois de converter os modelos e rodar o IconRender):
    python3 ../LaxeLore_Toolkit/tools/add_unused_weapons.py .
"""
import json, os, sys
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from jewel_icon_frame import frame   # noqa: E402

root = sys.argv[1]
ITEMS = os.path.join(root, "data/items.json")
items = json.load(open(ITEMS, encoding="utf-8"))

def from_base(base_id, **over):
    it = dict(items[base_id])
    it.update(over)
    return it

NEW = {
    "1129901": from_base("1121007", name="Lâmina do Crepúsculo", name_ko="", desc_ko="0",
                         desc_pt="Espadão de lâmina escura gravada e guarda de ouro. Uma das armas mais poderosas que existem.",
                         req_level=100, price=260000, atk_min=618, atk_max=818, durability=420, weight=35, tier=20,
                         effects=[[13120, 0, 618, 818], [10100, 1, 5, 0]],
                         icon="23110004", model="21110004"),
    "1129902": from_base("1122008", name="Machado Áureo", name_ko="", desc_ko="0",
                         desc_pt="Machado de duas mãos de lâmina em meia-lua, com enfeite de ouro. Uma das armas mais poderosas que existem.",
                         req_level=100, price=260000, atk_min=616, atk_max=845, durability=420, weight=35, tier=20,
                         effects=[[13120, 0, 616, 845], [10100, 1, 6, 0]],
                         icon="23110005", model="21110005"),
    "1199901": from_base("1191008", name="Escudo do Sol Nascente", name_ko="", desc_ko="0",
                         desc_pt="Escudo dourado com pontas e pedras incrustadas. O escudo mais resistente que existe.",
                         req_level=100, price=120000, block=58, defense_pct=10, durability=110, weight=12, tier=20,
                         effects=[[10150, 0, 58, 0], [10060, 1, 10, 0]],
                         icon="23110006", model="21110006"),
}
for k, v in NEW.items():
    items[k] = v
    src = os.path.join(root, "screenshots", f"icon_{v['model']}.png")
    if os.path.exists(src):
        im = Image.open(src)
        if v["slot"] == "shield":
            im = im.transpose(Image.FLIP_TOP_BOTTOM)
        frame(im).convert("RGB").save(os.path.join(root, "assets/icons", v["icon"] + ".png"))
    print(k, v["name"], "nv", v["req_level"])
json.dump(items, open(ITEMS, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
