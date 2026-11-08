#!/usr/bin/env python3
"""PROJETO: dados dos sistemas de 2008 que o cliente deixou pela metade (core/src/World/SimulationMemory.cs).

- 5141006 Pergaminho de Expansão da Memória: abre mais um lugar na memória de teleporte (até 9).
- 5161018 Orbe da Memória Superior: memoriza chefes (a mensagem do cliente pede o "상급기억의구슬", que não veio).
- Fragmento do Orbe da Memória cai dos monstros (nível 5+); o Orbe da Memória e o Superior também caem, mais raros.
- Mercador de Variedades vende o Orbe da Memória e o Pergaminho de Expansão.
- data/combination.json: receitas da skill Basic Combination (3 iguais viram 1 melhor).

Uso (na pasta LaxeLore):  python3 ../LaxeLore_Toolkit/tools/add_memory_systems.py .
"""
import colorsys
import json
import os
import sys
from collections import OrderedDict

from PIL import Image

root = sys.argv[1]
P = lambda *a: os.path.join(root, *a)
items = json.load(open(P("data/items.json"), encoding="utf-8"), object_pairs_hook=OrderedDict)


def tinted(src, dst, hue=None, sat=1.0, val=1.0):
    im = Image.open(P("assets/icons", src + ".png")).convert("RGB")
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b = [c / 255 for c in px[x, y]]
            h, s, v = colorsys.rgb_to_hsv(r, g, b)
            if s > 0.12 and hue is not None:
                h = hue
            r, g, b = colorsys.hsv_to_rgb(h, min(1, s * sat), min(1, v * val))
            px[x, y] = (int(r * 255), int(g * 255), int(b * 255))
    im.save(P("assets/icons", dst + ".png"))


def clone(base, new_id, **over):
    it = OrderedDict(items[base])
    it.update(over)
    items[new_id] = it


clone("5141000", "5141006", name="Pergaminho de Expansão da Memória", name_ko="기억장소확장 주문서",
      desc_ko="기억장소를 확장합니다.", desc_pt="Abre mais um lugar na memória de teleporte (até 9). Uso permanente.",
      price=20000, stack=5, icon="25141006")
tinted("25141000", "25141006", hue=0.12, sat=1.2, val=1.1)
clone("5161002", "5161018", name="Orbe da Memória Superior", name_ko="상급기억의구슬",
      desc_ko="보스및 네임드 몬스터 기억에 필요한 구슬입니다.", desc_pt="Orbe para memorizar chefes e monstros nomeados.",
      price=5000, icon="23379018", drop=OrderedDict(min=30, max=100, chance=0.0015))
tinted("23379001", "23379018", hue=0.13, sat=1.4, val=1.15)
items["5161001"]["drop"] = OrderedDict(min=5, max=100, chance=0.02)
items["5161001"]["desc_pt"] = "Junte 3 para formar um Orbe da Memória (skill Basic Combination)."
items["5161002"]["drop"] = OrderedDict(min=5, max=100, chance=0.004)
items["5161002"]["price"] = 300
items["5161002"]["desc_pt"] = "Use com um monstro como alvo para memorizá-lo (transformação e mascote)."
items["5141000"]["desc_pt"] = "Leva a um lugar guardado na memória de teleporte (tecla V)."
json.dump(items, open(P("data/items.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)

shops = json.load(open(P("data/shops_by_title.json"), encoding="utf-8"), object_pairs_hook=OrderedDict)
goods = shops["잡화 상인"]
for i in ("5161002", "5141006"):
    if i not in goods:
        goods.append(i)
json.dump(shops, open(P("data/shops_by_title.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)

recipes = [
    ("5161001", 3, "5161002", 1),   # fragmentos → orbe (o próprio item diz "junte 3")
    ("5111011", 3, "5111012", 1), ("5112011", 3, "5112012", 1),
    ("5111001", 3, "5111002", 2), ("5112001", 3, "5112002", 2),
    ("5111012", 3, "5111013", 3), ("5112012", 3, "5112013", 3),
    ("5111002", 3, "5111003", 4), ("5112002", 3, "5112003", 4),
    ("5113011", 3, "5113012", 5), ("5113012", 3, "5113013", 6),
    ("5113001", 3, "5113002", 5), ("5113002", 3, "5113003", 6),
    ("5113021", 3, "5113022", 5), ("5113022", 3, "5113023", 6),
    ("5113031", 3, "5113032", 5), ("5113032", 3, "5113033", 6),
    ("5199302", 3, "5199301", 8),   # orbes da vida quebrados → orbe da vida
    ("5161002", 5, "5161018", 10),  # 5 orbes → orbe superior
]
json.dump({"_doc": "PROJETO: receitas da skill Basic Combination (count × in → out, a partir do nível da skill). "
                   "Gerado por LaxeLore_Toolkit/tools/add_memory_systems.py.",
           "recipes": [OrderedDict(**{"in": a, "count": n, "out": b, "level": lv}) for a, n, b, lv in recipes]},
          open(P("data/combination.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("ok:", len(recipes), "receitas")
