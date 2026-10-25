#!/usr/bin/env python3
"""
Rostos e cabelos do cliente de dez/2008 (tabelas Hair, HairModel, HairTex; Object/PC).

Uso: python3 -I build_faces_2008.py <raiz LaxeLore-Big> <projeto LaxeLore>

O cliente de 2008 tem 10 rostos por gênero (111g3001..111g3010; o de 2007 tinha 5) e lista 10 cabelos na
HairModel (111g1101..111g2001), mas o 10º (111g2001) não veio em Object/PC: ficam os 9 de sempre, cada um com
as 5 cores da HairTex (já exportadas por build_ui.py). Converte os rostos novos para assets/parts e atualiza
data/creation.json.
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from nif2gltf import Converter, FileIndex   # noqa: E402


def main():
    big, proj = sys.argv[1], sys.argv[2]
    res = os.path.join(big, "resource")
    pc = os.path.join(res, "Object", "PC")
    files = FileIndex(res)
    out = os.path.join(proj, "assets", "parts")
    cpath = os.path.join(proj, "data", "creation.json")
    cre = json.load(open(cpath))
    for g, key in ((1, "man"), (2, "woman")):
        faces = []
        for n in range(1, 11):
            pid = f"111{g}3{n:03d}"
            dst = os.path.join(out, pid + ".glb")
            nif = os.path.join(pc, pid + ".nif")
            if not os.path.exists(dst) and os.path.exists(nif):
                Converter(files).convert(nif, name=pid).write_glb(dst)
                print("rosto", pid)
            if os.path.exists(dst):
                faces.append(pid)
        hairs = [f"111{g}{n:02d}01" for n in range(11, 21) if os.path.exists(os.path.join(out, f"111{g}{n:02d}01.glb"))]
        cre["genders"][key]["faces"] = faces
        cre["genders"][key]["hairs"] = hairs
        print(key, len(faces), "rostos,", len(hairs), "cabelos")
    json.dump(cre, open(cpath, "w"), indent=1, ensure_ascii=False)


if __name__ == "__main__":
    main()
