using UnityEngine;
using UnityEngine.SceneManagement;

// Música do início do jogo (Corredor_de_Ferro): toca desde que a cena começa,
// durante a conversa com o Lumen e o treino com o cristal que abre o portão,
// e para (com fade) quando o Bip entra no Pátio das Sentinelas.
// Instala-se sozinha nas cenas que têm o Bip e o portão/pátio; a música vem de
// Resources/Musica, sem precisar mexer na cena. Morrer recarrega a cena, então
// ela volta a tocar do começo junto com o percurso.
public class IntroMusic : MonoBehaviour
{
    private const string ClipPath = "Musica/Corredor_de_Ferro";

    public float volume = 0.7f;
    public float fadeOutTime = 2f;
    [Tooltip("Quantos metros depois do portão contam como 'dentro do Pátio'.")]
    public float enterMargin = 1f;

    private AudioSource source;
    private PatioGate gate;
    private Bounds patio;
    private bool temPatio;
    private bool parando;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        if (BipLocator.FindRoot() == null || FindAnyObjectByType<IntroMusic>() != null)
        {
            return; // menu ou cena sem Bip
        }

        PatioGate portao = null; // só o portão do Pátio (não o do labirinto)
        foreach (PatioGate g in FindObjectsByType<PatioGate>(FindObjectsInactive.Exclude))
        {
            if (g.requisito == PatioGate.Requisito.TutorialDoPulso)
            {
                portao = g;
                break;
            }
        }

        GameObject chao = GameObject.Find("Chao_Patio");
        if (portao == null && chao == null)
        {
            return; // cena sem o Pátio das Sentinelas
        }

        IntroMusic musica = new GameObject("Musica_Inicio").AddComponent<IntroMusic>();
        musica.gate = portao;
        if (chao != null)
        {
            Renderer r = chao.GetComponent<Renderer>();
            Collider c = chao.GetComponent<Collider>();
            if (r != null || c != null)
            {
                musica.patio = r != null ? r.bounds : c.bounds;
                musica.temPatio = true;
            }
        }
    }

    private void Start()
    {
        AudioClip clip = Resources.Load<AudioClip>(ClipPath);
        if (clip == null)
        {
            Debug.LogError($"Música do início não encontrada em Resources/{ClipPath}.", this);
            enabled = false;
            return;
        }

        source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = volume;

        // Já começa dentro do Pátio (ex.: jogo continuado lá): não toca.
        if (BipNoPatio())
        {
            enabled = false;
            return;
        }

        source.Play();
    }

    private void Update()
    {
        if (!parando && BipNoPatio())
        {
            parando = true;
            Debug.Log("Bip entrou no Pátio das Sentinelas: música do início parando.", this);
        }

        if (!parando)
        {
            return;
        }

        source.volume = Mathf.MoveTowards(source.volume, 0f, volume / Mathf.Max(0.01f, fadeOutTime) * Time.unscaledDeltaTime);
        if (source.volume <= 0f)
        {
            source.Stop();
            enabled = false; // só para; não volta a tocar neste percurso
        }
    }

    // Dentro do Pátio = do outro lado do portão (o portão olha para a Vila).
    // Sem portão, usa o chão do Pátio.
    private bool BipNoPatio()
    {
        Transform bip = BipLocator.FindRoot();
        if (bip == null)
        {
            return false;
        }

        if (gate != null)
        {
            Vector3 lado = bip.position - gate.transform.position;
            return Vector3.Dot(lado, gate.transform.forward) < -enterMargin;
        }

        Vector3 p = bip.position;
        return temPatio && p.x >= patio.min.x && p.x <= patio.max.x && p.z >= patio.min.z && p.z <= patio.max.z;
    }
}
