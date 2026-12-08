using System.Collections;
using UnityEngine;

// Quando a vida do Bip chega a 0, deixa o modelo em ragdoll (BipRagdoll),
// leva a raiz do Bip de volta ao início e restaura a vida. Na cena, o Health fica em Bip/Bip_Player e o
// CharacterController na raiz Bip; por isso raiz e Health são buscados pelo
// BipLocator, e não exigidos no mesmo objeto.
public class PlayerRespawn : MonoBehaviour
{
    [Header("Referências (preenchidas sozinhas se vazias)")]
    public Health health;
    public CharacterController characterController;
    public PlayerMovement playerMovement;

    private static PlayerRespawn ativo;
    private Transform bipRoot;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private BipRagdoll deathAnimation;
    private bool morrendo;

    // Garante um respawn mesmo que o componente esteja faltando ou no objeto errado.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void GarantirRespawnNoBip()
    {
        if (ativo != null)
        {
            return;
        }

        Transform root = BipLocator.FindRoot();
        if (root != null && BipLocator.FindHealth(root) != null)
        {
            root.gameObject.AddComponent<PlayerRespawn>();
        }
    }

    private void Awake()
    {
        bipRoot = BipLocator.FindRoot(transform);
        if (bipRoot == null)
        {
            bipRoot = transform;
        }

        Health vidaDoBip = BipLocator.FindHealth(bipRoot);
        if (vidaDoBip != null)
        {
            health = vidaDoBip;
        }

        characterController = bipRoot.GetComponent<CharacterController>();
        playerMovement = bipRoot.GetComponent<PlayerMovement>();
        startPosition = bipRoot.position;
        startRotation = bipRoot.rotation;

        deathAnimation = bipRoot.GetComponent<BipRagdoll>();
        if (deathAnimation == null)
        {
            deathAnimation = bipRoot.gameObject.AddComponent<BipRagdoll>();
        }
    }

    private void OnEnable()
    {
        // Um só respawn por Bip: evita curar/teleportar duas vezes.
        if (ativo != null && ativo != this)
        {
            enabled = false;
            return;
        }

        if (health == null)
        {
            Debug.LogError("PlayerRespawn não encontrou o Health do Bip.", this);
            enabled = false;
            return;
        }

        ativo = this;
        health.OnDeath.AddListener(VoltarAoInicio);
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.OnDeath.RemoveListener(VoltarAoInicio);
        }

        if (ativo == this)
        {
            ativo = null;
        }
    }

    // Ao morrer: vira ragdoll, fica caído e só então volta ao início.
    private void VoltarAoInicio()
    {
        if (morrendo)
        {
            return;
        }

        StartCoroutine(MorrerERenascer());
    }

    private IEnumerator MorrerERenascer()
    {
        morrendo = true;
        if (deathAnimation != null)
        {
            yield return deathAnimation.Play();
        }

        // Desfaz o ragdoll antes de teleportar, para a física não puxar os ossos.
        if (deathAnimation != null)
        {
            deathAnimation.Restaurar();
        }

        Renascer();
        morrendo = false;
    }

    private void Renascer()
    {
        bool controllerAtivo = characterController != null && characterController.enabled;
        if (controllerAtivo)
        {
            characterController.enabled = false;
        }

        bipRoot.SetPositionAndRotation(startPosition, startRotation);

        if (controllerAtivo)
        {
            characterController.enabled = true;
        }

        if (playerMovement != null)
        {
            playerMovement.ResetAfterRespawn();
        }

        health.Heal(health.maxHealth);
        Debug.Log($"Bip voltou ao início com vida {health.Current}.", this);
    }
}
