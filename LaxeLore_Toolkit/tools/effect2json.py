#!/usr/bin/env python3
"""
effect2json — converts a LaxeLore / PT2 effect .nif (resource/Object/effect/4xxxxxxx.nif)
into something a modern engine can play:

  <out>/<id>.glb          static parts: node hierarchy (every node gets a unique
                          name "n<k>"), meshes with their textures, hidden
                          mesh-particle templates under "_templates"
  <out>/<id>.json         everything Gamebryo animated at runtime:
      tracks[]            per node: transform (T/R/S sampled at 30 fps), alpha,
                          material colour, UV scroll/rotate/scale, texture flipbook
      materials{}         per mesh node: blend mode (add/mix), base colour/alpha,
                          lighting mode, textures for flipbooks
      billboards{}        per node: Gamebryo billboard mode
      particles[]         NiParticleSystem / NiMeshParticleSystem: emitter shape
                          and parameters, birth-rate and active curves, colour
                          ramp, grow/fade, gravity, rotation, texture, blend
      duration            length of the effect in seconds
  <out>/tex/<name>.png    textures used by particles and flipbooks

The Godot side (scripts/effect_player.gd) rebuilds the effect from these files.

Gamebryo notes (reverse-engineered, see FORMATS.md "Efeitos"):
  * controller time = t * frequency + phase, then cycle type (flags >> 1) & 3:
    0 loop, 1 reverse, 2 clamp; flags & 8 = active
  * NiAlphaProperty flags: bit0 blend, src = (f >> 1) & 15, dst = (f >> 5) & 15
    (6 = SRC_ALPHA, 0 = ONE  -> additive; 7 = INV_SRC_ALPHA -> normal mix)
  * NiMaterialColorController.target_color: 0 ambient, 1 diffuse, 2 specular, 3 emissive
  * NiTextureTransformController.operation: 0 translate U, 1 translate V,
    2 rotate, 3 scale U, 4 scale V
  * particle colour keys use the particle's normalised age (0..1)
  * NiBillboardNode.billboard_mode: 0 always face camera, 1 rotate about up,
    2 rigid face camera, 3 always face centre, 4 rigid face centre

Usage:
  effect2json.py GAME_RESOURCE_DIR OUT_DIR id [id ...]
"""
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from nif2gltf import Converter, FileIndex, NifFormat, bstr, load_nif   # noqa: E402

FPS = 30.0


# ----------------------------------------------------------------------------- key helpers
def key_list(keygroup, kind):
    """KeyGroup -> [(t, value)] with value float / [x,y,z] / [r,g,b,a]."""
    out = []
    if keygroup is None:
        return out
    for k in keygroup.keys:
        v = k.value
        if kind == "float":
            val = float(v)
        elif kind == "vec3":
            val = [float(v.x), float(v.y), float(v.z)]
        elif kind == "color":
            val = [float(v.r), float(v.g), float(v.b), float(v.a)]
        else:
            val = int(v)
        out.append((float(k.time), val))
    return out


def interp_keys(keys, t):
    if not keys:
        return None
    if t <= keys[0][0]:
        return keys[0][1]
    if t >= keys[-1][0]:
        return keys[-1][1]
    for i in range(len(keys) - 1):
        t0, v0 = keys[i]
        t1, v1 = keys[i + 1]
        if t0 <= t <= t1:
            u = (t - t0) / (t1 - t0) if t1 > t0 else 0.0
            if isinstance(v0, list):
                return [a + (b - a) * u for a, b in zip(v0, v1)]
            return v0 + (v1 - v0) * u
    return keys[-1][1]


def sample(keys, t0, t1):
    """Sample keys at 30 fps over [t0, t1]; returns times (relative to t0) and values."""
    if t1 <= t0:
        t1 = t0 + 1.0 / FPS
    n = max(2, int(math.ceil((t1 - t0) * FPS)) + 1)
    ts = np.linspace(t0, t1, n)
    return [round(float(x - t0), 4) for x in ts], [interp_keys(keys, float(x)) for x in ts]


def ctrl_list(obj):
    c = getattr(obj, "controller", None)
    while c is not None:
        yield c
        c = c.next_controller


def timing(c):
    return {"start": float(c.start_time), "stop": float(c.stop_time), "freq": float(c.frequency),
            "phase": float(c.phase), "cycle": (int(c.flags) >> 1) & 3}


def float_keys(interp):
    if interp is None:
        return []
    data = getattr(interp, "data", None)
    if data is not None and getattr(data, "data", None) is not None:
        ks = key_list(data.data, "float")
        if ks:
            return ks
    v = getattr(interp, "float_value", None)
    if v is not None and abs(v) < 3e38:
        return [(0.0, float(v))]
    return []


def blend_of(alpha_prop):
    if alpha_prop is None:
        return "opaque"
    f = int(alpha_prop.flags)
    if f & 0x200 and not f & 1:
        return "clip"
    if not f & 1:
        return "opaque"
    dst = (f >> 5) & 15
    return "add" if dst == 0 else "mix"


# ----------------------------------------------------------------------------- converter
class EffectConverter(Converter):
    def __init__(self, files, out_dir, scale=0.04):
        super().__init__(files, scale=scale)
        self.out_dir = out_dir
        self.counter = 0
        self.names = {}          # id(block) -> unique node name
        self.info = {"tracks": [], "materials": {}, "billboards": {}, "particles": [], "duration": 0.0,
                     "node_names": {}}
        self.tex_out = os.path.join(out_dir, "tex")
        os.makedirs(self.tex_out, exist_ok=True)
        self.saved_tex = {}

    # unique names for everything ------------------------------------------------
    def uname(self, block):
        if id(block) not in self.names:
            self.names[id(block)] = f"n{self.counter}"
            self.counter += 1
            self.info["node_names"][self.names[id(block)]] = bstr(block.name)
        return self.names[id(block)]

    def save_texture(self, src):
        """NiSourceTexture -> tex/<name>.png, returns file name or None."""
        if src is None:
            return None
        if src.use_external:
            fname = bstr(src.file_name)
            path = self.files.find(fname, near=self.nif_dir)
            if not path:
                return None
            key = os.path.splitext(os.path.basename(path))[0]
            if key not in self.saved_tex:
                img = self._load_image(path)
                if img is None:
                    return None
                img.save(os.path.join(self.tex_out, key + ".png"))
                self.saved_tex[key] = True
            return key + ".png"
        return None

    def note_time(self, c):
        self.info["duration"] = max(self.info["duration"], float(c.stop_time) / max(float(c.frequency), 1e-6))

    # nodes -----------------------------------------------------------------------
    def visit(self, block, parent_index):
        tname = type(block).__name__
        if tname.startswith(("NiTextureEffect", "NiCamera", "NiLight")):
            return
        name = self.uname(block)
        from nif2gltf import decompose, m44
        t, q, s = decompose(m44(block.get_transform()))
        node = {"name": name, "translation": [float(x) for x in t],
                "rotation": [float(x) for x in q], "scale": [float(x) for x in s]}
        idx = self.g.add("nodes", node)
        self.node_of[id(block)] = idx
        if parent_index is not None:
            self.g.j["nodes"][parent_index].setdefault("children", []).append(idx)
        if isinstance(block, NifFormat.NiBillboardNode):
            self.info["billboards"][name] = int(getattr(block, "billboard_mode", 0))
        self.node_tracks(block, name)
        if isinstance(block, NifFormat.NiParticleSystem):
            self.particle_system(block, name)
            return
        if isinstance(block, NifFormat.NiGeometry):
            hidden = int(block.flags) & 1
            if not hidden:
                r = None
                try:
                    r = self.mesh(block)
                except Exception as e:
                    self.warnings.append(f"mesh {bstr(block.name)}: {e}")
                if r:
                    node["mesh"] = r[0]
                    self.material_info(block, name)
            node.setdefault("extras", {})["hidden"] = bool(hidden)
        for c in [c for c in (getattr(block, "children", None) or []) if c is not None]:
            self.visit(c, idx)

    def node_tracks(self, block, name):
        for c in ctrl_list(block):
            self.note_time(c)
            if isinstance(c, NifFormat.NiTransformController) and c.interpolator is not None:
                tm = timing(c)
                t0, t1 = tm["start"], tm["stop"]
                if t1 <= t0:
                    t1 = t0
                n = max(2, int(math.ceil((t1 - t0) * FPS)) + 1)
                times = np.linspace(t0, max(t1, t0 + 1e-3), n).astype(np.float32)
                try:
                    tr = self.sample_transform(c.interpolator, times)
                except Exception as e:
                    self.warnings.append(f"transform {bstr(block.name)}: {e}")
                    tr = None
                if tr is None:
                    continue
                trk = {"node": name, "type": "transform", **tm,
                       "times": [round(float(x - t0), 4) for x in times]}
                if tr[0] is not None:
                    trk["T"] = np.round(tr[0], 4).tolist()
                if tr[1] is not None:
                    trk["R"] = np.round(tr[1], 5).tolist()
                if tr[2] is not None:
                    trk["S"] = np.round(tr[2][:, 0], 4).tolist()
                self.info["tracks"].append(trk)

    def material_info(self, geom, name):
        props = {type(p).__name__: p for p in geom.properties if p is not None}
        mp = props.get("NiMaterialProperty")
        ap = props.get("NiAlphaProperty")
        vp = props.get("NiVertexColorProperty")
        tp = props.get("NiTexturingProperty")
        sp = props.get("NiStencilProperty")
        m = {"blend": blend_of(ap), "lighting": int(vp.lighting_mode) if vp is not None else 1,
             "vertex_mode": int(vp.vertex_mode) if vp is not None else 2,
             "zwrite": True, "double_sided": False}
        zp = props.get("NiZBufferProperty")
        if zp is not None:
            m["zwrite"] = bool(int(zp.flags) & 2)
            m["ztest"] = bool(int(zp.flags) & 1)
        if sp is not None:
            dm = int(getattr(sp, "draw_mode", 0) or 0)
            m["double_sided"] = dm == 3 or ((int(getattr(sp, "flags", 0)) >> 10) & 3) == 3
        if mp is not None:
            m["diffuse"] = [float(mp.diffuse_color.r), float(mp.diffuse_color.g), float(mp.diffuse_color.b)]
            m["emissive"] = [float(mp.emissive_color.r), float(mp.emissive_color.g), float(mp.emissive_color.b)]
            m["ambient"] = [float(mp.ambient_color.r), float(mp.ambient_color.g), float(mp.ambient_color.b)]
            m["alpha"] = float(mp.alpha)
            for c in ctrl_list(mp):
                self.note_time(c)
                tm = timing(c)
                if isinstance(c, NifFormat.NiAlphaController):
                    ks = float_keys(c.interpolator)
                    if ks:
                        times, vals = sample(ks, tm["start"], tm["stop"])
                        self.info["tracks"].append({"node": name, "type": "alpha", **tm, "times": times, "values": vals})
                elif isinstance(c, NifFormat.NiMaterialColorController):
                    ip = c.interpolator
                    ks = []
                    if ip is not None and getattr(ip, "data", None) is not None:
                        ks = key_list(ip.data.data, "vec3")
                    if ks:
                        times, vals = sample(ks, tm["start"], tm["stop"])
                        tgt = {0: "ambient", 1: "diffuse", 2: "specular", 3: "emissive"}.get(int(getattr(c, "target_color", 1)), "diffuse")
                        self.info["tracks"].append({"node": name, "type": "color", "target": tgt, **tm,
                                                    "times": times, "values": vals})
        if tp is not None:
            for c in ctrl_list(tp):
                self.note_time(c)
                tm = timing(c)
                if isinstance(c, NifFormat.NiTextureTransformController):
                    ks = float_keys(c.interpolator)
                    if ks:
                        times, vals = sample(ks, tm["start"], tm["stop"])
                        op = {0: "u", 1: "v", 2: "rotate", 3: "scale_u", 4: "scale_v"}.get(int(c.operation), "u")
                        self.info["tracks"].append({"node": name, "type": "uv", "op": op, **tm,
                                                    "times": times, "values": vals})
                elif isinstance(c, NifFormat.NiFlipController):
                    texs = [self.save_texture(s) for s in c.sources]
                    ks = float_keys(c.interpolator)
                    entry = {"node": name, "type": "flip", **tm, "textures": texs}
                    if ks:
                        entry["times"], entry["values"] = sample(ks, tm["start"], tm["stop"])
                    else:
                        entry["delta"] = float(getattr(c, "delta", 0) or 0)
                    self.info["tracks"].append(entry)
        self.info["materials"][name] = m

    # particles -------------------------------------------------------------------
    def particle_system(self, ps, name):
        props = {type(p).__name__: p for p in ps.properties if p is not None}
        tp = props.get("NiTexturingProperty")
        mp = props.get("NiMaterialProperty")
        vp = props.get("NiVertexColorProperty")
        p = {"node": name, "world_space": bool(getattr(ps, "world_space", True)),
             "blend": blend_of(props.get("NiAlphaProperty")),
             "texture": self.save_texture(tp.base_texture.source) if tp is not None and tp.has_base_texture else None,
             "emissive": [float(mp.emissive_color.r), float(mp.emissive_color.g), float(mp.emissive_color.b)] if mp else [1, 1, 1],
             "material_alpha": float(mp.alpha) if mp else 1.0,
             "lighting": int(vp.lighting_mode) if vp is not None else 0,
             "mesh_particles": isinstance(ps, NifFormat.NiMeshParticleSystem)}
        for m in ps.modifiers:
            if m is None or not getattr(m, "active", True):
                continue
            tn = type(m).__name__
            if tn in ("NiPSysBoxEmitter", "NiPSysSphereEmitter", "NiPSysCylinderEmitter", "NiPSysMeshEmitter"):
                e = {"type": tn[6:-7].lower(), "name": bstr(m.name),
                     "speed": float(m.speed), "speed_var": float(m.speed_variation),
                     "decl": float(m.declination), "decl_var": float(m.declination_variation),
                     "planar": float(m.planar_angle), "planar_var": float(m.planar_angle_variation),
                     "color": [float(m.initial_color.r), float(m.initial_color.g), float(m.initial_color.b), float(m.initial_color.a)],
                     "radius": float(m.initial_radius), "radius_var": float(m.radius_variation),
                     "life": float(m.life_span), "life_var": float(m.life_span_variation)}
                if tn == "NiPSysBoxEmitter":
                    e.update(width=float(m.width), height=float(m.height), depth=float(m.depth))
                elif tn == "NiPSysSphereEmitter":
                    e.update(sphere_radius=float(m.radius))
                elif tn == "NiPSysCylinderEmitter":
                    e.update(sphere_radius=float(m.radius), height=float(m.height))
                if tn != "NiPSysMeshEmitter":
                    obj = getattr(m, "emitter_object", None)
                    e["frame"] = self.uname(obj) if obj is not None else name
                else:
                    meshes = [g for g in m.emitter_meshes if g is not None]
                    if meshes:
                        g = meshes[0]
                        e["mesh_node"] = self.uname(g)
                        e["points"] = np.round([[v.x, v.y, v.z] for v in g.data.vertices], 3).tolist()
                        if g.data.has_normals:
                            e["normals"] = np.round([[v.x, v.y, v.z] for v in g.data.normals], 3).tolist()
                    e["velocity_type"] = int(m.initial_velocity_type)
                    e["emission_axis"] = [float(m.emission_axis.x), float(m.emission_axis.y), float(m.emission_axis.z)]
                p["emitter"] = e
            elif tn == "NiPSysGrowFadeModifier":
                p["grow"] = float(m.grow_time)
                p["fade"] = float(m.fade_time)
            elif tn == "NiPSysColorModifier" and m.data is not None:
                p["colors"] = key_list(m.data.data, "color")
            elif tn == "NiPSysGravityModifier":
                obj = getattr(m, "gravity_object", None)
                p["gravity"] = {"axis": [float(m.gravity_axis.x), float(m.gravity_axis.y), float(m.gravity_axis.z)],
                                "strength": float(m.strength), "decay": float(m.decay),
                                "type": int(m.force_type), "frame": self.uname(obj) if obj is not None else None}
            elif tn == "NiPSysRotationModifier":
                p["rotation"] = {"speed": float(m.initial_rotation_speed),
                                 "speed_var": float(m.initial_rotation_speed_variation),
                                 "angle": float(getattr(m, "initial_rotation_angle", 0.0)),
                                 "angle_var": float(getattr(m, "initial_rotation_angle_variation", 0.0)),
                                 "random_sign": bool(m.random_rot_speed_sign)}
            elif tn == "NiPSysMeshUpdateModifier":
                meshes = [x for x in m.meshes if x is not None]
                if meshes:
                    tpl_holder = self.templates_root()
                    self.visit(meshes[0], tpl_holder)
                    p["template"] = self.uname(meshes[0])
        for c in ctrl_list(ps):
            self.note_time(c)
            tm = timing(c)
            tn = type(c).__name__
            if tn == "NiPSysEmitterCtlr":
                ks = float_keys(c.interpolator)
                if ks:
                    p["birth"] = {**tm, "keys": ks}
                vi = getattr(c, "visibility_interpolator", None)
                if vi is not None and getattr(vi, "data", None) is not None:
                    p["active"] = {**tm, "keys": key_list(vi.data.data, "bool")}
            elif tn in ("NiPSysEmitterSpeedCtlr", "NiPSysEmitterLifeSpanCtlr", "NiPSysEmitterInitialRadiusCtlr",
                        "NiPSysGravityStrengthCtlr", "NiPSysEmitterDeclinationCtlr", "NiPSysEmitterPlanarAngleCtlr"):
                ks = float_keys(c.interpolator)
                if ks:
                    p[tn[6:-4].lower()] = {**tm, "keys": ks}
        e = p.get("emitter", {})
        self.info["duration"] = max(self.info["duration"], e.get("life", 0) + e.get("life_var", 0) / 2)
        self.info["particles"].append(p)

    def templates_root(self):
        if getattr(self, "_tpl", None) is None:
            self._tpl = self.g.add("nodes", {"name": "_templates", "extras": {"hidden": True}})
            self.g.j["nodes"][self.root].setdefault("children", []).append(self._tpl)
        return self._tpl

    def convert_effect(self, nif_path, eid):
        data = self.load_part(nif_path)
        h = math.sqrt(0.5)
        self.root = self.g.add("nodes", {"name": eid, "rotation": [-h, 0.0, 0.0, h], "scale": [self.scale] * 3})
        self.g.j["scenes"][0]["nodes"].append(self.root)
        self._tpl = None
        for r in data.roots:
            if isinstance(r, NifFormat.NiAVObject):
                self.visit(r, self.root)
        self.info["id"] = eid
        self.info["scale"] = self.scale
        self.info["duration"] = round(min(self.info["duration"], 12.0), 3)
        return self.g, self.info


def convert(res_dir, out_dir, eid, files=None):
    files = files or FileIndex(res_dir)
    path = files.find(f"{eid}.nif")
    if not path:
        raise FileNotFoundError(f"{eid}.nif")
    os.makedirs(out_dir, exist_ok=True)
    c = EffectConverter(files, out_dir)
    g, info = c.convert_effect(path, eid)
    g.write_glb(os.path.join(out_dir, f"{eid}.glb"))
    json.dump(info, open(os.path.join(out_dir, f"{eid}.json"), "w"), separators=(",", ":"))
    return {"id": eid, "tracks": len(info["tracks"]), "particles": len(info["particles"]),
            "duration": info["duration"], "warnings": sorted(set(c.warnings))[:5]}


if __name__ == "__main__":
    res, out = sys.argv[1], sys.argv[2]
    fi = FileIndex(res)
    for eid in sys.argv[3:]:
        print(convert(res, out, eid, fi))
