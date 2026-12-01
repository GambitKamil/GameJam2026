using UnityEngine;

// The red WATER INLET wheel on the flooded floor. It is seized with rust: HOLD E within reach to
// heave it round notch by notch. A full turn takes far more time than one breath, so the prisoner has
// to surface for air and dive back two or three times; the wheel keeps the progress he made.
// Once fully open, water pours from the outlet above and the indicator turns from red to green.
public sealed class WaterInletValve : MonoBehaviour
{
    [SerializeField] private SwimmingController swimmer;
    [SerializeField] private OxygenController oxygen;
    [SerializeField] private Transform wheel;
    [SerializeField, Min(0.3f)] private float reach = 1.1f;
    [Tooltip("Seconds of holding E at the wheel needed to open it fully. Longer than one breath on purpose.")]
    [SerializeField, Min(0.5f)] private float turnSeconds = 36f;
    [Tooltip("Total wheel rotation when fully open, degrees.")]
    [SerializeField] private float fullTurn = 900f;
    [Tooltip("A tap counts as holding for this long (keyboards where E can only be read as typed text).")]
    [SerializeField, Min(0.05f)] private float tapHoldSeconds = 0.35f;
    [SerializeField] private ParticleSystem inflow;
    [SerializeField] private ParticleSystem inflowBubbles;
    [SerializeField] private Renderer indicator;
    [SerializeField] private Light indicatorLight;
    [SerializeField] private AudioSource turnSound;
    [SerializeField] private AudioSource rushSound;

    public bool IsOpen { get; private set; }
    public bool Turning { get; private set; }
    // 0 = shut, 1 = fully open.
    public float Progress { get; private set; }
    public float TurnSeconds { get => turnSeconds; set => turnSeconds = Mathf.Max(0.5f, value); }
    public event System.Action Opened;

    private const float MeanHeave = 0.43f;   // average of the jerky pull curve below
    private Quaternion wheelRest;
    private MaterialPropertyBlock block;
    private float tapUntil;
    private float strain;
    private int lastNotch;
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        if (wheel != null) wheelRest = wheel.localRotation;
        block = new MaterialPropertyBlock();
        VentilationAudio.Fill(turnSound, VentilationAudio.Cue.Ratchet);
        VentilationAudio.Fill(rushSound, VentilationAudio.Cue.WaterRush);
        DrainControlLever.MakePositional(rushSound, 3f, 20f);
        if (inflow != null && rushSound != null) rushSound.transform.position = inflow.transform.position;
        SetOpen(false, true);
    }

    private bool InReach => swimmer != null && swimmer.IsSwimming &&
        Vector3.Distance(swimmer.Position, transform.position) < reach;

    private bool PassedOut => oxygen != null && oxygen.PassedOut;

    private void Update()
    {
        if (IsOpen) return;
        bool reachable = InReach && !PassedOut && (Turning || !swimmer.Locked);
        bool hold = false;
        if (reachable && SideViewPlayer.CanReadInput)
        {
            if (SewerKeys.Pressed(KeyCode.E)) tapUntil = Time.time + tapHoldSeconds;
            hold = GameInput.GetKey(KeyCode.E) || Time.time < tapUntil;
        }
        if (reachable)
            GameInput.OfferUse(wheel != null ? wheel : transform);
        if (reachable)
            SewerPrompt.Offer($"HOLD E  Turn the rusted valve   {Mathf.FloorToInt(Progress * 100f)}%", 2);
        Step(hold, Time.deltaTime);
    }

    // One frame of turning (or letting go). Kept apart from input so tests can drive it.
    private void Step(bool hold, float dt)
    {
        if (hold && !Turning)
        {
            Turning = true;
            swimmer.Locked = true;
            if (swimmer.Bridge != null)
            {
                swimmer.Bridge.BeginOverride("TurnValve_Water", 1f, true, 0.15f);
                swimmer.Bridge.SetOverrideRotation(Quaternion.identity);
            }
        }
        else if (!hold && Turning)
        {
            Turning = false;
            if (!PassedOut) swimmer.Locked = false;
        }
        if (!Turning) return;

        // Hold him at the wheel; he braces and heaves in jerks, the wheel sticks between pulls.
        var body = swimmer.Body;
        Vector3 grip = new Vector3(transform.position.x - 0.15f, transform.position.y + 0.05f, body.position.z);
        body.linearVelocity = (grip - body.position) * 3f;
        strain += dt;
        float heave = Mathf.Clamp01(Mathf.Sin(strain * 4.2f) * 0.8f + 0.35f);
        Progress = Mathf.Min(1f, Progress + dt / turnSeconds * heave / MeanHeave);
        if (swimmer.Bridge != null)
        {
            // In the clip the rim is in front of the prisoner and slightly to his left.
            Vector3 rim = wheel != null ? wheel.position : transform.position;
            Vector3 hips = rim + new Vector3(0.29f, -0.43f, -0.36f);
            swimmer.Bridge.AnchorHips(true, body.transform.InverseTransformPoint(hips));
            swimmer.Bridge.SetOverrideRate(0.8f + heave * 0.35f);
        }
        if (wheel != null)
            wheel.localRotation = wheelRest * Quaternion.Euler(0f, 0f, -Progress * fullTurn + Mathf.Sin(strain * 31f) * 1.2f * heave);

        int notch = Mathf.FloorToInt(Progress * 40f);
        if (notch != lastNotch)
        {
            lastNotch = notch;
            if (turnSound != null && turnSound.clip != null)
            {
                turnSound.pitch = Random.Range(0.75f, 0.95f);
                turnSound.PlayOneShot(turnSound.clip, 0.55f);
            }
        }

        if (Progress >= 1f)
        {
            Turning = false;
            swimmer.Locked = false;
            SetOpen(true, false);
            Opened?.Invoke();
        }
    }

    // Checkpoint restore. A partly turned wheel stays where he left it.
    public void SetOpen(bool open, bool instant)
    {
        if (Turning)
        {
            Turning = false;
            if (swimmer != null && !PassedOut) swimmer.Locked = false;
        }
        IsOpen = open;
        if (open) Progress = 1f;
        lastNotch = Mathf.FloorToInt(Progress * 40f);
        if (wheel != null) wheel.localRotation = wheelRest * Quaternion.Euler(0f, 0f, -Progress * fullTurn);
        Color lamp = open ? new Color(0.25f, 1f, 0.45f) : new Color(1f, 0.12f, 0.06f);
        if (indicator != null)
        {
            indicator.GetPropertyBlock(block);
            block.SetColor(ColorId, lamp * 0.4f);
            block.SetColor(EmissionId, lamp * 2.2f);
            indicator.SetPropertyBlock(block);
        }
        if (indicatorLight != null) indicatorLight.color = lamp;
        if (inflow != null) { if (open) inflow.Play(); else inflow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
        if (inflowBubbles != null) { if (open) inflowBubbles.Play(); else inflowBubbles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
        if (rushSound != null && rushSound.clip != null)
        {
            if (open && !rushSound.isPlaying) rushSound.Play();
            if (!open) rushSound.Stop();
        }
        _ = instant;
    }

    // Back to fully shut (a full level restart, tests).
    public void ResetShut()
    {
        Progress = 0f;
        SetOpen(false, true);
    }
}
