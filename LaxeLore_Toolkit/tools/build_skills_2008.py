#!/usr/bin/env python3
"""
Skills do cliente LaxeLore de dez/2008 -> data/skills.json (ids 10000 + id do SkillBase) e assets/skills/s<id>.png.

Uso: python3 -I build_skills_2008.py <raiz LaxeLore-Big> <projeto LaxeLore> [--anims]
  --anims  refaz assets/characters/man.glb e woman.glb com as animações atuais + as das skills de 2008
           (do Object/PC/<gênero> do cliente 2008) e atualiza as durações em data/pc_animations.json.

Tabelas (language/korea/Param.pda):
  SkillBase (604): +0 id, +8/+12/+16 animação (AniInfo) para 1 mão / 2 mãos / duas armas, +28 nome, +92 descrição.
  SKILL_N (188): +0 id = skill*10 + (nível-1).
    +8 nível, +11 tipo (1 passiva, 2 ativa, 4 barra de combate), +12 ação (1 corpo a corpo, 2 à distância,
    3 magia, 4 cura, 5 fortalecimento, 6 enfraquecimento), +13 raio de área, +16 alvo (1 inimigo, 8 si mesmo,
    12 jogador, 24 grupo, 6 jogador caído), +17 16 = em área.
    5 blocos de efeito a partir de +24 (24 bytes, igual ao ITEM_N): u16 código StateEffect, u8 1 = valor fixo /
    0 = %, +6 valor, +10 2º valor, +20 duração em ms (-1 = permanente).
    +144 recarga (ms), +152 MP, +164 grupo na árvore, +184 armas permitidas (bits 1-3 mãos, 4 espada, 5 machado,
    6 maça/martelo, 7 garra, 8 foice, 9 lança, 10 arco, 11 cajado, 12 escudo).
  SkillTree (20): +0 id, +8 skill exigida, +12 byte0 nível da skill, byte1 nível do personagem,
    +16 classes (bits 0-7 = classe 1-8; bits 8-15 = a mesma classe depois da 1ª evolução).
  AniInfo: registros de tamanho variável: id, kf, n eventos; evento = (tipo, vtable, tipo, -1, 0, quadro, a, b);
    tipo 1 = efeito (b = nif), 3 = golpe, 2 = som, 4 = projétil (b = nif).
  IconImage: ids 100..2005 = ícones das skills na folha UI/Skill/1001.DDS (células de 64 px).
Os livros de skill (itens com efeito 13200) apontam para o id do SKILL_N.
"""
import json
import os
import re
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_2008 import Tables, ko   # noqa: E402
from map2gltf import find_ci   # noqa: E402
from item_names_2008_pt import SKILLS   # noqa: E402

OFFSET = 10000
CLASSES_2008 = {1, 3, 4, 7, 8}   # classes com skills de classe no cliente de 2008

# código do StateEffect -> texto (P1 = valor, P2 = 2º valor, D = duração)
STATE_PT = {
    10050: "Ataque {v}", 10051: "Ataque físico {v}", 10052: "Ataque corpo a corpo {v}", 10053: "Ataque à distância {v}",
    10054: "Ataque mágico {v}", 10060: "Defesa {v}", 10061: "Defesa física {v}", 10072: "Dano corpo a corpo {v}",
    10073: "Dano à distância {v}", 10074: "Dano mágico {v}", 10100: "Crítico {v}", 10110: "Acerto {v}",
    10120: "Evasão {v}", 10130: "Acerto mágico {v}", 10150: "Bloqueio {v}", 10160: "Velocidade de ataque {v}",
    10170: "Velocidade de movimento {v}", 10180: "Alcance {v}", 10190: "HP máximo {v}", 10200: "MP máximo {v}",
    10210: "Regeneração de HP {v}", 10220: "Regeneração de MP {v}", 10320: "Experiência {v}",
    10321: "Experiência extra {v}", 10330: "Limite de peso {v}",
    11000: "Recupera {v1} de HP", 11010: "Recupera {v1} de MP", 11080: "Fica invisível por {d}",
    11090: "Invencível por {d}", 12000: "Remove envenenamento, sono e cegueira",
    12010: "Remove sangramento, confusão e atordoamento", 12020: "Ressuscita o alvo",
    12030: "Escudo de chamas: queima quem atacar ({v1})", 12040: "Armadura de gelo: deixa lento quem atacar",
    14000: "Barra de combate ativa", 16000: "{v1} golpes com {v2}% do ataque corpo a corpo",
    16001: "{v1} golpes com {v2}% do ataque à distância", 16002: "{v1} projéteis com {v2}% do ataque mágico",
    16010: "Ignora a defesa ({v1}% do ataque)", 16020: "{v1}% de chance de empurrar",
    16030: "{v1}% de chance de sangramento: {v2} de dano por {d}",
    16040: "{v1}% de chance de veneno: {v2} de dano por {d}",
    16050: "{v1}% de chance de queimadura: {v2} de dano por {d}",
    16060: "{v1}% de chance de congelar por {d}", 16070: "{v1}% de chance de prender por {d}",
    16080: "{v1}% de chance de atordoar por {d}", 16090: "{v1}% de chance de adormecer por {d}",
    16100: "{v1}% de chance de cegar por {d}", 16110: "{v1}% de chance de confundir por {d}",
    16120: "Expõe o ponto fraco ({v1}%)", 16130: "{v1}% de chance de absorver {v2}% do dano em HP",
    16140: "{v1}% de chance de absorver {v2}% do dano em MP", 16150: "Gasta {v1} de HP",
    16160: "Gasta {v1} de MP", 16170: "Desarma o alvo por {d}",
}

DESC_PT = {
    100: "Aumenta o ataque físico.", 101: "Aumenta o ataque mágico.", 102: "Aumenta a defesa.",
    103: "Aumenta a evasão.", 104: "Aumenta o HP máximo.", 105: "Aumenta o MP máximo.",
    106: "Aumenta o acerto.", 107: "Aumenta o acerto mágico.", 108: "Aumenta a regeneração natural de HP.",
    109: "Aumenta a regeneração natural de MP.", 110: "Aumenta um pouco a regeneração de HP e MP.",
    111: "Aumenta o peso máximo que se pode carregar.", 112: "Aumenta a velocidade de movimento.",
    113: "Domínio da espada: com espada, o ataque corpo a corpo sobe.",
    114: "Domínio do machado: com machado, o ataque corpo a corpo sobe.",
    115: "Domínio de armas de impacto: com maça ou martelo, o ataque corpo a corpo sobe.",
    116: "Domínio do arco: com arco, o ataque à distância sobe.",
    117: "Domínio da foice: com foice, o ataque corpo a corpo sobe.",
    118: "Domínio da garra: com garra, o ataque corpo a corpo sobe.",
    119: "Domínio da lança: com lança, o ataque à distância sobe.",
    120: "Domínio do cajado: com cajado, o ataque mágico sobe.",
    121: "Domínio do escudo: com escudo, o bloqueio sobe.", 122: "Reforça para sempre a defesa da armadura.",
    123: "Espada de duas mãos mais leve: aumenta a velocidade de ataque.",
    124: "Duas armas: aumenta a velocidade de ataque e o acerto.",
    125: "Bloqueio com espada de duas mãos.", 126: "Melhora a defesa com escudo.",
    127: "Aumenta a chance de crítico.", 128: "Aumenta o alcance.",
    129: "Combinação básica de itens (o próprio cliente marca como \"a implementar\").",
    130: "Controle de mascote (o próprio cliente marca como \"a implementar\").",
    200: "Golpe de força com a arma levantada. Skill básica do Fighter. Qualquer arma.",
    201: "Dois cortes rápidos seguidos. Só espada.",
    202: "Pancada de baixo para cima que pode atordoar. Só maça ou martelo.",
    203: "Estocada de machado que pode causar sangramento. Só machado.",
    204: "A força da terra endurece a armadura: aumenta a defesa física por um tempo.",
    205: "Encontrão rápido e forte que pode atordoar. Qualquer arma.",
    206: "Combo de três golpes poderosos. Espada, machado ou maça.",
    207: "Grito de guerra: aumenta o ataque do grupo.", 208: "Grito de coragem: aumenta a defesa do grupo.",
    209: "Envolve-se na fúria do fogo: mais ataque e velocidade de ataque, mas perde HP.",
    400: "Dois golpes rápidos e fortes. Skill básica do Blade Runner. Só garra.",
    401: "Move-se rápido e ataca pelas costas; pode atordoar. Só garra.",
    402: "Joga poeira escura nos olhos do inimigo; pode cegar.",
    403: "Aumenta a evasão por um tempo.", 404: "Esconde-se nas sombras e fica invisível até atacar ou ser atacado.",
    405: "Golpe com lâmina envenenada; pode envenenar.", 406: "A arma passa a sugar o HP do inimigo.",
    407: "Gira a foice e cria um redemoinho que atinge todos em volta. Só foice.",
    408: "Tempestade de areia: reduz o acerto e o crítico dos inimigos em volta. Só foice.",
    409: "Aumenta a velocidade de movimento por um tempo.",
    500: "Flecha com mira concentrada. Skill básica do Ranger. Só arco.",
    501: "Flecha que atravessa e ignora a defesa. Só arco.", 502: "Flecha afiada que pode causar sangramento. Só arco.",
    503: "Confunde a mente do inimigo. Só arco.", 504: "Mira mais precisa: aumenta a chance de crítico.",
    505: "Flecha de fogo que pode queimar. Só arco.", 506: "Chuva de flechas que atinge os inimigos em volta. Só arco.",
    507: "Com a ajuda do vento, atira mais rápido por um tempo.",
    508: "Canção de batalha: aumenta o ataque do grupo.", 509: "Ária da montanha: aumenta a defesa do grupo.",
    800: "Concentra a mana e ataca. Magia básica do Magician.", 801: "Bola de fogo que pode queimar.",
    802: "Flecha de gelo que pode congelar.",
    803: "Armadura de gelo: mais defesa física e deixa lento quem atacar o mago.",
    804: "Amplifica a mana: aumenta o ataque mágico por um tempo.", 805: "Várias flechas mágicas seguidas.",
    806: "Choque de raio que pode atordoar.", 807: "Pesadelo sombrio que pode adormecer o inimigo.",
    808: "Escudo de chamas: mais defesa física e queima quem atacar o mago.",
    809: "Converte HP em MP.", 900: "Luz forte que fere e pode cegar.", 901: "Raio de luz sagrada.",
    902: "Recupera o HP do alvo.", 903: "Aumenta o ataque e o ataque mágico do grupo.",
    904: "Aumenta a defesa e a defesa mágica do grupo.", 905: "Remove veneno, sono e cegueira.",
    906: "Remove sangramento, confusão e atordoamento.", 907: "Ressuscita um jogador caído.",
    908: "Recupera o HP de quem está em volta.", 909: "Aumenta o HP máximo do alvo por um tempo.",
    2001: "Barra de combate: invencível.", 2002: "Barra de combate: muito mais velocidade.",
    2003: "Barra de combate: rugido que reduz movimento e defesa dos inimigos.",
    2004: "Barra de combate: desarma o inimigo.", 2005: "Barra de combate: mais experiência.",
}
GAUGE_PT = {"전투게이지 : 무적": "Barra: Invencível", "전투게이지 : 광속": "Barra: Velocidade da Luz",
            "전투게이지 : 포효": "Barra: Rugido", "전투게이지 : 무장해제": "Barra: Desarmar",
            "전투게이지 : 성장": "Barra: Crescimento", "윈드 애로우": "Wind Arrow"}
ACTION = {1: "melee", 2: "ranged", 3: "magic", 4: "heal", 5: "buff", 6: "debuff"}
TARGET = {1: "enemy", 8: "self", 12: "user", 24: "party", 6: "dead"}
VTABLES = {4564720, 4564740, 4564760, 4564780}


def i32(b, o):
    return struct.unpack_from("<i", b, o)[0]


def ani_events(blob):
    """AniInfo: id -> (kf, efeitos [(quadro, a, nif)], golpes [quadro], projéteis [(quadro, nif)])."""
    out = {}
    n = len(blob)
    for pos in range(0, n - 16):          # registros não são alinhados a 4 bytes
        aid, kf, cnt = i32(blob, pos), i32(blob, pos + 4), i32(blob, pos + 8)
        if not (10000 <= aid < 30000 and 81100000 <= kf < 81200000 and 0 < cnt < 30):
            continue
        fx, hits, proj = [], [], []
        p = pos + 12
        found = 0
        while found < cnt and p < min(n - 32, pos + 12 + cnt * 64):
            k, vt, k2, m1, z, fr = (i32(blob, p + 4 * j) for j in range(6))
            if vt in VTABLES and k == k2 and m1 == -1 and z == 0 and 0 <= fr < 400:
                a, b = i32(blob, p + 24), i32(blob, p + 28)
                if k == 1 and 42100000 <= b < 42300000:
                    fx.append((fr, a, str(b)))
                elif k == 3:
                    hits.append(fr)
                elif k == 4 and 42100000 <= b < 42300000:
                    proj.append((fr, str(b)))
                found += 1
                p += 24
            else:
                p += 4
        if aid not in out:
            out[aid] = (str(kf), fx, hits, proj)
    return out


def rebuild_characters(res, proj, wanted):
    """Esqueleto + animações por gênero (sem malhas), como em build_world.export_models."""
    from nif2gltf import Converter, FileIndex
    from build_world import anim_lengths
    files = FileIndex(res)
    pc = find_ci(os.path.join(res, "Object"), "PC")
    pa_path = os.path.join(proj, "data", "pc_animations.json")
    pa = json.load(open(pa_path))
    for g in ("man", "woman"):
        gdir = find_ci(pc, g)
        have = set(pa["lengths"][g])
        names = sorted(have | set(wanted))
        kfs = [k for k in (find_ci(gdir, n + ".kf") for n in names) if k]
        dst = os.path.join(proj, "assets", "characters", g + ".glb")
        Converter(files).convert([find_ci(gdir, g + ".nif")], kfs, name=g).write_glb(dst)
        pa["lengths"][g] = anim_lengths(dst)
        print("personagem", g, len(kfs), "animações")
    json.dump(pa, open(pa_path, "w"), indent=1)


def main():
    big, proj = sys.argv[1], sys.argv[2]
    res = os.path.join(big, "resource")
    T = Tables(res)
    if "--anims" in sys.argv:
        blob = T.raw("AniInfo")
        ani0 = ani_events(blob)
        want = {ani0[i32(b, o)][0] for b in T.rows("SkillBase") for o in (8, 12, 16) if i32(b, o) in ani0}
        rebuild_characters(res, proj, want)
    rows = lambda n: T.rows(n)   # noqa: E731
    base = {i32(r, 0): r for r in rows("SkillBase")}
    sk_n = {i32(r, 0): r for r in rows("SKILL_N")}
    tree = {i32(r, 0): r for r in rows("SkillTree")}
    ani = ani_events(T.raw("AniInfo"))
    lengths = json.load(open(os.path.join(proj, "data", "pc_animations.json")))["lengths"]["man"]
    items = json.load(open(os.path.join(proj, "data", "items.json")))
    book_of = {}
    for iid, it in items.items():
        for e in it.get("effects", []):
            if e[0] == 13200:
                book_of[e[2]] = iid

    # ícones
    from PIL import Image
    sheet_path = find_ci(find_ci(os.path.join(res, "UI"), "Skill") or "", "1001.DDS")
    sheet = Image.open(sheet_path).convert("RGBA") if sheet_path else None
    cells = {}
    for r in rows("IconImage"):
        iid, _, cell, sh = struct.unpack_from("<4I", r)
        if sh == 1001:
            cells[iid] = (cell & 0xFFFF, cell >> 16)
    os.makedirs(os.path.join(proj, "assets", "skills"), exist_ok=True)

    path = os.path.join(proj, "data", "skills.json")
    skills = {k: v for k, v in json.load(open(path)).items() if int(k) < OFFSET}
    for sid, b in sorted(base.items()):
        name_ko = ko(b[28:92])
        desc_ko = re.sub(r"\s+", " ", re.sub(r"<[^>]+>", " ", ko(b[92:604]))).replace("적용 효과", "").strip()
        lv_rows = [sk_n[sid * 10 + k] for k in range(10) if sid * 10 + k in sk_n]
        if not lv_rows:
            continue
        h = lv_rows[0]
        kind, act, area, tgt, area_flag = h[11], h[12], h[13], h[16], h[17]
        wmask = i32(h, 184)
        typ = "passive" if kind == 1 else "gauge" if kind == 4 else ACTION.get(act, "buff")
        # classes (árvore) e níveis exigidos
        mask = 0
        reqs, books = [], []
        for k, r in enumerate(lv_rows):
            t = tree.get(sid * 10 + k)
            mask |= i32(t, 16) if t else 0
            reqs.append(((i32(t, 12) >> 8) & 0xFF) if t else 0)
            books.append(book_of.get(sid * 10 + k, ""))
        classes = []
        for bit in range(8):
            if mask & (1 << bit):
                classes.append([bit + 1, 1])
            if mask & (1 << (bit + 8)):
                classes.append([bit + 1, 2])
            if mask & (1 << (bit + 16)):
                classes.append([bit + 1, 3])
        cls_ids = sorted({c for c, _ in classes})
        own = [c for c in cls_ids if c in CLASSES_2008]
        levels = []
        for k, r in enumerate(lv_rows):
            states = []
            for j in range(5):
                o = 24 + 24 * j
                code = struct.unpack_from("<H", r, o)[0]
                if code in (0, 0xFFFF, 0xCDCD):
                    continue
                states.append([code, 0 if r[o + 2] == 1 else 1, i32(r, o + 6), i32(r, o + 10), i32(r, o + 20)])
            dur = max([s[4] for s in states if s[4] > 0] or [0]) // 1000
            levels.append({"mp": i32(r, 152), "cooldown": max(0, i32(r, 144)) // 1000, "duration": dur,
                           "states": states, "req_level": reqs[k], "book": books[k],
                           "price": int(items[books[k]]["price"]) if books[k] in items else 0})
        anims = []
        for o in (8, 12, 16):
            aid = i32(b, o)
            a = ani.get(aid)
            if not a:
                anims.append(None)
                continue
            kf, fx, hits, prj = a
            frames = int(round(lengths.get(kf, 0) * 30)) or (max(hits + [f for f, *_ in fx] + [30]) + 15)
            cast = next((f for fr, w, f in fx if w == 1), "")
            hit = next((f for fr, w, f in fx if w != 1), "") or (prj[0][1] if prj else "")
            anims.append({"anim": kf, "frames": frames, "hit_frames": hits or [frames // 2],
                          "fx_cast": cast, "fx_hit": hit, "ani_id": aid})
        # se um tipo de mão não tem animação própria usa a primeira
        first = next((x for x in anims if x), None)
        anims = [x or first for x in anims] if first else []
        icon = ""
        if sheet is not None and sid in cells:
            col, row = cells[sid]
            sheet.crop((col * 64, row * 64, col * 64 + 64, row * 64 + 64)).save(
                os.path.join(proj, "assets", "skills", f"s{sid}.png"))
            icon = f"s{sid}"
        tier = 2 if classes and all(t >= 2 for _, t in classes) else 1
        s = {
            "id": OFFSET + sid, "era": 2008, "base_id": sid,
            "name": GAUGE_PT.get(name_ko) or SKILLS.get(name_ko, name_ko), "name_ko": name_ko,
            "desc_pt": DESC_PT.get(sid, ""), "desc_ko": desc_ko,
            "class": own[0] if len(own) == 1 else 0, "classes": classes, "tier": tier,
            "type": typ, "target": TARGET.get(tgt, "enemy"), "area": area if area_flag & 16 else 0,
            "weapon_mask": wmask, "magic": act == 3, "icon": icon, "fx": "",
            "anims": anims, "levels": levels,
        }
        if typ in ("buff", "heal") and first:
            s["fx"] = first["fx_cast"] or first["fx_hit"]
        skills[str(s["id"])] = s
    json.dump(skills, open(path, "w"), indent=1, ensure_ascii=False)
    json.dump({"_nota": "Textos dos efeitos de skill (StateEffect) em português; {v} valor com sinal, {v1}/{v2} valores, {d} duração.",
               **{str(k): v for k, v in STATE_PT.items()}},
              open(os.path.join(proj, "data", "state_texts.json"), "w"), indent=1, ensure_ascii=False)
    # efeitos (nif de Object/effect) que as skills de 2008 usam e ainda não foram convertidos
    import effect2json
    from nif2gltf import FileIndex
    ep = os.path.join(proj, "data", "effects.json")
    known = json.load(open(ep)) if os.path.exists(ep) else {}
    want = sorted({an[k] for v in skills.values() if v.get("era") == 2008 for an in v["anims"] if an
                   for k in ("fx_cast", "fx_hit") if an[k]} | {v["fx"] for v in skills.values() if v.get("era") == 2008 and v["fx"]})
    files = FileIndex(res)
    conv = 0
    for eid in want:
        if eid in known:
            continue
        try:
            effect2json.convert(res, os.path.join(proj, "assets", "effects"), eid, files)
            known[eid] = "skill 2008"
            conv += 1
        except Exception as e:   # noqa: BLE001
            print("  efeito", eid, "falhou:", e)
    json.dump(known, open(ep, "w"), indent=1)
    print("efeitos novos:", conv)
    new = [v for v in skills.values() if v.get("era") == 2008]
    print(f"skills 2008: {len(new)} (passivas {sum(v['type'] == 'passive' for v in new)}, "
          f"com animação {sum(bool(v['anims']) for v in new)}, com ícone {sum(bool(v['icon']) for v in new)}, "
          f"livros {sum(bool(l['book']) for v in new for l in v['levels'])})")


if __name__ == "__main__":
    main()
