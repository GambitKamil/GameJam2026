using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The one scripted fight of the cell, not a combat system. Crept up right behind the guard while he is busy
// and has not noticed, a tap on the guard starts a staged takedown of about five seconds (controls locked,
// no blood):
//   kick  - two quick steps in, a stamp into the back of his knee: the leg folds, he drops onto that knee,
//           arms thrown out for balance, the torch swinging;
//   lock  - before he can rise the prisoner's forearm goes round his neck from behind; the torch falls;
//   fight - the guard grabs the prisoner's forearm with both hands, heaves forward and twists, his free
//           foot scraping the concrete; each heave pulls the prisoner with him; the heaves weaken;
//   sink  - the other knee goes, the prisoner kneels down with him and keeps the hold;
//   fall  - he goes limp: the prisoner lets go and the body tips over under its own weight (physics with
//           muscle tone that fades out, not a puppet dropping), hits the floor; the keys fall beside him;
//   after - the prisoner gets up, breathing hard; the camera holds a beat on the body, then lets go.
// Both bodies are posed together every frame from each other's bones: the prisoner's hands are placed by IK
// on the guard's neck and head, the guard's hands close on the prisoner's real forearm, and every pose value
// moves through a spring so the guard has weight (it lags, overshoots a little, settles).
// The beats (kick contact, lock, torch, heaves, sink, release) are timed in the Inspector; the body hitting
// the floor is detected from the physics and drops the keys.
[DefaultExecutionOrder(1100)]   // after PrisonerAnimatorBridge, so the bone layers sit on the final pose
public sealed class GuardNeutralizationController : MonoBehaviour
{
    [Serializable]
    public sealed class Beats
    {
        [Tooltip("Steps in behind him.")] public float approach = 0.28f;
        [Tooltip("The foot meets the back of his knee.")] public float kickContact = 0.5f;
        [Tooltip("The forearm closes round his neck.")] public float lockOn = 0.78f;
        [Tooltip("The torch leaves his hand.")] public float torchDrop = 0.92f;
        [Tooltip("His heaves against the hold.")] public float[] heaves = { 1.35f, 1.9f, 2.45f };
        [Tooltip("His second knee goes; both sink.")] public float sink = 2.85f;
        [Tooltip("Limp: the hold opens and the body tips over.")] public float release = 3.7f;
        [Tooltip("The prisoner stands up again.")] public float recover = 4.6f;
        [Tooltip("Control returns.")] public float end = 5.6f;
    }

    [SerializeField] private SideViewPlayer player;
    [SerializeField] private CellGuardController guard;
    [SerializeField] private GuardSearchController search;
    [SerializeField] private BedHidingController hiding;
    [SerializeField] private FlashlightDropController flashlight;
    [SerializeField] private GuardKeyPickup keys;
    [SerializeField] private CellCameraDirector cameraDirector;

    [Header("When it is possible")]
    [Tooltip("How close behind the guard the prisoner must be (metres along X).")]
    [SerializeField, Min(0.3f)] private float reach = 1.35f;
    [Tooltip("Suspicion above this and the moment is gone.")]
    [SerializeField, Range(0f, 1f)] private float maxSuspicion = 0.6f;

    [Header("Choreography")]
    [SerializeField] private Beats beats = new Beats();
    [Tooltip("How heavy the guard feels: lower = slower, heavier body (spring stiffness).")]
    [SerializeField, Range(10f, 200f)] private float bodyStiffness = 55f;
    [SerializeField, Range(1f, 30f)] private float bodyDamping = 10f;
    [Tooltip("Seconds over which his muscle tone fades once he goes limp.")]
    [SerializeField, Min(0.1f)] private float toneFade = 0.6f;

    private CellMotion motion;
    private PrisonerAnimatorBridge prisoner;
    private Animator heroModel;
    private PrisonSfx impacts, cloth, feet, breath;
    private AudioClip[] landings, heroSteps, guardSteps;
    private int lastHeroStep, lastGuardStep;
    private readonly List<Rigidbody> bodies = new List<Rigidbody>();
    private readonly List<ConfigurableJoint> joints = new List<ConfigurableJoint>();
    private PhysicsMaterial bodyMaterial;
    private Rigidbody chestBody, headBody;

    // ---- the pose layers, each a spring (value, velocity) driven towards a target by the timeline
    private sealed class Spring
    {
        public float value, velocity, target;
        public void Step(float k, float c, float dt)
        {
            velocity += ((target - value) * k - velocity * c) * dt;
            value += velocity * dt;
        }
    }

    private readonly Spring kneeKicked = new Spring();   // the kicked leg: 0 standing, 1 knee on the floor
    private readonly Spring kneeOther = new Spring();    // the other leg: 0 standing, 1 knee on the floor
    private readonly Spring brace = new Spring();        // the other leg planted forward (one-knee kneel)
    private readonly Spring lean = new Spring();         // + back against the prisoner, - forward (degrees)
    private readonly Spring twist = new Spring();        // body twist about the vertical (degrees)
    private readonly Spring headTilt = new Spring();     // + back, - chin down (degrees)
    private readonly Spring armsOut = new Spring();      // balance: arms flung out
    private readonly Spring armsGrab = new Spring();     // both hands on the prisoner's forearm
    private readonly Spring armsLimp = new Spring();     // hanging
    private readonly Spring scrape = new Spring();       // the free foot pushing and scraping
    private readonly Spring heroKick = new Spring();     // the prisoner's stamping leg
    private readonly Spring heroLean = new Spring();     // the prisoner leaning into him (degrees)
    private readonly Spring hold = new Spring();         // the prisoner's hands on neck and head
    private Spring[] springs;

    private bool posing;
    private int side = 1;
    private Vector3 modelHome;
    private Vector3 torchHand;
    private bool torchInHand;
    private float heave;            // a heave in progress, 1 -> 0

    public bool Running { get; private set; }
    public bool Done { get; private set; }
    public Action Finished;

    private void Awake()
    {
        motion = player.GetComponent<CellMotion>();
        prisoner = player.GetComponentInChildren<PrisonerAnimatorBridge>();
        heroModel = prisoner != null ? prisoner.GetComponent<Animator>() : null;
        impacts = PrisonSfx.Create(transform, "Struggle impacts");
        cloth = PrisonSfx.Create(transform, "Struggle cloth");
        feet = PrisonSfx.Create(transform, "Struggle feet");
        breath = PrisonSfx.Create(transform, "Struggle breath");
        landings = PrisonSfx.LoadAll("Landing");
        heroSteps = PrisonSfx.LoadSteps(guard: false);
        guardSteps = PrisonSfx.LoadSteps(guard: true);
        springs = new[] { kneeKicked, kneeOther, brace, lean, twist, headTilt, armsOut, armsGrab, armsLimp, scrape, heroKick, heroLean, hold };
    }

    public bool Available
    {
        get
        {
            if (Running || Done || guard == null || !guard.gameObject.activeInHierarchy || guard.KnockedOut)
                return false;
            if (!search.Watching || search.Caught || search.Exposure > maxSuspicion || guard.Turning)
                return false;
            if (hiding != null && (hiding.Hidden || hiding.Busy))
                return false;
            if (motion.Busy || !player.IsGrounded || !SideViewPlayer.CanReadInput)
                return false;
            float dx = player.transform.position.x - guard.transform.position.x;
            bool behind = dx * guard.Facing < 0f;
            return behind && Mathf.Abs(dx) <= reach && Mathf.Abs(dx) > 0.25f;
        }
    }

    private void Update()
    {
        if (!Available || GameOverScreen.Showing)
            return;
        // No label: a tap on the guard himself (his body, not his torch beam) is the only cue.
        GameInput.OfferUse(guard.Model.transform);
        if (GameInput.GetKeyDown(KeyCode.E))
            StartCoroutine(Run());
    }

    // ------------------------------------------------------------------ the timeline

    private IEnumerator Run()
    {
        Running = true;
        search.Halt();
        player.SetDoorwayWalk(true);
        side = guard.Facing;
        foreach (Spring s in springs) s.value = s.velocity = s.target = 0f;
        modelHome = guard.Model.transform.localPosition;
        guard.SetKnockedOut();              // his own walking and torch aiming stop: this scene drives him
        torchInHand = true;
        posing = true;
        motion.Face(side);

        Vector3 heroStart = player.transform.position;
        Quaternion heroRotation = player.transform.rotation;
        Vector3 guardPos = guard.transform.position;
        float laneZ = guardPos.z - 0.14f;
        Vector3 Spot(float gap) => new Vector3(guardPos.x - side * gap, heroStart.y, laneZ);
        if (cameraDirector != null)
            cameraDirector.Look(guardPos + Vector3.up * 0.8f, heroStart, 0.8f, 0.6f, 0.55f);

        float t = 0f;
        bool kicked = false, locked = false, dropped = false, sunk = false;
        int heaveIndex = 0;
        float released = -1f;
        bool hit = false;
        Vector3 heroFrom = heroStart;
        float heroGap = Mathf.Abs(heroStart.x - guardPos.x);

        while (t < beats.end)
        {
            float dt = Time.deltaTime;
            t += dt;

            // Where the prisoner stands: in, then in close for the hold, then with him as he sinks.
            float gap = t < beats.approach ? Mathf.Lerp(heroGap, 0.58f, Mathf.SmoothStep(0f, 1f, t / beats.approach))
                : t < beats.lockOn ? 0.58f
                : t < beats.lockOn + 0.18f ? Mathf.Lerp(0.58f, 0.4f, Mathf.SmoothStep(0f, 1f, (t - beats.lockOn) / 0.18f))
                : t < beats.release ? 0.4f + heave * 0.06f
                : 0.4f;
            if (released < 0f || t < released + 0.4f)
                player.PlaceInDoorway(Spot(gap), heroRotation, stepping: t < beats.approach || (t > beats.lockOn && t < beats.lockOn + 0.18f));

            // Kick: the stamping leg rises before contact and comes back after.
            heroKick.target = t > beats.approach - 0.05f && t < beats.kickContact + 0.12f ? 1f : 0f;
            if (!kicked && t >= beats.kickContact)
            {
                kicked = true;
                kneeKicked.velocity = 6f;             // the leg folds hard
                kneeKicked.target = 0.85f;
                brace.target = 0.8f;
                lean.velocity = -60f;                 // pitched forward by the blow
                lean.target = -6f;
                armsOut.target = 1f;
                headTilt.target = -10f;
                impacts.SetPitch(UnityEngine.Random.Range(0.9f, 1.05f));
                impacts.Play(ProceduralSfx.BodyThud, 0.55f);
                if (landings.Length > 0) feet.Play(landings[0], 0.45f);
                Haptics.Play(Haptics.Strength.Medium);
                if (cameraDirector != null) cameraDirector.Shake(0.05f, 0.22f);
            }

            // Lock: the forearm round his neck; he is pulled upright and back against the prisoner.
            if (!locked && t >= beats.lockOn)
            {
                locked = true;
                hold.target = 1f;
                heroLean.target = 8f;
                lean.target = 9f;
                headTilt.target = 16f;
                armsOut.target = 0f;
                armsGrab.target = 1f;
                scrape.target = 0.8f;
                kneeKicked.target = 1f;
                brace.target = 1f;
                cloth.SetPitch(UnityEngine.Random.Range(0.85f, 1.1f));
                cloth.Play(ProceduralSfx.Rustle, 0.85f);
                Haptics.Play(Haptics.Strength.Light);
            }
            if (!dropped && t >= beats.torchDrop)
            {
                dropped = true;
                torchInHand = false;
                // It lands in front of them and keeps shining back at the pair: their shadows on the wall.
                Vector3 pair = guardPos + new Vector3(-side * 0.2f, 1.0f, 2.2f);
                StartCoroutine(flashlight.Drop(guard, side, pair));
            }

            // Heaves: he throws his weight forward and twists; the hold drags with him; each one weaker.
            if (heaveIndex < beats.heaves.Length && t >= beats.heaves[heaveIndex])
            {
                float strength = 1f - heaveIndex / (float)(beats.heaves.Length + 1);
                heave = strength;
                lean.velocity -= 70f * strength;
                twist.velocity += (heaveIndex % 2 == 0 ? 55f : -55f) * strength;
                headTilt.velocity -= 40f * strength;
                scrape.velocity += 5f * strength;
                feet.PlayStep(guardSteps, ref lastGuardStep, 0.55f * strength);
                if (heaveIndex % 2 == 1) feet.PlayStep(heroSteps, ref lastHeroStep, 0.4f);
                cloth.SetPitch(UnityEngine.Random.Range(0.8f, 1.2f));
                cloth.Play(ProceduralSfx.Rustle, 0.7f * strength);
                if (heaveIndex == 0)
                {
                    breath.SetPitch(0.78f);
                    breath.Play(ProceduralSfx.Breath, 0.35f);     // his strained breathing
                }
                if (heaveIndex < 2) Haptics.Play(Haptics.Strength.Light);
                if (cameraDirector != null) cameraDirector.Shake(0.025f * strength, 0.18f);
                heaveIndex++;
            }
            heave = Mathf.MoveTowards(heave, 0f, dt * 2.5f);
            float fight = Mathf.Clamp01(1f - (t - beats.lockOn) / Mathf.Max(0.1f, beats.release - beats.lockOn));
            if (locked) scrape.target = 0.8f * fight;

            // Sink: the other knee goes; the prisoner kneels with him.
            if (!sunk && t >= beats.sink)
            {
                sunk = true;
                kneeOther.target = 1f;
                brace.target = 0f;
                armsGrab.target = 0.35f;
                armsLimp.target = 0.6f;
                lean.target = 4f;
                headTilt.target = 0f;
                twist.target = 0f;
                impacts.SetPitch(0.85f);
                impacts.Play(ProceduralSfx.BodyThud, 0.35f);
                if (prisoner != null)
                {
                    prisoner.BeginOverride("CrouchIdle", 1f, true, 0.45f);
                    prisoner.SetOverridePose(side, 0f);
                    prisoner.ClampFeet(true, pin: true);
                }
                if (cameraDirector != null)
                    cameraDirector.Look(guardPos + Vector3.up * 0.45f, player.transform.position, 0.78f, 0.9f, 0.5f);
            }

            // Release: limp. Hands open, the body takes over under gravity with fading tone.
            if (released < 0f && t >= beats.release)
            {
                released = t;
                armsGrab.target = 0f;
                armsLimp.target = 1f;
                headTilt.target = -25f;
                posing = false;
                Ragdoll();
                StartCoroutine(FadeTone());
            }
            if (released >= 0f)
                hold.target = 0f;

            // The body meets the floor: a heavy thud, the keys fall from his belt.
            if (released >= 0f && !hit && BodyLanded())
            {
                hit = true;
                impacts.SetPitch(UnityEngine.Random.Range(0.85f, 0.95f));
                impacts.Play(ProceduralSfx.BodyThud, 0.95f);
                if (landings.Length > 1) feet.Play(landings[1], 0.75f);
                Haptics.Play(Haptics.Strength.Heavy);
                if (cameraDirector != null) cameraDirector.Shake(0.04f, 0.25f);
                Transform hips = guard.Model.GetBoneTransform(HumanBodyBones.Hips);
                Vector3 belt = hips != null ? hips.position + Vector3.up * 0.1f : guardPos + Vector3.up * 0.4f;
                Vector3 landing = new Vector3(belt.x - side * 0.25f, 0.02f, Mathf.Min(belt.z, 0.1f) - 0.35f);
                StartCoroutine(keys.Drop(belt, landing));
                if (cameraDirector != null)
                    cameraDirector.Look(landing + Vector3.up * 0.3f, player.transform.position, 0.84f, 1.0f, 0.45f);
            }

            // Up again, breathing hard.
            if (t >= beats.recover && prisoner != null && prisoner.Overridden)
            {
                prisoner.ClearPropGrips();
                prisoner.EndOverride();
                heroLean.target = 0f;
                breath.SetPitch(1f);
                breath.Play(ProceduralSfx.Breath, 0.85f);
                if (cameraDirector != null)
                    cameraDirector.Release(1.6f);
            }
            yield return null;
        }

        prisoner?.ClearPropGrips();
        motion.EndAction();
        player.SetDoorwayWalk(false);
        StartCoroutine(FreezeWhenStill());
        Running = false;
        Done = true;
        Finished?.Invoke();
    }

    // ------------------------------------------------------------------ the two bodies, every frame

    private void LateUpdate()
    {
        if (!Running)
            return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        foreach (Spring s in springs) s.Step(bodyStiffness, bodyDamping, dt);
        if (posing)
            PoseGuard();
        PoseHero();
    }

    private void PoseGuard()
    {
        Animator m = guard.Model;
        Vector3 f = Vector3.right * side;
        Vector3 lateral = Vector3.Cross(Vector3.up, f);       // his left/right in the scene's depth
        float time = Time.time;

        // Body: lean, twist, head.
        Transform spine = m.GetBoneTransform(HumanBodyBones.Spine);
        Transform chest = m.GetBoneTransform(HumanBodyBones.Chest);
        Tilt(spine, -f, lean.value * 0.55f);
        Tilt(chest, -f, lean.value * 0.45f);
        Twist(spine, twist.value * 0.5f);
        Twist(chest, twist.value * 0.5f);
        Tilt(m.GetBoneTransform(HumanBodyBones.Neck), -f, headTilt.value * 0.4f);
        Tilt(m.GetBoneTransform(HumanBodyBones.Head), -f, headTilt.value * 0.6f);

        // Legs: the kicked leg (the one nearer the camera) folds first; the other braces, scrapes, then folds.
        // The kicked leg is the one nearer the camera (the side the prisoner stamps on).
        Transform lk = m.GetBoneTransform(HumanBodyBones.LeftLowerLeg), rk = m.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        bool kickedIsLeft = lk != null && rk != null && lk.position.z < rk.position.z;
        // Kneeling leg: thigh nearly upright, shin back along the floor. Bracing leg: thigh forward,
        // shin upright, the foot planted (and scraping). Both kneel when the other knee goes too.
        float k1 = Mathf.Clamp(kneeKicked.value, 0f, 1.1f);
        LegPose(m, kickedIsLeft, 0.2f * k1, 1.55f * k1, f);
        float braced = Mathf.Clamp01(brace.value), k2 = Mathf.Clamp01(kneeOther.value);
        float scrapeSwing = scrape.value * (0.16f * Mathf.Sin(time * 7.3f) + 0.08f * Mathf.Sin(time * 3.1f));
        LegPose(m, !kickedIsLeft, Mathf.Lerp(1.25f * braced, 0.2f, k2) + scrapeSwing, Mathf.Lerp(0.1f * braced, 1.55f, k2), f);

        // Arms: flung out for balance / both hands on the prisoner's forearm / hanging.
        Transform heroElbow = heroModel != null ? heroModel.GetBoneTransform(HumanBodyBones.RightLowerArm) : null;
        Transform heroWrist = heroModel != null ? heroModel.GetBoneTransform(HumanBodyBones.RightHand) : null;
        foreach (bool left in new[] { true, false })
        {
            Transform upper = m.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform lower = m.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform hand = m.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (upper == null || lower == null || hand == null) continue;
            float sideSign = Vector3.Dot(upper.position - spine.position, lateral) >= 0f ? 1f : -1f;
            Vector3 outTarget = upper.position + lateral * (sideSign * 0.45f) + f * 0.25f - Vector3.up * 0.05f;
            Vector3 grabTarget = outTarget;
            if (heroElbow != null && heroWrist != null)
                grabTarget = Vector3.Lerp(heroElbow.position, heroWrist.position, left ? 0.35f : 0.75f)
                             + Vector3.up * 0.03f + Vector3.up * (0.04f * heave * Mathf.Sin(time * 17f));
            Vector3 limpTarget = upper.position - Vector3.up * 0.55f + f * 0.08f + lateral * (sideSign * 0.1f);
            float wOut = armsOut.value, wGrab = armsGrab.value, wLimp = armsLimp.value;
            float total = Mathf.Max(0.0001f, Mathf.Abs(wOut) + Mathf.Abs(wGrab) + Mathf.Abs(wLimp));
            Vector3 target = (outTarget * Mathf.Abs(wOut) + grabTarget * Mathf.Abs(wGrab) + limpTarget * Mathf.Abs(wLimp)) / total;
            float weight = Mathf.Clamp01(Mathf.Max(wOut, Mathf.Max(wGrab, wLimp)));
            Vector3 elbow = Vector3.Lerp(upper.position, target, 0.5f) - Vector3.up * 0.14f + lateral * (sideSign * 0.12f);
            Aim(upper, lower.position, elbow, weight);
            Aim(lower, hand.position, target, weight);
        }

        // Torch still in the hand: it rides with it, beam flailing towards the floor.
        if (torchInHand && guard.Torch != null && guard.Hand != null)
        {
            guard.Torch.transform.position = guard.Hand.TransformPoint(new Vector3(0f, 0.04f, 0.08f));
            guard.Torch.transform.rotation = Quaternion.LookRotation(f * 1.5f + Vector3.down * 0.7f + Vector3.forward * 0.4f
                + lateral * Mathf.Sin(time * 9f) * 0.4f * (armsOut.value + heave));
        }

        // Ground him: the lowest knee or foot rests on the floor; his weight sits back against the prisoner.
        Transform root = m.transform;
        root.localPosition = modelHome;
        float lowest = float.MaxValue;
        foreach (HumanBodyBones b in new[] { HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
                     HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes })
        {
            Transform bone = m.GetBoneTransform(b);
            if (bone != null) lowest = Mathf.Min(lowest, bone.position.y);
        }
        float floorClear = 0.05f;
        if (lowest < float.MaxValue)
        {
            // Folded legs are shorter: bring the lowest knee or foot down onto the floor.
            float kneeling = Mathf.Max(kneeKicked.value, Mathf.Max(kneeOther.value, brace.value));
            float drop = Mathf.Max(0f, lowest - floorClear) * Mathf.Clamp01(kneeling * 3f);
            float lift = Mathf.Max(0f, floorClear - 0.02f - lowest);   // never into the floor
            root.position += Vector3.up * (lift - drop);
        }
        root.position += -f * (0.05f * Mathf.Max(0f, lean.value) / 14f) + f * (0.04f * heave);
    }

    // One leg, by the angles of thigh and shin from straight down (radians): thigh + forward, shin + back.
    private static void LegPose(Animator m, bool left, float thighAngle, float shinAngle, Vector3 f)
    {
        Transform thigh = m.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
        Transform shin = m.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
        Transform foot = m.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
        if (thigh == null || shin == null || foot == null) return;
        if (Mathf.Abs(thighAngle) > 0.001f)
            Aim(thigh, shin.position, thigh.position + (Vector3.down * Mathf.Cos(thighAngle) + f * Mathf.Sin(thighAngle)) * 0.45f, 1f);
        if (shinAngle > 0.001f)
            Aim(shin, foot.position, shin.position + (Vector3.down * Mathf.Cos(shinAngle) - f * Mathf.Sin(shinAngle)) * 0.45f, 1f);
    }

    private void PoseHero()
    {
        if (heroModel == null || prisoner == null)
            return;
        Vector3 f = Vector3.right * side;

        // The stamp: the leg nearer the guard rises and drives into the back of his knee.
        if (heroKick.value > 0.01f)
        {
            Transform thigh = heroModel.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Transform shin = heroModel.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            Transform foot = heroModel.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform guardKnee = guard.Model.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform guardKnee2 = guard.Model.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            if (thigh != null && shin != null && foot != null && guardKnee != null)
            {
                Vector3 knee = guardKnee2 != null && guardKnee2.position.z < guardKnee.position.z ? guardKnee2.position : guardKnee.position;
                Vector3 kneePit = knee - f * 0.09f;
                float w = Mathf.Clamp01(heroKick.value);
                Vector3 kneeTarget = Vector3.Lerp(thigh.position, kneePit, 0.55f) + Vector3.up * 0.16f;
                Aim(thigh, shin.position, kneeTarget, w);
                Aim(shin, foot.position, kneePit, w);
                Tilt(heroModel.GetBoneTransform(HumanBodyBones.Spine), -f, 8f * w);   // leaning back into the stamp
            }
        }

        // Leaning into the hold.
        Tilt(heroModel.GetBoneTransform(HumanBodyBones.Spine), f, heroLean.value * 0.5f);
        Tilt(heroModel.GetBoneTransform(HumanBodyBones.Chest), f, heroLean.value * 0.5f);

        // Hands on him (IK, applied by the prisoner's animator next frame): forearm across the front of the
        // neck from the camera side, the other hand behind his head.
        float w2 = Mathf.Clamp01(hold.value);
        if (w2 > 0.01f)
        {
            Transform neck = guard.Model.GetBoneTransform(HumanBodyBones.Neck);
            Transform head = guard.Model.GetBoneTransform(HumanBodyBones.Head);
            if (neck != null && head != null)
            {
                Vector3 nearSide = Vector3.back;
                Vector3 aroundFront = neck.position + f * 0.08f + nearSide * 0.1f;
                Vector3 behindHead = head.position - f * 0.12f - nearSide * 0.05f + Vector3.down * 0.02f;
                Vector3 leftWrist = prisoner.LeftWristForGrip(behindHead), rightWrist = prisoner.WristForGrip(aroundFront);
                // Kneeling (an override clip) the prisoner's IK reads the override grips, standing the prop grips.
                if (prisoner.Overridden)
                    prisoner.SetOverrideGrips(leftWrist, w2, rightWrist, w2);
                else
                    prisoner.SetPropGrips(leftWrist, rightWrist, w2, w2);
            }
        }
        else if (hold.target <= 0f)
        {
            prisoner.ClearPropGrips();
            if (prisoner.Overridden) prisoner.SetOverrideGrips(Vector3.zero, 0f, Vector3.zero, 0f);
        }
    }

    // ------------------------------------------------------------------ the fall

    private void Ragdoll()
    {
        Animator model = guard.Model;
        foreach (var c in guard.GetComponents<Collider>()) c.enabled = false;
        foreach (var r in guard.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = true;

        // Velocities of the posed bones this frame, so the body carries on moving the way it was going.
        model.enabled = false;
        bodyMaterial = new PhysicsMaterial("Guard body") { bounciness = 0f, dynamicFriction = 0.8f, staticFriction = 0.9f,
            bounceCombine = PhysicsMaterialCombine.Minimum, frictionCombine = PhysicsMaterialCombine.Maximum };

        Transform hips = model.GetBoneTransform(HumanBodyBones.Hips);
        Transform chest = model.GetBoneTransform(HumanBodyBones.Chest);
        if (chest == null) chest = model.GetBoneTransform(HumanBodyBones.Spine);
        Transform head = model.GetBoneTransform(HumanBodyBones.Head);
        Vector3 bend = Vector3.forward * side;     // his bending axis (the depth axis of the scene)
        Vector3 forward = Vector3.right * side;

        Rigidbody hipsBody = Part(hips, null, 16f, Shape.Box, chest, 0.17f, bend, forward, -10f, 10f, 10f);
        chestBody = Part(chest, hipsBody, 22f, Shape.Box, head, 0.17f, bend, forward, -30f, 20f, 15f);
        headBody = Part(head, chestBody, 5f, Shape.Sphere, null, 0.11f, bend, forward, -40f, 30f, 25f);
        foreach (bool left in new[] { true, false })
        {
            Transform thigh = model.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            Transform shin = model.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            Transform foot = model.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            Transform arm = model.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform forearm = model.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform hand = model.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Rigidbody thighBody = Part(thigh, hipsBody, 9f, Shape.Capsule, shin, 0.085f, bend, forward, -30f, 95f, 25f);
            Part(shin, thighBody, 5f, Shape.Capsule, foot, 0.065f, bend, forward, -140f, 0f, 4f);
            Rigidbody armBody = Part(arm, chestBody, 3f, Shape.Capsule, forearm, 0.055f, bend, forward, -70f, 60f, 50f);
            Part(forearm, armBody, 2f, Shape.Capsule, hand, 0.045f, bend, forward, -100f, 0f, 4f);
        }

        // The prisoner never collides with him; a slow slump forward and towards the camera side.
        Collider hero = player.GetComponent<Collider>();
        foreach (Rigidbody body in bodies)
        {
            foreach (Collider c in body.GetComponents<Collider>())
            {
                if (hero != null) Physics.IgnoreCollision(c, hero);
                c.sharedMaterial = bodyMaterial;
            }
            // Limp from kneeling he pitches forward onto his front: the higher the part, the faster it goes.
            float height = Mathf.Clamp01((body.position.y - guard.transform.position.y) / 1.2f);
            body.linearVelocity = forward * (1.5f * height * height) + Vector3.back * (0.2f * height) + Vector3.down * 0.1f;
        }
    }

    // Muscle tone: every joint first holds the kneeling pose, then lets go over toneFade seconds,
    // so the body folds and tips instead of dropping like a puppet with cut strings.
    private IEnumerator FadeTone()
    {
        const float startSpring = 320f, startDamper = 30f;
        for (float t = 0f; t < toneFade; t += Time.deltaTime)
        {
            float k = 1f - Mathf.SmoothStep(0f, 1f, t / toneFade);
            var drive = new JointDrive { positionSpring = startSpring * k * k, positionDamper = startDamper * k + 4f, maximumForce = float.MaxValue };
            foreach (ConfigurableJoint j in joints)
                if (j != null) j.slerpDrive = drive;
            yield return null;
        }
        var off = new JointDrive { positionSpring = 0f, positionDamper = 4f, maximumForce = float.MaxValue };
        foreach (ConfigurableJoint j in joints)
            if (j != null) j.slerpDrive = off;
    }

    private bool BodyLanded()
    {
        // The chest or the head is down on the concrete and has stopped falling.
        foreach (Rigidbody body in new[] { chestBody, headBody })
            if (body != null && body.position.y < 0.32f && body.linearVelocity.y > -0.6f)
                return true;
        return false;
    }

    private enum Shape { Box, Capsule, Sphere }

    private Rigidbody Part(Transform bone, Rigidbody parent, float mass, Shape shape, Transform end, float radius,
        Vector3 bendAxis, Vector3 forward, float lowFlex, float highFlex, float swing)
    {
        if (bone == null)
            return parent;
        Vector3 tip = end != null ? end.position : bone.position + Vector3.up * radius;
        Vector3 along = tip - bone.position;
        float length = Mathf.Max(along.magnitude, radius * 2f);
        Vector3 localAlong = bone.InverseTransformVector(along);
        float scale = Mathf.Max(1e-4f, bone.lossyScale.x);
        switch (shape)
        {
            case Shape.Sphere:
                var sphere = bone.gameObject.AddComponent<SphereCollider>();
                sphere.radius = radius / scale;
                sphere.center = bone.InverseTransformVector(Vector3.up * radius * 0.5f);
                break;
            case Shape.Box:
                var box = bone.gameObject.AddComponent<BoxCollider>();
                box.center = localAlong * 0.5f;
                Vector3 size = Vector3.one * (radius * 2f / scale);
                int axis = LongestAxis(localAlong);
                size[axis] = Mathf.Abs(localAlong[axis]);
                box.size = size;
                break;
            default:
                var capsule = bone.gameObject.AddComponent<CapsuleCollider>();
                capsule.direction = LongestAxis(localAlong);
                capsule.center = localAlong * 0.5f;
                capsule.radius = radius / scale;
                capsule.height = length / scale;
                break;
        }
        var body = bone.gameObject.AddComponent<Rigidbody>();
        body.mass = mass;
        body.linearDamping = 0.2f;
        body.angularDamping = 1.5f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;   // no falling through the floor
        body.solverIterations = 12;
        body.maxDepenetrationVelocity = 1f;
        bodies.Add(body);
        if (parent != null)
        {
            // Flexion about the scene's depth axis (knees, elbows, hips bend in the side view), limited
            // swing either side; the slerp drive is the muscle tone (FadeTone).
            var joint = bone.gameObject.AddComponent<ConfigurableJoint>();
            joint.connectedBody = parent;
            joint.axis = bone.InverseTransformDirection(bendAxis);
            joint.secondaryAxis = bone.InverseTransformDirection(forward);
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
            joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Limited;
            joint.lowAngularXLimit = new SoftJointLimit { limit = Mathf.Min(lowFlex, highFlex) };
            joint.highAngularXLimit = new SoftJointLimit { limit = Mathf.Max(lowFlex, highFlex) };
            joint.angularYLimit = new SoftJointLimit { limit = swing };
            joint.angularZLimit = new SoftJointLimit { limit = swing };
            joint.rotationDriveMode = RotationDriveMode.Slerp;
            joint.targetRotation = Quaternion.identity;     // the pose he was in when he went limp
            joint.projectionMode = JointProjectionMode.PositionAndRotation;
            joints.Add(joint);
        }
        return body;
    }

    private static int LongestAxis(Vector3 v)
    {
        Vector3 a = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        return a.x >= a.y && a.x >= a.z ? 0 : a.y >= a.z ? 1 : 2;
    }

    // Once he lies still the body is frozen and its physics and skinning extras switched off.
    private IEnumerator FreezeWhenStill()
    {
        float still = 0f;
        for (float t = 0f; t < 4f && still < 0.5f; t += Time.deltaTime)
        {
            bool moving = false;
            foreach (Rigidbody body in bodies)
                if (body != null && !body.isKinematic && (body.linearVelocity.sqrMagnitude > 0.01f || body.angularVelocity.sqrMagnitude > 0.05f))
                    moving = true;
            still = moving ? 0f : still + Time.deltaTime;
            yield return null;
        }
        foreach (ConfigurableJoint j in joints)
            if (j != null) Destroy(j);
        foreach (Rigidbody body in bodies)
        {
            if (body == null) continue;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            foreach (Collider c in body.GetComponents<Collider>()) c.enabled = false;
        }
        foreach (var r in guard.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = false;
    }

    // ------------------------------------------------------------------ bone helpers

    // Rotates a bone about its own pivot so its 'up' leans the given way by degrees.
    private static void Tilt(Transform bone, Vector3 towards, float degrees)
    {
        if (bone == null || Mathf.Abs(degrees) < 0.01f) return;
        Vector3 axis = Vector3.Cross(Vector3.up, towards).normalized;
        bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
    }

    private static void Twist(Transform bone, float degrees)
    {
        if (bone == null || Mathf.Abs(degrees) < 0.01f) return;
        bone.rotation = Quaternion.AngleAxis(degrees, Vector3.up) * bone.rotation;
    }

    // Swings a bone about its pivot so the direction to 'child' turns towards 'target', by weight.
    private static void Aim(Transform bone, Vector3 child, Vector3 target, float weight)
    {
        if (bone == null || weight <= 0f) return;
        Vector3 from = child - bone.position;
        Vector3 to = target - bone.position;
        if (from.sqrMagnitude < 1e-6f || to.sqrMagnitude < 1e-6f) return;
        Quaternion turn = Quaternion.FromToRotation(from, to);
        bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, Mathf.Clamp01(weight)) * bone.rotation;
    }
}
