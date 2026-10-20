"""Animações e efeitos para as skills que não têm nenhum no cliente original.

  python fill_skill_anims.py <projeto>        (rodar depois de build_world.py)

O PTGameD.exe desta versão só traz animação (SkillEffect.pda SkillInfo + ClientRes Skill +40) para as
skills das camadas 1 e 2. As camadas 3 a 5 existem só na tabela Skill_S: sem animação, sem efeito .nif e
sem ícone. Para que todas funcionem no jogo, este script empresta:

  1. animações de personagem que existem nos .kf mas nenhuma tabela usa, quando são da mesma classe
     (o 4º dígito do nome é a classe: 8114xxxx Ranger, 8115xxxx Knight...);
  2. senão, a animação e os efeitos de uma skill da mesma classe e do mesmo tipo (buff, magia, golpe);
  3. senão, de uma skill da mesma classe de qualquer tipo; e por fim de qualquer classe do mesmo tipo.

Cada skill emprestada fica marcada com "anim_from" (id da skill doadora ou "kf:<animação>").
"""
import json
import os
import re
import sys

KIND = {"self_buff": "buff", "target": "buff", "resurrect": "buff",
        "magic": "cast", "throw_area": "cast", "other": "cast",
        "melee": "melee", "melee_area": "melee"}


def main():
    proj = sys.argv[1]
    sp = os.path.join(proj, "data", "skills.json")
    skills = json.load(open(sp, encoding="utf-8"))
    pa = json.load(open(os.path.join(proj, "data", "pc_animations.json"), encoding="utf-8"))
    lengths = pa["lengths"]["woman"]
    for s in skills.values():                       # refaz do zero se rodar de novo
        if s.get("anim_from"):
            s["anims"] = [None, None, None]
            s.pop("anim_from")

    def has(s):
        return any(a for a in (s.get("anims") or []))

    used = set(re.findall(r"8\d{7}", json.dumps({k: pa[k] for k in ("stances", "attacks")})))
    used |= set(re.findall(r"8\d{7}", json.dumps(skills)))
    extras = {}
    for n in sorted(lengths):
        if n not in used and n.startswith("811") and n[3] in "12345678" and lengths[n] >= 1.0:
            extras.setdefault(int(n[3]), []).append(n)

    donors = [s for s in skills.values() if has(s) and s["type"] != "passive"]
    missing = sorted((s for s in skills.values() if not has(s) and s["type"] != "passive" and s["class"] > 0),
                     key=lambda s: s["id"])
    count = {}
    for s in missing:
        c, kind = s["class"], KIND.get(s["type"], "cast")
        k = count.get(c, 0)
        count[c] = k + 1
        same_kind = [d for d in donors if d["class"] == c and KIND.get(d["type"], "cast") == kind]
        same_cls = [d for d in donors if d["class"] == c]
        any_kind = [d for d in donors if KIND.get(d["type"], "cast") == kind]
        fx_donor = (same_kind or same_cls or any_kind)[k % len(same_kind or same_cls or any_kind)]
        ex = extras.get(c, [])
        if ex and k < len(ex):
            name = ex[k]
            frames = int(round(lengths[name] * 30))
            src = fx_donor["anims"][0] or next(a for a in fx_donor["anims"] if a)
            a = {"anim": name, "frames": frames, "hit_frames": [frames // 2],
                 "fx_cast": src.get("fx_cast", ""), "fx_hit": src.get("fx_hit", "")}
            s["anims"] = [a, a, a]
            s["anim_from"] = "kf:" + name
        else:
            s["anims"] = [dict(a) if a else None for a in fx_donor["anims"]]
            s["anim_from"] = str(fx_donor["id"])
        if not s.get("fx"):
            s["fx"] = fx_donor.get("fx", "")
    json.dump(skills, open(sp, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    by = {}
    for s in missing:
        by.setdefault(s["anim_from"].split(":")[0], 0)
    print(f"{len(missing)} skills receberam animação "
          f"({sum(1 for s in missing if s['anim_from'].startswith('kf:'))} com animações .kf sem uso, "
          f"o resto emprestado de outra skill)")


if __name__ == "__main__":
    main()
