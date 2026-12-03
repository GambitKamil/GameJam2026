using UnityEngine;

// Aviation lights, beacons and warning lamps: a slow blink of a glow card (and an optional light).
public sealed class Blinker : MonoBehaviour
{
    [SerializeField] private Renderer glow;
    [SerializeField] private Light lamp;
    [SerializeField, Min(0.1f)] private float period = 1.6f;
    [SerializeField, Range(0.05f, 0.95f)] private float duty = 0.35f;
    [SerializeField] private float phase;
    [SerializeField] private Color color = new Color(1f, 0.12f, 0.06f);

    private MaterialPropertyBlock block;
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private float lampIntensity;

    public void Configure(Renderer card, Light light, float seconds, float on, float offset, Color tint)
    {
        glow = card; lamp = light; period = seconds; duty = on; phase = offset; color = tint;
    }

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        if (lamp != null) lampIntensity = lamp.intensity;
        if (!enabled) OnDisable();
    }

    // Switched off (unpowered): dark until enabled again.
    private void OnDisable()
    {
        if (block == null) return;
        if (glow != null) { block.SetColor(ColorId, Color.black); glow.SetPropertyBlock(block); }
        if (lamp != null) lamp.enabled = false;
    }

    private void Update()
    {
        float t = Mathf.Repeat(Time.time / period + phase, 1f);
        float k = t < duty ? Mathf.Sin(t / duty * Mathf.PI) : 0f;
        if (glow != null)
        {
            block.SetColor(ColorId, color * k);
            glow.SetPropertyBlock(block);
        }
        if (lamp != null)
        {
            lamp.intensity = lampIntensity * k;
            lamp.enabled = k > 0.02f;
        }
    }
}
