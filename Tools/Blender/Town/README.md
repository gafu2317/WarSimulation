# 街モデルの見本

制作基準は `docs/Art/街モデルの制作指針.md`。既存の街モデル・テクスチャを使わずに生成する、承認前の見本15点。

## ファイル

- `Art/Town/<モデル名>.blend`：原本15点。使用する画像を同梱し、外部画像への参照も `Textures/` からの相対パスで残す。照明・カメラ・人型・確認用地面は含めない。
- `Art/Town/Textures/`：画像生成の原本 `*Source.png`、共用1024角PNG16種、対応する日本語の `.prompt.txt`、全指示文の `GenerationPrompts.json`、規格化記録の `TextureProcessing.json`。
- `Assets/Models/Kingdom/Town/<モデル名>.fbx`：Unityに渡す15点。`Textures/` に共用PNG16種を置く。既存のシーン・プレハブ・マテリアルは変更しない。
- `Records/Town/samples.json`：実測寸法・敷地寸法・三角形数・材質・原点・接地・目印・幾何形状のハッシュ・FBX読み戻しの検査結果。
- `Records/Town/Inspection.md`：画像確認、再現手順、残る検収。
- `Records/Town/files.json`：納品ファイルの一覧とハッシュ。
- `Artifacts/TownSamples/<モデル名>/<モデル名>{Front,Angle,Top}.png`：各1024角の三方向画像。2m・約2.3頭身の比較用人型を配置する。
- `Artifacts/TownSamples/TownCorner.png`：全見本を配置した2532×1170画像。見下ろし41度・垂直画角40度の透視カメラ、距離70m。
- `Artifacts/TownSamples/{TownInitial,TownCloseA,TownCloseB}.png`：同じカメラ条件による距離130m・35m・35mの画像。街角と合わせて4枚を2532×1170で保存する。
- `Records/Town/cameras.json`：各街角画像のカメラ条件。
- `Artifacts/TownSamples/{Buildings,Roads,Props}Review.png`：三方向画像の一覧。

モデル名は `HouseSmall`、`HouseSmallB`、`HouseMedium`、`HouseMediumB`、`Tavern`、`Observatory`、`MainStreet`、`Alley`、`Curb`、`StreetLamp`、`Bench`、`Barrel`、`Crate`、`FruitStall`、`StreetTree`。

## 再生成

Blender 5.0、通常のPython側にPillowとNumPyを使う。詳細メッシュ検査は既存の `.agents/skills/warsim-blender/scripts/qa_check.py` を利用する。すべてリポジトリのルートから実行する。Unity Editorは使用しない。

```sh
python3 Tools/Blender/Town/prepare_textures.py
sh Tools/Blender/run_background.sh --factory-startup --disable-autoexec --python-exit-code 1 --python Tools/Blender/Town/build_samples.py
sh Tools/Blender/run_background.sh --factory-startup --disable-autoexec --python-exit-code 1 --python Tools/Blender/Town/validate_town.py
sh Tools/Blender/run_background.sh --factory-startup --disable-autoexec --python-exit-code 1 --python Tools/Blender/Town/render_samples.py
sh Tools/Blender/run_background.sh --factory-startup --disable-autoexec --python-exit-code 1 --python Tools/Blender/Town/render_samples.py -- --overview
python3 Tools/Blender/Town/make_review_sheet.py
```

生成画像は入力として保存してある。再生成時に画像生成サービスを呼ばず、同じ入力から同じ模型を組み立てる。1024角への縮小と16画素幅の繰り返し境界の整合を機械処理し、画像生成の原本は変更しない。

一部の模型だけを再生成・撮影するときは `-- --only HouseSmall Tavern` のように指定する。`validate_town.py -- --quick` は詳細メッシュ検査だけを省く。通常の検収では省略しない。

## スクリプトの分担

| ファイル | 役割 |
| --- | --- |
| `specs.py` | 寸法・敷地・上限・出力先 |
| `materials.py` | 共用画像・つやを抑えた材質 |
| `mesh.py` | 座標変換・面取り・曲面・UV・材質ごとの集約 |
| `parts.py` | 扉・窓・壁・屋根・梁・家具の共通部品 |
| `buildings.py` | 住宅2型・酒場・天文台の組み立て |
| `props.py` | 道・縁石・小物6点の組み立て |
| `build_samples.py` | 原本保存・FBX出力 |
| `prepare_textures.py` | 生成画像の規格化・Unity用PNGの複製 |
| `validate_town.py` | 寸法・上限・名前・UV・法線・浮き・面の競合・FBX読み戻し |
| `render_samples.py` | 比較用人型・三方向・街角の撮影 |
| `make_review_sheet.py` | 目視用の一覧画像 |

## 座標と組み立て

組み立てコードは1単位1m、X右・Y上・入口-Z。Blenderには `(x,-z,y)` で格納する。FBXは指定の `axis_forward='-Z'`、`axis_up='Y'`、単位適用・空間変換の焼き込み・FACE法線・アニメーションなし・STRIPパスで書き出す。読み戻して原本の実寸・三角形数・マーカーの位置・画像参照を検査する。

すべて敷地中心の地面を親の原点とする。住宅の敷地は8×8m・8×10m、施設は20×20m。屋根の軒や面取りも敷地内に収める。建物には `Entrance` と `Sign` を置く。住宅の `Sign` は役割看板ではなく屋根中央の配置用基準点とした。

2階建ては2階を四方へ0.4m張り出し、暗い木組みを付け、棟をX方向へ向ける。平屋は棟をZ方向へ向ける。色違いは `specs.py` の `wall_material` と `roof_material` だけで選び、同じ組み立て関数から書き出す。

| 型 | 屋根 | 壁 |
| --- | --- | --- |
| HouseSmall | 赤茶 | クリーム |
| HouseSmallB | 青灰 | 淡い黄土 |
| HouseMedium | 茶 | クリーム |
| HouseMediumB | 青灰 | 淡い黄土 |

窓・扉の輪郭は20分割相当のアーチ、樽・塔・ドームなどは16〜32分割。材質単位に集約し、部品名は頂点グループに残す。金属の見た目も非金属・高粗さの塗り色で表す。

道は地形に貼る平面で、厚み0m・底面なし。大通りは12m幅で模様の周期3m、路地は4m幅で周期2m。区画の端でUVの周期を整数回に揃え、並べたときの継ぎ目を防ぐ。正面画像では平面が真横になるため、模様は斜め・真上画像で確認する。

## 今回の見た目

- 大通りは大きな丸い不定形の石、路地は小さな石の扇形敷き。暖かい灰褐色の石と濃い目地を使い、明るい縁石で境界を分ける。
- 酒場の屋根は茶の切妻。木のジョッキは造形を維持し、蜂蜜色はたが・日除け・金具に集める。日除けと蜂蜜色の塗装は同じ `HoneyCanvas` の別UV領域を使うため、6材質に収まる。
- 露店は赤茶と生成りの縞の日除けを奥へ寄せ、18度傾けた陳列台を手前へ出す。赤いりんご・黄色い梨・紫のぶどうは、いずれも天幕の範囲外に置く。
- 街灯は暖色の四角いランタンと小さな角錐の笠、暗く太い柱。
- 街路樹は高さと位置の違う3つの樹冠に、明るい葉と深い葉緑色を割り当てる。

旧 `HoneyRoof` は既存の取り込み済み素材を壊さないよう入力とPNGを残すが、今回の酒場の屋根には使用しない。

## 検収の範囲

Blenderでの数値・メッシュ・画像の確認と、FBXファイルの読み戻しまでを行う。前回版のURP/Litとテクスチャの取り込みは、利用者のUnity画像で確認済み。今回の修正版のUnity表示・端末枠を含む国家画面・Web版の速度は別担当による確認が残る。Blenderの街角画像はカメラの角度・画角・距離を合わせた確認であり、Unityの照明やUIの再現ではない。見本の採用判断は利用者の承認待ち。
