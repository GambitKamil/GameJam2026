using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace City.Building
{
    // Surface slots of the generated city meshes. A generator writes each part into the slot of its
    // material; CityAssets turns the used slots into the renderer's material list.
    public enum Mat
    {
        Concrete, ConcreteDark, Plaster, Metal, Rust, GlassDark, WindowLit, Wood, Asphalt, Sidewalk,
        Paint, Rubber, Chrome, Headlight, Taillight, Tarp, Void, SignLight, Fabric, Brick, Puddle,
        Count
    }

    // The city's textures and materials, generated once into Art/City (procedural detail maps in the
    // Concrete & Fog style: soft tonal noise, stains, cracks and wet patches, no photo textures).
    public static class CityAssets
    {
        public const string Root = "Assets/_Game/Art/City";
        public const string TexDir = Root + "/Textures";
        public const string MatDir = Root + "/Materials";
        public const string GenDir = Root + "/Generated";

        private static readonly Dictionary<Mat, Material> cache = new Dictionary<Mat, Material>();
        private static readonly Dictionary<string, Material> named = new Dictionary<string, Material>();

        public static void ClearCache()
        {
            cache.Clear();
            named.Clear();
        }

        public static Material[] Materials(int[] usedSlots)
        {
            var list = new Material[usedSlots.Length];
            for (int i = 0; i < usedSlots.Length; i++)
                list[i] = Get((Mat)usedSlots[i]);
            return list;
        }

        public static Material Get(Mat slot)
        {
            if (cache.TryGetValue(slot, out Material m) && m != null) return m;
            string path = $"{MatDir}/City {slot}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Game/City Surface"));
                AssetDatabase.CreateAsset(m, path);
            }
            Configure(slot, m);
            EditorUtility.SetDirty(m);
            cache[slot] = m;
            return m;
        }

        private static void Configure(Mat slot, Material m)
        {
            m.shader = Shader.Find("Game/City Surface");
            m.enableInstancing = true;
            Texture2D concrete = Texture("ConcreteDetail"), asphalt = Texture("AsphaltDetail"), tiles = Texture("TileDetail"),
                metal = Texture("MetalDetail"), brick = Texture("BrickDetail"), flat = Texture("FlatDetail");
            Color grime = new Color(0.045f, 0.05f, 0.055f);
            void Set(Texture2D tex, Color color, float gloss, float metallic = 0f, float grimeStrength = 0.6f, float skyWet = 0.35f)
            {
                m.SetTexture("_MainTex", tex);
                m.SetColor("_Color", color);
                m.SetFloat("_Glossiness", gloss);
                m.SetFloat("_Metallic", metallic);
                m.SetColor("_GrimeColor", grime);
                m.SetFloat("_GrimeStrength", grimeStrength);
                m.SetFloat("_SkyWet", skyWet);
                m.SetColor("_EmissionColor", Color.black);
            }
            switch (slot)
            {
                case Mat.Concrete: Set(concrete, new Color(0.40f, 0.43f, 0.45f), 0.22f); break;
                case Mat.ConcreteDark: Set(concrete, new Color(0.22f, 0.24f, 0.26f), 0.25f); break;
                case Mat.Plaster: Set(concrete, new Color(0.47f, 0.47f, 0.46f), 0.18f, 0, 0.7f); break;
                case Mat.Brick: Set(brick, new Color(0.36f, 0.30f, 0.28f), 0.2f, 0, 0.65f); break;
                case Mat.Metal: Set(metal, new Color(0.17f, 0.19f, 0.2f), 0.42f, 0.35f, 0.4f); break;
                case Mat.Rust: Set(metal, new Color(0.27f, 0.17f, 0.12f), 0.22f, 0.15f, 0.5f); break;
                case Mat.GlassDark: Set(flat, new Color(0.035f, 0.045f, 0.055f), 0.95f, 0.1f, 0.1f, 0f); break;
                case Mat.WindowLit:
                    Set(flat, new Color(0.08f, 0.07f, 0.06f), 0.8f, 0f, 0f, 0f);
                    m.SetColor("_EmissionColor", new Color(1.35f, 0.92f, 0.55f));
                    break;
                case Mat.Wood: Set(metal, new Color(0.22f, 0.18f, 0.14f), 0.12f, 0, 0.5f); break;
                case Mat.Asphalt: Set(asphalt, new Color(0.33f, 0.335f, 0.34f), 0.62f, 0, 0.3f, 0f); break;
                case Mat.Sidewalk: Set(tiles, new Color(0.5f, 0.5f, 0.5f), 0.5f, 0, 0.3f, 0f); break;
                case Mat.Paint: Set(flat, new Color(0.72f, 0.72f, 0.72f), 0.5f, 0.15f, 0.55f, 0.2f); break;
                case Mat.Rubber: Set(flat, new Color(0.05f, 0.05f, 0.055f), 0.3f, 0, 0.2f); break;
                case Mat.Chrome: Set(metal, new Color(0.45f, 0.47f, 0.48f), 0.7f, 0.85f, 0.5f); break;
                case Mat.Headlight:
                    Set(flat, new Color(0.3f, 0.3f, 0.28f), 0.9f, 0f, 0f, 0f);
                    m.SetColor("_EmissionColor", new Color(2.2f, 2.0f, 1.7f));
                    break;
                case Mat.Taillight:
                    Set(flat, new Color(0.25f, 0.03f, 0.02f), 0.9f, 0f, 0f, 0f);
                    m.SetColor("_EmissionColor", new Color(1.8f, 0.12f, 0.06f));
                    break;
                case Mat.Tarp: Set(concrete, new Color(0.2f, 0.22f, 0.17f), 0.18f, 0, 0.55f); break;
                case Mat.Void: Set(flat, new Color(0.008f, 0.008f, 0.01f), 0.05f, 0, 0f, 0f); break;
                case Mat.SignLight:
                    Set(flat, new Color(0.05f, 0.05f, 0.05f), 0.6f, 0f, 0f, 0f);
                    m.SetColor("_EmissionColor", new Color(1.2f, 1.2f, 1.2f));
                    break;
                case Mat.Fabric: Set(concrete, new Color(0.3f, 0.29f, 0.27f), 0.08f, 0, 0.5f, 0f); break;
                case Mat.Puddle: Set(flat, new Color(0.018f, 0.02f, 0.024f), 1f, 0f, 0f, 1f); break;
            }
        }

        // ------------------------------------------------------------------ special materials

        public static Material Glow(string name, string texture, Color color, float edgeFade = 0f)
        {
            string key = "Glow " + name;
            if (named.TryGetValue(key, out Material m) && m != null) return m;
            m = LoadOrCreate($"{MatDir}/{key}.mat", "Game/City Glow");
            m.SetTexture("_MainTex", Texture(texture));
            m.SetColor("_Color", color);
            m.SetFloat("_EdgeFade", edgeFade);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            named[key] = m;
            return m;
        }

        public static Material Unlit(string name, string texture, Color color, string emissionMap = null, Color emission = default,
            float fogScale = 1f)
        {
            string key = "Unlit " + name;
            if (named.TryGetValue(key, out Material m) && m != null) return m;
            m = LoadOrCreate($"{MatDir}/{key}.mat", "Game/City Unlit");
            m.SetTexture("_MainTex", texture != null ? Texture(texture) : Texture2D.whiteTexture);
            m.SetColor("_Color", color);
            m.SetTexture("_EmissionMap", emissionMap != null ? Texture(emissionMap) : Texture2D.blackTexture);
            m.SetColor("_Emission", emission);
            m.SetFloat("_FogScale", fogScale);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            named[key] = m;
            return m;
        }

        public static Material Particle(string name, string texture, bool additive)
        {
            string key = "Particle " + name;
            if (named.TryGetValue(key, out Material m) && m != null) return m;
            m = LoadOrCreate($"{MatDir}/{key}.mat", additive ? "Legacy Shaders/Particles/Additive" : "Legacy Shaders/Particles/Alpha Blended");
            m.SetTexture("_MainTex", Texture(texture));
            m.SetColor("_TintColor", additive ? new Color(0.5f, 0.5f, 0.5f, 0.5f) : new Color(0.5f, 0.5f, 0.5f, 0.5f));
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            named[key] = m;
            return m;
        }

        private static Material LoadOrCreate(string path, string shader)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = Shader.Find(shader);
            return m;
        }

        // ------------------------------------------------------------------ textures

        public static Texture2D Texture(string name)
        {
            string path = $"{TexDir}/{name}.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) return tex;
            GenerateTextures();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        [MenuItem("Game Jam/City/Regenerate textures")]
        public static void GenerateTextures()
        {
            Directory.CreateDirectory(TexDir);
            Write("ConcreteDetail", 256, 256, true, Concrete);
            Write("AsphaltDetail", 512, 512, true, Asphalt);
            Write("TileDetail", 256, 256, true, Tiles);
            Write("MetalDetail", 256, 256, true, MetalTex);
            Write("BrickDetail", 256, 256, true, BrickTex);
            Write("FlatDetail", 32, 32, true, (x, y) => new Color(1f, 1f, 1f, 0.5f));
            Write("Glow", 128, 128, false, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * 2f;
                float a = Mathf.Exp(-d * d * 4.2f) * Mathf.Clamp01(1f - d);
                return new Color(1f, 1f, 1f, a);
            });
            Write("Beam", 64, 256, false, (x, y) =>
            {
                // Across (x): soft-edged cone with a brighter core; along (y): source at y = 1, fading out.
                float across = Mathf.Abs(x - 0.5f) * 2f;
                float edge = Mathf.Pow(Mathf.Clamp01(1f - across), 1.6f);
                float core = Mathf.Exp(-across * across * 10f) * 0.6f;
                float along = Mathf.SmoothStep(0f, 0.75f, y) * (1f - 0.4f * Mathf.SmoothStep(0.96f, 1f, y));
                float dust = 0.85f + 0.15f * Fbm(x * 6f, y * 18f, 3);
                return new Color(1f, 1f, 1f, Mathf.Clamp01((edge * 0.55f + core) * along * dust));
            });
            Write("Ripple", 64, 64, false, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * 2f;
                float ring = Mathf.Exp(-Mathf.Pow((d - 0.78f) / 0.07f, 2f));
                return new Color(1f, 1f, 1f, ring * Mathf.Clamp01(1f - d) * 3f);
            });
            Write("RainStreak", 16, 128, false, (x, y) =>
            {
                float across = Mathf.Exp(-Mathf.Pow((x - 0.5f) / 0.16f, 2f));
                float along = Mathf.Sin(y * Mathf.PI);
                return new Color(1f, 1f, 1f, across * along);
            });
            Write("Smoke", 128, 128, false, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * 2f;
                float n = Fbm(x * 4f + 3.1f, y * 4f + 7.7f, 4);
                float a = Mathf.Clamp01(1f - d) * Mathf.Clamp01(n * 1.6f - 0.25f);
                return new Color(1f, 1f, 1f, a * a);
            });
            Write("Splash", 32, 32, false, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.25f)) * 2f;
                float a = Mathf.Clamp01(1f - d) * (y < 0.6f ? 1f : 0f);
                return new Color(1f, 1f, 1f, a * a);
            });
            Write("SkyGradient", 4, 256, false, (x, y) =>
            {
                // Bottom: the city's own light in the haze (warm-grey); top: cold night.
                Color horizon = new Color(0.30f, 0.29f, 0.29f), mid = new Color(0.14f, 0.16f, 0.19f), top = new Color(0.045f, 0.055f, 0.07f);
                Color c = y < 0.35f ? Color.Lerp(horizon, mid, y / 0.35f) : Color.Lerp(mid, top, (y - 0.35f) / 0.65f);
                return c;
            });
            Write("WindowGrid", 256, 512, true, WindowGrid);
            Write("TowerAlbedo", 256, 512, true, (x, y) =>
            {
                float v = 0.75f + 0.25f * Fbm(x * 3f, y * 6f, 3);
                bool slab = Frac(y * 32f) < 0.18f;
                return new Color(v * (slab ? 0.8f : 1f), v * (slab ? 0.8f : 1f), v * (slab ? 0.82f : 1f), 1f);
            });
            Write("Grass", 64, 64, false, Grass);
            Write("Noise", 128, 128, true, (x, y) =>
            {
                float n = Hash(Mathf.Floor(x * 128f), Mathf.Floor(y * 128f));
                return new Color(n, n, n, 1f);
            });
            AssetDatabase.Refresh();
            ImportSettings();
        }

        private static void ImportSettings()
        {
            foreach (string name in new[] { "ConcreteDetail", "AsphaltDetail", "TileDetail", "MetalDetail", "BrickDetail", "FlatDetail",
                         "WindowGrid", "TowerAlbedo", "Noise" })
                Import(name, TextureWrapMode.Repeat, true);
            foreach (string name in new[] { "Glow", "Beam", "Ripple", "RainStreak", "Smoke", "Splash", "SkyGradient", "Grass" })
                Import(name, TextureWrapMode.Clamp, name != "SkyGradient");
        }

        private static void Import(string name, TextureWrapMode wrap, bool mips)
        {
            string path = $"{TexDir}/{name}.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.wrapMode = wrap;
            importer.mipmapEnabled = mips;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.textureCompression = TextureImporterCompression.Compressed;
            var ios = importer.GetPlatformTextureSettings("iPhone");
            ios.overridden = true;
            ios.format = TextureImporterFormat.ASTC_6x6;
            ios.maxTextureSize = 512;
            importer.SetPlatformTextureSettings(ios);
            importer.SaveAndReimport();
        }

        private delegate Color Pixel(float x, float y);

        private static void Write(string name, int w, int h, bool tile, Pixel pixel)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = pixel((x + 0.5f) / w, (y + 0.5f) / h);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes($"{TexDir}/{name}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        // ------------------------------------------------------------------ pixel recipes

        private static Color Concrete(float x, float y)
        {
            float broad = TileFbm(x, y, 3f, 4);
            float fine = TileFbm(x + 0.37f, y + 0.71f, 24f, 2);
            float stain = Mathf.SmoothStep(0.55f, 0.75f, TileFbm(x + 0.11f, y + 0.53f, 2f, 3));
            float v = 0.8f + 0.18f * broad + 0.06f * fine - 0.16f * stain;
            // Rain streaks: slightly darker vertical runs.
            float streak = Mathf.SmoothStep(0.6f, 0.9f, TileFbm(x * 1f + 0.2f, y * 0.08f, 12f, 2)) * 0.08f;
            v -= streak;
            float wet = 0.15f + 0.35f * stain;
            return new Color(v, v * 1.005f, v * 1.012f, wet);
        }

        private static Color Asphalt(float x, float y)
        {
            float grain = TileFbm(x, y, 64f, 2);
            float broad = TileFbm(x + 0.3f, y + 0.6f, 4f, 4);
            float v = 0.72f + 0.12f * grain + 0.14f * broad;
            // Cracks: thin dark lines along a noise isoline.
            float c = TileFbm(x + 0.81f, y + 0.27f, 5f, 4);
            float crack = Mathf.Clamp01(1f - Mathf.Abs(c - 0.5f) * 90f) * Mathf.SmoothStep(0.4f, 0.7f, TileFbm(x, y + 0.5f, 3f, 2));
            v *= 1f - crack * 0.55f;
            // Puddles: smooth blobs, darker and mirror-wet.
            float puddleField = TileFbm(x + 0.55f, y + 0.15f, 3f, 4);
            float puddle = Mathf.SmoothStep(0.58f, 0.64f, puddleField);
            v *= Mathf.Lerp(1f, 0.55f, puddle);
            float wet = Mathf.Lerp(0.35f + 0.15f * broad, 1f, puddle);
            return new Color(v, v, v * 1.02f, wet);
        }

        private static Color Tiles(float x, float y)
        {
            // 4×4 slabs per tile with dark joints and a few cracked or sunken ones.
            float gx = Frac(x * 4f), gy = Frac(y * 4f);
            float joint = Mathf.Min(Mathf.Min(gx, 1f - gx), Mathf.Min(gy, 1f - gy));
            float j = Mathf.SmoothStep(0.0f, 0.035f, joint);
            float cell = Hash(Mathf.Floor(x * 4f), Mathf.Floor(y * 4f));
            float v = (0.78f + 0.12f * cell + 0.08f * TileFbm(x, y, 16f, 2)) * Mathf.Lerp(0.45f, 1f, j);
            float wet = Mathf.Lerp(0.95f, 0.3f + 0.3f * cell, j);
            return new Color(v, v, v * 1.01f, wet);
        }

        private static Color MetalTex(float x, float y)
        {
            float broad = TileFbm(x, y, 4f, 4);
            float scratches = Mathf.Clamp01(1f - Mathf.Abs(TileFbm(x * 0.3f, y * 6f, 8f, 2) - 0.5f) * 40f) * 0.15f;
            float rust = Mathf.SmoothStep(0.55f, 0.8f, TileFbm(x + 0.4f, y + 0.9f, 5f, 4));
            float v = 0.82f + 0.15f * broad + scratches;
            return new Color(v * (1f + rust * 0.25f), v * (1f - rust * 0.05f), v * (1f - rust * 0.25f), 0.35f - rust * 0.25f);
        }

        private static Color BrickTex(float x, float y)
        {
            float rows = 16f, cols = 8f;
            float row = Mathf.Floor(y * rows);
            float bx = x * cols + (row % 2f) * 0.5f;
            float gx = Frac(bx), gy = Frac(y * rows);
            float mortar = Mathf.Min(Mathf.SmoothStep(0f, 0.06f, Mathf.Min(gx, 1f - gx)), Mathf.SmoothStep(0f, 0.12f, Mathf.Min(gy, 1f - gy)));
            float brick = Hash(Mathf.Floor(bx), row);
            float v = Mathf.Lerp(0.62f, 0.85f + 0.15f * brick, mortar) * (0.85f + 0.15f * TileFbm(x, y, 8f, 3));
            return new Color(v, v * 0.97f, v * 0.95f, 0.25f);
        }

        private static Color WindowGrid(float x, float y)
        {
            // 8 columns × 32 floors per tile. Most windows are dark; a few are lit (warm or cold TV-blue).
            float cols = 8f, rows = 32f;
            float cx = Mathf.Floor(x * cols), cy = Mathf.Floor(y * rows);
            float fx = Frac(x * cols), fy = Frac(y * rows);
            bool glass = fx > 0.22f && fx < 0.78f && fy > 0.25f && fy < 0.8f;
            if (!glass) return new Color(0f, 0f, 0f, 1f);
            float h = Hash(cx * 1.7f + 3f, cy * 2.3f + 11f);
            if (h > 0.9f)
            {
                float k = Mathf.Lerp(0.55f, 1f, Hash(cx, cy + 50f));
                bool cold = Hash(cx + 9f, cy) > 0.75f;
                Color c = cold ? new Color(0.45f, 0.6f, 0.8f) : new Color(1f, 0.72f, 0.42f);
                // Curtain shading: one side darker.
                float curtain = Mathf.Lerp(0.6f, 1f, Mathf.SmoothStep(0.3f, 0.7f, fx));
                return c * k * curtain;
            }
            float dim = 0.03f + 0.03f * h;
            return new Color(dim, dim * 1.05f, dim * 1.15f, 1f);
        }

        private static Color Grass(float x, float y)
        {
            float a = 0f;
            for (int i = 0; i < 9; i++)
            {
                float bx = 0.15f + 0.7f * Hash(i, 3f);
                float lean = (Hash(i, 7f) - 0.5f) * 0.5f;
                float height = 0.45f + 0.5f * Hash(i, 11f);
                float cx = bx + lean * y;
                float width = 0.035f * (1f - y / height);
                if (y < height && Mathf.Abs(x - cx) < width) a = 1f;
            }
            float shade = 0.6f + 0.4f * y;
            return new Color(0.42f * shade, 0.46f * shade, 0.36f * shade, a);
        }

        // ------------------------------------------------------------------ noise

        public static float Hash(float x, float y)
        {
            float h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        private static float Frac(float v) => v - Mathf.Floor(v);

        private static float ValueNoise(float x, float y, float period)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y);
            float fx = x - ix, fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
            float Wrap(float v) => period > 0f ? v - Mathf.Floor(v / period) * period : v;
            float a = Hash(Wrap(ix), Wrap(iy)), b = Hash(Wrap(ix + 1f), Wrap(iy));
            float c = Hash(Wrap(ix), Wrap(iy + 1f)), d = Hash(Wrap(ix + 1f), Wrap(iy + 1f));
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        // Tileable fBm over [0,1]²: `scale` cells across the tile.
        private static float TileFbm(float x, float y, float scale, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            float s = Mathf.Max(1f, Mathf.Round(scale));
            for (int o = 0; o < octaves; o++)
            {
                sum += ValueNoise(x * s, y * s, s) * amp;
                norm += amp;
                amp *= 0.5f;
                s *= 2f;
            }
            return sum / norm;
        }

        private static float Fbm(float x, float y, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f, f = 1f;
            for (int o = 0; o < octaves; o++)
            {
                sum += ValueNoise(x * f, y * f, 0f) * amp;
                norm += amp;
                amp *= 0.5f;
                f *= 2f;
            }
            return sum / norm;
        }
    }
}
