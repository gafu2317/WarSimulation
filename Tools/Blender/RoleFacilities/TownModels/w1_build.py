"""Rebuild the four civic landmarks and their five town-scale views."""
from collections import defaultdict
from pathlib import Path
from math import pi, sin, cos, atan2, ceil
import os
import sys
import bpy
import bmesh
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[4]
CITY = ROOT / 'Assets/Models/Kingdom/CityV2'
OUT = ROOT / 'Art/RoleFacilities/TownModels'
ART = ROOT / 'Artifacts/TownModels'
SIZES = {'Observatory': (20.5,20.8), 'Library': (23,21.1),
         'Museum': (26.2,21.4), 'ArcaneAcademy_Lv5': (27.3,17.4)}
WOOD = 'DarkTimber'
STONE = 'Limestone'
GOLD = 'Brass'


def material(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    ns, link = m.node_tree.nodes, m.node_tree.links.new
    shader = next(n for n in ns if n.type == 'BSDF_PRINCIPLED')
    for suffix, socket in [('BaseColor','Base Color'),('Normal','Normal'),('Roughness','Roughness')]:
        texture = STONE if name == 'Carved_Limestone' else name
        p = CITY/'Textures'/f'{texture}_{suffix}.png'
        t = ns.new('ShaderNodeTexImage')
        t.image = bpy.data.images.load(str(p),check_existing=True)
        if suffix != 'BaseColor':
            t.image.colorspace_settings.name = 'Non-Color'
        output = t.outputs['Color']
        if suffix == 'Normal':
            n = ns.new('ShaderNodeNormalMap')
            n.inputs['Strength'].default_value = .55
            link(output,n.inputs['Color'])
            output = n.outputs['Normal']
        link(output,shader.inputs[socket])
    return m


def solid(mat, verts, faces, sign=False):
    parts[mat].append(([Vector(v) for v in verts],faces,sign))


def prism(mat, a, b):
    n = len(a)
    if sum((Vector(a[i])-Vector(a[0])).cross(Vector(a[i+1])-Vector(a[0])).dot(Vector(b[0])-Vector(a[0])) for i in range(1,n-1)) < 0:
        a,b=list(reversed(a)),list(reversed(b))
    solid(mat,a+b,[tuple(reversed(range(n))),tuple(range(n,n*2))]+
          [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)])


def rod(mat,a,b,r,s=None,n=12,angle=0):
    a,b = Vector(a),Vector(b)
    d = (b-a).normalized()
    u = Vector((1,0,0)) if abs(d.x)<.8 else Vector((0,1,0))
    u = (u-d*u.dot(d)).normalized()
    v = d.cross(u)
    dirs = [u*cos(angle+i*2*pi/n)+v*sin(angle+i*2*pi/n) for i in range(n)]
    prism(mat,[a+r*k for k in dirs],[b+(r if s is None else s)*k for k in dirs])


def box(mat,x,y,z,w,d,h):
    ring = [(x+i*w/2,y+j*d/2,z) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    prism(mat,ring,[(a,b,z+h) for a,b,_ in ring])


def column(mat,x,y,z,h,r,s=None,n=20):
    rod(mat,(x,y,z),(x,y,z+h),r,s,n)


def beam(a,b,t=.17,mat=WOOD):
    rod(mat,a,b,t*.707,n=4,angle=pi/4)


def gable(mat,x,y,z,w,d,h):
    # Ridge runs away from the entrance.
    p=[(x-w/2,y-d/2,z),(x+w/2,y-d/2,z),(x,y-d/2,z+h)]
    prism(mat,list(reversed(p)),[(a,y+d/2,c) for a,b,c in reversed(p)])


def relief(mat, origin, angle, outline, depth):
    # Local horizontal and outward axes keep all window fittings radial on towers.
    x,y,z=origin
    def point(u,v,t):
        return (x+u*cos(angle)+t*sin(angle),y+u*sin(angle)-t*cos(angle),z+v)
    prism(mat,[point(u,v,0) for u,v in outline],
          [point(u,v,depth) for u,v in outline])


def casement(x,y,z,angle,h=2.2):
    def layer(mat,outline,offset,depth):
        relief(mat,(x+offset*sin(angle),y-offset*cos(angle),z),angle,outline,depth)
    def rect(mat,l,b,r,t,off,depth):
        layer(mat,[(l,b),(r,b),(r,t),(l,t)],off,depth)
    def arch(radius,bottom):
        shoulder=h-.74
        return [(-radius,bottom),(radius,bottom)]+[(radius*cos(i*pi/10),shoulder+radius*sin(i*pi/10)) for i in range(11)]
    layer(WOOD,arch(.72,0),-.15,.31)
    layer('Window_Amber',arch(.56,.15),.14,.075)
    rect(WOOD,-.055,.13,.055,h-.23,.20,.08)
    rect(WOOD,-.58,h-.87,.58,h-.75,.20,.09)
    rect(WOOD,-.83,h+.02,.83,h+.18,-.1,.36)
    rect('Carved_Limestone',-.88,-.18,.88,.01,-.13,.53)
    for side in [-1,1]:
        c=side*.94
        rect('Oak',c-.16,.06,c+.16,h-.58,-.13,.24)
        for v in [.29,h-.89]:
            rect('Iron',c-.15,v,c+.15,v+.085,.095,.065)


def rooftop(x,y,w,eave,rise,side):
    # A gabled roof vent sits across the slope, facing out to the street.
    base=eave+rise*.46
    xx=x+side*w*.27
    box('Plaster',xx,y,base-1.15,2.13,1.92,2.52)
    end=xx+side*1.065
    box(WOOD,end,y,base-.13,.19,1.46,1.27)
    for i in range(4):
        box('Oak',end+side*.11,y,base+.03+i*.26,.13,1.18,.115)
    roof=[(xx-1.23,y-1.16,base+1.29),(xx-1.23,y+1.16,base+1.29),(xx-1.23,y,base+2.51)]
    prism('Roof_Clay',roof,[(a+2.46,b,c) for a,b,c in roof])
    for k in [-1,1]:
        beam((xx+side*1.24,y+k*1.16,base+1.29),(xx+side*1.24,y,base+2.51),.17)
    beam((end,y-.95,base+1.24),(end,y+.95,base+1.24),.19)


def hall(x,y,w,d,eave,rise,roof):
    front=y-d/2
    box('Fieldstone',x,y,0,w+.28,d+.28,.48)
    box(STONE,x,y,.46,w,d,2.4)
    box('Plaster',x,y,2.85,w,d,eave-2.85)
    for z in [2.8,eave-.2]:
        box(WOOD,x,y,z,w+.22,d+.22,.22)
    for j in range(ceil(w/3)+1):
        xx=x-w/2+j*w/ceil(w/3)
        box(WOOD,xx,front,2.83,.21,.19,eave-2.83)
        box(WOOD,xx,y+d/2,2.83,.21,.19,eave-2.83)
        if j:
            beam((xx-1.05,front-.07,eave-.22),(xx,front-.07,eave-1.6))
    box('Weathering',x,y,.45,w+.073,d+.073,.53)
    for side in [-1,1]:
        xx=x+side*w/2
        box(WOOD,xx+side*.41,y,eave-.14,.18,d+.90,.21)
        bays=ceil(d/3.4)
        for j in range(bays):
            yy=front+(j+.5)*d/bays
            edge=front+j*d/bays
            box(WOOD,xx,edge,2.8,.19,.18,eave-2.8)
            beam((xx,edge,eave-1.25),(xx,edge+.8,eave-.16),.19)
            casement(xx,yy,3.4,side*pi/2,3.12 if name=='Library' else 2.2)
        casement(x+side*w*.32,front,3.26,0,2.8 if name=='Library' else 2.23)
        casement(x+side*w*.32,y+d/2,3.26,pi,2.35)
    for j,side in enumerate([-1,1]):
        rooftop(x,y+(j-.5)*d*.47,w,eave,rise,side)
    cx,cy=x+w*.145,y+d*.26
    z=eave+rise*.50
    box('Brick',cx,cy,z,.86,1.03,rise*.52+1.75)
    cap=z+rise*.52+1.72
    box('Carved_Limestone',cx,cy,cap,1.12,1.25,.24)
    box('Brick',cx,cy,cap+.23,.79,1,.25)
    gable('Plaster',x,y,eave,w,d,rise)
    gable(roof,x,y,eave-.12,w+.94,d+.9,rise+.42)
    # Leave the end plaster visible under the pitched roof.
    gable('Plaster',x,front-.46,eave,w-.22,.08,rise-.18)
    fy=front-.515
    for side in [-1,1]:
        beam((x,fy,eave+rise-.12),(x+side*w/2,fy,eave-.05),.25)
        beam((x,fy,eave),(x+side*w*.24,fy,eave+rise*.48),.18)
    beam((x,fy,eave),(x,fy,eave+rise-.1),.21)
    beam((x-w/2,fy,eave),(x+w/2,fy,eave),.24)
    beam((x,front-.48,eave+rise+.29),(x,y+d/2+.48,eave+rise+.29),.21)


def portal(x,front,edge,icon):
    for i in range(3):
        begin=edge+i*.48
        box('Fieldstone' if i==0 else STONE,x,(begin+front+.15)/2,i*.17,3.85-i*.27,front+.15-begin,.18)
    box(WOOD,x,front-.11,.48,2.45,.27,2.88)
    box('Door_Oak',x,front-.27,.5,2.08,.12,2.6)
    for i in [-1,1]:
        box(STONE,x+i*1.3,front-.19,.44,.32,.45,3.05)
        box('Iron',x+i*.58,front-.35,1.55,.82,.05,.12)
    box(STONE,x,front-.19,3.4,3.1,.53,.31)
    if not icon:
        return (x,edge,0)
    sx=x+1.93
    sy=front-1.12
    top=6.78
    beam((sx,front+.14,top),(sx,sy-.32,top),.26,'Oak')
    beam((sx,front-.06,top-.94),(sx,sy-.11,top-.04),.17,'Iron')
    beam((sx-1.37,sy,top),(sx+1.37,sy,top),.20)
    for side in [-1,1]:
        column('Iron',sx+side*1.02,sy,top-.64,.66,.068,n=8)
    bottom=top-3.23
    box(WOOD,sx,sy,bottom,2.72,.29,2.64)
    plaque='Sign_'+icon
    solid(plaque,[(sx-1.24,sy-.17,bottom+.09),(sx+1.24,sy-.17,bottom+.09),
                  (sx+1.24,sy-.17,bottom+2.55),(sx-1.24,sy-.17,bottom+2.55)],[(0,1,2,3)],True)
    for side in [-1,1]:
        box(GOLD,sx+side*1.28,sy-.12,bottom+.03,.11,.19,2.57)
    if icon in ['Star','Mage']:
        points=[]
        for i in range(10 if icon=='Star' else 4):
            theta=pi/2+i*2*pi/(10 if icon=='Star' else 4)
            r=(.95 if i%2==0 else .43) if icon=='Star' else 1
            points.append((r*cos(theta)*(.64 if icon=='Mage' else 1),r*sin(theta)))
        relief(GOLD if icon=='Star' else 'Glass_Purple',(sx,sy-.14,bottom+1.32),0,points,.23)
    return (x,edge,0)


def drum(x,y,r,h):
    column('Fieldstone',x,y,0,.63,r+.24)
    column(STONE,x,y,.62,h-.62,r)
    for z in [2.7,h-1.18,h-.42]:
        column('Fieldstone',x,y,z,.32,r+.16)
    column('Weathering',x,y,.61,.54,r+.038)
    for i in range(8):
        a=2*pi*i/8
        xx,yy=x+r*cos(a),y+r*sin(a)
        casement(xx,yy,h-4.55,a+pi/2,2.36)



def observatory():
    hall(-4.4,.4,9.6,17,6.55,3.75,'Roof_Clay')
    x,y,r,h=3.42,2.8,5.25,11.25
    drum(x,y,r,h)
    column(GOLD,x,y,h-.13,.38,r+.14)
    deck=h-1.65
    column('Carved_Limestone',x,y,deck,.27,r+1.05,n=32)
    for i in range(32):
        angle=i*pi/16
        next_angle=(i+1)*pi/16
        def rim(a,z):
            return (x+(r+.87)*cos(a),y+(r+.87)*sin(a),z)
        rod('Iron',rim(angle,deck+.25),rim(angle,deck+1.33),.063,n=8)
        for dz in [.67,1.33]:
            rod(GOLD,rim(angle,deck+dz),rim(next_angle,deck+dz),.074,n=8)
    bearing=-pi/4
    def shell(a,b,radius):
        return (x+radius*cos(a)*cos(b),y+radius*sin(a)*cos(b),h+.25+radius*sin(b))
    # Model the panel joints into the skin. The dark liner closes the slot.
    for j in range(8):
        for i in range(24):
            az=bearing+(i-.5)*pi/12
            el=j*pi/16
            slot=i in (0,1) and j>=2
            for lo,hi,seam in [(0,.023,True),(.023,pi/12,False)]:
                for low,high,band in [(0,.012,True),(.012,pi/16,False)]:
                    radius=r-.29 if slot else r
                    pts=[shell(az+lo,el+low,radius),shell(az+hi,el+low,radius),
                         shell(az+hi,el+high,radius),shell(az+lo,el+high,radius)]
                    if j==7 and not band:
                        pts.pop()
                    mat='Iron' if slot else GOLD if seam and i%2==0 or band and j%2==0 else 'Copper'
                    solid('Dome '+mat,pts,[tuple(range(len(pts)))])
            if slot:
                for side in [0,1]:
                    if (i,side) in [(0,0),(1,1)]:
                        a=az+side*pi/12
                        pts=[shell(a,el,r),shell(a,el,r-.29),shell(a,el+pi/16,r-.29),shell(a,el+pi/16,r)]
                        solid('Dome Iron',pts,[(3,2,1,0) if side else (0,1,2,3)])
                if j==2:
                    solid('Dome Iron',[shell(az,el,r),shell(az+pi/12,el,r),shell(az+pi/12,el,r-.29),shell(az,el,r-.29)],[(0,1,2,3)])
    a=Vector((x-1.65,y+1.75,h+3.18))
    direction=Vector((.52,-.60,.61)).normalized()
    for start,end,radius,mat in [(0,7.8,.83,WOOD),(2.3,7.4,.96,'Copper'),(5.65,9,1.12,GOLD),(8.7,9.28,1.28,'Iron'),(9.24,9.34,1.08,'Window_Blue')]:
        rod(mat,a+direction*start,a+direction*end,radius,n=24)
    return portal(-4.4,-8.1,-10.1,'Star')


def library():
    for x in [-6.6,6.6]:
        hall(x,1.3,8.6,16.4,7.25,3.7,'Roof_Clay')
    hall(0,1.33,7.55,13.4,8.55,4.15,'Roof_Clay')
    # The roof lectern tilts both leaves towards the square.
    y=-7.12
    for side in [-1,1]:
        beam((side*2.7,-5.29,7.85),(side*2.7,y,8.83),.35)
    column('Carved_Limestone',0,3.25,12.05,.64,1.25,n=8)
    for i in range(8):
        a=i*pi/4
        column(WOOD,.95*cos(a),3.25+.95*sin(a),12.57,1.87,.145,n=8)
    beam((-.98,3.25,14.11),(.98,3.25,14.11),.20)
    column('Iron',0,3.25,13.82,.39,.13,n=8)
    column('Brass',0,3.25,13.12,.77,.66,.23,n=16)
    column('Roof_Clay',0,3.25,14.41,1.53,1.44,.11,n=8)
    column(GOLD,0,3.25,15.88,.56,.13,.035,n=8)
    for side in [-1,1]:
        def page_point(u,v,lift):
            return (side*u,y+v*.46-lift*.59,8.22+v*.96+.20*u+lift*.69)
        corners=[(0,0),(3.46,0),(3.46,3.64),(0,3.64)]
        for mat,inset,lift,thickness in [('Door_Oak',0,0,.23),('Parchment',.15,.22,.15)]:
            face=[page_point(max(inset,min(3.46-inset,u)),max(inset,min(3.64-inset,v)),lift) for u,v in corners]
            if side<0:
                face.reverse()
            prism(mat,face,[(a,b-thickness*.59,c+thickness*.69) for a,b,c in face])
        for v in [.76,1.33,1.90,2.47,3.04]:
            beam(page_point(.39,v,.39),page_point(2.79,v,.39),.078,'Oak')
    beam(page_point(0,0,.38),page_point(0,3.64,.38),.22,GOLD)
    return portal(0,-5.37,-10.37,'Book')


def museum():
    for x in [-8.7,8.7]:
        hall(x,2.1,7.35,15.1,6.75,3.6,'Roof_Clay')
    hall(0,1.4,12.1,14.7,7.85,4.25,'Roof_Clay')
    front=-5.95
    box('Fieldstone',0,-7.24,0,12.3,3.68,.53)
    for x in [-5.55,-3.57,3.57,5.55]:
        for z,h,r,s,mat in [(.5,.32,.79,.79,STONE),(.82,.35,.67,.54,'Fieldstone'),(1.17,4.13,.5,.39,STONE),(5.3,.34,.43,.69,STONE),(5.64,.26,.75,.75,'Fieldstone')]:
            column(mat,x,-8.35,z,h,r,s,12)
    box(STONE,0,-7.45,5.89,12.55,3.7,.59)
    gable(STONE,0,-7.45,6.48,12.8,3.8,2.68)
    for side in [-1,1]:
        beam((0,-9.4,9.17),(side*6.43,-9.4,6.5),.31,'Carved_Limestone')
    # A robed limestone angel stands beside the approach to the west colonnade.
    sx,sy=-8.35,-8.28
    box('Fieldstone',sx,sy,0,2.73,2.45,.32)
    box('Carved_Limestone',sx,sy,.31,2.33,2.11,1.23)
    box(STONE,sx,sy,1.52,2.62,2.34,.31)
    for z,h,r,t in [(1.81,1.58,.75,.40),(3.37,.68,.40,.54),(4.03,.24,.54,.21),
                      (4.25,.18,.2,.21),(4.42,.36,.32,.35),(4.77,.22,.35,.16)]:
        column(STONE,sx,sy,z,h,r,t,n=12)
    for side in [-1,1]:
        rod(STONE,(sx+side*.46,sy,3.97),(sx+side*.74,sy-.25,3.48),.2,.13)
        rod(STONE,(sx+side*.74,sy-.25,3.48),(sx+side*.36,sy-.53,3.67),.14,.11)
        for j in range(6):
            end=3.46-.32*j
            height=5.77-.41*j
            outline=[(.28,3.82),(.68,4.38),(end-.58,height-.09),(end,height+.15),
                     (end-.26,height-.40),(1.02,3.44)]
            profile=[(side*a,b) for a,b in outline]
            relief(STONE,(sx,sy+.22+.041*j,0),0,profile,.25)
    sy=-9.45
    box(WOOD,0,sy,6.24,3.24,.27,2.58)
    solid('Sign_Museum',[(-1.47,sy-.16,6.37),(1.47,sy-.16,6.37),(1.47,sy-.16,8.69),(-1.47,sy-.16,8.69)],[(0,1,2,3)],True)
    for side in [-1,1]:
        box(GOLD,side*1.53,sy-.15,6.28,.17,.22,2.48)
        box(GOLD,0,sy-.15,7.52+side*1.15,3.2,.22,.18)
    return portal(0,front,-10.4,None)


def academy():
    hall(-2.1,1,13.2,12.6,7.15,4.15,'Roof_Clay')
    hall(-8.25,-.44,9.1,12.3,6.4,3.6,'Roof_Clay')
    x,y=8.22,2.42
    drum(x,y,3.64,17.55)
    for z in [5.75,10.15,16.84]:
        column('Arcane_Trim',x,y,z,.54,3.84,n=20)
        column(GOLD,x,y,z+.51,.11,3.89,n=20)
    for i in range(6):
        a=(i+.5)*pi/3
        casement(x+3.63*cos(a),y+3.63*sin(a),7.02,a+pi/2,2.42)
    column('Roof_Slate',x,y,17.51,3.16,4.16,1.43,12)
    column('Arcane_Trim',x,y,20.62,.42,1.57,1.27,12)
    for i in range(5):
        a=i*2*pi/5
        rod(GOLD,(x+1.5*cos(a),y+1.5*sin(a),20.25),(x+2.03*cos(a),y+2.03*sin(a),21.81),.20,.045)
        xx,yy=x+2.1*cos(a),y+2.1*sin(a)
        column('Glass_Purple',xx,yy,22.02,.73,.035,.41,6)
        column('Glass_Purple',xx,yy,22.74,.92,.41,.03,6)
    column('Glass_Purple',x,y,21.39,2.11,.04,1.51,6)
    column('Glass_Purple',x,y,23.49,2.67,1.51,.035,6)
    column('Arcane_Trim',x,y,23.46,.14,1.53,1.48,6)
    return portal(-8.25,-6.59,-8.48,'Mage')


def finish(col):
    for mat, components in parts.items():
        vs,fs=[],[]
        for pts,faces,_ in components:
            fs.extend(tuple(len(vs)+i for i in f) for f in faces)
            vs.extend(pts)
        mesh=bpy.data.meshes.new(mat)
        mesh.from_pydata(vs,[],fs)
        mesh.update()
        uv=mesh.uv_layers.new()
        for f in mesh.polygons:
            n=f.normal
            u=Vector((1,0,0)) if abs(n.z)>.98 else Vector((-n.y,n.x,0)).normalized()
            v=n.cross(u)
            for j,idx in zip(f.loop_indices,f.vertices):
                p=vs[idx]
                uv.data[j].uv=(p.dot(u)*.58,p.dot(v)*.58)
            if mat.startswith('Sign_'):
                for j,xy in zip(f.loop_indices,[(0,0),(1,0),(1,1),(0,1)]):
                    uv.data[j].uv=xy
        obj=bpy.data.objects.new(mat,mesh)
        col.objects.link(obj)
        mesh.materials.append(material(mat.removeprefix('Dome ')))
        if mat.startswith('Dome '):
            bm=bmesh.new()
            bm.from_mesh(mesh)
            bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
            bm.to_mesh(mesh)
            bm.free()


def views(name,points):
    scene=bpy.context.scene
    scene.render.engine='BLENDER_EEVEE'
    scene.eevee.taa_render_samples=12
    scene.render.resolution_x=scene.render.resolution_y=640
    scene.render.resolution_percentage=100
    scene.world=bpy.data.worlds.new('Daylight')
    scene.world.color=(.54,.54,.54)
    bpy.ops.object.light_add(type='SUN',rotation=(.52,-.63,-.3))
    bpy.context.object.data.energy=3.7
    bpy.ops.object.light_add(type='SUN',rotation=(1.02,.68,.46))
    bpy.context.object.data.energy=1.7
    bpy.context.object.data.use_shadow=False
    bpy.ops.object.camera_add()
    cam=bpy.context.object
    scene.camera=cam
    cam.data.type='ORTHO'
    folder=ART/name
    folder.mkdir(parents=True,exist_ok=True)
    for key,vec in [('left',(-1,-1,1.414)),('right',(1,-1,1.414)),('top',(0,0,1)),('front',(0,-1,0)),('house',(.23,-1,.67))]:
        if key=='house':
            library={m.name:m for m in bpy.data.materials}
            for base in ['Brick','Roof_Clay','HalfTimber','Iron','Oak','Limestone','Weathering','Plaster','Door_Oak','DarkTimber','Fieldstone','Window_Amber']:
                library[base]=material(base)
            bpy.ops.import_scene.fbx(filepath=str(CITY/'Models/Fantasy_House.fbx'),use_image_search=False)
            imported=list(bpy.context.selected_objects)
            for obj in imported:
                if obj.parent is None:
                    obj.location.x+=SIZES[name][0]/2+5.5
            bpy.context.view_layer.update()
            points+= [o.matrix_world@Vector(p) for o in imported if o.type=='MESH' for p in o.bound_box]
            for o in imported:
                if o.type=='MESH':
                    for slot in o.material_slots:
                        if slot.material:
                            base=slot.material.name.split('.')[0]
                            if (CITY/'Textures'/f'{base}_BaseColor.png').exists():
                                if base not in library:
                                    if bpy.data.materials.get(base):
                                        bpy.data.materials[base].name=base+' FBX'
                                    library[base]=material(base)
                                slot.material=library[base]
                            elif base=='Carved_Limestone':
                                slot.material=library[STONE]
        q=(-Vector(vec)).to_track_quat('-Z','Y')
        local=[q.inverted()@p for p in points]
        mid=Vector([(max(p[i] for p in local)+min(p[i] for p in local))/2 for i in range(3)])
        cam.location=q@mid+Vector(vec).normalized()*55
        cam.rotation_euler=q.to_euler()
        cam.data.ortho_scale=1.13*max(max(p[i] for p in local)-min(p[i] for p in local) for i in [0,1])
        scene.render.filepath=str(folder/(key+'.png'))
        bpy.ops.render.render(write_still=True)


for name,build in zip(SIZES,[observatory,library,museum,academy]):
    if '--' in sys.argv and sys.argv[sys.argv.index('--')+1:] and name not in sys.argv[sys.argv.index('--')+1:]:
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    col=bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    parts=defaultdict(list)
    entrance=build()
    finish(col)
    # Union solid architectural pieces so shared faces cannot flicker.
    solids=[o for o in col.objects if not o.name.startswith(('Sign_','Dome '))]
    for obj in solids:
        obj.select_set(True)
    bpy.context.view_layer.objects.active=solids[0]
    bpy.ops.object.join()
    building=bpy.context.object
    building.name=name+' Architecture'
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.intersect_boolean(operation='UNION',solver='EXACT',use_self=True)
    bpy.ops.object.mode_set(mode='OBJECT')
    cleaned=bmesh.new()
    cleaned.from_mesh(building.data)
    bmesh.ops.remove_doubles(cleaned,verts=list(cleaned.verts),dist=.000001)
    bmesh.ops.dissolve_degenerate(cleaned,edges=list(cleaned.edges),dist=.000001)
    bmesh.ops.triangulate(cleaned,faces=list(cleaned.faces))
    bmesh.ops.dissolve_degenerate(cleaned,edges=list(cleaned.edges),dist=.000001)
    bmesh.ops.recalc_face_normals(cleaned,faces=list(cleaned.faces))
    bmesh.ops.triangulate(cleaned,faces=list(cleaned.faces))
    cleaned.normal_update()
    uv_layer=cleaned.loops.layers.uv.active
    for face in cleaned.faces:
        normal=face.normal
        u=Vector((1,0,0)) if abs(normal.z)>.98 else Vector((-normal.y,normal.x,0)).normalized()
        v=normal.cross(u)
        for loop in face.loops:
            point=loop.vert.co
            loop[uv_layer].uv=(point.dot(u)*.58,point.dot(v)*.58)
    cleaned.to_mesh(building.data)
    cleaned.free()
    bpy.ops.object.select_all(action='DESELECT')
    empty=bpy.data.objects.new(name+'_Entrance',None)
    empty.location=entrance
    col.objects.link(empty)
    points=[p for group in parts.values() for verts,fs,sign in group for p in verts]
    print('QA',name,[tuple(round(fn(p[i] for p in points),3) for i in range(3)) for fn in [min,max]],entrance,sum(len(f.vertices)-2 for obj in col.objects if obj.type=="MESH" for f in obj.data.polygons),flush=True)
    OUT.mkdir(parents=True,exist_ok=True)
    for img in bpy.data.images:
        if img.filepath:
            img.filepath='//'+os.path.relpath(img.filepath,OUT)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/(name+'.blend')),relative_remap=False)
    views(name,points)
