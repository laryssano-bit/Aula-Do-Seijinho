using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movimento")]
    public float speed = 5f;
    public float sprintMultiplier = 1.5f;

    [Header("Pulo")]
    public float jumpHeight = 1.2f;
    public float gravity = -20f;

    [Header("Agachamento")]
    [Range(0.3f, 1f)]
    public float crouchHeightMultiplier = 0.55f;

    [Header("Referências")]
    public Camera cam;
    public Animator animator;

    private CharacterController characterController;
    private float verticalVelocity;
    private float animatorSpeed;
    private float animatorVelocity;
    private float standingHeight;
    private Vector3 standingCenter;
    private InputAction moveAction;
    private InputAction jumpAction;
    private InputAction sprintAction;
    private BipStamina stamina;
    private InputAction crouchAction;
    private bool isCrouching;

    private void Awake()
    {
        PlayerMovement parentMovement = transform.parent != null
            ? transform.parent.GetComponentInParent<PlayerMovement>()
            : null;
        if (parentMovement != null && parentMovement.enabled)
        {
            enabled = false;
            return;
        }

        characterController = GetComponent<CharacterController>();
        characterController.enabled = true;
        ConfigurarCharacterController();
        standingHeight = characterController.height;
        standingCenter = characterController.center;
        moveAction = InputSystem.actions.FindAction("Move");
        jumpAction = InputSystem.actions.FindAction("Jump");
        sprintAction = InputSystem.actions.FindAction("Sprint");
        crouchAction = InputSystem.actions.FindAction("Crouch");

        if (cam == null)
        {
            cam = Camera.main;
        }

        if (animator == null)
        {
            animator = EncontrarAnimatorDoModelo();
        }
    }

    private void Update()
    {
        if (characterController == null || !characterController.enabled)
        {
            return;
        }

        if (cam == null)
        {
            cam = Camera.main;
        }

        Vector2 moveInput = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        if (moveInput.sqrMagnitude < 0.01f)
        {
            moveInput = Vector2.zero;
        }

        Vector3 direction = Vector3.zero;

        if (cam != null)
        {
            Vector3 cameraForward = cam.transform.forward;
            cameraForward.y = 0f;
            cameraForward.Normalize();

            Vector3 cameraRight = cam.transform.right;
            cameraRight.y = 0f;
            cameraRight.Normalize();

            direction = cameraRight * moveInput.x + cameraForward * moveInput.y;
            direction = Vector3.ClampMagnitude(direction, 1f);
        }

        bool groundedBeforeMove = characterController.isGrounded;
        if (groundedBeforeMove && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        bool wantsToCrouch = crouchAction != null && crouchAction.IsPressed() && groundedBeforeMove;
        AtualizarAgachamento(wantsToCrouch);

        if (jumpAction != null && jumpAction.WasPressedThisFrame() && groundedBeforeMove && !isCrouching)
        {
            verticalVelocity = Mathf.Sqrt(-2f * gravity * jumpHeight);
            if (animator != null && TemParametroAnimator("Jump", AnimatorControllerParameterType.Trigger))
            {
                animator.SetTrigger("Jump");
            }
        }

        verticalVelocity += gravity * Time.deltaTime;

        bool sprinting = sprintAction != null && sprintAction.IsPressed() && !isCrouching;
        // Correr gasta stamina (só andando); sem stamina, volta a andar.
        if (sprinting && direction.sqrMagnitude > 0.01f)
        {
            if (stamina == null)
            {
                stamina = BipStamina.Of(this);
            }

            if (stamina != null && !stamina.ConsumeSprint(Time.deltaTime))
            {
                sprinting = false;
                if (sprintAction.WasPressedThisFrame())
                {
                    stamina.Deny();
                }
            }
        }
        float currentSpeed = speed * (sprinting ? sprintMultiplier : 1f);
        Vector3 velocity = direction * currentSpeed;
        velocity.y = verticalVelocity;
        characterController.Move(velocity * Time.deltaTime);

        // Mira travada (câmera no ombro): o Bip sempre olha para onde a câmera mira
        // e anda em relação à mira (de lado, de costas). Sem ela, vira para onde anda.
        if (PlayerCameraFollow.MiraTravada && cam != null)
        {
            Vector3 mira = cam.transform.forward;
            mira.y = 0f;
            if (mira.sqrMagnitude > 0.001f)
            {
                Quaternion alvo = Quaternion.LookRotation(mira.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, alvo, 1f - Mathf.Exp(-20f * Time.deltaTime));
            }
        }
        else if (direction.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, 10f * Time.deltaTime);
        }

        if (animator != null)
        {
            float targetSpeed = direction.sqrMagnitude < 0.001f
                ? 0f
                : Mathf.Clamp01(moveInput.magnitude) * (sprinting ? 1f : 0.5f);
            animatorSpeed = Mathf.SmoothDamp(animatorSpeed, targetSpeed, ref animatorVelocity, 0.1f);
            if (TemParametroAnimator("Speed", AnimatorControllerParameterType.Float))
            {
                animator.SetFloat("Speed", animatorSpeed);
            }

            if (TemParametroAnimator("IsGrounded", AnimatorControllerParameterType.Bool))
            {
                animator.SetBool("IsGrounded", characterController.isGrounded);
            }

            if (TemParametroAnimator("IsCrouching", AnimatorControllerParameterType.Bool))
            {
                animator.SetBool("IsCrouching", isCrouching);
            }
        }
    }

    private void ConfigurarCharacterController()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        bool encontrouRenderer = false;
        Bounds bounds = default;

        foreach (Renderer renderer in renderers)
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
            {
                continue;
            }

            if (!encontrouRenderer)
            {
                bounds = renderer.bounds;
                encontrouRenderer = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        if (!encontrouRenderer || bounds.size.y <= Mathf.Epsilon)
        {
            Debug.LogError("PlayerMovement precisa de um Renderer ativo nos filhos para ajustar a colisão do Bip.", this);
            return;
        }

        Vector3 scale = transform.lossyScale;
        float scaleX = Mathf.Max(Mathf.Abs(scale.x), 0.0001f);
        float scaleY = Mathf.Max(Mathf.Abs(scale.y), 0.0001f);
        float scaleZ = Mathf.Max(Mathf.Abs(scale.z), 0.0001f);
        float horizontalSize = Mathf.Min(bounds.size.x / scaleX, bounds.size.z / scaleZ);
        float radius = Mathf.Max(0.05f, horizontalSize * 0.25f);
        float height = Mathf.Max(bounds.size.y / scaleY, radius * 2f);

        characterController.height = height;
        characterController.radius = Mathf.Min(radius, height * 0.45f);
        characterController.center = transform.InverseTransformPoint(bounds.center);
        characterController.stepOffset = Mathf.Min(0.3f, height * 0.2f);
        characterController.skinWidth = Mathf.Min(0.02f, characterController.radius * 0.1f);
    }

    private void AtualizarAgachamento(bool wantsToCrouch)
    {
        if (isCrouching == wantsToCrouch)
        {
            return;
        }

        isCrouching = wantsToCrouch;
        float newHeight = isCrouching
            ? standingHeight * crouchHeightMultiplier
            : standingHeight;
        characterController.height = newHeight;
        characterController.center = new Vector3(
            standingCenter.x,
            standingCenter.y - (standingHeight - newHeight) * 0.5f,
            standingCenter.z);
    }

    public void ResetAfterRespawn()
    {
        verticalVelocity = 0f;
        if (characterController == null)
        {
            return;
        }

        isCrouching = false;
        characterController.height = standingHeight;
        characterController.center = standingCenter;
    }

    private bool TemParametroAnimator(string nome, AnimatorControllerParameterType tipo)
    {
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.name == nome && parameter.type == tipo)
            {
                return true;
            }
        }

        return false;
    }

    private Animator EncontrarAnimatorDoModelo()
    {
        Animator[] animators = GetComponentsInChildren<Animator>(true);
        foreach (Animator candidate in animators)
        {
            if (candidate.avatar != null
                && candidate.avatar.isHuman
                && candidate.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
            {
                return candidate;
            }
        }

        return animators.Length > 0 ? animators[0] : null;
    }
}
