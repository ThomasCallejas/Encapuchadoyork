using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class LightingSetupTool
{
    private const string MaterialsFolder = "Assets/Materials";

    [MenuItem("Game/Configurar iluminacion")]
    public static void ConfigureLighting()
    {
        // 1. Limpiar todas las luces sueltas/duplicadas y contenedores previos
        CleanupExistingLightsAndContainers();

        // 2. Crear jerarquía limpia: Iluminacion/Sol, Iluminacion/Torres, Iluminacion/Zonas
        GameObject root = new GameObject("Iluminacion");
        GameObject solGroup = CreateChild("Sol", root.transform);
        GameObject torresGroup = CreateChild("Torres", root.transform);
        GameObject zonasGroup = CreateChild("Zonas", root.transform);

        // 3. Única Directional Light (atardecer cálido con sombras suaves)
        Light sunLight = CreateMainSunLight(solGroup.transform);

        // 4. Focos de las 4 torres de vigilancia (Spot cálidos sin sombras)
        CreateTowerLights(torresGroup.transform);

        // 5. Luces de zona (celdas, comedor, cancha) sin sombras
        CreateZoneLights(zonasGroup.transform);

        // 6. Skybox de atardecer, niebla y luz ambiental coherente
        ConfigureAtmosphereAndSkybox(sunLight);

        // 7. Volume global URP (Bloom suave, Vignette ligero, Color Adjustments, Tonemapping)
        CreateGlobalVolume(root.transform);

        EditorUtility.SetDirty(root);
        EditorSceneManager.MarkSceneDirty(root.scene);
        AssetDatabase.SaveAssets();

        Debug.Log("Iluminación, skybox, niebla y Global Volume configurados correctamente.");
    }

    private static void CleanupExistingLightsAndContainers()
    {
        // Eliminar contenedores antiguos
        string[] containerNames = { "Iluminacion", "Luces", "Global Volume" };
        foreach (string name in containerNames)
        {
            GameObject existing;
            while ((existing = GameObject.Find(name)) != null)
            {
                Object.DestroyImmediate(existing);
            }
        }

        // Eliminar cualquier luz suelta que quede en la escena (Directional, Point, Spot)
        Light[] allLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
        foreach (Light l in allLights)
        {
            if (l != null)
            {
                Object.DestroyImmediate(l.gameObject);
            }
        }

        // Eliminar volúmenes previos sueltos para evitar duplicados
        Volume[] allVolumes = Object.FindObjectsByType<Volume>(FindObjectsInactive.Include);
        foreach (Volume vol in allVolumes)
        {
            if (vol != null)
            {
                Object.DestroyImmediate(vol.gameObject);
            }
        }
    }

    private static Light CreateMainSunLight(Transform parent)
    {
        GameObject sunObj = new GameObject("Directional Light");
        sunObj.transform.SetParent(parent, false);
        sunObj.transform.rotation = Quaternion.Euler(20f, -35f, 0f);

        Light sun = sunObj.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1.0f, 0.72f, 0.45f);
        sun.intensity = 1.65f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.75f;

        return sun;
    }

    private static void CreateTowerLights(Transform parent)
    {
        Vector3[] towerPositions =
        {
            new Vector3(-25.5f, 7.6f,  25.5f),
            new Vector3( 25.5f, 7.6f,  25.5f),
            new Vector3(-25.5f, 7.6f, -25.5f),
            new Vector3( 25.5f, 7.6f, -25.5f)
        };

        Vector3 yardCenterTarget = new Vector3(0f, 0f, 0f);

        for (int i = 0; i < towerPositions.Length; i++)
        {
            GameObject spotObj = new GameObject($"Foco_Torre_{i + 1}");
            spotObj.transform.SetParent(parent, false);
            spotObj.transform.position = towerPositions[i];

            Vector3 aimPoint = Vector3.Lerp(towerPositions[i], yardCenterTarget, 0.55f);
            aimPoint.y = 0f;
            spotObj.transform.LookAt(aimPoint);

            Light spot = spotObj.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(1.0f, 0.80f, 0.48f);
            spot.range = 28f;
            spot.spotAngle = 68f;
            spot.innerSpotAngle = 42f;
            spot.intensity = 18f;
            spot.shadows = LightShadows.None;
        }
    }

    private static void CreateZoneLights(Transform parent)
    {
        // 3 luces de zona con colores diferenciados (total con 4 torres = 7 luces adicionales, seguro para URP)
        CreateZonePointLight(
            parent,
            "Luz_Zona_Celdas",
            new Vector3(0f, 4.8f, 24.5f),
            new Color(0.68f, 0.84f, 1.0f),
            16f,
            7f
        );

        CreateZonePointLight(
            parent,
            "Luz_Zona_Comedor",
            new Vector3(20f, 4.2f, 0f),
            new Color(1.0f, 0.78f, 0.50f),
            16f,
            6.5f
        );

        CreateZonePointLight(
            parent,
            "Luz_Zona_Cancha",
            new Vector3(0f, 6.2f, -18.5f),
            new Color(0.86f, 0.92f, 1.0f),
            20f,
            7.5f
        );
    }

    private static void CreateZonePointLight(
        Transform parent,
        string name,
        Vector3 position,
        Color color,
        float range,
        float intensity)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.position = position;

        Light l = obj.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
    }

    private static void ConfigureAtmosphereAndSkybox(Light sunLight)
    {
        if (!AssetDatabase.IsValidFolder(MaterialsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Materials");
        }

        string skyPath = Path.Combine(MaterialsFolder, "Mat_SkyboxAtardecer.mat").Replace("\\", "/");
        Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        Shader procSky = Shader.Find("Skybox/Procedural");

        if (procSky != null)
        {
            if (skyMat == null)
            {
                skyMat = new Material(procSky);
                AssetDatabase.CreateAsset(skyMat, skyPath);
            }
            else if (skyMat.shader != procSky)
            {
                skyMat.shader = procSky;
            }

            skyMat.SetFloat("_SunDisk", 2f);
            skyMat.SetFloat("_SunSize", 0.045f);
            skyMat.SetFloat("_SunSizeConvergence", 5f);
            skyMat.SetFloat("_AtmosphereThickness", 1.35f);
            skyMat.SetColor("_SkyTint", new Color(0.45f, 0.42f, 0.52f));
            skyMat.SetColor("_GroundColor", new Color(0.24f, 0.21f, 0.20f));
            skyMat.SetFloat("_Exposure", 1.1f);
            EditorUtility.SetDirty(skyMat);

            RenderSettings.skybox = skyMat;
        }

        RenderSettings.sun = sunLight;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.48f, 0.43f, 0.44f);
        RenderSettings.fogDensity = 0.0085f;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.32f, 0.30f, 0.36f);
        RenderSettings.ambientEquatorColor = new Color(0.36f, 0.29f, 0.25f);
        RenderSettings.ambientGroundColor = new Color(0.16f, 0.15f, 0.16f);
    }

    private static void CreateGlobalVolume(Transform parent)
    {
        if (!AssetDatabase.IsValidFolder(MaterialsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Materials");
        }

        string profilePath = Path.Combine(MaterialsFolder, "Profile_Carcel.asset").Replace("\\", "/");
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
        }

        // Bloom suave
        if (!profile.TryGet(out Bloom bloom))
        {
            bloom = profile.Add<Bloom>(true);
        }
        bloom.active = true;
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(0.35f);
        bloom.scatter.Override(0.55f);

        // Vignette ligero
        if (!profile.TryGet(out Vignette vignette))
        {
            vignette = profile.Add<Vignette>(true);
        }
        vignette.active = true;
        vignette.intensity.Override(0.22f);
        vignette.smoothness.Override(0.35f);

        // Color Adjustments
        if (!profile.TryGet(out ColorAdjustments colorAdj))
        {
            colorAdj = profile.Add<ColorAdjustments>(true);
        }
        colorAdj.active = true;
        colorAdj.postExposure.Override(0.1f);
        colorAdj.contrast.Override(10f);
        colorAdj.saturation.Override(8f);

        // Tonemapping ACES
        if (!profile.TryGet(out Tonemapping tonemapping))
        {
            tonemapping = profile.Add<Tonemapping>(true);
        }
        tonemapping.active = true;
        tonemapping.mode.Override(TonemappingMode.ACES);

        EditorUtility.SetDirty(profile);

        GameObject volObj = new GameObject("GlobalVolume");
        volObj.transform.SetParent(parent, false);
        Volume volume = volObj.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1f;
        volume.sharedProfile = profile;
    }

    private static GameObject CreateChild(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go;
    }
}
