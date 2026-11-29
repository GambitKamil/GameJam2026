using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Puts a steel double door into the open loading portal at the end of the laundry (Kitchen scene).
// Menu: Game Jam / Laundry exit door. Safe to run again: the root "Laundry exit door" is rebuilt.
public static class LaundryExitDoorPass
{
    private const string KitchenScene = "Assets/_Game/Scenes/Levels/Kitchen.unity";
    private const string RootName = "Laundry exit door";
    private const float DoorX = 42.32f;
    private const float BackHinge = 1.17f, FrontHinge = -1.13f, LeafHeight = 2.62f;

    [MenuItem("Game Jam/Laundry exit door")]
    public static void RunFromMenu() => Debug.Log(Run());

    public static string Run()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play Mode first.");
        var scene = EditorSceneManager.OpenScene(KitchenScene, OpenSceneMode.Single);
        var old = GameObject.Find(RootName);
        if (old != null) Object.DestroyImmediate(old);

        Material dark = Mat("Corridor/DarkMachineSteel"), steel = Mat("Corridor/BrushedServiceSteel"),
            ochre = Mat("Corridor/SafetyOchre"), glass = Glass();
        var root = new GameObject(RootName).transform;
        root.position = new Vector3(DoorX, 0f, 0f);

        // Front post so the near leaf has something to hang on (the portal only had a rear jamb).
        Box(root, "Front jamb", new Vector3(0f, 1.39f, FrontHinge - 0.09f), new Vector3(0.46f, 2.79f, 0.17f), steel, false);
        Box(root, "Door stop", new Vector3(0.06f, LeafHeight + 0.03f, 0.02f), new Vector3(0.06f, 0.06f, 2.36f), dark, false);

        Transform back = Leaf(root, "Back leaf hinge", BackHinge, -1, dark, steel, ochre, glass, out Transform handle);
        Transform front = Leaf(root, "Front leaf hinge", FrontHinge, 1, dark, steel, ochre, glass, out _);

        var blocker = new GameObject("Closed door blocker").AddComponent<BoxCollider>();
        blocker.transform.SetParent(root, false);
        blocker.transform.localPosition = new Vector3(0f, 1.35f, 0.02f);
        blocker.size = new Vector3(0.2f, 2.7f, 2.4f);

        var approach = new GameObject("Door approach").transform;
        approach.SetParent(root, false);
        approach.localPosition = new Vector3(-0.5f, 0f, 0f);   // where the closed door stops him (no step back)
        var through = new GameObject("Through the door").transform;
        through.SetParent(root, false);
        through.localPosition = new Vector3(0.78f, 0f, 0f);

        var door = root.gameObject.AddComponent<LaundryExitDoor>();
        Link(door, "player", Object.FindFirstObjectByType<SideViewPlayer>());
        Link(door, "backLeaf", back);
        Link(door, "frontLeaf", front);
        Link(door, "blocker", blocker);
        Link(door, "approach", approach);
        Link(door, "through", through);
        Link(door, "handle", handle);
        Link(door, "latch", Source(root, "Door latch"));
        Link(door, "hinge", Source(root, "Door hinge"));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "Laundry exit door built at x " + DoorX;
    }

    // side: the leaf runs from its hinge toward +Z (1) or -Z (-1).
    private static Transform Leaf(Transform root, string name, float hingeZ, int side, Material dark, Material steel,
        Material ochre, Material glass, out Transform handle)
    {
        var hinge = new GameObject(name).transform;
        hinge.SetParent(root, false);
        hinge.localPosition = new Vector3(0f, 0f, hingeZ);
        const float width = 1.15f;
        float mid = side * width * 0.5f;
        Box(hinge, "Leaf", new Vector3(0f, LeafHeight * 0.5f, mid), new Vector3(0.06f, LeafHeight, width), dark, true);
        Box(hinge, "Kick plate", new Vector3(-0.035f, 0.18f, mid), new Vector3(0.012f, 0.3f, width - 0.08f), steel, false);
        Box(hinge, "Kick plate", new Vector3(0.035f, 0.18f, mid), new Vector3(0.012f, 0.3f, width - 0.08f), steel, false);
        Box(hinge, "Window frame", new Vector3(-0.034f, 1.9f, mid), new Vector3(0.014f, 0.56f, 0.5f), steel, false);
        Box(hinge, "Wired glass", new Vector3(-0.042f, 1.9f, mid), new Vector3(0.006f, 0.46f, 0.4f), glass, false);
        Box(hinge, "Wired glass", new Vector3(0.042f, 1.9f, mid), new Vector3(0.006f, 0.46f, 0.4f), glass, false);
        for (int i = 0; i < 3; i++)
            Box(hinge, "Hinge knuckle", new Vector3(0f, 0.35f + i * 0.95f, 0.02f * side), new Vector3(0.07f, 0.16f, 0.07f), steel, false);
        // Push bar across the leaf on the prisoner's side, painted safety yellow.
        Box(hinge, "Push bar", new Vector3(-0.07f, 1.02f, mid), new Vector3(0.04f, 0.05f, width - 0.25f), ochre, false);
        var h = Box(hinge, "Handle", new Vector3(-0.08f, 1.05f, side * (width - 0.12f)), new Vector3(0.05f, 0.18f, 0.05f), steel, false);
        handle = h.transform;
        var stencil = Box(hinge, "Exit stripe", new Vector3(-0.033f, 2.38f, mid), new Vector3(0.006f, 0.08f, width - 0.1f), ochre, false);
        _ = stencil;
        return hinge;
    }

    private static Material Mat(string path)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Art/{path}.mat");
        if (m == null) throw new InvalidOperationException($"Missing material Assets/_Game/Art/{path}.mat");
        return m;
    }

    private static Material Glass()
    {
        const string path = "Assets/_Game/Art/Sewer/Exit door glass.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_Color", new Color(0.25f, 0.22f, 0.16f));
        m.SetFloat("_Glossiness", 0.8f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.4f) * 0.35f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static GameObject Box(Transform parent, string name, Vector3 local, Vector3 size, Material m, bool solid)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
        else Object.DestroyImmediate(go.GetComponent<Collider>());   // the blocker does the colliding
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        if (Mathf.Min(size.x, Mathf.Min(size.y, size.z)) < 0.03f) r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    private static AudioSource Source(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        return s;
    }

    private static void Link(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field) ?? throw new InvalidOperationException($"{target.GetType().Name}.{field} not found");
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
