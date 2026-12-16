# 3D素材ガイド

建物・街の小物・書斎の仕様と制作手順をまとめる。国家シーンの街は新モデル（CityV2）を使い、配置と施設モデルは [城壁都市](../Country/城壁都市.md) で扱う。旧モデル（City）は素材一覧シーンと新旧の比較に使う。街のモデルは道・小物まで全面的に作り直し、CityV2とCityを置き換える。基準は [街モデルの制作指針](街モデルの制作指針.md)。

| 調べたいこと | 文書 |
| --- | --- |
| 街のモデルを作り直すときの基準 | [街モデルの制作指針](街モデルの制作指針.md) |
| 旧モデルの建物の種類、原本 | [建物モデル一覧](建物モデル一覧.md) |
| 旧モデルの街素材の書き出し・取り込み、道路・小物・植栽 | [街素材](街素材.md) |
| 旧モデルの学校3種×Lv1〜5 | [学校](学校.md) |
| 旧モデルの大型王城 | [王城](王城.md) |
| 書斎・応接室の73部品とUnity取り込み | [書斎](書斎.md) |

## 素材の置き場

- 作り直し中の街の見本: 原本 `Art/Town/`、Unity用 `Assets/Models/Kingdom/Town/`、生成 `Tools/Blender/Town/`、記録 `Records/Town/`
- 編集用原本: `ArtSource/Blender/Kingdom/`（旧モデル）、`Art/RoleFacilities/`・`Art/CityV2Quality/`・`Art/CountryLayout/`（新モデルと街の配置）、`ArtSource/Blender/GrandStudy/`、`ArtSource/Blender/Environment/`
- 制作・検証スクリプト: [Tools/Blender](../../Tools/Blender/README.md)、`Tools/World/`
- Unity用モデル: `Assets/Models/Kingdom/CityV2/`（新）、`Assets/Models/Kingdom/City/`（旧）、`Assets/Models/GrandStudy/`
- Unity用Prefab: `Assets/Prefabs/Kingdom/CityV2/`（新）、`Assets/Prefabs/Kingdom/City/`（旧）、`Assets/Prefabs/GrandStudy/`

原点・正面・接地・縮尺を維持し、形状を変えたときは原本とUnity出力の両方を更新する。共有素材の変更後は利用先も確認する。

ゲーム用の正式な素材と `.meta`、編集用原本、再生成コード、取り込みに必要な生成記録はGit管理する。`Artifacts/` の中間FBX・ベイク画像、`ArtSource/Exports/` の書き出しコピー、HTML試作の `dist/` はローカルの再生成可能な出力として扱う。取得直後に再取り込みするときは、先に対応するBlender生成処理を実行する。

## 生成・検証記録

機械が読み書きするJSONは `Records/` にまとめる。素材ごとの説明は上表の文書へ追記し、生成処理は記録だけを更新する。

AIの確認用画像・UI状態ダンプ・MCP応答・差分・シーン退避は `Artifacts/` に出力し、確認後に削除する。確認結果と再現手順を既存の文書へ残し、取り込みに使うJSONは保持する。

- `Records/City/`・`Catalog/`: 街素材の書き出し、素材一覧シーンの検証。
- `Records/Schools/`・`Castle/`・`GrandStudy/`: 素材ごとの生成、FBX書き出し、Unity取り込みの記録。学校と書斎はBlender側・Unity側を同じ場所に置く。
- その他の素材別フォルダ: 教会・鍛冶屋、植栽、道路・小物、各建築セットの生成・検証記録。`AdditionalImports/`は教会・鍛冶屋・植栽の取り込み用一覧。

検証記録は各制作時点の結果。最新の検証状況は、記録の対象モデル・原本と現在の素材を照合して判断する。
