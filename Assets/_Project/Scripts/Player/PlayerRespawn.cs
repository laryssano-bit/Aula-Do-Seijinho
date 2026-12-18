using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Quando a vida do Bip chega a 0, toca a animação de morte (BipDeathAnimation),
// mostra o Game Over (CONTINUE ou SAIR). Na luta com o Imperador Rubro, a 1ª
// morte faz o CONTINUE voltar ao checkpoint da entrada da Forja Carmesim (o
// chefe mantém vida e fase). Fora disso, ou na 2ª morte, CONTINUE reinicia todo o percurso:
// a cena é recarregada do zero (Sentinelas, chefe, portão, cristal e Pulso no
// estado inicial) e o Bip volta ao spawn com vida cheia. Na cena, o Health fica em Bip/Bip_Player e o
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
    private BipDeathAnimation deathAnimation;
    private GameOverScreen gameOver;
    private bool morrendo;

    // Checkpoint da luta final: marcado na entrada da Forja Carmesim quando a
    // batalha com o Imperador Rubro começa. A 1ª morte depois disso faz o Bip
    // renascer ali, com o chefe mantendo vida e fase; a 2ª reinicia tudo.
    [Header("Checkpoint da Forja Carmesim")]
    [Tooltip("Quantos metros para dentro da arena o Bip renasce (na entrada da Forja, já do lado trancado).")]
    public float checkpointRecuo = 2.5f;
    private BossController chefe;
    private Vector3 checkpointPosicao;
    private Quaternion checkpointRotacao;
    private int mortesNoChefe;
    private bool temPosicaoFora;
    private Vector3 ultimaPosicaoFora;

    // Garante um respawn mesmo que o componente esteja faltando na cena.
    // Roda a cada cena carregada: o jogo começa na tela de título (sem Bip) e só
    // depois carrega a SampleScene; antes isto rodava só na primeira cena, então
    // o Bip ficava sem respawn e não morria ao zerar a vida.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        GarantirRespawnNoBip();
    }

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
        Checkpoint.HasPoint = false; // a cena recomeçou: o ponto antigo não vale mais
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

        deathAnimation = bipRoot.GetComponent<BipDeathAnimation>();
        if (deathAnimation == null)
        {
            deathAnimation = bipRoot.gameObject.AddComponent<BipDeathAnimation>();
        }

        // DisableOnDeath no Bip desligaria o modelo na hora da morte (ele sumiria
        // em vez de cair); quem cuida da morte do Bip é este componente.
        foreach (DisableOnDeath sumir in bipRoot.GetComponentsInChildren<DisableOnDeath>(true))
        {
            sumir.enabled = false;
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

    // Ao morrer: animação de morte, tela escura, renasce no início e a tela clareia.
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

        // Tela de Game Over: espera o jogador escolher CONTINUE (SAIR fecha o jogo).
        if (gameOver == null)
        {
            gameOver = GameOverScreen.Create();
        }

        // Luta com o chefe: a 1ª morte volta ao checkpoint (chefe como estava);
        // a 2ª, ou qualquer morte antes da luta, reinicia todo o percurso.
        bool chefeVivo = chefe != null && chefe.health != null && chefe.health.Current > 0;
        System.Action aoContinuar = ReiniciarPercurso;
        bool derrotaFinal = false;
        if (Checkpoint.HasPoint && chefeVivo)
        {
            mortesNoChefe++;
            if (mortesNoChefe == 1)
            {
                aoContinuar = VoltarAoCheckpoint;
            }
            else
            {
                derrotaFinal = true;
            }
        }

        // CONTINUE: executa a escolha enquanto a tela ainda cobre o jogo.
        yield return gameOver.Show(aoContinuar, derrotaFinal);

        morrendo = false;
    }

    private void Update()
    {
        AtualizarCheckpoint();
    }

    // Guarda a última posição do Bip fora da arena; quando a luta começa
    // (chefe acordado e Bip dentro da Forja), ela vira o checkpoint.
    private void AtualizarCheckpoint()
    {
        if (Checkpoint.HasPoint || bipRoot == null || morrendo)
        {
            return;
        }

        if (chefe == null)
        {
            chefe = FindAnyObjectByType<BossController>();
            if (chefe == null)
            {
                return;
            }
        }

        Vector3 pos = bipRoot.position;
        if (!chefe.IsInsideArena(pos))
        {
            ultimaPosicaoFora = pos;
            temPosicaoFora = true;
            return;
        }

        if (!chefe.wakeUp || !chefe.PlayerInArena)
        {
            return;
        }

        Vector3 entrada = temPosicaoFora ? ultimaPosicaoFora : pos;
        Vector3 paraDentro = pos - entrada;
        paraDentro.y = 0f;
        if (paraDentro.sqrMagnitude < 0.0001f)
        {
            paraDentro = chefe.transform.position - entrada;
            paraDentro.y = 0f;
        }

        paraDentro = paraDentro.sqrMagnitude > 0.0001f ? paraDentro.normalized : bipRoot.forward;
        checkpointPosicao = temPosicaoFora ? entrada + paraDentro * checkpointRecuo : entrada;
        checkpointRotacao = Quaternion.LookRotation(paraDentro, Vector3.up);
        Checkpoint.HasPoint = true;
        mortesNoChefe = 0;
        Debug.Log($"Checkpoint marcado na entrada da Forja Carmesim ({checkpointPosicao}).", this);
    }

    // 1ª morte na luta: renasce na entrada da Forja com vida cheia; o chefe
    // continua com a vida e a fase que tinha.
    private void VoltarAoCheckpoint()
    {
        Debug.Log("Bip renasce no checkpoint da Forja Carmesim (próxima morte reinicia o percurso).", this);
        Renascer(checkpointPosicao, checkpointRotacao);
        if (deathAnimation != null)
        {
            deathAnimation.Finish();
        }
    }

    // Recarrega a cena do jogo do zero, como um JOGAR novo: apaga o progresso
    // salvo e zera as QuestFlags, então tudo volta ao estado inicial (Sentinelas
    // mortas renascem, o chefe volta a dormir, o portão fecha, o cristal volta a
    // 0/3 e o Pulso de Luz precisa ser ganho de novo com o Lumen).
    private void ReiniciarPercurso()
    {
        string cena = bipRoot != null ? bipRoot.gameObject.scene.name : SceneManager.GetActiveScene().name;
        if (string.IsNullOrEmpty(cena))
        {
            // Sem cena conhecida: ao menos renasce no spawn.
            Renascer();
            if (deathAnimation != null)
            {
                deathAnimation.Finish();
            }

            return;
        }

        Debug.Log("Game Over: reiniciando todo o percurso.", this);
        Time.timeScale = 1f;
        GameSave.NewGame(cena);
    }

    private void Renascer()
    {
        Renascer(startPosition, startRotation);
    }

    private void Renascer(Vector3 posicao, Quaternion rotacao)
    {
        bool controllerAtivo = characterController != null && characterController.enabled;
        if (controllerAtivo)
        {
            characterController.enabled = false;
        }

        bipRoot.SetPositionAndRotation(posicao, rotacao);

        if (controllerAtivo)
        {
            characterController.enabled = true;
        }

        if (playerMovement != null)
        {
            playerMovement.ResetAfterRespawn();
        }

        health.Heal(health.maxHealth);
        BipStamina stamina = BipStamina.Of(bipRoot);
        if (stamina != null)
        {
            stamina.Refill();
        }

        Debug.Log($"Bip voltou ao início com vida {health.Current}.", this);
    }
}
