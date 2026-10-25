#!/usr/bin/env python3
"""
Coleta e criação do cliente LaxeLore de dez/2008.

Uso: python3 -I build_craft_2008.py <raiz LaxeLore-Big> <projeto LaxeLore> [--models]

  data/collect.json   + "item": o material que cada ponto de coleta dá (pelo nome: Pomba-azul -> 5317010/11/12
                        pequena/normal/rara conforme o nível 1/15/30 do ponto; Lenha -> 5318010)
  data/crafting.json  receitas da tabela Crafting (364 bytes):
                        +0 id, +12 item criado, +16..+44 8 materiais, +48..+76 quantidades, +80 ouro,
                        +84 receita anterior (item), +92 nível exigido, +100 id da técnica, +104 descrição.
                        Grupos pelo id: 801xx técnica de decompor (até o nível 40/80/100), 802/803 juntar pó em
                        fragmento e o contrário, 900xx materiais (pós -> algodão, couro, cobre...), 1xxxx armas,
                        armaduras e acessórios, 990xx orbe da memória, chás e sopas (das plantas coletadas).
  assets/collect/<modelo>.glb  (--models) os modelos dos pontos de coleta (Object/Collect).

PROJETO: o que a decomposição de um item devolve (o servidor decidia): ver Rules/Crafting.cs.
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_2008 import Tables, ko   # noqa: E402

i32 = lambda r, o: struct.unpack_from("<i", r, o)[0]   # noqa: E731

HERB = {"21500100": 5317010, "21500200": 5317020, "21500300": 5317030, "21500400": 5317040, "21500500": 5317050}


def group_of(rid):
    if 80100 <= rid < 80200:
        return "decompose"
    if rid in (80201, 80301):
        return "elements"
    if 90000 <= rid < 90100:
        return "elements"
    if 90100 <= rid < 91000:
        return "materials"
    if rid >= 99000:
        return "cooking"
    return "equipment"


def main():
    big, proj = sys.argv[1], sys.argv[2]
    res = os.path.join(big, "resource")
    T = Tables(res)
    items = json.load(open(os.path.join(proj, "data", "items.json")))

    # ----------------------------------------------------------- coleta
    cpath = os.path.join(proj, "data", "collect.json")
    coll = json.load(open(cpath))
    for cid, c in coll.items():
        tier = 0 if c["level"] < 15 else 1 if c["level"] < 30 else 2
        if c["model"] in HERB:
            c["item"] = str(HERB[c["model"]] + tier)
        else:
            c["item"] = "5318010"
        c["item_name"] = items.get(c["item"], {}).get("name", "")
    json.dump(coll, open(cpath, "w"), indent=1, ensure_ascii=False)
    print("pontos de coleta:", {k: v["item_name"] for k, v in coll.items()})

    # ----------------------------------------------------------- receitas
    out = {}
    for r in T.rows("Crafting"):
        rid = i32(r, 0)
        res_item = i32(r, 12)
        mats = [[i32(r, 16 + 4 * k), i32(r, 48 + 4 * k)] for k in range(8)]
        mats = [[str(m), max(1, n)] for m, n in mats if m > 0]
        g = group_of(rid)
        rec = {"id": rid, "group": g, "result": str(res_item) if res_item else "", "materials": mats, "gold": i32(r, 80),
               "level": i32(r, 92), "tech": i32(r, 100), "desc_ko": ko(r[104:360])}
        if g == "decompose":
            rec["max_item_level"] = {80101: 40, 80102: 80, 80103: 100}[rid]
        if g in ("equipment", "materials", "cooking") and (not res_item or str(res_item) not in items):
            continue          # receitas sem item (o cliente deixou em branco: armas 109/110 de cada linha)
        if rid % 100 == 99:
            continue          # "velho" (receita de teste com custo 0)
        if res_item:
            rec["name"] = items[str(res_item)]["name"]
        out[str(rid)] = rec
    json.dump({"recipes": out}, open(os.path.join(proj, "data", "crafting.json"), "w"), indent=1, ensure_ascii=False)
    from collections import Counter
    print("receitas:", len(out), Counter(r["group"] for r in out.values()))

    # ----------------------------------------------------------- modelos
    if "--models" in sys.argv:
        from nif2gltf import Converter, FileIndex
        files = FileIndex(res)
        dst = os.path.join(proj, "assets", "collect")
        os.makedirs(dst, exist_ok=True)
        for m in sorted({c["model"] for c in coll.values()}):
            nif = os.path.join(res, "Object", "Collect", m + ".nif")
            if os.path.exists(nif):
                Converter(files).convert(nif, name=m).write_glb(os.path.join(dst, m + ".glb"))
                print("modelo", m)


if __name__ == "__main__":
    main()
