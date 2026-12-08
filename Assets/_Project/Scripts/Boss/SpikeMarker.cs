using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SpikeMarker : MonoBehaviour
{
    [Header("Marcador")]
    public Transform player;
    public GameObject spikeVisual;
    public float warningTime = 1f;
    public float damageRadius = 1.2f;
    public int damage = 15;

    private Renderer[] spikeRenderers;
    private bool[] rendererWasEnabled;

    private void Awake()
    {
        if (spikeVisual == null)
        {
            Transform visual = transform.Find("Spikes");
            if (visual == null)
            {
                visual = transform.Find("SpikeVisual");
            }
            if (visual != null)
            {
                spikeVisual = visual.gameObject;
            }
        }

        if (spikeVisual != null)
        {
            spikeVisual.SetActive(false);
        }
        else
        {
            spikeRenderers = GetComponentsInChildren<Renderer>(true);
            rendererWasEnabled = new bool[spikeRenderers.Length];
            for (int i = 0; i < spikeRenderers.Length; i++)
            {
                rendererWasEnabled[i] = spikeRenderers[i].enabled;
                spikeRenderers[i].enabled = false;
            }
        }
    }

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(Mathf.Max(0f, warningTime));

        if (spikeVisual != null)
        {
            spikeVisual.SetActive(true);
        }
        else
        {
            for (int i = 0; i < spikeRenderers.Length; i++)
            {
                spikeRenderers[i].enabled = rendererWasEnabled[i];
            }
        }

        ApplyDamage();
        Destroy(gameObject, 0.6f);
    }

    private void ApplyDamage()
    {
        Collider[] hits = Physics.OverlapSphere(
            transform.position,
            Mathf.Max(0f, damageRadius),
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide);
        HashSet<Health> damagedPlayers = new HashSet<Health>();

        foreach (Collider hit in hits)
        {
            if (!IsPlayer(hit.transform))
            {
                continue;
            }

            // A vida do Bip fica no filho Bip_Player, não na raiz que tem o colisor.
            Health targetHealth = hit.GetComponentInParent<Health>();
            if (targetHealth == null)
            {
                targetHealth = BipLocator.FindHealth(BipLocator.FindRoot(hit.transform));
            }
            if (targetHealth != null && damagedPlayers.Add(targetHealth))
            {
                targetHealth.TakeDamage(damage);
            }
        }
    }

    private bool IsPlayer(Transform target)
    {
        if (player != null && (target == player || target.IsChildOf(player)))
        {
            return true;
        }

        int playerLayer = LayerMask.NameToLayer("Player");
        for (Transform current = target; current != null; current = current.parent)
        {
            if (current.CompareTag("Player") ||
                (playerLayer >= 0 && current.gameObject.layer == playerLayer))
            {
                return true;
            }
        }

        return false;
    }
}
