using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Aplica no labirinto da Forja Carmesim as mesmas texturas do Pátio das
// Sentinelas: o material do Chao_Patio no chão e o das paredes do Pátio
// (Muro_Oeste...) nas paredes e cantos.
// Para a textura não esticar, cria cópias dos materiais (Mat_Labirinto_Chao e
// Mat_Labirinto_Parede) com a repetição (tiling) ajustada ao tamanho das peças
// do labirinto, mantendo a mesma escala de textura que ela tem no Pátio.
// Menu: Bip_project/Labirinto/Aplicar Texturas do Pátio no Labirinto
// (também roda sozinho ao criar/sortear o labirinto).
public static class LabirintoTexturaSetup
{
    private const string Pasta = "Assets/_Project/Art/Labirinto";
    private const string MatChao = Pasta + "/Mat_Labirinto_Chao.mat";
    private const string MatParede = Pasta + "/Mat_Labirinto_Parede.mat";
    private static readonly string[] MurosDoPatio = { "Muro_Oeste", "Muro_Leste", "Muro_Sul", "Muro_Norte_Oeste", "Muro_Norte_Leste" };

    [MenuItem("Bip_project/Labirinto/Aplicar Texturas do Pátio no Labirinto")]
    private static void AplicarPeloMenu()
    {
        GameObject labirinto = LabirintoSetup.Encontrar(LabirintoSetup.MazeName);
        if (labirinto == null)
        {
            EditorUtility.DisplayDialog("Labirinto", "Não encontrei o Labirinto_Forja na cena aberta.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Texturas do Pátio no labirinto");
        string resumo = Aplicar(labirinto.transform);
        EditorSceneManager.MarkSceneDirty(labirinto.scene);
        Debug.Log(resumo + "\nSalve a cena (Ctrl+S).", labirinto);
        EditorUtility.DisplayDialog("Labirinto", resumo + "\n\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem("Bip_project/Labirinto/Aplicar Texturas do Pátio no Labirinto", true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // Devolve um resumo do que foi feito.
    public static string Aplicar(Transform labirinto)
    {
        GameObject chaoPatio = LabirintoSetup.Encontrar("Chao_Patio");
        GameObject muro = null;
        foreach (string nome in MurosDoPatio)
        {
            muro = LabirintoSetup.Encontrar(nome);
            if (muro != null && muro.GetComponent<Renderer>() != null)
            {
                break;
            }
        }

        Renderer rChao = chaoPatio != null ? chaoPatio.GetComponent<Renderer>() : null;
        Renderer rMuro = muro != null ? muro.GetComponent<Renderer>() : null;
        if (rChao == null || rMuro == null || rChao.sharedMaterial == null || rMuro.sharedMaterial == null)
        {
            return "Não encontrei o Chao_Patio e as paredes do Pátio (com material) na cena.";
        }

        // Densidade da textura no Pátio (repetições por metro).
        Vector2 densChao = Densidade(rChao, chaoPatio.transform, true);
        Vector2 densMuro = Densidade(rMuro, muro.transform, false);

        Material chao = CopiaDoMaterial(rChao.sharedMaterial, MatChao);
        Material parede = CopiaDoMaterial(rMuro.sharedMaterial, MatParede);

        // Peças do labirinto: paredes têm Celula x altura; chão é um bloco grande.
        Transform luzes = labirinto.Find(LabirintoIluminacaoSetup.RootName);
        int paredes = 0;
        bool temChao = false;
        foreach (Renderer r in labirinto.GetComponentsInChildren<Renderer>(true))
        {
            if (r.GetComponentInParent<PatioGate>(true) != null || r.GetComponentInParent<MazeKey>(true) != null)
            {
                continue; // portão e chave mantêm o visual próprio
            }

            if (luzes != null && r.transform.IsChildOf(luzes))
            {
                continue; // luminárias também
            }

            Undo.RecordObject(r, "Textura do Pátio");
            if (r.gameObject.name.StartsWith("Chao"))
            {
                r.sharedMaterial = chao;
                Vector3 s = r.transform.lossyScale;
                Escala(chao, new Vector2(s.x * densChao.x, s.z * densChao.y));
                temChao = true;
            }
            else
            {
                r.sharedMaterial = parede;
                paredes++;
            }
        }

        // Paredes do labirinto: comprimento = célula, altura = a do muro do Pátio.
        float altura = rMuro.bounds.size.y;
        Escala(parede, new Vector2(LabirintoSetup.Celula * densMuro.x, altura * densMuro.y));

        AssetDatabase.SaveAssets();
        return $"Texturas do Pátio aplicadas no labirinto: chão {(temChao ? "OK" : "não encontrado")} " +
               $"('{rChao.sharedMaterial.name}'), {paredes} paredes/cantos ('{rMuro.sharedMaterial.name}'), " +
               "com a mesma escala de textura do Pátio.";
    }

    // Repetições por metro: tiling do material dividido pelo tamanho da face
    // onde a textura aparece (chão: X e Z; muro: comprimento e altura).
    private static Vector2 Densidade(Renderer r, Transform t, bool ehChao)
    {
        Vector2 tiling = Tiling(r.sharedMaterial);
        Vector3 s = t.lossyScale;
        float a = ehChao ? Mathf.Abs(s.x) : Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
        float b = ehChao ? Mathf.Abs(s.z) : Mathf.Abs(s.y);
        return new Vector2(tiling.x / Mathf.Max(0.01f, a), tiling.y / Mathf.Max(0.01f, b));
    }

    private static Vector2 Tiling(Material m)
    {
        if (m.HasProperty("_BaseMap"))
        {
            return m.GetTextureScale("_BaseMap");
        }

        return m.HasProperty("_MainTex") ? m.GetTextureScale("_MainTex") : Vector2.one;
    }

    private static void Escala(Material m, Vector2 tiling)
    {
        if (m.HasProperty("_BaseMap"))
        {
            m.SetTextureScale("_BaseMap", tiling);
        }

        if (m.HasProperty("_MainTex"))
        {
            m.SetTextureScale("_MainTex", tiling);
        }

        EditorUtility.SetDirty(m);
    }

    // Cópia em asset (atualizada a cada execução) do material do Pátio.
    private static Material CopiaDoMaterial(Material origem, string caminho)
    {
        if (!AssetDatabase.IsValidFolder(Pasta))
        {
            AssetDatabase.CreateFolder("Assets/_Project/Art", "Labirinto");
        }

        Material copia = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (copia == null)
        {
            copia = new Material(origem);
            AssetDatabase.CreateAsset(copia, caminho);
        }
        else
        {
            copia.shader = origem.shader;
            copia.CopyPropertiesFromMaterial(origem);
            EditorUtility.SetDirty(copia);
        }

        return copia;
    }
}
