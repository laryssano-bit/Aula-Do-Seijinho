using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditorInternal;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class Aula3Setup
{
    private const string NavMeshObjectName = "NavMesh";
    private const string ObstaclePrefix = "Caixa_";
    private const string SentinelMaterialPath =
        "Assets/_Project/Art/Enemies/Sentinela_Rubro/Materials/" +
        "Meshy_AI_Evil_Chibi_Robot_20261127_animated_unity_humanoid_Running.mat";
    private const string SentinelPrefabPath = "Assets/_Project/Prefabs/Sentinela.prefab";

    [MenuItem("Bip_project/Aula 3/Gerar NavMesh")]
    private static void GerarNavMesh()
    {
        if (!PodeEditarCena())
        {
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("Abra uma cena antes de gerar o NavMesh.");
            return;
        }

        Undo.SetCurrentGroupName("Gerar NavMesh da cena");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject navMeshObject = EncontrarObjetoNaCena(scene, NavMeshObjectName);
        if (navMeshObject == null)
        {
            navMeshObject = new GameObject(NavMeshObjectName);
            Undo.RegisterCreatedObjectUndo(navMeshObject, "Criar objeto NavMesh");
            SceneManager.MoveGameObjectToScene(navMeshObject, scene);
        }

        NavMeshSurface surface = navMeshObject.GetComponent<NavMeshSurface>();
        if (surface == null)
        {
            surface = Undo.AddComponent<NavMeshSurface>(navMeshObject);
        }
        else
        {
            Undo.RecordObject(surface, "Configurar NavMeshSurface");
        }

        surface.collectObjects = CollectObjects.All;
        EditorUtility.SetDirty(surface);

        int configuredBoxes = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            foreach (Transform item in transforms)
            {
                if (!item.name.StartsWith(ObstaclePrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                NavMeshObstacle obstacle = item.GetComponent<NavMeshObstacle>();
                if (obstacle == null)
                {
                    obstacle = Undo.AddComponent<NavMeshObstacle>(item.gameObject);
                }
                else
                {
                    Undo.RecordObject(obstacle, "Configurar obstáculo do NavMesh");
                }

                obstacle.carving = true;
                obstacle.enabled = true;
                EditorUtility.SetDirty(obstacle);
                configuredBoxes++;
            }
        }

        surface.BuildNavMesh();
        EditorUtility.SetDirty(navMeshObject);
        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = navMeshObject;
        Debug.Log($"NavMesh gerado. {configuredBoxes} caixas configuradas com NavMeshObstacle e Carve.", navMeshObject);
    }

    [MenuItem("Bip_project/Aula 3/Gerar NavMesh", true)]
    private static bool ValidarGerarNavMesh()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem("Bip_project/Aula 3/Criar Rotas e Sentinelas")]
    private static void CriarRotasESentinelas()
    {
        if (!PodeEditarCena())
        {
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("Abra uma cena antes de criar as rotas e sentinelas.");
            return;
        }

        GameObject[] selectedObjects = Selection.gameObjects;
        if (selectedObjects.Length != 2 ||
            selectedObjects[0] == null ||
            selectedObjects[1] == null ||
            selectedObjects[0] == selectedObjects[1] ||
            !selectedObjects[0].scene.IsValid() ||
            !selectedObjects[1].scene.IsValid() ||
            selectedObjects[0].scene != scene ||
            selectedObjects[1].scene != scene ||
            EditorUtility.IsPersistent(selectedObjects[0]) ||
            EditorUtility.IsPersistent(selectedObjects[1]))
        {
            EditorUtility.DisplayDialog(
                "Aula 3",
                "Selecione exatamente dois objetos de sentinela na cena ativa antes de executar este menu.",
                "OK");
            return;
        }

        GameObject patio = EncontrarObjetoNaCena(scene, "Zona2_Patio");
        if (patio == null || !TryGetGroundBounds(patio, out Bounds groundBounds))
        {
            Debug.LogError("Não encontrei Zona2_Patio ou não foi possível localizar o piso do pátio.");
            EditorUtility.DisplayDialog(
                "Aula 3",
                "Não encontrei Zona2_Patio ou seu piso. Abra a cena do jogo e verifique os colliders do pátio.",
                "OK");
            return;
        }

        int enemyLayer = GarantirLayerEnemy();
        if (enemyLayer < 0)
        {
            return;
        }

        GarantirTagEnemy();

        Undo.SetCurrentGroupName("Criar rotas e sentinelas");
        int undoGroup = Undo.GetCurrentGroup();
        GameObject sentinelA = Selection.activeGameObject == selectedObjects[1]
            ? selectedObjects[1]
            : selectedObjects[0];
        GameObject sentinelB = sentinelA == selectedObjects[0]
            ? selectedObjects[1]
            : selectedObjects[0];
        Transform routeA = CriarRota(patio.transform, "Route_A", new[]
        {
            new Vector2(0.20f, 0.25f),
            new Vector2(0.20f, 0.75f),
            new Vector2(0.38f, 0.75f),
            new Vector2(0.38f, 0.25f)
        }, "A", groundBounds);
        Transform routeB = CriarRota(patio.transform, "Route_B", new[]
        {
            new Vector2(0.47f, 0.25f),
            new Vector2(0.60f, 0.50f),
            new Vector2(0.47f, 0.75f)
        }, "B", groundBounds);

        if (routeA == null || routeB == null ||
            routeA.Find("WP_A1") == null ||
            routeB.Find("WP_B1") == null ||
            !ConfigurarSentinela(sentinelA, "Sentinela_A", routeA, enemyLayer) ||
            !ConfigurarSentinela(sentinelB, "Sentinela_B", routeB, enemyLayer))
        {
            Undo.RevertAllDownToGroup(undoGroup);
            return;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undoGroup);
        Selection.objects = selectedObjects;
        Debug.Log("Rotas Route_A e Route_B criadas; Sentinela_A e Sentinela_B configurados nos primeiros waypoints.");
    }

    [MenuItem("Bip_project/Aula 3/Criar Rotas e Sentinelas", true)]
    private static bool ValidarCriarRotasESentinelas()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem("Bip_project/Aula 3/Ligar Sentinelas")]
    private static void LigarSentinelas()
    {
        if (!PodeEditarCena())
        {
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("Abra uma cena antes de ligar as sentinelas.");
            return;
        }

        GameObject sentinelA = EncontrarObjetoNaCena(scene, "Sentinela_A");
        GameObject sentinelB = EncontrarObjetoNaCena(scene, "Sentinela_B");
        Transform routeA = EncontrarObjetoNaCena(scene, "Route_A")?.transform;
        Transform routeB = EncontrarObjetoNaCena(scene, "Route_B")?.transform;
        int defaultLayer = LayerMask.NameToLayer("Default");

        if (sentinelA == null || sentinelB == null ||
            !RotaValida(routeA, "WP_A1", "WP_A2", "WP_A3", "WP_A4") ||
            !RotaValida(routeB, "WP_B1", "WP_B2", "WP_B3") ||
            defaultLayer < 0)
        {
            Debug.LogError(
                "Não foi possível ligar as sentinelas. Verifique Sentinela_A, Sentinela_B, " +
                "Route_A/WP_A1–WP_A4, Route_B/WP_B1–WP_B3 e a layer Default.");
            return;
        }

        Undo.SetCurrentGroupName("Ligar sentinelas");
        int undoGroup = Undo.GetCurrentGroup();
        ConfigurarGuardAI(sentinelA, routeA, defaultLayer);
        ConfigurarGuardAI(sentinelB, routeB, defaultLayer);
        if (!ConfigurarMaterialSentinela(sentinelB))
        {
            Undo.RevertAllDownToGroup(undoGroup);
            return;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undoGroup);

        Debug.Log(
            "GuardAI ligado: Sentinela_A → Route_A e Sentinela_B → Route_B. " +
            "Obstacle Mask configurada somente para Default; textura da Sentinela_B aplicada.");
    }

    [MenuItem("Bip_project/Aula 3/Ligar Sentinelas", true)]
    private static bool ValidarLigarSentinelas()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem("Bip_project/Aula 3/Configurar Hitboxes e Respawn")]
    private static void ConfigurarHitboxesERespawn()
    {
        if (!PodeEditarCena())
        {
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        GameObject player = EncontrarPlayerNaCena(scene);
        GameObject[] sentinels =
        {
            EncontrarObjetoNaCena(scene, "Sentinela_A"),
            EncontrarObjetoNaCena(scene, "Sentinela_B"),
            EncontrarObjetoNaCena(scene, "Sentinela_C"),
            EncontrarObjetoNaCena(scene, "Sentinela_D")
        };
        int playerLayer = LayerMask.NameToLayer("Player");
        int enemyLayer = GarantirLayerEnemy();

        if (player == null ||
            player.GetComponent<CharacterController>() == null ||
            player.GetComponent<PlayerMovement>() == null ||
            playerLayer < 0 ||
            enemyLayer < 0 ||
            sentinels[0] == null ||
            sentinels[1] == null)
        {
            Debug.LogError(
                "Verifique o Bip (tag Player, PlayerMovement e CharacterController), a layer Player " +
                "e as sentinelas Sentinela_A e Sentinela_B.");
            return;
        }

        foreach (GameObject sentinel in sentinels)
        {
            if (sentinel != null && sentinel.GetComponent<NavMeshAgent>() == null)
            {
                Debug.LogError($"A {sentinel.name} precisa de NavMeshAgent.", sentinel);
                return;
            }
        }

        PlayerCombat playerCombat = player.GetComponent<PlayerCombat>();
        if (playerCombat == null)
        {
            playerCombat = player.GetComponentInChildren<PlayerCombat>(true);
        }
        PlayerAimCombat playerAimCombat = player.GetComponent<PlayerAimCombat>();
        if (playerAimCombat == null)
        {
            playerAimCombat = player.GetComponentInChildren<PlayerAimCombat>(true);
        }

        if (playerCombat == null && playerAimCombat == null)
        {
            Debug.LogError(
                "O Bip precisa de PlayerCombat ou PlayerAimCombat para usar a hitbox de ataque existente. " +
                "Execute Bip_project > Aula 2 > Preparar Combate ou Montar Mira.",
                player);
            return;
        }

        Undo.SetCurrentGroupName("Configurar hitboxes e respawn");
        int undoGroup = Undo.GetCurrentGroup();
        GarantirTagEnemy();
        Undo.RecordObject(player, "Configurar raiz do Bip");
        player.tag = "Player";
        player.layer = playerLayer;

        Health playerHealth = player.GetComponent<Health>();
        if (playerHealth == null)
        {
            playerHealth = Undo.AddComponent<Health>(player);
        }
        else
        {
            Undo.RecordObject(playerHealth, "Configurar vida do Bip");
        }

        if (playerHealth.maxHealth <= 0)
        {
            playerHealth.maxHealth = 100;
        }
        playerHealth.invulnerable = false;

        CharacterController playerController = player.GetComponent<CharacterController>();
        PlayerMovement playerMovement = player.GetComponent<PlayerMovement>();
        PlayerRespawn respawn = player.GetComponent<PlayerRespawn>();
        if (respawn == null)
        {
            respawn = Undo.AddComponent<PlayerRespawn>(player);
        }
        else
        {
            Undo.RecordObject(respawn, "Configurar retorno do Bip ao início");
        }

        respawn.health = playerHealth;
        respawn.characterController = playerController;
        respawn.playerMovement = playerMovement;
        EditorUtility.SetDirty(playerHealth);
        EditorUtility.SetDirty(respawn);
        PrefabUtility.RecordPrefabInstancePropertyModifications(playerHealth);
        PrefabUtility.RecordPrefabInstancePropertyModifications(respawn);

        if (playerCombat != null)
        {
            Undo.RecordObject(playerCombat, "Configurar hitbox do Bip");
            playerCombat.ownerRoot = player.transform;
            if (playerCombat.hitPoint == null)
            {
                playerCombat.hitPoint = EncontrarOuCriarPontoHitbox(player.transform, "HitPoint");
                playerCombat.hitPoint.localPosition = new Vector3(0f, 1f, 1f);
            }

            playerCombat.meleeHitboxSize = new Vector3(1.6f, 1.8f, 1.4f);
            EditorUtility.SetDirty(playerCombat);
            PrefabUtility.RecordPrefabInstancePropertyModifications(playerCombat);
        }

        if (playerAimCombat != null)
        {
            Undo.RecordObject(playerAimCombat, "Configurar hitbox do Bip");
            playerAimCombat.ownerRoot = player.transform;
            if (playerAimCombat.hitPoint == null)
            {
                playerAimCombat.hitPoint = EncontrarOuCriarPontoHitbox(player.transform, "HitPoint");
                playerAimCombat.hitPoint.localPosition = new Vector3(0f, 1f, 1f);
            }

            playerAimCombat.meleeHitboxSize = new Vector3(1.6f, 1.8f, 1.4f);
            EditorUtility.SetDirty(playerAimCombat);
            PrefabUtility.RecordPrefabInstancePropertyModifications(playerAimCombat);
        }

        int configuredSentinels = 0;
        foreach (GameObject sentinel in sentinels)
        {
            if (sentinel == null)
            {
                continue;
            }

            Undo.RecordObject(sentinel, $"Configurar layer de {sentinel.name}");
            sentinel.tag = "Enemy";
            sentinel.layer = enemyLayer;
            PrefabUtility.RecordPrefabInstancePropertyModifications(sentinel);

            ConfigurarVidaSentinela(sentinel);

            GuardAI guardAI = sentinel.GetComponent<GuardAI>();
            if (guardAI == null)
            {
                guardAI = Undo.AddComponent<GuardAI>(sentinel);
            }
            else
            {
                Undo.RecordObject(guardAI, $"Configurar hitbox de {sentinel.name}");
            }

            NavMeshAgent agent = sentinel.GetComponent<NavMeshAgent>();
            Transform route = EncontrarObjetoNaCena(scene, $"Route_{sentinel.name[sentinel.name.Length - 1]}")?.transform;
            if (route == null)
            {
                Debug.LogError($"Não encontrei a rota de {sentinel.name}.", sentinel);
                Undo.RevertAllDownToGroup(undoGroup);
                return;
            }

            guardAI.agent = agent;
            agent.enabled = true;
            guardAI.animator = sentinel.GetComponentInChildren<Animator>(true);
            guardAI.player = player.transform;
            guardAI.patrolRoute = route;
            guardAI.enabled = true;
            guardAI.attackDamage = 10;
            guardAI.attackInterval = 1.5f;
            guardAI.attackHitboxMask = 1 << playerLayer;
            guardAI.attackHitboxOffset = new Vector3(0f, 0.9f, 1f);
            guardAI.attackHitboxSize = new Vector3(1.5f, 1.8f, 1.8f);

            if (!ConfigurarHitboxCorporalSentinela(sentinel))
            {
                Undo.RevertAllDownToGroup(undoGroup);
                return;
            }

            EditorUtility.SetDirty(guardAI);
            PrefabUtility.RecordPrefabInstancePropertyModifications(guardAI);
            configuredSentinels++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undoGroup);
        Debug.Log(
            $"Hitbox de ataque configurada para {configuredSentinels} sentinelas (10 de dano a cada 1,5 s). " +
            "Hitbox corpo a corpo do Bip configurada; ao chegar a zero de vida, ele volta ao ponto inicial com vida cheia.",
            player);
    }

    [MenuItem("Bip_project/Aula 3/Configurar Hitboxes e Respawn", true)]
    private static bool ValidarConfigurarHitboxesERespawn()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem("Bip_project/Aula 3/Criar e Ativar Hitboxes das Sentinelas")]
    private static void CriarEAtivarHitboxesDasSentinelas()
    {
        if (!PodeEditarCena())
        {
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("Abra uma cena antes de criar as hitboxes das sentinelas.");
            return;
        }

        List<GameObject> sentinels = new List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
            {
                if (item.name.StartsWith("Sentinela_", StringComparison.Ordinal))
                {
                    sentinels.Add(item.gameObject);
                }
            }
        }

        if (sentinels.Count == 0)
        {
            Debug.LogError("Não encontrei objetos Sentinela_* na cena ativa.");
            return;
        }

        Undo.SetCurrentGroupName("Criar e ativar hitboxes das sentinelas");
        int undoGroup = Undo.GetCurrentGroup();
        foreach (GameObject sentinel in sentinels)
        {
            if (!ConfigurarHitboxCorporalSentinela(sentinel))
            {
                Undo.RevertAllDownToGroup(undoGroup);
                return;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undoGroup);
        Debug.Log(
            $"Hitboxes corporais criadas e ativadas para {sentinels.Count} sentinelas.",
            sentinels[0]);
    }

    [MenuItem("Bip_project/Aula 3/Criar e Ativar Hitboxes das Sentinelas", true)]
    private static bool ValidarCriarEAtivarHitboxesDasSentinelas()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static GameObject EncontrarPlayerNaCena(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded)
        {
            return null;
        }

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
            {
                if (item.gameObject.activeInHierarchy && item.CompareTag("Player"))
                {
                    return item.gameObject;
                }
            }
        }

        return null;
    }

    private static Transform EncontrarOuCriarPontoHitbox(Transform parent, string pointName)
    {
        Transform point = parent.Find(pointName);
        if (point != null)
        {
            return point;
        }

        GameObject pointObject = new GameObject(pointName);
        Undo.RegisterCreatedObjectUndo(pointObject, $"Criar {pointName} do Bip");
        Undo.SetTransformParent(pointObject.transform, parent, $"Adicionar {pointName} ao Bip");
        return pointObject.transform;
    }

    private static bool ConfigurarHitboxCorporalSentinela(GameObject sentinel)
    {
        Renderer[] renderers = sentinel.GetComponentsInChildren<Renderer>(true);
        bool foundRenderer = false;
        Bounds bounds = default;
        foreach (Renderer renderer in renderers)
        {
            if (!renderer.enabled)
            {
                continue;
            }

            if (!foundRenderer)
            {
                bounds = renderer.bounds;
                foundRenderer = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        if (!foundRenderer || bounds.size.y <= Mathf.Epsilon)
        {
            Debug.LogError($"Não encontrei um Renderer válido para criar a hitbox de {sentinel.name}.", sentinel);
            return false;
        }

        CapsuleCollider hitbox = sentinel.GetComponent<CapsuleCollider>();
        if (hitbox == null)
        {
            hitbox = Undo.AddComponent<CapsuleCollider>(sentinel);
        }
        else
        {
            Undo.RecordObject(hitbox, $"Configurar hitbox corporal de {sentinel.name}");
        }

        Vector3 scale = sentinel.transform.lossyScale;
        float scaleX = Mathf.Max(Mathf.Abs(scale.x), 0.0001f);
        float scaleY = Mathf.Max(Mathf.Abs(scale.y), 0.0001f);
        float scaleZ = Mathf.Max(Mathf.Abs(scale.z), 0.0001f);
        hitbox.direction = 1;
        hitbox.center = sentinel.transform.InverseTransformPoint(bounds.center);
        hitbox.radius = Mathf.Max(bounds.size.x / scaleX, bounds.size.z / scaleZ) * 0.3f;
        hitbox.radius = Mathf.Max(hitbox.radius, 0.05f);
        hitbox.height = Mathf.Max(bounds.size.y / scaleY, hitbox.radius * 2f);
        hitbox.isTrigger = false;
        hitbox.enabled = true;
        EditorUtility.SetDirty(hitbox);
        PrefabUtility.RecordPrefabInstancePropertyModifications(hitbox);
        return true;
    }

    [MenuItem("Bip_project/Aula 3/Criar Prefab e Mais Sentinelas")]
    private static void CriarPrefabEMaisSentinelas()
    {
        if (!PodeEditarCena())
        {
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("Abra uma cena antes de criar o prefab e as sentinelas adicionais.");
            return;
        }

        GameObject patio = EncontrarObjetoNaCena(scene, "Zona2_Patio");
        GameObject sentinelA = EncontrarObjetoNaCena(scene, "Sentinela_A");
        GameObject sentinelB = EncontrarObjetoNaCena(scene, "Sentinela_B");
        Transform routeA = EncontrarObjetoNaCena(scene, "Route_A")?.transform;
        Transform routeB = EncontrarObjetoNaCena(scene, "Route_B")?.transform;
        if (patio == null ||
            sentinelA == null ||
            sentinelB == null ||
            !RotaValida(routeA, "WP_A1", "WP_A2", "WP_A3", "WP_A4") ||
            !RotaValida(routeB, "WP_B1", "WP_B2", "WP_B3") ||
            !TryGetGroundBounds(patio, out Bounds groundBounds))
        {
            Debug.LogError(
                "Verifique Zona2_Patio, Sentinela_A, Sentinela_B, Route_A/WP_A1–WP_A4 " +
                "e Route_B/WP_B1–WP_B3 antes de executar esta configuração.");
            return;
        }

        int enemyLayer = GarantirLayerEnemy();
        int defaultLayer = LayerMask.NameToLayer("Default");
        if (enemyLayer < 0 || defaultLayer < 0)
        {
            return;
        }

        GarantirTagEnemy();
        if (!AssetDatabase.IsValidFolder("Assets/_Project/Prefabs"))
        {
            Debug.LogError("A pasta Assets/_Project/Prefabs não existe.");
            return;
        }

        Undo.SetCurrentGroupName("Criar prefab e mais sentinelas");
        int undoGroup = Undo.GetCurrentGroup();

        Transform routeC = CriarRota(patio.transform, "Route_C", new[]
        {
            new Vector2(0.15f, 0.78f),
            new Vector2(0.15f, 0.95f),
            new Vector2(0.40f, 0.95f),
            new Vector2(0.40f, 0.78f)
        }, "C", groundBounds);
        Transform routeD = CriarRota(patio.transform, "Route_D", new[]
        {
            new Vector2(0.60f, 0.78f),
            new Vector2(0.60f, 0.95f),
            new Vector2(0.85f, 0.95f),
            new Vector2(0.85f, 0.78f)
        }, "D", groundBounds);

        if (!RotaValida(routeC, "WP_C1", "WP_C2", "WP_C3", "WP_C4") ||
            !RotaValida(routeD, "WP_D1", "WP_D2", "WP_D3", "WP_D4") ||
            !ConfigurarSentinela(sentinelA, "Sentinela_A", routeA, enemyLayer) ||
            !ConfigurarMaterialSentinela(sentinelA))
        {
            Undo.RevertAllDownToGroup(undoGroup);
            return;
        }

        ConfigurarGuardAI(sentinelA, routeA, defaultLayer);
        GuardAI sourceGuard = sentinelA.GetComponent<GuardAI>();
        Undo.RecordObject(sourceGuard, "Salvar Sentinela sem rota no prefab");
        sourceGuard.patrolRoute = null;
        WaypointPatrol sourcePatrol = sentinelA.GetComponent<WaypointPatrol>();
        if (sourcePatrol != null)
        {
            Undo.RecordObject(sourcePatrol, "Salvar patrulha sem rota no prefab");
            sourcePatrol.route = null;
        }

        GameObject prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(
            sentinelA,
            SentinelPrefabPath,
            InteractionMode.UserAction,
            out bool prefabSaved);
        if (!prefabSaved || prefab == null)
        {
            Debug.LogError($"Não foi possível salvar o prefab em {SentinelPrefabPath}.", sentinelA);
            Undo.RevertAllDownToGroup(undoGroup);
            return;
        }

        ConfigurarSentinela(sentinelA, "Sentinela_A", routeA, enemyLayer);
        ConfigurarGuardAI(sentinelA, routeA, defaultLayer);

        GameObject replacementB = CriarOuReaproveitarInstanciaSentinela(
            prefab,
            sentinelB,
            sentinelB.transform.parent,
            "Sentinela_B",
            routeB,
            enemyLayer,
            defaultLayer,
            scene);
        GameObject sentinelC = CriarOuReaproveitarInstanciaSentinela(
            prefab,
            EncontrarObjetoNaCena(scene, "Sentinela_C"),
            patio.transform,
            "Sentinela_C",
            routeC,
            enemyLayer,
            defaultLayer,
            scene);
        GameObject sentinelD = CriarOuReaproveitarInstanciaSentinela(
            prefab,
            EncontrarObjetoNaCena(scene, "Sentinela_D"),
            patio.transform,
            "Sentinela_D",
            routeD,
            enemyLayer,
            defaultLayer,
            scene);

        if (replacementB == null || sentinelC == null || sentinelD == null)
        {
            Undo.RevertAllDownToGroup(undoGroup);
            return;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undoGroup);
        Selection.objects = new UnityEngine.Object[] { sentinelA, replacementB, sentinelC, sentinelD };
        Debug.Log(
            $"Prefab salvo em {SentinelPrefabPath}. Sentinela_B e novas sentinelas C/D ligadas " +
            "às rotas B/C/D; as rotas C e D cobrem o fundo do pátio.");
    }

    [MenuItem("Bip_project/Aula 3/Criar Prefab e Mais Sentinelas", true)]
    private static bool ValidarCriarPrefabEMaisSentinelas()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static GameObject CriarOuReaproveitarInstanciaSentinela(
        GameObject prefab,
        GameObject existing,
        Transform parent,
        string sentinelName,
        Transform route,
        int enemyLayer,
        int defaultLayer,
        Scene scene)
    {
        bool alreadyUsesPrefab = existing != null &&
            PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(existing) == SentinelPrefabPath;
        GameObject instance = alreadyUsesPrefab
            ? existing
            : PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
        if (instance == null)
        {
            Debug.LogError($"Não foi possível criar a instância {sentinelName} do prefab.", prefab);
            return null;
        }

        if (!alreadyUsesPrefab)
        {
            Undo.RegisterCreatedObjectUndo(instance, $"Criar {sentinelName} do prefab");
            Undo.SetTransformParent(instance.transform, parent, $"Colocar {sentinelName} na cena");
        }

        if (!ConfigurarSentinela(instance, sentinelName, route, enemyLayer))
        {
            if (!alreadyUsesPrefab)
            {
                Undo.DestroyObjectImmediate(instance);
            }

            return null;
        }

        ConfigurarGuardAI(instance, route, defaultLayer);
        if (!alreadyUsesPrefab && existing != null)
        {
            Undo.DestroyObjectImmediate(existing);
        }

        return instance;
    }

    private static bool RotaValida(Transform route, params string[] waypointNames)
    {
        if (route == null)
        {
            return false;
        }

        foreach (string waypointName in waypointNames)
        {
            if (route.Find(waypointName) == null)
            {
                return false;
            }
        }

        return true;
    }

    private static void ConfigurarGuardAI(GameObject sentinel, Transform route, int defaultLayer)
    {
        NavMeshAgent agent = sentinel.GetComponent<NavMeshAgent>();
        if (agent == null)
        {
            agent = Undo.AddComponent<NavMeshAgent>(sentinel);
        }

        GuardAI guardAI = sentinel.GetComponent<GuardAI>();
        if (guardAI == null)
        {
            guardAI = Undo.AddComponent<GuardAI>(sentinel);
        }
        else
        {
            Undo.RecordObject(guardAI, "Ligar GuardAI à rota");
        }

        guardAI.agent = agent;
        guardAI.animator = sentinel.GetComponentInChildren<Animator>(true);
        guardAI.patrolRoute = route;
        guardAI.obstacleMask = 1 << defaultLayer;
        guardAI.viewDistance = 12f;
        guardAI.viewAngle = 60f;
        guardAI.chaseSpeed = 4.5f;
        guardAI.attackInterval = 1.5f;
        guardAI.attackDamage = 10;

        ConfigurarVidaSentinela(sentinel);

        EditorUtility.SetDirty(agent);
        EditorUtility.SetDirty(guardAI);
        PrefabUtility.RecordPrefabInstancePropertyModifications(agent);
        PrefabUtility.RecordPrefabInstancePropertyModifications(guardAI);
    }

    private static void ConfigurarVidaSentinela(GameObject sentinel)
    {
        Health health = sentinel.GetComponent<Health>();
        if (health == null)
        {
            health = Undo.AddComponent<Health>(sentinel);
        }
        else
        {
            Undo.RecordObject(health, $"Configurar vida de {sentinel.name}");
        }

        health.maxHealth = 60;
        health.invulnerable = false;

        DisableOnDeath disableOnDeath = sentinel.GetComponent<DisableOnDeath>();
        if (disableOnDeath == null)
        {
            disableOnDeath = Undo.AddComponent<DisableOnDeath>(sentinel);
        }

        EditorUtility.SetDirty(health);
        EditorUtility.SetDirty(disableOnDeath);
        PrefabUtility.RecordPrefabInstancePropertyModifications(health);
        PrefabUtility.RecordPrefabInstancePropertyModifications(disableOnDeath);
        ConfigurarBarraVidaSentinela(sentinel, health);
    }

    private static void ConfigurarBarraVidaSentinela(GameObject sentinel, Health health)
    {
        Transform existingCanvas = sentinel.transform.Find("HealthBarCanvas");
        GameObject canvasObject = existingCanvas != null ? existingCanvas.gameObject : null;
        if (canvasObject == null)
        {
            canvasObject = new GameObject("HealthBarCanvas", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(canvasObject, "Criar barra de vida da sentinela");
            Undo.SetTransformParent(canvasObject.transform, sentinel.transform, "Anexar barra à sentinela");
            canvasObject.SetActive(false);
        }

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        if (canvas == null)
        {
            canvas = Undo.AddComponent<Canvas>(canvasObject);
        }
        else
        {
            Undo.RecordObject(canvas, "Configurar barra de vida da sentinela");
        }
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 10;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        Undo.RecordObject(canvasRect, "Posicionar barra de vida da sentinela");
        canvasRect.localScale = Vector3.one * 0.01f;
        canvasRect.sizeDelta = new Vector2(160f, 24f);
        canvasRect.localRotation = Quaternion.identity;

        Renderer[] renderers = sentinel.GetComponentsInChildren<Renderer>(true);
        bool foundRenderer = false;
        Bounds bounds = default;
        foreach (Renderer renderer in renderers)
        {
            if (!renderer.enabled || renderer.transform.IsChildOf(canvasObject.transform))
            {
                continue;
            }

            if (!foundRenderer)
            {
                bounds = renderer.bounds;
                foundRenderer = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        if (!foundRenderer)
        {
            Debug.LogError($"Não encontrei Renderer para posicionar a barra de {sentinel.name}.", sentinel);
            return;
        }

        canvasRect.position = bounds.center + Vector3.up * (bounds.extents.y + 0.25f);

        RectTransform sliderRect = canvasRect.Find("Slider") as RectTransform;
        if (sliderRect == null)
        {
            GameObject sliderObject = new GameObject("Slider", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(sliderObject, "Criar slider da barra de vida");
            Undo.SetTransformParent(sliderObject.transform, canvasRect, "Adicionar slider à barra de vida");
            sliderRect = sliderObject.GetComponent<RectTransform>();
        }

        sliderRect.anchorMin = Vector2.zero;
        sliderRect.anchorMax = Vector2.one;
        sliderRect.offsetMin = Vector2.zero;
        sliderRect.offsetMax = Vector2.zero;

        Slider slider = sliderRect.GetComponent<Slider>();
        if (slider == null)
        {
            slider = Undo.AddComponent<Slider>(sliderRect.gameObject);
        }
        else
        {
            Undo.RecordObject(slider, "Configurar slider da barra de vida");
        }
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;
        slider.direction = Slider.Direction.LeftToRight;

        Image background = sliderRect.GetComponent<Image>();
        if (background == null)
        {
            background = Undo.AddComponent<Image>(sliderRect.gameObject);
        }
        else
        {
            Undo.RecordObject(background, "Configurar fundo da barra de vida");
        }
        background.color = new Color(0.08f, 0.02f, 0.02f, 0.9f);
        slider.targetGraphic = background;

        RectTransform fillArea = sliderRect.Find("Fill Area") as RectTransform;
        if (fillArea == null)
        {
            GameObject fillAreaObject = new GameObject("Fill Area", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(fillAreaObject, "Criar área de preenchimento da barra");
            Undo.SetTransformParent(fillAreaObject.transform, sliderRect, "Adicionar área de preenchimento");
            fillArea = fillAreaObject.GetComponent<RectTransform>();
        }
        fillArea.anchorMin = Vector2.zero;
        fillArea.anchorMax = Vector2.one;
        fillArea.offsetMin = new Vector2(3f, 3f);
        fillArea.offsetMax = new Vector2(-3f, -3f);

        RectTransform fill = fillArea.Find("Fill") as RectTransform;
        if (fill == null)
        {
            GameObject fillObject = new GameObject("Fill", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(fillObject, "Criar preenchimento da barra");
            Undo.SetTransformParent(fillObject.transform, fillArea, "Adicionar preenchimento");
            fill = fillObject.GetComponent<RectTransform>();
        }
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;

        Image fillImage = fill.GetComponent<Image>();
        if (fillImage == null)
        {
            fillImage = Undo.AddComponent<Image>(fill.gameObject);
        }
        else
        {
            Undo.RecordObject(fillImage, "Configurar preenchimento da barra");
        }
        fillImage.color = new Color(0.9f, 0.08f, 0.06f, 1f);
        slider.fillRect = fill;

        HealthBar healthBar = sliderRect.GetComponent<HealthBar>();
        if (healthBar == null)
        {
            healthBar = Undo.AddComponent<HealthBar>(sliderRect.gameObject);
        }
        else
        {
            Undo.RecordObject(healthBar, "Ligar barra à vida da sentinela");
        }
        healthBar.slider = slider;
        healthBar.health = health;
        healthBar.faceCamera = true;

        EditorUtility.SetDirty(canvas);
        EditorUtility.SetDirty(slider);
        EditorUtility.SetDirty(healthBar);
        PrefabUtility.RecordPrefabInstancePropertyModifications(canvas);
        PrefabUtility.RecordPrefabInstancePropertyModifications(slider);
        PrefabUtility.RecordPrefabInstancePropertyModifications(healthBar);
        canvasObject.SetActive(true);
    }

    private static bool ConfigurarMaterialSentinela(GameObject sentinel)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(SentinelMaterialPath);
        if (material == null || material.mainTexture == null)
        {
            Debug.LogError(
                $"Não encontrei o material texturizado da Sentinela: {SentinelMaterialPath}",
                sentinel);
            return false;
        }

        Renderer[] renderers = sentinel.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            Debug.LogError(
                $"O objeto {sentinel.name} não possui Renderer; não foi possível aplicar a textura.",
                sentinel);
            return false;
        }

        foreach (Renderer renderer in renderers)
        {
            Undo.RecordObject(renderer, $"Aplicar textura da {sentinel.name}");
            Material[] materials = renderer.sharedMaterials;
            if (materials.Length == 0)
            {
                materials = new[] { material };
            }
            else
            {
                for (int i = 0; i < materials.Length; i++)
                {
                    materials[i] = material;
                }
            }

            renderer.sharedMaterials = materials;
            EditorUtility.SetDirty(renderer);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        return true;
    }

    private static Transform CriarRota(
        Transform patio,
        string routeName,
        Vector2[] waypointRatios,
        string waypointPrefix,
        Bounds groundBounds)
    {
        Transform route = patio.Find(routeName);
        if (route == null)
        {
            GameObject routeObject = new GameObject(routeName);
            Undo.RegisterCreatedObjectUndo(routeObject, $"Criar {routeName}");
            Undo.SetTransformParent(routeObject.transform, patio, $"Colocar {routeName} no pátio");
            route = routeObject.transform;
        }

        for (int i = 0; i < waypointRatios.Length; i++)
        {
            string waypointName = $"WP_{waypointPrefix}{i + 1}";
            Transform waypoint = route.Find(waypointName);
            if (waypoint == null)
            {
                GameObject waypointObject = new GameObject(waypointName);
                Undo.RegisterCreatedObjectUndo(waypointObject, $"Criar {waypointName}");
                Undo.SetTransformParent(waypointObject.transform, route, $"Colocar {waypointName} na rota");
                waypoint = waypointObject.transform;
            }

            Vector2 ratio = waypointRatios[i];
            Vector3 position = new Vector3(
                Mathf.Lerp(groundBounds.min.x, groundBounds.max.x, ratio.x),
                groundBounds.max.y,
                Mathf.Lerp(groundBounds.min.z, groundBounds.max.z, ratio.y));
            Undo.RecordObject(waypoint, $"Posicionar {waypointName} no chão");
            waypoint.position = position;

            if (NavMesh.SamplePosition(position, out NavMeshHit navMeshHit, 2f, NavMesh.AllAreas))
            {
                waypoint.position = navMeshHit.position;
            }
        }

        return route;
    }

    private static bool ConfigurarSentinela(
        GameObject sentinel,
        string sentinelName,
        Transform route,
        int enemyLayer)
    {
        Undo.RecordObject(sentinel, "Configurar sentinela");
        Undo.RecordObject(sentinel.transform, "Posicionar sentinela na rota");
        Vector3 startPosition = route.GetChild(0).position;
        sentinel.name = sentinelName;
        sentinel.tag = "Enemy";
        sentinel.layer = enemyLayer;
        sentinel.transform.position = startPosition;
        sentinel.transform.rotation = Quaternion.identity;
        AjustarVisualAoChao(sentinel, startPosition.y);
        PrefabUtility.RecordPrefabInstancePropertyModifications(sentinel);
        PrefabUtility.RecordPrefabInstancePropertyModifications(sentinel.transform);

        NavMeshAgent agent = sentinel.GetComponent<NavMeshAgent>();
        if (agent == null)
        {
            agent = Undo.AddComponent<NavMeshAgent>(sentinel);
        }
        else
        {
            Undo.RecordObject(agent, "Configurar NavMeshAgent da sentinela");
        }

        agent.enabled = true;
        agent.speed = 3.5f;
        agent.angularSpeed = 120f;
        agent.acceleration = 8f;
        agent.stoppingDistance = 0.1f;
        agent.autoBraking = false;
        agent.baseOffset = 0f;

        WaypointPatrol patrol = sentinel.GetComponent<WaypointPatrol>();
        if (patrol == null)
        {
            patrol = Undo.AddComponent<WaypointPatrol>(sentinel);
        }
        else
        {
            Undo.RecordObject(patrol, "Configurar patrulha da sentinela");
        }

        patrol.agent = agent;
        patrol.route = route;
        patrol.waypointTolerance = 0.2f;
        patrol.waitAtWaypoint = 0.5f;

        GuardAI guardAI = sentinel.GetComponent<GuardAI>();
        if (guardAI == null)
        {
            guardAI = Undo.AddComponent<GuardAI>(sentinel);
        }
        else
        {
            Undo.RecordObject(guardAI, "Configurar IA da sentinela");
        }

        guardAI.agent = agent;
        guardAI.animator = sentinel.GetComponentInChildren<Animator>(true);
        guardAI.patrolRoute = route;

        Health health = sentinel.GetComponent<Health>();
        if (health == null)
        {
            health = Undo.AddComponent<Health>(sentinel);
        }
        else
        {
            Undo.RecordObject(health, "Configurar vida da sentinela");
        }

        health.maxHealth = 60;
        health.invulnerable = false;

        DisableOnDeath disableOnDeath = sentinel.GetComponent<DisableOnDeath>();
        if (disableOnDeath == null)
        {
            disableOnDeath = Undo.AddComponent<DisableOnDeath>(sentinel);
        }

        EditorUtility.SetDirty(sentinel);
        EditorUtility.SetDirty(sentinel.transform);
        EditorUtility.SetDirty(agent);
        EditorUtility.SetDirty(patrol);
        EditorUtility.SetDirty(guardAI);
        EditorUtility.SetDirty(health);
        PrefabUtility.RecordPrefabInstancePropertyModifications(agent);
        PrefabUtility.RecordPrefabInstancePropertyModifications(patrol);
        PrefabUtility.RecordPrefabInstancePropertyModifications(guardAI);
        PrefabUtility.RecordPrefabInstancePropertyModifications(health);
        PrefabUtility.RecordPrefabInstancePropertyModifications(disableOnDeath);
        return true;
    }

    private static void AjustarVisualAoChao(GameObject sentinel, float groundHeight)
    {
        Renderer[] renderers = sentinel.GetComponentsInChildren<Renderer>(true);
        bool foundRenderer = false;
        float lowestPoint = float.PositiveInfinity;
        foreach (Renderer renderer in renderers)
        {
            if (!renderer.enabled)
            {
                continue;
            }

            foundRenderer = true;
            lowestPoint = Mathf.Min(lowestPoint, renderer.bounds.min.y);
        }

        if (!foundRenderer)
        {
            Debug.LogWarning($"Não encontrei Renderer para ajustar os pés de {sentinel.name}.", sentinel);
            return;
        }

        float verticalOffset = groundHeight - lowestPoint;
        if (Mathf.Abs(verticalOffset) < 0.01f)
        {
            return;
        }

        bool adjustedVisual = false;
        foreach (Transform child in sentinel.transform)
        {
            if (child.GetComponentsInChildren<Renderer>(true).Length == 0)
            {
                continue;
            }

            Undo.RecordObject(child, $"Alinhar visual de {sentinel.name} ao chão");
            child.localPosition += sentinel.transform.InverseTransformVector(Vector3.up * verticalOffset);
            PrefabUtility.RecordPrefabInstancePropertyModifications(child);
            adjustedVisual = true;
        }

        if (!adjustedVisual)
        {
            Debug.LogWarning(
                $"O visual de {sentinel.name} está no objeto raiz; confira o pivot do modelo para alinhar os pés ao chão.",
                sentinel);
        }
    }

    private static int GarantirLayerEnemy()
    {
        UnityEngine.Object[] tagManagerAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (tagManagerAssets.Length == 0)
        {
            Debug.LogError("Não foi possível carregar ProjectSettings/TagManager.asset.");
            return -1;
        }

        SerializedObject tagManager = new SerializedObject(tagManagerAssets[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");
        for (int i = 8; i < layers.arraySize; i++)
        {
            if (layers.GetArrayElementAtIndex(i).stringValue == "Enemy")
            {
                return i;
            }
        }

        for (int i = 8; i < layers.arraySize; i++)
        {
            SerializedProperty layer = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(layer.stringValue))
            {
                layer.stringValue = "Enemy";
                tagManager.ApplyModifiedProperties();
                return i;
            }
        }

        Debug.LogError("Não há slots de usuário livres para criar a layer Enemy.");
        return -1;
    }

    private static void GarantirTagEnemy()
    {
        foreach (string tag in InternalEditorUtility.tags)
        {
            if (tag == "Enemy")
            {
                return;
            }
        }

        InternalEditorUtility.AddTag("Enemy");
    }

    private static bool TryGetGroundBounds(GameObject zone, out Bounds groundBounds)
    {
        bool found = false;
        float largestArea = 0f;
        groundBounds = default;

        foreach (Collider collider in zone.GetComponentsInChildren<Collider>(true))
        {
            if (!collider.enabled || collider.isTrigger)
            {
                continue;
            }

            Bounds bounds = collider.bounds;
            float area = bounds.size.x * bounds.size.z;
            if (area > largestArea)
            {
                largestArea = area;
                groundBounds = bounds;
                found = true;
            }
        }

        if (found)
        {
            return true;
        }

        foreach (Renderer renderer in zone.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled)
            {
                continue;
            }

            Bounds bounds = renderer.bounds;
            float area = bounds.size.x * bounds.size.z;
            if (area > largestArea)
            {
                largestArea = area;
                groundBounds = bounds;
                found = true;
            }
        }

        return found;
    }

    private static GameObject EncontrarObjetoNaCena(Scene scene, string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            foreach (Transform item in transforms)
            {
                if (item.name == objectName)
                {
                    return item.gameObject;
                }
            }
        }

        return null;
    }

    private static bool PodeEditarCena()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return true;
        }

        const string message = "Pare o Play Mode antes de executar esta configuração da cena.";
        Debug.LogWarning(message);
        EditorUtility.DisplayDialog("Aula 3", message, "OK");
        return false;
    }
}
