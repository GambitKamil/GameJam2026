using UnityEngine;
using UnityEngine.SceneManagement;

// Some level emitters animate their own volume (distance, motor load, siren ramps).
// Scale their signal without overwriting the envelope or applying PrisonSfx gain twice.
[DisallowMultipleComponent, AddComponentMenu("")]
internal sealed class SceneEffectGain : MonoBehaviour
{
    private volatile float target;
    private float current;
    private AudioManager settings;
    private AudioSource source;
    private bool originallyMuted;

    internal static void Bind(Scene scene, AudioManager settings)
    {
        if (scene.name != GameManager.KitchenScene && scene.name != GameManager.KitchenVentilationScene)
            return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>(true))
            {
                if (source.ignoreListenerPause || source.outputAudioMixerGroup != null ||
                    source.GetComponent<PrisonSfx>() || source.GetComponent<LevelSoundscape>() ||
                    source.GetComponent<SceneEffectGain>())
                    continue;

                if (scene.name == GameManager.KitchenScene && !IsLocalEffect(source))
                    continue;

                var filter = source.gameObject.AddComponent<SceneEffectGain>();
                filter.settings = settings;
                filter.source = source;
                filter.originallyMuted = source.mute;
                if (filter.isActiveAndEnabled)
                    filter.Connect();
            }
        }
    }

    private static bool IsLocalEffect(AudioSource source)
    {
        // The freezer, sewer bed and flood sequence already apply the user's settings.
        // The machines' motors are siblings of the drum controllers in the laundry.
        Transform parent = source.transform.parent;
        return source.GetComponentInParent<AmbientAudioZone>(true) ||
               source.GetComponentInParent<LaundryExitDoor>(true) ||
               source.GetComponentInParent<WaterInletValve>(true) ||
               source.GetComponentInParent<DrainControlLever>(true) ||
               source.GetComponentInParent<BreakableFloorController>(true) ||
               source.GetComponentInParent<LadderClimbController>(true) ||
               source.GetComponentInParent<WaterController>(true) ||
               (parent != null && source.loop && parent.GetComponentInChildren<WasherRunner>(true));
    }

    private void OnEnable()
    {
        if (settings != null)
            Connect();
    }

    private void Connect()
    {
        settings.SfxVolumeChanged += SetGain;
        settings.MutedChanged += SetMuted;
        SetGain(settings.SfxVolume);
    }

    private void SetMuted(bool _) => SetGain(settings.SfxVolume);

    private void SetGain(float gain)
    {
        target = gain;
        // Silence the source's reverb send too, including loops already playing at bind time.
        if (source != null)
            source.mute = originallyMuted || settings.IsMuted || gain <= 0f;
    }

    private void OnDisable()
    {
        if (settings != null)
        {
            settings.SfxVolumeChanged -= SetGain;
            settings.MutedChanged -= SetMuted;
        }
        if (source != null)
            source.mute = originallyMuted;
    }

    // Audio thread. Ramp once per buffer, keeping all channels at the same gain.
    private void OnAudioFilterRead(float[] data, int channels)
    {
        float end = target;
        if (end == 1f && current == 1f)
            return;

        float increment = (end - current) * channels / data.Length;
        for (int i = 0; i < data.Length; i += channels)
        {
            current += increment;
            for (int c = 0; c < channels; c++)
                data[i + c] *= current;
        }
        current = end;
    }
}
