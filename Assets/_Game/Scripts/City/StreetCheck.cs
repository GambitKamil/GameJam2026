using System.Collections;
using UnityEngine;

// The street check. Past the patrol street the truck comes back fast from the far end, brakes hard in front
// of the apartment block and two guards climb out with torches. They comb the pavement between the hero
// and the block's door — the abandoned car is the only cover. Next to it lies a heap of scrap: thrown far
// enough, the clang draws both guards to it, they search there a while with their backs to him, and the
// door is his. Seen by a torch, the ring fills (CityDetection) like in the beam.
public sealed class StreetCheck : MonoBehaviour, ICityRestore
{
    [SerializeField] private PatrolTruck truck;
    [SerializeField] private StreetPatrol patrol;
    [SerializeField] private SideViewPlayer hero;
    [SerializeField] private CityDetection detection;
    [SerializeField] private CellGuardController guardA;
    [SerializeField] private CellGuardController guardB;
    [SerializeField] private float triggerX = 77f;
    [SerializeField] private float stopX = 93f;
    [SerializeField] private float doorX = 100.6f;
    [SerializeField] private Vector2 beatA = new Vector2(85.5f, 91f);
    [SerializeField] private Vector2 beatB = new Vector2(92.5f, 98.5f);
    [SerializeField, Min(0.1f)] private float seenRate = 1.1f;
    [SerializeField] private AudioClip airBrake;

    public bool Done { get; private set; }

    private Coroutine program;
    private Coroutine aRoutine, bRoutine;
    private Vector3? noise;
    private float noiseTime;
    private CapsuleCollider heroBody;

    private void OnEnable() => CityThrowable.Noise += OnNoise;
    private void OnDisable() => CityThrowable.Noise -= OnNoise;

    private void Start()
    {
        heroBody = hero.GetComponent<CapsuleCollider>();
        if (guardA != null) guardA.gameObject.SetActive(false);
        if (guardB != null) guardB.gameObject.SetActive(false);
        if (!Done) program = StartCoroutine(Program());
    }

    public void RestoreTo(int checkpoint)
    {
        if (checkpoint < 3) return;
        Done = true;
        if (program != null) StopCoroutine(program);
        if (guardA != null) guardA.gameObject.SetActive(false);
        if (guardB != null) guardB.gameObject.SetActive(false);
    }

    private void OnNoise(Vector3 at, float loudness)
    {
        if (Done) return;
        // Only noises on the street side of the block count (not one thrown inside).
        if (at.x > doorX - 0.5f) return;
        noise = at;
        noiseTime = Time.time;
    }

    private IEnumerator Program()
    {
        while (hero.transform.position.x < triggerX) yield return null;
        if (patrol != null) patrol.Finish();
        // The truck returns from the far end of the street, fast, and pulls up in front of the block.
        truck.SetActive(true);
        truck.Place(stopX + 34f, -1, 5.2f);
        truck.Cruise(8.5f);
        var cam = CityCamera.Instance;
        while (truck.X - stopX > truck.StoppingDistance)
        {
            if (cam != null && hero.transform.position.x < doorX) cam.Focus(new Vector3(truck.X, 2f, 5f), 0.35f);
            truck.Searchlight?.AimAt(new Vector3(truck.X - 6f, 0.8f, 0.4f), 1.5f);
            yield return null;
        }
        truck.Stop();
        truck.Rev(0.6f);
        while (!truck.Stopped) yield return null;
        if (airBrake == null) airBrake = CitySfx.Load("AirBrake");
        if (airBrake != null) AudioSource.PlayClipAtPoint(airBrake, truck.transform.position, 0.8f);
        // The searchlight swings away onto the facades while the men search on foot.
        truck.Searchlight?.AimAt(new Vector3(stopX - 10f, 6f, 15f), 0.6f);
        yield return new WaitForSeconds(0.8f);

        // Doors: one from the cab, one from the back.
        guardA.gameObject.SetActive(true);
        guardB.gameObject.SetActive(true);
        guardA.PlaceAt(truck.X - 3.1f, -1);
        guardB.PlaceAt(truck.X + 4.5f, -1);
        yield return new WaitForSeconds(0.4f);
        if (cam != null && hero.transform.position.x < doorX) cam.Focus(new Vector3((beatA.x + beatB.y) * 0.5f, 1.5f, 2f), 0.25f);
        aRoutine = StartCoroutine(Search(guardA, beatA, 0f));
        bRoutine = StartCoroutine(Search(guardB, beatB, 1.3f));

        while (!Done)
        {
            Watch(guardA);
            Watch(guardB);
            if (noise.HasValue && Time.time - noiseTime < 0.2f)
            {
                Vector3 at = noise.Value;
                noise = null;
                if (aRoutine != null) StopCoroutine(aRoutine);
                if (bRoutine != null) StopCoroutine(bRoutine);
                guardA.StopMoving();
                guardB.StopMoving();
                aRoutine = StartCoroutine(Investigate(guardA, at, 0f, beatA));
                bRoutine = StartCoroutine(Investigate(guardB, at, 0.5f, beatB));
            }
            if (hero.transform.position.x > doorX)
            {
                Done = true;
                CityCheckpoints.Reach(3);
                if (cam != null) cam.ReleaseFocus();
            }
            yield return null;
        }
    }

    private void Watch(CellGuardController g)
    {
        if (g == null || !g.gameObject.activeInHierarchy) return;
        Vector3 feet = hero.transform.position + Vector3.down * 0.9f;
        bool standing = !hero.Crouching;
        float seen = 0f;
        if (g.CanSee(feet + Vector3.up * (standing ? 1.5f : 0.85f), heroBody, standing)) seen += 0.6f;
        if (g.CanSee(feet + Vector3.up * 0.45f, heroBody, standing)) seen += 0.4f;
        if (seen > 0f)
        {
            detection.Report(seenRate * seen);
            g.AimAt(hero.transform.position + Vector3.up * 0.2f);
        }
    }

    // Pace the beat, torch on the pavement ahead, stopping to sweep it.
    private IEnumerator Search(CellGuardController g, Vector2 beat, float delay)
    {
        yield return new WaitForSeconds(delay);
        bool right = false;
        while (true)
        {
            float x = right ? beat.y : beat.x;
            g.AimAt(new Vector3(x + (right ? 2.5f : -2.5f), 0.2f, 0f));
            yield return g.WalkTo(x, 0.9f);
            for (float t = 0f; t < 2.2f; t += Time.deltaTime)
            {
                float s = Mathf.Sin(t * 1.4f);
                g.AimAt(new Vector3(x + g.Facing * (2.2f + s * 1.6f), 0.3f + Mathf.Max(0f, s) * 0.6f, 0.1f));
                yield return null;
            }
            right = !right;
        }
    }

    // Walk to the clang, search around it with the torch, then go back to the beat.
    private IEnumerator Investigate(CellGuardController g, Vector3 at, float delay, Vector2 beat)
    {
        yield return new WaitForSeconds(delay + 0.35f);
        float x = at.x + (g == guardA ? 1.2f : 2.4f);
        g.AimAt(at);
        yield return g.WalkTo(x, 1.35f);
        for (float t = 0f; t < 6.5f; t += Time.deltaTime)
        {
            g.AimAt(at + new Vector3(Mathf.Sin(t * 0.9f + (g == guardA ? 0f : 2f)) * 2.2f, 0.2f, Mathf.Cos(t * 0.7f) * 0.6f));
            yield return null;
        }
        yield return Search(g, beat, 0f);
    }
}
