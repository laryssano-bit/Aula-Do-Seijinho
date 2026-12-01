using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCombat : MonoBehaviour
{
    [Header("Combate")]
    public Animator animator;
    public Transform ownerRoot;
    public Transform hitPoint;
    public Transform firePoint;
    public GameObject lightPulsePrefab;
    public Camera aimCamera;
    public AimReticleUI aimReticle;
    public float meleeRadius = 0.8f;
    public int meleeDamage = 20;
    public float pulseCooldown = 0.03f;
    public float pulseSpeed = 18f;
    public float aimDistance = 100f;

    private InputAction attackAction;
    private InputAction pulseAction;
    private LayerMask enemyLayer;
    private float nextPulseTime;
    private bool hasAttackTrigger;
    private readonly HashSet<Health> damagedHealth = new HashSet<Health>();

    private void Awake()
    {
        attackAction = InputSystem.actions != null
            ? InputSystem.actions.FindAction("Attack")
            : null;
        pulseAction = InputSystem.actions != null
            ? InputSystem.actions.FindAction("Pulse")
            : null;

        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }

        if (ownerRoot == null)
        {
            ownerRoot = transform;
        }

        if (aimCamera == null)
        {
            aimCamera = Camera.main;
        }

        if (animator == null || hitPoint == null || firePoint == null || lightPulsePrefab == null)
        {
            Debug.LogError("PlayerCombat precisa de Animator, HitPoint, FirePoint e prefab do Pulso de Luz.", this);
            enabled = false;
            return;
        }

        int enemyLayerIndex = LayerMask.NameToLayer("Enemy");
        if (enemyLayerIndex < 0)
        {
            Debug.LogError("A layer Enemy não existe. Execute Bip_project > Aula 2 > Preparar Combate.", this);
            enabled = false;
            return;
        }

        enemyLayer = 1 << enemyLayerIndex;
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.name == "Attack" && parameter.type == AnimatorControllerParameterType.Trigger)
            {
                hasAttackTrigger = true;
                break;
            }
        }

        if (!hasAttackTrigger)
        {
            Debug.LogError("O Animator do Bip não tem um trigger Attack. Execute Preparar Combate novamente.", animator);
        }

        if (attackAction == null)
        {
            Debug.LogError("A ação Attack não foi encontrada no Input System.", this);
        }

        if (pulseAction == null)
        {
            Debug.LogError("A ação Pulse não foi encontrada no Input System.", this);
        }
    }

    private void Update()
    {
        if (DialogueUI.Instance != null && DialogueUI.Instance.Busy)
        {
            return;
        }

        if (hasAttackTrigger && attackAction != null && attackAction.WasPressedThisFrame())
        {
            animator.SetTrigger("Attack");
        }

        if (QuestFlags.HasLightPulse &&
            pulseAction != null &&
            pulseAction.WasPressedThisFrame())
        {
            DispararPulsoDeLuz();
        }
    }

    public void DealMeleeDamage()
    {
        if (hitPoint == null)
        {
            Debug.LogError("PlayerCombat não tem HitPoint configurado.", this);
            return;
        }

        Collider[] hits = Physics.OverlapSphere(
            hitPoint.position,
            meleeRadius,
            enemyLayer,
            QueryTriggerInteraction.Ignore);
        damagedHealth.Clear();

        foreach (Collider hit in hits)
        {
            Health health = hit.GetComponentInParent<Health>();
            if (health != null && damagedHealth.Add(health))
            {
                health.TakeDamage(meleeDamage);
            }
        }
    }

    private void DispararPulsoDeLuz()
    {
        if (Time.time < nextPulseTime)
        {
            return;
        }

        GameObject pulseObject = Instantiate(
            lightPulsePrefab,
            firePoint.position,
            firePoint.rotation);
        LightPulse pulse = pulseObject.GetComponent<LightPulse>();
        Rigidbody body = pulseObject.GetComponent<Rigidbody>();

        if (pulse == null || body == null)
        {
            Debug.LogError("O prefab do Pulso de Luz precisa de LightPulse e Rigidbody.", lightPulsePrefab);
            Destroy(pulseObject);
            return;
        }

        if (aimCamera == null)
        {
            aimCamera = Camera.main;
        }

        if (aimCamera == null)
        {
            Debug.LogError("PlayerCombat precisa de uma câmera para calcular a direção do Pulso de Luz.", this);
            Destroy(pulseObject);
            return;
        }

        Vector2 pointerPosition = Mouse.current != null
            ? Mouse.current.position.ReadValue()
            : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Ray aimRay = aimCamera.ScreenPointToRay(pointerPosition);
        Vector3 aimPoint = aimRay.GetPoint(aimDistance);
        RaycastHit[] aimHits = Physics.RaycastAll(
            aimRay,
            aimDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        System.Array.Sort(aimHits, (first, second) => first.distance.CompareTo(second.distance));
        foreach (RaycastHit hit in aimHits)
        {
            if (ownerRoot != null &&
                (hit.transform == ownerRoot || hit.transform.IsChildOf(ownerRoot)))
            {
                continue;
            }

            aimPoint = hit.point;
            break;
        }

        Vector3 shotDirection = aimPoint - firePoint.position;
        if (shotDirection.sqrMagnitude < 0.0001f)
        {
            shotDirection = aimRay.direction;
        }

        pulse.SetOwner(ownerRoot);
        pulseObject.transform.rotation = Quaternion.LookRotation(shotDirection.normalized, Vector3.up);
        body.linearVelocity = shotDirection.normalized * pulseSpeed;
        nextPulseTime = Time.time + pulseCooldown;
    }

    private void OnDrawGizmosSelected()
    {
        if (hitPoint == null)
        {
            return;
        }

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(hitPoint.position, meleeRadius);
    }
}
