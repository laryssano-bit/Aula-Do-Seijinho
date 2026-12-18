using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Botão "MENU" no canto superior direito do HUD do jogo. Ao clicar (ou apertar
// Esc / Start no controle) o jogo pausa e pergunta se o jogador quer voltar ao
// menu principal; se sim, o progresso é salvo e a cena do menu é carregada.
// Aparece sozinho em toda cena que tem o Bip: a interface é montada por código,
// sem precisar mexer na cena.
public class PauseMenuHud : MonoBehaviour
{
    public string menuScene = "MainMenu";

    // Verdadeiro com o jogo pausado ou com o mouse sobre o botão MENU: os scripts
    // de combate consultam isso para o clique no botão não disparar ataque/Pulso.
    public static bool BloqueiaComandos => pausado || ponteiroNoBotao || PauseMenu.Paused;
    private static bool pausado;
    private static bool ponteiroNoBotao;

    private static readonly Color Ciano = new Color(0.35f, 0.85f, 1f);
    private static readonly Color Fundo = new Color(0.04f, 0.08f, 0.14f, 0.92f);

    private GameObject painel;
    private Button botaoMenu;
    private Button botaoSim;
    private Button botaoNao;
    private Font fonte;
    private bool aberto;
    private bool saindo;
    private float escalaDeTempoAnterior = 1f;
    private PlayerMovement movimentoTravado;
    private bool movimentoEstavaLigado;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        pausado = false;
        ponteiroNoBotao = false;
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        if (BipLocator.FindRoot() == null || FindAnyObjectByType<PauseMenuHud>() != null ||
            FindAnyObjectByType<PauseMenu>() != null)
        {
            return; // menu ou cena sem Bip, HUD já existe, ou a cena tem o PauseMenu
        }

        new GameObject("HUD_Menu").AddComponent<PauseMenuHud>();
    }

    private void Awake()
    {
        fonte = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        GarantirEventSystem();
        Montar();
        painel.SetActive(false);
    }

    private void OnDestroy()
    {
        // Nunca deixa o jogo pausado ou o Bip travado se o HUD sumir.
        if (aberto)
        {
            Time.timeScale = escalaDeTempoAnterior;
            DestravarBip();
        }

        pausado = false;
        ponteiroNoBotao = false;
    }

    private void Update()
    {
        if (saindo || GameOverScreen.Showing || VictoryScreen.Showing)
        {
            return; // nas telas de Game Over e Vitória o Esc não abre a pausa
        }

        bool alternar = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                        (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
        bool cancelar = aberto && Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;

        if (alternar || cancelar)
        {
            if (aberto)
            {
                Fechar();
            }
            else
            {
                Abrir();
            }
        }
    }

    private void Abrir()
    {
        if (aberto)
        {
            return;
        }

        aberto = true;
        pausado = true;
        escalaDeTempoAnterior = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        TravarBip();
        painel.SetActive(true);
        botaoMenu.interactable = false;
        Selecionar(botaoNao);
    }

    private void Fechar()
    {
        if (!aberto)
        {
            return;
        }

        aberto = false;
        painel.SetActive(false);
        pausado = false;
        botaoMenu.interactable = true;
        Time.timeScale = escalaDeTempoAnterior;
        DestravarBip();
        Selecionar(null);
    }

    private void VoltarAoMenu()
    {
        if (saindo)
        {
            return;
        }

        saindo = true;
        Transform bip = BipLocator.FindRoot();
        Health vida = BipLocator.FindHealth(bip);
        // Não salva com o Bip morto (caído em ragdoll): o save anterior é melhor.
        if (bip != null && (vida == null || vida.Current > 0))
        {
            GameSave.Save(bip);
        }

        aberto = false;
        Time.timeScale = 1f;
        pausado = false;
        ponteiroNoBotao = false;
        SceneManager.LoadScene(menuScene);
    }

    // Trava o PlayerMovement da raiz para que Enter/E no painel não ataque
    // nem interaja com o mundo.
    private void TravarBip()
    {
        Transform raiz = BipLocator.FindRoot();
        movimentoTravado = raiz != null ? raiz.GetComponent<PlayerMovement>() : null;
        movimentoEstavaLigado = movimentoTravado != null && movimentoTravado.enabled;
        if (movimentoTravado != null)
        {
            movimentoTravado.enabled = false;
        }
    }

    private void DestravarBip()
    {
        if (movimentoTravado != null)
        {
            movimentoTravado.enabled = movimentoEstavaLigado;
        }

        movimentoTravado = null;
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

    private void Montar()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90; // acima da barra do chefe e dos diálogos
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        // Botão fixo no canto superior direito.
        botaoMenu = CriarBotao("Botao_Menu", transform, TouchControls.Ativo ? "MENU" : "MENU  [Esc]", 24, false);
        RectTransform rect = (RectTransform)botaoMenu.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.sizeDelta = new Vector2(210f, 58f);
        rect.anchoredPosition = new Vector2(-28f, -28f);
        botaoMenu.onClick.AddListener(Abrir);
        Navigation semNavegacao = new Navigation { mode = Navigation.Mode.None };
        botaoMenu.navigation = semNavegacao;
        // Sem MenuButtonFx aqui: ele seleciona ao passar o mouse, e aí Enter (ataque)
        // abriria o menu. Só marca quando o mouse está em cima.
        EventTrigger gatilho = botaoMenu.gameObject.AddComponent<EventTrigger>();
        AdicionarEvento(gatilho, EventTriggerType.PointerEnter, () => ponteiroNoBotao = true);
        AdicionarEvento(gatilho, EventTriggerType.PointerExit, () => ponteiroNoBotao = false);

        // Painel de confirmação: escurece a tela e mostra a pergunta.
        painel = new GameObject("Painel_VoltarAoMenu", typeof(RectTransform), typeof(Image));
        painel.transform.SetParent(transform, false);
        Esticar((RectTransform)painel.transform);
        painel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

        GameObject caixa = new GameObject("Caixa", typeof(RectTransform), typeof(Image), typeof(Outline));
        caixa.transform.SetParent(painel.transform, false);
        RectTransform caixaRect = (RectTransform)caixa.transform;
        caixaRect.sizeDelta = new Vector2(760f, 360f);
        caixa.GetComponent<Image>().color = Fundo;
        Outline borda = caixa.GetComponent<Outline>();
        borda.effectColor = Ciano;
        borda.effectDistance = new Vector2(3f, -3f);

        Text titulo = CriarTexto("Titulo", caixa.transform, "JOGO PAUSADO", 44, Ciano);
        Posicionar((RectTransform)titulo.transform, new Vector2(0f, 110f), new Vector2(700f, 70f));

        Text pergunta = CriarTexto("Pergunta", caixa.transform,
            "Voltar ao menu principal?\nSeu progresso será salvo.", 28, Color.white);
        Posicionar((RectTransform)pergunta.transform, new Vector2(0f, 20f), new Vector2(700f, 100f));

        botaoNao = CriarBotao("Botao_Continuar", caixa.transform, "CONTINUAR JOGANDO", 24);
        Posicionar((RectTransform)botaoNao.transform, new Vector2(-180f, -110f), new Vector2(320f, 70f));
        botaoNao.onClick.AddListener(Fechar);

        botaoSim = CriarBotao("Botao_VoltarAoMenu", caixa.transform, "VOLTAR AO MENU", 24);
        Posicionar((RectTransform)botaoSim.transform, new Vector2(180f, -110f), new Vector2(320f, 70f));
        botaoSim.onClick.AddListener(VoltarAoMenu);

        botaoNao.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit, selectOnRight = botaoSim, selectOnLeft = botaoSim
        };
        botaoSim.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit, selectOnLeft = botaoNao, selectOnRight = botaoNao
        };
    }

    private Button CriarBotao(string nome, Transform pai, string rotulo, int tamanho, bool comEfeito = true)
    {
        GameObject objeto = new GameObject(nome, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        objeto.transform.SetParent(pai, false);
        Image imagem = objeto.GetComponent<Image>();
        imagem.color = Color.white;
        Outline borda = objeto.GetComponent<Outline>();
        borda.effectColor = new Color(0.6f, 0.68f, 0.78f);
        borda.effectDistance = new Vector2(2f, -2f);

        Button botao = objeto.GetComponent<Button>();
        botao.targetGraphic = imagem;
        ColorBlock cores = botao.colors;
        cores.normalColor = new Color(0.07f, 0.16f, 0.3f, 0.9f);
        cores.highlightedColor = new Color(0.12f, 0.42f, 0.62f, 1f);
        cores.selectedColor = new Color(0.12f, 0.42f, 0.62f, 1f);
        cores.pressedColor = new Color(0.25f, 0.7f, 0.9f, 1f);
        cores.disabledColor = new Color(0.07f, 0.16f, 0.3f, 0.5f);
        cores.colorMultiplier = 1f;
        cores.fadeDuration = 0.08f;
        botao.colors = cores;

        Text texto = CriarTexto("Texto", objeto.transform, rotulo, tamanho, Color.white);
        Esticar((RectTransform)texto.transform);

        if (comEfeito)
        {
            objeto.AddComponent<MenuButtonFx>();
        }
        return botao;
    }

    private Text CriarTexto(string nome, Transform pai, string conteudo, int tamanho, Color cor)
    {
        GameObject objeto = new GameObject(nome, typeof(RectTransform), typeof(Text));
        objeto.transform.SetParent(pai, false);
        Text texto = objeto.GetComponent<Text>();
        texto.font = fonte;
        texto.fontSize = tamanho;
        texto.fontStyle = FontStyle.Bold;
        texto.alignment = TextAnchor.MiddleCenter;
        texto.color = cor;
        texto.text = conteudo;
        texto.raycastTarget = false;
        return texto;
    }

    private static void AdicionarEvento(EventTrigger gatilho, EventTriggerType tipo, System.Action acao)
    {
        EventTrigger.Entry entrada = new EventTrigger.Entry { eventID = tipo };
        entrada.callback.AddListener(_ => acao());
        gatilho.triggers.Add(entrada);
    }

    private static void Esticar(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Posicionar(RectTransform rect, Vector2 posicao, Vector2 tamanho)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = tamanho;
        rect.anchoredPosition = posicao;
    }
}
