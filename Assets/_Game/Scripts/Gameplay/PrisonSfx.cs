using System;
using UnityEngine;

[AddComponentMenu("")]
internal sealed class PrisonSfx : MonoBehaviour
{
    private const string Folder = "PrisonSfx/";
    private AudioSource source;
    private AudioManager audioSettings;
    private GameManager game;
    private float baseVolume;
    private float level = 1f;

    internal static AudioClip Load(string name) => Resources.Load<AudioClip>(Folder + name);

    internal static AudioClip[] LoadSteps(bool guard) => LoadAll(guard ? "GuardSteps" : "HeroSteps");

    internal static AudioClip[] LoadAll(string subfolder)
    {
        AudioClip[] clips = Resources.LoadAll<AudioClip>(Folder + subfolder);
        Array.Sort(clips, (a, b) => string.CompareOrdinal(a.name, b.name));
        return clips;
    }

    internal static PrisonSfx Bind(AudioSource source, float? baseVolume = null)
    {
        var emitter = source.gameObject.AddComponent<PrisonSfx>();
        emitter.source = source;
        emitter.baseVolume = baseVolume ?? source.volume;
        return emitter;
    }

    internal static PrisonSfx Create(Transform owner, string name, float range = 0f)
    {
        var sound = new GameObject(name);
        sound.transform.SetParent(owner, false);
        var source = sound.AddComponent<AudioSource>();
        source.playOnAwake = false;
        if (range > 0f)
        {
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 4f;
            source.maxDistance = range;
            source.dopplerLevel = 0f;
        }

        return Bind(source);
    }

    internal void Play(AudioClip clip, float volume)
    {
        if (clip != null)
            source.PlayOneShot(clip, volume);
    }

    internal void PlayNext(AudioClip[] steps, ref int next, float volume)
    {
        if (steps.Length == 0)
            return;

        Play(steps[next], volume);
        next = (next + 1) % steps.Length;
    }

    // Footsteps: a random variant (never the same twice in a row) at a slightly different pitch each time.
    internal void PlayStep(AudioClip[] steps, ref int last, float volume)
    {
        if (steps.Length == 0)
            return;
        int pick = steps.Length == 1 ? 0 : (last + UnityEngine.Random.Range(1, steps.Length)) % steps.Length;
        last = pick;
        source.pitch = UnityEngine.Random.Range(0.92f, 1.07f);
        Play(steps[pick], volume * UnityEngine.Random.Range(0.85f, 1f));
    }

    internal void PlayLoop(AudioClip clip, float volume)
    {
        if (clip == null)
            return;

        SetLevel(volume);
        source.clip = clip;
        source.loop = true;
        source.Play();
    }

    internal void SetLevel(float volume)
    {
        level = volume;
        ApplyVolume();
    }

    internal void SetPitch(float pitch) => source.pitch = pitch;
    internal void Stop() => source.Stop();

    private void Start()
    {
        audioSettings = AudioManager.Instance;
        if (audioSettings != null)
        {
            audioSettings.SfxVolumeChanged += OnVolumeChanged;
            audioSettings.MutedChanged += OnMuteChanged;
        }

        game = GameManager.Instance;
        if (game != null)
            game.StateChanged += OnGameStateChanged;

        ApplyVolume();
    }

    private void ApplyVolume()
    {
        float gain = audioSettings == null ? 1f : audioSettings.IsMuted ? 0f : audioSettings.SfxVolume;
        source.volume = baseVolume * level * gain;
    }

    private void OnVolumeChanged(float _) => ApplyVolume();
    private void OnMuteChanged(bool _) => ApplyVolume();

    private void OnGameStateChanged(GameState state)
    {
        if (state == GameState.Paused)
            source.Pause();
        else
            source.UnPause();
    }

    private void OnDestroy()
    {
        if (audioSettings != null)
        {
            audioSettings.SfxVolumeChanged -= OnVolumeChanged;
            audioSettings.MutedChanged -= OnMuteChanged;
        }

        if (game != null)
            game.StateChanged -= OnGameStateChanged;
    }
}
