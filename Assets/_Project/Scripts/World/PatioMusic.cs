using UnityEngine;
using UnityEngine.SceneManagement;

// Música do Pátio das Sentinelas (The_Grinding_Floor): entra com fade quando o
// Bip passa pelo portão do Pátio (onde a IntroMusic para), continua no
// labirinto e no corredor, e acaba com fade quando ele entra na Forja Carmesim,
// dando lugar à música da luta (BossBattleMusic). Também para se o Bip morrer:
// o percurso recarrega a cena e ela volta a tocar na próxima passagem.
// Instala-se sozinha nas cenas com o Bip e o portão do Pátio; a música vem de
// Resources/Musica, sem precisar mexer na cena.
public class PatioMusic : MonoBehaviour
{
    private const string ClipPath = "Musica/The_Grinding_Floor";

    public float volume = 0.7f;
    public float fadeInTime = 2f;
    public float fadeOutTime = 1.5f;
    [Tooltip("Quantos metros depois do portão contam como 'dentro do Pátio' (igual à IntroMusic).")]
    public float enterMargin = 1f;

    private AudioSource source;
    private PatioGate gate;
    private BossController boss;
    private bool tocando;
    private bool acabando;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        if (BipLocator.FindRoot() == null || FindAnyObjectByType<PatioMusic>() != null)
        {
            return; // menu ou cena sem Bip
        }

        foreach (PatioGate g in FindObjectsByType<PatioGate>(FindObjectsInactive.Exclude))
        {
            // Só o portão do Pátio (não os da chave do labirinto).
            if (g.requisito == PatioGate.Requisito.TutorialDoPulso)
            {
                new GameObject("Musica_Patio").AddComponent<PatioMusic>().gate = g;
                return;
            }
        }
    }

    private void Start()
    {
        AudioClip clip = Resources.Load<AudioClip>(ClipPath);
        if (clip == null)
        {
            Debug.LogError($"Música do Pátio não encontrada em Resources/{ClipPath}.", this);
            enabled = false;
            return;
        }

        boss = FindAnyObjectByType<BossController>();
        source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f; // 2D: mesmo volume em qualquer lugar
        source.volume = 0f;
    }

    private void Update()
    {
        Transform bip = BipLocator.FindRoot();
        if (bip == null)
        {
            return;
        }

        if (!acabando && (BipNaForja() || BipMorto(bip)))
        {
            acabando = true;
        }

        if (!tocando && !acabando && DepoisDoPortao(bip))
        {
            tocando = true;
            source.Play();
            Debug.Log("Bip entrou no Pátio das Sentinelas: música do Pátio.", this);
        }

        // Tempo real: o fade também termina com o jogo pausado.
        float alvo = tocando && !acabando ? volume : 0f;
        float duracao = Mathf.Max(0.01f, acabando ? fadeOutTime : fadeInTime);
        source.volume = Mathf.MoveTowards(source.volume, alvo, volume / duracao * Time.unscaledDeltaTime);

        if (acabando && source.volume <= 0f)
        {
            source.Stop();
            enabled = false; // não volta a tocar neste percurso
        }
    }

    // O portão olha para a Vila: do outro lado ficam o Pátio, o labirinto e o corredor.
    private bool DepoisDoPortao(Transform bip)
    {
        Vector3 lado = bip.position - gate.transform.position;
        return Vector3.Dot(lado, gate.transform.forward) < -enterMargin;
    }

    private bool BipNaForja()
    {
        return boss != null && boss.PlayerInArena;
    }

    private static bool BipMorto(Transform bip)
    {
        Health vida = BipLocator.FindHealth(bip);
        return vida != null && vida.Current <= 0;
    }
}
