using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Menu: Bip_project/Portões/Ajustar Altura dos Portões até o Teto
// Com as paredes altas, o vão de cada portão vai do chão até o teto, mas as
// grades eram mais baixas. Este menu refaz cada portão do mapa (Portao_Patio,
// Portao_Labirinto, Portao_Corredor...) no mesmo lugar, com a mesma largura,
// nome, requisito e cristal de treino, e com a grade ocupando o vão inteiro:
// a viga da moldura encosta no teto. Ao abrir, a grade desce toda para dentro
// do chão, como antes. Ctrl+Z desfaz.
public static class PortaoPatioAlturaSetup
{
    private const string MenuPath = "Bip_project/Portões/Ajustar Altura dos Portões até o Teto";
    // Espaço da viga da moldura entre o topo da grade e o teto
    // (viga com 0,4 m, a 0,3 m acima da grade: topo a 0,5 m).
    private const float BeamClearance = 0.5f;
    // Placa de instruções: abaixo do teto, com folga para o texto.
    private const float HintBelowCeiling = 1.3f;
    // Onde procurar o teto: um pouco à frente e atrás da grade.
    private const float CeilingProbeOffset = 0.8f;
    private const float CeilingProbeRange = 30f;

    [MenuItem(MenuPath)]
    private static void AjustarTodos()
    {
        var portoes = new List<PatioGate>();
        foreach (PatioGate p in Object.FindObjectsByType<PatioGate>(FindObjectsInactive.Include))
        {
            if (p.gameObject.scene.IsValid() && p.grade != null && p.grade.GetComponent<BoxCollider>() != null)
            {
                portoes.Add(p);
            }
        }

        if (portoes.Count == 0)
        {
            EditorUtility.DisplayDialog("Portões", "Nenhum portão encontrado. Abra a SampleScene.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Ajustar altura dos portões");
        int grupo = Undo.GetCurrentGroup();
        var relatorio = new StringBuilder();
        Scene cena = portoes[0].gameObject.scene;

        Physics.SyncTransforms();
        foreach (PatioGate portao in portoes)
        {
            relatorio.AppendLine(AjustarPortao(portao));
        }

        Physics.SyncTransforms();
        LabirintoSetup.RefazerNavMesh(cena, relatorio);
        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(cena);
        Debug.Log(relatorio + "Salve a cena (Ctrl+S).");
        EditorUtility.DisplayDialog("Portões", relatorio + "\nSalve a cena (Ctrl+S).", "OK");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // Refaz um portão com a grade até o teto. Devolve uma linha do relatório.
    private static string AjustarPortao(PatioGate antigo)
    {
        Transform raiz = antigo.transform;
        BoxCollider bloqueio = antigo.grade.GetComponent<BoxCollider>();
        string nome = antigo.gameObject.name;
        float chao = raiz.position.y;
        float alturaDoVao = AlturaDoTeto(antigo) - chao;
        float alturaAntiga = bloqueio.size.y * raiz.lossyScale.y;
        float alturaNova = alturaDoVao - BeamClearance;
        if (alturaNova <= alturaAntiga + 0.05f)
        {
            return $"{nome}: já ocupa o vão até o teto ({alturaAntiga:F1} m).";
        }

        Vector3 dir = raiz.right;
        dir.y = 0f;
        dir.Normalize();
        Vector3 frente = raiz.forward;
        frente.y = 0f;
        frente.Normalize();
        float largura = bloqueio.size.x * raiz.lossyScale.x;
        Renderer renderer = antigo.GetComponentInChildren<Renderer>(true);
        Material metal = renderer != null ? renderer.sharedMaterial : null;
        Transform pai = raiz.parent;
        int ordemNoPai = raiz.GetSiblingIndex();
        Scene cena = raiz.gameObject.scene;
        Vector3 centro = raiz.position;

        // Configurações que o portão novo herda do antigo.
        PulseTrainingTarget cristal = antigo.trainingTarget;
        PatioGate.Requisito requisito = antigo.requisito;
        float distanciaDaChave = antigo.keyOpenDistance;
        float tempoDeAbrir = antigo.openTime;
        bool mostrarPlaca = antigo.showHint;
        float distanciaDaPlaca = antigo.hintDistance;
        Undo.DestroyObjectImmediate(antigo.gameObject);

        PatioGate novo = PortaoSetup.CriarGrade(centro, dir, frente, largura, alturaNova, metal, pai);
        if (pai == null)
        {
            SceneManager.MoveGameObjectToScene(novo.gameObject, cena);
        }
        else
        {
            novo.transform.SetSiblingIndex(ordemNoPai);
        }

        novo.gameObject.name = nome; // Portao_Labirinto / Portao_Corredor mantêm o nome
        novo.trainingTarget = cristal;
        novo.requisito = requisito;
        novo.keyOpenDistance = distanciaDaChave;
        novo.openTime = tempoDeAbrir;
        novo.showHint = mostrarPlaca;
        novo.hintDistance = distanciaDaPlaca;
        novo.hintHeight = Mathf.Min(novo.hintHeight, alturaDoVao - HintBelowCeiling);

        return $"{nome}: grade de {alturaAntiga:F1} m -> {alturaNova:F1} m (vão até o teto: {alturaDoVao:F1} m).";
    }

    // Base do teto acima do portão: o mais baixo que um raio para cima acha
    // logo à frente ou atrás da grade. Sem teto, a altura das paredes da greybox.
    private static float AlturaDoTeto(PatioGate portao)
    {
        Transform t = portao.transform;
        float melhor = float.MaxValue;
        foreach (float lado in new[] { -1f, 1f })
        {
            Vector3 origem = t.position + t.forward * (lado * CeilingProbeOffset) + Vector3.up * 0.5f;
            foreach (RaycastHit h in Physics.RaycastAll(origem, Vector3.up, CeilingProbeRange, ~0,
                         QueryTriggerInteraction.Ignore))
            {
                if (h.transform.IsChildOf(t) || !h.collider.name.StartsWith("Teto"))
                {
                    continue;
                }

                melhor = Mathf.Min(melhor, h.point.y);
            }
        }

        return melhor < float.MaxValue ? melhor : t.position.y + ForjaTetoSetup.AlturaDaGreybox();
    }
}
