"""Architectural assets (13) for GrandStudyV2.

Strict module sizing so adjacent walls/ceilings never overlap or leak light:
  - Wall panels: exact width 2.000m or 1.000m, height 3.600m, body y in [0.000, 0.200] (interior face at y=0.0).
  - Floor_2m: single clean 6.00m x 8.00m x 0.06m slab, top at z=0.0 (no 244 inverted boards).
  - Ceiling_Coffer_2m: exact 2.000m x 2.000m tile, top at z=0.08 (placed at z=3.60 so soffit is inside room).
"""
from __future__ import annotations

import math
import bpy
from mathutils import Matrix, Vector
from kit import AssetBuilder


def _wall_trim_profile(y_front: float, z0: float, z1: float, base_depth: float) -> list[tuple[float, float]]:
    """Stepped classical baseboard or crown profile in (y, z)."""
    return [
        (0.002, z0),
        (y_front + base_depth * 0.15, z0),
        (y_front, z0 + (z1 - z0) * 0.15),
        (y_front, z0 + (z1 - z0) * 0.65),
        (y_front + base_depth * 0.35, z0 + (z1 - z0) * 0.80),
        (y_front + base_depth * 0.55, z1),
        (0.002, z1),
    ]


def _add_wainscot_panel(ab: AssetBuilder, cx: float, z_bot: float, z_top: float, w: float,
                        y_wall: float = -0.025, rail_mat: str = "DarkWood", field_mat: str = "Walnut") -> None:
    """Recessed classical wainscot panel with raised bevelled center field and crisp inner frame."""
    h = z_top - z_bot
    cz = (z_bot + z_top) * 0.5
    frame_w = min(0.05, w * 0.16)
    # Recessed back panel flush behind frame
    ab.add_box((cx, y_wall + 0.010, cz), (w - 0.004, 0.020, h - 0.004), rail_mat, bevel=0.0, uv_scale=0.6)
    # Inner raised field separated in Y (zero coplanar face!)
    iw = max(0.04, w - 2.0 * frame_w - 0.03)
    ih = max(0.08, h - 2.0 * frame_w - 0.03)
    ab.add_box((cx, y_wall - 0.006, cz), (iw, 0.016, ih), field_mat, bevel=0.006, segs=2, uv_scale=0.55)
    # Four perimeter rails standing slightly forward of backing
    y_rail = y_wall - 0.012
    ab.add_box((cx, y_rail, z_bot + frame_w * 0.5), (w, 0.024, frame_w), rail_mat, bevel=0.003, segs=1, uv_scale=0.6)
    ab.add_box((cx, y_rail, z_top - frame_w * 0.5), (w, 0.024, frame_w), rail_mat, bevel=0.003, segs=1, uv_scale=0.6)
    side_h = h - 2.0 * frame_w - 0.002
    if side_h > 0.02:
        ab.add_box((cx - w * 0.5 + frame_w * 0.5, y_rail, cz), (frame_w, 0.024, side_h), rail_mat, bevel=0.003, segs=1, uv_scale=0.6)
        ab.add_box((cx + w * 0.5 - frame_w * 0.5, y_rail, cz), (frame_w, 0.024, side_h), rail_mat, bevel=0.003, segs=1, uv_scale=0.6)
    # Thin brass pinstripe bead slightly proud of inner field border
    if iw > 0.08 and ih > 0.14:
        bw, bh = iw + 0.014, ih + 0.014
        yb = y_wall - 0.017
        t = 0.0045
        ab.add_box((cx, yb, cz - bh * 0.5), (bw + t, 0.005, t), "Brass", uv_scale=0.3)
        ab.add_box((cx, yb, cz + bh * 0.5), (bw + t, 0.005, t), "Brass", uv_scale=0.3)
        ab.add_box((cx - bw * 0.5, yb, cz), (t, 0.005, bh - t), "Brass", uv_scale=0.3)
        ab.add_box((cx + bw * 0.5, yb, cz), (t, 0.005, bh - t), "Brass", uv_scale=0.3)


def _add_wall_trim_bars(ab: AssetBuilder, x0: float, x1: float, include_chair: bool = True) -> None:
    """Exact-span baseboard, chair rail, and crown cornice (no overhang = zero Z-fighting across adjacent walls)."""
    w = x1 - x0
    cx = (x0 + x1) * 0.5
    # Baseboard (z=0.000..0.165)
    ab.add_prism_extrude(
        [(-0.002, 0.0), (-0.072, 0.0), (-0.072, 0.125), (-0.056, 0.145), (-0.044, 0.165), (-0.002, 0.165)],
        x0, x1, "DarkWood", plane="YZ", uv_scale=0.6,
    )
    # Crown cornice (z=3.42..3.60)
    ab.add_prism_extrude(
        [(0.0, 3.42), (-0.042, 3.44), (-0.056, 3.48), (-0.088, 3.51), (-0.118, 3.55), (-0.118, 3.60), (0.0, 3.60)],
        x0, x1, "DarkWood", plane="YZ", uv_scale=0.6,
    )
    # Crown brass inlay fillet
    ab.add_box((cx, -0.059, 3.465), (w, 0.008, 0.012), "Brass", uv_scale=0.4)
    if include_chair:
        # Chair rail (z=1.06..1.13)
        ab.add_prism_extrude(
            [(0.0, 1.06), (-0.052, 1.06), (-0.068, 1.08), (-0.068, 1.115), (-0.048, 1.132), (0.0, 1.132)],
            x0, x1, "Walnut", plane="YZ", uv_scale=0.6,
        )


def _add_wallpaper_zone(ab: AssetBuilder, x0: float, x1: float, z0: float, z1: float, y_back: float = 0.20) -> None:
    """Single clean rectangular wall segment with real-world 1.05m damask tiling."""
    w = x1 - x0
    h = z1 - z0
    if w <= 0.005 or h <= 0.005:
        return
    ab.add_box(((x0 + x1) * 0.5, y_back * 0.5, (z0 + z1) * 0.5), (w, y_back, h), "Wallpaper", uv_scale=1.05)


def build_floor(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Floor_2m", "Architecture", mats)
    # Single clean 6.00 x 8.00 x 0.06m slab, top at z=0.0, real-world plank tile = 1.4m
    ab.add_box((0.0, 0.0, -0.03), (6.00, 8.00, 0.06), "FloorOak", uv_scale=1.4)
    return ab.finalize()


def build_wall_panel(mats: dict, width: float) -> bpy.types.Collection:
    name = f"Wall_Panel_{int(width)}m"
    ab = AssetBuilder(name, "Architecture", mats)
    hw = width * 0.5
    # Structural wall backing (full height behind wainscot + wallpaper face)
    _add_wallpaper_zone(ab, -hw, hw, 0.0, 3.60)
    _add_wall_trim_bars(ab, -hw, hw, include_chair=True)
    # Wainscot recessed panels cleanly spaced between baseboard (0.165) and chair rail (1.06)
    n_panels = int(round(width / 0.5))
    slot_w = (width - 0.04) / n_panels
    for i in range(n_panels):
        cx = -hw + 0.02 + (i + 0.5) * slot_w
        _add_wainscot_panel(ab, cx, 0.17, 1.055, slot_w - 0.016, y_wall=-0.022)
    return ab.finalize()


def build_wall_window_opening(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Wall_WindowOpening_2m", "Architecture", mats)
    # Opening: x in [-0.85, 0.85], z in [0.80, 3.20]
    # Use non-overlapping wall segments (piers span only opening height z=0.80..3.20!)
    _add_wallpaper_zone(ab, -1.00, 1.00, 0.00, 0.80)       # full below
    _add_wallpaper_zone(ab, -1.00, 1.00, 3.20, 3.60)       # full above
    _add_wallpaper_zone(ab, -1.00, -0.85, 0.80, 3.20)      # left pier
    _add_wallpaper_zone(ab, 0.85, 1.00, 0.80, 3.20)        # right pier
    # Baseboard & crown span exact 2.00m
    _add_wall_trim_bars(ab, -1.00, 1.00, include_chair=False)
    # Pier chair rails stop strictly at pier edge
    for x0, x1 in ((-1.00, -0.85), (0.85, 1.00)):
        ab.add_prism_extrude(
            [(0.0, 1.06), (-0.052, 1.06), (-0.068, 1.08), (-0.068, 1.115), (-0.048, 1.132), (0.0, 1.132)],
            x0, x1, "Walnut", plane="YZ", uv_scale=0.6,
        )
    # Lower wainscot under window sill (z=0.17..0.77)
    for i in range(3):
        cx = -0.56 + i * 0.56
        _add_wainscot_panel(ab, cx, 0.17, 0.76, 0.52, y_wall=-0.022)
    # Window casing trim surrounding opening (sits proud of y=0.0 wall face, zero overlap with piers)
    ab.add_box((0.0, -0.045, 0.80), (1.88, 0.14, 0.06), "Walnut", bevel=0.005, segs=2, uv_scale=0.7)
    ab.add_box((0.0, -0.045, 3.235), (1.88, 0.10, 0.075), "Walnut", bevel=0.005, segs=2, uv_scale=0.7)
    ab.add_box((-0.895, -0.040, 2.015), (0.095, 0.085, 2.37), "Walnut", bevel=0.004, segs=2, uv_scale=0.7)
    ab.add_box((0.895, -0.040, 2.015), (0.095, 0.085, 2.37), "Walnut", bevel=0.004, segs=2, uv_scale=0.7)
    return ab.finalize()


def build_window_tall(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Window_Tall_1p7m", "Architecture", mats)
    # Sits inside opening x=[-0.85, 0.85], z=[0.0, 2.40] (placed at z=0.80 -> world 0.80..3.20)
    # Recessed back into wall y in [0.04, 0.18] so it never collides with wall casing or curtains
    # Outer jambs
    ab.add_box((-0.805, 0.10, 1.20), (0.09, 0.14, 2.39), "DarkWood", bevel=0.004, segs=1, uv_scale=0.7)
    ab.add_box((0.805, 0.10, 1.20), (0.09, 0.14, 2.39), "DarkWood", bevel=0.004, segs=1, uv_scale=0.7)
    # Top & bottom horizontal rails between jambs (non-overlapping in X!)
    ab.add_box((0.0, 0.10, 0.045), (1.518, 0.14, 0.09), "DarkWood", bevel=0.004, segs=1, uv_scale=0.7)
    ab.add_box((0.0, 0.10, 2.355), (1.518, 0.14, 0.09), "DarkWood", bevel=0.004, segs=1, uv_scale=0.7)
    # Deep projecting interior sill (below z=0.002 to avoid z-fight)
    ab.add_box((0.0, 0.02, -0.025), (1.76, 0.24, 0.05), "Walnut", bevel=0.006, segs=2, uv_scale=0.7)
    # Glass sheet behind mullions (centered at y=0.145)
    ab.add_box((0.0, 0.145, 1.20), (1.51, 0.010, 2.22), "WindowGlass", uv_scale=1.0)
    # Vertical mullions (at y=0.105, depth=0.048 so clearly forward of glass)
    for x in (-0.38, 0.0, 0.38):
        ab.add_box((x, 0.105, 1.20), (0.032, 0.048, 2.216), "DarkWood", bevel=0.003, segs=1, uv_scale=0.6)
    # Horizontal transoms (slightly thinner depth=0.036 at y=0.108 so zero coplanar face with mullions!)
    for z in (0.62, 1.20, 1.78):
        ab.add_box((0.0, 0.108, z), (1.512, 0.036, 0.028), "DarkWood", bevel=0.003, segs=1, uv_scale=0.6)
    # Exterior dark twilight backing panel behind glass (y=0.20) so no empty void shows
    ab.add_box((0.0, 0.20, 1.20), (1.68, 0.012, 2.38), "BlackMetal", uv_scale=1.0)
    return ab.finalize()


def build_wall_door_opening(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Wall_DoorOpening_2m", "Architecture", mats)
    # Opening: x in [-0.66, 0.66], z in [0.0, 2.52]
    _add_wallpaper_zone(ab, -1.00, 1.00, 2.52, 3.60)
    _add_wallpaper_zone(ab, -1.00, -0.66, 0.00, 2.52)
    _add_wallpaper_zone(ab, 0.66, 1.00, 0.00, 2.52)
    # Crown spans exact 2.00m
    ab.add_prism_extrude(
        [(0.0, 3.42), (-0.042, 3.44), (-0.056, 3.48), (-0.088, 3.51), (-0.118, 3.55), (-0.118, 3.60), (0.0, 3.60)],
        -1.00, 1.00, "DarkWood", plane="YZ", uv_scale=0.6,
    )
    ab.add_box((0.0, -0.059, 3.465), (2.00, 0.008, 0.012), "Brass", uv_scale=0.4)
    # Pier baseboard, chair rail & narrow wainscot panels
    for x0, x1 in ((-1.00, -0.66), (0.66, 1.00)):
        ab.add_prism_extrude(
            [(-0.002, 0.0), (-0.072, 0.0), (-0.072, 0.125), (-0.056, 0.145), (-0.044, 0.165), (-0.002, 0.165)],
            x0, x1, "DarkWood", plane="YZ", uv_scale=0.6,
        )
        ab.add_prism_extrude(
            [(0.0, 1.06), (-0.052, 1.06), (-0.068, 1.08), (-0.068, 1.115), (-0.048, 1.132), (0.0, 1.132)],
            x0, x1, "Walnut", plane="YZ", uv_scale=0.6,
        )
        _add_wainscot_panel(ab, (x0 + x1) * 0.5, 0.17, 1.055, (x1 - x0) - 0.03, y_wall=-0.022)
    return ab.finalize()


def build_door_frame(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Door_Frame", "Architecture", mats)
    # Jambs terminate cleanly at z=2.498 (2mm gap below lintel z=2.500 to prevent coplanar faces)
    for sx in (-1.0, 1.0):
        ab.add_box((sx * 0.61, 0.04, 1.249), (0.10, 0.216, 2.498), "DarkWood", bevel=0.005, segs=2, uv_scale=0.7)
        # Interior architrave casing stops at z=2.546 and y in [-0.114, -0.076] (no overlap with jamb or lintel)
        ab.add_box((sx * 0.62, -0.095, 1.363), (0.13, 0.038, 2.364), "Walnut", bevel=0.005, segs=2, uv_scale=0.7)
        # Plinth collar sits strictly below casing & proud in X/Y
        ab.add_box((sx * 0.62, -0.099, 0.09), (0.146, 0.052, 0.178), "DarkWood", bevel=0.004, segs=1, uv_scale=0.5)
    # Top lintel & classical pediment cornice strictly stacked in Z with 0.001m clearance
    ab.add_box((0.0, -0.004, 2.54), (1.39, 0.244, 0.078), "DarkWood", bevel=0.005, segs=2, uv_scale=0.7)
    ab.add_box((0.0, -0.096, 2.616), (1.46, 0.088, 0.072), "Walnut", bevel=0.006, segs=2, uv_scale=0.7)
    ab.add_box((0.0, -0.108, 2.681), (1.56, 0.118, 0.054), "DarkWood", bevel=0.006, segs=2, uv_scale=0.7)
    # Centered brass medallion crest on lintel
    ab.add_lathe(
        [(0.0, 0.0), (0.048, 0.0), (0.052, 0.008), (0.032, 0.016), (0.0, 0.018)],
        center=(0.0, -0.142, 2.616), mat="Brass", segs=20,
        rot=Matrix.Rotation(math.pi * 0.5, 3, "X"),
    )
    return ab.finalize()


def build_door_leaf(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Door_Leaf", "Architecture", mats)
    # Width 1.11m fits cleanly between jambs (x in [-0.56, 0.56]), height 2.48m
    ab.add_box((0.0, 0.04, 1.24), (1.10, 0.065, 2.47), "Walnut", bevel=0.004, segs=1, uv_scale=0.8)
    # 6 classical recessed panels (2 columns x 3 rows) with fine brass beads
    for cx in (-0.255, 0.255):
        for z0, z1 in ((0.18, 0.72), (0.86, 1.56), (1.70, 2.28)):
            _add_wainscot_panel(ab, cx, z0, z1, 0.42, y_wall=0.003, rail_mat="DarkWood", field_mat="Walnut")
    # Brass escutcheon plate, keyhole, and turned doorknob
    ab.add_box((0.44, -0.002, 1.04), (0.055, 0.008, 0.22), "Brass", bevel=0.002, segs=1, uv_scale=0.3)
    ab.add_lathe(
        [(0.0, 0.0), (0.018, 0.0), (0.014, 0.030), (0.034, 0.055), (0.036, 0.072), (0.022, 0.088), (0.0, 0.092)],
        center=(0.44, -0.006, 1.07), mat="Brass", segs=20,
        rot=Matrix.Rotation(math.pi * 0.5, 3, "X"),
    )
    return ab.finalize()


def build_ceiling_coffer(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Ceiling_Coffer_2m", "Architecture", mats)
    # Exact 2.00m x 2.00m footprint so adjacent tiles meet tightly with zero corner gap!
    # Plaster slab z in [0.00, 0.08]
    ab.add_box((0.0, 0.0, 0.04), (2.00, 2.00, 0.08), "Plaster", uv_scale=1.2)
    # Coffer perimeter beams (non-overlapping in X/Y!)
    # Two X-spanning beams at y = +-0.91
    for sy in (-1.0, 1.0):
        ab.add_box((0.0, sy * 0.91, -0.055), (2.00, 0.18, 0.11), "DarkWood", bevel=0.006, segs=1, uv_scale=0.75)
        ab.add_box((0.0, sy * 0.805, -0.016), (1.64, 0.03, 0.032), "Walnut", bevel=0.003, segs=1, uv_scale=0.5)
        ab.add_box((0.0, sy * 0.785, -0.026), (1.58, 0.012, 0.012), "Brass", uv_scale=0.4)
    # Two Y-spanning interior beams strictly between y=-0.82..0.82
    for sx in (-1.0, 1.0):
        ab.add_box((sx * 0.91, 0.0, -0.055), (0.18, 1.638, 0.11), "DarkWood", bevel=0.006, segs=1, uv_scale=0.75)
        ab.add_box((sx * 0.805, 0.0, -0.016), (0.03, 1.578, 0.032), "Walnut", bevel=0.003, segs=1, uv_scale=0.5)
        ab.add_box((sx * 0.785, 0.0, -0.026), (0.012, 1.554, 0.012), "Brass", uv_scale=0.4)
    return ab.finalize()


def build_cornice(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Cornice_2m", "Architecture", mats)
    ab.add_prism_extrude(
        [(0.0, 0.0), (-0.04, 0.02), (-0.07, 0.06), (-0.11, 0.10), (-0.15, 0.13), (-0.15, 0.16), (0.0, 0.16)],
        -1.0, 1.0, "DarkWood", plane="YZ", uv_scale=0.6,
    )
    ab.add_box((0.0, -0.075, 0.055), (2.0, 0.012, 0.014), "Brass", uv_scale=0.4)
    return ab.finalize()


def build_skirting(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Skirting_2m", "Architecture", mats)
    ab.add_prism_extrude(
        [(0.0, 0.0), (-0.072, 0.0), (-0.072, 0.12), (-0.055, 0.145), (-0.040, 0.165), (0.0, 0.165)],
        -1.0, 1.0, "DarkWood", plane="YZ", uv_scale=0.6,
    )
    ab.add_box((0.0, -0.074, 0.108), (1.994, 0.009, 0.012), "Brass", uv_scale=0.4)
    return ab.finalize()


def build_vent_lattice(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Vent_Lattice", "Architecture", mats)
    # Recessed dark backing plate + walnut mitered frame + crisp brass diamond grill bars
    # Fits cleanly below window sill inside wall face (depth 0.05m)
    ab.add_box((0.0, 0.016, 0.19), (1.14, 0.024, 0.34), "BlackMetal", uv_scale=0.5)
    ab.add_profile_frame_rect((0.0, -0.004, 0.19), 1.22, 0.40, 0.042, 0.045, "Walnut")
    # Brass diagonal lattice bars spaced cleanly at y=-0.012 and y=-0.020 (no coplanar overlap!)
    for i in range(-4, 5):
        xc = i * 0.125
        ab.add_sweep_tube([(xc - 0.10, -0.006, 0.045), (xc + 0.10, -0.006, 0.335)], 0.0055, "Brass", segs=6, interp_per_seg=1)
        ab.add_sweep_tube([(xc + 0.10, -0.015, 0.045), (xc - 0.10, -0.015, 0.335)], 0.0055, "Brass", segs=6, interp_per_seg=1)
    return ab.finalize()


def build_curtain_pair(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Curtain_Pair", "Architecture", mats)
    # Origin at floor-level relative to window bottom (placed at z=0.75 in room -> top pelmet at z=3.34, hem at z=0.05)
    # Pelmet & brass rod sit proud of wall casing (y in [-0.28, -0.06]), zero collision with window or vent!
    top_z = 2.48
    tie_z = 0.72
    bot_z = -0.68   # world z = 0.07m, gracefully hovering above floor without sinking
    # Carved wooden pelmet box with cornice & brass rod
    ab.add_box((0.0, -0.18, top_z + 0.10), (2.22, 0.24, 0.14), "DarkWood", bevel=0.008, segs=2, uv_scale=0.7)
    ab.add_box((0.0, -0.19, top_z + 0.18), (2.30, 0.27, 0.04), "Walnut", bevel=0.006, segs=2, uv_scale=0.7)
    ab.add_box((0.0, -0.305, top_z + 0.10), (2.10, 0.010, 0.014), "Brass", uv_scale=0.4)
    # Brass curtain rod + finials
    ab.add_sweep_tube([(-1.12, -0.20, top_z + 0.01), (1.12, -0.20, top_z + 0.01)], 0.014, "Brass", segs=12, interp_per_seg=1)
    for sx in (-1.0, 1.0):
        ab.add_uv_sphere((sx * 1.15, -0.20, top_z + 0.01), (0.026, 0.026, 0.026), "Brass", segs=14, rings=10)

    # Thick gathered velvet-blue drapes (closed watertight shell, solidify=0.006m, zero inverted normals!)
    nu, nv = 24, 30
    for side in (-1.0, 1.0):
        grid: list[list[Vector]] = []
        for j in range(nv + 1):
            fz = j / nv
            z = bot_z + (top_z - bot_z) * fz
            if z >= tie_z:
                q = (top_z - z) / (top_z - tie_z)  # 0 top -> 1 tie
                center_x = 0.68 + 0.29 * (q * q)
                width = 0.62 * (1.0 - q) + 0.19 * q
                amp = 0.052 * (1.0 - 0.55 * q)
                forward = 0.015 * math.sin(q * math.pi)
            else:
                q = (tie_z - z) / (tie_z - bot_z)  # 0 tie -> 1 floor hem
                center_x = 0.97 + 0.02 * q
                width = 0.19 + 0.19 * (q ** 0.78)
                amp = 0.024 + 0.032 * q
                forward = 0.020 * q
            row: list[Vector] = []
            for i in range(nu + 1):
                u = i / nu
                x = side * (center_x + (u - 0.5) * width)
                fold = amp * math.cos(u * math.tau * 4.0) + 0.010 * math.sin(u * math.tau * 8.0)
                y = -0.21 - forward + fold
                row.append(Vector((x, y, z)))
            # Keep winding consistent on left & right sides
            if side < 0:
                row.reverse()
            grid.append(row)
        ab.add_grid_mesh(grid, "CurtainBlue", smooth=True, solidify=0.008, uv_range=(0.0, 1.2, 0.0, 3.0))

        # Curtain brass rings along rod
        for i in range(6):
            rx = side * (0.40 + i * 0.112)
            ring_pts = [
                (rx, -0.20 + 0.022 * math.cos(k * math.tau / 12), top_z + 0.01 + 0.022 * math.sin(k * math.tau / 12))
                for k in range(12)
            ]
            ab.add_sweep_tube(ring_pts, 0.0038, "Brass", segs=6, closed=True, interp_per_seg=1)

        # Tieback braided cord & tassel hugging narrow bundle
        cord_pts = [
            (side * 0.97 + 0.115 * math.cos(k * math.tau / 16), -0.21 + 0.048 * math.sin(k * math.tau / 16), tie_z)
            for k in range(16)
        ]
        ab.add_sweep_tube(cord_pts, 0.008, "Brass", segs=6, closed=True, interp_per_seg=1)
        tx = side * 0.86
        ab.add_sweep_tube([(tx, -0.24, tie_z), (tx, -0.245, tie_z - 0.11)], 0.0045, "Brass", segs=6, interp_per_seg=1)
        ab.add_lathe(
            [(0.0, 0.0), (0.018, 0.0), (0.012, 0.065), (0.018, 0.078), (0.0, 0.095)],
            center=(tx, -0.245, tie_z - 0.205), mat="Brass", segs=12,
        )

    # Full-height inner sheer lace curtain (from rod down to floor sill — NEVER cut off mid-window!)
    su, sv = 24, 8
    sheer_grid: list[list[Vector]] = []
    for j in range(sv + 1):
        z = 0.08 + (top_z - 0.08) * (j / sv)
        row = []
        for i in range(su + 1):
            u = i / su
            x = -0.82 + 1.64 * u
            y = -0.105 + 0.022 * math.cos(u * math.tau * 6.0)
            row.append(Vector((x, y, z)))
        sheer_grid.append(row)
    ab.add_grid_mesh(sheer_grid, "SheerLace", smooth=True, solidify=0.0, uv_range=(0.0, 3.0, 0.0, 3.6))
    return ab.finalize()


def build_all_arch(mats: dict) -> dict[str, bpy.types.Collection]:
    cols = {}
    for col in (
        build_floor(mats),
        build_wall_panel(mats, 1.0),
        build_wall_panel(mats, 2.0),
        build_wall_window_opening(mats),
        build_window_tall(mats),
        build_wall_door_opening(mats),
        build_door_frame(mats),
        build_door_leaf(mats),
        build_ceiling_coffer(mats),
        build_cornice(mats),
        build_skirting(mats),
        build_vent_lattice(mats),
        build_curtain_pair(mats),
    ):
        cols[col.name] = col
    return cols
