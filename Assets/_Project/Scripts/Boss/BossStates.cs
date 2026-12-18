using UnityEngine;
using UnityEngine.AI;

// Árvore de estados do Imperador Rubro:
// Sleep -> Awaken -> Chase -> { ShieldBash | Summon | SpikeRain | Charge -> Recover }
// Stun (pelo pulso de luz, só durante Recover), Roar (Fase 2) e Death interrompem qualquer estado.

public sealed class SleepState : BossState
{
    private bool previousInvulnerable;

    public SleepState(BossController boss) : base(boss)
    {
    }

    // 4a: dormindo não leva dano, então não ruge nem morre antes da luta.
    public override void Enter()
    {
        base.Enter();
        boss.StopAgent();
        if (boss.health != null)
        {
            previousInvulnerable = boss.health.invulnerable;
            boss.health.invulnerable = true;
        }
    }

    // 2a: devolve vida e movimento antes do Awaken (que guarda o valor de novo).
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
        // HoldSleep: a cinemática de abertura ainda está mostrando o chefe dormindo.
        if (boss.wakeUp && !boss.HoldSleep)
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
        // Com a cinemática, depois de despertar vem o rugido de abertura (2 s).
        introRugido = boss.IntroRoarPending;
        boss.IntroRoarPending = false;
        boss.ScheduleFirstSpikes(boss.awakenTime + (introRugido ? 2f : 0f) + 2f);
        if (!introRugido)
        {
            ChaseAfter(boss.awakenTime);
        }
    }

    public override void Exit()
    {
        if (boss.health != null)
        {
            boss.health.invulnerable = previousInvulnerable;
        }

        boss.ResumeAgent(); // 2a
    }

    protected override void OnTick()
    {
        if (introRugido && time >= boss.awakenTime)
        {
            Go(new RoarState(boss, invocarDepois: false));
        }
    }

    private bool introRugido;
}

public sealed class ChaseState : BossState
{
    public ChaseState(BossController boss) : base(boss)
    {
    }

    protected override void OnTick()
    {
        // 1b: sem alvo, procura o Bip de novo em vez de ficar parado para sempre.
        if (!boss.EnsurePlayer())
        {
            return;
        }

        // Distâncias medidas da borda do corpo do chefe, não do centro.
        float distance = boss.DistanceFromBody();

        // Fase 2: chamar Sentinelas (de novo) vem antes de tudo. Se ficasse depois
        // do escudo, com o Bip no corpo a corpo a reinvocação nunca acontecia.
        if (boss.CanSummon)
        {
            Go(new SummonState(boss));
            return;
        }

        // De perto: escudo na maioria das vezes, às vezes a chuva de espinhos
        // (antes o escudo ganhava sempre e os outros ataques quase não saíam).
        if (distance <= boss.shieldRange)
        {
            if (boss.SpikesReady && Random.value < boss.closeSpecialChance)
            {
                Go(new SpikeRainState(boss));
            }
            else
            {
                Go(new ShieldBashState(boss));
            }

            return;
        }

        // Espinhos nas duas fases (a cada 7 s na Fase 1, 4,5 s na Fase 2).
        // Como a investida: não lança espinhos no Bip que fugiu da Forja.
        if (boss.SpikesReady)
        {
            Go(new SpikeRainState(boss));
            return;
        }

        // Não investe contra o Bip fora da Forja: só ficaria batendo na borda.
        if (distance >= boss.chargeMinDistance && Time.time >= boss.NextCharge &&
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
    // 3a: 1 s de aviso (a animação recua o escudo) antes do impacto.
    private const float HitTime = 1f;
    private const float HitRange = 4.5f;
    private const float Duration = 1.8f;
    // 1c: depois de tantos golpes seguidos, o chefe se cansa (janela de atordoar).
    private const int BashesBeforeRest = 3;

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

        if (time < Duration)
        {
            return;
        }

        boss.BashStreak++;
        if (boss.BashStreak >= BashesBeforeRest)
        {
            boss.BashStreak = 0;
            Go(new RecoverState(boss));
        }
        else if (boss.SpikesReady)
        {
            // Depois de um golpe de escudo, se os espinhos estiverem prontos, emenda
            // a chuva (nas duas fases), para o corpo a corpo não ser só escudo.
            Go(new SpikeRainState(boss));
        }
        else
        {
            Go(new ChaseState(boss));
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
        boss.BashStreak = 0;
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
                Vector3 next = boss.ClampToArena(current + direction * (boss.chargeSpeed * boss.SpeedMultiplier * Time.deltaTime));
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

    // invocarDepois = false: rugido da cinemática de abertura, volta à
    // perseguição sem chamar Sentinelas.
    public RoarState(BossController boss, bool invocarDepois = true) : base(boss)
    {
        this.invocarDepois = invocarDepois;
    }

    private readonly bool invocarDepois;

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
    }

    public override void Exit()
    {
        // 4b: não mexe na invulnerabilidade de um chefe já morto.
        if (boss.health != null && boss.health.Current > 0)
        {
            boss.health.invulnerable = previousInvulnerable;
        }

        boss.ResumeAgent();
    }

    // O rugido abre a Fase 2 chamando as Sentinelas na hora. Pelo Chase, o
    // Summon só vinha com o Bip longe do escudo, o que quase nunca acontece.
    protected override void OnTick()
    {
        if (time < Duration)
        {
            return;
        }

        if (!invocarDepois || boss.Summoned)
        {
            Go(new ChaseState(boss));
        }
        else
        {
            Go(new SummonState(boss));
        }
    }

    private const float Duration = 2f;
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

        for (int i = 0; i < boss.SpikeCount; i++)
        {
            Vector2 offset = Random.insideUnitCircle * boss.spikeSpread;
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
        ChaseAfter(1.5f);
    }

    public override void Exit()
    {
        boss.ResumeAgent();
    }

    // 3b: as Sentinelas só aparecem depois de 1 s de braços erguidos.
    protected override void OnTick()
    {
        if (time >= SummonDelay && !invocou)
        {
            invocou = true;
            boss.TrySummonGuards();
        }
    }

    private const float SummonDelay = 1f;
    private bool invocou;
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
