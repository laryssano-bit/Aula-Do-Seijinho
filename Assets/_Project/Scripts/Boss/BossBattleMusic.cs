using UnityEngine;
using UnityEngine.SceneManagement;

// Música da luta final (Steel_Against_Fire).
// - Começa no instante em que a barra de vida do Imperador Rubro surge
//   (chefe acordado e Bip dentro da Forja Carmesim, como no BossHealthHud).
// - Para quando a vida do Bip chega a 0.
// Instala-se sozinho em toda cena que tem um BossController; a música é
// carregada de Resources/Musica, sem precisar mexer na cena.
public class BossBattleMusic : MonoBehaviour
{
    private const string ClipPath = "Musica/Steel_Against_Fire";

    public float volume = 0.8f;
    public float fadeOutTime = 0.5f;

    private BossController boss;
    private Health bossHealth;
    private AudioSource source;
    private bool barraVisivel;
    private float fadeVelocity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        foreach (BossController chefe in FindObjectsByType<BossController>(FindObjectsInactive.Exclude))
        {
            if (chefe.GetComponent<BossBattleMusic>() == null)
            {
                chefe.gameObject.AddComponent<BossBattleMusic>();
            }
        }
    }

    private void Awake()
    {
        boss = GetComponent<BossController>();
        bossHealth = GetComponent<Health>();
        AudioClip clip = Resources.Load<AudioClip>(ClipPath);
        if (clip == null)
        {
            Debug.LogError($"Música da luta não encontrada em Resources/{ClipPath}.", this);
            enabled = false;
            return;
        }

        source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f; // 2D: mesmo volume em qualquer lugar
        source.volume = volume;
    }

    private void Update()
    {
        // Mesma condição em que o BossHealthHud mostra a barra do chefe.
        bool bossVivo = bossHealth == null || bossHealth.Current > 0;
        bool visivel = boss != null && boss.wakeUp && boss.PlayerInArena && bossVivo;

        if (visivel && !barraVisivel && !BipMorto())
        {
            source.volume = volume;
            source.Play(); // a barra acabou de surgir: começa do início
        }

        barraVisivel = visivel;

        // Vida do Bip em 0: a música para (com um fade curto).
        if (source.isPlaying && BipMorto())
        {
            source.volume = Mathf.SmoothDamp(source.volume, 0f, ref fadeVelocity, fadeOutTime * 0.3f);
            if (source.volume <= 0.01f)
            {
                source.Stop();
                source.volume = volume;
            }
        }
    }

    private static bool BipMorto()
    {
        Health vida = BipLocator.FindHealth(BipLocator.FindRoot());
        return vida != null && vida.Current <= 0;
    }
}
