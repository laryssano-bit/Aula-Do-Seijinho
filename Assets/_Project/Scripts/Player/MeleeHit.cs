using System.Collections.Generic;
using UnityEngine;

// Golpe corpo a corpo do Bip, usado por PlayerCombat e PlayerAimCombat.
// Procura em todas as layers (o Imperador Rubro e algumas hitboxes não ficam
// na layer Enemy), ignora o próprio Bip e dá dano uma vez em cada Health tocado.
public static class MeleeHit
{
    private static readonly Collider[] Resultados = new Collider[64];
    private static readonly HashSet<Health> Atingidos = new HashSet<Health>();

    public static int Aplicar(Transform hitPoint, Transform bipRoot, Vector3 tamanho, int dano, bool log, Object contexto)
    {
        if (hitPoint == null)
        {
            Debug.LogError("O golpe do Bip não tem HitPoint configurado.", contexto);
            return 0;
        }

        Vector3 meio = new Vector3(
            Mathf.Max(0.1f, tamanho.x),
            Mathf.Max(0.1f, tamanho.y),
            Mathf.Max(0.1f, tamanho.z)) * 0.5f;

        int total = Physics.OverlapBoxNonAlloc(
            hitPoint.position, meio, Resultados, hitPoint.rotation,
            Physics.AllLayers, QueryTriggerInteraction.Collide);

        Atingidos.Clear();
        int acertos = 0;
        for (int i = 0; i < total; i++)
        {
            Collider colisor = Resultados[i];
            Resultados[i] = null;
            if (colisor == null || (bipRoot != null && colisor.transform.IsChildOf(bipRoot)))
            {
                continue; // o próprio Bip
            }

            Health vida = colisor.GetComponentInParent<Health>();
            if (vida == null || (bipRoot != null && vida.transform.IsChildOf(bipRoot)) || !Atingidos.Add(vida))
            {
                continue;
            }

            // Escudo do Imperador Rubro: golpe pela frente com a guarda alta não passa.
            Vector3 origem = bipRoot != null ? bipRoot.position : hitPoint.position;
            if (BossShield.Blocks(vida, origem))
            {
                if (log)
                {
                    Debug.Log($"Golpe do Bip bloqueado pelo escudo de {vida.name}.", vida);
                }

                acertos++; // acertou o escudo (não é "errou")
                continue;
            }

            int antes = vida.Current;
            vida.TakeDamage(dano);
            acertos++;
            if (log)
            {
                string resultado = vida.Current < antes
                    ? $"{antes} → {vida.Current}"
                    : "sem dano (invulnerável ou já morto)";
                Debug.Log($"Golpe do Bip acertou {vida.name}: {resultado}.", vida);
            }
        }

        if (log && acertos == 0)
        {
            Debug.Log("Golpe do Bip não acertou nenhum personagem.", contexto);
        }

        return acertos;
    }
}
