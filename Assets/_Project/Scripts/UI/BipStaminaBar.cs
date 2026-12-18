using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Barra de stamina do Bip, logo abaixo da barra de vida do HUD, no mesmo
// estilo (fundo escuro, preenchimento colorido), um pouco mais fina.
// - Amarelo-dourado normal; laranja apagado quando o Bip está exausto.
// - Uma faixa clara mostra o gasto recente descendo devagar.
// - Pisca em vermelho ao tentar dash/corrida sem stamina.
// Criada sozinha ao carregar a cena, sem precisar mexer na cena.
public class BipStaminaBar : MonoBehaviour
{
    public Color fillColor = new Color(1f, 0.82f, 0.2f, 1f);
    public Color exhaustedColor = new Color(0.85f, 0.45f, 0.1f, 0.75f);
    public Color deniedColor = new Color(1f, 0.2f, 0.15f, 1f);
    public Color trailColor = new Color(1f, 1f, 1f, 0.45f);
    [Tooltip("Tamanho das barras de vida e stamina e dos ícones (1 = original).")]
    public float hudScale = 1.5f;
    [Tooltip("Altura em relação à barra de vida.")]
    public float heightFraction = 0.6f;
    public float gap = 6f;

    [Header("Ícones (vida e stamina)")]
    public float healthIconSize = 30f;
    public float staminaIconSize = 24f;
    [Tooltip("Espaço entre o ícone e a barra.")]
    public float iconGap = 8f;

    private BipStamina stamina;
    private RectTransform barra;
    private RectTransform preenchimento;
    private RectTransform rastro;
    private Image imagemPreenchimento;
    private float rastroValor = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        if (BipLocator.FindRoot() == null || FindAnyObjectByType<BipStaminaBar>() != null)
        {
            return;
        }

        RectTransform vida = BarraDeVidaDoHud();
        Transform pai = vida != null ? vida.parent : CriarCanvas();
        BipStaminaBar barra = new GameObject("BarraDeStamina", typeof(RectTransform)).AddComponent<BipStaminaBar>();
        barra.transform.SetParent(pai, false);
        barra.Montar(vida);
    }

    // A barra de vida do Bip no HUD: HealthBar fora de personagem, em canvas de tela.
    private static RectTransform BarraDeVidaDoHud()
    {
        foreach (HealthBar hb in FindObjectsByType<HealthBar>(FindObjectsInactive.Exclude))
        {
            if (hb.faceCamera || hb.GetComponentInParent<Health>() != null)
            {
                continue;
            }

            Canvas canvas = hb.GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode != RenderMode.WorldSpace)
            {
                return hb.transform as RectTransform;
            }
        }

        return null;
    }

    private static Transform CriarCanvas()
    {
        GameObject obj = new GameObject("HUD_Stamina", typeof(RectTransform));
        Canvas canvas = obj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = obj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return obj.transform;
    }

    private void Montar(RectTransform vida)
    {
        barra = (RectTransform)transform;
        Color fundo = new Color(0.06f, 0.1f, 0.14f, 0.9f);

        // Abre espaço à esquerda para os ícones, sem sair da margem do HUD.
        float escala = Mathf.Max(0.5f, hudScale);
        float iconeVida = healthIconSize * escala;
        float iconeStamina = staminaIconSize * escala;
        float coluna = Mathf.Max(iconeVida, iconeStamina);
        float espacoDosIcones = coluna + iconGap;

        if (vida != null && vida.anchorMin == vida.anchorMax)
        {
            // Cresce para a direita e para baixo: o canto de cima fica no lugar.
            Vector2 aumento = vida.sizeDelta * (escala - 1f);
            vida.sizeDelta += aumento;
            vida.anchoredPosition += new Vector2(
                aumento.x * vida.pivot.x + espacoDosIcones,
                -aumento.y * (1f - vida.pivot.y));
            HudIcons.Criar(vida, HudIcons.HealthPath, iconeVida, coluna, iconGap);

            // Mesma âncora/pivô/largura da vida, logo abaixo dela.
            float h = vida.rect.height;
            float hs = Mathf.Max(8f, h * heightFraction);
            float py = vida.pivot.y;
            float topoDaStamina = vida.anchoredPosition.y - h * py - gap;
            barra.anchorMin = vida.anchorMin;
            barra.anchorMax = vida.anchorMax;
            barra.pivot = vida.pivot;
            barra.sizeDelta = new Vector2(vida.rect.width, hs);
            barra.anchoredPosition = new Vector2(vida.anchoredPosition.x, topoDaStamina - hs * (1f - py));

            Image fundoDaVida = vida.GetComponent<Image>();
            if (fundoDaVida != null)
            {
                fundo = fundoDaVida.color;
            }
        }
        else
        {
            // Sem barra de vida encontrada: canto superior esquerdo, onde ela fica.
            barra.anchorMin = barra.anchorMax = new Vector2(0f, 1f);
            barra.pivot = new Vector2(0f, 1f);
            barra.sizeDelta = new Vector2(360f, 17f) * escala;
            barra.anchoredPosition = new Vector2(32f + espacoDosIcones, -66f);
        }

        Image imagemFundo = gameObject.AddComponent<Image>();
        imagemFundo.color = fundo;
        imagemFundo.raycastTarget = false;

        RectTransform area = Retangulo("Area", barra);
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.offsetMin = new Vector2(3f, 3f);
        area.offsetMax = new Vector2(-3f, -3f);

        rastro = Retangulo("Gasto", area);
        Image imagemRastro = rastro.gameObject.AddComponent<Image>();
        imagemRastro.color = trailColor;
        imagemRastro.raycastTarget = false;

        preenchimento = Retangulo("Fill", area);
        imagemPreenchimento = preenchimento.gameObject.AddComponent<Image>();
        imagemPreenchimento.color = fillColor;
        imagemPreenchimento.raycastTarget = false;

        Ajustar(rastro, 1f);
        Ajustar(preenchimento, 1f);

        HudIcons.Criar(barra, HudIcons.StaminaPath, iconeStamina, coluna, iconGap);
    }

    private static RectTransform Retangulo(string nome, Transform pai)
    {
        RectTransform r = new GameObject(nome, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(pai, false);
        return r;
    }

    // Largura proporcional via âncoras (não precisa de sprite).
    private static void Ajustar(RectTransform r, float fracao)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = new Vector2(Mathf.Clamp01(fracao), 1f);
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    private void LateUpdate()
    {
        if (stamina == null)
        {
            stamina = BipStamina.Of(BipLocator.FindRoot());
            if (stamina == null)
            {
                return;
            }
        }

        float valor = stamina.Fraction;
        Ajustar(preenchimento, valor);

        // A faixa de gasto alcança o valor devagar (ou acompanha na recarga).
        rastroValor = valor >= rastroValor
            ? valor
            : Mathf.MoveTowards(rastroValor, valor, 0.6f * Time.unscaledDeltaTime);
        Ajustar(rastro, rastroValor);

        Color cor = stamina.Exhausted ? exhaustedColor : fillColor;
        float desdeNegado = Time.time - stamina.LastDeniedTime;
        if (desdeNegado < 0.4f)
        {
            float pisca = Mathf.Abs(Mathf.Sin(desdeNegado * Mathf.PI * 5f));
            cor = Color.Lerp(cor, deniedColor, pisca);
        }

        imagemPreenchimento.color = cor;
    }
}
