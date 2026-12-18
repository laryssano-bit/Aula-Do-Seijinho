using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Cria a cena do menu inicial da beta (título, Iniciar, Créditos e Sair).
// Os cliques são ligados pelo próprio MainMenu (AddListener no Awake).
// Não mexe nas cenas da build: o menu com a arte continua sendo o do jogo.
public static class BetaSetup
{
    public const string ScenePath = "Assets/_Project/Scenes/MainMenu.unity";
    private const string MenuPath = "BipRPG/Beta/Criar Menu Inicial";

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

        // Painel de créditos, por cima de tudo e escondido.
        GameObject painel = CriarFundo("Painel_Creditos", canvasObj.transform, new Color(0.02f, 0.03f, 0.06f, 0.97f));
        Texto("Titulo", painel.transform, "Créditos", 72f, new Vector2(0f, 300f), new Vector2(1200f, 100f), Ciano);
        Texto("Texto", painel.transform,
            "BIP: A Última Centelha\nbeta 0.9\n\n[Escreva aqui os nomes da equipe]\n\nFeito com Unity",
            36f, new Vector2(0f, 30f), new Vector2(1200f, 400f), Color.white);
        menu.creditsBackButton = Botao("Botao_Voltar", painel.transform, "Voltar", new Vector2(0f, -300f));
        menu.creditsPanel = painel;
        painel.SetActive(false);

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

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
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
