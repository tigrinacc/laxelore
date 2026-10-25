#!/usr/bin/env python3
"""
build_2008 — monta o mundo do jogo a partir do cliente LaxeLore de dez/2008 (v1.0.337, "LaxeLore-Big").

  build_2008.py BIG_ROOT GODOT_PROJECT_DIR [--maps 40001,40002] [--force] [--no-models]

BIG_ROOT é a pasta que contém resource/ (e PTGameR.exe). Usa resource/language/korea/Param.pda,
a versão mais nova das tabelas (67 tabelas; o cliente inglês de ago/2008 é mais velho e só serve
para estatísticas de monstro e curva de EXP de monstro, que o coreano não traz).

Formato dos mapas 2008 (uma pasta por mapa em resource/Object/map/<pasta>):
  map.PCC (grade de altura/passagem), map.MON (monstros, NPCs, coletáveis, patrulhas),
  map.qMO (objetos), bottom.nif (terreno), map.cfg (luz, névoa, ângulo dos NPCs em [NPC]).
  A tabela Map liga o id do mapa (40001...) à pasta (10001...), à música e aos 3 céus.

Gera no projeto (sobrescreve o mundo antigo de 2007):
  assets/maps/<Pasta>.glb/.grid, assets/monsters, assets/npcs, assets/sky, assets/minimap
  data/world.json, data/npcs.json, data/monsters.json, data/<Pasta>_spawns.json, data/<Pasta>_env.json,
  data/experience.json, data/collect.json, data/speech.json
"""
import argparse
import json
import os
import re
import struct
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from map2gltf import build as build_map, find_ci, read_mon, read_pcc   # noqa: E402
from nif2gltf import Converter, FileIndex   # noqa: E402
from extract_data import pda_tables   # noqa: E402
from build_godot_assets import read_cfg, kfm_kfs, anim_roles, write_grid, SCALE   # noqa: E402
import object_collision   # noqa: E402
from ground_offset import lowest, load as load_glb   # noqa: E402
import names_2008_pt as N   # noqa: E402

PARAM_KO = "language/korea/Param.pda"
PARAM_EN = "language/english/PristonParam.PDA"

NPC_ROLE = {1: "accessory", 2: "aging", 3: "armor", 4: "goods", 5: "union", 6: "warehouse", 7: "weapon",
            8: "recipe", 19: "intensify", 20: "travel", **{i: "skill" for i in range(11, 19)}}


# ----------------------------------------------------------------------------- tabelas
class Tables:
    def __init__(self, res):
        self.res = res
        self._t = {}

    def rows(self, name, f=PARAM_KO):
        if f not in self._t:
            _, t = pda_tables(os.path.join(self.res, f))
            self._t[f] = dict(t)
        d = self._t[f][name]
        h = struct.unpack_from("<I", d)[0]
        n = max(1, h >> 8)
        body = len(d) - 5
        rl = body // n if body % n == 0 else (body + n - 1) // n   # a última linha às vezes vem 1-2 bytes curta
        out = []
        for i in range(n):
            r = d[5 + i * rl: 5 + (i + 1) * rl]
            out.append(r + b"\0" * (rl - len(r)))
        return out

    def raw(self, name, f=PARAM_KO):
        """Bytes da tabela inteira (para tabelas de registro variável, como a AniInfo)."""
        self.rows(name, f)
        return self._t[f][name]


def ko(b):
    """Texto CP949. 0xCD é o enchimento; só sai do fim (um caractere coreano pode terminar em 0xCD)."""
    b = b.split(b"\0")[0]
    while b.endswith(b"\xcd\xcd"):
        b = b[:-1]
    if b.endswith(b"\xcd") and (len(b) < 2 or b[-2] < 0x81):
        b = b[:-1]
    return b.decode("cp949", "replace").strip()


u32 = lambda r, o: struct.unpack_from("<I", r, o)[0]   # noqa: E731
f32 = lambda r, o: struct.unpack_from("<f", r, o)[0]   # noqa: E731


def map_table(T):
    """Map (76 bytes): +0 id, +8 pasta, +12..+24 área que a imagem do minimapa cobre (x0, y0, x1, y1 em unidades
    de 4 cm; mesmos valores da tabela MiniMap de 2007), +28 música (BGM), +32/+36/+40 céus dia/entardecer/noite,
    +44 nome."""
    out = {}
    for r in T.rows("Map"):
        mid = u32(r, 0)
        out[mid] = {"id": mid, "folder_id": u32(r, 8), "bgm": u32(r, 28),
                    "minimap_units": list(struct.unpack_from("<4i", r, 12)),
                    "skies": [u32(r, o) for o in (32, 36, 40) if u32(r, o)], "name_ko": ko(r[44:76])}
    return out


def monster_table(T):
    """Monster (688 bytes): +0 id, +8 nome (30), +38 osso da cabeça, +68 raça, +612 nível, +616 modelo,
    +624/+628 armas do modelo, +640/+644 efeitos, +652 tipo de ataque, +664 raio, +668 ?, +672 escala,
    +684 grupo de sons."""
    out = {}
    for r in T.rows("Monster"):
        mid = u32(r, 0)
        name_ko = ko(r[8:38])
        out[mid] = {"id": mid, "name_ko": name_ko, "name": N.pt(N.MONSTERS, name_ko),
                    "race_ko": ko(r[68:100]), "level": u32(r, 612), "model": u32(r, 616),
                    "attack_type": u32(r, 652), "radius": round(f32(r, 664), 3),
                    "scale": round(f32(r, 672), 3) or 1.0, "sound": u32(r, 684)}
    return out


def npc_table(T):
    """NPC (96 bytes): +0 id, +4 nome (32), +36 modelo base, +40 título (32), +72..+84 peças, +88 ícone, +92 raio."""
    out = {}
    for r in T.rows("NPC"):
        nid = u32(r, 0)
        name_ko, title_ko = ko(r[4:36]), ko(r[40:72])
        icon = u32(r, 88)
        n = {"name": N.pt(N.NPC, name_ko), "name_ko": name_ko, "title": N.pt(N.TITLES, title_ko, title_ko),
             "title_ko": title_ko, "base_model": str(u32(r, 36)),
             "parts": [str(p) for p in (u32(r, o) for o in (72, 76, 80, 84)) if p],
             "icon": icon, "role": NPC_ROLE.get(icon, "talk"), "radius_raw": u32(r, 92)}
        if n["role"] == "skill":
            n["skill_class"] = icon - 10
        if n["role"] == "intensify" and "제작" in title_ko:
            n["role"] = "craft"          # 제작 기술자 (Artesão): criação e decomposição; o outro (강화 상인) refina
        out[nid] = n
    return out


def collect_table(T):
    """Collect (88 bytes): +0 id, +8 modelo, +12 nível/tipo, +16 ferramenta, +20 tempo (ms), +24 nome."""
    out = {}
    for r in T.rows("Collect"):
        cid = u32(r, 0)
        nm = ko(r[24:56])
        out[cid] = {"name": N.pt(N.COLLECT, nm), "name_ko": nm, "model": str(u32(r, 8)),
                    "level": u32(r, 12) & 0xFFFF, "kind": u32(r, 16), "time_ms": u32(r, 20)}
    return out


def speech_table(T):
    """Speech (1208 bytes): +0 id do monstro/NPC, +4 nº de grupos, 6 grupos de 200 bytes a partir de +8:
    u32 situação (0 parado/resmungando, 1 ao ser atacado, 2 ao atacar, 3 ao morrer, 4 chamando o jogador,
    5 ?), 3 falas de 64 bytes, u32 chance (%). "0" e ".." são falas vazias."""
    out = {}
    for r in T.rows("Speech"):
        sid = u32(r, 0)
        groups = {}
        for g in range(6):
            o = 8 + g * 200
            kind = u32(r, o)
            lines = [ko(r[o + 4 + k * 64: o + 4 + (k + 1) * 64]) for k in range(3)]
            lines = [x for x in lines if x and x not in ("0", "..") and "�" not in x]
            if lines and str(kind) not in groups:
                groups[str(kind)] = {"lines_ko": lines, "chance": u32(r, o + 196)}
        if groups:
            out[str(sid)] = groups
    return out


def portal_table(T):
    """PORTAL (89 bytes, igual ao PristonParam de 2007): +8 nome, +40 NPC, +44 mapa, +49 chegada (x, y em células),
    +57 até 4 destinos."""
    out = {}
    for r in T.rows("PORTAL"):
        pid = u32(r, 0)
        x, y = struct.unpack_from("<HH", r, 49)
        out[pid] = {"name_ko": ko(r[8:40]), "npc": u32(r, 40), "map": u32(r, 44), "arrival": [x, y],
                    "destinations": [d for d in struct.unpack_from("<4H", r, 57) if d]}
    return out


def experience(T):
    user = []
    for r in T.rows("USEREXPERIENCE"):
        _, lvl, _, tl, th, nl, nh = struct.unpack_from("<7I", r)
        user.append({"level": lvl, "total": tl | (th << 32), "to_next": nl | (nh << 32)})
    mob = {}
    for r in T.rows("MOBEXPERIENCE", PARAM_EN):
        v = struct.unpack_from("<IIHHHHHH", r)
        mob[v[1]] = {"exp": v[3], "gold": v[5], "extra": v[7]}
    return user, mob


def stats_en(T):
    """MONSTER_S do cliente inglês (ago/2008): atributos de verdade para os ~46 monstros que mantiveram o id."""
    mon = {}
    for r in T.rows("MONSTER_S", PARAM_EN):
        mid = u32(r, 0)
        attrs = list(struct.unpack_from("<5H", r, 50))
        if 0 < max(attrs) < 1000:
            mon[mid] = attrs
    return mon


# ----------------------------------------------------------------------------- atributos estimados
JOB_PROFILE = {   # força, vitalidade, agilidade, inteligência, espírito (proporção da força); média dos monstros de 2007
    "melee": [1.0, 1.05, 0.75, 0.3, 0.33],
    "tank": [1.0, 1.6, 0.6, 0.3, 0.35],
    "agile": [1.0, 0.85, 1.4, 0.32, 0.33],
    "archer": [1.0, 0.95, 1.45, 0.34, 0.36],
    "mage": [1.0, 1.55, 1.95, 2.6, 2.65],
}


def job_of(name_ko):
    if re.search("아쳐|아처|헌터|스카우트", name_ko):
        return "archer"
    if re.search("메이지|워락|샤먼|시어|프라이어|카발리스트|정령", name_ko):
        return "mage"
    if re.search("어쌔신|로그|시프|스토거|늑대|호랑이|레오|레오파드|사벨|크로우", name_ko):
        return "agile"
    if re.search("악어|고릴라|슬라임|홀더|버서커|바바리안|치프|팽|고든|커럽트", name_ko):
        return "tank"
    return "melee"


def estimate_attrs(level, job):
    """PROJETO: força ≈ 6 + 2,2 × nível (ajuste dos monstros de 2007), demais atributos pela proporção do tipo."""
    s = 6 + 2.2 * max(1, level)
    return [max(5, int(round(s * k))) for k in JOB_PROFILE[job]]


# ----------------------------------------------------------------------------- modelos
def export_monster(files, mdir, proj, model, force=False):
    out = os.path.join(proj, "assets", "monsters", model + ".glb")
    kfm = files.find(model + ".kfm", near=mdir)
    nif = None
    if kfm:   # o .kfm diz qual modelo usar (vários monstros dividem um modelo e trocam só as animações)
        mm = re.search(rb"([\w\- ]+\.nif)", open(kfm, "rb").read(), re.I)
        if mm:
            nif = files.find(mm.group(1).decode("latin1"), near=mdir)
    nif = nif or files.find(model + ".nif", near=mdir)
    if not nif:
        return None
    kfs = kfm_kfs(kfm) if kfm else []
    if force or not os.path.exists(out):
        kf_paths = [p for p in (files.find(k, near=mdir) for _, k in kfs) if p]
        Converter(files).convert(nif, kf_paths, name=model).write_glb(out)
    j, _ = load_glb(out)
    roles = anim_roles(kfs)
    return {"roles": roles, "animations": [a["name"] for a in j.get("animations", [])],
            "ground": round(lowest(out, roles.get("idle")) or 0.0, 3)}


def export_npc(files, ndir, proj, nid, n, force=False):
    out = os.path.join(proj, "assets", "npcs", f"{nid}.glb")
    if force or not os.path.exists(out):
        base = files.find(n["base_model"] + ".nif", near=ndir)
        if not base:
            return False
        parts = [p for p in (files.find(x + ".nif", near=ndir) for x in n["parts"]) if p]
        kfm = files.find(n["base_model"] + ".kfm", near=ndir)
        kfs = [p for p in (files.find(k, near=ndir) for _, k in kfm_kfs(kfm))] if kfm else []
        Converter(files).convert([base] + parts, [k for k in kfs if k], name=str(nid)).write_glb(out)
    j, _ = load_glb(out)
    n["model"] = str(nid)
    n["animations"] = [a["name"] for a in j.get("animations", [])]
    n["ground"] = round(lowest(out, n["animations"][0] if n["animations"] else None) or 0.0, 3)
    return True


# ----------------------------------------------------------------------------- mapa
def build_one_map(big, res, proj, files, m, folder, force):
    """Terreno + objetos (glb), grade, colisão de objetos, céus, ambiente."""
    fid = str(m["folder_id"])
    mdir = os.path.join(res, "Object", "map", fid)
    # o conversor de 2007 procura resource/map/<nome> e <nome>BTM.nif: liga a pasta nova a esse formato
    os.makedirs(os.path.join(res, "map"), exist_ok=True)
    link = os.path.join(res, "map", fid)
    if not os.path.exists(link):
        os.symlink(os.path.join("..", "Object", "map", fid), link)
    btm = os.path.join(mdir, fid + "BTM.nif")
    if os.path.exists(os.path.join(mdir, "bottom.nif")) and not os.path.lexists(btm):
        os.symlink("bottom.nif", btm)
    pcc_path = next(os.path.join(mdir, f) for f in os.listdir(mdir) if f.lower().endswith(".pcc"))
    pcc = read_pcc(pcc_path)
    glb = os.path.join(proj, "assets", "maps", folder + ".glb")
    grid = os.path.join(proj, "assets", "maps", folder + ".grid")
    write_grid(pcc, grid)
    if force or not os.path.exists(glb):
        rep = build_map(big, fid, glb)
        print(f"  {folder}: {rep.get('objects', 0)} objetos, {rep.get('unique_models', 0)} modelos,"
              f" terreno {rep.get('terrain', '-')}, faltando {len(rep.get('missing_models', []))}")
        for ext in ("_height.npy", "_height16.png", "_walkable.png"):
            p = os.path.join(proj, "assets", "maps", folder + ext)
            if os.path.exists(p):
                os.remove(p)
    object_collision.main([glb, grid])
    skies = []
    for sid in m["skies"]:
        out = os.path.join(proj, "assets", "sky", f"{sid}.glb")
        nif = files.find(f"{sid}.nif")
        if nif and (force or not os.path.exists(out)):
            Converter(files).convert(nif, name=str(sid)).write_glb(out)
        if os.path.exists(out):
            skies.append(str(sid))
    cfg = find_ci(mdir, "map.cfg")
    env = read_cfg(cfg) if cfg else {}
    env.setdefault("MAP", {})["bgmid"] = float(m["bgm"])
    env["skies"] = skies
    json.dump(env, open(os.path.join(proj, "data", folder + "_env.json"), "w"), indent=1)
    return pcc, env, mdir


def minimap(res, proj, m, pcc):
    from PIL import Image
    fid = str(m["folder_id"])
    src = find_ci(os.path.join(res, "UI", "MiniMap"), f"M{fid}.bmp")
    if not src:
        return None
    os.makedirs(os.path.join(proj, "assets", "minimap"), exist_ok=True)
    Image.open(src).convert("RGB").save(os.path.join(proj, "assets", "minimap", f"{m['id']}.png"))
    x0, y0, x1, y1 = m["minimap_units"]
    if x1 <= x0 or y1 <= y0:   # sem área na tabela: a imagem cobre a grade inteira
        gh, gw = pcc["height"].shape
        x0, y0, x1, y1 = 0, 0, gw * pcc["cell"], gh * pcc["cell"]
    return {"image": f"assets/minimap/{m['id']}.png", "name_ko": m["name_ko"],
            "bounds": [round(v * SCALE, 2) for v in (x0, y0, x1, y1)]}


# ----------------------------------------------------------------------------- main
def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("big_root")
    ap.add_argument("project")
    ap.add_argument("--maps", default="")
    ap.add_argument("--force", action="store_true")
    ap.add_argument("--no-models", action="store_true")
    a = ap.parse_args()
    big, proj = a.big_root, a.project
    res = os.path.join(big, "resource")
    for d in ("assets/maps", "assets/monsters", "assets/npcs", "assets/sky", "data"):
        os.makedirs(os.path.join(proj, d), exist_ok=True)
    T = Tables(res)
    files = FileIndex(res)
    maps = map_table(T)
    mons = monster_table(T)
    npcs = npc_table(T)
    coll = collect_table(T)
    speech = speech_table(T)
    ports = portal_table(T)
    user_exp, mob_exp = experience(T)
    st_en = stats_en(T)

    wanted = [int(x) for x in a.maps.split(",") if x] or [k for k in sorted(maps) if k != 40000]   # 40000 = cenário da abertura
    mdir_mon = find_ci(os.path.join(res, "Object"), "Monster")
    ndir = find_ci(os.path.join(res, "Object"), "NPC")
    wpath = os.path.join(proj, "data", "world.json")
    world = json.load(open(wpath)) if (a.maps and os.path.exists(wpath)) else {"maps": {}, "portals": {}}
    if not a.maps:
        world = {"maps": {}, "portals": {}}
    world["maps"] = {k: v for k, v in world["maps"].items() if v.get("source") == "2008"}
    world["portals"] = {}
    mpath = os.path.join(proj, "data", "monsters.json")
    mon_out = json.load(open(mpath)) if (a.maps and os.path.exists(mpath)) else {}
    npath = os.path.join(proj, "data", "npcs.json")
    old_npcs = json.load(open(npath)) if os.path.exists(npath) else {}
    npc_out = {k: v for k, v in old_npcs.items() if a.maps and int(k) in npcs}
    # lojas: os itens de 2008 ainda não foram convertidos; usa as listas de 2007 por papel (PROVISÓRIO)
    st_path = os.path.join(proj, "data", "shops_by_title.json")
    shop_by_title = {k: v for k, v in json.load(open(st_path)).items() if not k.startswith("_")} if os.path.exists(st_path) else {}
    sp_path = os.path.join(proj, "data", "shops_by_role.json")
    shop_by_role = {k: v for k, v in json.load(open(sp_path)).items() if not k.startswith("_")} if os.path.exists(sp_path) else {}
    model_info = {}
    collect_out = {}

    for mid in wanted:
        m = maps.get(mid)
        if not m or mid not in N.MAPS:
            continue
        folder, name_pt = N.MAPS[mid]
        fdir = os.path.join(res, "Object", "map", str(m["folder_id"]))
        if not os.path.isdir(fdir) or not any(f.lower().endswith(".pcc") for f in os.listdir(fdir)):
            print(f"mapa {mid} {name_pt}: pasta {m['folder_id']} não veio no cliente")
            continue
        print(f"mapa {mid} {name_pt} (pasta {m['folder_id']})")
        pcc, env, mdir = build_one_map(big, res, proj, files, m, folder, a.force)
        cell = pcc["cell"] * SCALE
        cfg = read_cfg(find_ci(mdir, "map.cfg")) if find_ci(mdir, "map.cfg") else {}
        rot = {int(k): v for k, v in cfg.get("NPC", {}).items() if str(k).isdigit()}
        mon_path = next((os.path.join(mdir, f) for f in os.listdir(mdir) if f.lower().endswith(".mon")), None)
        recs = read_mon(mon_path) if mon_path else []
        spawns, placed, nodes = [], [], []
        for s in recs:
            i = s["monster_id"]
            if i in npcs:
                r = str(rot.get(i, "_0_0_0")).strip().split("_")
                try:
                    ang = float(r[0] if r[0] else r[1])
                except (ValueError, IndexError):
                    ang = 0.0
                if abs(ang) > 360:   # Mioden grava em centésimos de grau (18000 = 180°)
                    ang /= 100.0
                ang = round(ang % 360, 2)
                p = {"npc": i, "cell": [s["x1"], s["y1"]], "angle": ang}
                if "path" in s:
                    p["path"] = s["path"]
                placed.append(p)
            elif i in mons:
                mo = mons[i]
                model = str(mo["model"])
                if model not in model_info and not a.no_models:
                    info = export_monster(files, mdir_mon, proj, model, a.force)
                    if info is None:
                        print("   sem modelo:", i, mo["name"], model)
                        model_info[model] = None
                        continue
                    model_info[model] = info
                    print(f"   monstro {model} {mo['name']}")
                if model_info.get(model) is None and not a.no_models:
                    continue
                spawns.append({"monster_id": i, "name": mo["name"], "model": model,
                               "count": s["count"], "respawn": s["respawn"] or 10,
                               "x1": s["x1"] * cell, "x2": s["x2"] * cell,
                               "z1": -s["y2"] * cell, "z2": -s["y1"] * cell})
            elif i in coll:
                nodes.append({"collect": i, "cell": [s["x1"], s["y1"]], "cell2": [s["x2"], s["y2"]],
                              "count": s["count"], "respawn": s["respawn"]})
                collect_out[str(i)] = coll[i]
        json.dump(spawns, open(os.path.join(proj, "data", folder + "_spawns.json"), "w"), indent=1, ensure_ascii=False)
        wm = {"id": mid, "source": "2008", "folder": folder, "name": name_pt, "name_ko": m["name_ko"], "npcs": placed,
              "collect": nodes, "bgm": m["bgm"]}
        mm = minimap(res, proj, m, pcc)
        if mm:
            wm["minimap"] = mm
        world["maps"][str(mid)] = wm
        print(f"   {len(spawns)} grupos de monstros, {len(placed)} NPCs, {len(nodes)} coletáveis")

    # a Floresta Canção da Tempestade (50002) repete o terreno da Canção do Vento (40002), mas a tabela Map traz
    # limites de minimapa errados para ela (o desenho sai deslocado e grande): usa os da 40002
    if "50002" in world["maps"] and "40002" in world["maps"] and "minimap" in world["maps"]["40002"]:
        world["maps"]["50002"].setdefault("minimap", {})["bounds"] = world["maps"]["40002"]["minimap"]["bounds"]

    # mapas sem nada para fazer (catacumbas sem .MON, passagens/cavernas sem objetos) e sem entrada conhecida:
    # ficam convertidos, mas fora do jogo
    world["unused_maps"] = {}
    for k in list(world["maps"]):
        wm = world["maps"][k]
        if not wm["npcs"] and not os.path.getsize(os.path.join(proj, "data", wm["folder"] + "_spawns.json")) > 2:
            world["unused_maps"][k] = world["maps"].pop(k)
    # portos / capitães
    for pid, p in ports.items():
        if str(p["map"]) in world["maps"]:
            world["portals"][str(pid)] = p
    # PROJETO: as ilhas "malignas" (50001, 50002) repetem o desenho de 40001/40002 com monstros sombrios e
    # não têm porto na tabela PORTAL. Para dá-las acesso, o capitão da Ilha dos Espíritos ganha as duas rotas;
    # na 50001 entra uma cópia do capitão Spankle no mesmo lugar do convés.
    extra = {50201: {"name_ko": "악령의섬", "npc": 41190, "map": 50001, "arrival": [851, 358], "destinations": [50101]},
             50202: {"name_ko": "폭풍노래 숲", "npc": 42190, "map": 50002, "arrival": [67, 328], "destinations": [50101]}}
    for pid, p in extra.items():
        if str(p["map"]) in world["maps"] and "50101" in world["portals"]:
            world["portals"][str(pid)] = {**p, "extra": True}
            world["portals"]["50101"]["destinations"].append(pid)
    if "50201" in world["portals"] and not any(x["npc"] == 41190 for x in world["maps"]["50001"]["npcs"]):
        world["maps"]["50001"]["npcs"].append({"npc": 41190, "cell": [828, 386], "angle": 0.0})
    for wm in world["maps"].values():
        wm["ports"] = [{"portal": int(k), **v} for k, v in world["portals"].items() if v["map"] == wm["id"]]
    # mapas só de GM (build_gm_maps.py) continuam registrados
    if os.path.exists(wpath):
        old_gm = json.load(open(wpath)).get("gm_maps")
        if old_gm:
            world["gm_maps"] = old_gm
            for k in old_gm:
                world["unused_maps"].pop(k, None)
    json.dump(world, open(wpath, "w"), indent=1, ensure_ascii=False)

    # NPCs colocados
    used = {p["npc"] for wm in world["maps"].values() for p in wm["npcs"]}
    for nid in sorted(used):
        n = dict(npcs[nid])
        sp = speech.get(str(nid))
        # fala perto do jogador: "chamando" (4); senão o resmungo (0)
        n["speech_ko"] = (sp.get("4") or sp.get("0") or {}).get("lines_ko", []) if sp else []
        if n.get("title_ko") in shop_by_title:          # lojas originais de 2008 (build_items_2008.py)
            n["shop"] = shop_by_title[n["title_ko"]]
        elif not shop_by_title and n["role"] in shop_by_role:
            n["shop"] = shop_by_role[n["role"]]
        if not a.no_models:
            try:
                if not export_npc(files, ndir, proj, nid, n, a.force):
                    print("   NPC sem modelo:", nid, n["name"], n["base_model"])
            except Exception as e:   # noqa: BLE001
                print("   NPC falhou:", nid, n["name"], e)
        elif str(nid) in old_npcs:
            for k in ("model", "animations", "ground"):
                if k in old_npcs[str(nid)]:
                    n[k] = old_npcs[str(nid)][k]
        npc_out[str(nid)] = n
    json.dump(npc_out, open(npath, "w"), indent=1, ensure_ascii=False)

    # monstros
    for i, mo in mons.items():
        info = model_info.get(str(mo["model"]))
        if not info:
            continue
        lvl = max(1, mo["level"])
        job = job_of(mo["name_ko"])
        attrs = st_en.get(i) or estimate_attrs(lvl, job)
        e = mob_exp.get(lvl, {})
        mon_out[str(i)] = {"name": mo["name"], "name_ko": mo["name_ko"], "model": str(mo["model"]), "level": lvl,
                           "scale": mo["scale"], "radius": mo["radius"], "attrs": attrs, "job": job,
                           "attrs_source": "original" if i in st_en else "estimado",
                           "race": mo["race_ko"], "equip": {}, "skills": [],
                           "exp": e.get("exp", 10 + 8 * lvl), "gold": e.get("gold", 5 + 2 * lvl),
                           "sound": mo["sound"], **info}
    json.dump(mon_out, open(mpath, "w"), indent=1, ensure_ascii=False)
    json.dump({"player_levels": user_exp, "monster_levels": mob_exp},
              open(os.path.join(proj, "data", "experience.json"), "w"), indent=1)
    json.dump(collect_out, open(os.path.join(proj, "data", "collect.json"), "w"), indent=1, ensure_ascii=False)
    json.dump(speech, open(os.path.join(proj, "data", "speech.json"), "w"), indent=1, ensure_ascii=False)
    print(f"mundo: {len(world['maps'])} mapas, {len(npc_out)} NPCs, {len(mon_out)} monstros")


if __name__ == "__main__":
    main()
