"""Load the 5 stylised green town trees (Town_Trees_5_Green) and keep foliage tones for furnishings."""

from pathlib import Path
import bpy

# Untextured tones still used by shrubs, flower pots, and garden arches in country_furnishing_models.py.
TONES = {
    'Leaf_Shadow': dict(color='3e6b35', roughness=.92, relief=0),
    'Leaf_Body': dict(color='5b8f43', roughness=.9, relief=0),
    'Leaf_Sun': dict(color='86b552', roughness=.88, relief=0),
    'Leaf_Olive_Shadow': dict(color='4f6834', roughness=.92, relief=0),
    'Leaf_Olive_Body': dict(color='768f45', roughness=.9, relief=0),
    'Leaf_Olive_Sun': dict(color='a3b35e', roughness=.88, relief=0),
    'Cypress_Shadow': dict(color='2f5434', roughness=.92, relief=0),
    'Cypress_Body': dict(color='44703f', roughness=.9, relief=0),
    'Cypress_Sun': dict(color='5f8c4a', roughness=.88, relief=0),
    'Trunk_Brown': dict(color='6e4b33', roughness=.86, relief=0),
    'Trunk_Pale': dict(color='b9ab92', roughness=.86, relief=0),
}

GLB_DIR = Path(__file__).resolve().parents[2] / 'Art/TownTrees5Green'

# Map the town layout tree roles onto the 5 green tree species (Oak, Fir, Willow, Birch, Maple).
GLB_MAP = {
    'Tree_Street': '01_Oak.glb',
    'Tree_Shade': '01_Oak.glb',
    'Tree_AlleyCypress': '02_Fir.glb',
    'NaturalTree_01': '01_Oak.glb',
    'NaturalTree_03': '04_Birch.glb',
    'NaturalTree_04': '05_Maple.glb',
    'NaturalTree_05': '03_Willow.glb',
    'NaturalTree_06': '05_Maple.glb',
    'NaturalTree_07': '01_Oak.glb',
    'NaturalTree_08': '01_Oak.glb',
    'NaturalTree_10': '04_Birch.glb',
}

RECIPES = {name: None for name in GLB_MAP}


def load_tree(name):
    path = GLB_DIR / GLB_MAP[name]
    assert path.is_file(), f'Missing tree GLB: {path}'
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(path))
    collection = bpy.data.collections.new(f'Town prop {name}')
    for obj in sorted(set(bpy.data.objects) - before, key=lambda o: o.name):
        if obj.type != 'MESH':
            bpy.data.objects.remove(obj, do_unlink=True)
            continue
        for slot in obj.material_slots:
            mat = slot.material
            if mat is None:
                continue
            if not mat.name.startswith('Tree5_'):
                mat.name = f'Tree5_{mat.name}'
            mat['linear_base_color'] = True
        for parent in tuple(obj.users_collection):
            parent.objects.unlink(obj)
        collection.objects.link(obj)
    return collection
