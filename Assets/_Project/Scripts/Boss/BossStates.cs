using UnityEngine;
using UnityEngine.AI;

// Árvore de estados do Imperador Rubro:
// Sleep -> Awaken -> Chase -> { ShieldBash | Summon | SpikeRain | Charge -> Recover }
// Stun (pelo pulso de luz, só durante Recover), Roar (Fase 2) e Death interrompem qualquer estado.

public sealed class SleepState : BossState
{
    public SleepState(BossController boss) : base(boss)
    {
    }

    public override void Enter()
    {
        base.Enter();
        boss.StopAgent();
    }

    protected override void OnTick()
    {
        if (boss.wakeUp)
        {
            Go(new AwakenState(boss));
        }
    }
}

public sealed class AwakenState : BossState
{
    private bool previousInvulnerable;

    public AwakenState(BossController boss) : base(boss)
    {
    }

    public override void Enter()
    {
        base.Enter();
        boss.StopAgent();
        if (boss.health != null)
        {
            previousInvulnerable = boss.health.invulnerable;
            boss.health.invulnerable = true;
        }

        boss.PlayAnim("Awaken");
        ChaseAfter(boss.awakenTime);
    }

    public override void Exit()
    {
        if (boss.health != null)
        {
            boss.health.invulnerable = previousInvulnerable;
        }
    }

    protected override void OnTick()
    {
    }
}

public sealed class ChaseState : BossState
{
    public ChaseState(BossController boss) : base(boss)
    {
    }

    protected override void OnTick()
    {
        if (boss.player == null)
        {
            return;
        }

        // Distâncias medidas da borda do corpo do chefe, não do centro.
        float distance = boss.DistanceFromBody();
        if (distance <= boss.shieldRange)
        {
            Go(new ShieldBashState(boss));
            return;
        }

        if (boss.Phase >= 2 && !boss.Summoned)
        {
            Go(new SummonState(boss));
            return;
        }

        if (boss.Phase >= 2 && Time.time >= boss.NextSpikes)
        {
            Go(new SpikeRainState(boss));
            return;
        }

        // Não investe contra o Bip fora da Forja: só ficaria batendo na borda.
        if (distance >= boss.chargeRange && Time.time >= boss.NextCharge &&
            boss.IsInsideArena(boss.player.position))
        {
            Go(new ChargeState(boss, boss.Phase >= 2 ? 2 : 1));
            return;
        }

        boss.FacePlayer();
        if (boss.agent == null || !boss.agent.enabled || !boss.agent.isOnNavMesh)
        {
            return;
        }

        // Persegue até a borda da Forja; se o Bip sair, espera na borda.
        Vector3 target = boss.ClampToArena(boss.player.position);
        boss.agent.isStopped = false;
        if (!boss.agent.pathPending &&
            (!boss.agent.hasPath ||
             boss.agent.pathStatus != NavMeshPathStatus.PathComplete ||
             Vector3.Distance(boss.agent.destination, target) > 0.5f))
        {
            boss.agent.SetDestination(target);
        }
    }
}

public sealed class ShieldBashState : BossState
{
    private const float HitTime = 0.6f;
    private const float HitRange = 4.5f;
    private const float Duration = 1.4f;

    private bool hitDone;

    public ShieldBashState(BossController boss) : base(boss)
    {
    }

    public override void Enter()
    {
        base.Enter();
        hitDone = false;
        boss.StopAgent();
        boss.FacePlayer();
        boss.PlayAnim("Strike");
        ChaseAfter(Duration);
    }

    protected override void OnTick()
    {
        if (time < HitTime)
        {
            boss.FacePlayer();
            return;
        }

        if (!hitDone)
        {
            hitDone = true;
            boss.HitPlayer(boss.shieldDamage, HitRange, "golpe de escudo");
        }
    }

    public override void Exit()
    {
        boss.ResumeAgent();
    }
}

public sealed class ChargeState : BossState
{
    private const float AimTime = 1f;
    private const float EndTime = 1.8f;
    // Folga entre o Bip e a borda do corpo que conta como "encostar".
    private const float ContactGap = 1f;

    private readonly int remaining;
    private Vector3 direction;
    private bool hitDone;

    public ChargeState(BossController boss, int charges) : base(boss)
    {
        remaining = Mathf.Max(1, charges);
    }

    public override void Enter()
    {
        base.Enter();
        hitDone = false;
        boss.StopAgent();
        boss.ScheduleNextCharge();
        boss.FacePlayer();
        direction = boss.transform.forward;
        boss.PlayAnim("Charge");
    }

    protected override void OnTick()
    {
        // Aviso: mira no Bip parado.
        if (time < AimTime)
        {
            boss.FacePlayer();
            direction = boss.transform.forward;
            return;
        }

        if (time < EndTime)
        {
            if (boss.agent != null && boss.agent.enabled && boss.agent.isOnNavMesh)
            {
                // Para na borda da Forja em vez de sair dela.
                Vector3 current = boss.transform.position;
                Vector3 next = boss.ClampToArena(current + direction * (boss.chargeSpeed * Time.deltaTime));
                boss.agent.Move(next - current);
            }

            if (!hitDone && boss.player != null && boss.DistanceFromBody() <= ContactGap)
            {
                hitDone = true;
                boss.HitPlayer(boss.chargeDamage, float.MaxValue, "investida");
            }

            return;
        }

        if (!hitDone && boss.debugCombat)
        {
            Debug.Log($"{boss.name}: investida errou, Bip ficou a {boss.DistanceFromBody():F2} m da borda do corpo.", boss);
        }

        if (remaining > 1)
        {
            Go(new ChargeState(boss, remaining - 1));
        }
        else
        {
            Go(new RecoverState(boss));
        }
    }

    public override void Exit()
    {
        boss.ResumeAgent();
    }
}

public sealed class RecoverState : BossState
{
    public RecoverState(BossController boss) : base(boss)
    {
    }

    public override void Enter()
    {
        base.Enter();
        boss.StopAgent();
        boss.CanBeStunned = true;
        boss.PlayAnim("Recover");
        ChaseAfter(1.5f);
    }

    public override void Exit()
    {
        boss.CanBeStunned = false;
        boss.ResumeAgent();
    }

    protected override void OnTick()
    {
    }
}

public sealed class StunState : BossState
{
    public StunState(BossController boss) : base(boss)
    {
    }

    public override void Enter()
    {
        base.Enter();
        boss.StopAgent();
        boss.PlayAnim("Stunned");
        if (boss.health != null)
        {
            boss.health.damageMultiplier = 2f;
        }

        ChaseAfter(3f);
    }

    public override void Exit()
    {
        if (boss.health != null)
        {
            boss.health.damageMultiplier = 1f;
        }

        boss.ResumeAgent();
    }

    protected override void OnTick()
    {
    }
}

public sealed class RoarState : BossState
{
    private bool previousInvulnerable;

    public RoarState(BossController boss) : base(boss)
    {
    }

    public override void Enter()
    {
        base.Enter();
        boss.StopAgent();

        if (boss.health != null)
        {
            previousInvulnerable = boss.health.invulnerable;
            boss.health.invulnerable = true;
        }

        boss.PlayAnim("Roar");

        ChaseAfter(2f);
    }

    public override void Exit()
    {
        if (boss.health != null)
        {
            boss.health.invulnerable = previousInvulnerable;
        }

        boss.ResumeAgent();
    }

    protected override void OnTick()
    {
    }
}

public sealed class SpikeRainState : BossState
{
    public SpikeRainState(BossController boss) : base(boss)
    {
    }

    public override void Enter()
    {
        base.Enter();
        boss.StopAgent();
        boss.PlayAnim("Slam");

        boss.ScheduleNextSpikes();
        SpawnSpikeMarkers();
        ChaseAfter(1.2f);
    }

    public override void Exit()
    {
        boss.ResumeAgent();
    }

    protected override void OnTick()
    {
    }

    private void SpawnSpikeMarkers()
    {
        if (boss.spikePrefab == null)
        {
            Debug.LogError("BossController precisa de um prefab de marcador de espinhos.", boss);
            return;
        }

        if (boss.player == null)
        {
            Debug.LogError("BossController não encontrou o jogador para mirar a chuva de espinhos.", boss);
            return;
        }

        for (int i = 0; i < 5; i++)
        {
            Vector2 offset = Random.insideUnitCircle * 4f;
            Vector3 position = boss.player.position + new Vector3(offset.x, 0f, offset.y);
            if (boss.agent != null)
            {
                NavMeshQueryFilter filter = new NavMeshQueryFilter
                {
                    agentTypeID = boss.agent.agentTypeID,
                    areaMask = boss.agent.areaMask
                };
                if (NavMesh.SamplePosition(position, out NavMeshHit navHit, 4f, filter))
                {
                    position = navHit.position;
                }
            }

            GameObject markerObject = Object.Instantiate(
                boss.spikePrefab,
                position,
                Quaternion.identity);
            SpikeMarker marker = markerObject.GetComponent<SpikeMarker>();
            if (marker == null)
            {
                marker = markerObject.AddComponent<SpikeMarker>();
            }

            marker.player = boss.player;
            markerObject.SetActive(true);
        }
    }
}

public sealed class SummonState : BossState
{
    public SummonState(BossController boss) : base(boss)
    {
    }

    public override void Enter()
    {
        base.Enter();
        boss.StopAgent();
        boss.PlayAnim("Summon");

        if (!boss.Summoned)
        {
            boss.TrySummonGuards();
        }

        ChaseAfter(1.5f);
    }

    public override void Exit()
    {
        boss.ResumeAgent();
    }

    protected override void OnTick()
    {
    }
}

public sealed class DeathState : BossState
{
    public DeathState(BossController boss) : base(boss)
    {
    }

    public override void Enter()
    {
        base.Enter();
        boss.StopAgent();

        boss.CanBeStunned = false;
        boss.PlayAnim("Death");

        QuestFlags.BossDefeated = true;
        if (boss.corePrefab == null)
        {
            Debug.LogError("BossController precisa de um prefab de núcleo para a morte.", boss);
            return;
        }

        Object.Instantiate(
            boss.corePrefab,
            boss.transform.position + Vector3.up,
            boss.transform.rotation);
    }

    protected override void OnTick()
    {
    }
}
