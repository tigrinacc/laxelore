#!/usr/bin/env python3
"""PROJETO: a progressão de nível alto (degraus 41-100, build_highlevel.py) segue a curva da versão antiga.

A tabela ITEM_S de 2007 (language/english/PristonParam.PDA) tem, por família, mais degraus do que o cliente de
2008 usa: armaduras, robes, escudos e acessórios vão até o degrau 20 (os degraus 9-20 só têm status, sem arte) e
as armas até o 11. Os degraus 9-20 são exatamente os 12 degraus de nível alto do jogo.

Para não quebrar o balanceamento (o degrau 20 de 2007 era do nível ~63; os monstros 60-100 foram ajustados à força
atual), usamos a FORMA da curva de 2007: o quanto cada degrau cresce. O valor de cada status no degrau k vai do
degrau 8 do cliente de 2008 (nível ~40) até o valor atual do último degrau (nível ~100), andando como a curva de
2007 anda do degrau 8 ao 20. Famílias de 2007 com menos de 20 degraus (armas) têm a curva prolongada por um ajuste
quadrático. Em cada família, a coluna de 2007 usada é a que mais se parece com o status principal de 2008 nos
degraus 1-8 (dano máximo, defesa, bloqueio ou o efeito do acessório).

Uso: python3 apply_2007_curve.py BIG_ROOT GODOT_PROJECT_DIR
"""
import json, os, struct, sys, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from build_godot_assets import table_rows, PARAM   # noqa: E402
from build_items import WEAPONS, OTHER   # noqa: E402

big, proj = sys.argv[1], sys.argv[2]
# a PristonParam de 2007 está em language/english; table_rows procura em <res>/system
tmp = tempfile.mkdtemp()
os.makedirs(os.path.join(tmp, "system"))
os.symlink(os.path.join(big, "resource/language/english/PristonParam.PDA"), os.path.join(tmp, "system/PristonParam.PDA"))
rows = {struct.unpack_from("<I", r)[0]: r for r in table_rows(tmp, PARAM, "ITEM_S")}
fam07 = {}
for iid, r in rows.items():
    pre = iid // 100
    kind = (WEAPONS.get(pre) or OTHER.get(pre) or (None,))[0]
    if kind:
        fam07.setdefault(kind, {})[iid % 100] = r

ITEMS = os.path.join(proj, "data/items.json")
items = json.load(open(ITEMS, encoding="utf-8"))


def main_stat(it):
    if it.get("atk_max"):
        return it["atk_max"]
    if it.get("defense"):
        return it["defense"]
    if it.get("block"):
        return it["block"]
    eff = [e for e in it.get("effects", []) if len(e) > 2 and e[2] > 0]
    return eff[0][2] if eff else 0


def columns(rs):
    """Candidatas: u8 e u16 em cada posição, só as que crescem sem cair."""
    n = len(rs)
    out = {}
    for o in range(32, 200):
        for w, fmt in ((1, "<B"), (2, "<H")):
            v = [struct.unpack_from(fmt, rs[t], o)[0] for t in range(n)]
            if len(set(v)) > 3 and all(b >= a for a, b in zip(v, v[1:])):
                out[(o, w)] = v
    return out


def corr(a, b):
    ma, mb = sum(a) / len(a), sum(b) / len(b)
    sa = sum((x - ma) ** 2 for x in a) ** 0.5
    sb = sum((y - mb) ** 2 for y in b) ** 0.5
    return sum((x - ma) * (y - mb) for x, y in zip(a, b)) / (sa * sb) if sa and sb else 0


def extend(v, n=20):
    """Prolonga a curva até n degraus (ajuste quadrático nos últimos 6)."""
    v = list(v)
    if len(v) >= n:
        return v[:n]
    xs = list(range(len(v) - 6, len(v)))
    ys = v[-6:]
    # mínimos quadrados para y = a + b x + c x²
    import itertools
    S = [[sum(x ** (i + j) for x in xs) for j in range(3)] for i in range(3)]
    T = [sum(y * x ** i for x, y in zip(xs, ys)) for i in range(3)]
    # Cramer
    def det(m): return (m[0][0] * (m[1][1] * m[2][2] - m[1][2] * m[2][1]) - m[0][1] * (m[1][0] * m[2][2] - m[1][2] * m[2][0])
                        + m[0][2] * (m[1][0] * m[2][1] - m[1][1] * m[2][0]))
    D = det(S)
    coef = []
    for k in range(3):
        m = [row[:] for row in S]
        for i in range(3):
            m[i][k] = T[i]
        coef.append(det(m) / D)
    while len(v) < n:
        x = len(v)
        v.append(max(v[-1], coef[0] + coef[1] * x + coef[2] * x * x))
    return v


shapes = {}
for kind, tiers in fam07.items():
    ts = [tiers[t] for t in sorted(tiers) if t >= 1]
    if len(ts) < 9:
        continue
    # referência de 2008: o status principal dos degraus 1-8 da linha de qualidade 0 dessa família
    ref = None
    for k, it in items.items():
        if it.get("kind") == kind and len(k) == 7 and k.endswith("01") and k[-3] == "0" and not it.get("tint"):
            seq = [main_stat(items.get(k[:-2] + f"{t:02d}", {})) for t in range(1, 9)]
            if all(seq):
                ref = seq
                break
    if not ref:
        continue
    best, bc = None, -2
    for key, v in columns(ts).items():
        c = corr(v[:8], ref)
        if c > bc:
            best, bc = v, c
    if best is None:
        continue
    v = extend(best)
    shapes[kind] = [(v[t] - v[7]) / (v[19] - v[7]) if v[19] != v[7] else (t - 7) / 12 for t in range(8, 20)]
    print(f"{kind:16} curva de 2007 (corr {bc:.2f}): " + " ".join(f"{s:.2f}" for s in shapes[kind]))
# famílias sem 2007 equivalente usam a da mais parecida
for kind, src in (("light armor", "armor"), ("light gloves", "gauntlet"), ("light boots", "sabaton"), ("crossbow", "bow")):
    if src in shapes:
        shapes.setdefault(kind, shapes[src])

NUM = ("atk_min", "atk_max", "defense", "block", "price", "durability", "absorb", "attack_rating", "magic", "carry", "avoid")
changed = 0
lines = {}
for k, it in items.items():
    if it.get("tint") and len(k) == 7:
        lines.setdefault(k[:-2], []).append(k)
for pre, ks in lines.items():
    ks.sort()
    base = items.get(pre + "08")
    kind = items[ks[0]].get("kind")
    if base is None or kind not in shapes or len(ks) < 2:
        continue
    sh = shapes[kind]
    # o último degrau (valor atual, nível ~100) fica; os do meio seguem a forma da curva de 2007
    last = items[ks[-1]]
    for i, k in enumerate(ks):
        s = sh[min(i, len(sh) - 1)] if len(ks) == 12 else (i + 1) / len(ks)
        it = items[k]
        for f in NUM:
            if isinstance(base.get(f), (int, float)) and isinstance(last.get(f), (int, float)) and last[f] != base[f]:
                it[f] = int(round(base[f] + s * (last[f] - base[f])))
        effs = []
        for j, e in enumerate(it.get("effects", [])):
            be = next((b for b in base.get("effects", []) if b[0] == e[0] and b[1] == e[1]), None)
            le = next((b for b in last.get("effects", []) if b[0] == e[0] and b[1] == e[1]), None)
            if be and le:
                e = [e[0], e[1]] + [int(round(be[x] + s * (le[x] - be[x]))) if x < len(be) and x < len(le) else e[x] for x in range(2, len(e))]
            effs.append(e)
        it["effects"] = effs
        if it.get("atk_min") and it.get("atk_max") and it["atk_min"] > it["atk_max"]:
            it["atk_min"], it["atk_max"] = it["atk_max"], it["atk_min"]
        changed += 1
json.dump(items, open(ITEMS, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print(f"{changed} itens de nível alto na curva de 2007 ({len(shapes)} famílias)")
