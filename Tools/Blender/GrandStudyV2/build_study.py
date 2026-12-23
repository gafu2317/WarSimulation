"""Master builder for GrandStudyV2: builds all 73 assets and 3 scenes into GrandStudy.blend.

Same concept & layout (6x8x3.6m Victorian study/lounge), preserving exact asset names,
exact Meeting_Table pose (0, 0.42, 0) rotZ=90deg top=0.78m, and eliminating all wall/furniture
interpenetrations, inverted normals, z-fighting, and bloated polygon counts.

Usage:
  sh Tools/Blender/run_background.sh --factory-startup --disable-autoexec --python-exit-code 1 \
    --python Tools/Blender/GrandStudyV2/build_study.py
"""
from __future__ import annotations

import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import bpy
from mathutils import Vector

from materials import build_materials
from arch import build_all_arch
from furniture import build_all_furniture
from lighting import build_all_lighting
from props import build_all_props

ROOT = Path(__file__).resolve().parents[3]
OUT_BLEND = ROOT / "ArtSource/Blender/GrandStudy/GrandStudy.blend"
MANIFEST_OUT = ROOT / "docs/Art/Records/GrandStudy/manifest.json"


def _add_camera(sc: bpy.types.Scene, name: str, pos: tuple[float, float, float],
                target: tuple[float, float, float], lens: float = 24.0,
                ortho: float | None = None) -> bpy.types.Object:
    cam_d = bpy.data.cameras.new(name)
    cam_d.lens = lens
    cam_d.clip_start = 0.03
    cam_d.clip_end = 100.0
    if ortho is not None:
        cam_d.type = "ORTHO"
        cam_d.ortho_scale = ortho
    cam_o = bpy.data.objects.new(name, cam_d)
    cam_o.location = pos
    cam_o.rotation_euler = (Vector(target) - cam_o.location).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(cam_o)
    sc.camera = cam_o
    return cam_o


def _add_area(sc: bpy.types.Scene, name: str, pos: tuple[float, float, float],
              target: tuple[float, float, float], energy: float,
              color: tuple[float, float, float], size: float) -> None:
    ld = bpy.data.lights.new(name, "AREA")
    ld.energy = energy
    ld.color = color
    ld.shape = "DISK"
    ld.size = size
    lo = bpy.data.objects.new(name, ld)
    lo.location = pos
    lo.rotation_euler = (Vector(target) - lo.location).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(lo)


def _setup_scene(sc: bpy.types.Scene, bg_color: tuple[float, float, float] = (0.28, 0.32, 0.40),
                 bg_strength: float = 0.35) -> None:
    sc.unit_settings.system = "METRIC"
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x = 1280
    sc.render.resolution_y = 860
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    world = bpy.data.worlds.new(f"{sc.name} World")
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (*bg_color, 1.0)
    bg.inputs[1].default_value = bg_strength
    sc.world = world
    sc.view_settings.view_transform = "AgX"


def _place(assets: dict[str, bpy.types.Collection], target_col: bpy.types.Collection,
           asset_name: str, loc: tuple[float, float, float], rot_deg: float = 0.0,
           scale: float = 1.0, inst_name: str | None = None) -> bpy.types.Object:
    obj = bpy.data.objects.new(inst_name or asset_name, None)
    obj.instance_type = "COLLECTION"
    obj.instance_collection = assets[asset_name]
    obj.location = loc
    obj.rotation_euler.z = math.radians(rot_deg)
    obj.scale = (scale, scale, scale)
    target_col.objects.link(obj)
    return obj


def _assemble_room(scene: bpy.types.Scene, assets: dict[str, bpy.types.Collection]) -> None:
    room = bpy.data.collections.new("Room assembly")
    scene.collection.children.link(room)

    # Single clean 6x8m floor slab (name stays "Floor" to match GrandStudyRoom.prefab instance!)
    _place(assets, room, "Floor_2m", (0.0, 0.0, 0.0), inst_name="Floor")

    # 12 coffered ceiling tiles closing exact 6x8m envelope tightly at z=3.60
    for x in (-2.0, 0.0, 2.0):
        for y in (-3.0, -1.0, 1.0, 3.0):
            _place(assets, room, "Ceiling_Coffer_2m", (x, y, 3.60))

    # North (+Y=4.0) & South (-Y=-4.0) walls
    for x in (-2.0, 0.0, 2.0):
        _place(assets, room, "Wall_Panel_2m", (x, 4.0, 0.0), 0.0)
        _place(assets, room, "Wall_Panel_2m", (x, -4.0, 0.0), 180.0)

    # East (+X=3.0) wall with door opening at y=-1.0
    for y in (-3.0, -1.0, 1.0, 3.0):
        if y == -1.0:
            _place(assets, room, "Wall_DoorOpening_2m", (3.0, y, 0.0), -90.0)
        else:
            _place(assets, room, "Wall_Panel_2m", (3.0, y, 0.0), -90.0)
    _place(assets, room, "Door_Frame", (3.0, -1.0, 0.0), -90.0)
    _place(assets, room, "Door_Leaf", (3.0, -1.0, 0.0), -90.0)

    # West (-X=-3.0) wall with 2 tall windows at y=-2.0 and y=2.0
    for y in (-3.5, 3.5):
        _place(assets, room, "Wall_Panel_1m", (-3.0, y, 0.0), 90.0)
    _place(assets, room, "Wall_Panel_2m", (-3.0, 0.0, 0.0), 90.0)
    for y in (-2.0, 2.0):
        _place(assets, room, "Wall_WindowOpening_2m", (-3.0, y, 0.0), 90.0)
        _place(assets, room, "Window_Tall_1p7m", (-3.0, y, 0.80), 90.0)
        _place(assets, room, "Curtain_Pair", (-3.0, y, 0.75), 90.0)
        _place(assets, room, "Vent_Lattice", (-2.99, y, 0.22), 90.0)

    # ------------------------------------------------------------------
    # ------------------------------------------------------------------
    # North study zone (cleared forward of wall trim at y=3.928; bookcases back = center+0.26 -> y=3.66)
    # ------------------------------------------------------------------
    _place(assets, room, "Bookcase_Filled", (-1.30, 3.65, 0.0), 0.0)
    _place(assets, room, "Bookcase_Filled", (1.30, 3.65, 0.0), 0.0)
    _place(assets, room, "Bust_Sculpture", (-1.30, 3.65, 2.209), 0.0)
    _place(assets, room, "Trophy_Cup", (1.30, 3.65, 2.209), 0.0)

    # Executive desk facing south (180 deg) + Desk armchair behind it
    _place(assets, room, "Desk_Pedestal", (0.0, 2.15, 0.0), 180.0)
    _place(assets, room, "Chair_Arms", (0.0, 2.95, 0.0), 0.0)
    _place(assets, room, "Desk_Lamp", (-0.68, 2.16, 0.8455), 0.0)
    _place(assets, room, "Photo_Frame", (-0.34, 2.38, 0.8455), 180.0)
    _place(assets, room, "Writing_Set", (0.0, 2.02, 0.8455), 180.0)
    _place(assets, room, "Paper_Letter", (0.28, 1.88, 0.8455), 172.0)
    _place(assets, room, "Telephone", (0.64, 2.00, 0.8455), 180.0)
    _place(assets, room, "Book_Stack", (0.66, 2.39, 0.8455), -10.0)

    # ------------------------------------------------------------------
    # CENTER BATTLE MAP TABLE (STRICTLY PRESERVED!)
    # ------------------------------------------------------------------
    _place(assets, room, "Meeting_Table", (0.0, 0.42, 0.0), 90.0)
    for x in (-0.95, 0.95):
        for y in (-0.18, 0.98):
            _place(assets, room, "Chair_Red", (x, y, 0.0), 90.0 if x < 0 else -90.0)
    _place(assets, room, "Chess_Set", (0.0, -0.05, 0.78), 0.0)
    _place(assets, room, "Book_Open", (0.0, 1.02, 0.78), 90.0)

    # Rugs laid cleanly with zero overlap (z=0.0)
    _place(assets, room, "Rug_Large", (0.0, 2.55, 0.0), 0.0)
    _place(assets, room, "Rug_Runner", (-1.18, 0.40, 0.0), 0.0)
    _place(assets, room, "Rug_Runner", (1.18, 0.40, 0.0), 0.0)

    # ------------------------------------------------------------------
    # South lounge zone (cleanly separated from walls, rugs & each other)
    # ------------------------------------------------------------------
    _place(assets, room, "Rug_Large", (-0.55, -2.35, 0.0), 0.0)
    _place(assets, room, "Sofa_ThreeSeat", (-0.55, -3.40, 0.0), 180.0)
    _place(assets, room, "Display_Cabinet", (-2.38, -3.65, 0.0), 180.0)
    _place(assets, room, "Armchair_Leather", (1.28, -3.12, 0.0), -138.0)
    _place(assets, room, "Coffee_Table", (-0.55, -2.30, 0.0), 0.0)
    _place(assets, room, "Candelabra", (-0.88, -2.36, 0.43), 12.0)
    _place(assets, room, "Newspaper", (-0.18, -2.20, 0.43), -8.0)
    for lx, ly in ((-0.50, -2.36), (-0.70, -2.08)):
        _place(assets, room, "Lace_Doily", (lx, ly, 0.43), 0.0)
        _place(assets, room, "Teacup_Saucer", (lx, ly, 0.433), 25.0)

    # Tea trolley parked cleanly between lounge sofa & armchair
    _place(assets, room, "Tea_Trolley", (0.78, -1.78, 0.0), 90.0)
    _place(assets, room, "Serving_Tray", (0.78, -1.86, 0.778), 90.0)
    _place(assets, room, "Teapot", (0.78, -1.94, 0.794), 20.0)
    _place(assets, room, "Sugar_Bowl", (0.78, -1.74, 0.794), 0.0)
    _place(assets, room, "Vase_Ceramic", (0.78, -1.48, 0.778), 0.0)
    _place(assets, room, "Rose_Bouquet", (0.78, -1.48, 1.078), 0.0)

    # Side table & palm cleanly separated in SE corner
    _place(assets, room, "Side_Table", (2.42, -3.48, 0.0), 0.0)
    _place(assets, room, "Vase_Ceramic", (2.42, -3.48, 0.63), 0.0)
    # Keep Plant_Palm clear of Armchair_Leather & Wall_Panel
    _place(assets, room, "Plant_Palm", (2.28, -2.02, 0.0), 15.0, scale=0.80)

    # East wall sideboard (back clear of x=2.928)
    _place(assets, room, "Sideboard", (2.63, 1.62, 0.0), -90.0)
    _place(assets, room, "Table_Lamp", (2.61, 1.10, 0.92), 0.0)
    _place(assets, room, "Photo_Frame", (2.62, 1.62, 0.92), -90.0)
    _place(assets, room, "Bird_Sculpture", (2.61, 2.14, 0.92), -90.0)

    # West wall small cabinet, gramophone, globe, clock & plant stand
    _place(assets, room, "Small_Cabinet", (-2.63, -0.05, 0.0), 90.0)
    _place(assets, room, "Gramophone", (-2.62, -0.05, 0.82), 90.0)
    _place(assets, room, "Globe_Stand", (-1.86, 0.92, 0.0), 15.0)
    _place(assets, room, "Wall_Clock", (-2.99, -0.05, 1.78), 90.0)
    _place(assets, room, "Plant_Stand", (-2.12, -1.10, 0.0), 0.0)
    _place(assets, room, "Plant_Croton", (-2.12, -1.10, 0.70), 25.0, scale=0.62)

    # NE corner broadleaf plant cleanly separated from bookcase & east wall & sideboard
    _place(assets, room, "Plant_Broadleaf", (2.46, 3.00, 0.0), -20.0, scale=0.72)

    # Framed oil paintings mounted cleanly flush to walls (backing at local y=0.02 -> place 0.02m in front of wall!)
    _place(assets, room, "Picture_Landscape", (2.97, 1.56, 1.65), -90.0)
    _place(assets, room, "Picture_Portrait", (2.97, 2.66, 1.62), -90.0)
    _place(assets, room, "Picture_Landscape", (-0.55, -3.97, 1.76), 180.0)
    _place(assets, room, "Picture_Portrait", (0.58, -3.97, 1.72), 180.0)

    # Wall sconces clear of door frame, paintings & bookcases
    _place(assets, room, "Wall_Sconce", (2.99, 0.25, 2.02), -90.0)
    _place(assets, room, "Wall_Sconce", (2.99, 3.38, 2.02), -90.0)

    # Chandelier hanging from ceiling coffer center (top z=1.12 -> 2.48+1.12=3.60 exact flush!)
    _place(assets, room, "Chandelier", (0.0, 0.42, 2.48), 0.0)

    # Soft studio lighting inside Blender preview scene
    for y in (-2.0, 2.0):
        _add_area(scene, f"Window daylight {y}", (-2.35, y, 2.35), (0.3, y, 0.9), 260.0, (0.82, 0.90, 1.0), 1.6)
    _add_area(scene, "Chandelier warm fill", (0.0, 0.42, 2.45), (0.0, 0.42, 0.0), 160.0, (1.0, 0.84, 0.62), 2.4)
    _add_area(scene, "South lounge fill", (1.6, -3.2, 2.6), (-0.5, -2.5, 0.9), 85.0, (1.0, 0.89, 0.75), 2.0)
    _add_camera(scene, "Study overview", (2.42, -3.55, 2.28), (-0.25, 1.15, 1.28), lens=23.0)


def _build_catalogue_scene(assets: dict[str, bpy.types.Collection]) -> bpy.types.Scene:
    sc = bpy.data.scenes.new("02 Asset Catalogue")
    _setup_scene(sc, (0.20, 0.22, 0.25), 0.65)
    col = bpy.data.collections.new("All individual modules")
    sc.collection.children.link(col)
    for i, (name, asset_col) in enumerate(sorted(assets.items())):
        x = (i % 8) * 3.4
        y = (i // 8) * 3.8
        cat = asset_col["category"]
        small = cat in ("Objects", "Pictures", "Textiles") and name not in (
            "Rug_Large", "Rug_Runner", "Globe_Stand", "Wall_Clock", "Picture_Landscape", "Picture_Portrait"
        )
        _place(assets, col, name, (x, y, 0.0), scale=2.5 if small else 1.0)
    _add_area(sc, "Cat key", (10, -8, 18), (12, 14, 0), 4200, (1.0, 0.90, 0.78), 12)
    _add_camera(sc, "Catalogue overview", (26, -28, 44), (12, 16, 0), ortho=46)
    return sc


def _build_detail_scene(assets: dict[str, bpy.types.Collection]) -> bpy.types.Scene:
    sc = bpy.data.scenes.new("03 Furniture Detail")
    _setup_scene(sc, (0.22, 0.24, 0.28), 0.45)
    col = bpy.data.collections.new("Detail display")
    sc.collection.children.link(col)
    layout = [
        ("Desk_Pedestal", (-1.35, 0.0, 0.0), 0.0),
        ("Desk_Lamp", (-1.88, 0.0, 0.845), 0.0),
        ("Telephone", (-0.82, 0.0, 0.845), 0.0),
        ("Book_Open", (-1.35, -0.08, 0.845), 0.0),
        ("Chair_Arms", (-1.35, 0.85, 0.0), 180.0),
        ("Sofa_ThreeSeat", (1.45, 0.55, 0.0), 0.0),
        ("Coffee_Table", (1.45, -0.68, 0.0), 0.0),
        ("Teacup_Saucer", (1.68, -0.68, 0.43), 0.0),
        ("Candelabra", (1.18, -0.68, 0.43), 0.0),
        ("Plant_Palm", (2.85, 0.85, 0.0), 0.0),
        ("Rug_Large", (1.45, -0.10, 0.0), 0.0),
    ]
    for name, loc, rot in layout:
        _place(assets, col, name, loc, rot)
    _add_area(sc, "Detail key", (-3, -4, 6), (0, 0, 0.6), 1100, (1.0, 0.90, 0.76), 5)
    _add_area(sc, "Detail fill", (4, 2, 5), (0, 0, 1.0), 750, (0.76, 0.86, 1.0), 4)
    _add_camera(sc, "Furniture camera", (5.5, -8.5, 4.8), (0.2, 0.0, 0.75), ortho=7.2)
    return sc


def main() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    main_scene = bpy.context.scene
    main_scene.name = "01 Furnished Study"
    _setup_scene(main_scene)

    mats, _specs = build_materials()
    assets: dict[str, bpy.types.Collection] = {}
    assets.update(build_all_arch(mats))
    assets.update(build_all_furniture(mats))
    assets.update(build_all_lighting(mats))
    assets.update(build_all_props(mats))

    assert len(assets) == 73, f"Expected 73 assets, got {len(assets)}: {sorted(assets.keys())}"

    _assemble_room(main_scene, assets)
    _build_catalogue_scene(assets)
    _build_detail_scene(assets)

    # Record manifest metadata
    bpy.context.view_layer.update()
    records = []
    for name in sorted(assets.keys()):
        col = assets[name]
        pts = [o.matrix_world @ Vector(c) for o in col.objects if o.type == "MESH" for c in o.bound_box]
        tris = sum(len(p.vertices) - 2 for o in col.objects if o.type == "MESH" for p in o.data.polygons)
        records.append({
            "name": name,
            "category": col["category"],
            "parts": len(col.objects),
            "triangles": tris,
            "mesh_bounds_m": [
                [round(min(p[j] for p in pts), 4) for j in range(3)],
                [round(max(p[j] for p in pts), 4) for j in range(3)],
            ] if pts else None,
        })
    MANIFEST_OUT.parent.mkdir(parents=True, exist_ok=True)
    MANIFEST_OUT.write_text(json.dumps({
        "asset_count": len(records),
        "room_dimensions_m": [6, 8, 3.6],
        "generator": "Tools/Blender/GrandStudyV2/build_study.py",
        "assets": records,
    }, indent=2))

    # Pack all textures into the master .blend so it is completely self-contained
    bpy.ops.file.pack_all()
    bpy.context.window.scene = main_scene
    bpy.context.preferences.filepaths.save_version = 0
    OUT_BLEND.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT_BLEND))

    total_tris = sum(r["triangles"] for r in records)
    print(f"SAVED {OUT_BLEND} assets={len(records)} unique_tris={total_tris}", flush=True)


if __name__ == "__main__":
    main()
