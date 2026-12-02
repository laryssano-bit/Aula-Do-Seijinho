using UnityEngine;

[RequireComponent(typeof(Health))]
[RequireComponent(typeof(CharacterController))]
public class PlayerRespawn : MonoBehaviour
{
    [Header("Referências")]
    public Health health;
    public CharacterController characterController;
    public PlayerMovement playerMovement;

    private Vector3 startPosition;
    private Quaternion startRotation;

    private void Awake()
    {
        if (health == null)
        {
            health = GetComponent<Health>();
        }

        if (characterController == null)
        {
            characterController = GetComponent<CharacterController>();
        }

        if (playerMovement == null)
        {
            playerMovement = GetComponent<PlayerMovement>();
        }

        startPosition = transform.position;
        startRotation = transform.rotation;
    }

    private void OnEnable()
    {
        if (health == null)
        {
            health = GetComponent<Health>();
        }

        if (health == null)
        {
            Debug.LogError("PlayerRespawn precisa de Health no mesmo objeto.", this);
            enabled = false;
            return;
        }

        health.OnDeath.AddListener(VoltarAoInicio);
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.OnDeath.RemoveListener(VoltarAoInicio);
        }
    }

    private void VoltarAoInicio()
    {
        if (characterController != null && characterController.enabled)
        {
            characterController.enabled = false;
            transform.SetPositionAndRotation(startPosition, startRotation);
            characterController.enabled = true;
        }
        else
        {
            transform.SetPositionAndRotation(startPosition, startRotation);
        }

        if (playerMovement != null)
        {
            playerMovement.ResetAfterRespawn();
        }

        health.Heal(health.maxHealth);
    }
}
