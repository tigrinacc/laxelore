#!/usr/bin/env python3
"""
object_collision — computes which map cells are blocked by placed objects
(tree trunks, houses, rocks, fences) from the map .glb, for the Godot grid.

The original .PCC "blocked" layer covers cliffs and map borders but players
could still walk through many props. Rule used here: a cell is blocked when an
OPAQUE, near-VERTICAL surface of an object passes through it at body height
(0.25 m – 1.9 m above the ground). Floors (bridges, platforms) and alpha-tested
foliage (leaves, grass) never block.

  object_collision.py MAP.glb MAP.grid  -> rewrites the grid as version 2
                                           with an extra "object blocked" layer
"""
import json
import struct
import sys

import numpy as np

BAND = (0.25, 1.9)          # metres above the ground
SAMPLE = 0.35               # metres between samples on each triangle


def load_glb(path):
    b = open(path, "rb").read()
    n = struct.unpack_from("<I", b, 12)[0]
    j = json.loads(b[20:20 + n])
    off = 20 + n + 8
    comp = {5126: np.float32, 5123: np.uint16, 5125: np.uint32, 5121: np.uint8}
    kinds = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}

    def acc(i):
        a = j["accessors"][i]
        v = j["bufferViews"][a["bufferView"]]
        k = kinds[a["type"]]
        arr = np.frombuffer(b, comp[a["componentType"]], a["count"] * k, off + v["byteOffset"])
        return arr.reshape(a["count"], k) if k > 1 else arr
    return j, acc


def quat_mat(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def read_grid(path):
    b = open(path, "rb").read()
    assert b[:4] == b"LXGR"
    ver, w, h, cell = struct.unpack_from("<IIIf", b, 4)
    o = 20
    hts = np.frombuffer(b, np.float32, w * h, o).reshape(h, w)
    o += w * h * 4
    walk = np.frombuffer(b, np.uint8, w * h, o).reshape(h, w)
    return w, h, cell, hts, walk


def main(argv=None):
    argv = argv or sys.argv[1:]
    glb, grid_path = argv[0], argv[1]
    w, h, cell, hts, walk = read_grid(grid_path)
    j, acc = load_glb(glb)
    nodes = j["nodes"]
    parent = {}
    for i, n in enumerate(nodes):
        for c in n.get("children", []):
            parent[c] = i

    local = []
    for n in nodes:
        m = np.eye(4)
        m[:3, :3] = quat_mat(np.array(n.get("rotation", [0, 0, 0, 1]), float)) * np.array(n.get("scale", [1, 1, 1]), float)
        m[:3, 3] = n.get("translation", [0, 0, 0])
        local.append(m)
    world = {}

    def W(i):
        if i not in world:
            world[i] = (W(parent[i]) @ local[i]) if i in parent else local[i]
        return world[i]

    def under_objects(i):
        while i in parent:
            if nodes[i]["name"] == "Objects":
                return True
            i = parent[i]
        return False

    blocked = np.zeros((h, w), dtype=np.uint8)
    tri_count = 0
    for i, n in enumerate(nodes):
        if "mesh" not in n or not under_objects(i):
            continue
        M = W(i)
        for prim in j["meshes"][n["mesh"]]["primitives"]:
            mat = j["materials"][prim["material"]] if "material" in prim else {}
            if mat.get("alphaMode", "OPAQUE") != "OPAQUE":
                continue          # leaves, grass, decals
            P = acc(prim["attributes"]["POSITION"]).astype(np.float64)
            idx = acc(prim["indices"]).astype(np.int64).reshape(-1, 3)
            V = (M @ np.c_[P, np.ones(len(P))].T).T[:, :3]
            A, B, C = V[idx[:, 0]], V[idx[:, 1]], V[idx[:, 2]]
            nrm = np.cross(B - A, C - A)
            ln = np.linalg.norm(nrm, axis=1)
            ok = ln > 1e-9
            vertical = np.zeros(len(A), bool)
            vertical[ok] = np.abs(nrm[ok, 1] / ln[ok]) < 0.6       # walls, not floors
            A, B, C = A[vertical], B[vertical], C[vertical]
            tri_count += len(A)
            edge = np.maximum(np.linalg.norm(B - A, axis=1), np.linalg.norm(C - A, axis=1))
            steps = np.clip((edge / SAMPLE).astype(int) + 1, 1, 40)
            for s in np.unique(steps):
                sel = steps == s
                u, v = np.meshgrid(np.linspace(0, 1, s + 1), np.linspace(0, 1, s + 1))
                m = (u + v) <= 1.0
                u, v = u[m], v[m]
                a, bb, c = A[sel], B[sel], C[sel]
                pts = a[:, None, :] + u[None, :, None] * (bb - a)[:, None, :] + v[None, :, None] * (c - a)[:, None, :]
                pts = pts.reshape(-1, 3)
                gx = np.floor(pts[:, 0] / cell).astype(int)
                gy = np.floor(-pts[:, 2] / cell).astype(int)
                inside = (gx >= 0) & (gy >= 0) & (gx < w) & (gy < h)
                gx, gy, py = gx[inside], gy[inside], pts[inside, 1]
                rel = py - hts[gy, gx]
                hit = (rel > BAND[0]) & (rel < BAND[1])
                blocked[gy[hit], gx[hit]] = 1
    newly = int(((blocked == 1) & (walk == 1)).sum())
    with open(grid_path, "wb") as f:
        f.write(b"LXGR" + struct.pack("<IIIf", 2, w, h, cell))
        f.write(np.ascontiguousarray(hts).tobytes())
        f.write(np.ascontiguousarray(walk).tobytes())
        f.write(np.ascontiguousarray(blocked).tobytes())
    print(f"vertical opaque triangles: {tri_count}  object-blocked cells: {int(blocked.sum())} "
          f"(of which {newly} were walkable before)")
    return blocked, walk


if __name__ == "__main__":
    main()
