using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Cria a cena do menu inicial da beta (título, Iniciar, Créditos e Sair) e o
// menu de pausa na cena do jogo aberta.
// Os cliques são ligados pelo MainMenu e pelo PauseMenu (AddListener no Awake).
// Não mexe nas cenas da build: o menu com a arte continua sendo o do jogo.
public static class BetaSetup
{
    public const string ScenePath = "Assets/_Project/Scenes/MainMenu.unity";
    private const string CreditsPath = "Assets/_Project/Data/Credits.asset";
    private const string MenuPath = "BipRPG/Beta/Criar Menu Inicial";

    private const string PauseMenuPath = "BipRPG/Beta/Criar Menu de Pausa";
    private const string HudCanvasName = "Canvas_BarraDeVida_Bip";

    private static readonly Color Fundo = new Color(0.03f, 0.05f, 0.09f, 1f);
    private static readonly Color Ciano = new Color(0.35f, 0.9f, 1f, 1f);

    [MenuItem(MenuPath)]
    private static void CriarMenuInicial()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
            !EditorUtility.DisplayDialog("Menu Inicial",
                $"{ScenePath} já existe. Recriar do zero?", "Recriar", "Cancelar"))
        {
            return;
        }

        // Pergunta antes de fechar a cena aberta com mudanças não salvas.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        Scene cena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camera.tag = "MainCamera";
        Camera cam = camera.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Fundo;

        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        GameObject canvasObj = new GameObject("Menu_Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObj.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        CriarFundo("Fundo", canvasObj.transform, Fundo);
        Texto("Titulo", canvasObj.transform, "BIP: A Última Centelha", 96f, new Vector2(0f, 270f), new Vector2(1600f, 130f), Ciano);
        Texto("Subtitulo", canvasObj.transform, "beta 0.9", 36f, new Vector2(0f, 180f), new Vector2(800f, 60f), new Color(1f, 1f, 1f, 0.7f));

        MainMenu menu = canvasObj.AddComponent<MainMenu>();
        menu.playButton = Botao("Botao_Iniciar", canvasObj.transform, "Iniciar", new Vector2(0f, 30f));
        menu.creditsButton = Botao("Botao_Creditos", canvasObj.transform, "Créditos", new Vector2(0f, -80f));
        menu.quitButton = Botao("Botao_Sair", canvasObj.transform, "Sair", new Vector2(0f, -190f));

        CriarPainelDeCreditos(canvasObj.transform, menu);

        // Cena do jogo: "Main", ou a SampleScene enquanto a Main não existir na build.
        menu.gameScene = TemNaBuild("Main") ? "Main" : "SampleScene";

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        if (!EditorSceneManager.SaveScene(cena, ScenePath))
        {
            Debug.LogError($"Não consegui salvar {ScenePath}.");
            return;
        }

        AssetDatabase.Refresh();
        Selection.activeGameObject = canvasObj;
        Debug.Log($"Menu inicial criado em {ScenePath}; Iniciar carrega a cena '{menu.gameScene}'. Dê Play com ela aberta para testar.", canvasObj);
    }

    // Painel por cima de tudo, desligado; o botão Créditos abre (MainMenu.OpenCredits).
    private static void CriarPainelDeCreditos(Transform canvas, MainMenu menu)
    {
        GameObject painel = CriarFundo("Painel_Creditos", canvas, new Color(0.02f, 0.03f, 0.06f, 1f));
        painel.SetActive(false);
        Texto("Titulo", painel.transform, "Créditos", 72f, new Vector2(0f, 430f), new Vector2(1200f, 100f), Ciano);

        // Área visível: o texto que rola é cortado nas bordas dela.
        RectTransform area = Rect("Area", painel.transform);
        area.anchoredPosition = new Vector2(0f, 25f);
        area.sizeDelta = new Vector2(1300f, 660f);
        area.gameObject.AddComponent<RectMask2D>();

        TMP_Text texto = Texto("Texto", area, "", 38f, Vector2.zero, Vector2.zero, Color.white);
        texto.alignment = TextAlignmentOptions.Top;
        texto.rectTransform.anchorMin = new Vector2(0f, 1f);
        texto.rectTransform.anchorMax = new Vector2(1f, 1f);
        texto.rectTransform.pivot = new Vector2(0.5f, 1f);

        CreditsPanel creditos = painel.AddComponent<CreditsPanel>();
        creditos.menu = menu;
        creditos.viewport = area;
        creditos.text = texto;
        creditos.backButton = Botao("Botao_Voltar", painel.transform, "Voltar", new Vector2(0f, -430f));
        creditos.data = AssetDatabase.LoadAssetAtPath<CreditsData>(CreditsPath);
        if (creditos.data == null)
        {
            Debug.LogError($"Não encontrei {CreditsPath}; o painel de créditos ficará vazio.");
        }

        menu.creditsPanel = painel;
        menu.creditsBackButton = creditos.backButton;
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem(PauseMenuPath)]
    private static void CriarMenuDePausa()
    {
        if (BipLocator.FindRoot() == null)
        {
            EditorUtility.DisplayDialog("Menu de Pausa", "Abra a cena do jogo (a que tem o Bip) antes de criar a pausa.", "OK");
            return;
        }

        PauseMenu antigo = Object.FindAnyObjectByType<PauseMenu>(FindObjectsInactive.Include);
        if (antigo != null && !EditorUtility.DisplayDialog("Menu de Pausa",
                "A cena já tem um menu de pausa. Recriar do zero?", "Recriar", "Cancelar"))
        {
            return;
        }

        Undo.SetCurrentGroupName("Criar Menu de Pausa");
        int grupo = Undo.GetCurrentGroup();
        if (antigo != null)
        {
            Undo.DestroyObjectImmediate(antigo.gameObject);
        }

        if (Object.FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject eventos = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Undo.RegisterCreatedObjectUndo(eventos, "Criar EventSystem");
        }

        // Canvas próprio dentro do HUD: cobre a mira (100), a barra do chefe e o treinamento.
        RectTransform raiz = Rect("Menu_Pausa", CanvasDaCena());
        Undo.RegisterCreatedObjectUndo(raiz.gameObject, "Criar Menu de Pausa");
        raiz.anchorMin = Vector2.zero;
        raiz.anchorMax = Vector2.one;
        raiz.offsetMin = Vector2.zero;
        raiz.offsetMax = Vector2.zero;
        Canvas camada = raiz.gameObject.AddComponent<Canvas>();
        camada.overrideSorting = true;
        camada.sortingOrder = 110;
        raiz.gameObject.AddComponent<GraphicRaycaster>();

        GameObject painel = CriarFundo("Painel", raiz, new Color(0.02f, 0.03f, 0.06f, 0.85f));
        Texto("Titulo", painel.transform, "Jogo pausado", 80f, new Vector2(0f, 240f), new Vector2(1200f, 110f), Ciano);

        PauseMenu pausa = raiz.gameObject.AddComponent<PauseMenu>();
        pausa.panel = painel;
        pausa.continueButton = Botao("Botao_Continuar", painel.transform, "Continuar", new Vector2(0f, 70f));
        pausa.menuButton = Botao("Botao_MenuInicial", painel.transform, "Menu inicial", new Vector2(0f, -40f));
        pausa.quitButton = Botao("Botao_Sair", painel.transform, "Sair", new Vector2(0f, -150f));
        painel.SetActive(false);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(raiz.gameObject.scene);
        Selection.activeGameObject = raiz.gameObject;
        Debug.Log("Menu de pausa criado. Salve a cena (Ctrl+S) e teste com Esc no Play.", raiz);
    }

    [MenuItem(PauseMenuPath, true)]
    private static bool ValidarPausa()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // O canvas do HUD do Bip; sem ele, cria um na mesma resolução de referência.
    private static Transform CanvasDaCena()
    {
        GameObject hud = GameObject.Find(HudCanvasName);
        if (hud != null && hud.GetComponent<Canvas>() != null)
        {
            return hud.transform;
        }

        GameObject novo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(novo, "Criar Canvas");
        novo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = novo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return novo.transform;
    }

    private static bool TemNaBuild(string nome)
    {
        foreach (EditorBuildSettingsScene cena in EditorBuildSettings.scenes)
        {
            if (cena.enabled && Path.GetFileNameWithoutExtension(cena.path) == nome)
            {
                return true;
            }
        }

        return false;
    }

    private static GameObject CriarFundo(string nome, Transform pai, Color cor)
    {
        RectTransform r = Rect(nome, pai);
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        r.gameObject.AddComponent<Image>().color = cor;
        return r.gameObject;
    }

    private static Button Botao(string nome, Transform pai, string rotulo, Vector2 posicao)
    {
        RectTransform r = Rect(nome, pai);
        r.anchoredPosition = posicao;
        r.sizeDelta = new Vector2(420f, 88f);

        Image fundo = r.gameObject.AddComponent<Image>();
        fundo.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        fundo.type = Image.Type.Sliced;

        Button botao = r.gameObject.AddComponent<Button>();
        botao.targetGraphic = fundo;
        ColorBlock cores = botao.colors;
        cores.normalColor = new Color(0.1f, 0.18f, 0.27f, 1f);
        cores.highlightedColor = new Color(0.14f, 0.45f, 0.58f, 1f);
        cores.selectedColor = new Color(0.14f, 0.45f, 0.58f, 1f);
        cores.pressedColor = new Color(0.25f, 0.7f, 0.85f, 1f);
        botao.colors = cores;
        botao.navigation = new Navigation { mode = Navigation.Mode.Vertical };

        TMP_Text texto = Texto("Texto", r, rotulo, 40f, Vector2.zero, r.sizeDelta, Color.white);
        texto.fontStyle = FontStyles.Bold;
        return botao;
    }

    private static TMP_Text Texto(string nome, Transform pai, string conteudo, float tamanho,
        Vector2 posicao, Vector2 area, Color cor)
    {
        RectTransform r = Rect(nome, pai);
        r.anchoredPosition = posicao;
        r.sizeDelta = area;
        TextMeshProUGUI texto = r.gameObject.AddComponent<TextMeshProUGUI>();
        texto.text = conteudo;
        texto.fontSize = tamanho;
        texto.alignment = TextAlignmentOptions.Center;
        texto.color = cor;
        texto.raycastTarget = false;
        return texto;
    }

    private static RectTransform Rect(string nome, Transform pai)
    {
        RectTransform r = new GameObject(nome, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(pai, false);
        return r;
    }
}
