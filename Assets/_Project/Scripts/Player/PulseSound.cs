using UnityEngine;

// Sons do Pulso de Luz do Bip: disparo normal, disparo carregado e o zumbido
// da carga. Os arquivos ficam em Resources/Sons; para trocar um som, basta
// substituir o .wav mantendo o nome.
public static class PulseSound
{
    private const string Pasta = "Sons/";
    private const float VolumeDisparo = 0.55f;
    private const float VolumeCarregado = 0.85f;

    private static AudioSource fonte;

    // carga: 0 = pulso normal; acima de 0 = carregado (mais carga, mais grave e forte).
    public static void Disparo(Transform ponto, float carga)
    {
        bool carregado = carga > 0f;
        AudioClip clip = Carregar(carregado ? "Pulso_Carregado" : "Pulso_Disparo");
        if (clip == null || ponto == null)
        {
            return;
        }

        if (fonte == null)
        {
            GameObject go = new GameObject("Som_Pulso");
            go.transform.SetParent(ponto, false);
            fonte = go.AddComponent<AudioSource>();
            Preparar(fonte);
        }

        // Pequena variação de tom para os tiros seguidos não soarem iguais.
        fonte.pitch = (carregado ? Mathf.Lerp(1.2f, 0.95f, carga) : 1f) * Random.Range(0.96f, 1.04f);
        fonte.PlayOneShot(clip, carregado ? Mathf.Lerp(0.6f, 1f, carga) * VolumeCarregado : VolumeDisparo);
    }

    // Zumbido em laço no efeito da carga; quem cria ajusta volume e tom.
    public static AudioSource Zumbido(GameObject dono)
    {
        AudioClip clip = Carregar("Pulso_Carregando");
        if (clip == null)
        {
            return null;
        }

        AudioSource som = dono.AddComponent<AudioSource>();
        Preparar(som);
        som.clip = clip;
        som.loop = true;
        som.volume = 0f;
        som.Play();
        return som;
    }

    private static void Preparar(AudioSource som)
    {
        som.playOnAwake = false;
        som.spatialBlend = 0f; // sai do próprio Bip: sempre no mesmo volume
    }

    private static AudioClip Carregar(string nome)
    {
        AudioClip clip = Resources.Load<AudioClip>(Pasta + nome);
        if (clip == null)
        {
            Debug.LogWarning($"Som não encontrado em Resources/{Pasta}{nome}.");
        }

        return clip;
    }
}
