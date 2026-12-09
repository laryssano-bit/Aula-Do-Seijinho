using UnityEditor;
using UnityEditor.Animations;
using UnityEditorInternal;
using UnityEngine;
using System.IO;
using System.Linq;

public static class Aula1Setup
{
    private const string RootName = "Aula1_Greybox";
    private const string BipAnimatorControllerPath = "Assets/_Project/Art/Characters/Bip.controller";
    private const string BipAnimationFolder = "Assets/_Project/Art/Characters/Animations";
    private const string BipAnimationModelPath = BipAnimationSetup.ModelPath;
    private const string BipBaseColorTexturePath =
        "Assets/_Project/Art/Characters/Bip_20261204/Meshy_AI_Cute_Explorer_Robot_Rigged_20261204_animated_mixamo_All_animation.png";
    private const string BipNormalTexturePath = "";
    private const string BipMaterialPath =
        "Assets/_Project/Art/Characters/Bip_20261204/Bip_20261204_URP.mat";

    [MenuItem("Bip_project/Aula 1/Montar Greybox")]
    private static void MontarGreybox()
    {
        var cena = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!cena.IsValid())
        {
            EditorUtility.DisplayDialog("Aula 1", "Abra uma cena antes de montar o greybox.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Montar greybox da Aula 1");
        int undoGroup = Undo.GetCurrentGroup();

        int greyboxesRemovidos = 0;
        foreach (GameObject objetoRaiz in cena.GetRootGameObjects())
        {
            if (objetoRaiz.name != RootName)
            {
                continue;
            }

            Undo.DestroyObjectImmediate(objetoRaiz);
            greyboxesRemovidos++;
        }

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Criar raiz do greybox");

        var cinza = CriarMaterialCinza();

        var zona1 = CriarGrupo(root, "Zona1_Vila");
        CriarCubo("Chao_Vila", new Vector3(0f, -0.1f, 0f), new Vector3(40f, 0.2f, 40f), zona1, cinza);
        CriarCilindro("Praca_Circular", new Vector3(0f, -0.1f, 0f), new Vector3(10f, 0.1f, 10f), zona1, cinza);

        var corredor = CriarGrupo(root, "Corredor");
        CriarCubo("Chao_Corredor", new Vector3(0f, -0.1f, 30f), new Vector3(6f, 0.2f, 20f), corredor, cinza);

        var zona2 = CriarGrupo(root, "Zona2_Patio");
        CriarCubo("Chao_Patio", new Vector3(0f, -0.1f, 55f), new Vector3(50f, 0.2f, 30f), zona2, cinza);

        CriarMuroComPortao("Muro_Norte", 40f, zona2, cinza);
        CriarMuroComPortao("Muro_Sul", 70f, zona2, cinza);
        CriarCubo("Muro_Oeste", new Vector3(-24.75f, 1.5f, 55f), new Vector3(0.5f, 3f, 30f), zona2, cinza);
        CriarCubo("Muro_Leste", new Vector3(24.75f, 1.5f, 55f), new Vector3(0.5f, 3f, 30f), zona2, cinza);

        CriarCaixas(zona2, cinza);

        var portao = CriarGrupo(root, "Portao");
        CriarCubo("Chao_Portao", new Vector3(0f, -0.1f, 72.5f), new Vector3(6f, 0.2f, 5f), portao, cinza);

        var zona3 = CriarGrupo(root, "Zona3_Forja");
        CriarCilindro("Arena_Forja", new Vector3(0f, -0.1f, 90f), new Vector3(30f, 0.1f, 30f), zona3, cinza);

        var pilares = new[]
        {
            new Vector3(-8f, 2.5f, 82f),
            new Vector3(8f, 2.5f, 82f),
            new Vector3(-8f, 2.5f, 98f),
            new Vector3(8f, 2.5f, 98f)
        };

        for (int i = 0; i < pilares.Length; i++)
        {
            CriarCubo($"Pilar_{i + 1:00}", pilares[i], new Vector3(2f, 5f, 2f), zona3, cinza);
        }

        GameObject pisoSeguranca = CriarCubo(
            "Piso_Seguranca",
            new Vector3(0f, -1f, 45f),
            new Vector3(60f, 1f, 140f),
            root,
            cinza);
        pisoSeguranca.GetComponent<Renderer>().enabled = false;

        Undo.CollapseUndoOperations(undoGroup);
        EditorUtility.SetDirty(root);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(cena);
        Selection.activeGameObject = root;

        Debug.Log(
            $"Greybox da Aula 1 recriado na cena aberta. Instâncias antigas removidas: {greyboxesRemovidos}.",
            root);
    }

    [MenuItem("Bip_project/Aula 1/Corrigir Entrada do Pátio")]
    private static void CorrigirEntradaDoPatio()
    {
        GameObject greybox = GameObject.Find(RootName);
        Transform patio = greybox != null ? greybox.transform.Find("Zona2_Patio") : null;
        GameObject oeste = patio != null ? patio.Find("Muro_Norte_Oeste")?.gameObject : null;
        GameObject leste = patio != null ? patio.Find("Muro_Norte_Leste")?.gameObject : null;
        if (oeste == null || leste == null)
        {
            EditorUtility.DisplayDialog(
                "Aula 1",
                "Não encontrei os dois segmentos da entrada dentro de Aula1_Greybox/Zona2_Patio. Monte o greybox primeiro.",
                "OK");
            return;
        }

        Undo.SetCurrentGroupName("Abrir entrada do pátio");
        int undoGroup = Undo.GetCurrentGroup();
        ConfigurarSegmentoDoPortao(oeste.transform, -16.5f);
        ConfigurarSegmentoDoPortao(leste.transform, 16.5f);

        UnityEngine.SceneManagement.Scene cena = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        int collidersDesativados = DesativarCollidersNoVao(cena);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(cena);
        Undo.CollapseUndoOperations(undoGroup);
        Debug.Log(
            $"Entrada do pátio corrigida: vão livre de 16 m; " +
            $"{collidersDesativados} collider(s) sólido(s) extra(s) desativado(s) no vão.");
    }

    [MenuItem("Bip_project/Aula 1/Corrigir Entrada do Pátio", true)]
    private static bool ValidarCorrigirEntradaDoPatio()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static void ConfigurarSegmentoDoPortao(Transform segmento, float posicaoX)
    {
        Undo.RecordObject(segmento, "Reposicionar segmento do portão");
        Vector3 position = segmento.position;
        position.x = posicaoX;
        position.y = 1.5f;
        position.z = 40f;
        segmento.position = position;

        Vector3 scale = segmento.localScale;
        scale.x = 17f;
        scale.y = 3f;
        scale.z = 0.5f;
        segmento.localScale = scale;

        EditorUtility.SetDirty(segmento);
        PrefabUtility.RecordPrefabInstancePropertyModifications(segmento);
    }

    private static int DesativarCollidersNoVao(UnityEngine.SceneManagement.Scene cena)
    {
        Bounds volumeEntrada = new Bounds(
            new Vector3(0f, 1.35f, 40f),
            new Vector3(8f, 2.4f, 4f));
        int desativados = 0;
        int playerLayer = LayerMask.NameToLayer("Player");

        foreach (GameObject root in cena.GetRootGameObjects())
        {
            foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
            {
                if (!collider.enabled ||
                    collider.isTrigger ||
                    !collider.gameObject.activeInHierarchy ||
                    !collider.bounds.Intersects(volumeEntrada) ||
                    PertenceAoPlayer(collider.transform, playerLayer) ||
                    collider.GetComponentInParent<PatioGate>(true) != null)
                {
                    continue;
                }

                Undo.RecordObject(collider, "Liberar collider invisível na entrada do pátio");
                collider.enabled = false;
                EditorUtility.SetDirty(collider);
                PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
                Debug.LogWarning(
                    $"Desativei o collider que bloqueava a entrada do pátio: " +
                    $"{collider.name} em {collider.transform.position}, bounds={collider.bounds}.",
                    collider);
                desativados++;
            }
        }

        if (desativados == 0)
        {
            Debug.Log(
                "Nenhum collider sólido extra encontrado no volume da entrada " +
                "(x -4..4, y 0.15..2.55, z 38..42).");
        }

        return desativados;
    }

    private static bool PertenceAoPlayer(Transform alvo, int playerLayer)
    {
        for (Transform atual = alvo; atual != null; atual = atual.parent)
        {
            if (atual.CompareTag("Player") ||
                (playerLayer >= 0 && atual.gameObject.layer == playerLayer))
            {
                return true;
            }
        }

        return false;
    }

    [MenuItem("Bip_project/Aula 1/Configurar Bip")]
    private static void ConfigurarBip()
    {
        GameObject selecionado = Selection.activeGameObject;
        if (selecionado == null)
        {
            EditorUtility.DisplayDialog("Aula 1", "Selecione o objeto Bip na cena.", "OK");
            return;
        }

        if (selecionado.name == RootName || !TemTamanhoDePersonagem(selecionado))
        {
            EditorUtility.DisplayDialog(
                "Aula 1",
                "O objeto selecionado parece ser o greybox ou uma área grande. Selecione o objeto raiz do personagem Bip.",
                "OK");
            return;
        }

        Undo.SetCurrentGroupName("Configurar Bip");
        int undoGroup = Undo.GetCurrentGroup();

        RepararGreyboxNaCena(selecionado.scene);

        InternalEditorUtility.AddTag("Player");
        Undo.RecordObject(selecionado, "Definir tag Player");
        selecionado.tag = "Player";

        int layer = CriarOuObterLayer("Player");
        if (layer >= 0)
        {
            foreach (Transform transform in selecionado.transform.GetComponentsInChildren<Transform>(true))
            {
                Undo.RecordObject(transform.gameObject, "Aplicar layer Player");
                transform.gameObject.layer = layer;
            }
        }

        CharacterController controller = selecionado.GetComponent<CharacterController>();
        if (controller == null)
        {
            controller = Undo.AddComponent<CharacterController>(selecionado);
        }

        AjustarCharacterController(selecionado, controller);

        Component movement = AdicionarOuObterPlayerMovement(selecionado);
        if (movement != null)
        {
            SerializedObject movementSerialized = new SerializedObject(movement);
            SerializedProperty camProperty = movementSerialized.FindProperty("cam");
            if (camProperty != null && camProperty.objectReferenceValue == null)
            {
                camProperty.objectReferenceValue = Camera.main;
            }

            SerializedProperty animatorProperty = movementSerialized.FindProperty("animator");
            if (animatorProperty != null && animatorProperty.objectReferenceValue == null)
            {
                animatorProperty.objectReferenceValue = selecionado.GetComponentInChildren<Animator>();
            }

            movementSerialized.ApplyModifiedProperties();
        }

        BipAnimationSetup.Configurar(selecionado);
        ConfigurarCameraParaPlayer(selecionado);

        Undo.CollapseUndoOperations(undoGroup);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(selecionado.scene);
        Selection.activeGameObject = selecionado;

        Debug.Log($"Bip configurado em '{selecionado.name}'.");
    }

    [MenuItem("Bip_project/Aula 1/Assentar Bip no Greybox")]
    private static void AssentarBipNoGreybox()
    {
        GameObject selecionado = Selection.activeGameObject;
        if (selecionado == null || EditorUtility.IsPersistent(selecionado))
        {
            EditorUtility.DisplayDialog("Aula 1", "Selecione o Bip na Hierarchy.", "OK");
            return;
        }

        Transform playerRoot = selecionado.transform;
        CharacterController characterController = null;
        while (playerRoot != null)
        {
            characterController = playerRoot.GetComponent<CharacterController>();
            Behaviour movement = playerRoot.GetComponent("PlayerMovement") as Behaviour;
            if (characterController != null && characterController.enabled &&
                movement != null && movement.enabled)
            {
                break;
            }

            playerRoot = playerRoot.parent;
        }

        if (playerRoot == null || characterController == null)
        {
            EditorUtility.DisplayDialog(
                "Aula 1",
                "Não encontrei a raiz ativa do Bip com CharacterController. Selecione o personagem na Hierarchy.",
                "OK");
            return;
        }

        Bounds controllerBounds = characterController.bounds;
        Ray ray = new Ray(
            new Vector3(playerRoot.position.x, controllerBounds.max.y + 0.1f, playerRoot.position.z),
            Vector3.down);
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        bool encontrouPiso = false;
        RaycastHit piso = default;

        foreach (RaycastHit hit in hits)
        {
            Transform hitTransform = hit.collider.transform;
            if (hitTransform == playerRoot || hitTransform.IsChildOf(playerRoot))
            {
                continue;
            }

            if (!encontrouPiso || hit.distance < piso.distance)
            {
                piso = hit;
                encontrouPiso = true;
            }
        }

        if (!encontrouPiso)
        {
            EditorUtility.DisplayDialog(
                "Aula 1",
                "Não encontrei um piso sólido abaixo do Bip. Verifique se o Greybox possui colliders ativos.",
                "OK");
            return;
        }

        float ajusteVertical = piso.point.y - controllerBounds.min.y;
        Undo.RecordObject(playerRoot, "Assentar Bip no Greybox");
        playerRoot.position += Vector3.up * ajusteVertical;
        PrefabUtility.RecordPrefabInstancePropertyModifications(playerRoot);
        EditorUtility.SetDirty(playerRoot);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(playerRoot.gameObject.scene);

        Debug.Log(
            $"Bip assentado em {piso.collider.name}; ajuste vertical: {ajusteVertical:F3} m.",
            playerRoot);
    }

    private static void CriarAnimatorDoBip()
    {
        GameObject selecionado = Selection.activeGameObject;
        if (selecionado == null)
        {
            EditorUtility.DisplayDialog("Aula 1", "Selecione o objeto Bip na cena.", "OK");
            return;
        }

        if (!BipAnimationSetup.PrepararModelo())
        {
            return;
        }

        CriarPastaSeNecessario("Assets", "_Project");
        CriarPastaSeNecessario("Assets/_Project", "Art");
        CriarPastaSeNecessario("Assets/_Project/Art", "Characters");

        RuntimeAnimatorController existingAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BipAnimatorControllerPath);
        if (existingAsset != null && !(existingAsset is UnityEditor.Animations.AnimatorController))
        {
            Debug.LogError($"O asset em {BipAnimatorControllerPath} existe, mas não é um AnimatorController.");
            return;
        }

        UnityEditor.Animations.AnimatorController controller = existingAsset as UnityEditor.Animations.AnimatorController;
        if (controller == null)
        {
            controller = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(BipAnimatorControllerPath);
        }

        if (controller == null)
        {
            Debug.LogError($"Não foi possível criar o Animator Controller em {BipAnimatorControllerPath}.");
            return;
        }

        GarantirParametro(controller, "Speed", UnityEngine.AnimatorControllerParameterType.Float);
        GarantirParametro(controller, "Attack", UnityEngine.AnimatorControllerParameterType.Trigger);

        AnimationClip idle = EncontrarClipDoBip("idle", "parado", "parada", "descanso", "repouso");
        AnimationClip andar = EncontrarClipDoBip("walk", "andar", "caminhada", "caminhar");
        AnimationClip correr = EncontrarClipDoBip("run", "running", "correr", "corrida", "correndo");
        AnimationClip ataque = EncontrarClipDoBip("shoot", "attack", "disparo", "ataque");

        if (idle == null || andar == null || correr == null)
        {
            Debug.LogError(
                $"O FBX do Bip precisa conter clipes de idle, caminhada e corrida. " +
                $"Encontrados: idle={idle != null}, caminhada={andar != null}, corrida={correr != null}. " +
                $"FBX: {BipAnimationModelPath}");
            return;
        }

        UnityEditor.Animations.BlendTree blendTree = AssetDatabase.LoadAllAssetsAtPath(BipAnimatorControllerPath)
            .OfType<UnityEditor.Animations.BlendTree>()
            .FirstOrDefault(tree => tree.name == "Locomocao");
        if (blendTree == null)
        {
            blendTree = new UnityEditor.Animations.BlendTree
            {
                name = "Locomocao",
                blendType = UnityEditor.Animations.BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(blendTree, controller);
        }

        blendTree.blendType = UnityEditor.Animations.BlendTreeType.Simple1D;
        blendTree.blendParameter = "Speed";
        blendTree.useAutomaticThresholds = false;
        blendTree.children = new[]
        {
            new UnityEditor.Animations.ChildMotion { motion = idle, threshold = 0f, timeScale = 1f },
            new UnityEditor.Animations.ChildMotion { motion = andar, threshold = 0.5f, timeScale = 1f },
            new UnityEditor.Animations.ChildMotion { motion = correr, threshold = 1f, timeScale = 1f }
        };

        UnityEditor.Animations.AnimatorControllerLayer baseLayer = controller.layers[0];
        UnityEditor.Animations.AnimatorStateMachine stateMachine = baseLayer.stateMachine;
        foreach (AnimatorStateTransition transition in stateMachine.anyStateTransitions)
        {
            stateMachine.RemoveAnyStateTransition(transition);
        }

        foreach (UnityEditor.Animations.ChildAnimatorState childState in stateMachine.states)
        {
            stateMachine.RemoveState(childState.state);
        }

        AnimatorState locomotionState = stateMachine.AddState("Locomocao");
        locomotionState.motion = blendTree;
        stateMachine.defaultState = locomotionState;

        if (ataque != null)
        {
            AnimatorState attackState = stateMachine.AddState("Bip_Disparar");
            attackState.motion = ataque;

            AnimatorStateTransition attackTransition = locomotionState.AddTransition(attackState);
            attackTransition.hasExitTime = false;
            attackTransition.duration = 0.08f;
            attackTransition.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

            AnimatorStateTransition returnTransition = attackState.AddTransition(locomotionState);
            returnTransition.hasExitTime = true;
            returnTransition.exitTime = 0.95f;
            returnTransition.duration = 0.1f;
        }
        else
        {
            Debug.LogWarning(
                $"Não encontrei clipe de disparo/ataque no FBX do Bip. A locomoção foi configurada, " +
                $"mas o trigger Attack não terá animação. FBX: {BipAnimationModelPath}");
        }

        Avatar bipAvatar = AssetDatabase.LoadAllAssetsAtPath(BipAnimationModelPath)
            .OfType<Avatar>()
            .FirstOrDefault(candidate => candidate.isValid && candidate.isHuman);
        if (bipAvatar == null)
        {
            Debug.LogError("O Avatar humanoide do Bip_Animation não está disponível; o controller não foi atribuído.");
            return;
        }

        Animator animator = EncontrarAnimatorDoBip(selecionado);
        if (animator == null)
        {
            animator = Undo.AddComponent<Animator>(selecionado);
            Debug.LogWarning("O Bip não tinha Animator; adicionei um ao objeto selecionado.", selecionado);
        }

        ConfigurarAnimator(animator, bipAvatar, controller, "Atribuir Animator Controller do Bip");

        AtribuirAnimatorAoComponente(selecionado, "PlayerMovement", animator);
        AtribuirAnimatorAoComponente(selecionado, "PlayerCombat", animator);
        if (EncontrarComponente(selecionado, "PlayerAimCombat") != null)
        {
            AtribuirAnimatorAoComponente(selecionado, "PlayerAimCombat", animator);
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(selecionado.scene);
        Selection.activeGameObject = selecionado;

        Debug.Log(
            $"Animator do Bip criado/atualizado: {BipAnimatorControllerPath}. " +
            $"Clipes: {idle.name}, {andar.name}, {correr.name}" +
            (ataque != null ? $", {ataque.name}" : string.Empty));
    }

    private static void AtivarAnimacoesDoBip()
    {
        GameObject bip = Selection.activeGameObject;
        if (bip == null || EditorUtility.IsPersistent(bip))
        {
            EditorUtility.DisplayDialog("Aula 1", "Selecione o objeto raiz Bip na Hierarchy.", "OK");
            return;
        }

        if (!BipAnimationSetup.PrepararModelo())
        {
            return;
        }

        AnimationClip corrida = EncontrarClipDoBip("run", "running", "correr", "corrida", "correndo");
        if (corrida == null)
        {
            Debug.LogError($"O FBX humanoide não contém um clipe de corrida: {BipAnimationModelPath}");
            return;
        }

        Selection.activeGameObject = bip;
        BipAnimationSetup.Configurar(bip);

        Avatar bipAvatar = AssetDatabase.LoadAllAssetsAtPath(BipAnimationModelPath)
            .OfType<Avatar>()
            .FirstOrDefault(avatar => avatar.isValid && avatar.isHuman);
        Animator animator = EncontrarAnimatorDoBip(bip);
        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BipAnimatorControllerPath);
        if (bipAvatar == null || controller == null)
        {
            Debug.LogError("Não foi possível localizar o Avatar humanoide do Bip ou o controller gerado.");
            return;
        }

        if (animator == null)
        {
            animator = Undo.AddComponent<Animator>(bip);
            Debug.LogWarning("O Bip não tinha Animator; adicionei um à raiz do personagem.", bip);
        }

        ConfigurarAnimator(animator, bipAvatar, controller, "Ativar animações do Bip");

        AtribuirAnimatorAoComponente(bip, "PlayerMovement", animator);
        AtribuirAnimatorAoComponente(bip, "PlayerCombat", animator);
        if (EncontrarComponente(bip, "PlayerAimCombat") != null)
        {
            AtribuirAnimatorAoComponente(bip, "PlayerAimCombat", animator);
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(bip.scene);
        Selection.activeGameObject = bip;
        Debug.Log(
            $"Animações ativadas no Bip. Animator: {ObterCaminhoDoObjeto(animator.transform)}, " +
            $"Avatar válido: {animator.avatar != null && animator.avatar.isValid}, " +
            $"Controller: {animator.runtimeAnimatorController.name}, clipe de corrida: {corrida.name}.");
    }

    private static void TestarAnimacoesDoBip()
    {
        GameObject bip = Selection.activeGameObject;
        if (bip == null || EditorUtility.IsPersistent(bip))
        {
            EditorUtility.DisplayDialog("Aula 1", "Selecione o objeto Bip na Hierarchy.", "OK");
            return;
        }

        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog(
                "Aula 1",
                "Entre em Play, selecione a raiz do Bip na Hierarchy e execute este teste novamente.",
                "OK");
            return;
        }

        Animator animator = EncontrarAnimatorDoBip(bip);
        if (animator == null)
        {
            Debug.LogError($"Diagnóstico do Bip: nenhum Animator encontrado em {ObterCaminhoDoObjeto(bip.transform)}.", bip);
            return;
        }

        string animatorPath = ObterCaminhoDoObjeto(animator.transform);
        bool hasLocomotion = animator.HasState(0, Animator.StringToHash("Locomocao"));
        bool hasSpeed = animator.parameters.Any(parameter =>
            parameter.name == "Speed" && parameter.type == UnityEngine.AnimatorControllerParameterType.Float);
        float speed = hasSpeed ? animator.GetFloat("Speed") : -1f;
        AnimatorStateInfo initialState = animator.GetCurrentAnimatorStateInfo(0);
        AnimatorClipInfo[] initialClips = animator.GetCurrentAnimatorClipInfo(0);
        Transform hips = animator.avatar != null && animator.avatar.isHuman
            ? animator.GetBoneTransform(HumanBodyBones.Hips)
            : null;
        Quaternion initialHipsRotation = hips != null ? hips.localRotation : Quaternion.identity;

        if (hasLocomotion && hasSpeed && animator.enabled && animator.gameObject.activeInHierarchy)
        {
            animator.SetFloat("Speed", 1f);
            animator.Play("Locomocao", 0, 0f);
            animator.Update(0.5f);
        }

        AnimatorStateInfo testedState = animator.GetCurrentAnimatorStateInfo(0);
        AnimatorClipInfo[] testedClips = animator.GetCurrentAnimatorClipInfo(0);
        float hipsRotationDelta = hips != null
            ? Quaternion.Angle(initialHipsRotation, hips.localRotation)
            : -1f;
        Component movement = EncontrarComponente(bip, "PlayerMovement");
        SerializedObject movementSerialized = movement != null ? new SerializedObject(movement) : null;
        SerializedProperty movementAnimatorProperty = movementSerialized != null
            ? movementSerialized.FindProperty("animator")
            : null;
        bool movementUsesAnimator = movementAnimatorProperty != null
            && movementAnimatorProperty.objectReferenceValue == animator;

        string initialClipNames = string.Join(
            ", ",
            initialClips.Select(clip => clip.clip != null ? clip.clip.name : "<null>").ToArray());
        string testedClipNames = string.Join(
            ", ",
            testedClips.Select(clip => clip.clip != null ? clip.clip.name : "<null>").ToArray());

        Debug.Log(
            $"Diagnóstico do Bip | Animator={animatorPath}; active={animator.gameObject.activeInHierarchy}; " +
            $"enabled={animator.enabled}; initialized={animator.isInitialized}; " +
            $"Avatar={(animator.avatar != null ? animator.avatar.name : "<null>")}; " +
            $"Avatar válido={animator.avatar != null && animator.avatar.isValid}; " +
            $"Controller={(animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : "<null>")}; " +
            $"Locomocao={hasLocomotion}; Speed param={hasSpeed}; Speed antes={speed:F2}; " +
            $"Estado antes={initialState.shortNameHash}; clipes antes=[{initialClipNames}]; " +
            $"Estado após teste={testedState.shortNameHash}; clipes após teste=[{testedClipNames}]; " +
            $"Hips encontrado={hips != null}; variação da rotação Hips={hipsRotationDelta:F2} graus; " +
            $"PlayerMovement ativo={(movement != null && movement is MonoBehaviour behaviour && behaviour.enabled)}; " +
            $"PlayerMovement usa este Animator={movementUsesAnimator}.",
            animator);
    }

    private static void CriarPacoteDeAnimacoesDoBip()
    {
        GameObject selecionado = Selection.activeGameObject;
        if (selecionado == null)
        {
            EditorUtility.DisplayDialog("Aula 1", "Selecione o objeto Bip na cena.", "OK");
            return;
        }

        if (EditorUtility.IsPersistent(selecionado))
        {
            EditorUtility.DisplayDialog("Aula 1", "Selecione a instância do Bip na Hierarchy, não o asset na janela Project.", "OK");
            return;
        }

        CriarPastaSeNecessario("Assets", "_Project");
        CriarPastaSeNecessario("Assets/_Project", "Art");
        CriarPastaSeNecessario("Assets/_Project/Art", "Characters");
        CriarPastaSeNecessario("Assets/_Project/Art/Characters", "Animations");

        Undo.SetCurrentGroupName("Criar pacote de animações do Bip");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject playerRoot = PrepararRaizDeAnimacao(selecionado);
        if (playerRoot == null)
        {
            return;
        }

        Animator animator = playerRoot.transform.Find("BipVisual").GetComponent<Animator>();
        if (animator == null)
        {
            animator = Undo.AddComponent<Animator>(playerRoot.transform.Find("BipVisual").gameObject);
        }

        UnityEditor.Animations.AnimatorController controller = CriarControllerComAnimacoesProcedurais();
        if (controller == null)
        {
            return;
        }

        Undo.RecordObject(animator, "Atribuir animações do Bip");
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        EditorUtility.SetDirty(animator);

        Component movement = playerRoot.GetComponent("PlayerMovement");
        if (movement == null)
        {
            movement = AdicionarOuObterComponente(playerRoot, "PlayerMovement");
        }

        if (movement != null)
        {
            Undo.RecordObject(movement, "Ligar Animator ao movimento");
            SerializedObject movementSerialized = new SerializedObject(movement);
            SerializedProperty animatorProperty = movementSerialized.FindProperty("animator");
            if (animatorProperty != null)
            {
                animatorProperty.objectReferenceValue = animator;
                movementSerialized.ApplyModifiedProperties();
            }
        }

        ConfigurarCameraParaPlayer(playerRoot);
        Undo.CollapseUndoOperations(undoGroup);
        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(playerRoot.scene);
        Selection.activeGameObject = playerRoot;

        Debug.Log($"Pacote de animações do Bip criado em {BipAnimationFolder}; personagem configurado para usar o Animator.");
    }

    private static GameObject PrepararRaizDeAnimacao(GameObject selecionado)
    {
        GameObject playerRoot = selecionado;
        Transform visual = selecionado.transform.Find("BipVisual");
        if (visual == null)
        {
            Transform parent = selecionado.transform.parent;
            Vector3 localPosition = selecionado.transform.localPosition;
            Quaternion localRotation = selecionado.transform.localRotation;
            Vector3 localScale = selecionado.transform.localScale;

            playerRoot = new GameObject("Bip_Player");
            Undo.RegisterCreatedObjectUndo(playerRoot, "Criar raiz física do Bip");
            playerRoot.transform.SetParent(parent, false);
            playerRoot.transform.localPosition = localPosition;
            playerRoot.transform.localRotation = localRotation;
            playerRoot.transform.localScale = localScale;

            Undo.RecordObject(selecionado, "Renomear visual do Bip");
            Undo.RecordObject(selecionado.transform, "Separar visual do controlador");
            selecionado.transform.SetParent(playerRoot.transform, false);
            selecionado.transform.localPosition = Vector3.zero;
            selecionado.transform.localRotation = Quaternion.identity;
            selecionado.transform.localScale = Vector3.one;
            selecionado.name = "BipVisual";
            visual = selecionado.transform;

            TransferirComponente<CharacterController>(selecionado, playerRoot);
            TransferirPlayerMovement(selecionado, playerRoot);
        }
        else
        {
            playerRoot = selecionado;
        }

        if (visual == null)
        {
            Debug.LogError("Não foi possível preparar o objeto visual BipVisual.");
            return null;
        }

        Component misplacedCameraFollow = visual.GetComponent("PlayerCameraFollow");
        if (misplacedCameraFollow != null)
        {
            Undo.DestroyObjectImmediate(misplacedCameraFollow);
        }

        InternalEditorUtility.AddTag("Player");
        Undo.RecordObject(playerRoot, "Definir tag Player no Bip");
        playerRoot.tag = "Player";
        int playerLayer = CriarOuObterLayer("Player");
        if (playerLayer >= 0)
        {
            Undo.RecordObject(playerRoot, "Definir layer Player no Bip");
            Undo.RecordObject(visual.gameObject, "Definir layer Player no visual");
            playerRoot.layer = playerLayer;
            visual.gameObject.layer = playerLayer;
        }

        if (playerRoot.GetComponent<CharacterController>() == null)
        {
            CharacterController controller = Undo.AddComponent<CharacterController>(playerRoot);
            AjustarCharacterController(playerRoot, controller);
        }

        return playerRoot;
    }

    private static void TransferirComponente<T>(GameObject origem, GameObject destino) where T : Component
    {
        T original = origem.GetComponent<T>();
        if (original == null)
        {
            return;
        }

        T copia = Undo.AddComponent<T>(destino);
        EditorUtility.CopySerialized(original, copia);
        Undo.DestroyObjectImmediate(original);
    }

    private static void TransferirPlayerMovement(GameObject origem, GameObject destino)
    {
        Component original = EncontrarComponente(origem, "PlayerMovement");
        if (original == null)
        {
            return;
        }

        Component copia = Undo.AddComponent(destino, original.GetType());
        EditorUtility.CopySerialized(original, copia);
        Undo.DestroyObjectImmediate(original);
    }

    private static UnityEditor.Animations.AnimatorController CriarControllerComAnimacoesProcedurais()
    {
        AnimationClip idle = CriarClipProcedural("Bip_Idle", 1.6f, true,
            new[] { 0f, 0.4f, 0.8f, 1.2f, 1.6f },
            new[] { 0f, 0.012f, 0f, -0.006f, 0f },
            new[] { 1f, 1.018f, 1f, 0.994f, 1f },
            new[] { 0f, 0.004f, 0f, -0.004f, 0f },
            new[] { 0f, 0.5f, 0f, -0.5f, 0f });
        AnimationClip walk = CriarClipProcedural("Bip_Andar", 0.8f, true,
            new[] { 0f, 0.2f, 0.4f, 0.6f, 0.8f },
            new[] { 0f, 0.035f, 0f, 0.035f, 0f },
            new[] { 1f, 1.025f, 1f, 1.025f, 1f },
            new[] { 0f, 0.025f, 0f, -0.025f, 0f },
            new[] { 0f, 2f, 0f, -2f, 0f });
        AnimationClip run = CriarClipProcedural("Bip_Correr", 0.48f, true,
            new[] { 0f, 0.12f, 0.24f, 0.36f, 0.48f },
            new[] { 0f, 0.07f, 0f, 0.07f, 0f },
            new[] { 1f, 1.055f, 1f, 1.055f, 1f },
            new[] { 0f, 0.04f, 0f, -0.04f, 0f },
            new[] { 0f, 3.5f, 0f, -3.5f, 0f });
        AnimationClip jump = CriarClipProcedural("Bip_Pular", 0.55f, false,
            new[] { 0f, 0.18f, 0.38f, 0.55f },
            new[] { 0f, 0.025f, 0.04f, 0f },
            new[] { 1f, 1.08f, 1.04f, 1f },
            new[] { 0f, 0f, 0f, 0f },
            new[] { 0f, -2f, 1f, 0f });
        AnimationClip crouch = CriarClipProcedural("Bip_Abaixar", 0.8f, true,
            new[] { 0f, 0.12f, 0.4f, 0.68f, 0.8f },
            new[] { 0f, -0.16f, -0.16f, -0.16f, -0.16f },
            new[] { 1f, 0.78f, 0.78f, 0.78f, 0.78f },
            new[] { 0f, 0f, 0f, 0f, 0f },
            new[] { 0f, -4f, -4f, -4f, -4f });

        if (idle == null || walk == null || run == null || jump == null || crouch == null)
        {
            Debug.LogError("Não foi possível criar todos os clipes procedurais do Bip.");
            return null;
        }

        UnityEditor.Animations.AnimatorController controller =
            AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(BipAnimatorControllerPath);
        if (controller == null)
        {
            controller = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(BipAnimatorControllerPath);
        }

        if (controller == null)
        {
            Debug.LogError($"Não foi possível criar o Animator Controller em {BipAnimatorControllerPath}.");
            return null;
        }

        GarantirParametro(controller, "Speed", UnityEngine.AnimatorControllerParameterType.Float);
        GarantirParametro(controller, "IsGrounded", UnityEngine.AnimatorControllerParameterType.Bool);
        GarantirParametro(controller, "IsCrouching", UnityEngine.AnimatorControllerParameterType.Bool);

        UnityEditor.Animations.BlendTree blendTree = AssetDatabase.LoadAllAssetsAtPath(BipAnimatorControllerPath)
            .OfType<UnityEditor.Animations.BlendTree>()
            .FirstOrDefault(tree => tree.name == "Locomocao");
        if (blendTree == null)
        {
            blendTree = new UnityEditor.Animations.BlendTree { name = "Locomocao" };
            AssetDatabase.AddObjectToAsset(blendTree, controller);
        }

        blendTree.blendType = UnityEditor.Animations.BlendTreeType.Simple1D;
        blendTree.blendParameter = "Speed";
        blendTree.useAutomaticThresholds = false;
        blendTree.children = new[]
        {
            new UnityEditor.Animations.ChildMotion { motion = idle, threshold = 0f },
            new UnityEditor.Animations.ChildMotion { motion = walk, threshold = 0.5f },
            new UnityEditor.Animations.ChildMotion { motion = run, threshold = 1f }
        };

        UnityEditor.Animations.AnimatorControllerLayer layer = controller.layers[0];
        UnityEditor.Animations.AnimatorStateMachine stateMachine = layer.stateMachine;
        UnityEditor.Animations.AnimatorState locomotion = ObterOuCriarEstado(stateMachine, "Locomocao", blendTree);
        UnityEditor.Animations.AnimatorState jumping = ObterOuCriarEstado(stateMachine, "Pulo", jump);
        UnityEditor.Animations.AnimatorState crouching = ObterOuCriarEstado(stateMachine, "Abaixado", crouch);
        stateMachine.defaultState = locomotion;

        RemoverTransicoes(locomotion);
        RemoverTransicoes(jumping);
        RemoverTransicoes(crouching);
        CriarTransicao(locomotion, jumping, AnimatorConditionMode.IfNot, "IsGrounded");
        CriarTransicao(locomotion, crouching, AnimatorConditionMode.If, "IsCrouching");
        CriarTransicao(jumping, crouching, AnimatorConditionMode.If, "IsGrounded", AnimatorConditionMode.If, "IsCrouching");
        CriarTransicao(jumping, locomotion, AnimatorConditionMode.If, "IsGrounded");
        CriarTransicao(crouching, jumping, AnimatorConditionMode.IfNot, "IsGrounded");
        CriarTransicao(crouching, locomotion, AnimatorConditionMode.IfNot, "IsCrouching");

        EditorUtility.SetDirty(blendTree);
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static AnimationClip CriarClipProcedural(
        string nome,
        float duracao,
        bool loop,
        float[] tempos,
        float[] deslocamentosY,
        float[] escalasY,
        float[] deslocamentosX,
        float[] inclinacoesZ)
    {
        string caminho = $"{BipAnimationFolder}/{nome}.anim";
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(caminho);
        if (clip == null)
        {
            clip = new AnimationClip { name = nome, frameRate = 30f };
            AssetDatabase.CreateAsset(clip, caminho);
        }
        else
        {
            Undo.RecordObject(clip, $"Atualizar clipe {nome}");
            clip.ClearCurves();
            clip.frameRate = 30f;
        }

        Keyframe[] posicaoKeys = new Keyframe[tempos.Length];
        Keyframe[] posicaoXKeys = new Keyframe[tempos.Length];
        Keyframe[] escalaKeys = new Keyframe[tempos.Length];
        Keyframe[] inclinacaoKeys = new Keyframe[tempos.Length];
        for (int i = 0; i < tempos.Length; i++)
        {
            posicaoKeys[i] = new Keyframe(tempos[i], deslocamentosY[i]);
            posicaoXKeys[i] = new Keyframe(tempos[i], deslocamentosX[i]);
            escalaKeys[i] = new Keyframe(tempos[i], escalasY[i]);
            inclinacaoKeys[i] = new Keyframe(tempos[i], inclinacoesZ[i]);
        }

        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(string.Empty, typeof(Transform), "m_LocalPosition.x"),
            new AnimationCurve(posicaoXKeys));
        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(string.Empty, typeof(Transform), "m_LocalPosition.y"),
            new AnimationCurve(posicaoKeys));
        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(string.Empty, typeof(Transform), "m_LocalScale.y"),
            new AnimationCurve(escalaKeys));
        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(string.Empty, typeof(Transform), "localEulerAnglesRaw.z"),
            new AnimationCurve(inclinacaoKeys));

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        settings.stopTime = duracao;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static void GarantirParametro(
        UnityEditor.Animations.AnimatorController controller,
        string nome,
        UnityEngine.AnimatorControllerParameterType tipo)
    {
        UnityEngine.AnimatorControllerParameter parametro = controller.parameters.FirstOrDefault(item => item.name == nome);
        if (parametro != null && parametro.type != tipo)
        {
            controller.RemoveParameter(parametro);
            parametro = null;
        }

        if (parametro == null)
        {
            controller.AddParameter(nome, tipo);
        }
    }

    private static UnityEditor.Animations.AnimatorState ObterOuCriarEstado(
        UnityEditor.Animations.AnimatorStateMachine stateMachine,
        string nome,
        Motion motion)
    {
        UnityEditor.Animations.AnimatorState state = stateMachine.states
            .Select(item => item.state)
            .FirstOrDefault(item => item.name == nome);
        if (state == null)
        {
            state = stateMachine.AddState(nome);
        }

        state.motion = motion;
        return state;
    }

    private static void RemoverTransicoes(UnityEditor.Animations.AnimatorState state)
    {
        foreach (UnityEditor.Animations.AnimatorStateTransition transition in state.transitions)
        {
            state.RemoveTransition(transition);
        }
    }

    private static void CriarTransicao(
        UnityEditor.Animations.AnimatorState origem,
        UnityEditor.Animations.AnimatorState destino,
        AnimatorConditionMode condicao,
        string parametro,
        AnimatorConditionMode? segundaCondicao = null,
        string segundoParametro = null)
    {
        UnityEditor.Animations.AnimatorStateTransition transition = origem.AddTransition(destino);
        transition.hasExitTime = false;
        transition.duration = 0.1f;
        transition.AddCondition(condicao, 0f, parametro);
        if (segundaCondicao.HasValue && !string.IsNullOrEmpty(segundoParametro))
        {
            transition.AddCondition(segundaCondicao.Value, 0f, segundoParametro);
        }
    }

    private static Animator EncontrarAnimatorDoBip(GameObject bip)
    {
        Animator[] animators = bip.GetComponentsInChildren<Animator>(true);
        if (animators.Length == 0)
        {
            return null;
        }

        Avatar expectedAvatar = AssetDatabase.LoadAllAssetsAtPath(BipAnimationModelPath)
            .OfType<Avatar>()
            .FirstOrDefault(candidate => candidate.isValid && candidate.isHuman);
        return animators
            .OrderByDescending(candidate => candidate.avatar == expectedAvatar)
            .ThenByDescending(candidate =>
                candidate.gameObject.name.IndexOf("Bip_Animation", System.StringComparison.OrdinalIgnoreCase) >= 0)
            .First();
    }

    private static void ConfigurarAnimator(
        Animator animator,
        Avatar avatar,
        RuntimeAnimatorController controller,
        string undoName)
    {
        Undo.RecordObject(animator, undoName);
        animator.enabled = false;
        animator.runtimeAnimatorController = null;
        animator.avatar = avatar;
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.updateMode = AnimatorUpdateMode.Normal;
        animator.speed = 1f;
        animator.enabled = true;
        animator.Rebind();
        EditorUtility.SetDirty(animator);
    }

    private static string ObterCaminhoDoObjeto(Transform transform)
    {
        string caminho = transform.name;
        while (transform.parent != null)
        {
            transform = transform.parent;
            caminho = transform.name + "/" + caminho;
        }

        return caminho;
    }

    private static void AtribuirAnimatorAoComponente(GameObject bip, string nomeTipo, Animator animator)
    {
        Component componente = EncontrarComponente(bip, nomeTipo);
        if (componente == null)
        {
            Debug.LogWarning($"Não encontrei {nomeTipo} no Bip; o Animator não foi ligado a esse componente.", bip);
            return;
        }

        SerializedObject serialized = new SerializedObject(componente);
        SerializedProperty animatorProperty = serialized.FindProperty("animator");
        if (animatorProperty == null)
        {
            Debug.LogError($"{nomeTipo} não possui um campo serializado chamado 'animator'.", componente);
            return;
        }

        Undo.RecordObject(componente, $"Ligar Animator ao {nomeTipo}");
        animatorProperty.objectReferenceValue = animator;
        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(componente);
    }

    private static AnimationClip EncontrarClipDoBip(params string[] termos)
    {
        string[] normalizedTerms = termos
            .Select(NormalizarNomeDeClipe)
            .Where(term => !string.IsNullOrEmpty(term))
            .ToArray();
        return AssetDatabase.LoadAllAssetsAtPath(BipAnimationModelPath)
            .OfType<AnimationClip>()
            .Where(clip => !clip.name.StartsWith("__preview__", System.StringComparison.OrdinalIgnoreCase))
            .Select(clip => new
            {
                Clip = clip,
                Name = NormalizarNomeDeClipe(clip.name)
            })
            .Where(item => normalizedTerms.Any(term => item.Name.Contains(term)))
            .OrderBy(item => item.Name.Length)
            .Select(item => item.Clip)
            .FirstOrDefault();
    }

    private static string NormalizarNomeDeClipe(string nome)
    {
        return (nome ?? string.Empty).ToLowerInvariant()
            .Replace("_", string.Empty)
            .Replace("-", string.Empty)
            .Replace(" ", string.Empty);
    }

    private static Component EncontrarComponente(GameObject raiz, string nomeTipo)
    {
        foreach (System.Type type in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
        {
            if (type.Name == nomeTipo)
            {
                return raiz.GetComponentInChildren(type, true);
            }
        }

        return null;
    }

    private static void ConfigurarCameraParaPlayer(GameObject player)
    {
        Component cameraFollowNoPlayer = player.GetComponent("PlayerCameraFollow");
        if (cameraFollowNoPlayer != null)
        {
            Undo.DestroyObjectImmediate(cameraFollowNoPlayer);
        }

        Camera cameraPrincipal = Camera.main;
        if (cameraPrincipal == null)
        {
            Debug.LogWarning("Não encontrei uma câmera com a tag MainCamera; o Bip usará Camera.main quando disponível.");
            return;
        }

        Component cameraFollow = AdicionarOuObterComponente(cameraPrincipal.gameObject, "PlayerCameraFollow");
        if (cameraFollow == null)
        {
            return;
        }

        Undo.RecordObject(cameraFollow, "Atribuir Bip à câmera");
        SerializedObject cameraSerialized = new SerializedObject(cameraFollow);
        SerializedProperty targetProperty = cameraSerialized.FindProperty("target");
        if (targetProperty == null)
        {
            Debug.LogError("PlayerCameraFollow não contém o campo target.");
            return;
        }

        targetProperty.objectReferenceValue = player.transform;
        cameraSerialized.FindProperty("followDistance").floatValue = 6f;
        cameraSerialized.FindProperty("followHeight").floatValue = 2.8f;
        cameraSerialized.FindProperty("lookHeight").floatValue = 1.4f;
        cameraSerialized.FindProperty("positionSmoothTime").floatValue = 0.12f;
        cameraSerialized.FindProperty("directionSmoothTime").floatValue = 0.1f;
        cameraSerialized.FindProperty("rotationSpeed").floatValue = 12f;
        cameraSerialized.FindProperty("mouseSensitivity").floatValue = 0.12f;
        cameraSerialized.FindProperty("minPitch").floatValue = -15f;
        cameraSerialized.FindProperty("maxPitch").floatValue = 65f;
        cameraSerialized.ApplyModifiedProperties();

        Component movement = player.GetComponent("PlayerMovement");
        if (movement != null)
        {
            Undo.RecordObject(movement, "Usar Main Camera no movimento do Bip");
            SerializedObject movementSerialized = new SerializedObject(movement);
            SerializedProperty cameraProperty = movementSerialized.FindProperty("cam");
            if (cameraProperty != null)
            {
                cameraProperty.objectReferenceValue = cameraPrincipal;
                movementSerialized.ApplyModifiedProperties();
            }
        }
    }

    private static Component AdicionarOuObterComponente(GameObject objeto, string nomeTipo)
    {
        System.Type componentType = null;
        foreach (System.Type type in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
        {
            if (type.Name == nomeTipo)
            {
                componentType = type;
                break;
            }
        }

        if (componentType == null)
        {
            Debug.LogError($"Não foi possível encontrar o componente {nomeTipo}. Aguarde a recompilação dos scripts.");
            return null;
        }

        Component component = objeto.GetComponent(componentType);
        if (component == null)
        {
            component = Undo.AddComponent(objeto, componentType);
        }

        return component;
    }

    [MenuItem("Bip_project/Aula 1/Reparar Greybox como Player")]
    private static void RepararGreyboxComoPlayer()
    {
        GameObject greybox = GameObject.Find(RootName);
        if (greybox == null)
        {
            EditorUtility.DisplayDialog("Aula 1", "Não encontrei Aula1_Greybox na cena aberta.", "OK");
            return;
        }

        RepararGreyboxNaCena(greybox.scene);
    }

    [MenuItem("Bip_project/Aula 1/Corrigir Colisão das Plataformas Circulares")]
    private static void CorrigirColisaoDasPlataformasCirculares()
    {
        int corrigidas = 0;
        corrigidas += CorrigirColisaoPlataformaCircular("Praca_Circular");
        corrigidas += CorrigirColisaoPlataformaCircular("Arena_Forja");

        if (corrigidas == 0)
        {
            EditorUtility.DisplayDialog(
                "Aula 1",
                "Não encontrei Praca_Circular nem Arena_Forja na cena aberta. Monte o greybox primeiro.",
                "OK");
            return;
        }

        UnityEngine.SceneManagement.Scene cena = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(cena);
        Debug.Log($"Colisão corrigida em {corrigidas} plataforma(s) circular(es).");
    }

    private static int CorrigirColisaoPlataformaCircular(string nome)
    {
        GameObject plataforma = GameObject.Find(nome);
        if (plataforma == null)
        {
            return 0;
        }

        MeshFilter meshFilter = plataforma.GetComponent<MeshFilter>();
        if (meshFilter == null || meshFilter.sharedMesh == null)
        {
            Debug.LogError($"A plataforma {nome} não possui uma malha para configurar a colisão.");
            return 0;
        }

        Undo.RecordObject(plataforma.transform, $"Nivelar {nome}");
        Vector3 position = plataforma.transform.localPosition;
        position.y = -0.1f;
        plataforma.transform.localPosition = position;

        Vector3 scale = plataforma.transform.localScale;
        scale.y = 0.1f;
        plataforma.transform.localScale = scale;

        foreach (Collider oldCollider in plataforma.GetComponents<Collider>())
        {
            Undo.DestroyObjectImmediate(oldCollider);
        }

        MeshCollider meshCollider = Undo.AddComponent<MeshCollider>(plataforma);
        Undo.RecordObject(meshCollider, $"Ajustar colisão de {nome}");
        meshCollider.sharedMesh = null;
        meshCollider.sharedMesh = meshFilter.sharedMesh;
        meshCollider.convex = false;
        meshCollider.isTrigger = false;
        meshCollider.enabled = true;
        EditorUtility.SetDirty(plataforma);
        EditorUtility.SetDirty(meshFilter);

        return 1;
    }

    private static void RepararGreyboxNaCena(UnityEngine.SceneManagement.Scene cena)
    {
        GameObject greybox = GameObject.Find(RootName);
        if (greybox == null)
        {
            Debug.LogWarning("Não encontrei Aula1_Greybox na cena aberta; não foi possível reparar o piso de segurança.");
            return;
        }

        Undo.SetCurrentGroupName("Reparar configuração do greybox");
        int undoGroup = Undo.GetCurrentGroup();

        Undo.RecordObject(greybox, "Restaurar tag e layer do greybox");
        greybox.tag = "Untagged";

        int playerMovementLayer = LayerMask.NameToLayer("Player");
        foreach (Transform child in greybox.GetComponentsInChildren<Transform>(true))
        {
            Undo.RecordObject(child.gameObject, "Restaurar layer do greybox");
            if (playerMovementLayer >= 0 && child.gameObject.layer == playerMovementLayer)
            {
                child.gameObject.layer = 0;
            }
        }

        CharacterController controller = greybox.GetComponent<CharacterController>();
        if (controller != null)
        {
            Undo.DestroyObjectImmediate(controller);
        }

        foreach (System.Type type in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
        {
            if (type.Name != "PlayerMovement")
            {
                continue;
            }

            Component movement = greybox.GetComponent(type);
            if (movement != null)
            {
                Undo.DestroyObjectImmediate(movement);
            }

            break;
        }

        CharacterController[] controllers = greybox.GetComponents<CharacterController>();
        foreach (CharacterController controllerToRemove in controllers)
        {
            Undo.DestroyObjectImmediate(controllerToRemove);
        }

        GarantirPisoSeguranca(greybox);

        Undo.CollapseUndoOperations(undoGroup);
        EditorUtility.SetDirty(greybox);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(cena);

        Debug.Log("Greybox reparado: tag e layer restauradas, componentes de jogador removidos e piso de segurança garantido.");
    }

    private static void GarantirPisoSeguranca(GameObject greybox)
    {
        GameObject piso = greybox.transform.Find("Piso_Seguranca")?.gameObject;
        if (piso == null)
        {
            piso = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(piso, "Criar piso de segurança");
            piso.name = "Piso_Seguranca";
            piso.transform.SetParent(greybox.transform, true);
        }
        else
        {
            Undo.RecordObject(piso.transform, "Ajustar piso de segurança");
        }

        piso.transform.position = new Vector3(0f, -1f, 45f);
        piso.transform.rotation = Quaternion.identity;
        piso.transform.localScale = new Vector3(60f, 1f, 140f);
        piso.layer = 0;

        Renderer renderer = piso.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.enabled = false;
        }

        Collider collider = piso.GetComponent<Collider>();
        if (collider != null)
        {
            collider.enabled = true;
            collider.isTrigger = false;
        }
    }

    private static Component AdicionarOuObterPlayerMovement(GameObject selecionado)
    {
        System.Type movementType = null;

        foreach (System.Type type in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
        {
            if (type.Name == "PlayerMovement")
            {
                movementType = type;
                break;
            }
        }

        if (movementType == null)
        {
            Debug.LogError("Não foi possível encontrar o tipo PlayerMovement. Aguarde a recompilação dos scripts.");
            return null;
        }

        Component movement = selecionado.GetComponent(movementType);
        if (movement == null)
        {
            movement = selecionado.AddComponent(movementType);
            Undo.RegisterCreatedObjectUndo(movement, "Adicionar PlayerMovement");
        }

        return movement;
    }

    private static int CriarOuObterLayer(string nome)
    {
        for (int i = 0; i <= 31; i++)
        {
            string existente = UnityEditorInternal.InternalEditorUtility.GetLayerName(i);
            if (existente == nome)
            {
                return i;
            }
        }

        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");

        for (int i = 8; i <= 31; i++)
        {
            SerializedProperty layer = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(layer.stringValue))
            {
                layer.stringValue = nome;
                tagManager.ApplyModifiedProperties();
                return i;
            }
        }

        Debug.LogWarning("Não há slot livre para criar a layer Player.");
        return -1;
    }

    private static void AjustarCharacterController(GameObject selecionado, CharacterController controller)
    {
        Bounds bounds = new Bounds(selecionado.transform.position, Vector3.zero);
        Renderer[] renderers = selecionado.GetComponentsInChildren<Renderer>(true);
        bool encontrouRenderer = false;

        foreach (Renderer renderer in renderers)
        {
            if (!encontrouRenderer)
            {
                bounds = renderer.bounds;
                encontrouRenderer = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        Vector3 escala = selecionado.transform.lossyScale;
        float escalaX = Mathf.Max(Mathf.Abs(escala.x), 0.0001f);
        float escalaY = Mathf.Max(Mathf.Abs(escala.y), 0.0001f);
        float escalaZ = Mathf.Max(Mathf.Abs(escala.z), 0.0001f);
        float altura = encontrouRenderer ? bounds.size.y / escalaY : 2f;
        float largura = encontrouRenderer
            ? Mathf.Min(bounds.size.x / escalaX, bounds.size.z / escalaZ)
            : 0.6f;

        Undo.RecordObject(controller, "Ajustar CharacterController ao personagem");
        controller.height = Mathf.Max(0.1f, altura);
        controller.radius = Mathf.Max(0.1f, Mathf.Min(largura * 0.25f, controller.height * 0.45f));
        Vector3 centroMundo = encontrouRenderer
            ? new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.5f, bounds.center.z)
            : selecionado.transform.position + Vector3.up * (controller.height * 0.5f);
        controller.center = selecionado.transform.InverseTransformPoint(centroMundo);
        controller.stepOffset = Mathf.Min(0.3f, controller.height * 0.2f);
        controller.skinWidth = 0.02f;
        controller.slopeLimit = 45f;
    }

    private static bool TemTamanhoDePersonagem(GameObject selecionado)
    {
        Renderer[] renderers = selecionado.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return true;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds.size.x <= 10f && bounds.size.y <= 10f && bounds.size.z <= 10f;
    }

    [MenuItem("Bip_project/Aula 1/Inserir Bip")]
    private static void InserirBip()
    {
        var cena = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!cena.IsValid())
        {
            EditorUtility.DisplayDialog("Aula 1", "Abra uma cena antes de inserir o Bip.", "OK");
            return;
        }

        if (!BipAnimationSetup.PrepararModelo())
        {
            return;
        }

        const string modelPath = BipAnimationModelPath;
        const string prefabFolder = "Assets/_Project/Prefabs";
        const string prefabPath = prefabFolder + "/Bip.prefab";

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (model == null)
        {
            EditorUtility.DisplayDialog("Aula 1", "O modelo Bip_Animation ainda não foi importado. Aguarde o Unity importar os arquivos em Assets/_Project/Art/Characters/Bip_Animation.", "OK");
            return;
        }

        CriarPastaSeNecessario("Assets", "_Project");
        CriarPastaSeNecessario("Assets/_Project", "Prefabs");

        Undo.SetCurrentGroupName("Inserir personagem Bip");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject bip = (GameObject)PrefabUtility.InstantiatePrefab(model);
        bip.name = "Bip";
        bip.transform.position = Vector3.zero;
        bip.transform.rotation = Quaternion.identity;
        Undo.RegisterCreatedObjectUndo(bip, "Criar Bip na cena");

        Selection.activeGameObject = bip;
        BipAnimationSetup.Configurar(bip);

        int playerLayer = CriarOuObterLayer("Player");
        InternalEditorUtility.AddTag("Player");
        bip.tag = "Player";

        if (playerLayer >= 0)
        {
            foreach (Transform child in bip.transform.GetComponentsInChildren<Transform>(true))
            {
                Undo.RecordObject(child.gameObject, "Aplicar layer Player");
                child.gameObject.layer = playerLayer;
            }
        }

        CharacterController controller = bip.GetComponent<CharacterController>();
        if (controller == null)
        {
            controller = Undo.AddComponent<CharacterController>(bip);
        }
        AjustarCharacterController(bip, controller);

        Component movement = AdicionarOuObterPlayerMovement(bip);
        if (movement != null)
        {
            SerializedObject movementSerialized = new SerializedObject(movement);
            SerializedProperty camProperty = movementSerialized.FindProperty("cam");
            if (camProperty != null && camProperty.objectReferenceValue == null)
            {
                camProperty.objectReferenceValue = Camera.main;
            }

            SerializedProperty animatorProperty = movementSerialized.FindProperty("animator");
            if (animatorProperty != null && animatorProperty.objectReferenceValue == null)
            {
                animatorProperty.objectReferenceValue = bip.GetComponentInChildren<Animator>();
            }

            movementSerialized.ApplyModifiedProperties();
        }

        ConfigurarCameraParaPlayer(bip);

        GameObject prefabAsset = PrefabUtility.SaveAsPrefabAssetAndConnect(bip, prefabPath, InteractionMode.UserAction);
        if (prefabAsset == null)
        {
            Debug.LogError("Não foi possível criar o prefab Bip.");
            return;
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorUtility.SetDirty(bip);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(cena);
        Selection.activeGameObject = bip;

        Debug.Log("Prefab Bip criado em Assets/_Project/Prefabs/Bip.prefab e inserido na cena.");
    }

    [MenuItem("Bip_project/Aula 1/Substituir Visual do Bip pelo Explorer Robot")]
    private static void SubstituirVisualDoBip()
    {
        GameObject bip = Selection.activeGameObject;
        if (bip == null || EditorUtility.IsPersistent(bip) || !TemTamanhoDePersonagem(bip))
        {
            EditorUtility.DisplayDialog("Aula 1", "Selecione o objeto raiz do Bip na Hierarchy.", "OK");
            return;
        }

        if (!BipAnimationSetup.PrepararModelo())
        {
            return;
        }

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(BipAnimationModelPath);
        if (model == null)
        {
            EditorUtility.DisplayDialog("Aula 1", "O modelo Bip_Animation ainda não foi importado pelo Unity.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Substituir visual do Bip");
        int undoGroup = Undo.GetCurrentGroup();
        foreach (Transform child in bip.transform.Cast<Transform>().Where(child => child.name == "Bip_Animation").ToArray())
        {
            Undo.DestroyObjectImmediate(child.gameObject);
        }

        GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(model, bip.scene);
        if (visual == null)
        {
            Debug.LogError("Não foi possível instanciar o modelo Bip_Animation.");
            return;
        }

        Undo.RegisterCreatedObjectUndo(visual, "Adicionar Bip_Animation");
        visual.name = "Bip_Animation";
        visual.transform.SetParent(bip.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;

        Renderer[] newRenderers = visual.GetComponentsInChildren<Renderer>(true);
        if (newRenderers.Length == 0)
        {
            Undo.DestroyObjectImmediate(visual);
            Debug.LogError($"O FBX do Bip não contém renderers: {BipAnimationModelPath}. O visual antigo foi mantido.");
            return;
        }

        if (!ConfigurarMaterialDoBip(newRenderers))
        {
            Undo.DestroyObjectImmediate(visual);
            Debug.LogError("Não foi possível aplicar um material renderizável ao Bip_Animation. O visual antigo foi mantido.");
            return;
        }

        BipAnimationSetup.Configurar(bip);
        Animator newAnimator = visual.GetComponentInChildren<Animator>(true);
        if (newAnimator == null || newAnimator.avatar == null || !newAnimator.avatar.isValid)
        {
            Undo.DestroyObjectImmediate(visual);
            Debug.LogError("O Animator ou Avatar humanoide do novo modelo é inválido. O Bip antigo foi mantido.");
            return;
        }

        foreach (Renderer renderer in bip.GetComponentsInChildren<Renderer>(true))
        {
            bool belongsToNewVisual = renderer.transform == visual.transform
                || renderer.transform.IsChildOf(visual.transform);
            if (!belongsToNewVisual)
            {
                Undo.RecordObject(renderer, "Ocultar modelo Bip antigo");
                renderer.enabled = false;
            }
        }

        foreach (Collider collider in bip.GetComponentsInChildren<Collider>(true))
        {
            bool belongsToNewVisual = collider.transform == visual.transform
                || collider.transform.IsChildOf(visual.transform);
            if (collider.transform != bip.transform && !belongsToNewVisual)
            {
                Undo.RecordObject(collider, "Desativar colisão do modelo Bip antigo");
                collider.enabled = false;
            }
        }

        foreach (Animator oldAnimator in bip.GetComponentsInChildren<Animator>(true))
        {
            bool belongsToNewVisual = oldAnimator.transform == visual.transform
                || oldAnimator.transform.IsChildOf(visual.transform);
            if (!belongsToNewVisual)
            {
                Undo.RecordObject(oldAnimator, "Desativar Animator antigo do Bip");
                oldAnimator.enabled = false;
            }
        }

        Component movement = EncontrarComponente(bip, "PlayerMovement");
        if (movement != null)
        {
            Undo.RecordObject(movement, "Ligar Animator do Bip_Animation");
            SerializedObject movementSerialized = new SerializedObject(movement);
            SerializedProperty animatorProperty = movementSerialized.FindProperty("animator");
            if (animatorProperty != null)
            {
                animatorProperty.objectReferenceValue = visual.GetComponentInChildren<Animator>(true);
                movementSerialized.ApplyModifiedProperties();
            }
        }

        int playerLayer = CriarOuObterLayer("Player");
        if (playerLayer >= 0)
        {
            foreach (Transform child in visual.GetComponentsInChildren<Transform>(true))
            {
                Undo.RecordObject(child.gameObject, "Aplicar layer Player ao novo modelo");
                child.gameObject.layer = playerLayer;
            }
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorUtility.SetDirty(bip);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(bip.scene);
        Selection.activeGameObject = bip;
        Debug.Log($"Visual do Bip substituído por Bip_Animation: {newRenderers.Length} renderer(s), Avatar humanoide válido e Animator configurado. Salve a cena para manter a alteração.");
    }

    [MenuItem("Bip_project/Aula 1/Inserir Personagens")]
    private static void InserirPersonagens()
    {
        var cena = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!cena.IsValid())
        {
            EditorUtility.DisplayDialog("Aula 1", "Abra uma cena antes de inserir os personagens.", "OK");
            return;
        }

        if (!BipAnimationSetup.PrepararModelo())
        {
            return;
        }

        CriarPastaSeNecessario("Assets", "_Project");
        CriarPastaSeNecessario("Assets/_Project", "Prefabs");

        Undo.SetCurrentGroupName("Inserir personagens da aula 1");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject bip = CriarPrefabDeModelo(BipAnimationModelPath, "Bip", new Vector3(0f, 0f, 0f), "Player");
        GameObject arcano = CriarPrefabDeModelo("Assets/_Project/Prefabs/Arcano_Lumen.glb", "Arcano Lumen", new Vector3(4f, 0f, 2f), null);
        GameObject imperador = CriarPrefabDeModelo("Assets/_Project/Prefabs/Imperador_Rubro.glb", "Imperador Rubro", new Vector3(0f, 0f, 90f), null);

        if (bip != null)
        {
            ConfigurarBipInstanciado(bip);
        }

        bool salvo = SalvarPrefab(bip, "Bip");
        salvo |= SalvarPrefab(arcano, "Arcano_Lumen");
        salvo |= SalvarPrefab(imperador, "Imperador_Rubro");

        Undo.CollapseUndoOperations(undoGroup);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(cena);

        if (bip != null)
        {
            Selection.activeGameObject = bip;
        }
        else if (arcano != null)
        {
            Selection.activeGameObject = arcano;
        }
        else if (imperador != null)
        {
            Selection.activeGameObject = imperador;
        }

        if (salvo)
        {
            AssetDatabase.SaveAssets();
            Debug.Log("Personagens encontrados foram inseridos e salvos como prefabs.");
        }
    }

    private static GameObject CriarPrefabDeModelo(string modelPath, string nome, Vector3 posicao, string tagName)
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (model == null)
        {
            Debug.LogWarning($"Modelo não encontrado: {modelPath}");
            return null;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
        instance.name = nome;
        instance.transform.position = posicao;
        instance.transform.rotation = Quaternion.identity;
        Undo.RegisterCreatedObjectUndo(instance, $"Criar {nome} na cena");

        if (!string.IsNullOrEmpty(tagName))
        {
            InternalEditorUtility.AddTag(tagName);
            instance.tag = tagName;
        }

        EditorUtility.SetDirty(instance);
        return instance;
    }

    private static bool SalvarPrefab(GameObject instance, string nomeArquivo)
    {
        if (instance == null)
        {
            return false;
        }

        string prefabPath = $"Assets/_Project/Prefabs/{nomeArquivo}.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(instance, prefabPath, InteractionMode.UserAction);
        if (prefab == null)
        {
            Debug.LogError($"Não foi possível criar o prefab de {instance.name}.");
            return false;
        }

        return true;
    }

    private static void ConfigurarBipInstanciado(GameObject bip)
    {
        Selection.activeGameObject = bip;
        BipAnimationSetup.Configurar(bip);

        int playerLayer = CriarOuObterLayer("Player");
        if (playerLayer >= 0)
        {
            foreach (Transform transform in bip.transform.GetComponentsInChildren<Transform>(true))
            {
                Undo.RecordObject(transform.gameObject, "Aplicar layer Player");
                transform.gameObject.layer = playerLayer;
            }
        }

        CharacterController controller = bip.GetComponent<CharacterController>();
        if (controller == null)
        {
            controller = Undo.AddComponent<CharacterController>(bip);
        }
        AjustarCharacterController(bip, controller);

        Component movement = AdicionarOuObterPlayerMovement(bip);
        if (movement != null)
        {
            SerializedObject movementSerialized = new SerializedObject(movement);
            SerializedProperty camProperty = movementSerialized.FindProperty("cam");
            if (camProperty != null && camProperty.objectReferenceValue == null)
            {
                camProperty.objectReferenceValue = Camera.main;
            }

            SerializedProperty animatorProperty = movementSerialized.FindProperty("animator");
            if (animatorProperty != null && animatorProperty.objectReferenceValue == null)
            {
                animatorProperty.objectReferenceValue = bip.GetComponentInChildren<Animator>();
            }

            movementSerialized.ApplyModifiedProperties();
        }

        ConfigurarCameraParaPlayer(bip);
    }

    private static void ConfigurarAnimatorDoBip(GameObject bip)
    {
        Animator animator = bip.GetComponentInChildren<Animator>(true);
        if (animator == null)
        {
            animator = Undo.AddComponent<Animator>(bip);
        }

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(BipAnimationModelPath)
            .OfType<Avatar>()
            .FirstOrDefault(candidate => candidate.isValid && candidate.isHuman);
        if (avatar != null)
        {
            Undo.RecordObject(animator, "Atribuir Avatar humanoide do Bip");
            animator.avatar = avatar;
        }

        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BipAnimatorControllerPath);
        if (controller != null)
        {
            Undo.RecordObject(animator, "Atribuir Animator Controller do Bip");
            animator.runtimeAnimatorController = controller;
        }
    }

    private static bool ConfigurarMaterialDoBip(Renderer[] renderers)
    {
        Texture2D baseColor = AssetDatabase.LoadAssetAtPath<Texture2D>(BipBaseColorTexturePath);
        Texture2D normal = string.IsNullOrEmpty(BipNormalTexturePath)
            ? null
            : AssetDatabase.LoadAssetAtPath<Texture2D>(BipNormalTexturePath);
        if (baseColor == null)
        {
            Debug.LogError($"A textura base do novo visual do Bip não foi importada: {BipBaseColorTexturePath}.");
            return false;
        }

        TextureImporter normalImporter = normal != null
            ? AssetImporter.GetAtPath(BipNormalTexturePath) as TextureImporter
            : null;
        if (normalImporter != null && normalImporter.textureType != TextureImporterType.NormalMap)
        {
            normalImporter.textureType = TextureImporterType.NormalMap;
            normalImporter.SaveAndReimport();
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(BipNormalTexturePath);
            if (normal == null)
            {
                Debug.LogError("A textura normal do Bip_Animation não pôde ser reimportada.");
                return false;
            }
        }

        CriarPastaSeNecessario("Assets", "_Project");
        CriarPastaSeNecessario("Assets/_Project", "Art");
        CriarPastaSeNecessario("Assets/_Project/Art", "Characters");

        Material material = AssetDatabase.LoadAssetAtPath<Material>(BipMaterialPath);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            if (shader == null)
            {
                Debug.LogError("Não foi encontrado um shader compatível para criar o material do Bip_Animation.");
                return false;
            }

            material = new Material(shader)
            {
                name = "Bip_Animation_URP"
            };
            AssetDatabase.CreateAsset(material, BipMaterialPath);
        }

        if (material.HasProperty("_BaseMap"))
        {
            material.SetTexture("_BaseMap", baseColor);
        }
        else if (material.HasProperty("_MainTex"))
        {
            material.SetTexture("_MainTex", baseColor);
        }

        if (material.HasProperty("_BumpMap"))
        {
            material.SetTexture("_BumpMap", normal);
            if (normal != null)
            {
                material.EnableKeyword("_NORMALMAP");
            }
            else
            {
                material.DisableKeyword("_NORMALMAP");
            }
        }
        EditorUtility.SetDirty(material);

        foreach (Renderer renderer in renderers)
        {
            Material[] materials = renderer.sharedMaterials;
            if (materials.Length == 0)
            {
                materials = new Material[1];
            }

            Undo.RecordObject(renderer, "Atribuir material do Bip_Animation");
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = material;
            }

            renderer.sharedMaterials = materials;
        }

        return true;
    }

    private static bool PrepararModeloAnimadoDoBip()
    {
        ModelImporter importer = AssetImporter.GetAtPath(BipAnimationModelPath) as ModelImporter;
        if (importer == null)
        {
            AssetDatabase.Refresh();
            importer = AssetImporter.GetAtPath(BipAnimationModelPath) as ModelImporter;
        }

        if (importer == null)
        {
            EditorUtility.DisplayDialog(
                "Aula 1",
                "O FBX animado do Bip não foi encontrado ou ainda não foi importado pelo Unity.",
                "OK");
            return false;
        }

        bool importerChanged = importer.animationType != ModelImporterAnimationType.Human
            || importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel
            || !importer.importAnimation;
        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
        {
            clips = importer.defaultClipAnimations;
            importerChanged = true;
        }

        foreach (ModelImporterClipAnimation clip in clips)
        {
            string nome = (clip.name ?? string.Empty).ToLowerInvariant();
            bool loop = nome.Contains("idle")
                || nome.Contains("walk")
                || nome.Contains("run")
                || nome.Contains("andar")
                || nome.Contains("corr");
            if (clip.loopTime != loop || clip.loopPose != loop)
            {
                clip.loopTime = loop;
                clip.loopPose = loop;
                importerChanged = true;
            }
        }

        if (importerChanged)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(BipAnimationModelPath)
            .OfType<Avatar>()
            .FirstOrDefault(candidate => candidate.isHuman);
        if (avatar == null || !avatar.isValid)
        {
            EditorUtility.DisplayDialog(
                "Aula 1",
                "O Unity importou o modelo, mas não conseguiu validar o Avatar humanoide. Confira a aba Rig do FBX antes de substituir o Bip.",
                "OK");
            return false;
        }

        return true;
    }

    private static void CriarPastaSeNecessario(string parentFolder, string folderName)
    {
        string folderPath = parentFolder + "/" + folderName;
        if (!AssetDatabase.IsValidFolder(folderPath))
        {
            AssetDatabase.CreateFolder(parentFolder, folderName);
        }
    }

    private static GameObject CriarGrupo(GameObject root, string nome)
    {
        var grupo = new GameObject(nome);
        Undo.RegisterCreatedObjectUndo(grupo, $"Criar {nome}");
        grupo.transform.SetParent(root.transform);
        return grupo;
    }

    private static GameObject CriarCubo(string nome, Vector3 posicao, Vector3 escala, GameObject pai, Material cinza)
    {
        var cubo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cubo.name = nome;
        cubo.transform.position = posicao;
        cubo.transform.localScale = escala;
        cubo.transform.SetParent(pai.transform);
        Undo.RegisterCreatedObjectUndo(cubo, $"Criar {nome}");
        cubo.GetComponent<Renderer>().sharedMaterial = cinza;
        return cubo;
    }

    private static GameObject CriarCilindro(string nome, Vector3 posicao, Vector3 escala, GameObject pai, Material cinza)
    {
        var cilindro = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cilindro.name = nome;
        cilindro.transform.position = posicao;
        cilindro.transform.localScale = escala;
        cilindro.transform.SetParent(pai.transform);
        Undo.RegisterCreatedObjectUndo(cilindro, $"Criar {nome}");
        cilindro.GetComponent<Renderer>().sharedMaterial = cinza;
        MeshFilter meshFilter = cilindro.GetComponent<MeshFilter>();
        foreach (Collider oldCollider in cilindro.GetComponents<Collider>())
        {
            Undo.DestroyObjectImmediate(oldCollider);
        }

        MeshCollider meshCollider = Undo.AddComponent<MeshCollider>(cilindro);
        meshCollider.sharedMesh = meshFilter.sharedMesh;
        meshCollider.convex = false;
        return cilindro;
    }

    private static void CriarMuroComPortao(string nomeBase, float z, GameObject pai, Material cinza)
    {
        bool entradaPatio = nomeBase == "Muro_Norte";
        float larguraSegmento = entradaPatio ? 17f : 22f;
        float deslocamento = entradaPatio ? 16.5f : 14f;

        CriarCubo($"{nomeBase}_Oeste", new Vector3(-deslocamento, 1.5f, z), new Vector3(larguraSegmento, 3f, 0.5f), pai, cinza);
        CriarCubo($"{nomeBase}_Leste", new Vector3(deslocamento, 1.5f, z), new Vector3(larguraSegmento, 3f, 0.5f), pai, cinza);
    }

    private static void CriarCaixas(GameObject zona2, Material cinza)
    {
        float[] zPosicoes = { 50f, 60f };
        int indice = 1;

        for (int linha = 0; linha < zPosicoes.Length; linha++)
        {
            float[] xPosicoes = { -18f, -9f, 9f, 18f };
            if (linha == 0)
            {
                xPosicoes = new[] { -18f, -9f, 0f, 9f, 18f };
            }

            foreach (float x in xPosicoes)
            {
                if (indice > 10)
                {
                    return;
                }

                CriarCubo($"Caixa_{indice:00}", new Vector3(x, 0.75f, zPosicoes[linha]), new Vector3(1.5f, 1.5f, 1.5f), zona2, cinza);
                indice++;
            }
        }
    }

    private static Material CriarMaterialCinza()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        if (shader == null)
        {
            shader = Shader.Find("Diffuse");
        }

        var material = new Material(shader)
        {
            name = "M_Greybox_Aula1",
            color = new Color(0.5f, 0.5f, 0.5f, 1f)
        };

        return material;
    }
}
