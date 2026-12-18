using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Cutscene de abertura, tocada pelo MainMenu depois de JOGAR ou CONTINUAR.
// Cada quadro (imagem de Resources/CutScenes) surge do preto com um zoom lento
// e a legenda aparece letra por letra numa faixa escura embaixo.
// Clique / Enter / Espaço / A: completa a legenda ou avança. Esc / B: pula tudo.
public class IntroCutscene : MonoBehaviour
{
    [System.Serializable]
    public struct Quadro
    {
        public string imagem;   // nome do arquivo em Resources/CutScenes, sem extensão
        [TextArea(3, 8)] public string legenda;
    }

    public static readonly Quadro[] Quadros =
    {
        new Quadro
        {
            imagem = "Cutscene_1_Corrupcao",
            legenda = "O Núcleo Aurora alimenta todos os robôs de Engrenópolis. " +
                      "O Imperador Rubro, ex-capitão da guarda, rouba o Núcleo e o corrompe na Forja Carmesim. " +
                      "As Sentinelas ganham olhos vermelhos e passam a obedecê-lo.",
        },
        new Quadro
        {
            imagem = "Cutscene_2_BipConvocado",
            legenda = "Bip, um pequeno robô de manutenção com bateria antiga e desligada da rede, " +
                      "é o único que escapa da corrupção. " +
                      "O mago Arcano Lumen revela seu destino e lhe ensina o Pulso de Luz.",
        },
    };

    private const string PastaResources = "CutScenes/";

    public float letrasPorSegundo = 32f;
    public float tempoAposLegenda = 5f;
    public float tempoDoFade = 1f;
    public float zoom = 0.06f;

    private RawImage imagem;
    private AspectRatioFitter proporcao;
    private CanvasGroup grupoImagem;
    private CanvasGroup grupoLegenda;
    private CanvasGroup grupoDica;
    private Text legenda;
    private bool avancar;
    private bool pular;

    // Roda a cutscene inteira e termina com a tela preta (o objeto some junto
    // com a cena do menu quando o jogo carrega).
    public static IEnumerator Tocar()
    {
        IntroCutscene cutscene = new GameObject("IntroCutscene").AddComponent<IntroCutscene>();
        yield return cutscene.Rodar();
    }

    private IEnumerator Rodar()
    {
        Montar();

        for (int i = 0; i < Quadros.Length && !pular; i++)
        {
            Texture2D textura = Resources.Load<Texture2D>(PastaResources + Quadros[i].imagem);
            if (textura == null)
            {
                Debug.LogWarning("IntroCutscene: imagem não encontrada em Resources/" + PastaResources + Quadros[i].imagem);
                continue;
            }

            imagem.texture = textura;
            proporcao.aspectRatio = (float)textura.width / textura.height;
            string texto = Quadros[i].legenda;
            legenda.text = "";
            avancar = false;

            float duracaoLegenda = texto.Length / Mathf.Max(1f, letrasPorSegundo);
            float total = tempoDoFade + duracaoLegenda + tempoAposLegenda;
            float t = 0f;
            bool completa = false;

            while (!pular && t < total)
            {
                t += Time.unscaledDeltaTime;
                grupoImagem.alpha = Mathf.Clamp01(t / tempoDoFade);
                grupoLegenda.alpha = grupoImagem.alpha;
                grupoDica.alpha = Mathf.MoveTowards(grupoDica.alpha, 1f, Time.unscaledDeltaTime);
                Escalar(t / (total + tempoDoFade));

                if (avancar)
                {
                    avancar = false;
                    if (completa)
                    {
                        break;
                    }

                    // Primeiro toque completa a legenda; o próximo avança.
                    t = Mathf.Max(t, tempoDoFade + duracaoLegenda);
                }

                int letras = Mathf.Clamp(Mathf.FloorToInt((t - tempoDoFade * 0.5f) * letrasPorSegundo), 0, texto.Length);
                completa = letras >= texto.Length;
                legenda.text = texto.Substring(0, letras);
                yield return null;
            }

            legenda.text = texto;
            bool ultimo = i == Quadros.Length - 1 || pular;
            float alfa = grupoImagem.alpha;
            for (float f = 0f; f < tempoDoFade; f += Time.unscaledDeltaTime)
            {
                float a = Mathf.Lerp(alfa, 0f, f / tempoDoFade);
                grupoImagem.alpha = a;
                grupoLegenda.alpha = a;
                if (ultimo)
                {
                    grupoDica.alpha = Mathf.Min(grupoDica.alpha, a);
                }
                Escalar((t + f) / (total + tempoDoFade));
                yield return null;
            }

            grupoImagem.alpha = 0f;
            grupoLegenda.alpha = 0f;
        }

        grupoDica.alpha = 0f;
    }

    private void Escalar(float progresso)
    {
        imagem.rectTransform.localScale = Vector3.one * (1f + zoom * Mathf.Clamp01(progresso));
    }

    private void Update()
    {
        Keyboard k = Keyboard.current;
        Gamepad g = Gamepad.current;
        Mouse m = Mouse.current;

        if ((k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame))
        {
            pular = true;
        }

        if ((k != null && (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame ||
                           k.numpadEnterKey.wasPressedThisFrame)) ||
            (g != null && g.buttonSouth.wasPressedThisFrame) ||
            (m != null && m.leftButton.wasPressedThisFrame) || TouchControls.TocouNaTela)
        {
            avancar = true;
        }
    }

    private void Montar()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5000;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        Font fonte = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // Fundo preto que cobre tudo (inclusive o menu e seus cliques).
        Image fundo = Criar<Image>("Fundo", transform);
        fundo.color = Color.black;
        Esticar(fundo.rectTransform);

        // Imagem em tela cheia, mantendo a proporção.
        RectTransform area = Criar<RectTransform>("Area", transform);
        Esticar(area);
        area.gameObject.AddComponent<RectMask2D>();
        grupoImagem = area.gameObject.AddComponent<CanvasGroup>();
        grupoImagem.alpha = 0f;

        imagem = Criar<RawImage>("Quadro", area);
        imagem.raycastTarget = false;
        proporcao = imagem.gameObject.AddComponent<AspectRatioFitter>();
        proporcao.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        // Faixa da legenda, escurecendo de baixo para cima.
        Image faixa = Criar<Image>("FaixaLegenda", transform);
        faixa.color = new Color(0f, 0f, 0f, 0.72f);
        faixa.raycastTarget = false;
        RectTransform rf = faixa.rectTransform;
        rf.anchorMin = new Vector2(0f, 0f);
        rf.anchorMax = new Vector2(1f, 0f);
        rf.pivot = new Vector2(0.5f, 0f);
        rf.anchoredPosition = new Vector2(0f, 70f);
        rf.sizeDelta = new Vector2(0f, 190f);
        grupoLegenda = faixa.gameObject.AddComponent<CanvasGroup>();
        grupoLegenda.alpha = 0f;

        legenda = Criar<Text>("Legenda", faixa.transform);
        legenda.font = fonte;
        legenda.fontSize = 34;
        legenda.lineSpacing = 1.15f;
        legenda.alignment = TextAnchor.MiddleCenter;
        legenda.horizontalOverflow = HorizontalWrapMode.Wrap;
        legenda.verticalOverflow = VerticalWrapMode.Overflow;
        legenda.color = new Color(1f, 0.96f, 0.88f);
        legenda.raycastTarget = false;
        RectTransform rl = legenda.rectTransform;
        Esticar(rl);
        rl.offsetMin = new Vector2(180f, 10f);
        rl.offsetMax = new Vector2(-180f, -10f);
        Shadow sombra = legenda.gameObject.AddComponent<Shadow>();
        sombra.effectColor = new Color(0f, 0f, 0f, 0.9f);
        sombra.effectDistance = new Vector2(2f, -2f);

        // Dica dos controles no canto.
        Text dica = Criar<Text>("Dica", transform);
        dica.font = fonte;
        dica.fontSize = 22;
        dica.alignment = TextAnchor.LowerRight;
        dica.color = new Color(1f, 1f, 1f, 0.6f);
        dica.text = TouchControls.Ativo
            ? "Toque para avançar"
            : "Clique / Enter / A: avançar     Esc / B: pular";
        dica.raycastTarget = false;
        RectTransform rd = dica.rectTransform;
        rd.anchorMin = new Vector2(1f, 0f);
        rd.anchorMax = new Vector2(1f, 0f);
        rd.pivot = new Vector2(1f, 0f);
        rd.anchoredPosition = new Vector2(-36f, 22f);
        rd.sizeDelta = new Vector2(900f, 36f);
        grupoDica = dica.gameObject.AddComponent<CanvasGroup>();
        grupoDica.alpha = 0f;
    }

    private static T Criar<T>(string nome, Transform pai) where T : Component
    {
        GameObject go = new GameObject(nome, typeof(RectTransform));
        go.transform.SetParent(pai, false);
        return typeof(T) == typeof(RectTransform) ? go.GetComponent<T>() : go.AddComponent<T>();
    }

    private static void Esticar(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
