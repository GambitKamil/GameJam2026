using System.Collections;
using UnityEngine;

// The rusted drain grate in the middle of the laundry floor. When the prisoner steps on it,
// it sags and creaks, then snaps: the collider goes, the two halves tumble into the dark and he
// falls about seven metres into the flooded sewer below.
public sealed class BreakableFloorController : MonoBehaviour
{
    [SerializeField] private SideViewPlayer player;
    [SerializeField] private Collider grateCollider;
    [Tooltip("The visible halves; they fall with the prisoner.")]
    [SerializeField] private Transform[] pieces;
    [SerializeField] private Vector2 spanX = new Vector2(34.45f, 35.75f);
    [Tooltip("Creak before it gives way. 0 = it snaps the moment he steps on it.")]
    [SerializeField, Min(0f)] private float sagSeconds = 0f;
    [SerializeField] private float sinkTo = -15.2f;

    [SerializeField] private WaterController water;
    [SerializeField] private SideViewCamera rig;
    [SerializeField] private ParticleSystem dust;
    [SerializeField] private ParticleSystem debris;
    [SerializeField] private AudioSource creak;
    [SerializeField] private AudioSource snap;

    public bool Broken { get; private set; }
    public event System.Action OnBreak;

    private bool triggered;
    private Rigidbody body;

    private void Awake()
    {
        body = player.GetComponent<Rigidbody>();
        VentilationAudio.Fill(creak, VentilationAudio.Cue.Creak);
        VentilationAudio.Fill(snap, VentilationAudio.Cue.Bang);
    }

    private void Update()
    {
        if (triggered || body.isKinematic) return;
        Vector3 p = body.position;
        // Any foot on the grate: the moment his centre is over it.
        if (p.x > spanX.x + 0.05f && p.x < spanX.y - 0.05f && p.y < 1.25f && p.y > 0.3f)
        {
            triggered = true;
            StartCoroutine(Break());
        }
    }

    private IEnumerator Break()
    {
        if (creak != null && creak.clip != null) creak.Play();
        if (dust != null) dust.Emit(18);
        var rest = new Vector3[pieces.Length];
        var restRot = new Quaternion[pieces.Length];
        for (int i = 0; i < pieces.Length; i++) { rest[i] = pieces[i].position; restRot[i] = pieces[i].rotation; }
        for (float t = 0f; t < sagSeconds; t += Time.deltaTime)
        {
            float k = t / sagSeconds;
            for (int i = 0; i < pieces.Length; i++)
            {
                float side = i == 0 ? 1f : -1f;
                pieces[i].SetPositionAndRotation(rest[i] + Vector3.down * 0.07f * k,
                    restRot[i] * Quaternion.Euler(0f, 0f, side * -7f * k + Mathf.Sin(t * 70f) * 0.6f));
            }
            if (rig != null) rig.Shake = Random.insideUnitSphere * 0.015f * k;
            yield return null;
        }

        Broken = true;
        grateCollider.enabled = false;
        // The swimmer takes over the animation at the splash.
        var bridge = player.GetComponentInChildren<PrisonerAnimatorBridge>();
        if (bridge != null)
        {
            var motion = player.GetComponent<CellMotion>();
            bridge.BeginOverride("Fall_Start", 1.5f, false, 0.06f);
            bridge.SetOverridePose(motion != null ? motion.Facing : 1, 0f);
            StartCoroutine(FlailWhileFalling(bridge));
        }
        if (snap != null && snap.clip != null) snap.PlayOneShot(snap.clip, 0.9f);
        if (debris != null) debris.Emit(40);
        if (dust != null) dust.Emit(30);
        OnBreak?.Invoke();
        // He drops straight through: centre him over the hole (the capsule is narrower than it) and kick him down.
        float radius = player.GetComponent<CapsuleCollider>().radius + 0.02f;
        Vector3 at = body.position;
        at.x = Mathf.Clamp(at.x, spanX.x + radius, spanX.y - radius);
        body.position = at;
        Vector3 v = body.linearVelocity;
        v.x = 0f;
        v.y = Mathf.Min(v.y, -2.5f);
        body.linearVelocity = v;
        StartCoroutine(Shake(0.35f, 0.08f));

        var speed = new Vector3[pieces.Length];
        var spin = new float[pieces.Length];
        for (int i = 0; i < pieces.Length; i++)
        {
            float side = i == 0 ? -1f : 1f;
            speed[i] = new Vector3(side * Random.Range(0.4f, 0.8f), -0.6f, Random.Range(-0.1f, 0.25f));
            spin[i] = side * Random.Range(160f, 260f);
        }
        var wet = new bool[pieces.Length];
        int settled = 0;
        while (settled < pieces.Length)
        {
            settled = 0;
            for (int i = 0; i < pieces.Length; i++)
            {
                Transform piece = pieces[i];
                Vector3 p = piece.position;
                if (p.y <= sinkTo) { settled++; continue; }
                bool under = water != null && p.y < water.Level;
                if (under && !wet[i])
                {
                    wet[i] = true;
                    water.Splash(p, 0.45f);
                    speed[i] *= 0.2f;
                    spin[i] *= 0.15f;
                }
                speed[i].y = under ? Mathf.MoveTowards(speed[i].y, -1.1f, Time.deltaTime * 4f) : speed[i].y - 9.81f * Time.deltaTime;
                speed[i].x = Mathf.MoveTowards(speed[i].x, 0f, Time.deltaTime * (under ? 1.5f : 0.1f));
                p += speed[i] * Time.deltaTime;
                p.y = Mathf.Max(p.y, sinkTo);
                piece.SetPositionAndRotation(p, piece.rotation * Quaternion.Euler(spin[i] * 0.3f * Time.deltaTime, 0f, spin[i] * Time.deltaTime));
            }
            yield return null;
        }
    }

    private IEnumerator FlailWhileFalling(PrisonerAnimatorBridge bridge)
    {
        yield return new WaitForSeconds(0.38f);
        if (!body.isKinematic && body.linearVelocity.y < -2f && (water == null || body.position.y > water.Level + 0.1f))
            bridge.BeginOverride("Fall_Flail_Loop", 1f, false, 0.10f);
    }

    private IEnumerator Shake(float seconds, float amplitude)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            if (rig != null) rig.Shake = Random.insideUnitSphere * amplitude * (1f - t / seconds);
            yield return null;
        }
        if (rig != null) rig.Shake = Vector3.zero;
    }
}
