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
    public float positionSmoothTime = 0.15f;
    public float rotationSpeed = 10f;

    private Vector3 positionVelocity;
    private bool initialized;
    private bool reportedInvalidTarget;

    private void LateUpdate()
    {
        if (target == null)
        {
            return;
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

        Vector3 forward = Vector3.ProjectOnPlane(target.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.001f)
        {
            forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        }

        forward.Normalize();

        Vector3 lookPoint = target.position + Vector3.up * lookHeight;
        Vector3 desiredPosition = target.position
            - forward * followDistance
            + Vector3.up * followHeight;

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
                rotationSpeed * Time.deltaTime);
        }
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
