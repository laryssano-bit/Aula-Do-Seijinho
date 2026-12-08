using UnityEngine;
using UnityEngine.Events;

public class Health : MonoBehaviour
{
    [Header("Vida")]
    public int maxHealth = 100;
    public bool invulnerable;
    public float damageMultiplier = 1f;

    private int current;
    private bool initialized;

    public int Current
    {
        get { return initialized ? current : Mathf.Max(0, maxHealth); }
        private set
        {
            current = value;
            initialized = true;
        }
    }

    public UnityEvent<int, int> OnChanged = new UnityEvent<int, int>();
    public UnityEvent OnDeath = new UnityEvent();

    private void Awake()
    {
        maxHealth = Mathf.Max(0, maxHealth);
        Current = maxHealth;
    }

    public void TakeDamage(int amount)
    {
        if (invulnerable || Current <= 0 || amount <= 0)
        {
            return;
        }

        amount = Mathf.RoundToInt(amount * damageMultiplier);
        if (amount <= 0)
        {
            return;
        }

        Current = Mathf.Max(0, Current - amount);
        OnChanged.Invoke(Current, maxHealth);

        if (Current == 0)
        {
            OnDeath.Invoke();
        }
    }

    public void Heal(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        maxHealth = Mathf.Max(0, maxHealth);
        long healedHealth = (long)Current + amount;
        int nextHealth = healedHealth >= maxHealth ? maxHealth : (int)healedHealth;
        if (nextHealth == Current)
        {
            return;
        }

        Current = nextHealth;
        OnChanged.Invoke(Current, maxHealth);
    }
}
