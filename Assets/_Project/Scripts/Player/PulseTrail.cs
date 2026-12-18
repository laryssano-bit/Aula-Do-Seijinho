using System.Collections.Generic;
using UnityEngine;

// Rastro de luz do Pulso carregado: uma faixa brilhante atrás do projétil e
// pequenas luzes deixadas no caminho, que iluminam o chão e se apagam.
// Fica num objeto separado para terminar de sumir depois do impacto.
public class PulseTrail : MonoBehaviour
{
    private const float Duracao = 0.45f;          // tempo da faixa e de cada luz
    private const float DistanciaEntreLuzes = 2.5f;
    private const float BrilhoDasLuzes = 0.45f;   // em relação à luz do pulso
    private const float AlcanceDasLuzes = 5f;

    private static Material material;

    private class LuzDoRastro
    {
        public Light Luz;
        public float Nasceu;
    }

    private readonly List<LuzDoRastro> luzes = new List<LuzDoRastro>();
    private Transform projetil;
    private Color cor;
    private float intensidade;
    private Vector3 ultimaLuz;
    private float acabouEm = -1f;

    public static void Criar(Transform projetil, Color cor, float intensidade)
    {
        GameObject go = new GameObject("Rastro_Pulso");
        go.transform.position = projetil.position;
        PulseTrail rastro = go.AddComponent<PulseTrail>();
        rastro.projetil = projetil;
        rastro.cor = cor;
        rastro.intensidade = intensidade * BrilhoDasLuzes;
        rastro.ultimaLuz = projetil.position;

        // Faixa larga na cor do Pulso e miolo branco mais fino.
        float largura = projetil.lossyScale.x;
        CriarFaixa(go, largura * 0.9f, new Color(cor.r, cor.g, cor.b, 0.5f), 0);
        GameObject miolo = new GameObject("Miolo");
        miolo.transform.SetParent(go.transform, false);
        CriarFaixa(miolo, largura * 0.35f, new Color(0.9f, 1f, 1f, 0.9f), 1);
    }

    private static void CriarFaixa(GameObject go, float largura, Color cor, int ordem)
    {
        if (material == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                return; // sem a faixa; as luzes continuam
            }

            material = new Material(shader) { name = "Rastro_Pulso (gerado)" };
        }

        TrailRenderer faixa = go.AddComponent<TrailRenderer>();
        faixa.sharedMaterial = material;
        faixa.time = Duracao;
        faixa.startWidth = largura;
        faixa.endWidth = 0f;
        faixa.startColor = cor;
        faixa.endColor = new Color(cor.r, cor.g, cor.b, 0f);
        faixa.sortingOrder = ordem;
        faixa.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void LateUpdate()
    {
        if (projetil != null)
        {
            transform.position = projetil.position;
            if (Vector3.Distance(transform.position, ultimaLuz) >= DistanciaEntreLuzes)
            {
                ultimaLuz = transform.position;
                DeixarLuz();
            }
        }
        else if (acabouEm < 0f)
        {
            acabouEm = Time.time;
        }

        for (int i = luzes.Count - 1; i >= 0; i--)
        {
            float resta = 1f - (Time.time - luzes[i].Nasceu) / Duracao;
            if (resta <= 0f)
            {
                Destroy(luzes[i].Luz.gameObject);
                luzes.RemoveAt(i);
                continue;
            }

            luzes[i].Luz.intensity = intensidade * resta;
        }

        if (acabouEm >= 0f && Time.time - acabouEm > Duracao)
        {
            Destroy(gameObject);
        }
    }

    private void DeixarLuz()
    {
        Light luz = new GameObject("Luz_Rastro").AddComponent<Light>();
        luz.transform.position = transform.position;
        luz.type = LightType.Point;
        luz.color = cor;
        luz.range = AlcanceDasLuzes;
        luz.intensity = intensidade;
        luz.shadows = LightShadows.None;
        luzes.Add(new LuzDoRastro { Luz = luz, Nasceu = Time.time });
    }

    private void OnDestroy()
    {
        foreach (LuzDoRastro l in luzes)
        {
            if (l.Luz != null)
            {
                Destroy(l.Luz.gameObject);
            }
        }
    }
}
