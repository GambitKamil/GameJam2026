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
        var ladder = (ModelImporter)AssetImporter.GetAtPath(Props + "Ladder/Ladder.fbx");
        if (ladder != null)
        {
            ladder.animationType = ModelImporterAnimationType.None;
            ladder.importAnimation = false;
            ladder.SaveAndReimport();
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

        EditorSceneManager.SaveScene(scene, TestScene);
        Debug.Log("Water test scene saved: " + TestScene + " (Play: a crate drops every 3 s, Space drops one now).");
    }

    static void Prisoner(string state, Vector3 position, Quaternion rotation, float rise)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Characters/Prisoner/Prisoner_Final.fbx");
        if (model == null) return;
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
