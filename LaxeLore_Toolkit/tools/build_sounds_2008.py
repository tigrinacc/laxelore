#!/usr/bin/env python3
"""
Sons dos monstros do cliente de dez/2008 -> projeto Godot.

Uso: python3 -I build_sounds_2008.py <raiz LaxeLore-Big> <projeto LaxeLore>

Snd_Monster (Param.pda de 2008) lista 26 famílias de som (Bring, Digs, WoodEater, ...), 12 arquivos cada:
Neutral1/2, Neutral_special, Walk, Run, attack1/2, Damage1/2, Damage_cri, Dead1/2 (Sound/Monster/*.wav).
A tabela MonSound que ligava monstro -> sons não veio no cliente de 2008 (a do ClientRes inglês usa os ids de 2007),
então cada grupo de monstro (campo "sound" // 1000 da tabela Monster) ganha a família pelo nome
(PROJETO onde o monstro não tem família própria: Puring usa Bring, Dixie usa Digs, Bunnyrobo usa Minig,
Tanisa usa Ghost, Líder Corrupto usa Skeleton).
Gera assets/sound/monster2008/<arquivo>.ogg e acrescenta em data/sounds.json ("files" e "monsters").
"""
import json
import os
import struct
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_2008 import Tables   # noqa: E402

GROUP_FAMILY = {
    1001: "Bring", 1002: "Bring", 1003: "Digs", 1004: "Digs", 1005: "WoodEater", 1006: "Rafflesia", 1007: "Mush",
    1008: "GiantFrog", 1009: "Wolf", 1011: "LongarmMonkey", 1012: "JungleTiger", 1013: "Gorilla", 1014: "Slime",
    1015: "Marid", 1016: "Marid", 1017: "Minig", 1019: "BearGoblin", 1020: "Ghost", 1021: "Skeleton",
    1023: "StoneWindSpirit", 1024: "Gremlin", 1025: "Mimesis", 1026: "Dune", 1027: "Crocodile", 1028: "Crocodile",
    1029: "Sprit", 1030: "Wild Goblin", 1032: "Minig", 1033: "EagleSoldier", 1038: "Marid",
    2010: "WhiteFang", 2016: "MaridWarChief", 2018: "Ghost", 2022: "Skeleton",
}
ROLES = {"idle": ["Neutral1", "Neutral2"], "attack": ["attack1", "attack2"], "hurt": ["Damage1", "Damage2"], "die": ["Dead1", "Dead2"]}


def main():
    big, proj = sys.argv[1], sys.argv[2]
    res = os.path.join(big, "resource")
    T = Tables(res)
    fam = {}
    for r in T.rows("Snd_Monster"):
        f = r[8:60].split(b"\0")[0].decode("latin1")
        base = os.path.splitext(f.split("/")[-1])[0]
        pre, _, kind = base.partition("_")
        if pre == "Wild Goblin" or base.startswith("Wild Goblin"):
            pre, kind = "Wild Goblin", base[len("Wild Goblin_"):]
        fam.setdefault(pre, {})[kind.lower()] = f
    dst_dir = os.path.join(proj, "assets", "sound", "monster2008")
    os.makedirs(dst_dir, exist_ok=True)
    spath = os.path.join(proj, "data", "sounds.json")
    snd = json.load(open(spath))
    mons = json.load(open(os.path.join(proj, "data", "monsters.json")))
    sdir = os.path.join(res, "Sound")
    lower = {}
    for b, _, fs in os.walk(sdir):
        for x in fs:
            lower[os.path.relpath(os.path.join(b, x), sdir).lower().replace("\\", "/")] = os.path.join(b, x)
    made = 0
    for mid, m in mons.items():
        family = GROUP_FAMILY.get(m.get("sound", 0) // 1000)
        if not family or family not in fam:
            continue
        roles = {}
        for role, kinds in ROLES.items():
            keys = []
            for k in kinds:
                f = fam[family].get(k.lower())
                src = lower.get(f.lower()) if f else None
                if not src:
                    continue
                key = "m8_" + os.path.splitext(os.path.basename(src))[0].replace(" ", "_")
                out = os.path.join(dst_dir, key[3:] + ".ogg")
                if not os.path.exists(out):
                    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", src, "-c:a", "libvorbis", "-q:a", "4", out], check=True)
                    made += 1
                snd["files"][key] = f"res://assets/sound/monster2008/{key[3:]}.ogg"
                keys.append(key)
            if keys:
                roles[role] = keys
        if roles:
            snd["monsters"][mid] = roles
    json.dump(snd, open(spath, "w"), indent=1, ensure_ascii=False)
    print("famílias", len(fam), "ogg novos", made, "monstros com som", sum(1 for k in mons if k in snd["monsters"]), "de", len(mons))


if __name__ == "__main__":
    main()
