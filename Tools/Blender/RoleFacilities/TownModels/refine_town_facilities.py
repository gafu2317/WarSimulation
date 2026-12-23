"""Give the imported role facilities the finish of the houses and the castle.

Run after import_medieval_town_15.py. Round parts get smooth outlines while corners stay crisp, the plain
paints become the hand-painted town textures in the same colours, faceted crowns become town-tree leaves, and
facility_details.py adds the fittings. facility_repairs.py corrects single parts of the originals first.
`-- <source dir> <output dir> [names]` refines copies instead of the TownModels in place.
"""

from collections import defaultdict
import math
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[4]
MODELS = ROOT / 'Art/RoleFacilities/TownModels'
sys.path[:0] = [str(Path(__file__).parent), str(ROOT / 'Tools/Blender'), str(ROOT / 'Tools/Blender/RoleFacilities/ConceptModels')]
from generate_town_trees import Tree, make_material
from facility_details import DETAILS, Kit
from facility_repairs import repaint, repair
from materials import linear_color, surface
from roof_tiles import RoofTiles, build_tile_material

UP = Vector((0, 0, 1))
SMOOTH = math.radians(50)

# Texture, metres per repeat, relief, and the mean tone of the texture, which keeps the painted colour on average.
FINISH = {
    'wood': ('Oak', 1.3, .3, .19), 'block': ('Rock', 2.2, .25, .29), 'masonry': ('Limestone', 2.4, .35, .83),
    'plaster': ('Plaster', 2.5, 0, .94), 'cloth': ('Linen', 1.2, 0, .89), 'brick': ('Brick', 1.6, .3, .17),
    'bark': ('Bark', 1.6, .4, .05), 'hedge': ('Foliage', 1.6, .4, .30),
}

# Which paints are which material. `part:paint` limits an entry to the objects whose name contains the part.
PAINTS = {
    'ArcaneAcademy_Lv5': dict(
        roof='amethyst:46346A amethyst:6944A1 amethyst:8852BD', plaster='EBDFCF C8BCD2',
        block='776C8A 352855 46346A C4B39B', wood='825032 AB7040 4A3028', leaf='466534 729345'),
    'Arena': dict(
        cloth='Canopy:2A5067 Canopy:C23828 Canopy:E9D0A1 banners:2A5067 banners:C23828 pennants:2A5067 pennants:C23828',
        wood='734327 9F633B Grandstand:2A5067 Grandstand:385873 Grandstand:46748A Grandstand:59889F '
             'Grandstand:703B30 Grandstand:A0462E Grandstand:BC5538 Grandstand:CF7445',
        block='D6B68D B89570 625A54 E9D0A1 7D7163', plaster='D8A96B B7824E 2A5067 CF7445 A0462E BC5538 703B30'),
    'Bank': dict(
        roof='bronze:563820 bronze:704820 bronze:815429 bronze:966335 bronze:B28348 bays:563820 bays:704820 bays:966335 bays:B28348',
        block='405269 D1CBB4 8696A3 A8B1B1 8898A6 9AA7AF 93A2AB B9A790 B1A28B A1937D BDB095 243A51', wood='875030'),
    'Blacksmith': dict(
        roof='slate:3F3B3D slate:484546 slate:514D4E slate:55504E slate:5E5955 lean:3F3B3D lean:484546 lean:514D4E lean:55504E lean:5E5955 lean:645956',
        block='645956 71645C 7B6D5D 99866F A18C73 302D33 534D4B 2F2928', plaster='B79D72', wood='4A2D23 875030'),
    'Casino': dict(
        roof='Aubergine:542839 Aubergine:381E2A Aubergine:70374C Aubergine:291C2A', roof2='Patina:185F5A Patina:228577',
        plaster='753A4D 823B50', cloth='marquee:8D2857 marquee:AC3F65 carpet:AF3140 carpet:822B40',
        wood='412B38 29202B 8D2857 643B36 844846', block='84706B 594A50 D6B991 A3907A', leaf='planters:185F5A planters:228577 planters:649269'),
    'Church': dict(
        roof='24323C 27343E 3D4D59 334451 425565 354553', plaster='F3E4C8', block='E1CDA8 B09C83 BEA58A 7F6046 A18A70 C5B497',
        wood='573829 342924 8E5733', leaf='2E624B 528052 6F934B'),
    'Clinic': dict(
        roof='DDBD83 D2AC71 CEB07C D7B677 E6C98E DABA84 CBA46C', plaster='FFEBCE EAD5AB', block='7F6046 BEA58A C5B497 A18A70',
        wood='573829 8E5733 342924 68452C', cloth='HerbalArcade:6C9975 HerbalArcade:FFF2CF', leaf='HerbGarden:2E624B HerbGarden:528052 HerbGarden:6F934B'),
    'Guardhouse': dict(
        roof='526982 44566B 385066 637D90', plaster='DBB783', wood='593E2D 855535 A36F44', cloth='215097 2864AC',
        block='756E65 A7A091 D1C5AC 605B57 949790 979180 898A85 AEA99A BFB094 B2A38C'),
    'Library': dict(
        roof='294D45 396353 57806A 456D65', plaster='DAC294 CDAF7F', wood='553728 382827 71482D B17F4D 966239',
        block='BAA68A 837467 AE9679 DAC3A0', leaf='48623A 577548'),
    'Museum': dict(
        plaster='B76651 E2A582 D58469', block='DFCAAD F1DEBF BAA68A B39B81 DAC3A0', roof='ridge:9B4C39',
        wood='382827 553728', leaf='556B4E 577548'),
    'Observatory': dict(
        roof='shutters:377579 shutters:48878C shutters:32676D shutters:5A9AA0',
        block='405878 5D6C80 293553 354466 798596 877F72 BAA68A 1C2C4A', wood='382827 71482D'),
    'Plaza': dict(
        block='D2B697 7F6046 EDDBB8 D18B62 B36A4A A65B43 BEA58A DEC19C C98261 FFF2CF', plaster='E8BF72', wood='8E5733 573829',
        leaf='88A855 528052 6F934B A6BF66'),
    'SpiritAcademy_Lv5': dict(
        roof='roof:1B5046 roof:266E61 roof:57A488', plaster='EBD9B3', block='8F8071 C4B39B', bark='785039',
        wood='4C392A BB834E 825032 AB7040', leaf='8DB64E 659A42 B0D96B clouds:3C8150 foliage:3C8150 BCD365'),
    'Tavern': dict(
        roof='68313C A95359 803744 953D4E 803343 9A424D', plaster='F5DFA9 EFD195', wood='542B20 875030 4A2D23',
        block='93735B AF8F72 A48566 BC9A73', brick='994B33 A35A3E A86042', cloth='BC3C28 F9CE80', leaf='52643D'),
    'WarriorAcademy_Lv5': dict(
        roof='CD6133 B94729 DA8243 763526', plaster='F0D1A0 EBD9B3 B88656 D4A568', wood='4A3028 553A30 825032 AB7040 874829',
        block='8F8071 C4B39B', cloth='A43126 FFF3CF', leaf='466534 729345'),
}

# Recess, body and lit edge of the roof tiles.
ROOFS = {
    'ArcaneAcademy_Lv5': ('2c2048', '6a45a4', 'a77bdc'), 'Bank': ('4a2e18', '94602f', 'cf9c5e'),
    'Blacksmith': ('48444a', '857e7e', 'b5ada6'), 'Casino': ('2a1420', '6a3048', 'a35a74'),
    'Casino2': ('0f3d3b', '1f7a70', '5cbaa6'), 'Church': ('18232c', '3b4e5e', '6b8496'),
    'Clinic': ('8a6638', 'd0aa6e', 'f2d9a4'), 'Guardhouse': ('26364a', '4a6280', '8199b0'),
    'Library': ('17332d', '33594d', '6b9a80'), 'Observatory': ('174049', '3f8286', '86c4c2'),
    'Museum': ('553830', 'a87262', 'd3aa9a'),
    'SpiritAcademy_Lv5': ('0f342e', '24695c', '5fb193'), 'Tavern': ('43161f', '8c3a48', 'c9707a'),
    'WarriorAcademy_Lv5': ('5c3226', 'b0705a', 'd9a488'),
}
DOME = Vector((0, .75, 7.3)), 5.45
CROWNS = {'SpiritAcademy_Lv5': 'Birch', 'Plaza': 'Maple'}


def finishes(model):
    """(object part, paint) to finish."""
    table = {}
    for finish, entries in PAINTS[model].items():
        for entry in entries.split():
            part, _, paint = entry.rpartition(':')
            table.setdefault((part, paint), finish)
    return table


def shells(mesh, matrix):
    """Split a welded export into its closed parts; every part becomes one bmesh."""
    key = [tuple(round(c, 4) for c in matrix @ v.co) for v in mesh.vertices]
    faces = [([key[i] for i in p.vertices], p.material_index) for p in mesh.polygons]
    parent = {k: k for k in key}

    def root(k):
        while parent[k] != k:
            parent[k] = k = parent[parent[k]]
        return k
    for points, _ in faces:
        for k in points[1:]:
            parent[root(k)] = root(points[0])
    groups = defaultdict(list)
    for face in faces:
        groups[root(face[0][0])].append(face)
    for group in groups.values():
        uses = defaultdict(int)
        for points, _ in group:
            for i in range(len(points)):
                uses[frozenset((points[i-1], points[i]))] += 1
        if max(uses.values()) <= 2:
            yield group
            continue
        # Parts that merely touch were exported one after another: a part ends where its surface closes.
        part, open_edges = [], set()
        for face in group:
            part.append(face)
            for i in range(len(face[0])):
                open_edges ^= {frozenset((face[0][i-1], face[0][i]))}
            if not open_edges:
                yield part
                part = []
        if part:
            yield part


def build(part):
    bm = bmesh.new()
    vertices = {}
    for points, material in part:
        corners = [vertices.get(p) or vertices.setdefault(p, bm.verts.new(p)) for p in points]
        if len(set(corners)) < 3 or bm.faces.get(corners):
            continue
        bm.faces.new(corners).material_index = material
    bm.normal_update()
    bmesh.ops.dissolve_limit(bm, angle_limit=.012, verts=bm.verts, edges=bm.edges, delimit={'MATERIAL'})
    return bm


def soft(edge, width):
    """Edges between facets of one curved surface, as opposed to the corners of a solid."""
    if len(edge.link_faces) != 2:
        return False
    angle = edge.calc_face_angle(math.pi)
    if angle > SMOOTH:
        return False
    return angle < .4 or min(f.calc_area() for f in edge.link_faces)/max(edge.calc_length(), 1e-6) < width


def corner_normals(bm, width):
    """Area-weighted normals per (face, vertex), shared across soft edges."""
    smooth = {e for e in bm.edges if soft(e, width)}
    result = {}
    for vert in bm.verts:
        left = set(vert.link_faces)
        while left:
            group, queue = set(), [left.pop()]
            while queue:
                face = queue.pop()
                group.add(face)
                for edge in face.edges:
                    if edge in smooth and vert in edge.verts:
                        for other in edge.link_faces:
                            if other in left:
                                left.discard(other)
                                queue.append(other)
            normal = sum((f.normal*f.calc_area() for f in group), Vector())
            for face in group:
                result[face, vert] = normal.normalized() if normal.length > 1e-9 else face.normal
    return result


def round_off(bm, width):
    """Bend the edges of curved surfaces so that their outline follows the curve."""
    for least in (.006, .012):
        normals = corner_normals(bm, width)
        bends = {}
        for edge in bm.edges:
            a, b = edge.verts
            along = b.co-a.co
            bend = Vector()
            for face in edge.link_faces:
                side = (normals[face, b]*along.dot(normals[face, b])-normals[face, a]*along.dot(normals[face, a]))/8
                if side.length > bend.length:
                    bend = side
            if least < bend.length < along.length*.2:
                bends[edge] = (a.co+b.co)/2, bend
        if not bends:
            return
        middles = {tuple(round(c, 5) for c in middle): bend for middle, bend in bends.values()}
        made = bmesh.ops.subdivide_edges(bm, edges=list(bends), cuts=1, use_grid_fill=True)
        for vert in {v for v in made['geom_inner'] if isinstance(v, bmesh.types.BMVert)}:
            bend = middles.get(tuple(round(c, 5) for c in vert.co))
            if bend:
                vert.co += bend
        bm.normal_update()


def extent(bm):
    low = Vector([min(v.co[i] for v in bm.verts) for i in range(3)])
    high = Vector([max(v.co[i] for v in bm.verts) for i in range(3)])
    return low, high


def grain(bm):
    """Direction the longest edges of a part run in."""
    longest = max(bm.edges, key=lambda e: e.calc_length())
    return (longest.verts[0].co-longest.verts[1].co).normalized()


def wrap_dome(bm, layer, center, radius, scale=2.2):
    """Courses of tiles that follow a dome instead of its facets."""
    for face in bm.faces:
        middle = face.calc_center_median()-center
        facing = math.atan2(middle.y, middle.x)
        for loop in face.loops:
            ray = loop.vert.co-center
            turn = (math.atan2(ray.y, ray.x)-facing+math.pi) % math.tau-math.pi+facing
            rise = math.atan2(ray.z, math.hypot(ray.x, ray.y))
            loop[layer].uv = turn/math.tau*round(math.tau*radius/scale), rise*radius/scale


def unwrap(bm, layer, finish_of, cone):
    """Lay the textures on in metres: along the grain, down the slope, or in level courses."""
    along = grain(bm)
    low, high = extent(bm)
    middle = (low+high)/2
    shift = Vector((math.sin(middle.x*12.9+middle.y*7.1)*3, math.sin(middle.y*9.7+middle.z*5.3)*3))
    turned = cone or len(bm.faces) > 9 and abs((high-low).x-(high-low).y) < .12*(high-low).x
    for face in bm.faces:
        finish = finish_of(face)
        scale = 2.2 if finish.startswith('roof') else FINISH[finish][1] if finish in FINISH else 1
        normal = face.normal
        if finish in ('wood', 'bark'):
            v = along-normal*along.dot(normal)
            if v.length < .3:
                v = normal.orthogonal()
        else:
            v = UP-normal*normal.z
            if v.length < .05:
                v = Vector((0, 1, 0))
        v.normalize()
        u = v.cross(normal)
        offset = Vector((0, 0)) if finish.startswith('roof') or finish in ('masonry', 'brick', 'plaster') else shift
        wrap = turned and abs(normal.z) < .97 and finish not in ('wood',)
        angles = []
        if wrap:
            axis = cone or middle
            reach = max(math.hypot(l.vert.co.x-axis.x, l.vert.co.y-axis.y) for l in face.loops) if not cone else cone.z
            facing = math.atan2(normal.y, normal.x)
            for loop in face.loops:
                ray = loop.vert.co-axis
                a = math.atan2(ray.y, ray.x) if math.hypot(ray.x, ray.y) > .05 else facing
                angles.append((a-facing+math.pi) % math.tau-math.pi+facing)
            turns = max(1, round(math.tau*reach/scale))
        for i, loop in enumerate(face.loops):
            p = loop.vert.co
            across = angles[i]/math.tau*turns*scale if wrap else p.dot(u)
            loop[layer].uv = across/scale+offset.x, p.dot(v)/scale+offset.y


class Materials:
    def __init__(self, model):
        self.model, self.made = model, {}

    def get(self, finish, paint):
        """Material for a finish in the paint's colour (sRGB hex); roofs share one tile material per model."""
        roof = finish.startswith('roof')
        key = finish if roof else (finish, paint)
        if key not in self.made:
            name = f'Refined_{self.model}_{finish}' + ('' if roof else f'_{paint}')
            if roof:
                self.made[key] = build_tile_material(name, RoofTiles(2.2, ROOFS[self.model+finish[4:]]))
            elif finish in FINISH:
                texture, _, relief, tone = FINISH[finish]
                color = linear_color(paint)
                lift = max(1, .19/max(color)) if finish == 'hedge' else 1   # dark greens read as black in the shade
                even = [min(1, lift*c/(.62+.9*tone)) for c in color]
                srgb = [12.92*c if c <= .0031308 else 1.055*c**(1/2.4)-.055 for c in even]
                self.made[key] = surface(name, texture, ''.join(f'{round(c*255):02x}' for c in srgb), roughness=.82, relief=relief)
            else:
                self.made[key] = surface(name, color=paint, roughness=.82)
                self.made[key]['linear_base_color'] = True
        return self.made[key]


class Assembly:
    """Collects finished parts into one mesh."""

    def __init__(self, materials):
        self.materials, self.used = materials, []
        self.points, self.faces, self.indices, self.normals, self.uvs = [], [], [], [], []

    def add(self, bm, look, width=1, round_roof=False, dome=None):
        """look(face) gives (finish, paint)."""
        bm.normal_update()
        low, high = extent(bm)
        size = high-low
        cone = Vector((*((low+high)/2).xy, max(size.x, size.y)/2)) if round_roof else None
        layer = bm.loops.layers.uv.new('UVMap')
        if dome:
            wrap_dome(bm, layer, *dome)
        else:
            unwrap(bm, layer, lambda face: look(face)[0], cone)
        shading = corner_normals(bm, width)
        start = len(self.points)
        bm.verts.index_update()
        self.points.extend(v.co.copy() for v in bm.verts)
        for face in bm.faces:
            material = self.materials.get(*look(face))
            if material not in self.used:
                self.used.append(material)
            self.faces.append([start+v.index for v in face.verts])
            self.indices.append(self.used.index(material))
            self.normals.extend(shading[face, v] for v in face.verts)
            self.uvs.extend(loop[layer].uv.copy() for loop in face.loops)
        bm.free()

    def mesh(self, name):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.points, [], self.faces)
        for material in self.used:
            mesh.materials.append(material)
        mesh.polygons.foreach_set('material_index', self.indices)
        for entry, uv in zip(mesh.uv_layers.new(name='UVMap').data, self.uvs):
            entry.uv = uv
        mesh.shade_smooth()
        mesh.normals_split_custom_set(self.normals)
        return mesh


def split_halves(bm, paints, red):
    """The arena is blue to the west and red to the east; cut the rim sections that straddle the middle."""
    west, east = paints.index('2A5067'), paints.index(red)
    rim = [f for f in bm.faces if f.material_index in (west, east)]
    if rim:
        bmesh.ops.bisect_plane(bm, geom=rim+list({x for f in rim for x in (*f.edges, *f.verts)}), plane_co=(0, 0, 0), plane_no=(1, 0, 0))
        for face in bm.faces:
            if face.material_index in (west, east):
                face.material_index = west if face.calc_center_median().x < 0 else east


def triangles(mesh):
    return sum(len(p.vertices)-2 for p in mesh.polygons)


def refine(path, output):
    bpy.ops.wm.open_mainfile(filepath=str(path))
    model = path.stem
    collection = bpy.data.collections[model]
    if any(m.name.startswith('Refined_') for m in bpy.data.materials):
        raise ValueError(f'{model} is already refined; run import_medieval_town_15.py first')
    table, materials = finishes(model), Materials(model)
    crowns, before, meshes = [], 0, []
    for obj in [o for o in collection.objects if o.type == 'MESH']:
        paints = [s.material.name.split('_')[-1] for s in obj.material_slots]
        colors = repaint(model, obj.name, paints)
        kinds = [next((f for (part, paint), f in sorted(table.items(), key=lambda e: -len(e[0][0]))
                       if paint == p and part in obj.name), 'paint') for p in paints]
        before += triangles(obj.data)
        assembly = Assembly(materials)
        for part in shells(obj.data, obj.matrix_world):
            bm = build(part)
            if not bm.faces:
                continue
            paint = paints[max(bm.faces, key=lambda f: f.calc_area()).material_index]
            look_instead = repair(model, obj.name, paint, bm)
            if look_instead is False:
                continue
            low, high = extent(bm)
            size = high-low
            if model == 'Arena' and 'Cornice' in obj.name:
                split_halves(bm, paints, 'CF7445')
            elif model == 'Arena' and 'pennants' in obj.name:
                split_halves(bm, paints, 'C23828')
            largest = max(bm.faces, key=lambda f: f.calc_area())
            main = look_instead[0] if look_instead else kinds[largest.material_index]
            if main == 'leaf' and min(size) > .2 and len(part) >= 16:
                crowns.append((low, high, bm))
                continue
            if 'portrait court' in obj.name and paints[largest.material_index] == 'C2A98B' and 2 < (low.z+high.z)/2 < 3.1:
                continue   # splinters meant as drapery, which read as cracks on a smooth bust
            sloped = low.z > 1.8 and (abs(largest.normal.z) > .2 or model == 'Observatory')
            roof = main.startswith('roof') and sloped
            width = 3.2 if model == 'Observatory' and roof else 1
            if main != 'leaf' or len(part) >= 16:
                round_off(bm, width)

            def look(face, big=max(size.x, size.y) > 2.4 and size.z > 1.2, override=look_instead, sloped=sloped):
                kind, paint = kinds[face.material_index], colors[face.material_index]
                if override:
                    return override
                if kind.startswith('roof') and not sloped:
                    kind = 'plaster'
                if kind == 'block' and big:
                    kind = 'masonry'
                elif kind == 'block' and min(int(paint[i:i+2], 16) for i in (0, 2, 4)) > 0x90:
                    kind = 'plaster'
                return 'hedge' if kind == 'leaf' else kind, paint
            assembly.add(bm, look, width, roof and abs(size.x-size.y) < .05*size.x and len(part) > 24,
                         DOME if roof and model == 'Observatory' else None)
        if not assembly.faces:
            bpy.data.objects.remove(obj)
            continue
        obj.data = assembly.mesh(obj.name)
        obj.parent = None
        obj.matrix_world.identity()
        meshes.append(obj.data)

    furnish, settings = DETAILS[model]
    assembly = Assembly(materials)
    kit = Kit(lambda bm, finish, paint: assembly.add(bm, lambda _: (finish, paint)), meshes, **settings)
    furnish(kit)
    meshes.append(assembly.mesh(f'{model} fittings'))
    collection.objects.link(bpy.data.objects.new(meshes[-1].name, meshes[-1]))
    small = [(at-size, at+size, None) for at, size in kit.crowns]
    meshes += plant(model, crowns, collection, CROWNS.get(model, 'Bush'))
    meshes += plant(model+' fittings', small, collection, 'Bush')
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(output), compress=True, relative_remap=False)
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_mainfile(compress=True)
    fittings = sum(triangles(m) for m in meshes if 'fittings' in m.name)
    print(f'## {model}: {before} -> {sum(map(triangles, meshes))} triangles, {fittings} of them fittings', flush=True)


def plant(name, crowns, collection, species):
    """Leaf over the faceted crowns, shrubs and clipped cones in the manner of the town trees."""
    material = make_material() if crowns else None
    groups = defaultdict(list)
    for low, high, bm in crowns:
        radii, center = (high-low)/2, (low+high)/2
        size = 'large' if min(radii) > 1 else 'medium' if min(radii) > .35 else 'small'
        top = [v.co for v in bm.verts if v.co.z > high.z-.12*(high.z-low.z)] if bm else []
        spread = max((math.hypot(p.x-center.x, p.y-center.y) for p in top), default=radii.x)
        if spread < .3*radii.x and radii.z > radii.x*1.05:
            for at, wide in ((.24, 1), (.52, .74), (.8, .42)):
                groups[size].append((Vector((center.x, center.y, low.z+2*radii.z*at)),
                                     Vector((radii.x*wide, radii.y*wide, radii.z*.36))))
        else:
            groups[size].append((center, radii))
    made = []
    for size, blobs in groups.items():
        mean = sum(sum(r)/3 for _, r in blobs)/len(blobs)
        step = max(.2, min(.75, mean*.45))
        tree = Tree(species, 7, light=size != 'large')
        # The light leaves are drawn about twice as large, so ask for half the spacing.
        step *= .6 if size != 'large' else 1
        tree.crown(blobs, step, step*1.55, step*1.35)
        mesh = tree.mesh(f'{name} leaves {size}', material)
        collection.objects.link(bpy.data.objects.new(mesh.name, mesh))
        made.append(mesh)
    return made


def main():
    args = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    source, output = (map(Path, args[:2]) if args else (MODELS, MODELS))
    for model in args[2:] or PAINTS:
        refine((source / f'{model}.blend').resolve(), (output / f'{model}.blend').resolve())


if __name__ == '__main__':
    main()
