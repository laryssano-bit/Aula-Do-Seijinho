using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu: Bip_project/Imperador Rubro/Ajustar Tamanho (2x o original)
// Deixa o Imperador Rubro da cena com 2x o modelo original (metade dos 4x de
// antes). Colisor, NavMeshAgent, alcance dos golpes e cinemática acompanham a
// escala. A Forja não muda.
// A conta parte sempre da escala do prefab: rodar de novo não diminui mais.
// Ctrl+Z desfaz.
public static class ImperadorTamanhoSetup
{
    private const string MenuPath = "Bip_project/Imperador Rubro/Ajustar Tamanho (2x o original)";
    private const float Multiplicador = 2f;

    [MenuItem(MenuPath)]
    private static void Ajustar()
    {
        BossController chefe = Object.FindAnyObjectByType<BossController>(FindObjectsInactive.Include);
        if (chefe == null)
        {
            EditorUtility.DisplayDialog("Imperador Rubro", "Não encontrei o Imperador Rubro. Abra a SampleScene.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Ajustar tamanho do Imperador Rubro");
        int grupo = Undo.GetCurrentGroup();
        var relatorio = new StringBuilder();

        Transform t = chefe.transform;
        Transform original = PrefabUtility.GetCorrespondingObjectFromSource(t);
        Vector3 escalaOriginal = original != null ? original.localScale : Vector3.one;
        float antes = t.localScale.y;
        Undo.RecordObject(t, "Escala do Imperador");
        t.localScale = escalaOriginal * Multiplicador;
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);

        CapsuleCollider corpo = chefe.GetComponent<CapsuleCollider>();
        string altura = corpo != null ? $", cerca de {corpo.height * Mathf.Abs(t.lossyScale.y):F1} m de altura" : "";
        relatorio.AppendLine($"Imperador Rubro: escala {antes:F2} -> {t.localScale.y:F2}{altura}.");

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(chefe.gameObject.scene);
        Selection.activeGameObject = chefe.gameObject;
        Debug.Log(relatorio + "Salve a cena (Ctrl+S).", chefe);
        EditorUtility.DisplayDialog("Imperador Rubro", relatorio + "\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }
}
