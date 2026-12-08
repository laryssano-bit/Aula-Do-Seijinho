using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Forja Carmesim (Zona3_Forja): realinha os pilares ao tamanho atual da
// Arena_Forja e refaz o NavMesh da cena.
public static class ForjaSetup
{
    private const string ArenaName = "Arena_Forja";
    private const string GateFloorName = "Chao_Portao";
    private const string BossName = "Imperador_Rubro";

    // Layout original: arena com raio 15 m e pilares a ±8 m do centro em X e Z.
    private const float PillarOffsetRatio = 8f / 15f;

    // Pilar_01 (-X,-Z), Pilar_02 (+X,-Z), Pilar_03 (-X,+Z), Pilar_04 (+X,+Z).
    private static readonly Vector2[] PillarDirections =
    {
        new Vector2(-1f, -1f),
        new Vector2(1f, -1f),
        new Vector2(-1f, 1f),
        new Vector2(1f, 1f)
    };

    [MenuItem("Bip_project/Aula 3/Alinhar Pilares e Refazer NavMesh da Forja")]
    private static void AlinharPilaresERefazerNavMesh()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Forja Carmesim", "Abra a cena do jogo e saia do Play Mode.", "OK");
            return;
        }

        GameObject arena = EncontrarNaCena(scene, ArenaName);
        if (arena == null || !TentarMedir(arena, out Bounds arenaBounds))
        {
            EditorUtility.DisplayDialog(
                "Forja Carmesim",
                $"Não encontrei {ArenaName} com collider ou renderer na cena aberta.",
                "OK");
            return;
        }

        Undo.SetCurrentGroupName("Alinhar pilares da Forja e refazer NavMesh");
        int undoGroup = Undo.GetCurrentGroup();

        Vector3 centro = arenaBounds.center;
        float topo = arenaBounds.max.y;
        float offsetX = arenaBounds.extents.x * PillarOffsetRatio;
        float offsetZ = arenaBounds.extents.z * PillarOffsetRatio;
        var relatorio = new List<string>
        {
            $"Arena: centro ({centro.x:F2}, {centro.z:F2}), tamanho {arenaBounds.size.x:F2} x {arenaBounds.size.z:F2} m, topo y={topo:F2}."
        };

        int alinhados = 0;
        for (int i = 0; i < PillarDirections.Length; i++)
        {
            string nome = $"Pilar_{i + 1:00}";
            GameObject pilar = EncontrarNaCena(scene, nome);
            if (pilar == null)
            {
                relatorio.Add($"- {nome}: não encontrado.");
                continue;
            }

            Vector3 alvo = new Vector3(
                centro.x + PillarDirections[i].x * offsetX,
                pilar.transform.position.y,
                centro.z + PillarDirections[i].y * offsetZ);

            Undo.RecordObject(pilar.transform, $"Alinhar {nome}");
            pilar.transform.position = alvo;

            // Base do pilar apoiada no topo da arena, mantendo a altura do pilar.
            if (TentarMedir(pilar, out Bounds pilarBounds, incluirFilhos: true))
            {
                pilar.transform.position += Vector3.up * (topo - pilarBounds.min.y);
            }

            MarcarComoNaoCaminhavel(pilar);
            EditorUtility.SetDirty(pilar.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(pilar.transform);
            relatorio.Add($"- {nome}: ({pilar.transform.position.x:F2}, {pilar.transform.position.y:F2}, {pilar.transform.position.z:F2})");
            alinhados++;
        }

        Physics.SyncTransforms();

        NavMeshSurface surface = EncontrarOuCriarSurface(scene);
        surface.BuildNavMesh();
        EditorUtility.SetDirty(surface);
        if (surface.navMeshData != null)
        {
            EditorUtility.SetDirty(surface.navMeshData);
        }

        relatorio.Add($"NavMesh refeito em '{surface.name}'.");
        VerificarNavMesh(scene, arenaBounds, relatorio);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = arena;

        Debug.Log(
            $"Forja Carmesim: {alinhados}/4 pilares alinhados.\n" +
            string.Join("\n", relatorio) +
            "\nSalve a cena para manter as alterações.",
            arena);
    }

    [MenuItem("Bip_project/Aula 3/Alinhar Pilares e Refazer NavMesh da Forja", true)]
    [MenuItem("Bip_project/Aula 3/Inserir Imperador Rubro na Forja", true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private const string BossModelPath =
        "Assets/_Project/Art/Enemies/Imperador_Rubro/" +
        "Meshy_AI_Chibi_Big_Boss_Robot_20261127_animated_unity_humanoid_Running.fbx";
    private const string ForgeZoneName = "Zona3_Forja";
    private const string ConfigurarImperadorMenu = "Bip_project/Aula 3/Configurar Imperador Rubro";

    // Coloca o Imperador Rubro na Forja Carmesim: no fundo da arena, de frente
    // para o portão, apoiado no piso. Depois roda "Configurar Imperador Rubro"
    // (BossController, espinhos, núcleo, invocação) e refaz o NavMesh.
    [MenuItem("Bip_project/Aula 3/Inserir Imperador Rubro na Forja")]
    private static void InserirImperador()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject arena = EncontrarNaCena(scene, ArenaName);
        if (arena == null || !TentarMedir(arena, out Bounds arenaBounds))
        {
            EditorUtility.DisplayDialog("Forja Carmesim", $"Não encontrei {ArenaName} na cena aberta.", "OK");
            return;
        }

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(BossModelPath);
        GameObject boss = EncontrarNaCena(scene, BossName);
        if (boss == null && model == null)
        {
            EditorUtility.DisplayDialog("Forja Carmesim", $"Modelo do Imperador não encontrado:\n{BossModelPath}", "OK");
            return;
        }

        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer < 0)
        {
            EditorUtility.DisplayDialog(
                "Forja Carmesim",
                "A layer Enemy não existe. Rode antes Bip_project > Aula 2 > Adicionar Inimigos às Zonas ou crie a layer.",
                "OK");
            return;
        }

        Undo.SetCurrentGroupName("Inserir Imperador Rubro na Forja");
        int undoGroup = Undo.GetCurrentGroup();

        // Filho da Zona3_Forja, não da Arena_Forja: a arena tem escala não
        // uniforme e deformaria o chefe.
        GameObject zona = EncontrarNaCena(scene, ForgeZoneName);
        Transform pai = zona != null ? zona.transform : arena.transform.parent;
        bool criado = false;
        if (boss == null)
        {
            boss = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            boss.name = BossName;
            Undo.RegisterCreatedObjectUndo(boss, "Criar Imperador Rubro");
            criado = true;
        }

        if (boss.transform.parent != pai)
        {
            Undo.SetTransformParent(boss.transform, pai, "Colocar Imperador na Zona3_Forja");
        }

        // Posição: no fundo da arena (lado oposto ao portão), olhando para o portão.
        Vector3 centro = new Vector3(arenaBounds.center.x, arenaBounds.max.y, arenaBounds.center.z);
        Vector3 paraPortao = Vector3.back;
        GameObject portao = EncontrarNaCena(scene, GateFloorName);
        if (portao != null && TentarMedir(portao, out Bounds portaoBounds))
        {
            Vector3 direcao = portaoBounds.center - arenaBounds.center;
            direcao.y = 0f;
            if (direcao.sqrMagnitude > 0.01f)
            {
                paraPortao = direcao.normalized;
            }
        }

        float profundidade = Mathf.Abs(Vector3.Dot(arenaBounds.extents, new Vector3(
            Mathf.Abs(paraPortao.x), 0f, Mathf.Abs(paraPortao.z))));
        Vector3 posicao = centro - paraPortao * (profundidade * 0.35f);

        Undo.RecordObject(boss.transform, "Posicionar Imperador");
        boss.transform.SetPositionAndRotation(posicao, Quaternion.LookRotation(paraPortao, Vector3.up));
        if (boss.transform.lossyScale.x < 0.0001f)
        {
            boss.transform.localScale = Vector3.one;
        }

        string escalaInfo = EscalarEmRelacaoAoBip(boss);

        if (!HitboxSetup.TentarMedirCorpo(boss, out Bounds corpo))
        {
            Undo.RevertAllDownToGroup(undoGroup);
            Debug.LogError("Não consegui medir o modelo do Imperador.", boss);
            return;
        }

        // Pés no piso da arena.
        boss.transform.position += Vector3.up * (arenaBounds.max.y - corpo.min.y);
        corpo.center += Vector3.up * (arenaBounds.max.y - corpo.min.y);

        foreach (Transform t in boss.GetComponentsInChildren<Transform>(true))
        {
            Undo.RecordObject(t.gameObject, "Layer Enemy no Imperador");
            t.gameObject.layer = enemyLayer;
        }

        if (TagExiste("Enemy"))
        {
            boss.tag = "Enemy";
        }

        ConfigurarCorpo(boss, corpo);

        // Comportamento do chefe: reaproveita o configurador existente.
        EditorApplication.ExecuteMenuItem(ConfigurarImperadorMenu);

        BossController controller = boss.GetComponent<BossController>();
        Transform bipRoot = BipLocator.FindRoot();
        if (controller != null && bipRoot != null)
        {
            Undo.RecordObject(controller, "Mirar no Bip");
            controller.player = bipRoot;
            EditorUtility.SetDirty(controller);
        }

        Physics.SyncTransforms();
        NavMeshSurface surface = EncontrarOuCriarSurface(scene);
        surface.BuildNavMesh();
        EditorUtility.SetDirty(surface);

        var relatorio = new List<string>
        {
            $"{(criado ? "Criado" : "Reposicionado")} em ({boss.transform.position.x:F2}, {boss.transform.position.y:F2}, {boss.transform.position.z:F2}), " +
            $"altura {corpo.size.y:F2} m, olhando para o portão.",
            escalaInfo,
            controller != null
                ? $"BossController ok (vida {boss.GetComponent<Health>()?.maxHealth}, alvo '{(controller.player != null ? controller.player.name : "nenhum")}')."
                : "ATENÇÃO: BossController não foi configurado; rode Configurar Imperador Rubro e veja o Console.",
            $"NavMesh refeito em '{surface.name}'."
        };
        VerificarNavMesh(scene, arenaBounds, relatorio);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = boss;
        Debug.Log("Imperador Rubro na Forja Carmesim:\n" + string.Join("\n", relatorio) +
                  "\nSalve a cena para manter as alterações.", boss);
    }

    private const float BossHeightInBips = 4f;

    // Redimensiona o Imperador que já está na cena para 4x a altura do Bip,
    // mantendo os pés onde estão, e ajusta colisor e NavMeshAgent.
    [MenuItem("Bip_project/Aula 3/Redimensionar Imperador Rubro (4x Bip)")]
    private static void RedimensionarImperador()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject boss = EncontrarNaCena(scene, BossName);
        if (boss == null)
        {
            EditorUtility.DisplayDialog(
                "Imperador Rubro",
                $"Não encontrei {BossName} na cena. Rode antes Bip_project > Aula 3 > Inserir Imperador Rubro na Forja.",
                "OK");
            return;
        }

        if (!HitboxSetup.TentarMedirCorpo(boss, out Bounds antes))
        {
            Debug.LogError("Não consegui medir o modelo do Imperador.", boss);
            return;
        }

        Undo.SetCurrentGroupName("Redimensionar Imperador Rubro");
        int undoGroup = Undo.GetCurrentGroup();
        Undo.RecordObject(boss.transform, "Escala do Imperador");

        string escalaInfo = EscalarEmRelacaoAoBip(boss);
        if (!HitboxSetup.TentarMedirCorpo(boss, out Bounds corpo))
        {
            Undo.RevertAllDownToGroup(undoGroup);
            Debug.LogError("Não consegui medir o modelo do Imperador depois de escalar.", boss);
            return;
        }

        // Mantém os pés na mesma altura de antes.
        float ajuste = antes.min.y - corpo.min.y;
        boss.transform.position += Vector3.up * ajuste;
        corpo.center += Vector3.up * ajuste;

        ConfigurarCorpo(boss, corpo);
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = boss;
        Debug.Log($"Imperador Rubro redimensionado: {escalaInfo}\n" +
                  $"Colisor e NavMeshAgent ajustados. Salve a cena para manter as alterações.", boss);
    }

    [MenuItem("Bip_project/Aula 3/Redimensionar Imperador Rubro (4x Bip)", true)]
    private static bool ValidarRedimensionar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // Escala o chefe para ficar BossHeightInBips vezes a altura do Bip.
    private static string EscalarEmRelacaoAoBip(GameObject boss)
    {
        Transform bip = BipLocator.FindRoot();
        if (bip == null || !HitboxSetup.TentarMedirCorpo(bip.gameObject, out Bounds corpoBip) || corpoBip.size.y < 0.01f)
        {
            return "ATENÇÃO: Bip não encontrado/medido; a escala do Imperador não foi alterada.";
        }

        if (!HitboxSetup.TentarMedirCorpo(boss, out Bounds corpoBoss) || corpoBoss.size.y < 0.01f)
        {
            return "ATENÇÃO: não consegui medir o Imperador; a escala não foi alterada.";
        }

        float alvo = corpoBip.size.y * BossHeightInBips;
        float fator = alvo / corpoBoss.size.y;
        Undo.RecordObject(boss.transform, "Escala do Imperador");
        boss.transform.localScale *= fator;
        return $"Escala {boss.transform.localScale.x:F2}: altura {corpoBoss.size.y:F2} m -> {alvo:F2} m " +
               $"({BossHeightInBips}x o Bip, que mede {corpoBip.size.y:F2} m).";
    }

    private static void ConfigurarCorpo(GameObject boss, Bounds corpo)
    {
        Health health = boss.GetComponent<Health>();
        if (health == null)
        {
            health = Undo.AddComponent<Health>(boss);
        }
        else
        {
            Undo.RecordObject(health, "Vida do Imperador");
        }

        health.maxHealth = 500;
        health.invulnerable = false;
        EditorUtility.SetDirty(health);

        // Colisor sólido do corpo (também é onde os golpes do Bip acertam).
        CapsuleCollider capsule = boss.GetComponent<CapsuleCollider>();
        if (capsule == null)
        {
            capsule = Undo.AddComponent<CapsuleCollider>(boss);
        }
        else
        {
            Undo.RecordObject(capsule, "Colisão do Imperador");
        }

        Vector3 escala = boss.transform.lossyScale;
        float escalaXZ = Mathf.Max(Mathf.Abs(escala.x), Mathf.Abs(escala.z), 0.0001f);
        float escalaY = Mathf.Max(Mathf.Abs(escala.y), 0.0001f);
        float altura = corpo.size.y / escalaY;
        float raio = Mathf.Clamp(Mathf.Min(corpo.size.x, corpo.size.z) * 0.5f / escalaXZ, 0.1f, altura * 0.5f);
        capsule.direction = 1;
        capsule.isTrigger = false;
        capsule.center = boss.transform.InverseTransformPoint(corpo.center);
        capsule.radius = raio;
        capsule.height = Mathf.Max(altura, raio * 2f);
        capsule.enabled = true;
        EditorUtility.SetDirty(capsule);

        NavMeshAgent agent = boss.GetComponent<NavMeshAgent>();
        if (agent == null)
        {
            agent = Undo.AddComponent<NavMeshAgent>(boss);
        }
        else
        {
            Undo.RecordObject(agent, "Agente do Imperador");
        }

        // Raio e altura do agente são locais: o Unity já os multiplica pela escala.
        agent.baseOffset = 0f;
        agent.radius = raio;
        agent.height = Mathf.Max(altura, raio * 2f);
        agent.speed = 3.5f;
        agent.updateRotation = false;
        EditorUtility.SetDirty(agent);

        // O próprio chefe não pode abrir um buraco no NavMesh onde está parado.
        NavMeshModifier modifier = boss.GetComponent<NavMeshModifier>();
        if (modifier == null)
        {
            modifier = Undo.AddComponent<NavMeshModifier>(boss);
        }

        modifier.ignoreFromBuild = true;
        EditorUtility.SetDirty(modifier);
    }

    private static bool TagExiste(string tag)
    {
        foreach (string existente in UnityEditorInternal.InternalEditorUtility.tags)
        {
            if (existente == tag)
            {
                return true;
            }
        }

        return false;
    }

    // Sem isto, o topo de cada pilar vira uma "ilha" de NavMesh.
    private static void MarcarComoNaoCaminhavel(GameObject pilar)
    {
        NavMeshModifier modifier = pilar.GetComponent<NavMeshModifier>();
        if (modifier == null)
        {
            modifier = Undo.AddComponent<NavMeshModifier>(pilar);
        }
        else
        {
            Undo.RecordObject(modifier, "Pilar não caminhável");
        }

        modifier.overrideArea = true;
        modifier.area = NavMesh.GetAreaFromName("Not Walkable");
        EditorUtility.SetDirty(modifier);
    }

    private static void VerificarNavMesh(Scene scene, Bounds arenaBounds, List<string> relatorio)
    {
        Vector3 centroArena = new Vector3(arenaBounds.center.x, arenaBounds.max.y, arenaBounds.center.z);
        if (!NavMesh.SamplePosition(centroArena, out NavMeshHit arenaHit, 3f, NavMesh.AllAreas))
        {
            relatorio.Add("ATENÇÃO: o centro da arena ficou sem NavMesh.");
            return;
        }

        GameObject portao = EncontrarNaCena(scene, GateFloorName);
        if (portao != null && TentarMedir(portao, out Bounds portaoBounds))
        {
            Vector3 pontoPortao = new Vector3(portaoBounds.center.x, portaoBounds.max.y, portaoBounds.center.z);
            NavMeshPath path = new NavMeshPath();
            bool ligado = NavMesh.SamplePosition(pontoPortao, out NavMeshHit portaoHit, 3f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(portaoHit.position, arenaHit.position, NavMesh.AllAreas, path)
                && path.status == NavMeshPathStatus.PathComplete;
            relatorio.Add(ligado
                ? "Portão -> arena: caminho completo."
                : "ATENÇÃO: não há caminho do portão até a arena. Com o novo tamanho, " +
                  "a arena pode não encostar mais no Chao_Portao.");
        }

        GameObject boss = EncontrarNaCena(scene, BossName);
        if (boss != null)
        {
            bool bossNoNavMesh = NavMesh.SamplePosition(boss.transform.position, out _, 1f, NavMesh.AllAreas);
            relatorio.Add(bossNoNavMesh
                ? $"{BossName}: sobre o NavMesh."
                : $"ATENÇÃO: {BossName} ficou fora do NavMesh; reposicione-o sobre a arena.");

            // Filho da arena: se a arena foi redimensionada pela escala, o chefe
            // é esticado junto.
            Vector3 escala = boss.transform.lossyScale;
            float maior = Mathf.Max(escala.x, Mathf.Max(escala.y, escala.z));
            float menor = Mathf.Min(escala.x, Mathf.Min(escala.y, escala.z));
            if (boss.transform.IsChildOf(GameObject.Find(ArenaName)?.transform ?? boss.transform.root) &&
                menor > 0f && maior / menor > 1.05f)
            {
                relatorio.Add(
                    $"ATENÇÃO: {BossName} está deformado (escala {escala}). Ele é filho da {ArenaName}, " +
                    "que foi redimensionada; tire-o de dentro da arena (arraste para Zona3_Forja).");
            }
        }
    }

    private static NavMeshSurface EncontrarOuCriarSurface(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            NavMeshSurface existing = root.GetComponentInChildren<NavMeshSurface>(true);
            if (existing != null)
            {
                Undo.RecordObject(existing, "Refazer NavMesh");
                return existing;
            }
        }

        GameObject navMeshObject = new GameObject("NavMesh");
        SceneManager.MoveGameObjectToScene(navMeshObject, scene);
        Undo.RegisterCreatedObjectUndo(navMeshObject, "Criar NavMeshSurface");
        NavMeshSurface surface = Undo.AddComponent<NavMeshSurface>(navMeshObject);
        surface.collectObjects = CollectObjects.All;
        return surface;
    }

    // Mede pelo collider (forma física); se não houver, pelo renderer.
    // Por padrão só o próprio objeto: a Arena_Forja tem o Imperador_Rubro e os
    // summon points como filhos, que não podem entrar na medida do piso.
    private static bool TentarMedir(GameObject objeto, out Bounds bounds, bool incluirFilhos = false)
    {
        bounds = default;
        bool encontrou = false;
        Collider[] colliders = incluirFilhos
            ? objeto.GetComponentsInChildren<Collider>(true)
            : objeto.GetComponents<Collider>();
        foreach (Collider collider in colliders)
        {
            if (!collider.enabled || collider.isTrigger)
            {
                continue;
            }

            if (!encontrou)
            {
                bounds = collider.bounds;
                encontrou = true;
            }
            else
            {
                bounds.Encapsulate(collider.bounds);
            }
        }

        if (encontrou)
        {
            return true;
        }

        Renderer[] renderers = incluirFilhos
            ? objeto.GetComponentsInChildren<Renderer>(true)
            : objeto.GetComponents<Renderer>();
        foreach (Renderer renderer in renderers)
        {
            if (!renderer.enabled)
            {
                continue;
            }

            if (!encontrou)
            {
                bounds = renderer.bounds;
                encontrou = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return encontrou;
    }

    private static GameObject EncontrarNaCena(Scene scene, string nome)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
            {
                if (item.name == nome)
                {
                    return item.gameObject;
                }
            }
        }

        return null;
    }
}
