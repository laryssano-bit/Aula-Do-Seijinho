using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

// Botão de toque que liga e desliga (Correr): o polegar fica livre para o analógico.
public class TouchToggleButton : OnScreenControl, IPointerDownHandler
{
    [InputControl(layout = "Button")]
    [SerializeField] private string caminho;

    public Image fundo;
    public Color corDesligado = new Color(0.05f, 0.12f, 0.2f, 0.55f);
    public Color corLigado = new Color(0.2f, 0.75f, 0.95f, 0.75f);

    private bool ligado;

    protected override string controlPathInternal
    {
        get => caminho;
        set => caminho = value;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        ligado = !ligado;
        SendValueToControl(ligado ? 1f : 0f);
        if (fundo != null)
        {
            fundo.color = ligado ? corLigado : corDesligado;
        }
    }
}
