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

    private Transform[] waypoints;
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

    private void Awake()
    {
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

        if (player == null)
        {
            Debug.LogError("GuardAI não encontrou o Bip. Configure a referência Player ou a tag Player.", this);
            enabled = false;
            return;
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

        if (!agent.isOnNavMesh &&
            NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2f, agent.areaMask))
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
            SetDestination(waypoints[currentWaypointIndex].position);
        }
    }

    private void Update()
    {
        if (!agent.enabled || !agent.isOnNavMesh)
        {
            return;
        }

        bool seesPlayer = CanSeePlayer();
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
                AtualizarAtaque();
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
            SetDestination(waypoints[currentWaypointIndex].position);
        }
        else if (!destinationRequested || CaminhoPrecisaDeNovaTentativa())
        {
            SetDestination(waypointPosition);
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
        agent.isStopped = false;
        agent.speed = chaseSpeed;
        VirarNaDirecaoDoMovimento();

        if (seesPlayer && Vector3.Distance(transform.position, player.position) <= attackRange)
        {
            ChangeState(GuardState.Attack);
            return;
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

    private void AtualizarAtaque()
    {
        float distance = Vector3.Distance(transform.position, player.position);
        if (distance > attackExitRange)
        {
            ChangeState(GuardState.Chase);
            return;
        }

        agent.isStopped = true;
        VirarPara(player.position);

        if (distance <= attackRange && Time.time >= nextAttackTime)
        {
            AplicarDanoAoBip();
            nextAttackTime = Time.time + attackInterval;
        }
    }

    private void AplicarDanoAoBip()
    {
        if (player == null)
        {
            return;
        }

        Health playerHealth = player.GetComponentInParent<Health>();
        if (playerHealth == null)
        {
            playerHealth = player.GetComponentInChildren<Health>(true);
        }

        if (playerHealth == null)
        {
            Debug.LogError("O Bip precisa de Health para receber dano do GuardAI.", player);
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
            SetDestination(waypoints[currentWaypointIndex].position);
        }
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
            return false;
        }

        float halfAngle = viewAngle * 0.5f;
        if (Vector3.Angle(transform.forward, direction) > halfAngle)
        {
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

        if (!NavMesh.SamplePosition(destination, out NavMeshHit hit, 2f, agent.areaMask))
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

            if (!reportedPathFailure)
            {
                string pathStatus = agent.hasPath ? agent.pathStatus.ToString() : "sem caminho";
                Debug.LogWarning(
                    $"{name} não alcança {destination} ({pathStatus}); tentando novamente.",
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

        return agent.hasPath &&
               agent.remainingDistance <= Mathf.Max(agent.stoppingDistance, waypointTolerance);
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
        if (animator == null)
        {
            return;
        }

        Vector3 velocity = agent.velocity;
        velocity.y = 0f;
        animator.SetFloat("Speed", velocity.magnitude);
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
