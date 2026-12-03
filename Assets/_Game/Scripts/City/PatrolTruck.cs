using UnityEngine;

// The heavy patrol truck as a vehicle: it accelerates and brakes with weight, its wheels turn with the
// road speed, the body pitches under braking and trembles at idle, the diesel note follows load and
// speed, the tyres hiss on the wet asphalt, the stack puffs harder under throttle and the rear wheels
// throw spray. Scene scripts only tell it where to go and how fast (Place / Cruise / Stop / Rev).
public sealed class PatrolTruck : MonoBehaviour
{
    [SerializeField] private Transform body;
    [SerializeField] private Transform[] wheels = new Transform[0];
    [SerializeField, Min(0.1f)] private float wheelRadius = 0.56f;
    [SerializeField] private Searchlight searchlight;
    [SerializeField] private Light[] headlights = new Light[0];
    [SerializeField] private Renderer[] brakeGlows = new Renderer[0];
    [SerializeField] private AudioSource engine;
    [SerializeField] private AudioSource tyres;
    [SerializeField] private ParticleSystem exhaust;
    [SerializeField] private ParticleSystem[] spray = new ParticleSystem[0];
    [SerializeField, Min(0.1f)] private float acceleration = 1.3f;
    [SerializeField, Min(0.1f)] private float braking = 2.6f;
    [SerializeField, Min(1f)] private float topSpeed = 9f;
    [SerializeField] private float laneZ = 5f;

    public Searchlight Searchlight => searchlight;
    public float Speed { get; private set; }        // along its facing, m/s
    public int Facing { get; private set; } = 1;     // +1 drives towards +X
    public float X => transform.position.x;
    public bool Stopped => Mathf.Abs(Speed) < 0.05f && targetSpeed <= 0f;
    public float LaneZ => laneZ;
    // Distance it needs to stop from its current speed.
    public float StoppingDistance => Speed * Speed / (2f * braking) + 0.2f;

    private float targetSpeed;
    private float throttle;
    private float rev;
    private float pitch, pitchVelocity;
    private MaterialPropertyBlock block;
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private float baseEnginePitch = 1f;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        if (engine != null) { baseEnginePitch = engine.pitch; engine.loop = true; if (!engine.isPlaying) engine.Play(); }
        if (tyres != null) { tyres.loop = true; tyres.volume = 0f; if (!tyres.isPlaying) tyres.Play(); }
        Facing = transform.right.x >= 0f ? 1 : -1;
    }

    public void Place(float x, int facing, float lane)
    {
        Facing = facing >= 0 ? 1 : -1;
        laneZ = lane;
        transform.SetPositionAndRotation(new Vector3(x, transform.position.y, laneZ), Quaternion.Euler(0f, Facing > 0 ? 0f : 180f, 0f));
        Speed = 0f;
        targetSpeed = 0f;
    }

    public void Cruise(float speed) => targetSpeed = Mathf.Clamp(speed, 0f, topSpeed);
    public void Stop() => targetSpeed = 0f;
    // A burst of engine (spotting, pulling away).
    public void Rev(float amount) => rev = Mathf.Max(rev, amount);

    public void SetActive(bool on)
    {
        gameObject.SetActive(on);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        float before = Speed;
        float rate = targetSpeed > Speed ? acceleration : braking;
        Speed = Mathf.MoveTowards(Speed, targetSpeed, rate * dt);
        float accel = (Speed - before) / dt;
        throttle = Mathf.Lerp(throttle, Mathf.Clamp01(accel / acceleration * 0.8f + Speed / topSpeed * 0.5f), dt * 3f);
        rev = Mathf.MoveTowards(rev, 0f, dt * 0.6f);
        transform.position += new Vector3(Facing * Speed * dt, 0f, 0f);

        // Wheels: the truck's front is its local +X and the axles run along local Z; rolling forward turns
        // them clockwise seen from the camera side.
        float spin = Speed * dt / wheelRadius * Mathf.Rad2Deg;
        foreach (Transform w in wheels)
            if (w != null) w.Rotate(Vector3.forward, -spin, Space.Self);

        // Body: nose dips when braking, squats when pulling away; a diesel shiver at idle.
        float wantPitch = Mathf.Clamp(-accel * 0.55f, -1.6f, 1.6f);
        pitch = Mathf.SmoothDamp(pitch, wantPitch, ref pitchVelocity, 0.35f);
        if (body != null)
        {
            float shiver = (Mathf.PerlinNoise(Time.time * 26f, 0.3f) - 0.5f) * (0.25f + throttle * 0.15f);
            body.localRotation = Quaternion.Euler(shiver * 0.25f, 0f, -pitch + shiver * 0.3f);
        }

        if (engine != null)
        {
            engine.pitch = baseEnginePitch * (0.78f + Speed / topSpeed * 0.45f + throttle * 0.18f + rev * 0.3f);
            engine.volume = 0.75f + throttle * 0.2f + rev * 0.25f;
        }
        if (tyres != null)
        {
            tyres.volume = Mathf.Clamp01(Speed / 5f) * 0.55f;
            tyres.pitch = 0.8f + Speed / topSpeed * 0.5f;
        }
        if (exhaust != null)
        {
            var emission = exhaust.emission;
            emission.rateOverTime = 5f + throttle * 22f + rev * 30f;
        }
        foreach (ParticleSystem s in spray)
        {
            if (s == null) continue;
            var emission = s.emission;
            emission.rateOverTime = Mathf.Clamp01((Speed - 0.6f) / 4f) * 45f;
        }
        bool slowing = accel < -0.3f || Speed < 0.2f;
        float glow = slowing ? 1f : 0.35f;
        foreach (Renderer r in brakeGlows)
        {
            if (r == null) continue;
            block.SetColor(ColorId, new Color(1f, 0.08f, 0.04f, 1f) * glow);
            r.SetPropertyBlock(block);
        }
    }
}
