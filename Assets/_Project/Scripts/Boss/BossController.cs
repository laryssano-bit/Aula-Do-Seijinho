using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

public class BossController : MonoBehaviour, IStunnable
{
    [Header("Referências")]
    public Animator animator;
    public Health health;
    public NavMeshAgent agent;
    public Transform player;

    [Header("Combate")]
    public float shieldRange = 4f;
    public float chargeRange = 10f;
    public float chargeSpeed = 14f;
    public float chargeCooldown = 6f;
    public float spikeCooldown = 8f;
    public int shieldDamage = 20;
    public int chargeDamage = 30;

    [Header("Invocações")]
    public GameObject spikePrefab;
    public GameObject guardPrefab;
    public GameObject corePrefab;
    public Transform[] summonPoints;

    [Header("Despertar")]
    public bool wakeUp;
    public float awakenTime = 2f;

    [Header("Depuração")]
    [Tooltip("Escreve no Console cada acerto e erro dos ataques do chefe.")]
    public bool debugCombat = true;

    [Header("Arena")]
    [Tooltip("Área de onde o chefe não pode sair. Vazio = procura 'Arena_Forja' na cena.")]
    public Collider arena;
    public string arenaName = "Arena_Forja";
    [Tooltip("Folga extra entre o corpo do chefe e a borda da arena.")]
    public float arenaMargin = 0.5f;
    [Tooltip("A luta final só começa quando o Bip entra na Forja Carmesim (ignora o wakeUp salvo na cena).")]
    public bool wakeWhenPlayerEntersArena = true;

    // Verdadeiro enquanto o Bip está dentro da Forja Carmesim.
    public bool PlayerInArena { get; private set; }

    private IState currentState;
    private bool deathHandled;
    private bool hasArena;
    private Bounds arenaBounds;

    public int Phase { get; private set; } = 1;
    // Só fica ligado durante o RecoverState (depois da investida).
    public bool CanBeStunned { get; set; }
    public bool Summoned { get; private set; }
    public float NextCharge { get; private set; }
    public float NextSpikes { get; private set; }

    private BossProceduralAnimation proceduralAnimation;

    private void Awake()
    {
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>(true);
        }

        if (health == null)
        {
            health = GetComponent<Health>();
        }

        if (agent == null)
        {
            agent = GetComponent<NavMeshAgent>();
        }

        proceduralAnimation = GetComponent<BossProceduralAnimation>();
        if (proceduralAnimation == null)
        {
            proceduralAnimation = gameObject.AddComponent<BossProceduralAnimation>();
        }

        if (player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null)
            {
                player = playerObject.transform;
            }
        }

        if (health == null)
        {
            Debug.LogError("BossController precisa de um componente Health.", this);
            enabled = false;
            return;
        }

        health.OnChanged.AddListener(OnHealthChanged);
        health.OnDeath.AddListener(OnDeath);

        if (GetComponent<BossHealthHud>() == null)
        {
            gameObject.AddComponent<BossHealthHud>();
        }

        ResolverArena();
        if (wakeWhenPlayerEntersArena && hasArena)
        {
            wakeUp = false;
        }
    }

    private void AtualizarEntradaNaArena()
    {
        PlayerInArena = hasArena && player != null &&
                        IsInsideArena(player.position) &&
                        player.position.y >= arenaBounds.min.y - 2f &&
                        player.position.y <= arenaBounds.max.y + 10f;

        if (PlayerInArena && !wakeUp && !deathHandled)
        {
            Debug.Log($"{name}: Bip entrou na Forja Carmesim, começa a luta final.", this);
            wakeUp = true;
        }
    }

    private void ResolverArena()
    {
        if (arena == null && !string.IsNullOrEmpty(arenaName))
        {
            GameObject arenaObject = GameObject.Find(arenaName);
            if (arenaObject != null)
            {
                arena = arenaObject.GetComponent<Collider>();
                if (arena == null)
                {
                    Renderer renderer = arenaObject.GetComponent<Renderer>();
                    if (renderer != null)
                    {
                        arenaBounds = renderer.bounds;
                        hasArena = true;
                        return;
                    }
                }
            }
        }

        if (arena != null)
        {
            arenaBounds = arena.bounds;
            hasArena = true;
            return;
        }

        Debug.LogWarning($"{name}: não encontrei '{arenaName}'; o chefe não ficará preso na Forja Carmesim.", this);
    }

    // Ponto mais próximo dentro da arena, descontando o corpo do chefe.
    internal Vector3 ClampToArena(Vector3 position)
    {
        if (!hasArena)
        {
            return position;
        }

        float folga = BodyRadius() + arenaMargin;
        float minX = arenaBounds.min.x + folga;
        float maxX = arenaBounds.max.x - folga;
        float minZ = arenaBounds.min.z + folga;
        float maxZ = arenaBounds.max.z - folga;
        position.x = minX <= maxX ? Mathf.Clamp(position.x, minX, maxX) : arenaBounds.center.x;
        position.z = minZ <= maxZ ? Mathf.Clamp(position.z, minZ, maxZ) : arenaBounds.center.z;
        return position;
    }

    internal bool IsInsideArena(Vector3 position)
    {
        return !hasArena ||
               (position.x >= arenaBounds.min.x && position.x <= arenaBounds.max.x &&
                position.z >= arenaBounds.min.z && position.z <= arenaBounds.max.z);
    }

    // Garantia final: se algo empurrar o chefe para fora, ele volta para dentro.
    private void LateUpdate()
    {
        if (!hasArena)
        {
            return;
        }

        Vector3 position = transform.position;
        Vector3 inside = ClampToArena(position);
        if ((inside - position).sqrMagnitude < 0.0001f)
        {
            return;
        }

        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.Warp(inside);
        }
        else
        {
            transform.position = inside;
        }
    }

    // Começa dormindo; o SleepState acorda quando wakeUp fica verdadeiro.
    private void Start()
    {
        if (currentState == null && !deathHandled)
        {
            ChangeState(new SleepState(this));
        }
    }

    private void Update()
    {
        AtualizarEntradaNaArena();
        if (currentState != null)
        {
            currentState.Tick();
        }

#if UNITY_EDITOR
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (keyboard.f1Key.wasPressedThisFrame)
        {
            BeginWakeUp();
        }

        if (keyboard.f2Key.wasPressedThisFrame && health != null)
        {
            health.TakeDamage(50);
        }

        if (keyboard.f3Key.wasPressedThisFrame)
        {
            TryStun();
        }
#endif
    }

    private void OnDestroy()
    {
        if (health == null)
        {
            return;
        }

        health.OnChanged.RemoveListener(OnHealthChanged);
        health.OnDeath.RemoveListener(OnDeath);
    }

    public void ChangeState(IState nextState)
    {
        if (nextState == null || currentState == nextState)
        {
            return;
        }

        string previousName = currentState != null ? currentState.GetType().Name : "nenhum";
        currentState?.Exit();
        currentState = nextState;
        Debug.Log($"{name}: {previousName} -> {currentState.GetType().Name}", this);
        currentState.Enter();
    }

    internal bool IsCurrentState(IState state)
    {
        return currentState == state;
    }

    public void TryStun()
    {
        if (!CanBeStunned || deathHandled)
        {
            return;
        }

        CanBeStunned = false;
        ChangeState(new StunState(this));
    }

    public void FacePlayer()
    {
        if (player == null)
        {
            return;
        }

        Vector3 direction = player.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }
    }

    // Acerta o Bip se ele estiver a até "range" metros da borda do corpo do
    // chefe, medindo só na horizontal (o chefe é enorme e o pivô do modelo
    // não fica no chão, então a distância 3D entre os centros sempre errava).
    public bool HitPlayer(int damage, float range, string attackName = "golpe")
    {
        if (player == null || damage <= 0 || range < 0f)
        {
            return false;
        }

        float gap = DistanceFromBody();
        if (gap > range)
        {
            if (debugCombat)
            {
                Debug.Log($"{name}: {attackName} errou, Bip a {gap:F2} m da borda do corpo (alcance {range:F2} m).", this);
            }

            return false;
        }

        Health playerHealth = BipLocator.FindHealth(BipLocator.FindRoot(player));
        if (playerHealth == null)
        {
            Debug.LogError("O jogador precisa de Health para receber dano do boss.", player);
            return false;
        }

        int before = playerHealth.Current;
        playerHealth.TakeDamage(damage);
        if (debugCombat)
        {
            Debug.Log($"{name}: {attackName} acertou o Bip, vida {before} -> {playerHealth.Current}.", this);
        }

        return true;
    }

    // Distância horizontal entre o Bip e a borda do corpo do chefe.
    internal float DistanceFromBody()
    {
        return Mathf.Max(0f, HorizontalDistanceToPlayer() - BodyRadius());
    }

    // F1 no Editor: o SleepState percebe wakeUp e passa para o AwakenState.
    private void BeginWakeUp()
    {
        if (deathHandled)
        {
            return;
        }

        wakeUp = true;
        if (currentState == null)
        {
            ChangeState(new SleepState(this));
        }
    }

    internal float HorizontalDistanceToPlayer()
    {
        if (player == null)
        {
            return float.PositiveInfinity;
        }

        Vector3 offset = player.position - transform.position;
        offset.y = 0f;
        return offset.magnitude;
    }

    // Raio do corpo em metros (o raio do agente é local e cresce com a escala).
    internal float BodyRadius()
    {
        if (agent == null)
        {
            return 1f;
        }

        Vector3 scale = transform.lossyScale;
        return agent.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
    }

    internal void StopAgent()
    {
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
    }

    internal void ResumeAgent()
    {
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = false;
        }
    }

    internal void ScheduleNextCharge()
    {
        NextCharge = Time.time + chargeCooldown;
    }

    private void OnHealthChanged(int current, int maximum)
    {
        if (deathHandled || Phase != 1 || current <= 0 || maximum <= 0 ||
            current > maximum * 0.5f)
        {
            return;
        }

        Phase = 2;
        ChangeState(new RoarState(this));
    }

    private void OnDeath()
    {
        if (deathHandled)
        {
            return;
        }

        deathHandled = true;
        CanBeStunned = false;
        ChangeState(new DeathState(this));
    }

    // Toca a animação: o gatilho do Animator só é usado se o controller tiver
    // esse parâmetro (evita avisos); a animação procedural roda sempre.
    public void PlayAnim(string trigger)
    {
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Trigger && parameter.name == trigger)
                {
                    animator.SetTrigger(trigger);
                    break;
                }
            }
        }

        if (proceduralAnimation != null)
        {
            proceduralAnimation.Play(trigger);
        }
    }

    internal bool TrySummonGuards()
    {
        // Uma tentativa só: se faltar configuração, o Chase não fica preso
        // voltando ao Summon a cada 1,5 s.
        Summoned = true;
        if (guardPrefab == null)
        {
            Debug.LogError("BossController precisa de um prefab de sentinela para invocar.", this);
            return false;
        }

        if (summonPoints == null || summonPoints.Length < 2)
        {
            Debug.LogError("BossController precisa de pelo menos dois summonPoints para a patrulha.", this);
            return false;
        }

        if (guardPrefab.GetComponent<NavMeshAgent>() == null ||
            (guardPrefab.GetComponent<GuardAI>() == null &&
             guardPrefab.GetComponent<WaypointPatrol>() == null))
        {
            Debug.LogError(
                "O prefab de sentinela precisa de NavMeshAgent e GuardAI ou WaypointPatrol no objeto raiz.",
                guardPrefab);
            return false;
        }

        GameObject routeObject = new GameObject($"{name}_SummonRoute");
        Transform route = routeObject.transform;
        foreach (Transform summonPoint in summonPoints)
        {
            if (summonPoint == null)
            {
                Debug.LogError("BossController contém um summonPoint vazio.", this);
                Destroy(routeObject);
                return false;
            }

            GameObject waypoint = new GameObject(summonPoint.name);
            waypoint.transform.SetParent(route, true);
            waypoint.transform.position = summonPoint.position;
        }

        for (int i = 0; i < summonPoints.Length; i++)
        {
            GameObject spawnRoot = new GameObject($"{name}_Summon_{i + 1}");
            spawnRoot.SetActive(false);
            GameObject guard = Instantiate(guardPrefab, spawnRoot.transform);
            guard.transform.SetPositionAndRotation(summonPoints[i].position, summonPoints[i].rotation);

            NavMeshAgent summonedAgent = guard.GetComponent<NavMeshAgent>();
            GuardAI guardAI = guard.GetComponent<GuardAI>();
            if (guardAI != null)
            {
                guardAI.agent = summonedAgent;
                guardAI.player = player;
                guardAI.patrolRoute = route;
            }

            WaypointPatrol waypointPatrol = guard.GetComponent<WaypointPatrol>();
            if (waypointPatrol != null)
            {
                waypointPatrol.agent = summonedAgent;
                waypointPatrol.route = route;
            }

            spawnRoot.SetActive(true);
            guard.transform.SetParent(null, true);
            Destroy(spawnRoot);
        }

        Summoned = true;
        return true;
    }

    internal void ScheduleNextSpikes()
    {
        NextSpikes = Time.time + spikeCooldown;
    }
}
