# blender -b Characters_v2.blend -P render_preview.py -- <Char> <mode> [action]
#   mode "turn": rest pose front / side / back / 3-4 + head close-up
#   mode "anim": a strip of frames of one action, side view (and 3/4 for idle-like clips)
import bpy, sys, os, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
CH, MODE = argv[0], argv[1]
ACT = argv[2] if len(argv) > 2 else None
VIEW = argv[3] if len(argv) > 3 else "side"
OUT = os.path.join(os.path.dirname(bpy.data.filepath), "preview", CH)
os.makedirs(OUT, exist_ok=True)
sc = bpy.context.scene
rig = bpy.data.objects["RIG_" + CH]
for c in bpy.data.collections:
    if c.name.startswith("CH_"):
        hide = c.name != "CH_" + CH
        for o in c.all_objects:
            if o is not None:
                o.hide_render = hide or o.hide_render
mine = set(o.name for o in bpy.data.collections["CH_" + CH].all_objects if o is not None)
for o in bpy.data.objects:
    if o.type in ("MESH", "LIGHT") and not o.name.startswith("GL_") and o.name not in mine:
        o.hide_render = True
try:
    sc.render.engine = "BLENDER_EEVEE"
except TypeError as e:
    print(e)
sc.render.resolution_x, sc.render.resolution_y = 560, 840
sc.render.image_settings.file_format = "PNG"
cam = sc.camera
cam.data.lens = 50
base = rig.location.copy()


def aim(direction, dist, height=0.95, target_z=0.95, lens=50):
    d = Vector(direction).normalized()
    tgt = base + Vector((0, 0, target_z))
    cam.location = tgt + d * dist + Vector((0, 0, height - target_z))
    cam.rotation_euler = (tgt - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = lens


def shot(path):
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("wrote", path)


ad = rig.animation_data
if MODE == "turn":
    ad.action = None
    for pb in rig.pose.bones:
        pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0)
    for name, d in (("front", (0, -1, 0)), ("side", (1, 0, 0)), ("back", (0, 1, 0)), ("34", (0.7, -0.7, 0))):
        aim(d, 4.6, 0.95, 0.92)
        shot(os.path.join(OUT, "rest_%s.png" % name))
    sc.render.resolution_x = sc.render.resolution_y = 600
    for name, d in (("front", (0, -1, 0.05)), ("34", (0.75, -0.65, 0.08))):
        aim(d, 0.9, 1.68, 1.62 * (1.05 if CH == "Guard" else 1.0), 60)
        shot(os.path.join(OUT, "head_%s.png" % name))
else:
    act = bpy.data.actions[ACT]
    ad.action = act
    try:
        if len(act.slots):
            ad.action_slot = act.slots[0]
    except AttributeError:
        pass
    chop = "Chop" in ACT
    for name, show in (("PROP_Cook_Knife", chop), ("PROP_Cook_KnifeHandle", chop), ("PROP_Cook_Ladle", not chop)):
        if name in bpy.data.objects:
            bpy.data.objects[name].hide_render = not show
    n = int(act.frame_end)
    count = int(argv[4]) if len(argv) > 4 else 6
    frames = [round(i * n / count) for i in range(count)]
    dirs = {"side": (1, 0, 0), "34": (0.7, -0.7, 0), "front": (0, -1, 0)}
    sc.render.resolution_x, sc.render.resolution_y = 480, 720
    for f in frames:
        sc.frame_set(f)
        aim(dirs[VIEW], 4.6, 1.0, 0.9)
        shot(os.path.join(OUT, "%s_%s_%03d.png" % (ACT, VIEW, f)))
