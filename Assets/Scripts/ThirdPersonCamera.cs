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

    [Range(0.05f, 0.5f)]
    [Tooltip("Tiempo de transición suave del FOV al empezar o dejar de correr.")]
    public float fovSmoothTime = 0.15f;

    [Range(1.5f, 10f)]
    [Tooltip("Distancia deseada de la cámara respecto al pivote.")]
    public float distance = 4.5f;

    [Range(-2f, 2f)]
    [Tooltip("Desplazamiento lateral sobre el hombro derecho.")]
    public float shoulderOffset = 0.7f;

    [Range(0.5f, 3f)]
    [Tooltip("Altura del pivote sobre el jugador (hombros/cabeza).")]
    public float pivotHeight = 1.7f;

    [Header("Rotación y Sensibilidad")]
    [Range(0.05f, 2f)]
    [Tooltip("Sensibilidad de giro con el ratón.")]
    public float sensitivity = 0.2f;

    [Range(-30f, 0f)]
    [Tooltip("Ángulo mínimo vertical (mirar hacia arriba).")]
    public float minPitch = -15f;

    [Range(15f, 70f)]
    [Tooltip("Ángulo máximo vertical (mirar hacia abajo).")]
    public float maxPitch = 50f;

    [Range(0f, 0.25f)]
    [Tooltip("Suavizado de rotación de la cámara (0 = sin suavizado).")]
    public float rotationSmoothTime = 0f;

    [Header("Colisión de Cámara (4 Capas)")]
    [Tooltip("Capas que bloquean la cámara (por defecto todas excepto Ignore Raycast).")]
    public LayerMask collisionMask = ~(1 << 2);

    [Range(0.15f, 0.8f)]
    [Tooltip("Radio de la esfera de colisión de la cámara.")]
    public float collisionRadius = 0.35f;

    [Range(0.1f, 1f)]
    [Tooltip("Margen de separación respecto a paredes y obstáculos en el Linecast.")]
    public float wallMargin = 0.5f;

    [Range(0.3f, 2f)]
    [Tooltip("Distancia mínima al pivote para evitar que la cámara entre dentro del jugador.")]
    public float minDistanceToPivot = 0.6f;

    [Range(0.05f, 0.6f)]
    [Tooltip("Suavizado al alejarse cuando se despeja un obstáculo.")]
    public float collisionRecoverySmoothTime = 0.25f;

    [Header("Protección Suelo, Techo y Debug")]
    [Range(0.2f, 2f)]
    [Tooltip("Altura mínima sobre el suelo detectado bajo la cámara.")]
    public float minHeightAboveGround = 0.5f;

    [Range(0.2f, 3f)]
    [Tooltip("Límite máximo debajo del pivote si no se detecta suelo.")]
    public float minHeightBelowPivot = 1.2f;

    [Tooltip("Dibuja líneas de depuración y Gizmos de colisión en la ventana Scene.")]
    public bool debugCollision = false;

    private Camera cam;
    private PlayerController playerController;
    private SphereCollider probeCollider;

    private float targetYaw;
    private float targetPitch = 10f;
    private float currentYaw;
    private float currentPitch = 10f;
    private float yawVelocity;
    private float pitchVelocity;
    private float currentOffsetLength;
    private float offsetLengthVelocity;
    private float fovVelocity;
    private bool ignoreNextMouseDelta;

    private bool lastFrameHadCollision;
    private Vector3 lastPivot;
    private Vector3 lastImpactPoint;
    private Vector3 lastFinalCameraPos;

    private void Awake()
    {
        cam = GetComponent<Camera>();

        // Desactivar CameraFollow si siguiera presente para evitar doble movimiento
        CameraFollow legacyFollow = GetComponent<CameraFollow>();
        if (legacyFollow != null)
        {
            legacyFollow.enabled = false;
        }

        // Collider auxiliar desactivado para Physics.ComputePenetration (solo se habilita durante el cálculo)
        GameObject probeObj = new GameObject("CameraCollisionProbe");
        probeObj.transform.SetParent(transform, false);
        probeObj.layer = 2; // Ignore Raycast
        probeObj.hideFlags = HideFlags.HideAndDontSave;
        probeCollider = probeObj.AddComponent<SphereCollider>();
        probeCollider.isTrigger = true;
        probeCollider.radius = collisionRadius;
        probeCollider.enabled = false;
    }

    private void Start()
    {
        if (target == null)
        {
            PlayerController player = Object.FindAnyObjectByType<PlayerController>();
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
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = baseFov;
        }

        Vector3 baseOffset = new Vector3(shoulderOffset, 0f, -distance);
        currentOffsetLength = Mathf.Max(baseOffset.magnitude, minDistanceToPivot);

        if (target != null)
        {
            if (target.root != target)
            {
                Debug.LogWarning($"ThirdPersonCamera: target '{target.name}' tiene un root distinto ('{target.root.name}').");
            }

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
        // Control de cursor con Escape y clic izquierdo
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            UnlockCursor();
        }
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            LockCursor();
        }

        // Girar únicamente con el ratón mientras el cursor está bloqueado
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

        // Transición suave del FOV al correr
        if (cam != null)
        {
            cam.nearClipPlane = 0.05f;

            if (playerController == null && target != null)
            {
                playerController = target.GetComponent<PlayerController>();
            }

            float desiredFov = (playerController != null && playerController.IsRunning)
                ? baseFov + runFovBoost
                : baseFov;

            cam.fieldOfView = Mathf.SmoothDamp(cam.fieldOfView, desiredFov, ref fovVelocity, fovSmoothTime);
        }

        if (target == null) return;

        Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0f);

        // CAPA 0: Asegurar que el pivote esté en espacio libre antes del cast
        Vector3 chestOrigin = target.position + Vector3.up * Mathf.Min(1.0f, pivotHeight);
        Vector3 desiredPivot = target.position + Vector3.up * pivotHeight;
        Vector3 pivot = ResolveFreePivot(chestOrigin, desiredPivot);

        Vector3 localOffset = new Vector3(shoulderOffset, 0f, -distance);
        float desiredOffsetLength = Mathf.Max(localOffset.magnitude, minDistanceToPivot);
        Vector3 desiredPosition = pivot + rotation * localOffset;
        Vector3 toDesired = desiredPosition - pivot;
        Vector3 offsetDirection = (toDesired.sqrMagnitude > 0.000001f) ? toDesired.normalized : -transform.forward;

        // CAPA 1 (a): SphereCast desde el pivote libre hacia la posición deseada
        bool hitObstacle = false;
        RaycastHit closestHit = default;
        float closestDistance = desiredOffsetLength;

        RaycastHit[] sphereHits = Physics.SphereCastAll(
            pivot,
            collisionRadius,
            offsetDirection,
            desiredOffsetLength,
            collisionMask,
            QueryTriggerInteraction.Ignore
        );

        foreach (RaycastHit hit in sphereHits)
        {
            if (IsPlayerCollider(hit.collider))
            {
                continue;
            }

            if (hit.distance < closestDistance)
            {
                closestDistance = hit.distance;
                closestHit = hit;
                hitObstacle = true;
            }
        }

        float targetOffsetLength = desiredOffsetLength;
        if (hitObstacle)
        {
            targetOffsetLength = Mathf.Clamp(closestHit.distance, minDistanceToPivot, desiredOffsetLength);
        }

        // Acercamiento inmediato cuando hay obstáculo; alejamiento suave con SmoothDamp
        if (targetOffsetLength < currentOffsetLength)
        {
            currentOffsetLength = targetOffsetLength;
            offsetLengthVelocity = 0f;
        }
        else
        {
            currentOffsetLength = Mathf.SmoothDamp(
                currentOffsetLength,
                targetOffsetLength,
                ref offsetLengthVelocity,
                collisionRecoverySmoothTime
            );
        }

        currentOffsetLength = Mathf.Max(currentOffsetLength, minDistanceToPivot);
        Vector3 finalPosition = pivot + offsetDirection * currentOffsetLength;

        // CAPA 2 (b): Linecast de verificación desde el pivote hasta finalPosition
        Vector3 lineDir = finalPosition - pivot;
        float lineDist = lineDir.magnitude;
        if (lineDist > 0.001f)
        {
            RaycastHit[] lineHits = Physics.RaycastAll(
                pivot,
                lineDir / lineDist,
                lineDist,
                collisionMask,
                QueryTriggerInteraction.Ignore
            );

            bool lineBlocked = false;
            RaycastHit closestLineHit = default;
            float bestLineDist = lineDist;

            foreach (RaycastHit hit in lineHits)
            {
                if (IsPlayerCollider(hit.collider))
                {
                    continue;
                }

                if (hit.distance < bestLineDist)
                {
                    bestLineDist = hit.distance;
                    closestLineHit = hit;
                    lineBlocked = true;
                }
            }

            if (lineBlocked)
            {
                finalPosition = closestLineHit.point + closestLineHit.normal * wallMargin;
                hitObstacle = true;
                closestHit = closestLineHit;
                currentOffsetLength = Mathf.Min(currentOffsetLength, Vector3.Distance(pivot, finalPosition));
            }
        }

        // CAPA 3 (c): Empuje de salida con OverlapSphere + ComputePenetration (hasta 3 iteraciones)
        finalPosition = DepenetratePosition(finalPosition);

        // Garantizar distancia mínima respecto al pivote sin volver a meterla en un muro
        Vector3 fromPivotFinal = finalPosition - pivot;
        float distFromPivot = fromPivotFinal.magnitude;
        if (distFromPivot < minDistanceToPivot)
        {
            Vector3 pushOutDir = (distFromPivot > 0.001f) ? (fromPivotFinal / distFromPivot) : offsetDirection;
            Vector3 nudgedPos = pivot + pushOutDir * minDistanceToPivot;
            finalPosition = DepenetratePosition(nudgedPos);
        }

        // CAPA 4 (d): Protección de suelo y techo + límite duro Y >= target.position.y + 0.3
        finalPosition = ClampFloorAndCeiling(finalPosition, pivot);

        float hardMinY = target.position.y + 0.3f;
        if (finalPosition.y < hardMinY)
        {
            finalPosition.y = hardMinY;
        }

        // Registro y debug visual
        lastFrameHadCollision = hitObstacle;
        lastPivot = pivot;
        lastImpactPoint = hitObstacle ? closestHit.point : finalPosition;
        lastFinalCameraPos = finalPosition;

        if (debugCollision)
        {
            if (hitObstacle)
            {
                Debug.DrawLine(pivot, closestHit.point, Color.red);
                Debug.DrawLine(closestHit.point, finalPosition, Color.yellow);
                DrawDebugCross(closestHit.point, 0.15f, Color.magenta);
            }
            else
            {
                Debug.DrawLine(pivot, finalPosition, Color.green);
            }
        }

        transform.position = finalPosition;
        transform.rotation = rotation;
    }

    private bool IsPlayerCollider(Collider c)
    {
        if (c == null)
        {
            return true;
        }

        if (target != null && (c.transform == target || c.transform.IsChildOf(target)))
        {
            return true;
        }

        return c.GetComponentInParent<PlayerController>() != null;
    }

    private Vector3 ResolveFreePivot(Vector3 safeOrigin, Vector3 desiredPivot)
    {
        float checkRadius = Mathf.Min(collisionRadius * 0.6f, 0.22f);
        if (!IsPointBlockedByMap(desiredPivot, checkRadius))
        {
            return desiredPivot;
        }

        // Si desiredPivot está dentro de un collider del mapa, acercar por pasos hacia safeOrigin
        for (int step = 1; step <= 4; step++)
        {
            float t = 1f - (step / 4f);
            Vector3 candidate = Vector3.Lerp(safeOrigin, desiredPivot, t);
            if (!IsPointBlockedByMap(candidate, checkRadius))
            {
                return candidate;
            }
        }

        return safeOrigin;
    }

    private bool IsPointBlockedByMap(Vector3 point, float radius)
    {
        // Physics.CheckSphere rápido cuando las capas están separadas; filtramos además con IsPlayerCollider
        if (!Physics.CheckSphere(point, radius, collisionMask, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        Collider[] hits = Physics.OverlapSphere(point, radius, collisionMask, QueryTriggerInteraction.Ignore);
        foreach (Collider col in hits)
        {
            if (col != probeCollider && !IsPlayerCollider(col))
            {
                return true;
            }
        }
        return false;
    }

    private Vector3 DepenetratePosition(Vector3 position)
    {
        if (probeCollider == null) return position;

        probeCollider.radius = collisionRadius;
        probeCollider.enabled = true;

        for (int iter = 0; iter < 3; iter++)
        {
            Collider[] overlaps = Physics.OverlapSphere(
                position,
                collisionRadius,
                collisionMask,
                QueryTriggerInteraction.Ignore
            );

            bool moved = false;
            foreach (Collider col in overlaps)
            {
                if (col == probeCollider || IsPlayerCollider(col))
                {
                    continue;
                }

                if (Physics.ComputePenetration(
                    probeCollider, position, Quaternion.identity,
                    col, col.transform.position, col.transform.rotation,
                    out Vector3 pushDir, out float pushDist))
                {
                    position += pushDir * (pushDist + 0.01f);
                    moved = true;
                }
            }

            if (!moved)
            {
                break;
            }
        }

        probeCollider.enabled = false;
        return position;
    }

    private Vector3 ClampFloorAndCeiling(Vector3 candidatePos, Vector3 pivot)
    {
        // Raycast hacia abajo para suelo
        float downStartY = Mathf.Max(candidatePos.y + 0.5f, pivot.y);
        Vector3 downOrigin = new Vector3(candidatePos.x, downStartY, candidatePos.z);
        float downMaxDist = (downStartY - candidatePos.y) + 20f;

        RaycastHit[] groundHits = Physics.RaycastAll(
            downOrigin,
            Vector3.down,
            downMaxDist,
            collisionMask,
            QueryTriggerInteraction.Ignore
        );

        float highestGroundY = float.NegativeInfinity;
        bool foundGround = false;

        foreach (RaycastHit hit in groundHits)
        {
            if (hit.collider == probeCollider || IsPlayerCollider(hit.collider))
            {
                continue;
            }

            if (hit.point.y <= target.position.y + 1.0f && hit.point.y > highestGroundY)
            {
                highestGroundY = hit.point.y;
                foundGround = true;
            }
        }

        if (foundGround)
        {
            float minAllowedY = highestGroundY + minHeightAboveGround;
            if (candidatePos.y < minAllowedY)
            {
                candidatePos.y = minAllowedY;
            }
        }
        else
        {
            float fallbackMinY = pivot.y - minHeightBelowPivot;
            if (candidatePos.y < fallbackMinY)
            {
                candidatePos.y = fallbackMinY;
            }
        }

        // Raycast hacia arriba para evitar atravesar techos bajos (celdas, plataformas de torres)
        Vector3 upOrigin = candidatePos - Vector3.up * 0.1f;
        float upCheckDist = collisionRadius + 0.25f;
        RaycastHit[] ceilingHits = Physics.RaycastAll(
            upOrigin,
            Vector3.up,
            upCheckDist,
            collisionMask,
            QueryTriggerInteraction.Ignore
        );

        float lowestCeilingY = float.PositiveInfinity;
        bool foundCeiling = false;

        foreach (RaycastHit hit in ceilingHits)
        {
            if (hit.collider == probeCollider || IsPlayerCollider(hit.collider))
            {
                continue;
            }

            if (hit.point.y < lowestCeilingY)
            {
                lowestCeilingY = hit.point.y;
                foundCeiling = true;
            }
        }

        if (foundCeiling)
        {
            float maxAllowedY = lowestCeilingY - collisionRadius;
            if (candidatePos.y > maxAllowedY)
            {
                candidatePos.y = maxAllowedY;
            }
        }

        return candidatePos;
    }

    private void DrawDebugCross(Vector3 point, float size, Color color)
    {
        Debug.DrawLine(point - Vector3.right * size, point + Vector3.right * size, color);
        Debug.DrawLine(point - Vector3.up * size, point + Vector3.up * size, color);
        Debug.DrawLine(point - Vector3.forward * size, point + Vector3.forward * size, color);
    }

    private void OnDrawGizmos()
    {
        if (!debugCollision) return;

        if (Application.isPlaying)
        {
            Gizmos.color = lastFrameHadCollision ? Color.red : Color.green;
            Gizmos.DrawWireSphere(lastFinalCameraPos, collisionRadius);

            if (lastFrameHadCollision)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawSphere(lastImpactPoint, 0.08f);
                Gizmos.DrawLine(lastPivot, lastImpactPoint);
            }
        }
        else
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, collisionRadius);
        }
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
