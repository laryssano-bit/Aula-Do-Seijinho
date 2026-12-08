using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HitboxSetup
{
    private const string HitboxName = "Hitbox";
    private const float RadiusPadding = 1.1f;

    [MenuItem("Bip_project/Aula 3/Criar Hitboxes de Bip e Sentinelas")]
    private static void CriarHitboxes()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Hitboxes", "Saia do Play Mode antes de criar as hitboxes.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Criar hitboxes de Bip e sentinelas");
        int undoGroup = Undo.GetCurrentGroup();
        var resultados = new List<string>();

        foreach (PlayerMovement movement in Object.FindObjectsByType<PlayerMovement>(FindObjectsInactive.Include))
        {
            // O Health do Bip pode estar num filho (Bip/Bip_Player); a hitbox fica na raiz.
            bool raizDoBip = movement.transform.parent == null
                || movement.transform.parent.GetComponentInParent<PlayerMovement>(true) == null;
            if (raizDoBip && movement.GetComponentInChildren<Health>(true) != null)
            {
                resultados.Add(CriarOuAtualizar(movement.gameObject));
            }
        }

        var prefabsAtualizados = new HashSet<string>();
        foreach (GuardAI guard in Object.FindObjectsByType<GuardAI>(FindObjectsInactive.Include))
        {
            resultados.Add(CriarOuAtualizar(guard.gameObject));
            AplicarNoPrefab(guard.gameObject, prefabsAtualizados);
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkAllScenesDirty();

        if (resultados.Count == 0)
        {
            EditorUtility.DisplayDialog(
                "Hitboxes",
                "Não encontrei o Bip (PlayerMovement + Health) nem sentinelas (GuardAI) na cena aberta.",
                "OK");
            return;
        }

        Debug.Log("Hitboxes configuradas:\n" + string.Join("\n", resultados) +
                  (prefabsAtualizados.Count > 0 ? "\nPrefabs atualizados: " + string.Join(", ", prefabsAtualizados) : string.Empty) +
                  "\nSalve a cena para manter as alterações.");
    }

    private static string CriarOuAtualizar(GameObject personagem)
    {
        if (!TentarMedirCorpo(personagem, out Bounds corpo))
        {
            Debug.LogError($"{personagem.name} não tem Renderer ativo para medir a hitbox.", personagem);
            return $"- {personagem.name}: ERRO, sem Renderer ativo";
        }

        Transform hitbox = personagem.transform.Find(HitboxName);
        if (hitbox == null)
        {
            var objeto = new GameObject(HitboxName);
            Undo.RegisterCreatedObjectUndo(objeto, $"Criar hitbox de {personagem.name}");
            Undo.SetTransformParent(objeto.transform, personagem.transform, $"Colocar hitbox em {personagem.name}");
            hitbox = objeto.transform;
        }

        Undo.RecordObject(hitbox, $"Posicionar hitbox de {personagem.name}");
        hitbox.localPosition = Vector3.zero;
        hitbox.localRotation = Quaternion.identity;
        hitbox.localScale = Vector3.one;

        Undo.RecordObject(hitbox.gameObject, $"Layer da hitbox de {personagem.name}");
        hitbox.gameObject.layer = personagem.layer;

        CapsuleCollider capsule = hitbox.GetComponent<CapsuleCollider>();
        if (capsule == null)
        {
            capsule = Undo.AddComponent<CapsuleCollider>(hitbox.gameObject);
        }
        else
        {
            Undo.RecordObject(capsule, $"Ajustar hitbox de {personagem.name}");
        }

        Vector3 escala = hitbox.lossyScale;
        float escalaXZ = Mathf.Max(Mathf.Abs(escala.x), Mathf.Abs(escala.z), 0.0001f);
        float escalaY = Mathf.Max(Mathf.Abs(escala.y), 0.0001f);
        float altura = corpo.size.y / escalaY;
        // Menor lado horizontal: ignora os braços abertos da pose de referência.
        float raio = Mathf.Min(corpo.size.x, corpo.size.z) * 0.5f * RadiusPadding / escalaXZ;
        raio = Mathf.Clamp(raio, 0.05f, altura * 0.5f);

        capsule.isTrigger = true;
        capsule.direction = 1;
        capsule.center = hitbox.InverseTransformPoint(corpo.center);
        capsule.radius = raio;
        capsule.height = Mathf.Max(altura, raio * 2f);
        capsule.enabled = true;

        EditorUtility.SetDirty(capsule);
        EditorUtility.SetDirty(hitbox.gameObject);
        return $"- {personagem.name}: raio {capsule.radius:F2}, altura {capsule.height:F2}, layer {LayerMask.LayerToName(hitbox.gameObject.layer)}";
    }

    // Mede pelos vértices reais da malha. renderer.bounds de um SkinnedMeshRenderer
    // é uma caixa aproximada a partir do osso raiz e, nos FBX do Meshy, saía inflada
    // (ex.: sentinela com raio 1,41 m e altura 2,91 m, atravessando o chão).
    internal static bool TentarMedirCorpo(GameObject personagem, out Bounds corpo)
    {
        corpo = default;
        bool encontrou = false;
        Mesh baked = new Mesh();
        try
        {
            foreach (Renderer renderer in personagem.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                    renderer.GetComponentInParent<LightPulse>() != null)
                {
                    continue;
                }

                if (!TentarMedirRenderer(renderer, baked, out Bounds medida))
                {
                    medida = renderer.bounds;
                }

                if (!encontrou)
                {
                    corpo = medida;
                    encontrou = true;
                }
                else
                {
                    corpo.Encapsulate(medida);
                }
            }
        }
        finally
        {
            Object.DestroyImmediate(baked);
        }

        return encontrou && corpo.size.y > Mathf.Epsilon;
    }

    private static bool TentarMedirRenderer(Renderer renderer, Mesh baked, out Bounds medida)
    {
        medida = default;
        Vector3[] vertices;
        Matrix4x4 paraMundo;

        if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
        {
            // Com useScale, os vértices ficam no espaço do Transform do renderer, já escalados.
            skinned.BakeMesh(baked, true);
            vertices = baked.vertices;
            paraMundo = Matrix4x4.TRS(skinned.transform.position, skinned.transform.rotation, Vector3.one);
        }
        else if (renderer is MeshRenderer)
        {
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable)
            {
                return false;
            }

            vertices = filter.sharedMesh.vertices;
            paraMundo = renderer.transform.localToWorldMatrix;
        }
        else
        {
            return false;
        }

        if (vertices == null || vertices.Length == 0)
        {
            return false;
        }

        medida = new Bounds(paraMundo.MultiplyPoint3x4(vertices[0]), Vector3.zero);
        for (int i = 1; i < vertices.Length; i++)
        {
            medida.Encapsulate(paraMundo.MultiplyPoint3x4(vertices[i]));
        }

        return true;
    }

    private static void AplicarNoPrefab(GameObject sentinela, HashSet<string> prefabsAtualizados)
    {
        if (PrefabUtility.GetNearestPrefabInstanceRoot(sentinela) != sentinela)
        {
            return;
        }

        GameObject origem = PrefabUtility.GetCorrespondingObjectFromSource(sentinela);
        if (origem == null)
        {
            return;
        }

        PrefabAssetType tipo = PrefabUtility.GetPrefabAssetType(origem);
        if (tipo != PrefabAssetType.Regular && tipo != PrefabAssetType.Variant)
        {
            return;
        }

        string caminho = AssetDatabase.GetAssetPath(origem);
        Transform hitbox = sentinela.transform.Find(HitboxName);
        if (hitbox == null || string.IsNullOrEmpty(caminho))
        {
            return;
        }

        // Leva a hitbox nova para o prefab; as outras instâncias a recebem e só são ajustadas.
        if (PrefabUtility.IsAddedGameObjectOverride(hitbox.gameObject))
        {
            PrefabUtility.ApplyAddedGameObject(hitbox.gameObject, caminho, InteractionMode.UserAction);
            prefabsAtualizados.Add(caminho);
            return;
        }

        // A hitbox já está no prefab: leva o tamanho recalculado para ele também.
        CapsuleCollider capsule = hitbox.GetComponent<CapsuleCollider>();
        if (capsule != null && PrefabUtility.IsAddedComponentOverride(capsule))
        {
            PrefabUtility.ApplyAddedComponent(capsule, caminho, InteractionMode.UserAction);
            prefabsAtualizados.Add(caminho);
        }
        else if (capsule != null)
        {
            PrefabUtility.ApplyObjectOverride(capsule, caminho, InteractionMode.UserAction);
            prefabsAtualizados.Add(caminho);
        }
    }
}
