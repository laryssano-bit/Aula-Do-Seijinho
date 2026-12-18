using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Marcador da Chuva de Espinhos do Imperador Rubro.
// 1. Assenta no chão (raio para baixo) e mostra um anel de aviso vermelho que
//    pisca cada vez mais rápido por "warningTime" (mínimo 1 s).
// 2. Espinhos de cristal carmesim brotam do chão, dão "damage" ao Bip dentro de
//    "damageRadius" e afundam de novo; o marcador se destrói.
// Uma luz carmesim pulsa com o aviso, estoura na erupção e some com os espinhos.
// Os modelos (anel e espinhos) são gerados por código: funciona com qualquer
// prefab ligado ao BossController (os antigos tinham o espinho achatado ou vazio).
public class SpikeMarker : MonoBehaviour
{
    [Header("Marcador")]
    public Transform player;
    [Tooltip("Não usado pelos modelos novos; mantido para prefabs antigos.")]
    public GameObject spikeVisual;
    public float warningTime = 1f;
    public float damageRadius = 2.4f;
    public int damage = 15;

    [Header("Espinhos")]
    public int spikeCount = 15;
    public float spikeHeight = 1.8f;
    public float riseTime = 0.12f;
    public float holdTime = 0.45f;
    public float sinkTime = 0.25f;

    [Header("Luz dos espinhos")]
    public Color lightColor = new Color(1f, 0.22f, 0.08f);
    [Tooltip("Alcance da luz (m).")]
    public float lightRange = 11f;
    [Tooltip("Brilho máximo enquanto o aviso pisca.")]
    public float warningLight = 2f;
    [Tooltip("Brilho do estouro quando os espinhos brotam.")]
    public float burstLight = 9f;
    [Tooltip("Brilho que sobra enquanto os espinhos ficam de pé.")]
    public float holdLight = 3f;

    private static Mesh coneMesh;
    private static Mesh discMesh;
    private static Mesh ringMesh;
    private static Material warningMaterial;
    private static Material spikeMaterial;

    private Transform visual;
    private Renderer disco;
    private Renderer anel;
    private Transform grupoEspinhos;
    private Light luz;
    private MaterialPropertyBlock bloco;

    private void Awake()
    {
        // Esconde o visual antigo do prefab (disco achatado / filho vazio).
        foreach (Renderer antigo in GetComponentsInChildren<Renderer>(true))
        {
            antigo.enabled = false;
        }

        if (spikeVisual != null)
        {
            spikeVisual.SetActive(false);
        }

        AssentarNoChao();
        Montar();
    }

    private IEnumerator Start()
    {
        // 3c: o aviso nunca fica abaixo de 1 s, mesmo se mudarem o prefab.
        yield return Avisar(Mathf.Max(1f, warningTime));
        yield return Brotar();
    }

    // Coloca o marcador sobre o chão de verdade (ignora gatilhos, Bip e o chefe).
    private void AssentarNoChao()
    {
        Vector3 origem = transform.position + Vector3.up * 3f;
        RaycastHit[] hits = Physics.RaycastAll(origem, Vector3.down, 10f, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        float melhor = float.PositiveInfinity;
        Vector3 ponto = transform.position;
        foreach (RaycastHit hit in hits)
        {
            Transform t = hit.collider.transform;
            if (IsPlayer(t) || t.GetComponentInParent<BossController>() != null || t.IsChildOf(transform))
            {
                continue;
            }

            if (hit.distance < melhor)
            {
                melhor = hit.distance;
                ponto = hit.point;
            }
        }

        transform.SetPositionAndRotation(ponto, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        // Escala do prefab (ex.: disco achatado) não deforma os modelos novos.
        transform.localScale = Vector3.one;
    }

    private void Montar()
    {
        GarantirRecursos();
        bloco = new MaterialPropertyBlock();
        visual = new GameObject("Visual_Espinhos").transform;
        visual.SetParent(transform, false);

        // Disco translúcido + anel na borda da área de dano, um pouco acima do chão.
        disco = Peca("Aviso_Disco", discMesh, warningMaterial, visual);
        disco.transform.localPosition = Vector3.up * 0.03f;
        disco.transform.localScale = new Vector3(damageRadius, 1f, damageRadius);
        anel = Peca("Aviso_Anel", ringMesh, warningMaterial, visual);
        anel.transform.localPosition = Vector3.up * 0.04f;
        anel.transform.localScale = new Vector3(damageRadius, 1f, damageRadius);

        // Espinhos: um alto no centro e os outros em volta, inclinados para fora.
        grupoEspinhos = new GameObject("Espinhos").transform;
        grupoEspinhos.SetParent(visual, false);
        int total = Mathf.Max(1, spikeCount);
        for (int i = 0; i < total; i++)
        {
            bool centro = i == 0;
            float angulo = (i - 1) * Mathf.PI * 2f / Mathf.Max(1, total - 1) + Random.Range(-0.25f, 0.25f);
            float distancia = centro ? 0f : damageRadius * (i % 2 == 0 ? Random.Range(0.35f, 0.5f) : Random.Range(0.7f, 0.88f));
            float altura = spikeHeight * (centro ? 1f : Random.Range(0.55f, 0.85f));
            float raio = (centro ? 0.22f : 0.15f) * Mathf.Max(0.5f, damageRadius / 1.2f);

            Renderer espinho = Peca($"Espinho_{i + 1:00}", coneMesh, spikeMaterial, grupoEspinhos);
            Transform t = espinho.transform;
            Vector3 lugar = new Vector3(Mathf.Cos(angulo) * distancia, 0f, Mathf.Sin(angulo) * distancia);
            t.localPosition = lugar;
            Vector3 fora = lugar.sqrMagnitude > 0.0001f ? lugar.normalized : Vector3.forward;
            t.localRotation = Quaternion.AngleAxis(centro ? 0f : Random.Range(10f, 25f), Vector3.Cross(Vector3.up, fora)) *
                              Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            t.localScale = new Vector3(raio, altura, raio);
        }

        // Começam escondidos dentro do chão.
        grupoEspinhos.localPosition = Vector3.down * (spikeHeight + 0.1f);
        grupoEspinhos.gameObject.SetActive(false);

        // Luz acima do chão, apagada até o aviso começar. Sem sombra: são vários
        // espinhos ao mesmo tempo na Fase 2.
        GameObject luzObj = new GameObject("Luz_Espinhos");
        luzObj.transform.SetParent(visual, false);
        luzObj.transform.localPosition = Vector3.up * 1.2f;
        luz = luzObj.AddComponent<Light>();
        luz.type = LightType.Point;
        luz.color = lightColor;
        luz.range = lightRange;
        luz.intensity = 0f;
        luz.shadows = LightShadows.None;
    }

    private IEnumerator Avisar(float duracao)
    {
        for (float t = 0f; t < duracao; t += Time.deltaTime)
        {
            float k = t / duracao;
            float ritmo = Mathf.Lerp(3f, 12f, k);
            float brilho = 0.5f + 0.5f * Mathf.Sin(t * ritmo * Mathf.PI * 2f);
            Pintar(disco, new Color(0.9f, 0.08f, 0.05f, Mathf.Lerp(0.25f, 0.5f, brilho)), 1.5f + 2.5f * brilho);
            Pintar(anel, new Color(1f, 0.45f, 0.1f, 1f), 2f + 4f * brilho);
            // A luz pisca junto e fica mais forte perto da erupção.
            luz.intensity = warningLight * Mathf.Lerp(0.3f, 1f, k) * Mathf.Lerp(0.35f, 1f, brilho);
            // O anel fecha um pouco até a hora dos espinhos.
            float escala = damageRadius * Mathf.Lerp(1.15f, 1f, k);
            anel.transform.localScale = new Vector3(escala, 1f, escala);
            yield return null;
        }
    }

    private IEnumerator Brotar()
    {
        grupoEspinhos.gameObject.SetActive(true);
        Pintar(disco, new Color(0.3f, 0.02f, 0.02f, 0.45f), 0.5f);
        Pintar(anel, new Color(1f, 0.3f, 0.05f, 1f), 1f);

        // Sobe rápido.
        Vector3 escondido = Vector3.down * (spikeHeight + 0.1f);
        for (float t = 0f; t < riseTime; t += Time.deltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / riseTime, 3f);
            grupoEspinhos.localPosition = Vector3.Lerp(escondido, Vector3.zero, k);
            luz.intensity = burstLight * k;
            yield return null;
        }

        grupoEspinhos.localPosition = Vector3.zero;
        ApplyDamage();

        // De pé: o estouro de luz baixa até o brilho de espera.
        for (float t = 0f; t < holdTime; t += Time.deltaTime)
        {
            luz.intensity = Mathf.Lerp(burstLight, holdLight, t / holdTime);
            yield return null;
        }

        // Afunda e some.
        for (float t = 0f; t < sinkTime; t += Time.deltaTime)
        {
            float k = t / sinkTime;
            grupoEspinhos.localPosition = Vector3.Lerp(Vector3.zero, escondido, k * k);
            luz.intensity = holdLight * (1f - k);
            Pintar(disco, new Color(0.3f, 0.02f, 0.02f, 0.45f * (1f - k)), 0.5f * (1f - k));
            Pintar(anel, new Color(1f, 0.3f, 0.05f, 1f - k), 1f - k);
            yield return null;
        }

        Destroy(gameObject);
    }

    private void Pintar(Renderer alvo, Color cor, float emissao)
    {
        if (alvo == null)
        {
            return;
        }

        alvo.GetPropertyBlock(bloco);
        bloco.SetColor("_BaseColor", cor);
        bloco.SetColor("_Color", cor);
        bloco.SetColor("_EmissionColor", new Color(cor.r, cor.g, cor.b) * emissao);
        alvo.SetPropertyBlock(bloco);
    }

    private void ApplyDamage()
    {
        Collider[] hits = Physics.OverlapSphere(
            transform.position + Vector3.up * 0.5f,
            Mathf.Max(0f, damageRadius),
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide);
        HashSet<Health> damagedPlayers = new HashSet<Health>();

        foreach (Collider hit in hits)
        {
            if (!IsPlayer(hit.transform))
            {
                continue;
            }

            // A vida do Bip fica no filho Bip_Player, não na raiz que tem o colisor.
            Health targetHealth = hit.GetComponentInParent<Health>();
            if (targetHealth == null)
            {
                targetHealth = BipLocator.FindHealth(BipLocator.FindRoot(hit.transform));
            }

            if (targetHealth != null && damagedPlayers.Add(targetHealth))
            {
                targetHealth.TakeDamage(damage);
            }
        }
    }

    private bool IsPlayer(Transform target)
    {
        if (player != null && (target == player || target.IsChildOf(player)))
        {
            return true;
        }

        int playerLayer = LayerMask.NameToLayer("Player");
        for (Transform current = target; current != null; current = current.parent)
        {
            if (current.CompareTag("Player") ||
                (playerLayer >= 0 && current.gameObject.layer == playerLayer))
            {
                return true;
            }
        }

        return false;
    }

    private static Renderer Peca(string nome, Mesh malha, Material material, Transform pai)
    {
        GameObject obj = new GameObject(nome, typeof(MeshFilter), typeof(MeshRenderer));
        obj.transform.SetParent(pai, false);
        obj.GetComponent<MeshFilter>().sharedMesh = malha;
        MeshRenderer render = obj.GetComponent<MeshRenderer>();
        render.sharedMaterial = material;
        render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return render;
    }

    // Malhas e materiais compartilhados por todos os marcadores.
    private static void GarantirRecursos()
    {
        if (coneMesh == null)
        {
            coneMesh = CriarCone(8);
        }

        if (discMesh == null)
        {
            discMesh = CriarDisco(40, 0f);
        }

        if (ringMesh == null)
        {
            ringMesh = CriarDisco(40, 0.86f);
        }

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null)
        {
            lit = Shader.Find("Standard");
        }

        if (warningMaterial == null)
        {
            warningMaterial = new Material(lit) { name = "Espinho_Aviso (gerado)" };
            TornarTransparente(warningMaterial);
            Emissivo(warningMaterial, new Color(0.9f, 0.1f, 0.05f, 0.4f));
        }

        if (spikeMaterial == null)
        {
            spikeMaterial = new Material(lit) { name = "Espinho_Cristal (gerado)" };
            Emissivo(spikeMaterial, new Color(0.55f, 0.03f, 0.05f, 1f));
            spikeMaterial.SetColor("_EmissionColor", new Color(0.9f, 0.12f, 0.05f) * 1.2f);
            if (spikeMaterial.HasProperty("_Metallic"))
            {
                spikeMaterial.SetFloat("_Metallic", 0.6f);
            }

            if (spikeMaterial.HasProperty("_Smoothness"))
            {
                spikeMaterial.SetFloat("_Smoothness", 0.8f);
            }
        }
    }

    private static void Emissivo(Material m, Color cor)
    {
        if (m.HasProperty("_BaseColor"))
        {
            m.SetColor("_BaseColor", cor);
        }

        m.color = cor;
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetColor("_EmissionColor", new Color(cor.r, cor.g, cor.b) * 2f);
    }

    // URP Lit em modo transparente (o disco de aviso deixa ver o chão).
    private static void TornarTransparente(Material m)
    {
        if (m.HasProperty("_Surface"))
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
    }

    // Cone com base de raio 1 em y = 0 e ponta em y = 1 (escalado por espinho).
    private static Mesh CriarCone(int lados)
    {
        var vertices = new List<Vector3>();
        var triangulos = new List<int>();
        for (int i = 0; i < lados; i++)
        {
            float a0 = i * Mathf.PI * 2f / lados;
            float a1 = (i + 1) * Mathf.PI * 2f / lados;
            Vector3 b0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
            Vector3 b1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            int k = vertices.Count;
            vertices.Add(b0);
            vertices.Add(Vector3.up);
            vertices.Add(b1);
            triangulos.Add(k);
            triangulos.Add(k + 1);
            triangulos.Add(k + 2);
        }

        Mesh mesh = new Mesh { name = "Espinho_Cone" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangulos, 0);
        mesh.RecalculateNormals(); // faces chapadas: visual de cristal
        mesh.RecalculateBounds();
        return mesh;
    }

    // Disco (furo = 0) ou anel (furo = raio interno) de raio 1, virado para cima.
    private static Mesh CriarDisco(int lados, float furo)
    {
        var vertices = new List<Vector3>();
        var triangulos = new List<int>();
        for (int i = 0; i < lados; i++)
        {
            float a0 = i * Mathf.PI * 2f / lados;
            float a1 = (i + 1) * Mathf.PI * 2f / lados;
            Vector3 f0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
            Vector3 f1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            int k = vertices.Count;
            vertices.Add(f0 * furo);
            vertices.Add(f1);
            vertices.Add(f0);
            vertices.Add(f1 * furo);
            triangulos.Add(k);
            triangulos.Add(k + 1);
            triangulos.Add(k + 2);
            if (furo > 0f)
            {
                triangulos.Add(k);
                triangulos.Add(k + 3);
                triangulos.Add(k + 1);
            }
        }

        Mesh mesh = new Mesh { name = furo > 0f ? "Aviso_Anel" : "Aviso_Disco" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangulos, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
