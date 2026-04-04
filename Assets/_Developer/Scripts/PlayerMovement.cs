using System;
using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField] Animator PlayerAnimator;
    [SerializeField] Rigidbody PlayerRigidbody;
    [SerializeField] float PlayerSpeed = 6f;
    [SerializeField] float GravityStrength = 20f;
    [SerializeField] float Acceleration = 15f;
    [SerializeField] float Deceleration = 20f;
    [SerializeField] float MaxSpeed = 8f;
    [SerializeField] float RotationSpeed = 8f;
    [SerializeField] float CharacterRotationSpeed = 10f;

    [SerializeField] Vector2 PlayerInputVector;
    [SerializeField] Camera PlayerCamera;
    [SerializeField] Vector3 PlayerCameraOffset;
    [SerializeField] Vector2 HologramDirection;
    [SerializeField] Transform HologramHolder;
    [SerializeField] Vector3 GravityDirection, PreviousGravityDirection;

    private Quaternion TargetRotation = Quaternion.identity;
    private bool IsRotating = false;
    private Vector3 LastMoveDirection;
    private OrbitCamera orbitCamera;

    void Start()
    {
        PlayerCamera = Camera.main;
        PlayerAnimator ??= GetComponent<Animator>();
        PlayerRigidbody ??= GetComponent<Rigidbody>();
        PlayerRigidbody.useGravity = false;
        PlayerRigidbody.freezeRotation = true;

        GravityDirection = -transform.up;
        PreviousGravityDirection = GravityDirection;
        TargetRotation = transform.rotation;
        LastMoveDirection = transform.forward;

        if (PlayerCamera != null)
        {
            orbitCamera = PlayerCamera.GetComponent<OrbitCamera>();
        }
    }

    void Update()
    {
        PlayerInputVector = new Vector2(-Input.GetAxisRaw("Horizontal"), -Input.GetAxisRaw("Vertical"));
        HologramDirection = new Vector2(-Input.GetAxisRaw("ArrowHorizontal"), -Input.GetAxisRaw("ArrowVertical"));

        if (HologramDirection == Vector2.zero)
            PreviousGravityDirection = GravityDirection;

        // Gravity change with camera-relative direction
        if (Input.GetKeyUp(KeyCode.LeftArrow))  ChangeGravityRelativeToCamera(Vector3.left);
        if (Input.GetKeyUp(KeyCode.RightArrow)) ChangeGravityRelativeToCamera(Vector3.right);
        if (Input.GetKeyUp(KeyCode.UpArrow))    ChangeGravityRelativeToCamera(Vector3.forward);
        if (Input.GetKeyUp(KeyCode.DownArrow))  ChangeGravityRelativeToCamera(Vector3.back);

        UpdateHologram();
        SmoothRotate();

        PlayerAnimator.SetFloat("Speed", Math.Abs(PlayerInputVector.sqrMagnitude));
    }

    /// <summary>
    /// Changes gravity based on camera-relative input direction.
    /// Preserves player's facing direction and camera orbit angle.
    /// </summary>
    void ChangeGravityRelativeToCamera(Vector3 inputDirection)
    {
        if (PlayerCamera == null) return;

        // Step 1: Get camera-relative direction in world space
        Vector3 cameraRelativeDir = PlayerCamera.transform.TransformDirection(inputDirection);

        // Step 2: Snap to nearest world axis for clean gravity
        Vector3 newGravityDir = SnapToWorldAxis(cameraRelativeDir);

        // Don't change if same direction
        if (Vector3.Dot(newGravityDir, GravityDirection) > 0.99f) return;

        // Step 3: Store current state before changing
        Vector3 oldUp = -GravityDirection;
        Vector3 newUp = -newGravityDir;

        // Store player's forward projected onto old gravity plane
        Vector3 playerForwardOnOldPlane = Vector3.ProjectOnPlane(transform.forward, oldUp).normalized;

        // Store camera's relative yaw angle around player
        float cameraYawOffset = 0f;
        if (orbitCamera != null)
        {
            cameraYawOffset = orbitCamera.Yaw;
        }
        else
        {
            // Calculate manually if no orbit camera
            Vector3 camToPlayer = transform.position - PlayerCamera.transform.position;
            Vector3 camDirOnPlane = Vector3.ProjectOnPlane(camToPlayer, oldUp).normalized;
            Vector3 playerForward = Vector3.ProjectOnPlane(transform.forward, oldUp).normalized;
            cameraYawOffset = Vector3.SignedAngle(playerForward, camDirOnPlane, oldUp);
        }

        // Step 4: Calculate rotation from old up to new up
        Quaternion gravityRotation = Quaternion.FromToRotation(oldUp, newUp);

        // Step 5: Transform player's forward to new gravity plane
        Vector3 newPlayerForward = gravityRotation * playerForwardOnOldPlane;
        newPlayerForward = Vector3.ProjectOnPlane(newPlayerForward, newUp).normalized;

        // Handle edge case: forward is parallel to new up
        if (newPlayerForward.sqrMagnitude < 0.001f)
        {
            // Use right vector instead
            Vector3 playerRight = Vector3.ProjectOnPlane(transform.right, oldUp).normalized;
            newPlayerForward = gravityRotation * playerRight;
            newPlayerForward = Vector3.ProjectOnPlane(newPlayerForward, newUp).normalized;
        }

        // Step 6: Calculate target player rotation
        Quaternion targetPlayerRotation = Quaternion.LookRotation(newPlayerForward, newUp);

        // Snap to 90° increments on X and Z axes
        Vector3 euler = targetPlayerRotation.eulerAngles;
        euler.x = Mathf.Round(euler.x / 90f) * 90f;
        euler.z = Mathf.Round(euler.z / 90f) * 90f;
        targetPlayerRotation = Quaternion.Euler(euler);

        // Step 7: Update gravity and rotation
        PreviousGravityDirection = GravityDirection;
        GravityDirection = newGravityDir;
        TargetRotation = targetPlayerRotation;
        IsRotating = true;

        // Step 8: Update camera to maintain relative angle
        if (orbitCamera != null)
        {
            orbitCamera.OnGravityChanged(oldUp, newUp, cameraYawOffset);
        }
    }

    /// <summary>
    /// Snaps direction to the nearest world axis (+X, -X, +Y, -Y, +Z, -Z).
    /// </summary>
    Vector3 SnapToWorldAxis(Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.001f) return Vector3.down;

        direction = direction.normalized;

        float absX = Mathf.Abs(direction.x);
        float absY = Mathf.Abs(direction.y);
        float absZ = Mathf.Abs(direction.z);

        if (absX >= absY && absX >= absZ)
        {
            return new Vector3(Mathf.Sign(direction.x), 0, 0);
        }
        else if (absY >= absX && absY >= absZ)
        {
            return new Vector3(0, Mathf.Sign(direction.y), 0);
        }
        else
        {
            return new Vector3(0, 0, Mathf.Sign(direction.z));
        }
    }

    void SmoothRotate()
    {
        if (!IsRotating) return;

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            TargetRotation,
            Time.deltaTime * RotationSpeed
        );

        if (Quaternion.Angle(transform.rotation, TargetRotation) < 0.5f)
        {
            transform.rotation = TargetRotation;
            IsRotating = false;
        }
    }

    void FixedUpdate()
    {
        PlayerRigidbody.AddForce(GravityDirection * GravityStrength, ForceMode.Acceleration);

        Vector3 gravityAxis = GravityDirection.normalized;
        Vector3 currentVel = PlayerRigidbody.linearVelocity;
        Vector3 fallVelocity = Vector3.Project(currentVel, gravityAxis);
        Vector3 lateralVelocity = currentVel - fallVelocity;

        Vector3 desiredMove = GetCameraRelativeMovement(PlayerInputVector);

        if (PlayerInputVector.sqrMagnitude > 0.01f)
        {
            lateralVelocity = Vector3.MoveTowards(
                lateralVelocity,
                desiredMove * MaxSpeed,
                Acceleration * Time.fixedDeltaTime
            );

            LastMoveDirection = desiredMove;
            RotateTowardMovement(desiredMove);
        }
        else
        {
            lateralVelocity = Vector3.MoveTowards(
                lateralVelocity,
                Vector3.zero,
                Deceleration * Time.fixedDeltaTime
            );
        }

        lateralVelocity = Vector3.ClampMagnitude(lateralVelocity, MaxSpeed);
        PlayerRigidbody.linearVelocity = lateralVelocity + fallVelocity;
    }

    Vector3 GetCameraRelativeMovement(Vector2 input)
    {
        if (PlayerCamera == null) return Vector3.zero;

        Vector3 camForward = PlayerCamera.transform.forward;
        Vector3 camRight = PlayerCamera.transform.right;

        Vector3 planeNormal;
        if (orbitCamera != null)
        {
            planeNormal = orbitCamera.BindingUp;
        }
        else
        {
            planeNormal = -GravityDirection;
        }

        camForward = Vector3.ProjectOnPlane(camForward, planeNormal).normalized;
        camRight = Vector3.ProjectOnPlane(camRight, planeNormal).normalized;

        if (camForward.sqrMagnitude < 0.001f)
        {
            camForward = Vector3.ProjectOnPlane(-PlayerCamera.transform.up, planeNormal).normalized;
        }

        Vector3 moveDirection = (camForward * -input.y + camRight * -input.x).normalized;

        return moveDirection;
    }

    void RotateTowardMovement(Vector3 moveDirection)
    {
        if (IsRotating) return;
        if (moveDirection.sqrMagnitude < 0.01f) return;

        Vector3 currentUp = -GravityDirection;
        Quaternion targetLookRotation = Quaternion.LookRotation(moveDirection, currentUp);

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetLookRotation,
            Time.fixedDeltaTime * CharacterRotationSpeed
        );
    }

    void UpdateHologram()
    {
        if (HologramDirection == Vector2.zero)
        {
            HologramHolder.gameObject.SetActive(false);
            HologramHolder.localEulerAngles = Vector3.zero;
            return;
        }

        HologramHolder.gameObject.SetActive(true);

        Vector3 localDirection = GetSnappedLocalDirection(HologramDirection);

        if (localDirection.x > 0.5f)
            HologramHolder.localEulerAngles = new Vector3(0, 0, -90);
        else if (localDirection.x < -0.5f)
            HologramHolder.localEulerAngles = new Vector3(0, 0, 90);
        else if (localDirection.z > 0.5f)
            HologramHolder.localEulerAngles = new Vector3(-90, 0, 0);
        else if (localDirection.z < -0.5f)
            HologramHolder.localEulerAngles = new Vector3(90, 0, 0);
        else
            HologramHolder.localEulerAngles = Vector3.zero;
    }

    Vector3 GetSnappedLocalDirection(Vector2 input)
    {
        if (PlayerCamera == null) return Vector3.zero;

        Vector3 camForward = PlayerCamera.transform.forward;
        Vector3 camRight = PlayerCamera.transform.right;

        Vector3 planeNormal = transform.up;
        camForward = Vector3.ProjectOnPlane(camForward, planeNormal).normalized;
        camRight = Vector3.ProjectOnPlane(camRight, planeNormal).normalized;

        if (camForward.sqrMagnitude < 0.001f)
            camForward = Vector3.ProjectOnPlane(-PlayerCamera.transform.up, planeNormal).normalized;

        Vector3 worldDirection = Vector3.zero;
        if (input == Vector2.up)         worldDirection = camForward;
        else if (input == Vector2.down)  worldDirection = -camForward;
        else if (input == Vector2.right) worldDirection = camRight;
        else if (input == Vector2.left)  worldDirection = -camRight;

        Vector3 localDirection = transform.InverseTransformDirection(worldDirection);

        float absX = Mathf.Abs(localDirection.x);
        float absZ = Mathf.Abs(localDirection.z);

        if (absX >= absZ)
            return new Vector3(Mathf.Sign(localDirection.x), 0, 0);
        else
            return new Vector3(0, 0, Mathf.Sign(localDirection.z));
    }
}