"""Chunky stylised street furnishings in the house materials (metres, X right, Y up, front -Z)."""

import math


def hoop(m, radius, y, mat='metal', width=.07, n=18):
    m.lathe(0,y-width/2,0,[(radius,0),(radius,width)],mat,n=n,caps=False)


def gable(m, width, depth, y, rise, mat='Roof_Clay'):
    """A thick little roof with its ridge along X, so the slopes face the street."""
    w,d = width/2,depth/2
    for side in (-1,1):
        eave,ridge = (-w,y,side*d),(-w,y+rise,0)
        m.face([(-w,y,side*d),(w,y,side*d),(w,y+rise,0),(-w,y+rise,0)][::side],mat)
        m.face([(-w,y-.06,side*d),(-w,y+rise-.06,0),(w,y+rise-.06,0),(w,y-.06,side*d)][::side],'timber')
        m.beam((-w,y-.03,side*d),(w,y-.03,side*d),.08,'timber')
    m.beam((-w,y+rise,0),(w,y+rise,0),.1,'timber')
    for x in (-w,w):
        m.face([(x,y,-d),(x,y+rise,0),(x,y,d)],'timber')


def barrel(m):
    profile = [(.37,0),(.44,.28),(.47,.6),(.44,.92),(.37,1.18)]
    m.lathe(0,0,0,profile,'wood',n=18)
    for y,r in ((.16,.42),(.42,.468),(.78,.468),(1.04,.42)):
        hoop(m,r+.012,y)
    m.cylinder((0,1.19,0),.31,.03,'timber',n=18)


def bench(m):
    for x in (-.78,.78):
        m.box((x,.22,-.05),(.14,.44,.42),'timber')
        m.beam((x,.4,.2),(x,1.2,.25),.12,'timber')
    for z in (-.17,0,.17):
        m.box((0,.48,z-.02),(2.0,.08,.16),'wood')
    for y in (.78,1.05):
        m.box((0,y,.24),(1.9,.18,.06),'wood')


def crate_frame(m, w, h, d):
    for x in (-w/2+.05,w/2-.05):
        for z in (-d/2+.05,d/2-.05):
            m.box((x,h/2,z),(.11,h,.11),'timber')
    for y in (.05,h-.05):
        for z in (-d/2+.05,d/2-.05):
            m.box((0,y,z),(w,.1,.11),'timber')
        for x in (-w/2+.05,w/2-.05):
            m.box((x,y,0),(.11,.1,d),'timber')


def crate_closed(m):
    w,h,d = 1.12,.88,1.0
    m.box((0,h/2,0),(w-.06,h-.04,d-.06),'wood')
    crate_frame(m,w,h,d)
    m.beam((-w/2+.1,.12,-d/2-.01),(w/2-.1,h-.12,-d/2-.01),.1,'timber',.04)


def crate_open(m):
    w,h,d = 1.12,.8,.92
    for x in (-w/2+.04,w/2-.04):
        m.box((x,h/2,0),(.06,h-.04,d-.06),'wood')
    for z in (-d/2+.04,d/2-.04):
        m.box((0,h/2,z),(w-.06,h-.04,.06),'wood')
    m.box((0,.06,0),(w-.06,.06,d-.06),'wood')
    m.box((0,h*.55,0),(w-.14,h*.6,d-.14),'Grain')
    crate_frame(m,w,h,d)
    for i,(x,z) in enumerate(((-.25,-.15),(.05,.1),(.28,-.12),(-.05,-.2),(.22,.18))):
        m.ellipsoid((x,h*.87,z),(.11,.1,.11),'Apple_Red' if i%2 else 'Apple_Green',n=10,rings=6)


def wheelbarrow(m):
    m.cylinder((0,.36,-1.0),.36,.12,'timber',n=18,axis=(1,0,0))
    m.cylinder((0,.36,-1.0),.38,.08,'metal',n=18,axis=(1,0,0))
    m.cylinder((0,.36,-1.0),.09,.2,'metal',n=10,axis=(1,0,0))
    for x in (-.4,.4):
        m.beam((x*.5,.36,-1.0),(x,.72,1.25),.09,'timber')
        m.box((x,.32,.45),(.08,.64,.08),'timber')
    m.box((0,.6,-.05),(.86,.08,1.15),'wood')
    for x in (-.45,.45):
        m.box((x,.85,-.05),(.06,.5,1.15),'wood')
    m.box((0,.85,-.62),(.96,.5,.06),'wood')
    m.box((0,.85,.52),(.96,.5,.06),'wood')
    m.box((0,.78,-.05),(.84,.24,1.05),'soil')


def hay_bale(m):
    m.box((0,.46,0),(1.44,.9,.94),'Grain')
    for x in (-.38,.38):
        m.box((x,.46,0),(.06,.92,.96),'timber')


def sack(m, x, y, z, yaw=0):
    m.ellipsoid((x,y+.3,z),(.3,.32,.26),'Linen',n=12,rings=8)
    m.cylinder((x,y+.66,z),.08,.12,'Linen',n=8,top=.11)
    m.cylinder((x,y+.6,z),.09,.04,'canvas',n=8)


def sack_stack(m):
    for x in (-.55,0,.55):
        sack(m,x,0,0)
    for x in (-.28,.28):
        sack(m,x,.5,.02)
    sack(m,0,1.0,.04)


def firewood_rack(m):
    for x in (-.9,.9):
        for z in (-.3,.3):
            m.box((x,.65,z),(.1,1.3,.1),'timber')
    m.box((0,.05,0),(1.9,.1,.7),'timber')
    m.box((0,1.3,0),(2.0,.08,.82),'Roof_Clay')
    for row in range(4):
        for i in range(7):
            x = -.72+i*.24+(row%2)*.12
            if x > .82:
                continue
            m.cylinder((x,.2+row*.21,0),.1,.66,'Bark',n=8,axis=(0,0,1))


def clothesline(m):
    for x in (-1.6,1.6):
        m.box((x,1.25,0),(.1,2.5,.1),'timber')
        m.box((x,2.45,0),(.5,.08,.08),'timber')
    m.beam((-1.6,2.25,0),(1.6,2.25,0),.025,'Linen')
    for x,mat,h in ((-1.05,'Linen',.8),(-.36,'Canvas_Blue',.65),(.33,'Linen',.9),(1.02,'Canvas_Red',.7)):
        m.box((x,2.25-h/2,0),(.6,h,.03),mat)


def wash_tub(m):
    m.lathe(0,0,0,[(.66,0),(.74,.5),(.76,.52)],'wood',n=20,caps=False)
    m.ring(0,0,.62,.76,.5,.55,'wood',n=20)
    m.cylinder((0,.03,0),.66,.06,'wood',n=20)
    m.cylinder((0,.42,0),.68,.02,'water',n=20)
    for y,r in ((.12,.68),(.4,.735)):
        hoop(m,r+.012,y)


def well(m):
    m.ring(0,0,.7,1.0,0,.9,'stone',n=24)
    m.ring(0,0,.68,1.06,.9,1.0,'trim',n=24)
    m.cylinder((0,.6,0),.7,.04,'water',n=24)
    for x in (-.9,.9):
        m.box((x,1.95,0),(.16,2.1,.16),'timber')
    m.cylinder((0,2.25,0),.1,1.8,'timber',n=10,axis=(1,0,0))
    m.beam((.9,2.25,0),(1.12,2.25,0),.06,'metal')
    m.beam((1.12,2.25,0),(1.12,1.95,0),.06,'metal')
    m.beam((0,2.2,0),(0,1.55,0),.02,'Linen')
    m.lathe(0,1.3,0,[(.14,0),(.17,.26)],'wood',n=12)
    hoop(m,.165,1.48,width=.04,n=12)
    gable(m,2.1,1.9,3.0,.75)


def planter(m):
    m.box((0,.3,0),(1.2,.6,1.2),'wood')
    for y in (.08,.56):
        m.box((0,y,0),(1.26,.1,1.26),'timber')
    m.box((0,.58,0),(1.05,.04,1.05),'soil')
    m.ellipsoid((0,.88,0),(.52,.36,.52),'Leaf_Body',n=14,rings=8)
    for x,z,col in ((-.22,-.3,'Canvas_Red'),(.25,-.22,'Canvas_Gold'),(.05,-.4,'Linen'),(-.32,.05,'Canvas_Red'),(.3,.12,'Canvas_Gold')):
        m.ellipsoid((x,1.05,z),(.09,.07,.09),col,n=8,rings=5)


def lantern_post(m):
    m.box((0,.12,0),(.42,.24,.42),'stone')
    m.lathe(0,.24,0,[(.1,0),(.08,2.3)],'timber',n=10)
    m.beam((0,2.35,0),(.5,2.35,0),.08,'timber')
    m.beam((.5,2.35,0),(.5,2.2,0),.03,'metal')
    for y in (1.8,2.15):
        m.box((.5,y,0),(.26,.05,.26),'metal')
    m.box((.5,1.98,0),(.2,.3,.2),'warm_glass')
    m.lathe(.5,2.16,0,[(.19,0),(.03,.14)],'metal',n=8)


def flower_pots(m):
    for x,z,r,h,col in ((-.35,0,.24,.36,'Canvas_Red'),(.18,-.08,.2,.3,'Canvas_Gold'),(.05,.3,.17,.26,'Linen')):
        m.lathe(x,0,z,[(r*.75,0),(r,h),(r*1.08,h+.03)],'pottery',n=12)
        m.ellipsoid((x,h+.12,z),(r*.95,r*.7,r*.95),'Leaf_Body',n=10,rings=6)
        for k in range(4):
            a = k*math.tau/4+x*3
            m.ellipsoid((x+math.cos(a)*r*.55,h+.22,z+math.sin(a)*r*.55),(.05,.04,.05),col,n=6,rings=4)


def shrub(m):
    m.ellipsoid((0,.55,0),(.85,.6,.8),'Leaf_Shadow',n=16,rings=9)
    m.ellipsoid((.25,.75,-.2),(.6,.48,.55),'Leaf_Body',n=14,rings=8)
    m.ellipsoid((-.3,.8,.1),(.5,.42,.5),'Leaf_Sun',n=14,rings=8)


def flower_patch(m):
    for x,z,r in ((-.5,0,.45),(.2,.25,.4),(.45,-.25,.35),(-.1,-.35,.3)):
        m.ellipsoid((x,.12,z),(r,.22,r),'Leaf_Body',n=12,rings=6)
    for i in range(14):
        a = i*2.4
        rr = .15+.55*((i*37)%10)/10
        m.ellipsoid((math.cos(a)*rr,.3,math.sin(a)*rr*.8),(.07,.05,.07),('Canvas_Red','Canvas_Gold','Linen','Canvas_Blue')[i%4],n=6,rings=4)


def signpost(m):
    m.box((0,1.25,0),(.14,2.5,.14),'timber')
    for y,yaw,w in ((2.1,.3,.95),(1.75,-.5,.85),(1.42,1.2,.8)):
        m.box((math.cos(yaw)*w*.4,y,-math.sin(yaw)*w*.4),(w,.2,.05),'wood',yaw=yaw)
    m.lathe(0,2.5,0,[(.11,0),(.02,.14)],'timber',n=8)


def hand_cart(m):
    for x in (-.62,.62):
        m.cylinder((x,.45,0),.45,.1,'timber',n=16,axis=(1,0,0))
        m.cylinder((x,.45,0),.47,.06,'metal',n=16,axis=(1,0,0))
    m.cylinder((0,.45,0),.05,1.3,'metal',n=8,axis=(1,0,0))
    m.box((0,.72,.1),(1.1,.1,1.5),'wood')
    for x in (-.53,.53):
        m.box((x,.88,.1),(.06,.28,1.5),'wood')
    m.box((0,.88,.84),(1.1,.28,.06),'wood')
    for x in (-.4,.4):
        m.beam((x,.72,-.6),(x*.8,.85,-1.35),.08,'timber')
    m.box((-.2,1.05,.3),(.5,.4,.5),'wood')
    m.box((.25,1.0,-.1),(.45,.3,.4),'Grain')
    sack(m,.2,.78,.45)


def trough(m):
    m.box((0,.35,0),(1.9,.5,.7),'stone')
    m.box((0,.62,0),(1.95,.06,.75),'trim')
    m.box((0,.58,0),(1.7,.02,.5),'water')


def crate_stack(m):
    for x,y,z,yaw in ((-.45,0,0,0),(.6,0,.05,.12),(0,.88,.02,-.08)):
        m.box((x,y+.42,z),(.9,.82,.82),'wood',yaw=yaw)
        m.box((x,y+.42,z),(.94,.12,.86),'timber',yaw=yaw)
        m.box((x,y+.03,z),(.94,.06,.86),'timber',yaw=yaw)
        m.box((x,y+.81,z),(.94,.06,.86),'timber',yaw=yaw)


def pottery_set(m):
    for x,z,r,h in ((-.4,0,.26,.75),(.2,-.1,.22,.6),(.05,.35,.3,.5),(.5,.25,.16,.42)):
        m.lathe(x,0,z,[(r*.55,0),(r,h*.45),(r*.85,h*.85),(r*.45,h*.92),(r*.5,h)],'pottery',n=14)


def boulders(m):
    for x,z,r in ((0,0,.55),(.65,.2,.35),(-.45,.35,.3)):
        m.ellipsoid((x,r*.55,z),(r*1.1,r*.85,r),'Rock',n=9,rings=5)


def notice_board(m):
    for x in (-.75,.75):
        m.box((x,1.1,0),(.12,2.2,.12),'timber')
    m.box((0,1.45,0),(1.5,1.0,.06),'wood')
    gable(m,1.8,.5,2.0,.22)
    for x,y,w,h in ((-.4,1.6,.4,.5),(.1,1.5,.35,.4),(.45,1.3,.3,.45),(-.1,1.2,.3,.25)):
        m.box((x,y,-.045),(w,h,.01),'Paper')


def cafe_table(m):
    m.cylinder((0,.72,0),.55,.06,'wood',n=16)
    m.lathe(0,0,0,[(.25,0),(.06,.08),(.05,.7)],'timber',n=10)
    for a in (0,math.pi):
        x,z = math.cos(a)*.95,math.sin(a)*.95
        m.cylinder((x,.45,z),.22,.06,'wood',n=12)
        for k in range(3):
            b = k*math.tau/3
            m.beam((x+math.cos(b)*.15,0,z+math.sin(b)*.15),(x+math.cos(b)*.1,.43,z+math.sin(b)*.1),.05,'timber')
    m.cylinder((0,1.5,0),.03,1.6,'timber',n=6)
    m.lathe(0,2.05,0,[(1.15,0),(.9,.18),(.05,.42)],'Canvas_Red',n=8,caps=False)
    m.ellipsoid((0,.82,0),(.09,.08,.09),'Apple_Red',n=8,rings=5)
    m.lathe(.25,.75,.1,[(.05,0),(.06,.16),(.05,.18)],'pottery',n=8)


def beehives(m):
    m.box((0,.3,0),(1.6,.08,.6),'timber')
    for x in (-.7,.7):
        m.box((x,.15,0),(.1,.3,.5),'timber')
    for x in (-.45,.45):
        m.lathe(x,.34,0,[(.28,0),(.3,.2),(.27,.38),(.18,.55),(.02,.62)],'Grain',n=12)
        for y,r in ((.12,.305),(.28,.29),(.44,.24)):
            hoop(m,r+.01,.34+y,'Bark',.035,12)
        m.box((x,.4,-.29),(.1,.06,.02),'timber')


def scarecrow(m):
    m.box((0,1.1,0),(.1,2.2,.1),'timber')
    m.box((0,1.55,0),(1.4,.08,.08),'timber')
    m.box((0,1.3,0),(.5,.65,.24),'Canvas_Blue')
    for x in (-.45,.45):
        m.box((x,1.5,0),(.5,.16,.18),'Canvas_Blue')
        m.ellipsoid((x*1.55,1.5,0),(.09,.07,.07),'Grain',n=8,rings=5)
    m.ellipsoid((0,1.82,0),(.18,.2,.17),'Linen',n=10,rings=6)
    m.lathe(0,1.94,0,[(.36,0),(.17,.03),(.15,.22),(.02,.24)],'Grain',n=12)


def pumpkin_patch(m):
    for x,z,r in ((-.5,-.1,.28),(.15,.2,.34),(.55,-.25,.24),(-.1,-.35,.2)):
        m.ellipsoid((x,r*.75,z),(r,r*.75,r),'Spice_Ochre',n=12,rings=7)
        m.cylinder((x,r*1.5+.03,z),.035,.1,'Bark',n=6)
    m.ellipsoid((0,.07,0),(.95,.1,.55),'Leaf_Body',n=12,rings=5)


def water_pump(m):
    m.box((0,.15,0),(.9,.3,.9),'stone')
    m.box((0,.32,0),(.95,.05,.95),'trim')
    m.box((0,.85,.15),(.22,1.0,.22),'metal')
    m.beam((0,1.15,.04),(0,1.0,-.3),.08,'metal')
    m.beam((0,1.35,.15),(.1,1.5,.65),.05,'metal')
    m.lathe(0,.35,-.2,[(.22,0),(.26,.3)],'wood',n=12,caps=False)
    m.cylinder((0,.36,-.2),.22,.02,'wood',n=12)


def flag_pole(m):
    m.box((0,.15,0),(.5,.3,.5),'stone')
    m.lathe(0,.3,0,[(.06,0),(.04,5.2)],'timber',n=8)
    m.ellipsoid((0,5.55,0),(.08,.08,.08),'Brass',n=8,rings=5)
    for i in range(6):
        y0,y1 = 5.3-i*.3,5.3-(i+1)*.3
        x0,x1 = .05,1.35
        wave = .1*math.sin(i*1.2)
        m.face([(x0,y0,0),(x1,y0,wave),(x1,y1,wave),(x0,y1,0)],'Canvas_Blue' if i%2==0 else 'Canvas_Gold')


def log_pile(m):
    for row,count in enumerate((4,3,2)):
        for i in range(count):
            x = (i-(count-1)/2)*.42
            m.cylinder((x,.2+row*.36,0),.2,1.6,'Bark',n=10,axis=(0,0,1))
            for z in (-.8,.8):
                m.cylinder((x,.2+row*.36,z),.17,.02,'Oak',n=10,axis=(0,0,1))
    for x in (-1.0,1.0):
        m.box((x,.4,0),(.08,.8,.08),'timber')


def tool_rack(m):
    for x in (-.7,.7):
        m.box((x,.75,0),(.1,1.5,.1),'timber')
    m.box((0,1.35,0),(1.6,.08,.1),'timber')
    m.box((0,.3,0),(1.6,.08,.1),'timber')
    for x,tool in ((-.45,'shovel'),(-.1,'rake'),(.25,'fork'),(.55,'shovel')):
        m.beam((x,.05,-.12),(x+.05,1.55,-.08),.04,'wood')
        if tool=='shovel':
            m.box((x,.18,-.12),(.22,.3,.03),'metal')
        elif tool=='rake':
            m.box((x+.05,1.55,-.08),(.4,.05,.05),'metal')
        else:
            for k in (-1,0,1):
                m.beam((x+k*.06,.05,-.12),(x+k*.05,.35,-.12),.025,'metal')


def chicken_coop(m):
    for x in (-.55,.55):
        for z in (-.4,.4):
            m.box((x,.3,z),(.1,.6,.1),'timber')
    m.box((0,.85,0),(1.3,.6,1.0),'wood')
    m.box((0,.62,-.55),(.5,.05,.12),'timber')
    m.beam((.1,.6,-.52),(.4,0,-1.0),.25,'wood',.04)
    gable(m,1.5,1.2,1.15,.4)
    for x,z in ((-.5,-1.1),(.6,-.9),(-.1,-1.4)):
        m.ellipsoid((x,.18,z),(.12,.12,.18),'Linen',n=8,rings=5)
        m.ellipsoid((x,.33,z-.14),(.07,.07,.07),'Linen',n=6,rings=4)
        m.box((x,.4,z-.15),(.02,.06,.06),'Canvas_Red')


def garden_arch(m):
    for x in (-.8,.8):
        for z in (-.25,.25):
            m.box((x,1.0,z),(.08,2.0,.08),'wood')
    for i in range(8):
        a0,a1 = math.pi*i/8,math.pi*(i+1)/8
        for z in (-.25,.25):
            m.beam((math.cos(a0)*.8,2.0+math.sin(a0)*.5,z),(math.cos(a1)*.8,2.0+math.sin(a1)*.5,z),.07,'wood')
    for i in range(9):
        a = math.pi*i/8
        m.ellipsoid((math.cos(a)*.8,2.0+math.sin(a)*.5,0),(.24,.2,.32),'Leaf_Body',n=8,rings=5)
        m.ellipsoid((math.cos(a)*.8,2.0+math.sin(a)*.5+.12,-.2),(.07,.06,.07),'Canvas_Red' if i%2 else 'Linen',n=6,rings=4)
    for x in (-.8,.8):
        for y in (.5,1.0,1.5):
            m.ellipsoid((x,y,0),(.16,.22,.3),'Leaf_Shadow',n=8,rings=5)


def dovecote(m):
    m.box((0,.15,0),(.6,.3,.6),'stone')
    m.box((0,1.5,0),(.14,2.6,.14),'timber')
    m.box((0,3.1,0),(.9,.75,.9),'Plaster')
    for x in (-.2,.2):
        m.cylinder((x,3.15,-.452),.12,.01,'Iron',n=10,axis=(0,0,1))
    m.box((0,2.72,0),(1.0,.05,1.0),'timber')
    corners = [(-.58,-.58),(.58,-.58),(.58,.58),(-.58,.58)]
    for (x0,z0),(x1,z1) in zip(corners,corners[1:]+corners[:1]):
        m.face([(x0,3.47,z0),(x1,3.47,z1),(0,4.1,0)],'Roof_Clay')


AWNINGS = {'Produce_Stall':'Canvas_Green','Bread_Stall':'Canvas_Gold','Cloth_Stall':'Canvas_Blue','Fish_Stall':'Canvas_Red'}


def stall(kind):
    def build(m):
        for x in (-1.5,1.5):
            for z in (-1.0,1.0):
                m.box((x,1.3,z),(.14,2.6 if z<0 else 2.9,.14),'timber')
        m.box((0,.5,-.85),(3.1,1.0,.5),'wood')
        m.box((0,1.03,-.88),(3.24,.07,.62),'timber')
        m.box((0,.35,.6),(3.0,.7,.6),'wood')
        cloth = AWNINGS[kind]
        stripes = 7
        for i in range(stripes):
            x = -1.62+(i+.5)*3.24/stripes
            m.face([(x-.231,2.55,-1.3),(x+.231,2.55,-1.3),(x+.231,2.95,1.15),(x-.231,2.95,1.15)],
                   cloth if i%2==0 else 'Linen')
            m.box((x,2.42,-1.3),(.46,.26,.02),cloth if i%2==0 else 'Linen')
    return build


RECIPES = {
    'Barrel': barrel, 'Bench': bench, 'Crate_Closed': crate_closed, 'Crate_Open': crate_open,
    'Wheelbarrow': wheelbarrow, 'Hay_Bale': hay_bale, 'Sack_Stack': sack_stack,
    'Firewood_Rack': firewood_rack, 'Clothesline': clothesline, 'Wash_Tub': wash_tub,
    'Well': well, 'Planter': planter, **{name: stall(name) for name in AWNINGS},
    'Lantern_Post': lantern_post, 'Flower_Pots': flower_pots, 'Shrub': shrub, 'Flower_Patch': flower_patch,
    'Signpost_Arrows': signpost, 'Hand_Cart': hand_cart, 'Stone_Trough': trough, 'Crate_Stack': crate_stack,
    'Pottery_Set': pottery_set, 'Boulders': boulders, 'Notice_Board': notice_board,
    'Cafe_Table': cafe_table, 'Beehives': beehives, 'Scarecrow': scarecrow, 'Pumpkin_Patch': pumpkin_patch,
    'Water_Pump': water_pump, 'Flag_Pole': flag_pole, 'Log_Pile': log_pile, 'Tool_Rack': tool_rack,
    'Chicken_Coop': chicken_coop, 'Garden_Arch': garden_arch, 'Dovecote': dovecote,
}
