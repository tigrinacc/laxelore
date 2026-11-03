#!/usr/bin/env python3
"""Gera docs/EQUIPAMENTOS.md: os equipamentos de cada classe em ordem de nível (armas, escudo, armaduras, luvas,
botas, tiara e acessórios), com as imagens do jogo de cada um equipado (docs/img/armas e docs/img/armaduras,
geradas por tests/WeaponAudit.cs e tests/ArmorAudit.cs "usaveis").

Uso: python3 build_class_docs.py catalog.json GODOT_PROJECT_DIR
"""
import json, os, sys

cat, root = sys.argv[1], sys.argv[2]
items = json.load(open(cat, encoding="utf-8"))
stat = json.load(open(os.path.join(root, "data/stat_names.json"), encoding="utf-8"))
CLASSES = [(1, "Fighter", "fighter"), (2, "Mechanician", "mechanician"), (3, "Blade Runner", "bladerunner"), (4, "Ranger", "ranger"),
           (5, "Knight", "knight"), (6, "Atalanta", "atalanta"), (7, "Magician", "magician"), (8, "Priest", "priest")]
# mesmo mapa de tests/WeaponAudit.cs
WEAPONS = {1: ["one-hand sword", "one-hand axe", "one-hand mace", "two-hand sword", "two-hand axe", "two-hand hammer", "shield"],
           2: ["one-hand axe", "one-hand mace", "two-hand axe", "two-hand hammer", "shield"], 3: ["claw", "scythe"], 4: ["bow"],
           5: ["one-hand sword", "two-hand sword", "one-hand mace", "shield"], 6: ["javelin", "shield"], 7: ["staff"], 8: ["staff", "one-hand mace"]}
KPT = {"one-hand sword": "Espadas de uma mão", "one-hand axe": "Machados de uma mão", "one-hand mace": "Maças", "two-hand sword": "Espadas de duas mãos",
       "two-hand axe": "Machados de duas mãos", "two-hand hammer": "Martelos", "shield": "Escudos", "claw": "Garras", "scythe": "Foices",
       "bow": "Arcos", "javelin": "Lanças", "staff": "Cajados", "body": "Armaduras / robes", "arms": "Luvas", "feet": "Botas", "head": "Tiaras",
       "belt": "Cintos", "ring": "Anéis", "amulet": "Colares"}


def fits(r, c):
    cl = [int(x) for x in r["classes"].split(",") if x]
    return r["lvl"] > 0 and (not cl or c in cl)


def base_line(r):
    # linha base de cada família (dígito de qualidade 0) e as raras; as outras linhas de qualidade têm o mesmo nome
    return len(r["id"]) == 7 and (r["id"][4] == "0" or r["id"].startswith(("1129", "1199")))


def main_val(r):
    if r["atk"]:
        return f"dano {r['atk']}"
    if r["def"]:
        return f"defesa {r['def']}"
    if r["block"]:
        return f"bloqueio {r['block']}%"
    out = []
    for e in (r["effects"] or "").split(";"):
        if e:
            p = [int(x) for x in e.split(",")]
            out.append(f"{stat.get(str(p[0]), p[0])} +{p[2]}{'%' if p[1] == 1 else ''}")
    return ", ".join(out[:2]) or "-"


def table(rows):
    md = ["| Nível | Item | Principal |", "|---|---|---|"]
    for r in rows:
        md.append(f"| {r['lvl']} | {r['name']} | {main_val(r)} |")
    return md


md = ["# Equipamentos por classe", "",
      "Gerado do próprio jogo (`core/tests --catalog` + `LaxeLore_Toolkit/tools/build_class_docs.py`). Em cada classe: as armas",
      "(linha base de cada família, do nível 1 ao 100, mais as raras) e as armaduras que ela veste, em ordem de nível, com as",
      "imagens do personagem equipado. As armas têm mais 3 linhas de qualidade com os mesmos nomes (status melhores) e as",
      "variantes de 2008 (de Elite, Real, Imperial) — todas em [ITENS.md](ITENS.md).", "",
      "Acima do nível 40 cada degrau tem modelo e cor próprios (`diversify_highlevel.py`).", ""]
for cid, cname, slug in CLASSES:
    md += [f"## {cname}", ""]
    md += [f"![Armas {cname} (homem)](img/armas/{slug}_man.jpg)", "", f"![Armas {cname} (mulher)](img/armas/{slug}_woman.jpg)", ""]
    for k in WEAPONS[cid]:
        rows = sorted([r for r in items if r["kind"] == k and fits(r, cid) and base_line(r)], key=lambda r: (r["lvl"], r["id"]))
        if rows:
            md += [f"### {KPT[k]}", ""] + table(rows) + [""]
    md += [f"![Armaduras {cname} (homem)](img/armaduras/{slug}_man.jpg)", "", f"![Armaduras {cname} (mulher)](img/armaduras/{slug}_woman.jpg)", ""]
    for slot in ("body", "arms", "feet", "head"):
        rows = sorted([r for r in items if r["slot"] == slot and fits(r, cid) and len(r["id"]) == 7], key=lambda r: (r["lvl"], r["id"]))
        if rows:
            md += [f"### {KPT[slot]}", ""] + table(rows) + [""]
md += ["## Acessórios (todas as classes)", ""]
for slot in ("belt", "ring", "amulet"):
    rows = sorted([r for r in items if r["slot"] == slot and r["lvl"] > 0 and len(r["id"]) == 7], key=lambda r: (r["lvl"], r["id"]))
    md += [f"### {KPT[slot]}", ""] + table(rows) + [""]
open(os.path.join(root, "docs/EQUIPAMENTOS.md"), "w", encoding="utf-8").write("\n".join(md))
print("docs/EQUIPAMENTOS.md")
