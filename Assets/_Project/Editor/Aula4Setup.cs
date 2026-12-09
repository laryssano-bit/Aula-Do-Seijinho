using System;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class Aula4Setup
{
    private const string BossAnimatorPath = "Assets/_Project/Prefabs/Boss.controller";
    private const string SpikePrefabPath = "Assets/_Project/Prefabs/SpikeMarker.prefab";
    private const string CorePrefabPath = "Assets/_Project/Prefabs/Nucleo.prefab";
    private const string SpikeMaterialPath = "Assets/_Project/Prefabs/SpikeMarker_Red.mat";
    private const string CoreMaterialPath = "Assets/_Project/Prefabs/Nucleo_Cyan.mat";
    private const string GuardPrefabPath = "Assets/_Project/Prefabs/Sentinela.prefab";
    private const string BossModelPath =
        "Assets/_Project/Art/Enemies/Imperador_Rubro/" +
        "Meshy_AI_Chibi_Big_Boss_Robot_20261127_animated_unity_humanoid_Running.fbx";

    private static readonly string[] TriggerNames =
    {
        "Awaken", "Strike", "Charge", "Stunned", "Roar", "Slam", "Summon", "Death"
    };

    private static readonly string[][] ClipAliases =
    {
        new[] { "awaken", "awakening", "wake", "wakeup", "acordar", "despertar" },
        new[] { "strike", "attack", "hit", "punch", "golpe", "ataque" },
        new[] { "charge", "run", "rush", "charging", "carga", "avanco", "investida" },
        new[] { "stunned", "stun", "hurt", "damage", "atordoado", "atordoar" },
        new[] { "roar", "roaring", "rugido", "rugir" },
        new[] { "slam", "smash", "stomp", "impact", "batida", "pisao" },
        new[] { "summon", "召喚", "invocar", "invocacao" },
        new[] { "death", "die", "dead", "morte", "morrer" }
    };

    [MenuItem("Bip_project/Aula 4/Montar Boss")]
    private static void MontarBoss()
    {
        GameObject boss = Selection.activeGameObject;
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            boss == null ||
            EditorUtility.IsPersistent(boss) ||
            boss.scene != scene)
        {
            EditorUtility.DisplayDialog(
                "Aula 4",
                "Pare o Play Mode e selecione o Imperador_Rubro na cena ativa.",
                "OK");
            return;
        }

        GameObject player = EncontrarPlayer(scene);
        if (player == null)
        {
            Debug.LogError("Não encontrei um objeto com a tag Player na cena ativa.", boss);
            return;
        }

        GameObject guardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GuardPrefabPath);
        if (guardPrefab == null)
        {
            Debug.LogError($"Prefab da Sentinela não encontrado: {GuardPrefabPath}", boss);
            return;
        }

        if (!TryLoadOrCreateSupportPrefabs(out GameObject spikePrefab, out GameObject corePrefab))
        {
            return;
        }

        AnimatorController animatorController = CriarOuConfigurarAnimatorController();
        if (animatorController == null)
        {
            return;
        }

        Undo.SetCurrentGroupName("Montar Boss da Aula 4");
        int undoGroup = Undo.GetCurrentGroup();

        NavMeshAgent agent = boss.GetComponent<NavMeshAgent>();
        if (agent == null)
        {
            agent = Undo.AddComponent<NavMeshAgent>(boss);
        }
        else
        {
            Undo.RecordObject(agent, "Configurar NavMeshAgent do boss");
        }

        agent.speed = 3.5f;
        agent.updateRotation = false;

        Health health = boss.GetComponent<Health>();
        if (health == null)
        {
            health = Undo.AddComponent<Health>(boss);
        }
        else
        {
            Undo.RecordObject(health, "Configurar Health do boss");
        }

        health.maxHealth = 850;
        health.invulnerable = false;

        CapsuleCollider capsule = boss.GetComponent<CapsuleCollider>();
        if (capsule == null)
        {
            capsule = Undo.AddComponent<CapsuleCollider>(boss);
        }
        Bounds corpo = ConfigurarCorpo(boss, capsule, agent);

        // O próprio chefe não pode abrir um buraco no NavMesh onde está parado.
        NavMeshModifier modifier = boss.GetComponent<NavMeshModifier>();
        if (modifier == null)
        {
            modifier = Undo.AddComponent<NavMeshModifier>(boss);
        }
        else
        {
            Undo.RecordObject(modifier, "Ignorar boss no bake");
        }

        modifier.ignoreFromBuild = true;
        EditorUtility.SetDirty(modifier);

        Animator animator = boss.GetComponentInChildren<Animator>(true);
        if (animator == null)
        {
            Debug.LogError("O objeto selecionado não contém Animator para receber Boss.controller.", boss);
            Undo.RevertAllDownToGroup(undoGroup);
            return;
        }

        Undo.RecordObject(animator, "Atribuir Boss.controller");
        animator.runtimeAnimatorController = animatorController;
        // Quem move o chefe é o NavMeshAgent, não o clipe Running.
        animator.applyRootMotion = false;

        BossController controller = boss.GetComponent<BossController>();
        if (controller == null)
        {
            controller = Undo.AddComponent<BossController>(boss);
        }
        else
        {
            Undo.RecordObject(controller, "Configurar BossController");
        }

        controller.animator = animator;
        controller.health = health;
        controller.agent = agent;
        controller.player = player.transform;
        controller.spikePrefab = spikePrefab;
        controller.guardPrefab = guardPrefab;
        controller.corePrefab = corePrefab;
        controller.summonPoints = CriarSummonPoints(scene, boss.transform, corpo, capsule);
        controller.wakeUp = true;

        NavMeshSurface surface = EncontrarOuCriarNavMeshSurface(scene);
        if (surface == null)
        {
            Debug.LogError("Não foi possível criar ou localizar NavMeshSurface para refazer o bake.", boss);
            Undo.RevertAllDownToGroup(undoGroup);
            return;
        }

        Physics.SyncTransforms();
        surface.BuildNavMesh();
        EditorUtility.SetDirty(surface);
        EditorUtility.SetDirty(agent);
        EditorUtility.SetDirty(health);
        EditorUtility.SetDirty(capsule);
        EditorUtility.SetDirty(animator);
        EditorUtility.SetDirty(controller);
        PrefabUtility.RecordPrefabInstancePropertyModifications(agent);
        PrefabUtility.RecordPrefabInstancePropertyModifications(health);
        PrefabUtility.RecordPrefabInstancePropertyModifications(capsule);
        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = boss;
        Debug.Log("Boss montado: componentes e referências configurados, Animator ligado e NavMesh refeito.", boss);
    }

    [MenuItem("Bip_project/Aula 4/Montar Boss", true)]
    private static bool ValidarMontarBoss()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode &&
               Selection.activeGameObject != null &&
               !EditorUtility.IsPersistent(Selection.activeGameObject);
    }

    private static bool TryLoadOrCreateSupportPrefabs(
        out GameObject spikePrefab,
        out GameObject corePrefab)
    {
        // Sempre refaz os dois prefabs; sobrescrever mantém o GUID, então
        // referências já ligadas continuam valendo.
        spikePrefab = null;
        corePrefab = null;
        if ((AssetDatabase.LoadMainAssetAtPath(SpikePrefabPath) != null &&
             AssetDatabase.LoadAssetAtPath<GameObject>(SpikePrefabPath) == null) ||
            (AssetDatabase.LoadMainAssetAtPath(CorePrefabPath) != null &&
             AssetDatabase.LoadAssetAtPath<GameObject>(CorePrefabPath) == null))
        {
            Debug.LogError("Há um asset incompatível em SpikeMarker.prefab ou Nucleo.prefab; nenhum foi sobrescrito.");
            return false;
        }

        Material spikeMaterial = LoadOrCreateMaterial(
            SpikeMaterialPath,
            new Color(0.8f, 0.05f, 0.04f),
            Color.black);
        Material coreMaterial = LoadOrCreateMaterial(
            CoreMaterialPath,
            new Color(0.1f, 1f, 1f),
            new Color(0.05f, 1f, 1f));
        if (spikeMaterial == null || coreMaterial == null)
        {
            return false;
        }

        spikePrefab = CriarPrefabSpikeMarker(spikeMaterial);
        corePrefab = CriarPrefabNucleo(coreMaterial);

        AssetDatabase.SaveAssets();
        return spikePrefab != null && corePrefab != null;
    }

    private static Material LoadOrCreateMaterial(string path, Color color, Color emission)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        if (AssetDatabase.LoadMainAssetAtPath(path) != null)
        {
            Debug.LogError($"Existe um asset incompatível no caminho {path}; ele não foi sobrescrito.");
            return null;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        if (shader == null)
        {
            Debug.LogError("Não encontrei um shader Lit para os materiais do boss.");
            return null;
        }

        material = new Material(shader);
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        if (material.HasProperty("_Color"))
        {
            material.SetColor("_Color", color);
        }

        if (emission.maxColorComponent > 0f && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
        }

        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static GameObject CriarPrefabSpikeMarker(Material material)
    {
        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        root.name = "SpikeMarker";
        root.transform.localScale = new Vector3(1.2f, 0.04f, 1.2f);
        RemoverCollider(root);
        root.GetComponent<Renderer>().sharedMaterial = material;

        // Spikes desfaz o achatamento do disco, senão os espinhos herdariam
        // a escala Y de 0,04 e ficariam invisíveis.
        GameObject spikes = new GameObject("Spikes");
        spikes.transform.SetParent(root.transform, false);
        Vector3 s = root.transform.localScale;
        spikes.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
        spikes.SetActive(false);
        SpikeMarker marker = root.AddComponent<SpikeMarker>();
        marker.spikeVisual = spikes;

        // Um espinho central e seis em volta, em metros reais.
        var lista = new System.Collections.Generic.List<Vector3> { Vector3.zero };
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f;
            lista.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.45f);
        }

        for (int i = 0; i < lista.Count; i++)
        {
            float altura = i == 0 ? 1.4f : 0.9f;
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = $"Spike_{i + 1}";
            visual.transform.SetParent(spikes.transform, false);
            visual.transform.localPosition = lista[i] + Vector3.up * (altura * 0.5f);
            visual.transform.localRotation = Quaternion.Euler(0f, 45f + i * 20f, 0f);
            visual.transform.localScale = new Vector3(0.22f, altura, 0.22f);
            visual.GetComponent<Renderer>().sharedMaterial = material;
            RemoverCollider(visual);
        }

        return SavePrefabAsset(root, SpikePrefabPath);
    }

    private static GameObject CriarPrefabNucleo(Material material)
    {
        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        root.name = "Nucleo";
        root.transform.localScale = Vector3.one * 0.8f;
        root.GetComponent<Renderer>().sharedMaterial = material;
        RemoverCollider(root);
        return SavePrefabAsset(root, CorePrefabPath);
    }

    private static GameObject SavePrefabAsset(GameObject root, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
        if (prefab == null)
        {
            Debug.LogError($"Não foi possível criar o prefab {path}.");
        }

        return prefab;
    }

    private static AnimatorController CriarOuConfigurarAnimatorController()
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(BossAnimatorPath);
        if (controller == null)
        {
            if (AssetDatabase.LoadMainAssetAtPath(BossAnimatorPath) != null)
            {
                Debug.LogError($"Existe um asset incompatível em {BossAnimatorPath}; ele não foi sobrescrito.");
                return null;
            }

            controller = AnimatorController.CreateAnimatorControllerAtPath(BossAnimatorPath);
        }

        if (controller == null || controller.layers.Length == 0)
        {
            Debug.LogError($"Não foi possível criar ou carregar {BossAnimatorPath}.");
            return null;
        }

        foreach (AnimatorControllerParameter parameter in controller.parameters.ToArray())
        {
            controller.RemoveParameter(parameter);
        }

        AnimatorControllerLayer[] layers = controller.layers;
        AnimatorStateMachine stateMachine = layers[0].stateMachine;
        foreach (AnimatorStateTransition transition in stateMachine.anyStateTransitions)
        {
            stateMachine.RemoveAnyStateTransition(transition);
        }

        foreach (ChildAnimatorState child in stateMachine.states)
        {
            stateMachine.RemoveState(child.state);
        }

        foreach (ChildAnimatorStateMachine child in stateMachine.stateMachines)
        {
            stateMachine.RemoveStateMachine(child.stateMachine);
        }

        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(BossModelPath)
            .OfType<AnimationClip>()
            .Where(clip => !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        // Estado padrão vazio: sem clipe, a animação procedural do chefe assume.
        AnimatorState defaultState = stateMachine.AddState("Idle");
        defaultState.writeDefaultValues = false;
        for (int i = 0; i < TriggerNames.Length; i++)
        {
            string triggerName = TriggerNames[i];
            controller.AddParameter(triggerName, AnimatorControllerParameterType.Trigger);
            AnimatorState state = stateMachine.AddState(triggerName);
            AnimationClip clip = EncontrarClip(clips, ClipAliases[i]);
            state.motion = clip;
            state.writeDefaultValues = false;

            // Terminado o clipe, volta ao Idle (a morte fica na pose final).
            if (clip != null && triggerName != "Death")
            {
                AnimatorStateTransition volta = state.AddTransition(defaultState);
                volta.hasExitTime = true;
                volta.exitTime = 1f;
                volta.duration = 0.15f;
            }

            AnimatorStateTransition transition = stateMachine.AddAnyStateTransition(state);
            transition.hasExitTime = false;
            transition.duration = 0.05f;
            transition.canTransitionToSelf = false;
            transition.AddCondition(AnimatorConditionMode.If, 0f, triggerName);

            if (clip == null)
            {
                Debug.LogWarning(
                    $"Não encontrei clipe de {triggerName} no FBX do Imperador; o estado ficará vazio. " +
                    $"Clipes disponíveis: {string.Join(", ", clips.Select(item => item.name))}",
                    controller);
            }
        }

        stateMachine.defaultState = defaultState;
        layers[0].stateMachine = stateMachine;
        controller.layers = layers;
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    private static AnimationClip EncontrarClip(AnimationClip[] clips, string[] aliases)
    {
        foreach (string alias in aliases)
        {
            AnimationClip clip = clips.FirstOrDefault(candidate =>
                NormalizarNome(candidate.name).Contains(NormalizarNome(alias)));
            if (clip != null)
            {
                return clip;
            }
        }

        return null;
    }

    private static string NormalizarNome(string value)
    {
        char[] chars = value.ToLowerInvariant()
            .Where(char.IsLetterOrDigit)
            .ToArray();
        return new string(chars);
    }

    private static Transform[] CriarSummonPoints(Scene scene, Transform boss, Bounds corpo, CapsuleCollider capsule)
    {
        GameObject arena = EncontrarNaCena(scene, "Arena_Forja");
        Transform parent = arena != null ? arena.transform : boss.parent;
        Transform group = parent != null ? parent.Find("Boss_SummonPoints") : null;
        if (group == null)
        {
            GameObject groupObject = new GameObject("Boss_SummonPoints");
            SceneManager.MoveGameObjectToScene(groupObject, scene);
            Undo.RegisterCreatedObjectUndo(groupObject, "Criar grupo de summon points");
            Undo.SetTransformParent(groupObject.transform, parent, "Organizar summon points na arena");
            group = groupObject.transform;
        }

        // Um de cada lado do chefe, 3 m além da borda do corpo, no chão da arena.
        float raioMundo = capsule.radius * Mathf.Max(
            Mathf.Abs(boss.lossyScale.x), Mathf.Abs(boss.lossyScale.z));
        float lado = raioMundo + 3f;
        Vector3 pes = new Vector3(boss.position.x, corpo.min.y, boss.position.z);
        Collider arenaCollider = arena != null ? arena.GetComponent<Collider>() : null;
        Vector3[] offsets =
        {
            -boss.right * lado,
            boss.right * lado
        };
        Transform[] points = new Transform[offsets.Length];
        for (int i = 0; i < points.Length; i++)
        {
            Transform point = group.Find($"SummonPoint_{i + 1}");
            if (point == null)
            {
                GameObject pointObject = new GameObject($"SummonPoint_{i + 1}");
                Undo.RegisterCreatedObjectUndo(pointObject, "Criar summon point");
                Undo.SetTransformParent(pointObject.transform, group, "Adicionar summon point");
                point = pointObject.transform;
            }

            Vector3 posicao = pes + offsets[i];
            if (arenaCollider != null)
            {
                // Dentro da arena, com 1 m de folga da borda.
                Bounds b = arenaCollider.bounds;
                posicao.x = Mathf.Clamp(posicao.x, b.min.x + 1f, b.max.x - 1f);
                posicao.z = Mathf.Clamp(posicao.z, b.min.z + 1f, b.max.z - 1f);
                posicao.y = b.max.y;
            }

            Undo.RecordObject(point, "Posicionar summon point");
            point.position = posicao;
            points[i] = point;
        }

        return points;
    }

    private static NavMeshSurface EncontrarOuCriarNavMeshSurface(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            NavMeshSurface existing = root.GetComponentInChildren<NavMeshSurface>(true);
            if (existing != null)
            {
                Undo.RecordObject(existing, "Refazer bake da NavMesh");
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

    // Cápsula sólida e NavMeshAgent do tamanho real do corpo. Mede pelos
    // vértices da malha (o bounds do SkinnedMeshRenderer vem inflado).
    private static Bounds ConfigurarCorpo(GameObject boss, CapsuleCollider capsule, NavMeshAgent agent)
    {
        Undo.RecordObject(capsule, "Configurar CapsuleCollider do boss");
        Transform t = boss.transform;
        float lossyY = Mathf.Max(0.0001f, Mathf.Abs(t.lossyScale.y));
        float lossyXZ = Mathf.Max(0.0001f, Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.z)));

        if (!HitboxSetup.TentarMedirCorpo(boss, out Bounds corpo))
        {
            Debug.LogWarning("Não consegui medir o corpo do boss; usando uma cápsula padrão de 3 m.", boss);
            corpo = new Bounds(t.position + Vector3.up * 1.5f * lossyY, new Vector3(1.2f, 3f, 1.2f) * lossyY);
        }

        float altura = corpo.size.y / lossyY;
        float raio = Mathf.Clamp(Mathf.Min(corpo.size.x, corpo.size.z) * 0.5f / lossyXZ, 0.1f, altura * 0.5f);
        capsule.direction = 1;
        capsule.isTrigger = false;
        capsule.center = t.InverseTransformPoint(corpo.center);
        capsule.radius = raio;
        capsule.height = Mathf.Max(altura, raio * 2f);
        capsule.enabled = true;

        // Raio e altura do agente são locais: o Unity os multiplica pela escala.
        agent.baseOffset = 0f;
        agent.radius = raio;
        agent.height = capsule.height;
        return corpo;
    }

    private static void RemoverCollider(GameObject target)
    {
        Collider collider = target.GetComponent<Collider>();
        if (collider != null)
        {
            UnityEngine.Object.DestroyImmediate(collider);
        }
    }

    private static GameObject EncontrarPlayer(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
            {
                if (item.CompareTag("Player"))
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
