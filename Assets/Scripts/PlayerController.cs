using UnityEngine;

/// <summary>
/// Third-person, camera-relative character movement with jump and stamina-based sprint.
/// Keeps the public canMove flag used by NPC/dialogue/inventory UI scripts.
/// Requires a CharacterController on the same GameObject.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    [Min(0f)] public float moveSpeed = 4f;
    [Min(0f)] public float sprintSpeed = 6.5f;
    [Min(0f)] public float rotationSpeed = 12f;

    [Header("Jump and gravity")]
    [Min(0.1f)] public float jumpHeight = 1.35f;
    public float gravity = -20f;
    public KeyCode jumpKey = KeyCode.Space;

    [Header("Sprint input")]
    [Tooltip("Hold Left Shift or Right Shift to sprint. Right mouse button is an optional alternative.")]
    public KeyCode sprintKey = KeyCode.LeftShift;
    public bool allowRightMouseSprint = true;

    [Header("Stamina")]
    [Min(1f)] public float maxStamina = 100f;
    [Min(0.1f)] public float staminaDrainPerSecond = 24f;
    [Min(0.1f)] public float staminaRegenPerSecond = 18f;
    [Min(0f)] public float staminaRegenDelay = 1f;
    [Tooltip("After stamina reaches zero, sprint becomes available again after recovering to this value.")]
    [Min(0f)] public float staminaResumeThreshold = 15f;
    public bool showStaminaBar = true;

    [Header("Crouch")]
    public KeyCode crouchKey = KeyCode.LeftControl;
    [Range(0.35f, 0.9f)] public float crouchHeightFactor = 0.6f;
    [Min(0f)] public float crouchSpeed = 2f;
    public bool IsCrouching { get; private set; }
    private float standingHeight;
    private Vector3 standingCenter;
    private readonly Collider[] crouchHits = new Collider[32];

    [Header("Camera-relative movement")]
    [Tooltip("Optional. If empty, Camera.main is used automatically.")]
    public Transform cameraTransform;

    [HideInInspector]
    public bool canMove = true;

    private CharacterController controller;
    private float verticalVelocity;
    private float currentStamina;
    private float lastSprintTime = -999f;
    private bool sprintExhausted;

    public float CurrentStamina => currentStamina;
    public float MaxStamina => maxStamina;
    public float StaminaNormalized => maxStamina <= 0f
        ? 0f
        : Mathf.Clamp01(currentStamina / maxStamina);
    public bool IsSprinting { get; private set; }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        standingHeight = controller.height;
        standingCenter = controller.center;
        if (GetComponent<PlayerAnimationDriver>() == null)
            gameObject.AddComponent<PlayerAnimationDriver>();

        maxStamina = Mathf.Max(1f, maxStamina);
        currentStamina = maxStamina;

        // Create the lightweight HUD automatically; no scene or Canvas editing is required.
        if (showStaminaBar && GetComponent<StaminaHUD>() == null)
            gameObject.AddComponent<StaminaHUD>();
    }

    private void Start()
    {
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
    }

    private void Update()
    {
        Vector3 horizontalVelocity = Vector3.zero;
        UpdateCrouch(canMove && Input.GetKey(crouchKey));

        if (canMove)
        {
            float horizontal = Input.GetAxisRaw("Horizontal");
            float vertical = Input.GetAxisRaw("Vertical");

            Vector3 forward = cameraTransform != null
                ? cameraTransform.forward
                : Vector3.forward;
            Vector3 right = cameraTransform != null
                ? cameraTransform.right
                : Vector3.right;

            // Ignore camera pitch so movement always stays on the ground plane.
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();

            Vector3 direction = Vector3.ClampMagnitude(
                forward * vertical + right * horizontal,
                1f
            );
            bool hasMovementInput = direction.sqrMagnitude > 0.001f;

            if (hasMovementInput)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    targetRotation,
                    rotationSpeed * Time.deltaTime
                );
            }

            bool sprintInput =
                Input.GetKey(sprintKey) ||
                Input.GetKey(KeyCode.RightShift) ||
                (allowRightMouseSprint && Input.GetMouseButton(1));

            // Stamina is consumed only while the player is actually moving and sprinting.
            UpdateStamina(sprintInput && hasMovementInput && !IsCrouching);

            if (hasMovementInput)
            {
                float currentSpeed = IsCrouching ? crouchSpeed : (IsSprinting ? sprintSpeed : moveSpeed);
                horizontalVelocity = direction * currentSpeed;
            }

            if (controller.isGrounded)
            {
                if (verticalVelocity < 0f)
                    verticalVelocity = -2f;

                if (!IsCrouching && Input.GetKeyDown(jumpKey))
                {
                    // v = sqrt(2 * height * |gravity|)
                    verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                }
            }
        }
        else
        {
            // Menus can disable movement; stamina regenerates while the player is not sprinting.
            UpdateStamina(false);

            if (controller.isGrounded && verticalVelocity < 0f)
                verticalVelocity = -2f;
        }

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 frameVelocity = horizontalVelocity;
        frameVelocity.y = verticalVelocity;
        controller.Move(frameVelocity * Time.deltaTime);
    }

    private void UpdateCrouch(bool wantsCrouch)
    {
        if (!wantsCrouch && IsCrouching && !CanStand())
            wantsCrouch = true;
        IsCrouching = wantsCrouch;
        float height = wantsCrouch
            ? Mathf.Max(controller.radius * 2f, standingHeight * crouchHeightFactor)
            : standingHeight;
        controller.height = height;
        controller.center = standingCenter + Vector3.down * ((standingHeight - height) * 0.5f);
    }

    private bool CanStand()
    {
        // Test the space above the crouched capsule, excluding our own colliders.
        Vector3 scale = transform.lossyScale;
        float radius = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float worldHeight = standingHeight * Mathf.Abs(scale.y);
        Vector3 center = transform.TransformPoint(standingCenter);
        float halfSegment = Mathf.Max(0f, worldHeight * 0.5f - radius);
        float queryRadius = Mathf.Max(0.001f, radius - controller.skinWidth - 0.01f);
        Vector3 bottom = center - transform.up * halfSegment;
        Vector3 top = center + transform.up * halfSegment;
        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, queryRadius, crouchHits,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == crouchHits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            Collider c = crouchHits[i];
            if (c != null && c != controller && !c.transform.IsChildOf(transform)) return false;
        }
        return true;
    }

    private void UpdateStamina(bool wantsToSprint)
    {
        float deltaTime = Time.deltaTime;

        if (sprintExhausted &&
            currentStamina >= Mathf.Min(staminaResumeThreshold, maxStamina))
        {
            sprintExhausted = false;
        }

        IsSprinting = wantsToSprint && !sprintExhausted && currentStamina > 0.001f;

        if (IsSprinting)
        {
            currentStamina = Mathf.Max(
                0f,
                currentStamina - staminaDrainPerSecond * deltaTime
            );
            lastSprintTime = Time.time;

            if (currentStamina <= 0.001f)
            {
                currentStamina = 0f;
                sprintExhausted = true;
                IsSprinting = false;
            }
        }
        else if (Time.time - lastSprintTime >= staminaRegenDelay)
        {
            currentStamina = Mathf.Min(
                maxStamina,
                currentStamina + staminaRegenPerSecond * deltaTime
            );
        }
    }

    private void OnValidate()
    {
        moveSpeed = Mathf.Max(0f, moveSpeed);
        sprintSpeed = Mathf.Max(moveSpeed, sprintSpeed);
        jumpHeight = Mathf.Max(0.1f, jumpHeight);
        maxStamina = Mathf.Max(1f, maxStamina);
        staminaDrainPerSecond = Mathf.Max(0.1f, staminaDrainPerSecond);
        staminaRegenPerSecond = Mathf.Max(0.1f, staminaRegenPerSecond);
        staminaRegenDelay = Mathf.Max(0f, staminaRegenDelay);
        staminaResumeThreshold = Mathf.Clamp(staminaResumeThreshold, 0f, maxStamina);

        if (gravity >= -0.01f)
            gravity = -20f;
    }
}
