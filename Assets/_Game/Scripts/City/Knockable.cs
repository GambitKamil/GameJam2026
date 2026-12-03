using UnityEngine;

// Light junk in the hero's way (crates, chairs): when he runs into it, it is knocked flying off the path
// (and stops colliding with him), so it adds noise and mess to the chase but never stops him dead.
[RequireComponent(typeof(Rigidbody))]
public sealed class Knockable : MonoBehaviour
{
    [SerializeField] private float kick = 3.4f;
    private Rigidbody body;
    private Collider own;
    private SideViewPlayer hero;
    private Collider heroCollider;
    private Rigidbody heroBody;
    private bool knocked;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        own = GetComponent<Collider>();
    }

    private void Start()
    {
        hero = FindFirstObjectByType<SideViewPlayer>();
        if (hero != null)
        {
            heroCollider = hero.GetComponent<Collider>();
            heroBody = hero.GetComponent<Rigidbody>();
        }
    }

    private void Update()
    {
        if (knocked || hero == null) return;
        Vector3 h = hero.transform.position;
        Vector3 p = transform.position;
        float dx = p.x - h.x;
        if (Mathf.Abs(dx) > 1.3f || Mathf.Abs(h.y - 0.9f - p.y) > 1.2f) return;
        float speed = heroBody != null ? heroBody.linearVelocity.x : 0f;
        if (Mathf.Abs(speed) < 0.3f || Mathf.Sign(speed) != Mathf.Sign(dx)) return;
        knocked = true;
        if (own != null && heroCollider != null) Physics.IgnoreCollision(own, heroCollider, true);
        // Kicked up and ahead, faster than he runs, and off the path into the room behind: seen from the
        // side it clearly flies away from him (a kick straight back into the room would look as if he ran
        // through it, since the camera can't see that depth).
        float ahead = Mathf.Max(Mathf.Abs(speed) * 1.5f, kick * 1.3f);
        body.linearVelocity = Vector3.zero;
        body.AddForce(new Vector3(Mathf.Sign(speed) * ahead, kick * 0.9f, kick * Random.Range(0.45f, 0.65f)), ForceMode.VelocityChange);
        body.AddTorque(Random.insideUnitSphere * 6f, ForceMode.VelocityChange);
        var clips = Resources.LoadAll<AudioClip>("CueClips/Clink");
        if (clips.Length > 0) AudioSource.PlayClipAtPoint(clips[Random.Range(0, clips.Length)], p, 0.6f);
        Haptics.Play(Haptics.Strength.Soft);
    }
}
