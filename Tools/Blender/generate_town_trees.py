"""Generate the five town trees: chunky overlapping leaves over rounded crowns, one painted texture for all.

`-- --exterior` instead writes the light and far versions and a bush, for the woods outside the walls and
for the town trees when the camera is zoomed out. The full town trees are left alone.
"""

import math
from pathlib import Path
import random
import sys

import bpy
import numpy as np
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / 'Art/TownTrees/TownTrees.blend'
EXTERIOR = ROOT / 'Assets/Models/Kingdom/Exterior/ExteriorTrees.fbx'
TEXTURE = ROOT / 'Assets/Models/Kingdom/CityV2/Textures/TownTree_BaseColor.png'
CELLS, PIXELS = 8, 128
TONES = 8
UP = Vector((0, 0, 1))

# Shadow, body and sunlit leaf colours; one texture row per species.
LEAVES = {
    'Oak': ('355231', '597e40', '89a052'),
    'Fir': ('253f2e', '3e6341', '688652'),
    'Willow': ('4b6232', '778e48', 'aeb664'),
    'Birch': ('496a35', '759749', 'b1be5e'),
    'Maple': ('315334', '4b7543', '7e9a4f'),
}
BARKS = {'Brown_Bark': ('4d3524', '70503a', '8f6a4b'), 'Birch_Bark': ('b3a78f', 'd8cfb8', 'ece5d2')}
ROWS = {name: i for i, name in enumerate((*LEAVES, *BARKS))}
ROWS['Bush'] = ROWS['Oak']

# The town plan was laid out around these outer dimensions (min xyz, max xyz in metres).
BOUNDS = {
    'Oak': ((-2.688833, -2.308295, 0), (2.714266, 2.402879, 6.129112)),
    'Fir': ((-2.097895, -1.965253, 0), (2.060373, 1.775029, 7.564909)),
    'Willow': ((-2.231074, -2.115705, 0), (2.721121, 2.457461, 5.719683)),
    'Birch': ((-1.763126, -1.460333, 0), (1.905733, 1.640672, 7.245986)),
    'Maple': ((-3.161506, -2.054897, 0), (3.070741, 2.683364, 5.624341)),
    'Bush': ((-1.5, -1.3, 0), (1.5, 1.3, 1.5)),
}


def rgb(code):
    return np.array([int(code[i:i+2], 16)/255 for i in (0, 2, 4)])


def ramp(colors, t):
    shade, body, sun = map(rgb, colors)
    t = np.clip(t, 0, 1)[..., None]
    return np.where(t < .5, shade+(body-shade)*t*2, body+(sun-body)*(t*2-1))


def paint_texture():
    size = CELLS*PIXELS
    image = np.ones((size, size, 4), np.float32)
    v, u = np.mgrid[0:PIXELS, 0:PIXELS]/(PIXELS-1)
    side = np.abs(u-.5)*2
    vein = np.clip(1-side/.07, 0, 1)*(v < .9)
    ribs = np.clip(1-np.abs(((v-side*.35)*5) % 1-.5)/.12, 0, 1)*(side > .08)
    for name, colors in LEAVES.items():
        for tone in range(TONES):
            t = tone/(TONES-1)+(v-.55)*.2+np.where(u < .5, .035, -.035)+vein*.1-ribs*.04
            row, column = ROWS[name]*PIXELS, tone*PIXELS
            image[row:row+PIXELS, column:column+PIXELS, :3] = ramp(colors, t)
    v, u = np.mgrid[0:PIXELS, 0:size]
    u, v = u/size*math.tau, v/PIXELS
    for name, colors in BARKS.items():
        row = ROWS[name]*PIXELS
        if name == 'Brown_Bark':
            grain = np.sin(u*9+np.sin(v*5+u*2)*.9)
            t = .5+.22*np.sign(grain)*np.abs(grain)**.5+.1*np.sin(u*4+v*3)
        else:
            t = .72+.12*np.sin(u*3+v*4)
        band = ramp(colors, t)
        if name == 'Birch_Bark':
            rng = random.Random(4)
            for _ in range(26):
                x, y = rng.uniform(0, math.tau), rng.uniform(.06, .94)
                w, h = rng.uniform(.12, .42), rng.uniform(.016, .034)
                away = np.abs((u-x+math.pi) % math.tau-math.pi)/w
                band[(away**2+((v-y)/h)**2) < 1] = rgb('5b5044')
        image[row:row+PIXELS, :, :3] = band
    picture = bpy.data.images.new('TownTree_BaseColor', size, size)
    picture.pixels.foreach_set(image.ravel())
    picture.filepath_raw, picture.file_format = str(TEXTURE), 'PNG'
    picture.save()
    bpy.data.images.remove(picture)


def make_material():
    material = bpy.data.materials.new('Town_Tree_Paint')
    material.use_nodes = True
    shader = next(n for n in material.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    shader.inputs['Roughness'].default_value = .92
    texture = material.node_tree.nodes.new('ShaderNodeTexImage')
    texture.image = bpy.data.images.load(str(TEXTURE))
    material.node_tree.links.new(texture.outputs['Color'], shader.inputs['Base Color'])
    return material


class Tree:
    def __init__(self, name, seed, light=False, far=False):
        self.name, self.rng, self.light, self.far = name, random.Random(seed), light or far, far
        self.vertices, self.normals, self.faces, self.uvs = [], [], [], []

    def add(self, points, normals, faces, uvs):
        start = len(self.vertices)
        self.vertices.extend(points)
        self.normals.extend(n.normalized() for n in normals)
        self.uvs.extend(uvs)
        self.faces.extend(tuple(start+i for i in f) for f in faces)

    def cell(self, tone, u, v):
        tone = min(TONES-1, max(0, round(tone*(TONES-1))))
        return (tone+.08+.84*u)/CELLS, (ROWS[self.name]+.08+.84*v)/CELLS

    def tube(self, points, radii, bark='Brown_Bark', sides=12, flare=0):
        if self.light:
            sides = 5
        if self.far:
            points, radii, sides, flare = (points[0], points[-1]), (radii[1], radii[-1]), 3, 0
        rings, normals, uvs = [], [], []
        for i, (point, radius) in enumerate(zip(points, radii)):
            axis = (points[min(i+1, len(points)-1)]-points[max(i-1, 0)]).normalized()
            across = axis.cross(Vector((0, 1, 0))).normalized()
            other = axis.cross(across)
            for k in range(sides+1):
                a = k*math.tau/sides
                ray = across*math.cos(a)+other*math.sin(a)
                root = 1+flare*max(0, math.cos(a*5))*max(0, 1-i/2)
                rings.append(point+ray*radius*root)
                normals.append(ray)
                uvs.append((k/sides, (ROWS[bark]+.06+.88*i/(len(points)-1))/CELLS))
        w = sides+1
        faces = [(r*w+k, r*w+k+1, (r+1)*w+k+1, (r+1)*w+k) for r in range(len(points)-1) for k in range(sides)]
        self.add(rings, normals, faces, uvs)

    def leaf(self, base, along, normal, length, width, tone, lift=.25, soft=.8):
        """One thick leaf: raised midrib, rounded shoulders and a pointed tip bent away from the crown."""
        along = (along-normal*along.dot(normal)).normalized()
        across = along.cross(normal).normalized()
        outline = [(0, 0, 0), (.26, -.40, .02), (.62, -.46, .10), (1, 0, .02), (.62, .46, .10), (.26, .40, .02)]
        if self.light:
            outline = [(0, 0, 0), (.5, -.48, .06), (1, 0, .02), (.5, .48, .06)]
        sides = len(outline)
        points = [base+along*length*a+across*width*b+normal*length*(h+a*lift-.05) for a, b, h in outline]
        points.append(base+along*length*.48+normal*length*(.17+.48*lift-.05))
        if self.far:
            points.pop()
        tilt = (normal-along*lift).normalized()
        normals = [tilt*(1-soft)+normal*soft+across*b*.45 for _, b, _ in outline]+[normal]
        uvs = [self.cell(tone, .5+b, a) for a, b, _ in outline]+[self.cell(tone, .5, .48)]
        faces = [((i+1) % sides, i, sides) for i in range(sides)]
        if self.far:
            normals, uvs, faces = normals[:-1], uvs[:-1], [(0, 2, 1), (0, 3, 2)]
        self.add(points, normals, faces, uvs)

    def blob(self, center, radii, tone=.12, segments=12, rings=7):
        """Dark rounded core that closes the gaps between leaves."""
        if self.light:
            segments, rings = (5, 2) if self.far else (7, 3)
        points, normals, uvs = [], [], []
        for r in range(rings+1):
            b = -math.pi/2+math.pi*r/rings
            for k in range(segments+1):
                a = k*math.tau/segments
                ray = Vector((math.cos(b)*math.cos(a), math.cos(b)*math.sin(a), math.sin(b)))
                points.append(center+Vector(ray[i]*radii[i] for i in range(3)))
                normals.append(Vector(ray[i]/radii[i] for i in range(3)))
                uvs.append(self.cell(tone, k/segments, .5))
        w = segments+1
        self.add(points, normals, [(r*w+k, r*w+k+1, (r+1)*w+k+1, (r+1)*w+k)
                                   for r in range(rings) for k in range(segments)], uvs)

    def crown(self, blobs, spacing, length, width, lift=.25):
        """Shingle each rounded mass with leaves that run down and outward from the crown."""
        if self.light:
            spacing, length, width = spacing*2.05, length*1.65, width*2
        if self.far:
            spacing, length, width = spacing*1.3, length*1.2, width*1.35
        blobs = [(Vector(c), Vector(r)) for c, r in blobs]
        low = min(c.z-r.z for c, r in blobs)
        high = max(c.z+r.z for c, r in blobs)
        middle = sum((c for c, _ in blobs), Vector())/len(blobs)
        for index, (center, radii) in enumerate(blobs):
            self.blob(center, radii*.95)
            area = 4*math.pi*((radii.x*radii.y)**1.6/3+(radii.x*radii.z)**1.6/3+(radii.y*radii.z)**1.6/3)**(1/1.6)
            count = round(area/spacing**2)
            for i in range(count):
                z = 1-2*(i+.5)/count
                a = i*2.399963+index
                ray = Vector((math.sqrt(1-z*z)*math.cos(a), math.sqrt(1-z*z)*math.sin(a), z))
                point = center+Vector(ray[k]*radii[k] for k in range(3))
                normal = Vector(ray[k]/radii[k] for k in range(3)).normalized()
                if normal.z < (-.1 if self.light else -.6) or any(sum(((point-c)[k]/(r[k]*.93))**2 for k in range(3)) < 1
                                         for j, (c, r) in enumerate(blobs) if j != index):
                    continue
                outward = Vector((point.x-middle.x, point.y-middle.y, 0))
                along = -UP*.8+outward*.25+Vector((ray.x, ray.y, 0))*.3
                along += Vector((self.rng.uniform(-.3, .3), self.rng.uniform(-.3, .3), 0))
                along = (along-normal*along.dot(normal)).normalized()
                height = (point.z-low)/(high-low)
                tone = .08+.42*height+.32*max(0, normal.z)+self.rng.uniform(-.13, .13)
                size = self.rng.uniform(.85, 1.15)
                self.leaf(point-along*length*.42, along, normal, length*size, width*size, tone, lift)

    def mesh(self, name, material, points=None):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(points or self.vertices, [], self.faces)
        mesh.materials.append(material)
        layer = mesh.uv_layers.new(name='UVMap')
        for loop, entry in zip(mesh.loops, layer.data):
            entry.uv = self.uvs[loop.vertex_index]
        mesh.shade_smooth()
        mesh.normals_split_custom_set_from_vertices(self.normals)
        mesh.calc_loop_triangles()
        return mesh

    def finish(self, material):
        low = [min(v[i] for v in self.vertices) for i in range(3)]
        high = [max(v[i] for v in self.vertices) for i in range(3)]
        goal_low, goal_high = BOUNDS[self.name]
        # Scale both sides of the trunk separately so it stays on the origin.
        ratio = [((goal_low[i]/low[i]) if i < 2 else 1, goal_high[i]/high[i]) for i in range(3)]
        points = [[v[i]*ratio[i][v[i] > 0] for i in range(3)] for v in self.vertices]
        mesh = self.mesh(self.name+(' Far' if self.far else ''), material, points)
        obj = bpy.data.objects.new(mesh.name, mesh)
        collection = bpy.data.collections.new(self.name)
        bpy.context.scene.collection.children.link(collection)
        collection.objects.link(obj)
        print(mesh.name, 'triangles', len(mesh.loop_triangles), 'scale', [[round(n, 2) for n in r] for r in ratio])
        return obj


def path(*points):
    return [Vector(p) for p in points]


def oak(t):
    t.tube(path((0, 0, 0), (.02, 0, .35), (.05, .02, 1.1), (0, 0, 2.1), (0, 0, 3.0)), (.46, .33, .27, .25, .2), flare=.35)
    for x, y, z in ((1.3, .3, 3.1), (-1.25, .2, 3.0), (.1, -1.1, 3.0)):
        t.tube(path((0, 0, 1.7), (x*.5, y*.5, 2.3), (x, y, z)), (.19, .15, .1), sides=8)
    t.crown([((0, .05, 4.5), (1.75, 1.6, 1.4)), ((1.45, .35, 3.6), (1.15, 1.1, 1.0)),
             ((-1.45, .3, 3.65), (1.15, 1.1, 1.05)), ((.35, -1.15, 3.5), (1.15, 1.05, 1.0)),
             ((-.2, 1.25, 3.65), (1.2, 1.05, 1.0))], .56, .86, .74)


def birch(t):
    t.tube(path((0, 0, 0), (.0, 0, .3), (.08, .02, 1.6), (.02, 0, 3.3), (.05, 0, 5.4)), (.29, .2, .17, .14, .08), 'Birch_Bark', flare=.25)
    for x, y, a, b in ((.75, .2, 2.6, 3.7), (-.75, .1, 3.0, 4.2), (.1, -.7, 3.2, 4.3)):
        t.tube(path((.04, 0, a), (x*.55, y*.55, a+.55), (x, y, b)), (.1, .08, .05), 'Birch_Bark', sides=7)
    t.crown([((.05, .05, 6.0), (.95, .9, 1.15)), ((.7, .25, 4.7), (.95, .9, .95)),
             ((-.72, .15, 5.05), (.9, .85, .95)), ((.02, -.6, 4.4), (.95, .8, .9))], .46, .68, .56)


def maple(t):
    t.tube(path((0, 0, 0), (0, 0, .35), (-.05, 0, 1.0), (0, 0, 1.9), (0, 0, 3.6)), (.44, .31, .26, .22, .12), flare=.35)
    for x, y, z in ((1.7, .3, 2.7), (-1.7, .1, 3.1), (.2, 1.4, 2.8), (.2, -1.2, 2.8)):
        t.tube(path((0, 0, 1.4), (x*.5, y*.5, 2.1), (x, y, z)), (.18, .14, .09), sides=8)
    t.crown([((0, .2, 4.6), (1.5, 1.3, .95)), ((1.75, .4, 3.2), (1.35, 1.2, .82)),
             ((-1.75, .2, 3.55), (1.35, 1.2, .85)), ((.25, 1.5, 3.4), (1.3, 1.1, .8)),
             ((.1, -1.0, 3.1), (1.4, 1.05, .8))], .6, .9, .92, lift=.18)


def fir(t):
    t.tube(path((0, 0, 0), (0, 0, .3), (0, 0, 1.4), (0, 0, 3)), (.36, .27, .22, .18), flare=.3)
    tiers = 4 if t.far else 5 if t.light else 6
    for tier in range(tiers):
        s = tier/(tiers-1)
        bottom, radius, height = .95+4.75*s**.93, 1.9*(1-s)**.9+.5, 2.0-.4*s
        sides = 7 if t.far else 14
        points = [Vector((0, 0, bottom+height))]+[
            Vector((math.cos(k*math.tau/sides)*radius*.8, math.sin(k*math.tau/sides)*radius*.8, bottom+.2)) for k in range(sides)]
        t.add(points, [UP]+[p-Vector((0, 0, p.z-.6)) for p in points[1:]],
              [(0, k+1, (k+1) % sides+1) for k in range(sides)], [t.cell(.05, .5, .5)]*(sides+1))
        rows = ((.62, 1, 0), (.4, .85, .1), (.18, .7, .2))
        for row, (at, size, lighter) in enumerate(rows[:1] if t.far else rows[:2] if t.light else rows):
            count = max(6, round((14-1.3*tier)*(1 if row == 0 else .7)*(.7 if t.light else 1)))
            for k in range(count):
                a = (k+.5*row+.37*tier)*math.tau/count+t.rng.uniform(-.06, .06)
                out = Vector((math.cos(a), math.sin(a), 0))
                normal = (out*height*.62+UP*radius*.8).normalized()
                base = out*radius*(at-.22)+UP*(bottom+height*(1-at)*.85)
                length = (radius*.52+.42)*size*t.rng.uniform(.92, 1.1)
                tone = .22+.3*s+lighter+t.rng.uniform(-.1, .1)
                t.leaf(base, out-UP*.85, normal, length, max(.45, radius*(at+.12)*8.6/count), tone, lift=.16, soft=.72)
    for k in range(5):
        a = k*math.tau/5
        out = Vector((math.cos(a), math.sin(a), 0))
        t.leaf(UP*7.45, out*.3-UP, (out+UP*.3).normalized(), .75, .42, .85, lift=.12)


def willow(t):
    t.tube(path((0, 0, 0), (.02, 0, .35), (.12, .03, 1.2), (.02, 0, 2.3), (0, 0, 3.6)), (.46, .33, .27, .24, .15), flare=.35)
    for x, y in ((1.2, .3), (-1.1, .3), (.1, -1.1), (.2, 1.1)):
        t.tube(path((.05, 0, 1.9), (x*.5, y*.5, 2.8), (x, y, 3.5)), (.18, .14, .09), sides=8)
    t.crown([((0, 0, 4.35), (1.45, 1.35, 1.1)), ((1.0, .35, 3.9), (1.05, 1.05, .9)),
             ((-1.0, .2, 3.95), (1.0, 1.0, .9)), ((.1, -.95, 3.85), (1.0, .9, .85)),
             ((.1, 1.0, 3.9), (1.0, .9, .85))], .58, .85, .58)
    # Hanging curtains: overlapping long leaves that narrow toward the tip, in an outer and an inner layer.
    strands = 8 if t.far else 10 if t.light else 24
    for k in range(strands):
        a = k*math.tau/strands+t.rng.uniform(-.05, .05)
        out = Vector((math.cos(a), math.sin(a), 0))
        inner = k % 2
        radius = 1.78-.22*inner+.1*math.cos(a*3)
        count = t.rng.choice((4, 5, 5) if inner else (3, 4, 5))
        for step in range(count):
            fall = step/(count-1)
            tone = .6-.32*fall-.14*inner+t.rng.uniform(-.06, .06)
            t.leaf(out*(radius+.16*math.sin(fall*2.2))+UP*(3.85-.56*step), -UP+out*.05, out,
                   1.12, (.66-.3*fall)*24/strands, tone, lift=.04, soft=.75)


def bush(t):
    t.crown([((0, 0, .6), (.95, .85, .8)), ((.8, .25, .45), (.7, .65, .6)), ((-.7, .3, .5), (.7, .7, .65)),
             ((.1, -.6, .4), (.8, .6, .55))], .5, .7, .6)


BUILDERS = {'Oak': (oak, 11), 'Fir': (fir, 22), 'Willow': (willow, 33), 'Birch': (birch, 44), 'Maple': (maple, 55)}


def preview(objects, output):
    scene = bpy.context.scene
    for i, obj in enumerate(objects):
        obj.location.x = (i-2)*6.6
    ground = bpy.data.meshes.new('ground')
    ground.from_pydata([(-60, -60, 0), (60, -60, 0), (60, 60, 0), (-60, 60, 0)], [], [(0, 1, 2, 3)])
    ground.materials.append(bpy.data.materials.new('soil'))
    ground.materials[0].diffuse_color = (.2, .13, .07, 1)
    ground.materials[0].use_nodes = True
    ground.materials[0].node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.16, .1, .05, 1)
    scene.collection.objects.link(bpy.data.objects.new('ground', ground))
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy, sun.rotation_euler = 3.5, (.75, .25, -.5)
    scene.collection.objects.link(sun)
    scene.world = scene.world or bpy.data.worlds.new('World')
    scene.world.use_nodes = True
    scene.world.node_tree.nodes['Background'].inputs[0].default_value = (.55, .62, .7, 1)
    camera = bpy.data.objects.new('camera', bpy.data.cameras.new('camera'))
    camera.data.type, camera.data.ortho_scale = 'ORTHO', 34
    scene.collection.objects.link(camera)
    scene.camera = camera
    scene.view_settings.view_transform = 'Standard'
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x, scene.render.resolution_y = 2400, 900
    for suffix, pitch in (('high', 41), ('low', 8)):
        a = math.radians(pitch)
        camera.location = Vector((0, -50*math.cos(a), 50*math.sin(a)+2.8))
        camera.rotation_euler = (math.pi/2-a, 0, 0)
        scene.render.filepath = f'{output}_{suffix}.png'
        bpy.ops.render.render(write_still=True)


def export_exterior():
    material = make_material()
    for name, (build, seed) in {**BUILDERS, 'Bush': (bush, 66)}.items():
        for far in (False, True):
            tree = Tree(name, seed, light=True, far=far)
            build(tree)
            tree.finish(material)
    EXTERIOR.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(EXTERIOR), object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, apply_scale_options='FBX_SCALE_UNITS', bake_anim=False)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if '--exterior' in sys.argv:
        export_exterior()
        if '--preview' in sys.argv:
            preview(list(bpy.context.scene.objects), sys.argv[sys.argv.index('--preview')+1])
        return
    paint_texture()
    material = make_material()
    objects = []
    for name, (build, seed) in BUILDERS.items():
        tree = Tree(name, seed)
        build(tree)
        objects.append(tree.finish(material))
    SOURCE.parent.mkdir(parents=True, exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE), compress=True)
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_mainfile(compress=True)
    if '--preview' in sys.argv:
        preview(objects, sys.argv[sys.argv.index('--preview')+1])


if __name__ == '__main__':
    main()
