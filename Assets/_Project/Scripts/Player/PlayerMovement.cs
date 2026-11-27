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
    private InputAction crouchAction;
    private bool isCrouching;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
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
            animator = GetComponentInChildren<Animator>();
        }
    }

    private void Update()
    {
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
        }

        verticalVelocity += gravity * Time.deltaTime;

        bool sprinting = sprintAction != null && sprintAction.IsPressed() && !isCrouching;
        float currentSpeed = speed * (sprinting ? sprintMultiplier : 1f);
        Vector3 velocity = direction * currentSpeed;
        velocity.y = verticalVelocity;
        characterController.Move(velocity * Time.deltaTime);

        if (direction.sqrMagnitude > 0.001f)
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
}
