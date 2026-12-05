#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRCHoseWater.Editor
{
    public static class VRCHoseWaterBuilder
    {
        private const string ShaderName = "VRCHoseWater/RealisticWaterParticle";
        private const string VpmPackageRoot = "Packages/com.alcoinuser.vrc-hose-water";
        private const string DefaultUserOutputRoot = "Assets/VRCHoseWater";

        private struct Preset
        {
            public string PrefabName;
            public float CoreRate;
            public int CoreMax;
            public float CoreTrailRatio;
            public float DropRate;
            public int DropMax;
            public float StreakRate;
            public int StreakMax;
            public float MistRate;
            public int MistMax;
            public int ImpactSplashMax;
            public int ImpactSplashBurstMin;
            public int ImpactSplashBurstMax;
            public float ImpactSplashProb;
            public int ImpactMistMax;
            public float ImpactMistProb;
            public int ImpactRippleMax;
            public float ImpactRippleProb;
        }

        private static readonly Preset RichPcPreset = new Preset
        {
            PrefabName = "VRCHoseWater_RichPC.prefab",
            CoreRate = 85f,
            CoreMax = 180,
            CoreTrailRatio = 0.22f,
            DropRate = 110f,
            DropMax = 320,
            StreakRate = 75f,
            StreakMax = 180,
            MistRate = 38f,
            MistMax = 120,
            ImpactSplashMax = 360,
            ImpactSplashBurstMin = 2,
            ImpactSplashBurstMax = 4,
            ImpactSplashProb = 0.55f,
            ImpactMistMax = 110,
            ImpactMistProb = 0.28f,
            ImpactRippleMax = 70,
            ImpactRippleProb = 0.18f
        };

        // Total MaxParticles = 940 (< 1000 for VRChat PC Avatar Good rank budget)
        private static readonly Preset LightweightPreset = new Preset
        {
            PrefabName = "VRCHoseWater_Lightweight.prefab",
            CoreRate = 62f,
            CoreMax = 130,
            CoreTrailRatio = 0.18f,
            DropRate = 78f,
            DropMax = 240,
            StreakRate = 52f,
            StreakMax = 130,
            MistRate = 26f,
            MistMax = 80,
            ImpactSplashMax = 240,
            ImpactSplashBurstMin = 1,
            ImpactSplashBurstMax = 3,
            ImpactSplashProb = 0.45f,
            ImpactMistMax = 70,
            ImpactMistProb = 0.22f,
            ImpactRippleMax = 50,
            ImpactRippleProb = 0.15f
        };

        [MenuItem("Tools/VRC Hose Water/1. Build Prefab (Rich PC)", false, 10)]
        public static void BuildRichPcPrefab()
        {
            var prefab = BuildPrefabWithPreset(RichPcPreset);
            if (prefab != null)
            {
                EditorGUIUtility.PingObject(prefab);
                Selection.activeObject = prefab;
                Debug.Log("[VRC Hose Water] Built Rich PC Prefab: " + AssetDatabase.GetAssetPath(prefab));
            }
        }

        [MenuItem("Tools/VRC Hose Water/2. Build Prefab (Lightweight - Under 1000 MaxParticles)", false, 11)]
        public static void BuildLightweightPrefab()
        {
            var prefab = BuildPrefabWithPreset(LightweightPreset);
            if (prefab != null)
            {
                EditorGUIUtility.PingObject(prefab);
                Selection.activeObject = prefab;
                Debug.Log("[VRC Hose Water] Built Lightweight Prefab: " + AssetDatabase.GetAssetPath(prefab));
            }
        }

        [MenuItem("Tools/VRC Hose Water/3. Spawn Test Stage in Scene (Floor + Wall, No Hose)", false, 30)]
        public static void SpawnTestStage()
        {
            var prefab = BuildPrefabWithPreset(RichPcPreset);
            if (prefab == null) return;

            var existing = GameObject.Find("VRCHoseWater_TestStage");
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            var stage = new GameObject("VRCHoseWater_TestStage");
            Undo.RegisterCreatedObjectUndo(stage, "Create VRC Hose Water Test Stage");

            // Matte dark slate material for crisp visibility of transparent water & splashes
            Shader stdShader = Shader.Find("Standard") ?? Shader.Find("Diffuse");
            var stageMat = new Material(stdShader);
            stageMat.color = new Color(0.22f, 0.25f, 0.29f, 1f);
            if (stageMat.HasProperty("_Glossiness")) stageMat.SetFloat("_Glossiness", 0.35f);

            var wallMat = new Material(stdShader);
            wallMat.color = new Color(0.32f, 0.36f, 0.40f, 1f);
            if (wallMat.HasProperty("_Glossiness")) wallMat.SetFloat("_Glossiness", 0.25f);

            // Floor collider
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "TestFloor";
            floor.transform.SetParent(stage.transform, false);
            floor.transform.position = new Vector3(0f, -0.05f, 2.5f);
            floor.transform.localScale = new Vector3(8f, 0.1f, 8f);
            floor.GetComponent<Renderer>().sharedMaterial = stageMat;

            // Back wall collider (angled/positioned so turning emitter tests wall bounce!)
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "TestWall";
            wall.transform.SetParent(stage.transform, false);
            wall.transform.position = new Vector3(0f, 1.5f, 2.6f);
            wall.transform.localScale = new Vector3(6f, 3.0f, 0.2f);
            wall.GetComponent<Renderer>().sharedMaterial = wallMat;

            // Side obstacle block to test splashing against edges & elevated surfaces
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "TestObstacleBlock";
            block.transform.SetParent(stage.transform, false);
            block.transform.position = new Vector3(0.55f, 0.35f, 1.35f);
            block.transform.localScale = new Vector3(0.7f, 0.7f, 0.7f);
            block.GetComponent<Renderer>().sharedMaterial = wallMat;

            // Invisible emitter pivot (no hose mesh; rotate this or VRCHoseWater to aim anywhere!)
            var emitterPivot = new GameObject("WaterOrigin_RotateMe");
            emitterPivot.transform.SetParent(stage.transform, false);
            emitterPivot.transform.position = new Vector3(0f, 0.85f, 0f);
            emitterPivot.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);

            // Instantiate Prefab at emitter origin
            var waterInstance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            waterInstance.name = "VRCHoseWater";
            waterInstance.transform.SetParent(emitterPivot.transform, false);
            waterInstance.transform.localPosition = Vector3.zero;
            waterInstance.transform.localRotation = Quaternion.identity;

            Selection.activeGameObject = waterInstance;

            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.LookAt(
                    new Vector3(0f, 0.45f, 1.0f),
                    Quaternion.Euler(18f, -40f, 0f),
                    2.2f
                );
            }

            Debug.Log("[VRC Hose Water] Test stage spawned (no hose visual)! Select 'VRCHoseWater' to preview or rotate 'WaterOrigin_RotateMe' to test splashes.");
        }

        private static GameObject BuildPrefabWithPreset(Preset preset)
        {
            string packageRoot = FindPackageRootPath();
            if (string.IsNullOrEmpty(packageRoot))
            {
                EditorUtility.DisplayDialog(
                    "VRC Hose Water",
                    "VRC Hose Water パッケージのルートパスを検出できませんでした。\nPackages または Assets 配下に正しく導入されているか確認してください。",
                    "OK"
                );
                return null;
            }

            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                AssetDatabase.Refresh();
                shader = Shader.Find(ShaderName);
            }
            if (shader == null)
            {
                EditorUtility.DisplayDialog(
                    "VRC Hose Water",
                    "シェーダー '" + ShaderName + "' が見つかりませんでした。\nShaders/VRCHoseWaterParticle.shader にコンパイルエラーがないか Console を確認してください。",
                    "OK"
                );
                return null;
            }

            string outputRoot = GetOutputRootPath();
            string texDir = packageRoot + "/Textures";
            string matDir = outputRoot + "/Materials";
            string prefabDir = outputRoot + "/Prefabs";
            EnsureAssetFolder(matDir);
            EnsureAssetFolder(prefabDir);

            // 1. Configure texture import settings
            Texture2D texCore = ConfigureAndLoadTexture(texDir + "/T_WaterCore_2x2.png", false);
            Texture2D texTrail = ConfigureAndLoadTexture(texDir + "/T_WaterTrail.png", true);
            Texture2D texDroplets = ConfigureAndLoadTexture(texDir + "/T_WaterDroplets_4x4.png", false);
            Texture2D texMist = ConfigureAndLoadTexture(texDir + "/T_WaterMist_2x2.png", false);
            Texture2D texRipple = ConfigureAndLoadTexture(texDir + "/T_WaterRipple.png", false);

            if (texCore == null || texTrail == null || texDroplets == null || texMist == null || texRipple == null)
            {
                EditorUtility.DisplayDialog(
                    "VRC Hose Water",
                    "Textures フォルダ内の PNG テクスチャが見つかりません。\n5枚のテクスチャが '" + texDir + "' に揃っているか確認してください。",
                    "OK"
                );
                return null;
            }

            // 2. Create or update materials
            Material matCore = CreateOrUpdateMaterial(matDir + "/M_WaterCore.mat", shader, texCore, m =>
            {
                m.SetColor("_WaterTint", new Color(0.76f, 0.93f, 1.0f, 1f));
                m.SetColor("_FoamTint", new Color(0.97f, 0.99f, 1.0f, 1f));
                m.SetColor("_SpecularTint", Color.white);
                m.SetFloat("_Opacity", 1.10f);
                m.SetFloat("_BodyStrength", 1.00f);
                m.SetFloat("_FoamStrength", 1.15f);
                m.SetFloat("_SpecularStrength", 0.95f);
                m.SetVector("_UVScroll", Vector4.zero);
                m.SetVector("_WaveDistort", Vector4.zero);
                m.SetFloat("_LightingInfluence", 0.62f);
                m.SetFloat("_MinAmbient", 0.38f);
                m.SetFloat("_MaxLight", 1.65f);
                m.SetFloat("_UseSoftParticles", 0f);
                m.SetFloat("_CameraOffset", 0f);
            });

            Material matTrail = CreateOrUpdateMaterial(matDir + "/M_WaterTrail.mat", shader, texTrail, m =>
            {
                m.SetColor("_WaterTint", new Color(0.74f, 0.92f, 1.0f, 1f));
                m.SetColor("_FoamTint", new Color(0.96f, 0.99f, 1.0f, 1f));
                m.SetColor("_SpecularTint", Color.white);
                m.SetFloat("_Opacity", 0.95f);
                m.SetFloat("_BodyStrength", 0.95f);
                m.SetFloat("_FoamStrength", 1.05f);
                m.SetFloat("_SpecularStrength", 1.05f);
                m.SetVector("_UVScroll", new Vector4(2.4f, 0f, 0f, 0f));
                m.SetVector("_WaveDistort", new Vector4(0.014f, 10.0f, 12.0f, 0f));
                m.SetFloat("_LightingInfluence", 0.62f);
                m.SetFloat("_MinAmbient", 0.38f);
                m.SetFloat("_MaxLight", 1.65f);
                m.SetFloat("_UseSoftParticles", 0f);
                m.SetFloat("_CameraOffset", 0f);
            });

            Material matDroplets = CreateOrUpdateMaterial(matDir + "/M_WaterDroplets.mat", shader, texDroplets, m =>
            {
                m.SetColor("_WaterTint", new Color(0.80f, 0.95f, 1.0f, 1f));
                m.SetColor("_FoamTint", Color.white);
                m.SetColor("_SpecularTint", Color.white);
                m.SetFloat("_Opacity", 1.25f);
                m.SetFloat("_BodyStrength", 0.95f);
                m.SetFloat("_FoamStrength", 1.35f);
                m.SetFloat("_SpecularStrength", 1.25f);
                m.SetVector("_UVScroll", Vector4.zero);
                m.SetVector("_WaveDistort", Vector4.zero);
                m.SetFloat("_LightingInfluence", 0.58f);
                m.SetFloat("_MinAmbient", 0.42f);
                m.SetFloat("_MaxLight", 1.75f);
                m.SetFloat("_UseSoftParticles", 0f);
                m.SetFloat("_CameraOffset", 0f);
            });

            Material matMist = CreateOrUpdateMaterial(matDir + "/M_WaterMist.mat", shader, texMist, m =>
            {
                m.SetColor("_WaterTint", new Color(0.88f, 0.96f, 1.0f, 1f));
                m.SetColor("_FoamTint", Color.white);
                m.SetColor("_SpecularTint", Color.white);
                m.SetFloat("_Opacity", 0.72f);
                m.SetFloat("_BodyStrength", 0.90f);
                m.SetFloat("_FoamStrength", 0.65f);
                m.SetFloat("_SpecularStrength", 0.15f);
                m.SetVector("_UVScroll", Vector4.zero);
                m.SetVector("_WaveDistort", Vector4.zero);
                m.SetFloat("_LightingInfluence", 0.70f);
                m.SetFloat("_MinAmbient", 0.36f);
                m.SetFloat("_MaxLight", 1.50f);
                m.SetFloat("_UseSoftParticles", 1f);
                m.SetFloat("_SoftParticles", 1.6f);
                m.SetFloat("_CameraOffset", 0f);
            });

            Material matRipple = CreateOrUpdateMaterial(matDir + "/M_WaterRipple.mat", shader, texRipple, m =>
            {
                m.SetColor("_WaterTint", new Color(0.78f, 0.94f, 1.0f, 1f));
                m.SetColor("_FoamTint", Color.white);
                m.SetColor("_SpecularTint", Color.white);
                m.SetFloat("_Opacity", 1.05f);
                m.SetFloat("_BodyStrength", 0.90f);
                m.SetFloat("_FoamStrength", 1.25f);
                m.SetFloat("_SpecularStrength", 1.10f);
                m.SetVector("_UVScroll", Vector4.zero);
                m.SetVector("_WaveDistort", Vector4.zero);
                m.SetFloat("_LightingInfluence", 0.60f);
                m.SetFloat("_MinAmbient", 0.40f);
                m.SetFloat("_MaxLight", 1.65f);
                m.SetFloat("_UseSoftParticles", 0f);
                m.SetFloat("_CameraOffset", 0.015f);
            });

            AssetDatabase.SaveAssets();

            // 3. Build multi-layer ParticleSystem hierarchy in memory then save as Prefab
            GameObject root = new GameObject("VRCHoseWater");
            try
            {
                // Root controller ParticleSystem (zero emission/rendering) allows 1-click Play/Pause of all child layers
                var rootPs = root.AddComponent<ParticleSystem>();
                var rootMain = rootPs.main;
                rootMain.duration = 5f;
                rootMain.loop = true;
                rootMain.playOnAwake = true;
                rootMain.scalingMode = ParticleSystemScalingMode.Hierarchy;
                rootMain.maxParticles = 1;
                var rootEm = rootPs.emission;
                rootEm.enabled = false;
                var rootShape = rootPs.shape;
                rootShape.enabled = false;
                var rootRend = rootPs.GetComponent<ParticleSystemRenderer>();
                rootRend.enabled = false;

                // Layer 1: Core Stream + Continuous Trail
                var corePs = CreateChildPS(root.transform, "01_CoreStream");
                ConfigureCoreStream(corePs, matCore, matTrail, preset);

                // Sub-Emitters under 01_CoreStream (triggered on World Collision!)
                var impactSplashPs = CreateChildPS(corePs.transform, "05_ImpactSplash");
                ConfigureImpactSplash(impactSplashPs, matDroplets, preset);

                var impactMistPs = CreateChildPS(corePs.transform, "06_ImpactMist");
                ConfigureImpactMist(impactMistPs, matMist, preset);

                var impactRipplePs = CreateChildPS(corePs.transform, "07_ImpactRipple");
                ConfigureImpactRipple(impactRipplePs, matRipple, preset);

                // Wire up Collision SubEmitters on 01_CoreStream
                var coreSub = corePs.subEmitters;
                coreSub.enabled = true;
                coreSub.AddSubEmitter(impactSplashPs, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing);
                coreSub.SetSubEmitterEmitProbability(0, preset.ImpactSplashProb);
                coreSub.AddSubEmitter(impactMistPs, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing);
                coreSub.SetSubEmitterEmitProbability(1, preset.ImpactMistProb);
                coreSub.AddSubEmitter(impactRipplePs, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing);
                coreSub.SetSubEmitterEmitProbability(2, preset.ImpactRippleProb);

                // Layer 2: Wide Flying Droplet Clusters (surrounding scatter + floor/wall bounce)
                var dropsPs = CreateChildPS(root.transform, "02_FlyingDroplets");
                ConfigureFlyingDroplets(dropsPs, matDroplets, preset);

                // Layer 3: Torn Stretched Splash Streaks (fast energetic side spray)
                var streaksPs = CreateChildPS(root.transform, "03_SplashStreaks");
                ConfigureSplashStreaks(streaksPs, matDroplets, preset);

                // Layer 4: Delicate Surrounding Water Mist (aerodynamic drag vapor)
                var mistPs = CreateChildPS(root.transform, "04_FineMist");
                ConfigureFineMist(mistPs, matMist, preset);

                string prefabPath = prefabDir + "/" + preset.PrefabName;
                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                return savedPrefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static ParticleSystem CreateChildPS(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go.AddComponent<ParticleSystem>();
        }

        private static void ConfigureCoreStream(ParticleSystem ps, Material matCore, Material matTrail, Preset preset)
        {
            var main = ps.main;
            main.duration = 5f;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.2f, 3.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.031f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.90f, 0.97f, 1.0f, 0.92f),
                new Color(1.0f, 1.0f, 1.0f, 1.0f)
            );
            main.gravityModifier = new ParticleSystem.MinMaxCurve(0.82f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = preset.CoreMax;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(preset.CoreRate);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 1.8f;
            shape.radius = 0.0032f;
            shape.radiusThickness = 0.85f;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.00f, 0.52f),
                new Keyframe(0.14f, 0.88f),
                new Keyframe(0.65f, 1.42f),
                new Keyframe(1.00f, 1.85f)
            ));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeAlphaGradient(
                new GradientAlphaKey(0.75f, 0.00f),
                new GradientAlphaKey(1.00f, 0.06f),
                new GradientAlphaKey(0.92f, 0.78f),
                new GradientAlphaKey(0.00f, 1.00f)
            );

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.07f);
            noise.frequency = 2.2f;
            noise.scrollSpeed = new ParticleSystem.MinMaxCurve(2.5f);
            noise.damping = true;
            noise.octaveCount = 2;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            noise.positionAmount = new ParticleSystem.MinMaxCurve(1.0f);
            noise.sizeAmount = new ParticleSystem.MinMaxCurve(0.12f);

            ConfigureRandomGridTile(ps, 2, 2);

            // Continuous glossy liquid column core via Trails
            var trails = ps.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.PerParticle;
            trails.ratio = preset.CoreTrailRatio;
            trails.lifetime = new ParticleSystem.MinMaxCurve(0.075f);
            trails.minVertexDistance = 0.016f;
            trails.worldSpace = true;
            trails.dieWithParticles = true;
            trails.textureMode = ParticleSystemTrailTextureMode.Tile;
            trails.sizeAffectsWidth = true;
            trails.sizeAffectsLifetime = false;
            trails.inheritParticleColor = true;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.00f, 0.30f),
                new Keyframe(0.28f, 0.46f),
                new Keyframe(0.75f, 0.36f),
                new Keyframe(1.00f, 0.10f)
            ));
            trails.colorOverTrail = MakeAlphaGradient(
                new GradientAlphaKey(0.85f, 0.00f),
                new GradientAlphaKey(0.65f, 0.55f),
                new GradientAlphaKey(0.00f, 1.00f)
            );

            var coll = ps.collision;
            coll.enabled = true;
            coll.type = ParticleSystemCollisionType.World;
            coll.mode = ParticleSystemCollisionMode.Collision3D;
            coll.dampen = new ParticleSystem.MinMaxCurve(0.9f);
            coll.bounce = new ParticleSystem.MinMaxCurve(0.0f);
            coll.lifetimeLoss = new ParticleSystem.MinMaxCurve(1.0f);
            coll.radiusScale = 0.35f;
            coll.quality = ParticleSystemCollisionQuality.High;
            coll.collidesWith = ~0;
            coll.enableDynamicColliders = true;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.048f;
            rend.lengthScale = 1.20f;
            rend.sortMode = ParticleSystemSortMode.Distance;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.sharedMaterial = matCore;
            rend.trailMaterial = matTrail;
        }

        private static void ConfigureFlyingDroplets(ParticleSystem ps, Material matDroplets, Preset preset)
        {
            var main = ps.main;
            main.duration = 5f;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.021f, 0.054f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.88f, 0.96f, 1.0f, 0.85f),
                new Color(1.0f, 1.0f, 1.0f, 1.0f)
            );
            main.gravityModifier = new ParticleSystem.MinMaxCurve(0.88f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = preset.DropMax;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(preset.DropRate);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 11.5f;
            shape.radius = 0.005f;
            shape.radiusThickness = 1.0f;

            // Aerodynamic drag: scattered droplets decelerate naturally in air!
            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = new ParticleSystem.MinMaxCurve(50f);
            lim.dampen = 0f;
            lim.drag = new ParticleSystem.MinMaxCurve(0.35f);
            lim.multiplyDragByParticleSize = false;
            lim.multiplyDragByParticleVelocity = true;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.00f, 0.45f),
                new Keyframe(0.18f, 1.00f),
                new Keyframe(0.80f, 1.15f),
                new Keyframe(1.00f, 0.72f)
            ));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeAlphaGradient(
                new GradientAlphaKey(0.00f, 0.00f),
                new GradientAlphaKey(1.00f, 0.08f),
                new GradientAlphaKey(0.90f, 0.76f),
                new GradientAlphaKey(0.00f, 1.00f)
            );

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-90f * Mathf.Deg2Rad, 90f * Mathf.Deg2Rad);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.32f);
            noise.frequency = 1.8f;
            noise.scrollSpeed = new ParticleSystem.MinMaxCurve(2.0f);
            noise.damping = true;
            noise.octaveCount = 2;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            noise.positionAmount = new ParticleSystem.MinMaxCurve(1.0f);
            noise.rotationAmount = new ParticleSystem.MinMaxCurve(0.30f);

            ConfigureRandomGridTile(ps, 4, 4);

            // Real physical bounce on floors and walls!
            var coll = ps.collision;
            coll.enabled = true;
            coll.type = ParticleSystemCollisionType.World;
            coll.mode = ParticleSystemCollisionMode.Collision3D;
            coll.dampen = new ParticleSystem.MinMaxCurve(0.55f);
            coll.bounce = new ParticleSystem.MinMaxCurve(0.30f, 0.55f);
            coll.lifetimeLoss = new ParticleSystem.MinMaxCurve(0.45f);
            coll.radiusScale = 0.25f;
            coll.quality = ParticleSystemCollisionQuality.High;
            coll.collidesWith = ~0;
            coll.enableDynamicColliders = true;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.sortMode = ParticleSystemSortMode.Distance;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.sharedMaterial = matDroplets;
        }

        private static void ConfigureSplashStreaks(ParticleSystem ps, Material matDroplets, Preset preset)
        {
            var main = ps.main;
            main.duration = 5f;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.78f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 4.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.041f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.90f, 0.97f, 1.0f, 0.88f),
                Color.white
            );
            main.gravityModifier = new ParticleSystem.MinMaxCurve(0.84f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = preset.StreakMax;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(preset.StreakRate);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6.2f;
            shape.radius = 0.0045f;
            shape.radiusThickness = 1.0f;

            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = new ParticleSystem.MinMaxCurve(50f);
            lim.dampen = 0f;
            lim.drag = new ParticleSystem.MinMaxCurve(0.22f);
            lim.multiplyDragByParticleSize = false;
            lim.multiplyDragByParticleVelocity = true;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.00f, 0.50f),
                new Keyframe(0.20f, 1.05f),
                new Keyframe(1.00f, 0.45f)
            ));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeAlphaGradient(
                new GradientAlphaKey(0.00f, 0.00f),
                new GradientAlphaKey(0.95f, 0.06f),
                new GradientAlphaKey(0.78f, 0.72f),
                new GradientAlphaKey(0.00f, 1.00f)
            );

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.20f);
            noise.frequency = 2.4f;
            noise.scrollSpeed = new ParticleSystem.MinMaxCurve(3.0f);
            noise.damping = true;
            noise.octaveCount = 2;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            // Use Row 1 (horizontally elongated torn liquid streaks) from 4x4 atlas
            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = 4;
            tsa.numTilesY = 4;
            tsa.animation = ParticleSystemAnimationType.SingleRow;
            tsa.rowMode = ParticleSystemAnimationRowMode.Custom;
            tsa.rowIndex = 1;
            tsa.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.9999f);

            var coll = ps.collision;
            coll.enabled = true;
            coll.type = ParticleSystemCollisionType.World;
            coll.mode = ParticleSystemCollisionMode.Collision3D;
            coll.dampen = new ParticleSystem.MinMaxCurve(0.65f);
            coll.bounce = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
            coll.lifetimeLoss = new ParticleSystem.MinMaxCurve(0.75f);
            coll.radiusScale = 0.25f;
            coll.quality = ParticleSystemCollisionQuality.High;
            coll.collidesWith = ~0;
            coll.enableDynamicColliders = true;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.034f;
            rend.lengthScale = 1.35f;
            rend.sortMode = ParticleSystemSortMode.Distance;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.sharedMaterial = matDroplets;
        }

        private static void ConfigureFineMist(ParticleSystem ps, Material matMist, Preset preset)
        {
            var main = ps.main;
            main.duration = 5f;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.036f, 0.078f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.92f, 0.98f, 1.0f, 0.85f),
                Color.white
            );
            main.gravityModifier = new ParticleSystem.MinMaxCurve(0.12f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = preset.MistMax;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(preset.MistRate);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 13.0f;
            shape.radius = 0.0065f;
            shape.radiusThickness = 1.0f;

            // Strong air drag makes fine mist hang airily around the stream!
            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = new ParticleSystem.MinMaxCurve(50f);
            lim.dampen = 0f;
            lim.drag = new ParticleSystem.MinMaxCurve(1.45f);
            lim.multiplyDragByParticleSize = false;
            lim.multiplyDragByParticleVelocity = true;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.00f, 0.45f),
                new Keyframe(0.45f, 1.15f),
                new Keyframe(1.00f, 1.85f)
            ));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeAlphaGradient(
                new GradientAlphaKey(0.00f, 0.00f),
                new GradientAlphaKey(0.34f, 0.16f),
                new GradientAlphaKey(0.22f, 0.62f),
                new GradientAlphaKey(0.00f, 1.00f)
            );

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-35f * Mathf.Deg2Rad, 35f * Mathf.Deg2Rad);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.16f);
            noise.frequency = 1.0f;
            noise.scrollSpeed = new ParticleSystem.MinMaxCurve(0.8f);
            noise.damping = true;
            noise.octaveCount = 2;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            ConfigureRandomGridTile(ps, 2, 2);

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.sortMode = ParticleSystemSortMode.Distance;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.sharedMaterial = matMist;
        }

        private static void ConfigureImpactSplash(ParticleSystem ps, Material matDroplets, Preset preset)
        {
            var main = ps.main;
            main.duration = 0.20f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, 2.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.054f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.90f, 0.97f, 1.0f, 0.90f),
                Color.white
            );
            main.gravityModifier = new ParticleSystem.MinMaxCurve(0.88f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = preset.ImpactSplashMax;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(0f);
            em.SetBursts(new[]
            {
                new ParticleSystem.Burst
                {
                    time = 0f,
                    count = new ParticleSystem.MinMaxCurve(preset.ImpactSplashBurstMin, preset.ImpactSplashBurstMax),
                    cycleCount = 1,
                    repeatInterval = 0.01f,
                    probability = 1.0f
                }
            });

            // Wide splash crown centered along hit surface normal (Z+ of Collision SubEmitter)
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 68f;
            shape.radius = 0.008f;
            shape.radiusThickness = 1.0f;

            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = new ParticleSystem.MinMaxCurve(50f);
            lim.dampen = 0f;
            lim.drag = new ParticleSystem.MinMaxCurve(0.55f);
            lim.multiplyDragByParticleSize = false;
            lim.multiplyDragByParticleVelocity = true;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.00f, 0.50f),
                new Keyframe(0.20f, 1.12f),
                new Keyframe(1.00f, 0.72f)
            ));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeAlphaGradient(
                new GradientAlphaKey(0.98f, 0.00f),
                new GradientAlphaKey(0.88f, 0.55f),
                new GradientAlphaKey(0.00f, 1.00f)
            );

            ConfigureRandomGridTile(ps, 4, 4);

            // Secondary bounce when splash droplets fall back onto the floor
            var coll = ps.collision;
            coll.enabled = true;
            coll.type = ParticleSystemCollisionType.World;
            coll.mode = ParticleSystemCollisionMode.Collision3D;
            coll.dampen = new ParticleSystem.MinMaxCurve(0.60f);
            coll.bounce = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
            coll.lifetimeLoss = new ParticleSystem.MinMaxCurve(0.65f);
            coll.radiusScale = 0.22f;
            coll.quality = ParticleSystemCollisionQuality.Medium;
            coll.collidesWith = ~0;
            coll.enableDynamicColliders = true;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.032f;
            rend.lengthScale = 1.15f;
            rend.sortMode = ParticleSystemSortMode.Distance;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.sharedMaterial = matDroplets;
        }

        private static void ConfigureImpactMist(ParticleSystem ps, Material matMist, Preset preset)
        {
            var main = ps.main;
            main.duration = 0.20f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.78f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.20f, 0.72f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.046f, 0.091f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            main.gravityModifier = new ParticleSystem.MinMaxCurve(0.07f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = preset.ImpactMistMax;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(0f);
            em.SetBursts(new[]
            {
                new ParticleSystem.Burst
                {
                    time = 0f,
                    count = new ParticleSystem.MinMaxCurve(1f, 2f),
                    cycleCount = 1,
                    repeatInterval = 0.01f,
                    probability = 1.0f
                }
            });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.013f;

            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = new ParticleSystem.MinMaxCurve(50f);
            lim.dampen = 0f;
            lim.drag = new ParticleSystem.MinMaxCurve(2.0f);
            lim.multiplyDragByParticleSize = false;
            lim.multiplyDragByParticleVelocity = true;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.00f, 0.55f),
                new Keyframe(0.45f, 1.25f),
                new Keyframe(1.00f, 1.90f)
            ));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeAlphaGradient(
                new GradientAlphaKey(0.00f, 0.00f),
                new GradientAlphaKey(0.36f, 0.16f),
                new GradientAlphaKey(0.20f, 0.65f),
                new GradientAlphaKey(0.00f, 1.00f)
            );

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-45f * Mathf.Deg2Rad, 45f * Mathf.Deg2Rad);

            ConfigureRandomGridTile(ps, 2, 2);

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.sortMode = ParticleSystemSortMode.Distance;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.sharedMaterial = matMist;
        }

        private static void ConfigureImpactRipple(ParticleSystem ps, Material matRipple, Preset preset)
        {
            var main = ps.main;
            main.duration = 0.20f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.30f, 0.52f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.020f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.039f, 0.068f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.90f, 0.97f, 1.0f, 0.85f),
                Color.white
            );
            main.gravityModifier = new ParticleSystem.MinMaxCurve(0f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = preset.ImpactRippleMax;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(0f);
            em.SetBursts(new[]
            {
                new ParticleSystem.Burst
                {
                    time = 0f,
                    count = new ParticleSystem.MinMaxCurve(1f),
                    cycleCount = 1,
                    repeatInterval = 0.01f,
                    probability = 1.0f
                }
            });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 0f;
            shape.radius = 0.005f;

            // Gentle drag keeps tiny normal velocity > 0 so Velocity alignment stays locked flush to floor/wall!
            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = new ParticleSystem.MinMaxCurve(50f);
            lim.dampen = 0f;
            lim.drag = new ParticleSystem.MinMaxCurve(2.0f);
            lim.multiplyDragByParticleSize = false;
            lim.multiplyDragByParticleVelocity = true;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.00f, 0.35f),
                new Keyframe(0.35f, 1.05f),
                new Keyframe(1.00f, 1.95f)
            ));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeAlphaGradient(
                new GradientAlphaKey(0.80f, 0.00f),
                new GradientAlphaKey(0.55f, 0.42f),
                new GradientAlphaKey(0.00f, 1.00f)
            );

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            // Velocity alignment faces the quad along hit surface normal (horizontal on floors, vertical on walls!)
            rend.alignment = ParticleSystemRenderSpace.Velocity;
            rend.sortMode = ParticleSystemSortMode.Distance;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.sharedMaterial = matRipple;
        }

        private static void ConfigureRandomGridTile(ParticleSystem ps, int tilesX, int tilesY)
        {
            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = tilesX;
            tsa.numTilesY = tilesY;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.9999f);
        }

        private static ParticleSystem.MinMaxGradient MakeAlphaGradient(params GradientAlphaKey[] alphaKeys)
        {
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                alphaKeys
            );
            return new ParticleSystem.MinMaxGradient(grad);
        }

        private static Texture2D ConfigureAndLoadTexture(string assetPath, bool repeatHorizontal)
        {
            // VPM packages under Packages/ are pre-configured via shipped .meta files and may be read-only
            if (assetPath.StartsWith("Packages/"))
            {
                return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            }

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; dirty = true; }
            if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; dirty = true; }
            if (!importer.sRGBTexture) { importer.sRGBTexture = true; dirty = true; }
            if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; dirty = true; }
            if (importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                dirty = true;
            }

            if (repeatHorizontal)
            {
                if (importer.wrapModeU != TextureWrapMode.Repeat) { importer.wrapModeU = TextureWrapMode.Repeat; dirty = true; }
                if (importer.wrapModeV != TextureWrapMode.Clamp) { importer.wrapModeV = TextureWrapMode.Clamp; dirty = true; }
            }
            else
            {
                if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material CreateOrUpdateMaterial(string assetPath, Shader shader, Texture2D mainTex, System.Action<Material> configure)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetTexture("_MainTex", mainTex);
            configure?.Invoke(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        internal static string FindPackageRootPath()
        {
            if (AssetDatabase.IsValidFolder(VpmPackageRoot))
            {
                return VpmPackageRoot;
            }

            string[] guids = AssetDatabase.FindAssets("VRCHoseWaterBuilder t:MonoScript");
            foreach (string guid in guids)
            {
                string scriptPath = AssetDatabase.GUIDToAssetPath(guid).Replace("\\", "/");
                if (scriptPath.EndsWith("/Editor/VRCHoseWaterBuilder.cs"))
                {
                    return scriptPath.Substring(0, scriptPath.Length - "/Editor/VRCHoseWaterBuilder.cs".Length);
                }
            }

            if (AssetDatabase.IsValidFolder(DefaultUserOutputRoot))
            {
                return DefaultUserOutputRoot;
            }

            return null;
        }

        internal static string GetOutputRootPath()
        {
            string pkgRoot = FindPackageRootPath();
            if (string.IsNullOrEmpty(pkgRoot) || pkgRoot.StartsWith("Packages/"))
            {
                return DefaultUserOutputRoot;
            }
            return pkgRoot;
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
}
#endif
