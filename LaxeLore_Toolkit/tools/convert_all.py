#!/usr/bin/env python3
"""
convert_all — batch-convert the LaxeLore / PT2 client assets to glTF (.glb) + PNG.

  convert_all.py GAME_ROOT OUT_DIR [--only monster,npc,pc,item,map,texture] [--limit N]

Output layout:
  OUT/monsters/<id>.glb      monster model + every animation listed in its .kfm
  OUT/npcs/<id>.glb          same for NPCs
  OUT/pc/parts/<id>.glb      each character part (hair, face, armour, ...) alone
  OUT/pc/<preset>.glb        full characters assembled on one skeleton, with
                             the gender's animations (see PRESETS)
  OUT/items/<id>.glb         weapons / shields / items
  OUT/maps/<Map>.glb         terrain + objects + spawns (see map2gltf.py)
  OUT/textures/<name>.png    every standalone texture (NiPixelData .nif, .dds, .tga)
  OUT/report.json            success / failure for every file
"""
import argparse
import json
import os
import re
import sys
import time
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from nif2gltf import Converter, FileIndex, NifFormat, load_nif   # noqa: E402
from textures import decode_pixel_data   # noqa: E402

# Character presets: (name, gender folder, [part ids]). Part id scheme:
#   11 1 G P NNN  base part   (G 1=man 2=woman; P 1=hair 3=face 4=mask)
#   11 2 G P NNN  equipment   (P 1=helm 2=armour 3=robe 4=armour arms
#                              5=robe arms 6=armour boots 7=robe boots)
PRESETS = [
    ("woman_armor_lv04", "woman", ["11222004", "11224004", "11226004", "11121101", "11123001"]),
    ("woman_robe_lv03",  "woman", ["11223003", "11225003", "11227003", "11121201", "11123002"]),
    ("man_armor_lv04",   "man",   ["11212004", "11214004", "11216004", "11111101", "11113001"]),
    ("man_robe_lv03",    "man",   ["11213003", "11215003", "11217003", "11111201", "11113002"]),
]


def kfm_entries(path):
    """Very small KFM reader: model file + list of .kf files (text tokens)."""
    raw = open(path, "rb").read()
    toks = re.findall(rb"[\w\-. ]+\.(?:kf|nif)", raw, flags=re.I)
    toks = [t.decode("cp949", "replace").strip() for t in toks]
    model = next((t for t in toks if t.lower().endswith(".nif")), None)
    kfs = [t for t in toks if t.lower().endswith(".kf")]
    return model, kfs


def is_texture_nif(path):
    try:
        head = open(path, "rb").read(200)
        return b"NiPixelData" in head and b"NiNode" not in head
    except OSError:
        return False


def convert_one(files, nifs, out, kfs=(), name=None):
    c = Converter(files)
    g = c.convert(nifs, kfs, name=name)
    os.makedirs(os.path.dirname(out), exist_ok=True)
    g.write_glb(out)
    return {"nodes": len(g.j["nodes"]), "meshes": len(g.j["meshes"]),
            "textures": len(g.j["images"]), "animations": len(g.j["animations"]),
            "warnings": sorted(set(c.warnings))[:10]}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("game_root")
    ap.add_argument("out")
    ap.add_argument("--only", default="monster,npc,pc,item,map,texture")
    ap.add_argument("--limit", type=int, default=0)
    a = ap.parse_args()
    only = set(a.only.split(","))
    res = os.path.join(a.game_root, "resource")
    obj = os.path.join(res, "Object")
    files = FileIndex(res)
    report = {}
    t0 = time.time()

    def run(key, fn):
        try:
            report[key] = {"ok": True, **(fn() or {})}
        except Exception as e:
            report[key] = {"ok": False, "error": f"{type(e).__name__}: {e}",
                           "trace": traceback.format_exc(limit=3)}
        n = len(report)
        if n % 50 == 0:
            print(f"  {n} done ({time.time() - t0:.0f}s)", flush=True)

    # ---- monsters & NPCs: driven by .kfm files
    for cat, folder in (("monster", "Monster"), ("npc", "NPC")):
        if cat not in only:
            continue
        d = os.path.join(obj, folder)
        kfms = sorted(f for f in os.listdir(d) if f.lower().endswith(".kfm"))
        if a.limit:
            kfms = kfms[:a.limit]
        done_models = set()
        for k in kfms:
            model, kfs = kfm_entries(os.path.join(d, k))
            stem = os.path.splitext(k)[0]
            nif = files.find(stem + ".nif", near=d) or (files.find(model, near=d) if model else None)
            if not nif:
                report[f"{cat}/{k}"] = {"ok": False, "error": "model not found"}
                continue
            done_models.add(os.path.basename(nif).lower())
            kf_paths = [p for p in (files.find(x, near=d) for x in kfs) if p]
            run(f"{cat}/{stem}", lambda nif=nif, kf_paths=kf_paths, stem=stem:
                convert_one(files, nif, os.path.join(a.out, cat + "s", stem + ".glb"), kf_paths))
        # models without a .kfm (props, variants)
        for f in sorted(os.listdir(d)):
            p = os.path.join(d, f)
            if f.lower().endswith(".nif") and f.lower() not in done_models and not is_texture_nif(p):
                stem = os.path.splitext(f)[0]
                run(f"{cat}/{stem}", lambda p=p, stem=stem:
                    convert_one(files, p, os.path.join(a.out, cat + "s", stem + ".glb")))

    # ---- player characters
    if "pc" in only:
        d = os.path.join(obj, "PC")
        parts = sorted(f for f in os.listdir(d) if re.match(r"11\d+\.nif$", f, re.I))
        if a.limit:
            parts = parts[:a.limit]
        for f in parts:
            stem = os.path.splitext(f)[0]
            run(f"pc/parts/{stem}", lambda f=f, stem=stem:
                convert_one(files, os.path.join(d, f), os.path.join(a.out, "pc", "parts", stem + ".glb")))
        for name, gender, ids in PRESETS:
            nifs = [files.find(i + ".nif", near=d) for i in ids]
            nifs = [n for n in nifs if n]
            gd = os.path.join(d, gender)
            kfs = sorted(os.path.join(gd, f) for f in os.listdir(gd) if f.lower().endswith(".kf"))
            run(f"pc/{name}", lambda nifs=nifs, kfs=kfs, name=name:
                convert_one(files, nifs, os.path.join(a.out, "pc", name + ".glb"), kfs, name=name))

    # ---- items
    if "item" in only:
        d = os.path.join(obj, "Item")
        items = sorted(f for f in os.listdir(d) if f.lower().endswith(".nif") and not is_texture_nif(os.path.join(d, f)))
        if a.limit:
            items = items[:a.limit]
        for f in items:
            stem = os.path.splitext(f)[0]
            run(f"item/{stem}", lambda f=f, stem=stem:
                convert_one(files, os.path.join(d, f), os.path.join(a.out, "items", stem + ".glb")))

    # ---- maps
    if "map" in only:
        from map2gltf import build
        for m in ("WindForest", "SpritsValley", "SpritsIsland"):
            run(f"map/{m}", lambda m=m: {k: v for k, v in build(a.game_root, m, os.path.join(a.out, "maps", m + ".glb")).items()
                                         if k in ("objects", "unique_models", "missing_models", "spawns", "npcs", "warnings")})

    # ---- textures
    if "texture" in only:
        from PIL import Image
        tex_out = os.path.join(a.out, "textures")
        os.makedirs(tex_out, exist_ok=True)
        n = 0
        for r, _, fs in os.walk(obj):
            for f in fs:
                p = os.path.join(r, f)
                rel = os.path.relpath(p, obj).replace(os.sep, "__")
                low = f.lower()
                try:
                    if low.endswith(".nif") and is_texture_nif(p):
                        px = [b for b in load_nif(p).blocks if isinstance(b, NifFormat.NiPixelData)]
                        decode_pixel_data(px[0]).save(os.path.join(tex_out, os.path.splitext(rel)[0] + ".png"))
                    elif low.endswith((".dds", ".tga", ".bmp")):
                        Image.open(p).save(os.path.join(tex_out, os.path.splitext(rel)[0] + ".png"))
                    else:
                        continue
                    n += 1
                    if a.limit and n >= a.limit * 5:
                        break
                except Exception as e:
                    report[f"texture/{rel}"] = {"ok": False, "error": f"{type(e).__name__}: {e}"}
        report["textures"] = {"ok": True, "count": n}

    ok = sum(1 for v in report.values() if v.get("ok"))
    print(f"done: {ok}/{len(report)} ok in {time.time() - t0:.0f}s")
    json.dump(report, open(os.path.join(a.out, "report.json"), "w"), indent=1, ensure_ascii=False)


if __name__ == "__main__":
    main()
