using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movimiento")]
    [Range(1f, 20f)]
    [Tooltip("Velocidad de traslación del personaje.")]
    public float speed = 6f;

    [Range(1f, 3f)]
    [Tooltip("Multiplicador de velocidad al mantener Left Shift mientras se mueve.")]
    public float runMultiplier = 1.6f;

    [Range(1f, 30f)]
    [Tooltip("Velocidad de giro suave hacia el yaw de la cámara.")]
    public float rotationSpeed = 14f;

    [Header("Salto y Gravedad")]
    [Range(0.3f, 5f)]
    [Tooltip("Altura máxima del salto en metros.")]
    public float jumpHeight = 1.5f;

    [Range(-30f, -1f)]
    [Tooltip("Fuerza de la gravedad aplicada hacia abajo (valor negativo).")]
    public float gravity = -9.81f;

    [Range(0f, 0.4f)]
    [Tooltip("Margen de tiempo para poder saltar tras salir de un borde.")]
    public float coyoteTime = 0.1f;

    [Range(0f, 0.4f)]
    [Tooltip("Margen de tiempo para recordar la pulsación de salto antes de tocar el suelo.")]
    public float jumpBufferTime = 0.1f;

    public bool IsRunning { get; private set; }

    private CharacterController controller;
    private Vector3 verticalVelocity;
    private Camera mainCamera;
    private float coyoteCounter;
    private float jumpBufferCounter;

    private void Start()
    {
        controller = GetComponent<CharacterController>();
        mainCamera = Camera.main;
    }

    private void Update()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        // 1. Estabilizar isGrounded y actualizar coyote time
        if (controller.isGrounded)
        {
            coyoteCounter = coyoteTime;
            if (verticalVelocity.y < 0f)
            {
                verticalVelocity.y = -2f;
            }
        }
        else
        {
            coyoteCounter -= Time.deltaTime;
        }

        // 2. Lectura de entrada WASD, correr (Left Shift) y salto (Space)
        float horizontal = 0f;
        float vertical = 0f;
        bool shiftPressed = false;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.isPressed) vertical += 1f;
            if (Keyboard.current.sKey.isPressed) vertical -= 1f;
            if (Keyboard.current.aKey.isPressed) horizontal -= 1f;
            if (Keyboard.current.dKey.isPressed) horizontal += 1f;

            shiftPressed = Keyboard.current.leftShiftKey.isPressed;

            if (Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                jumpBufferCounter = jumpBufferTime;
            }
            else
            {
                jumpBufferCounter -= Time.deltaTime;
            }
        }
        else
        {
            jumpBufferCounter -= Time.deltaTime;
        }

        // 3. Calcular dirección relativa a la cámara y rotar suavemente hacia su yaw
        Vector3 moveDirection = Vector3.zero;

        if (mainCamera != null)
        {
            Vector3 camForward = mainCamera.transform.forward;
            camForward.y = 0f;
            if (camForward.sqrMagnitude > 0.0001f)
            {
                camForward.Normalize();
            }
            else
            {
                camForward = transform.forward;
            }

            Vector3 camRight = mainCamera.transform.right;
            camRight.y = 0f;
            if (camRight.sqrMagnitude > 0.0001f)
            {
                camRight.Normalize();
            }
            else
            {
                camRight = transform.right;
            }

            moveDirection = (camForward * vertical + camRight * horizontal).normalized;

            Quaternion targetRotation = Quaternion.LookRotation(camForward, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }
        else
        {
            moveDirection = new Vector3(horizontal, 0f, vertical).normalized;
        }

        // 4. Salto con coyote time y jump buffer
        if (coyoteCounter > 0f && jumpBufferCounter > 0f)
        {
            float negativeGravity = gravity < 0f ? gravity : -gravity;
            verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * negativeGravity);
            coyoteCounter = 0f;
            jumpBufferCounter = 0f;
        }

        // 5. Velocidad horizontal + gravedad y desplazamiento único
        bool isMoving = moveDirection.sqrMagnitude > 0.001f;
        IsRunning = isMoving && shiftPressed;

        float currentSpeed = IsRunning ? speed * runMultiplier : speed;
        Vector3 horizontalVelocity = isMoving ? moveDirection * currentSpeed : Vector3.zero;

        verticalVelocity.y += gravity * Time.deltaTime;

        Vector3 totalVelocity = horizontalVelocity + verticalVelocity;
        controller.Move(totalVelocity * Time.deltaTime);
    }
}
