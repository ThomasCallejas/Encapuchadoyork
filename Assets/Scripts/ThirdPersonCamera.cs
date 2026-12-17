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

    [Tooltip("Tiempo de suavizado cuando la cámara se acerca o aleja por una colisión.")]
    public float collisionSmoothTime = 0.08f;

    [Header("Colisión")]
    public float collisionRadius = 0.2f;
    public float minCollisionDistance = 0.5f;
    public LayerMask collisionMask = ~0;

    private float yaw;
    private float pitch = 10f;
    private float currentOffsetLength;
    private float offsetLengthVelocity;
    private bool ignoreNextMouseDelta;

    private void Awake()
    {
        // Evitar que otro script de seguimiento compita por mover la cámara
        CameraFollow legacyFollow = GetComponent<CameraFollow>();
        if (legacyFollow != null)
        {
            legacyFollow.enabled = false;
        }
    }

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

        Vector3 baseOffset = new Vector3(shoulderOffset, 0f, -distance);
        currentOffsetLength = baseOffset.magnitude;

        if (target != null)
        {
            yaw = target.eulerAngles.y;
            Vector3 initialPivot = target.position + Vector3.up * pivotHeight;
            Quaternion initialRot = Quaternion.Euler(pitch, yaw, 0f);
            transform.position = initialPivot + initialRot * baseOffset;
            transform.rotation = initialRot;
        }
        else
        {
            yaw = transform.eulerAngles.y;
        }

        LockCursor();
        CreateCrosshair();
    }

    private void LateUpdate()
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

        // Rotación únicamente por entrada de ratón (Mouse.current.delta ya es independiente del framerate)
        if (Cursor.lockState == CursorLockMode.Locked && Mouse.current != null)
        {
            if (ignoreNextMouseDelta)
            {
                ignoreNextMouseDelta = false;
            }
            else
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                yaw += delta.x * sensitivity;
                pitch -= delta.y * sensitivity;
                pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            }
        }

        if (target == null) return;

        // El pivote sigue al jugador sin retraso propio para evitar temblores
        Vector3 pivot = target.position + Vector3.up * pivotHeight;
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);

        Vector3 localOffset = new Vector3(shoulderOffset, 0f, -distance);
        float desiredOffsetLength = localOffset.magnitude;
        Vector3 offsetDirection = (desiredOffsetLength > 0.001f)
            ? (rotation * localOffset) / desiredOffsetLength
            : -transform.forward;

        // Colisión contra paredes ignorando triggers y los colliders del propio jugador
        float targetOffsetLength = desiredOffsetLength;

        if (desiredOffsetLength > 0.001f)
        {
            RaycastHit[] hits = Physics.SphereCastAll(
                pivot,
                collisionRadius,
                offsetDirection,
                desiredOffsetLength,
                collisionMask,
                QueryTriggerInteraction.Ignore
            );

            float closestDistance = desiredOffsetLength;
            bool hitWall = false;

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null) continue;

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
                targetOffsetLength = Mathf.Clamp(closestDistance, minCollisionDistance, desiredOffsetLength);
            }
        }

        // Suavizar únicamente el cambio de distancia por colisión
        currentOffsetLength = Mathf.SmoothDamp(
            currentOffsetLength,
            targetOffsetLength,
            ref offsetLengthVelocity,
            collisionSmoothTime
        );

        transform.position = pivot + offsetDirection * currentOffsetLength;
        transform.rotation = rotation;
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        ignoreNextMouseDelta = true;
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
