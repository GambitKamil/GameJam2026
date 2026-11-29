using UnityEngine;
using UnityEngine.UI;

// Breath held under water. Drains while the prisoner has no air, refills at the surface.
// Low air: the screen closes in, a heartbeat starts and he swims slower; at zero he passes out
// and the sewer checkpoint puts him back.
public sealed class OxygenController : MonoBehaviour
{
    [SerializeField] private SwimmingController swimmer;
    [SerializeField] private SewerCheckpointController checkpoints;

    [Header("Air")]
    [SerializeField, Min(3f)] private float maxSeconds = 25f;
    [SerializeField, Min(0.5f)] private float refillPerSecond = 9f;
    [SerializeField, Range(0.05f, 0.9f)] private float warningFraction = 0.35f;
    [SerializeField, Range(0.2f, 1f)] private float slowestSpeed = 0.55f;

    [Header("Presentation")]
    [SerializeField] private Image meterFill;
    [SerializeField] private CanvasGroup meterGroup;
    [SerializeField] private AudioSource heartbeat;
    [SerializeField] private AudioSource gasp;
    [SerializeField] private KitchenGrade grade;

    public float Seconds { get; private set; }
    public float Fraction => Seconds / maxSeconds;
    public float MaxSeconds { get => maxSeconds; set => maxSeconds = Mathf.Max(3f, value); }
    // Swim speed multiplier: full until the warning, then down to slowestSpeed.
    public float SpeedFactor => Mathf.Lerp(slowestSpeed, 1f, Mathf.Clamp01(Fraction / warningFraction));
    public bool PassedOut { get; private set; }

    private float shown;
    private float beatClock;
    private bool wasHolding;

    private void Awake()
    {
        Seconds = maxSeconds;
        VentilationAudio.Fill(heartbeat, VentilationAudio.Cue.Heartbeat);
        VentilationAudio.Fill(gasp, VentilationAudio.Cue.Breath);
        if (meterGroup != null) meterGroup.alpha = 0f;
    }

    public void Refill()
    {
        Seconds = maxSeconds;
        PassedOut = false;
        wasHolding = false;
    }

    private void Update()
    {
        bool holding = swimmer != null && swimmer.NeedsAir && !PassedOut;
        if (holding)
            Seconds = Mathf.Max(0f, Seconds - Time.deltaTime);
        else if (!PassedOut)
            Seconds = Mathf.Min(maxSeconds, Seconds + refillPerSecond * Time.deltaTime);

        if (wasHolding && !holding && !PassedOut && Fraction < 0.6f && gasp != null && gasp.clip != null)
            gasp.PlayOneShot(gasp.clip, Mathf.Lerp(0.9f, 0.35f, Fraction));
        wasHolding = holding;

        if (holding && Seconds <= 0f)
        {
            PassedOut = true;
            if (checkpoints != null) checkpoints.PassOut();
        }

        // Meter: fades in while holding breath or refilling.
        bool visible = swimmer != null && swimmer.IsSwimming && (holding || Seconds < maxSeconds - 0.05f);
        shown = Mathf.MoveTowards(shown, visible ? 1f : 0f, Time.deltaTime * 2.5f);
        if (meterGroup != null) meterGroup.alpha = shown;
        if (meterFill != null)
        {
            meterFill.fillAmount = Fraction;
            meterFill.color = Color.Lerp(new Color(0.95f, 0.32f, 0.22f), new Color(0.62f, 0.86f, 0.95f),
                Mathf.Clamp01((Fraction - 0.1f) / warningFraction));
        }

        float danger = holding ? Mathf.Clamp01(1f - Fraction / warningFraction) : 0f;
        if (grade != null) grade.Suffocation = Mathf.MoveTowards(grade.Suffocation, danger, Time.deltaTime * 1.5f);

        if (danger > 0f && heartbeat != null && heartbeat.clip != null)
        {
            beatClock -= Time.deltaTime;
            if (beatClock <= 0f)
            {
                beatClock = Mathf.Lerp(0.95f, 0.42f, danger);
                heartbeat.PlayOneShot(heartbeat.clip, Mathf.Lerp(0.35f, 0.9f, danger));
            }
        }
    }
}
