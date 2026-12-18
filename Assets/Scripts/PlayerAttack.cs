using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerAttack : MonoBehaviour
{
    [Header("Configuración de Ataque Base (Puños)")]
    [Tooltip("Daño base por defecto si no hay herramienta equipada.")]
    public float damage = 25f;

    [Tooltip("Alcance base hacia adelante si no hay herramienta equipada.")]
    public float attackRange = 1.5f;

    [Tooltip("Radio de la esfera de detección del golpe.")]
    public float attackRadius = 1f;

    [Tooltip("Tiempo de recarga base entre ataques en segundos.")]
    public float cooldown = 0.5f;

    private float nextAttackTime = 0f;
    private Health myHealth;
    private PlayerToolHolder toolHolder;

    private void Awake()
    {
        myHealth = GetComponent<Health>();
        toolHolder = GetComponent<PlayerToolHolder>();
    }

    private void Update()
    {
        if (Mouse.current == null || Cursor.lockState != CursorLockMode.Locked) return;

        if (Mouse.current.leftButton.wasPressedThisFrame && Time.time >= nextAttackTime)
        {
            Attack();
        }
    }

    private void Attack()
    {
        ToolData tool = (toolHolder != null) ? toolHolder.currentTool : null;

        // Comprobar si es un arma de ataque a distancia
        if (tool != null && tool.isRanged)
        {
            if (tool.projectilePrefab == null)
            {
                Debug.LogWarning($"La herramienta '{tool.toolName}' es a distancia pero no tiene asignado un projectilePrefab.");
                return;
            }

            nextAttackTime = Time.time + tool.cooldown;
            Debug.Log($"Disparo con {tool.toolName}, daño {tool.damage}");

            // Instanciar a 1 metro delante y 1.2 metros de altura respecto al jugador, apuntando al centro de la pantalla
            Vector3 spawnPosition = transform.position + transform.forward * 1f + Vector3.up * 1.2f;
            Vector3 aimPoint = GetAimPoint(spawnPosition);
            Vector3 shootDirection = (aimPoint - spawnPosition).normalized;
            if (shootDirection.sqrMagnitude < 0.0001f)
            {
                shootDirection = transform.forward;
            }

            Quaternion spawnRotation = Quaternion.LookRotation(shootDirection);
            GameObject spawnedProjectile = Instantiate(tool.projectilePrefab, spawnPosition, spawnRotation);

            Projectile projectileScript = spawnedProjectile.GetComponent<Projectile>();
            if (projectileScript != null)
            {
                projectileScript.Setup(tool.damage, tool.projectileSpeed);
            }

            return;
        }

        // Ataque cuerpo a cuerpo (herramienta melee o puños)
        float currentDamage = (tool != null) ? tool.damage : damage;
        float currentRange = (tool != null) ? tool.attackRange : attackRange;
        float currentCooldown = (tool != null) ? tool.cooldown : cooldown;
        string toolName = (tool != null && !string.IsNullOrEmpty(tool.toolName)) ? tool.toolName : "Puños";

        nextAttackTime = Time.time + currentCooldown;
        Debug.Log($"Ataque con {toolName}, daño {currentDamage}");

        Vector3 attackPoint = transform.position + transform.forward * currentRange;
        Collider[] hits = Physics.OverlapSphere(attackPoint, attackRadius);

        HashSet<Health> damagedTargets = new HashSet<Health>();

        foreach (Collider hit in hits)
        {
            // Ignorar al propio jugador
            if (hit.gameObject == gameObject || hit.transform.IsChildOf(transform))
            {
                continue;
            }

            Health targetHealth = hit.GetComponentInParent<Health>();
            if (targetHealth == null)
            {
                targetHealth = hit.GetComponent<Health>();
            }

            // Aplicar daño una sola vez por objetivo en este ataque
            if (targetHealth != null && targetHealth != myHealth && !damagedTargets.Contains(targetHealth))
            {
                damagedTargets.Add(targetHealth);
                targetHealth.TakeDamage(currentDamage);
            }
        }
    }

    private Vector3 GetAimPoint(Vector3 fallbackOrigin)
    {
        const float maxAimDistance = 60f;
        Camera mainCam = Camera.main;

        if (mainCam == null)
        {
            return fallbackOrigin + transform.forward * maxAimDistance;
        }

        Ray aimRay = mainCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit[] hits = Physics.RaycastAll(
            aimRay,
            maxAimDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        );

        float closestDistance = maxAimDistance;
        Vector3 closestPoint = aimRay.GetPoint(maxAimDistance);

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;

            // Ignorar los colliders del propio jugador
            if (hit.collider.transform == transform || hit.collider.transform.IsChildOf(transform))
            {
                continue;
            }

            if (hit.distance < closestDistance)
            {
                closestDistance = hit.distance;
                closestPoint = hit.point;
            }
        }

        return closestPoint;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;

        float currentRange = attackRange;
        PlayerToolHolder holder = (toolHolder != null) ? toolHolder : GetComponent<PlayerToolHolder>();
        if (holder != null && holder.currentTool != null && !holder.currentTool.isRanged)
        {
            currentRange = holder.currentTool.attackRange;
        }

        Vector3 attackPoint = transform.position + transform.forward * currentRange;
        Gizmos.DrawWireSphere(attackPoint, attackRadius);
    }
}
