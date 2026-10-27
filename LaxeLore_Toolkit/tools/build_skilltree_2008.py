#!/usr/bin/env python3
"""
build_skilltree_2008 — árvore de skills da janela INTER_SKILLINFO_WINDOW (cliente de dez/2008).

  build_skilltree_2008.py BIG_ROOT GODOT_PROJECT_DIR

Tabela SkillTreeUI (36 bytes): +0 id, +4 id, +8 u16 classe base (1 Fighter, 3 Blade Runner, 4 Ranger,
7 Magician, 8 Priest; as outras classes não têm árvore no cliente), +10 u16 aba (1 passivas, 2 ativas),
+12 u32 linha (1..5), +16 5 × u32 código da skill por coluna (0 = vazio). Código = id do SkillBase × 10
(o nível 0); no projeto a skill de 2008 é 10000 + id do SkillBase.

Gera data/skill_tree_ui.json: {"<classe>": {"passive": [[índice 0..19, id], ...], "active": [...]}}
(índice = (linha - 1) * 5 + coluna, a ordem das 20 caixas da janela).
"""
import json, os, struct, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from build_2008 import Tables   # noqa: E402

def main():
    big, proj = sys.argv[1], sys.argv[2]
    T = Tables(os.path.join(big, "resource"))
    skills = json.load(open(os.path.join(proj, "data", "skills.json"), encoding="utf-8"))
    out, missing = {}, []
    for r in T.rows("SkillTreeUI"):
        _, _, cls, tab, row, *cols = struct.unpack("<IIHHI5I", r)
        if row < 1 or row > 4:
            continue
        d = out.setdefault(str(cls), {"passive": [], "active": []})
        for c, code in enumerate(cols):
            if not code:
                continue
            sid = 10000 + code // 10
            if str(sid) not in skills:
                missing.append(sid); continue
            d["passive" if tab == 1 else "active"].append([(row - 1) * 5 + c, sid])
    doc = {"_doc": "Árvore de skills de 2008 (tabela SkillTreeUI): índice da caixa (0..19) e id da skill, por classe base e aba. "
                   "Gerado por tools/build_skilltree_2008.py.", **out}
    json.dump(doc, open(os.path.join(proj, "data", "skill_tree_ui.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("classes:", sorted(out), "faltando:", sorted(set(missing)))

if __name__ == "__main__":
    main()
