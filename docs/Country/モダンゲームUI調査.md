# 国家UI向けのゲームUI調査

国家画面の部品・配色・使いやすさを検討するときの参考資料と評価観点。現行の形・色・部品は [国家画面のUI](UI.md) を基準にし、この文書を採用済みの仕様として扱わない。

## 特に参考になる資料

| 資料 | 見る箇所 | 国家UIへの検討点 |
| --- | --- | --- |
| [Anno 117：UIチームと視覚設計・公式開発記事](https://www.anno-union.com/devblog-the-user-interface-team-and-a-deeper-dive-into-the-visuals/)（2026年3月17日） | ボタン状態表、共通部品シート | 紺系の下地と控えめな素材感。操作状態を決め、部品を共有する方式が今回の方向性に近い |
| [Anno 117：アイコン制作・公式開発記事](https://www.anno-union.com/devblog-our-icon-production-process/)（2026年3月26日） | 小さな単色記号と、描かれた物体アイコンの使い分け | 設定・再生などの操作記号と、資源・施設の絵アイコンを用途別に設計する |
| [Frostpunk 2：担当デザイナーJakub Galanciakの作品集](https://kugalus.artstation.com/projects/QKDWZB) | モーダル、労働力のツールチップ | 背景の抑え方、見出しと補足の強弱、詳細情報のまとめ方を見る |
| [Anno 1800：建設メニューの実画面](https://interfaceingame.com/screenshots/anno-1800-building-shipyard/) | 下の建設アイコン、右下の費用表示 | 絵で選択対象を示し、名前・費用・操作を関連付ける。掲載画像はPC版の記録で、現在の全機種共通仕様を示すものではない |

## 参考資料から取り入れる考え方

| 一次資料 | 資料が説明していること | 本作で検討すること |
| --- | --- | --- |
| [Anno 117・UIの視覚設計](https://www.anno-union.com/devblog-the-user-interface-team-and-a-deeper-dive-into-the-visuals/) | 世界に馴染む濃青の土台、控えめな布の質感、選択状態へ限定した特別な紫、共通部品の管理 | 地の色、素材、選択の合図を分ける。重要な色を使う範囲と量を決める。濃青・紫そのものを本作へ移すという意味ではない |
| [Xbox Accessibility Guideline 102・Contrast](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/102) | 文字・操作・地図とその背景の明暗差。通常サイズの重要な文字は4.5:1以上、大きな文字と無効状態の文字は3:1以上を推奨。模様のある面は最も差が小さい箇所で測る | 色を単体で選ばず、文字色と載せる面を一組として決める。全ての装飾線やパネルに同じ比率を課すものではない |
| [Xbox Accessibility Guideline 103・Additional channels](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/103) | 色だけで意味を伝えず、文字・記号・形などを組み合わせる | 進行／停止は緑／赤に再生／停止記号を組み合わせる。選択は輪郭や印、不足は不足量と理由でも伝える |
| [IBM Carbon・Color](https://www.carbondesignsystem.com/building-blocks/foundations/color/overview) | 色の値と用途を分け、用途・操作状態に名前を付けて共通管理する | 色の管理方法を参考にする。業務アプリの外形や配色をゲームへ持ち込むものではない |

## 資料から得た考え方

経営ゲームでは、必要な情報を探し回る負担が戦略を考える時間を圧迫する。Anno 1800のUI担当者は、情報・操作・フィードバックを通じて、プレイヤーが戦略に集中できる構造を説明している。この国家UIでも、見つける・比べる・決める・結果を理解する、という一連の行動を評価の単位にする。[Anno 1800・DevBlog: User Interface](https://www.anno-union.com/devblog-user-interface-2/)

見た目の評価には、優先順位とまとまりも必要。明度・大きさ・文字の強弱・近接・余白によって読み順が変わる。軽く目を細めて見る方法も、大きな視覚的まとまりを探す補助になる。可読性そのものの検査とは分ける。[NN/G・Visual Hierarchy](https://www.nngroup.com/articles/visual-hierarchy-ux-definition/)

候補や比較材料をその場で見られると、別画面の数字を覚えて戻る負担を減らせる。兵士・武器・施設を比較する際の画面往復を調べる根拠になる。[NN/G・Recognition and Recall](https://www.nngroup.com/articles/recognition-and-recall/)

情報を段階的に出す設計では、頻繁に必要な要点を最初から示し、専門的な情報を詳細へ置く。毎回必要な判断材料まで詳細に隠すと往復が増えるため、表示量だけでなく利用頻度を基準に分ける。[NN/G・Progressive Disclosure](https://www.nngroup.com/articles/progressive-disclosure/)

ボタンの重要度を表すスタイルと、押下・フォーカス・操作不可・選択といった状態は別の設計事項。押した瞬間の反応と、結果として残る選択状態を区別して調べる。[NN/G・Button States](https://www.nngroup.com/articles/button-states-communicate-interaction/)

ゲーム全体での共通操作、現在地、ラベルと操作対象の対応、状態の説明も評価対象になる。重大な決定では確定前に内容を確認・修正できることが必要で、全ての小さな操作に確認を足す方針にはしない。[XAG 112・UI navigation](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/112)、[XAG 114・UI context](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/114)、[XAG 115・Error messages and destructive actions](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/115)

ゲームの世界観と部品の再利用も独立した評価対象にする。Anno 117の制作例は、控えめな材質、共通の形や装飾の組み合わせによって、全体のまとまりと場面ごとの個性を作っている。本作で装飾量を増やすことを決める資料ではなく、用途・材質・組み合わせの対応を考える参考にする。[Anno 117・UI visuals](https://www.anno-union.com/devblog-the-user-interface-team-and-a-deeper-dive-into-the-visuals/)

## 国家UIへ当てはめる10の観点

上記資料と既存のゲーム仕様から組み立てた観点。

| 観点 | 探す問題 | 国家UIで観察する問い |
| --- | --- | --- |
| 判断に必要な情報 | 数字はあるが、何を選ぶ根拠にすればよいか分からない | 学校の習得対象、兵士の既習得スキル、費用と増額効果を見て選べるか。比較するたびに別画面の数字を覚えて戻っていないか |
| 時間と確定状態 | 今の状態、編集中の案、適用後の状態を取り違える | 今月／来月、訓練予約／開始済み、詳細表示中の兵士／参加者を分けて理解できるか |
| 視覚的な優先順位 | 主操作や重要な変化が補足・装飾に埋もれる | 見出し、候補、判断材料、決定操作の順に目が移るか。枠・アイコン・選択色が全て同じ強さになっていないか |
| 情報のまとまりと余白 | 同じ判断に必要な情報が離れ、無関係な情報が一まとまりに見える | 費用・工期・効果、配分額・最低額・増額効果が対応付くか。頻繁に使う要点と詳細が適切に分かれるか。文字数だけでなく役割と材質に合う内側余白があるか |
| 操作の発見と予測 | 押せる部分や、押した後に起きることが分からない | 詳細表示・切替・確定・解除を見分けられるか。モチーフ付きの画像も操作できるものに見えるか |
| 反応と結果の理解 | 押下反応はあるが、登録・予約・精算が済んだか分からない | 押した直後の反応と、残る人数・状態・日付の変化を確認できるか。操作不可の理由と解決条件が分かるか |
| 毎月の操作負担 | 同じ入力や探索を繰り返す | 26人を探すスクロール、同じ説明の再表示、戻った後の位置の消失などで毎月手間が増えないか |
| 共通操作の学びやすさ | 画面ごとに同じ操作を覚え直す | 育成・遠征・防衛で追加／解除、詳細を開く、戻る、フォーカスの意味が共通か。画面の違いは役割から説明できるか |
| 実表示と入力 | 読める設定でも実際には読みづらい、狙いづらい | 実際の小画面・文字量で判読できるか。指で隣を押さないか。スクロールと選択が混ざらないか。重要な説明がマウスホバーだけになっていないか |
| 世界観とゲームとしての魅力 | 部品は揃っているが、用途や雰囲気が伝わらない | 指令書・旗・看板などの形が役割に合うか。繰り返す素材と場面の個性が両立するか。街・人物・操作より装飾が目立っていないか |

色の追加だけで各問題を解決しようとしない。文字の強弱、配置、輪郭、記号、状態名も合わせて調べる。可読性・色以外の手掛かりの根拠は [XAG 101](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/101)、[XAG 102](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/102)、[XAG 103](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/103)。タッチでのホバーの制約は [Microsoft・旧Windows設計資料](https://learn.microsoft.com/en-us/windows/win32/uxguide/inter-mouse) を参照する。この旧資料は入力の制約だけを参考にし、Windowsの外観やWeb記事の文字サイズ・形状の具体値を、そのままゲームの基準値へ転用しない。

## 問題を見つける実施案

機能の存在に気付けるか、操作場所を見つけられるか、使えるかを順に調べる。最初からタブ名や押すボタンを教えると、発見や探索の問題が隠れるため、まず目的を渡し、必要な場合だけ手掛かりを足す。[NN/G・Stepped User Tasks](https://www.nngroup.com/articles/user-testing-stepped-tasks/)

本作での目的例：

- 次の遠征に必要な兵士を残しながら、誰を訓練に出すか決める。
- 国庫からお金を使わずに、育てたい施設への配分を増やす。
- 月途中に来月の予定を組み、いつ開始・完了するか説明する。
- 遠征メンバーと武器を組み、帰還予定と訓練予約の関係を説明する。

観察記録には、画面往復、探し直し、誤操作、説明を求めた箇所、実行結果の予想と実際の食い違いを残す。所要時間を測るときは情報探索・入力の時間と戦略を考える時間を区別し、速さだけで良し悪しを決めない。ゲームを初めて見る人と、操作を覚えた人の両方で調べる。

評価する状態は通常表示だけでなく、1日／2日以降、資金不足、満員、CP0・訓練・遠征中、長い説明、一覧の末尾、画面の再表示を含める。数値や効果が未確定の箇所では情報の理解と比較を調べ、戦略の正解を採点しない。

目視では全体の視線とまとまり、操作では判断・入力・状態変化を見る。自動検査は文字のあふれ、入力範囲、参照、状態保持などの補助に使う。世界観や魅力、判断しやすさの採用判定を数値検査だけに任せない。
