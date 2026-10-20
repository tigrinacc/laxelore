"""Músicas e efeitos sonoros originais -> projeto Godot.

  python build_sounds.py <raiz do jogo> <projeto>

Gera:
  assets/sound/bgm/<id>.mp3          41 músicas (cópia)
  assets/sound/<pasta>/<nome>.ogg     efeitos (.wav do Miles convertidos para Ogg Vorbis)
  data/sounds.json                    o que toca em cada situação

De onde vem cada coisa (tabelas do ClientRes.pda e o executável):
  BGM / Snd_UI / Snd_Char / Snd_Weapon / Snd_Skill / Snd_Voice / Snd_Monster / Snd_Ambient
      id -> arquivo (o id é o nome do arquivo)
  MiniMap   +88   música de cada mapa (Sprits Island 34031, Wind Forest 34009, Sprits Valley 34010)
  MonSound  +40   8 sons por monstro: parado, parado, ataque 1, ataque 2, dano 1, dano 2, morte 1, morte 2
                  (índices na Snd_Monster, ex.: Hopy/attack1.wav)
  PCSound   +40 golpe (vento), +56 acerto, +64 crítico, +72 bloqueio, +80 errou — por grupo de arma
  Skill     +56 som ao lançar, +60 som ao acertar (20 skills têm som próprio)
  PTGameD.exe:
      0x46a13e  música da tela de entrada = 32901
      0x4bb8f0  grito de ataque: homem 22101-22105, mulher 22301-22305 (em sequência)
      0x4bba00  dor ao apanhar: 22106-22110 / 22306-22310
      0x4bbb20  morte: 22111-22115 / 22311-22314
      0x4ba4d0  passos 11001-11005 (pelo osso do pé)
      Sons de interface (empurrados para 0x45b9d0): 17001 clique, 17030 pegar ouro/item,
      17007/17009 na mensagem CHARACTER_STATE (ponto de atributo / subir de nível), 17005 erro.
      O papel exato de alguns sons de interface é uma boa estimativa, não certeza.
"""
import json
import os
import shutil
import struct
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from build_godot_assets import table_rows, CLIENT   # noqa: E402

UI = {"click": 17001, "open": 17011, "close": 17002, "pickup": 17030, "levelup": 17009, "point": 17007,
      "learn": 17008, "error": 17005, "buy": 17040, "whisper": 17035, "travel": 17045, "equip": 17004}
# grupo de som (PCSound) de cada tipo de ataque (pc_animations "attacks")
ATTACK_GROUP = {1: 1, 2: 2, 3: 3, 4: 4, 5: 5, 6: 2, 7: 3, 8: 4, 9: 9, 10: 2, 11: 3, 12: 4, 13: 5,
                14: 6, 15: 7, 16: 7, 17: 10}


def cstr(b):
    return b.split(b"\0")[0].decode("latin1").replace("\\", "/")


def file_table(res, name):
    out = {}
    for row in table_rows(res, CLIENT, name):
        sid = struct.unpack_from("<I", row)[0]
        for off in range(8, len(row) - 4):
            s = cstr(row[off:off + 48])
            if s.lower().endswith((".wav", ".mp3")) and (off == 8 or row[off - 1] in (0, 0xCD)):
                out[sid] = s
                break
    return out


def convert(src, dst):
    if os.path.exists(dst):
        return True
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    r = subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", src, "-c:a", "libvorbis", "-q:a", "4", dst],
                       capture_output=True)
    return r.returncode == 0


def main():
    game, proj = sys.argv[1], sys.argv[2]
    res = os.path.join(game, "resource")
    snd = os.path.join(res, "Sound")
    lower = {}
    for root, _, files in os.walk(snd):
        for f in files:
            lower[os.path.relpath(os.path.join(root, f), snd).replace("\\", "/").lower()] = os.path.join(root, f)
    out_dir = os.path.join(proj, "assets", "sound")
    files = {}          # id lógico -> res path
    jobs = []

    def add(key, rel):
        src = lower.get(rel.lower())
        if not src:
            return None
        if rel.lower().endswith(".mp3"):
            dst = os.path.join(out_dir, "bgm", os.path.basename(rel).lower())
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            if not os.path.exists(dst):
                shutil.copyfile(src, dst)
        else:
            dst = os.path.join(out_dir, os.path.splitext(rel)[0].lower() + ".ogg")
            jobs.append((src, dst))
        files[str(key)] = "res://" + os.path.relpath(dst, proj).replace("\\", "/")
        return str(key)

    for t in ("BGM", "Snd_UI", "Snd_Char", "Snd_Weapon", "Snd_Skill", "Snd_Voice"):   # Snd_Ambient: sem dados de posição, fica de fora
        for sid, rel in file_table(res, t).items():
            add(sid, rel)
    mon_files = file_table(res, "Snd_Monster")
    # música de cada mapa: MiniMap +8 mapa, +88 música
    map_bgm = {}
    for row in table_rows(res, CLIENT, "MiniMap"):
        mid = struct.unpack_from("<I", row, 8)[0]
        bgm = struct.unpack_from("<I", row, 88)[0]
        if str(bgm) in files and mid not in map_bgm:
            map_bgm[str(mid)] = bgm
    # monstros
    monsters = {}
    for row in table_rows(res, CLIENT, "MonSound"):
        mid = struct.unpack_from("<I", row)[0]
        ids = struct.unpack_from("<8i", row, 40)
        def mf(i):
            if i <= 0 or i not in mon_files:
                return None
            return add(f"m{i}", mon_files[i])
        k = [mf(i) for i in ids]
        entry = {"idle": [x for x in k[0:2] if x], "attack": [x for x in k[2:4] if x],
                 "hurt": [x for x in k[4:6] if x], "die": [x for x in k[6:8] if x]}
        entry = {a: sorted(set(b)) for a, b in entry.items() if b}
        if entry:
            monsters[str(mid)] = entry
    # armas
    weapons = {}
    for row in table_rows(res, CLIENT, "PCSound"):
        gid = struct.unpack_from("<I", row)[0]
        v = struct.unpack_from("<5i", row, 40) if len(row) >= 60 else ()
        v = [struct.unpack_from("<i", row, o)[0] for o in (40, 56, 64, 72, 80)]
        names = ["swing", "hit", "critical", "block", "miss"]
        e = {n: str(x) for n, x in zip(names, v) if str(x) in files}
        if e:
            weapons[str(gid)] = e
    # skills
    skills = {}
    for row in table_rows(res, CLIENT, "Skill"):
        sid = struct.unpack_from("<I", row)[0]
        a, b = struct.unpack_from("<II", row, 56)
        e = {k: str(x) for k, x in (("cast", a), ("hit", b)) if str(x) in files}
        if e:
            skills[str(sid)] = e
    with ThreadPoolExecutor(8) as ex:
        ok = list(ex.map(lambda j: convert(*j), jobs))
    data = {
        "files": files,
        "bgm": {"front": 32901, "maps": map_bgm},
        "ui": {k: str(v) for k, v in UI.items() if str(v) in files},
        "voice": {"man": {"attack": [str(i) for i in range(22101, 22106)], "hurt": [str(i) for i in range(22106, 22111)],
                          "die": [str(i) for i in range(22111, 22116)]},
                  "woman": {"attack": [str(i) for i in range(22301, 22306)], "hurt": [str(i) for i in range(22306, 22311)],
                            "die": [str(i) for i in range(22311, 22315)]}},
        "footsteps": [str(i) for i in range(11001, 11006) if str(i) in files],
        "weapons": weapons,
        "attack_group": {str(k): str(v) for k, v in ATTACK_GROUP.items()},
        "monsters": monsters,
        "skills": skills,
    }
    json.dump(data, open(os.path.join(proj, "data", "sounds.json"), "w"), indent=1)
    print(f"sons: {len(files)} arquivos ({sum(ok)}/{len(jobs)} convertidos), {len(map_bgm)} músicas de mapa, "
          f"{len(monsters)} monstros, {len(weapons)} grupos de arma, {len(skills)} skills")


if __name__ == "__main__":
    main()
