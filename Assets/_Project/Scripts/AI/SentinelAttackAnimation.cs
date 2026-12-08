using UnityEngine;

// Animação de ataque procedural para a sentinela: não precisa de clipe nem de
// Animator Controller. Gira ossos do rig (tronco e braço direito) e avança o
// visual num golpe em três fases: preparação, golpe e retorno.
// As rotações são feitas em torno dos eixos da própria sentinela (cima e
// direita), então funcionam com a pose em T/A do modelo, que não tem animação.
public class SentinelAttackAnimation : MonoBehaviour
{
    [Header("Tempo")]
    [Tooltip("Duração total do golpe, em segundos.")]
    public float duration = 0.6f;
    [Range(0.1f, 0.8f)]
    [Tooltip("Fim da preparação (fração da duração).")]
    public float windupEnd = 0.4f;
    [Range(0.2f, 0.95f)]
    [Tooltip("Fim do golpe (fração da duração). O dano sai no meio do golpe.")]
    public float strikeEnd = 0.6f;

    [Header("Braço direito (graus)")]
    public float armWindupAngle = 35f;
    public float armStrikeAngle = 85f;
    public float forearmFollow = 0.5f;

    [Header("Tronco (graus)")]
    public float spineWindupTwist = 15f;
    public float spineStrikeTwist = 20f;
    public float spineStrikeLean = 12f;

    [Header("Avanço do corpo (metros)")]
    public float lungeDistance = 0.3f;

    private Transform spine;
    private Transform upperArm;
    private Transform lowerArm;
    private Transform visualRoot;
    private Animator animator;
    private Quaternion spineRest;
    private Quaternion upperArmRest;
    private Quaternion lowerArmRest;
    private Vector3 visualRest;
    private float startedAt = float.NegativeInfinity;
    private bool wasPlaying;

    // Tempo do início até o momento do impacto (meio do golpe).
    public float ImpactDelay =>
        Mathf.Max(0.01f, duration) * (windupEnd + (strikeEnd - windupEnd) * 0.5f);

    public bool IsPlaying => Time.time - startedAt < Mathf.Max(0.01f, duration);

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>(true);
        spine = EncontrarOsso("Spine");
        upperArm = EncontrarOsso("RightUpperArm");
        lowerArm = EncontrarOsso("RightLowerArm");
        visualRoot = EncontrarVisual();

        if (spine != null) spineRest = spine.localRotation;
        if (upperArm != null) upperArmRest = upperArm.localRotation;
        if (lowerArm != null) lowerArmRest = lowerArm.localRotation;
        if (visualRoot != null) visualRest = visualRoot.localPosition;

        if (upperArm == null)
        {
            Debug.LogWarning(
                $"{name}: não encontrei o osso RightUpperArm; o golpe só vai mover o corpo.",
                this);
        }
    }

    public void Play()
    {
        startedAt = Time.time;
    }

    private void OnDisable()
    {
        startedAt = float.NegativeInfinity;
        RestaurarPose();
        wasPlaying = false;
    }

    private void LateUpdate()
    {
        bool playing = IsPlaying;
        if (!playing)
        {
            if (wasPlaying)
            {
                RestaurarPose();
                wasPlaying = false;
            }

            return;
        }

        wasPlaying = true;
        float t = (Time.time - startedAt) / Mathf.Max(0.01f, duration);

        // swing: 0 -> 1 na preparação, 1 -> -1 no golpe, -1 -> 0 no retorno.
        float swing;
        if (t < windupEnd)
        {
            swing = Suavizar(t / windupEnd);
        }
        else if (t < strikeEnd)
        {
            swing = Mathf.Lerp(1f, -1f, Suavizar((t - windupEnd) / Mathf.Max(0.01f, strikeEnd - windupEnd)));
        }
        else
        {
            swing = Mathf.Lerp(-1f, 0f, Suavizar((t - strikeEnd) / Mathf.Max(0.01f, 1f - strikeEnd)));
        }

        float windup = Mathf.Max(0f, swing);
        float strike = Mathf.Max(0f, -swing);

        // Sem controller o Animator não reescreve os ossos a cada quadro;
        // parte-se da pose de repouso para os giros não se acumularem.
        bool animado = animator != null && animator.enabled && animator.runtimeAnimatorController != null;
        if (!animado)
        {
            RestaurarRotacoes();
        }

        Vector3 up = transform.up;
        Vector3 right = transform.right;

        // Yaw positivo leva o braço direito para trás; negativo, para frente.
        if (spine != null)
        {
            float twist = windup * spineWindupTwist - strike * spineStrikeTwist;
            spine.rotation =
                Quaternion.AngleAxis(twist, up) *
                Quaternion.AngleAxis(strike * spineStrikeLean, right) *
                spine.rotation;
        }

        float armYaw = windup * armWindupAngle - strike * armStrikeAngle;
        if (upperArm != null)
        {
            upperArm.rotation = Quaternion.AngleAxis(armYaw, up) * upperArm.rotation;
        }

        if (lowerArm != null)
        {
            lowerArm.rotation = Quaternion.AngleAxis(armYaw * forearmFollow, up) * lowerArm.rotation;
        }

        if (visualRoot != null)
        {
            Vector3 lunge = transform.forward * (strike * lungeDistance);
            visualRoot.localPosition = visualRest +
                (visualRoot.parent != null ? visualRoot.parent.InverseTransformVector(lunge) : lunge);
        }
    }

    private void RestaurarPose()
    {
        RestaurarRotacoes();
        if (visualRoot != null)
        {
            visualRoot.localPosition = visualRest;
        }
    }

    private void RestaurarRotacoes()
    {
        if (spine != null) spine.localRotation = spineRest;
        if (upperArm != null) upperArm.localRotation = upperArmRest;
        if (lowerArm != null) lowerArm.localRotation = lowerArmRest;
    }

    private static float Suavizar(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    private Transform EncontrarOsso(string nome)
    {
        Transform contendo = null;
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == nome || t.name.EndsWith(":" + nome))
            {
                return t;
            }

            if (contendo == null && t.name.Contains(nome))
            {
                contendo = t;
            }
        }

        return contendo;
    }

    // Filho direto que contém a malha (não a Hitbox nem a barra de vida).
    private Transform EncontrarVisual()
    {
        foreach (Transform child in transform)
        {
            if (child.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
            {
                return child;
            }
        }

        return null;
    }
}
