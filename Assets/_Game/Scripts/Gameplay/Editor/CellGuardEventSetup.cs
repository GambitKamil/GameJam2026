using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Builds the guard event into the Cell scene (safe to run again: it replaces what it made before).
//   - copies the corridor's night patrol guard (same Blender model, uniform, cap, torch, clips) into the
//     Cell scene, without the corridor patrol script, and saves it as the CellGuard prefab variant
//   - adds "Cell Guard Event": door, hiding, search, neutralize, torch drop, keys, checkpoint, camera
//   - adds the corridor spill light and the doorway glow card
// The Corridor scene itself is opened read-only and closed without saving.
public static class CellGuardEventSetup
{
    private const string EventName = "Cell Guard Event";
    private const string GuardName = "Cell Guard";
    private const string PrefabFolder = "Assets/_Game/Prefabs/Characters";
    private const string ArtFolder = "Assets/_Game/Art/Cell/GuardEvent";

    [MenuItem("Game Jam/Cell/Set up guard event")]
    public static void RunFromMenu() => Debug.Log(Run());

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return "Stop Play mode first.";
        string cellPath = ScenePath(GameManager.CellScene);
        string corridorPath = ScenePath(GameManager.CorridorScene);
        if (cellPath == null || corridorPath == null)
            return "Cell or Corridor scene not found in the build settings.";

        Scene cell = EditorSceneManager.OpenScene(cellPath, OpenSceneMode.Single);
        foreach (GameObject root in cell.GetRootGameObjects())
            if (root.name == EventName || root.name == GuardName || root.name == "Corridor Spill" || root.name == "Corridor Doorway Glow")
                Object.DestroyImmediate(root);

        // ---- the guard, copied from the corridor
        Scene corridor = EditorSceneManager.OpenScene(corridorPath, OpenSceneMode.Additive);
        PassagePatrol patrol = corridor.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PassagePatrol>(true))
            .FirstOrDefault(p => p.name == "Night patrol") ??
            corridor.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PassagePatrol>(true)).FirstOrDefault();
        if (patrol == null)
        {
            EditorSceneManager.CloseScene(corridor, true);
            return "No corridor guard found.";
        }
        GameObject guardObject = Object.Instantiate(patrol.gameObject);
        guardObject.name = GuardName;
        SceneManager.MoveGameObjectToScene(guardObject, cell);
        EditorSceneManager.CloseScene(corridor, true);

        Object.DestroyImmediate(guardObject.GetComponent<PassagePatrol>());
        foreach (var bridge in guardObject.GetComponentsInChildren<GuardAnimatorBridge>(true))
            Object.DestroyImmediate(bridge);
        guardObject.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        guardObject.transform.localScale = Vector3.one;

        Animator model = guardObject.GetComponentInChildren<Animator>(true);
        // In the corridor the root's rotation 0 faces +X. Here the root's own forward is the way he faces
        // (yaw 90 = +X): turn the model (a direct child) to look along the root's forward.
        Vector3 modelForward = Vector3.ProjectOnPlane(model.transform.forward, Vector3.up).normalized;
        Quaternion fix = Quaternion.FromToRotation(modelForward, Vector3.forward);
        model.transform.localRotation = fix * model.transform.localRotation;
        model.transform.localPosition = fix * model.transform.localPosition;

        Light torch = guardObject.GetComponentsInChildren<Light>(true).FirstOrDefault(l => l.type == LightType.Spot);
        Renderer haze = guardObject.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "Visible dust cone");
        SkinnedMeshRenderer flashlight = guardObject.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .FirstOrDefault(r => r.name.Contains("Flashlight"));
        DetectionMeter meter = guardObject.GetComponent<DetectionMeter>();
        if (torch != null)
        {
            // One shadowed torch is the guard's whole lighting cost on a phone.
            torch.shadows = LightShadows.Hard;
            torch.renderMode = LightRenderMode.ForcePixel;
        }

        var capsule = guardObject.AddComponent<CapsuleCollider>();
        capsule.center = new Vector3(0f, 0.9f, 0f);
        capsule.radius = 0.26f;
        capsule.height = 1.8f;
        var body = guardObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        var controller = guardObject.AddComponent<CellGuardController>();
        Set(controller, "model", model);
        Set(controller, "torch", torch);
        Set(controller, "torchHaze", haze);
        Set(controller, "flashlightMesh", flashlight);
        Set(controller, "meter", meter);

        // Meshes made in the corridor scene (the haze cone) must become assets before a prefab can keep them.
        Directory.CreateDirectory(PrefabFolder);
        Directory.CreateDirectory(ArtFolder);
        foreach (MeshFilter filter in guardObject.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = filter.sharedMesh;
            if (mesh == null || !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(mesh))) continue;
            string path = $"{ArtFolder}/CellGuard_{Safe(filter.name)}.asset";
            AssetDatabase.DeleteAsset(path);
            Mesh copy = Object.Instantiate(mesh);
            AssetDatabase.CreateAsset(copy, path);
            filter.sharedMesh = copy;
        }
        PrefabUtility.SaveAsPrefabAssetAndConnect(guardObject, $"{PrefabFolder}/CellGuard.prefab", InteractionMode.AutomatedAction);

        // ---- the scene pieces it works with
        CellEscape escape = Object.FindFirstObjectByType<CellEscape>();
        SideViewPlayer player = Object.FindFirstObjectByType<SideViewPlayer>();
        Camera view = Camera.main;
        Transform exit = escape.ExitDoor;
        Transform gate = escape.Gate;
        Transform env = GameObject.Find("Ali Cell Environment").transform;
        Transform bedFrame = env.Find("Cell Furniture/Bed Frame");
        Renderer bunk = bedFrame != null ? bedFrame.GetComponentInChildren<Renderer>() : null;
        Transform table = env.Find("Cell Furniture/SteelCellTable");
        Transform keyTemplate = env.Find("Wall-Hung Key/Hanging Key");

        float laneZ = 0.3f;
        Vector3 outside = new Vector3(exit.position.x + 2.2f, 0f, 0f);
        guardObject.transform.position = new Vector3(outside.x, 0f, laneZ);
        guardObject.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
        guardObject.SetActive(false);

        // Corridor spill: one spot light, used under the door, then through the doorway.
        var spill = new GameObject("Corridor Spill").AddComponent<Light>();
        SceneManager.MoveGameObjectToScene(spill.gameObject, cell);
        spill.type = LightType.Spot;
        spill.color = new Color(0.86f, 0.9f, 1f);
        spill.renderMode = LightRenderMode.ForcePixel;
        spill.shadows = LightShadows.None;
        spill.enabled = false;

        // A white card filling the doorway from behind: the lit corridor seen through the open door.
        var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
        glow.name = "Corridor Doorway Glow";
        Object.DestroyImmediate(glow.GetComponent<Collider>());
        glow.transform.SetPositionAndRotation(new Vector3(exit.position.x + 0.55f, 1.15f, 0f), Quaternion.Euler(0f, 90f, 0f));
        glow.transform.localScale = new Vector3(1.5f, 2.4f, 1f);
        string glowPath = $"{ArtFolder}/CorridorDoorwayGlow.mat";
        var glowMaterial = AssetDatabase.LoadAssetAtPath<Material>(glowPath);
        if (glowMaterial == null)
        {
            glowMaterial = new Material(Shader.Find("Unlit/Color")) { color = new Color(0.92f, 0.95f, 1f) };
            AssetDatabase.CreateAsset(glowMaterial, glowPath);
        }
        var glowRenderer = glow.GetComponent<MeshRenderer>();
        glowRenderer.sharedMaterial = glowMaterial;
        glowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        glowRenderer.receiveShadows = false;
        glowRenderer.enabled = false;

        // ---- the event object
        var eventRoot = new GameObject(EventName);
        SceneManager.MoveGameObjectToScene(eventRoot, cell);
        var director = eventRoot.AddComponent<CellCameraDirector>();
        var hiding = eventRoot.AddComponent<BedHidingController>();
        var drop = eventRoot.AddComponent<FlashlightDropController>();
        var keys = eventRoot.AddComponent<GuardKeyPickup>();
        var search = eventRoot.AddComponent<GuardSearchController>();
        var neutralize = eventRoot.AddComponent<GuardNeutralizationController>();
        var door = eventRoot.AddComponent<CellExitDoorController>();
        var checkpoint = eventRoot.AddComponent<CellCheckpointController>();

        Set(director, "view", view);
        Set(director, "follow", view.GetComponent<SideViewCamera>());

        Set(hiding, "player", player);
        Set(hiding, "cell", escape);
        Set(hiding, "bunkFrame", bunk);
        Set(hiding, "neutralizer", neutralize);
        Set(hiding, "cameraDirector", director);

        Set(drop, "cameraDirector", director);

        Set(keys, "player", player);
        Set(keys, "keyTemplate", keyTemplate);

        Set(search, "guard", controller);
        Set(search, "player", player);
        Set(search, "hiding", hiding);
        Set(search, "cameraDirector", director);

        Set(neutralize, "player", player);
        Set(neutralize, "guard", controller);
        Set(neutralize, "search", search);
        Set(neutralize, "hiding", hiding);
        Set(neutralize, "flashlight", drop);
        Set(neutralize, "keys", keys);
        Set(neutralize, "cameraDirector", director);

        Set(door, "cell", escape);
        Set(door, "guard", controller);
        Set(door, "search", search);
        Set(door, "neutralizer", neutralize);
        Set(door, "hiding", hiding);
        Set(door, "keys", keys);
        Set(door, "cameraDirector", director);
        Set(door, "corridorLight", spill);
        Set(door, "doorwayGlow", glowRenderer);
        Set(door, "tensionMusic", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/Music/Levels/CorridorTension.ogg"));
        SetVector(door, "guardOutside", outside);
        SetFloat(door, "guardInsideX", exit.position.x - 1.25f);
        SetVector(door, "underDoorLightPosition", new Vector3(exit.position.x + 0.55f, 0.12f, 0f));
        SetVector(door, "doorwayLightPosition", new Vector3(exit.position.x + 1.8f, 2.4f, -1.2f));
        SetVector(door, "doorwayLightTarget", new Vector3(exit.position.x - 3.5f, 1.0f, 1.9f));

        Set(checkpoint, "cell", escape);
        SetVector(checkpoint, "standAt", new Vector3(gate.position.x + 1.3f, 0f, 0f));

        // The search route: the open gate, the table, the key's hook, the far wall, the rest of the cell.
        Vector3 hook = keyTemplate != null ? keyTemplate.position : new Vector3(2.4f, 1.7f, 1.9f);
        Vector3 tableTop = table != null ? table.position + new Vector3(0f, 0.85f, 0.3f) : new Vector3(-3.4f, 0.85f, 1.4f);
        float bunkFar = bunk != null ? bunk.bounds.min.x : -6.7f;
        var route = new List<GuardSearchController.Stop>
        {
            new GuardSearchController.Stop { name = "Open gate", standX = gate.position.x + 1.05f, look = gate.position + new Vector3(0f, 1.1f, 0.1f), seconds = 3.2f, sweep = 0.3f },
            new GuardSearchController.Stop { name = "Table", standX = tableTop.x + 1.15f, look = tableTop, seconds = 3.4f, sweep = 0.3f, lookBack = true },
            new GuardSearchController.Stop { name = "Key hook", standX = hook.x - 0.5f, look = hook, seconds = 6.5f, sweep = 0.25f },
            new GuardSearchController.Stop { name = "Far wall", standX = bunkFar + 2.6f, look = new Vector3(bunkFar - 0.6f, 1.3f, 1.2f), seconds = 4.5f, sweep = 0.5f },
            new GuardSearchController.Stop { name = "Rest of the cell", standX = exit.position.x - 2.6f, look = new Vector3(exit.position.x - 0.8f, 0.6f, -0.6f), seconds = 4.5f, sweep = 0.6f, lookBack = true },
        };
        search.SetRoute(route);
        EditorUtility.SetDirty(search);

        EditorSceneManager.MarkSceneDirty(cell);
        EditorSceneManager.SaveScene(cell);
        AssetDatabase.SaveAssets();
        return $"Cell guard event set up: guard '{model.name}' (torch {(torch != null)}, haze {(haze != null)}, " +
               $"flashlight mesh {(flashlight != null)}, meter {(meter != null)}), bunk {(bunk != null ? bunk.name : "MISSING")}, " +
               $"key template {(keyTemplate != null)}, route {route.Count} stops.";
    }

    private static string ScenePath(string name) =>
        EditorBuildSettings.scenes.Select(s => s.path).FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == name);

    private static string Safe(string name) => new string(name.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());

    private static void Set(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Debug.LogWarning($"{target.GetType().Name}.{field} not found"); return; }
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetVector(Object target, string field, Vector3 value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).vector3Value = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetFloat(Object target, string field, float value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
