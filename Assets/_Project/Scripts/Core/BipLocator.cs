using UnityEngine;

// Um único lugar para achar o Bip e a vida dele. Na cena, o Bip tem dois
// PlayerMovement aninhados (Bip e Bip/Bip_Player) e o Health fica no filho;
// sentinelas e barra de vida precisam concordar sobre qual Health é o do Bip.
public static class BipLocator
{
    // Raiz do Bip: o PlayerMovement mais alto da hierarquia (o objeto que se move).
    public static Transform FindRoot(Transform hint = null)
    {
        if (hint == null || hint.GetComponentInParent<PlayerMovement>(true) == null)
        {
            PlayerMovement[] movements = Object.FindObjectsByType<PlayerMovement>();
            hint = movements.Length > 0 ? movements[0].transform : hint;
        }

        if (hint == null)
        {
            return null;
        }

        Transform root = hint;
        for (Transform current = hint; current != null; current = current.parent)
        {
            if (current.GetComponent<PlayerMovement>() != null)
            {
                root = current;
            }
        }

        return root;
    }

    // Health que recebe o dano: o da raiz, ou o primeiro nos filhos.
    public static Health FindHealth(Transform root = null)
    {
        root = root != null ? root : FindRoot();
        if (root == null)
        {
            return null;
        }

        Health health = root.GetComponent<Health>();
        return health != null ? health : root.GetComponentInChildren<Health>(true);
    }
}
