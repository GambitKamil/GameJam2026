using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Depth layers for a side-view level (art bible, "Depth layers"): opens the back wall into barred
// windows and builds what is seen through them — a lower hall with columns, a catwalk and people
// walking, the prison yard with blocks, towers and sweeping searchlights, the haze sky — plus a dark
// foreground layer and dust. Visual only: nothing here has a collider or touches gameplay objects;
// a back wall with a collider only loses its renderer, the collider stays where it was.
public static class DepthLayers
{
    private const string Folder = "Assets/_Game/Art/Depth/";
    private const string RootName = "Depth Layers";
    private static readonly Color FarHaze = new Color(0.30f, 0.345f, 0.37f);

    public sealed class Section
    {
        public float fromX, toX;          // the stretch of back wall to open up
        public float floorY = 0f;         // walking floor
        public string[] wallNames = { "Back wall" };
        public string[] washNames = { "Wall wash" };
        public bool openColliderWalls;    // hide the renderer of walls that carry a collider (the collider stays)
        public bool sceneMaterial;        // solid parts keep the wall's own material
        public float bayWidth = 3.7f;     // long walls are cut into bays this wide
        public float sill = 0.95f;        // window bottom above the wall's foot
        public float lintelGap = 0.45f;   // wall left above the window
        public float barStep = 0.24f;
        public bool hall = true;          // lower hall behind the windows
        public bool yard;                 // prison yard, towers, sky
        public bool cutHaze = true;       // move the level's haze card behind the windows
        public bool keepClearOfProps = true;   // no window where something hangs on the wall
        public int lightEvery = 2;        // a window light on every n-th window
        public int maxLights = 4;
        public bool foreground = true;    // dark pipe, columns and chains between camera and lane
        public bool clearDecor;           // pure dressing in front of an opening is hidden instead of blocking it
        public bool turbines;             // a fan hall behind the wall instead of the lower hall
        public bool cutHazeAtWindows;     // cut the haze card only at the openings, not along the whole stretch
        public readonly List<Vector2> opened = new List<Vector2>();
    }

    [MenuItem("Tools/Look/Depth Layers: Build For Open Scene")]
    private static void Menu() => Debug.Log(BuildForOpenScene());

    // Per-level settings: which wall is opened and what is behind it.
    public static string BuildForOpenScene()
    {
        string scene = EditorSceneManager.GetActiveScene().name;
        Section[] sections;
        float farClip;
        switch (scene)
        {
            case "Corridor":
                sections = new[]
                {
                    // Cell block stretch: the long collider wall is cut into bays around the door and signs.
                    new Section { fromX = 4f, toX = 33.5f, openColliderWalls = true, sceneMaterial = true, sill = 1.75f, lintelGap = 0.35f, lightEvery = 1, maxLights = 2 },
                    new Section { fromX = 37.5f, toX = 77.5f, keepClearOfProps = false },   // approved look-dev stretch
                };
                farClip = 160f;
                break;
            case "Kitchen":
                // High windows under the ceiling over the shelves; the yard and its searchlights behind.
                sections = new[]
                {
                    new Section
                    {
                        fromX = 1f, toX = 44f, wallNames = new[] { "Back plaster beyond service door", "Concrete rear wall" },
                        openColliderWalls = true, sceneMaterial = true, bayWidth = 3.2f, sill = 2.3f, lintelGap = 0.3f, foreground = false,
                        barStep = 0.2f, hall = false, yard = true, cutHaze = false, lightEvery = 3, maxLights = 2,
                    },
                };
                farClip = 200f;
                break;
            case "Kitchen_Ventilation":
                // The service corridor's back wall becomes intake grilles onto the fan hall: giant rotors
                // turning against back-lit discs, their blade shadows sweeping the corridor floor.
                sections = new[]
                {
                    new Section
                    {
                        fromX = -1.5f, toX = 31f, openColliderWalls = true, sceneMaterial = true, bayWidth = 2f,
                        sill = 1.6f, lintelGap = 0.45f, barStep = 0.24f, hall = false, turbines = true,
                        clearDecor = true, cutHazeAtWindows = true, maxLights = 0, foreground = false,
                    },
                };
                farClip = 80f;
                break;
            default:
                return "depth layers: no settings for scene " + scene;
        }
        string report = Build(sections);
        Camera cam = Object.FindFirstObjectByType<SideViewCamera>()?.GetComponent<Camera>();
        if (cam != null)
        {
            Undo.RecordObject(cam, "Far clip");
            cam.farClipPlane = farClip;
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        return scene + " " + report;
    }

    public static string Build(params Section[] sections)
    {
        GameObject old = GameObject.Find(RootName);
        if (old != null)
        {
            var record = old.GetComponent<DepthLayersRecord>();
            if (record != null)
                foreach (Renderer r in record.hidden)
                    if (r != null)
                    {
                        Undo.RecordObject(r, "Show mark");
                        r.enabled = true;
                    }
            RestoreHaze(old.transform);
            Object.DestroyImmediate(old);
        }
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Depth layers");
        root.AddComponent<DepthLayersRecord>();
        var bays = new GameObject("Window bays").transform;
        bays.SetParent(root.transform, false);

        // A rebuild starts from closed walls and all washes visible.
        foreach (Section s in sections)
            foreach (Renderer r in WallsAndWashes(s))
            {
                Undo.RecordObject(r, "Close back wall");
                r.enabled = true;
            }

        string report = "";
        Section hallSpan = null, yardSpan = null, all = null;
        foreach (Section s in sections)
        {
            var windows = new List<Transform>();
            OpenBackWall(s, root.transform, bays, windows);
            report += windows.Count + " windows over x " + s.fromX + ".." + s.toX + "; ";
            BuildWindowLight(s, root.transform, windows);
            BuildDust(s, root.transform);
            if (s.turbines)
            {
                BuildTurbines(s, root.transform, windows);
                BuildServiceDressing(s, root.transform);
            }
            if (s.hall) hallSpan = Span(hallSpan, s);
            if (s.yard) yardSpan = Span(yardSpan, s);
            if (s.foreground) all = Span(all, s);
        }
        if (hallSpan != null) BuildHall(hallSpan, root.transform);
        if (yardSpan != null)
        {
            BuildYard(yardSpan, root.transform);
            BuildSky(yardSpan, root.transform);
        }
        CutHaze(sections, root.transform);
        if (sections.Any(x => x.foreground))
            BuildForeground(all, root.transform);
        return report;
    }

    private static Section Span(Section acc, Section s)
    {
        if (acc == null)
            return new Section { fromX = s.fromX, toX = s.toX, floorY = s.floorY };
        acc.fromX = Mathf.Min(acc.fromX, s.fromX);
        acc.toX = Mathf.Max(acc.toX, s.toX);
        return acc;
    }

    private static IEnumerable<Renderer> WallsAndWashes(Section s)
    {
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool wall = System.Array.IndexOf(s.wallNames, r.name) >= 0, wash = System.Array.IndexOf(s.washNames, r.name) >= 0;
            if (!wall && !wash || r.transform.root.name == RootName)
                continue;
            if (wall && r.GetComponent<Collider>() != null && !s.openColliderWalls)
                continue;
            Bounds b = r.bounds;
            if (b.max.x < s.fromX || b.min.x > s.toX)
                continue;
            yield return r;
        }
    }

    // ---------- Layer 3: back wall with barred windows ----------

    private static void OpenBackWall(Section s, Transform root, Transform bays, List<Transform> windows)
    {
        Material concrete = Load<Material>("Assets/_Game/Art/Kitchen/Damp concrete.mat");
        Material iron = Load<Material>("Assets/_Game/Art/EnvironmentKit/Materials/Iron.mat");
        var washes = new List<Renderer>();
        var walls = new List<Renderer>();
        foreach (Renderer r in WallsAndWashes(s))
            (System.Array.IndexOf(s.washNames, r.name) >= 0 ? washes : walls).Add(r);

        foreach (Renderer r in walls)
        {
            Bounds b = r.bounds;
            Material wall = s.sceneMaterial || concrete == null ? r.sharedMaterial : concrete;
            int n = Mathf.Max(1, Mathf.RoundToInt(b.size.x / s.bayWidth));
            float w = b.size.x / n;
            var cuts = new List<int>();
            var marks = new List<Renderer>();
            for (int i = 0; i < n; i++)
            {
                var seg = new Bounds(new Vector3(b.min.x + w * (i + 0.5f), b.center.y, b.center.z), new Vector3(w, b.size.y, b.size.z));
                // Wall, window, wall... Single-bay segments (the look-dev stretch) alternate along the
                // section; a long wall cut into bays opens every clear bay that has solid wall on its left.
                bool turn = n > 1 ? !cuts.Contains(i - 1) : Mathf.FloorToInt((seg.center.x - s.fromX) / w) % 2 == 0;
                bool window = turn && seg.center.x > s.fromX && seg.center.x < s.toX
                              && !(s.keepClearOfProps && Blocked(Opening(s, seg), walls, washes, marks, s.clearDecor));
                if (window)
                    cuts.Add(i);
            }
            if (cuts.Count == 0)
                continue;
            Undo.RecordObject(r, "Open back wall");
            r.enabled = false;
            foreach (Renderer mark in marks)
            {
                Undo.RecordObject(mark, "Hide mark");
                mark.enabled = false;
                root.GetComponent<DepthLayersRecord>().hidden.Add(mark);
            }
            for (int i = 0; i < n; i++)
            {
                var seg = new Bounds(new Vector3(b.min.x + w * (i + 0.5f), b.center.y, b.center.z), new Vector3(w, b.size.y, b.size.z));
                if (cuts.Contains(i))
                {
                    windows.Add(Window(bays, seg, s, wall, iron));
                    s.opened.Add(new Vector2(seg.min.x, seg.max.x));
                    // A wall wash would veil the opening; it stays only over solid wall.
                    foreach (Renderer wash in washes)
                        if (wash.enabled && Mathf.Min(wash.bounds.max.x, seg.max.x) - Mathf.Max(wash.bounds.min.x, seg.min.x) > 0.4f)
                        {
                            Undo.RecordObject(wash, "Hide wash");
                            wash.enabled = false;
                        }
                }
                else
                {
                    var solid = Part(PrimitiveType.Cube, "Wall bay", bays, seg.center, seg.size, wall);
                    solid.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    solid.GetComponent<MeshRenderer>().receiveShadows = true;
                }
            }
        }
    }

    private static Bounds Opening(Section s, Bounds seg)
    {
        float sill = seg.min.y + s.sill, lintel = seg.max.y - s.lintelGap;
        return new Bounds(new Vector3(seg.center.x, (sill + lintel) * 0.5f, seg.min.z - 0.3f),
                          new Vector3(seg.size.x - 0.2f, lintel - sill, seg.size.z + 0.6f));
    }

    // Something hangs on the wall in front of this opening (door, sign, valve, shelf, hood): keep it
    // solid. Pipes and cables running along the wall, their brackets and see-through cards may pass in
    // front of a window; flat marks on the wall (cracks, stains, joints) go with the opened plaster.
    private static readonly string[] PipeHardware = { "Bracket", "Pipe saddle", "Flange", "Pipe clamp", "Wall pipe anchor" };

    private static bool Blocked(Bounds opening, List<Renderer> walls, List<Renderer> washes, List<Renderer> marks, bool clearDecor)
    {
        var found = new List<Renderer>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || r is ParticleSystemRenderer || r is SkinnedMeshRenderer || walls.Contains(r) || washes.Contains(r))
                continue;
            if (r.transform.root.name == RootName || r.name.StartsWith("Look Haze"))
                continue;
            Bounds b = r.bounds;
            if (!b.Intersects(opening))
                continue;
            Material m = r.sharedMaterial;
            if (m != null && m.renderQueue >= 3000 && b.center.z < opening.min.z + 0.4f)
                continue;   // light and haze cards in the room
            if (b.size.x > 2.5f && b.size.y < 0.6f || b.size.y < 0.6f && b.size.z < 0.6f && b.size.x > 1.5f)
                continue;   // a pipe, cable or conduit along the wall
            if (System.Array.IndexOf(PipeHardware, r.name) >= 0)
                continue;
            if (Mathf.Min(b.size.z, Mathf.Min(b.size.x, b.size.y)) < 0.03f && b.size.x < 1.2f && b.center.z > opening.max.z - 1.2f)
            {
                found.Add(r);   // a flat mark on the wall
                continue;
            }
            if (clearDecor && IsDecor(r))
            {
                found.Add(r);   // dressing only: it goes with the opened wall
                continue;
            }
            return true;
        }
        marks.AddRange(found);
        return false;
    }

    // No script on it or above it, no collider, no light: the renderer is set dressing, safe to hide.
    private static bool IsDecor(Renderer r)
    {
        if (r.GetComponent<Collider>() != null || r.GetComponentInChildren<Light>(true) != null)
            return false;
        for (Transform t = r.transform; t != null; t = t.parent)
            if (t.GetComponent<MonoBehaviour>() != null)
                return false;
        return true;
    }

    private static Transform Window(Transform parent, Bounds seg, Section s, Material wall, Material iron)
    {
        var bay = new GameObject("Window bay " + seg.center.x.ToString("0.#")).transform;
        bay.SetParent(parent, false);
        bay.position = new Vector3(seg.center.x, seg.min.y, seg.center.z);
        float w = seg.size.x, d = seg.size.z, top = seg.size.y, sill = s.sill, lintel = top - s.lintelGap;
        Part(PrimitiveType.Cube, "Sill wall", bay, new Vector3(0f, sill * 0.5f, 0f), new Vector3(w, sill, d), wall, true);
        Part(PrimitiveType.Cube, "Lintel", bay, new Vector3(0f, (lintel + top) * 0.5f, 0f), new Vector3(w, top - lintel, d), wall, true);
        float post = Mathf.Min(0.32f, w * 0.18f);
        Part(PrimitiveType.Cube, "Post L", bay, new Vector3(-w * 0.5f + post * 0.5f, (sill + lintel) * 0.5f, 0f), new Vector3(post, lintel - sill, d), wall, true);
        Part(PrimitiveType.Cube, "Post R", bay, new Vector3(w * 0.5f - post * 0.5f, (sill + lintel) * 0.5f, 0f), new Vector3(post, lintel - sill, d), wall, true);
        Part(PrimitiveType.Cube, "Sill ledge", bay, new Vector3(0f, sill + 0.03f, -d * 0.5f - 0.05f), new Vector3(w - 2f * post, 0.06f, 0.14f), wall, true);
        float open = w - 2f * post;
        int bars = Mathf.Max(2, Mathf.RoundToInt(open / s.barStep));
        for (int i = 1; i < bars; i++)
            Part(PrimitiveType.Cube, "Bar", bay, new Vector3(-open * 0.5f + open * i / bars, (sill + lintel) * 0.5f, 0f), new Vector3(0.035f, lintel - sill, 0.035f), iron, true);
        Part(PrimitiveType.Cube, "Cross bar", bay, new Vector3(0f, sill + (lintel - sill) * 0.62f, 0f), new Vector3(open, 0.05f, 0.05f), iron, true);
        // The bay is part of the room: it casts the bar shadows of the window light.
        foreach (MeshRenderer r in bay.GetComponentsInChildren<MeshRenderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
        }
        return bay;
    }

    // ---------- Layer 4: the lower hall seen through the windows ----------

    private static void BuildHall(Section s, Transform root)
    {
        var hall = new GameObject("Middle layer - lower hall").transform;
        hall.SetParent(root, false);
        float floor = s.floorY - 0.8f;
        float x0 = s.fromX - 12f, x1 = s.toX + 12f, len = x1 - x0, mid = (x0 + x1) * 0.5f;
        // Dark shapes against a bright far wall: the hall reads as silhouettes, not as a grey plane.
        Material dark = Silhouette("Hall dark", new Color(0.03f, 0.035f, 0.04f), 8f, 40f, 0.3f, floor + 0.8f, floor - 0.4f, 0.35f);
        Material mid1 = Silhouette("Hall mid", new Color(0.05f, 0.058f, 0.064f), 8f, 40f, 0.35f, floor + 0.8f, floor - 0.4f, 0.4f);
        Material farWall = Silhouette("Hall far wall", new Color(0.055f, 0.062f, 0.068f), 8f, 40f, 0.25f, floor + 1f, floor - 0.4f, 0.3f);
        farWall.SetColor("_WindowColor", new Color(0.52f, 0.6f, 0.66f, 1f));
        farWall.SetVector("_WindowGrid", new Vector4(0.9f, 0.75f, 0f, 0f));
        farWall.SetFloat("_WindowFill", 0.86f);
        farWall.SetVector("_PaneSize", new Vector4(0.86f, 0.88f, 0f, 0f));

        Part(PrimitiveType.Cube, "Hall floor", hall, new Vector3(mid, floor - 0.1f, 7.5f), new Vector3(len, 0.2f, 10f), dark);
        // The hall's far wall: a glass curtain of lit panes filling the windows — the brightest layer.
        Part(PrimitiveType.Cube, "Hall far wall", hall, new Vector3(mid, floor + 5f, 12.4f), new Vector3(len + 20f, 12f, 0.4f), farWall);
        // Columns carrying the roof, and a beam line high up.
        for (float x = x0; x <= x1; x += 8f)
            Part(PrimitiveType.Cube, "Column", hall, new Vector3(x, floor + 5f, 9f), new Vector3(0.6f, 10f, 0.6f), dark);
        Part(PrimitiveType.Cube, "Roof beam", hall, new Vector3(mid, floor + 3.9f, 9f), new Vector3(len, 0.45f, 0.4f), dark);
        // A catwalk across the hall with a railing, half way up.
        float walkY = floor + 2.2f;
        Part(PrimitiveType.Cube, "Catwalk", hall, new Vector3(mid, walkY, 6.5f), new Vector3(len, 0.12f, 1.1f), dark);
        Part(PrimitiveType.Cube, "Catwalk rail", hall, new Vector3(mid, walkY + 1f, 6f), new Vector3(len, 0.05f, 0.05f), dark);
        for (float x = x0; x <= x1; x += 2f)
            Part(PrimitiveType.Cube, "Rail post", hall, new Vector3(x, walkY + 0.5f, 6f), new Vector3(0.05f, 1f, 0.05f), dark);
        // Hanging lamps over the hall floor: an emissive bulb and a soft additive cone (no real light).
        for (float x = x0 + 4f; x <= x1; x += 16f)
            HallLamp(hall, new Vector3(x, floor + 3.4f, 8f), floor);

        // A column of prisoners led by a warden, slowly crossing the hall (background life).
        Column(hall, "Prisoner column", new Vector3(mid - 2f, floor, 11.2f), 7, 0.55f, x0, x1, 0.75f, dark);
        Column(hall, "Warden on the catwalk", new Vector3(mid + 6f, walkY, 6.6f), 1, 0f, x0, x1, -0.6f, dark, 1.2f);

        // Signal lamp on a column: blinks red.
        var lampGo = Part(PrimitiveType.Sphere, "Signal lamp", hall, new Vector3(mid + 4f, floor + 4.2f, 10.6f), Vector3.one * 0.22f, Unlit("Signal lamp", new Color(0.08f, 0.03f, 0.03f)));
        var lamp = lampGo.AddComponent<SignalLamp>();
        var so = new SerializedObject(lamp);
        so.FindProperty("lamp").objectReferenceValue = lampGo.GetComponent<Renderer>();
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void HallLamp(Transform parent, Vector3 at, float floor)
    {
        Material bulb = Unlit("Hall bulb", new Color(2.2f, 2.3f, 2.4f));
        Material cone = Glare("Hall lamp cone", new Color(0.75f, 0.82f, 0.9f, 0.16f), BeamTexture());
        Part(PrimitiveType.Cylinder, "Lamp cord", parent, at + Vector3.up * 1.5f, new Vector3(0.03f, 1.5f, 0.03f), Silhouette("Lamp cord", new Color(0.03f, 0.035f, 0.04f), 6f, 40f, 0.75f, 0f, -1f, 0f));
        Part(PrimitiveType.Sphere, "Lamp bulb", parent, at, new Vector3(0.35f, 0.18f, 0.35f), bulb);
        float h = at.y - floor;
        var c = Part(PrimitiveType.Quad, "Lamp cone", parent, new Vector3(at.x, at.y - h * 0.5f, at.z - 0.2f), new Vector3(h * 0.9f, h, 1f), cone);
        c.transform.rotation = Quaternion.identity;
    }

    private static void Column(Transform parent, string name, Vector3 start, int count, float spacing, float fromX, float toX, float speed, Material mat, float scale = 1f)
    {
        var group = new GameObject(name).transform;
        group.SetParent(parent, false);
        group.position = start;
        for (int i = 0; i < count; i++)
        {
            bool leader = i == 0 && count > 1;
            Figure(group, new Vector3(-i * spacing * Mathf.Sign(speed) - (leader ? 0.4f : 0f), 0f, (i % 2) * 0.12f), (leader ? 1.22f : 1f) * scale, leader, mat);
        }
        var walker = group.gameObject.AddComponent<BackgroundWalker>();
        var so = new SerializedObject(walker);
        so.FindProperty("speed").floatValue = speed;
        so.FindProperty("fromX").floatValue = fromX;
        so.FindProperty("toX").floatValue = toX;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // A faceless silhouette: narrow head, long body; wardens get a cap and a coat flare.
    private static void Figure(Transform parent, Vector3 local, float scale, bool warden, Material mat)
    {
        var f = new GameObject(warden ? "Warden" : "Figure").transform;
        f.SetParent(parent, false);
        f.localPosition = local;
        f.localScale = Vector3.one * scale;
        Part(PrimitiveType.Capsule, "Body", f, new Vector3(0f, 1.05f, 0f), new Vector3(0.34f, 0.5f, 0.26f), mat, true);
        Part(PrimitiveType.Sphere, "Head", f, new Vector3(0.03f, 1.66f, 0f), new Vector3(0.19f, 0.23f, 0.2f), mat, true);
        Part(PrimitiveType.Capsule, "Leg L", f, new Vector3(-0.07f, 0.38f, 0.04f), new Vector3(0.12f, 0.4f, 0.12f), mat, true);
        Part(PrimitiveType.Capsule, "Leg R", f, new Vector3(0.07f, 0.38f, -0.04f), new Vector3(0.12f, 0.4f, 0.12f), mat, true);
        if (warden)
        {
            Part(PrimitiveType.Cylinder, "Cap", f, new Vector3(0.04f, 1.8f, 0f), new Vector3(0.27f, 0.03f, 0.27f), mat, true);
            Part(PrimitiveType.Cylinder, "Coat", f, new Vector3(0f, 0.7f, 0f), new Vector3(0.48f, 0.42f, 0.4f), mat, true);
        }
        else
        {
            f.localRotation = Quaternion.Euler(0f, 0f, 4f);   // heads down
        }
    }

    // ---------- Layer 4b: the fan hall behind ventilation grilles ----------

    private static void BuildTurbines(Section s, Transform root, List<Transform> windows)
    {
        var hall = new GameObject("Middle layer - fan hall").transform;
        hall.SetParent(root, false);
        float floor = s.floorY - 3f, farZ = 12.5f;
        float x0 = s.fromX - 10f, x1 = s.toX + 10f, len = x1 - x0, mid = (x0 + x1) * 0.5f;
        Material dark = Silhouette("Fan hall dark", new Color(0.025f, 0.03f, 0.034f), 6f, 30f, 0.25f, floor + 1.5f, floor - 0.5f, 0.5f);
        Material wall = Silhouette("Fan hall wall", new Color(0.045f, 0.05f, 0.056f), 6f, 30f, 0.3f, floor + 2f, floor - 0.5f, 0.45f);
        // Rotors are plain Standard: the silhouette shader has no shadow pass, and the blades must cast.
        Material rotor = Load<Material>(Folder + "Fan rotor.mat");
        if (rotor == null)
        {
            rotor = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(rotor, Folder + "Fan rotor.mat");
        }
        rotor.SetColor("_Color", new Color(0.02f, 0.022f, 0.025f));
        rotor.SetFloat("_Glossiness", 0.15f);
        EditorUtility.SetDirty(rotor);
        Material glow = Unlit("Fan backlight", new Color(3.2f, 3.4f, 3.6f));
        Material halo = Glare("Fan halo", new Color(0.7f, 0.8f, 0.9f, 0.22f), DotTexture());

        Part(PrimitiveType.Cube, "Fan hall floor", hall, new Vector3(mid, floor - 0.1f, 8f), new Vector3(len, 0.2f, 10f), dark);
        Part(PrimitiveType.Cube, "Fan hall far wall", hall, new Vector3(mid, floor + 6f, farZ + 0.6f), new Vector3(len + 20f, 14f, 0.4f), wall);
        // Heavy frames between the fans and a gantry across the hall.
        for (float x = x0; x <= x1; x += 9f)
            Part(PrimitiveType.Cube, "Frame column", hall, new Vector3(x, floor + 6f, farZ - 1.2f), new Vector3(0.7f, 12f, 0.7f), dark);
        float gantry = floor + 5.6f;
        Part(PrimitiveType.Cube, "Gantry", hall, new Vector3(mid, gantry, 8.5f), new Vector3(len, 0.14f, 1.2f), dark);
        Part(PrimitiveType.Cube, "Gantry rail", hall, new Vector3(mid, gantry + 1f, 8f), new Vector3(len, 0.05f, 0.05f), dark);
        for (float x = x0; x <= x1; x += 2f)
            Part(PrimitiveType.Cube, "Rail post", hall, new Vector3(x, gantry + 0.5f, 8f), new Vector3(0.05f, 1f, 0.05f), dark);
        // Ducts dropping from the dark into the fan housings.
        var rng = new System.Random(7);
        for (float x = x0 + 3f; x < x1; x += 7f + (float)rng.NextDouble() * 5f)
            Part(PrimitiveType.Cylinder, "Riser duct", hall, new Vector3(x, floor + 8f, 10.5f), new Vector3(0.9f, 6f, 0.9f), dark);

        // The fans: one behind each grille, a back-lit disc in the far wall and a rotor of six blades
        // turning in front of it. Centred on the sight line through the grille.
        for (int n = 0; n < windows.Count; n++)
        {
            float x = windows[n].position.x;
            float r = 1.9f;
            Vector3 c = new Vector3(x, floor + 3.9f, farZ);
            var disc = Part(PrimitiveType.Cylinder, "Fan backlight", hall, c + new Vector3(0f, 0f, 0.35f), new Vector3(r * 2f, 0.02f, r * 2f), glow);
            disc.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.PI / 8f;
                var seg = Part(PrimitiveType.Cube, "Housing rim", hall, c + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (r + 0.12f), new Vector3(1.05f, 0.32f, 0.3f), wall);
                seg.transform.rotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg + 90f);
            }
            var pivot = new GameObject("Fan rotor").transform;
            pivot.SetParent(hall, false);
            pivot.position = c - new Vector3(0f, 0f, 0.2f);
            Part(PrimitiveType.Cylinder, "Hub", pivot, Vector3.zero, new Vector3(0.7f, 0.15f, 0.7f), rotor, true).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int b = 0; b < 6; b++)
            {
                var blade = Part(PrimitiveType.Cube, "Blade", pivot, Vector3.zero, new Vector3(0.62f, r * 0.95f, 0.05f), rotor, true);
                float a = b * 60f;
                blade.transform.localRotation = Quaternion.Euler(0f, 18f, a);   // pitched blades
                blade.transform.localPosition = Quaternion.Euler(0f, 0f, a) * new Vector3(0f, r * 0.5f, 0f);
                blade.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            // A guard grid in front of the rotor.
            for (int g = -4; g <= 4; g++)
                Part(PrimitiveType.Cube, "Guard bar", hall, c + new Vector3(g * r / 4.5f, 0f, -0.6f), new Vector3(0.04f, r * 2f * Mathf.Sqrt(1f - Mathf.Pow(g / 4.6f, 2f)), 0.04f), rotor);
            var spin = pivot.gameObject.AddComponent<SlowSpin>();
            var so = new SerializedObject(spin);
            so.FindProperty("degreesPerSecond").floatValue = n % 2 == 0 ? 38f : -27f;
            so.ApplyModifiedPropertiesWithoutUndo();
            Part(PrimitiveType.Quad, "Fan halo", hall, c - new Vector3(0f, 0f, 1.2f), new Vector3(r * 4.5f, r * 4.5f, 1f), halo);

            // The fan light: shines out through the rotor and the grille, blade shadows sweep the corridor.
            if (n % 2 == 0)
            {
                var go = new GameObject("Fan light");
                go.transform.SetParent(hall, false);
                go.transform.position = c + new Vector3(0f, 0.4f, 0.25f);
                go.transform.rotation = Quaternion.LookRotation(new Vector3(x + 0.5f, s.floorY, -0.5f) - go.transform.position);
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = new Color(0.74f, 0.83f, 0.92f);
                l.intensity = 5f;
                l.range = 24f;
                l.spotAngle = 42f;
                l.shadows = LightShadows.Hard;
                l.shadowStrength = 0.85f;
                l.renderMode = LightRenderMode.ForcePixel;
            }
        }

        // Steam drifting up through the hall, lit by the fans.
        var steam = new GameObject("Fan hall steam");
        steam.transform.SetParent(hall, false);
        steam.transform.position = new Vector3(mid, floor + 1f, 9.5f);
        var ps = steam.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startColor = new Color(0.7f, 0.78f, 0.85f, 0.09f);
        main.maxParticles = 120;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.prewarm = true;
        var em = ps.emission;
        em.rateOverTime = 12f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(len, 0.5f, 4f);
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f));
        var pr = steam.GetComponent<ParticleSystemRenderer>();
        var mat = Load<Material>(Folder + "Fan hall steam.mat");
        if (mat == null)
        {
            mat = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended"));
            mat.SetTexture("_MainTex", DotTexture());
            AssetDatabase.CreateAsset(mat, Folder + "Fan hall steam.mat");
        }
        mat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        pr.sharedMaterial = mat;
    }

    // ---------- Service corridor dressing: floor steam, wet patches, sagging cables ----------

    private static void BuildServiceDressing(Section s, Transform root)
    {
        var dress = new GameObject("Corridor dressing").transform;
        dress.SetParent(root, false);
        float x0 = s.fromX, x1 = s.toX + 9f;

        // Steam crawling along the floor, thickest near the back wall.
        var mist = new GameObject("Floor steam");
        mist.transform.SetParent(dress, false);
        mist.transform.position = new Vector3((x0 + x1) * 0.5f, s.floorY + 0.25f, 1.4f);
        var ps = mist.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startColor = new Color(0.72f, 0.8f, 0.86f, 0.07f);
        main.maxParticles = 220;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.prewarm = true;
        var em = ps.emission;
        em.rateOverTime = 16f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(x1 - x0, 0.2f, 3f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);   // the fans draw it along the corridor
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0.03f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        mist.GetComponent<ParticleSystemRenderer>().sharedMaterial = Load<Material>(Folder + "Fan hall steam.mat");

        // Wet patches under the lamps: dark glossy pools that catch the light cones.
        Material wet = WetMaterial();
        var rng = new System.Random(11);
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type != LightType.Spot || l.transform.root == root || l.transform.position.x < x0 || l.transform.position.x > x1)
                continue;
            if (rng.NextDouble() < 0.35)
                continue;
            if (!Physics.Raycast(l.transform.position + Vector3.forward * -0.2f + Vector3.right * (float)(rng.NextDouble() - 0.5), Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.98f)
                continue;
            float w = 1.1f + (float)rng.NextDouble() * 1.2f;
            var p = Part(PrimitiveType.Quad, "Wet patch", dress, hit.point + new Vector3(0f, 0.004f, 0.3f + (float)rng.NextDouble() * 0.8f), new Vector3(w, w * (0.45f + (float)rng.NextDouble() * 0.3f), 1f), wet);
            p.transform.rotation = Quaternion.Euler(90f, (float)rng.NextDouble() * 360f, 0f);
            p.GetComponent<MeshRenderer>().receiveShadows = true;
        }

        // Cables sagging between ceiling hangers, and short chains swaying under the ceiling.
        Material black = Unlit("Foreground black", new Color(0.018f, 0.021f, 0.024f));
        for (float x = x0 + 1f; x < x1 - 3f; x += 5.5f + (float)rng.NextDouble() * 3f)
        {
            float span = 3f + (float)rng.NextDouble() * 2.5f, z = 1.3f + (float)rng.NextDouble() * 1.1f;
            if (!Ceiling(new Vector3(x, s.floorY + 1f, z), out float yA) || !Ceiling(new Vector3(x + span, s.floorY + 1f, z), out float yB))
                continue;
            yA -= 0.05f; yB -= 0.05f;
            float sag = 0.35f + (float)rng.NextDouble() * 0.4f;
            Vector3 prev = new Vector3(x, yA, z);
            for (int i = 1; i <= 16; i++)
            {
                float t = i / 16f;
                Vector3 p = new Vector3(x + span * t, Mathf.Lerp(yA, yB, t) - sag * 4f * t * (1f - t), z);
                var seg = Part(PrimitiveType.Cylinder, "Sagging cable", dress, (prev + p) * 0.5f, new Vector3(0.035f, (p - prev).magnitude * 0.5f, 0.035f), black);
                seg.transform.rotation = Quaternion.FromToRotation(Vector3.up, p - prev);
                prev = p;
            }
            if (rng.NextDouble() < 0.6)
            {
                var hook = new GameObject("Hanging chain").transform;
                hook.SetParent(dress, false);
                hook.position = new Vector3(x + span + 1.2f, Mathf.Max(yA, yB), z - 0.4f);
                int links = 6 + rng.Next(7);
                for (int k = 0; k < links; k++)
                    Part(PrimitiveType.Cube, "Chain link", hook, new Vector3(0f, -0.05f - k * 0.1f, 0f), new Vector3(0.03f, 0.1f, 0.055f), black, true).transform.localRotation = Quaternion.Euler(0f, k % 2 * 90f, 0f);
                Part(PrimitiveType.Cube, "Chain hook", hook, new Vector3(0f, -0.1f - links * 0.1f, 0f), new Vector3(0.09f, 0.09f, 0.03f), black, true);
                var sway = hook.gameObject.AddComponent<ClothSway>();
                var so = new SerializedObject(sway);
                so.FindProperty("amplitude").floatValue = 3f;
                so.FindProperty("speed").floatValue = 0.4f + (float)rng.NextDouble() * 0.3f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    private static bool Ceiling(Vector3 from, out float y)
    {
        y = 0f;
        if (!Physics.Raycast(from, Vector3.up, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore))
            return false;
        y = hit.point.y;
        return true;
    }

    // Standard in Fade mode with a soft blob mask: a puddle with a dark, glossy centre and soft edges.
    private static Material WetMaterial()
    {
        string path = Folder + "Wet patch.mat";
        var mat = Load<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_MainTex", PuddleTexture());
        mat.SetColor("_Color", new Color(0.02f, 0.025f, 0.03f, 0.75f));
        mat.SetFloat("_Glossiness", 0.96f);
        mat.SetFloat("_Metallic", 0.2f);
        mat.SetFloat("_Mode", 2f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = 3000;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Texture2D PuddleTexture()
    {
        string path = Folder + "Puddle.png";
        var existing = Load<Texture2D>(path);
        if (existing != null)
            return existing;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (n - 1f) * 2f - 1f, v = y / (n - 1f) * 2f - 1f;
                float a = Mathf.Atan2(v, u);
                // A lobed outline so the patch is not a perfect ellipse.
                float edge = 0.78f + 0.1f * Mathf.Sin(a * 3f + 0.7f) + 0.06f * Mathf.Sin(a * 7f + 2.1f);
                float d = Mathf.Sqrt(u * u + v * v) / edge;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, 1f - Smooth(0.7f, 1f, d)));
            }
        return SaveTexture(tex, path);
    }

    // ---------- Layer 5: the yard, blocks, towers, searchlights ----------

    private static void BuildYard(Section s, Transform root)
    {
        var yard = new GameObject("Far layer - prison yard").transform;
        yard.SetParent(root, false);
        float ground = s.floorY - 14f;
        float x0 = s.fromX - 60f, x1 = s.toX + 60f, mid = (x0 + x1) * 0.5f;
        Material ground1 = Silhouette("Yard ground", new Color(0.09f, 0.1f, 0.11f), 20f, 110f, 0.8f, ground + 3f, ground - 1f, 0.6f);
        Material block = Silhouette("Yard block", new Color(0.07f, 0.08f, 0.088f), 20f, 120f, 0.82f, ground + 6f, ground - 1f, 0.55f);
        block.SetColor("_WindowColor", new Color(1.1f, 0.95f, 0.75f, 1f));
        block.SetVector("_WindowGrid", new Vector4(0.6f, 0.45f, 0f, 0f));
        block.SetFloat("_WindowFill", 0.07f);
        Material wallMat = Silhouette("Yard wall", new Color(0.06f, 0.07f, 0.075f), 20f, 120f, 0.8f, ground + 4f, ground - 1f, 0.55f);

        Part(PrimitiveType.Cube, "Yard ground", yard, new Vector3(mid, ground - 0.5f, 70f), new Vector3(x1 - x0 + 80f, 1f, 120f), ground1);
        // Cell blocks at different depths and heights (deterministic layout).
        var rng = new System.Random(48);
        for (float x = x0; x < x1; x += 14f + (float)rng.NextDouble() * 10f)
        {
            float z = 45f + (float)rng.NextDouble() * 30f;
            float h = 14f + (float)rng.NextDouble() * 12f;
            float w = 10f + (float)rng.NextDouble() * 12f;
            Part(PrimitiveType.Cube, "Cell block", yard, new Vector3(x, ground + h * 0.5f, z), new Vector3(w, h, 9f), block);
            if (rng.NextDouble() < 0.5)
                Part(PrimitiveType.Cube, "Roof plant", yard, new Vector3(x + w * 0.2f, ground + h + 1.2f, z), new Vector3(2.5f, 2.4f, 2.5f), wallMat);
        }
        // The perimeter wall far back, and two watchtowers with searchlights.
        Part(PrimitiveType.Cube, "Perimeter wall", yard, new Vector3(mid, ground + 5f, 95f), new Vector3(x1 - x0 + 120f, 10f, 2f), wallMat);
        Tower(yard, new Vector3(s.fromX - 6f, ground, 88f), wallMat, 0f);
        Tower(yard, new Vector3(s.toX + 10f, ground, 82f), wallMat, 5f);
    }

    private static void Tower(Transform parent, Vector3 foot, Material mat, float phase)
    {
        var t = new GameObject("Watchtower").transform;
        t.SetParent(parent, false);
        t.position = foot;
        Part(PrimitiveType.Cube, "Shaft", t, new Vector3(0f, 11f, 0f), new Vector3(2.4f, 22f, 2.4f), mat, true);
        Part(PrimitiveType.Cube, "Cabin", t, new Vector3(0f, 23.5f, 0f), new Vector3(5f, 3f, 5f), mat, true);
        Part(PrimitiveType.Cube, "Cabin roof", t, new Vector3(0f, 25.3f, 0f), new Vector3(6f, 0.5f, 6f), mat, true);
        Part(PrimitiveType.Sphere, "Searchlight", t, new Vector3(0f, 23.5f, -2.6f), Vector3.one * 0.9f, Unlit("Searchlight lens", new Color(3f, 3.1f, 3.2f)), true);
        // The beam: a long soft additive card pivoting at the lamp, sweeping slowly.
        var pivot = new GameObject("Searchlight beam pivot").transform;
        pivot.SetParent(t, false);
        pivot.localPosition = new Vector3(0f, 23.5f, -3f);
        var beam = Part(PrimitiveType.Quad, "Searchlight beam", pivot, Vector3.zero, new Vector3(9f, 60f, 1f), Glare("Searchlight beam", new Color(0.75f, 0.82f, 0.9f, 0.22f), BeamTexture()), true);
        beam.transform.localPosition = new Vector3(0f, -30f, 0f);
        var sweep = pivot.gameObject.AddComponent<SearchlightSweep>();
        var so = new SerializedObject(sweep);
        so.FindProperty("centerAngle").floatValue = -15f + phase * 4f;
        so.FindProperty("swing").floatValue = 30f;
        so.FindProperty("period").floatValue = 16f + phase;
        so.FindProperty("offset").floatValue = phase;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildSky(Section s, Transform root)
    {
        var mat = Load<Material>(Folder + "Sky haze.mat");
        if (mat == null)
        {
            mat = new Material(Shader.Find("Game Jam/Sky Haze"));
            AssetDatabase.CreateAsset(mat, Folder + "Sky haze.mat");
        }
        mat.SetColor("_Low", new Color(0.36f, 0.41f, 0.44f));
        mat.SetColor("_High", new Color(0.09f, 0.105f, 0.115f));
        mat.SetFloat("_LowY", s.floorY - 14f);
        mat.SetFloat("_HighY", s.floorY + 26f);
        var sky = Part(PrimitiveType.Quad, "Sky haze", root, new Vector3((s.fromX + s.toX) * 0.5f, s.floorY, 140f), new Vector3(600f, 160f, 1f), mat);
        sky.name = "Sky haze";
    }

    // The level's haze card hangs between the lane and the back wall; over the windows it would veil
    // the hall. Cut it around the opened stretches and hang those parts behind the windows instead.
    private static void CutHaze(Section[] sections, Transform root)
    {
        GameObject card = GameObject.Find("Look Haze Back");
        if (card == null)
            return;
        Transform t = card.transform;
        var memo = new GameObject("Haze original").transform;   // read back by RestoreHaze on a rebuild
        memo.SetParent(root, false);
        memo.position = t.position;
        memo.localScale = t.localScale;

        float left = t.position.x - t.localScale.x * 0.5f, right = t.position.x + t.localScale.x * 0.5f;
        var pieces = new List<Vector2> { new Vector2(left, right) };
        foreach (Section s in sections)
        {
            if (!s.cutHaze)
                continue;
            var cuts = s.cutHazeAtWindows ? s.opened : new List<Vector2> { new Vector2(s.fromX, s.toX) };
            foreach (Vector2 cut in cuts)
            {
                var next = new List<Vector2>();
                foreach (Vector2 p in pieces)
                {
                    if (cut.x > p.x) next.Add(new Vector2(p.x, Mathf.Min(p.y, cut.x)));
                    if (cut.y < p.y) next.Add(new Vector2(Mathf.Max(p.x, cut.y), p.y));
                }
                pieces = next;
            }
            if (s.hall)
            {
                var hall = Object.Instantiate(card, root);
                hall.name = "Look Haze Hall";
                hall.transform.position = new Vector3((s.fromX + s.toX) * 0.5f, t.position.y, 5.2f);
                hall.transform.localScale = new Vector3(s.toX - s.fromX + 2f, t.localScale.y + 2f, t.localScale.z);
            }
        }
        pieces.RemoveAll(p => p.y - p.x < 0.5f);
        Undo.RecordObject(t, "Cut haze");
        Undo.RecordObject(card, "Cut haze");
        if (pieces.Count == 0)
        {
            card.SetActive(false);
            return;
        }
        for (int i = 1; i < pieces.Count; i++)
        {
            var piece = Object.Instantiate(card, root);
            piece.name = "Look Haze Back (between windows)";
            Place(piece.transform, pieces[i], t);
        }
        Place(t, pieces[0], t);
    }

    private static void Place(Transform piece, Vector2 span, Transform card)
    {
        piece.position = new Vector3((span.x + span.y) * 0.5f, card.position.y, card.position.z);
        piece.localScale = new Vector3(span.y - span.x, card.localScale.y, card.localScale.z);
    }

    // Undo a previous cut before rebuilding: give the original card its full width back.
    private static void RestoreHaze(Transform oldRoot)
    {
        GameObject card = null;
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == "Look Haze Back" && !t.IsChildOf(oldRoot))
                card = t.gameObject;
        if (card == null)
            return;
        Undo.RecordObject(card.transform, "Restore haze");
        Undo.RecordObject(card, "Restore haze");
        card.SetActive(true);
        Transform memo = oldRoot.Find("Haze original");
        Transform after = oldRoot.Find("Look Haze Back (after windows)");   // the look-dev build's single cut
        if (memo != null)
        {
            card.transform.position = memo.position;
            card.transform.localScale = memo.localScale;
        }
        else if (after != null)
        {
            Transform t = card.transform;
            float left = t.position.x - t.localScale.x * 0.5f;
            float right = after.position.x + after.localScale.x * 0.5f;
            t.position = new Vector3((left + right) * 0.5f, t.position.y, t.position.z);
            t.localScale = new Vector3(right - left, t.localScale.y, t.localScale.z);
        }
    }

    // ---------- Layer 1: foreground silhouettes between camera and play lane ----------

    private static void BuildForeground(Section s, Transform root)
    {
        var fg = new GameObject("Foreground layer").transform;
        fg.SetParent(root, false);
        Material black = Unlit("Foreground black", new Color(0.018f, 0.021f, 0.024f));
        float z = -4.6f;
        Part(PrimitiveType.Cylinder, "Foreground pipe", fg, new Vector3((s.fromX + s.toX) * 0.5f, s.floorY + 4.15f, z), new Vector3(0.32f, (s.toX - s.fromX) * 0.5f + 8f, 0.32f), black).transform.rotation = Quaternion.Euler(0f, 0f, 90f);
        for (float x = s.fromX + 3f; x < s.toX; x += 13f)
        {
            Part(PrimitiveType.Cube, "Foreground column", fg, new Vector3(x, s.floorY + 1.6f, z - 0.6f), new Vector3(0.45f, 5f, 0.45f), black);
            Part(PrimitiveType.Cube, "Foreground bracket", fg, new Vector3(x + 0.5f, s.floorY + 3.5f, z - 0.6f), new Vector3(1f, 0.12f, 0.12f), black).transform.rotation = Quaternion.Euler(0f, 0f, -35f);
        }
        for (float x = s.fromX + 9f; x < s.toX; x += 17f)
            for (int link = 0; link < 9; link++)
                Part(PrimitiveType.Cube, "Chain link", fg, new Vector3(x, s.floorY + 3.7f - link * 0.11f, z + 0.3f), new Vector3(0.03f, 0.1f, 0.06f), black).transform.rotation = Quaternion.Euler(0f, link % 2 * 90f, 0f);
    }

    // ---------- Light through the windows, dust ----------

    private static void BuildWindowLight(Section s, Transform root, List<Transform> windows)
    {
        Transform lights = root.Find("Window light");
        if (lights == null)
        {
            lights = new GameObject("Window light").transform;
            lights.SetParent(root, false);
        }
        int made = 0;
        for (int i = 0; i < windows.Count && made < s.maxLights; i += s.lightEvery)
        {
            Transform bay = windows[i];
            // Light through some windows only: pools of dark stay between them.
            Vector3 window = bay.position + new Vector3(0f, s.sill + 1.3f, 0f);
            Vector3 source = window + new Vector3(-2.2f, 4.5f, 6f);
            var go = new GameObject("Yard light through window");
            go.transform.SetParent(lights, false);
            go.transform.position = source;
            go.transform.rotation = Quaternion.LookRotation(new Vector3(bay.position.x + 1.2f, s.floorY, -0.3f) - source);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(0.72f, 0.8f, 0.9f);
            l.intensity = 4.2f;
            l.range = 22f;
            l.spotAngle = 34f;
            l.shadows = LightShadows.Hard;
            l.shadowStrength = 0.9f;
            l.renderMode = LightRenderMode.ForcePixel;
            made++;
        }
    }

    private static void BuildDust(Section s, Transform root)
    {
        var go = new GameObject("Dust motes");
        go.transform.SetParent(root, false);
        go.transform.position = new Vector3((s.fromX + s.toX) * 0.5f, s.floorY + 1.8f, 0.8f);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
        main.startColor = new Color(0.8f, 0.86f, 0.92f, 0.5f);
        main.maxParticles = 900;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.prewarm = true;
        var emission = ps.emission;
        emission.rateOverTime = 70f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(s.toX - s.fromX, 3.4f, 2.6f);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.05f;
        noise.frequency = 0.15f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        var mat = Load<Material>(Folder + "Dust mote.mat");
        if (mat == null)
        {
            mat = new Material(Shader.Find("Legacy Shaders/Particles/Additive"));
            mat.SetTexture("_MainTex", DotTexture());
            mat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.35f));
            AssetDatabase.CreateAsset(mat, Folder + "Dust mote.mat");
        }
        renderer.sharedMaterial = mat;
    }

    // ---------- helpers ----------

    private static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material mat, bool local = false)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        if (local) go.transform.localPosition = position; else go.transform.position = position;
        go.transform.localScale = scale;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    private static Material Silhouette(string name, Color color, float hazeNear, float hazeFar, float hazeMax, float groundTop, float groundBottom, float ground)
    {
        string path = Folder + name + ".mat";
        var mat = Load<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Game Jam/Depth Silhouette"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_Color", color);
        mat.SetColor("_HazeColor", FarHaze);
        mat.SetFloat("_HazeNear", hazeNear);
        mat.SetFloat("_HazeFar", hazeFar);
        mat.SetFloat("_HazeMax", hazeMax);
        mat.SetFloat("_GroundFogTop", groundTop);
        mat.SetFloat("_GroundFogBottom", groundBottom);
        mat.SetFloat("_GroundFog", ground);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material Unlit(string name, Color color)
    {
        string path = Folder + name + ".mat";
        var mat = Load<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Unlit/Color"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_Color", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material Glare(string name, Color color, Texture2D tex)
    {
        string path = Folder + name + ".mat";
        var mat = Load<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Game Jam/Additive glare"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_MainTex", tex);
        mat.SetColor("_Color", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Beam card: bright and narrow at the top (the source), wide and fading at the bottom, soft sides.
    private static Texture2D BeamTexture()
    {
        string path = Folder + "BeamCard.png";
        var existing = Load<Texture2D>(path);
        if (existing != null) return existing;
        const int w = 128, h = 256;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float v = y / (h - 1f);                 // 0 bottom, 1 top (source)
            float u = Mathf.Abs(x / (w - 1f) * 2f - 1f);
            float width = Mathf.Lerp(1f, 0.12f, v);
            float side = 1f - Smooth(width * 0.55f, width, u);
            float along = Mathf.Pow(v, 1.6f) * Smooth(0.98f, 0.9f, v);
            float a = side * along;
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        return SaveTexture(tex, path);
    }

    private static Texture2D DotTexture()
    {
        string path = Folder + "DustDot.png";
        var existing = Load<Texture2D>(path);
        if (existing != null) return existing;
        const int n = 32;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float d = new Vector2(x - n * 0.5f + 0.5f, y - n * 0.5f + 0.5f).magnitude / (n * 0.5f);
            float a = 1f - Smooth(0.2f, 1f, d);
            tex.SetPixel(x, y, new Color(a, a, a, a));
        }
        return SaveTexture(tex, path);
    }

    private static Texture2D SaveTexture(Texture2D tex, string path)
    {
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.alphaIsTransparency = true;
        imp.SaveAndReimport();
        return Load<Texture2D>(path);
    }

    private static float Smooth(float e0, float e1, float x)
    {
        float t = Mathf.Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f * t);
    }

    private static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);
}
