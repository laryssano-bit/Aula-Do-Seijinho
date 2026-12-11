using UnityEngine;

public static class QuestFlags
{
    public static bool HasLightPulse;
    // Bip acertou o cristal de treino com o Pulso de Luz: abre o portão do pátio.
    public static bool PulseTutorialDone;
    public static bool BossDefeated;
    // Chave escondida no labirinto: abre o portão no fim dele (antes da Forja).
    public static bool HasMazeKey;
    // Treinamento da vila (testar cada comando): libera a saída da vila.
    public static bool VillageTutorialDone;

    // O Play do Editor está sem Reload Domain: sem isto o progresso de uma
    // partida de teste passava para a próxima (portão já aberto, Pulso liberado).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Zerar()
    {
        HasLightPulse = false;
        PulseTutorialDone = false;
        BossDefeated = false;
        HasMazeKey = false;
        VillageTutorialDone = false;
    }
}
