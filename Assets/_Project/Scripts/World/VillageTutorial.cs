using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Treinamento obrigatório na Vila: o jogador precisa testar cada comando
// (andar, câmera, correr, pular, agachar, dash, golpe, falar com o Lumen e o
// Pulso de Luz) antes de sair da vila. Uma lista no canto da tela marca cada
// comando testado; enquanto falta algum, uma parede invisível fecha a saída da
// Vila para o corredor. Concluído, fica salvo (QuestFlags.VillageTutorialDone).
// Instala-se sozinho em toda cena com o Bip e o Chao_Vila.
public class VillageTutorial : MonoBehaviour
{
    private const string VillageFloorName = "Chao_Vila";
    private const string CorridorFloorName = "Chao_Corredor";

    private enum Passo { Andar, Olhar, Correr, Pular, Agachar, Dash, Golpe, Lumen, Pulso }

    private static readonly string[] Textos =
    {
        "Andar  –  W A S D / analógico esquerdo",
        "Olhar ao redor  –  mouse / analógico direito",
        "Correr  –  Shift enquanto anda",
        "Pular  –  Espaço / A",
        "Agachar  –  C / B",
        "Dash  –  Ctrl / RB",
        "Golpe  –  R / X",
        "Falar com o Arcano Lumen  –  E / Y",
        "Pulso de Luz  –  Q ou clique esquerdo",
    };

    // Os mesmos passos, na mesma ordem, com os controles do celular.
    private static readonly string[] TextosToque =
    {
        "Andar  –  analógico à esquerda",
        "Olhar ao redor  –  arraste à direita",
        "Correr  –  CORRER, e ande",
        "Pular  –  PULO",
        "Agachar  –  AGACHAR",
        "Dash  –  DASH",
        "Golpe  –  GOLPE",
        "Falar com o Arcano Lumen  –  FALAR",
        "Pulso de Luz  –  PULSO",
    };

    private readonly bool[] feito = new bool[Textos.Length];
    private float tempoAndando;
    private float tempoCorrendo;
    private float olhar;

    private InputAction move, look, sprint, jump, crouch, dash, attack, pulse;

    private GameObject barreira;
    private Vector3 barreiraPos;
    private CanvasGroup grupo;
    private Text titulo;
    private Text[] linhas;
    private Text aviso;
    private float avisoAte;
    private float concluidoEm = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        if (BipLocator.FindRoot() == null || GameObject.Find(VillageFloorName) == null ||
            FindAnyObjectByType<VillageTutorial>() != null)
        {
            return;
        }

        new GameObject("Treinamento_Vila").AddComponent<VillageTutorial>();
    }

    private void Start()
    {
        if (QuestFlags.VillageTutorialDone)
        {
            Destroy(gameObject);
            return;
        }

        // Jogo continuado com o Bip já fora da Vila (save antigo): não prende ele.
        Transform bip = BipLocator.FindRoot();
        if (bip != null && Medir(GameObject.Find(VillageFloorName), out Bounds vila) &&
            (bip.position.x < vila.min.x - 1f || bip.position.x > vila.max.x + 1f ||
             bip.position.z < vila.min.z - 1f || bip.position.z > vila.max.z + 1f))
        {
            QuestFlags.VillageTutorialDone = true;
            Destroy(gameObject);
            return;
        }

        move = Acao("Move");
        look = Acao("Look");
        sprint = Acao("Sprint");
        jump = Acao("Jump");
        crouch = Acao("Crouch");
        dash = Acao("Dash");
        attack = Acao("Attack");
        pulse = Acao("Pulse");

        CriarBarreira();
        MontarHud();
        Atualizar();
        Debug.Log("Treinamento da Vila: teste todos os comandos para liberar a saída.", this);
    }

    private static InputAction Acao(string nome)
    {
        return InputSystem.actions != null ? InputSystem.actions.FindAction(nome) : null;
    }

    private void Update()
    {
        if (concluidoEm >= 0f)
        {
            // Mostra "concluído" por alguns segundos e some.
            if (Time.time - concluidoEm > 4f)
            {
                grupo.alpha = Mathf.MoveTowards(grupo.alpha, 0f, Time.deltaTime * 2f);
                if (grupo.alpha <= 0f)
                {
                    Destroy(gameObject);
                }
            }
            return;
        }

        bool bloqueado = Time.timeScale <= 0f || GameOverScreen.Showing || PauseMenuHud.BloqueiaComandos ||
                         BipAwakening.Playing;
        grupo.alpha = Mathf.MoveTowards(grupo.alpha, bloqueado ? 0f : 1f, Time.unscaledDeltaTime * 4f);
        if (bloqueado)
        {
            return;
        }

        bool andando = move != null && move.ReadValue<Vector2>().sqrMagnitude > 0.25f;
        if (andando)
        {
            tempoAndando += Time.deltaTime;
        }
        Marcar(Passo.Andar, tempoAndando >= 1f);

        if (look != null)
        {
            olhar += look.ReadValue<Vector2>().magnitude;
        }
        Marcar(Passo.Olhar, olhar >= 150f);

        if (andando && sprint != null && sprint.IsPressed())
        {
            tempoCorrendo += Time.deltaTime;
        }
        Marcar(Passo.Correr, tempoCorrendo >= 0.6f);

        Marcar(Passo.Pular, Apertou(jump));
        Marcar(Passo.Agachar, Apertou(crouch));
        Marcar(Passo.Dash, Apertou(dash));
        Marcar(Passo.Golpe, Apertou(attack));
        Marcar(Passo.Lumen, QuestFlags.HasLightPulse);
        Marcar(Passo.Pulso, QuestFlags.HasLightPulse && Apertou(pulse));

        AvisarNaBarreira();
    }

    private static bool Apertou(InputAction acao)
    {
        return acao != null && acao.WasPressedThisFrame();
    }

    private void Marcar(Passo passo, bool condicao)
    {
        int i = (int)passo;
        if (!condicao || feito[i])
        {
            return;
        }

        feito[i] = true;
        Atualizar();

        foreach (bool f in feito)
        {
            if (!f)
            {
                return;
            }
        }

        Concluir();
    }

    private void Concluir()
    {
        QuestFlags.VillageTutorialDone = true;
        Transform bip = BipLocator.FindRoot();
        if (bip != null)
        {
            GameSave.Save(bip);
        }

        if (barreira != null)
        {
            Destroy(barreira);
        }

        concluidoEm = Time.time;
        titulo.text = "TREINAMENTO CONCLUÍDO!";
        titulo.color = new Color(0.55f, 1f, 0.6f);
        aviso.text = "A saída da Vila está livre. Siga para o Pátio das Sentinelas.";
        aviso.color = new Color(0.55f, 1f, 0.6f);
        avisoAte = Time.time + 4f;
        Debug.Log("Treinamento da Vila concluído: saída liberada.", this);
    }

    // Bip encostou na saída antes de terminar: avisa o que falta.
    private void AvisarNaBarreira()
    {
        Transform bip = BipLocator.FindRoot();
        if (barreira != null && bip != null)
        {
            Vector3 d = bip.position - barreiraPos;
            d.y = 0f;
            if (d.magnitude < 3f)
            {
                aviso.text = "Teste todos os comandos da lista para sair da Vila.";
                avisoAte = Time.time + 2.5f;
            }
        }

        aviso.enabled = Time.time < avisoAte;
    }

    private void Atualizar()
    {
        for (int i = 0; i < linhas.Length; i++)
        {
            bool ehPulso = (Passo)i == Passo.Pulso;
            bool travado = ehPulso && !QuestFlags.HasLightPulse;
            linhas[i].text = (feito[i] ? "[OK]  " : "[  ]  ") + (TouchControls.Ativo ? TextosToque : Textos)[i] +
                             (travado ? "  (fale com o Lumen)" : ehPulso ? "  (segure: carrega)" : "");
            linhas[i].color = feito[i] ? new Color(0.55f, 1f, 0.6f)
                            : travado ? new Color(1f, 1f, 1f, 0.45f)
                            : Color.white;
        }
    }

    // ---------- Parede invisível na saída da Vila ----------

    private void CriarBarreira()
    {
        GameObject vila = GameObject.Find(VillageFloorName);
        GameObject corredor = GameObject.Find(CorridorFloorName);
        if (!Medir(vila, out Bounds v) || !Medir(corredor, out Bounds c))
        {
            Debug.LogWarning("Treinamento da Vila: não achei Chao_Vila/Chao_Corredor; a saída não será bloqueada.", this);
            return;
        }

        // Lado da Vila onde o corredor encosta.
        Vector3 centro;
        Vector3 tamanho;
        const float altura = 8f;
        float largura = 0f;
        if (Mathf.Abs(c.min.z - v.max.z) < 1.5f || Mathf.Abs(c.max.z - v.min.z) < 1.5f)
        {
            bool norte = Mathf.Abs(c.min.z - v.max.z) < Mathf.Abs(c.max.z - v.min.z);
            float z = norte ? v.max.z + 0.4f : v.min.z - 0.4f;
            largura = c.size.x + 2f;
            centro = new Vector3(c.center.x, v.max.y + altura * 0.5f - 0.5f, z);
            tamanho = new Vector3(largura, altura, 0.5f);
        }
        else
        {
            bool leste = Mathf.Abs(c.min.x - v.max.x) < Mathf.Abs(c.max.x - v.min.x);
            float x = leste ? v.max.x + 0.4f : v.min.x - 0.4f;
            largura = c.size.z + 2f;
            centro = new Vector3(x, v.max.y + altura * 0.5f - 0.5f, c.center.z);
            tamanho = new Vector3(0.5f, altura, largura);
        }

        barreira = new GameObject("Barreira_Treinamento_Vila");
        barreira.layer = 2; // Ignore Raycast: câmera e tiros passam
        barreira.transform.position = centro;
        barreira.AddComponent<BoxCollider>().size = tamanho;
        barreiraPos = centro;
    }

    private static bool Medir(GameObject obj, out Bounds b)
    {
        b = default;
        if (obj == null)
        {
            return false;
        }

        Collider col = obj.GetComponent<Collider>();
        if (col != null)
        {
            b = col.bounds;
            return true;
        }

        Renderer r = obj.GetComponent<Renderer>();
        if (r != null)
        {
            b = r.bounds;
            return true;
        }

        return false;
    }

    // ---------- HUD ----------

    private void MontarHud()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        grupo = gameObject.AddComponent<CanvasGroup>();
        grupo.interactable = false;
        grupo.blocksRaycasts = false;
        grupo.alpha = 0f;
        Font fonte = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // Painel no canto superior direito.
        const float largura = 640f;
        float alturaPainel = 70f + Textos.Length * 34f + 20f;
        GameObject painel = new GameObject("Painel", typeof(RectTransform), typeof(Image));
        painel.transform.SetParent(transform, false);
        RectTransform rp = (RectTransform)painel.transform;
        rp.anchorMin = rp.anchorMax = rp.pivot = new Vector2(1f, 1f);
        rp.anchoredPosition = new Vector2(-30f, -30f);
        rp.sizeDelta = new Vector2(largura, alturaPainel);
        painel.GetComponent<Image>().color = new Color(0.03f, 0.07f, 0.12f, 0.78f);
        painel.GetComponent<Image>().raycastTarget = false;

        titulo = Texto("Titulo", painel.transform, fonte, 30, FontStyle.Bold, new Color(0.36f, 0.9f, 1f));
        Posicionar(titulo.rectTransform, 18f, largura - 36f, 44f);
        titulo.text = "TREINAMENTO DO BIP";

        linhas = new Text[Textos.Length];
        for (int i = 0; i < Textos.Length; i++)
        {
            linhas[i] = Texto("Passo_" + i, painel.transform, fonte, 23, FontStyle.Normal, Color.white);
            Posicionar(linhas[i].rectTransform, 70f + i * 34f, largura - 36f, 32f);
        }

        // Aviso no centro-baixo da tela.
        aviso = Texto("Aviso", transform, fonte, 32, FontStyle.Bold, new Color(1f, 0.85f, 0.4f));
        aviso.alignment = TextAnchor.MiddleCenter;
        RectTransform ra = aviso.rectTransform;
        ra.anchorMin = ra.anchorMax = ra.pivot = new Vector2(0.5f, 0f);
        ra.anchoredPosition = new Vector2(0f, 220f);
        ra.sizeDelta = new Vector2(1400f, 60f);
        aviso.enabled = false;
    }

    private static Text Texto(string nome, Transform pai, Font fonte, int tamanho, FontStyle estilo, Color cor)
    {
        GameObject go = new GameObject(nome, typeof(RectTransform), typeof(Text), typeof(Outline));
        go.transform.SetParent(pai, false);
        Text t = go.GetComponent<Text>();
        t.font = fonte;
        t.fontSize = tamanho;
        t.fontStyle = estilo;
        t.color = cor;
        t.alignment = TextAnchor.MiddleLeft;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.raycastTarget = false;
        go.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        return t;
    }

    private static void Posicionar(RectTransform rt, float topo, float largura, float altura)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(18f, -topo);
        rt.sizeDelta = new Vector2(largura, altura);
    }

    private void OnDestroy()
    {
        if (barreira != null)
        {
            Destroy(barreira);
        }
    }
}
