using UnityEngine;

// Living light: a gas burner's restless glow or a tired fluorescent tube that now and then dips.
// Brightness and the amount of flicker are set in the Inspector.
public sealed class LightFlicker : MonoBehaviour
{
    public enum Kind { GasFlame, TiredTube }

    [SerializeField] private Light target;
    [SerializeField] private Kind kind = Kind.GasFlame;
    [SerializeField, Min(0f)] private float brightness = 1f;
    [Tooltip("0 = steady, 1 = strong flicker.")]
    [SerializeField, Range(0f, 1f)] private float flicker = 0.35f;
    [Tooltip("Emissive parts that glow with the light (flame rings, tube glass).")]
    [SerializeField] private Renderer[] glows;
    [SerializeField] private Color glowColor = new Color(1f, 0.5f, 0.18f);
    [SerializeField, Min(0f)] private float glowStrength = 2.5f;

    private float baseIntensity;
    private float seed;
    private float dipUntil;
    private float nextDip;
    private MaterialPropertyBlock block;

    private void Awake()
    {
        if (target == null) target = GetComponent<Light>();
        baseIntensity = target != null ? target.intensity : 1f;
        seed = Random.value * 50f;
        block = new MaterialPropertyBlock();
        nextDip = Time.time + Random.Range(3f, 9f);
    }

    private void Update()
    {
        float level;
        if (kind == Kind.GasFlame)
        {
            float n = Mathf.PerlinNoise(Time.time * 7f, seed) * 0.7f + Mathf.PerlinNoise(Time.time * 19f, seed + 3f) * 0.3f;
            level = 1f - flicker * 0.5f + (n - 0.5f) * flicker;
        }
        else
        {
            // Steady hum with a rare short dip (soft, never a strobe).
            if (Time.time >= nextDip)
            {
                dipUntil = Time.time + Random.Range(0.08f, 0.35f);
                nextDip = Time.time + Random.Range(4f, 11f);
            }
            level = Time.time < dipUntil ? Mathf.Lerp(1f, 0.35f, flicker) : 1f - flicker * 0.05f * Mathf.PerlinNoise(Time.time * 30f, seed);
        }

        if (target != null) target.intensity = baseIntensity * brightness * level;
        if (glows != null && glows.Length > 0)
        {
            block.Clear();
            block.SetColor("_EmissionColor", glowColor * glowStrength * level * brightness);
            foreach (Renderer r in glows)
                if (r != null) r.SetPropertyBlock(block);
        }
    }
}
