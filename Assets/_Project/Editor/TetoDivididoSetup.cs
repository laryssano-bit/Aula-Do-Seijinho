using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Menu: Bip_project/Greybox/Dividir Teto: Parte Inicial e Forja
// Refaz só o teto, em duas partes dentro do grupo "Tetos":
//  - Teto_Parte_Inicial: Vila, corredores, Pátio e labirinto, no topo das
//    paredes da greybox, terminando na entrada da arena;
//  - Teto_Forja: teto redondo e mais alto da Forja Carmesim (com a parede
//    cilíndrica e os pilares na mesma altura).
// Apaga o teto único antigo (Teto_Greybox), se existir. Ctrl+Z desfaz.
public static class TetoDivididoSetup
{
    private const string MenuPath = "Bip_project/Greybox/Dividir Teto: Parte Inicial e Forja";

    [MenuItem(MenuPath)]
    private static void Dividir()
    {
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || !cena.isLoaded || LabirintoSetup.Encontrar("Chao_Vila") == null)
        {
            EditorUtility.DisplayDialog("Teto", "Abra a cena do jogo (SampleScene) primeiro.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Dividir teto da greybox");
        int grupo = Undo.GetCurrentGroup();
        var relatorio = new StringBuilder();

        LabirintoSetup.AlturaDasParedesDoPatio(out Material material);
        float alturaGreybox = ForjaTetoSetup.AlturaDaGreybox();

        // Forja primeiro (parede, pilares e teto próprio), depois a parte inicial.
        ForjaTetoSetup.Aplicar(cena, alturaGreybox, material, relatorio);
        Physics.SyncTransforms();
        GreyboxFechadaSetup.CriarTeto(cena, alturaGreybox, material, relatorio);

        Physics.SyncTransforms();
        LabirintoSetup.RefazerNavMesh(cena, relatorio);
        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        Selection.activeGameObject = LabirintoSetup.Encontrar(GreyboxFechadaSetup.CeilingGroupName);
        Debug.Log(relatorio + "Salve a cena (Ctrl+S).");
        EditorUtility.DisplayDialog("Teto", relatorio + "\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }
}
