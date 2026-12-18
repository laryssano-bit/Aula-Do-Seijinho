using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Menu: Bip_project/Forja/Iluminar Forja Carmesim (amarelo)
// Prende luminárias amarelas na Forja Carmesim: em volta da parede cilíndrica e
// nos dois lados de cada pilar virados para o centro da arena. São as peças do
// Pátio, com o dobro do tamanho. Sem collider: não atrapalham a luta nem o NavMesh.
// Rodar de novo recria tudo. Ctrl+Z desfaz.
public static class ForjaIluminacaoSetup
{
    private const string MenuPath = "Bip_project/Forja/Iluminar Forja Carmesim (amarelo)";
    private const string RootName = "Iluminacao_Forja";
    private const string ArenaName = "Arena_Forja";
    private const string PillarPrefix = "Pilar";
    private const string GlobeMaterialName = "Mat_Luz_Amarela";

    private const int WallLamps = 16;        // luminárias em volta da parede
    private const float LampHeight = 6f;     // altura acima do chão da arena
    private const float LampScale = 2f;      // tamanho em relação às do Pátio
    private const float LightIntensity = 18f;
    private const float LightRange = 20f;
    private const float GlobeGlow = 5f;
    private const float WallProbe = 6f;      // de quão dentro da arena procura a parede

    // O filtro vermelho da Forja (AreaAtmosphere) corta verde e azul e deixaria um
    // amarelo comum laranja. Esta cor é mais esverdeada para aparecer amarela no jogo.
    private static readonly Color LightColor = new Color(0.85f, 1f, 0.2f);

    [MenuItem(MenuPath)]
    private static void Iluminar()
    {
        GameObject arena = LabirintoSetup.Encontrar(ArenaName);
        if (arena == null || !LabirintoSetup.Medir(arena, out Bounds b))
        {
            EditorUtility.DisplayDialog("Forja Carmesim", $"Não encontrei a {ArenaName}. Abra a SampleScene.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Iluminar Forja");
        int grupo = Undo.GetCurrentGroup();
        GameObject antigo = LabirintoSetup.Encontrar(RootName);
        if (antigo != null)
        {
            Undo.DestroyObjectImmediate(antigo);
        }

        Physics.SyncTransforms();
        Scene cena = arena.scene;
        GameObject raiz = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(raiz, cena);
        Undo.RegisterCreatedObjectUndo(raiz, "Criar iluminação da Forja");

        PatioIluminacaoSetup.Materiais(out Material metal, out _);
        Material globo = PatioIluminacaoSetup.MaterialDaLuz(GlobeMaterialName, LightColor, LightColor * GlobeGlow);

        Vector3 centro = new Vector3(b.center.x, b.max.y + LampHeight, b.center.z);
        float raio = Mathf.Min(b.extents.x, b.extents.z);
        int total = 0;

        // Parede: meio passo de giro, para nenhuma cair em cima da entrada.
        for (int i = 0; i < WallLamps; i++)
        {
            Vector3 fora = Quaternion.Euler(0f, (i + 0.5f) * 360f / WallLamps, 0f) * Vector3.forward;
            Vector3 origem = centro + fora * (raio - WallProbe);
            if (PatioIluminacaoSetup.AcharMuro(origem, fora, WallProbe + 3f, out RaycastHit muro))
            {
                Criar(raiz.transform, muro, metal, globo, ++total);
            }
        }

        int naParede = total;

        // Pilares: as duas faces viradas para o centro da arena.
        foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
        {
            if (!c.name.StartsWith(PillarPrefix) || c.gameObject.scene != cena)
            {
                continue;
            }

            Vector3 paraCentro = centro - c.bounds.center;
            if (new Vector2(paraCentro.x, paraCentro.z).magnitude > raio)
            {
                continue; // pilar de outra área
            }

            Vector3 eixo = new Vector3(c.bounds.center.x, centro.y, c.bounds.center.z);
            foreach (Vector3 lado in new[]
                     {
                         new Vector3(Mathf.Sign(paraCentro.x), 0f, 0f),
                         new Vector3(0f, 0f, Mathf.Sign(paraCentro.z)),
                     })
            {
                float distancia = c.bounds.extents.magnitude + 1f;
                if (c.Raycast(new Ray(eixo + lado * distancia, -lado), out RaycastHit face, distancia))
                {
                    Criar(raiz.transform, face, metal, globo, ++total);
                }
            }
        }

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        Selection.activeGameObject = raiz;

        string relatorio = $"Forja iluminada: {total} luminárias amarelas " +
                           $"({naParede} na parede e {total - naParede} nos pilares).";
        Debug.Log(relatorio + " Salve a cena (Ctrl+S).", raiz);
        EditorUtility.DisplayDialog("Forja Carmesim", relatorio + "\n\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static void Criar(Transform pai, RaycastHit onde, Material metal, Material globo, int n)
    {
        GameObject arandela = PatioIluminacaoSetup.CriarArandela(pai, onde.point, onde.normal, metal, globo, n,
            LightColor, LightIntensity, LightRange);
        arandela.transform.localScale = Vector3.one * LampScale;
        arandela.GetComponentInChildren<Light>().gameObject.name = "Luz_Amarela";
    }
}
