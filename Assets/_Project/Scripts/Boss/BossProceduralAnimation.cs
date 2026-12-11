using UnityEngine;
using UnityEngine.AI;

// Animações procedurais do Imperador Rubro. O FBX dele só tem o clipe
// Running e nenhum Animator Controller, então os ossos do rig são girados
// por código: respiração parado, passada ao andar e uma animação para cada
// gatilho do BossController (Awaken, Roar, Slam, Summon, Stunned, Death).
//
// Convenções (eixos do próprio chefe):
// - braço/perna "pitch": 0 = pendurado para baixo, 90 = à frente, 180 = acima da cabeça;
// - braço "spread": abre o braço para o lado (0 = junto ao corpo, 90 = em T);
// - tronco "lean": + inclina para a frente; "twist": gira no eixo vertical;
// - corpo "drop": abaixa o corpo (m); "tilt": + tomba para a frente, − para trás.
public class BossProceduralAnimation : MonoBehaviour
{
    [System.Serializable]
    public struct Pose
    {
        public float spineLean, spineTwist, headPitch;
        public float armPitchR, armPitchL, armSpreadR, armSpreadL;
        public float legPitchR, legPitchL;
        public float bodyDrop, bodyTilt, shake;

        public static Pose operator +(Pose a, Pose b)
        {
            return new Pose
            {
                spineLean = a.spineLean + b.spineLean,
                spineTwist = a.spineTwist + b.spineTwist,
                headPitch = a.headPitch + b.headPitch,
                armPitchR = a.armPitchR + b.armPitchR,
                armPitchL = a.armPitchL + b.armPitchL,
                armSpreadR = a.armSpreadR + b.armSpreadR,
                armSpreadL = a.armSpreadL + b.armSpreadL,
                legPitchR = a.legPitchR + b.legPitchR,
                legPitchL = a.legPitchL + b.legPitchL,
                bodyDrop = a.bodyDrop + b.bodyDrop,
                bodyTilt = a.bodyTilt + b.bodyTilt,
                shake = a.shake + b.shake
            };
        }

        public static Pose Lerp(Pose a, Pose b, float t)
        {
            return new Pose
            {
                spineLean = Mathf.Lerp(a.spineLean, b.spineLean, t),
                spineTwist = Mathf.Lerp(a.spineTwist, b.spineTwist, t),
                headPitch = Mathf.Lerp(a.headPitch, b.headPitch, t),
                armPitchR = Mathf.Lerp(a.armPitchR, b.armPitchR, t),
                armPitchL = Mathf.Lerp(a.armPitchL, b.armPitchL, t),
                armSpreadR = Mathf.Lerp(a.armSpreadR, b.armSpreadR, t),
                armSpreadL = Mathf.Lerp(a.armSpreadL, b.armSpreadL, t),
                legPitchR = Mathf.Lerp(a.legPitchR, b.legPitchR, t),
                legPitchL = Mathf.Lerp(a.legPitchL, b.legPitchL, t),
                bodyDrop = Mathf.Lerp(a.bodyDrop, b.bodyDrop, t),
                bodyTilt = Mathf.Lerp(a.bodyTilt, b.bodyTilt, t),
                shake = Mathf.Lerp(a.shake, b.shake, t)
            };
        }
    }

    private struct Key
    {
        public float time;
        public Pose pose;

        public Key(float time, Pose pose)
        {
            this.time = time;
            this.pose = pose;
        }
    }

    private sealed class Clip
    {
        public readonly Key[] keys;
        public readonly bool hold;

        public Clip(bool hold, params Key[] keys)
        {
            this.hold = hold;
            this.keys = keys;
        }

        public float Length => keys[keys.Length - 1].time;

        public Pose Sample(float t)
        {
            if (t <= keys[0].time)
            {
                return keys[0].pose;
            }

            for (int i = 1; i < keys.Length; i++)
            {
                if (t <= keys[i].time)
                {
                    float span = Mathf.Max(0.0001f, keys[i].time - keys[i - 1].time);
                    float x = Mathf.Clamp01((t - keys[i - 1].time) / span);
                    return Pose.Lerp(keys[i - 1].pose, keys[i].pose, x * x * (3f - 2f * x));
                }
            }

            return keys[keys.Length - 1].pose;
        }
    }

    [Header("Pose de repouso")]
    [Tooltip("Quanto baixar os braços a partir da pose do modelo (90 para pose em T, ~45 para pose em A). " +
             "Só vale quando nenhum Animator Controller está animando o chefe.")]
    public float armsRestDown = 75f;

    [Header("Locomoção")]
    public float stepsPerSecond = 1.6f;
    public float legSwing = 28f;
    public float armSwing = 18f;
    public float breathing = 2.5f;

    private Transform spine, head, upperArmR, upperArmL, upperLegR, upperLegL, visualRoot;
    private Quaternion spineRest, headRest, armRRest, armLRest, legRRest, legLRest, visualRotRest;
    private Vector3 visualPosRest;
    private Animator animator;
    private NavMeshAgent agent;
    private Clip currentClip;
    private float clipStartedAt;
    // Relógio próprio das animações: anda "speed" vezes mais rápido (modo final do chefe).
    private float relogio;
    [Tooltip("Velocidade das animações (o BossController põe 2 no modo final).")]
    public float speed = 1f;
    private float walkPhase;
    private float walkWeight;

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>(true);
        agent = GetComponent<NavMeshAgent>();
        spine = Osso("Spine");
        head = Osso("Head");
        upperArmR = Osso("RightUpperArm");
        upperArmL = Osso("LeftUpperArm");
        upperLegR = Osso("RightUpperLeg");
        upperLegL = Osso("LeftUpperLeg");
        visualRoot = EncontrarVisual();

        if (spine != null) spineRest = spine.localRotation;
        if (head != null) headRest = head.localRotation;
        if (upperArmR != null) armRRest = upperArmR.localRotation;
        if (upperArmL != null) armLRest = upperArmL.localRotation;
        if (upperLegR != null) legRRest = upperLegR.localRotation;
        if (upperLegL != null) legLRest = upperLegL.localRotation;
        if (visualRoot != null)
        {
            visualPosRest = visualRoot.localPosition;
            visualRotRest = visualRoot.localRotation;
        }

        if (spine == null || upperArmR == null || upperArmL == null)
        {
            Debug.LogWarning($"{name}: não encontrei todos os ossos (Spine, RightUpperArm, LeftUpperArm); " +
                             "parte das animações não vai aparecer.", this);
        }
    }

    // Toca a animação do gatilho; nomes desconhecidos são ignorados.
    public void Play(string trigger)
    {
        Clip clip = CriarClip(trigger);
        if (clip == null)
        {
            return;
        }

        currentClip = clip;
        clipStartedAt = relogio;
    }

    private void LateUpdate()
    {
        relogio += Time.deltaTime * Mathf.Max(0.01f, speed);

        // Só conta como animado se o Animator estiver tocando um clipe de
        // verdade: os estados vazios do Boss.controller não mexem nos ossos.
        bool animado = animator != null && animator.enabled && animator.runtimeAnimatorController != null &&
                       animator.GetCurrentAnimatorClipInfoCount(0) > 0;
        if (!animado)
        {
            RestaurarPose();
        }

        Pose pose = Locomocao(animado);
        if (currentClip != null)
        {
            float t = relogio - clipStartedAt;
            if (t > currentClip.Length && !currentClip.hold)
            {
                currentClip = null;
            }
            else
            {
                pose += currentClip.Sample(t);
            }
        }

        Aplicar(pose, animado);
    }

    private Pose Locomocao(bool animado)
    {
        float velocidade = 0f;
        if (agent != null && agent.enabled && agent.speed > 0.01f)
        {
            Vector3 v = agent.velocity;
            v.y = 0f;
            velocidade = Mathf.Clamp01(v.magnitude / agent.speed);
        }

        bool acaoParada = currentClip != null && (currentClip.hold || relogio - clipStartedAt <= currentClip.Length);
        float alvo = acaoParada ? 0f : velocidade;
        walkWeight = Mathf.MoveTowards(walkWeight, alvo, Time.deltaTime * 4f);
        walkPhase += Time.deltaTime * speed * stepsPerSecond * Mathf.PI * 2f * Mathf.Max(0.3f, velocidade);

        float s = Mathf.Sin(walkPhase);
        float respira = Mathf.Sin(Time.time * 1.4f) * breathing * (1f - walkWeight);
        Pose p = new Pose
        {
            spineLean = respira + walkWeight * 6f,
            spineTwist = s * 4f * walkWeight,
            headPitch = -respira * 0.5f,
            legPitchR = s * legSwing * walkWeight,
            legPitchL = -s * legSwing * walkWeight,
            armPitchR = -s * armSwing * walkWeight,
            armPitchL = s * armSwing * walkWeight,
            bodyDrop = Mathf.Abs(Mathf.Cos(walkPhase)) * 0.06f * walkWeight
        };

        // Com o modelo parado na pose de referência, abaixa os braços até o corpo.
        if (!animado)
        {
            p.armSpreadR -= armsRestDown;
            p.armSpreadL -= armsRestDown;
        }

        return p;
    }

    private void Aplicar(Pose p, bool animado)
    {
        Vector3 up = transform.up;
        Vector3 right = transform.right;
        Vector3 forward = transform.forward;
        float tremor = Mathf.Sin(Time.time * 38f) * p.shake;

        if (visualRoot != null)
        {
            visualRoot.localRotation = visualRotRest;
            visualRoot.localPosition = visualPosRest;
            if (Mathf.Abs(p.bodyTilt) > 0.01f)
            {
                visualRoot.rotation = Quaternion.AngleAxis(p.bodyTilt, right) * visualRoot.rotation;
            }

            // Em unidades locais do chefe: acompanha a escala do modelo.
            visualRoot.localPosition += Vector3.down * p.bodyDrop;
        }

        if (spine != null)
        {
            spine.rotation =
                Quaternion.AngleAxis(p.spineTwist + tremor, up) *
                Quaternion.AngleAxis(p.spineLean, right) *
                spine.rotation;
        }

        if (head != null)
        {
            head.rotation = Quaternion.AngleAxis(p.headPitch - tremor * 0.5f, right) * head.rotation;
        }

        // spread gira no eixo da frente (o braço direito sobe com ângulo positivo,
        // o esquerdo com negativo); pitch gira no eixo da direita (negativo leva
        // um braço pendurado para a frente).
        if (upperArmR != null)
        {
            upperArmR.rotation =
                Quaternion.AngleAxis(-p.armPitchR, right) *
                Quaternion.AngleAxis(p.armSpreadR, forward) *
                upperArmR.rotation;
        }

        if (upperArmL != null)
        {
            upperArmL.rotation =
                Quaternion.AngleAxis(-p.armPitchL, right) *
                Quaternion.AngleAxis(-p.armSpreadL, forward) *
                upperArmL.rotation;
        }

        if (upperLegR != null)
        {
            upperLegR.rotation = Quaternion.AngleAxis(-p.legPitchR, right) * upperLegR.rotation;
        }

        if (upperLegL != null)
        {
            upperLegL.rotation = Quaternion.AngleAxis(-p.legPitchL, right) * upperLegL.rotation;
        }
    }

    private void RestaurarPose()
    {
        if (spine != null) spine.localRotation = spineRest;
        if (head != null) head.localRotation = headRest;
        if (upperArmR != null) upperArmR.localRotation = armRRest;
        if (upperArmL != null) upperArmL.localRotation = armLRest;
        if (upperLegR != null) upperLegR.localRotation = legRRest;
        if (upperLegL != null) upperLegL.localRotation = legLRest;
    }

    // Poses em relação à locomoção (0 = sem mudança). Durações casam com os
    // estados do BossController: Awaken 2 s, Roar 2 s, Slam 1,2 s,
    // Summon 1,5 s, Stunned 1 s; Death fica na pose final.
    private static Clip CriarClip(string trigger)
    {
        Pose zero = default;
        switch (trigger)
        {
            case "Awaken":
                return new Clip(false,
                    new Key(0f, new Pose { bodyDrop = 0.45f, spineLean = 40f, headPitch = 35f }),
                    new Key(0.6f, new Pose { bodyDrop = 0.45f, spineLean = 40f, headPitch = 35f }),
                    new Key(1.3f, new Pose { bodyDrop = 0.05f, spineLean = -12f, headPitch = -20f, armSpreadR = 55f, armSpreadL = 55f }),
                    new Key(1.6f, new Pose { spineLean = -12f, headPitch = -20f, armSpreadR = 60f, armSpreadL = 60f, shake = 1.5f }),
                    new Key(2f, zero));

            case "Roar":
                Pose rugido = new Pose
                {
                    spineLean = -22f, headPitch = -28f,
                    armSpreadR = 70f, armSpreadL = 70f, armPitchR = 25f, armPitchL = 25f,
                    shake = 3f
                };
                return new Clip(false,
                    new Key(0f, zero),
                    new Key(0.35f, rugido),
                    new Key(1.6f, rugido),
                    new Key(2f, zero));

            case "Slam":
                return new Clip(false,
                    new Key(0f, zero),
                    new Key(0.45f, new Pose { spineLean = -15f, headPitch = -10f, armPitchR = 170f, armPitchL = 170f }),
                    new Key(0.6f, new Pose { spineLean = 35f, headPitch = 15f, armPitchR = 70f, armPitchL = 70f, bodyDrop = 0.3f }),
                    new Key(0.85f, new Pose { spineLean = 35f, headPitch = 15f, armPitchR = 60f, armPitchL = 60f, bodyDrop = 0.3f, shake = 2f }),
                    new Key(1.2f, zero));

            case "Summon":
                Pose invocar = new Pose
                {
                    spineLean = -10f, headPitch = -15f,
                    armPitchR = 120f, armPitchL = 120f, armSpreadR = 25f, armSpreadL = 25f,
                    shake = 1.5f
                };
                return new Clip(false,
                    new Key(0f, zero),
                    new Key(0.5f, invocar),
                    new Key(1.1f, invocar),
                    new Key(1.5f, zero));

            case "Stunned":
                Pose tonto = new Pose
                {
                    spineLean = 25f, headPitch = 30f, bodyDrop = 0.15f,
                    armSpreadR = 15f, armSpreadL = 15f, shake = 6f
                };
                return new Clip(false,
                    new Key(0f, zero),
                    new Key(0.15f, tonto),
                    new Key(2.6f, tonto),
                    new Key(3f, zero));

            // Golpe de escudo: recua o escudo e treme (aviso), impacto em 1 s, volta em 1,8 s.
            case "Strike":
                Pose recuo = new Pose { spineTwist = -30f, spineLean = -5f, armPitchL = 60f, armSpreadL = 40f, armPitchR = 30f };
                return new Clip(false,
                    new Key(0f, zero),
                    new Key(0.5f, recuo),
                    new Key(0.85f, recuo + new Pose { spineTwist = -5f, shake = 1.5f }),
                    new Key(1f, new Pose { spineTwist = 25f, spineLean = 20f, armPitchL = 95f, armSpreadL = 10f, armPitchR = 20f, bodyDrop = 0.1f }),
                    new Key(1.3f, new Pose { spineTwist = 25f, spineLean = 20f, armPitchL = 95f, armSpreadL = 10f, bodyDrop = 0.1f, shake = 1.5f }),
                    new Key(1.8f, zero));

            // Investida: 1 s agachado mirando (aviso), 0,8 s em disparada.
            case "Charge":
                Pose mirar = new Pose { spineLean = 25f, headPitch = -20f, bodyDrop = 0.2f, armPitchR = -20f, armPitchL = -20f, shake = 1f };
                Pose correr = new Pose { spineLean = 40f, headPitch = -30f, bodyDrop = 0.1f, armPitchR = -35f, armPitchL = -35f, legPitchR = 25f, legPitchL = -15f };
                return new Clip(false,
                    new Key(0f, zero),
                    new Key(0.3f, mirar),
                    new Key(1f, mirar),
                    new Key(1.1f, correr),
                    new Key(1.8f, correr));

            // Recuperação: ofegante e curvado; é a janela para atordoar.
            case "Recover":
                Pose cansado = new Pose { spineLean = 30f, headPitch = 20f, bodyDrop = 0.12f, armPitchR = 15f, armPitchL = 15f };
                return new Clip(false,
                    new Key(0f, cansado),
                    new Key(0.4f, cansado + new Pose { spineLean = 6f }),
                    new Key(0.8f, cansado),
                    new Key(1.2f, cansado + new Pose { spineLean = 6f }),
                    new Key(1.5f, zero));

            case "Death":
                return new Clip(true,
                    new Key(0f, zero),
                    new Key(0.5f, new Pose { bodyDrop = 0.35f, spineLean = 30f, headPitch = 30f, armSpreadR = 20f, armSpreadL = 20f }),
                    new Key(0.9f, new Pose { bodyDrop = 0.35f, spineLean = 30f, headPitch = 30f, armSpreadR = 20f, armSpreadL = 20f, shake = 3f }),
                    new Key(1.7f, new Pose { bodyTilt = -85f, spineLean = -10f, headPitch = -20f, armSpreadR = 80f, armSpreadL = 80f }));

            default:
                return null;
        }
    }

    private Transform Osso(string nome)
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

    // Filho direto que contém a malha: é ele que abaixa e tomba.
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
