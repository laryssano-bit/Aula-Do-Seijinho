using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Menu: Bip_project/Greybox/Teto e Pilares da Forja Carmesim
// Dá à Forja Carmesim um espaço próprio, mais alto que o resto da greybox:
//  1) parede cilíndrica com ForgeHeight de altura, com uma verga sobre a
//     entrada (acima do teto do corredor);
//  2) teto próprio, redondo, apoiado no topo dessa parede;
//  3) os pilares da arena (Pilar_*) esticados do chão até o teto.
// O teto do resto da greybox (Teto_Greybox) não cobre a arena.
// Também é chamado pelo menu "Paredes Altas, Greybox Fechada e Teto".
public static class ForjaTetoSetup
{
    private const string MenuPath = "Bip_project/Greybox/Teto e Pilares da Forja Carmesim";
    private const string ArenaName = "Arena_Forja";
    private const string CeilingName = "Teto_Forja";
    private const string PillarPrefix = "Pilar";
    private const float CeilingThickness = 0.4f;

    // Altura da Forja (m): o Imperador Rubro aumentado tem ~12,6 m; o resto é
    // folga para ele erguer os braços e para a
    // cinemática ter espaço.
    internal const float ForgeHeight = 20f;
    private const float DefaultGreyboxHeight = 6f;

    [MenuItem(MenuPath)]
    private static void Menu()
    {
        Scene cena = SceneManager.GetActiveScene();
        LabirintoSetup.AlturaDasParedesDoPatio(out Material material);
        float alturaGreybox = AlturaDaGreybox();

        Undo.SetCurrentGroupName("Teto e pilares da Forja");
        int grupo = Undo.GetCurrentGroup();
        var relatorio = new StringBuilder();
        if (!Aplicar(cena, alturaGreybox, material, relatorio))
        {
            EditorUtility.DisplayDialog("Forja Carmesim", relatorio.ToString(), "OK");
            return;
        }

        Physics.SyncTransforms();
        LabirintoSetup.RefazerNavMesh(cena, relatorio);
        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        Debug.Log(relatorio + "Salve a cena (Ctrl+S).");
        EditorUtility.DisplayDialog("Forja Carmesim", relatorio + "\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // Parede, teto e pilares da Forja. alturaGreybox = altura do teto do
    // corredor, onde começa a verga da entrada.
    internal static bool Aplicar(Scene cena, float alturaGreybox, Material material, StringBuilder relatorio)
    {
        GameObject arena = LabirintoSetup.Encontrar(ArenaName);
        if (arena == null || !LabirintoSetup.Medir(arena, out Bounds b))
        {
            relatorio.AppendLine($"Não encontrei a {ArenaName}: Forja não alterada.");
            return false;
        }

        float altura = Mathf.Max(ForgeHeight, alturaGreybox + 1f);
        ForjaParedeCilindricaSetup.Criar(cena, altura, material, relatorio, alturaGreybox);
        ForjaParedeCilindricaSetup.RemoverDegrausDaArena(relatorio);
        CriarTeto(cena, b, altura, material, relatorio);
        EsticarPilares(cena, b, altura, relatorio);
        return true;
    }

    // Teto redondo (disco) do tamanho da arena mais a parede.
    private static void CriarTeto(Scene cena, Bounds arena, float altura, Material material, StringBuilder relatorio)
    {
        GameObject antigo = LabirintoSetup.Encontrar(CeilingName);
        if (antigo != null)
        {
            Undo.DestroyObjectImmediate(antigo);
        }

        float raio = Mathf.Min(arena.extents.x, arena.extents.z) + LabirintoSetup.Espessura;
        GameObject teto = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        teto.name = CeilingName;
        SceneManager.MoveGameObjectToScene(teto, cena);
        teto.transform.SetParent(GreyboxFechadaSetup.GrupoDosTetos(cena), true);
        // Cilindro do Unity: 1 m de diâmetro e 2 m de altura com escala 1.
        teto.transform.localScale = new Vector3(raio * 2f, CeilingThickness * 0.5f, raio * 2f);
        teto.transform.position = new Vector3(arena.center.x, arena.max.y + altura + CeilingThickness * 0.5f, arena.center.z);

        // O collider padrão do cilindro é uma cápsula; o teto precisa ser plano.
        Object.DestroyImmediate(teto.GetComponent<Collider>());
        teto.AddComponent<MeshCollider>();

        Renderer r = teto.GetComponent<Renderer>();
        if (material != null)
        {
            r.sharedMaterial = material;
        }

        // Sem sombra: a luz continua entrando na arena.
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        Unity.AI.Navigation.NavMeshModifier semNavMesh = teto.AddComponent<Unity.AI.Navigation.NavMeshModifier>();
        semNavMesh.ignoreFromBuild = true;
        Undo.RegisterCreatedObjectUndo(teto, "Criar teto da Forja");

        relatorio.AppendLine($"Teto da Forja: redondo, raio {raio:F1} m, a {altura:F1} m do chão da arena.");
    }

    // Pilares dentro da arena: base no chão dela, topo encostado no teto.
    private static void EsticarPilares(Scene cena, Bounds arena, float altura, StringBuilder relatorio)
    {
        float raio = Mathf.Min(arena.extents.x, arena.extents.z);
        Vector2 centro = new Vector2(arena.center.x, arena.center.z);
        int esticados = 0;
        foreach (GameObject raiz in cena.GetRootGameObjects())
        {
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith(PillarPrefix) || !MedirComFilhos(t, out Bounds pb))
                {
                    continue;
                }

                // Só pilares da arena; um pilar dentro de outro pilar já é esticado pelo pai.
                bool naArena = Vector2.Distance(new Vector2(pb.center.x, pb.center.z), centro) < raio;
                bool paiTambemPilar = t.parent != null && t.parent.name.StartsWith(PillarPrefix);
                if (!naArena || paiTambemPilar || pb.size.y < 0.1f)
                {
                    continue;
                }

                float baseY = arena.max.y;
                float alturaAtual = pb.max.y - baseY;
                if (alturaAtual <= 0.1f)
                {
                    continue;
                }

                int eixo = EixoVertical(t);
                Undo.RecordObject(t, "Esticar pilar da Forja");
                Vector3 escala = t.localScale;
                escala[eixo] *= altura / alturaAtual;
                t.localScale = escala;

                // Mantém a base no chão da arena depois de esticar.
                Physics.SyncTransforms();
                if (MedirComFilhos(t, out Bounds depois))
                {
                    t.position += Vector3.up * (baseY - depois.min.y);
                }

                esticados++;
            }
        }

        relatorio.AppendLine(esticados > 0
            ? $"{esticados} pilar(es) da Forja esticado(s) até o teto ({altura:F1} m)."
            : "Nenhum pilar encontrado dentro da arena.");
    }

    private static bool MedirComFilhos(Transform t, out Bounds b)
    {
        b = default;
        bool achou = false;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
        {
            if (!achou)
            {
                b = r.bounds;
                achou = true;
            }
            else
            {
                b.Encapsulate(r.bounds);
            }
        }

        return achou;
    }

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

    // Altura das paredes da greybox (a do Pátio, ou o padrão das paredes altas).
    internal static float AlturaDaGreybox()
    {
        float patio = LabirintoSetup.AlturaDasParedesDoPatio(out _);
        return Mathf.Max(patio, DefaultGreyboxHeight);
    }
}
