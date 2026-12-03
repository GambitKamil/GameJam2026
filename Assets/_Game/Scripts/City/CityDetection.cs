using System;
using UnityEngine;

// One detection meter for the whole city, whatever is watching (truck searchlight, guards' torches,
// cameras). Each watcher reports how strongly it sees the hero this frame; the strongest report fills the
// ring over his head. Out of sight, the ring holds for a beat and then drains, so slipping back into cover
// in time always saves him. Full ring: the watcher gets its moment (light locks on, a stinger), then
// GAME OVER with Retry to the last checkpoint.
public sealed class CityDetection : MonoBehaviour
{
    [SerializeField] private DetectionMeter meter;
    [SerializeField] private DetectionVignette vignette;
    [SerializeField] private AudioSource riser;
    [SerializeField, Min(0.05f)] private float drainPerSecond = 0.3f;
    [SerializeField, Min(0f)] private float holdSeconds = 0.7f;
    [SerializeField, Min(0f)] private float caughtDelay = 0.9f;

    public static CityDetection Instance { get; private set; }
    public float Level { get; private set; }
    public bool Caught { get; private set; }
    public bool SeenNow => Time.time - lastSeen < 0.12f;
    public event Action Spotted;

    private float report;
    private float lastSeen = -10f;
    private float caughtAt;
    private int hapticStep;

    private void Awake()
    {
        Instance = this;
        if (riser != null && riser.clip == null) riser.clip = PrisonSfx.Load("DetectionRiser");
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // perSecond: how fast this watcher fills the ring right now (0 = cannot see him).
    public void Report(float perSecond)
    {
        if (perSecond > report) report = perSecond;
    }

    public void ResetLevel()
    {
        Level = 0f;
        report = 0f;
        hapticStep = 0;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (Caught)
        {
            if (Time.time - caughtAt > caughtDelay)
            {
                CityCheckpoints.Fail();
                enabled = false;
            }
            return;
        }
        if (report > 0f)
        {
            Level = Mathf.Min(1f, Level + report * dt);
            lastSeen = Time.time;
        }
        else if (Time.time - lastSeen > holdSeconds)
            Level = Mathf.Max(0f, Level - drainPerSecond * dt);
        report = 0f;

        if (meter != null) meter.Level = Level;
        if (vignette != null) vignette.Level = Level;
        if (riser != null)
        {
            if (Level > 0.02f && !riser.isPlaying) { riser.loop = true; riser.Play(); }
            riser.volume = Mathf.Lerp(riser.volume, Level * 0.55f, dt * 8f);
            riser.pitch = 0.85f + Level * 0.4f;
            if (Level <= 0.01f && riser.isPlaying && riser.volume < 0.02f) riser.Stop();
        }
        int step = Level > 0.66f ? 2 : Level > 0.33f ? 1 : 0;
        if (step > hapticStep) Haptics.Play(Haptics.Strength.Light);
        hapticStep = step;

        if (Level >= 1f)
        {
            Caught = true;
            caughtAt = Time.time;
            if (meter != null) meter.Spotted();
            Haptics.Play(Haptics.Strength.Rigid);
            Spotted?.Invoke();
        }
    }
}
