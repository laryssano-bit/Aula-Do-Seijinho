using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Menu: Bip_project/Pátio/Iluminar Pátio das Sentinelas
// Põe luminárias de parede (arandelas) com luz âmbar-avermelhada ao longo dos
// muros do Pátio das Sentinelas (Chao_Patio). Elas ficam presas nas paredes,
// a ~3 m de altura, então não ocupam o chão nem atrapalham a patrulha das
// Sentinelas (o NavMesh não muda). Os trechos dos portões ficam livres.
// Rodar de novo recria tudo. Ctrl+Z desfaz.
// As peças também são usadas por LabirintoIluminacaoSetup e ForjaIluminacaoSetup.
public static class PatioIluminacaoSetup
{
    private const string MenuPath = "Bip_project/Pátio/Iluminar Pátio das Sentinelas";
    private const string RootName = "Iluminacao_Patio";
    private const string PatioFloorName = "Chao_Patio";
    private const string ArtFolder = "Assets/_Project/Art/Patio";
    private const string GlobeMaterialName = "Mat_Luz_Ambar";
    private const string MetalMaterialPath = "Assets/_Project/Art/Vila/Mat_Poste_Metal.mat";

    private const float LampSpacing = 9f;      // distância entre luminárias ao longo do muro
    private const float LampHeight = 3.2f;     // altura da luminária acima do chão
    private const float WallSearchInset = 2f;  // de quão dentro do pátio procura o muro
    private const float WallSearchDistance = 6f;
    private const float GateClearance = 3.5f;  // distância mínima dos portões
    private const float LampOffset = 0.55f;    // distância da luz até a parede

    private const float LightIntensity = 4f;
    private const float LightRange = 11f;
    private const float GlobeGlow = 4f;
    private static readonly Color LampColor = new Color(1f, 0.5f, 0.3f);

    [MenuItem(MenuPath)]
    private static void IluminarPeloMenu()
    {
        string relatorio = Iluminar();
        EditorUtility.DisplayDialog("Pátio", relatorio != null
            ? relatorio + "\n\nSalve a cena (Ctrl+S)."
            : "Não encontrei o Chao_Patio. Abra a SampleScene.", "OK");
    }

    // Devolve o relatório, ou null se não houver Pátio. Também usado por PatioTamanhoSetup.
    internal static string Iluminar()
    {
        Scene cena = SceneManager.GetActiveScene();
        GameObject chao = LabirintoSetup.Encontrar(PatioFloorName);
        if (chao == null || !LabirintoSetup.Medir(chao, out Bounds patio))
        {
            return null;
        }

        Undo.SetCurrentGroupName("Iluminar Pátio");
        int grupo = Undo.GetCurrentGroup();
        GameObject antigo = LabirintoSetup.Encontrar(RootName);
        if (antigo != null)
        {
            Undo.DestroyObjectImmediate(antigo);
        }

        Physics.SyncTransforms();
        GameObject raiz = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(raiz, cena);
        Undo.RegisterCreatedObjectUndo(raiz, "Criar iluminação do Pátio");

        Materiais(out Material metal, out Material globo);

        var portoes = new List<Vector3>();
        foreach (PatioGate g in Object.FindObjectsByType<PatioGate>(FindObjectsInactive.Include))
        {
            portoes.Add(g.transform.position);
        }

        float chaoY = patio.max.y;
        float y = chaoY + LampHeight;
        int luzes = 0, semMuro = 0;

        // Percorre os 4 lados do pátio; em cada ponto procura o muro para fora.
        float x0 = patio.min.x + WallSearchInset, x1 = patio.max.x - WallSearchInset;
        float z0 = patio.min.z + WallSearchInset, z1 = patio.max.z - WallSearchInset;
        var lados = new[]
        {
            (a: new Vector3(x0, y, z0), b: new Vector3(x1, y, z0), fora: Vector3.back),
            (a: new Vector3(x1, y, z0), b: new Vector3(x1, y, z1), fora: Vector3.right),
            (a: new Vector3(x1, y, z1), b: new Vector3(x0, y, z1), fora: Vector3.forward),
            (a: new Vector3(x0, y, z1), b: new Vector3(x0, y, z0), fora: Vector3.left),
        };

        foreach (var lado in lados)
        {
            float comprimento = Vector3.Distance(lado.a, lado.b);
            int quantas = Mathf.Max(1, Mathf.RoundToInt(comprimento / LampSpacing));
            for (int i = 0; i < quantas; i++)
            {
                // Centradas em cada trecho, para não cair nos cantos.
                Vector3 p = Vector3.Lerp(lado.a, lado.b, (i + 0.5f) / quantas);
                if (PertoDeUmPortao(p, portoes))
                {
                    continue;
                }

                if (!AcharMuro(p, lado.fora, WallSearchDistance, out RaycastHit hit))
                {
                    semMuro++;
                    continue;
                }

                CriarArandela(raiz.transform, hit.point, hit.normal, metal, globo, ++luzes,
                    LampColor, LightIntensity, LightRange);
            }
        }

        // Uma em cada pilar, virada para o meio do pátio (que os muros não alcançam).
        int nosPilares = 0;
        GameObject pilares = LabirintoSetup.Encontrar(PatioTamanhoSetup.PillarsRootName);
        if (pilares != null)
        {
            foreach (Transform pilar in pilares.transform)
            {
                Vector3 paraOMeio = pilar.position.x > patio.center.x ? Vector3.left : Vector3.right;
                Vector3 origem = new Vector3(pilar.position.x, y, pilar.position.z) + paraOMeio * WallSearchInset;
                if (AcharMuro(origem, -paraOMeio, WallSearchInset, out RaycastHit hit))
                {
                    CriarArandela(raiz.transform, hit.point, hit.normal, metal, globo, ++luzes,
                        LampColor, LightIntensity, LightRange);
                    nosPilares++;
                }
            }
        }

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        Selection.activeGameObject = raiz;

        string relatorio = $"Pátio iluminado: {luzes} luminárias ({nosPilares} nos pilares).";
        if (semMuro > 0)
        {
            relatorio += $"\n{semMuro} ponto(s) ficaram sem luminária por não haver muro ali.";
        }

        Debug.Log(relatorio + " Salve a cena (Ctrl+S).", raiz);
        return relatorio;
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static bool PertoDeUmPortao(Vector3 p, List<Vector3> portoes)
    {
        foreach (Vector3 g in portoes)
        {
            Vector2 d = new Vector2(p.x - g.x, p.z - g.z);
            if (d.magnitude < GateClearance)
            {
                return true;
            }
        }

        return false;
    }

    // Primeiro muro sólido e visível na direção dada (paredes invisíveis e portões não contam).
    internal static bool AcharMuro(Vector3 origem, Vector3 direcao, float alcance, out RaycastHit muro)
    {
        RaycastHit[] hits = Physics.RaycastAll(origem, direcao, alcance, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (h1, h2) => h1.distance.CompareTo(h2.distance));
        foreach (RaycastHit h in hits)
        {
            bool invisivel = h.collider.gameObject.layer == 2 || h.collider.GetComponent<Renderer>() == null;
            if (invisivel || h.collider.GetComponentInParent<PatioGate>() != null)
            {
                continue;
            }

            muro = h;
            return true;
        }

        muro = default;
        return false;
    }

    // Metal e globo aceso das luminárias.
    internal static void Materiais(out Material metal, out Material globo)
    {
        metal = AssetDatabase.LoadAssetAtPath<Material>(MetalMaterialPath);
        if (metal == null)
        {
            metal = MaterialDaLuz("Mat_Arandela_Metal", new Color(0.1f, 0.1f, 0.11f), Color.black);
        }

        globo = MaterialDaLuz(GlobeMaterialName, new Color(0.9f, 0.45f, 0.3f), LampColor * GlobeGlow);
    }

    internal static GameObject CriarArandela(Transform pai, Vector3 naParede, Vector3 normal, Material metal, Material globo, int n,
        Color cor, float intensidade, float alcance)
    {
        normal.y = 0f;
        normal.Normalize();

        GameObject arandela = new GameObject($"Arandela_{n:00}");
        arandela.transform.SetParent(pai, false);
        arandela.transform.position = naParede;
        arandela.transform.rotation = Quaternion.LookRotation(normal); // +Z aponta para dentro do pátio
        Undo.RegisterCreatedObjectUndo(arandela, "Criar arandela");

        Transform t = arandela.transform;
        VilaDecoracaoSetup.Peca(PrimitiveType.Cube, "Placa", t, new Vector3(0f, 0f, 0.04f), new Vector3(0.4f, 0.6f, 0.08f), metal, false);
        VilaDecoracaoSetup.Peca(PrimitiveType.Cube, "Braco", t, new Vector3(0f, 0f, 0.25f), new Vector3(0.08f, 0.08f, 0.4f), metal, false);
        VilaDecoracaoSetup.Peca(PrimitiveType.Cube, "Tampa", t, new Vector3(0f, 0.2f, LampOffset), new Vector3(0.34f, 0.06f, 0.34f), metal, false);
        VilaDecoracaoSetup.Peca(PrimitiveType.Sphere, "Globo", t, new Vector3(0f, 0f, LampOffset), Vector3.one * 0.3f, globo, false);

        GameObject luzObj = new GameObject("Luz_Ambar");
        luzObj.transform.SetParent(t, false);
        luzObj.transform.localPosition = new Vector3(0f, -0.05f, LampOffset + 0.1f);
        Light luz = luzObj.AddComponent<Light>();
        luz.type = LightType.Point;
        luz.color = cor;
        luz.intensity = intensidade;
        luz.range = alcance;
        luz.shadows = LightShadows.None; // barata e suave
        return arandela;
    }

    // Cria (ou atualiza o brilho de) um material URP Lit em Art/Patio.
    internal static Material MaterialDaLuz(string nome, Color cor, Color emissao)
    {
        if (!AssetDatabase.IsValidFolder(ArtFolder))
        {
            AssetDatabase.CreateFolder("Assets/_Project/Art", "Patio");
        }

        string caminho = $"{ArtFolder}/{nome}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        bool novo = mat == null;
        if (novo)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader) { color = cor };
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.45f);
        }

        if (emissao.maxColorComponent > 0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissao);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
        }

        if (novo)
        {
            AssetDatabase.CreateAsset(mat, caminho);
        }

        return mat;
    }
}
