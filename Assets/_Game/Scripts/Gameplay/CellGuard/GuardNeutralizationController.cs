using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The one scripted fight of the cell, not a combat system. Crept up right behind the guard while he is
// busy and has not noticed, a tap on the guard starts a rear choke hold (about four and a half seconds,
// controls locked, nothing bloody):
//   the prisoner steps in and locks his arm round the guard's neck from behind; the startled guard drops
//   his torch and claws at the arm, leaning back and twisting; his struggle weakens, his knees give, he
//   sinks with the prisoner crouching down with him; he goes limp and slumps to the floor unconscious.
//   His keys fall from his belt; the prisoner stays crouched, breathing hard, then gets up.
// The guard's pose is his own idle clip bent by hand on top (lean, head, arms up to the choking arm,
// knees); the final slump is a short physics fall of his body, which then lies still.
public sealed class GuardNeutralizationController : MonoBehaviour
{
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

    [Header("Feel (seconds)")]
    [SerializeField, Min(0.5f)] private float struggleSeconds = 1.6f;
    [SerializeField, Min(0.3f)] private float sinkSeconds = 0.8f;
    [SerializeField, Min(0.5f)] private float breathingSeconds = 1.2f;

    private CellMotion motion;
    private PrisonerAnimatorBridge prisoner;
    private PrisonSfx sound;
    private AudioClip[] landings;
    private AudioClip[] heroSteps;
    private AudioClip[] guardSteps;
    private int lastStep;
    private readonly List<Rigidbody> bodies = new List<Rigidbody>();

    // The guard's hand-made pose on top of his idle clip, applied in LateUpdate while posing.
    private bool posing;
    private int poseSide = 1;
    private float lean, headBack, armsUp, kneel, writhe;
    private Vector3 modelHome;

    public bool Running { get; private set; }
    public bool Done { get; private set; }
    public System.Action Finished;

    private void Awake()
    {
        motion = player.GetComponent<CellMotion>();
        prisoner = player.GetComponentInChildren<PrisonerAnimatorBridge>();
        sound = PrisonSfx.Create(transform, "Struggle");
        landings = PrisonSfx.LoadAll("Landing");
        heroSteps = PrisonSfx.LoadSteps(guard: false);
        guardSteps = PrisonSfx.LoadSteps(guard: true);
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

    private IEnumerator Run()
    {
        Running = true;
        search.Halt();
        player.SetDoorwayWalk(true);
        int side = guard.Facing;
        poseSide = side;
        Vector3 forward = Vector3.right * side;
        Vector3 heroFrom = player.transform.position;
        Quaternion heroRotation = player.transform.rotation;
        Vector3 guardPos = guard.transform.position;
        modelHome = guard.Model.transform.localPosition;
        if (cameraDirector != null)
            cameraDirector.Look(guardPos + Vector3.up * 0.7f, heroFrom, 0.8f, 0.5f, 0.55f);

        // 1. Two quick steps in, close against his back.
        motion.Face(side);
        Vector3 behind = new Vector3(guardPos.x - side * 0.34f, heroFrom.y, guardPos.z - 0.12f);
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            player.PlaceInDoorway(Vector3.Lerp(heroFrom, behind, Mathf.SmoothStep(0f, 1f, t / 0.3f)), heroRotation, stepping: true);
            yield return null;
        }
        player.PlaceInDoorway(behind, heroRotation);
        sound.PlayStep(heroSteps, ref lastStep, 0.6f);

        // 2. The arm goes round his neck. He jerks, the torch falls from his hand.
        guard.SetKnockedOut();          // his own walking and torch aiming stop here
        posing = true;
        Haptics.Play(Haptics.Strength.Medium);
        sound.Play(ProceduralSfx.Rustle, 0.8f);
        StartCoroutine(flashlight.Drop(guard, -side));
        if (cameraDirector != null) cameraDirector.Shake(0.05f, 0.25f);
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.3f);
            lean = 0.6f * k; headBack = 0.8f * k; armsUp = 0.5f * k; writhe = 1f;
            HoldNeck(k);
            yield return null;
        }

        // 3. The struggle: he claws at the arm, twists and pushes back; it weakens.
        float nextScuff = 0f;
        for (float t = 0f; t < struggleSeconds; t += Time.deltaTime)
        {
            float k = t / struggleSeconds;
            lean = Mathf.Lerp(0.6f, 0.9f, k);
            headBack = Mathf.Lerp(0.8f, 1f, k);
            armsUp = Mathf.Lerp(1f, 0.55f, k * k);
            writhe = Mathf.Lerp(1f, 0.25f, k);
            HoldNeck(1f);
            if (t >= nextScuff)
            {
                nextScuff = t + Random.Range(0.28f, 0.45f) * (1f + k);
                sound.PlayStep(guardSteps, ref lastStep, Mathf.Lerp(0.55f, 0.2f, k));
                if (Random.value < 0.5f) sound.Play(ProceduralSfx.Rustle, Mathf.Lerp(0.6f, 0.25f, k));
                Haptics.Play(Haptics.Strength.Light);
            }
            yield return null;
        }

        // 4. His knees go. Both go down, the prisoner crouching with him, still holding on.
        if (prisoner != null)
        {
            prisoner.BeginOverride("CrouchIdle", 1f, true, 0.35f);
            prisoner.SetOverridePose(side, 0f);
            prisoner.ClampFeet(true, pin: true);   // the crouch clip keeps its feet on the floor
        }
        for (float t = 0f; t < sinkSeconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / sinkSeconds);
            kneel = k;
            armsUp = Mathf.Lerp(0.55f, 0f, k);
            writhe = Mathf.Lerp(0.25f, 0f, k);
            lean = Mathf.Lerp(0.9f, 0.6f, k);
            HoldNeck(1f);
            yield return null;
        }
        sound.Play(ProceduralSfx.BodyThud, 0.5f);
        if (landings.Length > 0) sound.Play(landings[0], 0.45f);

        // 5. Limp. The prisoner lets go and he slumps forward onto the concrete; the keys fall.
        Vector3 beltPoint = guard.transform.position + Vector3.up * 0.55f;
        posing = false;
        Ragdoll(side, 0.6f);
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            HoldNeck(1f - t / 0.3f);
            yield return null;
        }
        prisoner?.ClearPropGrips();
        yield return new WaitForSeconds(0.25f);
        sound.Play(ProceduralSfx.BodyThud, 0.85f);
        if (landings.Length > 1) sound.Play(landings[1], 0.7f);
        Vector3 landing = new Vector3(guardPos.x + side * 0.1f, 0.02f, -0.32f);
        StartCoroutine(keys.Drop(beltPoint, landing));

        // 6. Crouched over him, breathing hard; then up, and the camera lets go.
        sound.Play(ProceduralSfx.Breath, 0.8f);
        if (cameraDirector != null)
            cameraDirector.Look(landing + Vector3.up * 0.3f, player.transform.position, 0.86f, 1.1f, 0.4f);
        yield return new WaitForSeconds(breathingSeconds);
        if (prisoner != null) prisoner.EndOverride();
        motion.EndAction();
        if (cameraDirector != null)
            cameraDirector.Release(1.4f);
        yield return new WaitForSeconds(0.6f);
        FreezeBody();
        player.SetDoorwayWalk(false);
        Running = false;
        Done = true;
        Finished?.Invoke();
    }

    // The prisoner's forearm across the front of the guard's neck, the other hand behind his head.
    private void HoldNeck(float weight)
    {
        if (prisoner == null) return;
        Animator model = guard.Model;
        Transform neck = model.GetBoneTransform(HumanBodyBones.Neck);
        Transform head = model.GetBoneTransform(HumanBodyBones.Head);
        if (neck == null || head == null) return;
        Vector3 forward = Vector3.right * poseSide;
        Vector3 nearSide = Vector3.back;    // towards the camera
        Vector3 aroundFront = neck.position + forward * 0.07f + nearSide * 0.09f;
        Vector3 behindHead = head.position - forward * 0.11f - nearSide * 0.06f;
        prisoner.SetPropGrips(prisoner.LeftWristForGrip(behindHead), prisoner.WristForGrip(aroundFront), weight, weight);
    }

    // Bends the guard on top of his idle clip: back against the prisoner, head pulled back, hands up at
    // the arm round his neck, twisting (writhe), and finally kneeling.
    private void LateUpdate()
    {
        if (!posing || guard == null)
            return;
        Animator model = guard.Model;
        Vector3 f = Vector3.right * poseSide;
        float time = Time.time;
        float twist = writhe * Mathf.Sin(time * 11f) * 1f + writhe * Mathf.Sin(time * 6.3f + 1f) * 0.6f;

        Tilt(model.GetBoneTransform(HumanBodyBones.Spine), -f, 9f * lean + 3f * twist);
        Tilt(model.GetBoneTransform(HumanBodyBones.Chest), -f, 8f * lean);
        Tilt(model.GetBoneTransform(HumanBodyBones.Neck), -f, 10f * headBack);
        Tilt(model.GetBoneTransform(HumanBodyBones.Head), -f, 14f * headBack + 4f * twist);

        Transform neck = model.GetBoneTransform(HumanBodyBones.Neck);
        foreach (bool left in new[] { true, false })
        {
            Transform upper = model.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform lower = model.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform hand = model.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (upper == null || lower == null || hand == null || neck == null) continue;
            float jitter = writhe * 0.05f * Mathf.Sin(time * (left ? 13f : 10f));
            Vector3 grab = neck.position + f * 0.1f + Vector3.back * (left ? -0.05f : 0.08f) + Vector3.up * (jitter - 0.04f);
            Vector3 elbow = Vector3.Lerp(upper.position, grab, 0.5f) + f * 0.22f - Vector3.up * 0.12f;
            Aim(upper, lower.position, elbow, armsUp);
            Aim(lower, hand.position, grab, armsUp);
        }

        // Knees: thighs forward, shins back under him, and the whole body lowered so the knees meet the floor.
        foreach (bool left in new[] { true, false })
        {
            Transform thigh = model.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            Transform shin = model.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            Transform foot = model.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            if (thigh == null || shin == null || foot == null) continue;
            Vector3 thighTo = thigh.position + (Vector3.down * Mathf.Cos(kneel * 1.25f) + f * Mathf.Sin(kneel * 1.25f)).normalized * 0.45f;
            Aim(thigh, shin.position, thighTo, kneel);
            Vector3 shinTo = shin.position + (Vector3.down * Mathf.Cos(kneel * 1.5f) - f * Mathf.Sin(kneel * 1.5f)).normalized * 0.45f;
            Aim(shin, foot.position, shinTo, kneel);
        }
        Transform hips = model.GetBoneTransform(HumanBodyBones.Hips);
        Transform leftFoot = model.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform leftKnee = model.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        Transform rightKnee = model.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        float sway = writhe * 0.03f * Mathf.Sin(time * 9f);
        float drop = 0f;
        if (leftKnee != null && rightKnee != null && kneel > 0f)
            drop = Mathf.Max(0f, Mathf.Min(leftKnee.position.y, rightKnee.position.y) - 0.06f) * kneel;
        model.transform.localPosition = modelHome;
        model.transform.position += Vector3.down * drop - f * (0.06f * lean) + f * sway;
    }

    // Rotates a bone about its own pivot so its 'up' leans the given way by degrees.
    private static void Tilt(Transform bone, Vector3 towards, float degrees)
    {
        if (bone == null) return;
        Vector3 axis = Vector3.Cross(Vector3.up, towards).normalized;
        bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
    }

    // Swings a bone about its pivot so the direction to 'child' turns towards 'target', by weight.
    private static void Aim(Transform bone, Vector3 child, Vector3 target, float weight)
    {
        if (weight <= 0f) return;
        Vector3 from = child - bone.position;
        Vector3 to = target - bone.position;
        if (from.sqrMagnitude < 1e-6f || to.sqrMagnitude < 1e-6f) return;
        Quaternion turn = Quaternion.FromToRotation(from, to);
        bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * bone.rotation;
    }

    // ------------------------------------------------------------------ the fall

    // push: forward speed (m/s) at shoulder height as he slumps.
    private void Ragdoll(int side, float push)
    {
        Animator model = guard.Model;
        foreach (var c in guard.GetComponents<Collider>()) c.enabled = false;
        foreach (var r in guard.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = true;
        model.enabled = false;

        Transform hips = model.GetBoneTransform(HumanBodyBones.Hips);
        Transform chest = model.GetBoneTransform(HumanBodyBones.Chest);
        if (chest == null) chest = model.GetBoneTransform(HumanBodyBones.Spine);
        Transform head = model.GetBoneTransform(HumanBodyBones.Head);
        Vector3 right = Vector3.forward * side;     // his bending axis (the depth axis of the scene)
        Vector3 forward = Vector3.right * side;

        Rigidbody hipsBody = Part(hips, null, 14f, Shape.Box, chest, 0.17f, right, forward, -10f, 10f, 10f);
        Rigidbody chestBody = Part(chest, hipsBody, 20f, Shape.Box, head, 0.17f, right, forward, -25f, 15f, 12f);
        Part(head, chestBody, 5f, Shape.Sphere, null, 0.11f, right, forward, -35f, 25f, 20f);
        foreach (bool left in new[] { true, false })
        {
            Transform thigh = model.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            Transform shin = model.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            Transform foot = model.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            Transform arm = model.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform forearm = model.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform hand = model.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Rigidbody thighBody = Part(thigh, hipsBody, 8f, Shape.Capsule, shin, 0.08f, right, forward, -20f, 70f, 25f);
            Part(shin, thighBody, 5f, Shape.Capsule, foot, 0.065f, right, forward, -80f, 0f, 3f);
            Rigidbody armBody = Part(arm, chestBody, 3f, Shape.Capsule, forearm, 0.055f, right, forward, -60f, 40f, 40f);
            Part(forearm, armBody, 2f, Shape.Capsule, hand, 0.045f, right, forward, -90f, 0f, 3f);
        }

        // Ignore the prisoner (he must not be pushed or trip) and let the body tip forward.
        Collider hero = player.GetComponent<Collider>();
        foreach (Rigidbody body in bodies)
        {
            foreach (Collider c in body.GetComponents<Collider>())
                if (hero != null) Physics.IgnoreCollision(c, hero);
            float height = Mathf.Clamp01((body.position.y - guard.transform.position.y) / 1.7f);
            body.linearVelocity = forward * (push * (0.3f + 0.7f * height)) + Vector3.down * 0.1f;
        }
    }

    private enum Shape { Box, Capsule, Sphere }

    private Rigidbody Part(Transform bone, Rigidbody parent, float mass, Shape shape, Transform end, float radius,
        Vector3 bendAxis, Vector3 forward, float lowTwist, float highTwist, float swing)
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
        body.linearDamping = 0.35f;
        body.angularDamping = 3f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.solverIterations = 12;
        body.maxDepenetrationVelocity = 1.5f;
        bodies.Add(body);
        if (parent != null)
        {
            var joint = bone.gameObject.AddComponent<CharacterJoint>();
            joint.connectedBody = parent;
            joint.axis = bone.InverseTransformDirection(bendAxis);
            joint.swingAxis = bone.InverseTransformDirection(forward);
            joint.lowTwistLimit = new SoftJointLimit { limit = lowTwist };
            joint.highTwistLimit = new SoftJointLimit { limit = highTwist };
            joint.swing1Limit = new SoftJointLimit { limit = swing };
            joint.swing2Limit = new SoftJointLimit { limit = swing };
            joint.enableProjection = true;
        }
        return body;
    }

    private static int LongestAxis(Vector3 v)
    {
        Vector3 a = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        return a.x >= a.y && a.x >= a.z ? 0 : a.y >= a.z ? 1 : 2;
    }

    // Once he lies still the body is frozen: no physics cost while the scene goes on.
    private void FreezeBody()
    {
        foreach (Rigidbody body in bodies)
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
    }
}
