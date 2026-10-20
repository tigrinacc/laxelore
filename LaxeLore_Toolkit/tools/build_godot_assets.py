#!/usr/bin/env python3
"""
build_godot_assets — prepares a map (and its monsters) for the LaxeLore Godot project.

  build_godot_assets.py GAME_ROOT GODOT_PROJECT_DIR [--map WindForest] [--skip-map-glb]

Writes into the Godot project:
  assets/maps/<Map>.glb               terrain + objects (map2gltf)
  assets/maps/<Map>.grid              heights (metres) + walkable mask + object collision
  assets/monsters/<modelId>.glb       every monster that spawns on the map, with animations
  assets/sky/<id>.glb                 day / dusk / night sky domes of the map
  data/<Map>_spawns.json              monster spawn zones in metres
  data/<Map>_env.json                 light, fog and sky settings from <Map>.cfg
  data/monsters.json                  monster id -> name, model, level, stats, drops, animation roles
  data/experience.json                player EXP curve + monster EXP/gold per level
  (items, classes, player animations and effects: see build_items.py)

Grid file format (little-endian):
  "LXGR" | u32 version=2 | u32 width | u32 height | f32 cell_metres |
  width*height f32 height_metres (row = grid y) | width*height u8 walkable (1 = yes)
  | width*height u8 blocked by objects (1 = yes; see object_collision.py)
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
from extract_data import pda_tables, guess_row_size   # noqa: E402
import object_collision   # noqa: E402
from ground_offset import lowest   # noqa: E402

SCALE = 0.04


# ----------------------------------------------------------------------------- tables
def table_rows(res, pda_names, table):
    for name in pda_names:
        p = find_ci(os.path.join(res, "system"), name)
        if p:
            break
    _, tables = pda_tables(p)
    data = dict(tables)[table]
    h, r = guess_row_size(data)
    body = data[h:]
    return [body[k * r:(k + 1) * r] for k in range(len(body) // r)]


CLIENT = ("ClientRes_Eng.PDA", "ClientRes.PDA")
PARAM = ("PristonParam_Eng.PDA", "PristonParam.PDA")


def monster_table(res):
    """ClientRes 'Monster': id, English name (+8), model id (u32 at +72)."""
    out = {}
    for row in table_rows(res, CLIENT, "Monster"):
        mid = struct.unpack_from("<I", row)[0]
        out[mid] = {"name": row[8:40].split(b"\0")[0].decode("latin1"),
                    "model": struct.unpack_from("<I", row, 72)[0],
                    "scale": round(struct.unpack_from("<f", row, 328)[0], 3) if len(row) >= 332 else 1.0}
    return out


def param_tables(res):
    """PristonParam: MONSTER_S stats, MOBEXPERIENCE, USEREXPERIENCE."""
    mon = {}
    for row in table_rows(res, PARAM, "MONSTER_S"):
        mid = struct.unpack_from("<I", row)[0]
        attrs = list(struct.unpack_from("<5H", row, 50))      # Str, Health, Agi, Int, Spirit
        eq = struct.unpack_from("<6I", row, 60)               # weapon, shield, armour, -, -, basic skill
        skills = [x for x in struct.unpack_from("<4I", row, 84) if x]
        mon[mid] = {"attrs": attrs, "job": row[36], "race": row[35],
                    "equip": {"weapon": eq[0], "shield": eq[1], "armor": eq[2]},
                    "skills": ([eq[5]] if eq[5] else []) + skills}
    mob_exp = {}
    for row in table_rows(res, PARAM, "MOBEXPERIENCE"):
        v = struct.unpack_from("<IIHHHHHH", row)
        mob_exp[v[1]] = {"exp": v[3], "gold": v[5], "extra": v[7]}
    user = []
    for row in table_rows(res, PARAM, "USEREXPERIENCE"):
        _, lvl, _, tl, th, nl, nh = struct.unpack_from("<7I", row)
        user.append({"level": lvl, "total": tl | (th << 32), "to_next": nl | (nh << 32)})
    return mon, mob_exp, user


def item_names(res):
    """PristonParam ITEM_S: item id -> English name (first readable string)."""
    out = {}
    for row in table_rows(res, PARAM, "ITEM_S"):
        iid = struct.unpack_from("<I", row)[0]
        for m in re.finditer(rb"[A-Za-z][A-Za-z0-9 '\-]{3,}", row):
            out[str(iid)] = m.group().decode()
            break
    return out


def monster_level(name, attrs):
    """Monster names carry their level (Arma6, Doral13...); else estimate."""
    m = re.search(r"(\d+)$", name)
    if m:
        return int(m.group(1))
    return max(1, (attrs[0] - 6) // 2) if attrs else 1


def map_skies(res, map_name):
    """ClientRes 'Map': sky model ids (day, dusk, night) at +220/+224/+228."""
    for row in table_rows(res, CLIENT, "Map"):
        if row.find((map_name + ".cfg").encode()) >= 0:
            return [struct.unpack_from("<I", row, o)[0] for o in (220, 224, 228)]
    return []


def read_cfg(path):
    out, sec = {}, None
    for line in open(path, encoding="latin1"):
        line = line.strip()
        if line.startswith("[") and line.endswith("]"):
            sec = line[1:-1]
            out[sec] = {}
        elif "=" in line and sec:
            k, v = line.split("=", 1)
            try:
                v = float(v)
            except ValueError:
                v = {"true": True, "false": False}.get(v.lower(), v)
            out[sec][k.strip()] = v
    return out


def kfm_kfs(path):
    """Ordered (eventId, kf) pairs from a .kfm."""
    raw = open(path, "rb").read()
    out = []
    for m in re.finditer(rb"\x0b\x00\x00\x00(\d{8}\.kf)", raw):
        ev = struct.unpack_from("<I", raw, m.start() - 4)[0] if m.start() >= 4 else 0
        out.append((ev, m.group(1).decode()))
    if not out:
        out = [(0, t.decode()) for t in re.findall(rb"\d{8}\.kf", raw)]
    return out


def anim_roles(kfs):
    """Roles from the PT2 suffix convention 82MMMxSS.kf."""
    roles = {}
    for _, kf in kfs:
        stem = kf[:-3]
        role = {"01": "idle", "02": "idle2", "11": "walk", "12": "run", "21": "attack",
                "41": "hit", "42": "hit2", "51": "die", "61": "special"}.get(stem[-2:])
        if role and role not in roles:
            roles[role] = stem
    return roles


def write_grid(pcc, path):
    h = (pcc["height"].astype(np.float32) * SCALE)
    w = pcc["walkable"].astype(np.uint8)
    gh, gw = h.shape
    with open(path, "wb") as f:
        f.write(b"LXGR" + struct.pack("<IIIf", 1, gw, gh, pcc["cell"] * SCALE))
        f.write(np.ascontiguousarray(h).tobytes())
        f.write(np.ascontiguousarray(w).tobytes())


# ----------------------------------------------------------------------------- main
def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("game_root")
    ap.add_argument("project")
    ap.add_argument("--map", default="WindForest")
    ap.add_argument("--skip-map-glb", action="store_true")
    a = ap.parse_args()
    res = os.path.join(a.game_root, "resource")
    proj = a.project
    for d in ("assets/maps", "assets/monsters", "assets/sky", "data"):
        os.makedirs(os.path.join(proj, d), exist_ok=True)
    files = FileIndex(res)

    map_dir = find_ci(os.path.join(res, "map"), a.map)
    pcc = read_pcc(next(os.path.join(map_dir, f) for f in os.listdir(map_dir) if f.lower().endswith(".pcc")))
    grid_path = os.path.join(proj, "assets", "maps", f"{a.map}.grid")
    glb_path = os.path.join(proj, "assets", "maps", f"{a.map}.glb")
    write_grid(pcc, grid_path)
    print("grid written", pcc["grid"])
    if not a.skip_map_glb:
        rep = build_map(a.game_root, a.map, glb_path)
        print("map:", {k: rep[k] for k in ("objects", "unique_models", "spawns") if k in rep})
        for ext in ("_height.npy", "_height16.png", "_walkable.png"):
            p = os.path.join(proj, "assets", "maps", f"{a.map}{ext}")
            if os.path.exists(p):
                os.remove(p)
    object_collision.main([glb_path, grid_path])

    skies = []
    for sid in map_skies(res, a.map):
        nif = files.find(f"{sid}.nif")
        if nif:
            Converter(files).convert(nif, name=str(sid)).write_glb(os.path.join(proj, "assets", "sky", f"{sid}.glb"))
            skies.append(str(sid))
    print("skies:", skies)
    cfg_path = find_ci(os.path.join(res, "map"), f"{a.map}.cfg")
    env = read_cfg(cfg_path) if cfg_path else {}
    env["skies"] = skies
    json.dump(env, open(os.path.join(proj, "data", f"{a.map}_env.json"), "w"), indent=1)

    mons = monster_table(res)
    spawns = read_mon(next(os.path.join(map_dir, f) for f in os.listdir(map_dir) if f.lower().endswith(".mon")))
    mdir = find_ci(os.path.join(res, "Object"), "Monster")
    info, out_spawns = {}, []
    cell = pcc["cell"] * SCALE
    for s in spawns:
        m = mons.get(s["monster_id"])
        if not m or not m["model"]:
            continue
        model = str(m["model"])
        if model not in info:
            nif = files.find(model + ".nif", near=mdir)
            kfm = files.find(model + ".kfm", near=mdir)
            if not nif:
                continue
            kfs = kfm_kfs(kfm) if kfm else []
            kf_paths = [p for p in (files.find(k, near=mdir) for _, k in kfs) if p]
            g = Converter(files).convert(nif, kf_paths, name=model)
            g.write_glb(os.path.join(proj, "assets", "monsters", model + ".glb"))
            out_glb = os.path.join(proj, "assets", "monsters", model + ".glb")
            roles = anim_roles(kfs)
            info[model] = {"roles": roles, "animations": [x["name"] for x in g.j["animations"]],
                           "ground": round(lowest(out_glb, roles.get("idle")) or 0.0, 3)}
            print("monster", model, m["name"])
        out_spawns.append({"monster_id": s["monster_id"], "name": m["name"], "model": model,
                           "count": s["count"], "respawn": s["respawn"],
                           "x1": s["x1"] * cell, "x2": s["x2"] * cell,       # Godot: X = gx, Z = -gy
                           "z1": -s["y2"] * cell, "z2": -s["y1"] * cell})
    json.dump(out_spawns, open(os.path.join(proj, "data", f"{a.map}_spawns.json"), "w"), indent=1)

    stats, mob_exp, user_exp = param_tables(res)
    json.dump({"player_levels": user_exp, "monster_levels": mob_exp},
              open(os.path.join(proj, "data", "experience.json"), "w"), indent=1)
    p = os.path.join(proj, "data", "monsters.json")
    allm = json.load(open(p)) if os.path.exists(p) else {}
    for mid, m in mons.items():
        if str(m["model"]) in info:
            st = stats.get(mid, {"attrs": [], "job": 0, "race": 0, "equip": {}, "skills": []})
            lvl = monster_level(m["name"], st["attrs"])
            allm[str(mid)] = {"name": m["name"], "model": str(m["model"]), "level": lvl, "scale": m["scale"],
                              "attrs": st["attrs"], "job": st["job"], "race": st["race"],
                              "equip": st["equip"], "skills": st["skills"],
                              "exp": mob_exp.get(lvl, {}).get("exp", 10),
                              "gold": mob_exp.get(lvl, {}).get("gold", 5),
                              **info[str(m["model"])]}
    json.dump(allm, open(p, "w"), indent=1, ensure_ascii=False)
    print(f"spawns: {len(out_spawns)}  monster models: {len(info)}")


if __name__ == "__main__":
    main()
