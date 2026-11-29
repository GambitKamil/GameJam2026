using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Builds the technical corridor between the lift gate and the KITCHEN door in Corridor.unity:
// shell, pipes, ducts, lamps, emergency beacons, set dressing, the four obstacles, the cable shaft with the
// chain, the rubble and final collapse pieces, particles, and wires CorridorCollapse and ChainSwing.
// Safe to run again: it rebuilds its own root and only moves the kitchen door once.
public static class CorridorCollapseBuilder
{
    private const string ScenePath = "Assets/_Game/Scenes/Sandbox/Corridor.unity";
    private const string LinkMeshPath = "Assets/_Game/Art/Corridor/ChainLink.asset";
    private const float Start = 37.5f;
    private const float End = 125.5f;
    private const float DoorX = 122f;
    private const float OldDoorX = 35.4f;
    private const float PitStart = 102f;
    private const float PitEnd = 111f;
    private const float CeilingBottom = 3.7f;
    private const float WallZ = 2.1f;

    private static System.Random random;
    private static Mats m;
    private static Mesh linkMesh;

    private sealed class Mats
    {
        public Material Concrete, WetConcrete, StoneDark, Iron, CastIron, Rust, Steel, Olive, Ochre, SignPlate, Ivory,
            Water, Damp, Black, FloorDark, Fluor, Sodium, RedLens, Silhouette, Trim, Grate, Plaster, Dado,
            Smoke, Spark, Motes, Glow, Lens;
    }

    [MenuItem("Tools/Corridor/Build Collapse Zone")]
    public static void Build()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath);
        }
        random = new System.Random(2611);
        m = LoadMaterials();
        linkMesh = LinkMesh();

        var old = GameObject.Find("Technical corridor");
        if (old != null) Object.DestroyImmediate(old);
        TrimOldPassage();
        MoveKitchenDoor();

        var root = new GameObject("Technical corridor").transform;
        var refs = new Refs();
        BuildShell(root);
        BuildPipes(root, refs);
        BuildCeilingStructure(root);
        BuildLamps(root, refs);
        BuildDressing(root, refs);
        BuildSigns(root);
        BuildForeground(root);
        BuildShaft(root, refs);
        BuildObstacles(root, refs);
        BuildRubble(root, refs);
        BuildEffects(root, refs);
        Wire(root, refs);

        var cam = Object.FindFirstObjectByType<SideViewCamera>();
        if (cam != null)
        {
            var so = new SerializedObject(cam);
            so.FindProperty("horizontalLimits").vector2Value = new Vector2(-1f, DoorX - 1.2f);
            // Never show the void past either end of the corridor.
            so.FindProperty("keepFrameInside").boolValue = true;
            so.FindProperty("frameLimits").vector2Value = new Vector2(-4.4f, End - 0.1f);
            so.FindProperty("frameDepths").vector2Value = new Vector2(2.1f, -1.7f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Corridor collapse zone built: " + root.GetComponentsInChildren<Transform>(true).Length + " objects.");
    }

    private sealed class Refs
    {
        public readonly List<Transform> shaking = new List<Transform>(), swinging = new List<Transform>(), fans = new List<Transform>();
        public readonly List<Light> lamps = new List<Light>(), beacons = new List<Light>(), fill = new List<Light>();
        public readonly List<Transform> ceiling = new List<Transform>(), rubble = new List<Transform>(), final = new List<Transform>();
        public readonly List<Transform> pitChunks = new List<Transform>(), links = new List<Transform>();
        public readonly List<Collider> pitColliders = new List<Collider>();
        public Transform burstPipe, fallingPipe, beam, chainPivot;
        public Collider beamCollider;
        public ParticleSystem burstSteam, steamJet, steamWarning, dust, sparks, steamPuffs;
        public Light steamLight, steamWarningLight;
    }

    // ---------------------------------------------------------------- existing scene

    private static void TrimOldPassage()
    {
        GameObject passage = null;
        foreach (GameObject go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == "Service passage") passage = go;
        if (passage == null) { Debug.LogWarning("No root Service passage"); return; }
        foreach (Renderer r in passage.GetComponentsInChildren<Renderer>(true))
        {
            Transform t = r.transform;
            if (!t.gameObject.activeSelf) continue;
            Bounds b = r.bounds;
            if (b.min.x >= Start - 0.05f)
            {
                t.gameObject.SetActive(false);
                continue;
            }
            if (b.max.x <= Start + 0.01f) continue;
            // Shorten along the local axis that points down the hall, keeping the left end where it is.
            int axis = -1;
            Vector3[] dirs = { t.right, t.up, t.forward };
            for (int i = 0; i < 3; i++) if (Mathf.Abs(dirs[i].x) > 0.99f) axis = i;
            if (axis < 0) { Debug.LogWarning("Not trimmed: " + t.name); continue; }
            float ratio = (Start - b.min.x) / b.size.x;
            Vector3 s = t.localScale;
            s[axis] *= ratio;
            t.localScale = s;
            float shift = b.min.x - r.bounds.min.x;
            t.position += Vector3.right * shift;
        }
        foreach (Transform t in passage.transform)
            if (t.name == "East return") t.gameObject.SetActive(false);
        foreach (Collider c in passage.GetComponentsInChildren<Collider>(true))
            if (c.bounds.min.x >= Start - 0.05f) c.gameObject.SetActive(false);
    }

    private static void MoveKitchenDoor()
    {
        var door = GameObject.Find("Night corridor/Kitchen door");
        if (door == null || door.transform.position.x > 40f) return;
        float shift = DoorX - OldDoorX;
        foreach (string path in new[] { "Night corridor/Kitchen door", "Night corridor/Kitchen threshold", "Night corridor/Kitchen sign",
                     "Night corridor/Kitchen light leak", "Night corridor/Corridor end wall" })
        {
            var go = GameObject.Find(path);
            if (go != null) go.transform.position += Vector3.right * shift;
        }
    }

    // ---------------------------------------------------------------- shell

    private static void BuildShell(Transform root)
    {
        Transform shell = Group("Shell", root);
        // Patch the hole the old kitchen door left in the back wall.
        Box(shell, "Old doorway patch", new Vector3(OldDoorX, 1.15f, 2.25f), new Vector3(1.25f, 2.3f, 0.3f), m.Plaster);
        Box(shell, "Old doorway dado", new Vector3(OldDoorX, 0.75f, 2.05f), new Vector3(1.25f, 1.5f, 0.1f), m.Dado);

        // Floor, back strip, ceiling and wall in 4 m pieces so every lamp lights the pieces near it.
        for (float x = Start; x < End - 0.01f; x += 4f)
        {
            float x1 = Mathf.Min(End, x + 4f);
            Span(x, x1, PitStart, PitEnd, (a, b) =>
            {
                Box(shell, "Floor", new Vector3((a + b) / 2f, -0.2f, -0.55f), new Vector3(b - a, 0.4f, 2.3f), m.Concrete);
                Box(shell, "Back strip", new Vector3((a + b) / 2f, -0.2f, 1.35f), new Vector3(b - a, 0.4f, 1.5f), m.FloorDark);
            });
            Span(x, x1, PitStart - 0.5f, PitEnd + 1.6f, (a, b) =>
                Box(shell, "Ceiling", new Vector3((a + b) / 2f, 3.8f, 0.95f), new Vector3(b - a, 0.2f, 2.9f), m.StoneDark));
            // The wall runs right up to both lips of the shaft (the shaft has its own walls) and around the door.
            Span(x, x1, PitStart, PitEnd, (p0, p1) => Span(p0, p1, DoorX - 0.8f, DoorX + 0.8f, (a, b) =>
            {
                Box(shell, "Back wall", new Vector3((a + b) / 2f, 1.85f, 2.25f), new Vector3(b - a, 3.9f, 0.3f), m.Concrete);
                Box(shell, "Damp wainscot", new Vector3((a + b) / 2f, 0.6f, 2.075f), new Vector3(b - a, 1.2f, 0.05f), m.WetConcrete);
                Box(shell, "Kick plate", new Vector3((a + b) / 2f, 0.08f, 2.04f), new Vector3(b - a, 0.16f, 0.03f), m.Iron);
            }));
        }
        // Walkable floor: one seamless collider per run (seams between pieces make the capsule hop).
        foreach (Vector2 run in new[] { new Vector2(Start - 0.6f, PitStart), new Vector2(PitEnd, End) })
        {
            var floor = new GameObject("Floor collider");
            floor.transform.SetParent(shell, false);
            floor.transform.position = new Vector3((run.x + run.y) / 2f, -0.2f, 0.25f);
            floor.AddComponent<BoxCollider>().size = new Vector3(run.y - run.x, 0.4f, 3.9f);
        }
        // The kitchen doorway: lintel over the existing door.
        Box(shell, "Door lintel", new Vector3(DoorX, 3.05f, 2.25f), new Vector3(1.6f, 1.5f, 0.3f), m.Concrete);

        // Pilasters, slab joints and cracks.
        for (float x = Start + 3f; x < End - 1f; x += 6f)
        {
            if (x > PitStart - 0.5f && x < PitEnd + 0.5f) continue;
            if (Mathf.Abs(x - DoorX) < 1.4f) continue;
            Box(shell, "Pilaster", new Vector3(x, 1.85f, 1.93f), new Vector3(0.45f, 3.7f, 0.36f), m.Concrete);
            Box(shell, "Pilaster foot", new Vector3(x, 0.12f, 1.9f), new Vector3(0.55f, 0.24f, 0.44f), m.Iron);
        }
        for (float x = Start + 2f; x < End; x += 2f)
            if (x < PitStart || x > PitEnd) Box(shell, "Slab joint", new Vector3(x, 0.002f, -0.55f), new Vector3(0.03f, 0.004f, 2.3f), m.Iron);
        for (int i = 0; i < 46; i++)
        {
            float x = Range(Start + 1f, End - 1f);
            if (x > PitStart - 0.3f && x < PitEnd + 0.3f) continue;
            Crack(shell, new Vector3(x, Range(0.4f, 3.4f), WallZ - 0.006f), Range(0.5f, 1.6f), Wall: true);
        }
        for (int i = 0; i < 18; i++)
        {
            float x = Range(Start + 1f, End - 1f);
            if (x > PitStart - 0.3f && x < PitEnd + 0.3f) continue;
            Crack(shell, new Vector3(x, 0.003f, Range(-1.5f, 1.8f)), Range(0.4f, 1.2f), Wall: false);
        }
    }

    // Calls make(a, b) for the parts of [x0, x1] outside the hole [h0, h1].
    private static void Span(float x0, float x1, float h0, float h1, System.Action<float, float> make)
    {
        if (x1 <= h0 || x0 >= h1) { make(x0, x1); return; }
        if (x0 < h0) make(x0, h0);
        if (x1 > h1) make(h1, x1);
    }

    private static void Crack(Transform parent, Vector3 at, float length, bool Wall)
    {
        int parts = random.Next(2, 5);
        float angle = Range(-70f, 70f);
        Vector3 p = at;
        for (int i = 0; i < parts; i++)
        {
            float l = length / parts * Range(0.7f, 1.3f);
            angle += Range(-35f, 35f);
            Vector3 dir = Wall ? new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad), 0f)
                : new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), 0f, Mathf.Sin(angle * Mathf.Deg2Rad));
            Vector3 mid = p + dir * (l / 2f);
            var go = Box(parent, "Crack", mid, Wall ? new Vector3(l, Range(0.012f, 0.03f), 0.006f) : new Vector3(l, 0.004f, Range(0.012f, 0.025f)), m.Black);
            go.transform.rotation = Wall ? Quaternion.Euler(0f, 0f, angle) : Quaternion.Euler(0f, -angle, 0f);
            p += dir * l;
        }
    }

    // ---------------------------------------------------------------- pipes, ducts, beams

    private static void BuildPipes(Transform root, Refs refs)
    {
        Transform pipes = Group("Pipes", root);
        // A: the big steam main along the back, B: a thin rusty line, C: a heavy foreground main.
        float[] cuts = { Start, 41.5f, 45.5f, 49.5f, 55.5f, 61.5f, 67.5f, 73.5f, 79.5f, 85.5f, 91.5f, 97.5f, PitStart - 0.6f };
        for (int i = 0; i < cuts.Length - 1; i++)
        {
            var seg = Pipe(pipes, "Steam main", cuts[i], cuts[i + 1], 3.22f, 1.55f, 0.2f, m.CastIron);
            if (Mathf.Approximately(cuts[i], 45.5f)) refs.burstPipe = seg; else refs.shaking.Add(seg);
        }
        for (float x = PitEnd + 1.6f; x < End - 0.1f; x += 6f)
            refs.shaking.Add(Pipe(pipes, "Steam main", x, Mathf.Min(End, x + 6f), 3.22f, 1.55f, 0.2f, m.CastIron));
        for (float x = Start; x < End - 0.1f; x += 5f)
        {
            float x1 = Mathf.Min(End, x + 5f);
            Span(x, x1, PitStart - 0.4f, PitEnd + 0.4f, (a, b) => refs.shaking.Add(Pipe(pipes, "Return line", a, b, 2.92f, 1.9f, 0.085f, m.Rust)));
            Span(x, x1, PitStart - 0.8f, PitEnd + 0.8f, (a, b) => refs.shaking.Add(Pipe(pipes, "Foreground main", a, b, 3.62f, -1.25f, 0.2f, m.CastIron)));
        }
        for (float x = Start + 1.5f; x < End; x += 3f)
        {
            if (x > PitStart - 0.5f && x < PitEnd + 0.5f) continue;
            Box(pipes, "Bracket", new Vector3(x, 3.1f, 1.85f), new Vector3(0.06f, 0.06f, 0.55f), m.Iron);
            Box(pipes, "Pipe strap", new Vector3(x + 0.7f, 3.62f, -1.25f), new Vector3(0.05f, 0.44f, 0.44f), m.Iron);
        }
        // Cable bundle along the wall.
        for (int k = 0; k < 3; k++)
            for (float x = Start; x < End; x += 8f)
                Span(x, Mathf.Min(End, x + 8f), PitStart, PitEnd, (a, b) =>
                    Cyl(pipes, "Cable", new Vector3((a + b) / 2f, 3.0f + k * 0.045f, 2.03f), 0.018f, b - a, 'x', m.Black));

        // Rusty ventilation duct.
        Transform duct = Group("Ventilation duct", root);
        for (float x = 56f; x < 80f; x += 2f)
        {
            if (x >= 74f && x < 76f) continue;
            Box(duct, "Duct", new Vector3(x + 1f, 3.27f, 0.75f), new Vector3(2f, 0.5f, 0.7f), m.Rust);
            Box(duct, "Duct flange", new Vector3(x, 3.27f, 0.75f), new Vector3(0.06f, 0.58f, 0.78f), m.Iron);
        }
        var hanging = Box(duct, "Torn duct", new Vector3(75f, 2.95f, 0.75f), new Vector3(1.8f, 0.5f, 0.7f), m.Rust);
        hanging.transform.rotation = Quaternion.Euler(0f, 0f, 24f);
        for (int g = 0; g < 2; g++)
        {
            float x = 61f + g * 9f;
            Box(duct, "Grille", new Vector3(x, 3.03f, 0.75f), new Vector3(0.6f, 0.03f, 0.5f), m.Steel);
            for (int s = 0; s < 5; s++) Box(duct, "Grille slat", new Vector3(x - 0.24f + s * 0.12f, 3.01f, 0.75f), new Vector3(0.025f, 0.03f, 0.5f), m.Iron);
        }
    }

    private static Transform Pipe(Transform parent, string name, float x0, float x1, float y, float z, float r, Material mat)
    {
        var seg = new GameObject(name).transform;
        seg.SetParent(parent, false);
        seg.position = new Vector3((x0 + x1) / 2f, y, z);
        Cyl(seg, "Pipe", seg.position, r, x1 - x0 - 0.02f, 'x', mat);
        Cyl(seg, "Flange", new Vector3(x0 + 0.05f, y, z), r * 1.3f, 0.07f, 'x', m.Iron);
        return seg;
    }

    private static void BuildCeilingStructure(Transform root)
    {
        Transform beams = Group("Steel beams", root);
        for (float x = Start + 3f; x < End; x += 6f)
        {
            if (x > PitStart - 0.4f && x < PitEnd + 1.6f) continue;
            Box(beams, "Beam web", new Vector3(x, 3.52f, 0.75f), new Vector3(0.08f, 0.3f, 2.7f), m.Iron);
            Box(beams, "Beam flange", new Vector3(x, 3.38f, 0.75f), new Vector3(0.24f, 0.04f, 2.7f), m.Iron);
        }
        // Damaged ceiling: broken slabs hanging at the edges of two holes, rebar sticking out.
        Transform damage = Group("Damaged ceiling", root);
        foreach (float hx in new[] { 58.5f, 74.8f, 92.5f })
        {
            Box(damage, "Hole shadow", new Vector3(hx, 3.92f, 0.6f), new Vector3(1.6f, 0.05f, 1.6f), m.Black);
            for (int i = 0; i < 3; i++)
            {
                var chunk = Box(damage, "Hanging slab", new Vector3(hx + Range(-0.9f, 0.9f), 3.55f, Range(-0.2f, 1.4f)),
                    new Vector3(Range(0.3f, 0.7f), 0.12f, Range(0.3f, 0.6f)), m.StoneDark);
                chunk.transform.rotation = Quaternion.Euler(Range(-25f, 25f), Range(0f, 90f), Range(-35f, 35f));
            }
            for (int i = 0; i < 4; i++)
            {
                var rebar = Cyl(damage, "Rebar", new Vector3(hx + Range(-0.8f, 0.8f), 3.5f, Range(0f, 1.3f)), 0.01f, Range(0.4f, 0.9f), 'y', m.Rust);
                rebar.transform.rotation = Quaternion.Euler(Range(-30f, 30f), 0f, Range(-40f, 40f));
            }
        }
    }

    // ---------------------------------------------------------------- light

    private static void BuildLamps(Transform root, Refs refs)
    {
        Transform lamps = Group("Lamps", root);
        float[] xs = { 41f, 49f, 57f, 65f, 73f, 81f, 89f, 97f, 114f, 119.5f };
        bool[] warm = { false, false, true, false, true, false, false, true, false, true };
        for (int i = 0; i < xs.Length; i++)
        {
            float x = xs[i];
            var fixture = new GameObject("Industrial lamp").transform;
            fixture.SetParent(lamps, false);
            fixture.position = new Vector3(x, 3.2f, 0.3f);
            Cyl(fixture, "Rod", new Vector3(x, 3.47f, 0.3f), 0.012f, 0.45f, 'y', m.Iron);
            Cyl(fixture, "Shade", new Vector3(x, 3.18f, 0.3f), 0.26f, 0.1f, 'y', m.Steel);
            Cyl(fixture, "Shade lip", new Vector3(x, 3.12f, 0.3f), 0.3f, 0.025f, 'y', m.Steel);
            Sphere(fixture, "Bulb", new Vector3(x, 3.08f, 0.3f), 0.075f, warm[i] ? m.Sodium : m.Fluor);
            var light = Light(fixture, "Lamp light", new Vector3(x, 2.9f, 0.3f), LightType.Point,
                warm[i] ? new Color(1f, 0.7f, 0.38f) : new Color(0.78f, 0.86f, 1f), warm[i] ? 1.3f : 1.7f, warm[i] ? 5.5f : 7.5f);
            refs.lamps.Add(light);
        }
        // Red beacons on the back wall: a turning spot inside a red lens.
        Transform beacons = Group("Emergency beacons", root);
        foreach (float x in new[] { 44f, 58f, 72f, 88f, 99.5f, 116f })
        {
            var housing = new GameObject("Beacon").transform;
            housing.SetParent(beacons, false);
            housing.position = new Vector3(x, 2.78f, 1.92f);
            Box(housing, "Base", new Vector3(x, 2.7f, 1.98f), new Vector3(0.22f, 0.08f, 0.2f), m.Iron);
            Cyl(housing, "Lens", new Vector3(x, 2.8f, 1.92f), 0.09f, 0.15f, 'y', m.RedLens);
            var spot = Light(housing, "Beacon spot", new Vector3(x, 2.8f, 1.9f), LightType.Spot, new Color(1f, 0.08f, 0.04f), 3.6f, 10f);
            spot.spotAngle = 70f;
            refs.beacons.Add(spot);
        }
        foreach (Vector3 p in new[] { new Vector3(56f, 2.4f, 0.4f), new Vector3(84f, 2.4f, 0.4f), new Vector3(106.5f, 1.2f, 0.2f) })
            refs.fill.Add(Light(beacons, "Emergency fill", p, LightType.Point, new Color(1f, 0.12f, 0.08f), 0.9f, 12f));
    }

    private static Light Light(Transform parent, string name, Vector3 at, LightType type, Color color, float intensity, float range)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        var l = go.AddComponent<Light>();
        l.type = type;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        l.renderMode = LightRenderMode.Auto;
        return l;
    }

    // ---------------------------------------------------------------- set dressing

    private static void BuildDressing(Transform root, Refs refs)
    {
        Transform d = Group("Dressing", root);
        // Puddles and damp stains.
        for (int i = 0; i < 14; i++)
        {
            float x = Range(Start + 1f, End - 3f);
            if (x > PitStart - 1.5f && x < PitEnd + 1f) continue;
            var p = Box(d, "Puddle", new Vector3(x, 0.004f, Range(-1.4f, 1.7f)), new Vector3(Range(0.5f, 1.7f), 0.004f, Range(0.35f, 0.9f)), m.Water);
            p.transform.rotation = Quaternion.Euler(0f, Range(-25f, 25f), 0f);
        }
        Box(d, "Wet floor under the jet", new Vector3(68f, 0.005f, 0.1f), new Vector3(2.4f, 0.004f, 1.6f), m.Water);
        // Electrical panels with conduits; one keeps sparking.
        foreach (float x in new[] { 51f, 63f, 79f, 113f })
        {
            Box(d, "Electrical panel", new Vector3(x, 1.45f, 1.97f), new Vector3(0.7f, 1f, 0.22f), m.Olive);
            Box(d, "Panel door seam", new Vector3(x, 1.45f, 1.855f), new Vector3(0.012f, 0.95f, 0.01f), m.Black);
            Box(d, "Panel handle", new Vector3(x + 0.22f, 1.45f, 1.85f), new Vector3(0.03f, 0.14f, 0.03f), m.Iron);
            Sphere(d, "Indicator", new Vector3(x - 0.22f, 1.85f, 1.85f), 0.025f, m.RedLens);
            Cyl(d, "Conduit", new Vector3(x - 0.15f, 2.5f, 2.0f), 0.03f, 1.1f, 'y', m.Iron);
            Cyl(d, "Conduit", new Vector3(x + 0.15f, 2.5f, 2.0f), 0.03f, 1.1f, 'y', m.Iron);
            Sign(d, "DANGER  380 V", new Vector3(x, 1.08f, 1.85f), new Vector2(0.5f, 0.13f), m.SignPlate, Color.black, 0.018f);
        }
        Sparker(d, new Vector3(79.2f, 1.9f, 1.8f), 1.7f);
        // Service platforms on the back wall with railings and a ladder.
        foreach (float x0 in new[] { 58f, 89f })
        {
            Box(d, "Platform grating", new Vector3(x0 + 3f, 1.77f, 1.75f), new Vector3(6f, 0.05f, 0.7f), m.Grate);
            Box(d, "Platform edge", new Vector3(x0 + 3f, 1.72f, 1.41f), new Vector3(6f, 0.12f, 0.03f), m.Iron);
            for (float x = x0; x <= x0 + 6.01f; x += 1f)
            {
                Box(d, "Rail post", new Vector3(x, 2.27f, 1.43f), new Vector3(0.035f, 1f, 0.035f), m.Iron);
                Box(d, "Bracket", new Vector3(x, 1.6f, 1.9f), new Vector3(0.05f, 0.3f, 0.4f), m.Iron);
            }
            Box(d, "Top rail", new Vector3(x0 + 3f, 2.76f, 1.43f), new Vector3(6f, 0.04f, 0.04f), m.Ochre);
            Box(d, "Mid rail", new Vector3(x0 + 3f, 2.3f, 1.43f), new Vector3(6f, 0.03f, 0.03f), m.Iron);
            for (int s = 0; s < 2; s++) Box(d, "Ladder rail", new Vector3(x0 - 0.2f + s * 0.4f, 0.9f, 1.92f), new Vector3(0.04f, 1.8f, 0.04f), m.Iron);
            for (float y = 0.25f; y < 1.75f; y += 0.3f) Box(d, "Ladder rung", new Vector3(x0, y, 1.92f), new Vector3(0.4f, 0.025f, 0.025f), m.Iron);
        }
        // Wall fans behind grilles.
        foreach (float x in new[] { 70.5f, 116.5f })
        {
            Cyl(d, "Fan housing", new Vector3(x, 2.15f, 2.07f), 0.75f, 0.1f, 'z', m.Steel);
            Cyl(d, "Fan well", new Vector3(x, 2.15f, 2.02f), 0.66f, 0.05f, 'z', m.Black);
            var rotor = new GameObject("Fan rotor").transform;
            rotor.SetParent(d, false);
            rotor.position = new Vector3(x, 2.15f, 1.98f);
            for (int b = 0; b < 4; b++)
            {
                var blade = Box(rotor, "Blade", rotor.position + Quaternion.Euler(0f, 0f, b * 90f) * new Vector3(0.32f, 0f, 0f), new Vector3(0.6f, 0.16f, 0.02f), m.Iron);
                blade.transform.rotation = Quaternion.Euler(0f, 0f, b * 90f) * Quaternion.Euler(25f, 0f, 0f);
            }
            Cyl(rotor, "Hub", rotor.position, 0.08f, 0.06f, 'z', m.Steel);
            for (int s = 0; s < 7; s++) Box(d, "Fan guard", new Vector3(x - 0.66f + s * 0.22f, 2.15f, 1.95f), new Vector3(0.015f, 1.4f, 0.015f), m.Iron);
            refs.fans.Add(rotor);
        }
        // Hanging chains and cables that sway.
        foreach (float x in new[] { 43f, 53f, 66f, 77f, 95f, 113f })
            refs.swinging.Add(HangingChain(d, new Vector3(x, CeilingBottom - 0.02f, Range(-0.2f, 1.2f)), Range(0.7f, 1.5f)));
        for (int i = 0; i < 9; i++)
        {
            float x = Range(Start + 2f, End - 3f);
            if (x > PitStart - 1f && x < PitEnd + 1f) continue;
            refs.swinging.Add(HangingCable(d, new Vector3(x, CeilingBottom - 0.02f, Range(-0.3f, 1.6f)), Range(0.6f, 1.4f)));
        }
        // Stacked crates, drums and a tool cart along the back.
        foreach (float x in new[] { 47.5f, 71.5f, 96.5f, 117.5f })
        {
            Box(d, "Crate", new Vector3(x, 0.3f, 1.55f), new Vector3(0.8f, 0.6f, 0.7f), m.Steel);
            Box(d, "Crate", new Vector3(x + 0.1f, 0.85f, 1.6f), new Vector3(0.6f, 0.5f, 0.55f), m.Olive);
        }
        foreach (float x in new[] { 60.5f, 99f, 115f })
        {
            Cyl(d, "Oil drum", new Vector3(x, 0.45f, 1.5f), 0.29f, 0.9f, 'y', m.Rust);
            Cyl(d, "Drum rim", new Vector3(x, 0.9f, 1.5f), 0.3f, 0.03f, 'y', m.Iron);
        }
    }

    private static Transform HangingChain(Transform parent, Vector3 top, float length)
    {
        var pivot = new GameObject("Hanging chain").transform;
        pivot.SetParent(parent, false);
        pivot.position = top;
        int count = Mathf.RoundToInt(length / 0.1f);
        for (int i = 0; i < count; i++)
        {
            var link = new GameObject("Link", typeof(MeshFilter), typeof(MeshRenderer));
            link.transform.SetParent(pivot, false);
            link.transform.localPosition = Vector3.down * (0.05f + i * 0.1f);
            link.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward) * Quaternion.Euler(0f, 0f, (i % 2) * 90f);
            link.transform.localScale = Vector3.one * 0.6f;
            link.GetComponent<MeshFilter>().sharedMesh = linkMesh;
            link.GetComponent<MeshRenderer>().sharedMaterial = m.Iron;
        }
        return pivot;
    }

    private static Transform HangingCable(Transform parent, Vector3 top, float length)
    {
        var pivot = new GameObject("Hanging cable").transform;
        pivot.SetParent(parent, false);
        pivot.position = top;
        var seg = Cyl(pivot, "Cable", top + Vector3.down * (length / 2f), 0.013f, length, 'y', m.Black);
        seg.transform.rotation = Quaternion.Euler(0f, 0f, Range(-6f, 6f));
        var end = Cyl(pivot, "Cable end", top + Vector3.down * (length + 0.1f), 0.016f, 0.2f, 'y', m.Steel);
        end.transform.rotation = Quaternion.Euler(0f, 0f, Range(-30f, 30f));
        return pivot;
    }

    private static void Sparker(Transform parent, Vector3 at, float every)
    {
        var ps = Particles(parent, "Sparking cable", at, m.Spark, false);
        var main = ps.main;
        main.loop = true;
        main.duration = every;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
        main.startColor = new Color(1f, 0.7f, 0.3f);
        main.gravityModifier = 1.3f;
        main.maxParticles = 60;
        main.playOnAwake = true;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0.1f, 14), new ParticleSystem.Burst(0.25f, 8) });
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.03f;
        Stretch(ps);
    }

    private static void BuildSigns(Transform root)
    {
        Transform s = Group("Signs", root);
        Sign(s, "SERVICE DUCT  B-7", new Vector3(43.3f, 2.3f, WallZ - 0.02f), new Vector2(1.5f, 0.3f), m.Ivory, new Color(0.08f, 0.08f, 0.08f), 0.035f);
        Sign(s, "AUTHORISED PERSONNEL ONLY", new Vector3(49.4f, 2.25f, WallZ - 0.02f), new Vector2(1.9f, 0.26f), m.SignPlate, Color.black, 0.028f);
        Sign(s, "DANGER\nHIGH PRESSURE STEAM", new Vector3(65.6f, 2.25f, WallZ - 0.02f), new Vector2(1.5f, 0.46f), m.SignPlate, Color.black, 0.034f);
        Sign(s, "MIND YOUR HEAD", new Vector3(86.4f, 2.4f, WallZ - 0.02f), new Vector2(1.3f, 0.26f), m.SignPlate, Color.black, 0.03f);
        Sign(s, "KEEP CLEAR\nCABLE SHAFT", new Vector3(98.9f, 2.25f, WallZ - 0.02f), new Vector2(1.2f, 0.46f), m.SignPlate, Color.black, 0.032f);
        Sign(s, "KITCHEN  >", new Vector3(119.9f, 2.55f, WallZ - 0.02f), new Vector2(1.2f, 0.3f), m.Ivory, new Color(0.08f, 0.08f, 0.08f), 0.04f);
        Sign(s, "04", new Vector3(54f, 3.0f, WallZ - 0.02f), new Vector2(0.4f, 0.3f), m.Ivory, Color.black, 0.05f);
        Sign(s, "05", new Vector3(80f, 3.0f, WallZ - 0.02f), new Vector2(0.4f, 0.3f), m.Ivory, Color.black, 0.05f);
        // Hazard paint on both lips of the shaft.
        for (int i = 0; i < 7; i++)
        {
            float z = -1.55f + i * 0.55f;
            Box(s, "Hazard stripe", new Vector3(PitEnd + 0.12f, 0.003f, z), new Vector3(0.22f, 0.004f, 0.22f), m.Ochre);
            Box(s, "Hazard stripe", new Vector3(PitStart - 0.12f, 0.003f, z), new Vector3(0.22f, 0.004f, 0.22f), m.Ochre);
        }
    }

    private static void BuildForeground(Transform root)
    {
        Transform f = Group("Foreground silhouettes", root);
        foreach (float x in new[] { 46.5f, 61f, 78.5f, 93f, 117f })
        {
            Cyl(f, "Riser pipe", new Vector3(x, 1.5f, -2.8f), 0.13f, 9f, 'y', m.Silhouette);
            Cyl(f, "Pipe collar", new Vector3(x, 2.2f, -2.8f), 0.18f, 0.2f, 'y', m.Silhouette);
        }
        Box(f, "Low crate", new Vector3(55.5f, -0.4f, -2.4f), new Vector3(1.4f, 1.1f, 1f), m.Silhouette);
        Box(f, "Low crate", new Vector3(88f, -0.45f, -2.5f), new Vector3(1.8f, 1f, 1f), m.Silhouette);
        Cyl(f, "Pipe elbow", new Vector3(70f, 0.1f, -2.6f), 0.35f, 2.6f, 'x', m.Silhouette);
        Cyl(f, "Pipe drop", new Vector3(71.3f, -1.2f, -2.6f), 0.35f, 2.6f, 'y', m.Silhouette);
    }

    // ---------------------------------------------------------------- the shaft and the chain

    private static void BuildShaft(Transform root, Refs refs)
    {
        Transform s = Group("Cable shaft", root);
        float mid = (PitStart + PitEnd) / 2f;
        float width = PitEnd - PitStart;
        // Lips, depths and the back wall of the shaft with a broken opening onto a lit plant room.
        Box(s, "Near lip", new Vector3(PitStart - 0.2f, -6.2f, 0.3f), new Vector3(0.4f, 12f, 4.2f), m.Concrete);
        Box(s, "Far lip", new Vector3(PitEnd + 0.2f, -6.2f, 0.3f), new Vector3(0.4f, 12f, 4.2f), m.Concrete);
        Box(s, "Shaft floor", new Vector3(mid, -12.3f, 3f), new Vector3(width + 1f, 0.4f, 12f), m.Black);
        Box(s, "Shaft back low", new Vector3(mid, -7.6f, 2.25f), new Vector3(width, 9.2f, 0.3f), m.WetConcrete);
        Box(s, "Shaft back left", new Vector3(PitStart + 0.75f, 0.45f, 2.25f), new Vector3(1.5f, 6.9f, 0.3f), m.Concrete);
        Box(s, "Shaft back right", new Vector3(PitEnd - 0.75f, 0.45f, 2.25f), new Vector3(1.5f, 6.9f, 0.3f), m.Concrete);
        Box(s, "Shaft back high", new Vector3(mid + 0.55f, 6.6f, 2.25f), new Vector3(width + 2.1f, 5.4f, 0.3f), m.Concrete);
        Box(s, "Broken ceiling left", new Vector3(PitStart - 0.25f, 3.95f, 0.95f), new Vector3(0.5f, 0.5f, 2.9f), m.StoneDark).transform.rotation = Quaternion.Euler(0f, 0f, 12f);
        Box(s, "Broken ceiling right", new Vector3(PitEnd + 1.35f, 3.95f, 0.95f), new Vector3(0.5f, 0.5f, 2.9f), m.StoneDark).transform.rotation = Quaternion.Euler(0f, 0f, -10f);
        // Plant room seen through the hole.
        Box(s, "Plant room left", new Vector3(PitStart + 1.4f, -1.5f, 6f), new Vector3(0.3f, 21f, 7.5f), m.WetConcrete);
        Box(s, "Plant room right", new Vector3(PitEnd - 1.4f, -1.5f, 6f), new Vector3(0.3f, 21f, 7.5f), m.WetConcrete);
        Box(s, "Plant room back", new Vector3(mid, -1.5f, 9.8f), new Vector3(width - 2.6f, 21f, 0.3f), m.Concrete);
        Box(s, "Catwalk", new Vector3(mid, 1.2f, 6.5f), new Vector3(width - 3f, 0.06f, 1f), m.Grate);
        Box(s, "Catwalk rail", new Vector3(mid, 2.2f, 6.02f), new Vector3(width - 3f, 0.04f, 0.04f), m.Ochre);
        for (float x = PitStart + 1.8f; x < PitEnd - 1.6f; x += 1.2f)
            Box(s, "Catwalk post", new Vector3(x, 1.7f, 6.02f), new Vector3(0.04f, 1f, 0.04f), m.Iron);
        for (int i = 0; i < 4; i++)
            Cyl(s, "Shaft pipe", new Vector3(PitStart + 2f + i * 1.6f, -2f, 8.9f), 0.16f + 0.05f * (i % 2), 22f, 'y', i % 2 == 0 ? m.Rust : m.CastIron);
        foreach (float y in new[] { -2.6f, -5.4f, -8.5f })
            Cyl(s, "Cross pipe", new Vector3(mid, y, 0.9f), 0.14f, width - 0.2f, 'x', y < -5f ? m.Rust : m.CastIron);
        Cyl(s, "Riser in the shaft", new Vector3(PitStart + 0.6f, -6f, 1.6f), 0.2f, 12f, 'y', m.CastIron);
        // Faint lights deep down.
        Light(s, "Shaft lamp", new Vector3(PitStart + 2f, -4.5f, 1.5f), LightType.Point, new Color(1f, 0.62f, 0.3f), 1.2f, 5f);
        Light(s, "Shaft lamp", new Vector3(PitEnd - 2.2f, -8.6f, 1.5f), LightType.Point, new Color(1f, 0.62f, 0.3f), 1f, 5f);
        Sphere(s, "Shaft bulb", new Vector3(PitStart + 2f, -4.4f, 1.9f), 0.07f, m.Sodium);
        Sphere(s, "Shaft bulb", new Vector3(PitEnd - 2.2f, -8.5f, 1.9f), 0.07f, m.Sodium);
        // The bright floodlight behind the chain.
        var flood = Light(s, "Floodlight", new Vector3(mid, 6.8f, 8.9f), LightType.Spot, new Color(0.92f, 0.96f, 1f), 7f, 20f);
        flood.transform.rotation = Quaternion.LookRotation(new Vector3(mid, 1.8f, -0.5f) - flood.transform.position);
        flood.spotAngle = 48f;
        flood.shadows = LightShadows.Soft;
        flood.shadowStrength = 0.85f;
        var lamp = Cyl(s, "Floodlight lens", new Vector3(mid, 6.8f, 9.55f), 0.42f, 0.05f, 'z', m.Lens);
        Cyl(s, "Floodlight housing", new Vector3(mid, 6.8f, 9.65f), 0.5f, 0.3f, 'z', m.Steel);
        var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
        glow.name = "Floodlight glow";
        Object.DestroyImmediate(glow.GetComponent<Collider>());
        glow.transform.SetParent(s, false);
        glow.transform.position = new Vector3(mid, 6.8f, 9.4f);
        glow.transform.localScale = Vector3.one * 2.4f;
        glow.GetComponent<Renderer>().sharedMaterial = m.Glow;
        glow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        // Broken cables over the shaft spit sparks now and then.
        refs.swinging.Add(HangingCable(s, new Vector3(PitStart + 0.6f, 3.7f, 0.6f), 1.6f));
        refs.swinging.Add(HangingCable(s, new Vector3(PitEnd - 0.7f, 3.7f, 1.1f), 2.1f));
        Sparker(s, new Vector3(PitStart + 0.6f, 1.95f, 0.6f), 2.3f);
        Sparker(s, new Vector3(PitEnd - 0.7f, 1.45f, 1.1f), 3.1f);

        // The girder and the heavy chain.
        Box(s, "Chain girder", new Vector3(mid, 6.62f, 0.95f), new Vector3(0.36f, 0.4f, 3.6f), m.Iron);
        Box(s, "Girder flange", new Vector3(mid, 6.4f, 0.95f), new Vector3(0.5f, 0.05f, 3.6f), m.Iron);
        Cyl(s, "Shackle", new Vector3(mid, 6.33f, 0f), 0.05f, 0.18f, 'z', m.Steel);
        var chainGo = new GameObject("Chain");
        chainGo.transform.SetParent(s, false);
        chainGo.transform.position = new Vector3(mid, 6.3f, 0f);
        var pivot = new GameObject("Chain pivot").transform;
        pivot.SetParent(chainGo.transform, false);
        pivot.position = new Vector3(mid, 6.3f, 0f);
        refs.chainPivot = pivot;
        const float pitch = 0.125f, length = 4.6f;
        int count = Mathf.CeilToInt(length / pitch);
        for (int i = 0; i < count; i++)
        {
            var link = new GameObject("Link", typeof(MeshFilter), typeof(MeshRenderer));
            link.transform.SetParent(chainGo.transform, false);
            link.transform.position = pivot.position + Vector3.down * ((i + 0.5f) * pitch);
            link.GetComponent<MeshFilter>().sharedMesh = linkMesh;
            var r = link.GetComponent<MeshRenderer>();
            r.sharedMaterial = m.Iron;
            r.shadowCastingMode = ShadowCastingMode.On;
            refs.links.Add(link.transform);
        }
        var hook = Box(chainGo.transform, "Chain weight", pivot.position + Vector3.down * (length + 0.05f), new Vector3(0.12f, 0.1f, 0.12f), m.Steel);
        refs.links.Add(hook.transform);
        var swing = chainGo.AddComponent<ChainSwing>();
        var so = new SerializedObject(swing);
        so.FindProperty("pivot").objectReferenceValue = pivot;
        var arr = so.FindProperty("links");
        arr.arraySize = refs.links.Count;
        for (int i = 0; i < refs.links.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = refs.links[i];
        so.FindProperty("chainLength").floatValue = length;
        so.FindProperty("linkPitch").floatValue = pitch;
        so.FindProperty("nearEdgeX").floatValue = PitStart;
        so.FindProperty("farEdgeX").floatValue = PitEnd;
        so.FindProperty("player").objectReferenceValue = Object.FindFirstObjectByType<SideViewPlayer>();
        so.ApplyModifiedPropertiesWithoutUndo();

        // The floor over the shaft, in breakable chunks.
        int chunks = 6;
        float w = width / chunks;
        for (int i = 0; i < chunks; i++)
        {
            float x = PitStart + w * (i + 0.5f);
            var chunk = Box(s, "Shaft floor chunk", new Vector3(x, -0.2f, 0.25f), new Vector3(w - 0.015f, 0.4f, 3.9f), m.Concrete, true);
            Box(chunk.transform, "Back strip", new Vector3(x, 0.002f, 1.35f), new Vector3(w - 0.02f, 0.004f, 1.5f), m.FloorDark);
            Crack(chunk.transform, new Vector3(x + Range(-0.4f, 0.4f), 0.004f, Range(-1.2f, 1.2f)), Range(0.6f, 1.4f), Wall: false);
            refs.pitChunks.Add(chunk.transform);
            refs.pitColliders.Add(chunk.GetComponent<Collider>());
        }
    }

    // ---------------------------------------------------------------- obstacles

    private static void BuildObstacles(Transform root, Refs refs)
    {
        Transform o = Group("Obstacles", root);

        // 1. Falling pipe, authored where it lands across the floor.
        var pipe = new GameObject("Falling pipe").transform;
        pipe.SetParent(o, false);
        pipe.position = new Vector3(54f, 0.32f, 0.2f);
        pipe.rotation = Quaternion.Euler(0f, 4f, 0f);
        var body = Cyl(pipe, "Pipe", pipe.position, 0.32f, 3.8f, 'z', m.CastIron, true);
        body.transform.rotation = pipe.rotation * body.transform.rotation;
        foreach (float dz in new[] { -1.55f, 1.6f })
        {
            var flange = Cyl(pipe, "Flange", pipe.position + pipe.rotation * new Vector3(0f, 0f, dz), 0.41f, 0.08f, 'z', m.Iron);
            flange.transform.rotation = pipe.rotation * flange.transform.rotation;
        }
        refs.fallingPipe = pipe;

        // 2. Steam: a broken riser and branch over the lane, with the jet pointing down.
        Transform steam = Group("Steam riser", o);
        Cyl(steam, "Riser", new Vector3(68f, 1.65f, 1.95f), 0.14f, 3.3f, 'y', m.CastIron);
        Cyl(steam, "Branch", new Vector3(68f, 3.25f, 1.05f), 0.14f, 1.8f, 'z', m.CastIron);
        Sphere(steam, "Elbow", new Vector3(68f, 3.25f, 1.95f), 0.17f, m.CastIron);
        var stub = Cyl(steam, "Broken end", new Vector3(68f, 3.18f, 0.1f), 0.15f, 0.22f, 'y', m.Rust);
        stub.transform.rotation = Quaternion.Euler(12f, 0f, 6f);
        Cyl(steam, "Valve wheel", new Vector3(68f, 1.3f, 1.78f), 0.17f, 0.03f, 'z', m.RedLens);
        Box(steam, "Warning lamp box", new Vector3(68.6f, 2.6f, 1.98f), new Vector3(0.16f, 0.16f, 0.12f), m.Iron);
        Sphere(steam, "Warning lamp", new Vector3(68.6f, 2.6f, 1.9f), 0.06f, m.Ochre);
        refs.steamWarningLight = Light(steam, "Warning light", new Vector3(68.6f, 2.6f, 1.6f), LightType.Point, new Color(1f, 0.45f, 0.1f), 2f, 4.5f);
        refs.steamLight = Light(steam, "Steam glow", new Vector3(68f, 1.4f, -0.3f), LightType.Point, new Color(1f, 0.96f, 0.9f), 1.2f, 4.5f);

        var jet = Particles(steam, "Steam jet", new Vector3(68f, 3.05f, 0.1f), m.Smoke, true);
        jet.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        var jm = jet.main;
        jm.loop = true;
        jm.playOnAwake = true;
        jm.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.05f);
        jm.startSpeed = new ParticleSystem.MinMaxCurve(8f, 10f);
        jm.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
        jm.startColor = new Color(0.92f, 0.94f, 0.96f, 0.6f);
        jm.gravityModifier = -0.15f;
        jm.maxParticles = 260;
        var je = jet.emission;
        je.rateOverTime = 110f;
        je.enabled = false;
        var js = jet.shape;
        js.enabled = true;
        js.shapeType = ParticleSystemShapeType.Cone;
        js.angle = 9f;
        js.radius = 0.08f;
        var jl = jet.limitVelocityOverLifetime;
        jl.enabled = true;
        jl.limit = 2.2f;
        jl.dampen = 0.06f;
        Grow(jet, 3.2f);
        Fade(jet, 0.6f);
        refs.steamJet = jet;

        var warn = Particles(steam, "Steam sputter", new Vector3(68f, 3.08f, 0.1f), m.Smoke, true);
        var wm = warn.main;
        wm.loop = false;
        wm.duration = 0.8f;
        wm.playOnAwake = false;
        wm.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
        wm.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.4f);
        wm.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
        wm.startColor = new Color(0.9f, 0.92f, 0.95f, 0.5f);
        var we = warn.emission;
        we.rateOverTime = 0f;
        we.SetBursts(new[] { new ParticleSystem.Burst(0f, 5), new ParticleSystem.Burst(0.25f, 4), new ParticleSystem.Burst(0.5f, 6) });
        warn.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        var ws = warn.shape;
        ws.enabled = true;
        ws.angle = 25f;
        ws.radius = 0.05f;
        Grow(warn, 2f);
        Fade(warn, 0.5f);
        refs.steamWarning = warn;

        // 3. The beam with the slab on it, authored where it lands on a crate stack and a console.
        var beam = new GameObject("Fallen beam").transform;
        beam.SetParent(o, false);
        beam.position = new Vector3(84f, 1.05f, 0.2f);
        Box(beam, "I-beam web", beam.position + new Vector3(0f, 0.17f, 0f), new Vector3(0.1f, 0.3f, 3.9f), m.Iron);
        Box(beam, "I-beam flange", beam.position + new Vector3(0f, 0.02f, 0f), new Vector3(0.34f, 0.05f, 3.9f), m.Iron);
        Box(beam, "I-beam flange", beam.position + new Vector3(0f, 0.32f, 0f), new Vector3(0.34f, 0.05f, 3.9f), m.Iron);
        var slab = Box(beam, "Ceiling slab", beam.position + new Vector3(0.05f, 0.55f, 0.1f), new Vector3(1.25f, 0.22f, 3.4f), m.StoneDark);
        slab.transform.rotation = Quaternion.Euler(0f, 0f, 7f);
        for (int i = 0; i < 5; i++)
        {
            var c = Box(beam, "Slab rubble", beam.position + new Vector3(Range(-0.35f, 0.35f), Range(0.75f, 1.3f), Range(-1.3f, 1.5f)),
                new Vector3(Range(0.3f, 0.6f), Range(0.2f, 0.4f), Range(0.3f, 0.7f)), i % 2 == 0 ? m.Concrete : m.StoneDark);
            c.transform.rotation = Quaternion.Euler(Range(-20f, 20f), Range(0f, 90f), Range(-20f, 20f));
        }
        for (int i = 0; i < 4; i++)
        {
            var rebar = Cyl(beam, "Rebar", beam.position + new Vector3(Range(-0.5f, 0.5f), 0.7f, Range(-1.2f, 1.2f)), 0.01f, Range(0.5f, 1f), 'y', m.Rust);
            rebar.transform.rotation = Quaternion.Euler(Range(-50f, 50f), 0f, Range(-60f, 60f));
        }
        var bc = beam.gameObject.AddComponent<BoxCollider>();
        bc.center = new Vector3(0f, 0.8f, 0f);
        bc.size = new Vector3(1.2f, 1.6f, 3.9f);
        refs.beam = beam;
        refs.beamCollider = bc;
        Box(o, "Crate stack", new Vector3(84f, 0.52f, -1.5f), new Vector3(0.7f, 1.04f, 0.5f), m.Steel);
        Box(o, "Console", new Vector3(84f, 0.52f, 1.75f), new Vector3(0.9f, 1.04f, 0.55f), m.Olive);
        Sphere(o, "Console lamp", new Vector3(84.25f, 0.9f, 1.47f), 0.03f, m.RedLens);

        // Accident: the burst main and a section of ceiling that comes down ahead of him on the back strip.
        var ceiling = Group("Falling ceiling", o);
        float[] cx = { 50.4f, 51.3f, 52.2f, 53.1f };
        for (int i = 0; i < cx.Length; i++)
        {
            var piece = Box(ceiling, i == 0 ? "Leaning panel" : "Ceiling chunk",
                new Vector3(cx[i], i == 0 ? 1.2f : 0.22f, i == 0 ? 1.85f : Range(1.1f, 1.7f)),
                i == 0 ? new Vector3(1.6f, 0.18f, 0.6f) : new Vector3(Range(0.4f, 0.7f), Range(0.3f, 0.45f), Range(0.4f, 0.6f)), m.StoneDark);
            piece.transform.rotation = i == 0 ? Quaternion.Euler(0f, 0f, 62f) : Quaternion.Euler(Range(-15f, 15f), Range(0f, 90f), Range(-15f, 15f));
            refs.ceiling.Add(piece.transform);
        }

        // Final collapse: a slab and a girder that seal the shaft edge behind him.
        var final = Group("Final collapse", o);
        var girder = Box(final, "Fallen girder", new Vector3(PitStart + 1.6f, -1.3f, 0.6f), new Vector3(5.5f, 0.35f, 0.3f), m.Iron);
        girder.transform.rotation = Quaternion.Euler(0f, 0f, -38f);
        refs.final.Add(girder.transform);
        var bigSlab = Box(final, "Fallen slab", new Vector3(PitStart + 0.9f, 0.6f, 0.4f), new Vector3(3.2f, 0.35f, 3.4f), m.StoneDark);
        bigSlab.transform.rotation = Quaternion.Euler(4f, 0f, -24f);
        refs.final.Add(bigSlab.transform);
        for (int i = 0; i < 12; i++)
        {
            var c = Box(final, "Collapse block", new Vector3(Range(PitStart - 3.4f, PitStart + 0.2f), Range(0.25f, 2.4f), Range(-1.2f, 1.8f)),
                new Vector3(Range(0.5f, 1.3f), Range(0.4f, 0.9f), Range(0.5f, 1.2f)), i % 3 == 0 ? m.Rust : i % 3 == 1 ? m.Concrete : m.StoneDark);
            c.transform.rotation = Quaternion.Euler(Range(-25f, 25f), Range(0f, 90f), Range(-25f, 25f));
            refs.final.Add(c.transform);
        }
        var duct = Box(final, "Fallen duct", new Vector3(PitStart - 1.8f, 2.4f, 0.8f), new Vector3(2.4f, 0.5f, 0.7f), m.Rust);
        duct.transform.rotation = Quaternion.Euler(0f, 10f, 35f);
        refs.final.Add(duct.transform);
    }

    private static void BuildRubble(Transform root, Refs refs)
    {
        Transform r = Group("Collapse rubble", root);
        Material[] mats = { m.Concrete, m.StoneDark, m.Rust, m.Iron, m.Concrete };
        for (float x = 34.4f; x < PitStart - 0.4f; x += 1.3f)
        {
            var heap = new GameObject("Rubble").transform;
            heap.SetParent(r, false);
            heap.position = new Vector3(x + Range(-0.3f, 0.3f), 0.3f, Range(-0.6f, 1.2f));
            int pieces = random.Next(2, 4);
            for (int i = 0; i < pieces; i++)
            {
                var b = Box(heap, "Chunk", heap.position + new Vector3(Range(-0.4f, 0.4f), Range(-0.1f, 0.6f), Range(-0.8f, 0.8f)),
                    new Vector3(Range(0.4f, 1.2f), Range(0.3f, 0.8f), Range(0.4f, 1.1f)), mats[random.Next(mats.Length)]);
                b.transform.rotation = Quaternion.Euler(Range(-30f, 30f), Range(0f, 90f), Range(-30f, 30f));
            }
            if (random.NextDouble() < 0.3)
            {
                var bar = Cyl(heap, "Bent pipe", heap.position + Vector3.up * 0.7f, 0.08f, Range(1f, 2f), 'x', m.Rust);
                bar.transform.rotation = Quaternion.Euler(Range(-20f, 20f), Range(-40f, 40f), Range(-35f, 35f));
            }
            refs.rubble.Add(heap);
        }
    }

    private static void BuildEffects(Transform root, Refs refs)
    {
        Transform fx = Group("Effects", root);
        // Motes hanging in the air the whole length of the corridor.
        var motes = Particles(fx, "Air motes", new Vector3((Start + End) / 2f, 1.9f, 0.4f), m.Motes, false);
        var mm = motes.main;
        mm.loop = true; mm.prewarm = true; mm.playOnAwake = true;
        mm.startLifetime = 9f;
        mm.startSpeed = 0.04f;
        mm.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.035f);
        mm.startColor = new Color(0.8f, 0.82f, 0.86f, 0.35f);
        mm.maxParticles = 450;
        var me = motes.emission; me.rateOverTime = 45f;
        var ms = motes.shape; ms.enabled = true; ms.shapeType = ParticleSystemShapeType.Box; ms.scale = new Vector3(End - Start, 3.4f, 3.4f);
        var mn = motes.noise; mn.enabled = true; mn.strength = 0.08f; mn.frequency = 0.3f;

        // Slow leaks at a few pipe joints.
        foreach (float x in new[] { 52f, 77.5f, 97.5f, 113.5f })
        {
            var leak = Particles(fx, "Pipe leak", new Vector3(x, 3.22f, 1.35f), m.Smoke, true);
            var lm = leak.main;
            lm.loop = true; lm.playOnAwake = true; lm.prewarm = true;
            lm.startLifetime = 3f;
            lm.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            lm.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            lm.startColor = new Color(0.85f, 0.87f, 0.9f, 0.18f);
            lm.gravityModifier = -0.03f;
            lm.maxParticles = 20;
            var le = leak.emission; le.rateOverTime = 2.5f;
            leak.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -0.3f, -1f));
            var ls = leak.shape; ls.enabled = true; ls.angle = 20f; ls.radius = 0.04f;
            Grow(leak, 3f);
            Fade(leak, 0.18f);
        }

        // The burst: a powerful jet out of the main towards the camera and down.
        var burst = Particles(fx, "Burst steam", new Vector3(47.5f, 3.2f, 1.35f), m.Smoke, true);
        burst.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -0.45f, -1f));
        var bm = burst.main;
        bm.loop = true; bm.playOnAwake = false;
        bm.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.5f);
        bm.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 7f);
        bm.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
        bm.startColor = new Color(0.92f, 0.94f, 0.96f, 0.5f);
        bm.gravityModifier = -0.1f;
        bm.maxParticles = 160;
        var be = burst.emission; be.rateOverTime = 55f;
        var bs = burst.shape; bs.enabled = true; bs.angle = 12f; bs.radius = 0.08f;
        var bl = burst.limitVelocityOverLifetime; bl.enabled = true; bl.limit = 0.8f; bl.dampen = 0.08f;
        Grow(burst, 4f);
        Fade(burst, 0.5f);
        refs.burstSteam = burst;

        // Script-emitted pools: dust, sparks, steam puffs.
        refs.dust = Pool(fx, "Dust", m.Smoke, true, new Color(0.46f, 0.43f, 0.39f, 0.55f), new Vector2(1.6f, 3f), new Vector2(0.45f, 1.2f), 0.03f, 700);
        Grow(refs.dust, 2.2f);
        Fade(refs.dust, 0.55f);
        refs.sparks = Pool(fx, "Sparks", m.Spark, false, new Color(1f, 0.62f, 0.25f, 1f), new Vector2(0.25f, 0.7f), new Vector2(0.015f, 0.04f), 1.4f, 300);
        Stretch(refs.sparks);
        refs.steamPuffs = Pool(fx, "Steam puffs", m.Smoke, true, new Color(0.92f, 0.94f, 0.96f, 0.5f), new Vector2(0.8f, 1.5f), new Vector2(0.4f, 1.1f), -0.05f, 120);
        Grow(refs.steamPuffs, 2f);
        Fade(refs.steamPuffs, 0.5f);
    }

    private static ParticleSystem Pool(Transform parent, string name, Material mat, bool sheet, Color color, Vector2 life, Vector2 size, float gravity, int max)
    {
        var ps = Particles(parent, name, Vector3.zero, mat, sheet);
        var main = ps.main;
        main.loop = true; main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.maxParticles = max;
        var e = ps.emission; e.rateOverTime = 0f;
        var s = ps.shape; s.enabled = false;
        var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.limit = 3f; lv.dampen = 0.06f;
        return ps;
    }

    private static ParticleSystem Particles(Transform parent, string name, Vector3 at, Material mat, bool sheet)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (sheet)
        {
            var t = ps.textureSheetAnimation;
            t.enabled = true;
            t.mode = ParticleSystemAnimationMode.Grid;
            t.numTilesX = 4;
            t.numTilesY = 4;
            t.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            t.startFrame = new ParticleSystem.MinMaxCurve(0f, 15f);
        }
        var rot = ps.main;
        rot.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        return ps;
    }

    private static void Grow(ParticleSystem ps, float factor)
    {
        var s = ps.sizeOverLifetime;
        s.enabled = true;
        s.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, factor));
    }

    private static void Fade(ParticleSystem ps, float peak)
    {
        var c = ps.colorOverLifetime;
        c.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.6f, 0.55f), new GradientAlphaKey(0f, 1f) });
        c.color = g;
    }

    private static void Stretch(ParticleSystem ps)
    {
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.05f;
        r.lengthScale = 1.5f;
    }

    // ---------------------------------------------------------------- wiring

    private static void Wire(Transform root, Refs refs)
    {
        var collapse = root.gameObject.AddComponent<CorridorCollapse>();
        var so = new SerializedObject(collapse);
        so.FindProperty("player").objectReferenceValue = Object.FindFirstObjectByType<SideViewPlayer>();
        so.FindProperty("escape").objectReferenceValue = Object.FindFirstObjectByType<PassageEscape>();
        so.FindProperty("guard").objectReferenceValue = Object.FindFirstObjectByType<PassagePatrol>();
        so.FindProperty("view").objectReferenceValue = Object.FindFirstObjectByType<SideViewCamera>();
        so.FindProperty("chain").objectReferenceValue = root.GetComponentInChildren<ChainSwing>();
        so.FindProperty("pitStartX").floatValue = PitStart;
        so.FindProperty("pitEndX").floatValue = PitEnd;
        so.FindProperty("kitchenDoorX").floatValue = DoorX;
        Set(so, "shakingPipes", refs.shaking);
        Set(so, "swinging", refs.swinging);
        Set(so, "fans", refs.fans);
        Set(so, "lamps", refs.lamps);
        Set(so, "beacons", refs.beacons);
        Set(so, "emergencyFill", refs.fill);
        Set(so, "fallingCeiling", refs.ceiling);
        Set(so, "rubble", refs.rubble);
        Set(so, "finalPieces", refs.final);
        Set(so, "pitChunks", refs.pitChunks);
        Set(so, "pitColliders", refs.pitColliders);
        Set(so, "beamColliders", new List<Collider> { refs.beamCollider });
        Set(so, "debrisMaterials", new List<Material> { m.Concrete, m.StoneDark, m.Rust, m.Iron });
        so.FindProperty("burstPipe").objectReferenceValue = refs.burstPipe;
        so.FindProperty("burstSteam").objectReferenceValue = refs.burstSteam;
        so.FindProperty("fallingPipe").objectReferenceValue = refs.fallingPipe;
        so.FindProperty("steamJet").objectReferenceValue = refs.steamJet;
        so.FindProperty("steamWarning").objectReferenceValue = refs.steamWarning;
        so.FindProperty("steamLight").objectReferenceValue = refs.steamLight;
        so.FindProperty("steamWarningLight").objectReferenceValue = refs.steamWarningLight;
        so.FindProperty("beam").objectReferenceValue = refs.beam;
        so.FindProperty("dust").objectReferenceValue = refs.dust;
        so.FindProperty("sparks").objectReferenceValue = refs.sparks;
        so.FindProperty("steamPuffs").objectReferenceValue = refs.steamPuffs;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Set<T>(SerializedObject so, string name, List<T> items) where T : Object
    {
        var p = so.FindProperty(name);
        p.arraySize = items.Count;
        for (int i = 0; i < items.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    // ---------------------------------------------------------------- primitives

    private static Transform Group(string name, Transform parent)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    private static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material mat, bool collider = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static GameObject Cyl(Transform parent, string name, Vector3 center, float radius, float length, char axis, Material mat, bool collider = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.rotation = axis == 'x' ? Quaternion.Euler(0f, 0f, 90f) : axis == 'z' ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
        go.transform.localScale = new Vector3(radius * 2f, length / 2f, radius * 2f);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static GameObject Sphere(Transform parent, string name, Vector3 center, float radius, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.localScale = Vector3.one * radius * 2f;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static void Sign(Transform parent, string text, Vector3 center, Vector2 size, Material plate, Color color, float charSize)
    {
        var p = Box(parent, "Sign plate", center, new Vector3(size.x, size.y, 0.025f), plate);
        p.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        var go = new GameObject(text.Replace("\n", " "));
        go.transform.SetParent(parent, false);
        go.transform.position = center + Vector3.back * 0.03f;
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 64;
        tm.characterSize = charSize;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        tm.fontStyle = FontStyle.Bold;
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.font = font;
        // Depth-tested text (the built-in font material draws through walls); same font texture.
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = WorldText != null ? WorldText : font.material;
        // Fit the lettering inside its plate.
        Bounds b = renderer.bounds;
        float fit = Mathf.Min(size.x * 0.86f / Mathf.Max(0.001f, b.size.x), size.y * 0.8f / Mathf.Max(0.001f, b.size.y));
        if (fit < 1f) tm.characterSize *= fit;
    }

    private static Material WorldText =>
        AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/KitchenVentilation/Vent world text.mat");

    private static float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);

    // ---------------------------------------------------------------- assets

    private static Mats LoadMaterials()
    {
        Material L(string path)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/" + path + ".mat");
            if (mat == null) Debug.LogWarning("Missing material " + path);
            return mat;
        }
        return new Mats
        {
            Concrete = L("Art/Kitchen/Damp concrete"), WetConcrete = L("Art/Sewer/Sewer wet concrete"),
            StoneDark = L("Art/EnvironmentKit/Materials/StoneDark"), Iron = L("Art/EnvironmentKit/Materials/Iron"),
            CastIron = L("Art/Kitchen/Pitted cast iron"), Rust = L("Art/Sewer/Sewer rust"), Steel = L("Art/Corridor/DarkMachineSteel"),
            Olive = L("Art/Corridor/OliveEnamel"), Ochre = L("Art/Corridor/SafetyOchre"), SignPlate = L("Art/Sewer/Sewer sign plate"),
            Ivory = L("Art/ServicePassage/Stencil ivory"), Water = L("Art/Kitchen/Standing water"), Damp = L("Art/Kitchen/Damp surface traces"),
            Black = L("Art/Sewer/Sewer black"), FloorDark = L("Art/EnvironmentKit/Materials/FloorDark"),
            Fluor = L("Art/KitchenAtmosphere/Fluorescent tube"), Sodium = L("Art/Kitchen/Sodium lamp glass"),
            RedLens = L("Art/KitchenVentilation/Vent red lens"), Silhouette = L("Art/ServicePassage/Foreground silhouette"),
            Trim = L("Art/ServicePassage/Utility trim"), Grate = L("Art/EnvironmentKit/Materials/GrateSteel"),
            Plaster = L("Art/ServicePassage/Corridor plaster"), Dado = L("Art/ServicePassage/Petrol dado"),
            Smoke = L("Art/KitchenVentilation/Vent smoke"), Spark = L("Art/KitchenVentilation/Vent spark"), Motes = L("Art/Sewer/Sewer motes"),
            Glow = L("Art/Sewer/Sewer lens glow"), Lens = L("Art/Sewer/Sewer floodlight lens"),
        };
    }

    // A stadium-shaped chain link, long axis along local Z, swept from a small circle.
    private static Mesh LinkMesh()
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(LinkMeshPath);
        if (mesh != null) return mesh;
        const int path = 28, ring = 8;
        const float bend = 0.045f, straight = 0.07f, tube = 0.017f;
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var tris = new List<int>();
        var centers = new Vector3[path];
        var tangents = new Vector3[path];
        float perimeter = 2f * Mathf.PI * bend + 2f * straight;
        for (int i = 0; i < path; i++)
        {
            float s = i / (float)path * perimeter;
            Vector3 c, t;
            float half = straight / 2f;
            if (s < straight) { c = new Vector3(bend, 0f, -half + s); t = Vector3.forward; }
            else if (s < straight + Mathf.PI * bend)
            {
                float a = (s - straight) / bend;
                c = new Vector3(bend * Mathf.Cos(a), 0f, half + bend * Mathf.Sin(a));
                t = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
            }
            else if (s < 2f * straight + Mathf.PI * bend) { float u = s - straight - Mathf.PI * bend; c = new Vector3(-bend, 0f, half - u); t = Vector3.back; }
            else
            {
                float a = Mathf.PI + (s - 2f * straight - Mathf.PI * bend) / bend;
                c = new Vector3(bend * Mathf.Cos(a), 0f, -half + bend * Mathf.Sin(a));
                t = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
            }
            centers[i] = c;
            tangents[i] = t.normalized;
        }
        for (int i = 0; i < path; i++)
        {
            Vector3 n1 = Vector3.Cross(tangents[i], Vector3.up).normalized;
            for (int j = 0; j < ring; j++)
            {
                float a = j / (float)ring * Mathf.PI * 2f;
                Vector3 n = n1 * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
                verts.Add(centers[i] + n * tube);
                normals.Add(n);
                int i2 = (i + 1) % path, j2 = (j + 1) % ring;
                int a0 = i * ring + j, a1 = i2 * ring + j, a2 = i2 * ring + j2, a3 = i * ring + j2;
                tris.AddRange(new[] { a0, a2, a1, a0, a3, a2 });
            }
        }
        mesh = new Mesh { name = "Chain link" };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, LinkMeshPath);
        AssetDatabase.SaveAssets();
        return mesh;
    }
}
