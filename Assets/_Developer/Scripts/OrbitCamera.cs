using UnityEngine;

public class OrbitCamera : MonoBehaviour
{
    public enum BindingMode
    {
        WorldSpace,
        LockToTarget,
        LockToTargetWithWorldUp,
        LockToTargetNoRoll,
        LockToGravityOnly
    }

    [Header("Target")]
    [SerializeField] private Transform followTarget;
    [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.5f, 0f);

    [Header("Binding Mode")]
    [SerializeField] private BindingMode bindingMode = BindingMode.LockToGravityOnly;
    [SerializeField] private float bindingRotationSpeed = 5f;

    [Header("Orbit Settings")]
    [SerializeField] private float defaultDistance = 6f;
    [SerializeField] private float minDistance = 2f;
    [SerializeField] private float maxDistance = 10f;

    [Header("Vertical Orbit (Pitch)")]
    [SerializeField] private float minPitch = -20f;
    [SerializeField] private float maxPitch = 60f;
    [SerializeField] private float defaultPitch = 20f;

    [Header("Sensitivity")]
    [SerializeField] private float horizontalSensitivity = 3f;
    [SerializeField] private float verticalSensitivity = 2f;
    [SerializeField] private float scrollSensitivity = 5f;
    [SerializeField] private bool invertY = false;

    [Header("Smoothing")]
    [SerializeField] private float positionSmoothTime = 0.1f;
    [SerializeField] private float rotationSmoothTime = 0.05f;

    [Header("Collision")]
    [SerializeField] private bool enableCollision = true;
    [SerializeField] private LayerMask collisionLayers = ~0;
    [SerializeField] private float collisionRadius = 0.3f;
    [SerializeField] private float collisionRecoverySpeed = 8f;

    // ── State ──
    private float currentYaw;
    private float currentPitch;
    private float currentDistance;
    private float targetDistance;
    private Vector3 currentVelocity;
    private float currentCollisionDistance;

    // ── Binding Mode State ──
    private Quaternion bindingRotation = Quaternion.identity;
    private Quaternion targetBindingRotation = Quaternion.identity;
    private Vector3 bindingUp = Vector3.up;
    private Vector3 previousTargetUp = Vector3.up;
    private bool isBindingRotating = false;

    // ── Properties ──
    public Transform FollowTarget
    {
        get => followTarget;
        set => followTarget = value;
    }

    public float Yaw => currentYaw;
    public float Pitch => currentPitch;
    public Vector3 BindingUp => bindingUp;
    public Quaternion BindingRotation => bindingRotation;

    public BindingMode CurrentBindingMode
    {
        get => bindingMode;
        set => bindingMode = value;
    }

    private void Start()
    {
        if (followTarget == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
                followTarget = player.transform;
            else
                Debug.LogError("[OrbitCamera] No follow target assigned and no Player found!", this);
        }

        InitializeFromCurrentPosition();

        currentDistance = defaultDistance;
        targetDistance = defaultDistance;
        currentCollisionDistance = defaultDistance;

        if (followTarget != null)
        {
            bindingRotation = Quaternion.identity;
            targetBindingRotation = Quaternion.identity;
            bindingUp = followTarget.up;
            previousTargetUp = followTarget.up;
        }
    }

    private void InitializeFromCurrentPosition()
    {
        if (followTarget == null) return;

        Vector3 direction = transform.position - GetLookAtPosition();
        currentDistance = direction.magnitude;

        if (currentDistance > 0.1f)
        {
            currentYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            currentPitch = Mathf.Asin(direction.y / currentDistance) * Mathf.Rad2Deg;
        }
        else
        {
            currentYaw = 0f;
            currentPitch = defaultPitch;
        }

        currentPitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);
    }

    private void LateUpdate()
    {
        if (followTarget == null) return;

        UpdateBindingMode();
        HandleInput();
        HandleZoom();
        HandleCollision();
        UpdateCameraPosition();
    }

    private void UpdateBindingMode()
    {
        // Smooth binding rotation transition
        if (isBindingRotating)
        {
            bindingRotation = Quaternion.Slerp(
                bindingRotation,
                targetBindingRotation,
                Time.deltaTime * bindingRotationSpeed
            );

            bindingUp = bindingRotation * Vector3.up;

            if (Quaternion.Angle(bindingRotation, targetBindingRotation) < 0.5f)
            {
                bindingRotation = targetBindingRotation;
                bindingUp = bindingRotation * Vector3.up;
                isBindingRotating = false;
            }
            return;
        }

        switch (bindingMode)
        {
            case BindingMode.WorldSpace:
                UpdateWorldSpaceBinding();
                break;

            case BindingMode.LockToTarget:
                UpdateLockToTargetBinding();
                break;

            case BindingMode.LockToTargetWithWorldUp:
                UpdateLockToTargetWithWorldUpBinding();
                break;

            case BindingMode.LockToTargetNoRoll:
                UpdateLockToTargetNoRollBinding();
                break;

            case BindingMode.LockToGravityOnly:
                UpdateLockToGravityOnlyBinding();
                break;
        }
    }

    private void UpdateWorldSpaceBinding()
    {
        bindingRotation = Quaternion.identity;
        bindingUp = Vector3.up;
    }

    private void UpdateLockToTargetBinding()
    {
        bindingRotation = Quaternion.Slerp(
            bindingRotation,
            followTarget.rotation,
            Time.deltaTime * bindingRotationSpeed
        );

        bindingUp = bindingRotation * Vector3.up;
    }

    private void UpdateLockToTargetWithWorldUpBinding()
    {
        bindingRotation = Quaternion.identity;
        bindingUp = Vector3.up;
    }

    private void UpdateLockToTargetNoRollBinding()
    {
        Vector3 targetForward = followTarget.forward;
        Vector3 targetUp = followTarget.up;

        Vector3 right = Vector3.Cross(targetUp, targetForward).normalized;
        Vector3 correctedUp = Vector3.Cross(targetForward, right).normalized;

        if (correctedUp.sqrMagnitude > 0.001f && targetForward.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(targetForward, correctedUp);

            bindingRotation = Quaternion.Slerp(
                bindingRotation,
                targetRotation,
                Time.deltaTime * bindingRotationSpeed
            );
        }

        bindingUp = bindingRotation * Vector3.up;
    }

    private void UpdateLockToGravityOnlyBinding()
    {
        Vector3 currentTargetUp = followTarget.up;

        if (Vector3.Dot(currentTargetUp, previousTargetUp) < 0.999f)
        {
            Quaternion upAlignment = Quaternion.FromToRotation(bindingUp, currentTargetUp);
            Quaternion newBindingRotation = upAlignment * bindingRotation;

            bindingRotation = Quaternion.Slerp(
                bindingRotation,
                newBindingRotation,
                Time.deltaTime * bindingRotationSpeed
            );

            bindingUp = bindingRotation * Vector3.up;
        }
        else
        {
            bindingUp = currentTargetUp;

            Quaternion correction = Quaternion.FromToRotation(bindingRotation * Vector3.up, bindingUp);
            bindingRotation = Quaternion.Slerp(
                bindingRotation,
                correction * bindingRotation,
                Time.deltaTime * bindingRotationSpeed
            );
        }

        previousTargetUp = currentTargetUp;
    }

    /// <summary>
    /// Called by PlayerMovement when gravity changes.
    /// Preserves camera's relative yaw angle around player.
    /// </summary>
    public void OnGravityChanged(Vector3 oldUp, Vector3 newUp, float preservedYawOffset)
    {
        // Calculate rotation from old up to new up
        Quaternion gravityRotation = Quaternion.FromToRotation(oldUp, newUp);

        // Apply to binding rotation
        targetBindingRotation = gravityRotation * bindingRotation;

        // Ensure binding up aligns with new up
        Vector3 newBindingUp = targetBindingRotation * Vector3.up;
        if (Vector3.Dot(newBindingUp, newUp) < 0.999f)
        {
            Quaternion correction = Quaternion.FromToRotation(newBindingUp, newUp);
            targetBindingRotation = correction * targetBindingRotation;
        }

        bindingUp = newUp;
        previousTargetUp = newUp;
        isBindingRotating = true;

        // Yaw is preserved automatically since we're rotating the entire binding frame
    }

    private void HandleInput()
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;

        float mouseX = Input.GetAxis("Mouse X") * horizontalSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * verticalSensitivity;

        if (invertY)
            mouseY = -mouseY;

        currentYaw += mouseX;
        currentPitch -= mouseY;
        currentPitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);
    }

    private void HandleZoom()
    {
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.01f)
        {
            targetDistance -= scroll * scrollSensitivity;
            targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
        }

        currentDistance = Mathf.Lerp(currentDistance, targetDistance, Time.deltaTime * 10f);
    }

    private void HandleCollision()
    {
        if (!enableCollision)
        {
            currentCollisionDistance = currentDistance;
            return;
        }

        Vector3 lookAtPos = GetLookAtPosition();
        Vector3 desiredPosition = CalculateOrbitPosition(currentDistance);
        Vector3 direction = desiredPosition - lookAtPos;
        float desiredDistance = direction.magnitude;

        if (Physics.SphereCast(
            lookAtPos,
            collisionRadius,
            direction.normalized,
            out RaycastHit hit,
            desiredDistance,
            collisionLayers,
            QueryTriggerInteraction.Ignore))
        {
            float hitDistance = hit.distance;
            currentCollisionDistance = Mathf.Min(currentCollisionDistance, hitDistance);
        }
        else
        {
            currentCollisionDistance = Mathf.Lerp(
                currentCollisionDistance,
                currentDistance,
                Time.deltaTime * collisionRecoverySpeed
            );
        }

        currentCollisionDistance = Mathf.Max(currentCollisionDistance, minDistance * 0.5f);
    }

    private void UpdateCameraPosition()
    {
        Vector3 targetPosition = CalculateOrbitPosition(currentCollisionDistance);
        Vector3 lookAtPos = GetLookAtPosition();

        transform.position = Vector3.SmoothDamp(
            transform.position,
            targetPosition,
            ref currentVelocity,
            positionSmoothTime
        );

        Quaternion targetRotation = Quaternion.LookRotation(lookAtPos - transform.position, bindingUp);
        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            Time.deltaTime / rotationSmoothTime
        );
    }

    private Vector3 CalculateOrbitPosition(float distance)
    {
        Vector3 lookAtPos = GetLookAtPosition();

        float pitchRad = currentPitch * Mathf.Deg2Rad;
        float yawRad = currentYaw * Mathf.Deg2Rad;

        Vector3 localOffset = new Vector3(
            Mathf.Sin(yawRad) * Mathf.Cos(pitchRad),
            Mathf.Sin(pitchRad),
            Mathf.Cos(yawRad) * Mathf.Cos(pitchRad)
        );

        Vector3 worldOffset = bindingRotation * localOffset;

        return lookAtPos + worldOffset * distance;
    }

    private Vector3 GetLookAtPosition()
    {
        Vector3 rotatedOffset = bindingRotation * targetOffset;
        return followTarget.position + rotatedOffset;
    }

    public void SetOrbitAngles(float yaw, float pitch)
    {
        currentYaw = yaw;
        currentPitch = Mathf.Clamp(pitch, minPitch, maxPitch);
    }

    public void SetDistance(float distance)
    {
        targetDistance = Mathf.Clamp(distance, minDistance, maxDistance);
        currentDistance = targetDistance;
        currentCollisionDistance = targetDistance;
    }

    public void SetSensitivity(float horizontal, float vertical)
    {
        horizontalSensitivity = horizontal;
        verticalSensitivity = vertical;
    }

    public void SetBindingMode(BindingMode mode)
    {
        bindingMode = mode;

        if (followTarget != null)
        {
            previousTargetUp = followTarget.up;
        }
    }

    public void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private void OnDrawGizmosSelected()
    {
        if (followTarget == null) return;

        Vector3 lookAtPos = GetLookAtPosition();

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(lookAtPos, 0.2f);

        Gizmos.color = Color.green;
        Gizmos.DrawRay(lookAtPos, bindingUp * 2f);

        Gizmos.color = Color.blue;
        Gizmos.DrawRay(lookAtPos, bindingRotation * Vector3.forward * 2f);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(lookAtPos, currentDistance);

        if (enableCollision)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, collisionRadius);
        }
    }
}