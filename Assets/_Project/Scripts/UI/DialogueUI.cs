using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class DialogueUI : MonoBehaviour
{
    [Header("Referências")]
    public GameObject dialoguePanel;
    public TMP_Text nameText;
    public TMP_Text lineText;
    public PlayerMovement bipMovement;

    private InputAction interactAction;
    private DialogueData currentDialogue;
    private int currentLineIndex;
    private int lastTransitionFrame = -1;
    private PlayerMovement movimentoTravado;
    private bool movimentoEstavaLigado;
    private DialogueCinematic cinematica;

    public static DialogueUI Instance { get; private set; }

    public bool Busy
    {
        get
        {
            return (dialoguePanel != null && dialoguePanel.activeSelf) ||
                   Time.frameCount == lastTransitionFrame;
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError("Há mais de uma instância ativa de DialogueUI na cena.", this);
            enabled = false;
            return;
        }

        if (dialoguePanel == null || nameText == null || lineText == null || bipMovement == null)
        {
            Debug.LogError("DialogueUI precisa de painel, textos TMP e PlayerMovement do Bip.", this);
            enabled = false;
            return;
        }

        Instance = this;
        interactAction = InputSystem.actions != null
            ? InputSystem.actions.FindAction("Interact")
            : null;

        if (interactAction == null)
        {
            Debug.LogError("A ação Interact não foi encontrada no Input System.", this);
            enabled = false;
            Instance = null;
            return;
        }

        dialoguePanel.SetActive(false);
    }

    private void Update()
    {
        if (dialoguePanel.activeSelf &&
            Time.frameCount > lastTransitionFrame &&
            (interactAction.WasPressedThisFrame() || TouchControls.TocouNaTela ||
             (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)))
        {
            Avancar();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    // speaker: quem fala (ex.: o Lumen), para a cinemática enquadrar a conversa.
    public void Open(DialogueData dialogue, Transform speaker = null)
    {
        if (dialogue == null)
        {
            Debug.LogError("Não é possível abrir um diálogo nulo.", this);
            return;
        }

        if (dialogue.lines == null || dialogue.lines.Count == 0)
        {
            Debug.LogError($"O diálogo de {dialogue.speakerName} não possui falas.", dialogue);
            return;
        }

        if (!enabled || Instance != this)
        {
            Debug.LogError("DialogueUI não está configurado como a instância ativa.", this);
            return;
        }

        currentDialogue = dialogue;
        currentLineIndex = 0;
        nameText.text = dialogue.speakerName;
        lineText.text = dialogue.lines[currentLineIndex] ?? string.Empty;
        TravarBip();
        dialoguePanel.SetActive(true);
        lastTransitionFrame = Time.frameCount;
        IniciarCinematica(speaker);
    }

    // Trava o PlayerMovement que de fato move o Bip (o da raiz). O campo
    // bipMovement pode apontar para a cópia interna em Bip/Bip_Player, que
    // fica desligada: travá-la não parava o Bip e, ao fechar, ligá-la criava
    // um segundo controle de movimento.
    private void IniciarCinematica(Transform speaker)
    {
        if (speaker == null)
        {
            return;
        }

        if (cinematica == null)
        {
            cinematica = GetComponent<DialogueCinematic>();
            if (cinematica == null)
            {
                cinematica = gameObject.AddComponent<DialogueCinematic>();
            }
        }

        cinematica.Begin(speaker);
    }

    private void TravarBip()
    {
        Transform raiz = BipLocator.FindRoot(bipMovement != null ? bipMovement.transform : null);
        movimentoTravado = raiz != null ? raiz.GetComponent<PlayerMovement>() : bipMovement;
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

    private void Avancar()
    {
        if (currentLineIndex + 1 < currentDialogue.lines.Count)
        {
            currentLineIndex++;
            lineText.text = currentDialogue.lines[currentLineIndex] ?? string.Empty;
            if (cinematica != null)
            {
                cinematica.OnLine(currentLineIndex);
            }

            return;
        }

        Fechar();
    }

    private void Fechar()
    {
        bool unlocksLightPulse = currentDialogue.unlocksLightPulse;
        dialoguePanel.SetActive(false);
        DestravarBip();
        if (cinematica != null)
        {
            cinematica.End();
        }
        currentDialogue = null;
        lastTransitionFrame = Time.frameCount;

        if (unlocksLightPulse)
        {
            QuestFlags.HasLightPulse = true;
        }
    }
}
