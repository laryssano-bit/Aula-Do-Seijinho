using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// Menu: Bip_project/Pátio/Adicionar 3 Sentinelas
// Duplica a Sentinela_A (ligada ao mesmo prefab, com vida, visão, ataque,
// velocidade e visual iguais) e cria Sentinela_E, F e G. Só mudam o nome, o
// lugar e a rota, que cobre os trechos do Pátio alargado ainda sem patrulha.
// Rodar de novo não duplica: só cria as que faltarem. Ctrl+Z desfaz.
public static class SentinelasExtrasSetup
{
    private const string MenuPath = "Bip_project/Pátio/Adicionar 3 Sentinelas";
    private const string SourceName = "Sentinela_A";
    private const float MinWidth = 79f;       // as rotas são para o Pátio já alargado
    private const float NavMeshSearch = 1.5f;

    // Rotas em metros a partir do centro do Pátio (X, Z), entre caixas e pilares.
    private static readonly (string letra, Vector2[] pontos)[] Rotas =
    {
        // Lado direito, espelho da rota A.
        ("E", new[] { new Vector2(24f, -7.5f), new Vector2(24f, 7.5f), new Vector2(11.5f, 7.5f), new Vector2(11.5f, -7.5f) }),
        // Ponta esquerda, em volta dos pilares.
        ("F", new[] { new Vector2(-35.4f, -9f), new Vector2(-35.4f, 9.5f), new Vector2(-30.7f, 9.5f), new Vector2(-30.7f, -9f) }),
        // Ponta direita; começa do lado oposto para não andar junto com a F.
        ("G", new[] { new Vector2(30.7f, 9.5f), new Vector2(30.7f, -9f), new Vector2(35.4f, -9f), new Vector2(35.4f, 9.5f) }),
    };

    [MenuItem(MenuPath)]
    private static void Adicionar()
    {
        GameObject origem = LabirintoSetup.Encontrar(SourceName);
        GuardAI guardaOrigem = origem != null ? origem.GetComponent<GuardAI>() : null;
        GameObject chao = LabirintoSetup.Encontrar("Chao_Patio");
        if (guardaOrigem == null || guardaOrigem.patrolRoute == null || chao == null ||
            !LabirintoSetup.Medir(chao, out Bounds patio))
        {
            EditorUtility.DisplayDialog("Sentinelas", "Não encontrei a Sentinela_A com sua rota e o Chao_Patio. Abra a SampleScene.", "OK");
            return;
        }

        if (patio.size.x < MinWidth)
        {
            EditorUtility.DisplayDialog("Sentinelas", "Rode antes Pátio > Aumentar Pátio e Criar Pilares.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        int grupo = Undo.GetCurrentGroup();
        var relatorio = new StringBuilder();
        var criadas = new List<Object>();

        foreach ((string letra, Vector2[] pontos) in Rotas)
        {
            string nome = $"Sentinela_{letra}";
            if (LabirintoSetup.Encontrar(nome) != null)
            {
                relatorio.AppendLine($"{nome} já existe; não mexi nela.");
                continue;
            }

            if (!PontosNoNavMesh(pontos, patio, out Vector3[] noChao))
            {
                relatorio.AppendLine($"ATENÇÃO: {nome} não foi criada; a rota não coube no NavMesh. Refaça o NavMesh e tente de novo.");
                continue;
            }

            Transform rota = CriarRota(letra, noChao, guardaOrigem.patrolRoute.parent, chao);
            criadas.Add(Duplicar(origem, nome, rota));
            relatorio.AppendLine($"{nome} criada, patrulhando {rota.name}.");
        }

        Undo.SetCurrentGroupName("Adicionar Sentinelas");
        Undo.CollapseUndoOperations(grupo);
        if (criadas.Count > 0)
        {
            Selection.objects = criadas.ToArray();
            EditorSceneManager.MarkSceneDirty(origem.scene);
        }

        Debug.Log(relatorio + "Salve a cena (Ctrl+S).", origem);
        EditorUtility.DisplayDialog("Sentinelas", relatorio + "\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // Todos os pontos precisam estar no NavMesh e ter caminho completo entre si.
    private static bool PontosNoNavMesh(Vector2[] pontos, Bounds patio, out Vector3[] noChao)
    {
        noChao = new Vector3[pontos.Length];
        for (int i = 0; i < pontos.Length; i++)
        {
            Vector3 p = new Vector3(patio.center.x + pontos[i].x, patio.max.y, patio.center.z + pontos[i].y);
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, NavMeshSearch, NavMesh.AllAreas))
            {
                return false;
            }

            noChao[i] = hit.position;
        }

        var caminho = new NavMeshPath();
        for (int i = 0; i < noChao.Length; i++)
        {
            if (!NavMesh.CalculatePath(noChao[i], noChao[(i + 1) % noChao.Length], NavMesh.AllAreas, caminho) ||
                caminho.status != NavMeshPathStatus.PathComplete)
            {
                return false;
            }
        }

        return true;
    }

    private static Transform CriarRota(string letra, Vector3[] pontos, Transform pai, GameObject chao)
    {
        string nome = $"Route_{letra}";
        GameObject antiga = LabirintoSetup.Encontrar(nome);
        if (antiga != null)
        {
            Undo.DestroyObjectImmediate(antiga); // sobra de uma Sentinela apagada
        }

        GameObject rota = new GameObject(nome);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(rota, chao.scene);
        rota.transform.SetParent(pai, false);
        for (int i = 0; i < pontos.Length; i++)
        {
            Transform ponto = new GameObject($"WP_{letra}{i + 1}").transform;
            ponto.SetParent(rota.transform, false);
            ponto.position = pontos[i];
        }

        Undo.RegisterCreatedObjectUndo(rota, $"Criar {nome}");
        return rota.transform;
    }

    private static GameObject Duplicar(GameObject origem, string nome, Transform rota)
    {
        // Como o Ctrl+D: mantém o prefab e tudo o que foi ajustado na Sentinela_A.
        GameObject nova = GameObjectUtility.DuplicateGameObject(origem, true);
        Undo.RegisterFullObjectHierarchyUndo(nova, $"Criar {nome}");
        nova.name = nome;

        Vector3 inicio = rota.GetChild(0).position;
        Vector3 frente = rota.GetChild(1).position - inicio;
        frente.y = 0f;
        nova.transform.SetPositionAndRotation(inicio, Quaternion.LookRotation(frente));

        GuardAI guarda = nova.GetComponent<GuardAI>();
        guarda.patrolRoute = rota;
        Registrar(guarda);
        WaypointPatrol patrulha = nova.GetComponent<WaypointPatrol>();
        if (patrulha != null)
        {
            patrulha.route = rota;
            Registrar(patrulha);
        }

        Registrar(nova);
        Registrar(nova.transform);
        return nova;
    }

    private static void Registrar(Object obj)
    {
        EditorUtility.SetDirty(obj);
        PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
    }
}
