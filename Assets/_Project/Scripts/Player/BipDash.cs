using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Dash do Bip: uma investida curta e rápida para desviar de ataques.
// - Ctrl esquerdo (teclado) ou RB (controle), ação "Dash" do Input System.
// - Vai na direção em que o jogador está andando (relativa à câmera); parado,
//   vai para a frente do Bip.
// - Durante a investida o Bip fica invulnerável (esquiva de golpes, espinhos e
//   tiros) e deixa um rastro de luz ciano.
// Instala-se sozinho no Bip ao carregar a cena, sem precisar mexer na cena.
public class BipDash : MonoBehaviour
{
    [Header("Investida")]
    public float distance = 8f;
    public float duration = 0.26f;
    public float cooldown = 0.8f;
    [Tooltip("Invulnerabilidade extra depois da investida.")]
    public float extraInvulnerability = 0.08f;

    [Header("Rastro")]
    public Color trailColor = new Color(0.36f, 0.9f, 1f, 0.8f);

    public bool Dashing { get; private set; }
    public float CooldownRemaining => Mathf.Max(0f, proximoDash - Time.time);

    private CharacterController controller;
    private PlayerMovement movement;
    private Health health;
    private InputAction dashAction;
    private InputAction moveAction;
    private TrailRenderer rastro;
    private BipDashAnimation animacao;
    private float proximoDash;
    private float alturaDoRastro = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        Transform raiz = BipLocator.FindRoot();
        if (raiz != null && raiz.GetComponent<CharacterController>() != null && raiz.GetComponent<BipDash>() == null)
        {
            raiz.gameObject.AddComponent<BipDash>();
        }
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        movement = GetComponent<PlayerMovement>();
        health = BipLocator.FindHealth(transform);
        if (InputSystem.actions != null)
        {
            dashAction = InputSystem.actions.FindAction("Dash");
            moveAction = InputSystem.actions.FindAction("Move");
        }

        if (controller != null)
        {
            alturaDoRastro = controller.height * 0.55f;
        }

        CriarRastro();
    }

    private void OnDisable()
    {
        if (Dashing)
        {
            TerminarDash();
        }
    }

    private void Update()
    {
        if (Dashing || Time.time < proximoDash || !ApertouDash() || !PodeDarDash())
        {
            return;
        }

        // Cada dash gasta stamina; sem o suficiente, não sai (a barra pisca).
        BipStamina stamina = BipStamina.Of(this);
        if (stamina != null && !stamina.TryDash())
        {
            return;
        }

        StartCoroutine(Investida(DirecaoDoDash()));
    }

    private bool ApertouDash()
    {
        if (dashAction != null)
        {
            return dashAction.WasPressedThisFrame();
        }

        // Sem a ação no asset (ainda não reimportado): teclas diretas.
        return (Keyboard.current != null && Keyboard.current.leftCtrlKey.wasPressedThisFrame) ||
               (Gamepad.current != null && Gamepad.current.rightShoulder.wasPressedThisFrame);
    }

    private bool PodeDarDash()
    {
        if (controller == null || !controller.enabled || (movement != null && !movement.enabled))
        {
            return false;
        }

        if (health != null && health.Current <= 0)
        {
            return false;
        }

        BipDeathAnimation morte = GetComponent<BipDeathAnimation>();
        if (morte != null && morte.Playing)
        {
            return false;
        }

        return !PauseMenuHud.BloqueiaComandos && !GameOverScreen.Showing && !VictoryScreen.Showing &&
               !(DialogueUI.Instance != null && DialogueUI.Instance.Busy);
    }

    private Vector3 DirecaoDoDash()
    {
        Vector2 entrada = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        Camera cam = Camera.main;
        if (entrada.sqrMagnitude > 0.04f && cam != null)
        {
            Vector3 frente = cam.transform.forward;
            frente.y = 0f;
            Vector3 direita = cam.transform.right;
            direita.y = 0f;
            Vector3 dir = frente.normalized * entrada.y + direita.normalized * entrada.x;
            if (dir.sqrMagnitude > 0.001f)
            {
                return dir.normalized;
            }
        }

        Vector3 adiante = transform.forward;
        adiante.y = 0f;
        return adiante.sqrMagnitude > 0.001f ? adiante.normalized : Vector3.forward;
    }

    private bool deixouInvulneravel;

    private IEnumerator Investida(Vector3 direcao)
    {
        Dashing = true;
        proximoDash = Time.time + duration + cooldown;

        // Invulnerável durante a investida (só desliga depois se foi o dash que ligou).
        deixouInvulneravel = health != null && !health.invulnerable;
        if (deixouInvulneravel)
        {
            health.invulnerable = true;
        }

        if (rastro != null)
        {
            rastro.Clear();
            rastro.emitting = true;
        }

        // Animação: corpo abaixa e inclina na direção do dash.
        if (animacao == null)
        {
            animacao = GetComponent<BipDashAnimation>();
            if (animacao == null)
            {
                animacao = gameObject.AddComponent<BipDashAnimation>();
            }
        }

        if (animacao != null)
        {
            animacao.Play(direcao, duration);
        }

        float velocidade = distance / Mathf.Max(0.01f, duration);
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            if (controller == null || !controller.enabled)
            {
                break;
            }

            // Desacelera um pouco no fim para não parecer um teletransporte.
            float k = 1f - 0.5f * Mathf.Clamp01(t / duration);
            controller.Move(direcao * (velocidade * k * Time.deltaTime));
            yield return null;
        }

        if (rastro != null)
        {
            rastro.emitting = false;
        }

        Dashing = false;
        yield return new WaitForSeconds(extraInvulnerability);
        LiberarInvulnerabilidade();
    }

    private void TerminarDash()
    {
        StopAllCoroutines();
        Dashing = false;
        if (animacao != null)
        {
            animacao.Stop();
        }
        if (rastro != null)
        {
            rastro.emitting = false;
        }

        LiberarInvulnerabilidade();
    }

    private void LiberarInvulnerabilidade()
    {
        if (deixouInvulneravel && health != null)
        {
            health.invulnerable = false;
        }

        deixouInvulneravel = false;
    }

    // Rastro de luz na altura do peito, que só aparece durante o dash.
    private void CriarRastro()
    {
        GameObject obj = new GameObject("Rastro_Dash");
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = Vector3.up * alturaDoRastro;

        rastro = obj.AddComponent<TrailRenderer>();
        rastro.time = 0.25f;
        rastro.minVertexDistance = 0.05f;
        rastro.widthCurve = new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 0f));
        rastro.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rastro.receiveShadows = false;
        rastro.emitting = false;

        Gradient cor = new Gradient();
        cor.SetKeys(
            new[] { new GradientColorKey(trailColor, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(trailColor.a, 0f), new GradientAlphaKey(0f, 1f) });
        rastro.colorGradient = cor;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        if (shader != null)
        {
            Material mat = new Material(shader);
            if (mat.HasProperty("_Surface"))
            {
                // Transparente aditivo: brilho de luz.
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 2f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }

            mat.color = Color.white;
            rastro.material = mat;
        }
    }
}
