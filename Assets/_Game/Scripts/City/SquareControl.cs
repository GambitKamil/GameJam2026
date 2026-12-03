using System.Collections;
using UnityEngine;

// The square, held by the System: floodlight towers sweep it, cameras on poles turn their heads, an
// electronic gate closes the far side, and the giant screen preaches over all of it. In a technical booth
// by the entrance a control panel shares a limited supply between three channels — LIGHTS, CAMERAS, GATES —
// four cells of power, each channel 0..3 (a tap on its lever adds a cell; past 3, or when no cell is free,
// it drops back to 0 and frees its cells). It starts at LIGHTS 2, CAMERAS 2, GATES 0 — all four in use.
//   LIGHTS 0: the towers and the square's lamps go dark (1: dim and slow, 2-3: full sweep).
//   CAMERAS 0: the system flags a camera fault and reboots them at full power after a few seconds;
//           1: the cameras stop and park looking at the ground away from the path; 2-3: they sweep.
//   GATES 3: the gate slides open (any less: it stays shut).
// Only darkness, parked cameras and an open gate let him across: 0 / 1 / 3. The giant screen flickers
// whenever the supply is shifted. Crossing the gate the system notices: red alert, alarm, the chase begins.
public sealed class SquareControl : MonoBehaviour, ICityRestore
{
    [SerializeField] private SideViewPlayer hero;
    [SerializeField] private CityDetection detection;
    [Header("Panel")]
    [SerializeField] private Transform[] levers = new Transform[3];        // lights, cameras, gates
    [SerializeField] private Renderer[] channelCells = new Renderer[9];    // 3 cells per channel
    [SerializeField] private Renderer[] supplyCells = new Renderer[4];
    [SerializeField, Min(1)] private int supply = 4;
    [Header("Square")]
    [SerializeField] private Searchlight[] towers = new Searchlight[0];
    [SerializeField] private Transform[] towerSweepCentres = new Transform[0];
    [SerializeField] private Searchlight[] cameras = new Searchlight[0];
    [SerializeField] private LampFlicker[] lamps = new LampFlicker[0];
    [SerializeField] private Transform gate;
    [SerializeField] private Collider gateBlocker;
    [SerializeField] private float gateOpenOffset = 6f;
    [SerializeField] private SystemScreen screen;
    [SerializeField] private AudioSource alarm;
    [SerializeField] private AudioSource gateMotor;
    [SerializeField] private Vector2 watchedX = new Vector2(216f, 251f);
    [SerializeField] private float alertX = 252.5f;
    [SerializeField, Min(0.1f)] private float fillRate = 1.2f;

    public int[] Levels { get; } = { 2, 2, 0 };
    public bool Alerted { get; private set; }
    public event System.Action AlertRaised;

    private float faultAt = -1f;
    private float gateOpen;
    private Vector3 gateRest;
    private MaterialPropertyBlock block;
    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    private CapsuleCollider heroCapsule;

    private int Used => Levels[0] + Levels[1] + Levels[2];

    private void Start()
    {
        block = new MaterialPropertyBlock();
        heroCapsule = hero.GetComponent<CapsuleCollider>();
        if (gate != null) gateRest = gate.position;
        if (alarm != null && alarm.clip == null) alarm.clip = PrisonSfx.Load("FacilityFailureAlarm");
        if (gateMotor != null && gateMotor.clip == null) gateMotor.clip = PrisonSfx.Load("GateLift");
        if (screen != null) screen.SetMode(SystemScreen.Mode.Propaganda);
        Apply(false);
    }

    public void RestoreTo(int checkpoint)
    {
        if (checkpoint < 6) return;
        // Back at the chase: the square already knows.
        Levels[0] = 0; Levels[1] = 1; Levels[2] = 3;
        gateOpen = 1f;
        Alerted = true;
        StartCoroutine(AlertLater());
    }

    private IEnumerator AlertLater()
    {
        yield return null;
        Apply(false);
        if (screen != null) screen.SetMode(SystemScreen.Mode.Alert);
        if (alarm != null) { alarm.loop = true; alarm.Play(); }
    }

    private void Update()
    {
        Vector3 h = hero.transform.position;
        if (!Alerted && hero.enabled)
        {
            for (int i = 0; i < levers.Length; i++)
            {
                if (levers[i] == null) continue;
                if (Mathf.Abs(levers[i].position.x - h.x) < 1.4f && Mathf.Abs(levers[i].position.y - h.y) < 1.6f) GameInput.OfferUse(levers[i]);
                if (CityUse.Pressed(levers[i], levers, h, 1.4f)) Step(i);
            }
        }
        // Camera fault: the system reboots them at full power.
        if (faultAt > 0f && Time.time > faultAt)
        {
            faultAt = -1f;
            if (Levels[1] == 0 && !Alerted)
            {
                int free = supply - Used;
                Levels[1] = Mathf.Min(2, free + Levels[1]);
                if (Levels[1] == 0)
                {
                    // Not enough supply: it takes it from the gates.
                    Levels[2] = Mathf.Max(0, Levels[2] - 2);
                    Levels[1] = 2;
                }
                if (screen != null) screen.Flicker = 1f;
                PlayAlarmBlip();
                Apply(true);
            }
        }
        Animate();
        if (!Alerted) Watch(h);
        if (!Alerted && h.x > alertX) StartCoroutine(Alert());
        if (screen != null) screen.Flicker = Mathf.MoveTowards(screen.Flicker, 0.05f, Time.deltaTime * 0.8f);
    }

    private void Step(int channel)
    {
        // A tap adds a cell; past 3, or with no free cell left, the lever drops back to 0 and frees its cells.
        int next = Levels[channel] + 1;
        bool drop = next > 3 || Used + 1 > supply;
        if (drop) next = 0;
        if (next == Levels[channel]) return;
        Levels[channel] = next;
        AudioSource.PlayClipAtPoint(PrisonSfx.Load(drop ? "GateLift" : "GateLower"), levers[channel].position, drop ? 0.35f : 0.5f);
        Haptics.Play(drop ? Haptics.Strength.Soft : Haptics.Strength.Light);
        if (drop) StartCoroutine(Bounce(levers[channel]));
        if (screen != null) screen.Flicker = 0.9f;
        if (channel == 1 && next == 0) faultAt = Time.time + 3.5f;
        Apply(true);
    }

    private IEnumerator Bounce(Transform t)
    {
        Quaternion r = t.localRotation;
        for (float k = 0f; k < 0.25f; k += Time.deltaTime)
        {
            t.localRotation = r * Quaternion.Euler(Mathf.Sin(k / 0.25f * Mathf.PI) * 15f, 0f, 0f);
            yield return null;
        }
        t.localRotation = r;
    }

    private void Apply(bool changed)
    {
        for (int c = 0; c < 3; c++)
        {
            if (levers[c] != null) levers[c].localRotation = Quaternion.Euler(-40f + Levels[c] * 26f, 0f, 0f);
            for (int i = 0; i < 3; i++)
            {
                Renderer r = channelCells.Length > c * 3 + i ? channelCells[c * 3 + i] : null;
                Lamp(r, i < Levels[c] ? new Color(1.6f, 1.15f, 0.35f) : new Color(0.05f, 0.04f, 0.02f));
            }
        }
        int free = supply - Used;
        for (int i = 0; i < supplyCells.Length; i++)
            Lamp(supplyCells[i], i < free ? new Color(0.3f, 1.5f, 0.6f) : new Color(0.03f, 0.05f, 0.03f));
        bool lights = Levels[0] > 0 || Alerted;
        foreach (Searchlight t in towers) if (t != null) t.SetOn(lights);
        foreach (LampFlicker l in lamps) if (l != null) l.Powered = lights;
        foreach (Searchlight c in cameras) if (c != null) c.SetOn(Levels[1] > 0 || Alerted);
        if (gateMotor != null && changed && ((Levels[2] >= 3) != (gateOpen > 0.5f))) gateMotor.Play();
    }

    private void Animate()
    {
        float t = Time.time;
        float towerSpeed = Alerted ? 1.6f : Levels[0] >= 2 ? 1f : 0.45f;
        for (int i = 0; i < towers.Length; i++)
        {
            if (towers[i] == null) continue;
            Vector3 c = i < towerSweepCentres.Length && towerSweepCentres[i] != null ? towerSweepCentres[i].position : towers[i].transform.position;
            float s = Mathf.Sin(t * 0.45f * towerSpeed + i * 2.1f);
            if (Alerted)
                towers[i].AimAt(hero.transform.position + Vector3.up * 0.5f + new Vector3(Mathf.Sin(t * 1.3f + i) * 1.5f, 0f, 0f), 0.8f);
            else
                towers[i].AimAt(c + new Vector3(s * 9f, 0f, Mathf.Cos(t * 0.3f + i) * 2f), towerSpeed);
        }
        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] == null) continue;
            Vector3 basePos = cameras[i].transform.position;
            if (Levels[1] == 1 && !Alerted)
                cameras[i].AimAt(basePos + new Vector3(0f, -6f, 4f), 0.6f);              // parked: down and away
            else
                cameras[i].AimAt(new Vector3(basePos.x + Mathf.Sin(t * 0.6f + i * 1.7f) * 5f, 0.3f, 0.2f), 0.7f);
        }
        float wantOpen = Levels[2] >= 3 || Alerted && gateOpen > 0.5f ? 1f : 0f;
        gateOpen = Mathf.MoveTowards(gateOpen, wantOpen, Time.deltaTime * 0.3f);
        if (gate != null) gate.position = gateRest + Vector3.forward * (Mathf.SmoothStep(0f, 1f, gateOpen) * gateOpenOffset);
        if (gateBlocker != null) gateBlocker.enabled = gateOpen < 0.85f;
        if (gateMotor != null && Mathf.Approximately(gateOpen, wantOpen) && gateMotor.isPlaying) gateMotor.Stop();
    }

    private void Watch(Vector3 h)
    {
        if (h.x < watchedX.x || h.x > watchedX.y) return;
        Vector3 feet = h + Vector3.down * 0.9f;
        bool crouch = hero.Crouching;
        float worst = 0f;
        foreach (Searchlight t in towers) if (t != null && t.On) worst = Mathf.Max(worst, t.Exposure(feet, crouch));
        foreach (Searchlight c in cameras) if (c != null && c.On && Levels[1] != 1) worst = Mathf.Max(worst, c.Exposure(feet, crouch));
        if (worst > 0f) detection.Report(fillRate * (0.45f + 0.55f * worst));
    }

    private void PlayAlarmBlip()
    {
        if (alarm != null && alarm.clip != null) alarm.PlayOneShot(alarm.clip, 0.35f);
    }

    private IEnumerator Alert()
    {
        Alerted = true;
        CityCheckpoints.Reach(6);
        if (screen != null) screen.SetMode(SystemScreen.Mode.Alert);
        if (alarm != null) { alarm.loop = true; alarm.Play(); }
        Haptics.Play(Haptics.Strength.Heavy);
        if (CityCamera.Instance != null) CityCamera.Instance.Punch(0.03f, 0.4f);
        Apply(true);
        AlertRaised?.Invoke();
        yield break;
    }

    private void Lamp(Renderer r, Color c)
    {
        if (r == null) return;
        block.SetColor(Emission, c);
        r.SetPropertyBlock(block);
    }
}
