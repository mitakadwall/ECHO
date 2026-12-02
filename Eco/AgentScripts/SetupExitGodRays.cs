using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Eco.VFX;

public static class SetupExitGodRays
{
    private const string AssetDir = "Assets/Art/VFX/ExitGodRays";
    private const string MeshPath = AssetDir + "/Mesh_GodRayCone.asset";
    private const string DustTexPath = AssetDir + "/Tex_SoftDustMote.png";
    private const string DustMatPath = AssetDir + "/Mat_GodRayDust.mat";

    public static string BuildAll()
    {
        var sb = new StringBuilder();
        EnsureFolder(AssetDir);

        Shader godRayShader = Shader.Find("Eco/VolumetricGodRay");
        if (godRayShader == null)
            throw new System.Exception("Shader 'Eco/VolumetricGodRay' not found!");

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        Shader urpParticlesUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");

        Mesh coneMesh = CreateOrUpdateConeMesh();
        Texture2D dustTex = CreateOrUpdateDustTexture();
        Material dustMat = CreateOrUpdateDustMaterial(urpParticlesUnlit, dustTex);

        // Create palette materials
        Material rayWarm = CreateOrUpdateGodRayMat(
            AssetDir + "/Mat_GodRay_Warm.mat", godRayShader,
            new Color(1.0f, 0.91f, 0.72f, 0.24f), 1.45f, 1.65f, 1.15f);
        Material rayCool = CreateOrUpdateGodRayMat(
            AssetDir + "/Mat_GodRay_Cool.mat", godRayShader,
            new Color(0.72f, 0.95f, 1.0f, 0.24f), 1.45f, 1.65f, 1.0f);
        Material rayBlocked = CreateOrUpdateGodRayMat(
            AssetDir + "/Mat_GodRay_Blocked.mat", godRayShader,
            new Color(1.0f, 0.34f, 0.16f, 0.24f), 1.35f, 1.65f, 1.15f);

        // Clean up unused ceiling fixture materials if present
        AssetDatabase.DeleteAsset(AssetDir + "/Mat_ExitFixture_Warm.mat");
        AssetDatabase.DeleteAsset(AssetDir + "/Mat_ExitFixture_Cool.mat");
        AssetDatabase.DeleteAsset(AssetDir + "/Mat_ExitFixture_Blocked.mat");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // Build the 4 floor exit beacons
        BuildBeacon(sb, new BeaconSpec
        {
            BeaconName = "ExitGodRay_P5",
            ParentPath = "complexo/PAVIMENTO_5",
            TargetPath = "complexo/PAVIMENTO_5/impacto",
            CeilingY = 51.86f,
            OuterRadiusXZ = new Vector2(3.8f, 2.7f),
            InnerRadiusXZ = new Vector2(2.15f, 1.55f),
            SpotAngle = 68f,
            InnerSpotAngle = 28f,
            SpotRange = 14.5f,
            RayMaterial = rayWarm,
            DustMaterial = dustMat,
            ClosedRayColor = new Color(1.0f, 0.91f, 0.72f, 0.24f),
            ClosedLightColor = new Color(1.0f, 0.92f, 0.74f, 1f),
            ClosedLightIntensity = 65f,
            ClosedRayIntensity = 1.45f,
            OpenRayColor = new Color(1.0f, 0.95f, 0.82f, 0.29f),
            OpenLightColor = new Color(1.0f, 0.95f, 0.82f, 1f),
            OpenLightIntensity = 82f,
            OpenRayIntensity = 1.70f,
            DustColor = new Color(1.0f, 0.94f, 0.78f, 0.55f)
        }, coneMesh);

        BuildBeacon(sb, new BeaconSpec
        {
            BeaconName = "ExitGodRay_P4",
            ParentPath = "complexo/PAVIMENTO_4",
            TargetPath = "complexo/PAVIMENTO_4/impacto.001",
            CeilingY = 36.50f, // Underside of 'passarela' (Y=36.55)
            OuterRadiusXZ = new Vector2(3.55f, 2.55f),
            InnerRadiusXZ = new Vector2(1.95f, 1.45f),
            SpotAngle = 84f,
            InnerSpotAngle = 36f,
            SpotRange = 8.5f,
            RayMaterial = rayCool,
            DustMaterial = dustMat,
            ClosedRayColor = new Color(0.72f, 0.95f, 1.0f, 0.24f),
            ClosedLightColor = new Color(0.74f, 0.96f, 1.0f, 1f),
            ClosedLightIntensity = 38f,
            ClosedRayIntensity = 1.45f,
            OpenRayColor = new Color(0.80f, 0.98f, 1.0f, 0.29f),
            OpenLightColor = new Color(0.80f, 0.98f, 1.0f, 1f),
            OpenLightIntensity = 48f,
            OpenRayIntensity = 1.70f,
            DustColor = new Color(0.76f, 0.96f, 1.0f, 0.55f)
        }, coneMesh);

        BuildBeacon(sb, new BeaconSpec
        {
            BeaconName = "ExitGodRay_P3",
            ParentPath = "complexo/PAVIMENTO_3",
            TargetPath = "complexo/PAVIMENTO_3/impacto.002",
            CeilingY = 31.04f,
            OuterRadiusXZ = new Vector2(3.8f, 2.7f),
            InnerRadiusXZ = new Vector2(2.15f, 1.55f),
            SpotAngle = 68f,
            InnerSpotAngle = 28f,
            SpotRange = 14.5f,
            RayMaterial = rayWarm,
            DustMaterial = dustMat,
            ClosedRayColor = new Color(1.0f, 0.91f, 0.72f, 0.24f),
            ClosedLightColor = new Color(1.0f, 0.92f, 0.74f, 1f),
            ClosedLightIntensity = 65f,
            ClosedRayIntensity = 1.45f,
            OpenRayColor = new Color(1.0f, 0.95f, 0.82f, 0.29f),
            OpenLightColor = new Color(1.0f, 0.95f, 0.82f, 1f),
            OpenLightIntensity = 82f,
            OpenRayIntensity = 1.70f,
            DustColor = new Color(1.0f, 0.94f, 0.78f, 0.55f)
        }, coneMesh);

        BuildBeacon(sb, new BeaconSpec
        {
            BeaconName = "ExitGodRay_P2",
            ParentPath = "complexo/PAVIMENTO_2",
            TargetPath = "complexo/PAVIMENTO_2/bloqueado",
            CeilingY = 20.54f,
            OuterRadiusXZ = new Vector2(3.7f, 2.6f),
            InnerRadiusXZ = new Vector2(2.1f, 1.5f),
            SpotAngle = 68f,
            InnerSpotAngle = 28f,
            SpotRange = 14.5f,
            RayMaterial = rayBlocked,
            DustMaterial = dustMat,
            ClosedRayColor = new Color(1.0f, 0.34f, 0.16f, 0.24f),
            ClosedLightColor = new Color(1.0f, 0.36f, 0.18f, 1f),
            ClosedLightIntensity = 60f,
            ClosedRayIntensity = 1.35f,
            OpenRayColor = new Color(0.22f, 1.0f, 0.62f, 0.28f),
            OpenLightColor = new Color(0.28f, 1.0f, 0.66f, 1f),
            OpenLightIntensity = 78f,
            OpenRayIntensity = 1.65f,
            DustColor = new Color(1.0f, 0.65f, 0.45f, 0.50f),
            DisableOnBossFightStart = true
        }, coneMesh);

        Scene activeScene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(activeScene);
        EditorSceneManager.SaveScene(activeScene);
        sb.AppendLine($"Saved scene: {activeScene.path}");

        return sb.ToString();
    }

    private struct BeaconSpec
    {
        public string BeaconName;
        public string ParentPath;
        public string TargetPath;
        public float CeilingY;
        public Vector2 OuterRadiusXZ;
        public Vector2 InnerRadiusXZ;
        public float SpotAngle;
        public float InnerSpotAngle;
        public float SpotRange;
        public Material RayMaterial;
        public Material DustMaterial;
        public Color ClosedRayColor;
        public Color ClosedLightColor;
        public float ClosedLightIntensity;
        public float ClosedRayIntensity;
        public Color OpenRayColor;
        public Color OpenLightColor;
        public float OpenLightIntensity;
        public float OpenRayIntensity;
        public Color DustColor;
        public bool DisableOnBossFightStart;
    }

    private static void BuildBeacon(StringBuilder sb, BeaconSpec spec, Mesh coneMesh)
    {
        GameObject parentGo = GameObject.Find(spec.ParentPath);
        GameObject targetGo = GameObject.Find(spec.TargetPath);
        if (parentGo == null) throw new System.Exception($"Missing parent: {spec.ParentPath}");
        if (targetGo == null) throw new System.Exception($"Missing target: {spec.TargetPath}");

        // Idempotent cleanup of previous beacon
        Transform existing = parentGo.transform.Find(spec.BeaconName);
        if (existing != null)
        {
            Object.DestroyImmediate(existing.gameObject);
        }

        Renderer targetRenderer = targetGo.GetComponent<Renderer>();
        Vector3 targetCenter = targetRenderer != null ? targetRenderer.bounds.center : targetGo.transform.position;

        float beamHeight = Mathf.Max(2.0f, (spec.CeilingY - targetCenter.y) + 0.35f);
        Vector3 originPos = new Vector3(targetCenter.x, spec.CeilingY, targetCenter.z);

        GameObject root = new GameObject(spec.BeaconName);
        root.transform.SetParent(parentGo.transform, false);
        root.transform.position = originPos;
        root.transform.rotation = Quaternion.identity;

        // 1. Focused Downward SpotLight
        GameObject lightGo = new GameObject("ExitSpotLight");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, -0.15f, 0f);
        lightGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Light spot = lightGo.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = spec.ClosedLightColor;
        spot.intensity = spec.ClosedLightIntensity;
        spot.range = spec.SpotRange;
        spot.spotAngle = spec.SpotAngle;
        spot.innerSpotAngle = spec.InnerSpotAngle;
        spot.shadows = LightShadows.None;

        // 2. Concentric God Ray Cones (Outer diffuse + Inner core)
        MeshRenderer outerRenderer = CreateGodRayCone("GodRayOuter", root.transform, coneMesh, spec.RayMaterial,
            new Vector3(spec.OuterRadiusXZ.x, beamHeight, spec.OuterRadiusXZ.y));
        MeshRenderer innerRenderer = CreateGodRayCone("GodRayInner", root.transform, coneMesh, spec.RayMaterial,
            new Vector3(spec.InnerRadiusXZ.x, beamHeight * 0.96f, spec.InnerRadiusXZ.y));

        // 3. Subtle Floating Dust Motes inside the beam
        CreateDustMotes("DustMotes", root.transform, spec.DustMaterial, spec.DustColor,
            spec.OuterRadiusXZ * 0.65f, beamHeight * 0.85f);

        // 4. State-aware ExitBeaconController
        ExitBeaconController ctrl = root.AddComponent<ExitBeaconController>();
        ctrl.Configure(
            targetGo,
            spot,
            new Renderer[] { outerRenderer, innerRenderer },
            null,
            spec.ClosedRayColor,
            spec.ClosedLightColor,
            spec.ClosedLightIntensity,
            spec.ClosedRayIntensity,
            spec.OpenRayColor,
            spec.OpenLightColor,
            spec.OpenLightIntensity,
            spec.OpenRayIntensity);
        ctrl.SetDisableOnBossFightStart(spec.DisableOnBossFightStart);

        sb.AppendLine($"Created {spec.ParentPath}/{spec.BeaconName} at {originPos:F2} -> target '{targetGo.name}' (height={beamHeight:F2}m)");
    }

    private static MeshRenderer CreateGodRayCone(string name, Transform parent, Mesh coneMesh, Material mat, Vector3 scale)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, -0.05f, 0f);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = scale;

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = coneMesh;

        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return mr;
    }

    private static void CreateDustMotes(string name, Transform parent, Material mat, Color dustColor, Vector2 radiusXZ, float height)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, -height * 0.5f, 0f);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.11f);
        main.startColor = dustColor;
        main.maxParticles = 45;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        var emission = ps.emission;
        emission.rateOverTime = 6.5f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(radiusXZ.x * 1.4f, height * 0.85f, radiusXZ.y * 1.4f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.18f, -0.04f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);

        var colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.85f, 0.25f),
                new GradientAlphaKey(0.85f, 0.75f),
                new GradientAlphaKey(0f, 1f)
            });
        colorOverLife.color = g;

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = mat;
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
    }

    private static Mesh CreateOrUpdateConeMesh()
    {
        const int radialSegs = 36;
        const int heightSegs = 6;
        const float topRadius = 0.36f;
        const float bottomRadius = 1.0f;

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        float slopeY = bottomRadius - topRadius;

        for (int y = 0; y <= heightSegs; y++)
        {
            float v = 1f - (float)y / heightSegs; // 1 at top (y=0), 0 at bottom (y=-1)
            float py = -((float)y / heightSegs);
            float r = Mathf.Lerp(bottomRadius, topRadius, v);

            for (int x = 0; x <= radialSegs; x++)
            {
                float u = (float)x / radialSegs;
                float ang = u * Mathf.PI * 2f;
                float cos = Mathf.Cos(ang);
                float sin = Mathf.Sin(ang);

                verts.Add(new Vector3(cos * r, py, sin * r));
                norms.Add(new Vector3(cos, slopeY, sin).normalized);
                uvs.Add(new Vector2(u, v));
            }
        }

        int stride = radialSegs + 1;
        for (int y = 0; y < heightSegs; y++)
        {
            for (int x = 0; x < radialSegs; x++)
            {
                int i0 = y * stride + x;
                int i1 = i0 + 1;
                int i2 = i0 + stride;
                int i3 = i2 + 1;

                tris.Add(i0);
                tris.Add(i1);
                tris.Add(i2);

                tris.Add(i1);
                tris.Add(i3);
                tris.Add(i2);
            }
        }

        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (mesh == null)
        {
            mesh = new Mesh { name = "Mesh_GodRayCone" };
            AssetDatabase.CreateAsset(mesh, MeshPath);
        }
        else
        {
            mesh.Clear();
        }

        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static Texture2D CreateOrUpdateDustTexture()
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * a;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();

        string fullPath = Path.Combine(Directory.GetCurrentDirectory(), DustTexPath);
        File.WriteAllBytes(fullPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(DustTexPath, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(DustTexPath) as TextureImporter;
        if (importer != null)
        {
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(DustTexPath);
    }

    private static Material CreateOrUpdateDustMaterial(Shader shader, Texture2D tex)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(DustMatPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, DustMatPath);
        }
        else
        {
            mat.shader = shader;
        }

        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Surface", 1f); // Transparent
        mat.SetFloat("_Blend", 2f);   // Additive
        mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)BlendMode.One);
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.EnableKeyword("_BLENDMODE_ADD");
        mat.renderQueue = (int)RenderQueue.Transparent + 1;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateOrUpdateGodRayMat(string path, Shader shader, Color baseColor, float intensity, float fresnel, float depthFade)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        mat.SetColor("_BaseColor", baseColor);
        mat.SetFloat("_Intensity", intensity);
        mat.SetFloat("_FresnelPower", fresnel);
        mat.SetFloat("_DepthFade", depthFade);
        mat.SetFloat("_TopFade", 0.08f);
        mat.SetFloat("_BottomFade", 0.28f);
        mat.SetFloat("_BottomIntensity", 0.25f);
        mat.SetFloat("_RayCount", 8f);
        mat.SetFloat("_RayContrast", 0.30f);
        mat.SetFloat("_ScrollSpeed", 0.12f);
        mat.SetFloat("_CameraFadeDistance", 1.4f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateOrUpdateFixtureMat(string path, Shader shader, Color color, float emissionMult)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        mat.SetColor("_BaseColor", color);
        mat.SetColor("_EmissionColor", color * emissionMult);
        mat.EnableKeyword("_EMISSION");
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void EnsureFolder(string assetPath)
    {
        string[] parts = assetPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}
