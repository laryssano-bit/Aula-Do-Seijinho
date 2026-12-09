using UnityEngine;

// Salva o progresso a cada poucos segundos (com o Bip vivo e no chão) e ao fechar o jogo.
public class BipAutoSave : MonoBehaviour
{
    public float interval = 10f;

    private Health health;
    private CharacterController controle;
    private float proximo;

    private void Start()
    {
        health = BipLocator.FindHealth(transform);
        controle = GetComponent<CharacterController>();
        proximo = Time.time + interval;
    }

    private void Update()
    {
        if (Time.time < proximo)
        {
            return;
        }

        proximo = Time.time + interval;
        SalvarSePuder();
    }

    private void OnApplicationQuit()
    {
        SalvarSePuder();
    }

    private void SalvarSePuder()
    {
        bool vivo = health == null || health.Current > 0;
        bool noChao = controle == null || controle.isGrounded;
        if (vivo && noChao)
        {
            GameSave.Save(transform);
        }
    }
}
