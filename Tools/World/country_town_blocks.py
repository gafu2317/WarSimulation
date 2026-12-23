"""城壁都市の街区・敷地と植栽位置。"""
import json
import math
import random
from pathlib import Path

rng = random.Random(11)

wall = [(-92, -112), (92, -112), (112, -92), (112, 148), (92, 168), (-92, 168), (-112, 148), (-112, -92)]
gates = {"南門": (0, -112), "東門": (112, -34)}
RIVER = (3, 13)          # 川の南岸・北岸（z）
LANE = 108.5             # 城壁の内側の小道（中心線）。壁際に寄せ、素土の帯を残さない
WALL_CLEAR = 10           # 施設と家は城壁から10m以上離す
MODELS = json.loads((Path(__file__).resolve().parent / "town_model_footprints.json").read_text())

# 道（中心線、幅）。東西と南北の直線だけで組み、T字で突き当てる
streets = [
    ((0, -112), (0, 100), 10, "街道"),
    ((LANE, -34), (112, -34), 8, None),
    ((-LANE, -34), (LANE, -34), 8, "東西の市場通り"),
    ((-LANE, -77), (LANE, -77), 5, None),
    ((-LANE, -4), (LANE, -4), 5, "南岸の道"),
    ((-LANE, 20), (LANE, 20), 5, "北岸の道"),
    ((-LANE, 60), (LANE, 60), 7, "学びの道"),
    ((-LANE, 100), (LANE, 100), 6, "城下の通り"),
    ((-56, -LANE), (-56, -4), 6, None),
    ((44, -LANE), (44, -34), 4, None),
    ((52, -34), (52, -4), 4, None),
    ((-64, 20), (-64, 164.5), 6, None),
    ((64, 20), (64, 164.5), 6, None),
    ((34, 20), (34, 60), 4, None),
    ((-30, 60), (-30, 100), 4, None),
]
# 城壁沿いの小道（幅2.4m）。斜めの壁の手前で通りに突き当てて終え、四隅には回さない
lanes = [((side * LANE, a), (side * LANE, b)) for side in (-1, 1) for a, b in ((-4, -77), (20, 100))]
lanes += [((-56, -LANE), (44, -LANE)), ((-64, 164.5), (64, 164.5))]
# 小道を通さない四隅の壁際。家や庭を割り付けず、草木だけを最後に植える
corner_path = [((LANE, -77), (LANE, -83.5)), ((LANE, -83.5), (100, -83.5)), ((100, -83.5), (100, -100)),
               ((100, -100), (83.5, -100)), ((83.5, -100), (83.5, -LANE)), ((83.5, -LANE), (44, -LANE)),
               ((LANE, 100), (LANE, 140)), ((LANE, 140), (100, 140)), ((100, 140), (100, 156)),
               ((100, 156), (84, 156)), ((84, 156), (84, 164.5)), ((84, 164.5), (64, 164.5))]
verges = [((side * a[0], a[1]), (side * b[0], b[1])) for side in (-1, 1) for a, b in corner_path]
def seg_rect(a, b, w): return (min(a[0], b[0]) - w / 2, max(a[0], b[0]) + w / 2, min(a[1], b[1]) - w / 2, max(a[1], b[1]) + w / 2)
street_rects = [seg_rect(a, b, w) for a, b, w, _ in streets] + [seg_rect(a, b, 2.4) for a, b in lanes + verges]

# 街区（道の中心線で囲む範囲）
blocks = [
    (-104, -56, -104, -77), (-56, 0, -104, -77), (0, 44, -104, -77), (44, 104, -104, -77),
    (-104, -56, -77, -34), (-56, 0, -77, -34), (0, 44, -77, -34), (44, 104, -77, -34),
    (-104, -56, -34, -4), (-56, 0, -34, -4), (0, 52, -34, -4), (52, 104, -34, -4),
    (-104, -64, 20, 60), (-64, 0, 20, 60), (0, 34, 20, 60), (34, 64, 20, 60), (64, 104, 20, 60),
    (-104, -64, 60, 100), (-64, -30, 60, 100), (-30, 0, 60, 100), (0, 64, 60, 100), (64, 104, 60, 100),
    (-104, -64, 100, 160), (-64, 64, 100, 160), (64, 104, 100, 160),
]
squares = [
    ("市場", (-16, 16, -50, -20)),
    ("教会前", (-44, -16, 22.5, 25.6)),      # 南向きの入口と北岸の道の間
    ("城の前庭", (-7, 7, 103, 111)),
    ("門前", (-12, 12, -112, -100)),
]
forecourt = [(-22, -7, 103.5, 110.4), (7, 22, 103.5, 110.4)]   # 城の前庭の両脇の花壇
# 施設（名前, 中心x, 中心z, 幅, 奥行, 地区）。カメラは南から見下ろすため、どの施設も入口を南の通り・広場へ向ける
facilities = [
    ("王城", 0, 134, 52.8, 46.8, "royal"),
    ("天文台", -45, 114.0, 18.0, 20.0, "learn"),
    ("図書館", 45, 114.0, 20.0, 20.0, "learn"),
    ("美術館", 84, 115.0, 22.0, 22.0, "learn"),
    ("魔法学校", 84, 77.5, 26.0, 26.0, "learn"),
    ("精霊使役学校", -84, 117.0, 26.0, 26.0, "spirit"),
    ("噴水広場", 20, 75.5, 22.0, 22.0, "plaza"),
    ("教会", -30, 38.5, 20.0, 24.0, "faith"),
    ("診療所", -84, 34.0, 16.0, 18.0, "faith"),
    ("酒場", -26.0, -19.0, 18.0, 20.0, "trade"),
    ("金融屋", 27.5, -20.0, 20.0, 18.0, "trade"),
    ("カジノ", 80, -19.0, 20.0, 20.0, "trade"),
    ("鍛冶場", 85, -65.5, 18.0, 16.0, "craft"),
    ("闘技場", -79.0, -61.5, 24.0, 24.0, "arms"),
    ("戦士学校", -38.0, -60.5, 26.0, 26.0, "arms"),
    ("衛兵所", -17.0, -90.0, 18.0, 18.0, "arms"),
]
ZONE = {"royal": (62, 92, 128), "learn": (70, 84, 140), "spirit": (66, 112, 80), "faith": (64, 118, 118),
        "trade": (160, 108, 52), "craft": (88, 84, 82), "arms": (140, 70, 64), "plaza": (150, 140, 120)}

def width_at(x=None, z=None):
    for (a, b, w, _) in streets:
        if x is not None and a[0] == b[0] == x: return w
        if z is not None and a[1] == b[1] == z: return w
    return 4  # 城壁沿いの小道

def seg_dist(p, a, b):
    dx, dz = b[0] - a[0], b[1] - a[1]
    t = max(0, min(1, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dz) / (dx * dx + dz * dz)))
    return math.hypot(p[0] - a[0] - t * dx, p[1] - a[1] - t * dz)
def inside(p, poly):
    c = False
    for i in range(len(poly)):
        (x1, z1), (x2, z2) = poly[i], poly[i - 1]
        if (z1 > p[1]) != (z2 > p[1]) and p[0] < (x2 - x1) * (p[1] - z1) / (z2 - z1) + x1: c = not c
    return c
def wall_dist(p): return min(seg_dist(p, wall[i], wall[i - 1]) for i in range(len(wall)))
def corners(r): x0, x1, z0, z1 = r; return [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]
def hit(a, b, m=0): return a[0] < b[1] + m and b[0] < a[1] + m and a[2] < b[3] + m and b[2] < a[3] + m

fac_rects = [(x - w / 2, x + w / 2, z - d / 2, z + d / 2) for _, x, z, w, d, _ in facilities]
for r in fac_rects:   # 施設が城壁・道にかからないことを確かめる
    assert all(inside(p, wall) and wall_dist(p) >= WALL_CLEAR for p in corners(r)), r
    for a, b, w, _ in streets:
        assert all(seg_dist(p, a, b) >= w / 2 - 1e-6 for p in corners(r) + [((r[0] + r[1]) / 2, r[2]), ((r[0] + r[1]) / 2, r[3]), (r[0], (r[2] + r[3]) / 2), (r[1], (r[2] + r[3]) / 2)]), (r, a, b)
avoid = [(r[0] - 1.5, r[1] + 1.5, r[2] - 1.5, r[3] + 1.5) for r in fac_rects] + [s for _, s in squares]

market = (0, -34)
def value(x, z):
    return max(0, 1 - math.hypot(x - market[0], z - market[1]) / 140) * 0.7 + max(0, 1 - abs(x) / 60) * 0.3

def ok_house(r):
    if any(hit(r, a) for a in avoid + houses_r + street_rects): return False
    return all(inside(p, wall) and wall_dist(p) >= WALL_CLEAR + .5 for p in corners(r))

def house_type(v):
    """市場に近いほど商家、外れほど工房付きの家が混じる。縮小は0.9倍まで。"""
    weights = ((.5, .5, 0) if v > .55 else (.6, .2, .2) if v > .3 else (.55, .1, .35))
    name = rng.choices(("Fantasy_House", "MerchantHouse", "WorkshopHouse"), weights)[0]
    return name, rng.uniform(.92, 1.04)

houses_r, house_v, house_side, house_model, inner = [], [], [], [], []
for bx0, bx1, bz0, bz1 in blocks:
    edges = {"W": bx0 + width_at(x=bx0) / 2, "E": bx1 - width_at(x=bx1) / 2,
             "S": bz0 + width_at(z=bz0) / 2, "N": bz1 - width_at(z=bz1) / 2}
    x0, x1, z0, z1 = edges["W"], edges["E"], edges["S"], edges["N"]
    inner.append((x0, x1, z0, z1))
    corner = 11.5
    wallside = {"W": bx0 <= -104, "E": bx1 >= 104, "S": bz0 <= -104, "N": bz1 >= 160}
    for side in ("S", "N", "W", "E"):   # 城壁側は家の背が向く裏庭にする
        if wallside[side]: continue
        horiz = side in ("S", "N")
        a, b = (x0, x1) if horiz else (z0 + corner, z1 - corner)
        t = a
        while t < b - 4:
            v = value(*((t, (z0 + z1) / 2) if horiz else ((x0 + x1) / 2, t)))
            if v < 0.2 and rng.random() < 0.15:
                t += rng.uniform(7, 11); continue      # 外れは空き地が混じる
            for name, scale in (house_type(v), ("Fantasy_House", .92)):
                f, depth = MODELS[name][0] * scale + .15, MODELS[name][1] * scale + .2
                if horiz: r = (t, t + f, z0, z0 + depth) if side == "S" else (t, t + f, z1 - depth, z1)
                else: r = (x0, x0 + depth, t, t + f) if side == "W" else (x1 - depth, x1, t, t + f)
                if t + f <= b and ok_house(r):
                    houses_r.append(r); house_v.append(v); house_side.append((side, len(inner) - 1))
                    house_model.append((name, scale)); t += f
                    break
            else:
                t += 0.5

# 一軒だけ離れて建つ家は並びにならないので外す
keep = [i for i, r in enumerate(houses_r) if sum(hit(r, o, 0.3) for o in houses_r) >= 2]
houses_r = [houses_r[i] for i in keep]; house_v = [house_v[i] for i in keep]
house_side = [house_side[i] for i in keep]; house_model = [house_model[i] for i in keep]

# ------------- 空き地の使い道
def in_rect(p, r, m=0): return r[0] - m <= p[0] <= r[1] + m and r[2] - m <= p[1] <= r[3] + m
def in_street(p, m=0.4): return any(in_rect(p, r, m) for r in street_rects)
fac_pad = [(r[0] - 1, r[1] + 1, r[2] - 1, r[3] + 1) for r in fac_rects]
taken = lambda r: any(hit(r, o) for o in houses_r + fac_pad + [q for _, q in squares] + yards + plazas)

# 施設の入口の向かい（道を挟んだ南）の家は、カメラから入口と前の道を隠さないよう、敷地の奥へ下げて前庭を取る
def faces_facility(r):
    return any(r[1] > x - w / 2 - 2 and r[0] < x + w / 2 + 2 and z - d / 2 - 22 < r[3] <= z - d / 2 + .5
               for _, x, z, w, d, _ in facilities)
front_yard = {}
for i, (r, (side, bi)) in enumerate(zip(houses_r, house_side)):
    if side != "N" or not faces_facility(r): continue
    for yd in (7, 5, 3.5):
        moved = (r[0], r[1], r[2] - yd, r[3] - yd)
        others = houses_r[:i] + houses_r[i + 1:]
        if not any(hit(moved, o) for o in others + avoid + street_rects) and all(wall_dist(p) >= WALL_CLEAR + .5 for p in corners(moved)):
            houses_r[i] = moved; front_yard[i] = (r[0], r[1], moved[3], r[3]); break

# 裏庭：家の背から街区の中ほどへ。持ち主ごとに柵で分け、道には掛けない
yards, yard_side, plazas, well_spots, trees, benches, stalls, decks = [], [], [], [], [], [], [], []
yard_house, yard_front = [], []
for i, (r, (side, bi)) in enumerate(zip(houses_r, house_side)):
    if i in front_yard:     # 前庭は家の南にある裏庭と同じ向き（家が近い側・道が遠い側）で扱う
        yards.append(front_yard[i]); yard_side.append("S"); yard_house.append(i); yard_front.append(True); continue
    for yd in (7, 5, 3):
        y = {"S": (r[0], r[1], r[3], r[3] + yd), "N": (r[0], r[1], r[2] - yd, r[2]),
             "W": (r[1], r[1] + yd, r[2], r[3]), "E": (r[0] - yd, r[0], r[2], r[3])}[side]
        if not any(hit(y, o) for o in houses_r + fac_pad + yards + street_rects + list(front_yard.values())):
            yards.append(y); yard_side.append(side); yard_house.append(i); yard_front.append(False); break

# 街区の角が空いていれば、井戸とベンチと木のある小広場にする
for bi, (x0, x1, z0, z1) in enumerate(inner):
    for cx, cz, sx, sz in ((x0, z0, 1, 1), (x1, z0, -1, 1), (x0, z1, 1, -1), (x1, z1, -1, -1)):
        q = (min(cx, cx + 10 * sx), max(cx, cx + 10 * sx), min(cz, cz + 10 * sz), max(cz, cz + 10 * sz))
        c = ((q[0] + q[1]) / 2, (q[2] + q[3]) / 2)
        if wall_dist(c) > 22 and not taken(q):
            plazas.append(q); trees.append((c[0] + 2.4 * sx, c[1] + 2.4 * sz))
            benches.append((c[0] - 1.6 * sx, c[1] + 2.6 * sz, True)); well_spots.append(((c[0] - 1.8 * sx, c[1] - 1.8 * sz), None))
# 家の多い街区には中庭に共同井戸
for bi, (x0, x1, z0, z1) in enumerate(inner):
    n = sum(1 for _, b in house_side if b == bi)
    c = ((x0 + x1) / 2, (z0 + z1) / 2)
    if n < 6 or any(math.hypot(c[0] - w[0], c[1] - w[1]) < 14 for w, _ in well_spots): continue
    for dx, dz in sorted(((dx, dz) for dx in range(-8, 9, 2) for dz in range(-8, 9, 2)), key=lambda d: math.hypot(*d)):
        p = (c[0] + dx, c[1] + dz); spot = (p[0] - 3, p[0] + 3, p[1] - 3, p[1] + 3)
        if not any(hit(spot, o) for o in houses_r + fac_pad + street_rects):
            well_spots.append((p, spot)); break
# 井戸は地区の共同の水場で、市場と、川から離れた地区ごとに1基。川沿いの地区（z=−34〜60）は川で水を汲む
wells = []
for c, spot in sorted(well_spots, key=lambda w: (w[0][1], w[0][0])):
    if -34 < c[1] < 60 or any(math.hypot(c[0] - w[0], c[1] - w[1]) < 46 for w in wells): continue
    wells.append(c)
    if spot: plazas.append(spot)
wells.append((13, -21.4))     # 市場の北東の角

# 並木：街道と学びの道の縁（車道の外）。交差点・橋・広場では切る
cross_z = [a[1] for a, b, w, _ in streets if a[1] == b[1]]
cross_x = [a[0] for a, b, w, _ in streets if a[0] == b[0]]
for z in range(-96, 97, 9):
    if RIVER[0] - 5 < z < RIVER[1] + 5 or any(abs(z - c) < 7 for c in cross_z): continue
    for x in (-6.3, 6.3):
        if not any(in_rect((x, z), q, 1) for _, q in squares): trees.append((x, z))
for x in range(-98, 99, 10):
    if any(abs(x - c) < 6 for c in cross_x): continue
    trees.append((x, 64.8))
# 川辺：岸の並木とベンチ、上流側に洗い場、市場の裏に荷揚げ場
decks = [(-46, -36, RIVER[0] - 0.2, RIVER[0] + 2.2, "洗い場"), (14, 30, RIVER[0] - 0.2, RIVER[0] + 2.6, "荷揚げ場")]
for x in range(-100, 101, 12):
    if abs(x) < 12: continue
    trees.append((x, RIVER[1] + 1.6))
    if not any(d[0] - 2 < x < d[1] + 2 for d in decks): trees.append((x + 6, RIVER[0] - 1.6))
    benches.append((x + 6, RIVER[1] + 1.6, False))
# 市場：通路を挟んで露店を二列ずつ。市場通りの車道には出さない
for x in (-13, -7.5, 7.5, 13):
    for z in (-48.3, -44.9, -41.5, -28.25, -24.85):
        stalls.append((x - 1.8, x + 1.8, z - 1.2, z + 1.2))

# 残った土地は草地と共同の庭。城内に独立した畑は置かず、裏庭の一部を家庭菜園にする
cells = set()
for ix in range(-56, 57):
    for iz in range(-56, 85):
        p = (ix * 2 + 1, iz * 2 + 1)
        if not inside(p, wall) or wall_dist(p) < 2.2 or in_street(p, 0.2): continue
        if RIVER[0] - 3.5 < p[1] < RIVER[1] + 3.5: continue
        if any(in_rect(p, r, 0.2) for r in houses_r + yards + fac_pad + plazas + forecourt + [q for _, q in squares]): continue
        cells.add((ix, iz))

def merge(cells_of):
    """2m格子を、行の長さが揃う範囲でまとめた矩形にする。"""
    left, out = set(cells_of), []
    while left:
        ix, iz = min(left, key=lambda c: (c[1], c[0]))
        x1 = ix
        while (x1 + 1, iz) in left: x1 += 1
        z1 = iz
        while all((x, z1 + 1) in left for x in range(ix, x1 + 1)): z1 += 1
        left -= {(x, z) for x in range(ix, x1 + 1) for z in range(iz, z1 + 1)}
        out.append((ix * 2, x1 * 2 + 2, iz * 2, z1 * 2 + 2))
    return out

# 18m格子ごとに区切った草地。城壁際の細長い帯は「壁際」として薪や荷を置く
lawns = [("wall" if wall_dist(((r[0] + r[1]) / 2, (r[2] + r[3]) / 2)) < 12 else "garden", r)
         for key in sorted({(ix // 9, iz // 9) for ix, iz in cells})
         for r in merge([c for c in cells if (c[0] // 9, c[1] // 9) == key])]
lawns += [("forecourt", r) for r in forecourt]
