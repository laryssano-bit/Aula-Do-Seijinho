using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Efeito dos botões do menu: o mouse em cima seleciona o botão (o mesmo
// destaque do teclado/controle) e o botão selecionado cresce um pouco e pulsa.
[RequireComponent(typeof(Selectable))]
public class MenuButtonFx : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IDeselectHandler
{
    public float selectedScale = 1.05f;
    public float pulse = 0.015f;
    public float speed = 12f;

    private Selectable selectable;
    private Vector3 baseScale;
    private bool selecionado;

    private void Awake()
    {
        selectable = GetComponent<Selectable>();
        baseScale = transform.localScale;
    }

    private void OnDisable()
    {
        selecionado = false;
        transform.localScale = baseScale;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (selectable.IsInteractable() && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(gameObject);
        }
    }

    public void OnSelect(BaseEventData eventData)
    {
        selecionado = true;
    }

    public void OnDeselect(BaseEventData eventData)
    {
        selecionado = false;
    }

    private void Update()
    {
        float alvo = 1f;
        if (selecionado && selectable.IsInteractable())
        {
            alvo = selectedScale + Mathf.Sin(Time.unscaledTime * 5f) * pulse;
        }

        float atual = transform.localScale.x / Mathf.Max(0.0001f, baseScale.x);
        float novo = Mathf.Lerp(atual, alvo, 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
        transform.localScale = baseScale * novo;
    }
}
