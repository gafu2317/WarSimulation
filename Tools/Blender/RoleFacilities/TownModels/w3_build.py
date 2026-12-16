"""Build the four trade-quarter landmarks. Run from the project root."""
import math
import sys
from pathlib import Path
from collections import defaultdict

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[4]
CITY = ROOT / "Assets/Models/Kingdom/CityV2"
OUT = ROOT / "Art/RoleFacilities/TownModels"
QA = ROOT / "Artifacts/TownModels"
WOOD = "DarkTimber"
STONE = "Limestone"
TAU = math.tau


def solid(mat, vertices, faces):
    vs, fs = parts[mat]
    offset = len(vs)
    vs.extend(tuple(v) for v in vertices)
    fs.extend(tuple(i + offset for i in f) for f in faces if any(vertices[i][2] != 0 for i in f))


def prism(mat, lower, upper):
    n = len(lower)
    solid(mat, lower + upper, [tuple(reversed(range(n))), tuple(range(n, 2*n))] +
          [(i, (i+1)%n, (i+1)%n+n, i+n) for i in range(n)])


def box(mat, x, y, z, w, d, h):
    ring = [(x+a*w/2, y+b*d/2, z) for a,b in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    prism(mat, ring, [(a,b,z+h) for a,b,_ in ring])


def roundwork(mat,x,y,z,r,s,h,n=16):
    def ring(radius,level):
        return [(x+radius*math.cos(TAU*i/n), y+radius*math.sin(TAU*i/n),level) for i in range(n)]
    prism(mat, ring(r,z), ring(s,z+h))


def beam(mat, a,b,w,d=None):
    a,b=Vector(a),Vector(b)
    axis=(b-a).normalized()
    u=axis.cross(Vector((0,1,0)))
    if u.length < .01:
        u=axis.cross(Vector((0,0,1)))
    u.normalize()
    v=axis.cross(u)
    offsets=[u*i*w/2+v*j*(d or w)/2 for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    prism(mat,[a+p for p in offsets],[b+p for p in offsets])


def start_group():
    return {mat:len(vs) for mat,(vs,_) in parts.items()}


def place_group(start, transform):
    for mat,(vs,_) in parts.items():
        idx=start.get(mat,0)
        vs[idx:]=[transform(*v) for v in vs[idx:]]


def window(x,y,z,width,height,angle=0,grille=False):
    start=start_group()
    box(WOOD,0,0,0,width+.22,.23,height+.2)
    box("Window_Amber",0,-.15,.095,width,.09,height)
    for dz in [.06,height+.12]:
        box(WOOD,0,-.095,dz,width+.38,.29,.14)
    for dx in [-1,1]:
        sx=dx*(width/2+.3)
        box("Oak",sx,-.07,.08,.38,.12,height)
        for dz in [.24,height-.18]:
            box(WOOD,sx,-.15,dz,.39,.075,.083)
    for fraction in ([-.29,0,.29] if grille else [0]):
        box("Iron" if grille else WOOD,fraction*width,-.216,.09,.076,.08,height+.025)
    box("Iron" if grille else WOOD,0,-.226,height*.51,width+.06,.07,.082)
    box("Carved_Limestone",0,-.07,-.16,width+.36,.43,.16)
    box("Carved_Limestone",0,-.11,-.045,width+.53,.54,.105)
    c,s=math.cos(angle),math.sin(angle)
    place_group(start,lambda a,b,h:(x+c*a-s*b,y+s*a+c*b,z+h))


def chimney(x,y,base):
    box("Brick",x,y,base,.8,.88,2.8)
    box(STONE,x,y,base+2.65,1.01,1.04,.24)
    box("Iron",x,y,base+2.89,.54,.59,.02)


def dormer(x,y,w,h,side):
    # The back edge intersects the main roof and the window faces the eave.
    start=start_group()
    box("Plaster",0,.73,0,1.72,1.64,1.44)
    window(0,-.1,.32,.69,.80)
    solid("Plaster",[(-.86,-.09,1.43),(.86,-.09,1.43),(0,-.09,2.23)],[(0,1,2)])
    for dx in [-1,1]:
        end=dx*1.04
        pts=[(0,-.29,2.23),(end,-.29,1.38),(end,2.05,1.38),(0,2.05,2.23)]
        if dx<0:pts.reverse()
        prism("Roof_Clay",pts,[(a,b,c+.13) for a,b,c in pts])
        beam(WOOD,(end,-.31,1.38),(0,-.31,2.23),.15)
    place_group(start,lambda a,b,c:(x+side*(w*.38-b),y+side*a,h+w*.096+c))


def lantern(x,y,top,scale=1):
    k=scale
    beam("Iron",(x,y,top),(x,y,top-.47*k),.075*k)
    roundwork("Brass",x,y,top-.70*k,.43*k,.10*k,.24*k,6)
    roundwork("Window_Amber",x,y,top-1.28*k,.28*k,.38*k,.60*k,6)
    roundwork("Brass",x,y,top-1.43*k,.13*k,.31*k,.16*k,6)
    for i in range(6):
        a=TAU*i/6
        beam("Iron",(x+.28*k*math.cos(a),y+.28*k*math.sin(a),top-1.28*k),
             (x+.38*k*math.cos(a),y+.38*k*math.sin(a),top-.68*k),.045*k)


def house(x,y,w,d,h,roof):
    front=y-d/2
    box("Fieldstone",x,y,0,w+.2,d+.2,.45)
    box(STONE,x,y,.44,w,d,2.18)
    box("Plaster",x,y,2.62,w,d,h-2.62)
    box("Weathering",x,y,.425,w+.026,d+.026,.55)
    rise=w*.45
    for yy in [front,y+d/2]:
        for z in [2.6,h-.15]:
            box(WOOD,x,yy,z,w+.22,.22,.18)
        for i in range(5):
            xx=x-w/2+i*w/4
            box(WOOD,xx,yy,2.67,.19,.19,h-2.71)
            if i<4:
                beam(WOOD,(xx,yy,h-.98),(xx+.78,yy,h-.13),.14)
        box(WOOD,x,yy,h,.22,.24,rise)
        for side in (-1,1):
            beam(WOOD,(x+side*w*.34,yy,h+.07),(x,yy,h+rise*.88),.16)
        if yy==front:
            window(x,yy-.03,h+.30,.76,.88)
    for side in (-1,1):
        xx=x+side*w/2
        for i in range(1,4):
            box(WOOD,xx,front+d*i/4,2.64,.2,.2,h-2.70)
        box(WOOD,xx,y,2.61,.24,d-.09,.22)
        for i in range(4):
            beam(WOOD,(xx,front+d*i/4+.15,2.84),(xx,front+d*i/4+1.12,3.97),.15)
        for yy in [front+d*.25,front+d*.74]:
            window(xx,yy,3.12,1.05,1.3,side*math.pi/2,name=="Bank")
        if name!="Casino":
            for yy in [front+d*.28,front+d*.72]:
                dormer(x,yy,w,h,side)
    for yy in [front,y+d/2]:
        solid("Plaster",[(x-w/2,yy,h),(x+w/2,yy,h),(x,yy,h+rise)],[(0,1,2) if yy==front else (2,1,0)])
    for side in (-1,1):
        edge=x+side*(w/2+.5)
        pts=[(x,front-.48,h+rise+.12),(edge,front-.48,h-.33),(edge,y+d/2+.48,h-.33),(x,y+d/2+.48,h+rise+.12)]
        if side<0: pts.reverse()
        prism(roof,pts,[(a,b,c+.16) for a,b,c in pts])
        beam(WOOD,(edge,front-.53,h-.34),(edge,y+d/2+.53,h-.34),.2)
        for yy in [front-.48,y+d/2+.48]:
            beam(WOOD,(edge,yy,h-.32),(x,yy,h+rise+.12),.2)
    for xx in (x-w*.26,x+w*.26):
        window(xx,front-.035,3.09,1.06,1.33,grille=name=="Bank")
    if name in ("Tavern","Bank"):
        chimney(x-w*.23,y+d*.26,h+rise*.53-.18)


def entry(x,y,metal=False):
    box(STONE,x,y-.62,0,2.7,1.26,.16)
    box(STONE,x,y-.33,.16,2.48,.72,.17)
    box(WOOD,x,y-.08,.32,2.3,.28,2.61)
    box("Iron" if metal else "Door_Oak",x,y-.25,.33,1.94,.16,2.36)
    for z in (.65,1.98):
        box("Brass" if metal else "Iron",x,y-.35,z,1.87,.09,.11)
    return (x,y-1.25,0)


def sign(x,y,z,icon):
    beam(WOOD,(x,y+.66,z+2.72),(x,y-.18,z+2.72),.18)
    box(WOOD,x,y,z+2.64,2.52,.22,.18)
    for dx in (-.82,.82):
        box("Iron",x+dx,y,z+2.17,.09,.09,.49)
    box("Brass",x,y,z,2.27,.18,2.2)
    if icon:
        solid(icon,[(x-1.06,y-.1,z+.07),(x+1.06,y-.1,z+.07),(x+1.06,y-.1,z+2.13),(x-1.06,y-.1,z+2.13)],[(0,1,2,3)])
    else:
        box(WOOD,x,y-.1,z+.07,2.1,.08,2.06)
        balance(x,y-.2,z+.27,.87)


def balance(x,y,z,k):
    beam("Brass",(x,y,z),(x,y,z+1.65*k),.14*k)
    beam("Brass",(x-k,y,z+1.49*k),(x+k,y,z+1.49*k),.11*k)
    for side in (-1,1):
        xx=x+side*.85*k
        for dx in (-.37,.37):
            beam("Brass",(xx,y,z+1.49*k),(xx+dx*k,y,z+.52*k),.045*k)
        roundwork("Brass",xx,y,z+.34*k,.17*k,.41*k,.2*k)
        for i in range(3):
            roundwork("Brass",xx,y,z+(.538+i*.057)*k,(.28-i*.012)*k,(.28-i*.012)*k,.059*k)


def barrel(x,y,z,r):
    for a,b,level,height in [(.82,1,0,.44),(1,1,.44,.67),(1,.82,1.11,.44)]:
        roundwork("Oak",x,y,z+level*r,r*a,r*b,r*height)
    for level,radius in [(.25,.94),(.76,1.025),(1.27,.96)]:
        roundwork("Iron",x,y,z+level*r,r*radius,r*radius,.085*r)


def tavern():
    house(-2.65,.45,10.85,12.76,6.18,"Roof_Clay")
    door=entry(-2.65,-5.93)
    x,y=-5.96,-6.63
    sign(x,y,3.35,"Sign_Tavern")
    beam(WOOD,(x,-5.83,5.98),(x,y-.12,6.11),.22)
    beam(WOOD,(x,-5.84,5.14),(x,y+.09,5.98),.16)
    roundwork("Oak",x-.16,y-.20,3.58,.65,.72,1.6,12)
    for z,r in [(3.59,.66),(4.29,.70),(5.06,.74)]:
        roundwork("Brass",x-.16,y-.20,z,r,r,.15,12)
    for a,b in [((.32,4.83),(.95,4.82)),((.95,4.82),(1.09,4.42)),((1.09,4.42),(.88,4.10)),((.88,4.10),(.34,4.08))]:
        beam("Brass",(x+a[0],y-.2,a[1]),(x+b[0],y-.2,b[1]),.22,.18+.07*a[0])
    roundwork("Linen",x-.16,y-.20,5.18,.7,.66,.16,12)
    x,y=5.21,3.68
    roundwork("Fieldstone",x,y,0,3.38,3.38,3.23,8)
    roundwork("Plaster",x,y,3.23,3.16,3.16,5.61,8)
    for z in [3.17,5.85,8.64]:
        roundwork(WOOD,x,y,z,3.26,3.26,.22,8)
    for i in range(8):
        c,s=math.cos(i*TAU/8),math.sin(i*TAU/8)
        nx,ny=math.cos((i+1)*TAU/8),math.sin((i+1)*TAU/8)
        def pos(f,z):
            return (x+3.16*((1-f)*c+f*nx),y+3.16*((1-f)*s+f*ny),z)
        beam(WOOD,pos(0,3.30),pos(0,8.70),.21)
        beam(WOOD,pos(.03,6.18),pos(.9,8.54),.19)
        if i in [0,5,6,7]:
            px,py,_=pos(.5,0)
            window(px,py,4.14,.62,.94,(i+.5)*TAU/8+math.pi/2)
    roundwork("Roof_Clay",x,y,8.84,3.58,1.23,2.78,8)
    roundwork(WOOD,x,y,11.62,1.18,1.18,.95,8)
    for z in [11.82,12.10,12.38]:
        roundwork("Oak",x,y,z,1.27,1.21,.13,8)
    roundwork("Roof_Clay",x,y,12.57,1.55,.05,1.78,8)
    box("Oak",5.83,-3.65,0,5.95,6.50,.31)
    for xx in [3.17,8.48]:
        for yy in [-5.76,-1.52]:
            box(WOOD,xx,yy,.31,.18,.18,3.07)
        beam(WOOD,(xx,-6,3.4),(xx,-1.27,3.4),.20)
    for i in range(7):
        xx=3.0+i*.81
        for y1,y2,z1,z2 in [(-3.35,-1.26,4.31,3.42),(-5.96,-3.35,3.42,4.31)]:
            pts=[(xx,y1,z1),(xx+.81,y1,z1),(xx+.81,y2,z2),(xx,y2,z2)]
            solid("Canvas_Green" if i%2==0 else "Linen",pts,[(0,1,2,3)])
    for xx,wd,z in [(5.87,1.25,1.24),(4.64,.49,.79),(7.10,.49,.79)]:
        box("Oak",xx,-3.73,z,wd,3.85,.15)
        for yy in [-5.14,-2.30]:
            box(WOOD,xx,yy,.31,wd*.67,.22,z-.30)
    for xx in [3.81,6.01,7.91]: barrel(xx,-.72,.31,.68)
    lantern(3.17,-5.74,3.33,.79)
    lantern(8.48,-5.74,3.33,.79)
    return door


def bank():
    house(0,1.13,12.9,11.42,6.36,"Roof_Clay")
    for x in [-7.41,7.41]:
        box("Fieldstone",x,.65,0,2.44,11.72,.53)
        box(STONE,x,.65,.53,2.29,11.48,4.53)
        box("Weathering",x,.65,.50,2.32,11.51,.51)
        box("Carved_Limestone",x,.65,5.06,2.56,11.75,.29)
        for yy in [-2.8,.39,3.48]:
            window(x+math.copysign(1.15,x),yy,2.08,.86,1.4,math.copysign(math.pi/2,x),True)
    box(STONE,0,-5.48,0,6.84,2.15,4.80)
    for x in [-3.86,-2.68,2.68,3.86]:
        box("Fieldstone",x,-6.46,0,.89,.88,.46)
        roundwork(STONE,x,-6.46,.46,.41,.33,3.91,8)
        box("Carved_Limestone",x,-6.46,4.36,.88,.94,.33)
    box("Carved_Limestone",0,-5.89,4.67,8.81,2.87,.37)
    face=[(-4.39,-7.29,5.04),(4.39,-7.29,5.04),(0,-7.29,7.02)]
    prism(STONE,list(reversed(face)),[(a,b+2.81,c) for a,b,c in reversed(face)])
    for side in [-1,1]:
        beam("Carved_Limestone",(0,-7.32,7.04),(side*4.42,-7.32,5.05),.26)
    sign(0,-6.92,2.86,"")
    door=entry(0,-6.57,True)
    roundwork(STONE,0,-4.46,11.93,.85,.65,.73,8)
    balance(0,-4.46,12.64,2.76)
    for i in range(5):
        roundwork("Brass",0,-4.53,12.58+i*.13,.72-i*.053,.72-i*.053,.14,16)
    x,y=6.67,3.64
    box(STONE,x,y,4.96,3.62,3.53,4.50)
    for dx in [-1.7,1.7]:
        for dy in [-1.64,1.64]:
            box("Fieldstone",x+dx,y+dy,5.02,.38,.38,4.48)
    window(x,y-1.78,6.67,1.10,1.55,grille=True)
    box("Carved_Limestone",x,y,9.46,4.04,3.95,.40)
    for dx in [-1.54,0,1.54]:
        for dy in [-1.55,1.55]:
            box(STONE,x+dx,y+dy,9.86,.77,.75,.70)
    return door


def casino():
    house(0,-4.65,9.6,7.35,5.46,"Canvas_Red")
    door=entry(0,-8.325)
    for i,angle in enumerate([-.55,-.17,.20,.55]):
        start=start_group()
        box("Brass",0,0,0,1.40,.18,2.38)
        box("Paper",0,-.104,.085,1.24,.07,2.20)
        for z,size in [(.46,.16),(1.18,.34),(1.90,.16)]:
            pts=[(-size,-.15,z),(0,-.15,z-size*1.28),(size,-.15,z),(0,-.15,z+size*1.28)]
            prism("Canvas_Red" if i%2 else "Iron",list(reversed(pts)),[(a,b+.023,c) for a,b,c in reversed(pts)])
        c,s=math.cos(angle),math.sin(angle)
        place_group(start,lambda a,b,h:(a*c+h*s+(i-1.5)*.34,-9.03+b-i*.045,5.58+h*c-a*s))
    for x,z,angle in [(-2.35,4.84,-.23),(2.34,4.91,.25)]:
        start=start_group()
        box("Paper",0,0,0,1.15,1.15,1.15)
        for dx,dz in [(-.29,.30),(0,.575),(.29,.85)]:
            box("Iron",dx,-.583,dz-.094,.19,.043,.19)
        for dx in [-.28,.28]:
            for dy in [-.28,.28]:
                roundwork("Iron",dx,dy,1.15,.105,.105,.026,8)
        for side in [-1,1]:
            box("Iron",side*.584,0,.43,.035,.23,.23)
        c,s=math.cos(angle),math.sin(angle)
        place_group(start,lambda a,b,h:(x+a*c-b*s,-9.02+a*s+b*c,z+h))
    box(WOOD,0,-8.91,5.50,5.86,.3,.22)
    for xx in [-2.35,2.35]:
        beam("Brass",(xx,-8.28,4.61),(xx,-9.06,4.95),.23)
    chimney(-3.29,-6.15,6.95)
    start={mat:len(vs) for mat,(vs,_) in parts.items()}
    x,y=0,1.05
    n=12
    roundwork("Fieldstone",x,y,0,9.38,9.38,.54,n)
    roundwork(STONE,x,y,.54,9.12,9.12,2.19,n)
    roundwork("Weathering",x,y,.55,9.15,9.15,.56,n)
    roundwork("Plaster_Rose",x,y,2.73,9.12,9.12,3.26,n)
    roundwork(WOOD,x,y,2.7,9.21,9.21,.23,n)
    for i in range(n):
        a=TAU*i/n;b=TAU*(i+1)/n
        def pt(t,r,z): return (r*math.cos(t),y+r*math.sin(t),z)
        beam(WOOD,pt(a,9.13,2.77),pt(a,9.13,6.24),.24)
        color="Canvas_Red" if i%2 else "Canvas_Gold"
        for r1,r2,z1,z2 in [(9.58,4.26,5.85,8.63),(4.26,.53,8.63,12.9)]:
            pts=[pt(a,r1,z1),pt(b,r1,z1),pt(b,r2,z2),pt(a,r2,z2)]
            solid(color,pts,[(0,1,2,3)])
            beam("Canvas_Gold",pts[0],pts[3],.11)
        beam(WOOD,pt(a,9.58,5.85),pt(b,9.58,5.85),.18)
        beam(WOOD,pt(a,9.13,3.24),pt(b,9.13,5.92),.18)
        xx,yy,_=pt((a+b)/2,9.27,0)
        inner=pt((a+b)/2,8.8,5.95)
        beam(WOOD,inner,(xx,yy,5.95),.22)
        lantern(xx,yy,5.91,1.19)
        xx,yy,_=pt(a,9.44,0)
        beam("Iron",(xx,yy,5.24),pt(a,9.48,5.89),.11)
        roundwork("Window_Amber",xx,yy,4.64,.31,.38,.64,8)
        roundwork("Brass",xx,yy,4.57,.19,.33,.13,8)
    roundwork("Brass",0,y,12.83,.58,.23,.66)
    beam("Brass",(0,y,13.42),(0,y,15.15),.13)
    solid("Canvas_Red",[(0,y,15.12),(2.34,y,14.89),(1.62,y,14.47),(0,y,14.27)],[(0,1,2,3)])
    for mat,(vs,_) in parts.items():
        idx=start.get(mat,0)
        vs[idx:]=[(a,y+.89*(b-y),c) for a,b,c in vs[idx:]]
    return door


def smith():
    house(-3.98,.53,6.52,10.65,5.05,"Roof_Clay")
    door=entry(-3.98,-4.795)
    sign(-5.93,-5.38,2.64,"Sign_Smith")
    for dx in [-1,1]:
        beam("Oak",(-5.93-dx*.73,-5.62,2.99),(-5.93+dx*.74,-5.62,4.54),.18)
        beam("Iron",(-5.93+dx*.40,-5.63,4.86),(-5.93+dx*1.12,-5.63,4.22),.34)
    box("Iron",-5.93,-5.68,2.86,1.09,.31,.16)
    box("Iron",-5.93,-5.68,3.02,.64,.27,.30)
    box("Iron",-5.93,-5.68,3.32,1.53,.37,.23)
    x,y=4,2.64
    box("Fieldstone",x,y,0,4.75,4.84,.52)
    for xx in [x-1.62,x+1.62]:
        box("Brick",xx,y,.52,1.23,4.36,2.63)
    box("Brick",x,y+1.23,.52,2.02,1.8,2.64)
    box("Iron",x,y,3.15,4.72,4.57,.43)
    for level,half,top,height,mat in [(3.58,2.26,.91,2.32,"Brick"),(5.9,.91,.72,6.38,"Brick"),(12.28,.98,.98,.43,STONE)]:
        def sq(r,z): return [(x+a*r,y+b*r,z) for a,b in [(-1,-1),(1,-1),(1,1),(-1,1)]]
        prism(mat,sq(half,level),sq(top,level+height))
    box("Iron",x,y,12.71,1.38,1.38,.03)
    for xx in (.12,7.15):
        for yy in (-3.54,-.22):
            h=4.55+(yy+3.54)*.22
            box(WOOD,xx,yy,0,.29,.29,h)
            beam(WOOD,(xx,yy,h-.9),(xx+(.85 if xx<1 else -.85),yy,h),.19)
    for xx in (.12,7.15):
        beam(WOOD,(xx,-3.93,4.48),(xx,.22,5.42),.25)
    pts=[(-.84,-3.94,4.45),(7.54,-3.94,4.45),(7.54,.27,5.4),(-.84,.27,5.4)]
    prism("Roof_Clay",pts,[(a,b,c+.17) for a,b,c in pts])
    roundwork("Oak",3.3,-5.27,0,.87,.78,.91)
    box("Iron",3.3,-5.27,.91,1.5,.84,.25)
    box("Iron",3.3,-5.27,1.16,.88,.56,.56)
    box("Iron",3.3,-5.27,1.72,1.97,.83,.35)
    solid("Iron",[(2.32,-5.68,1.72),(2.32,-4.86,1.72),(2.32,-5.68,2.07),(2.32,-4.86,2.07),(1.24,-5.27,1.95)],[(0,2,4),(2,3,4),(3,1,4),(1,0,4)])
    for i in range(6):
        xx=3.35+(i%3)*.58
        yy=1.43+(i//3)*.52
        roundwork("Forge_Ember",xx,yy,.49+.004*i,.31,.26,.43,7)
        roundwork("Forge_Ember",xx,yy,.91,.27,.015,.59+.17*(i%3),7)
    # Staves stop above the water line.
    xx,yy=6.32,-4.96
    barrel(xx,yy,0,.73)
    roundwork("Water",xx,yy,1.129,.56,.56,.022)
    for q in range(12):
        a=TAU*q/12
        px,py=xx+.56*math.cos(a),yy+.56*math.sin(a)
        box("Oak",px,py,1.12,.135,.135,.14)
    for xx in [5.92,7.24]:
        box(WOOD,xx,-1.04,0,.21,.42,2.36)
    for z in [.31,1.60,2.08]:
        box("Oak",6.59,-1.04,z,1.65,.20,.22)
    for i in range(4):
        xx=6.07+.34*i
        beam("Iron",(xx,-1.22,.42),(xx,-1.22,1.94),.14,.08)
        box("Brass",xx,-1.23,1.91,.32,.13,.12)
        box("Oak",xx,-1.22,2.03,.101,.10,.40)
    for i in range(4):
        for j in range(3):
            roundwork("Iron",.57+i*.38,.08+j*.44,0,.31,.21,.31+.12*((i+j)%3),7)
    for j in range(3):
        for i in range(4-j):
            box("Iron",.49+i*.30+j*.15,-2.88,j*.21,.28,1.88,.22)
    return door


def material(name):
    m=bpy.data.materials.new(name)
    m.use_nodes=True
    nodes=m.node_tree.nodes
    link=m.node_tree.links.new
    bs=next(n for n in nodes if n.type=="BSDF_PRINCIPLED")
    for kind,socket in [('BaseColor','Base Color'),('Roughness','Roughness'),('Normal','Normal')]:
        texture={'Carved_Limestone':STONE,'Forge_Ember':'Spice_Red'}.get(name,name)
        path=CITY/'Textures'/f'{texture}_{kind}.png'
        if not path.exists():
            assert kind!='BaseColor', path
            continue
        tex=nodes.new('ShaderNodeTexImage')
        tex.image=bpy.data.images.load(str(path),check_existing=True)
        if kind!='BaseColor': tex.image.colorspace_settings.name='Non-Color'
        output=tex.outputs['Color']
        if kind=='Normal':
            normal=nodes.new('ShaderNodeNormalMap')
            normal.inputs['Strength'].default_value=.63
            link(output,normal.inputs['Color'])
            output=normal.outputs['Normal']
        link(output,bs.inputs[socket])
    if name=='Forge_Ember':
        bs.inputs['Emission Color'].default_value=(1,.145,.012,1)
        bs.inputs['Emission Strength'].default_value=1.25
    return m


def mesh(name,vs,fs):
    data=bpy.data.meshes.new(name)
    data.from_pydata(vs,[],fs)
    data.update()
    obj=bpy.data.objects.new(name,data)
    collection.objects.link(obj)
    data.materials.append(material(name))
    uv=data.uv_layers.new()
    for face in data.polygons:
        n=face.normal
        u=Vector((0,0,1)).cross(n)
        if u.length<.01: u=Vector((1,0,0))
        u.normalize()
        v=n.cross(u)
        for i,li in enumerate(face.loop_indices):
            p=data.vertices[data.loops[li].vertex_index].co
            tex=(p.dot(u)/2.5,p.dot(v)/2.5)
            if name.startswith("Sign_"): tex=[(0,0),(1,0),(1,1),(0,1)][i]
            uv.data[li].uv=tex


def shots(name,lo,hi):
    scene=bpy.context.scene
    scene.render.engine='BLENDER_EEVEE'
    scene.eevee.taa_render_samples=8
    scene.render.resolution_x=scene.render.resolution_y=640
    scene.render.resolution_percentage=100
    scene.world=bpy.data.worlds.new('Daylight')
    scene.world.color=(.57,.57,.57)
    bpy.ops.object.light_add(type='SUN')
    sun=bpy.context.object
    sun.rotation_euler=(.54,-.55,-.27)
    sun.data.energy=3.4
    sun.data.angle=.22
    bpy.ops.object.light_add(type='AREA',location=(3,-16,15))
    fill=bpy.context.object
    fill.rotation_euler=(-fill.location).to_track_quat('-Z','Y').to_euler()
    fill.data.energy=1600
    fill.data.shape='DISK'
    fill.data.size=14
    bpy.ops.mesh.primitive_plane_add(size=300,location=(0,0,-.035))
    ground=bpy.data.materials.new('Studio floor')
    ground.diffuse_color=(.165,.141,.116,1)
    bpy.context.object.data.materials.append(ground)
    bpy.ops.object.camera_add()
    camera=bpy.context.object
    camera.data.type='ORTHO'
    scene.camera=camera
    folder=QA/name
    folder.mkdir(parents=True,exist_ok=True)
    def render(stem,direction,center,scale):
        camera.location=center+Vector(direction).normalized()*62
        camera.rotation_euler=(-Vector(direction)).to_track_quat('-Z','Y').to_euler()
        camera.data.ortho_scale=scale
        scene.render.filepath=str(folder/(stem+'.png'))
        bpy.ops.render.render(write_still=True)
    center=(lo+hi)/2
    size=max(hi.x-lo.x,hi.y-lo.y,hi.z-lo.z)
    for stem,vec,factor in [('front_left',(-.72,-1,1.232),1.62),('front_right',(.72,-1,1.232),1.62),('top',(0,0,1),1.13),('front',(0,-1,0),1.18)]:
        render(stem,vec,center,size*factor)
    bpy.ops.import_scene.fbx(filepath=str(CITY/'Models/Fantasy_House.fbx'))
    imported=list(bpy.context.selected_objects)
    offset=hi.x+5.75
    for obj in imported:
        if not obj.parent: obj.location.x+=offset
    for m in set(slot.material for o in imported for slot in o.material_slots if slot.material):
        base=m.name.split('.')[0]
        if (CITY/'Textures'/f'{base}_BaseColor.png').exists():
            linked=bpy.data.materials.get(base)
            if not linked or linked==m or not any(n.type=='NORMAL_MAP' for n in linked.node_tree.nodes):
                linked=material(base)
            if linked!=m: m.user_remap(linked)
    render('house_comparison',(.35,-1,.85),center+Vector((offset*.4,0,-.8)),size*2.05)


builders={'Tavern':tavern,'Bank':bank,'Casino':casino,'Blacksmith':smith}
for name in (sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else builders):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    collection=bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(collection)
    parts=defaultdict(lambda:([],[]))
    entrance=builders[name]()
    for mat,(vs,fs) in parts.items(): mesh(mat,vs,fs)
    marker=bpy.data.objects.new(name+'_Entrance',None)
    collection.objects.link(marker)
    marker.location=entrance
    coords=[v for vs,_ in parts.values() for v in vs]
    lo,hi=[Vector([f(v[i] for v in coords) for i in range(3)]) for f in (min,max)]
    tris=sum(len(face)-2 for _,fs in parts.values() for face in fs)
    print('MEASURE',name,tuple(lo),tuple(hi),entrance,tris,flush=True)
    OUT.mkdir(parents=True,exist_ok=True)
    bpy.context.preferences.filepaths.save_version=0
    for im in bpy.data.images:
        if im.filepath:
            import os
            im.filepath='//'+os.path.relpath(im.filepath,OUT)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/(name+'.blend')),relative_remap=False)
    shots(name,lo,hi)
