using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Water kit setup: materials, prop import settings and a sandbox to try the splash.
public static class WaterSetup
{
    const string Dir = "Assets/_Game/Art/Water/";
    const string Props = "Assets/_Game/Art/Props/";
    const string TestScene = "Assets/_Game/Scenes/Sandbox/WaterTest.unity";

    [MenuItem("Tools/Water/Create Water Assets")]
    public static void CreateAssets()
    {
        Material Mat(string name, string shader)
        {
            string path = Dir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            return m;
        }
        Mat("PrisonWater", "GameJam/PrisonWater").SetFloat("_WaveAmp", 0.02f);
        Mat("WaterSplashDots", "GameJam/WaterSplashParticle").SetFloat("_Softness", 0.7f);
        var ring = Mat("WaterSplashRing", "GameJam/WaterSplashParticle");
        ring.SetFloat("_Ring", 1f); ring.SetFloat("_Softness", 0.4f);
        Mat("PrisonWaterVolume", "GameJam/PrisonWaterVolume");

        // Blender props: the valve keeps its "Turn" take as a legacy clip, the ladder is static.
        var valve = (ModelImporter)AssetImporter.GetAtPath(Props + "ValveWheel/ValveWheel.fbx");
        if (valve != null)
        {
            valve.animationType = ModelImporterAnimationType.Legacy;
            valve.importAnimation = true;
            var clips = valve.defaultClipAnimations;
            foreach (var c in clips) { c.name = "Turn"; c.wrapMode = WrapMode.ClampForever; }
            valve.clipAnimations = clips;
            valve.SaveAndReimport();
        }
        foreach (string still in new[] { "Ladder", "PoolEdge" })
        {
            var model = (ModelImporter)AssetImporter.GetAtPath(Props + still + "/" + still + ".fbx");
            if (model == null) continue;
            model.animationType = ModelImporterAnimationType.None;
            model.importAnimation = false;
            model.SaveAndReimport();
        }
        // The two-hand lever keeps its "Throw" take as a legacy clip; LeverStationSync scrubs it with the prisoner.
        var lever = (ModelImporter)AssetImporter.GetAtPath(Props + "WaterLever/WaterLever.fbx");
        if (lever != null)
        {
            lever.animationType = ModelImporterAnimationType.Legacy;
            lever.importAnimation = true;
            var clips = lever.defaultClipAnimations;
            foreach (var c in clips) { c.name = "Throw"; c.wrapMode = WrapMode.ClampForever; }
            lever.clipAnimations = clips;
            lever.SaveAndReimport();
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Water assets ready.");
    }

    [MenuItem("Tools/Water/Build Water Test Scene")]
    public static void BuildTestScene()
    {
        CreateAssets();
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.05f, 0.06f, 0.08f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.03f, 0.04f, 0.05f);
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.04f;

        var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cam.tag = "MainCamera";
        cam.transform.position = new Vector3(-0.6f, 0.9f, -7.2f);
        cam.transform.rotation = Quaternion.Euler(5f, 0f, 0f);
        var c = cam.GetComponent<Camera>();
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.02f, 0.025f, 0.03f);
        c.fieldOfView = 45f;

        var moon = new GameObject("Cold key light", typeof(Light)).GetComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.55f, 0.65f, 0.8f);
        moon.intensity = 0.35f;
        moon.transform.rotation = Quaternion.Euler(35f, 20f, 0f);

        var lamp = new GameObject("Amber lamp", typeof(Light)).GetComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, 0.62f, 0.25f);
        lamp.intensity = 2.2f;
        lamp.range = 6f;
        lamp.transform.position = new Vector3(1.5f, 2.8f, 0.6f);

        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "Back wall";
        wall.transform.position = new Vector3(0f, 0.5f, 2.2f);
        wall.transform.localScale = new Vector3(14f, 6f, 0.3f);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Pool floor";
        floor.transform.position = new Vector3(0f, -2.6f, 0f);
        floor.transform.localScale = new Vector3(14f, 0.3f, 5f);

        var water = new GameObject("Water", typeof(MeshFilter), typeof(MeshRenderer));
        water.transform.position = new Vector3(0f, 0f, 0f);
        var surface = water.AddComponent<WaterSurface>();
        var data = new SerializedObject(surface);
        data.FindProperty("surfaceMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(Dir + "PrisonWater.mat");
        data.FindProperty("splashDots").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(Dir + "WaterSplashDots.mat");
        data.FindProperty("splashRing").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(Dir + "WaterSplashRing.mat");
        data.FindProperty("volumeMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(Dir + "PrisonWaterVolume.mat");
        data.ApplyModifiedPropertiesWithoutUndo();
        surface.enabled = false; surface.enabled = true;

        // The clips are authored against these props: the wheel centre 0.46 m ahead of the treading prisoner's
        // root and 1.42 m above it, the ladder 0.24 m ahead of the climber (who rises 0.45 m/s).
        // The valve is on the back wall under the water and faces the camera; the prisoner faces the wall.
        // Wheel centre relative to his root: 0.40 m ahead, 1.30 m up, 0.30 m to his left (not hidden by his head).
        var wallward = Quaternion.identity;
        Vector3 valveHero = new Vector3(2.4f, -2.6f, 1.25f), ladderHero = new Vector3(-4f, -1.2f, 1.4f);
        Prisoner("Fall_Flail_Loop", new Vector3(0f, 1.3f, 0.4f), Quaternion.Euler(0f, -90f, 0f), 0f);
        Prisoner("Water_Tread_Loop", new Vector3(-1.6f, -1.3f, 0.4f), Quaternion.Euler(0f, 160f, 0f), 0f);
        Prisoner("TurnValve_Water", valveHero, wallward, 0f);
        Prisoner("Swim_Up_Loop", new Vector3(0.6f, -2.2f, 0.6f), wallward, 0f);
        Prisoner("ClimbLadder_Loop", ladderHero, Quaternion.identity, 0.45f);
        // Measured in the sandbox: the wheel needs a quarter turn more than the prisoner to face him.
        var valve = Place("ValveWheel", valveHero + wallward * new Vector3(-0.30f, 1.30f, 0.40f), wallward * Quaternion.Euler(0f, 90f, 0f));
        if (valve != null)
        {
            var spin = valve.GetComponentInChildren<Animation>();
            spin.playAutomatically = true;
            spin.wrapMode = WrapMode.Loop;
        }
        Place("Ladder", ladderHero + new Vector3(0f, 0f, 0.24f), Quaternion.identity);

        var drop = new GameObject("Splash test dropper").AddComponent<WaterDropTest>();
        drop.transform.position = new Vector3(0f, 4f, 0f);

        BuildExitStations();

        EditorSceneManager.SaveScene(scene, TestScene);
        Debug.Log("Water test scene saved: " + TestScene + " (Play: a crate drops every 3 s, Space drops one now).");
    }

    // The pool edge and the two-hand lever at the right end of the pool. The clips move the body away from the
    // rig root exactly as authored in Blender (Root = Original), so the props sit at the Blender offsets:
    // deck edge 0.42 m ahead of the treading prisoner and 1.60 m above his root (35 cm above the water);
    // lever pivot 0.72 m ahead of the standing prisoner.
    public const string ExitStationsName = "Exit stations";
    static readonly Vector3 ClimbRoot = new Vector3(4.58f, -1.25f, 0.4f);
    const float EdgeAhead = 0.42f, DeckUp = 1.60f, LeverAhead = 0.72f;

    [MenuItem("Tools/Water/Add Exit Stations To Water Test")]
    public static void AddExitStationsToTestScene()
    {
        CreateAssets();
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        var scene = EditorSceneManager.OpenScene(TestScene, OpenSceneMode.Single);
        BuildExitStations();
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Exit stations (pool edge climb-out, two-hand lever) added to " + TestScene);
    }

    static void BuildExitStations()
    {
        var old = GameObject.Find(ExitStationsName);
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject(ExitStationsName).transform;
        var facing = Quaternion.Euler(0f, 90f, 0f);          // the prisoner faces +X, along the pool
        var propTurn = Quaternion.Euler(0f, 180f, 0f);       // these props were exported from the +X station set

        var climber = Prisoner("Water_ClimbOut", ClimbRoot, facing, 0f);
        Vector3 deck = ClimbRoot + new Vector3(EdgeAhead, DeckUp, 0f);
        var edge = Place("PoolEdge", deck, propTurn);

        Vector3 leverRoot = deck + new Vector3(1.20f, 0f, 0f);
        var thrower = Prisoner("PullLever_TwoHands", leverRoot, facing, 0f);
        var lever = Place("WaterLever", leverRoot + new Vector3(LeverAhead, 0f, 0f), propTurn);
        foreach (var go in new[] { climber, edge, thrower, lever })
            if (go != null) go.transform.SetParent(root, true);
        if (thrower == null || lever == null) return;

        var anim = lever.GetComponentInChildren<Animation>();
        anim.playAutomatically = false;
        var sync = thrower.AddComponent<LeverStationSync>();
        var data = new SerializedObject(sync);
        data.FindProperty("lever").objectReferenceValue = anim;
        foreach (var r in lever.GetComponentsInChildren<Renderer>())
            if (r.name == "Water lever signal lamp")
                data.FindProperty("lamp").objectReferenceValue = r;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    static GameObject Prisoner(string state, Vector3 position, Quaternion rotation, float rise)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Characters/Prisoner/Prisoner_Final.fbx");
        if (model == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        go.name = "Prisoner " + state;
        go.transform.SetPositionAndRotation(position, rotation);
        var animator = go.GetComponent<Animator>();
        if (animator == null) animator = go.AddComponent<Animator>();
        animator.runtimeAnimatorController =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Game/Animations/Prisoner/Prisoner.controller");
        var data = new SerializedObject(go.AddComponent<AnimatorStateLoop>());
        data.FindProperty("state").stringValue = state;
        data.FindProperty("riseSpeed").floatValue = rise;
        data.ApplyModifiedPropertiesWithoutUndo();
        go.AddComponent<UnderwaterBubbles>();
        return go;
    }

    // The prop goes under a holder named "<Prop> holder"; the FBX root keeps the importer's Blender Z-up rotation.
    public static GameObject Place(string prop, Vector3 position, Quaternion rotation)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Props + prop + "/" + prop + ".fbx");
        if (asset == null) return null;
        var holder = new GameObject(prop + " holder");
        holder.transform.SetPositionAndRotation(position, rotation);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, holder.transform);
        go.transform.localPosition = Vector3.zero;
        return holder;
    }
}
