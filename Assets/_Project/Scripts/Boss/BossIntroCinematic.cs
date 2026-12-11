using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Cinemática de abertura da luta com o Imperador Rubro.
// Quando o Bip entra na Forja Carmesim:
//  1) Aproximação: a câmera sai de trás do Bip e viaja até o chefe ainda
//     adormecido (o BossController segura o sono com HoldSleep).
//  2) Despertar: plano baixo no chefe enquanto ele acorda (estado Awaken).
//  3) Rugido: close no rosto com tremor de câmera (RoarState de abertura, que
//     NÃO invoca Sentinelas).
//  4) Volta suave para a câmera de jogo e devolve o controle.
// Durante a cena: faixas pretas de cinema, Bip parado, virado para o chefe e
// invulnerável. Instala-se sozinha em todo chefe, sem mexer na cena.
[DefaultExecutionOrder(10000)]
public class BossIntroCinematic : MonoBehaviour
{
    public float approachTime = 3.2f;
    public float returnTime = 0.9f;
    public float roarShake = 0.12f;
    public float barHeight = 0.12f;

    public static bool Playing { get; private set; }

    private BossController boss;
    private Camera cam;
    private float alturaChefe = 4f;

    // Pose da câmera desta cena (aplicada no LateUpdate, depois de tudo).
    private bool controlandoCamera;
    private Vector3 camPos;
    private Quaternion camRot;
    private float tremor;

    private readonly List<Behaviour> desligados = new List<Behaviour>();
    private Health vidaDoBip;
    private bool bipEraInvulneravel;
    private RectTransform barraCima, barraBaixo;
    private GameObject canvasBarras;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Zerar()
    {
        Playing = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        Playing = false;
        foreach (BossController chefe in FindObjectsByType<BossController>(FindObjectsInactive.Exclude))
        {
            if (chefe.GetComponent<BossIntroCinematic>() == null)
            {
                chefe.gameObject.AddComponent<BossIntroCinematic>();
            }
        }
    }

    private void Awake()
    {
        boss = GetComponent<BossController>();
    }

    private void OnEnable()
    {
        if (boss != null)
        {
            boss.IntroCinematicRequested += Iniciar;
        }
    }

    private void OnDisable()
    {
        if (boss != null)
        {
            boss.IntroCinematicRequested -= Iniciar;
        }

        if (Playing)
        {
            Encerrar();
        }
    }

    private void Iniciar()
    {
        StartCoroutine(Cena());
    }

    private IEnumerator Cena()
    {
        cam = Camera.main;
        Transform bip = BipLocator.FindRoot();
        if (cam == null || bip == null)
        {
            boss.HoldSleep = false; // sem câmera ou Bip: a luta começa normal
            yield break;
        }

        Playing = true;
        alturaChefe = MedirAltura();
        TravarBip(bip);
        DesligarCameraDoJogo();
        CriarBarras();

        Vector3 centro = boss.transform.position;
        Vector3 paraBip = bip.position - centro;
        paraBip.y = 0f;
        paraBip = paraBip.sqrMagnitude > 0.01f ? paraBip.normalized : boss.transform.forward;
        Vector3 lado = Vector3.Cross(Vector3.up, paraBip);
        Vector3 peito = centro + Vector3.up * (alturaChefe * 0.6f);

        // Bip vira para o chefe, e o chefe (dormindo) já fica de frente para o
        // Bip: assim os planos do despertar e do rugido pegam o rosto dele.
        Quaternion olharChefe = Quaternion.LookRotation(-paraBip, Vector3.up);
        bip.rotation = olharChefe;
        boss.transform.rotation = Quaternion.LookRotation(paraBip, Vector3.up);
        cabeca = EncontrarCabeca();

        // 1) Aproximação: de trás do Bip até um plano médio do chefe dormindo.
        Vector3 inicio = bip.position + paraBip * 3.5f + Vector3.up * 2.6f + lado * 0.8f;
        Vector3 fim = centro + paraBip * (alturaChefe * 2.2f) + Vector3.up * (alturaChefe * 0.45f) - lado * (alturaChefe * 0.5f);
        Vector3 camInicioJogo = cam.transform.position;
        Quaternion rotInicioJogo = cam.transform.rotation;
        controlandoCamera = true;
        for (float t = 0f; t < approachTime; t += Time.deltaTime)
        {
            float k = Suave(t / approachTime);
            // Primeiro 0,4 s: sai suavemente da câmera do jogo.
            float entrada = Suave(t / 0.4f);
            Vector3 p = Vector3.Lerp(inicio, fim, k);
            Quaternion r = Quaternion.LookRotation(peito - p, Vector3.up);
            camPos = Vector3.Lerp(camInicioJogo, p, entrada);
            camRot = Quaternion.Slerp(rotInicioJogo, r, entrada);
            AnimarBarras(Mathf.Clamp01(t / 0.5f));
            yield return null;
        }

        // 2) Despertar: plano baixo, empurrando devagar.
        boss.HoldSleep = false;
        Vector3 baixoA = centro + paraBip * (alturaChefe * 1.7f) + lado * (alturaChefe * 0.6f) + Vector3.up * (alturaChefe * 0.15f);
        Vector3 baixoB = centro + paraBip * (alturaChefe * 1.35f) + lado * (alturaChefe * 0.45f) + Vector3.up * (alturaChefe * 0.2f);
        float limite = Time.time + boss.awakenTime + 3f;
        float t2 = 0f;
        while (boss.StateName != nameof(RoarState) && Time.time < limite)
        {
            t2 += Time.deltaTime;
            Vector3 p = Vector3.Lerp(baixoA, baixoB, Suave(t2 / Mathf.Max(0.5f, boss.awakenTime)));
            camPos = p;
            camRot = Quaternion.LookRotation(Vector3.Lerp(PontoDaCabeca(), PeitoAtual(), 0.4f) - p, Vector3.up);
            yield return null;
        }

        // 3) Rugido: plano de cabeça e tronco que SEGUE a cabeça real (a pose do
        // rugido joga a cabeça para trás). A distância vem do campo de visão da
        // câmera, para o enquadramento caber sempre na tela.
        Vector3 frenteChefe = boss.transform.forward;
        frenteChefe.y = 0f;
        frenteChefe = frenteChefe.sqrMagnitude > 0.01f ? frenteChefe.normalized : paraBip;
        Vector3 ladoChefe = Vector3.Cross(Vector3.up, frenteChefe);
        Vector3 alvo = PontoDaCabeca();
        limite = Time.time + 4f;
        float t3 = 0f;
        while (boss.StateName == nameof(RoarState) && Time.time < limite)
        {
            t3 += Time.deltaTime;
            // Alvo suavizado entre a cabeça e o peito (sem tremer junto com o osso).
            Vector3 meio = Vector3.Lerp(PontoDaCabeca(), PeitoAtual(), 0.35f);
            alvo = Vector3.Lerp(alvo, meio, 1f - Mathf.Exp(-8f * Time.deltaTime));

            // Altura a enquadrar: cabeça + tronco (~55% do chefe), com folga.
            float enquadrar = alturaChefe * Mathf.Lerp(0.75f, 0.6f, Suave(t3 / 2f));
            float meiaFov = Mathf.Max(5f, cam.fieldOfView * 0.5f) * Mathf.Deg2Rad;
            float distancia = enquadrar * 0.5f / Mathf.Tan(meiaFov) * 1.15f;
            Vector3 direcao = (frenteChefe * 0.94f + ladoChefe * 0.25f).normalized;
            Vector3 p = alvo + direcao * distancia + Vector3.down * (alturaChefe * 0.08f);
            camPos = p;
            camRot = Quaternion.LookRotation(alvo - p, Vector3.up);
            tremor = roarShake * alturaChefe * 0.12f * Mathf.Clamp01(t3 / 0.3f);
            yield return null;
        }

        tremor = 0f;

        // 4) Volta para trás do Bip (perto da câmera de ombro) e devolve o jogo.
        Vector3 deP = camPos;
        Quaternion deR = camRot;
        Vector3 frenteBip = -paraBip;
        Vector3 ombro = bip.position - frenteBip * 2.6f + Vector3.up * 1.6f + Vector3.Cross(Vector3.up, frenteBip) * 0.7f;
        Quaternion ombroRot = Quaternion.LookRotation(peito - ombro, Vector3.up);
        for (float t = 0f; t < returnTime; t += Time.deltaTime)
        {
            float k = Suave(t / returnTime);
            camPos = Vector3.Lerp(deP, ombro, k);
            camRot = Quaternion.Slerp(deR, ombroRot, k);
            AnimarBarras(1f - k);
            yield return null;
        }

        Encerrar();
    }

    private void LateUpdate()
    {
        if (!controlandoCamera || cam == null)
        {
            return;
        }

        Vector3 p = camPos;
        if (tremor > 0f)
        {
            p += new Vector3(
                (Mathf.PerlinNoise(Time.time * 25f, 0f) - 0.5f) * 2f * tremor,
                (Mathf.PerlinNoise(0f, Time.time * 25f) - 0.5f) * 2f * tremor,
                0f);
        }

        cam.transform.SetPositionAndRotation(p, camRot);
    }

    private void Encerrar()
    {
        controlandoCamera = false;
        tremor = 0f;
        if (boss != null)
        {
            boss.HoldSleep = false;
        }

        foreach (Behaviour b in desligados)
        {
            if (b == null)
            {
                continue;
            }

            // Câmera de ombro volta já mirando o chefe.
            if (b is PlayerCameraFollow follow && boss != null)
            {
                Transform bip = BipLocator.FindRoot();
                if (bip != null)
                {
                    follow.ApontarPara(boss.transform.position - bip.position);
                }
            }

            b.enabled = true;
        }

        desligados.Clear();
        if (vidaDoBip != null)
        {
            vidaDoBip.invulnerable = bipEraInvulneravel;
            vidaDoBip = null;
        }

        if (canvasBarras != null)
        {
            Destroy(canvasBarras);
        }

        Playing = false;
    }

    // Bip parado (sem andar, atacar, mirar ou dar dash) e invulnerável.
    private void TravarBip(Transform bip)
    {
        foreach (Behaviour b in bip.GetComponentsInChildren<Behaviour>(true))
        {
            if (b.enabled && (b is PlayerMovement || b is PlayerCombat || b is PlayerAimCombat || b is BipDash))
            {
                b.enabled = false;
                desligados.Add(b);
            }
        }

        foreach (Animator a in bip.GetComponentsInChildren<Animator>())
        {
            if (a.runtimeAnimatorController == null)
            {
                continue;
            }

            foreach (AnimatorControllerParameter p in a.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Float)
                {
                    a.SetFloat(p.nameHash, 0f);
                }
            }
        }

        vidaDoBip = BipLocator.FindHealth(bip);
        if (vidaDoBip != null)
        {
            bipEraInvulneravel = vidaDoBip.invulnerable;
            vidaDoBip.invulnerable = true;
        }
    }

    private void DesligarCameraDoJogo()
    {
        foreach (Behaviour b in cam.GetComponents<Behaviour>())
        {
            if (b.enabled && (b is PlayerCameraFollow || b is Unity.Cinemachine.CinemachineBrain))
            {
                b.enabled = false;
                desligados.Add(b);
            }
        }
    }

    private Transform cabeca;

    // Osso da cabeça (Humanoid ou pelo nome); sem ele, estima pela altura.
    private Transform EncontrarCabeca()
    {
        foreach (Animator a in GetComponentsInChildren<Animator>())
        {
            if (a.isHuman && a.GetBoneTransform(HumanBodyBones.Head) != null)
            {
                return a.GetBoneTransform(HumanBodyBones.Head);
            }
        }

        Transform porNome = null;
        foreach (Transform t in GetComponentsInChildren<Transform>())
        {
            string n = t.name.ToLowerInvariant();
            if (n == "head" || n.EndsWith(":head") || n.EndsWith("_head"))
            {
                return t;
            }

            if (porNome == null && n.Contains("head") && !n.Contains("end") && !n.Contains("top"))
            {
                porNome = t;
            }
        }

        return porNome;
    }

    private Vector3 PontoDaCabeca()
    {
        return cabeca != null
            ? cabeca.position
            : boss.transform.position + Vector3.up * (alturaChefe * 0.85f);
    }

    private Vector3 PeitoAtual()
    {
        return boss.transform.position + Vector3.up * (alturaChefe * 0.6f);
    }

    private float MedirAltura()
    {
        bool achou = false;
        Bounds b = default;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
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

        return achou ? Mathf.Clamp(b.max.y - transform.position.y, 1.5f, 20f) : 4f;
    }

    // Faixas pretas de cinema (em cima e embaixo).
    private void CriarBarras()
    {
        canvasBarras = new GameObject("Cinematica_Chefe", typeof(RectTransform), typeof(Canvas));
        Canvas canvas = canvasBarras.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        barraCima = Barra("Cima", new Vector2(0f, 1f));
        barraBaixo = Barra("Baixo", new Vector2(0f, 0f));
        AnimarBarras(0f);
    }

    private RectTransform Barra(string nome, Vector2 ancora)
    {
        GameObject obj = new GameObject(nome, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(canvasBarras.transform, false);
        RectTransform r = (RectTransform)obj.transform;
        r.anchorMin = ancora;
        r.anchorMax = new Vector2(1f, ancora.y);
        r.pivot = new Vector2(0.5f, ancora.y);
        Image img = obj.GetComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = false;
        return r;
    }

    private void AnimarBarras(float k)
    {
        if (barraCima == null)
        {
            return;
        }

        // Altura proporcional à tela: âncoras de 0 até barHeight.
        float h = barHeight * Suave(k);
        barraCima.anchorMin = new Vector2(0f, 1f - h);
        barraCima.anchorMax = new Vector2(1f, 1f);
        barraBaixo.anchorMin = new Vector2(0f, 0f);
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
