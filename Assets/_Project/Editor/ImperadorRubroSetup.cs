using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class ImperadorRubroSetup
{
    private const string BossName = "Imperador_Rubro";
    private const string ArenaName = "Arena_Forja";
    private const string GuardPrefabPath = "Assets/_Project/Prefabs/Sentinela.prefab";
    private const string SpikePrefabPath = "Assets/_Project/Prefabs/Boss_SpikeMarker.prefab";
    private const string CorePrefabPath = "Assets/_Project/Prefabs/Boss_CorePlaceholder.prefab";
    private const string SpikeMaterialPath = "Assets/_Project/Prefabs/Boss_SpikePlaceholder.mat";
    private const string CoreMaterialPath = "Assets/_Project/Prefabs/Boss_CorePlaceholder.mat";

    [MenuItem("Bip_project/Aula 3/Configurar Imperador Rubro")]
    private static void ConfigurarImperador()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("Abra uma cena carregada e pare o Play Mode para configurar o Imperador Rubro.");
            return;
        }

        GameObject bossObject = EncontrarNaCena(scene, BossName);
        if (bossObject == null)
        {
            EditorUtility.DisplayDialog(
                "Imperador Rubro",
                "Não encontrei Imperador_Rubro na cena ativa. Execute primeiro Bip_project > Aula 2 > Adicionar Inimigos às Zonas.",
                "OK");
            return;
        }

        GameObject guardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GuardPrefabPath);
        if (guardPrefab == null)
        {
            Debug.LogError($"Prefab de sentinela não encontrado: {GuardPrefabPath}", bossObject);
            return;
        }

        if (!TryLoadOrCreateSupportPrefabs(out GameObject spikePrefab, out GameObject corePrefab))
        {
            return;
        }

        GameObject playerObject = EncontrarPlayer(scene);
        if (playerObject == null)
        {
            Debug.LogError("Não encontrei o Player na cena ativa; configure a tag Player antes de continuar.", bossObject);
            return;
        }

        Undo.SetCurrentGroupName("Configurar Imperador Rubro");
        int undoGroup = Undo.GetCurrentGroup();
        Health health = bossObject.GetComponent<Health>();
        if (health == null)
        {
            health = Undo.AddComponent<Health>(bossObject);
        }

        NavMeshAgent agent = bossObject.GetComponent<NavMeshAgent>();
        if (agent == null)
        {
            agent = Undo.AddComponent<NavMeshAgent>(bossObject);
        }
        else
        {
            Undo.RecordObject(agent, "Configurar agente do Imperador Rubro");
        }
        agent.updateRotation = false;

        BossController controller = bossObject.GetComponent<BossController>();
        if (controller == null)
        {
            controller = Undo.AddComponent<BossController>(bossObject);
        }
        else
        {
            Undo.RecordObject(controller, "Configurar BossController do Imperador Rubro");
        }

        controller.animator = bossObject.GetComponentInChildren<Animator>(true);
        controller.health = health;
        controller.agent = agent;
        controller.player = playerObject.transform;
        controller.spikePrefab = spikePrefab;
        controller.guardPrefab = guardPrefab;
        controller.corePrefab = corePrefab;
        controller.summonPoints = CriarSummonPoints(bossObject, scene);
        controller.wakeUp = true;
        controller.awakenTime = 2f;
        controller.shieldRange = 4f;
        controller.chargeMinDistance = 7f;
        controller.chargeSpeed = 14f;
        controller.chargeInterval = 3.5f;
        controller.spikeIntervalPhaseTwo = 4.5f;
        controller.shieldDamage = 20;
        controller.chargeDamage = 30;

        EditorUtility.SetDirty(health);
        EditorUtility.SetDirty(agent);
        EditorUtility.SetDirty(controller);
        PrefabUtility.RecordPrefabInstancePropertyModifications(health);
        PrefabUtility.RecordPrefabInstancePropertyModifications(agent);
        PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = bossObject;
        Debug.Log("Imperador_Rubro configurado com BossController, Health, NavMeshAgent, sentinela, marcadores de espinhos e núcleo provisórios.", bossObject);
    }

    [MenuItem("Bip_project/Aula 3/Configurar Imperador Rubro", true)]
    private static bool ValidarConfigurarImperador()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static bool TryLoadOrCreateSupportPrefabs(out GameObject spikePrefab, out GameObject corePrefab)
    {
        spikePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SpikePrefabPath);
        corePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CorePrefabPath);
        if (spikePrefab != null && corePrefab != null)
        {
            return true;
        }

        if (AssetDatabase.LoadMainAssetAtPath(SpikePrefabPath) != null ||
            AssetDatabase.LoadMainAssetAtPath(CorePrefabPath) != null)
        {
            Debug.LogError("Já existe um asset incompatível em um dos caminhos dos prefabs provisórios do boss.");
            return false;
        }

        Material spikeMaterial = LoadOrCreateMaterial(
            SpikeMaterialPath,
            new Color(0.85f, 0.12f, 0.04f),
            new Color(0.8f, 0.04f, 0.01f));
        Material coreMaterial = LoadOrCreateMaterial(
            CoreMaterialPath,
            new Color(1f, 0.62f, 0.12f),
            new Color(1f, 0.3f, 0.02f));
        if (spikeMaterial == null || coreMaterial == null)
        {
            return false;
        }

        if (spikePrefab == null)
        {
            spikePrefab = CriarPrefabEspinhos(spikeMaterial);
        }

        if (corePrefab == null)
        {
            corePrefab = CriarPrefabNucleo(coreMaterial);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return spikePrefab != null && corePrefab != null;
    }

    private static Material LoadOrCreateMaterial(string path, Color color, Color emission)
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            return existing;
        }

        if (AssetDatabase.LoadMainAssetAtPath(path) != null)
        {
            Debug.LogError($"Existe um asset incompatível no caminho {path}.");
            return null;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        if (shader == null)
        {
            Debug.LogError("Não encontrei um shader Lit para criar os materiais provisórios do boss.");
            return null;
        }

        Material material = new Material(shader)
        {
            color = color
        };
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
        }

        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static GameObject CriarPrefabEspinhos(Material material)
    {
        GameObject root = new GameObject("Boss_SpikeMarker");
        Undo.RegisterCreatedObjectUndo(root, "Criar marcador provisório de espinhos");
        SpikeMarker marker = Undo.AddComponent<SpikeMarker>(root);

        GameObject warning = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Undo.RegisterCreatedObjectUndo(warning, "Criar visual de aviso dos espinhos");
        warning.name = "WarningVisual";
        warning.transform.SetParent(root.transform, false);
        warning.transform.localScale = new Vector3(2.2f, 0.025f, 2.2f);
        RemoverCollider(warning);
        warning.GetComponent<Renderer>().sharedMaterial = material;

        GameObject spikes = new GameObject("SpikeVisual");
        Undo.RegisterCreatedObjectUndo(spikes, "Criar visual dos espinhos");
        spikes.transform.SetParent(root.transform, false);
        marker.spikeVisual = spikes;

        for (int i = 0; i < 3; i++)
        {
            GameObject spike = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(spike, "Criar espinho provisório");
            spike.name = $"Spike_{i + 1}";
            spike.transform.SetParent(spikes.transform, false);
            spike.transform.localPosition = new Vector3((i - 1) * 0.28f, 0.42f, 0f);
            spike.transform.localRotation = Quaternion.Euler(0f, 0f, (i - 1) * -18f);
            spike.transform.localScale = new Vector3(0.18f, 0.9f, 0.18f);
            RemoverCollider(spike);
            spike.GetComponent<Renderer>().sharedMaterial = material;
        }

        GameObject spikePrefab = PrefabUtility.SaveAsPrefabAsset(root, SpikePrefabPath);
        Undo.DestroyObjectImmediate(root);
        if (spikePrefab == null)
        {
            Debug.LogError($"Não consegui criar o prefab {SpikePrefabPath}.");
        }

        return spikePrefab;
    }

    private static GameObject CriarPrefabNucleo(Material material)
    {
        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Undo.RegisterCreatedObjectUndo(root, "Criar núcleo provisório do boss");
        root.name = "Boss_CorePlaceholder";
        root.transform.localScale = Vector3.one * 0.8f;
        RemoverCollider(root);
        root.GetComponent<Renderer>().sharedMaterial = material;

        GameObject corePrefab = PrefabUtility.SaveAsPrefabAsset(root, CorePrefabPath);
        Undo.DestroyObjectImmediate(root);
        if (corePrefab == null)
        {
            Debug.LogError($"Não consegui criar o prefab {CorePrefabPath}.");
        }

        return corePrefab;
    }

    private static Transform[] CriarSummonPoints(GameObject boss, Scene scene)
    {
        GameObject arena = EncontrarNaCena(scene, ArenaName);
        Transform parent = arena != null ? arena.transform : boss.transform.parent;
        Transform group = parent != null ? parent.Find("Imperador_SummonPoints") : null;
        if (group == null)
        {
            GameObject groupObject = new GameObject("Imperador_SummonPoints");
            Undo.RegisterCreatedObjectUndo(groupObject, "Criar pontos de invocação do Imperador");
            EditorSceneManager.MoveGameObjectToScene(groupObject, scene);
            Undo.SetTransformParent(groupObject.transform, parent, "Organizar pontos de invocação na arena");
            group = groupObject.transform;
        }

        Vector3[] offsets =
        {
            new Vector3(-4f, 0f, -4f),
            new Vector3(-4f, 0f, 4f),
            new Vector3(4f, 0f, 4f),
            new Vector3(4f, 0f, -4f)
        };
        Transform[] points = new Transform[offsets.Length];
        for (int i = 0; i < points.Length; i++)
        {
            Transform point = group.Find($"SummonPoint_{i + 1}");
            if (point == null)
            {
                GameObject pointObject = new GameObject($"SummonPoint_{i + 1}");
                Undo.RegisterCreatedObjectUndo(pointObject, "Criar ponto de invocação");
                Undo.SetTransformParent(pointObject.transform, group, "Adicionar ponto de invocação");
                point = pointObject.transform;
            }

            Undo.RecordObject(point, "Posicionar ponto de invocação");
            point.position = boss.transform.position + offsets[i];
            points[i] = point;
        }

        return points;
    }

    private static void RemoverCollider(GameObject target)
    {
        Collider collider = target.GetComponent<Collider>();
        if (collider != null)
        {
            Undo.DestroyObjectImmediate(collider);
        }
    }

    private static GameObject EncontrarPlayer(Scene scene)
    {
        int playerLayer = LayerMask.NameToLayer("Player");
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
            {
                if (item.CompareTag("Player") ||
                    (playerLayer >= 0 && item.gameObject.layer == playerLayer))
                {
                    return item.gameObject;
                }
            }
        }

        return null;
    }

    private static GameObject EncontrarNaCena(Scene scene, string targetName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
            {
                if (item.name == targetName)
                {
                    return item.gameObject;
                }
            }
        }

        return null;
    }
}
