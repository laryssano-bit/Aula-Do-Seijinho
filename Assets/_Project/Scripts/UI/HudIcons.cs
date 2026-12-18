using UnityEngine;
using UnityEngine.UI;

// Ícones ao lado das barras do Bip: coração (vida) e raio (stamina).
// As artes ficam em Resources/UI; para trocar, basta substituir o PNG.
// Usado pelo BipStaminaBar, que monta o HUD ao carregar a cena.
public static class HudIcons
{
    public const string HealthPath = "UI/Icone_Vida";
    public const string StaminaPath = "UI/Icone_Stamina";

    // Põe o ícone à esquerda da barra, centralizado na altura dela.
    // "coluna" é a largura reservada, para os ícones ficarem alinhados entre si.
    public static void Criar(RectTransform barra, string caminho, float tamanho, float coluna, float espaco)
    {
        Sprite sprite = Carregar(caminho);
        if (sprite == null)
        {
            Debug.LogWarning($"Ícone do HUD não encontrado em Resources/{caminho}.", barra);
            return;
        }

        GameObject obj = new GameObject("Icone", typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(barra, false);
        RectTransform r = (RectTransform)obj.transform;
        r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = Vector2.one * tamanho;
        r.anchoredPosition = new Vector2(-(espaco + coluna * 0.5f), 0f);

        Image imagem = obj.GetComponent<Image>();
        imagem.sprite = sprite;
        imagem.preserveAspect = true;
        imagem.raycastTarget = false;
    }

    private static Sprite Carregar(string caminho)
    {
        Sprite sprite = Resources.Load<Sprite>(caminho);
        if (sprite != null)
        {
            return sprite;
        }

        // PNG importado como textura comum (padrão do projeto 3D).
        Texture2D textura = Resources.Load<Texture2D>(caminho);
        return textura != null
            ? Sprite.Create(textura, new Rect(0f, 0f, textura.width, textura.height), new Vector2(0.5f, 0.5f))
            : null;
    }
}
