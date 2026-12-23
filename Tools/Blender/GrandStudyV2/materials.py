"""Blender 5.0 PBR material builder for GrandStudyV2.

All textures follow:
  - BaseColor: sRGB
  - Normal / Mask (URP MetallicSmoothness: R=Metallic, A=Smoothness): Non-Color
Returns (materials_dict, material_specs_dict) so export_unity.py writes exact
URP Lit metadata into unity_export_manifest.json.
"""
from __future__ import annotations

from pathlib import Path
import bpy

ROOT = Path(__file__).resolve().parents[3]
TEX_DIR = ROOT / "Assets/Models/GrandStudy/Textures"

# Each entry:
#   base_texture, normal_texture, mask_texture (relative stems under Assets/Models/GrandStudy/Textures/)
#   base_color (fallback or tint), metallic, roughness, alpha, normal_scale
#   wrap ("repeat" | "clamp"), alpha_clip, transparent, double_sided
MATERIAL_SPECS: dict[str, dict] = {
    "FloorOak": dict(stem="floor_oak", color=(1, 1, 1, 1), metal=0.0, rough=0.48, nscale=1.1, wrap="repeat"),
    "Walnut": dict(stem="walnut", color=(1, 1, 1, 1), metal=0.0, rough=0.34, nscale=0.85, wrap="repeat"),
    "DarkWood": dict(stem="dark_wood", color=(1, 1, 1, 1), metal=0.0, rough=0.38, nscale=0.85, wrap="repeat"),
    "Wallpaper": dict(stem="wallpaper_damask", color=(1, 1, 1, 1), metal=0.0, rough=0.86, nscale=0.75, wrap="repeat"),
    "Plaster": dict(stem="plaster", color=(1, 1, 1, 1), metal=0.0, rough=0.86, nscale=0.7, wrap="repeat"),
    "Leather": dict(stem="leather", color=(1, 1, 1, 1), metal=0.0, rough=0.42, nscale=0.95, wrap="repeat"),
    "BackLeather": dict(stem="back_leather", color=(1, 1, 1, 1), metal=0.0, rough=0.54, nscale=0.9, wrap="repeat"),
    "RedVelvet": dict(stem="red_velvet", color=(1, 1, 1, 1), metal=0.0, rough=0.78, nscale=0.85, wrap="repeat"),
    "CurtainBlue": dict(stem="curtain_blue", color=(1, 1, 1, 1), metal=0.0, rough=0.80, nscale=0.9, wrap="repeat"),
    "SheerLace": dict(stem="sheer_lace", color=(1, 1, 1, 1), metal=0.0, rough=0.85, nscale=0.6, wrap="repeat",
                      transparent=True, double_sided=True, has_mask=False),
    "ShadeLinen": dict(stem="shade_linen", color=(1, 1, 1, 1), metal=0.0, rough=0.82, nscale=0.9, wrap="repeat",
                       double_sided=True),
    "StainedGlass": dict(stem="stained_glass", color=(1, 1, 1, 1), metal=0.0, rough=0.26, nscale=1.0, wrap="repeat",
                         double_sided=True),
    "Brocade": dict(stem="brocade_cushion", color=(1, 1, 1, 1), metal=0.0, rough=0.72, nscale=1.0, wrap="repeat"),
    "Piping": dict(stem="leather", color=(0.55, 0.42, 0.25, 1), metal=0.0, rough=0.52, nscale=0.6, wrap="repeat"),
    "Brass": dict(stem="brass", color=(1, 1, 1, 1), metal=0.88, rough=0.30, nscale=0.5, wrap="repeat"),
    "AgedBronze": dict(stem="aged_bronze", color=(1, 1, 1, 1), metal=0.82, rough=0.42, nscale=0.6, wrap="repeat"),
    "Marble": dict(stem="marble", color=(1, 1, 1, 1), metal=0.0, rough=0.30, nscale=0.5, wrap="repeat"),
    "Porcelain": dict(stem="porcelain", color=(1, 1, 1, 1), metal=0.0, rough=0.18, nscale=0.5, wrap="repeat"),
    "Soil": dict(stem="soil", color=(1, 1, 1, 1), metal=0.0, rough=0.92, nscale=1.1, wrap="repeat"),
    "BooksAtlas": dict(stem="books_atlas", color=(1, 1, 1, 1), metal=0.0, rough=0.64, nscale=1.0, wrap="clamp"),
    "RugLarge": dict(stem="rug_large", color=(1, 1, 1, 1), metal=0.0, rough=0.90, nscale=1.0, wrap="clamp"),
    "RugRunner": dict(stem="rug_runner", color=(1, 1, 1, 1), metal=0.0, rough=0.90, nscale=1.0, wrap="clamp"),
    "LaceDoily": dict(stem="lace_doily", color=(1, 1, 1, 1), metal=0.0, rough=0.86, nscale=0.8, wrap="clamp",
                      alpha_clip=True, double_sided=True, has_mask=False),
    "GlobeMap": dict(stem="globe_map", color=(1, 1, 1, 1), metal=0.0, rough=0.32, nscale=0.6, wrap="repeat"),
    "ChessBoard": dict(stem="chess_board", color=(1, 1, 1, 1), metal=0.0, rough=0.26, nscale=0.8, wrap="clamp"),
    "ClockFace": dict(stem="clock_face", color=(1, 1, 1, 1), metal=0.0, rough=0.28, nscale=0.5, wrap="clamp"),
    "PhoneDial": dict(stem="phone_dial", color=(1, 1, 1, 1), metal=0.0, rough=0.30, nscale=0.8, wrap="clamp"),
    "RecordDisc": dict(stem="record_disc", color=(1, 1, 1, 1), metal=0.0, rough=0.22, nscale=0.9, wrap="clamp"),
    "BookOpenPage": dict(stem="book_open_page", color=(1, 1, 1, 1), metal=0.0, rough=0.88, nscale=0.6, wrap="clamp"),
    "Newspaper": dict(stem="newspaper", color=(1, 1, 1, 1), metal=0.0, rough=0.90, nscale=0.5, wrap="clamp"),
    "Letter": dict(stem="letter", color=(1, 1, 1, 1), metal=0.0, rough=0.88, nscale=0.7, wrap="clamp"),
    "LeafFicus": dict(stem="leaf_ficus", color=(1, 1, 1, 1), metal=0.0, rough=0.38, nscale=1.0, wrap="clamp"),
    "LeafCroton": dict(stem="leaf_croton", color=(1, 1, 1, 1), metal=0.0, rough=0.40, nscale=1.0, wrap="clamp"),
    "LeafPalm": dict(stem="leaf_palm", color=(1, 1, 1, 1), metal=0.0, rough=0.42, nscale=0.9, wrap="clamp"),
    "RosePetal": dict(stem="rose_petal", color=(1, 1, 1, 1), metal=0.0, rough=0.62, nscale=0.7, wrap="clamp"),
    "PlantBark": dict(stem="dark_wood", color=(0.82, 0.72, 0.58, 1), metal=0.0, rough=0.82, nscale=1.0, wrap="repeat"),
    "FrameGilt": dict(stem="picture_frame_gilt", color=(1, 1, 1, 1), metal=0.0, rough=0.34, nscale=1.0, wrap="repeat"),
    "PaintingLandscape": dict(base_only="landscape.png", color=(1, 1, 1, 1), metal=0.0, rough=0.42, wrap="clamp"),
    "PaintingPortrait": dict(base_only="portrait.png", color=(1, 1, 1, 1), metal=0.0, rough=0.42, wrap="clamp"),
    # Solid accent materials (small pieces)
    "BlackMetal": dict(color=(0.03, 0.032, 0.035, 1), metal=0.55, rough=0.36),
    "CreamPiece": dict(color=(0.86, 0.80, 0.66, 1), metal=0.0, rough=0.28),
    "WaxCandle": dict(color=(0.90, 0.85, 0.72, 1), metal=0.0, rough=0.52),
    "Crystal": dict(color=(0.92, 0.95, 0.98, 1), metal=0.0, rough=0.08, alpha=0.55, transparent=True, double_sided=True),
    "WindowGlass": dict(color=(0.74, 0.83, 0.86, 1), metal=0.0, rough=0.08, alpha=0.14, transparent=True, double_sided=True),
    "InkDark": dict(color=(0.05, 0.038, 0.03, 1), metal=0.0, rough=0.88),
    "PlanterIvory": dict(stem="marble", color=(0.94, 0.91, 0.84, 1), metal=0.0, rough=0.24, nscale=0.35, wrap="repeat"),
    "DeepGreenStem": dict(color=(0.045, 0.14, 0.038, 1), metal=0.0, rough=0.52),
    "PorcelainPlain": dict(color=(0.90, 0.88, 0.82, 1), metal=0.0, rough=0.18),
    "BrassDark": dict(stem="aged_bronze", color=(0.95, 0.84, 0.64, 1), metal=0.86, rough=0.34, nscale=0.5, wrap="repeat"),
}


def _load_image(filename: str, non_color: bool = False) -> bpy.types.Image:
    path = TEX_DIR / filename
    if not path.is_file():
        raise FileNotFoundError(f"Missing texture: {path}")
    img = bpy.data.images.load(str(path), check_existing=True)
    img.colorspace_settings.name = "Non-Color" if non_color else "sRGB"
    return img


def build_materials() -> tuple[dict[str, bpy.types.Material], dict[str, dict]]:
    mats: dict[str, bpy.types.Material] = {}
    export_specs: dict[str, dict] = {}
    for name, spec in MATERIAL_SPECS.items():
        mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        mat.use_nodes = True
        nodes = mat.node_tree.nodes
        links = mat.node_tree.links
        nodes.clear()
        out = nodes.new("ShaderNodeOutputMaterial")
        bsdf = nodes.new("ShaderNodeBsdfPrincipled")
        links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

        col = spec.get("color", (1.0, 1.0, 1.0, 1.0))
        bsdf.inputs["Base Color"].default_value = col
        bsdf.inputs["Metallic"].default_value = float(spec.get("metal", 0.0))
        bsdf.inputs["Roughness"].default_value = float(spec.get("rough", 0.5))
        alpha_val = float(spec.get("alpha", col[3] if len(col) > 3 else 1.0))
        bsdf.inputs["Alpha"].default_value = alpha_val
        mat.diffuse_color = (col[0], col[1], col[2], alpha_val)

        exp = {
            "name": name,
            "base_color": [float(col[0]), float(col[1]), float(col[2]), float(alpha_val)],
            "metallic": float(spec.get("metal", 0.0)),
            "roughness": float(spec.get("rough", 0.5)),
            "alpha": float(alpha_val),
            "normal_scale": float(spec.get("nscale", 1.0)),
            "wrap": spec.get("wrap", "repeat"),
            "alpha_clip": bool(spec.get("alpha_clip", False)),
            "transparent": bool(spec.get("transparent", False)),
            "double_sided": bool(spec.get("double_sided", False)),
        }

        stem = spec.get("stem")
        base_only = spec.get("base_only")
        wrap_ext = "EXTEND" if exp["wrap"] == "clamp" else "REPEAT"

        base_file = f"{stem}_base.png" if stem else base_only
        if base_file:
            tex = nodes.new("ShaderNodeTexImage")
            tex.image = _load_image(base_file, non_color=False)
            tex.extension = wrap_ext
            exp["base_texture"] = f"Assets/Models/GrandStudy/Textures/{base_file}"
            if col[:3] != (1, 1, 1):
                mix = nodes.new("ShaderNodeMix")
                mix.data_type = "RGBA"
                mix.blend_type = "MULTIPLY"
                mix.inputs["Factor"].default_value = 1.0
                mix.inputs[7].default_value = (col[0], col[1], col[2], 1.0)
                links.new(tex.outputs["Color"], mix.inputs[6])
                links.new(mix.outputs[2], bsdf.inputs["Base Color"])
            else:
                links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
            if exp["alpha_clip"] or exp["transparent"]:
                links.new(tex.outputs["Alpha"], bsdf.inputs["Alpha"])

        if stem:
            normal_file = f"{stem}_normal.png"
            if (TEX_DIR / normal_file).is_file():
                ntex = nodes.new("ShaderNodeTexImage")
                ntex.image = _load_image(normal_file, non_color=True)
                ntex.extension = wrap_ext
                nmap = nodes.new("ShaderNodeNormalMap")
                nmap.inputs["Strength"].default_value = exp["normal_scale"]
                links.new(ntex.outputs["Color"], nmap.inputs["Color"])
                links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
                exp["normal_texture"] = f"Assets/Models/GrandStudy/Textures/{normal_file}"

            if spec.get("has_mask", True):
                mask_file = f"{stem}_mask.png"
                if (TEX_DIR / mask_file).is_file():
                    mtex = nodes.new("ShaderNodeTexImage")
                    mtex.image = _load_image(mask_file, non_color=True)
                    mtex.extension = wrap_ext
                    sep = nodes.new("ShaderNodeSeparateColor")
                    links.new(mtex.outputs["Color"], sep.inputs["Color"])
                    links.new(sep.outputs["Red"], bsdf.inputs["Metallic"])
                    inv = nodes.new("ShaderNodeMath")
                    inv.operation = "SUBTRACT"
                    inv.inputs[0].default_value = 1.0
                    links.new(mtex.outputs["Alpha"], inv.inputs[1])
                    links.new(inv.outputs["Value"], bsdf.inputs["Roughness"])
                    exp["mask_texture"] = f"Assets/Models/GrandStudy/Textures/{mask_file}"

        if exp["transparent"]:
            mat.blend_method = "BLEND" if hasattr(mat, "blend_method") else "HASHED"
            bsdf.inputs["Transmission Weight"].default_value = 0.0
            bsdf.inputs["Specular IOR Level"].default_value = 0.25
        mats[name] = mat
        export_specs[name] = exp
    return mats, export_specs
