using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using UnityEngine.SceneManagement;

// Menu: Bip_project/Vila/Decorar Vila (Postes, Engrenagens e Caixas)
// Decora a Vila (Chao_Vila) com:
//  - postes com luz suave azul-marinho, espalhados pela borda da Vila;
//  - montes de engrenagens de bronze e pilhas de caixas de aço nos cantos e
//    em alguns pontos livres perto das paredes.
// Tudo fica numa faixa junto às paredes: o centro, o caminho até o corredor,
// o Bip, o Arcano Lumen e o cristal de treino ficam livres. Cada peça só é
// posta onde não há nada (casas, NPCs, muros). Os objetos bloqueiam o Bip e
// os inimigos (NavMesh refeito). Rodar de novo recria tudo. Ctrl+Z desfaz.
public static class VilaDecoracaoSetup
{
    private const string MenuPath = "Bip_project/Vila/Decorar Vila (Postes, Engrenagens e Caixas)";
    private const string RootName = "Decoracao_Vila";
    private const string VillageFloorName = "Chao_Vila";
    private const string CorridorFloorName = "Chao_Corredor";
    private const string ArtFolder = "Assets/_Project/Art/Vila";
    private const string GearMaterialPath = "Assets/_Project/Art/Texturas/Mat_Engrenagens_Bronze.mat";
    private const string CrateMaterialPath = "Assets/_Project/Art/Texturas/Mat_Placas_Aco.mat";
    private const int Seed = 1312;

    // Faixa de decoração: distância da borda do chão até o centro dos objetos.
    private const float BorderInset = 2.2f;
    // Passo entre pontos candidatos ao longo da borda.
    private const float CandidateSpacing = 2.5f;
    // Distância mínima de pontos importantes (Bip, Lumen, cristal) e da saída.
    private const float KeepClearRadius = 4f;
    private const float ExitClearance = 3f;

    // Postes
    private const float LampSpacing = 11f;     // distância aproximada entre postes
    private const float PoleHeight = 3.4f;
    private const float LampRange = 10f;
    private const float LampIntensity = 5f;
    private const float GlobeGlow = 9f;      // brilho do globo da luminária (emissão)
    private static readonly Color NavyBlue = new Color(0.12f, 0.22f, 0.62f);

    private const int GearPiles = 4;
    private const int CratePiles = 5;

    [MenuItem(MenuPath)]
    private static void Decorar()
    {
        Scene cena = SceneManager.GetActiveScene();
        GameObject chao = LabirintoSetup.Encontrar(VillageFloorName);
        if (chao == null || !LabirintoSetup.Medir(chao, out Bounds vila))
        {
            EditorUtility.DisplayDialog("Vila", "Não encontrei o Chao_Vila. Abra a SampleScene.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Decorar Vila");
        int grupo = Undo.GetCurrentGroup();
        GameObject antigo = LabirintoSetup.Encontrar(RootName);
        if (antigo != null)
        {
            Undo.DestroyObjectImmediate(antigo);
        }

        Physics.SyncTransforms();
        GameObject raiz = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(raiz, cena);
        Undo.RegisterCreatedObjectUndo(raiz, "Criar decoração da Vila");

        var mats = new Materiais();
        var random = new System.Random(Seed);
        float chaoY = vila.max.y;
        List<Vector3> pontos = PontosNaBorda(vila, chaoY);
        List<Vector3> evitar = PontosParaEvitar();
        Vector3 centro = new Vector3(vila.center.x, chaoY, vila.center.z);
        var usados = new List<Vector3>();
        var relatorio = new StringBuilder();

        // 1) Postes: espaçados ao longo da borda.
        int postes = 0;
        float desdeUltimoPoste = LampSpacing;
        foreach (Vector3 p in pontos)
        {
            desdeUltimoPoste += CandidateSpacing;
            if (desdeUltimoPoste < LampSpacing || !Livre(p, 0.6f, evitar, usados))
            {
                continue;
            }

            CriarPoste(raiz.transform, p, centro, mats, ++postes);
            usados.Add(p);
            desdeUltimoPoste = 0f;
        }

        // 2) Engrenagens e caixas: cantos primeiro, depois pontos sorteados da borda.
        var candidatos = new List<Vector3>(Cantos(vila, chaoY));
        var resto = new List<Vector3>(pontos);
        Embaralhar(resto, random);
        candidatos.AddRange(resto);

        int engrenagens = 0, caixas = 0;
        foreach (Vector3 p in candidatos)
        {
            bool querEngrenagem = engrenagens < GearPiles && (engrenagens <= caixas || caixas >= CratePiles);
            bool querCaixa = !querEngrenagem && caixas < CratePiles;
            if (!querEngrenagem && !querCaixa)
            {
                break;
            }

            if (!Livre(p, 1.4f, evitar, usados))
            {
                continue;
            }

            if (querEngrenagem)
            {
                CriarMonteDeEngrenagens(raiz.transform, p, mats, random, ++engrenagens);
            }
            else
            {
                CriarPilhaDeCaixas(raiz.transform, p, mats, random, ++caixas);
            }

            usados.Add(p);
        }

        relatorio.AppendLine($"Vila decorada: {postes} postes com luz azul-marinho, " +
                             $"{engrenagens} montes de engrenagens e {caixas} pilhas de caixas.");
        Physics.SyncTransforms();
        LabirintoSetup.RefazerNavMesh(cena, relatorio);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        Selection.activeGameObject = raiz;
        Debug.Log(relatorio + "Salve a cena (Ctrl+S).", raiz);
        EditorUtility.DisplayDialog("Vila", relatorio + "\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // ---------- Onde pôr ----------

    // Pontos numa volta completa pela faixa junto às paredes, sem a saída para o corredor.
    private static List<Vector3> PontosNaBorda(Bounds vila, float y)
    {
        float x0 = vila.min.x + BorderInset, x1 = vila.max.x - BorderInset;
        float z0 = vila.min.z + BorderInset, z1 = vila.max.z - BorderInset;
        var cantos = new[] { new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1) };

        GameObject corredor = LabirintoSetup.Encontrar(CorridorFloorName);
        Bounds saida = default;
        bool temSaida = corredor != null && LabirintoSetup.Medir(corredor, out saida);

        var pontos = new List<Vector3>();
        for (int lado = 0; lado < 4; lado++)
        {
            Vector3 a = cantos[lado], b = cantos[(lado + 1) % 4];
            int passos = Mathf.Max(1, Mathf.FloorToInt(Vector3.Distance(a, b) / CandidateSpacing));
            for (int i = 0; i < passos; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, (float)i / passos);
                if (temSaida && NaFrenteDaSaida(p, saida))
                {
                    continue;
                }

                pontos.Add(p);
            }
        }

        return pontos;
    }

    private static bool NaFrenteDaSaida(Vector3 p, Bounds saida)
    {
        Bounds faixa = saida;
        faixa.Expand(new Vector3(ExitClearance * 2f, 100f, ExitClearance * 2f) + new Vector3(BorderInset, 0f, BorderInset) * 2f);
        return faixa.Contains(p);
    }

    private static IEnumerable<Vector3> Cantos(Bounds vila, float y)
    {
        float i = BorderInset + 0.4f;
        yield return new Vector3(vila.min.x + i, y, vila.min.z + i);
        yield return new Vector3(vila.max.x - i, y, vila.min.z + i);
        yield return new Vector3(vila.max.x - i, y, vila.max.z - i);
        yield return new Vector3(vila.min.x + i, y, vila.max.z - i);
    }

    // Bip, Arcano Lumen e cristal de treino precisam de espaço em volta.
    private static List<Vector3> PontosParaEvitar()
    {
        var pontos = new List<Vector3>();
        foreach (PlayerMovement m in Object.FindObjectsByType<PlayerMovement>(FindObjectsInactive.Exclude))
        {
            pontos.Add(m.transform.position);
        }

        foreach (string nome in new[] { "Arcano Lumen", "Cristal_Treino" })
        {
            GameObject go = LabirintoSetup.Encontrar(nome);
            if (go != null)
            {
                pontos.Add(go.transform.position);
            }
        }

        return pontos;
    }

    private static bool Livre(Vector3 p, float raio, List<Vector3> evitar, List<Vector3> usados)
    {
        foreach (Vector3 e in evitar)
        {
            if (DistanciaPlana(p, e) < KeepClearRadius)
            {
                return false;
            }
        }

        foreach (Vector3 u in usados)
        {
            if (DistanciaPlana(p, u) < raio + 1.6f)
            {
                return false;
            }
        }

        // Nada sólido no lugar (casas, muros, NPCs); chão e paredes invisíveis não contam.
        Vector3 centro = p + Vector3.up * 1.2f;
        foreach (Collider c in Physics.OverlapBox(centro, new Vector3(raio, 1f, raio), Quaternion.identity, ~0,
                     QueryTriggerInteraction.Ignore))
        {
            if (c.gameObject.layer == 2 || c.name.StartsWith("Chao") || c.name == "Piso_Seguranca")
            {
                continue;
            }

            return false;
        }

        return true;
    }

    private static float DistanciaPlana(Vector3 a, Vector3 b)
    {
        a.y = b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private static void Embaralhar<T>(List<T> lista, System.Random random)
    {
        for (int i = lista.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (lista[i], lista[j]) = (lista[j], lista[i]);
        }
    }

    // ---------- Postes ----------

    private static void CriarPoste(Transform pai, Vector3 chao, Vector3 centroDaVila, Materiais m, int n)
    {
        GameObject poste = new GameObject($"Poste_{n:00}");
        poste.transform.SetParent(pai, false);
        poste.transform.position = chao;
        // O braço da luminária aponta para o centro da Vila.
        Vector3 paraDentro = centroDaVila - chao;
        paraDentro.y = 0f;
        poste.transform.rotation = Quaternion.LookRotation(paraDentro.sqrMagnitude > 0.01f ? paraDentro : Vector3.forward);
        Undo.RegisterCreatedObjectUndo(poste, "Criar poste");

        Peca(PrimitiveType.Cylinder, "Base", poste.transform, new Vector3(0f, 0.1f, 0f), new Vector3(0.45f, 0.1f, 0.45f), m.Metal, true);
        Peca(PrimitiveType.Cylinder, "Haste", poste.transform, new Vector3(0f, PoleHeight * 0.5f, 0f),
            new Vector3(0.14f, PoleHeight * 0.5f, 0.14f), m.Metal, true);
        Peca(PrimitiveType.Cube, "Braco", poste.transform, new Vector3(0f, PoleHeight - 0.1f, 0.35f),
            new Vector3(0.08f, 0.08f, 0.7f), m.Metal, false);
        Peca(PrimitiveType.Cube, "Luminaria", poste.transform, new Vector3(0f, PoleHeight - 0.25f, 0.7f),
            new Vector3(0.32f, 0.18f, 0.32f), m.Metal, false);
        Peca(PrimitiveType.Sphere, "Globo", poste.transform, new Vector3(0f, PoleHeight - 0.45f, 0.7f),
            Vector3.one * 0.28f, m.LuzAzul, false);

        GameObject luzObj = new GameObject("Luz_Azul");
        luzObj.transform.SetParent(poste.transform, false);
        luzObj.transform.localPosition = new Vector3(0f, PoleHeight - 0.55f, 0.7f);
        Light luz = luzObj.AddComponent<Light>();
        luz.type = LightType.Point;
        luz.color = NavyBlue;
        luz.range = LampRange;
        luz.intensity = LampIntensity;
        luz.shadows = LightShadows.None; // luz suave e barata
    }

    // ---------- Engrenagens ----------

    private static void CriarMonteDeEngrenagens(Transform pai, Vector3 chao, Materiais m, System.Random random, int n)
    {
        GameObject monte = new GameObject($"Monte_Engrenagens_{n:00}");
        monte.transform.SetParent(pai, false);
        monte.transform.position = chao;
        monte.transform.rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
        Undo.RegisterCreatedObjectUndo(monte, "Criar monte de engrenagens");

        // Empilhadas deitadas, cada uma menor e um pouco deslocada.
        float altura = 0f;
        int deitadas = 2 + random.Next(2);
        for (int i = 0; i < deitadas; i++)
        {
            float diametro = Mathf.Lerp(1.6f, 0.8f, (float)i / deitadas) + (float)random.NextDouble() * 0.2f;
            Vector3 deslocamento = new Vector3((float)random.NextDouble() * 0.3f - 0.15f, altura, (float)random.NextDouble() * 0.3f - 0.15f);
            Quaternion giro = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
            Engrenagem(monte.transform, $"Engrenagem_{i + 1}", deslocamento, giro, diametro, m.Bronze);
            altura += 0.16f;
        }

        // Uma grande encostada de pé ao lado do monte.
        float grande = 1.3f + (float)random.NextDouble() * 0.5f;
        Engrenagem(monte.transform, "Engrenagem_Em_Pe", new Vector3(0.9f, grande * 0.5f, 0.3f),
            Quaternion.Euler(80f, 20f, 0f), grande, m.Bronze);

        // Um collider simples para o monte inteiro (bloqueia o Bip e o NavMesh).
        BoxCollider col = monte.AddComponent<BoxCollider>();
        col.center = new Vector3(0.3f, 0.5f, 0.1f);
        col.size = new Vector3(2.4f, 1f, 1.8f);
        NaoCaminhavel(monte);
    }

    // Disco com dentes e cubo central. Deitada no plano local XZ.
    private static void Engrenagem(Transform pai, string nome, Vector3 posicao, Quaternion rotacao, float diametro, Material mat)
    {
        GameObject eng = new GameObject(nome);
        eng.transform.SetParent(pai, false);
        eng.transform.localPosition = posicao + Vector3.up * 0.08f;
        eng.transform.localRotation = rotacao;

        const float espessura = 0.14f;
        Peca(PrimitiveType.Cylinder, "Disco", eng.transform, Vector3.zero,
            new Vector3(diametro, espessura * 0.5f, diametro), mat, false);
        Peca(PrimitiveType.Cylinder, "Eixo", eng.transform, Vector3.zero,
            new Vector3(diametro * 0.25f, espessura * 0.8f, diametro * 0.25f), mat, false);

        int dentes = Mathf.Max(8, Mathf.RoundToInt(diametro * 9f));
        float tamanhoDente = Mathf.Clamp(diametro * 0.12f, 0.08f, 0.22f);
        for (int i = 0; i < dentes; i++)
        {
            Quaternion r = Quaternion.Euler(0f, 360f * i / dentes, 0f);
            Vector3 p = r * new Vector3(0f, 0f, diametro * 0.5f + tamanhoDente * 0.35f);
            GameObject dente = Peca(PrimitiveType.Cube, $"Dente_{i:00}", eng.transform, p,
                new Vector3(tamanhoDente, espessura, tamanhoDente), mat, false);
            dente.transform.localRotation = r;
        }
    }

    // ---------- Caixas ----------

    private static void CriarPilhaDeCaixas(Transform pai, Vector3 chao, Materiais m, System.Random random, int n)
    {
        GameObject pilha = new GameObject($"Pilha_Caixas_{n:00}");
        pilha.transform.SetParent(pai, false);
        pilha.transform.position = chao;
        pilha.transform.rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 90f, 0f);
        Undo.RegisterCreatedObjectUndo(pilha, "Criar pilha de caixas");

        // Base de 2 ou 3 caixas, mais 1 ou 2 por cima, cada uma um pouco torta.
        int naBase = 2 + random.Next(2);
        int emCima = 1 + random.Next(2);
        const float lado = 0.9f;
        for (int i = 0; i < naBase; i++)
        {
            Caixa(pilha.transform, $"Caixa_Base_{i + 1}", new Vector3((i - (naBase - 1) * 0.5f) * (lado + 0.05f), lado * 0.5f, 0f),
                (float)random.NextDouble() * 12f - 6f, lado, m.Caixa);
        }

        for (int i = 0; i < emCima; i++)
        {
            float menor = lado * 0.8f;
            Caixa(pilha.transform, $"Caixa_Topo_{i + 1}", new Vector3((i - (emCima - 1) * 0.5f) * (menor + 0.1f), lado + menor * 0.5f, 0.05f),
                (float)random.NextDouble() * 30f - 15f, menor, m.Caixa);
        }

        NaoCaminhavel(pilha);
    }

    private static void Caixa(Transform pai, string nome, Vector3 posicao, float giroY, float lado, Material mat)
    {
        GameObject caixa = Peca(PrimitiveType.Cube, nome, pai, posicao, Vector3.one * lado, mat, true);
        caixa.transform.localRotation = Quaternion.Euler(0f, giroY, 0f);
    }

    // ---------- Peças ----------

    internal static GameObject Peca(PrimitiveType tipo, string nome, Transform pai, Vector3 posicao, Vector3 escala,
        Material mat, bool comCollider)
    {
        GameObject go = GameObject.CreatePrimitive(tipo);
        go.name = nome;
        go.transform.SetParent(pai, false);
        go.transform.localPosition = posicao;
        go.transform.localScale = escala;
        if (!comCollider)
        {
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        if (mat != null)
        {
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        return go;
    }

    private static void NaoCaminhavel(GameObject go)
    {
        NavMeshModifier mod = go.AddComponent<NavMeshModifier>();
        mod.overrideArea = true;
        mod.area = NavMesh.GetAreaFromName("Not Walkable");
    }

    // ---------- Materiais ----------

    private class Materiais
    {
        public readonly Material Metal;
        public readonly Material LuzAzul;
        public readonly Material Bronze;
        public readonly Material Caixa;

        public Materiais()
        {
            if (!AssetDatabase.IsValidFolder(ArtFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Art", "Vila");
            }

            Metal = Criar("Mat_Poste_Metal", new Color(0.1f, 0.11f, 0.13f), Color.black, 0.85f);
            LuzAzul = Criar("Mat_Luz_Azul_Marinho", new Color(0.15f, 0.25f, 0.6f), NavyBlue * GlobeGlow, 0f);
            Bronze = AssetDatabase.LoadAssetAtPath<Material>(GearMaterialPath) ??
                     Criar("Mat_Bronze", new Color(0.55f, 0.38f, 0.18f), Color.black, 0.8f);
            Caixa = AssetDatabase.LoadAssetAtPath<Material>(CrateMaterialPath) ??
                    Criar("Mat_Caixa", new Color(0.35f, 0.3f, 0.25f), Color.black, 0.3f);
        }

        private static Material Criar(string nome, Color cor, Color emissao, float metalico)
        {
            string caminho = $"{ArtFolder}/{nome}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            bool novo = mat == null;
            if (novo)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader) { color = cor };
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metalico);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.45f);
            }

            // A emissão é sempre reaplicada, para que mudar o brilho e rodar o menu de novo funcione.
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
}
