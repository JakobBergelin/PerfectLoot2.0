"""Perfect Loot common enemies for Blender (5.x): Skeleton, Zombie, Spider, training Dummy, the Brightwater creatures and
the Tidewrack Dunes beach creatures (Tank Turtle, Sand Worm).

Rigid parts on a small rig (pl_rig) with Idle/Move/Attack/Hit/Death clips (the Dummy only Idle and Hit). Bodies follow
the style guide: chunky, readable silhouettes, lighter than the floors and in hues the floors lack.
Front is -Y (Unity +Z), left is +X, feet at z = 0.

Usage inside Blender:
    import pl_enemies as E
    arm, mesh = E.build("Skeleton", collection)
    E.export(arm, mesh, fbx_path)
"""
import math
import bpy
from mathutils import Vector
import pl_blender as B
import pl_rig as R
from pl_player_equipment import join, box, taper

BUILDERS = {}


def enemy(fn):
    BUILDERS[fn.__name__] = fn
    return fn


def mats():
    return {
        "bone": B.mat("EN_Bone", "#E2D8BE"),
        "bone_dark": B.mat("EN_BoneDark", "#8A7E6A"),
        "rags": B.mat("CT_Cloth", "#6E2A44"),
        "iron": B.mat("CT_Iron", "#5A5E68"),
        "eye": B.mat("CT_GhostEye", "#E8F0F8", emit="#C8E0FF"),
        "skin": B.mat("EN_ZombieSkin", "#7E9A68"),
        "flesh": B.mat("EN_ZombieFlesh", "#5A3A44"),
        "shirt": B.mat("EN_ZombieRags", "#8A7A62"),
        "chitin": B.mat("EN_SpiderChitin", "#8E6A5A"),
        "mark": B.mat("EN_SpiderMark", "#C8447E", emit="#FF5FA8", strength=1.0),
        "burlap": B.mat("EN_Burlap", "#B89A6A"),
        "straw": B.mat("EN_Straw", "#D8C07A"),
        "wood": B.mat("CT_Wood", "#5C3E30"),
        "dark": B.mat("CT_DarkStone", "#3E3A4C"),
    }


def assemble(name, coll, bones, parts):
    """parts: [(object, bone)]. Rigs them on bones (pl_rig) with each part on the bone it was listed with."""
    centres = [((sum((o.matrix_world @ Vector(c) for c in o.bound_box), Vector()) / 8), bone) for o, bone in parts]
    src = join([o for o, _ in parts], name + "_Src", coll)

    def classify(c, s, m):
        return min(centres, key=lambda e: (e[0] - Vector(c)).length)[1]

    arm, mesh, counts = R.build(src, name + "_Rig", coll, bones, classify)
    bpy.data.objects.remove(src, do_unlink=True)
    mesh.name = mesh.data.name = name + "_Animated"
    return arm, mesh, counts


def build(name, coll):
    prefixes = (name + "_", "EN_" + name + "_")     # Objects and clips are named EN_<name>_...
    for o in list(coll.objects):
        if o.name.startswith(prefixes): bpy.data.objects.remove(o, do_unlink=True)
    for a in [a for a in bpy.data.actions if a.name.startswith(prefixes)]: bpy.data.actions.remove(a)
    return BUILDERS[name](coll, mats())


def export(arm, mesh, path):
    R.export(arm, mesh, path)


HUMANOID = {
    "root": ((0, 0, 0), None),
    "hips": ((0, 0, 0.9), "root"),
    "leg_L": ((0.14, 0, 0.88), "hips"),
    "leg_R": ((-0.14, 0, 0.88), "hips"),
    "spine": ((0, 0, 1.0), "hips"),
    "head": ((0, -0.05, 1.55), "spine"),
    "arm_L": ((0.34, 0, 1.45), "spine"),
    "arm_R": ((-0.34, 0, 1.45), "spine"),
}


@enemy
def Skeleton(coll, M):
    """Fast and frail: a big grinning skull, chunky rib bars, a rusty blade and a scrap of wine loincloth."""
    P = []
    for s in (1, -1):
        x = 0.14 * s
        P += [(box((x, 0, 0.62), (0.09, 0.09, 0.46), M["bone"]), f"leg_{'L' if s > 0 else 'R'}"),
              (box((x, 0, 0.36), (0.13, 0.12, 0.1), M["bone_dark"]), f"leg_{'L' if s > 0 else 'R'}"),
              (box((x, 0, 0.18), (0.08, 0.08, 0.3), M["bone"]), f"leg_{'L' if s > 0 else 'R'}"),
              (box((x, -0.06, 0.04), (0.14, 0.24, 0.08), M["bone"]), f"leg_{'L' if s > 0 else 'R'}")]
        a = f"arm_{'L' if s > 0 else 'R'}"
        P += [(box((0.36 * s, -0.02, 1.25), (0.08, 0.08, 0.38), M["bone"]), a),
              (box((0.37 * s, -0.08, 0.96), (0.07, 0.07, 0.28), M["bone"]), a),
              (box((0.37 * s, -0.12, 0.78), (0.13, 0.14, 0.13), M["bone"]), a)]
    P.append((box((0, 0, 0.92), (0.34, 0.18, 0.12), M["bone_dark"]), "hips"))                        # pelvis
    P.append((box((0, -0.11, 0.8), (0.24, 0.04, 0.24), M["rags"], rot=(6, 0, 0)), "hips"))            # loincloth
    P.append((box((0, 0.02, 1.2), (0.07, 0.07, 0.42), M["bone_dark"]), "spine"))                      # spine
    for i, z in enumerate((1.08, 1.18, 1.28, 1.38)):
        P.append((box((0, -0.02, z), (0.44 - i * 0.02 if i < 3 else 0.42, 0.26, 0.05), M["bone"]), "spine"))  # ribs
    P.append((box((0, 0, 1.46), (0.6, 0.18, 0.07), M["bone"]), "spine"))                              # collarbones
    skull = box((0, -0.04, 1.72), (0.34, 0.36, 0.3), M["bone"], bevel=0.05)
    jaw = box((0, -0.1, 1.55), (0.26, 0.22, 0.08), M["bone"], bevel=0.02)
    P += [(skull, "head"), (jaw, "head")]
    for s in (1, -1):
        P.append((box((0.08 * s, -0.22, 1.74), (0.09, 0.03, 0.08), M["eye"], bevel=0), "head"))
    P.append((box((0, -0.225, 1.64), (0.05, 0.02, 0.05), M["dark"], bevel=0), "head"))
    blade = box((-0.37, -0.42, 0.8), (0.05, 0.6, 0.12), M["iron"], bevel=0.01, rot=(-10, 0, 0))       # rusty sword
    guard = box((-0.37, -0.14, 0.78), (0.08, 0.05, 0.24), M["iron"])
    P += [(blade, "arm_R"), (guard, "arm_R")]
    arm, mesh, counts = assemble("EN_Skeleton", coll, HUMANOID, P)
    humanoid_clips(arm, "EN_Skeleton", speed=1.3, hunch=4)
    return arm, mesh


@enemy
def Zombie(coll, M):
    """Slow and heavy: hunched, one long arm reaching out, torn shirt, a sagging head."""
    P = []
    for s in (1, -1):
        leg = f"leg_{'L' if s > 0 else 'R'}"
        P += [(taper(box((0.15 * s, 0, 0.5), (0.2, 0.21, 0.64), M["shirt"]), 0.85), leg),
              (box((0.15 * s, -0.04, 0.08), (0.22, 0.3, 0.16), M["skin"], bevel=0.03), leg)]
    P.append((box((0, 0.02, 0.9), (0.44, 0.28, 0.2), M["shirt"]), "hips"))
    torso = taper(box((0, 0.04, 1.22), (0.56, 0.36, 0.48), M["shirt"], bevel=0.03), 1.15)
    P.append((torso, "spine"))
    P.append((box((0.06, -0.15, 1.2), (0.2, 0.08, 0.2), M["flesh"]), "spine"))                        # torn-open belly
    P.append((box((0.06, -0.19, 1.2), (0.16, 0.02, 0.03), M["bone"], bevel=0), "spine"))              # ribs showing
    P.append((box((0.06, -0.19, 1.26), (0.16, 0.02, 0.03), M["bone"], bevel=0), "spine"))
    P.append((box((0, 0.02, 1.47), (0.66, 0.32, 0.12), M["shirt"]), "spine"))
    head = box((0.03, -0.12, 1.66), (0.32, 0.32, 0.34), M["skin"], bevel=0.05)
    P.append((head, "head"))
    P.append((box((0.03, -0.27, 1.56), (0.22, 0.06, 0.07), M["flesh"]), "head"))                      # slack jaw
    for s in (1, -1):
        P.append((box((0.03 + 0.08 * s, -0.285, 1.7), (0.08, 0.03, 0.06), M["eye"], bevel=0), "head"))
    # Left arm reaching forward, right arm hanging
    P += [(box((0.38, -0.25, 1.38), (0.13, 0.5, 0.13), M["shirt"]), "arm_L"),
          (box((0.39, -0.58, 1.34), (0.11, 0.3, 0.1), M["skin"]), "arm_L"),
          (box((0.39, -0.78, 1.33), (0.16, 0.16, 0.13), M["skin"], bevel=0.03), "arm_L"),
          (box((-0.38, 0, 1.2), (0.13, 0.13, 0.46), M["shirt"]), "arm_R"),
          (box((-0.39, -0.03, 0.88), (0.1, 0.1, 0.24), M["skin"]), "arm_R"),
          (box((-0.39, -0.05, 0.7), (0.16, 0.16, 0.15), M["skin"], bevel=0.03), "arm_R")]
    bones = dict(HUMANOID)
    bones["arm_L"] = ((0.36, 0, 1.45), "spine")
    bones["arm_R"] = ((-0.36, 0, 1.45), "spine")
    arm, mesh, counts = assemble("EN_Zombie", coll, bones, P)
    humanoid_clips(arm, "EN_Zombie", speed=0.7, hunch=14)
    return arm, mesh


def humanoid_clips(arm, n, speed=1.0, hunch=0):
    """Idle sway, a walk (fast and light, or slow and dragging), an overhead chop, a recoil and a collapse."""
    h = hunch
    R.clip(arm, n + "_Idle", 48, {
        "spine": [(0, (h, 0, 0)), (24, (h + 3, 3, 0)), (48, (h, 0, 0))],
        "head": [(0, (-h * 0.6, 0, 0)), (24, (-h * 0.6 + 4, -6, 3)), (48, (-h * 0.6, 0, 0))],
        "arm_L": [(0, (0, 0, 0)), (24, (-4, 0, 3)), (48, (0, 0, 0))],
        "arm_R": [(0, (0, 0, 0)), (24, (-4, 0, -3)), (48, (0, 0, 0))],
        "hips": [(0, (0, 0, 0), (0, 0, 0)), (24, (0, 0, 0), (0, 0, -0.02)), (48, (0, 0, 0), (0, 0, 0))],
    }, loop=True)
    a = 34 if speed > 1 else 22
    R.clip(arm, n + "_Move", 24 if speed > 1 else 36, {
        "hips": [(0, (0, 5, 0), (0, 0, 0)), (6 if speed > 1 else 9, (0, 0, 0), (0, 0, 0.04)), (12 if speed > 1 else 18, (0, -5, 0), (0, 0, 0)),
                 (18 if speed > 1 else 27, (0, 0, 0), (0, 0, 0.04)), (24 if speed > 1 else 36, (0, 5, 0), (0, 0, 0))],
        "spine": [(0, (h + 8, -6, 0)), (12 if speed > 1 else 18, (h + 8, 6, 0)), (24 if speed > 1 else 36, (h + 8, -6, 0))],
        "leg_L": [(0, (a, 0, 0)), (12 if speed > 1 else 18, (-a, 0, 0)), (24 if speed > 1 else 36, (a, 0, 0))],
        "leg_R": [(0, (-a, 0, 0)), (12 if speed > 1 else 18, (a, 0, 0)), (24 if speed > 1 else 36, (-a, 0, 0))],
        "arm_L": [(0, (-a * 0.7, 0, 0)), (12 if speed > 1 else 18, (a * 0.5, 0, 0)), (24 if speed > 1 else 36, (-a * 0.7, 0, 0))],
        "arm_R": [(0, (a * 0.5, 0, 0)), (12 if speed > 1 else 18, (-a * 0.7, 0, 0)), (24 if speed > 1 else 36, (a * 0.5, 0, 0))],
        "head": [(0, (-h * 0.6, 4, 0)), (12 if speed > 1 else 18, (-h * 0.6, -4, 0)), (24 if speed > 1 else 36, (-h * 0.6, 4, 0))],
    }, loop=True)
    R.clip(arm, n + "_Attack", 24, {
        "spine": [(0, (h, 0, 0)), (8, (h - 14, 20, 0)), (12, (h + 22, -16, 0)), (24, (h, 0, 0))],
        "arm_R": [(0, (0, 0, 0)), (8, (-165, 0, -10)), (12, (-60, 0, 0)), (24, (0, 0, 0))],
        "arm_L": [(0, (0, 0, 0)), (8, (-40, 0, 10)), (12, (-80, 0, 0)), (24, (0, 0, 0))],
        "hips": [(0, (0, 0, 0), (0, 0, 0)), (12, (0, 0, 0), (0, -0.08, -0.04)), (24, (0, 0, 0), (0, 0, 0))],
    })
    R.clip(arm, n + "_Hit", 12, {
        "spine": [(0, (h, 0, 0)), (3, (h - 18, 8, 0)), (12, (h, 0, 0))],
        "head": [(0, (0, 0, 0)), (3, (-14, -10, 0)), (12, (0, 0, 0))],
        "hips": [(0, (0, 0, 0), (0, 0, 0)), (3, (0, 0, 0), (0, 0.07, 0)), (12, (0, 0, 0), (0, 0, 0))],
    })
    R.clip(arm, n + "_Death", 40, {
        "hips": [(0, (0, 0, 0), (0, 0, 0)), (16, (0, 0, 0), (0, 0.1, -0.5)), (40, (0, 0, 0), (0, 0.15, -0.82))],
        "spine": [(0, (h, 0, 0)), (16, (h + 40, 10, 0)), (40, (h + 80, 15, 0))],
        "head": [(0, (0, 0, 0)), (20, (30, 20, 0)), (40, (40, 25, 0))],
        "leg_L": [(0, (0, 0, 0)), (16, (-60, 0, 0)), (40, (-90, 0, 10))],
        "leg_R": [(0, (0, 0, 0)), (16, (-50, 0, 0)), (40, (-85, 0, -10))],
        "arm_L": [(0, (0, 0, 0)), (20, (-60, 0, 30)), (40, (-80, 0, 50))],
        "arm_R": [(0, (0, 0, 0)), (20, (-50, 0, -30)), (40, (-70, 0, -50))],
    })


@enemy
def Spider(coll, M):
    """Swarm creature: a squat chitin body, a rose-marked abdomen, eight chunky legs in two alternating groups,
    big fangs. Built at full size; the definition scales it to 0.5."""
    bones = {
        "root": ((0, 0, 0), None),
        "body": ((0, 0, 0.55), "root"),
        "abdomen": ((0, 0.25, 0.6), "body"),
        "fangs": ((0, -0.42, 0.5), "body"),
        "legs_A": ((0, 0, 0.55), "body"),   # front-left, second-right, third-left, back-right
        "legs_B": ((0, 0, 0.55), "body"),
    }
    P = [(box((0, -0.1, 0.58), (0.56, 0.6, 0.3), M["chitin"], bevel=0.06), "body")]
    abdomen = B.prim('ico', (0, 0.48, 0.7), (0.9, 1.0, 0.72), m=M["chitin"], sub=1)
    mark = box((0, 0.5, 1.04), (0.3, 0.42, 0.06), M["mark"], bevel=0.02)
    P += [(abdomen, "abdomen"), (mark, "abdomen")]
    for s in (1, -1):
        P.append((box((0.12 * s, -0.46, 0.4), (0.08, 0.08, 0.24), M["bone"], bevel=0.01, rot=(-15, 0, 0)), "fangs"))
        P.append((box((0.1 * s, -0.41, 0.66), (0.08, 0.03, 0.06), M["eye"], bevel=0), "body"))
        P.append((box((0.05 * s, -0.41, 0.72), (0.05, 0.03, 0.04), M["eye"], bevel=0), "body"))
    angles = (-45, -15, 15, 45)   # front to back
    for i, ang in enumerate(angles):
        for s in (1, -1):
            group = "legs_A" if (i + (s < 0)) % 2 == 0 else "legs_B"
            import math
            a = math.radians(ang)
            dx, dy = s * math.cos(a), math.sin(a)
            hip = Vector((0.25 * s, -0.1 + dy * 0.2, 0.6))
            knee = Vector((hip.x + dx * 0.45, hip.y + dy * 0.45, 0.95))
            foot = Vector((hip.x + dx * 0.95, hip.y + dy * 0.95, 0.04))
            for p0, p1, w in ((hip, knee, 0.11), (knee, foot, 0.09)):
                mid = (p0 + p1) / 2
                seg = box(mid, (w, w, (p1 - p0).length + 0.06), M["chitin"] if p0 is hip else M["dark"], bevel=0.01)
                seg.rotation_mode = 'QUATERNION'
                seg.rotation_quaternion = Vector((0, 0, 1)).rotation_difference((p1 - p0).normalized())
                bpy.context.view_layer.update()
                seg.data.transform(seg.matrix_basis)
                seg.matrix_basis.identity()
                P.append((seg, group))
    arm, mesh, counts = assemble("EN_Spider", coll, bones, P)
    R.clip(arm, "EN_Spider_Idle", 24, {
        "body": [(0, (0, 0, 0), (0, 0, 0)), (12, (2, 0, 0), (0, 0, -0.03)), (24, (0, 0, 0), (0, 0, 0))],
        "abdomen": [(0, (0, 0, 0)), (12, (-6, 0, 0)), (24, (0, 0, 0))],
        "fangs": [(0, (0, 0, 0)), (6, (10, 0, 0)), (12, (0, 0, 0)), (18, (10, 0, 0)), (24, (0, 0, 0))],
    }, loop=True)
    R.clip(arm, "EN_Spider_Move", 8, {          # quick alternating tripod scuttle
        "legs_A": [(0, (12, 10, 0), (0, 0, 0.06)), (4, (-12, -10, 0), (0, 0, 0)), (8, (12, 10, 0), (0, 0, 0.06))],
        "legs_B": [(0, (-12, -10, 0), (0, 0, 0)), (4, (12, 10, 0), (0, 0, 0.06)), (8, (-12, -10, 0), (0, 0, 0))],
        "body": [(0, (0, 0, 0), (0, 0, 0.02)), (2, (0, 0, 0), (0, 0, 0.05)), (4, (0, 0, 0), (0, 0, 0.02)), (6, (0, 0, 0), (0, 0, 0.05)), (8, (0, 0, 0), (0, 0, 0.02))],
        "abdomen": [(0, (0, 4, 0)), (4, (0, -4, 0)), (8, (0, 4, 0))],
    }, loop=True)
    R.clip(arm, "EN_Spider_Attack", 14, {       # rear up and bite
        "body": [(0, (0, 0, 0), (0, 0, 0)), (5, (-30, 0, 0), (0, 0.1, 0.15)), (8, (15, 0, 0), (0, -0.25, 0)), (14, (0, 0, 0), (0, 0, 0))],
        "fangs": [(0, (0, 0, 0)), (5, (-30, 0, 0)), (8, (35, 0, 0)), (14, (0, 0, 0))],
        "abdomen": [(0, (0, 0, 0)), (5, (25, 0, 0)), (14, (0, 0, 0))],
    })
    R.clip(arm, "EN_Spider_Hit", 8, {
        "body": [(0, (0, 0, 0), (0, 0, 0)), (2, (-12, 8, 0), (0, 0.08, 0.05)), (8, (0, 0, 0), (0, 0, 0))],
        "abdomen": [(0, (0, 0, 0)), (2, (15, 0, 0)), (8, (0, 0, 0))],
    })
    R.clip(arm, "EN_Spider_Death", 24, {        # flips over and curls its legs
        "body": [(0, (0, 0, 0), (0, 0, 0)), (8, (0, 0, 120), (0, 0, 0.35)), (24, (0, 0, 180), (0, 0, 0.3))],
        "legs_A": [(0, (0, 0, 0)), (24, (40, 0, 0), (0, 0, -0.2), 0.6)],
        "legs_B": [(0, (0, 0, 0)), (24, (-40, 0, 0), (0, 0, -0.2), 0.6)],
        "abdomen": [(0, (0, 0, 0)), (24, (20, 0, 0))],
    })
    return arm, mesh


@enemy
def Dummy(coll, M):
    """Training dummy: a straw-stuffed burlap sack on a post with a wooden crossbar and a painted target."""
    bones = {"root": ((0, 0, 0), None), "post": ((0, 0, 0), "root"), "body": ((0, 0, 0.75), "post"), "head": ((0, 0, 1.55), "body")}
    P = [(box((0, 0, 0.4), (0.12, 0.12, 0.8), M["wood"]), "post"),
         (box((0, 0, 0.04), (0.6, 0.18, 0.08), M["wood"]), "post"),
         (box((0, 0, 0.04), (0.18, 0.6, 0.08), M["wood"]), "post")]
    P += [(taper(box((0, 0, 1.12), (0.56, 0.4, 0.72), M["burlap"], bevel=0.05), 0.9), "body"),
          (box((0, 0, 1.38), (1.2, 0.12, 0.1), M["wood"]), "body"),                                    # crossbar arms
          (box((0, 0, 0.8), (0.4, 0.32, 0.08), M["straw"]), "body"),                                   # straw poking out
          (box((0, -0.21, 1.15), (0.3, 0.02, 0.3), M["rags"], bevel=0), "body"),                        # target
          (box((0, -0.22, 1.15), (0.14, 0.02, 0.14), M["straw"], bevel=0), "body")]
    for s in (1, -1):
        P.append((box((0.62 * s, 0, 1.38), (0.08, 0.2, 0.2), M["straw"]), "body"))
    P += [(B.prim('ico', (0, 0, 1.72), (0.38, 0.36, 0.38), m=M["burlap"], sub=1), "head"),
          (box((0, 0, 1.94), (0.2, 0.2, 0.08), M["straw"]), "head")]
    for s in (1, -1):
        P.append((box((0.08 * s, -0.19, 1.74), (0.06, 0.02, 0.06), M["dark"], bevel=0), "head"))      # stitched eyes
    arm, mesh, counts = assemble("EN_Dummy", coll, bones, P)
    R.clip(arm, "EN_Dummy_Idle", 24, {"body": [(0, (0, 0, 0)), (24, (0, 0, 0))]}, loop=True)
    R.clip(arm, "EN_Dummy_Hit", 20, {              # wobbles back and forth on its post
        "body": [(0, (0, 0, 0)), (3, (-14, 0, 4)), (8, (9, 0, -3)), (13, (-5, 0, 2)), (20, (0, 0, 0))],
        "head": [(0, (0, 0, 0)), (4, (-10, 6, 0)), (10, (6, -4, 0)), (20, (0, 0, 0))],
    })
    return arm, mesh


# ---------------------------------------------------------------- Brightwater creatures

def creature_mats():
    return {
        "slime": B.mat("EN_SlimeBody", "#5FA882"),
        "slime_belly": B.mat("EN_SlimeBelly", "#A6DDB0"),
        "acid": B.mat("EN_AcidGlow", "#8CFF3A", emit="#8CFF3A", strength=1.2),
        "eye_white": B.mat("EN_EyeWhite", "#F2F4EA"),
        "dark": B.mat("CT_DarkStone", "#3E3A4C"),
        "iron": B.mat("CT_Iron", "#5A5E68"),
        "steel": B.mat("EN_HelmSteel", "#9AA0AC"),
        "rags": B.mat("CT_Cloth", "#6E2A44"),
        "wood": B.mat("CT_Wood", "#5C3E30"),
        "puff_cap": B.mat("EN_PuffCap", "#B48ABE"),
        "stem": B.mat("EN_MushroomStem", "#E6DCC0"),
        "spit_cap": B.mat("EN_SpitcapCap", "#C0503A"),
        "ember": B.mat("EN_EmberGlow", "#FF7A1A", emit="#FF7A1A", strength=1.5),
        "frog": B.mat("EN_FrogSkin", "#6A88AE"),
        "frog_belly": B.mat("EN_FrogBelly", "#C8D8E4"),
        "frost": B.mat("EN_FrostGlow", "#BFEFFF", emit="#7FE6FF", strength=0.8),
        "gold_eye": B.mat("EN_FrogEye", "#F0D060"),
    }


def ground(o, z=0.02):
    """Flattens everything of a primitive below height z onto it (a flat sole to stand on)."""
    for v in o.data.vertices:
        if o.location.z + v.co.z < z: v.co.z = z - o.location.z
    return o


def slime_parts(M, P):
    """The jelly dome: a lighter belly underneath, acid bubbles inside, big eyes on the face bone."""
    P.append((ground(B.prim('sphere', (0, 0, 0.42), (1.12, 1.04, 0.92), m=M["slime"], seg=16)), "body"))
    P.append((ground(B.prim('sphere', (0, -0.04, 0.1), (1.0, 0.96, 0.3), m=M["slime_belly"], seg=16)), "body"))
    # Bubbles welling up through the skin (the body is opaque, so they sit on its surface)
    for x, y, z, r in ((0.4, 0.2, 0.7, 0.14), (-0.36, 0.26, 0.6, 0.12), (0.1, 0.38, 0.74, 0.09), (-0.52, -0.1, 0.38, 0.09)):
        P.append((B.prim('ico', (x, y, z), (r, r, r), m=M["acid"], sub=1), "body"))
    for s in (1, -1):
        P.append((B.prim('sphere', (0.17 * s, -0.44, 0.58), (0.2, 0.12, 0.24), m=M["eye_white"], seg=10), "face"))
        P.append((B.prim('sphere', (0.16 * s, -0.5, 0.56), (0.1, 0.06, 0.13), m=M["dark"], seg=8), "face"))
    P.append((box((0, -0.5, 0.36), (0.22, 0.04, 0.05), M["dark"], bevel=0), "face"))                 # small mouth


SLIME_BONES = {"root": ((0, 0, 0), None), "body": ((0, 0, 0), "root"), "face": ((0, -0.4, 0.5), "body")}


def slime_clips(arm, n):
    """Jiggles in place, moves in squashing hops, lunges, splats and melts into a puddle."""
    R.clip(arm, n + "_Idle", 32, {
        "body": [(0, (0, 0, 0), (0, 0, 0), (1, 1, 1)), (16, (0, 0, 0), (0, 0, 0), (1.05, 1.05, 0.92)), (32, (0, 0, 0), (0, 0, 0), (1, 1, 1))],
        "face": [(0, (0, 0, 0)), (16, (0, 0, 0), (0, 0, -0.03)), (32, (0, 0, 0))],
    }, loop=True)
    squash, stretch = (1.18, 1.18, 0.78), (0.86, 0.86, 1.22)
    R.clip(arm, n + "_Move", 20, {
        "body": [(0, (0, 0, 0), (0, 0, 0), squash), (4, (-8, 0, 0), (0, 0, 0.12), stretch), (10, (0, 0, 0), (0, 0, 0.42), (0.96, 0.96, 1.06)),
                 (16, (6, 0, 0), (0, 0, 0.12), (0.9, 0.9, 1.14)), (20, (0, 0, 0), (0, 0, 0), squash)],
    }, loop=True)
    R.clip(arm, n + "_Attack", 18, {
        "body": [(0, (0, 0, 0), (0, 0, 0), (1, 1, 1)), (6, (14, 0, 0), (0, 0.08, 0), squash), (10, (-18, 0, 0), (0, -0.35, 0.1), (0.88, 1.2, 1.06)),
                 (18, (0, 0, 0), (0, 0, 0), (1, 1, 1))],
    })
    R.clip(arm, n + "_Hit", 10, {
        "body": [(0, (0, 0, 0), (0, 0, 0), (1, 1, 1)), (2, (-10, 0, 0), (0, 0.08, 0), (1.2, 1.2, 0.8)), (6, (4, 0, 0), (0, 0, 0), (0.94, 0.94, 1.08)),
                 (10, (0, 0, 0), (0, 0, 0), (1, 1, 1))],
    })
    R.clip(arm, n + "_Death", 30, {
        "body": [(0, (0, 0, 0), (0, 0, 0), (1, 1, 1)), (5, (0, 0, 0), (0, 0, 0.1), (0.85, 0.85, 1.25)), (14, (0, 0, 0), (0, 0, 0), (1.35, 1.35, 0.4)),
                 (30, (0, 0, 0), (0, 0, -0.01), (1.6, 1.6, 0.08))],
        "face": [(0, (0, 0, 0)), (14, (20, 0, 0), (0, -0.1, -0.2)), (30, (20, 0, 0), (0, -0.15, -0.35))],
    })


@enemy
def Slime(coll, M):
    """A murky jade jelly dome with acid-green bubbles inside and big round eyes; hops about. The Small Slime is the
    same model, scaled to 0.6 by its definition."""
    M = creature_mats()
    P = []
    slime_parts(M, P)
    arm, mesh, counts = assemble("EN_Slime", coll, SLIME_BONES, P)
    slime_clips(arm, "EN_Slime")
    return arm, mesh


@enemy
def HeroSlime(coll, M):
    """The boss (scaled to 2.4): a Slime wearing a dented knight's helmet with a sword stuck in it and a torn plume."""
    M = creature_mats()
    P = []
    slime_parts(M, P)
    helm = B.prim('sphere', (0, 0.04, 0.8), (0.72, 0.72, 0.56), m=M["steel"], seg=14)
    for v in helm.data.vertices:                                     # open at the bottom: a bowl sitting on the jelly
        if v.co.z < -0.02: v.co.z = -0.02
    P.append((helm, "face"))
    P.append((B.prim('torus', (0, 0.04, 0.79), (0.76, 0.76, 1.4), m=M["iron"]), "face"))           # rim band
    P.append((box((0, -0.02, 1.02), (0.06, 0.7, 0.1), M["iron"]), "face"))                         # crest ridge
    P.append((box((0.2, -0.24, 0.94), (0.16, 0.06, 0.1), M["dark"], bevel=0.01, rot=(30, 0, 20)), "face"))  # dent
    P.append((box((0, -0.3, 1.04), (0.06, 0.06, 0.14), M["rags"], rot=(-20, 0, 0)), "face"))        # plume, torn
    P.append((box((0, -0.06, 1.14), (0.08, 0.36, 0.1), M["rags"], rot=(-25, 0, 0)), "face"))
    # A sword stuck in the top, leaning back and to the side
    P.append((box((-0.26, 0.2, 1.12), (0.08, 0.03, 0.62), M["steel"], bevel=0.005, rot=(-20, -24, 0)), "face"))
    P.append((box((-0.37, 0.31, 1.4), (0.3, 0.07, 0.06), M["iron"], rot=(-20, -24, 0)), "face"))
    P.append((box((-0.42, 0.35, 1.5), (0.05, 0.05, 0.18), M["wood"], rot=(-20, -24, 0)), "face"))
    P.append((B.prim('ico', (-0.46, 0.39, 1.6), (0.08, 0.08, 0.08), m=M["iron"], sub=1), "face"))
    arm, mesh, counts = assemble("EN_HeroSlime", coll, SLIME_BONES, P)
    slime_clips(arm, "EN_HeroSlime")
    return arm, mesh


@enemy
def Puffshroom(coll, M):
    """A bulbous mauve puffball with glowing acid-green spore spots, a stubby cream stem and two stubby legs. Its attack
    is to swell up and burst."""
    M = creature_mats()
    import math
    bones = {"root": ((0, 0, 0), None), "body": ((0, 0, 0.2), "root"), "cap": ((0, 0, 0.45), "body"),
             "leg_L": ((0.16, 0, 0.22), "body"), "leg_R": ((-0.16, 0, 0.22), "body")}
    P = [(B.prim('cyl', (0, 0, 0.36), (0.5, 0.5, 0.36), m=M["stem"], seg=12), "body")]
    for s in (1, -1):
        leg = f"leg_{'L' if s > 0 else 'R'}"
        P.append((ground(B.prim('sphere', (0.17 * s, -0.04, 0.1), (0.2, 0.26, 0.22), m=M["stem"], seg=10)), leg))
        P.append((box((0.11 * s, -0.27, 0.42), (0.06, 0.03, 0.08), M["dark"], bevel=0), "body"))      # eyes under the cap
    P.append((B.prim('sphere', (0, 0, 0.76), (1.0, 1.0, 0.82), m=M["puff_cap"], seg=16), "cap"))
    P.append((B.prim('cyl', (0, 0, 0.42), (0.82, 0.82, 0.06), m=M["stem"], seg=16), "cap"))          # pale gill rim
    for i in range(10):                                                                            # spots round the cap
        a = math.radians(i * 36 + (i % 2) * 14)
        r, z = (0.46, 0.78) if i % 2 else (0.36, 1.0)
        size = 0.14 if i % 3 else 0.1
        P.append((B.prim('ico', (math.cos(a) * r, math.sin(a) * r, z), (size, size, size * 0.6), m=M["acid"], sub=1), "cap"))
    P.append((B.prim('ico', (0, 0, 1.17), (0.18, 0.18, 0.1), m=M["acid"], sub=1), "cap"))
    arm, mesh, counts = assemble("EN_Puffshroom", coll, bones, P)
    R.clip(arm, "EN_Puffshroom_Idle", 40, {
        "cap": [(0, (0, 0, 0), (0, 0, 0), 1.0), (20, (3, 0, 2), (0, 0, -0.02), 1.04), (40, (0, 0, 0), (0, 0, 0), 1.0)],
        "body": [(0, (0, 0, 0)), (20, (0, 0, 0), (0, 0, -0.02)), (40, (0, 0, 0))],
    }, loop=True)
    R.clip(arm, "EN_Puffshroom_Move", 16, {     # a waddle on its stubby legs
        "body": [(0, (0, 0, 6)), (8, (0, 0, -6)), (16, (0, 0, 6))],
        "leg_L": [(0, (25, 0, 0)), (8, (-25, 0, 0)), (16, (25, 0, 0))],
        "leg_R": [(0, (-25, 0, 0)), (8, (25, 0, 0)), (16, (-25, 0, 0))],
        "cap": [(0, (0, 4, 0)), (8, (0, -4, 0)), (16, (0, 4, 0))],
    }, loop=True)
    R.clip(arm, "EN_Puffshroom_Attack", 24, {   # swells up, trembling, then bursts
        "cap": [(0, (0, 0, 0), (0, 0, 0), 1.0), (10, (0, 0, 0), (0, 0, 0.05), 1.25), (14, (0, 4, 0), (0, 0, 0.06), 1.3), (18, (0, -4, 0), (0, 0, 0.08), 1.38),
                (21, (0, 0, 0), (0, 0, 0.1), 1.5), (24, (0, 0, 0), (0, 0, 0), 1.0)],
        "body": [(0, (0, 0, 0), (0, 0, 0), 1.0), (18, (0, 0, 0), (0, 0, -0.04), (1.1, 1.1, 0.9)), (24, (0, 0, 0), (0, 0, 0), 1.0)],
    })
    R.clip(arm, "EN_Puffshroom_Hit", 10, {
        "cap": [(0, (0, 0, 0), (0, 0, 0), 1.0), (2, (-14, 0, 0), (0, 0.05, -0.04), (1.12, 1.12, 0.86)), (10, (0, 0, 0), (0, 0, 0), 1.0)],
    })
    R.clip(arm, "EN_Puffshroom_Death", 28, {    # deflates and slumps over
        "cap": [(0, (0, 0, 0), (0, 0, 0), 1.0), (8, (0, 0, 0), (0, 0, 0), (1.2, 1.2, 0.7)), (28, (35, 0, 10), (0, -0.1, -0.3), (0.95, 0.95, 0.35))],
        "body": [(0, (0, 0, 0), (0, 0, 0), 1.0), (28, (0, 0, 0), (0, 0, -0.05), (1.1, 1.1, 0.6))],
        "leg_L": [(0, (0, 0, 0)), (28, (0, 0, -25))],
        "leg_R": [(0, (0, 0, 0)), (28, (0, 0, 25))],
    })
    return arm, mesh


@enemy
def Spitcap(coll, M):
    """A tall mushroom with a wide rust-red cap split by glowing ember vents and a gaping mouth in its stem that spits fire."""
    M = creature_mats()
    import math
    bones = {"root": ((0, 0, 0), None), "stem": ((0, 0, 0), "root"), "cap": ((0, 0, 1.05), "stem"), "mouth": ((0, -0.24, 0.62), "stem")}
    P = [(taper(B.prim('cyl', (0, 0, 0.55), (0.5, 0.5, 1.1), m=M["stem"], seg=12), 0.72), "stem"),
         (ground(B.prim('sphere', (0, 0, 0.08), (0.7, 0.7, 0.3), m=M["stem"], seg=12)), "stem")]          # bulbous foot
    P.append((B.prim('cyl', (0, -0.21, 0.62), (0.26, 0.12, 0.2), rot=(90, 0, 0), m=M["dark"], seg=10), "mouth"))   # gaping mouth
    P.append((B.prim('cyl', (0, -0.2, 0.62), (0.16, 0.1, 0.12), rot=(90, 0, 0), m=M["ember"], seg=10), "mouth"))   # fire inside
    P.append((box((0, -0.25, 0.75), (0.28, 0.06, 0.06), M["stem"]), "mouth"))                                     # lip
    for s in (1, -1):
        P.append((box((0.1 * s, -0.22, 0.9), (0.07, 0.03, 0.08), M["dark"], bevel=0), "stem"))                   # eyes
    P.append((B.prim('cone', (0, 0, 1.32), (1.3, 1.3, 0.62), m=M["spit_cap"], seg=14), "cap"))
    P.append((B.prim('cyl', (0, 0, 1.03), (1.24, 1.24, 0.06), m=M["stem"], seg=14), "cap"))                      # gills
    for i in range(5):                                                                                          # ember vents
        a = math.radians(i * 72 + 20)
        P.append((box((math.cos(a) * 0.34, math.sin(a) * 0.34, 1.29), (0.06, 0.3, 0.04), M["ember"], bevel=0,
                      rot=(0, -40, i * 72 + 20 + 90)), "cap"))
    P.append((B.prim('ico', (0, 0, 1.6), (0.12, 0.12, 0.08), m=M["ember"], sub=1), "cap"))
    arm, mesh, counts = assemble("EN_Spitcap", coll, bones, P)
    R.clip(arm, "EN_Spitcap_Idle", 40, {
        "cap": [(0, (0, 0, 0)), (20, (4, 0, 3)), (40, (0, 0, 0))],
        "stem": [(0, (0, 0, 0), (0, 0, 0), 1.0), (20, (0, 0, 0), (0, 0, 0), (1.03, 1.03, 0.97)), (40, (0, 0, 0), (0, 0, 0), 1.0)],
    }, loop=True)
    R.clip(arm, "EN_Spitcap_Move", 20, {        # little shuffling hops on its foot
        "stem": [(0, (0, 0, 0), (0, 0, 0), (1.08, 1.08, 0.92)), (5, (-6, 0, 0), (0, 0, 0.1), (0.95, 0.95, 1.06)), (10, (0, 0, 0), (0, 0, 0), (1.08, 1.08, 0.92)),
                 (15, (-6, 0, 0), (0, 0, 0.1), (0.95, 0.95, 1.06)), (20, (0, 0, 0), (0, 0, 0), (1.08, 1.08, 0.92))],
        "cap": [(0, (0, 0, 0)), (5, (8, 0, 0)), (10, (0, 0, 0)), (15, (8, 0, 0)), (20, (0, 0, 0))],
    }, loop=True)
    R.clip(arm, "EN_Spitcap_Attack", 22, {      # rears back, then thrusts its mouth forward and spits
        "stem": [(0, (0, 0, 0)), (9, (16, 0, 0)), (13, (-18, 0, 0)), (22, (0, 0, 0))],
        "cap": [(0, (0, 0, 0)), (9, (10, 0, 0)), (13, (-12, 0, 0)), (22, (0, 0, 0))],
        "mouth": [(0, (0, 0, 0), (0, 0, 0), 1.0), (9, (0, 0, 0), (0, 0, 0), 0.8), (13, (0, 0, 0), (0, -0.05, 0), 1.4), (22, (0, 0, 0), (0, 0, 0), 1.0)],
    })
    R.clip(arm, "EN_Spitcap_Hit", 10, {
        "stem": [(0, (0, 0, 0)), (2, (14, 0, 6)), (10, (0, 0, 0))],
        "cap": [(0, (0, 0, 0)), (3, (10, 0, -6)), (10, (0, 0, 0))],
    })
    R.clip(arm, "EN_Spitcap_Death", 30, {       # topples backwards
        "stem": [(0, (0, 0, 0)), (12, (40, 0, 10)), (30, (86, 0, 14))],
        "cap": [(0, (0, 0, 0)), (30, (20, 0, 0))],
        "mouth": [(0, (0, 0, 0), (0, 0, 0), 1.0), (30, (0, 0, 0), (0, 0, 0), 0.6)],
    })
    return arm, mesh


@enemy
def Rimecroaker(coll, M):
    """A squat slate-blue frog with frost crystals along its back, gold eyes on top, a wide mouth and a pale cyan throat
    sac that glows and swells before it spits."""
    M = creature_mats()
    bones = {"root": ((0, 0, 0), None), "body": ((0, 0.1, 0.35), "root"), "head": ((0, -0.25, 0.5), "body"),
             "throat": ((0, -0.45, 0.3), "head"), "legs_back": ((0, 0.3, 0.3), "body"), "legs_front": ((0, -0.25, 0.3), "body")}
    P = [(ground(B.prim('sphere', (0, 0.12, 0.42), (0.92, 1.0, 0.7), m=M["frog"], seg=14), 0.12), "body"),
         (ground(B.prim('sphere', (0, 0.04, 0.24), (0.8, 0.86, 0.32), m=M["frog_belly"], seg=14), 0.1), "body")]
    P.append((B.prim('sphere', (0, -0.36, 0.56), (0.92, 0.6, 0.48), m=M["frog"], seg=14), "head"))
    P.append((box((0, -0.62, 0.5), (0.6, 0.04, 0.04), M["dark"], bevel=0), "head"))                          # wide mouth line
    P.append((B.prim('sphere', (0, -0.48, 0.34), (0.52, 0.4, 0.3), m=M["frost"], seg=12), "throat"))       # glowing sac
    for s in (1, -1):
        P.append((B.prim('sphere', (0.25 * s, -0.36, 0.82), (0.24, 0.24, 0.24), m=M["frog"], seg=10), "head"))   # eye bumps
        P.append((B.prim('sphere', (0.26 * s, -0.43, 0.86), (0.18, 0.12, 0.18), m=M["gold_eye"], seg=10), "head"))
        P.append((box((0.26 * s, -0.49, 0.86), (0.1, 0.02, 0.04), M["dark"], bevel=0), "head"))             # slit pupils
        # Hind legs folded at the sides, big webbed feet
        P.append((B.prim('sphere', (0.42 * s, 0.32, 0.26), (0.32, 0.6, 0.36), m=M["frog"], seg=10), "legs_back"))
        P.append((box((0.5 * s, 0.0, 0.04), (0.3, 0.36, 0.06), M["frog"], bevel=0.02), "legs_back"))
        P.append((box((0.36 * s, -0.42, 0.14), (0.13, 0.13, 0.24), M["frog"], bevel=0.03, rot=(0, -25 * s, 0)), "legs_front"))  # front legs
        P.append((box((0.42 * s, -0.5, 0.03), (0.22, 0.24, 0.05), M["frog"], bevel=0.01), "legs_front"))
    for x, y, z, h, tilt in ((0, 0.0, 0.76, 0.34, (-10, 0, 0)), (0.18, 0.18, 0.72, 0.26, (-20, 25, 0)), (-0.18, 0.18, 0.72, 0.28, (-20, -25, 0)),
                             (0, 0.34, 0.64, 0.24, (-35, 0, 0)), (0.2, -0.08, 0.74, 0.18, (0, 30, 0)), (-0.22, -0.06, 0.74, 0.2, (0, -30, 0))):
        P.append((B.prim('cone', (x, y, z + h * 0.4), (0.14, 0.14, h), rot=tilt, m=M["frost"], seg=5), "body"))  # frost crystals
    arm, mesh, counts = assemble("EN_Rimecroaker", coll, bones, P)
    R.clip(arm, "EN_Rimecroaker_Idle", 36, {    # breathing, the throat sac pulsing
        "throat": [(0, (0, 0, 0), (0, 0, 0), 1.0), (10, (0, 0, 0), (0, -0.04, 0), 1.3), (18, (0, 0, 0), (0, 0, 0), 1.0), (36, (0, 0, 0), (0, 0, 0), 1.0)],
        "body": [(0, (0, 0, 0), (0, 0, 0), 1.0), (18, (0, 0, 0), (0, 0, 0), (1.03, 1.03, 0.97)), (36, (0, 0, 0), (0, 0, 0), 1.0)],
    }, loop=True)
    R.clip(arm, "EN_Rimecroaker_Move", 20, {    # hops: hind legs kick back, body arcs up and lands
        "body": [(0, (0, 0, 0), (0, 0, 0)), (5, (-18, 0, 0), (0, 0, 0.35)), (10, (-4, 0, 0), (0, 0, 0.5)), (15, (10, 0, 0), (0, 0, 0.2)), (20, (0, 0, 0), (0, 0, 0))],
        "legs_back": [(0, (0, 0, 0), (0, 0, 0)), (5, (45, 0, 0), (0, 0.1, -0.2)), (12, (20, 0, 0), (0, 0.05, -0.1)), (20, (0, 0, 0), (0, 0, 0))],
        "legs_front": [(0, (0, 0, 0)), (6, (30, 0, 0)), (14, (-30, 0, 0)), (20, (0, 0, 0))],
    }, loop=True)
    R.clip(arm, "EN_Rimecroaker_Attack", 22, {  # throat swells, head rears, then snaps forward to spit
        "throat": [(0, (0, 0, 0), (0, 0, 0), 1.0), (10, (0, 0, 0), (0, -0.06, -0.02), 1.6), (13, (0, 0, 0), (0, 0, 0), 0.8), (22, (0, 0, 0), (0, 0, 0), 1.0)],
        "head": [(0, (0, 0, 0)), (10, (-22, 0, 0)), (13, (16, 0, 0), (0, -0.12, 0)), (22, (0, 0, 0))],
        "body": [(0, (0, 0, 0)), (10, (-6, 0, 0)), (13, (6, 0, 0)), (22, (0, 0, 0))],
    })
    R.clip(arm, "EN_Rimecroaker_Hit", 10, {
        "body": [(0, (0, 0, 0), (0, 0, 0)), (2, (-12, 6, 0), (0, 0.1, 0.05)), (10, (0, 0, 0), (0, 0, 0))],
        "head": [(0, (0, 0, 0)), (3, (-16, 0, 0)), (10, (0, 0, 0))],
    })
    R.clip(arm, "EN_Rimecroaker_Death", 28, {   # flops onto its back, legs up
        "body": [(0, (0, 0, 0), (0, 0, 0)), (8, (0, 0, 90), (0, 0, 0.35)), (28, (0, 0, 180), (0, 0, 0.62))],
        "legs_back": [(0, (0, 0, 0)), (28, (-30, 0, 0))],
        "legs_front": [(0, (0, 0, 0)), (28, (40, 0, 0))],
        "throat": [(0, (0, 0, 0), (0, 0, 0), 1.0), (28, (0, 0, 0), (0, 0, 0), 0.5)],
    })
    return arm, mesh


def beach_mats():
    return {
        "shell": B.mat("EN_TurtleShell", "#A8AEBA"),
        "plate": B.mat("EN_TurtlePlate", "#7E8494"),
        "turtle": B.mat("EN_TurtleSkin", "#4E9C8E"),
        "beak": B.mat("EN_TurtleBeak", "#E8D2A0"),
        "worm": B.mat("EN_WormBody", "#D87A8C"),
        "worm_belly": B.mat("EN_WormBelly", "#F2C8B0"),
        "maw": B.mat("EN_WormMaw", "#5A1E2E"),
        "bone": B.mat("EN_Bone", "#E2D8BE"),
        "eye_white": B.mat("EN_EyeWhite", "#F2F4EA"),
        "dark": B.mat("CT_DarkStone", "#3E3A4C"),
    }


@enemy
def TankTurtle(coll, M):
    """Physical armor: a squat sea turtle under a tall slate dome of thick plates (no glow, strong rim), teal skin, a
    cream beak and stubby flippers. Slow; bites."""
    M = beach_mats()
    bones = {"root": ((0, 0, 0), None), "body": ((0, 0, 0.45), "root"), "head": ((0, -0.72, 0.42), "body"),
             "legs_front": ((0, -0.35, 0.22), "body"), "legs_back": ((0, 0.4, 0.22), "body"), "tail": ((0, 0.72, 0.3), "body")}
    # Belly and the dome over it, with a thick rim band where the plates end
    P = [(ground(B.prim('sphere', (0, 0.02, 0.3), (1.3, 1.5, 0.42), m=M["turtle"], seg=14), 0.12), "body"),
         (B.prim('sphere', (0, 0.04, 0.5), (1.5, 1.7, 1.1), m=M["shell"], seg=16), "body"),
         (B.prim('cyl', (0, 0.04, 0.44), (1.56, 1.76, 0.16), m=M["plate"], seg=16), "body")]
    # Raised plates on the dome: a ridge along the top and a ring around it
    # Thick plates lying on the dome (the dome is an ellipsoid of radii 0.75, 0.85, 0.55 around (0, 0.04, 0.5)): one on
    # top and a ring around it, each turned to the dome's surface
    def plate(azimuth, elevation, size):
        n = Vector((math.cos(elevation) * math.cos(azimuth), math.cos(elevation) * math.sin(azimuth), math.sin(elevation)))
        p = Vector((0.75 * n.x, 0.85 * n.y, 0.55 * n.z))
        normal = Vector((n.x / 0.75, n.y / 0.85, n.z / 0.55)).normalized()
        turn = normal.to_track_quat('Z', 'Y').to_euler()
        return (B.prim('sphere', (p.x, p.y + 0.04, p.z + 0.5), (size, size * 0.92, 0.2), rot=[math.degrees(a) for a in turn], m=M["plate"], seg=6), "body")
    P.append(plate(0, math.pi / 2, 0.62))
    for k in range(6):
        P.append(plate(k * math.pi / 3 + math.pi / 6, math.radians(38), 0.5))
    # Head on a thick neck reaching out of the shell, beak and eyes
    P.append((B.prim('sphere', (0, -0.86, 0.42), (0.38, 0.6, 0.34), m=M["turtle"], seg=12), "head"))
    P.append((B.prim('sphere', (0, -1.12, 0.5), (0.56, 0.56, 0.48), m=M["turtle"], seg=12), "head"))
    P.append((B.prim('cone', (0, -1.42, 0.46), (0.34, 0.3, 0.26), rot=(90, 0, 0), m=M["beak"], seg=6), "head"))
    P.append((box((0, -1.34, 0.4), (0.34, 0.03, 0.03), M["dark"], bevel=0), "head"))                 # mouth line
    for s in (1, -1):
        P.append((B.prim('sphere', (0.2 * s, -1.24, 0.66), (0.17, 0.15, 0.17), m=M["eye_white"], seg=8), "head"))
        P.append((B.prim('sphere', (0.21 * s, -1.3, 0.66), (0.09, 0.06, 0.1), m=M["dark"], seg=6), "head"))
        # Flippers: wide front ones, small back ones, flat soles
        P.append((ground(box((0.62 * s, -0.42, 0.12), (0.5, 0.36, 0.2), M["turtle"], bevel=0.06, rot=(0, 0, 25 * s)), 0.02), "legs_front"))
        P.append((ground(box((0.56 * s, 0.56, 0.1), (0.34, 0.3, 0.18), M["turtle"], bevel=0.05, rot=(0, 0, -25 * s)), 0.02), "legs_back"))
    P.append((B.prim('cone', (0, 0.92, 0.24), (0.18, 0.4, 0.14), rot=(-90, 0, 0), m=M["turtle"], seg=6), "tail"))
    arm, mesh, counts = assemble("EN_TankTurtle", coll, bones, P)
    R.clip(arm, "EN_TankTurtle_Idle", 48, {     # slow breathing, the head nodding
        "body": [(0, (0, 0, 0), (0, 0, 0), 1.0), (24, (0, 0, 0), (0, 0, 0.02), (1.01, 1.01, 1.02)), (48, (0, 0, 0), (0, 0, 0), 1.0)],
        "head": [(0, (0, 0, 0)), (16, (6, 0, 4)), (32, (0, 0, -4)), (48, (0, 0, 0))],
    }, loop=True)
    R.clip(arm, "EN_TankTurtle_Move", 32, {     # a heavy waddle: flippers paddle in turn, the shell rocks side to side
        "body": [(0, (0, 0, 0), (0, 0, 0)), (8, (0, 4, 0), (0, 0, 0.04)), (16, (0, 0, 0), (0, 0, 0)), (24, (0, -4, 0), (0, 0, 0.04)), (32, (0, 0, 0), (0, 0, 0))],
        "legs_front": [(0, (0, 0, 0)), (8, (-25, 0, 0), (0, -0.08, 0.04)), (16, (0, 0, 0)), (24, (20, 0, 0), (0, 0.06, 0)), (32, (0, 0, 0))],
        "legs_back": [(0, (0, 0, 0)), (8, (20, 0, 0), (0, 0.06, 0)), (16, (0, 0, 0)), (24, (-25, 0, 0), (0, -0.08, 0.04)), (32, (0, 0, 0))],
        "head": [(0, (0, 0, 0)), (16, (4, 0, 0), (0, -0.04, 0)), (32, (0, 0, 0))],
    }, loop=True)
    R.clip(arm, "EN_TankTurtle_Attack", 24, {   # pulls its head back, then snaps it out to bite
        "head": [(0, (0, 0, 0), (0, 0, 0)), (10, (-15, 0, 0), (0, 0.22, 0.04)), (14, (12, 0, 0), (0, -0.3, -0.04)), (24, (0, 0, 0), (0, 0, 0))],
        "body": [(0, (0, 0, 0), (0, 0, 0)), (10, (-4, 0, 0), (0, 0.06, 0)), (14, (5, 0, 0), (0, -0.1, 0)), (24, (0, 0, 0), (0, 0, 0))],
    })
    R.clip(arm, "EN_TankTurtle_Hit", 12, {      # head ducks into the shell
        "head": [(0, (0, 0, 0), (0, 0, 0)), (3, (0, 0, 0), (0, 0.3, -0.06)), (12, (0, 0, 0), (0, 0, 0))],
        "body": [(0, (0, 0, 0), (0, 0, 0)), (2, (-5, 0, 0), (0, 0.06, 0)), (12, (0, 0, 0), (0, 0, 0))],
    })
    R.clip(arm, "EN_TankTurtle_Death", 30, {    # rolls onto its back, flippers up
        "body": [(0, (0, 0, 0), (0, 0, 0)), (10, (0, 90, 0), (0, 0, 0.5)), (30, (0, 180, 0), (0, 0, 0.9))],
        "head": [(0, (0, 0, 0), (0, 0, 0)), (30, (-20, 0, 0), (0, 0.2, 0))],
        "legs_front": [(0, (0, 0, 0)), (30, (30, 0, 0))],
        "legs_back": [(0, (0, 0, 0)), (30, (-30, 0, 0))],
    })
    return arm, mesh


@enemy
def SandWorm(coll, M):
    """A rose-coral worm rising out of the sand in thick ringed segments, a pale belly up its front and a round maw of
    bone teeth on top, tipped toward its prey. Its root sits at the sand: the Attack clip bursts it up from below."""
    M = beach_mats()
    bones = {"root": ((0, 0, 0), None), "seg1": ((0, 0, 0.1), "root"), "seg2": ((0, 0, 0.6), "seg1"),
             "seg3": ((0, 0, 1.05), "seg2"), "head": ((0, -0.05, 1.45), "seg3")}
    P = []
    for bone, z, r in (("seg1", 0.32, 0.5), ("seg2", 0.78, 0.45), ("seg3", 1.2, 0.4)):
        P.append((B.prim('sphere', (0, 0, z), (r * 2, r * 2, r * 1.3), m=M["worm"], seg=14), bone))
        P.append((B.prim('torus', (0, 0, z + r * 0.35), (r * 2.1, r * 2.1, 2.2), m=M["worm"], seg=14), bone))        # ring ridge
        P.append((B.prim('sphere', (0, -r * 0.62, z), (r * 1.2, r * 0.6, r * 1.1), m=M["worm_belly"], seg=10), bone))  # belly plate
    P[0] = (ground(P[0][0], 0.02), "seg1")
    # Head: a blunt cap tipped forward with a dark maw ringed by teeth, and two small eyes on the brow
    P.append((B.prim('sphere', (0, -0.08, 1.6), (0.78, 0.78, 0.6), m=M["worm"], seg=14), "head"))
    # The maw faces up and forward, so the top-down camera looks into it
    P.append((B.prim('cyl', (0, -0.22, 1.78), (0.62, 0.62, 0.2), rot=(-35, 0, 0), m=M["maw"], seg=12), "head"))
    for k in range(8):
        a = k * math.pi / 4
        x, zz = math.cos(a) * 0.3, math.sin(a) * 0.3
        P.append((B.prim('cone', (x, -0.24 - zz * 0.57, 1.86 + zz * 0.82), (0.14, 0.14, 0.26), rot=(-35 + 180, 0, 0), m=M["bone"], seg=4), "head"))
    for s in (1, -1):
        P.append((B.prim('sphere', (0.24 * s, -0.12, 1.86), (0.12, 0.1, 0.12), m=M["dark"], seg=6), "head"))
    arm, mesh, counts = assemble("EN_SandWorm", coll, bones, P)
    sway = lambda a: {
        "seg2": [(0, (0, 0, 0)), (12, (a, 0, 6)), (24, (0, 0, 0)), (36, (-a, 0, -6)), (48, (0, 0, 0))],
        "seg3": [(0, (0, 0, 0)), (12, (a, 0, 8)), (24, (0, 0, 0)), (36, (-a, 0, -8)), (48, (0, 0, 0))],
        "head": [(0, (0, 0, 0)), (12, (-a, 0, 6)), (24, (0, 0, 0)), (36, (a, 0, -6)), (48, (0, 0, 0))],
    }
    R.clip(arm, "EN_SandWorm_Idle", 48, sway(5), loop=True)       # sways, sniffing the air
    R.clip(arm, "EN_SandWorm_Move", 48, sway(9), loop=True)
    R.clip(arm, "EN_SandWorm_Attack", 18, {     # bursts up out of the sand and snaps down at the spot
        "root": [(0, (0, 0, 0), (0, 0, -1.7)), (5, (0, 0, 0), (0, 0, 0.25)), (9, (0, 0, 0), (0, 0, 0)), (18, (0, 0, 0), (0, 0, 0))],
        "seg3": [(0, (0, 0, 0)), (5, (-20, 0, 0)), (9, (18, 0, 0)), (18, (0, 0, 0))],
        "head": [(0, (0, 0, 0), (0, 0, 0), 1.0), (5, (-30, 0, 0), (0, 0, 0), 1.15), (9, (35, 0, 0), (0, -0.1, 0), 1.0), (18, (0, 0, 0), (0, 0, 0), 1.0)],
    })
    R.clip(arm, "EN_SandWorm_Hit", 10, {
        "seg2": [(0, (0, 0, 0)), (2, (-10, 0, 0)), (10, (0, 0, 0))],
        "head": [(0, (0, 0, 0)), (3, (-22, 0, 0)), (10, (0, 0, 0))],
    })
    R.clip(arm, "EN_SandWorm_Death", 28, {      # topples over and sinks into the sand
        "seg1": [(0, (0, 0, 0)), (12, (70, 0, 0)), (28, (85, 0, 0))],
        "seg2": [(0, (0, 0, 0)), (12, (10, 0, 0)), (28, (5, 0, 0))],
        "head": [(0, (0, 0, 0)), (12, (-15, 0, 0)), (28, (0, 0, 0))],
        "root": [(0, (0, 0, 0), (0, 0, 0)), (14, (0, 0, 0), (0, 0, 0)), (28, (0, 0, 0), (0, 0, -0.4))],
    })
    return arm, mesh
