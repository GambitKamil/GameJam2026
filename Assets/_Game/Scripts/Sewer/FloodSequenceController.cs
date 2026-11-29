using UnityEngine;

// The puzzle's pay-off and the emergency. Once the inlet is open AND the drain is closed the water
// starts to rise; a few seconds later a main bursts, the rise speeds up, the floodlights stutter,
// red emergency lamps and the siren come on, the camera shakes and tense music starts. The only way
// out is the ladder whose lower rungs are missing - the water carries him up to it.
public sealed class FloodSequenceController : MonoBehaviour
{
    private enum State { Idle, Rising, Bursting, Escaped }

    [SerializeField] private WaterController water;
    [SerializeField] private WaterInletValve valve;
    [SerializeField] private DrainControlLever drain;
    [SerializeField] private SewerCheckpointController checkpoints;
    [SerializeField] private SwimmingController swimmer;
    [SerializeField] private SideViewCamera rig;
    [SerializeField] private Camera view;

    [Header("Timing")]
    [SerializeField, Min(0.001f)] private float slowRise = 0.06f;
    [SerializeField, Min(0.001f)] private float fastRise = 0.22f;
    [SerializeField, Min(0f)] private float burstDelay = 6f;
    [SerializeField, Min(0f)] private float shakeAmplitude = 0.025f;
    [SerializeField] private float emergencyFov = 29f;

    [Header("Burst main")]
    [SerializeField] private Transform burstPipe;
    [SerializeField] private ParticleSystem burstJet;
    [SerializeField] private ParticleSystem burstBubbles;
    [SerializeField] private ParticleSystem ceilingDrips;

    [Header("Lights")]
    [SerializeField] private Light[] floodlights;
    [SerializeField] private Renderer[] floodlightLenses;
    [SerializeField] private Light[] emergencyLamps;
    [SerializeField] private Renderer[] emergencyLenses;

    [Header("Sound")]
    [SerializeField] private AudioSource bang;
    [SerializeField] private AudioSource groan;
    [SerializeField] private AudioSource siren;
    [SerializeField] private AudioSource music;
    [SerializeField] private AudioSource burstRush;

    public bool Active => state is State.Rising or State.Bursting;
    public bool Burst => state == State.Bursting;

    private State state;
    private float clock;
    private float defaultFov;
    private float[] floodBase;
    private float[] emergencyBase;
    private float[] flickerUntil;
    private float spike;
    private MaterialPropertyBlock block;
    private Color[] lensBase;
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private Quaternion pipeRest;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        defaultFov = view != null ? view.fieldOfView : 25f;
        floodBase = new float[floodlights.Length];
        flickerUntil = new float[floodlights.Length];
        for (int i = 0; i < floodlights.Length; i++) floodBase[i] = floodlights[i].intensity;
        emergencyBase = new float[emergencyLamps.Length];
        for (int i = 0; i < emergencyLamps.Length; i++) emergencyBase[i] = emergencyLamps[i].intensity;
        lensBase = new Color[floodlightLenses.Length];
        for (int i = 0; i < floodlightLenses.Length; i++)
            lensBase[i] = floodlightLenses[i] != null ? floodlightLenses[i].sharedMaterial.GetColor(EmissionId) : Color.black;
        if (burstPipe != null) pipeRest = burstPipe.localRotation;
        VentilationAudio.Fill(bang, VentilationAudio.Cue.Bang);
        VentilationAudio.Fill(groan, VentilationAudio.Cue.Creak);
        VentilationAudio.Fill(siren, VentilationAudio.Cue.Siren);
        VentilationAudio.Fill(music, VentilationAudio.Cue.TenseLoop);
        VentilationAudio.Fill(burstRush, VentilationAudio.Cue.WaterRush);
        ResetIdle();
    }

    private void OnEnable()
    {
        valve.Opened += OnPuzzleStep;
        drain.Closed += OnPuzzleStep;
    }

    private void OnDisable()
    {
        valve.Opened -= OnPuzzleStep;
        drain.Closed -= OnPuzzleStep;
    }

    private void OnPuzzleStep()
    {
        if (state == State.Idle && valve.IsOpen && drain.IsClosed)
        {
            Begin();
            checkpoints.SaveAfterPuzzle();
        }
    }

    // Back to before the puzzle (checkpoint 1).
    public void ResetIdle()
    {
        state = State.Idle;
        clock = 0f;
        water.RiseSpeed = 0f;
        water.TargetLevel = water.Level;
        SetEmergency(false);
        for (int i = 0; i < floodlights.Length; i++) floodlights[i].intensity = floodBase[i];
        SetLens(1f);
        if (view != null) view.fieldOfView = defaultFov;
        if (rig != null) rig.Shake = Vector3.zero;
        if (music != null) { music.Stop(); music.volume = 0f; }
        if (burstPipe != null) burstPipe.localRotation = pipeRest;
    }

    // The puzzle is solved: water starts coming in (also used to restart from checkpoint 2).
    public void Begin()
    {
        ResetIdle();
        state = State.Rising;
        water.TargetLevel = water.MaxLevel;
        water.RiseSpeed = slowRise;
        if (groan != null && groan.clip != null) groan.PlayOneShot(groan.clip, 0.6f);
        if (SewerPrompt.Hud != null) SewerPrompt.Hud.ShowCentre(string.Empty);
    }

    // He is out through the hatch: the emergency fades behind the floor.
    public void Escape()
    {
        state = State.Escaped;
        if (rig != null) rig.Shake = Vector3.zero;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (state == State.Rising)
        {
            clock += dt;
            if (clock >= burstDelay) StartBurst();
        }

        bool emergency = state == State.Bursting;
        if (emergency)
        {
            clock += dt;
            // Stuttering floodlights.
            for (int i = 0; i < floodlights.Length; i++)
            {
                if (Time.time > flickerUntil[i] && Random.value < dt * 0.9f)
                    flickerUntil[i] = Time.time + Random.Range(0.05f, 0.35f);
                bool off = Time.time < flickerUntil[i];
                float target = off ? floodBase[i] * Random.Range(0.02f, 0.25f) : floodBase[i] * (0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 7f, i));
                floodlights[i].intensity = target;
            }
            SetLens(floodlights.Length > 0 ? floodlights[0].intensity / Mathf.Max(0.01f, floodBase[0]) : 1f);
            // Rotating beacon feel: pulse the red lamps.
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 6.3f);
            for (int i = 0; i < emergencyLamps.Length; i++)
                emergencyLamps[i].intensity = emergencyBase[i] * Mathf.Max(0.15f, Mathf.Sin(Time.time * 6.3f + i * 1.7f) * 0.5f + 0.5f);
            for (int i = 0; i < emergencyLenses.Length; i++)
            {
                if (emergencyLenses[i] == null) continue;
                emergencyLenses[i].GetPropertyBlock(block);
                block.SetColor(EmissionId, new Color(1f, 0.08f, 0.04f) * (0.6f + 3f * pulse));
                emergencyLenses[i].SetPropertyBlock(block);
            }
            if (burstPipe != null)
                burstPipe.localRotation = pipeRest * Quaternion.Euler(Mathf.Sin(Time.time * 41f) * 1.2f, 0f, Mathf.Sin(Time.time * 37f) * 1.6f);
            if (Random.value < dt * 0.12f) { spike = 1f; if (groan != null && groan.clip != null) groan.PlayOneShot(groan.clip, 0.5f); }
            spike = Mathf.MoveTowards(spike, 0f, dt * 1.6f);
            if (rig != null) rig.Shake = Random.insideUnitSphere * shakeAmplitude * (0.4f + 2.6f * spike);
            if (view != null) view.fieldOfView = Mathf.MoveTowards(view.fieldOfView, emergencyFov, dt * 2f);
        }
        else if (state == State.Escaped && view != null)
            view.fieldOfView = Mathf.MoveTowards(view.fieldOfView, defaultFov, dt * 2f);

        float volume = AudioManager.Instance != null ? AudioManager.Instance.SfxVolume : 1f;
        if (music != null)
        {
            float target = emergency ? 0.42f : state == State.Escaped ? 0f : 0f;
            music.volume = Mathf.MoveTowards(music.volume, target * volume, dt * (emergency ? 0.25f : 0.2f));
            if (music.volume <= 0.001f && music.isPlaying && !emergency) music.Stop();
        }
        if (siren != null)
            siren.volume = Mathf.MoveTowards(siren.volume, (emergency && SewerKeys.HeroInSewer ? 0.24f : state == State.Escaped ? 0.04f : 0f) * volume, dt * 0.5f);
        if (burstRush != null)
            burstRush.volume = Mathf.MoveTowards(burstRush.volume, (emergency && SewerKeys.HeroInSewer ? 0.35f : 0f) * volume, dt * 0.8f);
    }

    private void StartBurst()
    {
        state = State.Bursting;
        clock = 0f;
        water.RiseSpeed = fastRise;
        spike = 1.4f;
        if (bang != null && bang.clip != null) bang.PlayOneShot(bang.clip, 1f);
        if (burstJet != null) burstJet.Play();
        if (burstBubbles != null) burstBubbles.Play();
        if (ceilingDrips != null) ceilingDrips.Play();
        SetEmergency(true);
        if (music != null && music.clip != null && !music.isPlaying) { music.volume = 0f; music.Play(); }
        if (siren != null && siren.clip != null && !siren.isPlaying) siren.Play();
        if (burstRush != null && burstRush.clip != null && !burstRush.isPlaying) burstRush.Play();
        if (SewerPrompt.Hud != null) StartCoroutine(Flash("A MAIN HAS BURST  /  GET TO THE LADDER"));
    }

    private System.Collections.IEnumerator Flash(string text)
    {
        SewerPrompt.Hud.ShowCentre(text);
        yield return new WaitForSeconds(2.6f);
        if (SewerPrompt.Hud != null) SewerPrompt.Hud.ShowCentre(string.Empty);
    }

    private void SetEmergency(bool on)
    {
        foreach (Light lamp in emergencyLamps) lamp.enabled = on;
        for (int i = 0; i < emergencyLenses.Length; i++)
        {
            if (emergencyLenses[i] == null) continue;
            emergencyLenses[i].GetPropertyBlock(block);
            block.SetColor(EmissionId, on ? new Color(1f, 0.08f, 0.04f) * 2f : new Color(0.15f, 0.01f, 0.01f));
            emergencyLenses[i].SetPropertyBlock(block);
        }
        if (!on)
        {
            if (burstJet != null) burstJet.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (burstBubbles != null) burstBubbles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (ceilingDrips != null) ceilingDrips.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (siren != null) { siren.Stop(); siren.volume = 0f; }
            if (burstRush != null) { burstRush.Stop(); burstRush.volume = 0f; }
        }
    }

    private void SetLens(float k)
    {
        for (int i = 0; i < floodlightLenses.Length; i++)
        {
            if (floodlightLenses[i] == null) continue;
            floodlightLenses[i].GetPropertyBlock(block);
            block.SetColor(EmissionId, lensBase[i] * Mathf.Clamp01(k));
            floodlightLenses[i].SetPropertyBlock(block);
        }
    }
}
