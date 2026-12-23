"""Fittings and working gear added to the role facilities: dormers, ridge tiles, brackets, lamps, tools.

Positions are metres in the facility's own plan (entrance to the south, -y). Heights come from the model itself.
"""

import math
import random

import bmesh
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

from facility_repairs import FACES, dome_room

FACING = {'S': 0, 'E': 90, 'N': 180, 'W': -90}
IRON, GOLD, AMBER, FLAME = '30343C', 'D9A648', 'FFC45E', 'FF9A3C'
FLOWERS = ('E8574F', 'FFD25E', 'FFF2CF', 'E98BB0')


class Kit:
    """Every fitting is drawn facing south around its own origin: x to the right, y into the wall, z up."""

    def __init__(self, add, meshes, wood, stone, trim=GOLD, roof='roof', wall=None):
        self.add, self.wood, self.stone, self.trim, self.roof = add, wood, stone, trim, roof
        self.wall = wall or ('plaster', 'EAD5AB')
        self.rng, self.crowns, self.frame = random.Random(5), [], Matrix()
        points, faces = [], []
        for mesh in meshes:
            start = len(points)
            points.extend(v.co for v in mesh.vertices)
            faces.extend([start+i for i in p.vertices] for p in mesh.polygons)
        self.surface = BVHTree.FromPolygons(points, faces)

    # Placing

    def at(self, x, y, z=0, facing='S'):
        turn = FACING.get(facing, facing)
        self.frame = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(turn), 4, 'Z')
        return self

    def top(self, x, y):
        hit, normal, _, _ = self.surface.ray_cast(Vector((x, y, 60)), Vector((0, 0, -1)))
        return hit, normal

    def on_wall(self, x, z, facing='S', y=0):
        """Against the first surface seen from outside; x runs along the wall."""
        turn = Matrix.Rotation(math.radians(FACING.get(facing, facing)), 4, 'Z')
        hit, _, _, _ = self.surface.ray_cast(turn @ Vector((x, -40, z)), turn @ Vector((0, 1, 0)))
        self.frame = Matrix.Translation(hit) @ turn
        return self

    # Shapes

    def solid(self, points, faces, finish, paint):
        bm = bmesh.new()
        vertices = [bm.verts.new(self.frame @ Vector(p)) for p in points]
        for face in faces:
            bm.faces.new([vertices[i] for i in face])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        self.add(bm, finish, paint)

    def box(self, x, y, z, w, d, h, finish, paint, lean=0):
        """Centred on x and y, standing on z; lean moves the top in y."""
        points = [(x+i*w/2, y+j*d/2+k*lean, z+k*h) for k in (0, 1) for j in (-1, 1) for i in (-1, 1)]
        self.solid(points, [(0, 1, 3, 2), (4, 5, 7, 6), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5)], finish, paint)

    def plate(self, outline, y0, y1, finish, paint):
        """Extrude an outline of (x, z) from y0 to y1."""
        n = len(outline)
        points = [(x, y, z) for y in (y0, y1) for x, z in outline]
        faces = [tuple(range(n)), tuple(range(n, 2*n))]+[(i, (i+1) % n, n+(i+1) % n, n+i) for i in range(n)]
        self.solid(points, faces, finish, paint)

    def rod(self, a, b, radius, finish, paint, sides=6, end=None):
        a, b = Vector(a), Vector(b)
        along = (b-a).normalized()
        across = along.orthogonal().normalized()
        other = along.cross(across)
        points = [p+(across*math.cos(k*math.tau/sides)+other*math.sin(k*math.tau/sides))*r
                  for p, r in ((a, radius), (b, radius if end is None else end)) for k in range(sides)]
        faces = [tuple(range(sides)), tuple(range(sides, 2*sides))]
        faces += [(k, (k+1) % sides, sides+(k+1) % sides, sides+k) for k in range(sides)]
        self.solid(points, faces, finish, paint)

    def lathe(self, x, y, z, profile, finish, paint, sides=12):
        points = [(x+math.cos(k*math.tau/sides)*r, y+math.sin(k*math.tau/sides)*r, z+h) for r, h in profile for k in range(sides)]
        faces = [tuple(range(sides)), tuple(range(len(points)-sides, len(points)))]
        faces += [(i*sides+k, i*sides+(k+1) % sides, (i+1)*sides+(k+1) % sides, (i+1)*sides+k)
                  for i in range(len(profile)-1) for k in range(sides)]
        self.solid(points, faces, finish, paint)

    def ball(self, x, y, z, r, paint, finish='paint', sides=8, squash=1):
        rings = max(3, sides//2)
        self.lathe(x, y, z, [(max(.12*r, r*math.sin(math.pi*i/rings)), -r*squash*math.cos(math.pi*i/rings)) for i in range(rings+1)],
                   finish, paint, sides)

    def ring(self, x, y, z, radius, thick, paint, tilt=(0, 0), sides=20):
        turn = Matrix.Rotation(math.radians(tilt[1]), 3, 'Z') @ Matrix.Rotation(math.radians(tilt[0]), 3, 'X')
        points = []
        for k in range(sides):
            a = k*math.tau/sides
            for j in range(5):
                b = j*math.tau/5
                r = radius+thick*math.cos(b)
                points.append(Vector((x, y, z))+turn @ Vector((r*math.cos(a), r*math.sin(a), thick*math.sin(b))))
        faces = [(k*5+j, k*5+(j+1) % 5, (k+1) % sides*5+(j+1) % 5, (k+1) % sides*5+j) for k in range(sides) for j in range(5)]
        self.solid(points, faces, 'paint', paint)

    def leaves(self, x, y, z, rx, ry, rz):
        turn = self.frame.to_3x3()
        size = turn @ Vector((rx, ry, 0))
        self.crowns.append((self.frame @ Vector((x, y, z)), Vector((max(abs(size.x), .1), max(abs(size.y), .1), rz))))

    # On the roof

    def ridge(self, *path, step=.42, paint=None, spikes=False):
        """Half-round caps, or an iron crest, along a ridge or hip."""
        self.frame = Matrix()
        for a, b in zip(path, path[1:]):
            a, b = Vector(a), Vector(b)
            count = max(1, round((b-a).length/step))
            stops = [self.top(*a.lerp(b, k/count))[0] for k in range(count+1)]
            for k, (p, q) in enumerate(zip(stops, stops[1:])):
                if abs(p.z-q.z) > 1.2:
                    continue
                if spikes:
                    middle = (p+q)/2
                    self.rod(p+Vector((0, 0, .08)), q+Vector((0, 0, .08)), .05, 'paint', paint or IRON, 4)
                    self.rod(middle, middle+Vector((0, 0, .42)), .06, 'paint', paint or self.trim, 4, .015)
                    self.ball(*(middle+Vector((0, 0, .3))), .09, paint or self.trim, sides=6)
                elif paint:
                    self.rod(p, q+(q-p)*.12, .15, 'paint', paint, 7, .18)
                else:
                    self.rod(p, q+(q-p)*.15, .15, self.roof, paint, 7, .19)

    def slope(self, x, y):
        hit, normal = self.top(x, y)
        down = math.degrees(math.atan2(normal.x, -normal.y))
        self.frame = Matrix.Translation(hit) @ Matrix.Rotation(math.radians(down), 4, 'Z')
        return math.hypot(normal.x, normal.y)/max(normal.z, .05)

    def dormer(self, x, y, w=1.3, h=1.05, glass=AMBER, round_window=False):
        pitch = max(.35, self.slope(x, y))
        rise = w*.55
        depth = (h+rise)/pitch+.1
        body, gable = h/pitch+.1, .16
        self.box(0, body/2, -.35, w, body, h+.35, *self.wall)
        self.plate([(-w/2, h), (w/2, h), (0, h+rise)], 0, depth*.8, *self.wall)
        for side in (-1, 1):
            low, high = (side*(w/2+.2), h-.2*rise/(w/2)), (0, h+rise)
            t = .11
            self.plate([low, high, (high[0], high[1]+t*1.5), (low[0], low[1]+t*1.5)], -.26, depth, self.roof, None)
            self.plate([(low[0], low[1]-.1), (0, high[1]-.12), (0, high[1]+.1), (low[0], low[1]+.12)], -.34, -.24, 'wood', self.wood)
            self.box(side*(w/2-.05), -.04, -.3, .13, .14, h+.3, 'wood', self.wood)
        if round_window:
            self.frame = self.frame @ Matrix.Translation((0, 0, h*.62))
            self.rod((0, .02, 0), (0, -.06, 0), w*.3, 'paint', glass, 14)
            self.ring(0, -.07, 0, w*.3, .06, self.trim, (90, 0), 14)
            self.box(0, -.08, -w*.3, .06, .05, w*.6, 'paint', self.trim)
            self.box(0, -.08, -.03, w*.6, .05, .06, 'paint', self.trim)
        else:
            self.box(0, -.02, h*.16, w*.62, .08, h*.7, 'paint', glass)
            for at in (-.31, 0, .31):
                self.box(at*w, -.07, h*.16, .07, .07, h*.7, 'wood', self.wood)
            for at in (.14, .48, .84):
                self.box(0, -.07, h*at, w*.68, .08, .07, 'wood', self.wood)
            self.box(0, -.12, h*.06, w*.8, .24, .09, 'wood', self.wood)

    def skylight(self, x, y, w=1, d=1.3, glass='7FB6C4'):
        pitch = self.slope(x, y)
        tilt = math.atan(pitch)
        self.frame = self.frame @ Matrix.Rotation(tilt, 4, 'X')
        self.box(0, 0, 0, w+.2, d+.2, .16, 'wood', self.wood)
        self.box(0, 0, .16, w, d, .03, 'paint', glass)
        self.box(0, 0, .16, .07, d, .07, 'wood', self.wood)
        self.box(0, 0, .16, w, .07, .07, 'wood', self.wood)

    def chimney(self, x, y, rise=1.7, w=.9, finish='brick', paint='A35A3E', pots=2):
        hit, _ = self.top(x, y)
        self.at(x, y, hit.z)
        self.box(0, 0, -.8, w, w*.8, rise+.8, finish, paint)
        self.box(0, 0, rise*.45, w+.12, w*.8+.12, .1, 'block', self.stone)
        self.box(0, 0, rise, w+.26, w*.8+.26, .16, 'block', self.stone)
        self.box(0, 0, rise+.16, w+.1, w*.8+.1, .1, finish, paint)
        for k in range(pots):
            self.lathe((k-(pots-1)/2)*w*.48, 0, rise+.26, [(.15, 0), (.13, .32), (.18, .34), (.18, .42), (.1, .42), (.1, .3)], 'paint', 'B5603C', 9)

    def cupola(self, x, y, w=1.3, h=1.1):
        """Louvred vent astride a ridge."""
        hit, _ = self.top(x, y)
        self.at(x, y, hit.z)
        self.box(0, 0, -.7, w, w, .85, 'wood', self.wood)
        self.box(0, 0, .15, w*.8, w*.8, h, 'paint', '2B2426')
        for i in (-1, 1):
            for j in (-1, 1):
                self.box(i*w*.42, j*w*.42, .15, .14, .14, h, 'wood', self.wood)
        for k in range(4):
            self.box(0, 0, .22+k*h*.24, w*.92, w*.92, .07, 'wood', self.wood)
        self.solid([(i*w*.75, j*w*.75, h+.15) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]+[(0, 0, h+.15+w*.75)],
                   [(0, 1, 2, 3), (0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], self.roof, None)
        self.finial(0, 0, h+.1+w*.75)

    def finial(self, x, y, z, size=1):
        self.lathe(x, y, z, [(r*size, h*size) for r, h in ((.12, 0), (.05, .1), (.13, .22), (.1, .34), (.02, .62))], 'paint', self.trim, 8)

    def vane(self, x, y):
        hit, _ = self.top(x, y)
        self.at(x, y, hit.z)
        self.rod((0, 0, -.1), (0, 0, 1.5), .04, 'paint', IRON)
        self.ball(0, 0, .5, .12, self.trim)
        for a, b in (((-.35, 0, .8), (.35, 0, .8)), ((0, -.35, .8), (0, .35, .8))):
            self.rod(a, b, .03, 'paint', IRON, 4)
        self.plate([(-.7, 1.2), (.35, 1.2), (.35, 1.1), (.65, 1.27), (.35, 1.44), (.35, 1.34), (-.45, 1.34), (-.7, 1.55)], -.03, .03, 'paint', self.trim)

    # On the walls

    def brackets(self, a, b, z, facing='S', step=.6, size=(.14, .5, .2), finish='wood', paint=None, gutter=True, pipes=()):
        """Rafter ends or corbels in a row, with a gutter in front and pipes to the ground."""
        a, b = Vector(a), Vector(b)
        count = max(1, round((b-a).length/step))
        w, d, h = size
        for k in range(count+1):
            p = a.lerp(b, k/count)
            self.at(p.x, p.y, z, facing)
            self.plate_side(w, d, h, finish, paint or (self.wood if finish == 'wood' else self.stone))
        if gutter:
            self.frame = Matrix()
            out = Matrix.Rotation(math.radians(FACING.get(facing, facing)), 3, 'Z') @ Vector((0, -.1, 0))
            p, q = [Vector((*v, z+h+.02))+out for v in (a, b)]
            self.rod(p, q, .1, 'paint', '6B5A4C', 7)
            for pipe in pipes:
                foot = p if pipe == 0 else q
                self.rod(foot, (foot.x, foot.y, .1), .065, 'paint', '6B5A4C')

    def plate_side(self, w, d, h, finish, paint):
        """Bracket: deep at the top, cut away below."""
        points = [(x, y, z) for x in (-w/2, w/2) for y, z in ((0, h), (d, h), (d, 0), (d*.65, 0), (0, h*.6))]
        faces = [tuple(range(5)), tuple(range(5, 10))]+[(i, (i+1) % 5, 5+(i+1) % 5, 5+i) for i in range(5)]
        self.solid(points, faces, finish, paint)

    def flower_box(self, w=1.2):
        self.box(0, -.2, -.3, w, .34, .28, 'wood', self.wood)
        for side in (-1, 1):
            self.box(side*w*.35, -.1, -.45, .1, .2, .2, 'wood', self.wood)
        self.leaves(-w*.25, -.22, .08, w*.27, .2, .2)
        self.leaves(w*.25, -.22, .08, w*.27, .2, .2)
        for k in range(max(3, round(w*4))):
            self.ball((k+.5)/max(3, round(w*4))*w-w/2, -.3+self.rng.uniform(-.1, .1), .2+self.rng.uniform(0, .1), .085, self.rng.choice(FLOWERS), sides=6)

    def hood(self, w=1.4):
        """Small tiled roof over an opening."""
        self.solid([(-w/2, 0, .5), (w/2, 0, .5), (w/2+.1, -.62, .1), (-w/2-.1, -.62, .1),
                    (-w/2, 0, .4), (w/2, 0, .4), (w/2+.1, -.62, 0), (-w/2-.1, -.62, 0)],
                   [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (1, 2, 6, 5), (0, 3, 7, 4)], self.roof, None)
        for side in (-1, 1):
            self.rod((side*w*.42, 0, -.35), (side*w*.42, -.5, .05), .05, 'wood', self.wood, 4)

    def lantern(self, glow=AMBER):
        self.rod((0, 0, .3), (0, -.42, .42), .035, 'paint', IRON, 5)
        self.box(0, -.02, .12, .14, .05, .4, 'paint', IRON)
        self.rod((0, -.4, .42), (0, -.4, .25), .02, 'paint', IRON, 4)
        self.lathe(0, -.4, -.12, [(.07, 0), (.14, .04), (.16, .3), (.04, .4)], 'paint', glow, 6)
        self.lathe(0, -.4, .18, [(.2, 0), (.05, .16)], 'paint', IRON, 6)
        self.lathe(0, -.4, -.17, [(.12, 0), (.15, .06)], 'paint', IRON, 6)

    def hanging_sign(self, emblem, paint, ground='EAD5AB', size=.55):
        """Emblem outline in units of the sign's half width."""
        self.rod((0, 0, .75), (0, -1.5, .75), .05, 'paint', IRON, 5)
        self.rod((0, 0, .25), (0, -.7, .73), .035, 'paint', IRON, 4)
        for y in (-.55, -1.3):
            self.rod((0, y, .75), (0, y, .5), .02, 'paint', IRON, 4)
        turn = self.frame
        self.frame = turn @ Matrix.Translation((0, -.92, -.08)) @ Matrix.Rotation(math.pi/2, 4, 'Z')
        self.plate([(math.cos(k*math.tau/16)*size*1.08, math.sin(k*math.tau/16)*size*1.08) for k in range(16)], -.05, .05, 'wood', self.wood)
        self.plate([(math.cos(k*math.tau/16)*size*.92, math.sin(k*math.tau/16)*size*.92) for k in range(16)], -.07, .07, 'paint', ground)
        self.plate([(x*size*.62, z*size*.62) for x, z in emblem], -.1, .1, 'paint', paint)
        self.frame = turn

    def banner(self, w, h, paint, mark=GOLD):
        self.rod((-w*.62, -.14, 0), (w*.62, -.14, 0), .05, 'wood', self.wood)
        self.plate([(-w/2, 0), (w/2, 0), (w/2, -h*.85), (0, -h), (-w/2, -h*.85)], -.17, -.12, 'cloth', paint)
        self.plate([(0, -h*.25), (w*.24, -h*.45), (0, -h*.65), (-w*.24, -h*.45)], -.2, -.1, 'paint', mark)
        for side in (-1, 1):
            self.ball(side*w*.65, -.14, 0, .08, self.trim, sides=6)

    def balcony(self, w=2, d=.8):
        self.box(0, -d/2, -.14, w, d, .14, 'block', self.stone)
        for side in (-1, 1):
            self.box(side*w*.36, -.25, -.5, .16, .5, .38, 'block', self.stone)
        for k in range(round(w/.22)+1):
            self.rod((-w/2+.05+k*(w-.1)/round(w/.22), -d+.05, 0), (-w/2+.05+k*(w-.1)/round(w/.22), -d+.05, .7), .03, 'paint', IRON, 4)
        for side in (-1, 1):
            self.rod((side*(w/2-.05), 0, .7), (side*(w/2-.05), -d+.05, .7), .05, 'paint', self.trim, 5)
            self.rod((side*(w/2-.05), -d*.45, 0), (side*(w/2-.05), -d*.45, .7), .03, 'paint', IRON, 4)
        self.rod((-w/2, -d+.05, .7), (w/2, -d+.05, .7), .06, 'paint', self.trim, 5)

    def shield(self, r=.42, paint='A43126', mark=GOLD):
        self.lathe_wall(r, .1, paint)
        self.lathe_wall(r*.4, .17, mark)

    def lathe_wall(self, r, out, paint):
        self.rod((0, .02, 0), (0, -out, 0), r, 'paint', paint, 12, r*.86)

    def ivy(self, w, h, thick=.16):
        for k in range(max(3, round(w*h*1.5))):
            z = self.rng.random()**1.4
            reach = w*(1-.55*z)
            self.leaves(self.rng.uniform(-reach/2, reach/2), -.04, z*h+.2, self.rng.uniform(.28, .5), thick, self.rng.uniform(.3, .5))

    # On the ground

    def barrel(self, x, y, z=0, size=1, wood='8B5A34'):
        self.lathe(x, y, z, [(r*size, h*size) for r, h in ((.3, 0), (.39, .3), (.4, .5), (.38, .72), (.3, 1)) ], 'wood', wood)
        for h, r in ((.16, .37), (.8, .375)):
            self.lathe(x, y, z+h*size, [(r*size, 0), (r*size, .07*size)], 'paint', IRON)

    def crate(self, x, y, z=0, size=.75, wood='A97B4A'):
        self.box(x, y, z, size*.94, size*.94, size*.96, 'wood', wood)
        for i in (-1, 1):
            for j in (-1, 1):
                self.box(x+i*size*.45, y+j*size*.45, z, size*.14, size*.14, size, 'wood', self.wood)
            self.box(x, y+i*size*.47, z+size*.82, size, size*.08, size*.16, 'wood', self.wood)
            self.box(x+i*size*.47, y, z+size*.82, size*.08, size, size*.16, 'wood', self.wood)
            self.box(x, y+i*size*.47, z, size, size*.08, size*.14, 'wood', self.wood)

    def sack(self, x, y, paint='C9B187'):
        self.lathe(x, y, 0, [(.3, 0), (.36, .2), (.28, .5), (.1, .62), (.16, .74)], 'cloth', paint, 9)

    def pot(self, x, y, size=1, flowers=True, paint='B5603C'):
        self.lathe(x, y, 0, [(r*size, h*size) for r, h in ((.24, 0), (.36, .42), (.42, .42), (.42, .54), (.32, .54))], 'plaster', paint, 10)
        self.leaves(x, y, .72*size, .42*size, .42*size, .32*size)
        if flowers:
            for k in range(6):
                a = k*math.tau/6
                self.ball(x+math.cos(a)*.3*size, y+math.sin(a)*.3*size, .93*size, .08, FLOWERS[k % 4], sides=6)

    def bench(self, w=1.7):
        for k in range(3):
            self.box(0, -.2+k*.2, .42, w, .17, .07, 'wood', self.wood)
        for k in range(2):
            self.box(0, .33+k*.05, .6+k*.24, w, .06, .18, 'wood', self.wood)
        for side in (-1, 1):
            self.box(side*w*.4, 0, 0, .1, .5, .42, 'paint', IRON)
            self.box(side*w*.4, .32, 0, .1, .08, 1.02, 'paint', IRON, .08)

    def rack(self, w=2, shields=True):
        """Weapon stand seen from the front."""
        for side in (-1, 1):
            self.box(side*w/2, 0, 0, .13, .13, 1.7, 'wood', self.wood)
            self.box(side*w/2, 0, 0, .16, .8, .12, 'wood', self.wood)
        for z in (.45, 1.35):
            self.box(0, 0, z, w, .1, .11, 'wood', self.wood)
        count = round(w/.36)
        for k in range(count):
            x = (k+.5)/count*w-w/2
            if k % 3 == 2:
                self.rod((x, -.12, .1), (x, -.06, 2.0), .035, 'wood', self.wood, 5)
                self.rod((x, -.06, 2.0), (x, -.05, 2.35), .09, 'paint', 'B9C2C8', 4, .01)
            else:
                self.plate([(x-.05, .3), (x, .14), (x+.05, .3), (x+.05, 1.3), (x-.05, 1.3)], -.13, -.09, 'paint', 'B9C2C8')
                self.box(x, -.11, 1.3, .3, .07, .07, 'paint', self.trim)
                self.box(x, -.11, 1.37, .07, .07, .26, 'wood', self.wood)
        if shields:
            for side in (-1, 1):
                self.rod((side*w*.36, -.16, .85), (side*w*.36, -.26, .85), .32, 'paint', ('A43126', '2F5C9E')[side > 0], 12, .28)
                self.rod((side*w*.36, -.26, .85), (side*w*.36, -.32, .85), .1, 'paint', self.trim, 8)

    def brazier(self, x, y, z=0, size=1):
        for k in range(3):
            a = k*math.tau/3+.5
            self.rod((x+math.cos(a)*.34*size, y+math.sin(a)*.34*size, z), (x-math.cos(a)*.12*size, y-math.sin(a)*.12*size, z+.9*size), .04*size, 'paint', IRON, 4)
        self.lathe(x, y, z+.75*size, [(.14*size, 0), (.36*size, .22*size), (.42*size, .34*size), (.34*size, .34*size)], 'paint', IRON, 10)
        for k, paint in enumerate((FLAME, 'FF6A2B', AMBER)):
            a = k*2.1
            self.rod((x+math.cos(a)*.12*size, y+math.sin(a)*.12*size, z+1.05*size), (x+math.cos(a)*.05*size, y, z+(1.75-.12*k)*size), .17*size, 'paint', paint, 6, .02)

    def lamp_post(self, x, y, h=2.8, glow=AMBER):
        self.lathe(x, y, 0, [(.24, 0), (.24, .16), (.13, .26), (.08, .5), (.06, h-.5), (.12, h-.42), (.07, h-.35)], 'paint', IRON, 8)
        self.lathe(x, y, h-.34, [(.12, 0), (.24, .5)], 'paint', glow, 6)
        self.lathe(x, y, h+.16, [(.34, 0), (.1, .24), (.03, .4)], 'paint', IRON, 6)

    def fence(self, a, b, paint, h=.8, step=.34):
        self.frame = Matrix()
        a, b = Vector((*a, 0)), Vector((*b, 0))
        count = max(1, round((b-a).length/step))
        along = (b-a).normalized()
        for k in range(count+1):
            p = a.lerp(b, k/count)
            wide = .1 if k % 5 else .16
            self.box(p.x, p.y, 0, wide, wide, h*(1 if k % 5 else 1.2), 'plaster', paint)
        for z in (.25, .6):
            self.rod(a+Vector((0, 0, z*h)), b+Vector((0, 0, z*h)), .05, 'plaster', paint, 4)

    def bunting(self, a, b, paints, sag=.5, lights=False):
        self.frame = Matrix()
        a, b = Vector(a), Vector(b)
        count = max(4, round((b-a).length/.5))
        line = [a.lerp(b, k/count)-Vector((0, 0, sag*4*(k/count)*(1-k/count))) for k in range(count+1)]
        for p, q in zip(line, line[1:]):
            self.rod(p, q, .02, 'paint', '4A3A30', 3)
        for k, (p, q) in enumerate(zip(line, line[1:])):
            if lights:
                self.ball(*((p+q)/2-Vector((0, 0, .1))), .1, paints[k % len(paints)], sides=6)
            else:
                side = (q-p).normalized().cross(Vector((0, 0, 1)))*.015
                tip = (p+q)/2-Vector((0, 0, .42))
                e = (q-p)*.08
                self.solid([p+e+side, q-e+side, tip+side, p+e-side, q-e-side, tip-side],
                           [(0, 1, 2), (3, 4, 5), (0, 1, 4, 3), (1, 2, 5, 4), (2, 0, 3, 5)], 'cloth', paints[k % len(paints)])

    def table(self, w=1.6, d=.8, h=.8):
        self.box(0, 0, h-.1, w, d, .1, 'wood', self.wood)
        for i in (-1, 1):
            for j in (-1, 1):
                self.box(i*w*.42, j*d*.38, 0, .1, .1, h-.1, 'wood', self.wood)

    def books(self, x, y, z=0, count=5):
        for k in range(count):
            w = self.rng.uniform(.42, .56)
            paint = self.rng.choice(('A3362F', '2F5C7E', '3E6B4B', 'C88A3A', '6A4478'))
            self.box(x+self.rng.uniform(-.05, .05), y, z+k*.12, w, .38, .11, 'paint', paint)
            self.box(x+.02, y-.02, z+k*.12+.02, w*.98, .37, .07, 'paint', 'F5E6C4')

    def pennant(self, x, y, z, h, paint, length=1.2):
        self.at(x, y, z)
        self.rod((0, 0, -.2), (0, 0, h), .05, 'wood', self.wood)
        self.ball(0, 0, h, .1, self.trim, sides=6)
        self.plate([(.05, h-.1), (length, h-.38), (.05, h-.66)], -.02, .02, 'cloth', paint)


STAR = [(math.cos(math.pi/2+k*math.pi/4)*(1.25 if k % 2 == 0 else .42), math.sin(math.pi/2+k*math.pi/4)*(1.25 if k % 2 == 0 else .42)) for k in range(8)]
MUG = [(-.7, -.8), (.5, -.8), (.5, -.4), (.95, -.4), (.95, .4), (.5, .4), (.5, .8), (-.7, .8)]
CROSS = [(-.3, -1), (.3, -1), (.3, -.3), (1, -.3), (1, .3), (.3, .3), (.3, 1), (-.3, 1), (-.3, .3), (-1, .3), (-1, -.3), (-.3, -.3)]
HAMMER = [(-.14, -1), (.14, -1), (.14, .2), (.8, .2), (.8, .8), (-.8, .8), (-.8, .2), (-.14, .2)]


def around(cx, cy, radius, angles):
    """Points on a circle and the direction they face; 0 degrees is south, 90 is east."""
    for a in angles:
        t = math.radians(a)
        yield cx+math.sin(t)*radius, cy-math.cos(t)*radius, a


def tavern(k):
    k.ridge((-6.9, 1.3), (6.9, 1.3))
    k.ridge((-2.55, -6.5), (-2.55, .6))
    for x in (1.9, 4.9):
        k.dormer(x, -1.9, 1.4)
    k.chimney(5.6, 3.1, 2.4)
    k.vane(6.2, 1.3)
    k.skylight(-5.2, -.6, .8, 1.1)
    k.brackets((.9, -3.8), (6.7, -3.8), 5.85, gutter=False)
    k.brackets((-6.1, -6.3), (-6.1, -4.1), 5.75, 'W', .5)
    k.on_wall(.55, 3.5).hanging_sign(MUG, 'F1B94A', '7A2E3A', .6)
    for x in (-4.45, -.75):
        k.on_wall(x, .95).flower_box(1.1)
        k.on_wall(x, 2.45).hood(1.3)
    k.on_wall(2.4, 1.3, 'W').ivy(2.6, 4.2)
    k.on_wall(-1.5, .3, 'E').ivy(2.2, 3.4)
    k.at(0, 0)
    for x in (.55, 7.2):
        k.rod((x, -9.3, 0), (x, -9.3, 3.5), .07, 'wood', k.wood)
        k.ball(x, -9.3, 3.55, .13, GOLD)
    warm = (AMBER, 'FF8E5A', 'FFE9B0')
    k.bunting((.55, -9.3, 3.4), (7.2, -9.3, 3.4), warm, .5, True)
    k.bunting((.55, -9.3, 3.4), (1.1, -5.7, 4.6), warm, .4, True)
    k.bunting((7.2, -9.3, 3.4), (6.4, -5.7, 4.6), warm, .4, True)
    k.at(0, 0)
    for x, y in ((7.0, -4.6), (7.0, -5.5)):
        k.barrel(x, y)
    k.barrel(7.0, -5.05, .98)
    k.crate(-7.1, -3.0)
    k.crate(-7.0, -2.1, size=.62)
    k.crate(-7.1, -2.6, .75, .55)
    k.sack(-7.0, -3.9)
    k.at(-.35, -7.7, 0, -14)
    k.plate([(-.36, 0), (.36, 0), (.3, 1.2), (-.3, 1.2)], -.05, .04, 'wood', k.wood)
    k.plate([(-.27, .22), (.27, .22), (.23, 1.08), (-.23, 1.08)], -.08, 0, 'paint', '2F3A34')
    for z in (.45, .63, .81):
        k.box(0, -.09, z, .34, .02, .05, 'paint', 'EADFC4')


def library(k):
    k.ridge((-7.9, 2.85), (4.8, 2.85))
    k.ridge((0, -6.3), (0, 2))
    k.dormer(5.6, -.9, 1.5, 1.25)
    k.skylight(-1.9, -3.4, 1, 1.7)
    k.skylight(1.9, -3.4, 1, 1.7)
    k.chimney(2.7, 4.2, 2.6)
    for a, b in (((-7.9, -1.6), (-4.2, -1.6)), ((4.2, -1.6), (7.7, -1.6))):
        k.brackets(a, b, 5.62, pipes=(0,) if a[0] < 0 else (1,))
    k.brackets((-3.85, -6), (-3.85, -2), 5.6, 'W')
    k.brackets((3.85, -6), (3.85, -2), 5.6, 'E')
    k.brackets((5.2, 1), (8.9, 1), 11.5, 'S', .5, gutter=False)
    for x in (-6.45, -4.5, 4.5, 6.4):
        k.on_wall(x, 3.85).flower_box(1.15)
    for x in (-2.35, 2.35):
        k.on_wall(x, .85).flower_box(1.1)
    k.on_wall(-7.55, .2).ivy(.8, 5)
    k.on_wall(3.45, .2).ivy(.8, 3)
    k.on_wall(-3.4, 3.1).hanging_sign([(-.9, -.55), (0, -.8), (.9, -.55), (.9, .7), (0, .45), (-.9, .7)], 'A3362F', 'F5E6C4', .55)
    k.at(0, 0)
    for side in (-1, 1):
        k.at(side*2.75, -8.1)
        k.table(1.1, .7, .55)
        k.books(-.2, 0, .55, 5)
        k.books(.28, .05, .55, 3)
        k.at(0, 0)
        k.books(side*3.2, -7.2, 0, 7)
        k.lamp_post(side*3.65, -9.3, 2.7)
    k.at(-7.0, -2.5)
    k.lathe(0, 0, 0, [(.35, 0), (.3, .12), (.08, .2), (.08, .7), (.2, .8)], 'wood', k.wood)
    k.ball(0, 0, 1.25, .45, '4C8CA6', sides=12)
    k.ring(0, 0, 1.25, .52, .04, GOLD, (65, 20))
    k.at(7.0, -2.5)
    for j in range(3):
        k.box(0, 0, .1+j*.5, 1.1, .4, .07, 'wood', k.wood)
        for i in range(6):
            k.box(-.42+i*.17, 0, .17+j*.5, .12, .3, k.rng.uniform(.26, .38), 'paint', ('A3362F', '2F5C7E', '3E6B4B', 'C88A3A')[i % 4])
    for side in (-1, 1):
        k.box(side*.58, 0, 0, .08, .44, 1.7, 'wood', k.wood)


def warrior(k):
    k.ridge((0, 1.4), (0, 11.3))
    for side in (-1, 1):
        k.ridge((side*11, 6.9), (side*4.6, 6.9))
        k.ridge((side*9, -8.3), (side*9, 2.6))
        for x in (6.4, 9.4):
            k.dormer(side*x, 4.1, 1.35)
        k.chimney(side*10.1, 8.4, 2.6, finish='block', paint=k.stone)
        k.brackets((side*6.95, -8), (side*6.95, 2.4), 2.95, 'E' if side < 0 else 'W', .8)
        k.brackets((side*11, 3), (side*5, 3), 5.95, gutter=False)
        k.at(side*6.35, -2.8, 0, 'E' if side < 0 else 'W').rack(2.4)
        k.on_wall(side*1.35, 2.7).lantern()
        k.at(0, 0)
        for i, (x, y, z) in enumerate(((4.4, -10.0, 0), (5.35, -10.0, 0), (4.9, -10.0, .55))):
            k.box(side*x, y, z, .9, .6, .55, 'plaster', 'D9B24F')
            for at in (-.25, .25):
                k.box(side*x+at, y, z-.01, .06, .63, .58, 'wood', k.wood)
        k.barrel(side*3.4, -10.05, wood='7A4B2C')
        for i in range(4):
            a = i*1.6
            k.rod((side*3.4+math.cos(a)*.12, -10.05+math.sin(a)*.12, .5), (side*3.4+math.cos(a)*.3, -10.05+math.sin(a)*.25, 1.75), .035, 'paint', ('B9C2C8', '8B5A34')[i % 2], 4)
        for x in (2.5, 6.4):
            k.ball(side*x, -10.8, 1.35, .17, GOLD)
        k.brazier(side*2.75, -9.0)
        k.pennant(side*4.7, 1.5, 7.3, 2, 'A43126')
        k.pennant(side*11.0, 6.9, 9.4, 1.8, 'A43126')
        for y in (-6.4, -4.2, -2, .2):
            k.at(side*6.72, y, 3.35, 'E' if side < 0 else 'W').shield(.34, 'A43126' if round(y*5) % 2 else '7A5230')
    k.cupola(0, 8.4, 1.5)
    k.brackets((-4.5, 1.6), (-3.2, 1.6), 7.0, gutter=False)
    k.brackets((3.2, 1.6), (4.5, 1.6), 7.0, gutter=False)


def church(k):
    k.ridge((0, -6), (0, 5.8), step=.55, spikes=True)
    for side in (-1, 1):
        k.ridge((side*7.4, 2.85), (side*3.2, 2.85), step=.55, spikes=True)
        for y in (.75, 5.0):
            buttress(k, side*8.0, y, 5.2, 'E' if side > 0 else 'W')
    for y in (-5.9, -3.9, -1.9):
        buttress(k, 5.95, y, 3.4, 'E')
    buttress(k, 5.6, -6.45, 3.2, 'S')
    buttress(k, 3.75, -6.7, 4.4, 'S')
    for x in (-7.85, -3.95):
        buttress(k, x, -6.6, 4.3, 'S')
    k.brackets((-7.9, -6.75), (-3.9, -6.75), 8.55, step=.45, size=(.2, .3, .34), finish='block', gutter=False)
    k.brackets((-8.0, -6.6), (-8.0, -2.3), 8.55, 'W', .5, (.2, .3, .34), 'block', gutter=False)
    k.brackets((-7.9, -6.75), (-3.9, -6.75), 12.55, step=.45, size=(.2, .3, .3), finish='block', gutter=False)
    k.brackets((3.9, .55), (7.9, .55), 5.3, step=.5, size=(.18, .3, .3), finish='block', gutter=False)
    k.on_wall(-5.9, 4.8)
    k.rod((0, .02, 0), (0, -.12, 0), .5, 'paint', 'F5E6C4', 18)
    k.ring(0, -.12, 0, .5, .07, GOLD, (90, 0))
    k.box(0, -.15, 0, .07, .05, .36, 'paint', IRON)
    k.box(.12, -.15, -.03, .26, .05, .07, 'paint', IRON)
    for i in range(12):
        k.ball(math.sin(i*math.pi/6)*.39, -.14, math.cos(i*math.pi/6)*.39, .035, IRON, sides=4)
    k.at(0, 0)
    for side in (-1, 1):
        for y, z in ((-7.3, .75), (-8.0, .5), (-8.8, .15)):
            k.rod((side*2.05, y, z), (side*2.05, y, z+.95), .05, 'paint', IRON, 6)
        k.rod((side*2.05, -7.3, 1.7), (side*2.05, -8.8, 1.1), .06, 'paint', GOLD, 6)
        for i in range(14):
            k.ball(side*(3.6+i*.32), -9.25+.12*(i % 2), .3, .13, FLOWERS[i % 4], sides=6)
        k.leaves(side*4.7, -9.2, .12, 1.2, .25, .2)
        k.leaves(side*6.9, -9.2, .12, 1.2, .25, .2)
        k.at(side*6.0, -7.7).bench(1.7)
        k.at(0, 0)
        k.pot(side*2.6, -9.2, .95)
    for x, y in ((7.2, -3.4), (7.4, -.9), (-7.3, .1)):
        k.at(x, y)
        k.plate([(-.3, 0), (.3, 0), (.3, .6), (.18, .8), (-.18, .8), (-.3, .6)], -.09, .09, 'block', k.stone)
        k.box(0, -.35, 0, .7, .6, .1, 'hedge', '528052')


def buttress(k, x, y, h, facing):
    k.at(x, y, 0, facing)
    k.box(0, -.12, 0, .62, .8, .5, 'block', k.stone)
    k.box(0, -.08, .5, .46, .62, h*.5, 'block', k.stone)
    k.solid([(-.25, -.42, h*.5+.5), (.25, -.42, h*.5+.5), (.25, .2, h*.5+.5), (-.25, .2, h*.5+.5), (-.25, .2, h*.5+.95), (.25, .2, h*.5+.95)],
            [(0, 1, 2, 3), (0, 1, 5, 4), (2, 3, 4, 5), (0, 3, 4), (1, 2, 5)], 'block', k.stone)
    k.box(0, .05, h*.5+.5, .4, .3, h*.5-.5, 'block', k.stone)
    k.lathe(0, 0, h, [(.3, 0), (.3, .12), (.2, .2), (.03, .85)], k.roof, None, 4)
    k.ball(0, 0, h+.88, .08, GOLD, sides=6)


def clinic(k):
    k.ridge((-6.8, 1.45), (.9, 1.45))
    k.ridge((2.55, -5.7), (2.55, 5.4))
    for x in (-5.2, -2.7):
        k.dormer(x, -1.0, 1.25, .95, '9FD6CF')
    k.chimney(-5.6, 2.7, 1.7, pots=1)
    k.vane(2.55, 1.2)
    k.brackets((6.2, -5.7), (6.2, 5.3), 2.75, 'E', .7, pipes=(0,))
    k.brackets((-6.8, -2.0), (-1.4, -2.0), 3.0, step=.55, gutter=False)
    k.on_wall(.35, 2.5).hood(1.3)
    k.on_wall(4.8, 2.5).hood(1.3)
    k.on_wall(-1.1, 1.0, 'W').ivy(1.2, 2.6)
    k.on_wall(4.7, .2, 'E').ivy(1.8, 2.4)
    k.at(0, 0)
    k.rod((-6.4, -4.6, 2.35), (-1.6, -4.6, 2.35), .03, 'wood', k.wood, 4)
    for i in range(9):
        x = -6.2+i*.56
        k.rod((x, -4.6, 2.35), (x, -4.6, 2.1), .03, 'paint', 'C9B187', 4)
        if i % 2:
            k.leaves(x, -4.6, 1.9, .17, .15, .28)
        else:
            k.rod((x, -4.6, 2.12), (x, -4.6, 1.66), .05, 'paint', ('A06BB5', 'E5B94E', 'D9735F')[i//2 % 3], 7, .15)
    for x in (-5.3, -3.0):
        k.at(x, -3.0).bench(1.5)
    for a, b in (((-7.5, -8.4), (.7, -8.4)), ((4.3, -8.4), (7.5, -8.4)), ((-7.5, -8.4), (-7.5, -5.2)), ((7.5, -8.4), (7.5, -2.5))):
        k.fence(a, b, 'F4EBD2')
    k.at(4.5, -7.7)
    k.table(1.5, .7, .8)
    for i, paint in enumerate(('4DB6A0', 'D9735F', 'A06BB5', 'E5B94E', '6FA8DC')):
        k.lathe(-.58+i*.29, 0, .8, [(.1, 0), (.12, .16), (.04, .24), (.05, .34)], 'paint', paint, 8)
    k.at(0, 0)
    k.barrel(7.0, -4.6)
    k.crate(7.0, -3.6, size=.7)
    k.crate(7.0, -3.6, .7, .5)
    k.pot(1.05, -8.0, .8)
    k.pot(4.0, -6.9, .8)
    for y in (-7.3, -6.3):
        k.pot(-7.0, y, .7)
    k.on_wall(-.9, 2.3).hanging_sign(CROSS, '2E8B62', 'F6EED6', .5)


def blacksmith(k):
    k.ridge((-3.6, -2.9), (-3.6, 6.4))
    k.cupola(-3.6, 2.6, 1.4)
    k.skylight(-5.7, -.6, 1, 1.3, AMBER)
    k.skylight(-2.0, -1.6, .9, 1.1, AMBER)
    k.chimney(-6.1, 4.6, 2.0, finish='block', paint=k.stone, pots=1)
    k.brackets((-7.3, -2.8), (-7.3, 6.2), 3.05, 'W', .7)
    k.on_wall(-7.0, 2.9).lantern()
    k.on_wall(-1.0, 2.95).hanging_sign(HAMMER, 'C9D0D4', '6A2E22', .55)
    for x in (-5.7, -1.55):
        k.on_wall(x, 2.35).hood(1.4)
    k.at(-6.5, -4.4).rack(2.2)
    k.at(0, 0)
    for z in (5.9, 7.7):
        for x in (1.75, 3.95):
            k.ball(x, -3.02, z, .09, 'C98A52', sides=6)
    for i in range(12):
        k.rod((4.35, -2.6, .4+i*.62), (4.75, -2.6, .4+i*.62), .035, 'paint', IRON, 4)
    for x in (4.35, 4.75):
        k.rod((x, -2.6, .2), (x, -2.6, 7.6), .04, 'paint', IRON, 4)
    k.barrel(-1.2, -3.75, wood='7A4B2C')
    for i in range(5):
        a = i*1.26
        k.rod((-1.2+math.cos(a)*.1, -3.75+math.sin(a)*.1, .5), (-1.2+math.cos(a)*.32, -3.75+math.sin(a)*.25, 1.8), .04, 'paint', ('B9C2C8', '8B5A34')[i % 2], 4)
    k.at(2.6, -6.1)
    for side in (-1, 1):
        k.box(side*.32, 0, 0, .12, .9, .75, 'wood', k.wood)
    k.rod((-.42, 0, .8), (.42, 0, .8), .05, 'paint', IRON)
    k.rod((-.14, 0, .8), (.14, 0, .8), .55, 'block', 'A8A296', 16)
    k.rod((.42, 0, .8), (.5, 0, 1.12), .035, 'paint', IRON, 4)
    k.at(4.25, -6.2)
    for i, (x, z) in enumerate(((-.3, 0), (0, 0), (.3, 0), (-.15, .14), (.15, .14), (0, .28))):
        k.box(x, 0, z, .26, .6, .13, 'paint', 'B87A4B' if i % 2 else 'AEB6BA')
    k.at(0, 0)
    k.crate(7.7, -5.0, size=.8)
    k.crate(7.75, -4.0, size=.7)
    for i in range(16):
        a, r = i*2.4, .1*math.sqrt(i)*1.5
        k.ball(7.7+math.cos(a)*r*.45, -5.0+math.sin(a)*r*.45, .84, .13, '2B2A2E', sides=5)
    for i in range(22):
        a, r = i*2.4, .19*math.sqrt(i)
        k.ball(7.6+math.cos(a)*r, -2.7+math.sin(a)*r, .32-.3*r, .2, ('2B2A2E', '3A383D')[i % 2], sides=5)
    k.sack(-7.9, -5.8, '8C7B62')
    k.sack(-7.3, -6.1, 'A08E72')
    k.brackets((-1.2, -2.0), (1.0, -2.0), 3.72, gutter=False)
    for i in range(5):
        k.at(4.75+i*.45, -2.12, 3.35)
        k.ring(0, 0, 0, .15, .035, 'AEB6BA', (90, 0), 10)
    k.at(5.6, -2.0, 2.2)
    for i in range(6):
        k.rod((-.7+i*.36, -.08, 1.0), (-.7+i*.36, -.08, .35), .03, 'wood', k.wood, 4)
        k.box(-.7+i*.36, -.08, .22, (.24, .12, .3)[i % 3], .12, .16, 'paint', 'AEB6BA')
    k.rod((-1, -.08, 1.0), (1.4, -.08, 1.0), .04, 'paint', IRON, 4)


def bank(k):
    for side in (-1, 1):
        k.ridge((side*6.35, -3.85), (side*3.5, -1.0), paint='C98B45')
        k.ridge((side*6.35, 6.4), (side*3.5, 3.4), paint='C98B45')
        k.dormer(side*4.75, -3.2, 1.35, 1.1)
        k.chimney(side*4.9, 4.2, 3.0, finish='block', paint=k.stone)
        k.brackets((side*6.2, -3.55), (side*3.5, -3.55), 5.45, step=.42, size=(.2, .35, .34), finish='block', paint='D1CBB4', gutter=False)
        k.brackets((side*6.35, -3.3), (side*6.35, -2.6), 5.45, 'E' if side > 0 else 'W', .42, (.2, .35, .34), 'block', 'D1CBB4', False)
        k.on_wall(side*4.6, 3.8).balcony(1.9, .75)
        k.on_wall(side*4.6, 5.35)
        k.plate([(-.85, 0), (.85, 0), (0, .5)], -.25, .1, 'block', 'D1CBB4')
        k.on_wall(side*8.0, 3.45).lantern()
        for x, y, a in around(side*6.3, .5, 2.75, (-60, -20, 20, 60)):
            k.at(x, y, 3.42, a+side*28).plate_side(.18, .3, .3, 'block', 'D1CBB4')
        k.at(0, 0)
        k.lamp_post(side*4.6, -8.2, 3)
        k.pot(side*3.35, -7.6, 1, paint='405269')
        k.at(side*7.2, -5.1)
        k.box(0, 0, 0, 1.0, .65, .45, 'wood', '7A4B2C')
        k.rod((-.5, 0, .45), (.5, 0, .45), .325, 'wood', '7A4B2C', 12)
        for x in (-.42, 0, .42):
            k.rod((x-.04, 0, .45), (x+.04, 0, .45), .345, 'paint', GOLD, 12)
            k.box(x, 0, 0, .09, .69, .46, 'paint', GOLD)
        k.box(0, -.35, .36, .2, .06, .22, 'paint', GOLD)
        k.at(0, 0)
        k.pennant(side*3.35, -.85, 9.9, 2.2, '2C4A7E', 1.3)
    k.at(0, 0)
    for a, b in (((-3.3, -.8), (3.3, -.8)), ((3.3, -.8), (3.3, 3.3)), ((-3.3, 3.3), (-3.3, -.8))):
        z = k.top(*a)[0].z
        a, b = Vector((*a, 0)), Vector((*b, 0))
        z = k.top(a.x*.8, 1.2)[0].z
        count = round((b-a).length/.35)
        for i in range(count+1):
            p = a.lerp(b, i/count)
            k.rod((p.x, p.y, z), (p.x, p.y, z+.55), .035, 'paint', IRON, 4)
            if i % 2 == 0:
                k.ball(p.x, p.y, z+.64, .08, GOLD, sides=6)
        k.rod((a.x, a.y, z+.5), (b.x, b.y, z+.5), .05, 'paint', GOLD, 5)


def casino(k):
    corners = [(x, y) for x, y, _ in around(-2.5, .35, 5.35, (-67.5, -22.5, 22.5, 67.5, 112.5))]
    bulbs = (AMBER, 'FFF0C4', 'FF7F8E')
    for a, b in zip(corners, corners[1:]):
        k.bunting((*a, 6.18), (*b, 6.18), bulbs, .12, True)
    small = [(x, y) for x, y, _ in around(5.9, 2.2, 3.5, (-67.5, -22.5, 22.5, 67.5, 112.5))]
    for a, b in zip(small, small[1:]):
        k.bunting((*a, 3.42), (*b, 3.42), (AMBER, 'BFF5E4'), .1, True)
    for x, y, _ in around(-2.5, .35, 3.55, (-45, 0, 45)):
        k.dormer(x, y, 1.05, .8, round_window=True)
    k.roof = 'roof2'
    for x, y, _ in around(5.9, 2.2, 2.1, (-45, 0, 45)):
        k.dormer(x, y, .8, .6, round_window=True)
    k.roof = 'roof'
    for x, y, a in around(-2.5, .35, 2.3, range(0, 360, 20)):
        k.at(x, y, 9.15, a).ball(0, 0, 0, .13, GOLD, sides=6)
    k.at(0, 0)
    for side in (-1, 1):
        x = -2.5+side*3.15
        k.at(0, 0)
        for stack, (dx, dy, n) in enumerate(((0, -8.6, 6), (side*.62, -8.1, 4), (side*.35, -9.15, 3))):
            for i in range(n):
                k.lathe(x+dx, dy, i*.17, [(.38, 0), (.38, .15)], 'paint', ('AF3140', 'F2DCB4', '228577', '29202B')[(i+stack) % 4], 14)
                for j in range(6):
                    a = j*math.pi/3+i*.2
                    k.box(x+dx+math.cos(a)*.36, dy+math.sin(a)*.36, i*.17+.02, .12, .12, .115, 'paint', 'FFEDCF')
        k.at(-2.5+side*2.35, -6.9, 0)
        k.pot(0, 0, .85, paint='753A4D')
    k.at(5.1, -3.2)
    k.lathe(0, 0, 0, [(.5, 0), (.4, .12), (.16, .25), (.16, .7), (1.05, .8)], 'wood', '5A3020')
    k.lathe(0, 0, .8, [(1.08, 0), (1.08, .1), (.98, .12)], 'cloth', '1F7A5C', 18)
    k.ring(0, 0, .9, 1.05, .07, GOLD)
    k.lathe(0, 0, .92, [(.55, 0), (.55, .08), (.42, .1)], 'wood', '6A3A24', 18)
    for i in range(12):
        a = i*math.pi/6
        k.box(math.cos(a)*.45, math.sin(a)*.45, 1.02, .15, .15, .02, 'paint', ('AF3140', '29202B')[i % 2])
    k.lathe(0, 0, 1.0, [(.12, 0), (.05, .12), (.1, .2), (.02, .3)], 'paint', GOLD, 8)
    for i in range(5):
        a = i*math.tau/5+.6
        k.lathe(math.cos(a)*1.55, math.sin(a)*1.55, 0, [(.2, 0), (.06, .06), (.06, .42), (.24, .46), (.24, .56)], 'cloth', 'AF3140', 9)
    for side in (-1, 1):
        k.pennant(-2.5+side*4.4, .35, 7.1, 1.9, ('228577', 'AF3140')[side > 0], 1.1)


def guardhouse(k):
    k.ridge((-5.05, -3.7), (-5.05, 3.9))
    k.chimney(-6.5, 2.0, 2.2, finish='block', paint=k.stone)
    k.dormer(-6.6, -1.4, 1.1, .8)
    k.brackets((1.3, -3.7), (7.0, -3.7), 8.45, step=.5, size=(.24, .45, .42), finish='block', paint='D1C5AC', gutter=False)
    k.brackets((6.95, -3.6), (6.95, 3), 8.45, 'E', .5, (.24, .45, .42), 'block', 'D1C5AC', False)
    k.brackets((-3.1, -3.45), (1.0, -3.45), 5.1, step=.42, size=(.2, .35, .3), finish='block', paint='D1C5AC', gutter=False)
    k.brackets((-7.4, -3.6), (-7.4, 3.8), 2.95, 'W', .7)
    for i in range(6):
        k.at(1.95+i*.88, -3.78, 6.95).shield(.36, ('215097', 'D8DDE2')[i % 2])
    k.on_wall(-3.9, 2.45).hood(1.2)
    k.on_wall(-3.9, .85).flower_box(1.1)
    k.on_wall(-7.0, 2.5).lantern()
    k.at(0, 0)
    z = k.top(5.3, 1.6)[0].z
    k.brazier(5.4, -1.9, z, 1.25)
    k.crate(2.4, -2.1, z, .75)
    k.barrel(3.3, -2.2, z, .9)
    for i in range(7):
        a = i*.9
        k.rod((3.3+math.cos(a)*.14, -2.2+math.sin(a)*.14, z+.7), (3.3+math.cos(a)*.24, -2.2+math.sin(a)*.24, z+1.45), .025, 'wood', k.wood, 4)
        k.box(3.3+math.cos(a)*.24, -2.2+math.sin(a)*.24, z+1.35, .09, .09, .2, 'paint', 'E9E2D2')
    k.at(5.6, 1.6, z, -30)
    k.box(0, 0, 0, 1.0, 1.6, .16, 'wood', k.wood)
    k.box(0, 0, .16, .3, 1.9, .5, 'wood', '855535')
    for side in (-1, 1):
        k.rod((0, -.7, .62), (side*1.05, -.25, .62), .07, 'wood', k.wood, 5, .04)
        k.rod((side*1.05, -.25, .62), (0, .5, .66), .015, 'paint', 'EADFC4', 3)
    k.rod((0, .8, .72), (0, -1.5, .72), .04, 'wood', 'A36F44', 5)
    k.rod((0, -1.5, .72), (0, -1.85, .72), .1, 'paint', 'B9C2C8', 4, .01)
    k.at(0, 0)
    z = k.top(-1, 0)[0].z
    k.at(-1.0, -1.2, z)
    for side in (-1, 1):
        k.box(side*.75, 0, 0, .16, .16, 1.9, 'wood', k.wood)
        k.rod((side*.75, -.5, 0), (side*.75, 0, .9), .05, 'wood', k.wood, 4)
    k.box(0, 0, 1.9, 1.9, .2, .18, 'wood', k.wood)
    k.lathe(0, 0, 1.0, [(.42, 0), (.36, .1), (.26, .5), (.12, .7), (.05, .86)], 'paint', GOLD, 14)
    k.ball(0, 0, .98, .1, IRON)
    k.solid([(-1.15, -.5, 2.08), (1.15, -.5, 2.08), (1.15, .5, 2.08), (-1.15, .5, 2.08), (-1.15, 0, 2.6), (1.15, 0, 2.6)],
            [(0, 1, 2, 3), (0, 1, 5, 4), (2, 3, 4, 5), (0, 3, 4), (1, 2, 5)], 'roof', None)
    k.at(-3.35, -5.0).rack(1.5, False)
    k.at(3.1, -7.4)
    for side in (-1, 1):
        k.rod((side*1.2, -.5, 0), (side*1.2, .5, 1.0), .06, 'wood', k.wood, 5)
        k.rod((side*1.2, .5, 0), (side*1.2, -.5, 1.0), .06, 'wood', k.wood, 5)
    k.rod((-1.4, 0, .5), (1.4, 0, .5), .09, 'wood', '855535')
    for i in range(6):
        x = -1+i*.4
        k.rod((x, .5, .1), (x, -.5, .95), .045, 'wood', '855535', 5, .01)
    k.at(0, 0)
    for x in (-2.6, 1.35):
        k.brazier(x, -7.9)
    k.crate(-7.5, -4.6)
    k.crate(-7.5, -4.6, .75, .5)
    k.barrel(8.0, -3.4)
    k.on_wall(6.4, .2).ivy(.8, 3)


def museum(k):
    k.ridge((0, -5.8), (0, 8.6), step=.6, spikes=True, paint='F0C987')
    marble = 'DFCAAD'

    def urn(x, y, z, size=1, flame=False):
        k.at(x, y, z)
        k.box(0, 0, 0, .55*size, .55*size, .3*size, 'plaster', marble)
        k.lathe(0, 0, .3*size, [(r*size, h*size) for r, h in ((.14, 0), (.09, .1), (.3, .38), (.33, .62), (.38, .66), (.3, .7))], 'plaster', marble, 12)
        if flame:
            k.rod((0, 0, .95*size), (0, 0, 1.6*size), .22*size, 'paint', FLAME, 7, .02)
            k.rod((.08, 0, .95*size), (.05, 0, 1.35*size), .14*size, 'paint', AMBER, 6, .02)
        else:
            k.leaves(0, 0, 1.08*size, .34*size, .34*size, .28*size)
    for side in (-1, 1):
        urn(side*5.0, -6.0, 7.25, .95)
        urn(side*9.1, -3.1, 6.75, .8)
        urn(side*4.95, -7.9, 0, 1.25, True)
        k.brackets((side*9.2, -3.25), (side*5.5, -3.25), 5.65, step=.42, size=(.2, .32, .3), finish='plaster', paint=marble, gutter=False)
        k.ridge((side*9.2, -3.2), (side*7.55, -1.7), paint='E2A582')
        z = k.top(side*6.65, -1.0)[0].z
        for y in (-1.45, 5.55):
            k.at(side*6.65, y, z).finial(0, 0, 0, 1.2)
        k.at(0, 0)
        for y in (-8.3, -9.2, -10.1):
            k.lathe(side*1.85, y, 0, [(.2, 0), (.2, .06), (.05, .12), (.05, .85), (.1, .92), (.03, 1.02)], 'paint', GOLD, 8)
        for y in (-8.3, -9.2):
            k.rod((side*1.85, y, .8), (side*1.85, y-.45, .62), .045, 'cloth', '9C2F3C', 5)
            k.rod((side*1.85, y-.45, .62), (side*1.85, y-.9, .8), .045, 'cloth', '9C2F3C', 5)
        k.at(side*7.4, -7.9).bench(1.9)
        k.on_wall(side*3.4, 5.7).banner(.75, 1.9, ('2F5C7E', '9C2F3C')[side > 0])
        k.on_wall(side*1.35, 3.3).lantern()
    k.at(3.7, -9.4)
    for x, y in ((-.5, 0), (.5, 0), (0, .6)):
        k.rod((x, y, 0), (0, .12, 2.0), .045, 'wood', k.wood, 5)
    k.box(0, -.1, .6, 1.1, .12, .08, 'wood', k.wood)
    k.box(0, -.1, .68, 1.15, .08, .95, 'paint', GOLD, .1)
    k.box(0, -.15, .75, .98, .04, .8, 'paint', '8CC4D9', .09)
    k.plate([(-.48, .76), (.48, .76), (.48, .95), (.2, 1.2), (-.1, 1.0), (-.48, 1.15)], -.19, -.12, 'paint', '5E8C55')
    k.ball(.25, -.1, 1.36, .1, 'FFE08A', sides=8)
    k.at(-3.7, -9.4)
    k.box(0, 0, 0, 1.0, 1.0, .75, 'plaster', marble)
    k.box(0, 0, .75, 1.15, 1.15, .1, 'plaster', marble)
    k.ring(0, 0, 1.5, .5, .15, 'B87A4B', (90, 25), 18)
    k.ball(0, 0, 1.5, .26, 'B87A4B', sides=12)
    k.at(0, 0)


def observatory(k):
    dome_room(k)
    cx, cy = 0, .75
    for x, y, a in around(cx, cy, 6.75, range(-165, 180, 15)):
        if abs(a) > 10:
            k.at(x, y, 3.42, a).plate_side(.26, .55, .42, 'block', '798596')
    k.at(0, 0)
    for a in [math.degrees(FACES)+turn for turn in (-150, -120, -90, -60, -30, 30, 60, 90, 120, 150)]:
        last = None
        for e in range(4, 84, 8):
            r, z = 5.5*math.cos(math.radians(e)), 7.35+5.5*math.sin(math.radians(e))
            if abs(r*math.sin(math.radians(a)-FACES)) < 1.4:
                break
            p = (cx+math.sin(math.radians(a))*r, cy-math.cos(math.radians(a))*r, z)
            if last:
                k.rod(last, p, .06, 'paint', GOLD, 5)
            last = p
    for a in (-75, 50, 95):
        x, y, _ = next(around(cx, cy, 6.15, (a,)))
        k.at(x, y, 4.1, a)
        for i in range(3):
            t = i*math.tau/3
            k.rod((math.cos(t)*.3, math.sin(t)*.3, 0), (0, 0, .85), .03, 'wood', '6A4630', 4)
        k.rod((0, .4, .7), (0, -.55, 1.2), .1, 'paint', '293553', 9, .14)
        k.rod((0, -.45, 1.15), (0, -.6, 1.23), .17, 'paint', GOLD, 9)
        k.rod((0, .4, .7), (0, .3, .76), .12, 'paint', GOLD, 8)
    for a in (22, -22, 67, -67):
        x, y, _ = next(around(cx, cy, 7.3, (a,)))
        k.at(0, 0).lamp_post(x, y, 2.5, 'A9E4F0')
    for side in (-1, 1):
        k.at(side*3.9, -8.3)
        k.lathe(0, 0, 0, [(.62, 0), (.62, .18), (.45, .26), (.34, .8), (.48, .92), (.48, 1.02)], 'block', '798596', 12)
        if side > 0:
            for tilt in ((90, 0), (90, 60), (90, 120), (23, 0)):
                k.ring(0, 0, 1.75, .66, .04, GOLD, tilt)
            k.ball(0, 0, 1.75, .22, '5AA6D6', sides=10)
        else:
            k.lathe(0, 0, 1.02, [(.62, 0), (.62, .07)], 'paint', GOLD, 18)
            k.plate([(-.03, 1.09), (.03, 1.09), (.03, 1.6), (-.03, 1.6)], -.4, .3, 'paint', '293553')
        k.on_wall(side*1.75, 2.6).lantern('A9E4F0')
        k.at(0, 0)
        k.pot(side*2.35, -7.4, .9, paint='405878')
        k.pennant(*list(around(cx, cy, 6.6, (side*33,)))[0][:2], 5.2, 1.9, '354A86', 1.1)
    for x in (2.45, -2.45):
        k.on_wall(x, .85).flower_box(1.2)


def arcane(k):
    cx, cy = -.65, 3.25
    for x, y, _ in around(cx, cy, 4.2, (-38, 0, 38)):
        k.dormer(x, y, 1.25, 1.1, '9BE8F5', True)
    for tx, ty in ((6.2, .15), (-6.45, -2.1)):
        for x, y, _ in around(tx, ty, 2.55, (-55, 0, 55)):
            k.dormer(x, y, .95, .85, '9BE8F5', True)
    k.brackets((-3.1, -1.6), (1.8, -1.6), 8.75, step=.45, size=(.2, .4, .36), finish='block', paint='C8BCD2', gutter=False)
    k.on_wall(-.65, 6.35).balcony(1.9, .8)
    k.at(cx, cy)
    k.ring(0, 0, 15.6, 2.3, .07, GOLD, (14, 20), 32)
    k.ring(0, 0, 15.6, 2.75, .05, '9BE8F5', (-16, 60), 32)
    for i in range(6):
        a = i*math.pi/3+.3
        z = 15.6+.55*math.sin(a+.4)
        k.rod((math.cos(a)*2.45, math.sin(a)*2.45, z-.32), (math.cos(a)*2.45, math.sin(a)*2.45, z), .02, 'paint', '69D8ED', 6, .15)
        k.rod((math.cos(a)*2.45, math.sin(a)*2.45, z), (math.cos(a)*2.45, math.sin(a)*2.45, z+.36), .15, 'paint', '8852BD', 6, .02)
    for x in (-2.75, 1.45):
        k.on_wall(x, 5.7).banner(.8, 1.9, '6A3FA0')
    k.on_wall(-3.0, 2.4).hanging_sign(STAR, GOLD, '46346A', .6)
    k.at(0, 0)
    for x, y, _ in around(-.65, -7.25, 4.75, (-125, -60, 60, 125)):
        k.lathe(x, y, 0, [(.26, 0), (.26, .16), (.14, .26), (.11, 1.2), (.22, 1.32), (.22, 1.42)], 'block', 'C8BCD2', 8)
        k.rod((x, y, 1.55), (x, y, 1.85), .03, 'paint', '69D8ED', 6, .17)
        k.rod((x, y, 1.85), (x, y, 2.35), .17, 'paint', '9BE8F5', 6, .02)
    k.at(5.5, -4.6)
    k.table(1.5, .8, .8)
    k.books(-.4, 0, .8, 4)
    for i, paint in enumerate(('69D8ED', 'E98BB0', 'A6D65E')):
        k.lathe(.1+i*.25, -.05, .8, [(.11, 0), (.12, .14), (.04, .22), (.05, .34)], 'paint', paint, 8)
    k.at(-5.4, -10.9)
    for i in range(3):
        a = i*math.tau/3
        k.box(math.cos(a)*.35, math.sin(a)*.35, 0, .14, .14, .3, 'paint', IRON)
    k.lathe(0, 0, .22, [(.3, 0), (.6, .22), (.64, .5), (.5, .74), (.58, .82), (.46, .82)], 'paint', '3A3448', 14)
    k.lathe(0, 0, .9, [(.47, 0), (.44, .06)], 'paint', '8DF0A0', 14)
    for i in range(5):
        k.ball(math.cos(i*2.3)*.24, math.sin(i*2.3)*.24, 1.0+.12*i, .1-.01*i, 'B9FFC4', sides=6)
    k.at(0, 0)
    for bx, by in ((-9.4, -8.6), (9.2, -7.6), (9.5, 6.4), (-9.9, 5)):
        for i in range(12):
            a, r = i*2.4, .45*math.sqrt(i+1)
            k.ball(bx+math.cos(a)*r, by+math.sin(a)*r, .35, .13, ('C58BE8', 'FFF2CF', '8FD8F2')[i % 3], sides=6)
            if i % 3 == 0:
                k.leaves(bx+math.cos(a)*r, by+math.sin(a)*r, .16, .35, .35, .2)


def spirit(k):
    cx, cy = 0, .8
    k.ridge(*[(x, y) for x, y, _ in around(cx, cy, 7.95, range(70, 291, 5))], paint='D9A648', step=.7)
    for x, y, a in around(cx, cy, 9.6, (-74, 74)):
        k.dormer(x, y, 1.15, .85, 'BFF5E4')
    k.at(0, -11.9)
    for side in (-1, 1):
        k.rod((side*1.75, 0, 0), (side*1.62, 0, 3.2), .17, 'bark', '785039', 8, .13)
        k.lathe(side*1.75, 0, 0, [(.36, 0), (.3, .3), (.2, .34)], 'block', k.stone, 9)
        k.leaves(side*1.6, 0, 3.35, .5, .35, .35)
        k.rod((side*.9, 0, 3.2), (side*.9, 0, 2.75), .015, 'paint', 'D9A648', 3)
        k.ball(side*.9, 0, 2.6, .17, 'BAFFCC', sides=8)
    k.rod((-2.2, 0, 3.15), (2.2, 0, 3.15), .15, 'bark', '785039', 8)
    k.rod((-1.8, 0, 2.7), (1.8, 0, 2.7), .08, 'wood', k.wood, 6)
    k.leaves(-.7, 0, 3.35, .75, .32, .26)
    k.leaves(.6, 0, 3.38, .8, .32, .28)
    k.rod((0, .12, 2.93), (0, -.14, 2.93), .33, 'wood', k.wood, 14)
    k.plate([(0, 2.7), (.16, 2.88), (.12, 3.06), (0, 3.2), (-.12, 3.06), (-.16, 2.88)], -.2, .16, 'paint', 'BAFFCC')
    k.at(0, 0)
    for x, y, top, drop in ((-3.6, -4.2, 9, 3.2), (3.5, -4.4, 9, 2.6), (-5.6, -.6, 9.4, 2.4), (5.8, -.4, 9.4, 3), (-1.6, -5.4, 9, 2.3), (2.0, -5.6, 9, 3)):
        k.rod((x, y, top), (x, y, top-drop), .02, 'paint', 'D9A648', 3)
        k.lathe(x, y, top-drop-.42, [(.08, 0), (.2, .12), (.2, .3), (.06, .42)], 'paint', 'BAFFCC', 8)
        k.lathe(x, y, top-drop-.06, [(.24, 0), (.05, .15)], 'paint', '24695C', 8)
    for i, (x, y) in enumerate(((-2.7, -2.3), (-2.2, -2.8), (2.6, -2.4), (3.1, -1.9), (2.2, -3.0), (-3.2, -1.7), (-6.4, -4.6), (6.6, -4.4), (-8.0, -5.0), (8.1, -5.1))):
        s = .75+.5*(i*.37 % 1)
        k.lathe(x, y, 0, [(.13*s, 0), (.09*s, .5*s)], 'paint', 'F3E6C8', 7)
        k.lathe(x, y, .42*s, [(.42*s, 0), (.38*s, .16*s), (.2*s, .32*s), (.03*s, .37*s)], 'paint', ('D9573F', '4DB6A0', 'E8A24A')[i % 3], 10)
        for j in range(4):
            a = j*1.6+i
            k.ball(x+math.cos(a)*.25*s, y+math.sin(a)*.25*s, .66*s, .055*s, 'FFF6DE', sides=5)
    for i in range(34):
        a = math.radians(200+i*4.2) if i < 17 else math.radians(270+(i-17)*4.2+4)
        x, y = 7.15*math.cos(a), -7.6+3.75*math.sin(a)
        if abs(x) < 1.9 or abs(abs(x)-3.7) < .8:
            continue
        if i % 3:
            k.ball(x, y, .12, .28+.1*(i % 2), ('8F8071', 'A39584')[i % 2], 'block', 7, .7)
        else:
            for j in range(4):
                dx, dy = .12*math.cos(j*1.7), .12*math.sin(j*1.7)
                k.rod((x+dx, y+dy, 0), (x+dx*2.4, y+dy*2.4, .95+.2*(j % 2)), .035, 'paint', '6FA04A', 4, .008)
                k.rod((x+dx*2.1, y+dy*2.1, .85), (x+dx*2.4, y+dy*2.4, 1.15), .05, 'paint', '7A5230', 5)
    for side in (-1, 1):
        k.at(side*5.0, -5.0).bench(1.5)
    k.at(0, 0)


def plaza(k):
    lamps = [(-6, -6), (6, -6), (6, 6), (-6, 6)]
    paints = ('D9573F', 'FFF2CF', 'E5B94E', '4DA6A0')
    for a, b in zip(lamps, lamps[1:]+lamps[:1]):
        k.bunting((*a, 3.75), (*b, 3.75), paints, .75)
    k.at(0, 0)
    for x, y, a in around(0, 0, 3.75, range(0, 360, 45)):
        z = k.top(x, y)[0].z
        k.lathe(x, y, z, [(.24, 0), (.24, .1), (.12, .16), (.26, .4), (.3, .52), (.2, .52)], 'plaster', 'EDDBB8', 10)
        if a % 90:
            k.leaves(x, y, z+.6, .26, .26, .2)
            for i in range(4):
                k.ball(x+math.cos(i*1.57)*.17, y+math.sin(i*1.57)*.17, z+.78, .07, FLOWERS[i], sides=5)
        else:
            k.ball(x, y, z+.66, .2, 'BF7F37', sides=10)
    for x, y, a in around(0, 0, 4.12, range(0, 360, 30)):
        k.at(x, y, .34, a)
        k.box(0, .05, 0, .5, .1, .42, 'plaster', 'EDDBB8')
        k.rod((0, .02, .21), (0, -.08, .21), .12, 'paint', 'BF7F37', 8)
    k.at(0, 0)
    for x, y, a in around(0, 0, 7.75, (14, 42, 98, 132, 188, 222, 278, 312)):
        k.pot(x, y, .8)
    for cx in (-8.35, 8.35):
        for cy in (-8.35, 8.35):
            for i in range(14):
                a = i*math.tau/14
                k.ball(cx+math.cos(a)*1.25, cy+math.sin(a)*1.25, 1.12, .12, FLOWERS[i % 4], sides=6)
    for i, (x, y) in enumerate(((-2.2, -5.6), (-1.7, -6.1), (-2.7, -6.2), (3.1, -5.1), (3.6, -5.6), (5.2, -1.2), (-5.3, 1.6), (1.4, -6.6))):
        k.at(x, y, .02, i*67)
        k.solid([(0, -.2, .16), (.1, 0, .12), (-.1, 0, .12), (0, 0, .26), (0, .28, .16), (0, .02, .05)],
                [(0, 1, 3), (0, 3, 2), (0, 2, 5), (0, 5, 1), (4, 3, 1), (4, 2, 3), (4, 5, 2), (4, 1, 5)], 'paint', ('8B93A0', 'EDE6DA')[i % 2])
        k.ball(0, -.2, .28, .07, ('6C7583', 'EDE6DA')[i % 2], sides=6)
        k.rod((0, -.25, .28), (0, -.35, .26), .025, 'paint', 'E5A84E', 4, .005)
    k.at(0, 0)
    for x in (-1.9, 1.9):
        for y in (-10.2, 10.2):
            k.lathe(x, y, 0, [(.32, 0), (.32, .14), (.22, .22), (.22, .85), (.32, .95), (.32, 1.05)], 'plaster', 'EDDBB8', 10)
            k.ball(x, y, 1.27, .24, 'BF7F37', sides=10)
    k.at(-4.3, -8.9, 0, 18)
    k.box(0, 0, .55, 1.5, .8, .12, 'wood', k.wood)
    for side in (-1, 1):
        k.rod((side*.55, -.5, .38), (side*.55, -.42, .38), .38, 'wood', k.wood, 14)
        k.rod((side*.55, .42, .38), (side*.55, .5, .38), .38, 'wood', k.wood, 14)
        k.rod((side*.7, 0, .6), (side*.7, 0, 2.0), .035, 'wood', k.wood, 5)
    for i in range(5):
        k.box(-.72+i*.36, 0, 2.0, .36, 1.2, .07, 'cloth', ('D9573F', 'FFF2CF')[i % 2])
        k.leaves(-.6+i*.3, 0, .82, .17, .3, .18)
        for j in (-.2, .2):
            k.ball(-.6+i*.3, j, 1.03, .11, FLOWERS[(i+(j > 0)) % 4], sides=6)


def arena(k):
    rx, ry = 10.72, 9.0
    blue, red = '2A5067', 'C23828'
    for i in range(32):
        a = (i+.5)*math.tau/32
        x, y = math.sin(a)*rx, -math.cos(a)*ry
        turn = math.degrees(math.atan2(math.sin(a)*ry, math.cos(a)*rx))
        if k.top(x*.985, y*.985)[0].z > 5.2:
            continue
        k.at(x*.985, y*.985, 4.55, turn)
        k.box(0, 0, 0, .42, .42, .5, 'block', 'E9D0A1')
        k.box(0, 0, .5, .52, .52, .1, 'block', 'D6B68D')
        k.ball(0, 0, .73, .15, GOLD, sides=8)
    k.at(0, 0)
    for i in range(24):
        a = (i+.5)*math.tau/24
        x, y = math.sin(a), -math.cos(a)
        turn = math.degrees(math.atan2(x*ry, -y*rx))
        if abs(x) < .3 or abs(y) < .2:
            continue
        hit = k.surface.ray_cast(Vector((x*20, y*20*ry/rx, 3.35)), Vector((-x, -y*ry/rx, 0)))[0]
        k.at(hit.x, hit.y, 3.35, turn).shield(.36, blue if x < 0 else red)
    k.at(0, 0)
    for side, paint in ((-1, blue), (1, red)):
        k.lathe(side*2.45, -10.75, 0, [(.42, 0), (.42, .25), (.3, .34), (.26, 1.5), (.4, 1.62), (.4, 1.75)], 'block', 'D6B68D', 12)
        k.brazier(side*2.45, -10.75, 1.45, .95)
        k.at(side*3.9, -10.55, 0, side*14)
        k.rack(1.7)
        k.at(side*3.5, 2.4, 0, side*-50).rack(1.6)
        k.at(side*2.9, -2.6, 0)
        k.rod((0, 0, 0), (0, 0, 1.6), .1, 'wood', k.wood)
        k.rod((-.6, 0, 1.15), (.6, 0, 1.15), .07, 'wood', k.wood)
        k.lathe(0, 0, .6, [(.2, 0), (.3, .3), (.24, .72)], 'cloth', 'D9B27A', 9)
        k.ball(0, 0, 1.62, .2, 'D9B27A', 'cloth')
        k.rod((0, -.24, 1.0), (0, -.32, 1.0), .22, 'paint', paint, 10)
        k.bunting((side*1.75, -8.95, 6.2), (side*4.0, -8.05, 6.5), (paint, 'E9D0A1'), .35)
        k.bunting((side*4.0, -8.05, 6.5), (side*9.5, -3.4, 6.5), (paint, 'E9D0A1'), .7)
        k.at(0, 0)
        k.rod((side*1.75, -8.95, 4.5), (side*1.75, -8.95, 6.35), .06, 'wood', k.wood)
        k.ball(side*1.75, -8.95, 6.4, .12, GOLD)
        for i in range(3):
            k.crate(side*(5.3+.8*i), -9.75+.33*i, size=.65)
        k.barrel(side*7.9, -8.6)
    # Presiding seat over the north passage.
    k.at(0, 7.35, 4.5)
    k.box(0, .1, -.3, 2.3, 1.9, .3, 'wood', k.wood)
    for i in (-1, 1):
        for j in (-1, 1):
            k.rod((i*1.02, .1+j*.8, 0), (i*1.02, .1+j*.8, 2.1+.25*(j > 0)), .07, 'wood', k.wood)
            k.ball(i*1.02, .1+j*.8, 2.25+.25*(j > 0), .12, GOLD)
        for y in (-.45, 0, .45):
            k.rod((i*1.02, .1+y, 0), (i*1.02, .1+y, .55), .035, 'wood', k.wood, 4)
    for i in range(6):
        paint = blue if i < 3 else red
        x = -1.15+i*.46
        k.solid([(x, -.95, 2.05), (x+.46, -.95, 2.05), (x+.46, 1.1, 2.35), (x, 1.1, 2.35), (x, -.95, 2.11), (x+.46, -.95, 2.11), (x+.46, 1.1, 2.41), (x, 1.1, 2.41)],
                [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (1, 2, 6, 5), (0, 3, 7, 4)], 'cloth', paint if i % 2 == 0 else 'E9D0A1')
        k.plate([(x, 2.08), (x+.46, 2.08), (x+.46, 1.88), (x+.23, 1.74), (x, 1.88)], -.98, -.93, 'cloth', paint if i % 2 == 0 else 'E9D0A1')
    k.rod((-1.02, -.7, .58), (1.02, -.7, .58), .06, 'paint', GOLD, 5)
    for i in range(9):
        k.rod((-1.02+i*.255, -.7, 0), (-1.02+i*.255, -.7, .58), .035, 'wood', k.wood, 4)
    k.box(0, .35, 0, .8, .6, .5, 'cloth', '7A2430')
    k.plate([(-.42, 0), (.42, 0), (.42, 1.2), (0, 1.55), (-.42, 1.2)], .62, .74, 'paint', GOLD)
    k.plate([(-.32, .5), (.32, .5), (.32, 1.12), (0, 1.38), (-.32, 1.12)], .57, .63, 'cloth', '7A2430')


DETAILS = {
    'ArcaneAcademy_Lv5': (arcane, dict(wood='825032', stone='C8BCD2', wall=('plaster', 'EBDFCF'))),
    'Arena': (arena, dict(wood='734327', stone='D6B68D')),
    'Bank': (bank, dict(wood='563820', stone='8696A3', wall=('block', 'A8B1B1'))),
    'Blacksmith': (blacksmith, dict(wood='4A2D23', stone='7B6D5D', wall=('plaster', 'B79D72'))),
    'Casino': (casino, dict(wood='412B38', stone='84706B', wall=('plaster', '753A4D'))),
    'Church': (church, dict(wood='573829', stone='E1CDA8', wall=('plaster', 'F3E4C8'))),
    'Clinic': (clinic, dict(wood='573829', stone='BEA58A', wall=('plaster', 'FFEBCE'))),
    'Guardhouse': (guardhouse, dict(wood='593E2D', stone='A7A091', wall=('plaster', 'DBB783'))),
    'Library': (library, dict(wood='553728', stone='BAA68A', wall=('plaster', 'DAC294'))),
    'Museum': (museum, dict(wood='553728', stone='BAA68A', wall=('plaster', 'E2A582'))),
    'Observatory': (observatory, dict(wood='293553', stone='798596', wall=('block', '5D6C80'))),
    'Plaza': (plaza, dict(wood='8E5733', stone='EDDBB8')),
    'SpiritAcademy_Lv5': (spirit, dict(wood='4C392A', stone='8F8071', wall=('plaster', 'EBD9B3'))),
    'Tavern': (tavern, dict(wood='542B20', stone='AF8F72', wall=('plaster', 'F5DFA9'))),
    'WarriorAcademy_Lv5': (warrior, dict(wood='4A3028', stone='8F8071', wall=('plaster', 'F0D1A0'))),
}
