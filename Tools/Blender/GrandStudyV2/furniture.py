"""Furniture assets (14) for GrandStudyV2.

Strict compatibility:
  - Meeting_Table: width=2.25m, depth=1.05m, EXACT top height=0.78m (battle map pedestal).
  - All cabinet/bookcase joints terminate strictly beneath caps (zero coplanar faces).
  - Books inside Bookcase_Filled / Display_Cabinet use BooksAtlas PBR and merge into 1 mesh per asset.
  - All upholstery backs & cushions are watertight outward-normal meshes.
"""
from __future__ import annotations

import math
import random
import bpy
from mathutils import Matrix, Vector
from kit import AssetBuilder


def _add_turned_leg(ab: AssetBuilder, x: float, y: float, height: float,
                    mat: str = "Walnut", foot_brass: bool = True, scale_r: float = 1.0) -> None:
    """Slender classical baluster-turned leg with brass sabot cup at bottom."""
    r = scale_r
    foot_h = min(0.06, height * 0.14) if foot_brass else 0.0
    if foot_brass:
        ab.add_lathe(
            [(0.0, 0.0), (0.021 * r, 0.0), (0.024 * r, foot_h * 0.4), (0.022 * r, foot_h), (0.0, foot_h)],
            center=(x, y, 0.0), mat="Brass", segs=14,
        )
    z0 = foot_h * 0.85 if foot_brass else 0.0
    span = height - z0
    prof = [
        (0.0, 0.0),
        (0.021 * r, 0.0),
        (0.025 * r, span * 0.08),
        (0.018 * r, span * 0.18),
        (0.029 * r, span * 0.36),
        (0.032 * r, span * 0.48),
        (0.020 * r, span * 0.65),
        (0.036 * r, span * 0.82),
        (0.034 * r, span * 0.90),
        (0.042 * r, span * 0.97),
        (0.042 * r, span),
        (0.0, span),
    ]
    ab.add_lathe(prof, center=(x, y, z0), mat=mat, segs=16)


def _add_ogee_tabletop(ab: AssetBuilder, w: float, d: float, h: float, thick: float = 0.062,
                       mat: str = "Walnut", brass_edge: bool = True) -> None:
    """Stepped ogee-profile classical tabletop whose exact top sits at z=h."""
    # Main upper slab
    top_t = thick * 0.56
    ab.add_box((0.0, 0.0, h - top_t * 0.5), (w, d, top_t), mat, bevel=0.008, segs=2, uv_scale=0.9, grain_along="X")
    # Recessed lower chamfered sub-lip (strictly smaller & lower so zero coplanar faces!)
    lip_t = thick * 0.44
    ab.add_box((0.0, 0.0, h - top_t - lip_t * 0.5 + 0.002), (w - 0.028, d - 0.028, lip_t), mat, bevel=0.005, segs=2, uv_scale=0.9, grain_along="X")
    if brass_edge:
        # Fine inlaid brass molding band wrapped around lower skirt edge
        band_z = h - top_t - lip_t * 0.35
        ab.add_box((0.0, -d * 0.5 + 0.011, band_z), (w - 0.022, 0.006, 0.009), "Brass", uv_scale=0.4)
        ab.add_box((0.0, d * 0.5 - 0.011, band_z), (w - 0.022, 0.006, 0.009), "Brass", uv_scale=0.4)
        ab.add_box((-w * 0.5 + 0.011, 0.0, band_z), (0.006, d - 0.022, 0.009), "Brass", uv_scale=0.4)
        ab.add_box((w * 0.5 - 0.011, 0.0, band_z), (0.006, d - 0.022, 0.009), "Brass", uv_scale=0.4)


def _add_table(mats: dict, name: str, w: float, d: float, h: float, stretcher: bool = True) -> bpy.types.Collection:
    ab = AssetBuilder(name, "Furniture", mats)
    thick = 0.068 if w > 1.5 else 0.048
    apron_h = 0.12 if w > 1.0 else 0.085
    apron_z = h - thick - apron_h * 0.5 + 0.003
    _add_ogee_tabletop(ab, w, d, h, thick=thick)
    # Recessed apron frame
    aw, ad = w - 0.17, d - 0.17
    ab.add_box((0.0, 0.0, apron_z), (aw, ad, apron_h), "DarkWood", bevel=0.004, segs=1, uv_scale=0.75)
    # Center brass rosette medallion on long sides
    for sy in (-1.0, 1.0):
        ab.add_lathe(
            [(0.0, 0.0), (0.028, 0.0), (0.030, 0.006), (0.018, 0.013), (0.0, 0.015)],
            center=(0.0, sy * (ad * 0.5 + 0.002), apron_z), mat="Brass", segs=16,
            rot=Matrix.Rotation(-sy * math.pi * 0.5, 3, "X"),
        )
        # Brass apron molding bar
        bar_w = aw - 0.08
        ab.add_box((0.0, sy * (ad * 0.5 + 0.003), apron_z - apron_h * 0.34), (bar_w, 0.006, 0.008), "Brass", uv_scale=0.4)
    # Four slender turned legs tucked cleanly inside corners
    lx, ly = w * 0.5 - 0.115, d * 0.5 - 0.115
    leg_h = h - thick - 0.015
    scale_r = 1.08 if w > 1.8 else (0.92 if w > 1.0 else 0.78)
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            _add_turned_leg(ab, sx * lx, sy * ly, leg_h, "Walnut", foot_brass=True, scale_r=scale_r)
    # Classical H-stretcher for visual rigidity & authenticity
    if stretcher:
        sz = leg_h * 0.24
        for sx in (-1.0, 1.0):
            ab.add_box((sx * lx, 0.0, sz), (0.028, ly * 2.0 - 0.02, 0.032), "Walnut", bevel=0.004, segs=1, uv_scale=0.6)
        ab.add_box((0.0, 0.0, sz), (lx * 2.0 - 0.02, 0.032, 0.032), "Walnut", bevel=0.004, segs=1, uv_scale=0.6)
        ab.add_lathe(
            [(0.0, 0.0), (0.024, 0.0), (0.028, 0.022), (0.014, 0.055), (0.020, 0.075), (0.0, 0.095)],
            center=(0.0, 0.0, sz + 0.014), mat="Brass", segs=12,
        )
    return ab.finalize()


def build_desk_pedestal(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Desk_Pedestal", "Furniture", mats)
    w, d, h = 1.95, 0.92, 0.84
    _add_ogee_tabletop(ab, w, d, h, thick=0.072)
    # Inlaid dark leather writing surface recessed cleanly (top at z=h+0.005 so zero coplanar!)
    ab.add_box((0.0, -0.02, h + 0.0025), (1.58, 0.62, 0.006), "Leather", bevel=0.002, segs=1, uv_scale=0.65)
    # Gold tooling border around leather inset
    for sy in (-1.0, 1.0):
        ab.add_box((0.0, -0.02 + sy * 0.305, h + 0.0055), (1.57, 0.007, 0.003), "Brass", uv_scale=0.3)
    for sx in (-1.0, 1.0):
        ab.add_box((sx * 0.785, -0.02, h + 0.0055), (0.007, 0.61, 0.003), "Brass", uv_scale=0.3)

    # Twin drawer pedestals on plinth bases
    for sx in (-1.0, 1.0):
        px = sx * 0.66
        # Plinth base
        ab.add_box((px, 0.0, 0.045), (0.52, 0.82, 0.09), "DarkWood", bevel=0.006, segs=2, uv_scale=0.65)
        # Main carcass
        ab.add_box((px, 0.0, 0.425), (0.48, 0.77, 0.675), "Walnut", bevel=0.004, segs=1, uv_scale=0.75)
        # Three graduated drawers per pedestal
        for dz, dh in ((0.20, 0.19), (0.415, 0.18), (0.62, 0.17)):
            ab.add_box((px, -0.398, dz), (0.41, 0.028, dh), "Walnut", bevel=0.005, segs=2, uv_scale=0.55)
            # Inner brass line border
            ab.add_box((px, -0.413, dz + dh * 0.38), (0.35, 0.004, 0.004), "Brass", uv_scale=0.3)
            ab.add_box((px, -0.413, dz - dh * 0.38), (0.35, 0.004, 0.004), "Brass", uv_scale=0.3)
            # Bail drop pull handle
            ab.add_box((px, -0.416, dz + 0.01), (0.095, 0.010, 0.026), "Brass", bevel=0.002, segs=1, uv_scale=0.3)
            ab.add_sweep_tube(
                [(px - 0.036, -0.420, dz + 0.006), (px - 0.028, -0.436, dz - 0.018),
                 (px + 0.028, -0.436, dz - 0.018), (px + 0.036, -0.420, dz + 0.006)],
                0.0045, "Brass", segs=6, interp_per_seg=4,
            )
    # Center kneehole drawer & modesty back panel
    ab.add_box((0.0, 0.0, 0.695), (0.85, 0.75, 0.14), "Walnut", bevel=0.004, segs=1, uv_scale=0.75)
    ab.add_box((0.0, -0.388, 0.695), (0.76, 0.024, 0.105), "Walnut", bevel=0.005, segs=2, uv_scale=0.6)
    ab.add_box((0.0, -0.402, 0.695), (0.08, 0.008, 0.024), "Brass", bevel=0.002, segs=1, uv_scale=0.3)
    ab.add_box((0.0, 0.28, 0.38), (0.84, 0.03, 0.56), "DarkWood", uv_scale=0.7)
    return ab.finalize()


def _add_cabinet_door(ab: AssetBuilder, cx: float, y_front: float, z_bot: float, z_top: float, w: float,
                      knob_side: float = 1.0) -> None:
    h = z_top - z_bot
    cz = (z_bot + z_top) * 0.5
    ab.add_box((cx, y_front - 0.012, cz), (w, 0.026, h), "Walnut", bevel=0.005, segs=2, uv_scale=0.6)
    # Raised inner panel
    iw, ih = max(0.05, w - 0.09), max(0.08, h - 0.09)
    ab.add_box((cx, y_front - 0.028, cz), (iw, 0.014, ih), "DarkWood", bevel=0.005, segs=2, uv_scale=0.55)
    # Brass moulding border
    t = 0.0045
    yb = y_front - 0.036
    ab.add_box((cx, yb, cz + ih * 0.5), (iw, 0.004, t), "Brass", uv_scale=0.3)
    ab.add_box((cx, yb, cz - ih * 0.5), (iw, 0.004, t), "Brass", uv_scale=0.3)
    ab.add_box((cx - iw * 0.5, yb, cz), (t, 0.004, ih - t), "Brass", uv_scale=0.3)
    ab.add_box((cx + iw * 0.5, yb, cz), (t, 0.004, ih - t), "Brass", uv_scale=0.3)
    # Knob
    kx = cx + knob_side * (w * 0.34)
    kz = z_bot + h * 0.58
    ab.add_lathe(
        [(0.0, 0.0), (0.011, 0.0), (0.007, 0.014), (0.016, 0.026), (0.015, 0.034), (0.0, 0.038)],
        center=(kx, y_front - 0.024, kz), mat="Brass", segs=12,
        rot=Matrix.Rotation(math.pi * 0.5, 3, "X"),
    )


def _add_atlas_book(ab: AssetBuilder, cx: float, cy: float, z_bot: float,
                    w: float, d: float, h: float, spine_idx: int,
                    lean_rad: float = 0.0, flat_rot_z: float = 0.0, flat: bool = False) -> None:
    """Single clean watertight 12-tri book box mapped cleanly to BooksAtlas PBR.
    - Front face (-Y) shows spine column (u in [idx*0.1, (idx+1)*0.1]) with raised bands & gold title!
    - Sides/covers show leather cover col 8 (u in [0.8, 0.9]).
    - Top/back/bottom show cream page block stripes col 9 (u in [0.9, 1.0]).
    """
    import bmesh
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Diagonal((w, d, h, 1.0)))
    bm.normal_update()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    idx = spine_idx % 8
    su0, su1 = idx * 0.1 + 0.003, (idx + 1) * 0.1 - 0.003
    cu0, cu1 = 0.805, 0.895
    pu0, pu1 = 0.905, 0.995
    for f in bm.faces:
        n = f.normal
        if n.y < -0.5:  # spine faces -Y
            for l in f.loops:
                fu = (l.vert.co.x / w) + 0.5
                fv = (l.vert.co.z / h) + 0.5
                l[uv_layer].uv = (su0 + (su1 - su0) * fu, fv)
        elif abs(n.x) > 0.5:  # leather cover boards
            for l in f.loops:
                fu = (l.vert.co.y / d) + 0.5
                fv = (l.vert.co.z / h) + 0.5
                l[uv_layer].uv = (cu0 + (cu1 - cu0) * fu, fv)
        else:  # page block edges (top, bottom, back)
            for l in f.loops:
                fu = (l.vert.co.x / w) + 0.5
                fv = (l.vert.co.y / d) + 0.5 if abs(n.z) > 0.5 else (l.vert.co.z / h) + 0.5
                l[uv_layer].uv = (pu0 + (pu1 - pu0) * fu, fv)
    if flat:
        # Rotate so cover is horizontal & spine faces -Y
        rot = Matrix.Rotation(flat_rot_z, 4, "Z") @ Matrix.Rotation(math.pi * 0.5, 4, "Y")
        bmesh.ops.transform(bm, matrix=rot, verts=bm.verts[:])
        min_z = min(v.co.z for v in bm.verts)
        bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector((cx, cy, z_bot - min_z))), verts=bm.verts[:])
    else:
        if abs(lean_rad) > 1e-4:
            rot = Matrix.Rotation(lean_rad, 4, "Y")
            bmesh.ops.transform(bm, matrix=rot, verts=bm.verts[:])
        min_z = min(v.co.z for v in bm.verts)
        bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector((cx, cy, z_bot - min_z))), verts=bm.verts[:])
    ab._append_part(bm, "BooksAtlas", smooth=False, ensure_outward_closed=True)


def _add_cabinet_shell(ab: AssetBuilder, w: float, d: float, h: float,
                       shelf_zs: list[float] | None = None, doors_bottom: bool = True,
                       leave_center_niche_z: float | None = None, seed: int = 11) -> None:
    """Zero-coplanar cabinet carcass: plinth -> sides/back strictly between plinth and crown -> stepped crown."""
    plinth_h = 0.11
    cap_h = 0.11
    body_z0 = plinth_h
    body_z1 = h - cap_h
    body_h = body_z1 - body_z0
    body_cz = (body_z0 + body_z1) * 0.5
    # Plinth base
    ab.add_box((0.0, 0.0, plinth_h * 0.5), (w + 0.05, d + 0.05, plinth_h), "DarkWood", bevel=0.005, segs=2, uv_scale=0.65)
    # Back panel strictly between sides & below cap (zero coplanar!)
    side_t = 0.055
    back_t = 0.032
    ab.add_box((0.0, d * 0.5 - back_t * 0.5, body_cz), (w - 2.0 * side_t - 0.002, back_t, body_h - 0.002), "DarkWood", uv_scale=0.8)
    # Left & right side uprights strictly below cap
    for sx in (-1.0, 1.0):
        ab.add_box((sx * (w * 0.5 - side_t * 0.5), 0.0, body_cz), (side_t, d, body_h), "Walnut", bevel=0.003, segs=1, uv_scale=0.8)
        # Fluted decorative front pilasters
        ab.add_box((sx * (w * 0.5 - side_t * 0.5), -d * 0.5 - 0.014, body_cz), (side_t * 1.15, 0.028, body_h - 0.01), "DarkWood", bevel=0.004, segs=1, uv_scale=0.6)
        ab.add_box((sx * (w * 0.5 - side_t * 0.5), -d * 0.5 - 0.030, body_cz), (0.012, 0.006, body_h - 0.12), "Brass", uv_scale=0.4)
    # Stepped crown cornice (two tiers above body_z1)
    ab.add_box((0.0, 0.0, body_z1 + cap_h * 0.30), (w + 0.05, d + 0.05, cap_h * 0.60), "DarkWood", bevel=0.005, segs=2, uv_scale=0.7)
    ab.add_box((0.0, 0.0, body_z1 + cap_h * 0.80), (w + 0.10, d + 0.09, cap_h * 0.40), "Walnut", bevel=0.006, segs=2, uv_scale=0.7)
    ab.add_box((0.0, -d * 0.5 - 0.029, body_z1 + cap_h * 0.25), (w + 0.03, 0.007, 0.010), "Brass", uv_scale=0.4)

    if shelf_zs is None:
        # Solid sideboard / small cabinet with doors
        inner_w = w - 2.0 * side_t - 0.02
        if w > 1.0:
            dw = (inner_w - 0.02) * 0.5
            _add_cabinet_door(ab, -dw * 0.5 - 0.005, -d * 0.5, body_z0 + 0.02, body_z1 - 0.02, dw, knob_side=1.0)
            _add_cabinet_door(ab, dw * 0.5 + 0.005, -d * 0.5, body_z0 + 0.02, body_z1 - 0.02, dw, knob_side=-1.0)
        else:
            _add_cabinet_door(ab, 0.0, -d * 0.5, body_z0 + 0.02, body_z1 - 0.02, inner_w, knob_side=-1.0)
    else:
        rng = random.Random(seed)
        inner_w = w - 2.0 * side_t - 0.01
        if doors_bottom:
            # Lower cupboard up to first shelf
            z_low = shelf_zs[0]
            ab.add_box((0.0, 0.0, z_low), (inner_w, d - back_t - 0.01, 0.04), "Walnut", bevel=0.003, segs=1, uv_scale=0.7)
            dw = (inner_w - 0.02) * 0.5
            if w > 1.4:
                _add_cabinet_door(ab, -dw * 0.5 - 0.005, -d * 0.5, body_z0 + 0.015, z_low - 0.02, dw, knob_side=1.0)
                _add_cabinet_door(ab, dw * 0.5 + 0.005, -d * 0.5, body_z0 + 0.015, z_low - 0.02, dw, knob_side=-1.0)
            else:
                _add_cabinet_door(ab, 0.0, -d * 0.5, body_z0 + 0.015, z_low - 0.02, inner_w - 0.01, knob_side=-1.0)
        # Shelves filled with BooksAtlas low-poly books
        for si, sz in enumerate(shelf_zs):
            if si > 0:
                ab.add_box((0.0, 0.0, sz), (inner_w, d - back_t - 0.015, 0.036), "Walnut", bevel=0.002, segs=1, uv_scale=0.7)
            top_z = sz + 0.019
            max_h = (shelf_zs[si + 1] - 0.02 - top_z) if si + 1 < len(shelf_zs) else (body_z1 - top_z - 0.03)
            if max_h < 0.25:
                continue
            x = -inner_w * 0.5 + 0.03
            bi = 0
            while x < inner_w * 0.5 - 0.07:
                if leave_center_niche_z is not None and abs(sz - leave_center_niche_z) < 0.05 and -0.34 < x < 0.34:
                    x = 0.36
                    continue
                if bi % 11 == 5 and x + 0.28 < inner_w * 0.5 - 0.04 and (leave_center_niche_z is None or abs(sz - leave_center_niche_z) > 0.05):
                    # Small horizontal stack of 3 books
                    cz_stack = top_z
                    for k in range(3):
                        bw = rng.uniform(0.036, 0.052)
                        bh = rng.uniform(0.22, 0.27)
                        bd = rng.uniform(0.17, 0.21)
                        _add_atlas_book(ab, x + 0.13, -0.02 + rng.uniform(-0.015, 0.015), cz_stack,
                                        bw, bd, bh, rng.randint(0, 7), flat=True, flat_rot_z=rng.uniform(-0.08, 0.08))
                        cz_stack += bw + 0.001
                    x += 0.30
                    bi += 1
                    continue
                bw = rng.uniform(0.034, 0.068)
                bh = min(max_h - 0.03, rng.uniform(0.23, 0.38))
                bd = rng.uniform(0.17, 0.24)
                lean = math.radians(-8) if (bi % 9 == 4 and x + bw + 0.09 < inner_w * 0.5 - 0.04) else 0.0
                reserve = bh * abs(math.sin(lean))
                if x + bw + reserve > inner_w * 0.5 - 0.03:
                    break
                cy = d * 0.5 - back_t - bd * 0.5 - rng.uniform(0.03, 0.09)
                _add_atlas_book(ab, x + bw * 0.5 + reserve * 0.6, cy, top_z, bw, bd, bh, rng.randint(0, 7), lean_rad=lean)
                x += bw + reserve + rng.uniform(0.003, 0.010)
                bi += 1


def build_sideboard(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Sideboard", "Furniture", mats)
    _add_cabinet_shell(ab, 1.65, 0.48, 0.92, shelf_zs=None)
    return ab.finalize()


def build_small_cabinet(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Small_Cabinet", "Furniture", mats)
    _add_cabinet_shell(ab, 0.56, 0.48, 0.82, shelf_zs=None)
    return ab.finalize()


def build_bookcase(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Bookcase_Filled", "Furniture", mats)
    _add_cabinet_shell(ab, 2.40, 0.43, 2.85, shelf_zs=[0.54, 1.09, 1.64, 2.19], leave_center_niche_z=2.19, seed=17)
    return ab.finalize()


def build_display_cabinet(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Display_Cabinet", "Furniture", mats)
    _add_cabinet_shell(ab, 0.95, 0.43, 2.70, shelf_zs=[0.58, 1.12, 1.66, 2.18], seed=29)
    # Framed clear glass door overlay sitting slightly forward of uprights
    ab.add_profile_frame_rect((0.0, -0.232, 1.59), 0.81, 1.98, 0.026, 0.048, "Walnut")
    ab.add_quad_box_uv(
        [(-0.355, -0.235, 0.65), (0.355, -0.235, 0.65), (0.355, -0.235, 2.53), (-0.355, -0.235, 2.53)],
        "WindowGlass",
    )
    # Delicate center mullion bar
    ab.add_box((0.0, -0.228, 1.59), (0.024, 0.020, 1.88), "DarkWood", bevel=0.002, segs=1, uv_scale=0.5)
    return ab.finalize()


def _add_chair(mats: dict, name: str, with_arms: bool) -> bpy.types.Collection:
    ab = AssetBuilder(name, "Furniture", mats)
    # Elegant Victorian study chair: slender turned front legs, gracefully raked rear legs, arched backrest
    seat_z = 0.45
    _add_turned_leg(ab, -0.21, -0.20, seat_z - 0.01, "Walnut", foot_brass=True, scale_r=0.72)
    _add_turned_leg(ab, 0.21, -0.20, seat_z - 0.01, "Walnut", foot_brass=True, scale_r=0.72)
    # Slightly swept rear legs rising smoothly into reclined back stiles!
    for sx in (-1.0, 1.0):
        pts = [
            (sx * 0.21, 0.22, 0.0),
            (sx * 0.21, 0.195, 0.24),
            (sx * 0.21, 0.195, 0.46),
            (sx * 0.205, 0.235, 0.78),
            (sx * 0.19, 0.275, 1.06),
        ]
        ab.add_sweep_tube(pts, [0.020, 0.022, 0.025, 0.022, 0.019], "Walnut", segs=12, interp_per_seg=6)
    # Seat rail apron frame
    ab.add_box((0.0, 0.0, seat_z - 0.028), (0.49, 0.47, 0.068), "Walnut", bevel=0.008, segs=2, uv_scale=0.55)
    # Front-to-back & side subtle stretchers
    ab.add_sweep_tube([(-0.21, -0.20, 0.14), (0.21, -0.20, 0.14)], 0.011, "Walnut", segs=8, interp_per_seg=1)
    for sx in (-1.0, 1.0):
        ab.add_sweep_tube([(sx * 0.21, -0.20, 0.15), (sx * 0.21, 0.20, 0.15)], 0.011, "Walnut", segs=8, interp_per_seg=1)
    # Domed red velvet seat cushion with subtle rounding
    nu, nv = 12, 12
    seat_grid: list[list[Vector]] = []
    for j in range(nv + 1):
        v = -1.0 + 2.0 * j / nv
        row = []
        for i in range(nu + 1):
            u = -1.0 + 2.0 * i / nu
            x = u * 0.235 * (1.0 - 0.04 * v * v)
            y = v * 0.22 - 0.01
            crown = 0.036 * (max(0.0, 1.0 - u * u) * max(0.0, 1.0 - v * v)) ** 0.55
            row.append(Vector((x, y, seat_z + 0.028 + crown)))
        seat_grid.append(row)
    ab.add_grid_mesh(seat_grid, "RedVelvet", smooth=True, solidify=0.048, uv_range=(0.0, 0.8, 0.0, 0.8))

    # Arched carved wooden crest rail at top of back + lower rail
    crest_pts = [
        (-0.20, 0.275, 1.05), (-0.11, 0.280, 1.115), (0.0, 0.283, 1.135),
        (0.11, 0.280, 1.115), (0.20, 0.275, 1.05),
    ]
    ab.add_sweep_tube(crest_pts, [0.020, 0.024, 0.028, 0.024, 0.020], "Walnut", segs=12, interp_per_seg=6)
    ab.add_sweep_tube([(-0.205, 0.212, 0.59), (0.0, 0.218, 0.595), (0.205, 0.212, 0.59)], 0.020, "Walnut", segs=10, interp_per_seg=4)

    # Reclined domed velvet back pad (finished front AND back, closed watertight mesh!)
    back_grid: list[list[Vector]] = []
    for j in range(11):
        t = j / 10.0  # 0..1 bottom..top
        z = 0.605 + t * 0.455
        y_base = 0.218 + t * 0.058
        half_w = 0.188 * (1.0 - 0.08 * t)
        arch_z = 0.032 * math.sin(t * math.pi)
        row = []
        for i in range(11):
            u = -1.0 + 2.0 * i / 10.0
            dome = 0.022 * math.sqrt(max(0.0, 1.0 - u * u)) * math.sin(t * math.pi)
            top_round = 0.028 * (1.0 - u * u) if j == 10 else 0.0
            row.append(Vector((u * half_w, y_base - dome * 0.65, z + top_round + arch_z * 0.12)))
        back_grid.append(row)
    ab.add_grid_mesh(back_grid, "RedVelvet", smooth=True, solidify=0.044, uv_range=(0.0, 0.7, 0.0, 0.9))

    if with_arms:
        for sx in (-1.0, 1.0):
            # Curved walnut armrest & vertical support post
            arm_pts = [
                (sx * 0.255, -0.175, 0.675),
                (sx * 0.270, -0.05, 0.690),
                (sx * 0.250, 0.10, 0.695),
                (sx * 0.205, 0.228, 0.720),
            ]
            ab.add_sweep_tube(arm_pts, [0.020, 0.022, 0.022, 0.018], "Walnut", segs=10, interp_per_seg=6)
            sup_pts = [
                (sx * 0.225, -0.175, 0.455),
                (sx * 0.255, -0.195, 0.565),
                (sx * 0.255, -0.175, 0.675),
            ]
            ab.add_sweep_tube(sup_pts, [0.017, 0.018, 0.016], "Walnut", segs=10, interp_per_seg=5)
            # Small leather arm pad
            ab.add_box((sx * 0.264, -0.03, 0.710), (0.044, 0.19, 0.020), "RedVelvet", bevel=0.008, segs=2, uv_scale=0.35)
    return ab.finalize()


def _add_throw_pillow(ab: AssetBuilder, center: Vector, w: float, h: float, yaw_deg: float, lean_deg: float) -> None:
    """Softly pinched brocade decorative pillow with brass piping welt around perimeter."""
    nu, nv = 12, 12
    rot = Matrix.Rotation(math.radians(yaw_deg), 3, "Z") @ Matrix.Rotation(math.radians(lean_deg), 3, "X")
    # Build two stitched halves manually as a closed shell so pillow looks plush and never flat
    grid: list[list[Vector]] = []
    for j in range(nv + 1):
        v = -1.0 + 2.0 * j / nv
        row = []
        for i in range(nu + 1):
            u = -1.0 + 2.0 * i / nu
            px = u * w * 0.5 * (1.0 - 0.08 * v * v)
            pz = v * h * 0.5 * (1.0 - 0.08 * u * u)
            puff = 0.052 * (max(0.0, 1.0 - u * u) * max(0.0, 1.0 - v * v)) ** 0.55
            row.append(center + rot @ Vector((px, -puff * 0.35, pz)))
        grid.append(row)
    ab.add_grid_mesh(grid, "Brocade", smooth=True, solidify=0.088, uv_range=(0.0, 1.0, 0.0, 1.0))


def _add_chesterfield_seating(mats: dict, name: str, w: float, wing: bool) -> bpy.types.Collection:
    ab = AssetBuilder(name, "Furniture", mats)
    d = 0.88
    # Short stout turned walnut legs with brass cups
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            _add_turned_leg(ab, sx * (w * 0.5 - 0.13), sy * 0.30, 0.18, "Walnut", foot_brass=True, scale_r=0.95)
    # Carved wooden lower plinth apron
    ab.add_box((0.0, 0.0, 0.215), (w - 0.04, d - 0.04, 0.085), "Walnut", bevel=0.012, segs=2, uv_scale=0.8)
    # Upholstered seat deck box (strictly below cushions!)
    ab.add_box((0.0, 0.01, 0.31), (w - 0.14, d - 0.10, 0.115), "Leather", bevel=0.018, segs=2, uv_scale=0.65)

    # Separate plush leather seat cushions with rounded crown & piping
    n_cush = 1 if wing else 3
    span_w = w - 0.36
    cw = span_w / n_cush
    for i in range(n_cush):
        cx = -span_w * 0.5 + (i + 0.5) * cw
        nu, nv = 10, 10
        cgrid: list[list[Vector]] = []
        for j in range(nv + 1):
            v = -1.0 + 2.0 * j / nv
            row = []
            for ii in range(nu + 1):
                u = -1.0 + 2.0 * ii / nu
                px = cx + u * (cw * 0.5 - 0.008)
                py = -0.055 + v * 0.32
                crown = 0.032 * (max(0.0, 1.0 - u * u) * max(0.0, 1.0 - v * v)) ** 0.45
                row.append(Vector((px, py, 0.445 + crown)))
            cgrid.append(row)
        ab.add_grid_mesh(cgrid, "Leather", smooth=True, solidify=0.145, uv_range=(0.0, 0.9, 0.0, 0.9))

    # Rolled tufted Chesterfield armrests (curved top roll via sweep tube, zero oval spheres!)
    for sx in (-1.0, 1.0):
        ax = sx * (w * 0.5 - 0.095)
        ab.add_box((ax, 0.03, 0.46), (0.175, 0.72, 0.36), "Leather", bevel=0.035, segs=2, uv_scale=0.6)
        roll_pts = [
            (ax, -0.355, 0.655),
            (ax + sx * 0.015, -0.18, 0.675),
            (ax + sx * 0.015, 0.08, 0.680),
            (ax, 0.35, 0.675),
        ]
        ab.add_sweep_tube(roll_pts, [0.095, 0.098, 0.098, 0.092], "Leather", segs=16, interp_per_seg=6)
        # Carved wooden scroll facing on front of arm
        ab.add_sweep_tube(
            [(ax, -0.375, 0.25), (ax, -0.405, 0.44), (ax, -0.425, 0.60), (ax, -0.395, 0.66)],
            0.022, "Walnut", segs=10, interp_per_seg=5,
        )

    # Continuous tufted reclined backrest (watertight closed shell -> ZERO inverted normals!)
    back_h = 0.78 if wing else 0.64
    buttons = []
    cols_b = 3 if wing else 9
    for jr, tz in enumerate((0.32, 0.64)):
        for ic in range(cols_b):
            bu = (ic + 0.5 + (jr % 2) * 0.16) / cols_b
            if bu < 0.94:
                buttons.append((bu, tz))
    nu, nv = 28 if not wing else 16, 16
    bgrid: list[list[Vector]] = []
    for j in range(nv + 1):
        t = j / nv
        row = []
        for i in range(nu + 1):
            u = i / nu
            arch = 0.075 * math.sin(u * math.pi)
            h_cur = back_h + arch
            taper = 1.0 - 0.03 * t * t
            x = (u - 0.5) * (w - 0.16) * taper
            dent = sum(0.022 * math.exp(-((u - bu) / 0.034) ** 2 - ((t - bt) / 0.085) ** 2) for bu, bt in buttons)
            bulge = 0.032 * math.sin(t * math.pi) * math.sin(u * math.pi)
            y = 0.295 + 0.085 * t - bulge + dent
            z = 0.46 + t * h_cur
            row.append(Vector((x, y, z)))
        bgrid.append(row)
    ab.add_grid_mesh(bgrid, "BackLeather", smooth=True, solidify=0.14, uv_range=(0.0, 2.0, 0.0, 1.0))

    # Recessed brass/leather button tufts cleanly seated on front surface
    for bu, bt in buttons:
        j = min(nv, round(bt * nv))
        i = min(nu, round(bu * nu))
        p = bgrid[j][i]
        ab.add_uv_sphere((p.x, p.y - 0.068, p.z), (0.012, 0.008, 0.012), "BrassDark", segs=10, rings=6)

    # Wingback side cheeks on Armchair_Leather
    if wing:
        for sx in (-1.0, 1.0):
            ab.add_box((sx * (w * 0.5 - 0.08), 0.18, 0.90), (0.09, 0.28, 0.48), "BackLeather",
                       bevel=0.030, segs=2, rot=Matrix.Rotation(sx * math.radians(-10), 3, "Z"), uv_scale=0.5)

    # Decorative brocade pillows resting naturally on seat cushions inside armrests
    if wing:
        _add_throw_pillow(ab, Vector((0.0, 0.08, 0.69)), 0.34, 0.34, 0.0, -14.0)
    else:
        _add_throw_pillow(ab, Vector((-w * 0.5 + 0.42, 0.08, 0.70)), 0.38, 0.36, -16.0, -15.0)
        _add_throw_pillow(ab, Vector((w * 0.5 - 0.42, 0.08, 0.70)), 0.38, 0.36, 16.0, -15.0)
    return ab.finalize()


def build_plant_stand(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Plant_Stand", "Furniture", mats)
    ab.add_lathe(
        [(0.0, 0.65), (0.21, 0.65), (0.24, 0.665), (0.255, 0.685), (0.245, 0.70), (0.0, 0.70)],
        center=(0.0, 0.0, 0.0), mat="Walnut", segs=24,
    )
    # Brass edge ring
    ring_pts = [(0.252 * math.cos(k * math.tau / 28), 0.252 * math.sin(k * math.tau / 28), 0.685) for k in range(28)]
    ab.add_sweep_tube(ring_pts, 0.005, "Brass", segs=6, closed=True, interp_per_seg=1)
    # Turned central column + tripod feet
    ab.add_lathe(
        [(0.0, 0.14), (0.052, 0.14), (0.042, 0.22), (0.026, 0.35), (0.040, 0.48), (0.028, 0.60), (0.068, 0.655), (0.0, 0.655)],
        center=(0.0, 0.0, 0.0), mat="Walnut", segs=18,
    )
    for k in range(3):
        a = k * math.tau / 3.0
        ca, sa = math.cos(a), math.sin(a)
        pts = [(0.03 * ca, 0.03 * sa, 0.20), (0.11 * ca, 0.11 * sa, 0.15), (0.19 * ca, 0.19 * sa, 0.06), (0.22 * ca, 0.22 * sa, 0.015)]
        ab.add_sweep_tube(pts, [0.024, 0.022, 0.018, 0.015], "Walnut", segs=10, interp_per_seg=5)
        ab.add_uv_sphere((0.22 * ca, 0.22 * sa, 0.016), (0.017, 0.017, 0.016), "Brass", segs=10, rings=6)
    return ab.finalize()


def build_tea_trolley(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Tea_Trolley", "Furniture", mats)
    # Two oval-edged walnut trays with delicate brass gallery rails
    for sz in (0.22, 0.76):
        ab.add_box((0.0, 0.0, sz), (0.82, 0.46, 0.036), "Walnut", bevel=0.008, segs=2, uv_scale=0.75, grain_along="X")
        # Brass perimeter gallery rim
        for sy in (-1.0, 1.0):
            ab.add_sweep_tube([(-0.39, sy * 0.215, sz + 0.042), (0.39, sy * 0.215, sz + 0.042)], 0.0055, "Brass", segs=6, interp_per_seg=1)
        for sx in (-1.0, 1.0):
            ab.add_sweep_tube([(sx * 0.39, -0.215, sz + 0.042), (sx * 0.39, 0.215, sz + 0.042)], 0.0055, "Brass", segs=6, interp_per_seg=1)
        for px in (-0.39, -0.13, 0.13, 0.39):
            for sy in (-1.0, 1.0):
                ab.add_sweep_tube([(px, sy * 0.215, sz + 0.015), (px, sy * 0.215, sz + 0.044)], 0.0045, "Brass", segs=6, interp_per_seg=1)
    # Slender corner posts
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            _add_turned_leg(ab, sx * 0.35, sy * 0.18, 0.76, "Walnut", foot_brass=True, scale_r=0.68)
    # Large front spoked wheels (z center=0.175, radius=0.175 -> exact ground contact!)
    for sy in (-1.0, 1.0):
        wy = sy * 0.245
        rim_pts = [(0.35 + 0.165 * math.cos(k * math.tau / 28), wy, 0.175 + 0.165 * math.sin(k * math.tau / 28)) for k in range(28)]
        ab.add_sweep_tube(rim_pts, 0.012, "DarkWood", segs=8, closed=True, interp_per_seg=1)
        brass_tire = [(0.35 + 0.174 * math.cos(k * math.tau / 28), wy, 0.175 + 0.174 * math.sin(k * math.tau / 28)) for k in range(28)]
        ab.add_sweep_tube(brass_tire, 0.005, "Brass", segs=6, closed=True, interp_per_seg=1)
        ab.add_uv_sphere((0.35, wy, 0.175), (0.022, 0.028, 0.022), "Brass", segs=12, rings=8)
        for k in range(8):
            a = k * math.tau / 8.0
            ab.add_sweep_tube([(0.35, wy, 0.175), (0.35 + 0.16 * math.cos(a), wy, 0.175 + 0.16 * math.sin(a))],
                              0.005, "Brass", segs=6, interp_per_seg=1)
    # Curved push handle
    handle_pts = [(0.35, -0.18, 0.76), (0.48, -0.18, 0.90), (0.50, 0.0, 0.92), (0.48, 0.18, 0.90), (0.35, 0.18, 0.76)]
    ab.add_sweep_tube(handle_pts, 0.016, "Walnut", segs=10, interp_per_seg=5)
    return ab.finalize()


def build_all_furniture(mats: dict) -> dict[str, bpy.types.Collection]:
    cols = {}
    for col in (
        _add_table(mats, "Meeting_Table", 2.25, 1.05, 0.78, stretcher=True),
        _add_table(mats, "Coffee_Table", 1.30, 0.72, 0.43, stretcher=False),
        _add_table(mats, "Side_Table", 0.55, 0.50, 0.63, stretcher=True),
        build_desk_pedestal(mats),
        build_sideboard(mats),
        build_small_cabinet(mats),
        build_bookcase(mats),
        build_display_cabinet(mats),
        _add_chair(mats, "Chair_Red", False),
        _add_chair(mats, "Chair_Arms", True),
        _add_chesterfield_seating(mats, "Sofa_ThreeSeat", 2.05, False),
        _add_chesterfield_seating(mats, "Armchair_Leather", 0.92, True),
        build_plant_stand(mats),
        build_tea_trolley(mats),
    ):
        cols[col.name] = col
    return cols
