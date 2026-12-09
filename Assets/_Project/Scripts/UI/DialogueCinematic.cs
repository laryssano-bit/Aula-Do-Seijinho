using UnityEngine;
using UnityEngine.UI;

// Pequena cinemática das conversas (ex.: Bip e o Arcano Lumen):
// - faixas pretas de cinema entram em cima e embaixo;
// - a câmera sai do jogo e enquadra os dois, alternando a cada fala entre um
//   plano lateral dos dois e um plano por cima do ombro do Bip olhando quem fala,
//   sempre com uma aproximação lenta;
// - o Bip vira de frente para quem fala;
// - ao fim, a câmera volta suave para onde estava e o controle normal é devolvido.
// O DialogueUI cria e chama este componente sozinho; nada precisa ser montado na cena.
[DefaultExecutionOrder(10000)]
public class DialogueCinematic : MonoBehaviour
{
    [Header("Câmera")]
    public float blendSpeed = 2.5f;
    public float cinematicFov = 42f;
    [Tooltip("Quanto a câmera se aproxima durante cada fala (0,1 = 10%).")]
    public float pushIn = 0.12f;
    public float pushInTime = 6f;
    [Tooltip("Giro lento em volta da cena, em graus por segundo.")]
    public float drift = 1.5f;
    public float returnTime = 0.7f;

    [Header("Faixas de cinema")]
    [Range(0f, 0.25f)] public float barHeight = 0.11f;
    public float barSpeed = 3f;

    [Header("Bip")]
    public bool turnBipToSpeaker = true;
    public float turnSpeed = 240f;

    private enum Fase { Parado, Rodando, Voltando }

    private Fase fase = Fase.Parado;
    private Camera cam;
    private Behaviour[] controlesDaCamera = new Behaviour[0];
    private bool[] controlesLigados = new bool[0];
    private Vector3 poseJogoPos;
    private Quaternion poseJogoRot;
    private float fovJogo;

    private Transform falante;
    private Transform bip;
    private float alturaBip = 1.2f;
    private float alturaFalante = 1.6f;
    private float lado = 1f;
    private int plano;
    private float tempoNoPlano;
    private float tempoTotal;
    private float tempoVoltando;
    private Vector3 posAtual;
    private Quaternion rotAtual;

    private RectTransform barraCima;
    private RectTransform barraBaixo;
    private float barras;

    public bool Playing => fase != Fase.Parado;

    public void Begin(Transform speaker)
    {
        bip = BipLocator.FindRoot();
        falante = speaker;
        cam = Camera.main;
        if (cam == null || bip == null || falante == null)
        {
            return; // sem câmera ou personagens: a conversa segue sem cinemática
        }

        if (fase == Fase.Parado)
        {
            poseJogoPos = cam.transform.position;
            poseJogoRot = cam.transform.rotation;
            fovJogo = cam.fieldOfView;
            DesligarControlesDaCamera();
        }

        posAtual = cam.transform.position;
        rotAtual = cam.transform.rotation;
        alturaBip = Altura(bip, 1.2f);
        alturaFalante = Altura(falante, 1.6f);

        // Fica do lado em que a câmera já está, para não "pular o eixo" da cena.
        Vector3 eixo = EixoDaConversa(out _);
        Vector3 ladoDaCena = Vector3.Cross(Vector3.up, eixo);
        Vector3 meio = (bip.position + falante.position) * 0.5f;
        lado = Vector3.Dot(posAtual - meio, ladoDaCena) >= 0f ? 1f : -1f;

        plano = 0;
        tempoNoPlano = 0f;
        tempoTotal = 0f;
        fase = Fase.Rodando;
        GarantirBarras();
    }

    // Chamado a cada nova fala: troca o plano.
    public void OnLine(int indice)
    {
        if (fase != Fase.Rodando)
        {
            return;
        }

        plano = indice;
        tempoNoPlano = 0f;
    }

    public void End()
    {
        if (fase != Fase.Rodando)
        {
            return;
        }

        fase = Fase.Voltando;
        tempoVoltando = 0f;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        AtualizarBarras(dt);

        if (fase == Fase.Parado || cam == null)
        {
            return;
        }

        if (fase == Fase.Rodando)
        {
            if (bip == null || falante == null)
            {
                End();
                return;
            }

            tempoNoPlano += dt;
            tempoTotal += dt;
            VirarBip(dt);
            Plano(out Vector3 pos, out Vector3 olhar);
            Quaternion rot = Quaternion.LookRotation(olhar - pos, Vector3.up);
            float k = 1f - Mathf.Exp(-blendSpeed * dt);
            posAtual = Vector3.Lerp(posAtual, pos, k);
            rotAtual = Quaternion.Slerp(rotAtual, rot, k);
            cam.transform.SetPositionAndRotation(posAtual, rotAtual);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, cinematicFov, k);
            return;
        }

        // Voltando para a câmera do jogo.
        tempoVoltando += dt;
        float t = Mathf.Clamp01(tempoVoltando / Mathf.Max(0.01f, returnTime));
        t = t * t * (3f - 2f * t);
        cam.transform.SetPositionAndRotation(
            Vector3.Lerp(posAtual, poseJogoPos, t),
            Quaternion.Slerp(rotAtual, poseJogoRot, t));
        cam.fieldOfView = Mathf.Lerp(cinematicFov, fovJogo, t);
        if (t >= 1f)
        {
            cam.fieldOfView = fovJogo;
            ReligarControlesDaCamera();
            fase = Fase.Parado;
        }
    }

    // Planos alternados a cada fala:
    // par   = lateral com os dois (Bip e quem fala), câmera um pouco acima;
    // ímpar = por cima do ombro do Bip, mais fechado em quem fala.
    private void Plano(out Vector3 pos, out Vector3 olhar)
    {
        Vector3 eixo = EixoDaConversa(out float distancia);
        Vector3 ladoDaCena = Vector3.Cross(Vector3.up, eixo) * lado;
        Vector3 cabecaBip = bip.position + Vector3.up * (alturaBip * 0.85f);
        Vector3 cabecaFalante = falante.position + Vector3.up * (alturaFalante * 0.85f);
        float aproxima = 1f - pushIn * Mathf.Clamp01(tempoNoPlano / Mathf.Max(0.01f, pushInTime));

        if (plano % 2 == 0)
        {
            Vector3 meio = (cabecaBip + cabecaFalante) * 0.5f;
            float recuo = (distancia * 0.9f + Mathf.Max(alturaBip, alturaFalante) * 1.4f + 1.5f) * aproxima;
            Vector3 direcao = Quaternion.AngleAxis(tempoTotal * drift * lado, Vector3.up) * (ladoDaCena + eixo * -0.25f).normalized;
            pos = meio + direcao * recuo + Vector3.up * (alturaBip * 0.35f);
            olhar = meio;
        }
        else
        {
            float atras = (1.2f + alturaBip * 0.6f) * aproxima;
            pos = cabecaBip - eixo * atras + ladoDaCena * (0.45f + alturaBip * 0.25f) + Vector3.up * (alturaBip * 0.2f);
            olhar = Vector3.Lerp(cabecaBip, cabecaFalante, 0.8f);
        }

        pos = EvitarParedes(olhar, pos);
    }

    // Puxa a câmera para frente se houver parede entre ela e a cena.
    private Vector3 EvitarParedes(Vector3 alvo, Vector3 pos)
    {
        Vector3 caminho = pos - alvo;
        float distancia = caminho.magnitude;
        if (distancia < 0.01f)
        {
            return pos;
        }

        RaycastHit[] hits = Physics.SphereCastAll(alvo, 0.25f, caminho / distancia, distancia, ~0, QueryTriggerInteraction.Ignore);
        float maisPerto = distancia;
        foreach (RaycastHit hit in hits)
        {
            Transform t = hit.collider.transform;
            if (t.IsChildOf(bip) || t.IsChildOf(falante) || hit.distance <= 0f)
            {
                continue;
            }

            maisPerto = Mathf.Min(maisPerto, hit.distance);
        }

        return alvo + caminho / distancia * Mathf.Max(0.6f, maisPerto - 0.1f);
    }

    private Vector3 EixoDaConversa(out float distancia)
    {
        Vector3 eixo = falante.position - bip.position;
        eixo.y = 0f;
        distancia = eixo.magnitude;
        if (distancia < 0.01f)
        {
            distancia = 1f;
            Vector3 frente = bip.forward;
            frente.y = 0f;
            return frente.sqrMagnitude > 0.001f ? frente.normalized : Vector3.forward;
        }

        return eixo / distancia;
    }

    private void VirarBip(float dt)
    {
        if (!turnBipToSpeaker)
        {
            return;
        }

        Vector3 eixo = EixoDaConversa(out _);
        Quaternion alvo = Quaternion.LookRotation(eixo, Vector3.up);
        bip.rotation = Quaternion.RotateTowards(bip.rotation, alvo, turnSpeed * dt);
    }

    // Câmera do jogo (PlayerCameraFollow e Cinemachine) pausada durante a cena.
    private void DesligarControlesDaCamera()
    {
        System.Collections.Generic.List<Behaviour> lista = new System.Collections.Generic.List<Behaviour>();
        foreach (Behaviour b in cam.GetComponents<Behaviour>())
        {
            if (b is PlayerCameraFollow || b is Unity.Cinemachine.CinemachineBrain)
            {
                lista.Add(b);
            }
        }

        controlesDaCamera = lista.ToArray();
        controlesLigados = new bool[controlesDaCamera.Length];
        for (int i = 0; i < controlesDaCamera.Length; i++)
        {
            controlesLigados[i] = controlesDaCamera[i].enabled;
            controlesDaCamera[i].enabled = false;
        }
    }

    private void ReligarControlesDaCamera()
    {
        for (int i = 0; i < controlesDaCamera.Length; i++)
        {
            if (controlesDaCamera[i] != null)
            {
                controlesDaCamera[i].enabled = controlesLigados[i];
            }
        }

        controlesDaCamera = new Behaviour[0];
        controlesLigados = new bool[0];
    }

    private void OnDestroy()
    {
        if (barraCima != null)
        {
            Destroy(barraCima.root.gameObject); // o canvas das faixas fica na raiz da cena
        }
    }

    private void OnDisable()
    {
        // Nunca deixa a câmera do jogo desligada.
        if (fase != Fase.Parado && cam != null)
        {
            cam.transform.SetPositionAndRotation(poseJogoPos, poseJogoRot);
            cam.fieldOfView = fovJogo;
        }

        ReligarControlesDaCamera();
        fase = Fase.Parado;
    }

    private static float Altura(Transform alvo, float padrao)
    {
        bool achou = false;
        Bounds b = default;
        foreach (Renderer r in alvo.GetComponentsInChildren<Renderer>())
        {
            if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || r.GetComponentInParent<Canvas>() != null)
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

        return achou ? Mathf.Clamp(b.max.y - alvo.position.y, 0.4f, 6f) : padrao;
    }

    private void GarantirBarras()
    {
        if (barraCima != null)
        {
            return;
        }

        GameObject canvasObj = new GameObject("Cinematica_Faixas", typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10; // abaixo da caixa de diálogo
        barraCima = Barra(canvasObj.transform, "Faixa_Cima", 1f);
        barraBaixo = Barra(canvasObj.transform, "Faixa_Baixo", 0f);
        AplicarBarras();
    }

    private static RectTransform Barra(Transform pai, string nome, float lado)
    {
        GameObject obj = new GameObject(nome, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(pai, false);
        Image img = obj.GetComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = false;
        RectTransform rect = (RectTransform)obj.transform;
        rect.pivot = new Vector2(0.5f, lado);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private void AtualizarBarras(float dt)
    {
        if (barraCima == null)
        {
            return;
        }

        float alvo = fase == Fase.Rodando ? 1f : 0f;
        barras = Mathf.MoveTowards(barras, alvo, dt * barSpeed);
        AplicarBarras();
    }

    private void AplicarBarras()
    {
        float h = barHeight * (barras * barras * (3f - 2f * barras));
        barraCima.anchorMin = new Vector2(0f, 1f - h);
        barraCima.anchorMax = new Vector2(1f, 1f);
        barraBaixo.anchorMin = new Vector2(0f, 0f);
        barraBaixo.anchorMax = new Vector2(1f, h);
        barraCima.gameObject.SetActive(h > 0f);
        barraBaixo.gameObject.SetActive(h > 0f);
    }
}
