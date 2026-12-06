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
Writes My project/Assets/Pachari/Art/Icons/skill_<id>.png, nav_camp.png, nav_bank.png,
item_<item id>.png (ores, logs, fish and herbs) and Art/Icons/icons.blend.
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


def make_fish(fish_id):
    s = FISH[fish_id]

    def prop(root):
        x0, x1 = s["x"]
        back = s["back"]
        outline, prof = fish_outline(x0, x1, s["top"], s["bot"], s["peak"])
        slab(root, "SM_Fish_Body", outline, back, 0.3, bevel=0.08)
        # Pale belly over the lower half, inset so the bevelled edge stays the back colour.
        if back != "minnow":
            line = [(x, -0.18 * s["bot"] * p) for x, p in prof[1:-2]]
            under = [(x, -0.9 * s["bot"] * p) for x, p in reversed(prof[1:-2])]
            slab(root, "SM_Fish_Belly", line + under, "belly", 0.02, y=-0.155, bevel=0)
        h0 = 0.15 * s["top"]
        ln, th, notch = s["tail"]
        slab(root, "SM_Fish_Tail", [(x0 + 0.08, h0), (x0 - ln, th), (x0 - ln + notch, 0), (x0 - ln, -th),
                                    (x0 + 0.08, -h0)], back, 0.1)
        slab(root, "SM_Fish_Dorsal", s["dorsal"], back, 0.08, bevel=0.02)
        px = x1 - 0.48
        slab(root, "SM_Fish_Pectoral", [(px, -0.04), (px - 0.28, -0.16), (px - 0.2, -0.02)],
             "finyellow" if s.get("finlets") else back, 0.04, y=-0.17, bevel=0)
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
                         "finyellow", 0.05, bevel=0)
            slab(root, "SM_Fish_Dorsal2", [(-0.3, 0.26), (-0.12, 0.3), (-0.32, 0.42)], "finyellow", 0.05, bevel=0)
        if s.get("bill"):
            rod(root, "SM_Fish_Bill", (x1 - 0.1, 0.04), (x1 + 0.7, 0.07), 0.045, back)
        if s.get("whiskers"):
            for i, (ex, ez) in enumerate([(x1 + 0.4, -0.3), (x1 + 0.42, 0.02), (x1 + 0.3, -0.42)]):
                rod(root, f"SM_Fish_Whisker{i}", (x1 - 0.05, -0.04), (ex, ez), 0.025, "dark", y=-0.17)
        if s.get("lure"):
            # A glowing lure on a stalk from the head, for the deep-water fish.
            rod(root, "SM_Fish_LureStalk", (x1 - 0.25, 0.28), (x1 + 0.12, 0.66), 0.03, back, y=-0.05)
            ball(root, "SM_Fish_Lure", (x1 + 0.15, 0.68), 0.1, s["spot_key"], y=-0.08)
        ball(root, "SM_Fish_Eye", (s["eye"], 0.06), 0.065, "dark", y=-0.16)
        return 30   # steeper than the skill fish, so the item fills its slot
    prop.__name__ = f"prop_{fish_id}"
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
]

# Output file stem -> prop. Skill icons, then the Camp and Bank buttons in the skill list.
PROPS = [(f"skill_{s}", build) for s, build in SKILL_PROPS] + [
    ("nav_camp", prop_campfire), ("nav_bank", prop_chest),
] + ITEM_PROPS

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
    for key in ("fire", "orb", "moon", "starbloom"):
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
