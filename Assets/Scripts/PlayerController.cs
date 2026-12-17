using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movimiento")]
    [Tooltip("Velocidad de traslación del personaje.")]
    public float speed = 6f;

    [Tooltip("Multiplicador de velocidad al mantener Left Shift mientras se mueve.")]
    public float runMultiplier = 1.6f;

    [Tooltip("Suavizado o velocidad de giro hacia la dirección de la cámara.")]
    public float rotationSmooth = 12f;

    [Header("Salto y Gravedad")]
    [Tooltip("Altura máxima del salto en metros.")]
    public float jumpHeight = 1.5f;

    [Tooltip("Fuerza de la gravedad aplicada hacia abajo (valor negativo).")]
    public float gravity = -9.81f;

    [Tooltip("Margen de tiempo para poder saltar tras salir de un borde.")]
    public float coyoteTime = 0.1f;

    [Tooltip("Margen de tiempo para recordar la pulsación de salto antes de tocar el suelo.")]
    public float jumpBufferTime = 0.1f;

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
                // Pequeña fuerza negativa constante para evitar parpadeos de isGrounded
                verticalVelocity.y = -2f;
            }
        }
        else
        {
            coyoteCounter -= Time.deltaTime;
        }

        // 2. Lectura de entrada WASD, correr (Left Shift) y salto (Space) con el nuevo Input System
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

        // 3. Calcular dirección relativa a la cámara y rotar hacia el yaw de la cámara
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

            // Rotación suave para mirar siempre hacia el yaw de la cámara
            Quaternion targetRotation = Quaternion.LookRotation(camForward, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSmooth * Time.deltaTime);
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

        // 5. Calcular velocidad horizontal (correr solo si se mueve) + gravedad y aplicar un único Move
        bool isMoving = moveDirection.sqrMagnitude > 0.001f;
        float currentSpeed = (isMoving && shiftPressed) ? speed * runMultiplier : speed;
        Vector3 horizontalVelocity = isMoving ? moveDirection * currentSpeed : Vector3.zero;

        verticalVelocity.y += gravity * Time.deltaTime;

        Vector3 totalVelocity = horizontalVelocity + verticalVelocity;
        controller.Move(totalVelocity * Time.deltaTime);
    }
}
