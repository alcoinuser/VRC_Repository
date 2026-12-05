#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace VRCHoseWater.Editor
{
    public class VRCHoseWaterColorWindow : EditorWindow
    {
        private struct MaterialEntry
        {
            public string FileName;
            public float BaseOpacity;
            public float BaseFoam;
            public float BaseSpecular;
            public float BaseBody;
            public Material Mat;
        }

        private MaterialEntry[] _entries;
        private string _rootPath;
        private bool _materialsDirty;

        // Foldout states
        private bool _showSizeSection = true;
        private bool _showColorSection = true;

        // Target water root in scene for live size preview
        private GameObject _sceneTarget;

        // Batch size & power parameters
        private float _overallScale = 1.0f;
        private float _streamThickness = 1.0f;
        private float _dropletSizeMul = 1.0f;
        private float _mistRippleSizeMul = 1.0f;
        private float _speedMul = 1.0f;
        private float _spreadMul = 1.0f;
        private bool _syncSizeToPrefabsOnSave = true;

        // Batch color & look parameters
        private Color _waterColor = new Color(0.76f, 0.93f, 1.0f, 1f);
        private bool _autoLinkFoamColor = true;
        private float _foamWhiteness = 0.62f;
        private Color _foamColor = new Color(0.97f, 0.99f, 1.0f, 1f);
        private Color _specularColor = Color.white;

        private float _opacityMultiplier = 1.0f;
        private float _foamMultiplier = 1.0f;
        private float _specularMultiplier = 1.0f;
        private float _lightingInfluence = 0.62f;

        private string _variantName = "Custom";
        private Vector2 _scrollPos;

        [MenuItem("Tools/VRC Hose Water/4. Color & Size Customizer (一括色・大きさ変更)", false, 40)]
        public static void OpenWindow()
        {
            var win = GetWindow<VRCHoseWaterColorWindow>("VRC Water Customizer");
            win.minSize = new Vector2(360f, 620f);
            win.Show();
        }

        [MenuItem("Tools/VRC Hose Water/5. Remove Dummy Hose from Scene", false, 50)]
        public static void RemoveDummyHoseFromSceneMenu()
        {
            int removed = RemoveDummyHoseInOpenScenes();
            if (removed > 0)
            {
                Debug.Log($"[VRC Hose Water] Removed {removed} dummy hose object(s) from the scene.");
            }
            else
            {
                Debug.Log("[VRC Hose Water] No 'HoseVisual' object found in the current scene.");
            }
        }

        private void OnEnable()
        {
            RefreshMaterials();
            ReadCurrentValuesFromCore();
            AutoFindSceneTarget();
            ReadCurrentSizeFromTarget();
        }

        private void OnSelectionChange()
        {
            var detected = TryFindWaterRootFromTransform(Selection.activeTransform);
            if (detected != null && detected != _sceneTarget)
            {
                _sceneTarget = detected;
                ReadCurrentSizeFromTarget();
                Repaint();
            }
        }

        private void OnLostFocus()
        {
            SaveIfDirty();
        }

        private void OnDisable()
        {
            SaveIfDirty();
        }

        private void RefreshMaterials()
        {
            _rootPath = VRCHoseWaterBuilder.GetOutputRootPath();
            _entries = new[]
            {
                new MaterialEntry { FileName = "M_WaterCore.mat", BaseOpacity = 1.10f, BaseFoam = 1.15f, BaseSpecular = 0.95f, BaseBody = 1.00f },
                new MaterialEntry { FileName = "M_WaterTrail.mat", BaseOpacity = 0.95f, BaseFoam = 1.05f, BaseSpecular = 1.05f, BaseBody = 0.95f },
                new MaterialEntry { FileName = "M_WaterDroplets.mat", BaseOpacity = 1.25f, BaseFoam = 1.35f, BaseSpecular = 1.25f, BaseBody = 0.95f },
                new MaterialEntry { FileName = "M_WaterMist.mat", BaseOpacity = 0.72f, BaseFoam = 0.65f, BaseSpecular = 0.15f, BaseBody = 0.90f },
                new MaterialEntry { FileName = "M_WaterRipple.mat", BaseOpacity = 1.05f, BaseFoam = 1.25f, BaseSpecular = 1.10f, BaseBody = 0.90f },
            };

            if (string.IsNullOrEmpty(_rootPath)) return;

            string matDir = _rootPath + "/Materials";
            for (int i = 0; i < _entries.Length; i++)
            {
                _entries[i].Mat = AssetDatabase.LoadAssetAtPath<Material>(matDir + "/" + _entries[i].FileName);
            }
        }

        private void ReadCurrentValuesFromCore()
        {
            if (_entries == null || _entries.Length == 0 || _entries[0].Mat == null) return;
            var core = _entries[0].Mat;
            if (core.HasProperty("_WaterTint")) _waterColor = core.GetColor("_WaterTint");
            if (core.HasProperty("_FoamTint")) _foamColor = core.GetColor("_FoamTint");
            if (core.HasProperty("_SpecularTint")) _specularColor = core.GetColor("_SpecularTint");
            if (core.HasProperty("_Opacity")) _opacityMultiplier = Mathf.Clamp(core.GetFloat("_Opacity") / _entries[0].BaseOpacity, 0.2f, 2.5f);
            if (core.HasProperty("_FoamStrength")) _foamMultiplier = Mathf.Clamp(core.GetFloat("_FoamStrength") / _entries[0].BaseFoam, 0f, 2.5f);
            if (core.HasProperty("_SpecularStrength")) _specularMultiplier = Mathf.Clamp(core.GetFloat("_SpecularStrength") / _entries[0].BaseSpecular, 0f, 2.5f);
            if (core.HasProperty("_LightingInfluence")) _lightingInfluence = core.GetFloat("_LightingInfluence");
        }

        private void AutoFindSceneTarget()
        {
            var fromSelection = TryFindWaterRootFromTransform(Selection.activeTransform);
            if (fromSelection != null)
            {
                _sceneTarget = fromSelection;
                return;
            }

            if (_sceneTarget != null && !EditorUtility.IsPersistent(_sceneTarget) && _sceneTarget.scene.IsValid())
            {
                return;
            }

            // Search open scenes for any object containing 01_CoreStream
            var allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
            foreach (var t in allTransforms)
            {
                if (t == null || EditorUtility.IsPersistent(t) || !t.gameObject.scene.IsValid()) continue;
                if (t.name == "01_CoreStream" && t.parent != null)
                {
                    _sceneTarget = t.parent.gameObject;
                    return;
                }
            }
        }

        private static GameObject TryFindWaterRootFromTransform(Transform start)
        {
            Transform cur = start;
            while (cur != null)
            {
                if (cur.Find("01_CoreStream") != null)
                {
                    return cur.gameObject;
                }
                cur = cur.parent;
            }
            return null;
        }

        private void ReadCurrentSizeFromTarget()
        {
            Transform root = _sceneTarget != null ? _sceneTarget.transform : null;
            if (root == null) return;

            var core = FindChildPS(root, "01_CoreStream");
            var drop = FindChildPS(root, "02_FlyingDroplets");
            var mist = FindChildPS(root, "04_FineMist");

            if (core != null)
            {
                float n = core.noise.strength.constant;
                _overallScale = Mathf.Clamp(n > 0.001f ? (n / 0.07f) : 1.0f, 0.2f, 3.0f);
                float coreMax = core.main.startSize.constantMax;
                _streamThickness = Mathf.Clamp(coreMax / (0.031f * _overallScale), 0.3f, 3.0f);
                float speedMax = core.main.startSpeed.constantMax;
                _speedMul = Mathf.Clamp(speedMax / (3.8f * Mathf.Lerp(1f, _overallScale, 0.55f)), 0.3f, 2.5f);
            }
            if (drop != null)
            {
                float dropMax = drop.main.startSize.constantMax;
                _dropletSizeMul = Mathf.Clamp(dropMax / (0.054f * _overallScale), 0.3f, 3.0f);
                _spreadMul = Mathf.Clamp(drop.shape.angle / 11.5f, 0.3f, 2.5f);
            }
            if (mist != null)
            {
                float mistMax = mist.main.startSize.constantMax;
                _mistRippleSizeMul = Mathf.Clamp(mistMax / (0.078f * _overallScale), 0.3f, 3.0f);
            }
        }

        private bool HasAllMaterials()
        {
            if (_entries == null) return false;
            for (int i = 0; i < _entries.Length; i++)
            {
                if (_entries[i].Mat == null) return false;
            }
            return true;
        }

        private void OnGUI()
        {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.LabelField("VRC Hose Water - 一括カスタム (色・大きさ)", EditorStyles.boldLabel);
            EditorGUILayout.Space(4);

            if (!HasAllMaterials())
            {
                EditorGUILayout.HelpBox(
                    "まだ水マテリアル (Materials/M_Water*.mat) が生成されていません。\n下のボタンで Prefab とマテリアルを作成してください。",
                    MessageType.Warning
                );
                if (GUILayout.Button("マテリアル＆Prefab を生成する (Rich PC)", GUILayout.Height(30)))
                {
                    VRCHoseWaterBuilder.BuildRichPcPrefab();
                    RefreshMaterials();
                    ReadCurrentValuesFromCore();
                    AutoFindSceneTarget();
                    ReadCurrentSizeFromTarget();
                }
                EditorGUILayout.EndScrollView();
                return;
            }

            // Scene cleanup & refresh bar
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("シーン内の仮ホース(HoseVisual)を削除", GUILayout.Height(24)))
            {
                int removed = RemoveDummyHoseInOpenScenes();
                ShowNotification(new GUIContent(removed > 0 ? $"仮ホースを {removed} 個削除しました" : "シーンに仮ホースはありません"));
            }
            if (GUILayout.Button("再読み込み", GUILayout.Width(80), GUILayout.Height(24)))
            {
                RefreshMaterials();
                ReadCurrentValuesFromCore();
                AutoFindSceneTarget();
                ReadCurrentSizeFromTarget();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);

            // =========================================================================
            // SECTION 1: SIZE & POWER CONTROLS
            // =========================================================================
            _showSizeSection = EditorGUILayout.Foldout(_showSizeSection, "大きさ・太さ・勢い 一括調整 (全7レイヤー連動)", true, EditorStyles.foldoutHeader);
            if (_showSizeSection)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                EditorGUILayout.BeginHorizontal();
                _sceneTarget = (GameObject)EditorGUILayout.ObjectField("シーン対象 (即時反映)", _sceneTarget, typeof(GameObject), true);
                if (GUILayout.Button("自動検索", GUILayout.Width(68)))
                {
                    _sceneTarget = null;
                    AutoFindSceneTarget();
                    ReadCurrentSizeFromTarget();
                }
                EditorGUILayout.EndHorizontal();

                if (_sceneTarget == null)
                {
                    EditorGUILayout.HelpBox(
                        "シーンに VRCHoseWater が見つかりません。Prefab へ直接保存することもできます（Unity の Scale ツールでも拡縮可能です）。",
                        MessageType.Info
                    );
                }

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("サイズプリセット", EditorStyles.miniBoldLabel);
                DrawPresetRow(
                    "ミニ (0.45x)", () => ApplySizePreset(0.45f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f),
                    "標準 (1.0x)", () => ApplySizePreset(1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f)
                );
                DrawPresetRow(
                    "太め・豪快 (1.5x)", () => ApplySizePreset(1.35f, 1.35f, 1.25f, 1.25f, 1.15f, 1.15f),
                    "超ワイド飛び散り", () => ApplySizePreset(1.0f, 1.10f, 1.35f, 1.20f, 1.05f, 1.75f)
                );

                EditorGUILayout.Space(6);
                EditorGUI.BeginChangeCheck();

                _overallScale = EditorGUILayout.Slider("全体の大きさ (Overall Scale)", _overallScale, 0.20f, 3.00f);
                _streamThickness = EditorGUILayout.Slider("水流の太さ (Stream Thickness)", _streamThickness, 0.30f, 3.00f);
                _dropletSizeMul = EditorGUILayout.Slider("しぶき・粒の大きさ (Droplet Size)", _dropletSizeMul, 0.30f, 3.00f);
                _mistRippleSizeMul = EditorGUILayout.Slider("霧・波紋の大きさ (Mist & Ripple)", _mistRippleSizeMul, 0.30f, 3.00f);
                _speedMul = EditorGUILayout.Slider("飛距離・水圧 (Speed / Range)", _speedMul, 0.30f, 2.50f);
                _spreadMul = EditorGUILayout.Slider("飛び散りの広がり (Spread Angle)", _spreadMul, 0.30f, 2.50f);

                if (EditorGUI.EndChangeCheck())
                {
                    if (_sceneTarget != null)
                    {
                        ApplySizeToHierarchy(_sceneTarget, true);
                    }
                }

                EditorGUILayout.Space(6);
                _syncSizeToPrefabsOnSave = EditorGUILayout.Toggle("Prefab 保存時に RichPC / Lightweight 両方へ反映", _syncSizeToPrefabsOnSave);

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("この大きさを Prefab に保存", GUILayout.Height(26)))
                {
                    if (_sceneTarget != null)
                    {
                        ApplySizeToHierarchy(_sceneTarget, true);
                    }
                    int updated = ApplySizeToProjectPrefabs(_syncSizeToPrefabsOnSave);
                    ShowNotification(new GUIContent(updated > 0 ? $"Prefab ({updated}個) に大きさを保存しました" : "対象 Prefab が見つかりません"));
                }
                if (GUILayout.Button("1.0x に戻す", GUILayout.Width(88), GUILayout.Height(26)))
                {
                    ApplySizePreset(1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f);
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.Space(10);

            // =========================================================================
            // SECTION 2: COLOR & LOOK CONTROLS
            // =========================================================================
            _showColorSection = EditorGUILayout.Foldout(_showColorSection, "色・濃さ・ツヤ 一括調整 (5マテリアル同時反映)", true, EditorStyles.foldoutHeader);
            if (_showColorSection)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                EditorGUILayout.LabelField("カラープリセット", EditorStyles.miniBoldLabel);
                DrawPresetRow(
                    "クリア水 (標準)", () => ApplyColorPreset(new Color(0.76f, 0.93f, 1.00f), true, 0.65f, Color.white, 1.00f, 1.00f, 1.00f, 0.62f),
                    "白濁・ミルク", () => ApplyColorPreset(new Color(0.97f, 0.97f, 0.99f), true, 0.80f, Color.white, 1.55f, 1.25f, 0.80f, 0.58f)
                );
                DrawPresetRow(
                    "ゴールド / イエロー", () => ApplyColorPreset(new Color(1.00f, 0.85f, 0.24f), true, 0.50f, new Color(1.00f, 0.97f, 0.85f), 1.15f, 1.05f, 1.15f, 0.55f),
                    "ピンク / ローズ", () => ApplyColorPreset(new Color(1.00f, 0.45f, 0.74f), true, 0.55f, new Color(1.00f, 0.92f, 0.97f), 1.20f, 1.05f, 1.10f, 0.55f)
                );
                DrawPresetRow(
                    "レッド / ワイン", () => ApplyColorPreset(new Color(0.92f, 0.12f, 0.16f), true, 0.35f, new Color(1.00f, 0.88f, 0.88f), 1.38f, 0.95f, 1.15f, 0.52f),
                    "エメラルド / ソーダ", () => ApplyColorPreset(new Color(0.32f, 0.96f, 0.78f), true, 0.58f, Color.white, 1.08f, 1.05f, 1.10f, 0.58f)
                );
                DrawPresetRow(
                    "パープル / マジック", () => ApplyColorPreset(new Color(0.66f, 0.34f, 1.00f), true, 0.52f, new Color(0.95f, 0.90f, 1.00f), 1.22f, 1.10f, 1.20f, 0.52f),
                    "ネオンシアン", () => ApplyColorPreset(new Color(0.18f, 0.90f, 1.00f), true, 0.55f, Color.white, 1.15f, 1.15f, 1.25f, 0.48f)
                );

                EditorGUILayout.Space(6);
                EditorGUI.BeginChangeCheck();

                _waterColor = EditorGUILayout.ColorField(new GUIContent("メインの色 (Water Tint)"), _waterColor, true, false, false);
                _autoLinkFoamColor = EditorGUILayout.Toggle("泡・しぶき色をメイン色に自動連動", _autoLinkFoamColor);

                if (_autoLinkFoamColor)
                {
                    EditorGUI.indentLevel++;
                    _foamWhiteness = EditorGUILayout.Slider("泡の白さブレンド", _foamWhiteness, 0.0f, 1.0f);
                    _foamColor = Color.Lerp(_waterColor, Color.white, _foamWhiteness);
                    using (new EditorGUI.DisabledScope(true))
                    {
                        EditorGUILayout.ColorField("泡・しぶき色 (自動)", _foamColor);
                    }
                    EditorGUI.indentLevel--;
                }
                else
                {
                    _foamColor = EditorGUILayout.ColorField(new GUIContent("泡・しぶき色 (Foam Tint)"), _foamColor, true, false, false);
                }

                _specularColor = EditorGUILayout.ColorField(new GUIContent("光沢ハイライト色 (Specular)"), _specularColor, true, false, false);

                EditorGUILayout.Space(6);
                _opacityMultiplier = EditorGUILayout.Slider("濃さ / 不透明度 (透け ↔ 白濁)", _opacityMultiplier, 0.25f, 2.20f);
                _foamMultiplier = EditorGUILayout.Slider("泡・しぶきのくっきり度", _foamMultiplier, 0.0f, 2.00f);
                _specularMultiplier = EditorGUILayout.Slider("ツヤ・光沢の強さ", _specularMultiplier, 0.0f, 2.20f);
                _lightingInfluence = EditorGUILayout.Slider("ワールド環境光への馴染み", _lightingInfluence, 0.0f, 1.0f);

                if (EditorGUI.EndChangeCheck())
                {
                    ApplyToAllMaterials();
                }

                EditorGUILayout.Space(6);
                if (GUILayout.Button("色の変更をマテリアルへ保存 (Save Assets)", GUILayout.Height(26)))
                {
                    ApplyToAllMaterials();
                    AssetDatabase.SaveAssets();
                    _materialsDirty = false;
                    ShowNotification(new GUIContent("5つのマテリアルを保存しました"));
                }

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.Space(12);

            // =========================================================================
            // SECTION 3: DUPLICATE VARIANT (COLOR + SIZE)
            // =========================================================================
            EditorGUILayout.LabelField("現在の色＋大きさで別名 Prefab 複製保存 (任意)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "元の設定を残したまま、現在の色と大きさを焼き込んだ別バリエーション Prefab＆マテリアルセットを作成できます。",
                MessageType.None
            );
            EditorGUILayout.BeginHorizontal();
            _variantName = EditorGUILayout.TextField("バリエーション名", _variantName);
            if (GUILayout.Button("別名で複製保存", GUILayout.Width(110)))
            {
                DuplicateVariant(_variantName);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);
            EditorGUILayout.EndScrollView();
        }

        private void DrawPresetRow(string labelA, System.Action actionA, string labelB, System.Action actionB)
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(labelA, GUILayout.Height(23))) actionA?.Invoke();
            if (GUILayout.Button(labelB, GUILayout.Height(23))) actionB?.Invoke();
            EditorGUILayout.EndHorizontal();
        }

        private void ApplySizePreset(float overall, float streamThick, float dropSize, float mistSize, float speed, float spread)
        {
            _overallScale = overall;
            _streamThickness = streamThick;
            _dropletSizeMul = dropSize;
            _mistRippleSizeMul = mistSize;
            _speedMul = speed;
            _spreadMul = spread;
            if (_sceneTarget != null)
            {
                ApplySizeToHierarchy(_sceneTarget, true);
            }
        }

        private void ApplySizeToHierarchy(GameObject root, bool recordUndo)
        {
            if (root == null) return;

            var allPs = root.GetComponentsInChildren<ParticleSystem>(true);
            var allRend = root.GetComponentsInChildren<ParticleSystemRenderer>(true);
            if (recordUndo && allPs.Length > 0)
            {
                Undo.RecordObjects(allPs, "Resize VRC Hose Water");
                if (allRend.Length > 0) Undo.RecordObjects(allRend, "Resize VRC Hose Water Renderers");
            }

            float s = _overallScale;
            float st = _streamThickness;
            float ds = _dropletSizeMul;
            float ms = _mistRippleSizeMul;
            float sp = _speedMul;
            float ang = _spreadMul;
            float spdScale = Mathf.Lerp(1f, s, 0.55f);
            float gravScale = Mathf.Lerp(1f, s, 0.35f);

            // Ensure root also uses Hierarchy scaling
            var rootPs = root.GetComponent<ParticleSystem>();
            if (rootPs != null)
            {
                var rm = rootPs.main;
                rm.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }

            // 01_CoreStream
            var core = FindChildPS(root.transform, "01_CoreStream");
            if (core != null)
            {
                var main = core.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.startSize = new ParticleSystem.MinMaxCurve(0.022f * s * st, 0.031f * s * st);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3.2f * spdScale * sp, 3.8f * spdScale * sp);
                main.gravityModifier = new ParticleSystem.MinMaxCurve(0.82f * gravScale);

                var shape = core.shape;
                shape.radius = 0.0032f * s * st;
                shape.angle = Mathf.Clamp(1.8f * Mathf.Lerp(1f, ang, 0.35f), 0.2f, 25f);

                var noise = core.noise;
                noise.strength = new ParticleSystem.MinMaxCurve(0.07f * s);

                var trails = core.trails;
                trails.sizeAffectsWidth = true;
                trails.minVertexDistance = Mathf.Max(0.008f, 0.016f * s);
                trails.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0.00f, 0.30f),
                    new Keyframe(0.28f, 0.46f),
                    new Keyframe(0.75f, 0.36f),
                    new Keyframe(1.00f, 0.10f)
                ));

                var rend = core.GetComponent<ParticleSystemRenderer>();
                if (rend != null) rend.velocityScale = 0.048f;
            }

            // 02_FlyingDroplets
            var drop = FindChildPS(root.transform, "02_FlyingDroplets");
            if (drop != null)
            {
                var main = drop.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.startSize = new ParticleSystem.MinMaxCurve(0.021f * s * ds, 0.054f * s * ds);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f * spdScale * sp, 4.2f * spdScale * sp);
                main.gravityModifier = new ParticleSystem.MinMaxCurve(0.88f * gravScale);

                var shape = drop.shape;
                shape.radius = 0.005f * s * Mathf.Lerp(1f, st, 0.5f);
                shape.angle = Mathf.Clamp(11.5f * ang, 1.0f, 55f);

                var noise = drop.noise;
                noise.strength = new ParticleSystem.MinMaxCurve(0.32f * s * Mathf.Lerp(1f, ang, 0.5f));
            }

            // 03_SplashStreaks
            var streak = FindChildPS(root.transform, "03_SplashStreaks");
            if (streak != null)
            {
                var main = streak.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.startSize = new ParticleSystem.MinMaxCurve(0.018f * s * ds, 0.041f * s * ds);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f * spdScale * sp, 4.3f * spdScale * sp);
                main.gravityModifier = new ParticleSystem.MinMaxCurve(0.84f * gravScale);

                var shape = streak.shape;
                shape.radius = 0.0045f * s * Mathf.Lerp(1f, st, 0.5f);
                shape.angle = Mathf.Clamp(6.2f * ang, 0.8f, 45f);

                var noise = streak.noise;
                noise.strength = new ParticleSystem.MinMaxCurve(0.20f * s * Mathf.Lerp(1f, ang, 0.5f));

                var rend = streak.GetComponent<ParticleSystemRenderer>();
                if (rend != null) rend.velocityScale = 0.034f;
            }

            // 04_FineMist
            var mist = FindChildPS(root.transform, "04_FineMist");
            if (mist != null)
            {
                var main = mist.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.startSize = new ParticleSystem.MinMaxCurve(0.036f * s * ms, 0.078f * s * ms);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f * spdScale * sp, 2.8f * spdScale * sp);
                main.gravityModifier = new ParticleSystem.MinMaxCurve(0.12f * gravScale);

                var shape = mist.shape;
                shape.radius = 0.0065f * s * Mathf.Lerp(1f, st, 0.5f);
                shape.angle = Mathf.Clamp(13.0f * ang, 2.0f, 65f);

                var noise = mist.noise;
                noise.strength = new ParticleSystem.MinMaxCurve(0.16f * s);
            }

            // 05_ImpactSplash
            var impactSplash = FindChildPS(root.transform, "05_ImpactSplash");
            if (impactSplash != null)
            {
                var main = impactSplash.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.startSize = new ParticleSystem.MinMaxCurve(0.022f * s * ds, 0.054f * s * ds);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.75f * spdScale * Mathf.Lerp(1f, sp, 0.65f), 2.0f * spdScale * Mathf.Lerp(1f, sp, 0.65f));
                main.gravityModifier = new ParticleSystem.MinMaxCurve(0.88f * gravScale);

                var shape = impactSplash.shape;
                shape.radius = 0.008f * s * Mathf.Lerp(1f, st, 0.5f);

                var rend = impactSplash.GetComponent<ParticleSystemRenderer>();
                if (rend != null) rend.velocityScale = 0.032f;
            }

            // 06_ImpactMist
            var impactMist = FindChildPS(root.transform, "06_ImpactMist");
            if (impactMist != null)
            {
                var main = impactMist.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.startSize = new ParticleSystem.MinMaxCurve(0.046f * s * ms, 0.091f * s * ms);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.20f * spdScale * Mathf.Lerp(1f, sp, 0.5f), 0.72f * spdScale * Mathf.Lerp(1f, sp, 0.5f));
                main.gravityModifier = new ParticleSystem.MinMaxCurve(0.07f * gravScale);

                var shape = impactMist.shape;
                shape.radius = 0.013f * s * Mathf.Lerp(1f, st, 0.5f);
            }

            // 07_ImpactRipple
            var impactRipple = FindChildPS(root.transform, "07_ImpactRipple");
            if (impactRipple != null)
            {
                var main = impactRipple.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.startSize = new ParticleSystem.MinMaxCurve(0.039f * s * ms, 0.068f * s * ms);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.020f * Mathf.Max(0.4f, s));

                var shape = impactRipple.shape;
                shape.radius = 0.005f * s * Mathf.Lerp(1f, st, 0.5f);
            }

            foreach (var ps in allPs)
            {
                EditorUtility.SetDirty(ps);
                if (recordUndo && PrefabUtility.IsPartOfPrefabInstance(ps))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(ps);
                }
            }
            foreach (var r in allRend)
            {
                EditorUtility.SetDirty(r);
                if (recordUndo && PrefabUtility.IsPartOfPrefabInstance(r))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
            }

            SceneView.RepaintAll();
        }

        private int ApplySizeToProjectPrefabs(bool bothPresets)
        {
            if (string.IsNullOrEmpty(_rootPath)) return 0;

            var paths = new List<string>();
            string richPath = _rootPath + "/Prefabs/VRCHoseWater_RichPC.prefab";
            string lightPath = _rootPath + "/Prefabs/VRCHoseWater_Lightweight.prefab";

            // If sceneTarget is an instance of a specific prefab (e.g. a custom variant), include it!
            if (_sceneTarget != null && PrefabUtility.IsPartOfAnyPrefab(_sceneTarget))
            {
                string srcPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(_sceneTarget);
                if (!string.IsNullOrEmpty(srcPath) && !paths.Contains(srcPath))
                {
                    paths.Add(srcPath);
                }
            }

            if (bothPresets || paths.Count == 0)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(richPath) != null && !paths.Contains(richPath))
                    paths.Add(richPath);
                if (bothPresets && AssetDatabase.LoadAssetAtPath<GameObject>(lightPath) != null && !paths.Contains(lightPath))
                    paths.Add(lightPath);
            }

            int updated = 0;
            foreach (string path in paths)
            {
                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    ApplySizeToHierarchy(contents, false);
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    updated++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }

            if (updated > 0)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            return updated;
        }

        private static ParticleSystem FindChildPS(Transform root, string childName)
        {
            var all = root.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == childName) return all[i];
            }
            return null;
        }

        private void ApplyColorPreset(Color waterCol, bool autoFoam, float foamWhite, Color specCol, float opMul, float foamMul, float specMul, float lightInf)
        {
            _waterColor = waterCol;
            _autoLinkFoamColor = autoFoam;
            _foamWhiteness = foamWhite;
            _foamColor = autoFoam ? Color.Lerp(waterCol, Color.white, foamWhite) : Color.white;
            _specularColor = specCol;
            _opacityMultiplier = opMul;
            _foamMultiplier = foamMul;
            _specularMultiplier = specMul;
            _lightingInfluence = lightInf;
            ApplyToAllMaterials();
            AssetDatabase.SaveAssets();
            _materialsDirty = false;
        }

        private void ApplyToAllMaterials()
        {
            if (!HasAllMaterials()) return;

            var mats = new UnityEngine.Object[_entries.Length];
            for (int i = 0; i < _entries.Length; i++) mats[i] = _entries[i].Mat;
            Undo.RecordObjects(mats, "Batch Update VRC Hose Water Materials");

            Color mistTint = Color.Lerp(_waterColor, Color.white, 0.35f);

            for (int i = 0; i < _entries.Length; i++)
            {
                var entry = _entries[i];
                var m = entry.Mat;
                bool isMist = entry.FileName.Contains("Mist");

                m.SetColor("_WaterTint", isMist ? mistTint : _waterColor);
                m.SetColor("_FoamTint", _foamColor);
                m.SetColor("_SpecularTint", _specularColor);
                m.SetFloat("_Opacity", Mathf.Clamp(entry.BaseOpacity * _opacityMultiplier, 0.05f, 2.5f));
                m.SetFloat("_BodyStrength", entry.BaseBody);
                m.SetFloat("_FoamStrength", Mathf.Clamp(entry.BaseFoam * _foamMultiplier, 0f, 2.5f));
                m.SetFloat("_SpecularStrength", Mathf.Clamp(entry.BaseSpecular * _specularMultiplier, 0f, 3.0f));
                m.SetFloat("_LightingInfluence", _lightingInfluence);
                EditorUtility.SetDirty(m);
            }

            _materialsDirty = true;
            SceneView.RepaintAll();
        }

        private void SaveIfDirty()
        {
            if (_materialsDirty)
            {
                AssetDatabase.SaveAssets();
                _materialsDirty = false;
            }
        }

        private void DuplicateVariant(string rawName)
        {
            string safeName = SanitizeName(rawName);
            if (string.IsNullOrEmpty(safeName))
            {
                EditorUtility.DisplayDialog("VRC Hose Water", "英数字などの有効なバリエーション名を入力してください。", "OK");
                return;
            }

            string sourcePrefabPath = _rootPath + "/Prefabs/VRCHoseWater_RichPC.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(sourcePrefabPath) == null)
            {
                sourcePrefabPath = _rootPath + "/Prefabs/VRCHoseWater_Lightweight.prefab";
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(sourcePrefabPath) == null)
            {
                EditorUtility.DisplayDialog("VRC Hose Water", "元となる Prefab が見つかりません。先に Prefab を生成してください。", "OK");
                return;
            }

            ApplyToAllMaterials();
            AssetDatabase.SaveAssets();

            string variantMatDir = _rootPath + "/Materials/" + safeName;
            EnsureFolder(variantMatDir);

            var matMap = new Dictionary<Material, Material>();
            for (int i = 0; i < _entries.Length; i++)
            {
                Material srcMat = _entries[i].Mat;
                string dstMatPath = variantMatDir + "/" + _entries[i].FileName;
                Material dstMat = AssetDatabase.LoadAssetAtPath<Material>(dstMatPath);
                if (dstMat == null)
                {
                    dstMat = new Material(srcMat);
                    AssetDatabase.CreateAsset(dstMat, dstMatPath);
                }
                else
                {
                    dstMat.CopyPropertiesFromMaterial(srcMat);
                    EditorUtility.SetDirty(dstMat);
                }
                matMap[srcMat] = dstMat;
            }

            string dstPrefabPath = _rootPath + "/Prefabs/VRCHoseWater_" + safeName + ".prefab";
            GameObject prefabContents = PrefabUtility.LoadPrefabContents(sourcePrefabPath);
            try
            {
                // Apply both current size/power settings and duplicated color materials
                ApplySizeToHierarchy(prefabContents, false);

                var renderers = prefabContents.GetComponentsInChildren<ParticleSystemRenderer>(true);
                foreach (var r in renderers)
                {
                    if (r.sharedMaterial != null && matMap.TryGetValue(r.sharedMaterial, out var mappedMat))
                    {
                        r.sharedMaterial = mappedMat;
                    }
                    if (r.trailMaterial != null && matMap.TryGetValue(r.trailMaterial, out var mappedTrail))
                    {
                        r.trailMaterial = mappedTrail;
                    }
                }
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(prefabContents, dstPrefabPath);
                EditorGUIUtility.PingObject(saved);
                Selection.activeObject = saved;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabContents);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ShowNotification(new GUIContent($"VRCHoseWater_{safeName}.prefab を保存しました"));
            Debug.Log("[VRC Hose Water] Created custom variant prefab: " + dstPrefabPath);
        }

        private static int RemoveDummyHoseInOpenScenes()
        {
            var targets = new List<GameObject>();
            var allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
            foreach (var t in allTransforms)
            {
                if (t == null) continue;
                if (EditorUtility.IsPersistent(t)) continue;
                if (!t.gameObject.scene.IsValid()) continue;
                if (t.name == "HoseVisual")
                {
                    targets.Add(t.gameObject);
                }
            }

            foreach (var go in targets)
            {
                if (go != null)
                {
                    Undo.DestroyObjectImmediate(go);
                }
            }
            SceneView.RepaintAll();
            return targets.Count;
        }

        private static string SanitizeName(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "";
            var chars = new List<char>();
            foreach (char c in input.Trim())
            {
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-')
                {
                    chars.Add(c);
                }
            }
            return new string(chars.ToArray());
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath).Replace("\\", "/");
            string name = Path.GetFileName(assetPath);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
