using System.Collections;
using UnityEngine;

// The night guard who comes into the cell: the same Blender guard, uniform, cap and torch as the corridor
// patrol (a copy of that object, saved as the CellGuard prefab), driven here by a small set of moves the
// cell scenes ask for: walk to a spot, turn, look about, point the torch at something.
// The torch light rides in his right hand and swings smoothly towards what he looks at.
// Seeing: the torch cone with a line of sight, plus a short range straight ahead of him (as in the corridor).
[DisallowMultipleComponent]
public sealed class CellGuardController : MonoBehaviour
{
    [Header("Parts (from the corridor guard)")]
    [SerializeField] private Animator model;
    [SerializeField] private Light torch;
    [SerializeField] private Renderer torchHaze;
    [SerializeField] private SkinnedMeshRenderer flashlightMesh;
    [SerializeField] private DetectionMeter meter;

    [Header("Movement")]
    [Tooltip("Depth of his walking lane (the prisoner walks at z = 0, the furniture is behind).")]
    [SerializeField] private float laneZ = 0.3f;
    [SerializeField, Min(0.2f)] private float walkSpeed = 1.15f;
    [Tooltip("Ground speed of the Walk clip in m/s at scale 1 (as GuardAnimatorBridge).")]
    [SerializeField, Min(0.1f)] private float walkClipSpeed = 1.4f;
    [SerializeField, Min(0.1f)] private float turnSeconds = 0.75f;
    [Tooltip("Ground speed of the Run clip in m/s at scale 1 (as GuardAnimatorBridge).")]
    [SerializeField, Min(0.1f)] private float runClipSpeed = 4.2f;
    [SerializeField, Min(0.1f)] private float stepLength = 0.72f;

    [Header("Torch")]
    [SerializeField, Min(10f)] private float torchTurnSpeed = 90f;
    [Tooltip("Torch position relative to the right hand bone, in the hand's space.")]
    [SerializeField] private Vector3 torchInHand = new Vector3(0f, 0.04f, 0.08f);

    [Header("Seeing")]
    [Tooltip("A standing prisoner this close in front of him is seen even outside the beam.")]
    [SerializeField, Min(0f)] private float closeRange = 1.7f;
    [SerializeField] private LayerMask occluders = Physics.DefaultRaycastLayers;

    private Transform hand;
    private Transform head;
    private PrisonSfx steps;
    private AudioClip[] bootSteps;
    private int lastStep;
    private float stridePhase;
    private string animState;
    private Vector3 lookTarget;
    private bool hasLookTarget;
    private Quaternion beam;
    private float yaw;          // root yaw: 90 faces +X, -90 faces -X (turns go through the rear wall, yaw 0)
    private bool knockedOut;
    private float speedNow;

    public int Facing => Mathf.Sin(yaw * Mathf.Deg2Rad) >= 0f ? 1 : -1;
    public bool Turning { get; private set; }
    public bool Walking { get; private set; }
    public bool KnockedOut => knockedOut;
    // Chasing: fast moves play the Run clip instead of a hurried walk.
    public bool Run { get; set; }
    public Animator Model => model;
    public Light Torch => torch;
    public Renderer TorchHaze => torchHaze;
    public SkinnedMeshRenderer FlashlightMesh => flashlightMesh;
    public DetectionMeter Meter => meter;
    public Transform Hand => hand;
    public Transform Head => head;
    public float LaneZ => laneZ;
    public Vector3 ChestPoint => transform.position + Vector3.up * 1.25f;
    // Where the torch is pointing on its own (no target): ahead and a little down.
    public Vector3 AheadPoint => transform.position + new Vector3(Facing * 4f, 0.2f, 0.2f);

    private void Awake()
    {
        if (model == null) model = GetComponentInChildren<Animator>(true);
        model.applyRootMotion = false;
        model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        hand = model.GetBoneTransform(HumanBodyBones.RightHand);
        head = model.GetBoneTransform(HumanBodyBones.Head);
        steps = PrisonSfx.Create(transform, "Guard boots", 16f);
        bootSteps = PrisonSfx.LoadSteps(guard: true);
        yaw = transform.eulerAngles.y;
        beam = torch != null ? torch.transform.rotation : Quaternion.identity;

        // The corridor patrol feeds its haze cone a line-of-sight texture; here the cone is simply whole.
        if (torchHaze != null)
        {
            var open = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            open.SetPixel(0, 0, new Color(1f, 0f, 0f, 1f));
            open.Apply(false);
            var block = new MaterialPropertyBlock();
            block.SetTexture("_Visibility", open);
            torchHaze.SetPropertyBlock(block);
        }
    }

    // ------------------------------------------------------------------ moves

    public void PlaceAt(float x, int facing)
    {
        yaw = facing >= 0 ? 90f : -90f;
        transform.SetPositionAndRotation(new Vector3(x, transform.position.y, laneZ), Quaternion.Euler(0f, yaw, 0f));
    }

    public IEnumerator WalkTo(float x, float speedScale = 1f)
    {
        int direction = x >= transform.position.x ? 1 : -1;
        if (direction != Facing)
            yield return TurnTo(direction);
        Walking = true;
        float speed = walkSpeed * speedScale;
        float startX = transform.position.x;
        float distance = Mathf.Abs(x - startX);
        float travelled = 0f;
        while (travelled < distance && !knockedOut)
        {
            // Ease in over the first half metre and out over the last.
            float ease = Mathf.Clamp01(Mathf.Min(travelled + 0.15f, distance - travelled + 0.1f) / 0.5f);
            float step = speed * Mathf.Lerp(0.35f, 1f, ease) * Time.deltaTime;
            travelled = Mathf.Min(distance, travelled + step);
            speedNow = step / Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 p = transform.position;
            p.x = startX + direction * travelled;
            p.z = Mathf.MoveTowards(p.z, laneZ, Time.deltaTime * 0.6f);
            transform.position = p;
            Footsteps(step);
            yield return null;
        }
        speedNow = 0f;
        Walking = false;
    }

    // One frame of a pursuit driven from outside (the city chase): move towards x at this speed, facing it.
    public void Step(float x, float speed)
    {
        if (knockedOut || Turning) return;
        float dt = Time.deltaTime;
        Vector3 p = transform.position;
        float next = Mathf.MoveTowards(p.x, x, Mathf.Max(0f, speed) * dt);
        float moved = Mathf.Abs(next - p.x);
        Walking = moved > 1e-4f;
        speedNow = dt > 0f ? moved / dt : 0f;
        p.x = next;
        p.z = Mathf.MoveTowards(p.z, laneZ, dt * 0.6f);
        transform.position = p;
        Footsteps(moved);
    }

    // Walk along any path at the ground (the doorway), keeping the body facing the way he goes.
    public IEnumerator WalkPath(Vector3 from, Vector3 to, float speedScale = 1f)
    {
        Walking = true;
        float distance = Vector3.Distance(from, to);
        float speed = walkSpeed * speedScale;
        for (float d = 0f; d < distance && !knockedOut;)
        {
            float step = speed * Time.deltaTime;
            d = Mathf.Min(distance, d + step);
            speedNow = speed;
            transform.position = Vector3.Lerp(from, to, d / distance);
            Footsteps(step);
            yield return null;
        }
        speedNow = 0f;
        Walking = false;
    }

    public IEnumerator TurnTo(int facing)
    {
        if (facing == Facing && !Turning)
            yield break;
        Turning = true;
        float from = yaw;
        float to = facing >= 0 ? 90f : -90f;
        // Through yaw 0: his back passes the camera, never his face, like the corridor guard.
        // He steps round on the spot (the walk cycle, slowed), so the feet move while the body turns.
        speedNow = walkSpeed * 0.55f;
        for (float t = 0f; t < turnSeconds && !knockedOut; t += Time.deltaTime)
        {
            yaw = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / turnSeconds));
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Footsteps(Time.deltaTime * speedNow * 0.8f);
            yield return null;
        }
        yaw = to;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        speedNow = 0f;
        Turning = false;
    }

    // A slow look over one shoulder (head and torch), then back.
    public IEnumerator LookAround(bool left, float seconds)
    {
        string state = left ? "Look_Back_L" : "Look_Back_R";
        PlayState(state, 0.3f);
        lockState = state;
        yield return new WaitForSeconds(seconds);
        lockState = null;
    }

    private string lockState;

    public void AimAt(Vector3 point)
    {
        lookTarget = point;
        hasLookTarget = true;
    }

    public void AimAhead() => hasLookTarget = false;

    // A walk or turn coroutine was stopped from outside: settle on the side he mostly faces.
    public void StopMoving()
    {
        Walking = Turning = false;
        speedNow = 0f;
        yaw = Facing > 0 ? 90f : -90f;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    public void SetKnockedOut()
    {
        knockedOut = true;
        Walking = Turning = false;
        steps.Stop();
        if (meter != null) meter.Level = 0f;
    }

    // ------------------------------------------------------------------ seeing

    public bool CanSee(Vector3 point, Collider body, bool standing)
    {
        if (knockedOut || torch == null || !torch.enabled)
            return false;
        Vector3 origin = torch.transform.position;
        Vector3 ray = point - origin;
        float toPlayer = point.x - transform.position.x;
        bool close = standing && Mathf.Abs(toPlayer) < closeRange && toPlayer * Facing > 0f && !Turning;
        if (!close)
        {
            if (ray.sqrMagnitude > torch.range * torch.range)
                return false;
            if (Vector3.Dot(torch.transform.forward, ray.normalized) < Mathf.Cos(torch.spotAngle * 0.5f * Mathf.Deg2Rad))
                return false;
        }
        if (!Physics.Linecast(origin, point, out RaycastHit hit, occluders, QueryTriggerInteraction.Ignore))
            return true;
        return hit.collider == body || (body != null && hit.rigidbody != null && hit.rigidbody == body.attachedRigidbody);
    }

    // ------------------------------------------------------------------ per frame

    private void Update()
    {
        if (knockedOut || model == null || !model.enabled)
            return;
        bool stepping = Walking || Turning;
        bool running = Run && Walking && speedNow > 2.2f;
        string wanted = lockState ?? (running ? "Run" : stepping ? "Walk" : "Idle");
        if (wanted != animState)
            PlayState(wanted, 0.25f);
        float scale = Mathf.Max(0.01f, transform.lossyScale.y);
        model.speed = lockState != null || !stepping ? 1f
            : running ? Mathf.Clamp(speedNow / (runClipSpeed * scale), 0.6f, 1.5f)
            : Mathf.Clamp(speedNow / (walkClipSpeed * scale), 0.4f, 1.4f);
    }

    private void LateUpdate()
    {
        if (knockedOut || torch == null || hand == null)
            return;
        // The light sits in the hand; its direction is smoothed so it sweeps instead of snapping.
        torch.transform.position = hand.TransformPoint(torchInHand);
        Vector3 target = hasLookTarget ? lookTarget : AheadPoint;
        Vector3 direction = target - torch.transform.position;
        if (direction.sqrMagnitude > 1e-4f)
        {
            Quaternion goal = Quaternion.LookRotation(direction.normalized, Vector3.up);
            beam = Quaternion.RotateTowards(beam, goal, torchTurnSpeed * Time.deltaTime);
        }
        // Each boot nods the beam a little.
        float nod = Walking ? Mathf.Sin(stridePhase * Mathf.PI * 2f) * 0.8f : 0f;
        torch.transform.rotation = beam * Quaternion.Euler(nod, 0f, 0f);
    }

    private void PlayState(string state, float blend)
    {
        if (model == null || !model.HasState(0, Animator.StringToHash(state)))
            return;
        model.CrossFadeInFixedTime(state, blend);
        animState = state;
    }

    private void Footsteps(float travelled)
    {
        float before = stridePhase;
        stridePhase += travelled / stepLength;
        if (Mathf.FloorToInt(before) != Mathf.FloorToInt(stridePhase))
            steps.PlayStep(bootSteps, ref lastStep, 0.85f);
    }
}
