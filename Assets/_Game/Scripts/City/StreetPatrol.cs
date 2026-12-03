using System.Collections;
using UnityEngine;

// The first street. When the hero reaches the mouth of the alley a diesel grows out of the rain, the patrol
// truck rolls in from the right and the camera pulls back onto it; its searchlight combs the far facades,
// the wrecks and the pavement. Then it patrols the street both ways, slowly, sweeping the pavement around
// itself, and the hero crosses it from cover to cover. In the beam: the ring fills, the light locks onto
// him, the truck brakes and revs; back into the shadow of a cover in time and it loses him and sweeps on.
public sealed class StreetPatrol : MonoBehaviour, ICityRestore
{
    [SerializeField] private PatrolTruck truck;
    [SerializeField] private SideViewPlayer hero;
    [SerializeField] private CityDetection detection;
    [Header("Route (world X)")]
    [SerializeField] private float introTriggerX = 16f;
    [SerializeField] private float streetStartX = 18f;
    [SerializeField] private float streetEndX = 72f;
    [SerializeField] private float offscreenLeft = -20f;
    [SerializeField] private float offscreenRight = 112f;
    [SerializeField] private float nearLane = 4.1f;
    [SerializeField] private float farLane = 7.3f;
    [Header("Patrol")]
    [SerializeField, Min(0.5f)] private float patrolSpeed = 2.3f;
    [SerializeField, Min(1f)] private float transitSpeed = 8f;
    [SerializeField, Min(0f)] private float pauseOffscreen = 2.5f;
    [Tooltip("Sweep: how far behind and ahead of the truck the beam reaches on the pavement.")]
    [SerializeField] private Vector2 sweepBehindAhead = new Vector2(2.6f, 2.6f);
    [SerializeField, Min(0.5f)] private float sweepPeriod = 4.2f;
    [Tooltip("Ring fill per second when the whole body is in the beam.")]
    [SerializeField, Min(0.1f)] private float fillRate = 2.1f;
    [Tooltip("Movement in the beam draws the eye: ring fill multiplied by this at a run (walking: halfway).")]
    [SerializeField, Min(1f)] private float runningInBeam = 1.5f;
    [Tooltip("Far facades for the opening sweep.")]
    [SerializeField] private float farFacadeZ = 13f;
    [SerializeField] private float alleyMouthX = 14f;

    public bool Finished { get; private set; }
    public bool Spotting { get; private set; }

    private Coroutine program;
    private float sweepClock;
    private float lostFor;
    private Vector3 lastSeenAt;
    private PrisonSfx stinger;
    private CapsuleCollider capsule;
    private Rigidbody heroBody;

    private void Start()
    {
        if (Finished) return;   // restored past the street: the truck belongs to the next beats
        if (truck != null && program == null)
        {
            truck.Place(offscreenRight + 30f, -1, farLane);
            truck.SetActive(true);
            program = StartCoroutine(Program());
        }
    }

    public void RestoreTo(int checkpoint)
    {
        if (checkpoint < 2) return;
        // The street is behind him: the truck has gone on its way.
        Finished = true;
        if (program != null) StopCoroutine(program);
        program = null;
        if (truck != null) truck.SetActive(false);
    }

    // Past the street: the patrol hands the truck over to the next beat.
    public void Finish()
    {
        Finished = true;
        Spotting = false;
        if (program != null) StopCoroutine(program);
        program = null;
        if (CityCamera.Instance != null) CityCamera.Instance.ReleaseFocus();
    }

    private IEnumerator Program()
    {
        // Silent until the hero reaches the alley mouth; the truck waits far off with its engine idling.
        while (hero != null && hero.transform.position.x < introTriggerX) yield return null;
        yield return Intro();
        bool leftwards = false;   // the intro pass went leftwards
        while (!Finished)
        {
            if (leftwards)
            {
                truck.Place(offscreenRight, -1, farLane);
                yield return Pass(-1, offscreenLeft);
            }
            else
            {
                truck.Place(offscreenLeft, 1, nearLane);
                yield return Pass(1, offscreenRight);
            }
            leftwards = !leftwards;
            truck.Stop();
            yield return new WaitForSeconds(pauseOffscreen);
        }
    }

    // The first appearance: slow, lit, the camera leaning onto it, the beam searching the city.
    private IEnumerator Intro()
    {
        truck.Place(offscreenRight - 18f, -1, farLane);
        truck.Cruise(3.2f);
        var cam = CityCamera.Instance;
        float start = Time.time;
        while (truck.X > offscreenLeft)
        {
            float t = Time.time - start;
            float x = truck.X;
            // Out of the alley and onto the open street while it rolls past: it is watching the pavement now,
            // not putting on a show. Running straight past it doesn't work.
            float hx = hero.transform.position.x;
            if (hx > alleyMouthX + 1.5f && Mathf.Abs(x - hx) < 16f)
            {
                if (cam != null) cam.ReleaseFocus();
                Watch(-1, true);
                if (!Spotting) truck.Cruise(2.6f);
                yield return null;
                continue;
            }
            if (cam != null)
            {
                float near = Mathf.InverseLerp(40f, 6f, Mathf.Abs(x - hero.transform.position.x));
                if (t < 14f) cam.Focus(new Vector3(x, 2f, truck.LaneZ), 0.5f * near);
                else cam.ReleaseFocus();
            }
            // Opening sweep: far facades, then the wrecks, then into the alley mouth when it passes it.
            Vector3 aim;
            float phase = t / 3.2f;
            if (Mathf.Abs(x - alleyMouthX) < 9f)
                aim = new Vector3(alleyMouthX - 3f + Mathf.Sin(t * 1.3f) * 2f, 1.2f, 0.8f);
            else if (Mathf.Repeat(phase, 2f) < 1f)
                aim = new Vector3(x - 4f + Mathf.Sin(t * 0.9f) * 8f, 4f + Mathf.Sin(t * 0.5f) * 2.5f, farFacadeZ);
            else
                aim = new Vector3(x + Mathf.Sin(t * 1.1f) * 5f, 0.7f, 10.8f);   // the wrecks on the far kerb
            Track(aim);
            if (Mathf.Abs(x - hero.transform.position.x) < 12f) truck.Cruise(2.6f);
            else truck.Cruise(3.2f);
            yield return null;
        }
        if (cam != null) cam.ReleaseFocus();
    }

    // One patrol pass across the street in `dir`, ending off screen at `endX`.
    private IEnumerator Pass(int dir, float endX)
    {
        sweepClock = Random.Range(0f, sweepPeriod);
        while (!Finished && (dir > 0 ? truck.X < endX : truck.X > endX))
        {
            float x = truck.X;
            bool inStreet = x > streetStartX - 12f && x < streetEndX + 12f;
            if (!Spotting)
                truck.Cruise(inStreet ? patrolSpeed : transitSpeed);
            Watch(dir, inStreet);
            yield return null;
        }
    }

    private void Watch(int dir, bool inStreet)
    {
        Searchlight light = truck.Searchlight;
        if (light == null || hero == null) return;
        bool crouching = hero.Crouching;
        Vector3 feet = Feet();
        float exposure = light.Exposure(feet, crouching);
        float dt = Time.deltaTime;
        if (exposure > 0f)
        {
            if (!Spotting)
            {
                Spotting = true;
                truck.Rev(0.8f);
                if (stinger == null) stinger = PrisonSfx.Create(truck.transform, "Spot stinger", 40f);
                stinger.Play(CitySfx.Load("SpotStinger") ?? PrisonSfx.Load("SteelDoorClose"), 0.6f);
                Haptics.Play(Haptics.Strength.Medium);
            }
            lostFor = 0f;
            lastSeenAt = feet + Vector3.up * (crouching ? 0.7f : 1.1f);
            if (heroBody == null) heroBody = hero.GetComponent<Rigidbody>();
            float moving = heroBody != null ? Mathf.Abs(heroBody.linearVelocity.x) : 0f;
            float movement = moving > hero.WalkSpeed * 1.1f ? runningInBeam : moving > 0.5f ? Mathf.Lerp(1f, runningInBeam, 0.5f) : 1f;
            detection.Report(fillRate * (0.45f + 0.55f * exposure) * movement);
            truck.Cruise(0.6f);
            // Once it has him the light stays on him: outrunning the beam in the open doesn't work.
            Track(lastSeenAt, 4f);
            return;
        }
        if (Spotting)
        {
            // Lost him: hold on the last place a moment, then sweep on from there.
            lostFor += dt;
            Track(lastSeenAt + new Vector3(Mathf.Sin(lostFor * 3f) * 1.2f, 0f, 0.4f), 1.2f);
            if (lostFor > 2.2f)
            {
                Spotting = false;
                sweepClock = 0f;
            }
            return;
        }
        // Right by the truck, in the open (nothing between him and the lamp): the crew sees him and the beam
        // swings onto him.
        Vector3 chest = feet + Vector3.up * (crouching ? 0.7f : 1.2f);
        if (light.Lamp != null && Mathf.Abs(truck.X - feet.x) < 4f
            && !Physics.Linecast(light.Lamp.transform.position, chest, ~0, QueryTriggerInteraction.Ignore))
        {
            Track(chest, 3f);
            return;
        }
        // Normal sweep: a slow pendulum over the pavement behind and ahead of the truck.
        sweepClock += dt;
        float s = Mathf.Sin(sweepClock / sweepPeriod * Mathf.PI * 2f) * 0.5f + 0.5f;
        float offset = Mathf.Lerp(-sweepBehindAhead.x, sweepBehindAhead.y, s) * dir;
        float lift = inStreet ? 0.7f + Mathf.Sin(sweepClock * 0.7f) * 0.25f : 3f;
        float lampX = light.Lamp != null ? light.Lamp.transform.position.x : truck.X;
        Track(new Vector3(lampX + offset, lift, inStreet ? 0.2f : 1f));
    }

    private Vector3 Feet()
    {
        if (capsule == null) capsule = hero.GetComponent<CapsuleCollider>();
        float down = capsule != null ? capsule.height * 0.5f - capsule.center.y : 0.9f;
        return hero.transform.position + Vector3.down * down;
    }

    private void Track(Vector3 aim, float speedScale = 1f)
    {
        if (truck.Searchlight != null) truck.Searchlight.AimAt(aim, speedScale);
    }
}
