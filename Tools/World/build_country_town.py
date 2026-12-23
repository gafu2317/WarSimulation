"""Generate the Country street grid, model placements and paths to actual thresholds."""
import json
import math
import random
import sys
from pathlib import Path

import country_town_blocks as blocks
from build_country_redesign import BASE_PLAN, Box, points, rectangle, rotate, route_boxes, segment

HERE = Path(__file__).resolve().parent
models = json.loads((HERE/'town_model_footprints.json').read_text())
props = json.loads((HERE/'town_prop_footprints.json').read_text())
base = json.loads(BASE_PLAN.read_text())
plan = {k: base[k] for k in ('cityHalfSize','cityNorth','cityOffset','watchtowers')}
plan.update(wallOutline=points(blocks.wall), riverZ=8, riverWidth=7.4, pavedTown=False,
            gates=[dict(x=0,z=-112,yaw=0,width=10),dict(x=112,z=-34,yaw=90,width=8)])
for key in 'yardPaths fenceLines roads accessPaths frontages buildings props gardens squares greens enclosures activityAreas amenityPaths secondaryAccessPaths'.split():
    plan[key] = []

def road(a,b,w,name,kind='district'):
    plan['roads'].append(dict(name=name,width=w,points=points([a,b]),avenue=kind=='avenue',frontage=True,kind=kind))

road((0,-112),(0,-4),10,'South gate high street','avenue')
road((0,-4),(0,20),10,'Royal bridge crossing','avenue')
road((0,20),(0,100),10,'Royal ascent','avenue')
for i,(a,b,w,label) in enumerate(blocks.streets[1:]):
    road(a,b,w,label or f'District street {i+1}')
for i,(a,b) in enumerate(blocks.lanes):
    road(a,b,2.4,f'Wall lane {i}','lane')

def area(key,name,r):
    x0,x1,z0,z1=r
    plan[key].append(dict(name=name,x=(x0+x1)/2,z=(z0+z1)/2,width=x1-x0,depth=z1-z0))

for name,r in blocks.squares:
    area('squares',name,r)
reserved = [rectangle(t) for t in plan['watchtowers']]
road_shapes = [box for route in plan['roads'] for box in route_boxes(route)]
verges = [segment(a,b,2.4) for a,b in blocks.verges]
road_shapes += verges
walkways = []   # entrance paths and working paths; nothing is set down on them

def place(name,x,z,yaw,scale,zone,label=None):
    w,d,dx,dz=models[name]
    width,depth=w*scale,d*scale
    shape=Box.around(x,z,width,depth,yaw)
    if not shape.inside(blocks.wall,10) or any(shape.overlaps(o) for o in reserved+road_shapes):
        return False
    dx,dz=rotate(dx*scale,dz*scale,yaw)
    door=(x+dx,z+dz)
    forward=rotate(0,-1,yaw)
    options=[]
    for route in plan['roads']:
        a,b=[(p['x'],p['z']) for p in route['points']]
        axis=0 if forward[0] else 1
        if a[axis]!=b[axis] or not min(a[1-axis],b[1-axis])<=door[1-axis]<=max(a[1-axis],b[1-axis]):continue
        distance=(a[axis]-door[axis])*forward[axis]
        if distance<=0:continue
        target=list(door);target[axis]=a[axis]
        options.append((distance,route['name'],target))
    if not options:return False
    dist,street,target=min(options)
    if dist>(32 if label else 13):return False   # a house behind a front yard stands up to 7 m further back
    path=dict(name=name+' entrance',width=2.4 if label else 1.35,paved=bool(label),points=points([door,target]))
    corridor=route_boxes(path)[0]
    if any(corridor.overlaps(o) for o in reserved):return False
    rec=dict(name=name,x=x,z=z,width=width,depth=depth,yaw=yaw,scale=scale,street=street,zone=zone)
    if label:rec['label']=label
    plan['buildings'].append(rec);plan['accessPaths'].append(path)
    reserved.extend([shape,corridor]);walkways.append(corridor)
    return door

names='Royal_Castle Observatory Library Museum ArcaneAcademy_Lv5 SpiritAcademy_Lv5 Plaza Church Clinic Tavern Bank Casino Blacksmith Arena WarriorAcademy_Lv5 Guardhouse'.split()
for (label,x,z,_,_,zone),name in zip(blocks.facilities,names,strict=True):
    assert place(name,x,z,0,1,zone,label),name
doors=[]
for r,(side,block),(name,scale) in zip(blocks.houses_r,blocks.house_side,blocks.house_model):
    x0,x1,z0,z1=r
    depth=z1-z0 if side in 'SN' else x1-x0
    yaw={'S':0,'N':180,'W':90,'E':270}[side]
    fx,fz=rotate(0,-1,yaw)
    offset=(depth-models[name][1]*scale)/2-.03
    doors.append(place(name,(x0+x1)/2+offset*fx,(z0+z1)/2+offset*fz,yaw,round(scale,3),'Residential'))

for name,x,start,end,use in [('West stalls',-10.25,-34,-48,'market'),('East stalls',10.25,-34,-48,'market'),
                             ('Wash landing',-41,-4,3.7,'wash'),('Market landing',19,-4,3.7,'work')]:
    path=dict(name=name,width=1.3,points=points([(x,start),(x,end)]))
    plan['amenityPaths'].append(path)
    plan['activityAreas'].append(dict(name=name,x=x,z=end,width=1.3,depth=1.3,use=use))
    reserved.extend(route_boxes(path));walkways.extend(route_boxes(path))

TREE_HEIGHT={'Tree_Street':7,'Tree_Shade':9,'Tree_AlleyCypress':8}
SHADE_TREES=('Tree_Shade','NaturalTree_01','NaturalTree_03','NaturalTree_04','NaturalTree_05','NaturalTree_06','NaturalTree_08','NaturalTree_10')
squares=[rectangle(q) for q in plan['squares']]
rng=random.Random(7)

def footprint(name,scale):
    w,d,h=props[name]
    ratio=scale*(TREE_HEIGHT[name]/h if name in TREE_HEIGHT else 1)
    # Crowns may overhang roofs and lanes; only the trunk and lower branches need clear ground.
    if name=='Fence_Rail':return w*ratio-.3,.1   # rails run into the stakes and the house corners
    return (w*ratio*.4,d*ratio*.4) if 'Tree' in name else (w*ratio,d*ratio)

def prop(name,x,z,zone,yaw=0,scale=1,solid=True,dry=False):
    w,d=footprint(name,scale)
    c,s=abs(math.cos(math.radians(yaw))),abs(math.sin(math.radians(yaw)))
    box=Box.around(x,z,w*c+d*s,w*s+d*c)
    if any(box.overlaps(o,.02) for o in road_shapes+walkways):return False
    if dry:return not any(box.overlaps(o,.02) for o in reserved)
    if solid:
        if any(box.overlaps(o,.02) for o in reserved):return False
        reserved.append(box)
    else:
        small=Box.around(x,z,w*.5,d*.5)
        if any(small.overlaps(o) for o in squares+loose):return False
    plan['props'].append(dict(name=name,old=name,x=round(x,3),z=round(z,3),y=0,yaw=round(yaw,1),scale=scale,zone=zone))
    return True

def poisson(points,spacing,taken=()):
    kept=list(taken)
    for p in points:
        if all(math.dist(p,q)>=spacing for q in kept):kept.append(p);yield p

for i,r in enumerate(blocks.stalls):
    prop(['Bread_Stall','Fish_Stall','Cloth_Stall','Produce_Stall'][i%4],(r[0]+r[1])/2,(r[2]+r[3])/2,'Market',270 if i//5 in (0,2) else 90)
for x,z in blocks.wells:prop('Well',x,z,'Courts')
for x,z,h in blocks.benches:prop('Bench',x,z,'Courts',90 if h else 0)

def first(options,zone):
    """Place the first of several candidate spots that is free."""
    return next((True for name,x,z,yaw in options if prop(name,x,z,zone,yaw)),False)

# Lanterns stand at the end of each bench, a stone trough and a notice board beside each well.
for x,z,h in blocks.benches:
    first([('Lantern_Post',x+(0 if h else s*1.5),z+(s*1.5 if h else 0),0 if h else 90) for s in (1,-1)],'Courts')
for x,z in blocks.wells:
    first([('Stone_Trough',x+dx,z+dz,yaw) for dx,dz,yaw in ((2.4,0,90),(-2.4,0,90),(0,2.2,0),(0,-2.2,0))],'Courts')
    first([('Notice_Board',x+dx,z+dz,yaw) for dx,dz,yaw in ((0,3.2,180),(0,-3.2,0),(3.4,0,270),(-3.4,0,90))],'Courts')
# A signpost greets travellers just inside each gate.
for g in plan['gates']:
    inward=(0,1) if g['yaw']==0 else (-1,0)
    side=(1,0) if g['yaw']==0 else (0,1)
    first([('Signpost_Arrows',g['x']+inward[0]*d+side[0]*s,g['z']+inward[1]*d+side[1]*s,g['yaw']) for d in (8,12,16) for s in (7.5,-7.5)],'Gates')
# Market goods wait beside the stalls.
for i,r in enumerate(blocks.stalls):
    cx,cz=(r[0]+r[1])/2,(r[2]+r[3])/2
    first([(('Crate_Stack','Pottery_Set','Hand_Cart')[i%3],cx+dx,cz+dz,rng.uniform(-10,10)) for dx,dz in ((2.6,0),(-2.6,0),(0,2.4),(0,-2.4))],'Market')
for i,r in enumerate(blocks.plazas):area('squares',f'Court {i}',r)
squares=[rectangle(q) for q in plan['squares']]

# Back yards: the gate sits at one end of the far side, the kitchen garden fills the far corner at the other end,
# and a trodden path runs from the house to the gate. Fences go in before trees and planting so they run unbroken.
loose=[rectangle(b) for b in plan['buildings']]
plan['gardens']=[];plan['yardPaths']=[];plan['fenceLines']=[]
crops=('Cabbage_Row','Leek_Row','Bean_Row')
lines={}      # (axis, fixed coordinate) -> [(start, end, kind)]
GATE=1.6
for i,(r,side) in enumerate(zip(blocks.yards,blocks.yard_side)):
    area('greens',f'House garden {i}',r)
    x0,x1,z0,z1=r
    ns=side in 'SN'
    across=(x0,x1) if ns else (z0,z1)
    near,far={'S':(z0,z1),'N':(z1,z0),'W':(x0,x1),'E':(x1,x0)}[side]
    out=1 if far>near else -1
    gate_end=rng.random()<.5
    g0=across[1]-.45-GATE if gate_end else across[0]+.45
    for fixed in across:
        lines.setdefault((not ns,round(fixed,2)),[]).append((min(near,far),max(near,far),None))
    door=doors[blocks.yard_house[i]]
    if blocks.yard_front[i] and door:     # the house entrance crosses a front yard where a gate would be
        g0=min(max(door[0]-GATE/2,across[0]+.2),across[1]-.2-GATE);gate_end=door[0]>(across[0]+across[1])/2
    if not blocks.yard_front[i]:     # a front yard is open to the street; its path is the house entrance
        lines.setdefault((ns,round(far,2)),[]).extend([(*across,None),(g0,g0+GATE,'gate')])
        gc=g0+GATE/2
        path=dict(name=f'Yard path {i}',width=1.1,points=points([(gc,near),(gc,far)] if ns else [(near,gc),(far,gc)]))
        plan['yardPaths'].append(path);walkways.extend(route_boxes(path))
    # Kitchen garden: at least 4 m deep and 6 m along the far fence, clear of the gate path.
    deep=abs(far-near)
    span=(across[0]+.5,g0-.6) if gate_end else (g0+GATE+.6,across[1]-.5)
    if deep<6 or span[1]-span[0]<6 or rng.random()<.2:continue
    rows=4;back=far-out*.8
    length=span[1]-span[0];count=max(2,round(length/3));scale=round((length/count-.1)/3,3)
    crop=rng.choice(crops)
    beds=[(crop if k%2==0 or crop=='Bean_Row' else rng.choice(crops[:2]),*((t,c) if ns else (c,t)))
          for k in range(rows) for c in [back-out*k*1.1]
          for t in [span[0]+length*(j+.5)/count for j in range(count)]]
    if not all(prop(kind,x,z,'',0 if ns else 90,scale,dry=True) for kind,x,z in beds):continue   # whole gardens only
    planted=[(x,z) for kind,x,z in beds if prop(kind,x,z,'Kitchen gardens',0 if ns else 90,scale)]
    if planted:
        xs=[q[0] for q in planted];zs=[q[1] for q in planted]
        pad=(1.5*scale+.25,.55) if ns else (.55,1.5*scale+.25)
        area('gardens',f'Kitchen garden {i}',(min(xs)-pad[0],max(xs)+pad[0],min(zs)-pad[1],max(zs)+pad[1]))

def fence_prop(name,x,z,yaw,scale=1):
    w,d=footprint(name,scale)
    box=Box.around(x,z,*((w,d) if yaw==0 else (d,w)))
    if any(box.overlaps(o,.02) for o in road_shapes):return False
    reserved.append(box)
    plan['props'].append(dict(name=name,old=name,x=round(x,3),z=round(z,3),y=0,yaw=yaw,scale=scale,zone='Garden fences'))
    return True

stakes=set()
def stake(x,z):
    key=(round(x,1),round(z,1))
    if key not in stakes:stakes.add(key);fence_prop('Fence_Stake',x,z,0)
def at(ns,fixed,u):return (u,fixed) if ns else (fixed,u)
for (ns,fixed),parts in lines.items():
    gates=sorted({(u0,u1) for u0,u1,kind in parts if kind})
    spans=sorted((u0,u1) for u0,u1,kind in parts if not kind)
    merged=[]
    for u0,u1 in spans:   # neighbouring yards share one fence line
        if merged and u0<=merged[-1][1]+.05:merged[-1][1]=max(merged[-1][1],u1)
        else:merged.append([u0,u1])
    for u0,u1 in merged:
        plan['fenceLines'].append([at(ns,fixed,u0),at(ns,fixed,u1)])
        cuts=[u0]+[c for g in gates if u0<g[0] and g[1]<u1 for c in g]+[u1]
        for a,b in zip(cuts,cuts[1:]):
            if (a,b) in gates:
                stake(*at(ns,fixed,a));stake(*at(ns,fixed,b))
                fence_prop('Garden_Gate',*at(ns,fixed,(a+b)/2),0 if ns else 90,round((b-a-.13)/1.84,3))
                continue
            n=max(1,math.ceil((b-a)/2.3))
            for k in range(n+1):stake(*at(ns,fixed,a+(b-a)*k/n))
            for k in range(n):
                fence_prop('Fence_Rail',*at(ns,fixed,a+(b-a)*(k+.5)/n),0 if ns else 90,round(((b-a)/n)/2.0,3))

# The clinic grows its herbs in raised beds beside the ward.
clinic=next(b for b in plan['buildings'] if b['name']=='Clinic')
hx=clinic['x']+clinic['width']/2+3.2
for z in (-6.6,-3.1,.4,3.9):prop('Raised_Garden_Bed',hx,clinic['z']+z,'Herb garden',90)
prop('Herb_Drying_Stand',hx,clinic['z']+7.2,'Herb garden',90)
area('gardens','Clinic herb garden',(hx-1.3,hx+1.3,clinic['z']-8.2,clinic['z']+8.2))

def tree(name,x,z,zone):
    scale=round(rng.uniform(.8,1.15),2) if name!='Tree_Street' else round(rng.uniform(.62,.74),2)
    return prop(name,x,z,zone,round(rng.uniform(0,360),1),scale)

for x,z in blocks.trees:
    if abs(z-plan['riverZ'])<8:
        prop('NaturalTree_05',x,z,'Street trees',round(rng.uniform(0,360),1),round(rng.uniform(.76,.92),2))
    else:
        tree('Tree_Street',x,z,'Street trees')

# Common gardens: trees in clumps of mixed kinds, a bench beside a clump, wild flowers and a washing line.
greens_kind={'garden':'Common garden','wall':'Wall-side green','forecourt':'Castle forecourt lawn'}
for i,(kind,r) in enumerate(blocks.lawns):
    area('greens',f'{greens_kind[kind]} {i}',r)
for i,(kind,r) in enumerate(blocks.lawns):
    x0,x1,z0,z1=r;w,d=x1-x0,z1-z0;size=w*d
    if kind=='forecourt':
        inner=x0 if x0>0 else x1;outer=x1 if x0>0 else x0;s=1 if x0>0 else -1
        prop('Tree_AlleyCypress',outer-s*1.6,107,'Forecourt',0,1)
        continue
    if kind=='wall':
        along=w>d
        spots=[(rng.uniform(x0+1.2,x1-1.2),rng.uniform(z0+1.2,z1-1.2)) for _ in range(int(size/18))]
        for x,z in poisson(spots,11):
            yaw=(0 if along else 90)+rng.uniform(-6,6)
            group=rng.choice(('wood','hay','barrels','cart','crates','stones','logs','coop','tree','tree'))
            if group=='wood':prop('Firewood_Rack',x,z,'Wall side',yaw);prop('Chopping_Block',x+1.6,z+.3,'Wall side',rng.uniform(0,360))
            elif group=='hay':prop('Hay_Bale',x,z,'Wall side',yaw);prop('Hay_Bale',x+1.7,z+.2,'Wall side',yaw+rng.uniform(-15,15))
            elif group=='barrels':
                for dx,dz in ((0,0),(1.05,.15),(.4,1.0)):prop('Barrel',x+dx,z+dz,'Wall side',rng.uniform(0,360))
                prop('Crate_Closed',x-1.3,z,'Wall side',yaw)
            elif group=='cart':prop(rng.choice(('Wheelbarrow','Hand_Cart')),x,z,'Wall side',rng.uniform(0,360))
            elif group=='crates':prop('Crate_Stack',x,z,'Wall side',yaw);prop('Barrel',x+1.5,z+.4,'Wall side',rng.uniform(0,360))
            elif group=='logs':prop('Log_Pile',x,z,'Wall side',yaw);prop('Tool_Rack',x,z+1.6,'Wall side',yaw)
            elif group=='coop':prop('Chicken_Coop',x,z,'Wall side',yaw+180)
            elif group=='stones':prop('Boulders',x,z,'Wall side',rng.uniform(0,360));prop('Shrub',x+1.8,z-.3,'Wall side',rng.uniform(0,360))
            else:tree(rng.choice(('NaturalTree_08','NaturalTree_03','Tree_AlleyCypress')),x,z,'Wall side')
        continue
    spots=[(rng.uniform(x0+2.5,x1-2.5),rng.uniform(z0+2.5,z1-2.5)) for _ in range(int(size/12))] if w>5 and d>5 else []
    clumps=list(poisson(spots,13))[:max(1,round(size/240))] if size>40 else []
    for cx,cz in clumps:
        species=rng.sample(SHADE_TREES,2)+['Tree_AlleyCypress']
        for k in range(rng.randint(1,4)):
            a=rng.uniform(0,math.tau);dist=0 if k==0 else rng.uniform(2.4,3.6)
            tree(rng.choice(species),cx+math.cos(a)*dist,cz+math.sin(a)*dist,'Common gardens')
        for k in range(rng.randint(1,3)):
            a=rng.uniform(0,math.tau);dist=rng.uniform(4.2,6)
            prop(rng.choice(('Shrub','Flower_Patch','Flower_Patch')),cx+math.cos(a)*dist,cz+math.sin(a)*dist,'Common gardens',rng.uniform(0,360))
        if size>110 and rng.random()<.7:
            a=rng.uniform(0,math.tau)
            prop('Bench',cx+math.cos(a)*4.2,cz+math.sin(a)*4.2,'Common gardens',round(math.degrees(-a)+90,1))
    if size>60 and i%4 in (1,3):
        feature='Garden_Arch' if i%4==1 else 'Dovecote'
        first([(feature,rng.uniform(x0+1.5,x1-1.5),rng.uniform(z0+1.5,z1-1.5),0 if w>d else 90) for _ in range(6)],'Common gardens')
    if size>90 and i%3==0:
        x,z=rng.uniform(x0+2.5,x1-2.5),rng.uniform(z0+2,z1-2)
        yaw=0 if w>d else 90
        if prop('Clothesline',x,z,'Washing',yaw):
            ox,oz=(0,1.3) if yaw==0 else (1.3,0)
            prop('Wash_Tub',x+ox,z+oz,'Washing',0,.8);prop('Basket_Empty',x-ox+.9,z-oz+.9,'Washing',0)

# Facilities fly a flag beside their entrance; the tavern sets tables out front.
for b,path in zip(plan['buildings'],plan['accessPaths']):
    if 'label' not in b or b['name'] in ('Royal_Castle','Plaza'):continue
    (ax,az),(bx,bz)=[(q['x'],q['z']) for q in path['points'][:2]]
    length=math.hypot(bx-ax,bz-az) or 1;ux,uz=(bx-ax)/length,(bz-az)/length
    # Frontages are shallow, so the flag may also stand just past a front corner of the lot.
    half=abs(uz)*b['width']/2+abs(ux)*b['depth']/2
    inset=abs(uz)*b['depth']/2+abs(ux)*b['width']/2-(ax-b['x'])*ux-(az-b['z'])*uz   # the path starts inside the lot
    ax+=ux*inset;az+=uz*inset
    off=(b['x']-ax)*uz-(b['z']-az)*ux   # the door is not always in the middle of the lot
    first([('Flag_Pole',ax+ux*f+uz*s,az+uz*f-ux*s,0) for f in (1,2.5,-1.5,-3) for s in (3,-3,off+half+.6,off-half-.6)],'Facility flags')
    if b['name']=='Tavern':
        for f in (1.5,-2,-5,-8):
            for s in (half+1.4,-half-1.4,4,-4):
                prop('Cafe_Table',ax+ux*f+uz*s,az+uz*f-ux*s,'Tavern tables')
# Each court has a hand pump near a corner.
for r in blocks.plazas:
    x0,x1,z0,z1=r
    first([('Water_Pump',x,z,0) for x in (x0+1.5,x1-1.5) for z in (z0+1.5,z1-1.5)],'Courts')
# Back gardens keep bees, a scarecrow, pumpkins or a coop.
YARD_THINGS=('Beehives','Scarecrow','Pumpkin_Patch','Chicken_Coop','Log_Pile','Clothesline','Shrub','Flower_Patch',
             'NaturalTree_08','NaturalTree_03','Barrel','Hay_Bale','Wash_Tub','Tool_Rack')
for r in blocks.yards:
    x0,x1,z0,z1=r
    if x1-x0<2.6 or z1-z0<2.6:continue
    for _ in range(round((x1-x0)*(z1-z0)/22)):
        name=rng.choice(YARD_THINGS)
        x,z,yaw=rng.uniform(x0+1.2,x1-1.2),rng.uniform(z0+1.2,z1-1.2),rng.choice((0,90))
        if 'Tree' in name:tree(name,x,z,'House gardens')
        else:prop(name,x,z,'House gardens',yaw)
# Flower pots stand beside house doors, off the doorstep path.
for b,path in zip(plan['buildings'],plan['accessPaths']):
    if b['zone']!='Residential' or rng.random()<.35:continue
    (ax,az),(bx,bz)=[(q['x'],q['z']) for q in path['points'][:2]]
    length=math.hypot(bx-ax,bz-az) or 1;ux,uz=(bx-ax)/length,(bz-az)/length
    first([('Flower_Pots',ax+ux*.7+uz*s,az+uz*.7-ux*s,math.degrees(math.atan2(ux,uz))) for s in (1.5,-1.5,2.1,-2.1)],'Doorsteps')

for x in (-45,-42,-39):prop('Wash_Tub',x,2,'Wash landing')

# Open ground left after everything else gets a small cluster, so no lot reads as bare earth.
def cluster(x,z,kinds=('grove','garden','rest','work','farm')):
    kind=rng.choices(kinds,(4,2,1,1,1)[:len(kinds)])[0]
    def near(r):a=rng.uniform(0,math.tau);return x+math.cos(a)*r,z+math.sin(a)*r
    if kind=='grove':
        species=rng.sample(SHADE_TREES,2)
        tree(rng.choice(species),x,z,'Open ground')
        for _ in range(rng.randint(0,2)):tree(rng.choice(species),*near(rng.uniform(3,4)),'Open ground')
        prop(rng.choice(('Shrub','Flower_Patch')),*near(2.6),'Open ground',rng.uniform(0,360))
    elif kind=='garden':
        prop('Flower_Patch',x,z,'Open ground',rng.uniform(0,360))
        prop('Shrub',*near(2.2),'Open ground',rng.uniform(0,360))
        prop(rng.choice(('Flower_Patch','Boulders')),*near(2.4),'Open ground',rng.uniform(0,360))
    elif kind=='rest':
        yaw=rng.choice((0,90,180,270))
        prop('Bench',x,z,'Open ground',yaw)
        prop('Lantern_Post',x+math.cos(math.radians(yaw))*1.6,z-math.sin(math.radians(yaw))*1.6,'Open ground',yaw)
        tree(rng.choice(SHADE_TREES),*near(3.4),'Open ground')
    elif kind=='work':
        prop(rng.choice(('Crate_Stack','Hand_Cart')),x,z,'Open ground',rng.uniform(-15,15))
        for _ in range(2):prop('Barrel',*near(1.6),'Open ground',rng.uniform(0,360))
    else:
        if rng.random()<.5:prop('Log_Pile',x,z,'Open ground',rng.choice((0,90)));prop('Chopping_Block',*near(1.8),'Open ground',rng.uniform(0,360))
        else:prop('Hay_Bale',x,z,'Open ground',rng.choice((0,90)));prop('Hay_Bale',*near(1.7),'Open ground',rng.uniform(0,360));prop('Scarecrow',*near(2.5),'Open ground',0)

# Fences and crop rows do not count as filling the ground; buildings and other props do.
open_squares=[rectangle(q) for q in plan['squares']]
lots=[rectangle(b) for b in plan['buildings']]
FLAT={'Fence_Rail','Fence_Stake','Garden_Gate','Cabbage_Row','Leek_Row','Bean_Row'}
def bare(x,z,reach=4.5):
    if any(Box.around(x,z,reach*1.4,reach*1.4).overlaps(o) for o in lots):return False
    # Construction-site stacks vanish once the facility is built, so they leave the ground bare.
    return all(q['name'] in FLAT or q['zone'].startswith('Construction') or abs(q['x']-x)>reach or abs(q['z']-z)>reach
               for q in plan['props'])
spots=[(x+rng.uniform(-1,1),z+rng.uniform(-1,1)) for x in range(-108,109,3) for z in range(-108,165,3)]
rng.shuffle(spots)
for x,z in spots:
    if not blocks.inside((x,z),blocks.wall) or blocks.wall_dist((x,z))<4 or abs(z-plan['riverZ'])<7:continue
    if any(Box.around(x,z,2,2).overlaps(o) for o in road_shapes+walkways):continue
    # Courts stay open for gatherings: only a sparse ring of gardens and seats.
    if any(Box.around(x,z,2,2).overlaps(o) for o in open_squares):
        if bare(x,z,3.6):cluster(x,z,("garden","rest"))
    elif bare(x,z,3.0):cluster(x,z)
for x in (17,20,23):prop('Crate_Closed',x,2,'Market landing')

# Construction sites: while a facility is level 0 its lot is boarded up with timber and stone stacked inside.
def site(name,x,z,yaw,scale,zone):
    plan['props'].append(dict(name=name,old=name,x=round(x,3),z=round(z,3),y=0,yaw=round(yaw,1),scale=scale,zone=zone))
for b in plan['buildings']:
    if b['zone']=='Residential' or b['name']=='Royal_Castle':continue
    zone='Construction site '+b['name'];box=rectangle(b)
    x0,x1,z0,z1=box.left+.25,box.right-.25,box.south+.25,box.north-.25
    door=next(p for p in plan['accessPaths'] if p['name']==b['name']+' entrance')['points'][0]
    for (ax,az),(bx,bz) in (((x0,z0),(x1,z0)),((x1,z0),(x1,z1)),((x1,z1),(x0,z1)),((x0,z1),(x0,z0))):
        length=math.hypot(bx-ax,bz-az);n=max(1,round(length/3.0));yaw=0 if az==bz else 90
        for k in range(n):
            x,z=ax+(bx-ax)*(k+.5)/n,az+(bz-az)*(k+.5)/n
            if az==bz==z0 and abs(x-door['x'])<length/n*.5+1.4:continue   # the site entrance stays open
            site('Hoarding_Panel',x,z,yaw,round(length/n/3.0,3),zone)
    cx,cz=(x0+x1)/2,(z0+z1)/2;w,d=x1-x0,z1-z0
    piles=[('Lumber_Pile',-.28,.22,0),('Lumber_Pile',-.28,.34,0),('Stone_Pile',.26,.26,90),('Stone_Pile',.3,.05,0),
           ('Sack_Stack',-.32,-.05,90),('Crate_Closed',.06,.3,15),('Crate_Open',.13,.3,-10),('Barrel',.34,-.16,0),('Barrel',.39,-.1,0),('Wheelbarrow',-.05,-.08,35)]
    for name,u,v,yaw in piles:
        site(name,cx+u*w,cz+v*d,yaw+rng.uniform(-8,8),1,zone)

# The corners behind the wall have no lane; shrubs and trees close the strip.
road_shapes = [o for o in road_shapes if o not in verges]
for a,b in blocks.verges:
    steps=max(1,round(math.dist(a,b)/5))
    for k in range(steps):
        x,z=(p+(q-p)*(k+.5)/steps for p,q in zip(a,b))
        if bare(x,z,2.2):cluster(x,z,('grove','garden'))

def count(*names):return sum(p['name'] in names for p in plan['props'])
TREES={'Tree_Street','Tree_AlleyCypress',*SHADE_TREES}
plan['counts']=dict(modelTypes=len(set(b['name'] for b in plan['buildings'])),plots=len(plan['buildings']),houses=len(plan['buildings'])-len(names),streets=len(plan['roads']),accessPaths=len(plan['accessPaths']),props=len(plan['props']),propTypes=len(set(p['name'] for p in plan['props'])),wells=count('Well'),trees=count(*TREES),treeKinds=len({p['name'] for p in plan['props']}&TREES),benches=count('Bench'),stalls=sum(p['name'].endswith('_Stall') for p in plan['props']),fences=count('Fence_Rail'),gates=count('Garden_Gate'),constructionSites=len({p['zone'] for p in plan['props'] if p['zone'].startswith('Construction')}),frontYards=len(blocks.front_yard),kitchenGardens=sum(g['name'].startswith('Kitchen') for g in plan['gardens']),cropRows=count('Cabbage_Row','Leek_Row','Bean_Row'),greens=len(plan['greens']))
Path(sys.argv[1]).write_text(json.dumps(plan,ensure_ascii=False,indent=2)+'\n')
print(plan['counts'])
