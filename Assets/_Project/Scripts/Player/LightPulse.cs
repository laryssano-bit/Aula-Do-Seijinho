using UnityEngine;

public class LightPulse : MonoBehaviour
{
    [Header("Pulso de Luz")]
    public int damage = 15;
    public float lifetime = 3f;

    [Header("Luz do disparo")]
    public Color lightColor = new Color(0.3f, 0.88f, 1f);
    [Tooltip("Brilho da luz enquanto o Pulso voa.")]
    public float lightIntensity = 6f;
    [Tooltip("Alcance da luz (m).")]
    public float lightRange = 9f;
    [Tooltip("Quantas vezes mais forte é o clarão na hora do disparo.")]
    public float muzzleFlash = 2f;
    public float muzzleFlashTime = 0.12f;
    [Tooltip("Quantas vezes mais forte é o estouro de luz no impacto.")]
    public float impactFlash = 2.5f;
    public float impactFadeTime = 0.35f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private Transform owner;
    private SphereCollider projectileCollider;
    private Vector3 previousPosition;
    private readonly RaycastHit[] sweepHits = new RaycastHit[16];
    private Health aimTarget;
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
        Destroy(gameObject, lifetime);
    }

    // No Start, para a luz já sair com os valores do pulso carregado.
    private void Start()
    {
        PulseLight.Criar(this);
    }

    // Pulso carregado: maior, mais forte, mais brilhante e com rastro de luz.
    // Chamado logo depois de criar o projétil.
    public void Carregar(int dano, float tamanho, float brilho)
    {
        damage = dano;
        transform.localScale *= tamanho;
        lightIntensity *= brilho;
        lightRange *= Mathf.Sqrt(brilho);
        if (projectileCollider != null)
        {
            // O corpo cresce menos que o visual, para não raspar em paredes e no chão.
            projectileCollider.radius *= Mathf.Lerp(1f, tamanho, 0.4f) / tamanho;
        }

        PulseTrail.Criar(transform, lightColor, lightIntensity);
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
                if (hitCollider == null || IsOwner(hitCollider.transform))
                {
                    continue;
                }

                Health health = hitCollider.GetComponentInParent<Health>();
                if (health != aimTarget && IsPlayer(hitCollider.transform))
                {
                    continue;
                }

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

        previousPosition = currentPosition;
    }

    public void SetOwner(Transform projectileOwner)
    {
        owner = projectileOwner;
    }

    public void SetAimTarget(Health target)
    {
        aimTarget = target;
    }

    public void SetProjectileColor(Color color)
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        MaterialPropertyBlock propertyBlock = new MaterialPropertyBlock();

        foreach (Renderer projectileRenderer in renderers)
        {
            Material[] materials = projectileRenderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null)
                {
                    continue;
                }

                projectileRenderer.GetPropertyBlock(propertyBlock, i);
                if (material.HasProperty(BaseColorId))
                {
                    propertyBlock.SetColor(BaseColorId, color);
                }

                if (material.HasProperty(ColorId))
                {
                    propertyBlock.SetColor(ColorId, color);
                }

                if (material.HasProperty(EmissionColorId))
                {
                    propertyBlock.SetColor(EmissionColorId, color * 3f);
                }

                projectileRenderer.SetPropertyBlock(propertyBlock, i);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryImpact(other);
    }

    private void TryImpact(Collider other)
    {
        if (consumed || other == null || IsOwner(other.transform))
        {
            return;
        }

        Health health = other.GetComponentInParent<Health>();
        if (health != aimTarget && IsPlayer(other.transform))
        {
            return;
        }

        if (health == null)
        {
            if (other.isTrigger || IsEnemy(other.transform))
            {
                return;
            }

            TryStun(other.transform);
            consumed = true;
            Destroy(gameObject);
            return;
        }

        TryStun(other.transform);
        TryImpact(health);
    }

    private void TryStun(Transform target)
    {
        MonoBehaviour[] behaviours = target.GetComponentsInParent<MonoBehaviour>(true);
        foreach (MonoBehaviour behaviour in behaviours)
        {
            if (behaviour is IStunnable stunnable)
            {
                stunnable.TryStun();
            }
        }
    }

    private void TryImpact(Health health)
    {
        if (consumed || health == null)
        {
            return;
        }

        consumed = true;
        // Escudo do Imperador Rubro: Pulso pela frente com a guarda alta é bloqueado.
        if (!BossShield.Blocks(health, previousPosition))
        {
            health.TakeDamage(damage);
        }

        Destroy(gameObject);
    }

    // Quem disparou nunca é atingido pelo próprio projétil (nem pela própria hitbox).
    private bool IsOwner(Transform target)
    {
        return owner != null && (target == owner || target.IsChildOf(owner));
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
