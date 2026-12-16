using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Menu: Bip_project/Portão do Pátio/Ajustar Portão à Largura do Corredor
// O Portao_Patio foi criado com a largura do vão entre os muros do Pátio, que
// é maior que o corredor. Com a grade aberta sobrava passagem ao lado das
// paredes do corredor, por onde o Bip saía da greybox. Este menu:
//  1) refaz o portão com a largura do Chao_Corredor, centrado nele (mantém o
//     cristal de treino ligado, o requisito e o mesmo pai);
//  2) estica os muros Muro_Norte_Oeste e Muro_Norte_Leste até os postes do
//     portão novo, fechando o vão que sobrou.
// Pode ser rodado de novo sem estragar nada. Ctrl+Z desfaz.
public static class PortaoPatioLarguraSetup
{
    private const string MenuPath = "Bip_project/Portão do Pátio/Ajustar Portão à Largura do Corredor";
    private const string WestWallName = "Muro_Norte_Oeste";
    private const string EastWallName = "Muro_Norte_Leste";
    private const string OldFillWallsName = "Muros_Vao_Portao_Patio";
    // Distância do centro do portão até o centro de cada poste, além de meia largura.
    private const float PostCenterOffset = 0.25f;

    [MenuItem(MenuPath)]
    private static void Ajustar()
    {
        PatioGate portao = EncontrarPortaoDoPatio();
        GameObject corredor = LabirintoSetup.Encontrar("Chao_Corredor");
        GameObject oeste = LabirintoSetup.Encontrar(WestWallName);
        GameObject leste = LabirintoSetup.Encontrar(EastWallName);
        if (portao == null || corredor == null || !LabirintoSetup.Medir(corredor, out Bounds bCorredor))
        {
            EditorUtility.DisplayDialog("Portão do Pátio",
                "Não encontrei o Portao_Patio e o Chao_Corredor. Abra a SampleScene.", "OK");
            return;
        }

        if (oeste == null || leste == null)
        {
            EditorUtility.DisplayDialog("Portão do Pátio",
                $"Não encontrei os muros '{WestWallName}' e '{EastWallName}'.", "OK");
            return;
        }

        BoxCollider bloqueio = portao.grade != null ? portao.grade.GetComponent<BoxCollider>() : null;
        if (bloqueio == null)
        {
            EditorUtility.DisplayDialog("Portão do Pátio", "O Portao_Patio não tem a grade com collider esperada.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Ajustar portão do Pátio");
        int grupo = Undo.GetCurrentGroup();
        var relatorio = new StringBuilder();
        Scene cena = portao.gameObject.scene;

        // Muros de preenchimento de uma versão anterior deste menu: não são mais usados.
        GameObject preenchimentoAntigo = LabirintoSetup.Encontrar(OldFillWallsName);
        if (preenchimentoAntigo != null)
        {
            Undo.DestroyObjectImmediate(preenchimentoAntigo);
        }

        portao = EstreitarPortao(portao, bloqueio, bCorredor, relatorio);

        // Eixo ao longo da grade e largura final do portão.
        Vector3 dir = portao.transform.right;
        dir.y = 0f;
        dir.Normalize();
        BoxCollider grade = portao.grade.GetComponent<BoxCollider>();
        float largura = grade.size.x * portao.transform.lossyScale.x;
        float centroNoEixo = Vector3.Dot(portao.transform.position, dir);

        foreach (GameObject muro in new[] { oeste, leste })
        {
            EsticarAtePoste(muro, dir, centroNoEixo, largura, relatorio);
        }

        Physics.SyncTransforms();
        LabirintoSetup.RefazerNavMesh(cena, relatorio);
        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        Selection.activeGameObject = portao.gameObject;
        Debug.Log(relatorio + "Salve a cena (Ctrl+S).", portao);
        EditorUtility.DisplayDialog("Portão do Pátio", relatorio + "\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // Refaz o portão com a largura do corredor (se ainda for mais largo que ele).
    private static PatioGate EstreitarPortao(PatioGate antigo, BoxCollider bloqueio, Bounds bCorredor,
        StringBuilder relatorio)
    {
        Transform raiz = antigo.transform;
        Vector3 dir = raiz.right;
        dir.y = 0f;
        dir.Normalize();
        Vector3 frente = raiz.forward;
        frente.y = 0f;
        frente.Normalize();

        float larguraAntiga = bloqueio.size.x * raiz.lossyScale.x;
        float altura = bloqueio.size.y * raiz.lossyScale.y;
        float larguraNova = Mathf.Abs(bCorredor.size.x * dir.x) + Mathf.Abs(bCorredor.size.z * dir.z);
        if (larguraNova >= larguraAntiga - 0.1f)
        {
            relatorio.AppendLine($"Portão já tem a largura do corredor ({larguraAntiga:F1} m).");
            return antigo;
        }

        Vector3 centroAntigo = raiz.position;
        Vector3 centroNovo = centroAntigo + dir * Vector3.Dot(bCorredor.center - centroAntigo, dir);
        centroNovo.y = centroAntigo.y;

        Renderer renderer = antigo.GetComponentInChildren<Renderer>(true);
        Material metal = renderer != null ? renderer.sharedMaterial : null;
        Transform pai = raiz.parent;
        Scene cena = raiz.gameObject.scene;
        PulseTrainingTarget cristal = antigo.trainingTarget;
        PatioGate.Requisito requisito = antigo.requisito;
        Undo.DestroyObjectImmediate(antigo.gameObject);

        PatioGate novo = PortaoSetup.CriarGrade(centroNovo, dir, frente, larguraNova, altura, metal, pai);
        if (pai == null)
        {
            SceneManager.MoveGameObjectToScene(novo.gameObject, cena);
        }

        novo.trainingTarget = cristal;
        novo.requisito = requisito;

        // O cristal de treino acompanha o portão (continua dentro do corredor).
        Vector3 deslocamento = centroNovo - centroAntigo;
        if (cristal != null && deslocamento.sqrMagnitude > 0.0001f)
        {
            Undo.RecordObject(cristal.transform, "Mover cristal de treino");
            cristal.transform.position += deslocamento;
        }

        relatorio.AppendLine($"Portão do Pátio: {larguraAntiga:F1} m -> {larguraNova:F1} m (largura do corredor).");
        return novo;
    }

    // Estica o muro ao longo da grade até o centro do poste mais próximo,
    // mantendo a ponta de fora no lugar.
    private static void EsticarAtePoste(GameObject muro, Vector3 dir, float centroNoEixo, float largura,
        StringBuilder relatorio)
    {
        if (!LabirintoSetup.Medir(muro, out Bounds b))
        {
            return;
        }

        float minimo = Vector3.Dot(b.center, dir) - Extensao(b, dir);
        float maximo = Vector3.Dot(b.center, dir) + Extensao(b, dir);
        bool doLadoNegativo = Vector3.Dot(b.center, dir) < centroNoEixo;
        float bordaInterna = doLadoNegativo ? maximo : minimo;
        float alvo = centroNoEixo + (doLadoNegativo ? -1f : 1f) * (largura * 0.5f + PostCenterOffset);
        float acrescimo = doLadoNegativo ? alvo - bordaInterna : bordaInterna - alvo;
        if (acrescimo <= 0.01f)
        {
            relatorio.AppendLine($"{muro.name}: já encosta no portão.");
            return;
        }

        // Eixo local do muro que corre ao longo da grade.
        Transform t = muro.transform;
        Vector3[] eixos = { t.right, t.up, t.forward };
        int eixo = 0;
        for (int i = 1; i < 3; i++)
        {
            if (Mathf.Abs(Vector3.Dot(eixos[i], dir)) > Mathf.Abs(Vector3.Dot(eixos[eixo], dir)))
            {
                eixo = i;
            }
        }

        float comprimento = maximo - minimo;
        Undo.RecordObject(t, "Esticar muro do Pátio");
        Vector3 escala = t.localScale;
        escala[eixo] *= (comprimento + acrescimo) / comprimento;
        t.localScale = escala;
        t.position += dir * ((doLadoNegativo ? 1f : -1f) * acrescimo * 0.5f);
        relatorio.AppendLine($"{muro.name}: esticado {acrescimo:F2} m até o poste do portão.");
    }

    private static float Extensao(Bounds b, Vector3 dir)
    {
        return Mathf.Abs(b.extents.x * dir.x) + Mathf.Abs(b.extents.y * dir.y) + Mathf.Abs(b.extents.z * dir.z);
    }

    private static PatioGate EncontrarPortaoDoPatio()
    {
        foreach (PatioGate p in Object.FindObjectsByType<PatioGate>(FindObjectsInactive.Include))
        {
            if (p.requisito == PatioGate.Requisito.TutorialDoPulso && p.gameObject.scene.IsValid())
            {
                return p;
            }
        }

        return null;
    }
}
