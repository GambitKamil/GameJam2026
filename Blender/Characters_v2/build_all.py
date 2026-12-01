# blender -b --factory-startup -P build_all.py   -> Characters_v2.blend (3 rigged characters + clips)
import sys, os, time, importlib
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy
import kit, characters, anims
for m in (kit, characters, anims):
    importlib.reload(m)
from kit import srgb

OUT = os.path.join(HERE, "Characters_v2.blend")
ONLY = os.environ.get("CHAR_ONLY")   # e.g. "Prisoner" for a quick single build

sc = bpy.context.scene
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)
bpy.context.view_layer.update()
sc.render.fps = 30
sc.frame_start, sc.frame_end = 0, 96
sc.unit_settings.system = "METRIC"

world = sc.world or bpy.data.worlds.new("World")
sc.world = world
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs["Color"].default_value = (*srgb("#262b31"), 1)
bg.inputs["Strength"].default_value = 0.6

builders = [("Prisoner", characters.build_prisoner, 0.0), ("Guard", characters.build_guard, 1.3), ("Cook", characters.build_cook, -1.3)]
rigs = {}
for name, fn, x in builders:
    if ONLY and name != ONLY:
        continue
    t0 = time.time()
    coll = bpy.data.collections.new("CH_" + name)
    sc.collection.children.link(coll)
    rig, sk, B, pole = fn(coll)
    print("%s built in %.1fs, IK pole angle %d" % (name, time.time() - t0, pole))
    acts = anims.build_clips(name, rig)
    ad = rig.animation_data
    ad.action = acts[0]
    try:
        if ad.action_slot is None and len(acts[0].slots):
            ad.action_slot = acts[0].slots[0]
    except AttributeError:
        pass
    rig.location.x = x
    rigs[name] = rig

# Studio: dark floor, cold key, rim from behind, weak fill (art bible: one hard key, cold back light).
bpy.ops.mesh.primitive_plane_add(size=12, location=(0, 0, 0))
floor = bpy.context.active_object
floor.name = "GL_Floor"
fm = kit.material("M_Floor", "#2b3035", 0.85)
floor.data.materials.append(fm)
aim = bpy.data.objects.new("GL_Aim", None)
sc.collection.objects.link(aim)
aim.location = (0, 0, 1.0)
def light(name, kind, loc, rot, energy, col, size=1.0):
    ld = bpy.data.lights.new(name, kind)
    ld.energy, ld.color = energy, col
    if kind == "AREA":
        ld.size = size
    o = bpy.data.objects.new(name, ld)
    sc.collection.objects.link(o)
    o.location, o.rotation_euler = loc, rot
    tt = o.constraints.new("TRACK_TO")
    tt.target = aim
    tt.track_axis, tt.up_axis = "TRACK_NEGATIVE_Z", "UP_Y"
    return o
import math
light("GL_Key", "AREA", (2.5, -3.0, 3.2), (math.radians(52), 0, math.radians(38)), 600, (0.86, 0.9, 0.97), 1.5)
light("GL_Rim", "AREA", (-1.8, 3.2, 2.4), (0, 0, 0), 900, (0.72, 0.82, 1.0), 2.0)
light("GL_Fill", "AREA", (-3.0, -2.5, 1.5), (math.radians(70), 0, math.radians(-50)), 140, (0.9, 0.9, 0.95), 3.0)
cd = bpy.data.cameras.new("CAM_Preview")
cd.lens = 50
cam = bpy.data.objects.new("CAM_Preview", cd)
sc.collection.objects.link(cam)
cam.location = (0, -7.2, 1.15)
cam.rotation_euler = (math.radians(88), 0, 0)
sc.camera = cam
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print("saved", OUT)
