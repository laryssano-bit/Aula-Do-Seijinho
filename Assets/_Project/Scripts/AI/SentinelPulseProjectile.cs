using UnityEngine;

// Projétil do pulso de luz vermelha das Sentinelas (criado pelo SentinelPulse).
// Voa em linha reta, dá dano no Bip e some ao bater em parede, pilar ou caixa.
// Passa por outras Sentinelas sem machucá-las. A luz (clarão no disparo, brilho
// no caminho e estouro no impacto) é o mesmo efeito do Pulso do Bip, em vermelho.
public class SentinelPulseProjectile : MonoBehaviour
{
    public const float Diametro = 0.32f;
    private const float Raio = 0.16f;
    private const float TempoDeVida = 3f;

    private static Material material;
    private static Material materialDoRastro;

    private Transform dona;
    private string nomeDaDona;
    private Transform bip;
    private Health vidaDoBip;
    private Vector3 direcao;
    private Vector3 anterior;
    private float velocidade;
    private int dano;
    private float morreEm;
    private bool acabou;

    public static void Disparar(SentinelPulse origem, Transform dona, Vector3 peito, Vector3 boca, Vector3 direcao)
    {
        GameObject go = CriarEsfera("Pulso_Vermelho", origem.lightColor);
        go.transform.SetPositionAndRotation(boca, Quaternion.LookRotation(direcao));

        SentinelPulseProjectile p = go.AddComponent<SentinelPulseProjectile>();
        p.dona = dona;
        p.nomeDaDona = dona.name;
        p.bip = BipLocator.FindRoot();
        p.vidaDoBip = BipLocator.FindHealth(p.bip);
        p.direcao = direcao.normalized;
        p.anterior = peito;
        p.velocidade = origem.projectileSpeed;
        p.dano = origem.damage;
        p.morreEm = Time.time + TempoDeVida;

        CriarRastro(go, origem.lightColor);
        PulseLight.Criar(go.transform, origem.lightColor, origem.lightIntensity, origem.lightRange, 2f, 0.12f, 2.5f, 0.35f);
    }

    private void Update()
    {
        if (acabou)
        {
            return;
        }

        Vector3 destino = transform.position + direcao * (velocidade * Time.deltaTime);
        Vector3 trecho = destino - anterior;
        if (trecho.sqrMagnitude > 0.000001f && Bateu(trecho, out RaycastHit hit))
        {
            // Já encostando no início do trecho, o Unity não informa o ponto.
            transform.position = anterior + trecho.normalized * hit.distance;
            Impacto(hit.collider.transform);
            return;
        }

        transform.position = destino;
        anterior = destino;
        if (Time.time >= morreEm)
        {
            Acabar();
        }
    }

    // Primeiro obstáculo do trecho: o Bip ou algo sólido.
    private bool Bateu(Vector3 trecho, out RaycastHit primeiro)
    {
        primeiro = default;
        bool achou = false;
        foreach (RaycastHit hit in Physics.SphereCastAll(anterior, Raio, trecho.normalized, trecho.magnitude,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
        {
            Transform t = hit.collider.transform;
            if (!EhDoBip(t) && (hit.collider.isTrigger || (dona != null && t.IsChildOf(dona)) ||
                                t.GetComponentInParent<GuardAI>() != null))
            {
                continue;
            }

            if (!achou || hit.distance < primeiro.distance)
            {
                primeiro = hit;
                achou = true;
            }
        }

        return achou;
    }

    private bool EhDoBip(Transform t)
    {
        return bip != null && t.IsChildOf(bip);
    }

    private void Impacto(Transform atingido)
    {
        if (EhDoBip(atingido) && vidaDoBip != null)
        {
            int antes = vidaDoBip.Current;
            vidaDoBip.TakeDamage(dano); // no dash o Bip está invulnerável
            if (vidaDoBip.Current < antes)
            {
                Debug.Log($"Pulso vermelho de {nomeDaDona} atingiu o Bip: vida {antes} -> {vidaDoBip.Current}.", this);
            }
        }

        Acabar();
    }

    // A luz fica num objeto próprio (PulseLight) e faz o estouro quando este some.
    private void Acabar()
    {
        acabou = true;
        Destroy(gameObject);
    }

    // ---------- Visual ----------

    internal static GameObject CriarEsfera(string nome, Color cor)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = nome;
        go.transform.localScale = Vector3.one * Diametro;
        Collider colisor = go.GetComponent<Collider>();
        colisor.enabled = false; // o impacto é medido por SphereCast
        Destroy(colisor);

        if (material == null)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            material = new Material(lit != null ? lit : Shader.Find("Standard")) { name = "Pulso_Vermelho (gerado)" };
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        material.color = cor;
        material.SetColor("_EmissionColor", cor * 4f);
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    private static void CriarRastro(GameObject go, Color cor)
    {
        if (materialDoRastro == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                return; // sem rastro; a esfera e a luz bastam
            }

            materialDoRastro = new Material(shader) { name = "Rastro_Vermelho (gerado)" };
        }

        TrailRenderer rastro = go.AddComponent<TrailRenderer>();
        rastro.sharedMaterial = materialDoRastro;
        rastro.time = 0.18f;
        rastro.startWidth = Diametro * 0.8f;
        rastro.endWidth = 0f;
        rastro.startColor = new Color(cor.r, cor.g, cor.b, 0.8f);
        rastro.endColor = new Color(cor.r, cor.g, cor.b, 0f);
        rastro.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
