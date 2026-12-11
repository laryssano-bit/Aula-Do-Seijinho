using UnityEngine;

public abstract class BossState : IState
{
    protected readonly BossController boss;
    protected float time;

    private float chaseAt = float.PositiveInfinity;

    protected BossState(BossController boss)
    {
        this.boss = boss;
    }

    public virtual void Enter()
    {
        time = 0f;
        chaseAt = float.PositiveInfinity;
    }

    public void Tick()
    {
        time += Time.deltaTime * boss.SpeedMultiplier; // modo final: tudo mais rápido
        OnTick();

        if (time >= chaseAt && boss.IsCurrentState(this))
        {
            Go(new ChaseState(boss));
        }
    }

    public virtual void Exit()
    {
    }

    protected abstract void OnTick();

    protected void Go(IState nextState)
    {
        boss.ChangeState(nextState);
    }

    protected void ChaseAfter(float seconds)
    {
        chaseAt = time + Mathf.Max(0f, seconds);
    }
}
