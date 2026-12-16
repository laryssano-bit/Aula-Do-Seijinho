using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Menu: Bip_project/Greybox/Parede Cilíndrica na Forja Carmesim
// Contorna a Arena_Forja (cilindro) com uma parede circular uniforme: um anel
// de segmentos curtos, cada um virado para o centro, com a altura e o material
// das paredes do Pátio. Onde outro chão encosta na arena (a entrada vinda do
// corredor) o anel fica aberto. Remove as paredes retas em degraus que o
// fechamento da greybox tinha posto na borda da arena.
// Também é chamado pelo menu "Paredes Altas, Greybox Fechada e Teto".
public static class ForjaParedeCilindricaSetup
{
    private const string MenuPath = "Bip_project/Greybox/Parede Cilíndrica na Forja Carmesim";
    private const string ArenaName = "Arena_Forja";
    private const string RingName = "Parede_Cilindrica_Forja";
    private const string EdgeWallsName = "Paredes_Bordas";
    private const float SegmentLength = 0.8f;   // menor = mais redondo
    private const float PassageProbe = 0.6f;    // distância além da borda para achar a entrada
    private const float DefaultHeight = 6f;

    [MenuItem(MenuPath)]
    private static void Menu()
    {
        Scene cena = SceneManager.GetActiveScene();
        float altura = Mathf.Max(DefaultHeight, LabirintoSetup.AlturaDasParedesDoPatio(out Material material));

        Undo.SetCurrentGroupName("Parede cilíndrica da Forja");
        int grupo = Undo.GetCurrentGroup();
        var relatorio = new StringBuilder();
        if (!Criar(cena, altura, material, relatorio))
        {
            EditorUtility.DisplayDialog("Forja Carmesim", relatorio.ToString(), "OK");
            return;
        }

        RemoverDegrausDaArena(relatorio);
        Physics.SyncTransforms();
        LabirintoSetup.RefazerNavMesh(cena, relatorio);
        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        Debug.Log(relatorio + "Salve a cena (Ctrl+S).");
        EditorUtility.DisplayDialog("Forja Carmesim", relatorio + "\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // Cria (ou recria) o anel. Devolve false se a arena não existir.
    // alturaDaPassagem > 0: sobre a entrada fica uma verga (de alturaDaPassagem
    // até altura), para o vão não ficar aberto acima do teto do corredor.
    internal static bool Criar(Scene cena, float altura, Material material, StringBuilder relatorio,
        float alturaDaPassagem = 0f)
    {
        GameObject arena = LabirintoSetup.Encontrar(ArenaName);
        if (arena == null || !LabirintoSetup.Medir(arena, out Bounds b))
        {
            relatorio.AppendLine($"Não encontrei a {ArenaName}: parede cilíndrica não criada.");
            return false;
        }

        GameObject antigo = LabirintoSetup.Encontrar(RingName);
        if (antigo != null)
        {
            Undo.DestroyObjectImmediate(antigo);
        }

        Physics.SyncTransforms();
        Vector3 centro = new Vector3(b.center.x, b.max.y, b.center.z);
        float raio = Mathf.Min(b.extents.x, b.extents.z);
        float espessura = LabirintoSetup.Espessura;
        float raioDaParede = raio + espessura * 0.5f;
        int segmentos = Mathf.Max(24, Mathf.CeilToInt(2f * Mathf.PI * raioDaParede / SegmentLength));
        float passo = 360f / segmentos;
        // Um pouco mais comprido que o arco, para não abrir fresta entre segmentos.
        float comprimento = 2f * raioDaParede * Mathf.Tan(Mathf.Deg2Rad * passo * 0.5f) + 0.05f;

        GameObject anel = new GameObject(RingName);
        SceneManager.MoveGameObjectToScene(anel, cena);
        Undo.RegisterCreatedObjectUndo(anel, "Criar parede cilíndrica");

        int criados = 0, abertos = 0;
        for (int i = 0; i < segmentos; i++)
        {
            float angulo = i * passo;
            Vector3 radial = Quaternion.Euler(0f, angulo, 0f) * Vector3.forward;
            if (EhPassagem(centro + radial * (raio + PassageProbe), arena))
            {
                abertos++;
                float alturaDaVerga = altura - alturaDaPassagem;
                if (alturaDaPassagem > 0f && alturaDaVerga > 0.05f)
                {
                    Vector3 posVerga = centro + radial * raioDaParede + Vector3.up * (alturaDaPassagem + alturaDaVerga * 0.5f);
                    GameObject verga = LabirintoSetup.Cubo($"Verga_{i:000}", anel.transform, posVerga,
                        new Vector3(comprimento, alturaDaVerga, espessura), material, false);
                    verga.transform.rotation = Quaternion.LookRotation(radial, Vector3.up);
                }

                continue;
            }

            Vector3 pos = centro + radial * raioDaParede + Vector3.up * (altura * 0.5f);
            GameObject seg = LabirintoSetup.Cubo($"Segmento_{i:000}", anel.transform, pos,
                new Vector3(comprimento, altura, espessura), material, true);
            seg.transform.rotation = Quaternion.LookRotation(radial, Vector3.up);
            criados++;
        }

        float vao = abertos * comprimento;
        relatorio.AppendLine($"Forja Carmesim: parede cilíndrica com {criados} segmentos (raio {raio:F1} m, " +
                             $"{altura:F1} m de altura)" + (abertos > 0 ? $", entrada aberta de ~{vao:F1} m." : "."));
        return true;
    }

    // Há outro chão logo além da borda (corredor/labirinto)? Então é a entrada.
    private static bool EhPassagem(Vector3 ponto, GameObject arena)
    {
        Vector3 origem = ponto + Vector3.up * 5f;
        foreach (RaycastHit h in Physics.RaycastAll(origem, Vector3.down, 15f, ~0, QueryTriggerInteraction.Ignore))
        {
            GameObject go = h.collider.gameObject;
            if (go != arena && go.name.StartsWith("Chao"))
            {
                return true;
            }
        }

        return false;
    }

    // Tira as paredes retas (em degraus) do fechamento da greybox que ficaram
    // na borda da arena, agora substituídas pelo anel.
    internal static void RemoverDegrausDaArena(StringBuilder relatorio)
    {
        GameObject arena = LabirintoSetup.Encontrar(ArenaName);
        GameObject bordas = LabirintoSetup.Encontrar(EdgeWallsName);
        if (arena == null || bordas == null || !LabirintoSetup.Medir(arena, out Bounds b))
        {
            return;
        }

        float raio = Mathf.Min(b.extents.x, b.extents.z);
        Vector2 centro = new Vector2(b.center.x, b.center.z);
        int removidos = 0;
        for (int i = bordas.transform.childCount - 1; i >= 0; i--)
        {
            Transform t = bordas.transform.GetChild(i);
            Renderer r = t.GetComponent<Renderer>();
            if (r == null)
            {
                continue;
            }

            Bounds rb = r.bounds;
            float distancia = Vector2.Distance(new Vector2(rb.center.x, rb.center.z), centro);
            bool naFaixaDaBorda = distancia > raio - 0.5f && distancia < raio + 2f;
            bool curto = Mathf.Max(rb.size.x, rb.size.z) < raio * 0.5f;
            if (naFaixaDaBorda && curto)
            {
                Undo.DestroyObjectImmediate(t.gameObject);
                removidos++;
            }
        }

        if (removidos > 0)
        {
            relatorio.AppendLine($"{removidos} parede(s) em degraus da borda da arena removida(s).");
        }
    }
}
