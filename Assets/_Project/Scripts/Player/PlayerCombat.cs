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
    [Tooltip("Dano de cada golpe corpo a corpo (tecla R).")]
    public int meleeHitDamage = 10;
    [Tooltip("Segundos entre apertar o ataque e o golpe acertar (o meio do balanço).")]
    public float meleeHitDelay = 0.5f;
    [Tooltip("Tempo mínimo entre dois golpes.")]
    public float meleeCooldown = 1f;
    [Tooltip("Mostra no Console quem cada golpe acertou.")]
    public bool logMeleeHits = true;
    [Tooltip("Tempo mínimo (s) entre dois disparos do Pulso de Luz.")]
    public float pulseShotCooldown = 0.5f;
    public float pulseSpeed = 18f;
    public float aimDistance = 100f;

    [Header("Pulso carregado (segurar e soltar)")]
    [Tooltip("Segundos segurando o botão até a carga começar.")]
    public float chargeDelay = 0.2f;
    [Tooltip("Segundos para a carga encher.")]
    public float chargeTime = 1.2f;
    [Tooltip("Carga mínima (0 a 1) para o pulso carregado sair ao soltar.")]
    [Range(0.05f, 1f)] public float minCharge = 0.3f;
    [Tooltip("Quantas vezes o dano do pulso normal, com a carga cheia.")]
    public float chargedDamage = 3f;
    [Tooltip("Quantas vezes o tamanho do pulso normal, com a carga cheia.")]
    public float chargedSize = 2.2f;
    [Tooltip("Quantas vezes o brilho do pulso normal, com a carga cheia.")]
    public float chargedGlow = 2f;

    private float inicioDaCarga = -1f;
    private PulseChargeEffect efeitoDaCarga;

    private InputAction attackAction;
    private InputAction pulseAction;
    private float nextPulseTime;
    private bool hasAttackTrigger;
    private float golpeEm = -1f;
    private float proximoGolpe;
    private BipAttackAnimation animacaoDeAtaque;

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
        if (golpeEm >= 0f && Time.time >= golpeEm)
        {
            DealMeleeDamage();
        }

        if (DialogueUI.Instance != null && DialogueUI.Instance.Busy)
        {
            CancelarCarga();
            return;
        }

        if (PauseMenuHud.BloqueiaComandos)
        {
            CancelarCarga();
            return; // jogo pausado ou clique no botão MENU do HUD
        }

        if (attackAction != null && attackAction.WasPressedThisFrame() && Time.time >= proximoGolpe)
        {
            IniciarGolpe();
        }

        if (QuestFlags.HasLightPulse &&
            pulseAction != null &&
            pulseAction.WasPressedThisFrame())
        {
            DispararPulsoDeLuz(0f);
            inicioDaCarga = Time.time; // continuar segurando carrega o próximo
        }

        AtualizarCarga();
    }

    // Segurar o botão carrega; soltar dispara o pulso maior.
    private void AtualizarCarga()
    {
        if (inicioDaCarga < 0f)
        {
            return;
        }

        float carga = Mathf.Clamp01((Time.time - inicioDaCarga - chargeDelay) / Mathf.Max(0.01f, chargeTime));
        if (pulseAction.IsPressed())
        {
            if (carga > 0f)
            {
                if (efeitoDaCarga == null)
                {
                    efeitoDaCarga = PulseChargeEffect.Criar(firePoint, lightPulsePrefab);
                }

                efeitoDaCarga.Carga = carga;
            }

            return;
        }

        CancelarCarga();
        if (carga >= minCharge)
        {
            DispararPulsoDeLuz(carga);
        }
    }

    private void CancelarCarga()
    {
        inicioDaCarga = -1f;
        if (efeitoDaCarga != null)
        {
            Destroy(efeitoDaCarga.gameObject);
            efeitoDaCarga = null;
        }
    }

    // Morte e cutscenes desligam este componente: a carga se perde.
    private void OnDisable()
    {
        CancelarCarga();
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

    // Toca a animação do golpe e agenda o dano para o meio dela. Com a animação
    // própria, o clipe antigo do Animator (saque de pistola) não é disparado.
    private void IniciarGolpe()
    {
        if (animacaoDeAtaque == null)
        {
            animacaoDeAtaque = BipAttackAnimation.Garantir(animator);
        }

        float atraso = meleeHitDelay;
        float intervalo = meleeCooldown;
        if (animacaoDeAtaque != null)
        {
            animacaoDeAtaque.Play();
            atraso = animacaoDeAtaque.hitTime;
            intervalo = Mathf.Max(meleeCooldown, animacaoDeAtaque.duration);
        }
        else if (hasAttackTrigger)
        {
            animator.SetTrigger("Attack");
        }

        golpeEm = Time.time + atraso;
        proximoGolpe = Time.time + intervalo;
    }

    // Chamado pelo temporizador do ataque ou pelo evento da animação; vale uma vez por golpe.
    public void DealMeleeDamage()
    {
        if (golpeEm < 0f)
        {
            return;
        }

        golpeEm = -1f;
        Transform raiz = BipLocator.FindRoot(ownerRoot != null ? ownerRoot : transform);
        MeleeHit.Aplicar(hitPoint, raiz != null ? raiz : ownerRoot, meleeHitboxSize, meleeHitDamage, logMeleeHits, this);
    }

    // carga: 0 = pulso normal; até 1 = pulso carregado.
    private void DispararPulsoDeLuz(float carga)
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

        // Mira travada: o Pulso vai para o centro da tela (onde está a mira).
        Vector2 pointerPosition = Mouse.current != null && !PlayerCameraFollow.MiraTravada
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

        if (carga > 0f)
        {
            pulse.Carregar(
                Mathf.RoundToInt(pulse.damage * Mathf.Lerp(1f, chargedDamage, carga)),
                Mathf.Lerp(1f, chargedSize, carga),
                Mathf.Lerp(1f, chargedGlow, carga));
        }

        pulse.SetOwner(ownerRoot);
        pulseObject.transform.rotation = Quaternion.LookRotation(shotDirection.normalized, Vector3.up);
        pulse.SetAimTarget(aimedHealth);
        body.linearVelocity = shotDirection.normalized * pulseSpeed;
        nextPulseTime = Time.time + pulseShotCooldown;
        PulseSound.Disparo(firePoint, carga);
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
