using UnityEngine;
using UnityEngine.InputSystem;

// Roda depois dos scripts do Bip (movimento, combate, animação) para usar a
// posição final do quadro e não tremer.
[DefaultExecutionOrder(500)]
public class PlayerCameraFollow : MonoBehaviour
{
    [Header("Alvo")]
    public Transform target;
    public float followDistance = 6f;
    public float followHeight = 2.8f;
    public float lookHeight = 1.4f;

    [Header("Zoom")]
    public float zoomSpeed = 1f;
    public float minFollowDistance = 2f;
    public float maxFollowDistance = 12f;

    [Header("Suavização")]
    public float positionSmoothTime = 0.12f;
    public float directionSmoothTime = 0.1f;
    public float rotationSpeed = 12f;

    [Header("Controle por mouse")]
    public float mouseSensitivity = 0.12f;
    public float minPitch = -15f;
    public float maxPitch = 65f;

    [Header("Câmera sobre o ombro (mira travada)")]
    [Tooltip("Câmera atrás do ombro do Bip; o mouse (cursor travado) e o analógico direito miram, e o Bip sempre olha para a mira.")]
    public bool overShoulder = true;
    public float shoulderDistance = 2.6f;
    [Tooltip("Deslocamento para a direita (ombro direito).")]
    public float shoulderOffset = 0.7f;
    [Tooltip("Altura do ponto de giro, em fração da altura do Bip.")]
    public float shoulderPivotHeight = 0.9f;
    public float minShoulderDistance = 1.5f;
    public float maxShoulderDistance = 5f;
    public float shoulderMinPitch = -35f;
    public float shoulderMaxPitch = 60f;
    [Tooltip("Graus por segundo com o analógico direito.")]
    public float gamepadLookSpeed = 140f;
    public float collisionRadius = 0.2f;

    // Verdadeiro com a câmera no ombro e o jogo rodando (sem menus): a mira fica
    // no centro da tela e o Bip vira para onde a câmera aponta.
    public static bool MiraTravada { get; private set; }

    private float alturaDoBip = -1f;
    private float pivoAltura;
    private float distanciaLivre = -1f;
    private float distanciaVel;

    private Vector3 positionVelocity;
    private float yaw;
    private float pitch;
    private bool initialized;
    private bool reportedInvalidTarget;

    private void OnEnable()
    {
        if (Application.isPlaying)
        {
            AtualizarCursor();
        }
    }

    private void OnDisable()
    {
        LiberarCursor();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
        {
            AtualizarCursor();
        }
        else
        {
            LiberarCursor();
        }
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            target = EncontrarAlvoDoBip();
            if (target == null)
            {
                return;
            }

            initialized = false;
        }

        if (target == transform)
        {
            if (!reportedInvalidTarget)
            {
                Debug.LogError("PlayerCameraFollow não pode usar o próprio transform como alvo. Remova-o do personagem e use-o na Main Camera.", this);
                reportedInvalidTarget = true;
            }

            enabled = false;
            return;
        }

        AjustarZoomComScroll();
        AtualizarCursor();
        if (overShoulder)
        {
            // O alvo precisa ser a raiz do Bip (CharacterController), não um osso
            // ou o modelo animado, que balançam a cada passo.
            PlayerMovement raiz = target.GetComponentInParent<PlayerMovement>();
            if (raiz != null && raiz.transform != target)
            {
                target = raiz.transform;
                initialized = false;
            }

            DesligarCinemachine();
            AtualizarOmbro();
            return;
        }

        MiraTravada = false;
        if (!initialized)
        {
            InicializarOrbit();
        }

        AtualizarOrbitComMouse();

        Vector3 lookPoint = target.position + Vector3.up * lookHeight;
        Quaternion orbitRotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 desiredPosition = lookPoint + orbitRotation * Vector3.back * followDistance;

        if (!initialized)
        {
            transform.position = desiredPosition;
            transform.rotation = Quaternion.LookRotation(lookPoint - desiredPosition, Vector3.up);
            initialized = true;
            return;
        }

        transform.position = Vector3.SmoothDamp(
            transform.position,
            desiredPosition,
            ref positionVelocity,
            positionSmoothTime);

        Vector3 lookDirection = lookPoint - transform.position;
        if (lookDirection.sqrMagnitude > 0.001f)
        {
            Quaternion desiredRotation = Quaternion.LookRotation(lookDirection, Vector3.up);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                desiredRotation,
                1f - Mathf.Exp(-rotationSpeed * Time.deltaTime));
        }
    }

    // Câmera sobre o ombro direito do Bip, com a mira travada no centro da tela.
    // O mouse (cursor travado) e o analógico direito giram a câmera; a câmera
    // olha exatamente para onde mira (sem atraso), e o PlayerMovement vira o Bip
    // para essa direção.
    private void AtualizarOmbro()
    {
        if (!initialized)
        {
            yaw = target.eulerAngles.y;
            pitch = 10f;
        }

        bool jogando = MenusFechados();
        MiraTravada = jogando;
        Vector2 toque = TouchLookArea.Consumir(); // lido sempre, para não acumular nos menus
        if (jogando)
        {
            yaw += toque.x;
            pitch -= toque.y;
            if (Mouse.current != null && Application.isFocused && !TouchControls.Ativo)
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                yaw += delta.x * mouseSensitivity;
                pitch -= delta.y * mouseSensitivity;
            }

            if (Gamepad.current != null)
            {
                Vector2 stick = Gamepad.current.rightStick.ReadValue();
                yaw += stick.x * gamepadLookSpeed * Time.deltaTime;
                pitch -= stick.y * gamepadLookSpeed * Time.deltaTime;
            }
        }

        pitch = Mathf.Clamp(pitch, shoulderMinPitch, shoulderMaxPitch);
        Quaternion giro = Quaternion.Euler(pitch, yaw, 0f);

        if (alturaDoBip < 0f)
        {
            alturaDoBip = MedirAlturaDoBip();
        }

        // Horizontal preso ao Bip (sem atraso, que dava tremor ao correr e girar);
        // só a altura é suavizada, para degraus e o "quique" do chão.
        float alturaAlvo = target.position.y + alturaDoBip * shoulderPivotHeight;
        pivoAltura = initialized
            ? Mathf.Lerp(pivoAltura, alturaAlvo, 1f - Mathf.Exp(-15f * Time.deltaTime))
            : alturaAlvo;
        Vector3 pivo = new Vector3(target.position.x, pivoAltura, target.position.z);
        Vector3 ombro = pivo + giro * Vector3.right * shoulderOffset;
        ombro = OmbroLivre(pivo, ombro);

        // Distância até paredes: aproxima rápido, afasta devagar (sem "pulos").
        float livre = DistanciaLivre(ombro, giro * Vector3.back, shoulderDistance);
        if (!initialized || distanciaLivre < 0f || livre < distanciaLivre)
        {
            distanciaLivre = livre;
            distanciaVel = 0f;
        }
        else
        {
            distanciaLivre = Mathf.SmoothDamp(distanciaLivre, livre, ref distanciaVel, 0.25f);
        }

        transform.SetPositionAndRotation(ombro + giro * Vector3.back * distanciaLivre, giro);
        initialized = true;
    }

    // Usado por cinemáticas: ao devolver a câmera, ela já mira nesta direção.
    public void ApontarPara(Vector3 direcao, float novoPitch = 10f)
    {
        direcao.y = 0f;
        if (direcao.sqrMagnitude > 0.0001f)
        {
            yaw = Quaternion.LookRotation(direcao, Vector3.up).eulerAngles.y;
        }

        pitch = novoPitch;
    }

    // O Cinemachine (free-look e mira antiga) brigava com esta câmera, movendo-a
    // duas vezes por quadro. Com a câmera no ombro, ele fica desligado.
    private void DesligarCinemachine()
    {
        var brain = GetComponent<Unity.Cinemachine.CinemachineBrain>();
        if (brain != null && brain.enabled)
        {
            brain.enabled = false;
        }
    }

    private Vector3 OmbroLivre(Vector3 pivo, Vector3 ombro)
    {
        Vector3 ateOmbro = ombro - pivo;
        float d = ateOmbro.magnitude;
        if (d < 0.001f)
        {
            return ombro;
        }

        float livre = DistanciaLivre(pivo, ateOmbro / d, d);
        return pivo + ateOmbro / d * livre;
    }

    // Distância livre numa direção, ignorando o Bip, personagens (inimigos,
    // chefe) e objetos com física (pulsos, baterias), que faziam a câmera pular.
    private float DistanciaLivre(Vector3 origem, Vector3 direcao, float maxima)
    {
        float livre = maxima;
        int n = Physics.SphereCastNonAlloc(origem, collisionRadius, direcao, acertos, maxima,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = acertos[i].collider;
            if (c == null || acertos[i].distance <= 0f || DoBip(c) || Ignorar(c))
            {
                continue;
            }

            livre = Mathf.Min(livre, acertos[i].distance);
        }

        return Mathf.Clamp(livre - 0.05f, Mathf.Min(0.3f, maxima), maxima);
    }

    private readonly RaycastHit[] acertos = new RaycastHit[16];

    private static bool Ignorar(Collider c)
    {
        return c.attachedRigidbody != null ||
               c is CharacterController ||
               c.GetComponentInParent<Health>() != null ||
               c.GetComponentInParent<UnityEngine.AI.NavMeshAgent>() != null;
    }

    private bool DoBip(Collider colisor)
    {
        return colisor != null && target != null && colisor.transform.IsChildOf(target);
    }

    private float MedirAlturaDoBip()
    {
        bool achou = false;
        Bounds b = default;
        foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
        {
            if (!(r is SkinnedMeshRenderer || r is MeshRenderer) || r.GetComponentInParent<Canvas>() != null)
            {
                continue;
            }

            if (!achou)
            {
                b = r.bounds;
                achou = true;
            }
            else
            {
                b.Encapsulate(r.bounds);
            }
        }

        return achou ? Mathf.Clamp(b.max.y - target.position.y, 0.5f, 4f) : lookHeight;
    }

    // Sem pausa, Game Over, Vitória ou diálogo aberto.
    private static bool MenusFechados()
    {
        return !PauseMenuHud.BloqueiaComandos && !GameOverScreen.Showing && !VictoryScreen.Showing &&
               !(DialogueUI.Instance != null && DialogueUI.Instance.Busy);
    }

    private void AtualizarOrbitComMouse()
    {
        if (Mouse.current == null || !Application.isFocused ||
            !Mouse.current.rightButton.isPressed ||
            (DialogueUI.Instance != null && DialogueUI.Instance.Busy))
        {
            return;
        }

        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        yaw += mouseDelta.x * mouseSensitivity;
        pitch = Mathf.Clamp(pitch - mouseDelta.y * mouseSensitivity, minPitch, maxPitch);
    }

    private void InicializarOrbit()
    {
        yaw = target.eulerAngles.y;
        pitch = Mathf.Atan2(followHeight - lookHeight, Mathf.Max(followDistance, 0.001f)) * Mathf.Rad2Deg;

        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
    }

    private Transform EncontrarAlvoDoBip()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        Transform fallback = null;
        foreach (GameObject player in players)
        {
            PlayerMovement movement = player.GetComponent<PlayerMovement>();
            if (movement != null && movement.enabled)
            {
                return movement.transform;
            }

            PlayerMovement[] childMovements = player.GetComponentsInChildren<PlayerMovement>(true);
            foreach (PlayerMovement childMovement in childMovements)
            {
                if (childMovement.enabled)
                {
                    return childMovement.transform;
                }
            }

            if (fallback == null)
            {
                fallback = player.transform;
            }
        }

        return fallback;
    }

    private void AtualizarCursor()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        // Mira travada: cursor preso no centro e escondido; com menus abertos, livre.
        bool travar = overShoulder && Application.isFocused && MenusFechados() && !TouchControls.Ativo;
        Cursor.lockState = travar ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !travar;
    }

    private static void LiberarCursor()
    {
        MiraTravada = false;
        if (!Application.isPlaying)
        {
            return;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void AjustarZoomComScroll()
    {
        if (Mouse.current == null)
        {
            return;
        }

        float scrollY = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(scrollY) < 0.01f)
        {
            return;
        }

        float passos = Mathf.Abs(scrollY) >= 10f ? scrollY / 120f : scrollY;
        if (overShoulder)
        {
            shoulderDistance = Mathf.Clamp(shoulderDistance - passos * zoomSpeed * 0.5f, minShoulderDistance, maxShoulderDistance);
            return;
        }

        followDistance = Mathf.Clamp(
            followDistance - passos * zoomSpeed,
            minFollowDistance,
            maxFollowDistance);
    }
}
