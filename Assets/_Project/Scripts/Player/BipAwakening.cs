using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Cutscene do Bip despertando, logo depois de JOGAR (e das imagens de abertura):
//  1) sentado no chão, desligado e escuro; a luz do rosto falha e acende;
//  2) levanta a cabeça e olha para os dois lados;
//  3) recolhe as pernas, fica de pé e se espreguiça;
//  4) a câmera dá a volta até o ombro e o jogador assume.
// A pose é feita por código sobre o esqueleto Humanoid, no LateUpdate (como a
// animação de morte). Clique / Enter / Espaço / A pula.
// Só toca quando o MainMenu pede (Pedir): CONTINUAR e Game Over não passam aqui.
[DefaultExecutionOrder(10000)]
public class BipAwakening : MonoBehaviour
{
    [Header("Tempo (s)")]
    public float fadeInTime = 1.6f;
    public float powerOnTime = 1.6f;
    public float raiseHeadTime = 1.3f;
    public float lookTime = 2.2f;
    public float gatherTime = 0.9f;
    public float standTime = 1.1f;
    public float stretchTime = 1.3f;
    public float returnTime = 1.5f;

    [Header("Pose")]
    [Tooltip("Altura do quadril acima do chão com o Bip sentado, em fração da altura do quadril em pé.")]
    [Range(0.1f, 1f)] public float seatedHipHeight = 0.45f;

    [Header("Luz do rosto")]
    public Color lightColor = new Color(0.3f, 0.88f, 1f);
    public float lightIntensity = 3f;
    public float lightRange = 4f;
    [Tooltip("Quanto o Bip escurece desligado (0 = preto, 1 = normal).")]
    [Range(0f, 1f)] public float offBrightness = 0.3f;

    public static bool Playing { get; private set; }

    private static bool pedido;

    // Ângulos (graus) somados à pose parada do Animator.
    private struct Pose
    {
        public float coxa, canela, pe, coluna, cabeca, bracos;

        public Pose(float coxa, float canela, float pe, float coluna, float cabeca, float bracos)
        {
            this.coxa = coxa;
            this.canela = canela;
            this.pe = pe;
            this.coluna = coluna;
            this.cabeca = cabeca;
            this.bracos = bracos;
        }

        public static Pose Entre(Pose a, Pose b, float k)
        {
            return new Pose(
                Mathf.Lerp(a.coxa, b.coxa, k), Mathf.Lerp(a.canela, b.canela, k), Mathf.Lerp(a.pe, b.pe, k),
                Mathf.Lerp(a.coluna, b.coluna, k), Mathf.Lerp(a.cabeca, b.cabeca, k), Mathf.Lerp(a.bracos, b.bracos, k));
        }
    }

    private static readonly Pose Desligado = new Pose(-82f, 14f, 0f, 26f, 34f, -48f);
    private static readonly Pose Sentado = new Pose(-82f, 18f, 0f, 6f, -8f, -35f);
    private static readonly Pose Agachado = new Pose(-112f, 126f, -14f, 30f, -18f, -70f);
    private static readonly Pose EmPe = new Pose(0f, 0f, 0f, 0f, 0f, 0f);
    private static readonly Pose Espreguica = new Pose(0f, 0f, 0f, -12f, -14f, -150f);

    private Transform bip;
    private Animator animator;
    private Transform quadril, coluna, cabeca, bracoEsq, bracoDir;
    private Transform coxaEsq, coxaDir, canelaEsq, canelaDir, peEsq, peDir;
    private bool temEsqueleto;
    private Pose pose = Desligado;
    private float giroDaCabeca;
    private float altura = 1.5f;
    private float chao;

    private Camera cam;
    private PlayerCameraFollow follow;
    private bool controlando;
    private Vector3 camPos;
    private Quaternion camRot = Quaternion.identity;

    private readonly List<Behaviour> desligados = new List<Behaviour>();
    private readonly List<Canvas> hudEscondido = new List<Canvas>();
    private Health vida;
    private bool eraInvulneravel;
    private Light luz;
    private float energia; // 0 = desligado, 1 = ligado
    private readonly List<Renderer> malhas = new List<Renderer>();
    private MaterialPropertyBlock bloco;

    private Canvas canvas;
    private Image preto;
    private Text dica;
    private RectTransform barraCima, barraBaixo;
    private bool pular;
    private bool encerrado;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Zerar()
    {
        pedido = false;
        Playing = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    // Chamado pelo botão JOGAR antes de carregar a cena do jogo.
    public static void Pedir()
    {
        pedido = true;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        Playing = false;
        if (!pedido)
        {
            return;
        }

        pedido = false;
        if (BipLocator.FindRoot() != null)
        {
            new GameObject("Despertar_Bip").AddComponent<BipAwakening>();
        }
    }

    private void Awake()
    {
        Playing = true;
        MontarTela(); // já preta: o primeiro quadro do jogo não aparece
    }

    // No Start (depois do Start dos outros scripts) para não atrapalhar quem
    // procura o PlayerMovement ligado ao iniciar.
    private void Start()
    {
        bip = BipLocator.FindRoot();
        cam = Camera.main;
        if (bip == null || cam == null)
        {
            Encerrar();
            return;
        }

        PrepararEsqueleto();
        if (!temEsqueleto)
        {
            Debug.LogWarning("BipAwakening: o Bip precisa de um Animator Humanoid; o despertar foi pulado.", this);
            Encerrar();
            return;
        }

        TravarBip();
        MedirBip();
        CriarLuz();
        DesligarCameraDoJogo();
        StartCoroutine(Cena());
    }

    private IEnumerator Cena()
    {
        // Um instante no preto: o Animator assenta na pose parada e o HUD termina de nascer.
        PlanoDeFrente(0f);
        for (float t = 0f; t < 0.35f; t += Time.deltaTime)
        {
            EsconderHud();
            yield return null;
        }

        yield return Passo(fadeInTime, k =>
        {
            preto.color = new Color(0f, 0f, 0f, 1f - k);
            PlanoDeFrente(k * 0.25f);
        });

        // Liga: a luz falha algumas vezes antes de firmar, com um tranco na cabeça.
        yield return Passo(powerOnTime, k =>
        {
            float falha = Mathf.PerlinNoise(Time.time * 14f, 0.5f) > Mathf.Lerp(0.7f, 0.2f, k) ? 1f : 0.1f;
            energia = k > 0.85f ? Mathf.Lerp(energia, 1f, 0.3f) : falha * Mathf.Lerp(0.35f, 0.9f, k);
            pose.cabeca = Desligado.cabeca - 5f * energia * Mathf.Sin(k * Mathf.PI);
            PlanoDeFrente(0.25f + k * 0.25f);
        });

        Pose inicio = pose;
        yield return Passo(raiseHeadTime, k =>
        {
            energia = 1f;
            pose = Pose.Entre(inicio, Sentado, Suave(k));
            PlanoDeFrente(0.5f + k * 0.2f);
        });

        // Olha para um lado, para o outro e volta.
        yield return Passo(lookTime, k =>
        {
            giroDaCabeca = 38f * Mathf.Sin(Suave(k) * Mathf.PI * 2f);
            PlanoDeFrente(0.7f + k * 0.3f);
        });

        // Recolhe as pernas e se levanta; a câmera recua junto.
        yield return Passo(gatherTime, k =>
        {
            pose = Pose.Entre(Sentado, Agachado, Suave(k));
            PlanoAberto(Suave(k) * 0.4f);
        });
        yield return Passo(standTime, k =>
        {
            pose = Pose.Entre(Agachado, EmPe, Suave(k));
            PlanoAberto(0.4f + Suave(k) * 0.6f);
        });

        yield return Passo(stretchTime, k =>
        {
            pose = Pose.Entre(EmPe, Espreguica, Mathf.Sin(Suave(k) * Mathf.PI));
            PlanoAberto(1f);
        });

        if (!pular)
        {
            yield return VoltarAoOmbro();
        }

        if (pular)
        {
            // Pulou: escurece de onde estava, devolve o jogo e clareia.
            float de = preto.color.a;
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                preto.color = new Color(0f, 0f, 0f, Mathf.Lerp(de, 1f, t / 0.25f));
                yield return null;
            }

            preto.color = Color.black;
            AnimarBarras(0f);
        }

        dica.enabled = false;
        Encerrar();
        for (float a = preto.color.a; a > 0f; a -= Time.deltaTime / 0.4f)
        {
            preto.color = new Color(0f, 0f, 0f, a);
            yield return null;
        }

        Destroy(gameObject);
    }

    // Roda "acao" com k de 0 a 1; pular termina todos os passos na hora.
    private IEnumerator Passo(float duracao, System.Action<float> acao)
    {
        for (float t = 0f; t < duracao && !pular; t += Time.deltaTime)
        {
            acao(t / duracao);
            yield return null;
        }

        if (!pular)
        {
            acao(1f);
        }
    }

    // ---------- Câmera ----------

    // Perto e baixa, de frente para o rosto; k aproxima devagar.
    private void PlanoDeFrente(float k)
    {
        Vector3 alvo = bip.position + Vector3.up * (altura * 0.42f);
        Olhar(alvo, 24f, altura * Mathf.Lerp(1.95f, 1.5f, k), altura * Mathf.Lerp(0.3f, 0.42f, k));
    }

    // Recua e sobe enquanto o Bip se levanta (corpo inteiro no quadro).
    private void PlanoAberto(float k)
    {
        Vector3 alvo = bip.position + Vector3.up * (altura * Mathf.Lerp(0.42f, 0.55f, k));
        Olhar(alvo, Mathf.Lerp(24f, 38f, k), altura * Mathf.Lerp(1.5f, 2.3f, k), altura * Mathf.Lerp(0.42f, 0.7f, k));
    }

    // angulo: 0 = na frente do Bip, 90 = à direita dele, 180 = atrás.
    private void Olhar(Vector3 alvo, float angulo, float distancia, float alturaDaCam)
    {
        Vector3 direcao = Quaternion.AngleAxis(angulo, Vector3.up) * Frente();
        Vector3 p = new Vector3(bip.position.x, chao + alturaDaCam, bip.position.z) + direcao * distancia;
        camPos = SemAtravessar(alvo, p);
        camRot = Quaternion.LookRotation(alvo - camPos, Vector3.up);
    }

    // Dá a volta pela direita do Bip até a pose da câmera de ombro.
    private IEnumerator VoltarAoOmbro()
    {
        Quaternion giroFim = Quaternion.Euler(10f, bip.eulerAngles.y, 0f);
        float ombroX = follow != null ? follow.shoulderOffset : 0.7f;
        float ombroZ = follow != null ? follow.shoulderDistance : 2.6f;
        float ombroY = follow != null ? follow.shoulderPivotHeight : 0.9f;
        Vector3 fim = bip.position + Vector3.up * (altura * ombroY) +
                      giroFim * (Vector3.right * ombroX + Vector3.back * ombroZ);

        Vector3 de = camPos - bip.position;
        Vector3 ate = fim - bip.position;
        float a0 = Vector3.SignedAngle(Frente(), new Vector3(de.x, 0f, de.z), Vector3.up);
        float a1 = Vector3.SignedAngle(Frente(), new Vector3(ate.x, 0f, ate.z), Vector3.up);
        float d0 = new Vector2(de.x, de.z).magnitude;
        float d1 = new Vector2(ate.x, ate.z).magnitude;

        yield return Passo(returnTime, t =>
        {
            float k = Suave(t);
            Vector3 direcao = Quaternion.AngleAxis(Mathf.Lerp(a0, a1, k), Vector3.up) * Frente();
            Vector3 p = bip.position + direcao * Mathf.Lerp(d0, d1, k) + Vector3.up * Mathf.Lerp(de.y, ate.y, k);
            Vector3 alvo = bip.position + Vector3.up * (altura * Mathf.Lerp(0.55f, 0.9f, k));
            camPos = SemAtravessar(alvo, p);
            camRot = Quaternion.Slerp(Quaternion.LookRotation(alvo - camPos, Vector3.up), giroFim, k * k);
            AnimarBarras(1f - k);
        });
    }

    // Parede ou objeto no caminho: a câmera para antes dele.
    private Vector3 SemAtravessar(Vector3 alvo, Vector3 p)
    {
        Vector3 d = p - alvo;
        float distancia = d.magnitude;
        if (distancia < 0.01f)
        {
            return p;
        }

        float livre = distancia;
        foreach (RaycastHit hit in Physics.SphereCastAll(alvo, 0.15f, d / distancia, distancia,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance > 0f && !hit.collider.transform.IsChildOf(bip))
            {
                livre = Mathf.Min(livre, hit.distance);
            }
        }

        return alvo + d / distancia * livre;
    }

    private Vector3 Frente()
    {
        Vector3 f = bip.forward;
        f.y = 0f;
        return f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward;
    }

    // ---------- Quadro a quadro ----------

    private void Update()
    {
        if (encerrado)
        {
            return;
        }

        // Com a pausa aberta o cursor volta para os botões do menu.
        bool pausado = Time.timeScale <= 0f;
        Cursor.lockState = pausado ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = pausado;
        if (pausado || pular || Time.timeSinceLevelLoad < 0.6f)
        {
            return;
        }

        Keyboard k = Keyboard.current;
        Gamepad g = Gamepad.current;
        Mouse m = Mouse.current;
        pular = (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame ||
                               k.spaceKey.wasPressedThisFrame)) ||
                (g != null && g.buttonSouth.wasPressedThisFrame) ||
                (m != null && m.leftButton.wasPressedThisFrame) || TouchControls.TocouNaTela;
    }

    private void LateUpdate()
    {
        if (!controlando || bip == null || cam == null)
        {
            return;
        }

        AplicarPose();
        Pintar(Mathf.Lerp(offBrightness, 1f, energia));
        if (luz != null)
        {
            Transform rosto = cabeca != null ? cabeca : bip;
            luz.transform.position = rosto.position + Frente() * (altura * 0.4f) + Vector3.up * (altura * 0.1f);
            luz.intensity = lightIntensity * energia;
        }

        cam.transform.SetPositionAndRotation(camPos, camRot);
    }

    private void AplicarPose()
    {
        Vector3 direita = bip.right;
        // Referências da pose em pé deste quadro, antes de dobrar o corpo.
        float quadrilEmPe = quadril.position.y - chao;
        float tornozeloEsq = peEsq.position.y;
        float tornozeloDir = peDir.position.y;

        Girar(coxaEsq, direita, pose.coxa);
        Girar(coxaDir, direita, pose.coxa);
        Girar(canelaEsq, direita, pose.canela);
        Girar(canelaDir, direita, pose.canela);
        Girar(peEsq, direita, pose.pe);
        Girar(peDir, direita, pose.pe);
        Girar(coluna, direita, pose.coluna);
        Girar(bracoEsq, direita, pose.bracos);
        Girar(bracoDir, direita, pose.bracos);
        Girar(cabeca, direita, pose.cabeca);
        Girar(cabeca, Vector3.up, giroDaCabeca);

        // Desce (ou sobe) o corpo até a parte mais baixa, pés ou quadril, encostar no chão.
        float folga = Mathf.Min(
            quadril.position.y - chao - quadrilEmPe * seatedHipHeight,
            Mathf.Min(peEsq.position.y - tornozeloEsq, peDir.position.y - tornozeloDir));
        quadril.position += Vector3.down * folga;
    }

    private static void Girar(Transform osso, Vector3 eixo, float angulo)
    {
        if (osso != null && Mathf.Abs(angulo) > 0.01f)
        {
            osso.rotation = Quaternion.AngleAxis(angulo, eixo) * osso.rotation;
        }
    }

    // Escurece o Bip desligado sem mexer nos materiais do projeto.
    private void Pintar(float brilho)
    {
        foreach (Renderer r in malhas)
        {
            if (r == null)
            {
                continue;
            }

            Material m = r.sharedMaterial;
            if (brilho >= 0.999f || m == null || !m.HasProperty("_BaseColor"))
            {
                r.SetPropertyBlock(null);
                continue;
            }

            Color cor = m.GetColor("_BaseColor");
            bloco.Clear();
            bloco.SetColor("_BaseColor", new Color(cor.r * brilho, cor.g * brilho, cor.b * brilho, cor.a));
            r.SetPropertyBlock(bloco);
        }
    }

    // ---------- Preparação ----------

    private void PrepararEsqueleto()
    {
        foreach (Animator a in bip.GetComponentsInChildren<Animator>())
        {
            if (a.isHuman && a.enabled && a.GetComponentInChildren<SkinnedMeshRenderer>() != null)
            {
                animator = a;
                break;
            }
        }

        if (animator == null)
        {
            return;
        }

        quadril = animator.GetBoneTransform(HumanBodyBones.Hips);
        coluna = animator.GetBoneTransform(HumanBodyBones.Spine);
        cabeca = animator.GetBoneTransform(HumanBodyBones.Head);
        bracoEsq = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        bracoDir = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        coxaEsq = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        coxaDir = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        canelaEsq = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        canelaDir = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        peEsq = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        peDir = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        temEsqueleto = quadril != null && peEsq != null && peDir != null;
    }

    private void TravarBip()
    {
        foreach (Behaviour b in bip.GetComponentsInChildren<Behaviour>(true))
        {
            if (b.enabled && (b is PlayerMovement || b is PlayerCombat || b is PlayerAimCombat || b is BipDash))
            {
                b.enabled = false;
                desligados.Add(b);
            }
        }

        // Parado e no chão: sem o PlayerMovement ninguém atualiza esses parâmetros.
        if (animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter p in animator.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Float)
                {
                    animator.SetFloat(p.nameHash, 0f);
                }
                else if (p.type == AnimatorControllerParameterType.Bool)
                {
                    animator.SetBool(p.nameHash, p.name == "IsGrounded");
                }
            }
        }

        // Assenta no chão, já que a gravidade do PlayerMovement está desligada.
        CharacterController controle = bip.GetComponent<CharacterController>();
        if (controle != null && controle.enabled)
        {
            controle.Move(Vector3.down);
        }

        vida = BipLocator.FindHealth(bip);
        if (vida != null)
        {
            eraInvulneravel = vida.invulnerable;
            vida.invulnerable = true;
        }
    }

    private void MedirBip()
    {
        bloco = new MaterialPropertyBlock();
        float topo = bip.position.y;
        foreach (Renderer r in bip.GetComponentsInChildren<Renderer>())
        {
            if ((r is SkinnedMeshRenderer || r is MeshRenderer) && r.GetComponentInParent<Canvas>() == null)
            {
                malhas.Add(r);
                topo = Mathf.Max(topo, r.bounds.max.y);
            }
        }

        altura = Mathf.Clamp(topo - bip.position.y, 0.5f, 4f);

        chao = bip.position.y;
        float melhor = float.PositiveInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(bip.position + Vector3.up, Vector3.down, 4f,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance < melhor && !hit.collider.transform.IsChildOf(bip))
            {
                melhor = hit.distance;
                chao = hit.point.y;
            }
        }
    }

    private void CriarLuz()
    {
        luz = new GameObject("Luz_Despertar").AddComponent<Light>();
        luz.transform.SetParent(transform, false);
        luz.type = LightType.Point;
        luz.color = lightColor;
        luz.range = lightRange;
        luz.intensity = 0f;
        luz.shadows = LightShadows.None;
    }

    private void DesligarCameraDoJogo()
    {
        follow = cam.GetComponent<PlayerCameraFollow>();
        foreach (Behaviour b in cam.GetComponents<Behaviour>())
        {
            if (b.enabled && (b is PlayerCameraFollow || b is Unity.Cinemachine.CinemachineBrain))
            {
                b.enabled = false;
                desligados.Add(b);
            }
        }

        controlando = true;
    }

    // Vida, stamina, mira e treinamento somem; o menu de pausa continua valendo.
    private void EsconderHud()
    {
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
        {
            if (c.enabled && c != canvas && c.isRootCanvas && c.renderMode != RenderMode.WorldSpace &&
                c.GetComponentInParent<PauseMenuHud>() == null && c.GetComponentInChildren<PauseMenuHud>() == null)
            {
                c.enabled = false;
                hudEscondido.Add(c);
            }
        }
    }

    // ---------- Fim ----------

    private void OnDestroy()
    {
        Encerrar(); // trocar de cena no meio também devolve tudo
    }

    private void Encerrar()
    {
        if (encerrado)
        {
            return;
        }

        encerrado = true;
        controlando = false;
        Playing = false;
        if (bloco != null)
        {
            Pintar(1f);
        }

        if (luz != null)
        {
            Destroy(luz.gameObject);
        }

        if (vida != null)
        {
            vida.invulnerable = eraInvulneravel;
        }

        if (follow != null && bip != null)
        {
            follow.ApontarPara(bip.forward);
        }

        foreach (Behaviour b in desligados)
        {
            if (b != null)
            {
                b.enabled = true;
            }
        }

        desligados.Clear();
        foreach (Canvas c in hudEscondido)
        {
            if (c != null)
            {
                c.enabled = true;
            }
        }

        hudEscondido.Clear();
        if (!temEsqueleto)
        {
            Destroy(gameObject); // nem começou: tira a tela preta
        }
    }

    // ---------- Tela: preto, faixas de cinema e dica ----------

    private void MontarTela()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 80; // acima do HUD e abaixo da pausa
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        preto = Imagem("Preto");
        preto.rectTransform.anchorMin = Vector2.zero;
        preto.rectTransform.anchorMax = Vector2.one;
        preto.rectTransform.offsetMin = Vector2.zero;
        preto.rectTransform.offsetMax = Vector2.zero;
        barraCima = Imagem("Barra_Cima").rectTransform;
        barraBaixo = Imagem("Barra_Baixo").rectTransform;
        AnimarBarras(1f);

        dica = new GameObject("Dica", typeof(RectTransform)).AddComponent<Text>();
        dica.transform.SetParent(transform, false);
        dica.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        dica.fontSize = 22;
        dica.alignment = TextAnchor.LowerRight;
        dica.color = new Color(1f, 1f, 1f, 0.6f);
        dica.text = TouchControls.Ativo ? "Toque para pular" : "Clique / Enter / A: pular";
        dica.raycastTarget = false;
        RectTransform rd = dica.rectTransform;
        rd.anchorMin = rd.anchorMax = rd.pivot = new Vector2(1f, 0f);
        rd.anchoredPosition = new Vector2(-36f, 22f);
        rd.sizeDelta = new Vector2(600f, 36f);
    }

    private Image Imagem(string nome)
    {
        Image imagem = new GameObject(nome, typeof(RectTransform)).AddComponent<Image>();
        imagem.transform.SetParent(transform, false);
        imagem.color = Color.black;
        imagem.raycastTarget = false;
        return imagem;
    }

    private void AnimarBarras(float k)
    {
        float h = 0.12f * k;
        barraCima.anchorMin = new Vector2(0f, 1f - h);
        barraCima.anchorMax = Vector2.one;
        barraBaixo.anchorMin = Vector2.zero;
        barraBaixo.anchorMax = new Vector2(1f, h);
        barraCima.offsetMin = barraCima.offsetMax = Vector2.zero;
        barraBaixo.offsetMin = barraBaixo.offsetMax = Vector2.zero;
    }

    private static float Suave(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }
}
