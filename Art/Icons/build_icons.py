"""
Pachari skill icons: one 32x32 pixel-art icon per skill (32-bit era style), rendered from simple 3D props.

Production brief (arjun988 blender-director / prop-artist / pixel-art-style / dark-gritty-mood):
  - Target: 32x32 texels, shown at whole-number scales in the UI (1x in the skill list,
    2x in the skill header at the 1920x1080 reference), point filtered.
  - Read: one bold silhouette per skill, tools leaning bottom-left to top-right.
  - Palette: 32-bit era richness: per-material ramps of 5-6 muted colours with hue shifting
    (cool, purple-leaning shadows, warm highlights) in the camp's dark, gritty palette.
  - Look: graded to match the skill backdrops. Dark, cool bodies; the edge facing the light
    catches a warm, lantern-lit highlight; ordered dither gives surfaces grit; a dark outline
    (slightly tinted by the material on the lit side) goes all the way round.
  - Method: each prop is modelled from extruded profiles, rods and balls (bevelled so edges
    catch light), lit from the upper left and rendered twice at 256x256: a lighting pass
    (white materials) and a material-ID pass (flat colours). Every 8x8 block becomes one
    texel: its material by majority, its shade from the lighting pass, mapped onto that
    material's ramp. A 1-texel outline goes around the silhouette.

Run inside Blender:
    __file__ = r"...\\Art\\Icons\\build_icons.py"; exec(compile(open(__file__).read(), __file__, "exec"))
Writes PachariGame/Assets/Pachari/Art/Icons/skill_<id>.png, nav_camp.png, nav_town.png, nav_bank.png, nav_quests.png,
nav_shop.png, item_<item id>.png (ores, logs, fish, herbs, gear sets, tools, crops and seeds, cooked fish, hunting
leathers, meat and feathers, leather armour,
potions and monster drops) and Art/Icons/icons.blend.
"""
import bpy, bmesh, math, os
import numpy as np
from mathutils import Vector, Matrix

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(REPO, "PachariGame", "Assets", "Pachari", "Art", "Icons")
os.makedirs(OUT, exist_ok=True)
ICON = 32            # texels
SS = 8               # supersampling: render at ICON*SS
CONTENT = 28.5       # texels the prop may span (the outline needs the border)


def hexc(h):
    h = h.lstrip("#")
    return [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]


OUTLINE = hexc("#140a12")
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
    # Ores: host rock, then the metal or crystal in it.
    "rock":     (["#1a1a20", "#2a2a32", "#3e3e48", "#565660", "#74747c", "#9494a0"], False, False),
    "rockdark": (["#14141a", "#202028", "#30303a", "#42424e", "#585864"], False, False),
    "coal":     (["#060608", "#0e0e14", "#18181f", "#26262f", "#40404e", "#7a7a90"], True, False),
    "rust":     (["#2a140c", "#4a2414", "#6e3a1e", "#94522a", "#b8703a", "#d6935a"], False, False),
    "silver":   (["#3a3e48", "#626874", "#9098a4", "#c4cad2", "#f0f4f8"], True, False),
    "cobalt":   (["#0c1430", "#162a5e", "#22449a", "#3866cc", "#6a96ee", "#a8c8ff"], True, False),
    "starmetal":(["#2a1a4a", "#4a3480", "#7a5ec0", "#b498f0", "#e8dcff"], True, True),
    # Logs: bark, then the cut end grain (rings use the bark ramp).
    "bark_pine":     (["#1e100c", "#341c12", "#52301e", "#72462a", "#8e5c36"], False, False),
    "bark_birch":    (["#3a3a3c", "#6a6a68", "#a4a29a", "#d0ccc0", "#ece8dc"], False, False),
    "bark_oak":      (["#160e0a", "#261a12", "#3a281a", "#523a26", "#6a4e32"], False, False),
    "bark_maple":    (["#1c1612", "#30261e", "#483a2c", "#625040", "#7c6852"], False, False),
    "bark_ash":      (["#1c1c1e", "#303032", "#4a4a4a", "#66645e", "#848078"], False, False),
    "bark_cedar":    (["#200c0a", "#3a1810", "#5a2818", "#7c3c22", "#9c5230"], False, False),
    "bark_ironwood": (["#0a0a0e", "#14141a", "#20202a", "#30303c", "#44444f", "#5e5e6c"], True, False),
    "end_pine":      (["#6e5030", "#9c7a48", "#c8a466", "#e4c888"], False, False),
    "end_birch":     (["#8a7c62", "#b4a684", "#d8ccaa", "#f0e8cc"], False, False),
    "end_oak":       (["#5c3e22", "#845c34", "#a87c4a", "#c49c66"], False, False),
    "end_maple":     (["#7a5634", "#a4784a", "#c89a64", "#e2b880"], False, False),
    "end_ash":       (["#7c7058", "#a89a7a", "#ccc09e", "#e8dcbc"], False, False),
    "end_cedar":     (["#5e2418", "#883826", "#ae5234", "#cc7048"], False, False),
    "end_ironwood":  (["#2a1414", "#44201c", "#602e26", "#7c4034"], False, False),
    "birchmark":     (["#0e0e12", "#18181c", "#24242a", "#323238"], False, False),
    # Fish: back colours, the shared silver belly and accents.
    "minnow":   (["#1a1e1c", "#2c3430", "#46524a", "#687a6c", "#94a492", "#c4d0bc"], True, False),
    "trout":    (["#1c1a10", "#302c1a", "#4a4428", "#6a623a", "#8e8450", "#b4aa70"], True, False),
    "troutband":(["#3a1a20", "#5e2a32", "#8a3e44", "#b45a58", "#d88478"], True, False),
    "bass":     (["#10180e", "#1c2a16", "#2c4020", "#42582a", "#5e7436", "#80944a"], True, False),
    "salmon":   (["#2a1014", "#4a1c20", "#74302e", "#a0483c", "#c86a52", "#e8987a"], True, False),
    "pike":     (["#0e160e", "#182618", "#263a22", "#38522c", "#4e6a36", "#6a8644"], True, False),
    "pikespot": (["#5a5a2a", "#8a8a44", "#b8b468", "#dcd894"], False, False),
    "tuna":     (["#0a0e20", "#121a36", "#1e2c54", "#2e4476", "#42609a", "#6688bc"], True, False),
    "sword":    (["#0e0c1c", "#1a1630", "#2a244a", "#3e3868", "#56508a", "#7a74ac"], True, False),
    "belly":    (["#3a3e48", "#5e646e", "#8a929c", "#b8c0c8", "#e0e6ea"], True, False),
    "finyellow":(["#4a3008", "#7a5210", "#b0801c", "#e0b030", "#f8dc68"], False, False),
    # Herbs.
    "mint":     (["#0e1e12", "#16341c", "#205028", "#2e7034", "#469444", "#6cb85a"], False, False),
    "sage":     (["#1a201c", "#2a362e", "#3e4e42", "#56685a", "#748676", "#9cac98"], False, False),
    "thyme":    (["#0e160e", "#1a2a16", "#283e20", "#3a542a", "#506c36", "#6c8a44"], False, False),
    "twig":     (["#1e140e", "#30201a", "#483024", "#604432", "#7a5a40"], False, False),
    "lavender": (["#1a1230", "#2e2050", "#4a3478", "#6a4ea2", "#8e72c8", "#b49ce6"], False, False),
    "moon":     (["#1a2440", "#2e4470", "#5a7cac", "#94b8dc", "#d0e8f6", "#f6fcff"], True, True),
    "blood":    (["#1e0608", "#3a0c10", "#5e1418", "#86221e", "#a8382a", "#c85a40"], False, False),
    "petal":    (["#4a4a52", "#7a7a84", "#b0b0b8", "#dcdce0", "#f4f4f6"], False, False),
    "starbloom":(["#4a2a08", "#7a4a10", "#b47a1c", "#e8b234", "#fcdc6c", "#fff6c4"], False, True),
    # Farming: the dark soil the seedling grows from.
    "soil":     (["#140c08", "#22150e", "#341f14", "#4a2e1c", "#624028"], False, False),
    # Second set of gathering tiers. Ores and crystals:
    "copper":   (["#2a120a", "#4e2212", "#7a3a1c", "#a8582a", "#cc7c40", "#eaa868"], True, False),
    "tin":      (["#4a5660", "#76848e", "#a4b4bc", "#d0dcdf", "#f2f8f8"], True, False),
    "quartz":   (["#3a3644", "#625e70", "#9690a4", "#c8c2d4", "#eeeaf6"], True, False),
    "obsidian": (["#060608", "#0e0c14", "#1a1624", "#2a2438", "#463c5a", "#7a6c96"], True, False),
    "bloodstone":(["#1e0608", "#3c0a10", "#640e18", "#921a22", "#bc3030", "#e05a4a"], True, False),
    "voidstone":(["#0c0614", "#1c0e30", "#30185a", "#4c2a8c", "#7448c0", "#a880ec"], True, True),
    "aether":   (["#0a2a30", "#145060", "#1e7c8e", "#36aab8", "#74d6dc", "#c8f6f4"], True, True),
    # Logs:
    "bark_willow":     (["#1a1a12", "#2c2c1e", "#44442c", "#5e5e3e", "#7a7a52"], False, False),
    "bark_elm":        (["#1a120e", "#2c1e16", "#442e20", "#5e402c", "#78563a"], False, False),
    "bark_yew":        (["#2a0e0a", "#481a12", "#6a2a1a", "#8e3c24", "#ae5232"], False, False),
    "bark_blackthorn": (["#0a080a", "#141016", "#201a22", "#2e2630", "#40363e"], False, False),
    "bark_redwood":    (["#2a0c08", "#4a160e", "#6e2616", "#923820", "#b04c2c"], False, False),
    "bark_ghostwood":  (["#26303a", "#3e4c5a", "#5c6e7e", "#8094a4", "#a8bccb"], False, False),
    "bark_elderwood":  (["#140e18", "#221828", "#34263c", "#483652", "#5e4a6a"], False, False),
    "end_willow":      (["#8a8058", "#b0a676", "#d0c896", "#e8e0b4"], False, False),
    "end_elm":         (["#7a5a38", "#a07a4e", "#c09a68", "#dcb886"], False, False),
    "end_yew":         (["#a0502c", "#c4703e", "#de9254", "#f0b276"], False, False),
    "end_blackthorn":  (["#4e3a2e", "#6e5240", "#8c6c54", "#a8866a"], False, False),
    "end_redwood":     (["#7a2818", "#a23c26", "#c45636", "#de7448"], False, False),
    "end_ghostwood":   (["#5a7c8a", "#7ea4b2", "#a6cad4", "#d2eef2"], False, True),
    "end_elderwood":   (["#5a3a6a", "#7a5490", "#9a72b2", "#bc96d2"], False, True),
    # Fish:
    "perch":    (["#14180a", "#242c12", "#3a461c", "#56642a", "#76843a", "#9aa452"], True, False),
    "carp":     (["#2a1a08", "#48300e", "#6e4c18", "#967024", "#bc9436", "#dcba5a"], True, False),
    "eel":      (["#0c100a", "#161e12", "#24301c", "#364628", "#4c5e36", "#68784a"], True, False),
    "catfish":  (["#101012", "#1c1c20", "#2c2c32", "#404048", "#585862", "#787884"], True, False),
    "sturgeon": (["#14181c", "#222a30", "#36424a", "#4e5c64", "#6a7a82", "#90a0a6"], True, False),
    "marlin":   (["#080c22", "#101a3e", "#1a2c62", "#284488", "#3a62ae", "#5a8ad0"], True, False),
    "gloom":    (["#0a0612", "#140c22", "#22143a", "#341e54", "#4a2a70", "#64388e"], True, False),
    # Herbs:
    "nettle":   (["#0a160c", "#122614", "#1c3a1c", "#285226", "#386c30", "#4e8a3e"], False, False),
    "rosemary": (["#101a16", "#1a2a24", "#283e36", "#38544a", "#4c6c60", "#688a7c"], False, False),
    "rosebloom":(["#1a2040", "#2a3666", "#40549a", "#6078c4", "#8ea0e4"], False, False),
    "wolfsbane":(["#0e0e2a", "#1a1a4a", "#2a2a74", "#3e3ea0", "#5a5ac8", "#8282e8"], False, False),
    "night":    (["#1a0a24", "#2e1240", "#4a1e66", "#6a2e8e", "#8e48b4", "#b470d8"], False, False),
    "berry":    (["#06060a", "#0e0e16", "#1a1a26", "#2c2c3c", "#4a4a62"], True, False),
    "ghost":    (["#1e2834", "#34465a", "#56708a", "#7ea0b6", "#a8c8d8", "#d4ecf2"], True, True),
}
# Lantern-lit grading, to match the skill backdrops: richer colour, shadows pushed toward deep
# maroon-purple, the upper steps warmed toward amber as if lit by a lantern. Applied to every ramp.
SATURATION = 1.25
SHADOW_TINT = (1.02, 0.8, 1.06)     # multiplies the darker half of a ramp
LIGHT_TINT = (1.08, 0.99, 0.85)     # multiplies the upper half, most at the top step


def grade(cols):
    out = []
    n = len(cols)
    for i, c in enumerate(cols):
        t = i / max(1, n - 1)
        lum = 0.3 * c[0] + 0.59 * c[1] + 0.11 * c[2]
        c = [lum + (v - lum) * SATURATION for v in c]
        if t < 0.5:
            w = (0.5 - t) * 2
            c = [v * (1 + (m - 1) * w) for v, m in zip(c, SHADOW_TINT)]
        else:
            w = (t - 0.5) * 2
            c = [v * (1 + (m - 1) * w) for v, m in zip(c, LIGHT_TINT)]
        out.append([min(1.0, max(0.0, v)) for v in c])
    return out


RAMP_RGB = {k: grade([hexc(c) for c in v[0]]) for k, v in RAMPS.items()}
# Grain: a little random noise on each texel's shade breaks the steps into the uneven pixel
# texture of the burlap, planks and stone in the backdrops (an ordered dither reads as a regular
# checker instead). Seeded per icon, so rebuilds are identical. Rough materials get more.
GRIT_ROUGH, GRIT_SHINY = 0.8, 0.35
GLINT = hexc("#fff2d6")             # warm near-white glint on shiny materials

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


# --- items: ores and logs ----------------------------------------------------------------
import random


def rock(parent, name, c, r, key, scale=(1, 1, 1), seed=0, subdiv=2, jitter=(0.82, 1.12)):
    """A faceted lump: an icosphere with each vertex pushed in or out at random."""
    rng = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=r)
    for v in bm.verts:
        v.co *= rng.uniform(*jitter)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(c) @ Matrix.Diagonal((*scale, 1)), verts=bm.verts)
    obj = finish(new_obj(name, bm, parent), key, bevel=0)
    for p in obj.data.polygons:
        p.use_smooth = False
    return obj


def cyl(parent, name, p0, p1, r0, key, r1=None, segs=16, smooth=True):
    """A cylinder (or cone, with r1) between two 3D points."""
    a, b = Vector(p0), Vector(p1)
    d = b - a
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r0, radius2=r0 if r1 is None else r1,
                          depth=d.length)
    rot = d.to_track_quat("Z", "Y").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation((a + b) / 2) @ rot, verts=bm.verts)
    obj = finish(new_obj(name, bm, parent), key, bevel=0)
    for p in obj.data.polygons:
        p.use_smooth = smooth
    # Keep the end caps flat even on a smooth-shaded body.
    for p in obj.data.polygons:
        if abs(Vector(p.normal).dot(d.normalized())) > 0.95:
            p.use_smooth = False
    return obj


def on_rock(scale, dx, dz, r=1.0):
    """A point on the front of a rock of radius r scaled by scale, in direction (dx, front, dz)."""
    d = Vector((dx, -0.85, dz)).normalized() * r * 0.9
    return (d.x * scale[0], d.y * scale[1], d.z * scale[2])


# ore id -> (host rock ramp, metal ramp or None, nugget spots (dx, dz, size))
ORES = {
    "stone":         ("rock", None, []),
    "coal":          ("coal", None, []),
    "iron_ore":      ("rock", "rust", [(-0.45, 0.25, 0.27), (0.3, 0.42, 0.22), (0.15, -0.3, 0.25)]),
    "silver_ore":    ("rock", "silver", [(-0.4, 0.3, 0.3), (0.38, 0.35, 0.26), (0.02, -0.28, 0.32)]),
    "gold_ore":      ("rock", "gold", [(-0.35, 0.2, 0.28), (0.38, 0.4, 0.22), (0.1, -0.35, 0.24)]),
    "cobalt_ore":    ("rockdark", "cobalt", [(-0.4, 0.25, 0.3), (0.35, 0.3, 0.26), (0.0, -0.3, 0.24)]),
    "starmetal_ore": ("rockdark", "starmetal", []),
    "copper_ore":    ("rock", "copper", [(-0.42, 0.28, 0.28), (0.34, 0.38, 0.24), (0.08, -0.32, 0.26)]),
    "tin_ore":       ("rockdark", "tin", [(-0.38, 0.32, 0.26), (0.36, 0.3, 0.24), (-0.05, -0.3, 0.28)]),
    "quartz":        ("rock", None, []),
    "obsidian":      ("obsidian", None, []),
    "bloodstone":    ("rockdark", "bloodstone", [(-0.4, 0.22, 0.3), (0.36, 0.36, 0.26), (0.05, -0.32, 0.28)]),
    "voidstone":     ("rockdark", None, []),
    "aetherite_ore": ("rockdark", None, []),
}
# ore id -> the ramp of the six-sided crystals growing out of its rock.
CRYSTALS = {"starmetal_ore": "starmetal", "quartz": "quartz", "voidstone": "voidstone", "aetherite_ore": "aether"}


def make_ore(ore_id):
    host, metal, spots = ORES[ore_id]

    def prop(root):
        scale = (1.1, 0.85, 0.95)
        rock(root, "SM_Ore_Rock", (0, 0, 0), 1.0, host, scale, seed=sum(map(ord, ore_id)))
        if ore_id == "stone":
            rock(root, "SM_Ore_Pebble", (0.95, -0.35, -0.5), 0.42, host, (1.2, 0.9, 0.8), seed=5)
        elif ore_id == "coal":
            rock(root, "SM_Ore_Lump", (-0.95, -0.3, -0.48), 0.45, host, (1.1, 0.9, 0.85), seed=9, subdiv=1)
        elif ore_id == "obsidian":
            # Volcanic glass: sharp, glossy facets, with a broken-off shard beside it.
            rock(root, "SM_Ore_Shard", (0.9, -0.35, -0.5), 0.45, host, (0.8, 0.8, 1.3), seed=13, subdiv=1,
                 jitter=(0.6, 1.3))
        for i, (dx, dz, s) in enumerate(spots):
            rock(root, f"SM_Ore_Nugget{i}", on_rock(scale, dx, dz), s, metal, (1.1, 0.9, 1.0), seed=i + 3,
                 subdiv=1, jitter=(0.8, 1.15))
        if ore_id in CRYSTALS:
            # Six-sided crystals growing out of the rock.
            crystal = CRYSTALS[ore_id]
            for i, (dx, dz, length, r, lean) in enumerate([(0.05, 0.6, 1.15, 0.2, -8), (-0.45, 0.45, 0.8, 0.16, -38),
                                                          (0.45, 0.4, 0.75, 0.15, 34)]):
                base = Vector(on_rock(scale, dx, dz, 0.7))
                axis = Vector((math.sin(math.radians(lean)), -0.25, math.cos(math.radians(lean)))).normalized()
                mid = base + axis * length * 0.72
                cyl(root, f"SM_Ore_Crystal{i}", base, mid, r, crystal, segs=6, smooth=False)
                cyl(root, f"SM_Ore_Tip{i}", mid, mid + axis * length * 0.28, r, crystal, r1=0.0, segs=6, smooth=False)
        return (12, 0, 18)
    prop.__name__ = f"prop_{ore_id}"
    return prop


# wood -> (dark bark marks, branch stub)
LOGS = {"pine": (False, True), "birch": (True, False), "oak": (False, True), "maple": (False, False),
        "ash": (False, True), "cedar": (False, False), "ironwood": (False, True),
        "willow": (False, False), "elm": (False, True), "yew": (False, True), "blackthorn": (False, True),
        "redwood": (False, False), "ghostwood": (False, True), "elderwood": (False, True)}


def make_log(wood):
    marks, stub = LOGS[wood]
    bark, end = f"bark_{wood}", f"end_{wood}"

    def prop(root):
        L, R = 0.95, 0.5
        cyl(root, "SM_Log", (-L, 0, 0), (L, 0, 0), R, bark, segs=18)
        # Cut end: pale wood, one thick dark growth ring, the heart. (A thin ring or a pith dot
        # breaks up into a face at 32 texels.)
        for i, (r, key) in enumerate([(R * 0.9, end), (R * 0.64, bark), (R * 0.42, end)]):
            x = L + 0.004 + 0.006 * i
            cyl(root, f"SM_Log_End{i}", (x, 0, 0), (x + 0.006, 0, 0), r, key, segs=18, smooth=False)
        # Bark ridges along the log (front and top, the sides we see).
        for i, a in enumerate((25, 70, 115, 150)):
            y, z = -R * math.cos(math.radians(a)), R * math.sin(math.radians(a))
            cyl(root, f"SM_Log_Ridge{i}", (-L * 0.95, y * 1.02, z * 1.02), (L * 0.9, y * 1.02, z * 1.02), 0.035,
                bark, segs=6)
        if stub:
            base, top = (-0.25, -0.1, R * 0.7), (-0.4, -0.18, R + 0.28)
            cyl(root, "SM_Log_Stub", base, top, 0.11, bark, segs=10)
            d = (Vector(top) - Vector(base)).normalized()
            cyl(root, "SM_Log_StubEnd", Vector(top), Vector(top) + d * 0.01, 0.08, end, segs=10, smooth=False)
        if marks:
            for i, (x, a) in enumerate([(-0.7, 35), (-0.3, 75), (0.2, 25), (0.55, 70), (-0.55, 115),
                                            (0.05, 130), (0.65, 140), (-0.1, 20)]):
                c = (x, -R * math.cos(math.radians(a)), R * math.sin(math.radians(a)))
                rock(root, f"SM_Log_Mark{i}", c, 0.15, "birchmark", (0.45, 1.0, 1.0), seed=i, subdiv=1)
        return (15, -30, -50)
    prop.__name__ = f"prop_log_{wood}"
    return prop


def fish_outline(x0, x1, top, bot, peak, n=14):
    """Side view of a fish body from tail (x0) to nose (x1). peak (0-1) is where it is deepest,
    measured from the tail; the tail end keeps some depth for the tail fin to attach to."""
    a = math.log(0.5) / math.log(peak)
    prof = []
    for i in range(n + 1):
        t = i / n
        p = math.sin(math.pi * t ** a) ** 0.85
        prof.append((x0 + (x1 - x0) * t, max(p, 0.15) if i < n else 0.0))
    upper = [(x, top * p) for x, p in prof]
    lower = [(x, -bot * p) for x, p in reversed(prof[:-1])]
    return upper + lower, prof


# fish id -> body and markings. tail: (length, half height, notch depth).
FISH = {
    "raw_minnow":    dict(back="minnow", x=(-0.7, 0.75), top=0.24, bot=0.22, peak=0.55, tail=(0.36, 0.26, 0.2),
                          dorsal=[(-0.12, 0.2), (0.12, 0.2), (-0.14, 0.38)], stripe=True, eye=0.56),
    "raw_trout":     dict(back="trout", x=(-0.75, 0.8), top=0.3, bot=0.28, peak=0.55, tail=(0.36, 0.3, 0.1),
                          dorsal=[(-0.06, 0.26), (0.2, 0.27), (-0.06, 0.46)], band="troutband", eye=0.6,
                          spots=[(-0.42, 0.12), (-0.2, 0.18), (0.02, 0.12), (0.22, 0.18), (0.38, 0.1),
                                 (-0.3, -0.04), (0.12, -0.06)]),
    "raw_bass":      dict(back="bass", x=(-0.7, 0.75), top=0.42, bot=0.36, peak=0.62, tail=(0.32, 0.32, 0.0),
                          dorsal=[(-0.4, 0.3), (0.3, 0.38), (0.24, 0.58), (0.1, 0.5), (0.0, 0.6), (-0.12, 0.5),
                                  (-0.26, 0.54)], blotches=True, mouth=True, eye=0.54),
    "raw_salmon":    dict(back="salmon", x=(-0.8, 0.8), top=0.32, bot=0.3, peak=0.55, tail=(0.38, 0.32, 0.15),
                          dorsal=[(-0.05, 0.28), (0.18, 0.3), (-0.08, 0.48)], eye=0.62,
                          spots=[(-0.35, 0.18), (-0.05, 0.22), (0.25, 0.2)]),
    "raw_pike":      dict(back="pike", x=(-0.85, 0.9), top=0.2, bot=0.2, peak=0.42, tail=(0.32, 0.26, 0.12),
                          dorsal=[(-0.62, 0.15), (-0.36, 0.17), (-0.6, 0.33)], eye=0.68, spot_key="pikespot",
                          spots=[(-0.5, 0.06), (-0.3, 0.1), (-0.1, 0.06), (0.1, 0.1), (0.3, 0.06),
                                 (-0.4, -0.06), (-0.2, -0.04), (0.0, -0.06), (0.2, -0.04)]),
    "raw_tuna":      dict(back="tuna", x=(-0.62, 0.8), top=0.4, bot=0.38, peak=0.6, tail=(0.45, 0.58, 0.38),
                          dorsal=[(0.0, 0.34), (0.26, 0.34), (-0.06, 0.62)], finlets=True, eye=0.6),
    "raw_swordfish": dict(back="sword", x=(-0.7, 0.55), top=0.3, bot=0.27, peak=0.6, tail=(0.42, 0.5, 0.32),
                          dorsal=[(0.04, 0.26), (0.3, 0.24), (0.06, 0.72), (-0.05, 0.62)], bill=True, eye=0.42),
    "raw_perch":     dict(back="perch", x=(-0.7, 0.75), top=0.36, bot=0.3, peak=0.6, tail=(0.32, 0.3, 0.12),
                          dorsal=[(-0.3, 0.3), (0.25, 0.34), (0.0, 0.56), (-0.2, 0.5)], blotches=True, eye=0.56),
    "raw_carp":      dict(back="carp", x=(-0.7, 0.75), top=0.44, bot=0.4, peak=0.55, tail=(0.34, 0.36, 0.14),
                          dorsal=[(-0.35, 0.34), (0.3, 0.4), (0.1, 0.58), (-0.3, 0.5)], mouth=True, eye=0.58),
    "raw_eel":       dict(back="eel", x=(-1.0, 1.0), top=0.14, bot=0.13, peak=0.5, tail=(0.18, 0.14, 0.0),
                          dorsal=[(-0.8, 0.1), (0.5, 0.12), (0.3, 0.2), (-0.7, 0.17)], eye=0.86),
    "raw_catfish":   dict(back="catfish", x=(-0.75, 0.75), top=0.3, bot=0.28, peak=0.65, tail=(0.32, 0.28, 0.1),
                          dorsal=[(0.05, 0.26), (0.25, 0.26), (0.08, 0.5)], mouth=True, whiskers=True, eye=0.5),
    "raw_sturgeon":  dict(back="sturgeon", x=(-0.9, 0.8), top=0.24, bot=0.22, peak=0.45, tail=(0.4, 0.32, 0.2),
                          dorsal=[(-0.55, 0.2), (-0.35, 0.22), (-0.55, 0.38)], eye=0.6, spot_key="petal",
                          spots=[(-0.5, 0.16), (-0.3, 0.18), (-0.1, 0.18), (0.1, 0.18), (0.3, 0.16), (0.5, 0.12)]),
    "raw_marlin":    dict(back="marlin", x=(-0.7, 0.55), top=0.28, bot=0.25, peak=0.6, tail=(0.42, 0.52, 0.34),
                          dorsal=[(-0.2, 0.26), (0.35, 0.24), (0.2, 0.78), (-0.05, 0.7)], bill=True, eye=0.42),
    "raw_gloomfin":  dict(back="gloom", x=(-0.7, 0.7), top=0.36, bot=0.34, peak=0.6, tail=(0.34, 0.4, 0.2),
                          dorsal=[(-0.1, 0.3), (0.2, 0.32), (0.0, 0.62)], mouth=True, lure=True, eye=0.5,
                          spot_key="aether", spots=[(-0.4, 0.08), (-0.15, 0.12), (0.1, 0.08), (0.32, 0.12)]),
}


def make_fish(fish_id, cooked=False):
    """A fish item. cooked: the same fish roasted whole: golden-brown skin, a crisp belly,
    charred grill marks and the white eye of a cooked fish, with the raw markings gone."""
    s = FISH[fish_id]
    if cooked:
        s = {k: v for k, v in s.items() if k not in ("stripe", "band", "spots", "blotches", "lure")}

    def prop(root):
        x0, x1 = s["x"]
        back = "cooked" if cooked else s["back"]
        outline, prof = fish_outline(x0, x1, s["top"], s["bot"], s["peak"])
        slab(root, "SM_Fish_Body", outline, back, 0.3, bevel=0.08)
        # Pale belly over the lower half, inset so the bevelled edge stays the back colour.
        if s["back"] != "minnow" or cooked:
            line = [(x, -0.18 * s["bot"] * p) for x, p in prof[1:-2]]
            under = [(x, -0.9 * s["bot"] * p) for x, p in reversed(prof[1:-2])]
            slab(root, "SM_Fish_Belly", line + under, "crisp" if cooked else "belly", 0.02, y=-0.155, bevel=0)
        if cooked:
            for i, x in enumerate((-0.32, 0.0, 0.32)):
                rod(root, f"SM_Fish_Grill{i}", (x - 0.1, -0.7 * s["bot"]), (x + 0.12, 0.75 * s["top"]), 0.032,
                    "dark", y=-0.17)
        h0 = 0.15 * s["top"]
        ln, th, notch = s["tail"]
        slab(root, "SM_Fish_Tail", [(x0 + 0.08, h0), (x0 - ln, th), (x0 - ln + notch, 0), (x0 - ln, -th),
                                    (x0 + 0.08, -h0)], back, 0.1)
        slab(root, "SM_Fish_Dorsal", s["dorsal"], back, 0.08, bevel=0.02)
        px = x1 - 0.48
        slab(root, "SM_Fish_Pectoral", [(px, -0.04), (px - 0.28, -0.16), (px - 0.2, -0.02)],
             "finyellow" if s.get("finlets") and not cooked else back, 0.04, y=-0.17, bevel=0)
        if s.get("stripe"):
            slab(root, "SM_Fish_Stripe", lens(x0 + 0.1, x1 - 0.2, 0.035), "dark", 0.02, y=-0.16, bevel=0)
        if s.get("band"):
            slab(root, "SM_Fish_Band", lens(x0 + 0.12, x1 - 0.12, 0.07, cz=0.02), s["band"], 0.02, y=-0.162,
                 bevel=0)
        for i, (x, z) in enumerate(s.get("spots", [])):
            ball(root, f"SM_Fish_Spot{i}", (x, z), 0.045, s.get("spot_key", "dark"), y=-0.17, squash=0.4)
        if s.get("blotches"):
            for i, x in enumerate((-0.45, -0.2, 0.05, 0.3)):
                ball(root, f"SM_Fish_Blotch{i}", (x, 0.02), 0.08, "dark", y=-0.17, squash=0.35)
        if s.get("mouth"):
            slab(root, "SM_Fish_Mouth", [(x1 + 0.01, -0.02), (x1 - 0.22, -0.06), (x1 - 0.02, -0.08)], "dark",
                 0.02, y=-0.165, bevel=0)
        if s.get("finlets"):
            for i, x in enumerate((-0.5, -0.38, -0.26)):
                for side in (1, -1):
                    z = side * (0.12 + 0.05 * i)
                    slab(root, f"SM_Fish_Finlet{i}{side}", [(x - 0.05, z), (x + 0.05, z), (x - 0.06, z + side * 0.1)],
                         back if cooked else "finyellow", 0.05, bevel=0)
            slab(root, "SM_Fish_Dorsal2", [(-0.3, 0.26), (-0.12, 0.3), (-0.32, 0.42)], back if cooked else "finyellow",
                 0.05, bevel=0)
        if s.get("bill"):
            rod(root, "SM_Fish_Bill", (x1 - 0.1, 0.04), (x1 + 0.7, 0.07), 0.045, back)
        if s.get("whiskers"):
            for i, (ex, ez) in enumerate([(x1 + 0.4, -0.3), (x1 + 0.42, 0.02), (x1 + 0.3, -0.42)]):
                rod(root, f"SM_Fish_Whisker{i}", (x1 - 0.05, -0.04), (ex, ez), 0.025, "dark", y=-0.17)
        if s.get("lure"):
            # A glowing lure on a stalk from the head, for the deep-water fish.
            rod(root, "SM_Fish_LureStalk", (x1 - 0.25, 0.28), (x1 + 0.12, 0.66), 0.03, back, y=-0.05)
            ball(root, "SM_Fish_Lure", (x1 + 0.15, 0.68), 0.1, s["spot_key"], y=-0.08)
        ball(root, "SM_Fish_Eye", (s["eye"], 0.06), 0.065, "petal" if cooked else "dark", y=-0.16)
        return 30   # steeper than the skill fish, so the item fills its slot
    prop.__name__ = f"prop_{'cooked' if cooked else 'raw'}_{fish_id[4:]}"
    return prop


# --- herbs: each a sprig, recognisable on its own ----------------------------------------
def prop_mint(root):
    # Opposite pairs of broad, bright leaves up a square stem, small leaves at the tip.
    rod(root, "SM_Mint_Stem", (0, -1.0), (0, 0.62), 0.045, "stem", y=0.06)
    for i, (z, ln, h) in enumerate([(-0.62, 0.62, 0.27), (-0.18, 0.56, 0.25), (0.22, 0.46, 0.21)]):
        leaf(root, f"SM_Mint_L{i}", (0.03, z), 28, ln, h, "mint", ridge=0.09)
        leaf(root, f"SM_Mint_R{i}", (-0.03, z), 152, ln, h, "mint", ridge=0.09)
    for i, ang in enumerate((60, 90, 120)):
        leaf(root, f"SM_Mint_Top{i}", (0, 0.55), ang, 0.4, 0.15, "mint", y=-0.05, ridge=0.07)
    return 12


def prop_sage(root):
    # A fan of soft, oval, grey-green leaves on three stems.
    for j, (dx, lean) in enumerate([(-0.5, 128), (0.0, 92), (0.5, 56)]):
        top = (dx * 1.1, 0.75 - abs(dx) * 0.3)
        rod(root, f"SM_Sage_Stem{j}", (0, -1.0), top, 0.04, "stem", y=0.08)
        for i, t in enumerate((0.35, 0.7)):
            bx, bz = dx * 1.1 * t, -1.0 + (top[1] + 1.0) * t
            for side in (-1, 1):
                leaf(root, f"SM_Sage_L{j}{i}{side}", (bx, bz), lean + side * 42, 0.55, 0.22,
                     "sage", y=-0.02 * i, ridge=0.08)
        leaf(root, f"SM_Sage_Tip{j}", top, lean, 0.5, 0.2, "sage", y=-0.08, ridge=0.08)
    return 0


def prop_thyme(root):
    # Woody twigs crowded with tiny dark leaves.
    for j, (tx, tz) in enumerate([(-0.65, 0.65), (-0.05, 1.0), (0.6, 0.7)]):
        rod(root, f"SM_Thyme_Twig{j}", (0, -1.0), (tx, tz), 0.04, "twig", y=0.05, segs=8)
        ang = math.degrees(math.atan2(tz + 1.0, tx))
        for i in range(7):
            t = 0.28 + 0.12 * i
            bx, bz = tx * t, -1.0 + (tz + 1.0) * t
            side = 1 if i % 2 else -1
            leaf(root, f"SM_Thyme_L{j}{i}", (bx, bz), ang + side * 50, 0.24, 0.09, "thyme", y=-0.03, ridge=0.04,
                 n=6)
        leaf(root, f"SM_Thyme_Tip{j}", (tx, tz), ang, 0.18, 0.08, "thyme", y=-0.04, ridge=0.04, n=6)
    return 8


def prop_lavender(root):
    # Three stems, each tipped with a dense purple flower spike.
    for j, (tx, tz) in enumerate([(-0.55, 0.45), (0.0, 0.62), (0.5, 0.42)]):
        rod(root, f"SM_Lav_Stem{j}", (0, -1.0), (tx, tz), 0.035, "stem", y=0.04, segs=8)
        ang = math.degrees(math.atan2(tz + 1.0, tx))
        c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
        leaf(root, f"SM_Lav_Spike{j}", (tx - c * 0.05, tz - s * 0.05), ang, 0.72, 0.13, "lavender", y=-0.04,
             ridge=0.12)
        # Buds bump the outline of the spike.
        for i in range(4):
            u = 0.12 + 0.15 * i
            for side in (-1, 1):
                w = 0.11 * side
                ball(root, f"SM_Lav_Bud{j}{i}{side}", (tx + c * u - s * w, tz + s * u + c * w), 0.075, "lavender",
                     y=-0.06)
    for side in (-1, 1):
        leaf(root, f"SM_Lav_Leaf{side}", (0, -0.85), 90 - side * 52, 0.65, 0.07, "stem", y=-0.08, ridge=0.04)
    return 0


def prop_moonpetal(root):
    # A pale, glowing six-petalled flower on a dark stem.
    rod(root, "SM_Moon_Stem", (0.1, -1.0), (0, 0.15), 0.045, "stem", y=0.08)
    for side in (-1, 1):
        leaf(root, f"SM_Moon_Leaf{side}", (0.06, -0.6), 90 - side * 55, 0.6, 0.18, "greendark", y=0.04, ridge=0.08)
    for i in range(6):
        leaf(root, f"SM_Moon_Petal{i}", (0, 0.4), 90 + 60 * i, 0.58, 0.22, "moon", y=-0.05, ridge=0.1)
    ball(root, "SM_Moon_Core", (0, 0.4), 0.14, "petal", y=-0.15)
    return 0


def prop_bloodroot(root):
    # The prize is the root: thick, gnarled and blood red, with a leaf and a small white flower.
    spine = [(0.05, 0.05), (-0.08, -0.3), (0.06, -0.62), (-0.04, -1.0)]
    for i in range(len(spine) - 1):
        r = 0.17 - 0.04 * i
        rod(root, f"SM_Blood_Root{i}", spine[i], spine[i + 1], r, "blood")
        ball(root, f"SM_Blood_Knot{i}", spine[i], r * 1.08, "blood")
    for i, (p0, p1) in enumerate([((-0.06, -0.3), (-0.48, -0.55)), ((0.05, -0.55), (0.42, -0.82)),
                                  ((-0.06, -0.12), (-0.36, -0.2))]):
        rod(root, f"SM_Blood_Tendril{i}", p0, p1, 0.04, "blood", y=-0.02)
    for side in (-1, 1):
        leaf(root, f"SM_Blood_Leaf{side}", (0.03, 0.1), 90 - side * 40, 0.7, 0.26, "green", y=0.05, ridge=0.1)
    rod(root, "SM_Blood_FlowerStem", (0.04, 0.1), (0.06, 0.78), 0.03, "stem", y=-0.02)
    for i in range(5):
        leaf(root, f"SM_Blood_Petal{i}", (0.06, 0.82), 90 + 72 * i, 0.22, 0.1, "petal", y=-0.08, ridge=0.04, n=6)
    return 12


def prop_starbloom(root):
    # A five-pointed golden flower that glows, on a stem with two leaves.
    rod(root, "SM_Star_Stem", (-0.05, -1.0), (0, 0.2), 0.045, "stem", y=0.08)
    for side in (-1, 1):
        leaf(root, f"SM_Star_Leaf{side}", (-0.03, -0.55), 90 - side * 50, 0.6, 0.2, "green", y=0.04, ridge=0.08)
    star = []
    for i in range(10):
        r = 0.72 if i % 2 == 0 else 0.3
        a = math.radians(90 + 36 * i)
        star.append((r * math.cos(a), 0.42 + r * math.sin(a)))
    # No centre dot or bevel: on a 32-texel star they read as a face. The glow comes from the
    # radial shading instead.
    slab(root, "SM_Star_Flower", star, "starbloom", 0.14, y=-0.05, bevel=0)
    return 0


def prop_nettle(root):
    # A tall square stem with opposite pairs of narrow, pointed, dark leaves.
    rod(root, "SM_Nettle_Stem", (0, -1.0), (0, 0.8), 0.045, "stem", y=0.06)
    for i, (z, ln, h) in enumerate([(-0.7, 0.66, 0.18), (-0.3, 0.6, 0.17), (0.1, 0.52, 0.15), (0.45, 0.4, 0.12)]):
        leaf(root, f"SM_Nettle_L{i}", (0.03, z), 32, ln, h, "nettle", ridge=0.08)
        leaf(root, f"SM_Nettle_R{i}", (-0.03, z), 148, ln, h, "nettle", ridge=0.08)
    leaf(root, "SM_Nettle_Top", (0, 0.72), 90, 0.32, 0.1, "nettle", y=-0.05, ridge=0.06)
    return 10


def prop_chamomile(root):
    # Three slim stems, each topped with a small white daisy around a golden centre.
    for j, (tx, tz) in enumerate([(-0.55, 0.35), (0.05, 0.62), (0.55, 0.3)]):
        rod(root, f"SM_Cham_Stem{j}", (0, -1.0), (tx, tz), 0.035, "stem", y=0.05, segs=8)
        for i in range(8):
            leaf(root, f"SM_Cham_Petal{j}{i}", (tx, tz), 22.5 + 45 * i, 0.3, 0.09, "petal", y=-0.04 - 0.01 * j,
                 ridge=0.04, n=6)
        ball(root, f"SM_Cham_Centre{j}", (tx, tz), 0.12, "gold", y=-0.1 - 0.01 * j)
    for side in (-1, 1):
        leaf(root, f"SM_Cham_Leaf{side}", (0, -0.7), 90 - side * 50, 0.5, 0.1, "green", y=0.02, ridge=0.04)
    return 0


def prop_rosemary(root):
    # Woody sprigs packed with needle leaves, a few small blue flowers.
    for j, (tx, tz) in enumerate([(-0.5, 0.75), (0.1, 1.0), (0.6, 0.6)]):
        rod(root, f"SM_Rose_Twig{j}", (0, -1.0), (tx, tz), 0.04, "twig", y=0.05, segs=8)
        ang = math.degrees(math.atan2(tz + 1.0, tx))
        for i in range(8):
            t = 0.25 + 0.1 * i
            bx, bz = tx * t, -1.0 + (tz + 1.0) * t
            side = 1 if i % 2 else -1
            leaf(root, f"SM_Rose_L{j}{i}", (bx, bz), ang + side * 35, 0.32, 0.05, "rosemary", y=-0.03, ridge=0.03,
                 n=6)
    for i, (x, z) in enumerate([(-0.32, 0.25), (0.1, 0.5), (0.4, 0.15)]):
        ball(root, f"SM_Rose_Flower{i}", (x, z), 0.08, "rosebloom", y=-0.1)
    return 6


def prop_wolfsbane(root):
    # A tall spike of hooded, deep blue-violet flowers above palmate leaves.
    rod(root, "SM_Wolf_Stem", (0, -1.0), (0.02, 0.85), 0.045, "stem", y=0.06)
    for i in range(5):
        z = -0.1 + 0.2 * i
        side = 1 if i % 2 else -1
        ball(root, f"SM_Wolf_Hood{i}", (0.12 * side, z), 0.15 - 0.012 * i, "wolfsbane", y=-0.06, squash=0.8)
        leaf(root, f"SM_Wolf_Lip{i}", (0.12 * side, z - 0.05), 270 + side * 30, 0.18, 0.08, "wolfsbane", y=-0.1,
             ridge=0.04, n=6)
    for k, ang in enumerate((40, 70, 110, 140)):
        leaf(root, f"SM_Wolf_Leaf{k}", (0, -0.65), ang, 0.6, 0.12, "greendark", y=0.04, ridge=0.06)
    return 4


def prop_nightshade(root):
    # Dark leaves, drooping purple star flowers and glossy black berries.
    rod(root, "SM_Night_Stem", (0, -1.0), (0.1, 0.4), 0.045, "stem", y=0.06)
    for side in (-1, 1):
        leaf(root, f"SM_Night_Leaf{side}", (0.04, -0.4), 90 - side * 55, 0.7, 0.26, "greendark", y=0.04, ridge=0.1)
    rod(root, "SM_Night_Branch", (0.06, 0.1), (-0.45, 0.55), 0.03, "stem", y=0.02)
    for i in range(5):
        leaf(root, f"SM_Night_Petal{i}", (-0.45, 0.55), 90 + 72 * i, 0.26, 0.1, "night", y=-0.06, ridge=0.04, n=6)
    ball(root, "SM_Night_Eye", (-0.45, 0.55), 0.06, "gold", y=-0.1)
    for i, (x, z) in enumerate([(0.35, 0.25), (0.52, 0.05), (0.25, 0.0), (0.45, 0.42)]):
        rod(root, f"SM_Night_BerryStem{i}", (0.1, 0.3), (x, z + 0.08), 0.02, "stem", y=0.0)
        ball(root, f"SM_Night_Berry{i}", (x, z), 0.13, "berry", y=-0.08)
    return 0


def prop_ghostcap(root):
    # Pale glowing mushrooms: a big cap and a small one beside it.
    for k, (cx, base, top, r, stem_r) in enumerate([(-0.15, -1.0, 0.25, 0.85, 0.16), (0.62, -1.0, -0.4, 0.42, 0.09)]):
        rod(root, f"SM_Ghost_Stem{k}", (cx, base), (cx, top), stem_r, "petal", y=0.04 - 0.1 * k)
        cap = [(x, z) for x, z in arc(cx, top - 0.05, r, 0, 180, 16)]
        slab(root, f"SM_Ghost_Cap{k}", cap, "ghost", 0.5 - 0.2 * k, y=-0.05 - 0.1 * k, bevel=0.06)
        slab(root, f"SM_Ghost_Gills{k}", [(cx - r * 0.9, top - 0.05), (cx + r * 0.9, top - 0.05),
                                         (cx + r * 0.7, top - 0.16), (cx - r * 0.7, top - 0.16)],
             "dark", 0.3 - 0.1 * k, y=-0.02 - 0.1 * k, bevel=0)
    return 0


def prop_embervine(root):
    # A twisting vine whose flame-shaped leaves glow like embers.
    pts = [(-0.55, -1.0), (-0.1, -0.6), (-0.45, -0.15), (0.05, 0.25), (-0.2, 0.7), (0.3, 0.95)]
    for i in range(len(pts) - 1):
        rod(root, f"SM_Ember_Vine{i}", pts[i], pts[i + 1], 0.05, "twig", y=0.05, segs=8)
    for i, ((x, z), ang) in enumerate(zip(pts[1:], (20, 160, 30, 150, 60))):
        leaf(root, f"SM_Ember_Leaf{i}", (x, z), ang, 0.5, 0.17, "fire", y=-0.03, ridge=0.08)
    for i, (x, z) in enumerate([(0.3, -0.5), (-0.6, 0.35), (0.4, 0.45)]):
        ball(root, f"SM_Ember_Spark{i}", (x, z), 0.07, "hot", y=-0.06)
    return 0


HERBS = {"mint": prop_mint, "sage": prop_sage, "thyme": prop_thyme, "lavender": prop_lavender,
         "moonpetal": prop_moonpetal, "bloodroot": prop_bloodroot, "starbloom": prop_starbloom,
         "nettle": prop_nettle, "chamomile": prop_chamomile, "rosemary": prop_rosemary,
         "wolfsbane": prop_wolfsbane, "nightshade": prop_nightshade, "ghostcap": prop_ghostcap,
         "embervine": prop_embervine}

ITEM_PROPS = ([(f"item_{o}", make_ore(o)) for o in ORES] + [(f"item_{w}_logs", make_log(w)) for w in LOGS]
              + [(f"item_{f}", make_fish(f)) for f in FISH] + [(f"item_{h}", p) for h, p in HERBS.items()])


# --- gear, crops, cooked food, monster drops and the Quests / Shop buttons ---------------
GEAR_RAMPS = {
    "cloth_purple": (["#140c1e", "#24142e", "#3a2048", "#563266", "#744a86", "#9468a6"], False, False),
    "cloth_cream":  (["#3a3028", "#5e5244", "#8a7c66", "#b4a68a", "#d8ccb0", "#eee6d0"], False, False),
    "cloth_red":    (["#1e080a", "#3a1014", "#5e1a1e", "#86282a", "#a83c36", "#c8584a"], False, False),
    "cloth_straw":  (["#2e2410", "#4e3e1c", "#76602c", "#9c8240", "#c0a65a", "#dcc67c"], False, False),
    "cloth_navy":   (["#0a0e1c", "#121a30", "#1e2a48", "#2e4064", "#425a84", "#5e78a4"], False, False),
    "cloth_forest": (["#0c140c", "#162216", "#223422", "#324a2e", "#46623c", "#5e7c4c"], False, False),
    "cloth_star":   (["#0a0a22", "#12143a", "#1c2058", "#2a3278", "#3e4a9a", "#5a68bc"], False, False),
    "cloth_canvas": (["#24201a", "#3a342a", "#56503e", "#746c54", "#948a6c", "#b2a888"], False, False),
    "oilskin":      (["#3a2a06", "#62480c", "#94701a", "#c49c2a", "#e0bc44", "#f2d872"], True, False),
    "parchment":    (["#3a2e1c", "#5e4c30", "#8a7448", "#b49c66", "#d6c08a", "#ecdcac"], False, False),
    "slime":        (["#0a1e0e", "#123a18", "#1e5c24", "#2e8432", "#4caa44", "#86d66a"], True, False),
    "fur":          (["#141416", "#22232a", "#363842", "#4e525c", "#6a6e76", "#8c9096"], False, False),
    "furdark":      (["#0a0a0c", "#121218", "#1c1c24", "#2a2a34", "#3a3a46"], False, False),
    "hide":         (["#141a14", "#222a20", "#343e2e", "#4a5640", "#626e52", "#7e8866"], False, False),
    "cooked":       (["#1e0e06", "#3a1c0c", "#5e3014", "#86481e", "#a8662c", "#c8884a"], True, False),
    "crisp":        (["#3a1c08", "#5e3412", "#8a5420", "#b47a34", "#d8a052", "#ecc47a"], True, False),
    "cabbage":      (["#0e1e10", "#1a3a1c", "#2c5a2a", "#46803c", "#68a452", "#9cc87a"], False, False),
    "carrot":       (["#3a1404", "#62220a", "#923812", "#c0561c", "#e07a2c", "#f4a050"], False, False),
    "corn":         (["#3a2a06", "#62480c", "#94701a", "#c49c2a", "#e4c444", "#f6e284"], True, False),
    "husk":         (["#1e2410", "#34401c", "#52602c", "#74823e", "#9aa458"], False, False),
    "potato":       (["#24160c", "#3e2816", "#5e4024", "#7e5a34", "#9c7848", "#b89660"], False, False),
    "pumpkin":      (["#3a1206", "#62200a", "#963612", "#c8561e", "#e87c2e", "#f8a64c"], False, False),
    "wheat":        (["#3a2a0e", "#5e4618", "#8a6a26", "#b48e38", "#d4b052", "#ecd07a"], False, False),
    "burlap":       (["#1e160e", "#34281a", "#4e3e28", "#6a5638", "#867050", "#a28c68"], False, False),
    "pearl":        (["#4a4a58", "#7a7a8c", "#a8a8b8", "#d4d4de", "#f4f2f8"], True, False),
    "nacre":        (["#1a1e2c", "#2e3446", "#4a5268", "#6e7a90", "#9aa6ba", "#c8d2de"], True, False),
    "emerald":      (["#04140a", "#082a14", "#0e4a22", "#187034", "#2ea04c", "#6cd880"], True, False),
    "sap":          (["#3a1c04", "#6a3608", "#a4580e", "#d8861c", "#f4b648", "#ffe29a"], True, False),
    "renewal":      (["#0e2a10", "#1c4a1a", "#2e7a26", "#58a838", "#9ed456", "#e2f8a0"], True, True),
    "bronze":       (["#20140a", "#3a2410", "#5e3c1a", "#845826", "#a87838", "#c89a56"], True, False),
}
RAMPS.update(GEAR_RAMPS)
RAMP_RGB.update({k: grade([hexc(c) for c in v[0]]) for k, v in GEAR_RAMPS.items()})


def sym(right):
    """A left-right symmetric outline from its right half (top to bottom, all x > 0)."""
    return list(right) + [(-x, z) for x, z in reversed(right)]


def shift(pts, dx=0.0, dz=0.0, s=1.0):
    return [(x * s + dx, z * s + dz) for x, z in pts]


def ellipse(cx, cz, rx, rz, n=18):
    return [(cx + rx * math.cos(2 * math.pi * i / n), cz + rz * math.sin(2 * math.pi * i / n)) for i in range(n)]


def heart(cx, cz, s):
    pts = [(0, -0.4)] + arc(0.19, 0.06, 0.19, -40, 175, 9) + arc(-0.19, 0.06, 0.19, 5, 220, 9)
    return shift(pts, cx, cz, s)


def blob(parent, name, c, r, key, scale=(1, 1, 1)):
    """A sphere stretched along x, y and z (ball only squashes in depth)."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=18, v_segments=12, radius=r)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(c) @ Matrix.Diagonal((*scale, 1)), verts=bm.verts)
    return finish(new_obj(name, bm, parent), key, bevel=0)


def torus(parent, name, c, R, r, key, axis="y", U=28, V=8):
    """A ring of radius R and tube r: facing the camera (axis y) or lying flat (axis z)."""
    bm = bmesh.new()
    grid = []
    for i in range(U):
        u = 2 * math.pi * i / U
        row = []
        for j in range(V):
            v = 2 * math.pi * j / V
            a, b, d = (R + r * math.cos(v)) * math.cos(u), (R + r * math.cos(v)) * math.sin(u), r * math.sin(v)
            p = (a, d, b) if axis == "y" else (a, b, d)
            row.append(bm.verts.new((c[0] + p[0], c[1] + p[1], c[2] + p[2])))
        grid.append(row)
    for i in range(U):
        for j in range(V):
            bm.faces.new((grid[i][j], grid[(i + 1) % U][j], grid[(i + 1) % U][(j + 1) % V], grid[i][(j + 1) % V]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return finish(new_obj(name, bm, parent), key, bevel=0)


def coin(parent, name, c, r, key, thick=0.1, y=0.0):
    """A disc facing the camera."""
    return cyl(parent, name, (c[0], y - thick / 2, c[1]), (c[0], y + thick / 2, c[1]), r, key, segs=24)


def crystal(parent, name, base, axis, length, r, key):
    axis = Vector(axis).normalized()
    base = Vector(base)
    mid = base + axis * length * 0.72
    cyl(parent, f"{name}_Body", base, mid, r, key, segs=6, smooth=False)
    cyl(parent, f"{name}_Tip", mid, mid + axis * length * 0.28, r, key, r1=0.0, segs=6, smooth=False)


# Head gear ---------------------------------------------------------------------------------
def helm(root, main, trim, face="nasal", crest=None, lamp=False):
    """A metal helm, seen from the front: a domed skull, cheek guards, a brow band and the
    face opening (a T, two visor slits or an open face)."""
    ball(root, "SM_Helm_Dome", (0, 0.12), 0.8, main, squash=0.85)
    slab(root, "SM_Helm_Guard", [(-0.8, 0.12), (0.8, 0.12), (0.8, -0.5), (0.55, -0.85), (0.2, -0.78),
                                 (-0.2, -0.78), (-0.55, -0.85), (-0.8, -0.5)], main, 0.95, bevel=0.06)
    slab(root, "SM_Helm_Band", [(-0.83, 0.02), (0.83, 0.02), (0.83, 0.17), (-0.83, 0.17)], trim, 1.46, bevel=0.02)
    if face == "nasal":
        pts = [(-0.55, -0.06), (0.55, -0.06), (0.55, -0.28), (0.12, -0.28), (0.12, -0.72), (-0.12, -0.72),
               (-0.12, -0.28), (-0.55, -0.28)]
        slab(root, "SM_Helm_Face", pts, "dark", 0.04, y=-0.72, bevel=0)
    elif face == "visor":
        for i, z in enumerate((-0.1, -0.32)):
            slab(root, f"SM_Helm_Slit{i}", [(-0.56, z), (0.56, z), (0.56, z - 0.1), (-0.56, z - 0.1)], "dark",
                 0.04, y=-0.72, bevel=0)
        rod(root, "SM_Helm_Ridge", (0, -0.5), (0, 0.85), 0.05, trim, y=-0.66)
    else:
        slab(root, "SM_Helm_Face", ellipse(0, -0.42, 0.44, 0.36), "dark", 0.04, y=-0.72, bevel=0)
    if crest == "ridge":
        slab(root, "SM_Helm_Crest", [(-0.09, 0.6), (0.09, 0.6), (0.09, 1.08), (-0.09, 1.08)], trim, 1.2, bevel=0.03)
    elif crest == "plume":
        for i, ang in enumerate((60, 85, 110)):
            leaf(root, f"SM_Helm_Plume{i}", (0.0, 0.82), ang, 0.62, 0.16, "cloth_red", y=0.1, ridge=0.08)
    if lamp:
        cyl(root, "SM_Helm_Lamp", (0, -0.55, 0.45), (0, -0.85, 0.45), 0.2, "iron")
        ball(root, "SM_Helm_Flame", (0, 0.45), 0.13, "fire", y=-0.88)
    return (10, 0, -18)


def hood(root, main, trim, gem=None, eyes=None, feather=None, leaf_key=None):
    """A jacket hood: a rounded hood over the shoulders, open all the way down the front, its
    edge lined, the face lost in shadow, drawstrings hanging either side of the opening."""
    right = [(0.15, 1.02), (0.5, 0.92), (0.74, 0.58), (0.8, 0.1), (0.82, -0.35), (0.98, -0.7), (1.05, -0.97)]
    slab(root, "SM_Hood", sym(right), main, 0.75, bevel=0.08)
    slab(root, "SM_Hood_Hem", [(-1.07, -0.99), (1.07, -0.99), (1.03, -0.82), (-1.03, -0.82)], trim, 0.78, bevel=0.02)
    # Lined edge round the face, running down into the jacket front; the face in shadow ends at
    # the chin, and the two sides meet in a zip below it.
    lining = arc(0, 0.14, 0.58, 0, 180, 16) + [(-0.58, -0.16), (-0.12, -0.99), (0.12, -0.99), (0.58, -0.16)]
    face = arc(0, 0.14, 0.44, 0, 180, 16) + [(-0.44, -0.12), (0, -0.5), (0.44, -0.12)]
    slab(root, "SM_Hood_Rim", lining, trim, 0.04, y=-0.4, bevel=0.02)
    slab(root, "SM_Hood_Face", face, "dark", 0.04, y=-0.43, bevel=0)
    rod(root, "SM_Hood_Zip", (0, -0.5), (0, -0.99), 0.03, "dark", y=-0.43, segs=6)
    for side in (-1, 1):
        rod(root, f"SM_Hood_String{side}", (side * 0.4, -0.22), (side * 0.46, -0.72), 0.035, "string", y=-0.46,
            segs=6)
        ball(root, f"SM_Hood_Aglet{side}", (side * 0.46, -0.76), 0.06, trim, y=-0.46)
    if gem:
        ball(root, "SM_Hood_Gem", (0, 0.84), 0.1, gem, y=-0.4)
    if eyes:
        for side in (-1, 1):
            ball(root, f"SM_Hood_Eye{side}", (side * 0.13, 0.06), 0.06, eyes, y=-0.45)
    if feather:
        leaf(root, "SM_Hood_Feather", (0.58, 0.55), 40, 0.8, 0.15, feather, y=-0.42, ridge=0.05)
    if leaf_key:
        for i, ang in enumerate((45, 80, 120)):
            leaf(root, f"SM_Hood_Leaf{i}", (0.05, 0.92), ang, 0.45, 0.15, leaf_key, y=-0.25, ridge=0.07)
    return (8, 0, -14)


def cap(root, main, trim, style):
    """Soft head gear: a wide straw hat, a sou'wester, a flat cap with a pencil, or a bandana."""
    if style == "wide":
        cyl(root, "SM_Hat_Brim", (0, 0, -0.06), (0, 0, 0.0), 1.05, main)
        cyl(root, "SM_Hat_Crown", (0, 0, 0.0), (0, 0, 0.58), 0.52, main, r1=0.44)
        cyl(root, "SM_Hat_Band", (0, 0, 0.0), (0, 0, 0.17), 0.54, trim, r1=0.52)
        return (24, 0, -8)
    if style == "souwester":
        blob(root, "SM_Hat_Crown", (0, 0, 0.05), 0.62, main, (1, 1, 0.95))
        cyl(root, "SM_Hat_Brim", (0, 0, -0.22), (0, 0, 0.0), 1.02, main, r1=0.62)
        cyl(root, "SM_Hat_Band", (0, 0, 0.0), (0, 0, 0.13), 0.635, trim, r1=0.6)
        return (16, 0, -10)
    if style == "flat":
        blob(root, "SM_Cap_Crown", (0, 0.05, 0.1), 0.8, main, (1.05, 1.0, 0.62))
        cyl(root, "SM_Cap_Band", (0, 0.05, -0.28), (0, 0.05, -0.08), 0.8, trim, r1=0.82)
        blob(root, "SM_Cap_Bill", (0, -0.72, -0.2), 0.55, trim, (0.95, 0.75, 0.14))
        blob(root, "SM_Cap_Button", (0, 0.05, 0.6), 0.1, trim)
        cyl(root, "SM_Cap_Pencil", (0.55, -0.4, -0.1), (1.2, -0.15, 0.42), 0.07, "wood")
        cyl(root, "SM_Cap_PencilTip", (1.2, -0.15, 0.42), (1.32, -0.1, 0.52), 0.07, "dark", r1=0.0)
        return (24, 0, -16)
    # bandana
    blob(root, "SM_Bandana_Crown", (0, 0, 0.05), 0.72, main, (1, 1, 0.85))
    torus(root, "SM_Bandana_Band", (0, 0, -0.2), 0.7, 0.1, trim, axis="z")
    blob(root, "SM_Bandana_Knot", (0.7, 0.15, -0.18), 0.17, main)
    for i, ang in enumerate((-35, -70)):
        leaf(root, f"SM_Bandana_Tail{i}", (0.72, -0.22), ang, 0.55, 0.16, main, y=0.2, ridge=0.06)
    for i, (dx, dz) in enumerate([(-0.32, 0.28), (0.16, 0.42), (0.36, 0.06), (-0.08, 0.02)]):
        f = 1 - (dx / 0.72) ** 2 - ((dz - 0.05) / (0.72 * 0.85)) ** 2
        blob(root, f"SM_Bandana_Dot{i}", (dx, -0.72 * math.sqrt(max(0.05, f)), dz), 0.08, "cloth_cream",
             (1, 0.4, 1))
    return (12, 0, -20)


def circlet(root, front, back, flowers):
    """A wreath of leaves with a few flowers, seen tilted."""
    rx, rz = 0.85, 0.32
    torus_pts = 24
    for i in range(torus_pts):
        a = 2 * math.pi * i / torus_pts
        p0 = (rx * math.cos(a), rz * math.sin(a))
        p1 = (rx * math.cos(a + 0.3), rz * math.sin(a + 0.3))
        rod(root, f"SM_Circlet_Vine{i}", p0, p1, 0.04, "twig", y=0.0, segs=6)
    for i in range(12):
        a = 2 * math.pi * (i + 0.3) / 12
        x, z = rx * math.cos(a), rz * math.sin(a)
        tangent = math.degrees(math.atan2(rz * math.cos(a), -rx * math.sin(a)))
        is_back = math.sin(a) > 0
        leaf(root, f"SM_Circlet_Leaf{i}", (x, z), tangent + (25 if i % 2 else -25), 0.42, 0.15,
             back if is_back else front, y=0.12 if is_back else -0.12, ridge=0.07)
    for i, a in enumerate((215, 255, 295, 330)):
        x, z = rx * math.cos(math.radians(a)), rz * math.sin(math.radians(a))
        ball(root, f"SM_Circlet_Flower{i}", (x, z), 0.13, flowers[i % len(flowers)], y=-0.25)
    return (0, 0, 0)


# Body gear ---------------------------------------------------------------------------------
TUNIC_R = [(0.24, 0.86), (0.62, 0.8), (0.98, 0.48), (1.06, 0.02), (0.78, -0.04), (0.66, 0.32), (0.58, -0.3),
           (0.66, -0.95)]


def torso(root, main, trim, kind="tunic", belt="leather", buckle="gold", gem=None, extra=None):
    """A tunic, long coat or chainmail hauberk; a cuirass ("plate"); an apron; or a cape ("mantle")."""
    if kind in ("tunic", "coat", "hauberk"):
        right = TUNIC_R if kind != "coat" else TUNIC_R[:-1] + [(0.76, -1.18)]
        slab(root, "SM_Torso", sym(right), main, 0.5, bevel=0.07)
        slab(root, "SM_Torso_Collar", [(-0.34, 0.88), (0.34, 0.88), (0, 0.36)], trim, 0.02, y=-0.26, bevel=0)
        slab(root, "SM_Torso_Neck", [(-0.24, 0.87), (0.24, 0.87), (0, 0.48)], "dark", 0.02, y=-0.28, bevel=0)
        for side in (-1, 1):
            cuff = [(side * 0.78, -0.04), (side * 1.06, 0.02), (side * 1.03, 0.16), (side * 0.77, 0.1)]
            slab(root, f"SM_Torso_Cuff{side}", cuff, trim, 0.52, bevel=0.02)
        if kind == "coat":
            rod(root, "SM_Torso_Opening", (0, 0.48), (0, -1.15), 0.03, "dark", y=-0.27)
        slab(root, "SM_Torso_Belt", [(-0.61, -0.16), (0.61, -0.16), (0.61, -0.36), (-0.61, -0.36)], belt, 0.56,
             bevel=0.02)
        slab(root, "SM_Torso_Buckle", [(-0.11, -0.12), (0.11, -0.12), (0.11, -0.4), (-0.11, -0.4)], buckle, 0.04,
             y=-0.29, bevel=0.01)
    elif kind == "plate":
        right = [(0.26, 0.86), (0.6, 0.78), (0.72, 0.45), (0.6, 0.08), (0.54, -0.4), (0.66, -0.9)]
        slab(root, "SM_Plate", sym(right), main, 0.6, bevel=0.09)
        for side in (-1, 1):
            ball(root, f"SM_Plate_Pauldron{side}", (side * 0.72, 0.62), 0.32, main, squash=0.9)
            ball(root, f"SM_Plate_Rivet{side}", (side * 0.72, 0.62), 0.08, trim, y=-0.29)
        slab(root, "SM_Plate_Neck", [(-0.26, 0.87), (0.26, 0.87), (0.15, 0.66), (-0.15, 0.66)], "dark", 0.04,
             y=-0.31, bevel=0)
        rod(root, "SM_Plate_Ridge", (0, 0.62), (0, -0.32), 0.045, trim, y=-0.3)
        for i, z in enumerate((-0.46, -0.7)):
            slab(root, f"SM_Plate_Fauld{i}", [(-0.6, z), (0.6, z), (0.62, z - 0.1), (-0.62, z - 0.1)], trim, 0.04,
                 y=-0.31, bevel=0.01)
    elif kind == "apron":
        slab(root, "SM_Apron", sym([(0.3, 0.62), (0.34, 0.12), (0.72, -0.05), (0.76, -1.0)]), main, 0.14,
             bevel=0.05)
        for side in (-1, 1):
            rod(root, f"SM_Apron_Strap{side}", (side * 0.27, 0.6), (side * 0.14, 1.0), 0.05, trim)
            rod(root, f"SM_Apron_Tie{side}", (side * 0.72, -0.05), (side * 0.98, -0.32), 0.05, trim)
        rod(root, "SM_Apron_StrapTop", (-0.15, 1.0), (0.15, 1.0), 0.05, trim)
        slab(root, "SM_Apron_Pocket", [(-0.42, -0.32), (0.42, -0.32), (0.38, -0.74), (-0.38, -0.74)], trim, 0.03,
             y=-0.08, bevel=0.01)
        rod(root, "SM_Apron_Seam", (0, -0.33), (0, -0.73), 0.025, "dark", y=-0.1)
    else:   # mantle
        slab(root, "SM_Mantle", sym([(0.3, 0.8), (0.72, 0.62), (0.94, 0.1), (1.05, -0.95)]), main, 0.4,
             bevel=0.06)
        slab(root, "SM_Mantle_Opening", [(-0.06, 0.6), (0.06, 0.6), (0.24, -0.95), (-0.24, -0.95)], "dark", 0.02,
             y=-0.21, bevel=0)
        for side in (-1, 1):
            rod(root, f"SM_Mantle_Lapel{side}", (side * 0.08, 0.6), (side * 0.27, -0.95), 0.05, trim, y=-0.21)
        slab(root, "SM_Mantle_Collar", [(-0.42, 0.7), (0.42, 0.7), (0.52, 1.02), (-0.52, 1.02)], trim, 0.5,
             bevel=0.03)
        ball(root, "SM_Mantle_Clasp", (0, 0.62), 0.13, gem or buckle, y=-0.3)
    if extra:
        extra(root)
    return (6, 0, -14)


LEGS_R = [(0.6, 0.95), (0.68, 0.45), (0.64, -0.95), (0.14, -0.95), (0.05, 0.22)]


def legs(root, main, trim, kind="cloth", extra=None):
    """Trousers (cloth), armoured greaves (plate) or waders with a bib (waders)."""
    slab(root, "SM_Legs", sym(LEGS_R), main, 0.45, bevel=0.06)
    slab(root, "SM_Legs_Waist", [(-0.62, 0.78), (0.62, 0.78), (0.62, 0.97), (-0.62, 0.97)], trim, 0.5, bevel=0.02)
    if kind == "plate":
        for side in (-1, 1):
            ball(root, f"SM_Legs_Knee{side}", (side * 0.38, -0.2), 0.2, trim, y=-0.2, squash=0.6)
            for i, z in enumerate((0.3, -0.58)):
                band = [(side * 0.16, z), (side * 0.64, z), (side * 0.64, z - 0.1), (side * 0.16, z - 0.1)]
                slab(root, f"SM_Legs_Band{side}{i}", band, trim, 0.03, y=-0.235, bevel=0)
    else:
        for side in (-1, 1):
            cuff = [(side * 0.14, -0.8), (side * 0.64, -0.8), (side * 0.645, -0.96), (side * 0.135, -0.96)]
            slab(root, f"SM_Legs_Cuff{side}", cuff, trim, 0.48, bevel=0.02)
        rod(root, "SM_Legs_Seam", (0, 0.77), (0, 0.28), 0.025, "dark", y=-0.23)
    if kind == "waders":
        slab(root, "SM_Legs_Bib", [(-0.42, 0.95), (0.42, 0.95), (0.4, 1.35), (-0.4, 1.35)], main, 0.4, bevel=0.04)
        for side in (-1, 1):
            ball(root, f"SM_Legs_Clip{side}", (side * 0.32, 1.28), 0.06, "silver", y=-0.22)
    if extra:
        extra(root)
    return (6, 0, -12)


BOOT = [(-0.38, 0.95), (0.12, 0.95), (0.15, 0.05), (0.55, -0.1), (0.78, -0.35), (0.78, -0.58), (-0.42, -0.58),
        (-0.42, 0.2)]
LOW = [(-0.38, 0.22), (0.08, 0.22), (0.2, 0.0), (0.55, -0.12), (0.78, -0.35), (0.78, -0.58), (-0.42, -0.58),
       (-0.42, 0.05)]


def boots(root, main, trim, kind="boot", sole="dark", extra=None):
    """A pair of boots (or low shoes / clogs) side on, toes to the right, one behind the other."""
    low = kind in ("shoe", "clog")
    prof = LOW if low else BOOT
    for b, (dx, dz, y) in enumerate([(-0.34, 0.14, 0.32), (0.12, -0.12, -0.2)]):
        slab(root, f"SM_Boot{b}", shift(prof, dx, dz), main, 0.38, y=y, bevel=0.07)
        slab(root, f"SM_Boot_Sole{b}", shift([(-0.45, -0.56), (0.82, -0.56), (0.82, -0.72), (-0.45, -0.72)], dx, dz),
             sole, 0.42, y=y, bevel=0.03)
        top = [(-0.44, 0.06), (0.16, 0.06), (0.12, 0.24), (-0.44, 0.24)] if low else \
            [(-0.44, 0.72), (0.17, 0.72), (0.17, 0.98), (-0.44, 0.98)]
        slab(root, f"SM_Boot_Cuff{b}", shift(top, dx, dz), trim, 0.42, y=y, bevel=0.02)
        if kind == "plate":
            cap = [(0.2, -0.04), (0.55, -0.12), (0.8, -0.35), (0.8, -0.56), (0.2, -0.56)]
            slab(root, f"SM_Boot_Toe{b}", shift(cap, dx, dz), trim, 0.42, y=y, bevel=0.03)
    if extra:
        extra(root)
    return 0


# Tools and weapons -------------------------------------------------------------------------
def axe(root, head="metal", handle="wood", sap=None):
    rod(root, "SM_Axe_Handle", (0, -1.0), (0, 1.0), 0.08, handle)
    slab(root, "SM_Axe_Head", [(-0.04, 1.02), (-0.04, 0.46), (-0.32, 0.4), (-0.7, 0.1), (-0.82, 0.62),
                               (-0.74, 1.22), (-0.36, 1.0)], head, 0.16)
    slab(root, "SM_Axe_Poll", [(0.18, 0.52), (-0.04, 0.52), (-0.04, 0.94), (0.18, 0.94)], "iron", 0.2)
    rod(root, "SM_Axe_Grip", (0, -1.0), (0, -0.5), 0.095, "leather")
    if sap:
        ball(root, "SM_Axe_Sap", (0.02, 0.2), 0.13, sap, y=-0.08)
        ball(root, "SM_Axe_Drip", (0.05, -0.08), 0.08, sap, y=-0.08)
    return 35


def pickaxe(root, head="metal", handle="wood", gem=None):
    rod(root, "SM_Pick_Handle", (0, -1.0), (0, 0.8), 0.075, handle)
    slab(root, "SM_Pick_Head", arc(0, -0.2, 1.15, 160, 20, 14) + arc(0, -0.2, 0.98, 25, 155, 12), head, 0.16)
    if gem:
        rock(root, "SM_Pick_Geode", (0, -0.12, 0.88), 0.22, "rockdark", seed=4, subdiv=1)
        for i, (dx, lean) in enumerate([(-0.07, -25), (0.07, 20), (0.0, 0)]):
            crystal(root, f"SM_Pick_Crystal{i}", (dx, -0.2, 0.92), (math.sin(math.radians(lean)), -0.3, 1),
                    0.34, 0.08, gem)
    return 30


def sword(root, blade="metal", guard="gold", grip="leather", gem=None):
    slab(root, "SM_Sword_Blade", [(-0.12, -0.36), (0.12, -0.36), (0.12, 0.9), (0, 1.12), (-0.12, 0.9)], blade, 0.08)
    rod(root, "SM_Sword_Fuller", (0, -0.3), (0, 0.85), 0.025, "dark", y=-0.04)
    slab(root, "SM_Sword_Guard", [(-0.42, -0.48), (0.42, -0.48), (0.42, -0.34), (-0.42, -0.34)], guard, 0.18)
    rod(root, "SM_Sword_Grip", (0, -0.48), (0, -0.88), 0.07, grip)
    ball(root, "SM_Sword_Pommel", (0, -0.95), 0.12, guard)
    if gem:
        ball(root, "SM_Sword_Gem", (0, -0.41), 0.1, gem, y=-0.1)
    return 45


def bow(root, wood="wood", grip="leather", wrap=None):
    outer = arc(0.55, 0, 1.05, 115, 245, 14)
    inner = arc(0.55, 0, 0.86, 240, 120, 12)
    slab(root, "SM_Bow", outer + inner, wood, 0.14)
    slab(root, "SM_Bow_Grip", [(-0.52, -0.16), (-0.33, -0.16), (-0.33, 0.16), (-0.52, 0.16)], grip, 0.2)
    rod(root, "SM_Bow_String", outer[-1], outer[0], 0.05, "string")
    if wrap:
        for i, a in enumerate((140, 220)):
            x, z = 0.55 + 0.95 * math.cos(math.radians(a)), 0.95 * math.sin(math.radians(a))
            ball(root, f"SM_Bow_Wrap{i}", (x, z), 0.1, wrap, y=-0.05)
    return 35


def staff(root, wood="wood", orb="orb", prism=False):
    rod(root, "SM_Staff", (0, -0.85), (0, 0.5), 0.095, wood)
    for side in (-1, 1):
        slab(root, f"SM_Staff_Prong{side}", [(side * 0.06, 0.4), (side * 0.24, 0.5), (side * 0.38, 0.86),
                                             (side * 0.2, 0.68)], wood, 0.14)
    if prism:
        crystal(root, "SM_Staff_Prism", (0, 0, 0.45), (0, 0, 1), 0.9, 0.24, orb)
        cyl(root, "SM_Staff_PrismBase", (0, 0, 0.45), (0, 0, 0.3), 0.24, orb, r1=0.0, segs=6, smooth=False)
    else:
        ball(root, "SM_Staff_Orb", (0, 0.8), 0.34, orb)
    return 32


def tower_shield(root, face="shield", rim="metal", boss="gold"):
    right = [(0.55, 0.98), (0.68, 0.8), (0.68, -0.45), (0.5, -0.8), (0.22, -1.0)]
    pts = sym(right)
    slab(root, "SM_Shield_Rim", shift(pts, 0, 0.0, 1.1), rim, 0.16, y=0.06)
    slab(root, "SM_Shield_Face", pts, face, 0.2, bevel=0.05)
    rod(root, "SM_Shield_BandV", (0, 0.92), (0, -0.92), 0.06, rim, y=-0.1)
    rod(root, "SM_Shield_BandH", (-0.62, 0.25), (0.62, 0.25), 0.06, rim, y=-0.1)
    ball(root, "SM_Shield_Boss", (0, 0.25), 0.22, boss, y=-0.12, squash=0.5)
    return (8, 0, -16)


def pan(root, metal="iron", handle="wood", floor="dark"):
    cyl(root, "SM_Pan", (0, 0, -0.3), (0, 0, 0.12), 0.66, metal, r1=0.8)
    cyl(root, "SM_Pan_Floor", (0, 0, 0.12), (0, 0, 0.13), 0.68, floor)
    torus(root, "SM_Pan_Rim", (0, 0, 0.14), 0.8, 0.07, metal, axis="z")
    cyl(root, "SM_Pan_Handle", (0.78, 0, 0.0), (1.45, 0, 0.16), 0.09, handle)
    return (32, 0, -22)


def spade(root, blade="silver", handle="wood", gem=None):
    rod(root, "SM_Spade_Handle", (0, -0.15), (0, 1.0), 0.06, handle)
    rod(root, "SM_Spade_Grip", (-0.2, 1.05), (0.2, 1.05), 0.05, handle)
    for side in (-1, 1):
        rod(root, f"SM_Spade_Yoke{side}", (side * 0.2, 1.05), (0, 0.85), 0.04, handle)
    slab(root, "SM_Spade_Blade", [(-0.32, -0.1), (0.32, -0.1), (0.34, -0.7), (0.0, -1.05), (-0.34, -0.7)], blade,
         0.08)
    rod(root, "SM_Spade_Collar", (0, -0.15), (0, 0.12), 0.09, "iron")
    if gem:
        ball(root, "SM_Spade_Gem", (0, 0.0), 0.08, gem, y=-0.1)
    return 30


def fishing_rod(root, rod_key="wood", reel="silver", lure="moon"):
    cyl(root, "SM_Rod", (0, 0, -1.0), (0, 0, 1.05), 0.07, rod_key, r1=0.03)
    cyl(root, "SM_Rod_Grip", (0, 0, -1.0), (0, 0, -0.55), 0.095, "leather")
    cyl(root, "SM_Rod_Reel", (-0.08, 0, -0.45), (-0.24, 0, -0.45), 0.16, reel)
    rod(root, "SM_Rod_Line", (0, 1.05), (0.85, 0.2), 0.02, "string", y=-0.02)
    ball(root, "SM_Rod_Lure", (0.85, 0.12), 0.12, lure, y=-0.02)
    return 40


def sickle(root, blade="silver", handle="wood", flower=None):
    rod(root, "SM_Sickle_Handle", (0, -1.0), (0, -0.2), 0.08, handle)
    rod(root, "SM_Sickle_Ferrule", (0, -0.28), (0, -0.14), 0.095, "iron")
    outer = arc(0.48, -0.2, 0.62, 180, 0, 14)
    inner = arc(0.56, -0.26, 0.5, 5, 175, 12)
    slab(root, "SM_Sickle_Blade", outer + inner, blade, 0.06)
    if flower:
        for i in range(5):
            leaf(root, f"SM_Sickle_Petal{i}", (0.0, -0.45), 90 + 72 * i, 0.2, 0.08, flower, y=-0.12, ridge=0.03)
        ball(root, "SM_Sickle_Bud", (0.0, -0.45), 0.06, "gold", y=-0.15)
    return 15


def hammer(root, head="metal", handle="wood", band="gold", rune=None):
    rod(root, "SM_Hammer_Handle", (0, -1.0), (0, 0.55), 0.075, handle)
    rod(root, "SM_Hammer_Grip", (0, -1.0), (0, -0.45), 0.09, "leather")
    slab(root, "SM_Hammer_Head", [(-0.6, 0.45), (0.6, 0.45), (0.6, 0.95), (-0.6, 0.95)], head, 0.5, bevel=0.06)
    for side in (-1, 1):
        x0, x1 = (0.48, 0.68) if side > 0 else (-0.68, -0.48)
        slab(root, f"SM_Hammer_Cap{side}", [(x0, 0.42), (x1, 0.42), (x1, 0.98), (x0, 0.98)], band, 0.54, bevel=0.03)
    if rune:
        slab(root, "SM_Hammer_Rune", [(0, 0.88), (0.12, 0.7), (0, 0.52), (-0.12, 0.7)], rune, 0.04, y=-0.26,
             bevel=0)
    return 35


def chisel(root, blade="metal", handle="wood", ferrule="copper"):
    cyl(root, "SM_Chisel_Handle", (0, 0, 0.05), (0, 0, 1.0), 0.17, handle, r1=0.14)
    cyl(root, "SM_Chisel_Ferrule", (0, 0, -0.06), (0, 0, 0.12), 0.19, ferrule)
    slab(root, "SM_Chisel_Blade", [(-0.1, -0.05), (0.1, -0.05), (0.14, -0.85), (0.16, -1.05), (-0.16, -1.05),
                                   (-0.14, -0.85)], blade, 0.08)
    return 35


def mortar(root, bowl="quartz", pestle="rock", contents="moon", emblem="silver"):
    cyl(root, "SM_Mortar_Base", (0, 0, -0.85), (0, 0, -0.68), 0.46, bowl)
    cyl(root, "SM_Mortar_Bowl", (0, 0, -0.7), (0, 0, 0.12), 0.48, bowl, r1=0.78)
    torus(root, "SM_Mortar_Rim", (0, 0, 0.14), 0.76, 0.06, bowl, axis="z")
    cyl(root, "SM_Mortar_Contents", (0, 0, 0.1), (0, 0, 0.13), 0.7, contents)
    cyl(root, "SM_Mortar_Pestle", (0.15, 0, 0.0), (0.7, 0, 1.0), 0.11, pestle, r1=0.16)
    moon = arc(0, -0.32, 0.22, 60, 300, 10) + arc(0.1, -0.32, 0.17, 290, 70, 8)
    slab(root, "SM_Mortar_Moon", moon, emblem, 0.04, y=-0.66, bevel=0)
    return (20, 0, -10)


# Charms and trinkets -----------------------------------------------------------------------
def chain_loop(root, key):
    pts = arc(0, 0.15, 0.6, -60, 240, 14)
    for i in range(len(pts) - 1):
        rod(root, f"SM_Chain{i}", pts[i], pts[i + 1], 0.035, key, y=0.08, segs=6)
    for i, p in enumerate((pts[0], pts[-1])):
        rod(root, f"SM_ChainEnd{i}", p, (0, -0.42), 0.035, key, y=0.08, segs=6)


def amulet(root, chain="gold", rim="gold", gem="orb", shape="disc", extra=None):
    """A pendant on a chain: a disc, a big medallion, a glass-winged gem, a feather or a wooden
    disc with growth rings."""
    chain_loop(root, chain)
    if shape in ("disc", "medallion"):
        r = 0.52 if shape == "medallion" else 0.42
        coin(root, "SM_Amulet_Disc", (0, -0.42 - r), r, rim, thick=0.14)
        torus(root, "SM_Amulet_Edge", (0, -0.08, -0.42 - r), r - 0.03, 0.045, rim)
        ball(root, "SM_Amulet_Gem", (0, -0.42 - r), r * 0.45, gem, y=-0.1, squash=0.6)
    elif shape == "wings":
        for side in (-1, 1):
            wing = [(side * 0.12, -0.7), (side * 0.75, -0.38), (side * 0.92, -0.55), (side * 0.72, -0.82),
                    (side * 0.35, -0.9)]
            slab(root, f"SM_Amulet_Wing{side}", wing, "glass", 0.05, y=0.02, bevel=0.01)
        slab(root, "SM_Amulet_Drop", [(0, -0.4)] + arc(0, -0.85, 0.3, 30, -210, 14), rim, 0.14, bevel=0.03)
        slab(root, "SM_Amulet_Gem", shift([(0, -0.4)] + arc(0, -0.85, 0.3, 30, -210, 14), 0, -0.24, 0.72), gem,
             0.06, y=-0.08, bevel=0.02)
    elif shape == "feather":
        ball(root, "SM_Amulet_Bead", (0, -0.48), 0.12, rim)
        leaf(root, "SM_Amulet_Feather", (0, -0.55), -95, 1.0, 0.22, gem, y=-0.02, ridge=0.05)
        leaf(root, "SM_Amulet_Feather2", (0.05, -0.55), -70, 0.7, 0.15, "cloth_forest", y=0.05, ridge=0.04)
    else:   # woodgrain
        coin(root, "SM_Amulet_Wood", (0, -0.86), 0.46, rim, thick=0.16)
        for i, (r, key) in enumerate([(0.38, gem), (0.27, rim), (0.16, gem)]):
            coin(root, f"SM_Amulet_Ring{i}", (0, -0.86), r, key, thick=0.02, y=-0.09 - 0.01 * i)
    if extra:
        extra(root)
    return (6, 0, -10)


def moonfang(root):
    """Moonfang Blade: a pale blade with a glowing fuller, a crescent-moon guard whose horns
    curve up along the blade, a navy-wrapped grip and a moon set in the pommel."""
    slab(root, "SM_Moonfang_Blade", [(-0.14, -0.3), (0.14, -0.3), (0.13, 0.85), (0, 1.12), (-0.13, 0.85)], "silver",
         0.08)
    rod(root, "SM_Moonfang_Fuller", (0, -0.25), (0, 0.82), 0.035, "aether", y=-0.045)
    guard = arc(0, -0.2, 0.55, 195, 345, 14) + arc(0, -0.1, 0.44, 340, 200, 12)
    slab(root, "SM_Moonfang_Guard", guard, "silver", 0.16, bevel=0.03)
    ball(root, "SM_Moonfang_Gem", (0, -0.52), 0.1, "aether", y=-0.1)
    rod(root, "SM_Moonfang_Grip", (0, -0.62), (0, -0.98), 0.075, "cloth_navy")
    ball(root, "SM_Moonfang_Pommel", (0, -1.06), 0.13, "moon")
    return 45


def brooch(root, metal="gold", gem="bloodstone"):
    rod(root, "SM_Brooch_Pin", (-0.95, 0.05), (0.95, 0.05), 0.04, "iron", y=0.18)
    for i in range(12):
        a = 2 * math.pi * i / 12
        ball(root, f"SM_Brooch_Mane{i}", (0.66 * math.cos(a), 0.66 * math.sin(a)), 0.17, metal, squash=0.6)
    coin(root, "SM_Brooch_Disc", (0, 0), 0.6, metal, thick=0.16)
    slab(root, "SM_Brooch_Heart", heart(0, 0.05, 1.25), gem, 0.08, y=-0.1, bevel=0.03)
    return (6, 0, -12)


def ring(root, band="gold", gem="emerald", setting="gold", leaf_key=None):
    torus(root, "SM_Ring_Band", (0, 0, -0.15), 0.6, 0.13, band)
    cyl(root, "SM_Ring_Bezel", (0, 0, 0.42), (0, 0, 0.62), 0.27, setting)
    blob(root, "SM_Ring_Gem", (0, 0, 0.66), 0.24, gem, (1, 1, 0.7))
    if leaf_key:
        leaf(root, "SM_Ring_Leaf", (-0.45, -0.55), 200, 0.45, 0.16, leaf_key, y=-0.15, ridge=0.06)
        leaf(root, "SM_Ring_Leaf2", (-0.5, -0.5), 250, 0.35, 0.13, leaf_key, y=-0.15, ridge=0.05)
    return (12, 0, 30)


def pearl_shell(root):
    fan = [(0, -0.15)] + arc(0, -0.15, 0.95, 15, 165, 14)
    slab(root, "SM_Shell_Top", fan, "nacre", 0.12, y=0.35, bevel=0.03)
    for i, a in enumerate(range(30, 160, 25)):
        p = (0.9 * math.cos(math.radians(a)), -0.15 + 0.9 * math.sin(math.radians(a)))
        rod(root, f"SM_Shell_Rib{i}", (0, -0.12), p, 0.035, "nacre", y=0.27, segs=6)
    blob(root, "SM_Shell_Bottom", (0, 0, -0.35), 0.92, "nacre", (1, 0.85, 0.42))
    ball(root, "SM_Shell_Pearl", (0, 0.08), 0.34, "pearl", y=-0.35)
    return (10, 0, -10)


def seed_of_renewal(root):
    blob(root, "SM_Seed", (0, 0, -0.25), 0.62, "renewal", (0.78, 0.7, 1.0))
    rod(root, "SM_Seed_Stem", (0, 0.32), (0.06, 0.8), 0.05, "stem", y=-0.05)
    leaf(root, "SM_Seed_LeafL", (0.05, 0.72), 150, 0.55, 0.22, "mint", y=-0.1, ridge=0.08)
    leaf(root, "SM_Seed_LeafR", (0.07, 0.76), 30, 0.55, 0.22, "mint", y=-0.1, ridge=0.08)
    for i, (x, z) in enumerate([(-0.7, 0.1), (0.68, -0.05), (0.55, 0.55)]):
        ball(root, f"SM_Seed_Spark{i}", (x, z), 0.07, "starbloom", y=-0.3)
    return 10


def orb_stand(root, orb="orb", stand="gold"):
    ball(root, "SM_Orb", (0, 0.2), 0.62, orb)
    cyl(root, "SM_Orb_Base", (0, 0, -0.95), (0, 0, -0.62), 0.55, stand, r1=0.3)
    for i, a in enumerate((-50, 0, 50)):
        dx = math.sin(math.radians(a))
        cyl(root, f"SM_Orb_Claw{i}", (dx * 0.25, -0.2, -0.62), (dx * 0.55, -0.45 * math.cos(math.radians(a)), -0.1),
            0.06, stand, r1=0.03)
    return (8, 0, -8)


def loupe(root, rim="gold", lens="glass", handle="wood"):
    coin(root, "SM_Loupe_Lens", (0, 0.25), 0.5, lens, thick=0.06)
    torus(root, "SM_Loupe_Rim", (0, 0, 0.25), 0.54, 0.09, rim)
    ball(root, "SM_Loupe_Collar", (0.4, -0.15), 0.11, rim)
    rod(root, "SM_Loupe_Handle", (0.42, -0.18), (0.95, -0.9), 0.1, handle)
    rock(root, "SM_Loupe_Nugget", (-0.05, 0.2, 0.2), 0.22, "gold", seed=7, subdiv=1)
    return (0, 0, 0)


def forge_heart(root):
    slab(root, "SM_Heart", heart(0, 0.05, 2.3), "hot", 0.5, bevel=0.1)
    rod(root, "SM_Heart_CageV", (0, -0.95), (0, 0.4), 0.05, "iron", y=-0.3)
    rod(root, "SM_Heart_CageH", (-0.78, -0.05), (0.78, -0.05), 0.05, "iron", y=-0.3)
    torus(root, "SM_Heart_Loop", (0, 0, 0.55), 0.16, 0.05, "iron")
    for side in (-1, 1):
        rod(root, f"SM_Heart_Claw{side}", (side * 0.45, 0.42), (side * 0.12, 0.4), 0.05, "iron", y=-0.2)
    return 0


def ladle(root, metal="gold"):
    cyl(root, "SM_Ladle_Bowl", (0, 0, -0.75), (0, 0, -0.42), 0.22, metal, r1=0.46)
    torus(root, "SM_Ladle_Rim", (0, 0, -0.42), 0.46, 0.05, metal, axis="z")
    cyl(root, "SM_Ladle_Handle", (0.38, 0, -0.42), (0.75, 0, 1.0), 0.065, metal)
    torus(root, "SM_Ladle_Hook", (0.78, 0, 1.08), 0.1, 0.04, metal, U=12, V=6)
    return (25, 0, -20)


# Materials and drops -----------------------------------------------------------------------
def ingots(root, key="metal"):
    bar = [(-0.9, -0.3), (0.9, -0.3), (0.7, 0.22), (-0.7, 0.22)]
    for i, (dz, y) in enumerate([(0, 0.5), (0, -0.5)]):
        slab(root, f"SM_Ingot{i}", shift(bar, 0, dz), key, 0.85, y=y, bevel=0.05)
    slab(root, "SM_Ingot_Top", shift(bar, 0, 0.52, 0.9), key, 0.75, y=0.0, bevel=0.05)
    return (35, 0, -28)


def coin_pile(root, key="gold"):
    for i in range(4):
        cyl(root, f"SM_Coin_Stack{i}", (0.3 + 0.03 * (i % 2), 0, -0.75 + 0.17 * i),
            (0.3 + 0.03 * (i % 2), 0, -0.75 + 0.17 * i + 0.13), 0.46, key)
    for i in range(2):
        cyl(root, f"SM_Coin_Small{i}", (-0.55, 0.2, -0.75 + 0.17 * i), (-0.55, 0.2, -0.62 + 0.17 * i), 0.4, key)
    coin(root, "SM_Coin_Front", (-0.2, -0.45), 0.42, key, thick=0.12, y=-0.65)
    slab(root, "SM_Coin_Hole", [(-0.28, -0.53), (-0.12, -0.53), (-0.12, -0.37), (-0.28, -0.37)], "dark", 0.02,
         y=-0.72, bevel=0)
    return (18, 0, -12)


def token(root, kind):
    if kind == "bandit":
        coin(root, "SM_Token", (0, 0), 0.85, "copper", thick=0.18)
        torus(root, "SM_Token_Rim", (0, -0.1, 0), 0.78, 0.06, "copper")
        # Two crossed daggers: blades point up, a dark crossguard near each handle end.
        for i, (a, b) in enumerate([((-0.46, -0.46), (0.42, 0.42)), ((0.46, -0.46), (-0.42, 0.42))]):
            rod(root, f"SM_Token_Blade{i}", a, b, 0.06, "iron", y=-0.12)
            d = Vector((b[0] - a[0], b[1] - a[1])).normalized()
            g = (a[0] + (b[0] - a[0]) * 0.28, a[1] + (b[1] - a[1]) * 0.28)
            rod(root, f"SM_Token_Guard{i}", (g[0] - 0.16 * d.y, g[1] + 0.16 * d.x), (g[0] + 0.16 * d.y, g[1] - 0.16 * d.x),
                0.045, "dark", y=-0.14)
    else:   # goblin: a crude stone token with two fangs, bored through for a cord
        rock(root, "SM_Token", (0, 0, 0), 0.85, "bronze", (1.0, 0.35, 1.0), seed=21, subdiv=2, jitter=(0.9, 1.06))
        for i, pts in enumerate([[(-0.32, 0.32), (-0.06, 0.32), (-0.2, -0.45)], [(0.06, 0.32), (0.32, 0.32),
                                                                                 (0.2, -0.45)]]):
            slab(root, f"SM_Token_Fang{i}", pts, "petal", 0.05, y=-0.36, bevel=0.02)
        ball(root, "SM_Token_Hole", (0, 0.62), 0.09, "dark", y=-0.36)
        rod(root, "SM_Token_Cord", (0, 0.62), (0.25, 1.05), 0.035, "string", y=-0.1)
    return (6, 0, -14)


def crest(root):
    right = [(0.72, 0.78), (0.72, 0.15), (0.62, -0.25), (0.42, -0.58), (0.2, -0.82)]
    pts = right + [(0.0, -0.98)] + [(-x, z) for x, z in reversed(right)]   # heater shape, point at the bottom
    slab(root, "SM_Crest_Rim", shift(pts, 0, 0.02, 1.1), "iron", 0.16, y=0.06)
    slab(root, "SM_Crest_Face", pts, "blood", 0.2, bevel=0.05)
    for side in (-1, 1):
        cyl(root, f"SM_Crest_Tusk{side}", (side * 0.38, -0.15, -0.35), (side * 0.06, -0.2, 0.35), 0.1, "petal",
            r1=0.0)
    slab(root, "SM_Crest_Brow", [(-0.6, 0.48), (0.6, 0.48), (0.6, 0.62), (-0.6, 0.62)], "iron", 0.04, y=-0.12)
    return (6, 0, -12)


def sigil(root):
    torus(root, "SM_Sigil_Loop", (0, 0, 0.62), 0.3, 0.08, "iron")
    cyl(root, "SM_Sigil_Shank", (0, 0, 0.35), (0, 0, -0.1), 0.14, "iron", r1=0.2)
    coin(root, "SM_Sigil_Seal", (0, -0.45), 0.62, "bloodstone", thick=0.3)
    torus(root, "SM_Sigil_Edge", (0, -0.15, -0.45), 0.6, 0.06, "iron")
    slab(root, "SM_Sigil_Glyph", [(0, -0.08), (0.34, -0.7), (-0.34, -0.7)], "gold", 0.04, y=-0.17, bevel=0.01)
    ball(root, "SM_Sigil_Eye", (0, -0.48), 0.08, "dark", y=-0.2)
    return (6, 0, -12)


def shard(root, key):
    crystal(root, "SM_Shard", (0, 0, -0.55), (0, 0, 1), 1.55, 0.3, key)
    cyl(root, "SM_Shard_Base", (0, 0, -0.55), (0, 0, -0.85), 0.3, key, r1=0.05, segs=6, smooth=False)
    crystal(root, "SM_Shard_Chip", (0.42, -0.15, -0.82), (0.6, 0, 1), 0.5, 0.13, key)
    return 22


def slime_core(root):
    blob(root, "SM_Slime", (0, 0, -0.1), 0.8, "slime", (1.05, 0.8, 0.85))
    for i, (x, z, r) in enumerate([(-0.55, -0.78, 0.15), (0.42, -0.84, 0.11), (0.1, -0.9, 0.09)]):
        ball(root, f"SM_Slime_Drip{i}", (x, z), r, "slime", y=-0.1)
    ball(root, "SM_Slime_Core", (0.05, -0.02), 0.32, "renewal", y=-0.42)
    return 0


def pelt(root, kind):
    if kind == "wolf":
        right = [(0.16, 1.0), (0.3, 0.78), (0.62, 0.84), (0.96, 1.0), (0.78, 0.55), (0.55, 0.35), (0.58, -0.25),
                 (0.9, -0.45), (1.0, -0.82), (0.62, -0.62), (0.35, -0.85), (0.14, -0.9)]
        slab(root, "SM_Pelt", sym(right), "fur", 0.12, bevel=0.05)
        # A dark stripe down the spine.
        slab(root, "SM_Pelt_Stripe", [(z, x) for x, z in lens(-0.8, 0.85, 0.2)], "furdark", 0.02, y=-0.07, bevel=0)
        leaf(root, "SM_Pelt_Tail", (0.0, -0.85), -80, 0.55, 0.16, "furdark", y=-0.02, ridge=0.05)
        for i, (x, z, ang) in enumerate([(0.95, 0.98, 50), (1.0, -0.82, -40), (-0.95, 0.98, 130), (-1.0, -0.82, 220)]):
            leaf(root, f"SM_Pelt_Tuft{i}", (x, z), ang, 0.22, 0.08, "fur", y=-0.02, ridge=0.03)
    else:   # cave troll: a thick, warty, stitched hide
        right = [(0.3, 0.92), (0.75, 0.82), (0.92, 0.55), (0.8, 0.2), (0.96, -0.3), (0.84, -0.85), (0.3, -0.95)]
        slab(root, "SM_Pelt", sym(right), "hide", 0.16, bevel=0.06)
        for i, (x, z, r) in enumerate([(-0.4, 0.4, 0.12), (0.35, 0.5, 0.09), (0.1, -0.2, 0.13), (-0.5, -0.45, 0.1),
                                       (0.55, -0.4, 0.11)]):
            ball(root, f"SM_Pelt_Wart{i}", (x, z), r, "hide", y=-0.08, squash=0.6)
        for i in range(4):
            z = 0.25 - 0.18 * i
            rod(root, f"SM_Pelt_Stitch{i}", (0.15, z), (0.4, z - 0.08), 0.03, "string", y=-0.1, segs=6)
        rod(root, "SM_Pelt_Tear", (0.28, 0.3), (0.28, -0.35), 0.03, "dark", y=-0.09, segs=6)
    return (20, 0, -12)


def vial(root, liquid="potion"):
    cyl(root, "SM_Vial_Liquid", (0, 0, -0.9), (0, 0, 0.15), 0.32, liquid)
    cyl(root, "SM_Vial_Glass", (0, 0, 0.15), (0, 0, 0.42), 0.32, "glass", r1=0.18)
    cyl(root, "SM_Vial_Neck", (0, 0, 0.42), (0, 0, 0.72), 0.14, "glass")
    cyl(root, "SM_Vial_Cork", (0, 0, 0.72), (0, 0, 0.98), 0.13, "wood", r1=0.16)
    cyl(root, "SM_Vial_Label", (0, 0, -0.55), (0, 0, -0.15), 0.335, "parchment")
    return (6, 0, -12)


def elixir(root):
    ball(root, "SM_Elixir", (0, -0.3), 0.62, "moon")
    cyl(root, "SM_Elixir_Neck", (0, 0, 0.2), (0, 0, 0.62), 0.16, "glass")
    cyl(root, "SM_Elixir_Stopper", (0, 0, 0.62), (0, 0, 0.88), 0.14, "silver", r1=0.2)
    for i, ang in enumerate((150, 30, 100)):
        leaf(root, f"SM_Elixir_Petal{i}", (0, 0.42), ang, 0.42, 0.14, "petal", y=-0.2, ridge=0.05)
    return (6, 0, -10)


# Health potions ----------------------------------------------------------------------------
# Ten tiers, Tiny to Divine. The cheap ones are small, plain and murky: a stubby vial with a
# crooked cork, a little bottle tied with twine. Each tier is bigger and fancier (a paper tag,
# a wax seal, an iron cap, bronze fittings, a faceted bottle with a silver stopper) until the
# draught glows and the bottle is gold, crystal and rubies, ending in a winged crystal heart.
POTION_RAMPS = {
    "heal_cheap": (["#1e080a", "#360e10", "#561616", "#762018", "#94301e", "#ae4628"], False, False),
    "heal":       (["#2a060c", "#520c14", "#86141c", "#b82226", "#e0443a", "#f8806a"], True, False),
    "heal_glow":  (["#3a0612", "#700c1c", "#a8162a", "#dc2c38", "#ff6466", "#ffc0b4"], True, True),
    "glass_cheap":(["#141a14", "#222c22", "#38463a", "#566656", "#788a74"], True, False),
    "crystal":    (["#28324a", "#46587a", "#7890b4", "#acc4e0", "#e2f0fc"], True, False),
    "wax":        (["#2a0608", "#4a0c10", "#701418", "#982420", "#b83a2a"], False, False),
    "ruby":       (["#2a0408", "#560a12", "#8a1020", "#c41c30", "#f04a58", "#ffb0b0"], True, False),
}
RAMPS.update(POTION_RAMPS)
RAMP_RGB.update({k: grade([hexc(c) for c in v[0]]) for k, v in POTION_RAMPS.items()})


def meridian(root, name, c, r, phi, key, rr=0.04, lat=(-70, 70), n=8):
    """A band running over the front of a sphere (centre c = (x, z)) from bottom to top, phi
    degrees round from the front."""
    p = math.radians(phi)
    pts = [(c[0] + r * math.cos(t) * math.sin(p), -r * math.cos(t) * math.cos(p), c[1] + r * math.sin(t))
           for t in (math.radians(lat[0] + (lat[1] - lat[0]) * i / n) for i in range(n + 1))]
    for i in range(n):
        cyl(root, f"{name}{i}", pts[i], pts[i + 1], rr, key, segs=6)


def potion_tiny(root):
    # A stubby, half-full vial of murky brew with a cork pushed in crooked.
    cyl(root, "SM_P_Liquid", (0, 0, -0.45), (0, 0, -0.05), 0.24, "heal_cheap")
    cyl(root, "SM_P_Glass", (0, 0, -0.05), (0, 0, 0.3), 0.24, "glass_cheap", r1=0.19)
    cyl(root, "SM_P_Neck", (0, 0, 0.28), (0, 0, 0.42), 0.12, "glass_cheap")
    cyl(root, "SM_P_Cork", (0, 0, 0.38), (0.05, 0, 0.62), 0.1, "wood", r1=0.13)


def potion_minor(root):
    # A small round bottle, the cork tied down with twine.
    ball(root, "SM_P_Body", (0, -0.25), 0.4, "heal_cheap", squash=0.9)
    cyl(root, "SM_P_Neck", (0, 0, 0.08), (0, 0, 0.38), 0.13, "glass_cheap")
    cyl(root, "SM_P_Lip", (0, 0, 0.34), (0, 0, 0.42), 0.17, "glass_cheap")
    cyl(root, "SM_P_Cork", (0, 0, 0.4), (0, 0, 0.6), 0.12, "wood", r1=0.14)
    torus(root, "SM_P_Twine", (0, 0, 0.24), 0.15, 0.035, "string", axis="z")
    rod(root, "SM_P_TwineEnd", (0.13, 0.24), (0.24, 0.02), 0.03, "string", y=-0.12, segs=6)


def potion_small(root):
    # A pear-shaped flask of proper red, with a paper tag on a string.
    blob(root, "SM_P_Body", (0, 0, -0.3), 0.42, "heal", scale=(1, 1, 1.1))
    cyl(root, "SM_P_Shoulder", (0, 0, 0.02), (0, 0, 0.3), 0.3, "glass", r1=0.13)
    cyl(root, "SM_P_Neck", (0, 0, 0.3), (0, 0, 0.55), 0.12, "glass")
    cyl(root, "SM_P_Lip", (0, 0, 0.52), (0, 0, 0.6), 0.16, "glass")
    cyl(root, "SM_P_Cork", (0, 0, 0.58), (0, 0, 0.78), 0.12, "wood", r1=0.15)
    torus(root, "SM_P_String", (0, 0, 0.42), 0.14, 0.03, "string", axis="z")
    rod(root, "SM_P_TagString", (0.14, 0.42), (0.34, 0.08), 0.025, "string", y=-0.3, segs=6)
    slab(root, "SM_P_Tag", [(0.24, 0.1), (0.5, 0.1), (0.54, -0.24), (0.28, -0.24)], "parchment", 0.04,
         y=-0.48, bevel=0.01)


def potion_medium(root):
    # A round-bottomed flask with a label, the cork sealed under dripping red wax.
    ball(root, "SM_P_Body", (0, -0.3), 0.52, "heal")
    cyl(root, "SM_P_Neck", (0, 0, 0.1), (0, 0, 0.62), 0.14, "glass")
    cyl(root, "SM_P_Lip", (0, 0, 0.58), (0, 0, 0.66), 0.19, "glass")
    cyl(root, "SM_P_Cork", (0, 0, 0.64), (0, 0, 0.8), 0.13, "wood", r1=0.15)
    cyl(root, "SM_P_Wax", (0, 0, 0.74), (0, 0, 0.92), 0.2, "wax", r1=0.17)
    for i, (x0, x1, z1) in enumerate([(-0.15, -0.17, 0.5), (0.11, 0.13, 0.58), (0.0, 0.01, 0.46)]):
        rod(root, f"SM_P_Drip{i}", (x0, 0.78), (x1, z1), 0.05, "wax", y=-0.13, segs=6)
    slab(root, "SM_P_Label", [(-0.3, -0.14), (0.3, -0.14), (0.3, -0.44), (-0.3, -0.44)], "parchment", 0.04,
         y=-0.52, bevel=0.01)


def potion_large(root):
    # A big flask under an iron screw cap, with a red-cross label.
    ball(root, "SM_P_Body", (0, -0.25), 0.62, "heal", squash=0.95)
    cyl(root, "SM_P_Neck", (0, 0, 0.2), (0, 0, 0.66), 0.15, "glass")
    torus(root, "SM_P_Collar", (0, 0, 0.32), 0.17, 0.05, "iron", axis="z")
    cyl(root, "SM_P_Cap", (0, 0, 0.62), (0, 0, 0.86), 0.21, "iron", segs=10, smooth=False)
    ball(root, "SM_P_Knob", (0, 0.92), 0.1, "iron")
    slab(root, "SM_P_Label", [(-0.34, -0.04), (0.34, -0.04), (0.34, -0.44), (-0.34, -0.44)], "parchment", 0.04,
         y=-0.6, bevel=0.01)
    slab(root, "SM_P_CrossV", [(-0.08, -0.06), (0.08, -0.06), (0.08, -0.42), (-0.08, -0.42)], "cloth_red", 0.03,
         y=-0.63, bevel=0)
    slab(root, "SM_P_CrossH", [(-0.2, -0.16), (0.2, -0.16), (0.2, -0.32), (-0.2, -0.32)], "cloth_red", 0.03,
         y=-0.63, bevel=0)


def potion_greater(root):
    # A tall flask on a bronze foot, with bronze bands, a knobbed bronze stopper and a heart badge.
    cyl(root, "SM_P_Foot", (0, 0, -1.0), (0, 0, -0.86), 0.42, "bronze", r1=0.32)
    blob(root, "SM_P_Body", (0, 0, -0.35), 0.55, "heal", scale=(1, 1, 1.05))
    torus(root, "SM_P_Belt", (0, 0, -0.62), 0.47, 0.05, "bronze", axis="z")
    cyl(root, "SM_P_Neck", (0, 0, 0.12), (0, 0, 0.62), 0.15, "glass")
    torus(root, "SM_P_Collar", (0, 0, 0.2), 0.17, 0.055, "bronze", axis="z")
    cyl(root, "SM_P_Lip", (0, 0, 0.56), (0, 0, 0.7), 0.19, "bronze")
    ball(root, "SM_P_Knob", (0, 0.84), 0.15, "bronze")
    coin(root, "SM_P_Badge", (0, -0.3), 0.21, "bronze", thick=0.06, y=-0.55)
    slab(root, "SM_P_Heart", heart(0, -0.26, 0.42), "cloth_red", 0.04, y=-0.59, bevel=0.01)


def potion_superior(root):
    # A faceted bottle of glowing draught, crystal shoulders, silver foot, bands and stopper.
    cyl(root, "SM_P_Foot", (0, 0, -1.0), (0, 0, -0.9), 0.36, "silver", r1=0.3, segs=8, smooth=False)
    cyl(root, "SM_P_Body", (0, 0, -0.9), (0, 0, -0.05), 0.42, "heal_glow", segs=8, smooth=False)
    cyl(root, "SM_P_Shoulder", (0, 0, -0.05), (0, 0, 0.27), 0.42, "crystal", r1=0.14, segs=8, smooth=False)
    torus(root, "SM_P_Band", (0, 0, -0.05), 0.43, 0.04, "silver", axis="z")
    cyl(root, "SM_P_Neck", (0, 0, 0.25), (0, 0, 0.6), 0.13, "crystal", segs=8, smooth=False)
    cyl(root, "SM_P_Collar", (0, 0, 0.55), (0, 0, 0.66), 0.18, "silver", segs=8, smooth=False)
    ball(root, "SM_P_Stopper", (0, 0.8), 0.17, "silver")
    cyl(root, "SM_P_Tip", (0, 0, 0.92), (0, 0, 1.12), 0.08, "silver", r1=0.0)
    slab(root, "SM_P_Crest", [(0, -0.22), (0.14, -0.45), (0, -0.68), (-0.14, -0.45)], "silver", 0.04,
         y=-0.43, bevel=0.01)


def potion_grand(root):
    # A tall glowing decanter on a gold stem, a ruby set in gold, a cut crystal stopper.
    cyl(root, "SM_P_Base", (0, 0, -1.0), (0, 0, -0.88), 0.46, "gold", r1=0.32)
    cyl(root, "SM_P_Stem", (0, 0, -0.9), (0, 0, -0.68), 0.13, "gold", r1=0.2)
    blob(root, "SM_P_Body", (0, 0, -0.18), 0.56, "heal_glow", scale=(0.95, 1, 1.15))
    cyl(root, "SM_P_Shoulder", (0, 0, 0.25), (0, 0, 0.6), 0.3, "crystal", r1=0.12)
    cyl(root, "SM_P_Neck", (0, 0, 0.55), (0, 0, 0.78), 0.12, "crystal")
    torus(root, "SM_P_Collar", (0, 0, 0.62), 0.14, 0.05, "gold", axis="z")
    cyl(root, "SM_P_Lip", (0, 0, 0.76), (0, 0, 0.86), 0.18, "gold")
    crystal(root, "SM_P_Stopper", (0, 0, 0.84), (0, 0, 1), 0.5, 0.17, "crystal")
    coin(root, "SM_P_Setting", (0, -0.2), 0.21, "gold", thick=0.08, y=-0.58)
    ball(root, "SM_P_Ruby", (0, -0.2), 0.14, "ruby", y=-0.64, squash=0.6)


def potion_royal(root):
    # A round glowing bottle in a gold cage, a gold crown for a stopper, rubies front and top.
    cyl(root, "SM_P_Base", (0, 0, -1.0), (0, 0, -0.9), 0.5, "gold", r1=0.4)
    cyl(root, "SM_P_Stem", (0, 0, -0.92), (0, 0, -0.76), 0.2, "gold", r1=0.3)
    ball(root, "SM_P_Body", (0, -0.2), 0.62, "heal_glow")
    torus(root, "SM_P_Belt", (0, 0, -0.2), 0.62, 0.045, "gold", axis="z")
    for i, phi in enumerate((-40, 40)):
        meridian(root, f"SM_P_Cage{i}_", (0, -0.2), 0.63, phi, "gold")
    cyl(root, "SM_P_Neck", (0, 0, 0.3), (0, 0, 0.6), 0.15, "crystal")
    cyl(root, "SM_P_Collar", (0, 0, 0.55), (0, 0, 0.66), 0.2, "gold")
    cyl(root, "SM_P_Crown", (0, 0, 0.66), (0, 0, 0.8), 0.24, "gold", r1=0.27)
    for i, (x, h) in enumerate([(-0.19, 0.2), (0.0, 0.28), (0.19, 0.2)]):
        cyl(root, f"SM_P_Point{i}", (x, -0.05, 0.78), (x, -0.05, 0.78 + h), 0.07, "gold", r1=0.0, segs=8)
        ball(root, f"SM_P_PointTip{i}", (x, 0.8 + h), 0.045, "gold", y=-0.05)
    ball(root, "SM_P_CrownRuby", (0, 0.73), 0.07, "ruby", y=-0.25)
    coin(root, "SM_P_Setting", (0, -0.2), 0.2, "gold", thick=0.08, y=-0.62)
    ball(root, "SM_P_Ruby", (0, -0.2), 0.14, "ruby", y=-0.68, squash=0.6)


def potion_divine(root):
    # A glowing crystal heart rimmed in gold, white feathered wings, a ruby stopper and a halo.
    for side in (-1, 1):
        for i, (ang, length) in enumerate([(8, 0.78), (32, 0.94), (56, 0.78)]):
            a = ang if side > 0 else 180 - ang
            leaf(root, f"SM_P_Wing{side}_{i}", (side * 0.48, -0.1), a, length, 0.19, "petal", y=0.12, ridge=0.05)
    slab(root, "SM_P_Rim", heart(0, -0.25, 2.05), "gold", 0.36, y=0.06, bevel=0.05)
    slab(root, "SM_P_Body", heart(0, -0.25, 1.85), "heal_glow", 0.5, bevel=0.1)
    cyl(root, "SM_P_Neck", (0, 0, 0.12), (0, 0, 0.5), 0.13, "crystal")
    cyl(root, "SM_P_Collar", (0, 0, 0.44), (0, 0, 0.56), 0.18, "gold")
    torus(root, "SM_P_Halo", (0, 0.25, 0.8), 0.3, 0.04, "gold", axis="y")
    ball(root, "SM_P_Stopper", (0, 0.7), 0.15, "ruby")
    cyl(root, "SM_P_Tip", (0, 0, 0.8), (0, 0, 0.98), 0.07, "ruby", r1=0.0)


def fit_potion(root, span):
    """Scales the bottle to `span` (2.0 fills the icon) and centres it, then adds an invisible
    2x2 pad so frame() keeps the same scale for every tier: the cheap potions stay small."""
    bpy.context.view_layer.update()
    xs, zs = [], []
    for o in root.children:
        for v in o.bound_box:
            xs.append(v[0])
            zs.append(v[2])
    s = span / max(max(xs) - min(xs), max(zs) - min(zs))
    cx, cz = (max(xs) + min(xs)) / 2, (max(zs) + min(zs)) / 2
    for o in root.children:
        o.scale = (s, s, s)
        o.location = (-cx * s, 0, -cz * s)
    bm = bmesh.new()
    for x, z in ((-1, -1), (1, 1)):
        bm.verts.new((x, 0, z))
    new_obj("SM_P_Pad", bm, root)     # vertices only: nothing renders


# id prefix (<tier>_health_potion), bottle and its size; smallest and cheapest first.
HEALTH_POTIONS = [("tiny", potion_tiny, 0.86), ("minor", potion_minor, 1.0), ("small", potion_small, 1.14),
                  ("medium", potion_medium, 1.28), ("large", potion_large, 1.42), ("greater", potion_greater, 1.56),
                  ("superior", potion_superior, 1.7), ("grand", potion_grand, 1.84), ("royal", potion_royal, 1.94),
                  ("divine", potion_divine, 2.0)]


def health_potion(root, build, span):
    build(root)
    fit_potion(root, span)
    return (6, 0, -10)


# Crops and seeds ---------------------------------------------------------------------------
def cabbage(root):
    # A round, pale head sitting in a cup of dark outer leaves.
    for i, (x, ang) in enumerate([(-0.4, 178), (0.4, 2)]):
        leaf(root, f"SM_Cabbage_Back{i}", (x, -0.42), ang, 0.6, 0.3, "greendark", y=0.3, ridge=0.12, n=10)
    ball(root, "SM_Cabbage_Head", (0, 0.1), 0.7, "cabbage")
    for i, (x, ang) in enumerate([(-0.15, 148), (0.15, 32)]):
        leaf(root, f"SM_Cabbage_Wrap{i}", (x, -0.62), ang, 0.85, 0.4, "greendark", y=-0.45, ridge=0.14, n=10)
    return 0


def carrot(root):
    cyl(root, "SM_Carrot", (0, 0, 0.42), (0, 0, -1.0), 0.3, "carrot", r1=0.03)
    for i, z in enumerate((0.1, -0.25, -0.55)):
        r = 0.3 * (1 - (0.42 - z) / 1.42)
        rod(root, f"SM_Carrot_Ring{i}", (-r * 0.8, z), (r * 0.4, z - 0.04), 0.02, "potato", y=-r * 0.95, segs=6)
    for i, ang in enumerate((60, 85, 110, 135)):
        leaf(root, f"SM_Carrot_Leaf{i}", (0, 0.42), ang, 0.7, 0.14, "mint", y=0.0, ridge=0.06)
    return -25


def corn(root):
    for i, ang in enumerate((60, 120)):
        leaf(root, f"SM_Corn_HuskBack{i}", (0, -0.6), ang, 1.05, 0.28, "husk", y=0.25, ridge=0.1)
    blob(root, "SM_Corn_Cob", (0, 0, 0.1), 0.5, "corn", (0.72, 0.72, 1.6))
    for i, ang in enumerate((70, 110)):
        leaf(root, f"SM_Corn_Husk{i}", (0.0, -0.8), ang, 0.8, 0.2, "husk", y=-0.42, ridge=0.1)
    for i, x in enumerate((-0.06, 0.02, 0.1)):
        rod(root, f"SM_Corn_Silk{i}", (0, 0.78), (x * 3, 1.05), 0.025, "wheat", y=0.0, segs=6)
    return 30


def potato(root):
    scale = (1.25, 0.85, 0.9)
    rock(root, "SM_Potato_Back", (-0.75, 0.4, -0.35), 0.5, "potato", (1.2, 0.9, 0.85), seed=3, jitter=(0.9, 1.08))
    rock(root, "SM_Potato", (0.1, 0, 0), 0.72, "potato", scale, seed=7, jitter=(0.9, 1.08))
    for i, (dx, dz) in enumerate([(-0.4, 0.3), (0.35, -0.1), (0.0, 0.5), (-0.1, -0.4)]):
        c = Vector(on_rock(scale, dx, dz, 0.72)) + Vector((0.1, 0, 0))
        blob(root, f"SM_Potato_Eye{i}", c, 0.06, "soil", (1, 0.5, 1))
    return (10, 0, 15)


def pumpkin(root):
    blob(root, "SM_Pumpkin", (0, 0, -0.1), 0.75, "pumpkin", (1.25, 1.0, 0.8))
    for i, (x, y, s) in enumerate([(-0.5, -0.12, 0.68), (0.5, -0.12, 0.68), (0.0, -0.2, 0.62)]):
        blob(root, f"SM_Pumpkin_Rib{i}", (x, y, -0.1), 0.6, "pumpkin", (s, 0.9, 0.95))
    cyl(root, "SM_Pumpkin_Stem", (0, 0, 0.45), (0.1, 0, 0.85), 0.1, "twig", r1=0.07)
    leaf(root, "SM_Pumpkin_Leaf", (0.08, 0.55), 15, 0.62, 0.26, "greendark", y=-0.2, ridge=0.1)
    return (12, 0, -10)


def wheat(root):
    # A small sheaf: five stalks crossing at the tie, fanning out to plump ears of grain.
    tie = (0.0, -0.45)
    for i, ang in enumerate((125, 107, 90, 73, 55)):
        top = (tie[0] + 0.72 * math.cos(math.radians(ang)), tie[1] + 0.72 * math.sin(math.radians(ang)))
        foot = (tie[0] - 0.5 * math.cos(math.radians(ang)), tie[1] - 0.5 * math.sin(math.radians(ang)))
        rod(root, f"SM_Wheat_Stalk{i}", foot, top, 0.045, "wheat", y=0.05 * (i % 2), segs=6)
        leaf(root, f"SM_Wheat_Head{i}", top, ang, 0.58, 0.15, "wheat", y=-0.05 * (i % 2), ridge=0.07)
    rod(root, "SM_Wheat_Tie", (-0.2, -0.45), (0.2, -0.45), 0.1, "string", y=-0.12)
    return 0


SEEDS = {"cabbage": ("cabbage", "round"), "carrot": ("carrot", "grain"), "corn": ("corn", "kernel"),
         "potato": ("potato", "spud"), "pumpkin": ("petal", "flat"), "wheat": ("wheat", "grain")}


def seed_pouch(root, crop):
    key, shape = SEEDS[crop]
    blob(root, "SM_Pouch", (0.15, 0, -0.25), 0.62, "burlap", (1, 0.85, 0.95))
    cyl(root, "SM_Pouch_Neck", (0.15, 0, 0.25), (0.15, 0, 0.55), 0.22, "burlap", r1=0.3)
    blob(root, "SM_Pouch_Ruffle", (0.15, 0, 0.62), 0.3, "burlap", (1.15, 0.8, 0.45))
    cyl(root, "SM_Pouch_Tie", (0.15, 0, 0.3), (0.15, 0, 0.42), 0.25, "string")
    spots = [(-0.55, -0.75), (-0.28, -0.84), (-0.78, -0.55), (-0.02, -0.88), (-0.5, -0.48)]
    if shape == "spud":
        rock(root, "SM_Seed_Spud", (-0.45, -0.6, -0.62), 0.32, "potato", (1.2, 0.9, 0.9), seed=5, jitter=(0.9, 1.08))
        leaf(root, "SM_Seed_Sprout", (-0.45, -0.38), 110, 0.38, 0.13, "mint", y=-0.7, ridge=0.05)
        leaf(root, "SM_Seed_Sprout2", (-0.42, -0.38), 60, 0.3, 0.11, "mint", y=-0.7, ridge=0.05)
        return (10, 0, -8)
    size = {"round": (0.11, (1, 1, 1)), "grain": (0.1, (1.6, 0.9, 0.8)), "kernel": (0.12, (1, 0.8, 1.15)),
            "flat": (0.13, (1.5, 0.5, 1.0))}[shape]
    for i, (x, z) in enumerate(spots):
        blob(root, f"SM_Seed{i}", (x, -0.62, z), size[0], key, size[1])
    for i, (x, z) in enumerate([(0.05, 0.72), (0.25, 0.7), (0.15, 0.78)]):
        blob(root, f"SM_Seed_Top{i}", (x, -0.05, z), size[0], key, size[1])
    return (10, 0, -8)


# The Quests and Shop buttons ---------------------------------------------------------------
def prop_scroll(root):
    # Quests: a parchment scroll, unrolled between two rods, lines of ink and a red wax seal.
    slab(root, "SM_Scroll_Sheet", [(-0.6, 0.78), (0.6, 0.78), (0.6, -0.78), (-0.6, -0.78)], "parchment", 0.05,
         bevel=0.01)
    for i, z in enumerate((0.82, -0.82)):
        cyl(root, f"SM_Scroll_Roll{i}", (-0.72, 0, z), (0.72, 0, z), 0.16, "parchment")
        for side in (-1, 1):
            cyl(root, f"SM_Scroll_Knob{i}{side}", (side * 0.72, 0, z), (side * 0.86, 0, z), 0.1, "wood")
    for i, (z, w) in enumerate([(0.45, 0.42), (0.22, 0.38), (-0.01, 0.42), (-0.24, 0.2)]):
        rod(root, f"SM_Scroll_Ink{i}", (-0.4, z), (-0.4 + 2 * w, z), 0.03, "soil", y=-0.04, segs=6)
    ball(root, "SM_Scroll_Seal", (0.26, -0.45), 0.2, "bloodstone", y=-0.07, squash=0.45)
    for i, (dx, ang) in enumerate([(0.18, -105), (0.3, -75)]):
        leaf(root, f"SM_Scroll_Ribbon{i}", (dx, -0.55), ang, 0.42, 0.08, "cloth_red", y=-0.04, ridge=0.02)
    return (8, -12, -10)


def prop_purse(root):
    # Shop: a fat leather coin purse tied at the neck, gold coins stacked and spilling beside it.
    blob(root, "SM_Purse", (-0.2, 0, -0.25), 0.68, "leather", (1, 0.85, 0.92))
    cyl(root, "SM_Purse_Neck", (-0.2, 0, 0.25), (-0.2, 0, 0.55), 0.24, "leather", r1=0.32)
    blob(root, "SM_Purse_Ruffle", (-0.2, 0, 0.62), 0.32, "leather", (1.15, 0.8, 0.45))
    cyl(root, "SM_Purse_Tie", (-0.2, 0, 0.3), (-0.2, 0, 0.42), 0.27, "string")
    for i in range(3):
        cyl(root, f"SM_Purse_Coins{i}", (0.62, -0.25, -0.88 + 0.15 * i), (0.62, -0.25, -0.77 + 0.15 * i), 0.3,
            "gold")
    coin(root, "SM_Purse_Coin", (0.12, -0.72), 0.26, "gold", thick=0.08, y=-0.72)
    blob(root, "SM_Purse_Mark", (-0.2, -0.58, -0.25), 0.16, "gold", (1, 0.3, 1))
    return (10, 0, -8)


def prop_inn(root):
    # Town: a timber-framed inn under a steep slate roof, lit windows, a stone chimney and a
    # gilt sign hanging from an iron-dark bracket.
    front = -0.52
    slab(root, "SM_Inn_Base", [(-0.68, -0.96), (0.68, -0.96), (0.68, -0.8), (-0.68, -0.8)], "rock", 1.1,
         bevel=0.03)
    slab(root, "SM_Inn_Body", [(-0.62, -0.82), (0.62, -0.82), (0.62, 0.16), (-0.62, 0.16)], "parchment", 1.0,
         bevel=0.02)
    slab(root, "SM_Inn_Gable", [(-0.62, 0.14), (0.62, 0.14), (0, 0.76)], "parchment", 1.0, bevel=0.02)
    slab(root, "SM_Inn_Chimney", [(0.3, 0.3), (0.52, 0.3), (0.52, 1.08), (0.3, 1.08)], "rock", 0.26, y=0.18,
         bevel=0.03)
    roof = [(-0.92, 0.04), (0, 0.98), (0.92, 0.04), (0.7, 0.04), (0, 0.74), (-0.7, 0.04)]
    slab(root, "SM_Inn_Roof", roof, "iron", 1.16, bevel=0.03)
    # Dark oak beams on the plaster: sill, floor line, corner posts, braces and the king post.
    beams = [
        [(-0.66, 0.1), (0.66, 0.1), (0.66, 0.2), (-0.66, 0.2)],
        [(-0.64, -0.84), (-0.52, -0.84), (-0.52, 0.12), (-0.64, 0.12)],
        [(0.52, -0.84), (0.64, -0.84), (0.64, 0.12), (0.52, 0.12)],
        [(-0.04, 0.18), (0.04, 0.18), (0.04, 0.72), (-0.04, 0.72)],
        [(-0.5, -0.12), (-0.43, -0.12), (-0.2, 0.12), (-0.27, 0.12)],
        [(0.43, -0.12), (0.5, -0.12), (0.27, 0.12), (0.2, 0.12)],
    ]
    for i, pts in enumerate(beams):
        slab(root, f"SM_Inn_Beam{i}", pts, "bark_oak", 0.08, y=front, bevel=0.01)
    # Arched door, its oak frame, and warm windows either side and in the gable.
    door = [(-0.17, -0.8)] + [(0.17, -0.8)] + arc(0, -0.36, 0.17, 0, 180, 10)
    slab(root, "SM_Inn_DoorFrame", [(x * 1.45, z if z < -0.79 else z + 0.06) for x, z in door], "bark_oak",
         0.06, y=front - 0.01, bevel=0.01)
    slab(root, "SM_Inn_Door", door, "dark", 0.06, y=front - 0.03, bevel=0)
    for i, (x0, z0, x1, z1) in enumerate([(-0.44, -0.5, -0.24, -0.2), (0.24, -0.5, 0.44, -0.2),
                                          (-0.12, 0.28, 0.12, 0.5)]):
        slab(root, f"SM_Inn_WindowFrame{i}", [(x0 - 0.05, z0 - 0.05), (x1 + 0.05, z0 - 0.05),
                                              (x1 + 0.05, z1 + 0.05), (x0 - 0.05, z1 + 0.05)],
             "bark_oak", 0.06, y=front - 0.01, bevel=0.01)
        slab(root, f"SM_Inn_Window{i}", [(x0, z0), (x1, z0), (x1, z1), (x0, z1)], "hot", 0.06, y=front - 0.03,
             bevel=0)
    # The sign hangs off the left corner post.
    rod(root, "SM_Inn_Bracket", (-0.6, 0.02), (-1.2, 0.02), 0.05, "bark_oak", y=front, segs=6)
    slab(root, "SM_Inn_Sign", [(-1.16, -0.5), (-0.74, -0.5), (-0.74, -0.06), (-1.16, -0.06)], "gold", 0.06,
         y=front, bevel=0.02)
    slab(root, "SM_Inn_SignMug", [(-1.02, -0.38), (-0.9, -0.38), (-0.9, -0.18), (-1.02, -0.18)], "dark", 0.04,
         y=front - 0.04, bevel=0)
    return (6, 0, -18)


GEAR = {
    "alchemy": dict(
        helmet_kit=lambda r: hood(r, "cloth_purple", "glass", gem="potion"),
        chest_kit=lambda r: torso(r, "cloth_purple", "leather", kind="coat", extra=lambda r: [
            ball(r, f"SM_Vial{i}", (x, -0.46), 0.09, k, y=-0.3) for i, (x, k) in
            enumerate([(-0.36, "potion"), (0.32, "aether"), (0.44, "slime")])]),
        legs_kit=lambda r: legs(r, "cloth_purple", "leather", extra=lambda r: [
            ball(r, f"SM_Stain{i}", (x, z), s, k, y=-0.23, squash=0.3) for i, (x, z, s, k) in
            enumerate([(-0.35, 0.1, 0.12, "potion"), (0.4, -0.35, 0.1, "slime"), (-0.42, -0.55, 0.08, "aether")])]),
        boots_kit=lambda r: boots(r, "cloth_purple", "leather", kind="shoe"),
        tool_kit=lambda r: mortar(r, "rock", "rockdark", "moon", "silver"),
        accessory_kit=lambda r: amulet(r, "silver", "silver", "aether", shape="wings"),
    ),
    "cooking": dict(
        helmet_kit=lambda r: cap(r, "cloth_red", "cloth_cream", "bandana"),
        chest_kit=lambda r: torso(r, "cloth_cream", "cloth_red", kind="apron"),
        legs_kit=lambda r: legs(r, "cloth_canvas", "cloth_cream", extra=lambda r: [
            ball(r, f"SM_Flour{i}", (x, z), 0.07, "petal", y=-0.23, squash=0.3) for i, (x, z) in
            enumerate([(-0.4, 0.4), (-0.3, 0.2), (0.35, 0.1), (0.45, -0.3), (-0.45, -0.4)])]),
        boots_kit=lambda r: boots(r, "wood", "leather", kind="clog"),
        tool_kit=lambda r: pan(r, "copper", "wood", floor="dark"),
        accessory_kit=lambda r: ladle(r, "gold"),
    ),
    "defence": dict(
        helmet_kit=lambda r: helm(r, "metal", "gold", face="nasal", crest="ridge"),
        chest_kit=lambda r: torso(r, "metal", "gold", kind="plate"),
        legs_kit=lambda r: legs(r, "metal", "gold", kind="plate"),
        boots_kit=lambda r: boots(r, "metal", "gold", kind="plate"),
        tool_kit=lambda r: tower_shield(r, "shield", "metal", "gold"),
        accessory_kit=lambda r: amulet(r, "gold", "gold", "moon", shape="medallion"),
    ),
    "farming": dict(
        helmet_kit=lambda r: cap(r, "cloth_straw", "cloth_red", "wide"),
        chest_kit=lambda r: torso(r, "husk", "cloth_straw", kind="tunic"),
        legs_kit=lambda r: legs(r, "cloth_canvas", "leather", extra=lambda r: [
            slab(r, f"SM_Patch{side}", [(side * 0.24, -0.1), (side * 0.52, -0.1), (side * 0.52, -0.38),
                                        (side * 0.24, -0.38)], "soil", 0.03, y=-0.235, bevel=0) for side in (-1, 1)]),
        boots_kit=lambda r: boots(r, "leather", "greendark", extra=lambda r: [
            ball(r, f"SM_Dew{i}", (x, z), 0.08, "glass", y=-0.42) for i, (x, z) in
            enumerate([(0.25, -0.05), (0.55, -0.3), (-0.15, 0.5)])]),
        tool_kit=lambda r: spade(r, "silver", "wood", gem="moon"),
        accessory_kit=lambda r: amulet(r, "string", "wheat", "renewal", shape="disc"),
    ),
    "fishing": dict(
        helmet_kit=lambda r: cap(r, "oilskin", "cloth_navy", "souwester"),
        chest_kit=lambda r: torso(r, "cloth_navy", "cloth_cream", kind="coat"),
        legs_kit=lambda r: legs(r, "cloth_navy", "leather", kind="waders"),
        boots_kit=lambda r: boots(r, "cloth_forest", "leather", extra=lambda r: [
            leaf(r, f"SM_Reed{i}", (x, -0.6), ang, 1.3, 0.07, "husk", y=0.6, ridge=0.03) for i, (x, ang) in
            enumerate([(-0.6, 95), (0.65, 80)])]),
        tool_kit=lambda r: fishing_rod(r, "bark_birch", "silver", "moon"),
        accessory_kit=pearl_shell,
    ),
    "herbalism": dict(
        helmet_kit=lambda r: circlet(r, "mint", "greendark", ["petal", "lavender"]),
        chest_kit=lambda r: torso(r, "greendark", "twig", kind="mantle", gem="emerald", extra=lambda r: [
            leaf(r, f"SM_Mantle_Leaf{i}", (x, 0.6), ang, 0.45, 0.16, "mint", y=-0.22, ridge=0.06) for i, (x, ang) in
            enumerate([(-0.6, 150), (-0.65, 110), (0.6, 30), (0.65, 70)])]),
        legs_kit=lambda r: legs(r, "cloth_forest", "twig", extra=lambda r: [
            leaf(r, f"SM_Legs_Leaf{i}", (x, 0.75), ang, 0.45, 0.15, "mint", y=-0.26, ridge=0.06) for i, (x, ang) in
            enumerate([(-0.5, 220), (0.5, -40)])]),
        boots_kit=lambda r: boots(r, "twig", "cloth_forest", extra=lambda r: leaf(r, "SM_Boot_Leaf", (0.15, 0.55), 30, 0.45, 0.16, "mint", y=-0.45, ridge=0.06)),
        tool_kit=lambda r: sickle(r, "silver", "wood", flower="starbloom"),
        accessory_kit=seed_of_renewal,
    ),
    "magic": dict(
        helmet_kit=lambda r: hood(r, "cloth_star", "gold", gem="moon", eyes="orb"),
        chest_kit=lambda r: torso(r, "cloth_star", "gold", kind="mantle", gem="orb", extra=lambda r: [
            ball(r, f"SM_Star{i}", (x, z), 0.06, "moon", y=-0.21) for i, (x, z) in
            enumerate([(-0.6, 0.2), (0.55, -0.1), (-0.45, -0.6), (0.7, -0.7), (0.4, 0.4)])]),
        legs_kit=lambda r: legs(r, "cloth_star", "gold", extra=lambda r: [
            slab(r, "SM_Comet", lens(-0.1, 0.55, 0.06), "orb", 0.02, y=-0.24, bevel=0),
            ball(r, "SM_Comet_Head", (0.5, -0.45), 0.1, "moon", y=-0.25)]),
        boots_kit=lambda r: boots(r, "cloth_star", "gold", kind="shoe", extra=lambda r: [
            ball(r, f"SM_Cloud{i}", (x, -0.75), s, "petal", y=-0.45) for i, (x, s) in
            enumerate([(-0.35, 0.2), (0.0, 0.25), (0.38, 0.22), (0.7, 0.16)])]),
        tool_kit=lambda r: staff(r, "bark_elderwood", "quartz", prism=True),
        accessory_kit=lambda r: orb_stand(r, "orb", "gold"),
    ),
    "melee": dict(
        helmet_kit=lambda r: helm(r, "metal", "cloth_red", face="visor", crest="plume"),
        chest_kit=lambda r: torso(r, "iron", "cloth_red", kind="plate"),
        legs_kit=lambda r: legs(r, "leather", "metal", kind="plate"),
        boots_kit=lambda r: boots(r, "leather", "metal"),
        tool_kit=lambda r: sword(r, "silver", "gold", "leather", gem="bloodstone"),
        accessory_kit=lambda r: brooch(r, "gold", "bloodstone"),
    ),
    "mining": dict(
        helmet_kit=lambda r: helm(r, "bronze", "iron", face="open", lamp=True),
        chest_kit=lambda r: torso(r, "iron", "leather", kind="hauberk"),
        legs_kit=lambda r: legs(r, "rust", "leather", extra=lambda r: [
            slab(r, f"SM_Patch{side}", [(side * 0.22, -0.08), (side * 0.54, -0.08), (side * 0.54, -0.4),
                                        (side * 0.22, -0.4)], "rock", 0.03, y=-0.235, bevel=0) for side in (-1, 1)]),
        boots_kit=lambda r: boots(r, "leather", "iron", sole="iron"),
        tool_kit=lambda r: pickaxe(r, "metal", "wood", gem="voidstone"),
        accessory_kit=lambda r: loupe(r, "gold", "glass", "wood"),
    ),
    "ranged": dict(
        helmet_kit=lambda r: hood(r, "cloth_forest", "leather", feather="petal"),
        chest_kit=lambda r: torso(r, "leather", "cloth_forest", kind="tunic", extra=lambda r:
                                  rod(r, "SM_Quiver_Strap", (0.45, 0.82), (-0.5, -0.2), 0.06, "twig", y=-0.28)),
        legs_kit=lambda r: legs(r, "cloth_forest", "leather", extra=lambda r: [
            slab(r, f"SM_Guard{side}", [(side * 0.18, 0.1), (side * 0.6, 0.1), (side * 0.6, -0.6),
                                        (side * 0.18, -0.6)], "leather", 0.03, y=-0.235, bevel=0.01)
            for side in (-1, 1)]),
        boots_kit=lambda r: boots(r, "leather", "cloth_forest", extra=lambda r:
                                  leaf(r, "SM_Boot_Wing", (0.0, 0.45), 160, 0.6, 0.16, "petal", y=-0.45, ridge=0.04)),
        tool_kit=lambda r: bow(r, "bark_ghostwood", "leather", wrap="aether"),
        accessory_kit=lambda r: amulet(r, "string", "gold", "petal", shape="feather"),
    ),
    "smithing": dict(
        helmet_kit=lambda r: hood(r, "iron", "leather", gem="hot"),
        chest_kit=lambda r: torso(r, "leather", "iron", kind="apron", extra=lambda r: [
            ball(r, f"SM_Ember{i}", (x, z), 0.06, "hot", y=-0.09, squash=0.4) for i, (x, z) in
            enumerate([(-0.3, 0.2), (0.4, -0.1), (-0.5, -0.85), (0.2, 0.45)])]),
        legs_kit=lambda r: legs(r, "iron", "leather", kind="plate"),
        boots_kit=lambda r: boots(r, "coal", "rust", sole="hot"),
        tool_kit=lambda r: hammer(r, "metal", "wood", "gold", rune="hot"),
        accessory_kit=forge_heart,
    ),
    "woodcutting": dict(
        helmet_kit=lambda r: hood(r, "bark_oak", "greendark", leaf_key="mint"),
        chest_kit=lambda r: torso(r, "thyme", "bark_oak", kind="coat"),
        legs_kit=lambda r: legs(r, "greendark", "leather", extra=lambda r: [
            leaf(r, f"SM_Fern{i}", (x, z), ang, 0.5, 0.13, "mint", y=-0.25, ridge=0.05) for i, (x, z, ang) in
            enumerate([(-0.5, 0.6, 250), (0.45, 0.1, -60), (-0.35, -0.3, 260)])]),
        boots_kit=lambda r: boots(r, "leather", "green", extra=lambda r: [
            ball(r, f"SM_Moss{i}", (x, z), 0.12, "green", y=-0.42, squash=0.6) for i, (x, z) in
            enumerate([(-0.3, 0.6), (0.05, 0.62), (0.25, -0.55)])]),
        tool_kit=lambda r: axe(r, "metal", "bark_maple", sap="sap"),
        accessory_kit=lambda r: ring(r, "bark_oak", "emerald", "gold", leaf_key="mint"),
    ),
    "woodworking": dict(
        helmet_kit=lambda r: cap(r, "cloth_canvas", "wood", "flat"),
        chest_kit=lambda r: torso(r, "cloth_canvas", "leather", kind="tunic"),
        legs_kit=lambda r: legs(r, "cloth_canvas", "wood", extra=lambda r: [
            ball(r, f"SM_Sawdust{i}", (x, z), 0.06, "end_pine", y=-0.23, squash=0.3) for i, (x, z) in
            enumerate([(-0.45, 0.3), (0.3, 0.45), (0.4, -0.2), (-0.3, -0.5), (0.5, -0.65)])]),
        boots_kit=lambda r: boots(r, "leather", "wood"),
        tool_kit=lambda r: chisel(r, "metal", "bark_ghostwood", "copper"),
        accessory_kit=lambda r: amulet(r, "string", "bark_oak", "end_oak", shape="woodgrain"),
    ),
}

# item id -> prop, for everything that is not gathered: gear sets, the iron starter gear,
# crops and their seeds, cooked fish, potions and monster drops.
GEAR_PROPS = {f"{skill}_{slot}": build for skill, slots in GEAR.items() for slot, build in slots.items()}
GEAR_PROPS.update({
    "iron_helmet": lambda r: helm(r, "iron", "metal", face="visor"),
    "iron_chestplate": lambda r: torso(r, "iron", "metal", kind="plate"),
    "iron_leggings": lambda r: legs(r, "iron", "metal", kind="plate"),
    "iron_boots": lambda r: boots(r, "iron", "metal", kind="plate"),
    "iron_sword": lambda r: sword(r, "metal", "iron", "leather"),
    "moonfang_blade": moonfang,
    "iron_hatchet": lambda r: axe(r, "metal", "wood"),
    "iron_pickaxe": lambda r: pickaxe(r, "metal", "wood"),
    "iron_frying_pan": lambda r: pan(r, "iron", "wood", floor="dark"),
    "oak_bow": lambda r: bow(r, "bark_oak", "leather"),
    "rough_bow": lambda r: bow(r, "twig", "string"),
    "ash_staff": lambda r: staff(r, "bark_ash", "hot"),
    "iron_bar": lambda r: ingots(r, "metal"),
    "dungeon_coins": lambda r: coin_pile(r, "gold"),
    "bandit_token": lambda r: token(r, "bandit"),
    "goblin_token": lambda r: token(r, "goblin"),
    "hobgoblin_crest": crest,
    "hobgoblin_sigil": sigil,
    "crystal_shard": lambda r: shard(r, "aether"),
    "ember_shard": lambda r: shard(r, "hot"),
    "slime_core": slime_core,
    "marsh_wolf_pelt": lambda r: pelt(r, "wolf"),
    "cave_troll_hide": lambda r: pelt(r, "troll"),
    "minor_tonic": lambda r: vial(r, "potion"),
    "moonpetal_elixir": elixir,
    "cabbage": cabbage, "carrot": carrot, "corn": corn, "potato": potato, "pumpkin": pumpkin, "wheat": wheat,
})
GEAR_PROPS.update({f"{crop}_seed": (lambda c: lambda r: seed_pouch(r, c))(crop) for crop in SEEDS})
GEAR_PROPS.update({f"cooked_{f}": make_fish(f"raw_{f}", cooked=True)
                   for f in ("minnow", "trout", "bass", "salmon", "pike", "tuna", "swordfish")})
GEAR_PROPS.update({f"{tier}_health_potion": (lambda b, s: lambda r: health_potion(r, b, s))(build, span)
                   for tier, build, span in HEALTH_POTIONS})


# --- Hunting and Leatherworking ------------------------------------------------------------
# Production brief (arjun988 blender-director / prop-artist / creature-artist / pixel-art-style /
# dark-gritty-mood), same 32x32 pipeline as everything above:
#   - Leathers: a tied roll of tanned hide, its rolled end turned to the viewer; each animal has
#     its own leather ramp and, where it helps, a mark of the animal (cow patches, fawn dots,
#     wyvern scales, phoenix embers, a boar's bristle ridge, a wolf's dark stripe).
#   - Meat: a raw haunch on the bone for beasts, a drumstick for birds, pale to deep red by
#     animal, purple for the wyvern, glowing for the phoenix.
#   - Feathers: a vane on a pale quill, barred for turkey and hawk, a white tip for the eagle,
#     gold for the griffin and a flame tip for the phoenix.
#   - Leather armour: the shared hood / tunic / chaps / boots models in each animal's leather,
#     birds' hoods carrying their feather, buckles going iron to silver to gold by tier.
#   - Skill icons: Hunting is a stag skull with antlers over a hunting arrow; Leatherworking a
#     hide swatch with a red-threaded needle working a seam.
HUNT_RAMPS = {
    "lth_chicken": (["#2a1e14", "#4a3624", "#6e5438", "#947452", "#b89870", "#d6bc94"], False, False),
    "lth_rabbit":  (["#1e1a18", "#34302a", "#4e4840", "#6c645a", "#8c8476", "#aca496"], False, False),
    "lth_pig":     (["#2a1614", "#4a2a24", "#704238", "#965e4e", "#b87e68", "#d4a088"], False, False),
    "lth_turkey":  (["#1e120a", "#382212", "#56361c", "#784e28", "#966838", "#b4844c"], False, False),
    "lth_cow":     (["#24160c", "#3e2816", "#5e4024", "#805a34", "#a07848", "#be9862"], False, False),
    "lth_deer":    (["#2a140a", "#4a2410", "#72381a", "#9a5226", "#bc6e36", "#d88e50"], False, False),
    "lth_boar":    (["#141010", "#221c1a", "#342a26", "#4a3c34", "#625044", "#7a6656"], False, False),
    "lth_hawk":    (["#260e08", "#44180e", "#682816", "#8e3c20", "#b0542c", "#cc7040"], False, False),
    "lth_bear":    (["#120a08", "#20120e", "#321c14", "#48281c", "#603626", "#784632"], False, False),
    "lth_eagle":   (["#24160a", "#402810", "#62401a", "#865a26", "#a87836", "#c89a4c"], False, False),
    "lth_wolf":    (["#101218", "#1c2028", "#2c323e", "#404856", "#58606e", "#747c8a"], False, False),
    "lth_griffin": (["#2e1e08", "#4e340e", "#765018", "#9e7024", "#c49436", "#e0b654"], True, False),
    "lth_wyvern":  (["#0a140e", "#122418", "#1c3824", "#2a4e32", "#3c6844", "#56845a"], True, False),
    "lth_phoenix": (["#2a0808", "#4a0e0c", "#741812", "#9e281a", "#c44024", "#e0663a"], False, False),
    "meat_pale":   (["#3a1a1c", "#5e2c2c", "#8a4442", "#b4645a", "#d28a7a", "#ecb4a0"], True, False),
    "meat_red":    (["#2a080c", "#4a1016", "#741c20", "#9c2e2c", "#c04a40", "#dc7060"], True, False),
    "meat_dark":   (["#1e0608", "#360c10", "#561418", "#782220", "#963630", "#b04e44"], True, False),
    "meat_wyvern": (["#1a0a1a", "#2e1230", "#4a1e46", "#6a2e5c", "#8c4472", "#ac6088"], True, False),
    "fat":         (["#5a4c48", "#8a7a72", "#bcaca0", "#e2d6c8"], False, False),
    "bone":        (["#3a3428", "#625a48", "#8e846a", "#bab08e", "#ddd4b4", "#f2ecd4"], False, False),
    "fth_chicken": (["#3a3836", "#62605a", "#8e8a80", "#bcb6a8", "#e0dacb", "#f6f2e6"], False, False),
    "fth_turkey":  (["#160e08", "#2c1c0e", "#4a3016", "#6c4620", "#8e602c", "#b07e3c"], True, False),
    "fth_hawk":    (["#2a1208", "#4a2010", "#70341a", "#984c26", "#b86634", "#d4864a"], False, False),
    "fth_eagle":   (["#120c08", "#22160e", "#362416", "#4c3420", "#64462c", "#7e5c3a"], False, False),
    "fth_griffin": (["#3a2408", "#644010", "#96641a", "#c48c2a", "#e6b440", "#fadc78"], True, False),
    "fth_phoenix": (["#4a0e08", "#7a1c0e", "#b03a16", "#e0682a", "#f8a248", "#ffd890"], False, True),
    # The animals added between the original tiers.
    "lth_duck":      (["#1a160e", "#2e2818", "#484026", "#665c38", "#86784c", "#a49866"], False, False),
    "lth_goat":      (["#2a2420", "#463e36", "#6a6052", "#8e8472", "#b0a894", "#d2ccb8"], False, False),
    "lth_goose":     (["#262624", "#40403c", "#62605a", "#86847c", "#aaa8a0", "#cccac2"], False, False),
    "lth_fox":       (["#2e0e04", "#521c08", "#7e2e0e", "#aa4618", "#cc6424", "#e88a3e"], False, False),
    "lth_owl":       (["#1e160e", "#342618", "#503c24", "#6e5434", "#8c6e46", "#ac8c5e"], False, False),
    "lth_elk":       (["#22140a", "#3a2412", "#583a1e", "#78522c", "#966c3c", "#b48a52"], False, False),
    "lth_lynx":      (["#2a2016", "#463626", "#6a543c", "#8e7254", "#b0926c", "#cab088"], False, False),
    "lth_moose":     (["#140c08", "#22160e", "#342218", "#4a3224", "#624432", "#7c5842"], False, False),
    "lth_basilisk":  (["#0e1406", "#1a260c", "#2a3c14", "#3e561e", "#56722a", "#76923a"], True, False),
    "lth_manticore": (["#2a0c0c", "#481616", "#6e2420", "#94362c", "#b44c3a", "#d0684e"], False, False),
    "lth_thunderbird": (["#0a1026", "#121c42", "#1e2e66", "#2c448e", "#4060b4", "#6488d6"], True, False),
    "fth_duck":      (["#0c1a14", "#143024", "#1e4a36", "#2a684c", "#3a8a64", "#58ac84"], True, False),
    "fth_goose":     (["#3a3c3e", "#5c5e60", "#828486", "#a8aaac", "#cecfd0", "#eeeeee"], False, False),
    "fth_owl":       (["#2a1c10", "#44301c", "#62482a", "#82623c", "#a07e52", "#c09e70"], False, False),
    "fth_thunderbird": (["#0a1438", "#14246a", "#2040a0", "#3466d0", "#5e96f0", "#a8d0ff"], True, True),
    "storm":         (["#2a3a5a", "#4a6a9a", "#7aa4d8", "#b4d6fa", "#e6f4ff", "#ffffff"], False, True),
}
RAMPS.update(HUNT_RAMPS)
RAMP_RGB.update({k: grade([hexc(c) for c in v[0]]) for k, v in HUNT_RAMPS.items()})

# animal id -> (leather ramp, meat ramp, meat item id, feather ramp or None, armour trim, buckle,
# leather mark). The order is the Hunting level order (HuntAnimals in HuntingLeatherworkingGenerator.cs).
ANIMALS = {
    "chicken":  ("lth_chicken", "meat_pale",   "raw_chicken",      "fth_chicken", "leather", "iron", None),
    "rabbit":   ("lth_rabbit",  "meat_pale",   "raw_rabbit",       None,          "leather", "iron", None),
    "duck":     ("lth_duck",    "meat_pale",   "raw_duck",         "fth_duck",    "leather", "iron", None),
    "pig":      ("lth_pig",     "meat_pale",   "raw_pork",         None,          "leather", "iron", None),
    "turkey":   ("lth_turkey",  "meat_pale",   "raw_turkey",       "fth_turkey",  "leather", "iron", None),
    "cow":      ("lth_cow",     "meat_red",    "raw_beef",         None,          "leather", "iron", "patches"),
    "goat":     ("lth_goat",    "meat_red",    "raw_goat_meat",    None,          "leather", "iron", None),
    "deer":     ("lth_deer",    "meat_red",    "raw_venison",      None,          "leather", "bronze", "dots"),
    "goose":    ("lth_goose",   "meat_pale",   "raw_goose",        "fth_goose",   "leather", "bronze", None),
    "boar":     ("lth_boar",    "meat_red",    "raw_boar_meat",    None,          "bone",    "bronze", "ridge"),
    "fox":      ("lth_fox",     "meat_red",    "raw_fox_meat",     None,          "leather", "bronze", "stripe"),
    "hawk":     ("lth_hawk",    "meat_dark",   "raw_hawk_meat",    "fth_hawk",    "leather", "silver", None),
    "owl":      ("lth_owl",     "meat_dark",   "raw_owl_meat",     "fth_owl",     "leather", "silver", "dots"),
    "bear":     ("lth_bear",    "meat_dark",   "raw_bear_meat",    None,          "bone",    "silver", None),
    "elk":      ("lth_elk",     "meat_red",    "raw_elk_meat",     None,          "bone",    "silver", None),
    "eagle":    ("lth_eagle",   "meat_dark",   "raw_eagle_meat",   "fth_eagle",   "leather", "silver", None),
    "lynx":     ("lth_lynx",    "meat_dark",   "raw_lynx_meat",    None,          "leather", "silver", "patches"),
    "direwolf": ("lth_wolf",    "meat_dark",   "raw_wolf_meat",    None,          "bone",    "gold", "stripe"),
    "moose":    ("lth_moose",   "meat_dark",   "raw_moose_meat",   None,          "bone",    "gold", None),
    "griffin":  ("lth_griffin", "meat_red",    "raw_griffin_meat", "fth_griffin", "leather", "gold", "flecks"),
    "basilisk": ("lth_basilisk","meat_wyvern", "raw_basilisk_meat", None,         "bone",    "gold", "scales"),
    "wyvern":   ("lth_wyvern",  "meat_wyvern", "raw_wyvern_meat",  None,          "bone",    "gold", "scales"),
    "manticore":("lth_manticore","meat_red",   "raw_manticore_meat", None,        "bone",    "gold", "ridge"),
    "phoenix":  ("lth_phoenix", "hot",         "raw_phoenix_meat", "fth_phoenix", "leather", "gold", "embers"),
    "thunderbird": ("lth_thunderbird", "meat_dark", "raw_thunderbird_meat", "fth_thunderbird", "leather", "gold",
                    "flecks"),
}


def make_leather(animal):
    lth, _, _, _, _, _, mark = ANIMALS[animal]

    def prop(root):
        # The roll lies along x; the root turns its right end, the rolled spiral, to the viewer.
        cyl(root, "SM_Leather_Roll", (-0.85, 0, 0), (0.55, 0, 0), 0.42, lth, segs=20)
        for i, (r, key) in enumerate([(0.36, "leather"), (0.29, lth), (0.2, "leather"), (0.13, lth),
                                      (0.05, "leather")]):
            x = 0.55 + 0.012 * (i + 1)
            cyl(root, f"SM_Leather_Turn{i}", (x - 0.012, 0, 0.02 * i), (x, 0, 0.02 * i), r, key, segs=20)
        # The loose end hangs down in front, its edge left ragged like a hide's.
        flap = [(-0.85, -0.05), (0.42, -0.05), (0.5, -0.5), (0.28, -0.72), (-0.05, -0.6), (-0.4, -0.78),
                (-0.78, -0.66), (-0.95, -0.4)]
        slab(root, "SM_Leather_Flap", flap, lth, 0.08, y=-0.36, bevel=0.03)
        for i, x in enumerate((-0.55, 0.1)):
            cyl(root, f"SM_Leather_Tie{i}", (x, 0, 0), (x + 0.1, 0, 0), 0.45, "string", segs=20)
        front = -0.43
        if mark == "patches":
            for i, (x, z, s) in enumerate([(-0.5, -0.32, 0.16), (0.1, -0.5, 0.13), (-0.2, 0.18, 0.12)]):
                ball(root, f"SM_Leather_Patch{i}", (x, z), s, "furdark", y=front - 0.02 if z > 0 else -0.42,
                     squash=0.3)
        elif mark in ("dots", "flecks", "embers"):
            key = {"dots": "fth_chicken", "flecks": "gold", "embers": "hot"}[mark]
            for i, (x, z) in enumerate([(-0.62, -0.3), (-0.3, -0.48), (0.05, -0.36), (0.3, -0.55), (-0.35, 0.2),
                                        (0.25, 0.22)]):
                ball(root, f"SM_Leather_Dot{i}", (x, z), 0.06, key, y=-0.42 if z < 0 else front, squash=0.3)
        elif mark == "scales":
            for i, (x, z) in enumerate([(-0.65, -0.3), (-0.38, -0.3), (-0.1, -0.3), (0.18, -0.3), (-0.52, -0.52),
                                        (-0.24, -0.52), (0.04, -0.52), (0.3, -0.5)]):
                ball(root, f"SM_Leather_Scale{i}", (x, z), 0.1, "emerald", y=-0.41, squash=0.35)
        elif mark == "ridge":
            rod(root, "SM_Leather_Bristle", (-0.85, 0.36), (0.5, 0.36), 0.06, "furdark", y=-0.2)
        elif mark == "stripe":
            rod(root, "SM_Leather_Stripe", (-0.95, -0.42), (0.45, -0.3), 0.05, "furdark", y=-0.42)
        return (14, 0, -34)
    return prop


def make_meat(animal):
    _, meat, _, feather, _, _, _ = ANIMALS[animal]

    def prop(root):
        if feather:     # a drumstick: a rounded thigh tapering to a bare bone
            blob(root, "SM_Meat_Thigh", (0.3, 0, 0), 0.52, meat, (1.05, 0.75, 0.85))
            cyl(root, "SM_Meat_Shank", (-0.05, 0, 0), (-0.55, 0, 0), 0.34, meat, r1=0.13)
            cyl(root, "SM_Meat_Bone", (-0.5, 0, 0), (-1.0, 0, 0), 0.085, "bone")
            for side in (-1, 1):
                ball(root, f"SM_Meat_Knob{side}", (-1.04, side * 0.09), 0.12, "bone")
            ball(root, "SM_Meat_Skin", (0.42, 0.18), 0.16, "fat", y=-0.33, squash=0.35)
        else:           # a haunch on the bone, a rind of fat over the top, marbled
            blob(root, "SM_Meat_Haunch", (0.18, 0, 0), 0.62, meat, (1.15, 0.7, 0.85))
            slab(root, "SM_Meat_Rind", arc(0.18, 0.0, 0.56, 20, 150, 12) + arc(0.18, 0.05, 0.42, 145, 25, 10),
                 "fat", 0.5, bevel=0.04)
            cyl(root, "SM_Meat_Bone", (-0.45, 0, -0.05), (-1.05, 0, -0.05), 0.11, "bone")
            for side in (-1, 1):
                ball(root, f"SM_Meat_Knob{side}", (-1.1, -0.05 + side * 0.11), 0.15, "bone")
            for i, (x0, z0, x1, z1) in enumerate([(-0.1, -0.15, 0.25, -0.05), (0.3, -0.3, 0.55, -0.12),
                                                  (0.0, -0.38, 0.2, -0.32)]):
                rod(root, f"SM_Meat_Marble{i}", (x0, z0), (x1, z1), 0.03, "fat", y=-0.42, segs=6)
        return 32
    return prop


def make_feather(bird):
    key = ANIMALS[bird][3]

    def prop(root):
        rod(root, "SM_Feather_Quill", (0, -1.05), (0, 0.95), 0.04, "bone", y=0.0, segs=8)
        leaf(root, "SM_Feather_Vane", (0, -0.62), 90, 1.62, 0.34, key, y=0.0, ridge=0.06, n=10)
        if bird in ("turkey", "hawk", "owl"):
            for i, z in enumerate((-0.25, 0.1, 0.45)):
                rod(root, f"SM_Feather_Bar{i}", (-0.3, z), (0.3, z + 0.06), 0.035, "furdark", y=-0.07, segs=6)
        if bird == "eagle":
            leaf(root, "SM_Feather_Tip", (0, 0.55), 90, 0.46, 0.27, "fth_chicken", y=-0.03, ridge=0.04)
        if bird == "griffin":
            leaf(root, "SM_Feather_Inner", (0, -0.5), 90, 1.1, 0.16, "fth_hawk", y=-0.05, ridge=0.03)
        if bird == "phoenix":
            leaf(root, "SM_Feather_Flame", (0, 0.35), 90, 0.75, 0.3, "fire", y=-0.05, ridge=0.04)
        if bird == "duck":
            # The mallard's bright speculum bar across the vane.
            rod(root, "SM_Feather_Speculum", (-0.3, 0.05), (0.3, 0.12), 0.08, "cobalt", y=-0.07, segs=6)
        if bird == "goose":
            leaf(root, "SM_Feather_Tip", (0, 0.5), 90, 0.5, 0.28, "furdark", y=-0.03, ridge=0.04)
        if bird == "thunderbird":
            # A lightning-white tip and a crackle down the vane.
            leaf(root, "SM_Feather_Bolt", (0, 0.4), 90, 0.6, 0.26, "storm", y=-0.05, ridge=0.04)
            for i, (a, b) in enumerate([((0.15, -0.45), (-0.12, -0.1)), ((-0.12, -0.1), (0.12, 0.2))]):
                rod(root, f"SM_Feather_Crackle{i}", a, b, 0.035, "storm", y=-0.07, segs=6)
        return 38
    return prop


def make_leather_armour(animal, piece):
    lth, _, _, feather, trim, buckle, mark = ANIMALS[animal]

    def prop(root):
        if piece == "hood":
            return hood(root, lth, trim, feather=feather, gem="hot" if animal == "phoenix" else None)
        if piece == "body":
            extra = None
            if mark == "patches":
                extra = lambda r: [ball(r, f"SM_Patch{i}", (x, z), s, "furdark", y=-0.26, squash=0.3)
                                   for i, (x, z, s) in enumerate([(-0.38, 0.3, 0.14), (0.4, -0.6, 0.12)])]
            elif mark == "embers":
                extra = lambda r: [ball(r, f"SM_Ember{i}", (x, z), 0.06, "hot", y=-0.26, squash=0.4)
                                   for i, (x, z) in enumerate([(-0.35, 0.25), (0.42, 0.05), (-0.3, -0.7)])]
            return torso(root, lth, trim, kind="tunic", belt="leather" if trim != "leather" else "dark",
                         buckle=buckle, extra=extra)
        if piece == "chaps":
            return legs(root, lth, trim)
        return boots(root, lth, trim)
    return prop


def antler(root, side):
    s = side
    pts = [(s * 0.12, -0.1), (s * 0.52, 0.3), (s * 0.72, 0.82), (s * 0.58, 1.25)]
    for i in range(len(pts) - 1):
        rod(root, f"SM_Antler{s}_{i}", pts[i], pts[i + 1], 0.075 - 0.01 * i, "bone", y=0.05)
        ball(root, f"SM_Antler{s}_J{i}", pts[i + 1], 0.07 - 0.01 * i, "bone", y=0.05)
    for i, (a, b) in enumerate([((s * 0.52, 0.3), (s * 0.3, 0.72)), ((s * 0.72, 0.82), (s * 1.04, 1.08)),
                                ((s * 0.66, 0.6), (s * 1.05, 0.62))]):
        rod(root, f"SM_Antler{s}_Tine{i}", a, b, 0.05, "bone", y=0.05)


def prop_hunting(root):
    # A hunting arrow behind a stag's skull and antlers.
    rod(root, "SM_Hunt_Shaft", (-1.0, -1.0), (0.95, 0.75), 0.045, "wood", y=0.3, segs=8)
    slab(root, "SM_Hunt_Head", shift([(0, 0.16), (0.3, 0), (0, -0.16)], 0.92, 0.72), "metal", 0.1, y=0.3)
    for i, d in enumerate((0.0, 0.14)):
        leaf(root, f"SM_Hunt_Fletch{i}", (-0.95 + d, -0.95 + d * 0.9), 222, 0.34, 0.12, "fth_hawk", y=0.28,
             ridge=0.03)
    for s in (-1, 1):
        antler(root, s)
    blob(root, "SM_Hunt_Skull", (0, -0.05, -0.32), 0.36, "bone", (0.78, 0.55, 1.15))
    blob(root, "SM_Hunt_Snout", (0, -0.12, -0.72), 0.2, "bone", (0.8, 0.6, 1.0))
    for s in (-1, 1):
        ball(root, f"SM_Hunt_Eye{s}", (s * 0.13, -0.22), 0.08, "dark", y=-0.24, squash=0.4)
    ball(root, "SM_Hunt_Nose", (0, -0.82), 0.06, "dark", y=-0.24, squash=0.4)
    return 0


def prop_leatherworking(root):
    # A hide swatch with a seam half stitched and the needle still in it.
    swatch = [(-0.95, 0.55), (-0.4, 0.75), (0.25, 0.62), (0.85, 0.8), (0.95, 0.2), (0.82, -0.45), (0.92, -0.9),
              (0.2, -0.78), (-0.5, -0.95), (-0.9, -0.6), (-0.8, 0.0)]
    slab(root, "SM_Lw_Swatch", swatch, "lth_deer", 0.12, bevel=0.04)
    slab(root, "SM_Lw_Edge", [(-0.85, 0.4), (-0.7, 0.4), (0.62, -0.62), (0.52, -0.75)], "leather", 0.02, y=-0.07,
         bevel=0)
    for i in range(5):
        t = i / 4
        x, z = -0.72 + 1.2 * t, 0.3 - 0.95 * t
        rod(root, f"SM_Lw_Stitch{i}", (x - 0.1, z - 0.1), (x + 0.1, z + 0.1), 0.035, "cloth_red", y=-0.08, segs=6)
    rod(root, "SM_Lw_Needle", (0.45, -0.55), (1.05, 0.95), 0.05, "silver", y=-0.2, segs=8)
    ball(root, "SM_Lw_Eye", (0.98, 0.78), 0.055, "dark", y=-0.26, squash=0.5)
    thread = [(0.98, 0.78), (0.7, 0.95), (0.35, 0.88), (0.25, 0.5), (0.42, 0.2)]
    for i in range(len(thread) - 1):
        rod(root, f"SM_Lw_Thread{i}", thread[i], thread[i + 1], 0.035, "cloth_red", y=-0.22, segs=6)
    return 0


def knife(root, blade="metal", handle="bone"):
    slab(root, "SM_Knife_Blade", [(-0.12, -0.15), (0.13, -0.15), (0.2, 0.45), (0.02, 1.0), (-0.1, 0.5)], blade, 0.08)
    slab(root, "SM_Knife_Guard", [(-0.28, -0.26), (0.28, -0.26), (0.28, -0.14), (-0.28, -0.14)], "iron", 0.14)
    rod(root, "SM_Knife_Handle", (0, -0.26), (0, -0.95), 0.1, handle)
    for i, z in enumerate((-0.45, -0.7)):
        rod(root, f"SM_Knife_Wrap{i}", (-0.11, z), (0.11, z - 0.04), 0.03, "leather", y=-0.1, segs=6)
    return 40


def thimble(root):
    cyl(root, "SM_Thimble", (0, 0, -0.6), (0, 0, 0.45), 0.55, "silver", r1=0.45)
    blob(root, "SM_Thimble_Top", (0, 0, 0.45), 0.45, "silver", (1, 1, 0.45))
    for i, (x, z) in enumerate([(-0.2, 0.2), (0.12, 0.25), (-0.05, -0.05), (0.25, -0.05), (-0.3, -0.25),
                                (0.05, -0.32)]):
        blob(root, f"SM_Thimble_Dimple{i}", (x, -0.53 + 0.04 * abs(x), z), 0.05, "dark", (1, 0.4, 1))
    torus(root, "SM_Thimble_Rim", (0, 0, -0.55), 0.55, 0.06, "gold", axis="z")
    return (14, 0, 0)


GEAR_PROPS.update({
    "hunting_helmet_kit": lambda r: hood(r, "cloth_forest", "leather", feather="fth_hawk"),
    "hunting_chest_kit": lambda r: torso(r, "lth_deer", "cloth_forest", kind="tunic", belt="leather",
                                         buckle="bone"),
    "hunting_legs_kit": lambda r: legs(r, "cloth_forest", "lth_deer"),
    "hunting_boots_kit": lambda r: boots(r, "lth_rabbit", "fur"),
    "hunting_tool_kit": lambda r: knife(r, "metal", "bone"),
    "hunting_accessory_kit": lambda r: amulet(r, "string", "bone", "fth_eagle", shape="feather"),
    "leatherworking_helmet_kit": lambda r: cap(r, "lth_cow", "leather", "flat"),
    "leatherworking_chest_kit": lambda r: torso(r, "lth_cow", "leather", kind="apron"),
    "leatherworking_legs_kit": lambda r: legs(r, "cloth_canvas", "lth_cow"),
    "leatherworking_boots_kit": lambda r: boots(r, "lth_deer", "leather"),
    "leatherworking_tool_kit": lambda r: chisel(r, "metal", "bone", "copper"),
    "leatherworking_accessory_kit": thimble,
})
GEAR_PROPS.update({f"{a}_leather": make_leather(a) for a in ANIMALS})
GEAR_PROPS.update({spec[2]: make_meat(a) for a, spec in ANIMALS.items()})
GEAR_PROPS.update({f"{a}_feather": make_feather(a) for a, spec in ANIMALS.items() if spec[3]})
GEAR_PROPS.update({f"{a}_leather_{p}": make_leather_armour(a, p) for a in ANIMALS
                   for p in ("hood", "body", "chaps", "boots")})


# --- More gathering: Mining to 19 ores + 7 gem veins, Woodcutting's bushes, 11 more fish and herbs
# Production brief (arjun988 prop-artist / vegetation-artist / pixel-art-style / dark-gritty-mood),
# the same 32x32 pipeline and lantern grading as everything above:
#   - New ores reuse make_ore: metal nuggets in host rock (lead, zinc, platinum) or crystals growing
#     out of it (moonsilver, celestium, both glowing like the other late ores).
#   - Uncut gems are the gem alone, no rock, each with its own silhouette so they read apart at
#     32 texels: jade a smooth pebble, amethyst a cluster of points, topaz and ruby rough lumps,
#     sapphire a six-sided bipyramid, emerald a long prism, diamond an octahedron.
#   - Sticks are a bundle of three tied with twine, the bush shown by its leaves and berries
#     (holly red, juniper blue, briar black, glowing embers or stars on the fantasy bushes).
#   - Fish and herbs follow the existing species tables.
MORE_RAMPS = {
    # Ores:
    "lead":       (["#28324a", "#3e4c6c", "#5a6e94", "#8094bc", "#b0c0e0"], True, False),
    "zinc":       (["#4a5a5e", "#748a8e", "#a4bcbe", "#d4e6e6", "#f6ffff"], True, False),
    "platinum":   (["#4a4844", "#76726a", "#a6a298", "#d2cec4", "#f4f2ea"], True, False),
    "moonsilver": (["#1c2a44", "#34507a", "#5a84b4", "#8eb8e0", "#c8e4fa", "#f4fcff"], True, True),
    "celestium":  (["#2a1a08", "#5a3a10", "#9a6c1c", "#d8a83a", "#f8dc7c", "#fffbe0"], True, True),
    # Gems:
    "gem_jade":     (["#0a2016", "#12382a", "#1e5a40", "#2e7e58", "#4ea474", "#86cca0"], True, False),
    "gem_amethyst": (["#1a0a2a", "#2e1450", "#4a2280", "#6c38b0", "#9a62d8", "#c8a0f4"], True, False),
    "gem_topaz":    (["#3a1a04", "#6a3208", "#a45a10", "#d8881e", "#f4b444", "#ffe08a"], True, False),
    "gem_sapphire": (["#060c2a", "#0c1a52", "#142c86", "#2046bc", "#3a6ee6", "#8ab0ff"], True, False),
    "gem_emerald":  (["#041a0c", "#08321a", "#0e542c", "#188044", "#2eac62", "#7ae09a"], True, False),
    "gem_ruby":     (["#2a0408", "#4e0810", "#82101c", "#b81e2a", "#e23e44", "#ff8a86"], True, False),
    "gem_diamond":  (["#3a4450", "#62707e", "#94a6b4", "#c4d4de", "#e8f2f6", "#ffffff"], True, False),
    # Bushes: stick bark, then leaves and berries.
    "stk_hazel":   (["#2a1e14", "#46342a", "#685040", "#8a6e58", "#ac9078"], False, False),
    "stk_briar":   (["#1e0a0a", "#381414", "#5a2220", "#7c3430", "#9c4a40"], False, False),
    "stk_boxwood": (["#3a2c14", "#5e4a24", "#8a6e3a", "#b49654", "#d8bc78"], False, False),
    "stk_sumac":   (["#24120c", "#3e2016", "#5c3222", "#7c4830", "#9a6040"], False, False),
    "stk_dusk":    (["#120a1a", "#22142e", "#361e48", "#4c2c62", "#643e7e"], False, False),
    "stk_silver":  (["#2e3236", "#4c5258", "#727a82", "#9ca4ac", "#c8d0d6"], True, False),
    "sumacleaf":   (["#3a0c06", "#621a0a", "#922c10", "#c4461a", "#e8702c"], False, False),
    "berry_blue":  (["#141a2a", "#22304a", "#36486a", "#52668a", "#7a8eaa"], True, False),
    # Fish:
    "sardine":   (["#0e1626", "#18263c", "#28405c", "#3e5e7e", "#5e82a0", "#94b6cc"], True, False),
    "herring":   (["#0c1420", "#162236", "#243852", "#385472", "#527494", "#80a0bc"], True, False),
    "mackerel":  (["#0a1a16", "#122c26", "#1e443a", "#2e6050", "#447e6a", "#64a08a"], True, False),
    "cod":       (["#1a1a0e", "#2c2c18", "#444226", "#5e5c36", "#7c7a4a", "#a09e66"], True, False),
    "snapper":   (["#2a0a0a", "#4a1212", "#741e1a", "#a0302a", "#c84a3e", "#e8786a"], True, False),
    "halibut":   (["#16120c", "#262016", "#3a3222", "#524830", "#6c6040", "#8a7e56"], True, False),
    "grouper":   (["#1a120a", "#2e2012", "#46321c", "#624628", "#7e5e36", "#9e7a4a"], True, False),
    "angler":    (["#120c08", "#1e1610", "#30241a", "#463626", "#5e4a34", "#7a6246"], True, False),
    "moonray":   (["#101830", "#1a2a4e", "#2a4272", "#40609a", "#6488c0", "#9cc0e8"], True, False),
    "stormfin":  (["#0e1218", "#1a2028", "#2a323e", "#3e4a5a", "#56667a", "#76889e"], True, False),
    "starscale": (["#1a1206", "#30220c", "#4e3814", "#72541e", "#98722c", "#c09a44"], True, False),
    # Herbs:
    "clover":     (["#0c1a0c", "#142c14", "#1e4420", "#2c602c", "#3e7e3a", "#5a9e50"], False, False),
    "cloverbloom":(["#3a1a2a", "#5e2c44", "#8a4664", "#b46a88", "#d898ae", "#f0c4d2"], False, False),
    "dandelion":  (["#4a3006", "#7a520c", "#b07e16", "#e0ac22", "#f8d43c", "#fff08a"], False, False),
    "marigold":   (["#3a1004", "#621c06", "#94320c", "#c84e14", "#ec7420", "#fca448"], False, False),
    "pinkbloom":  (["#3a1424", "#5e2038", "#8a3454", "#b45276", "#d87c9c", "#f2aec4"], False, False),
    "mandrake":   (["#2a1c10", "#44301c", "#64482c", "#86643e", "#a88454", "#c8a670"], False, False),
    "foxglove":   (["#2a0a26", "#481240", "#702060", "#9a3484", "#c050a8", "#e07ccc"], False, False),
    "frost":      (["#142838", "#24465e", "#3a6a88", "#5c94b2", "#8cc0d8", "#cceef8"], True, True),
    "spiritmoss": (["#062a22", "#0c4a3a", "#147058", "#22987a", "#44c09e", "#8ae8cc"], False, True),
    "dream":      (["#2a1238", "#46205c", "#6a3488", "#9450b4", "#bc7cdc", "#e4b4f6"], False, True),
}
RAMPS.update(MORE_RAMPS)
RAMP_RGB.update({k: grade([hexc(c) for c in v[0]]) for k, v in MORE_RAMPS.items()})

ORES.update({
    "lead_ore":       ("rockdark", "lead", [(-0.4, 0.28, 0.28), (0.36, 0.34, 0.25), (0.05, -0.3, 0.27)]),
    "zinc_ore":       ("rockdark", "zinc", [(-0.42, 0.22, 0.3), (0.32, 0.4, 0.28), (0.1, -0.32, 0.32)]),
    "platinum_ore":   ("rockdark", "platinum", [(-0.38, 0.3, 0.3), (0.38, 0.3, 0.27), (0.0, -0.32, 0.29)]),
    "moonsilver_ore": ("rockdark", None, []),
    "celestium_ore":  ("rockdark", None, []),
})
CRYSTALS.update({"moonsilver_ore": "moonsilver", "celestium_ore": "celestium"})

# gem id -> (ramp, shape)
GEMS = {
    "jade": ("gem_jade", "pebble"), "amethyst": ("gem_amethyst", "points"), "topaz": ("gem_topaz", "lump"),
    "sapphire": ("gem_sapphire", "bipyramid"), "emerald": ("gem_emerald", "prism"),
    "ruby": ("gem_ruby", "lump"), "diamond": ("gem_diamond", "octahedron"),
}


def make_gem(gem):
    key, shape = GEMS[gem]

    def prop(root):
        if shape == "pebble":       # polished-smooth and rounded, with a smaller chip beside it
            blob(root, "SM_Gem_Pebble", (0.0, 0, 0.05), 0.78, key, (1.15, 0.7, 0.85))
            blob(root, "SM_Gem_Chip", (0.8, -0.3, -0.55), 0.32, key, (1.1, 0.8, 0.8))
            return (10, 0, 0)
        if shape == "points":       # a geode cluster: crystal points from a small dark base
            rock(root, "SM_Gem_Base", (0, 0, -0.55), 0.55, "rockdark", (1.3, 0.8, 0.55), seed=4, subdiv=1)
            for i, (dx, length, r, lean) in enumerate([(0.0, 1.35, 0.26, -4), (-0.45, 0.95, 0.2, -32),
                                                      (0.45, 1.0, 0.21, 30), (-0.15, 0.7, 0.16, 58)]):
                base = Vector((dx, -0.15, -0.45))
                axis = Vector((math.sin(math.radians(lean)), -0.2, math.cos(math.radians(lean)))).normalized()
                mid = base + axis * length * 0.68
                cyl(root, f"SM_Gem_Point{i}", base, mid, r, key, segs=6, smooth=False)
                cyl(root, f"SM_Gem_Tip{i}", mid, mid + axis * length * 0.32, r, key, r1=0.0, segs=6, smooth=False)
            return (8, 0, 0)
        if shape == "lump":         # a rough, faceted lump on its own (a chip beside it reads as meat)
            seed = 21 if gem == "topaz" else 33
            squash = (0.95, 0.8, 1.2) if gem == "topaz" else (1.15, 0.85, 0.9)
            rock(root, "SM_Gem_Lump", (0, 0, 0), 0.92, key, squash, seed=seed, subdiv=1, jitter=(0.72, 1.22))
            return (12, 0, 18)
        if shape == "bipyramid":    # two six-sided cones point to point
            cyl(root, "SM_Gem_Top", (0, 0, 0.0), (0, 0, 1.0), 0.62, key, r1=0.0, segs=6, smooth=False)
            cyl(root, "SM_Gem_Bottom", (0, 0, 0.0), (0, 0, -1.0), 0.62, key, r1=0.0, segs=6, smooth=False)
            return (12, 0, 20)
        if shape == "prism":        # a long six-sided crystal, flat-ended, lying on the diagonal
            cyl(root, "SM_Gem_Prism", (-0.7, 0, -0.7), (0.62, 0, 0.62), 0.38, key, segs=6, smooth=False)
            cyl(root, "SM_Gem_Small", (0.15, -0.3, -0.85), (0.75, -0.3, -0.35), 0.2, key, segs=6, smooth=False)
            return (10, 0, 20)
        # octahedron: four-sided cones point to point, turned so a corner faces the viewer
        cyl(root, "SM_Gem_Top", (0, 0, 0.0), (0, 0, 1.05), 0.78, key, r1=0.0, segs=4, smooth=False)
        cyl(root, "SM_Gem_Bottom", (0, 0, 0.0), (0, 0, -1.05), 0.78, key, r1=0.0, segs=4, smooth=False)
        return (14, 0, 30)
    return prop


# bush -> (stick bark, leaf ramp, berry ramp or None, thorns)
BUSHES = {
    "hazel":      ("stk_hazel", "green", None, False),
    "juniper":    ("twig", "greendark", "berry_blue", False),
    "holly":      ("twig", "greendark", "blood", False),
    "hawthorn":   ("bark_blackthorn", "green", "blood", True),
    "briar":      ("stk_briar", "nettle", "berry", True),
    "boxwood":    ("stk_boxwood", "thyme", None, False),
    "sumac":      ("stk_sumac", "sumacleaf", "blood", False),
    "duskthorn":  ("stk_dusk", "night", "voidstone", True),
    "silverleaf": ("stk_silver", "silver", None, False),
    "emberbriar": ("twig", "fire", "hot", True),
    "starthorn":  ("bark_elderwood", "aether", "starbloom", True),
}


def make_sticks(bush):
    bark, leaf_key, berry, thorns = BUSHES[bush]

    def prop(root):
        # Three sticks fanned slightly, tied in the middle with twine.
        sticks = [((-0.95, -0.72), (0.9, 0.62)), ((-0.9, -0.5), (0.95, 0.38)), ((-0.82, -0.88), (0.78, 0.8))]
        for i, (a, b) in enumerate(sticks):
            rod(root, f"SM_Stick{i}", a, b, 0.075, bark, y=0.04 * i, segs=8)
        rod(root, "SM_Stick_Twine", (-0.12, 0.12), (0.14, -0.2), 0.1, "string", y=-0.12, segs=8)
        if thorns:
            for i, (x, z, ang) in enumerate([(-0.6, -0.48, 120), (-0.25, -0.18, 300), (0.35, 0.3, 120),
                                             (0.62, 0.52, 300)]):
                leaf(root, f"SM_Stick_Thorn{i}", (x, z), ang, 0.17, 0.05, bark, y=-0.06, ridge=0.02, n=4)
        # A sprig of the bush's leaves at the top end of the bundle.
        for i, (ang, ln, h) in enumerate([(60, 0.55, 0.2), (115, 0.5, 0.18), (165, 0.42, 0.15)]):
            leaf(root, f"SM_Stick_Leaf{i}", (0.72, 0.58), ang, ln, h, leaf_key, y=-0.1, ridge=0.06)
        if berry:
            for i, (x, z) in enumerate([(0.88, 0.42), (1.02, 0.56), (0.8, 0.25)]):
                ball(root, f"SM_Stick_Berry{i}", (x, z), 0.14, berry, y=-0.18)
        return 0
    return prop


MORE_FISH = {
    "raw_sardine":   dict(back="sardine", x=(-0.75, 0.78), top=0.22, bot=0.22, peak=0.55, tail=(0.34, 0.26, 0.2),
                          dorsal=[(-0.1, 0.18), (0.12, 0.19), (-0.1, 0.36)], stripe=True, eye=0.6,
                          spot_key="dark", spots=[(0.3, 0.06), (0.15, 0.06), (0.0, 0.06)]),
    "raw_herring":   dict(back="herring", x=(-0.8, 0.8), top=0.24, bot=0.26, peak=0.5, tail=(0.36, 0.3, 0.22),
                          dorsal=[(-0.12, 0.2), (0.12, 0.22), (-0.06, 0.42)], eye=0.62),
    "raw_mackerel":  dict(back="mackerel", x=(-0.78, 0.8), top=0.26, bot=0.24, peak=0.55, tail=(0.4, 0.38, 0.26),
                          dorsal=[(-0.05, 0.22), (0.18, 0.22), (0.0, 0.42)], finlets=True, eye=0.62,
                          spots=[(-0.45, 0.14), (-0.25, 0.17), (-0.05, 0.17), (0.15, 0.17), (0.35, 0.14)]),
    "raw_cod":       dict(back="cod", x=(-0.75, 0.8), top=0.32, bot=0.3, peak=0.6, tail=(0.32, 0.3, 0.05),
                          dorsal=[(-0.5, 0.26), (0.35, 0.3), (0.2, 0.48), (-0.05, 0.4), (-0.25, 0.48)],
                          whiskers=True, eye=0.58, spots=[(-0.4, 0.1), (-0.1, 0.16), (0.2, 0.1), (-0.25, -0.05)]),
    "raw_snapper":   dict(back="snapper", x=(-0.7, 0.75), top=0.42, bot=0.34, peak=0.62, tail=(0.34, 0.34, 0.14),
                          dorsal=[(-0.42, 0.32), (0.3, 0.38), (0.22, 0.6), (0.05, 0.52), (-0.1, 0.62),
                                  (-0.28, 0.54)], mouth=True, eye=0.52),
    "raw_halibut":   dict(back="halibut", x=(-0.68, 0.78), top=0.5, bot=0.48, peak=0.5, tail=(0.28, 0.36, 0.04),
                          dorsal=[(-0.55, 0.36), (0.45, 0.4), (0.3, 0.54), (-0.45, 0.5)], eye=0.55,
                          spot_key="petal", spots=[(-0.35, 0.2), (-0.05, -0.1), (0.25, 0.22), (0.1, 0.05)]),
    "raw_grouper":   dict(back="grouper", x=(-0.7, 0.75), top=0.44, bot=0.4, peak=0.58, tail=(0.3, 0.32, 0.0),
                          dorsal=[(-0.4, 0.32), (0.3, 0.4), (0.15, 0.58), (-0.25, 0.54)], blotches=True,
                          mouth=True, eye=0.52),
    "raw_anglerfish": dict(back="angler", x=(-0.6, 0.65), top=0.46, bot=0.44, peak=0.7, tail=(0.3, 0.3, 0.08),
                           dorsal=[(-0.3, 0.3), (0.0, 0.38), (-0.2, 0.52)], mouth=True, lure=True, eye=0.42,
                           spot_key="hot", spots=[]),
    "raw_moonray":   dict(back="moonray", x=(-0.62, 0.62), top=0.56, bot=0.52, peak=0.5, tail=(0.6, 0.08, 0.0),
                          dorsal=[(-0.1, 0.4), (0.1, 0.4), (0.0, 0.5)], eye=0.42, spot_key="moon",
                          spots=[(-0.3, 0.2), (0.0, 0.3), (0.28, 0.18), (-0.15, -0.12), (0.15, -0.2)]),
    "raw_stormfin":  dict(back="stormfin", x=(-0.72, 0.8), top=0.36, bot=0.32, peak=0.6, tail=(0.44, 0.52, 0.34),
                          dorsal=[(-0.05, 0.3), (0.3, 0.3), (0.0, 0.78), (-0.12, 0.66)], finlets=True, eye=0.6,
                          spot_key="storm", spots=[(-0.4, 0.05), (-0.2, 0.12), (0.0, 0.04), (0.2, 0.12)]),
    "raw_starscale": dict(back="starscale", x=(-0.72, 0.78), top=0.38, bot=0.36, peak=0.58, tail=(0.38, 0.42, 0.22),
                          dorsal=[(-0.15, 0.32), (0.25, 0.34), (0.02, 0.66)], eye=0.56, spot_key="starbloom",
                          spots=[(-0.42, 0.12), (-0.18, 0.2), (0.08, 0.12), (0.3, 0.2), (-0.3, -0.06), (0.15, -0.08)]),
}
FISH.update(MORE_FISH)


def prop_yarrow(root):
    # A flat-topped cluster of tiny white flowers on branching stems, feathery leaves below.
    rod(root, "SM_Yarrow_Stem", (0, -1.0), (0, 0.3), 0.04, "stem", y=0.06)
    for i, tx in enumerate((-0.5, -0.15, 0.2, 0.52)):
        rod(root, f"SM_Yarrow_Branch{i}", (0, 0.1), (tx, 0.45), 0.03, "stem", y=0.04)
    for i in range(11):
        x = -0.62 + 0.124 * i
        z = 0.52 + 0.08 * math.sin(i * 1.7)
        ball(root, f"SM_Yarrow_Flower{i}", (x, z), 0.11, "petal", y=-0.06)
    for side in (-1, 1):
        for k in range(4):
            z = -0.85 + 0.2 * k
            leaf(root, f"SM_Yarrow_Leaf{side}{k}", (0, z), 90 - side * 60, 0.42 - 0.05 * k, 0.07, "thyme", y=0.02,
                 ridge=0.03, n=6)
    return 0


def prop_valerian(root):
    # The prize is the pale, stringy root bundle; a stem of tiny pink flowers above it.
    for i, (ex, ez) in enumerate([(-0.55, -1.0), (-0.25, -1.05), (0.05, -1.0), (0.35, -0.98), (0.6, -0.85)]):
        rod(root, f"SM_Val_Root{i}", (0.0, -0.3), (ex, ez), 0.05, "mandrake", y=0.02 * i, segs=8)
    blob(root, "SM_Val_Crown", (0.0, 0, -0.3), 0.22, "mandrake", (1.2, 0.8, 0.8))
    rod(root, "SM_Val_Stem", (0.0, -0.3), (0.0, 0.5), 0.04, "stem", y=-0.02)
    for i in range(9):
        a = math.radians(20 * i - 80)
        ball(root, f"SM_Val_Flower{i}", (0.34 * math.sin(a), 0.62 + 0.18 * math.cos(a)), 0.1, "pinkbloom", y=-0.08)
    for side in (-1, 1):
        leaf(root, f"SM_Val_Leaf{side}", (0.0, 0.05), 90 - side * 55, 0.5, 0.11, "green", y=-0.02, ridge=0.05)
    return 0


def prop_foxglove(root):
    # A tall spike of drooping purple-pink bells, buds at the tip.
    rod(root, "SM_Fox_Stem", (0, -1.0), (0.03, 0.95), 0.045, "stem", y=0.06)
    for i in range(5):
        z = -0.35 + 0.25 * i
        side = 1 if i % 2 else -1
        r = 0.17 - 0.02 * i
        cyl(root, f"SM_Fox_Bell{i}", (0.02, -0.05, z + 0.05), (0.02 + side * 0.32, -0.12, z - 0.12), r * 0.6,
            "foxglove", r1=r, segs=10)
    for i, z in enumerate((0.95, 0.82)):
        ball(root, f"SM_Fox_Bud{i}", (0.03 + 0.06 * (-1) ** i, z), 0.07, "foxglove", y=-0.06)
    for side in (-1, 1):
        leaf(root, f"SM_Fox_Leaf{side}", (0, -0.85), 90 - side * 48, 0.62, 0.18, "sage", y=0.04, ridge=0.08)
    return 0


def prop_spiritmoss(root):
    # A glowing mound of moss with a few sprouting stalks tipped with light.
    mound = [(x, -0.9 + (z + 0.9) * 0.7) for x, z in arc(0, -0.9, 1.0, 0, 180, 16)]
    slab(root, "SM_Moss_Mound", mound, "spiritmoss", 0.6, bevel=0.08)
    for i, (x, z) in enumerate([(-0.55, -0.55), (-0.1, -0.35), (0.4, -0.5), (0.15, -0.7), (-0.35, -0.75)]):
        ball(root, f"SM_Moss_Tuft{i}", (x, z), 0.16, "greendark", y=-0.32, squash=0.5)
    for i, (x, top) in enumerate([(-0.35, 0.35), (0.05, 0.6), (0.42, 0.25)]):
        rod(root, f"SM_Moss_Stalk{i}", (x, -0.3), (x + 0.05, top), 0.03, "stem", y=-0.1)
        ball(root, f"SM_Moss_Light{i}", (x + 0.05, top + 0.05), 0.1, "spiritmoss", y=-0.14)
    return 0


def prop_dreamblossom(root):
    # A soft lilac bloom that glows, drifting sparkles of pollen around it.
    rod(root, "SM_Dream_Stem", (-0.05, -1.0), (0, 0.1), 0.045, "stem", y=0.08)
    for side in (-1, 1):
        leaf(root, f"SM_Dream_Leaf{side}", (-0.02, -0.55), 90 - side * 52, 0.58, 0.2, "greendark", y=0.04,
             ridge=0.08)
    for i in range(5):
        a = math.radians(90 + 72 * i)
        blob(root, f"SM_Dream_Petal{i}", (0.3 * math.cos(a), -0.05, 0.4 + 0.3 * math.sin(a)), 0.27, "dream",
             (1.0, 0.5, 1.0))
    ball(root, "SM_Dream_Core", (0, 0.4), 0.13, "petal", y=-0.22)
    for i, (x, z) in enumerate([(-0.7, 0.75), (0.68, 0.85), (0.75, 0.1), (-0.72, 0.05)]):
        ball(root, f"SM_Dream_Spark{i}", (x, z), 0.06, "starbloom", y=-0.1)
    return 0


MORE_HERBS = {"yarrow": prop_yarrow, "valerian": prop_valerian, "foxglove": prop_foxglove,
              "spiritmoss": prop_spiritmoss, "dreamblossom": prop_dreamblossom}

GEAR_PROPS.update({o: make_ore(o) for o in ("lead_ore", "zinc_ore", "platinum_ore", "moonsilver_ore", "celestium_ore")})
GEAR_PROPS.update({f"uncut_{g}": make_gem(g) for g in GEMS})
GEAR_PROPS.update({f"{b}_sticks": make_sticks(b) for b in BUSHES})
GEAR_PROPS.update({f: make_fish(f) for f in MORE_FISH})
GEAR_PROPS.update(MORE_HERBS)


# --- Crafted from the new gathering items: shortbows from sticks, the new metals' bars and gear,
# gem rings and necklaces. Production brief (arjun988 prop-artist / hard-surface / pixel-art-style):
#   - Shortbows are a compact recurve, its tips flicking forward, in the bush's stick bark, with
#     the bush's berry or leaf colour as a tip bead so they read apart from the longer log bows.
#   - Metal gear is the shared plate helm / chestplate / leggings / boots / sword in the metal's
#     ramp with a contrasting trim; bars are the shared stacked ingots.
#   - Rings are a band with the gem set on top; necklaces a gem on a medallion on a chain.
def shortbow(root, wood, grip="leather", tip=None):
    outer = arc(0.32, 0, 0.82, 118, 242, 12)
    inner = arc(0.32, 0, 0.66, 238, 122, 10)
    slab(root, "SM_Short_Bow", outer + inner, wood, 0.14)
    # Recurved tips: a short kick forward at each end.
    for i, (a, b) in enumerate([(outer[0], (outer[0][0] + 0.22, outer[0][1] + 0.12)),
                                (outer[-1], (outer[-1][0] + 0.22, outer[-1][1] - 0.12))]):
        rod(root, f"SM_Short_Tip{i}", a, b, 0.06, wood, segs=8)
        if tip:
            ball(root, f"SM_Short_Bead{i}", b, 0.1, tip, y=-0.05)
    slab(root, "SM_Short_Grip", [(-0.56, -0.14), (-0.4, -0.14), (-0.4, 0.14), (-0.56, 0.14)], grip, 0.2)
    rod(root, "SM_Short_String", (outer[0][0] + 0.2, outer[0][1] + 0.1), (outer[-1][0] + 0.2, outer[-1][1] - 0.1),
        0.04, "string")
    return 35


# metal -> (main ramp, trim ramp)
NEW_METALS = {"lead": ("lead", "iron"), "zinc": ("zinc", "iron"), "platinum": ("platinum", "gold"),
              "moonsilver": ("moonsilver", "silver"), "celestium": ("celestium", "gold")}
GEAR_PROPS.update({f"{m}_bar": (lambda k: lambda r: ingots(r, k))(main) for m, (main, _) in NEW_METALS.items()})
for m, (main, trim) in NEW_METALS.items():
    GEAR_PROPS.update({
        f"{m}_helmet": (lambda a, b: lambda r: helm(r, a, b, face="visor"))(main, trim),
        f"{m}_chestplate": (lambda a, b: lambda r: torso(r, a, b, kind="plate"))(main, trim),
        f"{m}_leggings": (lambda a, b: lambda r: legs(r, a, b, kind="plate"))(main, trim),
        f"{m}_boots": (lambda a, b: lambda r: boots(r, a, b, kind="plate"))(main, trim),
        f"{m}_sword": (lambda a, b: lambda r: sword(r, a, b, "leather"))(main, trim),
    })
GEAR_PROPS.update({f"{b}_shortbow": (lambda spec: lambda r: shortbow(r, spec[0], "leather", spec[2] or spec[1]))(spec)
                   for b, spec in BUSHES.items()})
# gem -> band metal (the bar it is set in)
JEWELLERY = {"sapphire": "silver", "emerald": "gold", "ruby": "gold", "diamond": "platinum"}
GEAR_PROPS.update({f"{g}_ring": (lambda g, m: lambda r: ring(r, m, f"gem_{g}", m))(g, m) for g, m in JEWELLERY.items()})
GEAR_PROPS.update({f"{g}_necklace": (lambda g, m: lambda r: amulet(r, m, m, f"gem_{g}", shape="medallion"))(g, m)
                   for g, m in JEWELLERY.items()})


# --- Fibre plants (Herbalism), twine (Leatherworking) and fishing rods (Woodworking). Production
# brief (arjun988 prop-artist / vegetation-artist / pixel-art-style):
#   - Fibre plants are a harvested sheaf tied with a band, each read by its head: flax's blue
#     flowers, hemp's fan leaves, silkgrass's long silver blades, moonreed's glowing cattails,
#     spidervine's coil draped in silk, starsilk's open golden boll of white fluff.
#   - Twine is a wooden spool wound in the fibre's colour with a loose end.
#   - Rods are a tapered pole in the rod's wood, the line in its twine's colour; from the Willow
#     Rod up a reel and a lure, both getting finer by tier. The Wooden Rod is a bare stick and line.
FIBRE_RAMPS = {
    "flax":        (["#2a2410", "#4a4020", "#706232", "#988a48", "#bcae66"], False, False),
    "flax_blue":   (["#141c3a", "#22305e", "#36508e", "#5a7cc0", "#8eaee6"], False, False),
    "hemp":        (["#0e1a0c", "#1a2e14", "#2a4620", "#3e622c", "#56803c", "#76a050"], False, False),
    "silkgrass":   (["#2a3230", "#46524c", "#687a70", "#90a496", "#bccabe", "#e2ece2"], False, False),
    "moonreed":    (["#141c2a", "#223044", "#344a62", "#4c6884", "#6a88a6"], False, False),
    "spidervine":  (["#140a1a", "#24122e", "#381c46", "#502a62", "#6c3c80"], False, False),
    "silk":        (["#5a5a66", "#8a8a98", "#b8b8c6", "#e0e0ea", "#fafaff"], True, False),
    "starsilk":    (["#3a2a0a", "#624a14", "#94721e", "#c49c2e", "#e8c44c"], True, False),
    "twine_flax":       (["#3a2c18", "#5e4a2a", "#8a7044", "#b49a66", "#d8c48e"], False, False),
    "twine_hemp":       (["#1e2210", "#363c1c", "#545c2c", "#767e40", "#9aa258"], False, False),
    "twine_silkgrass":  (["#3a4240", "#5e6a66", "#8a9890", "#b6c4bc", "#dee8e2"], True, False),
    "twine_moonreed":   (["#16223a", "#283c60", "#40608c", "#6488b8", "#94b6e0"], True, False),
    "twine_spidervine": (["#2e2238", "#4e3e5e", "#7a6a8e", "#aa9cbe", "#dcd2ea"], True, False),
    "twine_starsilk":   (["#4a3816", "#7a6228", "#ae9442", "#dcc472", "#f8ecb4"], True, False),
}
RAMPS.update(FIBRE_RAMPS)
RAMP_RGB.update({k: grade([hexc(c) for c in v[0]]) for k, v in FIBRE_RAMPS.items()})


def sheaf(root, stalk, n=5, spread=0.42, length=1.7, r=0.04, band="string"):
    """Stalks fanned out from a tie near the bottom; returns the stalk tips."""
    tips = []
    for i in range(n):
        t = i / (n - 1) - 0.5
        tip = (t * spread * 2, -0.95 + length + abs(t) * -0.25)
        rod(root, f"SM_Sheaf_Stalk{i}", (t * 0.18, -0.98), tip, r, stalk, y=0.04 * (i % 2), segs=6)
        tips.append(tip)
    cyl(root, "SM_Sheaf_Band", (0, 0, -0.52), (0, 0, -0.38), 0.2, band, segs=12)
    return tips


def prop_flax(root):
    for i, tip in enumerate(sheaf(root, "flax")):
        ball(root, f"SM_Flax_Flower{i}", tip, 0.13, "flax_blue", y=-0.08, squash=0.8)
    return 8


def prop_hemp(root):
    tips = sheaf(root, "hemp", n=3, spread=0.36, length=1.35, r=0.06)
    for i, (x, z) in enumerate(tips):
        for j, ang in enumerate((40, 70, 90, 110, 140)):
            leaf(root, f"SM_Hemp_Leaf{i}{j}", (x, z - 0.05), ang, 0.62 if ang == 90 else 0.5, 0.12, "hemp",
                 y=-0.05 - 0.01 * j, ridge=0.04)
    return 6


def prop_silkgrass(root):
    for i, ang in enumerate((62, 74, 86, 98, 110, 122)):
        leaf(root, f"SM_Silkgrass_Blade{i}", (0, -0.95), ang, 1.9 - abs(ang - 92) * 0.008, 0.09, "silkgrass",
             y=0.02 * (i % 2), ridge=0.03)
    cyl(root, "SM_Silkgrass_Band", (0, 0, -0.6), (0, 0, -0.46), 0.18, "string", segs=12)
    return 4


def prop_moonreed(root):
    for i, tip in enumerate(sheaf(root, "moonreed", n=4, spread=0.34, length=1.55, r=0.045)):
        x, z = tip
        cyl(root, f"SM_Moonreed_Head{i}", (x, 0, z - 0.42), (x, 0, z - 0.06), 0.1, "moon", segs=10)
        rod(root, f"SM_Moonreed_Spike{i}", (x, z - 0.06), (x, z + 0.1), 0.02, "moonreed", segs=6)
    return 6


def prop_spidervine(root):
    pts = [(0.55 * math.cos(a) * (1 - a / 30), 0.55 * math.sin(a) * (1 - a / 30) - 0.1)
           for a in [i * 0.45 for i in range(30)]]
    for i in range(len(pts) - 1):
        rod(root, f"SM_Spidervine_Coil{i}", pts[i], pts[i + 1], 0.075, "spidervine", y=0.01 * (i % 3), segs=6)
    for i, (a, b) in enumerate([((-0.6, 0.5), (0.5, -0.55)), ((-0.45, -0.6), (0.62, 0.42)), ((-0.7, 0.0), (0.7, 0.05))]):
        rod(root, f"SM_Spidervine_Silk{i}", a, b, 0.025, "silk", y=-0.12, segs=6)
    for i, (x, z) in enumerate([(0.4, 0.6), (-0.62, -0.42)]):
        leaf(root, f"SM_Spidervine_Leaf{i}", (x * 0.8, z * 0.8), math.degrees(math.atan2(z, x)), 0.36, 0.14,
             "spidervine", y=-0.05, ridge=0.05)
    return 0


def prop_starsilk(root):
    for i, ang in enumerate(range(0, 360, 72)):
        leaf(root, f"SM_Starsilk_Husk{i}", (0, -0.15), ang + 54, 0.72, 0.3, "starsilk", y=0.12, ridge=0.08)
    for i, (x, z, r) in enumerate([(0, 0.05, 0.34), (-0.3, -0.22, 0.27), (0.3, -0.24, 0.27), (-0.18, 0.3, 0.22),
                                   (0.2, 0.3, 0.22)]):
        ball(root, f"SM_Starsilk_Fluff{i}", (x, z), r, "silk", y=-0.05 - 0.04 * i)
    ball(root, "SM_Starsilk_Glint", (0.08, 0.12), 0.08, "starmetal", y=-0.42)
    rod(root, "SM_Starsilk_Stem", (0, -0.62), (0.12, -1.0), 0.05, "stem")
    return 0


def spool(root, twine):
    for i, z in enumerate((-0.72, 0.62)):
        cyl(root, f"SM_Spool_End{i}", (0, 0, z), (0, 0, z + 0.12), 0.62, "wood", segs=20)
    cyl(root, "SM_Spool_Wound", (0, 0, -0.6), (0, 0, 0.62), 0.5, twine, segs=20)
    for i, z in enumerate((-0.42, -0.14, 0.14, 0.42)):
        torus(root, f"SM_Spool_Wrap{i}", (0, 0, z), 0.5, 0.05, twine, axis="z")
    rod(root, "SM_Spool_End", (0.45, 0.25), (0.92, -0.78), 0.035, twine, y=-0.42, segs=6)
    return (18, 0, -14)


def rod_pole(root, wood, line, reel=None, lure=None):
    cyl(root, "SM_Pole", (0, 0, -1.0), (0, 0, 1.05), 0.1, wood, r1=0.045)
    cyl(root, "SM_Pole_Grip", (0, 0, -1.0), (0, 0, -0.55), 0.125, "leather" if reel else wood)
    if reel:
        cyl(root, "SM_Pole_Reel", (-0.08, 0, -0.45), (-0.26, 0, -0.45), 0.17, reel)
    rod(root, "SM_Pole_Line", (0, 1.05), (0.82, 0.12), 0.04, line, y=-0.02, segs=6)
    ball(root, "SM_Pole_Lure", (0.82, 0.06), 0.11 if lure else 0.08, lure or "wood", y=-0.02)
    return 40


FIBRES = {"flax": prop_flax, "hemp": prop_hemp, "silkgrass": prop_silkgrass, "moonreed": prop_moonreed,
          "spidervine": prop_spidervine, "starsilk": prop_starsilk}
GEAR_PROPS.update(FIBRES)
GEAR_PROPS.update({f"{f}_twine": (lambda k: lambda r: spool(r, k))(f"twine_{f}") for f in FIBRES})
# rod -> (wood, line, reel, lure)
FISHING_RODS = {
    "wooden_rod": ("twig", "string", None, None),
    "willow_rod": ("bark_willow", "twine_flax", "iron", "cloth_red"),
    "oak_rod": ("bark_oak", "twine_hemp", "iron", "gold"),
    "maple_rod": ("bark_maple", "twine_silkgrass", "silver", "sap"),
    "ash_rod": ("bark_ash", "twine_moonreed", "silver", "moon"),
    "cedar_rod": ("bark_cedar", "twine_spidervine", "gold", "emerald"),
    "ironwood_rod": ("bark_ironwood", "twine_starsilk", "gold", "starmetal"),
}
GEAR_PROPS.update({k: (lambda s: lambda r: rod_pole(r, *s))(spec) for k, spec in FISHING_RODS.items()})


# --- Blank equipment-slot silhouettes for the loadout grid: the same props as the gear, all in one
# cool slate ramp (detail cut-outs in a deeper slate), so an empty slot shows what goes in it
# without looking like an item you own. Written to Resources/Pachari/EquipmentSlots/<slot>.png.
SLOT_RAMPS = {
    "slot":      (["#1a1d24", "#262a33", "#343944", "#454b57", "#575e6b"], False, False),
    "slot_dark": (["#101217", "#15181e", "#1b1f26"], False, False),
}
RAMPS.update(SLOT_RAMPS)
RAMP_RGB.update({k: grade([hexc(c) for c in v[0]]) for k, v in SLOT_RAMPS.items()})
SLOT_OUT = os.path.join(os.path.dirname(os.path.dirname(OUT)), "Resources", "Pachari", "EquipmentSlots")


def blank(build):
    """Builds a prop, then repaints every part in the slot ramp (dark details stay darker)."""
    def make(root):
        angle = build(root)
        for o in root.children:
            for s in o.material_slots:
                s.material = mat("slot_dark" if s.material.name[4:] in ("dark", "string") else "slot")
        return angle
    return make


SLOT_PROPS = [
    ("slot_helmet", blank(lambda r: helm(r, "slot", "slot", face="visor"))),
    ("slot_chest", blank(lambda r: torso(r, "slot", "slot", kind="plate"))),
    ("slot_legs", blank(lambda r: legs(r, "slot", "slot", kind="plate"))),
    ("slot_boots", blank(lambda r: boots(r, "slot", "slot", kind="plate"))),
    ("slot_tool", blank(lambda r: sword(r, "slot", "slot", "slot"))),
    ("slot_accessory", blank(lambda r: brooch(r, "slot", "slot"))),
    ("slot_ring", blank(lambda r: ring(r, "slot", "slot", "slot"))),
    ("slot_charm", blank(lambda r: amulet(r, "slot", "slot", "slot", shape="medallion"))),
    ("slot_potion", blank(prop_potion)),
]


# --- Redraws of the flat placeholder icons from the crafting generator (Charlie's first pass):
# every metal's bar and plate set, every wood's bow / crossbow / spear / staff / arrows / bolts,
# the cooked meals and the late monster drops. Production brief (arjun988 prop-artist /
# hard-surface / pixel-art-style), same 32x32 pipeline as above:
#   - Metal sets reuse the plate helm / chestplate / leggings / boots / sword / ingots, the metal's
#     ramp on the body and a contrasting trim so neighbouring tiers read apart.
#   - Wood weapons are the wood's bark with one accent per wood (bow wraps, staff orb, spear
#     binding, crossbow nut), so a tier reads by colour at a glance.
#   - Arrows are a bundle of three, bolts a bundle of three shorter, thicker quarrels.
#   - Meals are seen from above at an angle: a bowl of broth with chunks, a latticed pie, a
#     crimped pasty or a roast on a platter.
PLACEHOLDER_RAMPS = {
    "starforged":   (["#3a2a1a", "#6e5434", "#a88a5a", "#d8c08a", "#f4e6bc", "#fffbe8"], True, False),
    "bark_starwood": (["#0e0c22", "#1c1a3c", "#2e2c5a", "#46447e", "#6664a4", "#9290cc"], False, False),
    "dragon":       (["#1a0806", "#341008", "#561a0c", "#7e2c12", "#a8461c", "#d47030"], True, False),
    "broth":        (["#1e0e06", "#36200e", "#523418", "#6e4c24", "#8c6634"], True, False),
}
RAMPS.update(PLACEHOLDER_RAMPS)
RAMP_RGB.update({k: grade([hexc(c) for c in v[0]]) for k, v in PLACEHOLDER_RAMPS.items()})


def spear(root, wood, head="metal", band="leather"):
    rod(root, "SM_Spear_Shaft", (0, -1.05), (0, 0.5), 0.055, wood, segs=8)
    slab(root, "SM_Spear_Head", [(0, 1.14), (0.18, 0.74), (0.1, 0.5), (-0.1, 0.5), (-0.18, 0.74)], head, 0.08)
    rod(root, "SM_Spear_Socket", (0, 0.36), (0, 0.52), 0.08, head, segs=8)
    rod(root, "SM_Spear_Band", (0, 0.2), (0, 0.36), 0.075, band, segs=8)
    ball(root, "SM_Spear_Butt", (0, -1.08), 0.075, head)
    return 45


def crossbow(root, wood, limb="iron", accent="gold"):
    slab(root, "SM_Xbow_Stock", [(-0.09, -0.7), (0.09, -0.7), (0.11, 0.62), (-0.11, 0.62)], wood, 0.22)
    slab(root, "SM_Xbow_Butt", [(-0.22, -1.05), (0.22, -1.05), (0.16, -0.62), (-0.16, -0.62)], wood, 0.28)
    prod = arc(0, 1.75, 1.5, 228, 312, 16) + arc(0, 1.75, 1.33, 312, 228, 14)
    slab(root, "SM_Xbow_Prod", prod, limb, 0.2)
    tips = [(1.5 * math.cos(math.radians(a)), 1.75 + 1.5 * math.sin(math.radians(a))) for a in (228, 312)]
    for i, tip in enumerate(tips):
        rod(root, f"SM_Xbow_String{i}", tip, (0, -0.22), 0.03, "string", y=-0.06, segs=6)
    rod(root, "SM_Xbow_Bolt", (0, -0.2), (0, 0.78), 0.04, limb, y=-0.12, segs=6)
    ball(root, "SM_Xbow_Nut", (0, 0.18), 0.1, accent, y=-0.14)
    slab(root, "SM_Xbow_Trigger", [(-0.05, -0.45), (0.05, -0.45), (0.04, -0.7), (-0.04, -0.7)], limb, 0.1,
         y=0.08)
    return 45


def arrows(root, wood, head="iron", fletch="cloth_cream", bolt=False):
    """A bundle of three arrows (or shorter, thicker crossbow bolts)."""
    top, tail, r = (0.6, -0.78, 0.055) if bolt else (0.76, -1.0, 0.04)
    for i, (x, dz) in enumerate([(-0.3, 0.06), (0.0, -0.06), (0.3, 0.02)]):
        y = -0.12 * i
        rod(root, f"SM_Arrow_Shaft{i}", (x, tail + dz), (x, top + dz), r, wood, y=y, segs=6)
        if bolt:
            tip = [(x - 0.1, top + dz), (x + 0.1, top + dz), (x + 0.07, top + 0.2 + dz), (x, top + 0.28 + dz),
                   (x - 0.07, top + 0.2 + dz)]
        else:
            tip = [(x - 0.12, top - 0.02 + dz), (x + 0.12, top - 0.02 + dz), (x, top + 0.34 + dz)]
        slab(root, f"SM_Arrow_Head{i}", tip, head, 0.08, y=y)
        vane = 0.11 if bolt else 0.15
        for side in (-1, 1):
            slab(root, f"SM_Arrow_Vane{i}{side}", [(x, tail + 0.05 + dz), (x + side * vane, tail + dz),
                                                  (x + side * vane, tail + 0.3 + dz), (x, tail + 0.38 + dz)],
                 fletch, 0.04, y=y, bevel=0.01)
    return 40


def bowl(root, broth, bits, dish="wood"):
    """A bowl seen from above at an angle, broth inside and (key, x, y, size) chunks in it."""
    cyl(root, "SM_Bowl", (0, 0, -0.65), (0, 0, 0.05), 0.5, dish, r1=0.95)
    torus(root, "SM_Bowl_Rim", (0, 0, 0.05), 0.92, 0.07, dish, axis="z")
    cyl(root, "SM_Bowl_Broth", (0, 0, 0.04), (0, 0, 0.08), 0.86, broth, segs=24)
    for i, (key, x, y, s) in enumerate(bits):
        blob(root, f"SM_Bowl_Bit{i}", (x, y, 0.1), s, key, (1, 1, 0.6))
    return (38, 0, 0)


def pie(root, crust="crisp", filling="berry", dish="iron", vents=None):
    cyl(root, "SM_Pie_Dish", (0, 0, -0.42), (0, 0, -0.12), 0.8, dish, r1=0.98)
    cyl(root, "SM_Pie_Fill", (0, 0, -0.12), (0, 0, 0.02), 0.88, filling, segs=24)
    torus(root, "SM_Pie_Rim", (0, 0, 0.02), 0.88, 0.1, crust, axis="z")
    for i, t in enumerate((-0.42, 0.0, 0.42)):
        cyl(root, f"SM_Pie_LatX{i}", (t, -0.8, 0.06), (t, 0.8, 0.06), 0.06, crust, segs=8)
        cyl(root, f"SM_Pie_LatY{i}", (-0.8, t, 0.08), (0.8, t, 0.08), 0.06, crust, segs=8)
    for i, (x, y) in enumerate(vents or []):
        blob(root, f"SM_Pie_Vent{i}", (x, y, 0.1), 0.13, "fire", (1, 1, 0.5))
    return (40, 0, 0)


def pasty(root, crust="crisp", fleck=None):
    half = arc(0, -0.4, 0.95, 0, 180, 16)
    slab(root, "SM_Pasty", half, crust, 0.55, bevel=0.14)
    for i, a in enumerate(range(12, 180, 21)):
        c = (0.98 * math.cos(math.radians(a)), -0.4 + 0.98 * math.sin(math.radians(a)))
        ball(root, f"SM_Pasty_Crimp{i}", c, 0.11, crust, squash=0.8)
    for i, (x, z) in enumerate([(-0.3, 0.05), (0.15, 0.2), (0.38, -0.12), (-0.05, -0.18)] if fleck else []):
        ball(root, f"SM_Pasty_Fleck{i}", (x, z), 0.07, fleck, y=-0.3)
    return (12, 0, -10)


def roast(root, meat="cooked", plate="silver", garnish="petal", glaze=None):
    cyl(root, "SM_Roast_Plate", (0, 0, -0.55), (0, 0, -0.42), 1.02, plate, segs=24)
    blob(root, "SM_Roast", (0, 0, -0.1), 0.62, meat, (1.25, 0.95, 0.75))
    cyl(root, "SM_Roast_Bone", (0.62, 0, 0.0), (1.0, 0, 0.18), 0.08, "bone", segs=8)
    ball(root, "SM_Roast_Knob", (1.02, 0.2), 0.12, "bone")
    if glaze:
        blob(root, "SM_Roast_Glaze", (-0.1, -0.1, 0.25), 0.3, glaze, (1.3, 0.9, 0.35))
    for i, a in enumerate(range(200, 340, 35)):
        x, y = 0.86 * math.cos(math.radians(a)), 0.86 * math.sin(math.radians(a))
        blob(root, f"SM_Roast_Garnish{i}", (x, y, -0.36), 0.13, garnish, (1, 1, 0.6))
    return (30, 0, 0)


def dragon_scale(root):
    shape = [(0, 1.0), (0.66, 0.55), (0.76, -0.15), (0.4, -0.7), (0, -1.0), (-0.4, -0.7), (-0.76, -0.15),
             (-0.66, 0.55)]
    slab(root, "SM_Scale", shape, "dragon", 0.24, bevel=0.08)
    rod(root, "SM_Scale_Ridge", (0, -0.82), (0, 0.84), 0.06, "gold", y=-0.12, segs=8)
    for i, side in enumerate((-1, 1)):
        rod(root, f"SM_Scale_Vein{i}", (0, 0.1), (side * 0.48, 0.5), 0.035, "gold", y=-0.12, segs=6)
        rod(root, f"SM_Scale_VeinLo{i}", (0, -0.35), (side * 0.5, -0.05), 0.035, "gold", y=-0.12, segs=6)
    return (8, 0, -14)


def starfall_core(root):
    rock(root, "SM_Core_Crust", (0, 0, 0), 0.72, "rockdark", (1.05, 0.9, 1.0), seed=11)
    for i, (dx, dz) in enumerate([(0, 1), (0.9, 0.35), (-0.85, 0.4), (0.5, -0.85), (-0.55, -0.8)]):
        crystal(root, f"SM_Core_Spike{i}", (dx * 0.45, 0, dz * 0.45), (dx, -0.25, dz), 0.75, 0.16, "starmetal")
    ball(root, "SM_Core_Heart", (0, 0.02), 0.34, "moon", y=-0.62)
    return 0


def void_essence(root):
    blob(root, "SM_Void_Orb", (0, 0, 0), 0.62, "voidstone", (1, 1, 1.08))
    torus(root, "SM_Void_Swirl", (0, 0, 0), 0.86, 0.06, "aether", axis="z")
    for i, (x, z, r) in enumerate([(0.72, 0.62, 0.1), (-0.78, -0.55, 0.08), (-0.5, 0.78, 0.06)]):
        ball(root, f"SM_Void_Mote{i}", (x, z), r, "starmetal", y=-0.2)
    return (24, 0, 0)


# metal -> (main ramp, trim ramp); the sword blade takes the main ramp.
PLACEHOLDER_METALS = {
    "stone": ("rock", "leather"), "copper": ("copper", "iron"), "tin": ("tin", "iron"),
    "bronze": ("bronze", "copper"), "steel": ("metal", "iron"), "silver": ("silver", "gold"),
    "gold": ("gold", "bronze"), "obsidian": ("obsidian", "silver"), "bloodstone": ("bloodstone", "gold"),
    "cobalt": ("cobalt", "silver"), "voidstone": ("voidstone", "silver"), "starmetal": ("starmetal", "silver"),
    "aetherite": ("aether", "silver"), "starforged": ("starforged", "gold"),
}
# wood -> (bark ramp, accent ramp)
PLACEHOLDER_WOODS = {
    "pine": ("bark_pine", "fire"), "oak": ("bark_oak", "gold"), "birch": ("bark_birch", "silver"),
    "willow": ("bark_willow", "mint"), "elm": ("bark_elm", "copper"), "ash": ("bark_ash", "hot"),
    "maple": ("bark_maple", "sap"), "yew": ("bark_yew", "emerald"), "cedar": ("bark_cedar", "bronze"),
    "blackthorn": ("bark_blackthorn", "bloodstone"), "ironwood": ("bark_ironwood", "iron"),
    "redwood": ("bark_redwood", "ruby"), "elderwood": ("bark_elderwood", "renewal"),
    "ghostwood": ("bark_ghostwood", "ghost"), "starwood": ("bark_starwood", "starmetal"),
}
_placeholders = {}
for m, (main, trim) in PLACEHOLDER_METALS.items():
    _placeholders.update({
        f"{m}_bar": (lambda k: lambda r: ingots(r, k))(main),
        f"{m}_helmet": (lambda a, b: lambda r: helm(r, a, b, face="visor"))(main, trim),
        f"{m}_chestplate": (lambda a, b: lambda r: torso(r, a, b, kind="plate"))(main, trim),
        f"{m}_leggings": (lambda a, b: lambda r: legs(r, a, b, kind="plate"))(main, trim),
        f"{m}_boots": (lambda a, b: lambda r: boots(r, a, b, kind="plate"))(main, trim),
        f"{m}_sword": (lambda a, b: lambda r: sword(r, a, b, "leather"))(main, trim),
    })
for w, (bark, accent) in PLACEHOLDER_WOODS.items():
    _placeholders.update({
        f"{w}_bow": (lambda b, a: lambda r: bow(r, b, "leather", a))(bark, accent),
        f"{w}_crossbow": (lambda b, a: lambda r: crossbow(r, b, "iron", a))(bark, accent),
        f"{w}_spear": (lambda b, a: lambda r: spear(r, b, "metal", a))(bark, accent),
        f"{w}_staff": (lambda b, a: lambda r: staff(r, b, a))(bark, accent),
        f"{w}_arrows": (lambda b, a: lambda r: arrows(r, b, "iron", a))(bark, accent),
        f"{w}_bolts": (lambda b: lambda r: arrows(r, b, "metal", "leather", bolt=True))(bark),
    })
_placeholders.update({
    "starforged_arrows": lambda r: arrows(r, "starforged", "starmetal", "gold"),
    "starforged_bolts": lambda r: arrows(r, "starforged", "starmetal", "gold", bolt=True),
    "wood_arrow": lambda r: arrows(r, "twig", "rock", "cloth_cream"),
    "wayfarers_stew": lambda r: bowl(r, "broth", [("carrot", -0.35, 0.1, 0.17), ("potato", 0.25, -0.2, 0.2),
                                                  ("meat_red", 0.3, 0.35, 0.18), ("cabbage", -0.2, -0.4, 0.14)]),
    "fishermans_chowder": lambda r: bowl(r, "cloth_cream", [("fish", -0.3, 0.2, 0.18), ("salmon", 0.3, -0.15, 0.18),
                                                            ("potato", 0.05, 0.42, 0.15), ("husk", -0.25, -0.38, 0.1)]),
    "harvest_medley": lambda r: bowl(r, "cabbage", [("carrot", -0.32, 0.15, 0.18), ("corn", 0.3, 0.2, 0.17),
                                                    ("potato", 0.05, -0.3, 0.2), ("pumpkin", -0.35, -0.35, 0.15)],
                                     dish="wicker"),
    "forgefire_pie": lambda r: pie(r, "crisp", "meat_red", "iron", vents=[(-0.21, -0.21), (0.21, 0.21)]),
    "miners_handpie": lambda r: pasty(r, "crisp", "coal"),
    "fletchers_pasty": lambda r: pasty(r, "cooked", "mint"),
    "moonpetal_roast": lambda r: roast(r, "cooked", "silver", "moon"),
    "starfall_banquet": lambda r: roast(r, "crisp", "gold", "starmetal", glaze="sap"),
    "ancient_dragon_scale": dragon_scale,
    "starfall_core": starfall_core,
    "stormglass_shard": lambda r: shard(r, "storm"),
    "void_essence": void_essence,
})
# Only items the game has (their icon file already exists), and never over a hand-made prop.
GEAR_PROPS.update({k: v for k, v in _placeholders.items()
                   if k not in GEAR_PROPS and os.path.exists(os.path.join(OUT, f"item_{k}.png"))})


def prop_farming(root):
    # A young sprout pushing out of a mound of dark soil: "growing" at a glance.
    mound = [(x, -0.95 + (z + 0.95) * 0.55) for x, z in arc(0, -0.95, 1.0, 0, 180, 16)]
    slab(root, "SM_Seed_Mound", mound, "soil", 0.7, bevel=0.06)
    for i, (x, z) in enumerate([(-0.5, -0.82), (0.42, -0.86), (0.05, -0.75)]):
        ball(root, f"SM_Seed_Clod{i}", (x, z), 0.09, "soil", y=-0.4, squash=0.6)
    rod(root, "SM_Seed_Stem", (0.0, -0.55), (0.04, 0.3), 0.055, "stem", y=-0.1, segs=8)
    leaf(root, "SM_Seed_LeafL", (0.03, 0.22), 152, 0.72, 0.3, "mint", y=-0.12, ridge=0.1)
    leaf(root, "SM_Seed_LeafR", (0.05, 0.26), 28, 0.72, 0.3, "mint", y=-0.12, ridge=0.1)
    leaf(root, "SM_Seed_Bud", (0.04, 0.28), 90, 0.38, 0.13, "mint", y=-0.16, ridge=0.06)
    return 0


SKILL_PROPS = [
    ("woodcutting", prop_axe), ("mining", prop_pickaxe), ("fishing", prop_fish),
    ("herbalism", prop_herbs), ("farming", prop_farming), ("smithing", prop_anvil), ("woodworking", prop_saw),
    ("cooking", prop_pot), ("alchemy", prop_potion), ("melee", prop_sword),
    ("ranged", prop_bow), ("magic", prop_staff), ("defence", prop_shield),
    ("hunting", prop_hunting), ("leatherworking", prop_leatherworking),
]

# Output file stem -> prop. Skill icons, then the Camp, Bank, Quests and Shop buttons in the skill list.
PROPS = [(f"skill_{s}", build) for s, build in SKILL_PROPS] + [
    ("nav_camp", prop_campfire), ("nav_town", prop_inn), ("nav_bank", prop_chest), ("nav_quests", prop_scroll), ("nav_shop", prop_purse),
] + ITEM_PROPS + [(f"item_{i}", build) for i, build in GEAR_PROPS.items()] + SLOT_PROPS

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
def ramp_pos(lum, n, emissive):
    """Position on a ramp as a float (whole steps), before dithering."""
    if emissive:
        lum = lum + 0.12  # glows a little brighter than lit surfaces
    # Front faces land on the middle of the ramp; only bevels facing the light reach the top,
    # and the shadow side drops to the cool darks. A steeper curve than a plain map gives the
    # strong light/dark contrast of the backdrops.
    t = np.clip((lum - 0.08) / 1.05, 0, 0.999) ** 1.2   # bodies in the mid tones; the top is for the rim
    return t * n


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
    step = np.zeros((ICON, ICON), dtype=np.int32)      # ramp step of each texel
    shine = np.zeros((ICON, ICON), dtype=np.float32)   # lighting-pass brightness of each texel
    noise = np.random.default_rng(sum(map(ord, skill))).random((ICON, ICON)) - 0.5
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
            n = len(RAMP_RGB[key])
            grit = GRIT_SHINY if RAMPS[key][1] else GRIT_ROUGH
            pos = ramp_pos(l, n, RAMPS[key][2]) + noise[ty, tx] * grit
            shine[ty, tx] = l
            step[ty, tx] = int(np.clip(pos, 0, n - 1))
            out[ty, tx, 3] = 1
            keymap[ty, tx] = key

    # Rim light: edges facing the light (top and left) catch it two steps brighter, edges on the
    # shadow side (bottom and right) fall one step darker, so each shape reads with a crisp,
    # lantern-lit edge instead of a flat fill.
    solid = out[..., 3] > 0
    for y, x in zip(*np.nonzero(solid)):
        n = len(RAMP_RGB[keymap[y, x]])
        up = y > 0 and solid[y - 1, x]
        left = x > 0 and solid[y, x - 1]
        down = y < ICON - 1 and solid[y + 1, x]
        right = x < ICON - 1 and solid[y, x + 1]
        s = step[y, x]
        if not up or not left:
            s += 2
        elif not down or not right:
            s -= 1
        # A texel just below or right of a different material sits in its shadow.
        elif keymap[y - 1, x] != keymap[y, x] or keymap[y, x - 1] != keymap[y, x]:
            s -= 1
        step[y, x] = int(np.clip(s, 0, n - 1))
    for y, x in zip(*np.nonzero(solid)):
        out[y, x, :3] = RAMP_RGB[keymap[y, x]][step[y, x]]
    # Glints: the brightest texel of each larger shiny part catches a warm near-white spark,
    # like the glass and metal in the backdrops.
    for key in set(keymap[solid]):
        if not RAMPS[key][1] or RAMPS[key][2]:
            continue
        ys, xs = np.nonzero(keymap == key)
        if len(ys) < 12:
            continue
        j = int(np.argmax(shine[ys, xs]))
        top = RAMP_RGB[key][-1]
        out[ys[j], xs[j], :3] = [g * 0.6 + t * 0.4 for g, t in zip(GLINT, top)]

    # Glowing parts are lit from inside, not by the sun: fire runs pale at the base to orange
    # tips, the orb and the glowing flowers from a bright core to a deep rim.
    for key in ("fire", "orb", "moon", "starbloom", "heal_glow"):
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
                colour = [o * 0.6 + d * 0.4 for o, d in zip(OUTLINE, dark)]
                break
        out[y, x, :3] = colour
        out[y, x, 3] = 1

    path = os.path.join(SLOT_OUT if skill.startswith("slot_") and not PREVIEW else OUT, f"{skill}.png")
    os.makedirs(os.path.dirname(path), exist_ok=True)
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
    by_stem = dict(PROPS)    # an output name (item_iron_ore) or a prop function name
    PROPS = [(name, by_stem[name] if name in by_stem else globals()[name]) for name in PREVIEW]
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
