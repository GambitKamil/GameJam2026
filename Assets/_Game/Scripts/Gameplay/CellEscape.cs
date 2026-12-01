using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(100)]
public sealed class CellEscape : MonoBehaviour
{
    [SerializeField] private SideViewPlayer player;
    [SerializeField] private Transform mouse;
    [SerializeField] private Transform key;
    [SerializeField] private Transform rod;
    [SerializeField] private Transform gate;
    [SerializeField] private Transform exit;
    [SerializeField] private AudioSource sound;
    [SerializeField] private Vector2 mouseStrideLength = new Vector2(0.14f, 0.22f);
    [SerializeField] private Vector2 mouseStepHeight = new Vector2(0.028f, 0.050f);
    [SerializeField, Min(0.01f)] private float mouseTurnTime = 0.10f;
    [SerializeField, Min(0.01f)] private float mouseTailResponse = 0.085f;
    [SerializeField, Min(0.1f)] private float mouseChewSeconds = 1f;

    [SerializeField, Range(0f, 0.5f)] private float keyBounce = 0.22f;
    [SerializeField] private Vector3 keyReleaseSpin = new Vector3(2.8f, -0.9f, 3f);
    [SerializeField] private Renderer keyWallFace;

    private enum Stage { FindBread, MouseJumping, KeyBehindGate, KeyWithinReach, GateOpen, ExitOpen, Complete }

    private Stage stage;
    private bool haveRod;
    private bool moving;
    private Camera levelCamera;
    private Vector3 mouseHome;
    private PrisonSfx effects;
    private AudioClip keyDrop;
    private AudioClip keyRattle;
    private AudioClip keyScrape;
    private AudioClip grateUnlock;
    private AudioClip doorOpen;
    private AudioClip mouseChew;
    private AudioClip[] guardSteps;
    private int nextGuardStep;
    private Transform gateLock;
    private SideViewCamera followCamera;
    private BreadSupply bread;
    private CellMotion motion;
    private CellMouseMotion mouseMotion;
    private Vector3 catchRunStart;
    private Vector3 catchTakeoff;
    private Vector3 catchDestination;
    private float catchTime;
    private float catchJumpTime;
    private bool mouseReacting;
    private Vector3 wanderStart;
    private Vector3 wanderTarget;
    private float wanderTime;
    private float wanderDuration;
    private float nextWander;
    private bool rodInUse;
    private bool liftingRod;
    private Vector3 hookHandHome;
    private Vector3 hookTipHome;
    private float hookReach;
    private Vector3 rodGripLocal;
    private SheetRope sheetRope;
    private CellKeyFall keyFall;
    private Renderer keyRing;
    private PrisonerAnimatorBridge prisoner;
    private BoxCollider gateBlocker;
    private bool aimingRope;

    // The cell key, for the phone look's glint (see PhoneLook).
    public Transform Key => key;

    // The guard event after the gate (CellGuard/*) hooks in here.
    public event System.Action GateOpened;
    public Transform Gate => gate;
    public Transform ExitDoor => exit;
    public SideViewPlayer Player => player;
    public bool IsGateOpen => stage >= Stage.GateOpen;
    public bool Leaving => stage >= Stage.ExitOpen;
    // Set by CellExitDoorController: the main door is locked and the guard event owns it.
    public bool ExitHandledExternally { get; set; }

    private void Awake()
    {
        levelCamera = Camera.main;
        followCamera = levelCamera.GetComponent<SideViewCamera>();
        gateLock = gate.Find("Lock Plate");
        mouseHome = mouse.position;
        motion = player.GetComponent<CellMotion>();
        prisoner = player.GetComponentInChildren<PrisonerAnimatorBridge>();
        sheetRope = rod.GetComponent<SheetRope>();
        motion.SetWakeRod(sheetRope == null ? rod : null);
        foreach (Renderer part in key.GetComponentsInChildren<Renderer>())
            if (part.enabled && part.name.StartsWith("Split steel key ring"))
                keyRing = part;
        gateBlocker = gate.GetComponent<BoxCollider>();
        motion.SetGateBlocker(gateBlocker);
        mouseMotion = new CellMouseMotion(mouse, mouseStrideLength, mouseStepHeight, mouseTurnTime, mouseTailResponse);
        nextWander = Time.time + Random.Range(0.45f, 1.2f);
        effects = PrisonSfx.Bind(sound);
        keyDrop = PrisonSfx.Load("KeyDrop");
        keyRattle = PrisonSfx.Load("KeyRattle");
        keyScrape = PrisonSfx.Load("KeyScrape");
        grateUnlock = PrisonSfx.Load("GrateUnlock");
        doorOpen = PrisonSfx.Load("SteelDoorOpen");
        mouseChew = PrisonSfx.Load("MouseChew");
        guardSteps = PrisonSfx.LoadSteps(guard: true);
    }

    private void Start()
    {
        bread = FindFirstObjectByType<BreadSupply>();
        PrisonAmbience.Play(transform, ventilationLevel: 0.26f, tensionLevel: 0.16f);
    }

    public bool HitsKey(Vector3 from, Vector3 to)
    {
        if (stage != Stage.FindBread)
            return false;

        var plane = new Plane(Vector3.forward, from);
        Ray ray = levelCamera.ScreenPointToRay(levelCamera.WorldToScreenPoint(key.position));
        if (!plane.Raycast(ray, out float distance))
            return false;

        Vector3 target = ray.GetPoint(distance);
        Vector3 segment = to - from;
        float projection = Mathf.Clamp01(Vector3.Dot(target - from, segment) / Mathf.Max(segment.sqrMagnitude, 0.00001f));
        return (from + segment * projection - target).sqrMagnitude <= 0.50f * 0.50f;
    }

    public void StartAirCatch(Vector3 intercept, float timeToCatch)
    {
        stage = Stage.MouseJumping;
        catchRunStart = mouse.position;
        catchTakeoff = new Vector3(intercept.x + 0.37f, 0f, intercept.z + 0.27f);
        catchDestination = intercept - Vector3.up * 0.14f + Vector3.right * 0.16f;
        catchTime = timeToCatch;
        catchJumpTime = Mathf.Min(0.33f, timeToCatch * 0.72f);
    }

    public void UpdateAirCatch(float elapsed)
    {
        float runTime = catchTime - catchJumpTime;
        if (elapsed < runTime)
        {
            float preload = 1f - Mathf.Clamp01((runTime - elapsed) / 0.09f);
            SetMouseStride(catchRunStart, catchTakeoff, elapsed, runTime, preload);
            return;
        }

        SetMouseJump(catchTakeoff, catchDestination, Mathf.Clamp01((elapsed - runTime) / catchJumpTime), 0.25f);
    }

    public IEnumerator ReactToBread(Transform crumb, bool airborne)
    {
        if (!airborne)
        {
            if (stage != Stage.FindBread)
                yield break;

            mouseReacting = true;
            wanderDuration = 0f;
            Vector3 food = crumb.position;
            float nearGrate = gate.position.x + 0.58f;
            bool reachable = food.x >= nearGrate;
            Vector3 stop = new Vector3(
                Mathf.Max(nearGrate, food.x + Mathf.Sign(mouse.position.x - food.x) * 0.17f), 0f, food.z);
            yield return RunMouse(stop, RunDuration(stop));
            if (reachable)
                effects.Play(mouseChew, 0.40f);

            float feedingTime = reachable ? mouseChewSeconds : 0.22f;
            for (float elapsed = 0f; elapsed < feedingTime; elapsed += Time.deltaTime)
            {
                float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(elapsed, feedingTime - elapsed) / 0.12f);
                float nibble = reachable ? Mathf.Sin(elapsed * 5f * 2f * Mathf.PI) * 7f : 0f;
                mouseMotion.NibblePitch = weight * (nibble - 5f);
                yield return null;
            }

            mouseMotion.NibblePitch = 0f;
            if (reachable)
                Destroy(crumb.gameObject);
            Vector3 retreat = new Vector3(Mathf.Clamp(food.x + 0.75f, gate.position.x + 0.9f, exit.position.x - 0.9f), 0f, mouseHome.z);
            yield return RunMouse(retreat, RunDuration(retreat));
            nextWander = Time.time + Random.Range(0.5f, 1.45f);
            mouseReacting = false;
            yield break;
        }

        Destroy(crumb.gameObject);
        Vector3 bump = key.position + Vector3.right * 0.15f - Vector3.up * 0.13f;
        yield return MouseJump(bump, 0.18f, 0.11f);
        Vector3 landing = new Vector3(bump.x + 0.38f, 0f, bump.z - 0.35f);
        StartCoroutine(MouseJump(landing, 0.37f, 0.12f));
        yield return DropKey();
        if (followCamera != null)
            followCamera.StopFramingSubject();
        stage = Stage.KeyBehindGate;
    }

    private IEnumerator DropKey()
    {
        key.SetParent(null, true);
        keyFall = key.gameObject.AddComponent<CellKeyFall>();
        Rigidbody keyBody = keyFall.Begin(keyBounce, keyReleaseSpin, keyWallFace);
        var physicsTick = new WaitForFixedUpdate();
        bool playedImpact = false;
        float restingTime = 0f;
        for (float time = 0f; time < 2.5f && restingTime < 0.16f; time += Time.fixedDeltaTime)
        {
            yield return physicsTick;
            keyFall.ResolveFloorContact();
            if (!keyFall.HitFloor)
                continue;

            if (!playedImpact)
            {
                playedImpact = true;
                effects.Play(keyDrop, 0.70f);
                StartCoroutine(GuardApproaches());
            }

            bool still = keyBody.IsSleeping()
                || (keyBody.linearVelocity.sqrMagnitude < 0.0025f && keyBody.angularVelocity.sqrMagnitude < 0.16f);
            restingTime = still ? restingTime + Time.fixedDeltaTime : 0f;
        }

        yield return keyFall.Finish();
    }

    private float RunDuration(Vector3 destination)
    {
        return Mathf.Max(0.18f, Vector3.Distance(mouse.position, destination) / 6.3f);
    }

    private IEnumerator RunMouse(Vector3 destination, float duration)
    {
        Vector3 start = mouse.position;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            SetMouseStride(start, destination, elapsed, duration);
            yield return null;
        }

        SetMouseStride(start, destination, duration, duration);
    }

    private void SetMouseStride(Vector3 start, Vector3 destination, float elapsed, float duration, float preload = 0f)
    {
        float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
        mouse.position = Vector3.Lerp(start, destination, t);
        mouseMotion.Run(destination - start, preload);
    }

    private IEnumerator MouseJump(Vector3 destination, float duration, float height)
    {
        Vector3 start = mouse.position;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            SetMouseJump(start, destination, elapsed / duration, height);
            yield return null;
        }

        SetMouseJump(start, destination, 1f, height);
    }

    private void SetMouseJump(Vector3 start, Vector3 destination, float t, float height)
    {
        mouse.position = Vector3.Lerp(start, destination, t) + Vector3.up * (4f * height * t * (1f - t));
        bool lands = destination.y <= 0.05f;
        if (lands && t >= 1f)
            mouseMotion.Run(destination - start);
        else
            mouseMotion.Jump(destination - start, t, lands);
    }

    private IEnumerator GuardApproaches()
    {
        yield return new WaitForSeconds(0.30f);
        StartCoroutine(Flee());
        for (int i = 0; i < 7; i++)
        {
            effects.PlayNext(guardSteps, ref nextGuardStep, Mathf.Lerp(0.14f, 0.64f, i / 6f));
            yield return new WaitForSeconds(0.39f);
        }
    }

    private IEnumerator Flee()
    {
        Vector3 hideout = new Vector3(exit.position.x + 0.60f, 0f, mouseHome.z);
        yield return RunMouse(hideout, RunDuration(hideout));
        mouse.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (stage == Stage.FindBread && !mouseReacting)
            Wander();
        if (!SideViewPlayer.CanReadInput)
        {
            EndRopeAim();
            return;
        }

        if (GameManager.Instance == null && GameInput.GetKeyDown(KeyCode.R))
        {
            RestartPreview();
            return;
        }

        if (stage == Stage.ExitOpen && player.transform.position.x > exit.position.x + 0.45f)
        {
            stage = Stage.Complete;
            StartCoroutine(WalkThroughExit());
            return;
        }

        OfferUseTargets();
        if (UpdateRopeAim())
            return;
        if (GameInput.GetKeyDown(KeyCode.E))
            Interact();
    }

    // What a tap on the phone may use right now: the same choices Interact makes.
    private void OfferUseTargets()
    {
        if (moving || motion.Busy)
            return;
        if (!haveRod && stage == Stage.KeyBehindGate && NearRope())
        {
            if (sheetRope != null) GameInput.OfferUse(sheetRope.Grip, 0.35f);
            else GameInput.OfferUse(rod);
        }
        else if (stage == Stage.KeyWithinReach && Near(key, 0.72f))
            GameInput.OfferUse(key);
        else if (stage == Stage.GateOpen && Near(exit, 1f) && !ExitHandledExternally)
            GameInput.OfferUse(exit);
    }

    // The prisoner keeps walking through the open door while the screen fades,
    // instead of vanishing on the threshold. The corridor picks him up stepping out of its cell-block door.
    private IEnumerator WalkThroughExit()
    {
        player.SetDoorwayWalk(true);
        motion.EndAction();
        motion.Face(1f);
        Transform actor = player.transform;
        Vector3 from = actor.position;
        Vector3 to = from + Vector3.right * 1.4f;
        const float duration = 0.9f;
        bool handedOver = false;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            player.PlaceInDoorway(Vector3.Lerp(from, to, elapsed / duration), actor.rotation, stepping: true);
            if (!handedOver && elapsed > 0.3f)
                handedOver = HandOver();
            yield return null;
        }
        player.PlaceInDoorway(to, actor.rotation);
        if (!handedOver)
            HandOver();
    }

    private static bool HandOver()
    {
        if (GameManager.Instance != null && Application.CanStreamedLevelBeLoaded(GameManager.CorridorScene))
            GameManager.Instance.CompleteCurrentLevel();
        return true;
    }

    private void Wander()
    {
        if (wanderDuration > 0f)
        {
            wanderTime += Time.deltaTime;
            if (wanderTime < wanderDuration)
            {
                SetMouseStride(wanderStart, wanderTarget, wanderTime, wanderDuration);
                return;
            }

            SetMouseStride(wanderStart, wanderTarget, wanderDuration, wanderDuration);
            wanderDuration = 0f;
            nextWander = Time.time + Random.Range(0.65f, 2.1f);
        }

        if (Time.time < nextWander)
            return;

        wanderStart = mouse.position;
        const float groundLane = 0.64f;
        var plane = new Plane(Vector3.forward, new Vector3(0f, 0f, groundLane));
        float nearGrate = gate.position.x + 0.62f;
        float farSide = exit.position.x - 0.75f;
        float preferred = Mathf.Max(player.transform.position.x + 1.5f, nearGrate) + Random.Range(0.1f, 1.3f);
        Ray left = levelCamera.ViewportPointToRay(new Vector3(0.21f, 0.35f, 0f));
        Ray right = levelCamera.ViewportPointToRay(new Vector3(0.78f, 0.35f, 0f));
        if (plane.Raycast(left, out float leftDistance) && plane.Raycast(right, out float rightDistance))
            preferred = Mathf.Clamp(preferred, left.GetPoint(leftDistance).x, right.GetPoint(rightDistance).x);
        float x = Mathf.Clamp(preferred, nearGrate, farSide);
        wanderTarget = new Vector3(x, 0f, Random.Range(0.44f, 0.71f));
        float distance = Vector3.Distance(wanderStart, wanderTarget);
        wanderDuration = Mathf.Max(0.30f, distance / Mathf.Lerp(1.20f, 2.9f, Mathf.Clamp01(distance / 4f)));
        wanderTime = 0f;
        mouseMotion.Run(wanderTarget - wanderStart);
    }

    private void LateUpdate()
    {
        mouseMotion.Tick(Time.deltaTime);
        if (sheetRope != null)
            return;
        if (liftingRod)
            rod.position = motion.HandPosition - rod.TransformVector(rodGripLocal);
        else if (haveRod && !rodInUse)
            CarryRod();
    }

    private void CarryRod()
    {
        float side = motion.Facing;
        Vector3 grip = motion.HandPosition;
        if (motion.OccupiesHand)
            grip = player.transform.position + new Vector3(-side * 0.20f, -0.03f, 0.24f);
        float tilt = motion.OccupiesHand ? 108f : 82f;
        rod.rotation = Quaternion.Euler(0f, 0f, side > 0f ? tilt : 180f - tilt);
        rod.position = grip - rod.TransformVector(new Vector3(-0.27f, 0f, 0f));
    }

    private void Interact()
    {
        if (moving || motion.Busy)
            return;

        if (!haveRod && stage == Stage.KeyBehindGate && NearRope())
        {
            StartCoroutine(PickUpRod());
            return;
        }

        if (stage == Stage.KeyBehindGate && haveRod && Near(gate, 1f))
            StartCoroutine(PullKey());
        else if (stage == Stage.KeyWithinReach && Near(key, 0.72f))
            StartCoroutine(PickUpKeyAndOpenGate());
        else if (stage == Stage.GateOpen && Near(exit, 1f) && !ExitHandledExternally)
            StartCoroutine(Open(exit, -100f, Stage.ExitOpen));
    }

    // The guard event's way out: the prisoner pushes the unlocked door open (slowly), then the scene
    // ends as before once he walks through it.
    public IEnumerator OpenExitDoor(float seconds)
    {
        yield return Open(exit, -100f, Stage.ExitOpen, seconds);
    }

    // Straight into the walk through the open door and the hand-over to the corridor.
    public void LeaveThroughExit()
    {
        if (stage == Stage.Complete)
            return;
        stage = Stage.Complete;
        StartCoroutine(WalkThroughExit());
    }

    // Retry from the checkpoint: the gate puzzle is already solved. The gate stands open, the key is used,
    // the mouse has gone, and the prisoner stands just through the gate.
    public void RestoreGateOpen(Vector3 standAt, int facing)
    {
        stage = Stage.GateOpen;
        haveRod = false;
        moving = false;
        gate.rotation = Quaternion.AngleAxis(100f, Vector3.up) * gate.rotation;
        if (gateBlocker != null)
            gateBlocker.enabled = false;
        key.gameObject.SetActive(false);
        mouse.gameObject.SetActive(false);
        if (followCamera != null)
            followCamera.StopFramingSubject();
        var body = player.GetComponent<Rigidbody>();
        float fromX = body.position.x;
        body.position = standAt;
        player.transform.position = standAt;
        motion.Face(facing);
        Physics.SyncTransforms();
        // Start the follow camera on him instead of panning across the cell.
        if (levelCamera != null)
            levelCamera.transform.position += Vector3.right * (standAt.x - fromX);
    }

    private IEnumerator PickUpRod()
    {
        if (sheetRope != null)
        {
            yield return PickUpSheetRope();
            yield break;
        }
        moving = true;
        rodInUse = true;
        Vector3 grip = rod.TransformPoint(new Vector3(-0.27f, 0f, 0f));
        motion.Face(grip.x - player.transform.position.x);
        motion.PlayLibraryGesture(CellAnimationLibrary.Motion.FloorPickup, 1.08f);
        yield return motion.Reach(18f, 36f, 0.31f);
        grip = RodGrip(-0.27f);
        Vector3 pickedGrip = rod.InverseTransformPoint(grip);
        rodGripLocal = pickedGrip;
        for (float elapsed = 0f; elapsed < 0.21f; elapsed += Time.deltaTime)
        {
            motion.SetHandTarget(grip, Mathf.SmoothStep(0f, 1f, elapsed / 0.21f));
            yield return null;
        }

        motion.SetHandTarget(grip, 1f);
        yield return null;
        motion.SetFloorRodActive(false);
        liftingRod = true;
        Quaternion floorRotation = rod.rotation;
        float facing = motion.Facing;
        Quaternion upright = Quaternion.Euler(0f, 0f, facing > 0f ? 82f : 98f);
        StartCoroutine(motion.Reach(42f, 0f, 0.54f));
        for (float elapsed = 0f; elapsed < 0.54f; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / 0.54f);
            motion.SetHandTarget(grip, 1f - t);
            rod.rotation = Quaternion.Slerp(floorRotation, upright, t);
            rodGripLocal = Vector3.Lerp(pickedGrip, Vector3.left * 0.27f, t);
            yield return null;
        }

        haveRod = true;
        liftingRod = false;
        rodInUse = false;
        motion.SetCarryingRod(true);
        motion.EndAction();
        moving = false;
    }

    private bool NearRope() => sheetRope != null
        ? Mathf.Abs(player.transform.position.x - sheetRope.Grip.x) < 0.72f
        : Near(rod, 0.75f);

    private IEnumerator PickUpSheetRope()
    {
        moving = true;
        Vector3 grip = sheetRope.Grip;
        Vector3 aisle = player.transform.position;
        Quaternion aisleRotation = player.transform.rotation;
        Vector3 atBunk = new Vector3(grip.x - 0.18f, aisle.y, grip.z - 0.36f);
        player.SetDoorwayWalk(true);
        motion.Face(1f);
        yield return StepToRope(atBunk, Quaternion.Euler(0f, -90f, 0f));
        motion.Face(1f);

        const float pickupSeconds = 1.20f;
        const float reach = 0.54f;
        if (prisoner != null)
            prisoner.PlayActionSegment("PickUpRod", 61f, pickupSeconds);
        else
            motion.PlayLibraryGesture(CellAnimationLibrary.Motion.FloorPickup, 0.69f);
        StartCoroutine(motion.Reach(16f, 38f, reach));
        for (float elapsed = 0f; elapsed < reach; elapsed += Time.deltaTime)
        {
            motion.SetHandTarget(prisoner != null ? prisoner.WristForGrip(grip) : grip,
                Mathf.SmoothStep(0f, 1f, elapsed / reach));
            yield return null;
        }
        motion.SetHandTarget(prisoner != null ? prisoner.WristForGrip(grip) : grip, 1f);
        yield return null;
        sheetRope.Grab();
        for (float elapsed = 0f; elapsed < pickupSeconds - reach; elapsed += Time.deltaTime)
        {
            motion.SetHandTarget(prisoner != null ? prisoner.WristForGrip(grip) : grip,
                1f - Mathf.SmoothStep(0f, 1f, elapsed / 0.24f));
            yield return null;
        }
        haveRod = true;
        motion.SetCarryingRod(true);
        prisoner?.FinishActionSegment();
        motion.EndAction();
        yield return StepToRope(aisle, aisleRotation);
        player.SetDoorwayWalk(false);
        moving = false;
    }

    private IEnumerator StepToRope(Vector3 destination, Quaternion facing)
    {
        Vector3 from = player.transform.position;
        Quaternion rotation = player.transform.rotation;
        float duration = Mathf.Clamp(Vector3.Distance(from, destination) / 1.35f, 0.25f, 0.55f);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            player.PlaceInDoorway(Vector3.Lerp(from, destination, t), Quaternion.Slerp(rotation, facing, t), stepping: true);
            yield return null;
        }
        player.PlaceInDoorway(destination, facing);
    }

    private IEnumerator PickUpKeyAndOpenGate()
    {
        moving = true;
        var blade = FindHeldKeyPart("Gate key | milled blade");
        var bow = FindHeldKeyPart("Gate key | open bow");
        Vector3 grip = bow != null ? bow.bounds.center : key.position;
        Vector3 bladeEnd = grip + Vector3.down * 0.24f;
        if (blade != null)
        {
            Vector3 direction = (blade.bounds.center - grip).normalized;
            Vector3 extent = blade.bounds.extents;
            float fromCenter = Vector3.Dot(extent, new Vector3(Mathf.Abs(direction.x), Mathf.Abs(direction.y), Mathf.Abs(direction.z)));
            bladeEnd = blade.bounds.center + direction * fromCenter * 0.88f;
        }
        Vector3 localGrip = key.InverseTransformPoint(grip);
        Vector3 localTip = key.InverseTransformPoint(bladeEnd);

        motion.Face(key.position.x - player.transform.position.x);
        motion.PlayLibraryGesture(CellAnimationLibrary.Motion.FloorPickup, 0.55f);
        yield return motion.Reach(-25f, 34f, 0.25f);
        Transform palm = prisoner != null ? prisoner.KeySocket : null;
        if (palm != null)
        {
            yield return Move(key, palm.position - key.TransformVector(localGrip), 0.20f, 0.08f);
            key.SetParent(palm, true);
        }
        else
        {
            yield return Move(key, motion.HandPosition - key.TransformVector(localGrip), 0.20f, 0.08f);
        }
        motion.EndAction();

        Vector3 from = player.transform.position;
        Quaternion lane = player.transform.rotation;
        Vector3 stance = new Vector3(gateBlocker.bounds.min.x - 0.50f, from.y, gateLock.position.z - 0.14f);
        player.SetDoorwayWalk(true);
        motion.Face(1f);
        yield return StepToRope(stance, lane);
        yield return FaceDoor(gateLock);

        key.SetParent(null, true);
        Vector3 inward = gate.right;
        Vector3 socket = gateLock.Find("Key slot") is Transform slot ? slot.position : gateLock.position - inward * 0.067f;
        Quaternion startRotation = key.rotation;
        Quaternion aligned = Quaternion.FromToRotation(key.TransformVector(localTip - localGrip), inward) * startRotation;
        Quaternion wrist = prisoner != null ? prisoner.RightWristRotation : Quaternion.identity;
        Vector3 startTip = key.TransformPoint(localTip);
        const float insert = 0.47f;
        for (float elapsed = 0f; elapsed < insert; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / insert);
            Vector3 tip = Vector3.Lerp(startTip, socket - inward * 0.10f, t);
            SetKeyInHand(tip, Quaternion.Slerp(startRotation, aligned, t), localTip, localGrip, wrist);
            yield return null;
        }
        for (float elapsed = 0f; elapsed < 0.19f; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / 0.19f);
            SetKeyInHand(socket + inward * Mathf.Lerp(-0.10f, 0.034f, t), aligned, localTip, localGrip, wrist);
            yield return null;
        }
        for (float elapsed = 0f; elapsed < 0.30f; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / 0.30f);
            Quaternion turn = Quaternion.AngleAxis(t * 48f, inward);
            SetKeyInHand(socket + inward * 0.034f, turn * aligned, localTip, localGrip, turn * wrist);
            yield return null;
        }
        effects.Play(grateUnlock, 0.62f);
        Quaternion turned = Quaternion.AngleAxis(48f, inward);
        for (float elapsed = 0f; elapsed < 0.40f; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / 0.40f);
            Vector3 tip = socket + inward * Mathf.Lerp(0.034f, -0.32f, t) + Vector3.down * (0.24f * t);
            SetKeyInHand(tip, Quaternion.Slerp(turned * aligned, startRotation, t * t), localTip, localGrip,
                Quaternion.Slerp(turned * wrist, wrist, t));
            yield return null;
        }
        key.gameObject.SetActive(false);
        prisoner?.ClearPropGrips();
        motion.EndAction();
        yield return Open(gate, 100f, Stage.GateOpen);
        motion.EndAction();
        yield return StepToRope(new Vector3(stance.x, from.y, from.z), lane);
        player.SetDoorwayWalk(false);
        moving = false;
    }

    private Renderer FindHeldKeyPart(string prefix)
    {
        foreach (Renderer part in key.GetComponentsInChildren<Renderer>())
            if (part.enabled && part.name.StartsWith(prefix))
                return part;
        return null;
    }

    private void SetKeyInHand(Vector3 tip, Quaternion rotation, Vector3 localTip, Vector3 localGrip, Quaternion wrist)
    {
        key.rotation = rotation;
        key.position = tip - key.TransformVector(localTip);
        Vector3 palm = key.TransformPoint(localGrip);
        Vector3 outside = -gate.right;
        Vector3 face = gateLock.position + outside * 0.062f;
        palm += outside * Mathf.Max(0f, 0.095f - Vector3.Dot(palm - face, outside));
        if (prisoner != null)
            prisoner.SetPropGrips(default, prisoner.KeyWristForGrip(palm), 0f, 1f, wrist);
        else
            motion.SetHandTarget(palm, 1f);
    }

    private IEnumerator PullKey()
    {
        if (sheetRope != null)
        {
            yield return PullKeyWithSheetRope();
            yield break;
        }
        moving = true;
        rodInUse = true;
        motion.Face(1f);
        motion.PlayLibraryGesture(CellAnimationLibrary.Motion.Push, 1.6f);
        yield return motion.Reach(32f, 36f, 0.31f);
        Vector3 grip = motion.HandPosition;
        Vector3 keyOnFloor = key.position;
        Vector3 direction = (keyOnFloor - grip).normalized;
        Vector3 stowed = grip + direction * 0.44f;
        hookHandHome = grip;
        hookTipHome = stowed;
        hookReach = Vector3.Distance(stowed, keyOnFloor);
        yield return TurnRodToward(stowed, direction);
        yield return SlideHook(stowed, keyOnFloor + Vector3.up * 0.17f, direction, 0.40f);
        yield return SlideHook(keyOnFloor + Vector3.up * 0.17f, keyOnFloor, direction, 0.19f);
        effects.Play(keyRattle, 0.32f);
        yield return new WaitForSeconds(0.25f);
        Vector3 retrieved = new Vector3(gate.position.x - 0.65f, keyOnFloor.y, 0.20f);
        Quaternion keyRest = key.rotation;
        const float dragDuration = 0.76f;
        effects.Play(keyScrape, 0.44f);
        for (float elapsed = 0f; elapsed < dragDuration; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / dragDuration);
            PlaceDraggedKey(Vector3.Lerp(keyOnFloor, retrieved, t),
                Quaternion.AngleAxis(Mathf.Sin(elapsed * 41f) * (1f - t) * 5f, Vector3.up) * keyRest);
            PlaceHook(key.position, direction);
            yield return null;
        }

        PlaceDraggedKey(retrieved, keyRest);
        PlaceHook(retrieved, direction);
        motion.SetHandTarget(Vector3.zero, 0f);
        yield return DiscardRod();
        rodInUse = false;
        stage = Stage.KeyWithinReach;
        motion.EndAction();
        moving = false;
    }

    private bool UpdateRopeAim()
    {
        bool canAim = sheetRope != null && haveRod && !moving && stage == Stage.KeyBehindGate && Near(gate, 1f) &&
                      (bread == null || !bread.IsHoldingPiece);
        if (!canAim)
        {
            EndRopeAim();
            return false;
        }
        GameInput.RequestAim();
        if (GameInput.GetMouseButtonDown(0))
            aimingRope = true;
        if (!aimingRope)
            return false;

        Vector3 ring = RopeKeyContact;
        var targetPlane = new Plane(Vector3.forward, ring);
        Ray ray = levelCamera.ScreenPointToRay(GameInput.mousePosition);
        Vector3 point = targetPlane.Raycast(ray, out float distance) ? ray.GetPoint(distance) : ring;
        point.y = Mathf.Max(ring.y, point.y);
        Vector3 grip = motion.HandPosition;
        point = grip + Vector3.ClampMagnitude(point - grip, sheetRope.Length - 0.10f);
        motion.SetAim(point - grip, true);
        bread?.ShowAimDot(point);

        if (GameInput.GetMouseButtonUp(0))
        {
            EndRopeAim();
            StartCoroutine(PullKeyWithSheetRope(point));
        }
        return true;
    }

    private void EndRopeAim()
    {
        if (!aimingRope) return;
        aimingRope = false;
        bread?.HideAimDot();
        motion.SetAim(Vector3.zero, false);
    }

    private IEnumerator PullKeyWithSheetRope(Vector3? aimedPoint = null)
    {
        moving = true;
        motion.Face(1f);
        yield return motion.Reach(25f, 11f, 0.19f);
        Vector3 hand = motion.HandPosition;
        Vector3 windup = hand + new Vector3(-0.19f, 0.32f, 0.31f);
        Vector3 cast = hand + new Vector3(0.36f, 0.20f, 0.42f);
        Vector3 startOfKnot = sheetRope.End;

        // The left hand gathers the weighted knot while the right holds the tail.
        const float gatherSeconds = 0.48f;
        for (float elapsed = 0f; elapsed < gatherSeconds; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / gatherSeconds);
            SetHaulingHands(Vector3.Lerp(prisoner.GripPoint(true), windup, t), hand);
            sheetRope.GuideEnd(Vector3.Lerp(startOfKnot, prisoner.GripPoint(true), t));
            yield return null;
        }

        Vector3 contact = RopeKeyContact;
        Vector3 target = aimedPoint ?? contact;
        bool caughtKey = Vector3.Distance(target, contact) <= 0.36f;
        if (caughtKey) target = WeightedKeyContact;
        target.y = Mathf.Max(target.y, 0.115f);
        const float swingSeconds = 0.18f;
        for (float elapsed = 0f; elapsed < swingSeconds; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / swingSeconds);
            SetHaulingHands(Vector3.Lerp(windup, cast, t), hand);
            sheetRope.GuideEnd(prisoner.GripPoint(true));
            yield return null;
        }

        // The knot leaves the hand with a throwing velocity, then gravity brings it to the ring.
        Vector3 release = prisoner.GripPoint(true);
        float flight = Mathf.Clamp(Vector3.Distance(release, target) / 7.4f, 0.33f, 0.58f);
        Vector3 throwVelocity = (target - release - 0.5f * Physics.gravity * flight * flight) / flight;
        for (float elapsed = 0f; elapsed < flight; elapsed += Time.deltaTime)
        {
            sheetRope.GuideEnd(release + throwVelocity * elapsed + 0.5f * Physics.gravity * (elapsed * elapsed));
            SetHaulingHands(cast, hand, 1f - Mathf.SmoothStep(0f, 1f, elapsed / (flight * 0.82f)));
            yield return null;
        }
        if (!caughtKey)
        {
            sheetRope.GuideEnd(null);
            prisoner.ClearPropGrips();
            motion.EndAction();
            moving = false;
            yield break;
        }
        sheetRope.GuideEnd(WeightedKeyContact);
        effects.Play(keyRattle, 0.32f);

        Vector3 start = key.position;
        Vector3 retrieved = new Vector3(gate.position.x - 0.65f, start.y, 0.20f);
        Vector3 clearOfGate = new Vector3(gate.position.x - 0.42f, start.y,
            Mathf.Max(start.z, gateBlocker.bounds.max.z + 0.32f));
        Quaternion rest = key.rotation;
        const int strokes = 6;
        const float strokeSeconds = 0.36f;
        for (int stroke = 0; stroke < strokes; stroke++)
        {
            bool leftPulls = stroke % 2 == 0;
            effects.Play(keyScrape, 0.28f);
            for (float elapsed = 0f; elapsed < strokeSeconds; elapsed += Time.deltaTime)
            {
                float phase = elapsed / strokeSeconds;
                float pull = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.11f, 0.91f, phase));
                float progress = (stroke + pull) / strokes;
                Vector3 fore = hand + new Vector3(0.32f, 0.08f, 0.17f);
                Vector3 aft = hand + new Vector3(-0.16f, -0.055f, 0.04f);
                Vector3 pulling = Vector3.Lerp(fore, aft, pull);
                Vector3 reaching = Vector3.Lerp(aft, fore, pull) + Vector3.up * (Mathf.Sin(phase * Mathf.PI) * 0.14f);
                Vector3 left = leftPulls ? pulling : reaching;
                Vector3 right = leftPulls ? reaching : pulling;
                // Keep the two forearms separated as the hands pass at the rope.
                left.z += 0.11f * Mathf.Sin(phase * Mathf.PI);
                right.z -= 0.08f * Mathf.Sin(phase * Mathf.PI);
                SetHaulingHands(left, right);
                sheetRope.Reel(leftPulls, progress);

                Vector3 position = progress < 0.62f
                    ? Vector3.Lerp(start, clearOfGate, progress / 0.62f)
                    : Vector3.Lerp(clearOfGate, retrieved, (progress - 0.62f) / 0.38f);
                Quaternion swivel = Quaternion.Euler(0f, Mathf.Sin(phase * Mathf.PI) * (leftPulls ? 7f : -7f), 0f);
                PlaceDraggedKey(position, swivel * rest);
                sheetRope.GuideEnd(WeightedKeyContact);
                yield return null;
            }
        }
        PlaceDraggedKey(retrieved, rest);
        sheetRope.Reel(false, 1f);
        sheetRope.FinishReeling();
        hand = prisoner.GripPoint(false);
        prisoner.ClearPropGrips();

        // The loop has come back with the keys. Unhook it so the slack falls while the fist still holds the other end.
        sheetRope.GuideEnd(null);

        Vector3 drop = hand + new Vector3(-0.23f, -0.16f, -0.11f);
        yield return MoveRopeHand(hand, drop, 0.30f);
        sheetRope.Release(new Vector3(-0.38f, -0.22f, -0.12f));
        haveRod = false;
        motion.SetCarryingRod(false);
        for (float elapsed = 0f; elapsed < 0.23f; elapsed += Time.deltaTime)
        {
            motion.SetHandTarget(drop, 1f - Mathf.SmoothStep(0f, 1f, elapsed / 0.23f));
            yield return null;
        }
        motion.EndAction();
        stage = Stage.KeyWithinReach;
        moving = false;
    }

    private Vector3 WeightedKeyContact => RopeKeyContact + new Vector3(-0.075f, 0.095f, 0f);

    private void SetHaulingHands(Vector3 left, Vector3 right, float leftWeight = 1f)
    {
        prisoner.SetPropGrips(prisoner.LeftWristForGrip(left), prisoner.WristForGrip(right), leftWeight);
    }

    private Vector3 RopeKeyContact => keyRing != null ? keyRing.bounds.center : key.position;

    private IEnumerator MoveRopeHand(Vector3 from, Vector3 to, float seconds)
    {
        for (float elapsed = 0f; elapsed < seconds; elapsed += Time.deltaTime)
        {
            motion.SetHandTarget(Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / seconds)), 1f);
            yield return null;
        }
        motion.SetHandTarget(to, 1f);
    }

    private void PlaceDraggedKey(Vector3 position, Quaternion rotation)
    {
        if (keyFall != null)
            keyFall.PlaceOnFloor(position, rotation);
        else
            key.SetPositionAndRotation(position, rotation);
    }

    private IEnumerator TurnRodToward(Vector3 tip, Vector3 direction)
    {
        Vector3 start = rod.position;
        Quaternion startRotation = rod.rotation;
        PlaceHook(tip, direction);
        Vector3 target = rod.position;
        Quaternion targetRotation = rod.rotation;
        yield return BlendRod(start, startRotation, target, targetRotation, 0.27f, true);
    }

    private IEnumerator DiscardRod()
    {
        haveRod = false;
        motion.SetCarryingRod(false);
        StartCoroutine(motion.Reach(-22f, 4f, 0.30f));
        Vector3 release = new Vector3(gate.position.x - 1.65f, 0.53f, -0.44f);
        Quaternion rotation = Quaternion.Euler(0f, 40f, 11f);
        yield return BlendRod(rod.position, rod.rotation, release, rotation, 0.23f);

        var shaft = rod.gameObject.AddComponent<BoxCollider>();
        shaft.size = new Vector3(0.81f, 0.05f, 0.075f);
        var rodBody = rod.gameObject.AddComponent<Rigidbody>();
        rodBody.mass = 0.85f;
        rodBody.linearDamping = 0.55f;
        rodBody.angularDamping = 1.7f;
        rodBody.interpolation = RigidbodyInterpolation.Interpolate;
        rodBody.collisionDetectionMode = CollisionDetectionMode.Continuous;
        Physics.IgnoreCollision(shaft, player.GetComponent<Collider>());
        rodBody.linearVelocity = new Vector3(-0.86f, 0.15f, -0.16f);
        rodBody.angularVelocity = new Vector3(0.35f, 0.7f, -1.5f);
        yield return new WaitForSeconds(0.30f);
        motion.SetFloorRodActive(true);
    }

    private IEnumerator BlendRod(Vector3 start, Quaternion from, Vector3 end, Quaternion to, float duration, bool holdingHook = false)
    {
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            rod.SetPositionAndRotation(Vector3.Lerp(start, end, t), Quaternion.Slerp(from, to, t));
            if (holdingHook)
                TrackHookHand(hookTipHome);
            yield return null;
        }

        rod.SetPositionAndRotation(end, to);
    }

    private IEnumerator SlideHook(Vector3 start, Vector3 finish, Vector3 direction, float duration)
    {
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            PlaceHook(Vector3.Lerp(start, finish, t), direction);
            yield return null;
        }

        PlaceHook(finish, direction);
    }

    private void PlaceHook(Vector3 tip, Vector3 direction)
    {
        rod.rotation = Quaternion.FromToRotation(Vector3.right, direction);
        rod.position = tip - rod.TransformVector(new Vector3(0.40f, 0.11f, 0f));
        TrackHookHand(tip);
    }

    private void TrackHookHand(Vector3 tip)
    {
        Vector3 axis = rod.right;
        float extension = Mathf.Clamp01(Vector3.Dot(tip - hookTipHome, axis) / Mathf.Max(hookReach, 0.01f));
        Vector3 reach = hookHandHome + axis * (extension * 0.60f);
        float grip = Mathf.Clamp(rod.InverseTransformPoint(reach).x, -0.39f, 0.29f);
        motion.SetHandTarget(RodGrip(grip), 1f);
    }

    private Vector3 RodGrip(float preferred)
    {
        return motion.GripWithinReach(rod.TransformPoint(new Vector3(-0.39f, 0f, 0f)),
            rod.TransformPoint(new Vector3(0.29f, 0f, 0f)), rod.TransformPoint(new Vector3(preferred, 0f, 0f)));
    }

    private Vector3 DoorPalm(Transform door, Vector3 contact)
    {
        var slab = door.GetComponent<BoxCollider>();
        if (slab == null) return contact;
        bool ironGate = door == gate;
        Vector3 normal = ironGate ? door.right : door.forward;
        Vector3 center = door.TransformPoint(slab.center);
        if (Vector3.Dot(player.transform.position - center, normal) < 0f) normal = -normal;
        float halfDepth = ironGate ? slab.size.x * door.lossyScale.x * 0.5f : slab.size.z * door.lossyScale.z * 0.5f;
        Vector3 palm = contact + normal * 0.075f;
        palm += normal * Mathf.Max(0f, halfDepth + 0.095f - Vector3.Dot(palm - center, normal));
        return prisoner != null ? prisoner.WristForGrip(palm) : palm;
    }

    private IEnumerator Open(Transform door, float angle, Stage next, float duration = 0.56f)
    {
        moving = true;
        Collider blocker = door.GetComponent<Collider>();
        Quaternion closed = door.rotation;
        Quaternion open = Quaternion.AngleAxis(angle, Vector3.up) * closed;
        Transform handle = door == gate ? gateLock : door.Find("Handle");
        yield return FaceDoor(handle != null ? handle : door);
        if (door == exit && handle != null)
        {
            motion.PlayLibraryGesture(CellAnimationLibrary.Motion.Interact, 0.32f);
            yield return motion.Reach(58f, 0f, 0.22f);
            motion.SetHandTarget(DoorPalm(door, handle.position), 1f);
            yield return new WaitForSeconds(0.10f);
        }

        motion.PlayLibraryGesture(CellAnimationLibrary.Motion.Push, duration);
        if (door == exit)
            effects.Play(doorOpen, 0.60f);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = elapsed / duration;
            door.rotation = Quaternion.Slerp(closed, open, Mathf.SmoothStep(0f, 1f, t));
            if (handle != null)
                motion.SetHandTarget(DoorPalm(door, handle.position),
                    1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.10f, 0.38f, t)));
            yield return null;
        }

        motion.SetHandTarget(Vector3.zero, 0f);
        if (door == exit)
            motion.EndAction();
        door.rotation = open;
        blocker.enabled = false;
        stage = next;
        moving = false;
        if (next == Stage.GateOpen)
            GateOpened?.Invoke();
    }

    private IEnumerator FaceDoor(Transform contact)
    {
        Transform actor = player.transform;
        float side = Vector3.Dot(contact.position - actor.position, actor.right);
        motion.Face(side);
        Vector3 direction = actor.right * motion.Facing;
        // A step back into the interaction stance can have left the model facing away.
        if (prisoner != null && Vector3.Dot(prisoner.transform.forward, direction) < 0.98f)
            yield return motion.Reach(0f, 0f, 0.22f);
    }

    private static IEnumerator Move(Transform target, Vector3 destination, float duration, float arc = 0f)
    {
        Vector3 start = target.position;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = elapsed / duration;
            target.position = Vector3.Lerp(start, destination, t) + Vector3.up * (4f * arc * t * (1f - t));
            yield return null;
        }

        target.position = destination;
    }

    private bool Near(Transform target, float distance)
    {
        return Mathf.Abs(player.transform.position.x - target.position.x) <= distance;
    }

    private static void RestartPreview()
    {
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

    private void OnGUI()
    {
        if (!SideViewPlayer.CanReadInput || motion.WakingUp)
            return;

        string prompt = null;
        if (stage == Stage.Complete)
            prompt = "Cell complete.  R - Restart";
        else if (!moving && stage == Stage.GateOpen && Near(exit, 1f) && !ExitHandledExternally)
            prompt = "E - Open door";
        else if (!moving && stage == Stage.KeyWithinReach && Near(key, 0.72f))
            prompt = "E - Pick up the keys and unlock gate";
        else if (!moving && stage == Stage.KeyBehindGate && Near(gate, 1f))
            prompt = haveRod && sheetRope != null ? "Hold left mouse to aim. Release to cast.  E - Quick cast"
                : haveRod ? "E - Snag the keys with the rope" : "There is a sheet rope under the bunk.";
        else if (!haveRod && stage == Stage.KeyBehindGate && NearRope())
            prompt = "E - Take the sheet rope    Hold Ctrl - Crouch";
        else if (bread != null && bread.IsHoldingPiece)
            prompt = "Hold left mouse to aim. Release to throw.";
        else if (bread != null && bread.IsNearTable() && stage == Stage.FindBread)
            prompt = bread.HasBread ? "E - Eat bread    Q - Take bread to throw" : "No bread left.  R - Restart";
        else if (bread != null && !bread.HasBread && !bread.ThrowInProgress && stage == Stage.FindBread)
            prompt = "No bread left.  R - Restart";
        else if (stage == Stage.FindBread && Near(gate, 1f))
            prompt = "Locked. The keys hang beyond the bars.";

        if (prompt != null)
            KeyHints.Draw(prompt);
    }

    private void OnDestroy()
    {
        mouseMotion?.Release();
    }
}
