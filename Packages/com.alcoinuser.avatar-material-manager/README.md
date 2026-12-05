# Avatar Material Manager

VRChat アバター改変時のマテリアル管理をラクにする Unity エディタツールです。

## 機能

1. **マテリアルを複製して独立化 (Isolate Materials)**
   - Hierarchy でアバターを右クリック → **`Avatar Tools > マテリアルを複製して独立化 (Isolate Materials)`**
   - 選択アバターが参照しているマテリアルを `Assets/AvatarMaterials/<アバター名>/` に一括複製して自動で差し替えます。
   - 元衣装のマテリアルを汚さずにアバターごとの色改変・質感調整を行えます。
2. **未使用の生成マテリアルをクリーンアップ (Cleanup Unused Materials)**
   - 上部メニュー **`Tools > Avatar Tools > 未使用の生成マテリアルをクリーンアップ (Cleanup Unused Materials)`**
   - `Assets/AvatarMaterials/` 配下のうち、現在開いているシーンのどの Renderer からも参照されていないマテリアルを検出して確認後に一括削除します。
