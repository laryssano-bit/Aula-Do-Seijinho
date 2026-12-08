using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Morte do Bip em ragdoll. Na hora da morte, monta corpos rígidos, colisores
// e juntas nos ossos do esqueleto humanoide (quadril, peito, cabeça, braços e
// pernas), desliga o Animator e deixa a física derrubar o modelo. No respawn,
// desmonta tudo e devolve a pose e os controles.
//
// Os componentes só existem enquanto o Bip está morto, então não atrapalham o
// CharacterController nem os golpes enquanto ele está vivo.
public class BipRagdoll : MonoBehaviour
{
    [Tooltip("Tempo caído antes de voltar ao início.")]
    public float lieTime = 3f;
    [Tooltip("Massa total do ragdoll (kg).")]
    public float totalMass = 20f;
    [Tooltip("Empurrão para trás no momento da morte (m/s).")]
    public float knockback = 2f;

    private struct Parte
    {
        public HumanBodyBones osso;
        public HumanBodyBones pai;   // LastBone = sem pai (quadril)
        public HumanBodyBones ponta; // até onde vai o colisor
        public float massa;          // fração da massa total
        public float raio;           // fração do comprimento
    }

    private static readonly Parte[] Partes =
    {
        new Parte { osso = HumanBodyBones.Hips, pai = HumanBodyBones.LastBone, ponta = HumanBodyBones.Spine, massa = 0.18f, raio = 0.9f },
        new Parte { osso = HumanBodyBones.Chest, pai = HumanBodyBones.Hips, ponta = HumanBodyBones.Neck, massa = 0.2f, raio = 0.7f },
        new Parte { osso = HumanBodyBones.Head, pai = HumanBodyBones.Chest, ponta = HumanBodyBones.LastBone, massa = 0.14f, raio = 0f },
        new Parte { osso = HumanBodyBones.LeftUpperArm, pai = HumanBodyBones.Chest, ponta = HumanBodyBones.LeftLowerArm, massa = 0.05f, raio = 0.25f },
        new Parte { osso = HumanBodyBones.LeftLowerArm, pai = HumanBodyBones.LeftUpperArm, ponta = HumanBodyBones.LeftHand, massa = 0.04f, raio = 0.25f },
        new Parte { osso = HumanBodyBones.RightUpperArm, pai = HumanBodyBones.Chest, ponta = HumanBodyBones.RightLowerArm, massa = 0.05f, raio = 0.25f },
        new Parte { osso = HumanBodyBones.RightLowerArm, pai = HumanBodyBones.RightUpperArm, ponta = HumanBodyBones.RightHand, massa = 0.04f, raio = 0.25f },
        new Parte { osso = HumanBodyBones.LeftUpperLeg, pai = HumanBodyBones.Hips, ponta = HumanBodyBones.LeftLowerLeg, massa = 0.08f, raio = 0.25f },
        new Parte { osso = HumanBodyBones.LeftLowerLeg, pai = HumanBodyBones.LeftUpperLeg, ponta = HumanBodyBones.LeftFoot, massa = 0.06f, raio = 0.22f },
        new Parte { osso = HumanBodyBones.RightUpperLeg, pai = HumanBodyBones.Hips, ponta = HumanBodyBones.RightLowerLeg, massa = 0.08f, raio = 0.25f },
        new Parte { osso = HumanBodyBones.RightLowerLeg, pai = HumanBodyBones.RightUpperLeg, ponta = HumanBodyBones.RightFoot, massa = 0.06f, raio = 0.22f },
    };

    private Transform root;
    private Animator animator;
    private readonly List<Component> criados = new List<Component>();
    private readonly List<Behaviour> desligados = new List<Behaviour>();
    private readonly Dictionary<Transform, (Vector3 pos, Quaternion rot)> pose =
        new Dictionary<Transform, (Vector3, Quaternion)>();
    private bool animatorLigado;

    public bool Playing { get; private set; }

    private void Awake()
    {
        root = BipLocator.FindRoot(transform);
        if (root == null)
        {
            root = transform;
        }

        animator = root.GetComponentInChildren<Animator>(true);
        if (animator == null || !animator.isHuman)
        {
            Debug.LogWarning("BipRagdoll: o Bip precisa de um Animator com rig Humanoid para virar ragdoll.", this);
        }
    }

    // Liga o ragdoll, espera o Bip ficar caído e termina (ainda caído).
    public IEnumerator Play()
    {
        if (Playing || animator == null || !animator.isHuman)
        {
            yield break;
        }

        Playing = true;
        Vector3 velocidade = VelocidadeAtual();
        GuardarPose();
        DesligarControles();
        animatorLigado = animator.enabled;
        animator.enabled = false;

        Montar(velocidade - root.forward * knockback);
        yield return new WaitForSeconds(lieTime);
    }

    // Desmonta o ragdoll, devolve a pose original, o Animator e os controles.
    public void Restaurar()
    {
        if (!Playing)
        {
            return;
        }

        Desmontar();
        foreach (var item in pose)
        {
            if (item.Key != null)
            {
                item.Key.localPosition = item.Value.pos;
                item.Key.localRotation = item.Value.rot;
            }
        }

        pose.Clear();
        if (animator != null)
        {
            animator.enabled = animatorLigado;
        }

        foreach (Behaviour b in desligados)
        {
            if (b != null)
            {
                b.enabled = true;
            }
        }

        desligados.Clear();
        Playing = false;
    }

    private void OnDisable()
    {
        Restaurar();
    }

    private void Montar(Vector3 velocidadeInicial)
    {
        var corpos = new Dictionary<HumanBodyBones, Rigidbody>();
        var colisores = new List<Collider>();
        float altura = AlturaDoBip();

        // 1. Corpos rígidos e colisores.
        foreach (Parte parte in Partes)
        {
            Transform osso = Osso(parte.osso);
            if (osso == null)
            {
                continue;
            }

            Rigidbody rb = osso.gameObject.AddComponent<Rigidbody>();
            rb.mass = Mathf.Max(0.1f, totalMass * parte.massa);
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.solverIterations = 12;
            rb.linearVelocity = velocidadeInicial;
            criados.Add(rb);
            corpos[parte.osso] = rb;

            Collider col = CriarColisor(osso, parte, altura);
            if (col != null)
            {
                criados.Add(col);
                colisores.Add(col);
            }
        }

        // 2. Juntas ligando cada parte ao pai.
        foreach (Parte parte in Partes)
        {
            if (parte.pai == HumanBodyBones.LastBone ||
                !corpos.TryGetValue(parte.osso, out Rigidbody rb) ||
                !corpos.TryGetValue(parte.pai, out Rigidbody pai))
            {
                continue;
            }

            CharacterJoint junta = rb.gameObject.AddComponent<CharacterJoint>();
            junta.connectedBody = pai;
            junta.enablePreprocessing = false;
            junta.lowTwistLimit = new SoftJointLimit { limit = -30f };
            junta.highTwistLimit = new SoftJointLimit { limit = 30f };
            junta.swing1Limit = new SoftJointLimit { limit = 40f };
            junta.swing2Limit = new SoftJointLimit { limit = 40f };
            criados.Insert(0, junta); // juntas saem antes dos corpos
        }

        // 3. O ragdoll não colide com o resto do próprio Bip
        //    (CharacterController, hitbox etc.).
        foreach (Collider proprio in root.GetComponentsInChildren<Collider>(true))
        {
            if (colisores.Contains(proprio))
            {
                continue;
            }

            foreach (Collider col in colisores)
            {
                Physics.IgnoreCollision(col, proprio, true);
            }
        }
    }

    private Collider CriarColisor(Transform osso, Parte parte, float altura)
    {
        // Cabeça: esfera (o Bip é chibi, cabeça grande).
        if (parte.ponta == HumanBodyBones.LastBone)
        {
            SphereCollider esfera = osso.gameObject.AddComponent<SphereCollider>();
            float raioMundo = altura * 0.16f;
            esfera.radius = raioMundo / EscalaDe(osso);
            esfera.center = osso.InverseTransformPoint(osso.position + root.up * raioMundo) ;
            return esfera;
        }

        Transform ponta = Osso(parte.ponta);
        if (ponta == null && parte.osso == HumanBodyBones.Chest)
        {
            ponta = Osso(HumanBodyBones.Head);
        }

        if (ponta == null)
        {
            return null;
        }

        // Cápsula ao longo do osso, no eixo local mais alinhado com a ponta.
        Vector3 local = osso.InverseTransformPoint(ponta.position);
        float comprimento = local.magnitude;
        if (comprimento < 0.0001f)
        {
            return null;
        }

        int eixo = 0;
        Vector3 abs = new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z));
        if (abs.y > abs.x && abs.y >= abs.z) eixo = 1;
        else if (abs.z > abs.x && abs.z > abs.y) eixo = 2;

        CapsuleCollider capsula = osso.gameObject.AddComponent<CapsuleCollider>();
        capsula.direction = eixo;
        capsula.center = local * 0.5f;
        capsula.radius = comprimento * parte.raio * 0.5f;
        capsula.height = comprimento + capsula.radius;
        return capsula;
    }

    private void Desmontar()
    {
        foreach (Component c in criados)
        {
            if (c is Rigidbody rb)
            {
                rb.isKinematic = true;
            }
        }

        // Juntas primeiro (estão no começo da lista), depois colisores e corpos.
        foreach (Component c in criados)
        {
            if (c != null)
            {
                DestroyImmediate(c);
            }
        }

        criados.Clear();
    }

    private void GuardarPose()
    {
        pose.Clear();
        foreach (Transform t in animator.GetComponentsInChildren<Transform>(true))
        {
            pose[t] = (t.localPosition, t.localRotation);
        }
    }

    private void DesligarControles()
    {
        desligados.Clear();
        Desligar<PlayerMovement>();
        Desligar<PlayerCombat>();
        Desligar<PlayerAimCombat>();
    }

    private void Desligar<T>() where T : Behaviour
    {
        foreach (T b in root.GetComponentsInChildren<T>(true))
        {
            if (b.enabled)
            {
                b.enabled = false;
                desligados.Add(b);
            }
        }
    }

    private Transform Osso(HumanBodyBones osso)
    {
        Transform t = animator.GetBoneTransform(osso);
        if (t == null && osso == HumanBodyBones.Chest)
        {
            t = animator.GetBoneTransform(HumanBodyBones.Spine);
        }

        return t;
    }

    private Vector3 VelocidadeAtual()
    {
        CharacterController cc = root.GetComponent<CharacterController>();
        return cc != null ? cc.velocity : Vector3.zero;
    }

    private float AlturaDoBip()
    {
        Transform cabeca = Osso(HumanBodyBones.Head);
        if (cabeca != null)
        {
            return Mathf.Max(0.3f, (cabeca.position.y - root.position.y) * 1.25f);
        }

        CharacterController cc = root.GetComponent<CharacterController>();
        return cc != null ? cc.height * root.lossyScale.y : 1.7f;
    }

    private static float EscalaDe(Transform t)
    {
        Vector3 s = t.lossyScale;
        return Mathf.Max(0.0001f, Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)));
    }
}
