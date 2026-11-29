using UnityEngine;

// A running laundry machine: the drum (with the clothes inside) turns through a wash / pause /
// spin cycle, the cabinet shivers harder on the spin, status LEDs blink and the motor hum follows the
// drum speed. Visual and sound only; nothing here has colliders or touches gameplay.
public sealed class WasherRunner : MonoBehaviour
{
    [Header("Drum")]
    [SerializeField] private Transform drum;
    [Tooltip("Degrees per second while washing.")]
    [SerializeField, Min(0f)] private float washSpeed = 70f;
    [Tooltip("Degrees per second at full spin.")]
    [SerializeField, Min(0f)] private float spinSpeed = 420f;
    [SerializeField, Min(2f)] private float cycleSeconds = 16f;
    [SerializeField, Range(0f, 1f)] private float cycleOffset;

    [Header("Cabinet")]
    [SerializeField] private Transform cabinet;
    [Tooltip("Shake in metres at full spin.")]
    [SerializeField, Range(0f, 0.02f)] private float vibration = 0.006f;

    [Header("Status lights")]
    [SerializeField] private Renderer runningLed;
    [SerializeField] private Renderer spinLed;
    [SerializeField] private Color ledColor = new Color(0.35f, 1f, 0.5f);
    [SerializeField] private Color spinColor = new Color(1f, 0.62f, 0.25f);
    [SerializeField, Min(0f)] private float ledBrightness = 2f;

    [Header("Sound")]
    [SerializeField] private AudioSource motor;
    [SerializeField, Range(0f, 1f)] private float motorVolume = 0.25f;

    private Vector3 cabinetRest;
    private MaterialPropertyBlock block;
    private float clock;
    private float speed;
    private float seed;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        if (cabinet != null) cabinetRest = cabinet.localPosition;
        clock = cycleOffset * cycleSeconds;
        seed = Random.value * 100f;
        if (motor != null && motor.clip != null)
        {
            motor.loop = true;
            motor.time = Random.Range(0f, motor.clip.length);
            motor.Play();
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        clock = Mathf.Repeat(clock + dt, cycleSeconds);
        float t = clock / cycleSeconds;
        // 0-55% wash (back and forth), 55-65% pause, 65-100% spin up and coast down.
        float target;
        float spin = 0f;
        if (t < 0.55f)
            target = washSpeed * Mathf.Sign(Mathf.Sin(t * Mathf.PI * 9f));
        else if (t < 0.65f)
            target = 0f;
        else
        {
            spin = Mathf.Sin(Mathf.InverseLerp(0.65f, 1f, t) * Mathf.PI);
            target = Mathf.Lerp(washSpeed, spinSpeed, spin);
        }
        speed = Mathf.MoveTowards(speed, target, dt * 260f);
        if (drum != null) drum.Rotate(0f, 0f, speed * dt, Space.Self);

        float load = Mathf.Clamp01(Mathf.Abs(speed) / Mathf.Max(1f, spinSpeed));
        if (cabinet != null)
        {
            float shake = vibration * (0.25f + load * 1.6f);
            float time = Time.time * 38f + seed;
            cabinet.localPosition = cabinetRest + new Vector3(
                (Mathf.PerlinNoise(time, 0f) - 0.5f) * shake,
                (Mathf.PerlinNoise(0f, time) - 0.5f) * shake * 0.5f, 0f);
        }

        // Running LED: slow heartbeat. Spin LED: on during the spin.
        bool beat = Mathf.Repeat(Time.time + seed, 1.4f) < 0.9f;
        SetLed(runningLed, ledColor, beat ? 1f : 0.25f);
        SetLed(spinLed, spinColor, spin > 0.05f ? (Mathf.Repeat(Time.time * 3f, 1f) < 0.5f ? 1f : 0.4f) : 0.03f);

        if (motor != null)
        {
            motor.volume = motorVolume * (0.45f + load * 0.75f);
            motor.pitch = 0.75f + load * 0.45f;
        }
    }

    private void SetLed(Renderer led, Color color, float level)
    {
        if (led == null) return;
        block.Clear();
        block.SetColor("_EmissionColor", color * ledBrightness * level);
        block.SetColor("_Color", Color.Lerp(color * 0.2f, color, level));
        led.SetPropertyBlock(block);
    }
}
