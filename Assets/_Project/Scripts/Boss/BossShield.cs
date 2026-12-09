using UnityEngine;

// Defesa do escudo do Imperador Rubro: com a guarda alta (BossController.ShieldUp),
// golpes corpo a corpo e Pulsos de Luz que chegam pela frente são bloqueados
// (sem dano), com um clarão dourado no escudo. Pelas costas/lados ou nas
// aberturas (Recuperar, Atordoado, Espinhos, Invocação) o dano passa normal.
// O atordoamento do Pulso no Recuperar continua funcionando (lá a guarda está baixa).
public static class BossShield
{
    private static float ultimoAviso;

    // Verdadeiro se o ataque vindo de "origem" foi bloqueado pelo escudo do dono de "alvo".
    public static bool Blocks(Health alvo, Vector3 origem)
    {
        if (alvo == null)
        {
            return false;
        }

        BossController chefe = alvo.GetComponentInParent<BossController>();
        if (chefe == null || !chefe.ShieldUp || alvo.invulnerable || alvo.Current <= 0)
        {
            return false;
        }

        Vector3 paraAtaque = origem - chefe.transform.position;
        paraAtaque.y = 0f;
        Vector3 frente = chefe.transform.forward;
        frente.y = 0f;
        if (paraAtaque.sqrMagnitude < 0.0001f || frente.sqrMagnitude < 0.0001f)
        {
            return false;
        }

        if (Vector3.Angle(frente, paraAtaque) > chefe.shieldAngle)
        {
            return false; // veio pelo lado ou pelas costas
        }

        Clarao(chefe, origem);
        if (chefe.debugCombat && Time.time - ultimoAviso > 0.3f)
        {
            ultimoAviso = Time.time;
            Debug.Log($"{chefe.name}: escudo bloqueou o ataque do Bip (ataque pela frente com a guarda alta).", chefe);
        }

        return true;
    }

    // Clarão dourado na frente do escudo, entre o chefe e o ataque.
    private static void Clarao(BossController chefe, Vector3 origem)
    {
        Vector3 centro = chefe.transform.position;
        Vector3 direcao = origem - centro;
        direcao.y = 0f;
        direcao = direcao.sqrMagnitude > 0.0001f ? direcao.normalized : chefe.transform.forward;
        Vector3 ponto = centro + direcao * (chefe.BodyRadius() + 0.3f);
        ponto.y = origem.y;

        GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        flash.name = "Escudo_Bloqueio";
        Object.Destroy(flash.GetComponent<Collider>());
        flash.transform.position = ponto;
        flash.AddComponent<ShieldFlash>();
    }

    private class ShieldFlash : MonoBehaviour
    {
        private const float Duracao = 0.25f;
        private float inicio;
        private Renderer render;
        private MaterialPropertyBlock bloco;

        private void Awake()
        {
            inicio = Time.time;
            render = GetComponent<Renderer>();
            bloco = new MaterialPropertyBlock();
        }

        private void Update()
        {
            float t = (Time.time - inicio) / Duracao;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.4f, t);
            Color cor = Color.Lerp(new Color(1f, 0.9f, 0.4f), new Color(1f, 0.5f, 0.1f), t);
            render.GetPropertyBlock(bloco);
            bloco.SetColor("_BaseColor", cor);
            bloco.SetColor("_Color", cor);
            bloco.SetColor("_EmissionColor", cor * 4f * (1f - t));
            render.SetPropertyBlock(bloco);
        }
    }
}
