using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(Camera))]
public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Objetivo")]
    public Transform target;

    [Header("Cámara Estilo Fortnite")]
    [Range(40f, 110f)] public float baseFov = 70f;
    [Range(0f, 20f)] public float runFovBoost = 8f;
    [Range(0.05f, 0.5f)] public float fovSmoothTime = 0.15f;
    [Range(1.5f, 10f)] public float distance = 4.5f;
    [Range(-2f, 2f)] public float shoulderOffset = 0.7f;
    [Range(0.5f, 3f)] public float pivotHeight = 1.7f;

    [Header("Rotación y Sensibilidad")]
    [Range(0.05f, 2f)] public float sensitivity = 0.2f;
    [Range(-30f, 0f)] public float minPitch = -15f;
    [Range(15f, 70f)] public float maxPitch = 50f;
    [Range(0f, 0.25f)] public float rotationSmoothTime = 0f;

    [Header("Colisión y Suelo")]
    [Range(0.1f, 0.6f)] public float collisionRadius = 0.3f;
    [Range(0.05f, 0.6f)] public float collisionRecoverySmoothTime = 0.2f;
    [Range(0.1f, 1.5f)] public float minHeightAboveGround = 0.3f;
    public bool debugCollision = false;

    private Camera cam;
    private PlayerController playerController;
    private readonly List<Collider> playerColliders = new List<Collider>();
    private readonly List<Renderer> playerRenderers = new List<Renderer>();
    private int cachedHierarchyCount = -1;
    private bool renderersVisible = true;

    private float targetYaw, targetPitch = 10f, currentYaw, currentPitch = 10f;
    private float yawVel, pitchVel, currentDistance, distVel, fovVel;
    private bool ignoreNextDelta;
    private Vector3 gizmoPivot, gizmoDesiredPos, gizmoFinalPos;

    private void Start()
    {
        cam = GetComponent<Camera>();
        cam.nearClipPlane = 0.1f;
        cam.fieldOfView = baseFov;

        if (target == null)
        {
            playerController = Object.FindAnyObjectByType<PlayerController>();
            if (playerController != null) target = playerController.transform;
        }
        else
        {
            playerController = target.GetComponent<PlayerController>();
        }

        RefreshPlayerCache();
        currentDistance = new Vector3(shoulderOffset, 0f, -distance).magnitude;
        targetYaw = target != null ? target.eulerAngles.y : transform.eulerAngles.y;
        currentYaw = targetYaw;

        LockCursor();
        CreateCrosshair();
    }

    private void OnDisable() => SetPlayerRenderersVisible(true);

    private void LateUpdate()
    {
        HandleCursorAndInput();
        UpdateFov();
        if (target == null) return;

        if (target.GetComponentsInChildren<Transform>(true).Length != cachedHierarchyCount)
        {
            RefreshPlayerCache();
        }

        Quaternion rot = Quaternion.Euler(currentPitch, currentYaw, 0f);
        Vector3 pivot = target.position + Vector3.up * pivotHeight;
        Vector3 desiredPos = pivot + rot * new Vector3(shoulderOffset, 0f, -distance);
        Vector3 finalPos = ResolveCollisionAndFloor(pivot, desiredPos, out bool hitWall, out Vector3 hitPoint);

        gizmoPivot = pivot;
        gizmoDesiredPos = desiredPos;
        gizmoFinalPos = finalPos;

        if (debugCollision)
        {
            Debug.DrawLine(pivot, finalPos, hitWall ? Color.red : Color.green);
            if (hitWall) Debug.DrawLine(finalPos, hitPoint, Color.yellow);
        }

        transform.position = finalPos;
        transform.rotation = rot;
    }

    private Vector3 ResolveCollisionAndFloor(Vector3 pivot, Vector3 desiredPos, out bool hasHit, out Vector3 hitPoint)
    {
        Vector3 toDesired = desiredPos - pivot;
        float desiredDist = toDesired.magnitude;
        Vector3 dir = desiredDist > 0.001f ? toDesired / desiredDist : -transform.forward;

        hasHit = false;
        hitPoint = desiredPos;
        float closestDist = desiredDist;

        foreach (RaycastHit hit in Physics.SphereCastAll(pivot, collisionRadius, dir, desiredDist, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider == null || playerColliders.Contains(hit.collider)) continue;
            if (hit.distance < closestDist)
            {
                closestDist = hit.distance;
                hitPoint = hit.point;
                hasHit = true;
            }
        }

        float targetDist = hasHit ? Mathf.Max(closestDist - 0.05f, 0.1f) : desiredDist;
        if (targetDist < currentDistance)
        {
            currentDistance = targetDist;
            distVel = 0f;
        }
        else
        {
            currentDistance = Mathf.SmoothDamp(currentDistance, targetDist, ref distVel, collisionRecoverySmoothTime);
        }

        SetPlayerRenderersVisible(currentDistance >= 0.8f);
        Vector3 finalPos = pivot + dir * currentDistance;

        // Suelo: fuerza la cámara al menos minHeightAboveGround (0.3 m) por encima del suelo
        float rayStartY = Mathf.Max(finalPos.y + 0.5f, pivot.y);
        float maxGroundY = float.NegativeInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(finalPos.x, rayStartY, finalPos.z), Vector3.down, (rayStartY - finalPos.y) + 10f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider == null || playerColliders.Contains(hit.collider)) continue;
            if (hit.point.y <= target.position.y + 1f && hit.point.y > maxGroundY) maxGroundY = hit.point.y;
        }

        if (maxGroundY > float.NegativeInfinity && finalPos.y < maxGroundY + minHeightAboveGround)
        {
            finalPos.y = maxGroundY + minHeightAboveGround;
        }
        return finalPos;
    }

    private void HandleCursorAndInput()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            LockCursor();
        }

        if (Cursor.lockState == CursorLockMode.Locked && Mouse.current != null)
        {
            if (ignoreNextDelta) ignoreNextDelta = false;
            else
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                targetYaw += delta.x * sensitivity;
                targetPitch = Mathf.Clamp(targetPitch - delta.y * sensitivity, minPitch, maxPitch);
            }
        }

        if (rotationSmoothTime <= 0.0001f) { currentYaw = targetYaw; currentPitch = targetPitch; }
        else
        {
            currentYaw = Mathf.SmoothDampAngle(currentYaw, targetYaw, ref yawVel, rotationSmoothTime);
            currentPitch = Mathf.SmoothDamp(currentPitch, targetPitch, ref pitchVel, rotationSmoothTime);
        }
    }

    private void UpdateFov()
    {
        if (cam == null) return;
        if (playerController == null && target != null) playerController = target.GetComponent<PlayerController>();
        float desiredFov = (playerController != null && playerController.IsRunning) ? baseFov + runFovBoost : baseFov;
        cam.fieldOfView = Mathf.SmoothDamp(cam.fieldOfView, desiredFov, ref fovVel, fovSmoothTime);
    }

    private void RefreshPlayerCache()
    {
        SetPlayerRenderersVisible(true);
        playerColliders.Clear();
        playerRenderers.Clear();
        if (target == null) return;

        playerColliders.AddRange(target.GetComponentsInChildren<Collider>(true));
        playerRenderers.AddRange(target.GetComponentsInChildren<Renderer>(true));
        cachedHierarchyCount = target.GetComponentsInChildren<Transform>(true).Length;
    }

    private void SetPlayerRenderersVisible(bool visible)
    {
        if (renderersVisible == visible) return;
        renderersVisible = visible;
        for (int i = 0; i < playerRenderers.Count; i++)
        {
            if (playerRenderers[i] != null) playerRenderers[i].enabled = visible;
        }
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        ignoreNextDelta = true;
    }

    private void CreateCrosshair()
    {
        GameObject canvasObj = new GameObject("CrosshairCanvas");
        canvasObj.transform.SetParent(transform, false);
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        CreateCrosshairBar(canvasObj.transform, "CrosshairH", new Vector2(14f, 2f));
        CreateCrosshairBar(canvasObj.transform, "CrosshairV", new Vector2(2f, 14f));
    }

    private void CreateCrosshairBar(Transform parent, string name, Vector2 size)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        Image img = obj.AddComponent<Image>();
        img.color = Color.white;
        img.raycastTarget = false;
    }

    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying || target == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(gizmoPivot, 0.12f);
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(gizmoPivot, gizmoDesiredPos);
        Gizmos.DrawWireSphere(gizmoDesiredPos, collisionRadius);
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(gizmoFinalPos, collisionRadius);
    }
}
