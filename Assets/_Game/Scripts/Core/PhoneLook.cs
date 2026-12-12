using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.SceneManagement;

// Phone look: an overcast, hazy grey-white mood. Muted colour, soft low contrast, milky shadows, and a
// pale grey haze the back of each room fades into, like a cloudy day outside. The cell key gets a faint
// pale glint so it can still be found on the wall. Against the grey, wood and the things the prisoner
// pushes read in warm natural colours: pine and honey crates, yellow-painted carts.
// The computer build keeps the original look; nothing in the scenes or the shared profile changes.
[DefaultExecutionOrder(310)]
public sealed class PhoneLook : MonoBehaviour
{
    private const float Exposure = 0.6f;         // shared profile: 0.8
    private const float Temperature = -2f;       // shared profile: -4
    private const float Saturation = -16f;       // shared profile: -10
    private const float Contrast = 8f;           // shared profile: 12
    // Trackballs (r, g, b tint around 1, w offset): shadows lifted into a milky grey, neutral whites.
    private static readonly Vector4 Lift = new Vector4(1f, 1f, 1.02f, 0.05f);
    private static readonly Vector4 Gamma = new Vector4(1f, 1f, 1.01f, 0.03f);
    private static readonly Vector4 Gain = new Vector4(1f, 1f, 1f, 0f);

    // The haze: light overcast grey, starting just in front of the hero's lane.
    private static readonly Color HazeColor = new Color(0.46f, 0.52f, 0.58f);
    private const float HazeStart = -1.6f;       // metres from the hero's lane (negative: in front of it)
    private const float HazeEnd = 10f;

    private static readonly Color GlintColor = new Color(1f, 0.9f, 0.72f);

    // Material name -> colour it is drawn with on the phone. Copies are made; the shared assets stay as they are.
    private static readonly (string name, Color color)[] Recolors =
    {
        ("Pine plank", new Color(0.9f, 0.58f, 0.24f)),            // crates, vegetable crate (grey-blue on PC)
        ("Mech _ crate wood", new Color(0.7f, 0.4f, 0.14f)),     // the low produce crate's slats
        ("Damp cardboard", new Color(0.66f, 0.50f, 0.30f)),
        ("Basket _ chipped steel tube", new Color(0.98f, 0.74f, 0.14f)),  // laundry cart frame: yellow paint
        ("Basket _ worn canvas", new Color(0.78f, 0.58f, 0.26f)),
        ("Grey laundry canvas", new Color(0.72f, 0.56f, 0.3f)),
        ("MaintenanceCart", new Color(1f, 0.84f, 0.56f)),
    };

    // With the phone camera further back the frame reaches under the cut-away floor, where the far outdoor
    // ground and the lower half of the sky backdrop showed as a pale grey band. The ground is hidden (the haze
    // turns it flat grey anyway) and the sky is lifted to start at the horizon, so windows still show it and
    // the cut under the floor is the dark background, like the cut above the rooms.
    private static readonly string[] Hidden = { "Yard ground" };
    private static readonly string[] Lifted = { "Sky haze" };

    private PostProcessProfile phoneProfile;
    private readonly System.Collections.Generic.List<Material> phoneMaterials = new();
    private Transform key;
    private Light glint;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!PhoneView.Active || mode != LoadSceneMode.Single || FindFirstObjectByType<PhoneLook>() != null)
            return;
        var go = new GameObject("Phone Look");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<PhoneLook>();
    }

    private void Start()
    {
        if (gameObject.scene.name == GameManager.MainScene)
            return;
        AddGrade();
        AddHaze();
        Recolor();
        CellEscape cell = FindFirstObjectByType<CellEscape>();
        if (cell != null && cell.Key != null)
            AddGlint(cell.Key);

        // The deeper phone view puts the inlet behind a thick layer of underwater fog.
        // Light the rim locally from the indicator, leaving the rest of the tunnel dark.
        var inlet = FindFirstObjectByType<WaterInletValve>();
        if (inlet != null)
        {
            var lamp = new GameObject("Inlet rim light").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.position = inlet.transform.position + new Vector3(-0.82f, 0.39f, -1.11f);
            lamp.color = GlintColor;
            lamp.type = LightType.Point;
            lamp.range = 3.6f;
            lamp.intensity = 6.5f;
            lamp.shadows = LightShadows.None;
            lamp.renderMode = LightRenderMode.ForcePixel;
        }
    }

    private void AddGrade()
    {
        Camera view = Camera.main;
        PostProcessLayer post = view != null ? view.GetComponent<PostProcessLayer>() : null;
        if (post == null)
            return;
        int layer = LowestLayer(post.volumeLayer.value);
        if (layer < 0)
            return;

        var profile = ScriptableObject.CreateInstance<PostProcessProfile>();
        phoneProfile = profile;
        profile.hideFlags = HideFlags.DontSave;
        var grade = profile.AddSettings<ColorGrading>();
        grade.enabled.Override(true);
        grade.postExposure.Override(Exposure);
        grade.temperature.Override(Temperature);
        grade.tint.Override(2f);
        grade.saturation.Override(Saturation);
        grade.contrast.Override(Contrast);
        grade.lift.Override(Lift);
        grade.gamma.Override(Gamma);
        grade.gain.Override(Gain);

        gameObject.layer = layer;
        var volume = gameObject.AddComponent<PostProcessVolume>();
        volume.isGlobal = true;
        volume.priority = 50f;
        volume.weight = 1f;
        volume.sharedProfile = profile;
    }

    private static void AddHaze()
    {
        Camera view = Camera.main;
        if (view == null)
            return;
        float lane = Mathf.Abs(view.transform.position.z);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = HazeColor;
        RenderSettings.fogStartDistance = lane + HazeStart;
        RenderSettings.fogEndDistance = lane + HazeEnd;
    }

    private void Recolor()
    {
        var copies = new System.Collections.Generic.Dictionary<Material, Material>();
        foreach (Renderer part in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (System.Array.IndexOf(Hidden, part.name) >= 0)
            {
                part.enabled = false;
                continue;
            }
            if (System.Array.IndexOf(Lifted, part.name) >= 0 && !part.isPartOfStaticBatch)
                part.transform.position += Vector3.up * (part.bounds.center.y - part.bounds.min.y);
            Material[] mats = part.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material source = mats[i];
                if (source == null || !source.HasProperty("_Color"))
                    continue;
                if (!copies.TryGetValue(source, out Material copy))
                {
                    copy = null;
                    foreach (var (name, color) in Recolors)
                    {
                        if (source.name != name)
                            continue;
                        copy = new Material(source) { name = source.name + " (phone)", color = color };
                        phoneMaterials.Add(copy);
                        break;
                    }
                    copies[source] = copy;
                }
                if (copy == null)
                    continue;
                mats[i] = copy;
                changed = true;
            }
            if (changed)
                part.sharedMaterials = mats;
        }
    }

    private void OnDestroy()
    {
        foreach (Material material in phoneMaterials)
            Destroy(material);
        if (phoneProfile == null)
            return;
        foreach (var setting in phoneProfile.settings)
            Destroy(setting);
        Destroy(phoneProfile);
    }

    private static int LowestLayer(int mask)
    {
        for (int i = 0; i < 32; i++)
            if ((mask & (1 << i)) != 0)
                return i;
        return -1;
    }

    private void AddGlint(Transform target)
    {
        key = target;
        var go = new GameObject("Key Glint");
        go.transform.SetParent(transform, false);
        glint = go.AddComponent<Light>();
        glint.type = LightType.Point;
        glint.color = GlintColor;
        glint.range = 0.8f;
        glint.shadows = LightShadows.None;
        glint.renderMode = LightRenderMode.ForcePixel;
    }

    private void LateUpdate()
    {
        // ZoneAtmosphere rewrites both distances at order 300. Compensate for
        // the phone camera's three extra metres only while submerged.
        var zone = ZoneAtmosphere.Instance;
        if (zone != null && zone.isActiveAndEnabled && zone.SewerBlend > 0.001f && zone.UnderwaterBlend > 0f)
        {
            float offset = 3f * zone.SewerBlend * zone.UnderwaterBlend;
            RenderSettings.fogStartDistance += offset;
            RenderSettings.fogEndDistance += offset;
        }

        if (glint == null)
            return;
        bool show = key != null && key.gameObject.activeInHierarchy;
        glint.enabled = show;
        if (!show)
            return;
        // In front of the key (towards the camera), breathing slowly so the eye catches it.
        glint.transform.position = key.position + new Vector3(0f, 0.05f, -0.3f);
        glint.intensity = 1.6f + 0.5f * Mathf.Sin(Time.time * 2.2f);
    }
}
