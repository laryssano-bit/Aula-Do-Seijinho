using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using UnityEngine.SceneManagement;

// Menu: Bip_project/Greybox/Paredes do Corredor e Paredes Invisíveis
// 1) Paredes visíveis dos dois lados do Chao_Corredor (entre a Vila e o Pátio),
//    com a altura e o material das paredes do Pátio.
// 2) Paredes invisíveis (só colisão) em toda borda do greybox onde o chão
//    acaba e não há parede: mapeia o chão andável (Chao_*, Arena_Forja,
//    Praca_Circular) numa grade de 0,5 m, acha as bordas abertas e as fecha.
//    Ficam na layer Ignore Raycast: bloqueiam o Bip e os inimigos, mas não a
//    câmera nem os tiros.
// Rodar de novo recria tudo (apaga as versões anteriores). Ctrl+Z desfaz.
public static class BordasSetup
{
    private const string CorridorWallsName = "Paredes_Corredor_Vila";
    private const string InvisibleRootName = "Paredes_Invisiveis";
    private const string CorridorFloorName = "Chao_Corredor";
    private const float CelulaGrade = 0.5f;
    private const float AlturaInvisivel = 8f;
    private const float EspessuraInvisivel = 0.3f;

    [MenuItem("Bip_project/Greybox/Paredes do Corredor e Paredes Invisíveis")]
    private static void Criar()
    {
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || !cena.isLoaded)
        {
            EditorUtility.DisplayDialog("Bordas", "Abra a cena do jogo (SampleScene) primeiro.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Paredes do corredor e paredes invisíveis");
        int grupo = Undo.GetCurrentGroup();
        var relatorio = new StringBuilder();

        foreach (string nome in new[] { CorridorWallsName, InvisibleRootName })
        {
            GameObject antigo = LabirintoSetup.Encontrar(nome);
            if (antigo != null)
            {
                Undo.DestroyObjectImmediate(antigo);
            }
        }

        Physics.SyncTransforms();
        CriarParedesDoCorredor(cena, relatorio);
        Physics.SyncTransforms();
        FecharBordas(cena, relatorio, InvisibleRootName, AlturaInvisivel, null);
        Physics.SyncTransforms();
        LabirintoSetup.RefazerNavMesh(cena, relatorio);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        Debug.Log(relatorio + "Salve a cena (Ctrl+S).");
        EditorUtility.DisplayDialog("Bordas", relatorio + "\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem("Bip_project/Greybox/Paredes do Corredor e Paredes Invisíveis", true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // ---------- Vila: retângulo invisível com abertura para o corredor ----------

    private const string VillageWallsName = "Paredes_Invisiveis_Vila";

    [MenuItem("Bip_project/Greybox/Paredes Invisíveis ao Redor da Vila")]
    private static void CriarParedesDaVila()
    {
        Scene cena = SceneManager.GetActiveScene();
        GameObject vila = LabirintoSetup.Encontrar("Chao_Vila");
        if (vila == null || !LabirintoSetup.Medir(vila, out Bounds b))
        {
            EditorUtility.DisplayDialog("Vila", "Não encontrei o Chao_Vila na cena aberta. Abra a SampleScene.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Paredes invisíveis da Vila");
        int grupo = Undo.GetCurrentGroup();
        GameObject antigo = LabirintoSetup.Encontrar(VillageWallsName);
        if (antigo != null)
        {
            Undo.DestroyObjectImmediate(antigo);
        }

        GameObject raiz = new GameObject(VillageWallsName);
        SceneManager.MoveGameObjectToScene(raiz, cena);
        Undo.RegisterCreatedObjectUndo(raiz, "Criar paredes invisíveis da Vila");

        // Abertura: onde o Chao_Corredor encosta na Vila (lado mais próximo dele).
        GameObject corredor = LabirintoSetup.Encontrar(CorridorFloorName);
        Bounds bCorr = default;
        bool temCorredor = corredor != null && LabirintoSetup.Medir(corredor, out bCorr);

        float y = b.max.y + AlturaInvisivel * 0.5f - 0.5f;
        float e = EspessuraInvisivel;
        int n = 0;

        // Sul e norte (ao longo de X); leste e oeste (ao longo de Z).
        foreach (int lado in new[] { -1, 1 })
        {
            float z = lado < 0 ? b.min.z - e * 0.5f : b.max.z + e * 0.5f;
            bool aberturaAqui = temCorredor && Mathf.Abs(z - (lado < 0 ? bCorr.max.z : bCorr.min.z)) < 1.5f &&
                                bCorr.min.x > b.min.x - 0.1f && bCorr.max.x < b.max.x + 0.1f;
            if (aberturaAqui)
            {
                ParedeX(raiz.transform, b.min.x - e, bCorr.min.x, z, y, ref n);
                ParedeX(raiz.transform, bCorr.max.x, b.max.x + e, z, y, ref n);
            }
            else
            {
                ParedeX(raiz.transform, b.min.x - e, b.max.x + e, z, y, ref n);
            }

            float x = lado < 0 ? b.min.x - e * 0.5f : b.max.x + e * 0.5f;
            bool aberturaLateral = temCorredor && Mathf.Abs(x - (lado < 0 ? bCorr.max.x : bCorr.min.x)) < 1.5f &&
                                   bCorr.min.z > b.min.z - 0.1f && bCorr.max.z < b.max.z + 0.1f;
            if (aberturaLateral)
            {
                ParedeZ(raiz.transform, x, b.min.z - e, bCorr.min.z, y, ref n);
                ParedeZ(raiz.transform, x, bCorr.max.z, b.max.z + e, y, ref n);
            }
            else
            {
                ParedeZ(raiz.transform, x, b.min.z - e, b.max.z + e, y, ref n);
            }
        }

        Physics.SyncTransforms();
        var relatorio = new StringBuilder();
        relatorio.AppendLine($"Vila ({b.size.x:F0} x {b.size.z:F0} m) cercada por {n} paredes invisíveis de {AlturaInvisivel} m" +
                             (temCorredor ? ", com abertura para o corredor." : " (Chao_Corredor não encontrado: sem abertura)."));
        LabirintoSetup.RefazerNavMesh(cena, relatorio);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        Selection.activeGameObject = raiz;
        Debug.Log(relatorio + "Salve a cena (Ctrl+S).", raiz);
        EditorUtility.DisplayDialog("Vila", relatorio + "\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem("Bip_project/Greybox/Paredes Invisíveis ao Redor da Vila", true)]
    private static bool ValidarVila()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static void ParedeX(Transform pai, float x0, float x1, float z, float y, ref int n)
    {
        if (x1 - x0 < 0.05f) return;
        ParedeInvisivel(pai, new Vector3((x0 + x1) * 0.5f, y, z), new Vector3(x1 - x0, AlturaInvisivel + 1f, EspessuraInvisivel), ref n);
    }

    private static void ParedeZ(Transform pai, float x, float z0, float z1, float y, ref int n)
    {
        if (z1 - z0 < 0.05f) return;
        ParedeInvisivel(pai, new Vector3(x, y, (z0 + z1) * 0.5f), new Vector3(EspessuraInvisivel, AlturaInvisivel + 1f, z1 - z0), ref n);
    }

    private static void ParedeInvisivel(Transform pai, Vector3 centro, Vector3 tamanho, ref int n)
    {
        n++;
        GameObject parede = new GameObject($"Invisivel_Vila_{n:00}");
        parede.layer = 2; // Ignore Raycast: não atrapalha câmera nem tiros
        parede.transform.SetParent(pai, false);
        parede.transform.position = centro;
        parede.AddComponent<BoxCollider>().size = tamanho;
        NavMeshModifier mod = parede.AddComponent<NavMeshModifier>();
        mod.overrideArea = true;
        mod.area = NavMesh.GetAreaFromName("Not Walkable");
        Undo.RegisterCreatedObjectUndo(parede, "Parede invisível da Vila");
    }

    // ---------- 1) Paredes do corredor Vila -> Pátio ----------

    private static void CriarParedesDoCorredor(Scene cena, StringBuilder relatorio)
    {
        GameObject chao = LabirintoSetup.Encontrar(CorridorFloorName);
        if (chao == null || !LabirintoSetup.Medir(chao, out Bounds b))
        {
            relatorio.AppendLine($"Não encontrei o {CorridorFloorName}: paredes do corredor não criadas.");
            return;
        }

        float altura = LabirintoSetup.AlturaDasParedesDoPatio(out Material material);
        float esp = LabirintoSetup.Espessura;
        GameObject raiz = new GameObject(CorridorWallsName);
        SceneManager.MoveGameObjectToScene(raiz, cena);
        Undo.RegisterCreatedObjectUndo(raiz, "Criar paredes do corredor");

        // O corredor é comprido em Z (Vila ao sul, Pátio ao norte).
        bool aoLongoDeZ = b.size.z >= b.size.x;
        float comprimento = aoLongoDeZ ? b.size.z : b.size.x;
        float y = b.max.y + altura * 0.5f;
        foreach (float lado in new[] { -1f, 1f })
        {
            Vector3 pos = aoLongoDeZ
                ? new Vector3(b.center.x + lado * (b.extents.x + esp * 0.5f), y, b.center.z)
                : new Vector3(b.center.x, y, b.center.z + lado * (b.extents.z + esp * 0.5f));
            Vector3 tam = aoLongoDeZ
                ? new Vector3(esp, altura, comprimento)
                : new Vector3(comprimento, altura, esp);
            LabirintoSetup.Cubo(lado < 0f ? "Parede_Corredor_A" : "Parede_Corredor_B", raiz.transform, pos, tam, material, true);
        }

        relatorio.AppendLine($"Paredes do corredor Vila -> Pátio: 2 paredes de {comprimento:F0} m e {altura:F2} m de altura.");
    }

    // ---------- 2) Paredes invisíveis nas bordas abertas ----------

    private static bool EhChao(Collider c)
    {
        string n = c.gameObject.name;
        return n.StartsWith("Chao") || n == "Arena_Forja" || n == "Praca_Circular";
    }

    // Já tem parede (ou algo sólido do cenário) nesta borda?
    private static bool TemParede(Vector3 centro, Vector3 meiaExtensao)
    {
        foreach (Collider c in Physics.OverlapBox(centro, meiaExtensao, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
        {
            // Portões não contam como parede: abertos, a grade some e deixaria um buraco.
            if (EhChao(c) || c.name == "Piso_Seguranca" || c is CharacterController ||
                c.GetComponentInParent<PatioGate>() != null ||
                (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) ||
                c.GetComponentInParent<Health>() != null)
            {
                continue;
            }

            return true;
        }

        return false;
    }

    // Fecha toda borda aberta do chão andável. material == null: paredes invisíveis
    // (só colisão, layer Ignore Raycast); com material: paredes visíveis e sólidas.
    internal static void FecharBordas(Scene cena, StringBuilder relatorio, string nomeRaiz, float altura, Material material)
    {
        var chaos = new List<Collider>();
        foreach (GameObject r in cena.GetRootGameObjects())
        {
            foreach (Collider c in r.GetComponentsInChildren<Collider>(false))
            {
                if (c.enabled && !c.isTrigger && EhChao(c))
                {
                    chaos.Add(c);
                }
            }
        }

        if (chaos.Count == 0)
        {
            relatorio.AppendLine("Nenhum chão (Chao_*, Arena_Forja) encontrado: paredes invisíveis não criadas.");
            return;
        }

        Bounds area = chaos[0].bounds;
        foreach (Collider c in chaos)
        {
            area.Encapsulate(c.bounds);
        }

        area.Expand(new Vector3(2f, 0f, 2f));
        int nx = Mathf.CeilToInt(area.size.x / CelulaGrade);
        int nz = Mathf.CeilToInt(area.size.z / CelulaGrade);
        var chao = new bool[nx, nz];
        var alturaChao = new float[nx, nz];
        var conjunto = new HashSet<Collider>(chaos);
        float topo = area.max.y + 10f;

        for (int i = 0; i < nx; i++)
        {
            for (int j = 0; j < nz; j++)
            {
                Vector3 origem = new Vector3(area.min.x + (i + 0.5f) * CelulaGrade, topo, area.min.z + (j + 0.5f) * CelulaGrade);
                foreach (RaycastHit h in Physics.RaycastAll(origem, Vector3.down, area.size.y + 30f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (conjunto.Contains(h.collider) && (!chao[i, j] || h.point.y > alturaChao[i, j]))
                    {
                        chao[i, j] = true;
                        alturaChao[i, j] = h.point.y;
                    }
                }
            }
        }

        GameObject raiz = new GameObject(nomeRaiz);
        SceneManager.MoveGameObjectToScene(raiz, cena);
        Undo.RegisterCreatedObjectUndo(raiz, "Criar paredes das bordas");

        int segmentos = 0;
        float metros = 0f;
        // 4 direções de borda: +X, -X, +Z, -Z. Bordas da mesma linha viram uma parede só.
        Vector2Int[] dirs = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
        foreach (Vector2Int d in dirs)
        {
            bool bordaEmX = d.x != 0; // a borda é uma linha ao longo de Z
            int linhas = bordaEmX ? nx : nz;
            int passos = bordaEmX ? nz : nx;
            for (int a = 0; a < linhas; a++)
            {
                int inicio = -1;
                float base_ = float.MaxValue;
                for (int s = 0; s <= passos; s++)
                {
                    bool aberta = false;
                    float y = 0f;
                    if (s < passos)
                    {
                        int i = bordaEmX ? a : s;
                        int j = bordaEmX ? s : a;
                        int vi = i + d.x, vj = j + d.y;
                        bool vizinhoChao = vi >= 0 && vi < nx && vj >= 0 && vj < nz && chao[vi, vj];
                        if (chao[i, j] && !vizinhoChao)
                        {
                            y = alturaChao[i, j];
                            Vector3 c = CentroDaBorda(area, i, j, d, y + 1.2f);
                            Vector3 meia = bordaEmX
                                ? new Vector3(0.35f, 0.8f, CelulaGrade * 0.4f)
                                : new Vector3(CelulaGrade * 0.4f, 0.8f, 0.35f);
                            aberta = !TemParede(c, meia);
                        }
                    }

                    if (aberta)
                    {
                        if (inicio < 0)
                        {
                            inicio = s;
                            base_ = y;
                        }
                        else
                        {
                            base_ = Mathf.Min(base_, y);
                        }
                    }
                    else if (inicio >= 0)
                    {
                        CriarSegmento(raiz.transform, area, a, inicio, s - 1, d, base_, altura, material, ref segmentos, ref metros);
                        inicio = -1;
                        base_ = float.MaxValue;
                    }
                }
            }
        }

        relatorio.AppendLine($"Paredes {(material == null ? "invisíveis" : "visíveis")} nas bordas: {segmentos} trecho(s), {metros:F0} m de borda aberta fechada " +
                             $"({chaos.Count} chão(s) mapeado(s), altura {altura:F1} m).");
    }

    private static Vector3 CentroDaBorda(Bounds area, int i, int j, Vector2Int d, float y)
    {
        float x = area.min.x + (i + 0.5f) * CelulaGrade + d.x * CelulaGrade * 0.5f;
        float z = area.min.z + (j + 0.5f) * CelulaGrade + d.y * CelulaGrade * 0.5f;
        return new Vector3(x, y, z);
    }

    private static void CriarSegmento(Transform pai, Bounds area, int linha, int de, int ate, Vector2Int d,
        float baseY, float altura, Material material, ref int segmentos, ref float metros)
    {
        bool bordaEmX = d.x != 0;
        int i0 = bordaEmX ? linha : de, j0 = bordaEmX ? de : linha;
        int i1 = bordaEmX ? linha : ate, j1 = bordaEmX ? ate : linha;
        Vector3 a = CentroDaBorda(area, i0, j0, d, 0f);
        Vector3 b = CentroDaBorda(area, i1, j1, d, 0f);
        float comprimento = (ate - de + 1) * CelulaGrade;

        // Um pouco para fora do chão, para não roubar área andável.
        bool visivel = material != null;
        float espessura = visivel ? LabirintoSetup.Espessura : EspessuraInvisivel;
        Vector3 fora = new Vector3(d.x, 0f, d.y) * (espessura * 0.5f);
        Vector3 centro = (a + b) * 0.5f + fora;

        if (visivel)
        {
            // Parede sólida com o material das paredes do Pátio, base no chão.
            centro.y = baseY + altura * 0.5f;
            Vector3 tamanho = bordaEmX
                ? new Vector3(espessura, altura, comprimento + espessura)
                : new Vector3(comprimento + espessura, altura, espessura);
            LabirintoSetup.Cubo($"Borda_{segmentos + 1:000}", pai, centro, tamanho, material, true);
            segmentos++;
            metros += comprimento;
            return;
        }

        centro.y = baseY + altura * 0.5f - 0.5f;

        GameObject parede = new GameObject($"Invisivel_{segmentos + 1:000}");
        parede.layer = 2; // Ignore Raycast: não atrapalha câmera nem tiros
        parede.transform.SetParent(pai, false);
        parede.transform.position = centro;
        BoxCollider box = parede.AddComponent<BoxCollider>();
        box.size = bordaEmX
            ? new Vector3(EspessuraInvisivel, altura + 1f, comprimento)
            : new Vector3(comprimento, altura + 1f, EspessuraInvisivel);
        NavMeshModifier mod = parede.AddComponent<NavMeshModifier>();
        mod.overrideArea = true;
        mod.area = NavMesh.GetAreaFromName("Not Walkable");
        Undo.RegisterCreatedObjectUndo(parede, "Parede invisível");

        segmentos++;
        metros += comprimento;
    }
}
