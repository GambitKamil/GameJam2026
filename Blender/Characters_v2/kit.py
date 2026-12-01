# Mannequin character kit v2 (Blender 5.2, headless-safe).
# Faces -Y, Z up, metres. Body = Skin-modifier quad mesh over a vertex skeleton + procedural faceless
# head + clothing pieces; one skinned mesh per character on a Unity-humanoid-named armature with
# IK legs (FootIK + KneePole controls, non-deform). Rotations are authored in armature space
# relative to rest and converted to bone-local (see Poser).
import bpy, bmesh, math
from mathutils import Vector, Quaternion, Matrix
from mathutils.bvhtree import BVHTree

V = lambda *a: Vector(a)
SIDES = (("Left", 1), ("Right", -1))


def srgb(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return tuple(((x + 0.055) / 1.055) ** 2.4 if x > 0.04045 else x / 12.92 for x in c)


def smooth(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


# ------------------------------------------------------------------ materials
def material(name, hexcol, rough=0.8, metal=0.0, emission=None, strength=0.0, tone=None):
    """tone=(hex2, scale): low-contrast noise variation between hexcol and hex2 (dirt, wear)."""
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*srgb(hexcol), 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if emission:
        b.inputs["Emission Color"].default_value = (*srgb(emission), 1)
        b.inputs["Emission Strength"].default_value = strength
    if tone:
        tex = nt.nodes.new("ShaderNodeTexNoise")
        tex.inputs["Scale"].default_value = tone[1]
        tex.inputs["Detail"].default_value = 3.0
        ramp = nt.nodes.new("ShaderNodeValToRGB")
        e = ramp.color_ramp.elements
        e[0].position, e[1].position = 0.42, 0.68
        e[0].color = (*srgb(hexcol), 1)
        e[1].color = (*srgb(tone[0]), 1)
        nt.links.new(tex.outputs["Fac"], ramp.inputs["Fac"])
        nt.links.new(ramp.outputs["Color"], b.inputs["Base Color"])
    m.diffuse_color = (*srgb(hexcol), 1)
    return m


# ------------------------------------------------------------------ skeleton
def joints(sz=1.0, w=1.0, arm_deg=35.0):
    """Joint positions for an adult (prisoner 1.78 m at sz=w=1). Returns dict name -> (head, tail, parent, connect, deform, roll)."""
    J = lambda x, y, z: Vector((x * w, y * w, z * sz))
    F, U = (0, -1, 0), (0, 0, 1)
    B = {}
    B["Root"] = (V(0, 0, 0), V(0, -0.25, 0), None, False, False, U)
    B["Hips"] = (J(0, 0.01, 0.95), J(0, 0.01, 1.05), "Root", False, True, F)
    B["Spine"] = (J(0, 0.01, 1.05), J(0, 0.006, 1.17), "Hips", True, True, F)
    B["Chest"] = (J(0, 0.006, 1.17), J(0, 0.002, 1.29), "Spine", True, True, F)
    B["UpperChest"] = (J(0, 0.002, 1.29), J(0, 0.006, 1.41), "Chest", True, True, F)
    B["Neck"] = (J(0, 0.006, 1.41), J(0, -0.004, 1.53), "UpperChest", True, True, F)
    B["Head"] = (J(0, -0.004, 1.53), J(0, -0.004, 1.76), "Neck", True, True, F)
    a = math.radians(arm_deg)
    for side, s in SIDES:
        inward = V(-s, 0, 0)
        B[side + "Shoulder"] = (J(0.025 * s, -0.004, 1.395), J(0.155 * s, 0.012, 1.41), "UpperChest", False, True, F)
        sh = J(0.172 * s, 0.012, 1.405)
        el = sh + V(math.sin(a) * s, 0.02, -math.cos(a)).normalized() * 0.295 * sz
        wr = el + V(math.sin(a) * s, -0.10, -math.cos(a)).normalized() * 0.255 * sz
        hd = V(math.sin(a) * s, -0.05, -math.cos(a)).normalized()
        kn = wr + hd * 0.085 * sz
        B[side + "UpperArm"] = (sh, el, side + "Shoulder", False, True, F)
        B[side + "LowerArm"] = (el, wr, side + "UpperArm", True, True, F)
        B[side + "Hand"] = (wr, kn, side + "LowerArm", True, True, F)
        for fname, oy, k, back in (("Index", -0.024, 0.95, 0.004), ("Middle", -0.008, 1.0, 0.0),
                                   ("Ring", 0.008, 0.95, 0.003), ("Little", 0.023, 0.78, 0.012)):
            p = kn + V(0, oy * w, 0) - hd * back + inward * 0.003
            par = side + "Hand"
            for seg, ln in (("Proximal", 0.036), ("Intermediate", 0.022), ("Distal", 0.019)):
                q = p + hd * ln * k * sz
                B[side + fname + seg] = (p, q, par, seg != "Proximal", True, F)
                par, p = side + fname + seg, q
        p = wr + hd * 0.022 * sz + V(0, -0.021 * w, 0) + inward * 0.006
        td = (hd * 0.55 + V(0, -0.75, 0) + inward * 0.12).normalized()
        par = side + "Hand"
        for seg, ln in (("Proximal", 0.035), ("Intermediate", 0.03), ("Distal", 0.026)):
            q = p + td * ln * sz
            B[side + "Thumb" + seg] = (p, q, par, seg != "Proximal", True, U)
            par, p = side + "Thumb" + seg, q
        hip, knee = J(0.088 * s, 0.012, 0.925), J(0.095 * s, -0.008, 0.505)
        ankle, ball, toe = J(0.10 * s, 0.03, 0.085), J(0.105 * s, -0.095, 0.02), J(0.108 * s, -0.165, 0.02)
        ankle.z, ball.z, toe.z = 0.085 * sz, 0.02, 0.02
        B[side + "UpperLeg"] = (hip, knee, "Hips", False, True, F)
        B[side + "LowerLeg"] = (knee, ankle, side + "UpperLeg", True, True, F)
        B[side + "Foot"] = (ankle, ball, side + "LowerLeg", True, True, U)
        B[side + "Toes"] = (ball, toe, side + "Foot", True, True, U)
        B[side + "FootIK"] = (ankle.copy(), ball.copy(), "Root", False, False, U)
        B[side + "KneePole"] = (knee + V(0, -0.5, 0), knee + V(0, -0.6, 0), "Root", False, False, U)
    return B


def build_rig(name, B, coll):
    arm = bpy.data.armatures.new(name + "_Armature")
    rig = bpy.data.objects.new(name, arm)
    coll.objects.link(rig)
    arm.display_type = "STICK"
    rig.show_in_front = True
    vl = bpy.context.view_layer
    for o in vl.objects:
        if o:
            o.select_set(False)
    vl.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.edit_bones
    for n, (h, t, par, con, deform, roll) in B.items():
        b = eb.new(n)
        b.head, b.tail = h, t
        b.align_roll(Vector(roll))
        if par:
            b.parent = eb[par]
            b.use_connect = con
        b.use_deform = deform
    bpy.ops.object.mode_set(mode="OBJECT")
    # IK legs: FootIK drives ankle + foot rotation, KneePole aims the knee forward.
    for side, s in SIDES:
        pb = rig.pose.bones[side + "LowerLeg"]
        ik = pb.constraints.new("IK")
        ik.target, ik.subtarget = rig, side + "FootIK"
        ik.pole_target, ik.pole_subtarget = rig, side + "KneePole"
        ik.chain_count = 2
        cr = rig.pose.bones[side + "Foot"].constraints.new("COPY_ROTATION")
        cr.target, cr.subtarget = rig, side + "FootIK"
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
    return rig


def fit_pole_angle(rig):
    """Pick the IK pole angle that keeps knees pointing forward (tested with a crouch)."""
    best = None
    hips = rig.pose.bones["Hips"]
    hips.location = Poser(rig).loc_local("Hips", V(0, 0, -0.25))
    for deg in (-90, 0, 90, 180):
        for side, s in SIDES:
            rig.pose.bones[side + "LowerLeg"].constraints[0].pole_angle = math.radians(deg)
        bpy.context.view_layer.update()
        k = rig.pose.bones["LeftLowerLeg"].head
        rest = rig.data.bones["LeftLowerLeg"].head_local
        score = -k.y - abs(k.x - rest.x) * 3
        if best is None or score > best[0]:
            best = (score, deg)
    for side, s in SIDES:
        rig.pose.bones[side + "LowerLeg"].constraints[0].pole_angle = math.radians(best[1])
    hips.location = (0, 0, 0)
    bpy.context.view_layer.update()
    return best[1]


# ------------------------------------------------------------------ skin-modifier body
class SkinGraph:
    def __init__(self):
        self.verts, self.rad, self.edges = [], [], []

    def v(self, p, r):
        self.verts.append(Vector(p))
        self.rad.append(tuple(r) if isinstance(r, (tuple, list)) else (r, r))
        return len(self.verts) - 1

    def path(self, pts, start=None, step=0.03):
        """pts = [(pos, r), ...]; r float or (r0, r1). Returns vertex index at each control point."""
        out, prev = [], start
        for i, (p, r) in enumerate(pts):
            r = tuple(r) if isinstance(r, (tuple, list)) else (r, r)
            if i == 0:
                if prev is None:
                    prev = self.v(p, r)
                out.append(prev)
                continue
            p0, r0 = Vector(pts[i - 1][0]), pts[i - 1][1]
            r0 = tuple(r0) if isinstance(r0, (tuple, list)) else (r0, r0)
            p1 = Vector(p)
            n = max(1, round((p1 - p0).length / step))
            for k in range(1, n + 1):
                t = k / n
                ni = self.v(p0.lerp(p1, t), (r0[0] + (r[0] - r0[0]) * t, r0[1] + (r[1] - r0[1]) * t))
                self.edges.append((prev, ni))
                prev = ni
            out.append(prev)
        return out

    def mesh(self, name, coll, subsurf=2):
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(v) for v in self.verts], self.edges, [])
        ob = bpy.data.objects.new(name, me)
        coll.objects.link(ob)
        sk = ob.modifiers.new("Skin", "SKIN")
        sk.use_smooth_shade = True
        sk.branch_smoothing = 0.6
        sv = me.skin_vertices[0].data
        for i, r in enumerate(self.rad):
            sv[i].radius = r
        sv[0].use_root = True
        sub = ob.modifiers.new("Sub", "SUBSURF")
        sub.levels = sub.render_levels = 1
        apply_mods(ob)
        # Smooth only the torso/shoulder hull (branch lumps); hands, feet and the neck keep their shape.
        vg = ob.vertex_groups.new(name="_smooth")
        for v in ob.data.vertices:
            x, z = abs(v.co.x), v.co.z
            w = smooth((z - 0.78) / 0.1) * (1 - smooth((z - 1.44) / 0.05)) * (1 - smooth((x - 0.26) / 0.05))
            if w > 0:
                vg.add([v.index], w, "REPLACE")
        sm = ob.modifiers.new("Smooth", "LAPLACIANSMOOTH")
        sm.vertex_group = "_smooth"
        sm.lambda_factor, sm.iterations = 0.6, 5
        sm.use_volume_preserve = True
        sub = ob.modifiers.new("Sub2", "SUBSURF")
        sub.levels = sub.render_levels = max(0, subsurf - 1)
        apply_mods(ob)
        ob.vertex_groups.remove(ob.vertex_groups["_smooth"])
        return ob


def apply_mods(ob):
    with bpy.context.temp_override(object=ob, active_object=ob, selected_objects=[ob], selected_editable_objects=[ob]):
        for mod in list(ob.modifiers):
            bpy.ops.object.modifier_apply(modifier=mod.name)
    for p in ob.data.polygons:
        p.use_smooth = True


def body_graph(B, prof, sz=1.0):
    """prof: torso [(z, rx, ry, yoff)], neck_r, shoulder_r, ua, fa (r0, r1), wrist, palm (thick, wide),
    finger, thumb, thigh (hip, mid, knee), calf (knee, calf, ankle), foot (w, h), boot_top (z, r) or None."""
    g = SkinGraph()
    Z = lambda z: z * sz
    torso = [(V(0, yo, Z(z)), (rx, ry)) for z, rx, ry, yo in prof["torso"]]
    idx = g.path(torso, step=0.025)
    zs = [Z(t[0]) for t in prof["torso"]]
    at = lambda z: idx[min(range(len(zs)), key=lambda i: abs(zs[i] - Z(z)))]
    hip_v, sh_v = at(prof["hip_z"]), at(prof["shoulder_z"])
    nr = prof["neck_r"]
    g.path([(torso[-1][0], torso[-1][1]), (V(0, 0.004, Z(1.50)), nr), (V(0, 0.0, Z(1.585)), (nr[0] * 0.95, nr[1] * 0.95))], start=idx[-1])
    for side, s in SIDES:
        sh0 = B[side + "Shoulder"][1]
        ua0, el = B[side + "UpperArm"][0], B[side + "UpperArm"][1]
        wr, kn = B[side + "Hand"][0], B[side + "Hand"][1]
        hd = (kn - wr).normalized()
        sr = prof["shoulder_r"]
        a = g.path([(g.verts[sh_v], g.rad[sh_v]), (sh0 + V(-0.03 * s, 0, -0.005), sr), (ua0 + V(0.01 * s, 0, -0.012), sr * 0.92),
                    (ua0.lerp(el, 0.5), prof["ua"][0] * 0.98), (el, prof["ua"][1]), (el.lerp(wr, 0.45), prof["fa"][0]),
                    (wr - hd * 0.03, prof["fa"][1]), (wr, prof["wrist"])], start=sh_v)
        cuff = prof.get("cuff")
        palm = g.path([(wr, prof["wrist"]), (wr + hd * 0.035, prof["palm"]), (kn - hd * 0.008, prof["palm"])], start=a[-1], step=0.018)
        for f in ("Index", "Middle", "Ring", "Little"):
            base = B[side + f + "Proximal"][0]
            tip = B[side + f + "Distal"][1]
            mid = B[side + f + "Intermediate"][0]
            fr = prof["finger"] * (0.86 if f == "Little" else 1.0)
            g.path([(g.verts[palm[-1]], g.rad[palm[-1]]), (base, fr * 1.05), (mid, fr * 0.95), (tip - (tip - mid).normalized() * 0.004, fr * 0.82)],
                   start=palm[-1], step=0.012)
        tb, tm, tt = B[side + "ThumbProximal"][0], B[side + "ThumbIntermediate"][0], B[side + "ThumbDistal"][1]
        tr = prof["thumb"]
        g.path([(g.verts[palm[1]], g.rad[palm[1]]), (tb, tr * 1.25), (tm, tr), (tt - (tt - tm).normalized() * 0.004, tr * 0.82)],
               start=palm[1], step=0.012)
        hip, knee = B[side + "UpperLeg"][0], B[side + "UpperLeg"][1]
        ankle, ball, toe = B[side + "Foot"][0], B[side + "Foot"][1], B[side + "Toes"][1]
        th, ca = prof["thigh"], prof["calf"]
        leg = [(g.verts[hip_v], g.rad[hip_v]), (hip + V(0.005 * s, 0, 0.0), th[0]), (hip.lerp(knee, 0.45), th[1]),
               (knee, th[2]), (knee.lerp(ankle, 0.3), ca[1])]
        bt = prof.get("boot_top")
        if bt:
            leg += [(knee.lerp(ankle, (knee.z - Z(bt[0]) - 0.012) / (knee.z - ankle.z)), ca[2]),
                    (knee.lerp(ankle, (knee.z - Z(bt[0])) / (knee.z - ankle.z)), bt[1]), (ankle + V(0, 0, 0.02), bt[1] * 0.98)]
        else:
            leg += [(ankle + V(0, 0, 0.02), ca[2])]
        L = g.path(leg, start=hip_v)
        fw, fh = prof["foot"]
        foot = g.path([(g.verts[L[-1]], g.rad[L[-1]]), (V(ankle.x, ankle.y - 0.01, fh * 1.2), (fw, fh * 1.2)),
                       (V(ball.x, ball.y, fh), (fw * 1.02, fh)), (V(toe.x, toe.y + 0.012, fh * 0.8), (fw * 0.88, fh * 0.8))],
                      start=L[-1], step=0.025)
        g.path([(g.verts[foot[1]], g.rad[foot[1]]), (V(ankle.x, ankle.y + 0.045, fh * 0.92), (fw * 0.85, fh * 0.92))], start=foot[1])
    return g


# ------------------------------------------------------------------ faceless head
def head_mesh(name, coll, center, rx=0.078, ry=0.097, rz=0.109, jaw=0.24, nose=1.0, brow=1.35):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=64, v_segments=44, radius=1.0)
    for v in bm.verts:
        nx, ny, nz = v.co
        x, y, z = nx * rx, ny * ry, nz * rz
        if nz < 0:   # jaw taper and neck pull-in behind the jaw
            x *= 1 - jaw * (-nz) ** 1.4
            y *= 1 - 0.32 * (-nz) * max(0.0, ny) - 0.12 * (-nz) ** 2 * max(0.0, -ny)
        if ny > 0 and nz > -0.2:
            y *= 1 + 0.07 * ny * max(0.0, nz + 0.2)   # occiput
        if ny < 0:
            y *= 0.93                                  # flatter face plane
        wf = smooth((-ny - 0.25) / 0.45)              # weight of face-front features
        if wf > 0:
            ax = abs(x)
            g = lambda cx, cz, sx, sz: math.exp(-(((ax - cx) / sx) ** 2 + ((z - cz) / sz) ** 2))
            d = 0.0
            d += 0.009 * brow * math.exp(-((z - rz * 0.25) / (rz * 0.09)) ** 2) * math.exp(-(x / (rx * 0.75)) ** 4)   # brow ridge
            d -= 0.011 * g(rx * 0.42, rz * 0.08, rx * 0.22, rz * 0.12)                                             # eye sockets
            d += 0.008 * g(rx * 0.6, -rz * 0.1, rx * 0.22, rz * 0.12)                                              # cheekbones
            if -rz * 0.36 < z < rz * 0.22:                                                                          # nose ridge to tip
                u = (rz * 0.22 - z) / (rz * 0.58)
                prof = 0.006 + 0.016 * u ** 1.6
                if u > 0.85:
                    prof *= 1 - (u - 0.85) / 0.15 * 0.9
                d += nose * prof * math.exp(-(x / (rx * (0.13 + 0.07 * u))) ** 2)
            d += 0.006 * g(0, -rz * 0.78, rx * 0.3, rz * 0.1)                                                      # chin
            d -= 0.003 * g(0, -rz * 0.5, rx * 0.35, rz * 0.06)                                                     # under-nose plane
            y -= d * wf
        v.co = Vector((x, y, z)) + center
    for s in (1, -1):   # ears: small, close to the skull
        ear = bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=1.0)
        for v in ear["verts"]:
            v.co = Matrix.Rotation(math.radians(-8 * s), 3, "Z") @ Vector((v.co.x * 0.007, v.co.y * 0.014, v.co.z * 0.023)) + center + V(s * rx * 0.93, 0.002, -rz * 0.06)
    nod = Matrix.Rotation(math.radians(9), 3, "X")   # face plane slightly down, chin in
    for v in bm.verts:
        v.co = nod @ (v.co - center) + center
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    for p in me.polygons:
        p.use_smooth = True
    return ob


# ------------------------------------------------------------------ helpers for clothing pieces
def new_obj(name, coll, bm):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    return ob


def ellipsoid(bm, c, r, rot=None, u=16, v=10):
    geom = bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=1.0)
    R = rot or Matrix()
    for vt in geom["verts"]:
        vt.co = R @ Vector((vt.co.x * r[0], vt.co.y * r[1], vt.co.z * r[2])) + Vector(c)
    return geom


def rbox(bm, c, size, rot=None, bevel=0.004):
    geom = bmesh.ops.create_cube(bm, size=1.0)
    R = rot or Matrix()
    vs = geom["verts"]
    for vt in vs:
        vt.co = R @ Vector((vt.co.x * size[0], vt.co.y * size[1], vt.co.z * size[2])) + Vector(c)
    if bevel:
        edges = list({e for vt in vs for e in vt.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=2, affect="EDGES", profile=0.5)
    return geom


def cylinder(bm, a, b, r1, r2=None, seg=16, caps=True):
    a, b = Vector(a), Vector(b)
    d = b - a
    geom = bmesh.ops.create_cone(bm, cap_ends=caps, segments=seg, radius1=r1, radius2=r2 if r2 is not None else r1, depth=d.length)
    R = d.normalized().to_track_quat("Z", "Y").to_matrix()
    for vt in geom["verts"]:
        vt.co = R @ vt.co + (a + b) / 2
    return geom


def tube_path(bm, pts, r, seg=8):
    """Swept circle along a polyline (straps, ties). Returns verts."""
    pts = [Vector(p) for p in pts]
    rings = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        q = t.to_track_quat("Z", "Y").to_matrix()
        ring = [bm.verts.new(p + q @ Vector((math.cos(2 * math.pi * k / seg) * r[0], math.sin(2 * math.pi * k / seg) * r[1], 0))) for k in range(seg)]
        rings.append(ring)
    for r0, r1 in zip(rings, rings[1:]):
        for k in range(seg):
            bm.faces.new((r0[k], r0[(k + 1) % seg], r1[(k + 1) % seg], r1[k]))
    return rings


class Surface:
    """Ray-casts against the body to place clothing on it."""
    def __init__(self, ob):
        self.ob = ob
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bm.transform(ob.matrix_world)
        self.bvh = BVHTree.FromBMesh(bm)
        bm.free()

    def front(self, x, z, y0=-1.0):
        hit = self.bvh.ray_cast(V(x, y0, z), V(0, 1, 0))
        return hit[0]

    def back(self, x, z):
        hit = self.bvh.ray_cast(V(x, 1.0, z), V(0, -1, 0))
        return hit[0]

    def nearest(self, p):
        return self.bvh.find_nearest(Vector(p))


def ring_around(surf, z, offset, n=48, cy=0.0):
    """Points around the body at height z, pushed out by offset (belts, waistbands)."""
    pts = []
    for k in range(n):
        a = 2 * math.pi * k / n
        d = V(math.cos(a), math.sin(a), 0)
        hit = surf.bvh.ray_cast(V(0, cy, z) + d * 0.6, -d)
        p = hit[0] if hit[0] else V(0, cy, z) + d * 0.15
        pts.append(p + d * offset)
    return pts


# ------------------------------------------------------------------ materials by region, weights
def seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
    return (a + ab * t - p).length


def assign_regions(ob, B, rule, mats):
    """rule(center, nearest_bone_name) -> material key; mats: ordered dict key -> material."""
    ob.data.materials.clear()
    keys = list(mats)
    for k in keys:
        ob.data.materials.append(mats[k])
    segs = [(n, h, t) for n, (h, t, par, con, deform, roll) in B.items() if deform]
    for p in ob.data.polygons:
        c = Vector(p.center)
        bone = min(segs, key=lambda s: seg_dist(c, s[1], s[2]))[0]
        p.material_index = keys.index(rule(c, bone))


def skin_auto(ob, rig):
    vl = bpy.context.view_layer
    for o in vl.objects:
        if o:
            o.select_set(False)
    ob.select_set(True)
    rig.select_set(True)
    vl.objects.active = rig
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    missing = sum(1 for v in ob.data.vertices if not v.groups)
    return missing


def limit_weights(ob, limit=4):
    with bpy.context.temp_override(object=ob, active_object=ob, selected_objects=[ob], selected_editable_objects=[ob]):
        bpy.ops.object.vertex_group_limit_total(limit=limit)
        bpy.ops.object.vertex_group_normalize_all(lock_active=False)


def transfer_weights(src, dst):
    """Copy skin weights to a clothing piece from the nearest body surface (inverse-distance over the face)."""
    bvh = Surface(src).bvh
    names = [g.name for g in src.vertex_groups]
    gmap = {g.name: (dst.vertex_groups.get(g.name) or dst.vertex_groups.new(name=g.name)) for g in src.vertex_groups}
    sme = src.data
    for v in dst.data.vertices:
        loc, nor, fi, d = bvh.find_nearest(dst.matrix_world @ v.co)
        poly = sme.polygons[fi]
        acc = {}
        for vi in poly.vertices:
            sv = sme.vertices[vi]
            wd = 1.0 / max((sv.co - loc).length, 1e-4)
            for ge in sv.groups:
                n = names[ge.group]
                acc[n] = acc.get(n, 0) + ge.weight * wd
        tot = sum(acc.values()) or 1
        for n, wv in acc.items():
            gmap[n].add([v.index], wv / tot, "REPLACE")


def rigid_weights(ob, bone, weight=1.0):
    g = ob.vertex_groups.get(bone) or ob.vertex_groups.new(name=bone)
    g.add([v.index for v in ob.data.vertices], weight, "REPLACE")


def join(objs, name):
    main = objs[0]
    with bpy.context.temp_override(object=main, active_object=main, selected_objects=objs, selected_editable_objects=objs):
        bpy.ops.object.join()
    main.name = main.data.name = name
    return main


def bone_parent(ob, rig, bone):
    mw = ob.matrix_world.copy()
    ob.parent = rig
    ob.parent_type = "BONE"
    ob.parent_bone = bone
    bpy.context.view_layer.update()
    ob.matrix_world = mw


# ------------------------------------------------------------------ posing
class Poser:
    """Armature-space, rest-relative posing. bend(bone, toward, deg) rotates a bone's rest direction
    toward a world direction; quaternions are converted to bone-local before keying."""
    def __init__(self, rig):
        self.rig = rig
        self.R = {b.name: b.matrix_local.to_quaternion() for b in rig.data.bones}
        self.d = {b.name: (b.tail_local - b.head_local).normalized() for b in rig.data.bones}
        self.last = {}

    def bend(self, bone, toward, deg):
        ax = self.d[bone].cross(Vector(toward).normalized())
        if ax.length < 1e-6 or abs(deg) < 1e-6:
            return Quaternion()
        return Quaternion(ax.normalized(), math.radians(deg))

    def twist(self, bone, deg):
        return Quaternion(self.d[bone], math.radians(deg))

    @staticmethod
    def axis(ax, deg):
        return Quaternion(Vector(ax), math.radians(deg))

    def loc_local(self, bone, delta):
        return self.R[bone].inverted() @ Vector(delta)

    def set_rot(self, bone, q):
        R = self.R[bone]
        ql = R.inverted() @ q @ R
        prev = self.last.get(bone)
        if prev is not None and prev.dot(ql) < 0:
            ql.negate()
        self.last[bone] = ql.copy()
        pb = self.rig.pose.bones[bone]
        pb.rotation_quaternion = ql

    def set_loc(self, bone, delta):
        self.rig.pose.bones[bone].location = self.loc_local(bone, delta)

    def reset(self):
        for pb in self.rig.pose.bones:
            pb.rotation_quaternion = (1, 0, 0, 0)
            pb.location = (0, 0, 0)
            pb.scale = (1, 1, 1)
        self.last = {}
