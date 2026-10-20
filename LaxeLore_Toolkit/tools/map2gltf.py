#!/usr/bin/env python3
"""
map2gltf — builds a complete LaxeLore / PT2 map as one glTF 2.0 (.glb).

Contents of the output:
  * Terrain     — resource/Object/map/<Map>/<Map>BTM.nif (100 chunks, atlas
                  textures + lightmap baked into vertex colours)
  * Objects     — every placement from resource/map/<Map>/<Map>.QMO
                  (meshes are shared between copies, so the file stays small)
  * Spawns      — monster spawn zones from <Map>.MON as empty nodes named
                  "spawn_<monsterId>" with glTF "extras" (count, area, ...)
  * NPCs        — NPC records found at the end of <Map>.PCC
  * Walkability — written separately as <out>_walkable.png (1 px = 1 cell)
                  and the height grid as <out>_height.npy / .png

File formats (reverse-engineered, see FORMATS.md):
  .PCC  u16 ver, u16 mapId, u16 sizeX, u16 sizeY, u16 cell, u16 gridW, u16 gridH,
        u16 0, u16 0, u16 nNpc, then gridW*gridH cells of 9 bytes
        (f32 height, u8 1, u8 blocked (0 = walkable!), 3x u8 0), then nNpc x 21-byte records
  .QMO  u16 sectorsX, u16 sectorsY, (n+1) u32 offsets; at each offset:
        u32 count + count x 68-byte records:
        u32 modelId, 9 f32 matrix (Z-up, row-vector), f32 x, f32 z(height), f32 y, 4 u32 0
        (bytes between the table and the first sector are leftover memory)
  .MON  u16 ver, u16 mapId, u16 count, count x 22-byte records:
        u8 flag, u16 x1, u16 y1, u16 x2, u16 y2 (grid cells), u32 monsterId,
        u32 count, u32 respawn?, u8 0

Usage:
  map2gltf.py GAME_ROOT WindForest -o WindForest.glb [--no-objects] [--scale 0.04]
"""
import argparse
import copy
import math
import os
import struct
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from nif2gltf import Converter, FileIndex, NifFormat, load_nif, mat_to_quat   # noqa: E402


# ----------------------------------------------------------------------------- parsers
def read_pcc(path):
    b = open(path, "rb").read()
    ver, map_id, sx, sy, cell, gw, gh, _, _, n_npc = struct.unpack_from("<10H", b, 0)
    cells = np.frombuffer(b, dtype=np.uint8, count=gw * gh * 9, offset=20).reshape(gh, gw, 9)
    height = cells[:, :, 0:4].copy().view("<f4").reshape(gh, gw)
    walk = (cells[:, :, 5] == 0).astype(np.uint8)   # byte 5 is a BLOCKED flag
    npcs = []
    o = 20 + gw * gh * 9
    for _ in range(n_npc):
        flag, x, y, npc_id, a, f, c = struct.unpack_from("<BHHIIfI", b, o)
        npcs.append({"x": x, "y": y, "npc_id": npc_id, "param": a, "f": f, "index": c})
        o += 21
    return {"version": ver, "map_id": map_id, "size": (sx, sy), "cell": cell,
            "grid": (gw, gh), "height": height, "walkable": walk, "npcs": npcs}


def read_qmo(path):
    b = open(path, "rb").read()
    w, h = struct.unpack_from("<HH", b, 0)
    offs = struct.unpack_from(f"<{w * h}I", b, 4)
    out = []
    for o in offs:
        if o + 4 > len(b):
            continue
        n = struct.unpack_from("<I", b, o)[0]
        for k in range(n):
            r = struct.unpack_from("<I9f3f4I", b, o + 4 + k * 68)
            m = np.array(r[1:10], dtype=np.float64).reshape(3, 3)
            px, pz, py = r[10:13]
            out.append({"model": r[0], "matrix": m, "pos": (px, py, pz)})
    return out


def read_mon(path):
    """.MON: u16 versão, u16 mapa, u16 n | n registros de 22 bytes:
    u8 flag, u16 x1, y1, x2, y2 (células), u32 id (monstro, ou NPC quando x1==x2), u32 quantidade,
    u16 respawn (s), u8 ?, u8 n_pontos, u8 ? — seguidos de n_pontos × (u8, u32 x, u32 y) de patrulha
    (cliente 2008; no de 2007 n_pontos é sempre 0)."""
    b = open(path, "rb").read()
    ver, map_id, n = struct.unpack_from("<HHH", b, 0)
    out = []
    o = 6
    for k in range(n):
        if o + 22 > len(b):
            break
        flag, x1, y1, x2, y2, mid, cnt, resp = struct.unpack_from("<BHHHHIIH", b, o)
        npts = b[o + 20]
        o += 22
        pts = []
        for _ in range(npts):
            _, px, py = struct.unpack_from("<BII", b, o)
            pts.append([px, py])
            o += 9
        rec = {"flag": flag, "x1": x1, "y1": y1, "x2": x2, "y2": y2,
               "monster_id": mid, "count": cnt, "respawn": resp}
        if pts:
            rec["path"] = pts
        out.append(rec)
    return out


def find_ci(folder, name):
    if not os.path.isdir(folder):
        return None
    low = name.lower()
    for f in os.listdir(folder):
        if f.lower() == low:
            return os.path.join(folder, f)
    return None


# ----------------------------------------------------------------------------- builder
class MapBuilder(Converter):
    def clone(self, idx, parent_list, remap):
        node = copy.deepcopy(self.g.j["nodes"][idx])
        kids = node.pop("children", [])
        node.pop("skin", None)
        new = self.g.add("nodes", node)
        remap[idx] = new
        parent_list.append(new)
        for c in kids:
            self.clone(c, node.setdefault("children", []), remap)
        if not node.get("children"):
            node.pop("children", None)
        return new

    def fix_clone_skins(self, remap):
        for old, new in remap.items():
            sk = self.g.j["nodes"][old].get("skin")
            if sk is None:
                continue
            s = copy.deepcopy(self.g.j["skins"][sk])
            s["joints"] = [remap.get(j, j) for j in s["joints"]]
            self.g.j["nodes"][new]["skin"] = self.g.add("skins", s)

    def model_template(self, path, holder):
        """Convert a .nif once under `holder`, return its root node index."""
        before = len(self.g.j["nodes"])
        data = self.load_part(path)
        root = self.g.add("nodes", {"name": os.path.splitext(os.path.basename(path))[0]})
        self.g.j["nodes"][holder].setdefault("children", []).append(root)
        self.pending_skins = []
        for r in data.roots:
            if isinstance(r, NifFormat.NiAVObject):
                self.visit(r, root)
        self.finish_skins()
        return root if len(self.g.j["nodes"]) > before + 1 else None


def build(game_root, map_name, out, scale=0.04, objects=True, limit=None):
    res = os.path.join(game_root, "resource") if os.path.isdir(os.path.join(game_root, "resource")) else game_root
    map_dir = find_ci(os.path.join(res, "map"), map_name)
    obj_dir = find_ci(os.path.join(res, "Object", "map"), map_name) or find_ci(os.path.join(res, "object", "map"), map_name)
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    files = FileIndex(res)
    mb = MapBuilder(files, scale=scale)
    g = mb.g
    h = math.sqrt(0.5)
    world = g.add("nodes", {"name": map_name, "rotation": [-h, 0.0, 0.0, h], "scale": [scale] * 3})
    g.j["scenes"][0]["nodes"].append(world)
    report = {"map": map_name}

    # ---- terrain
    btm = find_ci(obj_dir, f"{map_name}BTM.nif") if obj_dir else None
    if btm:
        terrain = g.add("nodes", {"name": "Terrain"})
        g.j["nodes"][world].setdefault("children", []).append(terrain)
        mb.model_template(btm, terrain)
        report["terrain"] = os.path.basename(btm)

    # ---- grid data
    pcc_path = next((os.path.join(map_dir, f) for f in os.listdir(map_dir) if f.lower().endswith(".pcc")), None) if map_dir else None
    pcc = read_pcc(pcc_path) if pcc_path else None
    if pcc:
        from PIL import Image
        hgt = pcc["height"]
        np.save(os.path.splitext(out)[0] + "_height.npy", hgt)
        lo, hi = float(hgt.min()), float(hgt.max())
        Image.fromarray(((hgt - lo) / max(hi - lo, 1) * 65535).astype(np.uint16)).save(os.path.splitext(out)[0] + "_height16.png")
        Image.fromarray((pcc["walkable"] > 0).astype(np.uint8) * 255).save(os.path.splitext(out)[0] + "_walkable.png")
        report["grid"] = pcc["grid"]
        report["cell_units"] = pcc["cell"]
        report["height_range_units"] = (lo, hi)
        cell = pcc["cell"]
        npcs = g.add("nodes", {"name": "NPCs", "children": []})
        g.j["nodes"][world].setdefault("children", []).append(npcs)
        for n in pcc["npcs"]:
            x, y = n["x"] * cell, n["y"] * cell
            z = float(hgt[min(n["y"], hgt.shape[0] - 1), min(n["x"], hgt.shape[1] - 1)])
            idx = g.add("nodes", {"name": f"npc_{n['npc_id']}", "translation": [x, y, z], "extras": n})
            g.j["nodes"][npcs]["children"].append(idx)
        report["npcs"] = len(pcc["npcs"])

    # ---- monster spawns
    mon_path = next((os.path.join(map_dir, f) for f in os.listdir(map_dir) if f.lower().endswith(".mon")), None) if map_dir else None
    if mon_path and pcc:
        spawns = g.add("nodes", {"name": "MonsterSpawns", "children": []})
        g.j["nodes"][world].setdefault("children", []).append(spawns)
        cell = pcc["cell"]
        hgt = pcc["height"]
        for k, m in enumerate(read_mon(mon_path)):
            cx, cy = (m["x1"] + m["x2"]) / 2, (m["y1"] + m["y2"]) / 2
            z = float(hgt[min(int(cy), hgt.shape[0] - 1), min(int(cx), hgt.shape[1] - 1)])
            idx = g.add("nodes", {"name": f"spawn_{m['monster_id']}_{k}",
                                  "translation": [cx * cell, cy * cell, z],
                                  "scale": [max(1, (m["x2"] - m["x1"]) * cell / 2), max(1, (m["y2"] - m["y1"]) * cell / 2), 1],
                                  "extras": m})
            g.j["nodes"][spawns]["children"].append(idx)
        report["spawns"] = len(read_mon(mon_path))

    # ---- objects
    if objects:
        qmo_path = next((os.path.join(map_dir, f) for f in os.listdir(map_dir) if f.lower().endswith(".qmo")), None)
        places = read_qmo(qmo_path) if qmo_path else []
        if limit:
            places = places[:limit]
        protos_holder = g.add("nodes", {"name": "_prototypes"})   # not in scene
        objs = g.add("nodes", {"name": "Objects", "children": []})
        g.j["nodes"][world].setdefault("children", []).append(objs)
        protos, missing = {}, set()
        for p in places:
            mid = p["model"]
            if mid not in protos:
                path = find_ci(obj_dir, f"{mid}.nif") if obj_dir else None
                if path is None:
                    path = files.find(f"{mid}.nif")
                protos[mid] = mb.model_template(path, protos_holder) if path else None
                if path is None:
                    missing.add(mid)
            proto = protos[mid]
            if proto is None:
                continue
            m = p["matrix"].T                         # stored row-vector -> column-vector
            sc = np.linalg.norm(m, axis=0)
            rot = m / np.where(sc == 0, 1, sc)
            node = {"name": f"{mid}",
                    "translation": [float(v) for v in p["pos"]],
                    "rotation": [float(v) for v in mat_to_quat(rot)],
                    "scale": [float(v) for v in sc]}
            inst = g.add("nodes", node)
            g.j["nodes"][objs]["children"].append(inst)
            remap = {}
            mb.clone(proto, node.setdefault("children", []), remap)
            mb.fix_clone_skins(remap)
        g.drop_nodes(protos_holder)     # templates were only needed for cloning
        report["objects"] = len(places)
        report["unique_models"] = len(protos)
        report["missing_models"] = sorted(missing)
    g.write_glb(out)
    report["warnings"] = sorted(set(mb.warnings))
    return report


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("game_root")
    ap.add_argument("map")
    ap.add_argument("-o", "--out")
    ap.add_argument("--scale", type=float, default=0.04)
    ap.add_argument("--no-objects", action="store_true")
    ap.add_argument("--limit", type=int)
    a = ap.parse_args()
    out = a.out or f"{a.map}.glb"
    rep = build(a.game_root, a.map, out, a.scale, not a.no_objects, a.limit)
    for k, v in rep.items():
        if k != "warnings":
            print(f"{k}: {v}")
    for w in rep["warnings"][:30]:
        print("  warning:", w)


if __name__ == "__main__":
    main()
