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

        Health healthNosPais = GetComponentInParent<Health>();
        if (healthNosPais == null)
        {
            // Barra do HUD (não está dentro de um personagem): usa sempre o Health
            // que as sentinelas atacam. A referência salva pelo menu "Criar Barra
            // de Vida" apontava para outro Health e a barra não descia.
            Health vidaDoBip = BipLocator.FindHealth();
            if (vidaDoBip != null && vidaDoBip != health)
            {
                if (health != null)
                {
                    Debug.Log(
                        $"HealthBar: trocando o Health de '{health.name}' para o do Bip ('{vidaDoBip.name}').",
                        this);
                }

                health = vidaDoBip;
            }
        }
        else if (health == null)
        {
            health = healthNosPais;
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

        // A largura do preenchimento vem do valor do Slider. "Filled" com fillAmount
        // não funciona aqui: a imagem não tem sprite e, sem sprite, o Unity ignora
        // o fillAmount e desenha a barra sempre cheia.
        if (fillImage.type == Image.Type.Filled)
        {
            fillImage.type = Image.Type.Simple;
        }

        slider.wholeNumbers = false;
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
        slider.SetValueWithoutNotify(proporcao);
    }
}
