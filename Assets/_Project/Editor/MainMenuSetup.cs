using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Monta a cena do menu principal a partir da arte de referência
// (Art/UI/MenuPrincipal_Fundo.jpg, 1344x756). A arte já traz o título e os
// botões desenhados; o menu põe uma área clicável sobre cada botão, nas
// mesmas proporções da imagem, então eles continuam alinhados em qualquer
// resolução. Também cria o painel de Opções e coloca o menu como a primeira
// cena da build, antes da cena do jogo.
public static class MainMenuSetup
{
    private const string ArtPath = "Assets/_Project/Art/UI/MenuPrincipal_Fundo.jpg";
    private const string ScenePath = "Assets/Scenes/MainMenu.unity";
    private const string GameScenePath = "Assets/Scenes/SampleScene.unity";
    private const float ArtWidth = 1344f;
    private const float ArtHeight = 756f;

    // Retângulos dos botões desenhados na arte, em pixels (x0, y0, x1, y1; y de cima para baixo).
    private static readonly (string nome, Rect px)[] Botoes =
    {
        ("Botao_Jogar", Rect.MinMaxRect(133f, 342f, 410f, 410f)),
        ("Botao_Continuar", Rect.MinMaxRect(133f, 422f, 410f, 490f)),
        ("Botao_Opcoes", Rect.MinMaxRect(133f, 502f, 410f, 570f)),
        ("Botao_Sair", Rect.MinMaxRect(133f, 582f, 410f, 650f)),
    };

    private static readonly Color Ciano = new Color(0.35f, 0.9f, 1f, 1f);

    [MenuItem("Bip_project/Menu/Criar Menu Principal")]
    private static void CriarMenuPrincipal()
    {
        Sprite arte = PrepararArte();
        if (arte == null)
        {
            EditorUtility.DisplayDialog("Menu Principal", $"Não encontrei a arte do menu em {ArtPath}.", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
            !EditorUtility.DisplayDialog("Menu Principal",
                "A cena MainMenu já existe. Recriar do zero?", "Recriar", "Cancelar"))
        {
            return;
        }

        Scene cena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Câmera (fundo preto atrás da arte) e EventSystem do Input System.
        GameObject camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camera.tag = "MainCamera";
        Camera cam = camera.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;

        new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(InputSystemUIInputModule));

        // Canvas.
        GameObject canvasObj = new GameObject("Menu_Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Arte cobrindo a tela inteira, sempre na proporção da imagem.
        RectTransform arteRect = NovoRect("Arte", canvasObj.transform);
        Esticar(arteRect);
        Image arteImg = arteRect.gameObject.AddComponent<Image>();
        arteImg.sprite = arte;
        arteImg.raycastTarget = false;
        AspectRatioFitter ajuste = arteRect.gameObject.AddComponent<AspectRatioFitter>();
        ajuste.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        ajuste.aspectRatio = ArtWidth / ArtHeight;

        Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        var botoes = new List<Button>();
        foreach (var (nome, px) in Botoes)
        {
            botoes.Add(CriarBotaoSobreArte(nome, px, arteRect, uiSprite));
        }

        // Quinto botão, desenhado (a arte só tem quatro): TUTORIAL, abaixo do SAIR.
        Texture2D pixels = LerPixels();
        Button tutorial = CriarBotaoTutorial(arteRect, uiSprite, pixels);
        if (pixels != null)
        {
            Object.DestroyImmediate(pixels);
        }

        botoes.Add(tutorial);

        // Navegação de cima para baixo (pula o CONTINUAR quando ele está apagado).
        foreach (Button b in botoes)
        {
            b.navigation = new Navigation { mode = Navigation.Mode.Vertical };
        }

        MainMenu menu = canvasObj.AddComponent<MainMenu>();

        // Painéis de opções e de tutorial.
        CriarPainelDeOpcoes(canvasObj.transform, uiSprite, out GameObject painel, out Slider volume,
            out Toggle telaCheia, out TMP_Dropdown qualidade, out Button voltar);
        CriarPainelDeTutorial(canvasObj.transform, uiSprite, menu);

        // Fade preto por cima de tudo.
        RectTransform fadeRect = NovoRect("Fade", canvasObj.transform);
        Esticar(fadeRect);
        Image fadeImg = fadeRect.gameObject.AddComponent<Image>();
        fadeImg.color = Color.black;
        CanvasGroup fade = fadeRect.gameObject.AddComponent<CanvasGroup>();
        fade.alpha = 0f;
        fade.blocksRaycasts = false;
        fade.interactable = false;

        menu.gameScene = System.IO.Path.GetFileNameWithoutExtension(GameScenePath);
        menu.playButton = botoes[0];
        menu.continueButton = botoes[1];
        menu.optionsButton = botoes[2];
        menu.quitButton = botoes[3];
        menu.tutorialButton = tutorial;
        menu.optionsPanel = painel;
        menu.volumeSlider = volume;
        menu.fullscreenToggle = telaCheia;
        menu.qualityDropdown = qualidade;
        menu.backButton = voltar;
        menu.fade = fade;

        EditorSceneManager.SaveScene(cena, ScenePath);
        ColocarNaBuild();
        Selection.activeGameObject = canvasObj;
        Debug.Log($"Menu principal criado em {ScenePath} e colocado como primeira cena da build " +
                  $"(depois vem {GameScenePath}). Dê Play nesta cena para testar.", canvasObj);
    }

    [MenuItem("Bip_project/Menu/Criar Menu Principal", true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static Sprite PrepararArte()
    {
        TextureImporter importer = AssetImporter.GetAtPath(ArtPath) as TextureImporter;
        if (importer == null)
        {
            return null;
        }

        bool mudou = importer.textureType != TextureImporterType.Sprite ||
                     importer.mipmapEnabled ||
                     importer.maxTextureSize < 2048 ||
                     importer.textureCompression != TextureImporterCompression.CompressedHQ;
        if (mudou)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath);
    }

    // Área clicável transparente sobre o botão desenhado; brilha em ciano ao ser selecionada.
    private static Button CriarBotaoSobreArte(string nome, Rect px, RectTransform arte, Sprite sprite)
    {
        RectTransform rect = NovoRect(nome, arte);
        rect.anchorMin = new Vector2(px.xMin / ArtWidth, 1f - px.yMax / ArtHeight);
        rect.anchorMax = new Vector2(px.xMax / ArtWidth, 1f - px.yMin / ArtHeight);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image img = rect.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.color = Color.white;

        Button botao = rect.gameObject.AddComponent<Button>();
        botao.targetGraphic = img;
        ColorBlock cores = botao.colors;
        cores.normalColor = new Color(Ciano.r, Ciano.g, Ciano.b, 0f);
        cores.highlightedColor = new Color(Ciano.r, Ciano.g, Ciano.b, 0.3f);
        cores.selectedColor = new Color(Ciano.r, Ciano.g, Ciano.b, 0.3f);
        cores.pressedColor = new Color(1f, 1f, 1f, 0.5f);
        cores.disabledColor = new Color(0f, 0f, 0f, 0.6f); // CONTINUAR sem jogo salvo fica escuro
        cores.colorMultiplier = 1f;
        cores.fadeDuration = 0.08f;
        botao.colors = cores;

        rect.gameObject.AddComponent<MenuButtonFx>();
        return botao;
    }

    private static void CriarPainelDeOpcoes(Transform canvas, Sprite uiSprite, out GameObject painel,
        out Slider volume, out Toggle telaCheia, out TMP_Dropdown qualidade, out Button voltar)
    {
        RectTransform miolo = CriarCaixa(canvas, "Opcoes", new Vector2(860f, 560f), uiSprite, out painel);

        Texto("Titulo", miolo, "OPÇÕES", 56, new Vector2(0f, 205f), new Vector2(700f, 80f), Ciano);

        var recursos = new DefaultControls.Resources
        {
            standard = uiSprite,
            background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
            knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
            checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd"),
            dropdown = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd"),
            mask = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UIMask.psd"),
        };

        // Volume.
        Texto("Rotulo_Volume", miolo, "VOLUME", 34, new Vector2(-190f, 100f), new Vector2(320f, 60f), Color.white);
        volume = DefaultControls.CreateSlider(recursos).GetComponent<Slider>();
        Posicionar(volume.transform, miolo, new Vector2(170f, 100f), new Vector2(360f, 30f));
        volume.minValue = 0f;
        volume.maxValue = 1f;
        volume.value = 1f;
        Colorir(volume.fillRect, Ciano);

        // Tela cheia.
        Texto("Rotulo_TelaCheia", miolo, "TELA CHEIA", 34, new Vector2(-190f, 10f), new Vector2(320f, 60f), Color.white);
        telaCheia = DefaultControls.CreateToggle(recursos).GetComponent<Toggle>();
        foreach (Text antigo in telaCheia.GetComponentsInChildren<Text>(true))
        {
            Object.DestroyImmediate(antigo.gameObject);
        }

        Posicionar(telaCheia.transform, miolo, new Vector2(30f, 10f), new Vector2(44f, 44f));
        RectTransform caixaToggle = (RectTransform)telaCheia.transform.Find("Background");
        if (caixaToggle != null)
        {
            caixaToggle.anchorMin = Vector2.zero;
            caixaToggle.anchorMax = Vector2.one;
            caixaToggle.offsetMin = caixaToggle.offsetMax = Vector2.zero;
            caixaToggle.anchoredPosition = Vector2.zero;
        }

        // Qualidade.
        Texto("Rotulo_Qualidade", miolo, "QUALIDADE", 34, new Vector2(-190f, -80f), new Vector2(320f, 60f), Color.white);
        var tmpRecursos = new TMP_DefaultControls.Resources
        {
            standard = recursos.standard,
            background = recursos.background,
            inputField = recursos.standard,
            knob = recursos.knob,
            checkmark = recursos.checkmark,
            dropdown = recursos.dropdown,
            mask = recursos.mask,
        };
        qualidade = TMP_DefaultControls.CreateDropdown(tmpRecursos).GetComponent<TMP_Dropdown>();
        Posicionar(qualidade.transform, miolo, new Vector2(170f, -80f), new Vector2(360f, 50f));
        if (qualidade.captionText != null)
        {
            qualidade.captionText.fontSize = 26;
        }

        voltar = CriarBotaoDePainel("Botao_Voltar", miolo, new Vector2(0f, -190f), new Vector2(320f, 74f),
            "VOLTAR", uiSprite);

        foreach (Selectable s in new Selectable[] { volume, telaCheia, qualidade, voltar })
        {
            s.navigation = new Navigation { mode = Navigation.Mode.Vertical };
            if (s != voltar && s.GetComponent<MenuButtonFx>() == null)
            {
                s.gameObject.AddComponent<MenuButtonFx>();
            }
        }

        painel.SetActive(false);
    }

    // Fundo escurecendo o menu + caixa central no estilo dos botões
    // (azul-escuro com borda ciano). Devolve o miolo, onde vai o conteúdo.
    private static RectTransform CriarCaixa(Transform canvas, string nome, Vector2 tamanho, Sprite uiSprite,
        out GameObject painel)
    {
        RectTransform raiz = NovoRect(nome, canvas);
        Esticar(raiz);
        Image escuro = raiz.gameObject.AddComponent<Image>();
        escuro.color = new Color(0f, 0f, 0f, 0.7f);
        painel = raiz.gameObject;

        RectTransform caixa = NovoRect("Caixa", raiz);
        caixa.anchorMin = caixa.anchorMax = new Vector2(0.5f, 0.5f);
        caixa.sizeDelta = tamanho;
        Image borda = caixa.gameObject.AddComponent<Image>();
        borda.sprite = uiSprite;
        borda.type = Image.Type.Sliced;
        borda.color = Ciano;

        RectTransform miolo = NovoRect("Miolo", caixa);
        Esticar(miolo, 4f);
        Image fundo = miolo.gameObject.AddComponent<Image>();
        fundo.sprite = uiSprite;
        fundo.type = Image.Type.Sliced;
        fundo.color = new Color(0.06f, 0.13f, 0.2f, 0.97f);
        return miolo;
    }

    private static Button CriarBotaoDePainel(string nome, Transform pai, Vector2 posicao, Vector2 tamanho,
        string rotulo, Sprite uiSprite)
    {
        RectTransform rect = NovoRect(nome, pai);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = posicao;
        rect.sizeDelta = tamanho;
        Image img = rect.gameObject.AddComponent<Image>();
        img.sprite = uiSprite;
        img.type = Image.Type.Sliced;
        img.color = Color.white;
        Button botao = rect.gameObject.AddComponent<Button>();
        botao.targetGraphic = img;
        ColorBlock cores = botao.colors;
        cores.normalColor = new Color(0.12f, 0.3f, 0.42f, 1f);
        cores.highlightedColor = new Color(0.2f, 0.55f, 0.72f, 1f);
        cores.selectedColor = new Color(0.2f, 0.55f, 0.72f, 1f);
        cores.pressedColor = new Color(0.35f, 0.85f, 1f, 1f);
        cores.disabledColor = new Color(0.1f, 0.14f, 0.18f, 0.6f);
        botao.colors = cores;
        rect.gameObject.AddComponent<MenuButtonFx>();
        Texto("Texto", rect, rotulo, 34, Vector2.zero, tamanho, Color.white);
        return botao;
    }

    // Botão TUTORIAL desenhado no mesmo estilo dos botões da arte (borda de
    // aço, miolo azul-escuro, texto branco), abaixo do SAIR. Cobre a dica
    // "PRESSIONAR ENTER / BOTÃO (A)" da arte, que é redesenhada logo abaixo.
    private static Button CriarBotaoTutorial(RectTransform arte, Sprite uiSprite, Texture2D pixels)
    {
        Rect px = Rect.MinMaxRect(133f, 662f, 410f, 730f);

        // Remendo com a cor do chão sobre o resto da dica antiga, à direita do botão.
        Rect remendo = Rect.MinMaxRect(400f, 690f, 500f, 730f);
        RectTransform tampa = NovoRect("Tampa_DicaAntiga", arte);
        AncorarNaArte(tampa, remendo);
        Image tampaImg = tampa.gameObject.AddComponent<Image>();
        tampaImg.color = CorMedia(pixels, remendo);
        tampaImg.raycastTarget = false;

        RectTransform raiz = NovoRect("Botao_Tutorial", arte);
        AncorarNaArte(raiz, px);

        // Borda de aço e miolo, desenhados (sem clique).
        Image borda = raiz.gameObject.AddComponent<Image>();
        borda.sprite = uiSprite;
        borda.type = Image.Type.Sliced;
        borda.color = new Color(0.72f, 0.78f, 0.84f, 1f);
        borda.raycastTarget = false;

        RectTransform miolo = NovoRect("Miolo", raiz);
        Esticar(miolo);
        miolo.anchorMin = new Vector2(0.025f, 0.09f);
        miolo.anchorMax = new Vector2(0.975f, 0.91f);
        miolo.offsetMin = miolo.offsetMax = Vector2.zero;
        Image mioloImg = miolo.gameObject.AddComponent<Image>();
        mioloImg.sprite = uiSprite;
        mioloImg.type = Image.Type.Sliced;
        mioloImg.color = new Color(0.12f, 0.27f, 0.36f, 1f);
        mioloImg.raycastTarget = false;

        RectTransform textoRect = NovoRect("Texto", raiz);
        Esticar(textoRect);
        TextMeshProUGUI texto = textoRect.gameObject.AddComponent<TextMeshProUGUI>();
        texto.text = "TUTORIAL";
        texto.fontStyle = FontStyles.Bold;
        texto.color = Color.white;
        texto.alignment = TextAlignmentOptions.Center;
        texto.enableAutoSizing = true;
        texto.fontSizeMin = 10f;
        texto.fontSizeMax = 60f;
        texto.margin = new Vector4(0f, 8f, 0f, 8f);
        texto.raycastTarget = false;

        // Área clicável com o mesmo brilho ciano dos outros botões.
        Button botao = CriarBotaoSobreArte("Brilho", Rect.MinMaxRect(0f, 0f, ArtWidth, ArtHeight), raiz, uiSprite);
        botao.name = "Clique";

        // Dica redesenhada logo abaixo do botão.
        RectTransform dica = NovoRect("Dica_Controles", arte);
        AncorarNaArte(dica, Rect.MinMaxRect(133f, 734f, 500f, 754f));
        TextMeshProUGUI dicaTexto = dica.gameObject.AddComponent<TextMeshProUGUI>();
        dicaTexto.text = "PRESSIONAR ENTER / BOTÃO (A)";
        dicaTexto.color = new Color(0.82f, 0.85f, 0.88f, 1f);
        dicaTexto.alignment = TextAlignmentOptions.Left;
        dicaTexto.enableAutoSizing = true;
        dicaTexto.fontSizeMin = 6f;
        dicaTexto.fontSizeMax = 26f;
        dicaTexto.raycastTarget = false;
        return botao;
    }

    private static void AncorarNaArte(RectTransform rect, Rect px)
    {
        rect.anchorMin = new Vector2(px.xMin / ArtWidth, 1f - px.yMax / ArtHeight);
        rect.anchorMax = new Vector2(px.xMax / ArtWidth, 1f - px.yMin / ArtHeight);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // Lê a arte direto do arquivo (sem mexer no import) para amostrar cores.
    private static Texture2D LerPixels()
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        return tex.LoadImage(System.IO.File.ReadAllBytes(ArtPath)) ? tex : null;
    }

    private static Color CorMedia(Texture2D tex, Rect px)
    {
        if (tex == null)
        {
            return new Color(0.11f, 0.11f, 0.12f, 1f);
        }

        // Rect em pixels com y de cima para baixo; a textura conta y de baixo para cima.
        int x0 = Mathf.Clamp((int)px.xMin, 0, tex.width - 1);
        int x1 = Mathf.Clamp((int)px.xMax, x0 + 1, tex.width);
        int y0 = Mathf.Clamp(tex.height - (int)px.yMax, 0, tex.height - 1);
        int y1 = Mathf.Clamp(tex.height - (int)px.yMin, y0 + 1, tex.height);
        Color[] cores = tex.GetPixels(x0, y0, x1 - x0, y1 - y0);
        Color soma = Color.black;
        foreach (Color c in cores)
        {
            soma += c;
        }

        Color media = soma / Mathf.Max(1, cores.Length);
        media.a = 1f;
        return media;
    }

    private static void CriarPainelDeTutorial(Transform canvas, Sprite uiSprite, MainMenu menu)
    {
        RectTransform miolo = CriarCaixa(canvas, "Tutorial", new Vector2(1240f, 820f), uiSprite, out GameObject painel);

        menu.tutorialPanel = painel;
        menu.tutorialTitle = Texto("Titulo", miolo, "", 56, new Vector2(0f, 330f), new Vector2(1100f, 80f), Ciano);
        menu.tutorialPageLabel = Texto("Pagina", miolo, "1 / 1", 26, new Vector2(520f, 345f), new Vector2(140f, 40f),
            new Color(0.7f, 0.8f, 0.88f, 1f));

        TextMeshProUGUI corpo = Texto("Corpo", miolo, "", 32, new Vector2(0f, 20f), new Vector2(1100f, 520f), Color.white);
        corpo.fontStyle = FontStyles.Normal;
        corpo.alignment = TextAlignmentOptions.TopLeft;
        corpo.textWrappingMode = TextWrappingModes.Normal;
        corpo.lineSpacing = 12f;
        menu.tutorialBody = corpo;

        menu.tutorialPrevButton = CriarBotaoDePainel("Botao_Anterior", miolo, new Vector2(-380f, -320f),
            new Vector2(300f, 74f), "< ANTERIOR", uiSprite);
        menu.tutorialBackButton = CriarBotaoDePainel("Botao_Voltar", miolo, new Vector2(0f, -320f),
            new Vector2(300f, 74f), "VOLTAR", uiSprite);
        menu.tutorialNextButton = CriarBotaoDePainel("Botao_Proximo", miolo, new Vector2(380f, -320f),
            new Vector2(300f, 74f), "PRÓXIMO >", uiSprite);

        // Setas esquerda/direita trocam de página; a navegação entre os três botões é horizontal.
        foreach (Button b in new[] { menu.tutorialPrevButton, menu.tutorialBackButton, menu.tutorialNextButton })
        {
            b.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        menu.tutorialPages = PaginasDoTutorial();
        painel.SetActive(false);
    }

    // Conteúdo do tutorial, com os controles reais do jogo (InputSystem_Actions).
    // Pode ser editado depois no Inspector do MainMenu (Tutorial Pages).
    private static MainMenu.TutorialPage[] PaginasDoTutorial()
    {
        const string ciano = "<color=#5BE6FF>";
        const string fim = "</color>";
        return new[]
        {
            new MainMenu.TutorialPage
            {
                title = "MOVIMENTO",
                body =
                    $"{ciano}W A S D{fim} ou {ciano}setas{fim}  –  andar\n" +
                    $"{ciano}Shift{fim}  –  correr\n" +
                    $"{ciano}Espaço{fim}  –  pular\n" +
                    $"{ciano}C{fim}  –  agachar\n" +
                    $"{ciano}Ctrl{fim}  –  dash (esquiva)\n\n" +
                    "No controle: analógico esquerdo anda (aperte para correr), A pula, B agacha e RB faz o dash."
            },
            new MainMenu.TutorialPage
            {
                title = "CÂMERA E MIRA",
                body =
                    $"Segure o {ciano}botão direito do mouse{fim} para mirar e girar a câmera.\n" +
                    $"{ciano}Roda do mouse{fim}  –  aproxima ou afasta a câmera.\n\n" +
                    "No controle: o analógico direito gira a câmera."
            },
            new MainMenu.TutorialPage
            {
                title = "COMBATE",
                body =
                    $"{ciano}R{fim}  –  golpe corpo a corpo (X no controle).\n" +
                    $"{ciano}Q{fim} ou {ciano}clique esquerdo{fim}  –  Pulso de Luz, um disparo de energia.\n\n" +
                    "O Pulso de Luz só fica disponível depois de conversar com o Arcano Lumen.\n\n" +
                    "As Sentinelas patrulham o caminho: se virem o Bip, elas perseguem e atacam de perto. " +
                    "Fique atento à barra de vida do Bip."
            },
            new MainMenu.TutorialPage
            {
                title = "LUMEN E CONVERSAS",
                body =
                    $"Chegue bem perto do Arcano Lumen até aparecer {ciano}\"Aperte E para interagir\"{fim}.\n\n" +
                    $"{ciano}E{fim} (Y no controle) abre a conversa e avança as falas. " +
                    "Durante a conversa o Bip fica parado.\n\n" +
                    "Lumen ensina ao Bip o Pulso de Luz, essencial para vencer o Imperador Rubro."
            },
            new MainMenu.TutorialPage
            {
                title = "O IMPERADOR RUBRO",
                body =
                    "O chefe dorme na Forja Carmesim e acorda quando o Bip entra na arena.\n\n" +
                    $"{ciano}De perto{fim}: golpe de escudo. Ele recua o escudo antes de bater – afaste-se!\n" +
                    $"{ciano}De longe{fim}: investida. Ele mira por 1 s e avança em linha reta – saia da frente.\n\n" +
                    $"Depois da investida (ou de vários golpes) ele fica {ciano}cansado{fim}: acerte o Pulso de Luz " +
                    "para atordoá-lo. Atordoado, ele leva o dobro de dano por 3 s.\n\n" +
                    "Com metade da vida ele ruge, invoca Sentinelas e faz chover espinhos: " +
                    "saia das marcas vermelhas no chão."
            },
            new MainMenu.TutorialPage
            {
                title = "VIDA E PROGRESSO",
                body =
                    "Se a vida do Bip acabar, ele cai e volta ao começo com a vida cheia.\n\n" +
                    "O progresso é salvo sozinho enquanto você joga. " +
                    $"Para retomar de onde parou, use {ciano}CONTINUAR{fim} no menu.\n\n" +
                    $"Em {ciano}OPÇÕES{fim} você ajusta volume, tela cheia e qualidade gráfica.\n\n" +
                    "Boa sorte, Bip. Você é a última centelha!"
            },
        };
    }

    private static void ColocarNaBuild()
    {
        var cenas = EditorBuildSettings.scenes.ToList();
        cenas.RemoveAll(c => c.path == ScenePath);
        cenas.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        if (!cenas.Any(c => c.path == GameScenePath))
        {
            cenas.Add(new EditorBuildSettingsScene(GameScenePath, true));
        }

        EditorBuildSettings.scenes = cenas.ToArray();
    }

    private static RectTransform NovoRect(string nome, Transform pai)
    {
        GameObject obj = new GameObject(nome, typeof(RectTransform));
        obj.transform.SetParent(pai, false);
        return (RectTransform)obj.transform;
    }

    private static void Esticar(RectTransform rect, float margem = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(margem, margem);
        rect.offsetMax = new Vector2(-margem, -margem);
    }

    private static void Posicionar(Transform t, Transform pai, Vector2 posicao, Vector2 tamanho)
    {
        t.SetParent(pai, false);
        RectTransform rect = (RectTransform)t;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = posicao;
        rect.sizeDelta = tamanho;
    }

    private static void Colorir(RectTransform rect, Color cor)
    {
        if (rect != null && rect.TryGetComponent(out Image img))
        {
            img.color = cor;
        }
    }

    private static TextMeshProUGUI Texto(string nome, Transform pai, string texto, float tamanho,
        Vector2 posicao, Vector2 area, Color cor)
    {
        RectTransform rect = NovoRect(nome, pai);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = posicao;
        rect.sizeDelta = area;
        TextMeshProUGUI tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = texto;
        tmp.fontSize = tamanho;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = cor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }
}
