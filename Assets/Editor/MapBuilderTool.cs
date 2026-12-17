using System.IO;
using UnityEngine;
using UnityEngine.AI;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.AI.Navigation;

public static class MapBuilderTool
{
    private const string MaterialsFolder = "Assets/Materials";
    private const float GridStep = 0.5f;

    private static Material matSuelo;
    private static Material matMuroConcreto;
    private static Material matMuroPilastra;
    private static Material matConcreto;
    private static Material matMetalOscuro;
    private static Material matMadera;
    private static Material matOxido;
    private static Material matContenedorAzul;
    private static Material matContenedorVerde;
    private static Material matContenedorRojo;
    private static Material matAsfaltoCancha;
    private static Material matLineaCancha;
    private static Material matTierraBorde;
    private static Material matPlasticoNaranja;
    private static Material matGoma;
    private static Material matBandeja;
    private static Material matPorcelana;
    private static Material matColchon;

    [MenuItem("Game/Construir mapa")]
    public static void BuildMap()
    {
        GameObject carcel = GameObject.Find("Carcel");
        if (carcel == null)
        {
            Debug.LogError("No se encontró el objeto 'Carcel' en la escena.");
            return;
        }

        // 1. Generar texturas procedurales y materiales URP/Lit
        EnsureTexturesAndMaterials();

        // Idempotencia: limpiar contenedores previos del mapa
        RemoveExistingContainer(carcel.transform, "Props");
        RemoveExistingContainer(carcel.transform, "Luces");
        RemoveExistingContainer(carcel.transform, "SpawnPoints");

        // 2. Configurar patio 60x60 y muros base de 8m de alto
        ConfigureYardAndWalls(carcel.transform);

        GameObject propsRoot = CreateContainer("Props", carcel.transform);
        GameObject spawnsRoot = CreateContainer("SpawnPoints", carcel.transform);

        Physics.SyncTransforms();
        System.Random rng = new System.Random(4242);

        // 3. Detalle arquitectónico en muros (zócalo, remate, pilastras, tierra en bordes y alambre de púas)
        BuildWallDetails(propsRoot.transform);
        BuildBarbedWire(propsRoot.transform);

        // 4. Torres de vigilancia con base, cabina y foco en las 4 esquinas
        BuildTowers(propsRoot.transform);

        // 5. Norte: Bloque de celdas con barrotes, puertas abiertas, literas y retretes
        BuildNorthCells(propsRoot.transform);

        // 6. Este: Comedor con mesas, bancas y bandejas
        BuildEastDiningArea(propsRoot.transform, rng);

        // 7. Oeste: Zona de carga con contenedores de colores con nervaduras y barriles
        BuildWestCargoArea(propsRoot.transform, rng);

        // 8. Sur: Cancha de asfalto 28x15 con líneas, aros y postes
        BuildSouthCourt(propsRoot.transform);

        // 9. Muros bajos de cobertura entre zonas (fuera del radio de 8 m)
        BuildCoverWalls(propsRoot.transform);

        // 10. Props dispersos (cajas, palés, conos y neumáticos) verificando no solapar
        BuildScatteredProps(propsRoot.transform, rng);

        // 11. Toda la iluminación organizada en Iluminacion/Sol, Torres, Zonas + Skybox + Volume
        LightingSetupTool.ConfigureLighting();

        // 12. Hornear NavMesh con toda la jerarquía de Carcel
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

        // 13. Crear y validar 12 SpawnPoints sobre NavMesh
        BuildAndValidateSpawnPoints(spawnsRoot.transform);

        EditorUtility.SetDirty(carcel);
        EditorSceneManager.MarkSceneDirty(carcel.scene);
        AssetDatabase.SaveAssets();

        Debug.Log("Mapa de cárcel, texturas, props, iluminación y NavMesh construidos correctamente.");
    }

    #region Verificación Automatizada (Batchmode)

    public static void VerifyBuildBatchmode()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");

        // Ejecutar dos veces para verificar idempotencia
        BuildMap();
        int countAfterFirst = CountSceneObjects();

        BuildMap();
        int countAfterSecond = CountSceneObjects();

        if (countAfterFirst != countAfterSecond)
        {
            Debug.LogError($"[Verify] La construcción no fue idempotente: primera={countAfterFirst}, segunda={countAfterSecond}");
        }
        else
        {
            Debug.Log($"[Verify] Idempotencia OK: {countAfterSecond} GameObjects totales tras ejecutar dos veces.");
        }

        // Comprobar Missing scripts en toda la escena
        int missingCount = 0;
        GameObject[] allObjects = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include);
        foreach (GameObject go in allObjects)
        {
            missingCount += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
        }
        Debug.Log($"[Verify] Componentes con script Missing: {missingCount}");

        // Comprobar 12 SpawnPoints en NavMesh
        GameObject spawns = GameObject.Find("SpawnPoints");
        int validSpawns = 0;
        if (spawns != null)
        {
            for (int i = 0; i < spawns.transform.childCount; i++)
            {
                Transform child = spawns.transform.GetChild(i);
                if (NavMesh.SamplePosition(child.position, out _, 1.0f, NavMesh.AllAreas))
                {
                    validSpawns++;
                }
            }
        }
        Debug.Log($"[Verify] SpawnPoints válidos en NavMesh: {validSpawns}/12");

        // Comprobar jugador y enemigo
        PlayerController player = Object.FindAnyObjectByType<PlayerController>();
        EnemyChase enemy = Object.FindAnyObjectByType<EnemyChase>();
        bool playerOk = player != null && player.GetComponent<CharacterController>() != null;
        bool enemyOnNav = false;
        bool pathOk = false;

        if (enemy != null && player != null)
        {
            NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
            if (NavMesh.SamplePosition(enemy.transform.position, out NavMeshHit enemyHit, 3.0f, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(player.transform.position, out NavMeshHit playerHit, 3.0f, NavMesh.AllAreas))
            {
                enemyOnNav = agent != null;
                NavMeshPath path = new NavMeshPath();
                pathOk = NavMesh.CalculatePath(enemyHit.position, playerHit.position, NavMesh.AllAreas, path) &&
                         path.status == NavMeshPathStatus.PathComplete;
            }
        }

        Debug.Log($"[Verify] Jugador OK={playerOk}, Enemigo NavMesh={enemyOnNav}, Ruta completa={pathOk}");

        // Guardar la escena tras verificar para que quede lista
        EditorSceneManager.SaveOpenScenes();
    }

    private static int CountSceneObjects()
    {
        return Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include).Length;
    }

    #endregion

    #region Texturas Procedurales y Materiales URP/Lit

    private static void EnsureTexturesAndMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MaterialsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Materials");
        }

        Texture2D texFloor = EnsureConcreteFloorTexture();
        Texture2D texWall = EnsureWallPanelTexture();
        Texture2D texMetal = EnsureMetalTexture();
        Texture2D texWood = EnsureWoodTexture();
        Texture2D texAsphalt = EnsureAsphaltTexture();
        Texture2D texDirt = EnsureDirtTexture();

        matSuelo = CreateOrUpdateMaterial("Mat_Suelo", new Color(0.76f, 0.77f, 0.78f), 0.0f, 0.14f, texFloor, new Vector2(10f, 10f));
        matMuroConcreto = CreateOrUpdateMaterial("Mat_MuroConcreto", new Color(0.72f, 0.73f, 0.75f), 0.0f, 0.16f, texWall, new Vector2(8f, 1.5f));
        matMuroPilastra = CreateOrUpdateMaterial("Mat_MuroPilastra", new Color(0.56f, 0.57f, 0.59f), 0.0f, 0.15f, texWall, new Vector2(1f, 1.5f));
        matConcreto = CreateOrUpdateMaterial("Mat_Concreto", new Color(0.65f, 0.66f, 0.68f), 0.0f, 0.16f, texFloor, new Vector2(2f, 2f));

        matMetalOscuro = CreateOrUpdateMaterial("Mat_MetalOscuro", new Color(0.28f, 0.30f, 0.33f), 0.75f, 0.42f, texMetal, new Vector2(1f, 1f));
        matOxido = CreateOrUpdateMaterial("Mat_Oxido", new Color(0.52f, 0.27f, 0.18f), 0.35f, 0.25f, texMetal, new Vector2(2f, 1f));
        matContenedorAzul = CreateOrUpdateMaterial("Mat_ContenedorAzul", new Color(0.22f, 0.33f, 0.44f), 0.45f, 0.32f, texMetal, new Vector2(3f, 1f));
        matContenedorVerde = CreateOrUpdateMaterial("Mat_ContenedorVerde", new Color(0.23f, 0.34f, 0.26f), 0.45f, 0.32f, texMetal, new Vector2(3f, 1f));
        matContenedorRojo = CreateOrUpdateMaterial("Mat_ContenedorRojo", new Color(0.45f, 0.22f, 0.20f), 0.45f, 0.32f, texMetal, new Vector2(3f, 1f));

        matMadera = CreateOrUpdateMaterial("Mat_Madera", new Color(0.62f, 0.44f, 0.29f), 0.0f, 0.24f, texWood, new Vector2(2f, 1f));
        matAsfaltoCancha = CreateOrUpdateMaterial("Mat_AsfaltoCancha", new Color(0.32f, 0.34f, 0.37f), 0.0f, 0.18f, texAsphalt, new Vector2(6f, 4f));
        matLineaCancha = CreateOrUpdateMaterial("Mat_LineaCancha", new Color(0.85f, 0.82f, 0.75f), 0.0f, 0.20f, null, Vector2.one);
        matTierraBorde = CreateOrUpdateMaterial("Mat_TierraBorde", new Color(0.48f, 0.40f, 0.32f), 0.0f, 0.08f, texDirt, new Vector2(12f, 1f));

        matPlasticoNaranja = CreateOrUpdateMaterial("Mat_PlasticoNaranja", new Color(0.82f, 0.36f, 0.12f), 0.0f, 0.45f, null, Vector2.one);
        matGoma = CreateOrUpdateMaterial("Mat_Goma", new Color(0.14f, 0.14f, 0.15f), 0.0f, 0.22f, null, Vector2.one);
        matBandeja = CreateOrUpdateMaterial("Mat_Bandeja", new Color(0.68f, 0.70f, 0.72f), 0.85f, 0.55f, null, Vector2.one);
        matPorcelana = CreateOrUpdateMaterial("Mat_Porcelana", new Color(0.86f, 0.87f, 0.85f), 0.05f, 0.65f, null, Vector2.one);
        matColchon = CreateOrUpdateMaterial("Mat_Colchon", new Color(0.34f, 0.39f, 0.44f), 0.0f, 0.12f, null, Vector2.one);
    }

    private static Texture2D EnsureConcreteFloorTexture()
    {
        return GetOrCreatePngTexture("Tex_ConcretoSuelo", 256, (x, y, size, rng) =>
        {
            float u = (float)x / size;
            float v = (float)y / size;
            float baseNoise = Mathf.PerlinNoise(u * 6f + 1.2f, v * 6f + 3.4f);
            float stains = Mathf.PerlinNoise(u * 3f + 9.1f, v * 3f + 4.7f);
            float fine = ((float)rng.NextDouble() - 0.5f) * 0.08f;

            float val = 0.52f + (baseNoise - 0.5f) * 0.20f + fine;
            if (stains > 0.62f)
            {
                val -= (stains - 0.62f) * 0.45f; // Manchas oscuras en el concreto
            }

            // Juntas de losas
            if (x % 128 <= 1 || y % 128 <= 1)
            {
                val *= 0.68f;
            }

            val = Mathf.Clamp01(val);
            return new Color(val, val * 0.99f, val * 0.97f, 1f);
        });
    }

    private static Texture2D EnsureWallPanelTexture()
    {
        return GetOrCreatePngTexture("Tex_MuroPanel", 256, (x, y, size, rng) =>
        {
            float u = (float)x / size;
            float v = (float)y / size;
            float noise = Mathf.PerlinNoise(u * 7f + 2.5f, v * 5f + 8.1f);
            float streaks = Mathf.PerlinNoise(u * 24f + 4.2f, v * 2.5f);
            float fine = ((float)rng.NextDouble() - 0.5f) * 0.07f;

            float val = 0.56f + (noise - 0.5f) * 0.18f - (streaks * 0.10f) + fine;
            // Desgaste inferior por humedad
            if (v < 0.22f)
            {
                val -= (0.22f - v) * 0.65f;
            }

            // Paneles verticales y horizontales
            if (x % 64 == 0 || y % 128 == 0)
            {
                val *= 0.65f;
            }

            val = Mathf.Clamp01(val);
            return new Color(val, val, val * 1.01f, 1f);
        });
    }

    private static Texture2D EnsureMetalTexture()
    {
        return GetOrCreatePngTexture("Tex_Metal", 128, (x, y, size, rng) =>
        {
            float u = (float)x / size;
            float v = (float)y / size;
            float brushed = Mathf.PerlinNoise(u * 4f, v * 48f);
            float wear = Mathf.PerlinNoise(u * 9f + 3f, v * 9f + 7f);
            float val = 0.68f + (brushed - 0.5f) * 0.16f + (wear - 0.5f) * 0.14f;
            if (x % 32 == 0) val *= 0.85f;
            val = Mathf.Clamp01(val);
            return new Color(val, val, val, 1f);
        });
    }

    private static Texture2D EnsureWoodTexture()
    {
        return GetOrCreatePngTexture("Tex_Madera", 128, (x, y, size, rng) =>
        {
            float u = (float)x / size;
            float v = (float)y / size;
            float ring = Mathf.Sin((v * 18f + Mathf.PerlinNoise(u * 3f, v * 6f) * 3.5f) * Mathf.PI);
            float val = 0.64f + ring * 0.12f + ((float)rng.NextDouble() - 0.5f) * 0.05f;
            if (y % 42 == 0) val *= 0.72f;
            val = Mathf.Clamp01(val);
            return new Color(val, val * 0.88f, val * 0.76f, 1f);
        });
    }

    private static Texture2D EnsureAsphaltTexture()
    {
        return GetOrCreatePngTexture("Tex_Asfalto", 256, (x, y, size, rng) =>
        {
            float u = (float)x / size;
            float v = (float)y / size;
            float baseN = Mathf.PerlinNoise(u * 10f, v * 10f);
            float grit = ((float)rng.NextDouble() - 0.5f) * 0.18f;
            float val = Mathf.Clamp01(0.45f + (baseN - 0.5f) * 0.12f + grit);
            return new Color(val, val, val * 1.02f, 1f);
        });
    }

    private static Texture2D EnsureDirtTexture()
    {
        return GetOrCreatePngTexture("Tex_Tierra", 128, (x, y, size, rng) =>
        {
            float u = (float)x / size;
            float v = (float)y / size;
            float clod = Mathf.PerlinNoise(u * 12f + 4.4f, v * 12f + 1.9f);
            float pebble = ((float)rng.NextDouble() - 0.5f) * 0.16f;
            float val = Mathf.Clamp01(0.55f + (clod - 0.5f) * 0.25f + pebble);
            return new Color(val, val * 0.90f, val * 0.78f, 1f);
        });
    }

    private delegate Color PixelGenerator(int x, int y, int size, System.Random rng);

    private static Texture2D GetOrCreatePngTexture(string fileName, int size, PixelGenerator generator)
    {
        string texPath = Path.Combine(MaterialsFolder, fileName + ".png").Replace("\\", "/");
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (existing != null)
        {
            return existing;
        }

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Color[] pixels = new Color[size * size];
        System.Random rng = new System.Random(fileName.GetHashCode());

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                pixels[y * size + x] = generator(x, y, size, rng);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        File.WriteAllBytes(texPath, tex.EncodeToPNG());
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

    private static Material CreateOrUpdateMaterial(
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

    #region Patio, Muros y Detalles Arquitectónicos

    private static void ConfigureYardAndWalls(Transform carcel)
    {
        Transform suelo = FindChildByNames(carcel, "Suelo");
        if (suelo != null)
        {
            suelo.localPosition = Vector3.zero;
            suelo.localRotation = Quaternion.identity;
            suelo.localScale = new Vector3(6f, 1f, 6f);
            AssignMaterial(suelo.gameObject, matSuelo);

            MeshCollider oldMeshCol = suelo.GetComponent<MeshCollider>();
            if (oldMeshCol != null)
            {
                Object.DestroyImmediate(oldMeshCol);
            }

            BoxCollider floorBox = suelo.GetComponent<BoxCollider>();
            if (floorBox == null)
            {
                floorBox = suelo.gameObject.AddComponent<BoxCollider>();
            }
            floorBox.center = new Vector3(0f, -0.5f, 0f);
            floorBox.size = new Vector3(10f, 1f, 10f);
            floorBox.enabled = true;
            floorBox.isTrigger = false;
            suelo.gameObject.layer = 0;

            EditorUtility.SetDirty(suelo);
            EditorUtility.SetDirty(floorBox);
        }

        ConfigureWall(carcel, new Vector3(0f, 4f, 30f), new Vector3(61f, 8f, 1f), "Muro_Norte", "MuroNorte");
        ConfigureWall(carcel, new Vector3(0f, 4f, -30f), new Vector3(61f, 8f, 1f), "Muro_Sur", "MuroSur");
        ConfigureWall(carcel, new Vector3(30f, 4f, 0f), new Vector3(1f, 8f, 61f), "Muro_Este", "MuroEste");
        ConfigureWall(carcel, new Vector3(-30f, 4f, 0f), new Vector3(1f, 8f, 61f), "Muro_Oeste", "MuroOeste");
    }

    private static void ConfigureWall(Transform parent, Vector3 pos, Vector3 scale, params string[] possibleNames)
    {
        Transform wall = FindChildByNames(parent, possibleNames);
        if (wall == null) return;

        wall.localPosition = pos;
        wall.localRotation = Quaternion.identity;
        wall.localScale = scale;
        wall.gameObject.layer = 0;
        AssignMaterial(wall.gameObject, matMuroConcreto);

        Collider col = wall.GetComponent<Collider>();
        if (col == null)
        {
            col = wall.gameObject.AddComponent<BoxCollider>();
        }
        col.enabled = true;
        col.isTrigger = false;

        EditorUtility.SetDirty(wall);
        EditorUtility.SetDirty(col);
    }

    private static void BuildWallDetails(Transform propsParent)
    {
        GameObject detailGroup = CreateContainer("DetalleMuros", propsParent);

        // Zócalos, remates, pilastras y franjas de tierra en los 4 muros (sin colliders extra)
        BuildSingleWallDetail(detailGroup.transform, "Detalle_Norte", new Vector3(0f, 0f, 29.45f), 59f, true, -1f);
        BuildSingleWallDetail(detailGroup.transform, "Detalle_Sur", new Vector3(0f, 0f, -29.45f), 59f, true, 1f);
        BuildSingleWallDetail(detailGroup.transform, "Detalle_Este", new Vector3(29.45f, 0f, 0f), 59f, false, -1f);
        BuildSingleWallDetail(detailGroup.transform, "Detalle_Oeste", new Vector3(-29.45f, 0f, 0f), 59f, false, 1f);
    }

    private static void BuildSingleWallDetail(Transform parent, string name, Vector3 innerFacePos, float length, bool alongX, float inwardSign)
    {
        GameObject g = CreateContainer(name, parent);
        g.transform.localPosition = innerFacePos;
        Quaternion rot = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
        g.transform.localRotation = rot;

        // Zócalo inferior
        CreatePrimitive(PrimitiveType.Cube, "Zocalo", g.transform, new Vector3(0f, 0.28f, inwardSign * 0.14f), new Vector3(length, 0.56f, 0.28f), Quaternion.identity, matMuroPilastra, false);
        // Remate superior
        CreatePrimitive(PrimitiveType.Cube, "RemateSup", g.transform, new Vector3(0f, 7.85f, inwardSign * 0.18f), new Vector3(length, 0.36f, 0.40f), Quaternion.identity, matMuroPilastra, false);
        // Franja de tierra en el borde del suelo
        CreatePrimitive(PrimitiveType.Cube, "BordeTierra", g.transform, new Vector3(0f, 0.006f, inwardSign * 0.7f), new Vector3(length, 0.012f, 1.4f), Quaternion.identity, matTierraBorde, false);

        // Pilastras cada 10 m
        for (float offset = -20f; offset <= 20f; offset += 10f)
        {
            CreatePrimitive(PrimitiveType.Cube, "Pilastra", g.transform, new Vector3(offset, 4.0f, inwardSign * 0.18f), new Vector3(0.85f, 8.0f, 0.36f), Quaternion.identity, matMuroPilastra, false);
        }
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

        Quaternion wireRot = alongX ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(90f, 0f, 0f);
        float halfLen = length * 0.5f;

        float[] heights = { 0.25f, 0.50f, 0.75f };
        foreach (float h in heights)
        {
            CreatePrimitive(PrimitiveType.Cylinder, "Hilo", row.transform, new Vector3(0f, h, 0f), new Vector3(0.05f, halfLen, 0.05f), wireRot, matMetalOscuro, false);
        }

        for (float offset = -halfLen + 3f; offset <= halfLen - 3f; offset += 5f)
        {
            Vector3 postPos = alongX ? new Vector3(offset, 0.42f, 0f) : new Vector3(0f, 0.42f, offset);
            CreatePrimitive(PrimitiveType.Cylinder, "PosteAlambre", row.transform, postPos, new Vector3(0.09f, 0.42f, 0.09f), Quaternion.identity, matMetalOscuro, false);
        }
    }

    #endregion

    #region Torres de Vigilancia

    private static void BuildTowers(Transform propsParent)
    {
        GameObject torresGroup = CreateContainer("Torres", propsParent);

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
            CheckOverlapWarning($"Torre_{i + 1}", pos + Vector3.up * 4.8f, new Vector3(1.95f, 4.7f, 1.95f), Quaternion.identity);

            GameObject tower = CreateContainer($"Torre_{i + 1}", torresGroup.transform);
            tower.transform.localPosition = pos;

            // Base de concreto 4x4
            CreatePrimitive(PrimitiveType.Cube, "BaseConcreto", tower.transform, new Vector3(0f, 0.25f, 0f), new Vector3(4.2f, 0.5f, 4.2f), Quaternion.identity, matMuroPilastra, true);

            // 4 pilares metálicos + refuerzos medios hasta y = 7.0
            Vector2[] pillarOffsets =
            {
                new Vector2(-1.65f,  1.65f),
                new Vector2( 1.65f,  1.65f),
                new Vector2(-1.65f, -1.65f),
                new Vector2( 1.65f, -1.65f)
            };

            foreach (Vector2 offset in pillarOffsets)
            {
                CreatePrimitive(PrimitiveType.Cylinder, "Pilar", tower.transform, new Vector3(offset.x, 3.65f, offset.y), new Vector3(0.42f, 3.35f, 0.42f), Quaternion.identity, matMetalOscuro, true);
                CreatePrimitive(PrimitiveType.Cylinder, "PosteCabina", tower.transform, new Vector3(offset.x, 8.25f, offset.y), new Vector3(0.20f, 1.15f, 0.20f), Quaternion.identity, matMetalOscuro, false);
            }

            // Vigas horizontales intermedias (y = 3.5)
            CreatePrimitive(PrimitiveType.Cube, "Viga_N", tower.transform, new Vector3(0f, 3.5f, 1.65f), new Vector3(3.3f, 0.22f, 0.22f), Quaternion.identity, matMetalOscuro, false);
            CreatePrimitive(PrimitiveType.Cube, "Viga_S", tower.transform, new Vector3(0f, 3.5f, -1.65f), new Vector3(3.3f, 0.22f, 0.22f), Quaternion.identity, matMetalOscuro, false);
            CreatePrimitive(PrimitiveType.Cube, "Viga_E", tower.transform, new Vector3(1.65f, 3.5f, 0f), new Vector3(0.22f, 0.22f, 3.3f), Quaternion.identity, matMetalOscuro, false);
            CreatePrimitive(PrimitiveType.Cube, "Viga_O", tower.transform, new Vector3(-1.65f, 3.5f, 0f), new Vector3(0.22f, 0.22f, 3.3f), Quaternion.identity, matMetalOscuro, false);

            // Plataforma a 7.0 m
            CreatePrimitive(PrimitiveType.Cube, "Plataforma", tower.transform, new Vector3(0f, 7.0f, 0f), new Vector3(4.0f, 0.35f, 4.0f), Quaternion.identity, matConcreto, true);

            // Cabina de vigilancia (paredes bajas + techo a ~9.5 m)
            CreatePrimitive(PrimitiveType.Cube, "Cabina_N", tower.transform, new Vector3(0f, 7.7f, 1.88f), new Vector3(3.8f, 1.05f, 0.18f), Quaternion.identity, matOxido, true);
            CreatePrimitive(PrimitiveType.Cube, "Cabina_S", tower.transform, new Vector3(0f, 7.7f, -1.88f), new Vector3(3.8f, 1.05f, 0.18f), Quaternion.identity, matOxido, true);
            CreatePrimitive(PrimitiveType.Cube, "Cabina_E", tower.transform, new Vector3(1.88f, 7.7f, 0f), new Vector3(0.18f, 1.05f, 3.6f), Quaternion.identity, matOxido, true);
            CreatePrimitive(PrimitiveType.Cube, "Cabina_O", tower.transform, new Vector3(-1.88f, 7.7f, 0f), new Vector3(0.18f, 1.05f, 3.6f), Quaternion.identity, matOxido, true);
            CreatePrimitive(PrimitiveType.Cube, "Techo", tower.transform, new Vector3(0f, 9.4f, 0f), new Vector3(4.4f, 0.26f, 4.4f), Quaternion.identity, matMetalOscuro, true);

            // Carcasa visual del foco apuntando al patio
            Vector3 inwardDir = new Vector3(pos.x > 0 ? -1f : 1f, -0.45f, pos.z > 0 ? -1f : 1f).normalized;
            Quaternion focoRot = Quaternion.LookRotation(inwardDir);
            CreatePrimitive(PrimitiveType.Cylinder, "FocoCarcasa", tower.transform, new Vector3(pos.x > 0 ? -1.5f : 1.5f, 7.6f, pos.z > 0 ? -1.5f : 1.5f), new Vector3(0.4f, 0.25f, 0.4f), focoRot * Quaternion.Euler(90f, 0f, 0f), matMetalOscuro, false);
        }

        Physics.SyncTransforms();
    }

    #endregion

    #region Zona Norte: Celdas Detalladas (24 x 6 x 8)

    private static void BuildNorthCells(Transform propsParent)
    {
        Vector3 blockPos = SnapToGrid(new Vector3(0f, 0f, 25.5f));
        CheckOverlapWarning("Celdas_Norte", blockPos + Vector3.up * 3.0f, new Vector3(11.9f, 2.9f, 3.9f), Quaternion.identity);

        GameObject cells = CreateContainer("Celdas_Norte", propsParent);
        cells.transform.localPosition = blockPos;

        // Techo y estructura principal (24 x 6 x 8)
        CreatePrimitive(PrimitiveType.Cube, "TechoCeldas", cells.transform, new Vector3(0f, 5.85f, 0f), new Vector3(24.0f, 0.3f, 8.0f), Quaternion.identity, matConcreto, true);
        CreatePrimitive(PrimitiveType.Cube, "CornisaCeldas", cells.transform, new Vector3(0f, 5.62f, -4.08f), new Vector3(24.2f, 0.22f, 0.2f), Quaternion.identity, matMuroPilastra, false);

        CreatePrimitive(PrimitiveType.Cube, "Muro_Izq", cells.transform, new Vector3(-11.8f, 2.85f, 0f), new Vector3(0.4f, 5.7f, 8.0f), Quaternion.identity, matMuroConcreto, true);
        CreatePrimitive(PrimitiveType.Cube, "Muro_Der", cells.transform, new Vector3(11.8f, 2.85f, 0f), new Vector3(0.4f, 5.7f, 8.0f), Quaternion.identity, matMuroConcreto, true);
        CreatePrimitive(PrimitiveType.Cube, "Divisor_Izq", cells.transform, new Vector3(-4.0f, 2.85f, 0f), new Vector3(0.35f, 5.7f, 8.0f), Quaternion.identity, matMuroConcreto, true);
        CreatePrimitive(PrimitiveType.Cube, "Divisor_Der", cells.transform, new Vector3(4.0f, 2.85f, 0f), new Vector3(0.35f, 5.7f, 8.0f), Quaternion.identity, matMuroConcreto, true);

        // Barrotes frontales con entrada central de 4 m (-2 a +2)
        BuildCellBars(cells.transform, "Reja_Izq", -11.6f, -2.0f, -3.9f, 5.7f);
        BuildCellBars(cells.transform, "Reja_Der", 2.0f, 11.6f, -3.9f, 5.7f);

        // Dintel y puerta abierta de celda en la entrada central
        CreatePrimitive(PrimitiveType.Cube, "DintelEntrada", cells.transform, new Vector3(0f, 5.0f, -3.9f), new Vector3(4.2f, 1.4f, 0.3f), Quaternion.identity, matMetalOscuro, true);
        BuildOpenCellDoor(cells.transform, "Puerta_Izq", new Vector3(-2.0f, 0f, -3.9f), 1f);
        BuildOpenCellDoor(cells.transform, "Puerta_Der", new Vector3(2.0f, 0f, -3.9f), -1f);

        // Mobiliario interno en las 3 celdas: literas y retretes simples
        BuildCellInterior(cells.transform, "Interior_Izq", -8.0f, -1f);
        BuildCellInterior(cells.transform, "Interior_Centro", 0.0f, 1f);
        BuildCellInterior(cells.transform, "Interior_Der", 8.0f, 1f);

        Physics.SyncTransforms();
    }

    private static void BuildOpenCellDoor(Transform parent, string name, Vector3 hingePos, float sideSign)
    {
        GameObject door = CreateContainer(name, parent);
        door.transform.localPosition = hingePos;
        // Puerta abierta hacia adentro (90 grados) para dejar el paso libre
        door.transform.localRotation = Quaternion.Euler(0f, sideSign * 85f, 0f);

        CreatePrimitive(PrimitiveType.Cube, "MarcoVert", door.transform, new Vector3(sideSign * 0.9f, 2.15f, 0f), new Vector3(1.8f, 0.1f, 0.1f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "MarcoInf", door.transform, new Vector3(sideSign * 0.9f, 0.12f, 0f), new Vector3(1.8f, 0.1f, 0.1f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "Borde", door.transform, new Vector3(sideSign * 1.75f, 2.15f, 0f), new Vector3(0.1f, 4.2f, 0.1f), Quaternion.identity, matMetalOscuro, false);

        for (float x = 0.3f; x <= 1.5f; x += 0.35f)
        {
            CreatePrimitive(PrimitiveType.Cylinder, "BarrotePuerta", door.transform, new Vector3(sideSign * x, 2.15f, 0f), new Vector3(0.07f, 2.05f, 0.07f), Quaternion.identity, matMetalOscuro, false);
        }
    }

    private static void BuildCellInterior(Transform parent, string name, float centerX, float sideSign)
    {
        GameObject interior = CreateContainer(name, parent);
        interior.transform.localPosition = new Vector3(centerX, 0f, 1.5f);

        // Litera (2 camas apiladas junto al muro de cada celda, sin bloquear el centro)
        float bunkX = sideSign * 2.4f;
        GameObject bunk = CreateContainer("Litera", interior.transform);
        bunk.transform.localPosition = new Vector3(bunkX, 0f, 0.5f);

        BoxCollider bunkCol = bunk.AddComponent<BoxCollider>();
        bunkCol.center = new Vector3(0f, 1.0f, 0f);
        bunkCol.size = new Vector3(1.1f, 2.0f, 2.1f);

        // 4 postes de la litera
        CreatePrimitive(PrimitiveType.Cube, "Poste_1", bunk.transform, new Vector3(-0.48f, 1.05f, 0.98f), new Vector3(0.07f, 2.1f, 0.07f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "Poste_2", bunk.transform, new Vector3(0.48f, 1.05f, 0.98f), new Vector3(0.07f, 2.1f, 0.07f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "Poste_3", bunk.transform, new Vector3(-0.48f, 1.05f, -0.98f), new Vector3(0.07f, 2.1f, 0.07f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "Poste_4", bunk.transform, new Vector3(0.48f, 1.05f, -0.98f), new Vector3(0.07f, 2.1f, 0.07f), Quaternion.identity, matMetalOscuro, false);

        // Somieres y colchones
        CreatePrimitive(PrimitiveType.Cube, "BaseInf", bunk.transform, new Vector3(0f, 0.45f, 0f), new Vector3(1.0f, 0.08f, 2.0f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "ColchonInf", bunk.transform, new Vector3(0f, 0.56f, 0f), new Vector3(0.92f, 0.14f, 1.92f), Quaternion.identity, matColchon, false);
        CreatePrimitive(PrimitiveType.Cube, "BaseSup", bunk.transform, new Vector3(0f, 1.55f, 0f), new Vector3(1.0f, 0.08f, 2.0f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "ColchonSup", bunk.transform, new Vector3(0f, 1.66f, 0f), new Vector3(0.92f, 0.14f, 1.92f), Quaternion.identity, matColchon, false);

        // Retrete simple en esquina opuesta (sin collider molesto)
        GameObject toilet = CreateContainer("Retrete", interior.transform);
        toilet.transform.localPosition = new Vector3(-sideSign * 2.6f, 0f, 1.6f);
        CreatePrimitive(PrimitiveType.Cylinder, "Base", toilet.transform, new Vector3(0f, 0.2f, 0f), new Vector3(0.42f, 0.2f, 0.42f), Quaternion.identity, matPorcelana, false);
        CreatePrimitive(PrimitiveType.Cube, "Tanque", toilet.transform, new Vector3(0f, 0.55f, 0.24f), new Vector3(0.46f, 0.45f, 0.22f), Quaternion.identity, matPorcelana, false);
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
            CreatePrimitive(PrimitiveType.Cylinder, "Barrote", section.transform, new Vector3(x, height * 0.5f, localZ), new Vector3(0.085f, height * 0.5f, 0.085f), Quaternion.identity, matMetalOscuro, false);
        }
    }

    #endregion

    #region Zona Este: Comedor con Mesas, Bancas y Bandejas

    private static void BuildEastDiningArea(Transform propsParent, System.Random rng)
    {
        GameObject dining = CreateContainer("Comedor_Este", propsParent);

        float[] rowZ = { 5.5f, 0.0f, -5.5f };
        float tableX = 20.0f;

        for (int i = 0; i < rowZ.Length; i++)
        {
            Vector3 tablePos = SnapToGrid(new Vector3(tableX, 0f, rowZ[i]));
            BuildTableWithTrays(dining.transform, $"Mesa_{i + 1}", tablePos, 90f, rng);

            Vector3 leftBenchPos = SnapToGrid(new Vector3(tableX - 1.0f, 0f, rowZ[i]));
            Vector3 rightBenchPos = SnapToGrid(new Vector3(tableX + 1.0f, 0f, rowZ[i]));
            BuildBench(dining.transform, $"Banca_{i * 2 + 1}", leftBenchPos, 90f);
            BuildBench(dining.transform, $"Banca_{i * 2 + 2}", rightBenchPos, 90f);
        }

        Physics.SyncTransforms();
    }

    private static void BuildTableWithTrays(Transform parent, string name, Vector3 pos, float yRot, System.Random rng)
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

        // Bandejas metálicas sobre la mesa (sin colliders)
        float[] trayXs = { -0.45f, 0.42f };
        for (int t = 0; t < trayXs.Length; t++)
        {
            float zOff = (t == 0 ? 0.16f : -0.16f);
            float yawVar = (float)(rng.NextDouble() * 14.0 - 7.0);
            CreatePrimitive(PrimitiveType.Cube, $"Bandeja_{t + 1}", obj.transform, new Vector3(trayXs[t], 0.765f, zOff), new Vector3(0.42f, 0.025f, 0.30f), Quaternion.Euler(0f, yawVar, 0f), matBandeja, false);
        }

        Physics.SyncTransforms();
    }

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

    #region Zona Oeste: Contenedores con Nervaduras y Barriles

    private static void BuildWestCargoArea(Transform propsParent, System.Random rng)
    {
        GameObject cargo = CreateContainer("Carga_Oeste", propsParent);

        // Grupo L Norte-Oeste
        BuildContainer(cargo.transform, "Contenedor_NO_1", SnapToGrid(new Vector3(-19.5f, 0f, 12.0f)), 0f, matContenedorAzul);
        BuildContainer(cargo.transform, "Contenedor_NO_2", SnapToGrid(new Vector3(-21.5f, 0f, 7.5f)), 90f, matOxido);

        BuildBarrel(cargo.transform, "Barril_NO_1", SnapToGrid(new Vector3(-18.0f, 0f, 8.5f)), rng, matOxido);
        BuildBarrel(cargo.transform, "Barril_NO_2", SnapToGrid(new Vector3(-17.0f, 0f, 8.5f)), rng, matMetalOscuro);
        BuildBarrel(cargo.transform, "Barril_NO_3", SnapToGrid(new Vector3(-18.0f, 0f, 7.5f)), rng, matContenedorVerde);

        // Grupo L Sur-Oeste
        BuildContainer(cargo.transform, "Contenedor_SO_1", SnapToGrid(new Vector3(-19.5f, 0f, -12.0f)), 0f, matContenedorVerde);
        BuildContainer(cargo.transform, "Contenedor_SO_2", SnapToGrid(new Vector3(-21.5f, 0f, -7.5f)), 90f, matContenedorRojo);

        BuildBarrel(cargo.transform, "Barril_SO_1", SnapToGrid(new Vector3(-18.0f, 0f, -8.5f)), rng, matMetalOscuro);
        BuildBarrel(cargo.transform, "Barril_SO_2", SnapToGrid(new Vector3(-17.0f, 0f, -8.5f)), rng, matOxido);
        BuildBarrel(cargo.transform, "Barril_SO_3", SnapToGrid(new Vector3(-18.0f, 0f, -7.5f)), rng, matContenedorAzul);
    }

    private static void BuildContainer(Transform parent, string name, Vector3 pos, float yRot, Material mat)
    {
        Quaternion rot = Quaternion.Euler(0f, SnapRotation90(yRot), 0f);
        CheckOverlapWarning(name, pos + Vector3.up * 1.35f, new Vector3(2.96f, 1.25f, 1.16f), rot);

        GameObject obj = CreateContainer(name, parent);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = rot;

        // Cuerpo principal con collider
        CreatePrimitive(PrimitiveType.Cube, "Cuerpo", obj.transform, new Vector3(0f, 1.3f, 0f), new Vector3(6.0f, 2.6f, 2.4f), Quaternion.identity, mat, true);
        CreatePrimitive(PrimitiveType.Cube, "MarcoSup", obj.transform, new Vector3(0f, 2.62f, 0f), new Vector3(6.08f, 0.08f, 2.48f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "MarcoInf", obj.transform, new Vector3(0f, 0.05f, 0f), new Vector3(6.08f, 0.10f, 2.48f), Quaternion.identity, matMetalOscuro, false);

        // Nervaduras verticales a ambos costados (sin colliders)
        for (float x = -2.5f; x <= 2.5f; x += 0.625f)
        {
            CreatePrimitive(PrimitiveType.Cube, "Nervadura_A", obj.transform, new Vector3(x, 1.3f, 1.22f), new Vector3(0.08f, 2.44f, 0.06f), Quaternion.identity, mat, false);
            CreatePrimitive(PrimitiveType.Cube, "Nervadura_B", obj.transform, new Vector3(x, 1.3f, -1.22f), new Vector3(0.08f, 2.44f, 0.06f), Quaternion.identity, mat, false);
        }

        Physics.SyncTransforms();
    }

    private static void BuildBarrel(Transform parent, string name, Vector3 pos, System.Random rng, Material mat)
    {
        float yRot = (float)(rng.NextDouble() * 10.0 - 5.0);
        float scaleVar = 0.96f + (float)rng.NextDouble() * 0.08f;
        Quaternion rot = Quaternion.Euler(0f, yRot, 0f);
        CheckOverlapWarning(name, pos + Vector3.up * 0.48f, new Vector3(0.28f, 0.42f, 0.28f), rot);

        GameObject obj = CreateContainer(name, parent);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = rot;

        CreatePrimitive(PrimitiveType.Cylinder, "BarrilMesh", obj.transform, new Vector3(0f, 0.45f * scaleVar, 0f), new Vector3(0.6f * scaleVar, 0.45f * scaleVar, 0.6f * scaleVar), Quaternion.identity, mat, true);
        CreatePrimitive(PrimitiveType.Cylinder, "AroSup", obj.transform, new Vector3(0f, 0.72f * scaleVar, 0f), new Vector3(0.63f * scaleVar, 0.03f, 0.63f * scaleVar), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cylinder, "AroInf", obj.transform, new Vector3(0f, 0.18f * scaleVar, 0f), new Vector3(0.63f * scaleVar, 0.03f, 0.63f * scaleVar), Quaternion.identity, matMetalOscuro, false);

        Physics.SyncTransforms();
    }

    #endregion

    #region Zona Sur: Cancha de Asfalto 28 x 15

    private static void BuildSouthCourt(Transform propsParent)
    {
        GameObject court = CreateContainer("Cancha_Sur", propsParent);
        court.transform.localPosition = SnapToGrid(new Vector3(0f, 0f, -18.5f));

        float width = 28f;
        float depth = 15f;
        float lineThickness = 0.16f;
        float lineY = 0.02f;

        // Superficie de asfalto fina sin collider
        CreatePrimitive(PrimitiveType.Cube, "AsfaltoCancha", court.transform, new Vector3(0f, 0.006f, 0f), new Vector3(width + 1.2f, 0.012f, depth + 1.2f), Quaternion.identity, matAsfaltoCancha, false);

        // Líneas de la cancha
        CreatePrimitive(PrimitiveType.Cube, "Linea_Norte", court.transform, new Vector3(0f, lineY, depth * 0.5f), new Vector3(width, 0.016f, lineThickness), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Linea_Sur", court.transform, new Vector3(0f, lineY, -depth * 0.5f), new Vector3(width, 0.016f, lineThickness), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Linea_Oeste", court.transform, new Vector3(-width * 0.5f, lineY, 0f), new Vector3(lineThickness, 0.016f, depth), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Linea_Este", court.transform, new Vector3(width * 0.5f, lineY, 0f), new Vector3(lineThickness, 0.016f, depth), Quaternion.identity, matLineaCancha, false);

        CreatePrimitive(PrimitiveType.Cube, "Linea_Central", court.transform, new Vector3(0f, lineY, 0f), new Vector3(lineThickness, 0.016f, depth), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Centro_N", court.transform, new Vector3(0f, lineY, 1.8f), new Vector3(3.6f, 0.016f, lineThickness), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Centro_S", court.transform, new Vector3(0f, lineY, -1.8f), new Vector3(3.6f, 0.016f, lineThickness), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Centro_O", court.transform, new Vector3(-1.8f, lineY, 0f), new Vector3(lineThickness, 0.016f, 3.6f), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Centro_E", court.transform, new Vector3(1.8f, lineY, 0f), new Vector3(lineThickness, 0.016f, 3.6f), Quaternion.identity, matLineaCancha, false);

        BuildCourtKey(court.transform, -width * 0.5f, 1f, lineY, lineThickness);
        BuildCourtKey(court.transform, width * 0.5f, -1f, lineY, lineThickness);

        BuildHoop(court.transform, "Aro_Oeste", new Vector3(-14.5f, 0f, 0f), 1f);
        BuildHoop(court.transform, "Aro_Este", new Vector3(14.5f, 0f, 0f), -1f);

        Physics.SyncTransforms();
    }

    private static void BuildCourtKey(Transform parent, float edgeX, float dirToCenter, float y, float thickness)
    {
        float keyDepth = 4.5f;
        float keyWidth = 5.0f;
        float midX = edgeX + dirToCenter * (keyDepth * 0.5f);

        CreatePrimitive(PrimitiveType.Cube, "Area_Frente", parent, new Vector3(edgeX + dirToCenter * keyDepth, y, 0f), new Vector3(thickness, 0.016f, keyWidth), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Area_N", parent, new Vector3(midX, y, keyWidth * 0.5f), new Vector3(keyDepth, 0.016f, thickness), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Area_S", parent, new Vector3(midX, y, -keyWidth * 0.5f), new Vector3(keyDepth, 0.016f, thickness), Quaternion.identity, matLineaCancha, false);
    }

    private static void BuildHoop(Transform parent, string name, Vector3 localPos, float inwardSign)
    {
        Vector3 worldPos = parent.TransformPoint(localPos);
        CheckOverlapWarning(name, worldPos + Vector3.up * 1.8f, new Vector3(0.2f, 1.7f, 0.2f), Quaternion.identity);

        GameObject hoop = CreateContainer(name, parent);
        hoop.transform.localPosition = localPos;

        CreatePrimitive(PrimitiveType.Cylinder, "Poste", hoop.transform, new Vector3(0f, 1.8f, 0f), new Vector3(0.24f, 1.8f, 0.24f), Quaternion.identity, matMetalOscuro, true);
        CreatePrimitive(PrimitiveType.Cube, "BasePoste", hoop.transform, new Vector3(0f, 0.15f, 0f), new Vector3(0.55f, 0.3f, 0.55f), Quaternion.identity, matConcreto, false);
        CreatePrimitive(PrimitiveType.Cube, "Brazo", hoop.transform, new Vector3(inwardSign * 0.45f, 3.35f, 0f), new Vector3(0.9f, 0.14f, 0.14f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "Tablero", hoop.transform, new Vector3(inwardSign * 0.9f, 3.5f, 0f), new Vector3(0.08f, 1.1f, 1.8f), Quaternion.identity, matLineaCancha, true);

        float ringX = inwardSign * 1.25f;
        float ringY = 3.05f;
        CreatePrimitive(PrimitiveType.Cube, "Aro_1", hoop.transform, new Vector3(ringX + inwardSign * 0.28f, ringY, 0f), new Vector3(0.05f, 0.05f, 0.56f), Quaternion.identity, matOxido, false);
        CreatePrimitive(PrimitiveType.Cube, "Aro_2", hoop.transform, new Vector3(ringX - inwardSign * 0.28f, ringY, 0f), new Vector3(0.05f, 0.05f, 0.56f), Quaternion.identity, matOxido, false);
        CreatePrimitive(PrimitiveType.Cube, "Aro_3", hoop.transform, new Vector3(ringX, ringY, 0.28f), new Vector3(0.56f, 0.05f, 0.05f), Quaternion.identity, matOxido, false);
        CreatePrimitive(PrimitiveType.Cube, "Aro_4", hoop.transform, new Vector3(ringX, ringY, -0.28f), new Vector3(0.56f, 0.05f, 0.05f), Quaternion.identity, matOxido, false);
    }

    #endregion

    #region Cobertura y Props Dispersos

    private static void BuildCoverWalls(Transform propsParent)
    {
        GameObject coverGroup = CreateContainer("MurosCobertura", propsParent);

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
        CreatePrimitive(PrimitiveType.Cube, "Remate", obj.transform, new Vector3(0f, 1.22f, 0f), new Vector3(4.06f, 0.08f, 0.46f), Quaternion.identity, matMuroPilastra, false);

        Physics.SyncTransforms();
    }

    private static void BuildScatteredProps(Transform propsParent, System.Random rng)
    {
        GameObject scattered = CreateContainer("PropsDispersos", propsParent);

        // Cajas de madera (con collider sólido)
        Vector3[] cratePositions =
        {
            SnapToGrid(new Vector3(-14.5f, 0f,  13.5f)),
            SnapToGrid(new Vector3(-14.5f, 0f, -13.5f)),
            SnapToGrid(new Vector3( 15.0f, 0f,  12.0f)),
            SnapToGrid(new Vector3( 15.0f, 0f, -11.5f))
        };

        for (int i = 0; i < cratePositions.Length; i++)
        {
            BuildCrate(scattered.transform, $"Caja_{i + 1}", cratePositions[i], rng);
        }

        // Palés decorativos (sin collider para no trabar cámara ni NavMesh)
        BuildPallet(scattered.transform, "Pale_1", SnapToGrid(new Vector3(-15.5f, 0f, 4.5f)), 0f);
        BuildPallet(scattered.transform, "Pale_2", SnapToGrid(new Vector3(-15.5f, 0f, -4.5f)), 90f);
        BuildPallet(scattered.transform, "Pale_3", SnapToGrid(new Vector3(14.5f, 0f, 14.5f)), 0f);

        // Conos decorativos cerca de la cancha y zona de carga (sin collider)
        Vector3[] conePositions =
        {
            SnapToGrid(new Vector3(-11.0f, 0f, -10.0f)),
            SnapToGrid(new Vector3( 11.0f, 0f, -10.0f)),
            SnapToGrid(new Vector3(-15.0f, 0f,   9.5f)),
            SnapToGrid(new Vector3( 16.5f, 0f,  -9.0f))
        };
        for (int i = 0; i < conePositions.Length; i++)
        {
            BuildTrafficCone(scattered.transform, $"Cono_{i + 1}", conePositions[i]);
        }

        // Neumáticos decorativos agrupados (sin collider)
        BuildTireStack(scattered.transform, "Neumaticos_1", SnapToGrid(new Vector3(-16.0f, 0f, 16.5f)), rng);
        BuildTireStack(scattered.transform, "Neumaticos_2", SnapToGrid(new Vector3(16.5f, 0f, -16.5f)), rng);
    }

    private static void BuildCrate(Transform parent, string name, Vector3 pos, System.Random rng)
    {
        float scaleVar = 0.94f + (float)rng.NextDouble() * 0.12f;
        float size = 0.9f * scaleVar;
        Quaternion rot = Quaternion.Euler(0f, SnapRotation90((float)(rng.Next(0, 4) * 90)), 0f);
        CheckOverlapWarning(name, pos + Vector3.up * (size * 0.5f + 0.05f), Vector3.one * (size * 0.48f), rot);

        GameObject obj = CreateContainer(name, parent);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = rot;

        CreatePrimitive(PrimitiveType.Cube, "CajaMesh", obj.transform, new Vector3(0f, size * 0.5f, 0f), new Vector3(size, size, size), Quaternion.identity, matMadera, true);
        CreatePrimitive(PrimitiveType.Cube, "Refuerzo", obj.transform, new Vector3(0f, size * 0.5f, 0f), new Vector3(size * 1.03f, size * 0.16f, size * 1.03f), Quaternion.identity, matMetalOscuro, false);

        Physics.SyncTransforms();
    }

    private static void BuildPallet(Transform parent, string name, Vector3 pos, float yRot)
    {
        Quaternion rot = Quaternion.Euler(0f, SnapRotation90(yRot), 0f);
        CheckOverlapWarning(name, pos + Vector3.up * 0.12f, new Vector3(0.58f, 0.06f, 0.48f), rot);

        GameObject obj = CreateContainer(name, parent);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = rot;

        CreatePrimitive(PrimitiveType.Cube, "Base_A", obj.transform, new Vector3(0f, 0.04f, -0.38f), new Vector3(1.2f, 0.08f, 0.16f), Quaternion.identity, matMadera, false);
        CreatePrimitive(PrimitiveType.Cube, "Base_B", obj.transform, new Vector3(0f, 0.04f, 0.38f), new Vector3(1.2f, 0.08f, 0.16f), Quaternion.identity, matMadera, false);
        for (float z = -0.36f; z <= 0.36f; z += 0.24f)
        {
            CreatePrimitive(PrimitiveType.Cube, "Tabla", obj.transform, new Vector3(0f, 0.10f, z), new Vector3(1.2f, 0.04f, 0.16f), Quaternion.identity, matMadera, false);
        }
    }

    private static void BuildTrafficCone(Transform parent, string name, Vector3 pos)
    {
        CheckOverlapWarning(name, pos + Vector3.up * 0.3f, new Vector3(0.22f, 0.22f, 0.22f), Quaternion.identity);

        GameObject obj = CreateContainer(name, parent);
        obj.transform.localPosition = pos;

        CreatePrimitive(PrimitiveType.Cube, "Base", obj.transform, new Vector3(0f, 0.03f, 0f), new Vector3(0.42f, 0.06f, 0.42f), Quaternion.identity, matGoma, false);
        CreatePrimitive(PrimitiveType.Cylinder, "Cuerpo", obj.transform, new Vector3(0f, 0.24f, 0f), new Vector3(0.28f, 0.20f, 0.28f), Quaternion.identity, matPlasticoNaranja, false);
        CreatePrimitive(PrimitiveType.Cylinder, "Punta", obj.transform, new Vector3(0f, 0.48f, 0f), new Vector3(0.14f, 0.12f, 0.14f), Quaternion.identity, matPlasticoNaranja, false);
    }

    private static void BuildTireStack(Transform parent, string name, Vector3 pos, System.Random rng)
    {
        CheckOverlapWarning(name, pos + Vector3.up * 0.3f, new Vector3(0.38f, 0.22f, 0.38f), Quaternion.identity);

        GameObject obj = CreateContainer(name, parent);
        obj.transform.localPosition = pos;

        CreatePrimitive(PrimitiveType.Cylinder, "Neumatico_1", obj.transform, new Vector3(0f, 0.11f, 0f), new Vector3(0.75f, 0.11f, 0.75f), Quaternion.identity, matGoma, false);
        float offsetX = (float)(rng.NextDouble() * 0.08 - 0.04);
        CreatePrimitive(PrimitiveType.Cylinder, "Neumatico_2", obj.transform, new Vector3(offsetX, 0.33f, 0f), new Vector3(0.75f, 0.11f, 0.75f), Quaternion.identity, matGoma, false);
    }

    #endregion

    #region 12 SpawnPoints Validados

    private static void BuildAndValidateSpawnPoints(Transform spawnsParent)
    {
        Vector3[] spawnPositions =
        {
            SnapToGrid(new Vector3(-18.5f, 0f,  26.5f)),
            SnapToGrid(new Vector3(  0.0f, 0f,  26.5f)),
            SnapToGrid(new Vector3( 18.5f, 0f,  26.5f)),
            SnapToGrid(new Vector3( 26.5f, 0f,  14.0f)),
            SnapToGrid(new Vector3( 26.5f, 0f,   0.0f)),
            SnapToGrid(new Vector3( 26.5f, 0f, -14.0f)),
            SnapToGrid(new Vector3( 16.0f, 0f, -26.5f)),
            SnapToGrid(new Vector3(  0.0f, 0f, -26.5f)),
            SnapToGrid(new Vector3(-16.0f, 0f, -26.5f)),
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
        go.layer = 0;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        return go;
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
        if (center.y - halfExtents.y < 0.05f)
        {
            center.y += 0.05f - (center.y - halfExtents.y);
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
        obj.layer = 0;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localRotation = localRot;
        obj.transform.localScale = localScale;

        AssignMaterial(obj, mat);

        Collider col = obj.GetComponent<Collider>();
        if (!keepCollider)
        {
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }
        }
        else if (col != null)
        {
            col.enabled = true;
            col.isTrigger = false;
        }

        return obj;
    }

    #endregion
}
