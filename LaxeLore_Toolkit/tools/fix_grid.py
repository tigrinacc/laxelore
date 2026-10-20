"""Correções na grade (.grid) depois de object_collision.py e do GroundBake (Godot).

  python fix_grid.py <projeto>

1. Navio: o ponto de chegada de cada porto (tabela PORTAL) fica no convés do navio. A colisão
   de objetos bloqueou a amurada justo onde a prancha encosta, então o convés virava uma ilha
   (274 células em Sprits Island) e o jogador não conseguia descer. Aqui abrimos um corredor
   de 3 células pelo caminho andável (ignorando o bloqueio) até a área principal do mapa.
2. Bordas: células não andáveis vizinhas de células andáveis recebem a altura média das
   andáveis. A altura é interpolada entre células; sem isso, andar na beira de um píer ou
   palco puxava o personagem para baixo (ele "afundava" no chão).
"""
import json
import os
import struct
import sys
from collections import deque

import numpy as np


def load(path):
    b = bytearray(open(path, "rb").read())
    assert b[:4] == b"LXGR"
    w, h = struct.unpack_from("<2I", b, 8)
    n = w * h
    hs = np.frombuffer(b, np.float32, n, 20).reshape(h, w).copy()
    wk = np.frombuffer(b, np.uint8, n, 20 + 4 * n).reshape(h, w).copy()
    bl = np.frombuffer(b, np.uint8, n, 20 + 5 * n).reshape(h, w).copy()
    return b, w, h, hs, wk, bl


def save(path, b, w, h, hs, wk, bl):
    n = w * h
    b[20:20 + 4 * n] = hs.astype(np.float32).tobytes()
    b[20 + 4 * n:20 + 5 * n] = wk.tobytes()
    b[20 + 5 * n:20 + 6 * n] = bl.tobytes()
    open(path, "wb").write(bytes(b))


def components(ok):
    """Rótulo de componente conexo (4 vizinhos) de cada célula andável."""
    from scipy import ndimage
    lab, n = ndimage.label(ok)
    return lab, n


def carve_ports(w, h, wk, bl, arrivals):
    ok = (wk == 1) & (bl == 0)
    lab, _ = components(ok)
    sizes = np.bincount(lab.ravel())
    sizes[0] = 0
    main = int(sizes.argmax())
    opened = 0
    for ax, ay in arrivals:
        if lab[ay, ax] == main:
            continue
        # BFS pelas células andáveis (o bloqueio de objeto é ignorado) até a área principal
        prev = {(ax, ay): None}
        dq = deque([(ax, ay)])
        goal = None
        while dq:
            x, y = dq.popleft()
            if lab[y, x] == main:
                goal = (x, y)
                break
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and wk[ny, nx] == 1 and (nx, ny) not in prev:
                    prev[(nx, ny)] = (x, y)
                    dq.append((nx, ny))
        if goal is None:
            print(f"  porto ({ax},{ay}): sem caminho andável até a área principal")
            continue
        c = goal
        while c is not None:
            x, y = c
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < w and 0 <= ny < h and wk[ny, nx] == 1 and bl[ny, nx]:
                        bl[ny, nx] = 0
                        opened += 1
            c = prev[c]
    return opened


def smooth_edges(hs, wk, bl):
    ok = (wk == 1) & (bl == 0)
    h, w = hs.shape
    s = np.zeros_like(hs)
    c = np.zeros_like(hs)
    pad_h = np.pad(hs, 1)
    pad_ok = np.pad(ok, 1)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            if dx == 0 and dy == 0:
                continue
            sh = pad_h[1 + dy:1 + dy + h, 1 + dx:1 + dx + w]
            so = pad_ok[1 + dy:1 + dy + h, 1 + dx:1 + dx + w]
            s += np.where(so, sh, 0)
            c += so
    edge = (~ok) & (c > 0)
    mean = np.divide(s, np.maximum(c, 1))
    fix = edge & (np.abs(mean - hs) > 0.3)
    hs[fix] = mean[fix]
    return int(fix.sum())


def main():
    proj = sys.argv[1]
    world = json.load(open(os.path.join(proj, "data", "world.json")))
    for m in world["maps"].values():
        path = os.path.join(proj, "assets", "maps", m["folder"] + ".grid")
        if not os.path.exists(path):
            continue
        b, w, h, hs, wk, bl = load(path)
        arrivals = [tuple(p["arrival"]) for p in m.get("ports", [])]
        opened = carve_ports(w, h, wk, bl, arrivals)
        edges = smooth_edges(hs, wk, bl)
        save(path, b, w, h, hs, wk, bl)
        print(f"{m['folder']}: {opened} células desbloqueadas no navio, {edges} bordas suavizadas")


if __name__ == "__main__":
    main()
