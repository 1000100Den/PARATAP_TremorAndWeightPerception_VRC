# セットアップ手順書 v0.1.2（ProtoLayoutベース）

対象環境：Unity 2022.3.22f1＋VRC SDK Worlds 3.10.6、PCVR
構成：環境（床・椅子・机・パネル台・鏡・スポーン）は ProtoLayout で生成し、手と箱セットは自前Builderで生成する。役割分担と座標計画の根拠は research/05-protolayout-assessment.md。

前提（プロジェクトへの取り込み）：

1. VCCでWorldsプロジェクトを作成済みであること
2. ProtoLayout リポジトリ（https://github.com/1000100Den/ProtoLayout ）の `Assets/ProtoLayout/` 一式を、プロジェクトの `Assets/` 直下にコピー済みであること
3. このリポジトリの `Assets/PARATAP_Tremor/` を `Assets/` 直下にコピー済みであること
4. このリポジトリの `Assets/ProtoLayout/Definitions/` 内の2ファイル（`proto-tremor-booth.txt`、`vrc-gimmicks-tremor.txt`）を、手順2で取り込んだ `Assets/ProtoLayout/Definitions/` へコピーすること（ProtoLayoutの受け渡し規約に従い、定義ファイルはプロジェクト側の同フォルダが置き場所）

手順は番号順に実施する。エラーが出たら、その時点でUnity Consoleの全文と、各生成レポートの全文を控えて報告する（期待値と実測値の対比形式）。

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
   - Debug Text：手順8で作るTextを後で入れる（空でも動作する）
4. 注意：このスクリプトは同期なし（BehaviourSyncMode.None）で設計している。UdonBehaviour側の同期設定は変更しない

## 7. 条件パネル（UIボタン）

生成された `panel`（`__Proto_proto-tremor-booth` の子）の表面にCanvasを作り、ボタンを配置する。各ボタンの OnClick には UdonBehaviour の `SendCustomEvent` を指定し、イベント名として次を入れる。

- C/D比：`SetGain100` `SetGain080` `SetGain060` `SetGain040`
- 震え：`SetTremor0` `SetTremor1` `SetTremor3` `SetTremor5` `SetTremor7` `SetTremor9`
- その他：`ResetBoxes`
- 較正（手の位置オフセット5mm刻み）：`CalibXPlus` `CalibXMinus` `CalibYPlus` `CalibYMinus` `CalibZPlus` `CalibZMinus`

Canvasの設定：Render Mode=World Space、panelの表面に合わせる。ボタンは最低限、C/D比4個と震え6個があれば検証は始められる。

## 8. デバッグ表示

1. 同じCanvas内に Text（UI > Text）を1つ作り、名前を `DebugText` にする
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
7. 較正：アバターの手とプロキシ手の位置が合わない場合は、較正ボタンで positionOffset を調整し、Consoleの値を控える

不一致が出た場合は「どの観点で、期待値と実測値がどう違うか」とConsoleログ全文、各生成レポート全文をあわせて報告する。

## 補足：再生成時の注意

- ProtoLayoutの定義を直して再Generateすると、環境は作り直される（冪等）。その際は手順3-5の Link の押し直しが必要（Descriptorの Spawns 参照先が作り直されるため）
- `TremorBoxSet` と `ProxyHand_R` はProtoLayoutの生成対象外なので、再Generateの影響を受けない
