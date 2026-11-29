using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

[AddComponentMenu("")]
internal sealed class MenuMedia : MonoBehaviour
{
    private VideoPlayer video;
    private RawImage picture;
    private AudioManager audioSettings;
    private AudioSource musicSource;
    private AudioSource videoSound;
    private AudioSource uiSound;
    private AudioClip hoverClip;
    private AudioClip confirmClip;
    private bool showing;

    internal static MenuMedia Attach(Transform host, VideoPlayer video, RawImage picture)
    {
        var media = host.gameObject.AddComponent<MenuMedia>();
        media.Initialize(video, picture);
        return media;
    }

    private void Initialize(VideoPlayer player, RawImage image)
    {
        video = player;
        picture = image;
        video.isLooping = true;
        video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        video.frameReady += ShowVideoFrame;

        musicSource = CreateSource("Menu music");
        musicSource.clip = Resources.Load<AudioClip>("PauseMenu/TensionMusic");
        musicSource.loop = true;
        videoSound = CreateSource("Menu video sound");
        uiSound = CreateSource("Menu UI");
        hoverClip = Resources.Load<AudioClip>("PauseMenu/Hover");
        confirmClip = Resources.Load<AudioClip>("PauseMenu/Confirm");

        audioSettings = AudioManager.Instance;
        if (audioSettings != null)
        {
            audioSettings.MusicVolumeChanged += OnVolumeChanged;
            audioSettings.SfxVolumeChanged += OnVolumeChanged;
            audioSettings.MutedChanged += OnMuteChanged;
        }
        ApplyAudioLevels();
    }

    private AudioSource CreateSource(string label)
    {
        var host = new GameObject(label);
        host.transform.SetParent(transform, false);
        var source = host.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.ignoreListenerPause = true;
        return source;
    }

    internal void BindButton(Button button, UnityAction action)
    {
        button.onClick.AddListener(() =>
        {
            if (confirmClip != null)
                uiSound.PlayOneShot(confirmClip);
            action();
        });

        var hover = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        hover.callback.AddListener(_ =>
        {
            if (button.IsInteractable() && hoverClip != null)
                uiSound.PlayOneShot(hoverClip);
        });
        button.gameObject.AddComponent<EventTrigger>().triggers.Add(hover);
    }

    internal void Show()
    {
        if (showing)
            return;

        showing = true;
        if (video.clip != null)
        {
            if (video.clip.audioTrackCount > 0)
            {
                video.audioOutputMode = VideoAudioOutputMode.AudioSource;
                video.controlledAudioTrackCount = 1;
                video.EnableAudioTrack(0, true);
                video.SetTargetAudioSource(0, videoSound);
            }

            video.sendFrameReadyEvents = true;
            video.Play();
        }

        if (musicSource.clip != null)
            musicSource.Play();
    }

    internal void Hide()
    {
        if (!showing)
            return;

        showing = false;
        video.sendFrameReadyEvents = false;
        video.Stop();
        videoSound.Stop();
        musicSource.Stop();
        picture.texture = null;
        picture.enabled = false;
    }

    private void ShowVideoFrame(VideoPlayer player, long frame)
    {
        if (!showing)
            return;

        picture.texture = player.texture;
        picture.enabled = picture.texture != null;
        player.sendFrameReadyEvents = !picture.enabled;
    }

    private void OnVolumeChanged(float _) => ApplyAudioLevels();
    private void OnMuteChanged(bool _) => ApplyAudioLevels();

    private void ApplyAudioLevels()
    {
        float gain = audioSettings != null && audioSettings.IsMuted ? 0f : 1f;
        musicSource.volume = 0.55f * gain * (audioSettings != null ? audioSettings.MusicVolume : 1f);
        float effectsGain = gain * (audioSettings != null ? audioSettings.SfxVolume : 1f);
        uiSound.volume = effectsGain;
        videoSound.volume = 0.92f * effectsGain;
    }

    private void OnDestroy()
    {
        if (video != null)
            video.frameReady -= ShowVideoFrame;

        if (audioSettings != null)
        {
            audioSettings.MusicVolumeChanged -= OnVolumeChanged;
            audioSettings.SfxVolumeChanged -= OnVolumeChanged;
            audioSettings.MutedChanged -= OnMuteChanged;
        }
    }
}
