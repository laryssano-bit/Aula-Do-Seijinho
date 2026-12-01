using UnityEngine;
using UnityEngine.UI;

public class HealthBar : MonoBehaviour
{
    [Header("Referências")]
    public Slider slider;
    public Health health;
    public bool faceCamera;

    private void OnEnable()
    {
        if (slider == null)
        {
            slider = GetComponent<Slider>();
        }

        if (slider == null || health == null)
        {
            Debug.LogError("HealthBar precisa de um Slider e de uma referência a Health.", this);
            return;
        }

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
        if (slider == null)
        {
            return;
        }

        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = maximo > 0
            ? Mathf.Clamp01((float)atual / maximo)
            : 0f;
    }
}
