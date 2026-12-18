using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Controles de toque do celular: analógico à esquerda, arrastar à direita para
// girar a câmera e botões de ação. Eles imitam um gamepad, então os scripts do
// Bip leem as mesmas ações de sempre. Aparecem sozinhos no celular; no Editor,
// com BipRPG > Mobile > Testar Toque no Editor.
public class TouchControls : MonoBehaviour
{
    public const string EditorPref = "bip.testarToque";

    private static readonly Color CorBotao = new Color(0.05f, 0.12f, 0.2f, 0.55f);
    private static readonly Color CorPulso = new Color(0.1f, 0.5f, 0.68f, 0.65f);

    // O jogo está sendo controlado por toque.
    public static bool Ativo { get; private set; }

    // Um toque novo em qualquer lugar (avança falas e cutscenes).
    public static bool TocouNaTela =>
        Ativo && ((Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) ||
                  (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame));

    private CanvasGroup grupo;
    private RectTransform area;
    private Image pulso;
    private Sprite circulo;
    private Texture2D textura;
    private Font fonte;
    private Rect areaSegura;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        Ativo = UnityEngine.Device.Application.isMobilePlatform;
#if UNITY_EDITOR
        Ativo |= UnityEditor.EditorPrefs.GetBool(EditorPref, false);
#endif
        if (UnityEngine.Device.Application.isMobilePlatform)
        {
            Application.targetFrameRate = 60; // o padrão do celular é 30
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        if (Ativo && BipLocator.FindRoot() != null && FindAnyObjectByType<TouchControls>() == null)
        {
            new GameObject("Controles_Toque").AddComponent<TouchControls>();
        }
    }

    private void Awake()
    {
        fonte = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        circulo = CriarCirculo();
        if (FindAnyObjectByType<EventSystem>() == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        Montar();
    }

    // Tocar num botão da tela não pode valer também como Golpe (toque em
    // qualquer lugar) nem como Pulso (clique).
    private void OnEnable()
    {
        Ligacao("Attack", "<Touchscreen>", false);
        Ligacao("Pulse", "<Mouse>", false);
    }

    private void OnDisable()
    {
        Ligacao("Attack", "<Touchscreen>", true);
        Ligacao("Pulse", "<Mouse>", true);
    }

    private void OnDestroy()
    {
        Destroy(circulo);
        Destroy(textura);
    }

    private static void Ligacao(string nome, string dispositivo, bool ligada)
    {
        InputAction acao = InputSystem.actions != null ? InputSystem.actions.FindAction(nome) : null;
        if (acao == null)
        {
            return;
        }

        for (int i = 0; i < acao.bindings.Count; i++)
        {
            if (!acao.bindings[i].path.StartsWith(dispositivo))
            {
                continue;
            }

            if (ligada)
            {
                acao.RemoveBindingOverride(i);
            }
            else
            {
                acao.ApplyBindingOverride(i, "");
            }
        }
    }

    private void Update()
    {
        // Somem em conversas, cutscenes, pausa e telas de fim.
        bool mostrar = Time.timeScale > 0f && !PauseMenuHud.BloqueiaComandos &&
                       !GameOverScreen.Showing && !VictoryScreen.Showing &&
                       !BossIntroCinematic.Playing && !BipAwakening.Playing &&
                       !(DialogueUI.Instance != null && DialogueUI.Instance.Busy);
        grupo.alpha = mostrar ? 1f : 0f;
        grupo.blocksRaycasts = mostrar;

        Color cor = CorPulso;
        cor.a *= QuestFlags.HasLightPulse ? 1f : 0.35f; // apagado até o Lumen ensinar
        pulso.color = cor;

        if (areaSegura != Screen.safeArea)
        {
            AplicarAreaSegura();
        }
    }

    // Fica fora do recorte da câmera e das bordas curvas.
    private void AplicarAreaSegura()
    {
        areaSegura = Screen.safeArea;
        Vector2 tela = new Vector2(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
        area.anchorMin = areaSegura.min / tela;
        area.anchorMax = areaSegura.max / tela;
        area.offsetMin = Vector2.zero;
        area.offsetMax = Vector2.zero;
    }

    // ---------- Montagem ----------

    private void Montar()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60; // acima do HUD, abaixo da pausa
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f; // telas largas: o tamanho segue a altura
        gameObject.AddComponent<GraphicRaycaster>();
        grupo = gameObject.AddComponent<CanvasGroup>();

        area = Retangulo("Area", transform);
        area.gameObject.SetActive(false); // liga depois de tudo configurado
        AplicarAreaSegura();

        // Metade direita: arrastar gira a câmera. Fica atrás dos botões.
        RectTransform olhar = Retangulo("Olhar", area);
        olhar.anchorMin = new Vector2(0.42f, 0f);
        olhar.anchorMax = Vector2.one;
        olhar.offsetMin = Vector2.zero;
        olhar.offsetMax = Vector2.zero;
        olhar.gameObject.AddComponent<Image>().color = Color.clear;
        olhar.gameObject.AddComponent<TouchLookArea>();

        MontarAnalogico();

        Vector2 esquerda = Vector2.zero;
        Vector2 direita = new Vector2(1f, 0f);
        RectTransform correr = Circulo("Correr", area, esquerda, new Vector2(480f, 230f), 130f, CorBotao, "CORRER");
        TouchToggleButton alternar = correr.gameObject.AddComponent<TouchToggleButton>();
        alternar.controlPath = "<Gamepad>/leftStickPress";
        alternar.fundo = correr.GetComponent<Image>();

        RectTransform botaoPulso = Botao("Pulso", direita, new Vector2(-190f, 200f), 210f, "PULSO", "<Gamepad>/rightTrigger");
        botaoPulso.gameObject.AddComponent<TouchLookArea>(); // mira enquanto carrega
        pulso = botaoPulso.GetComponent<Image>();
        Botao("Golpe", direita, new Vector2(-400f, 130f), 150f, "GOLPE", "<Gamepad>/buttonWest");
        Botao("Dash", direita, new Vector2(-400f, 310f), 135f, "DASH", "<Gamepad>/rightShoulder");
        Botao("Pulo", direita, new Vector2(-190f, 405f), 145f, "PULO", "<Gamepad>/buttonSouth");
        Botao("Agachar", direita, new Vector2(-560f, 205f), 120f, "AGACHAR", "<Gamepad>/buttonEast");
        Botao("Falar", direita, new Vector2(-590f, 355f), 130f, "FALAR", "<Gamepad>/buttonNorth");

        // A pausa antiga (PauseMenuHud) já tem o próprio botão MENU na tela.
        if (FindAnyObjectByType<PauseMenu>() != null)
        {
            Botao("Pausa", new Vector2(0.5f, 1f), new Vector2(0f, -70f), 100f, "PAUSA", "<Gamepad>/start");
        }

        area.gameObject.SetActive(true);
    }

    private void MontarAnalogico()
    {
        RectTransform baseAnalogico = Circulo("Analogico", area, Vector2.zero, new Vector2(240f, 240f), 300f,
            new Color(0.05f, 0.12f, 0.2f, 0.4f), "");
        baseAnalogico.GetComponent<Image>().raycastTarget = false;
        RectTransform pino = Circulo("Pino", baseAnalogico, new Vector2(0.5f, 0.5f), Vector2.zero, 130f,
            new Color(0.35f, 0.85f, 1f, 0.7f), "");
        pino.GetComponent<Image>().raycastPadding = Vector4.one * -90f; // o dedo pega em volta do pino
        OnScreenStick analogico = pino.gameObject.AddComponent<OnScreenStick>();
        analogico.controlPath = "<Gamepad>/leftStick";
        analogico.movementRange = 105f;
    }

    private RectTransform Botao(string nome, Vector2 ancora, Vector2 posicao, float tamanho, string rotulo, string controle)
    {
        RectTransform r = Circulo(nome, area, ancora, posicao, tamanho, CorBotao, rotulo);
        r.gameObject.AddComponent<OnScreenButton>().controlPath = controle;
        return r;
    }

    private RectTransform Circulo(string nome, Transform pai, Vector2 ancora, Vector2 posicao, float tamanho,
        Color cor, string rotulo)
    {
        RectTransform r = Retangulo(nome, pai);
        r.anchorMin = r.anchorMax = ancora;
        r.anchoredPosition = posicao;
        r.sizeDelta = Vector2.one * tamanho;
        Image imagem = r.gameObject.AddComponent<Image>();
        imagem.sprite = circulo;
        imagem.color = cor;

        if (rotulo.Length > 0)
        {
            Text texto = Retangulo("Texto", r).gameObject.AddComponent<Text>();
            texto.rectTransform.anchorMin = Vector2.zero;
            texto.rectTransform.anchorMax = Vector2.one;
            texto.rectTransform.offsetMin = Vector2.zero;
            texto.rectTransform.offsetMax = Vector2.zero;
            texto.font = fonte;
            texto.fontStyle = FontStyle.Bold;
            texto.fontSize = Mathf.RoundToInt(Mathf.Min(38f, tamanho * 1.25f / rotulo.Length));
            texto.alignment = TextAnchor.MiddleCenter;
            texto.horizontalOverflow = HorizontalWrapMode.Overflow;
            texto.color = new Color(1f, 1f, 1f, 0.9f);
            texto.text = rotulo;
            texto.raycastTarget = false;
        }

        return r;
    }

    private static RectTransform Retangulo(string nome, Transform pai)
    {
        RectTransform r = new GameObject(nome, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(pai, false);
        return r;
    }

    // Disco com a borda mais clara, desenhado por código.
    private Sprite CriarCirculo()
    {
        const int lado = 128;
        textura = new Texture2D(lado, lado, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Color32[] pixels = new Color32[lado * lado];
        float meio = (lado - 1) * 0.5f;
        for (int y = 0; y < lado; y++)
        {
            for (int x = 0; x < lado; x++)
            {
                float d = Mathf.Sqrt((x - meio) * (x - meio) + (y - meio) * (y - meio));
                float alfa = Mathf.Clamp01(meio - d) * (d > meio - 6f ? 1f : 0.75f);
                pixels[y * lado + x] = new Color32(255, 255, 255, (byte)(alfa * 255f));
            }
        }

        textura.SetPixels32(pixels);
        textura.Apply();
        return Sprite.Create(textura, new Rect(0f, 0f, lado, lado), Vector2.one * 0.5f);
    }
}
