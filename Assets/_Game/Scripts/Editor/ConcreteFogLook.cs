using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

// "Concrete & Fog" look (see .studioigor/ART_BIBLE.md). Applies the shared post-processing
// profile, fog and ambient to the open scene. Gameplay objects are never touched.
public static class ConcreteFogLook
{
    public const string ProfilePath = "Assets/_Game/Art/Look/ConcreteFog_Post.asset";
    private const string ResourcesPath = "Packages/com.unity.postprocessing/PostProcessing/PostProcessResources.asset";
    private const string PostLayerName = "PostFX";

    // Fog and ambient: the far wall dissolves into a grey-blue haze, the floor still reads.
    public static readonly Color FogColor = new Color(0.20f, 0.225f, 0.24f);
    public static readonly Color AmbientSky = new Color(0.19f, 0.21f, 0.23f);
    public static readonly Color AmbientEquator = new Color(0.12f, 0.135f, 0.145f);
    public static readonly Color AmbientGround = new Color(0.045f, 0.05f, 0.055f);
    public static readonly Color Background = new Color(0.075f, 0.085f, 0.095f);
    public static readonly Color KeyCool = new Color(0.79f, 0.84f, 0.88f);

    [MenuItem("Tools/Look/Apply Concrete Fog To Open Scene")]
    public static void ApplyToOpenSceneMenu() => Debug.Log(ApplyToOpenScene());

    public static string ApplyToOpenScene()
    {
        PostProcessProfile profile = EnsureProfile();
        int layer = EnsureLayer();

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = FogColor;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = AmbientSky;
        RenderSettings.ambientEquatorColor = AmbientEquator;
        RenderSettings.ambientGroundColor = AmbientGround;

        SideViewCamera rig = Object.FindFirstObjectByType<SideViewCamera>();
        Camera cam = rig != null ? rig.GetComponent<Camera>() : Camera.main;
        if (cam == null)
            return "no camera";

        // Fog distances follow the camera's distance to the play lane, so every level gets the same depth falloff.
        float lane = Mathf.Abs(cam.transform.position.z);
        RenderSettings.fogStartDistance = lane + 1.5f;
        RenderSettings.fogEndDistance = lane + 14f;

        cam.backgroundColor = Background;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.allowHDR = true;

        var postLayer = cam.GetComponent<PostProcessLayer>();
        if (postLayer == null)
            postLayer = cam.gameObject.AddComponent<PostProcessLayer>();
        postLayer.Init(AssetDatabase.LoadAssetAtPath<PostProcessResources>(ResourcesPath));
        postLayer.volumeTrigger = cam.transform;
        postLayer.volumeLayer = 1 << layer;
        postLayer.antialiasingMode = PostProcessLayer.Antialiasing.SubpixelMorphologicalAntialiasing;
        postLayer.stopNaNPropagation = true;

        GameObject volumeObject = GameObject.Find("Look Volume");
        if (volumeObject == null)
            volumeObject = new GameObject("Look Volume");
        volumeObject.layer = layer;
        var volume = volumeObject.GetComponent<PostProcessVolume>();
        if (volume == null)
            volume = volumeObject.AddComponent<PostProcessVolume>();
        volume.isGlobal = true;
        volume.priority = 0f;
        volume.sharedProfile = profile;

        // Green-tinted fluorescent lights read as sickly against matte concrete: make them cool white.
        foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Color c = light.color;
            if (c.g > c.b && c.g > c.r + 0.05f)
            {
                Undo.RecordObject(light, "Concrete Fog light");
                light.color = KeyCool;
            }
        }

        EditorSceneManager.MarkSceneDirty(cam.gameObject.scene);
        return cam.gameObject.scene.name + ": look applied (fog " + RenderSettings.fogStartDistance.ToString("0.0") + ".." + RenderSettings.fogEndDistance.ToString("0.0") + ")";
    }

    // Matte concrete: weathered-surface materials lose most of their noise and turn cool grey.
    // Idempotent: colours keep their luminance and get the same tint every time.
    public static readonly Color ConcreteTint = new Color(0.95f, 1f, 1.07f);

    [MenuItem("Tools/Look/Apply Matte Concrete To Materials")]
    public static void ApplyMaterialsMenu() => Debug.Log(ApplyMaterials());

    public static string ApplyMaterials()
    {
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game/Art" }))
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (material == null || material.shader == null || material.shader.name != "Game Jam/Weathered Surface")
                continue;
            Color c = material.GetColor("_Color");
            float lum = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
            material.SetColor("_Color", new Color(lum * ConcreteTint.r, lum * ConcreteTint.g, lum * ConcreteTint.b, c.a));
            material.SetFloat("_Wear", 0.28f);
            material.SetFloat("_Relief", 0.006f);
            material.SetFloat("_DetailStrength", 0.14f);
            material.SetFloat("_Glossiness", Mathf.Min(material.GetFloat("_Glossiness"), 0.1f));
            EditorUtility.SetDirty(material);
            count++;
        }
        AssetDatabase.SaveAssets();
        return count + " weathered materials set to matte concrete";
    }

    // ---------- Signature techniques ----------

    private const string HazeTexturePath = "Assets/_Game/Art/Look/HazeGradient.png";
    private const string HazeMaterialPath = "Assets/_Game/Art/Look/Haze card.mat";
    private const string BarCookiePath = "Assets/_Game/Art/Look/BarCookie.png";

    // ---------- Lamp pool: fixture + dust beam + floor pool + wall wash + one cheap spot ----------
    // Fakes carry most of the look: long floors are one mesh and only get 4 pixel lights.

    private const string BeamMaterialPath = "Assets/_Game/Art/Look/Beam cool.mat";
    private const string PoolMaterialPath = "Assets/_Game/Art/Look/Floor pool cool.mat";
    private const string PoolTexturePath = "Assets/_Game/Art/Look/RadialPool.png";
    private const string WallWashPath = "Assets/_Game/Art/ServicePassage/Wall wash.mat";
    private const string IronPath = "Assets/_Game/Art/EnvironmentKit/Materials/Iron.mat";
    private const string BulbPath = "Assets/_Game/Art/EnvironmentKit/Materials/Bulb.mat";

    public static GameObject PlaceLampPool(string name, Vector3 lamp, float floorY, float backWallZ, float strength)
    {
        GameObject root = GameObject.Find(name);
        if (root != null)
            Object.DestroyImmediate(root);
        root = new GameObject(name);
        root.transform.position = lamp;

        // Fixture: a dark conical shade on a short rod with a bright bulb (bloom catches it).
        MakePart(PrimitiveType.Cylinder, "Rod", root.transform, new Vector3(0f, 0.35f, 0f), new Vector3(0.025f, 0.35f, 0.025f), Quaternion.identity, IronPath);
        MakePart(PrimitiveType.Cylinder, "Shade", root.transform, new Vector3(0f, 0.02f, 0f), new Vector3(0.42f, 0.06f, 0.42f), Quaternion.identity, IronPath);
        MakePart(PrimitiveType.Sphere, "Bulb", root.transform, new Vector3(0f, -0.06f, 0f), new Vector3(0.14f, 0.1f, 0.14f), Quaternion.identity, BulbPath);

        float length = lamp.y - floorY + 0.25f;
        GameObject beam = MakePart(PrimitiveType.Cube, "Dust beam", root.transform, new Vector3(0f, -length * 0.5f + 0.05f, 0f),
            new Vector3(length * 1.05f, length * 1.05f, length), Quaternion.LookRotation(Vector3.down, Vector3.forward), null);
        beam.GetComponent<MeshRenderer>().sharedMaterial = EnsureBeamMaterial(strength);

        GameObject pool = MakePart(PrimitiveType.Quad, "Floor pool", root.transform, new Vector3(0f, floorY - lamp.y + 0.012f, 0f),
            new Vector3(length * 1.25f, length * 0.8f, 1f), Quaternion.Euler(90f, 0f, 0f), null);
        pool.GetComponent<MeshRenderer>().sharedMaterial = EnsurePoolMaterial();

        GameObject wash = MakePart(PrimitiveType.Quad, "Wall wash", root.transform, new Vector3(0f, -length * 0.45f, backWallZ - lamp.z - 0.06f),
            new Vector3(length * 1.1f, length * 1.05f, 1f), Quaternion.identity, WallWashPath);

        var spot = new GameObject("Spot").AddComponent<Light>();
        spot.transform.SetParent(root.transform, false);
        spot.transform.localPosition = new Vector3(0f, -0.1f, 0f);
        spot.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        spot.type = LightType.Spot;
        spot.color = KeyCool;
        spot.intensity = 2.2f * strength;
        spot.range = length + 1.5f;
        spot.spotAngle = 70f;
        spot.shadows = LightShadows.None;
        return root;
    }

    // Dust beam + floor pool under an existing downward lamp (floor found by a raycast).
    public static string AddBeamUnder(Light lamp)
    {
        Transform old = lamp.transform.Find("Look beam");
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
        Vector3 origin = lamp.transform.position;
        if (!Physics.Raycast(origin + Vector3.down * 0.2f, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore))
            return lamp.name + ": no floor";
        float length = origin.y - hit.point.y + 0.2f;
        var group = new GameObject("Look beam").transform;
        group.SetParent(lamp.transform, false);
        group.position = origin;
        group.rotation = Quaternion.identity;
        group.localScale = new Vector3(1f / lamp.transform.lossyScale.x, 1f / lamp.transform.lossyScale.y, 1f / lamp.transform.lossyScale.z);
        GameObject beam = MakePart(PrimitiveType.Cube, "Dust beam", group, new Vector3(0f, -length * 0.5f + 0.05f, 0f),
            new Vector3(length * 1.05f, length * 1.05f, length), Quaternion.LookRotation(Vector3.down, Vector3.forward), null);
        beam.GetComponent<MeshRenderer>().sharedMaterial = EnsureBeamMaterial(1f);
        GameObject pool = MakePart(PrimitiveType.Quad, "Floor pool", group, new Vector3(0f, hit.point.y - origin.y + 0.012f, 0f),
            new Vector3(length * 1.2f, length * 0.75f, 1f), Quaternion.Euler(90f, 0f, 0f), null);
        pool.GetComponent<MeshRenderer>().sharedMaterial = EnsurePoolMaterial();
        return lamp.name + ": beam " + length.ToString("0.0") + " m";
    }

    private static GameObject MakePart(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Quaternion rotation, string materialPath)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPos;
        part.transform.rotation = rotation;
        part.transform.localScale = scale;
        var renderer = part.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (materialPath != null)
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        return part;
    }

    private static Material EnsureBeamMaterial(float strength)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(BeamMaterialPath);
        if (material != null)
            return material; // tuned as an asset after creation
        material = new Material(Shader.Find("Game Jam/Dust in lamplight"));
        material.SetColor("_Color", new Color(0.78f, 0.85f, 0.93f, 1f));
        material.SetFloat("_Intensity", 2.2f);
        material.SetFloat("_NoiseStrength", 0.5f);
        material.SetFloat("_Drift", 0.18f);
        AssetDatabase.CreateAsset(material, BeamMaterialPath);
        return material;
    }

    private static Material EnsurePoolMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(PoolMaterialPath);
        if (material != null)
            return material;
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = x / (size - 1f) * 2f - 1f, v = y / (size - 1f) * 2f - 1f;
            float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)), 1.6f);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        System.IO.File.WriteAllBytes(PoolTexturePath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(PoolTexturePath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(PoolTexturePath);
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
        material = new Material(Shader.Find("Game Jam/Additive glare"));
        material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(PoolTexturePath));
        material.SetColor("_Color", new Color(0.62f, 0.68f, 0.75f, 0.32f));
        AssetDatabase.CreateAsset(material, PoolMaterialPath);
        return material;
    }

    // Layered haze: a soft vertical gradient card in front of the back wall (lighter up high),
    // so the play lane always sits on a lighter background than the hero.
    public static GameObject PlaceHazeCard(string name, Vector3 center, Vector2 size, float strength)
    {
        Material material = EnsureHazeMaterial();
        GameObject card = GameObject.Find(name);
        if (card == null)
        {
            card = GameObject.CreatePrimitive(PrimitiveType.Quad);
            card.name = name;
            Object.DestroyImmediate(card.GetComponent<Collider>());
        }
        card.transform.position = center;
        card.transform.rotation = Quaternion.identity;
        card.transform.localScale = new Vector3(size.x, size.y, 1f);
        var renderer = card.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        // Strength lives in the shared material (property blocks are not saved with the scene).
        renderer.SetPropertyBlock(null);
        material.SetColor("_TintColor", new Color(FogColor.r * 1.6f, FogColor.g * 1.6f, FogColor.b * 1.6f, 0.5f * strength));
        EditorUtility.SetDirty(material);
        return card;
    }

    private static Material EnsureHazeMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(HazeMaterialPath);
        if (material != null)
            return material;
        const int w = 4, h = 128;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        {
            float t = y / (h - 1f);
            // Clear at the floor, densest a little above head height, fading under the ceiling.
            float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.6f, t)) * Mathf.SmoothStep(1f, 0.55f, Mathf.InverseLerp(0.75f, 1f, t));
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        System.IO.File.WriteAllBytes(HazeTexturePath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(HazeTexturePath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(HazeTexturePath);
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();

        material = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended"));
        material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(HazeTexturePath));
        material.SetColor("_TintColor", new Color(0.32f, 0.36f, 0.38f, 0.5f));
        AssetDatabase.CreateAsset(material, HazeMaterialPath);
        return material;
    }

    // Bar shadow: a spot cookie of vertical bars — the "under control" motif on floor and wall.
    public static void ApplyBarCookie(Light light, int bars)
    {
        Undo.RecordObject(light, "Bar cookie");
        light.cookie = EnsureBarCookie(bars);
        light.shadows = LightShadows.Soft;
    }

    // Signature 3: a barred window's light falling across the back wall and floor. A dedicated,
    // always-pixel spot with a hard window cookie, so the bars read even with several lights around.
    public static Light PlaceWindowBars(string name, Vector3 from, Vector3 at, float intensity, int bars)
    {
        GameObject old = GameObject.Find(name);
        if (old != null)
            Object.DestroyImmediate(old);
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, name);
        go.transform.position = from;
        go.transform.rotation = Quaternion.LookRotation(at - from);
        var light = go.AddComponent<Light>();
        light.type = LightType.Spot;
        light.color = KeyCool;
        light.intensity = intensity;
        light.range = Vector3.Distance(from, at) * 1.6f;
        light.spotAngle = 44f;
        light.renderMode = LightRenderMode.ForcePixel;
        light.shadows = LightShadows.Hard;
        light.shadowStrength = 0.9f;
        light.cookie = EnsureWindowCookie(bars);
        return light;
    }

    private static Texture2D EnsureWindowCookie(int bars)
    {
        string path = "Assets/_Game/Art/Look/WindowCookie_" + bars + ".png";
        // Always regenerated in place (cheap), so a fix to the pattern reaches the existing asset.
        const int size = 512;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = x / (size - 1f), v = y / (size - 1f);
            // Window opening: a tall rectangle with slightly soft edges.
            float window = Edge(u, 0.24f, 0.76f, 0.012f) * Edge(v, 0.12f, 0.88f, 0.012f);
            // Vertical bars, evenly across the opening, plus one crossbar a third from the top.
            float phase = Mathf.Repeat((u - 0.24f) / 0.52f * bars, 1f);
            float vertical = 1f - Step(0.74f, 0.84f, Mathf.Abs(phase - 0.5f) * 2f);
            float cross = 1f - Edge(v, 0.62f, 0.66f, 0.006f);
            float value = window * vertical * cross;
            tex.SetPixel(x, y, new Color(value, value, value, value));
        }
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.alphaSource = TextureImporterAlphaSource.FromGrayScale;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static float Edge(float t, float lo, float hi, float soft) =>
        Step(lo - soft, lo + soft, t) * (1f - Step(hi - soft, hi + soft, t));

    // Shader-style smoothstep edge (Mathf.SmoothStep interpolates between its first two arguments instead).
    private static float Step(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static Texture2D EnsureBarCookie(int bars)
    {
        string path = BarCookiePath.Replace(".png", "_" + bars + ".png");
        // Always regenerated in place (cheap), so a fix to the pattern reaches the existing asset.
        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = x / (size - 1f) * 2f - 1f, v = y / (size - 1f) * 2f - 1f;
            float radial = 1f - Step(0.55f, 1f, Mathf.Sqrt(u * u + v * v));
            float phase = Mathf.Repeat((u + 1f) * 0.5f * bars, 1f);
            // Dark band around each bar edge of the cell (phase near 0/1), lit gap in between.
            float bar = Mathf.Lerp(1f, 0.08f, Step(0.74f, 0.86f, Mathf.Abs(phase - 0.5f) * 2f));
            float value = radial * bar;
            tex.SetPixel(x, y, new Color(value, value, value, value));
        }
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.alphaSource = TextureImporterAlphaSource.FromGrayScale;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static int EnsureLayer()
    {
        int existing = LayerMask.NameToLayer(PostLayerName);
        if (existing >= 0)
            return existing;
        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");
        for (int i = 8; i < layers.arraySize; i++)
        {
            SerializedProperty slot = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(slot.stringValue))
            {
                slot.stringValue = PostLayerName;
                tagManager.ApplyModifiedProperties();
                return i;
            }
        }
        throw new System.InvalidOperationException("No free layer for " + PostLayerName);
    }

    // Creates the shared profile once; after that it is tuned as an asset (one place for all levels).
    public static PostProcessProfile EnsureProfile()
    {
        var profile = AssetDatabase.LoadAssetAtPath<PostProcessProfile>(ProfilePath);
        if (profile != null)
            return profile;

        System.IO.Directory.CreateDirectory("Assets/_Game/Art/Look");
        profile = ScriptableObject.CreateInstance<PostProcessProfile>();
        AssetDatabase.CreateAsset(profile, ProfilePath);

        var grading = profile.AddSettings<ColorGrading>();
        grading.gradingMode.Override(GradingMode.HighDefinitionRange);
        grading.tonemapper.Override(Tonemapper.Neutral); // ACES crushed the dark levels 4x
        grading.postExposure.Override(0.8f);
        grading.temperature.Override(-4f);
        grading.tint.Override(4f);
        grading.saturation.Override(-22f);
        grading.contrast.Override(12f);
        grading.lift.Override(new Vector4(0.96f, 1f, 1.03f, 0f));
        grading.gamma.Override(new Vector4(0.98f, 1f, 1.02f, 0f));
        grading.gain.Override(new Vector4(1f, 1f, 0.99f, 0f));

        var bloom = profile.AddSettings<Bloom>();
        bloom.intensity.Override(1.4f);
        bloom.threshold.Override(1.05f);
        bloom.softKnee.Override(0.6f);
        bloom.diffusion.Override(7.5f);

        var ao = profile.AddSettings<AmbientOcclusion>();
        ao.mode.Override(AmbientOcclusionMode.MultiScaleVolumetricObscurance);
        ao.intensity.Override(0.55f);
        ao.thicknessModifier.Override(1.2f);
        ao.color.Override(new Color(0.02f, 0.025f, 0.03f));

        var vignette = profile.AddSettings<Vignette>();
        vignette.intensity.Override(0.26f);
        vignette.smoothness.Override(0.45f);
        vignette.color.Override(new Color(0.01f, 0.012f, 0.016f));

        var grain = profile.AddSettings<Grain>();
        grain.intensity.Override(0.16f);
        grain.size.Override(0.9f);
        grain.lumContrib.Override(0.7f);

        EditorUtility.SetDirty(profile);
        foreach (var setting in profile.settings)
        {
            setting.name = setting.GetType().Name;
            AssetDatabase.AddObjectToAsset(setting, profile);
        }
        AssetDatabase.SaveAssets();
        return profile;
    }
}
