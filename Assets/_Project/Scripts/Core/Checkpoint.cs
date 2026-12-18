using UnityEngine;

// Diz se o Bip já tem um ponto de retorno (a entrada da Forja Carmesim, marcada
// pelo PlayerRespawn). Jogo novo começa sem ponto.
public static class Checkpoint
{
    public static bool HasPoint;

    // O Play do Editor está sem Reload Domain: zera a cada Play.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Zerar()
    {
        HasPoint = false;
    }
}
