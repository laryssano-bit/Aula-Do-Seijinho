using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerAimCombat : MonoBehaviour
{
    [Header("Referências")]
    public Animator animator;
    public Transform ownerRoot;
    public Transform cameraTarget;
    public Transform hitPoint;
    public Transform firePoint;
    public GameObject lightPulsePrefab;
    public Camera aimCamera;
    public CinemachineCamera aimCameraRig;
    public GameObject crosshair;
    public CinemachineInputAxisController freeLookInput;
    public PlayerCameraFollow freeLookFollow;

    [Header("Combate")]
    public LayerMask enemyLayer;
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

    [Header("Mira")]
    public float aimSensitivity = 0.12f;
    public float minAimPitch = -15f;
    public float maxAimPitch = 65f;

    private InputAction attackAction;
    private InputAction pulseAction;
    private InputAction lookAction;
    private float nextPulseTime;
    private float aimYaw;
    private float aimPitch;
    private bool aiming;
    private bool hasAttackTrigger;
    private bool freeLookInputWasEnabled;
    private bool freeLookFollowWasEnabled;
    private Quaternion cameraTargetStartRotation;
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
        lookAction = InputSystem.actions != null
            ? InputSystem.actions.FindAction("Look")
            : null;

        if (animator == null || ownerRoot == null || cameraTarget == null ||
            hitPoint == null || firePoint == null || lightPulsePrefab == null ||
            aimCamera == null || aimCameraRig == null || crosshair == null ||
            freeLookInput == null)
        {
            Debug.LogError(
                "PlayerAimCombat precisa de Animator, alvos, pontos, prefab, câmeras, Crosshair e freeLookInput.",
                this);
            enabled = false;
            return;
        }

        int enemyLayerIndex = LayerMask.NameToLayer("Enemy");
        if (enemyLayerIndex < 0)
        {
            Debug.LogError("A layer Enemy não existe. Execute Bip_project > Aula 2 > Montar Mira.", this);
            enabled = false;
            return;
        }

        if (enemyLayer.value == 0)
        {
            enemyLayer = 1 << enemyLayerIndex;
        }

        cameraTargetStartRotation = cameraTarget.localRotation;
        freeLookInputWasEnabled = freeLookInput.enabled;
        freeLookFollowWasEnabled = freeLookFollow != null && freeLookFollow.enabled;
        aimCameraRig.enabled = false;
        crosshair.SetActive(false);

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
            Debug.LogError("O Animator do Bip não tem um trigger Attack.", animator);
        }

        if (attackAction == null)
        {
            Debug.LogError("A ação Attack não foi encontrada no Input System.", this);
        }

        if (pulseAction == null)
        {
            Debug.LogError("A ação Pulse não foi encontrada no Input System.", this);
        }

        if (lookAction == null)
        {
            Debug.LogError("A ação Look não foi encontrada no Input System.", this);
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
            SetAimMode(false);
            return;
        }

        // Com a câmera no ombro a mira já está travada: a mira antiga (Cinemachine)
        // trocava de câmera no meio do tiro e fazia a imagem tremer.
        bool cameraNoOmbro = freeLookFollow != null && freeLookFollow.overShoulder;
        bool shouldAim = !cameraNoOmbro && Mouse.current != null && Mouse.current.rightButton.isPressed;
        SetAimMode(shouldAim);
        if (aiming)
        {
            AtualizarRotacaoDaMira();
        }

        if (PauseMenuHud.BloqueiaComandos)
        {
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
            DispararPulsoDeLuz();
        }
    }

    private void SetAimMode(bool enabledAim)
    {
        if (aiming == enabledAim)
        {
            return;
        }

        aiming = enabledAim;
        aimCameraRig.enabled = aiming;
        crosshair.SetActive(aiming);
        freeLookInput.enabled = aiming ? false : freeLookInputWasEnabled;
        if (freeLookFollow != null)
        {
            freeLookFollow.enabled = aiming ? false : freeLookFollowWasEnabled;
        }

        if (aiming)
        {
            aimYaw = 0f;
            aimPitch = 0f;
        }
        else
        {
            cameraTarget.localRotation = cameraTargetStartRotation;
        }
    }

    private void AtualizarRotacaoDaMira()
    {
        if (lookAction == null)
        {
            return;
        }

        Vector2 lookDelta = lookAction.ReadValue<Vector2>();
        aimYaw += lookDelta.x * aimSensitivity;
        aimPitch = Mathf.Clamp(
            aimPitch - lookDelta.y * aimSensitivity,
            minAimPitch,
            maxAimPitch);
        cameraTarget.localRotation =
            cameraTargetStartRotation * Quaternion.Euler(aimPitch, aimYaw, 0f);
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
            Debug.LogError("PlayerAimCombat precisa de uma câmera para calcular a direção do Pulso de Luz.", this);
            Destroy(pulseObject);
            return;
        }

        Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Ray aimRay = aimCamera.ScreenPointToRay(screenCenter);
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
        nextPulseTime = Time.time + pulseShotCooldown;
    }

    private void OnDisable()
    {
        if (!aiming)
        {
            return;
        }

        aiming = false;
        if (aimCameraRig != null)
        {
            aimCameraRig.enabled = false;
        }

        if (crosshair != null)
        {
            crosshair.SetActive(false);
        }

        if (freeLookInput != null)
        {
            freeLookInput.enabled = freeLookInputWasEnabled;
        }

        if (freeLookFollow != null)
        {
            freeLookFollow.enabled = freeLookFollowWasEnabled;
        }

        if (cameraTarget != null)
        {
            cameraTarget.localRotation = cameraTargetStartRotation;
        }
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
