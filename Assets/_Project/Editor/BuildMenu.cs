using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Gera a build da beta: Windows 64 bits em Builds/BIP_Beta_0.9/BIP.exe e o APK
// de teste para Android em Builds/BIP_Beta_0.9_Android/BIP.apk.
// A lista de cenas é só desta build: não muda a de File > Build Profiles.
public static class BuildMenu
{
    private const string MenuPath = "BipRPG/Build/Beta Windows";
    private const string AndroidMenuPath = "BipRPG/Build/Beta Android (APK)";
    private const string ApkPath = "Builds/BIP_Beta_0.9_Android/BIP.apk";
    private const string ExePath = "Builds/BIP_Beta_0.9/BIP.exe";

    private const string MenuScene = "Assets/_Project/Scenes/MainMenu.unity";
    private const string GameScene = "Assets/_Project/Scenes/Main.unity";
    // Neste projeto o jogo está na SampleScene; vale enquanto a Main não existir.
    private const string GameSceneAtual = "Assets/Scenes/SampleScene.unity";

    [MenuItem(MenuPath)]
    private static void GerarWindows()
    {
        if (!Preparar(out string[] cenas))
        {
            return;
        }

        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultIsNativeResolution = true;
        Gerar(cenas, ExePath, BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
    }

    [MenuItem(AndroidMenuPath)]
    private static void GerarAndroid()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
        {
            Parar("Falta o módulo Android deste Unity.\nUnity Hub > Installs > engrenagem > Add modules > " +
                  "Android Build Support (com SDK & NDK Tools e OpenJDK). Depois reabra o projeto.");
            return;
        }

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android &&
            !EditorUtility.DisplayDialog("Beta Android",
                "O projeto vai mudar para Android e converter as texturas. A primeira vez demora bastante.\n\nContinuar?",
                "Continuar", "Cancelar"))
        {
            return;
        }

        if (!Preparar(out string[] cenas))
        {
            return;
        }

        // Celulares atuais (64 bits), sempre deitado, um APK para instalar direto.
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.bip.ultimacentelha");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false; // APK, não projeto do Android Studio
        Gerar(cenas, ApkPath, BuildTargetGroup.Android, BuildTarget.Android);
    }

    // Salva, confere as cenas e define nome e versão (iguais nas duas builds).
    private static bool Preparar(out string[] cenas)
    {
        cenas = null;

        // 1. Salva as cenas abertas.
        if (!EditorSceneManager.SaveOpenScenes())
        {
            Parar("Não consegui salvar as cenas abertas.");
            return false;
        }

        if (EditorUtility.scriptCompilationFailed)
        {
            Parar("Há erros de compilação nos scripts; corrija-os no Console.");
            return false;
        }

        // 2. Cenas, na ordem: menu (0) e jogo (1).
        if (!File.Exists(MenuScene))
        {
            Parar($"Falta a cena {MenuScene}.\nRode BipRPG > Beta > Criar Menu Inicial e tente de novo.");
            return false;
        }

        string jogo = File.Exists(GameScene) ? GameScene : GameSceneAtual;
        if (!File.Exists(jogo))
        {
            Parar($"Falta a cena do jogo: {GameScene}.");
            return false;
        }

        if (jogo != GameScene)
        {
            Debug.LogWarning($"[Build Beta] {GameScene} não existe; usando {jogo} como cena do jogo.");
        }

        cenas = new[] { MenuScene, jogo };

        // 3. Identificação (fica gravada no Project Settings).
        PlayerSettings.productName = "BIP – A Última Centelha";
        PlayerSettings.bundleVersion = "0.9.0-beta";
        EditorUserBuildSettings.development = false;
        return true;
    }

    private static void Gerar(string[] cenas, string arquivo, BuildTargetGroup grupo, BuildTarget alvo)
    {
        AssetDatabase.SaveAssets();

        // 4. Build. BuildOptions.None = sem Development Build.
        string pasta = Path.GetDirectoryName(arquivo);
        Directory.CreateDirectory(pasta);
        BuildReport relatorio = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = cenas,
            locationPathName = arquivo,
            targetGroup = grupo,
            target = alvo,
            options = BuildOptions.None
        });

        // 5. Resultado.
        BuildSummary resumo = relatorio.summary;
        string tempo = $"{(int)resumo.totalTime.TotalMinutes} min {resumo.totalTime.Seconds} s";
        if (resumo.result == BuildResult.Succeeded)
        {
            Debug.Log($"[Build Beta] Deu certo! Tempo: {tempo}. Tamanho: {TamanhoEmMB(pasta):F1} MB. " +
                      $"Arquivo: {Path.GetFullPath(arquivo)}\nCenas: {string.Join(", ", cenas)}");
            EditorUtility.RevealInFinder(arquivo);
        }
        else
        {
            Debug.LogError($"[Build Beta] Não deu certo ({resumo.result}). Tempo: {tempo}. " +
                           $"Erros: {resumo.totalErrors}. Veja os erros acima no Console.");
        }
    }

    [MenuItem(MenuPath, true)]
    [MenuItem(AndroidMenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;
    }

    private static void Parar(string motivo)
    {
        Debug.LogError("[Build Beta] Build não gerada. " + motivo);
        EditorUtility.DisplayDialog("Build da beta", motivo, "OK");
    }

    // Tamanho do que será distribuído (sem as pastas de depuração do Unity).
    private static float TamanhoEmMB(string pasta)
    {
        long bytes = new DirectoryInfo(pasta).GetFiles("*", SearchOption.AllDirectories)
            .Where(f => !f.FullName.Contains("DoNotShip") && !f.FullName.Contains("BackUpThisFolder"))
            .Sum(f => f.Length);
        return bytes / (1024f * 1024f);
    }
}
