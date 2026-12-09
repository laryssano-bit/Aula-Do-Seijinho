using UnityEngine;
using UnityEngine.UI;

// Barra de vida do Imperador Rubro na parte de baixo da tela. Aparece só na
// luta final (Bip dentro da Forja Carmesim), desce a cada golpe (com um rastro claro mostrando o dano
// recebido) e some depois que ele morre. O BossController a adiciona sozinho;
// a interface é montada por código, sem precisar mexer na cena.
public class BossHealthHud : MonoBehaviour
{
    public string bossName = "Imperador Rubro";
    public Color fillColor = new Color(0.78f, 0.08f, 0.08f);
    public Color phaseTwoColor = new Color(1f, 0.35f, 0.05f);
    public Color trailColor = new Color(1f, 0.85f, 0.55f);
    [Tooltip("Tempo que o rastro do dano espera antes de descer.")]
    public float trailDelay = 0.4f;
    public float trailSpeed = 0.6f;
    public float hideAfterDeath = 3f;

    private BossController boss;
    private Health health;
    private GameObject canvasObject;
    private CanvasGroup group;
    private RectTransform barFrame;
    private RectTransform fill;
    private RectTransform trail;
    private Image fillImage;
    private Text valueText;
    private float shown = 1f;
    private float trailValue = 1f;
    private float trailWaitUntil;
    private float flashUntil;
    private float shakeUntil;
    private float diedAt = -1f;
    private Vector2 frameRestPosition;

    private void Awake()
    {
        boss = GetComponent<BossController>();
        health = GetComponent<Health>();
        if (health == null)
        {
            enabled = false;
            return;
        }

        Montar();
        health.OnChanged.AddListener(AoMudarVida);
        health.OnDeath.AddListener(AoMorrer);
        float proporcao = Proporcao();
        shown = proporcao;
        trailValue = proporcao;
        Atualizar(proporcao);
        group.alpha = 0f;
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.OnChanged.RemoveListener(AoMudarVida);
            health.OnDeath.RemoveListener(AoMorrer);
        }

        if (canvasObject != null)
        {
            Destroy(canvasObject);
        }
    }

    private void AoMudarVida(int atual, int maximo)
    {
        float proporcao = Proporcao();
        if (proporcao < shown)
        {
            flashUntil = Time.time + 0.12f;
            shakeUntil = Time.time + 0.2f;
            trailWaitUntil = Time.time + trailDelay;
        }
        else
        {
            trailValue = proporcao;
        }

        shown = proporcao;
        Atualizar(proporcao);
    }

    private void AoMorrer()
    {
        diedAt = Time.time;
    }

    private void Update()
    {
        if (canvasObject == null)
        {
            return;
        }

        // Só na luta final: chefe acordado e Bip dentro da Forja Carmesim.
        // Some alguns segundos após a morte do chefe.
        bool naLuta = boss == null || (boss.wakeUp && boss.PlayerInArena);
        bool visivel = naLuta && (diedAt < 0f || Time.time - diedAt < hideAfterDeath);
        group.alpha = Mathf.MoveTowards(group.alpha, visivel ? 1f : 0f, Time.deltaTime * 2.5f);

        if (Time.time >= trailWaitUntil && trailValue > shown)
        {
            trailValue = Mathf.MoveTowards(trailValue, shown, Time.deltaTime * trailSpeed);
            Largura(trail, trailValue);
        }

        Color baseColor = (boss != null ? boss.Phase >= 2 : shown <= 0.5f) ? phaseTwoColor : fillColor;
        fillImage.color = Time.time < flashUntil ? Color.white : baseColor;

        barFrame.anchoredPosition = Time.time < shakeUntil
            ? frameRestPosition + Random.insideUnitCircle * 6f
            : frameRestPosition;
    }

    private float Proporcao()
    {
        return health.maxHealth > 0 ? Mathf.Clamp01((float)health.Current / health.maxHealth) : 0f;
    }

    private void Atualizar(float proporcao)
    {
        Largura(fill, proporcao);
        Largura(trail, trailValue);
        valueText.text = $"{health.Current} / {health.maxHealth}";
    }

    // Preenche pela âncora: funciona com Image simples, sem sprite.
    private static void Largura(RectTransform rect, float proporcao)
    {
        rect.anchorMax = new Vector2(Mathf.Clamp01(proporcao), 1f);
    }

    private void Montar()
    {
        canvasObject = new GameObject("HUD_Vida_" + bossName);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = canvasObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        Font fonte = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // Moldura na parte de baixo, centralizada.
        barFrame = Retangulo("Moldura", canvasObject.transform, new Color(0f, 0f, 0f, 0.75f));
        barFrame.anchorMin = barFrame.anchorMax = new Vector2(0.5f, 0f);
        barFrame.pivot = new Vector2(0.5f, 0f);
        barFrame.sizeDelta = new Vector2(900f, 30f);
        barFrame.anchoredPosition = frameRestPosition = new Vector2(0f, 70f);

        RectTransform area = Retangulo("Area", barFrame, new Color(0.15f, 0.02f, 0.02f, 1f));
        Esticar(area, 4f);

        trail = Retangulo("Rastro", area, trailColor);
        Esticar(trail, 0f);
        fill = Retangulo("Vida", area, fillColor);
        Esticar(fill, 0f);
        fillImage = fill.GetComponent<Image>();

        valueText = Texto("Valor", area, fonte, 18, TextAnchor.MiddleCenter);
        Esticar(valueText.rectTransform, 0f);

        Text nome = Texto("Nome", barFrame, fonte, 26, TextAnchor.LowerLeft);
        nome.text = bossName.ToUpperInvariant();
        RectTransform nomeRect = nome.rectTransform;
        nomeRect.anchorMin = new Vector2(0f, 1f);
        nomeRect.anchorMax = new Vector2(1f, 1f);
        nomeRect.pivot = new Vector2(0.5f, 0f);
        nomeRect.sizeDelta = new Vector2(0f, 36f);
        nomeRect.anchoredPosition = new Vector2(0f, 4f);
    }

    private static RectTransform Retangulo(string nome, Transform pai, Color cor)
    {
        GameObject obj = new GameObject(nome, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(pai, false);
        Image image = obj.GetComponent<Image>();
        image.color = cor;
        image.raycastTarget = false;
        return (RectTransform)obj.transform;
    }

    private static Text Texto(string nome, Transform pai, Font fonte, int tamanho, TextAnchor alinhamento)
    {
        GameObject obj = new GameObject(nome, typeof(RectTransform), typeof(Text), typeof(Outline));
        obj.transform.SetParent(pai, false);
        Text text = obj.GetComponent<Text>();
        text.font = fonte;
        text.fontSize = tamanho;
        text.alignment = alinhamento;
        text.color = Color.white;
        text.raycastTarget = false;
        obj.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        return text;
    }

    private static void Esticar(RectTransform rect, float margem)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0f, 0.5f);
        rect.offsetMin = new Vector2(margem, margem);
        rect.offsetMax = new Vector2(-margem, -margem);
    }
}
