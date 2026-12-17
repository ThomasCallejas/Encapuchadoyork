using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Objetivo")]
    [Tooltip("Transform del jugador a seguir.")]
    public Transform target;

    [Header("Cámara y Sensibilidad")]
    [Tooltip("Sensibilidad de giro con el ratón.")]
    public float sensitivity = 0.2f;

    [Tooltip("Altura del pivote sobre la posición del jugador.")]
    public float pivotHeight = 1.6f;

    [Tooltip("Distancia de la cámara respecto al pivote.")]
    public float distance = 4f;

    [Tooltip("Desplazamiento lateral hacia la derecha (sobre el hombro).")]
    public float shoulderOffset = 0.8f;

    [Header("Límites y Suavizado")]
    public float minPitch = -30f;
    public float maxPitch = 60f;
    public float smoothTime = 0.05f;

    [Header("Colisión")]
    public float collisionRadius = 0.25f;
    public LayerMask collisionMask = ~0;

    private float yaw;
    private float pitch = 10f;
    private Vector3 currentVelocity = Vector3.zero;

    private void Start()
    {
        if (target == null)
        {
            PlayerController player = Object.FindFirstObjectByType<PlayerController>();
            if (player != null)
            {
                target = player.transform;
            }
        }

        if (target != null)
        {
            yaw = target.eulerAngles.y;
            Vector3 initialPivot = target.position + Vector3.up * pivotHeight;
            Quaternion initialRot = Quaternion.Euler(pitch, yaw, 0f);
            transform.position = initialPivot + initialRot * new Vector3(shoulderOffset, 0f, -distance);
            transform.rotation = initialRot;
        }
        else
        {
            yaw = transform.eulerAngles.y;
        }

        LockCursor();
        CreateCrosshair();
    }

    private void Update()
    {
        // Control de bloqueo de cursor con Escape y clic izquierdo
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            UnlockCursor();
        }
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            LockCursor();
        }

        // Girar cámara solo mientras el cursor esté bloqueado
        if (Cursor.lockState == CursorLockMode.Locked && Mouse.current != null)
        {
            Vector2 delta = Mouse.current.delta.ReadValue();
            yaw += delta.x * sensitivity;
            pitch -= delta.y * sensitivity;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }
    }

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 pivot = target.position + Vector3.up * pivotHeight;
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);

        Vector3 desiredLocalOffset = new Vector3(shoulderOffset, 0f, -distance);
        Vector3 desiredPosition = pivot + rotation * desiredLocalOffset;

        // Colisión con paredes usando SphereCast desde el pivote hacia la posición deseada
        Vector3 toCamera = desiredPosition - pivot;
        float desiredDistance = toCamera.magnitude;
        Vector3 finalTargetPosition = desiredPosition;

        if (desiredDistance > 0.001f)
        {
            Vector3 direction = toCamera / desiredDistance;
            RaycastHit[] hits = Physics.SphereCastAll(
                pivot,
                collisionRadius,
                direction,
                desiredDistance,
                collisionMask,
                QueryTriggerInteraction.Ignore
            );

            float closestDistance = desiredDistance;
            bool hitWall = false;

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null) continue;

                // Ignorar al propio jugador y sus hijos (ej. arma en la mano)
                if (hit.collider.transform == target || hit.collider.transform.IsChildOf(target))
                {
                    continue;
                }

                if (hit.distance < closestDistance)
                {
                    closestDistance = hit.distance;
                    hitWall = true;
                }
            }

            if (hitWall)
            {
                float safeDistance = Mathf.Max(0.2f, closestDistance);
                finalTargetPosition = pivot + direction * safeDistance;
            }
        }

        transform.position = Vector3.SmoothDamp(transform.position, finalTargetPosition, ref currentVelocity, smoothTime);
        transform.rotation = rotation;
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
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

        CreateCrosshairLine(canvasObj.transform, "CrosshairHorizontal", new Vector2(14f, 2f));
        CreateCrosshairLine(canvasObj.transform, "CrosshairVertical", new Vector2(2f, 14f));
    }

    private void CreateCrosshairLine(Transform parent, string elementName, Vector2 size)
    {
        GameObject lineObj = new GameObject(elementName);
        lineObj.transform.SetParent(parent, false);

        RectTransform rect = lineObj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;

        Image img = lineObj.AddComponent<Image>();
        img.color = Color.white;
        img.raycastTarget = false;
    }
}
