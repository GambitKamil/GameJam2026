using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// DRAFT: puts the Blender prisoner and the Blender props into Shukri's four route levels.
// Idempotent: running it again rebuilds only the "Blender ..." children it owns.
public static class PrisonerLevelIntegration
{
    const string Props = "Assets/_Game/Art/Props/";
    const string Prefix = "Blender ";

    static readonly string[] Levels =
    {
        "Assets/_Game/Scenes/Levels/Cell.unity",
        "Assets/_Game/Scenes/Sandbox/Corridor.unity",
        "Assets/_Game/Scenes/Levels/Kitchen.unity",
        "Assets/_Game/Scenes/Levels/Kitchen_Ventilation.unity",
    };

    enum Fit { Largest, Height }

    [MenuItem("Tools/Prisoner/Integrate Into Route Levels")]
    public static void IntegrateAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        foreach (string path in Levels)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            PrisonerSetup.InstallOnPlayer();
            string report = string.Join(", ", DressScene(scene.name));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"Prisoner integration: {scene.name} saved. Props: {report}");
        }
    }

    static IEnumerable<string> DressScene(string scene)
    {
        switch (scene)
        {
            case "Cell":
                foreach (Transform loaf in FindAll("Bread Loaf"))
                    yield return Swap(loaf, "Bread", Fit.Largest, false);
                foreach (Transform piece in FindAll("Bread Piece 1", "Bread Piece 2", "Bread Piece 3", "Bread Piece 4"))
                    yield return Swap(piece, "Bread", Fit.Largest, false);
                foreach (Transform key in FindAll("Hanging Key"))
                    yield return Swap(key, "Keyring", Fit.Height, false);
                break;

            case "Corridor":
                var plate = Object.FindFirstObjectByType<PlateGate>();
                if (plate != null)
                {
                    var leaf = new SerializedObject(plate).FindProperty("leaf").objectReferenceValue as Transform;
                    if (leaf != null)
                        yield return Swap(leaf, "LiftGate", Fit.Height, false);
                    yield return AddTestGate(plate.transform);
                }
                break;

            case "Kitchen_Ventilation":
                foreach (var lever in Object.FindObjectsByType<LeverController>(FindObjectsSortMode.None))
                    yield return Swap(lever.transform, "FloorLever", Fit.Height, true);
                var hiding = Object.FindFirstObjectByType<CartHidingController>();
                if (hiding != null)
                {
                    var cover = new SerializedObject(hiding).FindProperty("cover").objectReferenceValue as GameObject;
                    yield return Swap(hiding.transform, "LaundryCart", Fit.Height, true, cover != null ? cover.transform : null);
                }
                break;
        }
    }

    static IEnumerable<Transform> FindAll(params string[] names)
    {
        var scene = EditorSceneManager.GetActiveScene();
        return scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .Where(t => names.Contains(t.name));
    }

    // Puts the Blender model under the placeholder, fitted to its bounds, and hides the placeholder meshes.
    // keepVisible stays drawn (e.g. the cart canvas the hiding script toggles).
    static string Swap(Transform placeholder, string prop, Fit fit, bool animated, Transform keepVisible = null)
    {
        Transform old = placeholder.Find(Prefix + prop);
        bool rerun = old != null;
        if (rerun)
            Object.DestroyImmediate(old.gameObject);

        // Templates (bread pieces) are inactive and report empty bounds: measure them switched on.
        bool wasActive = placeholder.gameObject.activeSelf;
        placeholder.gameObject.SetActive(true);
        try
        {
            return SwapActive(placeholder, prop, fit, animated, keepVisible, rerun);
        }
        finally
        {
            placeholder.gameObject.SetActive(wasActive);
        }
    }

    static string SwapActive(Transform placeholder, string prop, Fit fit, bool animated, Transform keepVisible, bool rerun)
    {
        Renderer[] originals = placeholder.GetComponentsInChildren<Renderer>(true)
            .Where(r => keepVisible == null || !r.transform.IsChildOf(keepVisible)).ToArray();
        if (rerun)
            foreach (Renderer r in originals)
                r.enabled = true;
        if (!TryBounds(originals, out Bounds target))
            return $"{placeholder.name}: no renderers, skipped";

        var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Props}{prop}/{prop}.fbx");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, placeholder);
        model.name = Prefix + prop;
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);
        var animation = model.GetComponent<Animation>();
        if (animation != null)
        {
            animation.playAutomatically = false;
            if (!animated)
                animation.enabled = false;
        }

        TryBounds(model.GetComponentsInChildren<Renderer>(true), out Bounds own);
        float scale = fit == Fit.Height
            ? target.size.y / Mathf.Max(0.001f, own.size.y)
            : MaxAxis(target.size) / Mathf.Max(0.001f, MaxAxis(own.size));
        model.transform.localScale = Vector3.one * scale / Mathf.Max(0.0001f, placeholder.lossyScale.x);
        TryBounds(model.GetComponentsInChildren<Renderer>(true), out own);
        model.transform.position += target.center - own.center;

        foreach (Renderer r in originals)
            if (!r.transform.IsChildOf(model.transform))
                r.enabled = false;
        return $"{placeholder.name} -> {prop} x{scale:F2}";
    }

    // Inactive Blender gate the G test key drops in front of the prisoner.
    static string AddTestGate(Transform near)
    {
        var hooks = Object.FindFirstObjectByType<PrisonerSceneHooks>();
        if (hooks == null)
            return "test gate: no PrisonerSceneHooks";

        string name = Prefix + "Test Lift Gate";
        GameObject old = FindAll(name).Select(t => t.gameObject).FirstOrDefault();
        if (old != null)
            Object.DestroyImmediate(old);
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Props + "LiftGate/LiftGate.fbx");
        var gate = (GameObject)PrefabUtility.InstantiatePrefab(asset, near.parent);
        gate.name = name;
        gate.transform.position = near.position;
        gate.GetComponent<Animation>().playAutomatically = false;
        gate.SetActive(false);

        var data = new SerializedObject(hooks);
        data.FindProperty("testGate").objectReferenceValue = gate.GetComponent<Animation>();
        data.ApplyModifiedProperties();
        return "test gate (G)";
    }

    static float MaxAxis(Vector3 v) => Mathf.Max(v.x, Mathf.Max(v.y, v.z));

    static bool TryBounds(Renderer[] renderers, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (Renderer r in renderers)
        {
            if (r == null)
                continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return any;
    }
}
