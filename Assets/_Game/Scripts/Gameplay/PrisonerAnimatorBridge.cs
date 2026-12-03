using System.Collections.Generic;
using UnityEngine;

// Drives the skinned Prisoner model from the existing CellMotion / SideViewPlayer state.
// Lives on the model root (next to its Animator) so OnAnimatorIK is called here.
// Runs after every other LateUpdate so it sees the final CellMotion pose of the frame.
[DefaultExecutionOrder(1000)]
[RequireComponent(typeof(Animator))]
public sealed class PrisonerAnimatorBridge : MonoBehaviour
{
    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int WalkMulId = Animator.StringToHash("WalkMul");
    static readonly int SneakMulId = Animator.StringToHash("SneakMul");
    static readonly int CrouchId = Animator.StringToHash("Crouch");
    static readonly int ActionMulId = Animator.StringToHash("ActionMul");
    static readonly int RunId = Animator.StringToHash("Run");
    static readonly int RunMulId = Animator.StringToHash("RunMul");
    static readonly int GroundedId = Animator.StringToHash("Grounded");
    static readonly int LongFallId = Animator.StringToHash("LongFall");
    // Height fallen (from the top of the flight) that makes the landing the deep mocap squat.
    private const float LongFallHeight = 2.4f;
    static readonly int ClimbUpId = Animator.StringToHash("ClimbUp");
    static readonly int ClimbOntoId = Animator.StringToHash("ClimbOnto");
    static readonly int JumpLandId = Animator.StringToHash("Jump_Land");
    static readonly int WalkId = Animator.StringToHash("Walk");
    static readonly int IdleId = Animator.StringToHash("Idle");
    static readonly int RunJumpLandId = Animator.StringToHash("Run_Jump_Land");
    static readonly int RunLoopId = Animator.StringToHash("Run_Loop");
    static readonly int HardLandId = Animator.StringToHash("Hard_Land");

    // Longer steps (PhoneView.Stride): the legs swing wider from the standing pose and the gait clips play
    // slower by the same factor, so each step covers more ground and the feet still do not slide.
    private float stride = 1f;
    private float strideWeight;
    private bool strideRestReady;
    private Transform[] strideBones = new Transform[0];
    private Quaternion[] strideRest = new Quaternion[0];
    private float[] strideGain = new float[0];
    // A frame or two without support (a seam in the floor, a small step) is not a fall: the animator only
    // hears "airborne" after this long, or at once when he really takes off.
    const float AirborneDelay = 0.15f;
    private float airTime;

    const float Fps = 30f;
    // WakeUp clip (model space, metres at scale 1): lying hips sit this far behind the root,
    // the lowest point of the lying body is this high, and the hero is standing at frame 112.
    const float WakeLyingDepth = 0.455f;
    const float WakeLyingBottom = 0.49f;
    const float WakeStandFrame = 112f;
    const float WakeFrames = 120f;

    [Tooltip("Uniform size of the Blender model. 1 = 1.77 m tall.")]
    [SerializeField, Range(0.8f, 1.6f)] private float modelScale = 1.15f;
    [Tooltip("Ground speed of the Walk clip in m/s at scale 1. Playback rate = velocity / this, so the feet do not slide.")]
    [SerializeField, Min(0.1f)] private float walkClipSpeed = 1.0f;
    [Tooltip("Ground speed of the SneakWalk clip in m/s at scale 1.")]
    [SerializeField, Min(0.1f)] private float sneakClipSpeed = 0.6f;
    [Tooltip("Ground speed of the Run_Loop clip in m/s at scale 1.")]
    [SerializeField, Min(0.1f)] private float runClipSpeed = 2.6f;
    private const float MocapRunClipSpeed = 3.6f;
    private bool mocapRun;
    private float flightTop, landedFor;
    private bool longFall;
    private bool runningNow;
    [SerializeField, Range(0.05f, 1f)] private float minimumPlaybackRate = 0.25f;
    [SerializeField, Min(90f)] private float turnDegreesPerSecond = 900f;
    [SerializeField, Range(0.02f, 0.4f)] private float actionBlend = 0.12f;
    [Tooltip("Old procedural visuals that are hidden while the Blender model is shown.")]
    [SerializeField] private Transform[] legacyVisuals;
    [Tooltip("Show the old procedural figure for the bunk wake-up instead of the WakeUp clip.")]
    [SerializeField] private bool useLegacyWakeUp;

    private Animator animator;
    private CellMotion motion;
    private SideViewPlayer player;
    private Rigidbody body;
    private Renderer[] legacyRenderers = new Renderer[0];
    private Renderer[] modelRenderers = new Renderer[0];
    private Transform breadSocket;
    private Transform keySocket;
    private Transform rodSocketRight;
    private Transform rodSocketLeft;
    private Vector3 baseLocalPosition;
    private float yaw = 90f;
    private float turnFrom;
    private float turnTo = float.NaN;
    private float turnStarted;
    private bool cameraTurn;

    private bool inAction;
    private float actionEnds;
    private float handledGestureStart = -1f;
    private bool handledEating;
    private bool wakePlaying;
    private float wakeStart;
    private float wakeRate = 1f;
    private Mesh wakeContactMesh;
    private SkinnedMeshRenderer wakeBody;
    private readonly List<Vector3> wakeVertices = new();
    private float wakeClearance;
    private Transform aimShoulder;
    private Transform rightWrist;
    private string heldState;

    // Blender-staged action (LiftGate, JumpIntoBasket): the model stands where the Blender rig stood.
    private bool staged;
    private Vector3 stagedAnchor;
    private float stagedYaw;
    private float stagedEnds;
    private bool stagedCarry;
    private float stagedCarryOffset;
    private System.Action stagedDone;

    // Scripted override (sewer: swimming, valve, ladder). The caller owns the state, its playback and the
    // model's local pose until EndOverride; the bridge only keeps the legacy figure hidden.
    private bool overridden;
    private string overrideState;
    private bool overrideLoop;
    private Quaternion overrideRotation = Quaternion.identity;
    private Vector3 overrideOffset;
    private bool anchorHips;
    private Vector3 hipsAnchor;
    private Transform hipsBone;
    private Vector3 leftGrip, rightGrip;
    private float leftGripWeight, rightGripWeight;
    private bool ledgeGrips;
    private Transform leftUpperArm, leftForearm, rightForearm;
    private Vector3 propLeftGrip, propRightGrip;
    private bool grippingProp;
    private float propLeftWeight, propRightWeight;
    private Quaternion? propRightRotation;
    private Transform leftWrist;
    private bool clampFeet;
    private bool pinFeet;
    public bool Overridden => overridden;

    // Override states whose clip lifts the body (Jump_Start / Jump_Air / ClimbUp): keep the lowest foot on
    // the player's feet so the scripted path decides the height, not the clip.
    // pin: also lift a dangling lowest foot up to the player's feet (when he is over a crate top).
    public void ClampFeet(bool on, bool pin = false)
    {
        clampFeet = on;
        pinFeet = on && pin;
    }

    // World offset of the model while a held action plays (leaning into a low crate from the capsule's edge).
    private Vector3 heldOffset;
    public void SetHeldOffset(Vector3 offset) => heldOffset = offset;

    // Playback rate of a held looping action (PushCart while moving a crate; negative plays it backwards).
    public void SetHeldRate(float rate)
    {
        if (heldState != null)
            animator.SetFloat(ActionMulId, rate);
    }

    // Clips with baked height (Jump_Air, ClimbUp) float or sink in the water: pin the hips to a point
    // relative to the player (local, default = the player's centre) instead of the feet.
    public void AnchorHips(bool on, Vector3 localPoint = default)
    {
        anchorHips = on;
        hipsAnchor = localPoint;
    }

    // Puts the model's origin at a world point (facing +1 = +X) while an override plays: for clips whose
    // whole travel is baked into the pose (the mocap ledge climb), so the body moves where the clip moves it.
    public void SetOverrideWorld(Vector3 point, int facing)
    {
        overrideWorld = point;
        overrideWorldYaw = facing >= 0 ? 90f : 270f;
        overrideWorldOn = true;
    }

    // Back to the normal placement (under the player, or the override's own offset).
    public void ClearOverrideWorld() => overrideWorldOn = false;

    public Vector3 HipsPosition
    {
        get
        {
            if (hipsBone == null) hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
            return hipsBone != null ? hipsBone.position : transform.position;
        }
    }

    private bool overrideWorldOn;
    private Vector3 overrideWorld;
    private float overrideWorldYaw;

    // Cross-fades into a state and holds it. loop: restart the clip when it ends (for one-shot clips).
    // startAt: normalized time the target state starts from (scrubbed states keep their blend this way).
    public void BeginOverride(string state, float rate = 1f, bool loop = false, float blend = 0.2f, float startAt = 0f)
    {
        if (!Has(state))
            return;
        if (staged)
            return;
        wakePlaying = false;
        heldState = null;
        overridden = true;
        inAction = true;
        overrideLoop = loop;
        animator.SetFloat(ActionMulId, rate);
        if (overrideState != state)
        {
            // A new state starts clean: callers set hips / feet handling again after BeginOverride.
            anchorHips = false;
            clampFeet = pinFeet = false;
            leftGripWeight = rightGripWeight = 0f;
            ledgeGrips = false;
            if (startAt > 0f)
            {
                float from = Mathf.Max(0.05f, animator.GetCurrentAnimatorStateInfo(0).length);
                animator.CrossFade(Animator.StringToHash(state), blend / from, 0, startAt);
            }
            else
                animator.CrossFadeInFixedTime(state, blend);
        }
        overrideState = state;
    }

    public void SetOverrideGrips(Vector3 left, float leftWeight, Vector3 right, float rightWeight)
    {
        leftGrip = left;
        rightGrip = right;
        leftGripWeight = leftWeight;
        rightGripWeight = rightWeight;
    }

    internal void SetLedgeGrips(Vector3 left, Vector3 right, float weight)
    {
        ledgeGrips = true;
        SetOverrideGrips(left, weight, right, weight);
    }

    public void SetPropGrips(Vector3 left, Vector3 right, float leftWeight = 1f, float rightWeight = 1f,
        Quaternion? rightRotation = null)
    {
        propLeftGrip = left;
        propRightGrip = right;
        propLeftWeight = leftWeight;
        propRightWeight = rightWeight;
        propRightRotation = rightRotation;
        grippingProp = true;
    }

    public void ClearPropGrips() => grippingProp = false;

    public void SetOverrideRate(float rate)
    {
        animator.SetFloat(ActionMulId, rate);
        animator.SetFloat(RunMulId, rate);
        animator.SetFloat(WalkMulId, rate);
    }

    // Scrub the held state by hand (rate 0): normalized time 0..1.
    public void ScrubOverride(float normalizedTime, bool finishBlend = false)
    {
        if (!overridden || overrideState == null)
            return;
        animator.SetFloat(ActionMulId, 0f);
        // Still blending in: hold the target where the cross-fade started it instead of cutting the blend.
        // A second climb can interrupt the return to idle while this same clip is
        // still active. Once the reach blend ends, start sampling the new climb.
        if (animator.IsInTransition(0) && !finishBlend)
            return;
        animator.Play(overrideState, 0, Mathf.Clamp01(normalizedTime));
    }

    // Model pose relative to the player: yaw +1 faces +X; pitch tilts the body in the side-view plane
    // around the player's centre (degrees, positive leans the head forward).
    public void SetOverridePose(int facing, float pitch, Vector3 offset = default)
    {
        yaw = facing >= 0 ? 90f : 270f;
        Quaternion lean = Quaternion.Euler(0f, 0f, facing >= 0 ? -pitch : pitch);
        overrideRotation = lean * Quaternion.Euler(0f, yaw, 0f);
        overrideOffset = lean * baseLocalPosition + offset;
    }

    // Any local rotation (e.g. yaw 0 = back to the camera on a ladder), feet offset applied through it.
    public void SetOverrideRotation(Quaternion localRotation, Vector3 offset = default)
    {
        overrideRotation = localRotation;
        overrideOffset = baseLocalPosition + offset;
    }

    public void EndOverride(string next = "Idle")
    {
        if (!overridden)
            return;
        overridden = false;
        overrideWorldOn = false;
        anchorHips = false;
        clampFeet = false;
        pinFeet = false;
        leftGripWeight = rightGripWeight = 0f;
        ledgeGrips = false;
        overrideState = null;
        inAction = false;
        transform.localPosition = baseLocalPosition;
        transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        animator.SetFloat(ActionMulId, 1f);
        if (Has(next))
            animator.CrossFadeInFixedTime(next, 0.2f);
    }

    public Transform BreadSocket => breadSocket;
    public Transform KeySocket => keySocket;
    internal Quaternion RightWristRotation => rightWrist.rotation;
    internal Vector3 GripPoint(bool left) => (left ? rodSocketLeft : rodSocketRight).position;
    internal Vector3 LeftWristForGrip(Vector3 grip) => grip - (rodSocketLeft.position - leftWrist.position);
    internal Vector3 KeyWristForGrip(Vector3 grip) => keySocket != null
        ? grip - (keySocket.position - rightWrist.position)
        : WristForGrip(grip);
    internal Vector3 WristForGrip(Vector3 grip) => rightWrist != null && rodSocketRight != null
        ? grip - (rodSocketRight.position - rightWrist.position)
        : grip;
    public bool InAction => inAction;
    public bool Staged => staged;
    // World point under the model's feet in its normal place.
    public Vector3 FootPoint => transform.parent != null ? transform.parent.TransformPoint(baseLocalPosition) : transform.position;
    public float ModelScale => transform.lossyScale.y;

    // Replays a Blender-staged clip (import basis: Original), so its travel matches the staged prop.
    // anchor: world point of the Blender rig origin (on the floor); direction: +1 / -1 along X.
    // carryPlayer: the player root follows the hips, so he really ends where the clip ends.
    public void PlayStaged(string state, Vector3 anchor, int direction, bool carryPlayer, System.Action done = null)
    {
        if (wakePlaying || staged || !Has(state))
            return;
        heldState = null;
        staged = true;
        stagedAnchor = anchor;
        stagedYaw = direction >= 0 ? 90f : 270f;
        yaw = stagedYaw;
        stagedCarry = carryPlayer;
        stagedCarryOffset = float.NaN;
        stagedDone = done;
        stagedEnds = Time.time + Frames(state) / Fps;
        inAction = true;
        animator.SetFloat(ActionMulId, 1f);
        animator.Play(state, 0, 0f);
        if (carryPlayer && player != null)
            player.SetDoorwayWalk(true);
    }

    // Plays a whole action clip once at its natural rate (or squeezed into seconds), then returns to locomotion.
    public void PlayAction(string state, float seconds = -1f)
    {
        if (wakePlaying || staged || heldState != null)
            return;
        float frames = Frames(state);
        StartAction(state, 0f, frames, seconds > 0f ? seconds : frames / Fps);
    }

    // Play the part of a prop interaction that fits the live scene. The interaction owns its end.
    public void PlayActionSegment(string state, float endFrame, float seconds)
    {
        if (wakePlaying || staged || overridden || heldState != null || !Has(state))
            return;
        StartAction(state, 0f, endFrame, seconds);
        actionEnds = float.PositiveInfinity;
    }

    public void FinishActionSegment()
    {
        if (!float.IsPositiveInfinity(actionEnds))
            return;
        actionEnds = 0f;
        inAction = false;
        // Hold the last pose during the blend so the following frames of the source clip cannot play.
        animator.SetFloat(ActionMulId, 0f);
        animator.CrossFadeInFixedTime("Idle", actionBlend);
    }

    // Keeps a looping action (pushing a crate, hiding in the cart) until ReleaseAction.
    public void HoldAction(string state)
    {
        if (wakePlaying || staged || heldState == state || !Has(state))
            return;
        heldState = state;
        inAction = true;
        animator.SetFloat(ActionMulId, 1f);
        animator.CrossFadeInFixedTime(state, actionBlend);
    }

    public void ReleaseAction(string state)
    {
        if (heldState != state)
            return;
        heldState = null;
        actionEnds = 0f;
    }

    private void Awake()
    {
        animator = GetComponent<Animator>();
        motion = GetComponentInParent<CellMotion>();
        player = GetComponentInParent<SideViewPlayer>();
        body = GetComponentInParent<Rigidbody>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        modelScale *= PhoneView.HeroScaleNow;
        transform.localScale = Vector3.one * modelScale;
        baseLocalPosition = transform.localPosition;
        // Motion-capture run (Mixamo, set up by PrisonerMocapSetup): its own stride, paced a little brisker than
        // its foot speed so the legs keep a lively cadence at the hero's run speed.
        if (animator.runtimeAnimatorController != null)
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                if (clip != null && clip.name == "Mx_Running")
                {
                    mocapRun = true;
                    runClipSpeed = MocapRunClipSpeed;
                    break;
                }

        Transform rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        rightWrist = rightHand;
        leftWrist = leftHand;
        aimShoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        if (rightHand != null)
        {
            breadSocket = rightHand.Find("Socket_Bread_R");
            keySocket = rightHand.Find("Socket_Key_R");
            rodSocketRight = rightHand.Find("Socket_Rod_R");
        }
        if (leftHand != null)
            rodSocketLeft = leftHand.Find("Socket_Rod_L");
        modelRenderers = GetComponentsInChildren<Renderer>(true);

        stride = PhoneView.StrideNow;
        if (stride > 1.001f)
        {
            // Thighs carry the step length; knees and arms follow partly so the swing stays in proportion.
            var bones = new List<Transform>();
            var rest = new List<Quaternion>();
            var gain = new List<float>();
            void Add(HumanBodyBones id, float share)
            {
                Transform bone = animator.GetBoneTransform(id);
                if (bone == null) return;
                bones.Add(bone);
                rest.Add(bone.localRotation);   // replaced by the Idle pose once he stands still (WidenStride)
                gain.Add(share);
            }
            Add(HumanBodyBones.LeftUpperLeg, 1f);
            Add(HumanBodyBones.RightUpperLeg, 1f);
            Add(HumanBodyBones.LeftLowerLeg, 0.5f);
            Add(HumanBodyBones.RightLowerLeg, 0.5f);
            Add(HumanBodyBones.LeftUpperArm, 0.6f);
            Add(HumanBodyBones.RightUpperArm, 0.6f);
            strideBones = bones.ToArray();
            strideRest = rest.ToArray();
            strideGain = gain.ToArray();
        }
    }

    // Widens the Walk / Run_Loop leg swing after the animator posed the body (before the feet are grounded).
    private void WidenStride()
    {
        if (strideBones.Length == 0)
            return;
        bool gait = false;
        if (!inAction && heldState == null && !animator.IsInTransition(0))
        {
            int state = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
            gait = strideRestReady && (state == WalkId || (state == RunLoopId && !mocapRun)) && player != null && !player.Crouching;
            // The swing is widened around the plain standing pose (the bind pose has the arms out in a T).
            if (!strideRestReady && state == IdleId && groundSpeed < 0.05f)
            {
                for (int i = 0; i < strideBones.Length; i++)
                    if (strideBones[i] != null)
                        strideRest[i] = strideBones[i].localRotation;
                strideRestReady = true;
            }
        }
        // Fades in with speed and out at once on anything else (stops, jumps, actions).
        float wanted = gait ? Mathf.Clamp01((groundSpeed - 0.2f) / 0.8f) : 0f;
        strideWeight = wanted < strideWeight ? wanted : Mathf.MoveTowards(strideWeight, wanted, Time.deltaTime * 4f);
        if (strideWeight <= 0.001f)
            return;
        for (int i = 0; i < strideBones.Length; i++)
        {
            if (strideBones[i] == null)
                continue;
            float t = 1f + (stride - 1f) * strideGain[i] * strideWeight;
            strideBones[i].localRotation = Quaternion.SlerpUnclamped(strideRest[i], strideBones[i].localRotation, t);
        }
    }

    private void Start()
    {
        // CellMotion builds its runtime sleeve in Awake, so collect the legacy renderers afterwards.
        var found = new System.Collections.Generic.List<Renderer>();
        if (legacyVisuals != null)
            foreach (Transform root in legacyVisuals)
                if (root != null)
                    foreach (Renderer part in root.GetComponentsInChildren<Renderer>(true))
                        if (!part.transform.IsChildOf(transform))
                            found.Add(part);
        legacyRenderers = found.ToArray();
        if (motion != null)
            yaw = motion.Facing > 0 ? 90f : 270f;
        transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    private void Update()
    {
        if (motion == null)
            return;

        float doorwaySpeed = player != null ? player.DoorwayWalkSpeed : 0f;
        bool doorwayWalking = doorwaySpeed > 0f;
        float vx = doorwayWalking ? doorwaySpeed : body != null ? Mathf.Abs(body.linearVelocity.x) : 0f;
        groundSpeed = vx;
        bool busy = motion.Busy && !doorwayWalking;
        animator.SetFloat(SpeedId, busy ? 0f : vx);
        float walkRate = vx / (walkClipSpeed * modelScale * stride);
        animator.SetFloat(WalkMulId, doorwayWalking ? walkRate : Mathf.Max(minimumPlaybackRate, walkRate));
        // Sliding under something at a run: hold the crouch low and nearly still instead of scurrying.
        bool sliding = player != null && player.Sliding;
        animator.SetFloat(SneakMulId, sliding ? 0.25f : Mathf.Max(minimumPlaybackRate, vx / (sneakClipSpeed * modelScale)));
        animator.SetBool(CrouchId, !busy && player != null && player.Crouching);
        // Hysteresis: a landing out of a run brakes him for a moment; that dip must not drop the run to a walk.
        bool running = !busy && player != null && player.Running && vx > player.WalkSpeed * (runningNow ? 0.6f : 1.1f);
        runningNow = running;
        animator.SetBool(RunId, running);
        animator.SetFloat(RunMulId, Mathf.Max(minimumPlaybackRate, vx / (runClipSpeed * modelScale * (mocapRun ? 1f : stride))));
        // While a script owns the pose, keep Grounded false so Jump_Air (it has a Grounded exit) is not left early.
        bool supported = player == null || player.IsGrounded;
        airTime = supported ? 0f : airTime + Time.deltaTime;
        bool takingOff = body != null && body.linearVelocity.y > 1f;
        bool groundedForAnimator = supported || (airTime < AirborneDelay && !takingOff);
        // A script holding him in plain Idle or Walk (watching the TV, a held stance) is standing: Grounded
        // false there would send the controller's own Idle/Walk -> Jump_Air transition off mid-scene.
        bool heldStanding = overridden && (overrideState == "Idle" || overrideState == "Walk");
        animator.SetBool(GroundedId, heldStanding || (!overridden && (busy || player == null || groundedForAnimator)));
        if (mocapRun)
        {
            float y = transform.position.y;
            if (supported)
            {
                landedFor += Time.deltaTime;
                if (landedFor > 0.3f) longFall = false;   // held briefly so the landing transition still sees it
                flightTop = y;
            }
            else
            {
                landedFor = 0f;
                flightTop = Mathf.Max(flightTop, y);
                longFall = flightTop - y > LongFallHeight;
            }
            animator.SetBool(LongFallId, longFall && !overridden && !busy);
        }

        if (staged)
            return;
        if (overridden)
        {
            if (overrideLoop && overrideState != null)
            {
                AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                if (info.shortNameHash == Animator.StringToHash(overrideState) && info.normalizedTime >= 0.97f)
                    animator.Play(overrideState, 0, 0f);
            }
            return;
        }
        if (UpdateWakeUp())
            return;
        if (doorwayWalking)
        {
            // A previous transition can also delay Walk, even though the path has already started.
            if (inAction || (animator.GetCurrentAnimatorStateInfo(0).shortNameHash != WalkId &&
                animator.GetNextAnimatorStateInfo(0).shortNameHash != WalkId))
            {
                inAction = false;
                heldState = null;
                animator.SetFloat(ActionMulId, 1f);
                animator.CrossFadeInFixedTime(WalkId, 0.10f);
            }
            return;
        }
        UpdateActions(busy);
        KeepGait();
    }

    // Plays the WakeUp clip in step with CellMotion's own wake-up timeline.
    private bool UpdateWakeUp()
    {
        if (useLegacyWakeUp)
            return false;

        if (motion.WakingUp)
        {
            if (!wakePlaying && Has("WakeUp"))
            {
                wakePlaying = true;
                wakeClearance = 0f;
                wakeStart = Time.time;
                wakeRate = WakeStandFrame / Fps / Mathf.Max(0.1f, motion.WakeSeconds);
                animator.SetFloat(ActionMulId, wakeRate);
                animator.Play("WakeUp", 0, 0f);
                yaw = 180f;
            }
            return wakePlaying;
        }

        if (wakePlaying)
        {
            wakePlaying = false;
            transform.localPosition = baseLocalPosition;
            animator.SetFloat(ActionMulId, 1f);
            animator.CrossFadeInFixedTime("Idle", 0.25f);
        }
        return false;
    }

    private void UpdateActions(bool busy)
    {
        bool eatingStarted = motion.Eating && !handledEating;
        handledEating = motion.Eating;
        bool gestureStarted = motion.GestureDuration > 0f && !Mathf.Approximately(motion.GestureStart, handledGestureStart);
        if (gestureStarted)
            handledGestureStart = motion.GestureStart;

        if (eatingStarted)
            // EatBread: bite at frame 25, chewing until 33; squeeze 0-33 into the code's bite.
            StartAction("EatBread", 0f, 33f, motion.GestureDuration);
        else if (gestureStarted)
            StartGesture(motion.Gesture, motion.GestureDuration);

        // A one-shot clip (a turn, a cold reaction...) must not slide along the floor: as soon as the player
        // walks or runs off, hand straight over to the gait. Scripted segments (infinite end) own their exit.
        bool walkingOff = player != null && !player.DirectionTurnActive && player.IsGrounded
            && Mathf.Abs(player.MoveInput) > 0.1f && groundSpeed > 0.35f && !float.IsPositiveInfinity(actionEnds);
        if (inAction && heldState == null && !busy && (player == null || !player.FacingCamera) && (Time.time >= actionEnds || walkingOff))
        {
            inAction = false;
            animator.SetFloat(ActionMulId, 1f);
            animator.CrossFadeInFixedTime(LocomotionState(), walkingOff ? 0.12f : 0.22f);
        }
    }

    private float groundSpeed;

    // Landing or standing in Idle while he is already walking or running would make him glide with still
    // legs until the controller's own transitions catch up: go straight to the gait instead.
    private void KeepGait()
    {
        if (inAction || player == null || !player.IsGrounded || animator.IsInTransition(0))
            return;
        if (groundSpeed < 0.6f || Mathf.Abs(player.MoveInput) < 0.1f)
            return;
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        int state = info.shortNameHash;
        // The mocap landings absorb the impact in their first third (knees give, body drops): let that play.
        float absorbed = mocapRun ? 0.28f : 0.12f;
        bool landing = ((state == JumpLandId || state == RunJumpLandId) && info.normalizedTime > absorbed)
            || (state == HardLandId && info.normalizedTime > 0.35f);
        if (landing || state == IdleId)
            animator.CrossFadeInFixedTime(LocomotionState(), 0.12f);
    }

    // The locomotion state that matches what the player is doing now, so leaving an action never passes
    // through Idle (its transition to Walk is what made him glide for a few frames).
    private string LocomotionState()
    {
        bool moving = groundSpeed > 0.35f
            || (player != null && player.enabled && player.IsGrounded && Mathf.Abs(player.HeldInput) > 0.1f && !player.FacingCamera);
        if (player != null && player.Crouching)
            return moving && Has("SneakWalk") ? "SneakWalk" : "CrouchIdle";
        if (!moving)
            return "Idle";
        return runningNow && Has("Run_Loop") ? "Run_Loop" : "Walk";
    }

    private void StartGesture(CellAnimationLibrary.Motion gesture, float seconds)
    {
        switch (gesture)
        {
            case CellAnimationLibrary.Motion.TablePickup:
                StartAction("Reach", 14f, 34f, seconds);            // grab at frame 30
                break;
            case CellAnimationLibrary.Motion.FloorPickup:
                StartAction("PickUp", 0f, 46f, seconds);            // floor contact 28, item at the waist by 46
                break;
            case CellAnimationLibrary.Motion.Interact:
                StartAction("OpenDoor", 8f, 30f, seconds);          // grabs the handle at frame 23
                break;
            case CellAnimationLibrary.Motion.Push:
                StartAction("PushCart", 0f, 32f, 32f / Fps);        // looping push, natural rate
                break;
            case CellAnimationLibrary.Motion.Throw:
                StartAction("Throw", 14f, 40f, seconds);            // release at frame 20
                break;
        }
    }

    private void StartAction(string state, float fromFrame, float toFrame, float seconds)
    {
        if (!Has(state))
            return;

        float clipFrames = Frames(state);
        float rate = (toFrame - fromFrame) / Fps / Mathf.Max(0.05f, seconds);
        animator.SetFloat(ActionMulId, rate);
        animator.CrossFadeInFixedTime(state, actionBlend, 0, fromFrame / Fps);
        inAction = true;
        // Let the clip run to its own end before handing back to locomotion.
        actionEnds = Time.time + (clipFrames - fromFrame) / Fps / rate * 0.85f;
    }

    private static float ClipFrames(string state)
    {
        switch (state)
        {
            case "Reach": return 48f;
            case "PickUp": return 62f;
            case "OpenDoor": return 70f;
            case "PushCart": return 32f;
            case "Throw": return 54f;
            case "EatBread": return 72f;
            case "LiftGate": return 158f;
            case "PullFloorLever": return 120f;
            case "PullLeverOverhead": return 120f;
            case "ClimbUp": return 100f;
            case "JumpIntoBasket": return 155f;
            case "HideInBasket_Idle": return 60f;
            case "PushCrate": return 32f;
            case "ColdReaction": return 48f;
            case "PickUpKey": return 48f;
            case "PickUpRod": return 61f;
            case "ThrowBread": return 48f;
            case "Fall_Start": return 18f;
            case "Fall_Flail_Loop": return 28f;
            case "Water_Tread_Loop": return 48f;
            case "TurnValve_Water": return 178f;
            case "ClimbLadder_Loop": return 40f;
            case "Water_Plunge": return 60f;
            case "Swim_Up_Loop": return 36f;
            case "Surface_Gasp": return 45f;
            case "Turn_ToCamera":
            case "Turn_ToCamera_M":
            case "Turn_FromCamera":
            case "Turn_FromCamera_M": return 20f;
            default: return 30f;
        }
    }

    private bool Has(string state) => animator.HasState(0, Animator.StringToHash(state));
    public bool HasState(string state) => animator != null && Has(state);

    // Known clip lengths first; newer clips (Water_ClimbOut, JumpOutOfBasket, ColdShiver_Loop...) are measured.
    private float Frames(string state)
    {
        float frames = ClipFrames(state);
        if (frames != 30f || animator.runtimeAnimatorController == null)
            return frames;
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            if (clip != null && clip.name == state)
                return clip.length * Fps;
        return frames;
    }

    private void LateUpdate()
    {
        if (motion == null)
            return;

        if (staged)
        {
            UpdateStaged();
            return;
        }

        bool showLegacy = useLegacyWakeUp && motion.WakingUp;
        foreach (Renderer part in legacyRenderers)
            if (part != null)
                part.forceRenderingOff = !showLegacy;
        foreach (Renderer part in modelRenderers)
            if (part != null)
                part.forceRenderingOff = showLegacy;
        if (showLegacy)
            return;

        if (overridden)
        {
            ApplyOverridePose();
            if (ledgeGrips && leftGripWeight > 0f)
                PlantLedgeHands();
            return;
        }

        if (wakePlaying)
        {
            transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            PlaceOnBunk();
            return;
        }

        UpdateFacing();
        transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        WidenStride();
        KeepFeetOnPlayer();
        if (heldState != null && heldOffset != Vector3.zero)
            transform.position += heldOffset;

        if (rodSocketRight == null)
            return;

        // Gameplay reads motion.HandPosition (key pick-up, rod lift, hook, throw origin):
        // keep the hidden legacy hand on the visible fist.
        Vector3 grip = rodSocketRight.position;
        Transform legacyHand = motion.LegacyHand;
        if (legacyHand != null)
            legacyHand.position = grip;

        GameObject bread = motion.HeldBread;
        if (bread != null && breadSocket != null)
            bread.transform.position = breadSocket.position;

        // Plain carrying is purely visual in CellEscape; hook and lift moves stay untouched while Busy.
        Transform rod = motion.CarriedRod;
        if (rod != null && motion.CarryingRod && !motion.Busy && !motion.OccupiesHand)
        {
            rod.rotation = Quaternion.Euler(0f, 0f, motion.Facing > 0 ? 28f : 152f);
            rod.position = grip - rod.TransformVector(new Vector3(-0.27f, 0f, 0f));
        }
    }

    private float turnSeconds = SideViewPlayer.CameraTurnSeconds;
    private float turnLead = 0.08f;

    private void UpdateFacing()
    {
        bool viaCamera = player != null && !motion.Busy && player.DirectionTurnActive;
        bool facingCamera = viaCamera && player.FacingCamera;
        float target = facingCamera ? 180f : motion.Facing > 0 ? 90f : 270f;
        if (!Mathf.Approximately(target, turnTo) || (cameraTurn && !viaCamera))
        {
            ReleaseAction("FaceCamera_Idle");
            cameraTurn = viaCamera;
            turnFrom = yaw;
            turnTo = target;
            turnStarted = Time.time;
            // A held key turns him straight round (faster, no stop at the camera); a tap stops facing us.
            turnSeconds = player != null ? player.TurnSeconds : SideViewPlayer.CameraTurnSeconds;
            turnLead = player != null && player.DirectTurn ? 0.03f : 0.08f;
            if (cameraTurn)
            {
                string clip = facingCamera ? "Turn_ToCamera" : "Turn_FromCamera";
                if (Mathf.DeltaAngle(turnFrom, target) < 0f)
                    clip += "_M";
                StartAction(clip, 0f, 15f, turnSeconds);
                actionEnds = turnStarted + turnSeconds;
            }
        }

        if (cameraTurn)
        {
            float t = Mathf.InverseLerp(turnLead, turnSeconds - 0.025f, Time.time - turnStarted);
            yaw = Mathf.LerpAngle(turnFrom, turnTo, Mathf.SmoothStep(0f, 1f, t));
            if (facingCamera && t >= 1f && Time.time >= actionEnds && heldState == null)
                HoldAction("FaceCamera_Idle");
        }
        else
        {
            yaw = Mathf.MoveTowards(yaw, target, turnDegreesPerSecond * Time.deltaTime);
        }
    }

    private void ApplyOverridePose()
    {
        if (overrideWorldOn)
        {
            transform.SetPositionAndRotation(overrideWorld, Quaternion.Euler(0f, overrideWorldYaw, 0f));
            return;
        }
        transform.SetLocalPositionAndRotation(overrideOffset, overrideRotation);
        if (clampFeet)
        {
            // These clips also travel forward in Blender (ClimbUp walks ~1 m onto the ledge). The script moves
            // the player, so keep the hips over him along the facing direction, then put the feet down.
            if (hipsBone == null)
                hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hipsBone != null && transform.parent != null)
            {
                Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                float along = Vector3.Dot(hipsBone.position - transform.position, forward);
                transform.position -= forward * (along - Mathf.Clamp(along, -0.1f, 0.1f));
            }
            GroundLowestFoot();
        }
        if (!anchorHips || transform.parent == null)
            return;
        if (hipsBone == null)
            hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
        if (hipsBone != null)
            transform.position += transform.parent.TransformPoint(hipsAnchor) - hipsBone.position;
    }

    // The ledge pose strips out the clip's baked travel in LateUpdate. Solve the
    // hands after that correction so the wrists stay on the ledge in world space.
    private void PlantLedgeHands()
    {
        if (leftUpperArm == null)
        {
            leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            leftForearm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            rightForearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        }
        PlantHand(leftUpperArm, leftForearm, leftWrist, rodSocketLeft, leftGrip, leftGripWeight);
        PlantHand(aimShoulder, rightForearm, rightWrist, rodSocketRight, rightGrip, rightGripWeight);
    }

    private static void PlantHand(Transform upper, Transform elbow, Transform wrist, Transform palm, Vector3 contact, float weight)
    {
        if (upper == null || elbow == null || wrist == null)
            return;

        Vector3 shoulder = upper.position;
        Vector3 upperSegment = elbow.position - shoulder;
        Vector3 forearm = wrist.position - elbow.position;
        float upperLength = upperSegment.magnitude;
        float forearmLength = forearm.magnitude;
        Vector3 handOffset = palm != null ? palm.position - wrist.position : Vector3.zero;
        Vector3 reach = Vector3.Lerp(wrist.position, contact - handOffset, weight) - shoulder;
        if (reach.sqrMagnitude < 0.000001f || Mathf.Min(upperLength, forearmLength) < 0.01f)
            return;

        Vector3 axis = reach.normalized;
        float length = Mathf.Clamp(reach.magnitude, Mathf.Abs(upperLength - forearmLength) + 0.001f,
            upperLength + forearmLength - 0.004f);
        float along = (upperLength * upperLength + length * length - forearmLength * forearmLength) / (2f * length);
        Vector3 bend = Vector3.ProjectOnPlane(upperSegment, axis);
        if (bend.sqrMagnitude < 0.000001f)
            bend = Vector3.ProjectOnPlane(Vector3.down, axis);
        float elbowHeight = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
        Vector3 elbowTarget = axis * along + bend.normalized * elbowHeight;
        Quaternion wristRotation = wrist.rotation;
        upper.rotation = Quaternion.FromToRotation(upperSegment, elbowTarget) * upper.rotation;
        elbow.rotation = Quaternion.FromToRotation(wrist.position - elbow.position,
            shoulder + axis * length - elbow.position) * elbow.rotation;
        wrist.rotation = wristRotation;
    }

    // ClimbUp and the jump clips carry their own rise from Blender (ClimbUp lifts the body ~1.5 m onto a
    // ledge, Jump_Air ~0.7 m). Here the Rigidbody and the level scripts already lift the player, so that
    // rise came on top: the model flew above the crates and into the freezer ceiling. While one of these
    // states plays, the lowest foot is held where the player's feet are.
    static readonly int[] RisingStates =
    {
        ClimbUpId, ClimbOntoId, Animator.StringToHash("Jump_Air"), Animator.StringToHash("Run_Jump_Air"),
        Animator.StringToHash("Jump_Land"), Animator.StringToHash("Jump_Start"), Animator.StringToHash("Run_Jump_Start"),
        Animator.StringToHash("Run_Jump_Land"), Animator.StringToHash("Run_Jump_Fall"), Animator.StringToHash("Fall_Air"),
        Animator.StringToHash("Hard_Land"),
    };
    private Transform leftFoot, rightFoot;
    private float restAnkle = -1f;

    private void KeepFeetOnPlayer()
    {
        transform.localPosition = baseLocalPosition;
        if (leftFoot == null)
        {
            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (leftFoot == null || rightFoot == null)
                return;
        }
        float ankle = Mathf.Min(leftFoot.position.y, rightFoot.position.y) - transform.position.y;
        AnimatorStateInfo now = animator.GetCurrentAnimatorStateInfo(0);
        AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
        bool rising = System.Array.IndexOf(RisingStates, now.shortNameHash) >= 0 ||
                      (animator.IsInTransition(0) && System.Array.IndexOf(RisingStates, next.shortNameHash) >= 0);
        // Ankle height of the standing pose, learnt while idling.
        if (now.shortNameHash == Animator.StringToHash("Idle") && !animator.IsInTransition(0))
            restAnkle = restAnkle < 0f ? ankle : Mathf.Lerp(restAnkle, ankle, Time.deltaTime * 4f);
        float rest = restAnkle < 0f ? 0.11f * transform.lossyScale.y : restAnkle;
        // Use the blended pose's current rise. A lingering correction would sink the feet
        // through the floor as the animation hands control back to walking.
        // While airborne / landing the lowest foot sits exactly on the capsule's sole (no dip into a crate top).
        bool landing = now.shortNameHash == JumpLandId || (animator.IsInTransition(0) && next.shortNameHash == JumpLandId);
        if (rising && (ankle > rest || landing))
            transform.position -= Vector3.up * (ankle - rest);
    }

    private void GroundLowestFoot()
    {
        if (leftFoot == null)
        {
            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (leftFoot == null || rightFoot == null)
                return;
        }
        float ankle = Mathf.Min(leftFoot.position.y, rightFoot.position.y) - transform.position.y;
        float rest = restAnkle < 0f ? 0.11f * transform.lossyScale.y : restAnkle;
        if (ankle > rest || pinFeet)
            transform.position -= Vector3.up * (ankle - rest);
    }

    private void UpdateStaged()
    {
        Quaternion facing = Quaternion.Euler(0f, stagedYaw, 0f);
        transform.SetPositionAndRotation(stagedAnchor, facing);
        // Level scripts may hide the player (the cart hide); the jump itself stays visible.
        foreach (Renderer part in modelRenderers)
            if (part != null)
            {
                part.enabled = true;
                part.forceRenderingOff = false;
            }
        foreach (Renderer part in legacyRenderers)
            if (part != null)
                part.forceRenderingOff = true;

        Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        if (stagedCarry && hips != null && body != null)
        {
            if (float.IsNaN(stagedCarryOffset))
                stagedCarryOffset = body.position.x - hips.position.x;
            var p = new Vector3(hips.position.x + stagedCarryOffset, body.position.y, body.position.z);
            body.position = p;
            if (!body.isKinematic)
                body.linearVelocity = Vector3.zero;
            body.transform.position = p;
            transform.SetPositionAndRotation(stagedAnchor, facing);
        }

        if (Time.time < stagedEnds)
            return;

        staged = false;
        inAction = false;
        transform.localPosition = baseLocalPosition;
        transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        if (stagedCarry && player != null)
            player.SetDoorwayWalk(false);
        animator.SetFloat(ActionMulId, 1f);
        animator.CrossFadeInFixedTime("Idle", 0.2f);
        System.Action done = stagedDone;
        stagedDone = null;
        done?.Invoke();
    }

    // The WakeUp clip assumes a 0.45 m bed right behind the standing point. Slide the lying part of
    // the clip onto the real mattress, then hand back to the standing point while the hero sits up.
    private void PlaceOnBunk()
    {
        Renderer mattress = motion.BunkMattress;
        Transform parent = transform.parent;
        if (mattress == null || parent == null)
        {
            transform.localPosition = baseLocalPosition;
            return;
        }

        float frame = Mathf.Min(WakeFrames, (Time.time - wakeStart) * wakeRate * Fps);
        float lying = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 55f, frame));
        float bedDepth = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 48f, frame));
        Bounds bed = mattress.bounds;
        Vector3 root = parent.TransformPoint(baseLocalPosition);
        // Facing the camera, "behind the hero" is world +Z.
        var lyingHips = new Vector3(root.x, root.y + WakeLyingBottom * modelScale, root.z + WakeLyingDepth * modelScale);
        var onMattress = new Vector3(bed.center.x, bed.max.y + 0.01f, bed.center.z);
        Vector3 offset = (onMattress - lyingHips) * lying;
        offset.z = (onMattress.z - lyingHips.z) * bedDepth;
        transform.position = root + offset;
        float clearance = frame < 55f ? MattressClearance(bed) : 0f;
        wakeClearance = Mathf.Max(clearance, Mathf.MoveTowards(wakeClearance, 0f, Time.deltaTime * 1.4f));
        transform.position += Vector3.up * wakeClearance;
    }

    private float MattressClearance(Bounds bed)
    {
        if (wakeBody == null)
        {
            foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>())
                if (skin.sharedMesh != null && (wakeBody == null || skin.sharedMesh.vertexCount > wakeBody.sharedMesh.vertexCount))
                    wakeBody = skin;
            if (wakeBody == null)
                return 0f;
            wakeContactMesh = new Mesh { name = "Wake-up mattress contact" };
        }
        wakeBody.BakeMesh(wakeContactMesh);
        wakeContactMesh.GetVertices(wakeVertices);
        float up = 0f;
        Matrix4x4 toWorld = wakeBody.localToWorldMatrix;
        foreach (Vector3 vertex in wakeVertices)
        {
            Vector3 point = toWorld.MultiplyPoint3x4(vertex);
            if (point.x < bed.min.x || point.x > bed.max.x || point.z > bed.max.z)
                continue;
            float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(bed.min.z - 0.12f, bed.min.z, point.z));
            up = Mathf.Max(up, (bed.max.y + 0.008f - point.y) * edge);
        }
        return up;
    }

    private void OnDestroy()
    {
        if (wakeContactMesh != null)
            Destroy(wakeContactMesh);
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (motion == null)
            return;

        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
        if (!staged && !overridden && (IsClimbState(animator.GetCurrentAnimatorStateInfo(0)) ||
            IsClimbState(animator.GetNextAnimatorStateInfo(0))))
        {
            // ClimbUp has travel baked into the pose. The freezer moves the capsule along its
            // own path, so keep the pose over the capsule before solving the hands on the ledge.
            Vector3 pose = animator.bodyPosition;
            Vector3 forward = transform.forward;
            float along = Vector3.Dot(pose - transform.position, forward);
            animator.bodyPosition = pose - forward * (along - Mathf.Clamp(along, -0.08f, 0.08f));
        }

        if (overridden && !ledgeGrips && (leftGripWeight > 0f || rightGripWeight > 0f))
        {
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, leftGripWeight);
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, rightGripWeight);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, leftGrip);
            animator.SetIKPosition(AvatarIKGoal.RightHand, rightGrip);
            return;
        }

        bool usePropGrip = grippingProp && !motion.WakingUp && !staged && !overridden;
        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, usePropGrip ? propLeftWeight : 0f);
        if (usePropGrip)
        {
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, propRightWeight);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, propLeftGrip);
            animator.SetIKPosition(AvatarIKGoal.RightHand, propRightGrip);
            if (propRightRotation.HasValue)
            {
                animator.SetIKRotationWeight(AvatarIKGoal.RightHand, propRightWeight);
                animator.SetIKRotation(AvatarIKGoal.RightHand, propRightRotation.Value);
            }
            return;
        }

        float weight = motion.WakingUp || staged || overridden ? 0f : motion.HandTargetWeight;
        if (weight <= 0f && !staged && !overridden && !motion.WakingUp && motion.AimWeight > 0f && aimShoulder != null)
        {
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, motion.AimWeight);
            animator.SetIKPosition(AvatarIKGoal.RightHand, aimShoulder.position + motion.AimDirection * (0.59f * modelScale));
            return;
        }
        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, weight);
        if (weight > 0f)
            animator.SetIKPosition(AvatarIKGoal.RightHand, motion.HandTarget);
    }

    private static bool IsClimbState(AnimatorStateInfo state) =>
        state.shortNameHash == ClimbUpId || state.shortNameHash == ClimbOntoId;

    // Two-hand hold: the rod pivot sits in the right fist and its +Z axis points to the left fist.
    public void PlaceRod(Transform rod)
    {
        if (rod == null || rodSocketRight == null || rodSocketLeft == null)
            return;
        Vector3 along = rodSocketLeft.position - rodSocketRight.position;
        if (along.sqrMagnitude < 0.0001f)
            return;
        rod.SetPositionAndRotation(rodSocketRight.position, Quaternion.LookRotation(along, Vector3.up));
    }
}
