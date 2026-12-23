using UnityEngine;

/// <summary>
/// Third-person orbit camera controlled directly by mouse movement.
/// The cursor is locked during gameplay; gameplay UI can unlock it and this
/// camera automatically pauses mouse-look until the cursor is locked again.
/// Sphere-cast collision keeps the camera outside buildings, trees and props.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.55f, 0f);

    [Header("Camera distance")]
    [SerializeField, Min(0.1f)] private float distance = 5f;
    [SerializeField, Min(0.1f)] private float minDistance = 0.65f;
    [SerializeField, Min(0.2f)] private float maxDistance = 8f;
    [SerializeField, Min(0.01f)] private float zoomSpeed = 2f;

    [Header("Mouse look")]
    [Tooltip("Locks and hides the cursor on startup. NPC and inventory menus temporarily unlock it.")]
    [SerializeField] private bool lockCursorOnStart = true;
    [SerializeField, Min(0.01f)] private float mouseSensitivity = 3f;
    [SerializeField] private float minPitch = -15f;
    [SerializeField] private float maxPitch = 70f;
    [SerializeField] private bool invertMouseY = false;

    [Header("Smoothing")]
    [SerializeField, Min(0f)] private float followSmoothTime = 0.06f;
    [SerializeField, Min(0.01f)] private float collisionReturnSmoothTime = 0.12f;

    [Header("Obstacle collision")]
    [Tooltip("Objects on these layers block the camera. Everything is a safe default for the current prototype.")]
    [SerializeField] private LayerMask collisionMask = ~0;
    [SerializeField, Min(0.01f)] private float collisionRadius = 0.22f;
    [SerializeField, Min(0f)] private float collisionBuffer = 0.12f;

    private float yaw;
    private float pitch;
    private float currentDistance;
    private float distanceVelocity;
    private Vector3 positionVelocity;
    private readonly RaycastHit[] hitBuffer = new RaycastHit[32];

    private void Start()
    {
        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
                target = player.transform;
        }

        if (target == null)
        {
            Debug.LogError("ThirdPersonCamera: assign Target or tag the player GameObject as 'Player'.", this);
            enabled = false;
            return;
        }

        distance = Mathf.Clamp(distance, minDistance, maxDistance);
        currentDistance = Mathf.Clamp(
            Vector3.Distance(transform.position, GetPivotPosition()),
            minDistance,
            maxDistance
        );

        // Preserve the camera's authored starting direction when Play begins.
        Vector3 fromPivot = transform.position - GetPivotPosition();
        if (fromPivot.sqrMagnitude > 0.001f)
        {
            Vector3 direction = fromPivot.normalized;
            yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            pitch = Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }
        else
        {
            yaw = target.eulerAngles.y;
            pitch = 15f;
        }

        if (currentDistance < minDistance + 0.01f)
            currentDistance = distance;

        if (lockCursorOnStart)
            SetGameplayCursorLock(true);
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        HandleMouseLook();
        HandleZoomInput();

        Quaternion orbitRotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = GetPivotPosition();
        Vector3 cameraDirection = orbitRotation * Vector3.back;

        float safeDistance = GetSafeDistance(pivot, cameraDirection, distance, out bool obstructed);

        // Pull in immediately when an obstacle appears; return smoothly when clear.
        if (obstructed && safeDistance < currentDistance)
        {
            currentDistance = safeDistance;
            distanceVelocity = 0f;
        }
        else
        {
            currentDistance = Mathf.SmoothDamp(
                currentDistance,
                safeDistance,
                ref distanceVelocity,
                collisionReturnSmoothTime
            );
        }

        Vector3 desiredPosition = pivot + cameraDirection * currentDistance;
        transform.rotation = orbitRotation;

        // Never smooth through an obstacle.
        if (obstructed || followSmoothTime <= 0f)
            transform.position = desiredPosition;
        else
            transform.position = Vector3.SmoothDamp(
                transform.position,
                desiredPosition,
                ref positionVelocity,
                followSmoothTime
            );
    }

    private void HandleMouseLook()
    {
        // RpgGameplayPanel unlocks the cursor while a dialogue/shop/inventory is open.
        // Mouse-look resumes automatically when that UI restores the locked cursor.
        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        float mouseX = Input.GetAxisRaw("Mouse X");
        float mouseY = Input.GetAxisRaw("Mouse Y");

        yaw += mouseX * mouseSensitivity;
        pitch += (invertMouseY ? mouseY : -mouseY) * mouseSensitivity;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
    }

    private void HandleZoomInput()
    {
        // Ignore scroll while a UI has unlocked the cursor.
        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) < 0.001f)
            return;

        distance = Mathf.Clamp(distance - scroll * zoomSpeed * 10f, minDistance, maxDistance);
    }

    private void SetGameplayCursorLock(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private Vector3 GetPivotPosition()
    {
        return target.position + targetOffset;
    }

    private float GetSafeDistance(Vector3 origin, Vector3 direction, float wantedDistance, out bool obstructed)
    {
        obstructed = false;
        float nearestDistance = wantedDistance;

        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            collisionRadius,
            direction,
            hitBuffer,
            wantedDistance,
            collisionMask,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = hitBuffer[i].collider;
            if (hitCollider == null)
                continue;

            Transform hitTransform = hitCollider.transform;
            if (hitTransform == target || hitTransform.IsChildOf(target))
                continue;

            if (hitBuffer[i].distance < nearestDistance)
                nearestDistance = hitBuffer[i].distance;
        }

        if (nearestDistance < wantedDistance)
        {
            obstructed = true;
            return Mathf.Clamp(nearestDistance - collisionBuffer, 0.1f, maxDistance);
        }

        return wantedDistance;
    }

    private void OnValidate()
    {
        minDistance = Mathf.Max(0.1f, minDistance);
        maxDistance = Mathf.Max(minDistance + 0.1f, maxDistance);
        distance = Mathf.Clamp(distance, minDistance, maxDistance);
        maxPitch = Mathf.Max(minPitch, maxPitch);
        collisionRadius = Mathf.Max(0.01f, collisionRadius);
    }
}
