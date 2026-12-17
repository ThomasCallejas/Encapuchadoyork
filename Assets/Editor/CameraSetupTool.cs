using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class CameraSetupTool
{
    [MenuItem("Game/Configurar camara")]
    public static void ConfigureCamera()
    {
        Camera mainCam = Camera.main;
        if (mainCam == null)
        {
            GameObject camObj = GameObject.Find("Main Camera");
            if (camObj != null)
            {
                mainCam = camObj.GetComponent<Camera>();
            }
        }

        if (mainCam == null)
        {
            Debug.LogError("No se encontró la Main Camera en la escena actual.");
            return;
        }

        // Eliminar cualquier CameraFollow residual que pueda competir moviendo la cámara
        CameraFollow[] legacyFollows = mainCam.GetComponents<CameraFollow>();
        foreach (CameraFollow oldFollow in legacyFollows)
        {
            Undo.DestroyObjectImmediate(oldFollow);
        }

        // Eliminar copias duplicadas de ThirdPersonCamera si existieran
        ThirdPersonCamera[] existingTps = mainCam.GetComponents<ThirdPersonCamera>();
        for (int i = 1; i < existingTps.Length; i++)
        {
            Undo.DestroyObjectImmediate(existingTps[i]);
        }

        ThirdPersonCamera tpsCam = mainCam.GetComponent<ThirdPersonCamera>();
        if (tpsCam == null)
        {
            tpsCam = Undo.AddComponent<ThirdPersonCamera>(mainCam.gameObject);
        }

        // Asegurar máscara de colisión completa (excepto Ignore Raycast) y near clip corto
        tpsCam.collisionMask = ~(1 << 2);
        mainCam.nearClipPlane = 0.05f;

        EditorUtility.SetDirty(tpsCam);
        EditorUtility.SetDirty(mainCam);
        EditorUtility.SetDirty(mainCam.gameObject);
        EditorSceneManager.MarkSceneDirty(mainCam.gameObject.scene);

        Debug.Log("Main Camera configurada con ThirdPersonCamera y sin scripts competidores.");
    }
}
