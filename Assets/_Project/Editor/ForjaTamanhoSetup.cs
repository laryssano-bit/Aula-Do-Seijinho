using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Aumenta a Forja Carmesim (Arena_Forja) em 2x na largura e no comprimento.
// Menu: Bip_project/Labirinto/Aumentar Forja Carmesim (2x)
// - O piso da arena dobra, mantendo a borda sul encostada na saída do
//   labirinto (ou no Chao_Portao).
// - Tudo o que está na Forja (Imperador Rubro, pilares, pontos de invocação,
//   luzes, decoração) é afastado do centro na mesma proporção, sem mudar de
//   tamanho nem de altura; o chefe continua no centro.
// - Estende o Piso_Seguranca e refaz o NavMesh. Pode ser desfeito com Ctrl+Z.
public static class ForjaTamanhoSetup
{
    private const string ArenaName = "Arena_Forja";
    private const float Fator = 2f;

    [MenuItem("Bip_project/Labirinto/Aumentar Forja Carmesim (2x)")]
    private static void Aumentar()
    {
        Scene cena = SceneManager.GetActiveScene();
        GameObject arena = LabirintoSetup.Encontrar(ArenaName);
        if (arena == null || !LabirintoSetup.Medir(arena, out Bounds antes))
        {
            EditorUtility.DisplayDialog("Forja Carmesim", $"Não encontrei a {ArenaName} na cena aberta. Abra a SampleScene.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog(
                "Forja Carmesim",
                $"A Forja tem hoje {antes.size.x:F0} x {antes.size.z:F0} m.\n" +
                $"Ela vai passar para {antes.size.x * Fator:F0} x {antes.size.z * Fator:F0} m.\n\n" +
                "Rode só uma vez (cada vez dobra de novo).",
                "Aumentar", "Cancelar"))
        {
            return;
        }

        Undo.SetCurrentGroupName("Aumentar Forja Carmesim");
        int grupo = Undo.GetCurrentGroup();
        var relatorio = new StringBuilder();

        Vector3 centroAntes = antes.center;
        // Borda sul fica onde está; o centro anda para o norte.
        Vector3 centroDepois = new Vector3(centroAntes.x, centroAntes.y, antes.min.z + antes.extents.z * Fator);

        // Filhos da arena saem dela antes da escala (senão o chefe esticaria junto).
        var filhosDaArena = new List<Transform>();
        foreach (Transform filho in arena.transform)
        {
            filhosDaArena.Add(filho);
        }

        foreach (Transform filho in filhosDaArena)
        {
            Undo.SetTransformParent(filho, arena.transform.parent, "Soltar da arena");
        }

        // Objetos da Forja: tudo ao norte da borda sul da arena (exceto labirinto,
        // Bip, câmera, UI, NavMesh, luz direcional e Piso_Seguranca).
        List<Transform> forja = ObjetosDaForja(cena, arena.transform, antes.min.z + 0.5f);
        foreach (Transform t in forja)
        {
            Vector3 p = t.position;
            Vector3 novo = new Vector3(
                centroDepois.x + (p.x - centroAntes.x) * Fator,
                p.y,
                centroDepois.z + (p.z - centroAntes.z) * Fator);
            Undo.RecordObject(t, "Afastar da Forja");
            t.position = novo;
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }

        // Piso da arena: dobra X e Z.
        Undo.RecordObject(arena.transform, "Aumentar Arena_Forja");
        Vector3 escala = arena.transform.localScale;
        arena.transform.localScale = new Vector3(escala.x * Fator, escala.y, escala.z * Fator);
        arena.transform.position += centroDepois - centroAntes;
        PrefabUtility.RecordPrefabInstancePropertyModifications(arena.transform);

        foreach (Transform filho in filhosDaArena)
        {
            if (filho != null)
            {
                Undo.SetTransformParent(filho, arena.transform, "Devolver à arena");
            }
        }

        Physics.SyncTransforms();
        LabirintoSetup.Medir(arena, out Bounds depois);
        relatorio.AppendLine($"Forja Carmesim: {antes.size.x:F1} x {antes.size.z:F1} m -> {depois.size.x:F1} x {depois.size.z:F1} m " +
                             $"(borda sul em z={depois.min.z:F1}, antes {antes.min.z:F1}).");
        relatorio.AppendLine($"{forja.Count} objeto(s) afastados do centro:");
        foreach (Transform t in forja)
        {
            relatorio.AppendLine($"  - {LabirintoSetup.Caminho(t)}");
        }

        LabirintoSetup.AumentarPisoDeSeguranca(depois.max.z - antes.max.z, relatorio);
        LabirintoSetup.RefazerNavMesh(cena, relatorio);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        Selection.activeGameObject = arena;
        Debug.Log(relatorio + "Salve a cena (Ctrl+S).", arena);
        EditorUtility.DisplayDialog("Forja Carmesim",
            $"Forja aumentada para {depois.size.x:F0} x {depois.size.z:F0} m.\nDetalhes no Console. Salve a cena (Ctrl+S).", "OK");
    }

    [MenuItem("Bip_project/Labirinto/Aumentar Forja Carmesim (2x)", true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static List<Transform> ObjetosDaForja(Scene cena, Transform arena, float zLimite)
    {
        GameObject labirinto = LabirintoSetup.Encontrar(LabirintoSetup.MazeName);
        var candidatos = new HashSet<Transform>();
        foreach (GameObject r in cena.GetRootGameObjects())
        {
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
            {
                // Grupos vazios (só Transform, com filhos, ex.: Zona3_Forja) não contam:
                // os filhos é que se afastam do centro.
                bool soGrupo = t.childCount > 0 && t.GetComponents<Component>().Length == 1;
                if (t == arena || soGrupo || t.position.z <= zLimite || !LabirintoSetup.Movivel(t, null) ||
                    (labirinto != null && t.IsChildOf(labirinto.transform)))
                {
                    continue;
                }

                candidatos.Add(t);
            }
        }

        // Só o mais alto da hierarquia (os filhos vão junto).
        var lista = new List<Transform>();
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
                lista.Add(t);
            }
        }

        lista.Sort((a, b) => string.CompareOrdinal(LabirintoSetup.Caminho(a), LabirintoSetup.Caminho(b)));
        return lista;
    }
}
