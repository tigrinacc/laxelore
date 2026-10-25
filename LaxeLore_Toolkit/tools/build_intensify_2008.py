#!/usr/bin/env python3
"""
Refinamento e conjuntos do cliente LaxeLore de dez/2008 -> data/intensify.json

Uso: python3 -I build_intensify_2008.py <raiz LaxeLore-Big> <projeto LaxeLore>

Tabelas (Param.pda):
  Intensify (68 bytes)          id = tipo<<8 | n; +10 nome (EUC-KR); +44 n (1..78); +48 código StateEffect; +56 valor; +60 2º valor
                                tipo 1 ataque físico (13110), 2 ataque mágico (13140), 3 defesa (10060), 4 HP, 5 MP
                                (4 e 5 vêm com o código 10050 no cliente; aqui viram 10190/10200, como dizem os nomes 생명력/기력).
                                PROJETO: n = nível exigido do item; o valor é o bônus no refinamento máximo (+11),
                                repartido por igual em cada nível de refino.
  IntensifyMaterail (32 bytes)  id = nível<<8 | tipo; +12 pedra (Obsidiana/Opala/Topázio/Granatas/Água-marinha C/B/A);
                                +16 acessório 1, +20 qtd, +24 acessório 2, +28 qtd (Lucidi, Sereneo, Padeo...)
  SetItem (180 bytes)           +8 nome; +40..+76 itens; +80 blocos de 6 int: -1, u16 código | u16 ?, u16 ? | u16 valor
                                PROJETO: os blocos valem com 2, 3 e 4 peças, na ordem.
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_2008 import Tables, ko   # noqa: E402

i32 = lambda r, o: struct.unpack_from("<i", r, o)[0]   # noqa: E731
u16 = lambda r, o: struct.unpack_from("<H", r, o)[0]   # noqa: E731

TYPES = {1: ("Ataque físico", "weapon"), 2: ("Ataque mágico", "staff"), 3: ("Defesa", "armor"), 4: ("HP", "armor"), 5: ("MP", "armor")}
CODE_FIX = {4: 10190, 5: 10200}
SET_PT = {"날카로운 바람": "Vento Cortante", "어둠 그림자": "Sombra Escura", "달빛 요정": "Fada do Luar", "정령의 축복": "Bênção dos Espíritos"}


# garra, foice e lança não têm brilho na IntensifyEffect de 2008 (PROJETO: usam o de uma arma parecida)
GLOW_PROJETO = {"claw": 425101, "scythe": 425102, "javelin": 425102}


def main():
    big, proj = sys.argv[1], sys.argv[2]
    T = Tables(os.path.join(big, "resource"))
    out = {"_nota": "Refinamento (Intensify, IntensifyMaterail) e conjuntos (SetItem) do cliente 2008. Ver tools/build_intensify_2008.py.",
           "types": {}, "materials": {}, "sets": []}
    for r in T.rows("Intensify"):
        t, n = i32(r, 0) >> 8, i32(r, 44)
        d = out["types"].setdefault(str(t), {"name": TYPES[t][0], "name_ko": ko(r[10:44]), "target": TYPES[t][1],
                                             "code": CODE_FIX.get(t, i32(r, 48)), "values": {}})
        d["values"][str(n)] = [i32(r, 56), i32(r, 60)]
    for r in T.rows("IntensifyMaterail"):
        lv, t = i32(r, 0) >> 8, i32(r, 0) & 0xff
        mats = [[str(i32(r, 12)), 1]]
        for o in (16, 24):
            if i32(r, o) > 0:
                mats.append([str(i32(r, o)), max(1, i32(r, o + 4))])
        out["materials"][f"{lv}:{t}"] = mats
    for r in T.rows("SetItem"):
        items = [str(i32(r, o)) for o in range(40, 80, 4) if i32(r, o) > 0]
        bonus = []
        for k, o in enumerate(range(80, 180 - 23, 24)):
            if i32(r, o) != -1:
                continue
            code, val = u16(r, o + 4), u16(r, o + 10)
            if code:
                bonus.append({"pieces": k + 2, "code": code, "value": val})
        nk = ko(r[8:40])
        out["sets"].append({"id": i32(r, 0), "name": SET_PT.get(nk, nk), "name_ko": nk, "items": items, "bonus": bonus})
    # brilho do refino (IntensifyEffect): efeitos 425GG01..425GG13 por nível de refino; o grupo GG depende do tipo de arma
    items = json.load(open(os.path.join(proj, "data", "items.json"), encoding="utf-8"))
    glow = {}
    for r in T.rows("IntensifyEffect"):
        iid, fx = str(i32(r, 0)), i32(r, 12)
        kind = items.get(iid, {}).get("kind")
        if kind and fx > 0:
            glow.setdefault(kind, fx // 100)
    for kind, g in GLOW_PROJETO.items():
        glow.setdefault(kind, g)
    out["glow"] = glow
    out["glow_projeto"] = sorted(GLOW_PROJETO)
    json.dump(out, open(os.path.join(proj, "data", "intensify.json"), "w"), indent=1, ensure_ascii=False)
    print("tipos", len(out["types"]), "materiais", len(out["materials"]), "conjuntos", [(s["name_ko"], s["bonus"]) for s in out["sets"]])


if __name__ == "__main__":
    main()
