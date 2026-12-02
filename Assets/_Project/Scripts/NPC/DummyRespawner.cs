using System.Collections;
using UnityEngine;

public class DummyRespawner : MonoBehaviour
{
    [Header("Dummy")]
    public GameObject dummy;
    public float respawnDelay = 1.5f;

    private Health dummyHealth;
    private bool isRespawning;

    private void Awake()
    {
        if (dummy == null)
        {
            Debug.LogError("DummyRespawner precisa de uma referência ao Dummy.", this);
            enabled = false;
            return;
        }

        dummyHealth = dummy.GetComponent<Health>();
        if (dummyHealth == null)
        {
            Debug.LogError("O Dummy configurado precisa de Health.", dummy);
            enabled = false;
        }
    }

    private void Update()
    {
        if (!isRespawning && dummy != null && !dummy.activeSelf && dummyHealth.Current <= 0)
        {
            StartCoroutine(RespawnarDummy());
        }
    }

    private IEnumerator RespawnarDummy()
    {
        isRespawning = true;
        yield return new WaitForSeconds(Mathf.Max(0f, respawnDelay));

        if (dummy != null && dummyHealth != null)
        {
            dummy.SetActive(true);
            dummyHealth.Heal(dummyHealth.maxHealth);
        }

        isRespawning = false;
    }
}
