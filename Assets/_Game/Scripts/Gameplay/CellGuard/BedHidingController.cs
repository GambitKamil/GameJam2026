using System.Collections;
using UnityEngine;

// Hiding under the bunk. Near the bunk the context action reads "Hide": the prisoner steps to the bunk's
// edge, sinks down and slides in on his back under the frame (the wake-up clip played in reverse, his hips
// guided down to the floor), and lies still. Walking is locked; the action now reads "Exit", and he slides
// back out the same way. No cuts: every part of the path is interpolated from where he is.
public sealed class BedHidingController : MonoBehaviour
{
    [SerializeField] private SideViewPlayer player;
    [SerializeField] private CellEscape cell;
    [Tooltip("The bunk's frame (its renderer bounds give the space underneath).")]
    [SerializeField] private Renderer bunkFrame;
    [SerializeField] private GuardNeutralizationController neutralizer;
    [SerializeField] private CellCameraDirector cameraDirector;

    [Header("Feel")]
    [SerializeField, Min(0.2f)] private float hideSeconds = 1.6f;
    [SerializeField, Min(0.2f)] private float exitSeconds = 1.4f;
    [Tooltip("How far from the bunk's ends (along X) he can still get under it.")]
    [SerializeField, Min(0f)] private float reach = 0.55f;
    [Tooltip("Hips height above the floor while lying underneath.")]
    [SerializeField] private float lyingHips = 0.18f;
    [Tooltip("Depth he lies at, as a share of the bunk's depth (0 front edge, 1 wall).")]
    [SerializeField, Range(0f, 1f)] private float depthShare = 0.48f;
    [Tooltip("Only after the gate is open: the first puzzle stays as it was.")]
    [SerializeField] private bool onlyAfterGate = true;

    private const float WakeStand = 112f / 120f;   // normalized time the wake-up clip is standing

    private CellMotion motion;
    private PrisonerAnimatorBridge prisoner;
    private PrisonSfx sound;
    private Vector3 laneSpot;
    private float laneY;

    public bool Hidden { get; private set; }
    public bool Busy { get; private set; }
    // Under the bunk or on the way in or out: the guard cannot make him out.
    public bool Concealed => Hidden || (Busy && depth > 0.55f);
    private float depth;

    private void Awake()
    {
        motion = player.GetComponent<CellMotion>();
        prisoner = player.GetComponentInChildren<PrisonerAnimatorBridge>();
        sound = PrisonSfx.Create(transform, "Bunk sounds");
    }

    public bool CanHide
    {
        get
        {
            if (Hidden || Busy || bunkFrame == null || motion.Busy || motion.WakingUp)
                return false;
            if (onlyAfterGate && (cell == null || !cell.IsGateOpen || cell.Leaving))
                return false;
            if (neutralizer != null && (neutralizer.Available || neutralizer.Running))
                return false;
            Bounds b = bunkFrame.bounds;
            float x = player.transform.position.x;
            return x > b.min.x - reach && x < b.max.x + reach && player.IsGrounded && SideViewPlayer.CanReadInput;
        }
    }

    private void Update()
    {
        if (!SideViewPlayer.CanReadInput || GameOverScreen.Showing)
            return;
        if (Busy)
            return;
        if (Hidden)
        {
            GameInput.OfferUse(bunkFrame.transform);
            if (GameInput.GetKeyDown(KeyCode.E))
                StartCoroutine(Exit());
            return;
        }
        if (!CanHide)
            return;
        GameInput.OfferUse(bunkFrame.transform);
        if (GameInput.GetKeyDown(KeyCode.E))
            StartCoroutine(Hide());
    }

    private Vector3 UnderSpot(float x)
    {
        Bounds b = bunkFrame.bounds;
        float under = Mathf.Lerp(b.min.z, b.max.z, depthShare);
        float clamped = Mathf.Clamp(x, b.min.x + 0.75f, b.max.x - 0.75f);
        return new Vector3(clamped, laneY, under);
    }

    private IEnumerator Hide()
    {
        Busy = true;
        laneY = player.transform.position.y;
        laneSpot = player.transform.position;
        Bounds b = bunkFrame.bounds;
        player.SetDoorwayWalk(true);
        Haptics.Play(Haptics.Strength.Light);
        sound.Play(ProceduralSfx.Rustle, 0.55f);

        // 1. A step to the bunk's front edge, still on his feet.
        Vector3 under = UnderSpot(laneSpot.x);
        Vector3 edge = new Vector3(under.x, laneY, b.min.z - 0.32f);
        Quaternion rotation = player.transform.rotation;
        yield return Step(laneSpot, edge, rotation, 0.38f);

        // 2. Down and in: the wake-up played backwards (standing -> sitting -> lying), hips sinking to the floor.
        prisoner.BeginOverride("WakeUp", 0f, false, 0.25f, WakeStand);
        prisoner.SetOverrideRotation(Quaternion.Euler(0f, 180f, 0f));
        if (cameraDirector != null)
            cameraDirector.Look(under, player.transform.position, 0.9f, 1.2f, 0.4f);
        sound.Play(ProceduralSfx.Creak, 0.32f);
        float hipsDrop = lyingHips - laneY;
        for (float t = 0f; t < hideSeconds; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / hideSeconds);
            prisoner.ScrubOverride(Mathf.Lerp(WakeStand, 0f, Mathf.SmoothStep(0f, 1f, k)), t > 0.25f);
            // Sink first, then slide in under the frame (never through it).
            float sink = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.55f));
            float slide = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - 0.3f) / 0.7f));
            depth = slide;
            prisoner.AnchorHips(true, new Vector3(0f, hipsDrop * sink, 0f));
            player.PlaceInDoorway(Vector3.Lerp(edge, under, slide), rotation, stepping: false);
            yield return null;
        }
        prisoner.ScrubOverride(0f, true);
        player.PlaceInDoorway(under, rotation);
        depth = 1f;
        Hidden = true;
        Busy = false;
        sound.Play(ProceduralSfx.Rustle, 0.35f);
    }

    private IEnumerator Exit()
    {
        Busy = true;
        Hidden = false;
        Bounds b = bunkFrame.bounds;
        Vector3 under = player.transform.position;
        Vector3 edge = new Vector3(under.x, laneY, b.min.z - 0.32f);
        Vector3 lane = new Vector3(under.x, laneY, 0f);
        Quaternion rotation = player.transform.rotation;
        Haptics.Play(Haptics.Strength.Light);
        sound.Play(ProceduralSfx.Rustle, 0.5f);
        sound.Play(ProceduralSfx.Creak, 0.22f);
        float hipsDrop = lyingHips - laneY;
        for (float t = 0f; t < exitSeconds; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / exitSeconds);
            prisoner.ScrubOverride(Mathf.Lerp(0f, WakeStand, Mathf.SmoothStep(0f, 1f, k)), true);
            // Slide out first, then rise.
            float slide = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.6f));
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - 0.35f) / 0.65f));
            depth = 1f - slide;
            prisoner.AnchorHips(true, new Vector3(0f, hipsDrop * (1f - rise), 0f));
            player.PlaceInDoorway(Vector3.Lerp(under, edge, slide), rotation, stepping: false);
            yield return null;
        }
        prisoner.AnchorHips(false);
        prisoner.EndOverride();
        if (cameraDirector != null)
            cameraDirector.Release(1f);
        yield return Step(edge, lane, rotation, 0.3f);
        depth = 0f;
        player.SetDoorwayWalk(false);
        motion.EndAction();
        Busy = false;
    }

    private IEnumerator Step(Vector3 from, Vector3 to, Quaternion rotation, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            player.PlaceInDoorway(Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds)), rotation, stepping: true);
            yield return null;
        }
        player.PlaceInDoorway(to, rotation);
    }

    // Checkpoint restore and game over: back on his feet in the lane.
    public void ResetState()
    {
        StopAllCoroutines();
        Hidden = Busy = false;
        depth = 0f;
    }
}
