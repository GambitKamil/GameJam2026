using UnityEngine;

// A small signal lamp in the background: blinks its colour (and an optional light) on a slow rhythm.
public sealed class SignalLamp : MonoBehaviour
{
    [SerializeField] private Renderer lamp;
    [SerializeField] private Light glow;
    [SerializeField, ColorUsage(false, true)] private Color on = new Color(2.4f, 0.35f, 0.25f);
    [SerializeField] private Color off = new Color(0.08f, 0.03f, 0.03f);
    [SerializeField] private float period = 2.4f;
    [SerializeField, Range(0.05f, 0.95f)] private float duty = 0.18f;

    private MaterialPropertyBlock block;
    private float glowIntensity;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        if (glow != null) glowIntensity = glow.intensity;
    }

    private void Update()
    {
        bool lit = Mathf.Repeat(Time.time, period) < period * duty;
        if (lamp != null)
        {
            block.SetColor("_Color", lit ? on : off);
            lamp.SetPropertyBlock(block);
        }
        if (glow != null) glow.intensity = lit ? glowIntensity : 0f;
    }
}
