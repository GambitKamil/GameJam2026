using System.Collections;
using UnityEngine;

// Lets the prisoner climb into the cart and pull the canvas over himself.
// While hidden he rides with the cart and cameras cannot see him.
public sealed class CartHidingController : MonoBehaviour
{
    [SerializeField] private CartController cart;
    [SerializeField] private SideViewPlayer player;
    [Tooltip("Canvas cover shown over the cart while someone is inside.")]
    [SerializeField] private GameObject cover;
    [SerializeField, Min(0.05f)] private float climbSeconds = 0.35f;
    [SerializeField, Min(0.1f)] private float exitClearance = 0.5f;
    [SerializeField] private AudioSource rustle;

    public bool IsHidden { get; private set; }
    public bool Busy => routine != null;

    private Rigidbody body;
    private CapsuleCollider capsule;
    private CellMotion motion;
    private PrisonerAnimatorBridge prisoner;
    private Transform hips;
    private PropClip cartVisual;
    private Transform basket;
    private float entryLane;
    private const float LidCloseStart = 74f / 155f;
    private const float LidClosed = 92f / 155f;
    // Only the parts this script switched off; the animation rig inside the prisoner stays hidden.
    private readonly System.Collections.Generic.List<Renderer> hiddenParts = new System.Collections.Generic.List<Renderer>();
    private Coroutine routine;
    private int entrySide = -1;

    private float SoleOffset => capsule.center.y - capsule.height * 0.5f;

    private void Awake()
    {
        body = player.GetComponent<Rigidbody>();
        capsule = player.GetComponent<CapsuleCollider>();
        motion = player.GetComponent<CellMotion>();
        prisoner = player.GetComponentInChildren<PrisonerAnimatorBridge>();
        if (prisoner != null)
            hips = prisoner.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips);
        foreach (PropClip prop in cart.GetComponentsInChildren<PropClip>())
            if (prop.Key == "LaundryCart")
            {
                cartVisual = prop;
                basket = prop.transform.Find("Laundry cart");
                break;
            }
        if (cover != null) cover.SetActive(false);
    }

    public bool CanEnter(float reach)
    {
        if (IsHidden || Busy || !player.IsGrounded)
            return false;
        float gap = Mathf.Abs(body.position.x - cart.X) - cart.HalfLength;
        return gap < reach;
    }

    public void Enter()
    {
        if (IsHidden || Busy) return;
        entryLane = body.position.z;
        entrySide = body.position.x < cart.X ? -1 : 1;
        routine = StartCoroutine(ClimbIn());
    }

    public void Exit()
    {
        if (!IsHidden || Busy) return;
        if (TryGetExit(out Vector3 landing))
            routine = StartCoroutine(ClimbOut(landing));
    }

    private IEnumerator ClimbIn()
    {
        player.SetDoorwayWalk(true);
        capsule.enabled = false;
        int facing = -entrySide;
        if (motion != null) motion.Face(facing);
        Vector3 start = body.position;
        Vector3 hipAtTakeoff = hips != null ? hips.position - start : Vector3.zero;
        float duration = Mathf.Max(0.72f, climbSeconds);
        const string jump = "JumpIntoBasket";
        const float takeoff = 18f / 155f;
        const float landing = 42f / 155f;
        prisoner?.BeginOverride(jump, rate: 0f, blend: 0.09f, startAt: takeoff);
        prisoner?.SetOverridePose(facing, 0f);

        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = elapsed / duration;
            float across = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.10f, 0.83f, t));
            float rise = Mathf.Sin(Mathf.PI * t);
            Vector3 point = Vector3.Lerp(start, SeatPosition(), across) + Vector3.up * (rise * 0.82f);
            Place(point);
            if (prisoner != null)
            {
                prisoner.ScrubOverride(Mathf.Lerp(takeoff, landing, t));
                Vector3 hipOffset = Vector3.Lerp(hipAtTakeoff, Vector3.zero, across);
                prisoner.AnchorHips(true, player.transform.InverseTransformVector(hipOffset));
            }
            yield return null;
        }

        // The player and his visible pose land at the same point even while the cart coasts.
        Place(SeatPosition());
        prisoner?.ScrubOverride(landing);
        prisoner?.AnchorHips(true);
        yield return null;
        Place(SeatPosition());
        SetVisible(false);
        prisoner?.EndOverride();
        IsHidden = true;
        Play(0.9f);
        if (cartVisual != null)
        {
            const float coverSeconds = 0.32f;
            for (float elapsed = 0f; elapsed < coverSeconds; elapsed += Time.deltaTime)
            {
                Place(SeatPosition());
                cartVisual.Pose(Mathf.Lerp(LidCloseStart, LidClosed, elapsed / coverSeconds));
                yield return null;
            }
        }
        SetCover(true);
        routine = null;
    }

    private IEnumerator ClimbOut(Vector3 to)
    {
        SetCover(false);
        IsHidden = false;
        Vector3 from = SeatPosition();
        int facing = to.x >= from.x ? 1 : -1;
        if (motion != null) motion.Face(facing);
        SetVisible(true);
        Play(1.1f);
        // Kamil's JumpOutOfBasket: lid flung open, a grip on the far rim, one leg then the other over, drop
        // and absorb. Scrubbed in step with the path out; the hips ride the path, the clip moves the limbs.
        const string vault = "JumpOutOfBasket";
        bool animated = prisoner != null && prisoner.HasState(vault);
        const float fromTime = 0.30f, toTime = 0.90f;
        float duration = animated ? 1.15f : climbSeconds;
        if (animated)
        {
            prisoner.BeginOverride(vault, 0f, false, 0.08f, fromTime);
            prisoner.SetOverridePose(facing, 0f);
        }
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float u = t / duration;
            float across = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.85f, u));
            float rise = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.15f)) * 0.45f;
            Place(Vector3.Lerp(from, to, across) + Vector3.up * rise);
            if (animated)
            {
                prisoner.ScrubOverride(Mathf.Lerp(fromTime, toTime, u));
                prisoner.AnchorHips(true);
            }
            yield return null;
        }
        Place(to);
        prisoner?.EndOverride("Idle");
        capsule.enabled = true;
        Physics.SyncTransforms();
        player.SetDoorwayWalk(false);
        if (motion != null)
        {
            motion.EndAction();
            motion.ResetFooting();
        }
        routine = null;
    }

    private void SetCover(bool closed)
    {
        if (cartVisual != null)
            cartVisual.Pose(closed ? LidClosed : 0f);
        if (cover != null)
            cover.SetActive(closed && cartVisual == null);
    }

    private void LateUpdate()
    {
        if (IsHidden && !Busy)
            Place(SeatPosition());
    }

    private void FixedUpdate()
    {
        if (IsHidden && !Busy)
            Place(SeatPosition());
    }

    private Vector3 SeatPosition()
    {
        // Center on the modeled canvas bin; it has a small authored offset from the collider.
        return basket != null
            ? basket.position + cart.transform.up * 0.63f
            : cart.Seat + Vector3.up * 0.18f;
    }

    private void Place(Vector3 p)
    {
        player.PlaceInDoorway(p, player.transform.rotation);
    }

    // Climb out on the side he came in from as long as the floor and headroom allow it.
    private bool TryGetExit(out Vector3 landing)
    {
        float offset = cart.HalfLength + exitClearance;
        return TryGetLanding(cart.X + entrySide * offset, out landing) ||
               TryGetLanding(cart.X - entrySide * offset, out landing);
    }

    private bool TryGetLanding(float x, out Vector3 landing)
    {
        landing = default;
        if (x < cart.MinX - 1.5f || x > cart.MaxX + 6f) return false;
        var origin = new Vector3(x, cart.Seat.y + 1.5f, entryLane);
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit floor, 3f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || floor.normal.y < 0.6f)
            return false;
        Vector3 bottom = floor.point + Vector3.up * (capsule.radius + 0.05f);
        Vector3 top = bottom + Vector3.up * Mathf.Max(0f, capsule.height - capsule.radius * 2f - 0.1f);
        if (Physics.CheckCapsule(bottom, top, capsule.radius * 0.9f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return false;
        landing = floor.point + Vector3.up * (0.03f - SoleOffset);
        return true;
    }

    private void SetVisible(bool visible)
    {
        if (!visible)
        {
            hiddenParts.Clear();
            foreach (Renderer r in player.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                r.enabled = false;
                hiddenParts.Add(r);
            }
            return;
        }

        foreach (Renderer r in hiddenParts)
            if (r != null) r.enabled = true;
        hiddenParts.Clear();
    }

    private void Play(float pitch)
    {
        if (rustle == null || rustle.clip == null) return;
        rustle.pitch = pitch;
        rustle.Play();
    }

    // Respawn: drop out of the cart immediately, wherever the checkpoint puts him.
    public void ForceOut()
    {
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
        SetCover(false);
        IsHidden = false;
        SetVisible(true);
        capsule.enabled = true;
        prisoner?.EndOverride();
        if (motion != null) motion.ResetFooting();
    }
}
