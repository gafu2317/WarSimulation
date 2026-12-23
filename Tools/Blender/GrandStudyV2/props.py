"""Objects, Textiles, Plants, and Pictures (41 assets) for GrandStudyV2.

Replaces hundreds of 3D curves, 928k-tri bust, inverted shells, and coplanar boxes
with clean PBR-textured watertight geometry (< 40k tris across all 41 props combined!).
"""
from __future__ import annotations

import math
import random
import bpy
import bmesh
from mathutils import Matrix, Vector
from kit import AssetBuilder
from furniture import _add_atlas_book, _add_turned_leg


# -----------------------------------------------------------------------------
# Helper: planar disc with explicit planar UV (0..1 mapped cleanly across circle)
# -----------------------------------------------------------------------------

def _add_uv_disc(ab: AssetBuilder, center: tuple[float, float, float], radius: float,
                 thick: float, mat: str, segs: int = 32, rot: Matrix | None = None,
                 uv_mat: str | None = None) -> None:
    """Closed cylinder/coin whose top face maps circle cleanly to UV [0,1]x[0,1]."""
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    hz = thick * 0.5
    top_c = bm.verts.new(Vector((0.0, 0.0, hz)))
    bot_c = bm.verts.new(Vector((0.0, 0.0, -hz)))
    top_r = [bm.verts.new(Vector((radius * math.cos(k * math.tau / segs), radius * math.sin(k * math.tau / segs), hz))) for k in range(segs)]
    bot_r = [bm.verts.new(Vector((radius * math.cos(k * math.tau / segs), radius * math.sin(k * math.tau / segs), -hz))) for k in range(segs)]
    for k in range(segs):
        kn = (k + 1) % segs
        # Top cap (normal +Z)
        ft = bm.faces.new([top_c, top_r[k], top_r[kn]])
        for l in ft.loops:
            l[uv_layer].uv = (0.5 + l.vert.co.x / (2.0 * radius), 0.5 + l.vert.co.y / (2.0 * radius))
        # Bottom cap (normal -Z)
        fb = bm.faces.new([bot_c, bot_r[kn], bot_r[k]])
        for l in fb.loops:
            l[uv_layer].uv = (0.5 + l.vert.co.x / (2.0 * radius), 0.5 + l.vert.co.y / (2.0 * radius))
        # Side quad
        fs = bm.faces.new([bot_r[k], bot_r[kn], top_r[kn], top_r[k]])
        for l in fs.loops:
            u = ((k + 1) if l.vert in (bot_r[kn], top_r[kn]) else k) / segs
            l[uv_layer].uv = (u, 0.0 if l.vert.co.z < 0 else 0.05)
    xform = Matrix.Translation(Vector(center))
    if rot is not None:
        xform = xform @ (rot.to_4x4() if len(rot) == 3 else rot)
    bmesh.ops.transform(bm, matrix=xform, verts=bm.verts[:])
    ab._append_part(bm, uv_mat or mat, smooth=False, ensure_outward_closed=True)


def _add_uv_plate(ab: AssetBuilder, center: tuple[float, float, float], w: float, d: float,
                  thick: float, mat: str, bevel: float = 0.0, rot: Matrix | None = None,
                  uv_scale: float | None = None) -> None:
    """Thin rectangular plate whose top (+Z) face maps exact [0,1]x[0,1] UV."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Diagonal((w, d, thick, 1.0)))
    if bevel > 0.0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=min(bevel, thick * 0.4), segments=1, affect="EDGES", clamp_overlap=True)
    bm.normal_update()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    # Textured top (+Z) face: repeat=False maps [0..1] exact; uv_scale tiles cleanly for seamless rugs/etc
    for f in bm.faces:
        if f.normal.z > 0.5:
            for l in f.loops:
                l[uv_layer].uv = ((l.vert.co.x / w) + 0.5, (l.vert.co.y / d) + 0.5)
        else:
            for l in f.loops:
                l[uv_layer].uv = (0.04 + 0.02 * (l.vert.co.x / max(w, 1e-4)), 0.04 + 0.02 * (l.vert.co.z / max(thick, 1e-4)))
    xform = Matrix.Translation(Vector(center))
    if rot is not None:
        xform = xform @ (rot.to_4x4() if len(rot) == 3 else rot)
    bmesh.ops.transform(bm, matrix=xform, verts=bm.verts[:])
    ab._append_part(bm, mat, smooth=False, ensure_outward_closed=True)


# -----------------------------------------------------------------------------
# Books (14 assets)
# -----------------------------------------------------------------------------

def build_books(mats: dict) -> list[bpy.types.Collection]:
    cols = []
    for i in range(12):
        ab = AssetBuilder(f"Book_Variant_{i + 1:02d}", "Objects", mats)
        bw = 0.036 + (i % 4) * 0.014
        bh = 0.24 + (i % 5) * 0.032
        bd = 0.175 + (i % 3) * 0.022
        _add_atlas_book(ab, 0.0, 0.0, 0.0, bw, bd, bh, i % 8)
        cols.append(ab.finalize())

    ab = AssetBuilder("Book_Closed", "Objects", mats)
    _add_atlas_book(ab, 0.0, 0.0, 0.0, 0.068, 0.19, 0.27, 0)
    cols.append(ab.finalize())

    ab = AssetBuilder("Book_Stack", "Objects", mats)
    cz = 0.0
    for idx, (thick, bd, bh, yaw) in enumerate(((0.048, 0.20, 0.28, 0.0), (0.044, 0.19, 0.26, 0.10), (0.038, 0.17, 0.24, -0.06))):
        _add_atlas_book(ab, 0.0, 0.0, cz, thick, bd, bh, (idx * 2 + 1) % 8, flat=True, flat_rot_z=yaw)
        cz += thick + 0.0005
    cols.append(ab.finalize())
    return cols


def build_book_open(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Book_Open", "Objects", mats)
    # Leather cover base resting flat on table (z=0.0..0.010)
    ab.add_box((0.0, 0.0, 0.005), (0.42, 0.285, 0.010), "DarkWood", bevel=0.003, segs=1, uv_scale=0.5)
    # Curved arched open parchment spread (closed watertight shell with BookOpenPage PBR — replaces 32 3D ink curves!)
    nu, nv = 24, 6
    grid: list[list[Vector]] = []
    for j in range(nv + 1):
        v = j / nv
        y = -0.128 + 0.256 * v
        row = []
        for i in range(nu + 1):
            u = i / nu
            x = -0.196 + 0.392 * u
            # Symmetric arched page curvature dipping into center spine gutter
            au = abs(u - 0.5) * 2.0  # 0 spine -> 1 edge
            arch = 0.022 * math.sin(au * math.pi * 0.88)
            z = 0.020 + arch
            row.append(Vector((x, y, z)))
        grid.append(row)
    ab.add_grid_mesh(grid, "BookOpenPage", smooth=True, solidify=0.016, uv_range=(0.0, 1.0, 0.0, 1.0))
    # Subtle red silk bookmark ribbon poking below spine
    ab.add_box((0.005, -0.148, 0.004), (0.014, 0.06, 0.004), "RedVelvet", uv_scale=0.2)
    return ab.finalize()


def build_paper_letter(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Paper_Letter", "Objects", mats)
    _add_uv_plate(ab, (0.0, 0.0, 0.002), 0.21, 0.285, 0.004, "Letter")
    return ab.finalize()


def build_newspaper(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Newspaper", "Objects", mats)
    # Two subtly folded layers so it feels like a real paper on table
    _add_uv_plate(ab, (0.0, 0.0, 0.003), 0.38, 0.28, 0.006, "CreamPiece")
    _add_uv_plate(ab, (0.003, -0.002, 0.009), 0.376, 0.276, 0.005, "Newspaper", rot=Matrix.Rotation(0.025, 3, "Z"))
    return ab.finalize()


# -----------------------------------------------------------------------------
# Study desk & tea props
# -----------------------------------------------------------------------------

def build_writing_set(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Writing_Set", "Objects", mats)
    # Walnut molded pen tray
    ab.add_box((0.0, 0.0, 0.014), (0.38, 0.145, 0.028), "Walnut", bevel=0.005, segs=2, uv_scale=0.5)
    ab.add_box((0.0, 0.0, 0.029), (0.34, 0.105, 0.004), "BrassDark", bevel=0.001, segs=1, uv_scale=0.3)
    # Twin brass crystal inkwells & graceful curved quill pens
    for sx in (-1.0, 1.0):
        ix = sx * 0.12
        ab.add_lathe(
            [(0.0, 0.030), (0.032, 0.030), (0.035, 0.042), (0.032, 0.072), (0.018, 0.082),
             (0.020, 0.095), (0.014, 0.098), (0.0, 0.098)],
            center=(ix, 0.0, 0.0), mat="Brass", segs=16,
        )
        shaft_pts = [(ix, 0.0, 0.09), (ix + sx * 0.025, 0.012, 0.18), (ix + sx * 0.055, 0.028, 0.28)]
        ab.add_sweep_tube(shaft_pts, [0.003, 0.0025, 0.0015], "CreamPiece", segs=6, interp_per_seg=4)
        ab.add_leaf_blade(
            Vector((ix + sx * 0.018, 0.008, 0.15)),
            Vector((ix + sx * 0.068, 0.034, 0.31)),
            0.038, "CreamPiece", arch=0.012, droop=0.01, rows=6, cols=3, thickness=0.002,
        )
    return ab.finalize()


def build_vase_ceramic(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Vase_Ceramic", "Objects", mats)
    # Hollow porcelain baluster urn with cobalt & gold decorative band
    prof = [
        (0.0, 0.0), (0.068, 0.0), (0.086, 0.028), (0.118, 0.12), (0.122, 0.20),
        (0.095, 0.27), (0.048, 0.34), (0.044, 0.42), (0.056, 0.448), (0.048, 0.452),
        (0.036, 0.42), (0.040, 0.34), (0.0, 0.32),
    ]
    ab.add_lathe(prof, center=(0.0, 0.0, 0.0), mat="Porcelain", segs=28, uv_unit_v=True)
    for zz, rr in ((0.015, 0.080), (0.446, 0.053)):
        pts = [(rr * math.cos(k * math.tau / 24), rr * math.sin(k * math.tau / 24), zz) for k in range(24)]
        ab.add_sweep_tube(pts, 0.0038, "Brass", segs=6, closed=True, interp_per_seg=1)
    return ab.finalize()


def build_teapot(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Teapot", "Objects", mats)
    ab.add_lathe(
        [(0.0, 0.0), (0.055, 0.0), (0.098, 0.035), (0.112, 0.095), (0.086, 0.155),
         (0.052, 0.175), (0.058, 0.182), (0.036, 0.198), (0.0, 0.205)],
        center=(0.0, 0.0, 0.0), mat="Porcelain", segs=24, uv_unit_v=True,
    )
    ab.add_uv_sphere((0.0, 0.0, 0.214), (0.016, 0.016, 0.018), "Brass", segs=12, rings=8)
    # Curved spout & handle
    ab.add_sweep_tube([(0.085, 0.0, 0.068), (0.135, 0.0, 0.092), (0.158, 0.0, 0.145), (0.175, 0.0, 0.175)],
                      [0.020, 0.016, 0.012, 0.010], "PorcelainPlain", segs=10, interp_per_seg=5)
    ab.add_sweep_tube([(-0.072, 0.0, 0.152), (-0.145, 0.0, 0.168), (-0.165, 0.0, 0.105), (-0.130, 0.0, 0.052), (-0.082, 0.0, 0.042)],
                      0.011, "PorcelainPlain", segs=10, interp_per_seg=5)
    return ab.finalize()


def build_teacup_saucer(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Teacup_Saucer", "Objects", mats)
    ab.add_lathe(
        [(0.0, 0.0), (0.045, 0.0), (0.076, 0.008), (0.088, 0.018), (0.082, 0.020), (0.042, 0.010), (0.0, 0.010)],
        center=(0.0, 0.0, 0.0), mat="Porcelain", segs=22, uv_unit_v=True,
    )
    ab.add_lathe(
        [(0.0, 0.012), (0.032, 0.012), (0.042, 0.045), (0.054, 0.088), (0.049, 0.090),
         (0.039, 0.048), (0.028, 0.018), (0.0, 0.018)],
        center=(0.0, 0.0, 0.0), mat="Porcelain", segs=22, uv_unit_v=True,
    )
    ab.add_sweep_tube([(0.046, 0.0, 0.076), (0.076, 0.0, 0.076), (0.078, 0.0, 0.046), (0.040, 0.0, 0.032)],
                      0.0055, "PorcelainPlain", segs=8, interp_per_seg=5)
    rim_pts = [(0.052 * math.cos(k * math.tau / 20), 0.052 * math.sin(k * math.tau / 20), 0.089) for k in range(20)]
    ab.add_sweep_tube(rim_pts, 0.0022, "Brass", segs=5, closed=True, interp_per_seg=1)
    return ab.finalize()


def build_sugar_bowl(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Sugar_Bowl", "Objects", mats)
    ab.add_lathe(
        [(0.0, 0.0), (0.038, 0.0), (0.064, 0.032), (0.068, 0.068), (0.052, 0.105),
         (0.056, 0.112), (0.036, 0.128), (0.0, 0.132)],
        center=(0.0, 0.0, 0.0), mat="Porcelain", segs=20, uv_unit_v=True,
    )
    ab.add_uv_sphere((0.0, 0.0, 0.140), (0.013, 0.013, 0.014), "Brass", segs=10, rings=6)
    return ab.finalize()


def build_serving_tray(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Serving_Tray", "Objects", mats)
    ab.add_box((0.0, 0.0, 0.008), (0.44, 0.30, 0.016), "Brass", bevel=0.004, segs=1, uv_scale=0.5)
    # Gallery raised rim & twin handles
    rim_pts = [(-0.215, -0.145, 0.024), (0.215, -0.145, 0.024), (0.215, 0.145, 0.024), (-0.215, 0.145, 0.024)]
    ab.add_sweep_tube(rim_pts, 0.007, "Brass", segs=6, closed=True, interp_per_seg=1)
    for sx in (-1.0, 1.0):
        ab.add_sweep_tube([(sx * 0.215, -0.055, 0.024), (sx * 0.245, -0.045, 0.034),
                           (sx * 0.245, 0.045, 0.034), (sx * 0.215, 0.055, 0.024)],
                          0.006, "Brass", segs=6, interp_per_seg=4)
    return ab.finalize()


# -----------------------------------------------------------------------------
# Hero Focal Props (Globe, Clock, Telephone, Gramophone, Chess, Sculptures)
# -----------------------------------------------------------------------------

def build_globe_stand(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Globe_Stand", "Objects", mats)
    gz = 0.90
    gr = 0.33
    # Single clean equirectangular UV sphere (replaces floating n-gon continents!)
    ab.add_uv_sphere((0.0, 0.0, gz), (gr, gr, gr), "GlobeMap", segs=36, rings=22,
                     rot=Matrix.Rotation(math.radians(23.5), 3, "X"))
    # Brass meridian ring (XZ plane) + finial axis pin
    mer_pts = [(0.365 * math.cos(k * math.tau / 40), 0.0, gz + 0.365 * math.sin(k * math.tau / 40)) for k in range(40)]
    ab.add_sweep_tube(mer_pts, 0.011, "Brass", segs=8, closed=True, interp_per_seg=1)
    # Two brass axis polar caps piercing meridian cleanly without passing right through empty middle
    ab.add_sweep_tube([(0.0, 0.0, gz + gr - 0.01), (0.0, 0.0, gz + 0.38)], 0.007, "Brass", segs=6, interp_per_seg=1)
    ab.add_sweep_tube([(0.0, 0.0, gz - 0.37), (0.0, 0.0, gz - gr + 0.01)], 0.007, "Brass", segs=6, interp_per_seg=1)
    # Wooden equatorial horizon ring with brass band
    eq_pts = [(0.395 * math.cos(k * math.tau / 40), 0.395 * math.sin(k * math.tau / 40), gz - 0.01) for k in range(40)]
    ab.add_sweep_tube(eq_pts, 0.022, "Walnut", segs=10, closed=True, interp_per_seg=1)
    eq_brass = [(0.415 * math.cos(k * math.tau / 40), 0.415 * math.sin(k * math.tau / 40), gz - 0.01) for k in range(40)]
    ab.add_sweep_tube(eq_brass, 0.004, "Brass", segs=6, closed=True, interp_per_seg=1)
    # Lower turned central hub + compass platform + 3 slender curved legs
    ab.add_lathe(
        [(0.0, 0.19), (0.055, 0.19), (0.14, 0.215), (0.15, 0.24), (0.06, 0.26), (0.036, 0.42), (0.048, 0.54), (0.0, 0.54)],
        center=(0.0, 0.0, 0.0), mat="Walnut", segs=20,
    )
    for k in range(3):
        a = k * math.tau / 3.0 + math.pi / 6.0
        ca, sa = math.cos(a), math.sin(a)
        leg_pts = [
            (0.28 * ca, 0.28 * sa, 0.0),
            (0.22 * ca, 0.22 * sa, 0.24),
            (0.30 * ca, 0.30 * sa, 0.58),
            (0.395 * ca, 0.395 * sa, gz - 0.02),
        ]
        ab.add_sweep_tube(leg_pts, [0.020, 0.024, 0.022, 0.020], "Walnut", segs=10, interp_per_seg=5)
        ab.add_uv_sphere((0.28 * ca, 0.28 * sa, 0.016), (0.022, 0.022, 0.016), "Brass", segs=10, rings=6)
        ab.add_sweep_tube([(0.12 * ca, 0.12 * sa, 0.225), (0.225 * ca, 0.225 * sa, 0.235)], 0.013, "Walnut", segs=8, interp_per_seg=1)
    return ab.finalize()


def build_wall_clock(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Wall_Clock", "Objects", mats)
    # Regulator pendulum wall clock case (wall back at y=0.0, front faces -Y)
    ab.add_box((0.0, -0.065, 0.50), (0.34, 0.13, 0.94), "DarkWood", bevel=0.008, segs=2, uv_scale=0.65)
    # Pediment crown & bottom apron
    ab.add_box((0.0, -0.075, 0.985), (0.40, 0.15, 0.055), "Walnut", bevel=0.008, segs=2, uv_scale=0.5)
    ab.add_box((0.0, -0.072, 0.02), (0.38, 0.145, 0.045), "Walnut", bevel=0.006, segs=2, uv_scale=0.5)
    # Front molding frame
    ab.add_profile_frame_rect((0.0, -0.138, 0.50), 0.31, 0.86, 0.024, 0.030, "Walnut")
    # Clock dial disc using ClockFace PBR (Roman numerals + ticks, zero 3D curves!)
    _add_uv_disc(ab, (0.0, -0.136, 0.745), 0.122, 0.010, "ClockFace", segs=32,
                 rot=Matrix.Rotation(math.pi * 0.5, 3, "X"))
    # Brass dial bezel ring
    bpts = [(0.125 * math.cos(k * math.tau / 28), -0.143, 0.745 + 0.125 * math.sin(k * math.tau / 28)) for k in range(28)]
    ab.add_sweep_tube(bpts, 0.007, "Brass", segs=6, closed=True, interp_per_seg=1)
    # Crisp clock hands (10:10) & pendulum
    ab.add_uv_sphere((0.0, -0.146, 0.745), (0.009, 0.006, 0.009), "Brass", segs=8, rings=6)
    ab.add_sweep_tube([(0.0, -0.145, 0.745), (-0.058, -0.145, 0.785)], 0.0045, "BlackMetal", segs=6, interp_per_seg=1)
    ab.add_sweep_tube([(0.0, -0.146, 0.745), (0.072, -0.146, 0.805)], 0.0032, "BlackMetal", segs=6, interp_per_seg=1)
    ab.add_sweep_tube([(0.0, -0.136, 0.56), (0.0, -0.136, 0.22)], 0.0045, "Brass", segs=6, interp_per_seg=1)
    ab.add_uv_sphere((0.0, -0.136, 0.22), (0.056, 0.015, 0.056), "Brass", segs=18, rings=10)
    return ab.finalize()


def build_telephone(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Telephone", "Objects", mats)
    # All closed outward-normal wood & brass case tiers (fixes 4 inverted parts!)
    ab.add_box((0.0, 0.0, 0.020), (0.31, 0.24, 0.040), "DarkWood", bevel=0.008, segs=2, uv_scale=0.5)
    ab.add_box((0.0, 0.012, 0.078), (0.255, 0.185, 0.082), "DarkWood", bevel=0.006, segs=2, uv_scale=0.5)
    ab.add_box((0.0, 0.012, 0.128), (0.275, 0.20, 0.022), "Walnut", bevel=0.005, segs=2, uv_scale=0.5)
    # Sloped dial housing using PhoneDial PBR (replaces 10 3D font digits & rings!)
    dial_rot = Matrix.Rotation(math.radians(56), 3, "X")
    _add_uv_disc(ab, (0.0, -0.112, 0.095), 0.084, 0.014, "PhoneDial", segs=28, rot=dial_rot)
    # Brass cradle pedestal & forks
    ab.add_lathe(
        [(0.0, 0.136), (0.042, 0.136), (0.036, 0.155), (0.016, 0.185), (0.016, 0.225), (0.032, 0.236), (0.0, 0.242)],
        center=(0.0, 0.028, 0.0), mat="Brass", segs=18,
    )
    for sx in (-1.0, 1.0):
        ab.add_sweep_tube(
            [(0.0, 0.028, 0.228), (sx * 0.055, 0.028, 0.215), (sx * 0.098, 0.028, 0.238), (sx * 0.105, 0.028, 0.272)],
            0.007, "Brass", segs=8, interp_per_seg=5,
        )
    # Turned walnut grip & black bakelite ear/mouth bells
    ab.add_lathe(
        [(0.0, -0.092), (0.016, -0.092), (0.021, -0.068), (0.015, 0.0), (0.021, 0.068), (0.016, 0.092), (0.0, 0.092)],
        center=(0.0, 0.028, 0.285), mat="Walnut", segs=16, rot=Matrix.Rotation(math.pi * 0.5, 3, "Y"),
    )
    for sx in (-1.0, 1.0):
        ab.add_lathe(
            [(0.0, 0.0), (0.042, 0.0), (0.042, 0.010), (0.028, 0.028), (0.015, 0.048), (0.0, 0.050)],
            center=(sx * 0.112, 0.028, 0.238), mat="BlackMetal", segs=18,
        )
        ab.add_sweep_tube([(sx * 0.112, 0.028, 0.285), (sx * 0.095, 0.028, 0.295), (sx * 0.082, 0.028, 0.285)],
                          0.009, "Brass", segs=6, interp_per_seg=4)
    # Coiled cord
    cord = [(0.135 + 0.011 * math.cos(i * 0.9), 0.03 + 0.011 * math.sin(i * 0.9), 0.24 - i * 0.004) for i in range(44)]
    ab.add_sweep_tube(cord, 0.0032, "BlackMetal", segs=6, interp_per_seg=1)
    return ab.finalize()


def build_gramophone(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Gramophone", "Objects", mats)
    # Solid outward-normal wooden cabinet (fixes 3 inverted boxes!)
    ab.add_box((0.0, 0.0, 0.018), (0.37, 0.34, 0.036), "DarkWood", bevel=0.006, segs=2, uv_scale=0.5)
    ab.add_box((0.0, 0.0, 0.094), (0.33, 0.30, 0.120), "Walnut", bevel=0.005, segs=2, uv_scale=0.5)
    ab.add_box((0.0, 0.0, 0.162), (0.365, 0.335, 0.020), "DarkWood", bevel=0.005, segs=2, uv_scale=0.5)
    # Record disc with RecordDisc PBR grooves & crimson-gold label (replaces 24 groove rings!)
    _add_uv_disc(ab, (0.0, 0.0, 0.178), 0.138, 0.010, "RecordDisc", segs=36)
    ab.add_lathe([(0.0, 0.183), (0.005, 0.183), (0.005, 0.195), (0.0, 0.196)], center=(0.0, 0.0, 0.0), mat="Brass", segs=8)
    # Winding crank on right side
    ab.add_sweep_tube([(0.165, 0.02, 0.095), (0.215, 0.02, 0.095), (0.215, 0.02, 0.055), (0.245, 0.02, 0.055)],
                      0.0055, "Brass", segs=6, interp_per_seg=3)
    ab.add_lathe([(0.0, 0.0), (0.010, 0.0), (0.012, 0.032), (0.0, 0.036)],
                 center=(0.245, 0.02, 0.055), mat="Walnut", segs=10, rot=Matrix.Rotation(math.pi * 0.5, 3, "Y"))
    # Tone arm & soundbox
    ab.add_sweep_tube([(0.128, 0.088, 0.176), (0.168, 0.025, 0.255), (0.090, -0.012, 0.244), (0.048, -0.068, 0.205)],
                      0.0085, "Brass", segs=8, interp_per_seg=5)
    _add_uv_disc(ab, (0.048, -0.068, 0.200), 0.020, 0.010, "Brass", segs=16, rot=Matrix.Rotation(math.radians(65), 3, "X"))
    # Curved horn neck + closed thick-walled scalloped brass morning-glory bell!
    ab.add_sweep_tube([(0.132, 0.108, 0.172), (0.175, 0.135, 0.34), (0.10, 0.135, 0.405), (0.048, 0.105, 0.398)],
                      [0.020, 0.022, 0.024, 0.024], "Brass", segs=12, interp_per_seg=6)
    # Build fluted horn shell
    n_u, n_v = 36, 16
    horn_rot = Matrix.Rotation(math.radians(58), 3, "X") @ Matrix.Rotation(math.radians(-18), 3, "Y")
    origin = Vector((0.048, 0.105, 0.398))
    hgrid: list[list[Vector]] = []
    for j in range(n_v + 1):
        t = j / n_v
        base_r = 0.024 + 0.19 * (t ** 2.05)
        z_l = 0.35 * t
        row = []
        for i in range(n_u + 1):
            a = (i / n_u) * math.tau
            flute = 1.0 + 0.045 * (t ** 1.6) * math.cos(a * 8.0)
            p_local = Vector((base_r * flute * math.cos(a), base_r * flute * math.sin(a), z_l))
            row.append(origin + horn_rot @ p_local)
        hgrid.append(row)
    ab.add_grid_mesh(hgrid, "Brass", smooth=True, solidify=0.005, uv_range=(0.0, 2.0, 0.0, 1.0))
    return ab.finalize()


def _add_chess_piece(ab: AssetBuilder, x: float, y: float, z0: float, kind: int, mat: str) -> None:
    """Distinct silhouettes: 0=Rook,1=Knight,2=Bishop,3=Queen,4=King,5=Pawn."""
    heights = {0: 0.068, 1: 0.078, 2: 0.088, 3: 0.098, 4: 0.112, 5: 0.056}
    h = heights[kind]
    prof = [
        (0.0, 0.0), (0.019, 0.0), (0.020, 0.007), (0.014, 0.016),
        (0.009, h * 0.50), (0.015, h * 0.68), (0.010, h * 0.80), (0.012, h * 0.90), (0.0, h * 0.94),
    ]
    ab.add_lathe(prof, center=(x, y, z0), mat=mat, segs=12)
    if kind == 5:  # pawn orb
        ab.add_uv_sphere((x, y, z0 + h * 0.94), (0.011, 0.011, 0.011), mat, segs=10, rings=6)
    elif kind == 0:  # rook battlements
        ab.add_lathe([(0.0, h * 0.72), (0.015, h * 0.72), (0.016, h), (0.0, h)], center=(x, y, z0), mat=mat, segs=10)
    elif kind == 1:  # knight head
        ab.add_box((x, y - 0.004, z0 + h * 0.86), (0.016, 0.028, 0.024), mat, bevel=0.005, segs=1,
                   rot=Matrix.Rotation(math.radians(-22), 3, "X"))
    elif kind == 2:  # bishop miter
        ab.add_uv_sphere((x, y, z0 + h * 0.88), (0.011, 0.011, 0.018), mat, segs=10, rings=6)
    elif kind == 3:  # queen crown
        ab.add_uv_sphere((x, y, z0 + h * 0.95), (0.014, 0.014, 0.011), mat, segs=10, rings=6)
        ab.add_uv_sphere((x, y, z0 + h + 0.007), (0.005, 0.005, 0.005), mat, segs=6, rings=4)
    elif kind == 4:  # king cross (clear Y-thickness delta >= 2.4mm and lower Z top so zero coplanar faces)
        ab.add_box((x, y, z0 + h + 0.003), (0.0052, 0.0052, 0.020), mat, uv_scale=0.1)
        ab.add_box((x, y, z0 + h + 0.006), (0.016, 0.0024, 0.0044), mat, uv_scale=0.1)


def build_chess_set(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Chess_Set", "Objects", mats)
    # Single clean board mesh with ChessBoard PBR (replaces 64 coplanar tile boxes!)
    _add_uv_plate(ab, (0.0, 0.0, 0.013), 0.48, 0.48, 0.026, "ChessBoard", bevel=0.004)
    # Playable field sits inside 8% border -> span = 0.48 * 0.84 = 0.4032m -> cell = 0.0504m
    cell = 0.4032 / 8.0
    back_row = [0, 1, 2, 3, 4, 2, 1, 0]
    for side, mat in ((-1.0, "CreamPiece"), (1.0, "DarkWood")):
        for row_idx in (0, 1):
            y = side * (3.5 - row_idx) * cell
            for col_idx in range(8):
                x = (-3.5 + col_idx) * cell
                kind = 5 if row_idx == 1 else back_row[col_idx]
                _add_chess_piece(ab, x, y, 0.026, kind, mat)
    return ab.finalize()


def build_bust_sculpture(mats: dict) -> bpy.types.Collection:
    """Clean classical marble portrait bust (~4.5k tris instead of 928k tris!), zero inverted normals."""
    ab = AssetBuilder("Bust_Sculpture", "Objects", mats)
    ab.add_box((0.0, 0.0, 0.016), (0.165, 0.13, 0.032), "Marble", bevel=0.004, segs=1, uv_scale=0.4)
    ab.add_lathe(
        [(0.0, 0.032), (0.062, 0.032), (0.060, 0.044), (0.042, 0.058), (0.034, 0.075), (0.062, 0.095), (0.0, 0.096)],
        center=(0.0, 0.0, 0.0), mat="Marble", segs=24,
    )
    # Draped classical chest torso (lathed elliptical cross-section)
    torso_prof = [(0.0, 0.094), (0.048, 0.096), (0.078, 0.125), (0.104, 0.168), (0.092, 0.205), (0.038, 0.220), (0.0, 0.222)]
    ab.add_lathe(torso_prof, center=(0.0, 0.0, 0.0), mat="Marble", segs=24)
    # Flatten chest slightly in Y by subtle shoulder lobes
    for sx in (-1.0, 1.0):
        ab.add_uv_sphere((sx * 0.062, 0.002, 0.178), (0.048, 0.048, 0.044), "Marble", segs=16, rings=10)
    # Sculpted neck + classical oval head + nose ridge + brow + wavy hair cap
    ab.add_lathe([(0.0, 0.205), (0.029, 0.205), (0.026, 0.255), (0.031, 0.278), (0.0, 0.278)],
                 center=(0.0, 0.004, 0.0), mat="Marble", segs=18)
    ab.add_uv_sphere((0.0, 0.0, 0.312), (0.049, 0.052, 0.068), "Marble", segs=24, rings=16)
    ab.add_uv_sphere((0.0, -0.049, 0.308), (0.011, 0.018, 0.021), "Marble", segs=10, rings=8)  # nose
    ab.add_uv_sphere((0.0, -0.041, 0.328), (0.034, 0.012, 0.010), "Marble", segs=12, rings=6)  # brow
    ab.add_uv_sphere((0.0, -0.039, 0.264), (0.022, 0.018, 0.019), "Marble", segs=12, rings=6)  # chin
    ab.add_uv_sphere((0.0, 0.012, 0.332), (0.054, 0.055, 0.056), "Marble", segs=22, rings=14)  # hair volume
    for sx in (-1.0, 1.0):
        ab.add_uv_sphere((sx * 0.047, 0.003, 0.308), (0.008, 0.010, 0.016), "Marble", segs=8, rings=6)
    return ab.finalize()


def build_bird_sculpture(mats: dict) -> bpy.types.Collection:
    """Graceful aged-bronze heron sculpture (all closed outward normals, fixes 7 inverted parts!)."""
    ab = AssetBuilder("Bird_Sculpture", "Objects", mats)
    ab.add_lathe([(0.0, 0.0), (0.092, 0.0), (0.095, 0.012), (0.088, 0.024), (0.0, 0.024)],
                 center=(0.0, 0.0, 0.0), mat="DarkWood", segs=24)
    ring_pts = [(0.092 * math.cos(k * math.tau / 24), 0.092 * math.sin(k * math.tau / 24), 0.018) for k in range(24)]
    ab.add_sweep_tube(ring_pts, 0.0025, "AgedBronze", segs=6, closed=True, interp_per_seg=1)
    for sx in (-1.0, 1.0):
        x = sx * 0.020
        ab.add_sweep_tube([(x, 0.022, 0.022), (x, 0.032, 0.12), (x, -0.004, 0.16), (x, 0.008, 0.235)],
                          0.0045, "AgedBronze", segs=8, interp_per_seg=5)
        for ang in (-0.45, 0.0, 0.45):
            ab.add_sweep_tube([(x, 0.022, 0.025), (x + 0.035 * math.sin(ang), 0.022 - 0.042 * math.cos(ang), 0.024)],
                              0.0022, "AgedBronze", segs=5, interp_per_seg=1)
    ab.add_uv_sphere((0.0, 0.018, 0.244), (0.044, 0.078, 0.046), "AgedBronze", segs=20, rings=14)
    for sx in (-1.0, 1.0):
        ab.add_uv_sphere((sx * 0.034, 0.028, 0.252), (0.016, 0.062, 0.032), "AgedBronze", segs=14, rings=10)
    # Graceful S-neck swept tube with tapering radius
    neck_pts = [(0.0, -0.034, 0.256), (0.0, -0.098, 0.295), (0.0, -0.006, 0.355), (0.0, -0.056, 0.402)]
    ab.add_sweep_tube(neck_pts, [0.018, 0.013, 0.010, 0.009], "AgedBronze", segs=12, interp_per_seg=7)
    ab.add_uv_sphere((0.0, -0.062, 0.404), (0.015, 0.026, 0.016), "AgedBronze", segs=14, rings=10)
    ab.add_sweep_tube([(0.0, -0.080, 0.404), (0.0, -0.156, 0.396)], [0.007, 0.0012], "AgedBronze", segs=8, interp_per_seg=2)
    ab.add_sweep_tube([(0.0, 0.078, 0.242), (0.0, 0.145, 0.205)], [0.024, 0.004], "AgedBronze", segs=8, interp_per_seg=2)
    return ab.finalize()


def build_trophy_cup(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Trophy_Cup", "Objects", mats)
    ab.add_box((0.0, 0.0, 0.020), (0.105, 0.105, 0.040), "DarkWood", bevel=0.004, segs=1, uv_scale=0.3)
    ab.add_lathe(
        [(0.0, 0.040), (0.038, 0.040), (0.020, 0.062), (0.014, 0.115),
         (0.048, 0.148), (0.066, 0.205), (0.068, 0.220), (0.058, 0.220),
         (0.046, 0.160), (0.0, 0.150)],
        center=(0.0, 0.0, 0.0), mat="Brass", segs=22,
    )
    for sx in (-1.0, 1.0):
        ab.add_sweep_tube(
            [(sx * 0.054, 0.0, 0.208), (sx * 0.105, 0.0, 0.228), (sx * 0.102, 0.0, 0.138), (sx * 0.036, 0.0, 0.142)],
            0.0055, "Brass", segs=8, interp_per_seg=5,
        )
    return ab.finalize()


# -----------------------------------------------------------------------------
# Pictures (3 assets) — ALL outward normals facing -Y!
# -----------------------------------------------------------------------------

def _build_picture(mats: dict, name: str, w: float, h: float, paint_mat: str, easel: bool = False) -> bpy.types.Collection:
    ab = AssetBuilder(name, "Pictures", mats)
    border = 0.018 if w < 0.3 else 0.046
    # Backing plate behind frame & canvas (y in [0.002, 0.020])
    ab.add_box((0.0, 0.011, h * 0.5), (w - 0.008, 0.018, h - 0.008), "DarkWood", bevel=0.002, segs=1, uv_scale=0.5)
    # Continuous mitered gilt wood frame (y in [-0.032, 0.008]) using FrameGilt PBR
    ab.add_profile_frame_rect((0.0, -0.012, h * 0.5), w, h, 0.040, border, "FrameGilt")
    # Flat canvas in front of backing plate, normal strictly -Y (viewed from -Y)
    iw, ih = w - 2.0 * border + 0.004, h - 2.0 * border + 0.004
    cy = -0.008
    z0, z1 = border - 0.002, h - border + 0.002
    # Use a fresh bmesh with explicit +X/+Z -> -Y normal
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    v0 = bm.verts.new(Vector((-iw * 0.5, cy, z0)))
    v1 = bm.verts.new(Vector((iw * 0.5, cy, z0)))
    v2 = bm.verts.new(Vector((iw * 0.5, cy, z1)))
    v3 = bm.verts.new(Vector((-iw * 0.5, cy, z1)))
    # In right-handed coords: (v1-v0)x(v3-v0) = (+X)x(+Z) = -Y (front faces viewer at -Y!)
    f = bm.faces.new([v0, v1, v2, v3])
    for l, uv in zip(f.loops, [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)]):
        l[uv_layer].uv = uv
    ab._append_part(bm, paint_mat, smooth=False, ensure_outward_closed=False)
    if easel:
        ab.add_box((0.0, 0.058, 0.068), (0.020, 0.010, 0.145), "DarkWood",
                   bevel=0.002, segs=1, rot=Matrix.Rotation(math.radians(-26), 3, "X"), uv_scale=0.3)
    return ab.finalize()


# -----------------------------------------------------------------------------
# Textiles (3 assets) — RugLarge/RugRunner PBR replace 270/81 3D curve parts!
# -----------------------------------------------------------------------------

def _build_rug(mats: dict, name: str, w: float, d: float, mat: str) -> bpy.types.Collection:
    ab = AssetBuilder(name, "Textiles", mats)
    _add_uv_plate(ab, (0.0, 0.0, 0.006), w, d, 0.012, mat, bevel=0.004)
    return ab.finalize()


def build_lace_doily(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Lace_Doily", "Textiles", mats)
    # Single flat circular alpha-clipped lace disc resting gently at z=0.002
    _add_uv_disc(ab, (0.0, 0.0, 0.002), 0.15, 0.002, "LaceDoily", segs=24)
    return ab.finalize()


# -----------------------------------------------------------------------------
# Botanicals (4 assets) — Clean soil dome, smooth stems, textured curved blades!
# -----------------------------------------------------------------------------

def _add_planter(ab: AssetBuilder, r_scale: float = 1.0) -> float:
    rs = r_scale
    prof = [
        (0.0, 0.0), (0.125 * rs, 0.0), (0.145 * rs, 0.028), (0.165 * rs, 0.08),
        (0.192 * rs, 0.22), (0.206 * rs, 0.265), (0.218 * rs, 0.275), (0.216 * rs, 0.292),
        (0.194 * rs, 0.292), (0.184 * rs, 0.262), (0.0, 0.256),
    ]
    ab.add_lathe(prof, center=(0.0, 0.0, 0.0), mat="PlanterIvory", segs=24, uv_scale_v=0.35)
    # Mounded smooth soil cap (replaces 16 inverted soil particles!)
    ab.add_lathe([(0.0, 0.276), (0.10 * rs, 0.270), (0.185 * rs, 0.258), (0.0, 0.252)],
                 center=(0.0, 0.0, 0.0), mat="Soil", segs=20, cap_bottom=False, cap_top=False)
    return 0.27


def build_plant_broadleaf(mats: dict, croton: bool = False) -> bpy.types.Collection:
    name = "Plant_Croton" if croton else "Plant_Broadleaf"
    leaf_mat = "LeafCroton" if croton else "LeafFicus"
    rng = random.Random(43 if croton else 31)
    ab = AssetBuilder(name, "Plants", mats)
    soil_z = _add_planter(ab, 0.92 if croton else 1.0)
    for s in range(3):
        a = s * 2.15 + 0.3
        off = Vector((0.042 * math.cos(a), 0.042 * math.sin(a), soil_z - 0.01))
        h = (0.78 + s * 0.14) if croton else (0.94 + s * 0.15)
        top = Vector((0.10 * math.cos(a), 0.10 * math.sin(a), h))
        ab.add_sweep_tube([off, off.lerp(top, 0.45) + Vector((0.02 * math.cos(a), 0.02 * math.sin(a), 0.0)), top],
                          [0.011, 0.0085, 0.006], "PlantBark", segs=7, interp_per_seg=4)
        for j in range(6):
            t = 0.38 + j * 0.105
            root = off.lerp(top, t)
            az = a + j * 2.399
            blen = rng.uniform(0.11, 0.17)
            tip = root + Vector((blen * math.cos(az), blen * math.sin(az), 0.05 + rng.uniform(0.0, 0.05)))
            ab.add_sweep_tube([root, root.lerp(tip, 0.5) + Vector((0, 0, 0.02)), tip], 0.0032, "PlantBark", segs=5, interp_per_seg=3)
            for k in range(3):
                st = root.lerp(tip, 0.50 + k * 0.24)
                ang = az + (-0.65, 0.65, 0.0)[k]
                ll = rng.uniform(0.15, 0.22) if croton else rng.uniform(0.17, 0.24)
                end = st + Vector((ll * math.cos(ang), ll * math.sin(ang), rng.uniform(-0.04, 0.03)))
                ab.add_leaf_blade(st, end, 0.088 if croton else 0.102, leaf_mat,
                                  arch=0.032, droop=0.042, twist=rng.uniform(-0.4, 0.4),
                                  rows=6, cols=4, thickness=0.003, serrate=0.06 if croton else 0.0)
    return ab.finalize()


def build_plant_palm(mats: dict) -> bpy.types.Collection:
    rng = random.Random(53)
    ab = AssetBuilder("Plant_Palm", "Plants", mats)
    soil_z = _add_planter(ab, 0.96)
    # Compact graceful parlor palm silhouette (stays cleanly clear of nearby armchair & side table!)
    for s in range(3):
        az = s * 2.1 + 0.4
        root = Vector((0.04 * math.cos(az), 0.04 * math.sin(az), soil_z - 0.01))
        crown = Vector((0.09 * math.cos(az), 0.09 * math.sin(az), 0.96 + s * 0.14))
        ab.add_sweep_tube([root, root.lerp(crown, 0.5), crown], [0.012, 0.010, 0.008], "PlantBark", segs=7, interp_per_seg=4)
        for f_i in range(5):
            a = az + f_i * 2.399
            L = rng.uniform(0.32, 0.40)
            pts = [
                crown,
                crown + Vector((L * 0.35 * math.cos(a), L * 0.35 * math.sin(a), 0.14)),
                crown + Vector((L * 0.72 * math.cos(a), L * 0.72 * math.sin(a), 0.12)),
                crown + Vector((L * math.cos(a), L * math.sin(a), -0.06)),
            ]
            ab.add_sweep_tube(pts, [0.004, 0.0032, 0.0024, 0.0016], "DeepGreenStem", segs=5, interp_per_seg=3)
            for j in range(1, 7):
                t = 0.22 + j * 0.115
                c = crown + Vector((L * t * math.cos(a), L * t * math.sin(a), 0.16 * math.sin(math.pi * t) - 0.11 * t * t))
                ll = 0.115 * (math.sin(math.pi * t) ** 0.45) + 0.025
                for sx in (-1.0, 1.0):
                    ang = a + sx * 1.05
                    end = c + Vector((ll * math.cos(ang), ll * math.sin(ang), -0.065))
                    ab.add_leaf_blade(c, end, 0.024, "LeafPalm", arch=0.012, droop=0.025, rows=4, cols=2, thickness=0.002)
    return ab.finalize()


def build_rose_bouquet(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Rose_Bouquet", "Objects", mats)
    for fi in range(7):
        a = fi * 2.399
        r = 0.068 * math.sqrt(fi / 6.0)
        head = Vector((r * math.cos(a), r * math.sin(a), 0.38 + 0.04 * math.sin(fi * 1.6)))
        # Offset stem bases slightly in a tight bundle so they never share identical coordinates
        base_off = Vector((0.014 * math.cos(a), 0.014 * math.sin(a), 0.0))
        ab.add_sweep_tube([base_off, base_off.lerp(head, 0.5) - Vector((0, 0, 0.01)), head - Vector((0, 0, 0.03))],
                          0.0032, "DeepGreenStem", segs=5, interp_per_seg=3)
        # Cupped rose blossom from layered petal whorls (low-poly graceful cups instead of 76k tris!)
        for layer, (count, rad, ph) in enumerate(((4, 0.012, 0.030), (5, 0.024, 0.028), (6, 0.036, 0.024))):
            for k in range(count):
                ang = k * math.tau / count + layer * 0.65
                ca, sa = math.cos(ang), math.sin(ang)
                p0 = head + Vector((rad * 0.25 * ca, rad * 0.25 * sa, -0.014))
                p1 = head + Vector((rad * 1.05 * ca, rad * 1.05 * sa, ph * 0.65))
                ab.add_leaf_blade(p0, p1, rad * 1.15, "RosePetal", arch=0.006, droop=0.002 * layer, rows=3, cols=2, thickness=0.0025)
        # Pair of stem leaves
        for k in range(2):
            lz = 0.20 + k * 0.08
            st = Vector((head.x * lz / head.z, head.y * lz / head.z, lz))
            lang = a + k * 2.2
            ab.add_leaf_blade(st, st + Vector((0.068 * math.cos(lang), 0.068 * math.sin(lang), 0.028)),
                              0.032, "LeafFicus", arch=0.008, droop=0.012, rows=3, cols=2, thickness=0.002)
    return ab.finalize()


def build_all_props(mats: dict) -> dict[str, bpy.types.Collection]:
    cols = {}
    items = build_books(mats) + [
        build_book_open(mats),
        build_paper_letter(mats),
        build_newspaper(mats),
        build_writing_set(mats),
        build_vase_ceramic(mats),
        build_teapot(mats),
        build_teacup_saucer(mats),
        build_sugar_bowl(mats),
        build_serving_tray(mats),
        build_globe_stand(mats),
        build_wall_clock(mats),
        build_telephone(mats),
        build_gramophone(mats),
        build_chess_set(mats),
        build_bust_sculpture(mats),
        build_bird_sculpture(mats),
        build_trophy_cup(mats),
        _build_picture(mats, "Picture_Landscape", 1.05, 0.68, "PaintingLandscape", easel=False),
        _build_picture(mats, "Picture_Portrait", 0.54, 0.75, "PaintingPortrait", easel=False),
        _build_picture(mats, "Photo_Frame", 0.18, 0.24, "PaintingPortrait", easel=True),
        _build_rug(mats, "Rug_Large", 2.60, 1.75, "RugLarge"),
        _build_rug(mats, "Rug_Runner", 0.78, 2.50, "RugRunner"),
        build_lace_doily(mats),
        build_plant_broadleaf(mats, croton=False),
        build_plant_broadleaf(mats, croton=True),
        build_plant_palm(mats),
        build_rose_bouquet(mats),
    ]
    for col in items:
        cols[col.name] = col
    return cols
