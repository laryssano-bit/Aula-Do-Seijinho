using UnityEngine;

public class LightPulse : MonoBehaviour
{
    [Header("Pulso de Luz")]
    public int damage = 15;
    public float lifetime = 3f;

    private Transform owner;
    private SphereCollider projectileCollider;
    private Vector3 previousPosition;
    private readonly RaycastHit[] sweepHits = new RaycastHit[16];
    private Health aimTarget;
    private Vector3 launchPosition;
    private Vector3 launchDirection;
    private float aimTargetDistance;
    private bool consumed;

    private void Awake()
    {
        projectileCollider = GetComponent<SphereCollider>();
        if (projectileCollider == null)
        {
            Debug.LogError("LightPulse precisa de um SphereCollider para detectar impactos.", this);
            enabled = false;
            return;
        }

        previousPosition = transform.position;
        launchPosition = transform.position;
        Destroy(gameObject, lifetime);
    }

    private void FixedUpdate()
    {
        if (consumed)
        {
            return;
        }

        Vector3 currentPosition = transform.position;
        Vector3 travel = currentPosition - previousPosition;
        float distance = travel.magnitude;
        if (distance > 0.0001f)
        {
            Vector3 extents = projectileCollider.bounds.extents;
            float radius = Mathf.Max(extents.x, Mathf.Max(extents.y, extents.z));
            int hitCount = Physics.SphereCastNonAlloc(
                previousPosition,
                radius,
                travel / distance,
                sweepHits,
                distance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide);

            int closestHitIndex = -1;
            float closestDistance = float.PositiveInfinity;
            for (int i = 0; i < hitCount; i++)
            {
                Collider hitCollider = sweepHits[i].collider;
                if (hitCollider == null || IsPlayer(hitCollider.transform))
                {
                    continue;
                }

                Health health = hitCollider.GetComponentInParent<Health>();
                if (health == null && (hitCollider.isTrigger || IsEnemy(hitCollider.transform)))
                {
                    continue;
                }

                if (sweepHits[i].distance < closestDistance)
                {
                    closestDistance = sweepHits[i].distance;
                    closestHitIndex = i;
                }
            }

            if (closestHitIndex >= 0)
            {
                TryImpact(sweepHits[closestHitIndex].collider);
            }
        }

        if (!consumed && aimTarget != null)
        {
            float travelledDistance = Vector3.Dot(
                currentPosition - launchPosition,
                launchDirection);
            float impactDistance = Mathf.Max(0f, aimTargetDistance - projectileCollider.bounds.extents.magnitude);
            if (travelledDistance >= impactDistance)
            {
                TryImpact(aimTarget);
            }
        }

        previousPosition = currentPosition;
    }

    public void SetOwner(Transform projectileOwner)
    {
        owner = projectileOwner;
    }

    public void SetAimTarget(Health target, Vector3 aimPoint, Vector3 direction)
    {
        aimTarget = target;
        launchPosition = transform.position;
        launchDirection = direction.normalized;
        aimTargetDistance = Mathf.Max(0f, Vector3.Dot(aimPoint - launchPosition, launchDirection));
    }

    private void OnTriggerEnter(Collider other)
    {
        TryImpact(other);
    }

    private void TryImpact(Collider other)
    {
        if (consumed || other == null || IsPlayer(other.transform))
        {
            return;
        }

        Health health = other.GetComponentInParent<Health>();
        if (health == null)
        {
            if (other.isTrigger || IsEnemy(other.transform))
            {
                return;
            }

            consumed = true;
            Destroy(gameObject);
            return;
        }

        TryImpact(health);
    }

    private void TryImpact(Health health)
    {
        if (consumed || health == null)
        {
            return;
        }

        consumed = true;
        health.TakeDamage(damage);
        Destroy(gameObject);
    }

    private bool IsEnemy(Transform target)
    {
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer < 0)
        {
            return false;
        }

        for (Transform current = target; current != null; current = current.parent)
        {
            if (current.gameObject.layer == enemyLayer)
            {
                return true;
            }
        }

        return false;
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
