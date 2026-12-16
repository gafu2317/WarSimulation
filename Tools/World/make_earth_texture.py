"""Paint a seamless trodden-earth texture (colour with height in alpha, and normal) in the painted CityV2 style.

Clods with flat painted facets, fine grain, scattered pebbles with a lit top and a dark rim, and a few shallow cracks.
Everything is built on the torus (FFT noise, periodic Voronoi, wrapped stamps), so the tile repeats without a seam.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
from scipy.spatial import cKDTree

SIZE = 1024                    # pixels; the shader repeats the tile every 2.5 m (about 2.4 mm per pixel)
rng = np.random.default_rng(7)


def fft_noise(scale_px, power=2.0):
    """Periodic noise whose features are about scale_px wide, normalised to 0-1."""
    f = np.fft.fftfreq(SIZE)
    k = np.hypot(*np.meshgrid(f, f)) * scale_px
    spectrum = np.exp(-k ** power) * (k > 0)
    n = np.real(np.fft.ifft2(np.fft.fft2(rng.standard_normal((SIZE, SIZE))) * spectrum))
    return (n - n.min()) / (n.max() - n.min())


def voronoi(count, warp):
    """Periodic Voronoi on warped coordinates: nearest-cell index and the distance to the cell border (pixels)."""
    points = rng.random((count, 2)) * SIZE
    tree = cKDTree(points, boxsize=SIZE)
    yy, xx = np.mgrid[0:SIZE, 0:SIZE] + .5
    yy = yy + (fft_noise(40) - .5) * warp + (fft_noise(12) - .5) * warp * .35
    xx = xx + (fft_noise(40) - .5) * warp + (fft_noise(12) - .5) * warp * .35
    d, i = tree.query(np.stack([yy.ravel() % SIZE, xx.ravel() % SIZE], -1), k=2)
    return i[:, 0].reshape(SIZE, SIZE), ((d[:, 1] - d[:, 0]) / 2).reshape(SIZE, SIZE)


def wrap_blur(a, sigma):
    return gaussian_filter(a, sigma, mode='wrap')


# Broad tone (0.3-1 m): ochre where the earth is dry, grey-brown where it is packed.
broad = fft_noise(160) * .6 + fft_noise(60) * .4
ochre, grey = np.array([168, 124, 72]), np.array([116, 99, 80])
colour = grey + (ochre - grey) * broad[..., None]

# Clods: 6-12 cm painted facets, each a little lighter or darker, with a soft shadow along the cracks between them.
cell, edge = voronoi(500, 60)
facet = rng.normal(0, 1, 700)[cell]
colour *= (1 + .06 * facet)[..., None]
seam = np.exp(-edge / 1.8) * (fft_noise(50) > .35)
colour *= (1 - .14 * seam)[..., None]
height = .35 * broad + .12 * facet / 3 - .25 * seam

# Shallow cracks: the borders of a few larger plates, only where a slow noise allows.
plate, plate_edge = voronoi(30, 140)
crack = np.exp(-plate_edge / 1.2) * np.clip((fft_noise(90) - .6) * 6, 0, 1)
colour *= (1 - .38 * crack)[..., None]
height -= .5 * crack

# Fine grain: light sand and dark crumbs, one to three pixels.
grain = wrap_blur(rng.standard_normal((SIZE, SIZE)), .8)
grain /= grain.std()
colour *= (1 + .05 * grain)[..., None]
height += .05 * grain

# Crumbs and blotches (5-15 cm): darker damp crumbs and pale dust.
blot = fft_noise(22)
colour *= (1 + .24 * (np.clip((blot - .62) * 5, 0, 1) - np.clip((.38 - blot) * 5, 0, 1)))[..., None]

# Pebbles: grey and tan stones 1-5 cm across, half sunk in the earth, lit from the top with a dark rim.
yy, xx = np.mgrid[0:SIZE, 0:SIZE]
for _ in range(260):
    cx, cy = rng.random(2) * SIZE
    r = rng.uniform(3, 9) * (2 if rng.random() < .08 else 1)
    stretch, angle = rng.uniform(.6, 1), rng.uniform(0, np.pi)
    dx = (xx - cx + SIZE / 2) % SIZE - SIZE / 2
    dy = (yy - cy + SIZE / 2) % SIZE - SIZE / 2
    u = (dx * np.cos(angle) + dy * np.sin(angle)) / r
    v = (-dx * np.sin(angle) + dy * np.cos(angle)) / (r * stretch)
    q = (u * u + v * v) * (1 + .35 * np.sin(np.arctan2(v, u) * 3 + angle * 5) * np.sin(np.arctan2(v, u) * 2 + cx))
    inside = q < 1
    if not inside.any(): continue
    tone = np.array([rng.uniform(.8, 1.05)] * 3) * (np.array([140, 128, 112]) if rng.random() < .6 else np.array([168, 140, 102]))
    light = np.clip(1.08 - .3 * (dy[inside] / (r * stretch) + .35), .78, 1.15)   # top of the image faces the light
    colour[inside] = tone * light[:, None] * (1 - .35 * np.clip(q[inside] - .7, 0, .3) / .3)[:, None]
    height[inside] = np.maximum(height[inside], .45 + .3 * np.sqrt(1 - q[inside]))
    rim = (q >= 1) & (q < 1.5)
    colour[rim] *= .86

colour = np.clip(wrap_blur(colour, (.5, .5, 0)), 0, 255)
height = wrap_blur(height, .7)
height = (height - height.min()) / (height.max() - height.min())

# Normal (OpenGL, +Y up) from the wrapped height gradient.
gy, gx = np.gradient(np.pad(height, 1, mode='wrap'))
gx, gy = gx[1:-1, 1:-1] * 24, gy[1:-1, 1:-1] * 24
n = np.stack([-gx, gy, np.ones_like(gx)], -1)
n /= np.linalg.norm(n, axis=-1, keepdims=True)

if __name__ == '__main__':
    out = Path(sys.argv[1])
    rgba = np.dstack([colour, height * 255]).round().astype(np.uint8)
    Image.fromarray(rgba, 'RGBA').save(out / 'TownEarth_BaseColor.png', optimize=True)
    Image.fromarray(((n * .5 + .5) * 255).round().astype(np.uint8), 'RGB').save(out / 'TownEarth_Normal.png', optimize=True)
    lum = colour @ np.array([.2126, .7152, .0722])
    print(f'Wrote TownEarth ({SIZE} px), brightness {lum.mean():.0f} +- {lum.std():.1f}')
