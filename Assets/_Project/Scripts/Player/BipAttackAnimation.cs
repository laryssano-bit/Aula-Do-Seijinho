using UnityEngine;

// Animação simples do golpe corpo a corpo do Bip, feita por código sobre o
// esqueleto Humanoid (como a do Imperador Rubro): prepara o braço direito
// acima da cabeça, desce num golpe e volta. Roda no LateUpdate, por cima da
// locomoção do Animator, então andar e atacar ao mesmo tempo funciona.
// PlayerCombat/PlayerAimCombat a adicionam sozinhos e usam hitTime/duration
// para sincronizar o dano com o momento do golpe.
public class BipAttackAnimation : MonoBehaviour
{
    [Tooltip("Duração total do golpe (preparar, golpear e voltar).")]
    public float duration = 1f;
    [Tooltip("Momento do golpe em que o dano acontece.")]
    public float hitTime = 0.5f;
    [Tooltip("Força da animação (0 a 1).")]
    [Range(0f, 1f)] public float weight = 1f;

    private struct Pose
    {
        public float tronco;      // inclina o tronco para frente (+) ou para trás (-)
        public float giro;        // gira o tronco para a direita (+) ou esquerda (-)
        public float braco;       // braço direito: 0 = solto, negativo = levanta para frente/cima
        public float antebraco;   // dobra o cotovelo direito
        public float bracoEsq;    // braço esquerdo para frente, para equilibrar

        public Pose(float tronco, float giro, float braco, float antebraco, float bracoEsq)
        {
            this.tronco = tronco;
            this.giro = giro;
            this.braco = braco;
            this.antebraco = antebraco;
            this.bracoEsq = bracoEsq;
        }

        public static Pose Lerp(Pose a, Pose b, float t)
        {
            return new Pose(
                Mathf.Lerp(a.tronco, b.tronco, t),
                Mathf.Lerp(a.giro, b.giro, t),
                Mathf.Lerp(a.braco, b.braco, t),
                Mathf.Lerp(a.antebraco, b.antebraco, t),
                Mathf.Lerp(a.bracoEsq, b.bracoEsq, t));
        }
    }

    private static readonly Pose Repouso = new Pose(0f, 0f, 0f, 0f, 0f);
    private static readonly Pose Preparo = new Pose(-10f, 25f, -160f, -55f, -25f);
    private static readonly Pose Golpe = new Pose(20f, -15f, -40f, 0f, -35f);

    private Animator animator;
    private Transform raiz;
    private Transform coluna;
    private Transform peito;
    private Transform bracoDireito;
    private Transform antebracoDireito;
    private Transform bracoEsquerdo;
    private float inicio = -1f;

    public bool Playing => inicio >= 0f && Time.time - inicio < duration;

    public static BipAttackAnimation Garantir(Animator animator)
    {
        if (animator == null || !animator.isHuman)
        {
            return null;
        }

        BipAttackAnimation anim = animator.GetComponent<BipAttackAnimation>();
        return anim != null ? anim : animator.gameObject.AddComponent<BipAttackAnimation>();
    }

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (animator == null || !animator.isHuman)
        {
            enabled = false;
            return;
        }

        coluna = animator.GetBoneTransform(HumanBodyBones.Spine);
        peito = animator.GetBoneTransform(HumanBodyBones.Chest);
        bracoDireito = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        antebracoDireito = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        bracoEsquerdo = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        Transform bip = BipLocator.FindRoot(transform);
        raiz = bip != null ? bip : transform;
    }

    public void Play()
    {
        inicio = Time.time;
    }

    public void Stop()
    {
        inicio = -1f;
    }

    private void LateUpdate()
    {
        // Sem Animator ligado (ragdoll da morte) a animação não mexe nos ossos.
        if (!Playing || !animator.enabled || weight <= 0f)
        {
            return;
        }

        Pose pose = Avaliar(Time.time - inicio);
        Vector3 direita = raiz.right;
        Vector3 cima = raiz.up;

        // Tronco dividido entre coluna e peito para a curva ficar suave.
        Girar(coluna, cima, pose.giro * 0.5f);
        Girar(coluna, direita, pose.tronco * 0.5f);
        Girar(peito, cima, pose.giro * 0.5f);
        Girar(peito, direita, pose.tronco * 0.5f);
        Girar(bracoDireito, direita, pose.braco);
        Girar(antebracoDireito, direita, pose.antebraco);
        Girar(bracoEsquerdo, direita, pose.bracoEsq);
    }

    // Preparo lento até pouco antes do dano, descida rápida no hitTime,
    // segura um instante e volta ao repouso.
    private Pose Avaliar(float t)
    {
        float fimPreparo = hitTime * 0.75f;
        float segurarAte = hitTime + duration * 0.12f;

        if (t < fimPreparo)
        {
            return Pose.Lerp(Repouso, Preparo, Suave(t / fimPreparo));
        }

        if (t < hitTime)
        {
            float k = (t - fimPreparo) / (hitTime - fimPreparo);
            return Pose.Lerp(Preparo, Golpe, k * k); // acelera na descida
        }

        if (t < segurarAte)
        {
            return Golpe;
        }

        return Pose.Lerp(Golpe, Repouso, Suave((t - segurarAte) / Mathf.Max(0.01f, duration - segurarAte)));
    }

    private void Girar(Transform osso, Vector3 eixo, float angulo)
    {
        if (osso != null && Mathf.Abs(angulo) > 0.01f)
        {
            osso.rotation = Quaternion.AngleAxis(angulo * weight, eixo) * osso.rotation;
        }
    }

    private static float Suave(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }
}
