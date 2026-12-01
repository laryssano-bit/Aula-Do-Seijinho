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
            (interactAction.WasPressedThisFrame() ||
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

    public void Open(DialogueData dialogue)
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
        bipMovement.enabled = false;
        dialoguePanel.SetActive(true);
        lastTransitionFrame = Time.frameCount;
    }

    private void Avancar()
    {
        if (currentLineIndex + 1 < currentDialogue.lines.Count)
        {
            currentLineIndex++;
            lineText.text = currentDialogue.lines[currentLineIndex] ?? string.Empty;
            return;
        }

        Fechar();
    }

    private void Fechar()
    {
        bool unlocksLightPulse = currentDialogue.unlocksLightPulse;
        dialoguePanel.SetActive(false);
        bipMovement.enabled = true;
        currentDialogue = null;
        lastTransitionFrame = Time.frameCount;

        if (unlocksLightPulse)
        {
            QuestFlags.HasLightPulse = true;
        }
    }
}
