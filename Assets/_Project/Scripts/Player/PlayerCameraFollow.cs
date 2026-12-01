using UnityEngine;
using UnityEngine.InputSystem;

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

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private static void LiberarCursor()
    {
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
        followDistance = Mathf.Clamp(
            followDistance - passos * zoomSpeed,
            minFollowDistance,
            maxFollowDistance);
    }
}
