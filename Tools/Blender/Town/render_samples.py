"""模型の原本を変えず、比較用の人型と照明を別シーンへ加える。"""
import argparse
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from materials import material
from mesh import Model, point
from specs import REVIEW, ROOT, SOURCE, SPECS
from validate_town import bounds


def character(center=(0,0,0), index=0):
    mats={
        'skin':material('PreviewSkin',(.83,.55,.37)),
        'hair':material('PreviewHair',(.20,.12,.10)),
        'cloth':material('PreviewCloth',(.26,.34,.48)),
        'boots':material('PreviewBoots',(.18,.14,.11)),
    }
    m=Model('PreviewCharacter'+str(index),dict(kind='小物',lot=(2,2)),mats)
    with m.placed(center):
        m.sphere('Head',(0,1.49,0),(.84,.88,.74),'skin',24,10)
        m.lathe('Hair',(0,1.65,.04),[(0,.43),(.12,.42),(.26,.33),(.35,.10)],'hair',24)
        m.sphere('Tunic',(0,.82,.02),(.58,.70,.42),'cloth',16,8)
        for x in (-.16,.16):
            m.box('Legs',(x,.30,0),(.22,.45,.24),'boots',.05)
            m.sphere('Shoes',(x,.10,-.08),(.28,.20,.43),'boots',16,6)
            m.sphere('Eyes',(x,1.51,-.354),(.10,.14,.10),'hair',16,6)
        for sign in (-1,1):
            m.beam('Arms',(sign*.27,1.02,0),(sign*.41,.65,-.04),.20,'cloth',.04)
            m.sphere('Hands',(sign*.42,.62,-.04),(.21,.23,.21),'skin',16,6)
    m.finish()
    return m.root


def ground(size=120,color=(.56,.59,.57)):
    mat=material('PreviewGround',color)
    mesh=bpy.data.meshes.new('PreviewGround')
    mesh.from_pydata([(-size,-size,-.035),(size,-size,-.035),(size,size,-.035),(-size,size,-.035)],[],[(0,1,2,3)])
    mesh.materials.append(mat)
    obj=bpy.data.objects.new('PreviewGround',mesh)
    bpy.context.collection.objects.link(obj)


def setup(width=1024,height=1024):
    scene=bpy.context.scene
    scene.render.engine='BLENDER_EEVEE'
    scene.render.resolution_x=width
    scene.render.resolution_y=height
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGB'
    scene.render.film_transparent=False
    scene.render.image_settings.color_depth='8'
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    world=bpy.data.worlds.new('PreviewWorld')
    world.use_nodes=True
    world.node_tree.nodes.get('Background').inputs[0].default_value=(.63,.70,.77,1)
    world.node_tree.nodes.get('Background').inputs[1].default_value=.7
    scene.world=world
    for name,loc,energy,size in (
        ('PreviewKey',(-16,12,28),6500,18),
        ('PreviewFill',(18,8,20),4800,20),
        ('PreviewRim',(0,-18,24),5500,18)):
        data=bpy.data.lights.new(name,'AREA')
        data.energy=energy; data.shape='DISK'; data.size=size
        obj=bpy.data.objects.new(name,data)
        bpy.context.collection.objects.link(obj)
        obj.location=loc
        obj.rotation_euler=(-obj.location).to_track_quat('-Z','Y').to_euler()
    data=bpy.data.lights.new('PreviewSun','SUN')
    data.energy=1.5; data.angle=math.radians(18)
    sun=bpy.data.objects.new('PreviewSun',data)
    bpy.context.collection.objects.link(sun)
    sun.rotation_euler=(math.radians(27),math.radians(-24),math.radians(-25))
    cam_data=bpy.data.cameras.new('PreviewCamera')
    cam=bpy.data.objects.new('PreviewCamera',cam_data)
    bpy.context.collection.objects.link(cam)
    cam.data.type='ORTHO'; cam.data.clip_end=500
    scene.camera=cam
    return cam


def aim(cam,target,azimuth,elevation,scale,distance=120):
    a,e=math.radians(azimuth),math.radians(elevation)
    direction=Vector((math.sin(a)*math.cos(e),math.cos(a)*math.cos(e),math.sin(e)))
    cam.location=Vector(target)+direction*distance
    cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale=scale


def shot(path):
    bpy.context.scene.render.filepath=str(path)
    bpy.ops.render.render(write_still=True)
    print('画像: '+str(path),flush=True)


def individual(name, quick=False):
    bpy.ops.wm.open_mainfile(filepath=str(SOURCE/f'{name}.blend'))
    obs=[o for o in bpy.context.scene.objects if o.type=='MESH']
    lo,hi=bounds(obs)
    height=hi.z
    char_x=hi.x+1.65
    character((char_x,0,0))
    ground()
    cam=setup(768 if quick else 1024,768 if quick else 1024)
    center=Vector(((lo.x+char_x+.5)/2,(lo.y+hi.y)/2,max(height,2)*.47))
    views=[('Front',0,0),('Angle',45,41),('Top',0,90)]
    if quick:
        views=[('Angle',45,41)]
    for suffix,a,e in views:
        aim(cam,center,a,e,1)
        bpy.context.view_layer.update()
        points=[obj.matrix_world @ v.co for obj in bpy.context.scene.objects if obj.type=='MESH'
                and obj.name!='PreviewGround' for v in obj.data.vertices]
        camera_points=[cam.matrix_world.inverted() @ p for p in points]
        minx,maxx=min(p.x for p in camera_points),max(p.x for p in camera_points)
        miny,maxy=min(p.y for p in camera_points),max(p.y for p in camera_points)
        offset=cam.matrix_world.to_3x3() @ Vector(((minx+maxx)/2,(miny+maxy)/2,0))
        cam.location+=offset
        cam.data.ortho_scale=max(maxx-minx,maxy-miny)*1.14
        folder=REVIEW/name
        folder.mkdir(parents=True,exist_ok=True)
        shot(folder/f'{name}{suffix}.png')


def append_asset(name,position=(0,0,0),index=0,angle=0):
    with bpy.data.libraries.load(str(SOURCE/f'{name}.blend'),link=False) as (src,dst):
        dst.objects=src.objects
    root=None
    for obj in dst.objects:
        if obj:
            bpy.context.collection.objects.link(obj)
            if obj.name.startswith(name) and obj.type=='EMPTY':
                root=obj
    if not root:
        raise ValueError(name)
    root.location=point(position)
    root.rotation_euler.z=-angle
    return root


def overview():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj,do_unlink=True)
    ground(size=500,color=(.30,.22,.13))
    append_asset('Observatory',(23,0,11))
    append_asset('Tavern',(1,0,12))
    append_asset('HouseSmall',(-14.5,0,7))
    append_asset('HouseSmallB',(-24,0,7))
    append_asset('HouseMedium',(-14.5,0,-17),angle=math.pi)
    append_asset('HouseMediumB',(-24,0,-17),angle=math.pi)
    for i in range(5):
        append_asset('MainStreet',(-24+i*12,0,-4),i)
    for i in range(2):
        append_asset('Alley',(-7,0,6+i*8),i)
    for sign in (-1,1):
        for i in range(30):
            x=-29+2*i
            if sign==1 and -9<=x<=-5:
                continue
            append_asset('Curb',(x,0,-4+sign*6.15),i)
    for i,p in enumerate(((-28,0,2.7),(-19,0,2.7),(-9,0,3.3),(13,0,2.7),(30,0,2.7))):
        append_asset('StreetLamp',p,i)
    for i,p in enumerate(((-28,0,3.8),(-17,0,2.67),(15,0,3.8),(30,0,3.8))):
        append_asset('Bench',p,i)
    for i,p in enumerate(((-30,0,5.4),(14,0,6),(31,0,6))):
        append_asset('StreetTree',p,i)
    append_asset('FruitStall',(3.8,0,-12.5),angle=math.pi)
    append_asset('FruitStall',(10.2,0,3.9))
    for i,p in enumerate(((-12,0,1.3),(-1,0,3.5),(5.2,0,3.2))):
        append_asset('Barrel',p,i)
    for i,p in enumerate(((-10.3,0,4.5),(-10.3,0,5.5),(7,0,2.8))):
        append_asset('Crate',p,i)
    for i,p in enumerate(((-23,0,1.3),(-14,0,-3),(-7,0,-1),(5,0,-4),(19,0,-1),(28,0,3))):
        character(p,i)
    cam=setup(2532,1170)
    cam.data.type='PERSP'
    cam.data.sensor_fit='VERTICAL'
    cam.data.sensor_height=24
    cam.data.lens=24/(2*math.tan(math.radians(20)))
    assert abs(math.degrees(cam.data.angle_y)-40)<.001
    views=[('TownInitial',130,(0,0,-4)),('TownCorner',70,(0,0,-4)),
           ('TownCloseA',35,(10,0,2)),('TownCloseB',35,(-16,0,-1))]
    records=[]
    for filename,distance,target in views:
        aim(cam,point(target),0,41,1,distance)
        bpy.context.view_layer.update()
        shot(REVIEW/f'{filename}.png')
        records.append(dict(image=filename+'.png',distance_m=distance,target_m=target,
                            elevation_deg=41,vertical_fov_deg=round(math.degrees(cam.data.angle_y),4),
                            resolution=[2532,1170],projection='Perspective'))
    (ROOT/'Records/Town/cameras.json').write_text(json.dumps(records,ensure_ascii=False,indent=2)+'\n')


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--only',nargs='+',choices=list(SPECS))
    parser.add_argument('--quick',action='store_true')
    parser.add_argument('--overview',action='store_true')
    args=parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
    if args.overview:
        overview()
    else:
        for name in args.only or SPECS:
            individual(name,args.quick)
