"""Rebuild the four civic landmarks and their five orthographic Eevee views."""
import argparse
import json
import math
import sys
from collections import defaultdict
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[4]
TEXTURES = ROOT / "Assets/Models/Kingdom/CityV2/Textures"
MODELS = ROOT / "Art/RoleFacilities/TownModels"
SHOTS = ROOT / "Artifacts/TownModels"
HOUSE = ROOT / "Assets/Models/Kingdom/CityV2/Models/Fantasy_House.fbx"
TAU = math.tau
pi, sin, cos = math.pi, math.sin, math.cos
STONE, CUT, BASE, WOOD, METAL = "Limestone", "Carved_Limestone", "Fieldstone", "DarkTimber", "Brass"
SPEC = {
    "Observatory": (20.5, 20.8, "34405e"),
    "Library": (23, 21.1, "5f8a7a"),
    "Museum": (26.2, 21.4, "a8875a"),
    "ArcaneAcademy_Lv5": (27.3, 17.4, "5b4a8a"),
}
parts = defaultdict(list)
zone = ""
name = ""
entrance = None


def lin(c):
    c = int(c, 16) / 255
    return c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4


def material(key):
    if key in bpy.data.materials:
        return bpy.data.materials[key]
    mat = bpy.data.materials.new(key)
    mat.use_nodes = True
    nodes, link = mat.node_tree.nodes, mat.node_tree.links.new
    bs = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    tinted = key == "Roof_" + name
    src = "Roof_Clay" if tinted else key
    for channel, socket in (("BaseColor", "Base Color"), ("Normal", "Normal"), ("Roughness", "Roughness")):
        img = bpy.data.images.load(str(TEXTURES / f"{src}_{channel}.png"), check_existing=True)
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = img
        out = tex.outputs["Color"]
        if channel != "BaseColor":
            img.colorspace_settings.name = "Non-Color"
        if channel == "Normal":
            normal = nodes.new("ShaderNodeNormalMap")
            normal.inputs["Strength"].default_value = .65
            link(out, normal.inputs["Color"])
            out = normal.outputs["Normal"]
        if tinted and channel == "BaseColor":
            rgb = SPEC[name][2]
            tint = tuple(lin(rgb[i:i+2]) for i in (0, 2, 4)) + (1,)
            bw = nodes.new("ShaderNodeRGBToBW")
            mix = nodes.new("ShaderNodeMixRGB")
            mix.blend_type = "MULTIPLY"
            mix.inputs[0].default_value = 1
            mix.inputs[2].default_value = tint
            mat.diffuse_color = tint
            link(out, bw.inputs[0])
            link(bw.outputs[0], mix.inputs[1])
            out = mix.outputs[0]
        if key == "Weathering" and channel == "BaseColor":
            link(tex.outputs["Alpha"], bs.inputs["Alpha"])
        link(out, bs.inputs[socket])
    if key in (METAL, "Copper", "Iron"):
        bs.inputs["Metallic"].default_value = .48
    return mat


def group(label):
    global zone
    zone = label


def solid(mat, verts, faces):
    parts[zone].append((mat, [tuple(v) for v in verts], faces))


def loft(mat, rings, caps=True):
    n = len(rings[0])
    end = n * (len(rings)-1)
    faces = [tuple(reversed(range(n))), tuple(range(end,end+n))] if caps else []
    faces += [(k+i,k+(i+1)%n,k+n+(i+1)%n,k+n+i)
              for k in range(0,end,n) for i in range(n)]
    solid(mat, [v for row in rings for v in row], faces)


def rect(x,y,z,w,d):
    return [(x+a*w/2,y+b*d/2,z) for a,b in ((-1,-1),(1,-1),(1,1),(-1,1))]


def box(mat,x,y,z,w,d,h):
    loft(mat,[rect(x,y,z,w,d),rect(x,y,z+h,w,d)])


def taperbox(mat,x,y,z,w,d,h,wt,dt):
    loft(mat,[rect(x,y,z,w,d),rect(x,y,z+h,wt,dt)])


def ring(x,y,z,r,n,angle=0):
    return [(x+r*cos(angle+i*TAU/n),y+r*sin(angle+i*TAU/n),z) for i in range(n)]


def lathe(mat,x,y,profile,n=24,angle=0):
    loft(mat,[ring(x,y,z,r,n,angle) for z,r in profile])


def stick(mat,a,b,r,r2=None,n=8,phase=0):
    a,b = Vector(a),Vector(b)
    axis = (b-a).normalized()
    ref = Vector((0,0,1)) if abs(axis.z)<.95 else Vector((1,0,0))
    u = axis.cross(ref).normalized()
    v = axis.cross(u)
    loft(mat,[[pos + rad*(cos(phase+i*TAU/n)*u + sin(phase+i*TAU/n)*v)
               for i in range(n)] for pos,rad in ((a,r),(b,r if r2 is None else r2))])


def timber(a,b,w=.17,mat=WOOD):
    stick(mat,a,b,w*.707,n=4,phase=pi/4)


def facept(x,y,z,angle,u=0,out=0,v=0):
    return (x+u*cos(angle)+out*sin(angle), y+u*sin(angle)-out*cos(angle), z+v)


def plaque(mat,at,an,outline,back,front):
    loft(mat,[[facept(*at,an,u,k,v) for u,v in outline] for k in (back,front)])


def panel(mat,at,an,w,h,back,front):
    plaque(mat,at,an,[(-w/2,0),(w/2,0),(w/2,h),(-w/2,h)],back,front)


def arch(w,h):
    r=w/2
    return [(-r,0),(r,0)] + [(r*cos(pi*i/12),h-r+r*sin(pi*i/12)) for i in range(13)]


def fenestration(x,y,z,an,w=1.05,h=1.72,glass="Window_Amber",stone=False,shutter=True):
    at=(x,y,z)
    # Round-headed masonry hood with a projecting sill and arched coloured leadlight.
    plaque(CUT if stone else WOOD,at,an,arch(w+.37,h+.18),-.10,.105)
    plaque("Iron",at,an,arch(w+.10,h+.045),.09,.137)
    plaque(glass,at,an,arch(w,h),.12,.155)
    pt=lambda u,o,v:facept(*at,an,u,o,v)
    for u in (-w*.25,w*.25):
        timber(pt(u,.169,.03),pt(u,.169,h-w*.085),.047,"Iron")
    timber(pt(-w*.5,.173,h*.58),pt(w*.5,.173,h*.58),.063,WOOD)
    panel(CUT,(x,y,z-.14),an,w+.49,.16,-.13,.31)
    for side in (-1,1):
        if shutter:
            sat=pt(side*(w*.5+.31),0,.06)
            panel("Oak",sat,an,.32,h-.48,-.08,.065)
            for q in (.19,h-.75):
                panel("Iron",facept(*sat,an,0,0,q),an,.34,.07,.061,.081)


def doorway(x,y,floor,an=0,w=1.7):
    at=(x,y,floor)
    plaque(CUT,at,an,arch(w+.66,2.68),-.18,.14)
    plaque(WOOD,at,an,arch(w+.16,2.38),.12,.23)
    plaque("Door_Oak",at,an,arch(w,2.29),.20,.255)
    for side in (-1,1):
        for level in (.44,1.42):
            panel("Iron",facept(*at,an,side*w*.31,.25,level),an,w*.33,.077,-.009,.03)
    panel(METAL,facept(*at,an,.18,.26,.97),an,.092,.18,-.012,.055)


def steps(x,y,w,count,rise=.16,run=.42):
    global entrance
    for i in range(count):
        box(CUT,x,y-(i+.5)*run,-.0,w+.14*i,run+.012,(count-i)*rise)
    entrance=(x,y-count*run-.006,0)


def sign(x,y,z,icon,scale=1.0):
    at=x,y,z
    panel(WOOD,at,0,2.08*scale,1.86*scale,-.10,.16)
    panel(METAL,(x,y,z+.055*scale),0,1.98*scale,1.75*scale,.14,.185)
    panel(icon,(x,y,z+.12*scale),0,1.83*scale,1.61*scale,.17,.204)


def rectangular_shell(x,y,w,d,h,stone=STONE):
    box(BASE,x,y,0,w+.18,d+.18,.48)
    box(stone,x,y,.465,w,d,h-.465)
    box("Weathering",x,y,.49,w+.02,d+.02,.52)
    for side in (-1,1):
        for end in (-1,1):
            for i in range(int((h-.55)/.55)):
                wq,dq=(.7,.48) if i%2 else (.47,.68)
                box(CUT,x+side*(w/2-wq/2+.065),y+end*(d/2-dq/2+.065),
                    .52+i*.55,wq,dq,.50)
    box(CUT,x,y,h-.14,w+.24,d+.24,.22)


def hip(x,y,z,w,d,rise,wt,dt):
    roof="Roof_"+name
    box(WOOD,x,y,z-.19,w-.06,d-.06,.22)
    taperbox(roof,x,y,z,w,d,rise,wt,dt)
    box("Copper" if name=="Library" else CUT,x,y,z+rise-.024,wt+.08,dt+.08,.14)
    for (a,b) in zip(rect(x,y,z+.023,w,d),rect(x,y,z+rise+.035,wt,dt)):
        stick("Copper" if name=="Library" else CUT,a,b,.09,n=8)


def radial(profile,x,y,r,z,an):
    return facept(x,y,z,an,0,r)


def roof_vent(x,y,z,h):
    box("Brick",x,y,z,.65,.74,h)
    box(CUT,x,y,z+h-.09,.83,.89,.18)
    box("Iron",x,y,z+h+.07,.51,.55,.09)

def crescent(x,y,sections,n=18):
    # A single stepped annular wall with a horseshoe plan. Profile runs around its cross-section.
    rows=[[(x+rx*sin(-pi/2+i*pi/n),y-ry*cos(-pi/2+i*pi/n),z)
           for rx,ry,z in sections] for i in range(n+1)]
    return rows


def observatory():
    x,y=0,3.3
    r=5.25
    group("Meridian tower")
    lathe(BASE,x,y,[(0,5.68),(.46,5.68),(.72,5.43)],32,pi/32)
    lathe(STONE,x,y,[(.694,5.41),(3.15,r),(14.18,r),(14.64,5.48),(17.4,5.48)],32,pi/32)
    lathe("Weathering",x,y,[(.74,5.422),(1.28,5.37)],32,pi/32)
    for z,rad in ((5.5,r),(9.15,r),(13.55,r),(14.7,5.48),(17.25,5.48)):
        lathe(CUT,x,y,[(z,rad-.04),(z+.07,rad+.13),(z+.22,rad+.14),(z+.29,rad-.02)],32,pi/32)
    for i in range(8):
        an=i*TAU/8
        for z,h in ((6.3,1.69),(10.34,2.25),(15.02,1.63)):
            px,py,_=facept(x,y,0,an,0,(5.48 if z>15 else r)*cos(pi/32))
            fenestration(px,py,z,an,1.16,h,"Window_Blue",True,False)
        a=an+pi/8
        for z,w,top in ((1.1,.66,5.47),(5.83,.49,9.12),(9.47,.36,13.52)):
            at=facept(x,y,z,a,0,r-.05)
            panel(CUT,at,a,w,top-z,-.13,.26)
    group("Crescent chart gallery")
    rx,ry=9.68,11.34
    loft(BASE,crescent(x,y,[(4.65,4.65,0),(rx+.10,ry+.10,0),(rx+.10,ry+.10,.47),(4.65,4.65,.47)]))
    loft(STONE,crescent(x,y,[(4.72,4.72,.455),(rx,ry,.455),(rx,ry,3.58),(4.72,4.72,3.58)]))
    loft("Weathering",crescent(x,y,[(rx-.01,ry-.01,.52),(rx+.013,ry+.013,.52),(rx+.013,ry+.013,1.04),(rx-.01,ry-.01,1.04)]))
    loft(WOOD,crescent(x,y,[(4.77,4.77,3.48),(rx+.29,ry+.28,3.48),(rx+.29,ry+.28,3.71),(4.77,4.77,3.71)]))
    loft("Roof_"+name,crescent(x,y,[(4.67,4.67,3.685),(rx+.30,ry+.29,3.685),(5.03,5.03,5.39),(4.67,4.67,5.39)]))
    for i in range(18):
        a=-pi/2+(i+.5)*pi/18
        px=x+rx*sin(a)*cos(pi/36)
        py=y-ry*cos(a)*cos(pi/36)
        an=math.atan2(ry*sin(a),rx*cos(a))
        if abs(a)>.24:
            fenestration(px,py,1.12,an,.79,1.45,shutter=False)
    front=y-ry+.025
    doorway(x,front,.45)
    steps(x,front,2.85,4)
    sign(x+2.3,front+.19,1.48,"Sign_Star",.82)
    group("Patinated meridian shutters")
    base=17.48
    lathe("Iron",x,y,[(base-.15,5.49),(base-.02,5.8),(base+.38,5.8),(base+.41,5.56)],48)
    lathe(METAL,x,y,[(base+.15,5.81),(base+.28,5.81)],48)
    base+=.39
    radius=5.64
    def skin(side,phi,theta,off=0):
        return (x+side*(radius+off)*sin(phi),y-(radius+off)*cos(phi)*cos(theta),
                base+(radius+off)*cos(phi)*sin(theta))
    for side in (-1,1):
        rows=[[skin(side,.215+(1.555-.215)*j/14,pi*i/24) for i in range(25)] for j in range(15)]
        faces=[(j*25+i,j*25+i+1,(j+1)*25+i+1,(j+1)*25+i) for i in range(24) for j in range(14)]
        solid("Copper",[v for row in rows for v in row],faces if side==1 else [f[::-1] for f in faces])
        for phi in (.215,.51,.81,1.12,1.43):
            for i in range(16):
                stick(METAL if phi==.215 else "Copper",skin(side,phi,pi*i/16),skin(side,phi,pi*(i+1)/16),
                      .094 if phi==.215 else .048)
    group("Equatorial telescope")
    axis=Vector((0,-.835,.55)).normalized()
    start=Vector((x,y,base+1.45))
    pos=lambda u:start+u*axis
    stick("Iron",pos(-2.5),pos(-.3),.43,.67,20)
    stick("Copper",pos(-.41),pos(4.26),.60,.83,24)
    stick(METAL,pos(4.23),pos(7.94),.84,1.09,24)
    for u,rad in ((1,.71),(3.7,.87),(4.44,.91),(6.8,1.1),(7.88,1.2)):
        stick(METAL if u<4 else "Iron",pos(u-.09),pos(u+.13),rad,n=24)
    stick(METAL,pos(7.99),pos(8.22),1.19,1.22,28)
    stick("Window_Blue",pos(8.20),pos(8.245),1.02,.99,28)
    lathe("Iron",x,y,[(base-.1,1.7),(base+.2,1.48),(base+1.49,.61)],20)


def library():
    x,y=0,.9
    w,d,h=19.6,16.8,8.32
    front=y-d/2
    group("Ashlar reading rooms")
    rectangular_shell(x,y,w,d,h)
    for z in (2.99,5.88):
        box(CUT,x,y,z,w+.15,d+.15,.14)
    for side in (-1,1):
        for i in (-1,0,1):
            yy=y+4.68*i
            for z,hh in ((.91,1.76),(3.63,3.96)):
                fenestration(side*w/2,yy,z,side*pi/2,1.3,hh,stone=True)
        for xx in (5.62,8.07):
            for z,hh in ((.91,1.72),(3.54,4.08)):
                fenestration(side*xx,front,z,0,1.34,hh,"Window_Amber",True,False)
        for xx in (2.4,6.95):
            fenestration(side*xx,y+d/2,3.56,pi,1.47,4.04,stone=True)
    group("Hipped roof and reading lantern")
    hip(x,y,h+.06,w+1.05,d+1.01,5.32,6.1,2.54)
    tz=h+4.95
    lathe(CUT,x,y,[(tz-.56,2.28),(tz+.24,2.19),(tz+.46,2.42)],8,pi/8)
    lathe("Plaster",x,y,[(tz+.43,2.20),(tz+2.77,2.20)],8,pi/8)
    for i in range(8):
        an=i*pi/4
        at=facept(x,y,tz+.69,an,0,2.20*cos(pi/8))
        fenestration(*at,an,.89,1.66,"Window_Amber",False,False)
        p=ring(x,y,tz+.39,2.20,8,pi/8)[i]
        timber(p,(*p[:2],tz+2.84),.23)
    lathe(WOOD,x,y,[(tz+2.69,2.34),(tz+2.88,2.48)],8,pi/8)
    lathe("Roof_"+name,x,y,[(tz+2.86,2.56),(tz+3.19,2.22),(tz+4.42,.81),(tz+4.89,.13)],8,pi/8)
    lathe(METAL,x,y,[(tz+4.80,.19),(tz+5.05,.23),(tz+5.61,.032)],12)
    roof_vent(-6.9,y+2.7,h+1.22,2.67)
    group("Crow-stepped book frontispiece")
    # A projecting frontispiece, its stepped stone parapet standing proud of the hip.
    fy=front-1.02
    box(STONE,0,front-.42,.08,7.04,1.21,h-.06)
    levels=[(3.57,8.87),(2.99,9.53),(2.38,10.18),(1.77,10.84),(1.16,11.51),(.55,12.17)]
    outline=[(-3.57,7.94),(3.57,7.94)]
    for i,(width,z) in enumerate(levels):
        outline.extend([(width,z),(levels[i+1][0] if i+1<len(levels) else -width,z)])
    for i in range(len(levels)-2,-1,-1):
        outline.extend([(-levels[i+1][0],levels[i][1]),(-levels[i][0],levels[i][1])])
    plaque(STONE,(0,fy,0),0,outline,-1.95,.045)
    for i,(width,z) in enumerate(levels):
        span=width-levels[i+1][0] if i+1<len(levels) else width
        for s in (-1,1):
            box(CUT,s*(width-span/2),fy+.69,z-.045,span+.047,1.67,.15)
    for side in (-1,1):
        box(CUT,side*3.20,fy+.14,.26,.54,.59,7.56)
        fenestration(side*2.20,fy,.89,0,.70,2.10,stone=True,shutter=False)
    doorway(0,fy-.03,.49,w=2.09)
    steps(0,fy-.02,3.83,4,.13,.45)
    # Gold-edged folio with separate cupped leaves and raised lines, read from above and ahead.
    at=(0,fy-.07,6.15)
    for side in (-1,1):
        p=[(0,.08),(.67,.32),(1.58,.22),(2.48,.34),(2.48,2.23),(1.53,2.10),(.71,2.25),(0,1.98)]
        p=[(side*u,v) for u,v in p]
        plaque(METAL,at,0,p,-.13,.295)
        plaque("Parchment",at,0,[(u*.93,.14+v*.89) for u,v in p],.28,.35)
        for j in range(3):
            for a,b in [((side*.38,1.49-j*.31),(side*.89,1.61-j*.31)),((side*.89,1.61-j*.31),(side*(1.98-j*.12),1.52-j*.31))]:
                stick("Oak",facept(*at,0,a[0],.359,a[1]),facept(*at,0,b[0],.359,b[1]),.04,n=6)
    sign(0,fy-.12,3.33,"Sign_Book",1.1)

def classical_column(x,y,z,h,r=.33):
    profile=[(0,r*1.51),(.12,r*1.51),(.15,r*1.24),(.24,r*1.33),(.34,r*1.03),
             (h*.28,r),(h-.60,r*.8),(h-.48,r*.84),(h-.39,r*1.13),(h-.30,r*1.11),
             (h-.16,r*1.47),(h,r*1.47)]
    lathe(CUT,x,y,[(z+k,rr) for k,rr in profile],16,pi/16)


def sculpture(x,y):
    group("Nike of the painters court")
    lathe(BASE,x,y,[(0,1.51),(.17,1.51),(.22,1.28),(.38,1.28)],8,pi/8)
    lathe(CUT,x,y,[(.36,1.22),(.53,1.18),(.61,1.01),(1.68,.91),(1.81,1.08),(1.97,1.10)],8,pi/8)
    # Cast drapery spirals around the weight-bearing leg; the other knee lifts the hem.
    rows=[]
    for z,rx,ry,shift in [(1.94,.58,.42,0),(2.14,.66,.49,.02),(2.63,.52,.38,.04),
                             (3.15,.39,.31,.09),(3.52,.29,.23,.07),(3.86,.46,.28,0),
                             (4.16,.45,.26,-.04),(4.31,.19,.16,-.04)]:
        row=[]
        for i in range(20):
            a=TAU*i/20+.09*(z-2)
            fold=1 if i%2 else .85
            row.append((x+shift+rx*fold*cos(a),y+ry*fold*sin(a),z))
        rows.append(row)
    loft("Copper",rows)
    lathe("Copper",x-.045,y-.02,[(4.24,.15),(4.40,.15),(4.50,.24),(4.78,.28),(4.93,.17)],14)
    lathe("Copper",x-.05,y+.045,[(4.67,.277),(4.84,.27),(4.98,.16),(5.07,.09)],14)
    stick("Copper",(x-.04,y-.19,4.69),(x-.04,y-.32,4.59),.084,.052)
    for s in (-1,1):
        shoulder=Vector((x+s*.36,y,4.09))
        elbow=Vector((x+s*.62,y-.13,3.76 if s<0 else 4.12))
        hand=Vector((x+s*.82,y-.29,3.93 if s<0 else 4.49))
        stick("Copper",shoulder,elbow,.17,.126)
        stick("Copper",elbow,hand,.133,.085)
        wing=[(.16,3.90),(.46,4.45),(.96,4.96),(1.57,5.23),(2.09,5.69),
              (2.47,6.02),(2.27,5.25),(1.93,4.73),(1.42,4.23),(.91,3.97),(.48,3.79)]
        plaque("Copper",(x,y+.08,0),0,[(s*u,v) for u,v in wing],-.36,.065)
        for j in range(6):
            u=.57+j*.243
            v=4.00+j*.219
            feather=[(u-.18,v+.11),(u+.12,v+.55),(u+.52,v+.85),
                     (u+.36,v+.36),(u+.06,v+.07)]
            plaque("Copper",(x,y+.012-.015*j,0),0,[(s*k,l) for k,l in feather],-.095,.047)
        stick(METAL,(x+s*.23,y-.028,4.10),(x+s*1.55,y-.06,5.15),.049,.028)


def museum():
    wx=9.82
    wy=-.37
    w,d,h=4.76,16.39,4.19
    for side in (-1,1):
        x=side*wx
        group(("West" if side<0 else "East")+" cabinet of paintings")
        rectangular_shell(x,wy,w,d,h)
        hip(x,wy,h+.05,w+.63,d+.59,1.48,.72,d-3.10)
        fy=wy-d/2
        for direction in (-1,1):
            for i in range(4):
                fenestration(x+direction*w/2,wy-5.9+3.72*i,1.12,direction*pi/2,
                             1.06,2.08,"Window_Amber",True,False)
        doorway(x,fy,.45,0,1.56)
        for dx in (-1.72,1.72):
            classical_column(x+dx,fy-.72,.40,3.37)
        box(CUT,x,fy-.46,3.73,4.64,1.59,.35)
        taperbox("Roof_"+name,x,fy-.42,4.066,4.81,1.78,.62,3.12,.20)
        steps(x,fy,4.04,3,.14,.52)
        if side==1:
            sign(x,fy-.12,2.94,"Sign_Museum",.70)
        else:
            panel("Arcane_Trim",(x,fy,2.99),0,2.1,.39,-.03,.12)
    group("North loggia")
    by=6.68
    rectangular_shell(0,by,15.32,5.26,4.58)
    hip(0,by,4.61,15.98,5.91,1.48,12.18,1.21)
    fy=by-2.63
    doorway(0,fy,.40,0,1.89)
    for xx in (-5.26,-3.15,3.15,5.26):
        fenestration(xx,fy,1.12,0,1.10,2.38,stone=True,shutter=False)
    box(BASE,0,fy-.99,0,15.12,2.04,.32)
    box(CUT,0,fy-1.12,.29,15.26,2.27,.15)
    for i in range(8):
        classical_column(-6.79+i*1.94,fy-1.66,.42,4.03,.32)
    box(CUT,0,fy-1.04,4.42,15.59,2.76,.36)
    box("Terracotta",0,fy-1.10,4.77,15.47,2.74,.17)
    box(CUT,0,fy-1.12,4.92,15.74,2.91,.22)
    hip(0,fy-.95,5.13,15.82,3.18,.86,12.27,.23)
    group("Rotunda skylight")
    z=5.17
    lathe(STONE,0,by,[(z,3.03),(z+1.28,3.03),(z+1.44,3.26),(z+2.16,3.19)],24,pi/24)
    for i in range(12):
        an=i*pi/6
        at=facept(0,by,z+1.49,an,0,3.22*cos(pi/24))
        panel("Window_Blue",at,an,.83,.48,-.15,.11)
    lathe(CUT,0,by,[(z+2.07,3.22),(z+2.18,3.52),(z+2.38,3.5)],32)
    base=z+2.35
    lathe("Roof_"+name,0,by,[(base+1.97*sin(a*pi/2/9),3.53*cos(a*pi/2/9)) for a in range(9)]+[(base+1.97,.105)],32)
    for i in range(12):
        an=i*TAU/12
        for j in range(8):
            def rib(k):
                a=k*pi/16
                return (3.53*cos(a)*cos(an),by+3.53*cos(a)*sin(an),base+1.97*sin(a))
            stick(METAL,rib(j),rib(j+1),.052)
    lathe(METAL,0,by,[(base+1.91,.22),(base+2.15,.20),(base+2.53,.045)],12)
    sculpture(0,-5.25)

def skywalk(a,b,z):
    start,end=Vector(a),Vector(b)
    axis=(end-start).normalized()
    tangent=Vector((-axis.y,axis.x))
    span=(end-start).length
    def p(t,w,h):
        xy=start+t*axis+w*tangent
        return (*xy,h)
    def section(t,outline):
        return [p(t,u,v) for u,v in outline]
    for s in (-1,1):
        u=s*.91
        for i in range(10):
            t1,t2=i*span/10,(i+1)*span/10
            def curve(t):
                return z-.26-1.17*(2*t/span-1)**2
            timber(p(t1,u,curve(t1)),p(t2,u,curve(t2)),.20)
        for i in range(5):
            t=(i+.5)*span/5
            timber(p(t,u,curve(t)-.03),p(t,u,z+.03),.14)
    loft(WOOD,[section(t,[(-1.04,z-.16),(1.04,z-.16),(1.04,z+.16),(-1.04,z+.16)]) for t in (0,span)])
    loft("Plaster",[section(t,[(-.90,z+.14),(.90,z+.14),(.90,z+1.03),(-.90,z+1.03)]) for t in (.01,span-.01)])
    for i in range(7):
        t=i*span/6
        for s in (-1,1):
            timber(p(t,s*.9,z+.10),p(t,s*.9,z+2.09),.167)
            if i<6:
                timber(p(t,s*.918,z+.21),p(t+span/6,s*.918,z+.96),.121)
    loft(WOOD,[section(t,[(-1.16,z+1.91),(1.16,z+1.91),(1.16,z+2.10),(-1.16,z+2.10)]) for t in (0,span)])
    loft("Roof_"+name,[section(t,[(-1.23,z+2.06),(1.23,z+2.06),(0,z+3.03)]) for t in (0,span)])
    stick(METAL,p(0,0,z+3.02),p(span,0,z+3.02),.078)


def crystal(x,y,z,h,r,tilt):
    mid=ring(x+tilt*.45,y,z+.44*h,r,6,pi/6)
    crown=ring(x+tilt*.64,y,z+.72*h,r*.84,6,pi/6)
    foot=[(x,y,z)]+mid+crown+[(x+tilt,y,z+h)]
    for i in range(6):
        j=(i+1)%6
        faces=[(0,1+j,1+i),(1+i,1+j,7+j,7+i),(7+i,7+j,13)]
        for face in faces:
            # Alternating mineral faces keep the crystal readable without emission.
            solid("Window_Blue" if i==2 else "Glass_Purple",[foot[k] for k in face],[tuple(range(len(face)))])


def academy():
    towers=[(-9.54,2.43,3.28,11.25,3.93),(-1.67,-3.49,3.12,8.98,3.42),(8.95,3.63,3.53,15.04,4.49)]
    for i,(x,y,r,h,rise) in enumerate(towers):
        group(("Alchemist's stair","Admissions tower","Astral spire")[i])
        n=10
        apothem=r*cos(pi/n)
        angle=0  # decagon with a flat southern wall
        lathe(BASE,x,y,[(0,r+.20),(.48,r+.20),(.75,r+.035)],n,angle)
        lathe(STONE,x,y,[(.73,r+.02),(1.79,r),(h-3.14,r)],n,angle)
        lathe("Weathering",x,y,[(.78,r+.041),(1.29,r+.03)],n,angle)
        for z in range(3,int(h)-3,3):
            lathe(CUT,x,y,[(z-.10,r+.02),(z,r+.13),(z+.16,r+.12),(z+.20,r-.016)],n)
        for k in range(0,n,2):
            an=k*TAU/n
            pt=facept(x,y,0,an,0,apothem)
            for z in range(1,int(h)-4,3):
                if i==1 and k==0 and z==1:
                    continue
                fenestration(*pt[:2],z+.19,an,.77,1.52,"Window_Blue",True,False)
        lathe(WOOD,x,y,[(h-3.21,r-.02),(h-3.03,r+.27),(h-2.85,r+.31)],n)
        upper=r+.23
        lathe("Plaster",x,y,[(h-2.87,upper),(h-.30,upper)],n)
        for j in range(n):
            an=j*TAU/n
            u=upper*sin(pi/n)
            wall=upper*cos(pi/n)
            pt=facept(x,y,h-2.91,an,0,wall)
            timber(facept(*pt,an,-u,0,0),facept(*pt,an,-u,0,2.67),.20)
            timber(facept(*pt,an,-u+.03,.034,.18),facept(*pt,an,-u*.44,.034,1.02),.143)
            timber(facept(*pt,an,u-.03,.034,.18),facept(*pt,an,u*.44,.034,1.02),.143)
            fenestration(*facept(*pt,an,0,0,.63),an,.72,1.49,"Window_Amber",False,False)
        lathe(WOOD,x,y,[(h-.37,upper+.05),(h-.25,r+.47),(h-.05,r+.51)],n)
        profile=[(h-.08,r+.59),(h+.23,r+.44),(h+.69,r+.00),(h+rise*.70,r*.48),(h+rise,.27)]
        lathe("Roof_"+name,x,y,profile,n)
        for j in range(n):
            a=j*TAU/n
            for (z,rr),(zz,ss) in zip(profile,profile[1:]):
                stick("Copper",(x+rr*cos(a),y+rr*sin(a),z),(x+ss*cos(a),y+ss*sin(a),zz),.055)
        lathe(METAL,x,y,[(h+rise-.02,.29),(h+rise+.24,.32),(h+rise+.39,.17),(h+rise+.97,.035)],12)
        if i==1:
            fy=y-apothem
            doorway(x,fy,.51)
            steps(x,fy,3.14,4,.135,.43)
            sign(x,fy-.03,3.04,"Sign_Mage",1.0)
        if i==2:
            for j in range(4):
                a=j*pi/2
                stick(METAL,(x+.12*cos(a),y+.12*sin(a),h+rise+.03),
                      (x+.79*cos(a),y+.79*sin(a),h+rise+.76),.10,.05)
            group("Orbiting crystals")
            crystal(x,y,h+rise+1.24,3.95,1.14,.30)
            for j in range(5):
                a=TAU*j/5
                crystal(x+2.18*cos(a),y+2.18*sin(a),h+rise+1.50+.42*sin(a),1.32,.34,.28*cos(a))
    group("Stargazers' suspended cloisters")
    for i,z in ((0,4.54),(2,5.65)):
        start=Vector(towers[1][:2])
        end=Vector(towers[i][:2])
        axis=(end-start).normalized()
        skywalk(start+axis*(towers[1][2]-.38),end-axis*(towers[i][2]-.35),z)


def finish(collection):
    meshes=[]
    for label,items in parts.items():
        vs,fs,mats,idx=[],[],[],[]
        for mat,verts,faces in items:
            if mat not in mats:
                mats.append(mat)
            offset=len(vs)
            vs.extend(verts)
            fs.extend([tuple(offset+i for i in face) for face in faces])
            idx.extend([mats.index(mat)]*len(faces))
        me=bpy.data.meshes.new(label)
        me.from_pydata(vs,[],fs)
        for mat in mats:
            me.materials.append(material(mat))
        me.polygons.foreach_set("material_index",idx)
        bm=bmesh.new()
        bm.from_mesh(me)
        if label=="Orbiting crystals":
            bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.00001)
        bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
        bm.to_mesh(me)
        bm.free()
        uv=me.uv_layers.new(name="Masonry and tile scale")
        for f in me.polygons:
            n=f.normal
            u=Vector((0,0,1)).cross(n)
            if u.length<.0001:
                u=Vector((1,0,0))
            u.normalize()
            v=n.cross(u).normalized()
            coords=[(me.vertices[i].co.dot(u)*.5,me.vertices[i].co.dot(v)*.5) for i in f.vertices]
            mat=mats[f.material_index]
            if mat.startswith("Sign_") or mat=="Weathering" or mat.startswith("Window_"):
                a,b=zip(*coords)
                if mat!="Weathering":
                    a0,a1=min(a),max(a)
                else:
                    a0,a1=0,1
                b0,b1=min(b),max(b)
                coords=[((s-a0)/max(1e-8,a1-a0),(t-b0)/max(1e-8,b1-b0)) for s,t in coords]
            for l,st in zip(f.loop_indices,coords):
                uv.data[l].uv=st
        ob=bpy.data.objects.new(label,me)
        collection.objects.link(ob)
        meshes.append(ob)
    return meshes


def render_views(folder,lo,hi):
    sc=bpy.context.scene
    sc.render.engine="CYCLES" if False else "CYCLES"  # replaced below by the requested Eevee preview
    sc.render.engine="CYCLES" if False else "BLENDER_EEVEE"
    sc.eevee.taa_render_samples=12
    sc.render.resolution_x=sc.render.resolution_y=720
    sc.render.resolution_percentage=100
    sc.view_settings.view_transform="AgX"
    sc.view_settings.exposure=.35
    world=bpy.data.worlds.new("Soft overcast")
    sc.world=world
    world.use_nodes=True
    bg=world.node_tree.nodes.get("Background")
    bg.inputs[0].default_value=(.53,.62,.76,1)
    bg.inputs[1].default_value=.7
    sun=bpy.data.lights.new("Winter sunlight","SUN")
    sun.energy=3.5
    sun.angle=.32
    sunlight=bpy.data.objects.new("Sun",sun)
    sc.collection.objects.link(sunlight)
    sunlight.rotation_euler=Vector((.58,.77,-1.2)).to_track_quat("-Z","Y").to_euler()
    bpy.ops.mesh.primitive_plane_add(size=400,location=(0,0,-.035))
    ground=bpy.context.object
    m=bpy.data.materials.new("Preview ground")
    m.diffuse_color=(.17,.192,.206,1)
    ground.data.materials.append(m)
    cam=bpy.data.cameras.new("Survey camera")
    ob=bpy.data.objects.new(cam.name,cam)
    sc.collection.objects.link(ob)
    sc.camera=ob
    cam.type="ORTHO"
    cam.clip_end=500
    def shoot(stem,direction,points):
        axis=Vector(direction).normalized()
        rot=(-axis).to_track_quat("-Z","Y")
        local=[rot.inverted()@Vector(p) for p in points]
        mn=Vector([min(p[i] for p in local) for i in range(3)])
        mx=Vector([max(p[i] for p in local) for i in range(3)])
        target=rot@((mn+mx)/2)
        cam.ortho_scale=max(mx.x-mn.x,mx.y-mn.y)*1.15
        ob.location=target+axis*85
        ob.rotation_euler=rot.to_euler()
        sc.render.filepath=str(folder/(stem+".png"))
        bpy.ops.render.render(write_still=True)
    points=[v.co.copy() for obj in sc.objects if obj.type=="MESH" and obj!=ground for v in obj.data.vertices]
    for stem,direction in (("front_left",(-.66,-.75,1)),("front_right",(.66,-.75,1)),
                           ("top",(0,0,1)),("front",(0,-1,0))):
        shoot(stem,direction,points)
    existing=set(sc.objects)
    bpy.ops.import_scene.fbx(filepath=str(HOUSE))
    house=[o for o in sc.objects if o not in existing]
    for root in house:
        if not root.parent:
            root.location.x+=hi[0]+5.8
            root.location.y-=1.35
    bpy.context.view_layer.update()
    for obj in house:
        if obj.type=="MESH":
            points.extend(obj.matrix_world@v.co for v in obj.data.vertices)
            for slot in obj.material_slots:
                if slot.material:
                    key=slot.material.name.split(".")[0]
                    if (TEXTURES/(key+"_BaseColor.png")).exists():
                        # The FBX stores unlinked material placeholders for some house surfaces.
                        if key in bpy.data.materials and not any(n.type=="TEX_IMAGE" for n in bpy.data.materials[key].node_tree.nodes) if bpy.data.materials.get(key) and bpy.data.materials[key].node_tree else False:
                            bpy.data.materials[key].name=key+" FBX"
                        slot.material=material(key)
    shoot("house_comparison",(.39,-.92,.78),points)


def build(which,render):
    global name,entrance
    name=which
    parts.clear()
    entrance=None
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    coll=bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(coll)
    {"Observatory":observatory,"Library":library,"Museum":museum,"ArcaneAcademy_Lv5":academy}[name]()
    obs=finish(coll)
    e=bpy.data.objects.new(name+"_Entrance",None)
    e.location=entrance
    e.empty_display_size=.25
    coll.objects.link(e)
    pts=[v.co for o in obs for v in o.data.vertices]
    lo,hi=[[round(f(p[i] for p in pts),4) for i in range(3)] for f in (min,max)]
    tris=sum(len(f.vertices)-2 for o in obs for f in o.data.polygons)
    assert all(.85*SPEC[name][i]<=hi[i]-lo[i]<=SPEC[name][i]+.001 for i in (0,1)),(name,lo,hi)
    assert min(lo[:2][i]+SPEC[name][i]/2 for i in (0,1))>=-.001 and max(hi[:2][i]-SPEC[name][i]/2 for i in (0,1))<=.001,(name,lo,hi)
    assert abs(entrance[1]+SPEC[name][1]/2)<=2 and tris<60000 and lo[2]==0,(name,entrance,tris)
    folder=SHOTS/name
    folder.mkdir(parents=True,exist_ok=True)
    MODELS.mkdir(parents=True,exist_ok=True)
    for image in bpy.data.images:
        if image.source=="FILE":
            image.filepath=bpy.path.relpath(image.filepath,start=str(MODELS))
    bpy.ops.wm.save_as_mainfile(filepath=str(MODELS/(name+".blend")),relative_remap=False)
    summary=dict(model=name,bounds_min=lo,bounds_max=hi,entrance=entrance,triangles=tris)
    print(json.dumps(summary),flush=True)
    (folder/"v3_measurements.json").write_text(json.dumps(summary,indent=2))
    if render:
        render_views(folder,lo,hi)


if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("names",nargs="*")
    parser.add_argument("--no-render",action="store_true")
    args=parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    for key in args.names or SPEC:
        build(key,not args.no_render)
