using UnityEngine;
using UnityEngine.InputSystem;

public class AimReticleUI : MonoBehaviour
{
    [Header("Referências")]
    public RectTransform canvasRect;
    public RectTransform reticleRect;
    public CanvasGroup visibilityGroup;

    private void LateUpdate()
    {
        if (canvasRect == null || reticleRect == null)
        {
            return;
        }

        if (visibilityGroup != null)
        {
            bool dialogueBusy = DialogueUI.Instance != null && DialogueUI.Instance.Busy;
            visibilityGroup.alpha = dialogueBusy ? 0f : 1f;
        }

        if (Mouse.current != null &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect,
                Mouse.current.position.ReadValue(),
                null,
                out Vector2 localPosition))
        {
            reticleRect.anchoredPosition = localPosition;
        }
    }
}
