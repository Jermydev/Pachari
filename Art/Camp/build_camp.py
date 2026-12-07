"""Builds and renders the Pachari camp scene (campfire + 4 log seats) as dark, gritty pixel art.

Run inside Blender 5.3 (via the Blender MCP):
    __file__ = r"<repo>/Art/Camp/build_camp.py"; exec(compile(open(__file__).read(), __file__, "exec"))
Outputs (into PachariGame/Assets/Pachari/Art/Camp/):
  camp_bg.png      480x270 pixel backdrop (x4 = 1920x1080) lit by the moon only (fire light off),
                   transparent outside the clearing
  camp_light_center/left/right.png  the same backdrop with the fire light on, the light sitting
                   centred / leaning left / leaning right. Unity cross-fades these over camp_bg in
                   time with the flame so the firelight flickers and sways across the ground.
  camp_fire_front(_lit).png  only what is in front of the animated flame (near stones, near
                   embers, front of the firewood), moonlit / firelit. Drawn over the flame.
  camp_figure.png  96x96 grayscale hooded figure (front), tinted per player in Unity
  camp_figure_back.png  same figure from behind, for the front-row seats
  camp_layout.json normalized (0-1, top-left origin) seat + fire positions in the backdrop

Art direction (arjun988 blender-skills): blender-director -> genre-card-party-idle (UI stage, low
distraction) + pixel-art-style (fixed texel size, nearest filter, limited palette, locked ortho) +
retro-16bit-style (ordered dither) + dark-gritty-mood (low key, cold scene, sparse warm light,
wear). Flames, glow and sparks are animated in Unity with the same palette.
"""
import bpy, json, math, os, random
import numpy as np
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(REPO, "PachariGame", "Assets", "Pachari", "Art", "Camp")
os.makedirs(OUT, exist_ok=True)
RES = (480, 270)       # texel resolution of the backdrop; Unity scales it by whole pixels
FIG_RES = 96           # same texel density as the backdrop (6.4 m / 480 px)
random.seed(7)


def hexrgb(h):
    return tuple(int(h[i:i + 2], 16) / 255 for i in (1, 3, 5))


# Dark/gritty palette: cold near-blacks, slate, dark earth, mud/wood browns, sparse fire.
# No greens: warm firelight over green ground quantized to an olive cast. Fire colours are
# kept in sync with PixelFire in Unity.
PALETTE = [
    "#0b0c12", "#14161f", "#1e212d", "#2c3040", "#414659", "#636a80",
    "#1a1714", "#2a231c", "#3a3026",
    "#21160f", "#36241a", "#523627", "#74503a", "#4a2418", "#7a3a1e", "#9c5a32",
    "#6e2416", "#b3561f", "#e0923a", "#f5cf78",
]
PALETTE_RGB = np.array([hexrgb(h) for h in PALETTE])

# --------------------------------------------------------------------------- reset
bpy.ops.wm.read_homefile(use_empty=True, use_factory_startup=True)
scene = bpy.context.scene
scene.name = "Camp"


def collection(name):
    col = bpy.data.collections.new(name)
    scene.collection.children.link(col)
    return col


COL_ENV = collection("COL_Environment")
COL_PROPS = collection("COL_Props")
COL_SEATS = collection("COL_Seats")
COL_FIG = collection("COL_Figure")
COL_LIGHTS = collection("COL_Lights")
COL_CAMS = collection("COL_Cameras")


def link(obj, col):
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    col.objects.link(obj)
    return obj


def active():
    return bpy.context.view_layer.objects.active


# --------------------------------------------------------------------------- materials
def node_mat(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    return m, m.node_tree, m.node_tree.nodes["Principled BSDF"]


def stepped_ramp(N, stops):
    """Constant-interpolation ramp: hard colour bands, the pixel-art way."""
    r = N.new("ShaderNodeValToRGB")
    r.color_ramp.interpolation = "CONSTANT"
    el = r.color_ramp.elements
    el[0].position, el[0].color = stops[0][0], (*stops[0][1], 1)
    el[1].position, el[1].color = stops[1][0], (*stops[1][1], 1)
    for pos, col in stops[2:]:
        e = el.new(pos)
        e.color = (*col, 1)
    return r


def mat_flat(name, color, rough=0.9, emission=None, strength=0.0):
    m, nt, bsdf = node_mat(name)
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = rough
    if emission:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1)
        bsdf.inputs["Emission Strength"].default_value = strength
    return m


def mat_noise(name, stops, scale=6.0, detail=4.0, bump=0.3, stretch=(1, 1, 1), coords="Object"):
    """Noise-driven stepped colour bands with a light bump: worn, gritty surfaces."""
    m, nt, bsdf = node_mat(name)
    N, L = nt.nodes, nt.links
    tc = N.new("ShaderNodeTexCoord")
    mp = N.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = stretch
    nz = N.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = scale
    nz.inputs["Detail"].default_value = detail
    ramp = stepped_ramp(N, stops)
    bp = N.new("ShaderNodeBump")
    bp.inputs["Strength"].default_value = bump
    L.new(tc.outputs[coords], mp.inputs["Vector"])
    L.new(mp.outputs["Vector"], nz.inputs["Vector"])
    L.new(nz.outputs["Fac"], ramp.inputs["Fac"])
    L.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    L.new(nz.outputs["Fac"], bp.inputs["Height"])
    L.new(bp.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 0.95
    return m


P = {h: hexrgb(h) for h in PALETTE}
MAT_BARK = mat_noise("MAT_Wood_Bark_Worn",
                     [(0.0, P["#21160f"]), (0.46, P["#36241a"]), (0.58, P["#523627"])],
                     scale=7, bump=0.6, stretch=(0.3, 0.3, 3.5))


def mat_endgrain():
    m, nt, bsdf = node_mat("MAT_Wood_EndGrain_Rings")
    N, L = nt.nodes, nt.links
    tc = N.new("ShaderNodeTexCoord")
    wave = N.new("ShaderNodeTexWave")
    wave.wave_type = "RINGS"
    wave.rings_direction = "Z"
    wave.inputs["Scale"].default_value = 3.0
    wave.inputs["Distortion"].default_value = 2.0
    ramp = stepped_ramp(N, [(0.0, P["#523627"]), (0.55, P["#74503a"])])
    L.new(tc.outputs["Object"], wave.inputs["Vector"])
    L.new(wave.outputs["Fac"], ramp.inputs["Fac"])
    L.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.9
    return m


MAT_ENDGRAIN = mat_endgrain()
MAT_CHAR = mat_noise("MAT_Wood_Charred",
                     [(0.0, P["#0b0c12"]), (0.5, P["#14161f"]), (0.62, P["#21160f"])], scale=12, bump=0.5)
MAT_STONE = mat_noise("MAT_Stone_Ring_Sooty",
                      [(0.0, P["#14161f"]), (0.42, P["#2c3040"]), (0.6, P["#414659"])], scale=5, bump=0.5)


def mat_embers():
    """Coal bed: dark soot with hot cracks (emission driven by noise)."""
    m, nt, bsdf = node_mat("MAT_Emissive_Embers")
    N, L = nt.nodes, nt.links
    tc = N.new("ShaderNodeTexCoord")
    nz = N.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 9
    ramp = stepped_ramp(N, [(0.0, (0, 0, 0)), (0.55, (0.25, 0.25, 0.25)), (0.64, (1, 1, 1))])
    L.new(tc.outputs["Object"], nz.inputs["Vector"])
    L.new(nz.outputs["Fac"], ramp.inputs["Fac"])
    bsdf.inputs["Base Color"].default_value = (*P["#0b0c12"], 1)
    bsdf.inputs["Emission Color"].default_value = (*P["#b3561f"], 1)
    L.new(ramp.outputs["Color"], bsdf.inputs["Emission Strength"])
    return m


MAT_EMBER = mat_embers()
MAT_FIG = mat_flat("MAT_Figure_White", (0.85, 0.85, 0.85), rough=0.95)


def mat_ground():
    """Trampled mud in the middle, dark moss outward; the alpha fades out (dithered later)."""
    m, nt, bsdf = node_mat("MAT_Ground_MudClearing")
    N, L = nt.nodes, nt.links
    tc = N.new("ShaderNodeTexCoord")
    mp = N.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (1 / 4.4, 1 / 2.9, 1)  # ellipse matching the stage
    grad = N.new("ShaderNodeTexGradient")
    grad.gradient_type = "SPHERICAL"
    # noise warps the band edges so the clearing border is ragged, not a perfect ellipse
    nz = N.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 2.5
    nz.inputs["Detail"].default_value = 6
    warp = N.new("ShaderNodeMath")
    warp.operation = "MULTIPLY_ADD"
    warp.inputs[1].default_value = 0.22
    add = N.new("ShaderNodeMath")
    add.operation = "ADD"
    add.inputs[1].default_value = -0.11
    ramp = stepped_ramp(N, [
        (0.0, P["#14161f"]), (0.22, P["#1a1714"]), (0.36, P["#21160f"]),
        (0.52, P["#36241a"]),
    ])
    a_ramp = N.new("ShaderNodeValToRGB")
    ae = a_ramp.color_ramp.elements
    ae[0].position, ae[0].color = 0.02, (0, 0, 0, 1)
    ae[1].position, ae[1].color = 0.30, (1, 1, 1, 1)
    L.new(tc.outputs["Object"], mp.inputs["Vector"])
    L.new(mp.outputs["Vector"], grad.inputs["Vector"])
    L.new(tc.outputs["Object"], nz.inputs["Vector"])
    L.new(nz.outputs["Fac"], warp.inputs[0])
    L.new(grad.outputs["Fac"], warp.inputs[2])
    L.new(warp.outputs[0], add.inputs[0])
    L.new(add.outputs[0], ramp.inputs["Fac"])
    L.new(add.outputs[0], a_ramp.inputs["Fac"])
    L.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    L.new(a_ramp.outputs["Color"], bsdf.inputs["Alpha"])
    bsdf.inputs["Roughness"].default_value = 1.0
    m.surface_render_method = "BLENDED"
    return m


MAT_GROUND = mat_ground()

# --------------------------------------------------------------------------- geometry helpers
def shade(obj, smooth=True):
    for p in obj.data.polygons:
        p.use_smooth = smooth
    return obj


def bevel(obj, width=0.03, segments=2):
    mod = obj.modifiers.new("Bevel", "BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"


def log_mesh(name, radius, length, col, end_mat, side_mat, verts=12, wobble=0.015):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=length)
    obj = active()
    obj.name = obj.data.name = name
    obj.data.materials.append(side_mat)
    obj.data.materials.append(end_mat)
    for p in obj.data.polygons:  # caps -> end grain
        if abs(p.normal.z) > 0.9:
            p.material_index = 1
    for v in obj.data.vertices:  # hand-hewn wobble, not machined
        v.co.x += random.uniform(-wobble, wobble)
        v.co.y += random.uniform(-wobble, wobble)
    bevel(obj, 0.025, 2)
    shade(obj)
    return link(obj, col)


# --------------------------------------------------------------------------- ground
bpy.ops.mesh.primitive_plane_add(size=1)
ground = active()
ground.name = ground.data.name = "SM_Env_Ground_Clearing"
for v in ground.data.vertices:
    v.co.x *= 10
    v.co.y *= 7
ground.data.materials.append(MAT_GROUND)
link(ground, COL_ENV)

# a few scattered pebbles and a stray branch: clutter as story (dark-gritty)
for i in range(14):
    a, r = random.uniform(0, math.tau), random.uniform(1.0, 3.2)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1)
    s = active()
    s.name = s.data.name = f"SM_Prop_Pebble_{i:02d}"
    k = random.uniform(0.04, 0.08)
    s.scale = (k * 1.3, k, k * 0.6)
    s.location = (math.cos(a) * r * 1.3, math.sin(a) * r * 0.9, 0.02)
    s.data.materials.append(MAT_STONE)
    link(s, COL_ENV)
stick = log_mesh("SM_Prop_StrayBranch", 0.03, 0.9, COL_ENV, MAT_ENDGRAIN, MAT_BARK, verts=6)
stick.rotation_euler = (0, math.radians(90), math.radians(20))
stick.location = (0.9, -2.2, 0.03)

# --------------------------------------------------------------------------- fire ring
RING_R = 0.62
STONES = 11
for i in range(STONES):
    a = i / STONES * math.tau + random.uniform(-0.08, 0.08)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1)
    s = active()
    s.name = s.data.name = f"SM_Prop_FireStone_{i:02d}"
    s.scale = (random.uniform(0.17, 0.22), random.uniform(0.13, 0.17), random.uniform(0.10, 0.15))
    s.rotation_euler = (0, 0, a + random.uniform(-0.3, 0.3))
    s.location = (math.cos(a) * RING_R, math.sin(a) * RING_R, 0.06)
    s.data.materials.append(MAT_STONE)
    link(s, COL_PROPS)

bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=0.36, depth=0.05, location=(0, 0, 0.02))
emb = active()
emb.name = emb.data.name = "SM_Prop_EmberBed"
emb.data.materials.append(MAT_EMBER)
link(emb, COL_PROPS)

for i in range(5):  # charred firewood teepee
    a = i / 5 * math.tau + 0.3
    w = log_mesh(f"SM_Prop_Firewood_{i:02d}", 0.055, 0.75, COL_PROPS, MAT_CHAR, MAT_CHAR, verts=7)
    elev = math.radians(60)
    base = Vector((math.cos(a) * 0.34, math.sin(a) * 0.34, 0.02))
    up = Vector((-math.cos(a) * math.cos(elev), -math.sin(a) * math.cos(elev), math.sin(elev)))
    w.location = base + up * 0.375
    w.rotation_euler = up.to_track_quat("Z", "Y").to_euler()

# --------------------------------------------------------------------------- seat logs
SEAT_RX, SEAT_RY = 2.05, 1.55
SEAT_ANGLES = {0: 135, 1: 45, 2: 225, 3: 315}  # 0/1 back row, 2/3 front row
LOG_R, LOG_LEN = 0.21, 1.25
seats = {}
for idx, deg in SEAT_ANGLES.items():
    a = math.radians(deg)
    pos = Vector((math.cos(a) * SEAT_RX, math.sin(a) * SEAT_RY, LOG_R * 0.85))
    tangent = Vector((-math.sin(a) * SEAT_RX, math.cos(a) * SEAT_RY, 0)).normalized()
    log = log_mesh(f"SM_Prop_SeatLog_{idx}", LOG_R, LOG_LEN, COL_SEATS, MAT_ENDGRAIN, MAT_BARK, wobble=0.02)
    log.rotation_euler = (0, math.radians(90), math.atan2(tangent.y, tangent.x) + random.uniform(-0.08, 0.08))
    log.location = pos
    seats[idx] = pos + Vector((0, 0, LOG_R * 0.95))  # top of the log, where a figure sits

# --------------------------------------------------------------------------- hooded figure
def build_figure():
    parts = []
    bpy.ops.mesh.primitive_cone_add(vertices=24, radius1=0.34, radius2=0.13, depth=0.62, location=(0, 0, 0.31))
    parts.append(active())  # cloak
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=0.2, location=(0, 0, 0.74))
    hood = active()
    hood.scale = (1.0, 1.0, 1.12)
    parts.append(hood)
    bpy.ops.mesh.primitive_cone_add(vertices=16, radius1=0.12, radius2=0.0, depth=0.2,
                                    location=(0, 0.04, 0.95))
    parts.append(active())  # hood peak
    names = ["Cloak", "Hood", "HoodPeak"]
    for o, n in zip(parts, names):
        o.name = o.data.name = f"SM_Char_SeatFigure_{n}"
        o.data.materials.append(MAT_FIG)
        shade(o)
        link(o, COL_FIG)
    # the face opening: a dark disc facing the camera
    bpy.ops.mesh.primitive_circle_add(vertices=16, radius=0.11, fill_type="NGON",
                                      location=(0, -0.205, 0.71), rotation=(math.radians(80), 0, 0))
    face = active()
    face.scale = (0.85, 1.15, 1)
    face.location.y -= 0.02
    face.name = face.data.name = "SM_Char_SeatFigure_FaceShadow"
    face.data.materials.append(mat_flat("MAT_Figure_Shadow", (0.02, 0.02, 0.02), rough=1))
    link(face, COL_FIG)
    return parts[0]


build_figure()

# --------------------------------------------------------------------------- lights
def light(name, kind, energy, color, loc, rot=(0, 0, 0), size=0.25):
    data = bpy.data.lights.new(name, kind)
    data.energy = energy
    data.color = color
    if kind == "POINT":
        data.shadow_soft_size = size
    obj = bpy.data.objects.new(name, data)
    obj.location = loc
    obj.rotation_euler = rot
    COL_LIGHTS.objects.link(obj)
    return obj


# low key: one warm motivated source in a cold scene
LGT_FIRE = light("LGT_Key_Fire", "POINT", 140, (1.0, 0.5, 0.2), (0, 0, 0.7), size=0.3)
LGT_MOON = light("LGT_Fill_Moon", "SUN", 0.9, (0.5, 0.6, 1.0), (0, 0, 6),
                 rot=(math.radians(55), 0, math.radians(205)))
LGT_RIM = light("LGT_Rim_Back", "SUN", 0.5, (0.6, 0.68, 1.0), (0, 0, 6), rot=(math.radians(75), 0, 0))

world = bpy.data.worlds.new("WLD_Night")
world.use_nodes = True
bg = world.node_tree.nodes["Background"]
bg.inputs["Color"].default_value = (0.01, 0.012, 0.02, 1)
scene.world = world

# --------------------------------------------------------------------------- camera (locked ortho)
cam_data = bpy.data.cameras.new("CAM_Camp_Main")
cam_data.type = "ORTHO"
cam_data.ortho_scale = 6.4
cam_data.clip_end = 100
cam = bpy.data.objects.new("CAM_Camp_Main", cam_data)
COL_CAMS.objects.link(cam)
PITCH = math.radians(35)
DIST = 20
cam.location = (0, -math.cos(PITCH) * DIST, math.sin(PITCH) * DIST + 0.35)
cam.rotation_euler = (math.radians(90) - PITCH, 0, 0)
scene.camera = cam

# --------------------------------------------------------------------------- render settings
for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
    try:
        scene.render.engine = engine
        break
    except TypeError:
        pass
scene.render.resolution_percentage = 100
scene.render.film_transparent = True
scene.render.filter_size = 0.0          # no AA blur: crisp texels
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.view_settings.view_transform = "AgX"
scene.view_settings.look = "None"
scene.eevee.taa_render_samples = 32

# --------------------------------------------------------------------------- pixel post-process
BAYER4 = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0 - 0.5


def quantize(path, palette=PALETTE_RGB, dither=0.03, alpha_cut=0.5, outline=None):
    """Snap every pixel to the palette with an ordered (Bayer) dither; alpha becomes 0/1,
    dithered through the fade so the clearing edge breaks up into pixels."""
    img = bpy.data.images.load(path, check_existing=False)
    img.colorspace_settings.name = "Non-Color"  # raw sRGB bytes, no conversion
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    rgb, a = px[..., :3], px[..., 3]
    ys, xs = np.mgrid[0:h, 0:w]
    bayer = BAYER4[ys % 4, xs % 4]
    # images load as linear floats; compare in display (sRGB-ish) space
    disp = np.clip(rgb, 0, 1) + bayer[..., None] * dither
    d = ((disp[..., None, :] - palette[None, None, :, :]) ** 2).sum(-1)
    snapped = palette[d.argmin(-1)]
    alpha = ((a + bayer * 0.5) > alpha_cut).astype(np.float32)
    if outline is not None:  # 1px dark outline around opaque shapes (sprites only)
        o = alpha.copy()
        edge = np.zeros_like(alpha, dtype=bool)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            edge |= np.roll(np.roll(o, dy, 0), dx, 1) > 0
        edge &= o == 0
        snapped[edge] = outline
        alpha[edge] = 1
    out = np.dstack([snapped, alpha]).astype(np.float32)
    img.pixels[:] = out.ravel()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def set_visible(col, visible):
    col.hide_render = not visible
    col.hide_viewport = not visible


def render(path, size):
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


# backdrop -------------------------------------------------------------------
set_visible(COL_FIG, False)

# Base: moonlight only. The ember bed still glows (it is emissive), the fire light is off.
LGT_FIRE.hide_render = True
bg_path = os.path.join(OUT, "camp_bg.png")
render(bg_path, RES)
quantize(bg_path)
LGT_FIRE.hide_render = False

# Fire light layers: where the light sits as the flame sways. Same palette + same Bayer grid as
# the base, so cross-fading them in Unity only changes the lit areas.
FIRE_LIGHT_POSES = {
    "center": ((0.0, 0.0, 0.75), 150),
    "left": ((-0.32, 0.04, 0.70), 135),
    "right": ((0.32, -0.04, 0.80), 160),
}
for name, (loc, energy) in FIRE_LIGHT_POSES.items():
    LGT_FIRE.location = loc
    LGT_FIRE.data.energy = energy
    path = os.path.join(OUT, f"camp_light_{name}.png")
    render(path, RES)
    quantize(path)
LGT_FIRE.location, LGT_FIRE.data.energy = FIRE_LIGHT_POSES["center"]


def to_ui(p):
    v = world_to_camera_view(scene, cam, p)
    return [round(v.x, 4), round(1 - v.y, 4)]


layout = {
    "image": list(RES),
    "fire": to_ui(Vector((0, 0, 0.05))),
    "fireTop": to_ui(Vector((0, 0, 1.0))),
    # figure height (1.05 m) as a fraction of the image height
    "figureHeight": round(1.05 * math.cos(PITCH) / (cam_data.ortho_scale * RES[1] / RES[0]), 4),
    "seats": [{"index": i, "pos": to_ui(seats[i]), "front": i >= 2} for i in sorted(seats)],
}

# flame occluders --------------------------------------------------------------------------------
# Unity draws the animated flame as a flat sprite. To make it burn *inside* the fire pit, a
# holdout card is placed exactly where that sprite sits, facing the camera through the fire's
# centre. Rendering with it cuts away everything behind the flame, leaving only what is in front
# of it: the near ring stones, the near half of the ember bed, and the front of the firewood
# teepee. Unity draws these over the flame. Must match PixelFire's texture size and placement.
FIRE_TEX = (52, 116)      # PixelFire default width/height in texels
FIRE_BASE_DROP = 2        # CampView puts the flame's bottom row this many texels below "fire"
texel = cam_data.ortho_scale / RES[0]
view_n = Vector((0, -math.cos(PITCH), math.sin(PITCH)))   # towards the camera
view_u = Vector((0, math.sin(PITCH), math.cos(PITCH)))    # screen up
view_r = Vector((1, 0, 0))
base = Vector((0, 0, 0.05)) - view_u * (FIRE_BASE_DROP * texel)
cw, ch = FIRE_TEX[0] * texel, FIRE_TEX[1] * texel
card_mesh = bpy.data.meshes.new("SM_Holdout_FlameCard")
card_mesh.from_pydata([base - view_r * cw / 2, base + view_r * cw / 2,
                       base + view_r * cw / 2 + view_u * ch, base - view_r * cw / 2 + view_u * ch],
                      [], [(0, 1, 2, 3)])
card = bpy.data.objects.new("SM_Holdout_FlameCard", card_mesh)
COL_PROPS.objects.link(card)
card.is_holdout = True
card.visible_shadow = False  # must not block the fire light
card.visible_diffuse = card.visible_glossy = False


def card_rect():
    """Pixel rectangle (x0, y0, x1, y1), top-left origin, that the card covers."""
    pts = [world_to_camera_view(scene, cam, base + view_r * sx * cw / 2 + view_u * sy * ch)
           for sx in (-1, 1) for sy in (0, 1)]
    xs = [p.x * RES[0] for p in pts]
    ys = [(1 - p.y) * RES[1] for p in pts]
    # Inset by a texel: edge pixels only partly covered by the card would show the backdrop.
    return (math.ceil(min(xs)) + 1, math.ceil(min(ys)) + 1, math.floor(max(xs)) - 1, math.floor(max(ys)) - 1)


def keep_only_rect(path, rect, fade_rows=None):
    img = bpy.data.images.load(path, check_existing=False)
    img.colorspace_settings.name = "Non-Color"
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    x0, y0, x1, y1 = rect
    mask = np.zeros((h, w), dtype=bool)
    mask[h - y1:h - y0, x0:x1] = True  # image rows are bottom-up
    px[~mask, 3] = 0
    if fade_rows is not None:
        # Dithered fade going up the sticks: fully in front at the base, gone by the top, so
        # the flames gradually lick over the wood (no seam, and the sticks stay subtle).
        solid, clear = fade_rows  # top-down rows: below "solid" opaque, above "clear" gone
        rows_td = np.arange(h)[::-1][:, None]  # top-down row index of each bottom-up row
        keep = np.clip((rows_td - clear) / max(1, solid - clear), 0, 1)
        ys, xs = np.mgrid[0:h, 0:w]
        bayer = (BAYER4[(h - 1 - ys) % 4, xs % 4] + 0.5)
        px[..., 3] *= (keep > bayer).astype(np.float32)
    img.pixels[:] = px.ravel()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


bpy.context.view_layer.update()
rect = card_rect()


def row_of(z):
    return (1 - world_to_camera_view(scene, cam, Vector((0, 0, z))).y) * RES[1]


FADE_ROWS = (row_of(0.12), row_of(0.5))  # sticks solid below 0.12 m, faded out by 0.5 m
# Per-log depth: the firewood leaning towards the camera stays in front of the flame for its
# whole length; the logs on the far side are hidden here, so the flame covers them (it burns in
# front of them). No height cut, so no seam where a log passes from in front to behind.
back_wood = [o for o in COL_PROPS.objects if o.name.startswith("SM_Prop_Firewood_") and o.location.y >= 0]
for o in back_wood:
    o.hide_render = True
for suffix, fire_on in (("", False), ("_lit", True)):
    LGT_FIRE.hide_render = not fire_on
    path = os.path.join(OUT, f"camp_fire_front{suffix}.png")
    render(path, RES)
    quantize(path)
    keep_only_rect(path, rect, FADE_ROWS)
LGT_FIRE.hide_render = False
card.hide_render = True  # only used for the occluder renders
for o in back_wood:
    o.hide_render = False
layout["fireFront"] = list(rect)

# figure sprite: alone, evenly lit, grayscale palette so Unity can tint it -------------------
for col in (COL_ENV, COL_PROPS, COL_SEATS):
    set_visible(col, False)
set_visible(COL_FIG, True)
LGT_FIRE.hide_render = True
LGT_MOON.data.energy, LGT_MOON.data.color = 4.5, (1, 1, 1)
LGT_RIM.data.energy, LGT_RIM.data.color = 1.2, (1, 1, 1)
bg.inputs["Color"].default_value = (0.08, 0.08, 0.08, 1)
cam_data.ortho_scale = FIG_RES * 6.4 / RES[0]
cam.location = (0, -math.cos(PITCH) * DIST, math.sin(PITCH) * DIST + 0.40)
fig_path = os.path.join(OUT, "camp_figure.png")
scene.render.resolution_x = scene.render.resolution_y = FIG_RES
render(fig_path, (FIG_RES, FIG_RES))
bpy.context.view_layer.update()
layout["figure"] = {"size": FIG_RES, "anchor": to_ui(Vector((0, 0, 0)))}  # where the feet are
GRAYS = np.array([[g, g, g] for g in (0.22, 0.42, 0.62, 0.82, 1.0)])
quantize(fig_path, palette=GRAYS, dither=0.04, outline=np.array([0.04, 0.04, 0.06]))

# back view (front-row seats face the fire, away from the camera): turn the figure around
for o in COL_FIG.objects:
    o.location.x, o.location.y = -o.location.x, -o.location.y
    o.rotation_euler.z += math.pi
back_path = os.path.join(OUT, "camp_figure_back.png")
render(back_path, (FIG_RES, FIG_RES))
quantize(back_path, palette=GRAYS, dither=0.04, outline=np.array([0.04, 0.04, 0.06]))
for o in COL_FIG.objects:
    o.location.x, o.location.y = -o.location.x, -o.location.y
    o.rotation_euler.z -= math.pi

# restore the backdrop setup for the saved .blend
cam_data.ortho_scale = 6.4
cam.location = (0, -math.cos(PITCH) * DIST, math.sin(PITCH) * DIST + 0.35)
for col in (COL_ENV, COL_PROPS, COL_SEATS):
    set_visible(col, True)
set_visible(COL_FIG, False)
LGT_FIRE.hide_render = False
LGT_MOON.data.energy, LGT_MOON.data.color = 0.9, (0.5, 0.6, 1.0)
LGT_RIM.data.energy, LGT_RIM.data.color = 0.5, (0.6, 0.68, 1.0)
bg.inputs["Color"].default_value = (0.01, 0.012, 0.02, 1)
scene.render.resolution_x, scene.render.resolution_y = RES

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(REPO, "Art", "Camp", "camp.blend"))
with open(os.path.join(OUT, "camp_layout.json"), "w") as f:
    json.dump(layout, f, indent=2)
result = {"layout": layout}
