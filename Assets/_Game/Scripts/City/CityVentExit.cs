using System.Collections;
using UnityEngine;

// The chapter opens inside the end of the ventilation duct, high in an alley wall. The hero crawls to the
// grate at its mouth (rain and city light coming through the slats); a tap on the grate (E on PC) and he
// shoves it out: it tumbles down, rings on the asphalt and skids, and he drops after it into the alley.
// Crouching is forced inside the duct, so the low ceiling never needs a button.
public sealed class CityVentExit : MonoBehaviour, ICityRestore
{
    [SerializeField] private SideViewPlayer hero;
    [SerializeField] private Transform grate;
    [SerializeField] private Collider grateBlocker;
    [SerializeField, Tooltip("World X of the duct mouth: crouching is forced before it.")] private float mouthX;
    [SerializeField] private float reach = 1.3f;
    [SerializeField] private float groundY;
    [SerializeField] private AudioSource grateSound;
    [SerializeField] private AudioClip shove;
    [SerializeField] private AudioClip clang;

    public bool Open { get; private set; }

    private PrisonerAnimatorBridge bridge;
    private bool wasInDuct;

    private void Start()
    {
        bridge = hero != null ? hero.GetComponentInChildren<PrisonerAnimatorBridge>() : null;
        if (shove == null) shove = PrisonSfx.Load("GrateUnlock");
        if (clang == null) clang = CitySfx.Load("GrateClang") ?? PrisonSfx.Load("KeyDrop");
        // Control from the first frame: this opening is gameplay, not a cutscene.
        var entrance = FindFirstObjectByType<LevelEntrance>();
        if (entrance != null) entrance.CompleteEntrance();
    }

    public void RestoreTo(int checkpoint)
    {
        if (checkpoint <= 1) return;
        // Coming back further along: the grate is already lying in the alley.
        Open = true;
        if (grateBlocker != null) grateBlocker.enabled = false;
        if (grate != null)
        {
            grate.position = new Vector3(mouthX + 1.6f, groundY + 0.03f, 0.35f);
            grate.rotation = Quaternion.Euler(0f, 18f, 90f);
        }
        enabled = true;
    }

    private void Update()
    {
        if (hero == null) return;
        float x = hero.transform.position.x;
        // Inside the duct he must crouch; outside, crouching is the player's again.
        bool inDuct = x < mouthX - 0.15f && hero.transform.position.y > groundY + 1.6f;
        if (inDuct != wasInDuct)
        {
            hero.ForceCrouch = inDuct;
            wasInDuct = inDuct;
        }
        if (Open || grate == null) return;
        if (Mathf.Abs(grate.position.x - x) < reach + 0.6f)
        {
            GameInput.OfferUse(grate);
            if (Mathf.Abs(grate.position.x - x) < reach && GameInput.GetKeyDown(KeyCode.E) && SideViewPlayer.CanReadInput)
                StartCoroutine(Shove());
        }
    }

    private IEnumerator Shove()
    {
        Open = true;
        if (bridge != null) bridge.PlayAction("PushCrate", 0.55f);
        yield return new WaitForSeconds(0.22f);
        Play(shove, 0.7f, 1.15f);
        Haptics.Play(Haptics.Strength.Medium);
        if (grateBlocker != null) grateBlocker.enabled = false;
        // Out and down: a hinged flip off the mouth, then a fall with a bounce and a skid.
        Vector3 start = grate.position;
        Quaternion startRot = grate.rotation;
        Vector3 velocity = new Vector3(2.2f, 1.2f, -0.25f);
        Vector3 spin = new Vector3(0f, 40f, -260f);
        Vector3 p = start;
        Quaternion r = startRot;
        int bounces = 0;
        float floor = groundY + 0.03f;
        for (float t = 0f; t < 3f; t += Time.deltaTime)
        {
            float dt = Time.deltaTime;
            velocity += Physics.gravity * dt;
            p += velocity * dt;
            r = Quaternion.Euler(spin * dt) * r;
            if (p.y <= floor)
            {
                p.y = floor;
                if (bounces == 0)
                {
                    Play(clang, 0.9f, 1f);
                    if (CityCamera.Instance != null) CityCamera.Instance.Punch(0.04f, 0.25f);
                }
                else Play(clang, 0.4f, 1.2f);
                bounces++;
                velocity.y = -velocity.y * 0.28f;
                velocity.x *= 0.5f;
                spin *= 0.35f;
                if (bounces >= 3 || Mathf.Abs(velocity.y) < 0.4f)
                {
                    // Lie flat and skid to a stop.
                    Quaternion flat = Quaternion.Euler(0f, 18f, 90f);
                    for (float s = 0f; s < 0.35f; s += Time.deltaTime)
                    {
                        p.x += velocity.x * Time.deltaTime * (1f - s / 0.35f);
                        r = Quaternion.Slerp(r, flat, s / 0.35f);
                        grate.SetPositionAndRotation(p, r);
                        yield return null;
                    }
                    grate.rotation = flat;
                    yield break;
                }
            }
            grate.SetPositionAndRotation(p, r);
            yield return null;
        }
    }

    private void Play(AudioClip clip, float volume, float pitch)
    {
        if (grateSound == null || clip == null) return;
        grateSound.pitch = pitch;
        grateSound.PlayOneShot(clip, volume);
    }
}
