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
    public Vector3 meleeHitboxSize = new Vector3(1.6f, 1.8f, 1.4f);
    public int meleeDamage = 20;
    public float pulseCooldown = 1f;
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
            animator = EncontrarAnimatorDeAtaque();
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

    private Animator EncontrarAnimatorDeAtaque()
    {
        Animator[] animators = GetComponentsInChildren<Animator>(true);
        foreach (Animator candidate in animators)
        {
            foreach (AnimatorControllerParameter parameter in candidate.parameters)
            {
                if (parameter.name == "Attack" && parameter.type == AnimatorControllerParameterType.Trigger)
                {
                    return candidate;
                }
            }
        }

        return animators.Length > 0 ? animators[0] : null;
    }

    public void DealMeleeDamage()
    {
        if (hitPoint == null)
        {
            Debug.LogError("PlayerCombat não tem HitPoint configurado.", this);
            return;
        }

        Vector3 hitboxSize = new Vector3(
            Mathf.Max(0.1f, meleeHitboxSize.x),
            Mathf.Max(0.1f, meleeHitboxSize.y),
            Mathf.Max(0.1f, meleeHitboxSize.z));
        Collider[] hits = Physics.OverlapBox(
            hitPoint.position,
            hitboxSize * 0.5f,
            hitPoint.rotation,
            enemyLayer,
            QueryTriggerInteraction.Collide);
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
        Health aimedHealth = null;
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
            aimedHealth = hit.collider.GetComponentInParent<Health>();
            break;
        }

        Vector3 shotDirection = aimPoint - firePoint.position;
        if (shotDirection.sqrMagnitude < 0.0001f)
        {
            shotDirection = aimRay.direction;
        }

        pulse.SetOwner(ownerRoot);
        pulseObject.transform.rotation = Quaternion.LookRotation(shotDirection.normalized, Vector3.up);
        pulse.SetAimTarget(aimedHealth);
        body.linearVelocity = shotDirection.normalized * pulseSpeed;
        nextPulseTime = Time.time + pulseCooldown;
    }

    private void OnDrawGizmosSelected()
    {
        if (hitPoint == null)
        {
            return;
        }

        Vector3 hitboxSize = new Vector3(
            Mathf.Max(0.1f, meleeHitboxSize.x),
            Mathf.Max(0.1f, meleeHitboxSize.y),
            Mathf.Max(0.1f, meleeHitboxSize.z));
        Matrix4x4 previousMatrix = Gizmos.matrix;
        Gizmos.matrix = Matrix4x4.TRS(hitPoint.position, hitPoint.rotation, Vector3.one);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(Vector3.zero, hitboxSize);
        Gizmos.matrix = previousMatrix;
    }
}
