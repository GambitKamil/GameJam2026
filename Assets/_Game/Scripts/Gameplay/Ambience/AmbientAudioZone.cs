using UnityEngine;

// A positional ambience spot: one looping bed (boiling, sizzle, drum rumble, vent hum) plus optional
// random one-shots (pan clinks, water drips, drum thumps). Uses the project clip when one is set,
// otherwise a synthesised placeholder from VentilationAudio.
public sealed class AmbientAudioZone : MonoBehaviour
{
    [SerializeField] private AudioSource loop;
    [SerializeField] private VentilationAudio.Cue loopCue = VentilationAudio.Cue.SteamLoop;
    [SerializeField, Range(0f, 1f)] private float loopVolume = 0.2f;
    [SerializeField] private Vector2 loopPitch = new Vector2(0.95f, 1.05f);

    [Header("Occasional sounds")]
    [SerializeField] private AudioSource oneShots;
    [SerializeField] private VentilationAudio.Cue oneShotCue = VentilationAudio.Cue.Drip;
    [SerializeField] private bool useOneShots;
    [SerializeField] private Vector2 intervalSeconds = new Vector2(3f, 9f);
    [SerializeField, Range(0f, 1f)] private float oneShotVolume = 0.25f;
    [SerializeField] private Vector2 oneShotPitch = new Vector2(0.85f, 1.2f);

    [Header("Heard near the prisoner")]
    [Tooltip("Above 0: full volume while the prisoner is within this many metres (along X) of the zone.")]
    [SerializeField, Min(0f)] private float heroNear;
    [Tooltip("Silent beyond this distance. The listener sits on the far camera, so this is what localises the sound.")]
    [SerializeField, Min(0f)] private float heroFar;

    private float next;
    private Transform hero;

    public void SetHeroRange(float near, float far)
    {
        heroNear = near;
        heroFar = far;
    }

    private float Proximity()
    {
        if (heroFar <= 0f) return 1f;
        if (hero == null)
        {
            var player = FindFirstObjectByType<SideViewPlayer>();
            if (player == null) return 1f;
            hero = player.transform;
        }
        Vector3 d = hero.position - transform.position;
        float distance = new Vector2(d.x, d.y * 0.6f).magnitude;
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(heroNear, heroFar, distance));
    }

    private void Awake()
    {
        VentilationAudio.Fill(loop, loopCue);
        if (loop != null && loop.clip != null)
        {
            loop.loop = true;
            loop.volume = loopVolume;
            loop.pitch = Random.Range(loopPitch.x, loopPitch.y);
            loop.time = Random.Range(0f, loop.clip.length);
            loop.Play();
        }
        next = Time.time + Random.Range(intervalSeconds.x, intervalSeconds.y);
    }

    private void Update()
    {
        float near = Proximity();
        if (loop != null) loop.volume = loopVolume * near;
        if (!useOneShots || oneShots == null || Time.time < next) return;
        next = Time.time + Random.Range(intervalSeconds.x, intervalSeconds.y);
        oneShots.pitch = Random.Range(oneShotPitch.x, oneShotPitch.y);
        AudioClip clip = oneShots.clip != null ? oneShots.clip : VentilationAudio.Get(oneShotCue);
        if (near > 0.01f)
            oneShots.PlayOneShot(clip, oneShotVolume * near);
    }
}
