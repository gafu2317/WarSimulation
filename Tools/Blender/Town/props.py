import math
from mathutils import Vector

from parts import barrel, bench


def street_lamp(m):
    from materials import material
    m.mats['iron']=material('LampCharcoal',(.065,.08,.095))
    m.mats['brass']=material('LampOchre',(.68,.39,.10))
    m.mats['plaster']=material('LanternAmber',(.96,.78,.32))
    m.lathe('LampBase',(0,0,0),[(0,.38),(.12,.38),(.25,.28),(.38,.22)],'iron',24)
    m.lathe('LampPost',(0,.32,0),[(0,.22),(.12,.23),(1.72,.19),(1.90,.25)],'iron',24)
    m.box('LanternFloor',(0,2.19,0),(.76,.16,.76),'brass',.05)
    m.box('LanternGlass',(0,2.57,0),(.60,.68,.60),'plaster',.05)
    for x in (-.28,.28):
        for z in (-.28,.28):
            m.box('LanternFrame',(x,2.57,z),(.14,.74,.14),'iron',.03)
    verts=[(x,y,z) for y,r in ((2.92,.48),(3.20,.10))
           for x,z in ((-r,-r),(r,-r),(r,r),(-r,r))]
    faces=[(0,1,2,3),(4,7,6,5),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)]
    m.add('LanternRoof',verts,faces,'brass',bevel=.04)
    m.feature('Height',value=3.2)


def crate(m):
    m.box('CrateBody',(0,.4,0),(.68,.8,.68),'wood',.04,bottom=False)
    for sign in (-1,1):
        z=sign*.35
        for y in (.06,.74):
            m.box('CrateRails',(0,y,z),(.8,.12,.10),'wood',.03)
        for x in (-.34,.34):
            m.box('CrateRails',(x,.4,z),(.12,.56,.10),'wood',.03)
        m.beam('CrateBraces',(-.27,.16,z),(.27,.64,z),.10,'wood',.03)
    for x in (-.35,.35):
        for y in (.06,.74):
            m.box('CrateSideRails',(x,y,0),(.10,.12,.68),'wood',.03)
    m.feature('Cube',size=.8)


def fruit_stall(m):
    for z,height in ((.60,2.49),(1.50,2.88)):
        for x in (-1.25,1.25):
            m.box('StallPosts',(x,height/2,z),(.18,height,.18),'wood',.03,bottom=False)
        m.box('AwningBeams',(0,height-.11,z),(2.85,.14,.16),'wood',.03)
    verts=[]
    for z,y in ((.50,2.43),(1.65,2.93)):
        for i in range(9):
            t=i/8
            verts.append((-1.5+3*t,y-.03*math.sin(math.pi*t),z))
    uv=lambda p:((p[0]+1.5)/3,(p[2]-.50)/1.15)
    m.add('Canvas',verts,[(i,i+9,i+10,i+1) for i in range(8)],'marketcanvas',smooth=True,uv=uv)
    m.add('AwningValance',[(-1.5,2.26,.50),(-1.5,2.43,.50),
                          (1.5,2.43,.50),(1.5,2.26,.50)],[(0,1,2,3)],'marketcanvas',uv=uv)
    for x in (-1.05,1.05):
        m.box('DisplayLegs',(x,.48,-1.15),(.20,.96,.35),'wood',.04,bottom=False)
    with m.placed((0,1.05,-1.05),-math.radians(18),axis='X'):
        m.box('DisplayBoard',(0,0,0),(2.85,.16,1.5),'wood',.04)
        m.box('DisplayLip',(0,.15,-.72),(2.85,.20,.14),'wood',.03)
        for x in (-1.35,1.35):
            m.box('DisplaySides',(x,.13,0),(.15,.18,1.4),'wood',.03)
        for x,y,z in ((-.98,.26,-.25),(-.60,.26,-.25),(-.79,.41,-.09)):
            m.sphere('Apples',(x,y,z),(.40,.38,.40),'red',16,5)
            m.box('FruitStems',(x,y+.23,z),(.10,.10,.10),'wood',0)
        for x,z in ((-.13,-.18),(.17,.12)):
            m.lathe('Pears',(x,.08,z),[(0,.11),(.12,.22),(.30,.14),(.48,.07)],'pear',16)
            m.box('FruitStems',(x,.59,z),(.10,.10,.10),'wood',0)
        for x,y,z in ((.65,.21,-.18),(1.04,.21,-.12),(.84,.21,.15),(.83,.40,-.03),(.87,.57,0)):
            m.sphere('Grapes',(x,y,z),(.30,.28,.30),'grape',16,3)
    m.feature('Canopy',underside=2.4)
    m.feature('FruitDisplay',groups=['Apples','Pears','Grapes'],canopy_front=.50,tilt_deg=18)


def street_tree(m):
    m.lathe('TreePlanter',(0,0,0),[(0,.88),(.12,.94),(.24,.90),(.24,.64),(.12,.64)],'stone',24,False)
    m.cylinder('TreeSoil',(0,.05,0),.68,.10,'wood',24)
    m.lathe('TreeTrunk',(0,.10,0),[(0,.28),(.3,.24),(1.4,.20),(2.4,.14),(2.7,.10)],'wood',16)
    for end in ((-.85,2.9,.15),(.80,3.1,0),(-.10,3.65,-.4)):
        m.tube('TreeBranches',(0,1.9,0),end,.14,'wood',16)
    crowns=[((-.9,3.0,.15),(1.9,1.8,2.0),'leaves'),
            ((.85,3.45,0),(2.0,2.0,2.1),'shadeleaves'),
            ((-.1,4.0,-.4),(2.1,1.8,2.0),'leaves')]
    for p,size,mat in crowns:
        m.sphere('TreeCrown',p,size,mat,16,8)
    m.feature('CrownClumps',count=3)


def road(m, width, depth, mat):
    m.add('Paving',[(-width/2,0,-depth/2),(width/2,0,-depth/2),
                    (width/2,0,depth/2),(-width/2,0,depth/2)],[(0,3,2,1)],mat)
    m.feature('RoadWidth',width=width)


def curb(m):
    m.bevel_segments=3
    m.box('CurbStone',(0,.11,0),(2,.22,.36),'stone',.06,bottom=False)


BUILDERS={
    'MainStreet':lambda m:road(m,12,12,'main'),
    'Alley':lambda m:road(m,4,8,'alley'),
    'Curb':curb,'StreetLamp':street_lamp,'Bench':bench,'Barrel':barrel,
    'Crate':crate,'FruitStall':fruit_stall,'StreetTree':street_tree,
}
