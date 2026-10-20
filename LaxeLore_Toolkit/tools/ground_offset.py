#!/usr/bin/env python3
"""
ground_offset — how far a skinned model's lowest vertex is from its origin
in a given animation (first frame). Used to put monsters and characters
with their feet on the ground: the Gamebryo files often keep the
"Scene Root"/Bip01 height in a way that leaves the model floating.

  ground_offset.py MODEL.glb [ANIMATION_NAME]   -> prints metres (negative = below origin)
"""
import json
import struct
import sys

import numpy as np


def load(path):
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
        arr = np.frombuffer(b, comp[a["componentType"]], a["count"] * k, off + v.get("byteOffset", 0) + a.get("byteOffset", 0))
        if a.get("normalized") and a["componentType"] == 5121:
            arr = arr / 255.0
        return arr.reshape(a["count"], k) if k > 1 else arr
    return j, acc


def qmat(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def lowest(path, anim=None, t_frac=0.0):
    j, acc = load(path)
    nodes = j["nodes"]
    trs = [{"t": np.array(n.get("translation", [0, 0, 0]), float),
            "r": np.array(n.get("rotation", [0, 0, 0, 1]), float),
            "s": np.array(n.get("scale", [1, 1, 1]), float)} for n in nodes]
    anims = j.get("animations", [])
    a = next((x for x in anims if x["name"] == anim), anims[0] if anims and anim is None else None)
    if a:
        for ch in a["channels"]:
            s = a["samplers"][ch["sampler"]]
            times = acc(s["input"])
            vals = acc(s["output"])
            k = int(round(t_frac * (len(times) - 1)))
            path_ = ch["target"]["path"]
            key = {"translation": "t", "rotation": "r", "scale": "s"}.get(path_)
            if key:
                trs[ch["target"]["node"]][key] = np.array(vals[k], float)
    parent = {}
    for i, n in enumerate(nodes):
        for c in n.get("children", []):
            parent[c] = i
    cache = {}

    def W(i):
        if i not in cache:
            m = np.eye(4)
            m[:3, :3] = qmat(trs[i]["r"]) * trs[i]["s"]
            m[:3, 3] = trs[i]["t"]
            cache[i] = W(parent[i]) @ m if i in parent else m
        return cache[i]
    low = None
    for i, n in enumerate(nodes):
        if "mesh" not in n:
            continue
        for prim in j["meshes"][n["mesh"]]["primitives"]:
            P = acc(prim["attributes"]["POSITION"]).astype(float)
            Ph = np.c_[P, np.ones(len(P))]
            if "skin" in n and "JOINTS_0" in prim["attributes"]:
                sk = j["skins"][n["skin"]]
                ibm = acc(sk["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
                mats = np.array([W(jn) @ ibm[k] for k, jn in enumerate(sk["joints"])])
                J = acc(prim["attributes"]["JOINTS_0"]).astype(int)
                Wt = acc(prim["attributes"]["WEIGHTS_0"]).astype(float)
                V = np.zeros((len(P), 4))
                for c in range(4):
                    V += Wt[:, c:c + 1] * np.einsum("nij,nj->ni", mats[J[:, c]], Ph)
                y = V[:, 1]
            else:
                y = (W(i) @ Ph.T).T[:, 1]
            m = float(y.min())
            low = m if low is None else min(low, m)
    return low


if __name__ == "__main__":
    print(lowest(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else None))
