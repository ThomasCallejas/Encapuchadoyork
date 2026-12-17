using System.IO;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.AI.Navigation;

public static class MapBuilderTool
{
    private const string MaterialsFolder = "Assets/Materials";
    private const float GridStep = 0.5f;

    private static Material matSuelo;
    private static Material matMuroConcreto;
    private static Material matConcreto;
    private static Material matMetalOscuro;
    private static Material matMadera;
    private static Material matOxido;
    private static Material matLineaCancha;

    [MenuItem("Game/Construir mapa")]
    public static void BuildMap()
    {
        GameObject carcel = GameObject.Find("Carcel");
        if (carcel == null)
        {
            Debug.LogError("No se encontró el objeto 'Carcel' en la escena.");
            return;
        }

        // 1. Generar textura procedural de concreto y materiales URP/Lit
        EnsureTexturesAndMaterials();

        // Idempotencia: borrar y recrear contenedores propios
        RemoveExistingContainer(carcel.transform, "Props");
        RemoveExistingContainer(carcel.transform, "Luces");
        RemoveExistingContainer(carcel.transform, "SpawnPoints");

        // 2. Redimensionar el patio a 60x60 y reposicionar/reescalar los 4 muros a +-30 m y altura 8 m
        ConfigureYardAndWalls(carcel.transform);

        GameObject propsRoot = CreateContainer("Props", carcel.transform);
        GameObject lucesRoot = CreateContainer("Luces", carcel.transform);
        GameObject spawnsRoot = CreateContainer("SpawnPoints", carcel.transform);

        // Sincronizar colliders base antes de comprobar solapamientos
        Physics.SyncTransforms();

        // 3. Torres en las 4 esquinas (base 4x4, plataforma a 7m, altura total ~9.5m, luz cálida sin sombras)
        BuildTowers(propsRoot.transform, lucesRoot.transform);

        // 4. Alambre de púas sobre los 4 muros
        BuildBarbedWire(propsRoot.transform);

        // 5. Norte: bloque de celdas de 24 x 6 x 8 contra el muro norte con entrada central
        BuildNorthCells(propsRoot.transform);

        // 6. Este: comedor al aire libre (3 mesas en fila con 2 bancas cada una)
        BuildEastDiningArea(propsRoot.transform);

        // 7. Oeste: zona de carga (2 grupos de contenedores en L con barriles al lado)
        BuildWestCargoArea(propsRoot.transform);

        // 8. Sur: cancha de 28 x 15 con líneas y 2 aros
        BuildSouthCourt(propsRoot.transform);

        // 9. Entre zonas: muros bajos de cobertura simétricos (fuera del radio libre de 8 m)
        BuildCoverWalls(propsRoot.transform);

        // 10. Ambiente: luz de atardecer, niebla gris ligera y luz ambiental tenue
        ConfigureAtmosphere();

        // 11. Hornear NavMesh con toda la jerarquía actual
        NavMeshSurface navSurface = carcel.GetComponent<NavMeshSurface>();
        if (navSurface != null)
        {
            navSurface.collectObjects = CollectObjects.Children;
            navSurface.BuildNavMesh();
            EditorUtility.SetDirty(navSurface);
        }
        else
        {
            Debug.LogWarning("El objeto 'Carcel' no tiene componente NavMeshSurface.");
        }

        // 12. Crear y validar 12 SpawnPoints sobre el NavMesh recién horneado
        BuildAndValidateSpawnPoints(spawnsRoot.transform);

        EditorUtility.SetDirty(carcel);
        EditorSceneManager.MarkSceneDirty(carcel.scene);
        AssetDatabase.SaveAssets();

        Debug.Log("Mapa de cárcel 60x60 construido, validado y NavMesh horneado correctamente.");
    }

    #region Patio y Muros Base

    private static void ConfigureYardAndWalls(Transform carcel)
    {
        Transform suelo = FindChildByNames(carcel, "Suelo");
        if (suelo != null)
        {
            suelo.localPosition = Vector3.zero;
            suelo.localRotation = Quaternion.identity;
            suelo.localScale = new Vector3(6f, 1f, 6f);
            AssignMaterial(suelo.gameObject, matSuelo);
            EditorUtility.SetDirty(suelo);
        }
        else
        {
            Debug.LogWarning("No se encontró 'Suelo' dentro de 'Carcel'.");
        }

        ConfigureWall(carcel, new Vector3(0f, 4f, 30f), new Vector3(61f, 8f, 1f), "Muro_Norte", "MuroNorte");
        ConfigureWall(carcel, new Vector3(0f, 4f, -30f), new Vector3(61f, 8f, 1f), "Muro_Sur", "MuroSur");
        ConfigureWall(carcel, new Vector3(30f, 4f, 0f), new Vector3(1f, 8f, 61f), "Muro_Este", "MuroEste");
        ConfigureWall(carcel, new Vector3(-30f, 4f, 0f), new Vector3(1f, 8f, 61f), "Muro_Oeste", "MuroOeste");
    }

    private static void ConfigureWall(Transform parent, Vector3 pos, Vector3 scale, params string[] possibleNames)
    {
        Transform wall = FindChildByNames(parent, possibleNames);
        if (wall == null)
        {
            Debug.LogWarning($"No se encontró el muro '{possibleNames[0]}' dentro de 'Carcel'.");
            return;
        }

        wall.localPosition = pos;
        wall.localRotation = Quaternion.identity;
        wall.localScale = scale;
        AssignMaterial(wall.gameObject, matMuroConcreto);
        EditorUtility.SetDirty(wall);
    }

    private static Transform FindChildByNames(Transform parent, params string[] names)
    {
        foreach (string n in names)
        {
            Transform found = parent.Find(n);
            if (found != null) return found;
        }
        return null;
    }

    #endregion

    #region Textura Procedural y Materiales URP/Lit

    private static void EnsureTexturesAndMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MaterialsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Materials");
        }

        Texture2D concreteTex = GetOrCreateConcreteTexture();

        matSuelo = GetOrCreateUrpMaterial(
            "Mat_Suelo",
            new Color(0.58f, 0.59f, 0.61f),
            0.0f,
            0.12f,
            concreteTex,
            new Vector2(12f, 12f)
        );

        matMuroConcreto = GetOrCreateUrpMaterial(
            "Mat_MuroConcreto",
            new Color(0.46f, 0.47f, 0.50f),
            0.0f,
            0.15f,
            concreteTex,
            new Vector2(8f, 2f)
        );

        matConcreto = GetOrCreateUrpMaterial(
            "Mat_Concreto",
            new Color(0.50f, 0.51f, 0.53f),
            0.0f,
            0.15f,
            concreteTex,
            new Vector2(2f, 2f)
        );

        matMetalOscuro = GetOrCreateUrpMaterial("Mat_MetalOscuro", new Color(0.20f, 0.22f, 0.24f), 0.75f, 0.40f, null, Vector2.one);
        matMadera = GetOrCreateUrpMaterial("Mat_Madera", new Color(0.44f, 0.30f, 0.19f), 0.0f, 0.20f, null, Vector2.one);
        matOxido = GetOrCreateUrpMaterial("Mat_Oxido", new Color(0.46f, 0.23f, 0.15f), 0.35f, 0.25f, null, Vector2.one);
        matLineaCancha = GetOrCreateUrpMaterial("Mat_LineaCancha", new Color(0.84f, 0.82f, 0.76f), 0.0f, 0.20f, null, Vector2.one);
    }

    private static Texture2D GetOrCreateConcreteTexture()
    {
        string texPath = Path.Combine(MaterialsFolder, "Tex_Concreto.png").Replace("\\", "/");
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (existing != null)
        {
            return existing;
        }

        const int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Color[] pixels = new Color[size * size];

        System.Random rng = new System.Random(1337);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Ruido multi-escala repetible mediante coordenadas periódicas simples
                float u = (float)x / size;
                float v = (float)y / size;

                float n1 = Mathf.PerlinNoise(u * 6f + 1.3f, v * 6f + 2.7f);
                float n2 = Mathf.PerlinNoise(u * 18f + 5.1f, v * 18f + 7.9f) * 0.5f;
                float grain = ((float)rng.NextDouble() - 0.5f) * 0.10f;

                float val = Mathf.Clamp01(0.46f + (n1 * 0.18f + n2 * 0.10f - 0.12f) + grain);

                // Líneas sutiles de juntas cada 128 píxeles
                if (x % 128 == 0 || y % 128 == 0)
                {
                    val *= 0.78f;
                }

                pixels[y * size + x] = new Color(val, val, val * 1.01f, 1f);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        byte[] pngBytes = tex.EncodeToPNG();
        File.WriteAllBytes(texPath, pngBytes);
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (importer != null)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
    }

    private static Material GetOrCreateUrpMaterial(
        string matName,
        Color baseColor,
        float metallic,
        float smoothness,
        Texture2D baseMap,
        Vector2 tiling)
    {
        string path = Path.Combine(MaterialsFolder, matName + ".mat").Replace("\\", "/");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (mat == null)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                urpLit = Shader.Find("Standard");
            }

            mat = new Material(urpLit);
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.SetColor("_BaseColor", baseColor);
        mat.SetColor("_Color", baseColor);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);

        if (baseMap != null)
        {
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetTexture("_MainTex", baseMap);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetTextureScale("_MainTex", tiling);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    #endregion

    #region Torres y Alambre de Púas

    private static void BuildTowers(Transform propsParent, Transform lucesParent)
    {
        GameObject torresGroup = CreateContainer("Torres", propsParent);

        // Torres 4x4 en esquinas interiores (borde exterior en +-29, a 0.5m de los muros en +-29.5)
        Vector3[] cornerPositions =
        {
            SnapToGrid(new Vector3(-27.0f, 0f,  27.0f)),
            SnapToGrid(new Vector3( 27.0f, 0f,  27.0f)),
            SnapToGrid(new Vector3(-27.0f, 0f, -27.0f)),
            SnapToGrid(new Vector3( 27.0f, 0f, -27.0f))
        };

        for (int i = 0; i < cornerPositions.Length; i++)
        {
            Vector3 pos = cornerPositions[i];
            CheckOverlapWarning($"Torre_{i + 1}", pos + Vector3.up * 4.75f, new Vector3(1.95f, 4.65f, 1.95f), Quaternion.identity);

            GameObject tower = CreateContainer($"Torre_{i + 1}", torresGroup.transform);
            tower.transform.localPosition = pos;

            // 4 pilares hasta plataforma a 7 m
            Vector2[] pillarOffsets =
            {
                new Vector2(-1.6f,  1.6f),
                new Vector2( 1.6f,  1.6f),
                new Vector2(-1.6f, -1.6f),
                new Vector2( 1.6f, -1.6f)
            };

            foreach (Vector2 offset in pillarOffsets)
            {
                CreatePrimitive(PrimitiveType.Cylinder, "Pilar", tower.transform, new Vector3(offset.x, 3.5f, offset.y), new Vector3(0.45f, 3.5f, 0.45f), Quaternion.identity, matMetalOscuro, true);
                CreatePrimitive(PrimitiveType.Cylinder, "PosteTecho", tower.transform, new Vector3(offset.x, 8.25f, offset.y), new Vector3(0.20f, 1.15f, 0.20f), Quaternion.identity, matMetalOscuro, false);
            }

            // Plataforma de 4x4 a 7 m de altura
            CreatePrimitive(PrimitiveType.Cube, "Plataforma", tower.transform, new Vector3(0f, 7.0f, 0f), new Vector3(4.0f, 0.35f, 4.0f), Quaternion.identity, matConcreto, true);

            // Barandales sobre plataforma
            CreatePrimitive(PrimitiveType.Cube, "Barandal_N", tower.transform, new Vector3(0f, 7.65f, 1.9f), new Vector3(4.0f, 0.9f, 0.16f), Quaternion.identity, matMetalOscuro, true);
            CreatePrimitive(PrimitiveType.Cube, "Barandal_S", tower.transform, new Vector3(0f, 7.65f, -1.9f), new Vector3(4.0f, 0.9f, 0.16f), Quaternion.identity, matMetalOscuro, true);
            CreatePrimitive(PrimitiveType.Cube, "Barandal_E", tower.transform, new Vector3(1.9f, 7.65f, 0f), new Vector3(0.16f, 0.9f, 3.68f), Quaternion.identity, matMetalOscuro, true);
            CreatePrimitive(PrimitiveType.Cube, "Barandal_O", tower.transform, new Vector3(-1.9f, 7.65f, 0f), new Vector3(0.16f, 0.9f, 3.68f), Quaternion.identity, matMetalOscuro, true);

            // Techo a ~9.5 m de altura total
            CreatePrimitive(PrimitiveType.Cube, "Techo", tower.transform, new Vector3(0f, 9.4f, 0f), new Vector3(4.4f, 0.25f, 4.4f), Quaternion.identity, matOxido, true);

            // Luz cálida sin sombras
            GameObject lightObj = new GameObject($"Luz_Torre_{i + 1}");
            lightObj.transform.SetParent(lucesParent, false);
            Vector3 inwardOffset = new Vector3(pos.x > 0 ? -1.4f : 1.4f, 7.4f, pos.z > 0 ? -1.4f : 1.4f);
            lightObj.transform.localPosition = pos + inwardOffset;

            Light ptLight = lightObj.AddComponent<Light>();
            ptLight.type = LightType.Point;
            ptLight.color = new Color(1.0f, 0.78f, 0.46f);
            ptLight.range = 16f;
            ptLight.intensity = 10f;
            ptLight.shadows = LightShadows.None;
        }

        Physics.SyncTransforms();
    }

    private static void BuildBarbedWire(Transform propsParent)
    {
        GameObject wireGroup = CreateContainer("AlambrePuas", propsParent);

        BuildWallWireRow(wireGroup.transform, "Alambre_Norte", new Vector3(0f, 8.0f, 30f), 60f, true);
        BuildWallWireRow(wireGroup.transform, "Alambre_Sur", new Vector3(0f, 8.0f, -30f), 60f, true);
        BuildWallWireRow(wireGroup.transform, "Alambre_Este", new Vector3(30f, 8.0f, 0f), 60f, false);
        BuildWallWireRow(wireGroup.transform, "Alambre_Oeste", new Vector3(-30f, 8.0f, 0f), 60f, false);
    }

    private static void BuildWallWireRow(Transform parent, string name, Vector3 wallTopCenter, float length, bool alongX)
    {
        GameObject row = CreateContainer(name, parent);
        row.transform.localPosition = wallTopCenter;

        Quaternion rot = alongX ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(90f, 0f, 0f);
        float halfLen = length * 0.5f;

        float[] heights = { 0.25f, 0.55f };
        foreach (float h in heights)
        {
            CreatePrimitive(PrimitiveType.Cylinder, "Hilo", row.transform, new Vector3(0f, h, 0f), new Vector3(0.06f, halfLen, 0.06f), rot, matMetalOscuro, false);
        }

        for (float offset = -halfLen + 3f; offset <= halfLen - 3f; offset += 5f)
        {
            Vector3 postPos = alongX ? new Vector3(offset, 0.35f, 0f) : new Vector3(0f, 0.35f, offset);
            CreatePrimitive(PrimitiveType.Cylinder, "Soporte", row.transform, postPos, new Vector3(0.08f, 0.35f, 0.08f), Quaternion.identity, matMetalOscuro, false);
        }
    }

    #endregion

    #region Zona Norte: Bloque de Celdas (24 x 6 x 8)

    private static void BuildNorthCells(Transform propsParent)
    {
        // Bloque de 24 m largo x 6 m alto x 8 m ancho pegado contra MuroNorte (Z = 29.5)
        Vector3 blockPos = SnapToGrid(new Vector3(0f, 0f, 25.5f));
        CheckOverlapWarning("Celdas_Norte", blockPos + Vector3.up * 3.0f, new Vector3(11.9f, 2.9f, 3.9f), Quaternion.identity);

        GameObject cells = CreateContainer("Celdas_Norte", propsParent);
        cells.transform.localPosition = blockPos;

        // Techo 24 x 0.3 x 8 a 6 m de altura
        CreatePrimitive(PrimitiveType.Cube, "TechoCeldas", cells.transform, new Vector3(0f, 5.85f, 0f), new Vector3(24.0f, 0.3f, 8.0f), Quaternion.identity, matConcreto, true);

        // Muros laterales y divisiones (3 alas de 8m cada una)
        CreatePrimitive(PrimitiveType.Cube, "Muro_Izq", cells.transform, new Vector3(-11.8f, 2.85f, 0f), new Vector3(0.4f, 5.7f, 8.0f), Quaternion.identity, matMuroConcreto, true);
        CreatePrimitive(PrimitiveType.Cube, "Muro_Der", cells.transform, new Vector3(11.8f, 2.85f, 0f), new Vector3(0.4f, 5.7f, 8.0f), Quaternion.identity, matMuroConcreto, true);
        CreatePrimitive(PrimitiveType.Cube, "Divisor_Izq", cells.transform, new Vector3(-4.0f, 2.85f, 0f), new Vector3(0.35f, 5.7f, 8.0f), Quaternion.identity, matMuroConcreto, true);
        CreatePrimitive(PrimitiveType.Cube, "Divisor_Der", cells.transform, new Vector3(4.0f, 2.85f, 0f), new Vector3(0.35f, 5.7f, 8.0f), Quaternion.identity, matMuroConcreto, true);

        // Frente de barrotes en Z local = -3.9 (Z mundo = 21.6), con entrada central de 4 m (-2 a +2)
        BuildCellBars(cells.transform, "Reja_Izq", -11.6f, -2.0f, -3.9f, 5.7f);
        BuildCellBars(cells.transform, "Reja_Der", 2.0f, 11.6f, -3.9f, 5.7f);

        // Dintel sobre la entrada central
        CreatePrimitive(PrimitiveType.Cube, "DintelEntrada", cells.transform, new Vector3(0f, 5.0f, -3.9f), new Vector3(4.2f, 1.4f, 0.3f), Quaternion.identity, matMetalOscuro, false);

        Physics.SyncTransforms();
    }

    private static void BuildCellBars(Transform parent, string name, float startX, float endX, float localZ, float height)
    {
        GameObject section = CreateContainer(name, parent);
        float width = endX - startX;
        float centerX = (startX + endX) * 0.5f;

        GameObject blocker = new GameObject("ColliderReja");
        blocker.transform.SetParent(section.transform, false);
        blocker.transform.localPosition = new Vector3(centerX, height * 0.5f, localZ);
        BoxCollider col = blocker.AddComponent<BoxCollider>();
        col.size = new Vector3(width, height, 0.25f);

        CreatePrimitive(PrimitiveType.Cube, "TravesanoSup", section.transform, new Vector3(centerX, height - 0.1f, localZ), new Vector3(width, 0.16f, 0.18f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "TravesanoMed", section.transform, new Vector3(centerX, height * 0.5f, localZ), new Vector3(width, 0.12f, 0.16f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "TravesanoInf", section.transform, new Vector3(centerX, 0.1f, localZ), new Vector3(width, 0.16f, 0.18f), Quaternion.identity, matMetalOscuro, false);

        for (float x = startX + 0.25f; x <= endX - 0.25f; x += 0.5f)
        {
            CreatePrimitive(PrimitiveType.Cylinder, "Barrote", section.transform, new Vector3(x, height * 0.5f, localZ), new Vector3(0.09f, height * 0.5f, 0.09f), Quaternion.identity, matMetalOscuro, false);
        }
    }

    #endregion

    #region Zona Este: Comedor al Aire Libre

    private static void BuildEastDiningArea(Transform propsParent)
    {
        GameObject dining = CreateContainer("Comedor_Este", propsParent);

        // 3 mesas en fila a lo largo de Z, con 5.5 m entre centros (3.7 m de pasillo libre)
        float[] rowZ = { 5.5f, 0.0f, -5.5f };
        float tableX = 20.0f;

        for (int i = 0; i < rowZ.Length; i++)
        {
            Vector3 tablePos = SnapToGrid(new Vector3(tableX, 0f, rowZ[i]));
            BuildTable(dining.transform, $"Mesa_{i + 1}", tablePos, 90f);

            // 2 bancas paralelas a cada mesa (separadas 1.0 m del centro = 0.375 m de holgura entre borde mesa y banca)
            Vector3 leftBenchPos = SnapToGrid(new Vector3(tableX - 1.0f, 0f, rowZ[i]));
            Vector3 rightBenchPos = SnapToGrid(new Vector3(tableX + 1.0f, 0f, rowZ[i]));
            BuildBench(dining.transform, $"Banca_{i * 2 + 1}", leftBenchPos, 90f);
            BuildBench(dining.transform, $"Banca_{i * 2 + 2}", rightBenchPos, 90f);
        }

        Physics.SyncTransforms();
    }

    // Mesa: 1.8 largo x 0.75 alto x 0.8 ancho
    private static void BuildTable(Transform parent, string name, Vector3 pos, float yRot)
    {
        Quaternion rot = Quaternion.Euler(0f, SnapRotation90(yRot), 0f);
        CheckOverlapWarning(name, pos + Vector3.up * 0.4f, new Vector3(0.88f, 0.34f, 0.38f), rot);

        GameObject obj = CreateContainer(name, parent);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = rot;

        BoxCollider col = obj.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.375f, 0f);
        col.size = new Vector3(1.8f, 0.75f, 0.8f);

        CreatePrimitive(PrimitiveType.Cube, "Tablero", obj.transform, new Vector3(0f, 0.71f, 0f), new Vector3(1.8f, 0.08f, 0.8f), Quaternion.identity, matMadera, false);
        CreatePrimitive(PrimitiveType.Cube, "Pata_1", obj.transform, new Vector3(-0.78f, 0.335f, 0.32f), new Vector3(0.08f, 0.67f, 0.08f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "Pata_2", obj.transform, new Vector3(0.78f, 0.335f, 0.32f), new Vector3(0.08f, 0.67f, 0.08f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "Pata_3", obj.transform, new Vector3(-0.78f, 0.335f, -0.32f), new Vector3(0.08f, 0.67f, 0.08f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "Pata_4", obj.transform, new Vector3(0.78f, 0.335f, -0.32f), new Vector3(0.08f, 0.67f, 0.08f), Quaternion.identity, matMetalOscuro, false);

        Physics.SyncTransforms();
    }

    // Banca: 1.8 largo x 0.5 alto x 0.45 ancho
    private static void BuildBench(Transform parent, string name, Vector3 pos, float yRot)
    {
        Quaternion rot = Quaternion.Euler(0f, SnapRotation90(yRot), 0f);
        CheckOverlapWarning(name, pos + Vector3.up * 0.28f, new Vector3(0.88f, 0.22f, 0.20f), rot);

        GameObject obj = CreateContainer(name, parent);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = rot;

        BoxCollider col = obj.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.25f, 0f);
        col.size = new Vector3(1.8f, 0.5f, 0.45f);

        CreatePrimitive(PrimitiveType.Cube, "Asiento", obj.transform, new Vector3(0f, 0.46f, 0f), new Vector3(1.8f, 0.08f, 0.45f), Quaternion.identity, matMadera, false);
        CreatePrimitive(PrimitiveType.Cube, "Soporte_Izq", obj.transform, new Vector3(-0.72f, 0.21f, 0f), new Vector3(0.10f, 0.42f, 0.38f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "Soporte_Der", obj.transform, new Vector3(0.72f, 0.21f, 0f), new Vector3(0.10f, 0.42f, 0.38f), Quaternion.identity, matMetalOscuro, false);

        Physics.SyncTransforms();
    }

    #endregion

    #region Zona Oeste: Carga (2 Grupos en L + Barriles)

    private static void BuildWestCargoArea(Transform propsParent)
    {
        GameObject cargo = CreateContainer("Carga_Oeste", propsParent);
        System.Random rng = new System.Random(2026);

        // Grupo L Norte-Oeste (Contenedores de 6 x 2.6 x 2.4)
        BuildContainer(cargo.transform, "Contenedor_NO_1", SnapToGrid(new Vector3(-19.5f, 0f, 12.0f)), 0f, matOxido);
        BuildContainer(cargo.transform, "Contenedor_NO_2", SnapToGrid(new Vector3(-21.5f, 0f, 7.5f)), 90f, matMetalOscuro);

        // Barriles agrupados junto al grupo L Norte-Oeste
        BuildBarrel(cargo.transform, "Barril_NO_1", SnapToGrid(new Vector3(-18.0f, 0f, 8.5f)), rng, matOxido);
        BuildBarrel(cargo.transform, "Barril_NO_2", SnapToGrid(new Vector3(-17.0f, 0f, 8.5f)), rng, matMetalOscuro);
        BuildBarrel(cargo.transform, "Barril_NO_3", SnapToGrid(new Vector3(-18.0f, 0f, 7.5f)), rng, matOxido);

        // Grupo L Sur-Oeste (simétrico, dejando 9 m de pasillo central)
        BuildContainer(cargo.transform, "Contenedor_SO_1", SnapToGrid(new Vector3(-19.5f, 0f, -12.0f)), 0f, matMetalOscuro);
        BuildContainer(cargo.transform, "Contenedor_SO_2", SnapToGrid(new Vector3(-21.5f, 0f, -7.5f)), 90f, matOxido);

        // Barriles agrupados junto al grupo L Sur-Oeste
        BuildBarrel(cargo.transform, "Barril_SO_1", SnapToGrid(new Vector3(-18.0f, 0f, -8.5f)), rng, matMetalOscuro);
        BuildBarrel(cargo.transform, "Barril_SO_2", SnapToGrid(new Vector3(-17.0f, 0f, -8.5f)), rng, matOxido);
        BuildBarrel(cargo.transform, "Barril_SO_3", SnapToGrid(new Vector3(-18.0f, 0f, -7.5f)), rng, matMetalOscuro);
    }

    // Contenedor: 6.0 largo x 2.6 alto x 2.4 ancho
    private static void BuildContainer(Transform parent, string name, Vector3 pos, float yRot, Material mat)
    {
        Quaternion rot = Quaternion.Euler(0f, SnapRotation90(yRot), 0f);
        CheckOverlapWarning(name, pos + Vector3.up * 1.35f, new Vector3(2.96f, 1.25f, 1.16f), rot);

        GameObject obj = CreateContainer(name, parent);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = rot;

        CreatePrimitive(PrimitiveType.Cube, "Cuerpo", obj.transform, new Vector3(0f, 1.3f, 0f), new Vector3(6.0f, 2.6f, 2.4f), Quaternion.identity, mat, true);
        CreatePrimitive(PrimitiveType.Cube, "RefuerzoSup", obj.transform, new Vector3(0f, 2.62f, 0f), new Vector3(6.08f, 0.08f, 2.48f), Quaternion.identity, matMetalOscuro, false);

        Physics.SyncTransforms();
    }

    // Barril: 0.6 diámetro x 0.9 alto, rotación con pequeña variación de +-5 grados
    private static void BuildBarrel(Transform parent, string name, Vector3 pos, System.Random rng, Material mat)
    {
        float yRot = (float)(rng.NextDouble() * 10.0 - 5.0);
        Quaternion rot = Quaternion.Euler(0f, yRot, 0f);
        CheckOverlapWarning(name, pos + Vector3.up * 0.48f, new Vector3(0.28f, 0.42f, 0.28f), rot);

        GameObject obj = CreateContainer(name, parent);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = rot;

        CreatePrimitive(PrimitiveType.Cylinder, "BarrilMesh", obj.transform, new Vector3(0f, 0.45f, 0f), new Vector3(0.6f, 0.45f, 0.6f), Quaternion.identity, mat, true);

        Physics.SyncTransforms();
    }

    #endregion

    #region Zona Sur: Cancha 28 x 15

    private static void BuildSouthCourt(Transform propsParent)
    {
        // Cancha de 28 x 15 centrada en (0, 0, -18.5) -> Z [-26.0, -11.0], X [-14.0, +14.0]
        GameObject court = CreateContainer("Cancha_Sur", propsParent);
        court.transform.localPosition = SnapToGrid(new Vector3(0f, 0f, -18.5f));

        float width = 28f;
        float depth = 15f;
        float lineThickness = 0.16f;
        float lineY = 0.01f;

        // Perímetro (sin colliders)
        CreatePrimitive(PrimitiveType.Cube, "Linea_Norte", court.transform, new Vector3(0f, lineY, depth * 0.5f), new Vector3(width, 0.02f, lineThickness), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Linea_Sur", court.transform, new Vector3(0f, lineY, -depth * 0.5f), new Vector3(width, 0.02f, lineThickness), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Linea_Oeste", court.transform, new Vector3(-width * 0.5f, lineY, 0f), new Vector3(lineThickness, 0.02f, depth), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Linea_Este", court.transform, new Vector3(width * 0.5f, lineY, 0f), new Vector3(lineThickness, 0.02f, depth), Quaternion.identity, matLineaCancha, false);

        // Línea central y recuadro central
        CreatePrimitive(PrimitiveType.Cube, "Linea_Central", court.transform, new Vector3(0f, lineY, 0f), new Vector3(lineThickness, 0.02f, depth), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Centro_N", court.transform, new Vector3(0f, lineY, 1.8f), new Vector3(3.6f, 0.02f, lineThickness), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Centro_S", court.transform, new Vector3(0f, lineY, -1.8f), new Vector3(3.6f, 0.02f, lineThickness), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Centro_O", court.transform, new Vector3(-1.8f, lineY, 0f), new Vector3(lineThickness, 0.02f, 3.6f), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Centro_E", court.transform, new Vector3(1.8f, lineY, 0f), new Vector3(lineThickness, 0.02f, 3.6f), Quaternion.identity, matLineaCancha, false);

        // Áreas de tiro en ambos extremos
        BuildCourtKey(court.transform, -width * 0.5f, 1f, lineY, lineThickness);
        BuildCourtKey(court.transform, width * 0.5f, -1f, lineY, lineThickness);

        // 2 Aros en extremos Este y Oeste (X = +-14.5)
        BuildHoop(court.transform, "Aro_Oeste", new Vector3(-14.5f, 0f, 0f), 1f);
        BuildHoop(court.transform, "Aro_Este", new Vector3(14.5f, 0f, 0f), -1f);

        Physics.SyncTransforms();
    }

    private static void BuildCourtKey(Transform parent, float edgeX, float dirToCenter, float y, float thickness)
    {
        float keyDepth = 4.5f;
        float keyWidth = 5.0f;
        float midX = edgeX + dirToCenter * (keyDepth * 0.5f);

        CreatePrimitive(PrimitiveType.Cube, "Area_Frente", parent, new Vector3(edgeX + dirToCenter * keyDepth, y, 0f), new Vector3(thickness, 0.02f, keyWidth), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Area_N", parent, new Vector3(midX, y, keyWidth * 0.5f), new Vector3(keyDepth, 0.02f, thickness), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Area_S", parent, new Vector3(midX, y, -keyWidth * 0.5f), new Vector3(keyDepth, 0.02f, thickness), Quaternion.identity, matLineaCancha, false);
    }

    private static void BuildHoop(Transform parent, string name, Vector3 localPos, float inwardSign)
    {
        Vector3 worldPos = parent.TransformPoint(localPos);
        CheckOverlapWarning(name, worldPos + Vector3.up * 1.8f, new Vector3(0.2f, 1.7f, 0.2f), Quaternion.identity);

        GameObject hoop = CreateContainer(name, parent);
        hoop.transform.localPosition = localPos;

        CreatePrimitive(PrimitiveType.Cylinder, "Poste", hoop.transform, new Vector3(0f, 1.8f, 0f), new Vector3(0.24f, 1.8f, 0.24f), Quaternion.identity, matMetalOscuro, true);
        CreatePrimitive(PrimitiveType.Cube, "Brazo", hoop.transform, new Vector3(inwardSign * 0.45f, 3.35f, 0f), new Vector3(0.9f, 0.14f, 0.14f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "Tablero", hoop.transform, new Vector3(inwardSign * 0.9f, 3.5f, 0f), new Vector3(0.08f, 1.1f, 1.8f), Quaternion.identity, matLineaCancha, false);

        float ringX = inwardSign * 1.25f;
        float ringY = 3.05f;
        CreatePrimitive(PrimitiveType.Cube, "Aro_1", hoop.transform, new Vector3(ringX + inwardSign * 0.28f, ringY, 0f), new Vector3(0.05f, 0.05f, 0.56f), Quaternion.identity, matOxido, false);
        CreatePrimitive(PrimitiveType.Cube, "Aro_2", hoop.transform, new Vector3(ringX - inwardSign * 0.28f, ringY, 0f), new Vector3(0.05f, 0.05f, 0.56f), Quaternion.identity, matOxido, false);
        CreatePrimitive(PrimitiveType.Cube, "Aro_3", hoop.transform, new Vector3(ringX, ringY, 0.28f), new Vector3(0.56f, 0.05f, 0.05f), Quaternion.identity, matOxido, false);
        CreatePrimitive(PrimitiveType.Cube, "Aro_4", hoop.transform, new Vector3(ringX, ringY, -0.28f), new Vector3(0.56f, 0.05f, 0.05f), Quaternion.identity, matOxido, false);
    }

    #endregion

    #region Entre Zonas: Muros Bajos de Cobertura (4 x 1.2 x 0.4)

    private static void BuildCoverWalls(Transform propsParent)
    {
        GameObject coverGroup = CreateContainer("MurosCobertura", propsParent);

        // Todos fuera del radio de 8 m del centro, simétricos, con pasillos >= 3 m
        BuildLowCoverWall(coverGroup.transform, "MuroBajo_NO", SnapToGrid(new Vector3(-6.0f, 0f, 12.5f)), 0f);
        BuildLowCoverWall(coverGroup.transform, "MuroBajo_NE", SnapToGrid(new Vector3(6.0f, 0f, 12.5f)), 0f);
        BuildLowCoverWall(coverGroup.transform, "MuroBajo_O", SnapToGrid(new Vector3(-11.5f, 0f, 0.0f)), 90f);
        BuildLowCoverWall(coverGroup.transform, "MuroBajo_E", SnapToGrid(new Vector3(11.5f, 0f, 0.0f)), 90f);
        BuildLowCoverWall(coverGroup.transform, "MuroBajo_SO", SnapToGrid(new Vector3(-6.5f, 0f, -7.5f)), 0f);
        BuildLowCoverWall(coverGroup.transform, "MuroBajo_SE", SnapToGrid(new Vector3(6.5f, 0f, -7.5f)), 0f);
    }

    private static void BuildLowCoverWall(Transform parent, string name, Vector3 pos, float yRot)
    {
        Quaternion rot = Quaternion.Euler(0f, SnapRotation90(yRot), 0f);
        CheckOverlapWarning(name, pos + Vector3.up * 0.65f, new Vector3(1.96f, 0.55f, 0.18f), rot);

        GameObject obj = CreateContainer(name, parent);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = rot;

        CreatePrimitive(PrimitiveType.Cube, "Bloque", obj.transform, new Vector3(0f, 0.6f, 0f), new Vector3(4.0f, 1.2f, 0.4f), Quaternion.identity, matConcreto, true);
        CreatePrimitive(PrimitiveType.Cube, "Remate", obj.transform, new Vector3(0f, 1.22f, 0f), new Vector3(4.06f, 0.08f, 0.46f), Quaternion.identity, matMuroConcreto, false);

        Physics.SyncTransforms();
    }

    #endregion

    #region Ambiente y 12 Spawn Points Validados

    private static void ConfigureAtmosphere()
    {
        Light directional = null;
        Light[] allLights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        foreach (Light l in allLights)
        {
            if (l.type == LightType.Directional)
            {
                directional = l;
                break;
            }
        }

        if (directional != null)
        {
            directional.transform.rotation = Quaternion.Euler(18f, -35f, 0f);
            directional.color = new Color(1.0f, 0.72f, 0.45f);
            directional.intensity = 1.6f;
            EditorUtility.SetDirty(directional);
            EditorUtility.SetDirty(directional.transform);
        }

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.45f, 0.45f, 0.48f);
        RenderSettings.fogDensity = 0.011f;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.22f, 0.23f, 0.26f);
        RenderSettings.ambientIntensity = 0.7f;
    }

    private static void BuildAndValidateSpawnPoints(Transform spawnsParent)
    {
        // 12 puntos a 3 m de los muros interiores (+-29.5 -> +-26.5) repartidos alrededor del patio
        Vector3[] spawnPositions =
        {
            // Norte (Z = 26.5)
            SnapToGrid(new Vector3(-18.5f, 0f,  26.5f)),
            SnapToGrid(new Vector3(  0.0f, 0f,  26.5f)),
            SnapToGrid(new Vector3( 18.5f, 0f,  26.5f)),

            // Este (X = 26.5)
            SnapToGrid(new Vector3( 26.5f, 0f,  14.0f)),
            SnapToGrid(new Vector3( 26.5f, 0f,   0.0f)),
            SnapToGrid(new Vector3( 26.5f, 0f, -14.0f)),

            // Sur (Z = -26.5)
            SnapToGrid(new Vector3( 16.0f, 0f, -26.5f)),
            SnapToGrid(new Vector3(  0.0f, 0f, -26.5f)),
            SnapToGrid(new Vector3(-16.0f, 0f, -26.5f)),

            // Oeste (X = -26.5)
            SnapToGrid(new Vector3(-26.5f, 0f, -14.0f)),
            SnapToGrid(new Vector3(-26.5f, 0f,   0.0f)),
            SnapToGrid(new Vector3(-26.5f, 0f,  14.0f))
        };

        for (int i = 0; i < spawnPositions.Length; i++)
        {
            string spawnName = $"Spawn_{i + 1}";
            GameObject sp = new GameObject(spawnName);
            sp.transform.SetParent(spawnsParent, false);
            Vector3 desiredPos = spawnPositions[i];

            if (NavMesh.SamplePosition(desiredPos, out NavMeshHit hit, 3.0f, NavMesh.AllAreas))
            {
                sp.transform.position = hit.position;
            }
            else
            {
                sp.transform.position = desiredPos;
                Debug.LogWarning($"[MapBuilderTool] '{spawnName}' en {desiredPos} no encontró superficie NavMesh cercana.");
            }
        }
    }

    #endregion

    #region Utilidades

    private static void RemoveExistingContainer(Transform parent, string containerName)
    {
        Transform existingChild = parent.Find(containerName);
        if (existingChild != null)
        {
            Object.DestroyImmediate(existingChild.gameObject);
        }

        GameObject rootObj = GameObject.Find(containerName);
        if (rootObj != null)
        {
            Object.DestroyImmediate(rootObj);
        }
    }

    private static GameObject CreateContainer(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        return go;
    }

    private static Vector3 SnapToGrid(Vector3 pos)
    {
        return new Vector3(
            Mathf.Round(pos.x / GridStep) * GridStep,
            pos.y,
            Mathf.Round(pos.z / GridStep) * GridStep
        );
    }

    private static float SnapRotation90(float degrees)
    {
        return Mathf.Round(degrees / 90f) * 90f;
    }

    private static void CheckOverlapWarning(string objectName, Vector3 center, Vector3 halfExtents, Quaternion rotation)
    {
        // Asegurar que la caja de comprobación no toque el plano del suelo en Y = 0
        if (center.y - halfExtents.y < 0.05f)
        {
            float lift = 0.05f - (center.y - halfExtents.y);
            center.y += lift;
        }

        if (Physics.CheckBox(center, halfExtents, rotation, ~0, QueryTriggerInteraction.Ignore))
        {
            Debug.LogWarning($"[MapBuilderTool] Posible solapamiento detectado al colocar '{objectName}' en {center}.");
        }
    }

    private static void AssignMaterial(GameObject obj, Material mat)
    {
        Renderer rend = obj.GetComponent<Renderer>();
        if (rend != null && mat != null)
        {
            rend.sharedMaterial = mat;
        }
    }

    private static GameObject CreatePrimitive(
        PrimitiveType type,
        string name,
        Transform parent,
        Vector3 localPos,
        Vector3 localScale,
        Quaternion localRot,
        Material mat,
        bool keepCollider)
    {
        GameObject obj = GameObject.CreatePrimitive(type);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localRotation = localRot;
        obj.transform.localScale = localScale;

        AssignMaterial(obj, mat);

        if (!keepCollider)
        {
            Collider col = obj.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }
        }

        return obj;
    }

    #endregion
}
