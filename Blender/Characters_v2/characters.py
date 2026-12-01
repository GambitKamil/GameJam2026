# Prisoner 048, Guard, Cook after the user's sheets in D:\GameJam2026\refs\charakters (*_view.png).
import bpy, bmesh, math
from mathutils import Vector, Matrix
from kit import *


def text_mesh(name, coll, body, size):
    cu = bpy.data.curves.new(name, "FONT")
    cu.body, cu.size = body, size
    cu.align_x, cu.align_y = "CENTER", "CENTER"
    tmp = bpy.data.objects.new(name + "_tmp", cu)
    coll.objects.link(tmp)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg))
    bpy.data.objects.remove(tmp)
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    return ob


def solidify(ob, t, offset=1.0):
    m = ob.modifiers.new("Solid", "SOLIDIFY")
    m.thickness, m.offset = t, offset
    apply_mods(ob)


def ring_axis(surf, c, axis, offset, n=32):
    c, axis = Vector(c), Vector(axis).normalized()
    u = axis.orthogonal().normalized()
    v = axis.cross(u)
    pts = []
    for k in range(n):
        a = 2 * math.pi * k / n
        d = u * math.cos(a) + v * math.sin(a)
        hit = surf.bvh.ray_cast(c, d, 0.4)
        p = hit[0] if hit[0] else c + d * 0.05
        pts.append(p + d * offset)
    return pts


def ring_band(name, coll, rings):
    """Quad band through a list of closed point rings (same count)."""
    bm = bmesh.new()
    vs = [[bm.verts.new(p) for p in r] for r in rings]
    n = len(rings[0])
    for a, b in zip(vs, vs[1:]):
        for k in range(n):
            bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    return new_obj(name, coll, bm)


def torso_ring(surf, z, offset, n=64, cy=0.0, cx=0.0, gap=None):
    pts = []
    for k in range(n + (1 if gap else 0)):
        if gap:   # open ring: from front-left of the gap around the back to front-right
            a = math.radians(-90 + gap) + (2 * math.pi - 2 * math.radians(gap)) * k / n
        else:
            a = 2 * math.pi * k / n
        d = Vector((math.cos(a), math.sin(a), 0))
        hit = surf.bvh.ray_cast(Vector((cx, cy, z)), d, 0.5)
        p = hit[0] if hit[0] else Vector((cx, cy, z)) + d * 0.1
        pts.append(p + d * offset)
    return pts


def open_band(name, coll, rings):
    bm = bmesh.new()
    vs = [[bm.verts.new(p) for p in r] for r in rings]
    for a, b in zip(vs, vs[1:]):
        for k in range(len(a) - 1):
            bm.faces.new((a[k], a[k + 1], b[k + 1], b[k]))
    return new_obj(name, coll, bm)


def surface_patch(name, coll, surf, corners, nu=6, nv=6, offset=0.006, side="front"):
    """Bilinear patch between 4 (x, z) corners projected on the body front/back."""
    (a, b), (c, d) = corners
    bm = bmesh.new()
    grid = []
    for j in range(nv + 1):
        row = []
        for i in range(nu + 1):
            u, v = i / nu, j / nv
            x = (a[0] * (1 - u) + b[0] * u) * (1 - v) + (c[0] * (1 - u) + d[0] * u) * v
            z = (a[1] * (1 - u) + b[1] * u) * (1 - v) + (c[1] * (1 - u) + d[1] * u) * v
            hit = surf.front(x, z) if side == "front" else surf.back(x, z)
            if hit is None:
                y = -0.1
            else:
                y = (hit.y - offset) if side == "front" else (hit.y + offset)
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for j in range(nv):
        for i in range(nu):
            bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    return new_obj(name, coll, bm)


def shirt_collar(P, coll, surf, mat, sz, z0=1.44, gap=16):
    """Stand band around the neck (open at the front) + a fold-down collar with pointed front tips."""
    n = 40
    r0 = torso_ring(surf, z0 * sz, 0.004, n=n, gap=gap)
    rad = [Vector((p.x, p.y, 0)).normalized() for p in r0]
    r1 = [p + Vector((0, 0, 0.048 * sz)) + d * 0.004 for p, d in zip(r0, rad)]
    band = open_band(P + "_CollarBand", coll, [r0, r1])
    solidify(band, 0.004)
    # fold: from the band top out and down onto the shoulders/chest; longer at the front ends (points)
    top = [p + d * 0.006 for p, d in zip(r1, rad)]
    mid, low = [], []
    for k, (p, d) in enumerate(zip(r0, rad)):
        u = min(k, n - k) / n                     # 0 at the front ends, 0.5 at the back
        tip = math.exp(-(u / 0.07) ** 2)
        drop = 0.012 + 0.05 * tip
        out = 0.018 + 0.012 * tip
        m = p + d * (0.012 + out * 0.5) + Vector((0, 0, 0.026 - drop * 0.4))
        q = p + d * out + Vector((0, 0, -drop))
        if tip > 0.2:                             # front points slide toward the centre line
            q.x *= 1 - 0.45 * tip
        hit = surf.nearest(q)
        if hit[0] is not None and (hit[0] - q).length < 0.03:
            q = hit[0] + hit[1] * 0.008
        mid.append(m)
        low.append(q)
    fold = open_band(P + "_CollarFold", coll, [top, mid, low])
    solidify(fold, 0.004)
    for o in (band, fold):
        o.data.materials.append(mat)
        for p in o.data.polygons:
            p.use_smooth = True
    return [band, fold]


def finish(name, rig, body, head_parts, cloth_parts, coll):
    """Skin the body by bone heat, give clothing the body's weights, head pieces the Head bone, join."""
    miss = skin_auto(body, rig)
    limit_weights(body)
    for o in cloth_parts:
        transfer_weights(body, o)
    for o in head_parts:
        rigid_weights(o, "Head")
    sk = join([body] + head_parts + cloth_parts, "SK_" + name)
    limit_weights(sk)
    if not any(m.type == "ARMATURE" for m in sk.modifiers):
        sk.modifiers.new("Armature", "ARMATURE").object = rig
    tris = sum(len(p.vertices) - 2 for p in sk.data.polygons)
    print("%s: %d verts, %d tris, unweighted body verts %d" % (name, len(sk.data.vertices), tris, miss))
    return sk


def wrist_rule(B, c, bone):
    """True if a face nearest to a hand/finger bone lies past the sleeve end."""
    if not any(k in bone for k in ("Hand", "Thumb", "Index", "Middle", "Ring", "Little")):
        return False
    side = "Left" if bone.startswith("Left") else "Right"
    wr, kn = B[side + "Hand"][0], B[side + "Hand"][1]
    return (c - wr).dot((kn - wr).normalized()) > -0.004


def palm_point(B, side, s, ahead=0.055, inward=0.026):
    wr, kn = B[side + "Hand"][0], B[side + "Hand"][1]
    hd = (kn - wr).normalized()
    return wr + hd * ahead + Vector((-s * inward, 0, 0)), hd


# ====================================================================== PRISONER 048
def build_prisoner(coll):
    P, sz, w = "Prisoner", 1.0, 1.0
    B = joints(sz, w)
    rig = build_rig("RIG_" + P, B, coll)
    pole = fit_pole_angle(rig)
    prof = dict(
        torso=[(0.84, 0.10, 0.08, 0.012), (0.90, 0.158, 0.104, 0.012), (0.98, 0.155, 0.104, 0.01), (1.06, 0.145, 0.098, 0.008),
               (1.14, 0.147, 0.1, 0.005), (1.24, 0.16, 0.106, 0.0), (1.32, 0.168, 0.106, 0.0), (1.39, 0.158, 0.094, 0.004),
               (1.445, 0.075, 0.068, 0.006)],
        hip_z=0.90, shoulder_z=1.39, neck_r=(0.052, 0.055), shoulder_r=0.068, ua=(0.06, 0.052), fa=(0.051, 0.043),
        wrist=0.031, palm=(0.02, 0.044), finger=0.0108, thumb=0.0118,
        thigh=(0.096, 0.084, 0.068), calf=(0.068, 0.066, 0.056), foot=(0.054, 0.046), boot_top=(0.21, 0.06))
    body = body_graph(B, prof, sz).mesh(P + "_Body", coll)
    M = {"Skin": material("M_Prisoner_Skin", "#c4c0b6", 0.62),
         "Suit": material("M_Prisoner_Suit", "#9c3e16", 0.9, tone=("#7a3013", 9.0)),
         "Boot": material("M_Prisoner_Boot", "#17191b", 0.55),
         "Seam": material("M_Prisoner_Seam", "#7c3314", 0.9),
         "Stencil": material("M_Prisoner_Stencil", "#ddd8cc", 0.85)}
    def rule(c, bone):
        if bone == "Head" or (bone == "Neck" and c.z > 1.492 * sz) or wrist_rule(B, c, bone):
            return "Skin"
        if c.z < 0.21 * sz + 0.004 and ("Leg" in bone or "Foot" in bone or "Toes" in bone):
            return "Boot"
        return "Suit"
    assign_regions(body, B, rule, {k: M[k] for k in ("Suit", "Skin", "Boot")})
    surf = Surface(body)
    head = head_mesh(P + "_Head", coll, Vector((0, -0.006, 1.645 * sz)))
    head.data.materials.append(M["Skin"])
    cloth = shirt_collar(P, coll, surf, M["Suit"], sz)
    plk = surface_patch(P + "_Placket", coll, surf, (((-0.011, 1.42), (0.011, 1.42)), ((-0.011, 0.9), (0.011, 0.9))), 2, 24, 0.0025)
    solidify(plk, 0.002)
    plk.data.materials.append(M["Seam"])
    cloth.append(plk)
    # Boot rims and soles
    for side, s in SIDES:
        an = B[side + "Foot"][0]
        rim = ring_band(P + "_BootRim", coll, [ring_axis(surf, Vector((an.x, an.y - 0.004, z)), (0, 0, 1), 0.003, 28) for z in (0.195, 0.212)])
        solidify(rim, 0.006)
        rim.data.materials.append(M["Boot"])
        cloth.append(rim)
    # "048" stencil on the back, projected onto the suit
    t = text_mesh(P + "_048", coll, "048", 0.13)
    t.data.transform(Matrix.Translation((0, 0.0, 1.255 * sz)) @ Matrix.Rotation(math.radians(180), 4, "Z") @ Matrix.Rotation(math.radians(90), 4, "X"))
    for v in t.data.vertices:
        hit = surf.back(v.co.x, v.co.z)
        v.co.y = hit.y + 0.0025 if hit else 0.11
    solidify(t, 0.0015)
    t.data.materials.append(M["Stencil"])
    cloth.append(t)
    sk = finish(P, rig, body, [head], cloth, coll)
    return rig, sk, B, pole


# ====================================================================== GUARD
def build_guard(coll):
    P, sz, w = "Guard", 1.05, 1.1
    B = joints(sz, w)
    rig = build_rig("RIG_" + P, B, coll)
    pole = fit_pole_angle(rig)
    prof = dict(
        torso=[(0.84, 0.11, 0.086, 0.012), (0.90, 0.17, 0.11, 0.012), (0.98, 0.166, 0.11, 0.01), (1.06, 0.16, 0.108, 0.006),
               (1.14, 0.168, 0.112, 0.0), (1.24, 0.186, 0.118, -0.004), (1.32, 0.196, 0.118, -0.002), (1.39, 0.182, 0.1, 0.004),
               (1.445, 0.08, 0.072, 0.006)],
        hip_z=0.90, shoulder_z=1.39, neck_r=(0.056, 0.058), shoulder_r=0.074, ua=(0.064, 0.054), fa=(0.054, 0.043),
        wrist=0.033, palm=(0.021, 0.046), finger=0.0115, thumb=0.0125,
        thigh=(0.1, 0.088, 0.068), calf=(0.068, 0.064, 0.05), foot=(0.05, 0.04), boot_top=None)
    body = body_graph(B, prof, sz).mesh(P + "_Body", coll)
    M = {"Skin": material("M_Guard_Skin", "#c6c2b9", 0.62),
         "Shirt": material("M_Guard_Shirt", "#1b2230", 0.85, tone=("#151a24", 12.0)),
         "Pants": material("M_Guard_Pants", "#121418", 0.85),
         "Shoe": material("M_Guard_Shoe", "#0b0c0d", 0.38),
         "Gear": material("M_Guard_Gear", "#0e0f11", 0.5),
         "Metal": material("M_Guard_Metal", "#6f757b", 0.4, metal=0.8),
         "Cap": material("M_Guard_Cap", "#101215", 0.7),
         "Hair": material("M_Guard_Hair", "#1e1a17", 0.9)}
    def rule(c, bone):
        if bone == "Head" or (bone == "Neck" and c.z > 1.492 * sz) or wrist_rule(B, c, bone):
            return "Skin"
        if c.z < 0.105 * sz and ("Leg" in bone or "Foot" in bone or "Toes" in bone):
            return "Shoe"
        if c.z < 0.99 * sz or "Leg" in bone:
            return "Pants"
        return "Shirt"
    assign_regions(body, B, rule, {k: M[k] for k in ("Shirt", "Skin", "Pants", "Shoe")})
    surf = Surface(body)
    hc = Vector((0, -0.006, 1.655 * sz))
    rx, ry, rz = 0.08, 0.1, 0.113
    head = head_mesh(P + "_Head", coll, hc, rx, ry, rz, jaw=0.2)
    head.data.materials.append(M["Skin"])
    heads = [head]
    # Cap: soft crown + brim pulled low over the eyes, button on top.
    bm = bmesh.new()
    g = ellipsoid(bm, hc + Vector((0, 0.004, rz * 0.12)), (rx * 1.12, ry * 1.08, rz * 1.0), u=32, v=20)
    bmesh.ops.delete(bm, geom=[v for v in g["verts"] if v.co.z < hc.z + rz * 0.12 - 0.001], context="VERTS")
    for v in bm.verts:
        if v.co.z > hc.z + rz * 1.0:
            v.co.z = hc.z + rz * 1.0 + (v.co.z - hc.z - rz * 1.0) * 0.5   # flatter top
    cap = new_obj(P + "_Cap", coll, bm)
    solidify(cap, 0.006)
    bm = bmesh.new()
    ellipsoid(bm, hc + Vector((0, -ry * 0.9, rz * 0.16)), (rx * 1.0, 0.08, 0.005), Matrix.Rotation(math.radians(16), 3, "X"), u=32, v=8)
    ellipsoid(bm, hc + Vector((0, 0.004, rz * 1.08)), (0.01, 0.01, 0.006), u=8, v=6)
    brim = new_obj(P + "_Brim", coll, bm)
    for o in (cap, brim):
        o.data.materials.append(M["Cap"])
        for p in o.data.polygons:
            p.use_smooth = True
    heads += [cap, brim]
    # Short hair showing under the cap at the back and sides.
    bm = bmesh.new()
    g = ellipsoid(bm, hc + Vector((0, 0.004, 0.0)), (rx * 1.04, ry * 1.05, rz * 1.0), u=32, v=24)
    bmesh.ops.delete(bm, geom=[v for v in g["verts"] if v.co.z > hc.z + rz * 0.2 or v.co.z < hc.z - rz * 0.4 or v.co.y < hc.y + ry * 0.15], context="VERTS")
    hair = new_obj(P + "_Hair", coll, bm)
    hair.data.materials.append(M["Hair"])
    for p in hair.data.polygons:
        p.use_smooth = True
    heads.append(hair)
    cloth = shirt_collar(P, coll, surf, M["Shirt"], sz)
    # Duty belt with buckle, pouches and a holster on the right hip.
    belt = ring_band(P + "_Belt", coll, [torso_ring(surf, z * sz, 0.005, 64) for z in (0.968, 1.012)])
    solidify(belt, 0.008)
    bm = bmesh.new()
    zf = 0.99 * sz
    fy = surf.front(0, zf).y
    rbox(bm, (0, fy - 0.014, zf), (0.05, 0.012, 0.038), bevel=0.003)
    buckle = new_obj(P + "_Buckle", coll, bm)
    buckle.data.materials.append(M["Metal"])
    bm = bmesh.new()
    for x in (0.075, -0.075, 0.13):
        hit = surf.front(x, zf)
        rbox(bm, (x, hit.y - 0.03, zf - 0.01), (0.05, 0.035, 0.06), bevel=0.006)
    for x, ang in ((0.17, 0), (-0.17, 0)):
        rbox(bm, (x * w, 0.035, zf - 0.015), (0.03, 0.06, 0.07), bevel=0.006)
    hx = -0.2 * w
    rbox(bm, (hx, -0.01, zf - 0.07), (0.04, 0.07, 0.15), Matrix.Rotation(math.radians(-6), 3, "Y"), bevel=0.008)   # holster
    rbox(bm, (hx + 0.004, -0.03, zf + 0.02), (0.03, 0.035, 0.05), bevel=0.006)                                     # grip
    gear = new_obj(P + "_Gear", coll, bm)
    for o in (belt, gear):
        o.data.materials.append(M["Gear"])
        for p in o.data.polygons:
            p.use_smooth = False
    cloth += [belt, buckle, gear]
    # Breast pockets and a badge on the left chest.
    for s in (1, -1):
        pk = surface_patch(P + "_Pocket", coll, surf, (((0.04 * s, 1.33 * sz), (0.11 * s, 1.33 * sz)), ((0.042 * s, 1.24 * sz), (0.108 * s, 1.24 * sz))), 4, 4, 0.004)
        solidify(pk, 0.006)
        pk.data.materials.append(M["Shirt"])
        cloth.append(pk)
    bm = bmesh.new()
    hit = surf.front(0.075 * w, 1.37 * sz)
    ellipsoid(bm, (0.075 * w, hit.y - 0.011, 1.37 * sz), (0.018, 0.004, 0.022), u=12, v=8)
    badge = new_obj(P + "_Badge", coll, bm)
    badge.data.materials.append(M["Metal"])
    cloth.append(badge)
    sk = finish(P, rig, body, heads, cloth, coll)
    # Flashlight in the right fist (separate prop on the hand bone, with a cold spot light).
    c, hd = palm_point(B, "Right", -1)
    bm = bmesh.new()
    cylinder(bm, c + Vector((0, 0.07, 0)), c + Vector((0, -0.1, 0)), 0.017, seg=16)
    cylinder(bm, c + Vector((0, -0.1, 0)), c + Vector((0, -0.15, 0)), 0.019, 0.029, seg=20)
    fl = new_obj("PROP_Guard_Flashlight", coll, bm)
    fl.data.materials.append(M["Gear"])
    bm = bmesh.new()
    cylinder(bm, c + Vector((0, -0.149, 0)), c + Vector((0, -0.153, 0)), 0.026, seg=20)
    lens = new_obj("PROP_Guard_FlashlightLens", coll, bm)
    lens.data.materials.append(material("M_Guard_Lens", "#e6eef5", 0.2, emission="#d6e4f0", strength=8.0))
    ld = bpy.data.lights.new("L_Guard_Flashlight", "SPOT")
    ld.energy, ld.spot_size, ld.spot_blend = 60.0, math.radians(34), 0.55
    ld.color = (0.8, 0.88, 1.0)
    try:
        ld.shadow_soft_size = 0.01
    except AttributeError:
        pass
    lo = bpy.data.objects.new("L_Guard_Flashlight", ld)
    coll.objects.link(lo)
    lo.location = c + Vector((0, -0.16, 0))
    lo.rotation_euler = (math.radians(-90), 0, 0)
    lens.parent = fl
    for o in (fl,):
        bone_parent(o, rig, "RightHand")
    lo.parent = fl
    lo.matrix_parent_inverse = fl.matrix_world.inverted()
    return rig, sk, B, pole


# ====================================================================== COOK
def build_cook(coll):
    P, sz, w = "Cook", 1.0, 1.12
    B = joints(sz, w)
    rig = build_rig("RIG_" + P, B, coll)
    pole = fit_pole_angle(rig)
    prof = dict(
        torso=[(0.84, 0.112, 0.088, 0.01), (0.90, 0.176, 0.114, 0.004), (0.98, 0.18, 0.124, -0.012), (1.06, 0.178, 0.132, -0.022),
               (1.14, 0.174, 0.128, -0.018), (1.24, 0.182, 0.12, -0.008), (1.32, 0.19, 0.116, -0.002), (1.39, 0.178, 0.1, 0.004),
               (1.445, 0.082, 0.074, 0.006)],
        hip_z=0.90, shoulder_z=1.39, neck_r=(0.058, 0.06), shoulder_r=0.074, ua=(0.064, 0.056), fa=(0.046, 0.036),
        wrist=0.032, palm=(0.021, 0.046), finger=0.0118, thumb=0.0128,
        thigh=(0.102, 0.09, 0.07), calf=(0.07, 0.066, 0.052), foot=(0.05, 0.04), boot_top=None)
    body = body_graph(B, prof, sz).mesh(P + "_Body", coll)
    M = {"Skin": material("M_Cook_Skin", "#c3bfb5", 0.62),
         "Shirt": material("M_Cook_Shirt", "#30353a", 0.88, tone=("#262a2e", 10.0)),
         "Pants": material("M_Cook_Pants", "#1d2023", 0.85),
         "Shoe": material("M_Cook_Shoe", "#33261d", 0.5),
         "Apron": material("M_Cook_Apron", "#bcb19a", 0.92, tone=("#8a7b62", 7.0)),
         "Metal": material("M_Cook_Metal", "#8d9399", 0.3, metal=0.85),
         "Wood": material("M_Cook_Wood", "#3b2b20", 0.7)}
    def rule(c, bone):
        if bone == "Head" or (bone == "Neck" and c.z > 1.492 * sz) or wrist_rule(B, c, bone):
            return "Skin"
        if "LowerArm" in bone:   # sleeves rolled to just below the elbow
            side = "Left" if bone.startswith("Left") else "Right"
            el, wr = B[side + "LowerArm"][0], B[side + "LowerArm"][1]
            if (c - el).dot((wr - el).normalized()) > 0.075:
                return "Skin"
        if c.z < 0.105 * sz and ("Leg" in bone or "Foot" in bone or "Toes" in bone):
            return "Shoe"
        if c.z < 0.985 * sz or "Leg" in bone:
            return "Pants"
        return "Shirt"
    assign_regions(body, B, rule, {k: M[k] for k in ("Shirt", "Skin", "Pants", "Shoe")})
    surf = Surface(body)
    head = head_mesh(P + "_Head", coll, Vector((0, -0.006, 1.645 * sz)), 0.08, 0.099, 0.111, jaw=0.18)
    head.data.materials.append(M["Skin"])
    cloth = shirt_collar(P, coll, surf, M["Shirt"], sz)
    # Rolled sleeve cuffs below the elbows.
    for side, s in SIDES:
        el, wr = B[side + "LowerArm"][0], B[side + "LowerArm"][1]
        d = (wr - el).normalized()
        rings = [ring_axis(surf, el + d * k, d, o, 28) for k, o in ((0.055, 0.004), (0.07, 0.012), (0.085, 0.004))]
        cf = ring_band(P + "_Cuff", coll, rings)
        solidify(cf, 0.005)
        cf.data.materials.append(M["Shirt"])
        cloth.append(cf)
    # Apron: bib follows the chest/belly, skirt hangs straight from the belly to the knees.
    rows, cols = 34, 14
    z_top, z_bot = 1.34 * sz, 0.5 * sz
    def half_w(z):
        if z > 1.12 * sz:
            return 0.09 + (0.165 - 0.09) * smooth((1.34 * sz - z) / (0.22 * sz))
        return 0.165 + 0.02 * (1.12 * sz - z) / (0.62 * sz)
    hang = {}
    bm = bmesh.new()
    grid = []
    for j in range(rows + 1):
        z = z_top + (z_bot - z_top) * j / rows
        hw = half_w(z)
        row = []
        for i in range(cols + 1):
            u = -1 + 2 * i / cols
            x = u * hw
            hit = surf.front(x, z)
            if z >= 1.06 * sz:
                y = (hit.y if hit else -0.12) - 0.008
                hang[i] = min(hang.get(i, 0.0), y)
            else:
                base = hang.get(i, -0.14)
                y = min(base, (hit.y - 0.008) if hit else base)
                y -= 0.006 * (1.06 * sz - z)   # slight flare
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for j in range(rows):
        for i in range(cols):
            bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    tl, tr = grid[0][0].co.copy(), grid[0][cols].co.copy()
    apron = new_obj(P + "_Apron", coll, bm)
    solidify(apron, 0.004, -1.0)
    # Neck strap, waist ties and a bow at the back.
    bm = bmesh.new()
    strap = [tr, tr + Vector((0.0, 0.0, 0.05)), Vector((tr.x * 0.85, -0.02, 1.455 * sz)), Vector((tr.x * 0.7, 0.04, 1.475 * sz)),
             Vector((0, 0.066, 1.47 * sz)), Vector((tl.x * 0.7, 0.04, 1.475 * sz)), Vector((tl.x * 0.85, -0.02, 1.455 * sz)), tl + Vector((0, 0, 0.05)), tl]
    tube_path(bm, strap, (0.008, 0.004), 8)
    bow = surf.back(0, 1.04 * sz) + Vector((0, 0.012, 0))
    for s in (1, -1):
        ellipsoid(bm, bow + Vector((0.03 * s, 0.004, 0.004)), (0.03, 0.008, 0.016), Matrix.Rotation(math.radians(15 * s), 3, "Y"))
        tube_path(bm, [bow + Vector((0.006 * s, 0.004, 0)), bow + Vector((0.02 * s, 0.008, -0.05)), bow + Vector((0.03 * s, 0.01, -0.12))], (0.009, 0.003), 8)
    ellipsoid(bm, bow + Vector((0, 0.006, 0)), (0.012, 0.01, 0.014))
    ties = new_obj(P + "_ApronTies", coll, bm)
    tie_band = ring_band(P + "_ApronBand", coll, [torso_ring(surf, z * sz, 0.004, 64) for z in (1.03, 1.05)])
    solidify(tie_band, 0.003)
    for o in (apron, ties, tie_band):
        o.data.materials.append(M["Apron"])
        for p in o.data.polygons:
            p.use_smooth = True
    sk_parts = cloth + [ties, tie_band]
    miss = skin_auto(body, rig)
    limit_weights(body)
    for o in sk_parts:
        transfer_weights(body, o)
    # Apron skirt: mostly hips, a little of each thigh so it sways with the legs without tearing.
    transfer_weights(body, apron)
    gh = apron.vertex_groups.get("Hips") or apron.vertex_groups.new(name="Hips")
    gL = apron.vertex_groups.get("LeftUpperLeg") or apron.vertex_groups.new(name="LeftUpperLeg")
    gR = apron.vertex_groups.get("RightUpperLeg") or apron.vertex_groups.new(name="RightUpperLeg")
    for v in apron.data.vertices:
        k = smooth((1.02 * sz - v.co.z) / (0.12 * sz))
        if k <= 0:
            continue
        for g in apron.vertex_groups:
            try:
                wv = g.weight(v.index)
            except RuntimeError:
                continue
            g.add([v.index], wv * (1 - k), "REPLACE")
        drop = smooth((0.95 * sz - v.co.z) / (0.4 * sz))
        legw = 0.12 + 0.22 * drop
        sl = 0.5 + 0.5 * max(-1.0, min(1.0, v.co.x / 0.12))
        gh.add([v.index], k * (1 - legw), "ADD")
        gL.add([v.index], k * legw * sl, "ADD")
        gR.add([v.index], k * legw * (1 - sl), "ADD")
    rigid_weights(head, "Head")
    sk = join([body, head, apron] + sk_parts, "SK_" + P)
    limit_weights(sk)
    tris = sum(len(p.vertices) - 2 for p in sk.data.polygons)
    print("%s: %d verts, %d tris, unweighted body verts %d" % (P, len(sk.data.vertices), tris, miss))
    # Props in the right fist: ladle (stir) and knife (chop).
    c, hd = palm_point(B, "Right", -1)
    bm = bmesh.new()
    # handle leaves the fist on the little-finger side, so it points down when the forearm is level
    cylinder(bm, c + Vector((0, -0.04, 0)), c + Vector((0, 0.27, 0)), 0.007, seg=10)
    g = ellipsoid(bm, c + Vector((0, 0.29, 0.0)), (0.042, 0.03, 0.042), u=16, v=10)
    bmesh.ops.delete(bm, geom=[v for v in g["verts"] if v.co.y > c.y + 0.29 + 0.001], context="VERTS")
    ladle = new_obj("PROP_Cook_Ladle", coll, bm)
    solidify(ladle, 0.003)
    ladle.data.materials.append(M["Metal"])
    bm = bmesh.new()
    R = Matrix((Vector((1, 0, 0)), Vector((0, -1, 0)), hd)).transposed()   # columns: x, forward, down-hand
    rbox(bm, c + Vector((0, -0.01, 0)), (0.02, 0.11, 0.026), bevel=0.006)
    knife_h = new_obj("PROP_Cook_KnifeHandle", coll, bm)
    knife_h.data.materials.append(M["Wood"])
    bm = bmesh.new()
    rbox(bm, c + Vector((0, -0.15, 0.006)), (0.002, 0.18, 0.045), bevel=0.0)
    blade = new_obj("PROP_Cook_Knife", coll, bm)
    blade.data.materials.append(M["Metal"])
    knife_h.parent = blade
    knife_h.matrix_parent_inverse = blade.matrix_world.inverted()
    for o in (ladle, blade):
        bone_parent(o, rig, "RightHand")
    for o in (blade, knife_h):
        o.hide_set(True) if o.name in bpy.context.view_layer.objects else None
        o.hide_render = True
    return rig, sk, B, pole
