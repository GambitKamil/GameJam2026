using System.Collections;
using UnityEngine;

// Climbing in the city, with the hero's own clips (ClimbLadder_Loop, ClimbUp — as on the sewer ladder):
//   Ladder — tap the ladder (E on PC) or swipe up at its foot to climb it; at the top he pulls himself onto
//            the floor beside it. At the top, tap it or swipe down to climb back down.
//   Ledge  — a wall too high to jump onto: jumping at it, his hands catch the edge and he hauls himself up.
//            No button: the jump is the player's, the grab is automatic, so control is never taken mid-jump.
public sealed class CityClimb : MonoBehaviour
{
    public enum Kind { Ladder, Ledge }

    [SerializeField] private Kind kind = Kind.Ladder;
    [SerializeField] private SideViewPlayer hero;
    [Tooltip("Ladder: floor height at its foot. Ledge: unused.")]
    [SerializeField] private float bottomY;
    [Tooltip("Floor height at the top (the ledge's top surface).")]
    [SerializeField] private float topY = 3f;
    [Tooltip("+1: the floor above lies to the right of this X (step off rightwards); -1: to the left.")]
    [SerializeField] private int side = 1;
    [SerializeField] private float ladderDepth = 0.35f;
    [SerializeField] private AudioClip rungSound;
    [SerializeField, Min(0.5f)] private float climbSpeed = 1.35f;

    private const float Pivot = 0.9f;        // hero pivot above his soles
    private const float RungSpacing = 0.3f;
    public bool Busy { get; private set; }
    private static bool anyBusy;

    private Rigidbody body;
    private CellMotion motion;
    private PrisonerAnimatorBridge bridge;

    public void Configure(Kind k, SideViewPlayer player, float bottom, float top, int stepSide, float depth, float speed = 1.35f)
    {
        kind = k; hero = player; bottomY = bottom; topY = top; side = stepSide; ladderDepth = depth; climbSpeed = speed;
    }

    private void Start()
    {
        body = hero.GetComponent<Rigidbody>();
        motion = hero.GetComponent<CellMotion>();
        bridge = hero.GetComponentInChildren<PrisonerAnimatorBridge>();
        if (rungSound == null)
        {
            var clips = Resources.LoadAll<AudioClip>("CueClips/Clink");
            if (clips.Length > 0) rungSound = clips[0];
        }
    }

    private float Feet => hero.transform.position.y - Pivot;
    private float X => transform.position.x;

    private void Update()
    {
        if (Busy || anyBusy || hero == null || !hero.enabled || !SideViewPlayer.CanReadInput) return;
        float dx = hero.transform.position.x - X;
        if (kind == Kind.Ladder)
        {
            bool atFoot = Mathf.Abs(dx) < 0.8f && Mathf.Abs(Feet - bottomY) < 0.35f;
            bool atTop = Mathf.Abs(dx - side * 0.55f) < 0.9f && Mathf.Abs(Feet - topY) < 0.35f;
            if (atFoot || atTop) GameInput.OfferUse(transform);
            bool tap = GameInput.GetKeyDown(KeyCode.E);
            if (atFoot && (tap || GameInput.GetKeyDown(KeyCode.Space) || GameInput.GetKey(KeyCode.W) || GameInput.GetKey(KeyCode.UpArrow)))
                StartCoroutine(ClimbUp());
            else if (atTop && (tap || GameInput.GetKeyDown(KeyCode.LeftControl) || GameInput.GetKey(KeyCode.S) || GameInput.GetKey(KeyCode.DownArrow)))
                StartCoroutine(ClimbDown());
        }
        else
        {
            // Airborne, moving at the wall, hands at the edge.
            if (hero.IsGrounded || body.isKinematic) return;
            float toward = -side;   // he approaches from the side opposite the top surface
            float gap = (X - hero.transform.position.x) * -toward;
            if (gap < 0.05f || gap > 0.85f) return;
            float hands = hero.transform.position.y + 0.95f;
            if (hands < topY - 0.25f || hands > topY + 1.1f) return;
            if (Mathf.Abs(body.linearVelocity.x) > 0.2f && Mathf.Sign(body.linearVelocity.x) != Mathf.Sign(side)) return;
            StartCoroutine(Ledge());
        }
    }

    private void Lock(bool on)
    {
        Busy = on;
        anyBusy = on;
        hero.SetDoorwayWalk(on);
        if (motion != null) motion.enabled = !on;
    }

    private void Place(Vector3 p)
    {
        body.position = p;
        hero.transform.position = p;
    }

    private IEnumerator Move(Vector3 from, Vector3 to, float seconds, Vector2? clip = null)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            if (bridge != null && clip.HasValue) bridge.ScrubOverride(Mathf.Lerp(clip.Value.x, clip.Value.y, k));
            Place(Vector3.Lerp(from, to, k));
            yield return null;
        }
        Place(to);
    }

    private IEnumerator ClimbUp()
    {
        Lock(true);
        float z = 0f;
        Vector3 start = hero.transform.position;
        Vector3 onLadder = new Vector3(X, bottomY + Pivot + 0.05f, z);
        BeginLadderPose();
        yield return Move(start, onLadder, 0.3f);
        float top = topY + Pivot - 1.25f;
        yield return Rungs(onLadder.y, top);
        // At the top his hands reach the edge beside the ladder: he hauls himself over it the way he climbs
        // any wall (the motion-capture pull, feet on the rungs), turning from the ladder as he goes.
        if (bridge != null && FindEdge(out float wallX))
        {
            yield return Haul(wallX, 0.3f);
            Finish(side);
            yield break;
        }
        // No edge found (a free-standing ladder): the old step-off.
        Vector3 standing = new Vector3(X + side * 0.7f, topY + Pivot + 0.02f, z);
        Vector3 rim = new Vector3(X + side * 0.2f, standing.y + 0.1f, z);
        if (bridge != null)
        {
            bridge.BeginOverride("ClimbUp", 0f, false, 0.12f);
            bridge.AnchorHips(true);
            bridge.SetOverridePose(side, 0f);
        }
        yield return Move(new Vector3(X, top, z), rim, 0.55f, new Vector2(0.45f, 0.73f));
        yield return Move(rim, standing, 0.4f, new Vector2(0.73f, 0.98f));
        Finish(side);
    }

    private IEnumerator ClimbDown()
    {
        Lock(true);
        float z = 0f;
        float top = topY + Pivot - 1.25f;
        if (bridge != null && FindEdge(out float wallX))
        {
            // The haul played backwards: down into a crouch at the edge, over it, feet onto the rungs.
            yield return Lower(wallX);
            bridge.ClearOverrideWorld();
            Place(new Vector3(X, top, z));
            BeginLadderPose(0.3f);
            yield return Rungs(top, bottomY + Pivot + 0.05f);
            Finish(-side);
            yield break;
        }
        Vector3 start = hero.transform.position;
        Vector3 rim = new Vector3(X + side * 0.2f, topY + Pivot + 0.12f, z);
        if (bridge != null)
        {
            bridge.BeginOverride("ClimbUp", 0f, false, 0.12f);
            bridge.AnchorHips(true);
            bridge.SetOverridePose(side, 0f);
        }
        yield return Move(start, rim, 0.4f, new Vector2(0.98f, 0.73f));
        yield return Move(rim, new Vector3(X, top, z), 0.5f, new Vector2(0.73f, 0.45f));
        BeginLadderPose();
        yield return Rungs(top, bottomY + Pivot + 0.05f);
        Finish(-side);
    }

    // The edge of the floor the ladder reaches: the face of the wall (or slab) beside its top.
    private bool FindEdge(out float wallX)
    {
        wallX = X;
        Vector3 from = new Vector3(X, topY - 0.15f, 0f);
        if (!Physics.Raycast(from, Vector3.right * side, out RaycastHit hit, 1.5f, ~0, QueryTriggerInteraction.Ignore))
            return false;
        wallX = hit.point.x;
        return true;
    }

    private void BeginLadderPose(float blend = 0.15f)
    {
        if (bridge == null) return;
        bridge.BeginOverride("ClimbLadder_Loop", 0f, false, blend);
        bridge.SetOverrideRotation(Quaternion.identity);
        bridge.AnchorHips(true, new Vector3(0f, 0.03f, ladderDepth - 0.23f));
    }

    private float LowestRung => bottomY + 0.25f;
    private int LastRung => Mathf.Max(0, Mathf.FloorToInt((topY + 0.9f - LowestRung) / RungSpacing));

    // Rung by rung, hands taking the rungs in turn (the sewer ladder's grips). A long way down he climbs a few
    // rungs, then lets his hands and boots slide down the rails, brakes near the bottom and climbs the last bit.
    private IEnumerator Rungs(float from, float to)
    {
        float y = from;
        int lastRung = Mathf.FloorToInt(y / RungSpacing);
        bool down = to < from;
        bool slide = down && from - to > 5f;
        float slideFrom = from - 1.2f, slideTo = to + 1.6f;
        float speed = 0f;
        AudioSource screech = null;
        while (!Mathf.Approximately(y, to))
        {
            bool sliding = slide && y < slideFrom && y > slideTo;
            float want = sliding ? 3.4f : climbSpeed;
            // Brake into the last rungs instead of stopping dead.
            if (slide && y <= slideTo + 1.2f && y > slideTo) want = Mathf.Lerp(climbSpeed, 3.4f, (y - slideTo) / 1.2f);
            speed = Mathf.MoveTowards(speed, want, (sliding ? 4f : 6f) * Time.deltaTime);
            y = Mathf.MoveTowards(y, to, Mathf.Max(0.3f, speed) * Time.deltaTime);
            Place(new Vector3(X, y, 0f));
            if (sliding)
            {
                SlidePose(y);
                if (screech == null && rungSound != null)
                {
                    screech = gameObject.AddComponent<AudioSource>();
                    screech.clip = CitySfx.Load("LiftCreak");
                    screech.loop = true;
                    screech.pitch = 1.6f;
                    screech.volume = 0.25f;
                    screech.spatialBlend = 0.5f;
                    if (screech.clip != null) screech.Play();
                }
            }
            else
            {
                if (screech != null) { Destroy(screech); screech = null; }
                LadderPose(y);
                int rung = Mathf.FloorToInt(y / RungSpacing);
                if (rung != lastRung && rungSound != null)
                    AudioSource.PlayClipAtPoint(rungSound, hero.transform.position, 0.2f);
                lastRung = rung;
            }
            yield return null;
        }
        if (screech != null) Destroy(screech);
        if (slide)
        {
            Haptics.Play(Haptics.Strength.Medium);
            if (CityCamera.Instance != null) CityCamera.Instance.Punch(0.03f, 0.2f);
        }
    }

    private void LadderPose(float y)
    {
        if (bridge == null) return;
        float firstPoseY = LowestRung - 0.56f + (Pivot - 0.93f);
        float cycle = Mathf.Max(0f, (y - firstPoseY) / (RungSpacing * 2f));
        int rung = Mathf.FloorToInt(cycle) * 2;
        float phase = Mathf.Repeat(cycle, 1f);
        bridge.ScrubOverride(phase);
        // Both hands stay on the rails (the clip's own reach wanders off to one side): each moves up two rungs
        // in its turn, lifting off the rail a little on the way, and holds while the other one moves.
        int last = LastRung;
        float leftMove = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.38f, phase));
        float rightMove = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.50f, 0.87f, phase));
        float leftY = LowestRung + Mathf.Lerp(Mathf.Min(last, rung), Mathf.Min(last, rung + 2), leftMove) * RungSpacing;
        float rightY = LowestRung + Mathf.Lerp(Mathf.Min(last, rung + 1), Mathf.Min(last, rung + 3), rightMove) * RungSpacing;
        // Planted on the bones after the pose (palms on the rails): the Animator's hand IK did not hold them.
        float rail = ladderDepth - 0.03f;
        bridge.SetLedgeGrips(new Vector3(X - 0.21f, leftY, rail - 0.09f * Mathf.Sin(leftMove * Mathf.PI)),
            new Vector3(X + 0.21f, rightY, rail - 0.09f * Mathf.Sin(rightMove * Mathf.PI)), 1f);
    }

    // Sliding: one pose held, both hands round the rails at head height, sliding with him.
    private void SlidePose(float y)
    {
        if (bridge == null) return;
        bridge.ScrubOverride(0.3f);
        float hands = y + 0.55f;
        bridge.SetLedgeGrips(new Vector3(X - 0.22f, hands + 0.05f, ladderDepth - 0.03f),
            new Vector3(X + 0.22f, hands - 0.15f, ladderDepth - 0.03f), 1f);
    }

    // The motion-capture ledge climb (as the boy in INSIDE): his hands catch the edge, the feet find the wall
    // and he hauls himself up and over into a crouch, then stands. Each clip carries its own travel and is
    // placed at the wall so the hands land on the edge and the feet end on the top. The clips change over
    // at frames where the poses match (hips within a few cm), with no cross-fade: a fade between two clips
    // placed at different points would drag the body through the wall. Offsets measured on the hero's
    // skeleton in clip space (z forward, y up), scaled by the model.
    private const float PullFrom = 6f / 34f;                          // Mx_HangToCrouch: hands on the edge, feet on the wall
    private static readonly Vector2 PullHands = new Vector2(0.31f, 1.53f);    // its hands there
    private static readonly Vector2 PullEndHips = new Vector2(0.55f, 2.28f);  // its hips in the crouch on top
    private const float StandHipsY = 0.49f, StandHipsZ = -0.02f;      // Mx_CrouchToStand's first crouch
    private const float Grip = 0.07f;                                 // wrists this far below / short of the edge

    private IEnumerator Ledge()
    {
        Lock(true);
        Haptics.Play(Haptics.Strength.Light);
        body.linearVelocity = Vector3.zero;
        if (bridge == null)
        {
            Place(new Vector3(X + side * 0.45f, topY + Pivot + 0.02f, 0f));
            Finish(side);
            yield break;
        }
        if (CityCamera.Instance != null) CityCamera.Instance.Punch(0.02f, 0.15f);
        yield return Haul(X, 0.12f);
        Finish(side);
    }

    // Where the mocap clips go for an edge whose wall face is at wallX (see the offsets above).
    private void HaulPoints(float wallX, out Vector3 hangAt, out Vector3 hangEnd, out Vector3 standAt, out Vector3 standEnd)
    {
        float s = side;
        float m = bridge.ModelScale;
        hangAt = new Vector3(wallX - s * (PullHands.x * m + Grip), topY - Grip - PullHands.y * m, 0f);
        hangEnd = hangAt + Vector3.down * 0.08f;   // settles the crouch onto the top
        standAt = new Vector3(hangEnd.x + s * (PullEndHips.x - StandHipsZ) * m, hangEnd.y + (PullEndHips.y - StandHipsY) * m, 0f);
        standEnd = new Vector3(standAt.x, topY, 0f);
    }

    // The frame leads him: at a wall that would put the next block's front corner between the camera and
    // the climb. Hold the frame just short of the wall while he climbs, so the wall is seen from his side.
    private CityCamera HoldCamera(float wallX)
    {
        var cam = CityCamera.Instance;
        if (cam != null)
        {
            CityCamera.Framing f = cam.Evaluate(wallX - side * 0.5f, hero.transform.position.y);
            f.fromX = wallX - side * 1.3f;
            cam.Hold(f, 0.45f);
        }
        return cam;
    }

    // Hands on the edge (whatever pose he was in fades into the hang where he is), feet to the wall, haul
    // up and over into a crouch, stand.
    private IEnumerator Haul(float wallX, float fadeIn)
    {
        HaulPoints(wallX, out Vector3 hangAt, out Vector3 hangEnd, out Vector3 standAt, out Vector3 standEnd);
        var cam = HoldCamera(wallX);
        Vector3 modelNow = bridge.transform.position;
        bridge.BeginOverride("Ledge_Pull", 0f, false, fadeIn, PullFrom);
        // During the fade the clip's origin slides from where the model stood to the hang point.
        yield return Phase(modelNow, hangAt, fadeIn, PullFrom, PullFrom, 0f, 1f, fadeIn);
        yield return Phase(hangAt, hangEnd, 1f, PullFrom, 1f, 0.6f, 1f, 0f);
        bridge.BeginOverride("Ledge_Stand", 0f, false, 0f);
        yield return Phase(standAt, standEnd, 0.7f, 0f, 1f, 0f, 0.4f, 0f);
        Place(new Vector3(standEnd.x, topY + Pivot + 0.02f, 0f));
        if (cam != null) cam.ReleaseHold(1.4f);
    }

    // The haul backwards: from standing at the edge down into the crouch, over the edge into the hang.
    private IEnumerator Lower(float wallX)
    {
        HaulPoints(wallX, out Vector3 hangAt, out Vector3 hangEnd, out Vector3 standAt, out Vector3 standEnd);
        Vector3 standing = new Vector3(standEnd.x, topY + Pivot + 0.02f, 0f);
        yield return Move(hero.transform.position, standing, 0.25f);
        var cam = HoldCamera(wallX);
        Vector3 modelNow = bridge.transform.position;
        bridge.BeginOverride("Ledge_Stand", 0f, false, 0.2f, 0.98f);
        yield return Phase(modelNow, standEnd, 0.2f, 0.98f, 0.98f, 0f, 1f, 0.2f);
        yield return Phase(standEnd, standAt, 0.6f, 0.98f, 0f, 0.6f, 1f, 0f);
        bridge.BeginOverride("Ledge_Pull", 0f, false, 0f, 0.999f);
        yield return Phase(hangEnd, hangAt, 0.9f, 1f, PullFrom, 0f, 0.4f, 0f);
        if (cam != null) cam.ReleaseHold(1.4f);
    }

    // Scrubs the held clip from..to over the given time; its origin moves from one anchor to the other
    // between the fractions a0..a1 of the phase. The player's body follows the hips (camera, triggers).
    private IEnumerator Phase(Vector3 fromAnchor, Vector3 toAnchor, float seconds, float from, float to, float a0, float a1, float blend)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = t / seconds;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a0, a1, k));
            bridge.SetOverrideWorld(Vector3.Lerp(fromAnchor, toAnchor, a), side);
            // While the cross-fade in runs the clip holds its first frame: no scrubbing yet, since playing the
            // state (even in the frame the fade was asked for, before it has begun) would cut the fade.
            if (t >= blend)
                bridge.ScrubOverride(Mathf.Lerp(from, to, Mathf.InverseLerp(blend, seconds, t)), true);
            Vector3 hips = bridge.HipsPosition;
            Place(new Vector3(hips.x, hips.y, 0f));
            yield return null;
        }
        bridge.SetOverrideWorld(toAnchor, side);
        bridge.ScrubOverride(to, true);
    }

    private void Finish(int face)
    {
        if (bridge != null)
        {
            bridge.AnchorHips(false);
            bridge.EndOverride();
        }
        Lock(false);
        if (motion != null) motion.Face(face);
        body.linearVelocity = Vector3.zero;
    }
}
