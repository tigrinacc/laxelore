#!/usr/bin/env python3
"""PROJETO: os degraus de nível alto (41-100) deixam de repetir a mesma peça tingida.

build_highlevel.py fez cada degrau alto com o modelo/peça do último degrau de 2008 (nível ~38-40) e uma cor por
degrau. Aqui cada degrau alto de uma linha passa a usar um modelo diferente da mesma família (os maiores degraus
das quatro linhas de qualidade e das variantes de 2008), mantendo a cor do degrau; o ícone é o do modelo escolhido,
tingido na mesma cor. As quatro linhas de qualidade começam em pontos diferentes da lista, para que o mesmo nível
não tenha o mesmo visual em todas. Armaduras, luvas e botas fazem o mesmo com as peças (part_code) da família.
Os acessórios (sem modelo) ficam como estão (use_unused_icons.py já deu arte original a parte deles).

Antes disso, cria a linha de nível alto que faltava: armadura, luvas e botas LEVES (Blade Runner, Ranger, Atalanta)
paravam no nível 39. Os 12 degraus novos seguem a linha normal (2111/2112/2113 0xx): mesmos níveis, nomes,
cores e o mesmo crescimento de defesa e preço em relação ao degrau 8 de cada uma.

Uso (depois de build_highlevel.py): python3 diversify_highlevel.py GODOT_PROJECT_DIR
"""
import json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from PIL import Image

proj = sys.argv[1]
ITEMS = os.path.join(proj, "data/items.json")
ICONS = os.path.join(proj, "assets/icons")
items = json.load(open(ITEMS, encoding="utf-8"))


def tint_icon(src, dst, color):
    im = Image.open(src).convert("RGBA")
    px = im.load()
    cr, cg, cb = (int(c * 255) for c in color)
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a == 0:
                continue
            lum = (0.3 * r + 0.59 * g + 0.11 * b) / 255.0
            k = 0.45
            px[x, y] = (min(255, int(r * (1 - k) + min(255, cr * lum * 1.35) * k)),
                        min(255, int(g * (1 - k) + min(255, cg * lum * 1.35) * k)),
                        min(255, int(b * (1 - k) + min(255, cb * lum * 1.35) * k)), a)
    im.save(dst)


# 0) linhas leves de nível alto (2121/2122/2123 009-020)
LIGHT = {"2121": ("2111", "Armadura ", "Armadura Leve "), "2122": ("2112", "Manoplas ", "Luvas Leves "),
         "2123": ("2113", "Botas ", "Botas Leves ")}
for lfam, (hfam, hname, lname) in LIGHT.items():
    lbase, hbase = items.get(lfam + "008"), items.get(hfam + "008")
    if not lbase or not hbase:
        continue
    hdef = max(1, hbase.get("defense", 1))
    for t in range(9, 21):
        hk, lk = f"{hfam}0{t:02d}", f"{lfam}0{t:02d}"
        h = items.get(hk)
        if not h:
            continue
        it = dict(lbase)
        k = h.get("defense", hdef) / hdef
        d = max(lbase.get("defense", 1) + 1, int(round(lbase.get("defense", 1) * k)))
        it.update(name=lname + h["name"].replace(hname, "", 1), name_ko="", req_level=h["req_level"], defense=d,
                  effects=[[10060, 0, d, 0]], price=int(round(lbase["price"] * h["price"] / max(1, hbase["price"]))),
                  durability=max(lbase.get("durability", 0), h.get("durability", 0)), tint=h["tint"], tier=h.get("tier", lbase.get("tier")))
        items[lk] = it

lines = {}
for k, it in items.items():
    if it.get("tint") and len(k) == 7:
        lines.setdefault(k[:-2], []).append(k)

done = 0
for pre, ks in sorted(lines.items()):
    ks.sort()
    first = items[ks[0]]
    kind = first.get("kind")
    is_part = bool(first.get("part_code"))
    if not (first.get("model") or is_part):
        continue
    fam = pre[:4]
    # candidatos: peças de 2008 da mesma família (e do mesmo tipo), dos degraus mais altos, sem repetir modelo
    seen, cands = set(), []
    pool = sorted(((v.get("req_level", 0), k, v) for k, v in items.items()
                   if len(k) == 7 and not v.get("tint") and v.get("kind") == kind and v.get("icon")
                   and (k.startswith(fam) or is_part)
                   and (v.get("part_code") if is_part else v.get("model"))
                   and os.path.exists(os.path.join(ICONS, v["icon"] + ".png"))), reverse=True)
    for lvl, k, v in pool:
        key = v.get("part_code") if is_part else v.get("model")
        if key in seen or lvl < 20:
            continue
        seen.add(key)
        cands.append((key, v["icon"]))
        if len(cands) >= 12:
            break
    if len(cands) < 3:
        continue
    # em ordem de nível crescente: os degraus mais altos ficam com os modelos dos maiores degraus de 2008;
    # cada linha de qualidade começa num ponto diferente
    cands.reverse()
    q = int(pre[-1]) if pre[-1].isdigit() else 0
    n = len(cands)
    for i, k in enumerate(ks):
        j = min(n - 1, int(i * n / len(ks)))
        key, icon = cands[(j + q) % n] if q and j < n - 1 else cands[j]
        it = items[k]
        if is_part:
            it["part_code"] = key
        else:
            it["model"] = key
        nicon = f"{icon}_v{i + 1}"
        tint_icon(os.path.join(ICONS, icon + ".png"), os.path.join(ICONS, nicon + ".png"), it["tint"])
        it["icon"] = nicon
        done += 1
json.dump(items, open(ITEMS, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print(f"{done} itens de nível alto com visual próprio")
