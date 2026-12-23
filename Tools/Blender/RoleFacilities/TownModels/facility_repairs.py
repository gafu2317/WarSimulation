"""Corrections to the imported role-facility models: stray parts, clashing paints, and the observatory's closed dome."""

import math

import bmesh
from mathutils import Matrix, Vector

# `part:old>new` limits a repaint to the objects whose name contains the part.
REPAINT = {
    'Blacksmith': 'yard:99866F>A6A19A yard:A18C73>B0AAA1 302D33>7A7472 2F2928>6C6461 534D4B>968C84 645956>9A9691 71645C>A39E98 '
                  '7B6D5D>9F9A93 station:3F3B3D>7C828A station:484546>8A9098 station:514D4E>989EA6',
    'Church': '2E624B>4C6B34 528052>5D7D40',
    'Museum': 'B76651>B58575 9B4C39>9A6E5F D58469>C79C89',
    'Plaza': 'Pavers:B36A4A>B08D78 Pavers:A65B43>A07E6B Pavers:D18B62>CBAA8E Pavers:C98261>C3A187 LimeTrees:A65B43>A07E6B LimeTrees:D18B62>CBAA8E',
    'WarriorAcademy_Lv5': 'Yard:D4A568>D9BC90 Yard:B88656>B9966F',
}

DOME = Vector((0, .75, 7.3))
FOUND, FACES = math.radians(-27), math.radians(-57)   # bearing of the slit from south, before and after
SLIT = .98


def repaint(model, part, paints):
    changed = {}
    for entry in REPAINT.get(model, '').split():
        where, _, change = entry.rpartition(':')
        old, new = change.split('>')
        if where in part:
            changed[old] = new
    return [changed.get(p, p) for p in paints]


def repair(model, part, paint, bm):
    """False drops the part, (finish, paint) replaces its look, None leaves it."""
    size = [max(v.co[i] for v in bm.verts)-min(v.co[i] for v in bm.verts) for i in range(3)]
    top = max(v.co.z for v in bm.verts)
    if model == 'Library' and 'folded roof' in part and paint in ('294D45', '396353') and min(size) < .5:
        return False   # battens drawn over the tiles
    if model == 'Museum' and ('roof lights' in part and paint in ('B76651', 'D58469') or 'forecourt' in part and paint == '9B4C39'):
        return False
    if model == 'Bank' and 'Mansard' in part and top > 9.6:
        return ('plaster', 'B9A78C') if paint == 'C99A5A' else ('paint', 'F1C05A' if paint == 'F1C05A' else '405269')
    if model == 'ArcaneAcademy_Lv5' and 'beds' in part and size[2] < .2 and paint == '466534':
        return 'plaster', '9DB56A'
    if model == 'WarriorAcademy_Lv5' and 'Yard' in part and size[2] < .035 and size[0] < 1.4 and paint != 'EBD9B3':
        return 'block', {'8F8071': '93877A', 'C4B39B': 'A3978A', 'D4A568': '9B8C7D'}[paint]
    if model == 'Observatory' and ('shutters' in part or 'refractor' in part):
        turn = Matrix.Rotation(FACES-FOUND, 4, 'Z')
        if 'refractor' in part:
            across = Vector((math.cos(FOUND), math.sin(FOUND), 0))
            turn = turn @ Matrix.Rotation(math.radians(-15), 4, across) @ Matrix.Scale(.85, 4)
        bm.transform(Matrix.Translation(DOME) @ turn @ Matrix.Translation(-DOME))
        if paint == '15304A' and 'shutters' in part:
            open_slit(bm)
    return None


def open_slit(bm):
    """Cut the opening for the telescope, from the drum to just past the crown."""
    along, across = Vector((math.sin(FACES), -math.cos(FACES), 0)), Vector((math.cos(FACES), math.sin(FACES), 0))
    planes = [(DOME+across*SLIT, across), (DOME-across*SLIT, -across), (DOME-along*1.2, -along), (DOME+Vector((0, 0, .7)), Vector((0, 0, -1)))]
    for point, normal in planes:
        bmesh.ops.bisect_plane(bm, geom=[*bm.verts, *bm.edges, *bm.faces], plane_co=point, plane_no=normal)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if all((f.calc_center_median()-p).dot(n) < 0 for p, n in planes)], context='FACES')


def dome_room(kit):
    """The inside of the dome: lining, floor, and the pier that carries the telescope."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=14, radius=4.7)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z < 0], context='FACES')
    bm.transform(Matrix.Translation(DOME))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    open_slit(bm)
    bmesh.ops.reverse_faces(bm, faces=bm.faces)
    kit.add(bm, 'plaster', '6F7FA0')
    kit.at(DOME.x, DOME.y, DOME.z, math.degrees(FACES))
    kit.lathe(0, 0, .02, [(4.68, 0), (4.68, .08)], 'wood', '9A6B44', 24)
    kit.lathe(0, -2.5, .1, [(1.0, 0), (1.0, .16), (.62, .24), (.42, 1.5), (.6, 1.62)], 'block', '798596', 12)
    for side in (-1, 1):
        kit.box(side*.72, -2.5, 1.55, .16, .5, 1.35, 'paint', 'D9A648')
    kit.box(0, -2.5, 1.5, 1.6, .5, .16, 'paint', 'D9A648')
    kit.rod((0, -1.9, 1.95), (0, -1.35, 1.4), .16, 'paint', 'D9A648', 10)
