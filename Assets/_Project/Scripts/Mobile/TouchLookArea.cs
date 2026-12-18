using UnityEngine;
using UnityEngine.EventSystems;

// Arrastar o dedo aqui gira a câmera (lido pelo PlayerCameraFollow). Também vai
// no botão do Pulso, para mirar enquanto a carga enche.
public class TouchLookArea : MonoBehaviour, IInitializePotentialDragHandler, IDragHandler
{
    [Tooltip("Graus por ponto arrastado, numa tela de 1080 de altura.")]
    public float sensitivity = 0.16f;

    private static Vector2 acumulado;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Zerar()
    {
        acumulado = Vector2.zero;
    }

    // Giro pedido desde a última leitura, em graus.
    public static Vector2 Consumir()
    {
        Vector2 giro = acumulado;
        acumulado = Vector2.zero;
        return giro;
    }

    public void OnInitializePotentialDrag(PointerEventData eventData)
    {
        eventData.useDragThreshold = false; // responde ao menor movimento
    }

    public void OnDrag(PointerEventData eventData)
    {
        acumulado += eventData.delta * (sensitivity * 1080f / Mathf.Max(1, Screen.height));
    }
}
