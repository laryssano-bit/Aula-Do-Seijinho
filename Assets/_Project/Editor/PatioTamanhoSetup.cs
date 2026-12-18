using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Menu: Bip_project/Pátio/Aumentar Pátio e Criar Pilares
// 1) Alarga o Pátio das Sentinelas para 80 m (era 50), para os dois lados. O
//    comprimento não muda: ao norte ficam o portão, o labirinto e a Forja.
// 2) Leva junto muros, caixas, rotas e Sentinelas, e recua as paredes de borda
//    que ficariam atravessadas no pátio. A textura não estica.
// 3) Cria 10 pilares do chão ao teto, que tapam a visão das Sentinelas.
// 4) Refaz o NavMesh, as luminárias do pátio e, se já existirem, os robôs.
// Rodar de novo não aumenta mais; só recria os pilares. Ctrl+Z desfaz.
public static class PatioTamanhoSetup
{
    private const string MenuPath = "Bip_project/Pátio/Aumentar Pátio e Criar Pilares";
    internal const string PillarsRootName = "Patio_Pilares";
    private const string FloorName = "Chao_Patio";
    private const string ArtFolder = "Assets/_Project/Art/Patio";

    private const float TargetWidth = 80f;
    private const float ShaftWidth = 1.6f;
    private const float BaseWidth = 2.2f;
    private const float BaseHeight = 0.45f;
    private const float SafetyMargin = 5f;    // sobra do Piso_Seguranca além dos muros
    private const float RouteClearance = 2f;  // distância mínima entre pilar e patrulha

    private static readonly string[] SideWalls = { "Muro_Oeste", "Muro_Leste" };
    private static readonly string[] LongWalls = { "Muro_Norte_Oeste", "Muro_Norte_Leste", "Muro_Sul_Oeste", "Muro_Sul_Leste" };
    private static readonly string[] BorderRoots = { "Paredes_Bordas", "Paredes_Invisiveis" };

    // Pilares de um lado (X a partir do meio, Z a partir do meio); o outro lado é espelhado.
    private static readonly Vector2[] PillarSpots =
    {
        new Vector2(10.5f, -10.5f), new Vector2(22f, -10.5f), new Vector2(17f, 0f),
        new Vector2(33f, -6f), new Vector2(33f, 6f),
    };

    [MenuItem(MenuPath)]
    private static void Aumentar()
    {
        GameObject chao = LabirintoSetup.Encontrar(FloorName);
        if (chao == null || !LabirintoSetup.Medir(chao, out Bounds antes))
        {
            EditorUtility.DisplayDialog("Pátio", "Não encontrei o Chao_Patio. Abra a SampleScene.", "OK");
            return;
        }

        Scene cena = chao.scene;
        Undo.IncrementCurrentGroup();
        int grupo = Undo.GetCurrentGroup();
        var relatorio = new StringBuilder();

        float fator = TargetWidth / antes.size.x;
        if (fator > 1.001f)
        {
            Alargar(chao, antes, fator, relatorio);
        }
        else
        {
            relatorio.AppendLine($"O Pátio já tem {antes.size.x:F0} m de largura; não aumentei.");
        }

        Physics.SyncTransforms();
        LabirintoSetup.Medir(chao, out Bounds patio);
        CriarPilares(cena, patio, relatorio);
        Physics.SyncTransforms();
        ConferirTeto(patio, relatorio);
        LabirintoSetup.RefazerNavMesh(cena, relatorio);

        relatorio.AppendLine(PatioIluminacaoSetup.Iluminar());
        if (LabirintoSetup.Encontrar(RobosSetup.RootName) != null)
        {
            relatorio.AppendLine(RobosSetup.Espalhar());
        }
        else
        {
            relatorio.AppendLine("Robôs ainda não estão na cena: rode Cenário > Espalhar Robôs Desativados.");
        }

        Undo.SetCurrentGroupName("Aumentar Pátio e criar pilares");
        Undo.CollapseUndoOperations(grupo);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(cena);
        Debug.Log(relatorio + "Salve a cena (Ctrl+S).", chao);
        EditorUtility.DisplayDialog("Pátio", relatorio + "\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // ---------- Tamanho ----------

    private static void Alargar(GameObject chao, Bounds antes, float fator, StringBuilder relatorio)
    {
        float meio = antes.center.x;
        float metade = TargetWidth * 0.5f;

        EsticarX(chao, meio - metade, meio + metade, "Mat_Patio_Chao");

        // Laterais: só mudam de lugar, encostadas na borda nova.
        foreach (string nome in SideWalls)
        {
            GameObject muro = LabirintoSetup.Encontrar(nome);
            if (muro == null || !LabirintoSetup.Medir(muro, out Bounds b))
            {
                relatorio.AppendLine($"ATENÇÃO: não encontrei {nome}.");
                continue;
            }

            float lado = Mathf.Sign(b.center.x - meio);
            MoverX(muro.transform, meio + lado * (metade - b.extents.x));
        }

        // Norte e sul: a ponta do portão fica parada e a outra vai até a borda nova.
        foreach (string nome in LongWalls)
        {
            GameObject muro = LabirintoSetup.Encontrar(nome);
            if (muro == null || !LabirintoSetup.Medir(muro, out Bounds b))
            {
                relatorio.AppendLine($"ATENÇÃO: não encontrei {nome}.");
                continue;
            }

            bool leste = b.center.x > meio;
            EsticarX(muro, leste ? b.min.x : meio - metade, leste ? meio + metade : b.max.x, "Mat_Patio_Muro_Longo");
        }

        // Caixas, rotas e Sentinelas se espalham na mesma proporção, mantendo as folgas.
        var mover = new HashSet<Transform>();
        foreach (Transform t in chao.transform.parent != null ? chao.transform.parent : chao.transform)
        {
            if (t.name.StartsWith("Caixa_"))
            {
                mover.Add(t);
            }
        }

        int caixas = mover.Count, guardas = 0;
        foreach (GuardAI guarda in Object.FindObjectsByType<GuardAI>(FindObjectsInactive.Include))
        {
            if (!DentroXZ(guarda.transform.position, antes))
            {
                continue;
            }

            guardas++;
            mover.Add(guarda.transform);
            if (guarda.patrolRoute != null)
            {
                foreach (Transform ponto in guarda.patrolRoute)
                {
                    mover.Add(ponto);
                }
            }
        }

        // Guarda as posições antes, para o caso de um ser filho do outro.
        var destinos = new List<(Transform t, float x)>();
        foreach (Transform t in mover)
        {
            destinos.Add((t, meio + (t.position.x - meio) * fator));
        }

        foreach ((Transform t, float x) in destinos)
        {
            MoverX(t, x);
        }

        int recuadas = RecuarBordas(meio - metade, meio + metade, antes);

        // Piso invisível que segura quem cair.
        GameObject piso = LabirintoSetup.Encontrar("Piso_Seguranca");
        if (piso != null && LabirintoSetup.Medir(piso, out Bounds bPiso))
        {
            EsticarX(piso, Mathf.Min(bPiso.min.x, meio - metade - SafetyMargin),
                Mathf.Max(bPiso.max.x, meio + metade + SafetyMargin), null);
        }

        relatorio.AppendLine($"Pátio alargado de {antes.size.x:F0} para {TargetWidth:F0} m ({antes.size.z:F0} m de comprimento).");
        relatorio.AppendLine($"Espalhados: {caixas} caixas e {guardas} Sentinelas com suas rotas. Paredes de borda recuadas: {recuadas}.");
    }

    // Paredes de borda que cruzariam o pátio novo ficam só com o trecho de fora.
    private static int RecuarBordas(float xMin, float xMax, Bounds patio)
    {
        int n = 0;
        foreach (string nome in BorderRoots)
        {
            GameObject raiz = LabirintoSetup.Encontrar(nome);
            if (raiz == null)
            {
                continue;
            }

            foreach (Transform t in raiz.transform)
            {
                if (!LabirintoSetup.Medir(t.gameObject, out Bounds b) ||
                    b.center.z < patio.min.z + 0.5f || b.center.z > patio.max.z - 0.5f)
                {
                    continue;
                }

                if (b.center.x > patio.center.x && b.min.x < xMax && b.max.x > xMax)
                {
                    EsticarX(t.gameObject, xMax, b.max.x, null);
                    n++;
                }
                else if (b.center.x < patio.center.x && b.max.x > xMin && b.min.x < xMin)
                {
                    EsticarX(t.gameObject, b.min.x, xMin, null);
                    n++;
                }
            }
        }

        return n;
    }

    // Faz a peça ir de x0 a x1. Com nome de material, usa uma cópia do material
    // dela com a repetição aumentada, para a textura manter o tamanho.
    private static void EsticarX(GameObject obj, float x0, float x1, string nomeDoMaterial)
    {
        LabirintoSetup.Medir(obj, out Bounds b);
        float fator = (x1 - x0) / b.size.x;
        Transform t = obj.transform;
        Undo.RecordObject(t, "Aumentar Pátio");
        Vector3 escala = t.localScale;
        escala.x *= fator;
        t.localScale = escala;
        t.position += Vector3.right * ((x0 + x1) * 0.5f - b.center.x);

        Renderer r = obj.GetComponent<Renderer>();
        if (nomeDoMaterial == null || r == null || r.sharedMaterial == null)
        {
            return;
        }

        Undo.RecordObject(r, "Textura do Pátio");
        r.sharedMaterial = Copia(r.sharedMaterial, nomeDoMaterial, new Vector2(fator, 1f));
    }

    private static void MoverX(Transform t, float x)
    {
        Undo.RecordObject(t, "Aumentar Pátio");
        t.position = new Vector3(x, t.position.y, t.position.z);
    }

    private static bool DentroXZ(Vector3 p, Bounds b)
    {
        return p.x > b.min.x && p.x < b.max.x && p.z > b.min.z && p.z < b.max.z;
    }

    // Cópia do material em Art/Patio, com a repetição da textura multiplicada.
    private static Material Copia(Material original, string nome, Vector2 vezes)
    {
        string caminho = $"{ArtFolder}/{nome}.mat";
        if (AssetDatabase.GetAssetPath(original) == caminho)
        {
            return original;
        }

        if (!AssetDatabase.IsValidFolder(ArtFolder))
        {
            AssetDatabase.CreateFolder("Assets/_Project/Art", "Patio");
        }

        Material copia = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (copia == null)
        {
            copia = new Material(original) { name = nome };
            AssetDatabase.CreateAsset(copia, caminho);
        }
        else
        {
            copia.shader = original.shader;
            copia.CopyPropertiesFromMaterial(original);
        }

        foreach (string mapa in new[] { "_BaseMap", "_MainTex" })
        {
            if (original.HasProperty(mapa))
            {
                copia.SetTextureScale(mapa, Vector2.Scale(original.GetTextureScale(mapa), vezes));
            }
        }

        EditorUtility.SetDirty(copia);
        return copia;
    }

    // ---------- Pilares ----------

    private static void CriarPilares(Scene cena, Bounds patio, StringBuilder relatorio)
    {
        GameObject antigo = LabirintoSetup.Encontrar(PillarsRootName);
        if (antigo != null)
        {
            Undo.DestroyObjectImmediate(antigo);
            Physics.SyncTransforms();
        }

        // Mesma altura dos muros (que vão até o teto) e mesma pedra.
        float altura = LabirintoSetup.AlturaDasParedesDoPatio(out Material pedra);
        GameObject muro = LabirintoSetup.Encontrar(SideWalls[0]);
        if (pedra != null && muro != null && LabirintoSetup.Medir(muro, out Bounds bMuro))
        {
            pedra = Copia(pedra, "Mat_Patio_Pilar", new Vector2(ShaftWidth / bMuro.size.z, 1f));
        }

        GameObject raiz = new GameObject(PillarsRootName);
        SceneManager.MoveGameObjectToScene(raiz, cena);
        Undo.RegisterCreatedObjectUndo(raiz, "Criar pilares do Pátio");

        List<(Vector3 a, Vector3 b)> rotas = TrechosDasRotas();
        int criados = 0, pulados = 0;
        foreach (Vector2 ponto in PillarSpots)
        {
            foreach (float lado in new[] { -1f, 1f })
            {
                Vector3 p = new Vector3(patio.center.x + ponto.x * lado, patio.max.y, patio.center.z + ponto.y);
                if (!LugarLivre(p, altura, rotas))
                {
                    pulados++;
                    continue;
                }

                CriarPilar(raiz.transform, p, altura, pedra, ++criados);
            }
        }

        relatorio.AppendLine($"Pilares criados: {criados}, com {altura:F0} m de altura.");
        if (pulados > 0)
        {
            relatorio.AppendLine($"{pulados} pilar(es) não couberam (lugar ocupado ou em cima de uma patrulha).");
        }
    }

    // O nome das peças não começa com "Pilar" para as ferramentas da Forja e da
    // greybox, que procuram esse nome, não mexerem nelas.
    private static void CriarPilar(Transform raiz, Vector3 p, float altura, Material pedra, int n)
    {
        GameObject coluna = new GameObject($"Coluna_{n:00}");
        coluna.transform.SetParent(raiz, false);
        coluna.transform.position = p;
        Undo.RegisterCreatedObjectUndo(coluna, "Criar pilar");

        Vector3 larga = new Vector3(BaseWidth, BaseHeight, BaseWidth);
        LabirintoSetup.Cubo("Fuste", coluna.transform, p + Vector3.up * altura * 0.5f,
            new Vector3(ShaftWidth, altura, ShaftWidth), pedra, true);
        LabirintoSetup.Cubo("Base", coluna.transform, p + Vector3.up * BaseHeight * 0.5f, larga, pedra, true);
        LabirintoSetup.Cubo("Capitel", coluna.transform, p + Vector3.up * (altura - BaseHeight * 0.5f), larga, pedra, true);
    }

    private static bool LugarLivre(Vector3 p, float altura, List<(Vector3 a, Vector3 b)> rotas)
    {
        foreach ((Vector3 a, Vector3 b) in rotas)
        {
            Vector3 q = new Vector3(p.x, a.y, p.z);
            if (HandleUtility.DistancePointLine(q, a, new Vector3(b.x, a.y, b.z)) < RouteClearance)
            {
                return false;
            }
        }

        Vector3 metade = new Vector3(BaseWidth * 0.5f + 0.5f, altura * 0.5f - 0.3f, BaseWidth * 0.5f + 0.5f);
        foreach (Collider c in Physics.OverlapBox(p + Vector3.up * altura * 0.5f, metade, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
        {
            // Os robôs são recolocados depois dos pilares.
            if (c.transform.root.name != RobosSetup.RootName)
            {
                return false;
            }
        }

        return true;
    }

    private static List<(Vector3 a, Vector3 b)> TrechosDasRotas()
    {
        var trechos = new List<(Vector3 a, Vector3 b)>();
        foreach (GuardAI guarda in Object.FindObjectsByType<GuardAI>(FindObjectsInactive.Include))
        {
            Transform rota = guarda.patrolRoute;
            for (int i = 0; rota != null && i < rota.childCount; i++)
            {
                trechos.Add((rota.GetChild(i).position, rota.GetChild((i + 1) % rota.childCount).position));
            }
        }

        return trechos;
    }

    private static void ConferirTeto(Bounds patio, StringBuilder relatorio)
    {
        GameObject teto = LabirintoSetup.Encontrar("Teto_Parte_Inicial");
        if (teto != null && LabirintoSetup.Medir(teto, out Bounds b) && (b.min.x > patio.min.x || b.max.x < patio.max.x))
        {
            relatorio.AppendLine("ATENÇÃO: o teto não cobre o Pátio novo; rode de novo o menu da greybox fechada.");
        }
    }
}
