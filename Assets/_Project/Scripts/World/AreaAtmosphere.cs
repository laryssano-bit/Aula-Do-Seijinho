using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Clima de cada área do mapa, aplicado enquanto o Bip está sobre o chão dela:
//  - Vila (Chao_Vila) e o corredor até o Pátio (Chao_Corredor): nebulosa e
//    fria, mas clara o bastante para explorar;
//  - Pátio das Sentinelas (Chao_Patio): obscuro e avermelhado, mas claro o
//    bastante para enxergar as Sentinelas;
//  - Labirinto (Chao_Labirinto), o trecho do portão (Chao_Portao) e o corredor
//    até a Forja (Chao_Corredor_Forja): o mesmo tom do Pátio, só que mais
//    sombrio e fechado;
//  - Forja Carmesim (Arena_Forja): sombria e bem vermelha, com neblina leve
//    para o Imperador Rubro aparecer de longe.
// Cada área tem neblina, luz (sol e ambiente) e um filtro de pós-processamento
// (URP). Ao trocar de área o clima muda aos poucos; fora delas volta ao normal.
// Um único componente controla todas as áreas para que não disputem a neblina
// e a luz. Instala-se sozinho em toda cena com o Bip e alguma das áreas.
public class AreaAtmosphere : MonoBehaviour
{
    private const int VolumePriority = 50; // acima do Global Volume da cena

    [Serializable]
    public class Clima
    {
        public string floorName;
        [Tooltip("Outros chãos que usam este mesmo clima (ex.: um corredor).")]
        public string[] extraFloors = new string[0];
        [Tooltip("Folga (m) além da borda do chão que ainda conta como a área.")]
        public float margin = 1f;

        [Header("Neblina")]
        public Color fogColor;
        [Tooltip("Densidade da neblina exponencial (Exp2).")]
        public float fogDensity;

        [Header("Luz")]
        [Range(0f, 1.5f)] public float sunIntensityScale = 1f;
        [Range(0f, 1.5f)] public float ambientScale = 1f;
        public Color sunTint = Color.white;

        [Header("Filtro")]
        public float postExposure;
        [Range(-100f, 100f)] public float saturation;
        [Range(-100f, 100f)] public float contrast;
        public Color colorFilter = Color.white;
        [Range(0f, 1f)] public float vignetteIntensity;
        public Color vignetteColor = Color.black;
        [Range(0f, 1f)] public float filmGrainIntensity;

        [NonSerialized] public readonly List<Bounds> areas = new List<Bounds>();
        [NonSerialized] public float peso;
        [NonSerialized] public Volume volume;
        [NonSerialized] public VolumeProfile perfil;
    }

    [Tooltip("Segundos para o clima de uma área entrar ou sair por completo.")]
    public float blendTime = 2f;

    [Header("Postes da Vila")]
    [Tooltip("Multiplica o brilho das luzes dos postes (1 = como está na cena).")]
    public float lampIntensityScale = 3f;
    [Tooltip("Multiplica o alcance das luzes dos postes (1 = como está na cena).")]
    public float lampRangeScale = 1.4f;

    public Clima[] climas =
    {
        new Clima
        {
            floorName = "Chao_Vila",
            extraFloors = new[] { "Chao_Corredor" }, // corredor Vila -> Pátio
            fogColor = new Color(0.3f, 0.32f, 0.37f), fogDensity = 0.032f, // some quase tudo a ~55 m
            sunIntensityScale = 0.75f, ambientScale = 0.9f, sunTint = new Color(0.75f, 0.8f, 0.95f),
            postExposure = 0f, saturation = -30f, contrast = 8f, colorFilter = new Color(0.88f, 0.93f, 1f),
            vignetteIntensity = 0.25f, filmGrainIntensity = 0.2f,
        },
        new Clima
        {
            floorName = "Chao_Patio",
            // Neblina leve e avermelhada: dá clima sem esconder as Sentinelas.
            fogColor = new Color(0.3f, 0.12f, 0.1f), fogDensity = 0.022f,
            sunIntensityScale = 0.7f, ambientScale = 0.8f, sunTint = new Color(1f, 0.68f, 0.58f),
            postExposure = -0.2f, saturation = -12f, contrast = 12f, colorFilter = new Color(1f, 0.8f, 0.74f),
            vignetteIntensity = 0.3f, vignetteColor = new Color(0.22f, 0.02f, 0.02f), filmGrainIntensity = 0.15f,
        },
        new Clima
        {
            floorName = "Chao_Labirinto",
            // Trecho do portão (antes do labirinto) e corredor até a Forja (depois).
            extraFloors = new[] { "Chao_Portao", "Chao_Corredor_Forja" },
            // Tom do Pátio, mais escuro; a chave não brilha, então ainda precisa dar para vê-la.
            fogColor = new Color(0.17f, 0.065f, 0.055f), fogDensity = 0.04f,
            sunIntensityScale = 0.5f, ambientScale = 0.6f, sunTint = new Color(1f, 0.62f, 0.52f),
            postExposure = -0.5f, saturation = -20f, contrast = 14f, colorFilter = new Color(1f, 0.77f, 0.7f),
            vignetteIntensity = 0.4f, vignetteColor = new Color(0.14f, 0.01f, 0.01f), filmGrainIntensity = 0.22f,
        },
        new Clima
        {
            floorName = "Arena_Forja",
            // A arena tem ~80 m: neblina fina, para ver o chefe da entrada. O filtro
            // não zera verde e azul, para o Pulso (ciano) e os avisos dos espinhos
            // continuarem fáceis de distinguir.
            fogColor = new Color(0.24f, 0.035f, 0.03f), fogDensity = 0.014f,
            sunIntensityScale = 0.55f, ambientScale = 0.6f, sunTint = new Color(1f, 0.45f, 0.36f),
            postExposure = -0.35f, saturation = -5f, contrast = 16f, colorFilter = new Color(1f, 0.66f, 0.6f),
            vignetteIntensity = 0.38f, vignetteColor = new Color(0.2f, 0f, 0f), filmGrainIntensity = 0.18f,
        },
    };

    private Transform bip;
    private Light sol;

    // Valores originais da cena, para voltar fora das áreas.
    private bool fogOriginal;
    private Color fogColorOriginal;
    private float fogDensityOriginal;
    private FogMode fogModeOriginal;
    private Color ambienteOriginal;
    private float ambienteIntensidadeOriginal;
    private float solIntensidadeOriginal;
    private Color solCorOriginal;
    private bool guardouOriginais;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        bool temArea = GameObject.Find("Chao_Vila") != null || GameObject.Find("Chao_Patio") != null;
        if (!temArea || BipLocator.FindRoot() == null || FindAnyObjectByType<AreaAtmosphere>() != null)
        {
            return;
        }

        new GameObject("Clima_Areas").AddComponent<AreaAtmosphere>();
    }

    private void Start()
    {
        bip = BipLocator.FindRoot();
        sol = EncontrarSol();
        GuardarOriginais();
        LigarPosProcessamento();
        ClarearPostes();

        bool algumaArea = false;
        foreach (Clima c in climas)
        {
            AdicionarChao(c, c.floorName);
            foreach (string extra in c.extraFloors)
            {
                AdicionarChao(c, extra);
            }

            if (c.areas.Count == 0)
            {
                continue;
            }

            algumaArea = true;
            CriarFiltro(c);
            // Começando dentro de uma área, o clima já aparece pronto.
            c.peso = BipDentro(c) ? 1f : 0f;
        }

        if (!algumaArea)
        {
            enabled = false;
            return;
        }

        Aplicar();
    }

    private void Update()
    {
        if (bip == null)
        {
            bip = BipLocator.FindRoot();
        }

        // Só uma área por vez: a primeira que contém o Bip.
        Clima atual = null;
        foreach (Clima c in climas)
        {
            if (c.volume != null && BipDentro(c))
            {
                atual = c;
                break;
            }
        }

        bool mudou = false;
        float passo = Time.unscaledDeltaTime / Mathf.Max(0.01f, blendTime);
        foreach (Clima c in climas)
        {
            float alvo = c == atual ? 1f : 0f;
            if (!Mathf.Approximately(c.peso, alvo))
            {
                c.peso = Mathf.MoveTowards(c.peso, alvo, passo);
                mudou = true;
            }
        }

        if (mudou)
        {
            Aplicar();
        }
    }

    private bool BipDentro(Clima c)
    {
        if (bip == null)
        {
            return false;
        }

        Vector3 p = bip.position;
        foreach (Bounds a in c.areas)
        {
            if (p.x >= a.min.x && p.x <= a.max.x && p.z >= a.min.z && p.z <= a.max.z)
            {
                return true;
            }
        }

        return false;
    }

    private static void AdicionarChao(Clima c, string nome)
    {
        GameObject chao = GameObject.Find(nome);
        Renderer r = chao != null ? chao.GetComponent<Renderer>() : null;
        if (r == null)
        {
            return;
        }

        Bounds area = r.bounds;
        area.Expand(new Vector3(c.margin * 2f, 0f, c.margin * 2f));
        c.areas.Add(area);
    }

    // Deixa os postes da Vila mais fortes só durante o jogo (a cena não muda).
    private void ClarearPostes()
    {
        GameObject decoracao = GameObject.Find("Decoracao_Vila");
        if (decoracao == null)
        {
            return;
        }

        foreach (Light luz in decoracao.GetComponentsInChildren<Light>())
        {
            luz.intensity *= lampIntensityScale;
            luz.range *= lampRangeScale;
        }
    }

    // Mistura os valores originais com os das áreas, cada uma pelo seu peso.
    private void Aplicar()
    {
        float total = 0f;
        Color fogCor = Color.clear, ambiente = Color.clear, solCor = Color.clear;
        float densidade = 0f, ambienteIntensidade = 0f, solIntensidade = 0f;

        foreach (Clima c in climas)
        {
            float t = Mathf.SmoothStep(0f, 1f, c.peso);
            if (c.volume != null)
            {
                c.volume.weight = t;
            }

            total += t;
            fogCor += c.fogColor * t;
            densidade += c.fogDensity * t;
            ambiente += ambienteOriginal * c.ambientScale * t;
            ambienteIntensidade += ambienteIntensidadeOriginal * c.ambientScale * t;
            solCor += solCorOriginal * c.sunTint * t;
            solIntensidade += solIntensidadeOriginal * c.sunIntensityScale * t;
        }

        total = Mathf.Min(1f, total);
        float resto = 1f - total;

        // Neblina: liga só enquanto algum clima está ativo (ou se a cena já tinha).
        RenderSettings.fog = fogOriginal || total > 0f;
        RenderSettings.fogMode = total > 0f ? FogMode.ExponentialSquared : fogModeOriginal;
        RenderSettings.fogColor = fogColorOriginal * resto + fogCor;
        RenderSettings.fogDensity = (fogOriginal ? fogDensityOriginal : 0f) * resto + densidade;
        RenderSettings.ambientLight = ambienteOriginal * resto + ambiente;
        RenderSettings.ambientIntensity = ambienteIntensidadeOriginal * resto + ambienteIntensidade;

        if (sol != null)
        {
            sol.intensity = solIntensidadeOriginal * resto + solIntensidade;
            sol.color = solCorOriginal * resto + solCor;
        }
    }

    private void GuardarOriginais()
    {
        guardouOriginais = true;
        fogOriginal = RenderSettings.fog;
        fogColorOriginal = RenderSettings.fogColor;
        fogDensityOriginal = RenderSettings.fogDensity;
        fogModeOriginal = RenderSettings.fogMode;
        ambienteOriginal = RenderSettings.ambientLight;
        ambienteIntensidadeOriginal = RenderSettings.ambientIntensity;
        if (sol != null)
        {
            solIntensidadeOriginal = sol.intensity;
            solCorOriginal = sol.color;
        }
    }

    private void Restaurar()
    {
        if (!guardouOriginais)
        {
            return;
        }

        RenderSettings.fog = fogOriginal;
        RenderSettings.fogMode = fogModeOriginal;
        RenderSettings.fogColor = fogColorOriginal;
        RenderSettings.fogDensity = fogDensityOriginal;
        RenderSettings.ambientLight = ambienteOriginal;
        RenderSettings.ambientIntensity = ambienteIntensidadeOriginal;
        if (sol != null)
        {
            sol.intensity = solIntensidadeOriginal;
            sol.color = solCorOriginal;
        }
    }

    // Um Volume global por área, com peso controlado pela presença do Bip.
    private void CriarFiltro(Clima c)
    {
        c.perfil = ScriptableObject.CreateInstance<VolumeProfile>();

        ColorAdjustments cor = c.perfil.Add<ColorAdjustments>(true);
        cor.postExposure.value = c.postExposure;
        cor.saturation.value = c.saturation;
        cor.contrast.value = c.contrast;
        cor.colorFilter.value = c.colorFilter;

        Vignette vinheta = c.perfil.Add<Vignette>(true);
        vinheta.intensity.value = c.vignetteIntensity;
        vinheta.smoothness.value = 0.5f;
        vinheta.color.value = c.vignetteColor;

        FilmGrain granulado = c.perfil.Add<FilmGrain>(true);
        granulado.type.value = FilmGrainLookup.Medium1;
        granulado.intensity.value = c.filmGrainIntensity;

        GameObject go = new GameObject("Filtro_" + c.floorName);
        go.transform.SetParent(transform, false);
        c.volume = go.AddComponent<Volume>();
        c.volume.isGlobal = true;
        c.volume.priority = VolumePriority;
        c.volume.sharedProfile = c.perfil;
        c.volume.weight = 0f;
    }

    // O filtro só aparece se a câmera tiver pós-processamento ligado.
    private static void LigarPosProcessamento()
    {
        Camera cam = Camera.main;
        UniversalAdditionalCameraData dados = cam != null ? cam.GetUniversalAdditionalCameraData() : null;
        if (dados != null)
        {
            dados.renderPostProcessing = true;
        }
    }

    private static Light EncontrarSol()
    {
        if (RenderSettings.sun != null)
        {
            return RenderSettings.sun;
        }

        foreach (Light luz in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
        {
            if (luz.type == LightType.Directional)
            {
                return luz;
            }
        }

        return null;
    }

    private void OnDestroy()
    {
        Restaurar();
        foreach (Clima c in climas)
        {
            if (c.perfil != null)
            {
                Destroy(c.perfil);
            }
        }
    }
}
