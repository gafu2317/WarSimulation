"""Build the tournament amphitheatre, drill court and watch keep in Blender 5."""
import argparse
from contextlib import contextmanager
import json
from math import cos, sin, pi, atan2, radians
from pathlib import Path
import sys

import bpy
import bmesh
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[4]
ASSETS = ROOT / "Assets/Models/Kingdom/CityV2"
DEST = ROOT / "Art/RoleFacilities/TownModels"
PROOFS = ROOT / "Artifacts/TownModels"
ROOFS = {"Arena": ("Roof_Clay", "b0603a"), "WarriorAcademy_Lv5": ("Roof_Clay", "7a2f2a"),
         "Guardhouse": ("Roof_Slate", "4e6275")}
IDENTITY = Matrix.Identity(4)
frame = IDENTITY
parts = []
mats = {}
Z = Vector((0, 0, 1))


@contextmanager
def at(x=0, y=0, z=0, angle=0):
    global frame
    old = frame
    frame = frame @ Matrix.Translation((x, y, z)) @ Matrix.Rotation(angle, 4, 'Z')
    try:
        yield
    finally:
        frame = old


def material(name):
    if name in mats:
        return mats[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    ns = m.node_tree.nodes
    link = m.node_tree.links.new
    shader = next(n for n in ns if n.type == 'BSDF_PRINCIPLED')
    texture = ROOFS[facility][0] if name == roof else name
    for kind in ('BaseColor', 'Normal', 'Roughness'):
        n = ns.new('ShaderNodeTexImage')
        n.image = bpy.data.images.load(str(ASSETS / 'Textures' / f'{texture}_{kind}.png'), check_existing=True)
        out = n.outputs['Color']
        n.location = (-720, {'BaseColor': 260, 'Normal': -260, 'Roughness': 0}[kind])
        if kind != 'BaseColor':
            n.image.colorspace_settings.name = 'Non-Color'
        if kind == 'BaseColor' and name == roof:
            grey = ns.new('ShaderNodeRGBToBW')
            tint = ns.new('ShaderNodeMixRGB')
            tint.blend_type = 'MULTIPLY'
            tint.inputs[0].default_value = 1
            rgb = [int(ROOFS[facility][1][i:i + 2], 16) / 255 for i in (0, 2, 4)]
            color = tuple(((v + .055) / 1.055) ** 2.4 for v in rgb) + (1,)
            tint.inputs[2].default_value = m.diffuse_color = color
            grey.location, tint.location = (-490, 300), (-280, 300)
            link(out, grey.inputs[0])
            link(grey.outputs[0], tint.inputs[1])
            out = tint.outputs[0]
        if kind == 'Normal':
            normal = ns.new('ShaderNodeNormalMap')
            normal.inputs['Strength'].default_value = .48
            normal.location = (-270, -200)
            link(out, normal.inputs['Color'])
            out = normal.outputs[0]
        link(out, shader.inputs['Base Color' if kind == 'BaseColor' else kind])
    if name in ('Iron', 'Brass', 'Copper'):
        shader.inputs['Metallic'].default_value = .38
    mats[name] = m
    return m


def solid(name, mat, coords, faces):
    mesh = bpy.data.meshes.new(name)
    vertices = [frame @ Vector(p) for p in coords]
    for v in vertices:
        v.z = max(0, v.z)
    mesh.from_pydata(vertices, [], faces)
    mesh.materials.append(material(mat))
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    operands.objects.link(obj)
    parts.append(obj)
    return obj


def loft(label, mat, rings):
    n = len(rings[0])
    faces = [tuple(reversed(range(n))), tuple(range((len(rings) - 1) * n, len(rings) * n))]
    for j in range(len(rings) - 1):
        for i in range(n):
            a, b = j*n+i, j*n+(i+1)%n
            faces.append((a,b,b+n,a+n))
    return solid(label, mat, [v for r in rings for v in r], faces)


def box(label, mat, x, y, z, w, d, h):
    return loft(label, mat, [[(x+i*w/2,y+j*d/2,k) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]
                             for k in [z,z+h]])


def profile(label, mat, points, y, depth):
    return loft(label, mat, [[(x, yy, z) for x,z in points] for yy in (y-depth/2,y+depth/2)])


def spar(label, mat, a, b, width, depth=None, sides=4):
    a,b = Vector(a),Vector(b)
    axis = (b-a).normalized()
    u = axis.cross(Vector((0,1,0)))
    if u.length < .01:
        u = axis.cross(Z)
    u.normalize()
    v = axis.cross(u).normalized()
    if sides == 4:
        section = [(i*width/2,j*(depth or width)/2) for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))]
    else:
        section = [(cos(t*2*pi/sides)*width/2,sin(t*2*pi/sides)*(depth or width)/2) for t in range(sides)]
    loft(label, mat, [[p+u*i+v*j for i,j in section] for p in (a,b)])


def drum(label, mat, x, y, courses, sides=8, phase=pi/8):
    loft(label, mat, [[(x+r*cos(phase+i*2*pi/sides),y+r*sin(phase+i*2*pi/sides),z)
                       for i in range(sides)] for z,r in courses])


def wall(x,y,w,d,h):
    box('Stone foot','Fieldstone',x,y,0,w+.26,d+.26,.48)
    box('Damp course','Weathering',x,y,.47,w+.09,d+.09,.22)
    box('Ashlar','Limestone',x,y,.68,w,d,h-.68)
    for i in (-1,1):
        for j in (-1,1):
            for k in range(int((h-.7)/.68)):
                box('Bonded quoin','Fieldstone' if k%3==0 else 'Limestone',
                    x+i*(w/2-.18),y+j*(d/2-.18),.7+.68*k,
                    .62 if k%2 else .82,.82 if k%2 else .62,.61)


def casement(x,y,z,shutters=True):
    box('Stooled sill','Limestone',x,y-.12,z,1.35,.47,.15)
    box('Oak jamb','DarkTimber',x,y-.07,z+.14,1.14,.26,1.43)
    box('Honey glass','Window_Amber',x,y-.216,z+.25,.87,.06,1.15)
    box('Mullion','Oak',x,y-.254,z+.24,.08,.05,1.17)
    box('Transom','Oak',x,y-.255,z+.91,.87,.052,.08)
    box('Drip lintel','DarkTimber',x,y-.105,z+1.54,1.37,.37,.16)
    if shutters:
        for s in (-1,1):
            with at(x+s*.68,y-.035,z+.25,s*.24):
                box('Opened shutter','Door_Oak',0,0,0,.29,.13,1.14)
                for h in (.12,.9):
                    box('Hinge strap','Iron',0,-.067,h,.26,.035,.065)


def door(x,y,z=0):
    box('Threshold','Limestone',x,y-.27,z,1.98,.74,.16)
    profile('Stone door surround','Fieldstone',arch_outline(1.0,z+.16,z+1.72),y, .38)
    profile('Panelled oak door','Door_Oak',arch_outline(.81,z+.15,z+1.71),y-.195,.06)
    for h in (.45,1.52):
        box('Strap hinge','Iron',x-.32,y-.234,z+h,.81,.035,.085)
    box('Door latch','Brass',x+.51,y-.24,z+1.06,.18,.07,.12)


def arch_outline(r, base, spring):
    return [(-r,base),(r,base)]+[(r*cos(i*pi/12),spring+r*sin(i*pi/12)) for i in range(13)]


def portal(w,depth,r,spring,top,base=0):
    # Separate spandrels meet above the crown, keeping the portal genuinely open.
    for s in (-1,1):
        pts=[(s*r,base),(s*w/2,base),(s*w/2,top),(0,top),(0,spring+r)]
        pts += [(s*r*cos(i*pi/24),spring+r*sin(i*pi/24)) for i in range(11,-1,-1)]
        profile('Vault spandrel','Limestone',pts,0,depth)
    for j in range(13):
        a,b = j*pi/13+.009,(j+1)*pi/13-.009
        outer = r+(.47 if j==6 else .31)
        pts=[(rr*cos(t),spring+rr*sin(t)) for rr,t in ((r-.035,a),(outer,a),(outer,b),(r-.035,b))]
        profile('Arch keystone' if j==6 else 'Wedge stone','Fieldstone' if j%4==1 else 'Limestone',pts,-depth/2,.22)
    for s in (-1,1):
        box('Springer capital','Limestone',s*(r+.17),-depth/2,spring-.16,.65,.38,.22)


def timber_face(w,z,h):
    box('Sill beam','DarkTimber',0,0,z,w+.08,.2,.21)
    box('Wall plate','DarkTimber',0,0,z+h-.16,w+.1,.21,.2)
    bays = max(1,round(w/2.7))
    for i in range(bays+1):
        x = -w/2+i*w/bays
        box('Principal post','DarkTimber',x,-.02,z,.18,.22,h)
        if i < bays:
            for s in (-1,1):
                q = x if s==1 else x+w/bays
                spar('Curved brace foot','DarkTimber',(q+s*.05,0,z+h-1.12),
                     (q+s*.82,0,z+h-.12),.145,.15)


def gable(w,d,eave,rise):
    with at(angle=pi/2):
        profile('Gable infill','Plaster',[(-d/2,eave-.12),(d/2,eave-.12),(0,eave+rise-.14)],0,w)
        profile('Tile slopes',roof,[(-d/2-.36,eave-.2),(0,eave+rise-.12),(d/2+.36,eave-.2),
                (d/2+.36,eave+.04),(0,eave+rise+.14),(-d/2-.36,eave+.04)],0,w+.76)
    for s in (-1,1):
        box('Fascia','DarkTimber',0,s*(d/2+.32),eave-.29,w+.78,.16,.27)
        for j in (-1,1):
            spar('Barge board','DarkTimber',(j*(w/2+.36),s*(d/2+.33),eave-.09),
                 (j*(w/2+.36),0,eave+rise-.005),.19,.19)
    box('Ridge roll',roof,0,0,eave+rise+.08,w+.86,.31,.16)


def chimney(x,y,z):
    box('Chimney stock','Brick',x,y,z,.72,.72,2.15)
    box('Chimney neck','Limestone',x,y,z+1.88,.84,.84,.14)
    box('Chimney cap','Limestone',x,y,z+2.12,.92,.92,.17)
    drum('Flue pot','Terracotta',x,y,[(z+2.28,.27),(z+2.69,.22),(z+2.74,.27)],8)
    drum('Flue throat','Iron',x,y,[(z+2.735,.165),(z+2.749,.17)],8)


def pennant(x,y,z,height,color='Canvas_Red',size=1):
    spar('Standard stave','DarkTimber',(x,y,z),(x,y,z+height),.12,.12,8)
    drum('Gilded finial','Brass',x,y,[(z+height-.06,.045),(z+height+.08,.115),(z+height+.35,.012)],8)
    # A wavy forked pennon, attached at its luff.
    with at(x,y,z+height-.12):
        for a,b in [(0,.62),(.62,1.24),(1.24,1.94)]:
            def ring(s):
                q = s/1.94
                v = .21*sin(q*pi*2)
                top = .12*sin(q*pi*2)-.11*q
                low = top-size*(.78*(1-q)+.08)
                return [(s*size,v-.025,low),(s*size,v+.025,low),
                        (s*size,v+.025,top),(s*size,v-.025,top)]
            loft('Windblown pennon',color,[ring(a),ring(b)])


def sword(x,y,z,angle,size):
    # Front-facing broad blade silhouette with separate quillons and pommel.
    def path(points):
        return [(x+size*(u*cos(angle)+v*sin(angle)),z+size*(-u*sin(angle)+v*cos(angle))) for u,v in points]
    profile('Chased blade','Limestone',path([(-.09,.54),(.09,.54),(.145,1.77),(0,2.14),(-.145,1.77)]),y,.11)
    profile('Sword hilt','Brass',path([(-.1,.02),(-.062,.14),(-.062,.48),(-.31,.41),(-.32,.52),
            (-.10,.61),(.10,.61),(.32,.52),(.31,.41),(.062,.48),(.062,.14),(.10,.02),(0,-.065)]),y-.014,.13)


def shield(x,y,z,w,h,mat='Canvas_Red'):
    outline=[(-.48,.94),(0,1),(.48,.94),(.455,.47),(.33,.21),(0,0),(-.33,.21),(-.455,.47)]
    for scale,dy,surface in [(1,0,'DarkTimber'),(.96,-.09,'Brass'),(.87,-.16,mat)]:
        profile('Escutcheon',surface,[(x+u*w*scale,z+h*(.5+(v-.5)*scale)) for u,v in outline],y+dy,.17)


def spear(x,y,z,angle,size=1):
    def p(d):return (x+sin(angle)*d,y,z+cos(angle)*d)
    spar('Spear shaft','Oak',p(0),p(size*2.72),.095*size,.095*size,8)
    def blade(u,v): return (x+size*(u*cos(angle)+v*sin(angle)),z+size*(-u*sin(angle)+v*cos(angle)))
    profile('Leaf spearhead','Limestone',[blade(u,v) for u,v in ((0,2.54),(.13,2.83),(0,3.4),(-.13,2.83))],y,.09)
    spar('Spear socket','Brass',p(size*2.49),p(size*2.71),.14*size,.14*size,8)


def battlements(w,d,z):
    box('Corbel table','Fieldstone',0,0,z-.35,w+.34,d+.34,.2)
    box('Battlement walk','Limestone',0,0,z-.17,w+.55,d+.55,.31)
    for yy,span in [(d/2,w),(-d/2,w)]:
        box('Parapet','Limestone',0,yy,z+.13,span+.28,.45,.49)
        n=max(2,round(span/1.6))
        for k in range(n+1):
            box('Crenel merlon','Limestone',(k/n-.5)*span,yy,z+.58,.72,.5,.65)
    for xx in (-w/2,w/2):
        box('Parapet','Limestone',xx,0,z+.13,.45,d,.49)
        n=max(2,round(d/1.6))
        for k in range(1,n):
            box('Crenel merlon','Limestone',xx,(k/n-.5)*d,z+.58,.5,.72,.65)


def ring_sector(label,mat,a,b,inner,outer,z0,z1):
    loft(label,mat,[[(r*sin(t),-r*cos(t),z) for r,t in ((inner,a),(outer,a),(outer,b),(inner,b))]
                    for z in (z0,z1)])


def awning(a,b):
    # Each gore droops between the radial rafters. The inner lip has a gold-fringed valance.
    def panel(t,r,h):
        return (r*sin(t),-r*cos(t),h)
    def edge(t,r1,r2,h1,h2):
        return [panel(t,r1,h1),panel(t,r2,h2),panel(t,r2,h2-.066),panel(t,r1,h1-.066)]
    for j in range(6):
        ta,tb=[a+(b-a)*k/6 for k in (j,j+1)]
        def heights(t):
            u=(t-a)/(b-a)
            return 7.9-.43*sin(u*pi),9.02-.26*sin(u*pi)
        ha,hb=heights(ta),heights(tb)
        loft('Red sailcloth','Canvas_Red',[edge(t,11.15,16.42,*h) for t,h in [(ta,ha),(tb,hb)]])
        def fringe(t,h):
            dip=.35+.19*sin((t-a)/(b-a)*3*pi)**2
            return [panel(t,11.14,h-.04),panel(t,11.20,h-.04),panel(t,11.20,h-dip),panel(t,11.14,h-dip)]
        loft('Scalloped valance','Canvas_Gold',[fringe(ta,ha[0]),fringe(tb,hb[0])])
    for t in (a,b):
        spar('Velarium spar','DarkTimber',panel(t,10.92,7.83),panel(t,16.69,9.04),.115,.13)
        spar('Mast','Oak',panel(t,16.4,7.03),panel(t,16.4,9.39),.17,.17,8)
        spar('Diagonal stay','Oak',panel(t,16.4,7.35),panel(t,14.25,8.51),.12,.12)
        drum('Mast ferrule','Brass',*panel(t,16.4,0)[:2],[(9.26,.113),(9.43,.09)],8)


def gate_turret(x,y):
    with at(x,y):
        drum('Octagonal plinth','Fieldstone',0,0,[(0,1.94),(.54,1.94),(.78,1.74)],8)
        drum('Gate tower','Limestone',0,0,[(.76,1.74),(6.8,1.64),(7.21,1.88)],8)
        for h in (3.16,6.98):
            drum('Tower string course','Fieldstone',0,0,[(h,1.8),(h+.17,1.84),(h+.26,1.72)],8)
        drum('Gallery plinth','DarkTimber',0,0,[(7.19,1.94),(7.53,1.94)],8)
        for k in range(8):
            q=pi/8+k*pi/4
            x1,y1=1.63*cos(q),1.63*sin(q)
            spar('Gallery post','Oak',(x1,y1,7.5),(x1,y1,9.72),.23,.23)
            u=q+pi/4
            p=(1.63*cos(u),1.63*sin(u))
            spar('Gallery balustrade','DarkTimber',(x1,y1,8.1),(*p,8.1),.16,.16)
            for t in (.29,.64):
                xx=x1*(1-t)+p[0]*t
                yy=y1*(1-t)+p[1]*t
                spar('Baluster','Oak',(xx,yy,7.49),(xx,yy,8.17),.11,.11)
            spar('Gallery knee','DarkTimber',(x1,y1,8.92),((x1+p[0])/2,(y1+p[1])/2,9.68),.14,.14)
        drum('Gallery eaves','DarkTimber',0,0,[(9.59,1.78),(9.81,2.04)],8)
        drum('Faceted turret hood',roof,0,0,[(9.79,2.12),(10.25,1.51),(12.18,.19)],8)
        drum('Spire finial','Brass',0,0,[(12.15,.22),(12.43,.08)],8)
        pennant(0,0,12.37,1.48,size=.89)


def arena():
    n=24
    R=16.52
    da=2*pi/n
    with at(y=.48):
        for i in range(n):
            t=i*da
            a,b=t-da/2,t+da/2
            if i not in (0,1,n-1):
                with at(R*sin(t),-R*cos(t),0,t):
                    width=2*R*sin(pi/n)/cos(pi/n)
                    for base,spring,r,top in [(0,1.48,1.32,3.46),(3.68,4.91,1.40,6.85)]:
                        portal(width+.10,1.04,r,spring,top,base)
                    box('Arcade pier','Fieldstone',width/2-.24,0,0,.51,1.38,.48)
                    box('Pier pilaster','Limestone',width/2-.24,-.53,.45,.36,.26,6.48)
                for inner,outer,z0,z1,mat in [(15.78,17.33,3.42,3.72,'Fieldstone'),
                                               (15.77,17.31,6.82,7.09,'Fieldstone'),
                                               (15.9,17.30,7.07,7.30,'Limestone')]:
                    ring_sector('Arcade cornice',mat,a,b,inner,outer,z0,z1)
                if i%3 in (1,2) or i==12:
                    awning(a+.004,b-.004)
            if i in (0,):continue
            for j in range(7):
                inner=9.85+j*.85
                z=.68+j*.62
                if i in (4,8,12,16,20):
                    for k in range(2):
                        h=z-.30*(1-k)
                        ring_sector('Radial stair','Limestone',a,b,inner+k*.425,inner+(k+1)*.425,0,h)
                else:
                    ring_sector('Tier riser','Fieldstone',a,b,inner,inner+.857,0,z)
                    ring_sector('Bench nosing','Oak',a+.002,b-.002,inner-.085,inner+.78,z-.03,z+.12)
        # Gatehouse shoulder walls bridge the missing arcade, avoiding seats in the entry axis.
        for s in (-1,1):
            with at(s*5.12,-15.48,0,s*.35):
                wall(0,0,2.25,1.40,6.95)
        for s in (-1,1):
            gate_turret(s*3.62,-15.7)
        with at(0,-15.86):
            portal(6.68,2.27,2.13,2.25,7.22)
            box('Tournament cornice','Fieldstone',0,0,7.17,7.18,2.57,.37)
            # Two gathered lengths of cloth flank the opened triumphal arch.
            for s in (-1,1):
                profile('Gathered gate curtain','Canvas_Red',[(s*.28,7.17),(s*2.93,7.17),
                    (s*2.92,2.53),(s*2.48,2.29),(s*2.51,4.71),(s*1.98,5.49)],-1.25,.15)
                spar('Curtain tie','Brass',(s*2.43,-1.35,4.63),(s*2.94,-1.35,4.78),.13,.10)
            shield(0,-1.23,5.30,2.60,2.22)
            profile('Tournament helm','Brass',[(-.65,6.12),(-.62,6.69),(-.30,6.94),(.22,6.99),
                    (.47,6.81),(.67,6.45),(.29,6.46),(.32,5.84),(.04,5.99),(-.18,6.29),(-.44,6.00)],-1.48,.115)
            profile('Helmet plume','Canvas_Gold',[(-.48,6.86),(-.74,7.09),(-.95,7.06),(-.63,7.37),
                    (-.15,7.38),(.25,7.20),(.38,6.89),(0,6.93)],-1.47,.10)
        box('Gate threshold','Limestone',0,-16.86,0,4.48,1.77,.15)
    return (0,.48-16.86-.885,0)


def curtain(length,height):
    wall(0,0,length,.76,height)
    box('Wall coping','Fieldstone',0,0,height-.08,length+.06,1.01,.21)
    n=max(2,round(length/1.52))
    for j in range(n):
        box('Broad merlon','Limestone',((j+.5)/n-.5)*length,0,height+.10,.76,.80,.62)
    for x in (-length/3,0,length/3):
        box('Battered pier foot','Fieldstone',x,0,0,.76,1.53,.56)
        box('Wall buttress','Limestone',x,0,.53,.57,1.21,height-.38)


def barracks(w,d):
    wall(0,0,w,d,2.64)
    box('Upper plaster','Plaster',0,0,2.61,w+.13,d+.13,2.38)
    for s in (-1,1):
        with at(0,s*(d/2+.075),0,0 if s==-1 else pi):
            timber_face(w+.12,2.6,2.40)
            for i in (-1,0,1): casement(i*w*.32,0,2.88)
        with at(s*(w/2+.07),0,0,s*pi/2):
            timber_face(d+.13,2.60,2.40)
            casement(0,0,2.90)
    for x in (-w*.32,w*.32):
        with at(x,-d/2): door(0,0)
    casement(0,-d/2,.63)
    gable(w+.14,d+.14,5.00,2.55)
    chimney(w*.29,d*.22,6.35)


def target(x,y):
    with at(x,y):
        for s in (-1,1):
            spar('Target easel','Oak',(s*.69,.04,0),(s*.25,.08,2.25),.16,.22)
        spar('Rear prop','DarkTimber',(0,.91,0),(0,.12,2.08),.17,.18)
        for r,yy,mat in [(1.00,0,'Thatch'),(.81,-.131,'Linen'),(.62,-.161,'Canvas_Red'),
                           (.415,-.19,'Linen'),(.228,-.22,'Canvas_Red'),(.094,-.25,'Canvas_Gold')]:
            p=[(r*cos(j*2*pi/24),1.78+r*sin(j*2*pi/24)) for j in range(24)]
            profile('Archery roundel',mat,p,yy,.23 if yy==0 else .062)


def pell(x,y,angle=0):
    with at(x,y,0,angle):
        drum('Training pell footing','Fieldstone',0,0,[(0,.53),(.17,.52),(.30,.31)],8)
        drum('Training pell','Oak',0,0,[(.28,.17),(2.6,.16)],8)
        drum('Quilted torso','Canvas_Gold',0,0,[(1.07,.20),(1.24,.41),(1.97,.44),(2.12,.25)],8)
        drum('Willow head','Thatch',0,0,[(2.12,.17),(2.22,.31),(2.57,.32),(2.74,.16)],10)
        spar('Practice arms','Oak',(-1.01,0,1.80),(.95,0,1.98),.21,.20,8)
        for h in (1.34,1.80):
            drum('Pell binding','Door_Oak',0,0,[(h,.447),(h+.11,.447)],8)


def rack(x,y,angle=0):
    with at(x,y,0,angle):
        for s in (-1,1):
            box('Rack shoe','DarkTimber',s*1.12,0,0,.36,.89,.17)
            box('Rack upright','Oak',s*1.12,0,.14,.21,.21,1.60)
        for z in (.27,1.35):
            box('Spear rest','DarkTimber',0,0,z,2.51,.29,.2)
        for i in range(5):
            spear((i-2)*.46,-.12,.01,(i-2)*.045,.87+.035*(i%2))


def academy():
    for x in (-11.72,11.72):
        with at(x,0,0,pi/2): curtain(22.38,2.78)
    with at(0,10.9): curtain(23.58,3.12)
    for s in (-1,1):
        with at(s*7.60,-10.56): curtain(8.44,3.16)
        for yy in (-10.57,10.68):
            with at(s*11.64,yy):
                drum('Corner watch bastion','Fieldstone',0,0,[(0,1.05),(.47,1.05),(.76,.91),(3.63,.86),(3.85,1.00)],8)
                for k in range(4):
                    q=pi/4+k*pi/2
                    box('Bastion merlon','Limestone',.56*cos(q),.56*sin(q),3.84,.53,.56,.63)
    with at(0,-9.70):
        portal(7.45,3.08,1.73,2.01,5.29)
        for s in (-1,1):
            box('Gate footing','Fieldstone',s*2.88,0,0,1.74,3.49,.50)
            box('Gate pier','Fieldstone',s*3.45,-1.50,.48,.47,.48,4.94)
        box('Gatehouse jetty','DarkTimber',0,0,5.25,7.98,3.81,.36)
        box('Gate chamber','Plaster',0,0,5.59,7.68,3.59,2.32)
        for s in (-1,1):
            with at(0,s*1.80,0,0 if s==-1 else pi):
                timber_face(7.73,5.59,2.32)
                for x in (-2.51,2.51):casement(x,0,5.79,False)
        gable(7.7,3.59,7.94,2.70)
        pennant(-2.67,0,10.21,2.13)
        shield(0,-1.86,5.54,3.73,3.00)
        sword(-1.14,-2.07,5.87,.63,1.54)
        sword(1.14,-2.17,5.87,-.63,1.54)
        for s in (-1,1):
            # Hanging livery on the flanking stone piers.
            profile('Swallowtail livery','Canvas_Red',[(s*2.1,4.74),(s*2.96,4.74),(s*2.96,2.18),
                    (s*2.53,1.84),(s*2.10,2.18)],-1.57,.09)
    box('Outer doorstep','Limestone',0,-11.43,0,3.64,1.23,.14)
    with at(-.85,7.97):barracks(17.35,4.53)
    for x in (-7.62,-4.66,-1.70):target(x,3.46)
    for x,y in ((3.01,-.37),(6.44,1.71),(6.80,-3.96)):pell(x,y,-.28)
    rack(-8.88,-2.93,-pi/2)
    rack(8.73,4.21,.16)
    return (0,-12.045,0)


def guardhouse():
    with at(-.53,-4.51):
        w,d,h=7.25,6.57,11.48
        wall(0,0,w,d,h)
        for z in (3.17,7.23):
            box('Keep belt course','Fieldstone',0,0,z,w+.22,d+.22,.21)
            box('Carved drip','Limestone',0,0,z+.19,w+.35,d+.35,.12)
        for s in (-1,1):
            with at(s*w/2,0,0,s*pi/2):
                for x in (-1.49,1.49):
                    casement(x,0,7.97,False)
                casement(-.16,0,4.07)
            with at(0,s*d/2,0,0 if s==-1 else pi):
                for x in (-2.48,2.48):
                    profile('Loop recess','Fieldstone',[(x-.22,4.30),(x+.22,4.30),
                          (x+.22,5.28),(x,5.50),(x-.22,5.28)],0,.12)
                    box('Arrow loop','Iron',x,-.066,4.45,.13,.029,.77)
                    casement(x,0,8.07,False)
        for x in (-2.65,-1.31,0,1.31,2.65):
            for s in (-1,1):
                box('Stone machicolation bracket','Limestone',x,s*(d/2+.07),h-.95,.37,.39,.61)
        battlements(w,d,h)
        with at(0,-d/2):door(0,0,.31)
        box('Porch tread','Limestone',0,-d/2-.60,.15,2.56,1.00,.18)
        box('Lower tread','Fieldstone',0,-d/2-1.03,0,2.91,1.24,.17)
        # Broad shield backed by two full-height lance silhouettes on the keep portal.
        with at(0,-d/2):
            shield(0,-.19,3.52,2.71,2.85,'Canvas_Blue')
            spear(-1.37,-.14,2.97,.47,1.36)
            spear(1.37,-.22,2.97,-.47,1.36)
            profile('Silver chief','Limestone',[(-1.05,5.78),(0,5.91),(1.05,5.78),(.99,5.35),(-.99,5.35)],-.44,.07)
            profile('Watch chevron','Canvas_Gold',[(-.80,4.83),(0,5.29),(.80,4.83),(.72,4.45),(0,4.88),(-.72,4.45)],-.42,.08)
        # A small roofed bell watch stands off-centre, leaving the wall walk open.
        with at(-1.45,.84):
            drum('Watch lantern curb','Fieldstone',0,0,[(h,1.42),(h+.40,1.42)],8)
            for s in (-1,1):
                for j in (-1,1):
                    box('Lantern oak post','DarkTimber',s*.84,j*.84,h+.36,.20,.20,2.25)
                    spar('Lantern knee','Oak',(s*.84,j*.84,h+1.93),(s*.33,j*.84,h+2.57),.13,.13)
            box('Bell suspension','DarkTimber',0,0,h+2.43,.28,1.84,.31)
            drum('Bronze watch bell','Brass',0,0,[(h+1.21,.59),(h+1.37,.56),(h+1.55,.40),
                 (h+2.18,.31),(h+2.36,.11),(h+2.48,.08)],12)
            drum('Lantern cornice','DarkTimber',0,0,[(h+2.54,1.48),(h+2.76,1.69)],4,pi/4)
            drum('Pyramidal watch roof',roof,0,0,[(h+2.74,1.83),(h+3.19,1.32),(h+4.71,.095)],4,pi/4)
            pennant(0,0,h+4.69,1.34,'Canvas_Blue',.99)
    # The lower, east-facing duty hall runs along the narrow plot.
    with at(.51,4.19,0,pi/2):
        w,d=9.33,5.91
        wall(0,0,w,d,2.83)
        for s in (-1,1):
            with at(0,s*d/2,0,0 if s==-1 else pi):
                with at(-1.68):door(0,0)
                casement(1.64,0,.73)
        gable(w,d,2.89,2.38)
        chimney(2.87,.91,4.59)
        with at(0,-d/2-.71):
            # Mono-pitch outer gallery with a braced timber frame.
            for x in (-3.61,0,3.61):
                box('Stone post shoe','Fieldstone',x,-.66,0,.43,.44,.33)
                box('Veranda post','Oak',x,-.66,.31,.24,.24,2.29)
                for s in (-1,1):
                    spar('Veranda knee','DarkTimber',(x,-.66,1.94),(x+s*.58,-.66,2.53),.13,.14)
            box('Gallery eave','DarkTimber',0,-.66,2.49,8.14,.24,.20)
            with at(angle=pi/2):
                profile('Gallery pentice',roof,[(-.85,2.57),(.87,3.26),(.87,3.45),(-.85,2.76)],0,8.27)
    rack(3.81,-5.64,pi/2)
    return (-.53,-4.51-6.57/2-1.03-.62,0)


def unify():
    # The manifold union removes all internal interfaces, including overlapping trim and coping.
    base=parts[0]
    operands.objects.unlink(base)
    collection.objects.link(base)
    mod=base.modifiers.new('Bonded masonry and joinery','BOOLEAN')
    mod.operation='UNION'
    mod.solver='MANIFOLD'
    mod.operand_type='COLLECTION'
    mod.collection=operands
    mod.material_mode='TRANSFER'
    bpy.context.view_layer.objects.active=base
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.batch_remove(parts[1:])
    bpy.data.collections.remove(operands)
    base.name=facility
    mesh=base.data
    mesh.name=facility
    # Consolidate coplanar boolean fragments while preserving all material boundaries.
    bm=bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.dissolve_limit(bm,angle_limit=.00004,verts=bm.verts[:],edges=bm.edges[:],delimit={'MATERIAL'})
    bm.to_mesh(mesh)
    bm.free()
    uv=mesh.uv_layers.new(name='City metres')
    for face in mesh.polygons:
        n=face.normal
        u=Z.cross(n)
        if u.length<.005:
            u=Vector((1,0,0))
        else:u.normalize()
        v=n.cross(u).normalized()
        scale=.25 if mesh.materials[face.material_index].name=='Weathering' else .5
        for loop in face.loop_indices:
            p=mesh.vertices[mesh.loops[loop].vertex_index].co
            uv.data[loop].uv=(p.dot(u)*scale,p.dot(v)*scale)
    return base


def save(name):
    global facility,roof,collection,operands
    bpy.ops.wm.read_factory_settings(use_empty=True)
    facility=name
    roof='Roof_'+name
    mats.clear()
    parts.clear()
    collection=bpy.data.collections.new(name)
    operands=bpy.data.collections.new('Construction solids')
    for c in (collection,operands):bpy.context.scene.collection.children.link(c)
    entry={'Arena':arena,'WarriorAcademy_Lv5':academy,'Guardhouse':guardhouse}[name]()
    print('Joining',name,len(parts),flush=True)
    model=unify()
    marker=bpy.data.objects.new(name+'_Entrance',None)
    collection.objects.link(marker)
    marker.location=entry
    marker.empty_display_size=.3
    bpy.context.preferences.filepaths.save_version=0
    bpy.data.orphans_purge(do_recursive=True)
    for img in bpy.data.images:
        if img.source=='FILE':
            img.filepath=bpy.path.relpath(img.filepath,start=str(DEST))
    bpy.ops.wm.save_as_mainfile(filepath=str(DEST/(name+'.blend')),relative_remap=False,compress=True)
    mesh=model.data
    mesh.calc_loop_triangles()
    print('MODEL',name,'bounds',tuple(model.bound_box[0]),tuple(model.bound_box[6]),
          'entrance',entry,'triangles',len(mesh.loop_triangles),flush=True)
    return model


def render(name,model):
    scene=bpy.context.scene
    sc=scene.collection
    out=PROOFS/name
    out.mkdir(parents=True,exist_ok=True)
    scene.render.engine='BLENDER_EEVEE'
    scene.eevee.taa_render_samples=24
    scene.render.resolution_x=scene.render.resolution_y=820
    scene.render.resolution_percentage=100
    scene.world=bpy.data.worlds.new('Overcast daylight')
    scene.world.use_nodes=True
    bg=scene.world.node_tree.nodes.get('Background')
    bg.inputs[0].default_value=(.66,.73,.82,1)
    bg.inputs[1].default_value=.77
    scene.view_settings.view_transform='AgX'
    def light(name,typ,loc,energy,color):
        data=bpy.data.lights.new(name,typ)
        data.energy=energy
        data.color=color
        obj=bpy.data.objects.new(name,data)
        sc.objects.link(obj)
        obj.location=loc
        obj.rotation_euler=(-obj.location).to_track_quat('-Z','Y').to_euler()
        return data
    key=light('Sun','SUN',(-18,-24,38),3.0,(1,.87,.73))
    key.angle=radians(14)
    fill=light('Skylight','SUN',(18,8,18),1.35,(.80,.89,1))
    fill.angle=radians(23)
    camera=bpy.data.objects.new('QA camera',bpy.data.cameras.new('Orthographic'))
    sc.objects.link(camera)
    scene.camera=camera
    camera.data.type='ORTHO'
    camera.data.clip_end=400
    bpy.ops.mesh.primitive_plane_add(size=400,location=(0,0,-.021))
    ground=bpy.context.object
    groundmat=bpy.data.materials.new('Presentation ground')
    groundmat.diffuse_color=(.19,.175,.139,1)
    ground.data.materials.append(groundmat)
    def shot(label,direction,objects):
        d=Vector(direction).normalized()
        rot=(-d).to_track_quat('-Z','Y') if abs(d.z)<.9999 else Matrix.Identity(3).to_quaternion()
        points=[o.matrix_world@v.co for o in objects for v in o.data.vertices]
        local=[rot.inverted()@p for p in points]
        lo=Vector(tuple(min(p[i] for p in local) for i in range(3)))
        hi=Vector(tuple(max(p[i] for p in local) for i in range(3)))
        camera.data.ortho_scale=max(hi.x-lo.x,hi.y-lo.y)*1.14
        camera.location=rot@((hi+lo)/2)+d*87
        camera.rotation_euler=rot.to_euler()
        scene.render.filepath=str(out/(label+'.png'))
        bpy.ops.render.render(write_still=True)
    for label,d in [('front_left',(-.59,-.807,1)),('front_right',(.59,-.807,1)),('top',(0,0,1)),('front',(0,-1,0))]:
        shot(label,d,[model])
    before=set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(ASSETS/'Models/Fantasy_House.fbx'))
    objs=set(bpy.data.objects)-before
    for o in objs:
        if o.parent not in objs:o.location.x+=model.bound_box[6][0]+5.6
    # FBX import may supply project-relative texture paths from another application.
    for img in bpy.data.images:
        path=Path(bpy.path.abspath(img.filepath))
        if img.source=='FILE' and not path.is_file():
            local=ASSETS/'Textures'/path.name
            if local.is_file():img.filepath=str(local)
    bpy.context.view_layer.update()
    shot('house_comparison',(.30,-.954,.80),[model]+[o for o in objs if o.type=='MESH'])


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('models',choices=list(ROOFS),nargs='+')
    parser.add_argument('--render',action='store_true')
    args=parser.parse_args(sys.argv[sys.argv.index('--')+1:])
    for name in args.models:
        model=save(name)
        if args.render:render(name,model)
