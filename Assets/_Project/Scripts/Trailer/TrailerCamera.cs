using UnityEngine;

// Câmera de cinema do modo trailer. Roda depois de todas as câmeras do jogo
// (PlayerCameraFollow usa 500); com Plano vazio, não mexe em nada.
[DefaultExecutionOrder(1000)]
public class TrailerCamera : MonoBehaviour
{
    // Onde a câmera fica e para onde olha.
    public struct Enquadramento
    {
        public Vector3 posicao;
        public Vector3 foco;

        public Enquadramento(Vector3 posicao, Vector3 foco)
        {
            this.posicao = posicao;
            this.foco = foco;
        }
    }

    [Header("Movimento")]
    [Tooltip("Quanto maior, mais rápido a câmera alcança o enquadramento.")]
    public float suavizar = 5f;
    [Tooltip("Aproxima a câmera quando uma parede fica entre ela e o foco.")]
    public bool evitarParedes = true;
    public float raioDeColisao = 0.25f;

    public System.Func<Enquadramento> Plano { get; set; }

    private Vector3 posicao;
    private Vector3 foco;
    private bool temAnterior;
    private int mascara;

    private void Awake()
    {
        mascara = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player", "Enemy", "Ignore Raycast");
    }

    // Próximo quadro vai direto para o enquadramento (corte seco).
    public void Cortar()
    {
        temAnterior = false;
    }

    private void LateUpdate()
    {
        if (Plano == null)
        {
            temAnterior = false;
            return;
        }

        Enquadramento alvo = Plano();
        if (evitarParedes)
        {
            alvo.posicao = Livre(alvo.foco, alvo.posicao);
        }

        if (!temAnterior)
        {
            posicao = alvo.posicao;
            foco = alvo.foco;
            temAnterior = true;
        }
        else
        {
            float k = 1f - Mathf.Exp(-suavizar * Time.deltaTime);
            posicao = Vector3.Lerp(posicao, alvo.posicao, k);
            foco = Vector3.Lerp(foco, alvo.foco, k);
        }

        Vector3 olhar = foco - posicao;
        if (olhar.sqrMagnitude > 0.0001f)
        {
            transform.SetPositionAndRotation(posicao, Quaternion.LookRotation(olhar, Vector3.up));
        }
    }

    private Vector3 Livre(Vector3 de, Vector3 para)
    {
        Vector3 d = para - de;
        float distancia = d.magnitude;
        if (distancia < 0.01f)
        {
            return para;
        }

        if (Physics.SphereCast(de, raioDeColisao, d / distancia, out RaycastHit hit, distancia, mascara,
                QueryTriggerInteraction.Ignore))
        {
            return de + d / distancia * Mathf.Max(0.5f, hit.distance - 0.1f);
        }

        return para;
    }
}
