using System.Collections.Generic;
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

    private readonly HashSet<Collider> playerColliders = new HashSet<Collider>();
    private InputAction interactAction;
    private SphereCollider interactionTrigger;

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

        interactionTrigger = GetComponent<SphereCollider>();
        if (interactionTrigger == null || !interactionTrigger.isTrigger)
        {
            Debug.LogError("Interactable precisa de um SphereCollider configurado como trigger.", this);
            enabled = false;
            return;
        }

        SetPromptVisible(false);
    }

    private void Update()
    {
        bool canInteract = IsPlayerInRange() &&
                           DialogueUI.Instance != null &&
                           !DialogueUI.Instance.Busy;
        SetPromptVisible(canInteract);

        bool pressedInteract = interactAction != null && interactAction.WasPressedThisFrame();
        bool pressedE = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
        if (canInteract && (pressedInteract || pressedE))
        {
            SetPromptVisible(false);
            DialogueUI.Instance.Open(dialogue);
        }
    }

    private bool IsPlayerInRange()
    {
        if (playerColliders.Count > 0)
        {
            return true;
        }

        if (playerMovement == null || !playerMovement.enabled || interactionTrigger == null)
        {
            return false;
        }

        CharacterController controller = playerMovement.GetComponent<CharacterController>();
        if (controller == null || !controller.enabled)
        {
            return false;
        }

        Vector3 center = interactionTrigger.transform.TransformPoint(interactionTrigger.center);
        Vector3 scale = interactionTrigger.transform.lossyScale;
        float radius = interactionTrigger.radius * Mathf.Max(
            Mathf.Abs(scale.x),
            Mathf.Abs(scale.y),
            Mathf.Abs(scale.z));
        Vector3 closestPoint = controller.bounds.ClosestPoint(center);
        return (closestPoint - center).sqrMagnitude <= radius * radius;
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerMovement movement = other.GetComponentInParent<PlayerMovement>();
        if (movement != null && movement.enabled && IsPlayer(movement.transform))
        {
            playerColliders.Add(other);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        playerColliders.Remove(other);
    }

    private void OnDisable()
    {
        playerColliders.Clear();
        SetPromptVisible(false);
    }

    private static bool IsPlayer(Transform target)
    {
        for (Transform current = target; current != null; current = current.parent)
        {
            if (current.CompareTag("Player"))
            {
                return true;
            }
        }

        return false;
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
