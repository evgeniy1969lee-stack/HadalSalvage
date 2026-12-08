# -*- coding: utf-8 -*-
"""
HADAL SALVAGE - Sector 2 (Aquatis) modular kit generator.
Run:  blender -b --python generate_sector2.py -- <fbx_out_dir> <blend_path> <preview_dir>

Conventions (hadal-blender-metrics):
  * Unit Scale = 1.0 (metres). All geometry is built directly in final-size world coordinates,
    so object scale = (1,1,1) and rotation = 0 (== Apply Scale & Rotation already done).
  * Blender axes: X lateral, Y = travel direction (module runs 0..N along +Y), Z up.
  * Origin of every module = centre of the ENTRY doorway threshold, on the floor (Z=0 is the walkable top).
  * Doorway clear opening 1.4 x 2.2 m. Straight/window: inner clear 3.0 x 3.2, outer 3.4, length 4.0.
  * FBX export: -Z forward, Y up, apply transform (Unity orientation).
  * Material slots on every mesh, always in this order:
        0 M_RustySteel, 1 M_GrateFloor, 2 M_CrackedGlass, 3 M_Brass
"""
import bpy, bmesh, math, os, sys, random
from mathutils import Vector, Matrix, Quaternion

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
FBX_DIR = argv[0] if len(argv) > 0 else os.path.abspath("fbx_out")
BLEND_PATH = argv[1] if len(argv) > 1 else os.path.abspath("Sector2.blend")
PREVIEW_DIR = argv[2] if len(argv) > 2 else os.path.abspath("previews")
for d in (FBX_DIR, os.path.dirname(BLEND_PATH), PREVIEW_DIR):
    os.makedirs(d, exist_ok=True)

RUST, GRATE, GLASS, BRASS, WOOD, WATER = 0, 1, 2, 3, 4, 5
MAT_DEFS = [
    ("M_RustySteel", (0.30, 0.17, 0.10, 1.0), 0.65, 0.8),
    ("M_GrateFloor", (0.10, 0.12, 0.12, 1.0), 0.85, 0.7),
    ("M_CrackedGlass", (0.45, 0.70, 0.75, 0.35), 0.05, 0.0),
    ("M_Brass", (0.62, 0.45, 0.16, 1.0), 0.95, 0.4),
    ("M_Wood", (0.33, 0.22, 0.12, 1.0), 0.0, 0.9),   # crate only (slot 4)
    ("M_Water", (0.05, 0.25, 0.30, 0.55), 0.0, 0.05),  # water plane only (slot 4)
]

DOOR_W, DOOR_H = 1.4, 2.2
IN_W, IN_H = 3.0, 3.2
FLOOR_BOT = -0.4


def make_materials():
    mats = []
    for name, col, metal, rough in MAT_DEFS:
        m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = col
            bsdf.inputs["Metallic"].default_value = metal
            bsdf.inputs["Roughness"].default_value = rough
            if "Alpha" in bsdf.inputs:
                bsdf.inputs["Alpha"].default_value = col[3]
        m.diffuse_color = col
        mats.append(m)
    return mats


MATS = make_materials()


class B:
    """Mesh builder: one bmesh, material index per primitive."""

    def __init__(s):
        s.bm = bmesh.new()

    def _tag(s, n0, m):
        s.bm.faces.ensure_lookup_table()
        for f in s.bm.faces[n0:]:
            f.material_index = m

    def box(s, x0, x1, y0, y1, z0, z1, m=RUST):
        if x1 <= x0 or y1 <= y0 or z1 <= z0:
            return
        n0 = len(s.bm.faces)
        M = Matrix.LocRotScale(Vector(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)), None,
                               Vector((x1 - x0, y1 - y0, z1 - z0)))
        bmesh.ops.create_cube(s.bm, size=1.0, matrix=M)
        s._tag(n0, m)

    def box_rot(s, center, dims, rot=None, m=RUST):
        n0 = len(s.bm.faces)
        M = Matrix.LocRotScale(Vector(center), rot, Vector(dims))
        bmesh.ops.create_cube(s.bm, size=1.0, matrix=M)
        s._tag(n0, m)

    def cyl(s, p0, p1, r0, r1=None, m=RUST, seg=12, caps=True):
        p0, p1 = Vector(p0), Vector(p1)
        d = p1 - p0
        L = d.length
        if L < 1e-5:
            return
        q = Vector((0, 0, 1)).rotation_difference(d)
        M = Matrix.Translation((p0 + p1) / 2) @ q.to_matrix().to_4x4()
        n0 = len(s.bm.faces)
        bmesh.ops.create_cone(s.bm, cap_ends=caps, cap_tris=False, segments=seg, radius1=r0,
                              radius2=(r0 if r1 is None else r1), depth=L, matrix=M)
        s._tag(n0, m)

    def sphere(s, c, r, m=RUST, u=14, v=8):
        n0 = len(s.bm.faces)
        bmesh.ops.create_uvsphere(s.bm, u_segments=u, v_segments=v, radius=r,
                                  matrix=Matrix.Translation(Vector(c)))
        s._tag(n0, m)

    def prism(s, pts, axis, a0, a1, m=RUST):
        """Extrude convex 2D profile along axis. axis 'z': pts=(x,y); axis 'x': pts=(y,z)."""
        def P(p, a):
            return Vector((p[0], p[1], a)) if axis == 'z' else Vector((a, p[0], p[1]))
        n0 = len(s.bm.faces)
        lo = [s.bm.verts.new(P(p, a0)) for p in pts]
        hi = [s.bm.verts.new(P(p, a1)) for p in pts]
        n = len(pts)
        s.bm.faces.new(lo)
        s.bm.faces.new(list(reversed(hi)))
        for i in range(n):
            j = (i + 1) % n
            s.bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
        s._tag(n0, m)

    def tube(s, pts, r, m=RUST, seg=10, joints=True):
        for a, b in zip(pts[:-1], pts[1:]):
            s.cyl(a, b, r, m=m, seg=seg)
        if joints:
            for p in pts[1:-1]:
                s.sphere(p, r * 1.02, m=m, u=seg, v=6)

    def finish(s, name, coll, extra=()):
        bmesh.ops.recalc_face_normals(s.bm, faces=s.bm.faces)
        me = bpy.data.meshes.new(name)
        s.bm.to_mesh(me)
        s.bm.free()
        for mt in MATS[:4] + [MATS[i] for i in extra]:
            me.materials.append(mt)
        ob = bpy.data.objects.new(name, me)
        coll.objects.link(ob)
        return ob


# ---------------------------------------------------------------- shared pieces
def wall(b, axis, t0, t1, u0, u1, z0, z1, door_at=None, m=RUST):
    """Wall slab thin along `axis` ('x' or 'y'), spanning u0..u1 laterally. Optional doorway centred at door_at."""
    def bx(t0_, t1_, u0_, u1_, za, zb, mm):
        if axis == 'y':
            b.box(u0_, u1_, t0_, t1_, za, zb, mm)
        else:
            b.box(t0_, t1_, u0_, u1_, za, zb, mm)

    if door_at is None:
        bx(t0, t1, u0, u1, z0, z1, m)
        return
    dl, dr = door_at - DOOR_W / 2, door_at + DOOR_W / 2
    bx(t0, t1, u0, dl, z0, z1, m)
    bx(t0, t1, dr, u1, z0, z1, m)
    bx(t0, t1, dl, dr, DOOR_H, z1, m)
    bx(t0, t1, dl, dr, z0, 0.0, m)  # threshold stays closed below floor
    # brass door trim, proud of the wall faces
    e = 0.04
    tt0, tt1 = t0 - e, t1 + e
    bx(tt0, tt1, dl - 0.06, dl, 0.0, DOOR_H + 0.06, BRASS)
    bx(tt0, tt1, dr, dr + 0.06, 0.0, DOOR_H + 0.06, BRASS)
    bx(tt0, tt1, dl - 0.06, dr + 0.06, DOOR_H, DOOR_H + 0.06, BRASS)


def grate_floor(b, x0, x1, y0, y1):
    b.box(x0, x1, y0, y1, FLOOR_BOT, -0.2, RUST)          # base slab / drip pan bottom
    r = 0.08
    b.box(x0, x1, y0, y0 + r, -0.2, -0.04, RUST)           # pan rim
    b.box(x0, x1, y1 - r, y1, -0.2, -0.04, RUST)
    b.box(x0, x0 + r, y0, y1, -0.2, -0.04, RUST)
    b.box(x1 - r, x1, y0, y1, -0.2, -0.04, RUST)
    x = x0 + r + 0.04
    while x < x1 - r - 0.02:                               # long bars
        b.box(x, x + 0.035, y0 + r, y1 - r, -0.05, 0.0, GRATE)
        x += 0.12
    y = y0 + r + 0.1
    while y < y1 - r - 0.02:                               # cross bars
        b.box(x0 + r, x1 - r, y, y + 0.03, -0.08, -0.02, GRATE)
        y += 0.45


def rib(b, side, yc, hw=1.5, depth=0.2, z1=3.0):
    s = -1 if side == 'L' else 1
    pts = [(s * hw, yc - 0.16), (s * hw, yc + 0.16), (s * (hw - depth), yc + 0.06), (s * (hw - depth), yc - 0.06)]
    if s > 0:
        pts = list(reversed(pts))
    b.prism(pts, 'z', 0.0, z1, RUST)
    b.box(min(s * hw, s * (hw - depth)) - 0.0, max(s * hw, s * (hw - depth)) + 0.0, yc - 0.18, yc + 0.18, z1, z1 + 0.06, BRASS)


def ceiling_pipes(b, y0, y1):
    specs = [(-0.9, 2.95, 0.18, RUST), (-0.4, 3.04, 0.11, BRASS), (0.9, 2.86, 0.26, RUST)]
    for x, z, r, m in specs:
        b.cyl((x, y0, z), (x, y1, z), r, m=m, seg=14)
        y = y0 + 0.9
        while y < y1 - 0.4:
            b.cyl((x, y - 0.06, z), (x, y + 0.06, z), r + 0.05, m=BRASS, seg=14)
            y += 1.1


def corridor_shell(b, y0, y1, left_wall=True):
    # outer walls 0.2 thick, inner clear 3.0 wide, floor slab, ceiling plate
    if left_wall:
        b.box(-1.7, -1.5, y0, y1, FLOOR_BOT, IN_H, RUST)
    b.box(1.5, 1.7, y0, y1, FLOOR_BOT, IN_H, RUST)
    b.box(-1.7, 1.7, y0, y1, IN_H, IN_H + 0.2, RUST)
    grate_floor(b, -1.5, 1.5, y0, y1)


# ---------------------------------------------------------------- modules
def build_straight(coll):
    b = B()
    corridor_shell(b, 0, 4)
    wall(b, 'y', 0.0, 0.2, -1.5, 1.5, 0.0, IN_H, door_at=0.0)
    wall(b, 'y', 3.8, 4.0, -1.5, 1.5, 0.0, IN_H, door_at=0.0)
    for yc in (1.0, 2.0, 3.0):
        rib(b, 'L', yc)
        rib(b, 'R', yc)
        b.box(-1.5, 1.5, yc - 0.09, yc + 0.09, 3.0, 3.2, RUST)
    ceiling_pipes(b, 0.0, 4.0)
    return [b.finish("Corridor_Straight_4m", coll)]


def build_window(coll):
    b = B()
    corridor_shell(b, 0, 4, left_wall=False)
    wy0, wy1, wz0, wz1 = 0.7, 3.3, 0.8, 2.8
    b.box(-1.7, -1.5, 0.0, wy0, FLOOR_BOT, IN_H)
    b.box(-1.7, -1.5, wy1, 4.0, FLOOR_BOT, IN_H)
    b.box(-1.7, -1.5, wy0, wy1, FLOOR_BOT, wz0)
    b.box(-1.7, -1.5, wy0, wy1, wz1, IN_H)
    # massive frame (0.5 deep, 0.25 wide)
    fx0, fx1 = -1.95, -1.4
    b.box(fx0, fx1, wy0 - 0.25, wy1 + 0.25, wz0 - 0.25, wz0)
    b.box(fx0, fx1, wy0 - 0.25, wy1 + 0.25, wz1, wz1 + 0.25)
    b.box(fx0, fx1, wy0 - 0.25, wy0, wz0, wz1)
    b.box(fx0, fx1, wy1, wy1 + 0.25, wz0, wz1)
    for i in range(9):  # brass bolts
        y = wy0 + 0.1 + i * (wy1 - wy0 - 0.2) / 8
        b.cyl((-1.4, y, wz0 - 0.125), (-1.34, y, wz0 - 0.125), 0.04, m=BRASS, seg=8)
        b.cyl((-1.4, y, wz1 + 0.125), (-1.34, y, wz1 + 0.125), 0.04, m=BRASS, seg=8)
    # remaining pane piece (upper right triangle) + sharp shards
    b.prism([(wy1 - 1.2, wz1), (wy1, wz1), (wy1, wz1 - 0.9)], 'x', -1.62, -1.58, GLASS)
    rng = random.Random(7)

    def shard(base, direction):
        d = Vector(direction) + Vector((rng.uniform(-.25, .25), rng.uniform(-.25, .25), rng.uniform(-.2, .2)))
        d.normalize()
        L = rng.uniform(0.18, 0.6)
        b.cyl(base, Vector(base) + d * L, rng.uniform(0.035, 0.085), 0.0, m=GLASS, seg=3)

    for i in range(14):
        shard((-1.6, rng.uniform(wy0, wy1), wz0), (0, 0, 1))
    for i in range(9):
        shard((-1.6, rng.uniform(wy0, wy1 - 1.2), wz1), (0, 0, -1))
    for i in range(6):
        shard((-1.6, wy0, rng.uniform(wz0, wz1)), (0, 1, 0))
        shard((-1.6, wy1, rng.uniform(wz0, wz1 - 0.9)), (0, -1, 0))
    wall(b, 'y', 0.0, 0.2, -1.5, 1.5, 0.0, IN_H, door_at=0.0)
    wall(b, 'y', 3.8, 4.0, -1.5, 1.5, 0.0, IN_H, door_at=0.0)
    for yc in (0.4, 3.6):
        rib(b, 'R', yc)
    ceiling_pipes(b, 0.0, 4.0)
    return [b.finish("Corridor_Window_4m", coll)]


def hub_shell(b):
    """4x4 hub, 0.5 thick walls, inner 3.0x3.0. Entry on y=0 face at x=0."""
    grate_floor(b, -1.5, 1.5, 0.5, 3.5)
    b.box(-2.0, 2.0, 0.0, 4.0, FLOOR_BOT, -0.2, RUST)
    b.box(-2.0, 2.0, 0.0, 4.0, IN_H, IN_H + 0.3, RUST)
    wall(b, 'y', 0.0, 0.5, -2.0, 2.0, FLOOR_BOT, IN_H, door_at=0.0)
    for sx in (-1.2, 1.2):  # corner columns
        for y in (0.75, 3.25):
            b.box(sx - 0.14, sx + 0.14, y - 0.14, y + 0.14, 0.0, IN_H, RUST)
            b.box(sx - 0.17, sx + 0.17, y - 0.17, y + 0.17, 0.0, 0.12, BRASS)


def build_corner(coll):
    b = B()
    hub_shell(b)
    wall(b, 'y', 3.5, 4.0, -2.0, 2.0, FLOOR_BOT, IN_H)                       # back closed
    wall(b, 'x', 1.5, 2.0, 0.0, 4.0, FLOOR_BOT, IN_H, door_at=2.0)         # right exit
    wall(b, 'x', -2.0, -1.5, 0.0, 4.0, FLOOR_BOT, IN_H)                       # left closed
    b.tube([(-0.9, 0.0, 3.0), (-0.9, 3.0, 3.0), (1.5, 3.0, 3.0)], 0.2, seg=14)
    b.cyl((-0.9, 0.5, 3.0), (-0.9, 0.62, 3.0), 0.26, m=BRASS, seg=14)
    return [b.finish("Corridor_Corner_L", coll)]


def build_tee(coll):
    b = B()
    hub_shell(b)
    wall(b, 'y', 3.5, 4.0, -2.0, 2.0, FLOOR_BOT, IN_H)                       # back closed
    wall(b, 'x', 1.5, 2.0, 0.0, 4.0, FLOOR_BOT, IN_H, door_at=2.0)           # right exit
    wall(b, 'x', -2.0, -1.5, 0.0, 4.0, FLOOR_BOT, IN_H, door_at=2.0)         # left exit
    b.cyl((-1.5, 3.3, 2.6), (1.5, 3.3, 2.6), 0.16, m=RUST, seg=12)
    for x in (-1.0, 0.0, 1.0):
        b.cyl((x, 3.22, 2.6), (x, 3.38, 2.6), 0.23, m=BRASS, seg=12)
    b.cyl((0.0, 3.3, 2.6), (0.0, 3.3, 3.2), 0.1, m=BRASS, seg=10)
    return [b.finish("Corridor_T_Junction", coll)]


def cable(b, start, end, amp, r, seed):
    rng = random.Random(seed)
    pts = []
    n = 8
    ph = rng.uniform(0, 6.28)
    for i in range(n + 1):
        t = i / n
        p = Vector(start).lerp(Vector(end), t)
        p.x += amp * math.sin(t * math.pi * 1.4 + ph)
        p.y += amp * 0.6 * math.sin(t * math.pi * 2.0 + ph)
        pts.append(p)
    b.tube(pts, r, m=RUST, seg=8, joints=True)
    b.cyl(pts[-1], pts[-1] + Vector((0, 0, -0.14)), r * 1.5, r * 0.5, m=BRASS, seg=8)  # frayed copper tip


def build_powerbay(coll):
    b = B()
    H = 5.0
    grate_floor(b, -3.6, 3.6, 0.4, 7.6)
    b.box(-4.0, 4.0, 0.0, 8.0, FLOOR_BOT, -0.2, RUST)
    b.box(-4.0, 4.0, 0.0, 8.0, H, H + 0.4, RUST)
    wall(b, 'y', 0.0, 0.4, -4.0, 4.0, FLOOR_BOT, H, door_at=0.0)
    wall(b, 'y', 7.6, 8.0, -4.0, 4.0, FLOOR_BOT, H, door_at=0.0)
    wall(b, 'x', -4.0, -3.6, 0.0, 8.0, FLOOR_BOT, H)
    wall(b, 'x', 3.6, 4.0, 0.0, 8.0, FLOOR_BOT, H)
    for sx in (-3.3, 3.3):
        for y in (0.7, 3.0, 5.0, 7.3):
            b.box(sx - 0.25, sx + 0.25, y - 0.25, y + 0.25, 0.0, H, RUST)
            b.box(sx - 0.3, sx + 0.3, y - 0.3, y + 0.3, 0.0, 0.15, BRASS)
    for y in (1.0, 3.0, 5.0, 7.0):
        b.box(-3.6, 3.6, y - 0.18, y + 0.18, H - 0.5, H, RUST)
    # turbine along Y
    zc = 1.75
    b.cyl((0, 1.6, zc), (0, 6.4, zc), 1.15, m=RUST, seg=24)
    b.cyl((0, 0.9, zc), (0, 1.6, zc), 0.45, 1.15, m=RUST, seg=24)
    b.cyl((0, 6.4, zc), (0, 6.9, zc), 1.15, 0.5, m=RUST, seg=24)
    for y in (1.7, 2.9, 4.1, 5.3, 6.3):
        b.cyl((0, y - 0.07, zc), (0, y + 0.07, zc), 1.3, m=BRASS, seg=24)
    for y0 in (2.3, 5.0):
        b.box(-1.45, 1.45, y0, y0 + 0.5, 0.0, 0.95, RUST)
    for i in range(10):  # intake blades
        a = i * math.tau / 10
        rot = Quaternion((0, 1, 0), a)
        c = Vector((math.sin(a) * 0.42, 0.95, zc + math.cos(a) * 0.42))
        b.box_rot(c, (0.12, 0.04, 0.7), Quaternion((0, 1, 0), a) @ Quaternion((0, 0, 1), 0.0), RUST)
    b.cyl((0, 0.85, zc), (0, 1.0, zc), 0.12, m=BRASS, seg=12)
    # steam pipes up from the turbine
    b.tube([(0.0, 3.6, zc + 1.15), (0.0, 3.6, 4.2), (1.8, 3.6, 4.2), (1.8, 3.6, H)], 0.28, seg=14)
    b.tube([(0.0, 4.8, zc + 1.15), (0.0, 4.8, 3.9), (-1.8, 4.8, 3.9), (-1.8, 4.8, H)], 0.22, seg=14)
    # wall control cabinet with brass dials (right wall)
    b.box(3.0, 3.6, 3.0, 4.6, 0.0, 2.2, RUST)
    for i in range(3):
        for j in range(2):
            y = 3.3 + i * 0.45
            z = 1.4 + j * 0.45
            b.cyl((3.0, y, z), (2.94, y, z), 0.12, m=BRASS, seg=14)
    # torn cables hanging from the ceiling
    anchors = [(-2.6, 2.0), (-2.2, 3.6), (-1.0, 6.9), (1.2, 1.3), (2.4, 5.6), (2.8, 2.4), (0.4, 7.2), (-2.9, 5.5)]
    for i, (x, y) in enumerate(anchors):
        cable(b, (x, y, H), (x, y, 0.2 + (i % 3) * 0.35), 0.18, 0.035 + 0.01 * (i % 2), 100 + i)
    w = B()  # flooded: separate water plane (swap for the URP water shader in Unity)
    w.box(-3.6, 3.6, 0.4, 7.6, 0.57, 0.60, 4)  # slot 4 = M_Water
    return [b.finish("Room_PowerBay_8x8", coll), w.finish("Room_PowerBay_8x8_Water", coll, extra=(WATER,))]


def build_locker(coll):
    W, D, Hh = 0.9, 0.6, 2.0
    b = B()
    b.box(-W / 2, W / 2, D / 2 - 0.03, D / 2, 0.1, Hh, RUST)                 # back (+Y)
    b.box(-W / 2, -W / 2 + 0.04, -D / 2, D / 2, 0.1, Hh, RUST)
    b.box(W / 2 - 0.04, W / 2, -D / 2, D / 2, 0.1, Hh, RUST)
    b.box(-W / 2, W / 2, -D / 2, D / 2, Hh - 0.05, Hh, RUST)
    b.box(-W / 2, W / 2, -D / 2, D / 2, 0.1, 0.16, RUST)
    b.box(-W / 2 + 0.04, W / 2 - 0.04, -D / 2 + 0.05, D / 2 - 0.03, 1.5, 1.53, RUST)   # shelf
    b.cyl((-0.38, 0.0, 1.78), (0.38, 0.0, 1.78), 0.015, m=BRASS, seg=8)              # hanger rail
    for x in (-0.38, 0.38):
        for y in (-0.25, 0.25):
            b.box(x - 0.04, x + 0.04, y - 0.04, y + 0.04, 0.0, 0.1, RUST)             # feet
    b.box(-W / 2, -W / 2 + 0.07, -D / 2 - 0.0, -D / 2 + 0.03, 0.1, Hh, RUST)           # front frame
    b.box(W / 2 - 0.07, W / 2, -D / 2, -D / 2 + 0.03, 0.1, Hh, RUST)
    body = b.finish("Prop_Locker", coll)

    d = B()  # door, local origin = hinge (hinge pin on the left edge, front face -Y)
    dw, dh, t = W - 0.06, 1.76, 0.035
    z0, z1 = 0.12, 1.88
    d.box(0, 0.05, -t, 0, z0, z1, RUST)
    d.box(dw - 0.05, dw, -t, 0, z0, z1, RUST)
    d.box(0, dw, -t, 0, z0, 1.1, RUST)
    d.box(0, dw, -t, 0, 1.72, z1, RUST)
    for i in range(7):  # louvres, narrow slits between
        z = 1.1 + i * 0.09
        d.box_rot((dw / 2, -t / 2, z + 0.045), (dw - 0.1, 0.05, 0.015),
                  Quaternion((1, 0, 0), math.radians(-35)), RUST)
    d.cyl((dw - 0.12, -t - 0.02, 1.0), (dw - 0.12, -t - 0.02, 1.25), 0.014, m=BRASS, seg=8)
    d.cyl((dw - 0.12, -t, 1.0), (dw - 0.12, -t - 0.03, 1.0), 0.012, m=BRASS, seg=8)
    d.cyl((dw - 0.12, -t, 1.25), (dw - 0.12, -t - 0.03, 1.25), 0.012, m=BRASS, seg=8)
    for z in (0.4, 1.0, 1.6):
        d.cyl((0.0, -t / 2, z - 0.05), (0.0, -t / 2, z + 0.05), 0.02, m=BRASS, seg=8)
    door = d.finish("Prop_Locker_Door", coll)
    # Built facing -Y; rotate 180 deg about Z (baked into the meshes) so the front faces +Y = Unity +Z.
    rot = Matrix.Rotation(math.pi, 4, 'Z')
    body.data.transform(rot)
    door.data.transform(rot)
    door.location = (W / 2 - 0.03, D / 2, 0.0)  # hinge pin stays on the viewer's left
    return [body, door]


def build_crate(coll):
    b = B()
    S, Hh = 1.0, 0.8
    rng = random.Random(3)
    h = S / 2
    for ix in (-h + 0.04, h - 0.04):
        for iy in (-h + 0.04, h - 0.04):
            b.box(ix - 0.04, ix + 0.04, iy - 0.04, iy + 0.04, 0.0, Hh, WOOD)
    n = 5
    ph = Hh / n
    for i in range(n):
        z0 = i * ph + 0.008
        z1 = (i + 1) * ph - 0.008
        for sgn in (-1, 1):
            j = rng.uniform(-0.006, 0.006)
            b.box(-h + 0.08, h - 0.08, sgn * h - 0.02 + j, sgn * h + 0.02 + j, z0, z1, WOOD)
            b.box(sgn * h - 0.02 + j, sgn * h + 0.02 + j, -h + 0.08, h - 0.08, z0, z1, WOOD)
    for i in range(6):  # top planks
        x0 = -h + i * (S / 6) + 0.006
        b.box(x0, x0 + S / 6 - 0.012, -h, h, Hh, Hh + 0.03, WOOD)
    b.box(-h + 0.0, h, -h + 0.0, h, 0.0, 0.03, WOOD)
    for sgn in (-1, 1):  # brass straps
        b.box(-h - 0.005, h + 0.005, sgn * (h - 0.35) - 0.04, sgn * (h - 0.35) + 0.04, Hh - 0.002, Hh + 0.04, BRASS)
    for ix in (-1, 1):
        for iy in (-1, 1):
            b.box(ix * h - 0.05 * ix - 0.05, ix * h - 0.05 * ix + 0.05, iy * h - 0.05 * iy - 0.05,
                  iy * h - 0.05 * iy + 0.05, Hh, Hh + 0.05, BRASS)
    return [b.finish("Prop_Crate_Aquatis", coll, extra=(WOOD,))]


def build_light(coll):
    b = B()
    b.box(-0.12, 0.12, -0.03, 0.0, -0.12, 0.12, BRASS)                         # wall plate, origin at wall
    b.cyl((0, -0.03, 0), (0, -0.09, 0), 0.11, m=BRASS, seg=16)
    for a in range(4):
        ang = a * math.pi / 2 + math.pi / 4
        x, z = math.cos(ang) * 0.115, math.sin(ang) * 0.115
        b.cyl((x, -0.09, z), (x * 0.6, -0.27, z * 0.6), 0.008, m=RUST, seg=6)
    b.cyl((0, -0.27, 0), (0, -0.29, 0), 0.07, m=RUST, seg=12)
    base = b.finish("Prop_EmergencyLight", coll)
    g = B()
    g.sphere((0, -0.17, 0), 0.095, m=GLASS, u=16, v=10)
    lens = g.finish("Prop_EmergencyLight_Lens", coll)
    return [base, lens]


# ---------------------------------------------------------------- run
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system = 'METRIC'
bpy.context.scene.unit_settings.scale_length = 1.0
for m in MATS:  # re-create after factory reset (use_empty keeps datablocks only if present)
    pass
MATS[:] = make_materials()

root = bpy.data.collections.new("Sector2_Aquatis")
bpy.context.scene.collection.children.link(root)

BUILDERS = [
    ("Corridor_Straight_4m", build_straight),
    ("Corridor_Window_4m", build_window),
    ("Corridor_Corner_L", build_corner),
    ("Corridor_T_Junction", build_tee),
    ("Room_PowerBay_8x8", build_powerbay),
    ("Prop_Locker", build_locker),
    ("Prop_Crate_Aquatis", build_crate),
    ("Prop_EmergencyLight", build_light),
]

built = {}
for fname, fn in BUILDERS:
    objs = fn(root)
    built[fname] = objs

# validation + export (everything still at the origin)
print("=== VALIDATION ===")
for fname, objs in built.items():
    for o in objs:
        assert tuple(round(v, 6) for v in o.scale) == (1, 1, 1), o.name
        assert tuple(round(v, 6) for v in o.rotation_euler) == (0, 0, 0), o.name
        names = [s.material.name for s in o.material_slots]
        assert names[:4] == [n[0] for n in MAT_DEFS[:4]] and len(names) <= 5, (o.name, names)
        vs = [o.matrix_world @ v.co for v in o.data.vertices]
        mn = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
        mx = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
        print("%-28s verts=%5d  min=(%.2f,%.2f,%.2f) max=(%.2f,%.2f,%.2f)" %
              (o.name, len(vs), *mn, *mx))
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(FBX_DIR, fname + ".fbx"), use_selection=True,
        axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
        object_types={'MESH'}, mesh_smooth_type='FACE', path_mode='COPY' if False else 'AUTO')
    print("exported", fname)

# display layout for the .blend + previews (after export)
xs = {"Corridor_Straight_4m": -14, "Corridor_Window_4m": -8, "Corridor_Corner_L": 0,
      "Corridor_T_Junction": 8, "Room_PowerBay_8x8": 20, "Prop_Locker": 32,
      "Prop_Crate_Aquatis": 35, "Prop_EmergencyLight": 38}
for fname, objs in built.items():
    for o in objs:
        o.location.x += xs[fname]
        if fname == "Prop_EmergencyLight":
            o.location.z += 1.5

scn = bpy.context.scene
scn.render.engine = 'BLENDER_WORKBENCH'
scn.display.shading.light = 'STUDIO'
scn.display.shading.color_type = 'MATERIAL'
scn.display.shading.show_cavity = True
scn.render.resolution_x, scn.render.resolution_y = 1280, 720
scn.world = bpy.data.worlds.new("W")
scn.world.color = (0.02, 0.05, 0.06)


def shot(name, loc, target, lens=24, ortho=None, clip_z=None):
    cam = bpy.data.objects.new(name, bpy.data.cameras.new(name))
    if ortho:
        cam.data.type = 'ORTHO'
        cam.data.ortho_scale = ortho
        cam.data.clip_start = loc[2] - clip_z  # slice off the roof for a cutaway view
        cam.data.clip_end = 100
    else:
        cam.data.lens = lens
    scn.collection.objects.link(cam)
    cam.location = loc
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    scn.camera = cam
    scn.render.filepath = os.path.join(PREVIEW_DIR, name + ".png")
    bpy.ops.render.render(write_still=True)


shot("preview_corridor_interior", (-14, 0.6, 1.7), (-14, 4.0, 1.6), 20)
shot("preview_window", (-8 + 1.0, 0.8, 1.6), (-8 - 1.7, 2.0, 1.8), 20)
shot("preview_corridor_side", (-14.9, 0.4, 1.8), (-13, 3.6, 1.4), 16)
shot("preview_overview", (6, -16, 12), (10, 4, 1.5), 28)
shot("preview_top_corridors", (-3, 2, 30), (-3, 2, 0), ortho=26, clip_z=3.15)
shot("preview_top_powerbay", (20, 4, 30), (20, 4, 0), ortho=11, clip_z=4.4)
shot("preview_powerbay", (17.4, 0.9, 3.8), (21.5, 6, 1.4), 16)
shot("preview_props", (35, -8, 1.3), (35, 0, 1.2), 28)
bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
print("DONE")
