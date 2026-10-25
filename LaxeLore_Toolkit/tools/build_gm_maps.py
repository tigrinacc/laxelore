#!/usr/bin/env python3
"""
Mapas do cliente de 2008 que não têm entrada no jogo (Catacumbas, passagens e cavernas secretas): converte terreno,
objetos, grade, céu e minimapa e registra em data/world.json["gm_maps"]. Só os comandos de GM (/ir) levam até eles.

Uso: python3 -I build_gm_maps.py <raiz LaxeLore-Big> <projeto LaxeLore> [--force]
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_2008 as B   # noqa: E402
import names_2008_pt as N   # noqa: E402
from nif2gltf import FileIndex   # noqa: E402

GM_MAPS = [40004, 40005, 40009, 40010, 40011, 50003, 50004]
# célula onde o /ir do GM deixa o jogador (as salas de entrada no fim dos corredores; nas cavernas, uma ponta)
ENTRY = {40004: [198, 271], 40005: [200, 271], 40009: [25, 241], 40010: [25, 241], 50003: [25, 241], 50004: [25, 241]}


def drop_void(grid_path):
    """Células sem terreno (altura 0) ficam fora do andável: nesses mapas internos a maior parte da grade é vazio."""
    import numpy as np
    b = bytearray(open(grid_path, "rb").read())
    w, h = struct.unpack_from("<II", b, 8)
    n = w * h
    hts = np.frombuffer(bytes(b), dtype="<f4", count=n, offset=20)
    void = hts == 0
    if void.mean() < 0.3:
        return 0
    walk = np.frombuffer(bytes(b), dtype="u1", count=n, offset=20 + 4 * n).copy()
    walk[void] = 0
    b[20 + 4 * n: 20 + 5 * n] = walk.tobytes()
    open(grid_path, "wb").write(bytes(b))
    return int(void.sum())


def main():
    big, proj = sys.argv[1], sys.argv[2]
    force = "--force" in sys.argv
    res = os.path.join(big, "resource")
    T = B.Tables(res)
    files = FileIndex(res)
    maps = B.map_table(T)
    wpath = os.path.join(proj, "data", "world.json")
    world = json.load(open(wpath))
    world["gm_maps"] = {}
    for mid in GM_MAPS:
        m = maps.get(mid)
        if not m or mid not in N.MAPS:
            continue
        folder, name_pt = N.MAPS[mid]
        fdir = os.path.join(res, "Object", "map", str(m["folder_id"]))
        if not os.path.isdir(fdir):
            print(f"mapa {mid}: pasta não veio no cliente")
            continue
        print(f"mapa {mid} {name_pt}")
        pcc, env, mdir = B.build_one_map(big, res, proj, files, m, folder, force)
        print("   células sem chão tiradas da grade:", drop_void(os.path.join(proj, "assets", "maps", folder + ".grid")))
        sp = os.path.join(proj, "data", folder + "_spawns.json")
        if not os.path.exists(sp):
            json.dump([], open(sp, "w"))
        wm = {"id": mid, "source": "2008", "folder": folder, "name": name_pt, "name_ko": m["name_ko"], "npcs": [],
              "collect": [], "bgm": m["bgm"], "gm_only": True}
        if mid in ENTRY:
            wm["entry"] = ENTRY[mid]
        mm = B.minimap(res, proj, m, pcc)
        if mm:
            wm["minimap"] = mm
        world["gm_maps"][str(mid)] = wm
    world.pop("unused_maps", None)
    json.dump(world, open(wpath, "w"), indent=1, ensure_ascii=False)
    print("mapas só de GM:", len(world["gm_maps"]))


if __name__ == "__main__":
    main()
