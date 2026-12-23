# Blender制作スクリプトの扱い

このフォルダは制作用。Unityでモデルを配置・表示するためにPythonを実行する必要はない。完成した模型の原本は `ArtSource/Blender/*.blend` に保存されている。

**当面はPythonを削除・移動・一本化しない。** 22本で約0.30MiBと小さく、生成スクリプト同士がファイル名と相対パスで依存している。まずこの一覧から目的のものを選ぶ。

## ファイルの役割

| 名前 | 用途 |
|---|---|
| `generate_*.py` | 模型・質感・プレビューの生成レシピ |
| `validate_*.py` | 保存済み模型や書き出しの検証。確認レポートを書き出す場合がある |
| `rebuild_rock_bases.py` | 岩の底面を再構成する比較用処理 |
| `trim_rock_bottoms.py` | 岩の下部を切り、接地面を作る比較用処理 |
| `__pycache__/*.pyc` | Pythonの再生成可能なキャッシュ。制作レシピではない |

## 建物の生成入口

| 欲しい素材 | 生成スクリプト |
|---|---|
| 作り直し中の街の見本（住宅・酒場・天文台・道・小物） | `Town/`（手順は `Town/README.md`） |
| 初期デフォルメ版 | `generate_kingdom_buildings.py` |
| リアル寄りの城・民家・3色の城壁 | `generate_realistic_fantasy_buildings.py` |
| 酒場・診療所・衛兵所 | `generate_fantasy_town_facilities.py` |
| カジノ・美術館・闘技場 | `generate_fantasy_culture_facilities.py` |
| 図書館・広場・天文台 | `generate_fantasy_civic_facilities.py` |
| 役割の無い4建物（演芸館・中庭館・舞踏館・仮面のサロン） | `generate_fantasy_nightlife_buildings.py` |
| 道・境界・生活小物34種類 | `generate_fantasy_town_props.py` |
| 環境素材の比較セット | `generate_environment_models.py` |
| 街の木5樹種（`Art/TownTrees/`） | `generate_town_trees.py` |
| 自然な樹木・岩のバリエーション | `generate_natural_tree_variants.py` / `generate_natural_rock_variants.py` |

## 削除すると影響する依存関係

矢印は「左のファイルが右を読み込む」。`generate_` 接頭辞と `.py` 拡張子は省略。

```text
fantasy_town_props ───────────→ fantasy_civic_facilities
fantasy_entertainment_district → fantasy_civic_facilities
fantasy_civic_facilities ─────→ fantasy_culture_facilities
fantasy_culture_facilities ───→ fantasy_town_facilities
fantasy_town_facilities ──────→ realistic_fantasy_buildings
fantasy_nightlife_buildings ──→ realistic_fantasy_buildings
realistic_fantasy_buildings ──→ kingdom_buildings

trim_rock_bottoms.py → rebuild_rock_bases.py → generate_natural_rock_variants.py
```

例えば、初期版の見た目を今後使わなくても `generate_kingdom_buildings.py` は現行の生成処理の土台。削除すると城だけでなく、公共施設や街の小物まで再生成できなくなる。共通部品を別モジュールへ整理することは可能だが、Unityへの移行に必須ではないため今回は行わない。

## 実行前に確認すること

- macOSでバッチ実行する場合は、リポジトリのルートから `sh Tools/Blender/run_background.sh` に Blender の引数を渡す。このスクリプトは Metal の GPU 名を確認してから Blender をバックグラウンドで起動する。Codexでは起動済みのBlenderをMCPで操作できる場合は再利用する。バッチが必要で事前チェックに失敗した場合は、承認付きのローカル実行に切り替える。
- 通常のPythonではなくBlender付属のPython環境で実行する。`bpy` が必要。
- 生成スクリプトはシーンを初期化し、固定パスの原本や出力を上書きする場合がある。編集中のGUI上で不用意に実行しない。
- Blenderでの手修正はレシピには自動反映されない。手修正した原本を残したいときは、再生成前に別名保存する。
- **Unityへ渡すだけなら再生成しない。** 保存済み `.blend` からFBXを取り出す。
- `__pycache__` は削除候補だが、現在の4ファイルはGit追跡中。`.gitignore` への追加だけでは追跡解除にならない。

2026-11-16に、CodexのサンドボックスからBlender 5.0.0を起動した際、Python実行前にMetalの機能検出で `SIGSEGV` が発生した。クラッシュログは `supports_barycentric_whitelist` から `strstr` を呼ぶ箇所を示した。起動前のGPU名の取得はサンドボックス内で失敗し、承認付き実行では成功した。 [Blender 5.0.0のMetal実装](https://github.com/blender/blender/blob/v5.0.0/source/blender/gpu/metal/mtl_backend.mm#L274-L293)

確認にはサンドボックス内で `sh Tools/Blender/run_background.sh --version` を使い、診断メッセージを出して起動前に停止することを確かめた。承認付き実行では同じスクリプトに `--factory-startup --disable-autoexec --python-exit-code 1 --python-expr 'import bpy; assert bpy.app.background'` を渡し、正常終了を確認した。

2026-11-17の街の描画では、水車小屋の補助水面・水路壁を `collection.all_objects` の走査中に削除したため、`Collection_all_objects_next` でBlenderが終了した。`Tools/World/render_country_redesign.py` は一覧を `list(...)` に取り出してから削除する。修正後に街の全景と近景の描画、本番の制作原本を参照した配置ファイルの保存と再読み込みが正常終了した。

採用する素材とUnityへの移行手順は [素材管理ガイド](../../docs/Art/README.md) を参照。
