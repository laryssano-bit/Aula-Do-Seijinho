using UnityEngine;

[RequireComponent(typeof(Health))]
public class DisableOnDeath : MonoBehaviour
{
    private Health health;

    private void OnEnable()
    {
        health = GetComponent<Health>();
        if (health == null)
        {
            Debug.LogError("DisableOnDeath precisa de Health no mesmo objeto.", this);
            return;
        }

        health.OnDeath.AddListener(Deactivate);
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.OnDeath.RemoveListener(Deactivate);
        }
    }

    private void Deactivate()
    {
        gameObject.SetActive(false);
    }
}
