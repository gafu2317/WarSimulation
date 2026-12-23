"""Lighting assets (5) for GrandStudyV2: Chandelier, Wall_Sconce, Desk_Lamp, Table_Lamp, Candelabra."""
from __future__ import annotations

import math
import bpy
from mathutils import Vector
from kit import AssetBuilder


def _add_pleated_shade(ab: AssetBuilder, center: tuple[float, float, float],
                       r_bot: float, r_top: float, h: float, segs: int = 24) -> None:
    """Thin-walled closed tapered linen lampshade with brass rolled top/bottom rims."""
    cx, cy, cz = center
    t = 0.004
    prof = [
        (r_bot, 0.0),
        (r_top, h),
        (r_top - t, h),
        (r_bot - t, 0.0),
        (r_bot, 0.0),
    ]
    ab.add_lathe(prof, center=(cx, cy, cz), mat="ShadeLinen", segs=segs, cap_bottom=False, cap_top=False, uv_unit_v=True, uv_turns=1.0)
    for zz, rr in ((cz, r_bot), (cz + h, r_top)):
        pts = [(cx + rr * math.cos(k * math.tau / 20), cy + rr * math.sin(k * math.tau / 20), zz) for k in range(20)]
        ab.add_sweep_tube(pts, 0.004, "Brass", segs=6, closed=True, interp_per_seg=1)


def build_chandelier(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Chandelier", "Lighting", mats)
    # Central turned brass stem (total height ~1.12m from bottom finial to ceiling rose)
    stem_prof = [
        (0.0, 0.0),
        (0.012, 0.015),
        (0.025, 0.04),
        (0.014, 0.07),
        (0.078, 0.11),
        (0.095, 0.15),
        (0.068, 0.19),
        (0.032, 0.24),
        (0.024, 0.36),
        (0.048, 0.44),
        (0.024, 0.52),
        (0.056, 0.58),
        (0.030, 0.64),
        (0.0, 0.66),
    ]
    ab.add_lathe(stem_prof, center=(0.0, 0.0, 0.0), mat="Brass", segs=24)

    # 8 graceful double-S scroll brass arms with bobeche saucers, candles, shades & crystal drops
    for i in range(8):
        a = i * math.tau / 8.0
        ca, sa = math.cos(a), math.sin(a)
        arm_pts = [
            (0.072 * ca, 0.072 * sa, 0.17),
            (0.22 * ca, 0.22 * sa, 0.10),
            (0.39 * ca, 0.39 * sa, 0.12),
            (0.51 * ca, 0.51 * sa, 0.24),
            (0.52 * ca, 0.52 * sa, 0.34),
        ]
        ab.add_sweep_tube(arm_pts, [0.014, 0.012, 0.010, 0.009, 0.009], "Brass", segs=8, interp_per_seg=6)
        # Upper delicate scroll brace from hub to mid-arm
        brace_pts = [
            (0.038 * ca, 0.038 * sa, 0.52),
            (0.24 * ca, 0.24 * sa, 0.44),
            (0.36 * ca, 0.36 * sa, 0.28),
            (0.42 * ca, 0.42 * sa, 0.18),
        ]
        ab.add_sweep_tube(brace_pts, 0.0055, "Brass", segs=6, interp_per_seg=5)
        ax, ay = 0.52 * ca, 0.52 * sa
        # Bobeche drip saucer + candle sleeve
        ab.add_lathe(
            [(0.0, 0.0), (0.044, 0.005), (0.052, 0.022), (0.046, 0.026), (0.016, 0.014), (0.0, 0.014)],
            center=(ax, ay, 0.335), mat="Brass", segs=16,
        )
        ab.add_lathe([(0.0, 0.0), (0.013, 0.0), (0.013, 0.085), (0.0, 0.085)], center=(ax, ay, 0.345), mat="WaxCandle", segs=10)
        _add_pleated_shade(ab, (ax, ay, 0.38), 0.105, 0.068, 0.165, segs=20)
        # Faceted crystal teardrop beneath bobeche & lower arch
        ab.add_uv_sphere((ax, ay, 0.28), (0.016, 0.016, 0.036), "Crystal", segs=8, rings=5)
        ab.add_uv_sphere((0.36 * ca, 0.36 * sa, 0.075), (0.018, 0.018, 0.042), "Crystal", segs=8, rings=5)

    # Bottom finial crystal prism
    ab.add_uv_sphere((0.0, 0.0, -0.04), (0.026, 0.026, 0.055), "Crystal", segs=10, rings=6)

    # Brass suspension chain links to ceiling rose
    for i in range(6):
        zc = 0.67 + i * 0.065
        if i % 2 == 0:
            pts = [(0.020 * math.cos(k * math.tau / 12), 0.0, zc + 0.032 * math.sin(k * math.tau / 12)) for k in range(12)]
        else:
            pts = [(0.0, 0.020 * math.cos(k * math.tau / 12), zc + 0.032 * math.sin(k * math.tau / 12)) for k in range(12)]
        ab.add_sweep_tube(pts, 0.0055, "Brass", segs=6, closed=True, interp_per_seg=1)

    # Ceiling rose canopy (z=1.05..1.12)
    ab.add_lathe(
        [(0.0, 1.05), (0.045, 1.05), (0.095, 1.075), (0.165, 1.095), (0.17, 1.12), (0.0, 1.12)],
        center=(0.0, 0.0, 0.0), mat="Brass", segs=24,
    )
    return ab.finalize()


def build_wall_sconce(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Wall_Sconce", "Lighting", mats)
    # Ornate oval brass backplate mounted flush against wall (y=0.0)
    ab.add_uv_sphere((0.0, -0.012, 0.22), (0.068, 0.020, 0.125), "Brass", segs=18, rings=10)
    ab.add_uv_sphere((0.0, -0.026, 0.22), (0.028, 0.014, 0.052), "BrassDark", segs=12, rings=8)
    # Smooth S-curved brass arm projecting forward (-Y)
    arm_pts = [(0.0, -0.018, 0.18), (0.0, -0.10, 0.08), (0.0, -0.21, 0.10), (0.0, -0.26, 0.20), (0.0, -0.26, 0.26)]
    ab.add_sweep_tube(arm_pts, [0.012, 0.010, 0.009, 0.009, 0.008], "Brass", segs=8, interp_per_seg=6)
    ab.add_lathe(
        [(0.0, 0.0), (0.042, 0.004), (0.048, 0.020), (0.042, 0.024), (0.015, 0.012), (0.0, 0.012)],
        center=(0.0, -0.26, 0.255), mat="Brass", segs=16,
    )
    ab.add_lathe([(0.0, 0.0), (0.012, 0.0), (0.012, 0.075), (0.0, 0.075)], center=(0.0, -0.26, 0.265), mat="WaxCandle", segs=10)
    _add_pleated_shade(ab, (0.0, -0.26, 0.29), 0.108, 0.068, 0.155, segs=20)
    return ab.finalize()


def build_desk_lamp(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Desk_Lamp", "Lighting", mats)
    # Cast antique brass pedestal base & stem
    ab.add_lathe(
        [(0.0, 0.0), (0.125, 0.0), (0.135, 0.014), (0.118, 0.026), (0.075, 0.048),
         (0.042, 0.085), (0.022, 0.14), (0.019, 0.34), (0.036, 0.375), (0.018, 0.42),
         (0.015, 0.62), (0.0, 0.62)],
        center=(0.0, 0.0, 0.0), mat="Brass", segs=28,
    )
    # Tiffany-style stained glass dome shade (ONE smooth mesh with StainedGlass PBR — replaces 93 curves!)
    r_dom = 0.235
    h_dom = 0.195
    z0 = 0.435
    prof = []
    segs_v = 14
    # Outer dome from rim to top
    for i in range(segs_v + 1):
        a = (i / segs_v) * (math.pi * 0.5)
        prof.append((r_dom * math.cos(a), z0 + h_dom * math.sin(a)))
    # Inner dome back down (closed shell for solid shading)
    for i in range(segs_v, -1, -1):
        a = (i / segs_v) * (math.pi * 0.5)
        prof.append((max(0.008, (r_dom - 0.006) * math.cos(a)), z0 + (h_dom - 0.006) * math.sin(a)))
    prof.append(prof[0])
    ab.add_lathe(prof, center=(0.0, 0.0, 0.0), mat="StainedGlass", segs=32, cap_bottom=False, cap_top=False,
                 uv_unit_v=True, uv_turns=1.0)
    # Rolled brass rim & cast finial cap
    rim_pts = [(r_dom * math.cos(k * math.tau / 28), r_dom * math.sin(k * math.tau / 28), z0) for k in range(28)]
    ab.add_sweep_tube(rim_pts, 0.0055, "Brass", segs=6, closed=True, interp_per_seg=1)
    ab.add_lathe(
        [(0.0, 0.626), (0.042, 0.626), (0.036, 0.638), (0.014, 0.650), (0.016, 0.668), (0.007, 0.684), (0.0, 0.692)],
        center=(0.0, 0.0, 0.0), mat="Brass", segs=18,
    )
    return ab.finalize()


def build_table_lamp(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Table_Lamp", "Lighting", mats)
    # Brass base foot & collar
    ab.add_lathe(
        [(0.0, 0.0), (0.095, 0.0), (0.102, 0.018), (0.082, 0.036), (0.0, 0.038)],
        center=(0.0, 0.0, 0.0), mat="Brass", segs=24,
    )
    # Classic baluster porcelain urn body with Porcelain PBR cobalt/gold bands
    ab.add_lathe(
        [(0.0, 0.036), (0.064, 0.036), (0.096, 0.11), (0.112, 0.19), (0.092, 0.27),
         (0.048, 0.32), (0.044, 0.36), (0.0, 0.36)],
        center=(0.0, 0.0, 0.0), mat="Porcelain", segs=26, uv_unit_v=True,
    )
    # Brass neck & finial
    ab.add_lathe([(0.0, 0.358), (0.048, 0.358), (0.032, 0.382), (0.016, 0.42), (0.0, 0.42)], center=(0.0, 0.0, 0.0), mat="Brass", segs=16)
    _add_pleated_shade(ab, (0.0, 0.0, 0.345), 0.215, 0.138, 0.225, segs=26)
    ab.add_lathe([(0.0, 0.57), (0.016, 0.57), (0.010, 0.595), (0.0, 0.61)], center=(0.0, 0.0, 0.0), mat="Brass", segs=12)
    return ab.finalize()


def build_candelabra(mats: dict) -> bpy.types.Collection:
    ab = AssetBuilder("Candelabra", "Lighting", mats)
    ab.add_lathe(
        [(0.0, 0.0), (0.082, 0.0), (0.088, 0.015), (0.056, 0.036), (0.024, 0.075),
         (0.016, 0.16), (0.028, 0.21), (0.016, 0.26), (0.026, 0.30), (0.0, 0.30)],
        center=(0.0, 0.0, 0.0), mat="Brass", segs=20,
    )
    for x in (-0.145, 0.0, 0.145):
        if abs(x) > 0.01:
            pts = [(0.0, 0.0, 0.18), (x * 0.45, 0.0, 0.14), (x * 0.88, 0.0, 0.19), (x, 0.0, 0.285)]
            ab.add_sweep_tube(pts, [0.009, 0.008, 0.007, 0.007], "Brass", segs=8, interp_per_seg=6)
        cup_z = 0.285 if abs(x) > 0.01 else 0.30
        ab.add_lathe(
            [(0.0, 0.0), (0.036, 0.004), (0.040, 0.018), (0.018, 0.028), (0.0, 0.028)],
            center=(x, 0.0, cup_z), mat="Brass", segs=14,
        )
        candle_h = 0.145 if abs(x) > 0.01 else 0.175
        ab.add_lathe([(0.0, 0.0), (0.011, 0.0), (0.011, candle_h), (0.0, candle_h)],
                     center=(x, 0.0, cup_z + 0.026), mat="WaxCandle", segs=10)
        ab.add_sweep_tube([(x, 0.0, cup_z + 0.026 + candle_h), (x, 0.0, cup_z + 0.038 + candle_h)],
                          0.0018, "BlackMetal", segs=5, interp_per_seg=1)
    return ab.finalize()


def build_all_lighting(mats: dict) -> dict[str, bpy.types.Collection]:
    cols = {}
    for col in (
        build_chandelier(mats),
        build_wall_sconce(mats),
        build_desk_lamp(mats),
        build_table_lamp(mats),
        build_candelabra(mats),
    ):
        cols[col.name] = col
    return cols
