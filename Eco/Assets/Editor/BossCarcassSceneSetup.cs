#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Eco.Combat;
using Eco.Endgame;
using Eco.Enemies.Boss;
using Eco.Enemies.Perception;
using Eco.UI;

namespace Eco.Editor
{
    public static class BossCarcassSceneSetup
    {
        private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";
        private const string BossFolder = "Assets/Art/Enemies/Boss_Carcass0";
        private const string BossFbxPath = BossFolder + "/boss.fbx";
        private const string BossMaterialsFolder = BossFolder + "/Materials";
        private const string AnimatorPath = BossFolder + "/BossCarcassAnimator.controller";
        private const string PrefabsRoot = "Assets/Prefabs";
        private const string EnemiesPrefabsFolder = "Assets/Prefabs/Enemies";
        private const string BossPrefabPath = EnemiesPrefabsFolder + "/Boss_Carcass0.prefab";

        private const float TargetBossHeight = 3.40f;

        private static readonly Dictionary<string, Vector3> RedTipLocalOffsets = new Dictionary<string, Vector3>
        {
            { "tubo.C", new Vector3(0.02f, 0.24f, -0.01f) },
            { "tubo.L", new Vector3(0.06f, 0.42f, -0.01f) },
            { "tubo.R", new Vector3(-0.02f, 0.42f, -0.02f) }
        };

        [MenuItem("Tools/Eco/Atualizar Fumaça do Boss Carcass-0 (Pontas dos Tubos)")]
        public static void UpdateBossPistonParticlesOnly()
        {
            EnsureFolders();

            Material steamMat = CreateParticleMaterial(isEmber: false);
            Material emberMat = CreateParticleMaterial(isEmber: true);

            // 1. Update Boss_Carcass0.prefab directly
            if (File.Exists(BossPrefabPath))
            {
                GameObject prefabRoot = PrefabUtility.LoadPrefabContents(BossPrefabPath);
                try
                {
                    ConfigureAllPistonParticlesOnHierarchy(prefabRoot, steamMat, emberMat);
                    PrefabUtility.SaveAsPrefabAsset(prefabRoot, BossPrefabPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(prefabRoot);
                }
            }

            // 2. Update live instance in Gameplay.unity if present
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Gameplay")
            {
                if (File.Exists(GameplayScenePath))
                {
                    scene = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Single);
                }
            }

            GameObject bossInScene = GameObject.Find("Boss_Carcass0");
            if (bossInScene != null)
            {
                ConfigureAllPistonParticlesOnHierarchy(bossInScene, steamMat, emberMat);
                EditorUtility.SetDirty(bossInScene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[BossCarcassSceneSetup] Fumaça orgânica e brasas do Boss_Carcass0 atualizadas nas pontas vermelhas dos 3 tubos (prefab + cena).");
        }

        private static void ConfigureAllPistonParticlesOnHierarchy(GameObject bossRoot, Material steamMat, Material emberMat)
        {
            string[] pistonNames = { "tubo.C", "tubo.L", "tubo.R" };
            foreach (string pName in pistonNames)
            {
                Transform pistonBone = FindChildByExactName(bossRoot.transform, pName);
                if (pistonBone == null) continue;

                Vector3 tipOffset = RedTipLocalOffsets.TryGetValue(pName, out Vector3 off) ? off : new Vector3(0f, 0.35f, 0f);

                Transform steamTr = pistonBone.Find($"Steam_{pName}");
                if (steamTr != null && steamTr.TryGetComponent(out ParticleSystem steamPs))
                {
                    ConfigurePistonParticleSystem(steamPs, tipOffset, steamMat, isEmber: false);
                    EditorUtility.SetDirty(steamPs);
                }

                Transform emberTr = pistonBone.Find($"Embers_{pName}");
                if (emberTr != null && emberTr.TryGetComponent(out ParticleSystem emberPs))
                {
                    ConfigurePistonParticleSystem(emberPs, tipOffset, emberMat, isEmber: true);
                    EditorUtility.SetDirty(emberPs);
                }
            }
        }

        [MenuItem("Tools/Eco/Configurar Chefe Carcass-0 (Pavimento 01)")]
        public static void SetupBossCarcass()
        {
            EnsureFolders();

            if (!File.Exists(BossFbxPath))
            {
                Debug.LogError($"[BossCarcassSceneSetup] FBX não encontrado em '{BossFbxPath}'.");
                return;
            }

            ConfigureFbxImport();
            AnimatorController controller = BuildAnimatorController();
            GameObject bossPrefab = BuildBossPrefab(controller);

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Gameplay")
            {
                scene = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Single);
            }

            NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
            if (tri.indices == null || tri.indices.Length == 0)
            {
                NavMeshSurface surface = Object.FindAnyObjectByType<NavMeshSurface>();
                if (surface != null) surface.BuildNavMesh();
            }

            GameObject bossInstance = SpawnBossInPavimento1(bossPrefab);
            ConfigureBreakableColumnsInPavimento1();
            WireEndgameTerminalGating(bossInstance);
            EnsureBossHealthBarUI();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[BossCarcassSceneSetup] Concluído! Prefab='{BossPrefabPath}', Cena='{scene.name}'.");
        }

        private static void EnsureFolders()
        {
            EnsureFolder("Assets", "Prefabs");
            EnsureFolder(PrefabsRoot, "Enemies");
            EnsureFolder(BossFolder, "Materials");
        }

        private static void EnsureFolder(string parent, string child)
        {
            string full = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static void ConfigureFbxImport()
        {
            AssetDatabase.ImportAsset(BossFbxPath, ImportAssetOptions.ForceUpdate);
            ModelImporter importer = AssetImporter.GetAtPath(BossFbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[BossCarcassSceneSetup] Falha ao obter ModelImporter do boss.fbx.");
                return;
            }

            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;

            importer.ExtractTextures(BossMaterialsFolder);
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(BossFbxPath);
            foreach (Object obj in subAssets)
            {
                if (obj is Material mat)
                {
                    string targetMatPath = $"{BossMaterialsFolder}/{SanitizeFileName(mat.name)}.mat";
                    if (!File.Exists(targetMatPath))
                    {
                        AssetDatabase.ExtractAsset(mat, targetMatPath);
                    }
                }
            }

            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }

            for (int i = 0; i < clips.Length; i++)
            {
                string lower = clips[i].name.ToLowerInvariant();
                bool shouldLoop = lower.Contains("idle") || lower.Contains("caminhada") || lower.Contains("investida");
                clips[i].loopTime = shouldLoop;
            }

            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            Shader urpLit = ResolveLitShader();
            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { BossMaterialsFolder });
            foreach (string guid in matGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                if (urpLit != null && mat.shader != urpLit)
                {
                    mat.shader = urpLit;
                }

                // Double-sided rendering prevents mirrored Blender limbs from appearing hollow
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);

                EditorUtility.SetDirty(mat);
            }

            AssetDatabase.SaveAssets();
        }

        private static AnimatorController BuildAnimatorController()
        {
            if (File.Exists(AnimatorPath))
            {
                AssetDatabase.DeleteAsset(AnimatorPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(AnimatorPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsCharging", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Prepare", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Slam", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("CancelAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("PhaseTransition", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            AnimatorControllerParameter animSpeedParam = new AnimatorControllerParameter
            {
                name = "AnimSpeed",
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1f
            };
            controller.AddParameter(animSpeedParam);

            AnimationClip idleClip = FindClip("idle");
            AnimationClip walkClip = FindClip("caminhada");
            AnimationClip prepareClip = FindClip("preparacao");
            AnimationClip slamClip = FindClip("golpe");
            AnimationClip chargeClip = FindClip("investida");
            AnimationClip transitionClip = FindClip("transicao");
            AnimationClip deathClip = FindClip("morte");

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState idleState = sm.AddState("Idle", new Vector3(240, 60, 0));
            idleState.motion = idleClip;
            sm.defaultState = idleState;

            AnimatorState walkState = sm.AddState("Walk", new Vector3(520, 60, 0));
            walkState.motion = walkClip;
            walkState.speedParameterActive = true;
            walkState.speedParameter = "AnimSpeed";

            AnimatorState chargeState = sm.AddState("Charge", new Vector3(380, 190, 0));
            chargeState.motion = chargeClip;
            chargeState.speed = 1.65f;
            chargeState.speedParameterActive = true;
            chargeState.speedParameter = "AnimSpeed";

            AnimatorState prepareState = sm.AddState("Prepare", new Vector3(120, -100, 0));
            prepareState.motion = prepareClip;
            prepareState.speedParameterActive = true;
            prepareState.speedParameter = "AnimSpeed";

            AnimatorState slamState = sm.AddState("Slam", new Vector3(380, -100, 0));
            slamState.motion = slamClip;
            slamState.speedParameterActive = true;
            slamState.speedParameter = "AnimSpeed";

            AnimatorState phaseTransState = sm.AddState("PhaseTransition", new Vector3(640, -100, 0));
            phaseTransState.motion = transitionClip;

            AnimatorState deadState = sm.AddState("Dead", new Vector3(640, 190, 0));
            deadState.motion = deathClip;

            // Idle <-> Walk
            AnimatorStateTransition idleToWalk = idleState.AddTransition(walkState);
            idleToWalk.hasExitTime = false;
            idleToWalk.duration = 0.15f;
            idleToWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            idleToWalk.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCharging");

            AnimatorStateTransition walkToIdle = walkState.AddTransition(idleState);
            walkToIdle.hasExitTime = false;
            walkToIdle.duration = 0.15f;
            walkToIdle.AddCondition(AnimatorConditionMode.Less, 0.08f, "Speed");

            // Idle/Walk <-> Charge
            AnimatorStateTransition idleToCharge = idleState.AddTransition(chargeState);
            idleToCharge.hasExitTime = false;
            idleToCharge.duration = 0.1f;
            idleToCharge.AddCondition(AnimatorConditionMode.If, 0f, "IsCharging");

            AnimatorStateTransition walkToCharge = walkState.AddTransition(chargeState);
            walkToCharge.hasExitTime = false;
            walkToCharge.duration = 0.1f;
            walkToCharge.AddCondition(AnimatorConditionMode.If, 0f, "IsCharging");

            AnimatorStateTransition chargeToIdle = chargeState.AddTransition(idleState);
            chargeToIdle.hasExitTime = false;
            chargeToIdle.duration = 0.14f;
            chargeToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCharging");

            // Any -> Prepare -> Slam -> Idle (or Prepare -> CancelAttack -> Idle)
            AnimatorStateTransition anyToPrepare = sm.AddAnyStateTransition(prepareState);
            anyToPrepare.hasExitTime = false;
            anyToPrepare.canTransitionToSelf = false;
            anyToPrepare.duration = 0.1f;
            anyToPrepare.AddCondition(AnimatorConditionMode.If, 0f, "Prepare");

            AnimatorStateTransition prepareToSlam = prepareState.AddTransition(slamState);
            prepareToSlam.hasExitTime = false;
            prepareToSlam.duration = 0.08f;
            prepareToSlam.AddCondition(AnimatorConditionMode.If, 0f, "Slam");

            AnimatorStateTransition prepareCancelled = prepareState.AddTransition(idleState);
            prepareCancelled.hasExitTime = false;
            prepareCancelled.duration = 0.12f;
            prepareCancelled.AddCondition(AnimatorConditionMode.If, 0f, "CancelAttack");

            AnimatorStateTransition slamToIdle = slamState.AddTransition(idleState);
            slamToIdle.hasExitTime = true;
            slamToIdle.exitTime = 0.94f;
            slamToIdle.duration = 0.15f;

            // Any -> PhaseTransition -> Idle
            AnimatorStateTransition anyToPhase = sm.AddAnyStateTransition(phaseTransState);
            anyToPhase.hasExitTime = false;
            anyToPhase.canTransitionToSelf = false;
            anyToPhase.duration = 0.1f;
            anyToPhase.AddCondition(AnimatorConditionMode.If, 0f, "PhaseTransition");

            AnimatorStateTransition phaseToIdle = phaseTransState.AddTransition(idleState);
            phaseToIdle.hasExitTime = true;
            phaseToIdle.exitTime = 0.94f;
            phaseToIdle.duration = 0.15f;

            // Any -> Dead (terminal)
            AnimatorStateTransition anyToDead = sm.AddAnyStateTransition(deadState);
            anyToDead.hasExitTime = false;
            anyToDead.canTransitionToSelf = false;
            anyToDead.duration = 0.1f;
            anyToDead.AddCondition(AnimatorConditionMode.If, 0f, "Die");

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimationClip FindClip(string keyword)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(BossFbxPath);
            foreach (Object obj in assets)
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    if (clip.name.ToLowerInvariant().Contains(keyword))
                    {
                        return clip;
                    }
                }
            }

            Debug.LogWarning($"[BossCarcassSceneSetup] Clipe contendo '{keyword}' não encontrado em {BossFbxPath}.");
            return null;
        }

        private static GameObject BuildBossPrefab(AnimatorController controller)
        {
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BossFbxPath);
            GameObject root = new GameObject("Boss_Carcass0");

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;

            // Scale to imposing ~3.40m height
            Bounds rawBounds = CalculateHierarchyBounds(model);
            float scaleFactor = rawBounds.size.y > 0.05f ? (TargetBossHeight / rawBounds.size.y) : 1f;
            model.transform.localScale = Vector3.one * scaleFactor;

            Bounds bounds = CalculateHierarchyBounds(model);
            if (Mathf.Abs(bounds.min.y) > 0.02f)
            {
                model.transform.localPosition = new Vector3(0f, -bounds.min.y, 0f);
                bounds = CalculateHierarchyBounds(model);
            }

            float modelHeight = Mathf.Clamp(bounds.size.y, 2.8f, 3.8f);
            float modelRadius = Mathf.Clamp(Mathf.Max(bounds.size.x, bounds.size.z) * 0.34f, 0.85f, 1.25f);

            Animator anim = model.GetComponentInChildren<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;

            CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
            capsule.height = modelHeight;
            capsule.radius = modelRadius;
            capsule.center = new Vector3(0f, modelHeight * 0.5f, 0f);

            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.radius = modelRadius;
            agent.height = modelHeight;
            agent.speed = 2.6f;
            agent.angularSpeed = 240f;
            agent.acceleration = 14f;
            agent.stoppingDistance = 2.6f;

            // EnemyHealth configured to 220 HP (no face visor on Carcass-0)
            EnemyHealth enemyHealth = root.AddComponent<EnemyHealth>();
            {
                SerializedObject so = new SerializedObject(enemyHealth);
                so.FindProperty("maxHealth").floatValue = 220f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // Vision sensor
            EnemyVisionSensor sensor = root.AddComponent<EnemyVisionSensor>();
            {
                SerializedObject so = new SerializedObject(sensor);
                so.FindProperty("viewDistance").floatValue = 28f;
                so.FindProperty("viewAngle").floatValue = 180f;
                so.FindProperty("proximityDetectDistance").floatValue = 14f;
                so.FindProperty("eyeOffset").vector3Value = new Vector3(0f, modelHeight * 0.72f, 0f);
                so.FindProperty("aimVerticalBias").floatValue = 0.05f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // Attach steam + ember ParticleSystems to the 3 rear pistons (tubo.C, tubo.L, tubo.R)
            string[] pistonNames = { "tubo.C", "tubo.L", "tubo.R" };
            List<ParticleSystem> steamList = new List<ParticleSystem>();
            List<ParticleSystem> emberList = new List<ParticleSystem>();

            Material steamMat = CreateParticleMaterial(isEmber: false);
            Material emberMat = CreateParticleMaterial(isEmber: true);

            foreach (string pName in pistonNames)
            {
                Transform pistonBone = FindChildByExactName(model.transform, pName);
                Transform parentTr = pistonBone != null ? pistonBone : root.transform;
                Vector3 tipOffset = RedTipLocalOffsets.TryGetValue(pName, out Vector3 off) ? off : new Vector3(0f, 0.35f, 0f);

                ParticleSystem steam = CreatePistonParticle(parentTr, $"Steam_{pName}", tipOffset, steamMat, isEmber: false);
                ParticleSystem ember = CreatePistonParticle(parentTr, $"Embers_{pName}", tipOffset, emberMat, isEmber: true);

                if (pistonBone == null)
                {
                    float xOff = pName.EndsWith(".L") ? -0.45f : (pName.EndsWith(".R") ? 0.45f : 0f);
                    steam.transform.localPosition = new Vector3(xOff, modelHeight * 0.72f, -0.55f);
                    ember.transform.localPosition = new Vector3(xOff, modelHeight * 0.72f, -0.55f);
                }

                steamList.Add(steam);
                emberList.Add(ember);
            }

            // Overheat back light behind the 3 pistons (Phase 2)
            GameObject backLightGo = new GameObject("OverheatBackLight");
            backLightGo.transform.SetParent(root.transform, false);
            backLightGo.transform.localPosition = new Vector3(0f, modelHeight * 0.68f, -0.85f);
            Light backLight = backLightGo.AddComponent<Light>();
            backLight.type = LightType.Point;
            backLight.color = new Color(1.0f, 0.32f, 0.06f);
            backLight.intensity = 3.5f;
            backLight.range = 5.5f;
            backLight.enabled = false;

            // Sync prepareDuration / slamDuration to actual clip lengths
            AnimationClip prepClip = FindClip("preparacao");
            AnimationClip golpeClip = FindClip("golpe");
            AnimationClip transClip = FindClip("transicao");

            BossCarcassController bossCtrl = root.AddComponent<BossCarcassController>();
            bossCtrl.ConfigureSetup(
                BossCarcassController.DefaultBossId,
                anim,
                steamList.ToArray(),
                emberList.ToArray(),
                backLight);

            {
                SerializedObject so = new SerializedObject(bossCtrl);
                if (prepClip != null) so.FindProperty("prepareDuration").floatValue = prepClip.length;
                if (golpeClip != null) so.FindProperty("slamDuration").floatValue = golpeClip.length;
                if (transClip != null) so.FindProperty("phaseTransitionDuration").floatValue = transClip.length;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, BossPrefabPath);
            Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static ParticleSystem CreatePistonParticle(Transform parent, string name, Vector3 tipLocalOffset, Material mat, bool isEmber)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ConfigurePistonParticleSystem(ps, tipLocalOffset, mat, isEmber);
            return ps;
        }

        private static void ConfigurePistonParticleSystem(ParticleSystem ps, Vector3 tipLocalOffset, Material mat, bool isEmber)
        {
            if (ps == null) return;

            Transform tr = ps.transform;
            tr.localPosition = tipLocalOffset;
            // Pipe bones point along local +Y; rotating -90 on X aligns ParticleSystem +Z straight out of the red nozzle tip
            tr.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            tr.localScale = Vector3.one;

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.maxParticles = isEmber ? 96 : 128;

            if (!isEmber)
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.15f, 1.95f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, 1.45f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.38f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(0.84f, 0.87f, 0.90f, 0.45f);
                main.gravityModifier = -0.22f;

                var emission = ps.emission;
                emission.enabled = true;
                emission.rateOverTime = 16f;

                var shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 14f;
                shape.radius = 0.04f;
                shape.radiusThickness = 1f;

                var limitVel = ps.limitVelocityOverLifetime;
                limitVel.enabled = true;
                limitVel.dampen = 0.15f;
                limitVel.limit = 1.1f;
                limitVel.drag = 1.6f;

                var colorOverLife = ps.colorOverLifetime;
                colorOverLife.enabled = true;
                Gradient grad = new Gradient();
                grad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(Color.white, 0.0f),
                        new GradientColorKey(new Color(0.92f, 0.93f, 0.95f), 1.0f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.0f, 0.00f),
                        new GradientAlphaKey(0.85f, 0.14f),
                        new GradientAlphaKey(0.55f, 0.60f),
                        new GradientAlphaKey(0.0f, 1.00f)
                    });
                colorOverLife.color = new ParticleSystem.MinMaxGradient(grad);

                var sizeOverLife = ps.sizeOverLifetime;
                sizeOverLife.enabled = true;
                AnimationCurve sizeCurve = new AnimationCurve(
                    new Keyframe(0.0f, 0.55f),
                    new Keyframe(0.45f, 1.45f),
                    new Keyframe(1.0f, 2.35f));
                sizeOverLife.size = new ParticleSystem.MinMaxCurve(1.0f, sizeCurve);

                var rotOverLife = ps.rotationOverLifetime;
                rotOverLife.enabled = true;
                rotOverLife.z = new ParticleSystem.MinMaxCurve(-0.85f, 0.85f);

                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = 0.34f;
                noise.frequency = 1.35f;
                noise.scrollSpeed = 0.55f;
                noise.damping = true;
                noise.quality = ParticleSystemNoiseQuality.Low;

                var rend = ps.GetComponent<ParticleSystemRenderer>();
                if (rend != null)
                {
                    rend.renderMode = ParticleSystemRenderMode.Billboard;
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                    if (mat != null) rend.sharedMaterial = mat;
                }
            }
            else
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(1.0f, 0.92f, 0.65f, 1.0f),
                    new Color(1.0f, 0.42f, 0.08f, 1.0f));
                main.gravityModifier = 0.65f;

                var emission = ps.emission;
                emission.enabled = true;
                emission.rateOverTime = 0f;

                var shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 24f;
                shape.radius = 0.04f;

                var colorOverLife = ps.colorOverLifetime;
                colorOverLife.enabled = true;
                Gradient grad = new Gradient();
                grad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1.0f, 0.96f, 0.80f), 0.00f),
                        new GradientColorKey(new Color(1.0f, 0.48f, 0.08f), 0.45f),
                        new GradientColorKey(new Color(0.75f, 0.14f, 0.02f), 1.00f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(1.0f, 0.00f),
                        new GradientAlphaKey(0.9f, 0.65f),
                        new GradientAlphaKey(0.0f, 1.00f)
                    });
                colorOverLife.color = new ParticleSystem.MinMaxGradient(grad);

                var sizeOverLife = ps.sizeOverLifetime;
                sizeOverLife.enabled = true;
                AnimationCurve sizeCurve = new AnimationCurve(
                    new Keyframe(0.0f, 1.0f),
                    new Keyframe(1.0f, 0.18f));
                sizeOverLife.size = new ParticleSystem.MinMaxCurve(1.0f, sizeCurve);

                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = 0.35f;
                noise.frequency = 5.0f;
                noise.scrollSpeed = 1.5f;
                noise.quality = ParticleSystemNoiseQuality.Low;

                var rend = ps.GetComponent<ParticleSystemRenderer>();
                if (rend != null)
                {
                    rend.renderMode = ParticleSystemRenderMode.Stretch;
                    rend.velocityScale = 0.055f;
                    rend.lengthScale = 2.0f;
                    rend.cameraVelocityScale = 0f;
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                    if (mat != null) rend.sharedMaterial = mat;
                }
            }
        }

        private static Material CreateParticleMaterial(bool isEmber)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s == null) s = Shader.Find("Particles/Standard Unlit");
            if (s == null) return null;

            Texture2D tex = isEmber ? EnsureEmberTexture() : EnsureSmokePuffTexture();

            string matName = isEmber ? "Mat_Carcass_Embers.mat" : "Mat_Carcass_Steam.mat";
            string matPath = $"{BossMaterialsFolder}/{matName}";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(s);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != s)
            {
                mat.shader = s;
            }

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);

            if (!isEmber)
            {
                // Transparent Alpha Blend soft smoke
                Color baseCol = new Color(1.0f, 1.0f, 1.0f, 0.85f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseCol);

                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f); // Alpha
                if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
                if (mat.HasProperty("_SoftParticlesEnabled")) mat.SetFloat("_SoftParticlesEnabled", 1f);
                if (mat.HasProperty("_SoftParticlesNearFadeDistance")) mat.SetFloat("_SoftParticlesNearFadeDistance", 0f);
                if (mat.HasProperty("_SoftParticlesFarFadeDistance")) mat.SetFloat("_SoftParticlesFarFadeDistance", 0.6f);

                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.EnableKeyword("_SOFTPARTICLES_ON");
                mat.DisableKeyword("_BLENDMODE_ADD");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                // Transparent Additive HDR glowing embers
                Color hdrCol = new Color(3.8f, 2.2f, 1.0f, 1.0f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdrCol);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdrCol);

                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
                if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
                if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
                if (mat.HasProperty("_SoftParticlesEnabled")) mat.SetFloat("_SoftParticlesEnabled", 0f);

                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.EnableKeyword("_BLENDMODE_ADD");
                mat.DisableKeyword("_SOFTPARTICLES_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D EnsureSmokePuffTexture()
        {
            string texPath = $"{BossMaterialsFolder}/Tex_Carcass_SmokePuff.png";
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);

                    // Multi-octave Perlin fBM for organic billowing cloud silhouette
                    float n1 = Mathf.PerlinNoise((nx + 2.3f) * 2.1f, (ny + 2.3f) * 2.1f);
                    float n2 = Mathf.PerlinNoise((nx + 5.7f) * 4.4f, (ny + 5.7f) * 4.4f);
                    float n3 = Mathf.PerlinNoise((nx + 9.1f) * 8.2f, (ny + 9.1f) * 8.2f);
                    float fbm = n1 * 0.55f + n2 * 0.30f + n3 * 0.15f;

                    // Soft circular envelope with strictly 0 alpha before borders (zero square edges)
                    float radial = Mathf.Clamp01(1f - dist / 0.92f);
                    radial = radial * radial * (3f - 2f * radial); // smoothstep

                    float cloud = Mathf.Clamp01(radial * (0.55f + 0.75f * fbm));
                    float alpha = Mathf.Pow(cloud, 1.35f) * radial;
                    float shade = Mathf.Lerp(0.84f, 1.0f, fbm);

                    tex.SetPixel(x, y, new Color(shade, shade, shade, alpha));
                }
            }

            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), texPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            File.WriteAllBytes(fullPath, png);

            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        private static Texture2D EnsureEmberTexture()
        {
            const string sharedSparkTex = "Assets/Art/VFX/Tex_Spark_SoftDot.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(sharedSparkTex);
            if (existing != null) return existing;

            // Fallback: generate via TerminalSparksSceneSetup if not present
            TerminalSparksSceneSetup.EnsureSparkMaterial();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(sharedSparkTex);
        }

        private static GameObject SpawnBossInPavimento1(GameObject bossPrefab)
        {
            GameObject existing = GameObject.Find("Boss_Carcass0");
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            // Center of Pavimento 01 (Câmara de Prensagem), slightly in front of 'final' terminal (0, 3.35, -9.80)
            Vector3 desiredPos = new Vector3(0f, 0.5f, -1.5f);
            if (NavMesh.SamplePosition(desiredPos, out NavMeshHit hit, 12f, NavMesh.AllAreas))
            {
                desiredPos = hit.position;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab);
            instance.name = "Boss_Carcass0";
            instance.transform.position = desiredPos;
            instance.transform.rotation = Quaternion.LookRotation(Vector3.forward); // Facing into the chamber

            Bounds b = CalculateHierarchyBounds(instance);
            Debug.Log($"[BossCarcassSceneSetup] Spawned 'Boss_Carcass0' at {desiredPos} | height={b.size.y:F2}m.");
            return instance;
        }

        private static void ConfigureBreakableColumnsInPavimento1()
        {
            GameObject colObj = GameObject.Find("colunas quebraveis");
            if (colObj != null)
            {
                BreakableColumn bc = colObj.GetComponent<BreakableColumn>();
                if (bc == null)
                {
                    bc = Undo.AddComponent<BreakableColumn>(colObj);
                }
                EditorUtility.SetDirty(colObj);
                Debug.Log("[BossCarcassSceneSetup] BreakableColumn configurado em 'colunas quebraveis' (30 dano ao boss ao colidir).");
            }
        }

        private static void WireEndgameTerminalGating(GameObject bossInstance)
        {
            EndgameTerminalInteractable terminal = Object.FindAnyObjectByType<EndgameTerminalInteractable>();
            if (terminal == null)
            {
                Debug.LogWarning("[BossCarcassSceneSetup] EndgameTerminalInteractable não encontrado na cena.");
                return;
            }

            EnemyHealth bossHealth = bossInstance != null ? bossInstance.GetComponent<EnemyHealth>() : null;
            SerializedObject so = new SerializedObject(terminal);
            so.FindProperty("bossEnemyHealth").objectReferenceValue = bossHealth;
            so.FindProperty("unlockImmediatelyForTesting").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(terminal);

            Debug.Log("[BossCarcassSceneSetup] Terminal final bloqueado até a morte do Carcass-0.");
        }

        private static void EnsureBossHealthBarUI()
        {
            BossHealthBarUI existing = Object.FindAnyObjectByType<BossHealthBarUI>();
            if (existing == null)
            {
                GameObject go = new GameObject("BossHealthBarUI");
                Undo.RegisterCreatedObjectUndo(go, "Create BossHealthBarUI");
                go.AddComponent<BossHealthBarUI>();
            }
        }

        private static Bounds CalculateHierarchyBounds(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return new Bounds(root.transform.position + Vector3.up * 1.7f, new Vector3(1.8f, 3.4f, 1.8f));
            }

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }
            return b;
        }

        private static Transform FindChildByExactName(Transform parent, string exactName)
        {
            Transform[] children = parent.GetComponentsInChildren<Transform>(true);
            foreach (Transform t in children)
            {
                if (t.name == exactName) return t;
            }
            return null;
        }

        private static Shader ResolveLitShader()
        {
            RenderPipelineAsset activeRP = QualitySettings.renderPipeline != null
                ? QualitySettings.renderPipeline
                : GraphicsSettings.defaultRenderPipeline;
            bool isURP = activeRP != null && activeRP.GetType().Name.Contains("Universal");
            Shader s = isURP ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
            return s != null ? s : Shader.Find("Standard");
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }
            return name.Trim();
        }
    }
}
#endif
