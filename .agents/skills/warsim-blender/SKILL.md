---
name: warsim-blender
description: WarSimulation の 3D アセットを Blender 5.0 で少トークン・高品質に制作・検証・書き出しする標準スキル。Blender モデリング、.blend / .glb / .fbx 生成、PBR・UV・QA・見た目確認に使う。
---

# WarSimulation Blender 制作スキル（実測最適版）

ベンチマークで効果を確認した **WarSimulation 現行資産への直行ルール** と **機械QA＋軽量4面図コンタクトシート検証** を統合した手順。

## 1. 探索を省く固定パス（旧スクリプトは読まない）
- 旧世代 `Tools/Blender/generate_*.py` や `MedievalCityV2/` は探索しない。
- **Blender 実行は必ずラッパー経由**（macOS Metal 検出クラッシュ対策）:
  ```sh
  sh Tools/Blender/run_background.sh --factory-startup --disable-autoexec --python-exit-code 1 --python <script.py> -- <args>
  ```
- **既存 PBR テクスチャ**: `Assets/Models/Kingdom/CityV2/Textures/<Name>_{BaseColor,Normal}.png`
  主な素材名: `Fieldstone`, `Limestone`, `Plaster`, `Roof_Slate`, `Oak`, `DarkTimber`, `Door_Oak`, `Cobble`, `Iron`, `Brass`, `Water`, `Linen`, `Brick`, `Earth`
- **既存ヘルパー（必要時のみ参照）**:
  - `Tools/Blender/RoleFacilities/ConceptModels/materials.py` の `surface()`（CityV2 テクスチャ対応 PBR 生成）
  - `Tools/Blender/RoleFacilities/mesh.py` の `Model` クラス（X右・Y上・正面-Z → Z-up 自動変換＋実寸UV＋`remove_doubles`）

## 2. コーディング・造形品質ルール（やり直し＆トークン浪費防止）
- **Data API / `bmesh` 優先**: ジオメトリ構築は `bmesh` または `from_pydata`、オブジェクト生成は `bpy.data.objects.new`。`bpy.ops` をループ内で呼ばず、保存・書き出し・必要な一括処理だけに限定する。
- **Blender 5.0+ API 制約**:
  - `bpy.props` への辞書アクセス禁止（属性アクセスを使う）。
  - ノードはローカライズ対策で `type`（`BSDF_PRINCIPLED`, `TEX_IMAGE`, `NORMAL_MAP` 等）で探す。色合成は `ShaderNodeMix`（`data_type='RGBA'`）を使う。
  - レンダーエンジンは `BLENDER_EEVEE` / `CYCLES` / `BLENDER_WORKBENCH`（`BLENDER_EEVEE_NEXT` は廃止済み）。
  - モディファイア適用やオブジェクト削除後の古い Python 参照は触らない。
- **相対パラメータ設計**: 基準寸法（敷地幅・基壇高・壁高・軒高・棟高）を定数化し、全パーツの座標を相対式で計算する（絶対座標のベタ打ち禁止）。
- **構造とゲーム適性**:
  - パーツ接合部は空中に浮かせず `0.01〜0.04m` 確実に重ねるか密着させ、同一平面の重なり（Zファイティング）を避ける。
  - 単調な箱積みにせず、面取り（`bmesh.ops.bevel`）・石積み段差・軒の出・方杖・金具などの二次ディテールを入れる。
  - **ドローコール抑制**: 細かい部品を数百オブジェクトのまま放置せず、**部位またはマテリアル単位で結合して 1 アセットあたり 5〜15 メッシュ程度に集約**する。
  - **クリーン保存**: 底面 `Z = 0.0` 接地、スケール `(1, 1, 1)` 適用済み、法線外向き、全メッシュに有限UVを付与。**プレビュー用の地面・背景・カメラ・ライトは最終 `.blend` / `.glb` に残さない**。
  - **PBR 色空間**: `BaseColor` は `sRGB`、`Normal` / `Roughness` / `Metallic` は必ず `Non-Color`。保存前に `bpy.ops.file.pack_all()` を実行する。

## 3. 省トークン検証ループ（必須ゲート）
試作段階から高解像度 Cycles を何枚も回さない。同梱スクリプトで **数値QA＋1枚の4面図コンタクトシート** を確認する。

1. **機械QA（エラー0が必須）**:
   ```sh
   sh Tools/Blender/run_background.sh --factory-startup --disable-autoexec --python-exit-code 1 \
     <out_dir>/<Asset>.blend --python .agents/skills/warsim-blender/scripts/qa_check.py -- --profile game
   ```
   - `pass: true`、`errors: []`、`ground_z: 0.0` を確認（Zファイティング・浮きパーツ・反転法線・未適用スケール・UV欠落・色空間ミスを自動検出）。
2. **4面図コンタクトシート1枚撮影（0.4秒・画像トークン最小）**:
   ```sh
   sh Tools/Blender/run_background.sh --factory-startup --disable-autoexec --python-exit-code 1 \
     <out_dir>/<Asset>.blend --python .agents/skills/warsim-blender/scripts/review_shots.py -- --mode material --res 384 --out <out_dir>/review_sheet.png
   ```
   - 1枚の画像で正面・側面・上面・斜めを確認し、問題があれば該当箇所のみ局所修正して再実行する。
3. **出力確認**:
   - 最終出力（`.blend` / `.glb` / 必要なら `.fbx`）が存在しサイズ0でないこと、寸法（`ob.dimensions`）・メッシュ数・三角形数を数値で報告する。

※ `scripts/{_bpyx.py,qa_check.py,review_shots.py}` は `EL4CTEO/blender-skills`（MIT License）由来の検証ツールを同梱。
