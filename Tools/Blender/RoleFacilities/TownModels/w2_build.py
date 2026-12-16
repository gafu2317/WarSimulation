"""Build the belfry church, apothecary and courtyard school in project metres."""
import math
import random
import sys
from pathlib import Path
from collections import defaultdict
import bpy
import numpy as np
from mathutils import Vector, geometry

ROOT = Path(__file__).resolve().parents[4]
CITY = ROOT / 'Assets/Models/Kingdom/CityV2'
OUT = ROOT / 'Art/RoleFacilities/TownModels'
TIMBER, STONE, BASE = 'DarkTimber', 'Limestone', 'Fieldstone'
parts = defaultdict(list)
section = 'Walls'


def mesh(mat, vertices, faces):
    parts[section].append((mat, list(map(Vector, vertices)), faces))


CUBE = [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]


def box(mat,x,y,z,w,d,h,rot=None):
    vs = [Vector((i*w/2,j*d/2,k*h/2)) for k in (-1,1) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    mesh(mat,[Vector((x,y,z))+(rot@v if rot else v) for v in vs], CUBE)


def beam(mat,a,b,w,d=None):
    a,b=Vector(a),Vector(b)
    delta=b-a
    box(mat, *((a+b)*.5),w,d or w,delta.length,delta.to_track_quat('Z','Y'))


def lathe(mat,x,y,profile,n=16,scale=(1,1)):
    vs=[(x+r*scale[0]*math.cos(i*math.tau/n),y+r*scale[1]*math.sin(i*math.tau/n),z)
        for z,r in profile for i in range(n)]
    faces=[(k*n+i,k*n+(i+1)%n,(k+1)*n+(i+1)%n,(k+1)*n+i)
           for k in range(len(profile)-1) for i in range(n)]
    mesh(mat,vs,[tuple(reversed(range(n))),*faces,tuple(range(len(vs)-n,len(vs)))])


from math import sin, cos, pi, radians, atan2
from mathutils import Matrix
from mathutils.bvhtree import BVHTree

ROOFS = {
    'Church': ('Roof_Slate','7a9eb0'),
    'Clinic': ('Roof_Clay','8a9a6a'),
    'SpiritAcademy_Lv5': ('Roof_Moss','4f6b3f')
}


def material(name):
    existing=bpy.data.materials.get(name)
    if existing and existing.get('town_pbr'):
        return existing
    mat=bpy.data.materials.new(name)
    mat['town_pbr']=True
    mat.use_nodes=True
    nodes=mat.node_tree.nodes
    link=mat.node_tree.links.new
    shader=nodes.get('Principled BSDF')
    roof=ROOFS.get(name.removeprefix('Roof_'))
    source=roof[0] if roof else {'Spirit pearl':'Glass_Clear','Herb leaf':'Leaf_Card'}.get(name,name)
    for row,(suffix,socket) in enumerate([('BaseColor','Base Color'),('Normal','Normal'),('Roughness','Roughness')]):
        img=bpy.data.images.load(str(CITY/'Textures'/f'{source}_{suffix}.png'),check_existing=True)
        tex=nodes.new('ShaderNodeTexImage')
        tex.image=img
        tex.location=(-700,300-row*320)
        output=tex.outputs['Color']
        if suffix!='BaseColor':
            img.colorspace_settings.name='Non-Color'
        if suffix=='Normal':
            n=nodes.new('ShaderNodeNormalMap')
            n.inputs['Strength'].default_value=.48
            n.location=(-200,0)
            link(output,n.inputs['Color'])
            output=n.outputs['Normal']
        if suffix=='BaseColor' and roof:
            bw=nodes.new('ShaderNodeRGBToBW')
            bw.location=(-450,300)
            mix=nodes.new('ShaderNodeMixRGB')
            mix.location=(-200,300)
            mix.blend_type='MULTIPLY'
            rgb=[int(roof[1][i:i+2],16)/255 for i in (0,2,4)]
            color=[((v+.055)/1.055)**2.4 for v in rgb]+[1]
            mat.diffuse_color=color
            mix.inputs[0].default_value=1
            mix.inputs[2].default_value=color
            link(output,bw.inputs[0])
            link(bw.outputs[0],mix.inputs[1])
            output=mix.outputs[0]
        if suffix=='BaseColor' and name in ('Canopy_Card','Herb leaf'):
            link(tex.outputs['Alpha'],shader.inputs['Alpha'])
        link(output,shader.inputs[socket])
    if name=='Glass_Clear':
        shader.inputs['Alpha'].default_value=.26
        shader.inputs['Coat Weight'].default_value=.82
    if name=='Spirit pearl':
        shader.inputs['Emission Color'].default_value=(.35,.9,.63,1)
        shader.inputs['Emission Strength'].default_value=.32
    return mat


def group(label):
    global section
    section=label


def rotate(start,x,y,angle):
    """Apply a wall-local frame to the newly built section of a facade."""
    r=Matrix.Rotation(angle,3,'Z')
    offset=Vector((x,y,0))
    for _,vs,_ in parts[section][start:]:
        vs[:]=[r@v+offset for v in vs]


def solid(mat,outline,y,depth):
    n=len(outline)
    vs=[(x,y+t,z) for t in (-depth/2,depth/2) for x,z in outline]
    faces=[tuple(range(n)),tuple(reversed(range(n,2*n)))]
    faces.extend((i,i+n,(i+1)%n+n,(i+1)%n) for i in range(n))
    mesh(mat,vs,faces)


def round_disc(mat,x,y,z,r,depth,n=32):
    solid(mat,[(x+r*cos(i*2*pi/n),z+r*sin(i*2*pi/n)) for i in range(n)],y,depth)


def hoop(mat,x,y,z,outer,inner,depth,n=32):
    """Annular moulding with its axis along the facade normal."""
    vs=[(x+r*cos(i*2*pi/n),y+dy,z+r*sin(i*2*pi/n))
        for dy,r in [(-depth/2,outer),(-depth/2,inner),(depth/2,inner),(depth/2,outer)] for i in range(n)]
    faces=[(j*n+i,j*n+(i+1)%n,((j+1)%4)*n+(i+1)%n,((j+1)%4)*n+i)
           for j in range(4) for i in range(n)]
    mesh(mat,vs,faces)


def masonry(x,y,w,d,h):
    box(BASE,x,y,.24,w+.16,d+.16,.48)
    box(STONE,x,y,(h+.44)/2,w,d,h-.44)
    box('Weathering',x,y,.69,w+.025,d+.027,.45)
    for sx in (-1,1):
        for sy in (-1,1):
            for k in range(int((h-.5)/.59)):
                box(STONE,x+sx*(w/2-.12),y+sy*(d/2-.13),.79+k*.59,
                    .56 if k%2 else .77,.76 if k%2 else .55,.53)
    box(STONE,x,y,h-.12,w+.16,d+.17,.23)


def window(x,y,z,angle=0,glass='Window_Amber',shutters=True):
    start=len(parts[section])
    box('Iron',0,-.03,z,1.18,.11,1.49)
    box(glass,0,-.096,z,.93,.06,1.25)
    for s in (-1,1):
        box(TIMBER,s*.51,-.132,z,.095,.12,1.39)
        if shutters:
            box('Oak',s*.75,-.095,z,.31,.105,1.32)
            for dz in (-.45,.45):
                box('Iron',s*.75,-.157,z+dz,.28,.045,.055)
    box(TIMBER,0,-.09,z+.72,1.34,.23,.16)
    box(STONE,0,-.14,z-.72,1.32,.39,.13)
    box('Oak',0,-.136,z,.05,.075,1.24)
    box('Oak',0,-.14,z+.12,.96,.07,.05)
    rotate(start,x,y,angle)


def sign(x,y,z,size,icon):
    box(TIMBER,x,y,z,size+.22,.24,size+.22)
    box('Brass',x,y-.13,z,size+.08,.05,size+.08)
    a=size/2
    box(icon,x,y-.153,z,size,.041,size)


def steps(x,front,back,w):
    for i in range(3):
        dy=(back-front)/3
        box(STONE,x,front+dy*(i+.5),.07*(i+1),w-.10*i,dy+.009,.14*(i+1))
    return (x,front,0)


def arched_panel(x,y,z,w,h,angle=0,door=False):
    start=len(parts[section])
    def shape(width,height,base):
        a=width/2
        sill=base
        shoulder=base+height-width*.56
        return [(-a,sill),(a,sill),(a,shoulder),(.85*a,shoulder+.19*width),
                (.46*a,shoulder+.39*width),(0,base+height),(-.46*a,shoulder+.39*width),
                (-.85*a,shoulder+.19*width),(-a,shoulder)]
    for substrate,offset,ww,hh,base,depth in [
            (STONE,-.035,w+.42,h+.35,z-.06,.37),('Iron',-.225,w+.11,h+.12,z,.10),
            ('Door_Oak' if door else 'Window_Sacred',-.279,w,h,z+.032,.044)]:
        solid(substrate,shape(ww,hh,base),offset,depth)
    for s in (-1,1):
        box(STONE,s*(w/2+.12),-.21,z+(h-w*.56)/2,.18,.28,h-w*.56)
    box(STONE,0,-.18,z-.04,w+.5,.49,.18)
    if door:
        box(TIMBER,0,-.308,z+h*.44,.077,.095,h*.88)
        for s in (-1,1):
            for dz in (.52,1.44):
                box('Iron',s*w*.28,-.305,z+dz,w*.38,.07,.095)
            round_disc('Brass',s*.22,-.32,z+1.04,.087,.09,12)
    else:
        box('Brass',0,-.313,z+h*.48,.073,.08,h*.94)
        box('Iron',0,-.31,z+h*.5,w,.074,.07)
    rotate(start,x,y,angle)


def pitched(x,y,w,d,eave,rise,mat,angle=0):
    """Slated roof with closed masonry tympana, projecting verges and ridge roll."""
    start=len(parts[section])
    hw,hd=w/2,d/2
    v=[(a,b,eave+h) for b in (-hd,hd) for a,h in [(-hw,0),(hw,0),(0,rise)]]
    mesh(mat,v,[(1,4,5,2),(2,5,3,0),(0,3,4,1)])
    mesh(STONE,v,[(0,1,2),(5,4,3)])
    for s in (-1,1):
        box(TIMBER,s*hw,0,eave,.18,d+.1,.22)
        for t in (-1,1):
            beam(STONE,(s*hw,t*hd,eave),(0,t*hd,eave+rise),.19,.23)
    box('Copper',0,0,eave+rise,.2,d+.15,.18)
    rotate(start,x,y,angle)


def spire(x,y,z,r,height,mat,n=8):
    lathe('Copper',x,y,[(z-.13,r*.96),(z+.02,r*1.02),(z+.14,r*1.01)],n)
    lathe(mat,x,y,[(z+.10,r),(z+height*.22,r*.66),(z+height,.07)],n)
    for i in range(n):
        a=i*2*pi/n
        beam('Copper',(x+r*cos(a),y+r*sin(a),z+.11),
             (x+.66*r*cos(a),y+.66*r*sin(a),z+height*.22),.066)
        beam('Copper',(x+.66*r*cos(a),y+.66*r*sin(a),z+height*.22),
             (x+.07*cos(a),y+.07*sin(a),z+height),.057)


def buttress(x,y,h,angle):
    start=len(parts[section])
    box(BASE,0,-.39,.29,1.12,1.22,.58)
    for k,(base,top,w,d) in enumerate([(.51,h*.47,.94,1.10),(h*.47,h*.78,.78,.78),(h*.78,h,.63,.53)]):
        box(STONE,0,-d*.39,(base+top)/2,w,d,top-base+.03)
        box(STONE,0,-d*.39,top,w+.12,d+.12,.16)
    rotate(start,x,y,angle)


def church():
    roof='Roof_Church'
    nave_w=7.5
    group('Nave and crossing')
    masonry(0,1.0,nave_w,18.8,7.7)
    pitched(0,.92,8.18,19.55,7.68,4.21,roof)
    for s in (-1,1):
        masonry(s*6.47,3.75,5.75,6.26,6.08)
        pitched(s*6.55,3.75,6.95,6.55,6.10,3.32,roof,pi/2)
        for t in (-1,1):
            buttress(s*9.33,3.75+t*2.38,4.82,s*pi/2)
        arched_panel(s*9.35,3.75,1.43,1.72,3.66,s*pi/2)
        for yy in (-6.6,-3.2,.05,7.48,9.85):
            buttress(s*nave_w/2,yy,6.38,s*pi/2)
        for yy in (-5.0,-1.57,8.65):
            arched_panel(s*nave_w/2,yy,2.21,1.22,4.15,s*pi/2)
    # Five-sided sanctuary terminating the east end.
    group('Polygonal apse')
    cx,cy=0,10.3
    for mat,prof in [(BASE,[(0,3.83),(.55,3.83)]),(STONE,[(.51,3.69),(6.05,3.69)]),
                    ('Weathering',[(.54,3.70),(.98,3.70)]),
                    (roof,[(6.,3.97),(6.19,3.94),(8.93,.16)])]:
        lathe(mat,cx,cy,prof,10)
    for i in range(5):
        a=(i+.5)*pi/5
        arched_panel(3.69*cos(pi/10)*cos(a),cy+3.69*cos(pi/10)*sin(a),1.53,1.05,3.32,a+pi/2)
    group('West tower and traceried rose')
    ty=-9.61
    tw,td=6.47,6.12
    front=ty-td/2
    masonry(0,ty,tw,td,10.64)
    for zz in (4.08,10.51,10.94):
        box(STONE,0,ty,zz,tw+.36,td+.34,.28)
    for side in (-1,1):
        buttress(side*(tw/2-.14),front,8.5,0)
        arched_panel(side*tw/2,ty,4.81,1.16,3.7,side*pi/2)
    arched_panel(0,front,.41,2.04,2.73,door=True)
    e=steps(0,-14.31,front-.21,3.16)
    sign(-2.04,front-.20,3.03,1.25,'Sign_Church')
    rz=7.35
    round_disc('Window_Sacred',0,front-.09,rz,1.98,.42,48)
    hoop(STONE,0,front-.21,rz,2.23,1.94,.27,48)
    hoop('Brass',0,front-.37,rz,1.95,1.86,.065,48)
    for i in range(8):
        a=i*pi/4
        hoop(STONE,1.23*cos(a),front-.308,rz+1.23*sin(a),.583,.49,.12,24)
        beam('Brass',(.48*cos(a),front-.38,rz+.48*sin(a)),
             (.68*cos(a),front-.38,rz+.68*sin(a)),.1)
    hoop(STONE,0,front-.307,rz,.70,.57,.14,32)
    group('Open bell chamber')
    for sx in (-1,1):
        for sy in (-1,1):
            xx,yy=sx*2.59,ty+sy*2.44
            box(STONE,xx,yy,13.02,.84,.85,4.28)
            for zz in (11.20,14.69):
                box(STONE,xx,yy,zz,1.06,1.07,.32)
            for distance in (0.59,1.0):
                beam(TIMBER,(xx,yy,14.04),(xx-sx*distance,yy,15.14),.19)
    box(TIMBER,0,ty,14.55,5.1,.52,.53)
    lathe('Iron',0,ty,[(13.9,.14),(14.55,.14)],12)
    lathe('Brass',0,ty,[(11.72,1.13),(11.82,1.29),(12.02,1.18),(12.26,.90),
             (12.98,.68),(13.60,.57),(13.82,.37),(13.92,.22)],36)
    lathe('Iron',0,ty,[(11.42,.12),(11.53,.24),(11.73,.18)],14)
    box(STONE,0,ty,15.20,6.48,6.20,.46)
    for sx in (-1,1):
        for sy in (-1,1):
            xx,yy=sx*2.66,ty+sy*2.58
            box(STONE,xx,yy,15.63,.78,.82,.81)
            spire(xx,yy,16.,.62,1.78,roof,4)
    spire(0,ty,15.37,3.46,7.95,roof)
    lathe('Brass',0,ty,[(23.18,.10),(23.47,.25),(23.72,.14)],12)
    box('Brass',0,ty,24.59,.25,.25,2.26)
    box('Brass',0,ty,24.91,1.57,.26,.23)
    return e


def hip(x,y,w,d,z,rise,mat):
    hw,hd=w/2,d/2
    ridge=max(.18,hd-hw*.84)
    v=[(x+s*hw,y+t*hd,z) for s,t in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    v.extend([(x,y-ridge,z+rise),(x,y+ridge,z+rise)])
    mesh(mat,v,[(0,1,4),(1,2,5,4),(2,3,5),(3,0,4,5),(3,2,1,0)])
    for i in range(4):
        beam(TIMBER,v[i],v[(i+1)%4],.20,.22)
        beam('Copper',v[i],v[4 if i<2 else 5],.115)
    beam('Copper',v[4],v[5],.2)


def awning(x,y,inner,outer):
    a,b,h=inner
    w,d,e=outer
    rings=[[(x+s*rw/2,y+t*rd/2,z) for s,t in [(-1,-1),(1,-1),(1,1),(-1,1)]]
           for rw,rd,z in [(w,d,e-.17),(w,d,e),(a,b,h),(a,b,h-.17)]]
    vs=sum(rings,[])
    mesh('Roof_Clinic',vs,[(j*4+i,j*4+(i+1)%4,(j+1)%4*4+(i+1)%4,(j+1)%4*4+i)
                          for j in range(4) for i in range(4)])
    for i in range(4):
        beam(TIMBER,rings[0][i],rings[0][(i+1)%4],.19,.2)
        beam('Copper',rings[1][i],rings[2][i],.085)


def leaf(x,y,z,angle,size,lean):
    a=Vector((x,y,z))
    w=Vector((cos(angle),sin(angle),0))*size*.28
    up=Vector((-sin(angle)*lean,cos(angle)*lean,1))*size
    mesh('Herb leaf',[a-w,a+w,a+w+up,a-w+up],[(0,1,2,3)])


def greenhouse():
    group('Physic garden glasshouse')
    cx,cy=5.54,.11
    r,d,wall,rise=3.22,13.41,2.26,2.68
    box(BASE,cx,cy,.275,2*r,d,.55)
    box('Earth',cx,cy,.57,2*r-.35,d-.3,.16)
    # Curved glazing runs continuously from one stone curb to the other.
    profile=[(-r,.54)]+[(r*cos(pi-i*pi/16),wall+rise*sin(pi-i*pi/16)) for i in range(17)]+[(r,.54)]
    v=[(cx+x,cy+y,z) for y in (-d/2,d/2) for x,z in profile]
    n=len(profile)
    mesh('Glass_Clear',v,[(i,i+1,i+1+n,i+n) for i in range(n-1)])
    for t in (-1,1):
        solid('Glass_Clear',[(cx+x,z) for x,z in reversed(profile)],cy+t*d/2,.045)
    for i in range(8):
        yy=cy-d/2+i*d/7
        for (a,az),(b,bz) in zip(profile,profile[1:]):
            beam('Copper',(cx+a,yy,az),(cx+b,yy,bz),.099,.12)
    for idx in (1,4,7,9,11,14,17):
        x,z=profile[idx]
        beam('Oak',(cx+x,cy-d/2,z),(cx+x,cy+d/2,z),.085)
    for side in (-1,1):
        xx=cx+side*1.65
        box('Brick',xx,cy,.76,1.85,d-1.4,.38)
        box('Earth',xx,cy,.961,1.65,d-1.62,.07)
        for i in range(12):
            for s in (-1,1):
                px=xx+s*.38
                py=cy-5.35+i*.97
                for j in range(3):
                    leaf(px,py,.965,2*j+.16*i,.67+.08*(i%4),.47)
    arched_panel(cx,cy-d/2,.34,1.15,2.0,door=True)
    steps(cx,cy-d/2-1,cy-d/2-.24,1.65)


def clinic():
    center,y=-3.25,-.12
    w,d=8.42,13.02
    group('Timbered infirmary')
    masonry(center,y,w,d,2.96)
    box('Plaster',center,y,4.53,w,d,3.18)
    for z in (3.08,5.91,6.13):
        box(TIMBER,center,y,z,w+.18,d+.17,.16)
    for s in (-1,1):
        xx=center+s*w/2
        for i in range(6):
            yy=y-d/2+i*d/5
            box(TIMBER,xx,yy,4.57,.20,.20,2.97)
            if i<5:
                beam(TIMBER,(xx,yy,4.78),(xx,yy+.83,5.86),.145)
                beam(TIMBER,(xx,yy+d/5,4.78),(xx,yy+d/5-.83,5.86),.145)
                window(xx,yy+d/10,4.54,s*pi/2)
        for t in (-1,1):
            yy=y+t*d/2
            xx=center+s*w*.246
            window(xx,yy,4.63,pi if t==1 else 0)
            window(xx,yy,1.66,pi if t==1 else 0)
            for dx in (s*w*.49,s*w*.055):
                box(TIMBER,center+dx,yy,4.53,.17,.2,3.05)
            beam(TIMBER,(center+s*w*.48,yy,4.61),(center+s*w*.35,yy,5.95),.15)
    box(TIMBER,center,y,6.16,w+.13,d+.14,.22)
    hip(center,y,w+.89,d+.96,6.22,3.36,'Roof_Clinic')
    group('Wraparound herb gallery')
    veranda_w,veranda_d=11.25,16.66
    for s in (-1,1):
        box('Oak',center+s*(w+1.35)/2,y,.335,1.55,d+.07,.22)
        box(BASE,center+s*(w+1.35)/2,y,.17,1.43,d-.03,.34)
        for t in (-1,1):
            yy=y+t*(d+1.73)/2
            if s==1:
                box('Oak',center,yy,.336,veranda_w,1.74,.22)
                box(BASE,center,yy,.17,veranda_w-.14,1.69,.34)
    awning(center,y,(w-.1,d-.1,3.68),(veranda_w+.37,veranda_d+.18,2.89))
    for edge in range(4):
        half=(veranda_w if edge%2==0 else veranda_d)/2-.18
        other=(veranda_d if edge%2==0 else veranda_w)/2-.19
        n=4 if edge%2 else 3
        for i in range(n+1):
            if edge%2 and i in (0,n):
                continue
            t=-half+2*half*i/n
            s=1 if edge>=2 else -1
            xx,yy=(center+t,y+s*other) if edge%2==0 else (center+s*other,y+t)
            box(STONE,xx,yy,.61,.44,.43,.4)
            box(TIMBER,xx,yy,1.82,.225,.235,2.23)
            for side in (-1,1):
                if i==0 and side<0 or i==n and side>0: continue
                dx,dy=(side*.52,0) if edge%2==0 else (0,side*.52)
                beam('Oak',(xx,yy,2.32),(xx+dx,yy+dy,2.90),.11)
    front=y-d/2
    arched_panel(center,front,.44,1.65,2.32,door=True)
    e=steps(center,-9.67,y-veranda_d/2+.035,2.57)
    group('Dispensary sign and mortar')
    # Hanging apothecary plaque outside the gallery shade.
    yy=y-veranda_d/2-.06
    xx=center+1.67
    box('Oak',xx,yy,3.52,.19,.22,1.51)
    beam('Iron',(xx,yy,4.19),(xx+1.63,yy,4.19),.15)
    beam('Iron',(xx,yy,3.71),(xx+.65,yy,4.19),.105)
    for dx in (.42,1.26):
        box('Iron',xx+dx,yy,3.96,.063,.066,.46)
    sign(xx+.84,yy,3.12,1.28,'Sign_Herb')
    bx,by=center-3.63,y-veranda_d/2+.27
    lathe(STONE,bx,by,[(.42,.59),(.57,.61),(.65,.44),(1.18,.36),(1.35,.58)],16)
    lathe('Brass',bx,by,[(1.31,.43),(1.46,.47),(1.64,.69),(1.95,.80),(2.04,.81),
                           (2.06,.70),(1.88,.63),(1.64,.18)],24)
    beam('Oak',(bx+.1,by,1.69),(bx+.72,by+.12,2.64),.24)
    group('Louvred ridge turret and healing banner')
    lathe('Copper',center,y,[(9.29,1.04),(9.73,.96)],8)
    lathe(TIMBER,center,y,[(9.64,.80),(10.94,.80)],8)
    for zz in (9.85,10.12,10.39,10.66):
        lathe('Oak',center,y,[(zz,.92),(zz+.14,.81)],8)
    spire(center,y,10.94,1.23,1.37,'Roof_Clinic')
    pole=center
    lathe('Brass',pole,y,[(12.13,.085),(15.11,.085),(15.23,.16),(15.39,.051)],12)
    # Continuous sewn banner, with a contrasting cross on both faces.
    fx=[0,.38,.88,1.38,1.88,2.69]
    fz=[0,.19,.67,1.15,1.63,1.82]
    verts=[(pole+x,y+min(x,1)*.21*sin(x*2.15+z*.39),13.11+z+.095*sin(2*x)) for z in fz for x in fx]
    for j in range(5):
        for i in range(5):
            color='Canvas_Green' if (j in (1,2,3) and i==2 or j==2 and i in (1,3)) else 'Linen'
            k=j*6+i
            mesh(color,[verts[l] for l in (k,k+1,k+7,k+6)],[(0,1,2,3)])
    greenhouse()
    return e


def woody(path,radii,n=9,mat='Bark'):
    """Tapered continuous branch with a transported cross section at bends."""
    p=list(map(Vector,path))
    vs=[]
    for j,(point,r) in enumerate(zip(p,radii)):
        tangent=(p[min(j+1,len(p)-1)]-p[max(0,j-1)]).normalized()
        normal=tangent.cross(Vector((0,1,0)))
        if normal.length<.05:
            normal=tangent.cross(Vector((1,0,0)))
        normal.normalize()
        other=tangent.cross(normal)
        for i in range(n):
            a=i*2*pi/n
            vs.append(point+(cos(a)*normal+sin(a)*other)*r*(1+.07*cos(3*a+.33*j)))
    fs=[(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i)
        for j in range(len(p)-1) for i in range(n)]
    mesh(mat,vs,[tuple(reversed(range(n))),*fs,tuple(range(len(vs)-n,len(vs)))])


def crown(center,radii,rng):
    c=Vector(center)
    rx,ry,rz=radii
    phase=rng.random()*2*pi
    n=11
    vs=[c+Vector((0,0,-rz))]
    for row,(z,r) in enumerate([(-.67,.66),(-.17,1),(.38,.92),(.74,.57)]):
        for i in range(n):
            a=2*pi*(i+(row%2)*.44)/n+phase
            k=r*(.87+.22*rng.random())
            vs.append(c+Vector((rx*k*cos(a),ry*k*sin(a),rz*(z+rng.uniform(-.10,.1)))))
    vs.append(c+Vector((.11*rx,-.07*ry,rz)))
    fs=[(0,1+(i+1)%n,1+i) for i in range(n)]
    for j in range(3):
        for i in range(n):
            a=1+j*n+i
            b=1+j*n+(i+1)%n
            fs.extend([(a,b,b+n),(a,b+n,a+n)])
    fs.extend((1+3*n+i,1+3*n+(i+1)%n,len(vs)-1) for i in range(n))
    mesh('Foliage',vs,fs)
    # Lobed peripheral leaf sprays break the silhouette at canopy scale.
    for i in range(19):
        a=2*pi*i/19+phase
        k=rng.uniform(-.50,.70)
        r=(1-k*k)**.5
        root=c+Vector((rx*r*.65*cos(a),ry*r*.65*sin(a),rz*k))
        u=Vector((-sin(a),cos(a),.1))*rng.uniform(.49,.77)
        v=Vector((cos(a)*.64,sin(a)*.64,rng.uniform(.55,.96)))*rng.uniform(.72,1.06)
        mesh('Canopy_Card',[root-u,root+u,root+u+v,root-u+v],[(0,1,2,3)])


def spirit_tree():
    group('The elder tree')
    rng=random.Random(4001)
    p=[(.16,-.22,.02),(.18,-.23,.72),(-.57,-.36,2.18),(-.69,-.03,4.55),
       (-.03,.46,6.66),(.40,.81,9.17),(-.37,1.02,11.57),(-.94,.51,13.78),
       (-.61,1.02,15.74),(.47,1.34,17.76),(.26,1.32,19.14)]
    woody(p,[1.64,1.28,1.04,.91,.8,.66,.58,.47,.36,.22,.09],13)
    for i in range(11):
        a=i*2*pi/11+rng.uniform(-.1,.1)
        length=rng.uniform(2.3,4.1)
        path=[(.10+.65*cos(a),-.22+.65*sin(a),1.28),
              (.11+1.19*cos(a+.13),-.25+1.19*sin(a+.13),.70),
              (.1+length*.66*cos(a),-.22+length*.66*sin(a),.31),
              (.1+length*cos(a-.18),-.22+length*sin(a-.18),.08)]
        woody(path,[.37,.38,.22,.043],7)
    for i in range(11):
        a=2*pi*i*.38197
        j=3+i//2
        o=Vector(p[j])
        reach=6.2-(j-3)*.54+rng.uniform(-.4,.35)
        z=13.12+(j-3)*1.06+rng.uniform(-.55,.77)
        def point(distance,ang,height):
            return Vector((o.x+distance*cos(ang),o.y+distance*sin(ang),height))
        kink=point(reach*.55,a-.16,o.z+1.72)
        fork=point(reach*.79,a+.03,z-1.93)
        tip=point(reach,a+.13,z)
        woody([o,kink,fork,tip],[.53-(j-3)*.041,.38,.26,.074])
        crown(tip,(rng.uniform(1.93,2.55),rng.uniform(1.82,2.43),rng.uniform(1.04,1.47)),rng)
        twig=point(reach*.89,a-.49,z+.91)
        woody([kink,(kink+twig)*.5+Vector((.2,.1,.43)),twig],[.29,.16,.06])
        crown(twig,(1.76,1.96,1.24),rng)
    crown(p[-1],(2.27,2.08,1.53),rng)
    group('Spirit lights')
    for a,r,z,size in [(-1.7,3.4,6.66,.34),(-.65,4.55,8.89,.42),(2.86,4.92,10.94,.32),
                         (-2.05,5.51,11.48,.29),(1.44,3.91,13.34,.32),(-.98,2.93,5.16,.25),
                         (-2.34,3.93,7.85,.37)]:
        x,y=r*cos(a),r*sin(a)
        lathe('Spirit pearl',x,y,[(z+size*k,size*t) for k,t in
              [(-1,.08),(-.73,.69),(0,1),(.63,.79),(.97,.21),(1.18,.04)]],12)
        for s in (-1,1):
            woody([(x+s*.42*size,y,z-.07*size),(x+s*.98*size,y-.03,z+.47*size),
                   (x+s*.91*size,y,z+1.58*size)],[size*.26,size*.23,size*.035],6,'Glass_Green')


def academy():
    roof='Roof_SpiritAcademy_Lv5'
    n=34
    angles=[radians(-59)+radians(298)*i/n for i in range(n+1)]
    def co(a,r,z):
        return (r*cos(a),.30+r*.90*sin(a),z)
    def band(mat,profile):
        rings=[[co(a,r,z) for r,z in profile] for a in angles]
        w=len(profile)
        vs=sum(rings,[])
        faces=[(j*w+i,(j+1)*w+i,(j+1)*w+(i+1)%w,j*w+(i+1)%w) for j in range(n) for i in range(w)]
        mesh(mat,vs,[tuple(reversed(range(w))),*faces,tuple(range(len(vs)-w,len(vs)))])
    outer,inner=11.69,7.25
    group('Crescent cloister')
    band(BASE,[(inner-.14,0),(outer+.13,0),(outer+.13,.51),(inner-.14,.51)])
    band(STONE,[(inner,.47),(outer,.47),(outer,2.78),(inner,2.78)])
    band('Weathering',[(inner-.015,.49),(outer+.018,.49),(outer+.018,1.03),(inner-.015,1.03)])
    band('Plaster',[(inner,2.74),(outer,2.74),(outer,4.54),(inner,4.54)])
    for z in (2.77,4.42):
        band(TIMBER,[(inner-.072,z-.08),(outer+.072,z-.08),(outer+.072,z+.08),(inner-.072,z+.08)])
    group('Curved moss-tile roofs')
    band(roof,[(inner-.47,4.55),(9.43,6.94),(outer+.58,4.55),(outer+.58,4.42),
               (9.43,6.76),(inner-.47,4.42)])
    for r,z in [(outer+.56,4.47),(inner-.46,4.47),(9.43,6.94)]:
        band('Oak',[(r-.07,z-.08),(r+.07,z-.08),(r+.07,z+.08),(r-.07,z+.08)])
    for a in (angles[0],angles[-1]):
        for r in (inner-.46,outer+.58):
            beam(TIMBER,co(a,r,4.5),co(a,9.43,6.94),.18 if r<9 else .20)
        x,y,_=co(a,9.44,0)
        # The end gables close the roof triangle all the way to the wall head.
        mesh('Plaster',[co(a,inner,4.51),co(a,outer,4.51),co(a,9.43,6.88)],[(0,1,2)])
        beam(TIMBER,co(a,9.43,4.46),co(a,9.43,6.88),.17)
    group('Bay frames and courtyard windows')
    for i,a in enumerate(angles):
        for r,s in [(outer,1),(inner,-1)]:
            x,y,_=co(a,r,0)
            beam(TIMBER,(x,y,2.69),(x,y,4.55),.16,.18)
            if i==n: continue
            b=angles[i+1]
            mid=(a+b)/2
            target=co(mid,r,4.44)
            beam(TIMBER,(x,y,3.49),target,.13)
            if i%2:
                x,y,_=co(mid,r*cos((b-a)/2),0)
                angle=atan2(sin(mid),.90*cos(mid))+pi/2+(pi if s<0 else 0)
                window(x,y,2.02,angle,'Window_Green',shutters=False)
    for i in [2,6,11,15,20,24,28,32]:
        a=angles[i]
        for r in (inner,outer):
            s=1 if r==outer else -1
            vine=[co(a+.10,r+s*.23,.12),co(a+.04,r+s*.06,1.24),
                  co(a+.08,r+s*.012,2.39),co(a-.015,r+s*.018,3.41),
                  co(a,r+s*.13,4.23),co(a-.047,r+s*.46,4.57),
                  co(a-.017,r-s*.56,5.53),co(a+.048,r-s*1.42,6.30)]
            woody(vine,[.20,.16,.12,.117,.10,.096,.083,.034],7)
            for idx in (2,3,5,6):
                x,y,z=vine[idx]
                leaf(x,y,z,a,.52,.30)
    group('Gate of the sapling')
    y=-9.79
    for s in (-1,1):
        x=s*1.64
        lathe(BASE,x,y,[(0,.56),(.26,.61),(.43,.50),(.71,.43)],8)
        woody([(x,y,.63),(x+s*.13,y,1.49),(x+s*.02,y,2.62),(x-s*.13,y,4.16)],
               [.34,.29,.27,.22],8,'Oak')
        woody([(x,y,2.16),(x-s*.32,y,3.12),(x-s*1.3,y,3.94)], [.21,.15,.09],7)
        # Woven fences tie the gate to the terminal bays enclosing the front court.
        end=Vector(co(angles[0 if s==1 else -1],9.18,0))
        for z in (1.03,1.87):
            beam('Oak',(x+s*.13,y,z),(end.x,end.y,z+.13),.17)
        for frac in (.34,.68):
            point=Vector((x,y,0)).lerp(end,frac)
            lathe(TIMBER,point.x,point.y,[(0,.15),(2.2,.14),(2.42,.035)],7)
    beam(TIMBER,(-1.84,y,4.04),(1.82,y,4.04),.36,.43)
    hip(0,y,4.46,1.92,4.11,1.01,roof)
    sign(0,y-.20,3.93,1.63,'Sign_Spirit')
    e=steps(0,-11.48,y+.13,2.82)
    group('Roof lantern')
    a=angles[12]
    x,y,_=co(a,9.43,0)
    lathe(TIMBER,x,y,[(6.32,.55),(7.55,.55)],8)
    for z in (7.02,7.25,7.48):
        lathe('Oak',x,y,[(z,.66),(z+.13,.55)],8)
    spire(x,y,7.59,.87,.94,roof)
    spirit_tree()
    return e
def separate_joinery():
    """Set touching joinery faces at distinct depths while keeping the solid edges joined."""
    planes=defaultdict(list)
    for chunks in parts.values():
        for mat,vs,faces in chunks:
            constraints=[[] for _ in vs]
            moved=False
            for face in faces:
                polygon=[vs[k] for k in face]
                normal=geometry.normal(polygon)
                axis=max(range(3),key=lambda k:abs(normal[k]))
                if normal[axis]<0:
                    normal=-normal
                key=tuple(round(k,4) for k in normal)
                level=normal.dot(polygon[0])
                u,v=[k for k in range(3) if k!=axis]
                bounds=(min(p[u] for p in polygon),max(p[u] for p in polygon),
                        min(p[v] for p in polygon),max(p[v] for p in polygon))
                adjacent=[z for z,(a,b,c,d) in planes[key]
                          if b>bounds[0]+.0001 and a<bounds[1]-.0001
                          and d>bounds[2]+.0001 and c<bounds[3]-.0001]
                target=level
                # Inset or raise the underside at a ground join, never below the plot.
                while any(abs(target-z)<.0016 for z in adjacent):
                    target+=.0025
                planes[key].append((target,bounds))
                for k in face:
                    constraints[k].append((normal,target-level))
                moved|=target!=level
            if moved:
                for i,eqs in enumerate(constraints):
                    normals,offsets=zip(*eqs)
                    vs[i]+=Vector(np.linalg.lstsq(normals,offsets,rcond=.00001)[0])


def assemble(collection):
    separate_joinery()
    validate_support()
    for label, chunks in parts.items():
        verts,faces,mats,indices=[],[],[],[]
        for name,vs,fs in chunks:
            if name not in mats:
                mats.append(name)
            faces.extend(tuple(i+len(verts) for i in f) for f in fs)
            indices.extend([mats.index(name)]*len(fs))
            verts.extend(vs)
        data=bpy.data.meshes.new(label)
        data.from_pydata(verts,[],faces)
        data.update()
        obj=bpy.data.objects.new(label,data)
        collection.objects.link(obj)
        uv=data.uv_layers.new()
        for mat in mats:
            data.materials.append(material(mat))
        for p,idx in zip(data.polygons,indices):
            p.material_index=idx
            n=p.normal
            axis=max(range(3),key=lambda i:abs(n[i]))
            for k,vi in enumerate(p.vertices):
                x,y,z=verts[vi]
                coords=[(y,z),(x,z),(x,y)][axis]
                uv.data[p.loop_start+k].uv=([(0,0),(1,0),(1,1),(0,1)][k] if (mats[idx].startswith('Sign_') or mats[idx] in ('Canopy_Card','Herb leaf')) else tuple(v*.5 for v in coords))


def coplanar_pairs(collection):
    """Count intersecting polygon pairs on the final triangulated render surface."""
    tolerance = 0.00005
    cells = defaultdict(list)
    overlaps = set()
    for obj in collection.objects:
        if obj.type != 'MESH':
            continue
        data = obj.data
        data.calc_loop_triangles()
        for tri in data.loop_triangles:
            face = (obj.name, tri.polygon_index)
            pts = [obj.matrix_world @ data.vertices[i].co for i in tri.vertices]
            normal = (pts[1]-pts[0]).cross(pts[2]-pts[0]).normalized()
            if normal.length < .5:
                continue
            axis = max(range(3), key=lambda i: abs(normal[i]))
            a,b = (axis+1)%3,(axis+2)%3
            low,high = [tuple(math.floor(f(v[i] for v in pts)/3) for i in range(3)) for f in (min,max)]
            keys = [(x,y,z) for x in range(low[0],high[0]+1)
                    for y in range(low[1],high[1]+1) for z in range(low[2],high[2]+1)]
            seen = set()
            for key in keys:
                for other, vertices, other_normal in cells[key]:
                    if other == face or id(vertices) in seen:
                        continue
                    seen.add(id(vertices))
                    if normal.cross(other_normal).length > tolerance:
                        continue
                    if any(abs(normal.dot(v-pts[0])) > tolerance for v in vertices):
                        continue
                    for triangle in (pts,vertices):
                        separated = False
                        for j,v in enumerate(triangle):
                            edge = triangle[j-1]-v
                            u,w = -edge[b],edge[a]
                            proj = [[u*p[a]+w*p[b] for p in t] for t in (pts,vertices)]
                            if min(map(max,proj))-max(map(min,proj)) <= tolerance*math.hypot(u,w):
                                separated = True
                                break
                        if separated:
                            break
                    else:
                        overlaps.add(tuple(sorted((face,other))))
            record = (face,pts,normal)
            for key in keys:
                cells[key].append(record)
    return overlaps


def preview(name):
    scene=bpy.context.scene
    scene.render.engine='BLENDER_EEVEE'
    scene.eevee.taa_render_samples=12
    scene.render.resolution_x=720
    scene.render.resolution_y=640
    scene.render.resolution_percentage=100
    world=bpy.data.worlds.new('Daylight')
    scene.world=world
    world.color=(.43,.46,.5)
    bpy.ops.object.light_add(type='SUN')
    sun=bpy.context.object
    sun.rotation_euler=(.48,-.55,-.3)
    sun.data.energy=3.1
    sun.data.angle=.2
    bpy.ops.object.camera_add()
    cam=bpy.context.object
    scene.camera=cam
    cam.data.type='ORTHO'
    path=ROOT/'Artifacts/TownModels'/name
    path.mkdir(parents=True,exist_ok=True)
    for title,direction in [('left',(-.65,-.76,1)),('right',(.65,-.76,1)),('top',(0,0,1)),('front',(0,-1,0)),('comparison',(.3,-1,.74))]:
        if title=='comparison':
            bpy.ops.import_scene.fbx(filepath=str(CITY/'Models/Fantasy_House.fbx'))
            for o in bpy.context.selected_objects:
                if o.parent is None:
                    o.location.x+=19
            for o in bpy.context.selected_objects:
                if o.type=='MESH':
                    for slot in o.material_slots:
                        mat=slot.material
                        if mat:
                            key=mat.name.removeprefix('Imported ').split('.')[0]
                            if (CITY/'Textures'/f'{key}_BaseColor.png').exists():
                                if not mat.get('town_pbr') and mat.name==key:
                                    mat.name='Imported '+key
                                slot.material=material(key)
            bpy.context.view_layer.update()
        points=[o.matrix_world@Vector(v) for o in scene.objects if o.type=='MESH' and o.name!='Review ground' for v in [v.co for v in o.data.vertices]]
        delta=Vector(direction).normalized()
        rot=(-delta).to_track_quat('-Z','Y')
        coords=[rot.inverted()@p for p in points]
        lo=Vector([min(p[i] for p in coords) for i in range(3)])
        hi=Vector([max(p[i] for p in coords) for i in range(3)])
        cam.location=rot@((lo+hi)/2)+delta*64
        cam.rotation_euler=rot.to_euler()
        cam.data.ortho_scale=max(hi.x-lo.x,(hi.y-lo.y)*720/640)*1.11
        ground=bpy.data.objects.get('Review ground')
        if not ground:
            bpy.ops.mesh.primitive_plane_add(size=300,location=(0,0,-.05))
            ground=bpy.context.object
            ground.name='Review ground'
            mat=bpy.data.materials.new('Warm neutral studio')
            mat.diffuse_color=(.39,.36,.30,1)
            ground.data.materials.append(mat)
        scene.render.filepath=str(path/(title+'.png'))
        bpy.ops.render.render(write_still=True)


def build(name,layout):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts.clear()
    c=bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(c)
    entrance=layout()
    assemble(c)
    e=bpy.data.objects.new(name+'_Entrance',None)
    c.objects.link(e)
    e.location=entrance
    overlaps = coplanar_pairs(c)
    print('COPLANAR',name,len(overlaps),sorted(overlaps)[:15],flush=True)
    for pair in sorted(overlaps)[:8]:
        for label,idx in pair:
            m=c.objects[label].data
            f=m.polygons[idx]
            print(label,idx,m.materials[f.material_index].name,tuple(f.center),tuple(f.normal))
    assert not overlaps, 'Coplanar faces remain'
    out=OUT/(name+'.blend')
    OUT.mkdir(exist_ok=True,parents=True)
    for img in bpy.data.images:
        if img.filepath:
            img.filepath=bpy.path.relpath(img.filepath,start=str(OUT))
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(out),relative_remap=False)
    pts=[v.co for o in c.objects if o.type=='MESH' for v in o.data.vertices]
    tris=sum(len(p.vertices)-2 for o in c.objects if o.type=='MESH' for p in o.data.polygons)
    print('MEASURE',name,[[round(f(p[i] for p in pts),2) for i in range(3)] for f in (min,max)],entrance,tris,flush=True)
    if '--mesh-only' not in sys.argv:
        preview(name)




def validate_support():
    # Check contact islands before grouping by architectural section.
    # BVH intersections detect the joinedery seams. The extra samples cover
    # enclosed tenons and small end points buried inside a wall or canopy.
    chunks=[(label,mat,vs,fs) for label,items in parts.items() for mat,vs,fs in items
            if label!='Spirit lights']
    bounds=[(Vector(tuple(min(p[i] for p in vs) for i in range(3))),
             Vector(tuple(max(p[i] for p in vs) for i in range(3)))) for _,_,vs,_ in chunks]
    trees=[BVHTree.FromPolygons(vs,fs,epsilon=.001) for _,_,vs,fs in chunks]
    parent=list(range(len(chunks)))
    def root(i):
        while parent[i]!=i:
            parent[i]=parent[parent[i]]
            i=parent[i]
        return i
    def enclosed(point,tree):
        loc,norm,_,dist=tree.find_nearest(point)
        return loc is not None and (dist<.001 or (point-loc).dot(norm)<-.0001)
    shared={}
    for i,(_,_,vs,_) in enumerate(chunks):
        for v in vs:
            key=tuple(round(x,5) for x in v)
            if key in shared:
                parent[root(i)]=root(shared[key])
            shared[key]=i
    order=sorted(range(len(chunks)),key=lambda i:bounds[i][0].x)
    active=[]
    for i in order:
        lo,hi=bounds[i]
        active=[j for j in active if bounds[j][1].x>=lo.x-.001]
        for j in active:
            a,b=bounds[j]
            if root(i)==root(j) or hi.y<a.y-.001 or hi.z<a.z-.001 or lo.y>b.y+.001 or lo.z>b.z+.001:
                continue
            if trees[i].overlap(trees[j]) or (
                    all(lo[k]<=a[k] and hi[k]>=b[k] for k in range(3)) and enclosed(chunks[j][2][0],trees[i])) or (
                    all(a[k]<=lo[k] and b[k]>=hi[k] for k in range(3)) and enclosed(chunks[i][2][0],trees[j])):
                parent[root(i)]=root(j)
        active.append(i)
    ground={root(i) for i,(lo,hi) in enumerate(bounds) if lo.z<=.003}
    floating=[(i,label,mat,tuple(round(v,2) for v in bounds[i][0])) for i,(label,mat,vs,fs) in enumerate(chunks) if root(i) not in ground]
    print('FLOATING',len(floating),floating[:90],flush=True)
    assert not floating, 'Unattached detail'
    

if __name__=='__main__':
    layouts={'Church':church,'Clinic':clinic,'SpiritAcademy_Lv5':academy}
    args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    for name in [a for a in args if a in layouts] or layouts:
        build(name,layouts[name])
