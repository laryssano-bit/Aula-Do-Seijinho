using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Ataque à distância: pulso de luz vermelha. A cada carregamento da cena, 3
// Sentinelas do Pátio são sorteadas para ter este ataque (as que o Imperador
// invoca não entram no sorteio).
// Perseguindo o Bip de longe, a Sentinela para, carrega uma esfera vermelha que
// vai acendendo (o aviso para desviar) e dispara em linha reta. De perto,
// continua usando o golpe normal. Nada a montar na cena.
[RequireComponent(typeof(GuardAI))]
public class SentinelPulse : MonoBehaviour
{
    private const int ShootersPerScene = 3;

    [Header("Disparo")]
    public int damage = 10;
    public float projectileSpeed = 13f;
    [Tooltip("Tempo carregando antes de disparar (aviso para o Bip desviar).")]
    public float chargeTime = 0.8f;
    [Tooltip("Tempo entre disparos.")]
    public float interval = 3f;
    [Tooltip("Mais perto que isto ela prefere o golpe corpo a corpo.")]
    public float minDistance = 4f;
    public float maxDistance = 13f;
    [Tooltip("De onde sai o tiro, em relação à Sentinela.")]
    public Vector3 muzzleOffset = new Vector3(0f, 1.1f, 0.9f);

    [Header("Luz")]
    public Color lightColor = new Color(1f, 0.1f, 0.06f);
    public float lightIntensity = 7f;
    public float lightRange = 9f;

    private GuardAI guarda;
    private SentinelAttackAnimation animacao;
    private Health vidaDoBip;
    private Transform bip;
    private GameObject carga;
    private Light luzDaCarga;
    private float inicioDaCarga = -1f;
    private float proximoDisparo;
    private bool animou;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        var guardas = new List<GuardAI>(FindObjectsByType<GuardAI>(FindObjectsInactive.Exclude));
        var nomes = new List<string>();
        for (int i = 0; i < ShootersPerScene && guardas.Count > 0; i++)
        {
            int sorteada = Random.Range(0, guardas.Count);
            GuardAI guarda = guardas[sorteada];
            guardas.RemoveAt(sorteada);
            if (guarda.GetComponent<SentinelPulse>() == null)
            {
                guarda.gameObject.AddComponent<SentinelPulse>();
            }

            nomes.Add(guarda.name);
        }

        if (nomes.Count > 0)
        {
            Debug.Log($"Sentinelas com pulso de luz vermelha: {string.Join(", ", nomes)}.");
        }
    }

    private void Awake()
    {
        guarda = GetComponent<GuardAI>();
    }

    private void OnDisable()
    {
        // Morreu ou foi desligada no meio da carga.
        Cancelar();
    }

    private void Update()
    {
        if (!EncontrarBip())
        {
            return;
        }

        bool podeAtirar = guarda.enabled && guarda.State == GuardState.Chase &&
                          guarda.SeesPlayer && vidaDoBip.Current > 0;
        if (inicioDaCarga >= 0f)
        {
            if (podeAtirar)
            {
                Carregar();
            }
            else
            {
                // Bip se escondeu, chegou perto ou caiu: desiste do tiro.
                Cancelar();
                proximoDisparo = Time.time + interval * 0.5f;
            }

            return;
        }

        float distancia = Vector3.Distance(transform.position, bip.position);
        if (podeAtirar && Time.time >= proximoDisparo && distancia >= minDistance && distancia <= maxDistance)
        {
            Comecar();
        }
    }

    private bool EncontrarBip()
    {
        if (vidaDoBip == null)
        {
            bip = BipLocator.FindRoot();
            vidaDoBip = BipLocator.FindHealth(bip);
        }

        return bip != null && vidaDoBip != null;
    }

    private void Comecar()
    {
        inicioDaCarga = Time.time;
        animou = false;
        guarda.Aiming = true;
        carga = SentinelPulseProjectile.CriarEsfera("Carga_Pulso_Vermelho", lightColor);
        carga.transform.SetParent(transform, false);
        luzDaCarga = carga.AddComponent<Light>();
        luzDaCarga.type = LightType.Point;
        luzDaCarga.color = lightColor;
        luzDaCarga.range = lightRange * 0.7f;
        luzDaCarga.shadows = LightShadows.None;
        Carregar();
    }

    private void Carregar()
    {
        float tempo = Time.time - inicioDaCarga;
        float k = Mathf.Clamp01(tempo / Mathf.Max(0.01f, chargeTime));
        carga.transform.position = Boca();
        // A esfera cresce e treme de leve, com a luz subindo junto.
        float tamanho = Mathf.Lerp(0.05f, SentinelPulseProjectile.Diametro, k) * (1f + 0.08f * Mathf.Sin(Time.time * 40f));
        carga.transform.localScale = Vector3.one * tamanho / Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));
        luzDaCarga.intensity = lightIntensity * k * k;

        // O golpe da animação coincide com a saída do tiro.
        if (animacao == null)
        {
            animacao = GetComponent<SentinelAttackAnimation>();
        }

        if (!animou && animacao != null && tempo >= chargeTime - animacao.ImpactDelay)
        {
            animou = true;
            animacao.Play();
        }

        if (k >= 1f)
        {
            Disparar();
        }
    }

    private void Disparar()
    {
        Vector3 boca = Boca();
        CharacterController corpo = bip.GetComponentInChildren<CharacterController>();
        Vector3 alvo = corpo != null ? corpo.bounds.center : bip.position + Vector3.up * 0.8f;
        // Começa dentro do corpo da Sentinela, para não atravessar uma parede colada nela.
        Vector3 peito = transform.position + Vector3.up * muzzleOffset.y;
        SentinelPulseProjectile.Disparar(this, transform, peito, boca, alvo - boca);
        Cancelar();
        proximoDisparo = Time.time + interval;
    }

    private void Cancelar()
    {
        inicioDaCarga = -1f;
        if (guarda != null)
        {
            guarda.Aiming = false;
        }

        if (carga != null)
        {
            Destroy(carga);
            carga = null;
        }
    }

    private Vector3 Boca()
    {
        return transform.position + Vector3.up * muzzleOffset.y +
               transform.right * muzzleOffset.x + transform.forward * muzzleOffset.z;
    }
}
