using UnityEngine;

public class LightPulse : MonoBehaviour
{
    [Header("Pulso de Luz")]
    public int damage = 15;
    public float lifetime = 3f;

    private Transform owner;

    private void Awake()
    {
        Destroy(gameObject, lifetime);
    }

    public void SetOwner(Transform projectileOwner)
    {
        owner = projectileOwner;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.isTrigger || IsPlayer(other.transform))
        {
            return;
        }

        Health health = other.GetComponentInParent<Health>();
        if (health != null)
        {
            health.TakeDamage(damage);
        }

        Destroy(gameObject);
    }

    private bool IsPlayer(Transform target)
    {
        if (owner != null && (target == owner || target.IsChildOf(owner)))
        {
            return true;
        }

        for (Transform current = target; current != null; current = current.parent)
        {
            if (current.CompareTag("Player") || current.gameObject.layer == LayerMask.NameToLayer("Player"))
            {
                return true;
            }
        }

        return false;
    }
}
