#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class AvatarMaterialManager
{
    private const string BaseOutputDir = "Assets/AvatarMaterials";

    // -------------------------------------------------------------
    // 機能1: 選択アバターのマテリアルを複製して独立化
    // -------------------------------------------------------------
    [MenuItem("GameObject/Avatar Tools/マテリアルを複製して独立化 (Isolate Materials)", false, 20)]
    public static void IsolateMaterialsForSelected()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
        {
            EditorUtility.DisplayDialog("エラー", "Hierarchy上でアバター（GameObject）を選択してください。", "OK");
            return;
        }

        string safeAvatarName = SanitizeFileName(selected.name);
        string targetDir = $"{BaseOutputDir}/{safeAvatarName}";
        EnsureAssetFolder(targetDir);

        Renderer[] renderers = selected.GetComponentsInChildren<Renderer>(true);
        Dictionary<Material, Material> clonedMaterials = new Dictionary<Material, Material>();
        int count = 0;

        Undo.RegisterFullObjectHierarchyUndo(selected, "Isolate Materials");

        foreach (Renderer renderer in renderers)
        {
            Material[] sharedMats = renderer.sharedMaterials;
            bool modified = false;

            for (int i = 0; i < sharedMats.Length; i++)
            {
                Material original = sharedMats[i];
                if (original == null) continue;

                // 既にこのアバター専用フォルダ内にあるマテリアルは再複製しない
                string originalPath = AssetDatabase.GetAssetPath(original);
                if (!string.IsNullOrEmpty(originalPath) && originalPath.StartsWith(targetDir + "/"))
                {
                    continue;
                }

                // まだ複製していないマテリアルの場合は新しく複製作成
                if (!clonedMaterials.TryGetValue(original, out Material newMat))
                {
                    string safeMatName = SanitizeFileName(original.name);
                    string newPath = $"{targetDir}/{safeMatName}_{safeAvatarName}.mat";
                    newPath = AssetDatabase.GenerateUniqueAssetPath(newPath);

                    bool copied = !string.IsNullOrEmpty(originalPath)
                                  && originalPath.EndsWith(".mat", System.StringComparison.OrdinalIgnoreCase)
                                  && AssetDatabase.CopyAsset(originalPath, newPath);

                    if (copied)
                    {
                        newMat = AssetDatabase.LoadAssetAtPath<Material>(newPath);
                    }

                    // Built-in / Packages / ランタイム生成マテリアル等は直接複製にフォールバック
                    if (newMat == null)
                    {
                        newMat = new Material(original);
                        AssetDatabase.CreateAsset(newMat, newPath);
                    }

                    clonedMaterials[original] = newMat;
                    count++;
                }

                sharedMats[i] = newMat;
                modified = true;
            }

            if (modified)
            {
                Undo.RecordObject(renderer, "Swap Materials");
                renderer.sharedMaterials = sharedMats;
                EditorUtility.SetDirty(renderer);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog(
            "完了",
            $"【{selected.name}】のマテリアル {count} 件を以下に複製・独立化しました。\n{targetDir}",
            "OK"
        );
    }

    // -------------------------------------------------------------
    // 機能2: 使われなくなったマテリアルのクリーンアップ
    // -------------------------------------------------------------
    [MenuItem("Tools/Avatar Tools/未使用の生成マテリアルをクリーンアップ (Cleanup Unused Materials)")]
    public static void CleanupUnusedMaterials()
    {
        if (!AssetDatabase.IsValidFolder(BaseOutputDir))
        {
            EditorUtility.DisplayDialog("情報", $"管理フォルダ ({BaseOutputDir}) が存在しません。", "OK");
            return;
        }

        // シーン内の全Rendererから参照されているマテリアルを収集
        HashSet<Material> usedMaterials = new HashSet<Material>();
        Renderer[] allRenderers = Object.FindObjectsOfType<Renderer>(true);
        foreach (Renderer r in allRenderers)
        {
            foreach (Material m in r.sharedMaterials)
            {
                if (m != null)
                {
                    usedMaterials.Add(m);
                }
            }
        }

        // BaseOutputDir 以下の全マテリアルアセットをチェック
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { BaseOutputDir });
        List<string> unusedPaths = new List<string>();

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null && !usedMaterials.Contains(mat))
            {
                unusedPaths.Add(path);
            }
        }

        if (unusedPaths.Count == 0)
        {
            EditorUtility.DisplayDialog("完了", "削除対象の未使用マテリアルはありませんでした。", "OK");
            return;
        }

        bool confirm = EditorUtility.DisplayDialog(
            "未使用マテリアルの削除確認",
            $"シーン内で参照されていないマテリアルが {unusedPaths.Count} 件見つかりました。\nこれらを削除しますか？\n\n（※削除前にバックアップをお勧めします）",
            "削除する",
            "キャンセル"
        );

        if (!confirm) return;

        int deletedCount = 0;
        foreach (string path in unusedPaths)
        {
            if (AssetDatabase.DeleteAsset(path))
            {
                deletedCount++;
            }
        }

        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("完了", $"{deletedCount} 件の未使用マテリアルを削除しました。", "OK");
    }

    private static string SanitizeFileName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Unnamed";
        char[] invalid = Path.GetInvalidFileNameChars();
        string cleaned = raw.Trim();
        foreach (char c in invalid)
        {
            cleaned = cleaned.Replace(c, '_');
        }
        cleaned = cleaned.Replace('/', '_').Replace('\\', '_');
        return string.IsNullOrWhiteSpace(cleaned) ? "Unnamed" : cleaned;
    }

    private static void EnsureAssetFolder(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath)) return;
        string parent = Path.GetDirectoryName(assetPath).Replace("\\", "/");
        string folderName = Path.GetFileName(assetPath);
        if (!AssetDatabase.IsValidFolder(parent))
        {
            EnsureAssetFolder(parent);
        }
        AssetDatabase.CreateFolder(parent, folderName);
    }
}
#endif
