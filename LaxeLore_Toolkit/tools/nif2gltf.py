#!/usr/bin/env python3
"""
nif2gltf — converts LaxeLore / Priston Tale 2 Gamebryo .nif (+ .kf) to glTF 2.0 (.glb).

The .glb opens directly in Blender (File > Import > glTF 2.0), Godot, Unity, etc.

Handles:
  * the custom "Version 90.0.0.4" header (Triglow's tag for the 20.0.0.4 layout),
    plus 10.1 / 10.2 / 20.0.0.4 files
  * node hierarchy with transforms (Gamebryo Z-up -> glTF Y-up)
  * NiTriShape / NiTriStrips geometry: positions, normals, 2 UV sets, vertex colours
  * textures: external .nif (NiPixelData), .dds, .tga, .bmp — embedded as PNG
  * materials: base colour, emissive (x texture), alpha blend / alpha test,
    double-sided, lightmap (detail/dark slot) baked into vertex colours and
    exported as occlusionTexture
  * skinning (NiSkinInstance/NiSkinData) -> glTF skin with the full skeleton
  * several body parts merged onto ONE skeleton (pass several .nif files)
  * NiLODNode: keeps only the most detailed level (or all, with --all-lods)
  * hidden helper meshes (3ds Max "Bone" / "Biped Object") are skipped
  * animations from .kf files (NiControllerSequence) -> glTF animations named
    after the .kf file, including B-spline compressed interpolators (30 fps)

Not converted here: particle systems (see effect2json.py), billboards (exported
as normal nodes), texture effects, morph targets, cameras, lights.

Usage:
  nif2gltf.py part1.nif [part2.nif ...] -o model.glb [--kf anim.kf ...] [--scale 0.04] [--root GAME_DIR]

Scale: 1 game unit = 4 cm (characters ~43 units = 1.72 m; one map grid cell of
25 units = 1 m). Default --scale 0.04 gives real-world metres.
"""
import argparse
import io
import json
import math
import os
import struct
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from nifload import NifFormat, load_nif   # noqa: E402
from textures import decode_pixel_data, has_alpha   # noqa: E402

FPS = 30.0
EMISSIVE_STRENGTH = 0.45
SKIP_TYPES = ("NiTextureEffect", "NiCamera", "NiLight", "NiParticleSystem",
              "NiMeshParticleSystem", "NiPSysData", "NiParticles")


# =============================================================================
# File lookup (the game was made on Windows: names are case-insensitive)
# =============================================================================
class FileIndex:
    def __init__(self, root):
        self.root = root
        self.by_name = {}
        if root:
            for r, _, files in os.walk(root):
                for f in files:
                    self.by_name.setdefault(f.lower(), os.path.join(r, f))

    def find(self, name, near=None):
        if not name:
            return None
        base = name.replace("\\", "/").split("/")[-1].lower()
        if near and os.path.isdir(near):
            for f in os.listdir(near):
                if f.lower() == base:
                    return os.path.join(near, f)
        hit = self.by_name.get(base)
        if hit:
            return hit
        stem = os.path.splitext(base)[0]   # same name, other extension
        for ext in (".nif", ".dds", ".tga", ".bmp", ".png"):
            hit = self.by_name.get(stem + ext)
            if hit:
                return hit
        if "#" in base:
            # o exportador do Max gravou "Item_Sword1_Lv08#22111108.bmp": o arquivo é o que vem depois do #
            return self.find(base.split("#")[-1], near)
        return None


# =============================================================================
# Math helpers
# =============================================================================
def m44(pyffi_matrix):
    """PyFFI Matrix44 (row-vector convention) -> numpy column-vector matrix."""
    return np.array(pyffi_matrix.as_list(), dtype=np.float64).T


def decompose(m):
    t = m[:3, 3].copy()
    rs = m[:3, :3]
    s = np.linalg.norm(rs, axis=0)
    s[s == 0] = 1.0
    r = rs / s
    if np.linalg.det(r) < 0:            # mirrored: push the flip into scale
        s[0] = -s[0]
        r[:, 0] = -r[:, 0]
    return t, mat_to_quat(r), s


def mat_to_quat(r):
    u, _, vt = np.linalg.svd(r)          # orthonormalise (Gamebryo matrices drift)
    r = u @ vt
    tr = r[0, 0] + r[1, 1] + r[2, 2]
    if tr > 0:
        s = math.sqrt(tr + 1.0) * 2
        w, x, y, z = 0.25 * s, (r[2, 1] - r[1, 2]) / s, (r[0, 2] - r[2, 0]) / s, (r[1, 0] - r[0, 1]) / s
    elif r[0, 0] > r[1, 1] and r[0, 0] > r[2, 2]:
        s = math.sqrt(1.0 + r[0, 0] - r[1, 1] - r[2, 2]) * 2
        w, x, y, z = (r[2, 1] - r[1, 2]) / s, 0.25 * s, (r[0, 1] + r[1, 0]) / s, (r[0, 2] + r[2, 0]) / s
    elif r[1, 1] > r[2, 2]:
        s = math.sqrt(1.0 + r[1, 1] - r[0, 0] - r[2, 2]) * 2
        w, x, y, z = (r[0, 2] - r[2, 0]) / s, (r[0, 1] + r[1, 0]) / s, 0.25 * s, (r[1, 2] + r[2, 1]) / s
    else:
        s = math.sqrt(1.0 + r[2, 2] - r[0, 0] - r[1, 1]) * 2
        w, x, y, z = (r[1, 0] - r[0, 1]) / s, (r[0, 2] + r[2, 0]) / s, (r[1, 2] + r[2, 1]) / s, 0.25 * s
    q = np.array([x, y, z, w])
    return q / np.linalg.norm(q)


def quat_mul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return np.array([aw * bx + ax * bw + ay * bz - az * by,
                     aw * by - ax * bz + ay * bw + az * bx,
                     aw * bz + ax * by - ay * bx + az * bw,
                     aw * bw - ax * bx - ay * by - az * bz])


def slerp(a, b, t):
    d = float(np.dot(a, b))
    if d < 0:
        b, d = -b, -d
    if d > 0.9995:
        q = a + t * (b - a)
        return q / np.linalg.norm(q)
    th = math.acos(d)
    return (math.sin((1 - t) * th) * a + math.sin(t * th) * b) / math.sin(th)


def euler_quat(x, y, z):
    """Gamebryo XYZ euler keys: R = Rz * Ry * Rx  ->  quaternion."""
    def axis(ax, ang):
        q = np.zeros(4)
        q[ax] = math.sin(ang / 2)
        q[3] = math.cos(ang / 2)
        return q
    return quat_mul(quat_mul(axis(2, z), axis(1, y)), axis(0, x))


def bstr(x):
    return x.decode("cp949", "replace") if isinstance(x, bytes) else str(x)


# =============================================================================
# glTF builder
# =============================================================================
class Gltf:
    def __init__(self):
        self.j = {"asset": {"version": "2.0", "generator": "LaxeLore nif2gltf"},
                  "scene": 0, "scenes": [{"nodes": []}], "nodes": [], "meshes": [],
                  "materials": [], "textures": [], "images": [], "samplers": [],
                  "accessors": [], "bufferViews": [], "buffers": [], "skins": [],
                  "animations": []}
        self.bin = bytearray()

    def _view(self, data, target=None):
        while len(self.bin) % 4:
            self.bin.append(0)
        off = len(self.bin)
        self.bin += data
        v = {"buffer": 0, "byteOffset": off, "byteLength": len(data)}
        if target:
            v["target"] = target
        self.j["bufferViews"].append(v)
        return len(self.j["bufferViews"]) - 1

    def accessor(self, arr, kind, comp, target=None, minmax=False, normalized=False):
        arr = np.ascontiguousarray(arr)
        view = self._view(arr.tobytes(), target)
        a = {"bufferView": view, "componentType": comp, "count": int(arr.shape[0]), "type": kind}
        if normalized:
            a["normalized"] = True
        if minmax:
            a["min"] = [float(x) for x in np.atleast_1d(arr.min(axis=0))]
            a["max"] = [float(x) for x in np.atleast_1d(arr.max(axis=0))]
        self.j["accessors"].append(a)
        return len(self.j["accessors"]) - 1

    def image_png(self, pil_img, name):
        buf = io.BytesIO()
        pil_img.save(buf, "PNG")
        view = self._view(buf.getvalue())
        self.j["images"].append({"bufferView": view, "mimeType": "image/png", "name": name})
        return len(self.j["images"]) - 1

    def add(self, key, obj):
        self.j[key].append(obj)
        return len(self.j[key]) - 1

    def drop_nodes(self, root_idx):
        """Remove a node subtree and re-index everything that points at nodes."""
        nodes = self.j["nodes"]
        dead, stack = set(), [root_idx]
        while stack:
            i = stack.pop()
            dead.add(i)
            stack.extend(nodes[i].get("children", []))
        remap, new_nodes = {}, []
        for i, n in enumerate(nodes):
            if i not in dead:
                remap[i] = len(new_nodes)
                new_nodes.append(n)
        for n in new_nodes:
            if "children" in n:
                n["children"] = [remap[c] for c in n["children"] if c in remap]
                if not n["children"]:
                    del n["children"]
        for sc in self.j["scenes"]:
            sc["nodes"] = [remap[c] for c in sc["nodes"] if c in remap]
        for sk in self.j["skins"]:
            sk["joints"] = [remap.get(jn, 0) for jn in sk["joints"]]
        for a in self.j["animations"]:
            a["channels"] = [c for c in a["channels"] if c["target"]["node"] in remap]
            for c in a["channels"]:
                c["target"]["node"] = remap[c["target"]["node"]]
        self.j["nodes"] = new_nodes
        return remap

    def write_glb(self, path):
        j = {k: v for k, v in self.j.items() if v != []}
        while len(self.bin) % 4:
            self.bin.append(0)
        j["buffers"] = [{"byteLength": len(self.bin)}]
        js = json.dumps(j, separators=(",", ":")).encode()
        js += b" " * ((4 - len(js) % 4) % 4)
        total = 12 + 8 + len(js) + 8 + len(self.bin)
        with open(path, "wb") as f:
            f.write(struct.pack("<III", 0x46546C67, 2, total))
            f.write(struct.pack("<II", len(js), 0x4E4F534A) + js)
            f.write(struct.pack("<II", len(self.bin), 0x004E4942) + bytes(self.bin))


FLOAT, USHORT, UINT, UBYTE = 5126, 5123, 5125, 5121


# =============================================================================
# Converter
# =============================================================================
class Converter:
    def __init__(self, files: FileIndex, scale=0.04, all_lods=False, verbose=False):
        self.files = files
        self.scale = scale
        self.all_lods = all_lods
        self.verbose = verbose
        self.g = Gltf()
        self.node_of = {}         # id(nif block) -> gltf node index
        self.name_to_node = {}    # bone name -> gltf node index
        self.tex_cache = {}       # texture path -> (gltf texture index, has alpha)
        self.img_cache = {}
        self.pending_skins = []
        self.bake_lightmaps = True
        self.keep_hidden = False
        self.merging = False
        self.skeleton_names = set()
        self.all_blocks = []
        self.parent_of = {}
        self.warnings = []
        self.nif_dir = None

    # ---------------------------------------------------------------- textures
    def texture(self, src):
        if src is None:
            return None
        if src.use_external:
            fname = bstr(src.file_name)
            path = self.files.find(fname, near=self.nif_dir)
            key = path or fname
            if key in self.tex_cache:
                return self.tex_cache[key]
            if not path:
                self.warnings.append(f"texture not found: {fname}")
                self.tex_cache[key] = None
                return None
            img = self._load_image(path)
            name = os.path.splitext(os.path.basename(path))[0]
        else:
            key = id(src)
            if key in self.tex_cache:
                return self.tex_cache[key]
            img = decode_pixel_data(src.pixel_data) if src.pixel_data else None
            name = "internal"
        if img is None:
            self.tex_cache[key] = None
            return None
        if not self.g.j["samplers"]:
            self.g.add("samplers", {"magFilter": 9729, "minFilter": 9987, "wrapS": 10497, "wrapT": 10497})
        im = self.g.image_png(img, name)
        tex = self.g.add("textures", {"source": im, "sampler": 0, "name": name})
        self.tex_cache[key] = (tex, has_alpha(img))
        return self.tex_cache[key]

    def _load_image(self, path):
        from PIL import Image
        try:
            if path.lower().endswith(".nif"):
                d = load_nif(path)
                px = [b for b in d.blocks if isinstance(b, NifFormat.NiPixelData)]
                return decode_pixel_data(px[0]) if px else None
            return Image.open(path).convert("RGBA")
        except Exception as e:
            self.warnings.append(f"texture decode failed {os.path.basename(path)}: {e}")
            return None

    def _lightmap_of(self, geom):
        tp = next((p for p in geom.properties if isinstance(p, NifFormat.NiTexturingProperty)), None)
        if tp is None:
            return None
        for slot in ("detail_texture", "dark_texture"):
            if getattr(tp, "has_" + slot, False):
                t = getattr(tp, slot)
                src = t.source
                if src is None or not src.use_external:
                    continue
                path = self.files.find(bstr(src.file_name), near=self.nif_dir)
                if not path:
                    continue
                if path not in self.img_cache:
                    self.img_cache[path] = self._load_image(path)
                if self.img_cache[path] is not None:
                    return self.img_cache[path], int(t.uv_set), src
        return None

    # ---------------------------------------------------------------- material
    def material(self, geom):
        props = {type(p).__name__: p for p in list(geom.properties) if p is not None}
        mat = {"name": "mat", "pbrMetallicRoughness": {"metallicFactor": 0.0, "roughnessFactor": 0.9}}
        color = [1.0, 1.0, 1.0, 1.0]
        mp = props.get("NiMaterialProperty")
        if mp is not None:
            mat["name"] = bstr(mp.name) or "mat"
            color = [float(mp.diffuse_color.r), float(mp.diffuse_color.g), float(mp.diffuse_color.b), float(mp.alpha)]
            if max(color[:3]) < 0.05:     # artists often leave diffuse black
                color[:3] = [1.0, 1.0, 1.0]
            em = mp.emissive_color
            if max(em.r, em.g, em.b) > 0.01:
                # Gamebryo clamps (ambient + diffuse + emissive) * texture; modern
                # engines ADD emission on top of lighting, so it is scaled down.
                k = EMISSIVE_STRENGTH
                mat["emissiveFactor"] = [float(em.r) * k, float(em.g) * k, float(em.b) * k]
        mat["pbrMetallicRoughness"]["baseColorFactor"] = [min(1.0, max(0.0, c)) for c in color]
        tex_alpha = False
        tp = props.get("NiTexturingProperty")
        if tp is not None and tp.has_base_texture:
            t = self.texture(tp.base_texture.source)
            if t:
                mat["pbrMetallicRoughness"]["baseColorTexture"] = {"index": t[0]}
                tex_alpha = t[1]
                if "emissiveFactor" in mat:      # emissive multiplies the texture
                    mat["emissiveTexture"] = {"index": t[0]}
        lm = self._lightmap_of(geom)
        if lm is not None:
            t = self.texture(lm[2])
            if t:
                mat["occlusionTexture"] = {"index": t[0], "texCoord": lm[1]}
        ap = props.get("NiAlphaProperty")
        if ap is not None:
            flags = int(ap.flags)
            if flags & 0x200:            # alpha test
                mat["alphaMode"] = "MASK"
                mat["alphaCutoff"] = round(int(ap.threshold) / 255.0, 3)
            elif flags & 0x1:            # alpha blend
                mat["alphaMode"] = "BLEND"
        elif color[3] < 0.999:
            mat["alphaMode"] = "BLEND"
        sp = props.get("NiStencilProperty")
        if sp is not None:
            dm = int(getattr(sp, "draw_mode", 0) or 0)
            if dm == 3 or ((int(getattr(sp, "flags", 0)) >> 10) & 3) == 3:
                mat["doubleSided"] = True
        if mat.get("alphaMode") in ("MASK", "BLEND"):
            mat.setdefault("doubleSided", True)
        if tex_alpha and "alphaMode" not in mat:
            mat["alphaMode"] = "MASK"
            mat["alphaCutoff"] = 0.5
        return self.g.add("materials", mat)

    # ---------------------------------------------------------------- geometry
    @staticmethod
    def triangles(data):
        if isinstance(data, NifFormat.NiTriStripsData):
            tris = []
            for strip in data.points:
                s = list(strip)
                for i in range(len(s) - 2):
                    a, b, c = s[i], s[i + 1], s[i + 2]
                    if a == b or b == c or a == c:
                        continue
                    tris.append((a, b, c) if i % 2 == 0 else (a, c, b))
            return np.array(tris, dtype=np.uint32).reshape(-1, 3)
        return np.array([(t.v_1, t.v_2, t.v_3) for t in data.triangles], dtype=np.uint32).reshape(-1, 3)

    def mesh(self, geom):
        data = geom.data
        n = int(data.num_vertices)
        if n == 0:
            return None
        tris = self.triangles(data)
        if len(tris) == 0:
            return None
        attrs = {}
        pos = np.array([[v.x, v.y, v.z] for v in data.vertices], dtype=np.float32)
        attrs["POSITION"] = self.g.accessor(pos, "VEC3", FLOAT, 34962, minmax=True)
        if data.has_normals:
            nrm = np.array([[v.x, v.y, v.z] for v in data.normals], dtype=np.float32)
            ln = np.linalg.norm(nrm, axis=1, keepdims=True)
            ln[ln == 0] = 1
            attrs["NORMAL"] = self.g.accessor(nrm / ln, "VEC3", FLOAT, 34962)
        uvsets = getattr(data, "uv_sets", None)
        nuv = int(getattr(data, "num_uv_sets", 0) or 0) & 0x3F
        uvs = []
        if uvsets is not None:
            for k in range(min(nuv, len(uvsets), 2)):
                if len(uvsets[k]) == n:
                    uvs.append(np.array([[t.u, t.v] for t in uvsets[k]], dtype=np.float32))
        for k, uv in enumerate(uvs):
            attrs[f"TEXCOORD_{k}"] = self.g.accessor(uv, "VEC2", FLOAT, 34962)
        col = None
        if getattr(data, "has_vertex_colors", False):
            col = np.array([[c.r, c.g, c.b, c.a] for c in data.vertex_colors], dtype=np.float32)
        lm = self._lightmap_of(geom)
        if lm is not None and self.bake_lightmaps:
            img, uvset = lm[0], lm[1]
            if uvset < len(uvs):
                a = np.asarray(img.convert("L"), dtype=np.float32) / 255.0
                h, w = a.shape
                u = np.clip((uvs[uvset][:, 0] % 1.0) * (w - 1), 0, w - 1).astype(int)
                v = np.clip((uvs[uvset][:, 1] % 1.0) * (h - 1), 0, h - 1).astype(int)
                light = np.clip(a[v, u] * 2.0, 0, 1)        # Gamebryo modulate-2X
                if col is None:
                    col = np.ones((n, 4), dtype=np.float32)
                col[:, :3] *= light[:, None]
        if col is not None:
            attrs["COLOR_0"] = self.g.accessor(np.clip(col, 0, 1), "VEC4", FLOAT, 34962)
        skin = None
        if geom.skin_instance is not None:
            joints, weights = self.skin_weights(geom, n)
            if joints is not None:
                attrs["JOINTS_0"] = self.g.accessor(joints, "VEC4", USHORT, 34962)
                attrs["WEIGHTS_0"] = self.g.accessor(weights, "VEC4", FLOAT, 34962)
                skin = True
        idx = self.g.accessor(tris.reshape(-1).astype(np.uint32), "SCALAR", UINT, 34963)
        prim = {"attributes": attrs, "indices": idx, "material": self.material(geom)}
        return self.g.add("meshes", {"name": bstr(geom.name), "primitives": [prim]}), skin

    def skin_weights(self, geom, n):
        si = geom.skin_instance
        sd = si.data
        w = np.zeros((n, int(si.num_bones)), dtype=np.float32)
        if sd is not None and sd.has_vertex_weights:
            for bi, bd in enumerate(sd.bone_list):
                for vw in bd.vertex_weights:
                    if vw.index < n:
                        w[vw.index, bi] += vw.weight
        elif si.skin_partition is not None:
            for part in si.skin_partition.skin_partition_blocks:
                vmap = list(part.vertex_map)
                bones = list(part.bones)
                for k, v in enumerate(vmap):
                    for j in range(int(part.num_weights_per_vertex)):
                        bw = float(part.vertex_weights[k][j])
                        if bw > 0:
                            w[v, bones[int(part.bone_indices[k][j])]] += bw
        else:
            return None, None
        top = np.argsort(-w, axis=1)[:, :4]
        if top.shape[1] < 4:
            top = np.pad(top, ((0, 0), (0, 4 - top.shape[1])))
        tw = np.take_along_axis(np.pad(w, ((0, 0), (0, max(0, 4 - w.shape[1])))), top, axis=1)
        s = tw.sum(axis=1, keepdims=True)
        tw = np.where(s > 0, tw / np.where(s == 0, 1, s), np.array([1, 0, 0, 0], dtype=np.float32))
        top = np.where(tw > 0, top, 0)
        return top.astype(np.uint16), tw.astype(np.float32)

    # ---------------------------------------------------------------- nodes
    def visit(self, block, parent_index):
        tname = type(block).__name__
        if tname.startswith(SKIP_TYPES):
            return
        name = bstr(block.name)
        if (self.merging and not isinstance(block, NifFormat.NiGeometry)
                and name in self.skeleton_names and name in self.name_to_node):
            idx = self.name_to_node[name]          # same bone as an earlier part: share it
            self.node_of[id(block)] = idx
            for c in [c for c in (getattr(block, "children", None) or []) if c is not None]:
                self.visit(c, idx)
            return
        t, q, s = decompose(m44(block.get_transform()))
        node = {"name": name or tname}
        if np.abs(t).max() > 1e-7:
            node["translation"] = [float(x) for x in t]
        if abs(q[3] - 1) > 1e-7:
            node["rotation"] = [float(x) for x in q]
        if np.abs(s - 1).max() > 1e-6:
            node["scale"] = [float(x) for x in s]
        idx = self.g.add("nodes", node)
        self.node_of[id(block)] = idx
        if name:
            self.name_to_node.setdefault(name, idx)
        if parent_index is not None:
            self.g.j["nodes"][parent_index].setdefault("children", []).append(idx)

        if isinstance(block, NifFormat.NiGeometry) and (int(block.flags) & 1) and not self.keep_hidden:
            pass   # hidden helper geometry (Max "Bone"/"Biped Object" shapes)
        elif isinstance(block, NifFormat.NiGeometry):
            try:
                r = self.mesh(block)
            except Exception as e:
                self.warnings.append(f"mesh '{name}' failed: {e}")
                r = None
            if r:
                node["mesh"] = r[0]
                if r[1]:
                    self.pending_skins.append((idx, block, self.parent_of, self.all_blocks))

        children = [c for c in (getattr(block, "children", None) or []) if c is not None]
        if isinstance(block, NifFormat.NiLODNode) and children and not self.all_lods:
            def size(c):
                return sum(int(g.data.num_vertices) for g in self._geoms(c))
            children = [max(children, key=size)]
        for c in children:
            self.visit(c, idx)

    @staticmethod
    def _is_bone_like(b):
        """NiNode with only NiNode children (or none): part of the skeleton."""
        kids = [c for c in (b.children or []) if c is not None]
        return all(isinstance(c, NifFormat.NiNode) and not isinstance(c, NifFormat.NiLODNode) for c in kids) and b.name != b""

    def _geoms(self, block):
        if isinstance(block, NifFormat.NiGeometry) and block.data is not None:
            yield block
        for c in getattr(block, "children", None) or []:
            if c is not None:
                yield from self._geoms(c)

    # ---------------------------------------------------------------- skins
    @staticmethod
    def _world_row(block, parent_of):
        """World matrix of a NIF block (row-vector convention), within its NIF."""
        m = np.array(block.get_transform().as_list())
        p = parent_of.get(id(block))
        while p is not None:
            m = m @ np.array(p.get_transform().as_list())
            p = parent_of.get(id(p))
        return m

    def _skeleton_nodes(self, si, all_blocks):
        """All bones of the Biped (not only the ones this mesh uses), so every
        armature is complete and animations / attachments line up."""
        used = list(si.bones)
        root = None
        for b in all_blocks:
            if isinstance(b, NifFormat.NiNode) and (b.name or b"").lower() == b"bip01":
                root = b
                break
        if root is None:
            return used
        out, stack = [], [root]
        while stack:
            b = stack.pop()
            if isinstance(b, NifFormat.NiNode) and not isinstance(b, NifFormat.NiLODNode):
                out.append(b)
                stack.extend(c for c in (b.children or []) if c is not None)
        ids = {id(b) for b in used}
        return used + [b for b in out if id(b) not in ids]

    def _bind_worlds(self):
        """Bind-pose world matrix of every bone some mesh skins to, from the skin
        data itself (unused bones sit in different rest poses in each part)."""
        out = {}
        for _, geom, parent_of, _ in self.pending_skins:
            si, sd = geom.skin_instance, geom.skin_instance.data
            S = np.array(sd.get_transform().as_list())
            for i, bone in enumerate(si.bones):
                B = np.array(sd.bone_list[i].get_transform().as_list())
                out.setdefault(bone.name, np.linalg.inv(S @ B))
        return out

    def finish_skins(self):
        bind_world = self._bind_worlds()
        for node_idx, geom, parent_of, all_blocks in self.pending_skins:
            si = geom.skin_instance
            sd = si.data
            joints, ibms = [], []
            geom_world = self._world_row(geom, parent_of)
            # Gamebryo deforms in skeleton-root space: v*B*J*inv(R)*S*G.
            # B alone is a valid inverse-bind matrix when inv(R)*S*G == I.
            R = self._world_row(si.skeleton_root, parent_of) if si.skeleton_root is not None else np.eye(4)
            SG = np.linalg.inv(R) @ np.array(sd.get_transform().as_list()) @ geom_world
            if np.abs(SG[:3, :3] - np.eye(3)).max() > 1e-3 or np.abs(SG[3, :3]).max() > 0.5:
                self.warnings.append(f"skin transform is not inverse of geometry transform "
                                     f"on '{bstr(geom.name)}': skinning may be off")
            for i, bone in enumerate(self._skeleton_nodes(si, all_blocks)):
                j = self.node_of.get(id(bone))
                if j is None:
                    self.warnings.append(f"bone not exported: {bstr(bone.name)}")
                    continue
                joints.append(j)
                if i < int(si.num_bones):
                    ibm_row = np.array(sd.bone_list[i].get_transform().as_list())
                else:
                    bw = bind_world.get(bone.name)
                    if bw is None:
                        bw = self._world_row(bone, parent_of)
                    ibm_row = geom_world @ np.linalg.inv(bw)
                ibms.append(ibm_row.astype(np.float32).reshape(-1))   # column-major of column-vector matrix
            acc = self.g.accessor(np.array(ibms, dtype=np.float32), "MAT4", FLOAT)
            skin = self.g.add("skins", {"joints": joints, "inverseBindMatrices": acc,
                                        "name": self.g.j["nodes"][node_idx]["name"]})
            self.g.j["nodes"][node_idx]["skin"] = skin
        self.pending_skins = []

    # ---------------------------------------------------------------- animation
    def add_kf(self, kf_path):
        d = load_nif(kf_path)
        seqs = [b for b in d.blocks if isinstance(b, NifFormat.NiControllerSequence)]
        for seq in seqs:
            self.add_sequence(seq, os.path.splitext(os.path.basename(kf_path))[0])

    @staticmethod
    def _cb_target(seq, cb):
        name = bstr(getattr(cb, "node_name", b"") or b"")
        if not name and getattr(seq, "string_palette", None) is not None:
            pal = seq.string_palette.palette.palette
            off = int(getattr(cb, "node_name_offset", -1))
            if 0 <= off < len(pal):
                raw = bytes(pal[off:])
                name = raw.split(b"\0")[0].decode("cp949", "replace")
        if not name and getattr(cb, "target_name", None):
            name = bstr(cb.target_name)
        return name

    def add_sequence(self, seq, fallback_name):
        start, stop = float(seq.start_time), float(seq.stop_time)
        if stop <= start:
            return
        times = np.arange(start, stop + 1e-6, 1.0 / FPS, dtype=np.float32)
        if times[-1] < stop - 1e-4:
            times = np.append(times, np.float32(stop))
        samplers, channels = [], []
        t_acc = self.g.accessor((times - start).astype(np.float32), "SCALAR", FLOAT, minmax=True)
        accum = bstr(getattr(seq, "accum_root_name", b"") or b"")
        for cb in seq.controlled_blocks:
            interp = cb.interpolator
            if interp is None:
                continue
            target = self.name_to_node.get(self._cb_target(seq, cb))
            if target is None:
                continue
            try:
                tr = self.sample_transform(interp, times)
            except Exception as e:
                self.warnings.append(f"anim {fallback_name}: {type(interp).__name__}: {e}")
                continue
            if tr is None:
                continue
            node_name = self.g.j["nodes"][target]["name"]
            if node_name == (accum or "Bip01") and tr[0] is not None and np.ptp(tr[0], axis=0).max() < 1e-4:
                tr = (None, tr[1], tr[2])   # accumulation root: constant translation sinks the actor
            for path, arr, kind in (("translation", tr[0], "VEC3"), ("rotation", tr[1], "VEC4"), ("scale", tr[2], "VEC3")):
                if arr is None:
                    continue
                out = self.g.accessor(arr.astype(np.float32), kind, FLOAT)
                si = len(samplers)
                samplers.append({"input": t_acc, "output": out, "interpolation": "LINEAR"})
                channels.append({"sampler": si, "target": {"node": target, "path": path}})
        if channels:
            seq_name = bstr(seq.name)
            self.g.add("animations", {"name": fallback_name or seq_name, "samplers": samplers,
                                      "channels": channels, "extras": {"sequence": seq_name,
                                      "loop": int(getattr(seq, "cycle_type", 0)) == 0}})

    def sample_transform(self, interp, times):
        n = len(times)
        if isinstance(interp, NifFormat.NiBSplineCompTransformInterpolator):
            return self.sample_bspline(interp, times)
        if not isinstance(interp, NifFormat.NiTransformInterpolator):
            return None
        tb = getattr(interp, "transform", interp)   # PyFFI flattens it for 20.x
        base_t = np.array([tb.translation.x, tb.translation.y, tb.translation.z])
        base_q = np.array([tb.rotation.x, tb.rotation.y, tb.rotation.z, tb.rotation.w])
        base_s = float(tb.scale)
        data = interp.data
        T = np.tile(base_t, (n, 1)) if abs(base_t).max() < 3e38 else None
        R = np.tile(base_q, (n, 1)) if abs(base_q).max() < 3e38 else None
        S = np.full((n, 3), base_s) if abs(base_s) < 3e38 else None
        if data is not None:
            tk = data.translations
            if tk.num_keys:
                kt = np.array([k.time for k in tk.keys])
                kv = np.array([[k.value.x, k.value.y, k.value.z] for k in tk.keys])
                T = np.stack([np.interp(times, kt, kv[:, i]) for i in range(3)], axis=1)
            if int(data.num_rotation_keys):
                if int(data.rotation_type) == 4:   # XYZ euler
                    curves = []
                    for axis in data.xyz_rotations:
                        if axis.num_keys:
                            kt = np.array([k.time for k in axis.keys])
                            kv = np.array([float(k.value) for k in axis.keys])
                            curves.append(np.interp(times, kt, kv))
                        else:
                            curves.append(np.zeros(n))
                    R = np.array([euler_quat(curves[0][i], curves[1][i], curves[2][i]) for i in range(n)])
                else:
                    kt = np.array([k.time for k in data.quaternion_keys])
                    kq = np.array([[k.value.x, k.value.y, k.value.z, k.value.w] for k in data.quaternion_keys])
                    R = np.array([self._slerp_at(kt, kq, t) for t in times])
            sk = data.scales
            if sk.num_keys:
                kt = np.array([k.time for k in sk.keys])
                kv = np.array([float(k.value) for k in sk.keys])
                S = np.repeat(np.interp(times, kt, kv)[:, None], 3, axis=1)
        if R is not None:
            R = self._fix_quats(R)
        return T, R, S

    @staticmethod
    def _slerp_at(kt, kq, t):
        if t <= kt[0]:
            return kq[0]
        if t >= kt[-1]:
            return kq[-1]
        i = int(np.searchsorted(kt, t)) - 1
        u = (t - kt[i]) / (kt[i + 1] - kt[i]) if kt[i + 1] > kt[i] else 0
        return slerp(kq[i], kq[i + 1], u)

    @staticmethod
    def _fix_quats(R):
        R = np.array(R, dtype=np.float64)
        R /= np.linalg.norm(R, axis=1, keepdims=True)
        for i in range(1, len(R)):                 # keep hemisphere continuity
            if np.dot(R[i], R[i - 1]) < 0:
                R[i] = -R[i]
        return R

    # B-spline compressed (NiBSplineCompTransformInterpolator) ----------------
    def sample_bspline(self, ip, times):
        sd, bd = ip.spline_data, ip.basis_data
        n = len(times)
        t = getattr(ip, "transform", ip)
        if sd is None or bd is None:      # static channel: only the base pose
            T = np.tile([t.translation.x, t.translation.y, t.translation.z], (n, 1)) if abs(t.translation.x) < 3e38 else None
            R = np.tile([t.rotation.x, t.rotation.y, t.rotation.z, t.rotation.w], (n, 1)) if abs(t.rotation.w) < 3e38 else None
            S = np.full((n, 3), float(t.scale)) if abs(t.scale) < 3e38 else None
            return T, R, S
        ncp = int(bd.num_control_points)
        start, stop = float(ip.start_time), float(ip.stop_time)
        shorts = np.array(list(sd.short_control_points), dtype=np.float64) / 32767.0

        def channel(offset, mult, bias, dim):
            off = int(offset)
            if off == 0xFFFF or off < 0:
                return None
            cps = shorts[off:off + ncp * dim].reshape(ncp, dim) * float(mult) + float(bias)
            u = np.clip((times - start) / max(stop - start, 1e-9), 0, 1)
            return np.array([self._bspline_eval(cps, ncp, x) for x in u])

        T = channel(ip.translation_offset, ip.translation_multiplier, ip.translation_bias, 3)
        R = channel(ip.rotation_offset, ip.rotation_multiplier, ip.rotation_bias, 4)
        S = channel(ip.scale_offset, ip.scale_multiplier, ip.scale_bias, 1)
        if T is None and abs(t.translation.x) < 3e38:
            T = np.tile([t.translation.x, t.translation.y, t.translation.z], (n, 1))
        if R is not None:
            R = R[:, [1, 2, 3, 0]]          # stored w,x,y,z -> glTF x,y,z,w
        elif abs(t.rotation.w) < 3e38:
            R = np.tile([t.rotation.x, t.rotation.y, t.rotation.z, t.rotation.w], (n, 1))
        if S is not None:
            S = np.repeat(S, 3, axis=1)
        elif abs(t.scale) < 3e38:
            S = np.full((n, 3), float(t.scale))
        if R is not None:
            R = self._fix_quats(R)
        return T, R, S

    @staticmethod
    def _bspline_eval(cps, ncp, u, degree=3):
        n = ncp - 1                       # open uniform (clamped) B-spline
        m = n + degree + 1
        knots = np.concatenate([np.zeros(degree), np.linspace(0, 1, m - 2 * degree + 1), np.ones(degree)])
        if u >= 1.0:
            return cps[-1]
        k = int(np.searchsorted(knots, u, side="right") - 1)
        k = min(max(k, degree), n)
        d = [cps[j + k - degree].copy() for j in range(degree + 1)]
        for r in range(1, degree + 1):
            for j in range(degree, r - 1, -1):
                i = j + k - degree
                den = knots[i + degree - r + 1] - knots[i]
                a = 0.0 if den == 0 else (u - knots[i]) / den
                d[j] = (1 - a) * d[j - 1] + a * d[j]
        return d[degree]

    # ---------------------------------------------------------------- driver
    def load_part(self, nif_path):
        self.nif_dir = os.path.dirname(os.path.abspath(nif_path))
        data = load_nif(nif_path)
        self.all_blocks = list(data.blocks)
        self.parent_of = {}
        for b in self.all_blocks:
            for c in getattr(b, "children", None) or []:
                if c is not None:
                    self.parent_of[id(c)] = b
        return data

    def convert(self, nif_paths, kf_paths=(), name=None):
        """Convert one .nif, or several body parts merged onto ONE skeleton."""
        if isinstance(nif_paths, str):
            nif_paths = [nif_paths]
        h = math.sqrt(0.5)      # Gamebryo Z-up -> glTF Y-up, plus unit scale
        root = self.g.add("nodes", {"name": name or os.path.splitext(os.path.basename(nif_paths[0]))[0],
                                    "rotation": [-h, 0.0, 0.0, h], "scale": [self.scale] * 3})
        self.g.j["scenes"][0]["nodes"].append(root)
        self.merging = False
        self.skeleton_names = set()
        for k, nif_path in enumerate(nif_paths):
            data = self.load_part(nif_path)
            if k == 0:
                for b in self.all_blocks:
                    if isinstance(b, NifFormat.NiNode) and not isinstance(b, NifFormat.NiLODNode):
                        nm = bstr(b.name)
                        if nm.lower().startswith("bip01") or nm == "Scene Root" or self._is_bone_like(b):
                            self.skeleton_names.add(nm)
            self.merging = k > 0
            for r in data.roots:
                if isinstance(r, NifFormat.NiAVObject):
                    self.visit(r, root)
        self.finish_skins()
        for kf in kf_paths:
            try:
                self.add_kf(kf)
            except Exception as e:
                self.warnings.append(f"kf {os.path.basename(kf)} failed: {e}")
        return self.g


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("nif", nargs="+", help="one model, or several body parts to merge on one skeleton")
    ap.add_argument("-o", "--out")
    ap.add_argument("--name", help="name of the root node")
    ap.add_argument("--kf", nargs="*", default=[], help=".kf animation files to bake in")
    ap.add_argument("--scale", type=float, default=0.04, help="game units -> metres (default 0.04)")
    ap.add_argument("--root", help="game folder, used to find textures anywhere in it")
    ap.add_argument("--all-lods", action="store_true")
    a = ap.parse_args()
    files = FileIndex(a.root)
    c = Converter(files, scale=a.scale, all_lods=a.all_lods)
    g = c.convert(a.nif, a.kf, name=a.name)
    out = a.out or os.path.splitext(a.nif[0])[0] + ".glb"
    g.write_glb(out)
    print(f"{out}: {len(g.j['nodes'])} nodes, {len(g.j['meshes'])} meshes, "
          f"{len(g.j['images'])} textures, {len(g.j['skins'])} skins, {len(g.j['animations'])} animations")
    for w in sorted(set(c.warnings)):
        print("  warning:", w)


if __name__ == "__main__":
    main()
