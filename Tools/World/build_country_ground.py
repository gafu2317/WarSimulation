"""Paint the town ground weights (kitchen-garden soil, stone, packed earth) from the town plan.

The town's ground is earth, packed hard where people walk: along streets and paths, across squares and courts,
around wells, benches and stalls. The packed ground fades into loose earth over 1-3 m and follows no rectangle.
No grass grows in the town; every painted or modelled grass was rejected.
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt, gaussian_filter

from build_country_redesign import rectangle, route_boxes

PIXEL = .25                       # m
ORIGIN, SIZE = (-112, -112), (224, 280)


def noise(shape, cell, seed):
    rng = np.random.default_rng(seed)
    small = rng.random((shape[0] // cell + 2, shape[1] // cell + 2)).astype(np.float32)
    image = Image.fromarray(small).resize((shape[1] + cell * 2, shape[0] + cell * 2), Image.BICUBIC)
    return np.asarray(image)[:shape[0], :shape[1]]


class Canvas:
    def __init__(self):
        self.h, self.w = int(SIZE[1] / PIXEL), int(SIZE[0] / PIXEL)

    def mask(self):
        return np.zeros((self.h, self.w), bool)

    def fill(self, target, box, value=True):
        x0, x1 = [int(round((v - ORIGIN[0]) / PIXEL)) for v in (box.left, box.right)]
        z0, z1 = [int(round((v - ORIGIN[1]) / PIXEL)) for v in (box.south, box.north)]
        target[max(z0, 0):max(z1, 0), max(x0, 0):max(x1, 0)] = value

    def dot(self, target, x, z):
        i, j = int((z - ORIGIN[1]) / PIXEL), int((x - ORIGIN[0]) / PIXEL)
        if 0 <= i < self.h and 0 <= j < self.w: target[i, j] = True

    def distance(self, mask):
        """Metres from every pixel to the nearest set pixel."""
        return distance_transform_edt(~mask) * PIXEL if mask.any() else np.full(mask.shape, 1e3, np.float32)


def walked_areas(plan, canvas):
    walked = canvas.mask()
    for route in plan['roads'] + plan['accessPaths'] + plan['amenityPaths'] + plan.get('yardPaths', []):
        for box in route_boxes(route):
            canvas.fill(walked, box)
    return walked


def trodden(plan, canvas):
    """How hard squares, courts, wells, benches and stalls are trodden (0-1). Feet cross the middle of a square and
    stand around a well, so the wear fades out irregularly instead of following their rectangles."""
    shape = (canvas.h, canvas.w)
    wear = np.zeros(shape, np.float32)
    for square in plan['squares']:
        area = canvas.mask()
        canvas.fill(area, rectangle(square))
        reach = min(square['width'], square['depth']) / 4
        wear = np.maximum(wear, gaussian_filter(area.astype(np.float32), reach / PIXEL) * 1.6)
    spots = canvas.mask()
    for p in plan['props']:
        if p['name'] in ('Well', 'Bench') or p['name'].endswith('_Stall'):
            canvas.dot(spots, p['x'], p['z'])
    wear = np.maximum(wear, np.exp(-canvas.distance(spots) / 1.2))
    return np.clip(wear * (.55 + .9 * noise(shape, 10, 43)), 0, 1)


def paint(plan):
    canvas = Canvas()
    walked, beds, stone = walked_areas(plan, canvas), canvas.mask(), canvas.mask()
    for g in plan['gardens']:
        canvas.fill(beds, rectangle(g))
    for path in plan['accessPaths']:
        if path['paved']:
            for box in route_boxes(path): canvas.fill(stone, box)
    for route in plan['amenityPaths'] + plan['frontages'] + plan['roads']:
        for box in route_boxes(route): canvas.fill(stone, box)
    shape = (canvas.h, canvas.w)
    # Trails are packed hardest along their middle; the shoulders fade out over 1-3 m, stretched by a 3 m noise so
    # they are wider where people cut corners. Squares, courts and wells pack from the middle out.
    trail = gaussian_filter(walked.astype(np.float32), .4 / PIXEL) * (.75 + .6 * noise(shape, 6, 47))
    packed = np.maximum.reduce([
        np.clip(trail * 1.4, 0, 1),
        np.exp(-canvas.distance(walked) / (.6 + 1.2 * noise(shape, 12, 41))) * .7,
        trodden(plan, canvas),
    ])

    def soft(mask, sigma):
        return gaussian_filter(mask.astype(np.float32), sigma / PIXEL)

    stone, field = soft(stone, .15), soft(beds, .3)
    rest = 1 - stone
    field = field * rest
    packed = gaussian_filter(packed, .5 / PIXEL) * (rest - field)
    rgba = np.stack([np.zeros_like(stone), field, stone, packed], -1)
    return Image.fromarray(np.round(np.flipud(np.clip(rgba, 0, 1)) * 255).astype(np.uint8), 'RGBA')


if __name__ == '__main__':
    plan, output = map(Path, sys.argv[1:3])
    output.parent.mkdir(parents=True, exist_ok=True)
    paint(json.loads(plan.read_text())).save(output, optimize=True)
    print(f'Wrote {output} ({int(SIZE[0] / PIXEL)}x{int(SIZE[1] / PIXEL)}, {PIXEL} m per pixel)')
