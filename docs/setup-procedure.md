# セットアップ手順書 v0.1.0

対象環境：Unity 2022.3.22f1＋VRC SDK Worlds 3.10.6、PCVR
前提：VCCでWorldsプロジェクトを作成済みであること。このリポジトリの `Assets/PARATAP_Tremor/` を、プロジェクトの `Assets/` 直下にコピー済みであること。

手順は番号順に実施する。途中でエラーが出たら、その時点でUnity Consoleの全文を控えて報告する（期待値と実測値の対比形式）。

## 1. シーンの用意

1. 新規シーンを作成し、名前を `TremorTest` として `Assets/` 直下に保存する
2. 既定の Main Camera と Directional Light は残してよい（VRChatビルド時に置き換わる）

## 2. 手とブースの生成

1. メニュー `PARATAP > Build Proxy Hand (Right)` を実行する → シーンに `ProxyHand_R` ができる。Consoleに指関節15個の一覧（J00〜J14と各maxCurl値）が出るので控える
2. メニュー `PARATAP > Build Booth` を実行する → `TremorBooth`（机、Box_Reference、Box_Comparison、各GrabPointとTargetBar、PanelBoard）ができる
3. `TremorBooth` を、体験位置の正面・手の届く範囲に置く。着席想定なら机の上面（y=0.75）が椅子の正面に来るよう、Boothごと移動・回転して調整する

## 3. コントローラの取り付けと配線

1. 空のGameObjectを作り、名前を `TremorController` にする
2. `TremorController` に UdonBehaviour を追加し、Program Source に `ProxyHandTremorController`（UdonSharp）を指定する
3. Inspectorのフィールドを次の通り設定する
   - Hand Root：`ProxyHand_R`
   - Finger Joints：Size=15にし、Console一覧の順に J00〜J14 を入れる
   - Finger Max Curl：Size=15にし、一覧の値を同順に入れる（指は70/95/65、親指は45/55/40）
   - Boxes：Size=2。0=`Box_Reference`、1=`Box_Comparison`
   - Box Grab Points：Size=2。0=`Box_Reference_GrabPoint`、1=`Box_Comparison_GrabPoint`
   - Box Target Bars：Size=2。0=`Box_Reference_TargetBar`、1=`Box_Comparison_TargetBar`
   - Cd Ratio=0.8、Tremor Mm=5（初期条件。パネル未配線でもこの値で動く）
   - Debug Text：手順5で作るTextを後で入れる（空でも動作する）
4. 注意：このスクリプトは同期なし（BehaviourSyncMode.None）で設計している。UdonBehaviour側の同期設定は変更しない

## 4. 条件パネル（UIボタン）

`PanelBoard` の表面にCanvasを作り、ボタンを配置する。各ボタンの OnClick には UdonBehaviour の `SendCustomEvent` を指定し、イベント名として次を入れる。

- C/D比：`SetGain100` `SetGain080` `SetGain060` `SetGain040`
- 震え：`SetTremor0` `SetTremor1` `SetTremor3` `SetTremor5` `SetTremor7` `SetTremor9`
- その他：`ResetBoxes`
- 較正（手の位置オフセット5mm刻み）：`CalibXPlus` `CalibXMinus` `CalibYPlus` `CalibYMinus` `CalibZPlus` `CalibZMinus`

Canvasの設定：Render Mode=World Space、PanelBoardの表面に合わせる。ボタンは最低限、C/D比4個と震え6個があれば検証は始められる。

## 5. デバッグ表示

1. 同じCanvas内に Text（UI > Text）を1つ作り、名前を `DebugText` にする
2. 手順3-3で残した Debug Text フィールドにこのTextを入れる
3. 表示内容：状態（HOLD/idle）、パネル条件、実手Y・表示Y・偏差・最大偏差、較正オフセット

## 6. 鏡（任意だが推奨）

- 手の見え方と較正の確認用に、Boothの正面にVRChat標準の鏡（SDK付属のMirrorプレハブ等）を置く

## 7. 動作確認（ClientSim → 実機の順）

ClientSimで確認できること：スクリプトのコンパイル、手と箱の追従ロジック、パネルのイベント配線。
ClientSimで確認できないこと：GetTrackingDataの実データ、InputGrab/InputDropの実発火、主観評価。ここは実機（PCVR）で確認する。

実機での確認観点（期待値）：

1. 待機時：プロキシ手が右コントローラーの位置に追従し、指は開いている
2. 箱の取っ手付近（GrabPointから14cm以内）でグリップを握る → 指が曲がり、箱が手に追従し始める。Consoleに `[PARATAP_Tremor] Grab box ...` と出る
3. 持ち上げ時：比較箱はC/D比ぶんだけ表示が遅れ（c=0.8で20cm持ち上げ時に最大4cm下）、震え設定時は10Hzの微振動が付く。基準箱（青）は常に対照条件（c=1.0、震えなし）で遅れ・震えが出ない
4. 箱の中心がTargetBarの高さ（+20cm）に達するとバーが緑になる
5. グリップを離す → 箱が元の位置へ戻り、Consoleに最大偏差（maxDeviation）と所要時間が出る。手の表示位置はスナップせず約0.2秒で実手位置へ戻る
6. 較正：アバターの手とプロキシ手の位置が合わない場合は、較正ボタンで positionOffset を調整し、Consoleの値を控える

不一致が出た場合は「どの観点で、期待値と実測値がどう違うか」とConsoleログ全文をあわせて報告する。
