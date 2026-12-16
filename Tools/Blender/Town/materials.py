import bpy

from specs import SOURCE


def material(name, color, texture=None):
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1)
    mat.use_nodes = True
    shader = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    shader.inputs['Base Color'].default_value = (*color, 1)
    shader.inputs['Roughness'].default_value = 0.86
    shader.inputs['Metallic'].default_value = 0
    shader.inputs['Specular IOR Level'].default_value = 0.18
    if texture:
        node = mat.node_tree.nodes.new('ShaderNodeTexImage')
        node.image = bpy.data.images.load(str(SOURCE / f'Textures/{texture}.png'), check_existing=True)
        node.image.colorspace_settings.name = 'sRGB'
        node.extension = 'REPEAT'
        mat.node_tree.links.new(node.outputs['Color'], shader.inputs['Base Color'])
        if texture=='HoneyCanvas':
            mat['PaintPatch']=(.08,.1,.18,.9)
    return mat


def palette():
    return {
        'plaster': material('CreamPlaster', (.87, .77, .59), 'CreamPlaster'),
        'stone': material('PaleStone', (.64, .61, .54), 'PaleStone'),
        'wood': material('WarmWood', (.48, .25, .11), 'WarmWood'),
        'clay': material('ClayRoof', (.48, .19, .10), 'ClayRoof'),
        'honey': material('HoneyRoof', (.79, .44, .07), 'HoneyRoof'),
        'night': material('NightRoof', (.055, .10, .24), 'NightRoof'),
        'brown': material('BrownRoof', (.28,.18,.13), 'BrownRoof'),
        'bluegray': material('BlueGrayRoof', (.25,.32,.36), 'BlueGrayRoof'),
        'ochre': material('OchrePlaster', (.75,.61,.38), 'OchrePlaster'),
        'darkwood': material('DarkWood', (.17,.085,.035), 'DarkWood'),
        'marketcanvas': material('MarketCanvas', (.60,.25,.13), 'MarketCanvas'),
        'honeycanvas': material('HoneyCanvas', (.72,.45,.13), 'HoneyCanvas'),
        'glass': material('BlueGlass', (.16, .39, .47)),
        'brass': material('PaintedBrass', (.63, .38, .12)),
        'iron': material('PaintedIron', (.18, .23, .28)),
        'leaves': material('SoftLeaves', (.28, .49, .20), 'SoftLeaves'),
        'shadeleaves': material('ShadeLeaves', (.10,.30,.17), 'ShadeLeaves'),
        'red': material('AppleRed', (.73, .12, .075)),
        'pear': material('PearYellow', (.83, .64, .14)),
        'grape': material('GrapePurple', (.28,.10,.40)),
        'main': material('MainPavers', (.63, .59, .50), 'MainPavers'),
        'alley': material('AlleyPavers', (.57, .55, .49), 'AlleyPavers'),
    }
