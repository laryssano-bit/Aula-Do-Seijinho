using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Animação de morte do Bip, feita por código sobre o esqueleto Humanoid
// (roda no LateUpdate, depois do Animator, como a animação de ataque):
//  1. tranco do golpe: tronco joga para trás e braços sobem;
//  2. joelhos cedem e o corpo afunda;
//  3. cai de costas no chão, com um pequeno quique, e fica caído;
//  4. fica caído; depois o PlayerRespawn mostra a tela de Game Over.
// Enquanto dura, os controles do Bip ficam desligados.
public class BipDeathAnimation : MonoBehaviour
{
    [Header("Tempo")]
    public float recoilTime = 0.25f;
    public float buckleTime = 0.35f;
    public float fallTime = 0.6f;
    [Tooltip("Tempo caído antes da tela de Game Over.")]
    public float lieTime = 1.2f;

    [Header("Queda")]
    [Tooltip("Ângulo final da queda (graus para trás).")]
    public float fallAngle = 86f;
    [Tooltip("Quanto o corpo afunda quando os joelhos cedem (fração da altura).")]
    public float buckleDrop = 0.2f;

    public bool Playing { get; private set; }

    private Transform root;
    private Animator animator;
    private Transform quadril;
    private Transform coluna;
    private Transform cabeca;
    private Transform bracoEsq;
    private Transform bracoDir;
    private Transform coxaEsq;
    private Transform coxaDir;
    private Transform canelaEsq;
    private Transform canelaDir;
    private float altura = 1.2f;
    private float inicio = -1f;
    private Vector3 direita;
    private Vector3 pivo;
    private readonly List<Behaviour> desligados = new List<Behaviour>();


    private void Awake()
    {
        root = BipLocator.FindRoot(transform);
        if (root == null)
        {
            root = transform;
        }

        animator = root.GetComponentInChildren<Animator>(true);
        if (animator != null && animator.isHuman)
        {
            quadril = animator.GetBoneTransform(HumanBodyBones.Hips);
            coluna = animator.GetBoneTransform(HumanBodyBones.Spine);
            cabeca = animator.GetBoneTransform(HumanBodyBones.Head);
            bracoEsq = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            bracoDir = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            coxaEsq = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            coxaDir = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            canelaEsq = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            canelaDir = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        }
        else
        {
            Debug.LogWarning("BipDeathAnimation: o Bip precisa de um Animator Humanoid; a morte será só a tela de Game Over.", this);
        }
    }

    // Toca a morte e espera o Bip ficar caído um pouco.
    public IEnumerator Play()
    {
        if (Playing)
        {
            yield break;
        }

        Playing = true;
        DesligarControles();
        ZerarLocomocao();
        altura = MedirAltura(out float pe);
        direita = root.right;
        pivo = new Vector3(root.position.x, pe, root.position.z); // gira em volta dos pés
        inicio = Time.time;
        Debug.Log("Bip morreu.", this);

        float ateCair = recoilTime + buckleTime + fallTime;
        yield return new WaitForSeconds(ateCair + lieTime);

    }

    // Levanta o Bip (já no ponto de renascimento) e devolve os controles.
    public void Finish()
    {
        inicio = -1f;
        ReligarControles();
        Playing = false;
    }

    private void LateUpdate()
    {
        if (inicio < 0f || quadril == null)
        {
            return;
        }

        float t = Time.time - inicio;
        float tRecuo = Suave(t / recoilTime);
        float tCede = Suave((t - recoilTime) / buckleTime);
        float tQueda = Mathf.Clamp01((t - recoilTime - buckleTime) / fallTime);
        float queda = tQueda * tQueda; // acelera como gravidade
        // Quique pequeno ao bater no chão.
        float depois = t - recoilTime - buckleTime - fallTime;
        float quique = depois > 0f && depois < 0.3f ? Mathf.Sin(depois / 0.3f * Mathf.PI) * 6f : 0f;

        // Pernas: joelhos dobram ao ceder e esticam um pouco ao cair.
        float joelho = 70f * tCede * (1f - 0.6f * queda);
        Girar(coxaEsq, direita, -joelho * 0.6f);
        Girar(coxaDir, direita, -joelho * 0.5f);
        Girar(canelaEsq, direita, joelho);
        Girar(canelaDir, direita, joelho * 0.9f);

        // Tronco: tranco para trás, depois curva para frente ao ceder.
        Girar(coluna, direita, -20f * tRecuo * (1f - tCede) + 15f * tCede * (1f - queda));
        // Braços sobem no tranco e se abrem na queda.
        float bracos = -60f * tRecuo * (1f - tCede) - 100f * queda;
        Girar(bracoEsq, direita, bracos);
        Girar(bracoDir, direita, bracos * 0.85f);
        Girar(cabeca, direita, 25f * queda);

        // Corpo inteiro: afunda e tomba de costas em volta dos pés.
        float afunda = altura * buckleDrop * tCede * (1f - queda);
        float angulo = -(fallAngle * queda - quique);
        Quaternion giro = Quaternion.AngleAxis(angulo, direita);
        Vector3 relativo = quadril.position - pivo + Vector3.down * afunda;
        // Ergue um pouco no fim para o corpo deitar sobre o chão, não dentro dele.
        Vector3 ergue = Vector3.up * (altura * 0.08f * queda);
        quadril.SetPositionAndRotation(pivo + giro * relativo + ergue, giro * quadril.rotation);
    }

    private void Girar(Transform osso, Vector3 eixo, float angulo)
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

    // Morto não anda, não ataca, não mira e não interage.
    private void DesligarControles()
    {
        desligados.Clear();
        foreach (Behaviour b in root.GetComponentsInChildren<Behaviour>(true))
        {
            if (b.enabled && (b is PlayerMovement || b is PlayerCombat || b is PlayerAimCombat || b is BipAttackAnimation))
            {
                b.enabled = false;
                desligados.Add(b);
            }
        }

        BipAttackAnimation ataque = root.GetComponentInChildren<BipAttackAnimation>(true);
        if (ataque != null)
        {
            ataque.Stop();
        }
    }

    private void ReligarControles()
    {
        foreach (Behaviour b in desligados)
        {
            if (b != null)
            {
                b.enabled = true;
            }
        }

        desligados.Clear();
    }

    // Parâmetros de velocidade em 0: o Animator vai para a pose parada em vez de
    // continuar correndo por baixo da queda.
    private void ZerarLocomocao()
    {
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            return;
        }

        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.type == AnimatorControllerParameterType.Float)
            {
                animator.SetFloat(p.nameHash, 0f);
            }
            else if (p.type == AnimatorControllerParameterType.Bool)
            {
                animator.SetBool(p.nameHash, false);
            }
        }
    }

    private float MedirAltura(out float pe)
    {
        pe = root.position.y;
        bool achou = false;
        Bounds b = default;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (!(r is SkinnedMeshRenderer || r is MeshRenderer) || r.GetComponentInParent<Canvas>() != null)
            {
                continue;
            }

            if (!achou)
            {
                b = r.bounds;
                achou = true;
            }
            else
            {
                b.Encapsulate(r.bounds);
            }
        }

        if (!achou)
        {
            return 1.2f;
        }

        pe = b.min.y;
        return Mathf.Clamp(b.size.y, 0.4f, 4f);
    }
}
