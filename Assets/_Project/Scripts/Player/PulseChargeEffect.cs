using UnityEngine;

// Esfera de energia na mão do Bip enquanto o Pulso de Luz carrega: cresce e
// acende com a carga; cheia, pisca para avisar que já pode soltar.
// Criada e apagada pelo PlayerCombat.
public class PulseChargeEffect : MonoBehaviour
{
    private const float TamanhoCheio = 0.45f;

    public float Carga { get; set; }

    private Transform ponto;
    private Light luz;
    private float brilho;
    private AudioSource som;

    public static PulseChargeEffect Criar(Transform ponto, GameObject prefabDoPulso)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Carga_Pulso";
        Collider colisor = go.GetComponent<Collider>();
        colisor.enabled = false;
        Destroy(colisor);
        go.transform.localScale = Vector3.zero;
        go.transform.position = ponto.position;

        // Mesmo material e cor de luz do Pulso.
        Renderer r = go.GetComponent<Renderer>();
        Renderer doPulso = prefabDoPulso.GetComponentInChildren<Renderer>(true);
        if (doPulso != null)
        {
            r.sharedMaterial = doPulso.sharedMaterial;
        }

        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        PulseChargeEffect efeito = go.AddComponent<PulseChargeEffect>();
        efeito.ponto = ponto;
        efeito.luz = go.AddComponent<Light>();
        efeito.luz.type = LightType.Point;
        efeito.luz.shadows = LightShadows.None;
        efeito.luz.intensity = 0f;
        LightPulse pulso = prefabDoPulso.GetComponent<LightPulse>();
        if (pulso != null)
        {
            efeito.luz.color = pulso.lightColor;
            efeito.luz.range = pulso.lightRange;
            efeito.brilho = pulso.lightIntensity;
        }

        efeito.som = PulseSound.Zumbido(go);
        return efeito;
    }

    private void LateUpdate()
    {
        if (ponto == null)
        {
            Destroy(gameObject);
            return;
        }

        bool cheia = Carga >= 1f;
        float onda = Mathf.Sin(Time.time * (cheia ? 22f : 35f));
        transform.position = ponto.position;
        transform.localScale = Vector3.one * (Mathf.Lerp(0.06f, TamanhoCheio, Carga) * (1f + onda * (cheia ? 0.12f : 0.05f)));
        luz.intensity = brilho * Carga * (cheia ? 1.2f + onda * 0.4f : 0.9f);
        if (som != null)
        {
            // O zumbido sobe de tom e de volume com a carga.
            som.pitch = Mathf.Lerp(0.8f, 2f, Carga) * (cheia ? 1f + onda * 0.02f : 1f);
            som.volume = Mathf.Lerp(0.05f, 0.35f, Carga);
        }
    }
}
