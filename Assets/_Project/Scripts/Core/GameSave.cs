using UnityEngine;
using UnityEngine.SceneManagement;

// Progresso do jogo salvo em PlayerPrefs: cena, posição do Bip e QuestFlags.
// - Jogar (NewGame) apaga o progresso e começa do início.
// - Continuar (Continue) carrega a cena salva e põe o Bip onde estava.
// O salvamento é automático (BipAutoSave), adicionado ao Bip em toda cena de jogo.
public static class GameSave
{
    private const string Prefixo = "bip.save.";
    private static bool carregarAoAbrir;

    public static bool HasSave => PlayerPrefs.GetInt(Prefixo + "existe", 0) == 1 &&
                                  !string.IsNullOrEmpty(PlayerPrefs.GetString(Prefixo + "cena", ""));

    public static void NewGame(string cenaDoJogo)
    {
        Apagar();
        QuestFlags.HasLightPulse = false;
        QuestFlags.PulseTutorialDone = false;
        QuestFlags.BossDefeated = false;
        QuestFlags.HasMazeKey = false;
        QuestFlags.VillageTutorialDone = false;
        Checkpoint.HasPoint = false;
        carregarAoAbrir = false;
        SceneManager.LoadScene(cenaDoJogo);
    }

    public static bool Continue()
    {
        if (!HasSave)
        {
            return false;
        }

        carregarAoAbrir = true;
        SceneManager.LoadScene(PlayerPrefs.GetString(Prefixo + "cena"));
        return true;
    }

    public static void Save(Transform bip)
    {
        if (bip == null)
        {
            return;
        }

        Vector3 p = bip.position;
        PlayerPrefs.SetInt(Prefixo + "existe", 1);
        PlayerPrefs.SetString(Prefixo + "cena", bip.gameObject.scene.name);
        PlayerPrefs.SetFloat(Prefixo + "x", p.x);
        PlayerPrefs.SetFloat(Prefixo + "y", p.y);
        PlayerPrefs.SetFloat(Prefixo + "z", p.z);
        PlayerPrefs.SetFloat(Prefixo + "giro", bip.eulerAngles.y);
        PlayerPrefs.SetInt(Prefixo + "pulso", QuestFlags.HasLightPulse ? 1 : 0);
        PlayerPrefs.SetInt(Prefixo + "tutorial", QuestFlags.PulseTutorialDone ? 1 : 0);
        PlayerPrefs.SetInt(Prefixo + "chefe", QuestFlags.BossDefeated ? 1 : 0);
        PlayerPrefs.SetInt(Prefixo + "chave", QuestFlags.HasMazeKey ? 1 : 0);
        PlayerPrefs.SetInt(Prefixo + "treinoVila", QuestFlags.VillageTutorialDone ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static void Apagar()
    {
        foreach (string chave in new[] { "existe", "cena", "x", "y", "z", "giro", "pulso", "tutorial", "chefe", "chave", "treinoVila" })
        {
            PlayerPrefs.DeleteKey(Prefixo + chave);
        }

        // Posição sorteada da chave do labirinto: o próximo jogo sorteia outra.
        PlayerPrefs.DeleteKey(MazeKey.CelulaPref);
        PlayerPrefs.Save();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        Transform bip = BipLocator.FindRoot();
        if (bip == null)
        {
            return; // menu ou cena sem Bip
        }

        if (bip.GetComponent<BipAutoSave>() == null)
        {
            bip.gameObject.AddComponent<BipAutoSave>();
        }

        if (!carregarAoAbrir)
        {
            return;
        }

        carregarAoAbrir = false;
        QuestFlags.HasLightPulse = PlayerPrefs.GetInt(Prefixo + "pulso", 0) == 1;
        QuestFlags.PulseTutorialDone = PlayerPrefs.GetInt(Prefixo + "tutorial", 0) == 1;
        QuestFlags.BossDefeated = PlayerPrefs.GetInt(Prefixo + "chefe", 0) == 1;
        QuestFlags.HasMazeKey = PlayerPrefs.GetInt(Prefixo + "chave", 0) == 1;
        // Saves antigos (sem a chave) com o pátio já liberado contam como treinados.
        QuestFlags.VillageTutorialDone = PlayerPrefs.GetInt(Prefixo + "treinoVila",
            QuestFlags.PulseTutorialDone ? 1 : 0) == 1;

        Vector3 posicao = new Vector3(
            PlayerPrefs.GetFloat(Prefixo + "x"),
            PlayerPrefs.GetFloat(Prefixo + "y"),
            PlayerPrefs.GetFloat(Prefixo + "z"));
        Quaternion giro = Quaternion.Euler(0f, PlayerPrefs.GetFloat(Prefixo + "giro"), 0f);

        CharacterController controle = bip.GetComponent<CharacterController>();
        bool ligado = controle != null && controle.enabled;
        if (ligado)
        {
            controle.enabled = false;
        }

        bip.SetPositionAndRotation(posicao + Vector3.up * 0.1f, giro);
        if (ligado)
        {
            controle.enabled = true;
        }

        Debug.Log($"Jogo carregado: Bip em ({posicao.x:F1}, {posicao.y:F1}, {posicao.z:F1}).", bip);
    }
}
