"""ルートから run_background.sh 経由で実行する再生成の入口。"""
import argparse
import json
import sys
from pathlib import Path

import bpy

sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from buildings import BUILDERS as BUILDINGS
from materials import palette
from mesh import Model
from props import BUILDERS as PROPS
from specs import EXPORT, SOURCE, SPECS


def clear():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj,do_unlink=True)
    for mesh in list(bpy.data.meshes):
        if mesh.users==0:
            bpy.data.meshes.remove(mesh)


def build(names):
    SOURCE.mkdir(parents=True,exist_ok=True)
    EXPORT.mkdir(parents=True,exist_ok=True)
    bpy.context.scene.unit_settings.system='METRIC'
    bpy.context.scene.unit_settings.scale_length=1
    bpy.context.preferences.filepaths.save_version=0
    for name in names:
        clear()
        m=Model(name,SPECS[name],palette())
        (BUILDINGS|PROPS)[name](m)
        m.finish()
        bpy.context.view_layer.update()
        # 原本からの書き出しで常に同じ法線を使う。
        for obj in list(bpy.context.scene.objects):
            if obj.type=='MESH' and obj.modifiers:
                evaluated=obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
                data=bpy.data.meshes.new_from_object(evaluated,preserve_all_data_layers=True,
                                                    depsgraph=bpy.context.evaluated_depsgraph_get())
                old=obj.data
                obj.modifiers.clear()
                obj.data=data
                bpy.data.meshes.remove(old)
        for material in list(bpy.data.materials):
            if material.users==0:
                bpy.data.materials.remove(material)
        for image in list(bpy.data.images):
            if image.users==0:
                bpy.data.images.remove(image)
        bpy.ops.file.pack_all()
        for image in bpy.data.images:
            if image.source=='FILE':
                image.filepath='//Textures/'+Path(image.filepath).name
        bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE / f'{name}.blend'),compress=True)
        for obj in bpy.context.scene.objects:
            obj.select_set(True)
        bpy.context.view_layer.objects.active=m.root
        bpy.ops.export_scene.fbx(filepath=str(EXPORT / f'{name}.fbx'),use_selection=True,
            object_types={'MESH','EMPTY'},global_scale=1,apply_unit_scale=True,
            apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
            bake_space_transform=True,mesh_smooth_type='FACE',use_mesh_modifiers=True,
            add_leaf_bones=False,bake_anim=False,path_mode='STRIP',embed_textures=False)
        print(json.dumps(dict(name=name,meshes=sum(o.type=='MESH' for o in bpy.context.scene.objects)),ensure_ascii=False),flush=True)


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--only',nargs='+',choices=list(SPECS))
    args=parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
    build(args.only or list(SPECS))
