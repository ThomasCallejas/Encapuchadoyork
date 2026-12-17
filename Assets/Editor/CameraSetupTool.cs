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

        CameraFollow oldFollow = mainCam.GetComponent<CameraFollow>();
        if (oldFollow != null)
        {
            Undo.DestroyObjectImmediate(oldFollow);
        }

        if (mainCam.GetComponent<ThirdPersonCamera>() == null)
        {
            Undo.AddComponent<ThirdPersonCamera>(mainCam.gameObject);
        }

        EditorUtility.SetDirty(mainCam.gameObject);
        EditorSceneManager.MarkSceneDirty(mainCam.gameObject.scene);

        Debug.Log("Cámara configurada correctamente con ThirdPersonCamera.");
    }
}
