using System.Collections;
using System.Reflection;
using UnityEngine;

// Swimming for the prisoner in the sewer. While he is in the water the normal walker is switched off
// and this drives the rigidbody in the side-view plane:
//   A / D swim left / right, W up, S dive, Shift faster, Space climbs out onto a ledge in reach.
// Buoyancy holds him at the surface, deeper water slowly lifts him. Direction and speed shape
// the character's swim and tread animations.
[DefaultExecutionOrder(120)]
public sealed class SwimmingController : MonoBehaviour
{
    [SerializeField] private SideViewPlayer player;
    [SerializeField] private WaterController water;
    [SerializeField] private OxygenController oxygen;

    [Header("Movement")]
    [SerializeField, Min(0.5f)] private float swimSpeed = 2.3f;
    [SerializeField, Min(1f)] private float sprintMultiplier = 1.6f;
    [SerializeField, Min(0.5f)] private float verticalSpeed = 1.9f;
    [SerializeField, Min(0.5f)] private float acceleration = 5.5f;
    [Tooltip("Body centre below the surface while floating.")]
    [SerializeField] private float floatDepth = 0.25f;
    [SerializeField, Min(0f)] private float buoyancy = 0.35f;

    [Header("Climbing out")]
    [Tooltip("Ledges he can pull himself onto with Space (platform edges). Position = standing point on top.")]
    [SerializeField] private Transform[] ledges;
    [SerializeField, Min(0.2f)] private float ledgeReach = 0.9f;

    [Header("Effects")]
    [SerializeField] private ParticleSystem bubbles;
    [SerializeField] private AudioSource strokes;

    public bool IsSwimming { get; private set; }
    public bool Locked { get; set; }
    public bool HeadUnder { get; private set; }
    // No air: head under water, or the water has reached the ceiling.
    public bool NeedsAir => IsSwimming && (HeadUnder || water.Headroom < 0.38f);
    public event System.Action<float> Entered;
    public Vector3 Position => body.position;
    public Rigidbody Body => body;

    private Rigidbody body;
    private CapsuleCollider capsule;
    private CellMotion motion;
    private Transform figure;
    private Transform shoulder;
    private Vector3 figureRestPosition;
    private Quaternion figureRestRotation;
    private Vector3 figureRestScale;
    private Quaternion shoulderRest;
    private float heading;
    private int facing = 1;
    private float stroke;
    private float wakeClock;
    private bool wasHeadUnder;
    private Coroutine climb;
    private float standingHeight;
    private PrisonerAnimatorBridge bridge;
    private bool stroking;
    private const float PlungeSeconds = 0.60f;
    private const float GaspSeconds = 0.90f;
    private float plungeUntil;
    private float gaspUntil;
    private float submergedSince;
    private float hipHeight;
    public PrisonerAnimatorBridge Bridge => bridge;
    public int Facing => facing;

    // Standing sole offset (the capsule is shortened to a ball while swimming).
    private float SoleOffset => capsule.center.y - standingHeight * 0.5f;
    private float SurfaceY => Mathf.Min(water.Level - floatDepth, water.CeilingY - 0.75f);

    private void Awake()
    {
        body = player.GetComponent<Rigidbody>();
        capsule = player.GetComponent<CapsuleCollider>();
        motion = player.GetComponent<CellMotion>();
        standingHeight = capsule.height;
        bridge = player.GetComponentInChildren<PrisonerAnimatorBridge>(true);
        figure = typeof(CellMotion).GetField("figure", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(motion) as Transform;
        VentilationAudio.Fill(strokes, VentilationAudio.Cue.Splash);
    }

    private void Start()
    {
        foreach (Transform t in player.GetComponentsInChildren<Transform>(true))
            if (t.name == "Throw Shoulder") shoulder = t;
        if (shoulder != null) shoulderRest = shoulder.localRotation;
        if (bubbles != null)
        {
            var emission = bubbles.emission;
            emission.rateOverTime = 0f;
        }
    }

    private void FixedUpdate()
    {
        if (!IsSwimming)
        {
            if (!body.isKinematic && water.InRoom(body.position) && body.position.y < water.Level + 0.1f)
                Enter(-body.linearVelocity.y);
            return;
        }
        if (Locked || body.isKinematic)
            return;

        float dt = Time.fixedDeltaTime;
        bool input = SideViewPlayer.CanReadInput;
        float ix = input ? GameInput.GetAxisRaw("Horizontal") : 0f;
        float iy = input ? GameInput.GetAxisRaw("Vertical") : 0f;
        bool sprint = input && (GameInput.GetKey(KeyCode.LeftShift) || GameInput.GetKey(KeyCode.RightShift));
        float factor = (sprint ? sprintMultiplier : 1f) * (oxygen != null ? oxygen.SpeedFactor : 1f);

        Vector3 v = body.linearVelocity;
        float targetX = ix * swimSpeed * factor;
        float surface = SurfaceY;
        float targetY;
        if (iy < -0.1f)
            targetY = -verticalSpeed * factor;
        else if (iy > 0.1f)
            targetY = Mathf.Min(verticalSpeed * factor, (surface - body.position.y) / 0.25f);
        else if (body.position.y > surface - 1.2f)
            targetY = Mathf.Clamp((surface - body.position.y) * 3f, -1.5f, 1.5f);   // float at the surface
        else
            targetY = buoyancy;                                                      // slow drift up
        if (body.position.y > surface + 0.05f)
            targetY = Mathf.Min(targetY, (surface - body.position.y) * 4f);

        v.x = Mathf.MoveTowards(v.x, targetX, acceleration * dt);
        v.y = Mathf.MoveTowards(v.y, targetY, acceleration * dt * 1.2f);
        v.z = 0f;
        body.linearVelocity = v;

        if (Mathf.Abs(ix) > 0.1f) facing = ix > 0f ? 1 : -1;
    }

    private void Update()
    {
        if (drips != null && drips.isEmitting && !IsSwimming)
            drips.transform.position = body.position + Vector3.up * 0.2f;
        if (!IsSwimming) return;

        HeadUnder = body.position.y + 0.55f < water.Level;
        if (wasHeadUnder && !HeadUnder)
        {
            water.Splash(body.position, 0.12f);
            Play(1.4f, 0.25f);
            if (Time.time - submergedSince > 0.45f)
                gaspUntil = Time.time + GaspSeconds;
        }
        if (!wasHeadUnder && HeadUnder)
        {
            submergedSince = Time.time;
            gaspUntil = 0f;
            water.Ripple(body.position, 2f);
        }
        wasHeadUnder = HeadUnder;

        float speed = body.isKinematic ? 0f : body.linearVelocity.magnitude;
        if (bubbles != null)
        {
            bubbles.transform.position = body.position + Vector3.up * 0.45f + Vector3.right * facing * 0.25f;
            var emission = bubbles.emission;
            emission.rateOverTime = HeadUnder ? 1.5f + speed * 4f : 0f;
        }

        // Wake on the surface while swimming there.
        wakeClock -= Time.deltaTime;
        if (!HeadUnder && speed > 0.5f && wakeClock <= 0f)
        {
            wakeClock = 0.42f;
            water.Ripple(body.position + Vector3.right * -facing * 0.3f);
            Play(Random.Range(1.6f, 2.1f), 0.08f);
        }

        if (!Locked && climb == null && SideViewPlayer.CanReadInput && !HeadUnder && GameInput.GetKeyDown(KeyCode.Space))
        {
            Transform ledge = LedgeInReach();
            if (ledge != null) climb = StartCoroutine(ClimbOut(ledge));
        }
        if (!Locked && climb == null && !HeadUnder && LedgeInReach() != null)
            SewerPrompt.Offer("SPACE  Climb out");
    }

    private void LateUpdate()
    {
        if (!IsSwimming) return;
        if (bridge != null)
        {
            PoseModel();
            return;
        }
        if (figure == null) return;
        float dt = Time.deltaTime;
        Vector3 v = body.isKinematic ? Vector3.zero : body.linearVelocity;
        float speed = v.magnitude;

        // Head points along the stroke; upright treading at the surface; slight float when idle below.
        float target;
        if (speed > 0.35f) target = Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg;
        else target = HeadUnder ? 25f * facing : 8f * facing;
        heading = Mathf.LerpAngle(heading, target, dt * 4f);
        stroke += dt * (2.2f + speed * 2.4f);
        float undulate = Mathf.Sin(stroke * 1.2f) * (4f + speed * 2f);

        figure.localScale = new Vector3(facing * Mathf.Abs(figureRestScale.x), figureRestScale.y, figureRestScale.z);
        Quaternion pose = Quaternion.Euler(0f, 0f, -(heading + undulate * facing));
        float bob = HeadUnder ? 0f : Mathf.Sin(stroke * 0.9f) * 0.04f;
        figure.localPosition = pose * figureRestPosition + Vector3.up * bob;
        figure.localRotation = pose;
        if (shoulder != null)
            shoulder.localRotation = shoulderRest * Quaternion.Euler(0f, 0f, Mathf.Sin(stroke) * (speed > 0.35f ? 75f : 35f) + 40f);
    }

    private void PoseModel()
    {
        if (Locked) return;   // the valve, the ladder or a climb owns the pose
        float dt = Time.deltaTime;
        Vector3 v = body.isKinematic ? Vector3.zero : body.linearVelocity;
        float speed = v.magnitude;

        if (Time.time < plungeUntil)
        {
            float progress = 1f - (plungeUntil - Time.time) / PlungeSeconds;
            heading = Mathf.Lerp(143f, 25f, Mathf.SmoothStep(0f, 1f, progress));
            bridge.BeginOverride("Water_Plunge", 2f / PlungeSeconds, false, 0.06f);
            bridge.AnchorHips(true, Vector3.down * 0.10f);
            bridge.SetOverridePose(facing, heading);
            return;
        }
        if (Time.time < gaspUntil && !HeadUnder && speed < 1.10f)
        {
            heading = Mathf.MoveTowards(heading, 8f, 270f * dt);
            bridge.BeginOverride("Surface_Gasp", 1.5f / GaspSeconds, false, 0.10f);
            bridge.AnchorHips(true, Vector3.up * 0.04f);
            bridge.SetOverridePose(facing, heading);
            return;
        }
        gaspUntil = 0f;

        if (stroking ? speed < 0.45f : speed > 0.7f) stroking = !stroking;
        float target = stroking ? Mathf.Atan2(Mathf.Abs(v.x), v.y) * Mathf.Rad2Deg : (HeadUnder ? 20f : 6f);
        // The ascent clip is upright. Tip it into travel, keeping the head up at the surface.
        target = Mathf.Min(target, HeadUnder || v.y < -0.45f ? 155f : 62f);
        heading = Mathf.Lerp(heading, target, dt * 5f);
        stroke += dt * (1.5f + speed);
        float undulate = Mathf.Sin(stroke * 2.4f) * (stroking ? 4f : 2f);
        float cadence = stroking ? Mathf.Clamp(0.50f + speed * 0.32f, 0.60f, 1.55f) : 0.72f;
        bridge.BeginOverride(stroking ? "Swim_Up_Loop" : "Water_Tread_Loop", cadence, false, 0.16f);
        hipHeight = Mathf.MoveTowards(hipHeight, !HeadUnder && stroking ? 0.08f : -0.10f, dt * 0.70f);
        float bob = HeadUnder || stroking ? 0f : Mathf.Sin(stroke * 1.8f) * 0.04f;
        bridge.AnchorHips(true, Vector3.up * (hipHeight + bob));
        bridge.SetOverridePose(facing, heading + undulate);
    }

    private void Enter(float impactSpeed)
    {
        IsSwimming = true;
        wasHeadUnder = false;
        player.enabled = false;
        body.useGravity = false;
        body.freezeRotation = true;
        body.angularVelocity = Vector3.zero;
        // Lying in the water: a ball instead of the standing capsule, so he fits through the tunnel.
        capsule.height = capsule.radius * 2f + 0.1f;
        if (motion != null) motion.enabled = false;
        if (figure != null)
        {
            figureRestPosition = figure.localPosition;
            figureRestRotation = figure.localRotation;
            figureRestScale = figure.localScale;
            facing = figure.localScale.x < 0f ? -1 : 1;
            heading = 0f;
        }
        Vector3 v = body.linearVelocity;
        v.y *= 0.3f;
        body.linearVelocity = v;
        if (bridge != null)
        {
            if (motion != null) facing = motion.Facing;
            plungeUntil = impactSpeed > 2.5f ? Time.time + PlungeSeconds : 0f;
            gaspUntil = 0f;
            heading = plungeUntil > 0f ? 143f : 8f;
            hipHeight = -0.10f;
            stroking = false;
            PoseModel();
        }
        float strength = Mathf.Clamp01(impactSpeed / 11f);
        water.Splash(body.position, Mathf.Max(0.15f, strength));
        Entered?.Invoke(strength);
    }

    // Leave the water (ledge, ladder, checkpoint). Puts the walker and the figure back.
    public void ExitWater()
    {
        if (!IsSwimming) return;
        IsSwimming = false;
        HeadUnder = false;
        plungeUntil = gaspUntil = 0f;
        if (bubbles != null)
        {
            var emission = bubbles.emission;
            emission.rateOverTime = 0f;
        }
        if (figure != null)
        {
            figure.localPosition = figureRestPosition;
            figure.localRotation = figureRestRotation;
            figure.localScale = new Vector3(facing * Mathf.Abs(figureRestScale.x), figureRestScale.y, figureRestScale.z);
        }
        if (shoulder != null) shoulder.localRotation = shoulderRest;
        if (bridge != null) bridge.EndOverride();
        capsule.height = standingHeight;
        body.useGravity = true;
        player.enabled = !body.isKinematic;
        if (motion != null)
        {
            motion.enabled = true;
            motion.Face(facing);
            motion.ResetFooting();
        }
    }

    // Checkpoint: drop him at a point, in or out of the water.
    public void PlaceAt(Vector3 position)
    {
        if (climb != null) { StopCoroutine(climb); climb = null; }
        streamToken++;
        StreamWater(false);
        Locked = false;
        plungeUntil = gaspUntil = 0f;
        bool inWater = water.InRoom(position) && position.y < water.Level + 0.1f;
        if (!inWater) ExitWater();
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
        body.position = position;
        player.transform.position = position;
        Physics.SyncTransforms();
        if (inWater && !IsSwimming) Enter(0f);
        else if (!inWater)
        {
            player.enabled = true;
            if (motion != null) motion.ResetFooting();
        }
    }

    // Ledge marker = standing point on top, this far in from the platform face.
    private const float LedgeInset = 0.4f;

    private float FaceX(Transform ledge, int side) => ledge.position.x - side * LedgeInset;

    private Transform LedgeInReach()
    {
        if (ledges == null) return null;
        foreach (Transform ledge in ledges)
        {
            if (ledge == null) continue;
            float top = ledge.position.y;
            int side = ledge.position.x >= body.position.x ? 1 : -1;
            // In open water in front of the face (not under the deck), close enough to grab the edge.
            float toFace = side * (FaceX(ledge, side) - body.position.x);
            if (toFace > -0.05f && toFace < ledgeReach && top - water.Level < 1.1f && top > water.Level - 0.2f)
                return ledge;
        }
        return null;
    }

    // Kamil's Water_ClimbOut (Root = Original): palms on the deck, sink, kick, press up, a foot onto the
    // deck, stand, shake the water off. Authored with the deck edge 0.42 m ahead of the treading root and
    // 1.60 m above it, so the clip is replayed from that point in front of the platform.
    private const float ClimbOutEdgeAhead = 0.42f, ClimbOutDeckUp = 1.60f;

    private IEnumerator ClimbOut(Transform ledge)
    {
        if (bridge != null && bridge.HasState("Water_ClimbOut"))
        {
            yield return ClimbOutStaged(ledge);
            yield break;
        }
        Locked = true;
        body.linearVelocity = Vector3.zero;
        body.isKinematic = true;
        int side = ledge.position.x >= body.position.x ? 1 : -1;
        facing = side;
        float top = ledge.position.y;
        float edge = FaceX(ledge, side);
        // Hands on the edge, chest to the wall, out of the water straight up the face, knee over, stand.
        Vector3 from = body.position;
        var face = new Vector3(edge - side * (capsule.radius + 0.04f), Mathf.Min(from.y, water.Level - floatDepth), from.z);
        var lifted = new Vector3(face.x, top - SoleOffset + 0.05f, from.z);
        var to = new Vector3(ledge.position.x, top - SoleOffset + 0.03f, from.z);
        var leftHand = new Vector3(edge + side * 0.08f, top + 0.03f, from.z + 0.17f * side);
        var rightHand = new Vector3(edge + side * 0.08f, top + 0.03f, from.z - 0.17f * side);
        if (bridge != null)
        {
            bridge.BeginOverride("ClimbOnto", 0f, false, 0.12f, 0.05f);
            bridge.ClampFeet(true);
            // Lean back off the wall while the legs come up, so the knee does not go into the platform.
            bridge.SetOverridePose(side, 0f, Vector3.left * side * 0.18f);
        }

        const float reach = 0.25f, pull = 0.8f, over = 0.5f;
        for (float t = 0f; t < reach; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / reach);
            Place(Vector3.Lerp(from, face, k));
            bridge?.ScrubOverride(Mathf.Lerp(0.05f, 0.22f, k));
            bridge?.SetOverrideGrips(leftHand, k, rightHand, k);
            yield return null;
        }
        water.Splash(face, 0.3f);
        Play(1.1f, 0.35f);
        StreamWater(true);
        float rippleClock = 0f;
        for (float t = 0f; t < pull; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / pull);
            Place(Vector3.Lerp(face, lifted, k));
            bridge?.ScrubOverride(Mathf.Lerp(0.22f, 0.62f, k));
            bridge?.SetOverridePose(side, 0f, Vector3.left * side * Mathf.Lerp(0.18f, 0.06f, k));
            bridge?.SetOverrideGrips(leftHand, 1f, rightHand, 1f);
            rippleClock -= Time.deltaTime;
            if (rippleClock <= 0f && body.position.y + SoleOffset < water.Level)
            {
                rippleClock = 0.14f;
                water.Ripple(new Vector3(face.x, water.Level, face.z), 2f);
            }
            yield return null;
        }
        bridge?.ClampFeet(true, true);
        for (float t = 0f; t < over; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / over);
            Place(new Vector3(Mathf.Lerp(lifted.x, to.x, k), Mathf.Lerp(lifted.y, to.y, k), from.z));
            bridge?.ScrubOverride(Mathf.Lerp(0.62f, 0.98f, k));
            bridge?.SetOverridePose(side, 0f, Vector3.left * side * Mathf.Lerp(0.06f, 0f, k));
            float release = 1f - Mathf.InverseLerp(0.35f, 0.9f, k);
            bridge?.SetOverrideGrips(leftHand, release, rightHand, release);
            yield return null;
        }
        Place(to);
        body.isKinematic = false;
        Locked = false;
        climb = null;
        ExitWater();
        // Water keeps running off him for a moment (unless a newer stream or a checkpoint took over).
        int token = ++streamToken;
        yield return new WaitForSeconds(2.2f);
        if (token == streamToken)
            StreamWater(false);
    }

    private IEnumerator ClimbOutStaged(Transform ledge)
    {
        Locked = true;
        body.linearVelocity = Vector3.zero;
        body.isKinematic = true;
        int side = ledge.position.x >= body.position.x ? 1 : -1;
        facing = side;
        float top = ledge.position.y;
        float edge = FaceX(ledge, side);
        float scale = bridge.ModelScale;
        var anchor = new Vector3(edge - side * ClimbOutEdgeAhead * scale, top - ClimbOutDeckUp * scale, body.position.z);

        // Swim the last bit to where the clip starts (still treading).
        Vector3 from = body.position;
        var start = new Vector3(anchor.x, from.y, from.z);
        float swim = Mathf.Clamp(Mathf.Abs(start.x - from.x) / 1.4f, 0.12f, 0.5f);
        for (float t = 0f; t < swim; t += Time.deltaTime)
        {
            Place(Vector3.Lerp(from, start, Mathf.SmoothStep(0f, 1f, t / swim)));
            yield return null;
        }
        Place(start);

        bridge.EndOverride("Water_Tread_Loop");
        bridge.PlayStaged("Water_ClimbOut", anchor, side, true);
        water.Splash(new Vector3(edge, water.Level, start.z), 0.3f);
        Play(1.1f, 0.35f);
        StreamWater(true);
        float standY = top - SoleOffset + 0.02f;
        float rippleClock = 0f;
        float t0 = Time.time;
        // The clip carries him along X; the capsule rises with him from the water onto the deck.
        while (bridge.Staged)
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 2.6f, Time.time - t0));
            Vector3 p = body.position;
            p.y = Mathf.Lerp(start.y, standY, k);
            Place(p);
            rippleClock -= Time.deltaTime;
            if (rippleClock <= 0f && p.y + SoleOffset < water.Level)
            {
                rippleClock = 0.16f;
                water.Ripple(new Vector3(edge - side * 0.2f, water.Level, start.z), 2f);
            }
            if (Time.time - t0 > 8f) break;   // safety
            yield return null;
        }
        // Ends standing on the deck, past the edge.
        var to = body.position;
        to.y = standY;
        if (side * (to.x - edge) < capsule.radius) to.x = edge + side * (capsule.radius + 0.05f);
        Place(to);
        body.isKinematic = false;
        Locked = false;
        climb = null;
        ExitWater();
        int token = ++streamToken;
        yield return new WaitForSeconds(2.2f);
        if (token == streamToken)
            StreamWater(false);
    }

    private void Place(Vector3 p)
    {
        body.position = p;
        player.transform.position = p;
    }

    private ParticleSystem drips;
    private int streamToken;
    // Coming out of the water: no particle drips (they read as fake); the model just looks soaked and dries.
    private void StreamWater(bool on)
    {
        if (drips == null)
        {
            var ladder = FindFirstObjectByType<LadderClimbController>();
            drips = ladder != null ? ladder.BodyDrips : null;
        }
        if (drips != null && drips.isPlaying)
            drips.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (on && bridge != null)
            PrisonerWetness.On(bridge).Soak();
    }

    private void OnDisable()
    {
        if (drips != null) drips.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void Play(float pitch, float volume)
    {
        if (strokes == null || strokes.clip == null) return;
        strokes.pitch = pitch;
        strokes.PlayOneShot(strokes.clip, volume);
    }
}
