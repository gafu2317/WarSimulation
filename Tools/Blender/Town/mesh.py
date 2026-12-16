"""組み立て座標は X右・Y上・正面-Z。Blenderへは (x,-z,y)。"""
import math
from contextlib import contextmanager
from collections import defaultdict

import bmesh
import bpy
from mathutils import Matrix, Vector


def point(p):
    return Vector((p[0], -p[2], p[1]))


def rotate(p, angle):
    c, s = math.cos(angle), math.sin(angle)
    return Vector((c*p[0]+s*p[2], p[1], -s*p[0]+c*p[2]))


class Model:
    def __init__(self, name, spec, mats):
        self.name, self.spec, self.mats = name, spec, mats
        self.groups = defaultdict(lambda: [[], [], [], [], []])
        self.features = []
        self.bevel_segments=1 if spec['kind'] in ('小物','縁石') else 2
        self.transform = Matrix.Identity(4)
        self.root = bpy.data.objects.new(name, None)
        bpy.context.collection.objects.link(self.root)
        self.root['LotWidth'], self.root['LotDepth'] = spec['lot']
        self.root['Front'] = '-Z'
        self.root['AuthoringCoordinates'] = 'XRightYUpFrontNegativeZ'

    @contextmanager
    def placed(self, center=(0,0,0), angle=0,axis='Y'):
        previous=self.transform.copy()
        self.transform=previous @ Matrix.Translation(center) @ Matrix.Rotation(angle,4,axis)
        try:
            yield
        finally:
            self.transform=previous

    def add(self, group, verts, faces, mat, bevel=0, smooth=False, uv=None, uv_period=None,bevel_segments=None):
        bm = bmesh.new()
        vs = [bm.verts.new(point(self.transform @ Vector((*v, 1)))) for v in verts]
        for f in faces:
            bm.faces.new([vs[i] for i in f])
        if all(e.is_manifold for e in bm.edges):
            bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.normal_update()
        if bevel:
            edges=[e for e in bm.edges if not e.is_manifold or e.calc_face_angle(0)>.14]
            bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=bevel_segments or self.bevel_segments,
                            affect='EDGES', clamp_overlap=True)
        bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-6)
        bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=1e-6)
        bad=[f for f in bm.faces if f.calc_area()<1e-10]
        if bad:
            bmesh.ops.delete(bm,geom=bad,context='FACES')
        if all(e.is_manifold for e in bm.edges):
            bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        vertices, polygons, materials, smooths, uvs = self.groups[group]
        offset = len(vertices)
        bm.verts.index_update()
        vertices.extend(tuple(v.co) for v in bm.verts)
        for f in bm.faces:
            polygons.append(tuple(offset+v.index for v in f.verts))
            materials.append(mat)
            smooths.append(smooth or bool(bevel))
            mapped=None
            if uv:
                inverse=self.transform.inverted()
                mapped=[uv(inverse @ Vector((v.co.x,v.co.z,-v.co.y,1))) for v in f.verts]
                if uv_period and max(p[0] for p in mapped)-min(p[0] for p in mapped)>uv_period/2:
                    mapped=[(p[0]+uv_period if p[0]<0 else p[0],p[1]) for p in mapped]
                area=sum(mapped[i][0]*mapped[(i+1)%len(mapped)][1]-
                         mapped[(i+1)%len(mapped)][0]*mapped[i][1] for i in range(len(mapped)))
                if abs(area)<1e-6:
                    mapped=None
            uvs.append(mapped)
        bm.free()

    def box(self, group, center, size, mat, bevel=.05, angle=0, bottom=True):
        x, y, z = [s/2 for s in size]
        verts = [(-x,-y,-z),(x,-y,-z),(x,y,-z),(-x,y,-z),
                 (-x,-y,z),(x,-y,z),(x,y,z),(-x,y,z)]
        verts = [rotate(v, angle)+Vector(center) for v in verts]
        faces = [(0,3,2,1),(4,5,6,7),(0,1,5,4),(3,7,6,2),(0,4,7,3),(1,2,6,5)]
        if not bottom:
            faces.remove((0,1,5,4))
        self.add(group, verts, faces, mat, bevel)

    def lathe(self, group, center, profile, mat, segments=24, cap=True, smooth=True):
        verts = [(center[0]+r*math.cos(math.tau*i/segments), center[1]+h,
                  center[2]+r*math.sin(math.tau*i/segments))
                 for h,r in profile for i in range(segments)]
        faces=[]
        for j in range(len(profile)-1):
            for i in range(segments):
                a=j*segments+i; b=j*segments+(i+1)%segments
                faces.append((a,b,b+segments,a+segments))
        if cap:
            if profile[0][0] > 1e-5 or center[1] > 1e-5:
                faces.append(tuple(reversed(range(segments))))
            faces.append(tuple((len(profile)-1)*segments+i for i in range(segments)))
        # プロファイルが下から上へ並ぶので、外面の向きへ揃える。
        faces = [tuple(reversed(f)) for f in faces]
        self.add(group, verts, faces, mat, smooth=smooth)

    def cylinder(self, group, center, radius, height, mat, segments=24, bevel=.04):
        profile=[(0,radius-bevel),(bevel,radius),(height-bevel,radius),(height,radius-bevel)]
        self.lathe(group, center, profile, mat, segments)

    def sphere(self, group, center, size, mat, segments=24, rings=10):
        verts=[(0,-size[1]/2,0)]
        for j in range(1,rings):
            phi=-math.pi/2+math.pi*j/rings
            verts.extend((size[0]/2*math.cos(phi)*math.cos(math.tau*i/segments),
                          size[1]/2*math.sin(phi),
                          size[2]/2*math.cos(phi)*math.sin(math.tau*i/segments)) for i in range(segments))
        verts.append((0,size[1]/2,0))
        faces=[]
        for i in range(segments):
            faces.append((0,1+(i+1)%segments,1+i))
        for j in range(rings-2):
            for i in range(segments):
                a=1+j*segments+i; b=1+j*segments+(i+1)%segments
                faces.append((a,b,b+segments,a+segments))
        top=len(verts)-1
        last=1+(rings-2)*segments
        faces.extend((last+i,last+(i+1)%segments,top) for i in range(segments))
        verts=[Vector(v)+Vector(center) for v in verts]
        self.add(group, verts, [tuple(reversed(f)) for f in faces], mat, smooth=True)

    def beam(self, group, start, end, width, mat, bevel=.04):
        a,b=Vector(start),Vector(end)
        d=(b-a).normalized()
        u=d.cross(Vector((0,0,1)))
        if u.length < .1:
            u=d.cross(Vector((1,0,0)))
        u.normalize(); v=d.cross(u).normalized()
        verts=[p+u*s*width/2+v*t*width/2 for p in (a,b) for s,t in ((-1,-1),(1,-1),(1,1),(-1,1))]
        faces=[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
        self.add(group,verts,faces,mat,bevel)

    def tube(self, group, start, end, radius, mat, segments=24, inner=None):
        a,b=Vector(start),Vector(end)
        d=(b-a).normalized()
        u=d.cross(Vector((0,1,0)))
        if u.length < .1:
            u=d.cross(Vector((1,0,0)))
        u.normalize(); v=d.cross(u).normalized()
        radii=[radius] if inner is None else [radius, inner]
        verts=[p+r*(u*math.cos(math.tau*i/segments)+v*math.sin(math.tau*i/segments))
               for r in radii for p in (a,b) for i in range(segments)]
        faces=[]
        for i in range(segments):
            j=(i+1)%segments
            faces.append((i,j,segments+j,segments+i))
            if inner is not None:
                k=segments*2
                faces.extend([(k+i,k+segments+i,k+segments+j,k+j),
                              (i,k+i,k+j,j),(segments+i,segments+j,k+segments+j,k+segments+i)])
        if inner is None:
            faces.extend([tuple(reversed(range(segments))),tuple(segments+i for i in range(segments))])
        self.add(group,verts,faces,mat,smooth=True)

    def sweep(self, group, points, radius, mat, sides=16):
        verts=[]
        for i,p in enumerate(points):
            d=(Vector(points[min(i+1,len(points)-1)])-Vector(points[max(0,i-1)])).normalized()
            u=d.cross(Vector((0,1,0)))
            if u.length<.1:
                u=d.cross(Vector((1,0,0)))
            u.normalize(); v=d.cross(u).normalized()
            verts.extend(Vector(p)+radius*(u*math.cos(math.tau*j/sides)+v*math.sin(math.tau*j/sides))
                         for j in range(sides))
        faces=[(i*sides+j,i*sides+(j+1)%sides,(i+1)*sides+(j+1)%sides,(i+1)*sides+j)
               for i in range(len(points)-1) for j in range(sides)]
        faces.extend([tuple(reversed(range(sides))),tuple((len(points)-1)*sides+j for j in range(sides))])
        self.add(group,verts,faces,mat,smooth=True)

    def empty(self, name, location):
        obj=bpy.data.objects.new(name,None)
        bpy.context.collection.objects.link(obj)
        obj.parent=self.root
        obj.location=point(location)
        obj.empty_display_size=.4
        return obj

    def feature(self, kind, **data):
        self.features.append(dict(kind=kind,**data))

    def finish(self):
        import json
        self.root['Features']=json.dumps(self.features)
        buckets=defaultdict(lambda:[[],[],[],defaultdict(list),[]])
        for group,(verts,faces,mats,smooths,uvs) in self.groups.items():
            for key in dict.fromkeys(mats):
                bv,bf,bs,vg,bu=buckets[key]
                selected=[i for i,k in enumerate(mats) if k==key]
                used=sorted({v for i in selected for v in faces[i]})
                offset=len(bv)
                remap={old:offset+i for i,old in enumerate(used)}
                bv.extend(verts[i] for i in used)
                bf.extend(tuple(remap[v] for v in faces[i]) for i in selected)
                bs.extend(smooths[i] for i in selected)
                bu.extend(uvs[i] for i in selected)
                vg[group].extend(range(offset,len(bv)))
        for key,(verts,faces,smooths,groups,uvs) in buckets.items():
            name=self.name+self.mats[key].name
            mesh=bpy.data.meshes.new(name)
            mesh.from_pydata(verts,[],faces)
            mesh.update()
            mesh.materials.append(self.mats[key])
            uv=mesh.uv_layers.new(name='MaterialUv')
            for p,smooth,mapped in zip(mesh.polygons,smooths,uvs):
                p.use_smooth=smooth
                n=p.normal
                dominant=max(range(3),key=lambda a:abs(n[a]))
                axes=((1,2),(0,2),(0,1))[dominant]
                tile={'wood':2.4,'plaster':4,'stone':3.2,'clay':2.8,'honey':2.8,
                      'night':3.0,'main':3.0,'alley':2.0,'leaves':1.6}.get(key,2)
                patch=self.mats[key].get('PaintPatch')
                if patch and not mapped:
                    positions=[mesh.vertices[mesh.loops[li].vertex_index].co for li in p.loop_indices]
                    lo=[min(v[a] for v in positions) for a in axes]
                    span=[max(v[a] for v in positions)-lo[i] for i,a in enumerate(axes)]
                    # 日除けと蜂蜜色の塗装は同じ画像の別領域を使い、材質を6種類に収める。
                    mapped=[(patch[0]+(v[axes[0]]-lo[0])/span[0]*(patch[2]-patch[0]),
                             patch[1]+(v[axes[1]]-lo[1])/span[1]*(patch[3]-patch[1])) for v in positions]
                for k,li in enumerate(p.loop_indices):
                    pos=mesh.vertices[mesh.loops[li].vertex_index].co
                    uv.data[li].uv=mapped[k] if mapped else (pos[axes[0]]/tile,pos[axes[1]]/tile)
            obj=bpy.data.objects.new(name,mesh)
            bpy.context.collection.objects.link(obj)
            obj.parent=self.root
            for group,indices in groups.items():
                obj.vertex_groups.new(name=group).add(indices,1,'REPLACE')
            if any(smooths):
                mesh.set_sharp_from_angle(angle=math.radians(65))
                mod=obj.modifiers.new('WeightedNormals','WEIGHTED_NORMAL')
                mod.keep_sharp=True
                mod.weight=40
        return self.root
