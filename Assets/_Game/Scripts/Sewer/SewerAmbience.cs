using UnityEngine;

// Sewer sound bed: a low drone, still water lapping and random drips, only heard below the laundry floor.
public sealed class SewerAmbience : MonoBehaviour
{
    [SerializeField] private AudioSource drone;
    [SerializeField] private AudioSource water;
    [SerializeField] private AudioSource drips;
    [SerializeField] private AudioSource underwaterHum;
    [SerializeField] private UnderwaterEffectsController effects;
    [SerializeField, Range(0f, 1f)] private float droneVolume = 0.22f;
    [SerializeField, Range(0f, 1f)] private float waterVolume = 0.32f;
    [SerializeField, Range(0f, 1f)] private float dripVolume = 0.32f;
    [SerializeField] private Vector2 dripInterval = new Vector2(0.8f, 3.2f);

    private float mix;
    private float next;

    private void Awake()
    {
        VentilationAudio.Fill(drone, VentilationAudio.Cue.SewerDrone);
        VentilationAudio.Fill(water, VentilationAudio.Cue.Lapping);
        VentilationAudio.Fill(drips, VentilationAudio.Cue.Drip);
        VentilationAudio.Fill(underwaterHum, VentilationAudio.Cue.Bubbles);
        foreach (AudioSource s in new[] { drone, water, underwaterHum })
        {
            if (s == null || s.clip == null) continue;
            s.loop = true;
            s.volume = 0f;
            s.Play();
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        mix = Mathf.MoveTowards(mix, SewerKeys.HeroInSewer ? 1f : 0f, dt * 0.7f);
        float master = AudioManager.Instance != null ? AudioManager.Instance.SfxVolume : 1f;
        bool muted = AudioManager.Instance != null && AudioManager.Instance.IsMuted;
        float under = effects != null ? effects.Underwater : 0f;
        if (drone != null) { drone.mute = muted; drone.volume = droneVolume * mix * master; }
        if (water != null) { water.mute = muted; water.volume = waterVolume * mix * (1f - under * 0.5f) * master; }
        if (underwaterHum != null) { underwaterHum.mute = muted; underwaterHum.volume = 0.28f * under * master; }
        if (drips == null || drips.clip == null || Time.time < next) return;
        next = Time.time + Random.Range(dripInterval.x, dripInterval.y);
        drips.mute = muted;
        drips.pitch = Random.Range(0.8f, 1.35f);
        drips.panStereo = Random.Range(-0.7f, 0.7f);
        drips.PlayOneShot(drips.clip, dripVolume * mix * master * Random.Range(0.5f, 1f));
    }
}
