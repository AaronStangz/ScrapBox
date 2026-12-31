using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Put this on the Player root. The root's pivot is at the player's FEET.
[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Child object that holds the camera")]
    [SerializeField] private Transform cameraHolder;
    [SerializeField] private LayerMask groundMask = ~0;

    [Header("Walk / Run")]
    [SerializeField] private float walkSpeed = 4.5f;
    [SerializeField] private float runSpeed = 7.5f;
    [SerializeField] private float crouchSpeed = 2.5f;
    [SerializeField] private float acceleration = 50f;
    [SerializeField] private float airAcceleration = 10f;
    [SerializeField] private float gravity = 25f;

    [Header("Jump")]
    [SerializeField] private float jumpHeight = 1.1f;
    [SerializeField] private float slideJumpBoost = 3f;
    [SerializeField] private float maxSlideJumpSpeed = 18f;

    [Header("Dash")]
    [Tooltip("Tick to start with the dash. Otherwise a DashPickup unlocks it.")]
    [SerializeField] private bool hasDash = false;
    [SerializeField] private float dashSpeed = 22f;
    [SerializeField] private float dashDuration = 0.18f;
    [SerializeField] private float dashCooldown = 1f;

    [Header("Debug")]
    [SerializeField] private bool showDebug = true;

    [Header("Slide")]
    [SerializeField] private float minSpeedToSlide = 6f;
    [SerializeField] private float slideBoost = 3f;
    [SerializeField] private float maxSlideSpeed = 16f;
    [SerializeField] private float slideEndSpeed = 3f;
    [SerializeField] private float slideFriction = 6f;
    [SerializeField] private float slopeSlideAcceleration = 25f;
    [SerializeField] private float slideSteerDegrees = 60f;
    [SerializeField] private float slideCooldown = 0.4f;

    [Header("Steps and Slopes")]
    [SerializeField] private float stepHeight = 0.35f;
    [SerializeField] private float groundSnapDistance = 0.4f;
    [SerializeField] private float stepSmoothing = 12f;
    [SerializeField, Range(0f, 89f)] private float maxSlopeAngle = 45f;

    [Header("Height")]
    [SerializeField] private float standingHeight = 1.8f;
    [SerializeField] private float crouchHeight = 1f;
    [SerializeField] private float eyeBelowTop = 0.15f;
    [SerializeField] private float heightChangeSpeed = 8f;

    public bool IsGrounded { get; private set; }
    public bool IsRunning { get; private set; }
    public bool IsSliding { get; private set; }
    public bool IsCrouching { get; private set; }
    public bool IsDashing { get; private set; }
    public bool HasDash => hasDash;
    public Vector3 Velocity => velocity;

    // PlayerAudio listens to these. Effects or camera shake can use them too.
    public event Action Jumped;
    public event Action<float> Landed; // Passes the downward speed at impact.
    public event Action Dashed;
    public event Action DashUnlocked;

    private CharacterController controller;
    private Transform view;
    private InputAction moveAction, runAction, crouchAction, jumpAction, dashAction;
    private readonly Collider[] overlaps = new Collider[8];

    private Vector3 velocity;
    private Vector3 groundNormal = Vector3.up;
    private float nextSlideTime;
    private float cameraStepOffset;

    private Vector3 dashDirection;
    private float dashExitSpeed;
    private float dashTimeLeft;
    private float nextDashTime;
    private bool airDashUsed;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        Camera cam = GetComponentInChildren<Camera>();
        if (cam == null) cam = Camera.main;
        view = cam != null ? cam.transform : transform;
        controller.height = standingHeight;
        controller.center = Vector3.up * (standingHeight * 0.5f);
        controller.slopeLimit = maxSlopeAngle;
        controller.stepOffset = stepHeight;
        controller.minMoveDistance = 0f;

        moveAction = new InputAction("Move", InputActionType.Value);
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");
        moveAction.AddBinding("<Gamepad>/leftStick");

        runAction = new InputAction("Run", InputActionType.Button);
        runAction.AddBinding("<Keyboard>/leftShift");
        runAction.AddBinding("<Gamepad>/leftStickPress");

        crouchAction = new InputAction("Crouch", InputActionType.Button);
        crouchAction.AddBinding("<Keyboard>/leftCtrl");
        crouchAction.AddBinding("<Keyboard>/c");
        crouchAction.AddBinding("<Gamepad>/buttonEast");

        jumpAction = new InputAction("Jump", InputActionType.Button);
        jumpAction.AddBinding("<Keyboard>/space");
        jumpAction.AddBinding("<Gamepad>/buttonSouth");

        dashAction = new InputAction("Dash", InputActionType.Button);
        dashAction.AddBinding("<Keyboard>/q");
        dashAction.AddBinding("<Gamepad>/rightShoulder");
    }

    private void OnEnable()
    {
        moveAction.Enable();
        runAction.Enable();
        crouchAction.Enable();
        jumpAction.Enable();
        dashAction.Enable();
    }

    private void OnDisable()
    {
        moveAction.Disable();
        runAction.Disable();
        crouchAction.Disable();
        jumpAction.Disable();
        dashAction.Disable();
    }

    private void OnDestroy()
    {
        moveAction.Dispose();
        runAction.Dispose();
        crouchAction.Dispose();
        jumpAction.Dispose();
        dashAction.Dispose();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector2 input = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        // Move relative to where the camera is looking, ignoring up/down tilt.
        Quaternion heading = Quaternion.Euler(0f, view.eulerAngles.y, 0f);
        Vector3 wishDir = heading * new Vector3(input.x, 0f, input.y);

        bool hasGround = ProbeGround(out groundNormal);
        float slopeAngle = hasGround ? Vector3.Angle(groundNormal, Vector3.up) : 0f;
        bool onSteepSlope = hasGround && slopeAngle > maxSlopeAngle && controller.isGrounded;

        if (IsGrounded) airDashUsed = false;
        if (dashAction.WasPressedThisFrame() && !onSteepSlope) TryStartDash(wishDir, heading);

        // No sliding or jumping until the dash is over.
        if (!IsDashing)
        {
            if (crouchAction.WasPressedThisFrame()) TryStartSlide();
            if (jumpAction.WasPressedThisFrame()) TryJump();
        }

        if (IsDashing) UpdateDash(onSteepSlope, dt);
        else if (IsSliding) UpdateSlide(wishDir, dt);
        else if (IsGrounded) UpdateGroundMovement(input, wishDir, dt);
        else UpdateAirMovement(wishDir, dt);

        UpdateHeight(dt);
        Move(onSteepSlope, slopeAngle, dt);
        UpdateCameraHeight(dt);
    }

    private void UpdateGroundMovement(Vector2 input, Vector3 wishDir, float dt)
    {
        // Running only works while moving forward.
        IsRunning = runAction.IsPressed() && input.y > 0.1f && !IsCrouching;

        float speed = IsCrouching ? crouchSpeed : IsRunning ? runSpeed : walkSpeed;
        Vector3 horizontal = Flatten(velocity);
        horizontal = Vector3.MoveTowards(horizontal, wishDir * speed, acceleration * dt);
        velocity = horizontal;
    }

    private void UpdateAirMovement(Vector3 wishDir, float dt)
    {
        IsRunning = false;
        Vector3 horizontal = Flatten(velocity);

        // Steer in the air without losing momentum from a run or slide.
        if (wishDir.sqrMagnitude > 0.01f)
        {
            float speed = Mathf.Max(horizontal.magnitude, walkSpeed);
            horizontal = Vector3.MoveTowards(horizontal, wishDir.normalized * speed, airAcceleration * dt);
        }

        velocity = new Vector3(horizontal.x, velocity.y, horizontal.z);
    }

    // Called by DashPickup.
    public void UnlockDash()
    {
        if (hasDash) return;
        hasDash = true;
        DashUnlocked?.Invoke();
    }

    private void TryStartDash(Vector3 wishDir, Quaternion heading)
    {
        if (!hasDash || IsDashing || Time.time < nextDashTime) return;

        // One dash per jump or fall. It comes back on landing.
        if (!IsGrounded)
        {
            if (airDashUsed) return;
            airDashUsed = true;
        }

        if (IsSliding)
        {
            IsSliding = false;
            nextSlideTime = Time.time + slideCooldown;
        }

        // Dash where the player is steering, or straight ahead with no input.
        dashDirection = wishDir.sqrMagnitude > 0.01f ? wishDir.normalized : heading * Vector3.forward;
        dashExitSpeed = Mathf.Max(Flatten(velocity).magnitude, walkSpeed);
        dashTimeLeft = dashDuration;
        nextDashTime = Time.time + dashDuration + dashCooldown;
        IsDashing = true;
        IsRunning = false;
        Dashed?.Invoke();
    }

    private void UpdateDash(bool onSteepSlope, float dt)
    {
        dashTimeLeft -= dt;
        if (dashTimeLeft <= 0f || onSteepSlope)
        {
            // Return to the speed from before the dash instead of flying onward.
            IsDashing = false;
            velocity = dashDirection * dashExitSpeed;
            return;
        }

        // Zero vertical speed keeps air dashes level.
        velocity = dashDirection * dashSpeed;
    }

    private void TryJump()
    {
        // No jumping while crouched, but jumping out of a slide is allowed.
        if (!IsGrounded || (IsCrouching && !IsSliding)) return;

        if (IsSliding)
        {
            IsSliding = false;
            nextSlideTime = Time.time + slideCooldown;

            // Extra forward speed for jumping out of a slide.
            Vector3 horizontal = Flatten(velocity);
            float speed = Mathf.Min(horizontal.magnitude + slideJumpBoost, maxSlideJumpSpeed);
            velocity = horizontal.normalized * speed;
        }

        velocity.y = Mathf.Sqrt(2f * gravity * jumpHeight);
        IsGrounded = false;
        Jumped?.Invoke();
    }

    private void TryStartSlide()
    {
        Vector3 horizontal = Flatten(velocity);
        if (IsSliding || !IsGrounded || Time.time < nextSlideTime) return;
        if (horizontal.magnitude < minSpeedToSlide) return;

        IsSliding = true;
        IsRunning = false;
        float speed = Mathf.Min(horizontal.magnitude + slideBoost, maxSlideSpeed);
        velocity = horizontal.normalized * speed;
    }

    private void UpdateSlide(Vector3 wishDir, float dt)
    {
        Vector3 horizontal = Flatten(velocity);

        // Limited steering.
        if (wishDir.sqrMagnitude > 0.01f && Vector3.Dot(horizontal, wishDir) > 0f)
        {
            horizontal = Vector3.RotateTowards(horizontal, wishDir.normalized * horizontal.magnitude,
                slideSteerDegrees * Mathf.Deg2Rad * dt, 0f);
        }

        horizontal = Vector3.MoveTowards(horizontal, Vector3.zero, slideFriction * dt);

        // Downhill speeds you up, uphill slows you down.
        Vector3 downhill = Flatten(Vector3.ProjectOnPlane(Vector3.down, groundNormal));
        horizontal += downhill * (slopeSlideAcceleration * dt);
        horizontal = Vector3.ClampMagnitude(horizontal, maxSlideSpeed);
        velocity = horizontal;

        if (!IsGrounded || !crouchAction.IsPressed() || horizontal.magnitude < slideEndSpeed)
        {
            IsSliding = false;
            nextSlideTime = Time.time + slideCooldown;
        }
    }

    private void Move(bool onSteepSlope, float slopeAngle, float dt)
    {
        bool wasGrounded = IsGrounded;
        float startY = transform.position.y;
        Vector3 motion;

        if (onSteepSlope)
        {
            // Too steep to stand on: slide down it.
            velocity += Vector3.down * (gravity * dt);
            velocity = Vector3.ProjectOnPlane(velocity, groundNormal);
            motion = velocity + Vector3.down * 2f;
        }
        else if (wasGrounded)
        {
            // Follow ramps at a constant speed, with a small push to keep contact.
            velocity.y = 0f;
            motion = Vector3.ProjectOnPlane(velocity, groundNormal).normalized * velocity.magnitude;
            motion += Vector3.down * 2f;
        }
        else
        {
            velocity.y -= gravity * dt;
            motion = velocity;
        }

        // Step climbing only while grounded, which avoids mid-air ledge popping.
        controller.stepOffset = wasGrounded && !onSteepSlope ? stepHeight : 0f;
        CollisionFlags flags = controller.Move(motion * dt);

        // Stop rising after hitting a ceiling.
        if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;

        // Snap down stairs and over ramp crests instead of bouncing off them.
        if (wasGrounded && !controller.isGrounded && !onSteepSlope
            && ProbeGround(out Vector3 normal) && Vector3.Angle(normal, Vector3.up) <= maxSlopeAngle)
        {
            controller.Move(Vector3.down * groundSnapDistance);
        }

        IsGrounded = controller.isGrounded && !onSteepSlope && slopeAngle <= maxSlopeAngle;
        float impactSpeed = -velocity.y;
        if (IsGrounded) velocity.y = 0f;
        if (!wasGrounded && IsGrounded) Landed?.Invoke(impactSpeed);

        // Offset the camera against sudden height changes on stairs.
        float deltaY = transform.position.y - startY;
        if (wasGrounded && IsGrounded && slopeAngle < 5f && Mathf.Abs(deltaY) > 0.005f)
        {
            cameraStepOffset = Mathf.Clamp(cameraStepOffset - deltaY, -stepHeight, stepHeight);
        }
    }

    private bool ProbeGround(out Vector3 normal)
    {
        float radius = controller.radius;
        Vector3 origin = transform.position + Vector3.up * (radius + 0.05f);

        // A ray gives the true surface normal, even at the edge of a stair.
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit,
                radius + 0.05f + groundSnapDistance, groundMask, QueryTriggerInteraction.Ignore))
        {
            normal = hit.normal;
            return true;
        }

        // The sphere catches ledges that the center ray misses.
        float castRadius = radius * 0.9f;
        if (Physics.SphereCast(origin, castRadius, Vector3.down, out hit,
                radius + 0.05f - castRadius + groundSnapDistance, groundMask, QueryTriggerInteraction.Ignore))
        {
            normal = hit.normal;
            return true;
        }

        normal = Vector3.up;
        return false;
    }

    private void UpdateHeight(float dt)
    {
        bool wantsCrouch = IsSliding || crouchAction.IsPressed();
        IsCrouching = wantsCrouch || (controller.height < standingHeight - 0.01f && !CanStand());

        float target = IsCrouching ? crouchHeight : standingHeight;
        controller.height = Mathf.MoveTowards(controller.height, target, heightChangeSpeed * dt);
        controller.center = Vector3.up * (controller.height * 0.5f);
    }

    private bool CanStand()
    {
        float radius = controller.radius * 0.95f;
        Vector3 bottom = transform.position + Vector3.up * (controller.height - radius);
        Vector3 top = transform.position + Vector3.up * (standingHeight - radius);

        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, overlaps,
            groundMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            if (overlaps[i].transform.root != transform.root) return false;
        }
        return true;
    }

    private void UpdateCameraHeight(float dt)
    {
        if (cameraHolder == null) return;

        cameraStepOffset = Mathf.Lerp(cameraStepOffset, 0f, 1f - Mathf.Exp(-stepSmoothing * dt));
        Vector3 position = cameraHolder.localPosition;
        position.y = controller.height - eyeBelowTop + cameraStepOffset;
        cameraHolder.localPosition = position;
    }

    private void OnGUI()
    {
        if (!showDebug) return;

        GUI.Box(new Rect(10, 10, 260, 125), "");
        GUI.Label(new Rect(20, 15, 240, 115),
            $"Move input: {moveAction.ReadValue<Vector2>()}\n" +
            $"Run key: {runAction.IsPressed()}   Jump key: {jumpAction.IsPressed()}\n" +
            $"Crouch key: {crouchAction.IsPressed()}\n" +
            $"Grounded: {IsGrounded}   Crouching: {IsCrouching}\n" +
            $"Speed: {Flatten(velocity).magnitude:F1}\n" +
            $"Dash: {(!hasDash ? "locked" : Time.time < nextDashTime ? "cooldown" : "ready")}");
    }

    private static Vector3 Flatten(Vector3 v) => new Vector3(v.x, 0f, v.z);
}