using System;
using System.Collections;
using UnityEngine;

// A heap of scrap the hero can throw from (the cell's bread throw, with metal): a tap on the heap (E on PC)
// picks up a piece, a swipe from anywhere throws it — the swipe's direction is the throw's direction, its
// length the strength. The piece flies, rings on whatever it hits and skids; where it lands a noise goes out
// that guards investigate (CityThrowable.Noise). The heap never runs out.
public sealed class CityThrowable : MonoBehaviour
{
    [SerializeField] private SideViewPlayer player;
    [SerializeField] private GameObject pieceTemplate;
    [SerializeField, Min(0.1f)] private float reach = 1.2f;
    [SerializeField] private Vector2 swipeSpeed = new Vector2(5f, 13f);
    [SerializeField, Range(0.1f, 1f)] private float fullSwipe = 0.45f;
    [SerializeField, Range(0.01f, 0.3f)] private float minSwipe = 0.06f;
    [SerializeField] private AudioClip[] impacts = new AudioClip[0];
    [SerializeField] private float groundY;

    // Where a thrown thing landed and how loud it was (0..1).
    public static event Action<Vector3, float> Noise;

    public bool Holding { get; private set; }

    private CellMotion motion;
    private bool aiming;
    private Vector2 swipeStart;
    private Vector3 direction;
    private float strength;
    private bool release;
    private PrisonSfx sfx;

    private void Awake()
    {
        motion = player.GetComponent<CellMotion>();
        if (impacts == null || impacts.Length == 0)
        {
            var clang = CitySfx.Load("GrateClang");
            impacts = clang != null ? new[] { clang } : Resources.LoadAll<AudioClip>("CueClips/Clink");
        }
    }

    public static void Raise(Vector3 at, float loudness) => Noise?.Invoke(at, loudness);

    private bool Near => Mathf.Abs(player.transform.position.x - transform.position.x) <= reach
                         && Mathf.Abs(player.transform.position.y - 0.9f - transform.position.y) < 1.2f;

    private void Update()
    {
        if (!SideViewPlayer.CanReadInput || motion == null || motion.Busy)
        {
            aiming = false;
            return;
        }
        if (!Holding)
        {
            if (Near) GameInput.OfferUse(transform);
            if (Near && GameInput.GetKeyDown(KeyCode.E))
            {
                Holding = true;
                motion.Hold(pieceTemplate);
            }
            return;
        }

        GameInput.RequestAim();
        if (GameInput.GetMouseButtonDown(0))
        {
            aiming = true;
            swipeStart = GameInput.mousePosition;
        }
        if (!aiming) return;
        bool released = GameInput.GetMouseButtonUp(0);
        if (!released && !GameInput.GetMouseButton(0))
        {
            aiming = false;
            motion.SetAim(Vector3.zero, false);
            return;
        }
        Vector2 swipe = (Vector2)GameInput.mousePosition - swipeStart;
        float length = swipe.magnitude / Mathf.Max(1f, Screen.height);
        if (length < minSwipe)
        {
            if (released) aiming = false;
            return;
        }
        direction = new Vector3(swipe.x, swipe.y, 0f).normalized;
        strength = Mathf.Clamp01((length - minSwipe) / Mathf.Max(0.01f, fullSwipe - minSwipe));
        motion.SetAim(direction, true);
        release = released;
    }

    private void LateUpdate()
    {
        if (!aiming || !release) return;
        aiming = false;
        release = false;
        Holding = false;
        Vector3 velocity = direction * Mathf.Lerp(swipeSpeed.x, swipeSpeed.y, strength);
        StartCoroutine(motion.ThrowGesture(velocity, () => StartCoroutine(Fly(motion.ThrowOrigin(velocity), velocity))));
    }

    private IEnumerator Fly(Vector3 origin, Vector3 velocity)
    {
        var piece = Instantiate(pieceTemplate, origin, Quaternion.identity);
        piece.SetActive(true);
        if (sfx == null) sfx = PrisonSfx.Create(piece.transform, "Scrap", 30f);
        Vector3 p = origin;
        p.z = 0.2f;
        Vector3 spin = new Vector3(UnityEngine.Random.Range(-500f, 500f), UnityEngine.Random.Range(-200f, 200f), -velocity.x * 120f);
        int bounces = 0;
        bool announced = false;
        for (float t = 0f; t < 6f; t += Time.deltaTime)
        {
            float dt = Time.deltaTime;
            velocity += Physics.gravity * dt;
            Vector3 next = p + velocity * dt;
            if (Physics.Linecast(p, next, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.attachedRigidbody == null)
            {
                next = hit.point + hit.normal * 0.04f;
                velocity = Vector3.Reflect(velocity, hit.normal) * 0.35f;
                spin *= 0.5f;
                Clang(next, bounces == 0 ? 1f : 0.45f);
                if (!announced) { Raise(next, 1f); announced = true; }
                bounces++;
            }
            else if (next.y <= groundY + 0.04f)
            {
                next.y = groundY + 0.04f;
                velocity.y = -velocity.y * 0.3f;
                velocity.x *= 0.55f;
                spin *= 0.5f;
                Clang(next, bounces == 0 ? 1f : 0.4f);
                if (!announced) { Raise(next, 1f); announced = true; }
                bounces++;
            }
            p = next;
            piece.transform.position = p;
            piece.transform.rotation = Quaternion.Euler(spin * dt) * piece.transform.rotation;
            if (bounces >= 4 || (bounces > 0 && velocity.sqrMagnitude < 0.2f)) break;
            yield return null;
        }
        // It stays where it fell, then is cleared away later so the street does not fill up.
        yield return new WaitForSeconds(20f);
        Destroy(piece);
    }

    private void Clang(Vector3 at, float volume)
    {
        if (impacts.Length == 0) return;
        AudioSource.PlayClipAtPoint(impacts[UnityEngine.Random.Range(0, impacts.Length)], at, 0.9f * volume);
        if (volume > 0.9f && CityCamera.Instance != null) CityCamera.Instance.Punch(0.015f, 0.12f);
    }
}
