using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movimiento")]
    [Tooltip("Velocidad de traslación del personaje.")]
    public float speed = 6f;

    [Tooltip("Suavizado o velocidad de giro hacia la dirección de movimiento.")]
    public float rotationSmooth = 12f;

    [Header("Gravedad y Suelo")]
    [Tooltip("Fuerza de la gravedad aplicada hacia abajo.")]
    public float gravity = -9.81f;

    private CharacterController controller;
    private Vector3 verticalVelocity;
    private Camera mainCamera;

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

        // 1. Detección de suelo: resetea la velocidad vertical si ya está en el suelo
        if (controller.isGrounded && verticalVelocity.y < 0f)
        {
            // Pequeña fuerza negativa constante para mantener contacto con el suelo en pendientes o desniveles
            verticalVelocity.y = -2f;
        }

        // 2. Lectura de entrada WASD con Keyboard.current del nuevo Input System
        float horizontal = 0f;
        float vertical = 0f;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.isPressed) vertical += 1f;
            if (Keyboard.current.sKey.isPressed) vertical -= 1f;
            if (Keyboard.current.aKey.isPressed) horizontal -= 1f;
            if (Keyboard.current.dKey.isPressed) horizontal += 1f;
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

        // 4. Traslación horizontal
        if (moveDirection.sqrMagnitude > 0.001f)
        {
            controller.Move(moveDirection * speed * Time.deltaTime);
        }

        // 5. Aplicar aceleración por gravedad y desplazamiento vertical
        verticalVelocity.y += gravity * Time.deltaTime;
        controller.Move(verticalVelocity * Time.deltaTime);
    }
}
