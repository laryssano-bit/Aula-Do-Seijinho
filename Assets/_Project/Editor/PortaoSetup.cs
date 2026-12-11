using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Bip_project > Portão do Pátio > Criar Portão do Pátio
// Fecha a entrada do Pátio das Sentinelas (vão entre Muro_Norte_Oeste e
// Muro_Norte_Leste) com uma grade (PatioGate) e põe, do lado da Vila, o cristal
// de treino do Pulso de Luz (PulseTrainingTarget). A grade só abre depois que
// o Bip ganha o Pulso do Lumen e acerta o cristal.
public static class PortaoSetup
{
    private const string GateName = "Portao_Patio";
    private const string TargetName = "Cristal_Treino";
    private const string LumenName = "Arcano Lumen";
    private const string Folder = "Assets/_Project/Art/Portao";
    private const string MetalPath = Folder + "/Portao_Metal.mat";
    private const string CrystalPath = Folder + "/Cristal_Treino.mat";
    private const string StonePath = Folder + "/Pedestal_Pedra.mat";

    [MenuItem("Bip_project/Portão do Pátio/Criar Portão do Pátio")]
    private static void CriarPortao()
    {
        if (!MedirEntrada(out Vector3 centro, out Vector3 dir, out float largura, out float altura,
                out Transform pai, out Scene cenaDoPatio, out string origem))
        {
            return;
        }

        float chao = centro.y;

        // "frente" aponta para a Vila: o lado onde o Bip começa.
        Vector3 frente = Vector3.Cross(dir, Vector3.up).normalized;
        Transform bip = EncontrarBip();
        Vector3 referencia = bip != null ? bip.position : Vector3.zero;
        if (Vector3.Dot(referencia - centro, frente) < 0f)
        {
            frente = -frente;
        }

        Undo.SetCurrentGroupName("Criar Portão do Pátio");
        int grupo = Undo.GetCurrentGroup();

        ApagarExistente(GateName);
        ApagarExistente(TargetName);

        Material metal = CriarMaterial(MetalPath, new Color(0.18f, 0.19f, 0.22f), Color.black, 0.8f);
        Material cristal = CriarMaterial(CrystalPath, new Color(0.3f, 0.8f, 1f), new Color(0.3f, 0.8f, 1f) * 1.5f, 0f);
        Material pedra = CriarMaterial(StonePath, new Color(0.35f, 0.34f, 0.33f), Color.black, 0f);

        PatioGate portao = CriarGrade(centro, dir, frente, largura, altura, metal, pai);
        PulseTrainingTarget alvo = CriarCristal(centro, dir, frente, largura, chao, cristal, pedra, pai);
        if (pai == null && cenaDoPatio.IsValid())
        {
            SceneManager.MoveGameObjectToScene(portao.gameObject, cenaDoPatio);
            SceneManager.MoveGameObjectToScene(alvo.gameObject, cenaDoPatio);
        }
        Undo.RecordObject(portao, "Ligar cristal ao portão");
        portao.trainingTarget = alvo;

        string avisoLumen = ConferirLumen(centro, dir, frente, chao);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(portao.gameObject.scene);
        Selection.activeGameObject = portao.gameObject;

        Debug.Log(
            $"Portão do Pátio criado ({origem}): vão de {largura:F1} m x {altura:F1} m. " +
            $"Cristal de treino do lado da Vila (3 acertos do Pulso abrem o portão).{avisoLumen}",
            portao);
        EditorUtility.DisplayDialog(
            "Portão do Pátio",
            "Portão e cristal de treino criados.\n\n" +
            "1. Fale com o Arcano Lumen para ganhar o Pulso de Luz.\n" +
            "2. Acerte o cristal 3 vezes com o Pulso (Q ou clique).\n" +
            "3. O portão desce e libera o Pátio das Sentinelas.\n" +
            avisoLumen + "\n\nSalve a cena (Ctrl+S).",
            "OK");
    }

    // Acha o vão da entrada do Pátio. Ordem:
    // 1) Muro_Norte_Oeste + Muro_Norte_Leste (procurados em todas as cenas abertas,
    //    inclusive desativados);
    // 2) objeto selecionado na Hierarchy (o portão vai para onde ele está);
    // 3) borda do Chao_Patio voltada para o Chao_Corredor.
    // Se nada disso existir, oferece abrir a SampleScene e tenta de novo.
    private static bool MedirEntrada(out Vector3 centro, out Vector3 dir, out float largura, out float altura,
        out Transform pai, out Scene cena, out string origem)
    {
        for (int tentativa = 0; tentativa < 2; tentativa++)
        {
            GameObject oeste = Encontrar("Muro_Norte_Oeste");
            GameObject leste = Encontrar("Muro_Norte_Leste");
            if (oeste != null && leste != null &&
                Medir(oeste, out Bounds bOeste) && Medir(leste, out Bounds bLeste) &&
                VaoEntreMuros(bOeste, bLeste, out centro, out dir, out largura, out altura))
            {
                pai = oeste.transform.parent;
                cena = oeste.scene;
                origem = "vão entre Muro_Norte_Oeste e Muro_Norte_Leste";
                return true;
            }

            GameObject selecionado = Selection.activeGameObject;
            if (selecionado != null && selecionado.scene.IsValid() &&
                selecionado.GetComponentInParent<PatioGate>(true) == null &&
                selecionado.GetComponentInParent<PulseTrainingTarget>(true) == null)
            {
                bool usar = EditorUtility.DisplayDialog(
                    "Portão do Pátio",
                    "Não encontrei os muros da entrada do Pátio (Muro_Norte_Oeste e Muro_Norte_Leste).\n\n" +
                    $"Criar o portão onde está o objeto selecionado, \"{selecionado.name}\"? " +
                    "Ele fica de frente para o lado onde o Bip começa, com 8 m de largura.",
                    "Criar aqui",
                    "Cancelar");
                if (!usar)
                {
                    break;
                }

                centro = selecionado.transform.position;
                dir = selecionado.transform.right;
                dir.y = 0f;
                dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.right;
                largura = 8f;
                altura = 3f;
                pai = selecionado.transform.parent;
                cena = selecionado.scene;
                origem = $"posição de {selecionado.name}";
                return true;
            }

            GameObject chaoPatio = Encontrar("Chao_Patio");
            GameObject chaoCorredor = Encontrar("Chao_Corredor");
            if (chaoPatio != null && chaoCorredor != null &&
                Medir(chaoPatio, out Bounds bPatio) && Medir(chaoCorredor, out Bounds bCorredor))
            {
                // A entrada fica na borda do pátio que encosta no corredor.
                Vector3 ate = bCorredor.center - bPatio.center;
                ate.y = 0f;
                bool eixoZ = Mathf.Abs(ate.z) >= Mathf.Abs(ate.x);
                Vector3 normal = eixoZ ? new Vector3(0f, 0f, Mathf.Sign(ate.z)) : new Vector3(Mathf.Sign(ate.x), 0f, 0f);
                centro = bPatio.center + Vector3.Scale(normal, bPatio.extents);
                if (eixoZ)
                {
                    centro.x = bCorredor.center.x;
                }
                else
                {
                    centro.z = bCorredor.center.z;
                }

                centro.y = bPatio.max.y;
                dir = Vector3.Cross(Vector3.up, normal).normalized;
                largura = Mathf.Max(6f, ExtensaoNaDirecao(bCorredor, dir) * 2f + 2f);
                altura = 3f;
                pai = chaoPatio.transform.parent;
                cena = chaoPatio.scene;
                origem = "borda do Chao_Patio voltada para o corredor (muros não encontrados)";
                return true;
            }

            if (tentativa == 0 && !AbrirSampleScene())
            {
                break;
            }
        }

        centro = dir = Vector3.zero;
        largura = altura = 0f;
        pai = null;
        cena = default;
        origem = string.Empty;
        EditorUtility.DisplayDialog(
            "Portão do Pátio",
            "Não encontrei a entrada do Pátio das Sentinelas nas cenas abertas " +
            $"(cena ativa: {SceneManager.GetActiveScene().name}).\n\n" +
            "Abra a SampleScene, ou selecione na Hierarchy um objeto no lugar do portão e rode o menu de novo.",
            "OK");
        return false;
    }

    private static bool VaoEntreMuros(Bounds bOeste, Bounds bLeste,
        out Vector3 centro, out Vector3 dir, out float largura, out float altura)
    {
        dir = bLeste.center - bOeste.center;
        dir.y = 0f;
        centro = Vector3.zero;
        largura = altura = 0f;
        if (dir.sqrMagnitude < 0.01f)
        {
            Debug.LogError("Muro_Norte_Oeste e Muro_Norte_Leste estão no mesmo lugar; não consigo medir o vão.");
            return false;
        }

        dir.Normalize();
        Vector3 bordaOeste = bOeste.center + dir * ExtensaoNaDirecao(bOeste, dir);
        Vector3 bordaLeste = bLeste.center - dir * ExtensaoNaDirecao(bLeste, dir);
        largura = Vector3.Dot(bordaLeste - bordaOeste, dir);
        if (largura < 1f)
        {
            Debug.LogError($"O vão entre Muro_Norte_Oeste e Muro_Norte_Leste é pequeno demais ({largura:F2} m).");
            return false;
        }

        altura = Mathf.Max(1.5f, Mathf.Max(bOeste.size.y, bLeste.size.y));
        centro = (bordaOeste + bordaLeste) * 0.5f;
        centro.y = Mathf.Min(bOeste.min.y, bLeste.min.y);
        return true;
    }

    private static bool AbrirSampleScene()
    {
        const string caminho = "Assets/Scenes/SampleScene.unity";
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(caminho) == null || SceneManager.GetSceneByPath(caminho).isLoaded)
        {
            return false;
        }

        bool abrir = EditorUtility.DisplayDialog(
            "Portão do Pátio",
            $"A cena aberta ({SceneManager.GetActiveScene().name}) não tem o Pátio das Sentinelas.\n\nAbrir a SampleScene?",
            "Abrir SampleScene",
            "Cancelar");
        if (!abrir || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return false;
        }

        EditorSceneManager.OpenScene(caminho, OpenSceneMode.Single);
        return true;
    }

    [MenuItem("Bip_project/Portão do Pátio/Criar Portão do Pátio", true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    internal static PatioGate CriarGrade(
        Vector3 centro, Vector3 dir, Vector3 frente, float largura, float altura, Material metal, Transform pai)
    {
        GameObject raiz = new GameObject(GateName);
        Undo.RegisterCreatedObjectUndo(raiz, "Criar portão");
        if (pai != null)
        {
            raiz.transform.SetParent(pai, true);
        }

        raiz.transform.SetPositionAndRotation(centro, Quaternion.LookRotation(frente, Vector3.up));
        raiz.transform.localScale = Vector3.one;
        // Escala do pai (se houver) não deforma a grade.
        Vector3 escalaPai = raiz.transform.lossyScale;
        raiz.transform.localScale = new Vector3(1f / escalaPai.x, 1f / escalaPai.y, 1f / escalaPai.z);

        // Moldura fixa: dois postes e a viga de cima (não bloqueiam o vão).
        Peca("Poste_Oeste", raiz.transform, new Vector3(-largura * 0.5f - 0.25f, altura * 0.5f + 0.25f, 0f),
            new Vector3(0.6f, altura + 0.5f, 0.8f), metal, true);
        Peca("Poste_Leste", raiz.transform, new Vector3(largura * 0.5f + 0.25f, altura * 0.5f + 0.25f, 0f),
            new Vector3(0.6f, altura + 0.5f, 0.8f), metal, true);
        Peca("Viga", raiz.transform, new Vector3(0f, altura + 0.3f, 0f),
            new Vector3(largura + 1.1f, 0.4f, 0.8f), metal, false);

        // Grade móvel: barras verticais + travessas, com um collider só.
        GameObject grade = new GameObject("Grade");
        grade.transform.SetParent(raiz.transform, false);
        int barras = Mathf.Max(3, Mathf.RoundToInt(largura / 0.7f));
        float passo = largura / barras;
        for (int i = 0; i < barras; i++)
        {
            float x = -largura * 0.5f + passo * (i + 0.5f);
            Peca($"Barra_{i + 1:00}", grade.transform, new Vector3(x, altura * 0.5f, 0f),
                new Vector3(0.14f, altura, 0.14f), metal, false);
            // Ponta afiada na base de cada barra.
            GameObject ponta = Peca($"Ponta_{i + 1:00}", grade.transform, new Vector3(x, 0.05f, 0f),
                new Vector3(0.18f, 0.18f, 0.18f), metal, false);
            ponta.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
        }

        foreach (float h in new[] { 0.35f, 0.65f, 0.95f })
        {
            Peca($"Travessa_{h:0.00}", grade.transform, new Vector3(0f, altura * h, 0f),
                new Vector3(largura, 0.12f, 0.1f), metal, false);
        }

        BoxCollider bloqueio = grade.AddComponent<BoxCollider>();
        bloqueio.center = new Vector3(0f, altura * 0.5f, 0f);
        bloqueio.size = new Vector3(largura, altura, 0.4f);

        // Sentinelas e chefe não planejam rotas através da grade fechada.
        NavMeshObstacle obstaculo = raiz.AddComponent<NavMeshObstacle>();
        obstaculo.shape = NavMeshObstacleShape.Box;
        obstaculo.center = new Vector3(0f, altura * 0.5f, 0f);
        obstaculo.size = new Vector3(largura, altura, 0.6f);
        obstaculo.carving = true;

        PatioGate portao = raiz.AddComponent<PatioGate>();
        portao.grade = grade.transform;
        portao.openDepth = altura + 0.3f;
        portao.hintHeight = altura + 1.4f;
        return portao;
    }

    private static PulseTrainingTarget CriarCristal(
        Vector3 centro, Vector3 dir, Vector3 frente, float largura, float chao,
        Material cristal, Material pedra, Transform pai)
    {
        // Do lado da Vila, um pouco à frente e ao lado do caminho.
        float lado = Mathf.Min(2.2f, largura * 0.5f - 0.5f);
        Vector3 posicao = centro + frente * 7f + dir * lado;
        posicao.y = AlturaDoChao(posicao, chao);

        GameObject raiz = new GameObject(TargetName);
        Undo.RegisterCreatedObjectUndo(raiz, "Criar cristal de treino");
        if (pai != null)
        {
            raiz.transform.SetParent(pai, true);
        }

        raiz.transform.SetPositionAndRotation(posicao, Quaternion.LookRotation(frente, Vector3.up));
        Vector3 escalaPai = raiz.transform.lossyScale;
        raiz.transform.localScale = new Vector3(1f / escalaPai.x, 1f / escalaPai.y, 1f / escalaPai.z);

        GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pedestal.name = "Pedestal";
        pedestal.transform.SetParent(raiz.transform, false);
        pedestal.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        pedestal.transform.localScale = new Vector3(0.7f, 0.5f, 0.7f);
        pedestal.GetComponent<Renderer>().sharedMaterial = pedra;

        // Losango: cubo girado 45° nos dois eixos. Collider sólido (não trigger),
        // na layer Default: é o que o projétil do Pulso precisa para acertar.
        GameObject pivo = new GameObject("Cristal");
        pivo.transform.SetParent(raiz.transform, false);
        pivo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
        GameObject forma = GameObject.CreatePrimitive(PrimitiveType.Cube);
        forma.name = "Forma";
        forma.transform.SetParent(pivo.transform, false);
        forma.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
        forma.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
        forma.GetComponent<Renderer>().sharedMaterial = cristal;
        forma.GetComponent<BoxCollider>().size = Vector3.one * 1.6f; // alvo mais fácil de acertar

        Light luz = pivo.AddComponent<Light>();
        luz.type = LightType.Point;
        luz.color = new Color(0.4f, 0.9f, 1f);
        luz.range = 4f;
        luz.intensity = 2f;

        PulseTrainingTarget alvo = raiz.AddComponent<PulseTrainingTarget>();
        alvo.crystal = pivo.transform;
        return alvo;
    }

    // Se o Lumen estiver do lado de dentro do Pátio, o Bip nunca chegaria até
    // ele com o portão fechado: oferece trazê-lo para o lado da Vila.
    private static string ConferirLumen(Vector3 centro, Vector3 dir, Vector3 frente, float chao)
    {
        GameObject lumen = Encontrar(LumenName);
        if (lumen == null)
        {
            return "\nAviso: não encontrei o Arcano Lumen na cena; o Pulso de Luz vem da conversa com ele.";
        }

        if (Vector3.Dot(lumen.transform.position - centro, frente) > 0.5f)
        {
            return string.Empty; // já está do lado da Vila
        }

        bool mover = EditorUtility.DisplayDialog(
            "Portão do Pátio",
            "O Arcano Lumen está do lado de dentro do Pátio. Com o portão fechado o Bip não chega até ele " +
            "e não ganha o Pulso de Luz.\n\nMover o Lumen para perto do portão, do lado da Vila?",
            "Mover",
            "Deixar onde está");
        if (!mover)
        {
            return "\nAviso: o Lumen ficou dentro do Pátio; o tutorial não pode ser concluído assim.";
        }

        Vector3 posicao = centro + frente * 9f - dir * 2.5f;
        posicao.y = AlturaDoChao(posicao, chao);
        Undo.RecordObject(lumen.transform, "Mover Lumen para fora do Pátio");
        lumen.transform.position = posicao;
        lumen.transform.rotation = Quaternion.LookRotation(frente, Vector3.up);
        return "\nO Arcano Lumen foi movido para o lado da Vila, perto do portão.";
    }

    private static GameObject Peca(string nome, Transform pai, Vector3 posicao, Vector3 tamanho, Material material, bool comCollider)
    {
        GameObject peca = GameObject.CreatePrimitive(PrimitiveType.Cube);
        peca.name = nome;
        peca.transform.SetParent(pai, false);
        peca.transform.localPosition = posicao;
        peca.transform.localScale = tamanho;
        peca.GetComponent<Renderer>().sharedMaterial = material;
        if (!comCollider)
        {
            Object.DestroyImmediate(peca.GetComponent<Collider>());
        }

        return peca;
    }

    private static float AlturaDoChao(Vector3 posicao, float padrao)
    {
        Physics.SyncTransforms();
        Vector3 origem = new Vector3(posicao.x, padrao + 5f, posicao.z);
        foreach (RaycastHit hit in Physics.RaycastAll(origem, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
        {
            Renderer r = hit.collider.GetComponent<Renderer>();
            if (r != null && r.enabled)
            {
                return hit.point.y; // ignora o Piso_Seguranca invisível
            }
        }

        return padrao;
    }

    private static float ExtensaoNaDirecao(Bounds b, Vector3 dir)
    {
        return Mathf.Abs(dir.x) * b.extents.x + Mathf.Abs(dir.z) * b.extents.z;
    }

    // Bounds no mundo, mesmo com renderer ou collider desligados.
    private static bool Medir(GameObject objeto, out Bounds bounds)
    {
        Renderer r = objeto.GetComponent<Renderer>();
        if (r != null && r.enabled && r.bounds.size.sqrMagnitude > 0.0001f)
        {
            bounds = r.bounds;
            return true;
        }

        Collider c = objeto.GetComponent<Collider>();
        if (c != null && c.enabled && c.bounds.size.sqrMagnitude > 0.0001f)
        {
            bounds = c.bounds;
            return true;
        }

        MeshFilter filtro = objeto.GetComponent<MeshFilter>();
        Bounds local = filtro != null && filtro.sharedMesh != null
            ? filtro.sharedMesh.bounds
            : new Bounds(Vector3.zero, Vector3.one); // cubo padrão do greybox
        bounds = new Bounds(objeto.transform.TransformPoint(local.center), Vector3.zero);
        Vector3 e = local.extents;
        for (int i = 0; i < 8; i++)
        {
            Vector3 canto = new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
            bounds.Encapsulate(objeto.transform.TransformPoint(local.center + canto));
        }

        return bounds.size.sqrMagnitude > 0.0001f;
    }

    // Procura em todas as cenas abertas, inclusive objetos desativados.
    // Dá preferência à cena ativa; ignora maiúsculas e espaços nas pontas.
    private static GameObject Encontrar(string nome)
    {
        GameObject achado = null;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene cena = SceneManager.GetSceneAt(i);
            if (!cena.isLoaded)
            {
                continue;
            }

            foreach (GameObject raiz in cena.GetRootGameObjects())
            {
                foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                {
                    if (!string.Equals(t.name.Trim(), nome, System.StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (cena == SceneManager.GetActiveScene())
                    {
                        return t.gameObject;
                    }

                    if (achado == null)
                    {
                        achado = t.gameObject;
                    }
                }
            }
        }

        return achado;
    }

    private static Transform EncontrarBip()
    {
        foreach (PlayerMovement movimento in Object.FindObjectsByType<PlayerMovement>(FindObjectsInactive.Include))
        {
            Transform raiz = BipLocator.FindRoot(movimento.transform);
            if (raiz != null)
            {
                return raiz;
            }
        }

        return null;
    }

    private static void ApagarExistente(string nome)
    {
        GameObject existente;
        while ((existente = Encontrar(nome)) != null)
        {
            Undo.DestroyObjectImmediate(existente);
        }
    }

    private static Material CriarMaterial(string caminho, Color cor, Color emissao, float metalico)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (material != null)
        {
            return material;
        }

        if (!AssetDatabase.IsValidFolder(Folder))
        {
            AssetDatabase.CreateFolder("Assets/_Project/Art", "Portao");
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        material = new Material(shader);
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", cor);
        }

        material.color = cor;
        if (material.HasProperty("_Metallic"))
        {
            material.SetFloat("_Metallic", metalico);
        }

        if (emissao.maxColorComponent > 0f && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetColor("_EmissionColor", emissao);
        }

        AssetDatabase.CreateAsset(material, caminho);
        AssetDatabase.SaveAssets();
        return material;
    }
}
