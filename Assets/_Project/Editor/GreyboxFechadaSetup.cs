using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Menu: Bip_project/Greybox/Paredes Altas, Greybox Fechada e Teto
// 1) Aumenta a altura de todos os muros, paredes e pilares da greybox (nomes
//    Muro*, Parede*, Pilar*), mantendo a base no chão. Portões não mudam.
// 2) Troca as paredes invisíveis por paredes visíveis e sólidas, na mesma
//    altura, em toda borda do chão que ainda estiver aberta (Vila, corredores,
//    Pátio e labirinto). A Forja Carmesim ganha uma parede circular uniforme
//    e mais alta, com teto e pilares próprios (ForjaTetoSetup).
// 3) Teto em duas partes, no grupo "Tetos": Teto_Parte_Inicial (Vila até o
//    corredor da Forja, no topo das paredes) e Teto_Forja (próprio, mais alto).
//    Sem sombra, para o sol iluminar o chão.
// Rodar de novo recria as paredes das bordas e o teto, e não encolhe nada.
// Ctrl+Z desfaz.
public static class GreyboxFechadaSetup
{
    private const string MenuPath = "Bip_project/Greybox/Paredes Altas, Greybox Fechada e Teto";
    private const string CeilingName = "Teto_Parte_Inicial";
    private const string LegacyCeilingName = "Teto_Greybox"; // teto único de versões anteriores
    internal const string CeilingGroupName = "Tetos";
    private const string ArenaName = "Arena_Forja";
    private const float CeilingThickness = 0.3f;
    private const string EdgeWallsName = "Paredes_Bordas";
    private const string InvisibleWallsName = "Paredes_Invisiveis";
    private const string VillageInvisibleWallsName = "Paredes_Invisiveis_Vila";

    // Altura final das paredes (m). O Bip pula ~1,2 m; a câmera fica a ~3 m.
    private const float WallHeight = 6f;
    private static readonly string[] WallPrefixes = { "Muro", "Parede", "Pilar" };

    [MenuItem(MenuPath)]
    private static void Executar()
    {
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || !cena.isLoaded || LabirintoSetup.Encontrar("Chao_Vila") == null)
        {
            EditorUtility.DisplayDialog("Greybox", "Abra a cena do jogo (SampleScene) primeiro.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Paredes altas e greybox fechada");
        int grupo = Undo.GetCurrentGroup();
        var relatorio = new StringBuilder();

        // Material das paredes do Pátio (lido antes de mudar as alturas).
        LabirintoSetup.AlturaDasParedesDoPatio(out Material material);

        foreach (string nome in new[] { EdgeWallsName, InvisibleWallsName, VillageInvisibleWallsName, CeilingName, LegacyCeilingName })
        {
            GameObject antigo = LabirintoSetup.Encontrar(nome);
            if (antigo != null)
            {
                Undo.DestroyObjectImmediate(antigo);
            }
        }

        int altas = AumentarParedes(cena, WallHeight);
        relatorio.AppendLine($"{altas} muros/paredes/pilares agora com {WallHeight:F1} m de altura.");

        // Forja Carmesim: parede circular, teto próprio e pilares altos, antes do
        // fechamento das bordas (para a arena não receber paredes em degraus).
        Physics.SyncTransforms();
        ForjaTetoSetup.Aplicar(cena, WallHeight, material, relatorio);

        Physics.SyncTransforms();
        BordasSetup.FecharBordas(cena, relatorio, EdgeWallsName, WallHeight, material);
        ForjaParedeCilindricaSetup.RemoverDegrausDaArena(relatorio);

        CriarTeto(cena, WallHeight, material, relatorio);

        Physics.SyncTransforms();
        LabirintoSetup.RefazerNavMesh(cena, relatorio);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        Debug.Log(relatorio + "Salve a cena (Ctrl+S).");
        EditorUtility.DisplayDialog("Greybox", relatorio + "\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // Uma laje única cobrindo todos os chãos menos a arena da Forja (com folga
    // para as paredes das bordas), apoiada no topo das paredes do chão mais alto.
    internal static void CriarTeto(Scene cena, float alturaParedes, Material material, StringBuilder relatorio)
    {
        foreach (string nome in new[] { CeilingName, LegacyCeilingName })
        {
            GameObject antigo = LabirintoSetup.Encontrar(nome);
            if (antigo != null)
            {
                Undo.DestroyObjectImmediate(antigo);
            }
        }

        bool achou = false;
        Bounds area = default;
        float chaoMaisAlto = float.MinValue;
        foreach (GameObject raiz in cena.GetRootGameObjects())
        {
            foreach (Collider c in raiz.GetComponentsInChildren<Collider>(false))
            {
                if (!c.enabled || c.isTrigger || !EhChao(c.gameObject.name) || c.gameObject.name == ArenaName)
                {
                    continue;
                }

                if (!achou)
                {
                    area = c.bounds;
                    achou = true;
                }
                else
                {
                    area.Encapsulate(c.bounds);
                }

                chaoMaisAlto = Mathf.Max(chaoMaisAlto, c.bounds.max.y);
            }
        }

        if (!achou)
        {
            relatorio.AppendLine("Nenhum chão encontrado: teto não criado.");
            return;
        }

        float folga = LabirintoSetup.Espessura * 2f;
        area.Expand(new Vector3(folga * 2f, 0f, folga * 2f));
        CortarNaArena(ref area);
        Vector3 centro = new Vector3(area.center.x, chaoMaisAlto + alturaParedes + CeilingThickness * 0.5f, area.center.z);
        Vector3 tamanho = new Vector3(area.size.x, CeilingThickness, area.size.z);

        GameObject teto = GameObject.CreatePrimitive(PrimitiveType.Cube);
        teto.name = CeilingName;
        SceneManager.MoveGameObjectToScene(teto, cena);
        teto.transform.SetParent(GrupoDosTetos(cena), true);
        teto.transform.position = centro;
        teto.transform.localScale = tamanho;
        Renderer r = teto.GetComponent<Renderer>();
        if (material != null)
        {
            r.sharedMaterial = material;
        }

        // Sem sombra: o sol continua iluminando o chão por baixo do teto.
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        GameObjectUtility.SetStaticEditorFlags(teto, 0);
        // O NavMesh não deve assar uma ilha em cima do teto.
        Unity.AI.Navigation.NavMeshModifier semNavMesh = teto.AddComponent<Unity.AI.Navigation.NavMeshModifier>();
        semNavMesh.ignoreFromBuild = true;
        Undo.RegisterCreatedObjectUndo(teto, "Criar teto da greybox");

        relatorio.AppendLine($"Teto da parte inicial: {tamanho.x:F0} x {tamanho.z:F0} m a {centro.y - CeilingThickness * 0.5f:F1} m de altura.");
    }

    // Grupo "Tetos" na raiz da cena: Teto_Parte_Inicial e Teto_Forja ficam nele.
    internal static Transform GrupoDosTetos(Scene cena)
    {
        GameObject grupo = LabirintoSetup.Encontrar(CeilingGroupName);
        if (grupo == null)
        {
            grupo = new GameObject(CeilingGroupName);
            SceneManager.MoveGameObjectToScene(grupo, cena);
            Undo.RegisterCreatedObjectUndo(grupo, "Criar grupo dos tetos");
        }

        return grupo.transform;
    }

    // Recorta o retângulo do teto no lado voltado para a arena, para ele não
    // entrar na Forja (que tem teto próprio, mais alto).
    private static void CortarNaArena(ref Bounds area)
    {
        GameObject arena = LabirintoSetup.Encontrar(ArenaName);
        if (arena == null || !LabirintoSetup.Medir(arena, out Bounds a))
        {
            return;
        }

        bool sobrepoe = area.min.x < a.max.x && area.max.x > a.min.x && area.min.z < a.max.z && area.max.z > a.min.z;
        if (!sobrepoe)
        {
            return;
        }

        Vector3 min = area.min, max = area.max;
        Vector3 ate = a.center - area.center;
        if (Mathf.Abs(ate.z) >= Mathf.Abs(ate.x))
        {
            if (ate.z > 0f) max.z = Mathf.Min(max.z, a.min.z); else min.z = Mathf.Max(min.z, a.max.z);
        }
        else
        {
            if (ate.x > 0f) max.x = Mathf.Min(max.x, a.min.x); else min.x = Mathf.Max(min.x, a.max.x);
        }

        area.SetMinMax(min, max);
    }

    private static bool EhChao(string nome)
    {
        return nome.StartsWith("Chao") || nome == "Arena_Forja" || nome == "Praca_Circular";
    }

    // Estica no eixo vertical cada parede mais baixa que a altura pedida,
    // mantendo a base no mesmo lugar.
    private static int AumentarParedes(Scene cena, float altura)
    {
        int alteradas = 0;
        foreach (Transform t in Paredes(cena))
        {
            Renderer r = t.GetComponent<Renderer>();
            Bounds b = r.bounds;
            if (b.size.y >= altura - 0.01f)
            {
                continue;
            }

            int eixo = EixoVertical(t);
            Undo.RecordObject(t, "Aumentar parede");
            Vector3 escala = t.localScale;
            escala[eixo] *= altura / b.size.y;
            t.localScale = escala;
            t.position += Vector3.up * ((altura - b.size.y) * 0.5f);
            alteradas++;
        }

        return alteradas;
    }

    private static IEnumerable<Transform> Paredes(Scene cena)
    {
        foreach (GameObject raiz in cena.GetRootGameObjects())
        {
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            {
                if (EhParede(t))
                {
                    yield return t;
                }
            }
        }
    }

    private static bool EhParede(Transform t)
    {
        bool nomeDeParede = false;
        foreach (string prefixo in WallPrefixes)
        {
            nomeDeParede |= t.name.StartsWith(prefixo);
        }

        // Grupos (Paredes_*) não têm Renderer; portões têm a própria altura.
        return nomeDeParede &&
               t.GetComponent<Renderer>() != null &&
               t.GetComponent<Collider>() != null &&
               t.GetComponentInParent<PatioGate>(true) == null;
    }

    // Eixo local do objeto que aponta para cima no mundo.
    private static int EixoVertical(Transform t)
    {
        Vector3[] eixos = { t.right, t.up, t.forward };
        int melhor = 0;
        for (int i = 1; i < 3; i++)
        {
            if (Mathf.Abs(eixos[i].y) > Mathf.Abs(eixos[melhor].y))
            {
                melhor = i;
            }
        }

        return melhor;
    }
}
