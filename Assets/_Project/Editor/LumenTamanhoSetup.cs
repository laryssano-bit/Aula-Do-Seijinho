using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu: Bip_project/Vila/Aumentar Arcano Lumen (2x)
// Deixa o Arcano Lumen com o dobro do tamanho, com os pés no mesmo lugar (o
// pivô dele fica no meio do corpo). O colisor acompanha, e a distância de
// conversa continua a mesma, contada a partir da borda do corpo.
// Parte da escala original: rodar de novo não aumenta mais. Ctrl+Z desfaz.
public static class LumenTamanhoSetup
{
    private const string MenuPath = "Bip_project/Vila/Aumentar Arcano Lumen (2x)";
    private const string LumenName = "Arcano Lumen";
    private const float EscalaOriginalY = 1.9709448f; // escala Y dele na cena antes do aumento
    private const float Multiplicador = 2f;

    [MenuItem(MenuPath)]
    private static void Aumentar()
    {
        GameObject lumen = LabirintoSetup.Encontrar(LumenName);
        if (lumen == null || !HitboxSetup.TentarMedirCorpo(lumen, out Bounds antes))
        {
            EditorUtility.DisplayDialog("Lumen", "Não encontrei o Arcano Lumen. Abra a SampleScene.", "OK");
            return;
        }

        Transform t = lumen.transform;
        float fator = EscalaOriginalY * Multiplicador / t.localScale.y;
        if (fator <= 1.001f)
        {
            EditorUtility.DisplayDialog("Lumen", $"O Lumen já está com {antes.size.y:F1} m de altura; não mudei nada.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        int grupo = Undo.GetCurrentGroup();

        Undo.RecordObject(t, "Aumentar Lumen");
        t.localScale *= fator;
        HitboxSetup.TentarMedirCorpo(lumen, out Bounds depois);
        t.position += Vector3.up * (antes.min.y - depois.min.y); // pés no mesmo chão
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);

        Interactable conversa = lumen.GetComponent<Interactable>();
        if (conversa != null)
        {
            Undo.RecordObject(conversa, "Distância de conversa do Lumen");
            conversa.maxBodyRadius *= fator;
            EditorUtility.SetDirty(conversa);
        }

        // A esfera de interação (trigger) fica do tamanho que tinha.
        foreach (SphereCollider esfera in lumen.GetComponents<SphereCollider>())
        {
            if (esfera.isTrigger)
            {
                Undo.RecordObject(esfera, "Trigger do Lumen");
                esfera.radius /= fator;
                EditorUtility.SetDirty(esfera);
            }
        }

        Physics.SyncTransforms();
        string relatorio = $"Arcano Lumen: {antes.size.y:F1} -> {antes.size.y * fator:F1} m de altura.";
        string encostando = Encostando(lumen);
        if (encostando.Length > 0)
        {
            relatorio += $"\nATENÇÃO: ele está encostando em: {encostando}. Afaste-o um pouco na cena.";
        }

        Undo.SetCurrentGroupName("Aumentar Arcano Lumen");
        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(lumen.scene);
        Selection.activeGameObject = lumen;
        Debug.Log(relatorio + " Salve a cena (Ctrl+S).", lumen);
        EditorUtility.DisplayDialog("Lumen", relatorio + "\n\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // Objetos sólidos dentro do novo corpo do Lumen (o chão não conta).
    private static string Encostando(GameObject lumen)
    {
        CapsuleCollider corpo = lumen.GetComponent<CapsuleCollider>();
        if (corpo == null)
        {
            return "";
        }

        Bounds b = corpo.bounds;
        float raio = Mathf.Min(b.extents.x, b.extents.z);
        Vector3 baixo = new Vector3(b.center.x, b.min.y + raio + 0.1f, b.center.z);
        Vector3 cima = new Vector3(b.center.x, Mathf.Max(baixo.y, b.max.y - raio), b.center.z);
        var nomes = new HashSet<string>();
        foreach (Collider c in Physics.OverlapCapsule(baixo, cima, raio, ~0, QueryTriggerInteraction.Ignore))
        {
            bool chao = c.name.StartsWith("Chao") || c.name == "Praca_Circular" || c.name == "Piso_Seguranca";
            if (!chao && !c.transform.IsChildOf(lumen.transform))
            {
                nomes.Add(c.name);
            }
        }

        return string.Join(", ", nomes);
    }
}
