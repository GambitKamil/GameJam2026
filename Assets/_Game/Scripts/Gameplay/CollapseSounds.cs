using UnityEngine;

// Procedural sounds for the corridor collapse: no recorded set fits, so they are synthesised once at load.
// Everything is mono at 22 kHz: creak, rumble, steam hiss, pipe burst, metal impacts, debris, sparks, siren.
internal static class CollapseSounds
{
    private const int Rate = 22050;
    private static AudioClip creak, rumble, hiss, burst, impact, heavyImpact, debris, sparks, siren, sputter;
    private static AudioClip chainCreak, clink, land, glass, crack, breath, hum;

    internal static AudioClip ChainCreak => chainCreak != null ? chainCreak : chainCreak = Make("Chain creak", 0.9f, ChainCreakSample, 21);
    internal static AudioClip Clink => clink != null ? clink : clink = Make("Chain clink", 0.6f, ClinkSample, 22);
    internal static AudioClip Land => land != null ? land : land = Make("Heavy landing", 0.7f, LandSample, 23);
    internal static AudioClip Glass => glass != null ? glass : glass = Make("Lamp glass", 0.9f, GlassSample, 24);
    internal static AudioClip Crack => crack != null ? crack : crack = Make("Concrete crack", 0.8f, CrackSample, 25);
    internal static AudioClip Breath => breath != null ? breath : breath = Make("Heavy breathing", 3.2f, BreathSample, 26, loop: true);
    internal static AudioClip Hum => hum != null ? hum : hum = Make("Pipe hum", 4f, HumSample, 27, loop: true);

    internal static AudioClip Creak => creak != null ? creak : creak = Make("Collapse creak", 2.6f, CreakSample, 11);
    internal static AudioClip Rumble => rumble != null ? rumble : rumble = Make("Collapse rumble", 4f, RumbleSample, 12, loop: true);
    internal static AudioClip Hiss => hiss != null ? hiss : hiss = Make("Steam hiss", 2f, HissSample, 13, loop: true);
    internal static AudioClip Burst => burst != null ? burst : burst = Make("Pipe burst", 1.4f, BurstSample, 14);
    internal static AudioClip Impact => impact != null ? impact : impact = Make("Metal impact", 1.8f, (t, r) => ImpactSample(t, r, 1f), 15);
    internal static AudioClip HeavyImpact => heavyImpact != null ? heavyImpact : heavyImpact = Make("Heavy impact", 2.6f, (t, r) => ImpactSample(t, r, 0.55f), 16);
    internal static AudioClip Debris => debris != null ? debris : debris = Make("Debris", 1.6f, DebrisSample, 17);
    internal static AudioClip Sparks => sparks != null ? sparks : sparks = Make("Sparks", 0.7f, SparkSample, 18);
    // The playback loop starts with the horn. The silence at the end needs no crossfade.
    internal static AudioClip Siren => siren != null ? siren : siren = Make("Emergency horn", 2.2f, SirenSample, 19);
    internal static AudioClip Sputter => sputter != null ? sputter : sputter = Make("Steam sputter", 0.8f, SputterSample, 20);

    private delegate float Sample(float t, System.Random random);

    private static AudioClip Make(string name, float seconds, Sample sample, int seed, bool loop = false)
    {
        int count = Mathf.RoundToInt(seconds * Rate);
        var data = new float[count];
        var random = new System.Random(seed);
        Filters.Reset();
        float peak = 0.0001f;
        for (int i = 0; i < count; i++)
        {
            data[i] = sample(i / (float)Rate, random);
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        }
        float gain = 0.9f / peak;
        for (int i = 0; i < count; i++)
            data[i] *= gain;
        int fade = loop ? Rate / 10 : 64;
        if (!loop)
        {
            for (int i = count - fade; i < count; i++)
                data[i] *= (count - i) / (float)fade;
        }
        else
        {
            // Crossfade the tail into the head, then drop the head: the end now leads straight back to the start.
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                int j = count - fade + i;
                data[j] = data[j] * (1f - k) + data[i] * k;
            }
            var trimmed = new float[count - fade];
            System.Array.Copy(data, fade, trimmed, 0, trimmed.Length);
            data = trimmed;
            count = trimmed.Length;
        }
        var clip = AudioClip.Create(name, count, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // One-pole filters shared by the sample functions (state reset per clip).
    private static class Filters
    {
        internal static float a, b, c, d, phase;
        internal static void Reset() { a = b = c = d = phase = 0f; }
    }

    private static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
    private static float Low(ref float state, float input, float k) => state += (input - state) * k;

    private static float CreakSample(float t, System.Random r)
    {
        // A slow stick-slip: a sawtooth whose pitch wanders, gated in grains, through a resonant band.
        float pitch = 70f + 35f * Mathf.Sin(t * 1.7f) + 18f * Mathf.Sin(t * 5.3f);
        Filters.phase += pitch / Rate;
        float saw = (Filters.phase % 1f) * 2f - 1f;
        float grain = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 11f + Mathf.Sin(t * 3f) * 2f)), 6f);
        float band = Low(ref Filters.a, saw * grain + Noise(r) * 0.05f, 0.18f);
        band -= Low(ref Filters.b, band, 0.02f);
        float env = Mathf.SmoothStep(0f, 1f, t / 0.5f) * Mathf.Clamp01((2.6f - t) / 0.8f);
        return band * env;
    }

    private static float RumbleSample(float t, System.Random r)
    {
        float n = Low(ref Filters.a, Noise(r), 0.012f);
        n = Low(ref Filters.b, n, 0.03f);
        float swell = 0.65f + 0.35f * Mathf.Sin(t * Mathf.PI * 2f / 4f) * Mathf.Sin(t * 3.1f);
        float knock = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 7.3f)), 20f) * Low(ref Filters.c, Noise(r), 0.08f) * 2f;
        return n * swell * 6f + knock;
    }

    private static float HissSample(float t, System.Random r)
    {
        float n = Noise(r);
        float high = n - Low(ref Filters.a, n, 0.25f);
        float body = Low(ref Filters.b, n, 0.35f) - Low(ref Filters.c, n, 0.05f);
        float flutter = 0.85f + 0.15f * Mathf.Sin(t * 37f) * Mathf.Sin(t * 5f);
        return (high * 0.7f + body * 0.5f) * flutter;
    }

    private static float BurstSample(float t, System.Random r)
    {
        float n = Noise(r);
        float crack = Mathf.Exp(-t * 30f) * n;
        float thump = Mathf.Sin(2f * Mathf.PI * (55f - 20f * t) * t) * Mathf.Exp(-t * 6f);
        float roar = (n - Low(ref Filters.a, n, 0.2f)) * Mathf.Clamp01(t / 0.05f) * Mathf.Exp(-t * 1.6f);
        return crack * 1.2f + thump * 0.9f + roar * 0.8f;
    }

    private static float ImpactSample(float t, System.Random r, float pitch)
    {
        // Inharmonic partials of a struck girder plus a low body thump and a gritty transient.
        float ring = 0f;
        float[] partials = { 1f, 2.76f, 5.4f, 8.93f, 13.3f };
        float[] decay = { 2.2f, 3.4f, 5f, 7f, 9f };
        for (int i = 0; i < partials.Length; i++)
            ring += Mathf.Sin(2f * Mathf.PI * 180f * pitch * partials[i] * t + i) * Mathf.Exp(-t * decay[i]) / (1f + i * 0.6f);
        float thump = Mathf.Sin(2f * Mathf.PI * 48f * pitch * t) * Mathf.Exp(-t * 7f);
        float grit = Low(ref Filters.a, Noise(r), 0.3f) * Mathf.Exp(-t * 14f);
        return ring * 0.55f + thump * 1.1f + grit * 1.3f;
    }

    private static float DebrisSample(float t, System.Random r)
    {
        // Many small random clatters thinning out over time.
        float density = Mathf.Lerp(0.004f, 0.0004f, t / 1.6f);
        if (r.NextDouble() < density) Filters.d = 1f;
        Filters.d *= 0.996f;
        float n = Noise(r);
        float clatter = (n - Low(ref Filters.a, n, 0.15f)) * Filters.d;
        float bed = Low(ref Filters.b, n, 0.02f) * Mathf.Exp(-t * 2f) * 3f;
        return clatter + bed;
    }

    private static float SparkSample(float t, System.Random r)
    {
        if (r.NextDouble() < 0.02f) Filters.d = 1f;
        Filters.d *= 0.97f;
        float n = Noise(r);
        float zap = (n - Low(ref Filters.a, n, 0.5f)) * Filters.d;
        float buzz = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 120f * t)) * 0.15f * Mathf.Exp(-t * 4f);
        return zap + buzz;
    }

    private static float SirenSample(float t, System.Random _)
    {
        // Two quiet reflections carry the horn into the corridor before the pause.
        return HornPulse(t) + HornPulse(t - 0.057f) * 0.23f + HornPulse(t - 0.134f) * 0.1f;
    }

    private static float HornPulse(float t)
    {
        const float duration = 0.52f;
        if (t < 0f || t >= duration) return 0f;

        float attack = Mathf.SmoothStep(0f, 1f, t / 0.022f);
        float release = Mathf.SmoothStep(0f, 1f, (duration - t) / 0.065f);
        float phase = 2f * Mathf.PI * (535f * t - 0.27f * (1f - Mathf.Exp(-t * 34f)));
        float tone = Mathf.Sin(phase) * 0.72f + Mathf.Sin(2f * phase + 0.3f) * 0.43f
            + Mathf.Sin(3f * phase) * 0.21f + Mathf.Sin(5f * phase) * 0.08f;
        float buzz = 0.91f + 0.09f * Mathf.Cos(2f * Mathf.PI * 100f * t);
        return tone * buzz * attack * release;
    }

    private static float ChainCreakSample(float t, System.Random r)
    {
        // Links grinding under load: a short pitched rasp plus two clinks.
        float pitch = 240f - 90f * t;
        Filters.phase += pitch / Rate;
        float saw = (Filters.phase % 1f) * 2f - 1f;
        float rasp = Low(ref Filters.a, saw * (0.6f + 0.4f * Noise(r)), 0.25f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.6f));
        float clinks = 0f;
        for (int k = 0; k < 2; k++)
        {
            float tk = t - (0.12f + k * 0.31f);
            if (tk > 0f) clinks += Mathf.Sin(2f * Mathf.PI * (2100f + k * 430f) * tk) * Mathf.Exp(-tk * 40f);
        }
        return rasp + clinks * 0.5f;
    }

    private static float ClinkSample(float t, System.Random r)
    {
        float ring = Mathf.Sin(2f * Mathf.PI * 1650f * t) * Mathf.Exp(-t * 18f) + Mathf.Sin(2f * Mathf.PI * 3720f * t) * Mathf.Exp(-t * 30f) * 0.6f;
        float thud = Mathf.Sin(2f * Mathf.PI * 140f * t) * Mathf.Exp(-t * 25f);
        return ring + thud * 0.7f + Noise(r) * Mathf.Exp(-t * 80f) * 0.6f;
    }

    private static float LandSample(float t, System.Random r)
    {
        float thump = Mathf.Sin(2f * Mathf.PI * (70f - 30f * t) * t) * Mathf.Exp(-t * 9f);
        float scuff = Low(ref Filters.a, Noise(r), 0.2f) * Mathf.Exp(-t * 12f);
        return thump * 1.2f + scuff;
    }

    private static float GlassSample(float t, System.Random r)
    {
        // A pop and a spray of bright shards.
        if (r.NextDouble() < Mathf.Lerp(0.01f, 0.0008f, t / 0.9f)) Filters.d = 1f;
        Filters.d *= 0.993f;
        float n = Noise(r);
        float shards = (n - Low(ref Filters.a, n, 0.6f)) * Filters.d;
        float pop = n * Mathf.Exp(-t * 60f);
        float tink = Mathf.Sin(2f * Mathf.PI * 4800f * t) * Filters.d * 0.3f;
        return pop * 1.3f + shards + tink;
    }

    private static float CrackSample(float t, System.Random r)
    {
        // Concrete: a dry snap, then grinding grit.
        float n = Noise(r);
        float snap = n * Mathf.Exp(-t * 45f);
        float grit = Low(ref Filters.a, n, 0.12f) * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 60f)), 4f) * Mathf.Exp(-t * 5f);
        float body = Low(ref Filters.b, n, 0.03f) * Mathf.Exp(-t * 8f) * 4f;
        return snap * 1.2f + grit * 1.5f + body;
    }

    private static float BreathSample(float t, System.Random r)
    {
        // Two ragged breaths per second and a half: in (higher, shorter), out (lower, longer).
        float cycle = t % 1.6f;
        float inhale = Mathf.Sin(Mathf.PI * Mathf.Clamp01(cycle / 0.55f));
        float exhale = cycle > 0.65f ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((cycle - 0.65f) / 0.85f)) : 0f;
        float n = Noise(r);
        float airIn = (Low(ref Filters.a, n, 0.45f) - Low(ref Filters.b, n, 0.08f)) * inhale * inhale;
        float airOut = (Low(ref Filters.c, n, 0.22f) - Low(ref Filters.d, n, 0.03f)) * exhale * exhale * 0.9f;
        return airIn + airOut;
    }

    private static float HumSample(float t, System.Random r)
    {
        float hum = Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.3f + Mathf.Sin(2f * Mathf.PI * 150f * t) * 0.12f;
        float wobble = 0.8f + 0.2f * Mathf.Sin(t * Mathf.PI * 2f / 4f);
        float air = Low(ref Filters.a, Noise(r), 0.03f) * 2f;
        return hum * wobble + air;
    }

    private static float SputterSample(float t, System.Random r)
    {
        float n = Noise(r);
        float puffs = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 28f)), 3f) * Mathf.Clamp01(t / 0.2f);
        return (n - Low(ref Filters.a, n, 0.3f)) * puffs * (0.6f + t * 0.5f);
    }
}
