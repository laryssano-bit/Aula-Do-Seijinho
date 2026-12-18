using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Painel de créditos: monta o texto a partir do CreditsData e rola para cima
// sozinho; ao terminar, recomeça. Voltar, Esc ou B (controle) fecham e devolvem
// o menu. O MainMenu liga e desliga este objeto.
public class CreditsPanel : MonoBehaviour
{
    [Header("Conteúdo")]
    public CreditsData data;

    [Header("Rolagem")]
    [Tooltip("Velocidade da rolagem (unidades da tela de 1080 por segundo).")]
    public float scrollSpeed = 60f;

    [Header("Aparência")]
    public Color titleColor = new Color(0.35f, 0.9f, 1f, 1f);
    [Tooltip("Tamanho do título da seção em relação às linhas (%).")]
    public int titleSize = 130;

    [Header("Referências")]
    public MainMenu menu;
    public Button backButton;
    public RectTransform viewport;
    public TMP_Text text;

    private float posicao;

    private void Awake()
    {
        if (menu == null || viewport == null || text == null)
        {
            Debug.LogError("CreditsPanel precisa de MainMenu, Viewport e Text.", this);
            enabled = false;
            return;
        }

        if (backButton != null)
        {
            backButton.onClick.AddListener(menu.CloseCredits);
        }
    }

    // Cada vez que abre: texto atualizado e rolagem do começo.
    private void OnEnable()
    {
        if (viewport == null || text == null)
        {
            return;
        }

        text.text = MontarTexto();
        // Começa com o topo no meio da área, para já haver algo para ler.
        Posicionar(-viewport.rect.height * 0.5f);
    }

    private void Update()
    {
        bool voltar = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                      (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        if (voltar)
        {
            menu.CloseCredits();
            return;
        }

        float nova = posicao + scrollSpeed * Time.unscaledDeltaTime;
        // Passou tudo: volta a entrar por baixo.
        Posicionar(nova > text.preferredHeight ? -viewport.rect.height : nova);
    }

    // 0 = topo do texto no topo da área; negativo = mais abaixo.
    private void Posicionar(float y)
    {
        posicao = y;
        text.rectTransform.anchoredPosition = new Vector2(0f, y);
    }

    private string MontarTexto()
    {
        if (data == null)
        {
            Debug.LogWarning("CreditsPanel sem CreditsData: ligue o Credits.asset no campo Data.", this);
            return "";
        }

        string cor = ColorUtility.ToHtmlStringRGB(titleColor);
        StringBuilder sb = new StringBuilder();
        foreach (CreditsData.Section secao in data.sections)
        {
            if (sb.Length > 0)
            {
                sb.Append("\n\n");
            }

            sb.Append($"<size={titleSize}%><b><color=#{cor}>{secao.title}</color></b></size>");
            foreach (string linha in secao.lines)
            {
                sb.Append('\n').Append(linha);
            }
        }

        return sb.ToString();
    }
}
