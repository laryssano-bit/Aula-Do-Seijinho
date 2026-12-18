using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Menu principal. A arte de fundo já traz os botões desenhados; por cima de
// cada um há uma área clicável (Button) que brilha ao ser selecionada.
// JOGAR: começa do zero. CONTINUAR: carrega o progresso salvo (apagado se não
// houver). OPÇÕES: volume, tela cheia e qualidade. SAIR: fecha o jogo.
// CRÉDITOS: mostra o painel de créditos (menu da beta, criado pelo BetaSetup).
// Botões e painéis são opcionais: cada cena de menu liga só os que tem.
// Funciona com mouse, teclado (setas + Enter, Esc volta) e controle (A / B).
public class MainMenu : MonoBehaviour
{
    [Header("Cena do jogo")]
    public string gameScene = "SampleScene";

    [Header("Botões")]
    public Button playButton;
    public Button continueButton;
    public Button optionsButton;
    public Button quitButton;

    [Header("Créditos")]
    public Button creditsButton;
    public GameObject creditsPanel;
    public Button creditsBackButton;

    [Header("Opções")]
    public GameObject optionsPanel;
    public Slider volumeSlider;
    public Toggle fullscreenToggle;
    public TMP_Dropdown qualityDropdown;
    public Button backButton;

    [Header("Tutorial")]
    public Button tutorialButton;
    public GameObject tutorialPanel;
    public TMP_Text tutorialTitle;
    public TMP_Text tutorialBody;
    public TMP_Text tutorialPageLabel;
    public Button tutorialPrevButton;
    public Button tutorialNextButton;
    public Button tutorialBackButton;
    public TutorialPage[] tutorialPages;

    [Header("Transição")]
    public CanvasGroup fade;
    public float fadeTime = 0.6f;

    [System.Serializable]
    public class TutorialPage
    {
        public string title;
        [TextArea(4, 12)] public string body;
    }

    private bool saindo;
    private int paginaAtual;

    private void Awake()
    {
        Ligar(playButton, StartGame);
        Ligar(continueButton, Continuar);
        Ligar(optionsButton, AbrirOpcoes);
        Ligar(creditsButton, OpenCredits);
        Ligar(creditsBackButton, CloseCredits);
        Ligar(quitButton, QuitGame);
        Ligar(backButton, FecharOpcoes);

        // O tutorial agora é jogado na vila (VillageTutorial): o botão TUTORIAL
        // da tela de título some.
        if (tutorialButton != null)
        {
            Transform raizDoBotao = tutorialButton.transform.parent != null &&
                                    tutorialButton.transform.parent.name == "Botao_Tutorial"
                ? tutorialButton.transform.parent
                : tutorialButton.transform;
            raizDoBotao.gameObject.SetActive(false);
            tutorialButton = null;
        }

        if (tutorialButton != null)
        {
            tutorialButton.onClick.AddListener(AbrirTutorial);
            tutorialPrevButton.onClick.AddListener(() => MostrarPagina(paginaAtual - 1));
            tutorialNextButton.onClick.AddListener(() => MostrarPagina(paginaAtual + 1));
            tutorialBackButton.onClick.AddListener(FecharTutorial);
        }

        if (optionsPanel == null)
        {
            return; // menu sem opções (beta)
        }

        qualityDropdown.ClearOptions();
        qualityDropdown.AddOptions(new System.Collections.Generic.List<string>(QualitySettings.names));

        volumeSlider.onValueChanged.AddListener(v => { GameOptions.Volume = v; });
        fullscreenToggle.onValueChanged.AddListener(v => { GameOptions.Fullscreen = v; });
        qualityDropdown.onValueChanged.AddListener(v => { GameOptions.Quality = v; });
    }

    private static void Ligar(Button botao, UnityEngine.Events.UnityAction acao)
    {
        if (botao != null)
        {
            botao.onClick.AddListener(acao);
        }
    }

    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (continueButton != null)
        {
            continueButton.interactable = GameSave.HasSave;
        }

        if (optionsPanel != null)
        {
            optionsPanel.SetActive(false);
        }

        if (creditsPanel != null)
        {
            creditsPanel.SetActive(false);
        }

        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(false);
        }
        if (fade != null)
        {
            fade.alpha = 1f;
            fade.blocksRaycasts = false;
            StartCoroutine(Fade(0f));
        }

        Selecionar(playButton);
    }

    private void Update()
    {
        // Esc ou B fecha o painel aberto.
        bool voltar = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                      (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        if (voltar && OpcoesAbertas)
        {
            FecharOpcoes();
        }
        else if (voltar && CreditosAbertos)
        {
            CloseCredits();
        }
        else if (voltar && TutorialAberto)
        {
            FecharTutorial();
        }

        // No tutorial, setas esquerda/direita (ou LB/RB) trocam de página.
        if (TutorialAberto)
        {
            bool anterior = (Keyboard.current != null && Keyboard.current.leftArrowKey.wasPressedThisFrame) ||
                            (Gamepad.current != null && Gamepad.current.leftShoulder.wasPressedThisFrame);
            bool proxima = (Keyboard.current != null && Keyboard.current.rightArrowKey.wasPressedThisFrame) ||
                           (Gamepad.current != null && Gamepad.current.rightShoulder.wasPressedThisFrame);
            if (anterior) MostrarPagina(paginaAtual - 1);
            if (proxima) MostrarPagina(paginaAtual + 1);
        }

        // Se nada estiver selecionado (clique fora), teclado/controle voltam ao menu.
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null && !saindo)
        {
            bool navegou = (Keyboard.current != null &&
                            (Keyboard.current.upArrowKey.wasPressedThisFrame || Keyboard.current.downArrowKey.wasPressedThisFrame ||
                             Keyboard.current.wKey.wasPressedThisFrame || Keyboard.current.sKey.wasPressedThisFrame)) ||
                           (Gamepad.current != null && Gamepad.current.leftStick.ReadValue().sqrMagnitude > 0.25f);
            if (navegou)
            {
                Selecionar(OpcoesAbertas ? volumeSlider
                         : CreditosAbertos ? creditsBackButton
                         : TutorialAberto ? tutorialNextButton
                         : (Selectable)playButton);
            }
        }
    }

    // Jogo novo: o GameSave.NewGame zera o progresso (QuestFlags, Checkpoint e
    // jogo salvo) e carrega a cena do jogo.
    public void StartGame()
    {
        if (saindo) return;
        StartCoroutine(Trocar(() =>
        {
            BipAwakening.Pedir(); // jogo novo começa com o Bip despertando
            GameSave.NewGame(gameScene);
        }, comCutscene: true));
    }

    private void Continuar()
    {
        if (saindo || !GameSave.HasSave) return;
        StartCoroutine(Trocar(() => GameSave.Continue(), comCutscene: true));
    }

    private void AbrirOpcoes()
    {
        volumeSlider.SetValueWithoutNotify(GameOptions.Volume);
        fullscreenToggle.SetIsOnWithoutNotify(GameOptions.Fullscreen);
        qualityDropdown.SetValueWithoutNotify(GameOptions.Quality);
        qualityDropdown.RefreshShownValue();
        optionsPanel.SetActive(true);
        DefinirMenuInterativo(false);
        Selecionar(volumeSlider);
    }

    private void FecharOpcoes()
    {
        if (qualityDropdown.IsExpanded)
        {
            qualityDropdown.Hide();
            return;
        }

        optionsPanel.SetActive(false);
        DefinirMenuInterativo(true);
        Selecionar(optionsButton);
    }

    public void OpenCredits()
    {
        if (saindo || creditsPanel == null) return;
        creditsPanel.SetActive(true);
        DefinirMenuInterativo(false);
        Selecionar(creditsBackButton);
    }

    public void CloseCredits()
    {
        if (creditsPanel == null) return;
        creditsPanel.SetActive(false);
        DefinirMenuInterativo(true);
        Selecionar(creditsButton);
    }

    // Fecha o jogo; no Editor, para o Play.
    public void QuitGame()
    {
        if (saindo) return;
        StartCoroutine(Trocar(() =>
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }));
    }

    private bool OpcoesAbertas => optionsPanel != null && optionsPanel.activeSelf;
    private bool CreditosAbertos => creditsPanel != null && creditsPanel.activeSelf;
    private bool TutorialAberto => tutorialPanel != null && tutorialPanel.activeSelf;

    private void AbrirTutorial()
    {
        if (tutorialPages == null || tutorialPages.Length == 0)
        {
            Debug.LogWarning("O tutorial não tem páginas; preencha Tutorial Pages no MainMenu.", this);
            return;
        }

        tutorialPanel.SetActive(true);
        DefinirMenuInterativo(false);
        MostrarPagina(0);
    }

    private void FecharTutorial()
    {
        tutorialPanel.SetActive(false);
        DefinirMenuInterativo(true);
        Selecionar(tutorialButton);
    }

    private void MostrarPagina(int indice)
    {
        if (tutorialPages == null || tutorialPages.Length == 0)
        {
            return;
        }

        paginaAtual = Mathf.Clamp(indice, 0, tutorialPages.Length - 1);
        TutorialPage pagina = tutorialPages[paginaAtual];
        tutorialTitle.text = pagina.title;
        tutorialBody.text = pagina.body;
        tutorialPageLabel.text = $"{paginaAtual + 1} / {tutorialPages.Length}";

        bool primeira = paginaAtual == 0;
        bool ultima = paginaAtual == tutorialPages.Length - 1;
        tutorialPrevButton.interactable = !primeira;
        tutorialNextButton.interactable = !ultima;

        // Mantém a seleção num botão que ainda funciona.
        GameObject selecionado = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        bool selecaoValida = selecionado != null && selecionado.TryGetComponent(out Selectable s) &&
                             s.IsInteractable() && selecionado.transform.IsChildOf(tutorialPanel.transform);
        if (!selecaoValida)
        {
            Selecionar(ultima ? tutorialBackButton : tutorialNextButton);
        }
    }

    // Os botões do menu não respondem enquanto um painel está aberto.
    private void DefinirMenuInterativo(bool ligado)
    {
        Habilitar(playButton, ligado);
        Habilitar(continueButton, ligado && GameSave.HasSave);
        Habilitar(optionsButton, ligado);
        Habilitar(creditsButton, ligado);
        Habilitar(quitButton, ligado);
        Habilitar(tutorialButton, ligado);
    }

    private static void Habilitar(Button botao, bool ligado)
    {
        if (botao != null)
        {
            botao.interactable = ligado;
        }
    }

    private void Selecionar(Selectable alvo)
    {
        if (EventSystem.current != null && alvo != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(alvo.gameObject);
        }
    }

    private IEnumerator Trocar(System.Action depois, bool comCutscene = false)
    {
        saindo = true;
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        if (fade != null)
        {
            fade.blocksRaycasts = true;
            yield return Fade(1f);
        }

        // Jogar e Continuar passam pela cutscene de abertura antes do jogo.
        if (comCutscene)
        {
            yield return IntroCutscene.Tocar();
        }

        depois();
    }

    private IEnumerator Fade(float alvo)
    {
        float inicio = fade.alpha;
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            fade.alpha = Mathf.Lerp(inicio, alvo, t / fadeTime);
            yield return null;
        }

        fade.alpha = alvo;
    }
}

// Opções guardadas em PlayerPrefs e aplicadas ao abrir o jogo (menu ou fase).
public static class GameOptions
{
    private const string Prefixo = "bip.opcoes.";

    public static float Volume
    {
        get => PlayerPrefs.GetFloat(Prefixo + "volume", 1f);
        set
        {
            PlayerPrefs.SetFloat(Prefixo + "volume", Mathf.Clamp01(value));
            AudioListener.volume = Mathf.Clamp01(value);
        }
    }

    public static bool Fullscreen
    {
        get => PlayerPrefs.GetInt(Prefixo + "telaCheia", Screen.fullScreen ? 1 : 0) == 1;
        set
        {
            PlayerPrefs.SetInt(Prefixo + "telaCheia", value ? 1 : 0);
            Screen.fullScreen = value;
        }
    }

    public static int Quality
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(Prefixo + "qualidade", QualitySettings.GetQualityLevel()),
                           0, QualitySettings.names.Length - 1);
        set
        {
            PlayerPrefs.SetInt(Prefixo + "qualidade", value);
            QualitySettings.SetQualityLevel(value, true);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Aplicar()
    {
        AudioListener.volume = Volume;
        if (PlayerPrefs.HasKey(Prefixo + "qualidade"))
        {
            QualitySettings.SetQualityLevel(Quality, true);
        }

        if (PlayerPrefs.HasKey(Prefixo + "telaCheia"))
        {
            Screen.fullScreen = Fullscreen;
        }
    }
}
