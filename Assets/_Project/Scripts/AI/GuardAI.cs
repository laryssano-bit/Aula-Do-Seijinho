using UnityEngine;
using UnityEngine.AI;

public enum GuardState
{
    Patrol,
    Suspicious,
    Chase,
    Attack,
    Return
}

[RequireComponent(typeof(NavMeshAgent))]
public class GuardAI : MonoBehaviour
{
    [Header("Referências")]
    public NavMeshAgent agent;
    public Animator animator;
    public Transform player;
    public Transform patrolRoute;
    public Transform eyes;

    [Header("Movimento")]
    public float patrolSpeed = 2f;
    public float chaseSpeed = 4.5f;
    public float rotationSpeed = 240f;
    public float waypointTolerance = 0.3f;

    [Header("Visão")]
    public float viewDistance = 12f;
    [Range(0f, 360f)]
    public float viewAngle = 60f;
    public float eyeHeight = 1.5f;
    public LayerMask obstacleMask = ~0;

    [Header("Combate")]
    public float attackRange = 2f;
    public float attackExitRange = 2.5f;
    public int attackDamage = 10;
    public float attackInterval = 1.5f;
    public Vector3 attackHitboxOffset = new Vector3(0f, 0.9f, 1f);
    public Vector3 attackHitboxSize = new Vector3(1.5f, 1.8f, 1.8f);
    public LayerMask attackHitboxMask = ~0;

    [Header("Tempos dos estados")]
    public float suspiciousConfirmTime = 1f;
    public float suspiciousLostTime = 2f;
    public float chaseLostTime = 4f;

    // Consultados e usados pelo SentinelPulse (tiro de luz vermelha).
    public GuardState State => currentState;
    public bool SeesPlayer { get; private set; }
    // Parada e virada para o Bip enquanto carrega o tiro.
    public bool Aiming { get; set; }

    private Transform[] waypoints;
    private NavMeshPath patrolPath;
    private int currentWaypointIndex;
    private GuardState currentState = GuardState.Patrol;
    private Vector3 lastSeenPosition;
    private Vector3 requestedDestination;
    private float lastSeenTime = float.NegativeInfinity;
    private float suspiciousStartedAt;
    private float nextAttackTime;
    private float nextPathRetryTime;
    private bool destinationRequested;
    private bool reportedPathFailure;
    private bool reportedUnreachablePatrolRoute;
    private string motivoSemVisao = string.Empty;
    private float proximoLogDeCombate;
    private Health playerHealth;
    private SentinelAttackAnimation attackAnimation;
    private float pendingHitTime = -1f;
    private RuntimeAnimatorController animatorSpeedChecked;
    private bool animatorHasSpeed;

    [Header("Diagnóstico")]
    [Tooltip("Escreve no Console por que o golpe não sai. Desligue quando o combate estiver ok.")]
    public bool debugCombate = true;

    private void Awake()
    {
        patrolPath = new NavMeshPath();

        if (agent == null)
        {
            agent = GetComponent<NavMeshAgent>();
        }

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null)
            {
                player = playerObject.transform;
            }
        }

        player = ResolverRaizDoBip(player);
        if (player == null)
        {
            Debug.LogError("GuardAI não encontrou o Bip. Configure a referência Player ou a tag Player.", this);
            enabled = false;
            return;
        }

        playerHealth = EncontrarHealthDoBip(player);
        if (debugCombate)
        {
            Debug.Log(
                $"[GuardAI] {name} mira em '{CaminhoNaHierarquia(player)}' " +
                $"(Health em '{(playerHealth != null ? CaminhoNaHierarquia(playerHealth.transform) : "AUSENTE")}'" +
                $"{(playerHealth != null && playerHealth.invulnerable ? ", INVULNERÁVEL" : string.Empty)}, " +
                $"máscara do golpe: {attackHitboxMask.value}).",
                this);
        }

        if (patrolRoute == null || patrolRoute.childCount == 0)
        {
            Debug.LogError("GuardAI precisa de uma rota com pelo menos um waypoint.", this);
            enabled = false;
            return;
        }

        waypoints = new Transform[patrolRoute.childCount];
        for (int i = 0; i < waypoints.Length; i++)
        {
            waypoints[i] = patrolRoute.GetChild(i);
        }

        attackAnimation = GetComponent<SentinelAttackAnimation>();
        if (attackAnimation == null)
        {
            attackAnimation = gameObject.AddComponent<SentinelAttackAnimation>();
        }

        WaypointPatrol oldPatrol = GetComponent<WaypointPatrol>();
        if (oldPatrol != null)
        {
            oldPatrol.enabled = false;
        }

        int playerLayer = LayerMask.NameToLayer("Player");
        if (playerLayer >= 0)
        {
            obstacleMask.value &= ~(1 << playerLayer);
        }

        int guardLayer = gameObject.layer;
        obstacleMask.value &= ~(1 << guardLayer);
        agent.updateRotation = false;
    }

    private void OnValidate()
    {
        viewDistance = Mathf.Max(0f, viewDistance);
        attackRange = Mathf.Max(0f, attackRange);
        attackExitRange = Mathf.Max(attackRange, attackExitRange);
        attackInterval = Mathf.Max(0.01f, attackInterval);
        waypointTolerance = Mathf.Max(0.01f, waypointTolerance);
        eyeHeight = Mathf.Max(0f, eyeHeight);
        suspiciousConfirmTime = Mathf.Max(0f, suspiciousConfirmTime);
        suspiciousLostTime = Mathf.Max(0f, suspiciousLostTime);
        chaseLostTime = Mathf.Max(0f, chaseLostTime);

        int playerLayer = LayerMask.NameToLayer("Player");
        if (playerLayer >= 0)
        {
            obstacleMask.value &= ~(1 << playerLayer);
        }
    }

    private void Start()
    {
        if (!agent.enabled)
        {
            Debug.LogError("O NavMeshAgent do GuardAI está desativado.", this);
            enabled = false;
            return;
        }

        NavMeshQueryFilter navMeshFilter = CriarFiltroNavMesh();
        if (!agent.isOnNavMesh &&
            NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2f, navMeshFilter))
        {
            agent.Warp(hit.position);
        }

        if (!agent.isOnNavMesh)
        {
            Debug.LogError("O GuardAI precisa começar sobre um NavMesh assado.", this);
            enabled = false;
            return;
        }

        if (CanSeePlayer())
        {
            lastSeenPosition = player.position;
            lastSeenTime = Time.time;
            ChangeState(GuardState.Suspicious);
        }
        else
        {
            Debug.Log($"{name}: inicial -> Patrol", this);
            SetReachablePatrolWaypoint();
        }
    }

    private void Update()
    {
        if (!agent.enabled || !agent.isOnNavMesh)
        {
            return;
        }

        bool seesPlayer = CanSeePlayer();
        SeesPlayer = seesPlayer;
        if (seesPlayer)
        {
            lastSeenPosition = player.position;
            lastSeenTime = Time.time;
        }

        switch (currentState)
        {
            case GuardState.Patrol:
                AtualizarPatrulha(seesPlayer);
                break;
            case GuardState.Suspicious:
                AtualizarSuspeita(seesPlayer);
                break;
            case GuardState.Chase:
                AtualizarPerseguicao(seesPlayer);
                break;
            case GuardState.Attack:
                AtualizarAtaque(seesPlayer);
                break;
            case GuardState.Return:
                AtualizarRetorno(seesPlayer);
                break;
        }

        AtualizarAnimacao();
    }

    private void AtualizarPatrulha(bool seesPlayer)
    {
        if (seesPlayer)
        {
            suspiciousStartedAt = Time.time;
            ChangeState(GuardState.Suspicious);
            return;
        }

        agent.isStopped = false;
        agent.speed = patrolSpeed;
        VirarNaDirecaoDoMovimento();
        Vector3 waypointPosition = waypoints[currentWaypointIndex].position;
        if (ChegouAoDestino(waypointPosition))
        {
            currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Length;
            SetReachablePatrolWaypoint();
        }
        else if (!destinationRequested || CaminhoPrecisaDeNovaTentativa())
        {
            SetReachablePatrolWaypoint();
        }
    }

    private void AtualizarSuspeita(bool seesPlayer)
    {
        agent.isStopped = true;
        VirarPara(lastSeenPosition);

        if (seesPlayer)
        {
            if (Time.time - suspiciousStartedAt >= suspiciousConfirmTime)
            {
                ChangeState(GuardState.Chase);
            }

            return;
        }

        if (Time.time - lastSeenTime >= suspiciousLostTime)
        {
            ChangeState(GuardState.Return);
        }
    }

    private void AtualizarPerseguicao(bool seesPlayer)
    {
        agent.isStopped = Aiming;
        agent.speed = chaseSpeed;
        if (Aiming)
        {
            VirarPara(player.position);
        }
        else
        {
            VirarNaDirecaoDoMovimento();
        }

        float chaseDistance = Vector3.Distance(transform.position, player.position);
        if (seesPlayer && chaseDistance <= attackRange)
        {
            ChangeState(GuardState.Attack);
            return;
        }

        if (!seesPlayer && chaseDistance <= attackRange)
        {
            LogCombate($"está a {chaseDistance:F2} m do Bip, mas não o vê: {motivoSemVisao}");
        }

        if (!seesPlayer && Time.time - lastSeenTime >= chaseLostTime)
        {
            ChangeState(GuardState.Return);
            return;
        }

        if (seesPlayer &&
            (!destinationRequested || Vector3.Distance(lastSeenPosition, requestedDestination) >= 0.5f))
        {
            SetDestination(lastSeenPosition);
        }
        else if (!seesPlayer &&
                 (!destinationRequested ||
                  CaminhoPrecisaDeNovaTentativa() ||
                  ChegouAoDestino(lastSeenPosition)))
        {
            SetDestination(lastSeenPosition);
        }
        else if (seesPlayer && destinationRequested && CaminhoPrecisaDeNovaTentativa())
        {
            SetDestination(lastSeenPosition);
        }
    }

    private void AtualizarAtaque(bool seesPlayer)
    {
        // O dano sai no impacto da animação; a caixa de ataque decide se acertou,
        // então o Bip pode desviar durante a preparação.
        if (pendingHitTime >= 0f && Time.time >= pendingHitTime)
        {
            pendingHitTime = -1f;
            AplicarDanoAoBip();
        }

        float distance = Vector3.Distance(transform.position, player.position);
        if (distance > attackExitRange && pendingHitTime < 0f)
        {
            ChangeState(GuardState.Chase);
            return;
        }

        agent.isStopped = true;
        VirarPara(player.position);

        // Só golpeia depois de virar para o Bip, para não gastar o golpe de costas.
        if (distance <= attackRange && Time.time >= nextAttackTime && EstaVoltadaParaOBip(45f))
        {
            nextAttackTime = Time.time + attackInterval;
            if (attackAnimation != null)
            {
                attackAnimation.Play();
                pendingHitTime = Time.time + attackAnimation.ImpactDelay;
            }
            else
            {
                AplicarDanoAoBip();
            }
        }
        else if (distance > attackRange)
        {
            LogCombate($"em Attack, mas o Bip está a {distance:F2} m (alcance {attackRange:F2} m).");
        }
    }

    private void AplicarDanoAoBip()
    {
        if (player == null)
        {
            return;
        }

        if (playerHealth == null)
        {
            playerHealth = EncontrarHealthDoBip(player);
        }

        if (playerHealth == null)
        {
            Debug.LogError("O Bip precisa de Health para receber dano do GuardAI.", player);
            return;
        }

        // O golpe acerta se a caixa de ataque (gizmo vermelho) tocar qualquer
        // colisor do Bip: o CharacterController da raiz ou a Hitbox trigger.
        Vector3 hitboxSize = new Vector3(
            Mathf.Max(0.1f, attackHitboxSize.x),
            Mathf.Max(0.1f, attackHitboxSize.y),
            Mathf.Max(0.1f, attackHitboxSize.z));
        Collider[] hits = Physics.OverlapBox(
            transform.TransformPoint(attackHitboxOffset),
            hitboxSize * 0.5f,
            transform.rotation,
            attackHitboxMask,
            QueryTriggerInteraction.Collide);

        bool hitPlayer = false;
        foreach (Collider hit in hits)
        {
            if (PertenceAoBip(hit.transform))
            {
                hitPlayer = true;
                break;
            }
        }

        if (!hitPlayer)
        {
            if (debugCombate)
            {
                var nomes = new System.Text.StringBuilder();
                foreach (Collider hit in hits)
                {
                    nomes.Append(hit.name).Append(" (layer ")
                        .Append(LayerMask.LayerToName(hit.gameObject.layer)).Append("), ");
                }

                Debug.Log(
                    $"[GuardAI] {name} golpeou e errou. A caixa de ataque tocou: " +
                    $"{(nomes.Length > 0 ? nomes.ToString() : "nada")} " +
                    $"Bip a {Vector3.Distance(transform.position, player.position):F2} m.",
                    this);
            }

            return;
        }

        int healthBefore = playerHealth.Current;
        playerHealth.TakeDamage(attackDamage);
        if (playerHealth.Current < healthBefore)
        {
            Debug.Log(
                $"{name} atingiu {player.name}: vida {healthBefore} -> {playerHealth.Current}.",
                this);
        }
        else if (debugCombate)
        {
            Debug.Log(
                $"[GuardAI] {name} acertou o Bip, mas a vida não caiu " +
                $"(vida {healthBefore}, invulnerável={playerHealth.invulnerable}, " +
                $"multiplicador={playerHealth.damageMultiplier}).",
                this);
        }
    }

    private static Transform ResolverRaizDoBip(Transform candidate)
    {
        return BipLocator.FindRoot(candidate);
    }

    private static Health EncontrarHealthDoBip(Transform bipRoot)
    {
        return BipLocator.FindHealth(bipRoot);
    }

    private bool PertenceAoBip(Transform target)
    {
        return target == player || target.IsChildOf(player);
    }

    private void LogCombate(string mensagem)
    {
        if (!debugCombate || Time.time < proximoLogDeCombate)
        {
            return;
        }

        proximoLogDeCombate = Time.time + 1f;
        Debug.Log($"[GuardAI] {name} {mensagem}", this);
    }

    private static string CaminhoNaHierarquia(Transform target)
    {
        string path = target.name;
        for (Transform current = target.parent; current != null; current = current.parent)
        {
            path = current.name + "/" + path;
        }

        return path;
    }

    private void AtualizarRetorno(bool seesPlayer)
    {
        if (seesPlayer)
        {
            ChangeState(GuardState.Chase);
            return;
        }

        agent.isStopped = false;
        agent.speed = patrolSpeed;
        VirarNaDirecaoDoMovimento();

        if (ChegouAoDestino(waypoints[currentWaypointIndex].position))
        {
            ChangeState(GuardState.Patrol);
            return;
        }

        if (!destinationRequested || CaminhoPrecisaDeNovaTentativa())
        {
            SetReachablePatrolWaypoint();
        }
    }

    private void SetReachablePatrolWaypoint()
    {
        if (Time.time < nextPathRetryTime)
        {
            return;
        }

        int firstUnreachableIndex = -1;
        NavMeshQueryFilter navMeshFilter = CriarFiltroNavMesh();
        for (int offset = 0; offset < waypoints.Length; offset++)
        {
            int candidateIndex = (currentWaypointIndex + offset) % waypoints.Length;
            Vector3 candidate = waypoints[candidateIndex].position;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, navMeshFilter))
            {
                if (firstUnreachableIndex < 0)
                {
                    firstUnreachableIndex = candidateIndex;
                }

                continue;
            }

            if (Vector3.Distance(agent.nextPosition, hit.position) <=
                Mathf.Max(agent.stoppingDistance, waypointTolerance))
            {
                currentWaypointIndex = candidateIndex;
                destinationRequested = false;
                requestedDestination = hit.position;
                return;
            }

            if (!NavMesh.CalculatePath(agent.nextPosition, hit.position, navMeshFilter, patrolPath) ||
                patrolPath.status != NavMeshPathStatus.PathComplete)
            {
                if (firstUnreachableIndex < 0)
                {
                    firstUnreachableIndex = candidateIndex;
                }

                continue;
            }

            if (firstUnreachableIndex >= 0 && !reportedUnreachablePatrolRoute)
            {
                Transform unreachableWaypoint = waypoints[firstUnreachableIndex];
                Debug.LogWarning(
                    $"{name} vai ignorar o waypoint {unreachableWaypoint.name}: não há caminho completo no NavMesh atual.",
                    unreachableWaypoint);
                reportedUnreachablePatrolRoute = true;
            }

            currentWaypointIndex = candidateIndex;
            SetDestination(hit.position);
            return;
        }

        if (!reportedUnreachablePatrolRoute)
        {
            Debug.LogWarning(
                $"Nenhum waypoint da rota de patrulha de {name} está alcançável pelo NavMesh atual.",
                this);
            reportedUnreachablePatrolRoute = true;
        }

        destinationRequested = false;
        nextPathRetryTime = Time.time + 0.5f;
    }

    private void ChangeState(GuardState next)
    {
        if (currentState == next)
        {
            return;
        }

        GuardState previous = currentState;
        currentState = next;
        destinationRequested = false;

        switch (next)
        {
            case GuardState.Patrol:
                agent.isStopped = false;
                agent.speed = patrolSpeed;
                break;
            case GuardState.Suspicious:
                suspiciousStartedAt = Time.time;
                agent.isStopped = true;
                break;
            case GuardState.Chase:
                agent.isStopped = false;
                agent.speed = chaseSpeed;
                break;
            case GuardState.Attack:
                agent.isStopped = true;
                nextAttackTime = Time.time;
                pendingHitTime = -1f;
                break;
            case GuardState.Return:
                agent.isStopped = false;
                agent.speed = patrolSpeed;
                break;
        }

        Debug.Log($"{name}: {previous} -> {next}", this);
    }

    private bool CanSeePlayer()
    {
        if (player == null)
        {
            return false;
        }

        Vector3 eyePosition = ObterPosicaoDosOlhos();
        Vector3 targetPosition = player.position;
        Collider playerCollider = player.GetComponentInChildren<Collider>();
        if (playerCollider != null)
        {
            targetPosition = playerCollider.bounds.center;
        }

        Vector3 direction = targetPosition - eyePosition;
        float distance = direction.magnitude;
        if (distance > viewDistance || distance <= Mathf.Epsilon)
        {
            motivoSemVisao = $"fora da distância de visão ({distance:F2} m)";
            return false;
        }

        // Cone de visão no plano horizontal: com o ângulo em 3D, um Bip baixo
        // saía do cone quando a sentinela chegava perto e ela nunca atacava.
        // Dentro do alcance do golpe o cone não vale: ela percebe o Bip ao lado
        // (ao perseguir ela olha para onde anda, não para o Bip).
        float halfAngle = viewAngle * 0.5f;
        Vector3 flatDirection = new Vector3(direction.x, 0f, direction.z);
        Vector3 flatForward = new Vector3(transform.forward.x, 0f, transform.forward.z);
        Vector3 flatToPlayer = player.position - transform.position;
        flatToPlayer.y = 0f;
        bool dentroDoAlcance = flatToPlayer.magnitude <= attackRange;
        if (!dentroDoAlcance &&
            flatDirection.sqrMagnitude > 0.0001f &&
            Vector3.Angle(flatForward, flatDirection) > halfAngle)
        {
            motivoSemVisao = $"fora do cone ({Vector3.Angle(flatForward, flatDirection):F0}° > {halfAngle:F0}°)";
            return false;
        }

        return !ExisteObstaculoEntre(eyePosition, direction, distance);
    }

    private bool ExisteObstaculoEntre(Vector3 origin, Vector3 direction, float distance)
    {
        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            direction / distance,
            distance,
            ObstacleMaskWithoutPlayer(),
            QueryTriggerInteraction.Ignore);

        foreach (RaycastHit hit in hits)
        {
            Transform hitTransform = hit.transform;
            if (hitTransform == transform || hitTransform.IsChildOf(transform))
            {
                continue;
            }

            if (hitTransform == player ||
                hitTransform.IsChildOf(player) ||
                player.IsChildOf(hitTransform))
            {
                continue;
            }

            motivoSemVisao = $"obstáculo '{hit.collider.name}' entre os olhos e o Bip";
            return true;
        }

        return false;
    }

    private int ObstacleMaskWithoutPlayer()
    {
        int mask = obstacleMask.value;
        int playerLayer = LayerMask.NameToLayer("Player");
        if (playerLayer >= 0)
        {
            mask &= ~(1 << playerLayer);
        }

        return mask;
    }

    private void SetDestination(Vector3 destination)
    {
        if (!agent.isOnNavMesh)
        {
            Debug.LogError($"O NavMeshAgent de {name} saiu do NavMesh.", this);
            return;
        }

        NavMeshQueryFilter navMeshFilter = CriarFiltroNavMesh();
        if (!NavMesh.SamplePosition(destination, out NavMeshHit hit, 2f, navMeshFilter))
        {
            if (!reportedPathFailure)
            {
                Debug.LogWarning($"Não encontrei NavMesh próximo ao destino de {name}.", this);
                reportedPathFailure = true;
            }

            destinationRequested = false;
            nextPathRetryTime = Time.time + 0.5f;
            return;
        }

        if (destinationRequested &&
            Vector3.Distance(requestedDestination, hit.position) < 0.05f)
        {
            if (agent.pathPending)
            {
                return;
            }

            if (agent.hasPath && agent.pathStatus == NavMeshPathStatus.PathComplete)
            {
                reportedPathFailure = false;
                return;
            }

            // Já está no destino: o agente limpa o caminho ao chegar, não é falha.
            if (ParadaNoDestino())
            {
                reportedPathFailure = false;
                return;
            }

            if (!reportedPathFailure)
            {
                string pathStatus = agent.hasPath ? agent.pathStatus.ToString() : "sem caminho";
                Debug.LogWarning(
                    $"{name} não alcança {hit.position} ({pathStatus}); tentando novamente.",
                    this);
                reportedPathFailure = true;
            }

            destinationRequested = false;
            nextPathRetryTime = Time.time + 0.5f;
        }

        if (Time.time < nextPathRetryTime)
        {
            return;
        }

        if (agent.SetDestination(hit.position))
        {
            requestedDestination = hit.position;
            destinationRequested = true;
            nextPathRetryTime = Time.time + 0.5f;
        }
        else
        {
            Debug.LogError($"O NavMeshAgent de {name} não aceitou o destino.", this);
            destinationRequested = false;
            nextPathRetryTime = Time.time + 0.5f;
        }
    }

    private bool CaminhoPrecisaDeNovaTentativa()
    {
        return !agent.pathPending &&
               (!agent.hasPath || agent.pathStatus != NavMeshPathStatus.PathComplete);
    }

    private NavMeshQueryFilter CriarFiltroNavMesh()
    {
        return new NavMeshQueryFilter
        {
            agentTypeID = agent.agentTypeID,
            areaMask = agent.areaMask
        };
    }

    private bool ChegouAoDestino(Vector3 destination)
    {
        if (agent.pathPending)
        {
            return false;
        }

        if (!destinationRequested)
        {
            return Vector3.Distance(agent.nextPosition, destination) <= waypointTolerance;
        }

        return ParadaNoDestino() ||
               (agent.hasPath &&
                agent.remainingDistance <= Mathf.Max(agent.stoppingDistance, waypointTolerance));
    }

    // Sem caminho, mas em cima do destino pedido.
    private bool ParadaNoDestino()
    {
        return destinationRequested && !agent.pathPending && !agent.hasPath &&
               Vector3.Distance(agent.nextPosition, requestedDestination) <=
               Mathf.Max(agent.stoppingDistance, waypointTolerance);
    }

    private void VirarPara(Vector3 targetPosition)
    {
        Vector3 direction = targetPosition - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            targetRotation,
            rotationSpeed * Time.deltaTime);
    }

    private bool EstaVoltadaParaOBip(float maxAngle)
    {
        Vector3 direction = player.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f)
        {
            return true;
        }

        Vector3 forward = transform.forward;
        forward.y = 0f;
        return Vector3.Angle(forward, direction) <= maxAngle;
    }

    private void VirarNaDirecaoDoMovimento()
    {
        Vector3 direction = agent.desiredVelocity;
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            targetRotation,
            rotationSpeed * Time.deltaTime);
    }

    private void AtualizarAnimacao()
    {
        // Sem controller (o FBX da sentinela não tem um), SetFloat gera um aviso
        // por quadro no Console e esconde as mensagens de combate.
        if (animator == null || animator.runtimeAnimatorController == null || !AnimatorTemSpeed())
        {
            return;
        }

        Vector3 velocity = agent.velocity;
        velocity.y = 0f;
        animator.SetFloat("Speed", velocity.magnitude);
    }

    private bool AnimatorTemSpeed()
    {
        if (animatorSpeedChecked != animator.runtimeAnimatorController)
        {
            animatorSpeedChecked = animator.runtimeAnimatorController;
            animatorHasSpeed = false;
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.name == "Speed" && parameter.type == AnimatorControllerParameterType.Float)
                {
                    animatorHasSpeed = true;
                    break;
                }
            }
        }

        return animatorHasSpeed;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 eyePosition = ObterPosicaoDosOlhos();
        float halfAngle = viewAngle * 0.5f;
        Vector3 forward = transform.forward;
        Vector3 leftBoundary = Quaternion.AngleAxis(-halfAngle, Vector3.up) * forward;
        Vector3 rightBoundary = Quaternion.AngleAxis(halfAngle, Vector3.up) * forward;

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(eyePosition, eyePosition + leftBoundary * viewDistance);
        Gizmos.DrawLine(eyePosition, eyePosition + rightBoundary * viewDistance);

        const int segments = 24;
        Vector3 previousPoint = eyePosition + leftBoundary * viewDistance;
        for (int i = 1; i <= segments; i++)
        {
            float angle = -halfAngle + viewAngle * i / segments;
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;
            Vector3 point = eyePosition + direction * viewDistance;
            Gizmos.DrawLine(previousPoint, point);
            previousPoint = point;
        }

        Vector3 hitboxSize = new Vector3(
            Mathf.Max(0.1f, attackHitboxSize.x),
            Mathf.Max(0.1f, attackHitboxSize.y),
            Mathf.Max(0.1f, attackHitboxSize.z));
        Matrix4x4 previousMatrix = Gizmos.matrix;
        Gizmos.matrix = Matrix4x4.TRS(
            transform.TransformPoint(attackHitboxOffset),
            transform.rotation,
            Vector3.one);
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(Vector3.zero, hitboxSize);
        Gizmos.matrix = previousMatrix;
    }

    private Vector3 ObterPosicaoDosOlhos()
    {
        return eyes != null
            ? eyes.position
            : transform.position + Vector3.up * eyeHeight;
    }
}
