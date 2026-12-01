# Procedural, parameterised clips (30 fps, in place: root motion off, like the project's Mixamo set).
# A pose is a dict of a few readable parameters (degrees, metres); apply_pose turns it into bone rotations.
# Cycles are functions of t in [0, 1); one-shots are lists of key poses. Tweak numbers here and rebuild.
import bpy, math, copy
from mathutils import Vector, Quaternion
from kit import Poser, smooth

TAU = 2 * math.pi
FINGERS = ("Index", "Middle", "Ring", "Little")


def euler_q(pitch, yaw, roll):
    """pitch + = lean/nod forward, yaw + = turn to the character's left, roll + = tilt to the left."""
    return (Quaternion((0, 0, 1), math.radians(yaw)) @ Quaternion((0, 1, 0), math.radians(roll))
            @ Quaternion((1, 0, 0), math.radians(pitch)))


def arm(lower=28, swing=0, cross=0, twist=0, elbow=12, wrist=(0, 0, 0), hand_twist=0, fingers=18, thumb=10, shrug=0, clav_fwd=0):
    return dict(lower=lower, swing=swing, cross=cross, twist=twist, elbow=elbow, wrist=wrist, hand_twist=hand_twist,
                fingers=fingers, thumb=thumb, shrug=shrug, clav_fwd=clav_fwd)


def base(feet_out=0.0):
    return dict(hips_loc=(0, 0, 0), hips=(0, 0, 0), spine=(0, 0, 0), head=(0, 0, 0),
                L=arm(), R=arm(), Lfoot=(feet_out, 0, 0, 0, 0), Rfoot=(-feet_out, 0, 0, 0, 0))


class Animator:
    def __init__(self, rig):
        self.rig = rig
        self.po = Poser(rig)
        bones = rig.data.bones
        self.leg = {}
        for s in ("Left", "Right"):
            hip, knee, ank = bones[s + "UpperLeg"].head_local, bones[s + "LowerLeg"].head_local, bones[s + "Foot"].head_local
            self.leg[s] = (hip.copy(), ank.copy(), ((knee - hip).length + (ank - knee).length) * 0.985)

    # ---------------------------------------------------------------- pose -> bones
    def apply(self, p):
        po = self.po
        po.set_loc("Hips", p["hips_loc"])
        po.set_rot("Hips", euler_q(*p["hips"]))
        sp = p["spine"]
        for b, k in (("Spine", 0.3), ("Chest", 0.35), ("UpperChest", 0.35)):
            po.set_rot(b, euler_q(sp[0] * k, sp[1] * k, sp[2] * k))
        hd = p["head"]
        for b, k in (("Neck", 0.4), ("Head", 0.6)):
            po.set_rot(b, euler_q(hd[0] * k, hd[1] * k, hd[2] * k))
        for S, side, s in (("L", "Left", 1), ("R", "Right", -1)):
            a = p[S]
            po.set_rot(side + "Shoulder", po.bend(side + "Shoulder", (0, 0, 1), a["shrug"]) @ po.bend(side + "Shoulder", (0, -1, 0), a["clav_fwd"]))
            q = (Quaternion((0, 0, 1), math.radians(-s * a["cross"])) @ Quaternion((1, 0, 0), math.radians(-a["swing"]))
                 @ Quaternion((0, s, 0), math.radians(a["lower"])) @ po.twist(side + "UpperArm", a["twist"] * s))
            po.set_rot(side + "UpperArm", q)
            po.set_rot(side + "LowerArm", po.bend(side + "LowerArm", (0, -1, 0), a["elbow"]))
            po.set_rot(side + "Hand", euler_q(*a["wrist"]) @ po.twist(side + "Hand", a["hand_twist"] * s))
            palm = Vector((-s, 0, 0))
            for f in FINGERS:
                for seg, k in (("Proximal", 1.0), ("Intermediate", 1.15), ("Distal", 0.8)):
                    b = side + f + seg
                    po.set_rot(b, po.bend(b, palm, a["fingers"] * k))
            for seg, k in (("Proximal", 0.6), ("Intermediate", 0.8), ("Distal", 0.8)):
                b = side + "Thumb" + seg
                po.set_rot(b, po.bend(b, (-s * 0.7, 0.7, 0), a["thumb"] * k))
            fx, fy, fz, pitch, toes = p[S + "foot"]
            po.set_loc(side + "FootIK", (fx, fy, fz))
            po.set_rot(side + "FootIK", po.bend(side + "FootIK", (0, 0, 1), pitch))
            po.set_rot(side + "Toes", po.bend(side + "Toes", (0, 0, 1), toes))

    def limit_hips(self, p):
        """Lower the hips if a planted foot would over-stretch the leg (keeps the IK from popping)."""
        hx, hy, hz = p["hips_loc"]
        zmax = hz
        for S, side in (("L", "Left"), ("R", "Right")):
            hip, ank, L = self.leg[side]
            f = p[S + "foot"]
            t = ank + Vector(f[:3])
            dx, dy = t.x - (hip.x + hx), t.y - (hip.y + hy)
            h2 = L * L - dx * dx - dy * dy
            if h2 > 0:
                zmax = min(zmax, t.z + math.sqrt(h2) - hip.z)
        p["hips_loc"] = (hx, hy, zmax)
        return p

    def key(self, frame):
        for pb in self.rig.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=frame, group=pb.name)
            if pb.name in ("Hips", "LeftFootIK", "RightFootIK"):
                pb.keyframe_insert("location", frame=frame, group=pb.name)

    # ---------------------------------------------------------------- clips
    def _new_action(self, name, n, cyclic):
        ad = self.rig.animation_data or self.rig.animation_data_create()
        act = bpy.data.actions.new(name)
        act.use_fake_user = True
        ad.action = act
        act.use_frame_range = True
        act.frame_start, act.frame_end = 0, n
        act.use_cyclic = cyclic
        self.po.last = {}
        return act

    def _finish(self, act, cyclic):
        for fc in fcurves(act, self.rig):
            for kp in fc.keyframe_points:
                kp.interpolation = "BEZIER"
                kp.handle_left_type = kp.handle_right_type = "AUTO_CLAMPED"
            if cyclic:
                fc.modifiers.new("CYCLES")
            fc.update()
        ad = self.rig.animation_data
        tr = ad.nla_tracks.new()
        tr.name = act.name
        st = tr.strips.new(act.name, 0, act)
        tr.mute = True
        ad.action = None
        return act

    def cycle(self, name, n, fn, step=2, limit=True):
        act = self._new_action(name, n, True)
        for f in list(range(0, n, step)) + [n]:
            p = fn((f % n) / n)
            if limit:
                p = self.limit_hips(p)
            self.apply(p)
            self.key(f)
        return self._finish(act, True)

    def oneshot(self, name, keys, limit=False):
        n = keys[-1][0]
        act = self._new_action(name, n, False)
        for f, p in keys:
            if limit:
                p = self.limit_hips(p)
            self.apply(p)
            self.key(f)
        return self._finish(act, False)


def fcurves(act, rig):
    try:
        return list(act.fcurves)
    except AttributeError:
        out = []
        for layer in act.layers:
            for strip in layer.strips:
                for cb in strip.channelbags:
                    out += list(cb.fcurves)
        return out


# ---------------------------------------------------------------- gait
def gait(p, stride, stance, lift, heel=25.0, strike=12.0, kick=0.0, center=0.0, roll=0.115):
    """Foot offset (y, z, pitch, toes) for an in-place cycle. Stance: the planted foot slides back at constant
    speed (ground speed); swing: lifts and arcs forward. pitch + = toe up."""
    p %= 1.0
    zh = lambda deg: roll * math.sin(math.radians(-deg)) if deg < 0 else 0.03 * math.sin(math.radians(deg))
    if p < stance:
        u = p / stance
        y = -stride / 2 + stride * u + center
        pitch = strike * (1 - smooth(u / 0.18)) if strike else 0.0
        if u > 0.6:
            pitch = -heel * smooth((u - 0.6) / 0.4)
        return y, zh(pitch), pitch, (-pitch if pitch < 0 else 0.0)
    q = (p - stance) / (1 - stance)
    y = stride / 2 - stride * smooth(q) + kick * math.sin(math.pi * min(1.0, q * 1.4)) * (1 - q) + center
    pitch = -heel + (heel + strike) * smooth(q * 1.15)
    z = zh(-heel) * (1 - q) + zh(strike) * q + lift * math.sin(math.pi * q) ** 1.3
    toes = heel * (1 - smooth(q * 2.5)) * 0.7
    return y, z, pitch, toes


def walk_cycle(t, stride, stance, lift, out=0.0, bob=0.016, drop=0.03, sway=0.02, yaw=6, roll=4, lean=3,
               spine_yaw=7, arm_swing=22, arm_lower=28, elbow=14, fingers=20, heel=25, strike=12, kick=0.0, center=0.0):
    p = base()
    c = math.cos(TAU * t)
    cs = math.cos(TAU * (t - 0.3))
    p["hips_loc"] = (sway * cs, 0, -drop - bob * math.cos(2 * TAU * (t - 0.08)))
    p["hips"] = (lean, -yaw * c, -roll * cs)
    p["spine"] = (lean * 0.8, spine_yaw * c, roll * 0.7 * cs)
    p["head"] = (-lean * 1.6, -(spine_yaw - yaw) * c, -roll * 0.3 * cs)
    for S, s, ph in (("L", 1, 0.0), ("R", -1, 0.5)):
        y, z, pitch, toes = gait(t + ph, stride, stance, lift, heel, strike, kick, center)
        p[S + "foot"] = (out * s, y, z, pitch, toes)
        sw = -arm_swing * math.cos(TAU * (t + ph))
        p[S] = arm(lower=arm_lower, swing=sw, elbow=elbow + 0.45 * max(0.0, sw), fingers=fingers, thumb=12)
    return p


# ====================================================================== PRISONER
def prisoner_idle(t):
    p = base()
    br = math.sin(2 * TAU * t)
    p["hips_loc"] = (0.012 * math.sin(TAU * t), 0, -0.012)
    p["hips"] = (2, 2 * math.sin(TAU * t), 1.5 * math.sin(TAU * t))
    p["spine"] = (6 + 1.2 * br, -1.5 * math.sin(TAU * t), -1.2 * math.sin(TAU * t))
    p["head"] = (-2 + 2 * br, 14 * math.sin(TAU * t) ** 3, 0)          # nervous glance left / right
    for S, s in (("L", 1), ("R", -1)):
        p[S] = arm(lower=29, swing=2, elbow=16 + 2 * br, fingers=24, thumb=12, shrug=3 + 1.5 * br)
    p["Lfoot"] = (0.01, -0.03, 0, 0, 0)
    p["Rfoot"] = (-0.01, 0.04, 0, 0, 0)
    return p


def prisoner_walk(t):
    return walk_cycle(t, stride=0.56, stance=0.62, lift=0.075, drop=0.018, lean=4)


def prisoner_run(t):
    # Art bible: torso 12-15 deg forward, head holds the horizon, arms ~90 deg close to the body, short quick steps, knees high.
    p = walk_cycle(t, stride=0.7, stance=0.36, lift=0.2, bob=0.03, drop=0.065, sway=0.012, yaw=9, roll=3, lean=8,
                   spine_yaw=11, heel=35, strike=0, kick=0.22, center=0.08)
    p["hips_loc"] = (p["hips_loc"][0], 0, -0.065 - 0.03 * math.cos(2 * TAU * (t - 0.18)))
    p["spine"] = (10, p["spine"][1], 0)
    p["head"] = (-16, p["head"][1], 0)
    for S, ph in (("L", 0.0), ("R", 0.5)):
        sw = -38 * math.cos(TAU * (t + ph)) + 4
        p[S] = arm(lower=33, swing=sw, cross=6, elbow=88 + 0.3 * max(0.0, sw), fingers=78, thumb=45, shrug=4)
    return p


def prisoner_sneak(t):
    p = walk_cycle(t, stride=0.44, stance=0.68, lift=0.06, out=0.025, bob=0.012, drop=0.22, sway=0.025, yaw=5, roll=3,
                   lean=22, spine_yaw=5, heel=18, strike=8)
    p["spine"] = (18, p["spine"][1], p["spine"][2])
    p["head"] = (-22, p["head"][1], 0)
    for S, ph in (("L", 0.0), ("R", 0.5)):
        sw = 22 - 9 * math.cos(TAU * (t + ph))
        p[S] = arm(lower=22, swing=sw, cross=4, elbow=38, fingers=32, thumb=18, shrug=6)
    return p


def prisoner_jump_keys():
    def P(hz, hy=0.0, hp=0.0, sp=0.0, hd=0.0, asw=0.0, alow=28, ael=14, afing=20, lf=(0, 0, 0, 0, 0), rf=(0, 0, 0, 0, 0)):
        p = base()
        p["hips_loc"], p["hips"], p["spine"], p["head"] = (0, hy, hz), (hp, 0, 0), (sp, 0, 0), (hd, 0, 0)
        p["L"] = arm(lower=alow, swing=asw, elbow=ael, fingers=afing, thumb=afing * 0.5)
        p["R"] = arm(lower=alow, swing=asw, elbow=ael, fingers=afing, thumb=afing * 0.5)
        p["Lfoot"], p["Rfoot"] = lf, rf
        return p
    stand = P(-0.01)
    crouch = P(-0.22, 0.03, 24, 16, -26, asw=-48, alow=24, ael=22)
    push = P(0.03, -0.02, 6, 0, -6, asw=125, alow=24, ael=30, lf=(0, 0, 0.066, -35, 35), rf=(0, 0, 0.066, -35, 35))
    takeoff = P(0.24, -0.02, 2, -4, -6, asw=165, alow=20, ael=40, afing=70, lf=(0, 0.02, 0.22, -38, 0), rf=(0, 0.03, 0.22, -38, 0))
    apex = P(0.42, 0.0, -4, -6, -10, asw=168, alow=8, ael=72, afing=85, lf=(0, -0.14, 0.66, -12, 0), rf=(0, 0.08, 0.48, -32, 0))
    prel = P(0.14, 0.0, 6, 2, -4, asw=95, alow=14, ael=30, afing=50, lf=(0, -0.02, 0.1, -15, 0), rf=(0, 0.02, 0.1, -15, 0))
    contact = P(-0.05, 0.0, 10, 6, -8, asw=60, alow=18, ael=26, afing=40)
    absorb = P(-0.25, 0.03, 28, 14, -26, asw=34, alow=20, ael=34, afing=30)
    settle = P(-0.06, 0.01, 8, 6, -6, asw=8, alow=26, ael=18)
    return [(0, stand), (8, crouch), (13, push), (16, takeoff), (22, apex), (29, prel), (32, contact), (37, absorb), (44, settle), (52, stand)]


# ====================================================================== GUARD
def guard_idle(t):
    p = base(0.03)
    br = math.sin(2 * TAU * t)
    p["hips_loc"] = (0.01 * math.sin(TAU * t), 0, -0.015)
    p["hips"] = (1, 3 * math.sin(TAU * t), 1.2 * math.sin(TAU * t))
    p["spine"] = (1 + 1.0 * br, 6 * math.sin(TAU * t), 0)
    p["head"] = (2, 16 * math.sin(TAU * t + 0.6), 0)                    # slow scan
    p["L"] = arm(lower=27, swing=0, elbow=15, fingers=25, thumb=12, shrug=br)
    p["R"] = arm(lower=24, swing=12, elbow=42, wrist=(62, 0, 0), fingers=88, thumb=50, shrug=br)   # flashlight forward-down
    return p


def guard_patrol(t):
    p = walk_cycle(t, stride=0.6, stance=0.63, lift=0.065, out=0.02, bob=0.02, drop=0.035, sway=0.022, yaw=5, roll=3, lean=4,
                   spine_yaw=6, arm_swing=18, arm_lower=26, elbow=14, fingers=24, heel=22, strike=10)
    p["R"] = arm(lower=24, swing=22 + 3 * math.cos(TAU * t), elbow=30, wrist=(58, 0, 0), fingers=88, thumb=50)
    p["head"] = (p["head"][0], p["head"][1] + 10 * math.sin(TAU * t * 0.5) ** 3, 0)
    return p


def guard_alert(t):
    p = base()
    sw = math.sin(TAU * t)
    p["hips_loc"] = (0.0, 0.0, -0.09)
    p["hips"] = (8, 6 * sw, 0)
    p["spine"] = (10, 16 * sw, 0)
    p["head"] = (-12, 8 * math.sin(TAU * t - 0.4), 0)
    p["R"] = arm(lower=34, swing=78, cross=16, elbow=14, wrist=(80, 0, 0), fingers=88, thumb=50, clav_fwd=6)
    p["L"] = arm(lower=40, swing=70, cross=30, elbow=34, wrist=(30, 0, 0), fingers=55, thumb=30, clav_fwd=8)
    p["Lfoot"] = (0.04, -0.17, 0, 0, 0)
    p["Rfoot"] = (-0.05, 0.2, 0, 0, 0)
    return p


# ====================================================================== COOK
def cook_idle(t):
    p = base(0.035)
    br = math.sin(2 * TAU * t)
    p["hips_loc"] = (0.014 * math.sin(TAU * t), 0, -0.012)
    p["hips"] = (-2, 2 * math.sin(TAU * t), 2 * math.sin(TAU * t))
    p["spine"] = (-1 + 1.6 * br, -2 * math.sin(TAU * t), -1.5 * math.sin(TAU * t))
    p["head"] = (6 + br, 6 * math.sin(TAU * t + 1.0), 0)
    for S in ("L", "R"):
        p[S] = arm(lower=23, swing=3, elbow=20 + 2 * br, fingers=26, thumb=12, shrug=1.5 * br)
    return p


def cook_walk(t):
    return walk_cycle(t, stride=0.54, stance=0.64, lift=0.055, out=0.035, bob=0.016, drop=0.03, sway=0.032, yaw=5, roll=5,
                      lean=-1, spine_yaw=5, arm_swing=16, arm_lower=21, elbow=20, fingers=26, heel=18, strike=8)


def cook_stir(t):
    p = base(0.035)
    c, s = math.cos(TAU * t), math.sin(TAU * t)
    p["hips_loc"] = (0.006 * c, 0, -0.02)
    p["hips"] = (6, 2 * s, 0)
    p["spine"] = (10 + 1.5 * s, 3 * s, 1.5 * c)
    p["head"] = (18, -2 * s, 0)
    p["R"] = arm(lower=30, swing=36 + 9 * s, cross=12 + 9 * c, elbow=56 - 6 * s, wrist=(0, 0, 0), fingers=86, thumb=50, clav_fwd=4)
    p["L"] = arm(lower=32, swing=32, cross=6, elbow=52, fingers=60, thumb=35, clav_fwd=3)
    p["Lfoot"] = (0.055, -0.05, 0, 0, 0)
    p["Rfoot"] = (-0.015, 0.05, 0, 0, 0)
    return p


def cook_chop(t):
    p = base(0.035)
    # fast drop (0-0.18), short hold on the board, slower lift with the wrist cocking back
    if t < 0.18:
        up = 1 - smooth(t / 0.18)
    elif t < 0.32:
        up = 0.0
    else:
        up = smooth((t - 0.32) / 0.68)
    p["hips_loc"] = (0, 0, -0.025 - 0.006 * (1 - up))
    p["hips"] = (8, -2, 0)
    p["spine"] = (16 + 2 * (1 - up), -4, 0)
    p["head"] = (22, -5, 0)
    p["R"] = arm(lower=32, swing=26 + 6 * up, cross=12, elbow=72 + 32 * up, wrist=(-18 * up + 8, 0, 0), hand_twist=80,
                 fingers=88, thumb=50, clav_fwd=4)
    p["L"] = arm(lower=40, swing=40, cross=18, elbow=74, wrist=(18, 0, 0), hand_twist=60, fingers=48, thumb=30, clav_fwd=4)
    p["Lfoot"] = (0.055, -0.04, 0, 0, 0)
    p["Rfoot"] = (-0.015, 0.05, 0, 0, 0)
    return p


CLIPS = {
    "Prisoner": [("cycle", "AN_Prisoner_Idle", 96, prisoner_idle, 4), ("cycle", "AN_Prisoner_Walk", 32, prisoner_walk, 2),
                 ("cycle", "AN_Prisoner_Run", 20, prisoner_run, 1), ("cycle", "AN_Prisoner_Sneak", 44, prisoner_sneak, 2),
                 ("oneshot", "AN_Prisoner_Jump", None, prisoner_jump_keys, None)],
    "Guard": [("cycle", "AN_Guard_Idle", 96, guard_idle, 4), ("cycle", "AN_Guard_Patrol", 36, guard_patrol, 2),
              ("cycle", "AN_Guard_Alert", 72, guard_alert, 3)],
    "Cook": [("cycle", "AN_Cook_Idle", 96, cook_idle, 4), ("cycle", "AN_Cook_Walk", 36, cook_walk, 2),
             ("cycle", "AN_Cook_Stir", 48, cook_stir, 2), ("cycle", "AN_Cook_Chop", 24, cook_chop, 1)],
}


def build_clips(char, rig):
    an = Animator(rig)
    acts = []
    for kind, name, n, fn, step in CLIPS[char]:
        old = bpy.data.actions.get(name)
        if old:
            bpy.data.actions.remove(old)
        if kind == "cycle":
            acts.append(an.cycle(name, n, fn, step))
        else:
            acts.append(an.oneshot(name, fn()))
        print("  clip", name, "frames", int(acts[-1].frame_end))
    an.po.reset()
    return acts
