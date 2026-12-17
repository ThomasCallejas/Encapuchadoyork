using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(Camera))]
public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Objetivo")]
    [Tooltip("Transform del jugador a seguir.")]
    public Transform target;

    [Header("Cámara Estilo Fortnite")]
    [Range(40f, 110f)]
    [Tooltip("Campo de visión base en reposo.")]
    public float baseFov = 70f;

    [Range(0f, 20f)]
    [Tooltip("Aumento de FOV al correr.")]
    public float runFovBoost = 8f;

    [Range(1f, 20f)]
    [Tooltip("Velocidad de transición del FOV al empezar o dejar de correr.")]
    public float fovTransitionSpeed = 8f;

    [Range(1.5f, 10f)]
    [Tooltip("Distancia de la cámara respecto al pivote.")]
    public float distance = 4.5f;

    [Range(-2f, 2f)]
    [Tooltip("Desplazamiento lateral sobre el hombro derecho.")]
    public float shoulderOffset = 0.7f;

    [Range(0.5f, 3f)]
    [Tooltip("Altura del pivote sobre la posición del jugador.")]
    public float pivotHeight = 1.7f;

    [Header("Rotación y Sensibilidad")]
    [Range(0.05f, 2f)]
    [Tooltip("Sensibilidad de giro con el ratón.")]
    public float sensitivity = 0.2f;

    [Range(-60f, 0f)]
    [Tooltip("Ángulo mínimo vertical (mirar hacia arriba).")]
    public float minPitch = -25f;

    [Range(10f, 85f)]
    [Tooltip("Ángulo máximo vertical (mirar hacia abajo).")]
    public float maxPitch = 55f;

    [Range(0f, 0.3f)]
    [Tooltip("Suavizado de rotación de la cámara (0 = sin suavizado).")]
    public float rotationSmoothTime = 0f;

    [Header("Colisión de Cámara")]
    [Range(0.1f, 0.8f)]
    [Tooltip("Radio del SphereCast para detectar muros.")]
    public float collisionRadius = 0.3f;

    [Range(0.2f, 2f)]
    [Tooltip("Distancia mínima permitida cuando hay un obstáculo cerca.")]
    public float minCollisionDistance = 0.5f;

    [Range(0.01f, 0.2f)]
    [Tooltip("Velocidad de acercamiento cuando un obstáculo bloquea la vista (menor = más rápido).")]
    public float collisionApproachSmoothTime = 0.03f;

    [Range(0.05f, 0.6f)]
    [Tooltip("Velocidad de alejamiento al despejarse el obstáculo (mayor = más lento).")]
    public float collisionRecoverySmoothTime = 0.22f;

    public LayerMask collisionMask = ~0;

    private Camera cam;
    private PlayerController playerController;
    private float targetYaw;
    private float targetPitch = 10f;
    private float currentYaw;
    private float currentPitch = 10f;
    private float yawVelocity;
    private float pitchVelocity;
    private float currentOffsetLength;
    private float offsetLengthVelocity;
    private bool ignoreNextMouseDelta;

    private void Awake()
    {
        cam = GetComponent<Camera>();

        // Evitar que otro script compita moviendo la cámara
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
                playerController = player;
            }
        }
        else
        {
            playerController = target.GetComponent<PlayerController>();
        }

        if (cam != null)
        {
            cam.fieldOfView = baseFov;
        }

        Vector3 baseOffset = new Vector3(shoulderOffset, 0f, -distance);
        currentOffsetLength = baseOffset.magnitude;

        if (target != null)
        {
            targetYaw = target.eulerAngles.y;
            currentYaw = targetYaw;
            Vector3 initialPivot = target.position + Vector3.up * pivotHeight;
            Quaternion initialRot = Quaternion.Euler(currentPitch, currentYaw, 0f);
            transform.position = initialPivot + initialRot * baseOffset;
            transform.rotation = initialRot;
        }
        else
        {
            targetYaw = transform.eulerAngles.y;
            currentYaw = targetYaw;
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

        // Girar únicamente con el ratón mientras el cursor esté bloqueado
        if (Cursor.lockState == CursorLockMode.Locked && Mouse.current != null)
        {
            if (ignoreNextMouseDelta)
            {
                ignoreNextMouseDelta = false;
            }
            else
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                targetYaw += delta.x * sensitivity;
                targetPitch -= delta.y * sensitivity;
                targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);
            }
        }

        if (rotationSmoothTime <= 0.0001f)
        {
            currentYaw = targetYaw;
            currentPitch = targetPitch;
        }
        else
        {
            currentYaw = Mathf.SmoothDampAngle(currentYaw, targetYaw, ref yawVelocity, rotationSmoothTime);
            currentPitch = Mathf.SmoothDamp(currentPitch, targetPitch, ref pitchVelocity, rotationSmoothTime);
        }

        // Transición suave de FOV al correr
        if (cam != null)
        {
            if (playerController == null && target != null)
            {
                playerController = target.GetComponent<PlayerController>();
            }

            float desiredFov = (playerController != null && playerController.IsRunning)
                ? baseFov + runFovBoost
                : baseFov;

            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, desiredFov, fovTransitionSpeed * Time.deltaTime);
        }

        if (target == null) return;

        // El pivote sigue al jugador sin retraso propio
        Vector3 pivot = target.position + Vector3.up * pivotHeight;
        Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0f);

        Vector3 localOffset = new Vector3(shoulderOffset, 0f, -distance);
        float desiredOffsetLength = localOffset.magnitude;
        Vector3 offsetDirection = (desiredOffsetLength > 0.001f)
            ? (rotation * localOffset) / desiredOffsetLength
            : -transform.forward;

        // Colisión contra muros (radio 0.3) ignorando triggers y al jugador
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

        // Se acerca rápido cuando hay obstáculo y se aleja despacio al despejarse
        float smoothToUse = (targetOffsetLength < currentOffsetLength)
            ? collisionApproachSmoothTime
            : collisionRecoverySmoothTime;

        currentOffsetLength = Mathf.SmoothDamp(
            currentOffsetLength,
            targetOffsetLength,
            ref offsetLengthVelocity,
            smoothToUse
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
