using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Night corridor: slip past the torch patrol, push the service cart onto the floor plate
// to hold the gate open, and leave through the kitchen door.
// Seen in the torch for about a second, the guard drops his round and runs the prisoner down; caught,
// he is beaten, the screen goes black and he is back at the last save (level start or the held gate).
[DefaultExecutionOrder(50)]
public sealed class PassageEscape : MonoBehaviour
{
    [SerializeField] private SideViewPlayer player;
    [SerializeField] private PassagePatrol guard;
    [SerializeField] private ServiceCart cart;
    [SerializeField] private PlateGate gate;
    [SerializeField] private Transform exit;
    [SerializeField] private KitchenPassageDoor kitchenDoor;
    [SerializeField] private DetectionMeter meter;
    [SerializeField] private DetectionVignette vignette;
    [SerializeField] private float pushSpeed = 2.2f;
    [SerializeField] private float noisySpeed = 1.75f;
    [SerializeField] private float hearing = 10f;
    [SerializeField] private float exposureFall = 1.6f;
    [SerializeField] private float suspicious = 0.38f;
    [SerializeField] private float closeRange = 2.4f;
    [Header("Chase and beating")]
    [Tooltip("Seconds in the beam before the guard gives chase.")]
    [SerializeField, Min(0.1f)] private float spotSeconds = 1.1f;
    [Tooltip("Guard run speed, m/s. Faster than the prisoner's 3.5 walk, so running away only buys time.")]
    [SerializeField, Min(0.5f)] private float chaseSpeed = 4.6f;
    [SerializeField] private float chaseStartDelay = 0.35f;
    [SerializeField] private float catchRange = 0.95f;
    [SerializeField, Min(1)] private int kicks = 3;
    [SerializeField] private float kickInterval = 0.75f;
    [SerializeField] private float kickReach = 0.7f;
    [Tooltip("Pose on the floor: a state of the prisoner animator held at a normalized time, turned and lowered.")]
    [SerializeField] private string downState = "WakeUp";
    [SerializeField, Range(0f, 1f)] private float downTime = 0f;
    [Tooltip("Turn of the held pose; at yaw 0 the head points to +X. He falls away from the guard.")]
    [SerializeField] private Vector3 lieRotation = Vector3.zero;
    [Tooltip("The clip lies on a bed: bring the body down to the floor and back onto the lane (at yaw 0).")]
    [SerializeField] private Vector3 lieOffset = new Vector3(0f, -0.5f, 0.52f);

    private CellMotion motion;
    private PrisonerAnimatorBridge prisoner;
    private Rigidbody body;
    private Transform view;
    private Vector3 start;
    private Vector3 checkpoint;
    private float checkpointCart;
    private bool checkpointGate;
    private bool holding;
    private int side = 1;
    private bool escaped;
    private bool enteringKitchen;
    private float exposure;
    private float lostTime;
    private float noteTime;
    private float heardCooldown;
    private string note;
    private bool sawStart;
    private bool everHeld;
    private float holdOffset;
    private PrisonAmbience ambience;
    private PrisonSfx riserSound;
    private AudioClip detectionRiser;
    private bool riserTriggered;
    private PrisonSfx hitSound;
    private AudioClip[] hitClips;
    private AudioClip[] fallClips;
    private int nextHit;
    private bool guardChasing;
    private float guardX;
    private float chaseDelay;
    private bool beaten;

    private float Grip => cart.HalfLength + 0.34f;

    // Set by CorridorCollapse once the technical corridor gives way: no stealth, no cart, it owns the prompts.
    public bool ChaseActive { get; set; }

    public void FailChase(string reason) => Fail(reason, caught: false);

    private void Awake()
    {
        useGUILayout = false;
        motion = player.GetComponent<CellMotion>();
        prisoner = player.GetComponentInChildren<PrisonerAnimatorBridge>();
        body = player.GetComponent<Rigidbody>();
        if (Camera.main != null) view = Camera.main.transform;
        start = checkpoint = body.position;
        checkpointCart = cart.X;
        cart.IgnorePlayer(player.GetComponent<Collider>());
        // No suspicion ring over the guard: the red screen edge is the only warning.
        if (meter != null)
        {
            meter.Level = 0f;
            meter.enabled = false;
            meter = null;
        }
    }

    private void Start()
    {
        ambience = PrisonAmbience.Play(transform, ventilationLevel: 0.42f, tensionLevel: 0.28f);
        riserSound = PrisonSfx.Create(transform, "Detection riser");
        detectionRiser = PrisonSfx.Load("DetectionRiser");
        hitSound = PrisonSfx.Create(player.transform, "Beating");
        hitClips = PrisonSfx.LoadAll("Hits");
        fallClips = PrisonSfx.LoadAll("Landing");
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (enteringKitchen || !SideViewPlayer.CanReadInput) return;
        if (lostTime > 0f)
        {
            lostTime -= dt;
            if (lostTime <= 0f) Restore();
            return;
        }
        if (escaped)
        {
            if (GameInput.GetKeyDown(KeyCode.R))
            {
                checkpoint = start;
                checkpointCart = cart.Home.x;
                checkpointGate = false;
                Restore();
            }
            return;
        }

        noteTime -= dt;
        heardCooldown -= dt;
        if (beaten) return;
        if (ChaseActive)
        {
            guardChasing = false;   // the collapse owns the guard now
            Release();
            exposure = 0f;
            ResetRiser();
            if (meter != null) meter.Level = 0f;
            if (vignette != null) vignette.Level = 0f;
        }
        else
        {
            if (holding || NearHandle(out _)) GameInput.OfferUse(cart.transform);
            if (GameInput.GetKeyDown(KeyCode.E)) ToggleCart();
            if (holding) motion.SetHandTarget(cart.Handle(side), 1f);

            if (guardChasing) UpdateGuardChase(dt);
            else UpdateExposure(dt);
            if (lostTime > 0f || beaten) return;
        }

        if (gate.CartOnPlate && !checkpointGate)
        {
            checkpointGate = true;
            checkpoint = new Vector3(Mathf.Min(body.position.x, cart.X - Grip), start.y, start.z);
            checkpointCart = cart.X;
            Note("The gate holds   /   Checkpoint", 1.8f);
        }
        if (!sawStart && body.position.x > start.x + 3f) sawStart = true;
        if (body.position.x >= exit.position.x)
        {
            exposure = 0f;
            ResetRiser();
            if (meter != null) meter.Level = 0f;
            if (vignette != null) vignette.Level = 0f;
            Release();
            if (GameManager.Instance != null || Application.CanStreamedLevelBeLoaded(GameManager.KitchenScene))
                StartCoroutine(EnterKitchen());
            else
            {
                escaped = true;
                Freeze(true);
            }
        }
    }

    private IEnumerator EnterKitchen()
    {
        enteringKitchen = true;
        yield return kitchenDoor.Leave(player);
        var game = GameManager.Instance;
        if (game == null)
            yield return kitchenDoor.FadeOut();

        SceneManager.sceneLoaded += OnLeavingCorridor;
        if (game != null)
            game.CompleteCurrentLevel();
        else
            SceneManager.LoadSceneAsync(GameManager.KitchenScene);
    }

    private static void OnLeavingCorridor(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        SceneManager.sceneLoaded -= OnLeavingCorridor;
        if (scene.name == GameManager.KitchenScene)
            FindFirstObjectByType<FreezerEscape>()?.EnterFromCorridor();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSceneCallback()
    {
        SceneManager.sceneLoaded -= OnLeavingCorridor;
    }

    private void UpdateExposure(float dt)
    {
        bool crouched = player.Crouching;
        Vector3 target = player.transform.position + new Vector3(0f, crouched ? -0.06f : 0.44f, 0.20f);
        // A nearby standing player can also be seen outside the narrow beam.
        float toPlayer = player.transform.position.x - guard.transform.position.x;
        bool directlyAhead = !crouched && Mathf.Abs(toPlayer) < closeRange && toPlayer * guard.Forward.x > 0f;
        bool visible = guard.CanSeePlayer(target, body, directlyAhead);
        exposure = Mathf.MoveTowards(exposure, visible ? 1f : 0f, visible ? dt / spotSeconds : dt * exposureFall);

        // He looks harder at a shape that keeps showing in the beam.
        if (visible && exposure >= suspicious && heardCooldown <= 0f)
        {
            guard.Investigate(target);
            heardCooldown = 1.2f;
        }

        // A cart shoved at a walk rattles; pushed slowly from a crouch it stays quiet.
        if (holding && cart.Speed > noisySpeed && heardCooldown <= 0f
            && Mathf.Abs(guard.transform.position.x - cart.X) < hearing)
        {
            guard.Investigate(cart.transform.position + Vector3.up * 0.5f);
            heardCooldown = 2.2f;
            Note("The cart rattles", 1.2f);
        }

        if (vignette != null) vignette.Level = exposure;
        UpdateRiser();
        if (exposure >= 1f) StartGuardChase();
        else if (body.position.y < -0.15f) Fail("Watch your footing");
    }

    // He saw us: the round is over, he comes running.
    private void StartGuardChase()
    {
        guardChasing = true;
        guardX = guard.transform.position.x;
        chaseDelay = chaseStartDelay;
        Release();
        ambience.DuckTension(true);
        if (vignette != null) vignette.Level = 1f;
        guard.Chase(guardX, player.transform.position + Vector3.up * 1.0f);
    }

    private void UpdateGuardChase(float dt)
    {
        Vector3 target = player.transform.position + Vector3.up * 1.0f;
        float heroX = body.position.x;
        chaseDelay -= dt;
        if (chaseDelay <= 0f)
            guardX = Mathf.MoveTowards(guardX, heroX - Mathf.Sign(heroX - guardX) * catchRange * 0.8f, chaseSpeed * dt);
        guard.Chase(guardX, target);
        if (vignette != null) vignette.Level = 1f;
        if (Mathf.Abs(heroX - guardX) <= catchRange)
            StartCoroutine(Beating(Mathf.Sign(heroX - guardX)));
        else if (body.position.y < -0.15f) Fail("Watch your footing");
    }

    // Caught: one baton blow puts the prisoner on the floor, then the guard kicks him while he is down.
    // Blood on every blow, then a black screen and the last save.
    private IEnumerator Beating(float side)
    {
        beaten = true;
        guardChasing = false;
        Freeze(true);
        int face = side > 0f ? -1 : 1;   // the prisoner turns to the guard
        motion.Face(face);
        SideViewCamera cam = view != null ? view.GetComponent<SideViewCamera>() : null;
        Vector3 away = Vector3.right * side;

        // 1. The baton: he goes down.
        guard.Strike();
        yield return new WaitForSeconds(0.38f);
        Blow(cam, HeadPoint(), away, 0.07f, 30);
        if (prisoner != null)
        {
            prisoner.BeginOverride("Fall_Start", 1.3f, blend: 0.06f);
            prisoner.SetOverridePose(face, 0f);
        }
        yield return new WaitForSeconds(0.3f);
        if (cam != null) cam.Shake = Vector3.zero;
        yield return new WaitForSeconds(0.1f);
        LieDown(face, 0f);
        if (fallClips.Length > 0)
            hitSound.PlayNext(fallClips, ref nextHit, 1f);
        BloodFx.Splat(HeadPoint(), 0.55f);
        guard.Striking = false;
        yield return new WaitForSeconds(0.45f);

        // 2. He steps in beside the body (just behind it, level with the belly) and kicks him on the floor.
        Vector3 belly = BodyPoint();
        float from = guardX, to = belly.x - side * kickReach;
        float depthTo = belly.z + 0.32f - guard.transform.position.z + guard.ChaseDepth;
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.45f);
            guardX = Mathf.Lerp(from, to, k);
            guard.ChaseDepth = Mathf.Lerp(0f, depthTo, k);
            guard.Chase(guardX, belly);
            yield return null;
        }
        guardX = to;
        guard.ChaseDepth = depthTo;
        for (int k = 0; k < kicks; k++)
        {
            guard.Kick();
            yield return new WaitForSeconds(0.27f);   // the boot lands
            Vector3 hit = BodyPoint();
            Blow(cam, hit + Vector3.up * 0.08f, away, 0.045f, 18);
            BloodFx.Splat(hit + away * Random.Range(0.05f, 0.35f), Random.Range(0.25f, 0.45f));
            LieDown(face, 7f);                          // the body jolts with the kick
            yield return new WaitForSeconds(0.07f);
            if (cam != null) cam.Shake = Vector3.zero;
            LieDown(face, 0f);
            yield return new WaitForSeconds(kickInterval - 0.34f);
        }
        guard.Kicking = false;
        yield return new WaitForSeconds(0.35f);
        ScreenBlackout.Play(0.8f, 0.6f, 0.8f, Restore);
    }

    private Vector3 BodyPoint() => Bone(HumanBodyBones.Hips, player.transform.position);
    private Vector3 HeadPoint() => Bone(HumanBodyBones.Head, player.transform.position + Vector3.up * 1.55f);

    private Vector3 Bone(HumanBodyBones bone, Vector3 fallback)
    {
        Animator a = prisoner != null ? prisoner.GetComponent<Animator>() : null;
        Transform t = a != null && a.isHuman ? a.GetBoneTransform(bone) : null;
        return t != null ? t.position : fallback;
    }

    private void Blow(SideViewCamera cam, Vector3 at, Vector3 away, float shake, int drops)
    {
        if (hitClips.Length > 0)
            hitSound.PlayNext(hitClips, ref nextHit, 0.95f);
        if (cam != null) cam.Shake = Vector3.up * shake;
        BloodFx.Burst(at, away, drops);
    }

    // The prisoner on the floor: the first frame of the wake-up clip (lying on his back), turned along
    // the corridor so the side camera sees the whole body. jolt lifts and rolls him a little.
    private void LieDown(int face, float jolt)
    {
        if (prisoner == null) return;
        prisoner.BeginOverride(downState, 0f, blend: jolt > 0f ? 0.02f : 0.12f);
        prisoner.ScrubOverride(downTime, finishBlend: jolt > 0f);
        float yaw = lieRotation.y + (face > 0 ? 180f : 0f);   // head away from the guard
        prisoner.SetOverrideRotation(Quaternion.Euler(lieRotation.x + jolt, yaw, lieRotation.z),
            Quaternion.Euler(0f, yaw, 0f) * lieOffset + Vector3.up * (jolt * 0.004f));
    }

    private void UpdateRiser()
    {
        if (exposure <= 0f)
            ResetRiser();
        else if (!riserTriggered && exposure > DetectionMeter.ShowThreshold)
        {
            riserTriggered = true;
            riserSound.Play(detectionRiser, 0.80f);
        }
    }

    private void ResetRiser()
    {
        if (!riserTriggered)
            return;

        riserSound.Stop();
        riserTriggered = false;
    }

    private void FixedUpdate()
    {
        if (!holding || lostTime > 0f || escaped) return;

        // The cart sets the pace and stops at the ends of its track.
        Vector3 velocity = body.linearVelocity;
        velocity.x = Mathf.Clamp(velocity.x, -pushSpeed, pushSpeed);
        float nextOffset = Mathf.MoveTowards(holdOffset, Grip, Time.fixedDeltaTime * 1.9f);
        velocity.x += side * (holdOffset - nextOffset) / Time.fixedDeltaTime;
        holdOffset = nextOffset;
        // Stop by velocity, not by moving the interpolated body, so the push never jitters at an end.
        float lo = cart.MinX - side * holdOffset;
        float hi = cart.MaxX - side * holdOffset;
        float x = body.position.x;
        float next = x + velocity.x * Time.fixedDeltaTime;
        if (next > hi) velocity.x = Mathf.Min(velocity.x, (hi - x) / Time.fixedDeltaTime);
        if (next < lo) velocity.x = Mathf.Max(velocity.x, (lo - x) / Time.fixedDeltaTime);
        body.linearVelocity = velocity;
    }

    private void LateUpdate()
    {
        if (!holding) return;
        cart.MoveTo(player.transform.position.x + side * holdOffset);
        if (prisoner != null)
        {
            cart.HandTargets(side, out Vector3 left, out Vector3 right);
            prisoner.SetPropGrips(left, right);
        }
    }

    private void ToggleCart()
    {
        if (holding)
        {
            Release();
            return;
        }
        if (!NearHandle(out int handleSide)) return;
        side = handleSide;
        // Keep the cart where it stands: a snap to the ideal grip would read as a loud shove.
        holdOffset = Mathf.Abs(cart.X - body.position.x);
        cart.ResetTo(cart.X);
        holding = everHeld = true;
        player.AllowDirectionTurn = false;
        motion.Face(side);
        motion.SetHandTarget(cart.Handle(side), 1f);
    }

    private bool NearHandle(out int handleSide)
    {
        float dx = cart.X - body.position.x;
        handleSide = dx >= 0f ? 1 : -1;
        float distance = Mathf.Abs(dx);
        return distance > cart.HalfLength + 0.12f && distance < Grip + 0.55f;
    }

    private void Release()
    {
        if (!holding) return;
        holding = false;
        player.AllowDirectionTurn = true;
        prisoner?.ClearPropGrips();
        motion.EndAction();
    }

    private void Fail(string reason, bool caught = false)
    {
        Release();
        Freeze(true);
        lostTime = 1.1f;
        if (meter != null) meter.Spotted();
        if (caught)
            ambience.DuckTension(true);
        else
            ResetRiser();
        // No caption and no GAME OVER: black, then the last save.
        lostTime = float.PositiveInfinity;
        ScreenBlackout.Play(0.8f, 0.5f, 0.8f, Restore);
    }

    private void Restore()
    {
        escaped = false;
        beaten = guardChasing = false;
        guard.Striking = guard.Kicking = false;
        BloodFx.Clear();
        prisoner?.EndOverride();
        lostTime = exposure = noteTime = 0f;
        heardCooldown = 0.5f;
        ResetRiser();
        ambience.DuckTension(false);
        if (meter != null) meter.Level = 0f;
        if (vignette != null) vignette.Level = 0f;
        if (view != null) view.position += Vector3.right * (checkpoint.x - body.position.x);
        body.position = checkpoint;
        player.transform.position = checkpoint;
        Freeze(false);
        body.linearVelocity = Vector3.zero;
        motion.EndAction();
        cart.ResetTo(checkpointCart);
        gate.ResetGate(checkpointGate);
        // Send the patrol to the far end so the player gets a fresh window.
        guard.RestartAt(checkpointGate ? cart.MinX : cart.MaxX);
        Physics.SyncTransforms();
    }

    private void Freeze(bool value)
    {
        player.enabled = !value;
        if (!body.isKinematic) body.linearVelocity = Vector3.zero;
        body.isKinematic = value;
    }

    private void Note(string message, float duration) { note = message; noteTime = duration; }

    private string Prompt()
    {
        if (enteringKitchen) return null;
        if (lostTime > 0f || beaten || guardChasing) return null;
        if (escaped) return GameManager.Instance == null ? "Corridor cleared     /     R   Play again" : null;
        if (ChaseActive) return null;
        if (holding && gate.CartOnPlate) return "E   Release cart to pass the gate";
        if (noteTime > 0f) return note;
        if (holding)
            return cart.X > cart.Home.x + 2.5f ? null : "Ctrl   Push quietly     E   Let go";
        if (NearHandle(out _)) return "E   Grab the cart";
        if (!sawStart) return "A / D   Move     Ctrl   Crouch in the shadows     E   Use";
        if (!gate.Pressed && !gate.CartOnPlate && Mathf.Abs(body.position.x - gate.PlateX) < 2.2f)
            return "The plate lifts the gate";
        return null;
    }

    private void OnGUI()
    {
        if (!SideViewPlayer.CanReadInput) return;
        string message = Prompt();
        if (message != null) KeyHints.Draw(message, lostTime > 0f ? KeyHints.Tone.Warning : KeyHints.Tone.Normal);
    }
}
