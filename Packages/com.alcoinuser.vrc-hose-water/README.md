# VRC Hose Water

VRChat PC（Unity 2022.3 Built-in Render Pipeline / Single Pass Instanced VR 両目描画対応）向けの、**7レイヤー構成ホース水パーティクル＆一括カラー・サイズカスタムツール**です。

生成された Prefab は **ランタイムスクリプト依存ゼロ**（標準 `ParticleSystem`＋カスタムシェーダー＋マテリアル）のため、VRChat のアバター・ワールドどちらにもそのまま組み込めます。

## 使い方

Unity 上部メニュー **`Tools > VRC Hose Water`** から実行します：

1. **`1. Build Prefab (Rich PC)`** / **`2. Build Prefab (Lightweight - Under 1000 MaxParticles)`**
   - `Assets/VRCHoseWater/Materials/` と `Assets/VRCHoseWater/Prefabs/` にマテリアル＆Prefab を自動生成します。
2. **`3. Spawn Test Stage in Scene (Floor + Wall, No Hose)`**
   - 床・壁・段差コライダー付きの検証ステージをシーンに配置し、飛び散りや跳ね返り・波紋をすぐ確認できます。
3. **`4. Color & Size Customizer (一括色・大きさ変更)`**
   - **色・濃さ（透け ↔ 白濁）・ツヤ**を 5 マテリアル一括リアルタイム変更
   - **全体の大きさ・水流の太さ・しぶきサイズ・飛距離・飛び散り角度**を全 7 レイヤー一括調整＆Prefab 保存
   - 現在の色＋大きさで別名 Prefab＆マテリアルセットを複製保存

## 7レイヤー構成
- `01_CoreStream`：メイン水流コア＋連続水柱トレイル（衝突時に Sub Emitter を発火）
- `02_FlyingDroplets`：周囲へ飛び散り床・壁で跳ね返る 16 種水滴クラスター
- `03_SplashStreaks`：水流からちぎれて細長く弾け飛ぶスピード感のある水しぶき
- `04_FineMist`：空気抵抗で減速して水流の周りに漂う繊細な水煙
- `05_ImpactSplash`：着弾時に衝突面法線方向へバシャッと跳ね返る王冠スプラッシュ
- `06_ImpactMist`：着弾点から立ち上る水煙
- `07_ImpactRipple`：床でも壁でも衝突面に沿って広がる水しぶき波紋リング
