"""Import the 15 Medieval_Town_15_Models GLB facilities into TownModels .blend files and update footprints.

Each GLB stands on a paved slab that fills its plot. The slab is left out so the town ground reaches the walls;
its outline stays on the collection as the site that the town plan places."""

from pathlib import Path
import json

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[4]
SRC_DIR = ROOT / 'Art/RoleFacilities/MedievalTown15'
OUT_DIR = ROOT / 'Art/RoleFacilities/TownModels'
FOOTPRINTS_PATH = ROOT / 'Tools/World/town_model_footprints.json'

# (glb filename, TownModels collection/model name, middle of the model's own front path in local Blender metres)
FACILITIES = [
    ('01_WarriorSchool.glb', 'WarriorAcademy_Lv5', 0.0),
    ('02_MagicSchool.glb', 'ArcaneAcademy_Lv5', -0.62),
    ('03_Church.glb', 'Church', 0.0),
    ('04_SpiritSchool.glb', 'SpiritAcademy_Lv5', 0.0),
    ('05_Smithy.glb', 'Blacksmith', -3.59),
    ('06_Library.glb', 'Library', 0.0),
    ('07_Plaza.glb', 'Plaza', 0.0),
    ('08_Tavern.glb', 'Tavern', -2.56),
    ('09_Observatory.glb', 'Observatory', 0.0),
    ('10_Arena.glb', 'Arena', 0.0),
    ('11_Museum.glb', 'Museum', 0.0),
    ('12_Clinic.glb', 'Clinic', 2.55),
    ('13_Casino.glb', 'Casino', -2.48),
    ('14_Guardhouse.glb', 'Guardhouse', -0.58),
    ('15_Bank.glb', 'Bank', 0.0),
]


def convert_one(glb_name, model_name, entry_x):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    src = SRC_DIR / glb_name
    assert src.is_file(), f'Missing source GLB: {src}'
    bpy.ops.import_scene.gltf(filepath=str(src))
    bpy.context.view_layer.update()

    meshes = [obj for obj in bpy.data.objects if obj.type == 'MESH']
    assert meshes, f'No mesh objects imported from {src}'

    corners = [obj.matrix_world @ Vector(c) for obj in meshes for c in obj.bound_box]
    low = [min(v[i] for v in corners) for i in range(3)]
    high = [max(v[i] for v in corners) for i in range(3)]
    if abs(low[2]) > 1e-5:
        for obj in meshes:
            obj.location.z -= low[2]
        bpy.context.view_layer.update()
        corners = [obj.matrix_world @ Vector(c) for obj in meshes for c in obj.bound_box]
        low = [min(v[i] for v in corners) for i in range(3)]
        high = [max(v[i] for v in corners) for i in range(3)]

    slab, = [obj for obj in meshes if obj.name.startswith('Plot | beveled paving foundation')]
    top = max((slab.matrix_world @ Vector(c)).z for c in slab.bound_box)
    bpy.data.objects.remove(slab, do_unlink=True)
    for obj in bpy.data.objects:
        if obj.parent is None:
            obj.location.z -= top
    bpy.context.view_layer.update()

    # Namespace materials and mark true linear glTF colors so Unity converts linear -> sRGB accurately.
    for mat in bpy.data.materials:
        if not mat.name.startswith(f'MT15_{model_name}_'):
            mat.name = f'MT15_{model_name}_{mat.name}'
        mat['linear_base_color'] = True

    col = bpy.data.collections.new(model_name)
    bpy.context.scene.collection.children.link(col)
    col['site'] = [low[0], low[1], high[0], high[1]]
    for obj in list(bpy.data.objects):
        if obj.type != 'MESH':
            bpy.data.objects.remove(obj, do_unlink=True)
            continue
        for parent in list(obj.users_collection):
            parent.objects.unlink(obj)
        col.objects.link(obj)

    cx = (low[0] + high[0]) / 2.0
    cy = (low[1] + high[1]) / 2.0
    # The town's path runs on until it slips under the model's own paving, which stops short of the plot edge.
    ex = entry_x
    faces = [[obj.matrix_world @ obj.data.vertices[i].co for i in p.vertices] for obj in col.objects if obj.type == 'MESH' for p in obj.data.polygons]
    ey = min(min(v.y for v in face) for face in faces
             if min(v.x for v in face) < ex+.5 and max(v.x for v in face) > ex-.5) + .1

    marker = bpy.data.objects.new(f'{model_name}_Entrance', None)
    marker.empty_display_type = 'ARROWS'
    marker.empty_display_size = 1.0
    marker.location = (ex, ey, 0.0)
    col.objects.link(marker)

    OUT_DIR.mkdir(parents=True, exist_ok=True)
    out_path = OUT_DIR / f'{model_name}.blend'
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(out_path), compress=True, relative_remap=False)

    w = round(high[0] - low[0], 4)
    d = round(high[1] - low[1], 4)
    dx = round(ex - cx, 4)
    dz = round(ey - cy, 4)
    print(f'{model_name:20s}: size=({w:.2f}, {d:.2f}, {high[2]-low[2]:.2f}) entry_offset=({dx:.2f}, {dz:.2f})')
    return [w, d, dx, dz]


def main():
    footprints = json.loads(FOOTPRINTS_PATH.read_text())
    for glb_name, model_name, entry_x in FACILITIES:
        footprints[model_name] = convert_one(glb_name, model_name, entry_x)
    FOOTPRINTS_PATH.write_text(json.dumps(footprints, indent=2, ensure_ascii=False) + '\n')
    print(f'Updated {FOOTPRINTS_PATH}')


if __name__ == '__main__':
    main()
