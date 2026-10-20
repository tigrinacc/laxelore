"""Textos das skills (descrição e efeito por nível) -> data/skills.json.

  python build_skill_texts.py <raiz do jogo> <projeto>

ClientRes Skill_SubInfo: 151 registros de 3680 bytes:
  +0 u32 id da skill | +4 u32 id | +8 nome (88) | +96 6 linhas de efeito (512 cada, com %d) | +3168 descrição (512)
Skill_S (PristonParam), uma linha por nível: blocos de efeito de 16 bytes a partir de +53;
  o bloco i tem o valor em +61+16i e o 2º valor (u16) em +65+16i. A linha i do Skill_SubInfo usa o bloco i
  (o 1º %d recebe o valor, o 2º o 2º valor). Conferido em Triple Slash, Staff Mastery, Hellfire...
Grava em cada skill: "desc", "desc_pt", "lines", "lines_pt" e em cada nível "effects": [[v, v2] x 6].
"""
import json
import os
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from build_godot_assets import table_rows, CLIENT, PARAM   # noqa: E402
from skill_texts_pt import LINES, DESCS   # noqa: E402


def cs(b):
    return b.split(b"\0")[0].replace(b"\xcd", b"").decode("latin1").strip()


def sub_info(res):
    from extract_data import pda_tables
    p = None
    for name in CLIENT:
        for root, _, files in os.walk(res):
            for f in files:
                if f.lower() == name.lower():
                    p = os.path.join(root, f)
                    break
            if p:
                break
        if p:
            break
    _, tables = pda_tables(p)
    d = dict(tables)["Skill_SubInfo"]
    out = {}
    for k in range((len(d) - 5) // 3680):
        r = d[5 + k * 3680: 5 + (k + 1) * 3680]
        sid = struct.unpack_from("<I", r)[0]
        out[sid] = {"name": cs(r[8:96]), "lines": [cs(r[96 + i * 512: 96 + (i + 1) * 512]) for i in range(6)],
                    "desc": cs(r[3168:3680])}
    return out


def main():
    game, proj = sys.argv[1], sys.argv[2]
    res = os.path.join(game, "resource")
    path = os.path.join(proj, "data", "skills.json")
    skills = json.load(open(path))
    info = sub_info(res)
    # tradução: casa pelo texto em inglês, na ordem em que aparecem
    en_lines, en_descs = [], []
    for sid in info:   # ordem do arquivo (a mesma de skill_texts_pt.py)
        for l in info[sid]["lines"]:
            if l and l not in en_lines:
                en_lines.append(l)
        if info[sid]["desc"] and info[sid]["desc"] not in en_descs:
            en_descs.append(info[sid]["desc"])
    tr = dict(zip(en_lines, LINES))
    tr.update(zip(en_descs, DESCS))
    rows = {struct.unpack_from("<I", r)[0]: r for r in table_rows(res, PARAM, "Skill_S")}
    n = 0
    for k, s in skills.items():
        sid = int(k)
        i = info.get(sid)
        if i:
            n += 1
            lines = i["lines"]
            while lines and not lines[-1]:
                lines = lines[:-1]
            s["desc"] = i["desc"]
            s["desc_pt"] = tr.get(i["desc"], i["desc"])
            s["lines"] = lines
            s["lines_pt"] = [tr.get(l, l) for l in lines]
        for L, lv in enumerate(s.get("levels", []), 1):
            r = rows.get(sid * 100 + L)
            if r is None:
                continue
            lv["effects"] = [[struct.unpack_from("<i", r, 61 + 16 * b)[0], struct.unpack_from("<H", r, 65 + 16 * b)[0]]
                             for b in range(6)]
            lv["range"] = struct.unpack_from("<H", r, 45)[0]
    json.dump(skills, open(path, "w"), indent=1, ensure_ascii=False)
    print(f"textos em {n} de {len(skills)} skills; {len(tr)} frases traduzidas")


if __name__ == "__main__":
    main()
