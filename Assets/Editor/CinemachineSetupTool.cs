using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CinemachineSetupTool
{
    [MenuItem("Game/Configurar Cinemachine")]
    public static void ConfigureCinemachine()
    {
        // 1. Configurar Main Camera: quitar ThirdPersonCamera y asegurar CinemachineBrain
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
            Debug.LogError("No se encontró la Main Camera en la escena.");
            return;
        }

        ThirdPersonCamera[] oldTps = mainCam.GetComponents<ThirdPersonCamera>();
        foreach (ThirdPersonCamera tps in oldTps)
        {
            Undo.DestroyObjectImmediate(tps);
        }

        CinemachineBrain brain = mainCam.GetComponent<CinemachineBrain>();
        if (brain == null)
        {
            brain = Undo.AddComponent<CinemachineBrain>(mainCam.gameObject);
        }
        EditorUtility.SetDirty(brain);
        EditorUtility.SetDirty(mainCam.gameObject);

        // 2. Etiquetar al jugador como "Player"
        PlayerController player = Object.FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            Undo.RecordObject(player.gameObject, "Asignar tag Player");
            player.gameObject.tag = "Player";
            EditorUtility.SetDirty(player.gameObject);
        }
        else
        {
            Debug.LogWarning("No se encontró ningún objeto con PlayerController en la escena.");
        }

        // 3. Crear o reutilizar "CameraTarget" en la raíz con CameraTargetLook
        GameObject cameraTarget = GameObject.Find("CameraTarget");
        if (cameraTarget == null)
        {
            cameraTarget = new GameObject("CameraTarget");
            Undo.RegisterCreatedObjectUndo(cameraTarget, "Crear CameraTarget");
        }
        else if (cameraTarget.transform.parent != null)
        {
            Undo.SetTransformParent(cameraTarget.transform, null, "Mover CameraTarget a raíz");
        }

        if (player != null)
        {
            cameraTarget.transform.position = player.transform.position + Vector3.up * 1.6f;
        }

        CameraTargetLook targetLook = cameraTarget.GetComponent<CameraTargetLook>();
        if (targetLook == null)
        {
            targetLook = Undo.AddComponent<CameraTargetLook>(cameraTarget);
        }
        targetLook.playerTransform = (player != null) ? player.transform : null;
        EditorUtility.SetDirty(targetLook);
        EditorUtility.SetDirty(cameraTarget);

        // 4. Crear o reutilizar "CM_ThirdPerson" con CinemachineCamera, CinemachineThirdPersonFollow y CameraFovKick
        GameObject cmObj = GameObject.Find("CM_ThirdPerson");
        if (cmObj == null)
        {
            cmObj = new GameObject("CM_ThirdPerson");
            Undo.RegisterCreatedObjectUndo(cmObj, "Crear CM_ThirdPerson");
        }
        else if (cmObj.transform.parent != null)
        {
            Undo.SetTransformParent(cmObj.transform, null, "Mover CM_ThirdPerson a raíz");
        }

        CinemachineCamera cmCam = cmObj.GetComponent<CinemachineCamera>();
        if (cmCam == null)
        {
            cmCam = Undo.AddComponent<CinemachineCamera>(cmObj);
        }

        cmCam.Target.TrackingTarget = cameraTarget.transform;
        cmCam.Target.CustomLookAtTarget = false;
        cmCam.Lens.FieldOfView = 70f;
        cmCam.Lens.NearClipPlane = 0.1f;

        CinemachineThirdPersonFollow follow = cmObj.GetComponent<CinemachineThirdPersonFollow>();
        if (follow == null)
        {
            follow = Undo.AddComponent<CinemachineThirdPersonFollow>(cmObj);
        }

        follow.Damping = Vector3.zero;
        follow.ShoulderOffset = new Vector3(0.7f, 0f, 0f);
        follow.VerticalArmLength = 0f;
        follow.CameraSide = 1.0f;
        follow.CameraDistance = 4.5f;

        follow.AvoidObstacles.Enabled = true;
        follow.AvoidObstacles.CollisionFilter = ~0;
        follow.AvoidObstacles.IgnoreTag = "Player";
        follow.AvoidObstacles.CameraRadius = 0.3f;
        follow.AvoidObstacles.DampingIntoCollision = 0.02f;
        follow.AvoidObstacles.DampingFromCollision = 0.4f;

        CameraFovKick fovKick = cmObj.GetComponent<CameraFovKick>();
        if (fovKick == null)
        {
            fovKick = Undo.AddComponent<CameraFovKick>(cmObj);
        }
        fovKick.baseFov = 70f;
        fovKick.runFovBoost = 8f;

        EditorUtility.SetDirty(cmCam);
        EditorUtility.SetDirty(follow);
        EditorUtility.SetDirty(fovKick);
        EditorUtility.SetDirty(cmObj);

        EditorSceneManager.MarkSceneDirty(mainCam.gameObject.scene);

        Debug.Log("Cinemachine configurado correctamente: Main Camera (CinemachineBrain), CameraTarget y CM_ThirdPerson.");
    }
}
