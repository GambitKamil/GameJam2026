using UnityEngine;

// The level's sound space: a quiet music bed under the ambience and a room reverb that follows the
// listener (the gameplay camera). Volumes follow the player's music setting; the bed ducks while paused.
public sealed class LevelSoundscape : MonoBehaviour
{
    [SerializeField] private AudioClip music;
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.22f;
    [SerializeField, Min(0f)] private float fadeInSeconds = 6f;
    [SerializeField, Min(0f)] private float startDelay = 1.5f;

    [Header("Room")]
    [SerializeField] private bool reverb = true;
    [SerializeField] private AudioReverbPreset reverbPreset = AudioReverbPreset.StoneCorridor;

    private AudioSource bed;
    private float fade;
    private float startAt;

    private void Start()
    {
        startAt = Time.time + startDelay;
        if (music != null)
        {
            bed = gameObject.AddComponent<AudioSource>();
            bed.clip = music;
            bed.loop = true;
            bed.playOnAwake = false;
            bed.spatialBlend = 0f;
            bed.reverbZoneMix = 0f;
            bed.priority = 0;
            bed.volume = 0f;
        }

        AudioListener listener = FindFirstObjectByType<AudioListener>();
        if (reverb && listener != null)
        {
            var room = new GameObject("Room reverb");
            room.transform.SetParent(listener.transform, false);
            var zone = room.AddComponent<AudioReverbZone>();
            zone.reverbPreset = reverbPreset;
            zone.minDistance = 500f;
            zone.maxDistance = 600f;
        }
    }

    private void Update()
    {
        if (bed == null || Time.time < startAt)
            return;
        if (!bed.isPlaying)
            bed.Play();

        AudioManager settings = AudioManager.Instance;
        float gain = settings == null ? 1f : settings.IsMuted ? 0f : settings.MusicVolume;
        bool paused = GameManager.Instance != null && GameManager.Instance.State == GameState.Paused;
        float target = paused ? 0.35f : 1f;
        float rate = fadeInSeconds > 0f ? Time.unscaledDeltaTime / fadeInSeconds : 1f;
        fade = Mathf.MoveTowards(fade, target, paused ? rate * 4f : rate);
        bed.volume = musicVolume * gain * fade;
    }
}
