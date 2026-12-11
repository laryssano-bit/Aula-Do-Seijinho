using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using Unity.Cinemachine;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class Aula2Setup
{
    private const string CanvasName = "Canvas_BarraDeVida_Bip";
    private const string LumenPrefabPath = "Assets/_Project/Prefabs/Arcano_Lumen.glb";
    private const string LumenName = "Arcano Lumen";
    private const string LumenDialoguePath = "Assets/_Project/Data/Lumen_Intro.asset";
    private const string DialogueCanvasName = "Canvas_DialogueUI";
    private const string DialoguePanelName = "DialoguePanel";
    private const string InteractPromptName = "InteractPrompt";
    private const string InteractPromptMessage = "Pressione E para conversar";
    private const string EnemyLayerName = "Enemy";
    private const string LightPulsePrefabPath = "Assets/_Project/Prefabs/LightPulse.prefab";
    private const string LightPulseMaterialPath = "Assets/_Project/Prefabs/LightPulse_Material.mat";
    private const string AimCanvasName = "Canvas_AimReticle";
    private const string AimReticleName = "AimReticle";
    private const string SentinelModelPath = "Assets/_Project/Art/Enemies/Sentinela_Rubro/Meshy_AI_Evil_Chibi_Robot_20261127_animated_unity_humanoid_Running.fbx";
    private const string SentinelStaticModelPath = "Assets/_Project/Art/Enemies/Sentinela_Rubro/Meshy_AI_Evil_Chibi_Robot_20261127_character_unity_humanoid.fbx";
    private const string EmperorModelPath = "Assets/_Project/Art/Enemies/Imperador_Rubro/Meshy_AI_Chibi_Big_Boss_Robot_20261127_animated_unity_humanoid_Running.fbx";
    private const string BipAttackClipPath = "Assets/_Project/Art/Characters/Animations/Bip_Attack.anim";

    [MenuItem("Bip_project/Aula 2/Montar Mira")]
    private static void MontarMira()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Aula 2", "Pare o Play Mode antes de montar a mira.", "OK");
            return;
        }

        UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            EditorUtility.DisplayDialog("Aula 2", "Abra a cena do jogo antes de montar a mira.", "OK");
            return;
        }

        PlayerMovement bipMovement = EncontrarMovimentoDoBip(out _);
        Animator animator = bipMovement != null
            ? bipMovement.animator != null
                ? bipMovement.animator
                : bipMovement.GetComponentInChildren<Animator>(true)
            : null;
        Camera outputCamera = EncontrarCameraPrincipal(scene);
        GameObject pulsePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LightPulsePrefabPath);
        int enemyLayer = GarantirLayerEnemy();

        if (bipMovement == null || animator == null || outputCamera == null ||
            pulsePrefab == null || enemyLayer < 0)
        {
            Debug.LogError(
                "Montar Mira requer o Bip com PlayerMovement e Animator, uma Main Camera, " +
                $"a layer Enemy e o prefab {LightPulsePrefabPath}.");
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Verifique o Bip (PlayerMovement e Animator), a Main Camera, a layer Enemy " +
                "e o prefab do LightPulse.",
                "OK");
            return;
        }

        Undo.SetCurrentGroupName("Montar mira do Bip");
        int undoGroup = Undo.GetCurrentGroup();
        Transform playerRoot = bipMovement.transform;

        Transform cameraTarget = EncontrarObjetoFilho(playerRoot, "CameraTarget")?.transform;
        if (cameraTarget == null)
        {
            GameObject targetObject = new GameObject("CameraTarget");
            Undo.RegisterCreatedObjectUndo(targetObject, "Criar CameraTarget do Bip");
            Undo.SetTransformParent(targetObject.transform, playerRoot, "Adicionar CameraTarget ao Bip");
            cameraTarget = targetObject.transform;
        }
        else if (cameraTarget.parent != playerRoot)
        {
            Undo.SetTransformParent(cameraTarget, playerRoot, "Mover CameraTarget para o Bip");
        }

        Undo.RecordObject(cameraTarget, "Posicionar CameraTarget do Bip");
        cameraTarget.localPosition = new Vector3(0f, 1.5f, 0f);
        cameraTarget.localRotation = Quaternion.identity;

        Transform hitPoint = EncontrarObjetoFilho(playerRoot, "HitPoint")?.transform
            ?? EncontrarOuCriarPonto(playerRoot, "HitPoint");
        Transform firePoint = EncontrarObjetoFilho(playerRoot, "FirePoint")?.transform
            ?? EncontrarOuCriarPonto(playerRoot, "FirePoint");

        GameObject aimCameraObject = EncontrarObjetoNaCena(scene, "AimCamera");
        if (aimCameraObject == null)
        {
            aimCameraObject = new GameObject("AimCamera");
            Undo.RegisterCreatedObjectUndo(aimCameraObject, "Criar AimCamera");
            EditorSceneManager.MoveGameObjectToScene(aimCameraObject, scene);
        }
        else if (!aimCameraObject.activeSelf)
        {
            Undo.RegisterCompleteObjectUndo(aimCameraObject, "Ativar objeto AimCamera");
            aimCameraObject.SetActive(true);
        }

        CinemachineCamera aimCamera = aimCameraObject.GetComponent<CinemachineCamera>();
        if (aimCamera == null)
        {
            aimCamera = Undo.AddComponent<CinemachineCamera>(aimCameraObject);
        }
        else
        {
            Undo.RecordObject(aimCamera, "Configurar AimCamera");
        }

        CinemachineThirdPersonFollow thirdPersonFollow =
            aimCameraObject.GetComponent<CinemachineThirdPersonFollow>();
        if (thirdPersonFollow == null)
        {
            thirdPersonFollow = Undo.AddComponent<CinemachineThirdPersonFollow>(aimCameraObject);
        }
        else
        {
            Undo.RecordObject(thirdPersonFollow, "Configurar seguimento da AimCamera");
        }

        aimCamera.Follow = cameraTarget;
        aimCamera.LookAt = cameraTarget;
        aimCamera.Priority = 20;
        aimCamera.enabled = false;
        thirdPersonFollow.ShoulderOffset = new Vector3(0.6f, 0f, 0f);
        thirdPersonFollow.CameraDistance = 2f;

        CinemachineBrain brain = outputCamera.GetComponent<CinemachineBrain>();
        if (brain == null)
        {
            brain = Undo.AddComponent<CinemachineBrain>(outputCamera.gameObject);
        }

        CinemachineInputAxisController freeLookInput =
            outputCamera.GetComponent<CinemachineInputAxisController>();
        if (freeLookInput == null)
        {
            freeLookInput = Undo.AddComponent<CinemachineInputAxisController>(outputCamera.gameObject);
        }

        Canvas canvas = EncontrarCanvas(scene);
        if (canvas == null)
        {
            GameObject canvasObject = new GameObject(
                "Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(canvasObject, "Criar Canvas da mira");
            EditorSceneManager.MoveGameObjectToScene(canvasObject, scene);
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        GameObject crosshairObject = EncontrarObjetoFilho(canvas.transform, "Crosshair");
        if (crosshairObject == null)
        {
            crosshairObject = new GameObject("Crosshair", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Undo.RegisterCreatedObjectUndo(crosshairObject, "Criar Crosshair");
            Undo.SetTransformParent(crosshairObject.transform, canvas.transform, "Adicionar Crosshair ao Canvas");
        }

        RectTransform crosshairRect = crosshairObject.GetComponent<RectTransform>();
        Undo.RecordObject(crosshairRect, "Configurar posição do Crosshair");
        crosshairRect.anchorMin = new Vector2(0.5f, 0.5f);
        crosshairRect.anchorMax = new Vector2(0.5f, 0.5f);
        crosshairRect.pivot = new Vector2(0.5f, 0.5f);
        crosshairRect.anchoredPosition = Vector2.zero;
        crosshairRect.sizeDelta = new Vector2(8f, 8f);

        Image crosshairImage = crosshairObject.GetComponent<Image>();
        if (crosshairImage == null)
        {
            crosshairImage = Undo.AddComponent<Image>(crosshairObject);
        }

        Undo.RecordObject(crosshairImage, "Configurar imagem do Crosshair");
        crosshairImage.color = Color.white;
        crosshairImage.raycastTarget = false;
        Undo.RegisterFullObjectHierarchyUndo(crosshairObject, "Desativar Crosshair");
        crosshairObject.SetActive(false);

        PlayerAimCombat aimCombat = animator.GetComponent<PlayerAimCombat>();
        if (aimCombat == null)
        {
            aimCombat = Undo.AddComponent<PlayerAimCombat>(animator.gameObject);
        }
        else
        {
            Undo.RecordObject(aimCombat, "Configurar combate com mira do Bip");
        }

        foreach (PlayerCombat oldCombat in playerRoot.GetComponentsInChildren<PlayerCombat>(true))
        {
            Undo.DestroyObjectImmediate(oldCombat);
        }

        aimCombat.animator = animator;
        aimCombat.ownerRoot = playerRoot;
        aimCombat.cameraTarget = cameraTarget;
        aimCombat.hitPoint = hitPoint;
        aimCombat.firePoint = firePoint;
        aimCombat.lightPulsePrefab = pulsePrefab;
        aimCombat.aimCamera = outputCamera;
        aimCombat.aimCameraRig = aimCamera;
        aimCombat.crosshair = crosshairObject;
        aimCombat.freeLookInput = freeLookInput;
        aimCombat.freeLookFollow = outputCamera.GetComponent<PlayerCameraFollow>();
        aimCombat.enemyLayer = 1 << enemyLayer;
        aimCombat.meleeHitboxSize = new Vector3(1.6f, 1.8f, 1.4f);
        aimCombat.meleeHitDamage = 10;
        aimCombat.pulseShotCooldown = 0.5f;
        aimCombat.pulseSpeed = 18f;

        EditorUtility.SetDirty(aimCamera);
        EditorUtility.SetDirty(thirdPersonFollow);
        EditorUtility.SetDirty(freeLookInput);
        EditorUtility.SetDirty(crosshairImage);
        EditorUtility.SetDirty(aimCombat);
        PrefabUtility.RecordPrefabInstancePropertyModifications(aimCombat);
        EditorUtility.SetDirty(bipMovement);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = animator.gameObject;
        Debug.Log("Mira do Bip preparada: botão direito ativa AimCamera e Crosshair.", aimCombat);
    }

    private static Camera EncontrarCameraPrincipal(UnityEngine.SceneManagement.Scene scene)
    {
        Camera mainCamera = Camera.main;
        if (mainCamera != null && mainCamera.gameObject.scene == scene)
        {
            return mainCamera;
        }

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
            {
                if (camera.CompareTag("MainCamera"))
                {
                    return camera;
                }
            }
        }

        return null;
    }

    private static Canvas EncontrarCanvas(UnityEngine.SceneManagement.Scene scene)
    {
        GameObject namedCanvas = EncontrarObjetoNaCena(scene, CanvasName);
        Canvas canvas = namedCanvas != null ? namedCanvas.GetComponent<Canvas>() : null;
        if (canvas != null)
        {
            return canvas;
        }

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Canvas sceneCanvas in root.GetComponentsInChildren<Canvas>(true))
            {
                return sceneCanvas;
            }
        }

        return null;
    }

    [MenuItem("Bip_project/Aula 2/Preparar Combate")]
    private static void PrepararCombate()
    {
        PlayerMovement bipMovement = EncontrarMovimentoDoBip(out _);
        if (bipMovement == null)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei um PlayerMovement ativo no objeto com tag Player.",
                "OK");
            return;
        }

        Animator animator = bipMovement.animator;
        if (animator == null)
        {
            animator = bipMovement.GetComponentInChildren<Animator>(true);
        }

        if (animator == null)
        {
            Debug.LogError("Não encontrei o Animator do Bip.", bipMovement);
            EditorUtility.DisplayDialog("Aula 2", "O Bip não possui Animator.", "OK");
            return;
        }

        int enemyLayer = GarantirLayerEnemy();
        if (enemyLayer < 0)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não há um espaço livre para criar a layer Enemy. Verifique Project Settings > Tags and Layers.",
                "OK");
            return;
        }

        ConfigurarLayersDeInimigos(enemyLayer);

        GameObject pulsePrefab = CriarPrefabPulsoDeLuz();
        if (pulsePrefab == null)
        {
            return;
        }

        GarantirTriggerAttack(animator);
        Undo.SetCurrentGroupName("Preparar combate do Bip");
        int undoGroup = Undo.GetCurrentGroup();

        Transform playerRoot = bipMovement.transform;
        Transform hitPoint = EncontrarOuCriarPonto(playerRoot, "HitPoint");
        Transform firePoint = EncontrarOuCriarPonto(playerRoot, "FirePoint");
        if (hitPoint == null || firePoint == null)
        {
            Debug.LogError("Não foi possível criar HitPoint e FirePoint no Bip.", bipMovement);
            Undo.RevertAllDownToGroup(undoGroup);
            return;
        }

        float chestHeight = CalcularAlturaDoPeito(bipMovement);
        Undo.RecordObject(hitPoint, "Posicionar HitPoint do Bip");
        hitPoint.localPosition = new Vector3(0f, chestHeight, 1f);
        hitPoint.localRotation = Quaternion.identity;

        Undo.RecordObject(firePoint, "Posicionar FirePoint do Bip");
        firePoint.localPosition = new Vector3(0f, chestHeight, 0.65f);
        firePoint.localRotation = Quaternion.identity;

        PlayerCombat combat = animator.GetComponent<PlayerCombat>();
        if (combat == null)
        {
            combat = Undo.AddComponent<PlayerCombat>(animator.gameObject);
        }
        else
        {
            Undo.RecordObject(combat, "Configurar combate do Bip");
        }

        combat.animator = animator;
        combat.ownerRoot = bipMovement.transform;
        combat.hitPoint = hitPoint;
        combat.firePoint = firePoint;
        combat.lightPulsePrefab = pulsePrefab;
        combat.aimCamera = Camera.main;
        combat.aimReticle = CriarMiraDoMouse(bipMovement.gameObject.scene);
        combat.meleeHitboxSize = new Vector3(1.6f, 1.8f, 1.4f);
        combat.meleeHitDamage = 10;
        combat.pulseShotCooldown = 0.5f;
        combat.pulseSpeed = 18f;
        EditorUtility.SetDirty(combat);
        PrefabUtility.RecordPrefabInstancePropertyModifications(combat);
        EditorUtility.SetDirty(bipMovement);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(bipMovement.gameObject.scene);
        Selection.activeGameObject = animator.gameObject;
        Debug.Log($"Combate do Bip preparado. Layer Enemy: {enemyLayer}; prefab: {LightPulsePrefabPath}.", combat);
    }

    private static AimReticleUI CriarMiraDoMouse(UnityEngine.SceneManagement.Scene scene)
    {
        GameObject canvasObject = EncontrarObjetoNaCena(scene, AimCanvasName);
        Canvas canvas;
        RectTransform canvasRect;

        if (canvasObject == null)
        {
            canvasObject = new GameObject(
                AimCanvasName,
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(canvasObject, "Criar mira de mouse");
            EditorSceneManager.MoveGameObjectToScene(canvasObject, scene);
        }

        canvas = canvasObject.GetComponent<Canvas>();
        if (canvas == null)
        {
            canvas = Undo.AddComponent<Canvas>(canvasObject);
        }

        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 100;
        canvasRect = canvasObject.GetComponent<RectTransform>();
        if (canvasRect == null)
        {
            Debug.LogError("O Canvas da mira não tem RectTransform.", canvasObject);
            return null;
        }

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        if (scaler == null)
        {
            scaler = Undo.AddComponent<CanvasScaler>(canvasObject);
        }

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        if (canvasObject.GetComponent<GraphicRaycaster>() == null)
        {
            Undo.AddComponent<GraphicRaycaster>(canvasObject);
        }

        GameObject reticleObject = EncontrarObjetoFilho(canvas.transform, AimReticleName);
        RectTransform reticleRect;
        AimReticleUI reticle;
        if (reticleObject == null)
        {
            reticleObject = new GameObject(AimReticleName, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(reticleObject, "Criar retículo de mira");
            Undo.SetTransformParent(reticleObject.transform, canvas.transform, "Adicionar retículo ao Canvas");
        }

        reticleRect = reticleObject.GetComponent<RectTransform>();
        reticleRect.anchorMin = new Vector2(0.5f, 0.5f);
        reticleRect.anchorMax = new Vector2(0.5f, 0.5f);
        reticleRect.pivot = new Vector2(0.5f, 0.5f);
        reticleRect.sizeDelta = new Vector2(28f, 28f);

        if (reticleObject.GetComponent<AimReticleUI>() == null)
        {
            reticle = Undo.AddComponent<AimReticleUI>(reticleObject);
        }
        else
        {
            reticle = reticleObject.GetComponent<AimReticleUI>();
            Undo.RecordObject(reticle, "Configurar mira do mouse");
        }

        reticle.canvasRect = canvasRect;
        reticle.reticleRect = reticleRect;
        CanvasGroup visibilityGroup = reticleObject.GetComponent<CanvasGroup>();
        if (visibilityGroup == null)
        {
            visibilityGroup = Undo.AddComponent<CanvasGroup>(reticleObject);
        }

        visibilityGroup.alpha = 1f;
        reticle.visibilityGroup = visibilityGroup;

        CriarPecaDaMira(reticleRect, "Mira_Cima", new Vector2(2f, 8f), new Vector2(2f, 8f));
        CriarPecaDaMira(reticleRect, "Mira_Baixo", new Vector2(2f, 8f), new Vector2(2f, -8f));
        CriarPecaDaMira(reticleRect, "Mira_Esquerda", new Vector2(8f, 2f), new Vector2(-8f, 2f));
        CriarPecaDaMira(reticleRect, "Mira_Direita", new Vector2(8f, 2f), new Vector2(8f, 2f));
        CriarPecaDaMira(reticleRect, "Mira_Centro", new Vector2(3f, 3f), Vector2.zero);

        EditorUtility.SetDirty(canvas);
        EditorUtility.SetDirty(reticle);
        return reticle;
    }

    private static void CriarPecaDaMira(
        RectTransform reticle,
        string pieceName,
        Vector2 size,
        Vector2 position)
    {
        GameObject pieceObject = EncontrarObjetoFilho(reticle, pieceName);
        if (pieceObject == null)
        {
            pieceObject = new GameObject(pieceName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Undo.RegisterCreatedObjectUndo(pieceObject, $"Criar {pieceName}");
            Undo.SetTransformParent(pieceObject.transform, reticle, $"Adicionar {pieceName} à mira");
        }

        RectTransform pieceRect = pieceObject.GetComponent<RectTransform>();
        pieceRect.anchorMin = new Vector2(0.5f, 0.5f);
        pieceRect.anchorMax = new Vector2(0.5f, 0.5f);
        pieceRect.pivot = new Vector2(0.5f, 0.5f);
        pieceRect.sizeDelta = size;
        pieceRect.anchoredPosition = position;

        Image image = pieceObject.GetComponent<Image>();
        image.color = Color.white;
        image.raycastTarget = false;
        EditorUtility.SetDirty(image);
    }

    [MenuItem("Bip_project/Aula 2/Adicionar Inimigos às Zonas")]
    private static void AdicionarInimigosAsZonas()
    {
        UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            EditorUtility.DisplayDialog("Aula 2", "Abra a cena do jogo antes de adicionar os inimigos.", "OK");
            return;
        }

        GameObject patio = EncontrarObjetoNaCena(scene, "Zona2_Patio");
        GameObject arena = EncontrarObjetoNaCena(scene, "Arena_Forja");
        GameObject sentinelModel = AssetDatabase.LoadAssetAtPath<GameObject>(SentinelModelPath);
        GameObject emperorModel = AssetDatabase.LoadAssetAtPath<GameObject>(EmperorModelPath);

        if (patio == null || arena == null)
        {
            Debug.LogError("Não encontrei Zona2_Patio e Arena_Forja na cena aberta.");
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei Zona2_Patio e Arena_Forja. Abra SampleScene e tente novamente.",
                "OK");
            return;
        }

        if (sentinelModel == null || emperorModel == null)
        {
            Debug.LogError($"Os modelos de inimigo não foram importados. Verifique {SentinelModelPath} e {EmperorModelPath}.");
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Os modelos FBX dos inimigos ainda estão sendo importados. Aguarde a importação terminar e tente novamente.",
                "OK");
            return;
        }

        if (!TryGetGroundPosition(patio, out Vector3 patioPosition) ||
            !TryGetGroundPosition(arena, out Vector3 arenaPosition))
        {
            Debug.LogError("Não foi possível encontrar o piso de Zona2_Patio ou Arena_Forja.");
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não foi possível localizar o piso de uma das zonas. Verifique se os objetos têm colliders ou renderers.",
                "OK");
            return;
        }

        int enemyLayer = GarantirLayerEnemy();
        if (enemyLayer < 0)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não há um espaço livre para criar a layer Enemy. Verifique Project Settings > Tags and Layers.",
                "OK");
            return;
        }

        Undo.SetCurrentGroupName("Adicionar inimigos às zonas");
        int undoGroup = Undo.GetCurrentGroup();
        bool sentinelAdded = CriarOuConfigurarInimigo(
            patio,
            "Sentinela_Rubro",
            sentinelModel,
            patioPosition,
            enemyLayer);
        bool emperorAdded = CriarOuConfigurarInimigo(
            arena,
            "Imperador_Rubro",
            emperorModel,
            arenaPosition,
            enemyLayer);

        if (!sentinelAdded || !emperorAdded)
        {
            Undo.RevertAllDownToGroup(undoGroup);
            return;
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = EncontrarObjetoFilho(arena.transform, "Imperador_Rubro");
        Debug.Log("Sentinela_Rubro adicionado a Zona2_Patio e Imperador_Rubro adicionado a Arena_Forja.");
    }

    [MenuItem("Bip_project/Aula 2/Criar Dummy")]
    private static void CriarDummy()
    {
        UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            EditorUtility.DisplayDialog("Aula 2", "Abra a cena do jogo antes de criar o Dummy.", "OK");
            return;
        }

        GameObject vila = EncontrarObjetoNaCena(scene, "Zona1_Vila");
        GameObject sentinelModel = AssetDatabase.LoadAssetAtPath<GameObject>(SentinelStaticModelPath);
        PlayerMovement bipMovement = EncontrarMovimentoDoBip(out _);
        if (vila == null || !TryGetGroundPosition(vila, out Vector3 groundPosition))
        {
            Debug.LogError("Não encontrei Zona1_Vila ou seu piso na cena aberta.");
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei Zona1_Vila ou o piso da Vila. Abra SampleScene e tente novamente.",
                "OK");
            return;
        }

        if (bipMovement == null || !TryGetRendererBounds(bipMovement.gameObject, out Bounds bipBounds) ||
            bipBounds.size.y <= Mathf.Epsilon)
        {
            Debug.LogError("Não foi possível medir a altura do Bip para dimensionar o Dummy.");
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não foi possível encontrar e medir o Bip. Verifique se ele tem PlayerMovement e Renderer ativo.",
                "OK");
            return;
        }

        if (sentinelModel == null)
        {
            Debug.LogError($"Não encontrei o modelo estático do Sentinela: {SentinelStaticModelPath}");
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei o FBX estático do Sentinela Rubro. Aguarde a importação dos assets e tente novamente.",
                "OK");
            return;
        }

        int enemyLayer = GarantirLayerEnemy();
        if (enemyLayer < 0)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não há um espaço livre para criar a layer Enemy. Verifique Project Settings > Tags and Layers.",
                "OK");
            return;
        }

        Undo.SetCurrentGroupName("Criar Dummy na Vila");
        int undoGroup = Undo.GetCurrentGroup();
        GameObject dummy = EncontrarObjetoFilho(vila.transform, "Dummy");
        if (dummy == null)
        {
            dummy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Undo.RegisterCreatedObjectUndo(dummy, "Criar Dummy na Vila");
            Undo.SetTransformParent(dummy.transform, vila.transform, "Colocar Dummy na Vila");
            dummy.name = "Dummy";
        }

        float dummyHeight = bipBounds.size.y;
        Undo.RecordObject(dummy.transform, "Posicionar Dummy no piso da Vila");
        dummy.transform.localScale = Vector3.one;
        dummy.transform.position = groundPosition + Vector3.up * (dummyHeight * 0.5f);

        MeshRenderer capsuleRenderer = dummy.GetComponent<MeshRenderer>();
        if (capsuleRenderer != null)
        {
            Undo.DestroyObjectImmediate(capsuleRenderer);
        }

        MeshFilter capsuleMesh = dummy.GetComponent<MeshFilter>();
        if (capsuleMesh != null)
        {
            Undo.DestroyObjectImmediate(capsuleMesh);
        }

        if (!ConfigurarVisualEstaticoDummy(dummy, sentinelModel, enemyLayer, groundPosition, dummyHeight))
        {
            Undo.RevertAllDownToGroup(undoGroup);
            return;
        }

        CapsuleCollider capsule = dummy.GetComponent<CapsuleCollider>();
        if (capsule == null)
        {
            capsule = Undo.AddComponent<CapsuleCollider>(dummy);
        }
        else
        {
            Undo.RecordObject(capsule, "Aumentar hitbox do Dummy");
        }

        capsule.center = Vector3.zero;
        capsule.radius = Mathf.Clamp(dummyHeight * 0.3f, 0.65f, 0.85f);
        capsule.height = Mathf.Max(dummyHeight + 0.3f, capsule.radius * 2f);
        capsule.direction = 1;
        capsule.isTrigger = false;
        capsule.enabled = true;

        foreach (Transform child in dummy.GetComponentsInChildren<Transform>(true))
        {
            Undo.RecordObject(child.gameObject, "Definir layer Enemy no Dummy");
            child.gameObject.layer = enemyLayer;
        }

        Health health = dummy.GetComponent<Health>();
        if (health == null)
        {
            health = Undo.AddComponent<Health>(dummy);
        }
        else
        {
            Undo.RecordObject(health, "Configurar vida do Dummy");
        }

        health.maxHealth = 60;
        health.invulnerable = false;

        DisableOnDeath disableOnDeath = dummy.GetComponent<DisableOnDeath>();
        if (disableOnDeath == null)
        {
            disableOnDeath = Undo.AddComponent<DisableOnDeath>(dummy);
        }

        DummyRespawner respawner = vila.GetComponent<DummyRespawner>();
        if (respawner == null)
        {
            respawner = Undo.AddComponent<DummyRespawner>(vila);
        }
        else
        {
            Undo.RecordObject(respawner, "Configurar reaparecimento do Dummy");
        }

        respawner.dummy = dummy;
        respawner.respawnDelay = 1.5f;
        EditorUtility.SetDirty(respawner);

        if (!ConfigurarBarraVidaDummy(dummy, health, dummyHeight))
        {
            Undo.RevertAllDownToGroup(undoGroup);
            return;
        }

        EditorUtility.SetDirty(dummy);
        EditorUtility.SetDirty(health);
        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = dummy;
        Debug.Log("Dummy configurado com visual estático do Sentinela Rubro, layer Enemy, Health 60 e barra de vida.", dummy);
    }

    private static bool ConfigurarVisualEstaticoDummy(
        GameObject dummy,
        GameObject sentinelModel,
        int enemyLayer,
        Vector3 groundPosition,
        float targetHeight)
    {
        GameObject visual = EncontrarObjetoFilho(dummy.transform, "SentinelaVisual");
        if (visual == null)
        {
            visual = PrefabUtility.InstantiatePrefab(sentinelModel, dummy.scene) as GameObject;
            if (visual == null)
            {
                Debug.LogError("Não foi possível instanciar o modelo estático do Sentinela Rubro.", sentinelModel);
                return false;
            }

            Undo.RegisterCreatedObjectUndo(visual, "Adicionar visual estático do Sentinela ao Dummy");
            Undo.SetTransformParent(visual.transform, dummy.transform, "Adicionar visual do Sentinela ao Dummy");
            visual.name = "SentinelaVisual";
        }

        Undo.RecordObject(visual.transform, "Ajustar visual do Sentinela no Dummy");
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;

        foreach (Animator animator in visual.GetComponentsInChildren<Animator>(true))
        {
            Undo.RecordObject(animator, "Manter Sentinela do Dummy imóvel");
            animator.enabled = false;
        }

        if (!TryGetRendererBounds(visual, out Bounds bounds) || bounds.size.y <= Mathf.Epsilon)
        {
            Debug.LogError("Não foi possível medir o modelo estático do Sentinela Rubro.", visual);
            return false;
        }

        visual.transform.localScale *= targetHeight / bounds.size.y;
        if (!TryGetRendererBounds(visual, out bounds))
        {
            Debug.LogError("Não foi possível recalcular o tamanho do visual do Sentinela Rubro.", visual);
            return false;
        }

        visual.transform.position += new Vector3(
            groundPosition.x - bounds.center.x,
            groundPosition.y - bounds.min.y,
            groundPosition.z - bounds.center.z);

        foreach (Transform child in visual.GetComponentsInChildren<Transform>(true))
        {
            Undo.RecordObject(child.gameObject, "Definir layer Enemy no visual do Dummy");
            child.gameObject.layer = enemyLayer;
        }

        EditorUtility.SetDirty(visual);
        PrefabUtility.RecordPrefabInstancePropertyModifications(visual.transform);
        return true;
    }

    private static bool ConfigurarBarraVidaDummy(GameObject dummy, Health health, float dummyHeight)
    {
        GameObject canvasObject = EncontrarObjetoFilho(dummy.transform, "Dummy_HealthCanvas");
        Canvas canvas;
        RectTransform canvasRect;

        if (canvasObject == null)
        {
            canvasObject = new GameObject("Dummy_HealthCanvas", typeof(RectTransform), typeof(Canvas));
            Undo.RegisterCreatedObjectUndo(canvasObject, "Criar barra de vida do Dummy");
            Undo.SetTransformParent(canvasObject.transform, dummy.transform, "Colocar barra de vida sobre o Dummy");
            canvas = canvasObject.GetComponent<Canvas>();
            canvasRect = canvasObject.GetComponent<RectTransform>();
        }
        else
        {
            canvas = canvasObject.GetComponent<Canvas>();
            canvasRect = canvasObject.GetComponent<RectTransform>();
            if (canvas == null || canvasRect == null)
            {
                Debug.LogError("O objeto Dummy_HealthCanvas existente está incompleto.", canvasObject);
                return false;
            }

            Undo.RecordObject(canvas, "Configurar barra de vida do Dummy");
            Undo.RecordObject(canvasRect, "Posicionar barra de vida do Dummy");
        }

        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 30;
        canvasRect.localPosition = new Vector3(0f, dummyHeight + 0.3f, 0f);
        canvasRect.localRotation = Quaternion.identity;
        canvasRect.localScale = Vector3.one * 0.005f;
        canvasRect.sizeDelta = new Vector2(280f, 36f);

        GameObject sliderObject = EncontrarObjetoFilho(canvas.transform, "Dummy_HealthBar");
        RectTransform sliderRect = sliderObject != null
            ? sliderObject.GetComponent<RectTransform>()
            : null;
        if (sliderRect == null)
        {
            sliderRect = CriarRetangulo("Dummy_HealthBar", canvas.transform);
            sliderRect.anchorMin = Vector2.zero;
            sliderRect.anchorMax = Vector2.one;
            sliderRect.offsetMin = Vector2.zero;
            sliderRect.offsetMax = Vector2.zero;

            Slider slider = Undo.AddComponent<Slider>(sliderRect.gameObject);
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            slider.direction = Slider.Direction.LeftToRight;
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;

            Image background = Undo.AddComponent<Image>(sliderRect.gameObject);
            background.color = new Color(0.06f, 0.04f, 0.04f, 0.9f);
            slider.targetGraphic = background;

            RectTransform fillArea = CriarRetangulo("Fill Area", sliderRect);
            fillArea.anchorMin = Vector2.zero;
            fillArea.anchorMax = Vector2.one;
            fillArea.offsetMin = new Vector2(3f, 3f);
            fillArea.offsetMax = new Vector2(-3f, -3f);

            RectTransform fill = CriarRetangulo("Fill", fillArea);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            Image fillImage = Undo.AddComponent<Image>(fill.gameObject);
            fillImage.color = new Color(0.9f, 0.08f, 0.08f, 1f);
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            slider.fillRect = fill;

            HealthBar healthBar = Undo.AddComponent<HealthBar>(sliderRect.gameObject);
            healthBar.slider = slider;
            healthBar.health = health;
            healthBar.faceCamera = true;
            EditorUtility.SetDirty(healthBar);
        }
        else
        {
            Slider slider = sliderRect.GetComponent<Slider>();
            HealthBar healthBar = sliderRect.GetComponent<HealthBar>();
            if (slider == null || healthBar == null)
            {
                Debug.LogError("Dummy_HealthBar precisa conter Slider e HealthBar.", sliderRect);
                return false;
            }

            Undo.RecordObject(healthBar, "Ligar barra de vida ao Dummy");
            healthBar.slider = slider;
            healthBar.health = health;
            healthBar.faceCamera = true;
            Undo.RecordObject(slider, "Atualizar barra de vida do Dummy");
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = health.maxHealth > 0
                ? (float)health.Current / health.maxHealth
                : 0f;
            EditorUtility.SetDirty(healthBar);
        }

        Slider configuredSlider = sliderRect.GetComponent<Slider>();
        HealthBar configuredHealthBar = sliderRect.GetComponent<HealthBar>();
        if (configuredSlider == null || configuredHealthBar == null)
        {
            Debug.LogError("Dummy_HealthBar precisa conter Slider e HealthBar.", sliderRect);
            return false;
        }

        RectTransform fillRect = configuredSlider.fillRect;
        if (fillRect == null || fillRect.GetComponent<Image>() == null)
        {
            Image[] images = sliderRect.GetComponentsInChildren<Image>(true);
            foreach (Image image in images)
            {
                if (image.transform != sliderRect)
                {
                    fillRect = image.rectTransform;
                    break;
                }
            }
        }

        if (fillRect == null)
        {
            Debug.LogError("Dummy_HealthBar não tem uma imagem de preenchimento.", sliderRect);
            return false;
        }

        Image configuredFillImage = fillRect.GetComponent<Image>();
        if (configuredFillImage == null)
        {
            Debug.LogError("A imagem de preenchimento de Dummy_HealthBar está incompleta.", fillRect);
            return false;
        }

        Undo.RecordObject(configuredSlider, "Reaplicar configuração do Slider do Dummy");
        Undo.RecordObject(configuredHealthBar, "Reaplicar configuração da vida do Dummy");
        Undo.RecordObject(configuredFillImage, "Reaplicar preenchimento da barra do Dummy");
        configuredSlider.fillRect = fillRect;
        configuredSlider.minValue = 0f;
        configuredSlider.maxValue = 1f;
        configuredSlider.SetValueWithoutNotify(1f);
        configuredSlider.interactable = false;
        configuredSlider.direction = Slider.Direction.LeftToRight;
        configuredHealthBar.slider = configuredSlider;
        configuredHealthBar.health = health;
        configuredHealthBar.faceCamera = true;
        configuredFillImage.type = Image.Type.Filled;
        configuredFillImage.fillMethod = Image.FillMethod.Horizontal;
        configuredFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        configuredFillImage.fillAmount = health.maxHealth > 0
            ? Mathf.Clamp01((float)health.Current / health.maxHealth)
            : 0f;
        EditorUtility.SetDirty(configuredSlider);
        EditorUtility.SetDirty(configuredHealthBar);
        EditorUtility.SetDirty(configuredFillImage);

        EditorUtility.SetDirty(canvas);
        EditorUtility.SetDirty(canvasRect);
        EditorUtility.SetDirty(canvasObject);
        return true;
    }

    [MenuItem("Bip_project/Aula 2/Configurar Ataque do Bip")]
    private static void ConfigurarAtaqueDoBip()
    {
        PlayerMovement bipMovement = EncontrarMovimentoDoBip(out _);
        if (bipMovement == null)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei um PlayerMovement ativo no objeto com tag Player.",
                "OK");
            return;
        }

        Animator animator = bipMovement.animator;
        if (animator == null)
        {
            animator = bipMovement.GetComponentInChildren<Animator>(true);
        }

        if (animator == null)
        {
            Debug.LogError("Não encontrei o Animator do Bip.", bipMovement);
            EditorUtility.DisplayDialog("Aula 2", "O Bip não possui Animator.", "OK");
            return;
        }

        AnimatorController controller = EncontrarControllerEditavel(animator);
        if (controller == null)
        {
            Debug.LogError("O Animator do Bip não usa um AnimatorController editável.", animator);
            EditorUtility.DisplayDialog(
                "Aula 2",
                "O Animator do Bip não usa um AnimatorController editável.",
                "OK");
            return;
        }

        AnimationClip attackClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(BipAttackClipPath);
        if (attackClip == null)
        {
            attackClip = CriarClipDeAtaque(animator);
            if (attackClip == null)
            {
                return;
            }
        }

        AnimatorControllerLayer[] layers = controller.layers;
        if (layers.Length == 0 || layers[0].stateMachine == null)
        {
            Debug.LogError("O AnimatorController do Bip não possui uma camada base configurada.", controller);
            EditorUtility.DisplayDialog("Aula 2", "A camada base do Animator do Bip está vazia.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Configurar ataque do Bip");
        int undoGroup = Undo.GetCurrentGroup();
        GarantirTriggerAttack(animator);

        AnimatorStateMachine stateMachine = layers[0].stateMachine;
        Undo.RecordObject(controller, "Adicionar ataque ao Animator do Bip");
        Undo.RecordObject(stateMachine, "Adicionar estado de ataque ao Bip");

        AnimatorState attackState = EncontrarEstado(stateMachine, "Bip_Attack");
        if (attackState == null)
        {
            attackState = stateMachine.AddState("Bip_Attack");
        }
        else
        {
            Undo.RecordObject(attackState, "Configurar estado de ataque do Bip");
        }

        attackState.motion = attackClip;
        attackState.writeDefaultValues = true;

        AnimatorStateTransition attackTransition = EncontrarTransicaoDeAtaque(stateMachine, attackState);
        if (attackTransition == null)
        {
            attackTransition = stateMachine.AddAnyStateTransition(attackState);
        }
        else
        {
            Undo.RecordObject(attackTransition, "Configurar transição de ataque do Bip");
            attackTransition.conditions = System.Array.Empty<AnimatorCondition>();
        }

        attackTransition.hasExitTime = false;
        attackTransition.duration = 0.05f;
        attackTransition.canTransitionToSelf = false;
        attackTransition.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

        AnimatorState defaultState = stateMachine.defaultState;
        if (defaultState == null || defaultState == attackState)
        {
            Debug.LogError("Não encontrei um estado padrão de locomoção para retornar após o ataque.", stateMachine);
            EditorUtility.DisplayDialog(
                "Aula 2",
                "O Animator não tem um estado padrão de locomoção para retornar após o ataque.",
                "OK");
            Undo.RevertAllDownToGroup(undoGroup);
            return;
        }

        AnimatorStateTransition returnTransition = EncontrarTransicao(attackState, defaultState);
        if (returnTransition == null)
        {
            returnTransition = attackState.AddTransition(defaultState);
        }
        else
        {
            Undo.RecordObject(returnTransition, "Configurar retorno da animação de ataque");
        }

        returnTransition.hasExitTime = true;
        returnTransition.exitTime = 0.95f;
        returnTransition.duration = 0.1f;
        returnTransition.conditions = System.Array.Empty<AnimatorCondition>();

        EditorUtility.SetDirty(attackState);
        EditorUtility.SetDirty(stateMachine);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(animator.gameObject.scene);
        Selection.activeGameObject = animator.gameObject;
        Debug.Log($"Ataque do Bip configurado com trigger Attack e o clipe {BipAttackClipPath}.", animator);
    }

    private static AnimatorController EncontrarControllerEditavel(Animator animator)
    {
        RuntimeAnimatorController controller = animator.runtimeAnimatorController;
        while (controller is AnimatorOverrideController overrideController)
        {
            controller = overrideController.runtimeAnimatorController;
        }

        return controller as AnimatorController;
    }

    private static AnimatorState EncontrarEstado(AnimatorStateMachine stateMachine, string stateName)
    {
        foreach (ChildAnimatorState childState in stateMachine.states)
        {
            if (childState.state.name == stateName)
            {
                return childState.state;
            }
        }

        return null;
    }

    private static AnimatorStateTransition EncontrarTransicaoDeAtaque(
        AnimatorStateMachine stateMachine,
        AnimatorState destination)
    {
        foreach (AnimatorStateTransition transition in stateMachine.anyStateTransitions)
        {
            if (transition.destinationState == destination)
            {
                return transition;
            }
        }

        return null;
    }

    private static AnimatorStateTransition EncontrarTransicao(AnimatorState source, AnimatorState destination)
    {
        foreach (AnimatorStateTransition transition in source.transitions)
        {
            if (transition.destinationState == destination)
            {
                return transition;
            }
        }

        return null;
    }

    private static AnimationClip CriarClipDeAtaque(Animator animator)
    {
        Transform attackBone = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        if (attackBone == null)
        {
            attackBone = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        }

        if (attackBone == null)
        {
            Debug.LogError("O Avatar do Bip não tem os ossos do braço direito necessários para criar o clipe de ataque.", animator);
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei o braço direito no Avatar humanoide do Bip para criar a animação.",
                "OK");
            return null;
        }

        GarantirPastaAsset("Assets/_Project/Art/Characters/Animations");
        AnimationClip clip = new AnimationClip
        {
            name = "Bip_Attack",
            frameRate = 30f,
            wrapMode = WrapMode.Once
        };

        string bonePath = AnimationUtility.CalculateTransformPath(attackBone, animator.transform);
        Quaternion baseRotation = attackBone.localRotation;
        float[] times = { 0f, 0.12f, 0.28f, 0.55f };
        float[] swingAngles = { 0f, -25f, 70f, 0f };
        Keyframe[] xKeys = new Keyframe[times.Length];
        Keyframe[] yKeys = new Keyframe[times.Length];
        Keyframe[] zKeys = new Keyframe[times.Length];
        Keyframe[] wKeys = new Keyframe[times.Length];

        for (int i = 0; i < times.Length; i++)
        {
            Quaternion rotation = baseRotation * Quaternion.Euler(0f, swingAngles[i], 0f);
            xKeys[i] = new Keyframe(times[i], rotation.x);
            yKeys[i] = new Keyframe(times[i], rotation.y);
            zKeys[i] = new Keyframe(times[i], rotation.z);
            wKeys[i] = new Keyframe(times[i], rotation.w);
        }

        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(bonePath, typeof(Transform), "localRotation.x"),
            new AnimationCurve(xKeys));
        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(bonePath, typeof(Transform), "localRotation.y"),
            new AnimationCurve(yKeys));
        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(bonePath, typeof(Transform), "localRotation.z"),
            new AnimationCurve(zKeys));
        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(bonePath, typeof(Transform), "localRotation.w"),
            new AnimationCurve(wKeys));
        AnimationUtility.SetAnimationEvents(clip, new[]
        {
            new AnimationEvent
            {
                time = 0.28f,
                functionName = "DealMeleeDamage"
            }
        });

        AssetDatabase.CreateAsset(clip, BipAttackClipPath);
        AssetDatabase.SaveAssets();
        return clip;
    }

    private static int GarantirLayerEnemy()
    {
        SerializedObject tagManager = new SerializedObject(
            AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");

        for (int i = 8; i < layers.arraySize; i++)
        {
            if (layers.GetArrayElementAtIndex(i).stringValue == EnemyLayerName)
            {
                return i;
            }
        }

        for (int i = 8; i < layers.arraySize; i++)
        {
            SerializedProperty layer = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(layer.stringValue))
            {
                layer.stringValue = EnemyLayerName;
                tagManager.ApplyModifiedProperties();
                return i;
            }
        }

        Debug.LogError("Não há slots de usuário livres para criar a layer Enemy.");
        return -1;
    }

    private static void ConfigurarLayersDeInimigos(int enemyLayer)
    {
        GameObject[] sceneObjects = UnityEngine.Object.FindObjectsByType<GameObject>();
        foreach (GameObject sceneObject in sceneObjects)
        {
            if (!sceneObject.scene.IsValid() ||
                (!sceneObject.name.Contains("Sentinela Rubra") &&
                 !sceneObject.name.Contains("Sentinela_Rubro") &&
                 !sceneObject.name.Contains("Imperador Rubro") &&
                 !sceneObject.name.Contains("Imperador_Rubro")))
            {
                continue;
            }

            foreach (Transform child in sceneObject.GetComponentsInChildren<Transform>(true))
            {
                Undo.RecordObject(child.gameObject, "Definir layer Enemy");
                child.gameObject.layer = enemyLayer;
                PrefabUtility.RecordPrefabInstancePropertyModifications(child.gameObject);
            }
        }
    }

    private static GameObject EncontrarObjetoNaCena(
        UnityEngine.SceneManagement.Scene scene,
        string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == objectName)
                {
                    return child.gameObject;
                }
            }
        }

        return null;
    }

    private static GameObject EncontrarObjetoFilho(Transform parent, string objectName)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == objectName)
            {
                return child.gameObject;
            }
        }

        return null;
    }

    private static bool TryGetGroundPosition(GameObject zone, out Vector3 position)
    {
        bool found = false;
        float largestArea = 0f;
        Bounds groundBounds = default;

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

        if (!found)
        {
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
        }

        position = found
            ? new Vector3(groundBounds.center.x, groundBounds.max.y, groundBounds.center.z)
            : Vector3.zero;
        return found;
    }

    private static bool CriarOuConfigurarInimigo(
        GameObject zone,
        string enemyName,
        GameObject model,
        Vector3 groundPosition,
        int enemyLayer)
    {
        GameObject enemy = EncontrarObjetoFilho(zone.transform, enemyName);
        if (enemy == null)
        {
            enemy = PrefabUtility.InstantiatePrefab(
                model,
                zone.scene) as GameObject;
            if (enemy == null)
            {
                Debug.LogError($"Não foi possível instanciar {model.name}.", model);
                return false;
            }

            Undo.RegisterCreatedObjectUndo(enemy, $"Adicionar {enemyName} à cena");
            Undo.SetTransformParent(enemy.transform, zone.transform, $"Colocar {enemyName} na zona");
            enemy.name = enemyName;
        }

        Undo.RecordObject(enemy.transform, $"Posicionar {enemyName} no piso");
        enemy.transform.rotation = Quaternion.identity;

        if (!TryGetRendererBounds(enemy, out Bounds modelBounds) || modelBounds.size.y <= Mathf.Epsilon)
        {
            Debug.LogError($"Não foi possível medir o modelo de {enemyName} para posicioná-lo no piso.", enemy);
            return false;
        }

        enemy.transform.position += new Vector3(
            groundPosition.x - modelBounds.center.x,
            groundPosition.y - modelBounds.min.y,
            groundPosition.z - modelBounds.center.z);

        Health health = enemy.GetComponent<Health>();
        if (health == null)
        {
            health = Undo.AddComponent<Health>(enemy);
        }
        else
        {
            Undo.RecordObject(health, $"Configurar vida de {enemyName}");
        }

        health.maxHealth = Mathf.Max(1, health.maxHealth);
        health.invulnerable = false;

        if (!ConfigurarColisaoDoInimigo(enemy, enemyName))
        {
            return false;
        }

        foreach (Transform child in enemy.GetComponentsInChildren<Transform>(true))
        {
            Undo.RecordObject(child.gameObject, $"Definir layer Enemy em {enemyName}");
            child.gameObject.layer = enemyLayer;
            PrefabUtility.RecordPrefabInstancePropertyModifications(child.gameObject);
        }

        EditorUtility.SetDirty(enemy);
        EditorUtility.SetDirty(health);
        PrefabUtility.RecordPrefabInstancePropertyModifications(enemy.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(health);
        return true;
    }

    private static bool ConfigurarColisaoDoInimigo(GameObject enemy, string enemyName)
    {
        if (!TryGetRendererBounds(enemy, out Bounds bounds) || bounds.size.y <= Mathf.Epsilon)
        {
            Debug.LogError($"Não foi possível medir o modelo de {enemyName} para ajustar sua colisão.", enemy);
            return false;
        }

        CapsuleCollider collider = enemy.GetComponent<CapsuleCollider>();
        if (collider == null)
        {
            collider = Undo.AddComponent<CapsuleCollider>(enemy);
        }
        else
        {
            Undo.RecordObject(collider, $"Ajustar colisão de {enemyName}");
        }

        Vector3 scale = enemy.transform.lossyScale;
        float scaleX = Mathf.Max(Mathf.Abs(scale.x), 0.0001f);
        float scaleY = Mathf.Max(Mathf.Abs(scale.y), 0.0001f);
        float scaleZ = Mathf.Max(Mathf.Abs(scale.z), 0.0001f);
        float radius = Mathf.Max(
            Mathf.Max(bounds.size.x / scaleX, bounds.size.z / scaleZ) * 0.3f,
            0.05f);

        collider.direction = 1;
        collider.center = enemy.transform.InverseTransformPoint(bounds.center);
        collider.radius = radius;
        collider.height = Mathf.Max(bounds.size.y / scaleY, radius * 2f);
        collider.isTrigger = false;
        collider.enabled = true;
        EditorUtility.SetDirty(collider);
        PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
        return true;
    }

    private static void GarantirTriggerAttack(Animator animator)
    {
        RuntimeAnimatorController controller = animator.runtimeAnimatorController;
        while (controller is AnimatorOverrideController overrideController)
        {
            controller = overrideController.runtimeAnimatorController;
        }

        AnimatorController animatorController = controller as AnimatorController;
        if (animatorController == null)
        {
            Debug.LogError("O Animator do Bip não usa um AnimatorController editável; não foi possível garantir o trigger Attack.", animator);
            return;
        }

        foreach (AnimatorControllerParameter parameter in animatorController.parameters)
        {
            if (parameter.name == "Attack" && parameter.type == AnimatorControllerParameterType.Trigger)
            {
                return;
            }
        }

        Undo.RecordObject(animatorController, "Adicionar trigger Attack ao Animator do Bip");
        animatorController.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        EditorUtility.SetDirty(animatorController);
        AssetDatabase.SaveAssets();
    }

    private static Transform EncontrarOuCriarPonto(Transform playerRoot, string pointName)
    {
        Transform point = playerRoot.Find(pointName);
        if (point != null)
        {
            return point;
        }

        GameObject pointObject = new GameObject(pointName);
        Undo.RegisterCreatedObjectUndo(pointObject, $"Criar {pointName} do Bip");
        Undo.SetTransformParent(pointObject.transform, playerRoot, $"Adicionar {pointName} ao Bip");
        return pointObject.transform;
    }

    private static float CalcularAlturaDoPeito(PlayerMovement bipMovement)
    {
        if (TryGetRendererBounds(bipMovement.gameObject, out Bounds bounds))
        {
            Vector3 localCenter = bipMovement.transform.InverseTransformPoint(bounds.center);
            float scaleY = Mathf.Max(Mathf.Abs(bipMovement.transform.lossyScale.y), 0.0001f);
            return localCenter.y + bounds.size.y / scaleY * 0.12f;
        }

        CharacterController controller = bipMovement.GetComponent<CharacterController>();
        return controller != null ? controller.center.y : 1.2f;
    }

    private static GameObject CriarPrefabPulsoDeLuz()
    {
        GarantirPastaAsset("Assets/_Project/Prefabs");

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        if (shader == null)
        {
            Debug.LogError("Não foi possível encontrar um shader para o material emissivo do Pulso de Luz.");
            return null;
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(LightPulseMaterialPath);
        if (material == null)
        {
            material = new Material(shader);
            material.name = "LightPulse_Material";
            AssetDatabase.CreateAsset(material, LightPulseMaterialPath);
        }
        else
        {
            material.shader = shader;
        }

        Color pulseColor = new Color(0f, 0.9f, 1f, 1f);
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", pulseColor);
        }

        if (material.HasProperty("_Color"))
        {
            material.SetColor("_Color", pulseColor);
        }

        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", pulseColor * 3f);
        }

        EditorUtility.SetDirty(material);

        GameObject pulse = null;
        bool loadedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LightPulsePrefabPath) != null;
        try
        {
            pulse = loadedPrefab
                ? PrefabUtility.LoadPrefabContents(LightPulsePrefabPath)
                : GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pulse.name = "LightPulse";
            pulse.transform.localPosition = Vector3.zero;
            pulse.transform.localRotation = Quaternion.identity;
            pulse.transform.localScale = Vector3.one * 0.4f;
            pulse.layer = LayerMask.NameToLayer("Default");

            MeshRenderer renderer = pulse.GetComponent<MeshRenderer>();
            if (renderer == null)
            {
                renderer = pulse.AddComponent<MeshRenderer>();
            }

            renderer.sharedMaterial = material;

            SphereCollider sphere = pulse.GetComponent<SphereCollider>();
            if (sphere == null)
            {
                sphere = pulse.AddComponent<SphereCollider>();
            }

            sphere.radius = 0.5f;
            sphere.isTrigger = true;

            Rigidbody body = pulse.GetComponent<Rigidbody>();
            if (body == null)
            {
                body = pulse.AddComponent<Rigidbody>();
            }

            body.useGravity = false;
            body.isKinematic = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;

            LightPulse lightPulse = pulse.GetComponent<LightPulse>();
            if (lightPulse == null)
            {
                lightPulse = pulse.AddComponent<LightPulse>();
            }

            lightPulse.damage = 15;
            lightPulse.lifetime = 3f;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(pulse, LightPulsePrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"Não foi possível salvar o prefab do Pulso de Luz em {LightPulsePrefabPath}.");
                return null;
            }

            AssetDatabase.SaveAssets();
            return prefab;
        }
        finally
        {
            if (pulse != null)
            {
                if (loadedPrefab)
                {
                    PrefabUtility.UnloadPrefabContents(pulse);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(pulse);
                }
            }
        }
    }

    private static void GarantirPastaAsset(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
        {
            return;
        }

        string parentFolder = System.IO.Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
        string folderName = System.IO.Path.GetFileName(folderPath);
        if (string.IsNullOrEmpty(parentFolder) || !AssetDatabase.IsValidFolder(parentFolder))
        {
            Debug.LogError($"Não foi possível encontrar a pasta pai de {folderPath}.");
            return;
        }

        string guid = AssetDatabase.CreateFolder(parentFolder, folderName);
        if (string.IsNullOrEmpty(guid) || !AssetDatabase.IsValidFolder(folderPath))
        {
            Debug.LogError($"Não foi possível criar a pasta {folderPath}.");
        }
    }

    [MenuItem("Bip_project/Aula 2/Configurar Lumen")]
    private static void ConfigurarLumen()
    {
        GameObject lumen = Selection.activeGameObject;
        if (lumen == null || !lumen.scene.IsValid() || !lumen.scene.isLoaded)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Selecione o objeto Arcano Lumen na Hierarchy antes de executar este menu.",
                "OK");
            return;
        }

        DialogueData dialogue = AssetDatabase.LoadAssetAtPath<DialogueData>(LumenDialoguePath);
        if (dialogue == null)
        {
            Debug.LogError($"Não encontrei o asset de diálogo do Lumen em {LumenDialoguePath}.");
            EditorUtility.DisplayDialog(
                "Aula 2",
                $"Não encontrei {LumenDialoguePath}. Crie as falas do Lumen antes de configurar a interação.",
                "OK");
            return;
        }

        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        if (font == null)
        {
            Debug.LogError("A fonte padrão do TextMeshPro não está disponível. Importe os TMP Essential Resources antes de configurar a interação.");
            EditorUtility.DisplayDialog(
                "Aula 2",
                "A fonte padrão do TextMeshPro não está disponível. No Unity, use Window > TextMeshPro > Import TMP Essential Resources e execute o menu novamente.",
                "OK");
            return;
        }

        PlayerMovement bipMovement = EncontrarMovimentoDoBip(out _);
        if (bipMovement == null)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei um PlayerMovement ativo no objeto com tag Player.",
                "OK");
            return;
        }

        DialogueUI dialogueUI = UnityEngine.Object.FindAnyObjectByType<DialogueUI>();
        if (dialogueUI == null)
        {
            dialogueUI = CriarCaixaDeDialogo(bipMovement, font);
        }

        if (dialogueUI == null)
        {
            Debug.LogError("Não foi possível criar ou encontrar a caixa de diálogo. A interação do Lumen não foi configurada.", lumen);
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não foi possível criar a caixa de diálogo. Verifique a Console e tente novamente.",
                "OK");
            return;
        }

        Undo.RecordObject(dialogueUI, "Ligar caixa de diálogo ao Bip");
        dialogueUI.bipMovement = bipMovement;
        dialogueUI.enabled = true;
        EditorUtility.SetDirty(dialogueUI);

        Undo.SetCurrentGroupName("Configurar interação do Lumen");
        int undoGroup = Undo.GetCurrentGroup();

        SphereCollider trigger = lumen.GetComponent<SphereCollider>();
        if (trigger == null)
        {
            trigger = Undo.AddComponent<SphereCollider>(lumen);
        }
        else
        {
            Undo.RecordObject(trigger, "Configurar trigger de interação do Lumen");
        }

        trigger.radius = 2.5f;
        trigger.isTrigger = true;
        trigger.enabled = true;
        EditorUtility.SetDirty(trigger);
        PrefabUtility.RecordPrefabInstancePropertyModifications(trigger);

        Rigidbody body = lumen.GetComponent<Rigidbody>();
        if (body == null)
        {
            body = Undo.AddComponent<Rigidbody>(lumen);
        }
        else
        {
            Undo.RecordObject(body, "Preparar física da interação do Lumen");
        }

        body.isKinematic = true;
        body.useGravity = false;
        body.detectCollisions = true;
        EditorUtility.SetDirty(body);
        PrefabUtility.RecordPrefabInstancePropertyModifications(body);

        Interactable interactable = lumen.GetComponent<Interactable>();
        if (interactable == null)
        {
            interactable = Undo.AddComponent<Interactable>(lumen);
        }
        else
        {
            Undo.RecordObject(interactable, "Ligar interação do Lumen");
        }

        TextMeshProUGUI prompt = EncontrarAvisoDeInteracao(lumen, interactable);
        Canvas canvas = prompt != null
            ? prompt.GetComponentInParent<Canvas>()
            : null;
        if (prompt == null)
        {
            canvas = CriarCanvasDoAviso(lumen);
            prompt = CriarTextoTMP(
                InteractPromptName,
                canvas.transform,
                font,
                50f,
                Color.white);
            RectTransform promptRect = prompt.rectTransform;
            promptRect.anchorMin = new Vector2(0.5f, 0f);
            promptRect.anchorMax = new Vector2(0.5f, 0f);
            promptRect.pivot = new Vector2(0.5f, 0.5f);
            promptRect.anchoredPosition = Vector2.zero;
            promptRect.sizeDelta = new Vector2(700f, 60f);
            prompt.alignment = TextAlignmentOptions.Center;
            prompt.textWrappingMode = TextWrappingModes.Normal;
            prompt.text = InteractPromptMessage;
        }
        else
        {
            Undo.RecordObject(prompt, "Configurar aviso de interação do Lumen");
            if (canvas == null || canvas.renderMode != RenderMode.WorldSpace)
            {
                canvas = CriarCanvasDoAviso(lumen);
                Undo.SetTransformParent(prompt.transform, canvas.transform, "Mover aviso para perto do Lumen");
            }

            prompt.text = InteractPromptMessage;
        }

        ConfigurarPosicaoAviso(lumen, bipMovement.transform, canvas, prompt);
        interactable.dialogue = dialogue;
        interactable.promptText = prompt;
        interactable.promptCanvas = canvas;
        interactable.playerMovement = bipMovement;
        EditorUtility.SetDirty(interactable);
        EditorUtility.SetDirty(canvas);
        EditorUtility.SetDirty(prompt);
        PrefabUtility.RecordPrefabInstancePropertyModifications(interactable);
        PrefabUtility.RecordPrefabInstancePropertyModifications(canvas);
        PrefabUtility.RecordPrefabInstancePropertyModifications(prompt);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(lumen.scene);
        Selection.activeGameObject = lumen;
        Debug.Log("Interação do Lumen configurada com trigger, aviso e diálogo.", lumen);
    }

    private static Canvas CriarCanvasDoAviso(GameObject lumen)
    {
        Canvas canvas = lumen.GetComponentInChildren<Canvas>(true);
        if (canvas != null && canvas.gameObject.name == "Canvas_Interactables")
        {
            Undo.RecordObject(canvas, "Configurar Canvas do aviso do Lumen");
            canvas.renderMode = RenderMode.WorldSpace;
            if (canvas.transform.parent != null)
            {
                Undo.SetTransformParent(canvas.transform, null, "Fixar aviso no mundo");
            }
            return canvas;
        }

        GameObject canvasObject = new GameObject(
            "Canvas_Interactables",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasObject, "Criar Canvas do aviso do Lumen");
        EditorSceneManager.MoveGameObjectToScene(canvasObject, lumen.scene);

        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 20;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(700f, 80f);

        canvasRect.localScale = Vector3.one * 0.003f;
        return canvas;
    }

    private static void ConfigurarPosicaoAviso(
        GameObject lumen,
        Transform bip,
        Canvas canvas,
        TextMeshProUGUI prompt)
    {
        if (canvas == null || prompt == null)
        {
            Debug.LogError("Não foi possível posicionar o aviso de interação do Lumen.", lumen);
            return;
        }

        Undo.RecordObject(canvas, "Posicionar aviso do Lumen");
        RectTransform canvasRect = canvas.GetComponent<RectTransform>();
        if (canvasRect == null)
        {
            Debug.LogError("O Canvas do aviso do Lumen não possui RectTransform.", canvas);
            return;
        }

        Undo.RecordObject(canvasRect, "Posicionar aviso do Lumen");
        if (canvas.transform.parent != null)
        {
            Undo.SetTransformParent(canvas.transform, null, "Fixar aviso no mundo");
        }

        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        canvasRect.sizeDelta = new Vector2(700f, 80f);
        canvasRect.localScale = Vector3.one * 0.003f;

        Vector3 lumenForward = Vector3.ProjectOnPlane(lumen.transform.forward, Vector3.up).normalized;
        Vector3 worldPosition;
        if (TryGetRendererBounds(lumen, out Bounds bounds))
        {
            float frontExtent = Mathf.Abs(lumenForward.x) * bounds.extents.x
                + Mathf.Abs(lumenForward.z) * bounds.extents.z;
            worldPosition = bounds.center + lumenForward * (frontExtent + 0.4f);
            worldPosition.y = bounds.max.y + 0.25f;
        }
        else
        {
            worldPosition = lumen.transform.position + lumenForward + Vector3.up * 2f;
        }

        RectTransform promptRect = prompt.rectTransform;
        Undo.RecordObject(promptRect, "Ajustar texto do aviso do Lumen");
        Vector3 directionToPlayer = bip.position - worldPosition;
        directionToPlayer = Vector3.ProjectOnPlane(directionToPlayer, Vector3.up);
        if (directionToPlayer.sqrMagnitude > 0.0001f)
        {
            canvasRect.rotation = Quaternion.LookRotation(directionToPlayer, Vector3.up);
        }

        canvasRect.position = worldPosition;

        promptRect.anchorMin = Vector2.zero;
        promptRect.anchorMax = Vector2.one;
        promptRect.offsetMin = Vector2.zero;
        promptRect.offsetMax = Vector2.zero;
        promptRect.anchoredPosition3D = Vector3.zero;
        promptRect.localPosition = Vector3.zero;
        promptRect.localRotation = Quaternion.identity;
        promptRect.localScale = Vector3.one;
        prompt.alignment = TextAlignmentOptions.Center;
        prompt.textWrappingMode = TextWrappingModes.Normal;
        prompt.fontSize = 50f;
        prompt.color = Color.white;
        prompt.text = InteractPromptMessage;
        prompt.gameObject.SetActive(false);
    }

    private static TextMeshProUGUI EncontrarAvisoDeInteracao(GameObject lumen, Interactable interactable)
    {
        TextMeshProUGUI assignedPrompt = interactable != null
            ? interactable.promptText as TextMeshProUGUI
            : null;
        if (assignedPrompt != null)
        {
            return assignedPrompt;
        }

        foreach (TextMeshProUGUI text in lumen.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (text.gameObject.name == InteractPromptName ||
                text.text.Contains("Pressione E") ||
                text.text.Contains("conversar"))
            {
                return text;
            }
        }

        Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>();
        foreach (Canvas candidate in canvases)
        {
            if (candidate.gameObject.scene != lumen.scene)
            {
                continue;
            }

            foreach (TextMeshProUGUI text in candidate.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (text.gameObject.name == InteractPromptName ||
                    text.text.Contains("Pressione E") ||
                    text.text.Contains("conversar"))
                {
                    return text;
                }
            }
        }

        return null;
    }

    [MenuItem("BipRPG/Aula 2/Criar Caixa de Diálogo")]
    private static void CriarCaixaDeDialogo()
    {
        DialogueUI existingDialogueUI = UnityEngine.Object.FindAnyObjectByType<DialogueUI>();
        if (existingDialogueUI != null)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "A caixa de diálogo já existe na cena. Ela foi mantida sem alterações.",
                "OK");
            Selection.activeGameObject = existingDialogueUI.gameObject;
            EditorGUIUtility.PingObject(existingDialogueUI);
            return;
        }

        PlayerMovement bipMovement = EncontrarMovimentoDoBip(out _);
        if (bipMovement == null)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei um PlayerMovement ativo no objeto com tag Player.",
                "OK");
            return;
        }

        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        if (font == null)
        {
            Debug.LogError("A fonte padrão do TextMeshPro não está disponível. Importe os TMP Essential Resources antes de criar a caixa de diálogo.");
            EditorUtility.DisplayDialog(
                "Aula 2",
                "A fonte padrão do TextMeshPro não está disponível. No Unity, use Window > TextMeshPro > Import TMP Essential Resources e execute o menu novamente.",
                "OK");
            return;
        }

        DialogueUI dialogueUI = CriarCaixaDeDialogo(bipMovement, font);
        if (dialogueUI == null)
        {
            return;
        }

        EditorSceneManager.MarkSceneDirty(bipMovement.gameObject.scene);
        Selection.activeGameObject = dialogueUI.gameObject;
        Debug.Log("Caixa de diálogo criada e ligada ao PlayerMovement ativo do Bip.", dialogueUI);
    }

    private static DialogueUI CriarCaixaDeDialogo(PlayerMovement bipMovement, TMP_FontAsset font)
    {
        Undo.SetCurrentGroupName("Criar caixa de diálogo");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject canvasObject = new GameObject(
            DialogueCanvasName,
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasObject, "Criar Canvas do diálogo");
        EditorSceneManager.MoveGameObjectToScene(canvasObject, bipMovement.gameObject.scene);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform panelRect = CriarRetangulo(DialoguePanelName, canvasObject.transform);
        panelRect.anchorMin = new Vector2(0f, 0f);
        panelRect.anchorMax = new Vector2(1f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.anchoredPosition = new Vector2(0f, 28f);
        panelRect.sizeDelta = new Vector2(-80f, 230f);
        Image panelBackground = Undo.AddComponent<Image>(panelRect.gameObject);
        panelBackground.color = new Color(0.025f, 0.045f, 0.08f, 0.94f);

        TextMeshProUGUI nameText = CriarTextoTMP(
            "NameText",
            panelRect,
            font,
            32f,
            new Color(0.25f, 0.9f, 1f, 1f));
        RectTransform nameRect = nameText.rectTransform;
        nameRect.anchorMin = new Vector2(0f, 1f);
        nameRect.anchorMax = new Vector2(1f, 1f);
        nameRect.pivot = new Vector2(0f, 1f);
        nameRect.offsetMin = new Vector2(32f, -70f);
        nameRect.offsetMax = new Vector2(-32f, -24f);
        nameText.alignment = TextAlignmentOptions.Left;
        nameText.text = "Arcano Lumen";

        TextMeshProUGUI lineText = CriarTextoTMP(
            "LineText",
            panelRect,
            font,
            28f,
            Color.white);
        RectTransform lineRect = lineText.rectTransform;
        lineRect.anchorMin = Vector2.zero;
        lineRect.anchorMax = Vector2.one;
        lineRect.offsetMin = new Vector2(32f, 28f);
        lineRect.offsetMax = new Vector2(-32f, -84f);
        lineText.alignment = TextAlignmentOptions.TopLeft;
        lineText.textWrappingMode = TextWrappingModes.Normal;
        lineText.text = string.Empty;

        panelRect.gameObject.SetActive(false);

        GameObject dialogueObject = new GameObject("DialogueUI");
        Undo.RegisterCreatedObjectUndo(dialogueObject, "Criar controlador do diálogo");
        dialogueObject.transform.SetParent(canvasObject.transform, false);
        DialogueUI dialogueUI = Undo.AddComponent<DialogueUI>(dialogueObject);
        dialogueUI.dialoguePanel = panelRect.gameObject;
        dialogueUI.nameText = nameText;
        dialogueUI.lineText = lineText;
        dialogueUI.bipMovement = bipMovement;
        EditorUtility.SetDirty(dialogueUI);

        Undo.CollapseUndoOperations(undoGroup);
        return dialogueUI;
    }

    [MenuItem("Bip_project/Aula 2/Criar Falas do Lumen")]
    private static void CriarFalasDoLumen()
    {
        UnityEngine.Object existingAsset = AssetDatabase.LoadMainAssetAtPath(LumenDialoguePath);
        if (existingAsset != null)
        {
            if (existingAsset is DialogueData existingDialogue)
            {
                EditorUtility.DisplayDialog(
                    "Aula 2",
                    "O asset de falas do Lumen já existe. Ele foi mantido sem alterações.",
                    "OK");
                Selection.activeObject = existingDialogue;
                EditorGUIUtility.PingObject(existingDialogue);
                return;
            }

            Debug.LogError($"Já existe um asset incompatível no caminho {LumenDialoguePath}. Nenhum dado foi sobrescrito.");
            EditorUtility.DisplayDialog(
                "Aula 2",
                $"Já existe outro tipo de asset no caminho {LumenDialoguePath}.",
                "OK");
            return;
        }

        const string dataFolder = "Assets/_Project/Data";
        if (!AssetDatabase.IsValidFolder(dataFolder))
        {
            string projectFolder = "Assets/_Project";
            if (!AssetDatabase.IsValidFolder(projectFolder))
            {
                Debug.LogError($"Não encontrei a pasta necessária para criar os dados: {projectFolder}");
                EditorUtility.DisplayDialog(
                    "Aula 2",
                    $"Não encontrei a pasta {projectFolder}.",
                    "OK");
                return;
            }

            string folderGuid = AssetDatabase.CreateFolder(projectFolder, "Data");
            if (string.IsNullOrEmpty(folderGuid) || !AssetDatabase.IsValidFolder(dataFolder))
            {
                Debug.LogError($"Não foi possível criar a pasta de dados: {dataFolder}");
                EditorUtility.DisplayDialog(
                    "Aula 2",
                    $"Não foi possível criar a pasta {dataFolder}.",
                    "OK");
                return;
            }
        }

        DialogueData dialogue = ScriptableObject.CreateInstance<DialogueData>();
        dialogue.speakerName = "Arcano Lumen";
        dialogue.lines = new List<string>
        {
            "Bip! Você ainda brilha azul.",
            "O Imperador Rubro roubou o Núcleo Aurora.",
            "Leve o Pulso de Luz. Use quando ele baixar a guarda."
        };
        dialogue.unlocksLightPulse = true;

        AssetDatabase.CreateAsset(dialogue, LumenDialoguePath);
        if (AssetDatabase.LoadAssetAtPath<DialogueData>(LumenDialoguePath) == null)
        {
            Debug.LogError($"Não foi possível criar o asset de falas em {LumenDialoguePath}.");
            UnityEngine.Object.DestroyImmediate(dialogue);
            return;
        }

        EditorUtility.SetDirty(dialogue);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Selection.activeObject = dialogue;
        EditorGUIUtility.PingObject(dialogue);
        Debug.Log($"Falas do Arcano Lumen criadas em {LumenDialoguePath}.", dialogue);
    }

    [MenuItem("Bip_project/Aula 2/Criar Barra de Vida")]
    private static void CriarBarraDeVida()
    {
        GameObject bip = null;
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject player in players)
        {
            if (bip == null)
            {
                bip = player;
            }

            PlayerMovement movement = player.GetComponent<PlayerMovement>();
            if (movement != null && movement.enabled)
            {
                bip = player;
                break;
            }
        }

        if (bip == null)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei um objeto ativo com a tag Player na cena aberta.",
                "OK");
            return;
        }

        if (GameObject.Find(CanvasName) != null)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "A barra de vida do Bip já existe na cena.",
                "OK");
            return;
        }

        Undo.SetCurrentGroupName("Criar barra de vida do Bip");
        int undoGroup = Undo.GetCurrentGroup();

        Health health = bip.GetComponent<Health>();
        if (health == null)
        {
            health = Undo.AddComponent<Health>(bip);
        }

        GameObject canvasObject = new GameObject(CanvasName, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(canvasObject, "Criar Canvas da barra de vida");

        Canvas canvas = Undo.AddComponent<Canvas>(canvasObject);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = Undo.AddComponent<CanvasScaler>(canvasObject);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        Undo.AddComponent<GraphicRaycaster>(canvasObject);

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        RectTransform sliderRect = CriarRetangulo("BarraDeVida", canvasRect);
        sliderRect.anchorMin = new Vector2(0f, 1f);
        sliderRect.anchorMax = new Vector2(0f, 1f);
        sliderRect.pivot = new Vector2(0f, 1f);
        sliderRect.anchoredPosition = new Vector2(32f, -32f);
        sliderRect.sizeDelta = new Vector2(360f, 28f);

        Slider slider = Undo.AddComponent<Slider>(sliderRect.gameObject);
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 1f;
        slider.direction = Slider.Direction.LeftToRight;
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;

        Image background = Undo.AddComponent<Image>(sliderRect.gameObject);
        background.color = new Color(0.06f, 0.1f, 0.14f, 0.9f);
        slider.targetGraphic = background;

        RectTransform fillArea = CriarRetangulo("Fill Area", sliderRect);
        fillArea.anchorMin = Vector2.zero;
        fillArea.anchorMax = Vector2.one;
        fillArea.offsetMin = new Vector2(4f, 4f);
        fillArea.offsetMax = new Vector2(-4f, -4f);

        RectTransform fill = CriarRetangulo("Fill", fillArea);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;

        Image fillImage = Undo.AddComponent<Image>(fill.gameObject);
        fillImage.color = new Color(0f, 0.85f, 1f, 1f);
        slider.fillRect = fill;

        HealthBar healthBar = Undo.AddComponent<HealthBar>(sliderRect.gameObject);
        healthBar.slider = slider;
        healthBar.health = health;
        EditorUtility.SetDirty(healthBar);
        EditorUtility.SetDirty(health);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(bip.scene);
        Selection.activeGameObject = canvasObject;
    }

    [MenuItem("Bip_project/Aula 2/Adicionar Arcano Lumen à Zona 2")]
    [MenuItem("Bip_project/Aula 2/Configurar Câmera do Lumen")]
    private static void AdicionarArcanoLumenAZona2()
    {
        GameObject zona2 = GameObject.Find("Zona2_Patio");
        if (zona2 == null)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei Zona2_Patio na cena aberta.",
                "OK");
            return;
        }

        Transform bip = EncontrarAlvoDoBip();
        if (bip == null)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei um objeto Player com PlayerMovement ativo. Configure o Bip antes de adicionar o Lumen.",
                "OK");
            return;
        }

        Camera cameraPrincipal = Camera.main;
        if (cameraPrincipal == null)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei uma câmera com a tag MainCamera. Configure a câmera antes de preparar o Lumen.",
                "OK");
            return;
        }

        GameObject lumenExistente = GameObject.Find(LumenName);
        if (lumenExistente != null && lumenExistente.transform.IsChildOf(zona2.transform))
        {
            ConfigurarOlharDoLumen(lumenExistente, bip);
            AjustarAlturaLumen(lumenExistente, bip.gameObject);
            ConfigurarColisaoDoLumen(lumenExistente);
            ConfigurarCameraDoBip(cameraPrincipal, bip);
            EditorSceneManager.MarkSceneDirty(zona2.scene);
            Selection.activeGameObject = lumenExistente;
            Debug.Log("Lumen permanece parado na Zona2_Patio, acompanha Bip com o olhar, tem colisão e a câmera segue Bip.", lumenExistente);
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LumenPrefabPath);
        if (prefab == null)
        {
            Debug.LogError($"Não foi possível carregar o prefab do Arcano Lumen: {LumenPrefabPath}");
            EditorUtility.DisplayDialog(
                "Aula 2",
                $"Não encontrei o prefab do Arcano Lumen em {LumenPrefabPath}.",
                "OK");
            return;
        }

        Undo.SetCurrentGroupName("Adicionar Arcano Lumen à Zona 2");
        int undoGroup = Undo.GetCurrentGroup();
        GameObject lumen = lumenExistente;

        if (lumen == null)
        {
            lumen = (GameObject)PrefabUtility.InstantiatePrefab(prefab, zona2.scene);
            if (lumen == null)
            {
                Debug.LogError("O Unity não conseguiu instanciar o prefab do Arcano Lumen.");
                return;
            }

            Undo.RegisterCreatedObjectUndo(lumen, "Adicionar Arcano Lumen à Zona 2");
            lumen.name = LumenName;
        }

        Undo.SetTransformParent(lumen.transform, zona2.transform, "Mover Arcano Lumen para a Zona 2");
        Undo.RecordObject(lumen.transform, "Posicionar Arcano Lumen na Zona 2");
        lumen.transform.localPosition = new Vector3(0f, 0f, 66f);
        lumen.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        ConfigurarOlharDoLumen(lumen, bip);
        AjustarAlturaLumen(lumen, bip.gameObject);
        ConfigurarColisaoDoLumen(lumen);
        ConfigurarCameraDoBip(cameraPrincipal, bip);

        Undo.CollapseUndoOperations(undoGroup);
        EditorUtility.SetDirty(lumen);
        EditorSceneManager.MarkSceneDirty(zona2.scene);
        Selection.activeGameObject = lumen;
        Debug.Log("Arcano Lumen configurado parado na Zona2_Patio, olhando para Bip e com colisão; câmera segue Bip.", lumen);
    }

    [MenuItem("Bip_project/Aula 2/Adicionar Colisão ao Lumen")]
    private static void AdicionarColisaoAoLumen()
    {
        GameObject lumen = GameObject.Find(LumenName);
        if (lumen == null)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei Arcano Lumen na cena aberta. Adicione-o primeiro à Zona 2.",
                "OK");
            return;
        }

        if (!ConfigurarColisaoDoLumen(lumen))
        {
            return;
        }

        EditorSceneManager.MarkSceneDirty(lumen.scene);
        Selection.activeGameObject = lumen;
    }

    [MenuItem("Bip_project/Aula 2/Corrigir Colisão de Bip e Lumen")]
    private static void CorrigirColisaoDeBipELumen()
    {
        PlayerMovement movement = EncontrarMovimentoDoBip(out CharacterController controller);
        if (movement == null)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei um objeto Player com PlayerMovement na cena aberta.",
                "OK");
            return;
        }

        GameObject bip = movement.gameObject;
        Undo.SetCurrentGroupName("Corrigir colisão de Bip e Lumen");
        int undoGroup = Undo.GetCurrentGroup();

        if (controller == null)
        {
            controller = Undo.AddComponent<CharacterController>(bip);
        }
        else
        {
            Undo.RecordObject(controller, "Ativar e ajustar colisão de Bip");
        }

        controller.enabled = true;
        if (!AjustarCharacterController(bip, controller))
        {
            Undo.RevertAllDownToGroup(undoGroup);
            return;
        }

        Undo.RecordObject(movement, "Ativar movimento do Bip");
        movement.enabled = true;
        EditorUtility.SetDirty(movement);

        foreach (GameObject player in GameObject.FindGameObjectsWithTag("Player"))
        {
            if (player == bip || !player.transform.IsChildOf(bip.transform))
            {
                continue;
            }

            foreach (PlayerMovement duplicateMovement in player.GetComponents<PlayerMovement>())
            {
                if (!duplicateMovement.enabled)
                {
                    continue;
                }

                Undo.RecordObject(duplicateMovement, "Desativar movimento duplicado do Bip");
                duplicateMovement.enabled = false;
                EditorUtility.SetDirty(duplicateMovement);
            }
        }

        GameObject lumen = GameObject.Find(LumenName);
        if (lumen != null && !ConfigurarColisaoDoLumen(lumen))
        {
            Undo.RevertAllDownToGroup(undoGroup);
            return;
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(bip.scene);
        Selection.activeGameObject = bip;
        if (lumen == null)
        {
            Debug.Log("Colisão do Bip ajustada. Adicionando o Lumen à Zona 2 com colisão.", bip);
            AdicionarArcanoLumenAZona2();
            return;
        }

        Debug.Log("Colisões do Bip e do Lumen ajustadas; o Lumen permanece parado.", bip);
    }

    [MenuItem("Bip_project/Aula 2/Ajustar Altura do Lumen ao Bip")]
    private static void AjustarAlturaDoLumenAoBip()
    {
        GameObject lumen = GameObject.Find(LumenName);
        if (lumen == null)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei Arcano Lumen na cena aberta. Adicione-o primeiro à Zona 2.",
                "OK");
            return;
        }

        Transform bip = EncontrarAlvoDoBip();
        if (bip == null)
        {
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não encontrei um objeto Player com PlayerMovement ativo.",
                "OK");
            return;
        }

        if (!AjustarAlturaLumen(lumen, bip.gameObject))
        {
            return;
        }

        EditorSceneManager.MarkSceneDirty(lumen.scene);
        Selection.activeGameObject = lumen;
    }

    private static Transform EncontrarAlvoDoBip()
    {
        PlayerMovement movement = EncontrarMovimentoDoBip(out _);
        return movement != null ? movement.transform : null;
    }

    private static PlayerMovement EncontrarMovimentoDoBip(out CharacterController controller)
    {
        PlayerMovement selectedMovement = null;
        CharacterController selectedController = null;

        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject player in players)
        {
            foreach (PlayerMovement movement in player.GetComponents<PlayerMovement>())
            {
                if (!movement.enabled)
                {
                    continue;
                }

                CharacterController candidateController = player.GetComponent<CharacterController>();
                if (selectedMovement == null ||
                    (candidateController != null && candidateController.enabled &&
                     (selectedController == null || !selectedController.enabled)) ||
                    (candidateController != null && candidateController.enabled &&
                     selectedController != null && selectedController.enabled &&
                     movement.transform.IsChildOf(selectedMovement.transform)))
                {
                    selectedMovement = movement;
                    selectedController = candidateController;
                }
            }
        }

        controller = selectedController;
        return selectedMovement;
    }

    private static bool AjustarCharacterController(GameObject character, CharacterController controller)
    {
        if (!TryGetRendererBounds(character, out Bounds bounds) || bounds.size.y <= Mathf.Epsilon)
        {
            Debug.LogError("Não foi possível ajustar o CharacterController: o Bip não tem renderers ativos.", character);
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não foi possível medir o modelo do Bip para ajustar sua colisão.",
                "OK");
            return false;
        }

        Vector3 scale = character.transform.lossyScale;
        float scaleX = Mathf.Max(Mathf.Abs(scale.x), 0.0001f);
        float scaleY = Mathf.Max(Mathf.Abs(scale.y), 0.0001f);
        float scaleZ = Mathf.Max(Mathf.Abs(scale.z), 0.0001f);
        float horizontalSize = Mathf.Min(bounds.size.x / scaleX, bounds.size.z / scaleZ);
        float radius = Mathf.Max(0.05f, horizontalSize * 0.25f);
        float height = Mathf.Max(bounds.size.y / scaleY, radius * 2f);

        controller.height = height;
        controller.radius = Mathf.Min(radius, height * 0.45f);
        controller.center = character.transform.InverseTransformPoint(bounds.center);
        controller.stepOffset = Mathf.Min(0.3f, height * 0.2f);
        controller.skinWidth = Mathf.Min(0.02f, controller.radius * 0.1f);
        controller.minMoveDistance = 0f;
        controller.enabled = true;
        EditorUtility.SetDirty(controller);
        PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
        return true;
    }

    private static bool AjustarAlturaLumen(GameObject lumen, GameObject bip)
    {
        if (!TryGetRendererBounds(lumen, out Bounds lumenBounds))
        {
            Debug.LogError("Não foi possível redimensionar o Lumen: o modelo não tem renderers ativos.", lumen);
            EditorUtility.DisplayDialog(
                "Aula 2",
                "O Arcano Lumen não possui renderers ativos para medir sua altura.",
                "OK");
            return false;
        }

        if (!TryGetRendererBounds(bip, out Bounds bipBounds))
        {
            Debug.LogError("Não foi possível redimensionar o Lumen: não há renderers ativos no Bip.", bip);
            EditorUtility.DisplayDialog(
                "Aula 2",
                "O Bip não possui renderers ativos para medir sua altura.",
                "OK");
            return false;
        }

        if (lumenBounds.size.y <= Mathf.Epsilon || bipBounds.size.y <= Mathf.Epsilon)
        {
            Debug.LogError("Não foi possível redimensionar o Lumen: a altura medida é zero.", lumen);
            EditorUtility.DisplayDialog("Aula 2", "Não foi possível medir a altura dos modelos.", "OK");
            return false;
        }

        float factor = bipBounds.size.y / lumenBounds.size.y;
        Undo.RecordObject(lumen.transform, "Ajustar altura do Lumen à do Bip");
        lumen.transform.localScale *= factor;
        PrefabUtility.RecordPrefabInstancePropertyModifications(lumen.transform);
        EditorUtility.SetDirty(lumen.transform);
        Debug.Log(
            $"Altura do Lumen ajustada à do Bip ({bipBounds.size.y:F2} m). Escala aplicada: {factor:F3}.",
            lumen);
        return true;
    }

    private static bool TryGetRendererBounds(GameObject character, out Bounds bounds)
    {
        bool foundRenderer = false;
        bounds = default;

        foreach (Renderer renderer in character.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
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

        return foundRenderer;
    }

    private static bool ConfigurarColisaoDoLumen(GameObject lumen)
    {
        if (!TryGetRendererBounds(lumen, out Bounds bounds) || bounds.size.y <= Mathf.Epsilon)
        {
            Debug.LogError("Não foi possível adicionar colisão ao Lumen: não há renderers ativos para medir.", lumen);
            EditorUtility.DisplayDialog(
                "Aula 2",
                "Não foi possível medir o modelo do Lumen para criar sua colisão.",
                "OK");
            return false;
        }

        Rigidbody body = lumen.GetComponent<Rigidbody>();
        if (body == null)
        {
            body = Undo.AddComponent<Rigidbody>(lumen);
        }
        else
        {
            Undo.RecordObject(body, "Impedir que o Lumen seja empurrado");
        }

        body.isKinematic = true;
        body.useGravity = false;
        body.detectCollisions = true;
        EditorUtility.SetDirty(body);

        CapsuleCollider collider = lumen.GetComponent<CapsuleCollider>();
        if (collider == null)
        {
            collider = Undo.AddComponent<CapsuleCollider>(lumen);
        }
        else
        {
            Undo.RecordObject(collider, "Ajustar colisão do Lumen ao modelo");
        }

        Vector3 scale = lumen.transform.lossyScale;
        float scaleX = Mathf.Max(Mathf.Abs(scale.x), 0.0001f);
        float scaleY = Mathf.Max(Mathf.Abs(scale.y), 0.0001f);
        float scaleZ = Mathf.Max(Mathf.Abs(scale.z), 0.0001f);
        float horizontalScale = Mathf.Max(scaleX, scaleZ);
        float radius = Mathf.Max(
            Mathf.Max(bounds.size.x, bounds.size.z) * 0.45f / horizontalScale,
            0.05f);

        collider.direction = 1;
        collider.center = lumen.transform.InverseTransformPoint(bounds.center);
        collider.radius = radius;
        collider.height = Mathf.Max(bounds.size.y / scaleY, radius * 2f);
        collider.isTrigger = false;
        collider.enabled = true;
        EditorUtility.SetDirty(collider);
        PrefabUtility.RecordPrefabInstancePropertyModifications(body);
        PrefabUtility.RecordPrefabInstancePropertyModifications(collider);

        Debug.Log(
            $"Colisão sólida do Lumen ajustada ao modelo ({bounds.size.y:F2} m de altura).",
            lumen);
        return true;
    }

    private static void ConfigurarOlharDoLumen(GameObject lumen, Transform bip)
    {
        LumenLookAtPlayer look = lumen.GetComponent<LumenLookAtPlayer>();
        if (look == null)
        {
            look = Undo.AddComponent<LumenLookAtPlayer>(lumen);
        }
        else
        {
            Undo.RecordObject(look, "Ligar olhar do Lumen ao Bip");
        }

        look.target = bip;
        EditorUtility.SetDirty(look);
    }

    private static void ConfigurarCameraDoBip(Camera cameraPrincipal, Transform bip)
    {
        PlayerCameraFollow cameraFollow = cameraPrincipal.GetComponent<PlayerCameraFollow>();
        if (cameraFollow == null)
        {
            cameraFollow = Undo.AddComponent<PlayerCameraFollow>(cameraPrincipal.gameObject);
        }
        else
        {
            Undo.RecordObject(cameraFollow, "Fazer a câmera acompanhar Bip");
        }

        cameraFollow.target = bip;
        cameraFollow.positionSmoothTime = 0.12f;
        cameraFollow.directionSmoothTime = 0.1f;
        cameraFollow.rotationSpeed = 12f;
        cameraFollow.mouseSensitivity = 0.12f;
        cameraFollow.minPitch = -15f;
        cameraFollow.maxPitch = 65f;
        cameraFollow.enabled = true;
        EditorUtility.SetDirty(cameraFollow);

        PlayerMovement movement = bip.GetComponent<PlayerMovement>();
        if (movement != null)
        {
            Undo.RecordObject(movement, "Usar a câmera principal no movimento de Bip");
            movement.cam = cameraPrincipal;
            EditorUtility.SetDirty(movement);
        }
    }

    private static TextMeshProUGUI CriarTextoTMP(
        string nome,
        Transform pai,
        TMP_FontAsset font,
        float fontSize,
        Color color)
    {
        GameObject textObject = new GameObject(nome, typeof(RectTransform), typeof(TextMeshProUGUI));
        Undo.RegisterCreatedObjectUndo(textObject, $"Criar {nome} do diálogo");
        textObject.transform.SetParent(pai, false);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = fontSize;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform CriarRetangulo(string nome, Transform pai)
    {
        GameObject elemento = new GameObject(nome, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(elemento, $"Criar {nome} da barra de vida");
        elemento.transform.SetParent(pai, false);
        return elemento.GetComponent<RectTransform>();
    }
}
