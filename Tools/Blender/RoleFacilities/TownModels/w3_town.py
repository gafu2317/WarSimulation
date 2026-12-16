"""Build the inn, counting house, gaming pavilion and smithy. Run with run_background.sh."""
import bpy
import json
import math
import os
import sys
from collections import defaultdict
from contextlib import contextmanager
from pathlib import Path

from mathutils import Matrix, Vector
from mathutils.geometry import normal, tessellate_polygon

ROOT = Path(__file__).resolve().parents[4]
TEXTURES = ROOT / 'Assets/Models/Kingdom/CityV2/Textures'
HOUSES = TEXTURES.parent / 'Models'
OUTPUT = ROOT / 'Art/RoleFacilities/TownModels'
REVIEW = ROOT / 'Artifacts/TownModels'
TAU = 2 * math.pi
STONE, ROUGH, WOOD, OAK = 'Limestone', 'Fieldstone', 'DarkTimber', 'Oak'
IRON, GOLD, COPPER = 'Iron', 'Brass', 'Copper'
ROOFS = {'Tavern': ('Roof_Clay', 'b5813f'), 'Bank': ('Roof_Slate', '2f5d5a'),
         'Casino': ('Roof_Clay', '6a3550'), 'Blacksmith': ('Roof_Slate', '4a3c33')}
transform = Matrix.Identity(4)
parts = []
group = ''
asset = ''


@contextmanager
def at(x=0, y=0, z=0, angle=0, lean=0):
    global transform
    old = transform
    transform = old @ Matrix.Translation((x,y,z)) @ Matrix.Rotation(angle,4,'Z') @ Matrix.Rotation(lean,4,'Y')
    try:
        yield
    finally:
        transform = old


def material(name):
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    shader = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED')
    base = ROOFS[asset][0] if name == roof() else name
    for suffix, socket in [('BaseColor','Base Color'), ('Normal','Normal'), ('Roughness','Roughness')]:
        img = bpy.data.images.load(str(TEXTURES / f'{base}_{suffix}.png'), check_existing=True)
        img.colorspace_settings.name = 'sRGB' if suffix == 'BaseColor' else 'Non-Color'
        n = nodes.new('ShaderNodeTexImage')
        n.image = img
        out = n.outputs['Color']
        if suffix == 'Normal':
            n = nodes.new('ShaderNodeNormalMap')
            n.inputs['Strength'].default_value = 0.52
            links.new(out,n.inputs['Color'])
            out = n.outputs['Normal']
        if name == roof() and suffix == 'BaseColor':
            bw = nodes.new('ShaderNodeRGBToBW')
            links.new(out,bw.inputs[0])
            mix = nodes.new('ShaderNodeMixRGB')
            mix.blend_type = 'MULTIPLY'
            mix.inputs[0].default_value = 1
            links.new(bw.outputs[0],mix.inputs[1])
            code = ROOFS[asset][1]
            rgb = [int(code[i:i+2],16)/255 for i in (0,2,4)]
            rgba = [((v+0.055)/1.055)**2.4 for v in rgb] + [1]
            mix.inputs[2].default_value = rgba
            mat.diffuse_color = rgba
            out = mix.outputs[0]
        links.new(out,shader.inputs[socket])
    if name in (IRON,GOLD,COPPER):
        shader.inputs['Metallic'].default_value = 0.31
    return mat


def roof():
    return 'Roof_' + asset


def solid(points, faces, mat):
    vertices = [transform @ Vector(p) for p in points]
    mats = [mat]*len(faces) if isinstance(mat,str) else mat
    parts.append((group, vertices, list(faces), mats))


def stack(rings, mat, side=None):
    n = len(rings[0])
    faces = [list(reversed(range(n)))]
    mats = [mat]
    for j in range(len(rings)-1):
        for i in range(n):
            k = (i+1)%n
            faces.append((j*n+i,j*n+k,(j+1)*n+k,(j+1)*n+i))
            mats.append(side(j,i) if side else mat)
    faces.append([n*(len(rings)-1)+i for i in range(n)])
    solid(sum(rings,[]),faces,mats+[mat])


def rect(x,y,w,d,z):
    return [(x+sx*w/2,y+sy*d/2,z) for sx,sy in ((-1,-1),(1,-1),(1,1),(-1,1))]


def box(x,y,z,w,d,h,mat):
    stack([rect(x,y,w,d,z-h/2),rect(x,y,w,d,z+h/2)],mat)


def column(x,y,profile,mat,n=12,side=None,phase=0):
    rings = [[(x+r*math.cos(i*TAU/n+phase),y+r*math.sin(i*TAU/n+phase),z)
              for i in range(n)] for z,r in profile]
    stack(rings,mat,side)


def beam(a,b,w,d,mat):
    axis = Vector(b)-Vector(a)
    rotation = axis.to_track_quat('Z','Y')
    points = [Vector(a) + rotation @ Vector(p) for z in (0,axis.length) for p in rect(0,0,w,d,z)]
    stack([points[:4],points[4:]],mat)


def carving(x,y,z,shape,thick,mat):
    # Profile points progress counterclockwise in the front elevation.
    if sum(p[0]*q[1]-p[1]*q[0] for p,q in zip(shape,shape[1:]+shape[:1])) < 0:
        shape = shape[::-1]
    n = len(shape)
    vs = [(x+a,y+b,z+c) for b in (-thick/2,thick/2) for a,c in shape]
    faces = [list(range(n)), list(reversed(range(n,2*n)))]
    faces += [(i,i+n,(i+1)%n+n,(i+1)%n) for i in range(n)]
    solid(vs,faces,mat)


def ribbon(a,b,r,mat):
    beam(a,b,r,r,mat)


def window(x,z,w=1.02,h=1.35,bars=False,shutters=True):
    # Local y=0 is the facade, facing -Y.
    frame = STONE if bars else WOOD
    box(x,-.045,z,w+.24,.16,h+.24,frame)
    box(x,-.145,z,w,.09,h,'Window_Amber')
    for f in (-.27,0,.27) if bars else (0,):
        box(x+f*w,-.21,z,.06,.08,h+.02,IRON if bars else WOOD)
    box(x,-.222,z+.13,w+.04,.072,.072,IRON if bars else OAK)
    box(x,-.09,z+h/2+.16,w+.48,.33,.19,frame)
    box(x,-.145,z-h/2-.16,w+.47,.45,.18,STONE)
    if shutters:
        for s in (-1,1):
            box(x+s*(w/2+.26),-.055,z,.26,.16,h-.05,OAK if not bars else IRON)
            for dz in (-.37,.37):
                box(x+s*(w/2+.26),-.144,z+dz,.28,.04,.07,IRON)


def entry(x,y,base=.29,metal=False):
    with at(x,y):
        box(0,-.015,base+1.16,1.99,.33,2.34,STONE if metal else WOOD)
        box(0,-.19,base+1.11,1.67,.13,2.22,IRON if metal else 'Door_Oak')
        for z in (.48,1.68):
            box(0,-.265,base+z,1.58,.065,.115,GOLD if metal else IRON)
        box(.42,-.319,base+1.02,.13,.12,.19,GOLD)
        box(0,-.11,base+2.4,2.27,.47,.24,STONE if metal else OAK)


def steps(x,y,count,w,h=.15,d=.45):
    for i in range(count):
        height = (count-i)*h
        box(x,y-(i+.5)*d,height/2,w+i*.2,d,height,STONE)
    return (x,y-count*d,0)


def lantern(x,y,z,size=.75):
    with at(x,y,z):
        s = size
        column(0,0,[(-.51*s,.08*s),(-.32*s,.27*s),(.18*s,.32*s),(.36*s,.11*s)],IRON,6,
               lambda j,i: 'Window_Amber' if j==1 else IRON)
        for i in range(6):
            a=i*TAU/6
            beam((.27*s*math.cos(a),.27*s*math.sin(a),-.32*s),
                 (.32*s*math.cos(a),.32*s*math.sin(a),.18*s),.048*s,.048*s,IRON)


def tank(x,y,z,r,h,body=OAK):
    column(x,y,[(z,r*.82),(z+.12*h,r*.94),(z+.48*h,r),(z+.86*h,r*.95),(z+h,r*.83)],body,14)
    for k,scale in ((.11,.96),(.37,1.012),(.76,.99),(.94,.90)):
        rr=r*scale
        column(x,y,[(z+h*k-.038,rr),(z+h*k+.038,rr)],IRON,14)


def sign(x,y,z,icon,size):
    # The timber boom, diagonal strut, and two iron straps carry a double-sided signboard.
    box(x,y-.53,z+.68,.23,1.17,.22,WOOD)
    beam((x,y,z+.07),(x,y-.93,z+.62),.12,.13,IRON)
    box(x,y-1.02,z+.63,size*.83,.15,.12,IRON)
    for s in (-1,1):
        box(x+s*size*.32,y-1.02,z+.34,.07,.09,.55,IRON)
    box(x,y-1.02,z+.045-size*.48,size,.23,size,OAK)
    box(x,y-1.15,z+.045-size*.48,size*.94,.075,size*.94,icon)


def tier(x,y,w,d,z,h,upper):
    box(x,y,z+h/2,w,d,h,'Plaster' if upper else STONE)
    if not upper:
        box(x,y,z+.31,w+.06,d+.06,.56,'Weathering')
    for side in range(4):
        angle=side*math.pi/2
        extent = w if side%2==0 else d
        with at(x,y,0,angle), at(0,-(d if side%2==0 else w)/2):
            n=max(2,round(extent/2.6))
            for i in range(n+1):
                xx=(i/n-.5)*extent
                box(xx,-.04,z+h*.5,.17,.19,h+.01,WOOD)
                if upper and i<n:
                    dest=xx+extent/n
                    beam((xx+.06,-.061,z+.28),(xx+.79,-.061,z+1.04),.14,.15,WOOD)
                    beam((dest-.06,-.061,z+.28),(dest-.79,-.061,z+1.04),.14,.15,WOOD)
                    window((xx+dest)/2,z+h*.55,.87,1.16)
            box(0,-.041,z+.12,extent+.25,.235,.22,WOOD)
            box(0,-.049,z+h-.12,extent+.27,.255,.24,WOOD)


def tavern():
    global group
    x,y=-2.8,-1.58
    group='Jetty hall'
    box(x,y,.22,8.0,8.18,.44,ROUGH)
    tier(x,y,7.85,8.0,.42,2.68,False)
    tier(x,y,8.39,8.46,3.10,2.68,True)
    tier(x,y,8.93,8.91,5.78,2.68,True)
    for z,w,d in [(3.08,8.39,8.46),(5.76,8.93,8.91)]:
        for side in range(4):
            with at(x,y,0,side*math.pi/2):
                span=(w,d)[side%2]
                depth=(d,w)[side%2]
                for i in range(8):
                    box((i/7-.5)*(span-.63),-depth/2+.115,z-.11,.19,.47,.25,OAK)
    front=y-4
    entry(x,front,.30)
    for offset in (-2.58,2.58):
        with at(x,front):
            window(offset,1.69)
    ent=steps(x,front,3,2.0,.105,.53)
    sign(x+2.38,front-.04,3.82,'Sign_Tavern',1.55)
    group='Broken hip and ridge'
    stack([rect(x,y,9.65,9.66,8.44),rect(x,y,9.65,9.66,8.67),
           rect(x,y,.26,6.62,12.36)],WOOD,lambda j,i: WOOD if j==0 else roof())
    box(x,y,12.39,.32,6.75,.22,OAK)
    group='Copper brewhouse'
    tx,ty=4.68,-.77
    column(tx,ty,[(0,2.55),(.46,2.55),(.49,2.45),(3.58,2.45),(3.83,2.58)],ROUGH,14,
           lambda j,i: STONE if j==2 else ROUGH)
    column(tx,ty,[(3.72,2.48),(4.01,2.59),(8.54,2.41),(9.06,2.47)],OAK,14)
    for z,r in ((4.13,2.61),(5.67,2.57),(7.79,2.48),(8.84,2.53)):
        column(tx,ty,[(z-.09,r),(z+.09,r)],IRON,14)
    column(tx,ty,[(8.96,2.46),(9.13,2.78),(9.49,2.67),(10.66,1.14),(11.04,.76),
                  (11.91,.76),(12.04,1.01),(12.89,.24),(13.16,.15)],COPPER,14,
           lambda j,i: IRON if j==4 else (GOLD if j in (0,5,7) else COPPER))
    for i in range(7):
        a=TAU*i/7
        beam((tx+2.67*math.cos(a),ty+2.67*math.sin(a),9.47),
             (tx+1.14*math.cos(a),ty+1.14*math.sin(a),10.66),.07,.08,GOLD)
    box(1.63,-1.15,1.78,2.0,3.24,3.56,STONE)
    tank(7.35,-2.39,0,.86,1.85)
    tank(7.69,-.72,0,.72,1.53)
    group='Beer garden'
    # Open-sided shade, with a scalloped textile edge above the long tables.
    for xx in (-7.47,4.35):
        for yy in (4.19,6.95):
            box(xx,yy,1.67,.21,.22,3.34,WOOD)
    for yy in (4.19,6.95):
        box(-1.56,yy,3.26,12.15,.18,.22,WOOD)
    for i in range(16):
        xx=-7.77+(i+.5)*.777
        points=[(xx+side*.777/2,yy,zz) for yy,zz in ((3.82,3.27),(5.55,4.07),(7.31,3.19))
                for side in (-1,1)]
        solid(points,[(0,1,3,2),(2,3,5,4)],'Canvas_Gold' if i%2 else 'Linen')
        carving(xx,3.84,3.27,[(-.388,0),(.388,0),(.32,-.22),(0,-.33),(-.32,-.22)],.06,
                'Canvas_Gold' if i%2 else 'Linen')
    for xx in (-4.58,1.25):
        for yy,ww,dd,hh in ((5.53,4.78,.92,.94),(4.64,4.62,.41,.49),(6.46,4.62,.41,.49)):
            box(xx,yy,hh,ww,dd,.14,OAK)
            for s in (-1,1):
                box(xx+s*ww*.32,yy,hh*.48,.22,dd*.76,hh*.96,WOOD)
        lantern(xx,4.19,2.83,.94)
        box(xx,4.19,3.10,.08,.08,.26,IRON)
    tank(6.51,5.89,0,1.02,1.96)
    tank(7.79,4.43,0,.72,1.55)
    return ent


def arch(x,y,z,r,width,depth,mat,n=11):
    for i in range(n):
        a,b=i*math.pi/n,(i+1)*math.pi/n
        shape=[(radius*math.cos(t),radius*math.sin(t)) for radius,t in
               ((r,a),(r+width,a),(r+width,b),(r,b))]
        carving(x,y,z,shape,depth,mat)


def bank():
    global group
    w,d=13.65,10.19
    group='Ashlar treasury'
    box(0,.47,.29,w+.48,d+.46,.58,ROUGH)
    box(0,.47,3.31,w,d,5.55,STONE)
    box(0,.47,.78,w+.07,d+.08,.49,'Weathering')
    for z,add,h,m in ((1.14,.16,.18,ROUGH),(3.12,.13,.12,STONE),
                       (5.71,.21,.19,ROUGH),(6.06,.46,.32,STONE)):
        box(0,.47,z,w+add,d+add,h,m)
    for i in range(4):
        a=i*math.pi/2
        with at(0,.47,0,a),at(0,-(d,w)[i%2]/2):
            spans = (-4.22,4.22) if i==0 else ((-2.38,0,2.38) if i%2 else (-4.25,-1.43,1.43,4.25))
            for xx in spans:
                window(xx,2.11,.87,1.33,True)
                window(xx,4.43,.86,1.38,True)
                arch(xx,-.096,5.19,.38,.20,.31,STONE,7)
    group='Hipped roof'
    stack([rect(0,.47,w+.85,d+.79,6.16),rect(0,.47,w+.85,d+.79,6.39),
           rect(0,.47,5.37,.26,9.82)],STONE,lambda j,i: roof() if j else ROUGH)
    box(0,.47,9.85,5.57,.34,.2,COPPER)
    group='Corner counting towers'
    for x in (-6.93,6.93):
        for y in (-4.41,5.27):
            phase=math.pi/8
            column(x,y,[(0,1.47),(.51,1.47),(.64,1.33),(5.97,1.33),(6.15,1.51),
                        (6.4,1.51),(6.53,1.34),(7.81,1.34),(7.91,1.52)],STONE,8,
                   lambda j,i: ROUGH if j in (0,3,5,7) else STONE,phase)
            for j in range(8):
                with at(x,y,0,j*TAU/8):
                    box(0,-1.229,7.09,.43,.095,.89,IRON)
                    box(0,-1.278,7.10,.052,.062,.92,GOLD)
            column(x,y,[(7.89,1.55),(8.13,1.72),(8.46,1.43),(9.35,.84),(10.52,.20),
                        (10.68,.16),(10.84,.05)],roof(),8,lambda j,i: GOLD if j>=4 else roof(),phase)
    group='Exchange portico'
    fy=-6.43
    box(0,-5.45,2.77,4.88,2.03,5.48,STONE)
    box(0,-5.43,.38,5.12,2.13,.76,ROUGH)
    entry(0,fy,.58,True)
    arch(0,fy-.22,2.91,.89,.31,.42,ROUGH,13)
    carving(0,fy-.206,2.87,[(-.86,0),(.86,0)]+[(.86*math.cos(i*math.pi/10),
            .86*math.sin(i*math.pi/10)) for i in range(1,10)],.13,IRON)
    for x in (-2.04,2.04):
        box(x,fy-.06,.74,.81,.73,.29,STONE)
        box(x,fy-.10,2.90,.51,.54,4.08,ROUGH)
        box(x,fy-.12,5.05,.85,.71,.31,STONE)
    box(0,-5.48,5.36,5.48,2.62,.31,ROUGH)
    carving(0,-5.52,5.49,[(-2.88,0),(2.88,0),(0,1.85)],2.75,STONE)
    for s in (-1,1):
        beam((s*2.98,-6.90,5.52),(0,-6.90,7.44),.23,.25,ROUGH)
    carving(0,-6.921,5.68,[(-1.95,0),(1.95,0),(0,1.27)],.11,ROUGH)
    carving(0,-7.002,6.12,[(-.39,.14),(0,-.31),(.39,.14),(0,.54)],.11,GOLD)
    ent=steps(0,fy,3,2.85,.195,.43)
    group='Guild balance'
    by=-5.81
    column(0,by,[(6.76,.51),(7.33,.48),(7.49,.25),(9.97,.14),(10.18,.37),(10.44,.20)],GOLD,12)
    carving(0,by,9.77,[(-2.52,.28),(-2.41,.57),(-1.77,.39),(-.56,.47),(0,.72),
            (.56,.47),(1.77,.39),(2.41,.57),(2.52,.28),(2.29,.16),
            (.61,.17),(0,.31),(-.61,.17),(-2.29,.16)],.19,GOLD)
    for s in (-1,1):
        xx=s*2.34
        for i in range(3):
            a=TAU*i/3-math.pi/2
            ribbon((xx,by,10.14),(xx+.87*math.cos(a),by+.87*math.sin(a),8.59),.071,IRON)
        column(xx,by,[(8.26,.24),(8.47,.76),(8.59,.93),(8.65,.91)],GOLD,18)
        for ox,oy,layers in ((-.29,-.14,3),(.32,-.13,2),(.02,.31,4)):
            for j in range(layers):
                column(xx+ox,by+oy,[(8.64+j*.093,.26),(8.70+j*.093,.275),(8.739+j*.093,.265)],GOLD,14)
    # A roof lantern ventilates the vault stair above the ridge.
    column(0,1.24,[(9.10,.66),(9.94,.60),(10.73,.48),(10.88,.72),(11.46,.15),(11.65,.09)],COPPER,8,
           lambda j,i: IRON if j==1 else COPPER)
    return ent


def tent_level(x,y,profile,count,materials):
    # A gore has a raised seam and a bowed center. Each panel follows the changing pitch.
    rings=[]
    for z,r,drop in profile:
        rings.append([(x+(r-(.09 if i%2 else 0))*math.cos(i*TAU/(count*2)),
                       y+(r-(.09 if i%2 else 0))*math.sin(i*TAU/(count*2)),
                       z-drop*(i%2)) for i in range(count*2)])
    stack(rings,materials[0],lambda j,i: materials[(i//2)%len(materials)])
    for i in range(count):
        a=i*TAU/count
        for (z1,r1,_),(z2,r2,_) in zip(profile,profile[1:]):
            beam((x+r1*math.cos(a),y+r1*math.sin(a),z1),(x+r2*math.cos(a),y+r2*math.sin(a),z2),.058,.055,'Canvas_Gold')


def card(x,y,z,lean,suit):
    with at(x,y,z,lean=lean):
        shape=[(-.74,0),(.74,0),(.84,.12),(.84,2.42),(.73,2.56),(-.73,2.56),(-.84,2.42),(-.84,.12)]
        carving(0,0,0,shape,.16,GOLD)
        carving(0,-.087,.057,[(a*.932,b*.95) for a,b in shape],.068,'Paper')
        for zz,k in ((1.32,.52),(.36,.15),(2.17,.15)):
            if suit=='diamond':
                p=[(0,.93),(.69,0),(0,-.93),(-.69,0)]
            elif suit=='heart':
                p=[(0,-.84),(-.82,.13),(-.75,.58),(-.4,.78),(0,.53),(.4,.78),(.75,.58),(.82,.13)]
            else:
                p=[(0,.95),(-.8,.06),(-.7,-.31),(-.34,-.41),(-.12,-.25),(-.3,-.74),(.3,-.74),
                   (.12,-.25),(.34,-.41),(.7,-.31),(.8,.06)]
            carving(0,-.136,zz,[(a*k,b*k) for a,b in p],.066,IRON if suit=='spade' else 'Canvas_Red')


def die(x,y,z,angle,lean):
    with at(x,y,z,angle,lean):
        # A chamfered octagonal perimeter rounds the silhouette at game distance.
        def ring(scale,zz):
            return [(a*scale,b*scale,zz) for a,b in [(-.78,-1),(.78,-1),(1,-.78),(1,.78),
                    (.78,1),(-.78,1),(-1,.78),(-1,-.78)]]
        stack([ring(.65,-.72),ring(.74,-.63),ring(.74,.63),ring(.65,.72)],'Linen')
        for j,number in enumerate((5,3,4,2)):
            with at(angle=j*math.pi/2):
                pip=[(-.30,-.30),(.30,.30)]
                if number in (3,5): pip.append((0,0))
                if number in (4,5): pip.extend([(-.30,.30),(.30,-.30)])
                for px,pz in pip:
                    carving(px,-.745,pz,[(.103*math.cos(i*TAU/12),.103*math.sin(i*TAU/12))
                            for i in range(12)],.025,IRON)
        column(0,0,[(.71,.135),(.733,.135)],IRON,14)


def casino():
    global group
    cy=.49
    group='Polygonal gaming hall'
    n=20
    column(0,cy,[(0,7.94),(.44,7.94),(.52,7.77),(3.75,7.77),(3.95,7.94)],STONE,n,
           lambda j,i: ('Plaster_Rose' if j==2 else ROUGH),math.pi/n)
    for i in range(n):
        with at(0,cy,0,i*TAU/n),at(0,-7.77*math.cos(math.pi/n)):
            box(1.15,-.015,2.05,.16,.21,3.24,WOOD)
            if i!=0:
                window(0,2.06,.9,1.29,False,False)
            box(0,-.014,.63,2.48,.16,.29,'Weathering')
    group='Lower festival canopy'
    colors=('Canvas_Red','Linen','Canvas_Red','Canvas_Gold')
    tent_level(0,cy,[(3.58,8.91,.40),(4.00,8.91,.09),(4.37,8.02,.20),(5.38,6.46,.23),(6.66,5.11,.09)],20,colors)
    group='Clerestory and crown'
    column(0,cy,[(6.51,5.14),(6.78,5.13),(7.66,4.99),(7.88,5.22)],WOOD,20,
           lambda j,i: 'Window_Amber' if j==1 else WOOD)
    for i in range(20):
        a=i*TAU/20
        beam((5.15*math.cos(a),cy+5.15*math.sin(a),6.70),
             (5.00*math.cos(a),cy+5.00*math.sin(a),7.77),.14,.16,OAK)
    tent_level(0,cy,[(7.68,5.84,.28),(8.01,5.85,.07),(8.40,4.41,.14),
                     (9.56,2.42,.17),(10.89,1.05,.10),(11.32,.51,.03)],20,
               ('Canvas_Red','Canvas_Gold','Canvas_Red','Linen'))
    column(0,cy,[(11.15,.65),(11.49,.74),(12.39,.27),(12.72,.13),(13.64,.08)],roof(),12,
           lambda j,i: GOLD if j>=2 else roof())
    carving(.10,cy,13.54,[(0,0),(1.85,-.32),(1.27,-.53),(1.79,-.73),(.0,-.61)],.09,'Canvas_Red')
    group='Lantern gallery'
    for i in range(20):
        a=i*TAU/20
        with at(0,cy,0,a):
            if i:
                box(0,-8.86,3.34,.078,.082,.58,IRON)
                lantern(0,-8.86,2.83,.95)
    group='House of cards entrance'
    front=cy-7.77*math.cos(math.pi/20)
    entry(0,front,.42)
    for s in (-1,1):
        box(s*2.38,-8.68,.24,.67,.64,.48,ROUGH)
        box(s*2.38,-8.68,2.15,.33,.34,3.48,OAK)
        box(s*2.38,-8.68,3.83,.55,.54,.32,GOLD)
        beam((s*2.38,-8.68,3.15),(s*1.72,-8.68,3.83),.15,.18,WOOD)
    stack([rect(0,-8.05,5.56,2.64,3.88),rect(0,-8.05,5.61,2.67,4.08),
           rect(0,-7.69,4.50,1.74,4.72)],WOOD,lambda j,i: roof() if j==1 else GOLD)
    for i,suit in ((-1,'diamond'),(1,'heart'),(0,'spade')):
        card(.41*i,-8.80-(.23 if i==0 else 0),4.12,math.radians(i*34),suit)
    die(-2.24,-8.70,4.70,-.20,-.25)
    die(2.24,-8.70,4.71,.23,.26)
    return steps(0,front,4,2.65,.105,.59)


def smithy():
    global group
    group='Tool house'
    x,y=-4.54,1.34
    box(x,y,.22,5.83,7.09,.44,ROUGH)
    box(x,y,2.23,5.59,6.87,3.65,STONE)
    box(x,y,.70,5.66,6.94,.48,'Weathering')
    for i in range(4):
        with at(x,y,0,i*math.pi/2),at(0,-(6.87,5.59)[i%2]/2):
            width=(5.59,6.87)[i%2]
            for s in (-1,1):
                for j in range(6):
                    box(s*(width/2-.17),-.013,.70+.54*j,.46+(.17 if j%2 else 0),.20,.42,ROUGH)
            if i:
                window(0,2.18)
    # The taller rear wall closes the wedge beneath the sloping rafters.
    rs=[(-7.335,-2.096,4.04),(-1.745,-2.096,4.04),(-1.745,4.776,4.04),(-7.335,4.776,4.04)]
    def slope(yy): return 4.39+(yy+2.1)*.29
    stack([rs,[(a,b,slope(b)) for a,b,_ in rs]],'Plaster')
    for xx in (-7.32,-1.76):
        beam((xx,-2.10,4.35),(xx,4.78,6.34),.21,.23,WOOD)
    group='Open forge and lean-to'
    # A single pitched span continues from the stone workshop across the open bay.
    def shed_roof(x1,x2,y1,y2,z1,z2):
        base=[(x1,y1,z1),(x2,y1,z1),(x2,y2,z2),(x1,y2,z2)]
        stack([base,[(a,b,c+.215) for a,b,c in base]],WOOD,lambda j,i: WOOD)
        top=[(a,b,c+.212) for a,b,c in base]
        stack([top,[(a,b,c+.085) for a,b,c in top]],roof())
        beam((x1,y2,z2+.24),(x2,y2,z2+.24),.19,.21,IRON)
    shed_roof(-7.91,1.01,-3.39,5.30,slope(-3.39),slope(5.30))
    shed_roof(.71,7.47,-3.18,5.10,3.83,5.55)
    for xx in (.98,7.17):
        for yy in (-2.92,4.89):
            h=3.83+(yy+3.18)*1.72/8.28
            box(xx,yy,.21,.54,.55,.42,ROUGH)
            box(xx,yy,(h+.39)/2,.29,.32,h-.39,WOOD)
            for s in [-1] if xx>5 else [1]:
                beam((xx,yy,h-.94),(xx+s*.95,yy,h-.09),.17,.19,WOOD)
    for yy,h in ((-2.92,3.85),(4.89,5.47)):
        box(4.03,yy,h-.12,6.89,.29,.27,WOOD)
    rear=3.19
    fx=4.04
    group='Firebox and stack'
    box(fx,rear,.31,3.97,3.13,.62,ROUGH)
    # Firelight sits inside a recessed mouth with brick jambs, arch voussoirs and a fireback.
    face_y=rear-1.37
    box(fx,rear+.61,1.96,3.62,1.22,2.74,'Brick')
    for s in (-1,1):
        box(fx+s*1.38,rear-.32,1.75,.87,2.08,2.26,'Brick')
        box(fx+s*1.39,face_y,2.69,1.06,.44,.24,ROUGH)
    box(fx,face_y-.24,.68,3.80,1.38,.23,STONE)
    box(fx,rear-.53,.83,2.06,1.69,.19,IRON)
    arch(fx,face_y+.05,2.71,.98,.76,1.05,'Brick',11)
    box(fx,rear+.14,3.76,3.52,2.24,.82,'Brick')
    stack([rect(fx,rear,3.85,3.23,4.05),rect(fx,rear,3.91,3.29,4.36),
           rect(fx,rear,2.13,1.98,6.86),rect(fx,rear,1.88,1.77,10.18),
           rect(fx,rear,1.91,1.80,11.84)],'Brick',lambda j,i: ROUGH if j==0 else 'Brick')
    for z,ww,dd in ((6.76,2.36,2.17),(9.42,2.09,1.98),(11.40,2.05,1.98),(11.92,2.19,2.03)):
        box(fx,rear,z,ww,dd,.18,ROUGH)
    # Four raised coping stones leave a black flue visible in plan.
    box(fx,rear,12.03,1.65,1.49,.11,IRON)
    for s in (-1,1):
        box(fx+s*.985,rear,12.12,.27,2.10,.32,STONE)
        box(fx,rear+s*.92,12.12,1.74,.26,.32,STONE)
    for j in range(9):
        xx=fx+.74*math.sin(j*4.0)
        yy=rear-.93+.39*math.cos(j*2)
        column(xx,yy,[(.91,.23),(1.10+.06*(j%3),.21),(1.20+.035*(j%3),.075)],'Terracotta',6)
    for XX in (-.44,0,.40):
        carving(fx+XX,rear-1.03,1.07,[(-.24,0),(-.17,.51),(.02,1.00+XX),(.045,.49),(.28,.69),(.22,.12)],.15,'Window_Amber')
    group='Smithing benches'
    ax,ay=2.48,-2.49
    column(ax,ay,[(0,.79),(.20,.83),(.82,.67),(1.02,.72)],'Bark',13)
    carving(ax,ay,1.00,[(-.81,.02),(.73,.02),(.61,.17),(.35,.22),(.23,.50),(.56,.69),
            (.94,.74),(.96,.90),(-.61,.90),(-.67,.78),(-1.51,.69),(-1.21,.52),
            (-.60,.51),(-.33,.37),(-.37,.20),(-.68,.16)],.83,IRON)
    for xx in (-1.04,1.04):
        box(-4.38+xx,-3.76,.44,.23,.68,.88,WOOD)
    box(-4.38,-3.76,.93,3.2,.95,.19,OAK)
    for j in range(4):
        box(-4.53,-3.96+j*.17,1.08,1.77+j*.15,.091,.095,IRON)
    tank(6.11,-1.48,0,.74,.88)
    column(6.11,-1.48,[(.875,.572),(.885,.572)],'Water',14)
    group='Tool rack and fuel'
    for xx in (-.48,1.52):
        box(xx,1.62,.96,.18,.25,1.92,WOOD)
        box(xx,1.62,.13,.46,.71,.25,ROUGH)
    for zz in (.48,1.47):
        box(.53,1.59,zz,2.48,.18,.16,WOOD)
    for i in range(4):
        xx=-.16+.46*i
        beam((xx,1.45,.12),(xx+.09,1.50,1.87+i*.08),.09,.12,OAK)
        carving(xx+.08,1.46,1.69+i*.08,[(-.085,0),(.085,0),(.16,.64),(0,1.03),(-.16,.64)],.075,IRON)
    for s in (-1,1):
        box(-4.12+s*1.32,5.32,.47,.16,1.46,.88,OAK)
        box(-4.12,5.32+s*.64,.39,2.69,.17,.76,WOOD)
    for j in range(24):
        xx=-5.22+(j%6)*.445
        yy=4.95+(j//6)*.24
        column(xx,yy,[(.16,.28),(.68+.12*math.sin(j),.28),(.86+.13*math.cos(j),.16)],IRON,5,phase=j)
    group='Smith guild entrance'
    # The admission step fronts the working apron, between the hall and open forge.
    xx,yy=-1.08,-4.69
    for s in (-1,1):
        box(xx+s*.99,yy,.17,.42,.46,.34,ROUGH)
        box(xx+s*.99,yy,1.52,.23,.25,2.46,WOOD)
        beam((xx+s*.99,yy,2.04),(xx+s*.49,yy,2.73),.15,.14,OAK)
        beam((xx+s*.99,yy,2.69),(xx+s*.99,-3.24,3.92),.18,.22,WOOD)
    box(xx,yy,2.78,2.44,.28,.26,WOOD)
    shed_roof(xx-1.43,xx+1.43,yy-.22,-2.98,2.91,4.12)
    sign(xx+.08,yy,3.41,'Sign_Smith',1.29)
    # Bracket feet continue back to the lintel over the awning.
    box(xx+.08,yy,3.30,.18,.22,1.02,WOOD)
    return steps(xx,yy,2,1.92,.095,.64)


def face_axes(n):
    if abs(n.z)>.9999:
        return Vector((1,0,0)),Vector((0,1 if n.z>0 else -1,0))
    u=Vector((-n.y,n.x,0)).normalized()
    return u,n.cross(u).normalized()


def split_plane(poly,origin,axis):
    """Clip a convex polygon by a perpendicular plane and keep both halves."""
    inside,outside=[],[]
    for a,b in zip(poly,poly[1:]+poly[:1]):
        da,db=(a-origin).dot(axis),(b-origin).dot(axis)
        if da>=-1e-7: inside.append(a)
        if da<=1e-7: outside.append(a)
        if min(da,db)<-1e-7 and max(da,db)>1e-7:
            hit=a.lerp(b,da/(da-db))
            inside.append(hit)
            outside.append(hit)
    return inside,outside


def area(poly,n):
    if len(poly)<3: return 0
    a=poly[0]
    return abs(sum((b-a).cross(c-a).dot(n) for b,c in zip(poly[1:],poly[2:])))*.5


def convexes(poly,n):
    if all((b-a).cross(c-b).dot(n)>=-1e-6 for a,b,c in zip(poly,poly[1:]+poly[:1],poly[2:]+poly[:2])):
        return [poly]
    return [[poly[i] for i in tri] for tri in tessellate_polygon([poly])]


def difference(poly,clip,n):
    remaining=poly
    fragments=[]
    for a,b in zip(clip,clip[1:]+clip[:1]):
        remaining,out=split_plane(remaining,a,n.cross(b-a))
        if area(remaining,n)<1e-7:
            return [poly]
        if area(out,n)>1e-7:
            fragments.append(out)
    return fragments


def realize(collection):
    # Later trim owns a shared visible plane. Remove covered regions before batching meshes.
    planes=defaultdict(list)
    meshes=defaultdict(list)
    for idx,(label,vertices,faces,mats) in reversed(list(enumerate(parts))):
        for face,mat in zip(faces,mats):
            original=[vertices[i] for i in face]
            n=normal(original)
            key=tuple(round(v,5) for v in n)+(round(n.dot(original[0]),4),)
            u,v=face_axes(n)
            uv0,uv1=[p.dot(u) for p in original],[p.dot(v) for p in original]
            bounds=(min(uv0),max(uv0),min(uv1),max(uv1))
            clips=[p for a,b,c,d,p in planes[key] if b>bounds[0]+1e-5 and a<bounds[1]-1e-5
                   and d>bounds[2]+1e-5 and c<bounds[3]-1e-5]
            tiles=convexes(original,n)
            for t in tiles:
                planes[key].append((*bounds,t))
            for clip in clips:
                tiles=[piece for p in tiles for piece in difference(p,clip,n)]
            for tile in tiles:
                if area(tile,n)>1e-7:
                    meshes[label].append((idx,tile,mat,u,v,bounds))
    objects=[]
    for label,faces in meshes.items():
        verts,polys,uvs,mats,ids=[],[],[],[],{}
        lookup={}
        for idx,p,mat,u,v,bounds in faces:
            poly=[]
            uv=[]
            for pt in p:
                key=(idx,*(round(k,6) for k in pt))
                if key not in lookup:
                    lookup[key]=len(verts)
                    verts.append(pt)
                vi=lookup[key]
                if vi in poly: continue
                poly.append(vi)
                a,b=pt.dot(u),pt.dot(v)
                if mat.startswith('Sign_') or mat.startswith('Window_'):
                    uv.append(((a-bounds[0])/max(1e-7,bounds[1]-bounds[0]),(b-bounds[2])/max(1e-7,bounds[3]-bounds[2])))
                else:
                    uv.append((a*.50,b*.50))
            if len(poly)<3: continue
            polys.append(poly)
            uvs.append(uv)
            if mat not in ids: ids[mat]=len(ids)
            mats.append(ids[mat])
        mesh=bpy.data.meshes.new(label)
        mesh.from_pydata(verts,[],polys)
        for m in ids: mesh.materials.append(material(m))
        layer=mesh.uv_layers.new(name='City UV')
        for f,mi,uv in zip(mesh.polygons,mats,uvs):
            f.material_index=mi
            for i,coord in zip(f.loop_indices,uv): layer.data[i].uv=coord
        mesh.update()
        ob=bpy.data.objects.new(label,mesh)
        collection.objects.link(ob)
        objects.append(ob)
    return objects


def bounds(obs):
    pts=[o.matrix_world@Vector(v) for o in obs for v in o.bound_box]
    return [[round(f(p[i] for p in pts),4) for i in range(3)] for f in (min,max)]


def render_shots(objects, folder):
    sc=bpy.context.scene
    sc.render.engine='BLENDER_EEVEE'
    sc.render.resolution_x=sc.render.resolution_y=720
    sc.render.resolution_percentage=100
    sc.eevee.taa_render_samples=12
    sc.view_settings.view_transform='AgX'
    sc.world=bpy.data.worlds.new('Courtyard daylight')
    sc.world.use_nodes=True
    bg=sc.world.node_tree.nodes.get('Background')
    bg.inputs['Color'].default_value=(.67,.74,.84,1)
    bg.inputs['Strength'].default_value=.7
    bpy.ops.mesh.primitive_plane_add(size=300,location=(0,0,-.035))
    ground=bpy.context.object
    m=bpy.data.materials.new('Limestone dust')
    m.diffuse_color=(.26,.24,.20,1)
    ground.data.materials.append(m)
    def light(name,loc,power,size,color):
        data=bpy.data.lights.new(name,'AREA')
        data.energy=power
        data.shape='DISK'
        data.size=size
        data.color=color
        ob=bpy.data.objects.new(name,data)
        sc.collection.objects.link(ob)
        ob.location=loc
        ob.rotation_euler=(-ob.location).to_track_quat('-Z','Y').to_euler()
    light('Sunlit court',(-11,-16,24),9500,11,(1,.86,.68))
    light('Cool bounce',(14,-8,16),6000,13,(.77,.85,1))
    light('Skylight',(-3,13,23),8800,12,(1,.94,.83))
    camera=bpy.data.cameras.new('Review lens')
    ob=bpy.data.objects.new('Review camera',camera)
    sc.collection.objects.link(ob)
    sc.camera=ob
    camera.type='ORTHO'
    def shot(name,view,obs):
        direction=Vector(view).normalized()
        quat=(-direction).to_track_quat('-Z','Y') if view!=(0,0,1) else Matrix.Identity(3).to_quaternion()
        uu=quat@Vector((1,0,0)); vv=quat@Vector((0,1,0))
        pts=[o.matrix_world@v.co for o in obs for v in o.data.vertices]
        xu=[p.dot(uu) for p in pts]; yv=[p.dot(vv) for p in pts]
        ob.location=uu*((min(xu)+max(xu))/2)+vv*((min(yv)+max(yv))/2)+direction*60
        ob.rotation_euler=quat.to_euler()
        camera.ortho_scale=max(max(xu)-min(xu),max(yv)-min(yv))*1.16
        sc.render.filepath=str(folder/(name+'.png'))
        bpy.ops.render.render(write_still=True)
    for name,angle in [('front_left',(-.64,-.77,1)),('front_right',(.64,-.77,1)),
                       ('top',(0,0,1)),('front',(0,-1,0))]:
        shot(name,angle,objects)
    bpy.ops.import_scene.fbx(filepath=str(HOUSES/'Fantasy_House.fbx'))
    imported=list(bpy.context.selected_objects)
    meshes=[o for o in imported if o.type=='MESH']
    # Replace embedded FBX placeholders with the city textures for a like-for-like comparison.
    for o in meshes:
        for slot in o.material_slots:
            if not slot.material: continue
            name=slot.material.name.split('.')[0]
            if name=='Carved_Limestone': name=STONE
            if (TEXTURES/(name+'_BaseColor.png')).exists():
                # Fresh FBX-only materials may not have usable project texture links.
                if name not in [m.name for ob0 in objects for m in ob0.data.materials]:
                    if name in bpy.data.materials and not bpy.data.materials[name].get('city_review'):
                        bpy.data.materials[name].name=name+' FBX'
                    new=material(name)
                    new['city_review']=True
                else: new=material(name)
                slot.material=new
    for o in imported:
        if o.parent not in imported:
            o.location.x+=bounds(objects)[1][0]+5.55
            o.location.y+=1.7
    bpy.context.view_layer.update()
    shot('house_comparison',(.22,-1,.67),objects+meshes)


def build(name,render=True):
    global asset,parts,transform
    asset=name
    parts=[]
    transform=Matrix.Identity(4)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    coll=bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(coll)
    ent={'Tavern':tavern,'Bank':bank,'Casino':casino,'Blacksmith':smithy}[name]()
    obs=realize(coll)
    marker=bpy.data.objects.new(name+'_Entrance',None)
    marker.empty_display_size=.39
    marker.location=ent
    coll.objects.link(marker)
    bpy.context.view_layer.update()
    folder=REVIEW/name
    folder.mkdir(parents=True,exist_ok=True)
    OUTPUT.mkdir(parents=True,exist_ok=True)
    for img in bpy.data.images:
        if img.source=='FILE' and img.filepath:
            img.filepath='//'+os.path.relpath(bpy.path.abspath(img.filepath),OUTPUT)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUTPUT/(name+'.blend')),relative_remap=False)
    result={'bounds':bounds(obs),'entrance':tuple(ent),'triangles':sum(sum(len(f.vertices)-2 for f in o.data.polygons) for o in obs)}
    sys.path.insert(0,str(ROOT/'.agents/skills/warsim-blender/scripts'))
    import qa_check
    qa=qa_check.run(objects=[o.name for o in obs],profile='game')
    result['validation']=qa
    (folder/'w3_qa.json').write_text(json.dumps(result,indent=2))
    print(name,result['bounds'],result['entrance'],result['triangles'],qa['errors'],flush=True)
    if render: render_shots(obs,folder)


if __name__=='__main__':
    args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    for name in [a for a in args if a in ROOFS] or list(ROOFS):
        build(name,'--no-render' not in args)
