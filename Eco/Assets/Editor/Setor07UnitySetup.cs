#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;

/// <summary>
/// Coloque este script dentro de uma pasta chamada "Editor" no seu projeto da Unity (ex: Assets/Editor/Setor07UnitySetup.cs).
/// 1) Ao importar o FBX, ele ativa automaticamente Luzes, Câmeras e MeshColliders.
/// 2) No menu superior da Unity, clique em: "Tools > Setor 07 > Configurar Luzes, Emissão e Atmosfera"
///    para calibrar as 15 luzes e ativar o brilho HDR (Emission) em todos os materiais (compatível com URP e Built-in).
/// </summary>
public class Setor07UnitySetup : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (assetPath.Contains("Setor_Contencao_07") || assetPath.Contains("PAVIMENTO_") || assetPath.Contains("ESTRUTURA"))
        {
            ModelImporter importer = (ModelImporter)assetImporter;
            importer.importLights = true;
            importer.importCameras = true;
            importer.addCollider = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }
    }

    [MenuItem("Tools/Setor 07/Configurar Luzes, Emissão e Atmosfera")]
    public static void ConfigureSceneAndMaterials()
    {
        ConfigureAllMaterials();
        CalibrateSceneLights();
        ConfigureDarkAtmosphere();
        Debug.Log("[Setor 07] Luzes, materiais emissivos (HDR) e atmosfera sombria configurados com sucesso!");
    }

    private static void ConfigureAllMaterials()
    {
        RenderPipelineAsset activeRP = QualitySettings.renderPipeline != null
            ? QualitySettings.renderPipeline
            : GraphicsSettings.defaultRenderPipeline;
        bool isURP = activeRP != null && activeRP.GetType().Name.Contains("Universal");
        Shader targetShader = isURP ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");

        string[] searchFolders = AssetDatabase.IsValidFolder("Assets/Art/Complexo/Materials")
            ? new[] { "Assets/Art/Complexo/Materials" }
            : new[] { "Assets/Art/Complexo" };

        string[] guids = AssetDatabase.FindAssets("t:Material", searchFolders);
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || !mat.name.StartsWith("Mat_")) continue;

            if (targetShader != null && mat.shader != targetShader)
                mat.shader = targetShader;

            ApplyPBR(mat, isURP);
        }
        AssetDatabase.SaveAssets();
    }

    private static void ApplyPBR(Material mat, bool isURP)
    {
        string n = mat.name;

        // 1. Calibrar Metallic e Smoothness (espelhando Materials_NEXUS do Tutorial)
        float metallic = 0.10f;
        float smoothness = 0.25f;

        if (n.Contains("Mat_Steel_Dark")) { metallic = 0.85f; smoothness = 0.55f; }
        else if (n.Contains("Mat_Steel_Mid")) { metallic = 0.80f; smoothness = 0.60f; }
        else if (n.Contains("Mat_Steel_Rusted")) { metallic = 0.65f; smoothness = 0.30f; }
        else if (n.Contains("Mat_Catwalk_Grate")) { metallic = 0.80f; smoothness = 0.50f; }
        else if (n.Contains("Mat_Railing_Hazard")) { metallic = 0.50f; smoothness = 0.55f; }
        else if (n.Contains("Mat_Crate_Industrial")) { metallic = 0.40f; smoothness = 0.35f; }
        else if (n.Contains("Mat_Cable_Dark")) { metallic = 0.40f; smoothness = 0.30f; }
        else if (n.Contains("Mat_Concrete_Wall")) { metallic = 0.10f; smoothness = 0.20f; }
        else if (n.Contains("Mat_Concrete_Slab")) { metallic = 0.10f; smoothness = 0.15f; }
        else if (n.Contains("Mat_Concrete_Pillar")) { metallic = 0.20f; smoothness = 0.25f; }
        else if (n.Contains("Mat_WallRun_Surface")) { metallic = 0.60f; smoothness = 0.65f; }
        else if (n.Contains("Mat_Glass_Containment")) { metallic = 0.20f; smoothness = 0.85f; }
        else if (n.Contains("Mat_Breakable_Grate") || n.Contains("Mat_Emit_") || n.Contains("Mat_Puzzle_Circuit_Purple"))
        {
            metallic = 0.20f;
            smoothness = 0.70f;
        }

        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

        // 2. Emissão HDR
        Color emitColor = Color.black;
        float emitIntensity = 0f;

        if (n.Contains("Mat_Emit_Cyan_Diegetic")) { emitColor = new Color(0.1f, 0.9f, 1.0f); emitIntensity = 3.2f; }
        else if (n.Contains("Mat_Emit_Red_NEXUS")) { emitColor = new Color(1.0f, 0.08f, 0.05f); emitIntensity = 3.5f; }
        else if (n.Contains("Mat_Emit_Amber_Hazard")) { emitColor = new Color(1.0f, 0.6f, 0.05f); emitIntensity = 3.0f; }
        else if (n.Contains("Mat_Emit_Green_Sync")) { emitColor = new Color(0.1f, 1.0f, 0.45f); emitIntensity = 2.8f; }
        else if (n.Contains("Mat_Puzzle_Circuit_Purple")) { emitColor = new Color(0.7f, 0.25f, 1.0f); emitIntensity = 3.2f; }
        else if (n.Contains("Mat_Breakable_Grate")) { emitColor = new Color(1.0f, 0.3f, 0.05f); emitIntensity = 1.2f; }
        else if (n.Contains("Mat_WallRun_Surface")) { emitColor = new Color(0.9f, 0.45f, 0.05f); emitIntensity = 1.1f; }
        else if (n.Contains("Mat_Glass_Containment")) { emitColor = new Color(0.08f, 0.5f, 0.65f); emitIntensity = 0.9f; }

        if (emitIntensity > 0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            Color hdr = emitColor * Mathf.LinearToGammaSpace(emitIntensity);
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", hdr);
        }

        // 3. Transparência para vidro de contenção
        if (n.Contains("Mat_Glass_Containment"))
        {
            if (mat.HasProperty("_BaseColor"))
            {
                Color c = mat.GetColor("_BaseColor");
                c.a = 0.35f;
                mat.SetColor("_BaseColor", c);
            }
            if (isURP)
            {
                mat.SetFloat("_Surface", 1f); // Transparent
                mat.SetFloat("_Blend", 0f);   // Alpha
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
        }

        EditorUtility.SetDirty(mat);
    }

    private static void CalibrateSceneLights()
    {
        Light[] lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
        foreach (Light l in lights)
        {
            if (l.type == LightType.Point && (l.name.StartsWith("P1") || l.name.StartsWith("P2") ||
                l.name.StartsWith("P3") || l.name.StartsWith("P4") || l.name.StartsWith("P5")))
            {
                Undo.RecordObject(l, "Calibrate Setor 07 Light");
                bool isCenter = l.name.ToLowerInvariant().Contains("meio");
                // Calibração para espaço Linear em URP numa câmara de 5 andares (42m x 67m x 30m)
                l.intensity = isCenter ? 28f : 20f;
                l.range = isCenter ? 28f : 24f;
                // Apenas as 5 luzes centrais projetam sombra para não estourar o Shadow Atlas 2048x2048
                l.shadows = isCenter ? LightShadows.Soft : LightShadows.None;
                EditorUtility.SetDirty(l);
            }
        }
    }

    private static void ConfigureDarkAtmosphere()
    {
        Material darkSkybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/Mat_Eco_DarkIndustrial_Skybox.mat");
        if (darkSkybox != null)
            RenderSettings.skybox = darkSkybox;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.40f, 0.46f, 0.56f);
        RenderSettings.ambientEquatorColor = new Color(0.30f, 0.35f, 0.42f);
        RenderSettings.ambientGroundColor = new Color(0.20f, 0.22f, 0.26f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        RenderSettings.reflectionIntensity = 1.0f;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.14f, 0.19f, 0.26f);
        RenderSettings.fogDensity = 0.0035f;

        if (Camera.main != null)
        {
            Camera.main.clearFlags = darkSkybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            Camera.main.backgroundColor = new Color(0.14f, 0.19f, 0.26f);
            Camera.main.useOcclusionCulling = true;
        }
    }
}
#endif
