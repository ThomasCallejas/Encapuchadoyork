using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.AI.Navigation;

public static class MapBuilderTool
{
    private const string MaterialsFolder = "Assets/Materials";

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

        // 1. Materiales URP/Lit
        EnsureMaterials();

        // Idempotencia: eliminar contenedores previos si existen (tanto en Carcel como en raíz)
        RemoveExistingContainer(carcel.transform, "Props");
        RemoveExistingContainer(carcel.transform, "Luces");
        RemoveExistingContainer(carcel.transform, "SpawnPoints");

        GameObject propsRoot = CreateContainer("Props", carcel.transform);
        GameObject lucesRoot = CreateContainer("Luces", carcel.transform);
        GameObject spawnsRoot = CreateContainer("SpawnPoints", carcel.transform);

        // 2. Torres de vigilancia en las 4 esquinas
        BuildTowers(propsRoot.transform, lucesRoot.transform);

        // 3. Alambre de púas sobre los 4 muros
        BuildBarbedWire(propsRoot.transform);

        // 4. Bloque de celdas junto a la pared norte
        BuildCells(propsRoot.transform);

        // 5. Cobertura (4 bancas, 3 mesas, 3 contenedores, 6 barriles)
        BuildCoverProps(propsRoot.transform);

        // 6. Cancha en el lado sur
        BuildCourt(propsRoot.transform);

        // 7. Ambiente (luz direccional, niebla, luz ambiental)
        ConfigureAtmosphere();

        // 8. Spawn points (8 puntos a 1.5 m de los muros en zona libre)
        BuildSpawnPoints(spawnsRoot.transform);

        // 9. Reconstruir NavMeshSurface de Carcel
        NavMeshSurface navSurface = carcel.GetComponent<NavMeshSurface>();
        if (navSurface != null)
        {
            navSurface.collectObjects = CollectObjects.Children;
            navSurface.BuildNavMesh();
            EditorUtility.SetDirty(navSurface);
        }
        else
        {
            Debug.LogWarning("El objeto 'Carcel' no tiene un componente NavMeshSurface.");
        }

        EditorUtility.SetDirty(carcel);
        EditorSceneManager.MarkSceneDirty(carcel.scene);
        AssetDatabase.SaveAssets();

        Debug.Log("Mapa de cárcel construido y NavMesh actualizado correctamente.");
    }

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

    #region 1. Materiales

    private static void EnsureMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MaterialsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Materials");
        }

        matConcreto = GetOrCreateUrpMaterial("Mat_Concreto", new Color(0.42f, 0.43f, 0.45f), 0.0f, 0.15f);
        matMetalOscuro = GetOrCreateUrpMaterial("Mat_MetalOscuro", new Color(0.20f, 0.22f, 0.24f), 0.75f, 0.40f);
        matMadera = GetOrCreateUrpMaterial("Mat_Madera", new Color(0.42f, 0.29f, 0.19f), 0.0f, 0.20f);
        matOxido = GetOrCreateUrpMaterial("Mat_Oxido", new Color(0.46f, 0.23f, 0.15f), 0.35f, 0.25f);
        matLineaCancha = GetOrCreateUrpMaterial("Mat_LineaCancha", new Color(0.82f, 0.80f, 0.74f), 0.0f, 0.20f);
    }

    private static Material GetOrCreateUrpMaterial(string matName, Color baseColor, float metallic, float smoothness)
    {
        string path = Path.Combine(MaterialsFolder, matName + ".mat").Replace("\\", "/");
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            return existing;
        }

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            urpLit = Shader.Find("Standard");
        }

        Material mat = new Material(urpLit);
        mat.SetColor("_BaseColor", baseColor);
        mat.SetColor("_Color", baseColor);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);

        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    #endregion

    #region 2. Torres de Vigilancia

    private static void BuildTowers(Transform propsParent, Transform lucesParent)
    {
        GameObject torresGroup = CreateContainer("Torres", propsParent);

        Vector3[] cornerPositions =
        {
            new Vector3(-17.4f, 0f,  17.4f),
            new Vector3( 17.4f, 0f,  17.4f),
            new Vector3(-17.4f, 0f, -17.4f),
            new Vector3( 17.4f, 0f, -17.4f)
        };

        for (int i = 0; i < cornerPositions.Length; i++)
        {
            Vector3 pos = cornerPositions[i];
            GameObject tower = CreateContainer($"Torre_{i + 1}", torresGroup.transform);
            tower.transform.localPosition = pos;

            // 4 pilares principales
            Vector2[] pillarOffsets =
            {
                new Vector2(-1.2f,  1.2f),
                new Vector2( 1.2f,  1.2f),
                new Vector2(-1.2f, -1.2f),
                new Vector2( 1.2f, -1.2f)
            };

            foreach (Vector2 offset in pillarOffsets)
            {
                CreatePrimitive(
                    PrimitiveType.Cylinder,
                    "Pilar",
                    tower.transform,
                    new Vector3(offset.x, 2.5f, offset.y),
                    new Vector3(0.4f, 2.5f, 0.4f),
                    Quaternion.identity,
                    matMetalOscuro,
                    true
                );

                // Postes del techo
                CreatePrimitive(
                    PrimitiveType.Cylinder,
                    "PosteTecho",
                    tower.transform,
                    new Vector3(offset.x, 6.25f, offset.y),
                    new Vector3(0.18f, 1.1f, 0.18f),
                    Quaternion.identity,
                    matMetalOscuro,
                    false
                );
            }

            // Plataforma elevada
            CreatePrimitive(
                PrimitiveType.Cube,
                "Plataforma",
                tower.transform,
                new Vector3(0f, 5.0f, 0f),
                new Vector3(3.2f, 0.35f, 3.2f),
                Quaternion.identity,
                matConcreto,
                true
            );

            // Barandales de la plataforma
            CreatePrimitive(PrimitiveType.Cube, "Barandal_N", tower.transform, new Vector3(0f, 5.55f, 1.52f), new Vector3(3.2f, 0.75f, 0.15f), Quaternion.identity, matMetalOscuro, true);
            CreatePrimitive(PrimitiveType.Cube, "Barandal_S", tower.transform, new Vector3(0f, 5.55f, -1.52f), new Vector3(3.2f, 0.75f, 0.15f), Quaternion.identity, matMetalOscuro, true);
            CreatePrimitive(PrimitiveType.Cube, "Barandal_E", tower.transform, new Vector3(1.52f, 5.55f, 0f), new Vector3(0.15f, 0.75f, 2.9f), Quaternion.identity, matMetalOscuro, true);
            CreatePrimitive(PrimitiveType.Cube, "Barandal_O", tower.transform, new Vector3(-1.52f, 5.55f, 0f), new Vector3(0.15f, 0.75f, 2.9f), Quaternion.identity, matMetalOscuro, true);

            // Techo
            CreatePrimitive(
                PrimitiveType.Cube,
                "Techo",
                tower.transform,
                new Vector3(0f, 7.45f, 0f),
                new Vector3(3.6f, 0.25f, 3.6f),
                Quaternion.identity,
                matOxido,
                true
            );

            // Point Light cálido debajo del techo mirando hacia el patio
            GameObject lightObj = new GameObject($"Luz_Torre_{i + 1}");
            lightObj.transform.SetParent(lucesParent, false);
            Vector3 inwardOffset = new Vector3(pos.x > 0 ? -1.1f : 1.1f, 5.4f, pos.z > 0 ? -1.1f : 1.1f);
            lightObj.transform.localPosition = pos + inwardOffset;

            Light ptLight = lightObj.AddComponent<Light>();
            ptLight.type = LightType.Point;
            ptLight.color = new Color(1.0f, 0.78f, 0.46f);
            ptLight.range = 12f;
            ptLight.intensity = 8f;
            ptLight.shadows = LightShadows.None;
        }
    }

    #endregion

    #region 3. Alambre de Púas

    private static void BuildBarbedWire(Transform propsParent)
    {
        GameObject wireGroup = CreateContainer("AlambrePuas", propsParent);

        // Muros Norte y Sur (eje X, longitud 40)
        BuildWallWireRow(wireGroup.transform, "Alambre_Norte", new Vector3(0f, 6.0f, 20f), 40f, true);
        BuildWallWireRow(wireGroup.transform, "Alambre_Sur", new Vector3(0f, 6.0f, -20f), 40f, true);

        // Muros Este y Oeste (eje Z, longitud 40)
        BuildWallWireRow(wireGroup.transform, "Alambre_Este", new Vector3(20f, 6.0f, 0f), 40f, false);
        BuildWallWireRow(wireGroup.transform, "Alambre_Oeste", new Vector3(-20f, 6.0f, 0f), 40f, false);
    }

    private static void BuildWallWireRow(Transform parent, string name, Vector3 wallTopCenter, float length, bool alongX)
    {
        GameObject row = CreateContainer(name, parent);
        row.transform.localPosition = wallTopCenter;

        Quaternion rot = alongX ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(90f, 0f, 0f);
        float halfLen = length * 0.5f;

        // Dos líneas horizontales de alambre fino sin colliders
        float[] heights = { 0.25f, 0.55f };
        foreach (float h in heights)
        {
            CreatePrimitive(
                PrimitiveType.Cylinder,
                "Hilo",
                row.transform,
                new Vector3(0f, h, 0f),
                new Vector3(0.06f, halfLen, 0.06f),
                rot,
                matMetalOscuro,
                false
            );
        }

        // Pequeños soportes verticales cada 4 m
        for (float offset = -halfLen + 2f; offset <= halfLen - 2f; offset += 4f)
        {
            Vector3 postPos = alongX ? new Vector3(offset, 0.35f, 0f) : new Vector3(0f, 0.35f, offset);
            CreatePrimitive(
                PrimitiveType.Cylinder,
                "Soporte",
                row.transform,
                postPos,
                new Vector3(0.07f, 0.35f, 0.07f),
                Quaternion.identity,
                matMetalOscuro,
                false
            );
        }
    }

    #endregion

    #region 4. Celdas (Pared Norte)

    private static void BuildCells(Transform propsParent)
    {
        GameObject cells = CreateContainer("Celdas_Norte", propsParent);
        // Ubicadas junto al muro norte (Z = 19.5), entre X = -10 y X = +10
        cells.transform.localPosition = new Vector3(0f, 0f, 17.1f);

        // Techo del bloque de celdas
        CreatePrimitive(
            PrimitiveType.Cube,
            "TechoCeldas",
            cells.transform,
            new Vector3(0f, 3.3f, 0f),
            new Vector3(20.4f, 0.25f, 4.4f),
            Quaternion.identity,
            matConcreto,
            true
        );

        // Muros laterales y divisiones internas (dividen en 3 celdas: Izquierda, Centro, Derecha)
        CreatePrimitive(PrimitiveType.Cube, "MuroIzq", cells.transform, new Vector3(-10f, 1.6f, 0f), new Vector3(0.35f, 3.2f, 4.2f), Quaternion.identity, matConcreto, true);
        CreatePrimitive(PrimitiveType.Cube, "MuroDer", cells.transform, new Vector3(10f, 1.6f, 0f), new Vector3(0.35f, 3.2f, 4.2f), Quaternion.identity, matConcreto, true);
        CreatePrimitive(PrimitiveType.Cube, "Divisor_Izq", cells.transform, new Vector3(-3.5f, 1.6f, 0f), new Vector3(0.3f, 3.2f, 4.2f), Quaternion.identity, matConcreto, true);
        CreatePrimitive(PrimitiveType.Cube, "Divisor_Der", cells.transform, new Vector3(3.5f, 1.6f, 0f), new Vector3(0.3f, 3.2f, 4.2f), Quaternion.identity, matConcreto, true);

        // Frente de barrotes en Z local = -2.0 (Z mundo = 15.1).
        // Dejamos una abertura amplia en la celda central de X = -1.3 a +1.3 (2.6 m) para poder entrar.
        BuildBarSection(cells.transform, "Reja_Izq", -9.8f, -1.3f, -2.0f);
        BuildBarSection(cells.transform, "Reja_Der", 1.3f, 9.8f, -2.0f);

        // Marco superior sobre la entrada central
        CreatePrimitive(
            PrimitiveType.Cube,
            "DintelEntrada",
            cells.transform,
            new Vector3(0f, 2.95f, -2.0f),
            new Vector3(2.8f, 0.45f, 0.25f),
            Quaternion.identity,
            matMetalOscuro,
            false
        );
    }

    private static void BuildBarSection(Transform parent, string name, float startX, float endX, float localZ)
    {
        GameObject section = CreateContainer(name, parent);
        float width = endX - startX;
        float centerX = (startX + endX) * 0.5f;

        // Collider simple que bloquea el paso por la sección con barrotes
        GameObject blocker = new GameObject("ColliderReja");
        blocker.transform.SetParent(section.transform, false);
        blocker.transform.localPosition = new Vector3(centerX, 1.6f, localZ);
        BoxCollider col = blocker.AddComponent<BoxCollider>();
        col.size = new Vector3(width, 3.2f, 0.25f);

        // Travesaño superior e inferior
        CreatePrimitive(PrimitiveType.Cube, "TravesanoSup", section.transform, new Vector3(centerX, 3.05f, localZ), new Vector3(width, 0.14f, 0.16f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "TravesanoInf", section.transform, new Vector3(centerX, 0.1f, localZ), new Vector3(width, 0.14f, 0.16f), Quaternion.identity, matMetalOscuro, false);

        // Barrotes verticales finos (sin colliders individuales)
        float spacing = 0.45f;
        for (float x = startX + 0.22f; x <= endX - 0.22f; x += spacing)
        {
            CreatePrimitive(
                PrimitiveType.Cylinder,
                "Barrote",
                section.transform,
                new Vector3(x, 1.6f, localZ),
                new Vector3(0.08f, 1.55f, 0.08f),
                Quaternion.identity,
                matMetalOscuro,
                false
            );
        }
    }

    #endregion

    #region 5. Cobertura

    private static void BuildCoverProps(Transform propsParent)
    {
        GameObject coverGroup = CreateContainer("Cobertura", propsParent);

        // 3 Contenedores (fuera de radio 4m del centro, con pasillos >= 2.5m)
        BuildContainerProp(coverGroup.transform, "Contenedor_1", new Vector3(-10.5f, 0f, 6.5f), 15f, matOxido);
        BuildContainerProp(coverGroup.transform, "Contenedor_2", new Vector3(10.5f, 0f, 6.0f), -20f, matMetalOscuro);
        BuildContainerProp(coverGroup.transform, "Contenedor_3", new Vector3(-11.5f, 0f, -5.5f), 80f, matOxido);

        // 3 Mesas
        BuildTableProp(coverGroup.transform, "Mesa_1", new Vector3(-6.0f, 0f, 8.5f), 8f);
        BuildTableProp(coverGroup.transform, "Mesa_2", new Vector3(5.8f, 0f, 9.0f), -12f);
        BuildTableProp(coverGroup.transform, "Mesa_3", new Vector3(11.0f, 0f, -5.5f), 75f);

        // 4 Bancas
        BuildBenchProp(coverGroup.transform, "Banca_1", new Vector3(-6.5f, 0f, 0.5f), 90f);
        BuildBenchProp(coverGroup.transform, "Banca_2", new Vector3(6.5f, 0f, -0.5f), -90f);
        BuildBenchProp(coverGroup.transform, "Banca_3", new Vector3(0.0f, 0f, 7.5f), 0f);
        BuildBenchProp(coverGroup.transform, "Banca_4", new Vector3(10.5f, 0f, -11.5f), 90f);

        // 6 Barriles
        Vector3[] barrelPositions =
        {
            new Vector3(-13.5f, 0f,  1.0f),
            new Vector3(-12.2f, 0f, -11.5f),
            new Vector3( 14.0f, 0f,  1.0f),
            new Vector3( -9.5f, 0f, -15.5f),
            new Vector3(  4.2f, 0f,  4.2f),
            new Vector3( -4.8f, 0f, -3.5f)
        };

        for (int i = 0; i < barrelPositions.Length; i++)
        {
            Material barrelMat = (i % 2 == 0) ? matOxido : matMetalOscuro;
            BuildBarrelProp(coverGroup.transform, $"Barril_{i + 1}", barrelPositions[i], barrelMat);
        }
    }

    private static void BuildContainerProp(Transform parent, string name, Vector3 pos, float yRot, Material mat)
    {
        GameObject obj = CreateContainer(name, parent);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);

        CreatePrimitive(PrimitiveType.Cube, "Cuerpo", obj.transform, new Vector3(0f, 1.0f, 0f), new Vector3(3.2f, 2.0f, 1.8f), Quaternion.identity, mat, true);
        CreatePrimitive(PrimitiveType.Cube, "Marco", obj.transform, new Vector3(0f, 2.04f, 0f), new Vector3(3.3f, 0.1f, 1.9f), Quaternion.identity, matMetalOscuro, false);
    }

    private static void BuildTableProp(Transform parent, string name, Vector3 pos, float yRot)
    {
        GameObject obj = CreateContainer(name, parent);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);

        // Collider único que cubre el volumen de la mesa
        BoxCollider col = obj.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.45f, 0f);
        col.size = new Vector3(2.4f, 0.9f, 1.1f);

        CreatePrimitive(PrimitiveType.Cube, "Tablero", obj.transform, new Vector3(0f, 0.85f, 0f), new Vector3(2.4f, 0.1f, 1.1f), Quaternion.identity, matMadera, false);
        CreatePrimitive(PrimitiveType.Cube, "Pata_1", obj.transform, new Vector3(-1.0f, 0.4f, 0.4f), new Vector3(0.1f, 0.8f, 0.1f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "Pata_2", obj.transform, new Vector3(1.0f, 0.4f, 0.4f), new Vector3(0.1f, 0.8f, 0.1f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "Pata_3", obj.transform, new Vector3(-1.0f, 0.4f, -0.4f), new Vector3(0.1f, 0.8f, 0.1f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "Pata_4", obj.transform, new Vector3(1.0f, 0.4f, -0.4f), new Vector3(0.1f, 0.8f, 0.1f), Quaternion.identity, matMetalOscuro, false);
    }

    private static void BuildBenchProp(Transform parent, string name, Vector3 pos, float yRot)
    {
        GameObject obj = CreateContainer(name, parent);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);

        BoxCollider col = obj.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.35f, 0f);
        col.size = new Vector3(2.4f, 0.7f, 0.65f);

        CreatePrimitive(PrimitiveType.Cube, "Asiento", obj.transform, new Vector3(0f, 0.48f, 0f), new Vector3(2.4f, 0.08f, 0.6f), Quaternion.identity, matMadera, false);
        CreatePrimitive(PrimitiveType.Cube, "Soporte_Izq", obj.transform, new Vector3(-0.95f, 0.24f, 0f), new Vector3(0.12f, 0.48f, 0.5f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "Soporte_Der", obj.transform, new Vector3(0.95f, 0.24f, 0f), new Vector3(0.12f, 0.48f, 0.5f), Quaternion.identity, matMetalOscuro, false);
    }

    private static void BuildBarrelProp(Transform parent, string name, Vector3 pos, Material mat)
    {
        GameObject obj = CreateContainer(name, parent);
        obj.transform.localPosition = pos;

        CreatePrimitive(
            PrimitiveType.Cylinder,
            "BarrilMesh",
            obj.transform,
            new Vector3(0f, 0.58f, 0f),
            new Vector3(0.85f, 0.58f, 0.85f),
            Quaternion.identity,
            mat,
            true
        );
    }

    #endregion

    #region 6. Cancha (Lado Sur)

    private static void BuildCourt(Transform propsParent)
    {
        GameObject court = CreateContainer("Cancha", propsParent);
        court.transform.localPosition = new Vector3(0f, 0f, -10.5f);

        float width = 12f;
        float depth = 8f;
        float lineThickness = 0.14f;
        float lineY = 0.01f;

        // Perímetro de la cancha (sin colliders)
        CreatePrimitive(PrimitiveType.Cube, "Linea_Norte", court.transform, new Vector3(0f, lineY, depth * 0.5f), new Vector3(width, 0.02f, lineThickness), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Linea_Sur", court.transform, new Vector3(0f, lineY, -depth * 0.5f), new Vector3(width, 0.02f, lineThickness), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Linea_Oeste", court.transform, new Vector3(-width * 0.5f, lineY, 0f), new Vector3(lineThickness, 0.02f, depth), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Linea_Este", court.transform, new Vector3(width * 0.5f, lineY, 0f), new Vector3(lineThickness, 0.02f, depth), Quaternion.identity, matLineaCancha, false);

        // Línea central
        CreatePrimitive(PrimitiveType.Cube, "Linea_Central", court.transform, new Vector3(0f, lineY, 0f), new Vector3(lineThickness, 0.02f, depth), Quaternion.identity, matLineaCancha, false);

        // Recuadro central y áreas de tiro
        CreatePrimitive(PrimitiveType.Cube, "Centro_N", court.transform, new Vector3(0f, lineY, 1.2f), new Vector3(2.4f, 0.02f, lineThickness), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Centro_S", court.transform, new Vector3(0f, lineY, -1.2f), new Vector3(2.4f, 0.02f, lineThickness), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Centro_O", court.transform, new Vector3(-1.2f, lineY, 0f), new Vector3(lineThickness, 0.02f, 2.4f), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Centro_E", court.transform, new Vector3(1.2f, lineY, 0f), new Vector3(lineThickness, 0.02f, 2.4f), Quaternion.identity, matLineaCancha, false);

        // Áreas de los aros
        BuildKeyLines(court.transform, -width * 0.5f, 1f, lineY, lineThickness);
        BuildKeyLines(court.transform, width * 0.5f, -1f, lineY, lineThickness);

        // Dos aros en los extremos Este y Oeste
        BuildBasketballHoop(court.transform, "Aro_Oeste", new Vector3(-6.45f, 0f, 0f), 1f);
        BuildBasketballHoop(court.transform, "Aro_Este", new Vector3(6.45f, 0f, 0f), -1f);
    }

    private static void BuildKeyLines(Transform parent, float edgeX, float dirToCenter, float y, float thickness)
    {
        float keyDepth = 2.4f;
        float keyWidth = 3.2f;
        float midX = edgeX + dirToCenter * (keyDepth * 0.5f);

        CreatePrimitive(PrimitiveType.Cube, "Area_Frente", parent, new Vector3(edgeX + dirToCenter * keyDepth, y, 0f), new Vector3(thickness, 0.02f, keyWidth), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Area_N", parent, new Vector3(midX, y, keyWidth * 0.5f), new Vector3(keyDepth, 0.02f, thickness), Quaternion.identity, matLineaCancha, false);
        CreatePrimitive(PrimitiveType.Cube, "Area_S", parent, new Vector3(midX, y, -keyWidth * 0.5f), new Vector3(keyDepth, 0.02f, thickness), Quaternion.identity, matLineaCancha, false);
    }

    private static void BuildBasketballHoop(Transform parent, string name, Vector3 pos, float inwardSign)
    {
        GameObject hoop = CreateContainer(name, parent);
        hoop.transform.localPosition = pos;

        // Poste vertical (con collider)
        CreatePrimitive(PrimitiveType.Cylinder, "Poste", hoop.transform, new Vector3(0f, 1.7f, 0f), new Vector3(0.22f, 1.7f, 0.22f), Quaternion.identity, matMetalOscuro, true);

        // Brazo y tablero
        CreatePrimitive(PrimitiveType.Cube, "Brazo", hoop.transform, new Vector3(inwardSign * 0.35f, 3.2f, 0f), new Vector3(0.7f, 0.12f, 0.12f), Quaternion.identity, matMetalOscuro, false);
        CreatePrimitive(PrimitiveType.Cube, "Tablero", hoop.transform, new Vector3(inwardSign * 0.7f, 3.35f, 0f), new Vector3(0.08f, 1.0f, 1.5f), Quaternion.identity, matLineaCancha, false);

        // Aro (cuatro barras finas)
        float ringCenterX = inwardSign * 1.0f;
        float ringY = 2.98f;
        CreatePrimitive(PrimitiveType.Cube, "Aro_1", hoop.transform, new Vector3(ringCenterX + inwardSign * 0.25f, ringY, 0f), new Vector3(0.05f, 0.05f, 0.5f), Quaternion.identity, matOxido, false);
        CreatePrimitive(PrimitiveType.Cube, "Aro_2", hoop.transform, new Vector3(ringCenterX - inwardSign * 0.25f, ringY, 0f), new Vector3(0.05f, 0.05f, 0.5f), Quaternion.identity, matOxido, false);
        CreatePrimitive(PrimitiveType.Cube, "Aro_3", hoop.transform, new Vector3(ringCenterX, ringY, 0.25f), new Vector3(0.5f, 0.05f, 0.05f), Quaternion.identity, matOxido, false);
        CreatePrimitive(PrimitiveType.Cube, "Aro_4", hoop.transform, new Vector3(ringCenterX, ringY, -0.25f), new Vector3(0.5f, 0.05f, 0.05f), Quaternion.identity, matOxido, false);
    }

    #endregion

    #region 7. Ambiente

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
        RenderSettings.fogDensity = 0.014f;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.22f, 0.23f, 0.26f);
        RenderSettings.ambientIntensity = 0.7f;
    }

    #endregion

    #region 8. Spawn Points

    private static void BuildSpawnPoints(Transform spawnsParent)
    {
        // Muros interiores en +-19.5; 1.5 m hacia adentro = +-18.0, sobre zonas libres
        Vector3[] spawnPositions =
        {
            new Vector3(-13.0f, 0f,  18.0f), // Norte Oeste (fuera de celdas)
            new Vector3( 13.0f, 0f,  18.0f), // Norte Este (fuera de celdas)
            new Vector3( 18.0f, 0f,   7.0f), // Este Norte
            new Vector3( 18.0f, 0f,  -7.0f), // Este Sur
            new Vector3(  7.0f, 0f, -18.0f), // Sur Este
            new Vector3( -7.0f, 0f, -18.0f), // Sur Oeste
            new Vector3(-18.0f, 0f,  -7.0f), // Oeste Sur
            new Vector3(-18.0f, 0f,   7.0f)  // Oeste Norte
        };

        for (int i = 0; i < spawnPositions.Length; i++)
        {
            GameObject sp = new GameObject($"Spawn_{i + 1}");
            sp.transform.SetParent(spawnsParent, false);
            sp.transform.localPosition = spawnPositions[i];
        }
    }

    #endregion

    #region Utilidades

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

        Renderer rend = obj.GetComponent<Renderer>();
        if (rend != null && mat != null)
        {
            rend.sharedMaterial = mat;
        }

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
