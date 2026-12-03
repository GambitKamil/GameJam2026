using System.Collections;
using UnityEngine;

// The chase out of the square to the bridge. On the alarm two guards come running out of the square behind
// him with their torches on him and the patrol truck roars up the road at their back, headlights and
// searchlight on him. He has to keep running: over the barrier, sliding under the fallen pipe (crouch while
// running), through the gutted building, over the rubble, onto the bridge. The guards run a little slower
// than he does, so a clean run always gets away; hesitate too long and a hand closes on him (GAME OVER).
public sealed class CityChase : MonoBehaviour, ICityRestore
{
    [SerializeField] private SideViewPlayer hero;
    [SerializeField] private SquareControl square;
    [SerializeField] private CellGuardController[] guards = new CellGuardController[0];
    [SerializeField] private PatrolTruck truck;
    [SerializeField] private float startBehind = 15f;
    [Tooltip("They run at his pace this far behind him; stop or turn back and they close in.")]
    [SerializeField, Min(1f)] private float followGap = 5f;
    [SerializeField, Min(1f)] private float topSpeed = 5.2f;
    [Tooltip("Seconds of standing still (or going back) before they stop holding off and run him down.")]
    [SerializeField, Min(0.2f)] private float stallSeconds = 1.2f;
    [SerializeField] private float stopX = 318f;         // the guards and the truck stop at the bridge's broken end
    [SerializeField] private float truckLane = 5.2f;
    [SerializeField] private float catchDistance = 0.85f;

    public bool Running { get; private set; }
    public bool Stopped { get; private set; }

    private float stall;
    private Rigidbody heroBody;

    private void Start()
    {
        foreach (var g in guards) if (g != null) g.gameObject.SetActive(false);
        if (square != null) square.AlertRaised += Begin;
    }

    private void OnDestroy()
    {
        if (square != null) square.AlertRaised -= Begin;
    }

    public void RestoreTo(int checkpoint)
    {
        if (checkpoint < 6) return;
        StartCoroutine(BeginSoon());
    }

    private IEnumerator BeginSoon()
    {
        yield return new WaitForSeconds(1.2f);
        Begin();
    }

    private void Begin()
    {
        if (Running) return;
        Running = true;
        hero.SlideAllowed = true;
        heroBody = hero.GetComponent<Rigidbody>();
        float x = hero.transform.position.x;
        for (int i = 0; i < guards.Length; i++)
        {
            var g = guards[i];
            g.gameObject.SetActive(true);
            g.Run = true;
            g.PlaceAt(x - startBehind - i * 1.6f, 1);
        }
        if (truck != null)
        {
            truck.SetActive(true);
            truck.Place(x - startBehind - 14f, 1, truckLane);
            truck.Cruise(0f);
        }
    }

    private void Update()
    {
        if (!Running || Stopped || CityCheckpoints.Failing) return;
        Vector3 h = hero.transform.position;
        float vx = heroBody != null && !heroBody.isKinematic ? heroBody.linearVelocity.x : 0f;
        // Running on: they hold their distance. Standing, hiding or turning back: the gap closes.
        stall = vx < 0.8f ? stall + Time.deltaTime : Mathf.Max(0f, stall - Time.deltaTime * 2f);
        float hold = stall > stallSeconds ? 0f : followGap;
        for (int i = 0; i < guards.Length; i++)
        {
            var g = guards[i];
            if (g == null || !g.gameObject.activeInHierarchy) continue;
            g.AimAt(h + Vector3.up * 0.3f);
            float target = Mathf.Min(stopX - i * 1.2f, h.x - hold - i * 1.4f);
            float gx = g.transform.position.x;
            float speed = Mathf.Clamp((target - gx) * 1.6f + Mathf.Max(vx, 0f), 0f, topSpeed);
            g.Step(target, speed);
            if (h.x - g.transform.position.x < catchDistance && Mathf.Abs(h.y - 0.9f - g.transform.position.y) < 1.5f)
            {
                Stopped = true;
                Haptics.Play(Haptics.Strength.Heavy);
                CityCheckpoints.Fail();
                return;
            }
        }
        if (truck != null)
        {
            // Keep to the guards' backs, headlights on him.
            float want = Mathf.Min(stopX - 6f, h.x - 13f);
            float gap = want - truck.X;
            truck.Cruise(Mathf.Clamp(gap * 0.9f + 3f, 0f, 9f));
            if (truck.X >= stopX - 6f) truck.Stop();
            truck.Searchlight?.AimAt(h + Vector3.up * 0.4f, 2f);
            if (Time.frameCount % 90 == 0) truck.Rev(0.5f);
        }
    }

    // The bridge fell between them: stop at the edge, torches on him across the gap.
    public void HaltAtEdge()
    {
        Stopped = true;
        foreach (var g in guards) if (g != null) g.StopMoving();
        if (truck != null) truck.Stop();
    }
}
