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

        // Quitar cualquier ThirdPersonCamera previo para reiniciar los valores por defecto del script
        ThirdPersonCamera[] existingTps = mainCam.GetComponents<ThirdPersonCamera>();
        foreach (ThirdPersonCamera oldCam in existingTps)
        {
            Undo.DestroyObjectImmediate(oldCam);
        }

        ThirdPersonCamera tpsCam = Undo.AddComponent<ThirdPersonCamera>(mainCam.gameObject);
        mainCam.nearClipPlane = 0.1f;

        EditorUtility.SetDirty(tpsCam);
        EditorUtility.SetDirty(mainCam);
        EditorUtility.SetDirty(mainCam.gameObject);
        EditorSceneManager.MarkSceneDirty(mainCam.gameObject.scene);

        Debug.Log("Main Camera reconfigurada con un componente ThirdPersonCamera limpio.");
    }
}
