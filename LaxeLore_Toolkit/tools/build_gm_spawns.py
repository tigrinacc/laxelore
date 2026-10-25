#!/usr/bin/env python3
"""
Monstros para os mapas só de GM (Catacumbas, passagens e cavernas): o cliente de 2008 não tem a lista de
monstros deles (o .MON é vazio). Escolha nossa, pelo tema do nome coreano e pelo nível dos mapas vizinhos:

  Catacumbas 1º (지하묘지)  mortos-vivos 21–25 (Fantasma, Esqueletos) + chefe Líder Corrupto no salão redondo
  Catacumbas 2º             Esqueletos 24–25 e Mimesis 33–35 (as "múmias" que imitam tesouros)
  Passagem/Caverna dos Espíritos (정령)        espíritos e plantas espirituais 20–26; a caverna também slimes e gremlins
  Passagem/Caverna dos Espíritos Malignos (악령) a versão sombria 14–22; chefe Marid Sombrio na caverna
  Passagem Canção do Vento                     goblins-urso 11–13 e espíritos do vento 20–21

As áreas de nascimento são escolhidas na grade (.grid): pontos com chão livre em volta, espalhados,
longe da entrada do /ir.  Uso: python3 build_gm_spawns.py <projeto LaxeLore>
"""
import json
import os
import struct
import sys

import numpy as np

PLAN = {
    "Catacomb1": dict(spacing=24, zones=26, mobs=[10200, 10201, 10210, 10211, 10212, 10213, 10214, 10215], boss=(20220, None)),
    "Catacomb2": dict(spacing=24, zones=28, mobs=[10213, 10214, 10215, 10250, 10251, 10252, 10253, 10254, 10255], boss=None),
    "SpiritPassage": dict(spacing=16, zones=9, mobs=[10230, 10231, 10290, 10292], boss=None),
    "SpiritCave": dict(spacing=16, zones=10, mobs=[10291, 10293, 10140, 10142, 10240, 10241, 10242], boss=None),
    "EvilPassage": dict(spacing=16, zones=9, mobs=[10091, 10093, 10141, 10143, 10131, 10133], boss=None),
    "EvilCave": dict(spacing=16, zones=10, mobs=[10200, 10201, 10156, 10157, 10154, 10155], boss=(20161, None)),
    "WindSongPassage": dict(spacing=18, zones=14, mobs=[10190, 10191, 10192, 10193, 10194, 10195, 10230, 10231], boss=None),
}


def load_grid(path):
    b = open(path, "rb").read()
    w, h = struct.unpack_from("<II", b, 8)
    n = w * h
    wk = np.frombuffer(b, np.uint8, n, 20 + 4 * n).reshape(h, w)
    bl = np.frombuffer(b, np.uint8, n, 20 + 5 * n).reshape(h, w)
    return (wk == 1) & (bl == 0)


def candidates(free, r=4, need=0.85):
    from scipy import ndimage
    k = 2 * r + 1
    dens = ndimage.uniform_filter(free.astype(float), size=k, mode="constant")
    ys, xs = np.nonzero(free & (dens >= need))
    return list(zip(xs.tolist(), ys.tolist())), dens


def main():
    proj = sys.argv[1]
    world = json.load(open(os.path.join(proj, "data", "world.json")))
    mons = json.load(open(os.path.join(proj, "data", "monsters.json")))
    for mid, m in world["gm_maps"].items():
        folder = m["folder"]
        plan = PLAN.get(folder)
        if not plan:
            continue
        free = load_grid(os.path.join(proj, "assets", "maps", folder + ".grid"))
        cand, dens = candidates(free)
        if not cand:
            print(folder, "sem lugar para monstros")
            continue
        entry = m.get("entry") or [free.shape[1] // 2, free.shape[0] // 2]
        ex, ey = entry
        cand = [c for c in cand if (c[0] - ex) ** 2 + (c[1] - ey) ** 2 > 18 ** 2]
        arr = np.array(cand, dtype=float)
        # amostragem do mais distante: começa longe da entrada e vai espalhando
        d_entry = np.hypot(arr[:, 0] - ex, arr[:, 1] - ey)
        picks = [int(d_entry.argmax())]
        dmin = np.hypot(arr[:, 0] - arr[picks[0], 0], arr[:, 1] - arr[picks[0], 1])
        while len(picks) < plan["zones"]:
            i = int(dmin.argmax())
            if dmin[i] < plan["spacing"]:
                break
            picks.append(i)
            dmin = np.minimum(dmin, np.hypot(arr[:, 0] - arr[i, 0], arr[:, 1] - arr[i, 1]))
        spawns = []
        rng = np.random.default_rng(int(mid))
        boss = plan.get("boss")
        boss_pick = None
        if boss:
            # chefe: o ponto mais "aberto" entre os mais distantes da entrada
            far = sorted(picks, key=lambda i: -d_entry[i])[: max(3, len(picks) // 4)]
            boss_pick = max(far, key=lambda i: dens[int(arr[i, 1]), int(arr[i, 0])])
        for n, i in enumerate(picks):
            cx, cy = int(arr[i, 0]), int(arr[i, 1])
            if i == boss_pick:
                mid_ = boss[0]
                cnt = 1
                r = 3
            else:
                mid_ = plan["mobs"][n % len(plan["mobs"])]
                cnt = int(rng.integers(3, 6))
                r = 5
            spawns.append({"monster_id": mid_, "name": mons[str(mid_)]["name"], "model": mons[str(mid_)]["model"],
                           "count": cnt, "respawn": 60 if i == boss_pick else 30,
                           "x1": float(cx - r), "x2": float(cx + r + 1), "z1": float(-(cy + r + 1)), "z2": float(-(cy - r))})
        json.dump(spawns, open(os.path.join(proj, "data", folder + "_spawns.json"), "w"), indent=1, ensure_ascii=False)
        lv = sorted({mons[str(s["monster_id"])]["level"] for s in spawns})
        print(f"{folder}: {len(spawns)} áreas, {sum(s['count'] for s in spawns)} monstros, nível {lv[0]}–{lv[-1]}")


if __name__ == "__main__":
    main()
