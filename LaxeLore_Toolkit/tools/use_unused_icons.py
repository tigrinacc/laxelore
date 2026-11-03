#!/usr/bin/env python3
"""PROJETO: ícones do cliente de 2008 que nenhum item usava (a arte existe na tabela IconImage, mas sem item).

1. Acessórios: as famílias de ícones continuam além do nível 36/46 do cliente (cintos 23210109-112, anéis
   23210209-218, colares 23210313-319, tiaras/elmos 13211009-010). Os acessórios de nível alto (build_highlevel.py,
   que usavam o ícone do último degrau tingido) passam a usar essas artes originais, em ordem de nível.
2. Ícones femininos: as peças de armadura têm o ícone masculino 1321xxxx (o que os itens apontam) e o feminino
   1322xxxx (corpo, luvas, botas e tiara desenhados no corpo feminino). Exporta os femininos; o jogo mostra o
   feminino quando a personagem é mulher (UiKit.ItemIcon).

Uso (depois de build_items_2008.py e build_highlevel.py):
    python3 use_unused_icons.py BIG_ROOT GODOT_PROJECT_DIR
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
out_dir = os.path.join(proj, "assets", "icons")


def export(ic):
    if ic not in cells:
        return False
    sheet, col, row = cells[ic]
    if sheet not in sheets:
        p = find_ci(udir, f"{sheet}.DDS")
        sheets[sheet] = Image.open(p).convert("RGBA") if p else None
    img = sheets[sheet]
    if img is None:
        return False
    img.crop((col * 64, row * 64, col * 64 + 64, row * 64 + 64)).save(os.path.join(out_dir, f"{ic}.png"))
    return True


ITEMS = os.path.join(proj, "data", "items.json")
items = json.load(open(ITEMS, encoding="utf-8"))

# 1) acessórios de nível alto: (prefixo do id, ícone tingido de origem, ícones originais em ordem de nível)
FAMILIES = [
    ("3110", "23210108_hl", range(23210109, 23210113)),   # cintos
    ("3120", "23210208_hl", range(23210209, 23210219)),   # anéis
    ("3130", "23210308_hl", range(23210313, 23210320)),   # colares
    ("2180", "13211008_hl", range(13211009, 13211011)),   # tiaras
]
changed = 0
for pre, tinted, icons in FAMILIES:
    # os degraus de nível alto da família (os que vieram tingidos), em ordem de nível: idempotente
    rows = sorted((v["req_level"], k) for k, v in items.items()
                  if k.startswith(pre) and len(k) == 7 and v.get("req_level", 0) > (40 if pre != "2180" else 44) and
                  (v.get("icon", "").startswith(tinted) or v.get("icon", "") in {str(i) for i in icons}))
    for (lvl, k), ic in zip(rows, icons):
        if export(ic):
            items[k]["icon"] = str(ic)
            changed += 1
            print(f"  {k} {items[k]['name']} (nv {lvl}) -> {ic}")

# 2) ícones femininos das peças de armadura usadas pelos itens
fem = 0
for ic in sorted({v.get("icon", "") for v in items.values()}):
    if len(ic) == 8 and ic.isdigit() and ic.startswith("1321"):
        f = int("1322" + ic[4:])
        if f in cells and export(f):
            fem += 1
json.dump(items, open(ITEMS, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print(f"acessórios com ícone original: {changed}; ícones femininos: {fem}")
