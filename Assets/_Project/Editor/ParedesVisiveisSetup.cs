using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Menu: Bip_project/Greybox/Paredes do Corredor do Labirinto e da Vila
// 1) Paredes visíveis dos dois lados do Chao_Portao (o corredor entre o Pátio
//    das Sentinelas e a entrada do labirinto).
// 2) Paredes visíveis em volta de toda a Vila (Chao_Vila), com abertura onde o
//    Chao_Corredor encosta. Substituem as paredes invisíveis da Vila.
// Altura e material iguais aos das paredes do Pátio. Rodar de novo recria
// tudo. Ctrl+Z desfaz.
public static class ParedesVisiveisSetup
{
    private const string MazeCorridorWallsName = "Paredes_Corredor_Labirinto";
    private const string VillageWallsName = "Paredes_Vila";
    private const string OldInvisibleVillageName = "Paredes_Invisiveis_Vila";

    private const string MenuPath = "Bip_project/Greybox/Paredes do Corredor do Labirinto e da Vila";

    [MenuItem(MenuPath)]
    private static void Criar()
    {
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || !cena.isLoaded || LabirintoSetup.Encontrar("Chao_Vila") == null)
        {
            EditorUtility.DisplayDialog("Paredes", "Abra a cena do jogo (SampleScene) primeiro.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Paredes do corredor do labirinto e da Vila");
        int grupo = Undo.GetCurrentGroup();
        var relatorio = new StringBuilder();

        foreach (string nome in new[] { MazeCorridorWallsName, VillageWallsName, OldInvisibleVillageName })
        {
            GameObject antigo = LabirintoSetup.Encontrar(nome);
            if (antigo != null)
            {
                Undo.DestroyObjectImmediate(antigo);
            }
        }

        float altura = LabirintoSetup.AlturaDasParedesDoPatio(out Material material);
        CriarParedesDoCorredorDoLabirinto(cena, altura, material, relatorio);
        CriarParedesDaVila(cena, altura, material, relatorio);

        Physics.SyncTransforms();
        LabirintoSetup.RefazerNavMesh(cena, relatorio);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        Debug.Log(relatorio + "Salve a cena (Ctrl+S).");
        EditorUtility.DisplayDialog("Paredes", relatorio + "\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // ---------- 1) Corredor Pátio -> Labirinto (Chao_Portao) ----------

    private static void CriarParedesDoCorredorDoLabirinto(Scene cena, float altura, Material material, StringBuilder relatorio)
    {
        GameObject chao = LabirintoSetup.Encontrar("Chao_Portao");
        if (chao == null || !LabirintoSetup.Medir(chao, out Bounds b))
        {
            relatorio.AppendLine("Não encontrei o Chao_Portao: paredes do corredor do labirinto não criadas.");
            return;
        }

        GameObject raiz = NovaRaiz(cena, MazeCorridorWallsName);
        float esp = LabirintoSetup.Espessura;
        float y = b.max.y + altura * 0.5f;

        // O caminho segue em Z (Pátio ao sul, labirinto ao norte): paredes nos lados X.
        foreach (float lado in new[] { -1f, 1f })
        {
            Vector3 pos = new Vector3(b.center.x + lado * (b.extents.x + esp * 0.5f), y, b.center.z);
            Vector3 tam = new Vector3(esp, altura, b.size.z);
            LabirintoSetup.Cubo(lado < 0f ? "Parede_Oeste" : "Parede_Leste", raiz.transform, pos, tam, material, true);
        }

        relatorio.AppendLine($"Corredor do labirinto (Chao_Portao): 2 paredes de {b.size.z:F1} m e {altura:F2} m de altura.");
    }

    // ---------- 2) Em volta da Vila ----------

    private static void CriarParedesDaVila(Scene cena, float altura, Material material, StringBuilder relatorio)
    {
        GameObject vila = LabirintoSetup.Encontrar("Chao_Vila");
        if (vila == null || !LabirintoSetup.Medir(vila, out Bounds b))
        {
            relatorio.AppendLine("Não encontrei o Chao_Vila: paredes da Vila não criadas.");
            return;
        }

        GameObject raiz = NovaRaiz(cena, VillageWallsName);
        GameObject corredor = LabirintoSetup.Encontrar("Chao_Corredor");
        Bounds c = default;
        bool temCorredor = corredor != null && LabirintoSetup.Medir(corredor, out c);

        float e = LabirintoSetup.Espessura;
        float y = b.max.y + altura * 0.5f;
        int n = 0;

        foreach (int lado in new[] { -1, 1 })
        {
            // Sul / norte (paredes ao longo de X).
            float z = lado < 0 ? b.min.z - e * 0.5f : b.max.z + e * 0.5f;
            float bordaCorr = lado < 0 ? c.max.z : c.min.z;
            bool abertura = temCorredor && Mathf.Abs(z - bordaCorr) < 1.5f &&
                            c.min.x > b.min.x - 0.1f && c.max.x < b.max.x + 0.1f;
            if (abertura)
            {
                ParedeX(raiz.transform, b.min.x - e, c.min.x - e, z, y, altura, material, ref n);
                ParedeX(raiz.transform, c.max.x + e, b.max.x + e, z, y, altura, material, ref n);
            }
            else
            {
                ParedeX(raiz.transform, b.min.x - e, b.max.x + e, z, y, altura, material, ref n);
            }

            // Oeste / leste (paredes ao longo de Z).
            float x = lado < 0 ? b.min.x - e * 0.5f : b.max.x + e * 0.5f;
            float bordaCorrX = lado < 0 ? c.max.x : c.min.x;
            bool aberturaLateral = temCorredor && Mathf.Abs(x - bordaCorrX) < 1.5f &&
                                   c.min.z > b.min.z - 0.1f && c.max.z < b.max.z + 0.1f;
            if (aberturaLateral)
            {
                ParedeZ(raiz.transform, x, b.min.z, c.min.z - e, y, altura, material, ref n);
                ParedeZ(raiz.transform, x, c.max.z + e, b.max.z, y, altura, material, ref n);
            }
            else
            {
                ParedeZ(raiz.transform, x, b.min.z, b.max.z, y, altura, material, ref n);
            }
        }

        relatorio.AppendLine($"Vila ({b.size.x:F0} x {b.size.z:F0} m) cercada por {n} paredes de {altura:F2} m" +
                             (temCorredor ? ", com abertura para o corredor." : " (Chao_Corredor não encontrado: sem abertura)."));
    }

    private static void ParedeX(Transform pai, float x0, float x1, float z, float y, float altura, Material mat, ref int n)
    {
        if (x1 - x0 < 0.05f) return;
        n++;
        LabirintoSetup.Cubo($"Parede_Vila_{n:00}", pai, new Vector3((x0 + x1) * 0.5f, y, z),
            new Vector3(x1 - x0, altura, LabirintoSetup.Espessura), mat, true);
    }

    private static void ParedeZ(Transform pai, float x, float z0, float z1, float y, float altura, Material mat, ref int n)
    {
        if (z1 - z0 < 0.05f) return;
        n++;
        LabirintoSetup.Cubo($"Parede_Vila_{n:00}", pai, new Vector3(x, y, (z0 + z1) * 0.5f),
            new Vector3(LabirintoSetup.Espessura, altura, z1 - z0), mat, true);
    }

    private static GameObject NovaRaiz(Scene cena, string nome)
    {
        GameObject raiz = new GameObject(nome);
        SceneManager.MoveGameObjectToScene(raiz, cena);
        Undo.RegisterCreatedObjectUndo(raiz, "Criar " + nome);
        return raiz;
    }
}
