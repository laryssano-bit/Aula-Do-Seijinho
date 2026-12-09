using UnityEngine;

// Marca uma Sentinela para soltar uma bateria quando morrer.
public class BatteryDropper : MonoBehaviour
{
    private Health vida;
    private bool soltou;

    public static void Marcar(GameObject sentinela)
    {
        if (sentinela != null && sentinela.GetComponent<BatteryDropper>() == null)
        {
            sentinela.AddComponent<BatteryDropper>();
        }
    }

    private void Awake()
    {
        vida = GetComponentInChildren<Health>(true);
        if (vida == null)
        {
            Debug.LogWarning($"{name} foi marcada para soltar bateria, mas não tem Health.", this);
            return;
        }

        // Fica registrado mesmo se a Sentinela for desligada ao morrer (DisableOnDeath).
        vida.OnDeath.AddListener(Soltar);
    }

    private void OnDestroy()
    {
        if (vida != null)
        {
            vida.OnDeath.RemoveListener(Soltar);
        }
    }

    private void Soltar()
    {
        if (soltou)
        {
            return;
        }

        soltou = true;
        BatteryPickup.Spawn(vida.transform.position);
        Debug.Log($"{name} soltou uma bateria.", this);
    }
}
