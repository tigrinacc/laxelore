#!/usr/bin/env python3
"""
build_items — items, classes, player animation sets and effects for the Godot project.

  build_items.py GAME_ROOT GODOT_PROJECT_DIR [--no-models] [--no-effects]

Writes:
  data/items.json            every item: name, kind, slot, stats (ITEM_S) + model/icon/ground/bone (ClientRes Item)
  data/classes.json          the 40 jobs of dCHARACTER_STATE: tribe, start attributes, stat points per level
  data/pc_animations.json    stance (idle/walk/run) and attack animations per weapon type (PCStateAni/PCAttackAni/PCAni)
  assets/items/<model>.glb   weapon and shield models (Object/Item/2xxxxxxx.nif)
  assets/icons/<icon>.png    inventory icons (UI/Item/*.DDS)
  assets/parts/<id>.glb      female armour parts (body/arms/feet, Object/PC/1122xxxx.nif)
  assets/effects/<id>.glb+json  original effects (Object/effect + ground-drop models 42108xxx)

Byte offsets (all little-endian) are documented in docs/FORMATS.md of the toolkit.
"""
import argparse
import json
import os
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from map2gltf import find_ci   # noqa: E402
from nif2gltf import Converter, FileIndex   # noqa: E402
from extract_data import pda_tables   # noqa: E402
from build_godot_assets import table_rows, CLIENT, PARAM   # noqa: E402

# Effects used by the prototype (PcEffect table)
EFFECTS = {
    "42108210": "level up",
    "42101212": "critical (bare hands)",
    "42101312": "critical (one-hand sword)",
    "42103202": "victim hit",
    "42108110": "ground click",
    "42108140": "monster selected",
    "42108310": "HP potion",
    "42108330": "MP potion",
    "42108540": "speed up",
}

# Item id prefix (id // 100) -> (kind, slot, attack type of PCAttackAni, stance of PCStateAni)
WEAPONS = {
    111: ("one-hand sword", "weapon", 2, 2), 112: ("one-hand axe", "weapon", 3, 2),
    113: ("one-hand mace", "weapon", 4, 2), 115: ("claw", "weapon", 5, 2),
    116: ("javelin", "weapon", 14, 5), 121: ("two-hand sword", "weapon", 6, 3),
    122: ("two-hand axe", "weapon", 7, 3), 123: ("two-hand hammer", "weapon", 8, 3),
    124: ("scythe", "weapon", 9, 3), 127: ("bow", "weapon", 15, 6),
    128: ("staff", "weapon", 17, 8),
}
OTHER = {
    119: ("shield", "shield"), 311: ("armor", "body"), 312: ("gauntlet", "arms"),
    313: ("sabaton", "feet"), 314: ("circlet", "head"), 321: ("robe", "body"),
    322: ("glove", "arms"), 323: ("boots", "feet"), 511: ("belt", "belt"),
    512: ("ring", "ring"), 513: ("amulet", "amulet"), 514: ("sheltom", "sheltom"),
    711: ("health potion", "potion"), 712: ("mana potion", "potion"),
}
# armour pieces -> female body part model (Object/PC/1122<p>0NN.nif) so the look can change
PART_OF = {311: 2, 321: 3, 312: 4, 322: 5, 313: 6, 323: 7, 314: 1}


def cstr(b, enc="latin1"):
    return b.split(b"\0")[0].decode(enc, "replace")


def item_stats(res):
    """ITEM_S (PristonParam). As colunas têm nome no PTGameD.exe (ITEM_NAME, QUANTITY, DistanceType,
    EquipLimitType, EquipLimitValue, ContinuanceTime, CoolTimeType, Weight, Price, MaxDurability,
    AttackSpeed, AttackRange, AttackStr, MinAttack, MaxAttack, MagicAttackStr, DefenceStr, BlockRate,
    CarriWeight, Earth, Water, Fire, Wind, HPRecover, MPRecover, MaxAdd...); os offsets abaixo foram
    conferidos item a item (anéis = resistências, cinto = carga, robe = MP, escudo = bloqueio...)."""
    out = {}
    for row in table_rows(res, PARAM, "ITEM_S"):
        iid = struct.unpack_from("<I", row)[0]
        u16 = lambda o: struct.unpack_from("<H", row, o)[0]   # noqa: E731
        out[iid] = {
            "name": cstr(row[14:44]),
            "distance": u16(44),                 # 1 corpo a corpo, 2 à distância
            "limit_type": u16(46), "limit_value": u16(48),   # EquipLimitType/Value (grupo de equipamento)
            "weight": u16(55),                   # Weight: poção/anel 1, espada 4..23, armadura 6..9
            "price": struct.unpack_from("<I", row, 57)[0],
            "durability": u16(65),
            "speed": u16(67),                    # 1000 = 10.0 na janela
            "range": row[69],
            "attack_rating": u16(70),            # AttackStr: taxa de acerto
            "atk_min": u16(72), "atk_max": u16(74),
            "magic": u16(76),                    # MagicAttackStr (cajados, amuletos)
            "defense": u16(78), "block": u16(80),
            "carry": u16(82),                    # CarriWeight (cintos)
            "bonus": u16(82),                    # (nome antigo, igual a carry)
            "ring": list(struct.unpack_from("<4H", row, 84)),   # resistências terra, água, fogo, vento
            "hp": round(struct.unpack_from("<f", row, 92)[0], 1),
            "mp": round(struct.unpack_from("<f", row, 96)[0], 1),
            "req_level": u16(132), "req_str": u16(134),
            "bonus_type": u16(138), "bonus_value": u16(140),   # 1 acerto, 2 velocidade de movimento, 4 crítico
            "absorb": u16(142) or u16(144),      # absorção (armaduras; escudos em +144)
            "add_resist": list(struct.unpack_from("<4H", row, 152)),
            "avoid": u16(160),                   # evasão (amuletos)
            "add_hp": u16(170), "add_mp": u16(172),
            "tier": row[178],
        }
    return out


def item_client(res):
    out = {}
    for row in table_rows(res, CLIENT, "Item"):
        iid = struct.unpack_from("<I", row)[0]
        model, tex, group = struct.unpack_from("<III", row, 40)
        bone = row[52:84].split(b"\0")[0]
        icon_m, icon_w = struct.unpack_from("<II", row, 112)
        trail, snd1, snd2, snd3, ground = struct.unpack_from("<5I", row, 120)
        out[iid] = {"model": model, "group": group,
                    "bone": bone.decode("latin1") if bone and bone[0] != 0xCD else "",
                    "icon": icon_w or icon_m, "trail": trail, "ground": ground}
    return out


def build_items(res, proj, files, models=True):
    stats, client = item_stats(res), item_client(res)
    items, glbs, icons, grounds = {}, set(), set(), set()
    os.makedirs(os.path.join(proj, "assets", "items"), exist_ok=True)
    os.makedirs(os.path.join(proj, "assets", "icons"), exist_ok=True)
    for iid, s in sorted(stats.items()):
        c = client.get(iid, {})
        pre = iid // 100
        it = dict(s)
        if pre in WEAPONS:
            k, slot, atype, stance = WEAPONS[pre]
            if pre == 127 and "cross" in s["name"].lower():
                k, atype, stance = "crossbow", 16, 7
            it.update(kind=k, slot=slot, attack_type=atype, stance=stance)
        elif pre in OTHER:
            it.update(kind=OTHER[pre][0], slot=OTHER[pre][1])
        else:
            it.update(kind="misc", slot="")
        if pre in PART_OF:
            it["part_model"] = f"1122{PART_OF[pre]}0{iid % 100:02d}"
        it["two_handed"] = 121 <= pre <= 128
        if c.get("model") and (pre in WEAPONS or pre == 119):
            it["model"] = str(c["model"])
            glbs.add(c["model"])
        if c.get("bone"):
            it["bone"] = c["bone"]
        if c.get("icon"):
            it["icon"] = str(c["icon"])
            icons.add(c["icon"])
        if c.get("ground"):
            it["ground"] = str(c["ground"])
            grounds.add(c["ground"])
        items[str(iid)] = it

    done = 0
    if models:
        idir = find_ci(os.path.join(res, "Object"), "Item")
        for m in sorted(glbs):
            out = os.path.join(proj, "assets", "items", f"{m}.glb")
            nif = files.find(f"{m}.nif", near=idir)
            if not nif:
                continue
            if not os.path.exists(out):
                Converter(files).convert(nif, name=str(m)).write_glb(out)
            done += 1
    from PIL import Image
    udir = find_ci(os.path.join(res, "UI"), "Item")
    n_icons = 0
    for ic in sorted(icons):
        src = find_ci(udir, f"{ic}.DDS") if udir else None
        if not src:
            continue
        dst = os.path.join(proj, "assets", "icons", f"{ic}.png")
        if not os.path.exists(dst):
            Image.open(src).convert("RGBA").save(dst)
        n_icons += 1
    for it in items.values():
        if "icon" in it and not os.path.exists(os.path.join(proj, "assets", "icons", it["icon"] + ".png")):
            del it["icon"]
        if "model" in it and not os.path.exists(os.path.join(proj, "assets", "items", it["model"] + ".glb")):
            del it["model"]
    json.dump(items, open(os.path.join(proj, "data", "items.json"), "w"), indent=1, ensure_ascii=False)
    print(f"items: {len(items)}  models: {done}  icons: {n_icons}  ground models: {len(grounds)}")
    return items, sorted(grounds)


def build_parts(res, proj, files, items):
    """Body parts (armour look) for the female character: Object/PC/1122<p>0NN.nif.
    Exported on their own; in Godot the meshes are re-bound to the character skeleton
    (bones have the same names). The 'Lv00' parts are the look with no armour."""
    out_dir = os.path.join(proj, "assets", "parts")
    os.makedirs(out_dir, exist_ok=True)
    pdir = find_ci(os.path.join(res, "Object"), "PC")
    wanted = {f"1122{p}000" for p in (2, 4, 6)}
    wanted |= {it["part_model"] for it in items.values() if "part_model" in it}
    ok = 0
    for pid in sorted(wanted):
        dst = os.path.join(out_dir, pid + ".glb")
        nif = files.find(pid + ".nif", near=pdir)
        if not nif:
            continue
        if not os.path.exists(dst):
            try:
                Converter(files).convert(nif, name=pid).write_glb(dst)
            except Exception as e:
                print("  part", pid, "failed:", e)
                continue
        ok += 1
    for it in items.values():
        if "part_model" in it and not os.path.exists(os.path.join(out_dir, it["part_model"] + ".glb")):
            del it["part_model"]
    json.dump(items, open(os.path.join(proj, "data", "items.json"), "w"), indent=1, ensure_ascii=False)
    print("body parts:", ok)


def build_classes(res, proj):
    p = find_ci(os.path.join(res, "system"), "PristonParam_Eng.PDA") or find_ci(os.path.join(res, "system"), "PristonParam.PDA")
    _, tables = pda_tables(p)
    d = dict(tables)["dCHARACTER_STATE"]
    out = {}
    for k in range((len(d) - 6) // 96):
        r = d[6 + k * 96: 6 + (k + 1) * 96]
        jid = struct.unpack_from("<I", r)[0]
        out[str(jid)] = {
            "name": cstr(r[29:48]),
            "tribe": {1: "Tempskron", 2: "Morion"}.get(r[28], "?"),
            "start_map": struct.unpack_from("<H", r, 51)[0],
            "start_cell": list(struct.unpack_from("<HH", r, 53)),
            # order used by the game for players AND monsters: Str, Health, Agi, Int, Spirit
            "attrs": list(struct.unpack_from("<5H", r, 77)),
            "value_200": struct.unpack_from("<I", r, 87)[0],
            "points_per_level": r[91],
        }
    json.dump(out, open(os.path.join(proj, "data", "classes.json"), "w"), indent=1)
    print("classes:", len(out))
    return out


def build_pc_animations(res, proj, gender_digit="1"):
    """Stances and attack sets. PCStateAni lists generic ids 810xxxxx; files are 81<g>xxxxx."""
    ani = {}
    for row in table_rows(res, CLIENT, "PCAni"):
        ani[struct.unpack_from("<I", row)[0]] = cstr(row[38:50])[:-3]

    basic = {}
    for aid, kf in ani.items():          # basic actions have PCAni ids < 100
        if aid < 100:
            basic.setdefault(kf[-3:], kf)

    def g(x):
        """PCStateAni stores generic ids (810xxxxx); the real file is the PCAni
        entry with the same last three digits (e.g. 81000013 -> 81101013)."""
        s = str(x)
        return basic.get(s[-3:], s[:2] + gender_digit + s[3:])

    stances = {}
    for row in table_rows(res, CLIENT, "PCStateAni"):
        sid = struct.unpack_from("<I", row)[0]
        v = struct.unpack_from("<13I", row, 40)
        if not sid:
            continue
        # PCAni rows 12-19 / 20-27 / 28-35 are "idle / walk / run" for the 8 stances
        # (bare hands, one-hand, two-hand, dual, javelin, bow, crossbow, staff)
        stances[str(sid)] = {"idle": ani.get(11 + sid, g(v[0])), "idle2": g(v[1]) if v[1] else "",
                             "die": g(v[6]), "hit": g(v[8]), "pickup": g(v[10]),
                             "walk": ani.get(19 + sid, g(v[11])), "run": ani.get(27 + sid, g(v[12]))}
    attacks = {}
    for row in table_rows(res, CLIENT, "PCAttackAni"):
        aid = struct.unpack_from("<I", row)[0]
        if not aid:
            continue
        v = struct.unpack_from("<10I", row, 40)
        main = [ani[x] for x in v[:2] if x in ani]
        subs = [ani[x] for x in v[2:6] if x in ani]
        attacks[str(aid)] = {"main": list(dict.fromkeys(main)), "sub": list(dict.fromkeys(subs)),
                             "combo": ani.get(v[6], ""), "critical": ani.get(v[9], "")}
    out = {"stances": stances, "attacks": attacks,
           "names": {"1": "bare hands", "2": "one-hand sword", "3": "one-hand axe", "4": "one-hand mace",
                     "5": "claw", "6": "two-hand sword", "7": "two-hand axe", "8": "two-hand hammer",
                     "9": "scythe/pike", "10": "dual swords", "11": "dual axes", "12": "dual maces",
                     "13": "dual claws", "14": "javelin", "15": "bow", "16": "crossbow", "17": "staff"}}
    json.dump(out, open(os.path.join(proj, "data", "pc_animations.json"), "w"), indent=1)
    print("pc animation sets:", len(stances), "stances,", len(attacks), "attack types")
    return out


def build_effects(res, proj, ids, files):
    import effect2json
    out_dir = os.path.join(proj, "assets", "effects")
    ok = []
    for eid in ids:
        try:
            r = effect2json.convert(res, out_dir, str(eid), files)
            ok.append(str(eid))
            if r["warnings"]:
                print("  effect", eid, "warnings:", r["warnings"])
        except Exception as e:   # keep going: a missing effect only disables that effect
            print("  effect", eid, "failed:", e)
    json.dump({k: EFFECTS.get(k, "item on the ground") for k in ok},
              open(os.path.join(proj, "data", "effects.json"), "w"), indent=1)
    print("effects:", len(ok))
    return ok


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("game_root")
    ap.add_argument("project")
    ap.add_argument("--no-models", action="store_true")
    ap.add_argument("--no-effects", action="store_true")
    a = ap.parse_args()
    res = os.path.join(a.game_root, "resource")
    os.makedirs(os.path.join(a.project, "data"), exist_ok=True)
    files = FileIndex(res)
    items, grounds = build_items(res, a.project, files, models=not a.no_models)
    if not a.no_models:
        build_parts(res, a.project, files, items)
    build_classes(res, a.project)
    build_pc_animations(res, a.project)
    if not a.no_effects:
        build_effects(res, a.project, list(EFFECTS) + [str(g) for g in grounds], files)


if __name__ == "__main__":
    main()
