using System.Collections;
using UnityEngine;

// A heavy chain hanging over the shaft in the technical corridor. A controlled pendulum, not a physics joint,
// so the swing is stable and readable: jump, E to grab, A / D to pump, Space to let go. The release only fires
// when the predicted flight reaches a ledge, so a weak swing never drops the hero by surprise. A short flight
// that still reaches the far edge ends in a ledge catch and a pull-up.
public sealed class ChainSwing : MonoBehaviour
{
    [Header("Chain")]
    [SerializeField] private Transform pivot;
    [SerializeField] private Transform[] links;
    [SerializeField, Min(1f)] private float chainLength = 4.6f;
    [SerializeField] private float linkPitch = 0.125f;
    [SerializeField, Range(0f, 20f)] private float idleSway = 6f;

    [Header("Swing")]
    [SerializeField] private float gravity = 9.81f;
    [Tooltip("Angular acceleration from A / D while the swing goes the same way, rad/s^2.")]
    [SerializeField] private float swingForce = 0.75f;
    [Tooltip("Higher than this and his body swings up into the landing room's ceiling.")]
    [SerializeField, Range(20f, 80f)] private float maxAngle = 52f;
    [SerializeField, Range(0f, 1f)] private float damping = 0.08f;
    [SerializeField] private float grabRadius = 1.25f;
    [SerializeField] private float grabBuffer = 0.3f;
    [Tooltip("He slides down the chain to this distance from the top after the grab.")]
    [SerializeField] private float gripFromTop = 4.35f;
    [SerializeField] private float slideDownSpeed = 2.4f;
    [Tooltip("Share of his run that carries into the swing on the grab.")]
    [SerializeField, Range(0f, 1f)] private float grabMomentum = 0.4f;

    [Header("Release")]
    [Tooltip("Multiplier on the chain's tangential speed when he lets go.")]
    [SerializeField] private float releaseSpeed = 1f;
    [SerializeField] private float releaseLift = 1f;
    [SerializeField] private float ledgeReach = 0.55f;
    [Tooltip("Allow letting go back towards the near edge (off when the collapse has taken it).")]
    [SerializeField] private bool allowNearSide;

    [Header("Ledges")]
    [SerializeField] private float nearEdgeX = 102f;
    [SerializeField] private float farEdgeX = 111f;
    [SerializeField] private float floorY = 0f;
    [Tooltip("Highest the hero's centre may fly once over the landing room (its ceiling is at 3.7 m).")]
    [SerializeField] private float landingCeilingCenterY = 2.5f;
    [Tooltip("Where the landing room's ceiling starts, measured from the far edge.")]
    [SerializeField] private float landingCeilingFrom = 1.5f;

    [Header("Scene")]
    [SerializeField] private SideViewPlayer player;

    // Hero geometry relative to the grip, measured on the 1.8 m prisoner.
    private const float GripAboveFeet = 2.02f;
    private const float CenterAboveFeet = 0.905f;

    private Rigidbody body;
    private PrisonerAnimatorBridge prisoner;
    private CellMotion motion;
    private float angle;          // radians, + swings the bottom towards +X
    private float speed;          // rad/s
    private float holdLength;     // pivot to the hands
    private float bufferedGrab = -1f;
    private float lastSpeedSign;
    private float swingInput;
    private Coroutine climb;
    private PrisonSfx sound;
    private bool thrown;
    private float thrownAt;

    public bool Hanging { get; private set; }
    public bool Climbing => climb != null;
    public bool InFlight => thrown;
    public bool Used { get; private set; }
    public float Angle => angle * Mathf.Rad2Deg;
    public string Hint { get; private set; }
    public float HintUntil { get; private set; }
    public Vector3 End => pivot.position + new Vector3(Mathf.Sin(angle), -Mathf.Cos(angle), 0f) * chainLength;

    public event System.Action Grabbed;
    public event System.Action Released;
    public event System.Action<bool> Landed;        // true: on the far side

    private void Awake()
    {
        body = player.GetComponent<Rigidbody>();
        prisoner = player.GetComponentInChildren<PrisonerAnimatorBridge>();
        motion = player.GetComponent<CellMotion>();
        angle = idleSway * Mathf.Deg2Rad;
        sound = PrisonSfx.Create(transform, "Chain", 18f);
    }

    public void ResetChain()
    {
        if (climb != null) StopCoroutine(climb);
        climb = null;
        if (Hanging || thrown)
        {
            prisoner?.EndOverride("Idle");
            player.EndThrow();
        }
        Hanging = thrown = false;
        angle = idleSway * Mathf.Deg2Rad;
        speed = 0f;
        bufferedGrab = -1f;
        Hint = null;
        PlaceLinks(chainLength);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (Hanging)
            UpdateHanging(dt);
        else
        {
            Simulate(dt, 0f, chainLength);
            if (climb == null && player.enabled && SideViewPlayer.CanReadInput)
            {
                Vector3 top = pivot.position;
                GameInput.OfferUse((top + End) * 0.5f, Vector3.Distance(top, End) * 0.5f + 0.3f);
                if (GameInput.GetKeyDown(KeyCode.E)) bufferedGrab = Time.time;
                if (bufferedGrab >= 0f && Time.time - bufferedGrab < grabBuffer && CanReach(out float along))
                    Grab(along);
            }
            if (thrown) WatchFlight();
        }
        PlaceLinks(Hanging ? holdLength : chainLength);
    }

    // ---------------------------------------------------------------- pendulum

    private void Simulate(float dt, float drive, float length)
    {
        const int steps = 3;
        float h = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            float accel = -(gravity / length) * Mathf.Sin(angle) - damping * speed + drive;
            if (!Hanging)
            {
                // Left alone it keeps a slow, heavy sway.
                float amplitude = Mathf.Sqrt(angle * angle + speed * speed * length / gravity);
                if (amplitude < idleSway * Mathf.Deg2Rad) accel += Mathf.Sign(speed == 0f ? 1f : speed) * 0.25f;
            }
            speed += accel * h;
            angle += speed * h;
            float max = maxAngle * Mathf.Deg2Rad;
            if (Mathf.Abs(angle) > max)
            {
                angle = Mathf.Sign(angle) * max;
                if (speed * angle > 0f) speed = -speed * 0.15f;
            }
        }
        float sign = Mathf.Sign(speed);
        if (sign != lastSpeedSign && Mathf.Abs(angle) > 0.2f)
            sound.Play(CollapseSounds.ChainCreak, Mathf.Clamp01(Mathf.Abs(angle) / 0.9f) * (Hanging ? 0.75f : 0.25f));
        lastSpeedSign = sign;
    }

    private void PlaceLinks(float hold)
    {
        if (links == null) return;
        Vector3 top = pivot.position;
        Vector3 dir = new Vector3(Mathf.Sin(angle), -Mathf.Cos(angle), 0f);
        // A heavy chain lags a little behind the swing: bow the middle against the motion.
        Vector3 side = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        float bow = Mathf.Clamp(-speed * 0.06f, -0.12f, 0.12f);
        for (int i = 0; i < links.Length; i++)
        {
            float s = (i + 0.5f) * linkPitch;
            float u = s / chainLength;
            Vector3 p = top + dir * s + side * (bow * 4f * u * (1f - u));
            Vector3 next = top + dir * (s + linkPitch) + side * (bow * 4f * (u + 0.03f) * (1f - u - 0.03f));
            Vector3 axis = (next - p).normalized;
            links[i].SetPositionAndRotation(p, Quaternion.LookRotation(axis, Vector3.forward)
                * Quaternion.Euler(0f, 0f, (i % 2) * 90f));
        }
    }

    // ---------------------------------------------------------------- grab and hang

    private Vector3 HandPoint => player.transform.position + Vector3.up * 0.95f;

    private bool CanReach(out float along)
    {
        Vector3 top = pivot.position;
        Vector3 end = End;
        Vector3 hand = HandPoint;
        Vector3 seg = end - top;
        float t = Mathf.Clamp01(Vector3.Dot(hand - top, seg) / seg.sqrMagnitude);
        Vector3 closest = top + seg * t;
        along = Mathf.Clamp(t * chainLength, chainLength * 0.55f, chainLength - 0.15f);
        Vector2 d = new Vector2(hand.x - closest.x, hand.y - closest.y);
        return d.magnitude < grabRadius && !player.IsGrounded;
    }

    private void Grab(float along)
    {
        bufferedGrab = -1f;
        Hanging = true;
        thrown = false;
        Used = true;
        holdLength = along;
        Vector3 v = body.isKinematic ? Vector3.zero : body.linearVelocity;
        player.EndThrow();
        player.SetDoorwayWalk(true);
        // Keep the hero's momentum: his speed along the swing arc becomes the chain's angular speed.
        Vector3 tangent = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        speed = Mathf.Clamp(Vector3.Dot(v, tangent) / holdLength * grabMomentum + speed * 0.3f, -0.6f, 0.6f);
        sound.Play(CollapseSounds.Clink, 0.9f);
        sound.Play(CollapseSounds.ChainCreak, 0.6f);
        if (prisoner != null)
        {
            prisoner.BeginOverride("ClimbLadder_Loop", 0.35f, true, 0.12f);
            prisoner.AnchorHips(false);
        }
        PlaceHero(0f);
        Grabbed?.Invoke();
    }

    private void UpdateHanging(float dt)
    {
        swingInput = SideViewPlayer.CanReadInput ? GameInput.GetAxisRaw("Horizontal") : 0f;
        float drive = 0f;
        if (Mathf.Abs(swingInput) > 0.1f)
        {
            // Pump with the swing; pushing against it only steadies the chain a little.
            bool with = Mathf.Abs(speed) < 0.15f || Mathf.Sign(swingInput) == Mathf.Sign(speed);
            drive = swingForce * Mathf.Sign(swingInput) * (with ? 1f : 0.3f);
        }
        // After the grab he slides down to a low grip, the links grinding under his hands.
        if (holdLength < gripFromTop)
            holdLength = Mathf.MoveTowards(holdLength, Mathf.Min(gripFromTop, chainLength - 0.15f), slideDownSpeed * dt);
        Simulate(dt, drive, holdLength);
        PlaceHero(dt);

        if (SideViewPlayer.CanReadInput && GameInput.GetKeyDown(KeyCode.Space))
        {
            if (ReleaseReaches(out _))
                Release();
            else
                Say(Mathf.Abs(angle) < 0.35f ? "Swing higher   -   A / D" : "Not yet   -   let go on the swing towards the edge", 1.4f);
        }
    }

    private Vector3 HeroCenter(float lean)
    {
        Vector3 hands = pivot.position + new Vector3(Mathf.Sin(angle), -Mathf.Cos(angle), 0f) * holdLength;
        float a = angle + lean;
        Vector3 down = new Vector3(Mathf.Sin(a), -Mathf.Cos(a), 0f);
        return hands + down * (GripAboveFeet - CenterAboveFeet);
    }

    private void PlaceHero(float dt)
    {
        // The legs trail the swing a little and kick when he pumps.
        float lean = Mathf.Clamp(-speed * 0.12f, -0.22f, 0.22f) + swingInput * 0.08f;
        Vector3 center = HeroCenter(lean);
        player.PlaceInDoorway(center, Quaternion.identity);
        if (prisoner == null) return;
        float tilt = (angle + lean) * Mathf.Rad2Deg;
        prisoner.SetOverrideRate(0.25f + 0.9f * Mathf.Abs(swingInput));
        Vector3 along = new Vector3(Mathf.Sin(angle), -Mathf.Cos(angle), 0f);
        Vector3 hands = pivot.position + along * holdLength;
        Vector3 apart = Vector3.forward * 0.07f;
        prisoner.SetOverrideGrips(hands - along * 0.02f + apart, 1f, hands - along * 0.2f - apart, 1f);
        // The model hangs from its feet pivot: lift it so the hands meet the chain.
        Vector3 feet = center + Vector3.down * CenterAboveFeet;
        Vector3 wanted = center - Quaternion.Euler(0f, 0f, tilt) * (Vector3.up * CenterAboveFeet);
        prisoner.SetOverrideRotation(Quaternion.Euler(0f, 0f, tilt) * Quaternion.Euler(0f, 90f, 0f), wanted - feet);
    }

    // ---------------------------------------------------------------- release and flight

    private Vector3 ReleaseVelocity()
    {
        Vector3 tangent = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        return tangent * (speed * holdLength * releaseSpeed) + Vector3.up * releaseLift;
    }

    // Integrates the flight of the hero's centre until his feet would meet the floor height.
    private bool ReleaseReaches(out float landX)
    {
        Vector3 p = HeroCenter(0f);
        Vector3 v = ReleaseVelocity();
        float g = -Physics.gravity.y;
        landX = p.x;
        float footY = floorY + CenterAboveFeet;
        Vector3 q = p;
        float vy = v.y;
        const float step = 0.02f;
        for (float t = 0f; t < 3f; t += step)
        {
            vy -= g * step;
            q += new Vector3(v.x, vy, 0f) * step;
            if (q.x > farEdgeX + landingCeilingFrom - 0.6f && q.y > landingCeilingCenterY)
            {
                q.y = landingCeilingCenterY;
                vy = Mathf.Min(vy, 0f);
            }
            bool overFar = q.x >= farEdgeX - ledgeReach;
            bool overNear = allowNearSide && q.x <= nearEdgeX + ledgeReach;
            if (vy < 0f && q.y <= footY + (overFar || overNear ? 0f : -10f))
            {
                landX = q.x;
                return overFar || overNear;
            }
            if (q.y < footY - 1.2f)
            {
                landX = q.x;
                return false;
            }
        }
        return false;
    }

    private void Release()
    {
        Vector3 v = ReleaseVelocity();
        Hanging = false;
        thrown = true;
        thrownAt = Time.time;
        prisoner?.EndOverride("Jump_Air");
        player.SetDoorwayWalk(false);
        player.Throw(v);
        if (v.x != 0f) motion?.Face(v.x > 0f ? 1 : -1);
        speed *= 0.6f;
        sound.Play(CollapseSounds.Clink, 0.6f);
        Hint = null;
        Released?.Invoke();
    }

    private void WatchFlight()
    {
        Vector3 c = player.transform.position;
        // Under the landing room's ceiling the arc flattens instead of passing through the slab.
        if (!body.isKinematic && c.x > farEdgeX + landingCeilingFrom - 0.6f && c.y > landingCeilingCenterY)
        {
            Vector3 velocity = body.linearVelocity;
            velocity.y = Mathf.Min(velocity.y, c.y > landingCeilingCenterY + 0.05f ? -1f : 0f);
            body.linearVelocity = velocity;
        }
        float vy = body.isKinematic ? 0f : body.linearVelocity.y;
        if (player.IsGrounded && Time.time > thrownAt + 0.2f)
        {
            thrown = false;
            Landed?.Invoke(c.x > farEdgeX);
            return;
        }
        if (vy > 0f) return;
        float hands = c.y - CenterAboveFeet + GripAboveFeet;
        // A little short: catch the edge with both hands and pull up.
        if (c.x > farEdgeX - ledgeReach && c.x < farEdgeX + 0.35f && hands > floorY - 0.15f && hands < floorY + 0.9f)
            climb = StartCoroutine(LedgeClimb(farEdgeX, 1));
        else if (allowNearSide && c.x < nearEdgeX + ledgeReach && c.x > nearEdgeX - 0.35f && hands > floorY - 0.15f && hands < floorY + 0.9f)
            climb = StartCoroutine(LedgeClimb(nearEdgeX, -1));
    }

    private IEnumerator LedgeClimb(float edge, int direction)
    {
        thrown = false;
        player.EndThrow();
        player.SetDoorwayWalk(true);
        sound.Play(CollapseSounds.Land, 0.6f);
        var hang = new Vector3(edge - direction * 0.32f, floorY - GripAboveFeet + CenterAboveFeet + 0.05f, 0f);
        var top = new Vector3(edge + direction * 0.45f, floorY + CenterAboveFeet, 0f);
        Vector3 from = player.transform.position;
        var palm = new Vector3(edge + direction * 0.06f, floorY + 0.04f, 0f);
        Vector3 apart = Vector3.forward * 0.17f;
        if (prisoner != null)
        {
            prisoner.BeginOverride("ClimbOnto", 0f, false, 0.1f, 0.2f);
            prisoner.ClampFeet(false);
        }
        motion?.Face(direction);
        const float catchTime = 0.22f, holdTime = 0.18f, riseTime = 1.0f;
        for (float t = 0f; t < catchTime + holdTime + riseTime; t += Time.deltaTime)
        {
            Vector3 p;
            float pose;
            if (t < catchTime)
            {
                p = Vector3.Lerp(from, hang, Mathf.SmoothStep(0f, 1f, t / catchTime));
                pose = 0.2f;
            }
            else if (t < catchTime + holdTime)
            {
                p = hang + Vector3.down * (0.04f * Mathf.Sin((t - catchTime) / holdTime * Mathf.PI));
                pose = 0.22f;
            }
            else
            {
                float u = (t - catchTime - holdTime) / riseTime;
                float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.75f, u));
                float cross = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, u));
                p = new Vector3(Mathf.Lerp(hang.x, top.x, cross), Mathf.Lerp(hang.y, top.y, rise), 0f);
                pose = Mathf.Lerp(0.24f, 0.57f, u);
            }
            player.PlaceInDoorway(p, Quaternion.identity);
            if (prisoner != null)
            {
                prisoner.ScrubOverride(pose, finishBlend: t > 0.1f);
                prisoner.SetOverridePose(direction, 0f);
                float grip = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(catchTime + holdTime + riseTime * 0.7f, catchTime + holdTime + riseTime, t));
                prisoner.SetLedgeGrips(palm + apart, palm - apart, grip);
            }
            yield return null;
        }
        player.PlaceInDoorway(top, Quaternion.identity);
        prisoner?.EndOverride("Idle");
        player.SetDoorwayWalk(false);
        climb = null;
        Landed?.Invoke(direction > 0);
    }

    private void Say(string text, float seconds)
    {
        Hint = text;
        HintUntil = Time.time + seconds;
    }
}
