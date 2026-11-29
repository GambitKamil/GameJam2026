using UnityEngine;

// The sewer's single body of water. Owns the level (and how fast it moves toward a target),
// moves the surface, the front cross-section, the mist and anything parented to "followers",
// publishes the level to the water shader and plays splashes and ripples.
public sealed class WaterController : MonoBehaviour
{
    [Header("Level")]
    [SerializeField] private float baseLevel = -7f;
    [SerializeField] private float maxLevel = -1.9f;
    [Tooltip("Room extent in X: the water only exists between these.")]
    [SerializeField] private Vector2 extentX = new Vector2(26.5f, 50.5f);
    [SerializeField] private float floorY = -15.5f;
    [SerializeField] private float ceilingY = -1.1f;

    [Header("Moving parts")]
    [Tooltip("Moved up and down with the level (surface, mist, surface debris).")]
    [SerializeField] private Transform[] followers;
    [Tooltip("Front cross-section quad: stretched from the floor up to the level.")]
    [SerializeField] private Transform frontVolume;

    [Header("Effects")]
    [SerializeField] private ParticleSystem splashDrops;
    [SerializeField] private ParticleSystem splashRing;
    [SerializeField] private ParticleSystem ripples;
    [SerializeField] private AudioSource splashSound;

    public float Level { get; private set; }
    public float BaseLevel => baseLevel;
    public float MaxLevel => maxLevel;
    public float CeilingY => ceilingY;
    public float FloorY => floorY;
    public float RiseSpeed { get; set; }
    public float TargetLevel { get; set; }

    private static readonly int LevelId = Shader.PropertyToID("_SewerWaterLevel");
    private float[] followerOffsets;

    private void Awake()
    {
        followerOffsets = new float[followers.Length];
        for (int i = 0; i < followers.Length; i++)
            followerOffsets[i] = followers[i] != null ? followers[i].position.y - baseLevel : 0f;
        SetLevel(baseLevel);
        TargetLevel = baseLevel;
        VentilationAudio.Fill(splashSound, VentilationAudio.Cue.Splash);
    }

    private void Update()
    {
        if (RiseSpeed > 0f && !Mathf.Approximately(Level, TargetLevel))
            SetLevel(Mathf.MoveTowards(Level, Mathf.Min(TargetLevel, maxLevel), RiseSpeed * Time.deltaTime));
    }

    public void SetLevel(float level)
    {
        Level = Mathf.Clamp(level, floorY, maxLevel);
        for (int i = 0; i < followers.Length; i++)
        {
            if (followers[i] == null) continue;
            Vector3 p = followers[i].position;
            p.y = Level + followerOffsets[i];
            followers[i].position = p;
        }
        if (frontVolume != null)
        {
            float height = Level - floorY;
            Vector3 p = frontVolume.position;
            p.y = floorY + height * 0.5f;
            frontVolume.position = p;
            Vector3 s = frontVolume.localScale;
            s.y = height;
            frontVolume.localScale = s;
        }
        Shader.SetGlobalFloat(LevelId, Level);
    }

    public bool Contains(Vector3 point) =>
        point.x > extentX.x && point.x < extentX.y && point.y < Level && point.y > floorY - 1f;

    public bool InRoom(Vector3 point) =>
        point.x > extentX.x - 0.5f && point.x < extentX.y + 0.5f && point.y < ceilingY + 0.3f && point.y > floorY - 1f;

    // Air left between the surface and the ceiling.
    public float Headroom => ceilingY - Level;

    public void Splash(Vector3 at, float strength)
    {
        at.y = Level + 0.02f;
        int drops = Mathf.RoundToInt(Mathf.Lerp(6f, 70f, strength));
        if (splashDrops != null)
        {
            splashDrops.transform.position = at;
            splashDrops.Emit(drops);
        }
        if (splashRing != null)
        {
            splashRing.transform.position = at;
            splashRing.Emit(Mathf.RoundToInt(Mathf.Lerp(8f, 40f, strength)));
        }
        Ripple(at, Mathf.Lerp(1, 4, strength));
        if (splashSound != null && splashSound.clip != null && strength > 0.15f)
        {
            splashSound.transform.position = at;
            splashSound.pitch = Mathf.Lerp(1.25f, 0.8f, strength);
            splashSound.PlayOneShot(splashSound.clip, Mathf.Lerp(0.2f, 1f, strength));
        }
    }

    public void Ripple(Vector3 at, float count = 1f)
    {
        if (ripples == null) return;
        at.y = Level + 0.015f;
        ripples.transform.position = at;
        ripples.Emit(Mathf.Max(1, Mathf.RoundToInt(count)));
    }
}
