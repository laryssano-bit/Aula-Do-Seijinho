using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class Interactable : MonoBehaviour
{
    [Header("Interação")]
    public DialogueData dialogue;
    public TMP_Text promptText;
    public Canvas promptCanvas;
    public PlayerMovement playerMovement;
    [Tooltip("Distância máxima (m) entre o Bip e a borda do corpo do personagem para poder interagir.")]
    public float interactDistance = 0.8f;
    [Tooltip("Limite (m) para a metade da largura do corpo, para um modelo grande não esticar o alcance.")]
    public float maxBodyRadius = 0.6f;
    [Tooltip("Diferença de altura máxima (m), para não conversar de outro andar.")]
    public float maxHeightDifference = 2f;
    [Tooltip("Escreve no Console o alcance e a distância em que a conversa foi liberada.")]
    public bool logRange = true;

    private InputAction interactAction;
    private float bodyRadius = -1f;
    private Vector3 bodyCenter;
    private float bodyTop = float.NaN;
    private float bodyWidth;
    [Tooltip("Acima desta largura (m) o objeto não é tratado como personagem.")]
    public float maxCharacterWidth = 4f;
    [Tooltip("Altura (m) do aviso acima da cabeça do personagem.")]
    public float promptHeightAboveHead = 0.35f;

    // O Canvas_Interactables fica solto na raiz da cena, parado onde o setup o
    // deixou; se o personagem mudou de lugar, o aviso aparecia no lugar errado.
    // Quem mostra o aviso o coloca acima da própria cabeça, virado para a câmera.
    private void PosicionarAviso()
    {
        Canvas canvas = promptCanvas != null ? promptCanvas : promptText.canvas;
        if (canvas == null || canvas.renderMode != RenderMode.WorldSpace)
        {
            return;
        }

        // Canvas filho do próprio personagem já anda com ele.
        if (canvas.transform.IsChildOf(transform))
        {
            return;
        }

        float topo = float.IsNaN(bodyTop) ? transform.position.y + 2f : bodyTop;
        canvas.transform.position = new Vector3(bodyCenter.x, topo + promptHeightAboveHead, bodyCenter.z);

        Camera cam = Camera.main;
        if (cam != null)
        {
            canvas.transform.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
        }
    }
    private bool estavaPerto;

    private void Awake()
    {
        interactAction = InputSystem.actions != null
            ? InputSystem.actions.FindAction("Interact")
            : null;

        if (dialogue == null || promptText == null || playerMovement == null)
        {
            Debug.LogError("Interactable precisa de um diálogo, texto de aviso e PlayerMovement.", this);
            enabled = false;
            return;
        }

        if (interactAction == null)
        {
            Debug.LogError("A ação Interact não foi encontrada no Input System. A tecla E continuará disponível como alternativa.", this);
        }

        if (TouchControls.Ativo)
        {
            promptText.text = "Toque em FALAR para conversar";
        }

        SetPromptVisible(false);
    }

    // Se outro Interactable usa o mesmo aviso e o aviso pertence a ele (está
    // mais perto dele na hierarquia), este é uma cópia: desliga e avisa.
    // Ex.: o setup do Lumen rodado por engano no Chao_Vila; os dois brigavam
    // pelo mesmo texto e um escondia o que o outro mostrava.
    private void Start()
    {
        // Um "personagem" com mais de 4 m de largura é chão ou prédio (ex.: o
        // setup do Lumen aplicado no Chao_Vila): desliga em vez de disputar o aviso.
        MedirCorpo();
        if (bodyWidth > maxCharacterWidth)
        {
            Debug.LogWarning(
                $"{name}: tem {bodyWidth:F1} m de largura, não parece um personagem; a interação foi desligada. " +
                $"Remova o componente Interactable (e o SphereCollider trigger e o Rigidbody do setup) de '{name}'.",
                this);
            enabled = false;
            return;
        }

        int meuNivel = NiveisAte(promptText.transform, transform);
        foreach (Interactable outro in FindObjectsByType<Interactable>())
        {
            if (outro == this || !outro.enabled || outro.promptText != promptText)
            {
                continue;
            }

            int nivelDoOutro = NiveisAte(promptText.transform, outro.transform);
            if (nivelDoOutro < meuNivel)
            {
                Debug.LogWarning(
                    $"{name}: Interactable duplicado, usa o aviso de '{outro.name}'. Foi desligado; " +
                    $"remova o componente Interactable (e o SphereCollider trigger e o Rigidbody do setup) de '{name}'.",
                    this);
                enabled = false;
                return;
            }
        }
    }

    // Quantos pais separam o aviso deste objeto (int.MaxValue se não for filho dele).
    private static int NiveisAte(Transform aviso, Transform dono)
    {
        int niveis = 0;
        for (Transform t = aviso; t != null; t = t.parent, niveis++)
        {
            if (t == dono)
            {
                return niveis;
            }
        }

        return int.MaxValue;
    }

    private void Update()
    {
        bool canInteract = IsPlayerInRange() &&
                           DialogueUI.Instance != null &&
                           !DialogueUI.Instance.Busy;

        // Um aviso por vez: quem está mostrando o texto é o único que o esconde.
        if (canInteract)
        {
            donos[promptText] = this;
        }
        else if (donos.TryGetValue(promptText, out Interactable dono) && dono == this)
        {
            donos.Remove(promptText);
        }

        bool souDono = donos.TryGetValue(promptText, out Interactable atual) && atual == this;
        if (souDono || !donos.ContainsKey(promptText))
        {
            SetPromptVisible(souDono);
        }

        if (souDono)
        {
            PosicionarAviso();
        }

        bool pressedInteract = interactAction != null && interactAction.WasPressedThisFrame();
        bool pressedE = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
        if (souDono && (pressedInteract || pressedE))
        {
            donos.Remove(promptText);
            SetPromptVisible(false);
            DialogueUI.Instance.Open(dialogue, transform);
        }
    }

    private static readonly System.Collections.Generic.Dictionary<TMP_Text, Interactable> donos =
        new System.Collections.Generic.Dictionary<TMP_Text, Interactable>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void LimparDonos()
    {
        donos.Clear();
    }

    // Distância em metros reais, na horizontal, entre o Bip e a borda do corpo
    // do personagem. Não usa o raio do trigger: ele é multiplicado pela escala
    // do modelo e, num Lumen grande, deixava conversar de muito longe.
    private bool IsPlayerInRange()
    {
        if (playerMovement == null)
        {
            return false;
        }

        Transform bip = BipLocator.FindRoot(playerMovement.transform);
        if (bip == null)
        {
            bip = playerMovement.transform;
        }

        CharacterController controller = bip.GetComponentInChildren<CharacterController>();
        if (controller == null || !controller.enabled)
        {
            return false;
        }

        MedirCorpo();
        Vector3 alvo = new Vector3(bodyCenter.x, transform.position.y, bodyCenter.z);
        Vector3 pontoDoBip = controller.bounds.ClosestPoint(alvo);
        Vector3 diferenca = pontoDoBip - alvo;
        if (Mathf.Abs(diferenca.y) > maxHeightDifference)
        {
            return false;
        }

        diferenca.y = 0f;
        float distancia = diferenca.magnitude;
        float alcance = bodyRadius + interactDistance;
        bool perto = distancia <= alcance;
        if (perto && !estavaPerto && logRange)
        {
            Debug.Log($"{name}: interação liberada com o Bip a {distancia:F2} m do centro " +
                      $"(corpo {bodyRadius:F2} m + alcance {interactDistance:F2} m = {alcance:F2} m).", this);
        }

        estavaPerto = perto;
        return perto;
    }

    // Centro e raio do corpo pelo modelo visível (malhas), não por colisores:
    // um colisor grande no personagem esticava o alcance. O raio tem limite.
    private void MedirCorpo()
    {
        if (bodyRadius >= 0f)
        {
            return;
        }

        bodyCenter = transform.position;
        bodyRadius = 0f;
        bool achou = false;
        Bounds b = default;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || r.GetComponentInParent<Canvas>() != null)
            {
                continue;
            }

            if (!achou)
            {
                b = r.bounds;
                achou = true;
            }
            else
            {
                b.Encapsulate(r.bounds);
            }
        }

        if (achou)
        {
            bodyCenter = b.center;
            bodyTop = b.max.y;
            bodyWidth = Mathf.Max(b.size.x, b.size.z);
            bodyRadius = Mathf.Min(Mathf.Min(b.size.x, b.size.z) * 0.5f, maxBodyRadius);
        }

        if (logRange)
        {
            Debug.Log($"{name}: alcance de interação = corpo {bodyRadius:F2} m + {interactDistance:F2} m " +
                      $"= {bodyRadius + interactDistance:F2} m do centro do modelo.", this);
        }
    }

    private void OnDisable()
    {
        if (promptText != null && donos.TryGetValue(promptText, out Interactable dono) && dono == this)
        {
            donos.Remove(promptText);
            SetPromptVisible(false);
        }
    }

    // Mostra no Editor o alcance real da conversa.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
        float raio = (Application.isPlaying && bodyRadius >= 0f ? bodyRadius : 0f) + interactDistance;
        Vector3 centro = Application.isPlaying && bodyRadius >= 0f
            ? new Vector3(bodyCenter.x, transform.position.y, bodyCenter.z)
            : transform.position;
        const int segmentos = 40;
        for (int i = 0; i < segmentos; i++)
        {
            float a = i * Mathf.PI * 2f / segmentos;
            float b = (i + 1) * Mathf.PI * 2f / segmentos;
            Gizmos.DrawLine(centro + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * raio,
                            centro + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * raio);
        }
    }

    private void SetPromptVisible(bool visible)
    {
        if (promptText == null)
        {
            return;
        }

        if (promptText.gameObject.activeSelf != visible)
        {
            promptText.gameObject.SetActive(visible);
        }
    }
}
