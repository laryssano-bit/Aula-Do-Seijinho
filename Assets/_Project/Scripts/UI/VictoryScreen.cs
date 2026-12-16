using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Tela de Vitória (arte em Resources/UI/Vitoria_Fundo) mostrada quando o Bip
// derrota o Imperador Rubro.
// O botão MAIN MENU desenhado na arte volta ao menu principal e reinicia todo
// o percurso: o progresso salvo é apagado, então o próximo JOGAR recarrega a
// cena do zero, com as Sentinelas vivas de novo, o Imperador Rubro dormindo
// (primeiro estado), o portão do pátio fechado e o Pulso de Luz por ganhar.
// Instala-se sozinha em toda cena que tem um BossController; nada a montar na cena.
public class VictoryScreen : MonoBehaviour
{
    private const string ArtPath = "UI/Vitoria_Fundo";
    private const float ArtWidth = 1344f;
    private const float ArtHeight = 756f;

    public static bool Showing { get; private set; }

    public string menuScene = "MainMenu";
    [Tooltip("Segundos entre a morte do chefe e a tela de vitória (deixa ver a queda e o núcleo).")]
    public float delayAfterBossDeath = 3.5f;
    public float fadeTime = 0.8f;

    private Health bossHealth;
    private CanvasGroup grupo;
    private Button botaoMenu;
    private bool saindo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Zerar()
    {
        Showing = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        foreach (BossController chefe in FindObjectsByType<BossController>(FindObjectsInactive.Exclude))
        {
            Health vida = chefe.GetComponent<Health>();
            if (vida == null)
            {
                continue;
            }

            VictoryScreen tela = new GameObject("Tela_Vitoria").AddComponent<VictoryScreen>();
            tela.bossHealth = vida;
            vida.OnDeath.AddListener(tela.AoChefeMorrer);
            return; // um chefe final só
        }
    }

    private void Awake()
    {
        Montar();
        grupo.alpha = 0f;
        grupo.blocksRaycasts = false;
        grupo.interactable = false;
    }

    private void OnDestroy()
    {
        if (bossHealth != null)
        {
            bossHealth.OnDeath.RemoveListener(AoChefeMorrer);
        }

        if (Showing)
        {
            Time.timeScale = 1f;
            Showing = false;
        }
    }

    private void AoChefeMorrer()
    {
        StartCoroutine(Mostrar());
    }

    private IEnumerator Mostrar()
    {
        yield return new WaitForSeconds(delayAfterBossDeath);

        // Se o Bip estiver no Game Over nessa hora, espera ele continuar.
        while (GameOverScreen.Showing)
        {
            yield return null;
        }

        Showing = true;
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
        Selecionar(botaoMenu);
        StartCoroutine(MostrarCreditos());

        while (!saindo)
        {
            // Teclado/controle: se nada estiver selecionado, volta ao botão.
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null &&
                (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame ||
                 Gamepad.current != null && Gamepad.current.dpad.ReadValue() != Vector2.zero))
            {
                Selecionar(botaoMenu);
            }

            yield return null;
        }
    }

    // MAIN MENU: apaga o progresso (o percurso recomeça do zero) e volta ao menu.
    private void VoltarAoMenu()
    {
        if (saindo || !grupo.interactable)
        {
            return;
        }

        saindo = true;
        grupo.interactable = false;

        // Sem save, o CONTINUAR do menu fica desligado e o JOGAR recarrega a
        // cena inteira: Sentinelas vivas, chefe dormindo, portão fechado.
        GameSave.Apagar();
        QuestFlags.HasLightPulse = false;
        QuestFlags.PulseTutorialDone = false;
        QuestFlags.BossDefeated = false;
        QuestFlags.HasMazeKey = false;
        QuestFlags.VillageTutorialDone = false;

        // O salvamento automático não pode gravar o percurso vencido de novo.
        Transform bip = BipLocator.FindRoot();
        BipAutoSave autoSave = bip != null ? bip.GetComponent<BipAutoSave>() : null;
        if (autoSave != null)
        {
            autoSave.enabled = false;
            Destroy(autoSave);
        }

        Time.timeScale = 1f;
        Showing = false;
        Debug.Log("Vitória: percurso reiniciado, voltando ao menu principal.", this);
        SceneManager.LoadScene(menuScene);
    }

    private void Montar()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 86; // acima do HUD e do Game Over
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        grupo = gameObject.AddComponent<CanvasGroup>();

        GameObject preto = new GameObject("Preto", typeof(RectTransform), typeof(Image));
        preto.transform.SetParent(transform, false);
        Esticar((RectTransform)preto.transform);
        preto.GetComponent<Image>().color = Color.black;

        // Arte cobrindo a tela com a proporção da imagem, para o botão clicável
        // ficar exatamente em cima do botão desenhado.
        GameObject arte = new GameObject("Arte", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
        arte.transform.SetParent(transform, false);
        Image imagem = arte.GetComponent<Image>();
        imagem.sprite = CarregarArte();
        imagem.color = imagem.sprite != null ? Color.white : new Color(0.05f, 0.1f, 0.2f);
        imagem.raycastTarget = false;
        AspectRatioFitter fitter = arte.GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = ArtWidth / ArtHeight;

        // Botão MAIN MENU da arte, em pixels (1344x756), y medido de cima.
        botaoMenu = CriarBotao("Botao_MainMenu", arte.transform, new Rect(570f, 660f, 204f, 62f),
            new Color(0.35f, 0.85f, 1f));
        botaoMenu.onClick.AddListener(VoltarAoMenu);
        botaoMenu.navigation = new Navigation { mode = Navigation.Mode.None };

        if (imagem.sprite == null)
        {
            Rotulo(botaoMenu.transform, "MENU PRINCIPAL");
        }

        creditos = CriarCreditos(arte.transform);
    }

    // Créditos no canto superior esquerdo da arte (área livre, só engrenagens).
    private const string CreditsText =
        "<size=32><color=#FFD27A>CRÉDITOS</color></size>\n" +
        "Desenvolvido por <b>Laryssa</b>\n" +
        "Projeto por <b>Eduardo Seiji</b>";
    private static readonly Rect CreditsArea = new Rect(28f, 26f, 330f, 118f); // pixels da arte, y de cima
    private const float CreditsDelay = 0.8f;
    private const float CreditsFadeTime = 1.2f;

    private CanvasGroup creditos;

    private static CanvasGroup CriarCreditos(Transform arte)
    {
        GameObject painel = new GameObject("Creditos", typeof(RectTransform), typeof(Image), typeof(Outline),
            typeof(CanvasGroup));
        painel.transform.SetParent(arte, false);
        RectTransform rect = (RectTransform)painel.transform;
        rect.anchorMin = new Vector2(CreditsArea.xMin / ArtWidth, 1f - CreditsArea.yMax / ArtHeight);
        rect.anchorMax = new Vector2(CreditsArea.xMax / ArtWidth, 1f - CreditsArea.yMin / ArtHeight);
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        Image fundo = painel.GetComponent<Image>();
        fundo.color = new Color(0.02f, 0.05f, 0.1f, 0.72f);
        fundo.raycastTarget = false;
        Outline borda = painel.GetComponent<Outline>();
        borda.effectColor = new Color(0.35f, 0.85f, 1f, 0.8f);
        borda.effectDistance = new Vector2(2f, -2f);

        GameObject textoObj = new GameObject("Texto", typeof(RectTransform), typeof(Text), typeof(Shadow));
        textoObj.transform.SetParent(painel.transform, false);
        RectTransform rt = (RectTransform)textoObj.transform;
        Esticar(rt);
        rt.offsetMin = new Vector2(16f, 8f);
        rt.offsetMax = new Vector2(-16f, -8f);
        Text texto = textoObj.GetComponent<Text>();
        texto.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        texto.fontSize = 28;
        texto.lineSpacing = 1.1f;
        texto.horizontalOverflow = HorizontalWrapMode.Overflow;
        texto.alignment = TextAnchor.MiddleLeft;
        texto.color = Color.white;
        texto.supportRichText = true;
        texto.raycastTarget = false;
        texto.text = CreditsText;
        textoObj.GetComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.9f);

        CanvasGroup grupoCreditos = painel.GetComponent<CanvasGroup>();
        grupoCreditos.alpha = 0f;
        grupoCreditos.interactable = false;
        grupoCreditos.blocksRaycasts = false;
        return grupoCreditos;
    }

    // Os créditos surgem logo depois da tela de vitória.
    private IEnumerator MostrarCreditos()
    {
        for (float t = 0f; t < CreditsDelay; t += Time.unscaledDeltaTime)
        {
            yield return null;
        }

        for (float t = 0f; t < CreditsFadeTime; t += Time.unscaledDeltaTime)
        {
            creditos.alpha = t / CreditsFadeTime;
            yield return null;
        }

        creditos.alpha = 1f;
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
            Debug.LogWarning($"Arte da Vitória não encontrada em Resources/{ArtPath}.");
            return null;
        }

        return Sprite.Create(textura, new Rect(0f, 0f, textura.width, textura.height), new Vector2(0.5f, 0.5f));
    }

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
