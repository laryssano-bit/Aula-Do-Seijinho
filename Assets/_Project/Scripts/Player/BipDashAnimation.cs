using UnityEngine;

// Animação simples do dash do Bip.
// 1) O modelo inteiro (sempre funciona, com ou sem esqueleto Humanoid): abaixa,
//    inclina forte na direção da investida e se estica um pouco; na freada,
//    joga para trás e volta ao normal.
// 2) Se o modelo for Humanoid: braços vão para trás e uma perna se recolhe.
// Fica na raiz do Bip; o BipDash a adiciona sozinho e chama Play().
public class BipDashAnimation : MonoBehaviour
{
    [Tooltip("Inclinação do corpo na direção do dash (graus).")]
    public float leanAngle = 35f;
    [Tooltip("Quanto o modelo abaixa (metros).")]
    public float drop = 0.15f;
    [Tooltip("Esticada do modelo na direção do dash (0.15 = 15%).")]
    public float stretch = 0.15f;
    [Tooltip("Tempo para entrar na pose.")]
    public float blendIn = 0.05f;
    [Tooltip("Tempo da freada / volta à postura normal.")]
    public float blendOut = 0.25f;
    [Range(0f, 1f)] public float weight = 1f;

    private Transform modelo;
    private Animator animator;
    private Vector3 basePos;
    private Quaternion baseRot;
    private Vector3 baseEscala;
    private bool aplicado;

    private Transform bracoEsq, bracoDir, antebracoEsq, antebracoDir;
    private Transform coxaEsq, coxaDir, canelaEsq, canelaDir;

    private float inicio = -1f;
    private float duracao;
    private Vector3 direcao = Vector3.forward;

    public bool Playing => inicio >= 0f && Time.time - inicio < duracao + blendOut;

    private void Awake()
    {
        EncontrarModelo();
    }

    // O modelo visível do Bip: o Animator com o trigger Attack (o mesmo do
    // combate), senão o Animator com malha visível, senão o 1º filho com malha.
    private void EncontrarModelo()
    {
        Animator escolhido = null;
        foreach (Animator a in GetComponentsInChildren<Animator>())
        {
            if (a.transform == transform || !TemMalhaVisivel(a.transform))
            {
                continue;
            }

            if (escolhido == null)
            {
                escolhido = a;
            }

            foreach (AnimatorControllerParameter p in a.parameters)
            {
                if (p.name == "Attack")
                {
                    escolhido = a;
                    break;
                }
            }
        }

        animator = escolhido != null ? escolhido : GetComponent<Animator>();
        if (escolhido != null)
        {
            modelo = escolhido.transform;
        }
        else
        {
            // Animator na própria raiz (ou nenhum): inclina o filho da raiz que
            // contém o esqueleto (malha com ossos segue os ossos, não o objeto).
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !(r is SkinnedMeshRenderer || r is MeshRenderer))
                {
                    continue;
                }

                Transform alvo = r is SkinnedMeshRenderer smr && smr.rootBone != null ? smr.rootBone : r.transform;
                if (alvo == transform)
                {
                    continue;
                }

                while (alvo.parent != null && alvo.parent != transform)
                {
                    alvo = alvo.parent;
                }

                if (alvo.parent == transform)
                {
                    modelo = alvo;
                    break;
                }
            }
        }

        if (animator != null && animator.isHuman)
        {
            bracoEsq = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            bracoDir = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            antebracoEsq = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            antebracoDir = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            coxaEsq = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            coxaDir = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            canelaEsq = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            canelaDir = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        }

        if (modelo == null)
        {
            Debug.LogWarning("BipDashAnimation: não encontrei o modelo do Bip para animar o dash.", this);
        }
        else
        {
            Debug.Log($"BipDashAnimation: animando o dash em '{modelo.name}'.", modelo);
        }
    }

    private static bool TemMalhaVisivel(Transform t)
    {
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if ((r is SkinnedMeshRenderer || r is MeshRenderer) && r.enabled)
            {
                return true;
            }
        }

        return false;
    }

    // direcaoMundo: para onde o Bip vai; duracaoDoDash: tempo da investida.
    public void Play(Vector3 direcaoMundo, float duracaoDoDash)
    {
        if (modelo == null)
        {
            EncontrarModelo();
            if (modelo == null)
            {
                return;
            }
        }

        direcaoMundo.y = 0f;
        direcao = direcaoMundo.sqrMagnitude > 0.001f ? direcaoMundo.normalized : transform.forward;
        duracao = Mathf.Max(0.05f, duracaoDoDash);

        if (!aplicado)
        {
            basePos = modelo.localPosition;
            baseRot = modelo.localRotation;
            baseEscala = modelo.localScale;
            aplicado = true;
        }

        inicio = Time.time;
    }

    public void Stop()
    {
        inicio = -1f;
        Restaurar();
    }

    private void OnDisable()
    {
        Stop();
    }

    private void Restaurar()
    {
        if (aplicado && modelo != null)
        {
            modelo.localPosition = basePos;
            modelo.localRotation = baseRot;
            modelo.localScale = baseEscala;
        }

        aplicado = false;
    }

    private void LateUpdate()
    {
        if (!aplicado || modelo == null)
        {
            return;
        }

        if (!Playing)
        {
            inicio = -1f;
            Restaurar();
            return;
        }

        float t = Time.time - inicio;
        float entrar = Suave(t / Mathf.Max(0.01f, blendIn));
        float sair = 1f - Suave((t - duracao) / Mathf.Max(0.01f, blendOut));
        float k = Mathf.Min(entrar, sair) * weight;
        // Freada: tranco para trás logo depois do dash.
        float freada = t > duracao ? Mathf.Sin(Mathf.Clamp01((t - duracao) / blendOut) * Mathf.PI) * weight : 0f;

        // Inclinação em espaço do mundo, convertida para o pai do modelo.
        Vector3 eixo = Vector3.Cross(Vector3.up, direcao);
        Quaternion inclinacao = Quaternion.AngleAxis(leanAngle * k - 12f * freada, eixo);
        Transform pai = modelo.parent;
        Quaternion rotBaseMundo = pai != null ? pai.rotation * baseRot : baseRot;
        Quaternion rotMundo = inclinacao * rotBaseMundo;
        modelo.localRotation = pai != null ? Quaternion.Inverse(pai.rotation) * rotMundo : rotMundo;

        Vector3 abaixa = Vector3.down * (drop * k);
        modelo.localPosition = basePos + (pai != null ? pai.InverseTransformVector(abaixa) : abaixa);

        // Estica na investida, achata um pouco na freada.
        float s = 1f + stretch * k - 0.08f * freada;
        modelo.localScale = new Vector3(baseEscala.x / Mathf.Sqrt(s), baseEscala.y * s, baseEscala.z / Mathf.Sqrt(s));

        // Membros (só Humanoid e com o Animator ligado).
        if (animator != null && animator.isHuman && animator.enabled && k > 0f)
        {
            Vector3 direita = transform.right;
            Girar(bracoEsq, eixo, 70f * k);
            Girar(bracoDir, eixo, 70f * k);
            Girar(antebracoEsq, direita, -35f * k);
            Girar(antebracoDir, direita, -35f * k);
            Girar(coxaDir, direita, -45f * k);
            Girar(canelaDir, direita, 70f * k);
            Girar(coxaEsq, direita, 25f * k);
            Girar(canelaEsq, direita, 20f * k);
        }
    }

    private static void Girar(Transform osso, Vector3 eixo, float angulo)
    {
        if (osso != null && Mathf.Abs(angulo) > 0.01f)
        {
            osso.rotation = Quaternion.AngleAxis(angulo, eixo) * osso.rotation;
        }
    }

    private static float Suave(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }
}
