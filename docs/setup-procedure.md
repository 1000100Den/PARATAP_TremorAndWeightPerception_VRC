# セットアップ手順書 v0.1.10（ProtoLayoutベース）

対象環境：Unity 2022.3.22f1＋VRC SDK Worlds 3.10.6、PCVR
構成：環境（床・椅子・机・パネル台・鏡・スポーン）は ProtoLayout で生成し、手と箱セットは自前Builderで生成する。役割分担と座標計画の根拠は research/05-protolayout-assessment.md。

前提（プロジェクトへの取り込み）：

1. VCCでWorldsプロジェクトを作成済みであること
2. ProtoLayout リポジトリ（https://github.com/1000100Den/ProtoLayout ）の `Assets/ProtoLayout/` 一式を、プロジェクトの `Assets/` 直下にコピー済みであること
3. このリポジトリの `Assets/PARATAP_Tremor/` を `Assets/` 直下にコピー済みであること
4. このリポジトリの `Assets/ProtoLayout/Definitions/` 内の2ファイル（`proto-tremor-booth.txt`、`vrc-gimmicks-tremor.txt`）を、手順2で取り込んだ `Assets/ProtoLayout/Definitions/` へコピーすること（ProtoLayoutの受け渡し規約に従い、定義ファイルはプロジェクト側の同フォルダが置き場所）

手順は番号順に実施する。エラーが出たら、その時点でUnity Consoleの全文と、各生成レポートの全文を控えて報告する（期待値と実測値の対比形式）。

更新分の取り込み時の注意（2026-12-05に実際に発生）：スクリプトを GitHub の画面表示からテキスト選択でコピーすると、欠落・混入でファイルが破損し、コンパイルエラーが大量（999件超）に出ることがある。取り込みは Raw 表示からのファイル保存で行い、受け渡し時に示される SHA-256 と `Get-FileHash`（PowerShell）で照合すること。エラーが大量に出た場合は、まずこの照合を疑う。

## 1. シーンの用意

1. 新規シーンを作成し、名前を `TremorTest` として `Assets/` 直下に保存する

## 2. ProtoLayoutの初期化（初回のみ）

1. メニュー `Tools > ProtoLayout > Create Default Materials and Registry` を1回実行する（`Assets/ProtoLayout/Materials/` に役割マテリアルと MaterialRegistry が作られる）

## 3. 環境の生成（ProtoLayout）

1. メニュー `Tools > ProtoLayout > Generator Window` を開く
2. Definition欄に `Assets/ProtoLayout/Definitions/proto-tremor-booth.txt` を指定する（Material Registryは自動で入る。空なら `MaterialRegistry.asset` を手動指定）
3. **Generate** を押す
4. 期待値：シーンに `__Proto_proto-tremor-booth` ができ、レポートの内訳が cube 6／vmirror 1／text 1／spawn 1、Total 9、Warningsなし。レポート全文を控える（実測と違えばそのまま報告）
5. 同じウィンドウの **Link Spawns to Scene Descriptor** ボタンを押す。期待値：`Linked 1 spawn(s): spawn1` と出て、Scene Descriptor（無ければ `ProtoSceneDescriptor` が作られる）の Spawns に spawn1 が入る

## 4. 椅子をStation化（ProtoLayoutギミック）

1. メニュー `Tools > ProtoLayout > Gimmick Generator Window` を開く
2. Definitionを `Assets/ProtoLayout/Definitions/vrc-gimmicks-tremor.txt` にして **Apply** を押す
3. 初回はスクリプト書き出し（STEP 1）、次回はプログラムアセット作成（STEP 2）で終わる場合がある。その都度コンパイル完了を待って Apply を押し直す（最大3回）
4. 期待値：レポートに `g1: interact chair1 -> use-station (ProtoStationInteract + VRCStation)` と `Gimmicks applied: 1` が出る。chair1 に VRC_Station と Udon Behaviour が付き、Station Enter／Exit Player Location に chair1 自身が入っている

## 5. 手と箱セットの生成（自前Builder）

1. メニュー `PARATAP > Build Proxy Hand (Right)` を実行する → `ProxyHand_R` ができる。Consoleに指関節15個の一覧（J00〜J14と各maxCurl値）が出るので控える
2. メニュー `PARATAP > Build Box Set` を実行する → `TremorBoxSet`（Box_Reference、Box_Comparison、各GrabPointとTargetBar）が、ProtoLayoutの机の上の所定位置にできる

## 6. コントローラの取り付けと配線

0. **プログラムアセットの作成（先に実施）**：メニュー `PARATAP > Create U# Program Asset for Controller` を実行する。`Assets/PARATAP_Tremor/Scripts/` に `ProxyHandTremorController.asset` が作られ、Projectウィンドウで選択状態になる（既にある場合はその旨がConsoleに出て、既存アセットが選択される）
   - 理由：Program Source のスロットに入るのは .cs スクリプト自体ではなく、対になる UdonSharpProgramAsset（.asset）である。このアセットは Unity の「Create > U# Script」経由で作ったスクリプトにだけ自動生成され、GitHubからディスクへ直接コピーしたスクリプトには作られない。そのため、この作成ステップを踏まないとスロットに何も指定できない
1. 空のGameObjectを作り、名前を `TremorController` にする
2. `TremorController` に UdonBehaviour を追加し、Program Source に、手順0で作られた **`ProxyHandTremorController.asset`** を指定する（.cs ではない。ドラッグ＆ドロップ、またはスロット右の選択ウィンドウから指定できる）
3. Inspectorのフィールドを次の通り設定する
   - Hand Root：`ProxyHand_R`
   - Finger Joints：Size=15にし、手順5-1のConsole一覧の順に J00〜J14 を入れる
   - Finger Max Curl：Size=15にし、一覧の値を同順に入れる（指は70/95/65、親指は45/55/40）
   - Boxes：Size=2。0=`Box_Reference`、1=`Box_Comparison`
   - Box Grab Points：Size=2。0=`Box_Reference_GrabPoint`、1=`Box_Comparison_GrabPoint`
   - Box Target Bars：Size=2。0=`Box_Reference_TargetBar`、1=`Box_Comparison_TargetBar`
   - Cd Ratio=0.8、Tremor Mm=5（初期条件。パネル未配線でもこの値で動く）
   - Tremor Mode=0（0=論文の正弦波、1=負荷モード。research/06。パネルの SINE／LOAD ボタンで切り替える）
   - Load Bandwidth Hz=2.5、Fatigue Time Sec=30（負荷モードのパラメータ。通常は初期値のまま）
   - Debug Text：手順8で作るTextを後で入れる（空でも動作する）
4. 注意：このスクリプトは同期なし（BehaviourSyncMode.None）で設計している。UdonBehaviour側の同期設定は変更しない

## 7. 条件パネル（UIボタン）

生成された `panel`（`__Proto_proto-tremor-booth` の子、机の奥の板）の表面にCanvasとボタンを作り、各ボタンからコントローラのイベントを呼ぶ。ボタンは全部で最大25個だが、作り方は「1個目を完成させてから複製し、名前・表示文字・イベント名の3点だけを変える」方式で統一する。最低限必要なのは C/D比4個と震え6個で、位置較正6個・回転較正6個・モード切替2個とリセット1個は後から追加してもよい。

### 7.1 Canvasの作成と配置

注意：Canvas は `panel` の子にしないこと。ProtoLayout の cube は Transform の Scale で大きさを作っている（panel の Scale は 0.7, 0.5, 0.03）ため、子にすると Canvas がその非均一スケールを引き継いで潰れてしまう。Canvas はシーン直下に独立して置き、ワールド座標で panel の表面に合わせる。

panel の諸元（定義ファイル通り）：中心 (3, 1.00, 2.25)、幅0.7m×高さ0.5m×厚み0.03m、傾き rotX=-15（上側が奥へ倒れる）。

1. メニュー `GameObject > UI > Canvas` で Canvas を作り、名前を `PanelCanvas` に変更する（同時に作られる EventSystem はそのまま残してよい）
2. `PanelCanvas` の Inspector で、Canvas コンポーネントの **Render Mode を `World Space`** に変更する
3. Rect Transform を次の値にする（700×500 px を Scale 0.001 で panel と等寸の 0.7m×0.5m にする。位置は panel 中心から表面の法線方向へ2cm浮かせた点）
   - Position = (3, 0.995, 2.231)
   - Rotation = (-15, 0, 0)（panel の傾きに合わせる）
   - Width = 700、Height = 500
   - Scale = (0.001, 0.001, 0.001)
4. シーンビューでプレイヤー側（椅子のある -Z 側）から見て、Canvas が panel の表面に平行に重なり、枠がはみ出していないことを確認する。浮きが足りず panel にめり込む場合は Position の Z を 0.005 ずつ小さくして離す。文字が鏡像に見える場合は Rotation Y を 180 にする
5. **Layer の変更（必須）**：`PanelCanvas` を選択し、Inspector 右上の Layer ドロップダウンを **`Default`** に変更する。「子オブジェクトの Layer も変更するか」と聞かれたら **Yes, change children** を選ぶ
   - 理由：UI メニューから作ったオブジェクトは Layer が `UI` になるが、公式ドキュメントでは「Canvas の Layer が UI だと、VRChat のポインタが当たらず操作できない」と明記されている。Canvas 本体と全ての子（ボタン・テキスト）が Default であること

### 7.2 VRChatで押せるようにする（VRC Ui Shape と Box Collider）

1. `PanelCanvas` を選択した状態で Inspector の `Add Component` から **`VRC Ui Shape`** を追加する（検索欄に `UiShape` と入れると見つかる）。付けるのは Canvas と同一のオブジェクト（PanelCanvas 自身）であること。子オブジェクトに付けても効かない
   - これがないと、VR内でレーザーポインタでボタンを指しても反応しない。ClientSim のマウスでは付いていなくても押せる場合があるため、付け忘れに気づきにくい。必ず付ける
2. **Box Collider の確認（必須）**：PanelCanvas に Box Collider が付いているか確認する。公式ドキュメントでは「VRC Ui Shape のあるオブジェクトには Box Collider が必要。無い場合はワールドのアップロード時に自動で付く」とされており、裏を返せば **ClientSim では自動付与が効かず、無いとポインタのレイが当たらない**
   - 付いていない場合：`Add Component` から `Box Collider` を追加し、Center = (0, 0, 0)、Size = (700, 500, 20) にする（Canvas のローカル単位はピクセル。Scale 0.001 と合わせて実寸 0.7m×0.5m×0.02m になる）
   - 付いている場合：Size が (700, 500, 20) と一致しているか確認し、違っていれば合わせる（Canvas の大きさを変えた後に Ui Shape を付け直していないと、古い大きさのまま残ることがある）

### 7.3 見出しテキスト（任意だが推奨）

1. `PanelCanvas` を右クリック → `UI > Legacy > Text`。名前を `LabelCD` にし、Text欄に `C/D` と入れる（見出しは表示だけなので TextMeshPro 系でも動くが、手順8の DebugText と混同しないよう Legacy で統一する）
2. Rect Transform：Anchor は中央（Anchor Presets で中央・中央を選ぶ）、Pos = (-305, 160)、Width = 80、Height = 50。Text コンポーネントの Font Size = 36、Alignment = 中央、Color = 黒
3. 同様に `LabelTremor`（Text=`mm`、Pos = (-305, 40)）と `LabelCalib`（Text=`CAL`、Pos = (-305, -80)）、`LabelRot`（Text=`ROT`、Pos = (-305, -140)）を作る

### 7.4 1個目のボタンを作って配線する（BtnGain100）

1. `PanelCanvas` を右クリック → `UI > Button`。名前を `BtnGain100` にする
2. Rect Transform：Anchor は中央、Pos = (-185, 160)、Width = 140、Height = 60
3. 子の `Text` を選択し、Text欄を `1.0` に、Font Size を 32 にする
4. `BtnGain100` を選択し、Inspector の Button コンポーネント最下部にある **On Click ()** リストの右下「+」を押す。行が1つ追加される
5. 追加された行の左側のオブジェクト欄（`None (Object)` と表示される欄）に、ヒエラルキーから **`TremorController`** をドラッグ＆ドロップする
6. 行の右側のドロップダウン（`No Function` と表示される）を開き、**`UdonBehaviour > SendCustomEvent`** を選ぶ
7. ドロップダウンの下に文字列入力欄が現れるので、**`SetGain100`** と入力する（大文字・小文字を含め完全一致が必須）
8. ここで一度 ClientSim を再生し、このボタンが押せることを先に確認すると、以降の複製でミスを引きずらない（確認方法は 7.7）

### 7.5 複製で残りのボタンを作る

`BtnGain100` を選択して Ctrl+D で複製し、複製ごとに「オブジェクト名」「子の Text の表示文字」「On Click の文字列（イベント名）」の3点を変更する。Pos は下表の座標に変える（Anchor は全て中央）。

C/D比の行（Pos Y = 160、Width = 140、Height = 60）：

| オブジェクト名 | 表示文字 | イベント名 | Pos X |
|---|---|---|---|
| BtnGain100 | 1.0 | SetGain100 | -185 |
| BtnGain080 | 0.8 | SetGain080 | -35 |
| BtnGain060 | 0.6 | SetGain060 | 115 |
| BtnGain040 | 0.4 | SetGain040 | 265 |

震えの行（Pos Y = 40、Width = 95、Height = 60）：

| オブジェクト名 | 表示文字 | イベント名 | Pos X |
|---|---|---|---|
| BtnTremor0 | 0 | SetTremor0 | -215 |
| BtnTremor1 | 1 | SetTremor1 | -110 |
| BtnTremor3 | 3 | SetTremor3 | -5 |
| BtnTremor5 | 5 | SetTremor5 | 100 |
| BtnTremor7 | 7 | SetTremor7 | 205 |
| BtnTremor9 | 9 | SetTremor9 | 300 |

較正とリセットの行（Pos Y = -80、Height = 50。較正ボタンは5mm刻みのオフセット調整）：

| オブジェクト名 | 表示文字 | イベント名 | Pos X | Width |
|---|---|---|---|---|
| BtnReset | RESET | ResetBoxes | -185 | 140 |
| BtnCalibXMinus | X- | CalibXMinus | -60 | 70 |
| BtnCalibXPlus | X+ | CalibXPlus | 20 | 70 |
| BtnCalibYMinus | Y- | CalibYMinus | 100 | 70 |
| BtnCalibYPlus | Y+ | CalibYPlus | 180 | 70 |
| BtnCalibZMinus | Z- | CalibZMinus | 260 | 70 |
| BtnCalibZPlus | Z+ | CalibZPlus | 330 | 70 |

（BtnCalibZPlus は右端が Canvas の端にかかる。気になる場合は較正行全体を少し左へ寄せてよい。座標は目安であり、見た目が整っていれば厳密でなくてよい）

回転較正の行（Pos Y = -140、Height = 50。v0.1.8で追加。コントローラ基準のローカル軸で5°刻み）：

| オブジェクト名 | 表示文字 | イベント名 | Pos X | Width |
|---|---|---|---|---|
| BtnRotXMinus | RX- | RotXMinus | -60 | 70 |
| BtnRotXPlus | RX+ | RotXPlus | 20 | 70 |
| BtnRotYMinus | RY- | RotYMinus | 100 | 70 |
| BtnRotYPlus | RY+ | RotYPlus | 180 | 70 |
| BtnRotZMinus | RZ- | RotZMinus | 260 | 70 |
| BtnRotZPlus | RZ+ | RotZPlus | 330 | 70 |

震えモード切替のボタン（Pos Y = -140、回転較正と同じ行の左側。v0.1.9で追加）：

| オブジェクト名 | 表示文字 | イベント名 | Pos X | Width | Height |
|---|---|---|---|---|---|
| BtnModeSine | SINE | SetTremorSine | -220 | 70 | 50 |
| BtnModeLoad | LOAD | SetTremorLoad | -140 | 70 | 50 |

### 7.6 デバッグ表示の置き場所

Canvas の下段（Pos Y = -205 付近、幅 660・高さ 80 程度）は手順8の DebugText 用に空けておく（v0.1.8で回転較正の行が増えたため、v0.1.7までの -170 から下げた。既存シーンでは DebugText の Pos Y を -205 へ移動すること）。

### 7.7 配線の確認

1. ClientSim を再生し、パネルの前に立って各ボタンをクリックする
2. 期待値：クリックのたびに Unity Console へ対応するログが出る
   - C/Dボタン → `[PARATAP_Tremor] Panel: C/D = 0.8` のように押した値で出る
   - 震えボタン → `[PARATAP_Tremor] Panel: tremor = 5mm` のように押した値で出る
   - 較正ボタン → `[PARATAP_Tremor] Calib positionOffset = (...)` と値が5mmずつ変わる
   - 回転較正ボタン → `[PARATAP_Tremor] Calib rotationOffsetEuler = (...)` と値が5°ずつ変わる
   - モード切替ボタン → `[PARATAP_Tremor] Panel: tremor mode = SINE (paper)` または `= LOAD (AR2)` が出る
   - RESET → `[PARATAP_Tremor] Panel: boxes reset` が出て、箱が初期位置に戻る
3. 全ボタンを1回ずつ押し、表示文字とログの値が一致することを確認する
   - 出力先の区別：`[PARATAP_Tremor] Panel:` というログ文字列は **Unity Console にのみ** 出力される。ワールド内の DebugText には出ないので、DebugText 側で探さないこと
   - DebugText での確認方法：2行目（`panel: C/D=... tremor=...mm`）に現在の条件値が値だけの形式で表示される。ボタンを押してこの行の値が変わればイベントは届いている
4. 押してもログが出ないボタンがある場合の切り分け順：
   - On Click の文字列（イベント名）のタイプミス。大文字・小文字・末尾の空白を確認する
   - On Click のドロップ先が `TremorController` 以外になっていないか
   - 手順6で Program Source に .asset を指定できているか（空だとイベントが届かない）
   - 全ボタンとも反応しない場合は、`VRC Ui Shape` の付け忘れ（7.2）と、Canvas が裏向き（文字が鏡像）でないかを確認する

## 8. デバッグ表示

1. 同じCanvas内に Text を1つ作り、名前を `DebugText` にする。作成メニューは **`UI > Legacy > Text`** を使うこと
   - 注意：この環境の `UI` メニューには `Text - TextMeshPro (VRC)` と `Text - TextMeshPro` もあるが、これらはコントローラの Debug Text フィールド（型は `UnityEngine.UI.Text`）と型が違うため、手順2で入れることができない。必ず Legacy の Text を使う
2. 手順6-3で残した Debug Text フィールドにこのTextを入れる
3. 表示内容：状態（HOLD/idle）、パネル条件、実手Y・表示Y・偏差・最大偏差、較正オフセット

## 9. 動作確認（ClientSim → 実機の順）

ClientSimで確認できること：スクリプトのコンパイル、スポーン位置からの開始、chair1をクリックして着席できること、手と箱の追従ロジック、パネルのイベント配線、鏡の反射。
ClientSimで確認できないこと：GetTrackingDataの実データ、InputGrab/InputDropの実発火、主観評価。ここは実機（PCVR）で確認する。

実機での確認観点（期待値）：

1. スポーン後、椅子に座ると机と箱が正面に見える。右手側の鏡に姿が映る
2. 待機時：プロキシ手が右コントローラーの位置に追従し、指は開いている
3. 箱の取っ手付近（GrabPointから14cm以内）でグリップを握る → 指が曲がり、箱が手に追従し始める。Consoleに `[PARATAP_Tremor] Grab box ...` と出る
4. 持ち上げ時：比較箱はC/D比ぶんだけ表示が遅れ（c=0.8で20cm持ち上げ時に最大4cm下）、震え設定時は10Hzの微振動が付く。基準箱（青）は常に対照条件（c=1.0、震えなし）で遅れ・震えが出ない
5. 箱の中心がTargetBarの高さ（+20cm）に達するとバーが緑になる
6. グリップを離す → 箱が元の位置へ戻り、Consoleに最大偏差（maxDeviation）と所要時間が出る。手の表示位置はスナップせず約0.2秒で実手位置へ戻る
7. 較正：アバターの手とプロキシ手の位置が合わない場合は、較正ボタンで positionOffset を調整し、Consoleの値を控える。向き（回転）が合わない場合は回転較正ボタン（RX／RY／RZ、5°刻み）で rotationOffsetEuler を調整し、こちらも値を控える。両方とも調整後の値は次回以降の初期値としてコントローラの Inspector（Hand calibration の項）へ転記しておくと、起動直後から合った状態になる
8. 負荷モード（LOAD）：パネルで LOAD に切り替えて比較箱を掴むと、震えが不規則にうねり、保持を続けるほど（30秒で最大）振幅が増え、震えがややゆっくりになり、数秒後から低周波のふらつきが混ざる。DebugText の2行目に mode=LOAD と f0・fat（疲労の進行度）の値が出る。SINE に戻すと論文条件の規則的な10Hz正弦波に戻る

不一致が出た場合は「どの観点で、期待値と実測値がどう違うか」とConsoleログ全文、各生成レポート全文をあわせて報告する。

## 補足：再生成時の注意

- ProtoLayoutの定義を直して再Generateすると、環境は作り直される（冪等）。その際は手順3-5の Link の押し直しが必要（Descriptorの Spawns 参照先が作り直されるため）
- `TremorBoxSet` と `ProxyHand_R` はProtoLayoutの生成対象外なので、再Generateの影響を受けない
