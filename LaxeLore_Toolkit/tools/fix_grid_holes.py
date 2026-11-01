#!/usr/bin/env python3
"""
fix_grid_holes — tapa "buracos" na grade (.grid) do projeto Godot: células andáveis bem mais baixas que quase
todas as vizinhas (ex.: a emenda da prancha do navio de Mioden caía no nível do mar e o personagem afundava).

  fix_grid_holes.py GODOT_PROJECT_DIR [pasta ...] [--dry]

Uma célula andável vira a mediana das vizinhas altas quando pelo menos 6 das 8 vizinhas andáveis estão mais de
1,2 m acima dela, ou quando a altura é exatamente 0 (falha do .PCC) e pelo menos 3 vizinhas estão altas. Duas passadas (buracos de 2 células também fecham).
"""
import struct, sys, os, glob
import numpy as np

def fix(path, dry):
    d = bytearray(open(path, 'rb').read())
    W, H = struct.unpack_from('<II', d, 8); n = W * H
    h = np.frombuffer(bytes(d), np.float32, n, 20).reshape(H, W).copy()
    walk = np.frombuffer(bytes(d), np.uint8, n, 20 + 4 * n).reshape(H, W) != 0
    total = 0
    for it in range(4):
        P = np.pad(h, 1, constant_values=np.nan)
        Wp = np.pad(walk, 1, constant_values=False)
        neigh = []; nw = []
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dx == 0 and dy == 0: continue
                neigh.append(P[1 + dy:H + 1 + dy, 1 + dx:W + 1 + dx]); nw.append(Wp[1 + dy:H + 1 + dy, 1 + dx:W + 1 + dx])
        N = np.stack(neigh); NW = np.stack(nw)
        high = NW & (N > h[None] + 1.2)
        cnt = high.sum(0)
        # células com altura exatamente 0 no meio de chão alto são falha do .PCC (a cidade de Mioden tem centenas)
        zero = walk & (h == 0.0) & (cnt >= 3)
        sel = walk & ((cnt >= 6) | zero)
        if not sel.any(): break
        Nh = np.where(high, N, np.nan)
        med = np.nanmedian(Nh[:, sel], axis=0)
        h[sel] = med
        total += int(sel.sum())
    if total and not dry:
        d[20:20 + 4 * n] = h.astype(np.float32).tobytes()
        open(path, 'wb').write(d)
    return total

# pranchas que a grade não tem: (pasta, x0, x1, y0, y1) — a faixa vira rampa entre a coluna x0-1 e x1+1;
# o resto do vão (fundo do mar entre o navio e o cais) fica não andável
BRIDGES = [("Mioden", 9, 13, 269, 276, 255, 295)]

def bridges(path, name, dry):
    out = 0
    for (mp, x0, x1, y0, y1, gy0, gy1) in BRIDGES:
        if mp != name: continue
        d = bytearray(open(path, 'rb').read())
        W, H = struct.unpack_from('<II', d, 8); n = W * H
        h = np.frombuffer(bytes(d), np.float32, n, 20).reshape(H, W).copy()
        walk = np.frombuffer(bytes(d), np.uint8, n, 20 + 4 * n).reshape(H, W).copy()
        for y in range(y0, y1 + 1):
            a, b = h[y, x0 - 1], h[y, x1 + 1]
            for x in range(x0, x1 + 1):
                t = (x - x0 + 1) / (x1 - x0 + 2)
                h[y, x] = a + (b - a) * t; walk[y, x] = 1; out += 1
        for y in range(gy0, gy1 + 1):
            if y0 <= y <= y1: continue
            for x in range(x0, x1 + 2):
                if walk[y, x] and h[y, x] < 1.0: walk[y, x] = 0; out += 1
        if not dry:
            d[20:20 + 4 * n] = h.astype(np.float32).tobytes(); d[20 + 4 * n:20 + 5 * n] = walk.tobytes()
            open(path, 'wb').write(d)
    return out

def main():
    proj = sys.argv[1]
    dry = '--dry' in sys.argv
    only = [a for a in sys.argv[2:] if not a.startswith('--')]
    for g in sorted(glob.glob(os.path.join(proj, 'assets/maps/*.grid'))):
        name = os.path.basename(g)[:-5]
        if only and name not in only: continue
        print(f'{name}: {fix(g, dry)} células tapadas, {bridges(g, name, dry)} de prancha')

if __name__ == '__main__':
    main()
