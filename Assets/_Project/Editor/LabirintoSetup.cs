using System.Collections.Generic;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Labirinto entre o Chao_Portao e a Forja Carmesim.
// Menu: Bip_project/Labirinto/Criar Labirinto antes da Forja
// - Empurra para o norte tudo o que fica depois do Chao_Portao (Arena_Forja,
//   pilares, Imperador Rubro, pontos de invocação, luzes da forja...) para
//   abrir espaço.
// - Monta o labirinto nesse espaço: piso na altura do Chao_Portao e paredes com
//   a mesma altura (e material) das paredes do Pátio das Sentinelas.
//   Entrada alinhada ao Chao_Portao, saída de frente para a arena.
// - Põe um portão trancado na saída (PatioGate com requisito ChaveDoLabirinto) e
//   esconde a chave (MazeKey) no beco sem saída mais longe do caminho certo.
// - Aumenta o Piso_Seguranca e refaz o NavMesh.
// Rodar de novo com o labirinto já criado só sorteia um novo traçado, no
// mesmo lugar (a Forja não é empurrada outra vez). Tudo pode ser desfeito com Ctrl+Z.
public static class LabirintoSetup
{
    internal const string MazeName = "Labirinto_Forja";
    private const string GateFloorName = "Chao_Portao";
    private const string ArenaName = "Arena_Forja";
    private const string SafetyFloorName = "Piso_Seguranca";
    private static readonly string[] PatioWallNames = { "Muro_Oeste", "Muro_Leste", "Muro_Sul", "Muro_Norte_Oeste", "Muro_Norte_Leste" };

    // Grade do labirinto: colunas (X) x linhas (Z), em células quadradas.
    internal const int Colunas = 7;
    internal const int Linhas = 6;
    internal const float Celula = 4f;
    internal const float Espessura = 0.5f;

    [MenuItem("Bip_project/Labirinto/Criar Labirinto antes da Forja")]
    [MenuItem("Bip_project/Labirinto/Adicionar Portão e Chave (novo traçado)")]
    private static void CriarLabirinto()
    {
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || !cena.isLoaded)
        {
            EditorUtility.DisplayDialog("Labirinto", "Abra a cena do jogo (SampleScene) primeiro.", "OK");
            return;
        }

        GameObject portao = Encontrar(GateFloorName);
        GameObject arena = Encontrar(ArenaName);
        if (portao == null || arena == null || !Medir(portao, out Bounds bPortao) || !Medir(arena, out Bounds bArena))
        {
            EditorUtility.DisplayDialog(
                "Labirinto",
                $"Não encontrei o {GateFloorName} e a {ArenaName} na cena aberta. Abra a SampleScene.",
                "OK");
            return;
        }

        float alturaParede = AlturaDasParedesDoPatio(out Material materialParede);
        float largura = Colunas * Celula;
        float profundidade = Linhas * Celula;
        float pisoY = bPortao.max.y;
        float xCentro = bPortao.center.x;
        float zInicio = bPortao.max.z; // borda sul do labirinto = borda norte do Chao_Portao

        Undo.SetCurrentGroupName("Criar labirinto antes da Forja");
        int grupo = Undo.GetCurrentGroup();
        var relatorio = new StringBuilder();

        GameObject existente = Encontrar(MazeName);
        bool novo = existente == null;
        if (!novo)
        {
            // Já existe: mantém o lugar, troca só o traçado.
            Undo.DestroyObjectImmediate(existente);
            relatorio.AppendLine("Labirinto já existia: novo traçado no mesmo lugar (a Forja não foi movida de novo).");
        }
        else
        {
            // Empurra a Forja: a borda sul da arena vai para a borda norte do labirinto.
            float deslocamento = zInicio + profundidade - bArena.min.z;
            if (deslocamento > 0.01f)
            {
                List<Transform> movidos = EmpurrarForja(cena, zInicio, deslocamento, portao.transform);
                relatorio.AppendLine($"Forja Carmesim empurrada {deslocamento:F1} m para o norte ({movidos.Count} objeto(s)):");
                foreach (Transform t in movidos)
                {
                    relatorio.AppendLine($"  - {Caminho(t)}");
                }

                AumentarPisoDeSeguranca(deslocamento, relatorio);
            }
        }

        GameObject raiz = new GameObject(MazeName);
        SceneManager.MoveGameObjectToScene(raiz, cena);
        Undo.RegisterCreatedObjectUndo(raiz, "Criar labirinto");

        // Piso (um pouco mais comprido para encostar no portão e entrar na arena).
        Material materialPiso = portao.GetComponent<Renderer>() != null ? portao.GetComponent<Renderer>().sharedMaterial : materialParede;
        Cubo("Chao_Labirinto", raiz.transform,
            new Vector3(xCentro, pisoY - 0.1f, zInicio + profundidade * 0.5f),
            new Vector3(largura + Espessura, 0.2f, profundidade + 1.5f), materialPiso, false);

        int semente = novo ? 7 : Random.Range(1, 100000);
        bool[,] abertoNorte, abertoLeste;
        Gerar(semente, out abertoNorte, out abertoLeste);

        int entrada = Colunas / 2;
        int saida = Colunas / 2;
        float x0 = xCentro - largura * 0.5f;
        float yParede = pisoY + alturaParede * 0.5f;
        int paredes = 0;

        // Borda sul (com a entrada) e oeste.
        for (int c = 0; c < Colunas; c++)
        {
            if (c != entrada)
            {
                ParedeHorizontal(raiz.transform, x0 + c * Celula, zInicio, yParede, alturaParede, materialParede, ref paredes);
            }
        }

        for (int l = 0; l < Linhas; l++)
        {
            ParedeVertical(raiz.transform, x0, zInicio + l * Celula, yParede, alturaParede, materialParede, ref paredes);
        }

        // Paredes norte e leste de cada célula (bordas norte/leste incluídas).
        for (int l = 0; l < Linhas; l++)
        {
            for (int c = 0; c < Colunas; c++)
            {
                bool bordaNorte = l == Linhas - 1;
                bool norteLivre = bordaNorte ? c == saida : abertoNorte[c, l];
                if (!norteLivre)
                {
                    ParedeHorizontal(raiz.transform, x0 + c * Celula, zInicio + (l + 1) * Celula, yParede, alturaParede, materialParede, ref paredes);
                }

                bool lesteLivre = c < Colunas - 1 && abertoLeste[c, l];
                if (!lesteLivre)
                {
                    ParedeVertical(raiz.transform, x0 + (c + 1) * Celula, zInicio + l * Celula, yParede, alturaParede, materialParede, ref paredes);
                }
            }
        }

        // Pilares nos cantos das paredes, para não sobrar fresta entre elas.
        for (int l = 0; l <= Linhas; l++)
        {
            for (int c = 0; c <= Colunas; c++)
            {
                Cubo($"Canto_{c}_{l}", raiz.transform,
                    new Vector3(x0 + c * Celula, yParede, zInicio + l * Celula),
                    new Vector3(Espessura, alturaParede, Espessura), materialParede, true);
            }
        }

        // Portão trancado na saída (só abre com a chave) e a chave escondida.
        PatioGate portaoSaida = CriarPortaoDaSaida(raiz.transform, x0 + (saida + 0.5f) * Celula,
            pisoY, zInicio + profundidade, alturaParede, materialParede);
        Vector2Int esconderijo = EscolherEsconderijo(abertoNorte, abertoLeste, new Vector2Int(entrada, 0),
            new Vector2Int(saida, Linhas - 1));
        Vector3 posChave = new Vector3(x0 + (esconderijo.x + 0.5f) * Celula, pisoY, zInicio + (esconderijo.y + 0.5f) * Celula);
        GameObject chave = new GameObject("Chave_Labirinto");
        chave.transform.SetParent(raiz.transform, false);
        chave.transform.position = posChave;
        chave.AddComponent<MazeKey>();
        Undo.RegisterCreatedObjectUndo(chave, "Criar chave do labirinto");
        relatorio.AppendLine($"Portão trancado na saída ('{portaoSaida.name}') e chave escondida no beco da célula ({esconderijo.x}, {esconderijo.y}).");
        relatorio.AppendLine(LabirintoTexturaSetup.Aplicar(raiz.transform));

        Physics.SyncTransforms();
        relatorio.Insert(0,
            $"Labirinto criado: {Colunas}x{Linhas} células de {Celula} m ({largura} x {profundidade} m), " +
            $"{paredes} paredes de {alturaParede:F2} m (altura das paredes do pátio), traçado #{semente}.\n");
        RefazerNavMesh(cena, relatorio);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        Selection.activeGameObject = raiz;
        Debug.Log(relatorio + "Salve a cena (Ctrl+S) para manter o labirinto.", raiz);
        EditorUtility.DisplayDialog("Labirinto",
            $"Labirinto criado entre o Chao_Portao e a Forja Carmesim ({paredes} paredes de {alturaParede:F2} m).\n\n" +
            "Detalhes no Console. Salve a cena (Ctrl+S).", "OK");
    }

    private const string MetalPath = "Assets/_Project/Art/Portao/Portao_Metal.mat";

    // Grade igual à do Pátio, na largura do corredor de saída, virada para
    // dentro do labirinto (de onde o Bip chega).
    internal static PatioGate CriarPortaoDaSaida(Transform pai, float x, float pisoY, float z, float altura, Material reserva)
    {
        Material metal = AssetDatabase.LoadAssetAtPath<Material>(MetalPath);
        if (metal == null)
        {
            metal = reserva;
        }

        float largura = Celula - Espessura - 0.5f;
        PatioGate portao = PortaoSetup.CriarGrade(new Vector3(x, pisoY, z), Vector3.right, Vector3.back,
            largura, altura, metal, pai);
        portao.gameObject.name = "Portao_Labirinto";
        portao.requisito = PatioGate.Requisito.ChaveDoLabirinto;
        portao.trainingTarget = null;
        portao.hintDistance = 9f;
        EditorUtility.SetDirty(portao);
        return portao;
    }

    // Esconderijo da chave: o beco sem saída mais longe do caminho certo
    // (entrada -> saída); empate fica com o mais longe da entrada.
    private static Vector2Int EscolherEsconderijo(bool[,] abertoNorte, bool[,] abertoLeste, Vector2Int entrada, Vector2Int saida)
    {
        int[,] daEntrada = Distancias(abertoNorte, abertoLeste, new List<Vector2Int> { entrada }, out Vector2Int[,] pai);

        var caminho = new List<Vector2Int>();
        for (Vector2Int c = saida; ; c = pai[c.x, c.y])
        {
            caminho.Add(c);
            if (c == entrada)
            {
                break;
            }
        }

        int[,] doCaminho = Distancias(abertoNorte, abertoLeste, caminho, out _);
        Vector2Int melhor = entrada;
        int melhorLonge = -1, melhorEntrada = -1;
        bool achouBeco = false;
        for (int l = 0; l < Linhas; l++)
        {
            for (int c = 0; c < Colunas; c++)
            {
                var celula = new Vector2Int(c, l);
                if (caminho.Contains(celula))
                {
                    continue;
                }

                bool beco = Vizinhos(abertoNorte, abertoLeste, celula).Count == 1;
                if (achouBeco && !beco)
                {
                    continue;
                }

                bool melhorQue = (beco && !achouBeco) ||
                                 doCaminho[c, l] > melhorLonge ||
                                 (doCaminho[c, l] == melhorLonge && daEntrada[c, l] > melhorEntrada);
                if (melhorQue)
                {
                    melhor = celula;
                    melhorLonge = doCaminho[c, l];
                    melhorEntrada = daEntrada[c, l];
                    achouBeco |= beco;
                }
            }
        }

        return melhor;
    }

    private static int[,] Distancias(bool[,] abertoNorte, bool[,] abertoLeste, List<Vector2Int> origens, out Vector2Int[,] pai)
    {
        var dist = new int[Colunas, Linhas];
        pai = new Vector2Int[Colunas, Linhas];
        for (int c = 0; c < Colunas; c++)
        {
            for (int l = 0; l < Linhas; l++)
            {
                dist[c, l] = -1;
            }
        }

        var fila = new Queue<Vector2Int>();
        foreach (Vector2Int o in origens)
        {
            dist[o.x, o.y] = 0;
            pai[o.x, o.y] = o;
            fila.Enqueue(o);
        }

        while (fila.Count > 0)
        {
            Vector2Int a = fila.Dequeue();
            foreach (Vector2Int v in Vizinhos(abertoNorte, abertoLeste, a))
            {
                if (dist[v.x, v.y] < 0)
                {
                    dist[v.x, v.y] = dist[a.x, a.y] + 1;
                    pai[v.x, v.y] = a;
                    fila.Enqueue(v);
                }
            }
        }

        return dist;
    }

    // Células ligadas a esta por passagem aberta.
    private static List<Vector2Int> Vizinhos(bool[,] abertoNorte, bool[,] abertoLeste, Vector2Int a)
    {
        var lista = new List<Vector2Int>(4);
        if (a.y < Linhas - 1 && abertoNorte[a.x, a.y]) lista.Add(new Vector2Int(a.x, a.y + 1));
        if (a.y > 0 && abertoNorte[a.x, a.y - 1]) lista.Add(new Vector2Int(a.x, a.y - 1));
        if (a.x < Colunas - 1 && abertoLeste[a.x, a.y]) lista.Add(new Vector2Int(a.x + 1, a.y));
        if (a.x > 0 && abertoLeste[a.x - 1, a.y]) lista.Add(new Vector2Int(a.x - 1, a.y));
        return lista;
    }

    [MenuItem("Bip_project/Labirinto/Criar Labirinto antes da Forja", true)]
    [MenuItem("Bip_project/Labirinto/Adicionar Portão e Chave (novo traçado)", true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // Labirinto perfeito por busca em profundidade (todas as células ligadas,
    // um único caminho entre entrada e saída).
    private static void Gerar(int semente, out bool[,] abertoNorte, out bool[,] abertoLeste)
    {
        abertoNorte = new bool[Colunas, Linhas];
        abertoLeste = new bool[Colunas, Linhas];
        var visitado = new bool[Colunas, Linhas];
        var rng = new System.Random(semente);
        var pilha = new Stack<Vector2Int>();
        var inicio = new Vector2Int(Colunas / 2, 0);
        visitado[inicio.x, inicio.y] = true;
        pilha.Push(inicio);
        var vizinhos = new List<Vector2Int>(4);

        while (pilha.Count > 0)
        {
            Vector2Int atual = pilha.Peek();
            vizinhos.Clear();
            foreach (Vector2Int d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                Vector2Int v = atual + d;
                if (v.x >= 0 && v.x < Colunas && v.y >= 0 && v.y < Linhas && !visitado[v.x, v.y])
                {
                    vizinhos.Add(v);
                }
            }

            if (vizinhos.Count == 0)
            {
                pilha.Pop();
                continue;
            }

            Vector2Int prox = vizinhos[rng.Next(vizinhos.Count)];
            if (prox.y > atual.y) abertoNorte[atual.x, atual.y] = true;
            else if (prox.y < atual.y) abertoNorte[prox.x, prox.y] = true;
            else if (prox.x > atual.x) abertoLeste[atual.x, atual.y] = true;
            else abertoLeste[prox.x, prox.y] = true;

            visitado[prox.x, prox.y] = true;
            pilha.Push(prox);
        }
    }

    private static void ParedeHorizontal(Transform pai, float xEsq, float z, float y, float altura, Material mat, ref int n)
    {
        n++;
        Cubo($"Parede_{n:000}", pai, new Vector3(xEsq + Celula * 0.5f, y, z),
            new Vector3(Celula, altura, Espessura), mat, true);
    }

    private static void ParedeVertical(Transform pai, float x, float zSul, float y, float altura, Material mat, ref int n)
    {
        n++;
        Cubo($"Parede_{n:000}", pai, new Vector3(x, y, zSul + Celula * 0.5f),
            new Vector3(Espessura, altura, Celula), mat, true);
    }

    internal static GameObject Cubo(string nome, Transform pai, Vector3 posicao, Vector3 escala, Material mat, bool naoCaminhavel)
    {
        GameObject cubo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cubo.name = nome;
        cubo.transform.SetParent(pai, false);
        cubo.transform.position = posicao;
        cubo.transform.localScale = escala;
        if (mat != null)
        {
            cubo.GetComponent<Renderer>().sharedMaterial = mat;
        }

        if (naoCaminhavel)
        {
            NavMeshModifier mod = cubo.AddComponent<NavMeshModifier>();
            mod.overrideArea = true;
            mod.area = NavMesh.GetAreaFromName("Not Walkable");
        }

        Undo.RegisterCreatedObjectUndo(cubo, $"Criar {nome}");
        return cubo;
    }

    // Altura (e material) das paredes do Pátio das Sentinelas.
    internal static float AlturaDasParedesDoPatio(out Material material)
    {
        material = null;
        foreach (string nome in PatioWallNames)
        {
            GameObject muro = Encontrar(nome);
            if (muro != null && Medir(muro, out Bounds b) && b.size.y > 0.5f)
            {
                Renderer r = muro.GetComponent<Renderer>();
                material = r != null ? r.sharedMaterial : null;
                return b.size.y;
            }
        }

        Debug.LogWarning("Labirinto: não encontrei as paredes do pátio; usando 3 m de altura.");
        return 3f;
    }

    // Move o "topo" de cada grupo de objetos que está além do portão (ao norte),
    // sem mexer em UI, câmera, Bip, NavMesh nem no Piso_Seguranca.
    private static List<Transform> EmpurrarForja(Scene cena, float zLimite, float deslocamento, Transform portao)
    {
        var candidatos = new HashSet<Transform>();
        foreach (GameObject r in cena.GetRootGameObjects())
        {
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
            {
                if (t.position.z > zLimite + 0.01f && Movivel(t, portao))
                {
                    candidatos.Add(t);
                }
            }
        }

        var movidos = new List<Transform>();
        foreach (Transform t in candidatos)
        {
            // Só o mais alto da hierarquia: os filhos vão junto.
            bool paiTambem = false;
            for (Transform p = t.parent; p != null; p = p.parent)
            {
                if (candidatos.Contains(p))
                {
                    paiTambem = true;
                    break;
                }
            }

            if (!paiTambem)
            {
                movidos.Add(t);
            }
        }

        foreach (Transform t in movidos)
        {
            Undo.RecordObject(t, "Empurrar Forja");
            t.position += Vector3.forward * deslocamento;
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }

        movidos.Sort((a, b) => string.CompareOrdinal(Caminho(a), Caminho(b)));
        return movidos;
    }

    internal static bool Movivel(Transform t, Transform portao)
    {
        if (t == portao || t.name == SafetyFloorName || t is RectTransform ||
            t.GetComponentInParent<Canvas>(true) != null ||
            t.GetComponent<Camera>() != null ||
            t.GetComponent<NavMeshSurface>() != null ||
            t.GetComponentInParent<PlayerMovement>(true) != null)
        {
            return false;
        }

        Light luz = t.GetComponent<Light>();
        return luz == null || luz.type != LightType.Directional;
    }

    internal static void AumentarPisoDeSeguranca(float deslocamento, StringBuilder relatorio)
    {
        GameObject piso = Encontrar(SafetyFloorName);
        if (piso == null)
        {
            return;
        }

        Transform t = piso.transform;
        Undo.RecordObject(t, "Aumentar Piso_Seguranca");
        float escalaZ = t.lossyScale.z;
        if (Mathf.Abs(escalaZ) < 0.0001f)
        {
            return;
        }

        // Estende só a borda norte.
        Vector3 local = t.localScale;
        local.z += deslocamento * (local.z / escalaZ);
        t.localScale = local;
        t.position += Vector3.forward * (deslocamento * 0.5f);
        relatorio.AppendLine($"{SafetyFloorName} estendido {deslocamento:F1} m para o norte.");
    }

    internal static void RefazerNavMesh(Scene cena, StringBuilder relatorio)
    {
        NavMeshSurface surface = null;
        foreach (GameObject r in cena.GetRootGameObjects())
        {
            surface = r.GetComponentInChildren<NavMeshSurface>(true);
            if (surface != null)
            {
                break;
            }
        }

        if (surface == null)
        {
            relatorio.AppendLine("ATENÇÃO: nenhum NavMeshSurface na cena; refaça o NavMesh (Aula 3 > Alinhar Pilares e Refazer NavMesh da Forja).");
            return;
        }

        Undo.RecordObject(surface, "Refazer NavMesh");
        surface.BuildNavMesh();
        EditorUtility.SetDirty(surface);
        if (surface.navMeshData != null)
        {
            EditorUtility.SetDirty(surface.navMeshData);
        }

        relatorio.AppendLine($"NavMesh refeito em '{surface.name}'.");
    }

    internal static GameObject Encontrar(string nome)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded)
            {
                continue;
            }

            foreach (GameObject r in s.GetRootGameObjects())
            {
                foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == nome)
                    {
                        return t.gameObject;
                    }
                }
            }
        }

        return null;
    }

    internal static bool Medir(GameObject obj, out Bounds b)
    {
        b = default;
        Collider c = obj.GetComponent<Collider>();
        if (c != null && c.enabled && !c.isTrigger)
        {
            b = c.bounds;
            return true;
        }

        Renderer r = obj.GetComponent<Renderer>();
        if (r != null)
        {
            b = r.bounds;
            return true;
        }

        return false;
    }

    internal static string Caminho(Transform t)
    {
        return t.parent == null ? t.name : Caminho(t.parent) + "/" + t.name;
    }
}
