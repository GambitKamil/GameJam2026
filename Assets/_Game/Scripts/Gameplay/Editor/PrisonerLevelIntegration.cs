using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// DRAFT: puts the Blender prisoner, guard and props into Shukri's four route levels.
// Placeholders keep their colliders and scripts; only their renderers are switched off.
// Idempotent: running it again rebuilds only the "Blender ..." children it owns.
public static class PrisonerLevelIntegration
{
    const string Props = "Assets/_Game/Art/Props/";
    const string Prefix = "Blender ";

    public static readonly string[] Levels =
    {
        "Assets/_Game/Scenes/Levels/Cell.unity",
        "Assets/_Game/Scenes/Sandbox/Corridor.unity",
        "Assets/_Game/Scenes/Levels/Kitchen.unity",
        "Assets/_Game/Scenes/Levels/Kitchen_Ventilation.unity",
    };

    // Native: Blender scale 1:1, hung from the top of the placeholder.
    enum Fit { Largest, Height, Width, Native, Character }

    // Character: same scale as the prisoner model (PrisonerAnimatorBridge.modelScale), so a staged
    // Blender clip (LiftGate, JumpIntoBasket) meets the prop where it did in Blender.
    const float CharacterScale = 1.15f;

    [MenuItem("Tools/Prisoner/Integrate Into Route Levels")]
    public static void IntegrateAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        foreach (string path in Levels)
            IntegrateLevel(path);
    }

    public static void IntegrateLevel(string path)
    {
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        PrisonerSetup.InstallOnPlayer();
        string report = string.Join("; ", DressScene(scene.name));
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Prisoner integration: {scene.name} saved. {report}");
    }

    static IEnumerable<string> DressScene(string scene)
    {
        switch (scene)
        {
            case "Cell":
            {
                // Same walk pace as the corridor prisoner pass (Cell diff from PrisonerCorridor).
                var player = Object.FindFirstObjectByType<SideViewPlayer>();
                if (player != null)
                {
                    var data = new SerializedObject(player);
                    data.FindProperty("walkSpeed").floatValue = 3f;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    yield return "walkSpeed 3";
                }

                foreach (Transform loaf in FindAll("Bread Loaf", "Bread Piece 1", "Bread Piece 2", "Bread Piece 3", "Bread Piece 4"))
                    yield return Swap(loaf, "Bread", Fit.Largest);

                Transform table = FindAll("Bread On Table", "Bread Table").FirstOrDefault();
                Transform plate = FindAll("Bread Plate")
                    .OrderBy(p => table != null ? Vector3.Distance(p.position, table.position) : 0f).FirstOrDefault();
                if (plate != null)
                    yield return Swap(plate, "MealTray", Fit.Width);

                var escape = Object.FindFirstObjectByType<CellEscape>();
                if (escape != null)
                {
                    var data = new SerializedObject(escape);
                    if (data.FindProperty("key").objectReferenceValue is Transform key)
                        yield return Swap(key, "Keyring", Fit.Height);
                    if (data.FindProperty("rod").objectReferenceValue is Transform rod)
                        yield return Swap(rod, "PryRod", Fit.Largest);
                }
                foreach (Transform peg in FindAll("Key Wall Peg"))
                    yield return Swap(peg, "KeyHook", Fit.Height);
                break;
            }

            case "Corridor":
            {
                yield return InstallGuard();
                var cart = Object.FindFirstObjectByType<ServiceCart>();
                if (cart != null)
                    yield return Swap(cart.transform, "ServiceCart", Fit.Width);
                break;
            }

            case "Kitchen":
            {
                var freezer = Object.FindFirstObjectByType<FreezerEscape>();
                if (freezer != null)
                {
                    var data = new SerializedObject(freezer);
                    if (data.FindProperty("laundryDoor").objectReferenceValue is Transform shutter)
                        // The Blender gate plays its own lift and drop; the hidden shutter keeps the collision.
                        yield return Swap(shutter, "LiftGate", Fit.Character, "LiftGate", detach: true, restPose: 1f);
                    if (data.FindProperty("leverHandle").objectReferenceValue is Transform handle)
                        yield return Swap(handle.parent != null ? handle.parent : handle, "OverheadLever", Fit.Height, "OverheadLever");
                    if (data.FindProperty("shortCrate").objectReferenceValue is BoxCollider crate)
                        yield return Swap(crate.transform, "LedgeCrate", Fit.Width);
                }

                Transform rail = FindAll("Rear hanging rail").FirstOrDefault();
                if (rail != null)
                {
                    yield return Swap(rail, "FreezerBeef", Fit.Native, "FreezerBeef");
                    foreach (var goods in Object.FindObjectsByType<HangingColdGoods>(FindObjectsSortMode.None))
                        foreach (Renderer r in goods.GetComponentsInChildren<Renderer>(true))
                            r.enabled = false;
                }
                break;
            }

            case "Kitchen_Ventilation":
            {
                var hiding = Object.FindFirstObjectByType<CartHidingController>();
                if (hiding != null)
                    yield return Swap(hiding.transform, "LaundryCart", Fit.Character, "LaundryCart");
                break;
            }
        }
    }

    static IEnumerable<Transform> FindAll(params string[] names)
    {
        var scene = EditorSceneManager.GetActiveScene();
        return scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .Where(t => names.Contains(t.name) && !t.name.StartsWith(Prefix))
            .ToList();
    }

    // Puts the Blender model under the placeholder, fitted to its bounds, and hides the placeholder meshes.
    // propKey != null: the model gets a PropClip that scene hooks can play.
    static string Swap(Transform placeholder, string prop, Fit fit, string propKey = null, bool detach = false, float restPose = 0f)
    {
        Transform old = placeholder.Find(Prefix + prop);
        if (old == null && placeholder.parent != null)
            // A sibling built for this placeholder: constrained to it, or detached (no constraint).
            old = placeholder.parent.Cast<Transform>().FirstOrDefault(t => t.name == Prefix + prop &&
                (!(t.GetComponent<UnityEngine.Animations.ParentConstraint>() is var c && c != null) ||
                 (c.sourceCount > 0 && c.GetSource(0).sourceTransform == placeholder)));
        bool rerun = old != null;
        if (rerun)
            Object.DestroyImmediate(old.gameObject);

        // Templates (bread pieces) are inactive and report empty bounds: measure them switched on.
        bool wasActive = placeholder.gameObject.activeSelf;
        placeholder.gameObject.SetActive(true);
        try
        {
            return SwapActive(placeholder, prop, fit, propKey, rerun, detach, restPose);
        }
        finally
        {
            placeholder.gameObject.SetActive(wasActive);
        }
    }

    static string SwapActive(Transform placeholder, string prop, Fit fit, string propKey, bool rerun, bool detach, float restPose)
    {
        Renderer[] originals = placeholder.GetComponentsInChildren<Renderer>(true)
            .Where(r => !r.name.StartsWith(Prefix) && r.GetComponentsInParent<Transform>(true).All(t => !t.name.StartsWith(Prefix)))
            .ToArray();
        if (rerun)
            foreach (Renderer r in originals)
                r.enabled = true;
        if (!TryBounds(originals, out Bounds target))
            return $"{placeholder.name}: no renderers, skipped";

        var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Props}{prop}/{prop}.fbx");
        if (asset == null)
            return $"{placeholder.name}: {prop}.fbx missing";
        // Placeholders are often stretched, rotated cubes. A uniformly scaled one parents the model;
        // a stretched one gets the model next to it, following it through a ParentConstraint.
        Vector3 lossy = placeholder.lossyScale;
        float min = Mathf.Min(Mathf.Abs(lossy.x), Mathf.Min(Mathf.Abs(lossy.y), Mathf.Abs(lossy.z)));
        float max = Mathf.Max(Mathf.Abs(lossy.x), Mathf.Max(Mathf.Abs(lossy.y), Mathf.Abs(lossy.z)));
        bool uniform = !detach && min > 0.0001f && max / min < 1.05f;
        var holder = new GameObject(Prefix + prop).transform;
        if (uniform)
        {
            holder.SetParent(placeholder, false);
            holder.localScale = Vector3.one / NonZero(lossy.x);
        }
        else
        {
            holder.SetParent(placeholder.parent, false);
            holder.SetPositionAndRotation(placeholder.position, Quaternion.identity);
            Vector3 parentScale = placeholder.parent != null ? placeholder.parent.lossyScale : Vector3.one;
            holder.localScale = new Vector3(1f / NonZero(parentScale.x), 1f / NonZero(parentScale.y), 1f / NonZero(parentScale.z));
            if (!detach)
                followers.Add((holder, placeholder));
        }
        var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, holder);
        model.name = prop + " Model";
        model.transform.localPosition = Vector3.zero;
        model.transform.rotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);

        if (propKey != null)
        {
            var animator = model.GetComponent<Animator>();
            if (animator == null)
                animator = model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var clip = AssetDatabase.LoadAllAssetsAtPath($"{Props}{prop}/{prop}.fbx").OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            var player = model.AddComponent<PropClip>();
            var data = new SerializedObject(player);
            data.FindProperty("key").stringValue = propKey;
            data.FindProperty("clip").objectReferenceValue = clip;
            data.FindProperty("restPose").floatValue = restPose;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        // Physics proxies and review floors from the Blender staging are not visible parts.
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            if (r.name.Contains("fall body") || r.name.StartsWith("Contact floor"))
                r.enabled = false;

        Renderer[] own = model.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
        TryBounds(own, out Bounds ownBounds);
        float scale;
        switch (fit)
        {
            case Fit.Height: scale = target.size.y / Mathf.Max(0.001f, ownBounds.size.y); break;
            case Fit.Width: scale = target.size.x / Mathf.Max(0.001f, ownBounds.size.x); break;
            case Fit.Native: scale = 1f; break;
            case Fit.Character: scale = CharacterScale; break;
            default: scale = MaxAxis(target.size) / Mathf.Max(0.001f, MaxAxis(ownBounds.size)); break;
        }
        model.transform.localScale = Vector3.one * scale;
        TryBounds(own, out ownBounds);
        // Centred on the placeholder, standing on its bottom.
        float dy = fit == Fit.Native ? target.max.y - ownBounds.max.y : target.min.y - ownBounds.min.y;
        model.transform.position += new Vector3(target.center.x - ownBounds.center.x, dy, target.center.z - ownBounds.center.z);

        foreach (Renderer r in originals)
            r.enabled = false;
        string mode = uniform ? "child" : detach ? "detached" : "constrained";
        foreach (var (follower, source) in followers)
            Follow(follower, source);
        followers.Clear();
        return $"{placeholder.name} -> {prop} x{scale:F2} ({mode})";
    }

    // Blender guard on the corridor patrol; the procedural officer is hidden, the beam and light stay.
    static string InstallGuard()
    {
        var patrol = Object.FindFirstObjectByType<PassagePatrol>();
        if (patrol == null)
            return "guard: no PassagePatrol";
        Transform old = patrol.transform.Find(Prefix + "Guard");
        if (old != null)
            Object.DestroyImmediate(old.gameObject);

        var haze = new SerializedObject(patrol).FindProperty("haze").objectReferenceValue as MeshFilter;
        // The procedural officer; the beam haze (dust cone) stays as the visible torch beam.
        Transform body = patrol.transform.Find("Officer") ?? patrol.transform;
        Renderer[] officer = body.GetComponentsInChildren<Renderer>(true)
            .Where(r => haze == null || r.gameObject != haze.gameObject)
            .ToArray();
        foreach (Renderer r in officer)
            r.enabled = true;
        if (!TryBounds(officer, out Bounds target))
            return "guard: officer has no renderers";

        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(BlenderAssetSetup.GuardModel);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, patrol.transform);
        model.name = Prefix + "Guard";
        model.transform.localPosition = Vector3.zero;
        // Patrol rotation 0 walks toward +X; the Blender model faces +X at yaw 90.
        model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        model.transform.localScale = Vector3.one;

        var animator = model.GetComponent<Animator>();
        if (animator == null)
            animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BlenderAssetSetup.GuardController);
        animator.avatar = AssetDatabase.LoadAllAssetsAtPath(BlenderAssetSetup.GuardModel).OfType<Avatar>().FirstOrDefault();
        animator.applyRootMotion = false;
        if (model.GetComponent<GuardAnimatorBridge>() == null)
            model.AddComponent<GuardAnimatorBridge>();

        Renderer[] own = model.GetComponentsInChildren<Renderer>(true);
        TryBounds(own, out Bounds ownBounds);
        float scale = target.size.y / Mathf.Max(0.001f, ownBounds.size.y);
        model.transform.localScale = Vector3.one * scale / Mathf.Max(0.0001f, patrol.transform.lossyScale.y);
        TryBounds(own, out ownBounds);
        model.transform.position += new Vector3(target.center.x - ownBounds.center.x, target.min.y - ownBounds.min.y,
            target.center.z - ownBounds.center.z);

        foreach (Renderer r in officer)
            r.enabled = false;
        return $"guard on '{patrol.name}' x{scale:F2}, {officer.Length} officer renderers hidden";
    }

    static readonly List<(Transform, Transform)> followers = new List<(Transform, Transform)>();

    // Keeps the model on a moving placeholder (shutter, crate, cart) without inheriting its stretch.
    static void Follow(Transform follower, Transform source)
    {
        var constraint = follower.gameObject.AddComponent<UnityEngine.Animations.ParentConstraint>();
        constraint.AddSource(new UnityEngine.Animations.ConstraintSource { sourceTransform = source, weight = 1f });
        constraint.SetTranslationOffset(0, Quaternion.Inverse(source.rotation) * (follower.position - source.position));
        constraint.SetRotationOffset(0, (Quaternion.Inverse(source.rotation) * follower.rotation).eulerAngles);
        constraint.translationAtRest = follower.localPosition;
        constraint.rotationAtRest = follower.localEulerAngles;
        constraint.locked = true;
        constraint.constraintActive = true;
    }

    static float NonZero(float v) => Mathf.Abs(v) < 0.0001f ? 0.0001f : v;

    static float MaxAxis(Vector3 v) => Mathf.Max(v.x, Mathf.Max(v.y, v.z));

    static bool TryBounds(IEnumerable<Renderer> renderers, out Bounds bounds)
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
