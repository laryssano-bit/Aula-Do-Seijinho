using UnityEngine;
using UnityEngine.SceneManagement;

// Tranca a Forja Carmesim quando a luta com o Imperador Rubro começa, para o
// Bip não voltar ao corredor / labirinto:
//  - assim que o chefe acorda, uma parede invisível sobe logo atrás da entrada
//    (do lado do corredor), sem encostar no Bip, que já está dentro da arena;
//  - quando o Bip se afasta da entrada, o portão do corredor sobe de novo e
//    fica trancado.
// Com o chefe derrotado tudo volta a abrir. Instala-se sozinho em todo chefe.
public class BossArenaLock : MonoBehaviour
{
    [Tooltip("Distância (m) do portão, para o lado do corredor, onde fica a parede invisível.")]
    public float barrierOffset = 1.25f;
    [Tooltip("Distância (m) que o Bip precisa estar para dentro da arena para o portão fechar.")]
    public float gateCloseDistance = 2.5f;
    public float barrierWidth = 14f;
    public float barrierHeight = 8f;

    private BossController boss;
    private PatioGate portao;
    private Vector3 entrada;       // ponto da entrada da arena (no chão)
    private Vector3 paraDentro;    // direção horizontal do corredor para a arena
    private GameObject barreira;
    private bool travado;
    private bool liberado;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        foreach (BossController chefe in FindObjectsByType<BossController>(FindObjectsInactive.Exclude))
        {
            if (chefe.GetComponent<BossArenaLock>() == null)
            {
                chefe.gameObject.AddComponent<BossArenaLock>();
            }
        }
    }

    private void Awake()
    {
        boss = GetComponent<BossController>();
    }

    private void Update()
    {
        if (boss == null || liberado)
        {
            return;
        }

        bool chefeMorto = boss.health != null && boss.health.Current <= 0;
        if (travado && chefeMorto)
        {
            Liberar();
            return;
        }

        if (!travado)
        {
            if (boss.wakeUp && boss.PlayerInArena && !chefeMorto)
            {
                Travar();
            }
            return;
        }

        // O portão só sobe com o Bip longe dele, para a grade não prendê-lo.
        if (portao != null && !portao.IsLocked)
        {
            Transform bip = BipLocator.FindRoot();
            if (bip != null && Vector3.Dot(bip.position - entrada, paraDentro) >= gateCloseDistance)
            {
                portao.Trancar();
                Debug.Log("Forja Carmesim: o portão do corredor se fechou atrás do Bip.", this);
            }
        }
    }

    private void Travar()
    {
        travado = true;
        Transform bip = BipLocator.FindRoot();
        Vector3 centroArena = boss.transform.position;
        Collider arena = boss.arena;
        if (arena != null)
        {
            centroArena = arena.bounds.center;
        }

        portao = EncontrarPortao(centroArena);
        if (portao != null)
        {
            entrada = portao.transform.position;
        }
        else if (bip != null)
        {
            entrada = bip.position;
        }
        else
        {
            entrada = centroArena;
        }

        paraDentro = centroArena - entrada;
        paraDentro.y = 0f;
        if (paraDentro.sqrMagnitude < 0.0001f)
        {
            paraDentro = bip != null ? bip.forward : Vector3.forward;
            paraDentro.y = 0f;
        }
        paraDentro.Normalize();

        // Sem portão: a parede fica logo atrás de onde o Bip entrou.
        if (portao == null && bip != null)
        {
            entrada = bip.position - paraDentro * 0.5f;
        }

        CriarBarreira(bip);
        Debug.Log("Forja Carmesim trancada: a luta com o Imperador Rubro começou.", this);
    }

    // Portão de chave mais próximo da arena (o do corredor antes da Forja).
    private static PatioGate EncontrarPortao(Vector3 centroArena)
    {
        PatioGate melhor = null;
        float melhorDist = float.MaxValue;
        foreach (PatioGate p in FindObjectsByType<PatioGate>(FindObjectsInactive.Exclude))
        {
            if (p.requisito != PatioGate.Requisito.ChaveDoLabirinto)
            {
                continue;
            }

            float d = Vector3.Distance(p.transform.position, centroArena);
            if (d < melhorDist)
            {
                melhorDist = d;
                melhor = p;
            }
        }

        return melhor;
    }

    private void CriarBarreira(Transform bip)
    {
        float chao = entrada.y;
        if (bip != null)
        {
            chao = Mathf.Min(chao, bip.position.y);
        }

        Vector3 centro = entrada - paraDentro * (barrierOffset + 0.25f);
        centro.y = chao + barrierHeight * 0.5f - 0.5f;

        barreira = new GameObject("Barreira_Forja_Luta");
        barreira.layer = 2; // Ignore Raycast: câmera e tiros passam
        barreira.transform.SetPositionAndRotation(centro, Quaternion.LookRotation(paraDentro, Vector3.up));
        BoxCollider caixa = barreira.AddComponent<BoxCollider>();
        caixa.size = new Vector3(barrierWidth, barrierHeight, 0.5f);
    }

    private void Liberar()
    {
        liberado = true;
        if (barreira != null)
        {
            Destroy(barreira);
        }

        if (portao != null)
        {
            portao.Destrancar();
        }

        Debug.Log("Imperador Rubro derrotado: a Forja Carmesim foi destrancada.", this);
    }

    private void OnDestroy()
    {
        if (barreira != null)
        {
            Destroy(barreira);
        }
    }
}
