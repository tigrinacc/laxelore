#!/usr/bin/env python3
"""PROJETO: conjuntos de armadura leve que o cliente de 2008 deixou sem modelo e/ou sem ícone.

- Vento Furioso (nv 37-39): não tem modelo nem ícone no cliente. Passa a usar o modelo da linha pesada
  "do Vento" (2045/4045/6045, o mesmo visual que o Blade Runner já usa) e ganha um ícone novo, gerado do
  ícone da peça pesada com um tom violeta (o mesmo do modelo).
- Redemoinho (nv 28-30): tem ícone, mas o item não aponta para modelo (só existe o corpo masculino 2306).
  Passa a usar a linha pesada do Redemoinho (2041/4041/6041), que existe nos dois gêneros.

Uso: python3 fix_light_sets.py /caminho/LaxeLore
"""
import json, os, sys
from PIL import Image

root = sys.argv[1]
ITEMS = os.path.join(root, "data/items.json")
ICONS = os.path.join(root, "assets/icons")
WIND = (150, 120, 230)

FIX = {
    # id: (part_code, ícone novo ou None para manter, ícone de origem para tingir)
    "2121008": ("2045", "13212308", "13212045"),
    "2122008": ("4045", "13214308", "13214045"),
    "2123008": ("6045", "13216308", "13216045"),
    "2121006": ("2041", None, None),
    "2122006": ("4041", None, None),
    "2123006": ("6041", None, None),
}


def tint_icon(src, dst, color):
    im = Image.open(src).convert("RGBA")
    px = im.load()
    cr, cg, cb = color
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a == 0:
                continue
            lum = (0.3 * r + 0.59 * g + 0.11 * b) / 255.0
            k = 0.55
            px[x, y] = (min(255, int(r * (1 - k) + min(255, cr * lum * 1.35) * k)),
                        min(255, int(g * (1 - k) + min(255, cg * lum * 1.35) * k)),
                        min(255, int(b * (1 - k) + min(255, cb * lum * 1.35) * k)), a)
    im.save(dst)


items = json.load(open(ITEMS, encoding="utf-8"))
for iid, (part, icon, src) in FIX.items():
    it = items[iid]
    it["part_code"] = part
    if icon:
        tint_icon(os.path.join(ICONS, src + ".png"), os.path.join(ICONS, icon + ".png"), WIND)
        it["icon"] = icon
    print(iid, it["name"], "->", part, it.get("icon"))
json.dump(items, open(ITEMS, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
