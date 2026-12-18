using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

// Portão (grade) na entrada do Pátio das Sentinelas. Fica fechado até o Bip
// concluir o tutorial do Pulso de Luz (QuestFlags.PulseTutorialDone): então a
// grade desce para dentro do chão e libera a passagem.
// Uma placa flutuante acima do portão diz o que falta fazer.
// Criado pelo menu Bip_project > Portão do Pátio > Criar Portão do Pátio.
// Também é usado no fim do labirinto (requisito ChaveDoLabirinto): abre quando
// o Bip chega perto com a chave escondida no labirinto.
public class PatioGate : MonoBehaviour
{
    public enum Requisito { TutorialDoPulso, ChaveDoLabirinto }

    [Tooltip("O que abre este portão.")]
    public Requisito requisito = Requisito.TutorialDoPulso;
    [Tooltip("Chave do labirinto: distância em que o portão abre com o Bip carregando a chave.")]
    public float keyOpenDistance = 5f;

    [Tooltip("Parte que se move (a grade). Os colliders dela bloqueiam a passagem.")]
    public Transform grade;
    public PulseTrainingTarget trainingTarget;
    [Tooltip("Quanto a grade desce para abrir (metros).")]
    public float openDepth = 4f;
    public float openTime = 2f;

    [Header("Placa de instruções")]
    public bool showHint = true;
    public float hintDistance = 16f;
    [Tooltip("Altura máxima da placa (m). Ela fica na altura dos olhos, abaixo disto.")]
    public float hintHeight = 4.5f;

    // Placa: tamanho do painel (unidades de UI) e escala no mundo. A escala
    // cabe na largura do portão, para a placa não entrar nas paredes.
    private const float PlacaLargura = 820f;
    private const float PlacaAltura = 200f;
    private const float PlacaEscalaMinima = 0.0028f;
    private const float PlacaEscalaMaxima = 0.0045f;
    private const float PlacaMargemLateral = 0.3f;
    // Na altura dos olhos e um pouco à frente da grade, do lado do Bip.
    private const float PlacaAlturaDosOlhos = 2.4f;
    private const float PlacaAfastamento = 0.7f;

    private Vector3 closedPosition;
    private float openProgress;
    private bool opened;
    private Collider[] gradeColliders;
    private NavMeshObstacle obstacle;

    private Canvas hintCanvas;
    private CanvasGroup hintGroup;
    private Text hintText;
    private Camera cachedCamera;

    public bool IsOpen => opened;

    // Trancado por fora (ex.: luta com o chefe): a grade sobe e não abre mais
    // até Destrancar.
    private bool trancado;
    private float fecharTempo = 0.6f;

    public bool IsLocked => trancado;

    public void Trancar(float tempo = 0.6f)
    {
        trancado = true;
        fecharTempo = Mathf.Max(0.05f, tempo);
        opened = false;
        foreach (Collider c in gradeColliders)
        {
            if (c != null)
            {
                c.enabled = true;
            }
        }

        if (obstacle != null)
        {
            obstacle.enabled = true;
        }
    }

    public void Destrancar()
    {
        trancado = false;
    }

    private void Awake()
    {
        if (grade == null)
        {
            grade = transform;
        }

        closedPosition = grade.localPosition;
        gradeColliders = grade.GetComponentsInChildren<Collider>(true);
        obstacle = GetComponentInChildren<NavMeshObstacle>(true);
        if (showHint)
        {
            MontarPlaca();
        }
    }

    private void Start()
    {
        // Jogo continuado com o tutorial feito: já começa aberto.
        if (requisito == Requisito.TutorialDoPulso && QuestFlags.PulseTutorialDone)
        {
            openProgress = 1f;
            AplicarAbertura();
            Abrir();
        }
    }

    private void Update()
    {
        if (trancado)
        {
            if (openProgress > 0f)
            {
                openProgress = Mathf.MoveTowards(openProgress, 0f, Time.deltaTime / fecharTempo);
                AplicarAbertura();
            }

            AtualizarPlaca();
            return;
        }

        if (Liberado() && openProgress < 1f)
        {
            openProgress = Mathf.MoveTowards(openProgress, 1f, Time.deltaTime / Mathf.Max(0.01f, openTime));
            AplicarAbertura();
            if (openProgress >= 1f)
            {
                Abrir();
            }
        }

        AtualizarPlaca();
    }

    private void AplicarAbertura()
    {
        float t = openProgress * openProgress * (3f - 2f * openProgress);
        grade.localPosition = closedPosition + Vector3.down * (openDepth * t) / Mathf.Max(0.0001f, transform.lossyScale.y);
    }

    private void Abrir()
    {
        if (opened)
        {
            return;
        }

        opened = true;
        foreach (Collider c in gradeColliders)
        {
            if (c != null)
            {
                c.enabled = false;
            }
        }

        if (obstacle != null)
        {
            obstacle.enabled = false;
        }

        Debug.Log(requisito == Requisito.ChaveDoLabirinto ? "Portão do labirinto aberto." : "Portão do Pátio das Sentinelas aberto.", this);
    }

    // Tutorial: libera quando o tutorial do Pulso termina.
    // Chave: libera quando o Bip, com a chave, chega perto (ou já começou a abrir).
    private bool Liberado()
    {
        if (requisito == Requisito.TutorialDoPulso)
        {
            return QuestFlags.PulseTutorialDone;
        }

        if (!QuestFlags.HasMazeKey)
        {
            return false;
        }

        if (openProgress > 0f)
        {
            return true;
        }

        Transform bip = BipLocator.FindRoot();
        bool perto = bip != null && Vector3.Distance(bip.position, transform.position) <= keyOpenDistance;
        if (perto)
        {
            Debug.Log("Bip usou a chave do labirinto: portão abrindo.", this);
        }

        return perto;
    }

    private string TextoDaPlaca()
    {
        if (requisito == Requisito.ChaveDoLabirinto)
        {
            return QuestFlags.HasMazeKey
                ? "CHAVE ENCONTRADA\n<size=34>Aproxime-se para abrir o portão</size>"
                : "PORTÃO TRANCADO\n<size=34>Encontre a chave escondida no labirinto</size>";
        }

        if (!QuestFlags.HasLightPulse)
        {
            return TouchControls.Ativo
                ? "PORTÃO FECHADO\n<size=34>Fale com o Arcano Lumen</size>"
                : "PORTÃO FECHADO\n<size=34>Fale com o Arcano Lumen (E)</size>";
        }

        int acertos = trainingTarget != null ? trainingTarget.Hits : 0;
        int total = trainingTarget != null ? trainingTarget.hitsRequired : 1;
        string comando = TouchControls.Ativo ? "botão PULSO" : "Q ou clique";
        return $"TREINE O PULSO DE LUZ\n<size=34>Acerte o cristal com o Pulso ({comando})  {acertos}/{total}</size>";
    }

    private void AtualizarPlaca()
    {
        if (hintCanvas == null)
        {
            return;
        }

        Transform bip = BipLocator.FindRoot();
        bool perto = bip != null && Vector3.Distance(bip.position, transform.position) <= hintDistance;
        bool visivel = perto && !opened && openProgress <= 0f && !trancado;
        hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, visivel ? 1f : 0f, Time.deltaTime * 3f);
        if (hintGroup.alpha <= 0f)
        {
            return;
        }

        hintText.text = TextoDaPlaca();
        if (cachedCamera == null)
        {
            cachedCamera = Camera.main;
        }

        if (cachedCamera != null)
        {
            // Fica do lado da grade em que está a câmera, sem atravessar a grade.
            Vector3 frente = transform.forward;
            frente.y = 0f;
            frente.Normalize();
            float lado = Vector3.Dot(cachedCamera.transform.position - transform.position, frente) >= 0f ? 1f : -1f;
            Transform placa = hintCanvas.transform;
            placa.position = transform.position + Vector3.up * Mathf.Min(PlacaAlturaDosOlhos, hintHeight) +
                             frente * (lado * PlacaAfastamento);
            placa.rotation = Quaternion.LookRotation(placa.position - cachedCamera.transform.position, Vector3.up);
        }
    }

    private void MontarPlaca()
    {
        GameObject placa = new GameObject("Placa_Portao", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        placa.transform.SetParent(transform, false);
        placa.transform.position = transform.position + Vector3.up * Mathf.Min(PlacaAlturaDosOlhos, hintHeight);
        placa.transform.localScale = Vector3.one * EscalaDaPlaca() / Mathf.Max(0.0001f, transform.lossyScale.x);

        hintCanvas = placa.GetComponent<Canvas>();
        hintCanvas.renderMode = RenderMode.WorldSpace;
        RectTransform rect = (RectTransform)placa.transform;
        rect.sizeDelta = new Vector2(PlacaLargura, PlacaAltura);
        hintGroup = placa.GetComponent<CanvasGroup>();
        hintGroup.alpha = 0f;
        hintGroup.interactable = false;
        hintGroup.blocksRaycasts = false;

        GameObject fundo = new GameObject("Fundo", typeof(RectTransform), typeof(Image));
        fundo.transform.SetParent(placa.transform, false);
        Esticar((RectTransform)fundo.transform);
        fundo.GetComponent<Image>().color = new Color(0.03f, 0.07f, 0.12f, 0.8f);

        GameObject textoObj = new GameObject("Texto", typeof(RectTransform), typeof(Text), typeof(Outline));
        textoObj.transform.SetParent(placa.transform, false);
        Esticar((RectTransform)textoObj.transform);
        ((RectTransform)textoObj.transform).offsetMin = new Vector2(20f, 10f);
        ((RectTransform)textoObj.transform).offsetMax = new Vector2(-20f, -10f);
        hintText = textoObj.GetComponent<Text>();
        hintText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        hintText.fontSize = 48;
        hintText.fontStyle = FontStyle.Bold;
        hintText.alignment = TextAnchor.MiddleCenter;
        hintText.color = new Color(0.55f, 0.92f, 1f);
        hintText.supportRichText = true;
        hintText.horizontalOverflow = HorizontalWrapMode.Wrap;
        hintText.verticalOverflow = VerticalWrapMode.Overflow;
        hintText.raycastTarget = false;
        textoObj.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
    }

    // Escala no mundo que faz a placa caber na largura da grade.
    private float EscalaDaPlaca()
    {
        BoxCollider bloqueio = grade != null ? grade.GetComponent<BoxCollider>() : null;
        float larguraDoPortao = bloqueio != null ? bloqueio.size.x * transform.lossyScale.x : PlacaLargura * PlacaEscalaMaxima;
        float escala = (larguraDoPortao - PlacaMargemLateral) / PlacaLargura;
        return Mathf.Clamp(escala, PlacaEscalaMinima, PlacaEscalaMaxima);
    }

    private static void Esticar(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
