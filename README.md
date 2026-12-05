# alcoinuser VPM Repository

VRChat Creator Companion (VCC) / ALCOM 向けの自作 VPM パッケージリポジトリです。

## VPM リポジトリの追加方法

- **ワンクリック追加ページ**：https://alcoinuser.github.io/VRC_Repository/
- **VPM リポジトリ URL（ALCOM / VCC の「リポジトリを追加」に貼り付け）**：
  ```
  https://alcoinuser.github.io/VRC_Repository/index.json
  ```

---

## 収録パッケージ

### VRC Hose Water (`com.alcoinuser.vrc-hose-water`)
VRChat PC（Built-in RP / Single Pass Instanced VR 両目描画対応）向けの、7レイヤー構成ホース水パーティクル＆一括カラー・サイズカスタムツールです。

- **特徴**：
  - 太い水流コア＋連続水柱トレイル＋周囲へ飛び散る大小 16 種水滴クラスター＋繊細な水煙＋World Collision による着弾スプラッシュ＆波紋の 7 レイヤー構成
  - 生成 Prefab はランタイムスクリプト不要（純粋な `ParticleSystem`＋カスタムシェーダー＋マテリアル）
  - **一括カラー＆サイズカスタムウィンドウ**（`Tools > VRC Hose Water > 4. Color & Size Customizer`）で、全色発色対応の色変え・濃さ（透明 ↔ 白濁）・ツヤ・全体サイズ・水流の太さ・飛距離・飛び散り角度をリアルタイムに一括調整＆Prefab 保存可能
- **メニュー**：`Tools > VRC Hose Water`（生成されたマテリアル・Prefab は `Assets/VRCHoseWater/` に出力されます）

### Avatar Material Manager (`com.alcoinuser.avatar-material-manager`)
VRChat アバター改変時のマテリアル複製・独立化と未使用クリーンアップをワンクリックで行う Unity エディタツールです。

- **機能**：
  - **マテリアルを複製して独立化**：Hierarchy でアバターを右クリック → `Avatar Tools > マテリアルを複製して独立化 (Isolate Materials)`（`Assets/AvatarMaterials/<アバター名>/` に複製し自動差し替え）
  - **未使用マテリアルのクリーンアップ**：上部メニュー `Tools > Avatar Tools > 未使用の生成マテリアルをクリーンアップ (Cleanup Unused Materials)`

---

## 新バージョンのリリース手順（管理者向け）

1. 更新したいパッケージの `Packages/<package-id>/package.json` の `"version"` を上げる（例：`1.0.0` → `1.0.1`）
2. `main` ブランチへコミット＆プッシュする
3. GitHub Actions（`Publish VPM Packages & Listing`）が自動で ZIP ビルド → GitHub Releases 作成 → GitHub Pages の `index.json` 更新まで完了します。
