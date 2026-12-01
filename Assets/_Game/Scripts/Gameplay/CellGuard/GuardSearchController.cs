using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The guard searching the cell: he walks a list of places in order (the open gate, the table, the key's
// hook, the far wall, the rest of the cell) and at each one stops, points his torch at it, sweeps it,
// sometimes looks over a shoulder, then moves on; when the list ends he starts again.
// Seeing works like the corridor patrol: a prisoner in the torch beam (or standing right in front of him)
// fills the suspicion ring over a couple of seconds; the guard's torch follows a shape that keeps showing;
// a full ring is GAME OVER with Retry from the checkpoint. Under the bunk he is never seen.
// The pauses are long enough to slide out from under the bunk and cross the cell on a touch screen.
public sealed class GuardSearchController : MonoBehaviour
{
    [Serializable]
    public sealed class Stop
    {
        public string name = "Spot";
        [Tooltip("Where he stands (world X).")]
        public float standX;
        [Tooltip("What he points the torch at.")]
        public Vector3 look;
        [Min(0.2f)] public float seconds = 3f;
        [Tooltip("Sweep the torch side to side across the spot (metres).")]
        [Min(0f)] public float sweep = 0.35f;
        [Tooltip("Look back over a shoulder half way through.")]
        public bool lookBack;
    }

    [SerializeField] private CellGuardController guard;
    [SerializeField] private SideViewPlayer player;
    [SerializeField] private BedHidingController hiding;
    [SerializeField] private CellCameraDirector cameraDirector;
    [SerializeField] private List<Stop> route = new List<Stop>();

    [Header("Detection")]
    [Tooltip("Seconds of being in plain view before he is sure (the ring fills).")]
    [SerializeField, Min(0.3f)] private float detectionSeconds = 1.6f;
    [Tooltip("How fast the ring empties again once out of sight (per second).")]
    [SerializeField, Min(0.1f)] private float exposureFall = 0.8f;
    [Tooltip("From this much suspicion he stops and turns the torch on the shape.")]
    [SerializeField, Range(0f, 1f)] private float investigateFrom = 0.3f;

    private Collider playerCollider;
    private PrisonSfx riser;
    private AudioClip detectionRiser;
    private bool riserOn;
    private Coroutine patrol;
    private bool investigating;
    private Vector3 suspect;

    public bool Watching { get; private set; }
    public bool Searching => patrol != null;
    public bool Inspecting { get; private set; }
    public bool Caught { get; private set; }
    public float Exposure { get; private set; }
    public event Action OnCaught;

    private void Awake()
    {
        playerCollider = player.GetComponent<Collider>();
        riser = PrisonSfx.Create(transform, "Detection riser");
        detectionRiser = PrisonSfx.Load("DetectionRiser");
    }

    // Detection on (from the moment the door opens); the route is started separately.
    public void Watch() => Watching = true;

    public void Begin()
    {
        Watching = true;
        if (patrol == null)
            patrol = StartCoroutine(Patrol());
    }

    public void Halt()
    {
        Watching = false;
        if (patrol != null) StopCoroutine(patrol);
        patrol = null;
        Inspecting = investigating = false;
        Exposure = 0f;
        if (guard.Meter != null) guard.Meter.Level = 0f;
        StopRiser();
    }

    private IEnumerator Patrol()
    {
        while (true)
        {
            for (int i = 0; i < route.Count; i++)
            {
                Stop stop = route[i];
                guard.AimAhead();
                Coroutine walk = StartCoroutine(guard.WalkTo(stop.standX));
                while (guard.Walking || guard.Turning)
                {
                    if (investigating)
                    {
                        // Stop where he is and hold the torch on the shape, then carry on.
                        StopCoroutine(walk);
                        guard.StopMoving();
                        yield return Investigate();
                        guard.AimAhead();
                        walk = StartCoroutine(guard.WalkTo(stop.standX));
                    }
                    yield return null;
                }
                int side = stop.look.x >= guard.transform.position.x ? 1 : -1;
                if (side != guard.Facing && Mathf.Abs(stop.look.x - guard.transform.position.x) > 0.4f)
                    yield return guard.TurnTo(side);

                Inspecting = true;
                bool lookedBack = false;
                for (float t = 0f; t < stop.seconds; t += Time.deltaTime)
                {
                    if (investigating) { Inspecting = false; yield return Investigate(); Inspecting = true; }
                    float sweep = Mathf.Sin(t * 1.6f) * stop.sweep;
                    guard.AimAt(stop.look + new Vector3(sweep, Mathf.Sin(t * 2.3f) * stop.sweep * 0.3f, 0f));
                    if (stop.lookBack && !lookedBack && t > stop.seconds * 0.5f)
                    {
                        lookedBack = true;
                        StartCoroutine(guard.LookAround(guard.Facing < 0, 2f));
                    }
                    yield return null;
                }
                Inspecting = false;
            }
        }
    }

    // A shape keeps showing in the beam: he stops and holds the torch on it until it is gone.
    private IEnumerator Investigate()
    {
        while (investigating && !Caught)
        {
            guard.AimAt(suspect);
            yield return null;
        }
    }

    private void Update()
    {
        if (!Watching || Caught || guard.KnockedOut || !guard.gameObject.activeInHierarchy)
            return;
        float dt = Time.deltaTime;
        bool concealed = hiding != null && hiding.Concealed;
        bool crouched = player.Crouching;
        Vector3 target = player.transform.position + new Vector3(0f, crouched ? -0.1f : 0.45f, 0f);
        bool visible = !concealed && guard.CanSee(target, playerCollider, !crouched);
        Exposure = Mathf.MoveTowards(Exposure, visible ? 1f : 0f, visible ? dt / detectionSeconds : dt * exposureFall);
        if (visible && Exposure >= investigateFrom)
        {
            suspect = target;
            investigating = true;
        }
        else if (!visible && Exposure < investigateFrom * 0.5f)
            investigating = false;

        if (guard.Meter != null) guard.Meter.Level = Exposure;
        if (Exposure > DetectionMeter.ShowThreshold && !riserOn)
        {
            riserOn = true;
            riser.Play(detectionRiser, 0.7f);
        }
        else if (Exposure <= 0f)
            StopRiser();

        if (Exposure >= 1f)
            StartCoroutine(Spotted(target));
    }

    private IEnumerator Spotted(Vector3 at)
    {
        Caught = true;
        Halt();
        Watching = false;
        guard.AimAt(at);
        if (guard.Meter != null) guard.Meter.Spotted();
        Haptics.Play(Haptics.Strength.Medium);
        if (cameraDirector != null) cameraDirector.Look(guard.ChestPoint, player.transform.position, 0.9f, 0.5f, 0.4f);
        player.SetDoorwayWalk(true);
        OnCaught?.Invoke();
        yield return new WaitForSeconds(0.9f);
        CellCheckpointController.Fail();
    }

    private void StopRiser()
    {
        if (!riserOn) return;
        riserOn = false;
        riser.Stop();
    }

    // Default places, measured from the cell (used by the setup tool; editable in the Inspector).
    public void SetRoute(List<Stop> stops) => route = stops;
}
