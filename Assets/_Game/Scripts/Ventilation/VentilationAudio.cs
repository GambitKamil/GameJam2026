using System.Collections.Generic;
using UnityEngine;

// Placeholder sound effects synthesised at runtime for the cues the project has no recordings for
// (beeps, siren, lamp buzz, steam, footsteps). Swap any of them for a real clip in the Inspector:
// components only fall back to these when their AudioSource has no clip assigned.
public static class VentilationAudio
{
    public enum Cue { LampBuzz, Flicker, Beep, Buzzer, Siren, Steam, SteamLoop, Step, GuardStep, Click, Squeak, VentDrone, Boil, Sizzle, Clink, Drip, Thump,
        Splash, WaterRush, Bubbles, Creak, Bang, Ratchet, Heartbeat, Breath, TenseLoop, SewerDrone, Lapping }

    private const int Rate = 22050;
    private static readonly Dictionary<Cue, AudioClip> Cache = new Dictionary<Cue, AudioClip>();
    private static readonly Dictionary<Cue, AudioClip[]> Recordings = new Dictionary<Cue, AudioClip[]>();

    // A real recording when the project has one (Resources/CueClips/<Cue>/, several files = random
    // variants); the synthesised placeholder otherwise.
    public static AudioClip Get(Cue cue)
    {
        AudioClip[] recorded = Recorded(cue);
        if (recorded.Length > 0)
            return recorded[Random.Range(0, recorded.Length)];
        if (Cache.TryGetValue(cue, out AudioClip clip) && clip != null)
            return clip;
        clip = Build(cue);
        Cache[cue] = clip;
        return clip;
    }

    private static AudioClip[] Recorded(Cue cue)
    {
        if (Recordings.TryGetValue(cue, out AudioClip[] clips))
            return clips;
        string folder;
        switch (cue)
        {
            case Cue.Step: folder = "PrisonSfx/HeroSteps"; break;
            case Cue.GuardStep: folder = "PrisonSfx/GuardSteps"; break;
            case Cue.Drip: folder = "PrisonSfx/WaterDrops"; break;
            default: folder = "CueClips/" + cue; break;
        }
        clips = Resources.LoadAll<AudioClip>(folder);
        Recordings[cue] = clips;
        return clips;
    }

    // Assigns the placeholder only when the source has no clip of its own.
    public static void Fill(AudioSource source, Cue cue)
    {
        if (source != null && source.clip == null)
            source.clip = Get(cue);
    }

    private static AudioClip Build(Cue cue)
    {
        switch (cue)
        {
            case Cue.LampBuzz: return Make("Lamp buzz", 1f, LampBuzz);
            case Cue.Flicker: return Make("Lamp flicker", 0.35f, Flicker);
            case Cue.Beep: return Make("Lift beep", 0.16f, t => Tone(t, 880f) * Envelope(t, 0.16f, 0.005f, 0.05f) * 0.5f);
            case Cue.Buzzer: return Make("Lift buzzer", 0.5f, t => Square(t, 110f) * Envelope(t, 0.5f, 0.01f, 0.08f) * 0.35f);
            case Cue.Siren: return Make("Alarm siren", 2f, Siren);
            case Cue.Steam: return Make("Steam hiss", 1.6f, t => Noise() * Envelope(t, 1.6f, 0.05f, 1.1f) * 0.45f);
            case Cue.SteamLoop: return Make("Steam loop", 4f, SteamLoop);
            case Cue.Boil: return Make("Boiling pot", 3f, Boil);
            case Cue.Sizzle: return Make("Pan sizzle", 3f, Sizzle);
            case Cue.Clink: return Make("Metal clink", 0.9f, t => (Tone(t, 1320f) * 0.5f + Tone(t, 2210f) * 0.3f + Tone(t, 3570f) * 0.2f) * Mathf.Exp(-t * 7f) * 0.35f);
            case Cue.Drip: return Make("Water drip", 0.35f, t => Tone(t, 900f + 1400f * Mathf.Exp(-t * 30f)) * Mathf.Exp(-t * 18f) * 0.4f);
            case Cue.Splash: return Make("Splash", 1.6f, Splash);
            case Cue.WaterRush: return Make("Water rush", 4f, WaterRush);
            case Cue.Lapping: return Make("Still water", 6f, Lapping);
            case Cue.Bubbles: return Make("Bubbles", 2f, Bubbles);
            case Cue.Creak: return Make("Metal creak", 1.8f, t => (Tone(t, 90f + 60f * Mathf.Sin(t * 3.1f)) * 0.5f + Square(t, 45f + 30f * t) * 0.2f + Noise() * 0.05f) * Envelope(t, 1.8f, 0.2f, 0.6f) * 0.5f);
            case Cue.Bang: return Make("Pipe bang", 2.2f, t => (Tone(t, 62f) + Tone(t, 157f) * 0.6f + Tone(t, 411f) * 0.3f * Mathf.Exp(-t * 6f) + Noise() * Mathf.Exp(-t * 14f)) * Mathf.Exp(-t * 2.2f) * 0.7f);
            case Cue.Ratchet: return Make("Valve ratchet", 1.2f, t => (Mathf.Repeat(t, 0.09f) < 0.012f ? Noise() : Noise() * 0.05f) * 0.6f + Tone(t, 220f) * 0.04f);
            case Cue.Heartbeat: return Make("Heartbeat", 1f, t => (Tone(t, 48f) * Mathf.Exp(-Mathf.Max(0f, t) * 18f) + Tone(t, 44f) * Mathf.Exp(-Mathf.Max(0f, t - 0.28f) * 18f) * (t > 0.28f ? 0.8f : 0f)) * 0.9f);
            case Cue.Breath: return Make("Heavy breath", 1.4f, t => Noise() * (0.5f - 0.5f * Mathf.Cos(t * 2f * Mathf.PI / 1.4f)) * 0.25f);
            case Cue.TenseLoop: return Make("Tense loop", 4f, TenseLoop);
            case Cue.SewerDrone: return Make("Sewer drone", 4f, t => (Tone(t, 36f) * 0.5f + Tone(t, 54.5f) * 0.25f + Soft(ref droneLp, 0.03f) * 0.3f) * 0.45f);
            case Cue.Thump: return Make("Drum thump", 0.4f, t => (Tone(t, 48f) + Noise() * 0.25f) * Mathf.Exp(-t * 11f) * 0.6f);
            case Cue.Step: return Make("Step", 0.14f, t => (Noise() * 0.5f + Tone(t, 70f)) * Envelope(t, 0.14f, 0.002f, 0.12f) * 0.5f);
            case Cue.GuardStep: return Make("Guard step", 0.24f, t => (Noise() * 0.35f + Tone(t, 52f) * 1.2f) * Envelope(t, 0.24f, 0.003f, 0.2f) * 0.7f);
            case Cue.Click: return Make("Brake click", 0.09f, t => (Noise() * 0.6f + Tone(t, 1900f) * 0.4f) * Envelope(t, 0.09f, 0.001f, 0.07f) * 0.6f);
            case Cue.Squeak: return Make("Wheel squeak", 0.45f, t => Tone(t, 1450f + 260f * Mathf.Sin(t * 19f)) * Envelope(t, 0.45f, 0.04f, 0.25f) * 0.12f);
            default: return Make("Vent drone", 3f, VentDrone);
        }
    }

    private static AudioClip Make(string name, float seconds, System.Func<float, float> sample)
    {
        int count = Mathf.CeilToInt(seconds * Rate);
        var data = new float[count];
        for (int i = 0; i < count; i++)
            data[i] = Mathf.Clamp(sample(i / (float)Rate), -1f, 1f);
        var clip = AudioClip.Create(name, count, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static float Tone(float t, float hz) => Mathf.Sin(2f * Mathf.PI * hz * t);
    private static float Square(float t, float hz) => Mathf.Sign(Tone(t, hz)) * 0.7f + Tone(t, hz * 3f) * 0.3f;
    private static float Noise() => Random.value * 2f - 1f;

    // One-pole low-pass of white noise: k small = darker (k 0.03 ~ 100 Hz, 0.1 ~ 360 Hz at 22 kHz).
    private static float Soft(ref float state, float k)
    {
        state += (Noise() - state) * k;
        return state * (1f / Mathf.Sqrt(k)) * 0.5f;
    }
    private static float droneLp, rushLow, rushMid, lapLow, lapMid, splashLp, plopPhase, plop, plopPitch = 600f;

    // Water pouring or draining: a dark, full rumble with a little movement on top, no hiss.
    private static float WaterRush(float t)
    {
        float low = Soft(ref rushLow, 0.035f);
        float mid = Soft(ref rushMid, 0.12f);
        float flutter = 0.75f + 0.25f * Mathf.Sin(t * 2f * Mathf.PI * 0.5f) * Mathf.Sin(t * 2f * Mathf.PI * 1.7f);
        return (low * 0.55f + mid * 0.18f * flutter) * 0.55f;
    }

    // A still reservoir: slow lapping against the walls and now and then a soft drop. Calm, no hiss.
    private static float Lapping(float t)
    {
        float swell = 0.55f + 0.45f * Mathf.Sin(t * 2f * Mathf.PI / 3f) * Mathf.Sin(t * 2f * Mathf.PI / 1.1f + 0.7f);
        float lap = Soft(ref lapLow, 0.02f) * swell + Soft(ref lapMid, 0.07f) * 0.25f * swell * swell;
        if (Random.value > 0.99985f) { plop = Random.Range(0.25f, 0.6f); plopPitch = Random.Range(420f, 760f); }
        plop *= 0.9993f;
        plopPitch *= 1.00004f;
        plopPhase += 2f * Mathf.PI * plopPitch / Rate;
        return (lap * 0.8f + Mathf.Sin(plopPhase) * plop * 0.3f) * 0.9f;
    }

    // Body hitting water: a dark thump and a short low-passed spray.
    private static float Splash(float t)
    {
        float spray = Soft(ref splashLp, 0.18f) * Mathf.Exp(-t * 3.5f);
        float thump = Tone(t, 70f + 40f * Mathf.Exp(-t * 8f)) * Mathf.Exp(-t * 7f);
        return (spray * 0.7f + thump * 0.5f) * 0.8f;
    }

    private static float Envelope(float t, float length, float attack, float release)
    {
        float up = attack > 0f ? Mathf.Clamp01(t / attack) : 1f;
        float down = release > 0f ? Mathf.Clamp01((length - t) / release) : 1f;
        return up * down;
    }

    // Loops are built from whole cycles so they repeat without a click.
    private static float LampBuzz(float t) => (Tone(t, 100f) * 0.5f + Tone(t, 200f) * 0.25f + Tone(t, 300f) * 0.12f + Noise() * 0.04f) * 0.35f;

    // Steady soft hiss with a slow breath in it; four seconds, loops without a seam at the noise level.
    private static float SteamLoop(float t) => Noise() * (0.22f + 0.05f * Mathf.Sin(t * Mathf.PI * 0.5f)) * 0.5f;

    // Bubbling: random little pops over a low rumble.
    // A soft simmer: rounded low bubbles that rise in pitch as they pop, a faint low rumble, no hiss.
    private static float Boil(float t)
    {
        if (Random.value > 0.9975f)
        {
            bubble = Random.Range(0.35f, 0.9f);
            boilPitch = Random.Range(130f, 260f);
        }
        bubble *= 0.9982f;
        boilPitch *= 1.00012f;
        boilPhase += 2f * Mathf.PI * boilPitch / Rate;
        boilHum += (Noise() - boilHum) * 0.02f;   // heavily low-passed: a murmur, not a hiss
        return (Mathf.Sin(boilPhase) * bubble * 0.45f + boilHum * 0.12f + Tone(t, 62f) * 0.035f) * 0.6f;
    }
    private static float bubble, boilPitch = 180f, boilPhase, boilHum;

    private static float bubbleLevel;
    private static float Bubbles(float t)
    {
        if (Random.value > 0.996f) bubbleLevel = Random.Range(0.4f, 1f);
        bubbleLevel *= 0.995f;
        return Tone(t, 300f + 900f * bubbleLevel) * bubbleLevel * 0.35f;
    }

    // Driving pulse for the flood: low eighth-note throb under a held dissonant pair. Loops on the bar.
    private static float TenseLoop(float t)
    {
        float beat = Mathf.Repeat(t, 0.25f);
        float pulse = Tone(t, 55f) * Mathf.Exp(-beat * 14f) * (Mathf.Repeat(t, 1f) < 0.25f ? 1f : 0.6f);
        float drone = (Tone(t, 220f) + Tone(t, 233.08f)) * 0.08f;
        float tick = Mathf.Repeat(t + 0.125f, 0.5f) < 0.01f ? Noise() * 0.3f : 0f;
        return (pulse * 0.7f + drone + tick) * 0.6f;
    }

    // Fat in a pan: dense crackle with a hiss under it.
    private static float Sizzle(float t)
    {
        float crackle = Random.value > 0.97f ? Noise() : 0f;
        return (crackle * 0.7f + Noise() * 0.12f) * 0.45f;
    }

    private static float ventAir;
    private static float VentDrone(float t)
    {
        float rumble = Tone(t, 41f) * 0.5f + Tone(t, 82f) * 0.2f;
        float air = Soft(ref ventAir, 0.12f) * (0.2f + 0.08f * Mathf.Sin(t * 2f * Mathf.PI / 3f));
        return (rumble + air) * 0.4f;
    }

    private static float Flicker(float t)
    {
        float crackle = Random.value > 0.92f ? Noise() : Noise() * 0.15f;
        return (crackle + Tone(t, 100f) * 0.3f) * Envelope(t, 0.35f, 0.002f, 0.1f) * 0.5f;
    }

    private static float Siren(float t)
    {
        // Pitch glides 420 -> 760 -> 420 Hz over the two-second loop; the phase is the integral of that pitch.
        float phase = 2f * Mathf.PI * (420f * t + 340f * (t * 0.5f - Mathf.Sin(t * Mathf.PI) / (2f * Mathf.PI)));
        return (Mathf.Sin(phase) * 0.6f + Mathf.Sign(Mathf.Sin(phase)) * 0.15f) * 0.45f;
    }
}
