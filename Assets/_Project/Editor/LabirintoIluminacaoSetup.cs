using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu: Bip_project/Labirinto/Iluminar Labirinto
// Prende luminárias (as mesmas do Pátio) nas paredes do labirinto, uma a cada
// três células, com luz mais fraca e avermelhada: marca o caminho sem tirar o
// clima sombrio. Ficam a ~3 m de altura e sem collider, então não atrapalham o
// Bip nem mudam o NavMesh.
// As luzes ficam dentro do Labirinto_Forja: se o traçado for sorteado de novo,
// elas somem junto com as paredes antigas e basta rodar este menu outra vez.
// Rodar de novo recria tudo. Ctrl+Z desfaz.
public static class LabirintoIluminacaoSetup
{
    private const string MenuPath = "Bip_project/Labirinto/Iluminar Labirinto";
    internal const string RootName = "Iluminacao_Labirinto";
    private const string MazeFloorName = "Chao_Labirinto";

    private const int CellsPerLamp = 3;      // uma luminária a cada tantas células
    private const float LampHeight = 3.2f;   // altura acima do chão
    private const float LightIntensity = 3.5f;
    private const float LightRange = 7f;
    private static readonly Color LightColor = new Color(1f, 0.42f, 0.24f);

    private static readonly Vector3[] Direcoes = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

    [MenuItem(MenuPath)]
    private static void Iluminar()
    {
        GameObject labirinto = LabirintoSetup.Encontrar(LabirintoSetup.MazeName);
        GameObject chao = LabirintoSetup.Encontrar(MazeFloorName);
        if (labirinto == null || chao == null || !LabirintoSetup.Medir(chao, out Bounds piso))
        {
            EditorUtility.DisplayDialog("Labirinto", "Não encontrei o Labirinto_Forja. Abra a SampleScene.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Iluminar labirinto");
        int grupo = Undo.GetCurrentGroup();
        GameObject antigo = LabirintoSetup.Encontrar(RootName);
        if (antigo != null)
        {
            Undo.DestroyObjectImmediate(antigo);
        }

        Physics.SyncTransforms();
        GameObject raiz = new GameObject(RootName);
        raiz.transform.SetParent(labirinto.transform, false);
        Undo.RegisterCreatedObjectUndo(raiz, "Criar iluminação do labirinto");
        PatioIluminacaoSetup.Materiais(out Material metal, out Material globo);

        float celula = LabirintoSetup.Celula;
        float x0 = piso.center.x - LabirintoSetup.Colunas * celula * 0.5f;
        float z0 = piso.center.z - LabirintoSetup.Linhas * celula * 0.5f;
        float y = piso.max.y + LampHeight;
        int luzes = 0, semMuro = 0;

        for (int l = 0; l < LabirintoSetup.Linhas; l++)
        {
            for (int c = 0; c < LabirintoSetup.Colunas; c++)
            {
                // Em diagonal: toda célula tem luz nela ou na vizinhança.
                if ((c + l) % CellsPerLamp != 0)
                {
                    continue;
                }

                Vector3 centro = new Vector3(x0 + (c + 0.5f) * celula, y, z0 + (l + 0.5f) * celula);
                bool criou = false;
                for (int i = 0; i < Direcoes.Length && !criou; i++)
                {
                    // Começa por um lado diferente em cada célula, para variar.
                    Vector3 direcao = Direcoes[(i + c + 2 * l) % Direcoes.Length];
                    if (PatioIluminacaoSetup.AcharMuro(centro, direcao, celula * 0.6f, out RaycastHit muro))
                    {
                        PatioIluminacaoSetup.CriarArandela(raiz.transform, muro.point, muro.normal, metal, globo,
                            ++luzes, LightColor, LightIntensity, LightRange);
                        criou = true;
                    }
                }

                if (!criou)
                {
                    semMuro++;
                }
            }
        }

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(labirinto.scene);
        Selection.activeGameObject = raiz;

        string relatorio = $"Labirinto iluminado: {luzes} luminárias de parede.";
        if (semMuro > 0)
        {
            relatorio += $"\n{semMuro} célula(s) ficaram sem luminária por não haver parede nelas.";
        }

        Debug.Log(relatorio + " Salve a cena (Ctrl+S).", raiz);
        EditorUtility.DisplayDialog("Labirinto", relatorio + "\n\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }
}
