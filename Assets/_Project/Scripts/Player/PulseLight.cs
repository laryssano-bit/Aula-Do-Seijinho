using UnityEngine;

// Luz de um disparo (Pulso de Luz do Bip e pulso vermelho das Sentinelas): nasce com um clarão, acompanha o projétil
// iluminando o caminho e, no impacto, dá um estouro que se apaga aos poucos.
// Fica num objeto separado para continuar acesa depois que o projétil some.
// Criada pelo projétil, que também guarda os valores ajustáveis.
public class PulseLight : MonoBehaviour
{
    // No impacto a luz recua um pouco, para iluminar a superfície atingida.
    private const float RecuoNoImpacto = 0.5f;

    private Transform pulso;
    private Light luz;
    private Vector3 direcao;
    private float intensidade;
    private float clarao;
    private float duracaoDoClarao;
    private float estouro;
    private float duracaoDoEstouro;
    private float tempo;
    private bool impactou;

    public static void Criar(LightPulse pulso)
    {
        Criar(pulso.transform, pulso.lightColor, pulso.lightIntensity, pulso.lightRange,
            pulso.muzzleFlash, pulso.muzzleFlashTime, pulso.impactFlash, pulso.impactFadeTime);
    }

    public static void Criar(Transform projetil, Color cor, float intensidade, float alcance,
        float clarao, float duracaoDoClarao, float estouro, float duracaoDoEstouro)
    {
        GameObject go = new GameObject("Luz_Pulso");
        go.transform.position = projetil.position;

        PulseLight efeito = go.AddComponent<PulseLight>();
        efeito.pulso = projetil;
        efeito.direcao = projetil.forward;
        efeito.intensidade = intensidade;
        efeito.clarao = clarao;
        efeito.duracaoDoClarao = Mathf.Max(0.01f, duracaoDoClarao);
        efeito.estouro = estouro;
        efeito.duracaoDoEstouro = Mathf.Max(0.01f, duracaoDoEstouro);

        efeito.luz = go.AddComponent<Light>();
        efeito.luz.type = LightType.Point;
        efeito.luz.color = cor;
        efeito.luz.range = alcance;
        efeito.luz.intensity = intensidade * clarao;
        efeito.luz.shadows = LightShadows.None; // barata, para vários disparos seguidos
    }

    private void LateUpdate()
    {
        tempo += Time.deltaTime;

        if (pulso != null)
        {
            Vector3 passo = pulso.position - transform.position;
            if (passo.sqrMagnitude > 0.0001f)
            {
                direcao = passo.normalized;
            }

            transform.position = pulso.position;
            luz.intensity = intensidade * Mathf.Lerp(clarao, 1f, tempo / duracaoDoClarao);
            return;
        }

        // O projétil sumiu: estouro de luz e depois apaga.
        if (!impactou)
        {
            impactou = true;
            tempo = 0f;
            transform.position -= direcao * RecuoNoImpacto;
        }

        luz.intensity = intensidade * estouro * Mathf.Clamp01(1f - tempo / duracaoDoEstouro);
        if (tempo >= duracaoDoEstouro)
        {
            Destroy(gameObject);
        }
    }
}
