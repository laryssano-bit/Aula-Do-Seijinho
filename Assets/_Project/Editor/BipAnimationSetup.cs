using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public sealed class BipAnimationImporter : AssetPostprocessor
{
    private const string ModelPath =
        "Assets/_Project/Art/Characters/Bip_20261204/Meshy_AI_Cute_Explorer_Robot_Rigged_20261204_animated_mixamo_All_animation.fbx";

    private void OnPreprocessModel()
    {
        if (!assetPath.Equals(ModelPath, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ModelImporter importer = (ModelImporter)assetImporter;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        AplicarConfiguracaoDosClipes(importer);
    }

    private static void AplicarConfiguracaoDosClipes(ModelImporter importer)
    {
        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
        {
            clips = importer.defaultClipAnimations;
        }

        foreach (ModelImporterClipAnimation clip in clips)
        {
            ConfigurarClipe(clip);
        }

        importer.clipAnimations = clips;
    }

    private static void ConfigurarClipe(ModelImporterClipAnimation clip)
    {
        string name = BipAnimationSetup.NormalizeClipName(clip.name);
        bool loop = name.Contains("idle") || name.Contains("walk") || name.Contains("run");
        clip.loopTime = loop;
        clip.loopPose = loop;
        clip.lockRootHeightY = true;
        clip.lockRootPositionXZ = true;
    }
}

public static class BipAnimationSetup
{
    public const string ModelPath =
        "Assets/_Project/Art/Characters/Bip_20261204/Meshy_AI_Cute_Explorer_Robot_Rigged_20261204_animated_mixamo_All_animation.fbx";

    private const string ControllerPath = "Assets/_Project/Art/Characters/Bip_Animations.controller";
    private const string JumpFallbackPath = "Assets/_Project/Art/Characters/Bip_20261204/Bip_Jump_Fallback.anim";
    private const string CrouchFallbackPath = "Assets/_Project/Art/Characters/Bip_20261204/Bip_Crouch_Fallback.anim";
    private const string UpperBodyMaskPath = "Assets/_Project/Art/Characters/Bip_UpperBody.mask";
    private const string UpperBodyLayerName = "UpperBody";
    private const float AttackDurationSeconds = 1.2f;
    private const string PlayerMovementTypeName = "PlayerMovement";
    private const string PlayerCombatTypeName = "PlayerCombat";

    [MenuItem("Bip_project/Aula 1/Refazer Animações do Bip")]
    private static void RefazerAnimacoesDoBip()
    {
        GameObject bip = Selection.activeGameObject;
        if (bip == null || EditorUtility.IsPersistent(bip))
        {
            EditorUtility.DisplayDialog("Aula 1", "Selecione a raiz do Bip na Hierarchy.", "OK");
            return;
        }

        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Aula 1", "Saia do Play Mode antes de configurar as animações.", "OK");
            return;
        }

        if (Configurar(bip))
        {
            Debug.Log("Animações do Bip refeitas e aplicadas. Salve a cena para manter as alterações.", bip);
        }
    }

    public static bool PrepararModelo()
    {
        ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer == null)
        {
            AssetDatabase.Refresh();
            importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        }

        if (importer == null)
        {
            Debug.LogError($"FBX animado do Bip não encontrado: {ModelPath}");
            return false;
        }

        bool changed = importer.animationType != ModelImporterAnimationType.Human
            || importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel
            || !importer.importAnimation;
        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
        {
            clips = importer.defaultClipAnimations;
            changed = true;
        }

        foreach (ModelImporterClipAnimation clip in clips)
        {
            bool loop = Normalize(clip.name).Contains("idle")
                || Normalize(clip.name).Contains("walk")
                || Normalize(clip.name).Contains("run");
            if (clip.loopTime != loop
                || clip.loopPose != loop
                || !clip.lockRootHeightY
                || !clip.lockRootPositionXZ)
            {
                clip.loopTime = loop;
                clip.loopPose = loop;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                changed = true;
            }
        }

        if (changed)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<Avatar>()
            .FirstOrDefault(candidate => candidate.isHuman && candidate.isValid);
        if (avatar == null)
        {
            Debug.LogError($"O FBX não produziu um Avatar humanoide válido: {ModelPath}");
            return false;
        }

        return true;
    }

    public static bool Configurar(GameObject bip)
    {
        if (bip == null || EditorUtility.IsPersistent(bip))
        {
            Debug.LogError("Selecione uma instância do Bip na cena para configurar as animações.");
            return false;
        }

        if (!PrepararModelo())
        {
            return false;
        }

        AnimationClip idle = FindClip("idle");
        AnimationClip walk = FindClip("walking", "walk");
        AnimationClip run = FindClip("running", "run");
        AnimationClip attack = FindClip("cowboyquickdrawshooting", "shooting", "shoot", "attack");
        AnimationClip jump = FindClip("jump", "jumping", "pular");
        AnimationClip crouch = FindClip("crouch", "crouching", "abaixar");
        if (idle == null || walk == null || run == null)
        {
            Debug.LogError(
                $"Não consegui montar a locomoção. Clipes encontrados: idle={Describe(idle)}, " +
                $"walk={Describe(walk)}, run={Describe(run)}. Verifique as animações importadas de {ModelPath}.");
            return false;
        }

        if (jump == null)
        {
            jump = CreateFallbackClip(JumpFallbackPath, "Bip_Jump_Fallback", false, 0.45f,
                new[] { 0f, 0.12f, 0.3f, 0.45f },
                new[] { 0f, 0.12f, 0.2f, 0f },
                new[] { 1f, 0.96f, 1.04f, 1f });
        }

        if (crouch == null)
        {
            crouch = CreateFallbackClip(CrouchFallbackPath, "Bip_Crouch_Fallback", true, 0.5f,
                new[] { 0f, 0.5f },
                new[] { -0.22f, -0.22f },
                new[] { 0.78f, 0.78f });
        }

        if (jump == null || crouch == null)
        {
            Debug.LogError("Não foi possível criar as animações de pulo/agachamento.");
            return false;
        }

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<Avatar>()
            .FirstOrDefault(candidate => candidate.isHuman && candidate.isValid);
        if (bip.GetComponentInChildren<SkinnedMeshRenderer>(true) == null)
        {
            Debug.LogError(
                "O Bip selecionado não contém SkinnedMeshRenderer. Substitua o visual pelo FBX rigged antes de configurar animações.",
                bip);
            return false;
        }

        RuntimeAnimatorController controller = CriarController(idle, walk, run, jump, crouch, attack);
        if (controller == null)
        {
            return false;
        }

        Animator animator = FindAnimator(bip, avatar);
        if (animator == null)
        {
            GameObject visualRoot = FindVisualRoot(bip);
            animator = Undo.AddComponent<Animator>(visualRoot);
        }

        Undo.RecordObject(animator, "Configurar Animator do Bip");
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

        ConfigurarReferencia(bip, PlayerMovementTypeName, animator);
        ConfigurarReferencia(bip, PlayerCombatTypeName, animator);
        if (EncontrarComponente(bip, "PlayerAimCombat") != null)
        {
            ConfigurarReferencia(bip, "PlayerAimCombat", animator);
        }
        CorrigirAlturaVisual(bip, animator);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        EditorUtility.SetDirty(bip);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(bip.scene);
        Selection.activeGameObject = bip;

        Debug.Log(
            $"Bip animation setup | Animator={GetPath(animator.transform)}; " +
            $"Avatar={avatar.name}; clips={idle.name}, {walk.name}, {run.name}" +
            (attack != null ? $", {attack.name}" : string.Empty) +
            $"; controller={ControllerPath}.",
            animator);
        return true;
    }

    public static string NormalizeClipName(string value)
    {
        return (value ?? string.Empty).ToLowerInvariant()
            .Replace("_", string.Empty)
            .Replace("-", string.Empty)
            .Replace(" ", string.Empty);
    }

    private static void CorrigirAlturaVisual(GameObject bip, Animator animator)
    {
        SkinnedMeshRenderer[] renderers = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(renderer => renderer.enabled)
            .ToArray();
        if (renderers.Length == 0)
        {
            Debug.LogWarning("Não encontrei SkinnedMeshRenderer ativo no Animator; não ajustei a altura visual.", animator);
            return;
        }

        Bounds bounds = renderers[0].bounds;
        foreach (SkinnedMeshRenderer renderer in renderers.Skip(1))
        {
            bounds.Encapsulate(renderer.bounds);
        }

        Vector3 rayOrigin = new Vector3(bounds.center.x, bounds.max.y + 0.5f, bounds.center.z);
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        RaycastHit ground = default;
        bool foundGround = false;
        foreach (RaycastHit hit in hits.OrderBy(hit => hit.distance))
        {
            Transform hitTransform = hit.collider.transform;
            if (hitTransform == bip.transform || hitTransform.IsChildOf(bip.transform))
            {
                continue;
            }

            ground = hit;
            foundGround = true;
            break;
        }

        if (!foundGround)
        {
            Debug.LogWarning("Não encontrei piso sob o Bip para corrigir o modelo parcialmente enterrado.", bip);
            return;
        }

        float colliderOffset = 0f;
        CharacterController characterController = bip.GetComponent<CharacterController>();
        if (characterController != null)
        {
            colliderOffset = ground.point.y - characterController.bounds.min.y;
            if (Mathf.Abs(colliderOffset) >= 0.005f)
            {
                Undo.RecordObject(bip.transform, "Alinhar Bip ao chão");
                bip.transform.position += Vector3.up * colliderOffset;
                PrefabUtility.RecordPrefabInstancePropertyModifications(bip.transform);
                EditorUtility.SetDirty(bip.transform);
                bounds.center += Vector3.up * colliderOffset;
                Debug.Log(
                    $"Raiz e CharacterController do Bip alinhados ao chão ({ground.collider.name}); " +
                    $"ajuste vertical: {colliderOffset:F3} m.",
                    bip);
            }
        }

        float visualOffset = ground.point.y - bounds.min.y;
        if (Mathf.Abs(visualOffset) < 0.005f)
        {
            return;
        }

        Transform visualRoot = FindVisualRoot(bip).transform;
        if (visualRoot == bip.transform)
        {
            Debug.LogWarning(
                $"O visual e a raiz física do Bip são o mesmo objeto; não apliquei o ajuste visual adicional de {visualOffset:F3} m.",
                bip);
            return;
        }

        Undo.RecordObject(visualRoot, "Alinhar visual do Bip ao chão");
        Vector3 localPosition = visualRoot.localPosition;
        Vector3 localOffset = visualRoot.parent != null
            ? visualRoot.parent.InverseTransformVector(Vector3.up * visualOffset)
            : Vector3.up * visualOffset;
        localPosition += localOffset;
        visualRoot.localPosition = localPosition;
        PrefabUtility.RecordPrefabInstancePropertyModifications(visualRoot);
        EditorUtility.SetDirty(visualRoot);
        Debug.Log(
            $"Visual do Bip alinhado ao chão ({ground.collider.name}); ajuste vertical: {visualOffset:F3} m.",
            visualRoot);
    }

    private static RuntimeAnimatorController CriarController(
        AnimationClip idle,
        AnimationClip walk,
        AnimationClip run,
        AnimationClip jump,
        AnimationClip crouch,
        AnimationClip attack)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            if (AssetDatabase.LoadMainAssetAtPath(ControllerPath) != null)
            {
                Debug.LogError($"Já existe um asset incompatível em {ControllerPath}; não o sobrescrevi.");
                return null;
            }

            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        }

        if (controller == null || controller.layers.Length == 0)
        {
            Debug.LogError($"Não foi possível criar um Animator Controller válido em {ControllerPath}.");
            return null;
        }

        foreach (AnimatorControllerParameter parameter in controller.parameters.ToArray())
        {
            controller.RemoveParameter(parameter);
        }

        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("IsCrouching", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
        if (attack != null)
        {
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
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

        AnimatorState idleState = stateMachine.AddState("Idle");
        AnimatorState walkState = stateMachine.AddState("Walk");
        AnimatorState runState = stateMachine.AddState("Run");
        AnimatorState jumpState = stateMachine.AddState("Jump");
        AnimatorState crouchState = stateMachine.AddState("Crouch");
        idleState.motion = idle;
        walkState.motion = walk;
        runState.motion = run;
        jumpState.motion = jump;
        crouchState.motion = crouch;
        stateMachine.defaultState = idleState;

        AddSpeedTransition(idleState, walkState, AnimatorConditionMode.Greater, 0.1f,
            AnimatorConditionMode.Less, 0.75f);
        AddSpeedTransition(idleState, runState, AnimatorConditionMode.Greater, 0.75f);
        AddSpeedTransition(walkState, idleState, AnimatorConditionMode.Less, 0.1f);
        AddSpeedTransition(walkState, runState, AnimatorConditionMode.Greater, 0.75f);
        AddSpeedTransition(runState, idleState, AnimatorConditionMode.Less, 0.1f);
        AddSpeedTransition(runState, walkState, AnimatorConditionMode.Less, 0.75f,
            AnimatorConditionMode.Greater, 0.1f);

        AnimatorStateTransition jumpTransition = stateMachine.AddAnyStateTransition(jumpState);
        jumpTransition.hasExitTime = false;
        jumpTransition.duration = 0.05f;
        jumpTransition.canTransitionToSelf = false;
        jumpTransition.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

        AnimatorStateTransition crouchTransition = stateMachine.AddAnyStateTransition(crouchState);
        crouchTransition.hasExitTime = false;
        crouchTransition.duration = 0.1f;
        crouchTransition.canTransitionToSelf = false;
        crouchTransition.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouching");

        AddReturnTransition(jumpState, idleState);
        AnimatorStateTransition crouchExit = crouchState.AddTransition(idleState);
        crouchExit.hasExitTime = false;
        crouchExit.duration = 0.1f;
        crouchExit.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouching");

        layers[0].defaultWeight = 1f;
        layers[0].stateMachine = stateMachine;
        controller.layers = layers;

        while (controller.layers.Length > 1)
        {
            controller.RemoveLayer(controller.layers.Length - 1);
        }

        if (attack != null)
        {
            if (!CriarCamadaDeAtaque(controller, attack))
            {
                return null;
            }
        }
        else
        {
            Debug.LogWarning("Não foi encontrado clipe de ataque no FBX; idle, caminhada e corrida serão configurados.");
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    // O ataque roda numa camada só do tronco: as pernas continuam em Idle/Walk/Run.
    private static bool CriarCamadaDeAtaque(AnimatorController controller, AnimationClip attack)
    {
        AvatarMask mask = CriarMascaraTronco();
        if (mask == null)
        {
            return false;
        }

        controller.AddLayer(UpperBodyLayerName);
        AnimatorControllerLayer[] layers = controller.layers;
        int index = layers.Length - 1;
        AnimatorStateMachine upper = layers[index].stateMachine;
        layers[index].avatarMask = mask;
        layers[index].blendingMode = AnimatorLayerBlendingMode.Override;
        layers[index].defaultWeight = 1f;

        // Write Defaults desligado: o estado vazio não sobrescreve a locomoção.
        AnimatorState empty = upper.AddState("Empty");
        empty.writeDefaultValues = false;
        upper.defaultState = empty;

        AnimatorState attackState = upper.AddState("Attack");
        attackState.motion = attack;
        attackState.writeDefaultValues = false;
        ResetTriggerOnExit reset = attackState.AddStateMachineBehaviour<ResetTriggerOnExit>();
        reset.triggerName = "Attack";

        AnimatorStateTransition enter = empty.AddTransition(attackState);
        enter.hasExitTime = false;
        enter.duration = 0.05f;
        enter.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

        // O clipe Cowboy_Quick_Draw_Shooting tem ~7 s; toca só o início (saque e tiro).
        float exitTime = attack.length > 0f
            ? Mathf.Clamp01(AttackDurationSeconds / attack.length)
            : 0.95f;
        AnimatorStateTransition exit = attackState.AddTransition(empty);
        exit.hasExitTime = true;
        exit.exitTime = exitTime;
        exit.duration = 0.15f;

        controller.layers = layers;
        return true;
    }

    private static AvatarMask CriarMascaraTronco()
    {
        AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperBodyMaskPath);
        if (mask == null)
        {
            if (AssetDatabase.LoadMainAssetAtPath(UpperBodyMaskPath) != null)
            {
                Debug.LogError($"Já existe um asset incompatível em {UpperBodyMaskPath}; não o sobrescrevi.");
                return null;
            }

            mask = new AvatarMask();
            AssetDatabase.CreateAsset(mask, UpperBodyMaskPath);
        }

        for (AvatarMaskBodyPart part = 0; part < AvatarMaskBodyPart.LastBodyPart; part++)
        {
            bool upperBody = part == AvatarMaskBodyPart.Body
                || part == AvatarMaskBodyPart.Head
                || part == AvatarMaskBodyPart.LeftArm
                || part == AvatarMaskBodyPart.RightArm
                || part == AvatarMaskBodyPart.LeftFingers
                || part == AvatarMaskBodyPart.RightFingers
                || part == AvatarMaskBodyPart.LeftHandIK
                || part == AvatarMaskBodyPart.RightHandIK;
            mask.SetHumanoidBodyPartActive(part, upperBody);
        }

        EditorUtility.SetDirty(mask);
        return mask;
    }

    private static void AddReturnTransition(AnimatorState source, AnimatorState destination)
    {
        AnimatorStateTransition transition = source.AddTransition(destination);
        transition.hasExitTime = true;
        transition.exitTime = 0.95f;
        transition.duration = 0.08f;
    }

    private static void AddSpeedTransition(
        AnimatorState source,
        AnimatorState destination,
        AnimatorConditionMode condition,
        float threshold,
        AnimatorConditionMode? secondCondition = null,
        float secondThreshold = 0f)
    {
        AnimatorStateTransition transition = source.AddTransition(destination);
        transition.hasExitTime = false;
        transition.duration = 0.08f;
        transition.AddCondition(condition, threshold, "Speed");
        if (secondCondition.HasValue)
        {
            transition.AddCondition(secondCondition.Value, secondThreshold, "Speed");
        }
    }

    private static AnimationClip FindClip(params string[] terms)
    {
        string[] normalizedTerms = terms.Select(Normalize).ToArray();
        return AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<AnimationClip>()
            .Where(clip => !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
            .Select(clip => new { Clip = clip, Name = Normalize(clip.name) })
            .Select(item => new
            {
                item.Clip,
                item.Name,
                Rank = Array.FindIndex(normalizedTerms, term => item.Name.Contains(term))
            })
            .Where(item => item.Rank >= 0)
            .OrderBy(item => item.Rank)
            .ThenBy(item => item.Name.Length)
            .Select(item => item.Clip)
            .FirstOrDefault();
    }

    private static AnimationClip CreateFallbackClip(
        string assetPath,
        string clipName,
        bool loop,
        float duration,
        float[] times,
        float[] positionsY,
        float[] scalesY)
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
        if (clip == null)
        {
            clip = new AnimationClip { name = clipName, frameRate = 30f };
            AssetDatabase.CreateAsset(clip, assetPath);
        }
        else
        {
            Undo.RecordObject(clip, $"Atualizar fallback {clipName}");
            clip.ClearCurves();
        }

        clip.frameRate = 30f;
        AnimationCurve positionCurve = new AnimationCurve();
        AnimationCurve scaleCurve = new AnimationCurve();
        for (int i = 0; i < times.Length; i++)
        {
            positionCurve.AddKey(new Keyframe(times[i], positionsY[i]));
            scaleCurve.AddKey(new Keyframe(times[i], scalesY[i]));
        }

        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(string.Empty, typeof(Transform), "m_LocalPosition.y"),
            positionCurve);
        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(string.Empty, typeof(Transform), "m_LocalScale.y"),
            scaleCurve);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        settings.stopTime = duration;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static Animator FindAnimator(GameObject bip, Avatar avatar)
    {
        return bip.GetComponentsInChildren<Animator>(true)
            .OrderByDescending(animator => animator.transform != bip.transform)
            .ThenByDescending(animator =>
                animator.gameObject.name.IndexOf("Bip_Animation", StringComparison.OrdinalIgnoreCase) >= 0)
            .ThenByDescending(animator => animator.avatar == avatar)
            .ThenByDescending(animator => animator.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
            .FirstOrDefault();
    }

    private static GameObject FindVisualRoot(GameObject bip)
    {
        Transform visual = bip.transform.Find("Bip_Animation");
        if (visual != null)
        {
            return visual.gameObject;
        }

        SkinnedMeshRenderer renderer = bip.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (renderer != null)
        {
            Transform root = renderer.transform;
            while (root.parent != null && root.parent != bip.transform)
            {
                root = root.parent;
            }

            return root.gameObject;
        }

        return bip;
    }

    private static void ConfigurarReferencia(GameObject bip, string typeName, Animator animator)
    {
        Component component = EncontrarComponente(bip, typeName);
        if (component == null)
        {
            Debug.LogWarning($"Não encontrei {typeName} no Bip; a referência do Animator não foi atribuída.", bip);
            return;
        }

        SerializedObject serialized = new SerializedObject(component);
        SerializedProperty property = serialized.FindProperty("animator");
        if (property == null)
        {
            Debug.LogError($"{typeName} não possui campo 'animator'.", component);
            return;
        }

        Undo.RecordObject(component, $"Ligar Animator ao {typeName}");
        property.objectReferenceValue = animator;
        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(component);
    }

    private static Component EncontrarComponente(GameObject root, string typeName)
    {
        foreach (Type type in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
        {
            if (type.Name == typeName)
            {
                return root.GetComponentInChildren(type, true);
            }
        }

        return null;
    }

    private static string GetPath(Transform transform)
    {
        string path = transform.name;
        while (transform.parent != null)
        {
            transform = transform.parent;
            path = transform.name + "/" + path;
        }

        return path;
    }

    private static string Describe(AnimationClip clip)
    {
        return clip != null ? $"{clip.name} ({clip.length:F2}s, humanoid={clip.isHumanMotion})" : "ausente";
    }

    private static string Normalize(string value)
    {
        return NormalizeClipName(value);
    }
}
