using UnityEngine;

public class LumenLookAtPlayer : MonoBehaviour
{
    [Header("Olhar")]
    public Transform target;
    public float lookHeight = 1.2f;
    public float turnSmoothTime = 0.35f;

    private float turnVelocity;
    private bool reportedMissingTarget;

    private void LateUpdate()
    {
        if (target == null)
        {
            if (!reportedMissingTarget)
            {
                Debug.LogError("LumenLookAtPlayer precisa de uma referência ao Bip.", this);
                reportedMissingTarget = true;
            }

            return;
        }

        Vector3 direction = target.position + Vector3.up * lookHeight - transform.position;
        direction = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (direction.sqrMagnitude < 0.001f)
        {
            return;
        }

        float targetYaw = Quaternion.LookRotation(direction, Vector3.up).eulerAngles.y;
        float currentYaw = transform.eulerAngles.y;
        float smoothedYaw = Mathf.SmoothDampAngle(
            currentYaw,
            targetYaw,
            ref turnVelocity,
            turnSmoothTime);
        transform.rotation = Quaternion.Euler(0f, smoothedYaw, 0f);
    }
}
