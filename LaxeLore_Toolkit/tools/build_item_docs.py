#!/usr/bin/env python3
"""Gera a documentação dos itens: docs/ITENS.md (tabelas por categoria, em ordem de nível) e as folhas de ícones
em docs/img/itens/<categoria>.png (o ícone do jogo com nome e nível embaixo).

Uso:
    cd LaxeLore/core/tests && dotnet run -- ../.. --catalog /caminho/catalog.json
    python3 build_item_docs.py /caminho/catalog.json /caminho/LaxeLore

O catálogo vem do próprio jogo (GameDb já com as correções: variantes de 2008 com nome e nível, etc.).
"""
import json, os, re, sys
from PIL import Image, ImageDraw, ImageFont

cat_path, root = sys.argv[1], sys.argv[2]
items = json.load(open(cat_path, encoding="utf-8"))
stat = json.load(open(os.path.join(root, "data/stat_names.json"), encoding="utf-8"))
ICONS = os.path.join(root, "assets/icons")
OUT_IMG = os.path.join(root, "docs/img/itens")
os.makedirs(OUT_IMG, exist_ok=True)
open(os.path.join(root, "docs/img/.gdignore"), "w").close()   # o Godot não importa as imagens da documentação

TECH = re.compile(r"^[A-Za-z]+\d*_\d+_\d+$")
CLASSES = {1: "Fighter", 2: "Mechanician", 3: "Blade Runner", 4: "Ranger", 5: "Knight", 6: "Atalanta", 7: "Magician", 8: "Priest"}

GROUPS = [
    ("Espadas de uma mão", "weapon", "one-hand sword"), ("Espadas de duas mãos", "weapon", "two-hand sword"),
    ("Machados de uma mão", "weapon", "one-hand axe"), ("Machados de duas mãos", "weapon", "two-hand axe"),
    ("Maças", "weapon", "one-hand mace"), ("Martelos de duas mãos", "weapon", "two-hand hammer"),
    ("Garras", "weapon", "claw"), ("Foices", "weapon", "scythe"), ("Lanças (dardos)", "weapon", "javelin"),
    ("Arcos", "weapon", "bow"), ("Cajados", "weapon", "staff"), ("Escudos", "shield", "shield"),
    ("Armaduras (pesadas e normais)", "body", "armor"), ("Armaduras leves", "body", "light armor"), ("Robes", "body", "robe"),
    ("Manoplas", "arms", "gauntlet"), ("Luvas leves", "arms", "light gloves"), ("Luvas (robe)", "arms", "glove"),
    ("Sabatons", "feet", "sabaton"), ("Botas leves", "feet", "light boots"), ("Botas (robe)", "feet", "boots"),
    ("Tiaras", "head", "circlet"), ("Cintos", "belt", "belt"), ("Anéis", "ring", "ring"), ("Colares", "amulet", "amulet"),
    ("Sheltoms", "sheltom", "sheltom"),
    ("Elixires", None, "elixir"), ("Pergaminhos", None, "scroll"), ("Cristais de invocação", None, "summon crystal"),
    ("Gemas de refino", None, "gem"),
]
CONSUMABLE = {"elixir", "scroll", "summon crystal", "gem"}


def match(r, slot, kind):
    return (slot is None or r["slot"] == slot) and r["kind"] == kind


def origin(r):
    if TECH.match(r["ko"] or ""):
        return "variante 2008"
    if r["tint"]:
        return "nível alto (tingido)"
    if r["model"] in ("21110004", "21110005", "21110006"):   # add_unused_weapons.py
        return "modelo 2008 sem item (raro)"
    if not r["ko"]:
        return "projeto"
    return "2008"


def effects(r):
    out = []
    for e in (r["effects"] or "").split(";"):
        if not e:
            continue
        p = [int(x) for x in e.split(",")]
        if p[0] in (13120, 13130, 10060) and p[1] == 0:
            continue   # dano e defesa já estão nas colunas
        name = stat.get(str(p[0]), str(p[0]))
        out.append(f"{name} +{p[2]}{'%' if p[1] == 1 else ''}")
    return ", ".join(out)


def anchor(t):
    # âncora do GitHub: minúsculas, sem pontuação, espaços viram hífen (acentos ficam)
    t = t.lower()
    t = re.sub(r"[^\w\- ]", "", t)
    return t.replace(" ", "-")


def slug(s):
    s = s.lower()
    for a, b in (("á", "a"), ("ã", "a"), ("é", "e"), ("ç", "c"), ("õ", "o"), ("í", "i"), ("ó", "o")):
        s = s.replace(a, b)
    return re.sub(r"[^a-z0-9]+", "_", s).strip("_")


try:
    font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 11)
    fontb = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 11)
except OSError:
    font = fontb = ImageFont.load_default()


def sheet(rows, path):
    W, CW, CH = 10, 132, 108
    H = (len(rows) + W - 1) // W
    im = Image.new("RGB", (W * CW, max(1, H) * CH), (28, 24, 22))
    d = ImageDraw.Draw(im)
    for i, r in enumerate(rows):
        x, y = (i % W) * CW, (i // W) * CH
        ip = os.path.join(ICONS, r["icon"] + ".png")
        if r["icon"] and os.path.exists(ip):
            ic = Image.open(ip).convert("RGBA").resize((56, 56))
            im.paste(ic, (x + (CW - 56) // 2, y + 4), ic)
        col = (255, 200, 90) if origin(r) == "variante 2008" else (170, 200, 255) if r["tint"] else (230, 225, 210)
        name = r["name"]
        lines, cur = [], ""
        for w in name.split():
            if len(cur) + len(w) + 1 > 20:
                lines.append(cur); cur = w
            else:
                cur = (cur + " " + w).strip()
        lines.append(cur)
        for k, ln in enumerate(lines[:2]):
            tw = d.textlength(ln, font=font)
            d.text((x + (CW - tw) / 2, y + 62 + 12 * k), ln, fill=col, font=font)
        lv = f"nv {r['lvl']}"
        tw = d.textlength(lv, font=fontb)
        d.text((x + (CW - tw) / 2, y + 88), lv, fill=(150, 150, 150), font=fontb)
    im.save(path)


md = ["# Itens do LaxeLore — catálogo", "",
      "Gerado do próprio jogo (`core/tests --catalog` + `LaxeLore_Toolkit/tools/build_item_docs.py`). Os valores são os finais,",
      "com as correções do `GameDb` (variantes de 2008 com nome e nível, nível alto, etc.). Para cada categoria: a folha de",
      "ícones (como aparecem no inventário, com nome e nível) e a tabela em ordem de nível.", "",
      "**Origem:** `2008` = tabela original do cliente de dez/2008 · `variante 2008` = itens do cliente que vinham só com nome",
      "técnico (Sword1_5_04…) e viraram a progressão dos níveis 40–100, com modelo e ícone próprios (nome em laranja nas",
      "folhas) · `nível alto (tingido)` = itens PROJETO do 41 ao 100, cópia tingida da peça do nível ~38 (nome em azul) ·",
      "`modelo 2008 sem item (raro)` = armas que o cliente tinha prontas (modelo 3D) mas sem item; ícone gerado do modelo.", "",
      f"Total: **{sum(1 for r in items if r['kind'] not in CONSUMABLE)} equipamentos** e {sum(1 for r in items if r['kind'] in CONSUMABLE)} consumíveis especiais (elixires, pergaminhos, cristais e gemas). Armaduras vestidas em cada classe (imagens do jogo): [ARMADURAS.md](ARMADURAS.md).", "", "## Índice", ""]
for title, slot, kind in GROUPS:
    n = sum(1 for r in items if match(r, slot, kind))
    if n:
        md.append(f"- [{title}](#{anchor(title)}) — {n}")
md.append("")
for title, slot, kind in GROUPS:
    rows = sorted([r for r in items if match(r, slot, kind)], key=lambda r: (r["lvl"], r["id"]))
    if not rows:
        continue
    fn = slug(title) + ".png"
    sheet(rows, os.path.join(OUT_IMG, fn))
    md += [f"## {title}", "", f"![{title}](img/itens/{fn})", ""]
    if kind in CONSUMABLE:
        md += ["| Nível | Id | Nome | Efeito | Invoca | Duração | Cai de monstros (nível, chance) | Preço |", "|---|---|---|---|---|---|---|---|"]
        for r in rows:
            dur = (f"{r['duration'] // 60} min" if r["duration"] >= 60 else f"{r['duration']} s") if r.get("duration") else "-"
            md.append(f"| {r['lvl'] or '-'} | `{r['id']}` | {r['name']} | {r.get('desc') or '-'} | {r.get('summon') or '-'} | {dur} | {r.get('drop') or '-'} | {r['price']} |")
        md.append("")
        continue
    weap = slot in ("weapon",)
    head = "| Nível | Id | Nome | " + ("Dano | Vel. | Acerto | " if weap else "Defesa | Bloqueio | " if slot in ("shield", "body", "arms", "feet", "head") else "") + "Outros | Classes | Preço | Origem |"
    md += [head, "|" + "---|" * (head.count("|") - 1)]
    for r in rows:
        cls = ", ".join(CLASSES.get(int(c), c) for c in r["classes"].split(",") if c) or "todas"
        mid = ""
        if weap:
            mid = f"{r['atk'] or '-'} | {r['spd'] / 100:.1f} | {r['ar'] or '-'} | "
        elif slot in ("shield", "body", "arms", "feet", "head"):
            mid = f"{r['def'] or '-'} | {r['block'] or '-'} | "
        md.append(f"| {r['lvl']} | `{r['id']}` | {r['name']} | {mid}{effects(r) or '-'} | {cls} | {r['price']} | {origin(r)} |")
    md.append("")
open(os.path.join(root, "docs/ITENS.md"), "w", encoding="utf-8").write("\n".join(md))
print("docs/ITENS.md e", len(GROUPS), "folhas")
