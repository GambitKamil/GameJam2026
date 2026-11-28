using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// DRAFT batch entry points for the Blender integration (no MCP needed):
//   Unity.exe -batchmode -projectPath . -executeMethod BlenderIntegrationBatch.Run -logFile <log>
//   Unity.exe -batchmode -projectPath . -executeMethod BlenderIntegrationBatch.PlayCheck -logFile <log>
// PlayCheck walks the whole route from Main (Cell -> Corridor -> Kitchen -> Kitchen_Ventilation),
// forces the new clips with a test driver, writes screenshots and a console report, then quits.
// Output folder: env INTEGRATION_SHOTS (default ../IntegrationShots next to the project).
[InitializeOnLoad]
public static class BlenderIntegrationBatch
{
    const string ActiveKey = "BlenderIntegrationBatch.PlayCheck";
    const string StagedKey = "BlenderIntegrationBatch.StagedOnly";
    static readonly List<string> Problems = new List<string>();
    static readonly List<string> Notes = new List<string>();
    static IEnumerator route;
    static float waitUntil;

    static string ShotsDir => System.Environment.GetEnvironmentVariable("INTEGRATION_SHOTS") ??
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "IntegrationShots"));

    public static void Run()
    {
        int code = 0;
        Application.logMessageReceived += Collect;
        try
        {
            PrisonerSetup.Setup();
            BlenderAssetSetup.Setup();
            foreach (string level in PrisonerLevelIntegration.Levels)
                PrisonerLevelIntegration.IntegrateLevel(level);
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            code = 1;
        }
        Application.logMessageReceived -= Collect;
        Debug.Log("BATCH RESULT: " + (Problems.Count == 0 ? "no errors" : string.Join("\n", Problems)));
        EditorApplication.Exit(code != 0 || Problems.Count > 0 ? 1 : 0);
    }

    // Debug: env DUMP_SCENE / DUMP_OBJECT -> renderer bounds of that object's children, largest first.
    public static void DumpBounds()
    {
        EditorSceneManager.OpenScene(System.Environment.GetEnvironmentVariable("DUMP_SCENE"), OpenSceneMode.Single);
        string name = System.Environment.GetEnvironmentVariable("DUMP_OBJECT");
        Transform root = SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == name);
        if (root != null)
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true).OrderByDescending(r => r.bounds.size.magnitude).Take(12))
                Debug.Log($"DUMP {r.name} enabled={r.enabled} center={r.bounds.center} size={r.bounds.size} lossy={r.transform.lossyScale}");
        else
            Debug.Log("DUMP missing " + name);
        EditorApplication.Exit(0);
    }

    // Only the two Blender-staged sequences, frame by frame, through the level scripts' own paths:
    // Kitchen (blackout, E at the laundry shutter) and Kitchen_Ventilation (cart entry).
    public static void StagedCheck()
    {
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/Levels/Kitchen.unity", OpenSceneMode.Single);
        SessionState.SetBool(ActiveKey, true);
        SessionState.SetBool(StagedKey, true);
        EditorApplication.EnterPlaymode();
    }

    public static void PlayCheck()
    {
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/Main.unity", OpenSceneMode.Single);
        SessionState.SetBool(ActiveKey, true);
        EditorApplication.EnterPlaymode();
    }

    static BlenderIntegrationBatch()
    {
        if (!SessionState.GetBool(ActiveKey, false))
            return;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
                Begin();
        };
        if (EditorApplication.isPlaying)
            Begin();
    }

    static void Begin()
    {
        if (route != null)
            return;
        Application.logMessageReceived += Collect;
        // Keep the game loop running while the editor window is not focused (runtime flag only).
        Application.runInBackground = true;
        route = SessionState.GetBool(StagedKey, false) ? StagedRoute() : Route();
        waitUntil = 0f;
        EditorApplication.update += Step;
    }

    static void Step()
    {
        if (Time.realtimeSinceStartup < waitUntil)
            return;
        bool more;
        try
        {
            more = route.MoveNext();
        }
        catch (System.Exception e)
        {
            Problems.Add("Driver exception: " + e);
            more = false;
        }
        if (more)
        {
            waitUntil = Time.realtimeSinceStartup + (route.Current is float seconds ? seconds : 0f);
            return;
        }
        Finish();
    }

    static void Finish()
    {
        EditorApplication.update -= Step;
        Application.logMessageReceived -= Collect;
        SessionState.EraseBool(ActiveKey);
        SessionState.EraseBool(StagedKey);
        Directory.CreateDirectory(ShotsDir);
        File.WriteAllLines(Path.Combine(ShotsDir, "playcheck.log"),
            new[] { "NOTES:" }.Concat(Notes).Concat(new[] { "", "ERRORS:" }).Concat(Problems.Count == 0 ? new[] { "none" } : Problems));
        Debug.Log("PLAYCHECK DONE, errors: " + Problems.Count);
        EditorApplication.ExitPlaymode();
        // Only the command-line run quits; inside an open editor the check just stops Play.
        if (Application.isBatchMode)
            EditorApplication.delayCall += () => EditorApplication.Exit(0);
    }

    static void Collect(string message, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            Problems.Add($"[{SceneManager.GetActiveScene().name}] {type}: {message}\n{stack}".Trim());
    }

    // ---------------- route ----------------

    static IEnumerator Route()
    {
        yield return 1.5f;
        GameManager game = GameManager.Instance;
        if (game == null)
        {
            Problems.Add("No GameManager in Main.");
            yield break;
        }
        game.StartGame();
        yield return 0.5f;
        game.SkipIntro();

        foreach (string level in new[] { "Cell", "Corridor", "Kitchen", "Kitchen_Ventilation" })
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while ((SceneManager.GetActiveScene().name != level || game.State != GameState.Playing) &&
                   Time.realtimeSinceStartup < deadline)
                yield return 0.2f;
            if (SceneManager.GetActiveScene().name != level)
            {
                Problems.Add($"Route did not reach {level} (active: {SceneManager.GetActiveScene().name}, state {game.State}).");
                yield break;
            }
            Notes.Add($"Reached {level}.");

            IEnumerator scene = SceneSteps(level);
            while (scene.MoveNext())
                yield return scene.Current;

            game.CompleteCurrentLevel();
            yield return 1f;
        }
        yield return 3f;
        Notes.Add($"After the last level: scene {SceneManager.GetActiveScene().name}, state {game.State}.");
    }

    static IEnumerator StagedRoute()
    {
        const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        yield return 2.5f;
        var bridge = Object.FindFirstObjectByType<PrisonerAnimatorBridge>();
        var freezer = Object.FindFirstObjectByType<FreezerEscape>();
        if (bridge != null && freezer != null)
        {
            var door = (Transform)typeof(FreezerEscape).GetField("laundryDoor", Private).GetValue(freezer);
            var phase = typeof(FreezerEscape).GetField("phase", Private);
            phase.SetValue(freezer, System.Enum.Parse(phase.FieldType, "Blackout"));
            Teleport(bridge, door.position.x - 0.45f);
            yield return 0.6f;
            typeof(FreezerEscape).GetMethod("TryLiftLaundryShutter", Private).Invoke(freezer, null);
            for (int i = 0; i < 24; i++)
            {
                yield return 0.25f;
                ShotNear("Kitchen/staged", $"gate_{i:00}", door.position, new Vector3(1.6f, 1.2f, -3.2f));
                if (i % 4 == 0)
                    Shot("Kitchen/staged", $"game_{i:00}");
            }
            Notes.Add($"[Kitchen] gate: player x {bridge.transform.position.x:F2}, shutter x {door.position.x:F2}, " +
                      $"laundryOpen {typeof(FreezerEscape).GetField("laundryOpen", Private)?.GetValue(freezer)}, phase {phase.GetValue(freezer)}");
        }
        else
            Problems.Add("[Kitchen] no bridge or FreezerEscape");

        SceneManager.LoadScene("Kitchen_Ventilation");
        yield return 3f;
        bridge = Object.FindFirstObjectByType<PrisonerAnimatorBridge>();
        var hiding = Object.FindFirstObjectByType<CartHidingController>();
        var cart = Object.FindFirstObjectByType<CartController>();
        if (bridge != null && hiding != null && cart != null)
        {
            Teleport(bridge, cart.X - cart.HalfLength - 0.6f);
            yield return 0.6f;
            hiding.Enter();
            for (int i = 0; i < 22; i++)
            {
                yield return 0.25f;
                ShotNear("Kitchen_Ventilation/staged", $"basket_{i:00}", new Vector3(cart.X - 1f, bridge.FootPoint.y, bridge.FootPoint.z));
            }
            Notes.Add($"[Kitchen_Ventilation] basket: hidden {hiding.IsHidden}, staged {bridge.Staged}");
        }
        else
            Problems.Add("[Kitchen_Ventilation] no bridge, cart or hiding controller");
    }

    // The game camera, moved in toward a point (same side, same angle family), for close checks.
    static void ShotNear(string folder, string name, Vector3 point) =>
        ShotNear(folder, name, point, new Vector3(-0.6f, 1.5f, -2.3f));

    static void ShotNear(string folder, string name, Vector3 point, Vector3 offset)
    {
        Camera main = Camera.main;
        if (main == null)
            return;
        var holder = new GameObject("Integration Shot Camera");
        var camera = holder.AddComponent<Camera>();
        camera.CopyFrom(main);
        // Fixed close camera in front of the walking lane, inside the foreground columns.
        Vector3 focus = point + new Vector3(0.4f, 0.9f, 0f);
        holder.transform.position = point + offset;
        holder.transform.LookAt(focus);
        camera.fieldOfView = 70f;
        camera.nearClipPlane = 0.05f;
        Render(camera, folder, name);
        Object.DestroyImmediate(holder);
    }

    static IEnumerator SceneSteps(string level)
    {
        var bridge = Object.FindFirstObjectByType<PrisonerAnimatorBridge>();
        Animator animator = bridge != null ? bridge.GetComponent<Animator>() : null;
        if (bridge == null)
            Problems.Add($"[{level}] no PrisonerAnimatorBridge on the player.");

        switch (level)
        {
            case "Cell":
                yield return 1.2f;
                Shot(level, "01_WakeUp");
                yield return 5f;
                Shot(level, "02_Character");
                ShotOf(level, "03_MealTray_Bread", "Blender MealTray");
                ShotOf(level, "04_Keyring", "Blender Keyring");
                ShotOf(level, "05_PryRod", "Blender PryRod");
                if (animator != null)
                {
                    Force(animator, "CrouchIdle");
                    yield return 0.4f;
                    Shot(level, "06_Crouch");
                }
                break;

            case "Corridor":
                yield return 2f;
                Shot(level, "01_Character");
                ShotOf(level, "02_Guard", "Blender Guard", 2.2f);
                ShotOf(level, "03_ServiceCart", "Blender ServiceCart");
                if (bridge != null)
                {
                    bridge.HoldAction("PushCart");
                    yield return 0.6f;
                    Shot(level, "04_PushCart");
                    bridge.ReleaseAction("PushCart");
                    yield return 0.4f;
                    Force(animator, "SneakWalk");
                    yield return 0.3f;
                    Shot(level, "05_SneakWalk");
                    Force(animator, "Run_Loop");
                    yield return 0.3f;
                    Shot(level, "06_Run");
                }
                break;

            case "Kitchen":
                yield return 2f;
                Shot(level, "01_Character");
                PropClip.Find("FreezerBeef")?.Play();
                ShotAlong(level, "02_FreezerBeef_start", "Blender FreezerBeef");
                yield return 13f;
                ShotAlong(level, "03_FreezerBeef_fallen", "Blender FreezerBeef");
                if (bridge != null)
                {
                    Force(animator, "Jump_Air");
                    yield return 0.2f;
                    Shot(level, "04_Jump");
                    bridge.PlayAction("ClimbUp", 1.2f);
                    yield return 0.6f;
                    Shot(level, "05_ClimbUp");
                    yield return 1.2f;
                    bridge.PlayAction("PullLeverOverhead", 1.4f);
                    PropClip.Find("OverheadLever")?.Play(1.4f);
                    yield return 0.8f;
                    Shot(level, "06_PullLeverOverhead");
                    ShotOf(level, "07_OverheadLever", "Blender OverheadLever");
                    yield return 1.6f;
                    ShotOf(level, "10_LedgeCrate", "Blender LedgeCrate");
                    // Same sequence the E key starts at the laundry shutter.
                    var freezer = Object.FindFirstObjectByType<FreezerEscape>();
                    var door = typeof(FreezerEscape).GetField("laundryDoor",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(freezer) as Transform;
                    var hooks = bridge.GetComponent<PrisonerSceneHooks>();
                    if (door != null && hooks != null)
                    {
                        Teleport(bridge, door.position.x - 0.42f);
                        yield return 0.5f;
                        hooks.StageLiftGate();
                        foreach (var (wait, shot) in new[] { (0.6f, "08_LiftGate_grab"), (1.4f, "09_LiftGate_up"),
                                     (1.2f, "10_LiftGate_run_under"), (1.0f, "11_LiftGate_dropped"), (1.4f, "12_LiftGate_end") })
                        {
                            yield return wait;
                            Shot(level, shot);
                        }
                        Notes.Add($"[{level}] LiftGate: player x {bridge.transform.position.x:F2}, shutter x {door.position.x:F2}");
                    }
                    else
                        Notes.Add($"[{level}] LiftGate: no laundry door or hooks");
                }
                break;

            case "Kitchen_Ventilation":
                yield return 2f;
                Shot(level, "01_Character");
                ShotOf(level, "02_LaundryCart", "Blender LaundryCart");
                if (bridge != null)
                {
                    bridge.HoldAction("PushCart");
                    yield return 0.6f;
                    Shot(level, "03_PushCart");
                    bridge.ReleaseAction("PushCart");
                    yield return 0.5f;
                    // The real cart entry (Q next to the cart), the hooks stage the Blender jump on top of it.
                    var hiding = Object.FindFirstObjectByType<CartHidingController>();
                    var cart = Object.FindFirstObjectByType<CartController>();
                    if (hiding != null && cart != null)
                    {
                        Teleport(bridge, cart.X - cart.HalfLength - 0.6f);
                        yield return 0.6f;
                        hiding.Enter();
                        foreach (var (wait, shot) in new[] { (0.7f, "04_JumpIntoBasket_run"), (1.0f, "05_JumpIntoBasket_jump"),
                                     (1.2f, "06_JumpIntoBasket_in"), (2.2f, "07_LidClosed") })
                        {
                            yield return wait;
                            Shot(level, shot);
                        }
                        ShotOf(level, "08_LaundryCart_closeup", "Blender LaundryCart");
                        Notes.Add($"[{level}] basket: hidden {hiding.IsHidden}, staged {bridge.Staged}");
                    }
                }
                break;
        }
    }

    static void Teleport(PrisonerAnimatorBridge bridge, float x)
    {
        var body = bridge.GetComponentInParent<Rigidbody>();
        if (body == null)
            return;
        var p = new Vector3(x, body.position.y, body.position.z);
        body.position = p;
        body.transform.position = p;
        body.linearVelocity = Vector3.zero;
    }

    static void Force(Animator animator, string state)
    {
        if (animator != null && animator.HasState(0, Animator.StringToHash(state)))
            animator.Play(state, 0, 0.3f);
        else
            Notes.Add($"state {state} missing");
    }

    // ---------------- screenshots ----------------

    static void Shot(string level, string name)
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            Notes.Add($"[{level}] {name}: no main camera");
            return;
        }
        Render(camera, level, name);
    }

    static void ShotOf(string level, string name, string objectName, float distanceScale = 1.6f)
    {
        GameObject target = SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name == objectName)?.gameObject;
        if (target == null)
        {
            Notes.Add($"[{level}] {name}: '{objectName}' not in scene");
            return;
        }
        Renderer[] parts = target.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
        if (parts.Length == 0)
        {
            Notes.Add($"[{level}] {name}: '{objectName}' has no visible renderers");
            return;
        }
        Bounds b = parts[0].bounds;
        foreach (Renderer r in parts)
            b.Encapsulate(r.bounds);

        var holder = new GameObject("Integration Shot Camera");
        var camera = holder.AddComponent<Camera>();
        Camera main = Camera.main;
        if (main != null)
        {
            camera.CopyFrom(main);
            camera.orthographic = false;
        }
        camera.fieldOfView = 40f;
        camera.nearClipPlane = 0.02f;
        float radius = Mathf.Max(0.25f, b.extents.magnitude);
        Vector3 view = new Vector3(0.35f, 0.25f, -1f).normalized;
        holder.transform.position = b.center + view * radius * distanceScale * 1.8f;
        holder.transform.LookAt(b.center);
        Render(camera, level, name);
        Object.DestroyImmediate(holder);
    }

    // The game's side camera slid along X to the object (the level is built as a cutaway for it).
    static void ShotAlong(string level, string name, string objectName)
    {
        Camera main = Camera.main;
        Transform target = SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == objectName);
        if (main == null || target == null)
        {
            Notes.Add($"[{level}] {name}: no camera or '{objectName}'");
            return;
        }
        Renderer[] parts = target.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
        Bounds b = parts.Length > 0 ? parts[0].bounds : new Bounds(target.position, Vector3.one);
        foreach (Renderer r in parts)
            b.Encapsulate(r.bounds);
        Notes.Add($"[{level}] {objectName} bounds {b.center} size {b.size}; camera {main.transform.position}");
        var holder = new GameObject("Integration Shot Camera");
        var camera = holder.AddComponent<Camera>();
        camera.CopyFrom(main);
        holder.transform.SetPositionAndRotation(main.transform.position + new Vector3(b.center.x - main.transform.position.x, 0f, 0f),
            main.transform.rotation);
        Render(camera, level, name);
        Object.DestroyImmediate(holder);
    }

    static void Render(Camera camera, string level, string name)
    {
        const int width = 1280, height = 720;
        var target = new RenderTexture(width, height, 24);
        RenderTexture previousTarget = camera.targetTexture, previousActive = RenderTexture.active;
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        image.Apply();
        string dir = Path.Combine(ShotsDir, level);
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), image.EncodeToPNG());
        camera.targetTexture = previousTarget;
        RenderTexture.active = previousActive;
        Object.DestroyImmediate(image);
        target.Release();
        Object.DestroyImmediate(target);
        Notes.Add($"[{level}] shot {name}");
    }
}
