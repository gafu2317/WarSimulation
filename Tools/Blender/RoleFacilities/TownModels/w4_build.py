"""Build the three martial city landmarks, then render their review views."""
import math
import sys
from pathlib import Path
from collections import defaultdict

import bpy
import bmesh
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[4]
CITY = ROOT / 'Assets/Models/Kingdom/CityV2'
OUT = ROOT / 'Art/RoleFacilities/TownModels'
parts = defaultdict(list)


def solid(mat, a, b):
    n = len(a)
    faces = [list(reversed(range(n))), list(range(n, n*2))]
    faces += [(i, (i+1)%n, (i+1)%n+n, i+n) for i in range(n)]
    parts[mat].append((a+b, faces))


def box(mat,x,y,z,w,d,h):
    ring = [(x+i*w/2,y+j*d/2,z) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    solid(mat,ring,[(a,b,z+h) for a,b,_ in ring])


def panel(mat,points,y,d):
    solid(mat,[(x,y,z) for x,z in points],[(x,y-d,z) for x,z in points])


def beam(mat,p,q,w,d):
    v=Vector(q)-Vector(p)
    side=v.cross(Vector((0,1,0)))
    if side.length < .001:
        side=v.cross(Vector((0,0,1)))
    a=side.normalized()*w/2
    b=v.cross(a).normalized()*d/2
    ring=[Vector(p)+a*i+b*j for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    solid(mat,ring,[p+v for p in ring])


def roof(x,y,w,d,z,rise,mat):
    for side in [-1,1]:
        e=x+side*w/2
        section=[(e,z),(x,z+rise),(x,z+rise+.18),(e,z+.18)]
        if side==1: section.reverse()
        panel(mat,section,y+d/2,d)
        box('DarkTimber',e,y,z-.16,.18,d,.17)
        for face in [-1,1]:
            yy=y+face*d/2
            beam('DarkTimber',(e,yy,z-.04),(x,yy,z+rise-.04),.23,.21)
    box(mat,x,y,z+rise+.14,.32,d+.08,.18)


def window(x,y,z,side=1,scale=1):
    def detail(mat,dx,dy,dz,w,d,h):
        box(mat,x+dx*scale,y+side*dy*scale,z+dz*scale,w*scale,d*scale,h*scale)
    detail('Iron',0,.04,0,1.02,.13,1.37)
    detail('Window_Amber',0,.11,.09,.84,.08,1.15)
    for sign in [-1,1]:
        detail('DarkTimber',sign*.48,.15,0,.12,.15,1.36)
        detail('Oak',sign*.73,.10,.05,.34,.16,1.25)
        for dz in [.24,1.00]:
            detail('DarkTimber',sign*.73,.19,dz,.35,.07,.09)
    detail('DarkTimber',0,.16,.10,.07,.10,1.12)
    detail('DarkTimber',0,.16,.61,.89,.10,.08)
    detail('DarkTimber',0,.15,1.25,1.19,.21,.18)
    detail('Carved_Limestone',0,.13,-.13,1.27,.42,.15)


def chimney(x,y,z):
    box('Brick',x,y,z,.71,.77,2.18)
    box('Limestone',x,y,z+2.08,.89,.96,.18)
    box('Brick',x,y,z+2.25,.62,.66,.21)
    box('Iron',x,y,z+2.46,.39,.40,.025)


def roof_vent(x,y,z):
    box('DarkTimber',x,y,z,2.15,2.48,1.72)
    for side in [-1,1]:
        for k in range(3):
            box('Oak',x+side*1.07,y,z+.65+k*.26,.19,2.48,.13)
    roof(x,y,2.82,3.03,z+1.71,1.10,'Roof_Clay')


def hall(x,y,w,d,eave,rise,mat):
    box('Fieldstone',x,y,0,w+.25,d+.25,.44)
    box('Limestone',x,y,.44,w,d,2.16)
    box('Weathering',x,y,.44,w+.035,d+.035,.52)
    box('Plaster',x,y,2.6,w,d,eave-2.6)
    panel('Plaster',[(x-w/2,eave),(x+w/2,eave),(x,eave+rise*.90)],y+d/2,d)
    for z in [2.6,eave-.23]:
        box('DarkTimber',x,y,z,w+.17,d+.17,.23)
    for side in [-1,1]:
        xx=x+side*w/2
        count=max(2,round(d/2.8))
        for i in range(count+1):
            yy=y-d/2+d*i/count
            box('DarkTimber',xx,yy,2.6,.21,.22,eave-2.6)
            if i<count:
                beam('DarkTimber',(xx,yy,2.8),(xx,yy+d/count,eave-.15),.17,.18)
        if d>7:
            for yy in [y-d*.27,y+d*.27]:
                previous={mat:len(pieces) for mat,pieces in parts.items()}
                window(0,0,0,1,.82)
                for surface,pieces in parts.items():
                    for vertices,_ in pieces[previous.get(surface,0):]:
                        vertices[:]=[(xx+side*(v+.035),yy+u,3.36+z) for u,v,z in vertices]
        yy=y+side*d/2
        for j in ([-1,0,1] if w>6 else [0]):
            window(x+j*w*.29,yy,3.03,side)
        for sign in [-1,1]:
            beam('DarkTimber',(x+sign*w*.46,yy,2.75),(x+sign*w*.36,yy,eave-.18),.18,.18)
        for j in [-1,0,1]:
            xx=x+j*w*.26
            box('DarkTimber',xx,yy,eave,.18,.18,rise*.89*(1-abs(j)*.52))
    roof(x,y,w+.78,d+.78,eave,rise,mat)
    if max(d,w)>8:
        chimney(x+w*.25,y+d*.28,eave+rise*.44)
        roof_vent(x,y-d*.18,eave+rise-.55)


def crest(x,y,z,size,kind):
    def shape(mat,coords,offset):
        panel(mat,[(x+a*size,z+b*size) for a,b in coords],y-offset,.10)
    shape('Brass',[(-.65,.65),(.65,.65),(.55,-.22),(0,-.72),(-.55,-.22)],0)
    shape('Canvas_Red',[(-.56,.56),(.56,.56),(.47,-.18),(0,-.60),(-.47,-.18)],.08)
    if kind=='spear':
        for sign in [-1,1]:
            def tilted(a,b):
                return (a*.85+sign*b*.52,b*.85-sign*a*.52)
            shape('Oak',[tilted(a,b) for a,b in [(-.047,-.75),(.047,-.75),(.047,.58),(-.047,.58)]],.16)
            shape('Limestone',[tilted(a,b) for a,b in [(0,.94),(.12,.62),(0,.48),(-.12,.62)]],.23)
        return
    for s in [-1,1]:
        def turn(a,b):
            return (a*.8+b*s*.60,b*.8-a*s*.60)
        shape('Limestone',[turn(a,b) for a,b in [(-.06,-.2),(.06,-.2),(.065,.39),(0,.55),(-.065,.39)]],.16)
        shape('Brass',[turn(a,b) for a,b in [(-.18,-.15),(.18,-.15),(.18,-.23),(.05,-.23),(.05,-.45),(-.05,-.45),(-.05,-.23),(-.18,-.23)]],.23)


def gate(y,w,h):
    r=w*.29
    spring=h-r
    for s in [-1,1]:
        x=s*(r+w/2)/2
        box('Fieldstone',x,y,0,w/2-r,2.3,spring)
        box('Limestone',x,y,.32,w/2-r+.22,2.5,.34)
        box('Limestone',x,y,spring-.3,w/2-r+.30,2.55,.3)
    for i in range(15):
        a,b=[math.pi*t/15 for t in (i,i+1)]
        pts=[(math.cos(t)*rad,spring+math.sin(t)*rad) for t,rad in [(a,r),(a,r+.64),(b,r+.64),(b,r)]]
        panel('Limestone' if i%2 else 'Fieldstone',pts,y+1.15,2.3)
    for s in [-1,1]:
        xx=s*(r+.52)
        panel('Canvas_Red',[(xx-.52,h-.35),(xx+.52,h-.35),(xx+.52,spring-1),(xx,spring-1.45),(xx-.52,spring-1)],y-1.18,.09)
        box('Brass',xx,y-1.21,h-.4,1.26,.18,.16)
        box('DarkTimber',xx,y,spring,.25,.25,h-spring)
        beam('Iron',(xx,y,h-.4),(xx,y-1.24,h-.4),.15,.15)
    crest(0,y-1.16,h+.39,2.65,'swords')
    box('Limestone',0,y-1.39,0,w*.65,1.0,.16)
    return (0,y-1.89,0)


def arena():
    n=36
    def wedge(i,r1,r2,lo,hi,mat):
        angles=[-math.pi/2+2*math.pi*(i+j-.5)/n for j in [0,1]]
        xy=[(r*math.cos(t),r*math.sin(t)) for t,r in [(angles[0],r1),(angles[0],r2),(angles[1],r2),(angles[1],r1)]]
        solid(mat,[(x,y,lo) for x,y in xy],[(x,y,hi) for x,y in xy])
    for i in range(2,n-1):
        t=-math.pi/2+2*math.pi*i/n
        def place(along,r,z):
            return (r*math.cos(t)-along*math.sin(t),r*math.sin(t)+along*math.cos(t),z)
        def masonry(mat,polygon):
            solid(mat,[place(dx,17.18,z) for dx,z in polygon],[place(dx,16.50,z) for dx,z in polygon])
        wedge(i,16.25,17.48,0,.46,'Fieldstone')
        wedge(i,16.32,17.31,.46,.79,'Weathering')
        half=17.18*math.tan(math.pi/n)
        for level in [0,1]:
            base=.79+level*3.38
            radius=1.00 if level==0 else 1.13
            spring=base+1.72
            top=base+3.12
            for side in [-1,1]:
                masonry('Limestone',[(side*radius,base),(side*half,base),(side*half,spring),(side*radius,spring)])
            for k in range(8):
                a,b=[math.pi*j/8 for j in [k,k+1]]
                u,v=radius*math.cos(a),radius*math.cos(b)
                masonry('Limestone',[(u,spring+radius*math.sin(a)),(v,spring+radius*math.sin(b)),(v,top),(u,top)])
            for side in [-1,1]:
                masonry('Limestone',[(side*radius,spring),(side*half,spring),(side*half,top),(side*radius,top)])
            wedge(i,16.30,17.47,top,base+3.38,'Fieldstone')
        for j in range(5):
            r=10.5+j*1.14
            wedge(i,r,r+1.15,0,1+j*.93,'Fieldstone')
            wedge(i,r-.08,r+1.17,1+j*.93,1.22+j*.93,'Oak')
        if 12<=i<=24:
            for j in [-.5,.5]:
                end=t+2*math.pi*j/n
                for r,h in [(16.8,9.1),(12.9,7.4)]:
                    x,y=r*math.cos(end),r*math.sin(end)
                    if j<0 or i==24:
                        beam('DarkTimber',(x,y,2.8 if r<15 else 7.55),(x,y,h+.08),.18,.18)
            def cloth(angle,r,z):
                return (r*math.cos(angle),r*math.sin(angle),z)
            for k in range(4):
                a,b=[t+2*math.pi*(j/4-.5)/n for j in [k,k+1]]
                da,db=[.28*math.sin(math.pi*j/4) for j in [k,k+1]]
                sheet=[cloth(a,16.8,9.1-da),cloth(b,16.8,9.1-db),cloth(b,12.9,7.4-db),cloth(a,12.9,7.4-da)]
                solid('Canvas_Red',sheet,[(x,y,z-.07) for x,y,z in sheet])
    entry=gate(-15.92,9.9,8.45)
    for side in [-1,1]:
        x,y=side*5.05,-15.28
        hall(x,y,3.64,3.85,9.3,2.95,'Roof_Clay')
        box('Limestone',x,y,6.12,3.84,4.05,.26)
        window(x,y-1.925,7.18,-1)
        box('DarkTimber',x,y,12.12,.22,.22,2.65)
        panel('Canvas_Red',[(x,14.74),(x+side*2.05,14.39),(x,13.72)],y,.07)
        beam('Oak',(x-.95,-17.3,8.06),(x+.95,-17.3,8.06),.16,.16)
        panel('Canvas_Red',[(x-.83,8.04),(x+.83,8.04),(x+.83,4.6),(x,4.02),(x-.83,4.6)],-17.31,.07)
    chimney(-5.74,-14.39,10.84)
    return entry


def academy():
    hall(0,7.7,14.8,7.4,6.5,5,'Roof_Clay')
    hall(-9.1,1.7,5.55,14.4,5.5,2.6,'Roof_Clay')
    for side in [-1,1]:
        for i in range(6):
            y=-10.1+i*3.9
            box('Fieldstone',side*12,y,0,.58,.58,1.8)
        for h in [.59,1.35]:
            box('Oak',side*12,-.35,h,.19,19.5,.19)
            box('Oak',side*7.9,-10.1,h,8.2,.20,.19)
    box('DarkTimber',0,8.82,11.3,.30,.30,5.5)
    panel('Canvas_Red',[(0,16.77),(3.65,16.37),(2.84,15.62),(3.31,14.97),(0,15.22)],8.82,.10)
    for x,y in [(7.4,-5.1),(9.8,-3.4),(-3.9,.9)]:
        for side in [-1,1]:
            beam('Oak',(x+side*.72,y+.30,.04),(x+side*.34,y,2.37),.18,.20)
        for r,mat,offset in [(.83,'Thatch',0),(.57,'Canvas_Red',.14),(.33,'Linen',.22),(.14,'Canvas_Red',.30)]:
            rim=[(x+r*math.cos(k*math.tau/16),1.87+r*math.sin(k*math.tau/16)) for k in range(16)]
            panel(mat,rim,y-offset,.16)
    rack(-4,-5.5)
    for x,y in [(5,-3),(8,.8),(5,2.3)]:
        box('Fieldstone',x,y,0,.84,.84,.26)
        beam('Oak',(x,y,.24),(x,y,2.9),.26,.26)
        box('Oak',x,y,1.91,1.95,.24,.22)
        box('Thatch',x,y,1.42,.66,.55,1.06)
    entry=gate(-10.25,9.7,7.15)
    for side in [-1,1]:
        beam('DarkTimber',(side*3.37,-10.25,4.26),(side*3.37,-10.25,8.12),.30,.30)
        beam('Oak',(side*3.37,-10.25,6.87),(side*2.08,-10.25,8.02),.21,.22)
    box('DarkTimber',0,-10.25,7.96,7.34,.48,.34)
    for side in [-1,1]:
        def sword_shape(mat,coords,depth):
            panel(mat,[(a*.70+side*b*.85,9.32+b*.83-side*a*.72) for a,b in coords],-10.25-depth,.23)
        sword_shape('Limestone',[(-.21,-1),(.21,-1),(.22,2.15),(0,2.78),(-.22,2.15)],side*.15)
        sword_shape('Brass',[(-.72,-.87),(.72,-.87),(.72,-1.14),(.12,-1.14),(.12,-2.1),(-.12,-2.1),(-.12,-1.14),(-.72,-1.14)],side*.15)
    for x,y in [(0,3.98),(-9.1,-5.52)]:
        box('DarkTimber',x,y,0,1.99,.24,2.55)
        box('Door_Oak',x,y-.14,.10,1.65,.12,2.25)
        box('Limestone',x,y-.40,0,2.08,.75,.14)
    return entry


def rack(x,y):
    for dx in [-1.18,1.18]:
        box('DarkTimber',x+dx,y,0,.19,.27,1.62)
        box('Oak',x+dx,y,.02,.37,.85,.19)
    for h in [.4,1.32]:
        box('Oak',x,y,h,2.52,.22,.21)
    for k in range(5):
        xx=x+(k-2)*.43
        beam('Oak',(xx,y-.05,.15),(xx+.15,y-.22,2.85),.09,.09)
        panel('Iron',[(xx+.15,3.23),(xx+.29,2.9),(xx+.15,2.78),(xx+.02,2.9)],y-.19,.12)


def guard():
    hall(0,2.8,8.7,11.8,5.35,3.24,'Roof_Clay')
    x,y=2.48,-5.08
    box('Fieldstone',x,y,0,4.25,4.3,.55)
    box('Limestone',x,y,.55,3.92,4.05,6.2)
    box('Weathering',x,y,.55,3.95,4.08,.54)
    box('Limestone',x,y,6.74,3.92,4.05,2.70)
    for h in [2.72,6.55]:
        box('Limestone',x,y,h,4.16,4.29,.27)
    box('DarkTimber',x,y,9.44,4.57,4.65,.34)
    box('Plaster',x,y,9.76,4.37,4.45,1.17)
    for i in [-1,1]:
        for j in [-1,1]:
            box('DarkTimber',x+i*2.10,y+j*2.13,9.74,.24,.24,3.55)
    box('Oak',x,y,10.91,4.54,4.65,.21)
    r=2.59
    a=[(x+i*r,y+j*r,13.21) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    solid('Roof_Clay',a,[(x+(xx-x)*.055,y+(yy-y)*.055,16.28) for xx,yy,_ in a])
    box('Brass',x,y,16.26,.16,.16,.83)
    panel('Canvas_Red',[(x,17.08),(x+1.5,16.90),(x,16.53)],y,.06)
    for side in [-1,1]:
        xx=x+side*2.10
        beam('DarkTimber',(xx,y-2.13,9.76),(xx,y-.46,11.14),.21,.21)
    for xx in [x-.91,x+.91]:
        beam('DarkTimber',(xx,y-1.98,8.68),(xx,y-2.79,8.68),.20,.22)
        beam('Iron',(xx,y-2.72,8.7),(xx,y-2.72,9.12),.12,.14)
    crest(x,y-2.74,7.48,2.98,'spear')
    window(x,y-2.04,3.54,-1,.86)
    rack(2.58,-7.75)
    hall(-2.22,-5.55,4.38,4.88,4.65,1.95,'Roof_Clay')
    box('DarkTimber',-2.22,-8.01,.16,1.96,.24,2.5)
    box('Door_Oak',-2.22,-8.16,.16,1.61,.13,2.25)
    for xx in [-3.44,-1.0]:
        box('DarkTimber',xx,-9.08,0,.19,.19,2.85)
    roof(-2.22,-8.54,3.28,1.71,2.77,.92,'Roof_Clay')
    box('Limestone',-2.22,-8.54,0,2.42,1.2,.16)
    return (-2.22,-9.14,0)


def material(name):
    mat=bpy.data.materials.new(name)
    mat.use_nodes=True
    nodes=mat.node_tree.nodes
    link=mat.node_tree.links.new
    shader=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
    for suffix,target in [('BaseColor','Base Color'),('Roughness','Roughness'),('Normal','Normal')]:
        tex=nodes.new('ShaderNodeTexImage')
        texture='Limestone' if name=='Carved_Limestone' else name
        tex.image=bpy.data.images.load(str(CITY/'Textures'/f'{texture}_{suffix}.png'),check_existing=True)
        if suffix!='BaseColor': tex.image.colorspace_settings.name='Non-Color'
        output=tex.outputs['Color']
        if suffix=='Normal':
            normal=nodes.new('ShaderNodeNormalMap')
            normal.inputs['Strength'].default_value=.65
            link(output,normal.inputs['Color'])
            output=normal.outputs['Normal']
        link(output,shader.inputs[target])
    return mat


def plane_groups(objects):
    groups=defaultdict(list)
    by_offset=defaultdict(list)
    for obj in objects:
        if obj.type!='MESH': continue
        for face in obj.data.polygons:
            points=[obj.matrix_world @ obj.data.vertices[i].co for i in face.vertices]
            normal=face.normal.copy()
            axis=max(range(3),key=lambda i:abs(normal[i]))
            if normal[axis]<0: normal.negate()
            offset=normal.dot(points[0])
            bucket=math.floor(offset*100)
            key=None
            for near in (bucket,bucket-1,bucket+1):
                for candidate in by_offset[axis,near]:
                    reference=Vector(candidate[:3])
                    if ((normal-reference).length<1e-5 and
                            all(abs(reference.dot(p)-candidate[3])<1e-5 for p in points)):
                        key=candidate
                        break
                if key is not None: break
            if key is None:
                key=(*normal,offset)
                by_offset[axis,bucket].append(key)
            groups[key].append((obj,face.index,points))
    return groups


def clean_coplanar(objects,repair):
    from itertools import combinations
    from mathutils.geometry import delaunay_2d_cdt
    replacements=defaultdict(dict)
    total=0
    for plane,group in plane_groups(objects).items():
        if len(group)<2: continue
        axis=max(range(3),key=lambda i:abs(plane[i]))
        u,v=(axis+1)%3,(axis+2)%3
        coords,faces=[],[]
        for _,_,points in group:
            first=len(coords)
            coords.extend(Vector((p[u],p[v])) for p in points)
            indices=list(range(first,len(coords)))
            if sum(coords[a].x*coords[b].y-coords[b].x*coords[a].y for a,b in zip(indices,indices[1:]+indices[:1]))<0:
                indices.reverse()
            faces.append(indices)
        verts,_,cells,_,_,sources=delaunay_2d_cdt(coords,[],faces,1,.000005)
        pairs=set()
        for cell,ids in zip(cells,sources):
            if len(ids)<2: continue
            a,b,c=[verts[k] for k in cell]
            if abs((b-a).cross(c-a))>2e-6:
                pairs.update(combinations(sorted(ids),2))
        total+=len(pairs)
        if not pairs or not repair: continue
        changed={i for pair in pairs for i in pair}
        for i in changed:
            obj,index,_=group[i]
            replacements[obj][index]=[]
        for cell,ids in zip(cells,sources):
            if not ids: continue
            # Keep trim in preference to structural masonry where their skins coincide.
            owner=max(ids,key=lambda i:(group[i][0].data.materials[0].name not in {'Limestone','Fieldstone','Plaster'},i))
            if owner not in changed: continue
            obj,index,points=group[owner]
            normal=obj.data.polygons[index].normal
            if abs(normal[axis])<.001: continue
            triangle=[]
            for k in cell:
                p=points[0].copy()
                p[u],p[v]=verts[k]
                p[axis]-=(normal[u]*(p[u]-points[0][u])+normal[v]*(p[v]-points[0][v]))/normal[axis]
                triangle.append(p)
            if normal[axis]<0: triangle.reverse()
            if (triangle[1]-triangle[0]).cross(triangle[2]-triangle[0]).length>2e-8:
                replacements[obj][index].append(triangle)
    for obj,changes in replacements.items():
        mesh=obj.data
        polygons=[]
        for face in mesh.polygons:
            if face.index in changes: polygons.extend(changes[face.index])
            else: polygons.append([mesh.vertices[i].co.copy() for i in face.vertices])
        vertices,indices,lookup=[],[],{}
        for polygon in polygons:
            face=[]
            for p in polygon:
                key=tuple(p)
                if key not in lookup:
                    lookup[key]=len(vertices)
                    vertices.append(p)
                face.append(lookup[key])
            indices.append(face)
        mesh.clear_geometry()
        mesh.from_pydata(vertices,[],indices)
        mesh.update()
    return total


def build(name,fn):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts.clear()
    col=bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    entrance=fn()
    triangles=0
    allpoints=[]
    for mat,pieces in parts.items():
        vertices,faces=[],[]
        for pts,indices in pieces:
            start=len(vertices)
            vertices.extend(pts)
            faces.extend([start+i for i in f] for f in indices)
        allpoints.extend(vertices)
        mesh=bpy.data.meshes.new(mat)
        mesh.from_pydata(vertices,[],faces)
        bm=bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        obj=bpy.data.objects.new(f'{name}_{mat}',mesh)
        col.objects.link(obj)
        mesh.materials.append(material(mat))
    before=clean_coplanar(col.objects,True)
    for obj in col.objects:
        mesh=obj.data
        uv=mesh.uv_layers.new()
        for f in mesh.polygons:
            normal=f.normal
            across=Vector((0,0,1)).cross(normal)
            if across.length<.001: across=Vector((1,0,0))
            across.normalize()
            up=normal.cross(across)
            for k in f.loop_indices:
                p=mesh.vertices[mesh.loops[k].vertex_index].co
                uv.data[k].uv=(p.dot(across)*.5,p.dot(up)*.5)
        mesh.calc_loop_triangles()
        triangles+=len(mesh.loop_triangles)
    empty=bpy.data.objects.new(name+'_Entrance',None)
    col.objects.link(empty)
    empty.location=entrance
    OUT.mkdir(parents=True,exist_ok=True)
    target=OUT/(name+'.blend')
    for img in bpy.data.images:
        if img.filepath: img.filepath=bpy.path.relpath(img.filepath,start=str(OUT))
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(target),relative_remap=False)
    lo,hi=[tuple(round(fn(p[i] for p in allpoints),3) for i in range(3)) for fn in [min,max]]
    bpy.ops.wm.open_mainfile(filepath=str(target))
    after=clean_coplanar(bpy.context.scene.objects,False)
    print('COPLANAR',name,before,after,flush=True)
    if after: raise RuntimeError(f'{name} has {after} overlapping face pairs')
    print('QA',name,lo,hi,entrance,triangles,flush=True)
    return allpoints


def review(name,points):
    scene=bpy.context.scene
    scene.render.engine='BLENDER_EEVEE'
    scene.eevee.taa_render_samples=12
    scene.render.resolution_x=768
    scene.render.resolution_y=704
    scene.render.resolution_percentage=100
    scene.world=bpy.data.worlds.new('Studio')
    scene.world.use_nodes=True
    scene.world.node_tree.nodes.get('Background').inputs[0].default_value=(.39,.45,.52,1)
    bpy.ops.object.light_add(type='SUN')
    sun=bpy.context.object
    sun.rotation_euler=(.54,-.57,-.32)
    sun.data.energy=3
    sun.data.angle=.12
    bpy.ops.mesh.primitive_plane_add(size=250,location=(0,0,-.025))
    floor=bpy.data.materials.new('Studio sand')
    floor.diffuse_color=(.27,.245,.20,1)
    bpy.context.object.data.materials.append(floor)
    bpy.ops.object.camera_add()
    cam=bpy.context.object
    scene.camera=cam
    cam.data.type='ORTHO'
    directory=ROOT/'Artifacts/TownModels'/name
    directory.mkdir(parents=True,exist_ok=True)
    for label,direction in [('left',(-.64,-.77,1)),('right',(.64,-.77,1)),('top',(0,-.004,1)),('front',(0,-1,.013)),('comparison',(.34,-1,.68))]:
        if label=='comparison':
            bpy.ops.import_scene.fbx(filepath=str(CITY/'Models/Fantasy_House.fbx'))
            house_materials={}
            imported=list(bpy.context.selected_objects)
            offset=max(p[0] for p in points)+5.4
            for o in imported:
                if o.parent is None: o.location.x+=offset
            bpy.context.view_layer.update()
            for o in imported:
                if o.type!='MESH': continue
                points.extend(o.matrix_world@Vector(c) for c in o.bound_box)
                for slot in o.material_slots:
                    key=slot.name.split('.')[0]
                    if not (CITY/'Textures'/f'{key}_BaseColor.png').exists(): key='Limestone'
                    if key not in house_materials: house_materials[key]=material(key)
                    slot.material=house_materials[key]
        rot=Vector(direction).to_track_quat('Z','Y')
        local=[rot.inverted()@Vector(p) for p in points]
        limits=[(min(p[i] for p in local),max(p[i] for p in local)) for i in range(3)]
        center=Vector([(a+b)/2 for a,b in limits])
        cam.location=rot@(center+Vector((0,0,75)))
        cam.rotation_euler=rot.to_euler()
        cam.data.ortho_scale=1.14*max(limits[0][1]-limits[0][0],(limits[1][1]-limits[1][0])*768/704)
        scene.render.filepath=str(directory/(label+'.png'))
        bpy.ops.render.render(write_still=True)


if __name__=='__main__':
    models={'Arena':arena,'WarriorAcademy_Lv5':academy,'Guardhouse':guard}
    for name in (sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else models) or models:
        review(name,build(name,models[name]))
