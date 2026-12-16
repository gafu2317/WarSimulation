"""保存済み原本を読み直し、見本の契約とメッシュを検査する。"""
import argparse
import hashlib
import json
import math
import re
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from specs import EXPORT, RECORD, REVIEW, ROOT, SOURCE, SPECS


def bounds(objects, groups=None):
    points=[]
    for obj in objects:
        if obj.type!='MESH':
            continue
        ids=None if groups is None else {g.index for g in obj.vertex_groups if g.name in groups}
        points.extend(obj.matrix_world @ v.co for v in obj.data.vertices
                      if ids is None or any(g.group in ids for g in v.groups))
    if not points:
        raise ValueError('検査対象の頂点がない')
    lo=Vector(tuple(min(p[i] for p in points) for i in range(3)))
    hi=Vector(tuple(max(p[i] for p in points) for i in range(3)))
    return lo,hi


def measure(objects):
    lo,hi=bounds(objects)
    size=hi-lo
    return dict(width=round(size.x,4),depth=round(size.y,4),height=round(size.z,4)),lo,hi


def export_check(name,expected):
    from io_scene_fbx import parse_fbx
    tree,version=parse_fbx.parse(str(EXPORT/f'{name}.fbx'))
    settings=next(e for e in tree.elems if e.id==b'GlobalSettings')
    properties=next(e for e in settings.elems if e.id==b'Properties70')
    values={e.props[0].decode():e.props[-1] for e in properties.elems}
    # FBXのFrontAxisSignは正面方向ではなく軸のparityを記録する。
    axis_ok=all(values[k]==v for k,v in dict(UpAxis=1,UpAxisSign=1,FrontAxis=2,
                FrontAxisSign=1,CoordAxis=0,CoordAxisSign=1,UnitScaleFactor=100).items())
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(EXPORT/f'{name}.fbx'),use_anim=False)
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
    actual,lo,hi=measure(meshes)
    tris=0
    for obj in meshes:
        obj.data.calc_loop_triangles()
        tris+=len(obj.data.loop_triangles)
    dimensions_ok=all(abs(actual[k]-expected['dimensions_m'][k])<.001 for k in actual)
    markers_ok=True
    for key,position in expected['markers_m'].items():
        obj=bpy.data.objects.get(key)
        if not obj:
            markers_ok=False
            continue
        p=obj.matrix_world.translation
        markers_ok &= (Vector((p.x,p.z,-p.y))-Vector(position)).length<.001
    textures_ok=all(tuple(img.size)==(1024,1024) for img in bpy.data.images if img.source=='FILE')
    return dict(pass_validation=axis_ok and dimensions_ok and markers_ok and textures_ok and tris==expected['triangles'],
                fbx_version=version,axis_forward='-Z',axis_up='Y',unit_scale_cm=values['UnitScaleFactor'],
                dimensions_m=actual,triangles=tris,markers_match=bool(markers_ok),textures_found=bool(textures_ok))


def validate(name, thorough=True):
    spec=SPECS[name]
    bpy.ops.wm.open_mainfile(filepath=str(SOURCE/f'{name}.blend'))
    root=bpy.data.objects.get(name)
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
    size,lo,hi=measure(meshes)
    errors=[]
    def check(condition,message):
        if not condition:
            errors.append(message)
    check(root is not None and root.type=='EMPTY','敷地中心の親オブジェクトがない')
    check(root.matrix_world.translation.length<1e-5,'原点が敷地中心の地面ではない')
    check(root.rotation_euler.to_matrix().is_identity and all(abs(s-1)<1e-5 for s in root.scale),
          '親の回転またはスケールが未適用')
    check(not any(o.type in ('LIGHT','CAMERA') for o in bpy.context.scene.objects),'原本に確認用のカメラや照明がある')
    check(abs(lo.z)<1e-4,'底が地面0mに接していない')
    check(lo.z>=-1e-5,'地面の下に頂点がある')
    check(max(abs(lo.x),abs(hi.x))<=spec['lot'][0]/2+.001,'敷地の幅を超える')
    check(max(abs(lo.y),abs(hi.y))<=spec['lot'][1]/2+.001,'敷地の奥行きを超える')
    triangles=0
    mats=set()
    for obj in meshes:
        obj.data.calc_loop_triangles()
        triangles+=len(obj.data.loop_triangles)
        mats.update(s.material for s in obj.material_slots if s.material)
        check(all(abs(s-1)<1e-5 for s in obj.scale),'未適用のスケール: '+obj.name)
        check(all(math.isfinite(c) for v in obj.data.vertices for c in v.co),'有限でない頂点: '+obj.name)
        check(bool(obj.data.uv_layers),'UVがない: '+obj.name)
        check(all(p.area>1e-10 for p in obj.data.polygons),'面積0の面: '+obj.name)
    check(spec['tris'][0]<=triangles<=spec['tris'][1],f'三角形 {triangles} は {spec["tris"]} の範囲外')
    check(len(mats)<=6,f'材質が6を超える: {len(mats)}')
    textures=[]
    for mat in mats:
        shader=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
        check(shader.inputs['Metallic'].default_value==0,'金属光沢がある: '+mat.name)
        check(shader.inputs['Roughness'].default_value>=.7,'つやが強い: '+mat.name)
        for node in mat.node_tree.nodes:
            if node.type=='TEX_IMAGE' and node.image:
                img=node.image
                check(tuple(img.size)==(1024,1024),'テクスチャ寸法が違う: '+img.name)
                check(img.colorspace_settings.name=='sRGB','ベースカラーの色空間が違う')
                file=SOURCE/'Textures'/Path(img.filepath).name
                target=EXPORT/'Textures'/file.name
                check(file.exists() and target.exists(),'テクスチャが原本またはFBX側にない')
                check(hashlib.sha256(file.read_bytes()).digest()==hashlib.sha256(target.read_bytes()).digest(),
                      '原本と取り込み用テクスチャが一致しない')
                textures.append(file.name)
    markers={}
    if spec['kind'] in ('住宅','施設'):
        for marker in ('Entrance','Sign'):
            obj=bpy.data.objects.get(marker)
            check(obj is not None and obj.type=='EMPTY',marker+'がない')
            if obj:
                p=obj.matrix_world.translation
                markers[marker]=[round(p.x,4),round(p.z,4),round(-p.y,4)]
        entrance=markers.get('Entrance',[0,1,0])
        check(abs(entrance[1])<1e-5,'Entranceが地面にない')
        check(entrance[2]<0,'Entranceが正面-Z側にない')
    for obj in bpy.context.scene.objects:
        check(re.fullmatch(r'[A-Z][A-Za-z0-9]*',obj.name) is not None,'PascalCaseでない: '+obj.name)
    features=json.loads(root['Features'])
    landmark=None
    structure={}
    for f in features:
        kind=f['kind']
        if kind=='Door':
            check(1.4<=f['width']<=1.6 and 2.6<=f['height']<=2.8,'扉の寸法が違う')
        elif kind=='Window':
            check(1<=f['width']<=1.4 and 1.2<=f['height']<=1.6,'窓の寸法が違う')
            if f['ground_floor']:
                check(abs(f['bottom']-.8)<1e-5,'窓の下端が床から0.8mでない')
        elif kind=='Wall':
            check(abs(f['height']-spec['wall'])<1e-5,'軒高が寸法表と違う')
        elif kind=='Roof':
            check(.8<=f['rise']/f['wall_height']<=1.2,'屋根と壁の高さの比が違う')
            check(.6<=f['overhang']<=1.0,'軒の出が違う')
        elif kind=='Landmark':
            a,b=bounds(meshes,f['groups'])
            s=b-a
            landmark=dict(width=round(s.x,4),depth=round(s.y,4),height=round(s.z,4))
            check(min(s)>=f['minimum']-.001,'目印の最短辺が2.5m未満')
        elif kind=='Seat':
            check(abs(f['height']-.5)<1e-5,'座面が0.5mでない')
        elif kind=='RoadWidth':
            uv=meshes[0].data.uv_layers.active.data
            repeats=[max(v.uv[i] for v in uv)-min(v.uv[i] for v in uv) for i in (0,1)]
            check(all(abs(v-round(v))<.0001 for v in repeats),'道の端でテクスチャの周期が揃わない')
            structure['texture_repeats']=[round(v,4) for v in repeats]
        elif kind=='Canopy':
            check(abs(f['underside']-2.4)<1e-5,'天幕下が2.4mでない')
        elif kind=='UpperStorey':
            points=[]
            for obj in meshes:
                vg=obj.vertex_groups.get('Walls')
                if vg:
                    points.extend(obj.matrix_world @ v.co for v in obj.data.vertices
                                  if any(g.group==vg.index for g in v.groups))
            lower=[p for p in points if p.z<f['floor']-.01]
            upper=[p for p in points if p.z>f['floor']+.01]
            spans=lambda ps:[max(p[i] for p in ps)-min(p[i] for p in ps) for i in (0,1)]
            measured=[(a-b)/2 for a,b in zip(spans(upper),spans(lower))]
            check(all(abs(v-f['overhang'])<.001 for v in measured),'2階の張り出しが寸法と違う')
            a,b=bounds(meshes,['Ridge'])
            check(b.x-a.x>b.y-a.y,'2階建ての棟がX方向でない')
            structure['upper_overhang_m']=[round(v,4) for v in measured]
            structure['roof_axis']='X'
        elif kind=='FruitDisplay':
            gaps=[]
            for group in f['groups']:
                a,b=bounds(meshes,[group])
                gaps.append(f['canopy_front']+a.y)
            check(min(gaps)>0,'商品が天幕の真下に隠れる')
            structure['fruit_canopy_gap_m']=round(min(gaps),4)
            structure['display_tilt_deg']=f['tilt_deg']
    if 'height' in spec:
        check(abs(size['height']-spec['height'])<1e-4,'小物の高さが寸法表と違う')
    if 'size' in spec:
        check(all(abs(v-spec['size'])<1e-4 for v in size.values()),'木箱が0.8m角でない')
    if 'width' in spec:
        check(abs(size['width']-spec['width'])<1e-4,'道幅が違う')
    qa=None
    if thorough:
        sys.path.insert(0,str(ROOT/'.agents/skills/warsim-blender/scripts'))
        import qa_check
        qa=qa_check.run(objects=[o.name for o in meshes],profile='game')
        errors.extend(qa['errors'])
        (REVIEW/f'{name}MeshQa.json').write_text(json.dumps(qa,ensure_ascii=False,indent=2))
    signature=hashlib.sha256()
    uv_signature=hashlib.sha256()
    for obj in sorted(meshes,key=lambda o:o.name):
        signature.update(obj.name.encode())
        signature.update(json.dumps([tuple(round(c,6) for c in v.co) for v in obj.data.vertices]).encode())
        signature.update(json.dumps([tuple(p.vertices) for p in obj.data.polygons]).encode())
        uv_signature.update(obj.name.encode())
        uv_signature.update(json.dumps([tuple(round(c,7) for c in v.uv)
                                       for v in obj.data.uv_layers.active.data]).encode())
    result=dict(name=name,kind=spec['kind'],lot_m=list(spec['lot']),dimensions_m=size,
                triangles=triangles,materials=len(mats),material_names=sorted(m.name for m in mats),
                meshes=len(meshes),ground_m=round(lo.z,6),markers_m=markers,landmark_m=landmark,
                textures=sorted(set(textures)),geometry_sha256=signature.hexdigest(),uv_sha256=uv_signature.hexdigest(),
                structure=structure,variant={k:spec[k] for k in ('wall_material','roof_material') if k in spec},
                pass_validation=not errors,errors=errors,mesh_qa_pass=qa['pass'] if qa else None)
    result['fbx_check']=export_check(name,result)
    if not result['fbx_check']['pass_validation']:
        result['errors'].append('FBX読み戻しで原本と一致しない項目がある')
        result['pass_validation']=False
    return result


def main():
    REVIEW.mkdir(parents=True,exist_ok=True)
    parser=argparse.ArgumentParser()
    parser.add_argument('--quick',action='store_true')
    args=parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
    records=[validate(name,not args.quick) for name in SPECS]
    result=dict(unit='m',coordinates='X右・Y上・正面-Z',pass_validation=all(r['pass_validation'] for r in records),
                unity_validation='前回版の取り込みは利用者のUnity画像で確認済み。今回修正版はBlender検査とFBX読み戻しまで',samples=records)
    RECORD.parent.mkdir(parents=True,exist_ok=True)
    RECORD.write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n')
    print(json.dumps(result,ensure_ascii=False,indent=2))
    if not result['pass_validation']:
        raise SystemExit(1)


if __name__=='__main__':
    main()
