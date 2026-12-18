using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public class CameraTargetLook : MonoBehaviour
{
    [Header("Seguimiento")]
    [Tooltip("Transform del jugador a seguir (si está vacío, se busca automáticamente).")]
    public Transform playerTransform;

    [Range(0.5f, 3f)]
    [Tooltip("Altura del punto de pivote sobre el jugador.")]
    public float heightOffset = 1.6f;

    [Header("Rotación con Ratón")]
    [Range(0.05f, 2f)]
    [Tooltip("Sensibilidad de giro del ratón.")]
    public float sensitivity = 0.2f;

    [Range(-45f, 0f)]
    [Tooltip("Ángulo mínimo vertical (pitch).")]
    public float minPitch = -25f;

    [Range(15f, 80f)]
    [Tooltip("Ángulo máximo vertical (pitch).")]
    public float maxPitch = 55f;

    [Header("Mira")]
    [Tooltip("Crea una mira sencilla en el centro de la pantalla al iniciar.")]
    public bool showCrosshair = true;

    private float yaw;
    private float pitch = 10f;
    private bool ignoreNextMouseDelta;

    private void Start()
    {
        if (playerTransform == null)
        {
            PlayerController player = Object.FindAnyObjectByType<PlayerController>();
            if (player != null)
            {
                playerTransform = player.transform;
            }
        }

        if (playerTransform != null)
        {
            yaw = playerTransform.eulerAngles.y;
            transform.position = playerTransform.position + Vector3.up * heightOffset;
        }
        else
        {
            yaw = transform.eulerAngles.y;
        }

        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

        LockCursor();

        if (showCrosshair)
        {
            CreateCrosshair();
        }
    }

    private void LateUpdate()
    {
        // Control del cursor: Escape libera, clic izquierdo vuelve a bloquear
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            LockCursor();
        }

        // Girar únicamente mientras el cursor está bloqueado (Mouse.current.delta no usa Time.deltaTime)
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
                pitch = Mathf.Clamp(pitch - delta.y * sensitivity, minPitch, maxPitch);
            }
        }

        if (playerTransform == null)
        {
            PlayerController player = Object.FindAnyObjectByType<PlayerController>();
            if (player != null)
            {
                playerTransform = player.transform;
            }
        }

        if (playerTransform != null)
        {
            transform.position = playerTransform.position + Vector3.up * heightOffset;
        }

        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        ignoreNextMouseDelta = true;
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

    private void CreateCrosshairBar(Transform parent, string barName, Vector2 size)
    {
        GameObject obj = new GameObject(barName);
        obj.transform.SetParent(parent, false);

        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;

        Image img = obj.AddComponent<Image>();
        img.color = Color.white;
        img.raycastTarget = false;
    }
}
