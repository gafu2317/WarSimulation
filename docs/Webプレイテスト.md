# Webプレイテスト

国家画面を入口に、戦闘画面と往復できるWebGL版をitch.ioで共有する手順。Auto Battleの連戦とは別用途。

国家UIの表示確認はWeb版ではなく既存EditorのDevice Simulatorで行う（[国家UIの入力と表示確認](Country/UI.md#入力と表示確認)）。

## 画面の切り替え

起動シーンは `Country`。歯車の設定画面の「戦闘へ移動」で `GafuTest` の編成画面を開き、編成画面の「国家へ戻る」で戻る。戦闘中・結果画面からは「編成へ戻る」を経由する。設定から開く自由戦闘は国家へ結果を反映しない。

遠征・防衛は登録した編成で直接戦闘を開始し、勝敗・撤退時にCPと耐久を一度だけ消費する。遠征は勝利時だけ領地を獲得し、結果画面の「国へ戻る」で帰還する。戦闘中と帰還後は国家の時計を停止する。

確定した国家の進行はブラウザーの `PlayerPrefs` に保存し、同じブラウザーで再開する（[進行の保存と再開](Country/時間進行.md#進行の保存と再開)）。

## ビルド

Unityメニュー `Tools/War Simulation/Web Playtest/Build WebGL`。出力は `.unity/CombatPlaytestWebGL/`。

- ユーザーが開いた既存EditorをWebGLに切り替えて実行する。AIはEditorを起動・再起動しない。
- Release・Gzip・Decompression Fallbackで出力する。開いているシーンに関係なく、`Country`、`GafuTest`、Build Settingsで有効な残りのシーンの順に収録する。両シーンか有効な戦闘マップが無ければ開始しない。
- 自動化では同じ設定の `CombatPlaytestWebGLPlayer.BuildPlayer()` を呼ぶ。完了ダイアログを開かず `BuildReport` を返す。
- Releaseでは、Editor／Development専用の `CombatBattleEventLogger` を `CombatReleaseSceneProcessor` がビルド用シーンから除去する。保存済みシーンは変更しない。

ビルド中の保存確認で「Don't Save」を選んでも、Countryシーンの保存内容と未保存状態が変わることがある。ビルド前に開いているシーンの未保存状態と保存ファイルのハッシュを記録し、未保存の作業があるまま自動ビルドを始めない。

## itch.io向けの梱包

ビルド成功後、Gzipを展開したUnityデータを128MiBずつの `.bin` へ分割する（itch.ioのHTMLは1ファイル200MBまで）。`Build/PlaytestData.json` が分割ファイルの順序を持ち、生成する `index.html` が結合してUnityへ渡す。圧縮状態のまま分割すると、配信側が先頭ファイルだけへ `Content-Encoding: gzip` を付けて壊すため使わない。フォルダ全体を配布し、分割ファイルやJSONを省略しない。

既存の成果物だけを梱包し直す場合は `Tools/War Simulation/Web Playtest/Package itch.io Files` を使う。同じ成果物に繰り返し実行できる。

梱包したHTMLには表示領域に追従するCSSを加える。960×600の固定指定を上書きしてCanvasを埋め込み領域へ収め、縦に余裕のあるウィンドウでは16：9より狭くならないよう高さを制限して中央へ置く。高さ480px以下または幅600px以下ではUnityのフッターを隠す。国家UIの基準解像度やCanvasScalerはこの都合で変更しない。

ビルド成果物はGitに入れない。

## itch.ioへの更新

更新のみを行う。更新後のブラウザー起動・画面／動作検証・公開状態の追加確認は行わない。配布形式は既存のローダーと128MiB分割を維持する。

ページは `gafu2317/webtest`（HTML）。`index.html` が出力フォルダーの直下にある状態で、プロジェクトルートから次を実行する。

```bash
butler push --assume-yes .unity/CombatPlaytestWebGL gafu2317/webtest:html5
```

`butler` が無い、または未ログインなら、人が `~/.local/bin` へ入れて `butler login` する。ログインはブラウザーでの許可が要るため、エージェントは代行できない。ページの作成とUploadsの `html5` で「This file will be played in the browser」を有効にする設定は初回に人が行った。

## 最新の配布記録

2026-12-23、開発者専用「敵編成を設定」およびテスト戦闘の監査修正（`CombatFlow` ガード・WebGL クリップボード／アップロード改善・16:9 武器グリッド動的列数・`VS` チップ右基準化・欠字補完・文言改善）後のワークスペース状態（基盤コミット `a526719b`）の WebGL Release を `gafu2317/webtest:html5`（前回ビルド `2735317` に対する差分アップロード）へ更新した。`butler push` はアップロード成功（190.61 MiB patch / 全体 237.30 MiB）と配信処理開始を返した（規約により更新後の追加確認は未実施）。配布は19ファイル（`.data.unityweb` なし、最大 134,217,728 bytes）、`Build/PlaytestData.part0.bin`（134,217,728 bytes）・`PlaytestData.part1.bin`（101,204,587 bytes）の128MiB単位2分割（11シーン収録、全11シーンファイルのSHA-256はビルド前後で完全一致、`Country.unity` は `isDirty=False` のまま変化なし）。自動化は MCP for Unity の `execute_code` から `CombatPlaytestWebGLPlayer.BuildPlayer()` を呼び、`Editor-prev.log` の `Build Finished, Result: Success.` と `Uncompressed WebGL data packaged in 128 MiB parts for itch.io.` で完了を確認した。
