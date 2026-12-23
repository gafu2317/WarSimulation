"""Load the town trees made by Tools/Blender/generate_town_trees.py and keep foliage tones for furnishings."""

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

TREES = Path(__file__).resolve().parents[2] / 'Art/TownTrees/TownTrees.blend'

# Map the town layout tree roles onto the five species.
SPECIES = {
    'Tree_Street': 'Oak',
    'Tree_Shade': 'Oak',
    'Tree_AlleyCypress': 'Fir',
    'NaturalTree_01': 'Oak',
    'NaturalTree_03': 'Birch',
    'NaturalTree_04': 'Maple',
    'NaturalTree_05': 'Willow',
    'NaturalTree_06': 'Maple',
    'NaturalTree_07': 'Oak',
    'NaturalTree_08': 'Oak',
    'NaturalTree_10': 'Birch',
}

RECIPES = {name: None for name in SPECIES}


def load_tree(name):
    species = SPECIES[name]
    if species not in bpy.data.objects:
        with bpy.data.libraries.load(str(TREES)) as (source, output):
            output.objects = list(source.objects)
    collection = bpy.data.collections.new(f'Town prop {name}')
    collection.objects.link(bpy.data.objects[species])
    return collection
