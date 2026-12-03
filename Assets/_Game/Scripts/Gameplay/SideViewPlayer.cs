using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public sealed class SideViewPlayer : MonoBehaviour
{
    [SerializeField] private float walkSpeed = 3.5f;
    [SerializeField] private LayerMask groundLayers = ~0;
    [SerializeField, Range(0f, 75f)] private float groundSlopeLimit = 45f;
    [SerializeField, Range(0f, 0.12f)] private float groundSnapDistance = 0.065f;
    [Tooltip("Shift speed multiplier. 1 = no running (the default for scenes that never asked for it).")]
    [SerializeField, Min(1f)] private float runMultiplier = 1f;
    [Tooltip("Space take-off speed in m/s. 0 = no jumping, so Space stays free for scene actions.")]
    [SerializeField, Min(0f)] private float jumpSpeed;
    [Tooltip("Ground acceleration towards the input speed, m/s². Lower = heavier start.")]
    [SerializeField, Min(1f)] private float acceleration = 15f;
    [Tooltip("Deceleration when the key is released or reversed, m/s². Lower = he carries his weight into the stop.")]
    [SerializeField, Min(1f)] private float braking = 24f;
    internal float Acceleration { get => acceleration; set => acceleration = Mathf.Max(1f, value); }
    internal float Braking { get => braking; set => braking = Mathf.Max(1f, value); }

    [Tooltip("The first opposite direction press faces the camera. A fresh direction press completes the turn.")]
    [SerializeField] private bool turnThroughCamera = true;

    internal const float CameraTurnSeconds = 0.5f;
    // Holding the opposite direction this long turns him straight round to it (through the camera side,
    // without stopping); a short tap still stops him facing the camera until the next press.
    internal const float HoldToTurnSeconds = 0.22f;
    internal const float DirectTurnSeconds = 0.42f;
    internal bool DirectTurn { get; private set; }
    internal float TurnSeconds => DirectTurn ? DirectTurnSeconds : CameraTurnSeconds;
    private int turnPressDirection;
    private float turnPressTime;
    internal bool FacingCamera { get; private set; }
    internal bool FinishingDirectionTurn => Time.time < directionTurnUntil && !FacingCamera;
    internal bool DirectionTurnActive => FacingCamera || FinishingDirectionTurn;
    internal bool AllowDirectionTurn { get; set; } = true;
    private bool hasPrisonerModel;
    private int heldDirection;
    private int queuedTurnDirection;
    private float directionTurnUntil;

    private readonly RaycastHit[] supportHits = new RaycastHit[12];
    private Rigidbody body;
    private CapsuleCollider capsule;
    private CellMotion cellMotion;
    private float moveInput;
    private bool jumpQueued;
    public bool Crouching { get; private set; }
    internal bool IsGrounded { get; private set; }
    internal bool Running { get; private set; }
    internal bool JumpAllowed { get; set; } = true;
    internal float MoveInput => moveInput;
    // The held direction before the turn-through-camera gate (the gate zeroes MoveInput while he turns).
    internal float HeldInput { get; private set; }
    internal float WalkSpeed => walkSpeed;
    internal float DoorwayWalkSpeed { get; private set; }

    // Scene-driven extras (off by default): a run-and-Ctrl slide, a forced crouch under low cover and a short stun.
    internal bool SlideAllowed { get; set; }
    internal bool ForceCrouch { get; set; }
    internal bool Sliding => slideTime > 0f;
    internal bool Stunned => Time.time < stunUntil;
    // Thrown (off a swinging chain): keep the take-off velocity until the next landing.
    internal bool Ballistic { get; private set; }
    private float ballisticFrom;

    internal void Throw(Vector3 velocity)
    {
        Ballistic = true;
        ballisticFrom = Time.time;
        IsGrounded = false;
        slideTime = 0f;
        if (!body.isKinematic)
            body.linearVelocity = velocity;
    }

    internal void EndThrow() => Ballistic = false;

    // Scene scripts: start a slide now, at the current speed (running under a low beam in the city chase).
    internal void StartSlide()
    {
        if (!SlideAllowed || !IsGrounded || Sliding) return;
        slideTime = SlideSeconds;
        slideSpeed = body.linearVelocity.x;
    }
    internal const float SlideSeconds = 0.9f;
    private float slideTime;
    private float slideSpeed;
    private float stunUntil;

    internal float RunMultiplier => runMultiplier;
    internal float JumpSpeed => jumpSpeed;

    internal void SetMoves(float run, float jump)
    {
        runMultiplier = Mathf.Max(1f, run);
        jumpSpeed = Mathf.Max(0f, jump);
    }

    internal void Knockback(float velocityX, float seconds)
    {
        slideTime = 0f;
        stunUntil = Time.time + seconds;
        if (body.isKinematic)
            return;
        Vector3 velocity = body.linearVelocity;
        velocity.x = velocityX;
        velocity.y = Mathf.Max(velocity.y, 1.4f);
        body.linearVelocity = velocity;
        IsGrounded = false;
    }

    internal static bool CanReadInput
    {
        get
        {
            var game = GameManager.Instance;
            return Time.timeScale > 0f && (game == null || game.IsInputEnabled);
        }
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        walkSpeed *= PhoneView.MoveSpeedNow;   // phone: a calmer pace (see PhoneView)
        cellMotion = GetComponent<CellMotion>();
        hasPrisonerModel = GetComponentInChildren<PrisonerAnimatorBridge>() != null;
        if (cellMotion != null)
        {
            capsule = GetComponent<CapsuleCollider>();
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }
        body.constraints |= RigidbodyConstraints.FreezePositionZ
            | RigidbodyConstraints.FreezeRotation;
    }

    private void Update()
    {
        bool canRead = CanReadInput;
        bool ctrlDown = GameInput.GetKeyDown(KeyCode.LeftControl) || GameInput.GetKeyDown(KeyCode.RightControl);
        if (SlideAllowed && canRead && ctrlDown && Running && IsGrounded && !Stunned
            && Mathf.Abs(body.linearVelocity.x) > walkSpeed * 1.25f)
        {
            slideTime = SlideSeconds;
            slideSpeed = body.linearVelocity.x;
        }
        if (slideTime > 0f)
            slideTime -= Time.deltaTime;
        Crouching = cellMotion != null && canRead && (GameInput.GetKey(KeyCode.LeftControl) || GameInput.GetKey(KeyCode.RightControl)
            || ForceCrouch || Sliding);
        Running = canRead && runMultiplier > 1f && !Crouching &&
            (GameInput.GetKey(KeyCode.LeftShift) || GameInput.GetKey(KeyCode.RightShift));
        float horizontal = canRead ? GameInput.GetAxisRaw("Horizontal") : 0f;
        HeldInput = horizontal;
        // Phone: a plain turn straight to the other side, no stop facing the camera.
        moveInput = turnThroughCamera && !PhoneView.Active && hasPrisonerModel && cellMotion != null
            ? GateTurn(horizontal, canRead)
            : horizontal;
        if (canRead && !DirectionTurnActive && jumpSpeed > 0f && JumpAllowed && GameInput.GetKeyDown(KeyCode.Space))
            jumpQueued = true;
    }

    private float GateTurn(float horizontal, bool canRead)
    {
        int direction = horizontal > 0.5f ? 1 : horizontal < -0.5f ? -1 : 0;
        bool pressed = direction != 0 && direction != heldDirection;
        heldDirection = direction;
        if (!canRead)
            return 0f;
        if (!AllowDirectionTurn || cellMotion.Busy || !IsGrounded || Crouching)
        {
            CancelDirectionTurn();
            return horizontal;
        }

        if (FacingCamera)
        {
            if (turnPressDirection != 0)
            {
                if (direction != turnPressDirection)
                    turnPressDirection = 0;      // a tap: he stays facing the camera
                else if (Time.time - turnPressTime >= HoldToTurnSeconds)
                {
                    // Held: carry straight on round to the new side.
                    cellMotion.Face(direction);
                    turnPressDirection = 0;
                    queuedTurnDirection = 0;
                    FacingCamera = false;
                    DirectTurn = true;
                    directionTurnUntil = Time.time + DirectTurnSeconds;
                    return 0f;
                }
            }
            if (pressed)
                queuedTurnDirection = direction;
            if (queuedTurnDirection != 0 && Time.time >= directionTurnUntil)
            {
                cellMotion.Face(queuedTurnDirection);
                queuedTurnDirection = 0;
                FacingCamera = false;
                DirectTurn = false;
                directionTurnUntil = Time.time + CameraTurnSeconds;
            }
            return 0f;
        }

        if (FinishingDirectionTurn)
            return 0f;
        if (pressed && direction != cellMotion.Facing)
        {
            FacingCamera = true;
            DirectTurn = false;
            turnPressDirection = direction;
            turnPressTime = Time.time;
            directionTurnUntil = Time.time + CameraTurnSeconds;
            return 0f;
        }
        return horizontal;
    }

    private void CancelDirectionTurn()
    {
        DirectTurn = false;
        turnPressDirection = 0;
        FacingCamera = false;
        directionTurnUntil = 0f;
        queuedTurnDirection = 0;
    }

    internal void SetDoorwayWalk(bool active)
    {
        CancelDirectionTurn();
        DoorwayWalkSpeed = 0f;
        moveInput = 0f;
        Crouching = false;
        Running = false;
        jumpQueued = false;
        if (active)
        {
            IsGrounded = true;
            if (!body.isKinematic)
                body.linearVelocity = Vector3.zero;
            body.interpolation = RigidbodyInterpolation.None;
        }
        body.isKinematic = active;
        if (!active)
            body.interpolation = RigidbodyInterpolation.Interpolate;
        enabled = !active;
    }

    internal void PlaceInDoorway(Vector3 position, Quaternion rotation, bool stepping = false)
    {
        // Door paths can turn into the depth of the scene while the Rigidbody is kinematic.
        Vector3 displacement = position - transform.position;
        displacement.y = 0f;
        DoorwayWalkSpeed = stepping && Time.deltaTime > 0f ? displacement.magnitude / Time.deltaTime : 0f;
        body.position = position;
        body.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
    }

    private void FixedUpdate()
    {
        Vector3 velocity = body.linearVelocity;
        bool movingAllowed = CanReadInput && (cellMotion == null || !cellMotion.Busy);
        float target = movingAllowed ? moveInput * walkSpeed * (Crouching ? 0.44f : Running ? runMultiplier : 1f) : 0f;
        if (Ballistic)
        {
            if (IsGrounded && velocity.y <= 0.05f && Time.time > ballisticFrom + 0.15f)
                Ballistic = false;
        }
        else if (Stunned)
            velocity.x = Mathf.MoveTowards(velocity.x, 0f, 9f * Time.fixedDeltaTime);
        else if (Sliding)
        {
            // The slide carries the run speed and bleeds it off towards a crouch walk.
            slideSpeed = Mathf.MoveTowards(slideSpeed, Mathf.Sign(slideSpeed) * walkSpeed * 0.5f, 2.2f * Time.fixedDeltaTime);
            velocity.x = slideSpeed;
        }
        else if (cellMotion == null || !movingAllowed)
            velocity.x = target;
        else
        {
            bool braking = Mathf.Abs(target) < 0.01f || velocity.x * target < 0f;
            velocity.x = Mathf.MoveTowards(velocity.x, target, (braking ? this.braking : acceleration) * Time.fixedDeltaTime);
        }
        UpdateGrounding(ref velocity);
        if (jumpQueued)
        {
            jumpQueued = false;
            if (IsGrounded && movingAllowed && JumpAllowed && !Stunned && !Crouching)
            {
                velocity.y = jumpSpeed;
                IsGrounded = false;
            }
        }
        body.linearVelocity = velocity;
    }

    private void UpdateGrounding(ref Vector3 velocity)
    {
        if (capsule == null || capsule.direction != 1)
            return;

        Vector3 foot = body.position + body.rotation * (capsule.center - Vector3.up * (capsule.height * 0.5f));
        const float contactAllowance = 0.025f;
        bool wasGrounded = IsGrounded;
        float below = Mathf.Max(contactAllowance, groundSnapDistance);
        RaycastHit hit = default;
        if (!TryGetSupport(foot, 0.10f, below, out hit))
        {
            IsGrounded = false;
            return;
        }
        // On a slope (stairs as a ramp) the round bottom of the capsule rests a little above the surface under its
        // lowest point, and walking up it lifts the body: neither is leaving the ground. Flat floors are unchanged.
        float ny = Mathf.Clamp(hit.normal.y, 0.1f, 1f);
        float slopeGap = capsule.radius * (1f / ny - 1f);
        float slopeRise = Mathf.Abs(velocity.x) * Mathf.Sqrt(1f - ny * ny) / ny;
        float gap = foot.y - hit.point.y - slopeGap;
        IsGrounded = velocity.y <= 0.20f + slopeRise && (wasGrounded || gap <= contactAllowance);
        if (!IsGrounded)
            return;

        if (wasGrounded && gap > contactAllowance)
        {
            // Let PhysX cover a small downward step before the next contact instead of moving the Transform.
            velocity.y = Mathf.Min(velocity.y, -gap / Time.fixedDeltaTime);
        }
    }

    internal bool TryGetSupport(Vector3 sole, float above, float below, out RaycastHit closest)
    {
        int count = Physics.RaycastNonAlloc(sole + Vector3.up * above, Vector3.down, supportHits,
            above + below, groundLayers, QueryTriggerInteraction.Ignore);
        float minDistance = float.PositiveInfinity;
        float minimumUp = Mathf.Cos(groundSlopeLimit * Mathf.Deg2Rad);
        closest = default;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = supportHits[i];
            Collider surface = hit.collider;
            if (surface == null || hit.rigidbody == body || hit.normal.y < minimumUp
                || Physics.GetIgnoreLayerCollision(gameObject.layer, surface.gameObject.layer)
                || (capsule != null && Physics.GetIgnoreCollision(capsule, surface)) || hit.distance >= minDistance)
                continue;

            closest = hit;
            minDistance = hit.distance;
        }

        return closest.collider != null;
    }
}
