"""Builds and renders the Pachari town: an abandoned, ruined village in a dark, eerie forest.

Run inside Blender 5.3 (via the Blender MCP):
    __file__ = r"<repo>/Art/Town/build_town.py"; exec(compile(open(__file__).read(), __file__, "exec"))
It takes about 30 seconds. Set TOWN_PREVIEW = r"<some folder>/town_preview.png" before exec to
render into that folder instead (the town at its start levels, at all 3 and all 5, a sheet of every
building at every level, and the plan map); add TOWN_SHEET = ["inn", ...] for just those buildings'
level sheet, the quick way to work on one. The game's files and the .blend are left alone.

The game draws the town in layers, so each building can be at its own level:
  PachariGame/Assets/Pachari/Art/Town/town_bg.png   480x270 backdrop: ground, forest and scenery,
        no buildings (x4 = 1920x1080), seen from high above at an angle
  .../Art/Town/Buildings/town_<id>_<level>.png      each building at each level (0-5), cut from a
        render of the town with only that building in it: the building, its shadow and lamplight
  .../Art/Town/Buildings/town_<id>_<level>_outline.png   one white texel round the building, the
        same size; the game tints it to highlight the building under the pointer
  .../Art/Town/town_layout.json   for each building: its id, name, start level, drawing order, and
        per level the sprite's rect (texels, top-left origin) and the mask of texels the building
        covers (runs: row, first column, length), which is where it takes clicks
  Art/Town/town_levels.png  every building at every level, a row each
  Art/Town/town_plan.png    a top-down map of the plan: each plot's id and footprint on a 2 m grid,
        the streets, the forest, and (red) the part of the ground the game shows
  Art/Town/town.blend       the built scene, every building at its start level
After a run, use Pachari/Update Main Screen Scene in Unity so it picks up new or removed sprites.

THE BUILDINGS
Each building goes from level 0 (destroyed, rubble) to 5 (grand): see town_buildings.py, next to
this file, for what each level looks like and how a building is modelled. The inn starts at 1 and
the rest at 0 (`start` in TOWN_PLAN); the game's TownCatalog.cs must list the same ids and starts.

EDITING THE TOWN
Where everything stands is in TOWN_PLAN and STREETS, just below. Positions are metres on the
ground: x to the right, y away from the camera (up the picture). town_plan.png shows the grid.
  * Move or turn a building: change its `at` (x, y) or `turn` (degrees, + turns it anticlockwise).
  * Add a building: add a line to TOWN_PLAN and its id to TownCatalog.cs. An ordinary building is
    kind "house" with options width, depth, height (metres), walls "plaster" | "stone" | "plank",
    roof "thatch" | "slate", storeys. For a one-off building write build_<kind>(root, prefix,
    level) in town_buildings.py and add it to BUILDING_KINDS there.
  * Streets are curves through their points, worn as dirt into the grass; each door gets a
    footpath out to the street in front of it.
  * The forest clearing, the grass and dirt, the trees, bushes and stumps standing in the town
    (TOWN_TREES, TOWN_BUSHES, TOWN_STUMPS) and the forest round it all follow the plan: nothing
    else needs moving, and no tree is ever put where it would hide a building (at its grandest)
    or a door.
  * Want a tree in a particular spot? Add a plan line of kind "tree" (see the example in it).
  * A building's random details (rubble, planks, slates) are seeded from its id and level, so
    adding or moving one building never reshuffles the others. The forest has its own seed.
  * forest=True keeps a plot out of the clearing (the watchtower and the graveyard stand among
    the trees, outside the town). Plots without a `name` (the well, the cart, the graveyard) are
    scenery, part of the backdrop.

Art direction (arjun988 blender-skills): blender-director -> environment-artist (modular ruins
from primitives, clutter as story) + fantasy-worlds (dark fantasy village) + dark-gritty-mood
(low key, cold moonlight, desaturated, wear) + isometric-style (locked ortho, steep pitch) +
vegetation-artist (dead trees, dark pines, broadleaf clumps, undergrowth, felled stumps, a
layered tree line; the town reads as cut out of the forest, not paved) + pixel-art-style (fixed texel
size, nearest filter, limited palette, ordered dither).
"""
import bpy, bmesh, json, math, os, random
import numpy as np
from mathutils import Vector, Matrix, Euler
from bpy_extras.object_utils import world_to_camera_view

# =========================================================================== THE TOWN PLAN
TOWN_PLAN = [
    # Buildings: a `name` makes a plot a building the player can select and upgrade. `kind` is one
    # of BUILDING_KINDS (town_buildings.py); `start` is its level in a new game (0 = destroyed);
    # extra keys are options for that kind. Each id must also be in the game's TownCatalog.cs.
    # The town is laid out along two streets, like a stage: Main Street across the back, with the
    # big halls lining it and the square (the well and the market) on it, and Lower Street across
    # the front, with the smaller trades lining it, their doors facing the viewer. The road in
    # comes up from the south between them to the square. The front row stands in the gaps
    # between the halls behind, and well forward of them, so no building hides another.
    dict(id="library",    name="Library",    kind="library",    at=(-12.6, 8.4),  turn=10),
    dict(id="town_hall",  name="Town Hall",  kind="town_hall",  at=(-3.4, 9.4),   turn=2),
    dict(id="inn",        name="Inn",        kind="inn",        at=(6.4, 9.0),    turn=-3, start=1),
    dict(id="chapel",     name="Chapel",     kind="chapel",     at=(16.8, 7.8),   turn=-12),
    dict(id="market",     name="Market",     kind="market",     at=(2.2, 1.0),    turn=-6),
    dict(id="tavern",     name="Tavern",     kind="tavern",     at=(-16.2, -6.8), turn=12),
    dict(id="apothecary", name="Apothecary", kind="apothecary", at=(-8.0, -7.2),  turn=6),
    dict(id="bakery",     name="Bakery",     kind="bakery",     at=(7.6, -7.2),   turn=-6),
    dict(id="blacksmith", name="Blacksmith", kind="blacksmith", at=(15.6, -6.6),  turn=-12),
    dict(id="watchtower", name="Watchtower", kind="watchtower", at=(-21.2, 12.2), forest=True),
    # A new building is one more line, e.g. (pick a free spot on town_plan.png; ids must be unique):
    # dict(id="cottage", name="Cottage", kind="house", at=(14.0, 9.0), turn=-8,
    #      walls="plank", roof="slate", width=3.6),
    # Scenery: no name, so it is part of the backdrop. A tree of your own goes here too, e.g.
    # dict(id="big_oak", kind="tree", at=(x, y), tree="oak", height=4.5),   # oak | pine | dead | stump
    dict(id="well",       kind="well",       at=(-2.6, 1.4)),
    dict(id="cart",       kind="cart",       at=(6.6, -0.2),  turn=30),
    dict(id="graveyard",  kind="graveyard",  at=(20.6, 0.4),  turn=-14, forest=True),
]

# Streets: polylines of (x, y) points with a width. Footpaths from the doors are added for you.
STREETS = [
    dict(points=[(1.2, -24.0), (1.6, -14.0), (1.8, -2.0)], width=2.2),     # the road in from the forest
    dict(points=[(-22.0, 3.6), (-12.0, 4.4), (-3.6, 4.4)], width=1.9),     # Main Street, west of the square
    dict(points=[(5.4, 4.4), (12.0, 4.4), (22.0, 3.2)], width=1.9),        # Main Street, east of the square
    dict(points=[(-22.0, -11.6), (-10.0, -10.8), (0.8, -10.6),
                 (11.0, -10.8), (22.0, -11.8)], width=1.7),                # Lower Street, across the front
]
SQUARE = dict(at=(1.2, 1.2), radius=(5.8, 3.4))   # the trodden ground round the well and the market

# The town was cut out of the forest, and the forest is still in it: trees, bushes and the stumps
# of felled trees are scattered between the buildings (never on a street, a footpath or a door, and
# never where they would hide a building). Set a count to 0 for none. Seeded, so re-running gives
# the same ones until the plan changes.
TOWN_TREES = 6
TOWN_BUSHES = 34
TOWN_STUMPS = 12

VIEW_WIDTH = 48.0          # metres across the picture (smaller = closer in)
VIEW_CENTER = (0.0, 8.0)   # the ground point in the middle of the picture (the town sits below it:
                           # the camera is low, so the buildings rise into the upper half)
PITCH = 28                 # camera angle above the ground in degrees (90 = straight down): low,
                           # a street-level view where the fronts and silhouettes carry the town
CLEAR_MARGIN = 0.4         # bare ground kept round every building before the forest starts
CLEAR_FALLOFF = 2.5        # metres over which the town's ground fades into the forest floor
# ===========================================================================

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(REPO, "PachariGame", "Assets", "Pachari", "Art", "Town")
PREVIEW = globals().get("TOWN_PREVIEW")
os.makedirs(OUT, exist_ok=True)
RES = (480, 270)       # texel resolution of the backdrop; Unity scales it by whole pixels


def hexrgb(h):
    return tuple(int(h[i:i + 2], 16) / 255 for i in (1, 3, 5))


# The camp's palette (cold near-blacks, slate, dark earth, wood browns, sparse fire) plus four
# dark, desaturated greens for the forest and moss, and moonlit moss and dirt (cool greens, dusty
# browns) so grass and paths in the moonbeam stay grass and earth rather than turning to slate.
# Never a bright green.
PALETTE = [
    "#0b0c12", "#14161f", "#1e212d", "#2c3040", "#414659", "#636a80",
    "#1a1714", "#2a231c", "#3a3026", "#4f4438", "#665847",
    "#21160f", "#36241a", "#523627", "#74503a", "#4a2418", "#7a3a1e", "#9c5a32",
    "#6e2416", "#b3561f", "#e0923a", "#f5cf78",
    "#0e1610", "#18261a", "#243a22", "#36522c", "#2f4038", "#40574a",
]
PALETTE_RGB = np.array([hexrgb(h) for h in PALETTE])
P = {h: hexrgb(h) for h in PALETTE}

# --------------------------------------------------------------------------- reset
bpy.ops.wm.read_homefile(use_empty=True, use_factory_startup=True)
scene = bpy.context.scene
scene.name = "Town"


def collection(name):
    col = bpy.data.collections.new(name)
    scene.collection.children.link(col)
    return col


COL_ENV = collection("COL_Environment")
COL_RUINS = collection("COL_Ruins")
COL_PROPS = collection("COL_Props")
COL_FOREST = collection("COL_Forest")
COL_LIGHTS = collection("COL_Lights")
COL_CAMS = collection("COL_Cameras")
COL_PLAN = collection("COL_PlanMap")   # grid, labels and outlines for town_plan.png only
COL_PLAN.hide_viewport = True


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


def mat_flat(name, color, rough=0.9):
    m, nt, bsdf = node_mat(name)
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = rough
    return m


def mat_noise(name, stops, scale=4.0, detail=4.0, bump=0.4, stretch=(1, 1, 1), rows=None):
    """World-space noise into stepped colour bands with a light bump: worn, gritty surfaces.
    World space keeps the grain the same size on every part, so walls built from several
    pieces read as one surface. `rows` = (scale, weight) mixes in horizontal bands, for the
    courses of tiles or thatch on a roof."""
    m, nt, bsdf = node_mat(name)
    N, L = nt.nodes, nt.links
    geo = N.new("ShaderNodeNewGeometry")
    mp = N.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = stretch
    nz = N.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = scale
    nz.inputs["Detail"].default_value = detail
    ramp = stepped_ramp(N, stops)
    bp = N.new("ShaderNodeBump")
    bp.inputs["Strength"].default_value = bump
    L.new(geo.outputs["Position"], mp.inputs["Vector"])
    L.new(mp.outputs["Vector"], nz.inputs["Vector"])
    fac = nz.outputs["Fac"]
    if rows:
        wave = N.new("ShaderNodeTexWave")
        wave.wave_type = "BANDS"
        wave.bands_direction = "Z"
        wave.inputs["Scale"].default_value = rows[0]
        wave.inputs["Distortion"].default_value = 1.5
        L.new(geo.outputs["Position"], wave.inputs["Vector"])
        part = N.new("ShaderNodeMath")
        part.operation = "MULTIPLY"
        part.inputs[1].default_value = 1 - rows[1]
        mix = N.new("ShaderNodeMath")
        mix.operation = "MULTIPLY_ADD"
        mix.inputs[1].default_value = rows[1]
        L.new(nz.outputs["Fac"], part.inputs[0])
        L.new(wave.outputs["Fac"], mix.inputs[0])
        L.new(part.outputs[0], mix.inputs[2])
        fac = mix.outputs[0]
    L.new(fac, ramp.inputs["Fac"])
    L.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    L.new(fac, bp.inputs["Height"])
    L.new(bp.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 0.95
    return m


MAT_STONE = mat_noise("MAT_Stone_Wall_Weathered",
                      [(0.0, P["#14161f"]), (0.36, P["#1e212d"]), (0.5, P["#2c3040"]), (0.64, P["#414659"])],
                      scale=3.0, bump=0.7)
MAT_RUBBLE = mat_noise("MAT_Stone_Rubble",
                       [(0.0, P["#0b0c12"]), (0.38, P["#1e212d"]), (0.54, P["#2c3040"]), (0.68, P["#414659"])],
                       scale=5, bump=0.8)
MAT_TIMBER = mat_noise("MAT_Wood_Timber_Rotten",
                       [(0.0, P["#1a1714"]), (0.45, P["#21160f"]), (0.58, P["#36241a"])], scale=6, bump=0.5)
MAT_PLANK = mat_noise("MAT_Wood_Plank_Weathered",
                      [(0.0, P["#21160f"]), (0.42, P["#2a231c"]), (0.56, P["#3a3026"])],
                      scale=5, bump=0.5, stretch=(0.5, 0.5, 5))
MAT_PLASTER = mat_noise("MAT_Plaster_Stained",
                        [(0.0, P["#2a231c"]), (0.38, P["#3a3026"]), (0.6, P["#414659"])], scale=2.5, bump=0.3)
MAT_SLATE = mat_noise("MAT_Roof_Slate_Mossy",
                      [(0.0, P["#14161f"]), (0.34, P["#1e212d"]), (0.5, P["#2c3040"]), (0.66, P["#18261a"])],
                      scale=6, bump=0.8, rows=(1.4, 0.45))
MAT_THATCH = mat_noise("MAT_Roof_Thatch_Rotten",
                       [(0.0, P["#1a1714"]), (0.4, P["#2a231c"]), (0.56, P["#3a3026"]), (0.7, P["#243a22"])],
                       scale=8, bump=0.9, rows=(1.0, 0.35))
MAT_FLOOR = mat_noise("MAT_Floor_Ash_Dark", [(0.0, P["#0b0c12"]), (0.5, P["#14161f"])], scale=4, bump=0.2)
MAT_HOLE = mat_flat("MAT_Dark_Opening", P["#0b0c12"], rough=1.0)
MAT_IRON = mat_noise("MAT_Iron_Rusted",
                     [(0.0, P["#14161f"]), (0.45, P["#2c3040"]), (0.64, P["#4a2418"])], scale=9, bump=0.3)
MAT_WATER = mat_flat("MAT_Water_Stagnant", P["#14161f"], rough=0.15)
# Dead trees are bleached pale grey, so their bare branches stand out of the dark like bones.
MAT_DEADWOOD = mat_noise("MAT_Bark_Dead_Bleached",
                         [(0.0, P["#14161f"]), (0.34, P["#2c3040"]), (0.5, P["#414659"]), (0.68, P["#636a80"])],
                         scale=7, bump=0.6, stretch=(0.6, 0.6, 3))
MAT_PINE = mat_noise("MAT_Foliage_Pine_Dark",
                     [(0.0, P["#0e1610"]), (0.34, P["#18261a"]), (0.5, P["#243a22"]), (0.64, P["#36522c"])],
                     scale=8, bump=0.6)
MAT_PINE_DEAD = mat_noise("MAT_Foliage_Pine_Dead",
                          [(0.0, P["#0b0c12"]), (0.36, P["#1a1714"]), (0.52, P["#2a231c"]), (0.68, P["#3a3026"])],
                          scale=8, bump=0.6)
MAT_PINEBARK = mat_noise("MAT_Bark_Pine", [(0.0, P["#0b0c12"]), (0.5, P["#1a1714"])], scale=8, bump=0.5)
MAT_LEAF = mat_noise("MAT_Foliage_Leaf_Dark",
                     [(0.0, P["#0b0c12"]), (0.36, P["#0e1610"]), (0.48, P["#18261a"]), (0.6, P["#243a22"]),
                      (0.7, P["#36522c"])], scale=5, bump=0.9)
MAT_BUSH = mat_noise("MAT_Foliage_Bush_Dark",
                     [(0.0, P["#0e1610"]), (0.42, P["#18261a"]), (0.58, P["#243a22"])], scale=7, bump=0.8)
MAT_CUTWOOD = mat_noise("MAT_Wood_Cut_Stump", [(0.0, P["#2a231c"]), (0.5, P["#3a3026"])], scale=12, bump=0.3)
WALLS = {"plaster": MAT_PLASTER, "stone": MAT_STONE, "plank": MAT_PLANK}
ROOFS = {"thatch": MAT_THATCH, "slate": MAT_SLATE}


def mat_ground(plan_mask):
    """The ground, all one surface: needles and black moss under the forest; rough grass, moss
    and leaf litter between the buildings (the town was cut out of the forest, not paved); and
    trodden dirt, rutted by cart wheels, where the streets, footpaths and the square are.
    `plan_mask` is painted from the plan: R = the clearing (1 in town, fading to 0 in the forest),
    G = the paths (0.5 at a path's edge, 1 well inside it), B = the wheel ruts. Noise breaks up
    every border, so nothing has a ruler-straight edge."""
    m, nt, bsdf = node_mat("MAT_Ground_Town_Forest")
    N, L = nt.nodes, nt.links
    pos = N.new("ShaderNodeNewGeometry").outputs["Position"]

    def mnode(op, *args):
        node = N.new("ShaderNodeMath")
        node.operation = op
        for i, a in enumerate(args):
            if isinstance(a, (int, float)):
                node.inputs[i].default_value = a
            else:
                L.new(a, node.inputs[i])
        return node.outputs[0]

    def noise(scale, detail):
        nz = N.new("ShaderNodeTexNoise")
        nz.inputs["Scale"].default_value = scale
        nz.inputs["Detail"].default_value = detail
        L.new(pos, nz.inputs["Vector"])
        return nz.outputs["Fac"]

    def ramp(fac, stops):
        r = stepped_ramp(N, stops)
        L.new(fac, r.inputs["Fac"])
        return r.outputs["Color"]

    def mix(fac, a, b):
        mx = N.new("ShaderNodeMix")
        mx.data_type = "RGBA"
        L.new(fac, mx.inputs["Factor"])
        ins = [s for s in mx.inputs if s.type == "RGBA"]
        L.new(a, ins[0])
        L.new(b, ins[1])
        return [s for s in mx.outputs if s.type == "RGBA"][0]

    mp = N.new("ShaderNodeMapping")
    mp.inputs["Location"].default_value = (-FIELD_X0 / FIELD_W, -FIELD_Y0 / FIELD_H, 0)
    mp.inputs["Scale"].default_value = (1 / FIELD_W, 1 / FIELD_H, 1)
    tex = N.new("ShaderNodeTexImage")
    tex.image = plan_mask
    tex.interpolation = "Linear"
    tex.extension = "EXTEND"
    L.new(pos, mp.inputs["Vector"])
    L.new(mp.outputs["Vector"], tex.inputs["Vector"])
    sep = N.new("ShaderNodeSeparateColor")
    L.new(tex.outputs["Color"], sep.inputs["Color"])
    clearing, path, rut = sep.outputs[0], sep.outputs[1], sep.outputs[2]

    big, mid, small, grit = noise(0.35, 6), noise(1.1, 4), noise(2.6, 3), noise(9.0, 2)
    # Forest floor or town: the clearing, its border broken up by noise.
    town = mnode("MULTIPLY_ADD", mnode("SUBTRACT", big, 0.5), 0.8, clearing)
    town = mnode("MULTIPLY_ADD", mnode("SUBTRACT", small, 0.5), 0.3, town)
    in_town = mnode("GREATER_THAN", town, 0.5)
    forest = ramp(small, [(0.0, P["#0b0c12"]), (0.48, P["#0e1610"]), (0.64, P["#18261a"])])
    # Grass and moss in patches (mid), with leaf litter in the low spots and grain (small).
    g = mnode("MULTIPLY_ADD", mid, 0.6, mnode("MULTIPLY", small, 0.4))
    grass = ramp(g, [(0.0, P["#1a1714"]), (0.38, P["#18261a"]), (0.5, P["#243a22"]), (0.6, P["#36522c"])])
    floor = mix(in_town, forest, grass)
    # Dirt: the path mask, its edge frayed by noise so grass creeps in at the sides.
    p = mnode("MULTIPLY_ADD", mnode("SUBTRACT", small, 0.5), 0.45, path)
    p = mnode("MULTIPLY_ADD", mnode("SUBTRACT", big, 0.5), 0.2, p)
    on_path = mnode("GREATER_THAN", p, 0.5)
    d = mnode("MULTIPLY_ADD", grit, 0.45, mnode("MULTIPLY", mid, 0.55))
    d = mnode("MULTIPLY_ADD", rut, -0.3, d)
    dirt = ramp(d, [(0.0, P["#1a1714"]), (0.3, P["#2a231c"]), (0.44, P["#3a3026"]), (0.56, P["#4f4438"])])
    L.new(mix(on_path, floor, dirt), bsdf.inputs["Base Color"])
    bp = N.new("ShaderNodeBump")
    bp.inputs["Strength"].default_value = 0.45
    L.new(mnode("MULTIPLY_ADD", grit, 0.3, small), bp.inputs["Height"])
    L.new(bp.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 1.0
    return m


# --------------------------------------------------------------------------- geometry helpers
def mesh_obj(name, bm, mats, col, parent=None, loc=(0, 0, 0), rot=(0, 0, 0)):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(m)
    obj = bpy.data.objects.new(name, me)
    col.objects.link(obj)
    obj.parent = parent
    obj.location = loc
    obj.rotation_euler = tuple(math.radians(a) for a in rot)
    return obj


def tag(res, index):
    """Give every face made by a bmesh.ops create call a material slot."""
    for f in {f for v in res["verts"] for f in v.link_faces}:
        f.material_index = index


def box(parent, name, size, loc, mat, rot=(0, 0, 0), col=None):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Diagonal((*size, 1.0)))
    return mesh_obj(name, bm, [mat], col or COL_RUINS, parent, loc, rot)


def cyl(parent, name, r, depth, loc, mat, rot=(0, 0, 0), segs=10, r2=None, col=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r,
                          radius2=r if r2 is None else r2, depth=depth)
    return mesh_obj(name, bm, [mat], col or COL_RUINS, parent, loc, rot)


def add_cone(bm, base, direction, length, r0, r1, segs, index, spin=0.0):
    """A cone (or tapered rod) from `base` along `direction` into an open bmesh."""
    d = Vector(direction).normalized()
    m = (Matrix.Translation(Vector(base) + d * length / 2) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4()
         @ Matrix.Rotation(spin, 4, "Z"))
    tag(bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r0, radius2=r1,
                              depth=length, matrix=m), index)


def wall(parent, name, u0, u1, tops, mat, at, axis="x", thick=0.3, z0=0.0):
    """A wall from u0 to u1 along `axis` (x: a front/back wall, y: a side wall), centred on `at`
    across it. `tops` are the heights of its top edge, evenly spaced from u0 to u1: equal values
    give an intact wall, uneven ones a broken, jagged top."""
    n = len(tops)
    prof = [(u0, 0.0), (u1, 0.0)] + [(u0 + (u1 - u0) * i / (n - 1), tops[i]) for i in reversed(range(n))]
    bm = bmesh.new()

    def vert(u, z, s):
        w = at + s * thick / 2
        return bm.verts.new((u, w, z0 + z) if axis == "x" else (w, u, z0 + z))

    front = [vert(u, z, -1) for u, z in prof]
    back = [vert(u, z, 1) for u, z in prof]
    bm.faces.new(front)
    bm.faces.new(list(reversed(back)))
    k = len(prof)
    for i in range(k):
        j = (i + 1) % k
        bm.faces.new((front[i], front[j], back[j], back[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return mesh_obj(name, bm, [mat], COL_RUINS, parent)


def roof(parent, name, ridge_z, run, pitch, mat, front, back, thick=0.14, y_ridge=0.0):
    """A gable roof whose ridge runs along x. `front` / `back` list each slope's surviving
    sections as (x from, x to, extra sag in degrees); the gaps between them are open."""
    L = run / math.cos(math.radians(pitch))
    for side, secs, tag_ in ((-1, front, "Front"), (1, back, "Back")):
        for i, (xa, xb, sag) in enumerate(secs):
            a = math.radians(pitch + sag)
            cy = y_ridge + side * (L / 2) * math.cos(a)
            cz = ridge_z - (L / 2) * math.sin(a)
            box(parent, f"{name}_{tag_}{i}", (xb - xa, L, thick), ((xa + xb) / 2, cy, cz), mat,
                rot=(-side * (pitch + sag), 0, 0))


def rafters(parent, name, xs, ridge_z, run, pitch, side, frac=None, y_ridge=0.0):
    """Bare rafters where a roof slope has fallen in; `frac` shortens the broken ones."""
    L = run / math.cos(math.radians(pitch))
    a = math.radians(pitch)
    for i, x in enumerate(xs):
        length = L * (frac[i] if frac else 1.0)
        cy = y_ridge + side * (length / 2) * math.cos(a)
        cz = ridge_z - (length / 2) * math.sin(a) - 0.1
        box(parent, f"{name}_{i:02d}", (0.12, length, 0.14), (x, cy, cz), MAT_TIMBER, rot=(-side * pitch, 0, 0))


def opening(parent, name, x, z, w, h, at):
    """A dark doorway or empty window on a front wall face at y = at."""
    return box(parent, name, (w, 0.05, h), (x, at, z), MAT_HOLE)


def rubble(parent, name, c, radius, count, height=0.6, planks=0, col=None):
    """A heap of broken stone (one mesh) with a few snapped planks or beams in it."""
    bm = bmesh.new()
    heap = (Matrix.Translation((c[0], c[1], 0.0)) @ Matrix.Diagonal((radius * 0.85, radius * 0.7, height * 0.55, 1)))
    tag(bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0, matrix=heap), 0)
    for i in range(count):
        a = random.uniform(0, math.tau)
        d = radius * math.sqrt(random.random())
        s = random.uniform(0.12, 0.3) * (1.2 - 0.5 * d / radius)
        z = (1 - d / radius) * height * random.uniform(0.4, 0.95)
        m = (Matrix.Translation((c[0] + math.cos(a) * d, c[1] + math.sin(a) * d * 0.85, z))
             @ Euler((random.uniform(0, 3), random.uniform(0, 3), random.uniform(0, 3))).to_matrix().to_4x4()
             @ Matrix.Diagonal((s * random.uniform(0.9, 1.6), s, s * random.uniform(0.5, 0.9), 1)))
        tag(bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0, matrix=m), 0)
    for i in range(planks):
        a = random.uniform(0, math.tau)
        d = radius * random.uniform(0.1, 0.8)
        m = (Matrix.Translation((c[0] + math.cos(a) * d, c[1] + math.sin(a) * d, random.uniform(0.15, height)))
             @ Euler((math.radians(random.uniform(-25, 25)), math.radians(random.uniform(-20, 20)),
                      random.uniform(0, math.pi))).to_matrix().to_4x4()
             @ Matrix.Diagonal((random.uniform(0.9, 1.9), 0.16, 0.1, 1)))
        tag(bmesh.ops.create_cube(bm, size=1.0, matrix=m), 1)
    return mesh_obj(name, bm, [MAT_RUBBLE, MAT_TIMBER], col or COL_RUINS, parent)


def footprint(width, depth, door=None):
    """What a build_* function returns: the ground it covers (centred on its origin, before its
    turn) and where its door is, if it has one, in its own coordinates (front = -y)."""
    return dict(size=(width, depth), door=door)


# --------------------------------------------------------------------------- trees and plants
# Each takes `base` in its parent's space (world space when it has no parent).
def pine(name, base, h, R, dead=False, parent=None):
    bm = bmesh.new()
    add_cone(bm, base, (0, 0, 1), h * 0.35, R * 0.12, R * 0.06, 6, 0)
    # Five short, wide tiers: each one's rim catches the moon, so the tree reads as layered
    # boughs rather than one smooth cone.
    tiers = 5 if not dead else 3
    for k in range(tiers):
        z = base[2] + h * (0.16 + 0.155 * k)
        jitter = (base[0] + random.uniform(-0.06, 0.06), base[1] + random.uniform(-0.06, 0.06), z)
        add_cone(bm, jitter, (random.uniform(-0.04, 0.04), random.uniform(-0.04, 0.04), 1),
                 h * (0.3 - 0.025 * k), R * (1.0 - 0.17 * k) * random.uniform(0.88, 1.1), 0.0, 6, 1,
                 spin=random.uniform(0, math.tau))
    return mesh_obj(name, bm, [MAT_PINEBARK, MAT_PINE_DEAD if dead else MAT_PINE], COL_FOREST, parent)


def dead_tree(name, base, h, s=1.0, parent=None):
    """A bare, crooked tree: a leaning trunk and kinked branches reaching out and up."""
    bm = bmesh.new()
    lean = Vector((random.uniform(-0.18, 0.18), random.uniform(-0.18, 0.18), 1)).normalized()
    base = Vector(base)
    add_cone(bm, base, lean, h, 0.24 * s, 0.05 * s, 6, 0)
    for k in range(random.randint(4, 6)):
        t = random.uniform(0.35, 0.9)
        p = base + lean * h * t
        az = random.uniform(0, math.tau)
        el = math.radians(random.uniform(35, 72))
        d1 = Vector((math.cos(az) * math.sin(el), math.sin(az) * math.sin(el), math.cos(el)))
        L = h * random.uniform(0.22, 0.4) * (1.15 - t * 0.5)
        r0 = 0.085 * s * (1.1 - t * 0.5)
        add_cone(bm, p, d1, L * 0.55, r0, r0 * 0.6, 5, 0)
        p2 = p + d1 * L * 0.55
        d2 = (d1 + Vector((random.uniform(-0.6, 0.6), random.uniform(-0.6, 0.6), random.uniform(-0.1, 0.6)))).normalized()
        add_cone(bm, p2, d2, L * 0.5, r0 * 0.6, 0.01, 5, 0)
        if random.random() < 0.6:
            d3 = (d1 + Vector((random.uniform(-0.9, 0.9), random.uniform(-0.9, 0.9), 0.5))).normalized()
            add_cone(bm, p + d1 * L * 0.3, d3, L * 0.35, r0 * 0.45, 0.008, 4, 0)
    return mesh_obj(name, bm, [MAT_DEADWOOD], COL_FOREST, parent)


def oak(name, base, h, parent=None):
    """A broad, dark-leaved tree: a short, leaning trunk with a few limbs and a lumpy crown of
    low-poly clumps, each lit on top by the moon and dark underneath."""
    bm = bmesh.new()
    base = Vector(base)
    lean = Vector((random.uniform(-0.12, 0.12), random.uniform(-0.12, 0.12), 1)).normalized()
    add_cone(bm, base, lean, h * 0.62, 0.16 + 0.03 * h, 0.08, 6, 0)
    crown = base + lean * h * 0.66
    R = h * random.uniform(0.25, 0.3)
    for k in range(3):
        a = random.uniform(0, math.tau)
        d = Vector((math.cos(a), math.sin(a), 0.9)).normalized()
        add_cone(bm, base + lean * h * random.uniform(0.38, 0.5), d, R * 0.9, 0.07, 0.02, 5, 0)
    n = random.randint(5, 7)
    clumps = [(crown + Vector((0, 0, R * 0.5)), R * 0.6)]
    for k in range(n):
        a = k / n * math.tau + random.uniform(-0.3, 0.3)
        d = R * random.uniform(0.4, 0.65)
        clumps.append((crown + Vector((math.cos(a) * d, math.sin(a) * d * 0.9, random.uniform(-0.2, 0.25) * R)),
                       R * random.uniform(0.42, 0.6)))
    for c, r in clumps:
        m = (Matrix.Translation(c) @ Euler([random.uniform(0, 3) for _ in range(3)]).to_matrix().to_4x4()
             @ Matrix.Diagonal((r, r * random.uniform(0.85, 1.0), r * 0.78, 1)))
        tag(bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0, matrix=m), 1)
    return mesh_obj(name, bm, [MAT_PINEBARK, MAT_LEAF], COL_FOREST, parent)


def stump(name, base, parent=None):
    """What is left of a tree felled to make room for the town: a short stump, its cut top
    pale against the dark ground, its roots splaying into the soil."""
    bm = bmesh.new()
    r, h = random.uniform(0.2, 0.32), random.uniform(0.22, 0.45)
    tilt = Euler((random.uniform(-0.12, 0.12), random.uniform(-0.12, 0.12), random.uniform(0, 3))).to_matrix()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=7, radius1=r * 1.2, radius2=r, depth=h,
                          matrix=Matrix.Translation((base[0], base[1], base[2] + h / 2)) @ tilt.to_4x4())
    bm.normal_update()
    for f in bm.faces:
        f.material_index = 1 if f.normal.z > 0.9 else 0
    for k in range(random.randint(3, 4)):
        a = k * math.tau / 4 + random.uniform(-0.4, 0.4)
        add_cone(bm, (base[0], base[1], base[2] + 0.08), (math.cos(a), math.sin(a), -0.3), r * 1.6, r * 0.38,
                 0.02, 4, 0)
    return mesh_obj(name, bm, [MAT_PINEBARK, MAT_CUTWOOD], COL_FOREST, parent)


def bush(name, base, size, parent=None):
    """A low clump of dark undergrowth: a few squashed, faceted lumps."""
    bm = bmesh.new()
    for k in range(random.randint(2, 4)):
        c = (base[0] + random.uniform(-0.35, 0.35) * size, base[1] + random.uniform(-0.3, 0.3) * size,
             base[2] + size * random.uniform(0.2, 0.4))
        r = size * random.uniform(0.35, 0.55)
        m = (Matrix.Translation(c) @ Euler([random.uniform(0, 3) for _ in range(3)]).to_matrix().to_4x4()
             @ Matrix.Diagonal((r, r * 0.9, r * 0.7, 1)))
        tag(bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0, matrix=m), 0)
    return mesh_obj(name, bm, [MAT_BUSH], COL_FOREST, parent)


# =========================================================================== building kinds
# The town's buildings, each in six levels (0 destroyed .. 5 grand), are in town_buildings.py next
# to this file: build_<kind>(root, prefix, level) in BUILDING_KINDS.
_buildings_py = os.path.join(os.path.dirname(os.path.abspath(__file__)), "town_buildings.py")
exec(compile(open(_buildings_py).read(), _buildings_py, "exec"))


# Scenery: always there, whatever the buildings' levels. build_<kind>(root, prefix, **options).
def build_well(r, prefix):
    cyl(r, "SM_Well_Ring", 0.75, 0.8, (0, 0, 0.4), MAT_STONE, segs=10, col=COL_PROPS)
    cyl(r, "SM_Well_Shaft", 0.55, 0.04, (0, 0, 0.8), MAT_HOLE, segs=10, col=COL_PROPS)
    box(r, "SM_Well_Post_L", (0.14, 0.14, 1.9), (-0.82, 0, 0.95), MAT_TIMBER, col=COL_PROPS)
    box(r, "SM_Well_Post_R", (0.14, 0.14, 1.2), (0.82, 0, 0.6), MAT_TIMBER, col=COL_PROPS)
    box(r, "SM_Well_Beam", (1.9, 0.12, 0.12), (0, 0, 1.5), MAT_TIMBER, rot=(0, -21, 0), col=COL_PROPS)
    cyl(r, "SM_Well_Bucket", 0.18, 0.3, (1.1, -0.55, 0.15), MAT_PLANK, rot=(90, 0, 30), segs=8, col=COL_PROPS)
    return footprint(2.4, 2.0)


def build_cart(r, prefix):
    box(r, "SM_Cart_Bed", (1.7, 0.95, 0.35), (0, 0, 0.5), MAT_PLANK, rot=(0, 68, 0), col=COL_PROPS)
    cyl(r, "SM_Cart_Wheel_Up", 0.48, 0.1, (0.15, -0.55, 0.62), MAT_TIMBER, rot=(90, 0, 0), segs=12, col=COL_PROPS)
    cyl(r, "SM_Cart_Wheel_Down", 0.48, 0.1, (1.3, 0.4, 0.05), MAT_TIMBER, segs=12, col=COL_PROPS)
    box(r, "SM_Cart_Shaft", (1.8, 0.08, 0.08), (-1.0, 0.5, 0.05), MAT_TIMBER, rot=(0, 0, 18), col=COL_PROPS)
    return footprint(3.0, 2.0)


def build_graveyard(r, prefix):
    # A few headstones leaning every which way, and a rotting wooden cross.
    for i, (x, y, rx, ry) in enumerate([(-1.0, 0.5, -8, 10), (-0.2, 0.3, 6, -12), (0.6, 0.6, -14, 4),
                                        (-0.7, -0.5, 10, -6), (0.2, -0.7, -4, 18)]):
        box(r, f"SM_Grave_Stone_{i}", (0.42, 0.14, 0.62), (x, y, 0.25), MAT_STONE,
            rot=(rx, ry, random.uniform(-10, 10)), col=COL_PROPS)
    box(r, "SM_Grave_Cross", (0.08, 0.08, 0.9), (1.2, -0.1, 0.4), MAT_TIMBER, rot=(-16, 0, 0), col=COL_PROPS)
    box(r, "SM_Grave_Cross_Arm", (0.42, 0.08, 0.08), (1.2, -0.2, 0.62), MAT_TIMBER, rot=(-16, 0, 0), col=COL_PROPS)
    return footprint(3.4, 2.6)


def build_tree(r, prefix, tree="oak", height=None):
    """One tree placed by hand: tree "oak" | "pine" | "dead" | "stump"; height in metres."""
    if tree == "stump":
        stump(f"SM_Tree_Stump_{prefix}", (0, 0, 0), parent=r)
        return footprint(0.8, 0.8)
    if tree == "pine":
        h = height or 5.0
        pine(f"SM_Tree_Pine_{prefix}", (0, 0, 0), h, h * 0.22, parent=r)
    elif tree == "dead":
        dead_tree(f"SM_Tree_Dead_{prefix}", (0, 0, 0), height or 3.6, parent=r)
    else:
        oak(f"SM_Tree_Oak_{prefix}", (0, 0, 0), height or 4.4, parent=r)
    return footprint(1.6, 1.6)


SCENERY_KINDS = {"well": build_well, "cart": build_cart, "graveyard": build_graveyard, "tree": build_tree}


# --------------------------------------------------------------------------- build the plan
def pascal(text):
    return "".join(w.capitalize() for w in text.split("_"))


PLOTS = []      # every plot as built: its plan entry, root, footprint and door in world space
for plan in TOWN_PLAN:
    pid = plan["id"]
    building = bool(plan.get("name"))
    opts = {k: v for k, v in plan.items() if k not in ("id", "name", "kind", "at", "turn", "forest", "start")}
    root = bpy.data.objects.new(f"ROOT_Town_{pascal(pid)}", None)
    (COL_RUINS if building else COL_PROPS).objects.link(root)
    root.location = (plan["at"][0], plan["at"][1], 0)
    turn = math.radians(plan.get("turn", 0))
    root.rotation_euler = (0, 0, turn)
    # A plot's details depend only on its own id (and a building's level), so adding or moving one
    # never reshuffles the others. Buildings are first built at their grandest, the most room they
    # will ever take, so the trees keep clear of them at every level.
    if building:
        random.seed(f"pachari-town:{pid}:{MAX_LEVEL}")
        fp = BUILDING_KINDS[plan["kind"]](root, pascal(pid), MAX_LEVEL, **opts)
    else:
        random.seed(f"pachari-town:{pid}")
        fp = SCENERY_KINDS[plan["kind"]](root, pascal(pid), **opts)
    rot = Matrix.Rotation(turn, 2)
    door_at = None
    if fp["door"]:
        door_at = Vector(plan["at"]) + rot @ Vector(fp["door"])
    # A tree is never cleared round, so it stands in the grass like the scattered ones.
    PLOTS.append(dict(plan=plan, root=root, size=fp["size"], turn=turn, door=door_at, building=building,
                      opts=opts, level=MAX_LEVEL if building else None,
                      front=rot @ Vector((0, -1)), forest=plan.get("forest", plan["kind"] == "tree")))


def plot_sdf(plot, x, y):
    """Signed distance (metres) from points to a plot's footprint rectangle; < 0 is inside."""
    cx, cy = plot["plan"]["at"]
    c, s = math.cos(-plot["turn"]), math.sin(-plot["turn"])
    lx = (x - cx) * c - (y - cy) * s
    ly = (x - cx) * s + (y - cy) * c
    qx = np.abs(lx) - plot["size"][0] / 2
    qy = np.abs(ly) - plot["size"][1] / 2
    outside = np.hypot(np.maximum(qx, 0), np.maximum(qy, 0))
    return outside + np.minimum(np.maximum(qx, qy), 0)


def segment_dist(x, y, a, b):
    a, b = np.array(a, float), np.array(b, float)
    d = b - a
    t = np.clip(((x - a[0]) * d[0] + (y - a[1]) * d[1]) / max(1e-9, d @ d), 0, 1)
    return np.hypot(x - (a[0] + t * d[0]), y - (a[1] + t * d[1]))


# --------------------------------------------------------------------------- streets and paths
# Streets are not separate meshes: they are painted into the ground (see the clearing below), as
# trodden dirt worn through the grass. Here they become smooth curves, drawn on the plan map.
def smooth(points, rounds=3):
    """Chaikin corner cutting: the street's points become a gentle curve through the same ends."""
    pts = [Vector(p) for p in points]
    for _ in range(rounds):
        out = [pts[0]]
        for a, b in zip(pts[:-1], pts[1:]):
            out += [a.lerp(b, 0.25), a.lerp(b, 0.75)]
        out.append(pts[-1])
        pts = out
    return [tuple(p) for p in pts]


def plan_strip(name, a, b, width):
    """A stretch of street or footpath on the plan map only (hidden from the backdrop)."""
    a, b = Vector(a), Vector(b)
    d = b - a
    o = box(None, name, (d.length + width * 0.3, width, 0.02), ((a.x + b.x) / 2, (a.y + b.y) / 2, 0.02),
            MAT_HOLE, rot=(0, 0, math.degrees(math.atan2(d.y, d.x))), col=COL_PLAN)
    o.color = (0.3, 0.24, 0.17, 1)


SEGMENTS = []         # (a, b, width) for every stretch of street and footpath
SEGMENT_STREET = []   # which street each stretch belongs to
for si, street in enumerate(STREETS):
    pts = smooth(street["points"])
    for k in range(len(pts) - 1):
        plan_strip(f"PLN_Street{si}_{k:02d}", pts[k], pts[k + 1], street["width"])
        SEGMENTS.append((pts[k], pts[k + 1], street["width"]))
        SEGMENT_STREET.append(si)
bm = bmesh.new()
bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=16, radius1=1, radius2=1, depth=0.02,
                      matrix=Matrix.Diagonal((SQUARE["radius"][0], SQUARE["radius"][1], 1, 1)))
mesh_obj("PLN_Square", bm, [MAT_HOLE], COL_PLAN, loc=(SQUARE["at"][0], SQUARE["at"][1], 0.02)).color = \
    (0.3, 0.24, 0.17, 1)
STREET_COUNT = len(SEGMENTS)


def ray_to_street(origin, direction, reach=7.0):
    """How far a footpath from `origin` going `direction` runs before it reaches a street or
    the square, or None if nothing is within reach."""
    best = None
    for a, b, width in SEGMENTS:
        a, b = Vector(a), Vector(b)
        e = b - a
        den = direction.x * e.y - direction.y * e.x
        if abs(den) < 1e-6:
            continue
        w = a - origin
        t = (w.x * e.y - w.y * e.x) / den          # along the path
        u = (w.x * direction.y - w.y * direction.x) / den  # along the street
        if 0 <= u <= 1 and 0 < t <= reach:
            t = max(0.0, t - width / 2)
            best = t if best is None else min(best, t)
    sq = Vector(SQUARE["at"])
    for t in np.linspace(0, reach, 71):   # the square: step out until inside its ellipse
        p = origin + direction * t
        rx, ry = SQUARE["radius"]
        if ((p.x - sq.x) / rx) ** 2 + ((p.y - sq.y) / ry) ** 2 <= 0.8:
            best = t if best is None else min(best, t)
            break
    return best


# Each door gets a worn footpath straight out to the street in front of it, or a short trodden
# patch if no street is in front.
for plot in PLOTS:
    if plot["door"] is None:
        continue
    reach = ray_to_street(plot["door"], plot["front"])
    length = reach + 0.4 if reach is not None else 1.6
    if length < 0.6:
        continue
    end = plot["door"] + plot["front"] * length
    plan_strip(f"PLN_Path_{pascal(plot['plan']['id'])}", tuple(plot["door"]), tuple(end), 1.0)
    SEGMENTS.append((tuple(plot["door"]), tuple(end), 1.0))

# --------------------------------------------------------------------------- the clearing and paths
# The plan painted onto the ground, in three masks the ground shader reads (and the scattering
# below), so the ground always follows the plan:
#   FIELD  1 in town (round every building that is not out in the forest, along every street,
#          in the square), fading to 0 over CLEAR_FALLOFF into the forest
#   PATH   the streets, footpaths and square: 0.5 at their edge, rising inside, falling outside
#   RUTS   two wheel ruts along each street wide enough for a cart
FIELD_X0, FIELD_Y0, FIELD_W, FIELD_H, CELL = -30.0, -24.0, 60.0, 54.0, 0.125
fy, fx = np.mgrid[0:int(FIELD_H / CELL), 0:int(FIELD_W / CELL)]
FX = FIELD_X0 + (fx + 0.5) * CELL
FY = FIELD_Y0 + (fy + 0.5) * CELL
dist = np.full(FX.shape, 1e9)
for plot in PLOTS:
    if not plot["forest"]:
        dist = np.minimum(dist, plot_sdf(plot, FX, FY) - CLEAR_MARGIN)
path_d = np.full(FX.shape, 1e9)
street_d = {}   # each cart-wide street's distance as one curve, so its ruts run unbroken
for k, (a, b, width) in enumerate(SEGMENTS):
    sd = segment_dist(FX, FY, a, b)
    dist = np.minimum(dist, sd - width / 2 - 0.2)
    path_d = np.minimum(path_d, sd - width / 2)
    if k < STREET_COUNT and width >= 1.8:
        street_d[SEGMENT_STREET[k]] = np.minimum(street_d.get(SEGMENT_STREET[k], 1e9), sd)
ruts = np.zeros(FX.shape)
for si, sd in street_d.items():
    ruts = np.maximum(ruts, np.exp(-((sd - STREETS[si]["width"] * 0.24) / 0.1) ** 2))
sq = SQUARE
in_square = (np.hypot((FX - sq["at"][0]) / sq["radius"][0], (FY - sq["at"][1]) / sq["radius"][1]) - 1) \
    * min(sq["radius"])
dist = np.minimum(dist, in_square)
path_d = np.minimum(path_d, in_square)
FIELD = np.clip(1 - np.maximum(dist, 0) / CLEAR_FALLOFF, 0, 1).astype(np.float32)
PATH = np.clip(0.5 - path_d / 1.6, 0, 1).astype(np.float32)
RUTS = (ruts * (path_d < -0.25) * (in_square > 0.6)).astype(np.float32)


def field_at(grid, x, y):
    i = int(np.clip((x - FIELD_X0) / CELL, 0, grid.shape[1] - 1))
    j = int(np.clip((y - FIELD_Y0) / CELL, 0, grid.shape[0] - 1))
    return float(grid[j, i])


def clearing_at(x, y):
    return field_at(FIELD, x, y)


def path_at(x, y):
    return field_at(PATH, x, y)


mask = bpy.data.images.new("IMG_Town_Ground_Plan", FIELD.shape[1], FIELD.shape[0], alpha=False)
mask.colorspace_settings.name = "Non-Color"
mask.pixels[:] = np.dstack([FIELD, PATH, RUTS, np.ones_like(FIELD)]).ravel()
try:
    mask.pack()          # keep it inside town.blend
except RuntimeError:
    pass                 # the render does not need it packed
bm = bmesh.new()
bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation((0, 2, -0.05)) @ Matrix.Diagonal((80, 60, 0.1, 1)))
mesh_obj("SM_Env_Ground", bm, [mat_ground(mask)], COL_ENV)

# Loose stones and broken boards scattered through the streets.
random.seed("pachari-town:scatter")
placed = 0
for attempt in range(600):
    if placed >= 28:
        break
    x, y = random.uniform(-16, 16), random.uniform(-10, 10)
    if clearing_at(x, y) < 0.95 or any(plot_sdf(p, x, y) < 0.3 for p in PLOTS):
        continue
    rubble(None, f"SM_Prop_Stones_{placed:02d}", (x, y), random.uniform(0.2, 0.45), random.randint(2, 4),
           height=0.15, col=COL_PROPS)
    placed += 1

# --------------------------------------------------------------------------- camera (locked ortho)
cam_data = bpy.data.cameras.new("CAM_Town_Main")
cam_data.type = "ORTHO"
cam_data.ortho_scale = VIEW_WIDTH
cam_data.clip_end = 200
cam = bpy.data.objects.new("CAM_Town_Main", cam_data)
COL_CAMS.objects.link(cam)
PITCH_RAD = math.radians(PITCH)   # high and angled: roofs and the fronts of the buildings both show
DIST = 60
TARGET = Vector((VIEW_CENTER[0], VIEW_CENTER[1], 0))
cam.location = TARGET + Vector((0, -math.cos(PITCH_RAD), math.sin(PITCH_RAD))) * DIST
cam.rotation_euler = (math.radians(90) - PITCH_RAD, 0, 0)
scene.camera = cam
scene.render.resolution_x, scene.render.resolution_y = RES
bpy.context.view_layer.update()
GROUND_DEPTH = VIEW_WIDTH * RES[1] / RES[0] / math.sin(PITCH_RAD)   # metres of ground top to bottom


def in_view(p, margin=0.06):
    v = world_to_camera_view(scene, cam, Vector(p))
    return -margin < v.x < 1 + margin and -margin < v.y < 1 + margin


# --------------------------------------------------------------------------- where things may stand
# Trees, bushes and stumps keep off the streets, the footpaths and the doors, and no tree stands
# where it would cover a building in the picture (behind one is fine: the building hides its trunk).
bpy.context.view_layer.update()


def screen_box(points):
    vs = [world_to_camera_view(scene, cam, Vector(p)) for p in points]
    return min(v.x for v in vs), min(v.y for v in vs), max(v.x for v in vs), max(v.y for v in vs)


def plot_box(plot):
    pts = [o.matrix_world @ Vector(c) for o in plot["root"].children_recursive if o.type == "MESH"
           for c in o.bound_box]
    return screen_box(pts) if pts else None


def overlap(a, b):
    return max(0.0, min(a[2], b[2]) - max(a[0], b[0])) * max(0.0, min(a[3], b[3]) - max(a[1], b[1]))


BOXES = [(p, plot_box(p)) for p in PLOTS if p["plan"]["kind"] != "tree"]


def hides_a_building(x, y, h, R):
    tb = screen_box([(x - R, y, h * 0.6), (x + R, y, h * 0.6), (x, y - R * 0.5, 0), (x, y + R * 0.5, h)])
    area = max(1e-9, (tb[2] - tb[0]) * (tb[3] - tb[1]))
    for plot, pb in BOXES:
        if pb is not None and overlap(tb, pb) / area > (0.12 if y < plot["plan"]["at"][1] else 0.7):
            return True
    return False


def near_plot(x, y, gap):
    return any(plot_sdf(p, x, y) < gap for p in PLOTS)


def near_door(x, y, gap):
    return any(p["door"] is not None and (Vector((x, y)) - p["door"]).length < gap for p in PLOTS)


def spaced(x, y, spots, gap):
    return all(math.hypot(x - sx, y - sy) >= gap for sx, sy in spots)


# --------------------------------------------------------------------------- the forest
# In front of the town (below it in the picture) tall trees would hide the buildings, so only
# low dead saplings grow there; and no tree anywhere stands where it would cover a building.
town = [p for p in PLOTS if not p["forest"]]
FRONT_Y = min(p["plan"]["at"][1] for p in town) + 0.5
FRONT_X = (min(p["plan"]["at"][0] for p in town) - 2, max(p["plan"]["at"][0] for p in town) + 2)
random.seed("pachari-town:forest")
x_lo, x_hi = VIEW_CENTER[0] - VIEW_WIDTH / 2 - 3, VIEW_CENTER[0] + VIEW_WIDTH / 2 + 3
y_lo, y_hi = VIEW_CENTER[1] - GROUND_DEPTH / 2 - 4, VIEW_CENTER[1] + GROUND_DEPTH / 2 + 10
trees = []
for attempt in range(7000):
    x, y = random.uniform(x_lo, x_hi), random.uniform(y_lo, y_hi)
    edge = clearing_at(x, y)
    if edge > 0.3 + 0.35 * random.random():         # in town, or too far into the clearing's edge
        continue
    if any(plot_sdf(p, x, y) < 0.8 for p in PLOTS if p["forest"]):
        continue
    front = y < FRONT_Y and FRONT_X[0] < x < FRONT_X[1]
    if front and random.random() < 0.7:
        continue
    gap = 1.05 if edge > 0 else 1.3
    if any(math.hypot(x - t[0], y - t[1]) < gap for t in trees):
        continue
    if not (in_view((x, y, 0)) or in_view((x, y, 6.5))):
        continue
    roll = random.random()
    if front:
        kind, h = "sapling", random.uniform(2.2, 3.0)
    elif edge > 0.0 and roll < 0.5:                  # the edge of the clearing: dead, bleached trees
        kind, h = "dead", random.uniform(3.6, 5.6)
    else:                                            # deep in the forest the pines grow taller
        kind, h = "pine", random.uniform(4.8, 7.0) + (1.2 if edge == 0 else 0.0)
    if hides_a_building(x, y, h, h * 0.24):
        continue
    trees.append((x, y, kind, h, roll))

for i, (x, y, kind, h, roll) in enumerate(trees):
    if kind == "sapling":
        dead_tree(f"SM_Tree_Dead_{i:03d}", (x, y, 0), h, s=0.9)
    elif kind == "dead":
        dead_tree(f"SM_Tree_Dead_{i:03d}", (x, y, 0), h, s=1.2)
    else:
        pine(f"SM_Tree_Pine_{i:03d}", (x, y, 0), h, h * random.uniform(0.2, 0.24), dead=roll > 0.9)

# --------------------------------------------------------------------------- the forest in the town
# The town was cut out of the forest, so the forest is still in it: trees left standing between
# the buildings, undergrowth against the walls and at the town's edge, and the stumps of the trees
# that were felled.
vx0, vx1 = VIEW_CENTER[0] - VIEW_WIDTH / 2, VIEW_CENTER[0] + VIEW_WIDTH / 2
vy0, vy1 = VIEW_CENTER[1] - GROUND_DEPTH / 2, VIEW_CENTER[1] + GROUND_DEPTH / 2
forest_spots = [(t[0], t[1]) for t in trees]
town_trees, town_bushes, town_stumps = [], [], []

random.seed("pachari-town:town-trees")
for attempt in range(4000):
    if len(town_trees) >= TOWN_TREES:
        break
    x, y = random.uniform(vx0 + 1, vx1 - 1), random.uniform(vy0 + 1, vy1 + 1)
    if clearing_at(x, y) < 0.4 or path_at(x, y) > 0.25 or near_plot(x, y, 0.7):
        continue
    if not (spaced(x, y, town_trees, 2.2) and spaced(x, y, forest_spots, 1.5)):
        continue
    roll = random.random()
    kind = "oak" if roll < 0.5 else "pine" if roll < 0.82 else "dead"
    h = {"oak": random.uniform(3.0, 4.4), "pine": random.uniform(3.2, 4.8), "dead": random.uniform(2.6, 3.6)}[kind]
    if hides_a_building(x, y, h, h * (0.33 if kind == "oak" else 0.25)):
        continue
    i = len(town_trees)
    if kind == "oak":
        oak(f"SM_Tree_Oak_Town_{i:02d}", (x, y, 0), h)
    elif kind == "pine":
        pine(f"SM_Tree_Pine_Town_{i:02d}", (x, y, 0), h, h * 0.22)
    else:
        dead_tree(f"SM_Tree_Dead_Town_{i:02d}", (x, y, 0), h, s=0.9)
    town_trees.append((x, y))

random.seed("pachari-town:bushes")
for attempt in range(4000):
    if len(town_bushes) >= TOWN_BUSHES:
        break
    x, y = random.uniform(vx0, vx1), random.uniform(vy0, vy1 + 1)
    c = clearing_at(x, y)
    hugs_a_wall = near_plot(x, y, 1.4) and not near_plot(x, y, 0.0)
    if c < 0.35 or path_at(x, y) > 0.3 or near_door(x, y, 1.4) or near_plot(x, y, 0.0):
        continue
    if not (hugs_a_wall or c < 0.8):
        continue
    if not (spaced(x, y, town_bushes, 0.9) and spaced(x, y, town_trees, 0.8)):
        continue
    bush(f"SM_Bush_{len(town_bushes):02d}", (x, y, 0), random.uniform(0.5, 0.9))
    town_bushes.append((x, y))

random.seed("pachari-town:stumps")
for attempt in range(4000):
    if len(town_stumps) >= TOWN_STUMPS:
        break
    x, y = random.uniform(vx0 + 0.5, vx1 - 0.5), random.uniform(vy0 + 0.5, vy1)
    if clearing_at(x, y) < 0.45 or path_at(x, y) > 0.35 or near_plot(x, y, 0.4) or near_door(x, y, 1.4):
        continue
    if not spaced(x, y, town_trees + town_bushes + town_stumps, 1.2):
        continue
    stump(f"SM_Tree_Stump_{len(town_stumps):02d}", (x, y, 0))
    town_stumps.append((x, y))


# --------------------------------------------------------------------------- lights and world
def light(name, kind, energy, color, rot):
    data = bpy.data.lights.new(name, kind)
    data.energy = energy
    data.color = color
    data.angle = math.radians(1.5)
    obj = bpy.data.objects.new(name, data)
    obj.location = (0, 0, 20)
    obj.rotation_euler = tuple(math.radians(a) for a in rot)
    COL_LIGHTS.objects.link(obj)
    return obj


# Low key and cold: a pale moon from behind on the left, and a faint sky fill from the front so
# the building fronts are not lost in black. A wide moonbeam through a break in the clouds lights
# the town itself; outside it the forest falls away into the dark.
LGT_MOON = light("LGT_Key_Moon", "SUN", 1.5, (0.7, 0.76, 1.0), (52, 0, 208))
LGT_FILL = light("LGT_Fill_Sky", "SUN", 0.45, (0.55, 0.62, 0.9), (68, 0, -12))
# The fill casts no shadows: from the front and low, they would run long and up the picture, over
# the buildings behind (each building is drawn as its own layer in the game, so a shadow can only
# fall on the backdrop, and it is the moon's, down and to the right, towards the viewer).
LGT_FILL.data.use_shadow = False
town_mid = Vector((sum(p["plan"]["at"][0] for p in town) / len(town),
                   sum(p["plan"]["at"][1] for p in town) / len(town), 0))
beam = bpy.data.lights.new("LGT_Spot_Moonbeam", "SPOT")
beam.energy = 17000
beam.color = (0.8, 0.85, 1.0)
beam.spot_size = math.radians(54)
beam.spot_blend = 0.75
beam.shadow_soft_size = 0.5
LGT_BEAM = bpy.data.objects.new("LGT_Spot_Moonbeam", beam)
LGT_BEAM.location = (town_mid.x - 9, town_mid.y + 9, 30)
LGT_BEAM.rotation_euler = (town_mid + Vector((0.5, -0.3, 0)) - LGT_BEAM.location).to_track_quat("-Z", "Y").to_euler()
COL_LIGHTS.objects.link(LGT_BEAM)

world = bpy.data.worlds.new("WLD_Night")
world.use_nodes = True
bg = world.node_tree.nodes["Background"]
bg.inputs["Color"].default_value = (0.008, 0.01, 0.016, 1)
world.color = (0.02, 0.02, 0.03)   # the plan map's background (Workbench)
scene.world = world

# --------------------------------------------------------------------------- render settings
EEVEE = None
for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
    try:
        scene.render.engine = engine
        EEVEE = engine
        break
    except TypeError:
        pass
scene.render.resolution_percentage = 100
scene.render.film_transparent = False
scene.render.filter_size = 0.0          # no AA blur: crisp texels
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.view_settings.view_transform = "AgX"
scene.view_settings.look = "None"
scene.eevee.taa_render_samples = 32

# --------------------------------------------------------------------------- pixel post-process
BAYER4 = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0 - 0.5


def quantize(path, palette=PALETTE_RGB, dither=0.03):
    """Snap every pixel to the palette with an ordered (Bayer) dither; fully opaque."""
    img = bpy.data.images.load(path, check_existing=False)
    img.colorspace_settings.name = "Non-Color"  # raw sRGB bytes, no conversion
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    ys, xs = np.mgrid[0:h, 0:w]
    bayer = BAYER4[ys % 4, xs % 4]
    disp = np.clip(px[..., :3], 0, 1) + bayer[..., None] * dither
    d = ((disp[..., None, :] - palette[None, None, :, :]) ** 2).sum(-1)
    out = np.dstack([palette[d.argmin(-1)], np.ones((h, w))]).astype(np.float32)
    return img, out


def to_ui(p):
    v = world_to_camera_view(scene, cam, Vector(p))
    return [round(v.x, 4), round(1 - v.y, 4)]


# Eyes in the dark between the trees: pairs of dim amber pixels, stamped after quantizing so each
# eye is exactly one texel. Each pair goes in the darkest spot of the forest near its target
# (0-1 image coordinates, top-left origin), so it always glints out of deep shadow.
EYE_TARGETS = [(0.04, 0.2), (0.95, 0.28), (0.06, 0.7), (0.94, 0.66), (0.3, 0.05), (0.72, 0.06),
               (0.03, 0.9), (0.97, 0.86), (0.2, 0.94), (0.82, 0.95)]   # the dark forest at the edges
EYE_COLOUR = np.array(hexrgb("#e0923a"))


def stamp_eyes(out, avoid=None):
    """Stamp the eyes into `out` (bottom-up rows, as Blender stores images); never where `avoid`
    (top-down, the texels a building may ever cover) is set."""
    h, w = out.shape[:2]
    lum = out[::-1, :, :3].sum(-1)          # top-down rows
    placed = []
    for tu, tv in EYE_TARGETS:
        cx, cy = int(tu * w), int(tv * h)
        best = None
        for y in range(max(2, cy - 12), min(h - 2, cy + 13)):
            for x in range(max(2, cx - 16), min(w - 4, cx + 17)):
                if avoid is not None and avoid[y - 2:y + 3, x - 2:x + 5].any():
                    continue
                dark = lum[y - 2:y + 3, x - 2:x + 5].max()
                if best is None or dark < best[0]:
                    best = (dark, x, y)
        if best is None or best[0] > 0.3:   # nowhere dark enough: no eyes here
            continue
        _, x, y = best
        row = h - 1 - y                     # image rows are bottom-up
        out[row, x, :3] = EYE_COLOUR
        out[row, x + 2, :3] = EYE_COLOUR
        placed.append([x, y])
    return placed


# --------------------------------------------------------------------------- the plan map
def plan_bar(name, a, b, width, color, z):
    a, b = Vector(a), Vector(b)
    d = b - a
    o = box(None, name, (d.length + width, width, 0.02), ((a.x + b.x) / 2, (a.y + b.y) / 2, z), MAT_HOLE,
            rot=(0, 0, math.degrees(math.atan2(d.y, d.x))), col=COL_PLAN)
    o.color = (*color, 1)
    return o


def plan_text(body, x, y, size, color, z=14.0, align="CENTER"):
    cu = bpy.data.curves.new(f"TXT_Plan_{body}", "FONT")
    cu.body = body
    cu.size = size
    cu.align_x = align
    cu.align_y = "CENTER"
    ob = bpy.data.objects.new(f"TXT_Plan_{body}", cu)
    ob.location = (x, y, z)
    ob.color = (*color, 1)
    COL_PLAN.objects.link(ob)
    return ob


PLAN_X0, PLAN_X1 = -22, 22
PLAN_Y0, PLAN_Y1 = -16, 18
for gx in range(PLAN_X0, PLAN_X1 + 1, 2):
    plan_bar(f"PLN_Grid_X{gx}", (gx, PLAN_Y0), (gx, PLAN_Y1), 0.05 if gx % 10 else 0.12, (0.3, 0.32, 0.4), 11)
    if gx % 4 == 0:
        plan_text(str(gx), gx, PLAN_Y0 + 0.7, 0.7, (0.75, 0.77, 0.85))
for gy in range(PLAN_Y0, PLAN_Y1 + 1, 2):
    plan_bar(f"PLN_Grid_Y{gy}", (PLAN_X0, gy), (PLAN_X1, gy), 0.05 if gy % 10 else 0.12, (0.3, 0.32, 0.4), 11)
    if gy % 4 == 0:
        plan_text(str(gy), PLAN_X0 + 0.9, gy, 0.7, (0.75, 0.77, 0.85))
for k, (a, b) in enumerate([((vx0, vy0), (vx1, vy0)), ((vx1, vy0), (vx1, vy1)), ((vx1, vy1), (vx0, vy1)),
                            ((vx0, vy1), (vx0, vy0))]):
    plan_bar(f"PLN_View_{k}", a, b, 0.16, (0.9, 0.25, 0.2), 12.5)
plan_text("ground the game shows (tall things near the top edge reach higher)", vx0 + 0.4, vy1 - 0.7, 0.55,
          (0.95, 0.45, 0.4), align="LEFT")
plan_text("TOWN PLAN   x to the right, y away from the camera, one square = 2 m", PLAN_X0 + 0.6,
          PLAN_Y1 - 0.9, 0.85, (1, 1, 1), align="LEFT")
for plot in PLOTS:
    cx, cy = plot["plan"]["at"]
    hw, hd = plot["size"][0] / 2, plot["size"][1] / 2
    rot = Matrix.Rotation(plot["turn"], 2)
    corners = [Vector((cx, cy)) + rot @ Vector(c) for c in ((-hw, -hd), (hw, -hd), (hw, hd), (-hw, hd))]
    colour = (0.95, 0.78, 0.3) if plot["plan"].get("name") else (0.55, 0.75, 0.9)
    for k in range(4):
        plan_bar(f"PLN_Plot_{plot['plan']['id']}_{k}", corners[k], corners[(k + 1) % 4], 0.1, colour, 12)
    plan_text(plot["plan"]["id"], cx, cy, 0.75, (1, 1, 1))
    if plot["door"] is not None:
        plan_text("door", plot["door"].x, plot["door"].y - 0.5, 0.45, colour)
for o in COL_PLAN.objects:
    o.hide_render = True

plan_cam_data = bpy.data.cameras.new("CAM_Town_Plan")
plan_cam_data.type = "ORTHO"
plan_cam_data.ortho_scale = PLAN_X1 - PLAN_X0
plan_cam_data.clip_end = 200
plan_cam = bpy.data.objects.new("CAM_Town_Plan", plan_cam_data)
COL_CAMS.objects.link(plan_cam)
plan_cam.location = ((PLAN_X0 + PLAN_X1) / 2, (PLAN_Y0 + PLAN_Y1) / 2, 60)
PLAN_COLOURS = {COL_ENV: (0.07, 0.08, 0.1), COL_RUINS: (0.62, 0.62, 0.66), COL_PROPS: (0.45, 0.47, 0.52),
                COL_FOREST: (0.1, 0.2, 0.11)}


def render_plan(path):
    """town_plan.png: the plan from straight above, flat colours, grid, ids and footprints."""
    for col, colour in PLAN_COLOURS.items():
        for o in col.objects:
            o.color = (*colour, 1)
    for o in COL_PLAN.objects:
        o.hide_render = False
    scene.render.engine = "BLENDER_WORKBENCH"
    shading = scene.display.shading
    shading.light = "FLAT"
    shading.color_type = "OBJECT"
    scene.camera = plan_cam
    scene.render.resolution_x, scene.render.resolution_y = 1320, 1020
    scene.render.filter_size = 1.5
    scene.view_settings.view_transform = "Standard"
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    # back to the backdrop set-up
    for o in COL_PLAN.objects:
        o.hide_render = True
    scene.render.engine = EEVEE
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = RES
    scene.render.filter_size = 0.0
    scene.view_settings.view_transform = "AgX"


# --------------------------------------------------------------------------- layers: backdrop and buildings
# The game draws the town in layers: the backdrop (ground, forest and scenery, no buildings), then
# every building at its current level, farthest first. Each building at each level is rendered in
# place over the backdrop; its sprite is every texel that changed (the building, its shadow and its
# lamplight on the ground), so laid over the backdrop it looks exactly like that render. With it go
# an outline (one texel round the building itself, white, tinted by the game on hover) and a mask
# of the texels the building covers, so the game can tell exactly when the pointer is over it.
BUILDING_PLOTS = [p for p in PLOTS if p["building"]]
ORDER = sorted(BUILDING_PLOTS, key=lambda p: -p["plan"]["at"][1])   # farthest (highest y) first
BUILDINGS_OUT = os.path.join(OUT, "Buildings")


def building_objects(plot):
    return list(plot["root"].children_recursive)


def set_level(plot, level):
    """Rebuild a building at `level`; its random details are seeded from its id and the level."""
    objs = building_objects(plot)
    datas = {o.data for o in objs if o.data is not None}
    for o in objs:
        bpy.data.objects.remove(o, do_unlink=True)
    for d in datas:
        if d.users == 0:
            (bpy.data.lights if isinstance(d, bpy.types.Light) else bpy.data.meshes).remove(d)
    random.seed(f"pachari-town:{plot['plan']['id']}:{level}")
    BUILDING_KINDS[plot["plan"]["kind"]](plot["root"], pascal(plot["plan"]["id"]), level, **plot["opts"])
    plot["level"] = level


def show_buildings(visible):
    for p in BUILDING_PLOTS:
        for o in building_objects(p):
            o.hide_render = p not in visible


def render_quantized(path):
    """Render and snap to the palette: the texels top-down, (H, W, 3), and the render as it came
    out, before the palette."""
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img, out = quantize(path)
    w, h = img.size
    raw = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1, :, :3].copy()
    bpy.data.images.remove(img)
    return out[::-1, :, :3].copy(), raw


def render_mask(plot, path):
    """The texels a building itself covers (not its shadow): everything else is held out, so a
    tree standing in front of it cuts it out just as it does in the picture."""
    mine = set(building_objects(plot))
    held = [o for o in scene.objects if o.type == "MESH" and not o.hide_render and o not in mine]
    for o in held:
        o.is_holdout = True
    samples = scene.eevee.taa_render_samples
    scene.render.film_transparent = True
    scene.eevee.taa_render_samples = 1
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    for o in held:
        o.is_holdout = False
    scene.render.film_transparent = False
    scene.eevee.taa_render_samples = samples
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    alpha = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1, :, 3]
    bpy.data.images.remove(img)
    return alpha > 0.5


def grow(m):
    out = m.copy()
    out[1:, :] |= m[:-1, :]
    out[:-1, :] |= m[1:, :]
    out[:, 1:] |= m[:, :-1]
    out[:, :-1] |= m[:, 1:]
    return out


def make_sprite(bg, full, mask, bg_raw, full_raw, reach=72, real=0.012):
    """Crop what a building adds to the backdrop: the texels it covers, and the texels near it
    that it really changed: its shadow (falling down and to the right) and its lamplight (a lamp
    reaches 3.5 m at most, well inside `reach`). Adding a building also nudges the render a hair
    everywhere (EEVEE's screen-space light), which the palette turns into a scatter of flipped
    texels; those are left out, or they would paint bits of the backdrop over other buildings."""
    ys, xs = np.nonzero(mask)
    if len(xs) == 0:
        return None
    near = np.zeros_like(mask)
    near[max(0, ys.min() - reach):ys.max() + reach, max(0, xs.min() - reach):xs.max() + reach] = True
    moved = np.abs(full_raw - bg_raw).max(-1) > real
    moved = grow(grow(moved))       # a dithered shadow's edge, where the texel only just flipped
    keep = mask | (np.any(np.abs(full - bg) > 1e-4, axis=-1) & moved & near)
    outline = grow(mask) & ~mask
    ys, xs = np.nonzero(keep | outline)
    x0, x1, y0, y1 = int(xs.min()), int(xs.max()) + 1, int(ys.min()), int(ys.max()) + 1
    return dict(rect=[x0, y0, x1 - x0, y1 - y0], keep=keep[y0:y1, x0:x1], outline=outline[y0:y1, x0:x1],
                mask=mask[y0:y1, x0:x1], rgb=full[y0:y1, x0:x1])


def mask_runs(mask):
    """The mask as runs, flat for JsonUtility: row, first column, length, row, ..."""
    out = []
    for row in range(mask.shape[0]):
        d = np.diff(np.concatenate([[0], mask[row].astype(np.int8), [0]]))
        for s, e in zip(np.nonzero(d == 1)[0], np.nonzero(d == -1)[0]):
            out += [row, int(s), int(e - s)]
    return out


def save_rgba(path, rgba):
    """Write a top-down (H, W, 4) array as a PNG."""
    h, w = rgba.shape[:2]
    img = bpy.data.images.new("IMG_Town_Out", w, h, alpha=True)
    img.pixels.foreach_set(np.ascontiguousarray(rgba[::-1], dtype=np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def composite(bg, sprites, levels):
    """The town as the game draws it: the backdrop, then each building at levels[id]."""
    out = bg.copy()
    for p in ORDER:
        s = sprites.get((p["plan"]["id"], levels[p["plan"]["id"]]))
        if s is None:
            continue
        x, y, w, h = s["rect"]
        region = out[y:y + h, x:x + w]
        region[s["keep"]] = s["rgb"][s["keep"]]
    return out


def level_sheet(fulls, sprites, plots, scale=2, pad=4):
    """Every building at every level, a row each (levels 0..5 left to right), cut from the
    renders: the quickest way to see the whole upgrade path."""
    rows = []
    for p in plots:
        pid = p["plan"]["id"]
        rects = [sprites[(pid, L)]["rect"] for L in range(MAX_LEVEL + 1) if (pid, L) in sprites]
        x0 = max(0, min(r[0] for r in rects) - pad)
        y0 = max(0, min(r[1] for r in rects) - pad)
        x1 = min(RES[0], max(r[0] + r[2] for r in rects) + pad)
        y1 = min(RES[1], max(r[1] + r[3] for r in rects) + pad)
        cells = [fulls[(pid, L)][y0:y1, x0:x1] for L in range(MAX_LEVEL + 1)]
        gap = np.full((y1 - y0, 3, 3), 0.25)
        row = np.concatenate(sum(([c, gap] for c in cells), [])[:-1], axis=1)
        rows.append(row)
    width = max(r.shape[1] for r in rows)
    rows = [np.pad(r, ((0, 3), (0, width - r.shape[1]), (0, 0)), constant_values=0.25) for r in rows]
    sheet = np.concatenate(rows, axis=0).repeat(scale, 0).repeat(scale, 1)
    return np.dstack([sheet, np.ones(sheet.shape[:2])])


# --------------------------------------------------------------------------- render and write
# TOWN_SHEET = ["inn", ...] with TOWN_PREVIEW renders only those buildings, every level, into a
# level sheet (quick, for working on a building). TOWN_PREVIEW alone renders everything into the
# preview folder; with neither, everything is written for the game.
import tempfile
outside = [p["plan"]["id"] for p in PLOTS if not p["forest"] and not in_view((*p["plan"]["at"], 0), margin=-0.02)]
SHEET = globals().get("TOWN_SHEET") if PREVIEW else None
work = os.path.dirname(PREVIEW) if PREVIEW else tempfile.mkdtemp(prefix="pachari-town-")
targets = [p for p in BUILDING_PLOTS if p["plan"]["id"] in SHEET] if SHEET else BUILDING_PLOTS
if not SHEET:   # the plan map shows every building at its grandest: the room each one needs
    render_plan(os.path.splitext(PREVIEW)[0] + "_plan.png" if PREVIEW
                else os.path.join(REPO, "Art", "Town", "town_plan.png"))

show_buildings([])
bg, bg_raw = render_quantized(os.path.join(work, "layer_bg.png"))
sprites, fulls = {}, {}
for p in targets:
    for level in range(MAX_LEVEL + 1):
        set_level(p, level)
        show_buildings([p])
        tag_ = f"{p['plan']['id']}_{level}"
        full, full_raw = render_quantized(os.path.join(work, f"layer_{tag_}.png"))
        mask = render_mask(p, os.path.join(work, f"layer_{tag_}_mask.png"))
        fulls[(p["plan"]["id"], level)] = full
        sprites[(p["plan"]["id"], level)] = make_sprite(bg, full, mask, bg_raw, full_raw)
        if globals().get("TOWN_DEBUG") is not None:   # a dict to collect the raw renders in
            TOWN_DEBUG[(p["plan"]["id"], level)] = (full_raw, mask)
    show_buildings([])

if SHEET:
    save_rgba(PREVIEW, level_sheet(fulls, sprites, targets))
    result = {"sheet": PREVIEW, "buildings": [p["plan"]["id"] for p in targets],
              "rects": {f"{k[0]}_{k[1]}": v["rect"] for k, v in sprites.items() if v}}
else:
    # Eyes in the dark of the forest, never on a building at any level (a shadow may hide them).
    covered = np.zeros(bg.shape[:2], dtype=bool)
    for s in sprites.values():
        if s:
            x, y, w, h = s["rect"]
            covered[y:y + h, x:x + w] |= grow(grow(s["mask"]))
    bg_out = np.dstack([bg, np.ones(bg.shape[:2])])[::-1].copy()     # bottom-up, for stamp_eyes
    eyes = stamp_eyes(bg_out, avoid=covered)
    bg_eyes = bg_out[::-1, :, :3]
    start = {p["plan"]["id"]: p["plan"].get("start", 0) for p in BUILDING_PLOTS}
    sheet = level_sheet(fulls, sprites, ORDER)
    if PREVIEW:
        stem = os.path.splitext(PREVIEW)[0]
        save_rgba(PREVIEW, np.dstack([composite(bg_eyes, sprites, start), np.ones(bg.shape[:2])]))
        for L in (3, 5):
            save_rgba(f"{stem}_all{L}.png",
                      np.dstack([composite(bg_eyes, sprites, {k: L for k in start}), np.ones(bg.shape[:2])]))
        save_rgba(f"{stem}_levels.png", sheet)
        result = {"preview": PREVIEW, "trees": len(trees), "eyes": eyes, "outside_view": outside}
    else:
        os.makedirs(BUILDINGS_OUT, exist_ok=True)
        save_rgba(os.path.join(OUT, "town_bg.png"), np.dstack([bg_eyes, np.ones(bg.shape[:2])]))
        save_rgba(os.path.join(REPO, "Art", "Town", "town_levels.png"), sheet)
        written = set()
        buildings = []
        for order, p in enumerate(ORDER):
            pid = p["plan"]["id"]
            levels = []
            for level in range(MAX_LEVEL + 1):
                s = sprites[(pid, level)]
                name = f"town_{pid}_{level}"
                rgba = np.dstack([s["rgb"], s["keep"].astype(np.float32)])
                rgba[~s["keep"], :3] = 0
                save_rgba(os.path.join(BUILDINGS_OUT, name + ".png"), rgba)
                line = np.zeros(s["outline"].shape + (4,), dtype=np.float32)
                line[s["outline"]] = 1.0
                save_rgba(os.path.join(BUILDINGS_OUT, name + "_outline.png"), line)
                written |= {name + ".png", name + "_outline.png"}
                levels.append({"level": level, "rect": s["rect"], "mask": mask_runs(s["mask"])})
            buildings.append({"id": pid, "name": p["plan"]["name"], "kind": p["plan"]["kind"],
                              "start": start[pid], "order": order, "pos": to_ui(p["root"].location),
                              "levels": levels})
        # Sprites from buildings that are no longer in the plan go, with their .meta files.
        for f in os.listdir(BUILDINGS_OUT):
            base = f[:-5] if f.endswith(".meta") else f
            if base.startswith("town_") and base.endswith(".png") and base not in written:
                os.remove(os.path.join(BUILDINGS_OUT, f))
        layout = {"image": list(RES), "buildings": buildings, "eyes": eyes}
        with open(os.path.join(OUT, "town_layout.json"), "w") as f:
            json.dump(layout, f, separators=(",", ":"))
        # The saved scene shows the town as a new game starts it.
        for p in BUILDING_PLOTS:
            set_level(p, start[p["plan"]["id"]])
        show_buildings(BUILDING_PLOTS)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(REPO, "Art", "Town", "town.blend"))
        if os.path.exists(os.path.join(REPO, "Art", "Town", "town.blend1")):
            os.remove(os.path.join(REPO, "Art", "Town", "town.blend1"))
        result = {"buildings": len(buildings), "sprites": len(written), "trees": len(trees),
                  "town": [len(town_trees), len(town_bushes), len(town_stumps)], "eyes": len(eyes),
                  "outside_view": outside}
