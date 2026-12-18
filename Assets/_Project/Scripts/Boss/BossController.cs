using System.Collections.Generic;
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

    [Header("Vida")]
    [Tooltip("Vida máxima do Imperador Rubro (substitui o valor do Health ao iniciar).")]
    public int bossMaxHealth = 850;

    [Header("Combate")]
    public float shieldRange = 4f;
    [Tooltip("Distância mínima (da borda do corpo) para a investida.")]
    public float chargeMinDistance = 7f;
    public float chargeSpeed = 14f;
    [Tooltip("Tempo entre investidas.")]
    public float chargeInterval = 3.5f;
    [Tooltip("Intervalo dos espinhos na Fase 2.")]
    public float spikeIntervalPhaseTwo = 4.5f;
    [Tooltip("Intervalo dos espinhos na Fase 1 (mais raros que na Fase 2).")]
    public float spikeIntervalPhaseOne = 7f;
    public int spikesPhaseOne = 4;
    public int spikesPhaseTwo = 7;
    [Tooltip("Raio (m) em volta do Bip onde os espinhos caem.")]
    public float spikeSpread = 7f;
    [Tooltip("Chance de usar os espinhos em vez do escudo quando o Bip está perto.")]
    [Range(0f, 1f)] public float closeSpecialChance = 0.55f;
    [Tooltip("Vida (fração) em que começa a Fase 2.")]
    [Range(0.1f, 0.9f)] public float phaseTwoAt = 0.6f;
    [Tooltip("Na Fase 2, tempo até poder invocar de novo, depois que as Sentinelas anteriores caírem.")]
    public float resummonInterval = 15f;
    public int shieldDamage = 20;
    public int chargeDamage = 30;

    [Header("Escudo (defesa)")]
    [Tooltip("O escudo bloqueia golpes corpo a corpo e Pulsos de Luz vindos da frente.")]
    public bool shieldBlocks = true;
    [Tooltip("Metade do ângulo da frente protegida pelo escudo (graus).")]
    [Range(10f, 180f)] public float shieldAngle = 75f;

    [Header("Invocações")]
    [Tooltip("De cada duas Sentinelas invocadas, quantas soltam bateria (+10 de vida) ao morrer.")]
    [Range(0, 2)] public int batteriesPerPair = 2;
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
    public float NextSummon { get; private set; }

    // Guarda alta: perseguindo, no golpe de escudo ou na investida. Recuperar,
    // Atordoado, Espinhos e Invocação são as aberturas para acertar o chefe.
    public bool ShieldUp => shieldBlocks && !deathHandled &&
                            (currentState is ChaseState || currentState is ShieldBashState || currentState is ChargeState);
    public int SpikeCount => Phase >= 2 ? spikesPhaseTwo : spikesPhaseOne;
    public bool SpikesReady => Time.time >= NextSpikes && player != null && IsInsideArena(player.position);

    // Fase 2: invoca na primeira vez e de novo quando as Sentinelas anteriores
    // tiverem caído e o intervalo tiver passado.
    public bool CanSummon => Phase >= 2 && (!Summoned || (Time.time >= NextSummon && !TemInvocadosVivos()));

    private BossProceduralAnimation proceduralAnimation;
    private readonly List<GameObject> invocados = new List<GameObject>();
    // Sentinelas invocadas ainda sem par: a cada duas, uma sorteada solta bateria.
    private readonly List<GameObject> semPar = new List<GameObject>();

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

        // 1a/1b: sem alvo o chefe dormiria ou ficaria parado para sempre.
        if (!EnsurePlayer())
        {
            Debug.LogWarning($"{name}: não encontrei o Bip; o chefe vai tentar de novo durante o jogo.", this);
        }

        if (health == null)
        {
            Debug.LogError("BossController precisa de um componente Health.", this);
            enabled = false;
            return;
        }

        if (bossMaxHealth > 0 && health.maxHealth != bossMaxHealth)
        {
            health.maxHealth = bossMaxHealth;
            health.Heal(bossMaxHealth); // começa com a vida cheia nova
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

    // Procura o Bip se a referência estiver vazia (raiz com PlayerMovement ou tag Player).
    internal bool EnsurePlayer()
    {
        if (player != null)
        {
            return true;
        }

        player = BipLocator.FindRoot();
        if (player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null)
            {
                Transform raiz = BipLocator.FindRoot(playerObject.transform);
                player = raiz != null ? raiz : playerObject.transform;
            }
        }

        return player != null;
    }

    private void AtualizarEntradaNaArena()
    {
        EnsurePlayer();
        PlayerInArena = hasArena && player != null &&
                        IsInsideArena(player.position) &&
                        player.position.y >= arenaBounds.min.y - 2f &&
                        player.position.y <= arenaBounds.max.y + 10f;

        if (PlayerInArena && !wakeUp && !deathHandled)
        {
            Debug.Log($"{name}: Bip entrou na Forja Carmesim, começa a luta final.", this);
            wakeUp = true;

            // Cinemática de abertura (BossIntroCinematic): segura o sono enquanto
            // a câmera se aproxima e marca o rugido de abertura (sem invocar).
            if (introCinematic && !introFeita && IntroCinematicRequested != null)
            {
                introFeita = true;
                HoldSleep = true;
                IntroRoarPending = true;
                IntroCinematicRequested.Invoke();
            }
        }
    }

    [Header("Cinemática de abertura")]
    [Tooltip("Ao entrar na Forja: câmera vai até o chefe adormecido, ele desperta e ruge (sem invocar Sentinelas).")]
    public bool introCinematic = true;
    // Enquanto verdadeiro, o chefe continua dormindo mesmo com wakeUp.
    public bool HoldSleep { get; set; }
    // O próximo fim de Awaken vai para o rugido de abertura (sem invocação).
    public bool IntroRoarPending { get; set; }
    public event System.Action IntroCinematicRequested;
    public string StateName => currentState != null ? currentState.GetType().Name : "";
    private bool introFeita;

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
            // 2b: volta para um ponto que esteja no NavMesh, senão o agente sai dele.
            if (NavMesh.SamplePosition(inside, out NavMeshHit hit, BodyRadius() + 2f, agent.areaMask))
            {
                inside = hit.position;
            }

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

    // 2b: só exige o agente ligado; se estiver fora do NavMesh naquele
    // instante, o "solto" não se perde.
    internal void ResumeAgent()
    {
        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
        }
    }

    // 1c: golpes de escudo seguidos; depois de alguns o chefe se cansa.
    internal int BashStreak { get; set; }

    internal void ScheduleNextCharge()
    {
        NextCharge = Time.time + chargeInterval / SpeedMultiplier;
    }

    [Header("Modo final (fúria)")]
    [Tooltip("Com esta vida ou menos, o chefe entra no modo final.")]
    public int furyHealth = 250;
    [Tooltip("No modo final: movimento, ataques, animações e recargas ficam esta vez mais rápidos.")]
    public float furySpeedMultiplier = 2f;

    public bool Fury { get; private set; }
    // 1 normal; furySpeedMultiplier no modo final. Usado pelos estados, pela
    // investida, pelas recargas, pelo NavMeshAgent e pelas animações.
    public float SpeedMultiplier => Fury ? Mathf.Max(1f, furySpeedMultiplier) : 1f;

    private bool agenteBaseLido;
    private float agenteVelocidade, agenteAceleracao, agenteGiro;

    private void EntrarNoModoFinal()
    {
        Fury = true;
        Phase = 3;
        float m = SpeedMultiplier;

        // Recargas já em andamento também passam a correr mais rápido.
        NextCharge = Encurtar(NextCharge, m);
        NextSpikes = Encurtar(NextSpikes, m);
        NextSummon = Encurtar(NextSummon, m);
        AplicarVelocidade();
        Debug.Log($"{name}: MODO FINAL com {health.Current} de vida — velocidade e ataques {m}x.", this);
    }

    private static float Encurtar(float quando, float m)
    {
        if (float.IsInfinity(quando) || quando <= Time.time)
        {
            return quando;
        }

        return Time.time + (quando - Time.time) / m;
    }

    // Movimento do NavMeshAgent e velocidade das animações.
    private void AplicarVelocidade()
    {
        float m = SpeedMultiplier;
        if (agent != null)
        {
            if (!agenteBaseLido)
            {
                agenteBaseLido = true;
                agenteVelocidade = agent.speed;
                agenteAceleracao = agent.acceleration;
                agenteGiro = agent.angularSpeed;
            }

            agent.speed = agenteVelocidade * m;
            agent.acceleration = agenteAceleracao * m;
            agent.angularSpeed = agenteGiro * m;
        }

        if (animator != null)
        {
            animator.speed = m;
        }

        if (proceduralAnimation != null)
        {
            proceduralAnimation.speed = m;
        }
    }

    private void OnHealthChanged(int current, int maximum)
    {
        if (!Fury && !deathHandled && wakeUp && current > 0 && health.Current > 0 && current <= furyHealth)
        {
            EntrarNoModoFinal();
        }

        // 4b: confere a vida real também, sem depender da ordem dos eventos do Health.
        // 4a: dormindo, o chefe é invulnerável; se mesmo assim mudar de vida, não ruge.
        if (deathHandled || !wakeUp || Phase != 1 || current <= 0 || health.Current <= 0 ||
            maximum <= 0 || current > maximum * phaseTwoAt)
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
        DerrubarInvocados();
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
        NextSummon = float.PositiveInfinity; // só libera outra invocação se esta der certo
        invocados.RemoveAll(g => g == null);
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
            invocados.Add(guard);
            SortearBateria(guard);
            Destroy(spawnRoot);
        }

        NextSummon = Time.time + resummonInterval / SpeedMultiplier;
        Summoned = true;
        return true;
    }

    // Com o chefe derrotado, as Sentinelas que ele chamou caem junto
    // (pela própria vida, para tocar a morte delas). A rota fica: as Sentinelas guardam os pontos dela.
    private void DerrubarInvocados()
    {
        foreach (GameObject guard in invocados)
        {
            if (guard == null)
            {
                continue;
            }

            Health vida = guard.GetComponentInChildren<Health>();
            if (vida != null && vida.Current > 0)
            {
                vida.invulnerable = false;
                vida.damageMultiplier = 1f;
                vida.TakeDamage(vida.Current);
            }
            else if (vida == null)
            {
                Destroy(guard);
            }
        }

        invocados.Clear();
    }

    // A cada duas Sentinelas invocadas, "batteriesPerPair" delas (sorteadas) soltam
    // uma bateria ao morrer (BatteryPickup, recupera 10 de vida do Bip).
    private void SortearBateria(GameObject guard)
    {
        semPar.Add(guard);
        if (semPar.Count < 2)
        {
            return;
        }

        // Sorteia quais do par soltam bateria (batteriesPerPair de 2).
        int quantas = Mathf.Clamp(batteriesPerPair, 0, semPar.Count);
        for (int i = 0; i < quantas; i++)
        {
            int indice = Random.Range(0, semPar.Count);
            BatteryDropper.Marcar(semPar[indice]);
            semPar.RemoveAt(indice);
        }

        semPar.Clear();
    }

    internal void ScheduleNextSpikes()
    {
        NextSpikes = Time.time + (Phase >= 2 ? spikeIntervalPhaseTwo : spikeIntervalPhaseOne) / SpeedMultiplier;
    }

    // Primeiros espinhos alguns segundos depois de acordar (não logo de cara).
    internal void ScheduleFirstSpikes(float delay)
    {
        NextSpikes = Time.time + delay;
    }

    private bool TemInvocadosVivos()
    {
        foreach (GameObject guard in invocados)
        {
            if (guard == null || !guard.activeInHierarchy)
            {
                continue;
            }

            Health vida = guard.GetComponentInChildren<Health>();
            if (vida == null || vida.Current > 0)
            {
                return true;
            }
        }

        return false;
    }
}
