import math

from mathutils import Vector

from parts import arch_frame, arch_panel, barrel, bench, chimney, opening, rectangular_trim, roof, round_table, shell


def house(m, medium=False):
    m.mats['plaster']=m.mats[m.spec['wall_material']]
    m.mats['clay']=m.mats[m.spec['roof_material']]
    width=6.0
    depth=8.0 if medium else 6.0
    wall=m.spec['wall']
    if medium:
        m.mats['wood']=m.mats['darkwood']
        floor=3.1
        shell(m,(0,0,0),width-.8,depth-.8,floor,
              front=[opening(0,0,1.5,2.7,True)],right=[opening(0)],eave=False)
        shell(m,(0,floor,0),width,depth,wall-floor,
              front=[opening(-1.65),opening(1.65)],right=[opening(0)],
              piers=False,plinth=False)
        rectangular_trim(m,'FloorBelt',(0,0,0),width,depth,floor-.1,.32,.20,'wood')
        previous=m.bevel_segments
        m.bevel_segments=1
        for z in (-depth/2-.06,depth/2+.06):
            for x in (-width/2+.12,0,width/2-.12):
                m.box('UpperTimber',(x,(floor+wall)/2,z),(.32,wall-floor,.32),'wood',.05)
        for sign in (-1,1):
            m.beam('TimberBraces',(sign*2.8,wall-.75,-depth/2-.08),
                   (sign*1.7,wall-.25,-depth/2-.08),.32,'wood',.04)
            m.beam('OverhangBrackets',(sign*2.45,floor-.6,-depth/2+.55),
                   (sign*2.85,floor+.03,-depth/2+.03),.34,'wood',.04)
        m.bevel_segments=previous
        with m.placed(angle=math.pi/2):
            roof(m,(0,0,0),depth,width,wall,m.spec['rise'])
        chimney(m,(-1.15,wall+m.spec['rise']*.55,1.6),1.9)
        m.empty('Entrance',(0,0,-(depth-.8)/2-.55))
        m.feature('UpperStorey',overhang=.4,floor=floor,roof_axis='X')
    else:
        shell(m,(0,0,0),width,depth,wall,
              front=[opening(0,0,1.5,2.7,True),opening(-1.9),opening(1.9)],
              right=[opening(-1.7)],left=[opening(0)])
        roof(m,(0,0,0),width,depth,wall,m.spec['rise'])
        chimney(m,(-width*.28,wall+m.spec['rise']*.47,depth*.22),1.9)
        m.empty('Entrance',(0,0,-depth/2-.55))
    m.empty('Sign',(0,wall+m.spec['rise']*.65,0))
    m.feature('Wall',height=wall)


def tavern(m):
    m.mats['honey']=m.mats['brown']
    m.mats['brass']=m.mats['honeycanvas']
    wall,rise=m.spec['wall'],m.spec['rise']
    center=(0,0,3)
    width,depth=14,6
    shell(m,center,width,depth,wall,
          front=[opening(-1.7,0,1.6,2.8,True),opening(.6,.8,1.4,1.6),opening(3.8,.8,1.4,1.6)],
          right=[opening(-1.6),opening(1.6)],left=[opening(0)],
          back=[opening(-3.5),opening(0),opening(3.5)],front_start=-3.08)
    roof(m,center,width,depth,wall,rise,'honey')
    # 厨房は食堂へ接続し、低い寄棟の軒が中庭へ回る。
    kitchen=(-4.98,0,-3.4)
    shell(m,kitchen,3.8,6.8,3.4,
          front=[opening(0,0,1.5,2.7,True)],left=[opening(-1.3),opening(1.3)],open_back=True)
    roof(m,kitchen,3.8,6.8,3.4,3.2,'honey',.65)
    chimney(m,(-5.4,5.3,-2.0),2.0)
    m.box('CourtyardPaving',(1.9,.08,-4.2),(9.4,.16,7.2),'stone',.05,bottom=False)
    for x,z in ((.1,-2.6),(4.2,-2.6),(1.8,-6.1)):
        round_table(m,(x,.16,z),.82)
        m.cylinder('TableMugs',(x,.16+1.06,z),.16,.28,'wood',16,.03)
        m.tube('TableMugs',(x,.16+1.34,z),(x,.16+1.35,z),.13,'brass',16)
    # 中庭の東半分を覆う、荷重のある支柱と屋根だけの藤棚。
    x0,x1,z0,z1=3.0,6.3,-6.9,-.6
    for x in (x0,x1):
        for z in (z0,z1):
            m.box('PergolaPosts',(x,1.75,z),(.38,3.5,.38),'wood',.06,bottom=False)
            m.box('PergolaFeet',(x,.32,z),(.60,.32,.60),'stone',.06,bottom=False)
    for x in (x0,x1):
        m.box('PergolaBeams',(x,3.45,(z0+z1)/2),(.40,.40,z1-z0+.6),'wood',.05)
    for z in (z0,z0+2.1,z0+4.2,z1):
        m.box('PergolaBeams',((x0+x1)/2,3.58,z),(x1-x0+.6,.34,.32),'wood',.04)
    # 天幕を縫い目で細分化せず、太い縁と緩い弛みを持つ一枚にする。
    rows=[(z0-.2,3.74)]
    for i in range(13):
        t=i/4
        rows.append((z0+(z1-z0)*i/12,3.82-.11*abs(math.sin(t*math.pi))))
    rows.append((z1+.2,3.74))
    vv=[(x,y,z) for z,y in rows for x in (x0-.2,x1+.2)]
    count=len(vv)
    ff=[(2*i,2*i+2,2*i+3,2*i+1) for i in range(len(rows)-1)]
    vv.extend((x,y-.10,z) for x,y,z in list(vv))
    ff.extend(tuple(count+v for v in reversed(f)) for f in list(ff))
    for i in range(len(rows)-1):
        a=2*i
        ff.extend([(a,a+count,a+count+2,a+2),(a+1,a+3,a+count+3,a+count+1)])
    ff.extend([(0,1,count+1,count),(count-2,2*count-2,2*count-1,count-1)])
    m.add('PergolaCanopy',vv,ff,'brass',smooth=True,
          uv=lambda p:((p[0]-x0+.2)/(x1-x0+.4),(p[2]-z0)/3.2))
    for x in (x0,x1):
        m.beam('PergolaBraces',(x,2.68,z0),(x,3.45,z0+.75),.32,'wood')
        m.beam('PergolaBraces',(x,2.68,z1),(x,3.45,z1-.75),.32,'wood')
    barrel(m,(-2,.16,-1.0),1.25,'ServingCask','brass')
    m.tube('CaskTap',(-2,.81,-1.45),(-2,.81,-1.72),.12,'brass',16)
    bench(m,(-2.0,.16,-5.8),-math.pi/2)
    mug_center=(-1.3,8.7,2.5)
    m.box('MugSupport',(-1.3,7.95,2.5),(1.25,1.0,1.25),'stone',.07)
    with m.placed(mug_center):
        m.cylinder('MugPedestal',(0,-.45,0),1.7,.45,'stone',32)
        m.lathe('MugSign',(0,0,0),[(0,1.30),(.12,1.43),(2.8,1.52),(3.05,1.43)],'wood',32)
        def radius(h):
            return 1.43+(h-.12)/(2.8-.12)*.09
        for h in (.30,2.50):
            band=[(h,radius(h)-.02),(h,radius(h)+.05),(h+.03,radius(h+.03)+.08),
                  (h+.19,radius(h+.19)+.08),(h+.22,radius(h+.22)+.05),(h+.22,radius(h+.22)-.02)]
            m.lathe('MugBands',(0,0,0),band,'brass',32,False)
        # 持ち手は木の輪。中空なのでジョッキの形を上からも読める。
        pts=[]
        for i in range(25):
            a=math.tau*i/24
            pts.append((1.72+1.0*math.cos(a),1.55+1.10*math.sin(a),0))
        verts=[]
        for i,p in enumerate(pts[:-1]):
            a=math.tau*i/24
            for j in range(16):
                b=math.tau*j/16
                verts.append((p[0]+.23*math.cos(a)*math.cos(b),
                              p[1]+.23*math.sin(a)*math.cos(b),.23*math.sin(b)))
        faces=[(i*16+j,i*16+(j+1)%16,((i+1)%24)*16+(j+1)%16,((i+1)%24)*16+j)
               for i in range(24) for j in range(16)]
        m.add('MugHandle',verts,faces,'wood',smooth=True)
        m.cylinder('MugFoam',(0,3.02,0),1.40,.18,'plaster',32)
        for p,s in (((-.60,3.20,0),(.9,.5,1.15)),((.35,3.25,.25),(1.2,.65,1.2)),
                    ((.25,3.23,-.65),(1.1,.55,.9))):
            m.sphere('MugFoam',p,s,'plaster',24,8)
    m.empty('Entrance',(-1.7,0,-.55))
    m.empty('Sign',(-.7,10.45,2.5))
    m.feature('Landmark',groups=['MugSign','MugHandle','MugBands','MugFoam'],minimum=2.5)
    m.feature('Wall',height=wall)


def dome(m, center, radius, rise):
    segments,rings=32,14
    start=math.radians(80)
    sweep=math.radians(260)
    verts=[]
    for thickness in (0,.22):
        for j in range(rings+1):
            phi=(math.pi/2-.045)*j/rings
            r=(radius-thickness)*math.cos(phi)
            y=(rise-thickness)*math.sin(phi)
            for i in range(segments+1):
                a=start+sweep*i/segments
                verts.append((center[0]+r*math.sin(a),center[1]+y,center[2]-r*math.cos(a)))
    n=(rings+1)*(segments+1)
    faces=[]
    for j in range(rings):
        for i in range(segments):
            a=j*(segments+1)+i
            faces.extend([(a,a+1,a+segments+2,a+segments+1),
                          (n+a,n+a+segments+1,n+a+segments+2,n+a+1)])
    for i in range(segments):
        a=i; b=rings*(segments+1)+i
        faces.extend([(a,n+a,n+a+1,a+1),(b,b+1,n+b+1,n+b)])
    for j in range(rings):
        for i in (0,segments):
            a=j*(segments+1)+i
            f=(a,a+segments+1,n+a+segments+1,n+a)
            faces.append(f if i==0 else tuple(reversed(f)))
    def uv(p):
        a=math.atan2(p[0]-center[0],-(p[2]-center[2]))
        phi=math.asin(max(-1,min(1,(p[1]-center[1])/rise)))
        return a*radius/3,phi*rise/3
    m.add('OpenDome',verts,faces,'night',smooth=True,uv=uv,uv_period=math.tau*radius/3)
    for angle in (80,340):
        a=math.radians(angle)
        path=[]
        for k in range(rings+1):
            phi=(math.pi/2-.045)*k/rings
            r=(radius+.02)*math.cos(phi)
            path.append((center[0]+r*math.sin(a),center[1]+rise*math.sin(phi),center[2]-r*math.cos(a)))
        m.sweep('DomeRails',path,.12,'brass')


def observatory(m):
    from materials import material
    m.mats['wood']=material('NightPaint',(.055,.10,.24))
    radius=4.6
    wall=m.spec['wall']
    m.lathe('TowerPlinth',(0,0,0),[(0,4.85),(.16,5.05),(.40,5.05),(.55,4.6)],'stone',32)
    # 外周に沿う三つの窓。壁を窓の裏へ重ねない。
    arc_segments=32
    for i in range(arc_segments):
        # 小さな壁片を連ねず、円筒を面として滑らかにつなぐ。
        a=math.tau*i/arc_segments; b=math.tau*(i+1)/arc_segments
        if i in (0,31):
            continue
        verts=[(radius*math.sin(t),h,-radius*math.cos(t)) for h in (.45,wall) for t in (a,b)]
        m.add('TowerWalls',verts,[(0,2,3,1)],'plaster',smooth=True)
    # 扉の周囲だけ円筒を開け、厚いアーチで受ける。
    shell_width=2*radius*math.sin(math.pi/16)
    from parts import facade
    facade(m,shell_width,wall,(0,0,-radius),0,[opening(0,0,1.5,2.7,True)])
    # 上階の窓は石の台座を持つ突出した出窓として、観測室から外を見る用途。
    for a in (0,math.radians(-75),math.radians(105)):
        x=(radius+.04)*math.sin(a); z=-(radius+.04)*math.cos(a)
        with m.placed((x,3.8,z),-a):
            arch_panel(m,'Windows',0,.8,-.28,1.2,1.5,'glass',rise=.34)
            arch_frame(m,0,.8,-.46,1.2,1.5,'stone',.22)
            m.box('WindowSills',(0,.65,-.32),(1.8,.24,.6),'stone',.06)
            m.box('WindowFrames',(0,1.55,-.43),(.14,1.58,.15),'brass',.03)
            m.feature('Window',width=1.2,height=1.5,bottom=.8,ground_floor=False)
    for y,r in ((.60,4.8),(3.5,4.76),(wall-.35,4.98),(wall-.10,5.2)):
        m.lathe('TowerBands',(0,y,0),[(0,r-.08),(.08,r),(.24,r),(.32,r-.08)],'stone',32,False)
    for a in (math.radians(40),math.radians(140),math.radians(220),math.radians(300)):
        x,z=(radius+.1)*math.sin(a),-(radius+.1)*math.cos(a)
        m.box('Buttresses',(x,2,z),(.5,4,.5),'stone',.06,angle=-a,bottom=False)
        m.box('ButtressCaps',(x,4.1,z),(.65,.28,.65),'stone',.06,angle=-a)
    m.cylinder('ObservationFloor',(0,wall-.15,0),4.68,.18,'wood',32)
    dome(m,(0,wall,0),5.3,m.spec['rise'])
    # 望遠鏡の鏡筒は台座から開口を抜け、対物レンズの前を塞がない。
    axis=Vector((.46,.50,-.735)).normalized()
    pivot=Vector((.2,8.35,-.6))
    start=pivot-axis*1.4
    end=pivot+axis*4.8
    m.cylinder('TelescopePier',(.2,wall,-.6),.72,1.55,'stone',32)
    m.cylinder('TelescopeBearing',(.2,wall+1.45,-.6),1.0,.35,'brass',32)
    side=Vector((axis.z,0,-axis.x)).normalized()
    for sign in (-1,1):
        bottom=Vector((.2,wall+1.5,-.6))+side*sign*1.65
        top=pivot+side*sign*1.65
        m.beam('TelescopeYoke',bottom,top,.40,'brass',.06)
    m.tube('TelescopeTrunnion',pivot-side*1.8,pivot+side*1.8,.28,'brass',32)
    m.tube('TelescopeTube',start,end,1.4,'wood',32,1.18)
    m.tube('TelescopeBack',start-axis*.06,start+axis*.10,1.24,'wood',32)
    for t in (-1.35,0,4.5):
        a=pivot+axis*t
        m.tube('TelescopeCollars',a,a+axis*.32,1.55,'brass',32,1.38)
    m.tube('ObjectiveGlass',end-axis*.12,end-axis*.10,1.19,'glass',32)
    m.tube('Eyepiece',start-axis*.6,start,.30,'brass',24)
    m.tube('FinderScope',pivot+side*1.5+axis*.7,pivot+side*1.5+axis*2.4,.22,'wood',24)
    for t in (1.0,2.1):
        m.beam('FinderBrackets',pivot+side*1.25+axis*t,pivot+side*1.5+axis*t,.14,'brass',.03)
    # 円形の付属研究室と、入口までの低い外周テラス。
    annex=(5.4,0,2.0)
    m.cylinder('AnnexBase',annex,2.7,.35,'stone',32)
    m.cylinder('AnnexWalls',(5.4,.30,2.0),2.45,2.8,'plaster',32)
    m.lathe('AnnexRoof',(5.4,3.1,2),[(0,3.1),(.20,3.0),(1.0,2.2),(2.0,1.4),(2.9,.18)],'night',32)
    m.lathe('AnnexRim',(5.4,3.0,2),[(0,3.12),(.22,3.12)],'brass',32,False)
    m.cylinder('AnnexCap',(5.4,6.0,2),.32,.3,'brass',24)
    m.box('EntryStep',(0,.10,-5.05),(2.2,.20,1.3),'stone',.06,bottom=False)
    m.empty('Entrance',(0,0,-5.9))
    m.empty('Sign',tuple(pivot+axis*1.7))
    m.feature('Landmark',groups=['TelescopeTube','TelescopeCollars','ObjectiveGlass'],minimum=2.5)
    m.feature('Wall',height=wall)
    m.feature('Roof',wall_height=wall,rise=m.spec['rise'],overhang=.7)


BUILDERS={'HouseSmall':lambda m:house(m),'HouseSmallB':lambda m:house(m),
          'HouseMedium':lambda m:house(m,True),'HouseMediumB':lambda m:house(m,True),
          'Tavern':tavern,'Observatory':observatory}
