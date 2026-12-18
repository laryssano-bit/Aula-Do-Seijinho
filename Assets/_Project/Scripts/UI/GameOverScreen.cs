using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Tela de Game Over mostrada quando o Bip morre (arte em Resources/UI/GameOver_Fundo).
// Os botões desenhados na arte viram áreas clicáveis:
//  - CONTINUE: recomeça, com o Bip de volta ao ponto de spawn e vida cheia;
//  - BACK TO TITLE (à direita): volta para a tela inicial (MainMenu).
// O jogo fica pausado enquanto a tela está aberta. Montada por código; o
// PlayerRespawn chama Show() e espera a escolha.
public class GameOverScreen : MonoBehaviour
{
    private const string ArtPath = "UI/GameOver_Fundo";
    private const float ArtWidth = 1344f;
    private const float ArtHeight = 756f;

    public static bool Showing { get; private set; }

    public float fadeTime = 0.6f;
    [Tooltip("Cena da tela inicial, aberta pelo botão BACK TO TITLE.")]
    public string menuScene = "MainMenu";

    private CanvasGroup grupo;
    private Button botaoContinuar;
    private Button botaoSair;
    private bool escolheuContinuar;
    private float escalaDeTempoAnterior = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Zerar()
    {
        Showing = false;
    }

    public static GameOverScreen Create()
    {
        GameObject obj = new GameObject("Tela_GameOver");
        return obj.AddComponent<GameOverScreen>();
    }

    private void Awake()
    {
        Montar();
        grupo.alpha = 0f;
        grupo.blocksRaycasts = false;
        grupo.interactable = false;
    }

    // Mostra a tela e espera o jogador escolher. Só volta se ele escolher
    // CONTINUE (BACK TO TITLE carrega a tela inicial). aoContinuar roda com a tela ainda cobrindo
    // tudo (ex.: levar o Bip ao spawn sem o jogador ver o teleporte).
    // derrotaFinal: acabou a segunda chance contra o chefe; o botão da tela
    // inicial já vem selecionado, para um Enter/A por reflexo não recomeçar tudo.
    public IEnumerator Show(System.Action aoContinuar = null, bool derrotaFinal = false)
    {
        Button padrao = derrotaFinal ? botaoSair : botaoContinuar;
        Showing = true;
        escolheuContinuar = false;
        escalaDeTempoAnterior = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        GarantirEventSystem();

        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            grupo.alpha = t / fadeTime;
            yield return null;
        }

        grupo.alpha = 1f;
        grupo.blocksRaycasts = true;
        grupo.interactable = true;
        Selecionar(padrao);

        while (!escolheuContinuar)
        {
            // Teclado/controle: se nada estiver selecionado, volta ao botão padrão.
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null &&
                (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame ||
                 Gamepad.current != null && Gamepad.current.dpad.ReadValue() != Vector2.zero))
            {
                Selecionar(padrao);
            }

            yield return null;
        }

        grupo.blocksRaycasts = false;
        grupo.interactable = false;
        aoContinuar?.Invoke();
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            grupo.alpha = 1f - t / fadeTime;
            yield return null;
        }

        grupo.alpha = 0f;
        Selecionar(null);
        Time.timeScale = escalaDeTempoAnterior;
        Showing = false;
    }

    private void Continuar()
    {
        if (!grupo.interactable)
        {
            return;
        }

        escolheuContinuar = true;
    }

    private void Sair()
    {
        if (!grupo.interactable)
        {
            return;
        }

        grupo.interactable = false;
        Time.timeScale = 1f;
        Showing = false;
        // Volta para a tela inicial. O save anterior (de antes da morte) continua
        // valendo para o CONTINUAR do menu.
        Debug.Log("Game Over: voltando para a tela inicial.", this);
        UnityEngine.SceneManagement.SceneManager.LoadScene(menuScene);
    }

    private void OnDestroy()
    {
        if (Showing)
        {
            Time.timeScale = escalaDeTempoAnterior;
            Showing = false;
        }
    }

    private void Montar()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 85; // acima da tela preta da morte e do HUD
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        grupo = gameObject.AddComponent<CanvasGroup>();

        // Fundo preto atrás (bordas de telas com outra proporção).
        GameObject preto = new GameObject("Preto", typeof(RectTransform), typeof(Image));
        preto.transform.SetParent(transform, false);
        Esticar((RectTransform)preto.transform);
        preto.GetComponent<Image>().color = Color.black;

        // Arte cobrindo a tela inteira, sempre com a proporção da imagem, para
        // as áreas clicáveis ficarem em cima dos botões desenhados.
        GameObject arte = new GameObject("Arte", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
        arte.transform.SetParent(transform, false);
        Image imagem = arte.GetComponent<Image>();
        imagem.sprite = CarregarArte();
        imagem.color = imagem.sprite != null ? Color.white : new Color(0.15f, 0.02f, 0.02f);
        imagem.raycastTarget = false;
        AspectRatioFitter fitter = arte.GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = ArtWidth / ArtHeight;

        // Posições em pixels da arte (1344x756), y medido de cima.
        botaoContinuar = CriarBotao("Botao_Continue", arte.transform, new Rect(668f, 218f, 170f, 58f),
            new Color(1f, 0.75f, 0.3f));
        botaoSair = CriarBotao("Botao_Sair", arte.transform, new Rect(843f, 218f, 192f, 58f),
            new Color(0.35f, 0.85f, 1f));
        botaoContinuar.onClick.AddListener(Continuar);
        botaoSair.onClick.AddListener(Sair);

        botaoContinuar.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit, selectOnRight = botaoSair, selectOnLeft = botaoSair
        };
        botaoSair.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit, selectOnLeft = botaoContinuar, selectOnRight = botaoContinuar
        };

        if (imagem.sprite == null)
        {
            // Sem a arte: rótulos simples para a tela continuar usável.
            Rotulo(botaoContinuar.transform, "CONTINUE");
            Rotulo(botaoSair.transform, "BACK TO TITLE");
        }
    }

    private static Sprite CarregarArte()
    {
        Sprite sprite = Resources.Load<Sprite>(ArtPath);
        if (sprite != null)
        {
            return sprite;
        }

        Texture2D textura = Resources.Load<Texture2D>(ArtPath);
        if (textura == null)
        {
            Debug.LogWarning($"Arte do Game Over não encontrada em Resources/{ArtPath}.");
            return null;
        }

        return Sprite.Create(textura, new Rect(0f, 0f, textura.width, textura.height), new Vector2(0.5f, 0.5f));
    }

    // Botão transparente sobre o desenho: brilha ao passar o mouse/selecionar.
    private static Button CriarBotao(string nome, Transform arte, Rect px, Color brilho)
    {
        GameObject obj = new GameObject(nome, typeof(RectTransform), typeof(Image), typeof(Button));
        obj.transform.SetParent(arte, false);
        RectTransform rect = (RectTransform)obj.transform;
        rect.anchorMin = new Vector2(px.xMin / ArtWidth, 1f - px.yMax / ArtHeight);
        rect.anchorMax = new Vector2(px.xMax / ArtWidth, 1f - px.yMin / ArtHeight);
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        Image img = obj.GetComponent<Image>();
        img.color = Color.white;
        Button botao = obj.GetComponent<Button>();
        botao.targetGraphic = img;
        ColorBlock cores = botao.colors;
        cores.normalColor = new Color(brilho.r, brilho.g, brilho.b, 0f);
        cores.highlightedColor = new Color(brilho.r, brilho.g, brilho.b, 0.3f);
        cores.selectedColor = new Color(brilho.r, brilho.g, brilho.b, 0.3f);
        cores.pressedColor = new Color(brilho.r, brilho.g, brilho.b, 0.55f);
        cores.disabledColor = new Color(0f, 0f, 0f, 0f);
        cores.colorMultiplier = 1f;
        cores.fadeDuration = 0.08f;
        botao.colors = cores;
        obj.AddComponent<MenuButtonFx>();
        return botao;
    }

    private static void Rotulo(Transform pai, string texto)
    {
        GameObject obj = new GameObject("Texto", typeof(RectTransform), typeof(Text));
        obj.transform.SetParent(pai, false);
        Esticar((RectTransform)obj.transform);
        Text t = obj.GetComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = texto;
        t.fontSize = 28;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.raycastTarget = false;
    }

    private static void Selecionar(Selectable alvo)
    {
        if (EventSystem.current == null)
        {
            return;
        }

        EventSystem.current.SetSelectedGameObject(null);
        if (alvo != null)
        {
            EventSystem.current.SetSelectedGameObject(alvo.gameObject);
        }
    }

    private static void GarantirEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null)
        {
            return;
        }

        GameObject sistema = new GameObject("EventSystem");
        sistema.AddComponent<EventSystem>();
        sistema.AddComponent<InputSystemUIInputModule>();
    }

    private static void Esticar(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
