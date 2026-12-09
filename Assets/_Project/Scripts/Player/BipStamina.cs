using UnityEngine;
using UnityEngine.SceneManagement;

// Stamina do Bip: correr (Shift) gasta aos poucos e cada dash gasta um pedaço.
// Sem gastar por um instante, ela recarrega. Zerada, o Bip fica "exausto":
// não corre nem dá dash até recuperar um pouco.
// Instala-se sozinha no Bip ao carregar a cena; a barra fica no BipStaminaBar.
public class BipStamina : MonoBehaviour
{
    [Header("Stamina")]
    public float maxStamina = 100f;
    [Tooltip("Gasto por segundo correndo.")]
    public float sprintCostPerSecond = 18f;
    [Tooltip("Gasto de cada dash.")]
    public float dashCost = 25f;
    [Tooltip("Recarga por segundo.")]
    public float regenPerSecond = 22f;
    [Tooltip("Espera depois de gastar antes de começar a recarregar.")]
    public float regenDelay = 0.7f;
    [Tooltip("Exausto (stamina zerada): só volta a correr/dar dash a partir desta fração.")]
    [Range(0f, 1f)] public float recoverFraction = 0.3f;

    public float Current { get; private set; }
    public float Fraction => maxStamina > 0f ? Current / maxStamina : 0f;
    public bool Exhausted { get; private set; }
    // Momento da última tentativa sem stamina suficiente (a barra pisca).
    public float LastDeniedTime { get; private set; } = -10f;

    private float recargaEm;

    public static BipStamina Of(Component c)
    {
        if (c == null)
        {
            return null;
        }

        Transform raiz = BipLocator.FindRoot(c.transform);
        return raiz != null ? raiz.GetComponent<BipStamina>() : c.GetComponentInParent<BipStamina>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        Transform raiz = BipLocator.FindRoot();
        if (raiz != null && raiz.GetComponent<CharacterController>() != null && raiz.GetComponent<BipStamina>() == null)
        {
            raiz.gameObject.AddComponent<BipStamina>();
        }
    }

    private void Awake()
    {
        Current = maxStamina;
    }

    public bool CanSprint => !Exhausted && Current > 0f;

    // Correndo: gasta proporcional ao tempo. Devolve falso se acabou.
    public bool ConsumeSprint(float deltaTime)
    {
        if (!CanSprint)
        {
            return false;
        }

        Gastar(sprintCostPerSecond * deltaTime);
        return true;
    }

    // Dash: só sai se houver stamina para ele inteiro.
    public bool TryDash()
    {
        if (Exhausted || Current < dashCost)
        {
            LastDeniedTime = Time.time;
            return false;
        }

        Gastar(dashCost);
        return true;
    }

    // Avisa a barra (pisca) quando o jogador tenta correr sem stamina.
    public void Deny()
    {
        LastDeniedTime = Time.time;
    }

    public void Refill()
    {
        Current = maxStamina;
        Exhausted = false;
    }

    private void Gastar(float quanto)
    {
        Current = Mathf.Max(0f, Current - quanto);
        recargaEm = Time.time + regenDelay;
        if (Current <= 0f)
        {
            Exhausted = true;
        }
    }

    private void Update()
    {
        if (Time.time >= recargaEm && Current < maxStamina)
        {
            Current = Mathf.Min(maxStamina, Current + regenPerSecond * Time.deltaTime);
        }

        if (Exhausted && Fraction >= recoverFraction)
        {
            Exhausted = false;
        }
    }
}
