"""The town's buildings, each in six states. build_town.py runs this file in its own namespace,
so the helpers (wall, roof, rafters, opening, box, cyl, rubble, bush, footprint) and materials it
defines are used here directly.

Every building kind is build_<kind>(root, prefix, level) in BUILDING_KINDS: it models the building
at that level around its origin, front facing -y (towards the camera), and returns its footprint,
which is the same at every level. The levels:
  0 Destroyed   rubble, wall stubs and charred beams; not usable
  1 Run down    the walls up but broken, the roof mostly open, windows dark or boarded up
  2 Patched up  the walls whole, the roof patched with one hole left, scaffolding, a light inside
  3 Restored    sound and kept up: a whole roof, lit windows, a sign saying what it is
  4 Fine        a better roof, timber framing, painted shutters, flower boxes, lanterns, banners
  5 Grand       its own grand addition (a tower, a wing, a spire, a balcony...), a gilded sign
Most buildings are one or two halls (hall()) plus the things that make them what they are.
A new kind: write build_<kind>(r, prefix, level) using hall() and the props below, add it to
BUILDING_KINDS, put it in TOWN_PLAN, and add its id to the game's TownCatalog.cs.
"""

MAX_LEVEL = 5
LEVEL_NAMES = ["Destroyed", "Run down", "Patched up", "Restored", "Fine", "Grand"]


# --------------------------------------------------------------------------- materials for upkeep
def mat_glow(name, color, strength):
    """Light from inside: a lit window, a lantern flame, forge coals."""
    m, nt, bsdf = node_mat(name)
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Emission Color"].default_value = (*color, 1)
    bsdf.inputs["Emission Strength"].default_value = strength
    return m


MAT_GLOW = mat_glow("MAT_Window_Glow", P["#e0923a"], 3.0)
MAT_GLOW_DIM = mat_glow("MAT_Window_Glow_Dim", P["#b3561f"], 1.2)
MAT_FLAME = mat_glow("MAT_Lantern_Flame", P["#f5cf78"], 6.0)
MAT_EMBER = mat_glow("MAT_Forge_Ember", P["#b3561f"], 2.5)
MAT_CHAR = mat_noise("MAT_Wood_Charred", [(0.0, P["#0b0c12"]), (0.5, P["#1a1714"])], scale=7, bump=0.6)
MAT_PAINT = mat_noise("MAT_Wood_Painted_Red", [(0.0, P["#4a2418"]), (0.5, P["#6e2416"])], scale=6, bump=0.3)
MAT_CLOTH = mat_noise("MAT_Cloth_Red", [(0.0, P["#6e2416"]), (0.5, P["#7a3a1e"])], scale=5, bump=0.3)
MAT_CLOTH_GOLD = mat_noise("MAT_Cloth_Gold", [(0.0, P["#9c5a32"]), (0.5, P["#b3561f"])], scale=5, bump=0.3)
MAT_GOLD = mat_noise("MAT_Metal_Gold", [(0.0, P["#b3561f"]), (0.45, P["#e0923a"])], scale=9, bump=0.2)
MAT_BREAD = mat_noise("MAT_Bread_Crust", [(0.0, P["#74503a"]), (0.5, P["#9c5a32"])], scale=8, bump=0.4)
MAT_SACK = mat_noise("MAT_Cloth_Sacking", [(0.0, P["#3a3026"]), (0.5, P["#4f4438"])], scale=7, bump=0.4)
MAT_FLOWER = mat_flat("MAT_Flowers", P["#b3561f"])
# From above, the roofs are most of what shows, so they carry the levels: moss-grown and broken
# (1-3, what each building had), clean new slate (4), red clay tiles with gilded finials (5).
MAT_SLATE_FINE = mat_noise("MAT_Roof_Slate_Clean", [(0.0, P["#1e212d"]), (0.4, P["#2c3040"]), (0.6, P["#414659"])],
                           scale=6, bump=0.6, rows=(1.6, 0.55))
MAT_TILE = mat_noise("MAT_Roof_Tile_Clay", [(0.0, P["#4a2418"]), (0.4, P["#6e2416"]), (0.6, P["#7a3a1e"])],
                     scale=6, bump=0.6, rows=(1.8, 0.55))
ROOFS.update({"slate_fine": MAT_SLATE_FINE, "tile": MAT_TILE})
FINE_ROOF = {"slate": "slate_fine", "thatch": "slate_fine"}


def group(parent, name, at=(0.0, 0.0), turn=0.0, z=0.0):
    """An empty to build one part of a building around (a hall, a tower, a stall)."""
    e = bpy.data.objects.new(name, None)
    COL_RUINS.objects.link(e)
    e.parent = parent
    e.location = (at[0], at[1], z)
    e.rotation_euler = (0, 0, math.radians(turn))
    return e


# --------------------------------------------------------------------------- small props
def lamp(parent, name, loc, energy=30.0):
    """A lantern on a wall bracket, with a real (small) light so it pools on the ground."""
    x, y, z = loc
    box(parent, f"{name}_Bracket", (0.06, 0.34, 0.06), (x, y + 0.17, z + 0.2), MAT_IRON)
    box(parent, f"{name}_Cap", (0.24, 0.24, 0.06), (x, y, z + 0.17), MAT_IRON)
    box(parent, f"{name}_Base", (0.22, 0.22, 0.05), (x, y, z - 0.15), MAT_IRON)
    box(parent, f"{name}_Flame", (0.15, 0.15, 0.26), (x, y, z), MAT_FLAME)
    data = bpy.data.lights.new(f"LGT_{name}", "POINT")
    data.energy = energy
    data.color = (1.0, 0.62, 0.3)
    data.shadow_soft_size = 0.05
    data.use_custom_distance = True   # its light stays near the building (and in its sprite)
    data.cutoff_distance = 3.5
    obj = bpy.data.objects.new(f"LGT_{name}", data)
    COL_RUINS.objects.link(obj)
    obj.parent = parent
    obj.location = (x, y - 0.3, z)
    return obj


def glow_light(parent, name, loc, energy=40.0, color=(1.0, 0.5, 0.2)):
    data = bpy.data.lights.new(f"LGT_{name}", "POINT")
    data.energy = energy
    data.color = color
    data.shadow_soft_size = 0.2
    data.use_custom_distance = True
    data.cutoff_distance = 3.5
    obj = bpy.data.objects.new(f"LGT_{name}", data)
    COL_RUINS.objects.link(obj)
    obj.parent = parent
    obj.location = loc
    return obj


def banner(parent, name, x, y, z_top, length=1.3, width=0.5, gold=False):
    """A long cloth banner hanging flat against a wall from an iron rod."""
    box(parent, f"{name}_Rod", (width + 0.2, 0.06, 0.06), (x, y - 0.06, z_top), MAT_IRON)
    box(parent, f"{name}_Cloth", (width, 0.04, length), (x, y - 0.09, z_top - length / 2 - 0.04),
        MAT_CLOTH_GOLD if gold else MAT_CLOTH)
    box(parent, f"{name}_Hem", (width, 0.05, 0.14), (x, y - 0.12, z_top - length + 0.03),
        MAT_CLOTH if gold else MAT_GOLD)


def flag(parent, name, base, height=2.2):
    """A flagpole with a pennant, for the grandest buildings."""
    x, y, z = base
    cyl(parent, f"{name}_Pole", 0.04, height, (x, y, z + height / 2), MAT_TIMBER, segs=6)
    box(parent, f"{name}_Cloth", (1.0, 0.04, 0.55), (x + 0.52, y, z + height - 0.36), MAT_CLOTH, rot=(0, 4, 0))
    cyl(parent, f"{name}_Knob", 0.07, 0.1, (x, y, z + height + 0.03), MAT_GOLD, segs=6)


def flower_box(parent, name, x, z, y, w):
    box(parent, f"{name}_Box", (w + 0.1, 0.24, 0.16), (x, y - 0.12, z), MAT_PLANK)
    for k in range(3):
        bush(f"{name}_Leaves{k}", (x + (k - 1) * w * 0.33, y - 0.14, z + 0.02), 0.3, parent=parent)
    for k in range(4):
        box(parent, f"{name}_Bloom{k}", (0.07, 0.07, 0.07),
            (x + random.uniform(-w / 2, w / 2), y - 0.2, z + 0.17), MAT_FLOWER)


def barrel(parent, name, x, y, tipped=False, turn=0.0):
    rot = (90, 0, turn) if tipped else (0, 0, turn)
    z = 0.3 if tipped else 0.4
    cyl(parent, f"{name}", 0.3, 0.8, (x, y, z), MAT_PLANK, rot=rot)
    for k, off in enumerate((-0.24, 0.24)):
        if tipped:
            d = Vector((0, off, 0))
            d.rotate(Euler((0, 0, math.radians(turn))))
            cyl(parent, f"{name}_Hoop{k}", 0.315, 0.06, (x + d.x, y + d.y, z), MAT_IRON, rot=rot)
        else:
            cyl(parent, f"{name}_Hoop{k}", 0.315, 0.06, (x, y, z + off), MAT_IRON, rot=rot)


def crate(parent, name, x, y, s=0.55, z=0.0, turn=0.0):
    box(parent, name, (s, s, s), (x, y, z + s / 2), MAT_PLANK, rot=(0, 0, turn))


def sacks(parent, name, x, y, n=2):
    for k in range(n):
        bm = bmesh.new()
        m = (Matrix.Translation((x + k * 0.42, y + random.uniform(-0.08, 0.08), 0.26))
             @ Matrix.Diagonal((0.24, 0.2, 0.3, 1)))
        tag(bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0, matrix=m), 0)
        mesh_obj(f"{name}{k}", bm, [MAT_SACK], COL_RUINS, parent)


def debris(parent, name, c, radius=0.75, planks=2):
    rubble(parent, name, c, radius, 10, height=0.4, planks=planks)


def charred(parent, name, x, y, n=3, spread=1.2):
    for k in range(n):
        box(parent, f"{name}{k}", (random.uniform(1.3, 2.4), 0.16, 0.16),
            (x + random.uniform(-spread, spread), y + random.uniform(-spread * 0.6, spread * 0.6),
             random.uniform(0.25, 0.6)), MAT_CHAR,
            rot=(random.uniform(-12, 12), random.uniform(-32, 32), random.uniform(0, 180)))


def scaffold(parent, name, x0, x1, y, h):
    """Repair scaffolding: two poles, a plank deck, a brace and a ladder."""
    for k, x in enumerate((x0, x1)):
        box(parent, f"{name}_Pole{k}", (0.1, 0.1, h + 0.4), (x, y, (h + 0.4) / 2), MAT_TIMBER)
    box(parent, f"{name}_Deck", (x1 - x0 + 0.3, 0.5, 0.08), ((x0 + x1) / 2, y + 0.15, h * 0.62), MAT_PLANK)
    span = math.hypot(x1 - x0, h * 0.55)
    box(parent, f"{name}_Brace", (span, 0.06, 0.08), ((x0 + x1) / 2, y - 0.02, h * 0.32), MAT_TIMBER,
        rot=(0, -math.degrees(math.atan2(h * 0.55, x1 - x0)), 0))
    lx = x1 + 0.35
    for k, dx in enumerate((-0.17, 0.17)):
        box(parent, f"{name}_Rail{k}", (0.06, 0.06, h * 0.75), (lx + dx, y - 0.25, h * 0.36), MAT_PLANK,
            rot=(-14, 0, 0))
    for k in range(4):
        z = 0.3 + k * h * 0.16
        box(parent, f"{name}_Rung{k}", (0.36, 0.05, 0.05), (lx, y - 0.32 + z * 0.24, z), MAT_PLANK)


def lumber(parent, name, x, y, n=5):
    for k in range(n):
        box(parent, f"{name}{k}", (1.6, 0.22, 0.08), (x, y + (k % 2) * 0.05, 0.05 + k * 0.08), MAT_PLANK,
            rot=(0, 0, random.uniform(-6, 6) + (90 if k % 3 == 2 else 0)))


def bench(parent, name, x, y, length=1.4, turn=0.0):
    box(parent, f"{name}_Seat", (length, 0.34, 0.06), (x, y, 0.45), MAT_PLANK, rot=(0, 0, turn))
    for k, dx in enumerate((-length / 2 + 0.15, length / 2 - 0.15)):
        d = Vector((dx, 0, 0))
        d.rotate(Euler((0, 0, math.radians(turn))))
        box(parent, f"{name}_Leg{k}", (0.08, 0.28, 0.42), (x + d.x, y + d.y, 0.21), MAT_TIMBER, rot=(0, 0, turn))


def table_set(parent, name, x, y):
    box(parent, f"{name}_Top", (1.3, 0.7, 0.08), (x, y, 0.76), MAT_PLANK)
    for k, dx in enumerate((-0.5, 0.5)):
        box(parent, f"{name}_Leg{k}", (0.1, 0.5, 0.72), (x + dx, y, 0.36), MAT_TIMBER)
    bench(parent, f"{name}_BenchA", x, y - 0.62, 1.3)
    bench(parent, f"{name}_BenchB", x, y + 0.62, 1.3)
    for k in range(2):
        cyl(parent, f"{name}_Mug{k}", 0.06, 0.14, (x - 0.3 + k * 0.5, y - 0.1, 0.87), MAT_GOLD, segs=6)


# --------------------------------------------------------------------------- signs
def sign_icon(parent, name, icon, x, y, z):
    """What the trade is, on the sign board's face: big enough to be a few texels."""
    if icon == "mug":
        cyl(parent, f"{name}_Mug", 0.13, 0.26, (x, y, z), MAT_GOLD, segs=8)
        box(parent, f"{name}_Handle", (0.07, 0.04, 0.16), (x + 0.16, y, z), MAT_GOLD)
    elif icon == "barrel":
        cyl(parent, f"{name}_Barrel", 0.15, 0.3, (x, y, z), MAT_BREAD, rot=(0, 90, 0), segs=8)
        box(parent, f"{name}_Band", (0.05, 0.05, 0.3), (x, y - 0.01, z), MAT_GOLD)
    elif icon == "book":
        box(parent, f"{name}_Book", (0.34, 0.04, 0.24), (x, y, z), MAT_CLOTH)
        box(parent, f"{name}_Spine", (0.04, 0.05, 0.24), (x, y - 0.01, z), MAT_GOLD)
    elif icon == "anvil":
        box(parent, f"{name}_Anvil", (0.36, 0.04, 0.1), (x, y, z + 0.06), MAT_IRON)
        box(parent, f"{name}_Foot", (0.14, 0.04, 0.16), (x, y, z - 0.06), MAT_IRON)
    elif icon == "potion":
        cyl(parent, f"{name}_Flask", 0.12, 0.04, (x, y, z - 0.03), MAT_CLOTH, rot=(90, 0, 0), segs=8)
        box(parent, f"{name}_Neck", (0.06, 0.04, 0.12), (x, y, z + 0.12), MAT_GOLD)
    elif icon == "bread":
        cyl(parent, f"{name}_Loaf", 0.17, 0.04, (x, y, z), MAT_BREAD, rot=(90, 0, 0), segs=8)
    elif icon == "bell":
        cyl(parent, f"{name}_Bell", 0.15, 0.24, (x, y, z), MAT_GOLD, r2=0.06, segs=8)
    elif icon == "scales":
        box(parent, f"{name}_Beam", (0.36, 0.04, 0.04), (x, y, z + 0.08), MAT_GOLD)
        for s in (-1, 1):
            box(parent, f"{name}_Pan{s}", (0.12, 0.04, 0.05), (x + s * 0.15, y, z - 0.06), MAT_GOLD)
    else:  # "crest"
        box(parent, f"{name}_Shield", (0.28, 0.04, 0.32), (x, y, z), MAT_CLOTH)
        box(parent, f"{name}_Boss", (0.1, 0.05, 0.1), (x, y - 0.01, z), MAT_GOLD)


def hanging_sign(parent, name, level, icon, x, face, z=2.6):
    """The trade sign: down in the dirt at level 1, propped against the wall at 2, hanging from
    its bracket from 3 (painted at 4, gilded at 5)."""
    if level <= 0:
        return
    if level == 1:
        box(parent, f"{name}_Board", (0.8, 0.07, 0.52), (x + 0.3, face - 0.8, 0.05), MAT_PLANK, rot=(84, 0, 20))
        return
    if level == 2:
        box(parent, f"{name}_Board", (0.8, 0.07, 0.52), (x, face - 0.22, 0.32), MAT_PLANK, rot=(-14, 0, 0))
        return
    board = MAT_PLANK if level == 3 else MAT_PAINT
    box(parent, f"{name}_Bracket", (0.07, 0.95, 0.07), (x, face - 0.47, z), MAT_IRON)
    box(parent, f"{name}_Board", (0.82, 0.07, 0.56), (x, face - 0.85, z - 0.42), board)
    if level >= 5:
        box(parent, f"{name}_Frame", (0.92, 0.06, 0.64), (x, face - 0.82, z - 0.42), MAT_GOLD)
    sign_icon(parent, f"{name}_Icon", icon, x, face - 0.9, z - 0.42)


# --------------------------------------------------------------------------- the parts of a hall
def ring(g, n, tag_, z0, hgt, W, D, mat, gable_rise, broken, thick=0.26):
    """Four walls from z0, hgt high; the side walls carry the gables when gable_rise > 0.
    `broken` (0 whole .. 1 badly broken) knocks down the right end and the front's right half."""
    b = broken
    if b:
        front = [hgt, hgt, hgt * (1 - 0.35 * b), hgt * (1 - 0.75 * b)]
        back = [hgt, hgt, hgt * (1 - 0.3 * b)]
        right = [hgt * (1 - 0.5 * b), (hgt + gable_rise) * (1 - 0.6 * b), hgt * (1 - 0.8 * b)]
    else:
        front, back = [hgt, hgt], [hgt, hgt]
        right = [hgt, hgt + gable_rise, hgt] if gable_rise else [hgt, hgt]
    left = [hgt, hgt + gable_rise, hgt] if gable_rise else [hgt, hgt]
    wall(g, n(f"Wall_Front_{tag_}"), -W, W, front, mat, at=-D, thick=thick, z0=z0)
    wall(g, n(f"Wall_Back_{tag_}"), -W, W, back, mat, at=D, thick=thick, z0=z0)
    wall(g, n(f"Wall_Left_{tag_}"), -D, D, left, mat, at=-W, axis="y", thick=thick, z0=z0)
    wall(g, n(f"Wall_Right_{tag_}"), -D, D, right, mat, at=W, axis="y", thick=thick, z0=z0)


def ruin(g, n, W, D, mat, storeys=1, chimney_x=None):
    """Level 0: wall stubs, a heap of rubble, charred beams; a chimney stub if it had one."""
    low = lambda k, top: [round(random.uniform(0.15, top), 2) for _ in range(k)]
    wall(g, n("Stub_Front"), -W, -W * 0.1, low(3, 0.9), mat, at=-D)
    wall(g, n("Stub_Front2"), W * 0.45, W, low(2, 0.6), mat, at=-D)
    wall(g, n("Stub_Back"), -W, W, low(5, 1.2 + 0.4 * storeys), mat, at=D)
    wall(g, n("Stub_Left"), -D, D, low(3, 1.1 + 0.5 * storeys), mat, at=-W, axis="y")
    wall(g, n("Stub_Right"), -D, D * 0.2, low(2, 0.8), mat, at=W, axis="y")
    box(g, n("Floor"), (2 * W - 0.2, 2 * D - 0.2, 0.04), (0, 0, 0.03), MAT_FLOOR)
    rubble(g, n("Rubble"), (0.1, -0.1), min(W, D) * 1.15, int(14 + W * D * 3), height=0.5 + 0.3 * storeys,
           planks=3)
    rubble(g, n("Rubble_Spill"), (W * 0.55, -D - 0.35), 0.7, 8, height=0.3, planks=1)
    charred(g, n("Beam_Charred"), 0, 0, n=2 + storeys, spread=min(W, D))
    if chimney_x is not None:
        hgt = random.uniform(1.1, 2.0)
        box(g, n("Chimney_Stub"), (0.6, 0.6, hgt), (chimney_x, D * 0.35, hgt / 2), MAT_STONE)


def hall_roof(g, n, level, W, D, H, pitch, mat):
    rise = D * math.tan(math.radians(pitch))
    ridge, run, eave = H + rise, D + 0.25, W + 0.3
    if level == 1:      # most of the front slope is gone, the back sags at the right end
        roof(g, n("Roof"), ridge, run, pitch, mat, front=[(-eave, -W * 0.25, 5)],
             back=[(-eave, W * 0.35, 0), (W * 0.35, eave, 14)], thick=0.2)
        xs = [x for x in np.arange(-W * 0.12, W, 0.62)]
        rafters(g, n("Rafter"), xs, ridge, run, pitch, -1, frac=[random.uniform(0.35, 1.0) for _ in xs])
        box(g, n("Ridge"), (W * 1.3, 0.16, 0.16), (-W * 0.35, 0, ridge + 0.02), MAT_TIMBER)
    elif level == 2:    # whole but for one hole; a patch of mismatched boards
        hole = W * 0.35
        roof(g, n("Roof"), ridge, run, pitch, mat, front=[(-eave, hole, 0), (hole + 0.8, eave, 2)],
             back=[(-eave, eave, 0)], thick=0.2)
        rafters(g, n("Rafter"), [hole + 0.4], ridge, run, pitch, -1, frac=[0.85])
        roof(g, n("Roof_Patch"), ridge + 0.03, run * 0.8, pitch, MAT_PLANK, front=[(-W * 0.55, -W * 0.1, 0)],
             back=[], thick=0.26)
        box(g, n("Ridge"), (2 * eave, 0.18, 0.18), (0, 0, ridge + 0.03), MAT_TIMBER)
    else:
        roof(g, n("Roof"), ridge, run, pitch, mat, front=[(-eave, eave, 0)], back=[(-eave, eave, 0)], thick=0.2)
        box(g, n("Ridge"), (2 * eave + 0.1, 0.22, 0.2), (0, 0, ridge + 0.05),
            MAT_STONE if level >= 4 else MAT_TIMBER)
    if level >= 5:      # gilded finials on the gables and a crest of ironwork along the ridge
        for k, x in enumerate((-eave, eave)):
            cyl(g, n(f"Finial{k}"), 0.1, 0.55, (x, 0, ridge + 0.35), MAT_GOLD, r2=0.02, segs=6)
            cyl(g, n(f"Finial{k}_Ball"), 0.12, 0.16, (x, 0, ridge + 0.14), MAT_GOLD, segs=6)
        for k, x in enumerate(np.arange(-eave + 0.5, eave - 0.3, 0.5)):
            box(g, n(f"Crest{k:02d}"), (0.08, 0.06, 0.24), (x, 0, ridge + 0.25), MAT_IRON)
    return ridge


def dormers(g, n, level, xs, D, H, pitch, wall_mat, roof_mat):
    """Lit dormer windows on the front slope, for the finer levels: small shed dormers, a window
    under a flatter roof of their own that runs back into the main one."""
    t = math.tan(math.radians(pitch))
    y_f = -D * 0.5                       # the dormer's face, half way down the slope
    z_b = H + (D - D * 0.5) * t          # where its face meets the roof
    deep, tall = 0.9, 0.62
    for i, x in enumerate(xs):
        box(g, n(f"Dormer{i}"), (0.82, deep, tall + 0.2), (x, y_f + deep / 2, z_b + tall / 2 - 0.1), wall_mat)
        box(g, n(f"Dormer{i}_Glass"), (0.44, 0.05, 0.38), (x, y_f - 0.02, z_b + tall * 0.5), MAT_GLOW)
        box(g, n(f"Dormer{i}_Mullion"), (0.05, 0.06, 0.38), (x, y_f - 0.04, z_b + tall * 0.5), MAT_TIMBER)
        box(g, n(f"Dormer{i}_Roof"), (1.0, deep + 0.35, 0.09), (x, y_f + deep / 2 - 0.05, z_b + tall + 0.12),
            roof_mat, rot=(14, 0, 0))
        if level >= 5:
            cyl(g, n(f"Dormer{i}_Finial"), 0.05, 0.26, (x, y_f - 0.1, z_b + tall + 0.12), MAT_GOLD, r2=0.01, segs=6)


def lamp_post(parent, name, x, y, h=2.0):
    """A lantern on a post, lighting the way to a grand door."""
    box(parent, f"{name}_Post", (0.12, 0.12, h), (x, y, h / 2), MAT_IRON)
    box(parent, f"{name}_Foot", (0.3, 0.3, 0.16), (x, y, 0.08), MAT_STONE)
    lamp(parent, name, (x, y - 0.17, h + 0.12), energy=26.0)


def forecourt(parent, name, x, y, w, d):
    """Flagstones laid in front of a building that is kept up properly."""
    box(parent, name, (w, d, 0.05), (x, y, 0.025), MAT_STONE)
    box(parent, f"{name}_Kerb", (w + 0.1, 0.14, 0.1), (x, y - d / 2, 0.05), MAT_STONE)


def chimney(g, n, level, x, y, top):
    if level == 1:
        hgt = top * 0.78
        box(g, n("Chimney"), (0.6, 0.6, hgt), (x, y, hgt / 2), MAT_STONE)
        box(g, n("Chimney_Broken"), (0.3, 0.6, 0.35), (x - 0.15, y, hgt + 0.17), MAT_STONE)
        return
    box(g, n("Chimney"), (0.6, 0.6, top), (x, y, top / 2), MAT_STONE)
    box(g, n("Chimney_Cap"), (0.74, 0.74, 0.12), (x, y, top + 0.06), MAT_STONE)
    if level >= 4:
        for k, dx in enumerate((-0.14, 0.14)):
            cyl(g, n(f"Chimney_Pot{k}"), 0.1, 0.3, (x + dx, y, top + 0.27), MAT_PLANK if level == 4 else MAT_IRON,
                segs=6)


def door(g, n, level, x, face, w=0.9, h=1.8):
    if level == 1:      # an empty doorway, the door hanging off one hinge
        opening(g, n("Door"), x, h / 2 + 0.02, w, h, face)
        box(g, n("Door_Hanging"), (w, 0.07, h * 0.92), (x - w * 0.62, face - 0.38, h * 0.47), MAT_PLANK,
            rot=(0, 0, 58))
        return
    if level == 2:      # rough boards nailed up for a door
        box(g, n("Door"), (w, 0.08, h), (x, face - 0.02, h / 2), MAT_PLANK)
        box(g, n("Door_Patch"), (w * 0.7, 0.06, 0.24), (x + 0.05, face - 0.07, h * 0.58), MAT_TIMBER,
            rot=(0, 9, 0))
        return
    box(g, n("Door"), (w, 0.08, h), (x, face - 0.02, h / 2), MAT_TIMBER if level < 4 else MAT_PAINT)
    for k, dx in enumerate((-w / 2 - 0.07, w / 2 + 0.07)):
        box(g, n(f"Door_Post{k}"), (0.14, 0.14, h + 0.1), (x + dx, face - 0.04, (h + 0.1) / 2),
            MAT_STONE if level >= 5 else MAT_TIMBER)
    box(g, n("Door_Lintel"), (w + 0.42, 0.16, 0.16), (x, face - 0.04, h + 0.12), MAT_STONE if level >= 5 else MAT_TIMBER)
    box(g, n("Door_Step"), (w + 0.5, 0.5, 0.16), (x, face - 0.3, 0.08), MAT_STONE)
    if level >= 4:
        for s in (-1, 1):
            lamp(g, n(f"Lamp{'LR'[s > 0]}"), (x + s * (w / 2 + 0.38), face - 0.2, h * 0.95))


def window(g, n, level, x, z, face, w=0.62, h=0.72, lit=False, boarded=False, shutters=False):
    if lit:
        box(g, n("Glass"), (w, 0.05, h), (x, face, z), MAT_GLOW if level >= 3 else MAT_GLOW_DIM)
    else:
        opening(g, n("Hole"), x, z, w, h, face)
    if boarded:
        for k, a in enumerate((22, -22)):
            box(g, n(f"Board{k}"), (w * 1.3, 0.05, 0.13), (x, face - 0.05 - k * 0.02, z + (0.1 if k else -0.1)),
                MAT_PLANK, rot=(0, a, 0))
    if level >= 3:
        box(g, n("Sill"), (w + 0.2, 0.16, 0.08), (x, face - 0.05, z - h / 2 - 0.04), MAT_TIMBER)
        box(g, n("Lintel"), (w + 0.16, 0.1, 0.1), (x, face - 0.04, z + h / 2 + 0.05), MAT_TIMBER)
        box(g, n("Mullion"), (0.06, 0.06, h), (x, face - 0.04, z), MAT_TIMBER)
        box(g, n("Transom"), (w, 0.06, 0.06), (x, face - 0.04, z + h * 0.1), MAT_TIMBER)
    if shutters:
        for s in (-1, 1):
            box(g, n(f"Shutter{'LR'[s > 0]}"), (w * 0.46, 0.06, h + 0.06), (x + s * (w * 0.75 + 0.05), face - 0.05, z),
                MAT_PAINT)


def timbers(g, n, W, z0, hgt, face, xs=()):
    """Dark timber framing on a plaster front: corner and middle posts, beams, two braces."""
    for k, x in enumerate([-W + 0.08, W - 0.08] + list(xs)):
        box(g, n(f"Frame_Post{k}"), (0.15, 0.1, hgt), (x, face - 0.02, z0 + hgt / 2), MAT_TIMBER)
    box(g, n("Frame_Top"), (2 * W, 0.1, 0.15), (0, face - 0.02, z0 + hgt - 0.08), MAT_TIMBER)
    box(g, n("Frame_Bottom"), (2 * W, 0.1, 0.15), (0, face - 0.02, z0 + 0.08), MAT_TIMBER)
    for k, s in enumerate((-1, 1)):
        box(g, n(f"Frame_Brace{k}"), (0.12, 0.08, hgt * 1.05), (s * (W - 0.45), face - 0.03, z0 + hgt / 2),
            MAT_TIMBER, rot=(0, s * 30, 0))


def hall(r, name, level, w, d, h=2.2, storeys=1, walls="plaster", upper=None, roof_kind="thatch",
         fine_roof=None, grand_roof="tile", pitch=40, at=(0.0, 0.0), turn=0.0, door_x=0.0, door_w=0.9,
         windows=(), upper_windows=None, win=(0.62, 0.72), chimney_x=None, timber=False, dormer_xs=None):
    """One hall at `level`: walls (a stone ground floor and a plaster upper floor, say), a gable
    roof with its ridge along x, a door and windows on the front, a chimney. The roof is
    roof_kind up to level 3, fine_roof (clean slate) at 4 and grand_roof (clay tiles) at 5; from
    level 4 a hall wide enough has dormers (dormer_xs, or spread evenly; () for none). Returns its
    group and measurements, for the things that make each building what it is."""
    g = group(r, f"GRP_{name}", at, turn)
    n = lambda part: f"SM_{name}_{part}"
    W, D, H = w / 2, d / 2, h * storeys
    wmat, umat = WALLS[walls], WALLS[upper or walls]
    face = -D - 0.15
    info = dict(g=g, W=W, D=D, H=H, face=face, ridge=H)
    if level <= 0:
        ruin(g, n, W, D, wmat, storeys, chimney_x)
        return info
    rise = D * math.tan(math.radians(pitch))
    broken = 1.0 if level == 1 else 0.0
    if storeys == 1:
        ring(g, n, "Low", 0, h, W, D, wmat, rise, broken)
    else:
        ring(g, n, "Low", 0, h, W, D, wmat, 0, broken * 0.2)
        ring(g, n, "High", h, h, W - 0.02, D - 0.02, umat, rise, broken, thick=0.24)
        box(g, n("Floor_Beam"), (w + 0.1, 0.16, 0.2), (0, face + 0.0, h), MAT_TIMBER)
    box(g, n("Floor"), (w - 0.2, d - 0.2, 0.04), (0, 0, 0.03), MAT_FLOOR)
    if level >= 3 and walls != "stone":
        wall(g, n("Footing"), -W - 0.05, W + 0.05, [0.4, 0.4], MAT_STONE, at=-D - 0.03, thick=0.32)
    kind = grand_roof if level >= 5 else (fine_roof or FINE_ROOF.get(roof_kind, roof_kind)) if level == 4 else roof_kind
    roof_mat = ROOFS[kind]
    ridge = hall_roof(g, n, level, W, D, H, pitch, roof_mat)
    info["ridge"] = ridge
    info["roof_mat"] = roof_mat
    if chimney_x is not None:
        chimney(g, n, level, chimney_x, D * 0.35, ridge + 0.6)
    if level >= 4 and D >= 1.2:
        if dormer_xs is None:
            count = int((w - 0.6) // 2.0)
            dormer_xs = [(-W + 0.3) + (k + 0.5) * (w - 0.6) / count for k in range(count)] if count else []
        xs = [x for x in dormer_xs if chimney_x is None or abs(x - chimney_x) > 0.75]
        dormers(g, n, level, xs, D, H, pitch, WALLS[upper or walls] if walls != "stone" or upper else MAT_PLASTER,
                roof_mat)
    if door_x is not None:
        door(g, n, level, door_x, face, w=door_w)
    ww, wh = win
    z_low = min(h * 0.6, 1.35)
    for i, x in enumerate(windows):
        lit = level >= 3 or (level == 2 and i == len(windows) - 1)
        window(g, lambda p, i=i: n(f"Win{i}_{p}"), level, x, z_low, face, ww, wh, lit=lit,
               boarded=level in (1, 2) and i == 0, shutters=level >= 4)
        if level >= 4 and walls != "stone":
            flower_box(g, n(f"Win{i}_Flowers"), x, z_low - wh / 2 - 0.12, face, ww)
    if storeys == 2:
        for i, x in enumerate(windows if upper_windows is None else upper_windows):
            lit = level >= 3 or (level == 2 and i == 0)
            window(g, lambda p, i=i: n(f"Up{i}_{p}"), level, x, h + h * 0.55, face - 0.02, ww, wh * 0.92,
                   lit=lit, boarded=level == 1 and i % 2 == 0, shutters=level >= 4)
    plaster_top = (upper or walls) in ("plaster",)
    if plaster_top and (timber and level >= 2 or level >= 4):
        z0 = h if storeys == 2 else 0
        timbers(g, n, W, z0, h, face - 0.01)
    if level == 1:
        debris(g, n("Debris"), (W * 0.75, -D - 0.95), 0.75)
        box(g, n("Prop_Beam"), (0.14, 0.14, h * 1.1), (-W * 0.5, face - 0.55, h * 0.5), MAT_TIMBER, rot=(-26, 0, 0))
    elif level == 2:
        scaffold(g, n("Scaffold"), W * 0.25, W - 0.2, face - 0.45, h)
        lumber(g, n("Lumber"), -W * 0.55, -D - 1.1, 5)
    return info


def gable_hall(r, name, level, w, d, h=2.1, storeys=1, walls="plaster", upper=None, roof_kind="thatch",
               fine_roof=None, grand_roof="tile", pitch=48, at=(0.0, 0.0), turn=0.0, door_x=0.0, door_w=0.9,
               windows=(), upper_windows=None, win=(0.56, 0.7), chimney_y=None, timber=False, jetty=0.0,
               attic=True, twist=0.0):
    """A hall turned end-on: its gable faces the street (front, -y) and its ridge runs back, like a
    town house or a church. Upper storeys can jut out over the one below (`jetty`, metres per
    storey), and the top one can be a little askew (`twist`, degrees) for a crooked old house.
    Windows and the door go on the gable front; an attic window sits in the gable. Same levels as
    hall(); returns the same info (face is the ground floor's front)."""
    g = group(r, f"GRP_{name}", at, turn)
    n = lambda part: f"SM_{name}_{part}"
    W, D, H = w / 2, d / 2, h * storeys
    wmat, umat = WALLS[walls], WALLS[upper or walls]
    face = -D - 0.15
    info = dict(g=g, W=W, D=D, H=H, face=face, ridge=H)
    # The body is built in a frame turned 90 degrees, so ring() and hall_roof() put the gables on
    # the ends: there local x runs back along the ridge (world y) and local y across (world -x).
    if level <= 0:
        body = group(g, f"GRP_{name}_Body", (0, 0), 90)
        ruin(body, n, D, W, wmat, storeys, chimney_y)
        return info
    rise = W * math.tan(math.radians(pitch))
    broken = 1.0 if level == 1 else 0.0
    top_body = None
    for s in range(storeys):
        last = s == storeys - 1
        # A jettied storey reaches further forward; its back wall stays over the one below.
        body = group(g, f"GRP_{name}_Storey{s}", (0, -jetty * s / 2), 90 + (twist if last and s else 0.0), z=s * h)
        ring(body, n, f"S{s}", 0, h, D + jetty * s / 2, W + 0.02 * s, wmat if s == 0 else umat,
             rise if last else 0, broken if last else broken * 0.2, thick=0.26 if s == 0 else 0.24)
        if s:
            box(g, n(f"Jetty{s}"), (w + 0.25, 0.22, 0.22), (0, face - jetty * s + 0.05, s * h), MAT_TIMBER)
            for k, x in enumerate((-W + 0.1, W - 0.1)):
                box(g, n(f"Jetty{s}_Bracket{k}"), (0.12, 0.12, 0.6), (x, face - jetty * s + 0.2, s * h - 0.25),
                    MAT_TIMBER, rot=(-35, 0, 0))
        top_body = body
    box(g, n("Floor"), (w - 0.2, d - 0.2, 0.04), (0, 0, 0.03), MAT_FLOOR)
    if level >= 3 and walls != "stone":
        wall(g, n("Footing"), -W - 0.05, W + 0.05, [0.4, 0.4], MAT_STONE, at=-D - 0.03, thick=0.32)
    kind = grand_roof if level >= 5 else (fine_roof or FINE_ROOF.get(roof_kind, roof_kind)) if level == 4 else roof_kind
    roof_mat = ROOFS[kind]
    roof_frame = group(top_body, f"GRP_{name}_Roof", (0, 0), 0, z=-(storeys - 1) * h)
    ridge = hall_roof(roof_frame, n, level, D + jetty * (storeys - 1) / 2, W + 0.02 * (storeys - 1), H, pitch, roof_mat)
    info.update(ridge=ridge, roof_mat=roof_mat)
    if chimney_y is not None:
        chimney(roof_frame, n, level, chimney_y, W * 0.4, ridge + 0.5)
    if door_x is not None:
        door(g, n, level, door_x, face, w=door_w)
    ww, wh = win
    z_low = min(h * 0.6, 1.3)
    for i, x in enumerate(windows):
        lit = level >= 3 or (level == 2 and i == len(windows) - 1)
        window(g, lambda p, i=i: n(f"Win{i}_{p}"), level, x, z_low, face, ww, wh, lit=lit,
               boarded=level in (1, 2) and i == 0, shutters=level >= 4)
        if level >= 4 and walls != "stone":
            flower_box(g, n(f"Win{i}_Flowers"), x, z_low - wh / 2 - 0.12, face, ww)
    for s in range(1, storeys):
        f_s = face - jetty * s - 0.02
        for i, x in enumerate(windows if upper_windows is None else upper_windows):
            lit = level >= 3 or (level == 2 and i == 0 and s == 1)
            window(g, lambda p, i=i, s=s: n(f"Up{s}_{i}_{p}"), level, x, s * h + h * 0.55, f_s, ww, wh * 0.92,
                   lit=lit, boarded=level == 1 and (i + s) % 2 == 0, shutters=level >= 4)
    f_top = face - jetty * (storeys - 1) - 0.02
    if attic:
        za = H + rise * 0.32
        window(g, lambda p: n(f"Attic_{p}"), level, 0.0, za, f_top, ww * 0.8, wh * 0.75, lit=level >= 4,
               boarded=level == 2)
    if (upper or walls) == "plaster" and (timber and level >= 2 or level >= 4):
        for s in range(storeys):
            if WALLS[walls if s == 0 else (upper or walls)] is MAT_PLASTER:
                timbers(g, lambda p, s=s: n(f"S{s}_{p}"), W, s * h, h, face - jetty * s - 0.01)
    if level == 1:
        debris(g, n("Debris"), (W * 0.7, -D - 0.95), 0.7)
        box(g, n("Prop_Beam"), (0.14, 0.14, h * 1.1), (-W * 0.4, face - 0.55, h * 0.5), MAT_TIMBER, rot=(-26, 0, 0))
    elif level == 2:
        scaffold(g, n("Scaffold"), -W + 0.2, W * 0.2, face - 0.45 - jetty * (storeys - 1), h * min(storeys, 2))
        lumber(g, n("Lumber"), W + 0.9, -D - 0.6, 5)
    return info


def buttress(parent, name, x, face, h, depth=0.55):
    """A stone buttress against a front wall: a pier that steps in near the top."""
    box(parent, f"{name}", (0.34, depth, h * 0.72), (x, face - depth / 2 + 0.05, h * 0.36), MAT_STONE)
    box(parent, f"{name}_Top", (0.3, depth * 0.6, h * 0.3), (x, face - depth * 0.3 + 0.05, h * 0.86), MAT_STONE,
        rot=(-14, 0, 0))


def lancet(parent, name, level, x, z, face, w=0.46, h=1.9):
    """A tall pointed window: dark, then boarded, then lit; a stone surround from level 3."""
    lit = level >= 3
    mat = MAT_GLOW if level >= 4 else (MAT_GLOW_DIM if lit else MAT_HOLE)
    box(parent, f"{name}_Glass", (w, 0.05, h), (x, face, z), mat)
    box(parent, f"{name}_Point", (w * 0.72, 0.05, w * 0.72), (x, face, z + h / 2), mat, rot=(0, 45, 0))
    if level in (1, 2):
        for k, a in enumerate((18, -18)):
            box(parent, f"{name}_Board{k}", (w * 1.3, 0.05, 0.12), (x, face - 0.05, z - 0.2 + k * 0.5), MAT_PLANK,
                rot=(0, a, 0))
    if level >= 3:
        box(parent, f"{name}_Sill", (w + 0.2, 0.16, 0.1), (x, face - 0.05, z - h / 2 - 0.05), MAT_STONE)
        box(parent, f"{name}_Mullion", (0.06, 0.06, h), (x, face - 0.04, z), MAT_STONE)


# =========================================================================== the buildings
def build_inn(r, prefix, level):
    """The heart of the town, and the one building still standing when the game starts (level 1):
    a big two-storey inn of stone and plaster, with a lower wing."""
    main = hall(r, f"{prefix}_Main", level, 6.4, 4.0, h=2.2, storeys=2, walls="stone", upper="plaster",
                roof_kind="slate", pitch=39, at=(-0.9, 0.2), door_x=1.3, door_w=1.0, windows=(-2.1, 2.3),
                upper_windows=(-2.3, -0.8, 0.8, 2.3), chimney_x=-2.4, timber=True)
    hall(r, f"{prefix}_Wing", level, 2.2, 3.2, h=2.1, storeys=2 if level >= 5 else 1, walls="plank",
         upper="plaster", roof_kind="thatch", pitch=38, at=(3.45, 0.05), door_x=None, windows=(0.0,))
    face = 0.2 + main["face"]
    hanging_sign(r, f"SM_{prefix}_Sign", level, "mug", -3.6, face, z=2.75)
    if level == 0:
        return footprint(9.4, 5.2, door=(0.4, -1.8))
    if level <= 2:
        barrel(r, f"SM_{prefix}_Barrel0", -4.4, -1.4)
        barrel(r, f"SM_{prefix}_Barrel1", -4.2, -0.6, tipped=level == 1, turn=30)
        crate(r, f"SM_{prefix}_Crate", -4.5, 0.2, turn=20)
    else:
        for k, (x, y) in enumerate([(-4.4, -1.3), (-4.45, -0.55), (-4.4, 0.2)]):
            barrel(r, f"SM_{prefix}_Barrel{k}", x, y)
        bench(r, f"SM_{prefix}_Bench", 2.3, face - 0.45, 1.3)
    if level >= 4:
        for k, x in enumerate((-2.3, -0.1)):
            banner(r, f"SM_{prefix}_Banner{k}", x - 0.9 + 0.75, face - 0.02, 4.2, length=1.25, gold=k == 1)
        forecourt(r, f"SM_{prefix}_Forecourt", 0.4, face - 0.8, 2.6, 1.5)
    if level >= 5:   # a balcony along the upper floor, flags on the gables, lamps along the way in
        for k, s in enumerate((-1, 1)):
            lamp_post(r, f"SM_{prefix}_LampPost{k}", 0.4 + s * 1.55, face - 1.45)
        box(r, f"SM_{prefix}_Balcony", (4.2, 0.8, 0.1), (-1.4, face - 0.4, 2.28), MAT_PLANK)
        box(r, f"SM_{prefix}_Balcony_Rail", (4.2, 0.06, 0.07), (-1.4, face - 0.78, 3.0), MAT_TIMBER)
        for k in range(8):
            box(r, f"SM_{prefix}_Baluster{k}", (0.06, 0.06, 0.7), (-3.4 + k * 0.57, face - 0.78, 2.66), MAT_TIMBER)
        for k, x in enumerate((-4.15, 2.35)):
            flag(r, f"SM_{prefix}_Flag{k}", (x, 0.2, 4.4), 2.6)
    return footprint(9.4, 5.2, door=(0.4, -1.8))


def build_town_hall(r, prefix, level):
    """Where the town is run from: a broad two-storey stone hall with a clock tower rising from
    its front. The tower carries the levels: a stump, a broken shaft, a shaft in scaffolding, a
    roofed tower with a dark clock, a lit clock and banners, and at its grandest a belfry, a tall
    spire and flags. A covered arcade of stone piers runs along the front once it is restored."""
    main = hall(r, f"{prefix}_Main", level, 6.2, 3.6, h=2.0, storeys=2, walls="stone", roof_kind="slate",
                fine_roof="slate_fine", grand_roof="slate_fine", pitch=44, at=(0.0, 0.5), door_x=None,
                windows=(-2.3, -1.45, 1.45, 2.3), upper_windows=(-2.3, -1.4, 1.4, 2.3), chimney_x=2.4)
    face = 0.5 + main["face"]
    ridge = main["ridge"] if level else 4.0
    t = group(r, f"GRP_{prefix}_Tower", (0.0, face - 0.55))
    s = 0.85                                   # half the tower's width
    tf = -s - 0.15                             # the tower's front face
    if level == 0:
        for k, (at, axis) in enumerate([(-s, "x"), (s, "x"), (-s, "y"), (s, "y")]):
            wall(t, f"SM_{prefix}_Tower_Stub{k}", -s, s, [round(random.uniform(0.4, 2.0), 2) for _ in range(3)],
                 MAT_STONE, at=at, axis=axis, thick=0.32)
        rubble(t, f"SM_{prefix}_Tower_Rubble", (0.4, -1.0), 1.0, 12, height=0.6, planks=2)
        box(t, f"SM_{prefix}_Clock_Fallen", (0.8, 0.8, 0.08), (-1.0, -1.3, 0.1), MAT_IRON, rot=(8, 0, 30))
        return footprint(6.8, 6.0, door=(0.0, -3.0))
    top = {1: ridge * 0.85, 2: ridge + 0.8}.get(level, ridge + 2.0)
    jag = [top, top * 0.78, top * 0.6, top * 0.7] if level == 1 else [top, top]
    for k, (at, axis) in enumerate([(-s, "x"), (s, "x"), (-s, "y"), (s, "y")]):
        wall(t, f"SM_{prefix}_Tower_Wall{k}", -s, s, jag if k in (0, 3) else [top, top], MAT_STONE, at=at,
             axis=axis, thick=0.32)
    door(t, lambda p: f"SM_{prefix}_Tower_{p}", level, 0.0, tf, w=1.2, h=2.0)
    for k, z in enumerate((2.9, 4.1)):
        if z < top - 1.0:
            window(t, lambda p, k=k: f"SM_{prefix}_Tower_Win{k}_{p}", level, 0.0, z, tf - 0.01, 0.4, 0.7,
                   lit=level >= 3, boarded=level == 1)
    if level == 2:
        scaffold(t, f"SM_{prefix}_Tower_Scaffold", -s - 0.2, s + 0.2, tf - 0.45, top - 0.4)
    if level >= 3:     # roofed, with its clock: dark until it is kept (4), then lit and gilded
        box(t, f"SM_{prefix}_Tower_Band", (2 * s + 0.2, 2 * s + 0.2, 0.18), (0, 0, top - 0.05), MAT_STONE)
        clock = MAT_GOLD if level >= 4 else MAT_IRON
        cyl(t, f"SM_{prefix}_Clock", 0.5, 0.06, (0, tf - 0.02, top - 0.75), clock, rot=(90, 0, 0), segs=12)
        cyl(t, f"SM_{prefix}_Clock_Face", 0.4, 0.06, (0, tf - 0.05, top - 0.75),
            MAT_GLOW if level >= 4 else MAT_PLASTER, rot=(90, 0, 0), segs=12)
        box(t, f"SM_{prefix}_Clock_Hand", (0.05, 0.04, 0.34), (0, tf - 0.09, top - 0.66), MAT_IRON)
        box(t, f"SM_{prefix}_Clock_Hand2", (0.26, 0.04, 0.05), (0.1, tf - 0.09, top - 0.75), MAT_IRON)
        if level >= 5:  # an open belfry above the clock, then a tall spire
            for k, (x, y) in enumerate([(-s, -s), (s, -s), (-s, s), (s, s)]):
                box(t, f"SM_{prefix}_Belfry_Post{k}", (0.28, 0.28, 1.3), (x * 0.9, y * 0.9, top + 0.65), MAT_STONE)
            cyl(t, f"SM_{prefix}_Bell", 0.3, 0.45, (0, 0, top + 0.6), MAT_GOLD, r2=0.12, segs=8)
            box(t, f"SM_{prefix}_Belfry_Cap", (2 * s + 0.3, 2 * s + 0.3, 0.2), (0, 0, top + 1.35), MAT_STONE)
            cyl(t, f"SM_{prefix}_Spire", 1.25, 3.2, (0, 0, top + 3.0), MAT_SLATE_FINE, r2=0.0, segs=4, rot=(0, 0, 45))
            cyl(t, f"SM_{prefix}_Finial", 0.08, 0.5, (0, 0, top + 4.8), MAT_GOLD, segs=6)
        else:
            cyl(t, f"SM_{prefix}_Tower_Roof", 1.3, 1.6, (0, 0, top + 0.8), MAT_SLATE_FINE if level >= 4 else MAT_SLATE,
                r2=0.0, segs=4, rot=(0, 0, 45))
    if level <= 2:
        debris(r, f"SM_{prefix}_Debris_Front", (-2.3, face - 0.9), 0.6)
    if level >= 3:     # the arcade: stone piers carrying a lean-to roof along the front
        for side in (-1, 1):
            for k, x in enumerate((1.25, 2.15, 3.05)):
                box(r, f"SM_{prefix}_Pier{side}{k}", (0.3, 0.3, 1.9), (side * x, face - 0.9, 0.95), MAT_STONE)
            box(r, f"SM_{prefix}_Arcade_Beam{side}", (2.2, 0.32, 0.22), (side * 2.15, face - 0.9, 1.95), MAT_STONE)
            box(r, f"SM_{prefix}_Arcade_Roof{side}", (2.3, 1.2, 0.12), (side * 2.15, face - 0.45, 2.2),
                MAT_SLATE_FINE if level >= 4 else MAT_SLATE, rot=(-22, 0, 0))
        for k, dx in enumerate((-0.5, 0.5)):
            box(r, f"SM_{prefix}_Notice_Post{k}", (0.1, 0.1, 1.6), (-3.6 + dx, face - 1.6, 0.8), MAT_TIMBER)
        box(r, f"SM_{prefix}_Notice_Board", (1.2, 0.08, 0.7), (-3.6, face - 1.62, 1.25), MAT_PLANK)
    if level >= 4:
        for k, x in enumerate((-0.45, 0.45)):
            banner(t, f"SM_{prefix}_Banner{k}", x, tf, top - 1.35, length=1.5, gold=level >= 5)
        for k, sx in enumerate((-1, 1)):
            lamp_post(r, f"SM_{prefix}_LampPost{k}", sx * 1.3, face - 2.0)
    if level >= 5:
        forecourt(r, f"SM_{prefix}_Forecourt", 0.0, face - 1.9, 3.4, 1.4)
        for k, x in enumerate((-3.3, 3.3)):
            flag(r, f"SM_{prefix}_Flag{k}", (x, face - 1.4, 0.0), 3.8)
    return footprint(6.8, 6.0, door=(0.0, -3.0))


def build_library(r, prefix, level):
    """Books and learning: a tall stone hall held up by buttresses, with tall pointed windows
    between them and a steep roof; a little lantern cupola on the ridge once it is restored; and
    at its grandest a round observatory tower with a dome and a telescope."""
    main = hall(r, f"{prefix}_Main", level, 6.0, 3.4, h=3.4, storeys=1, walls="stone", roof_kind="slate",
                fine_roof="slate_fine", grand_roof="slate_fine", pitch=55, at=(0.3, 0.4), door_x=None,
                windows=(), chimney_x=None)
    face = 0.4 + main["face"]
    hgt = 3.4
    if level == 0:
        for k in range(6):
            box(r, f"SM_{prefix}_Book{k}", (0.26, 0.2, 0.06), (random.uniform(-2.0, 2.4), face - random.uniform(0.6, 1.4), 0.03),
                MAT_CLOTH if k % 2 else MAT_PLANK, rot=(0, 0, random.uniform(0, 180)))
        return footprint(8.6, 5.2, door=(0.3, -1.9))
    for k, x in enumerate((-2.7, -0.95, 1.55, 3.3)):
        if level == 1 and k == 3:
            continue
        buttress(r, f"SM_{prefix}_Buttress{k}", x, face + 0.05, hgt * (0.75 if level == 1 and k == 2 else 1.0))
    for k, x in enumerate((-1.85, 2.4)):
        lancet(r, f"SM_{prefix}_Lancet{k}", level, x, 1.7, face - 0.01, h=2.0)
    # A stone porch with its own small gable over the door.
    px = 0.3
    door(r, lambda p: f"SM_{prefix}_{p}", level, px, face, w=1.0, h=2.0)
    if level >= 2:
        for k, dx in enumerate((-0.75, 0.75)):
            box(r, f"SM_{prefix}_Porch_Pier{k}", (0.28, 0.9, 2.3), (px + dx, face - 0.45, 1.15), MAT_STONE)
        roof(r, f"SM_{prefix}_Porch_Roof", 3.05, 0.95, 40, MAT_SLATE_FINE if level >= 4 else MAT_SLATE,
             front=[(px - 1.05, px + 1.05, 0)] if level >= 3 else [(px - 1.05, px + 0.1, 6)],
             back=[(px - 1.05, px + 1.05, 0)], y_ridge=face - 0.45)
    hanging_sign(r, f"SM_{prefix}_Sign", level, "book", -0.85, face, z=2.6)
    if level <= 2:
        for k in range(5):
            box(r, f"SM_{prefix}_Book{k}", (0.26, 0.2, 0.06), (random.uniform(-2.0, 2.4), face - random.uniform(0.7, 1.3), 0.03),
                MAT_CLOTH if k % 2 else MAT_PLANK, rot=(0, 0, random.uniform(0, 180)))
    else:              # the lantern cupola on the ridge
        cx, cz = 0.9, main["ridge"]
        cyl(r, f"SM_{prefix}_Cupola", 0.5, 0.9, (cx, 0.4, cz + 0.35), MAT_STONE, segs=8)
        for k in range(3):
            a = math.radians(-90 + (k - 1) * 45)
            box(r, f"SM_{prefix}_Cupola_Win{k}", (0.18, 0.05, 0.42),
                (cx + math.cos(a) * 0.5, 0.4 + math.sin(a) * 0.5, cz + 0.4), MAT_GLOW if level >= 4 else MAT_GLOW_DIM,
                rot=(0, 0, math.degrees(a) + 90))
        cyl(r, f"SM_{prefix}_Cupola_Roof", 0.68, 0.8, (cx, 0.4, cz + 1.2), MAT_SLATE_FINE, r2=0.0, segs=8)
        cyl(r, f"SM_{prefix}_Cupola_Finial", 0.05, 0.3, (cx, 0.4, cz + 1.7), MAT_GOLD if level >= 5 else MAT_IRON, segs=6)
        crate(r, f"SM_{prefix}_BookCrate", 3.4, face - 0.8, 0.5, turn=12)
    if level >= 4:
        for k, x in enumerate((-1.85, 2.4)):
            banner(r, f"SM_{prefix}_Banner{k}", x, face - 0.02, 3.35, length=0.6, width=0.44, gold=True)
    if level >= 5:     # the observatory: a round tower with a dome and a telescope
        t = group(r, f"GRP_{prefix}_Tower", (-3.4, 0.9))
        top = main["ridge"] + 0.4
        cyl(t, f"SM_{prefix}_Tower", 1.05, top, (0, 0, top / 2), MAT_STONE, segs=12)
        cyl(t, f"SM_{prefix}_Tower_Band", 1.15, 0.18, (0, 0, top - 0.05), MAT_STONE, segs=12)
        bm = bmesh.new()
        tag(bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=1.05), 0)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -0.01], context="VERTS")
        mesh_obj(f"SM_{prefix}_Dome", bm, [MAT_SLATE_FINE], COL_RUINS, t, loc=(0, 0, top))
        box(t, f"SM_{prefix}_Dome_Slot", (0.3, 0.6, 0.9), (0, -0.75, top + 0.45), MAT_HOLE, rot=(30, 0, 0))
        cyl(t, f"SM_{prefix}_Telescope", 0.12, 1.4, (0.0, -0.95, top + 1.0), MAT_GOLD, rot=(-50, 0, 0), segs=8)
        for k, z in enumerate((1.4, 3.0)):
            box(t, f"SM_{prefix}_Tower_Slit{k}", (0.22, 0.06, 0.6), (0, -1.06, z), MAT_GLOW)
    return footprint(8.6, 5.2, door=(0.3, -1.9))


def build_tavern(r, prefix, level):
    """The bar: a squat, end-on alehouse with a jettied upper floor leaning over the street, ale
    barrels stacked down its side, tables out front, and when it is fine, lanterns strung over the
    tables; a vine-hung pergola when it is grand."""
    main = gable_hall(r, f"{prefix}_Main", level, 4.2, 4.4, h=2.0, storeys=2, walls="plank", upper="plaster",
                      roof_kind="thatch", pitch=46, at=(0.0, 0.6), door_x=-0.8, door_w=1.0, windows=(1.0,),
                      upper_windows=(-1.0, 1.0), chimney_y=1.0, timber=True, jetty=0.4)
    face = 0.6 + main["face"]
    hanging_sign(r, f"SM_{prefix}_Sign", level, "mug", 2.45, face - 0.4, z=2.4)
    if level == 0:
        for k in range(2):
            barrel(r, f"SM_{prefix}_Barrel{k}", 2.7, -0.2 + k * 0.9, tipped=True, turn=30 + k * 60)
        return footprint(6.4, 7.4, door=(-0.8, -1.75))
    for k, (x, y, z) in enumerate([(2.65, -0.6, 0), (2.65, 0.15, 0), (2.65, 0.9, 0), (2.65, -0.22, 0.8)]):
        if level == 1 and k == 3:
            continue
        if z:
            cyl(r, f"SM_{prefix}_Barrel{k}", 0.3, 0.8, (x, y + 0.15, 0.9), MAT_PLANK, rot=(90, 0, 0))
        else:
            barrel(r, f"SM_{prefix}_Barrel{k}", x, y, tipped=level == 1 and k == 1, turn=90 if level == 1 and k == 1 else 0)
    if level >= 2:     # the cellar hatch
        box(r, f"SM_{prefix}_Hatch", (0.9, 0.7, 0.1), (1.1, face - 0.45, 0.06), MAT_PLANK, rot=(10, 0, 0))
    if level >= 3:
        table_set(r, f"SM_{prefix}_Table", 0.4, face - 1.2)
    elif level == 2:
        box(r, f"SM_{prefix}_Table_Top", (1.3, 0.7, 0.08), (0.4, face - 1.2, 0.76), MAT_PLANK, rot=(0, 0, 8))
        box(r, f"SM_{prefix}_Table_Leg", (0.1, 0.5, 0.72), (-0.05, face - 1.2, 0.36), MAT_TIMBER)
    if level >= 4:     # a string of lanterns over the tables
        for k, x in enumerate((-1.5, 2.0)):
            box(r, f"SM_{prefix}_String_Post{k}", (0.12, 0.12, 2.3), (x, face - 1.95, 1.15), MAT_TIMBER)
        for k in range(5):
            t = k / 4
            box(r, f"SM_{prefix}_String_Lamp{k}", (0.13, 0.13, 0.15),
                (-1.5 + t * 3.5, face - 1.95, 2.15 - math.sin(t * math.pi) * 0.3), MAT_FLAME)
        glow_light(r, f"{prefix}_String", (0.2, face - 1.7, 1.8), energy=50, color=(1.0, 0.6, 0.3))
    if level >= 5:     # a pergola with a vine over a second table
        for k, x in enumerate((-2.9, -1.3)):
            for j, y in enumerate((face - 0.3, face - 1.5)):
                box(r, f"SM_{prefix}_Pergola_Post{k}{j}", (0.12, 0.12, 2.2), (x, y, 1.1), MAT_TIMBER)
        for k in range(4):
            box(r, f"SM_{prefix}_Pergola_Slat{k}", (0.1, 1.5, 0.1), (-2.9 + k * 0.53, face - 0.9, 2.24), MAT_TIMBER)
        for k in range(4):
            bush(f"SM_{prefix}_Vine{k}", (-2.9 + k * 0.53, face - 0.9 + random.uniform(-0.5, 0.5), 2.0), 0.4, parent=r)
        bench(r, f"SM_{prefix}_Bench2", -2.1, face - 0.9, 1.3, turn=90)
    return footprint(6.4, 7.4, door=(-0.8, -1.75))


def build_apothecary(r, prefix, level):
    """Herbs and potions: a tall, narrow, crooked house of three jettied storeys, its top floor
    askew, with a herb garden by the door; a glasshouse grows on its side as it is restored, lit
    green-gold inside at its grandest, with a little oriel turret on the corner."""
    main = gable_hall(r, f"{prefix}_Main", level, 2.6, 2.8, h=1.85, storeys=3, walls="plaster", upper="plaster",
                      roof_kind="thatch", fine_roof="slate_fine", grand_roof="slate_fine", pitch=56, at=(-0.2, 0.4),
                      door_x=-0.45, door_w=0.8, windows=(0.6,), upper_windows=(0.0,), chimney_y=0.5,
                      timber=True, jetty=0.25, twist=-4)
    face = 0.4 + main["face"]
    hanging_sign(r, f"SM_{prefix}_Sign", level, "potion", -1.55, face - 0.25, z=2.3)
    if level == 0:
        return footprint(5.0, 4.6, door=(-0.65, -1.4))
    # The herb garden, in front of the door's left: dead, then weedy, then tended rows.
    gx, gy = -1.9, face - 0.9
    if level <= 1:
        for k in range(3):
            bush(f"SM_{prefix}_Weed{k}", (gx + random.uniform(-0.5, 0.5), gy + random.uniform(-0.3, 0.3), 0), 0.4,
                 parent=r)
    else:
        for row in range(2):
            for col in range(3 if level >= 3 else 2):
                bush(f"SM_{prefix}_Herb{row}{col}", (gx - 0.45 + col * 0.45, gy - 0.25 + row * 0.45, 0),
                     0.3 if level >= 3 else 0.24, parent=r)
        for k in range(4 if level >= 3 else 2):
            box(r, f"SM_{prefix}_Fence{k}", (0.07, 0.07, 0.55), (gx - 0.75 + k * 0.5, gy - 0.6, 0.27), MAT_TIMBER)
        if level >= 3:
            box(r, f"SM_{prefix}_Fence_Rail", (1.6, 0.05, 0.07), (gx, gy - 0.6, 0.42), MAT_TIMBER)
    if level >= 3:     # herbs drying under the jetty
        for k in range(3):
            box(r, f"SM_{prefix}_Drying{k}", (0.12, 0.08, 0.3), (0.1 + k * 0.3, face - 0.3, 1.6), MAT_BUSH)
    # The glasshouse on the right side: a frame, then glazed, then lit.
    if level >= 2:
        gh = group(r, f"GRP_{prefix}_Glasshouse", (1.75, 0.3))
        for k, (x, y) in enumerate([(-0.65, -1.0), (0.65, -1.0), (-0.65, 1.0), (0.65, 1.0)]):
            box(gh, f"SM_{prefix}_GH_Post{k}", (0.08, 0.08, 1.7), (x, y, 0.85), MAT_TIMBER)
        if level >= 3:
            glass = MAT_WATER
            box(gh, f"SM_{prefix}_GH_Front", (1.3, 0.04, 1.5), (0, -1.0, 0.8), glass)
            box(gh, f"SM_{prefix}_GH_Side", (0.04, 2.0, 1.5), (0.65, 0, 0.8), glass)
            box(gh, f"SM_{prefix}_GH_Roof", (1.5, 2.2, 0.04), (0, 0, 1.95), glass, rot=(0, -24, 0))
            for k in range(3):
                box(gh, f"SM_{prefix}_GH_Bar{k}", (0.05, 0.06, 1.5), (-0.32 + k * 0.32, -1.03, 0.8), MAT_TIMBER)
            for k in range(3):
                bush(f"SM_{prefix}_GH_Plant{k}", (-0.3 + k * 0.3, -0.5 + k * 0.4, 0.3), 0.35, parent=gh)
            if level >= 5:
                glow_light(gh, f"{prefix}_Glasshouse", (0, -1.3, 1.0), energy=20, color=(0.9, 0.75, 0.4))
        else:
            box(gh, f"SM_{prefix}_GH_Beam", (1.5, 0.08, 0.08), (0, -1.0, 1.7), MAT_TIMBER)
    if level >= 4:
        for k in range(5):
            box(r, f"SM_{prefix}_Bloom{k}", (0.08, 0.08, 0.08),
                (gx + random.uniform(-0.7, 0.7), gy + random.uniform(-0.4, 0.3), 0.38), MAT_FLOWER)
    if level >= 5:     # an oriel turret on the front left corner of the upper floors
        t = group(r, f"GRP_{prefix}_Turret", (-1.45, face - 0.35))
        z0, top = 1.9, main["H"] + 0.6
        cyl(t, f"SM_{prefix}_Turret_Corbel", 0.5, 0.5, (0, 0, z0 - 0.2), MAT_STONE, r2=0.12, segs=10, rot=(180, 0, 0))
        cyl(t, f"SM_{prefix}_Turret", 0.5, top - z0, (0, 0, (z0 + top) / 2), MAT_PLASTER, segs=10)
        box(t, f"SM_{prefix}_Turret_Window", (0.22, 0.06, 0.4), (0, -0.5, top - 0.7), MAT_GLOW)
        cyl(t, f"SM_{prefix}_Turret_Roof", 0.68, 1.4, (0, 0, top + 0.7), MAT_SLATE_FINE, r2=0.0, segs=10)
        cyl(t, f"SM_{prefix}_Turret_Finial", 0.05, 0.3, (0, 0, top + 1.5), MAT_GOLD, segs=6)
    return footprint(5.0, 4.6, door=(-0.65, -1.4))


def build_bakery(r, prefix, level):
    """Bread for the town: a cottage with a big domed oven built on to its side and a tall flue;
    an awning over the bread rack when it is fine, and at its grandest its own little windmill
    behind, to grind the flour."""
    main = hall(r, f"{prefix}_Main", level, 3.4, 2.6, h=2.1, walls="plaster", roof_kind="thatch", pitch=42,
                at=(0.55, 0.3), door_x=0.55, windows=(-0.7,), chimney_x=1.2, timber=True)
    face = 0.3 + main["face"]
    hanging_sign(r, f"SM_{prefix}_Sign", level, "bread", 2.0, face, z=2.15)
    # The oven: half a dome of stone with its mouth to the front and a flue.
    bm = bmesh.new()
    squash = 0.45 if level == 0 else 0.85
    tag(bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=0.95,
                                  matrix=Matrix.Diagonal((1, 1, squash, 1))), 0)
    mesh_obj(f"SM_{prefix}_Oven", bm, [MAT_STONE], COL_RUINS, r, loc=(-1.85, 0.4, 0))
    if level == 0:
        rubble(r, f"SM_{prefix}_Oven_Rubble", (-1.6, 0.0), 0.8, 9, height=0.45)
        return footprint(6.4, 5.0, door=(1.1, -1.0))
    box(r, f"SM_{prefix}_Oven_Mouth", (0.5, 0.08, 0.4), (-1.85, -0.52, 0.32),
        MAT_HOLE if level == 1 else (MAT_GLOW_DIM if level == 2 else MAT_FLAME))
    flue = {1: 0.7, 2: 1.6}.get(level, 3.2)
    box(r, f"SM_{prefix}_Oven_Flue", (0.36, 0.36, flue), (-1.85, 0.85, 0.6 + flue / 2), MAT_STONE)
    if level >= 3:
        box(r, f"SM_{prefix}_Oven_Flue_Cap", (0.5, 0.5, 0.1), (-1.85, 0.85, 0.65 + flue), MAT_STONE)
        glow_light(r, f"{prefix}_Oven", (-1.85, -0.9, 0.5), energy=25)
        sacks(r, f"SM_{prefix}_Flour", 2.3, face - 0.35, 2)
        box(r, f"SM_{prefix}_Rack", (1.0, 0.4, 0.06), (-0.1, face - 0.55, 0.8), MAT_PLANK)
        for k in range(3):
            cyl(r, f"SM_{prefix}_Loaf{k}", 0.13, 0.12, (-0.45 + k * 0.33, face - 0.55, 0.9), MAT_BREAD,
                rot=(0, 90, 0), segs=8)
        box(r, f"SM_{prefix}_Woodpile", (0.9, 0.5, 0.5), (-1.85, -1.1, 0.25), MAT_CUTWOOD)
    if level >= 4:     # a striped awning over the window and rack
        for k in range(4):
            box(r, f"SM_{prefix}_Awning{k}", (0.3, 0.85, 0.05), (-0.55 + k * 0.3, face - 0.42, 2.0),
                MAT_CLOTH if k % 2 == 0 else MAT_CLOTH_GOLD, rot=(-22, 0, 0))
    if level >= 5:     # the windmill: a tapered stone tower with a cap and four sails
        m = group(r, f"GRP_{prefix}_Mill", (2.7, 1.8))
        top = 4.6
        cyl(m, f"SM_{prefix}_Mill_Tower", 0.95, top, (0, 0, top / 2), MAT_PLASTER, r2=0.7, segs=10)
        cyl(m, f"SM_{prefix}_Mill_Cap", 0.85, 0.9, (0, 0, top + 0.4), MAT_THATCH, r2=0.2, segs=10)
        box(m, f"SM_{prefix}_Mill_Window", (0.24, 0.06, 0.38), (0, -0.82, 2.6), MAT_GLOW)
        hub = (0, -1.0, top - 0.1)
        cyl(m, f"SM_{prefix}_Mill_Hub", 0.14, 0.3, hub, MAT_IRON, rot=(90, 0, 0), segs=8)
        for k in range(4):
            a = 20 + k * 90
            d = Vector((math.cos(math.radians(a)), 0, math.sin(math.radians(a))))
            c = Vector(hub) + d * 1.25 + Vector((0, -0.05, 0))
            box(m, f"SM_{prefix}_Mill_Sail{k}", (2.3, 0.05, 0.5), tuple(c), MAT_PLANK if k % 2 else MAT_SACK,
                rot=(0, -a, 0))
        banner(r, f"SM_{prefix}_Banner", 1.35, face - 0.02, 1.95, length=1.0, gold=True)
    return footprint(6.4, 5.0, door=(1.1, -1.0))


def build_chapel(r, prefix, level):
    """A stone chapel turned end-on to the street: its gable front with the door, buttresses at the
    corners and a round window high up; a square bell tower beside it, which gains a spire when
    the chapel is grand."""
    nave = gable_hall(r, f"{prefix}_Nave", level, 3.4, 5.2, h=3.0, walls="stone", roof_kind="slate",
                      fine_roof="slate_fine", grand_roof="slate_fine", pitch=56, at=(0.8, 0.4), door_x=0.0,
                      door_w=1.1, windows=(), attic=False)
    face = 0.4 + nave["face"]
    # The tower: stubs, then broken, then an open belfry, then roofed, then a spire.
    t = group(r, f"GRP_{prefix}_Tower", (-1.55, 0.1))
    s = 0.72
    if level == 0:
        for k, (u0, u1, at, axis) in enumerate([(-s, s, -s, "x"), (-s, s, s, "x"), (-s, s, -s, "y"), (-s, s, s, "y")]):
            wall(t, f"SM_{prefix}_Tower_Stub{k}", u0, u1, [round(random.uniform(0.3, 1.6), 2) for _ in range(3)],
                 MAT_STONE, at=at, axis=axis, thick=0.3)
        rubble(t, f"SM_{prefix}_Tower_Rubble", (0.2, -0.8), 0.8, 10, height=0.5)
        return footprint(5.2, 6.4, door=(0.8, -2.8))
    top = {1: 3.4, 2: 4.8}.get(level, 5.4)
    jag = [top, top * 0.8, top * 0.55] if level == 1 else [top, top]
    for k, (at, axis) in enumerate([(-s, "x"), (s, "x"), (-s, "y"), (s, "y")]):
        wall(t, f"SM_{prefix}_Tower_Wall{k}", -s, s, jag if k in (0, 3) else [top, top], MAT_STONE, at=at,
             axis=axis, thick=0.3)
    if level >= 2:     # the belfry openings, and the bell from level 3
        opening(t, f"SM_{prefix}_Belfry", 0.0, top - 0.75, 0.6, 0.8, -s - 0.16)
    if level >= 3:
        cyl(t, f"SM_{prefix}_Bell", 0.22, 0.34, (0, -s - 0.05, top - 0.8), MAT_GOLD, r2=0.08, segs=8)
        if level >= 5:
            cyl(t, f"SM_{prefix}_Spire", 1.0, 3.4, (0, 0, top + 1.7), MAT_SLATE_FINE, r2=0.0, segs=4, rot=(0, 0, 45))
            cyl(t, f"SM_{prefix}_Finial", 0.07, 0.45, (0, 0, top + 3.6), MAT_GOLD, segs=6)
        else:
            cyl(t, f"SM_{prefix}_Tower_Roof", 1.05, 1.3, (0, 0, top + 0.65), MAT_SLATE_FINE if level >= 4 else MAT_SLATE,
                r2=0.0, segs=4, rot=(0, 0, 45))
    # The gable front: corner buttresses, a round window, and lancets either side of the door.
    for k, x in enumerate((-0.95, 2.55)):
        buttress(r, f"SM_{prefix}_Buttress{k}", x, face + 0.05, 3.0 * (0.7 if level == 1 and k else 1.0))
    rz = nave["ridge"] - 1.3 if level >= 1 else 3.0
    if level >= 3:
        cyl(r, f"SM_{prefix}_Rose_Ring", 0.46, 0.06, (0.8, face - 0.03, rz), MAT_STONE, rot=(90, 0, 0), segs=12)
        cyl(r, f"SM_{prefix}_Rose", 0.36, 0.06, (0.8, face - 0.06, rz), MAT_GLOW if level >= 4 else MAT_GLOW_DIM,
            rot=(90, 0, 0), segs=12)
    else:
        cyl(r, f"SM_{prefix}_Rose", 0.36, 0.05, (0.8, face - 0.03, rz), MAT_HOLE, rot=(90, 0, 0), segs=10)
    for k, x in enumerate((0.1, 1.5)):
        lancet(r, f"SM_{prefix}_Lancet{k}", level, x, 1.4, face - 0.01, w=0.3, h=1.2)
    if level >= 5:
        for k, x in enumerate((0.1, 1.5)):
            banner(r, f"SM_{prefix}_Banner{k}", x, face - 0.02, 2.65, length=0.5, width=0.4, gold=True)
    if level == 1:
        debris(r, f"SM_{prefix}_Debris", (2.0, face - 0.9), 0.6)
    elif level == 2:
        lumber(r, f"SM_{prefix}_Lumber", 2.2, face - 1.0, 4)
    return footprint(5.2, 6.4, door=(0.8, -2.8))


def build_blacksmith(r, prefix, level):
    """The smithy: a low stone workshop with an open lean-to on its right, where the forge, the
    anvil and the quench barrel are."""
    main = hall(r, f"{prefix}_Main", level, 3.4, 3.0, h=2.4, walls="stone", roof_kind="slate", pitch=34,
                at=(-1.1, 0.4), door_x=0.3, windows=(-0.9,))
    face = 0.4 + main["face"]
    hanging_sign(r, f"SM_{prefix}_Sign", level, "anvil", -2.6, face, z=2.25)
    x0, x1, yb, yf = 0.6, 2.8, 1.8, -1.2           # the lean-to's walls and posts
    # The hearth, its chimney, the anvil and the quench barrel.
    hearth_h = 0.8 if level >= 1 else 0.45
    box(r, f"SM_{prefix}_Hearth", (1.2, 1.0, hearth_h), (2.0, 1.0, hearth_h / 2), MAT_STONE)
    if level >= 1:
        box(r, f"SM_{prefix}_Coals", (0.8, 0.6, 0.06), (2.0, 0.95, hearth_h + 0.02),
            MAT_CHAR if level == 1 else (MAT_EMBER if level == 2 else MAT_FLAME))
        stack = (main["ridge"] + 1.2) * (0.7 if level == 1 else 1.0)
        box(r, f"SM_{prefix}_Forge_Chimney", (0.7, 0.7, stack), (2.1, 1.35, stack / 2), MAT_STONE)
        if level >= 3:
            glow_light(r, f"{prefix}_Forge", (2.0, 0.6, 1.4), energy=60 if level >= 4 else 45)
    else:
        rubble(r, f"SM_{prefix}_Hearth_Rubble", (2.0, 1.0), 0.9, 10, height=0.5, planks=1)
    anvil_tip = (0, 70, 20) if level == 0 else (0, 0, 8)
    box(r, f"SM_{prefix}_Anvil_Block", (0.34, 0.34, 0.5), (1.5, -0.55, 0.25), MAT_TIMBER)
    box(r, f"SM_{prefix}_Anvil", (0.66, 0.24, 0.2), (1.5, -0.55, 0.6) if level else (1.9, -0.9, 0.12), MAT_IRON,
        rot=anvil_tip)
    barrel(r, f"SM_{prefix}_Quench", 2.55, -0.75, tipped=level == 0)
    # The lean-to: fallen, then one post and a slumped roof, then a gap, then whole.
    if level == 0:
        charred(r, f"SM_{prefix}_Lean_Charred", 1.7, 0.3, n=3, spread=0.9)
    else:
        posts = [(x1, yf), (x1, yb)] if level >= 2 else [(x1, yb)]
        for k, (x, y) in enumerate(posts):
            box(r, f"SM_{prefix}_Lean_Post{k}", (0.16, 0.16, 2.1), (x, y, 1.05), MAT_TIMBER)
        slope = math.degrees(math.atan2(0.45, x1 - x0))
        if level == 1:
            box(r, f"SM_{prefix}_Lean_Roof", (2.4, 1.8, 0.12), (1.7, 1.0, 1.55), MAT_PLANK, rot=(18, slope + 10, 0))
        else:
            parts = [(-1.35, 0.3), (0.85, 1.9)] if level == 2 else [(-1.35, 1.9)]
            for k, (y0, y1) in enumerate(parts):
                box(r, f"SM_{prefix}_Lean_Roof{k}", (2.5, y1 - y0, 0.12), (1.7, (y0 + y1) / 2 + 0.1, 2.25),
                    ROOFS["slate"] if level >= 4 else MAT_PLANK, rot=(0, slope, 0))
    if level == 1:
        debris(r, f"SM_{prefix}_Debris", (0.2, face - 0.9), 0.6)
    if level >= 3:   # tongs and hammers on the post, a crate of iron
        crate(r, f"SM_{prefix}_IronCrate", -3.0, face - 0.6, 0.5, turn=-10)
    if level >= 4:   # a rack of finished blades
        box(r, f"SM_{prefix}_Rack", (1.2, 0.12, 0.1), (-1.4, face - 0.75, 1.0), MAT_TIMBER)
        for k in range(3):
            box(r, f"SM_{prefix}_Blade{k}", (0.07, 0.04, 1.0), (-1.8 + k * 0.4, face - 0.8, 0.65), MAT_IRON)
        lamp(r, f"{prefix}_Lamp", (x1 - 0.1, yf - 0.1, 1.9))
    if level >= 5:   # a second, taller stack and a grindstone; a banner
        box(r, f"SM_{prefix}_Stack2", (0.6, 0.6, main["ridge"] + 2.0), (-2.2, 1.2, (main["ridge"] + 2.0) / 2), MAT_STONE)
        cyl(r, f"SM_{prefix}_Grindstone", 0.42, 0.14, (0.15, face - 1.0, 0.5), MAT_STONE, rot=(0, 90, 0), segs=12)
        banner(r, f"SM_{prefix}_Banner", -0.6, face - 0.02, 2.3, length=1.0)
    return footprint(6.2, 5.0, door=(-0.8, -1.1))


def stall(r, name, level, x, y, turn, cloth):
    """A market stall: four posts, a counter and a sloping cloth roof."""
    g = group(r, f"GRP_{name}", (x, y), turn)
    if level == 0:   # flattened: posts in the dirt, the cloth on the ground, smashed crates
        for k in range(3):
            box(g, f"SM_{name}_Post{k}", (0.1, 0.1, 1.8), (random.uniform(-0.6, 0.6), random.uniform(-0.4, 0.4), 0.06),
                MAT_TIMBER, rot=(90, 0, random.uniform(0, 180)))
        box(g, f"SM_{name}_Cloth", (1.4, 1.0, 0.03), (0.1, -0.1, 0.03), cloth, rot=(0, 0, 17))
        rubble(g, f"SM_{name}_Crates", (0.5, 0.4), 0.45, 4, height=0.3, planks=3)
        return
    lean = (0, 14, 0) if level == 1 else (0, 0, 0)
    f = group(g, f"GRP_{name}_Frame", (0, 0), 0)
    f.rotation_euler = tuple(math.radians(a) for a in lean)
    for k, (px, py, ph) in enumerate([(-0.8, -0.5, 2.0), (0.8, -0.5, 2.0), (-0.8, 0.5, 1.6), (0.8, 0.5, 1.6)]):
        if level == 1 and k == 1:
            continue
        box(f, f"SM_{name}_Post{k}", (0.1, 0.1, ph), (px, py, ph / 2), MAT_TIMBER)
    box(f, f"SM_{name}_Counter", (1.6, 0.45, 0.85), (0, -0.4, 0.43), MAT_PLANK)
    strips = 4
    for k in range(strips):
        if level == 1 and k >= 2:
            continue
        mat = cloth if (k % 2 == 0 or level < 3) else MAT_CLOTH_GOLD
        if level == 2 and k == 3:
            mat = MAT_PLANK   # patched with a board
        box(f, f"SM_{name}_Awning{k}", (1.8 / strips, 1.25, 0.04), (-0.9 + (k + 0.5) * 1.8 / strips, 0.0, 1.85), mat,
            rot=(-18, 0, 0))
    if level >= 3:   # goods on the counter
        goods = [MAT_FLOWER, MAT_BREAD, MAT_BUSH, MAT_CLOTH_GOLD]
        for k in range(4):
            box(f, f"SM_{name}_Goods{k}", (0.26, 0.22, 0.14), (-0.55 + k * 0.37, -0.45, 0.92), goods[k])


def build_market(r, prefix, level):
    """The market: stalls in a row; a lantern post, bunting and a little counting house behind
    them as it grows."""
    stalls = [(-1.6, 0.25, 6, MAT_CLOTH), (0.35, 0.55, -4, MAT_CLOTH_GOLD), (2.0, -0.25, -10, MAT_CLOTH)]
    shown = {0: 3, 1: 2, 2: 2}.get(level, 3)
    for k, (x, y, turn, cloth) in enumerate(stalls):
        stall(r, f"{prefix}_Stall{k}", level if k < shown else 0, x, y, turn, cloth)
    if level >= 3:
        for k, (x, y) in enumerate([(-2.1, -1.2), (-1.5, -1.35), (2.2, -1.5)]):
            crate(r, f"SM_{prefix}_Crate{k}", x, y, 0.45, turn=random.uniform(-20, 20))
        sacks(r, f"SM_{prefix}_Sacks", 0.9, -1.4, 2)
    elif level >= 1:
        debris(r, f"SM_{prefix}_Debris", (1.9, -1.2), 0.55, planks=2)
    if level >= 4:   # a lantern post and bunting
        cyl(r, f"SM_{prefix}_LampPost", 0.07, 2.4, (-0.55, -1.6, 1.2), MAT_TIMBER, segs=6)
        lamp(r, f"{prefix}_Lamp", (-0.55, -1.75, 2.15))
        for k in range(7):
            t = k / 6
            box(r, f"SM_{prefix}_Bunting{k}", (0.16, 0.03, 0.2), (-2.4 + t * 4.8, 0.95, 2.35 - math.sin(t * math.pi) * 0.35),
                MAT_CLOTH if k % 2 else MAT_CLOTH_GOLD)
        for k, x in enumerate((-2.4, 2.4)):
            cyl(r, f"SM_{prefix}_Bunting_Pole{k}", 0.05, 2.6, (x, 0.95, 1.3), MAT_TIMBER, segs=6)
    if level >= 5:   # a counting house behind the stalls, and flags
        hall(r, f"{prefix}_House", 3, 2.6, 1.6, h=2.0, walls="plaster", roof_kind="slate", pitch=40, at=(0.1, 1.55),
             door_x=None, windows=(-0.6, 0.6))
        for k, x in enumerate((-2.25, 2.35)):
            flag(r, f"SM_{prefix}_Flag{k}", (x, -1.8, 0.0), 3.0)
    return footprint(5.0, 4.4, door=None)


def build_watchtower(r, prefix, level):
    """An old stone lookout just outside town: a ring of rubble, then rebuilt course by course to a
    crenellated tower with a beacon, and a roofed one flying a flag when grand."""
    R, segs = 1.05, 10
    heights = {0: None, 1: 2.6, 2: 3.4, 3: 4.2, 4: 4.2, 5: 5.2}[level]
    for i in range(segs):
        a = i / segs * math.tau
        if level == 0:
            h = [1.2, 0.8, 0.4, 0.3, 0.5, 0.9, 1.1, 0.6, 0.35, 0.7][i]
        elif level == 1:
            h = heights * [1.0, 0.85, 0.5, 0.35, 0.3, 0.55, 0.8, 1.0, 1.0, 0.95][i]
        else:
            h = heights
        box(r, f"SM_{prefix}_Stone{i}", (0.72, 0.45, h), (math.cos(a) * R, math.sin(a) * R, h / 2), MAT_STONE,
            rot=(0, 0, math.degrees(a) + 90))
        if level >= 3 and i % 2 == 0:   # merlons
            box(r, f"SM_{prefix}_Merlon{i}", (0.5, 0.5, 0.45), (math.cos(a) * R, math.sin(a) * R, h + 0.22), MAT_STONE,
                rot=(0, 0, math.degrees(a) + 90))
    box(r, f"SM_{prefix}_Floor", (1.8, 1.8, 0.04), (0, 0, 0.03), MAT_FLOOR)
    if level == 0:
        rubble(r, f"SM_{prefix}_Rubble", (1.2, -1.2), 0.9, 14, height=0.5)
        return footprint(3.6, 3.6, door=None)
    if level <= 2:   # a ladder up the side while it is rebuilt
        for k, dx in enumerate((-0.18, 0.18)):
            box(r, f"SM_{prefix}_Ladder_Rail{k}", (0.06, 0.06, heights + 0.4), (0.3 + dx, -1.55, heights / 2), MAT_PLANK,
                rot=(-12, 0, 0))
    if level == 1:
        rubble(r, f"SM_{prefix}_Rubble", (1.3, -1.1), 0.7, 9, height=0.4)
    if level >= 2:   # a plank platform on top
        box(r, f"SM_{prefix}_Platform", (2.2, 2.2, 0.1), (0, 0, heights + 0.02), MAT_PLANK)
    if level >= 2:
        opening(r, f"SM_{prefix}_Door", 0.0, 0.85, 0.7, 1.6, -R - 0.24)
    if level >= 4:   # a beacon brazier and a banner down the front
        cyl(r, f"SM_{prefix}_Brazier", 0.3, 0.3, (0, 0, heights + 0.25), MAT_IRON, r2=0.4, segs=8)
        box(r, f"SM_{prefix}_Beacon", (0.4, 0.4, 0.2), (0, 0, heights + 0.45), MAT_FLAME)
        glow_light(r, f"{prefix}_Beacon", (0, -0.6, heights + 0.9), energy=80, color=(1.0, 0.55, 0.25))
        banner(r, f"SM_{prefix}_Banner", 0.0, -R - 0.2, heights - 0.4, length=1.4)
    if level >= 5:   # a conical roof on posts above the battlements, and a flag
        for k in range(4):
            a = k / 4 * math.tau + 0.4
            box(r, f"SM_{prefix}_Roof_Post{k}", (0.12, 0.12, 1.3), (math.cos(a) * 0.85, math.sin(a) * 0.85, heights + 0.7),
                MAT_TIMBER)
        cyl(r, f"SM_{prefix}_Roof", 1.45, 1.5, (0, 0, heights + 2.0), MAT_SLATE_FINE, r2=0.0, segs=10)
        flag(r, f"SM_{prefix}_Flag", (0, 0, heights + 2.6), 1.6)
    return footprint(3.6, 3.6, door=None)


def build_house(r, prefix, level, width=3.4, depth=2.6, height=2.1, walls="plaster", roof="thatch", storeys=1):
    """An ordinary house, for filling the town out: one hall, a chimney, a door and windows."""
    W = width / 2
    hall(r, f"{prefix}_Main", level, width, depth, h=height, storeys=storeys, walls=walls, roof_kind=roof,
         pitch=40, door_x=-W * 0.45, windows=(W * 0.45,), chimney_x=W - 0.45)
    return footprint(width + 1.2, depth + 1.4, door=(-W * 0.45, -depth / 2))


BUILDING_KINDS = {
    "inn": build_inn, "town_hall": build_town_hall, "library": build_library, "blacksmith": build_blacksmith,
    "tavern": build_tavern, "apothecary": build_apothecary, "bakery": build_bakery, "chapel": build_chapel,
    "market": build_market, "watchtower": build_watchtower, "house": build_house,
}
