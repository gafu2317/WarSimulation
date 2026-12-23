"""Export all 73 GrandStudyV2 asset collections to Unity FBX and write unity_export_manifest.json.

Preserves exact FBX paths (Assets/Models/GrandStudy/Models/<Name>.fbx) and writes
full PBR metadata (base/normal/mask textures, normal scale, wrap mode, alpha clip,
transparent, double-sided) so GrandStudyUnityImporter.cs builds true URP Lit materials.

Usage:
  sh Tools/Blender/run_background.sh --factory-startup --disable-autoexec --python-exit-code 1 \
    --python Tools/Blender/GrandStudyV2/export_unity.py
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import bpy
from mathutils import Vector
from materials import MATERIAL_SPECS

ROOT = Path(__file__).resolve().parents[3]
SOURCE = ROOT / "ArtSource/Blender/GrandStudy/GrandStudy.blend"
MODEL_ROOT = ROOT / "Assets/Models/GrandStudy/Models"
TEX_ROOT = ROOT / "Assets/Models/GrandStudy/Textures"
MANIFEST_OUT = ROOT / "docs/Art/Records/GrandStudy/unity_export_manifest.json"


def _material_record(name: str, spec: dict) -> dict:
    col = spec.get("color", (1.0, 1.0, 1.0, 1.0))
    alpha = float(spec.get("alpha", col[3] if len(col) > 3 else 1.0))
    rec = {
        "name": name,
        "base_color": [float(col[0]), float(col[1]), float(col[2]), alpha],
        "metallic": float(spec.get("metal", 0.0)),
        "roughness": float(spec.get("rough", 0.5)),
        "alpha": alpha,
        "normal_scale": float(spec.get("nscale", 1.0)),
        "wrap": spec.get("wrap", "repeat"),
        "alpha_clip": bool(spec.get("alpha_clip", False)),
        "transparent": bool(spec.get("transparent", False)),
        "double_sided": bool(spec.get("double_sided", False)),
    }
    stem = spec.get("stem")
    base_only = spec.get("base_only")
    if stem:
        bp = TEX_ROOT / f"{stem}_base.png"
        np_ = TEX_ROOT / f"{stem}_normal.png"
        mp = TEX_ROOT / f"{stem}_mask.png"
        if bp.is_file():
            rec["base_texture"] = f"Assets/Models/GrandStudy/Textures/{stem}_base.png"
        if np_.is_file():
            rec["normal_texture"] = f"Assets/Models/GrandStudy/Textures/{stem}_normal.png"
        if spec.get("has_mask", True) and mp.is_file():
            rec["mask_texture"] = f"Assets/Models/GrandStudy/Textures/{stem}_mask.png"
    elif base_only:
        bp = TEX_ROOT / base_only
        if bp.is_file():
            rec["base_texture"] = f"Assets/Models/GrandStudy/Textures/{base_only}"
    return rec


def _export_collection(col: bpy.types.Collection, output_path: Path) -> dict:
    sources = [o for o in col.all_objects if o.type == "MESH"]
    if not sources:
        raise RuntimeError(f"Collection has no mesh objects: {col.name}")
    temp_col = bpy.data.collections.new("__EXPORT_TMP__")
    bpy.context.scene.collection.children.link(temp_col)
    dups = []
    for o in sources:
        d = o.copy()
        d.data = o.data.copy()
        d.parent = None
        d.matrix_world = o.matrix_world.copy()
        temp_col.objects.link(d)
        dups.append(d)

    bpy.ops.object.select_all(action="DESELECT")
    for d in dups:
        d.select_set(True)
    bpy.context.view_layer.objects.active = dups[0]

    bpy.ops.export_scene.fbx(
        filepath=str(output_path),
        use_selection=True,
        object_types={"MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        use_space_transform=True,
        bake_space_transform=True,
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="AUTO",
        use_custom_props=False,
    )

    pts = [d.matrix_world @ Vector(c) for d in dups for c in d.bound_box]
    mn = [min(p[i] for p in pts) for i in range(3)]
    mx = [max(p[i] for p in pts) for i in range(3)]
    tris = sum(len(p.vertices) - 2 for d in dups for p in d.data.polygons)
    mats = sorted({s.material.name for d in sources for s in d.material_slots if s.material})

    for d in dups:
        me = d.data
        bpy.data.objects.remove(d, do_unlink=True)
        bpy.data.meshes.remove(me, do_unlink=True)
    bpy.data.collections.remove(temp_col)

    return {
        "name": col.name,
        "asset_type": col.get("category", "Objects"),
        "source": "ArtSource/Blender/GrandStudy/GrandStudy.blend",
        "fbx": str(output_path.relative_to(ROOT)),
        "parts": len(sources),
        "triangles": tris,
        "minimum": mn,
        "maximum": mx,
        "materials": mats,
    }


def main() -> None:
    MODEL_ROOT.mkdir(parents=True, exist_ok=True)
    MANIFEST_OUT.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=str(SOURCE))

    collections = sorted((c for c in bpy.data.collections if c.get("category")), key=lambda c: c.name)
    assert len(collections) == 73, f"Expected 73 collections, got {len(collections)}"

    models = []
    for col in collections:
        out_fbx = MODEL_ROOT / f"{col.name}.fbx"
        rec = _export_collection(col, out_fbx)
        models.append(rec)
    print(f"EXPORTED {len(models)} FBX models (total unique tris={sum(m['triangles'] for m in models)})", flush=True)

    # Collect room assembly instances & camera
    room = bpy.data.collections["Room assembly"]
    room_instances = []
    for obj in room.objects:
        if obj.instance_type == "COLLECTION" and obj.instance_collection:
            room_instances.append({
                "name": obj.name,
                "asset": obj.instance_collection.name,
                "location": [float(v) for v in obj.location],
                "rotation_z": float(obj.rotation_euler.z),
                "scale": [float(v) for v in obj.scale],
            })

    sc = bpy.data.scenes["01 Furnished Study"]
    cam = sc.camera
    target = cam.location + cam.rotation_euler.to_quaternion() @ Vector((0, 0, -1))
    room_data = {
        "instances": room_instances,
        "camera": {
            "location": [float(v) for v in cam.location],
            "target": [float(v) for v in target],
            "lens": float(cam.data.lens),
            "sensor_width": float(cam.data.sensor_width),
            "sensor_height": float(cam.data.sensor_height),
            "sensor_fit": cam.data.sensor_fit,
        },
    }

    mat_records = [_material_record(name, MATERIAL_SPECS[name]) for name in sorted(MATERIAL_SPECS.keys())]
    manifest = {
        "blender": bpy.app.version_string,
        "source": "ArtSource/Blender/GrandStudy/GrandStudy.blend",
        "generator": "Tools/Blender/GrandStudyV2/export_unity.py",
        "materials": mat_records,
        "models": models,
        "room": room_data,
        "coordinate_mapping": "Unity (x,y,z) = Blender (x,z,y); Unity rotationY = -Blender rotationZ",
    }
    MANIFEST_OUT.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"WROTE {MANIFEST_OUT} models={len(models)} materials={len(mat_records)} room_instances={len(room_instances)}", flush=True)


if __name__ == "__main__":
    main()
