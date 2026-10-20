#!/usr/bin/env python3
"""
build_world — everything beyond a single map: characters of both genders,
character creation, NPCs, shops, skill system, ship travel between maps.

  build_world.py GAME_ROOT GODOT_PROJECT_DIR [--no-models]

Writes (data in engine-neutral JSON, models in glTF):
  data/creation.json        tribes, the 8 starting classes, genders, faces, hairs, start map/cell
  data/skills.json          every skill (Skill_S + ClientRes Skill + SkillEffect SkillInfo)
  data/npcs.json            NPC definitions: name, title, role, model, speech (Korean), shop items
  data/world.json           maps: NPC placements (.MON + .cfg [NPC]), ship routes (PORTAL), minimap (MiniMap)
  assets/minimap, assets/ui minimap images + map/warehouse UI pieces
  data/pc_animations.json   (rewritten) stances, attacks, skill animations
  assets/characters/man.glb, woman.glb   skeleton + all animations (no meshes)
  assets/parts/<id>.glb     faces, hairs, default bodies, armour parts for BOTH genders
  assets/npcs/<id>.glb      NPC models with their animations
  assets/skills/<id>.png    skill icons (UI/Skill)
  assets/effects/...        skill effects

Field layouts are documented in FORMATS.md (section "World data").
"""
import argparse
import json
import os
import re
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from map2gltf import find_ci, read_mon   # noqa: E402
from nif2gltf import Converter, FileIndex   # noqa: E402
from extract_data import pda_tables   # noqa: E402
from build_godot_assets import table_rows, CLIENT, PARAM, read_cfg, kfm_kfs   # noqa: E402
from ground_offset import lowest   # noqa: E402

MAPS = {40002: "WindForest", 40004: "SpritsValley", 40007: "SpritsIsland"}
NPC_ICON = {1: "accessory", 2: "aging", 3: "armor", 4: "goods", 5: "union", 6: "warehouse", 7: "weapon",
            **{i: "skill" for i in range(11, 19)}}   # 11..18 = skill master of class 1..8


def cstr(b, enc="latin1"):
    return b.split(b"\0")[0].decode(enc, "replace").strip()


# ----------------------------------------------------------------------------- skills
def skill_info(res):
    """SkillEffect.pda SkillInfo: per PCAni action -> kf, frames, hit frames, effects."""
    p = find_ci(os.path.join(res, "system"), "SkillEffect.pda")
    _, tables = pda_tables(p)
    data = dict(tables)["SkillInfo"]
    out = {}
    for k in range((len(data) - 5) // 168):
        r = data[5 + k * 168: 5 + (k + 1) * 168]
        aid = struct.unpack_from("<I", r)[0]
        kf = cstr(r[38:50])
        frames = struct.unpack_from("<I", r, 68)[0]
        hits = [h for h in struct.unpack_from("<4I", r, 72) if h]
        caster_fx, _, hit_fx, hit_fx2 = struct.unpack_from("<4I", r, 132)
        out[aid] = {"kf": kf[:-3] if kf.endswith(".kf") else kf, "frames": frames, "hit_frames": hits,
                    "fx_cast": caster_fx, "fx_hit": hit_fx or hit_fx2,
                    "skill": struct.unpack_from("<I", r, 148)[0]}
    return out


def skills(res):
    rows = {}
    for row in table_rows(res, PARAM, "Skill_S"):
        rows[struct.unpack_from("<I", row)[0]] = row
    client = {}
    for row in table_rows(res, CLIENT, "Skill"):
        cid = struct.unpack_from("<I", row)[0]
        client[cid] = {"anims": list(struct.unpack_from("<3I", row, 40)), "fx": struct.unpack_from("<I", row, 64)[0],
                       "name_ko": cstr(row[8:40], "cp949")}
    info = skill_info(res)
    out = {}
    for sid in sorted({r // 100 for r in rows}):
        lv = [rows.get(sid * 100 + L) for L in range(1, 11)]
        lv = [r for r in lv if r is not None]
        if not lv:
            continue
        r0 = lv[0]
        typ = r0[37]
        s = {
            "id": sid, "name": cstr(r0[12:32]),
            "class": r0[32] if r0[32] <= 8 else 0, "tier": r0[33],
            "weapon_flags": r0[34], "magic": r0[35] == 1,
            "type": {2: "melee", 5: "melee_area", 4: "magic", 10: "throw_area", 3: "self_buff",
                     7: "passive", 1: "target", 9: "resurrect"}.get(typ, "other"),
            "type_raw": typ,
            "levels": [],
        }
        for r in lv:
            s["levels"].append({
                "price": struct.unpack_from("<I", r, 39)[0],
                "mp": struct.unpack_from("<H", r, 43)[0],
                "extra": struct.unpack_from("<H", r, 45)[0],
                "cooldown": struct.unpack_from("<H", r, 49)[0],
                "duration": struct.unpack_from("<H", r, 51)[0],
                "value": struct.unpack_from("<I", r, 61)[0],
                "value2": struct.unpack_from("<I", r, 77)[0],
            })
        # client: masteries are ClientRes 1..6 for Skill_S 101..106
        c = client.get(sid) or client.get(sid - 100 if 101 <= sid <= 106 else -1)
        if c:
            s["name_ko"] = c["name_ko"]
            s["fx"] = str(c["fx"]) if c["fx"] else ""
            anims = []
            for aid in c["anims"]:
                i = info.get(aid)
                if i:
                    kf = i["kf"]
                    if len(kf) == 8 and kf.startswith("810"):
                        kf = "811" + kf[3:]          # generic id -> file name used by both genders
                    anims.append({"anim": kf, "frames": i["frames"], "hit_frames": i["hit_frames"],
                                  "fx_cast": str(i["fx_cast"]) if i["fx_cast"] else "",
                                  "fx_hit": str(i["fx_hit"]) if i["fx_hit"] else ""})
                else:
                    anims.append(None)
            s["anims"] = anims            # [one-hand stance, two-hand, dual]
        icon = sid - 100 if 101 <= sid <= 106 else sid
        s["icon"] = str(icon)
        # type 7 é usado por masteries (MP 0) e por buffs ativos (Holly Shield, Guard Form...)
        if s["type"] == "passive" and s["levels"] and s["levels"][0]["mp"] > 0:
            s["type"] = "self_buff"
        if s["name"].lower().endswith("mastery"):
            s["type"] = "passive"
        if "bolt" in s["name"].lower():
            s["type"] = "magic"
        out[str(sid)] = s
    return out


# ----------------------------------------------------------------------------- npcs
def npcs(res):
    out = {}
    for row in table_rows(res, CLIENT, "NPC"):
        nid = struct.unpack_from("<I", row)[0]
        parts = [p for p in struct.unpack_from("<4I", row, 80) if p]
        icon = struct.unpack_from("<I", row, 96)[0]
        out[nid] = {"name": cstr(row[8:40]), "title": cstr(row[48:80]),
                    "radius_raw": struct.unpack_from("<I", row, 40)[0],
                    "base_model": str(struct.unpack_from("<I", row, 44)[0]),
                    "parts": [str(p) for p in parts], "icon": icon, "role": NPC_ICON.get(icon, "talk")}
    for row in table_rows(res, CLIENT, "NpcSpeechData"):
        nid = struct.unpack_from("<I", row)[0]
        lines = []
        # each line: type byte (1..4) + CP949 text ending in NUL; free space is 0xCD
        for m in re.finditer(rb"[\x00\xcd]([\x01-\x04])([^\x00]{2,})\x00", row[64:]):
            t = m.group(2).decode("cp949", "replace").strip()
            if t and "\ufffd" not in t:
                lines.append(t)
        if nid in out:
            out[nid]["speech_ko"] = lines
    for row in table_rows(res, PARAM, "NPCSHOPITEMLIST"):
        _, _, _, nid, item, _ = struct.unpack_from("<6I", row)
        if nid in out:
            out[nid].setdefault("shop", []).append(str(item))
    # skill masters: "<Class> skillmaster" -> class id
    cls = {"fighter": 1, "mechanician": 2, "machanicion": 2, "bladerunner": 3, "ranger": 4,
           "knight": 5, "atalanta": 6, "magician": 7, "priest": 8}
    for n in out.values():
        t = n["title"].lower().replace(" ", "")
        for k, v in cls.items():
            if t.startswith(k) and "skill" in t:
                n["role"] = "skill"
                n["skill_class"] = v
        if "captain" in t:
            n["role"] = "travel"
        if "warehouse" in t:
            n["role"] = "warehouse"
        if 11 <= n["icon"] <= 18:
            n["skill_class"] = n["icon"] - 10
        if n["role"] == "skill" and "skill_class" not in n:
            n["role"] = "talk"
    return out


def portals(res):
    out = {}
    for row in table_rows(res, PARAM, "PORTAL"):
        pid = struct.unpack_from("<I", row)[0]
        npc, mid = struct.unpack_from("<II", row, 40)
        x, y = struct.unpack_from("<HH", row, 49)
        dests = [d for d in struct.unpack_from("<4H", row, 57) if d]
        out[pid] = {"name_ko": cstr(row[8:40], "cp949"), "npc": npc, "map": mid,
                    "arrival": [x, y], "destinations": dests}
    return out


def world(res, npc_defs):
    maps = {}
    names = {}
    for row in table_rows(res, CLIENT, "Map"):
        mid = struct.unpack_from("<I", row)[0]
        strs = [m.group().decode("latin1") for m in re.finditer(rb"[A-Za-z][A-Za-z0-9 _.]{2,}", row)]
        names[mid] = [s for s in strs if not s.endswith((".cfg", ".pmo", ".pcc", ".mon", ".nif"))]
    for mid, folder in MAPS.items():
        mdir = find_ci(os.path.join(res, "map"), folder)
        mon = next(os.path.join(mdir, f) for f in os.listdir(mdir) if f.lower().endswith(".mon"))
        cfg = read_cfg(find_ci(os.path.join(res, "map"), folder + ".cfg"))
        rot = {int(k): v for k, v in cfg.get("NPC", {}).items()}
        placed = []
        for s in read_mon(mon):
            nid = s["monster_id"]
            if nid in npc_defs:
                r = str(rot.get(nid, "_0_0_0")).strip().split("_")
                ang = float(r[1]) if len(r) > 1 and r[1] else 0.0
                placed.append({"npc": nid, "cell": [s["x1"], s["y1"]], "angle": ang})
        maps[mid] = {"id": mid, "folder": folder, "name": (names.get(mid) or [folder])[-1],
                     "npcs": placed}
    return maps


# ----------------------------------------------------------------------------- minimapa
UI_FILES = ["MiniMap_Mask.tga", "MiniMap_Icon_Player.tga", "MiniMap_Icon_Npc.TGA", "MiniMap_Icon_Monster.TGA",
            "MiniMap_Icon_Party.TGA", "MiniMap_Icon_User.TGA", "Window_Mmap_Open.tga", "Window_Mmap_Close.tga",
            "Mmap_ButtonPlus_Normal.tga", "Mmap_ButtonMinor_Normal.tga", "Mmap_ButtonClose_Normal.tga",
            "Mmap_ButtonOpen_Normal.tga", "Lmap_TitleBar.tga", "Icon_Warehouse.tga", "Icon_Store.tga"]


def minimaps(res, proj, world_maps):
    """Tabela MiniMap (ClientRes, linhas de 92 bytes):
    +0 id da imagem, +8 id do mapa, +12 nome (cp949), +42 arquivo .bmp,
    +72 limites do mundo em unidades originais (4 cm): x0, y0, x1, y1.
    A imagem tem o norte em cima: linha 0 da imagem = y1 (y = linha da grade)."""
    from PIL import Image
    ui = find_ci(res, "UI")
    out_dir = os.path.join(proj, "assets", "minimap")
    os.makedirs(out_dir, exist_ok=True)
    for row in table_rows(res, CLIENT, "MiniMap"):
        img_id, _, mid = struct.unpack_from("<3I", row)
        if mid not in world_maps or "minimap" in world_maps[mid]:
            continue
        fname = cstr(row[42:53])
        src = find_ci(os.path.join(ui, "MiniMap"), fname)
        if not src:
            continue
        Image.open(src).convert("RGB").save(os.path.join(out_dir, f"{img_id}.png"))
        x0, y0, x1, y1 = struct.unpack_from("<4i", row, 72)
        world_maps[mid]["minimap"] = {"image": f"assets/minimap/{img_id}.png", "name_ko": cstr(row[12:42], "cp949"),
                                      "bounds": [round(v / 25.0, 2) for v in (x0, y0, x1, y1)]}
    ui_dir = os.path.join(proj, "assets", "ui")
    os.makedirs(ui_dir, exist_ok=True)
    for f in UI_FILES:
        src = find_ci(ui, f)
        if src:
            Image.open(src).convert("RGBA").save(os.path.join(ui_dir, os.path.splitext(f)[0].lower() + ".png"))


# ----------------------------------------------------------------------------- models
def export_models(res, proj, files, npc_defs, world_maps, items):
    pc = find_ci(os.path.join(res, "Object"), "PC")
    out_c = os.path.join(proj, "assets", "characters")
    out_p = os.path.join(proj, "assets", "parts")
    out_n = os.path.join(proj, "assets", "npcs")
    for d in (out_c, out_p, out_n):
        os.makedirs(d, exist_ok=True)
    # skeleton + animations per gender (no meshes: those are parts)
    for g in ("man", "woman"):
        dst = os.path.join(out_c, g + ".glb")
        if not os.path.exists(dst):
            gdir = os.path.join(pc, g)
            kfs = sorted(os.path.join(gdir, f) for f in os.listdir(gdir) if f.endswith(".kf"))
            Converter(files).convert([os.path.join(gdir, g + ".nif")], kfs, name=g).write_glb(dst)
            print("character", g, len(kfs), "animations")
    # parts: faces, hairs, default body, armour of both genders
    wanted = set()
    for g in (1, 2):
        wanted |= {f"111{g}300{n}" for n in range(1, 6)}            # faces
        wanted |= {f"111{g}1{n}01" for n in range(1, 10)}             # hairs
        wanted |= {f"112{g}{p}000" for p in (2, 4, 6)}                # no armour
        for it in items.values():
            if "part_code" in it:
                wanted.add(f"112{g}{it['part_code']}")
    ok = 0
    for pid in sorted(wanted):
        dst = os.path.join(out_p, pid + ".glb")
        nif = files.find(pid + ".nif", near=pc)
        if not nif:
            continue
        if not os.path.exists(dst):
            try:
                Converter(files).convert(nif, name=pid).write_glb(dst)
            except Exception as e:
                print("  part", pid, "failed:", e)
                continue
        ok += 1
    print("parts:", ok)
    # NPCs that are placed on our maps
    ndir = find_ci(os.path.join(res, "Object"), "NPC")
    used = {p["npc"] for m in world_maps.values() for p in m["npcs"]}
    for nid in sorted(used):
        n = npc_defs[nid]
        dst = os.path.join(out_n, f"{nid}.glb")
        if os.path.exists(dst):
            n["model"] = str(nid)
            continue
        base = files.find(n["base_model"] + ".nif", near=ndir)
        if not base:
            print("  npc", nid, "no model", n["base_model"])
            continue
        parts = [p for p in (files.find(x + ".nif", near=ndir) for x in n["parts"]) if p]
        kfm = files.find(n["base_model"] + ".kfm", near=ndir)
        kfs = [p for p in (files.find(k, near=ndir) for _, k in kfm_kfs(kfm))] if kfm else []
        kfs = [k for k in kfs if k]
        try:
            g = Converter(files).convert([base] + parts, kfs, name=str(nid))
            g.write_glb(dst)
            n["model"] = str(nid)
            n["animations"] = [a["name"] for a in g.j.get("animations", [])]
            print("npc", nid, n["name"], len(parts), "parts", len(kfs), "anims")
        except Exception as e:
            print("  npc", nid, "failed:", e)
    link_npc_models(proj, npc_defs, used)


def link_npc_models(proj, npc_defs, used):
    """Liga cada NPC ao .glb já exportado (também com --no-models: antes, rodar sem
    modelos apagava 'model' do npcs.json e os NPCs sumiam do jogo)."""
    from ground_offset import load
    out_n = os.path.join(proj, "assets", "npcs")
    for nid in used:
        n = npc_defs[nid]
        p = os.path.join(out_n, f"{nid}.glb")
        if not os.path.exists(p):
            continue
        n["model"] = str(nid)
        j, _ = load(p)
        n["animations"] = [a["name"] for a in j.get("animations", [])]
        anims = n["animations"]
        n["ground"] = round(lowest(p, anims[0] if anims else None) or 0.0, 3)


def export_icons(res, proj, skill_defs):
    from PIL import Image
    sdir = find_ci(os.path.join(res, "UI"), "Skill")
    out = os.path.join(proj, "assets", "skills")
    os.makedirs(out, exist_ok=True)
    for s in skill_defs.values():
        src = find_ci(sdir, s["icon"] + ".DDS") if sdir else None
        if src:
            Image.open(src).convert("RGBA").save(os.path.join(out, s["icon"] + ".png"))
        else:
            s["icon"] = ""


# ----------------------------------------------------------------------------- creation
def creation(proj):
    classes = json.load(open(os.path.join(proj, "data", "classes.json")))
    # starting weapon per class (LaxeLore design: the original server data is missing)
    start = {"1": ["11201"], "2": ["11501"], "3": ["11101"], "4": ["12701"],
             "5": ["11101", "11901"], "6": ["11601", "11901"], "7": ["12801"], "8": ["11301"]}
    base = []
    for cid in map(str, range(1, 9)):
        c = classes[cid]
        base.append({"id": int(cid), "name": c["name"], "tribe": c["tribe"], "attrs": c["attrs"],
                     "start_items": start[cid] + ["31101", "71111", "71111", "71111", "71211", "71211"],
                     "start_map": c["start_map"], "start_cell": c["start_cell"]})
    parts = os.path.join(proj, "assets", "parts")
    genders = {}
    for g, key in ((1, "man"), (2, "woman")):
        genders[key] = {
            "model": key,
            "faces": [f"111{g}300{n}" for n in range(1, 6) if os.path.exists(os.path.join(parts, f"111{g}300{n}.glb"))],
            "hairs": [f"111{g}1{n}01" for n in range(1, 10) if os.path.exists(os.path.join(parts, f"111{g}1{n}01.glb"))],
            "body": {"body": f"112{g}2000", "arms": f"112{g}4000", "feet": f"112{g}6000"},
            "part_prefix": f"112{g}",
        }
    return {"tribes": ["Tempskron", "Morion"], "classes": base, "genders": genders,
            "points_per_level": 5, "name_max": 15}


def quests(res, npc_ids):
    """QUEST (PristonParam): título e resumo em coreano. As quests usam NPCs de Ricarten e Pilai,
    mapas que não vieram no instalador; ficam exportadas para quando esses mapas existirem."""
    out = {}
    for row in table_rows(res, PARAM, "QUEST"):
        qid = struct.unpack_from("<I", row)[0]
        strs = [m.group().decode("cp949", "replace") for m in re.finditer(rb"[\xa1-\xfe\x20-\x7e]{4,}", row)]
        strs = [x for x in strs if "\ufffd" not in x]
        nums = [v for v in struct.unpack_from(f"<{len(row) // 4}I", row) if 40000 < v < 44000]
        out[str(qid)] = {"title_ko": strs[0] if strs else "", "summary_ko": strs[1] if len(strs) > 1 else "",
                         "npcs": sorted(set(nums)), "playable_here": any(n in npc_ids for n in nums)}
    return out


def anim_lengths(glb):
    from ground_offset import load
    j, acc = load(glb)
    out = {}
    for a in j.get("animations", []):
        t = 0.0
        for smp in a["samplers"]:
            x = acc(smp["input"])
            if len(x):
                t = max(t, float(x.max()))
        out[a["name"]] = round(t, 3)
    return out


def write_lengths(proj):
    """Animation durations so the (engine-free) simulation knows attack timings."""
    dd = os.path.join(proj, "data")
    pa = json.load(open(os.path.join(dd, "pc_animations.json")))
    pa["lengths"] = {g: anim_lengths(os.path.join(proj, "assets", "characters", g + ".glb")) for g in ("man", "woman")}
    json.dump(pa, open(os.path.join(dd, "pc_animations.json"), "w"), indent=1)
    mp = os.path.join(dd, "monsters.json")
    m = json.load(open(mp))
    cache = {}
    for v in m.values():
        if v["model"] not in cache:
            cache[v["model"]] = anim_lengths(os.path.join(proj, "assets", "monsters", v["model"] + ".glb"))
        v["lengths"] = {r: cache[v["model"]].get(a, 1.0) for r, a in v["roles"].items()}
    json.dump(m, open(mp, "w"), indent=1, ensure_ascii=False)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("game_root")
    ap.add_argument("project")
    ap.add_argument("--no-models", action="store_true")
    a = ap.parse_args()
    res = os.path.join(a.game_root, "resource")
    proj = a.project
    files = FileIndex(res)
    dd = os.path.join(proj, "data")
    items = json.load(open(os.path.join(dd, "items.json")))
    # armour parts become gender-neutral codes: "<part><0NN>" -> 112<g><code>
    for it in items.values():
        pm = it.pop("part_model", None)
        if pm:
            it["part_code"] = pm[4:]
        elif it.get("slot") in ("body", "arms", "feet", "head") and "part_code" not in it:
            pass
    sk = skills(res)
    nd = npcs(res)
    wm = world(res, nd)
    pt = portals(res)
    for p in pt.values():
        if p["map"] in wm:
            wm[p["map"]].setdefault("ports", []).append({"portal": [k for k, v in pt.items() if v is p][0], **p})
    minimaps(res, proj, wm)
    if a.no_models:
        link_npc_models(proj, nd, {p["npc"] for m in wm.values() for p in m["npcs"]})
    if not a.no_models:
        export_models(res, proj, files, nd, wm, items)
        export_icons(res, proj, sk)
        # skill effects (+ the ones build_items already exported)
        from build_items import build_effects, EFFECTS
        ids = set(EFFECTS)
        ep = os.path.join(dd, "effects.json")
        if os.path.exists(ep):
            ids |= set(json.load(open(ep)))
        for v in sk.values():
            if v["class"] in range(1, 9) or v["id"] < 200:
                ids |= {v.get("fx", "")}
                for an in v.get("anims") or []:
                    if an:
                        ids |= {an["fx_cast"], an["fx_hit"]}
        ids.discard("")
        ids.discard("0")
        build_effects(res, proj, sorted(ids), files)
    # items: keep only part codes that exist for at least the female model
    parts = os.path.join(proj, "assets", "parts")
    for it in items.values():
        if "part_code" in it and not os.path.exists(os.path.join(parts, "1122" + it["part_code"] + ".glb")):
            del it["part_code"]
    json.dump(items, open(os.path.join(dd, "items.json"), "w"), indent=1, ensure_ascii=False)
    used = {p["npc"] for m in wm.values() for p in m["npcs"]}
    json.dump({str(k): v for k, v in nd.items() if k in used}, open(os.path.join(dd, "npcs.json"), "w"),
              indent=1, ensure_ascii=False)
    json.dump(sk, open(os.path.join(dd, "skills.json"), "w"), indent=1, ensure_ascii=False)
    json.dump({"maps": {str(k): v for k, v in wm.items()},
               "portals": {str(k): v for k, v in pt.items()}},
              open(os.path.join(dd, "world.json"), "w"), indent=1, ensure_ascii=False)
    json.dump(creation(proj), open(os.path.join(dd, "creation.json"), "w"), indent=1)
    write_lengths(proj)
    q = quests(res, {p["npc"] for m in wm.values() for p in m["npcs"]})
    json.dump(q, open(os.path.join(dd, "quests.json"), "w"), indent=1, ensure_ascii=False)
    print("quests:", len(q), "with NPCs on our maps:", sum(1 for v in q.values() if v["playable_here"]))
    print(f"skills {len(sk)}  npcs placed {len(used)}  maps {len(wm)}  portals {len(pt)}")


if __name__ == "__main__":
    main()
