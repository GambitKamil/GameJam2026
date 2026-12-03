using UnityEngine;

// A tired lamp: mostly steady with a faint buzz in its brightness, now and then a stutter or a drop-out.
// Drives its Light, the emissive lens and any glow cards (cone, ground pool) together, so they never
// disagree. Dying = flickers constantly (the one broken lamp on a street).
public sealed class LampFlicker : MonoBehaviour
{
    [SerializeField] private Light lamp;
    [SerializeField] private Renderer[] glows = new Renderer[0];
    [SerializeField] private bool dying;
    [SerializeField, Range(0f, 1f)] private float stutterChance = 0.12f;
    [SerializeField] private AudioSource buzz;

    private float baseIntensity;
    private Color[] baseColors;
    private MaterialPropertyBlock block;
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private float level = 1f;
    private float nextEvent;
    private float outUntil;
    private bool powered = true;

    public bool Powered
    {
        get => powered;
        set => powered = value;
    }

    public void Configure(Light light, Renderer[] glowCards, bool isDying)
    {
        lamp = light;
        glows = glowCards;
        dying = isDying;
    }

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        if (lamp != null) baseIntensity = lamp.intensity;
        baseColors = new Color[glows.Length];
        for (int i = 0; i < glows.Length; i++)
            baseColors[i] = glows[i] != null && glows[i].sharedMaterial != null && glows[i].sharedMaterial.HasProperty(ColorId)
                ? glows[i].sharedMaterial.GetColor(ColorId) : Color.white;
        nextEvent = Time.time + Random.Range(2f, 9f);
    }

    private void Update()
    {
        float t = Time.time;
        float target;
        if (!powered) target = 0f;
        else if (t < outUntil) target = Random.value < 0.25f ? 0.6f : 0.05f;
        else
        {
            target = 1f - (Mathf.PerlinNoise(t * 7f, 0.3f) - 0.5f) * 0.08f;
            if (dying) target *= Mathf.PerlinNoise(t * 3.3f, 5.1f) > 0.45f ? 1f : Random.Range(0.05f, 0.4f);
            if (t > nextEvent)
            {
                nextEvent = t + Random.Range(3f, 12f);
                if (Random.value < stutterChance || dying) outUntil = t + Random.Range(0.08f, 0.5f);
            }
        }
        level = Mathf.MoveTowards(level, target, Time.deltaTime * (target < level ? 30f : 9f));
        if (lamp != null)
        {
            lamp.intensity = baseIntensity * level;
            lamp.enabled = level > 0.02f;
        }
        for (int i = 0; i < glows.Length; i++)
        {
            if (glows[i] == null) continue;
            block.SetColor(ColorId, baseColors[i] * level);
            glows[i].SetPropertyBlock(block);
        }
        if (buzz != null) buzz.volume = 0.12f * level;
    }
}
