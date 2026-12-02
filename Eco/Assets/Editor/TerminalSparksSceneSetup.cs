#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Eco.Endgame;
using Eco.Save;
using Eco.VFX;

namespace Eco.Editor
{
    public static class TerminalSparksSceneSetup
    {
        private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";
        private const string VfxFolder = "Assets/Art/VFX";
        private const string SparkTexturePath = VfxFolder + "/Tex_Spark_SoftDot.png";
        private const string SparkMaterialPath = VfxFolder + "/Mat_Terminal_Sparks.mat";

        [MenuItem("Tools/Eco/Configurar Faíscas nos Terminais (Save 1-4 e Final)")]
        public static void SetupTerminalSparksInGameplayScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Gameplay")
            {
                if (File.Exists(GameplayScenePath))
                {
                    scene = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Single);
                }
                else
                {
                    Debug.LogError($"[TerminalSparksSceneSetup] Cena '{GameplayScenePath}' não encontrada.");
                    return;
                }
            }

            Material sparkMat = EnsureSparkMaterial();
            int configured = 0;

            Transform[] allTransforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            foreach (Transform t in allTransforms)
            {
                if (t == null) continue;
                string trimmed = t.name.Trim().ToLowerInvariant();
                bool isTarget = trimmed == "save 1"
                    || trimmed == "save 2"
                    || trimmed == "save 3"
                    || trimmed == "save 4"
                    || trimmed == "final";

                if (!isTarget) continue;

                ConfigureSparksOnTerminal(t.gameObject, sparkMat);
                configured++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[TerminalSparksSceneSetup] {configured} terminal(is) configurados com faíscas elétricas em '{scene.name}'.");
        }

        public static void ConfigureSparksOnTerminal(GameObject target, Material sparkMat = null)
        {
            if (target == null) return;
            if (sparkMat == null) sparkMat = EnsureSparkMaterial();

            Undo.RecordObject(target, $"Configure Malfunction Sparks on {target.name}");

            TerminalMalfunctionSparks sparks = target.GetComponent<TerminalMalfunctionSparks>();
            if (sparks == null)
            {
                sparks = Undo.AddComponent<TerminalMalfunctionSparks>(target);
            }

            // Ensure child ParticleSystem
            Transform vfxTr = target.transform.Find("MalfunctionSparksVFX");
            ParticleSystem ps;
            if (vfxTr == null)
            {
                GameObject vfxGo = new GameObject("MalfunctionSparksVFX");
                Undo.RegisterCreatedObjectUndo(vfxGo, "Create MalfunctionSparksVFX");
                vfxGo.transform.SetParent(target.transform, false);
                ps = vfxGo.AddComponent<ParticleSystem>();
            }
            else
            {
                ps = vfxTr.GetComponent<ParticleSystem>();
                if (ps == null) ps = Undo.AddComponent<ParticleSystem>(vfxTr.gameObject);
            }

            // Remove any previously created MalfunctionSparkLight to avoid greenish tint on the cyan monitor screen
            Transform lightTr = target.transform.Find("MalfunctionSparkLight");
            if (lightTr != null)
            {
                Undo.DestroyObjectImmediate(lightTr.gameObject);
            }

            sparks.AssignSetupReferences(ps, null, sparkMat);

            // Sync serialized burst & flash parameters so existing scene components pick up tuned values
            SerializedObject so = new SerializedObject(sparks);
            so.FindProperty("minBurstInterval").floatValue = 0.45f;
            so.FindProperty("maxBurstInterval").floatValue = 1.45f;
            so.FindProperty("doublePopChance").floatValue = 0.50f;
            so.FindProperty("minSparksPerBurst").intValue = 8;
            so.FindProperty("maxSparksPerBurst").intValue = 18;
            so.FindProperty("baseTrickleRate").floatValue = 2.5f;
            so.FindProperty("enableMicroFlash").boolValue = false;
            so.FindProperty("flashPeakIntensity").floatValue = 0f;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Align emitter to detected screen geometry
            SaveTerminalInteractable saveTerm = target.GetComponent<SaveTerminalInteractable>();
            EndgameTerminalInteractable endTerm = target.GetComponent<EndgameTerminalInteractable>();

            if (saveTerm != null)
            {
                saveTerm.DetectScreenGeometry();
                sparks.PositionAtScreen(saveTerm.ScreenFrontCenterWorld, saveTerm.ScreenForwardWorld, saveTerm.ScreenWorldSize);
            }
            else if (endTerm != null)
            {
                endTerm.DetectScreenGeometry();
                sparks.PositionAtScreen(endTerm.ScreenFrontCenterWorld, endTerm.ScreenForwardWorld, endTerm.ScreenWorldSize);
            }
            else
            {
                MeshRenderer mr = target.GetComponent<MeshRenderer>();
                Vector3 center = mr != null ? mr.bounds.center : target.transform.position;
                sparks.PositionAtScreen(center, target.transform.forward, new Vector2(0.75f, 0.50f));
            }

            EditorUtility.SetDirty(target);
            EditorUtility.SetDirty(sparks);
            EditorUtility.SetDirty(ps);
        }

        public static Material EnsureSparkMaterial()
        {
            EnsureFolder("Assets", "Art");
            EnsureFolder("Assets/Art", "VFX");

            Texture2D tex = EnsureSparkTexture();

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(SparkMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, SparkMaterialPath);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }

            // Configure Additive Transparent URP Particle Unlit (HDR glow, zero hard quad edges)
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);

            // Strong HDR warm-white base so URP Bloom gives bright, eye-catching electrical sparks
            Color hdrBase = new Color(5.5f, 4.6f, 3.4f, 1.0f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdrBase);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdrBase);

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);     // Additive
            if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f); // Multiply with vertex color
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_SoftParticlesEnabled")) mat.SetFloat("_SoftParticlesEnabled", 0f);

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_BLENDMODE_ADD");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;

            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static Texture2D EnsureSparkTexture()
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);

                    // Bright glowing core with smooth radial falloff and strictly 0 alpha before borders
                    float mask = Mathf.Clamp01(1f - dist / 0.94f);
                    float alpha = Mathf.Pow(mask, 1.65f);
                    float core = Mathf.Pow(mask, 3.0f);
                    float brightness = Mathf.Clamp01(0.75f * alpha + 0.95f * core);

                    tex.SetPixel(x, y, new Color(brightness, brightness, brightness, alpha));
                }
            }

            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), SparkTexturePath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            File.WriteAllBytes(fullPath, png);

            AssetDatabase.ImportAsset(SparkTexturePath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(SparkTexturePath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(SparkTexturePath);
        }

        private static void EnsureFolder(string parent, string child)
        {
            string full = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }
    }
}
#endif
