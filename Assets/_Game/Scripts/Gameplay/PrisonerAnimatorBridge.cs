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

    const float Fps = 30f;
    const float EatFrames = 66f;               // EatBread: bite at 16-18, tear at 21, chewing 30-52, swallow 54
    // WakeUp clip (model space, metres at scale 1): lying hips sit this far behind the root,
    // the lowest point of the lying body is this high, and the hero is standing at frame 112.
    const float WakeLyingDepth = 0.455f;
    const float WakeLyingBottom = 0.424f;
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

    private bool inAction;
    private float actionEnds;
    private float handledGestureStart = -1f;
    private bool handledEating;
    private bool wakePlaying;
    private float wakeStart;
    private float wakeRate = 1f;
    private string heldState;

    public Transform BreadSocket => breadSocket;
    public Transform KeySocket => keySocket;
    public bool InAction => inAction;

    // Plays a whole action clip once at its natural rate (or squeezed into seconds), then returns to locomotion.
    public void PlayAction(string state, float seconds = -1f)
    {
        if (wakePlaying || heldState != null)
            return;
        float frames = ClipFrames(state);
        StartAction(state, 0f, frames, seconds > 0f ? seconds : frames / Fps);
    }

    // Keeps a looping action (pushing a crate, hiding in the cart) until ReleaseAction.
    public void HoldAction(string state)
    {
        if (wakePlaying || heldState == state || !Has(state))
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
        if (motion != null)
            motion.BiteSeconds = EatFrames / Fps;
        player = GetComponentInParent<SideViewPlayer>();
        body = GetComponentInParent<Rigidbody>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        transform.localScale = Vector3.one * modelScale;
        baseLocalPosition = transform.localPosition;

        Transform rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        if (rightHand != null)
        {
            breadSocket = rightHand.Find("Socket_Bread_R");
            keySocket = rightHand.Find("Socket_Key_R");
            rodSocketRight = rightHand.Find("Socket_Rod_R");
        }
        if (leftHand != null)
            rodSocketLeft = leftHand.Find("Socket_Rod_L");
        modelRenderers = GetComponentsInChildren<Renderer>(true);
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

        float vx = body != null ? Mathf.Abs(body.linearVelocity.x) : 0f;
        bool busy = motion.Busy;
        animator.SetFloat(SpeedId, busy ? 0f : vx);
        animator.SetFloat(WalkMulId, Mathf.Max(minimumPlaybackRate, vx / (walkClipSpeed * modelScale)));
        animator.SetFloat(SneakMulId, Mathf.Max(minimumPlaybackRate, vx / (sneakClipSpeed * modelScale)));
        animator.SetBool(CrouchId, !busy && player != null && player.Crouching);
        bool running = !busy && player != null && player.Running && vx > player.WalkSpeed * 1.1f;
        animator.SetBool(RunId, running);
        animator.SetFloat(RunMulId, Mathf.Max(minimumPlaybackRate, vx / (runClipSpeed * modelScale)));
        animator.SetBool(GroundedId, busy || player == null || player.IsGrounded);

        if (UpdateWakeUp())
            return;
        UpdateActions(busy);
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
            // EatBread plays whole at its own pace: CellMotion's bite lasts as long as the clip.
            StartAction("EatBread", 0f, EatFrames, motion.GestureDuration);
        else if (gestureStarted)
            StartGesture(motion.Gesture, motion.GestureDuration);

        if (inAction && heldState == null && !busy && Time.time >= actionEnds)
        {
            inAction = false;
            animator.SetFloat(ActionMulId, 1f);
            animator.CrossFadeInFixedTime(player != null && player.Crouching ? "CrouchIdle" : "Idle", 0.22f);
        }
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

        float clipFrames = ClipFrames(state);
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
            case "EatBread": return EatFrames;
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
            case "Turn_ToCamera": case "Turn_ToCamera_M": case "Turn_FromCamera": case "Turn_FromCamera_M": return 20f;
            case "FaceCamera_Idle": return 120f;
            default: return 30f;
        }
    }

    private bool Has(string state) => animator.HasState(0, Animator.StringToHash(state));

    private void LateUpdate()
    {
        if (motion == null)
            return;

        bool showLegacy = useLegacyWakeUp && motion.WakingUp;
        foreach (Renderer part in legacyRenderers)
            if (part != null)
                part.forceRenderingOff = !showLegacy;
        foreach (Renderer part in modelRenderers)
            if (part != null)
                part.forceRenderingOff = showLegacy;
        if (showLegacy)
            return;

        if (wakePlaying)
        {
            transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            PlaceOnBunk();
            return;
        }

        // Turn through the camera side (yaw 180) instead of flipping the scale, so left stays left.
        // A two-press turn stops facing the camera (180) and plays the Blender turn clips while it eases round.
        bool facingCamera = player != null && player.FacingCamera;
        float target = facingCamera ? 180f : motion.Facing > 0 ? 90f : 270f;
        if (!Mathf.Approximately(target, turnTo))
            BeginTurn(target, facingCamera);
        if (cameraTurn)
        {
            float k = Mathf.Clamp01((Time.time - turnStart) / CameraTurnSeconds);
            yaw = Mathf.LerpAngle(turnFrom, turnTo, k * k * (3f - 2f * k));
            if (k >= 1f) cameraTurn = false;
        }
        // Once he faces the camera he stays there, breathing and looking at us, until the next press.
        if (facingCamera && !cameraTurn && heldState == null && Time.time >= actionEnds - 0.05f)
            HoldAction("FaceCamera_Idle");
        else
            yaw = Mathf.MoveTowards(yaw, target, turnDegreesPerSecond * Time.deltaTime);
        transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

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
            rod.position = grip - rod.TransformVector(new Vector3(-0.27f, 0f, 0f));
    }

    // Turn_ToCamera / Turn_FromCamera are authored as a turn to his right (yaw +90); left turns use the
    // mirrored states. The body turns between frames 3 and 15 of the 20-frame clips.
    const float CameraTurnSeconds = 0.40f, CameraTurnDelay = 0.10f;
    private float turnFrom, turnTo = float.NaN, turnStart;
    private bool cameraTurn;

    private void BeginTurn(float target, bool toCamera)
    {
        bool viaCamera = toCamera || Mathf.Approximately(yaw, 180f) || (cameraTurn && Mathf.Approximately(turnTo, 180f));
        float from = yaw;
        turnTo = target;
        if (!viaCamera || float.IsNaN(from))
            return;
        cameraTurn = true;
        turnFrom = from;
        turnStart = Time.time + CameraTurnDelay;
        bool right = Mathf.DeltaAngle(from, target) > 0f;
        string clip = toCamera ? "Turn_ToCamera" : "Turn_FromCamera";
        if (heldState == "FaceCamera_Idle")
            ReleaseAction("FaceCamera_Idle");
        if (wakePlaying)
            return;
        StartAction(right ? clip : clip + "_M", 0f, 20f, 20f / Fps);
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
        Bounds bed = mattress.bounds;
        Vector3 root = parent.TransformPoint(baseLocalPosition);
        // Facing the camera, "behind the hero" is world +Z.
        var lyingHips = new Vector3(root.x, root.y + WakeLyingBottom * modelScale, root.z + WakeLyingDepth * modelScale);
        var onMattress = new Vector3(bed.center.x, bed.max.y + 0.01f, bed.center.z);
        Vector3 offset = (onMattress - lyingHips) * lying;
        transform.position = root + offset;
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (motion == null)
            return;

        float weight = motion.WakingUp ? 0f : motion.HandTargetWeight;
        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, weight);
        if (weight > 0f)
            animator.SetIKPosition(AvatarIKGoal.RightHand, motion.HandTarget);
    }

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
