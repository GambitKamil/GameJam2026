using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(150)]
public sealed partial class FreezerEscape : MonoBehaviour
{
    private enum Phase { Kitchen, Trapped, Blackout, Frozen, Caught, Laundry, Escaped }

    [SerializeField] private SideViewPlayer player;
    [SerializeField] private KitchenPassageDoor entranceDoor;
    [SerializeField] private Transform freezerDoor;
    [SerializeField] private Transform laundryDoor;
    [SerializeField] private Transform levelExit;
    [SerializeField] private Transform brokenRelease;
    [SerializeField] private Transform leverHandle;
    [SerializeField] private Transform leverGrip;
    [SerializeField] private BoxCollider shortCrate;
    [SerializeField] private BoxCollider tallCrate;
    [SerializeField] private BoxCollider shelf;
    [SerializeField] private Light leverLight;
    [SerializeField] private Transform cookArm;
    [SerializeField] private ParticleSystem breath;
    [SerializeField] private AudioSource kitchenSound;
    [SerializeField] private AudioSource freezerSound;
    [SerializeField] private AudioSource mechanismSound;
    [SerializeField] private AudioSource crateSound;
    [SerializeField] private AudioSource laundrySound;
    [SerializeField] private UnityEngine.UI.RawImage frost;
    [SerializeField] private UnityEngine.UI.Text clockLabel;
    [SerializeField] private UnityEngine.UI.Text hintLabel;

    [Tooltip("Seconds in the cold store before he freezes. A clean run takes about 20 s.")]
    [SerializeField, Min(8f)] private float secondsBeforeFreezing = 32f;
    [SerializeField, Range(0.2f, 1f)] private float minimumWalkSpeed = 0.48f;
    [SerializeField, Min(1f)] private float doorTravel = 2.8f;
    [SerializeField, Min(0.3f)] private float maximumClimb = 0.77f;
    [SerializeField, Min(0.5f)] private float crateSpeed = 2.05f;

    private Rigidbody body;
    private CapsuleCollider capsule;
    private CellMotion motion;
    private PrisonerAnimatorBridge prisoner;
    private Transform torso;
    private BoxCollider[] ledges;
    private BoxCollider heldCrate;
    private Phase phase;
    private float remaining;
    private float cold;
    private float closedDoorHeight;
    private float closedLaundryHeight;
    private float shortCrateStart;
    private float tallCrateStart;
    private float gripOffset;
    private float gripTarget;
    private bool pushPose;
    private Vector3 climbStart, climbLanding;
    private float climbProgress;
    private Transform[] shiverBones;
    // Body centre to the crate face while pushing: close enough for the hands to rest on it.
    private const float PushReach = 0.44f;   // just outside the capsule radius (0.42)
    private float feedbackUntil;
    private string feedback;
    private Coroutine climb;
    private Coroutine leverPull;
    private bool resetting;
    private bool arriving;

    private bool ColdActive => phase == Phase.Trapped;
    private float SoleOffset => capsule.center.y - capsule.height * 0.5f;
    private float Feet => body.position.y + SoleOffset;
    private float Doorway => freezerDoor.position.x;

    private void Awake()
    {
        body = player.GetComponent<Rigidbody>();
        capsule = player.GetComponent<CapsuleCollider>();
        motion = player.GetComponent<CellMotion>();
        prisoner = player.GetComponentInChildren<PrisonerAnimatorBridge>();
        ledges = new[] { shortCrate, tallCrate, shelf };
        shortCrateStart = shortCrate.transform.position.x;
        tallCrateStart = tallCrate.transform.position.x;
        closedDoorHeight = freezerDoor.position.y;
        closedLaundryHeight = laundryDoor.position.y;
        remaining = secondsBeforeFreezing;
        SetDoorHeight(freezerDoor, closedDoorHeight + doorTravel);
        freezerSound.volume = 0f;
        crateSound.volume = 0f;
        laundrySound.volume = 0f;
        shutterSound = PrisonSfx.Create(laundryDoor.parent, "Laundry shutter audio", 14f);
        shutterSound.transform.position = laundryDoor.position;
        shutterLiftClip = PrisonSfx.Load("GateLift");
        shutterDropClip = PrisonSfx.Load("GateLower");
        freezerLatch = PrisonSfx.Create(freezerDoor, "Freezer shutter latch", 12f);
        shutterCloseClip = PrisonSfx.Load("SteelDoorClose");
    }

    private void Start()
    {
        SetUpLaundryShutter();
        BuildShutterButton();
        Transform[] playerParts = player.GetComponentsInChildren<Transform>();
        torso = System.Array.Find(playerParts, part => part.name == "Torso at Hips");
        if (!arriving)
            entranceDoor.GetComponent<LevelEntrance>().CompleteEntrance();
    }

    internal void EnterFromCorridor()
    {
        StartCoroutine(WalkIntoKitchen());
    }

    private IEnumerator WalkIntoKitchen()
    {
        arriving = true;
        yield return entranceDoor.Arrive(player);
        arriving = false;
        entranceDoor.GetComponent<LevelEntrance>().CompleteEntrance();
    }

    private void Update()
    {
        if (resetting || arriving)
            return;

        if (GameInput.GetKeyDown(KeyCode.R) && phase != Phase.Kitchen && GameManager.Instance == null)
        {
            Restart();
            return;
        }

        if (SideViewPlayer.CanReadInput)
        {
            Advance(Time.deltaTime);
            if (phase == Phase.Trapped && climb == null && leverPull == null)
            {
                OfferUseTarget();
                if (GameInput.GetKeyDown(KeyCode.E))
                    Use();
                if (heldCrate == null && GameInput.GetKeyDown(KeyCode.Space))
                    TryClimb();
            }
            else if (phase == Phase.Blackout && climb == null && NearShutterButton())
                GameInput.OfferUse(shutterButton);
            if (phase == Phase.Blackout && climb == null && GameInput.GetKeyDown(KeyCode.E))
            {
                TryLiftLaundryShutter();
            }
            if (phase == Phase.Blackout && climb == null && heldCrate == null && GameInput.GetKeyDown(KeyCode.Space))
                TryClimb();
        }

        UpdateBlackout(Time.deltaTime);
        UpdatePushPose();
        UpdatePresentation();
    }

    private void Advance(float delta)
    {
        if (phase == Phase.Kitchen && body.position.x >= Doorway + 0.68f)
        {
            phase = Phase.Trapped;
            freezerLatch.Play(shutterCloseClip, 0.52f);
            Show("Door locked   /   Find the emergency release", 2.5f);
        }

        if (phase == Phase.Blackout && laundryOpen)
        {
            float pastShutter = body.position.x - laundryDoor.position.x;
            if (pastShutter >= 0.65f)
            {
                phase = Phase.Laundry;
                SlamLaundryShutter(crossed: true);
            }
            else if (Time.time >= shutterOpenUntil)
            {
                // Time is up: down it comes, whoever is under it.
                SlamLaundryShutter(crossed: false);
            }
        }

        // Made it through while it was already coming down.
        if (phase == Phase.Blackout && shutterDropping && !slammed && body.position.x - laundryDoor.position.x >= 0.65f)
        {
            phase = Phase.Laundry;
            slammed = true;
        }

        if (phase == Phase.Laundry && body.position.x >= levelExit.position.x && body.position.y > -1f)
        {
            phase = Phase.Escaped;
            SetPlayerActive(false);
            if (GameManager.Instance != null)
                GameManager.Instance.CompleteCurrentLevel();
            return;
        }

        if (!ColdActive)
            return;

        remaining = Mathf.Max(0f, remaining - delta);
        cold = 1f - remaining / secondsBeforeFreezing;
        SetDoorHeight(freezerDoor, Mathf.MoveTowards(freezerDoor.position.y, closedDoorHeight, delta * 3.5f));
        if (remaining > 0f)
            return;

        phase = Phase.Frozen;
        AbortClimb();
        if (leverPull != null)
        {
            StopCoroutine(leverPull);
            prisoner?.FinishActionSegment();
        }
        ReleaseCrate();
        motion.EndAction();
        SetPlayerActive(false);
        StartCoroutine(GameOverAfter(1.6f));
    }

    // Any defeat: a beat to see what happened, then GAME OVER and the level restarts from its beginning.
    private IEnumerator GameOverAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        GameOverScreen.Show();
    }

    private void FixedUpdate()
    {
        if (!ColdActive || body.isKinematic || !SideViewPlayer.CanReadInput)
            return;

        Vector3 velocity = body.linearVelocity;
        float multiplier = Mathf.Lerp(1f, minimumWalkSpeed, Mathf.SmoothStep(0f, 1f, cold));
        float limit = (heldCrate == null ? player.WalkSpeed : crateSpeed) * multiplier;
        velocity.x = Mathf.Clamp(velocity.x, -limit, limit);
        if (heldCrate != null && !Mathf.Approximately(gripOffset, gripTarget))
        {
            // Stepping in against the crate first.
            float step = Time.fixedDeltaTime;
            gripOffset = Mathf.MoveTowards(gripOffset, gripTarget, step * 1.6f);
            velocity.x = (heldCrate.bounds.center.x + gripOffset - body.position.x) / step;
        }
        else if (heldCrate != null)
        {
            float step = Time.fixedDeltaTime;
            float desiredCrateX = body.position.x + velocity.x * step - gripOffset;
            float crateX = MoveCrate(desiredCrateX);
            velocity.x = (crateX + gripOffset - body.position.x) / step;
        }
        body.linearVelocity = velocity;
    }

    // Kamil's PushCart: leaning in, both hands on the crate. Played forwards when pushing, backwards
    // when pulling, held still when the crate stops.
    private void UpdatePushPose()
    {
        if (prisoner == null)
            return;
        bool pushing = heldCrate != null && !body.isKinematic;
        // Kamil's PushCrate is authored for a chest-high crate (the tall one); the low crate takes the deep
        // PushCart lean so the hands reach it.
        if (pushing)
        {
            string push = heldCrate.bounds.max.y > 0.8f && prisoner.HasState("PushCrate") ? "PushCrate" : "PushCart";
            if (pushState != null && pushState != push)
                prisoner.ReleaseAction(pushState);
            pushState = push;
            prisoner.HoldAction(push);
            int facing = gripOffset > 0f ? -1 : 1;
            float vx = body.linearVelocity.x;
            float rate = Mathf.Abs(vx) < 0.05f ? 0f : Mathf.Sign(vx) * facing * Mathf.Clamp(Mathf.Abs(vx) / 1.1f, 0.4f, 1.3f);
            prisoner.SetHeldRate(rate);
            Bounds box = heldCrate.bounds;
            // Hands on the near top edge of the crate; the model leans in from the capsule's edge.
            float faceX = box.center.x - facing * (box.extents.x - 0.06f);
            float y = box.max.y + 0.02f;
            prisoner.SetHeldOffset(Vector3.right * facing * 0.2f);
            prisoner.SetPropGrips(new Vector3(faceX, y, body.position.z + 0.17f * facing),
                new Vector3(faceX, y, body.position.z - 0.17f * facing));
        }
        else if (pushPose)
        {
            prisoner.ReleaseAction(pushState);
            pushState = null;
            prisoner.ClearPropGrips();
            prisoner.SetHeldOffset(Vector3.zero);
        }
        pushPose = pushing;
        UpdateColdPose();
    }

    // Kamil's cold clips: a ColdReaction when the door locks him in, ColdShiver_Loop whenever he stands
    // still in the cold (and frozen at the end). Moving or acting hands back to the normal clips.
    private bool coldReacted, shivering;
    private string pushState;
    private void UpdateColdPose()
    {
        if (ColdActive && !coldReacted && prisoner.HasState("ColdReaction") && !prisoner.InAction)
        {
            coldReacted = true;
            prisoner.PlayAction("ColdReaction");
        }
        if (!ColdActive && phase != Phase.Frozen)
            coldReacted = false;
        bool still = !body.isKinematic && Mathf.Abs(body.linearVelocity.x) < 0.05f && player.IsGrounded;
        bool want = prisoner.HasState("ColdShiver_Loop") && heldCrate == null && climb == null && leverPull == null &&
                    ((ColdActive && cold > 0.2f && still) || phase == Phase.Frozen);
        if (want && !shivering && (!prisoner.InAction || phase == Phase.Frozen))
        {
            prisoner.HoldAction("ColdShiver_Loop");
            shivering = true;
        }
        else if (!want && shivering)
        {
            prisoner.ReleaseAction("ColdShiver_Loop");
            shivering = false;
        }
    }

    // Cold: the Blender prisoner hunches, pulls his arms in and shivers harder as the clock runs down.
    private void ApplyShiver()
    {
        if (prisoner == null || prisoner.Overridden || prisoner.Staged)
            return;
        float amount = ColdActive ? Mathf.Lerp(0.2f, 1f, cold) : phase == Phase.Frozen ? 1f : 0f;
        if (amount <= 0f)
            return;
        var animator = prisoner.GetComponent<Animator>();
        if (shiverBones == null)
            shiverBones = new[]
            {
                animator.GetBoneTransform(HumanBodyBones.Spine), animator.GetBoneTransform(HumanBodyBones.Chest),
                animator.GetBoneTransform(HumanBodyBones.Neck), animator.GetBoneTransform(HumanBodyBones.Head),
                animator.GetBoneTransform(HumanBodyBones.LeftUpperArm), animator.GetBoneTransform(HumanBodyBones.LeftLowerArm),
                animator.GetBoneTransform(HumanBodyBones.RightUpperArm), animator.GetBoneTransform(HumanBodyBones.RightLowerArm),
                animator.GetBoneTransform(HumanBodyBones.LeftHand), animator.GetBoneTransform(HumanBodyBones.RightHand),
            };
        Transform model = prisoner.transform;
        Vector3 right = model.right, forward = model.forward, up = model.up;
        bool frozen = phase == Phase.Frozen;
        float t = Time.time;
        float tremor = frozen ? 0.35f : Mathf.Lerp(1.2f, 4.2f, amount);
        float jitter = (Mathf.Sin(t * 47f) + 0.45f * Mathf.Sin(t * 83f + 1.3f) + 0.3f * Mathf.Sin(t * 29f)) * tremor;
        float jitter2 = (Mathf.Sin(t * 53f + 0.7f) + 0.4f * Mathf.Sin(t * 71f)) * tremor;
        float hunch = (frozen ? 22f : 9f) * amount;
        for (int i = 0; i < 4; i++)
        {
            Transform bone = shiverBones[i];
            if (bone == null) continue;
            float share = i == 1 ? 0.45f : i == 3 ? 0.25f : 0.3f;
            bone.rotation = Quaternion.AngleAxis(hunch * share + jitter * share, right) *
                            Quaternion.AngleAxis(jitter2 * share, forward) * bone.rotation;
        }
        // Arms pulled in across the chest, hugging himself (not while the hands are busy).
        if (prisoner.InAction)
            return;
        Transform chest = shiverBones[1] != null ? shiverBones[1] : shiverBones[0];
        if (chest == null) return;
        Vector3 hug = chest.position + forward * 0.32f * model.lossyScale.y - up * 0.12f;
        for (int side = 0; side < 2; side++)
        {
            Transform upper = shiverBones[4 + side * 2], lower = shiverBones[5 + side * 2];
            if (upper == null || lower == null) continue;
            Vector3 arm = (lower.position - upper.position).normalized;
            Vector3 toward = (hug - upper.position).normalized;
            float pull = Mathf.Lerp(0.3f, 0.75f, amount) + (frozen ? 0.15f : 0f);
            upper.rotation = Quaternion.FromToRotation(arm, Vector3.Slerp(arm, toward, pull)) * upper.rotation;
            // Forearm folds across the chest toward the other shoulder.
            Transform hand = shiverBones[8 + side];
            if (hand == null) continue;
            Vector3 fore = (hand.position - lower.position).normalized;
            Vector3 across = (chest.position + up * 0.12f - lower.position).normalized;
            Quaternion shake = Quaternion.AngleAxis(jitter * 0.8f, forward);
            lower.rotation = shake * Quaternion.FromToRotation(fore, Vector3.Slerp(fore, across, Mathf.Lerp(0.35f, 0.8f, amount))) * lower.rotation;
        }
    }

    private void LateUpdate()
    {
        if (Time.deltaTime <= 0f)
            return;

        ApplyShiver();

        if (torso != null && motion.enabled && Phase.Kitchen != phase && Phase.Escaped != phase)
        {
            float shiver = phase == Phase.Frozen ? -9f :
                (Mathf.Sin(Time.time * 42f) + 0.32f * Mathf.Sin(Time.time * 67f)) * Mathf.Lerp(0.55f, 2.8f, cold);
            torso.localRotation *= Quaternion.Euler(0f, shiver * 0.6f, shiver);
        }

        if (heldCrate != null)
        {
            Bounds box = heldCrate.bounds;
            float handX = box.center.x + Mathf.Sign(gripOffset) * (box.extents.x - 0.04f);
            motion.SetHandTarget(new Vector3(handX, box.max.y - 0.08f, body.position.z - 0.14f), 0.92f);
        }

        if (powerOut)
        {
            PoseCook();
        }
        else if (cookArm != null)
        {
            float beat = Time.time * 2.2f;
            cookArm.localRotation = Quaternion.Euler(7f * Mathf.Sin(beat), 9f * Mathf.Cos(beat), 13f * Mathf.Sin(beat * 1.6f));
        }
    }

    // What a tap on the phone may use right now: the same choices Use makes.
    private void OfferUseTarget()
    {
        if (heldCrate != null) GameInput.OfferUse(heldCrate.transform);
        else if (CanPullLever()) GameInput.OfferUse(leverGrip.position, 0.4f);
        else if (NearBrokenRelease()) GameInput.OfferUse(brokenRelease);
        else
        {
            BoxCollider crate = CrateInReach();
            if (crate != null) GameInput.OfferUse(crate.transform);
        }
    }

    private void Use()
    {
        if (heldCrate != null)
        {
            ReleaseCrate();
            return;
        }

        if (CanPullLever())
        {
            leverPull = StartCoroutine(PullLever());
            return;
        }

        if (NearBrokenRelease())
        {
            Show("Release jammed. Emergency lever in the far corner.", 3.2f);
            return;
        }

        BoxCollider target = CrateInReach();
        if (target == null)
            return;

        heldCrate = target;
        player.AllowDirectionTurn = false;
        gripOffset = body.position.x - target.bounds.center.x;
        // He steps in until his hands are on the crate (FixedUpdate walks him there, the crate stays put).
        gripTarget = Mathf.Sign(gripOffset) * (target.bounds.extents.x + PushReach);
        motion.Face(-gripOffset);
        Physics.IgnoreCollision(capsule, heldCrate, true);
    }

    private float MoveCrate(float desired)
    {
        float separation = shortCrate.bounds.extents.x + tallCrate.bounds.extents.x + 0.055f;
        float tallLimit = shelf.bounds.min.x - tallCrate.bounds.extents.x - 0.12f;
        if (heldCrate == shortCrate)
        {
            desired = Mathf.Clamp(desired, shortCrateStart - 1.15f, tallLimit - separation);
            // The low crate can push the tall one ahead of it when approached from the left.
            if (gripOffset < 0f && desired + separation > tallCrate.transform.position.x)
                PlaceCrate(tallCrate, desired + separation);
            desired = Mathf.Min(desired, tallCrate.transform.position.x - separation);
        }
        else
        {
            float lowerLimit = Mathf.Max(tallCrateStart - 1.6f, shortCrate.transform.position.x + separation);
            desired = Mathf.Clamp(desired, lowerLimit, tallLimit);
        }

        PlaceCrate(heldCrate, desired);
        Physics.SyncTransforms();
        return desired;
    }

    private static void PlaceCrate(BoxCollider crate, float x)
    {
        Vector3 position = crate.transform.position;
        position.x = x;
        crate.transform.position = position;
    }

    private void ReleaseCrate()
    {
        if (heldCrate == null)
            return;

        Physics.IgnoreCollision(capsule, heldCrate, false);
        heldCrate = null;
        player.AllowDirectionTurn = true;
        motion.EndAction();
    }

    private BoxCollider CrateInReach()
    {
        if (!player.IsGrounded || Feet > 0.16f)
            return null;

        BoxCollider closest = null;
        float closestGap = 0.60f;
        foreach (BoxCollider crate in ledges)
        {
            if (crate == shelf)
                continue;
            Bounds box = crate.bounds;
            float distance = Mathf.Abs(body.position.x - box.center.x) - box.extents.x;
            if (distance < 0.16f || distance >= closestGap)
                continue;

            closest = crate;
            closestGap = distance;
        }
        return closest;
    }

    private bool TryFindLedge(out Bounds chosen, out Vector3 landing)
    {
        chosen = default;
        landing = default;
        if (!player.IsGrounded)
            return false;

        float best = 0.73f;
        foreach (BoxCollider ledge in ledges)
        {
            Bounds box = ledge.bounds;
            float rise = box.max.y - Feet;
            float gap = Mathf.Abs(body.position.x - box.center.x) - box.extents.x;
            if (rise < 0.13f || rise > maximumClimb || gap < -0.035f || gap >= best)
                continue;

            chosen = box;
            best = gap;
        }
        if (chosen.size == Vector3.zero)
            return false;
        bool fromLeft = body.position.x < chosen.center.x;
        float edge = fromLeft ? chosen.min.x : chosen.max.x;
        float inset = Mathf.Min(0.34f, chosen.extents.x * 0.8f) * (fromLeft ? 1 : -1);
        landing = new Vector3(edge + inset, chosen.max.y - SoleOffset + 0.025f, body.position.z);
        return true;
    }

    private void TryClimb()
    {
        if (TryFindLedge(out Bounds ledge, out Vector3 landing))
            climb = StartCoroutine(Climb(ledge, landing));
    }

    private IEnumerator Climb(Bounds ledge, Vector3 landing)
    {
        Vector3 start = StopForAction();
        body.detectCollisions = false;
        climbStart = start;
        climbLanding = landing;
        climbProgress = 0f;
        int dir = landing.x >= start.x ? 1 : -1;
        motion.Face(dir);
        float edge = dir > 0 ? ledge.min.x : ledge.max.x;
        float faceGap = capsule.radius + 0.04f;
        float step = Mathf.Max(0f, dir * (edge - start.x) - faceGap);
        Vector3 stance = start + Vector3.right * (step * dir);
        float approachSeconds = step / 1.85f;
        for (float elapsed = 0f; elapsed < approachSeconds; elapsed += Time.deltaTime)
        {
            player.PlaceInDoorway(Vector3.Lerp(start, stance, elapsed / approachSeconds),
                player.transform.rotation, stepping: true);
            yield return null;
        }
        player.PlaceInDoorway(stance, player.transform.rotation);

        yield return Mantle(stance, landing, edge, ledge.max.y, dir);
        PlacePlayer(landing);
        body.detectCollisions = true;
        Physics.SyncTransforms();
        motion.EndAction();
        player.SetDoorwayWalk(false);
        climb = null;
    }

    // Frozen or caught mid-climb: end the scripted pose, put him down where the climb was heading.
    private void AbortClimb()
    {
        if (climb == null)
            return;
        StopCoroutine(climb);
        climb = null;
        prisoner?.EndOverride();
        body.detectCollisions = true;
        PlacePlayer(climbProgress > 0.5f ? climbLanding : climbStart);
        motion.EndAction();
        player.SetDoorwayWalk(false);
    }

    private IEnumerator Mantle(Vector3 stance, Vector3 landing, float edge, float top, int direction)
    {
        var palm = new Vector3(edge + direction * 0.09f, top + 0.045f, stance.z);
        Vector3 handsApart = Vector3.forward * (0.17f * direction);
        float height = landing.y - stance.y;
        float duration = Mathf.Lerp(0.88f, 1.12f, Mathf.InverseLerp(0.25f, 0.72f, height)) *
            Mathf.Lerp(1f, 1.22f, cold);
        const float blendSeconds = 0.12f;
        if (prisoner != null)
        {
            prisoner.BeginOverride("ClimbOnto", 0f, false, blendSeconds, 0.28f);
            prisoner.ClampFeet(true, true);
        }

        // Plant both palms while the soles are still at the starting height. The rise overlaps
        // with the knee and hips moving over the edge, then the hands release as the feet land.
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = elapsed / duration;
            float grip = ClimbEase(0.05f, 0.24f, t) * (1f - ClimbEase(0.66f, 0.94f, t));
            float rise = ClimbEase(0.25f, 0.82f, t);
            float cross = ClimbEase(0.43f, 0.96f, t);
            float clearance = 0.045f * Mathf.Sin(Mathf.PI * ClimbEase(0.46f, 0.98f, t));
            climbProgress = cross;
            PlacePlayer(new Vector3(Mathf.Lerp(stance.x, landing.x, cross),
                Mathf.Lerp(stance.y, landing.y, rise) + clearance, stance.z));

            if (prisoner != null)
            {
                // The imported clip has already straightened up by frame 60. Use the
                // loaded arms and tucked knee before frame 40, then play the stand.
                float pose = t < 0.65f
                    ? Mathf.Lerp(0.28f, 0.40f, t / 0.65f)
                    : Mathf.Lerp(0.40f, 0.57f, Mathf.InverseLerp(0.65f, 1f, t));
                prisoner.ScrubOverride(pose, finishBlend: elapsed >= blendSeconds);
                prisoner.SetOverridePose(direction, 20f * grip);
                prisoner.SetLedgeGrips(palm + handsApart, palm - handsApart, grip);
            }
            else
            {
                motion.SetHandTarget(palm - handsApart, grip);
            }
            yield return null;
        }
        prisoner?.EndOverride("Idle");
    }

    private static float ClimbEase(float start, float end, float progress) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, progress));

    private IEnumerator PullLever()
    {
        Vector3 startPosition = StopForAction();
        Vector3 stance = startPosition;
        stance.x = leverGrip.position.x - .28f;
        float stepDuration = Mathf.Abs(stance.x - startPosition.x) / 1.55f;
        for (float elapsed = 0f; elapsed < stepDuration; elapsed += Time.deltaTime)
        {
            float step = Mathf.SmoothStep(0f, 1f, elapsed / stepDuration);
            PlacePlayer(Vector3.Lerp(startPosition, stance, step));
            yield return null;
        }
        PlacePlayer(stance);

        motion.Face(leverHandle.position.x - body.position.x);
        const float reachDuration = 0.18f;
        const float duration = 0.42f;
        if (prisoner != null)
            prisoner.PlayActionSegment("PullLeverOverhead", 63f, reachDuration + duration);
        else
            motion.PlayLibraryGesture(CellAnimationLibrary.Motion.Interact, reachDuration);
        for (float elapsed = 0f; elapsed < reachDuration; elapsed += Time.deltaTime)
        {
            motion.SetHandTarget(leverGrip.position, Mathf.SmoothStep(0f, 1f, elapsed / reachDuration));
            yield return null;
        }

        Quaternion start = leverHandle.localRotation;
        Quaternion pulled = start * Quaternion.Euler(0f, 0f, 68f);
        PropClip.Find("OverheadLever")?.Play(duration);
        mechanismSound.Play();
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            leverHandle.localRotation = Quaternion.Slerp(start, pulled, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            motion.SetHandTarget(leverGrip.position, 1f);
            yield return null;
        }
        leverHandle.localRotation = pulled;
        leverLight.color = new Color(1f, 0.74f, 0.43f);
        leverLight.intensity *= 0.55f;
        phase = Phase.Blackout;
        BeginBlackout();
        Show("Power cut   /   Laundry lock released", 2.4f);
        prisoner?.FinishActionSegment();
        motion.EndAction();
        Physics.SyncTransforms();
        player.SetDoorwayWalk(false);
        leverPull = null;
    }

    private bool CanPullLever() => player.IsGrounded &&
        Mathf.Abs(body.position.x - leverGrip.position.x) < 0.66f &&
        Mathf.Abs(Feet - shelf.bounds.max.y) < 0.16f;

    private bool NearBrokenRelease() => Mathf.Abs(body.position.x - brokenRelease.position.x) < 0.84f;

    private Vector3 StopForAction()
    {
        Vector3 position = player.transform.position;
        player.SetDoorwayWalk(true);
        PlacePlayer(position);
        return position;
    }

    private void PlacePlayer(Vector3 position)
    {
        body.position = player.transform.position = position;
    }

    private void SetPlayerActive(bool active)
    {
        if (!body.isKinematic)
            body.linearVelocity = Vector3.zero;
        body.isKinematic = !active;
        player.enabled = active;
    }

    private static void SetDoorHeight(Transform door, float height)
    {
        Vector3 position = door.position;
        position.y = height;
        door.position = position;
    }

    private void Show(string message, float duration)
    {
        feedback = message;
        feedbackUntil = Time.time + duration;
    }

    private string currentHint;

    private void OnGUI()
    {
        if (!string.IsNullOrEmpty(currentHint) && SideViewPlayer.CanReadInput)
            KeyHints.Draw(currentHint);
    }

    private string Hint()
    {
        if (phase == Phase.Frozen)
            return GameOverScreen.Showing ? string.Empty : "Too cold";
        if (phase == Phase.Caught)
            return GameOverScreen.Showing ? string.Empty : caughtReason ?? "Caught by the cook";
        if (phase == Phase.Blackout)
            return BlackoutHint();
        if (phase == Phase.Escaped)
            return GameManager.Instance == null ? "R  Replay" : string.Empty;
        if (phase == Phase.Laundry)
            return string.Empty;   // the sewer shows its own prompts
        if (phase == Phase.Kitchen)
            return string.Empty;
        if (Time.time < feedbackUntil)
            return feedback;
        if (climb != null || leverPull != null)
            return string.Empty;
        if (heldCrate != null)
            return CratesAtShelf() ? "E  Let go first     SPACE  Climb" : "A / D  Move crates toward the shelves";
        if (CanPullLever())
            return "E  Pull emergency lever";
        if (NearBrokenRelease())
            return "E  Check the door release";
        if (TryFindLedge(out _, out _))
        {
            if (Feet < 0.16f && !CratesAtShelf() && CrateInReach() != null)
                return "E  Move the crates toward the shelves";
            return "SPACE  Climb";
        }
        return CrateInReach() != null ? "E  Move the crates toward the shelves" : "Find the emergency lever above the shelves";
    }

    private bool CratesAtShelf()
    {
        Bounds tall = tallCrate.bounds;
        return shelf.bounds.min.x - tall.max.x < 0.24f && tall.min.x - shortCrate.bounds.max.x < 0.24f;
    }

    private void UpdatePresentation()
    {
        float targetFrost = ColdActive ? 0.14f + cold * 0.78f : phase == Phase.Frozen ? 1f : 0f;
        Color tint = frost.color;
        tint.a = Mathf.MoveTowards(tint.a, targetFrost, Time.deltaTime * 1.6f);
        frost.color = tint;
        int seconds = Mathf.CeilToInt(remaining);
        string clock = ColdActive ? $"{seconds / 60}:{seconds % 60:00}" : string.Empty;
        if (clockLabel.text != clock)
            clockLabel.text = clock;
        clockLabel.color = seconds <= 10 ? new Color(0.94f, 0.69f, 0.47f) : new Color(0.73f, 0.84f, 0.91f);
        clockLabel.transform.parent.gameObject.SetActive(clock.Length != 0);
        // Hints are drawn by KeyHints (OnGUI) in the game's shared style; the old label stays hidden.
        currentHint = Hint();
        hintLabel.transform.parent.gameObject.SetActive(false);

        var audio = AudioManager.Instance;
        float volume = audio == null ? 1f : audio.SfxVolume;
        bool muted = audio != null && audio.IsMuted;
        kitchenSound.mute = freezerSound.mute = crateSound.mute = mechanismSound.mute = laundrySound.mute = muted;
        mechanismSound.volume = 0.6f * volume;
        float freezerMix = phase == Phase.Frozen || ColdActive ? 1f : 0f;
        float laundryMix = (phase is Phase.Laundry or Phase.Escaped) && !SewerKeys.HeroInSewer ? 1f : 0f;
        // Without power the compressors spin down and the kitchen falls silent.
        float powerMix = powerOut ? 0f : 1f;
        if (powerOut)
            freezerSound.pitch = Mathf.MoveTowards(freezerSound.pitch, 0.32f, Time.unscaledDeltaTime * 0.8f);
        float fade = powerOut ? 0.4f : 0.65f;
        freezerSound.volume = Mathf.MoveTowards(freezerSound.volume, (powerOut ? 0f : freezerMix) * 0.29f * volume, Time.unscaledDeltaTime * fade);
        kitchenSound.volume = Mathf.MoveTowards(kitchenSound.volume, powerMix * (1f - freezerMix) * (1f - laundryMix) * 0.07f * volume, Time.unscaledDeltaTime * 0.85f);
        laundrySound.volume = Mathf.MoveTowards(laundrySound.volume, laundryMix * 0.27f * volume, Time.unscaledDeltaTime * 0.58f);
        float slide = heldCrate != null && !body.isKinematic ? Mathf.Abs(body.linearVelocity.x) : 0f;
        crateSound.volume = Mathf.MoveTowards(crateSound.volume,
            Mathf.Clamp01(slide / crateSpeed) * 0.25f * volume, Time.unscaledDeltaTime * 2.8f);
        if (breath != null)
        {
            var emission = breath.emission;
            emission.enabled = ColdActive;
            breath.transform.localPosition = new Vector3(motion.Facing * 0.17f, 0.68f, -0.15f);
        }
    }

    private void Restart()
    {
        resetting = true;
        Scene scene = SceneManager.GetActiveScene();
        #if UNITY_EDITOR
        if (scene.buildIndex < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
        #endif
        SceneManager.LoadScene(scene.buildIndex);
    }
}
