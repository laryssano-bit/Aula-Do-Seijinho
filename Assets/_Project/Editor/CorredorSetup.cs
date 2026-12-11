using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Corredor curto entre a saída do labirinto e a Forja Carmesim, terminando em
// um segundo portão que abre com a MESMA chave do labirinto.
// Menu: Bip_project/Labirinto/Adicionar Corredor e Portão antes da Forja
// - Empurra a Forja para o norte no comprimento do corredor.
// - Corredor: piso como o Chao_Portao e paredes laterais com a altura das
//   paredes do Pátio, na largura da saída do labirinto.
// - Portão no fim (PatioGate, requisito ChaveDoLabirinto).
// - Estende o Piso_Seguranca e refaz o NavMesh. Pode ser desfeito com Ctrl+Z.
public static class CorredorSetup
{
    private const string CorridorName = "Corredor_Forja";
    private const string ArenaName = "Arena_Forja";
    private const string MazeGateName = "Portao_Labirinto";
    private const float Comprimento = 8f;

    [MenuItem("Bip_project/Labirinto/Adicionar Corredor e Portão antes da Forja")]
    private static void Criar()
    {
        Scene cena = SceneManager.GetActiveScene();
        if (LabirintoSetup.Encontrar(CorridorName) != null)
        {
            EditorUtility.DisplayDialog("Corredor", "O corredor com portão já existe na cena.", "OK");
            return;
        }

        GameObject labirinto = LabirintoSetup.Encontrar(LabirintoSetup.MazeName);
        GameObject portaoLabirinto = LabirintoSetup.Encontrar(MazeGateName);
        GameObject arena = LabirintoSetup.Encontrar(ArenaName);
        if (labirinto == null || portaoLabirinto == null || arena == null ||
            !LabirintoSetup.Medir(arena, out Bounds bArena))
        {
            EditorUtility.DisplayDialog("Corredor",
                "Preciso do labirinto com o portão da chave e da Arena_Forja na cena.\n\n" +
                "Rode antes: Bip_project > Labirinto > Adicionar Portão e Chave (novo traçado).", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Criar corredor e portão antes da Forja");
        int grupo = Undo.GetCurrentGroup();
        var relatorio = new StringBuilder();

        // Começa no portão do labirinto e segue para o norte.
        Vector3 saida = portaoLabirinto.transform.position;
        float pisoY = saida.y;
        float xCentro = saida.x;
        float zInicio = saida.z;
        float zFim = zInicio + Comprimento;

        // Abre espaço: a Forja anda o comprimento do corredor (só se precisar).
        float deslocamento = zFim - bArena.min.z;
        if (deslocamento > 0.01f)
        {
            List<Transform> movidos = EmpurrarForja(cena, bArena.min.z - 0.5f, deslocamento, labirinto.transform);
            relatorio.AppendLine($"Forja Carmesim empurrada {deslocamento:F1} m para o norte ({movidos.Count} objeto(s)):");
            foreach (Transform t in movidos)
            {
                relatorio.AppendLine($"  - {LabirintoSetup.Caminho(t)}");
            }

            LabirintoSetup.AumentarPisoDeSeguranca(deslocamento, relatorio);
        }

        float altura = LabirintoSetup.AlturaDasParedesDoPatio(out Material materialParede);
        GameObject chaoPortao = LabirintoSetup.Encontrar("Chao_Portao");
        Renderer rChao = chaoPortao != null ? chaoPortao.GetComponent<Renderer>() : null;
        Material materialPiso = rChao != null ? rChao.sharedMaterial : materialParede;

        GameObject raiz = new GameObject(CorridorName);
        SceneManager.MoveGameObjectToScene(raiz, cena);
        Undo.RegisterCreatedObjectUndo(raiz, "Criar corredor");

        float largura = LabirintoSetup.Celula; // mesma largura da saída do labirinto
        float esp = LabirintoSetup.Espessura;

        // Piso (encosta no labirinto e entra um pouco na arena).
        LabirintoSetup.Cubo("Chao_Corredor_Forja", raiz.transform,
            new Vector3(xCentro, pisoY - 0.1f, zInicio + Comprimento * 0.5f),
            new Vector3(largura + esp, 0.2f, Comprimento + 1.5f), materialPiso, false);

        // Paredes laterais, alinhadas aos cantos da saída do labirinto.
        float yParede = pisoY + altura * 0.5f;
        foreach (float lado in new[] { -1f, 1f })
        {
            LabirintoSetup.Cubo(lado < 0f ? "Parede_Oeste" : "Parede_Leste", raiz.transform,
                new Vector3(xCentro + lado * largura * 0.5f, yParede, zInicio + Comprimento * 0.5f),
                new Vector3(esp, altura, Comprimento + esp), materialParede, true);
        }

        // Segundo portão, no fim do corredor: mesma chave do labirinto.
        PatioGate portao = LabirintoSetup.CriarPortaoDaSaida(raiz.transform, xCentro, pisoY, zFim, altura, materialParede);
        portao.gameObject.name = "Portao_Corredor";
        // Abre mais perto, para o jogador ver o portão fechado antes de usar a chave.
        portao.keyOpenDistance = 3f;
        EditorUtility.SetDirty(portao);

        Physics.SyncTransforms();
        relatorio.Insert(0,
            $"Corredor de {Comprimento} m criado depois do labirinto (paredes de {altura:F2} m), " +
            "com o portão 'Portao_Corredor' no fim, que abre com a chave do labirinto.\n");
        LabirintoSetup.RefazerNavMesh(cena, relatorio);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        Selection.activeGameObject = raiz;
        Debug.Log(relatorio + "Salve a cena (Ctrl+S).", raiz);
        EditorUtility.DisplayDialog("Corredor",
            $"Corredor de {Comprimento} m e portão criados entre o labirinto e a Forja.\nDetalhes no Console. Salve a cena (Ctrl+S).", "OK");
    }

    [MenuItem("Bip_project/Labirinto/Adicionar Corredor e Portão antes da Forja", true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // Move para o norte o que está na Forja (topo de cada hierarquia), sem
    // mexer no labirinto, Bip, câmera, UI, NavMesh e Piso_Seguranca.
    private static List<Transform> EmpurrarForja(Scene cena, float zLimite, float deslocamento, Transform labirinto)
    {
        var candidatos = new HashSet<Transform>();
        foreach (GameObject r in cena.GetRootGameObjects())
        {
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
            {
                bool soGrupo = t.childCount > 0 && t.GetComponents<Component>().Length == 1;
                if (soGrupo || t.position.z <= zLimite || t.IsChildOf(labirinto) || !LabirintoSetup.Movivel(t, null))
                {
                    continue;
                }

                candidatos.Add(t);
            }
        }

        var movidos = new List<Transform>();
        foreach (Transform t in candidatos)
        {
            bool paiTambem = false;
            for (Transform p = t.parent; p != null; p = p.parent)
            {
                if (candidatos.Contains(p))
                {
                    paiTambem = true;
                    break;
                }
            }

            if (!paiTambem)
            {
                movidos.Add(t);
            }
        }

        foreach (Transform t in movidos)
        {
            Undo.RecordObject(t, "Empurrar Forja");
            t.position += Vector3.forward * deslocamento;
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }

        movidos.Sort((a, b) => string.CompareOrdinal(LabirintoSetup.Caminho(a), LabirintoSetup.Caminho(b)));
        return movidos;
    }
}
