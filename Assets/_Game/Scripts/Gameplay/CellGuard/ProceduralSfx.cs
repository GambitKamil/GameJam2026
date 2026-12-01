using UnityEngine;

// Small sounds the project has no recordings for, synthesised once at runtime (a few kilobytes each):
// heavy breathing after a struggle, a rustle of prison clothes, the creak of the bunk's steel frame.
// Filtered noise and resonators only, so they sit under the recorded effects without sounding synthetic.
public static class ProceduralSfx
{
    private const int Rate = 22050;
    private static AudioClip breath, rustle, creak, thud;

    public static AudioClip Breath => breath != null ? breath : breath = MakeBreath();
    public static AudioClip Rustle => rustle != null ? rustle : rustle = MakeRustle();
    public static AudioClip Creak => creak != null ? creak : creak = MakeCreak();
    public static AudioClip BodyThud => thud != null ? thud : thud = MakeThud();

    private static AudioClip MakeBreath()
    {
        // Three ragged breaths: a short sharp inhale, a longer, lower exhale.
        var random = new System.Random(7);
        float[] data = new float[(int)(Rate * 3.2f)];
        float lp = 0f, lp2 = 0f, hp = 0f;
        float[] starts = { 0.05f, 1.05f, 2.1f };
        float[] scale = { 1f, 0.82f, 0.62f };
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate;
            float env = 0f, cutoff = 0.12f;
            for (int b = 0; b < starts.Length; b++)
            {
                float k = t - starts[b];
                if (k >= 0f && k < 0.34f) { env = Mathf.Pow(Mathf.Sin(k / 0.34f * Mathf.PI), 2f) * 0.75f * scale[b]; cutoff = 0.16f; }
                else if (k >= 0.38f && k < 0.95f) { env = Mathf.Pow(Mathf.Sin((k - 0.38f) / 0.57f * Mathf.PI), 1.6f) * scale[b]; cutoff = 0.09f; }
            }
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            lp += cutoff * (noise - lp);
            lp2 += cutoff * (lp - lp2);
            hp = lp2 - (hp * 0.995f + lp2 * 0.005f);
            data[i] = lp2 * env * 2.6f;
        }
        return Clip("Heavy breathing", data);
    }

    private static AudioClip MakeRustle()
    {
        var random = new System.Random(11);
        float[] data = new float[(int)(Rate * 0.55f)];
        float lp = 0f, grain = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate;
            float env = Mathf.Sin(Mathf.Clamp01(t / 0.55f) * Mathf.PI);
            if (random.NextDouble() < 0.004) grain = (float)random.NextDouble();
            grain *= 0.9993f;
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            lp += 0.35f * (noise - lp);
            float high = noise - lp;
            data[i] = high * env * (0.25f + grain) * 0.55f;
        }
        return Clip("Cloth rustle", data);
    }

    private static AudioClip MakeCreak()
    {
        // Stick-slip: a train of clicks whose rate wanders, ringing two resonances of a steel frame.
        var random = new System.Random(3);
        float[] data = new float[(int)(Rate * 0.9f)];
        float phase = 0f;
        float y1a = 0f, y2a = 0f, y1b = 0f, y2b = 0f;
        float ra = 0.992f, rb = 0.986f;
        float ca = 2f * ra * Mathf.Cos(2f * Mathf.PI * 640f / Rate);
        float cb = 2f * rb * Mathf.Cos(2f * Mathf.PI * 1420f / Rate);
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate;
            float env = Mathf.Sin(Mathf.Clamp01(t / 0.9f) * Mathf.PI);
            float rateHz = 55f + 70f * Mathf.Sin(t * 5.3f) + 30f * Mathf.Sin(t * 13f) + 20f;
            phase += rateHz / Rate;
            float impulse = 0f;
            if (phase >= 1f)
            {
                phase -= 1f;
                impulse = 0.5f + (float)random.NextDouble() * 0.5f;
            }
            float a = impulse + ca * y1a - ra * ra * y2a;
            y2a = y1a; y1a = a;
            float b = impulse * 0.6f + cb * y1b - rb * rb * y2b;
            y2b = y1b; y1b = b;
            data[i] = (a * 0.03f + b * 0.02f) * env;
        }
        return Clip("Bunk creak", data);
    }

    private static AudioClip MakeThud()
    {
        // A heavy body on concrete: a low sine drop with a burst of low noise.
        var random = new System.Random(5);
        float[] data = new float[(int)(Rate * 0.6f)];
        float lp = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate;
            float env = Mathf.Exp(-t * 9f);
            float tone = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(78f, 46f, Mathf.Clamp01(t * 3f)) * t);
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            lp += 0.05f * (noise - lp);
            data[i] = (tone * 0.7f + lp * 3f) * env * 0.8f;
        }
        return Clip("Body thud", data);
    }

    private static AudioClip Clip(string name, float[] data)
    {
        float peak = 0.0001f;
        foreach (float s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
        float gain = 0.9f / peak;
        for (int i = 0; i < data.Length; i++) data[i] *= gain;
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
