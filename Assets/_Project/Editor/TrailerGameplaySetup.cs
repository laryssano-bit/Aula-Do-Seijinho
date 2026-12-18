using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu do modo trailer: dá Play na SampleScene com o TrailerDirector ligado,
// que joga sozinho e grava os planos em Trailer/Gameplay. O save do editor
// (PlayerPrefs bip.save.*) é guardado antes e restaurado no fim.
public static class TrailerGameplaySetup
{
    private const string CenaDoJogo = "Assets/Scenes/SampleScene.unity";
    private const string Backup = "bip.trailer.backupPrefs";

    private static readonly string[] Chaves =
    {
        "bip.save.existe", "bip.save.cena", "bip.save.x", "bip.save.y", "bip.save.z", "bip.save.giro",
        "bip.save.pulso", "bip.save.tutorial", "bip.save.chefe", "bip.save.chave", "bip.save.treinoVila",
        MazeKey.CelulaPref
    };

    [MenuItem("Bip_project/Trailer/Gravar Gameplay do Trailer")]
    private static void Gravar()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Trailer] Saia do Play antes de gravar.");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        if (EditorSceneManager.GetActiveScene().path != CenaDoJogo)
        {
            EditorSceneManager.OpenScene(CenaDoJogo);
        }

        GuardarSave();
        SessionState.SetBool(TrailerDirector.FlagSessao, true);
        Debug.Log("[Trailer] Gravando o gameplay. Não mexa no mouse nem no teclado até o Play parar sozinho.");
        EditorApplication.EnterPlaymode();
    }

    // Linha de comando (sem abrir o editor):
    // Unity.exe -batchmode -projectPath <projeto> -executeMethod TrailerGameplaySetup.GravarSemJanela
    // Grava sem a UI de tela e fecha o Unity no fim.
    public static void GravarSemJanela()
    {
        EditorSceneManager.OpenScene(CenaDoJogo);
        GuardarSave();
        SessionState.SetBool(TrailerDirector.FlagSessao, true);
        SessionState.SetBool(FlagLote, true);
        Debug.Log("[Trailer] Gravação sem janela iniciada.");
        EditorApplication.EnterPlaymode();
    }

    private const string FlagLote = "bip.trailer.lote";

    [MenuItem("Bip_project/Trailer/Abrir Pasta dos Vídeos")]
    private static void AbrirPasta()
    {
        string pasta = Path.GetFullPath(Path.Combine(Application.dataPath, "..", TrailerDirector.PastaPadrao));
        Directory.CreateDirectory(pasta);
        EditorUtility.RevealInFinder(pasta);
    }

    [InitializeOnLoadMethod]
    private static void Registrar()
    {
        EditorApplication.playModeStateChanged -= AoMudarModo;
        EditorApplication.playModeStateChanged += AoMudarModo;
    }

    private static void AoMudarModo(PlayModeStateChange mudanca)
    {
        if (mudanca != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(TrailerDirector.FlagSessao, false))
        {
            return;
        }

        SessionState.SetBool(TrailerDirector.FlagSessao, false);
        RestaurarSave();
        Debug.Log("[Trailer] Fim da gravação. Menu Bip_project > Trailer > Abrir Pasta dos Vídeos.");
        if (SessionState.GetBool(FlagLote, false))
        {
            SessionState.SetBool(FlagLote, false);
            EditorApplication.Exit(0);
        }
    }

    // Cada chave vira "nome|tipo|valor" ("-" = não existia).
    private static void GuardarSave()
    {
        var linhas = new System.Collections.Generic.List<string>();
        foreach (string chave in Chaves)
        {
            if (!PlayerPrefs.HasKey(chave))
            {
                linhas.Add(chave + "|-|");
                continue;
            }

            // PlayerPrefs não diz o tipo: tenta string, depois float/int.
            string s = PlayerPrefs.GetString(chave, "\u0001");
            if (s != "\u0001")
            {
                linhas.Add(chave + "|s|" + s);
            }
            else if (chave.EndsWith(".x") || chave.EndsWith(".y") || chave.EndsWith(".z") || chave.EndsWith(".giro"))
            {
                linhas.Add(chave + "|f|" + PlayerPrefs.GetFloat(chave).ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            }
            else
            {
                linhas.Add(chave + "|i|" + PlayerPrefs.GetInt(chave));
            }
        }

        SessionState.SetString(Backup, string.Join("\n", linhas));
    }

    private static void RestaurarSave()
    {
        string dados = SessionState.GetString(Backup, "");
        if (string.IsNullOrEmpty(dados))
        {
            return;
        }

        foreach (string linha in dados.Split('\n'))
        {
            string[] p = linha.Split(new[] { '|' }, 3);
            if (p.Length < 3)
            {
                continue;
            }

            switch (p[1])
            {
                case "-": PlayerPrefs.DeleteKey(p[0]); break;
                case "s": PlayerPrefs.SetString(p[0], p[2]); break;
                case "f": PlayerPrefs.SetFloat(p[0], float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture)); break;
                case "i": PlayerPrefs.SetInt(p[0], int.Parse(p[2])); break;
            }
        }

        PlayerPrefs.Save();
        SessionState.EraseString(Backup);
    }
}
