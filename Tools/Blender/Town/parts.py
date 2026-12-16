import math

def arch_profile(width, height, rise, segments=10):
    return [(-width/2,0),(width/2,0)]+[(width/2*math.cos(math.pi*i/segments),
            height-rise+rise*math.sin(math.pi*i/segments)) for i in range(segments+1)]


def arch_panel(m, group, x, bottom, z, width, height, mat, rise=.32):
    outline=arch_profile(width,height,rise)
    verts=[(x+u,bottom+v,z) for u,v in outline]
    n=len(outline)
    m.add(group,verts,[tuple(reversed(range(n)))],mat)


def arch_frame(m, x, bottom, z, width, height, mat='wood', border=.18, door=False, group='Frames'):
    rise=width*.28
    inside=arch_profile(width,height,rise)
    outside=arch_profile(width+border*2,height+border,rise+border)
    if not door:
        outside[0]=(outside[0][0],-border)
        outside[1]=(outside[1][0],-border)
    n=len(inside)
    b=.03/border
    section=[(b,0),(1-b,0),(1,.03),(1,.19),(1-b,.22),(b,.22),(0,.19),(0,.03)]
    verts=[]
    for i in range(n):
        for alpha,d in section:
            u=outside[i][0]*(1-alpha)+inside[i][0]*alpha
            v=outside[i][1]*(1-alpha)+inside[i][1]*alpha
            verts.append((x+u,bottom+v,z+d))
    faces=[]
    for i in range(n):
        if i==0 and door:
            continue
        j=(i+1)%n
        faces.extend((i*8+k,i*8+(k+1)%8,j*8+(k+1)%8,j*8+k) for k in range(8))
    if door:
        faces.extend([tuple(reversed(range(8))),tuple(8+i for i in range(8))])
    m.add(group,verts,faces,mat,smooth=True)


def facade(m, width, height, center, angle=0, openings=(), wall='plaster'):
    with m.placed(center,angle):
        left=-width/2
        ordered=sorted(openings,key=lambda o:o['x'])
        def face(x0,x1,y0,y1):
            if x1-x0>1e-5 and y1-y0>1e-5:
                m.add('Walls',[(x0,y0,0),(x0,y1,0),(x1,y1,0),(x1,y0,0)],[(0,1,2,3)],wall)
        for o in ordered:
            x,b,w,h=o['x'],o['bottom'],o['width'],o['height']
            door=o.get('door',False)
            face(left,x-w/2,0,height)
            face(x-w/2,x+w/2,0,b)
            arc=arch_profile(w,h,w*.28)[2:]
            for (u,v),(u2,v2) in zip(arc,arc[1:]):
                m.add('Walls',[(x+u,b+v,0),(x+u2,b+v2,0),(x+u2,height,0),(x+u,height,0)],
                      [(0,1,2,3)],wall)
            profile=arch_profile(w,h,w*.28)
            for i,(u,v) in enumerate(profile):
                un,vn=profile[(i+1)%len(profile)]
                m.add('Reveals',[(x+u,b+v,.05),(x+un,b+vn,.05),(x+un,b+vn,.3),(x+u,b+v,.3)],
                      [(3,2,1,0)],'stone')
            arch_panel(m,'Doors' if door else 'Windows',x,b,.17,w,h,'wood' if door else 'glass',rise=w*.28)
            arch_frame(m,x,b,-.15,w,h,'stone' if door else 'wood',.18,door)
            if door:
                for dy in (.5,1.6):
                    m.box('DoorDetails',(x,b+dy,.12),(w-.12,.13,.14),'wood',.03)
                m.sphere('DoorDetails',(x+w*.28,b+1.2,.10),(.18,.18,.18),'brass',16,6)
            else:
                m.box('Frames',(x,b+h*.43,.05),(.14,h*.8,.15),'wood',.03)
                m.box('Frames',(x,b+h*.43,.04),(w,.14,.17),'wood',.03)
                m.box('Frames',(x,b-.13,-.10),(w+.52,.20,.48),'stone',.05)
            m.feature('Door' if door else 'Window',width=w,height=h,bottom=b,ground_floor=bool(b<2))
            left=x+w/2
        face(left,width/2,0,height)


def opening(x, bottom=.8, width=1.2, height=1.4, door=False):
    return dict(x=x,bottom=bottom,width=width,height=height,door=door)


def shell(m, center, width, depth, height, front=(), right=(), left=(), back=(),front_start=None,open_back=False,piers=True,plinth=True,eave=True):
    x,y,z=center
    shift=0 if front_start is None else (front_start+width/2)/2
    fw=width if front_start is None else width/2-front_start
    facade(m,fw,height,(x+shift,y,z-depth/2),0,[dict(o,x=o['x']-shift) for o in front])
    if not open_back:
        facade(m,width,height,(x,y,z+depth/2),math.pi,back)
    facade(m,depth,height,(x+width/2,y,z),-math.pi/2,right)
    facade(m,depth,height,(x-width/2,y,z),math.pi/2,left)
    if piers:
        for sx in (-1,1):
            for sz in (-1,1):
                m.box('CornerPiers',(x+sx*(width/2-.10),y+height/2,z+sz*(depth/2-.10)),
                      (.36,height,.36),'stone',.06,bottom=False)
    doors=sorted((o for o in front if o.get('door')),key=lambda o:o['x'])
    gap=(doors[0]['x']-doors[0]['width']/2-.16,doors[0]['x']+doors[0]['width']/2+.16) if doors else None
    if plinth:
        rectangular_trim(m,'Plinth',center,width,depth,0,.38 if open_back else .4,.15,'stone',gap,open_back)
    if eave:
        rectangular_trim(m,'EaveBeam',center,width,depth,height-.28,.34,.16,'wood')


def rectangular_trim(m,group,center,width,depth,level,height,thickness,mat,gap=None,open_back=False):
    w,d,t=width/2,depth/2,thickness
    if gap:
        left,right=gap
        outer=[(right,-d-t),(w+t,-d-t),(w+t,d+t),(-w-t,d+t),(-w-t,-d-t),(left,-d-t)]
        inner=[(right,-d+t),(w-t,-d+t),(w-t,d-t),(-w+t,d-t),(-w+t,-d+t),(left,-d+t)]
        if open_back:
            for i in (2,3):
                outer[i]=(outer[i][0],d-.13)
                inner[i]=(inner[i][0],d-.13)
    else:
        outer=[(-w-t,-d-t),(w+t,-d-t),(w+t,d+t),(-w-t,d+t)]
        inner=[(-w+t,-d+t),(w-t,-d+t),(w-t,d-t),(-w+t,d-t)]
    n=len(outer)
    verts=[(center[0]+x,center[1]+level+y,center[2]+z)
           for y in (0,height) for ring in (outer,inner) for x,z in ring]
    faces=[]
    for i in range(n-1 if gap else n):
        if open_back and i==2:
            continue
        j=(i+1)%n
        faces.extend([(i,j,2*n+j,2*n+i),(n+i,3*n+i,3*n+j,n+j),
                      (2*n+i,2*n+j,3*n+j,3*n+i)])
        if level>0:
            faces.append((i,n+i,n+j,j))
    if gap:
        faces.extend([(0,2*n,3*n,n),(n-1,2*n-1,4*n-1,3*n-1)])
    if open_back:
        faces.extend([(2,n+2,3*n+2,2*n+2),(3,2*n+3,3*n+3,n+3)])
    m.add(group,verts,[tuple(reversed(f)) for f in faces],mat,bevel=.05)


def roof(m, center, width, depth, eave, rise, mat='clay', overhang=.8, group='Roof'):
    x,y,z=center
    half=width/2+overhang
    stations=10
    cross=[]
    for i in range(stations*2+1):
        t=-1+2*i/(stations*2)
        h=rise*(1-abs(t)**.79)
        if abs(t)>.8:
            h-=.10*math.sin((abs(t)-.8)/.2*math.pi)
        cross.append((x+t*half,y+eave+h))
    verts=[(u,v-d,z+sign*(depth/2+overhang))
           for sign in (-1,1) for d in (0,.26) for u,v in cross]
    n=len(cross)
    faces=[]
    for i in range(n-1):
        faces.extend([(i,i+1,2*n+i+1,2*n+i),(n+i,3*n+i,3*n+i+1,n+i+1),
                      (i,n+i,n+i+1,i+1),(2*n+i,2*n+i+1,3*n+i+1,3*n+i)])
    faces.extend([(0,2*n,3*n,n),(n-1,2*n-1,4*n-1,3*n-1)])
    # 屋根は薄い殻で、内部を満たす隠れた箱は作らない。
    uv=lambda p:((p[2]-z)/2.8,-math.hypot(p[0]-x,p[1]-y-eave-rise)/2.8)
    m.add(group,verts,[tuple(reversed(f)) for f in faces],mat,bevel=.035,smooth=True,uv=uv,bevel_segments=1)
    for sign in (-1,1):
        gz=z+sign*depth/2
        outline=[(x-width/2,y+eave+.02,gz),(x+width/2,y+eave+.02,gz)]
        outline.extend((u,v-.16,gz) for u,v in reversed(cross) if abs(u-x)<=width/2)
        face=tuple(range(len(outline)))
        m.add('Gables',outline,[tuple(reversed(face)) if sign<0 else face],'plaster')
        section=[(-.16,-.13),(-.13,-.16),(.13,-.16),(.16,-.13),
                 (.16,.13),(.13,.16),(-.13,.16),(-.16,.13)]
        fascia=[(u+(.08 if i==0 else -.08 if i==n-1 else 0),v-.40+dy,z+sign*(depth/2+overhang)+dz)
                for i,(u,v) in enumerate(cross) for dy,dz in section]
        ff=[tuple(reversed(range(8))),tuple(8*(n-1)+j for j in range(8))]
        ff.extend((8*i+j,8*i+(j+1)%8,8*(i+1)+(j+1)%8,8*(i+1)+j)
                  for i in range(n-1) for j in range(8))
        m.add('RoofFascia',fascia,ff,'wood',smooth=True)
    m.beam('Ridge',(x,y+eave+rise+.10,z-depth/2-overhang),
           (x,y+eave+rise+.10,z+depth/2+overhang),.36,mat,.06)
    m.feature('Roof',wall_height=eave,rise=rise,overhang=overhang)


def chimney(m, center, height=2.0, mat='stone'):
    x,y,z=center
    m.box('Chimney',(x,y+height/2,z),(.85,height,.9),mat,.07)
    m.box('Chimney',(x,y+height-.1,z),(1.12,.24,1.16),mat,.07)
    m.box('Chimney',(x,y+height+.09,z),(.62,.12,.66),'wood',.03)
    m.box('Chimney',(x,y+height+.26,z),(1.18,.22,1.20),mat,.07)


def round_table(m, center, radius=.85):
    x,y,z=center
    m.cylinder('CourtyardTables',(x,y+.88,z),radius,.18,'wood',24)
    m.cylinder('CourtyardTables',(x,y+.08,z),.24,.84,'wood',24)
    m.cylinder('CourtyardTables',(x,y,z),.55,.16,'stone',24)
    for angle in (-math.pi/2,math.pi/2):
        a=x+math.sin(angle)*(radius+.45); b=z+math.cos(angle)*(radius+.45)
        m.cylinder('CourtyardSeats',(a,y+.40,b),.38,.10,'wood',24)
        for dx,dz in ((-.18,-.18),(.18,-.18),(-.18,.18),(.18,.18)):
            m.box('CourtyardSeats',(a+dx,y+.20,b+dz),(.13,.40,.13),'wood',.03)


def barrel(m, center=(0,0,0), scale=1, group='Barrel', bands='iron'):
    with m.placed(center):
        body=[(0,.33),(.06,.36),(.25,.41),(.5,.44),(.75,.41),(.94,.36),(1,.33)]
        m.lathe(group,(0,0,0),[(h*scale,r*scale) for h,r in body],'wood',24)
        def radius(h):
            for (a,r),(b,s) in zip(body,body[1:]):
                if a<=h<=b:
                    return r+(s-r)*(h-a)/(b-a)
        for h in (.16,.76):
            band=[(h,radius(h)-.02),(h,radius(h)+.05),(h+.03,radius(h+.03)+.08),
                  (h+.09,radius(h+.09)+.08),(h+.12,radius(h+.12)+.05),(h+.12,radius(h+.12)-.02)]
            m.lathe(group,(0,0,0),[(a*scale,r*scale) for a,r in band],bands,24,False)


def bench(m, center=(0,0,0), angle=0):
    with m.placed(center,angle):
        m.box('Seat',(0,.42,0),(2.1,.16,.58),'wood',.05)
        for x in (-.76,.76):
            m.box('Legs',(x,.21,0),(.22,.42,.5),'stone',.05,bottom=False)
            m.box('BackSupports',(x,.74,.22),(.16,.72,.16),'wood',.03)
        m.box('Backrest',(0,.92,.28),(2.1,.34,.18),'wood',.05)
        m.feature('Seat',height=.5)
