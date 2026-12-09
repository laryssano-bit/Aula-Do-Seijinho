using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Preparação da build do Bip:
// - "Verificar Projeto para Build" confere compilação, cenas, scripts
//   faltando, Bip, diálogo, Lumen e o Imperador Rubro, e limpa a interação
//   aplicada por engano em chão/prédios (ex.: Chao_Vila).
// - "Gerar Build Windows" roda a verificação e, sem erros, gera a build em
//   Builds/Windows (a pasta Builds já é ignorada pelo Git).
public static class BuildSetup
{
    private const string BuildFolder = "Builds/Windows";
    private const float MaxCharacterWidth = 4f;

    [MenuItem("Bip_project/Build/Verificar Projeto para Build")]
    private static void VerificarMenu()
    {
        Verificar(out List<string> erros, out List<string> avisos, perguntarLimpeza: true);
        Relatar(erros, avisos, "Verificação da build");
    }

    [MenuItem("Bip_project/Build/Gerar Build Windows")]
    private static void GerarBuildWindows()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        Verificar(out List<string> erros, out List<string> avisos, perguntarLimpeza: true);
        if (erros.Count > 0)
        {
            Relatar(erros, avisos, "Build cancelada");
            return;
        }

        if (EditorSceneManager.GetActiveScene().isDirty &&
            !EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))
        {
            EditorUtility.DisplayDialog("Build", "Salve a cena antes de gerar a build.", "OK");
            return;
        }

        string[] cenas = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        string nome = string.IsNullOrWhiteSpace(PlayerSettings.productName) ? "Bip" : PlayerSettings.productName;
        string caminho = Path.Combine(BuildFolder, nome + ".exe");
        Directory.CreateDirectory(BuildFolder);

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = cenas,
            locationPathName = caminho,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });

        BuildSummary resumo = report.summary;
        string texto =
            $"Resultado: {resumo.result}\n" +
            $"Arquivo: {Path.GetFullPath(caminho)}\n" +
            $"Tamanho: {resumo.totalSize / (1024f * 1024f):F1} MB\n" +
            $"Tempo: {resumo.totalTime.TotalSeconds:F0} s\n" +
            $"Erros: {resumo.totalErrors}, avisos: {resumo.totalWarnings}";
        if (avisos.Count > 0)
        {
            texto += "\n\nAvisos da verificação:\n- " + string.Join("\n- ", avisos);
        }

        if (resumo.result == BuildResult.Succeeded)
        {
            Debug.Log("[Build] Build gerada com sucesso.\n" + texto);
            if (EditorUtility.DisplayDialog("Build gerada", texto, "Abrir pasta", "OK"))
            {
                EditorUtility.RevealInFinder(caminho);
            }
        }
        else
        {
            Debug.LogError("[Build] A build falhou. Veja os erros acima no Console.\n" + texto);
            EditorUtility.DisplayDialog("Build falhou", texto + "\n\nVeja os erros no Console.", "OK");
        }
    }

    [MenuItem("Bip_project/Build/Verificar Projeto para Build", true)]
    [MenuItem("Bip_project/Build/Gerar Build Windows", true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;
    }

    private static void Verificar(out List<string> erros, out List<string> avisos, bool perguntarLimpeza)
    {
        erros = new List<string>();
        avisos = new List<string>();

        // 1. Código compilando.
        if (EditorUtility.scriptCompilationFailed)
        {
            erros.Add("Há erros de compilação nos scripts; corrija-os no Console.");
        }

        // 2. Cenas da build.
        EditorBuildSettingsScene[] cenas = EditorBuildSettings.scenes.Where(s => s.enabled).ToArray();
        if (cenas.Length == 0)
        {
            erros.Add("Nenhuma cena marcada em File > Build Profiles (Scene List).");
        }

        foreach (EditorBuildSettingsScene cena in cenas)
        {
            if (!File.Exists(cena.path))
            {
                erros.Add($"A cena da build não existe mais: {cena.path}");
            }
        }

        Scene ativa = SceneManager.GetActiveScene();
        if (!cenas.Any(c => c.path == ativa.path))
        {
            avisos.Add($"A cena aberta ({ativa.name}) não está na lista de cenas da build.");
        }

        // 3. Scripts faltando na cena aberta.
        int faltando = 0;
        foreach (GameObject raiz in ativa.GetRootGameObjects())
        {
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            {
                faltando += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
            }
        }

        if (faltando > 0)
        {
            avisos.Add($"{faltando} componente(s) com script faltando na cena (aparecem como 'Missing Script').");
        }

        // Menu principal: deve ser a primeira cena da build.
        string primeira = cenas.Length > 0 ? cenas[0].path : "";
        if (!primeira.EndsWith("MainMenu.unity"))
        {
            avisos.Add("O menu principal não é a primeira cena da build " +
                       "(rode Bip_project > Menu > Criar Menu Principal).");
        }

        // Com a cena do menu aberta, as verificações do jogo não se aplicam.
        if (Object.FindObjectsByType<MainMenu>(FindObjectsInactive.Include).Length > 0)
        {
            avisos.Add("Cena do menu aberta: Bip, diálogo, Lumen e chefe não foram verificados " +
                       "(abra a SampleScene e verifique de novo).");
            if (PlayerSettings.companyName == "DefaultCompany")
            {
                avisos.Add("Company Name ainda é 'DefaultCompany' (Project Settings > Player).");
            }

            return;
        }

        // 4. Bip, diálogo e respawn.
        PlayerMovement[] movimentos = Object.FindObjectsByType<PlayerMovement>(FindObjectsInactive.Include);
        if (movimentos.Length == 0)
        {
            erros.Add("Não há Bip (PlayerMovement) na cena.");
        }
        else if (BipLocator.FindHealth(BipLocator.FindRoot(movimentos[0].transform)) == null)
        {
            erros.Add("O Bip não tem Health.");
        }

        DialogueUI[] dialogos = Object.FindObjectsByType<DialogueUI>(FindObjectsInactive.Include);
        if (dialogos.Length != 1)
        {
            erros.Add($"A cena precisa de exatamente 1 DialogueUI (tem {dialogos.Length}).");
        }

        // 5. Interações: limpa as aplicadas em chão/prédios.
        VerificarInteracoes(avisos, perguntarLimpeza);

        // 6. Imperador Rubro.
        BossController[] chefes = Object.FindObjectsByType<BossController>(FindObjectsInactive.Include);
        if (chefes.Length == 0)
        {
            avisos.Add("Não há Imperador Rubro (BossController) na cena.");
        }

        foreach (BossController chefe in chefes)
        {
            if (chefe.spikePrefab == null) erros.Add($"{chefe.name}: falta o prefab dos espinhos (Spike Prefab).");
            if (chefe.guardPrefab == null) erros.Add($"{chefe.name}: falta o prefab da Sentinela (Guard Prefab).");
            if (chefe.corePrefab == null) erros.Add($"{chefe.name}: falta o prefab do núcleo (Core Prefab).");
            if (chefe.summonPoints == null || chefe.summonPoints.Length < 2 || chefe.summonPoints.Any(p => p == null))
            {
                erros.Add($"{chefe.name}: precisa de 2 Summon Points válidos.");
            }

            if (chefe.arena == null && GameObject.Find(chefe.arenaName) == null)
            {
                avisos.Add($"{chefe.name}: arena '{chefe.arenaName}' não encontrada; o chefe poderá sair da Forja.");
            }

            if (chefe.debugCombat)
            {
                avisos.Add($"{chefe.name}: Debug Combat ligado (escreve no log a cada golpe).");
            }
        }

        // 7. Identidade da build.
        if (PlayerSettings.companyName == "DefaultCompany")
        {
            avisos.Add("Company Name ainda é 'DefaultCompany' (Project Settings > Player).");
        }
    }

    private static void VerificarInteracoes(List<string> avisos, bool perguntarLimpeza)
    {
        Interactable[] todos = Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include);
        var errados = new List<Interactable>();
        foreach (Interactable item in todos)
        {
            if (LarguraVisivel(item.gameObject) > MaxCharacterWidth)
            {
                errados.Add(item);
            }
        }

        if (todos.Length - errados.Count == 0 && todos.Length > 0)
        {
            avisos.Add("Nenhum personagem com interação ficou; confira o Lumen.");
        }

        if (errados.Count == 0)
        {
            return;
        }

        string nomes = string.Join(", ", errados.Select(e => e.name));
        bool limpar = perguntarLimpeza && EditorUtility.DisplayDialog(
            "Interação no lugar errado",
            $"A interação (aviso 'Aperte E' e diálogo) está em objeto(s) que não são personagens: {nomes}.\n\n" +
            "Remover o Interactable, o SphereCollider trigger e o Rigidbody que o setup colocou neles?",
            "Remover", "Manter");
        if (!limpar)
        {
            avisos.Add($"Interação em objeto que não é personagem: {nomes}.");
            return;
        }

        Undo.SetCurrentGroupName("Remover interações erradas");
        foreach (Interactable item in errados)
        {
            GameObject obj = item.gameObject;
            Undo.DestroyObjectImmediate(item);
            foreach (SphereCollider esfera in obj.GetComponents<SphereCollider>())
            {
                if (esfera.isTrigger)
                {
                    Undo.DestroyObjectImmediate(esfera);
                }
            }

            Rigidbody corpo = obj.GetComponent<Rigidbody>();
            if (corpo != null && corpo.isKinematic && obj.GetComponent<Joint>() == null)
            {
                Undo.DestroyObjectImmediate(corpo);
            }

            Debug.Log($"[Build] Interação removida de '{obj.name}'.", obj);
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        avisos.Add($"Interação removida de: {nomes}. Salve a cena.");
    }

    private static float LarguraVisivel(GameObject obj)
    {
        bool achou = false;
        Bounds b = default;
        foreach (Renderer r in obj.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || r.GetComponentInParent<Canvas>() != null)
            {
                continue;
            }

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

        return achou ? Mathf.Max(b.size.x, b.size.z) : 0f;
    }

    private static void Relatar(List<string> erros, List<string> avisos, string titulo)
    {
        string texto = erros.Count == 0
            ? "Nenhum erro: o projeto está pronto para a build."
            : "Erros:\n- " + string.Join("\n- ", erros);
        if (avisos.Count > 0)
        {
            texto += "\n\nAvisos:\n- " + string.Join("\n- ", avisos);
        }

        if (erros.Count > 0)
        {
            Debug.LogError($"[Build] {titulo}\n{texto}");
        }
        else
        {
            Debug.Log($"[Build] {titulo}\n{texto}");
        }

        EditorUtility.DisplayDialog(titulo, texto, "OK");
    }
}
