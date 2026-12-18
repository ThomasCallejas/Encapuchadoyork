using Unity.Cinemachine;
using UnityEngine;

[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(CinemachineCamera))]
public class CameraFovKick : MonoBehaviour
{
    [Header("FOV al Correr")]
    [Range(40f, 110f)]
    [Tooltip("FOV base cuando el jugador camina o está quieto.")]
    public float baseFov = 70f;

    [Range(0f, 20f)]
    [Tooltip("Incremento de FOV cuando el jugador corre.")]
    public float runFovBoost = 8f;

    [Range(0.05f, 0.5f)]
    [Tooltip("Tiempo de suavizado de la transición del FOV.")]
    public float smoothTime = 0.15f;

    private CinemachineCamera cinemachineCam;
    private PlayerController playerController;
    private float currentFov;
    private float fovVelocity;

    private void Awake()
    {
        cinemachineCam = GetComponent<CinemachineCamera>();
        currentFov = baseFov;
    }

    private void Start()
    {
        playerController = Object.FindAnyObjectByType<PlayerController>();

        if (cinemachineCam != null)
        {
            baseFov = cinemachineCam.Lens.FieldOfView;
            currentFov = baseFov;
        }
    }

    private void LateUpdate()
    {
        if (cinemachineCam == null) return;

        if (playerController == null)
        {
            playerController = Object.FindAnyObjectByType<PlayerController>();
        }

        float targetFov = (playerController != null && playerController.IsRunning)
            ? baseFov + runFovBoost
            : baseFov;

        currentFov = Mathf.SmoothDamp(currentFov, targetFov, ref fovVelocity, smoothTime);
        cinemachineCam.Lens.FieldOfView = currentFov;
    }
}
