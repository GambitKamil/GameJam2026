using System.Collections;
using UnityEngine;

// The service ladder up to the laundry. Its lower rungs have rusted away, so it can only be grabbed
// once the flood has lifted the prisoner to it. SPACE grabs; he climbs rung by rung, shoulders the
// hatch open, crawls out onto the laundry floor past the hole, the hatch bangs shut and he stands
// there dripping and gasping before control comes back.
public sealed class LadderClimbController : MonoBehaviour
{
    private const float RungSpacing = 0.30f;
    private const float RungsPerCycle = 2f;
    private const float AuthoredCycleSeconds = 40f / 30f;

    [SerializeField] private SideViewPlayer player;
    [SerializeField] private SwimmingController swimmer;
    [SerializeField] private WaterController water;
    [SerializeField] private FloodSequenceController flood;
    [SerializeField] private OxygenController oxygen;

    [Header("Ladder")]
    [Tooltip("Lowest rung that is still there.")]
    [SerializeField] private Transform lowestRung;
    [Tooltip("Top of the shaft just under the hatch.")]
    [SerializeField] private Transform shaftTop;
    [Tooltip("Where he stands on the laundry floor afterwards (feet).")]
    [SerializeField] private Transform exitPoint;
    [SerializeField, Min(0.2f)] private float reachX = 0.75f;
    [SerializeField, Min(0.1f)] private float reachBelow = 0.7f;
    [SerializeField, Min(0.3f)] private float climbSpeed = 1.5f;

    [Header("Hatch")]
    [SerializeField] private Transform hatchLid;
    [SerializeField] private Collider hatchCollider;

    [Header("Effects")]
    [SerializeField] private ParticleSystem bodyDrips;
    [SerializeField] private AudioSource climbSound;
    [SerializeField] private AudioSource hatchSound;
    [SerializeField] private AudioSource breathing;

    public bool Climbing => climb != null;
    public bool Escaped { get; private set; }
    public ParticleSystem BodyDrips => bodyDrips;

    private Rigidbody body;
    private CapsuleCollider capsule;
    private CellMotion motion;
    private Transform shoulder;
    private Quaternion shoulderRest;
    private Quaternion hatchRest;
    private Coroutine climb;

    private float SoleOffset => capsule.center.y - capsule.height * 0.5f;

    private void Awake()
    {
        body = player.GetComponent<Rigidbody>();
        capsule = player.GetComponent<CapsuleCollider>();
        motion = player.GetComponent<CellMotion>();
        if (hatchLid != null) hatchRest = hatchLid.localRotation;
        VentilationAudio.Fill(climbSound, VentilationAudio.Cue.Clink);
        VentilationAudio.Fill(hatchSound, VentilationAudio.Cue.Bang);
        VentilationAudio.Fill(breathing, VentilationAudio.Cue.Breath);
    }

    private void Start()
    {
        foreach (Transform t in player.GetComponentsInChildren<Transform>(true))
            if (t.name == "Throw Shoulder") shoulder = t;
        if (shoulder != null) shoulderRest = shoulder.localRotation;
    }

    private void LateUpdate()
    {
        if (bodyDrips != null && bodyDrips.isEmitting)
            bodyDrips.transform.position = body.position + Vector3.up * 0.2f;
    }

    private bool NearLadder => Mathf.Abs(body.position.x - lowestRung.position.x) < reachX;
    private bool CanReach => lowestRung.position.y - (body.position.y + 0.5f) < reachBelow;

    private void Update()
    {
        if (Escaped || climb != null || !swimmer.IsSwimming || swimmer.Locked || !NearLadder) return;
        if (!CanReach)
        {
            if (!swimmer.HeadUnder) SewerPrompt.Offer("The ladder is out of reach", -1);
            return;
        }
        SewerPrompt.Offer("SPACE  Grab the ladder", 3);
        if (SideViewPlayer.CanReadInput && GameInput.GetKeyDown(KeyCode.Space))
            climb = StartCoroutine(Climb());
    }

    public void ResetHatch()
    {
        if (climb != null)
        {
            StopCoroutine(climb);
            climb = null;
            swimmer.Bridge?.EndOverride();
            if (motion != null) motion.enabled = true;
            if (shoulder != null) shoulder.localRotation = shoulderRest;
        }
        Escaped = false;
        if (hatchLid != null) hatchLid.localRotation = hatchRest;
        if (hatchCollider != null) hatchCollider.enabled = true;
    }

    private IEnumerator Climb()
    {
        swimmer.Locked = true;
        body.linearVelocity = Vector3.zero;
        body.isKinematic = true;
        swimmer.ExitWater();
        player.enabled = false;
        if (motion != null) motion.enabled = false;
        var bridge = swimmer.Bridge;
        float z = body.position.z;
        float ladderDepth = transform.position.z;
        float firstPoseY = lowestRung.position.y - 0.56f;
        int lastRung = Mathf.Max(0, Mathf.FloorToInt((shaftTop.position.y - 0.17f - lowestRung.position.y) / RungSpacing));
        if (bridge != null)
        {
            bridge.BeginOverride("ClimbLadder_Loop", 0f, false, 0.15f);
            bridge.SetOverrideRotation(Quaternion.identity);
            bridge.AnchorHips(true, new Vector3(0f, 0.03f, ladderDepth - z - 0.23f));
        }
        water.Splash(body.position, 0.25f);
        if (oxygen != null) oxygen.Refill();

        float x = lowestRung.position.x;
        Vector3 from = body.position;
        Vector3 onLadder = new Vector3(x, Mathf.Max(from.y, firstPoseY), z);
        if (bridge != null)
            SetLadderPose(bridge, onLadder.y, firstPoseY, ladderDepth, lastRung);
        yield return Move(from, onLadder, 0.35f);

        float top = shaftTop.position.y - 0.65f;
        float y = onLadder.y;
        float cycleRise = RungSpacing * RungsPerCycle;
        // Keep the ascent close to the authored cadence of two rungs per cycle.
        float riseSpeed = Mathf.Min(climbSpeed, cycleRise / AuthoredCycleSeconds * 1.65f);
        int rungIndex = Mathf.FloorToInt((y - firstPoseY) / RungSpacing);
        while (y < top)
        {
            y = Mathf.MoveTowards(y, top, riseSpeed * Time.deltaTime);
            Place(new Vector3(x, y, z));
            if (bridge != null)
                SetLadderPose(bridge, y, firstPoseY, ladderDepth, lastRung);
            else if (shoulder != null)
                shoulder.localRotation = shoulderRest * Quaternion.Euler(0f, 0f, 150f + Mathf.Sin(y * 2f * Mathf.PI / cycleRise) * 25f);
            int nextRung = Mathf.FloorToInt((y - firstPoseY) / RungSpacing);
            if (nextRung > rungIndex && climbSound != null && climbSound.clip != null)
            {
                climbSound.pitch = Random.Range(0.85f, 1.1f);
                climbSound.PlayOneShot(climbSound.clip, 0.35f);
            }
            rungIndex = nextRung;
            yield return null;
        }

        // Shoulder the hatch open.
        if (hatchSound != null && hatchSound.clip != null) hatchSound.PlayOneShot(hatchSound.clip, 0.55f);
        if (hatchCollider != null) hatchCollider.enabled = false;
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            if (hatchLid != null) hatchLid.localRotation = hatchRest * Quaternion.Euler(0f, 0f, 115f * Mathf.SmoothStep(0f, 1f, t / 0.45f));
            yield return null;
        }

        // Up and out onto the floor beside the hatch.
        Vector3 standing = new Vector3(exitPoint.position.x, exitPoint.position.y - SoleOffset + 0.02f, z);
        Vector3 rim = new Vector3(onLadder.x + 0.15f, standing.y + 0.1f, z);
        if (bridge != null)
        {
            bridge.BeginOverride("ClimbUp", 0f, false, 0.12f);
            bridge.AnchorHips(true);
            bridge.SetOverridePose(1, 0f);
        }
        yield return Move(new Vector3(onLadder.x, y, z), rim, 0.55f, new Vector2(0.45f, 0.73f));
        yield return Move(rim, standing, 0.45f, new Vector2(0.73f, 0.98f));

        // Hatch drops shut behind him.
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            if (hatchLid != null) hatchLid.localRotation = hatchRest * Quaternion.Euler(0f, 0f, 115f * (1f - t / 0.3f) * (1f - t / 0.3f));
            yield return null;
        }
        if (hatchLid != null) hatchLid.localRotation = hatchRest;
        if (hatchCollider != null) hatchCollider.enabled = true;
        if (hatchSound != null && hatchSound.clip != null) hatchSound.PlayOneShot(hatchSound.clip, 1f);

        Escaped = true;
        if (flood != null) flood.Escape();
        if (shoulder != null) shoulder.localRotation = shoulderRest;
        if (motion != null) { motion.enabled = true; motion.Face(1f); motion.ResetFooting(); }
        // Bent over, gasping, then back to Kamil's locomotion.
        if (bridge != null)
        {
            bridge.BeginOverride("CatchBreath", 1f, false, 0.25f);
            bridge.AnchorHips(false);
            bridge.SetOverridePose(1, 0f);
        }
        PrisonerWetness.On(swimmer.Bridge)?.Soak();   // soaked look instead of particle drips
        if (breathing != null && breathing.clip != null) breathing.Play();

        // A moment to catch his breath.
        yield return new WaitForSeconds(1.3f);
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
        player.enabled = true;
        swimmer.Locked = false;
        if (bridge != null) bridge.EndOverride();
        climb = null;
        yield return new WaitForSeconds(3.5f);
        if (bodyDrips != null) bodyDrips.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void SetLadderPose(PrisonerAnimatorBridge bridge, float y, float firstPoseY, float depth, int lastRung)
    {
        float cycle = Mathf.Max(0f, (y - firstPoseY) / (RungSpacing * RungsPerCycle));
        int rung = Mathf.FloorToInt(cycle) * 2;
        float phase = Mathf.Repeat(cycle, 1f);
        bridge.ScrubOverride(phase);

        // The left hand moves in the first half-cycle and the right hand in the second.
        // Keep the supporting hand on its rung while the other follows the authored reach.
        float leftWeight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.12f, phase))
            + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.29f, 0.38f, phase));
        float rightWeight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.50f, 0.60f, phase))
            + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.78f, 0.87f, phase));
        float leftY = lowestRung.position.y + Mathf.Min(lastRung, rung + (phase > 0.22f ? 2 : 0)) * RungSpacing;
        float rightY = lowestRung.position.y + Mathf.Min(lastRung, rung + (phase > 0.71f ? 3 : 1)) * RungSpacing;
        float x = lowestRung.position.x;
        // Avatar hand goals are at the wrist, slightly in front of the bar the fingers close around.
        bridge.SetOverrideGrips(new Vector3(x - 0.21f, leftY, depth - 0.08f), leftWeight,
            new Vector3(x + 0.21f, rightY, depth - 0.08f), rightWeight);
    }

    private IEnumerator Move(Vector3 from, Vector3 to, float seconds, Vector2? clipRange = null)
    {
        var bridge = swimmer.Bridge;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            if (bridge != null && clipRange.HasValue)
                bridge.ScrubOverride(Mathf.Lerp(clipRange.Value.x, clipRange.Value.y, k));
            Place(Vector3.Lerp(from, to, k));
            yield return null;
        }
        Place(to);
    }

    private void Place(Vector3 position)
    {
        body.position = position;
        player.transform.position = position;
    }
}
