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

        // Mira travada: retícula fixa no centro da tela. Senão, segue o mouse.
        Vector2 ponto = PlayerCameraFollow.MiraTravada || Mouse.current == null
            ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
            : Mouse.current.position.ReadValue();
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect,
                ponto,
                null,
                out Vector2 localPosition))
        {
            reticleRect.anchoredPosition = localPosition;
        }
    }
}
