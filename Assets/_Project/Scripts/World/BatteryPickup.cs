using UnityEngine;

// Bateria de energia que recupera vida do Bip.
// - BatteryDropper: marca uma Sentinela; quando ela morre, solta uma bateria
//   onde caiu. O Imperador Rubro marca uma de cada duas Sentinelas que invoca.
// - BatteryPickup: a bateria flutua girando no chão; o Bip coleta ao encostar
//   e recupera "healAmount" de vida (só coleta se não estiver com a vida cheia,
//   para a bateria não ser desperdiçada).
// O modelo (corpo, polo, faixas e brilho) é gerado por código.
public class BatteryPickup : MonoBehaviour
{
    public int healAmount = 10;
    [Tooltip("Distância (horizontal) em que o Bip coleta a bateria.")]
    public float pickupRadius = 1.1f;
    public float spinSpeed = 120f;

    private static Mesh cilindro;
    private static Material corpoMat;
    private static Material energiaMat;
    private static Material poloMat;

    private Transform modelo;
    private Vector3 baseModelo;
    private float nascimento;
    private bool coletada;
    private float coletadaEm;

    public static BatteryPickup Spawn(Vector3 posicao)
    {
        // Assenta no chão embaixo de onde a Sentinela caiu.
        Vector3 chao = posicao;
        RaycastHit[] hits = Physics.RaycastAll(posicao + Vector3.up * 2f, Vector3.down, 8f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float melhor = float.PositiveInfinity;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.GetComponentInParent<Health>() != null || hit.collider.GetComponentInParent<CharacterController>() != null)
            {
                continue; // corpo de personagem, não chão
            }

            if (hit.distance < melhor)
            {
                melhor = hit.distance;
                chao = hit.point;
            }
        }

        GameObject obj = new GameObject("Bateria");
        obj.transform.position = chao;
        return obj.AddComponent<BatteryPickup>();
    }

    private void Awake()
    {
        nascimento = Time.time;
        Montar();
    }

    private void Update()
    {
        if (coletada)
        {
            // Some com um pulo e um brilho rápido.
            float t = (Time.time - coletadaEm) / 0.25f;
            modelo.localScale = Vector3.one * Mathf.Lerp(1f, 0f, t);
            modelo.localPosition = baseModelo + Vector3.up * (t * 0.8f);
            if (t >= 1f)
            {
                Destroy(gameObject);
            }

            return;
        }

        // Surge do chão e flutua girando.
        float surgir = Mathf.Clamp01((Time.time - nascimento) / 0.35f);
        modelo.localScale = Vector3.one * (1f - Mathf.Pow(1f - surgir, 3f));
        modelo.localPosition = baseModelo + Vector3.up * (Mathf.Sin(Time.time * 2.5f) * 0.08f);
        modelo.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);

        TentarColetar();
    }

    private void TentarColetar()
    {
        Transform bip = BipLocator.FindRoot();
        if (bip == null)
        {
            return;
        }

        Vector3 diferenca = bip.position - transform.position;
        float vertical = Mathf.Abs(diferenca.y);
        diferenca.y = 0f;
        if (diferenca.magnitude > pickupRadius || vertical > 2.5f)
        {
            return;
        }

        Health vida = BipLocator.FindHealth(bip);
        if (vida == null || vida.Current <= 0 || vida.Current >= vida.maxHealth)
        {
            return; // morto não coleta; com vida cheia a bateria fica para depois
        }

        int antes = vida.Current;
        vida.Heal(healAmount);
        Debug.Log($"Bip coletou uma bateria: vida {antes} → {vida.Current}.", this);
        coletada = true;
        coletadaEm = Time.time;
    }

    private void Montar()
    {
        GarantirRecursos();
        modelo = new GameObject("Modelo").transform;
        modelo.SetParent(transform, false);
        baseModelo = Vector3.up * 0.55f;
        modelo.localPosition = baseModelo;
        modelo.localRotation = Quaternion.Euler(0f, 0f, 15f); // levemente inclinada

        // Corpo escuro, faixa de energia ciano, polo positivo dourado.
        Peca("Corpo", corpoMat, new Vector3(0f, 0f, 0f), new Vector3(0.32f, 0.22f, 0.32f));
        Peca("Energia", energiaMat, new Vector3(0f, -0.03f, 0f), new Vector3(0.335f, 0.1f, 0.335f));
        Peca("Tampa", poloMat, new Vector3(0f, 0.23f, 0f), new Vector3(0.3f, 0.015f, 0.3f));
        Peca("Polo", poloMat, new Vector3(0f, 0.27f, 0f), new Vector3(0.12f, 0.04f, 0.12f));
        Peca("Base", poloMat, new Vector3(0f, -0.23f, 0f), new Vector3(0.3f, 0.015f, 0.3f));

        // Luz suave para chamar atenção no chão da arena.
        Light luz = modelo.gameObject.AddComponent<Light>();
        luz.type = LightType.Point;
        luz.color = new Color(0.3f, 1f, 0.6f);
        luz.range = 2.5f;
        luz.intensity = 1.5f;
    }

    private void Peca(string nome, Material material, Vector3 posicao, Vector3 escala)
    {
        GameObject obj = new GameObject(nome, typeof(MeshFilter), typeof(MeshRenderer));
        obj.transform.SetParent(modelo, false);
        obj.transform.localPosition = posicao;
        obj.transform.localScale = escala;
        obj.GetComponent<MeshFilter>().sharedMesh = cilindro;
        obj.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static void GarantirRecursos()
    {
        if (cilindro == null)
        {
            // Malha do cilindro primitivo (altura 2, raio 0,5), sem o collider.
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cilindro = temp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temp);
        }

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null)
        {
            lit = Shader.Find("Standard");
        }

        if (corpoMat == null)
        {
            corpoMat = CriarMaterial(lit, "Bateria_Corpo", new Color(0.1f, 0.12f, 0.15f), Color.black, 0.7f);
        }

        if (energiaMat == null)
        {
            energiaMat = CriarMaterial(lit, "Bateria_Energia", new Color(0.3f, 1f, 0.6f), new Color(0.3f, 1f, 0.6f) * 2.5f, 0f);
        }

        if (poloMat == null)
        {
            poloMat = CriarMaterial(lit, "Bateria_Polo", new Color(0.95f, 0.75f, 0.3f), new Color(0.4f, 0.3f, 0.1f), 0.9f);
        }
    }

    private static Material CriarMaterial(Shader shader, string nome, Color cor, Color emissao, float metal)
    {
        Material m = new Material(shader) { name = nome + " (gerado)" };
        if (m.HasProperty("_BaseColor"))
        {
            m.SetColor("_BaseColor", cor);
        }

        m.color = cor;
        if (m.HasProperty("_Metallic"))
        {
            m.SetFloat("_Metallic", metal);
        }

        if (emissao.maxColorComponent > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", emissao);
        }

        return m;
    }
}

