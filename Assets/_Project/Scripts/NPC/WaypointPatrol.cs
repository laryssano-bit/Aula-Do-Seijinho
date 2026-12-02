using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class WaypointPatrol : MonoBehaviour
{
    [Header("Patrulha")]
    public NavMeshAgent agent;
    public Transform route;
    public float waypointTolerance = 0.2f;
    public float waitAtWaypoint = 0.5f;

    private Transform[] waypoints;
    private int waypointIndex;
    private bool waitingAtWaypoint;
    private bool destinationRequested;
    private float waitUntil;
    private bool reportedMissingNavMesh;
    private bool reportedUnreachableWaypoint;

    private void Awake()
    {
        if (agent == null)
        {
            agent = GetComponent<NavMeshAgent>();
        }

        if (agent == null)
        {
            Debug.LogError("WaypointPatrol precisa de um NavMeshAgent no mesmo objeto.", this);
            enabled = false;
            return;
        }

        if (route == null)
        {
            Debug.LogError("WaypointPatrol precisa de uma rota configurada.", this);
            enabled = false;
            return;
        }

        int waypointCount = route.childCount;
        if (waypointCount < 2)
        {
            Debug.LogError("A rota de patrulha precisa ter pelo menos dois waypoints.", route);
            enabled = false;
            return;
        }

        waypoints = new Transform[waypointCount];
        for (int i = 0; i < waypointCount; i++)
        {
            waypoints[i] = route.GetChild(i);
        }
    }

    private void Update()
    {
        if (!agent.enabled)
        {
            return;
        }

        if (!agent.isOnNavMesh)
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2f, agent.areaMask))
            {
                agent.Warp(hit.position);
            }
            else
            {
                if (!reportedMissingNavMesh)
                {
                    Debug.LogError(
                        $"A sentinela {name} não está sobre um NavMesh. Gere o NavMesh e posicione a sentinela no piso assado.",
                        this);
                    reportedMissingNavMesh = true;
                }

                return;
            }
        }

        if (agent.pathPending)
        {
            return;
        }

        if (waitingAtWaypoint)
        {
            if (Time.time < waitUntil)
            {
                return;
            }

            waypointIndex = (waypointIndex + 1) % waypoints.Length;
            waitingAtWaypoint = false;
            destinationRequested = false;
        }

        float arrivalDistance = Mathf.Max(agent.stoppingDistance, waypointTolerance);
        if (!destinationRequested)
        {
            if (!TryGetWaypointPosition(out Vector3 destination))
            {
                return;
            }

            if (Vector3.Distance(agent.nextPosition, destination) <= arrivalDistance)
            {
                waitingAtWaypoint = true;
                waitUntil = Time.time + Mathf.Max(0f, waitAtWaypoint);
                return;
            }

            if (!agent.SetDestination(destination))
            {
                Debug.LogError($"A sentinela {name} não conseguiu solicitar o próximo waypoint.", this);
                return;
            }

            destinationRequested = true;
            return;
        }

        if (agent.pathPending)
        {
            return;
        }

        if (!agent.hasPath || agent.pathStatus != NavMeshPathStatus.PathComplete)
        {
            if (!reportedUnreachableWaypoint)
            {
                Debug.LogError(
                    $"A sentinela {name} não tem caminho completo até {waypoints[waypointIndex].name} (status: {agent.pathStatus}). Gere o NavMesh novamente e confirme que todos os waypoints estão sobre ele e acessíveis.",
                    waypoints[waypointIndex]);
                reportedUnreachableWaypoint = true;
            }

            destinationRequested = false;
            return;
        }

        reportedUnreachableWaypoint = false;
        if (agent.remainingDistance <= arrivalDistance)
        {
            waitingAtWaypoint = true;
            waitUntil = Time.time + Mathf.Max(0f, waitAtWaypoint);
        }
    }

    private bool TryGetWaypointPosition(out Vector3 position)
    {
        position = waypoints[waypointIndex].position;
        if (NavMesh.SamplePosition(position, out NavMeshHit hit, 2f, agent.areaMask))
        {
            position = hit.position;
            return true;
        }

        if (!reportedUnreachableWaypoint)
        {
            Debug.LogError(
                $"O waypoint {waypoints[waypointIndex].name} não está sobre o NavMesh. Gere o NavMesh e recrie as rotas.",
                waypoints[waypointIndex]);
            reportedUnreachableWaypoint = true;
        }

        return false;
    }
}
