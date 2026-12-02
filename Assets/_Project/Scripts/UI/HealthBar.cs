using UnityEngine;
using UnityEngine.UI;

public class HealthBar : MonoBehaviour
{
    [Header("Referências")]
    public Slider slider;
    public Health health;
    public bool faceCamera;

    private Image fillImage;

    private void OnEnable()
    {
        if (slider == null)
        {
            slider = GetComponent<Slider>();
        }

        if (health == null)
        {
            health = GetComponentInParent<Health>();
        }

        if (slider == null)
        {
            Debug.LogError("HealthBar precisa de um Slider.", this);
            return;
        }

        if (health == null)
        {
            Debug.LogError("HealthBar não encontrou Health no objeto ou nos pais.", this);
            return;
        }

        if (slider.fillRect == null)
        {
            Image[] images = slider.GetComponentsInChildren<Image>(true);
            foreach (Image image in images)
            {
                if (image.transform != slider.transform)
                {
                    slider.fillRect = image.rectTransform;
                    break;
                }
            }
        }

        if (slider.fillRect == null)
        {
            Debug.LogError("HealthBar precisa de uma imagem de preenchimento como filha do Slider.", this);
            return;
        }

        fillImage = slider.fillRect.GetComponent<Image>();
        if (fillImage == null)
        {
            Debug.LogError("A imagem de preenchimento do HealthBar precisa de um componente Image.", slider.fillRect);
            return;
        }

        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(1f);

        health.OnChanged.AddListener(AtualizarBarra);
        AtualizarBarra(health.Current, health.maxHealth);
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.OnChanged.RemoveListener(AtualizarBarra);
        }
    }

    private void LateUpdate()
    {
        if (fillImage != null && health != null)
        {
            AtualizarBarra(health.Current, health.maxHealth);
        }

        if (!faceCamera || Camera.main == null)
        {
            return;
        }

        Vector3 directionToCamera = Camera.main.transform.position - transform.position;
        if (directionToCamera.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(directionToCamera, Vector3.up);
        }
    }

    private void AtualizarBarra(int atual, int maximo)
    {
        if (slider == null || fillImage == null)
        {
            return;
        }

        float proporcao = maximo > 0
            ? Mathf.Clamp01((float)atual / maximo)
            : 0f;
        fillImage.fillAmount = proporcao;
    }
}
