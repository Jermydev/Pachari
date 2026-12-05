"""
Pachari skill icons: one 32x32 pixel-art icon per skill (32-bit era style), rendered from simple 3D props.

Production brief (arjun988 blender-director / prop-artist / pixel-art-style / dark-gritty-mood):
  - Target: 32x32 texels, shown at whole-number scales in the UI (1x in the skill list,
    2x in the skill header at the 1920x1080 reference), point filtered.
  - Read: one bold silhouette per skill, tools leaning bottom-left to top-right.
  - Palette: 32-bit era richness: per-material ramps of 5-6 muted colours with hue shifting
    (cool, purple-leaning shadows, warm highlights) in the camp's dark, gritty palette.
  - Outline: selective. Lit (upper-left) edges get a dark tint of the material they wrap,
    shadowed edges stay near-black, so the silhouette is crisp without a heavy cartoon line.
  - Method: each prop is modelled from extruded profiles, rods and balls (bevelled so edges
    catch light), lit from the upper left and rendered twice at 256x256: a lighting pass
    (white materials) and a material-ID pass (flat colours). Every 8x8 block becomes one
    texel: its material by majority, its shade from the lighting pass, mapped onto that
    material's ramp. A 1-texel outline goes around the silhouette.

Run inside Blender:
    __file__ = r"...\\Art\\Icons\\build_icons.py"; exec(compile(open(__file__).read(), __file__, "exec"))
Writes My project/Assets/Pachari/Art/Icons/skill_<id>.png, nav_camp.png, nav_bank.png and Art/Icons/icons.blend.
"""
import bpy, bmesh, math, os
import numpy as np
from mathutils import Vector, Matrix

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(REPO, "My project", "Assets", "Pachari", "Art", "Icons")
os.makedirs(OUT, exist_ok=True)
ICON = 32            # texels
SS = 8               # supersampling: render at ICON*SS
CONTENT = 28.5       # texels the prop may span (the outline needs the border)


def hexc(h):
    h = h.lstrip("#")
    return [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]


OUTLINE = hexc("#0b0c12")
# Ramps, dark to light. (name: (colours, shiny, emissive))
RAMPS = {
    "metal":    (["#1c1e2c", "#2e3346", "#4a5268", "#6f7a90", "#a2adbd", "#d6dde4"], True, False),
    "iron":     (["#14151f", "#1e212d", "#2c3142", "#40475c", "#5c6680", "#7c87a0"], True, False),
    "wood":     (["#24140e", "#3a2216", "#573520", "#7a4d2e", "#9c6a40", "#c08c58"], False, False),
    "leather":  (["#1c100c", "#301a12", "#4a2818", "#683a22", "#8a5230"], False, False),
    "gold":     (["#3a2210", "#6e4818", "#a67420", "#d8a43a", "#f0cc6a", "#fff0b0"], True, False),
    "green":    (["#121c14", "#1f3020", "#2f4a28", "#4a6a30", "#6e8c3c", "#9cb058"], False, False),
    "fish":     (["#121a2c", "#1c2c46", "#2c4a6a", "#446e92", "#6a96b6", "#a8cede"], True, False),
    "potion":   (["#240c14", "#48141a", "#74201e", "#a2362a", "#cc5a36", "#ec9058"], True, False),
    "glass":    (["#1a2430", "#2c3e4c", "#4a6474", "#7898a4", "#b4cccc"], True, False),
    "orb":      (["#1a1e4a", "#2a3a7a", "#3e62b0", "#5e90dc", "#96c4f2", "#e0f4ff"], True, True),
    "fire":     (["#4a160e", "#6e2416", "#b3561f", "#e0923a", "#f5cf78", "#fff4c8"], False, True),
    "string":   (["#5a5040", "#8a7c66", "#c2b49a", "#e2d8c0"], False, False),
    "shield":   (["#1c0c10", "#2e1416", "#4e2024", "#743036", "#94443e", "#b4604c"], False, False),
    "dark":     (["#0b0c12", "#14161f", "#1e212d"], False, False),
    "stem":     (["#141c10", "#22301a", "#344a24", "#4e6a30"], False, False),
    "hot":      (["#4a160e", "#6e2416", "#b3561f", "#e0923a", "#f5cf78"], False, True),
    "greendark":(["#0e1610", "#18261a", "#243a22", "#36522c", "#4e6c34"], False, False),
    "wicker":   (["#2a1a0e", "#4a3018", "#6e4a24", "#94683a", "#b88c52"], False, False),
}
RAMP_RGB = {k: [hexc(c) for c in v[0]] for k, v in RAMPS.items()}

# --- scene ------------------------------------------------------------------------------
bpy.ops.wm.read_homefile(use_empty=True, use_factory_startup=True)
scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE"
scene.render.resolution_x = scene.render.resolution_y = ICON * SS
scene.render.film_transparent = True
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.view_settings.view_transform = "Standard"
scene.view_settings.look = "None"
world = bpy.data.worlds.new("WLD_Icons")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.06, 0.06, 0.08, 1)
scene.world = world

cam_data = bpy.data.cameras.new("CAM_Icon")
cam_data.type = "ORTHO"
cam = bpy.data.objects.new("CAM_Icon", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam
cam.rotation_euler = (math.radians(90), 0, 0)   # looks along +Y, Z up


def add_sun(name, towards, energy, color=(1, 1, 1)):
    data = bpy.data.lights.new(name, "SUN")
    data.energy = energy
    data.color = color
    obj = bpy.data.objects.new(name, data)
    scene.collection.objects.link(obj)
    obj.rotation_euler = Vector(towards).to_track_quat("-Z", "Y").to_euler()
    return obj


add_sun("LGT_Key", (0.7, 0.8, -0.7), 4.0, (1.0, 0.95, 0.88))     # from the upper left, front
add_sun("LGT_Fill", (-0.8, 0.5, 0.25), 0.7, (0.6, 0.7, 1.0))     # cool, from the lower right

MATS = {}


def mat(key):
    if key not in MATS:
        m = bpy.data.materials.new(f"MAT_{key}")
        m.use_nodes = True
        MATS[key] = m
    return MATS[key]


def finish(obj, key, bevel=0.035):
    obj.data.materials.append(mat(key))
    if bevel:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 2
        mod.limit_method = "ANGLE"
    for p in obj.data.polygons:
        p.use_smooth = True
    return obj


def new_obj(name, bm, parent):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    parent.users_collection[0].objects.link(obj)
    obj.parent = parent
    return obj


def slab(parent, name, pts, key, thick=0.22, y=0.0, bevel=0.035):
    """A flat profile (x, z points, counter-clockwise or not) extruded along Y."""
    bm = bmesh.new()
    front = [bm.verts.new((x, y - thick / 2, z)) for x, z in pts]
    back = [bm.verts.new((x, y + thick / 2, z)) for x, z in pts]
    bm.faces.new(front)
    bm.faces.new(list(reversed(back)))
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((front[i], front[j], back[j], back[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return finish(new_obj(name, bm, parent), key, bevel)


def rod(parent, name, p0, p1, r, key, y=0.0, segs=12):
    a, b = Vector((p0[0], y, p0[1])), Vector((p1[0], y, p1[1]))
    d = b - a
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r, depth=d.length)
    rot = d.to_track_quat("Z", "Y").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation((a + b) / 2) @ rot, verts=bm.verts)
    return finish(new_obj(name, bm, parent), key, bevel=0)


def ball(parent, name, c, r, key, y=0.0, squash=1.0):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=r)
    bmesh.ops.transform(bm, matrix=Matrix.Translation((c[0], y, c[1])) @ Matrix.Diagonal((1, squash, 1, 1)),
                        verts=bm.verts)
    return finish(new_obj(name, bm, parent), key, bevel=0)


def arc(cx, cz, r, a0, a1, n=12):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / (n - 1))),
             cz + r * math.sin(math.radians(a0 + (a1 - a0) * i / (n - 1)))) for i in range(n)]


def lens(x0, x1, half, n=10, cz=0.0):
    """Leaf / fish body outline from x0 to x1, widest in the middle."""
    top = [(x0 + (x1 - x0) * i / n, cz + half * math.sin(math.pi * i / n)) for i in range(n + 1)]
    bot = [(x, cz - (z - cz)) for x, z in reversed(top[1:-1])]
    return top + bot


# --- props (modelled upright, then the root is rotated) ---------------------------------
def prop_axe(root):
    rod(root, "SM_Axe_Handle", (0, -1.0), (0, 1.0), 0.08, "wood")
    # Bearded blade on the left of the handle, so it faces up-left once the axe leans right.
    slab(root, "SM_Axe_Head", [(-0.04, 1.02), (-0.04, 0.46), (-0.32, 0.4), (-0.7, 0.1), (-0.82, 0.62),
                               (-0.74, 1.22), (-0.36, 1.0)], "metal", 0.16)
    slab(root, "SM_Axe_Poll", [(0.18, 0.52), (-0.04, 0.52), (-0.04, 0.94), (0.18, 0.94)], "iron", 0.2)
    return 35


def prop_pickaxe(root):
    rod(root, "SM_Pick_Handle", (0, -1.0), (0, 0.8), 0.075, "wood")
    outer = arc(0, -0.2, 1.15, 160, 20, 14)
    inner = arc(0, -0.2, 0.98, 25, 155, 12)
    slab(root, "SM_Pick_Head", outer + inner, "metal", 0.16)
    return 30


def prop_fish(root):
    slab(root, "SM_Fish_Body", lens(-0.62, 0.75, 0.36), "fish", 0.3, bevel=0.08)
    slab(root, "SM_Fish_Tail", [(-0.55, 0), (-1.0, 0.4), (-0.88, 0), (-1.0, -0.4)], "fish", 0.12)
    slab(root, "SM_Fish_Fin", [(-0.15, 0.3), (0.15, 0.32), (-0.25, 0.55)], "fish", 0.08)
    ball(root, "SM_Fish_Eye", (0.48, 0.06), 0.07, "dark", y=-0.15)
    return 18


def leaf(parent, name, base, angle, length, half, key, y=0.0, ridge=0.07, n=8):
    """A leaf with a raised midrib: the half facing the light catches it, the other falls into
    shade, so each leaf reads as two tones instead of one flat shape."""
    c, s = math.cos(math.radians(angle)), math.sin(math.radians(angle))

    def place(u, v, depth):
        return (base[0] + u * c - v * s, y + depth, base[1] + u * s + v * c)

    bm = bmesh.new()
    top, mid, bot = [], [], []
    for i in range(n + 1):
        u = length * i / n
        w = half * math.sin(math.pi * i / n) ** 0.8
        top.append(bm.verts.new(place(u, w, 0)))
        mid.append(bm.verts.new(place(u, 0, -ridge * math.sin(math.pi * i / n))))
        bot.append(bm.verts.new(place(u, -w, 0)))
    for i in range(n):
        bm.faces.new((mid[i], mid[i + 1], top[i + 1], top[i]))
        bm.faces.new((bot[i], bot[i + 1], mid[i + 1], mid[i]))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    obj = new_obj(name, bm, parent)
    obj.data.materials.append(mat(key))
    for p in obj.data.polygons:
        p.use_smooth = False
    return obj


def prop_anvil(root):
    # Seen from a 3/4 angle so the face and the side both show; a hot bar glows on the face.
    profile = [(-1.05, 0.5), (-0.5, 0.6), (0.8, 0.6), (0.8, 0.3), (0.38, 0.24), (0.26, -0.12),
               (0.52, -0.38), (0.6, -0.62), (-0.6, -0.62), (-0.52, -0.38), (-0.26, -0.12),
               (-0.38, 0.24), (-0.62, 0.36)]
    slab(root, "SM_Anvil", profile, "iron", 0.62, bevel=0.05)
    slab(root, "SM_Anvil_Face", [(-0.5, 0.6), (0.8, 0.6), (0.8, 0.66), (-0.5, 0.66)], "metal", 0.6, bevel=0.02)
    slab(root, "SM_Anvil_Hardy", [(0.5, 0.64), (0.64, 0.64), (0.64, 0.7), (0.5, 0.7)], "dark", 0.14, y=0.05, bevel=0)
    slab(root, "SM_Anvil_Foot", [(-0.72, -0.62), (0.72, -0.62), (0.72, -0.76), (-0.72, -0.76)], "iron", 0.75,
         bevel=0.03)
    slab(root, "SM_Hot_Bar", [(-0.22, 0.66), (0.36, 0.66), (0.36, 0.75), (-0.22, 0.75)], "hot", 0.12, y=-0.05,
         bevel=0.02)
    return (12, 0, -28)


def prop_saw(root):
    slab(root, "SM_Saw_Blade", [(-1.05, -0.12), (-1.05, 0.08), (0.42, 0.3), (0.42, -0.26)], "metal", 0.06)
    slab(root, "SM_Saw_Handle", [(0.38, -0.36), (0.62, -0.42), (0.95, -0.12), (0.92, 0.36), (0.6, 0.48),
                                 (0.38, 0.38)], "wood", 0.22)
    slab(root, "SM_Saw_Grip", [(0.58, -0.12), (0.76, -0.1), (0.74, 0.2), (0.58, 0.2)], "dark", 0.3, bevel=0)
    return 32


def prop_pot(root):
    # Round cauldron on a fire: a squashed iron ball with a lip and ears, flames licking below.
    ball(root, "SM_Pot_Body", (0, -0.05), 0.72, "iron", squash=0.8)
    slab(root, "SM_Pot_Rim", [(-0.66, 0.46), (0.66, 0.46), (0.66, 0.62), (-0.66, 0.62)], "iron", 0.7)
    for side in (-1, 1):
        rod(root, f"SM_Pot_Ear{side}", (side * 0.62, 0.3), (side * 0.9, 0.42), 0.07, "iron")
    for i, (x, h, w) in enumerate([(-0.36, 0.42, 0.2), (0.0, 0.6, 0.24), (0.34, 0.4, 0.2)]):
        slab(root, f"SM_Fire{i}", [(x - w, -1.0), (x + w, -1.0), (x + w * 0.4, -1.0 + h * 0.7),
                                   (x, -1.0 + h), (x - w * 0.4, -1.0 + h * 0.7)], "fire", 0.1, y=-0.8)
    return 0


def prop_potion(root):
    ball(root, "SM_Flask", (0, -0.38), 0.6, "potion")
    rod(root, "SM_Flask_Neck", (0, 0.1), (0, 0.66), 0.17, "glass")
    slab(root, "SM_Flask_Lip", [(-0.24, 0.6), (0.24, 0.6), (0.24, 0.7), (-0.24, 0.7)], "glass", 0.4)
    slab(root, "SM_Cork", [(-0.15, 0.7), (0.15, 0.7), (0.18, 0.95), (-0.18, 0.95)], "wood", 0.3)
    return 0


def prop_sword(root):
    slab(root, "SM_Sword_Blade", [(-0.12, -0.36), (0.12, -0.36), (0.12, 0.9), (0, 1.12), (-0.12, 0.9)],
         "metal", 0.08)
    slab(root, "SM_Sword_Guard", [(-0.42, -0.48), (0.42, -0.48), (0.42, -0.34), (-0.42, -0.34)], "gold", 0.18)
    rod(root, "SM_Sword_Grip", (0, -0.48), (0, -0.88), 0.07, "leather")
    ball(root, "SM_Sword_Pommel", (0, -0.95), 0.12, "gold")
    return 45


def prop_bow(root):
    outer = arc(0.55, 0, 1.05, 115, 245, 14)
    inner = arc(0.55, 0, 0.86, 240, 120, 12)
    slab(root, "SM_Bow", outer + inner, "wood", 0.14)
    slab(root, "SM_Bow_Grip", [(-0.52, -0.16), (-0.33, -0.16), (-0.33, 0.16), (-0.52, 0.16)], "leather", 0.2)
    top, bot = outer[0], outer[-1]
    rod(root, "SM_Bow_String", bot, top, 0.05, "string")
    return 35


def prop_staff(root):
    rod(root, "SM_Staff", (0, -1.0), (0, 0.5), 0.07, "wood")
    for side in (-1, 1):
        slab(root, f"SM_Staff_Prong{side}", [(side * 0.05, 0.42), (side * 0.18, 0.5), (side * 0.28, 0.8),
                                             (side * 0.16, 0.66)], "wood", 0.1)
    ball(root, "SM_Staff_Orb", (0, 0.78), 0.26, "orb")
    return 32


def prop_shield(root):
    right = [(0.72, 0.78), (0.72, 0.15), (0.62, -0.25), (0.42, -0.58), (0.2, -0.82), (0, -0.95)]
    pts = right + [(-x, z) for x, z in reversed(right[:-1])]   # heater shield, point at the bottom
    rim = [(x * 1.12, z * 1.08 + 0.02) for x, z in pts]
    slab(root, "SM_Shield_Rim", rim, "metal", 0.16, y=0.06)
    slab(root, "SM_Shield_Face", pts, "shield", 0.2, bevel=0.05)
    ball(root, "SM_Shield_Boss", (0, 0.18), 0.22, "metal", y=-0.1, squash=0.5)
    return 0


def prop_herbs(root):
    # A small, low basket overflowing with a bushy heap of leafy herbs: the herbs are
    # the subject, the basket just says "gathered".
    rim_z = -0.3
    # Back layer: big, darker leaves fanning wide behind.
    for i, (x, ang, ln) in enumerate([(-0.4, 152, 0.95), (-0.3, 130, 1.12), (-0.12, 110, 1.25),
                                      (0.05, 92, 1.32), (0.18, 72, 1.22), (0.32, 52, 1.1), (0.42, 30, 0.92)]):
        leaf(root, f"SM_Bush_Back{i}", (x, rim_z + 0.05), ang, ln, 0.25, "greendark", y=0.22, ridge=0.12, n=10)
    # Middle layer: a second fan of leaves in both greens, so the bush reads full and dense.
    for i, (x, ang, ln) in enumerate([(-0.36, 146, 1.0), (-0.2, 122, 1.14), (-0.04, 100, 1.4),
                                      (0.1, 84, 1.36), (0.24, 62, 1.14), (0.38, 38, 1.0)]):
        leaf(root, f"SM_Bush_Mid{i}", (x, rim_z + 0.04), ang, ln, 0.23, "green" if i % 2 else "greendark",
             y=0.05, ridge=0.11, n=10)
    # Front layer: brighter leaves, some spilling over the rim.
    for i, (x, ang, ln) in enumerate([(-0.45, 172, 0.6), (-0.3, 136, 0.8), (-0.08, 104, 0.9),
                                      (0.12, 80, 0.86), (0.3, 46, 0.8), (0.46, 6, 0.58)]):
        leaf(root, f"SM_Bush_Front{i}", (x, rim_z + 0.02), ang, ln, 0.21, "green", y=-0.32, ridge=0.1, n=10)
    # The basket: low and small.
    slab(root, "SM_Basket", [(-0.62, rim_z), (0.62, rim_z), (0.48, -1.0), (-0.48, -1.0)], "wicker", 0.5,
         bevel=0.05)
    for j, z in enumerate((-0.55, -0.8)):
        w = 0.6 - 0.14 * (rim_z - z) / 0.7
        rod(root, f"SM_Weave{j}", (-w, z), (w, z), 0.04, "wicker", y=-0.26)
    rod(root, "SM_Basket_Rim", (-0.68, rim_z), (0.68, rim_z), 0.07, "wicker", y=-0.24)
    return 0


def prop_campfire(root):
    # Camp: tongues of flame rising from crossed logs in a ring of stones, sparks drifting up.
    for i, (x, h, w) in enumerate([(-0.3, 0.95, 0.2), (0.02, 1.4, 0.24), (0.3, 1.05, 0.2)]):
        base = -0.6
        slab(root, f"SM_Camp_Flame{i}", [(x - w, base), (x + w, base), (x + w * 0.55, base + h * 0.55),
                                         (x + w * 0.15, base + h * 0.85), (x, base + h),
                                         (x - w * 0.3, base + h * 0.7), (x - w * 0.6, base + h * 0.45)],
             "fire", 0.1, y=0.1 - 0.02 * i)
    for i, (x, z) in enumerate([(-0.2, 0.98), (0.3, 1.12), (0.05, 1.28)]):
        ball(root, f"SM_Camp_Spark{i}", (x, z), 0.055, "hot", y=-0.2)
    # The logs sit in front of the flames' base, so the fire burns out of the wood.
    rod(root, "SM_Camp_Log0", (-0.78, -0.98), (0.52, -0.3), 0.13, "wood", y=-0.25)
    rod(root, "SM_Camp_Log1", (0.78, -0.98), (-0.52, -0.3), 0.13, "wood", y=-0.34)
    for i, x in enumerate((-0.84, -0.5, -0.17, 0.17, 0.5, 0.84)):
        z = -0.9 + 0.08 * abs(x)
        ball(root, f"SM_Camp_Stone{i}", (x, z), 0.17 - 0.02 * (i % 2), "iron", y=-0.45, squash=0.8)
    return 0


def prop_chest(root):
    # Bank: a domed, iron-banded wooden chest with a gold lock plate.
    lid = [(0.8, 0.12)] + arc(0, 0.12, 0.8, 0, 180, 14)[1:-1] + [(-0.8, 0.12)]
    lid = [(x, 0.12 + (z - 0.12) * 0.62) for x, z in lid]          # domed lid
    slab(root, "SM_Chest_Body", [(-0.8, -0.62), (0.8, -0.62), (0.8, 0.1), (-0.8, 0.1)], "wood", 0.7, bevel=0.05)
    slab(root, "SM_Chest_Lid", lid, "wood", 0.7, bevel=0.05)
    # Dark seams: under the lid and between the planks of the body.
    for i, z in enumerate((0.11, -0.16, -0.4)):
        h = 0.035 if i else 0.05
        slab(root, f"SM_Chest_Seam{i}", [(-0.8, z - h), (0.8, z - h), (0.8, z + h), (-0.8, z + h)], "dark",
             0.72, bevel=0)
    for side in (-1, 1):
        x = side * 0.52
        top = 0.12 + math.sqrt(max(0.0, 0.64 - x * x)) * 0.62
        band = [(x - 0.09, -0.64), (x + 0.09, -0.64), (x + 0.09, top + 0.02), (x - 0.09, top + 0.02)]
        slab(root, f"SM_Chest_Band{side}", band, "iron", 0.76, bevel=0.02)
    slab(root, "SM_Chest_Lock", [(-0.14, -0.22), (0.14, -0.22), (0.14, 0.24), (-0.14, 0.24)], "gold", 0.78,
         bevel=0.02)
    slab(root, "SM_Chest_Keyhole", [(-0.035, -0.08), (0.035, -0.08), (0.035, 0.07), (-0.035, 0.07)], "dark",
         0.8, bevel=0)
    return (8, 0, -16)


SKILL_PROPS = [
    ("woodcutting", prop_axe), ("mining", prop_pickaxe), ("fishing", prop_fish),
    ("herbalism", prop_herbs), ("smithing", prop_anvil), ("woodworking", prop_saw),
    ("cooking", prop_pot), ("alchemy", prop_potion), ("melee", prop_sword),
    ("ranged", prop_bow), ("magic", prop_staff), ("defence", prop_shield),
]

# Output file stem -> prop. Skill icons, then the Camp and Bank buttons in the skill list.
PROPS = [(f"skill_{s}", build) for s, build in SKILL_PROPS] + [
    ("nav_camp", prop_campfire), ("nav_bank", prop_chest),
]

# --- passes -----------------------------------------------------------------------------
ID_COLOURS = [(1, 0, 0), (0, 1, 0), (0, 0, 1), (1, 1, 0), (1, 0, 1), (0, 1, 1), (1, 1, 1)]


def set_pass(kind, ids=None):
    for key, m in MATS.items():
        nt = m.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        if kind == "shade":
            bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
            bsdf.inputs["Base Color"].default_value = (0.8, 0.8, 0.8, 1)
            bsdf.inputs["Roughness"].default_value = 0.35 if RAMPS[key][1] else 0.75
            nt.links.new(bsdf.outputs[0], out.inputs[0])
        else:
            em = nt.nodes.new("ShaderNodeEmission")
            c = ID_COLOURS[ids[key]] if key in ids else (0, 0, 0)
            em.inputs[0].default_value = (*c, 1)
            nt.links.new(em.outputs[0], out.inputs[0])
    scene.render.filter_size = 1.5 if kind == "shade" else 0.0


def render_array(path):
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path, check_existing=False)
    img.colorspace_settings.name = "Non-Color"
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]  # top-down
    bpy.data.images.remove(img)
    os.remove(path)
    return px


def frame(root):
    """Fits the ortho camera on the prop, centred, so it spans CONTENT texels."""
    bpy.context.view_layer.update()
    xs, zs = [], []
    for o in root.children:
        for v in o.bound_box:
            p = o.matrix_world @ Vector(v)
            xs.append(p.x)
            zs.append(p.z)
    span = max(max(xs) - min(xs), max(zs) - min(zs))
    cam_data.ortho_scale = span * ICON / CONTENT
    cam.location = ((max(xs) + min(xs)) / 2, -10, (max(zs) + min(zs)) / 2)


# Shade thresholds: lighting pass luminance -> position on a ramp.
def ramp_index(lum, n, emissive):
    if emissive:
        lum = lum + 0.12  # glows a little brighter than lit surfaces
    # Front faces land on the middle of the ramp; only bevels facing the light reach the top,
    # and the shadow side drops to the cool darks (dark and gritty, not washed out).
    t = np.clip((lum - 0.1) / 1.0, 0, 0.999) ** 1.3
    return int(t * n)


def build_icon(skill, roots_keys):
    root, keys = roots_keys
    ids = {k: i for i, k in enumerate(sorted(keys))}
    tmp = os.path.join(OUT, f"_tmp_{skill}.png")
    set_pass("shade")
    shade = render_array(tmp)
    set_pass("id", ids)
    idp = render_array(tmp)

    S = ICON * SS
    lum = shade[..., :3] @ np.array([0.3, 0.59, 0.11], dtype=np.float32)
    lit = shade[..., 3] > 0.5
    idx = np.full((S, S), -1, dtype=np.int32)
    for k, i in ids.items():
        col = np.array(ID_COLOURS[i], dtype=np.float32)
        match = (np.abs(idp[..., :3] - col).sum(-1) < 0.3) & (idp[..., 3] > 0.5)
        idx[match] = i
    by_id = {i: k for k, i in ids.items()}

    out = np.zeros((ICON, ICON, 4), dtype=np.float32)
    keymap = np.full((ICON, ICON), "", dtype=object)   # material of each texel
    for ty in range(ICON):
        for tx in range(ICON):
            blk = idx[ty * SS:(ty + 1) * SS, tx * SS:(tx + 1) * SS]
            covered = blk >= 0
            if covered.mean() < 0.4:
                continue
            vals, counts = np.unique(blk[covered], return_counts=True)
            i = int(vals[counts.argmax()])
            key = by_id[i]
            sel = (blk == i) & lit[ty * SS:(ty + 1) * SS, tx * SS:(tx + 1) * SS]
            l = float(lum[ty * SS:(ty + 1) * SS, tx * SS:(tx + 1) * SS][sel].mean()) if sel.any() else 0.3
            ramp = RAMP_RGB[key]
            out[ty, tx, :3] = ramp[ramp_index(l, len(ramp), RAMPS[key][2])]
            out[ty, tx, 3] = 1
            keymap[ty, tx] = key

    # Glowing parts are lit from inside, not by the sun: fire runs pale at the base to orange
    # tips, the orb from a bright core to a blue rim.
    for key in ("fire", "orb"):
        ys, xs = np.nonzero(keymap == key)
        if len(ys) == 0:
            continue
        ramp = RAMP_RGB[key]
        top, bottom = ys.min(), ys.max()
        cy, cx = ys.mean(), xs.mean()
        rad = max(1.0, float(np.sqrt(((ys - cy) ** 2 + (xs - cx) ** 2).max())))
        for y, x in zip(ys, xs):
            if key == "fire":
                t = (y - top) / max(1, bottom - top)          # 0 at the tips, 1 at the base
                i = 1 + int(t * (len(ramp) - 2.001))           # palest yellow at the base, no white
            else:
                d = np.sqrt((y - cy) ** 2 + (x - cx) ** 2) / rad
                i = len(ramp) - 1 - int(min(d, 0.999) * (len(ramp) - 2))   # bright core, deep rim
            out[y, x, :3] = ramp[min(i, len(ramp) - 1)]

    # 1-texel outline around the silhouette (4-neighbourhood).
    solid = out[..., 3] > 0
    grow = np.zeros_like(solid)
    grow[1:] |= solid[:-1]
    grow[:-1] |= solid[1:]
    grow[:, 1:] |= solid[:, :-1]
    grow[:, :-1] |= solid[:, 1:]
    edge = grow & ~solid
    # Selective outline: where the outline sits above or left of the shape (the side the key
    # light comes from) it takes a dark tint of the material it wraps; on the shadow side it
    # stays near-black. Reads as 32-bit era sprite work rather than a flat cartoon line.
    for y, x in zip(*np.nonzero(edge)):
        colour = OUTLINE
        for dy, dx in ((1, 0), (0, 1)):            # shape is below / right of this texel
            ny, nx = y + dy, x + dx
            if ny < ICON and nx < ICON and solid[ny, nx]:
                dark = RAMP_RGB[keymap[ny, nx]][0]
                colour = [o * 0.45 + d * 0.55 for o, d in zip(OUTLINE, dark)]
                break
        out[y, x, :3] = colour
        out[y, x, 3] = 1

    path = os.path.join(OUT, f"{skill}.png")
    img = bpy.data.images.new(skill, ICON, ICON, alpha=True)
    img.colorspace_settings.name = "Non-Color"
    img.pixels[:] = out[::-1].ravel()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
    return path


# Preview mode: ICON_PREVIEW = ["prop_herbs", ...] set before exec renders just those props,
# named after the function, into ICON_PREVIEW_DIR, and leaves the game icons and .blend alone.
PREVIEW = globals().get("ICON_PREVIEW")
if PREVIEW:
    PROPS = [(name, globals()[name]) for name in PREVIEW]
    OUT = globals()["ICON_PREVIEW_DIR"]

roots = {}
for skill, build in PROPS:
    coll = bpy.data.collections.new(f"COL_Icon_{skill}")
    scene.collection.children.link(coll)
    root = bpy.data.objects.new(f"ROOT_{skill}", None)
    coll.objects.link(root)
    angle = build(root)
    # A number leans the prop in the picture plane; a tuple (x, y, z degrees) turns it in 3D.
    rot = angle if isinstance(angle, tuple) else (0, angle, 0)
    root.rotation_euler = tuple(math.radians(a) for a in rot)
    keys = {s.material.name[4:] for o in root.children for s in o.material_slots}
    roots[skill] = (root, keys)

written = []
for skill, (root, keys) in roots.items():
    for c in scene.collection.children:
        c.hide_render = c.name != f"COL_Icon_{skill}"
    frame(root)
    written.append(build_icon(skill, (root, keys)))
for c in scene.collection.children:
    c.hide_render = False
set_pass("shade")

blend = os.path.join(os.path.dirname(os.path.abspath(__file__)), "icons.blend")
if not PREVIEW:
    bpy.ops.wm.save_as_mainfile(filepath=blend)
    if os.path.exists(blend + "1"):
        os.remove(blend + "1")
print("wrote", len(written), "icons")
