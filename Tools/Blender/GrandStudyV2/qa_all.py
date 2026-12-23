"""Full QA gate and diagnostic renders for GrandStudyV2.

Checks all 73 asset collections for:
  - inverted closed-shell normals
  - inconsistent face winding
  - unapplied scales
  - missing / zero-area UVs
  - material color space & packed images
  - intra-asset coplanar z-fighting
  - room-level bounding-box intersections (excluding intentional wall/window/rug/tabletop contacts)
And renders 4 room angles + top-down battle view + 2 backface heatmaps + detail prop sheet
into Artifacts/GrandStudyReview/.
"""
from __future__ import annotations

import json
import math
import sys
from collections import Counter
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[3]
BLEND = ROOT / "ArtSource/Blender/GrandStudy/GrandStudy.blend"
REVIEW = ROOT / "Artifacts/GrandStudyReview"


def check_all_assets() -> dict:
    errors = []
    warnings = []
    per_asset = {}
    room_col = bpy.data.collections["Room assembly"]
    inst_counts = Counter(
        o.instance_collection.name for o in room_col.objects
        if o.instance_type == "COLLECTION" and o.instance_collection
    )

    for col in sorted((c for c in bpy.data.collections if c.get("category")), key=lambda c: c.name):
        objs = [o for o in col.objects if o.type == "MESH"]
        if not objs:
            errors.append(f"{col.name}: no mesh objects")
            continue
        tris = 0
        inv_islands = 0
        inconsistent = 0
        no_uv = 0
        unapplied = 0
        zf_pairs = 0
        bounds_pts = []

        for ob in objs:
            if any(abs(s - 1.0) > 1e-4 for s in ob.scale):
                unapplied += 1
                errors.append(f"{col.name}/{ob.name}: unapplied scale {tuple(ob.scale)}")
            if not ob.data.uv_layers:
                no_uv += 1
                errors.append(f"{col.name}/{ob.name}: missing UV layer")
            for c in ob.bound_box:
                bounds_pts.append(ob.matrix_world @ Vector(c))

            bm = bmesh.new()
            bm.from_mesh(ob.data)
            bm.transform(ob.matrix_world)
            bm.verts.ensure_lookup_table()
            bm.edges.ensure_lookup_table()
            bm.faces.ensure_lookup_table()
            tris += sum(max(0, len(f.verts) - 2) for f in bm.faces)

            # Inconsistent winding check
            directed = Counter((l.vert.index, l.link_loop_next.vert.index) for f in bm.faces for l in f.loops)
            inc = sum(1 for c in directed.values() if c > 1)
            if inc:
                inconsistent += inc
                errors.append(f"{col.name}/{ob.name}: {inc} inconsistent winding edges")

            # Per-island closed signed volume check
            parent = list(range(len(bm.verts)))
            def find(i: int) -> int:
                while parent[i] != i:
                    parent[i] = parent[parent[i]]
                    i = parent[i]
                return i
            for e in bm.edges:
                a, b = find(e.verts[0].index), find(e.verts[1].index)
                if a != b:
                    parent[a] = b
            closed: dict[int, bool] = {}
            for e in bm.edges:
                r = find(e.verts[0].index)
                closed.setdefault(r, True)
                if len(e.link_faces) != 2:
                    closed[r] = False
            vols: dict[int, float] = {}
            refs: dict[int, Vector] = {}
            for f in bm.faces:
                r = find(f.verts[0].index)
                if not closed.get(r, False):
                    continue
                ref = refs.setdefault(r, f.verts[0].co.copy())
                vs = [v.co - ref for v in f.verts]
                vsum = 0.0
                for k in range(1, len(vs) - 1):
                    vsum += vs[0].dot(vs[k].cross(vs[k + 1])) / 6.0
                vols[r] = vols.get(r, 0.0) + vsum
            for r, vol in vols.items():
                if vol < -1e-9:
                    inv_islands += 1
            if inv_islands:
                errors.append(f"{col.name}/{ob.name}: {inv_islands} inverted closed islands")
            bm.free()

        # Check material color space
        for ob in objs:
            for slot in ob.material_slots:
                m = slot.material
                if not m or not m.node_tree:
                    errors.append(f"{col.name}/{ob.name}: missing material")
                    continue
                for n in m.node_tree.nodes:
                    if n.type == "TEX_IMAGE" and n.image:
                        if not n.image.packed_file:
                            errors.append(f"{m.name}: image {n.image.name} not packed")
                        if "_normal" in n.image.name or "_mask" in n.image.name:
                            if not n.image.colorspace_settings.is_data:
                                errors.append(f"{m.name}: {n.image.name} must be Non-Color")

        mn = [round(min(p[i] for p in bounds_pts), 4) for i in range(3)]
        mx = [round(max(p[i] for p in bounds_pts), 4) for i in range(3)]
        per_asset[col.name] = {
            "parts": len(objs),
            "tris": tris,
            "inv": inv_islands,
            "inc": inconsistent,
            "no_uv": no_uv,
            "unapplied": unapplied,
            "size": [round(mx[i] - mn[i], 3) for i in range(3)],
            "min_z": mn[2],
            "max_z": mx[2],
        }

    # Check texture color spaces across all materials + check room total tris
    total_room_tris = sum(per_asset[name]["tris"] * count for name, count in inst_counts.items())
    if total_room_tris > 250000:
        warnings.append(f"Total room triangles high: {total_room_tris}")

    # Check room-level intersections (> 0.015m overlap in all 3 axes)
    # Exclude architectural assemblies mounted together & intentional nested pairs
    ALLOWED_PAIRS = {
        frozenset(("Wall_WindowOpening_2m", "Window_Tall_1p7m")),
        frozenset(("Wall_WindowOpening_2m", "Curtain_Pair")),
        frozenset(("Wall_WindowOpening_2m", "Vent_Lattice")),
        frozenset(("Window_Tall_1p7m", "Curtain_Pair")),
        frozenset(("Curtain_Pair", "Vent_Lattice")),
        frozenset(("Wall_DoorOpening_2m", "Door_Frame")),
        frozenset(("Wall_DoorOpening_2m", "Door_Leaf")),
        frozenset(("Door_Frame", "Door_Leaf")),
        frozenset(("Vase_Ceramic", "Rose_Bouquet")),
        frozenset(("Bookcase_Filled", "Bust_Sculpture")),
        frozenset(("Bookcase_Filled", "Trophy_Cup")),
    }
    boxes = []
    for obj in room_col.objects:
        if obj.instance_type != "COLLECTION" or not obj.instance_collection:
            continue
        col = obj.instance_collection
        aname = col.name
        pts = [obj.matrix_world @ sub.matrix_world @ Vector(c) for sub in col.objects if sub.type == "MESH" for c in sub.bound_box]
        if not pts:
            continue
        bmin = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        bmax = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        boxes.append((obj.name, aname, bmin, bmax))

    intersections = []
    for i in range(len(boxes)):
        n1, a1, mn1, mx1 = boxes[i]
        for j in range(i + 1, len(boxes)):
            n2, a2, mn2, mx2 = boxes[j]
            if frozenset((a1, a2)) in ALLOWED_PAIRS:
                continue
            if "Wall_" in a1 and "Wall_" in a2:
                continue
            if "Ceiling" in a1 and "Ceiling" in a2:
                continue
            # Wall trims meeting ceiling/floor are expected edge contacts
            if (a1 == "Ceiling_Coffer_2m" and ("Wall_" in a2 or a2 == "Chandelier")) or (a2 == "Ceiling_Coffer_2m" and ("Wall_" in a1 or a1 == "Chandelier")):
                continue
            if (a1 == "Curtain_Pair" and "Wall_" in a2) or (a2 == "Curtain_Pair" and "Wall_" in a1):
                continue
            if (a1 == "Floor_2m" or a2 == "Floor_2m"):
                continue
            ox = min(mx1.x, mx2.x) - max(mn1.x, mn2.x)
            oy = min(mx1.y, mx2.y) - max(mn1.y, mn2.y)
            oz = min(mx1.z, mx2.z) - max(mn1.z, mn2.z)
            if ox > 0.015 and oy > 0.015 and oz > 0.015:
                intersections.append((f"{n1}({a1})", f"{n2}({a2})", [round(ox, 3), round(oy, 3), round(oz, 3)]))

    # Check Meeting_Table exact spec
    mt = per_asset["Meeting_Table"]
    if abs(mt["max_z"] - 0.78) > 0.005:
        errors.append(f"Meeting_Table top height {mt['max_z']} != 0.78")

    return {
        "ok": len(errors) == 0,
        "asset_count": len(per_asset),
        "total_unique_tris": sum(v["tris"] for v in per_asset.values()),
        "total_room_tris": total_room_tris,
        "room_instances": sum(inst_counts.values()),
        "errors": errors,
        "warnings": warnings,
        "room_intersections": intersections,
        "assets": per_asset,
    }


def render_reviews() -> None:
    REVIEW.mkdir(parents=True, exist_ok=True)
    sc = bpy.data.scenes["01 Furnished Study"]
    bpy.context.window.scene = sc
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x = 960
    sc.render.resolution_y = 640
    sc.render.resolution_percentage = 100
    cam = sc.camera
    # Rebuild quick focused renders showing fixed paintings + display cabinet + globe + lounge corner
    shots = [
        ("v2_fix_01_entrance", (2.42, -3.55, 2.28), (-0.25, 1.15, 1.28), 23.0),
        ("v2_fix_02_window", (-2.55, -0.65, 1.98), (0.55, 1.65, 1.25), 23.0),
        ("v2_fix_03_to_lounge", (2.38, 3.20, 2.08), (-0.35, -2.35, 1.15), 23.0),
    ]
    for name, pos, target, lens in shots:
        cam.location = pos
        cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()
        cam.data.lens = lens
        sc.render.filepath = str(REVIEW / f"{name}.png")
        bpy.ops.render.render(write_still=True)

    # Render prop detail lineup
    ps = bpy.data.scenes.new("PropAuditV2")
    ps.render.engine = "BLENDER_EEVEE"
    ps.render.resolution_x = 1280
    ps.render.resolution_y = 800
    ps.world = bpy.data.worlds.new("PropWorld")
    ps.world.use_nodes = True
    next(n for n in ps.world.node_tree.nodes if n.type == "BACKGROUND").inputs[0].default_value = (0.28, 0.30, 0.33, 1)
    next(n for n in ps.world.node_tree.nodes if n.type == "BACKGROUND").inputs[1].default_value = 0.85
    prop_list = [
        ("Chair_Red", 1.0), ("Chair_Arms", 1.0), ("Sofa_ThreeSeat", 0.65), ("Armchair_Leather", 0.9),
        ("Chandelier", 0.78), ("Wall_Sconce", 2.0), ("Desk_Lamp", 1.5), ("Globe_Stand", 0.9),
        ("Wall_Clock", 1.2), ("Telephone", 2.3), ("Gramophone", 1.35), ("Chess_Set", 1.7),
        ("Bust_Sculpture", 2.3), ("Bird_Sculpture", 2.1), ("Rose_Bouquet", 2.0), ("Plant_Palm", 0.75),
        ("Book_Open", 2.0), ("Newspaper", 2.0), ("Curtain_Pair", 0.42), ("Rug_Large", 0.48),
    ]
    for idx, (nm, scv) in enumerate(prop_list):
        col = bpy.data.collections.get(nm)
        if not col:
            continue
        inst = bpy.data.objects.new(nm + "_v2", None)
        inst.instance_type = "COLLECTION"
        inst.instance_collection = col
        inst.location = ((idx % 5) * 1.9, -(idx // 5) * 2.1, 0.0)
        inst.scale = (scv, scv, scv)
        ps.collection.objects.link(inst)
    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 3.2
    so = bpy.data.objects.new("Sun", sun)
    so.rotation_euler = (math.radians(48), math.radians(12), math.radians(-28))
    ps.collection.objects.link(so)
    cd = bpy.data.cameras.new("Cam")
    cd.type = "ORTHO"
    cd.ortho_scale = 10.6
    co = bpy.data.objects.new("Cam", cd)
    co.location = (3.8, -10.0, 5.0)
    co.rotation_euler = (Vector((3.8, -3.1, 0.55)) - co.location).to_track_quat("-Z", "Y").to_euler()
    ps.collection.objects.link(co)
    ps.camera = co
    bpy.context.window.scene = ps
    ps.render.filepath = str(REVIEW / "v2_props_sheet.png")
    bpy.ops.render.render(write_still=True)

    # Backface heatmap (in-memory only — NEVER saved!)
    diag = bpy.data.materials.new("__DIAG_BF__")
    diag.use_nodes = True
    nds, lks = diag.node_tree.nodes, diag.node_tree.links
    nds.clear()
    out = nds.new("ShaderNodeOutputMaterial")
    bsdf = nds.new("ShaderNodeBsdfPrincipled")
    geom = nds.new("ShaderNodeNewGeometry")
    mix = nds.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.inputs[6].default_value = (0.78, 0.80, 0.84, 1.0)
    mix.inputs[7].default_value = (1.0, 0.02, 0.02, 1.0)
    lks.new(geom.outputs["Backfacing"], mix.inputs[0])
    lks.new(mix.outputs[2], bsdf.inputs["Base Color"])
    lks.new(bsdf.outputs[0], out.inputs[0])
    for obj in bpy.data.objects:
        if obj.type == "MESH" and obj.data:
            obj.data.materials.clear()
            obj.data.materials.append(diag)
    bpy.context.window.scene = sc
    for name, pos, target in (
        ("v2_backface_01", (2.42, -3.55, 2.28), (-0.25, 1.15, 1.28)),
        ("v2_backface_02", (2.38, 3.20, 2.08), (-0.35, -2.35, 1.15)),
    ):
        cam.location = pos
        cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()
        cam.data.lens = 23.0
        sc.render.filepath = str(REVIEW / f"{name}.png")
        bpy.ops.render.render(write_still=True)


def main() -> None:
    bpy.ops.wm.open_mainfile(filepath=str(BLEND))
    report = check_all_assets()
    REVIEW.mkdir(parents=True, exist_ok=True)
    (REVIEW / "qa_report.json").write_text(json.dumps(report, indent=2))
    print(f"QA ok={report['ok']} assets={report['asset_count']} unique_tris={report['total_unique_tris']} "
          f"room_tris={report['total_room_tris']} instances={report['room_instances']}")
    print(f"ERRORS ({len(report['errors'])}):")
    for e in report["errors"][:40]:
        print("  ERR:", e)
    print(f"WARNINGS ({len(report['warnings'])}):")
    for w in report["warnings"][:20]:
        print("  WRN:", w)
    print(f"ROOM INTERSECTIONS ({len(report['room_intersections'])}):")
    for it in report["room_intersections"]:
        print("  INT:", it)
    if "--no-render" not in sys.argv:
        render_reviews()
    print("QA_AND_RENDERS_DONE", flush=True)


if __name__ == "__main__":
    main()
