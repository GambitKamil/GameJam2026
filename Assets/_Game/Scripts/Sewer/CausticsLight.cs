using System.Collections;
using UnityEngine;

// Moving caustics: a spot light with a procedurally generated, animated cookie. Frames are generated
// a few per frame at start (no texture assets), then played back and forth.
[RequireComponent(typeof(Light))]
public sealed class CausticsLight : MonoBehaviour
{
    [SerializeField, Range(32, 256)] private int resolution = 128;
    [SerializeField, Range(4, 32)] private int frames = 16;
    [SerializeField, Min(1f)] private float framesPerSecond = 10f;
    [SerializeField, Min(0.5f)] private float scale = 3f;
    [SerializeField] private float seed;
    [Tooltip("Shorten the range so the light never reaches past this Y (keeps it under the floor above).")]
    [SerializeField] private bool limitRange;
    [SerializeField] private float stopAtY = -0.4f;

    private Light lamp;
    private Texture2D[] cookies;
    private int ready;

    private void Awake()
    {
        lamp = GetComponent<Light>();
        cookies = new Texture2D[frames];
    }

    private IEnumerator Start()
    {
        for (int f = 0; f < frames; f++)
        {
            cookies[f] = Generate(f / (float)frames * Mathf.PI * 2f);
            ready = f + 1;
            if (f == 0) lamp.cookie = cookies[0];
            yield return null;
        }
    }

    private void Update()
    {
        if (limitRange) lamp.range = Mathf.Max(0.3f, Mathf.Abs(stopAtY - transform.position.y) + 0.2f);
        if (ready < frames) return;
        int cycle = frames * 2 - 2;
        int i = Mathf.FloorToInt(Time.time * framesPerSecond) % cycle;
        if (i >= frames) i = cycle - i;
        lamp.cookie = cookies[i];
    }

    private void OnDestroy()
    {
        if (cookies == null) return;
        foreach (Texture2D t in cookies) if (t != null) Destroy(t);
    }

    // Classic iterated-turbulence caustic web, faded to black at the cookie edge.
    private Texture2D Generate(float time)
    {
        var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "Caustics cookie",
        };
        var pixels = new Color32[resolution * resolution];
        for (int y = 0; y < resolution; y++)
        for (int x = 0; x < resolution; x++)
        {
            float u = (x + 0.5f) / resolution, v = (y + 0.5f) / resolution;
            float px = u * scale * 6.28318f - 250f + seed, py = v * scale * 6.28318f - 250f + seed * 0.7f;
            float ix = px, iy = py, c = 1f;
            const float inten = 0.005f;
            for (int n = 0; n < 4; n++)
            {
                float t = time * (1f - 3.5f / (n + 1));
                float nx = px + Mathf.Cos(t - ix) + Mathf.Sin(t + iy);
                float ny = py + Mathf.Sin(t - iy) + Mathf.Cos(t + ix);
                ix = nx; iy = ny;
                float a = px / (Mathf.Sin(ix + t) / inten), b = py / (Mathf.Cos(iy + t) / inten);
                c += 1f / Mathf.Sqrt(a * a + b * b);
            }
            c /= 4f;
            c = 1.17f - Mathf.Pow(c, 1.4f);
            float value = Mathf.Clamp01(Mathf.Pow(Mathf.Abs(c), 8f));
            float du = u * 2f - 1f, dv = v * 2f - 1f;
            float edge = 1f - Mathf.SmoothStep(0.6f, 1f, Mathf.Sqrt(du * du + dv * dv));
            value = Mathf.Clamp01((0.18f + value * 0.95f) * edge);
            byte b8 = (byte)(value * 255f);
            pixels[y * resolution + x] = new Color32(b8, b8, b8, b8);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
