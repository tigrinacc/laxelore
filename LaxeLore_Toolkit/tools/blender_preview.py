"""
Import one or more .glb files into Blender (bpy module) and render a preview PNG.
Also optionally saves a .blend.

  bpyenv/bin/python blender_preview.py out.png a.glb [b.glb ...] [--blend x.blend]
      [--frame N] [--anim NAME] [--view front|iso|top] [--size 900]
"""
import math
import sys

import bpy
from mathutils import Vector

args = sys.argv[1:]
out = args.pop(0)
blend = None
frame = None
anim = None
view = "iso"
size = 900
glbs = []
while args:
    a = args.pop(0)
    if a == "--blend":
        blend = args.pop(0)
    elif a == "--frame":
        frame = int(args.pop(0))
    elif a == "--anim":
        anim = args.pop(0)
    elif a == "--view":
        view = args.pop(0)
    elif a == "--size":
        size = int(args.pop(0))
    else:
        glbs.append(a)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
for g in glbs:
    bpy.ops.import_scene.gltf(filepath=g)

# Optional: pick an action / frame on armatures
for ob in scene.objects:
    if ob.type == "ARMATURE" and ob.animation_data is not None and anim:
        act = bpy.data.actions.get(anim)
        if act:
            ob.animation_data.action = act
if frame is not None:
    scene.frame_set(frame)
bpy.context.view_layer.update()

# Bounding box of all evaluated meshes
dg = bpy.context.evaluated_depsgraph_get()
pts = []
for ob in scene.objects:
    if ob.type == "MESH" and not any(c.name == "glTF_not_exported" for c in ob.users_collection):
        eo = ob.evaluated_get(dg)
        me = eo.to_mesh()
        mw = eo.matrix_world
        step = max(1, len(me.vertices) // 4000)
        pts += [mw @ me.vertices[i].co for i in range(0, len(me.vertices), step)]
        eo.to_mesh_clear()
if not pts:
    print("NO MESH")
    sys.exit(1)
lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
center = (lo + hi) / 2
radius = max((hi - lo).length / 2, 0.01)
print(f"BBOX lo={tuple(round(x, 3) for x in lo)} hi={tuple(round(x, 3) for x in hi)}")

cam_data = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam
cam_data.lens = 50
dirs = {"front": Vector((0, -1, 0.15)), "iso": Vector((0.8, -1, 0.6)), "top": Vector((0.001, -0.3, 1))}
d = dirs.get(view, dirs["iso"]).normalized()
dist = radius / math.tan(cam_data.angle / 2) * 1.15
cam.location = center + d * dist
cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
cam_data.clip_end = dist * 4
cam_data.clip_start = dist / 1000

scene.render.engine = "BLENDER_WORKBENCH"
sh = scene.display.shading
sh.light = "STUDIO"
sh.color_type = "TEXTURE"
sh.show_backface_culling = False
scene.render.resolution_x = size
scene.render.resolution_y = size
scene.render.film_transparent = False
world = bpy.data.worlds.new("w")
scene.world = world
scene.render.filepath = out
bpy.ops.render.render(write_still=True)
if blend:
    bpy.ops.wm.save_as_mainfile(filepath=blend)
print("RENDERED", out)
