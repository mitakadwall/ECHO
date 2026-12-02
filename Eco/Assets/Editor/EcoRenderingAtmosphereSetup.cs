#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Eco.EditorTools
{
    /// <summary>
    /// Configura de forma padronizada Skybox, Fog, Iluminação/Reflexos coerentes,
    /// Post-Processing (ActionAdventureVolumeProfile) e Occlusion Culling nas cenas jogáveis de ECHO.
    /// </summary>
    public static class EcoRenderingAtmosphereSetup
    {
        public const string SkyboxMaterialPath = "Assets/Settings/Mat_Eco_DarkIndustrial_Skybox.mat";
        public const string VolumeProfilePath = "Assets/Settings/ActionAdventureVolumeProfile.asset";
        public const string TutorialScenePath = "Assets/Scenes/Tutorial.unity";
        public const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";

        private static readonly string[] DynamicNameKeywords =
        {
            "player", "enemy", "boss", "carcass", "watcher", "striker", "turret", "guard",
            "door", "porta", "gate", "portao", "grate", "grade", "breakable", "quebrave",
            "moving", "hazard", "elevator", "elevador", "lift", "pickup", "fragment",
            "energycell", "lever", "alavanca", "cylinder", "cilindro", "projectile", "spark",
            "vfx", "beacon", "camera", "arm", "weapon", "hook", "grabhook"
        };

        [MenuItem("Tools/ECHO/Configurar Atmosfera, Post-Processing, Skybox, Fog e Occlusion")]
        public static void RunFullSetupMenu()
        {
            string report = RunFullSetup();
            Debug.Log(report);
        }

        public static string RunFullSetup()
        {
            var report = new StringBuilder();
            report.AppendLine("[ECHO Rendering Setup] Iniciando configuração...");

            Material skyboxMat = EnsureDarkIndustrialSkybox();
            report.AppendLine($"- Skybox criado/atualizado: {SkyboxMaterialPath}");

            VolumeProfile profile = ConfigureActionAdventureVolumeProfile();
            report.AppendLine($"- VolumeProfile configurado: {VolumeProfilePath} ({profile.components.Count} overrides)");

            string originalScenePath = SceneManager.GetActiveScene().path;

            ConfigureScene(
                TutorialScenePath,
                skyboxMat,
                profile,
                fogColor: new Color(0.14f, 0.19f, 0.26f, 1f),
                fogDensity: 0.0045f,
                ambientSky: new Color(0.38f, 0.44f, 0.54f, 1f),
                ambientEquator: new Color(0.28f, 0.33f, 0.40f, 1f),
                ambientGround: new Color(0.18f, 0.20f, 0.24f, 1f),
                report: report);

            ConfigureScene(
                GameplayScenePath,
                skyboxMat,
                profile,
                fogColor: new Color(0.14f, 0.19f, 0.26f, 1f),
                fogDensity: 0.0035f,
                ambientSky: new Color(0.40f, 0.46f, 0.56f, 1f),
                ambientEquator: new Color(0.30f, 0.35f, 0.42f, 1f),
                ambientGround: new Color(0.20f, 0.22f, 0.26f, 1f),
                report: report);

            if (!string.IsNullOrEmpty(originalScenePath) && System.IO.File.Exists(originalScenePath))
            {
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            report.AppendLine("[ECHO Rendering Setup] Concluído com sucesso!");
            return report.ToString();
        }

        public static Material EnsureDarkIndustrialSkybox()
        {
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader == null)
                throw new InvalidOperationException("Shader 'Skybox/Procedural' não encontrado.");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMaterialPath);
            if (mat == null)
            {
                mat = new Material(skyShader);
                AssetDatabase.CreateAsset(mat, SkyboxMaterialPath);
            }
            else if (mat.shader != skyShader)
            {
                mat.shader = skyShader;
            }

            mat.SetInt("_SunDisk", 0); // None
            mat.SetFloat("_SunSize", 0.0f);
            mat.SetFloat("_SunSizeConvergence", 5.0f);
            mat.SetFloat("_AtmosphereThickness", 0.65f);
            mat.SetColor("_SkyTint", new Color(0.35f, 0.44f, 0.56f, 1f));
            mat.SetColor("_GroundColor", new Color(0.18f, 0.22f, 0.28f, 1f));
            mat.SetFloat("_Exposure", 1.15f);
            mat.DisableKeyword("_SUNDISK_HIGH_QUALITY");
            mat.DisableKeyword("_SUNDISK_SIMPLE");
            mat.EnableKeyword("_SUNDISK_NONE");

            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        public static VolumeProfile ConfigureActionAdventureVolumeProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            // Limpar slots nulos/corrompidos (como {fileID: 0})
            profile.components.RemoveAll(c => c == null);

            // 1. Tonemapping (Neutral — mantém sombras e meios-tons bem iluminados sem esmagar)
            var tonemapping = GetOrAddOverride<Tonemapping>(profile);
            tonemapping.active = true;
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.Neutral;

            // 2. Bloom (realce limpo nos emissivos HDR ciano/vermelho/âmbar/verde/roxo)
            var bloom = GetOrAddOverride<Bloom>(profile);
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 0.95f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.45f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.6f;
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = true;

            // 3. Color Adjustments (claro, nítido e sem escurecer sombras)
            var colorAdj = GetOrAddOverride<ColorAdjustments>(profile);
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.65f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 0f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 5f;
            colorAdj.colorFilter.overrideState = true;
            colorAdj.colorFilter.value = Color.white;

            // 4. Remover SplitToning (estava escurecendo as sombras)
            if (profile.Has<SplitToning>())
            {
                profile.Remove<SplitToning>();
            }

            // 5. Vignette (muito sutil)
            var vignette = GetOrAddOverride<Vignette>(profile);
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.12f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.5f;
            vignette.color.overrideState = true;
            vignette.color.value = new Color(0.05f, 0.08f, 0.12f, 1f);

            // 6. Chromatic Aberration (muito sutil)
            var ca = GetOrAddOverride<ChromaticAberration>(profile);
            ca.active = true;
            ca.intensity.overrideState = true;
            ca.intensity.value = 0.03f;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static T GetOrAddOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var existing))
                return existing;

            var added = profile.Add<T>(false);
            if (!AssetDatabase.IsSubAsset(added))
            {
                AssetDatabase.AddObjectToAsset(added, profile);
            }
            return added;
        }

        private static void ConfigureScene(
            string scenePath,
            Material skyboxMat,
            VolumeProfile profile,
            Color fogColor,
            float fogDensity,
            Color ambientSky,
            Color ambientEquator,
            Color ambientGround,
            StringBuilder report)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // 1. Skybox, Fog & Ambient Trilight
            RenderSettings.skybox = skyboxMat;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1.0f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;

            // 2. Global Volume
            Volume globalVol = FindOrCreateGlobalVolume(profile);

            // 3. Main Camera (Skybox clear, Post-Processing, Occlusion Culling, Volume Mask)
            Camera cam = Camera.main;
            if (cam == null)
                cam = UnityEngine.Object.FindAnyObjectByType<Camera>();

            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.backgroundColor = fogColor;
                cam.useOcclusionCulling = true;

                if (!cam.TryGetComponent<UniversalAdditionalCameraData>(out var camData))
                    camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();

                camData.renderPostProcessing = true;
                camData.volumeLayerMask |= (1 << globalVol.gameObject.layer);
                EditorUtility.SetDirty(cam);
                EditorUtility.SetDirty(camData);
            }

            // 4. Marcar geometria estática para Occlusion Culling e calcular bounds do cenário
            int occluders = 0;
            int occludees = 0;
            bool hasBounds = false;
            Bounds sceneBounds = new Bounds();

            var renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include);
            foreach (var mr in renderers)
            {
                if (mr == null || mr.gameObject == null) continue;

                // Limpar flags antigos de oclusão primeiro para evitar lixo de bakes anteriores
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(mr.gameObject);
                flags &= ~(StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

                if (IsDynamicOrExcluded(mr.gameObject))
                {
                    GameObjectUtility.SetStaticEditorFlags(mr.gameObject, flags);
                    continue;
                }

                bool isTransparent = HasTransparentMaterial(mr);

                // Todo objeto estático de cenário pode ser Occludee (pode ser ocultado atrás de paredes grandes)
                flags |= StaticEditorFlags.OccludeeStatic;
                occludees++;

                // Apenas paredes/pisos/tetos opacos, grandes e espessos devem ser OccluderStatic
                // (evita que grades, passarelas, corrimãos ou malhas finas escondam objetos visíveis)
                if (!isTransparent && IsValidLargeOccluder(mr))
                {
                    flags |= StaticEditorFlags.OccluderStatic;
                    occluders++;
                }

                GameObjectUtility.SetStaticEditorFlags(mr.gameObject, flags);
                EditorUtility.SetDirty(mr.gameObject);

                if (!hasBounds)
                {
                    sceneBounds = mr.bounds;
                    hasBounds = true;
                }
                else
                {
                    sceneBounds.Encapsulate(mr.bounds);
                }
            }

            // 5. Remover Eco_ReflectionProbe (se existir) para usar o reflexo indireto claro do Skybox industrial nos metais
            GameObject existingProbe = GameObject.Find("Eco_ReflectionProbe");
            if (existingProbe != null)
            {
                UnityEngine.Object.DestroyImmediate(existingProbe);
            }

            // 6. Salvar cena antes e depois do Bake de Occlusion Culling
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // 7. Bake de Occlusion Culling seguro para interiores (backfaceThreshold baixo evita sumiço de objetos)
            StaticOcclusionCulling.Clear();
            StaticOcclusionCulling.smallestOccluder = 5.0f;
            StaticOcclusionCulling.smallestHole = 0.25f;
            StaticOcclusionCulling.backfaceThreshold = 5f;
            bool baked = StaticOcclusionCulling.Compute();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            report.AppendLine(
                $"- Cena '{scene.name}': Fog=ON (Exp2, density={fogDensity}), Skybox=DarkIndustrial, " +
                $"GlobalVolume='{globalVol.name}', Occluders={occluders}, Occludees={occludees}, " +
                $"OcclusionBake={(baked ? "OK" : "FAILED")} (umbraSize={StaticOcclusionCulling.umbraDataSize} bytes)");
        }

        private static Volume FindOrCreateGlobalVolume(VolumeProfile profile)
        {
            var volumes = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include);
            Volume target = null;
            foreach (var v in volumes)
            {
                if (v.isGlobal)
                {
                    target = v;
                    break;
                }
            }

            if (target == null)
            {
                var go = new GameObject("GlobalVolume");
                target = go.AddComponent<Volume>();
            }

            target.gameObject.SetActive(true);
            target.gameObject.layer = 0; // Default
            target.enabled = true;
            target.isGlobal = true;
            target.priority = 1f;
            target.weight = 1f;
            target.sharedProfile = profile;
            EditorUtility.SetDirty(target);
            return target;
        }

        private static void ConfigureReflectionProbe(Bounds bounds)
        {
            const string probeName = "Eco_ReflectionProbe";
            GameObject probeGo = GameObject.Find(probeName);
            if (probeGo == null)
            {
                probeGo = new GameObject(probeName);
            }

            probeGo.transform.position = bounds.center;
            var probe = probeGo.GetComponent<ReflectionProbe>();
            if (probe == null)
                probe = probeGo.AddComponent<ReflectionProbe>();

            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.boxProjection = true;
            probe.size = bounds.size + new Vector3(4f, 4f, 4f);
            probe.resolution = 256;
            probe.intensity = 0.85f;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.backgroundColor = RenderSettings.fogColor;
            probe.nearClipPlane = 0.3f;
            probe.farClipPlane = Mathf.Max(80f, bounds.size.magnitude);
            EditorUtility.SetDirty(probe);
        }

        private static bool IsDynamicOrExcluded(GameObject go)
        {
            if (go.GetComponentInParent<Rigidbody>() != null) return true;
            if (go.GetComponentInParent<Animator>() != null) return true;
            if (go.GetComponentInParent<CharacterController>() != null) return true;
            if (go.GetComponentInParent<NavMeshAgent>() != null) return true;
            if (go.GetComponent<ParticleSystem>() != null) return true;
            if (go.GetComponent<TrailRenderer>() != null) return true;
            if (go.GetComponent<LineRenderer>() != null) return true;

            // Verificar scripts de gameplay dinâmicos/interativos no próprio objeto ou pai próximo
            var behaviors = go.GetComponentsInParent<MonoBehaviour>(true);
            foreach (var mb in behaviors)
            {
                if (mb == null) continue;
                string typeName = mb.GetType().Name.ToLowerInvariant();
                if (typeName.Contains("door") ||
                    typeName.Contains("breakable") ||
                    typeName.Contains("grate") ||
                    typeName.Contains("moving") ||
                    typeName.Contains("hazard") ||
                    typeName.Contains("player") ||
                    typeName.Contains("enemy") ||
                    typeName.Contains("boss") ||
                    typeName.Contains("watcher") ||
                    typeName.Contains("striker") ||
                    typeName.Contains("turret") ||
                    typeName.Contains("pickup") ||
                    typeName.Contains("interactable") ||
                    typeName.Contains("projectile") ||
                    typeName.Contains("beacon") ||
                    typeName.Contains("spark"))
                {
                    return true;
                }
            }

            // Heurística por nome no objeto ou ancestrais diretos
            Transform current = go.transform;
            int depth = 0;
            while (current != null && depth < 3)
            {
                string lower = current.name.ToLowerInvariant();
                for (int i = 0; i < DynamicNameKeywords.Length; i++)
                {
                    if (lower.Contains(DynamicNameKeywords[i]))
                        return true;
                }
                current = current.parent;
                depth++;
            }

            return false;
        }

        private static bool IsValidLargeOccluder(MeshRenderer mr)
        {
            string lower = mr.gameObject.name.ToLowerInvariant();
            // Apenas lajes de piso, tetos e paredes estruturais fechadas podem atuar como OccluderStatic.
            // Malhas compostas abertas do Blender (colunas, vigas, detalhes, fornalhas, prensas, data centers, etc.)
            // NUNCA devem ser OccluderStatic para evitar sumiço de objetos dentro da arena.
            bool isStructuralShell =
                lower.StartsWith("piso") ||
                lower.StartsWith("teto") ||
                lower.StartsWith("parede") ||
                lower.StartsWith("parte lateral") ||
                lower.StartsWith("parte dianteira") ||
                lower.StartsWith("parte frontal") ||
                lower.Contains("floor") ||
                lower.Contains("ceiling") ||
                (lower.Contains("wall") && !lower.Contains("wallrun"));

            if (!isStructuralShell)
                return false;

            Vector3 size = mr.bounds.size;
            float maxDim = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            float midDim = size.x + size.y + size.z - maxDim - Mathf.Min(size.x, Mathf.Min(size.y, size.z));
            return maxDim >= 5.0f && midDim >= 2.5f;
        }

        private static bool HasTransparentMaterial(MeshRenderer mr)
        {
            var mats = mr.sharedMaterials;
            if (mats == null) return false;
            foreach (var m in mats)
            {
                if (m == null) continue;
                if (m.renderQueue >= (int)RenderQueue.Transparent) return true;
                if (m.HasProperty("_Surface") && m.GetFloat("_Surface") >= 0.5f) return true;
                string n = m.name.ToLowerInvariant();
                if (n.Contains("glass") || n.Contains("vidro") || n.Contains("holo") || n.Contains("transparent"))
                    return true;
            }
            return false;
        }
    }
}
#endif
