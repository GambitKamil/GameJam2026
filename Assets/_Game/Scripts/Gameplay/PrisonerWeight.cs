using UnityEngine;

// Body weight on top of PrisonerAnimatorBridge (visual and sound only, no gameplay state):
// feet planted on uneven ground with the pelvis lowered to reach, the torso leaning
// into acceleration and back when braking, and a knee dip on landing that scales with the fall.
// Lives on the model root next to the Animator; runs after the bridge's LateUpdate.
[DefaultExecutionOrder(1010)]
[RequireComponent(typeof(Animator))]
public sealed class PrisonerWeight : MonoBehaviour
{
    [Header("Feet on the ground")]
    [SerializeField] private bool footPlacement = true;
    [SerializeField] private LayerMask groundLayers = ~0;
    [Tooltip("Largest step up or down a planted foot follows, metres.")]
    [SerializeField, Range(0.05f, 0.5f)] public float maxStep = 0.3f;
    [Tooltip("Animated foot lift (m) over which IK fades out, so a swinging foot is not pulled down.")]
    [SerializeField, Range(0.04f, 0.4f)] public float liftFade = 0.16f;
    [SerializeField, Range(1f, 30f)] public float pelvisFollow = 10f;

    [Header("Lean into acceleration")]
    [Tooltip("Degrees of torso lean per m/s² of horizontal acceleration.")]
    [SerializeField, Range(0f, 4f)] public float leanPerAcceleration = 0.9f;
    [Tooltip("Constant forward lean per m/s of speed (running leans in).")]
    [SerializeField, Range(0f, 4f)] public float leanPerSpeed = 1.2f;
    [SerializeField, Range(0f, 30f)] public float maxLean = 14f;
    [SerializeField, Range(1f, 30f)] public float leanResponse = 7f;

    [Header("Landing")]
    [Tooltip("Pelvis dip (m) per m/s of fall speed at touchdown.")]
    [SerializeField, Range(0f, 0.06f)] public float dipPerFallSpeed = 0.028f;
    [SerializeField, Range(0f, 0.3f)] public float maxDip = 0.16f;
    [SerializeField, Range(0.05f, 0.8f)] public float dipRecover = 0.28f;

    private Animator animator;
    private PrisonerAnimatorBridge bridge;
    private SideViewPlayer player;
    private CellMotion motion;
    private Rigidbody body;
    private Transform spine;
    private Transform chest;

    private float pelvisOffset;
    private float lean;
    private float lastSpeed;
    private float smoothedAcceleration;
    private bool wasGrounded = true;
    private float fallSpeed;
    private float dip;
    private float dipVelocity;
    private readonly float[] restHeight = { 0.1f, 0.1f };
    private PrisonSfx landingSound;
    private AudioClip[] landingClips;
    private int lastLanding;

    // Read by the tuning panel and the landing camera kick.
    public float LastLandingSpeed { get; private set; }
    public event System.Action<float> Landed;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        bridge = GetComponent<PrisonerAnimatorBridge>();
        player = GetComponentInParent<SideViewPlayer>();
        motion = GetComponentInParent<CellMotion>();
        body = player != null ? player.GetComponent<Rigidbody>() : null;
        spine = animator.GetBoneTransform(HumanBodyBones.Spine);
        chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        landingClips = PrisonSfx.LoadAll("Landing");
        landingSound = PrisonSfx.Create(transform, "Landing sound");
    }

    private bool FreeToMove =>
        player != null && player.enabled && bridge != null && !bridge.Overridden && !bridge.Staged
        && (motion == null || (!motion.WakingUp && !motion.Busy));

    private void Update()
    {
        if (player == null || body == null)
            return;
        bool grounded = player.IsGrounded;
        float vy = body.isKinematic ? 0f : body.linearVelocity.y;
        if (!grounded)
            fallSpeed = Mathf.Max(fallSpeed, -vy);
        else if (!wasGrounded)
        {
            LastLandingSpeed = fallSpeed;
            if (fallSpeed > 1.5f && FreeToMove)
            {
                dip = Mathf.Min(maxDip, fallSpeed * dipPerFallSpeed);
                landingSound.PlayStep(landingClips, ref lastLanding, Mathf.Lerp(0.3f, 0.85f, Mathf.InverseLerp(1.5f, 7f, fallSpeed)));
                Landed?.Invoke(fallSpeed);
            }
            fallSpeed = 0f;
        }
        wasGrounded = grounded;
        dip = Mathf.SmoothDamp(dip, 0f, ref dipVelocity, dipRecover);
    }

    private void OnAnimatorIK(int layerIndex)
    {
        bool active = footPlacement && FreeToMove && player.IsGrounded;
        float drop = 0f;
        drop = Mathf.Min(drop, PlaceFoot(AvatarIKGoal.LeftFoot, 0, active));
        drop = Mathf.Min(drop, PlaceFoot(AvatarIKGoal.RightFoot, 1, active));
        pelvisOffset = Mathf.Lerp(pelvisOffset, active ? drop : 0f, 1f - Mathf.Exp(-pelvisFollow * Time.deltaTime));
        float total = pelvisOffset - dip;
        if (Mathf.Abs(total) > 0.0005f)
            animator.bodyPosition += Vector3.up * total;
    }

    // Returns how far this foot's ground is below the support plane (negative = lower), weighted by contact.
    private float PlaceFoot(AvatarIKGoal goal, int index, bool active)
    {
        if (!active)
        {
            animator.SetIKPositionWeight(goal, 0f);
            animator.SetIKRotationWeight(goal, 0f);
            return 0f;
        }

        Vector3 foot = animator.GetIKPosition(goal);
        float plane = transform.position.y;
        float lift = foot.y - plane;
        // Learn the ankle height of a planted foot: follow lows quickly, highs very slowly.
        restHeight[index] = lift < restHeight[index]
            ? Mathf.Lerp(restHeight[index], lift, 0.5f)
            : Mathf.Lerp(restHeight[index], lift, 0.002f);
        float contact = 1f - Mathf.SmoothStep(0f, 1f, (lift - restHeight[index]) / liftFade);

        Vector3 origin = new Vector3(foot.x, plane + maxStep + 0.2f, foot.z);
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, maxStep * 2f + 0.2f, groundLayers, QueryTriggerInteraction.Ignore)
            || hit.rigidbody == body)
        {
            animator.SetIKPositionWeight(goal, 0f);
            animator.SetIKRotationWeight(goal, 0f);
            return 0f;
        }

        float step = Mathf.Clamp(hit.point.y - plane, -maxStep, maxStep);
        animator.SetIKPositionWeight(goal, contact);
        animator.SetIKPosition(goal, foot + Vector3.up * step);
        animator.SetIKRotationWeight(goal, contact * 0.8f);
        animator.SetIKRotation(goal, Quaternion.FromToRotation(Vector3.up, hit.normal) * animator.GetIKRotation(goal));
        return step < 0f ? step * contact : 0f;
    }

    private void LateUpdate()
    {
        if (body == null || spine == null || Time.deltaTime <= 0f)
            return;
        float speed = body.isKinematic ? 0f : body.linearVelocity.x;
        float acceleration = (speed - lastSpeed) / Time.deltaTime;
        lastSpeed = speed;
        smoothedAcceleration = Mathf.Lerp(smoothedAcceleration, acceleration, 1f - Mathf.Exp(-12f * Time.deltaTime));

        float facing = motion != null ? motion.Facing : Mathf.Sign(transform.forward.x);
        float target = 0f;
        if (FreeToMove && player.IsGrounded)
            target = Mathf.Clamp(smoothedAcceleration * facing * leanPerAcceleration + Mathf.Abs(speed) * leanPerSpeed, -maxLean, maxLean);
        lean = Mathf.Lerp(lean, target, 1f - Mathf.Exp(-leanResponse * Time.deltaTime));
        if (Mathf.Abs(lean) < 0.05f)
            return;

        // Pitch around the model's side axis: positive leans the chest forward along the facing.
        Vector3 axis = transform.right;
        float spineShare = chest != null ? 0.55f : 1f;
        spine.rotation = Quaternion.AngleAxis(lean * spineShare, axis) * spine.rotation;
        if (chest != null)
            chest.rotation = Quaternion.AngleAxis(lean * (1f - spineShare), axis) * chest.rotation;
    }
}
