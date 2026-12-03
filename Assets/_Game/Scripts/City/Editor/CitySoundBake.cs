using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace City.Building
{
    // Bakes the city's sounds that the project has no recordings for into Resources/CitySfx as WAV files:
    // physically modelled rain, wind, a diesel engine, wet tyres, mains hum, metal impacts, a far siren and
    // the spot stinger. They are loops/one-shots like any recording; drop a real file with the same name
    // over them (or into the Inspector slots) to replace one.
    public static class CitySoundBake
    {
        private const string Dir = "Assets/_Game/Audio/SFX/Resources/CitySfx";
        private const int Rate = 44100;

        [MenuItem("Game Jam/City/Bake sounds")]
        public static void BakeAll()
        {
            Directory.CreateDirectory(Dir);
            Write("RainLoop", Loop(8f, Rain));
            Write("RainRoof", Loop(6f, RainRoof));
            Write("WindLoop", Loop(10f, Wind));
            Write("DieselLoop", Loop(2f, Diesel));
            Write("TyresWet", Loop(4f, Tyres));
            Write("HumLoop", Loop(2f, Hum));
            Write("GrateClang", OneShot(1.6f, (t, r) => Metal(t, r, 1f, new[] { 410f, 1033f, 1720f, 2690f, 3810f }, 0.9f)));
            Write("MetalCrash", OneShot(3.2f, MetalCrash));
            Write("SirenFar", OneShot(9f, SirenFar));
            Write("SpotStinger", OneShot(2.2f, Stinger));
            Write("AirBrake", OneShot(1.4f, AirBrake));
            Write("TvStatic", Loop(4f, TvStatic));
            Write("Announcer", Loop(12f, Announcer));
            Write("LiftCreak", Loop(4f, LiftCreak));
            AssetDatabase.Refresh();
            foreach (string f in Directory.GetFiles(Dir, "*.wav"))
            {
                var imp = AssetImporter.GetAtPath(f.Replace('\\', '/')) as AudioImporter;
                if (imp == null) continue;
                var s = imp.defaultSampleSettings;
                bool loop = f.Contains("Loop") || f.Contains("Roof") || f.Contains("Tyres");
                s.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
                imp.defaultSampleSettings = s;
                imp.forceToMono = true;
                imp.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------------ framework

        private delegate float Voice(float t, System.Random rng);

        // A seamless loop: render a little longer and cross-fade the tail into the head.
        private static float[] Loop(float seconds, Func<int, float[]> render)
        {
            int n = Mathf.RoundToInt(seconds * Rate);
            int fade = Rate / 2;
            float[] raw = render(n + fade);
            var outp = new float[n];
            for (int i = 0; i < n; i++)
            {
                float v = raw[i];
                if (i < fade)
                {
                    float k = i / (float)fade;
                    v = raw[i] * Mathf.Sqrt(k) + raw[n + i] * Mathf.Sqrt(1f - k);
                }
                outp[i] = v;
            }
            Normalize(outp, 0.7f);
            return outp;
        }

        private static float[] OneShot(float seconds, Voice voice)
        {
            int n = Mathf.RoundToInt(seconds * Rate);
            var rng = new System.Random(7);
            var outp = new float[n];
            for (int i = 0; i < n; i++) outp[i] = voice(i / (float)Rate, rng);
            Normalize(outp, 0.85f);
            return outp;
        }

        private static void Normalize(float[] s, float peak)
        {
            float max = 1e-6f;
            foreach (float v in s) max = Mathf.Max(max, Mathf.Abs(v));
            float k = peak / max;
            for (int i = 0; i < s.Length; i++) s[i] *= k;
        }

        private static void Write(string name, float[] samples)
        {
            using var stream = new FileStream($"{Dir}/{name}.wav", FileMode.Create);
            using var w = new BinaryWriter(stream);
            int bytes = samples.Length * 2;
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes);
            w.Write(new[] { 'W', 'A', 'V', 'E' }); w.Write(new[] { 'f', 'm', 't', ' ' });
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
            foreach (float v in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 32767f), -32768, 32767));
        }

        // One-pole filters.
        private struct LowPass
        {
            private float y;
            public float Run(float x, float cutoff) { float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate); y += a * (x - y); return y; }
        }

        private struct HighPass
        {
            private LowPass lp;
            public float Run(float x, float cutoff) => x - lp.Run(x, cutoff);
        }

        // Resonant band-pass (state variable filter).
        private struct BandPass
        {
            private float low, band;
            public float Run(float x, float freq, float q)
            {
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(freq, Rate * 0.2f) / Rate);
                low += f * band;
                float high = x - low - band / q;
                band += f * high;
                return band;
            }
        }

        private static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);

        // ------------------------------------------------------------------ recipes

        // Rain: a dense bed of droplets (short filtered clicks of random size) over a soft low wash.
        private static float[] Rain(int n)
        {
            var r = new System.Random(11);
            var s = new float[n];
            var wash = new LowPass(); var hiss = new HighPass();
            for (int i = 0; i < n; i++)
            {
                float w = wash.Run(Noise(r), 500f) * 0.5f;
                float h = hiss.Run(Noise(r), 3500f) * 0.18f;
                s[i] = w + h;
            }
            // Droplets.
            int drops = n / Rate * 900;
            for (int d = 0; d < drops; d++)
            {
                int at = r.Next(n);
                float size = Mathf.Pow((float)r.NextDouble(), 3f);
                float freq = Mathf.Lerp(5500f, 1400f, size);
                int len = (int)(Rate * Mathf.Lerp(0.004f, 0.02f, size));
                float amp = Mathf.Lerp(0.05f, 0.35f, size);
                var bp = new BandPass();
                for (int k = 0; k < len && at + k < n; k++)
                {
                    float env = Mathf.Exp(-k / (len * 0.25f));
                    s[at + k] += bp.Run(Noise(r), freq, 3f) * env * amp;
                }
            }
            return s;
        }

        // Rain heard from inside: low, dull patter on a roof and windows.
        private static float[] RainRoof(int n)
        {
            float[] rain = Rain(n);
            var lp = new LowPass(); var lp2 = new LowPass();
            for (int i = 0; i < n; i++) rain[i] = lp2.Run(lp.Run(rain[i], 700f), 900f) * 2.2f;
            return rain;
        }

        // Wind: noise through a slowly wandering resonant band, with gusts.
        private static float[] Wind(int n)
        {
            var r = new System.Random(5);
            var s = new float[n];
            var bp = new BandPass(); var bp2 = new BandPass(); var lp = new LowPass();
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float gust = 0.55f + 0.45f * Mathf.Sin(t * 0.37f * Mathf.PI * 2f) * Mathf.Sin(t * 0.11f * Mathf.PI * 2f + 1f);
                float f = 280f + 220f * gust + 60f * Mathf.Sin(t * 1.7f);
                float x = Noise(r);
                float whistle = bp2.Run(x, f * 2.6f, 14f) * 0.08f * gust;
                s[i] = (bp.Run(x, f, 2.2f) * 0.6f + lp.Run(x, 120f) * 0.8f) * gust + whistle;
            }
            return s;
        }

        // Diesel idle/cruise: 6 cylinders firing at ~32 Hz (pitch it up/down at runtime). Each firing is a damped
        // low thump plus a short mechanical knock; a little rattle and intake noise on top.
        private static float[] Diesel(int n)
        {
            var r = new System.Random(3);
            var s = new float[n];
            float firing = 32f;   // firings per second (exactly 64 in the 2 s loop)
            var body = new BandPass(); var knock = new BandPass(); var intake = new LowPass(); var rattle = new BandPass();
            float phase = 0f;
            float env = 0f, knockEnv = 0f;
            int cyl = 0;
            for (int i = 0; i < n; i++)
            {
                phase += firing / Rate;
                if (phase >= 1f)
                {
                    phase -= 1f;
                    cyl = (cyl + 1) % 6;
                    env = 0.75f + 0.25f * (cyl % 3) / 2f + 0.08f * Noise(r);
                    knockEnv = 0.6f + 0.4f * (float)r.NextDouble();
                }
                env *= 0.9965f;
                knockEnv *= 0.985f;
                float x = Noise(r);
                float thump = body.Run(x * env, 70f, 4f) * 2.2f + Mathf.Sin(phase * Mathf.PI * 2f) * env * 0.25f;
                float k = knock.Run(x * knockEnv, 1800f, 5f) * 0.18f;
                float air = intake.Run(x, 300f) * 0.15f;
                float rat = rattle.Run(x, 3200f, 8f) * 0.04f * (0.5f + 0.5f * Mathf.Sin(i * 0.0021f));
                s[i] = thump + k + air + rat;
            }
            return s;
        }

        // Wet tyres: a hiss of water being thrown, with tread rumble under it.
        private static float[] Tyres(int n)
        {
            var r = new System.Random(9);
            var s = new float[n];
            var bp = new BandPass(); var lp = new LowPass(); var hp = new HighPass();
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float x = Noise(r);
                float spray = bp.Run(x, 1900f + 300f * Mathf.Sin(t * 3.1f), 1.2f) * (0.8f + 0.2f * Mathf.Sin(t * 11f));
                float rumble = lp.Run(x, 90f) * 1.4f;
                s[i] = hp.Run(spray, 400f) * 0.7f + rumble;
            }
            return s;
        }

        private static float[] Hum(int n)
        {
            var r = new System.Random(1);
            var s = new float[n];
            var lp = new LowPass();
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float v = Mathf.Sin(t * 50f * Mathf.PI * 2f) * 0.5f + Mathf.Sin(t * 100f * Mathf.PI * 2f) * 0.3f
                          + Mathf.Sin(t * 150f * Mathf.PI * 2f) * 0.15f + Mathf.Sin(t * 250f * Mathf.PI * 2f) * 0.05f;
                s[i] = v + lp.Run(Noise(r), 2000f) * 0.04f;
            }
            return s;
        }

        // A struck metal plate: inharmonic partials decaying at different rates, with a noisy strike.
        private static float Metal(float t, System.Random r, float amp, float[] partials, float decay)
        {
            float v = 0f;
            for (int p = 0; p < partials.Length; p++)
                v += Mathf.Sin(t * partials[p] * Mathf.PI * 2f + p) * Mathf.Exp(-t * (3f + p * 2.4f) / decay) / (1f + p * 0.6f);
            v += Noise(r) * Mathf.Exp(-t * 60f) * 0.8f;
            return v * amp;
        }

        // A structure giving way: a groan, a shear, then heavy impacts and debris.
        private static float MetalCrash(float t, System.Random r)
        {
            float groan = t < 0.9f ? Mathf.Sin(t * Mathf.PI * 2f * (55f + 30f * t) + Mathf.Sin(t * 13f) * 3f) * Mathf.SmoothStep(0f, 0.4f, t) * 0.5f : 0f;
            float hit1 = t > 0.85f ? Metal(t - 0.85f, r, 1.2f, new[] { 180f, 433f, 790f, 1312f, 2207f }, 1.6f) : 0f;
            float hit2 = t > 1.4f ? Metal(t - 1.4f, r, 0.7f, new[] { 240f, 611f, 1021f, 1830f }, 1.2f) : 0f;
            float rumble = t > 0.85f ? Noise(r) * Mathf.Exp(-(t - 0.85f) * 1.4f) * 0.35f : 0f;
            float debris = t > 1.0f && r.NextDouble() < 0.0016 * Mathf.Exp(-(t - 1f)) ? 1f : 0f;
            return groan + hit1 + hit2 + rumble + debris * Noise(r);
        }

        // A two-tone siren far away: thin, smeared by distance, coming and going.
        private static float SirenFar(float t, System.Random r)
        {
            float wail = 650f + 260f * Mathf.Sin(t * Mathf.PI * 2f * 0.22f);
            float phase = 0f;
            // Integrate the wail frequency analytically.
            phase = 650f * t - 260f * Mathf.Cos(t * Mathf.PI * 2f * 0.22f) / (Mathf.PI * 2f * 0.22f);
            float tone = Mathf.Sin(phase * Mathf.PI * 2f) * 0.6f + Mathf.Sin(phase * Mathf.PI * 4f) * 0.2f;
            float env = Mathf.SmoothStep(0f, 2.5f, t) * Mathf.SmoothStep(9f, 6f, t);
            float shimmer = 0.75f + 0.25f * Mathf.Sin(t * 5.3f + Mathf.Sin(t * 1.1f));
            return tone * env * shimmer * 0.5f + Noise(r) * 0.01f * env;
        }

        // The moment a light finds him: a low brassy swell with a metallic edge (no cartoon "alert").
        private static float Stinger(float t, System.Random r)
        {
            float env = Mathf.Min(1f, t * 9f) * Mathf.Exp(-t * 1.6f);
            float f = 73.4f;
            float v = 0f;
            for (int h = 1; h <= 7; h++)
                v += Mathf.Sin(t * f * h * Mathf.PI * 2f * (1f + 0.003f * h)) / h * (h == 2 ? 1.3f : 1f);
            float clank = Metal(t, r, 0.5f, new[] { 520f, 1290f, 2410f }, 0.5f);
            return v * env * 0.6f + clank;
        }

        private static float[] TvStatic(int n)
        {
            var r = new System.Random(21);
            var s = new float[n];
            var bp = new BandPass(); var lp = new LowPass();
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float hiss = bp.Run(Noise(r), 3200f, 0.7f) * 0.6f + lp.Run(Noise(r), 6000f) * 0.25f;
                float whine = Mathf.Sin(t * 15625f * Mathf.PI * 2f) * 0.02f;
                float hum = Mathf.Sin(t * 50f * Mathf.PI * 2f) * 0.08f;
                float crackle = r.NextDouble() < 0.0006 ? Noise(r) * 1.2f : 0f;
                s[i] = hiss * (0.85f + 0.15f * Mathf.Sin(t * 3.3f)) + whine + hum + crackle;
            }
            return s;
        }

        // A voice from an old loudspeaker, words not quite made out: a pulse train shaped by moving formants into
        // syllables and phrases, then squeezed through a tiny band and a little room echo.
        private static float[] Announcer(int n)
        {
            var r = new System.Random(33);
            var s = new float[n];
            float[,] vowels = { { 730, 1090 }, { 530, 1840 }, { 270, 2290 }, { 570, 840 }, { 440, 1020 }, { 660, 1700 } };
            var f1 = new BandPass(); var f2 = new BandPass(); var tel = new BandPass(); var lp = new LowPass();
            float phase = 0f;
            float sylT = 0f, sylLen = 0.2f;
            int v = 0, vNext = 1;
            bool talking = true;
            float phraseLeft = 2.5f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float dt = 1f / Rate;
                sylT += dt;
                phraseLeft -= dt;
                if (phraseLeft <= 0f)
                {
                    talking = !talking;
                    phraseLeft = talking ? 1.6f + (float)r.NextDouble() * 2.2f : 0.45f + (float)r.NextDouble() * 0.5f;
                }
                if (sylT >= sylLen)
                {
                    sylT = 0f;
                    sylLen = 0.13f + (float)r.NextDouble() * 0.14f;
                    v = vNext;
                    vNext = r.Next(6);
                }
                float k = sylT / sylLen;
                float env = talking ? Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) * (0.6f + 0.4f * Mathf.Sin(t * 0.9f)) : 0f;
                float pitch = 118f + 18f * Mathf.Sin(t * 1.7f) - 14f * (phraseLeft < 0.4f && talking ? 1f : 0f);
                phase += pitch / Rate;
                float pulse = phase >= 1f ? 1f : 0f;
                if (phase >= 1f) phase -= 1f;
                float src = pulse * 6f + Noise(r) * 0.08f;
                float a1 = Mathf.Lerp(vowels[v, 0], vowels[vNext, 0], k), a2 = Mathf.Lerp(vowels[v, 1], vowels[vNext, 1], k);
                float voice = f1.Run(src, a1, 6f) + f2.Run(src, a2, 8f) * 0.6f;
                float speaker = tel.Run(voice * env, 1300f, 0.9f);
                s[i] = lp.Run(speaker, 2600f);
            }
            // A little echo off the walls.
            int d1 = (int)(Rate * 0.11f), d2 = (int)(Rate * 0.23f);
            for (int i = n - 1; i >= d2; i--) s[i] += s[i - d1] * 0.35f + s[i - d2] * 0.2f;
            return s;
        }

        // An old lift cabin in its guides: stick-slip squeals, groaning cables, the odd knock.
        private static float[] LiftCreak(int n)
        {
            var r = new System.Random(44);
            var s = new float[n];
            var bp = new BandPass(); var bp2 = new BandPass(); var lp = new LowPass();
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float stick = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 2.3f) * Mathf.Sin(t * 0.7f + 1f)), 3f);
                float f = 420f + 260f * Mathf.Sin(t * 0.9f) + 80f * Mathf.Sin(t * 7f);
                float squeal = bp.Run(Noise(r), f, 22f) * stick * 2.5f;
                float groan = bp2.Run(Noise(r), 90f + 20f * Mathf.Sin(t * 0.5f), 6f) * 0.8f;
                float knock = r.NextDouble() < 0.00012 ? 1f : 0f;
                s[i] = squeal + groan + lp.Run(knock * 6f, 400f);
            }
            return s;
        }

        private static float AirBrake(float t, System.Random r)
        {
            float env = Mathf.Min(1f, t * 30f) * Mathf.Exp(-t * 2.8f);
            return Noise(r) * env * (0.6f + 0.4f * Mathf.Sin(t * 400f));
        }
    }
}
