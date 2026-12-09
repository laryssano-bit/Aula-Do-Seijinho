using UnityEngine;
using UnityEngine.SceneManagement;

// Trilha do menu inicial (Before_the_Fall): toca em loop na tela de título e
// para (fade curto) quando o jogador clica em JOGAR ou SAIR.
// Instala-se sozinha na cena que tem o MainMenu; a música vem de
// Resources/Musica, sem precisar mexer na cena.
public class MenuMusic : MonoBehaviour
{
    private const string ClipPath = "Musica/Before_the_Fall";

    public float volume = 0.7f;
    public float fadeInTime = 1.5f;
    public float fadeOutTime = 0.5f;

    private AudioSource source;
    private bool parando;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    // Garantia extra para a primeira cena do Play (tela de título).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void GarantirNaPrimeiraCena()
    {
        AoCarregarCena(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        MainMenu menu = FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
        bool cenaDoMenu = menu != null || cena.name == "MainMenu";
        if (!cenaDoMenu || FindAnyObjectByType<MenuMusic>() != null)
        {
            return;
        }

        MenuMusic musica = new GameObject("Musica_Menu").AddComponent<MenuMusic>();
        if (menu != null && menu.playButton != null)
        {
            menu.playButton.onClick.AddListener(musica.Parar);
        }

        if (menu != null && menu.quitButton != null)
        {
            menu.quitButton.onClick.AddListener(musica.Parar);
        }
    }

    private void Start()
    {
        AudioClip clip = Resources.Load<AudioClip>(ClipPath);
        if (clip == null)
        {
            Debug.LogError($"Música do menu não encontrada em Resources/{ClipPath}.", this);
            enabled = false;
            return;
        }

        // Sem AudioListener na cena nada é ouvido: cria um se faltar.
        if (FindAnyObjectByType<AudioListener>() == null)
        {
            gameObject.AddComponent<AudioListener>();
        }

        if (AudioListener.volume <= 0.01f)
        {
            Debug.LogWarning("MenuMusic: o volume geral (OPÇÕES) está em 0 — a música não será ouvida.", this);
        }

        source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        source.priority = 0;
        source.volume = volume * 0.3f;
        source.Play();
        Debug.Log($"MenuMusic: tocando '{clip.name}'.", this);
    }

    // JOGAR ou SAIR clicado.
    public void Parar()
    {
        parando = true;
    }

    private void Update()
    {
        if (source == null)
        {
            return;
        }

        float alvo = parando ? 0f : volume;
        float tempo = parando ? fadeOutTime : fadeInTime;
        source.volume = Mathf.MoveTowards(source.volume, alvo, volume / Mathf.Max(0.01f, tempo) * Time.unscaledDeltaTime);
        if (parando && source.volume <= 0f && source.isPlaying)
        {
            source.Stop();
        }
    }
}
