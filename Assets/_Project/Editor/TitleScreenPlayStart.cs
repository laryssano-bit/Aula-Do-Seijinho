using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Faz o Play do Editor começar sempre pela tela de título (MainMenu), como na
// build, mesmo com a SampleScene aberta. Ligado por padrão; dá para desligar
// em Bip_project > Menu > Play Começa pela Tela de Título (para testar uma
// cena direto).
[InitializeOnLoad]
public static class TitleScreenPlayStart
{
    private const string TitleScenePath = "Assets/Scenes/MainMenu.unity";
    private const string MenuPath = "Bip_project/Menu/Play Começa pela Tela de Título";
    private const string PrefKey = "bip.playPelaTelaDeTitulo";

    static TitleScreenPlayStart()
    {
        // Espera o Editor terminar de carregar os assets antes de procurar a cena.
        EditorApplication.delayCall += Aplicar;
        // Confere de novo a cada Play (a cena pode ter sido criada depois).
        EditorApplication.playModeStateChanged += estado =>
        {
            if (estado == PlayModeStateChange.ExitingEditMode)
            {
                Aplicar();
            }
        };
    }

    private static bool Ligado
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    private static void Aplicar()
    {
        // Com o menu da beta aberto, o Play testa ele mesmo.
        bool menuDaBeta = EditorSceneManager.GetActiveScene().path == BetaSetup.ScenePath;
        if (!Ligado || menuDaBeta)
        {
            EditorSceneManager.playModeStartScene = null;
            return;
        }

        SceneAsset titulo = AssetDatabase.LoadAssetAtPath<SceneAsset>(TitleScenePath);
        if (titulo == null)
        {
            EditorSceneManager.playModeStartScene = null;
            Debug.LogWarning(
                $"Tela de título não encontrada em {TitleScenePath}. " +
                "Rode Bip_project > Menu > Criar Menu Principal para criá-la.");
            return;
        }

        EditorSceneManager.playModeStartScene = titulo;
    }

    [MenuItem(MenuPath)]
    private static void Alternar()
    {
        Ligado = !Ligado;
        Aplicar();
        Debug.Log(Ligado
            ? "Play do Editor começa pela tela de título (MainMenu)."
            : "Play do Editor começa pela cena aberta.");
    }

    [MenuItem(MenuPath, true)]
    private static bool ValidarAlternar()
    {
        Menu.SetChecked(MenuPath, Ligado);
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }
}
