"""Generate deterministic seamless PBR textures and derive Normal/Mask maps from art textures.

Runs inside Blender Python (uses numpy + bpy.data.images; no external PIL required).
Usage:
  sh Tools/Blender/run_background.sh --factory-startup --disable-autoexec --python-exit-code 1 \
    --python Tools/Blender/GrandStudyV2/generate_textures.py
"""
from __future__ import annotations

import math
from pathlib import Path
import numpy as np
import bpy

ROOT = Path(__file__).resolve().parents[3]
SRC_TEX = ROOT / "ArtSource/Blender/GrandStudy/Textures"
OUT_TEX = ROOT / "Assets/Models/GrandStudy/Textures"
REVIEW_DIR = ROOT / "Artifacts/GrandStudyReview"


# -----------------------------------------------------------------------------
# Pure numpy image & noise helpers
# -----------------------------------------------------------------------------

def save_rgba(path: Path, arr: np.ndarray, colorspace: str = "sRGB") -> None:
    """Save HxWx4 float32 [0..1] array (top-to-bottom row order) as PNG."""
    h, w, c = arr.shape
    assert c == 4, arr.shape
    # Blender image.pixels is bottom-to-top
    flipped = np.ascontiguousarray(np.clip(arr[::-1, :, :], 0.0, 1.0), dtype=np.float32)
    img = bpy.data.images.new(name=path.stem, width=w, height=h, alpha=True, float_buffer=False)
    img.colorspace_settings.name = colorspace
    img.pixels.foreach_set(flipped.ravel())
    img.filepath_raw = str(path)
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def load_rgba(path: Path, target_size: tuple[int, int] | None = None) -> np.ndarray:
    """Load image as HxWx4 float32 [0..1] (top-to-bottom row order)."""
    img = bpy.data.images.load(str(path), check_existing=False)
    if target_size is not None and (img.size[0] != target_size[0] or img.size[1] != target_size[1]):
        img.scale(target_size[0], target_size[1])
    w, h = img.size[0], img.size[1]
    buf = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(buf)
    bpy.data.images.remove(img)
    arr = buf.reshape((h, w, 4))[::-1, :, :].copy()
    return arr


def rgb_to_gray(rgb: np.ndarray) -> np.ndarray:
    return (0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]).astype(np.float32)


def height_to_normal(height: np.ndarray, strength: float = 2.0, wrap: bool = True) -> np.ndarray:
    """Convert HxW float height [0..1] into OpenGL tangent-space normal RGBA (Y up)."""
    if wrap:
        dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * strength
        dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5 * strength
    else:
        dx = np.gradient(height, axis=1) * strength
        dy = np.gradient(height, axis=0) * strength
    # Image row increases downward; OpenGL normal +Y points upward.
    nx = -dx
    ny = dy
    nz = np.ones_like(height)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    out = np.empty((*height.shape, 4), dtype=np.float32)
    out[..., 0] = nx * inv_len * 0.5 + 0.5
    out[..., 1] = ny * inv_len * 0.5 + 0.5
    out[..., 2] = nz * inv_len * 0.5 + 0.5
    out[..., 3] = 1.0
    return out


def make_mask(metallic: np.ndarray | float, roughness: np.ndarray | float) -> np.ndarray:
    """URP MetallicSmoothness: R=Metallic, G=0, B=0, A=Smoothness (1-Roughness)."""
    if isinstance(metallic, np.ndarray):
        h, w = metallic.shape
        m = np.clip(metallic, 0.0, 1.0)
    else:
        assert isinstance(roughness, np.ndarray)
        h, w = roughness.shape
        m = np.full((h, w), float(metallic), dtype=np.float32)
    if isinstance(roughness, np.ndarray):
        r = np.clip(roughness, 0.0, 1.0)
    else:
        r = np.full((h, w), float(roughness), dtype=np.float32)
    out = np.zeros((h, w, 4), dtype=np.float32)
    out[..., 0] = m
    out[..., 1] = m * 0.0  # keep G/B zero for URP Lit
    out[..., 2] = 0.0
    out[..., 3] = 1.0 - r
    return out


def make_rgba(rgb: np.ndarray, alpha: np.ndarray | float = 1.0) -> np.ndarray:
    out = np.empty((*rgb.shape[:2], 4), dtype=np.float32)
    out[..., :3] = np.clip(rgb, 0.0, 1.0)
    out[..., 3] = alpha if isinstance(alpha, np.ndarray) else float(alpha)
    return out


def make_seamless_blend(arr: np.ndarray, blend_x: bool = True, blend_y: bool = True, frac: float = 0.14) -> np.ndarray:
    """Cosine-crossfade shifted copy near borders to eliminate visible tiling seams."""
    out = arr.copy()
    h, w = arr.shape[:2]
    if blend_x:
        shifted = np.roll(out, w // 2, axis=1)
        x = np.linspace(0.0, 1.0, w, endpoint=False, dtype=np.float32)
        dist = np.minimum(x, 1.0 - x)
        t = np.clip(dist / frac, 0.0, 1.0)
        # 0 at seam (edge), 1 in interior
        wt = 0.5 - 0.5 * np.cos(t * math.pi)
        wt = wt[None, :, None]
        out = out * wt + shifted * (1.0 - wt)
    if blend_y:
        shifted = np.roll(out, h // 2, axis=0)
        y = np.linspace(0.0, 1.0, h, endpoint=False, dtype=np.float32)
        dist = np.minimum(y, 1.0 - y)
        t = np.clip(dist / frac, 0.0, 1.0)
        wt = 0.5 - 0.5 * np.cos(t * math.pi)
        wt = wt[:, None, None]
        out = out * wt + shifted * (1.0 - wt)
    return out


def tileable_noise(h: int, w: int, freq_x: int, freq_y: int, seed: int) -> np.ndarray:
    """Smooth periodic value noise via bilinear upsampling of random periodic grid."""
    rng = np.random.default_rng(seed)
    grid = rng.random((freq_y, freq_x), dtype=np.float32)
    yy = np.linspace(0.0, freq_y, h, endpoint=False, dtype=np.float32)
    xx = np.linspace(0.0, freq_x, w, endpoint=False, dtype=np.float32)
    y0 = np.floor(yy).astype(np.int32) % freq_y
    x0 = np.floor(xx).astype(np.int32) % freq_x
    y1 = (y0 + 1) % freq_y
    x1 = (x0 + 1) % freq_x
    ty = (yy - np.floor(yy))
    tx = (xx - np.floor(xx))
    sy = ty * ty * (3.0 - 2.0 * ty)
    sx = tx * tx * (3.0 - 2.0 * tx)
    v00 = grid[y0[:, None], x0[None, :]]
    v10 = grid[y0[:, None], x1[None, :]]
    v01 = grid[y1[:, None], x0[None, :]]
    v11 = grid[y1[:, None], x1[None, :]]
    top = v00 * (1.0 - sx[None, :]) + v10 * sx[None, :]
    bot = v01 * (1.0 - sx[None, :]) + v11 * sx[None, :]
    return top * (1.0 - sy[:, None]) + bot * sy[:, None]


def tileable_fbm(h: int, w: int, base_fx: int, base_fy: int, octaves: int = 5, seed: int = 1, gain: float = 0.5) -> np.ndarray:
    total = np.zeros((h, w), dtype=np.float32)
    amp = 1.0
    norm = 0.0
    for i in range(octaves):
        fx = min(w, base_fx * (2 ** i))
        fy = min(h, base_fy * (2 ** i))
        total += amp * tileable_noise(h, w, fx, fy, seed + i * 97)
        norm += amp
        amp *= gain
    return total / norm


def lerp_color(c0: tuple[float, float, float], c1: tuple[float, float, float], t: np.ndarray) -> np.ndarray:
    t = np.clip(t, 0.0, 1.0)[..., None]
    a = np.array(c0, dtype=np.float32)[None, None, :]
    b = np.array(c1, dtype=np.float32)[None, None, :]
    return a * (1.0 - t) + b * t


def draw_segment_mask(yy: np.ndarray, xx: np.ndarray, x0: float, y0: float, x1: float, y1: float, half_w: float) -> np.ndarray:
    dx, dy = x1 - x0, y1 - y0
    denom = dx * dx + dy * dy + 1e-12
    t = np.clip(((xx - x0) * dx + (yy - y0) * dy) / denom, 0.0, 1.0)
    px = x0 + t * dx
    py = y0 + t * dy
    dist = np.sqrt((xx - px) ** 2 + (yy - py) ** 2)
    return np.clip(1.0 - (dist - half_w * 0.7) / max(half_w * 0.35, 1e-4), 0.0, 1.0)


def save_pbr(stem: str, base_rgba: np.ndarray, normal_rgba: np.ndarray, mask_rgba: np.ndarray | None = None) -> None:
    save_rgba(OUT_TEX / f"{stem}_base.png", base_rgba, "sRGB")
    save_rgba(OUT_TEX / f"{stem}_normal.png", normal_rgba, "Non-Color")
    if mask_rgba is not None:
        save_rgba(OUT_TEX / f"{stem}_mask.png", mask_rgba, "Non-Color")
    print(f"TEX {stem} ({base_rgba.shape[1]}x{base_rgba.shape[0]})", flush=True)


# -----------------------------------------------------------------------------
# 1. Process AI-generated hero artwork textures (seamless check + Normal/Mask)
# -----------------------------------------------------------------------------

def process_hero_textures() -> None:
    # wallpaper_damask
    wp = load_rgba(SRC_TEX / "wallpaper_damask_base.png", (1024, 1024))
    wp = make_seamless_blend(wp, True, True, 0.12)
    # Soften extreme contrast slightly so wallpaper reads refined behind furniture
    wp[..., :3] = wp[..., :3] * 0.86 + np.array([0.04, 0.06, 0.045], dtype=np.float32)
    wp[..., 3] = 1.0
    g = rgb_to_gray(wp[..., :3])
    n = height_to_normal(g, strength=1.4, wrap=True)
    # Subtle matte fabric sheen on raised damask motif
    r = 0.90 - 0.14 * np.clip((g - 0.25) * 1.6, 0.0, 1.0)
    save_pbr("wallpaper_damask", wp, n, make_mask(0.0, r))

    # rug_large (3:2)
    rl = load_rgba(SRC_TEX / "rug_large_base.png", (1024, 682))
    rl[..., 3] = 1.0
    g = rgb_to_gray(rl[..., :3])
    weave = tileable_fbm(682, 1024, 128, 96, octaves=3, seed=11) * 0.35
    n = height_to_normal(g * 0.3 + weave, strength=2.6, wrap=False)
    r = np.clip(0.92 + (weave - 0.17) * 0.18, 0.82, 0.98)
    save_pbr("rug_large", rl, n, make_mask(0.0, r))

    # rug_runner (1:3)
    rr_src = load_rgba(SRC_TEX / "rug_runner_base.png", (384, 1024))
    rr_src[..., 3] = 1.0
    g = rgb_to_gray(rr_src[..., :3])
    weave = tileable_fbm(1024, 384, 64, 160, octaves=3, seed=13) * 0.35
    n = height_to_normal(g * 0.3 + weave, strength=2.6, wrap=False)
    r = np.clip(0.92 + (weave - 0.17) * 0.18, 0.82, 0.98)
    save_pbr("rug_runner", rr_src, n, make_mask(0.0, r))

    # globe_map (2:1 equirectangular)
    gm = load_rgba(SRC_TEX / "globe_map_base.png", (1024, 512))
    gm = make_seamless_blend(gm, True, False, 0.08)
    gm[..., 3] = 1.0
    g = rgb_to_gray(gm[..., :3])
    paper = tileable_fbm(512, 1024, 64, 32, octaves=3, seed=17)
    n = height_to_normal(paper * 0.25 + g * 0.12, strength=1.2, wrap=True)
    # Slightly glossy varnished antique globe
    r = np.clip(0.32 + (paper - 0.5) * 0.10, 0.24, 0.44)
    save_pbr("globe_map", gm, n, make_mask(0.0, r))

    # stained_glass (2:1 horizontal wrap)
    sg = load_rgba(SRC_TEX / "stained_glass_base.png", (1024, 512))
    sg = make_seamless_blend(sg, True, False, 0.09)
    sg[..., 3] = 1.0
    g = rgb_to_gray(sg[..., :3])
    # Dark lead came lines are lower/rougher/slightly metallic
    lead = np.clip((0.26 - g) * 6.0, 0.0, 1.0)
    hmap = (1.0 - lead) * 0.6 + lead * 0.95
    n = height_to_normal(hmap, strength=3.0, wrap=True)
    m = lead * 0.65
    r = 0.22 * (1.0 - lead) + 0.52 * lead
    save_pbr("stained_glass", sg, n, make_mask(m, r))

    # brocade_cushion (1:1 seamless)
    bc = load_rgba(SRC_TEX / "brocade_cushion_base.png", (512, 512))
    bc = make_seamless_blend(bc, True, True, 0.14)
    bc[..., 3] = 1.0
    g = rgb_to_gray(bc[..., :3])
    weave = tileable_fbm(512, 512, 96, 96, octaves=3, seed=23)
    n = height_to_normal(g * 0.55 + weave * 0.22, strength=2.4, wrap=True)
    gold_hint = np.clip((g - 0.35) * 2.2, 0.0, 1.0)
    m = gold_hint * 0.25
    r = 0.80 - gold_hint * 0.22
    save_pbr("brocade_cushion", bc, n, make_mask(m, r))


# -----------------------------------------------------------------------------
# 2. Procedural seamless architectural & furniture PBR sets
# -----------------------------------------------------------------------------

def generate_wood(stem: str, size: int, dark: tuple[float, float, float], light: tuple[float, float, float],
                  base_rough: float, seed: int, planks: bool = False) -> None:
    y = np.linspace(0.0, 1.0, size, endpoint=False, dtype=np.float32)[:, None]
    x = np.linspace(0.0, 1.0, size, endpoint=False, dtype=np.float32)[None, :]
    if planks:
        # Staggered oak floorboards: 8 boards across X, varying lengths along Y
        num_cols = 8
        rng = np.random.default_rng(seed)
        col_idx = np.floor(x * num_cols).astype(np.int32)
        col_frac = (x * num_cols) - col_idx
        col_offset = rng.random(num_cols, dtype=np.float32)
        rows_per_col = 2
        row_coord = (y + col_offset[col_idx]) % 1.0
        row_idx = np.floor(row_coord * rows_per_col).astype(np.int32)
        row_frac = row_coord * rows_per_col - row_idx
        board_id = col_idx * rows_per_col + row_idx
        board_tone = rng.uniform(-0.14, 0.14, num_cols * rows_per_col).astype(np.float32)[board_id]
        board_shift = rng.uniform(0.0, 1.0, num_cols * rows_per_col).astype(np.float32)[board_id]
        # Plank seams
        seam_x = np.clip(np.minimum(col_frac, 1.0 - col_frac) / 0.022, 0.0, 1.0)
        seam_y = np.clip(np.minimum(row_frac, 1.0 - row_frac) / 0.009, 0.0, 1.0)
        seam = np.minimum(seam_x, seam_y)
        warp = tileable_fbm(size, size, 6, 3, octaves=4, seed=seed + 5)
        fine = tileable_fbm(size, size, 64, 8, octaves=4, seed=seed + 19)
        ring_arg = ((x + board_shift * 0.37) * 28.0 + warp * 5.2 + board_tone * 2.0) * math.tau
        grain = 0.5 + 0.5 * np.sin(ring_arg)
        grain = 0.55 * grain + 0.45 * fine
        t = np.clip(grain * 0.72 + 0.16 + board_tone, 0.0, 1.0)
        rgb = lerp_color(dark, light, t)
        # Subtle bevel darkening at joints
        rgb *= (0.28 + 0.72 * seam)[..., None]
        hmap = (grain * 0.22 + 0.78) * (seam ** 0.7)
        rough = np.clip(base_rough + (0.5 - grain) * 0.12 + (1.0 - seam) * 0.32, 0.22, 0.92)
        save_pbr(stem, make_rgba(rgb, 1.0), height_to_normal(hmap, 4.5, True), make_mask(0.0, rough))
    else:
        warp = tileable_fbm(size, size, 4, 2, octaves=4, seed=seed)
        fibers = tileable_fbm(size, size, 48, 6, octaves=4, seed=seed + 13)
        knots = tileable_fbm(size, size, 6, 4, octaves=3, seed=seed + 37)
        # Wood grain runs along Y
        ring = np.sin((x * 16.0 + warp * 3.8 + knots * 0.8) * math.tau) * 0.5 + 0.5
        t = np.clip(ring * 0.45 + fibers * 0.45 + 0.05, 0.0, 1.0)
        rgb = lerp_color(dark, light, t)
        hmap = ring * 0.18 + fibers * 0.32
        rough = np.clip(base_rough + (0.5 - t) * 0.14, 0.18, 0.72)
        save_pbr(stem, make_rgba(rgb, 1.0), height_to_normal(hmap, 1.8, True), make_mask(0.0, rough))


def generate_leather(stem: str, base_rgb: tuple[float, float, float], rough_base: float, seed: int) -> None:
    sz = 512
    cells = tileable_fbm(sz, sz, 48, 48, octaves=4, seed=seed)
    pores = tileable_fbm(sz, sz, 128, 128, octaves=2, seed=seed + 17)
    macro = tileable_fbm(sz, sz, 6, 6, octaves=3, seed=seed + 41)
    # Soft pebble grain
    pebble = np.clip((cells - 0.32) * 1.9, 0.0, 1.0)
    hmap = pebble * 0.65 + pores * 0.25 + macro * 0.10
    dark = tuple(c * 0.62 for c in base_rgb)
    light = tuple(min(1.0, c * 1.38) for c in base_rgb)
    rgb = lerp_color(dark, light, np.clip(macro * 0.55 + pebble * 0.35, 0.0, 1.0))
    rough = np.clip(rough_base + (0.5 - pebble) * 0.18 + (macro - 0.5) * 0.10, 0.24, 0.85)
    save_pbr(stem, make_rgba(rgb, 1.0), height_to_normal(hmap, 2.5, True), make_mask(0.0, rough))


def generate_fabric(stem: str, dark: tuple[float, float, float], light: tuple[float, float, float],
                    rough_base: float, freq: int, seed: int, pleated: bool = False, damask: bool = False) -> None:
    sz = 512
    y = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)[:, None]
    x = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)[None, :]
    warp_t = 0.5 + 0.5 * np.sin(x * freq * math.tau)
    weft_t = 0.5 + 0.5 * np.sin(y * freq * math.tau)
    weave = 0.5 * (warp_t + weft_t)
    fuzz = tileable_fbm(sz, sz, 32, 32, octaves=3, seed=seed)
    hmap = weave * 0.55 + fuzz * 0.45
    t = fuzz * 0.55 + weave * 0.25
    if pleated:
        pleat = 0.5 + 0.5 * np.sin(x * 24.0 * math.tau)
        hmap = pleat * 0.72 + weave * 0.18 + fuzz * 0.10
        t = pleat * 0.48 + fuzz * 0.32 + 0.15
    elif damask:
        # Subtle tone-on-tone diamond floral for heavy curtain drape
        u = (x * 6.0) % 1.0 - 0.5
        v = (y * 6.0) % 1.0 - 0.5
        diamond = np.abs(u) + np.abs(v)
        motif = np.clip(1.0 - np.abs(diamond - 0.32) * 14.0, 0.0, 1.0)
        rosette = np.clip(1.0 - np.sqrt(u * u + v * v) / 0.14, 0.0, 1.0)
        pat = np.maximum(motif * 0.7, rosette)
        t = np.clip(t * 0.55 + pat * 0.48, 0.0, 1.0)
        hmap = hmap * 0.65 + pat * 0.35
    rgb = lerp_color(dark, light, t)
    rough = np.clip(rough_base + (0.5 - t) * 0.14, 0.55, 0.96)
    save_pbr(stem, make_rgba(rgb, 1.0), height_to_normal(hmap, 2.2, True), make_mask(0.0, rough))


def generate_metal(stem: str, dark: tuple[float, float, float], light: tuple[float, float, float],
                   metallic: float, rough_base: float, seed: int) -> None:
    sz = 512
    brush = tileable_fbm(sz, sz, 96, 8, octaves=3, seed=seed)
    patina = tileable_fbm(sz, sz, 8, 8, octaves=4, seed=seed + 29)
    t = np.clip(brush * 0.35 + patina * 0.65, 0.0, 1.0)
    rgb = lerp_color(dark, light, t)
    hmap = brush * 0.4 + patina * 0.3
    rough = np.clip(rough_base + (0.5 - patina) * 0.22 + (0.5 - brush) * 0.08, 0.16, 0.72)
    m = np.clip(metallic - (1.0 - patina) * 0.12, 0.6, 1.0)
    save_pbr(stem, make_rgba(rgb, 1.0), height_to_normal(hmap, 1.0, True), make_mask(m, rough))


def generate_mineral_and_soil() -> None:
    sz = 512
    # Plaster
    n1 = tileable_fbm(sz, sz, 10, 10, octaves=5, seed=101)
    n2 = tileable_fbm(sz, sz, 64, 64, octaves=3, seed=103)
    rgb = lerp_color((0.71, 0.67, 0.58), (0.83, 0.80, 0.72), n1 * 0.65 + n2 * 0.35)
    save_pbr("plaster", make_rgba(rgb, 1.0), height_to_normal(n1 * 0.5 + n2 * 0.5, 1.4, True),
             make_mask(0.0, np.clip(0.86 + (n2 - 0.5) * 0.12, 0.76, 0.96)))

    # Marble (ivory with delicate warm grey/ochre veins)
    y = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)[:, None]
    x = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)[None, :]
    turb = tileable_fbm(sz, sz, 4, 4, octaves=5, seed=121)
    vein = np.abs(np.sin((x * 2.0 + y * 1.0 + turb * 2.3) * math.tau))
    vein_line = np.clip((0.18 - vein) * 5.2, 0.0, 1.0)
    soft = tileable_fbm(sz, sz, 12, 12, octaves=3, seed=127)
    rgb = lerp_color((0.83, 0.80, 0.74), (0.52, 0.49, 0.45), vein_line * 0.62 + (1.0 - soft) * 0.15)
    save_pbr("marble", make_rgba(rgb, 1.0), height_to_normal(soft * 0.25 - vein_line * 0.12, 0.9, True),
             make_mask(0.0, np.clip(0.28 + vein_line * 0.16, 0.20, 0.52)))

    # Porcelain (cream glaze with subtle cobalt & gilt band along top/bottom V)
    y01 = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)[:, None]
    base = lerp_color((0.86, 0.84, 0.78), (0.93, 0.91, 0.86), tileable_fbm(sz, sz, 12, 12, 3, 131))
    band_cobalt = ((y01 > 0.16) & (y01 < 0.22)) | ((y01 > 0.78) & (y01 < 0.82))
    band_gold = ((y01 > 0.145) & (y01 < 0.16)) | ((y01 > 0.22) & (y01 < 0.235)) | ((y01 > 0.765) & (y01 < 0.78)) | ((y01 > 0.82) & (y01 < 0.835))
    rgb = base.copy()
    # Delicate floral dots inside cobalt band
    x01 = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)[None, :]
    dots = np.sin(x01 * 24.0 * math.tau) > 0.45
    rgb = np.where(band_cobalt[..., None], np.array([0.14, 0.23, 0.40], dtype=np.float32), rgb)
    rgb = np.where((band_cobalt & dots)[..., None], np.array([0.78, 0.68, 0.40], dtype=np.float32), rgb)
    rgb = np.where(band_gold[..., None], np.array([0.78, 0.61, 0.24], dtype=np.float32), rgb)
    metal = np.where(band_gold, 0.85, 0.0).astype(np.float32) * np.ones((1, sz), dtype=np.float32)
    rough = np.where(band_gold, 0.26, 0.16).astype(np.float32) * np.ones((1, sz), dtype=np.float32)
    hmap = np.where(band_gold, 0.7, np.where(band_cobalt, 0.55, 0.5)).astype(np.float32) * np.ones((1, sz), dtype=np.float32)
    save_pbr("porcelain", make_rgba(rgb, 1.0), height_to_normal(hmap, 1.2, True), make_mask(metal, rough))

    # Potting soil
    s1 = tileable_fbm(sz, sz, 24, 24, octaves=5, seed=149)
    s2 = tileable_fbm(sz, sz, 96, 96, octaves=3, seed=151)
    peb = np.clip((s2 - 0.66) * 4.5, 0.0, 1.0)
    rgb = lerp_color((0.06, 0.04, 0.025), (0.20, 0.13, 0.08), s1 * 0.7 + s2 * 0.3)
    rgb = lerp_color((0.0, 0.0, 0.0), (0.34, 0.28, 0.21), peb) * peb[..., None] + rgb * (1.0 - peb[..., None])
    save_pbr("soil", make_rgba(rgb, 1.0), height_to_normal(s1 * 0.6 + s2 * 0.4, 4.0, True),
             make_mask(0.0, np.clip(0.92 + (s2 - 0.5) * 0.1, 0.82, 0.99)))


# -----------------------------------------------------------------------------
# 3. High-detail atlas & prop textures (replace hundreds of 3D curves/boxes)
# -----------------------------------------------------------------------------

def generate_books_atlas() -> None:
    """1024x1024 atlas: 8 leather spine columns [0..0.8], leather cover [0.8..0.9], aged paper edges [0.9..1.0]."""
    sz = 1024
    rgb = np.zeros((sz, sz, 3), dtype=np.float32)
    hmap = np.full((sz, sz), 0.5, dtype=np.float32)
    metal = np.zeros((sz, sz), dtype=np.float32)
    rough = np.full((sz, sz), 0.68, dtype=np.float32)

    spine_colors = [
        (0.36, 0.07, 0.07),  # crimson
        (0.07, 0.15, 0.28),  # navy
        (0.08, 0.22, 0.13),  # forest green
        (0.42, 0.25, 0.09),  # ochre
        (0.24, 0.11, 0.06),  # dark chestnut
        (0.08, 0.08, 0.08),  # obsidian
        (0.55, 0.45, 0.29),  # parchment vellum
        (0.28, 0.05, 0.11),  # burgundy
    ]
    gold = np.array([0.80, 0.62, 0.22], dtype=np.float32)
    grain = tileable_fbm(sz, sz, 64, 64, octaves=3, seed=211)
    col_w = sz // 10  # 102 px (last slightly wider)

    for idx, base in enumerate(spine_colors):
        x0 = int(idx * sz * 0.1)
        x1 = int((idx + 1) * sz * 0.1)
        cw = x1 - x0
        g_slice = grain[:, x0:x1]
        base_arr = np.array(base, dtype=np.float32)
        col_rgb = base_arr[None, None, :] * (0.78 + 0.42 * g_slice[..., None])
        # Slight cylinder rounding shading from left to right edge of spine
        u = np.linspace(-1.0, 1.0, cw, dtype=np.float32)[None, :]
        curve = np.sqrt(np.clip(1.0 - 0.55 * u * u, 0.2, 1.0))
        col_rgb *= curve[..., None]
        # Vertical edge crease darkness
        edge = np.clip(np.minimum(np.arange(cw), cw - 1 - np.arange(cw)) / 5.0, 0.0, 1.0)[None, :]
        col_rgb *= (0.45 + 0.55 * edge)[..., None]

        v = np.linspace(0.0, 1.0, sz, dtype=np.float32)[:, None]
        # Raised spine bands (horizontal ribs + gold fillets)
        band_ys = [0.06, 0.20, 0.36, 0.64, 0.80, 0.94] if idx % 2 == 0 else [0.05, 0.18, 0.78, 0.95]
        for by in band_ys:
            band = np.clip(1.0 - np.abs(v - by) / 0.014, 0.0, 1.0)
            hmap[:, x0:x1] = np.maximum(hmap[:, x0:x1], 0.5 + 0.42 * band)
            fillet = np.clip(1.0 - np.abs(np.abs(v - by) - 0.012) / 0.005, 0.0, 1.0)
            fillet = fillet * (np.abs(u) < 0.88)
            col_rgb = col_rgb * (1.0 - fillet[..., None]) + gold[None, None, :] * fillet[..., None]
            metal[:, x0:x1] = np.maximum(metal[:, x0:x1], fillet * 0.9)
            rough[:, x0:x1] = rough[:, x0:x1] * (1.0 - fillet) + 0.26 * fillet

        # Contrasting title label panel & pseudo gilded lettering lines
        lbl = (v > 0.23) & (v < 0.335) & (np.abs(u) < 0.72)
        lbl_col = np.array([0.11, 0.06, 0.04] if idx != 5 else [0.36, 0.08, 0.07], dtype=np.float32)
        col_rgb = np.where(lbl[..., None], lbl_col[None, None, :], col_rgb)
        lbl_border = ((np.abs(v - 0.235) < 0.004) | (np.abs(v - 0.33) < 0.004)) & (np.abs(u) < 0.72)
        col_rgb = np.where(lbl_border[..., None], gold[None, None, :], col_rgb)
        metal[:, x0:x1] = np.where(lbl_border, 0.88, metal[:, x0:x1])
        for ly in (0.262, 0.283, 0.305):
            bar_w = 0.48 if ly != 0.283 else 0.34
            bar = (np.abs(v - ly) < 0.005) & (np.abs(u) < bar_w)
            col_rgb = np.where(bar[..., None], gold[None, None, :], col_rgb)
            metal[:, x0:x1] = np.where(bar, 0.9, metal[:, x0:x1])
            rough[:, x0:x1] = np.where(bar, 0.25, rough[:, x0:x1])

        # Center ornament diamond
        if idx % 3 != 2:
            d = np.abs(u * 0.65) + np.abs((v - 0.50) * 6.0)
            orn = np.clip(1.0 - np.abs(d - 0.22) * 18.0, 0.0, 1.0) * (np.abs(u) < 0.75)
            col_rgb = col_rgb * (1.0 - orn[..., None]) + gold[None, None, :] * orn[..., None]
            metal[:, x0:x1] = np.maximum(metal[:, x0:x1], orn * 0.85)
            rough[:, x0:x1] = rough[:, x0:x1] * (1.0 - orn) + 0.28 * orn

        rgb[:, x0:x1] = col_rgb
        rough[:, x0:x1] = np.where(metal[:, x0:x1] > 0.4, rough[:, x0:x1], 0.56 + 0.22 * (1.0 - g_slice))

    # Col 8: leather cover neutral warm brown (tintable via UV or shared)
    x0, x1 = int(0.8 * sz), int(0.9 * sz)
    g8 = grain[:, x0:x1]
    rgb[:, x0:x1] = lerp_color((0.14, 0.07, 0.045), (0.24, 0.13, 0.08), g8)
    hmap[:, x0:x1] = 0.45 + 0.15 * g8
    rough[:, x0:x1] = 0.68

    # Col 9: aged cream page block stripes
    x0, x1 = int(0.9 * sz), sz
    u9 = np.linspace(0.0, 1.0, x1 - x0, dtype=np.float32)[None, :]
    stripes = 0.5 + 0.5 * np.sin(u9 * 48.0 * math.tau)
    g9 = grain[:, x0:x1]
    rgb[:, x0:x1] = lerp_color((0.64, 0.55, 0.39), (0.83, 0.76, 0.58), stripes * 0.45 + g9 * 0.45)
    hmap[:, x0:x1] = 0.46 + 0.10 * stripes
    rough[:, x0:x1] = 0.86

    save_pbr("books_atlas", make_rgba(rgb, 1.0), height_to_normal(hmap, 2.2, False), make_mask(metal, rough))


def generate_chess_board() -> None:
    sz = 1024
    y = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)[:, None]
    x = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)[None, :]
    wood = tileable_fbm(sz, sz, 48, 8, octaves=4, seed=223)
    border = 0.08
    inside = (x >= border) & (x <= 1.0 - border) & (y >= border) & (y <= 1.0 - border)
    u = np.clip((x - border) / (1.0 - 2.0 * border), 0.0, 0.99999)
    v = np.clip((y - border) / (1.0 - 2.0 * border), 0.0, 0.99999)
    ix = np.floor(u * 8.0).astype(np.int32)
    iy = np.floor(v * 8.0).astype(np.int32)
    is_light = ((ix + iy) % 2) == 0
    # Slight per-square wood offset
    sq_grain = np.sin(((u * 8.0 + iy * 0.37) * 3.0 + wood * 2.5) * math.tau) * 0.5 + 0.5
    light_sq = lerp_color((0.76, 0.65, 0.46), (0.87, 0.78, 0.59), sq_grain * 0.5 + wood * 0.5)
    dark_sq = lerp_color((0.12, 0.065, 0.035), (0.24, 0.13, 0.07), sq_grain * 0.5 + wood * 0.5)
    frame_rgb = lerp_color((0.14, 0.07, 0.035), (0.26, 0.14, 0.075), wood)
    rgb = np.where(inside[..., None], np.where(is_light[..., None], light_sq, dark_sq), frame_rgb)
    # Fine brass inlay border around 8x8 field
    dist_edge = np.minimum(np.minimum(np.abs(x - border), np.abs(x - (1.0 - border))),
                           np.minimum(np.abs(y - border), np.abs(y - (1.0 - border))))
    in_brass = (dist_edge < 0.006) & (x > border - 0.007) & (x < 1.0 - border + 0.007) & (y > border - 0.007) & (y < 1.0 - border + 0.007)
    outer_brass = ((np.abs(x - 0.025) < 0.004) | (np.abs(x - 0.975) < 0.004) | (np.abs(y - 0.025) < 0.004) | (np.abs(y - 0.975) < 0.004)) & (x >= 0.02) & (x <= 0.98) & (y >= 0.02) & (y <= 0.98)
    brass_mask = in_brass | outer_brass
    rgb = np.where(brass_mask[..., None], np.array([0.80, 0.62, 0.24], dtype=np.float32), rgb)
    # Hairline marquetry seams between squares
    fx = (u * 8.0) % 1.0
    fy = (v * 8.0) % 1.0
    seam = inside & ((fx < 0.015) | (fx > 0.985) | (fy < 0.015) | (fy > 0.985))
    hmap = 0.55 + 0.06 * wood
    hmap = np.where(seam, 0.35, hmap)
    hmap = np.where(brass_mask, 0.68, hmap)
    metal = np.where(brass_mask, 0.88, 0.0).astype(np.float32)
    rough = np.where(brass_mask, 0.26, 0.26 + 0.08 * (1.0 - wood)).astype(np.float32)
    save_pbr("chess_board", make_rgba(rgb, 1.0), height_to_normal(hmap, 1.5, False), make_mask(metal, rough))


def generate_clock_face() -> None:
    sz = 512
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32) / sz - 0.5
    rr = np.sqrt(xx * xx + yy * yy) * 2.0  # 0 center, 1 edge
    ang = np.arctan2(xx, -yy)  # 0 at 12 o'clock, CW positive
    paper = tileable_fbm(sz, sz, 16, 16, 3, 241)
    rgb = lerp_color((0.83, 0.77, 0.64), (0.91, 0.86, 0.75), paper)
    # Aged rim vignette
    rgb *= np.clip(1.08 - 0.30 * (rr ** 2.2), 0.72, 1.0)[..., None]
    ink = np.array([0.09, 0.07, 0.05], dtype=np.float32)
    gold = np.array([0.66, 0.50, 0.20], dtype=np.float32)
    # Concentric rings
    for r_ring, w_ring, col in ((0.92, 0.015, ink), (0.87, 0.008, ink), (0.64, 0.008, ink), (0.60, 0.006, gold), (0.14, 0.010, gold)):
        mask = np.clip(1.0 - np.abs(rr - r_ring) / w_ring, 0.0, 1.0)
        rgb = rgb * (1.0 - mask[..., None]) + col[None, None, :] * mask[..., None]
    # 60 minute ticks
    for i in range(60):
        a = i * math.tau / 60.0
        ca, sa = math.sin(a), -math.cos(a)
        r0 = 0.80 if i % 5 == 0 else 0.835
        hw = 0.008 if i % 5 == 0 else 0.004
        m = draw_segment_mask(yy * 2.0, xx * 2.0, ca * r0, sa * r0, ca * 0.87, sa * 0.87, hw)
        rgb = rgb * (1.0 - m[..., None]) + ink[None, None, :] * m[..., None]
    # Clock face Roman numerals (upright outer-facing radial reading, clean crisp strokes)
    roman = ["XII", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI"]
    for i, glyph in enumerate(roman):
        a = i * math.tau / 12.0
        tx, ty = math.sin(a), -math.cos(a)      # outward radial direction (towards rim)
        rx, ry = math.cos(a), math.sin(a)       # clockwise tangent direction
        cx, cy = tx * 0.72, ty * 0.72
        n_bars = len(glyph)
        spacing = 0.032
        for k, ch in enumerate(glyph):
            off = (k - (n_bars - 1) * 0.5) * spacing
            bx, by = cx + rx * off, cy + ry * off
            if ch == "I":
                m = draw_segment_mask(yy * 2.0, xx * 2.0, bx - tx * 0.055, by - ty * 0.055, bx + tx * 0.055, by + ty * 0.055, 0.009)
            elif ch == "V":
                # Apex points inward (-tx, -ty), arms flare outward (+tx, +ty)
                m1 = draw_segment_mask(yy * 2.0, xx * 2.0, bx - rx * 0.020 + tx * 0.052, by - ry * 0.020 + ty * 0.052, bx - tx * 0.052, by - ty * 0.052, 0.008)
                m2 = draw_segment_mask(yy * 2.0, xx * 2.0, bx + rx * 0.020 + tx * 0.052, by + ry * 0.020 + ty * 0.052, bx - tx * 0.052, by - ty * 0.052, 0.008)
                m = np.maximum(m1, m2)
            else:  # X
                m1 = draw_segment_mask(yy * 2.0, xx * 2.0, bx - rx * 0.018 - tx * 0.052, by - ry * 0.018 - ty * 0.052, bx + rx * 0.018 + tx * 0.052, by + ry * 0.018 + ty * 0.052, 0.008)
                m2 = draw_segment_mask(yy * 2.0, xx * 2.0, bx + rx * 0.018 - tx * 0.052, by + ry * 0.018 - ty * 0.052, bx - rx * 0.018 + tx * 0.052, by - ry * 0.018 + ty * 0.052, 0.008)
                m = np.maximum(m1, m2)
            rgb = rgb * (1.0 - m[..., None]) + ink[None, None, :] * m[..., None]
    save_pbr("clock_face", make_rgba(rgb, 1.0), height_to_normal(paper * 0.15, 0.8, False),
             make_mask(0.0, np.full((sz, sz), 0.28, dtype=np.float32)))


def generate_phone_dial() -> None:
    sz = 512
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32) / sz - 0.5
    rr = np.sqrt(xx * xx + yy * yy) * 2.0
    cream = np.array([0.88, 0.83, 0.71], dtype=np.float32)
    brass = np.array([0.74, 0.56, 0.22], dtype=np.float32)
    dark = np.array([0.07, 0.06, 0.05], dtype=np.float32)
    rgb = np.broadcast_to(cream, (sz, sz, 3)).copy()
    hmap = np.full((sz, sz), 0.55, dtype=np.float32)
    metal = np.zeros((sz, sz), dtype=np.float32)
    rough = np.full((sz, sz), 0.30, dtype=np.float32)
    # Outer brass rim + center label
    rim = np.clip((rr - 0.88) * 30.0, 0.0, 1.0)
    rgb = rgb * (1.0 - rim[..., None]) + brass[None, None, :] * rim[..., None]
    metal = np.maximum(metal, rim * 0.88)
    # 10 finger holes with crisp brass rings and dark sockets
    for i in range(10):
        a = math.radians(32 + i * 28.5)
        hx, hy = 0.64 * math.cos(a), -0.64 * math.sin(a)
        d = np.sqrt((xx * 2.0 - hx) ** 2 + (yy * 2.0 - hy) ** 2)
        ring_m = np.clip(1.0 - np.abs(d - 0.105) / 0.018, 0.0, 1.0)
        hole = np.clip(1.0 - (d - 0.088) / 0.012, 0.0, 1.0)
        rgb = rgb * (1.0 - ring_m[..., None]) + brass[None, None, :] * ring_m[..., None]
        rgb = rgb * (1.0 - hole[..., None]) + dark[None, None, :] * hole[..., None]
        metal = np.maximum(metal, ring_m * 0.85)
        hmap = hmap - hole * 0.42 + ring_m * 0.15
        rough = np.where(hole > 0.5, 0.65, rough)
    # Center decorative medallion ring
    center_ring = np.clip(1.0 - np.abs(rr - 0.36) / 0.02, 0.0, 1.0)
    rgb = rgb * (1.0 - center_ring[..., None]) + brass[None, None, :] * center_ring[..., None]
    metal = np.maximum(metal, center_ring * 0.88)
    for k in range(3):
        ly = -0.08 + k * 0.08
        m = draw_segment_mask(yy * 2.0, xx * 2.0, -0.16 + k * 0.03, ly, 0.16 - k * 0.03, ly, 0.010)
        rgb = rgb * (1.0 - m[..., None]) + dark[None, None, :] * m[..., None]
    save_pbr("phone_dial", make_rgba(rgb, 1.0), height_to_normal(hmap, 3.2, False), make_mask(metal, rough))


def generate_record_disc() -> None:
    sz = 512
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32) / sz - 0.5
    rr = np.sqrt(xx * xx + yy * yy) * 2.0
    ang = np.arctan2(yy, xx)
    grooves = 0.5 + 0.5 * np.sin(rr * 110.0 * math.tau)
    aniso = 0.5 + 0.5 * np.cos(ang * 2.0 - 0.6)
    shellac = lerp_color((0.03, 0.03, 0.035), (0.09, 0.09, 0.105), grooves * 0.4 + aniso * 0.35)
    label_mask = rr < 0.34
    gold = np.array([0.82, 0.64, 0.25], dtype=np.float32)
    red_lbl = np.array([0.46, 0.08, 0.08], dtype=np.float32)
    rgb = np.where(label_mask[..., None], red_lbl[None, None, :], shellac)
    lbl_ring = (np.abs(rr - 0.31) < 0.014) | (np.abs(rr - 0.16) < 0.008)
    rgb = np.where(lbl_ring[..., None], gold[None, None, :], rgb)
    spindle = rr < 0.035
    rgb = np.where(spindle[..., None], np.array([0.02, 0.02, 0.02], dtype=np.float32), rgb)
    hmap = np.where(label_mask, 0.58, 0.45 + 0.15 * grooves)
    metal = np.where(lbl_ring, 0.85, 0.0).astype(np.float32)
    rough = np.where(label_mask, 0.72, 0.18 + 0.16 * (1.0 - grooves)).astype(np.float32)
    save_pbr("record_disc", make_rgba(rgb, 1.0), height_to_normal(hmap, 3.0, False), make_mask(metal, rough))


def generate_documents() -> None:
    sz = 512
    paper_n = tileable_fbm(sz, sz, 16, 16, 4, 257)
    y = np.linspace(0.0, 1.0, sz, dtype=np.float32)[:, None]
    x = np.linspace(0.0, 1.0, sz, dtype=np.float32)[None, :]
    ink = np.array([0.14, 0.10, 0.07], dtype=np.float32)

    # Book open spread (2 pages side by side with dark center gutter)
    parch = lerp_color((0.74, 0.65, 0.47), (0.86, 0.79, 0.62), paper_n)
    gutter = np.clip(np.abs(x - 0.5) / 0.06, 0.0, 1.0)
    rgb = parch * (0.58 + 0.42 * gutter)[..., None]
    for px0, px1 in ((0.08, 0.43), (0.57, 0.92)):
        for i in range(22):
            ly = 0.14 + i * 0.032
            if i == 11:
                continue
            start_x = px0 + (0.09 if (px0 < 0.2 and i < 4) else 0.0)
            end_x = px1 - (0.05 if i % 7 == 6 else 0.0)
            jitter = 0.002 * np.sin(x * 75.0 + i * 1.9)
            m = (np.abs(y - (ly + jitter)) < 0.0038) & (x >= start_x) & (x <= end_x)
            # Word gaps
            words = np.sin(x * 42.0 + i * 3.7) > -0.62
            rgb = np.where((m & words)[..., None], ink[None, None, :], rgb)
        # Drop cap box on left page
        if px0 < 0.2:
            cap = (x >= px0) & (x <= px0 + 0.075) & (y >= 0.125) & (y <= 0.235)
            rgb = np.where(cap[..., None], np.array([0.48, 0.12, 0.10], dtype=np.float32), rgb)
            cap_in = (x >= px0 + 0.012) & (x <= px0 + 0.063) & (y >= 0.137) & (y <= 0.223)
            rgb = np.where(cap_in[..., None], np.array([0.82, 0.68, 0.34], dtype=np.float32), rgb)
    save_pbr("book_open_page", make_rgba(rgb, 1.0), height_to_normal(paper_n * 0.35 + gutter * 0.4, 1.6, False),
             make_mask(0.0, np.full((sz, sz), 0.88, dtype=np.float32)))

    # Newspaper (vintage cream + masthead + 3 columns + rules)
    news = lerp_color((0.71, 0.66, 0.54), (0.83, 0.78, 0.66), paper_n)
    rule = ((np.abs(y - 0.14) < 0.005) | (np.abs(y - 0.155) < 0.0025) | (np.abs(y - 0.92) < 0.003)) & (x > 0.05) & (x < 0.95)
    news = np.where(rule[..., None], ink[None, None, :], news)
    # Bold masthead blocks
    mast = (y > 0.065) & (y < 0.118) & (x > 0.14) & (x < 0.86)
    gaps = (np.sin(x * 58.0) > -0.35) & (np.sin(y * 120.0) > -0.7)
    news = np.where((mast & gaps)[..., None], ink[None, None, :], news)
    for col in range(3):
        cx0 = 0.06 + col * 0.305
        cx1 = cx0 + 0.265
        if col > 0:
            news = np.where(((np.abs(x - (cx0 - 0.02)) < 0.002) & (y > 0.17) & (y < 0.91))[..., None], ink[None, None, :], news)
        for i in range(28):
            ly = 0.19 + i * 0.0245
            if col == 1 and 0.20 < ly < 0.42:
                # Etching illustration frame
                pic = (x > cx0) & (x < cx1) & (y > 0.20) & (y < 0.40)
                pic_tone = lerp_color((0.28, 0.25, 0.21), (0.68, 0.63, 0.53), paper_n)
                news = np.where(pic[..., None], pic_tone, news)
                continue
            m = (np.abs(y - ly) < 0.003) & (x >= cx0) & (x <= cx1) & (np.sin(x * 65.0 + i * 2.3) > -0.58)
            news = np.where(m[..., None], ink[None, None, :], news)
    save_pbr("newspaper", make_rgba(news, 1.0), height_to_normal(paper_n * 0.3, 1.1, False),
             make_mask(0.0, np.full((sz, sz), 0.90, dtype=np.float32)))

    # Letter with crimson wax seal
    let = lerp_color((0.80, 0.74, 0.60), (0.90, 0.85, 0.72), paper_n)
    bdr = ((np.abs(x - 0.07) < 0.003) | (np.abs(x - 0.93) < 0.003) | (np.abs(y - 0.05) < 0.003) | (np.abs(y - 0.95) < 0.003)) & (x >= 0.07) & (x <= 0.93) & (y >= 0.05) & (y <= 0.95)
    let = np.where(bdr[..., None], np.array([0.62, 0.50, 0.30], dtype=np.float32), let)
    for i in range(16):
        ly = 0.16 + i * 0.036
        if i in (1, 12):
            continue
        sx, ex = (0.14, 0.82) if i % 5 != 4 else (0.14, 0.56)
        wave = 0.004 * np.sin(x * 95.0 + i * 1.4)
        m = (np.abs(y - (ly + wave)) < 0.0035) & (x >= sx) & (x <= ex) & (np.sin(x * 38.0 + i * 4.1) > -0.68)
        let = np.where(m[..., None], np.array([0.16, 0.11, 0.08], dtype=np.float32), let)
    # Wax seal bottom right
    d = np.sqrt((x - 0.74) ** 2 + (y - 0.82) ** 2)
    seal = np.clip(1.0 - (d - 0.055) / 0.012, 0.0, 1.0)
    seal_ring = np.clip(1.0 - np.abs(d - 0.038) / 0.008, 0.0, 1.0)
    let = let * (1.0 - seal[..., None]) + np.array([0.52, 0.07, 0.07], dtype=np.float32) * seal[..., None]
    let = let * (1.0 - seal_ring[..., None] * 0.4)
    hmap = paper_n * 0.2 + seal * 0.65 - seal_ring * 0.15
    save_pbr("letter", make_rgba(let, 1.0), height_to_normal(hmap, 2.2, False),
             make_mask(0.0, np.clip(0.90 - seal * 0.48, 0.35, 0.92)))


def generate_laces() -> None:
    sz = 512
    # lace_doily (radial alpha cutout crochet doily)
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32) / sz - 0.5
    rr = np.sqrt(xx * xx + yy * yy) * 2.0
    ang = np.arctan2(yy, xx)
    scallop = 0.86 + 0.08 * np.abs(np.cos(ang * 12.0))
    inside = rr <= scallop
    # Concentric openwork pattern
    ring1 = np.abs(rr - 0.26) < 0.03
    ring2 = np.abs(rr - 0.52) < 0.035
    ring3 = np.abs(rr - 0.74) < 0.035
    outer_rim = (rr > scallop - 0.065) & inside
    spokes = np.abs(np.sin(ang * 12.0)) < (0.14 + 0.05 * (rr > 0.5))
    petals = np.abs(np.sin(ang * 24.0 + rr * 14.0)) < 0.20
    solid = (rr < 0.16) | ring1 | ring2 | ring3 | outer_rim | (spokes & (rr < scallop - 0.02)) | (petals & (rr > 0.28) & (rr < 0.74))
    alpha = np.where(inside & solid, 1.0, 0.0).astype(np.float32)
    weave = tileable_fbm(sz, sz, 96, 96, 2, 271)
    rgb = lerp_color((0.82, 0.78, 0.68), (0.94, 0.91, 0.84), weave)
    save_rgba(OUT_TEX / "lace_doily_base.png", make_rgba(rgb, alpha), "sRGB")
    save_rgba(OUT_TEX / "lace_doily_normal.png", height_to_normal(alpha * 0.5 + weave * 0.2, 2.0, False), "Non-Color")
    print("TEX lace_doily (512x512)", flush=True)

    # sheer_lace (seamless window sheer curtain fabric with delicate translucent floral weave)
    y = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)[:, None]
    x = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)[None, :]
    mesh_w = (np.sin(x * 80.0 * math.tau) > 0.55) | (np.sin(y * 80.0 * math.tau) > 0.55)
    u = (x * 8.0) % 1.0 - 0.5
    v = (y * 8.0) % 1.0 - 0.5
    d = np.sqrt(u * u + v * v)
    diamond = np.abs(np.abs(u) + np.abs(v) - 0.36) < 0.032
    flower = (d < 0.12) & (np.cos(np.arctan2(v, u) * 6.0) > -0.2)
    alpha = np.where(diamond | flower, 0.72, np.where(mesh_w, 0.36, 0.18)).astype(np.float32)
    rgb = lerp_color((0.88, 0.86, 0.80), (0.95, 0.93, 0.89), alpha)
    save_rgba(OUT_TEX / "sheer_lace_base.png", make_rgba(rgb, alpha), "sRGB")
    save_rgba(OUT_TEX / "sheer_lace_normal.png", height_to_normal(alpha, 1.8, True), "Non-Color")
    print("TEX sheer_lace (512x512)", flush=True)


def generate_botanicals() -> None:
    sz = 512
    # u runs base->tip (0..1), v runs side->side (0..1, center=0.5)
    v = np.linspace(0.0, 1.0, sz, dtype=np.float32)[:, None]
    u = np.linspace(0.0, 1.0, sz, dtype=np.float32)[None, :]
    mid_dist = np.abs(v - 0.5)
    midrib = np.clip(1.0 - mid_dist / (0.022 * (1.0 - 0.65 * u) + 0.004), 0.0, 1.0)
    vein_phase = (u * 10.0 - mid_dist * 3.8) % 1.0
    side_vein = np.clip(1.0 - np.abs(vein_phase - 0.5) / 0.065, 0.0, 1.0) * np.clip(1.0 - mid_dist * 1.4, 0.0, 1.0)
    veins = np.maximum(midrib, side_vein * 0.75)
    noise = tileable_fbm(sz, sz, 24, 24, 3, 281)

    # Ficus broadleaf
    rgb = lerp_color((0.055, 0.16, 0.045), (0.12, 0.28, 0.075), noise * 0.65 + (1.0 - mid_dist * 2.0) * 0.25)
    rgb = rgb * (1.0 - veins[..., None] * 0.55) + np.array([0.24, 0.42, 0.13], dtype=np.float32) * (veins[..., None] * 0.55)
    save_pbr("leaf_ficus", make_rgba(rgb, 1.0), height_to_normal(midrib * 0.6 + side_vein * 0.28 + noise * 0.12, 2.8, False),
             make_mask(0.0, np.clip(0.36 + veins * 0.14, 0.28, 0.56)))

    # Croton variegated (deep burgundy, forest green, warm golden veins)
    patch = np.clip((noise - 0.42) * 3.2, 0.0, 1.0)
    c_base = lerp_color((0.18, 0.04, 0.025), (0.07, 0.15, 0.04), patch)
    c_rgb = c_base * (1.0 - veins[..., None] * 0.85) + np.array([0.78, 0.44, 0.08], dtype=np.float32) * (veins[..., None] * 0.85)
    save_pbr("leaf_croton", make_rgba(c_rgb, 1.0), height_to_normal(midrib * 0.55 + side_vein * 0.25 + noise * 0.15, 2.5, False),
             make_mask(0.0, np.clip(0.38 + veins * 0.12, 0.28, 0.56)))

    # Palm jade
    p_rgb = lerp_color((0.06, 0.19, 0.06), (0.16, 0.31, 0.09), noise * 0.5 + (1.0 - u) * 0.35)
    p_rgb = p_rgb * (1.0 - midrib[..., None] * 0.6) + np.array([0.28, 0.44, 0.15], dtype=np.float32) * (midrib[..., None] * 0.6)
    save_pbr("leaf_palm", make_rgba(p_rgb, 1.0), height_to_normal(midrib * 0.55 + noise * 0.12, 2.0, False),
             make_mask(0.0, np.clip(0.42 + midrib * 0.10, 0.32, 0.58)))

    # Rose petal (deep crimson center to soft velvet rose rim)
    r_rgb = lerp_color((0.28, 0.02, 0.04), (0.64, 0.08, 0.11), np.clip(u * 0.85 + noise * 0.22, 0.0, 1.0))
    r_vein = 0.5 + 0.5 * np.sin((v - 0.5) * 42.0 * math.pi)
    save_pbr("rose_petal", make_rgba(r_rgb, 1.0), height_to_normal(r_vein * 0.2 + noise * 0.15, 1.2, False),
             make_mask(0.0, np.full((sz, sz), 0.62, dtype=np.float32)))


def generate_frame_gilt() -> None:
    sz = 512
    # V goes across moulding profile (outer dark wood -> gold fillet -> bead row -> inner dark wood -> gold lip)
    v = np.linspace(0.0, 1.0, sz, dtype=np.float32)[:, None]
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)[None, :]
    wood = tileable_fbm(sz, sz, 16, 4, 3, 293)
    rgb = lerp_color((0.09, 0.05, 0.028), (0.18, 0.10, 0.055), wood)
    gold = np.array([0.82, 0.64, 0.25], dtype=np.float32)
    outer_g = (v > 0.12) & (v < 0.22)
    inner_g = (v > 0.78) & (v < 0.90)
    # Gilt bead pattern along v=0.50
    bu = ((u * 24.0) % 1.0) - 0.5
    bv = (v - 0.50) * 10.0
    bead = np.clip(1.0 - np.sqrt(bu * bu + bv * bv) / 0.36, 0.0, 1.0)
    gmask = np.maximum(np.maximum(outer_g.astype(np.float32), inner_g.astype(np.float32)), np.clip(bead * 1.4, 0.0, 1.0))
    rgb = rgb * (1.0 - gmask[..., None]) + gold[None, None, :] * gmask[..., None]
    hmap = 0.45 + 0.1 * wood + gmask * 0.3 + bead * 0.25
    metal = gmask * 0.88
    rough = 0.42 * (1.0 - gmask) + 0.28 * gmask
    save_pbr("picture_frame_gilt", make_rgba(rgb, 1.0), height_to_normal(hmap, 3.0, True), make_mask(metal, rough))


def make_contact_sheet() -> None:
    REVIEW_DIR.mkdir(parents=True, exist_ok=True)
    names = [
        "wallpaper_damask_base", "rug_large_base", "rug_runner_base", "globe_map_base",
        "stained_glass_base", "brocade_cushion_base", "floor_oak_base", "walnut_base",
        "dark_wood_base", "leather_base", "red_velvet_base", "curtain_blue_base",
        "books_atlas_base", "chess_board_base", "clock_face_base", "phone_dial_base",
        "record_disc_base", "book_open_page_base", "newspaper_base", "letter_base",
        "lace_doily_base", "leaf_ficus_base", "leaf_croton_base", "picture_frame_gilt_base",
    ]
    cell = 256
    cols, rows = 6, 4
    sheet = np.full((rows * cell, cols * cell, 4), 0.15, dtype=np.float32)
    sheet[..., 3] = 1.0
    for i, nm in enumerate(names):
        p = OUT_TEX / f"{nm}.png"
        if not p.exists():
            continue
        arr = load_rgba(p, (cell - 8, cell - 8))
        r, c = i // cols, i % cols
        y0, x0 = r * cell + 4, c * cell + 4
        # Composite alpha over dark checker so lace is clearly visible
        a = arr[..., 3:4]
        bg = np.full_like(arr[..., :3], 0.18)
        sheet[y0:y0 + cell - 8, x0:x0 + cell - 8, :3] = arr[..., :3] * a + bg * (1.0 - a)
    save_rgba(REVIEW_DIR / "textures_sheet.png", sheet, "sRGB")
    print(f"SHEET {REVIEW_DIR / 'textures_sheet.png'}", flush=True)


def main() -> None:
    OUT_TEX.mkdir(parents=True, exist_ok=True)
    process_hero_textures()
    generate_wood("floor_oak", 1024, (0.31, 0.21, 0.12), (0.58, 0.44, 0.28), 0.48, 31, planks=True)
    generate_wood("walnut", 1024, (0.11, 0.055, 0.028), (0.27, 0.145, 0.078), 0.34, 43, planks=False)
    generate_wood("dark_wood", 1024, (0.06, 0.036, 0.022), (0.15, 0.095, 0.058), 0.38, 59, planks=False)
    generate_leather("leather", (0.16, 0.075, 0.048), 0.42, 67)
    generate_leather("back_leather", (0.12, 0.058, 0.038), 0.54, 71)
    generate_fabric("red_velvet", (0.24, 0.028, 0.042), (0.48, 0.075, 0.095), 0.78, 96, 79)
    generate_fabric("curtain_blue", (0.08, 0.12, 0.17), (0.21, 0.27, 0.34), 0.80, 64, 83, damask=True)
    generate_fabric("shade_linen", (0.74, 0.67, 0.53), (0.91, 0.86, 0.74), 0.82, 96, 89, pleated=True)
    generate_metal("brass", (0.54, 0.38, 0.15), (0.86, 0.67, 0.30), 0.88, 0.30, 97)
    generate_metal("aged_bronze", (0.18, 0.13, 0.07), (0.42, 0.31, 0.16), 0.82, 0.42, 107)
    generate_mineral_and_soil()
    generate_books_atlas()
    generate_chess_board()
    generate_clock_face()
    generate_phone_dial()
    generate_record_disc()
    generate_documents()
    generate_laces()
    generate_botanicals()
    generate_frame_gilt()
    make_contact_sheet()
    print("ALL TEXTURES GENERATED", flush=True)


if __name__ == "__main__":
    main()
