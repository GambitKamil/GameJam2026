using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Builds the flooded sewer under the laundry of the Kitchen scene (menu: Game Jam / Sewer build pass).
// Safe to run again: everything it adds lives under "Sewer pass" and is rebuilt; the original laundry
// floor pieces it cuts holes into are switched off, not deleted.
//
// Side view, X to the right, laundry floor y = 0:
//   34.45-35.75  rusted grate in the laundry floor -> breaks, ~7 m fall into the water (level -7)
//   37.3-38.3    collapsed linen racks block the laundry beyond the grate
//   31.2         WATER INLET valve on the pool floor (-13.6), lit by floodlight L1
//   43.6-46.0    dividing wall down to -9.5; flooded tunnel -9.5 .. -11.2 under it
//   48.5-52      dry platform (top -6.55) with DRAIN CONTROL; drain swirl at 47.3
//   39.6         service ladder, lowest rung -4.1 (out of reach until the flood lifts him)
//   39.2-40.0    hatch back up into the laundry; he comes out at 40.55, the level exit is at 42.08
public static class SewerBuildPass
{
    private const string KitchenScene = "Assets/_Game/Scenes/Levels/Kitchen.unity";
    private const string ArtFolder = "Assets/_Game/Art/Sewer";
    private const string RootName = "Sewer pass";
    private const string LayerName = "Sewer";

    private const float X0 = 26.5f, X1 = 52f;
    private const float Floor = -15.5f, Ceil = -1.1f, SlabBottom = -0.38f;
    private const float FrontFace = -1.1f, BackZ = 4.5f;
    private const float BaseLevel = -7f, MaxLevel = -1.4f;
    private const float GrateL = 34.45f, GrateR = 35.75f, GrateZ = 1.1f;
    private const float HatchL = 39.2f, HatchR = 40.0f, HatchZ = 0.65f;
    private const float DivL = 43.6f, DivR = 46f, DivBottom = -9.5f, TunnelBottom = -11.2f;
    private const float PlatL = 48.5f, PlatTop = -6.55f;
    private const float LadderX = 39.6f, LowestRung = -4.1f;
    private const float ValveX = 31.2f, ValveY = -13.6f;
    private const float LeverX = 50.6f, DrainX = 47.3f;
    private const float BlockL = 37.3f, BlockR = 38.3f;

    private static int sewerLayer;

    private sealed class Kit
    {
        public Material Concrete, Slime, Floor, Rust, DarkSteel, Steel, Iron, Grate, Dark, Ochre, Canvas, Black,
            ValveRed, Lens, RedLens, AmberLens, Indicator, SignPlate, Text,
            WaterVolume, WaterSurface, Beam, BeamSoft, Glow, Bubble, Dust, Splash, Ripple, Drop, Smoke, Linen;
        public Font Font;
    }

    [MenuItem("Game Jam/Sewer build pass")]
    public static void RunFromMenu() => Debug.Log(Run());

    public static string Run()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play Mode first.");
        var scene = EditorSceneManager.OpenScene(KitchenScene, OpenSceneMode.Single);
        sewerLayer = EnsureLayer(LayerName);
        string states = SewerAnimatorStates.Ensure();
        var k = LoadKit();

        var old = GameObject.Find(RootName);
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject(RootName).transform;

        var player = Object.FindFirstObjectByType<SideViewPlayer>();
        var rig = Object.FindFirstObjectByType<SideViewCamera>();
        var view = rig.GetComponent<Camera>();
        var grade = rig.GetComponent<KitchenGrade>();
        var zone = Object.FindFirstObjectByType<ZoneAtmosphere>();
        var lowPass = rig.GetComponent<AudioLowPassFilter>();
        if (lowPass == null) lowPass = rig.gameObject.AddComponent<AudioLowPassFilter>();
        lowPass.cutoffFrequency = 22000f;
        lowPass.lowpassResonanceQ = 1f;
        lowPass.enabled = false;

        // ---------------------------------------------------------------- laundry floor: holes, grate, hatch, blocker
        var laundry = Group("Laundry floor cut", root);
        CutLaundryFloor(laundry);
        var grate = BuildGrate(laundry, k, out var grateCollider, out var grateDust, out var grateDebris);
        var hatch = BuildHatch(laundry, k, out var hatchLid, out var hatchCollider);
        BuildBlocker(laundry, k);

        // ---------------------------------------------------------------- the sewer itself
        var sewer = Group("Sewer", root);
        BuildShell(sewer, k);
        BuildDressing(sewer, k);

        var lenses = new List<Renderer>();
        var floodlights = new List<Light>
        {
            Floodlight(sewer, "Floodlight L1", new Vector3(32.6f, -15.15f, 0.95f), new Vector3(34.6f, -6f, 1.1f), 5.2f, 17f, 56f, true, k, lenses),
            Floodlight(sewer, "Floodlight L2", new Vector3(41.6f, -15.15f, 0.95f), new Vector3(39.6f, -5.5f, 0.9f), 4.6f, 17f, 54f, false, k, lenses),
            Floodlight(sewer, "Floodlight L3 back", new Vector3(36.4f, -14.9f, 2.2f), new Vector3(37.2f, -8.2f, 4.5f), 4.4f, 13f, 62f, false, k, lenses),
            Floodlight(sewer, "Floodlight L4 tunnel", new Vector3(44.8f, -9.75f, 1.2f), new Vector3(44.0f, -11.2f, 0.6f), 2.2f, 6f, 85f, false, k, lenses, beam: false, small: true),
            Floodlight(sewer, "Floodlight L5", new Vector3(50.9f, -14.9f, 2.9f), new Vector3(48.4f, -7f, 0.6f), 4.2f, 16f, 54f, false, k, lenses),
        };
        var emergencyLenses = new List<Renderer>();
        var emergency = new List<Light>();
        foreach (float x in new[] { 30.2f, 38.2f, 49.2f })
            emergency.Add(EmergencyLamp(sewer, new Vector3(x, -2.35f, BackZ - 0.12f), k, emergencyLenses));
        Practical(sewer, "Amber ladder lamp", new Vector3(39.05f, -1.45f, 0.95f), new Color(1f, 0.62f, 0.22f), 1.6f, 4.2f, k.AmberLens, k);
        Practical(sewer, "Dim caged bulb", new Vector3(31.4f, -1.55f, 4.0f), new Color(0.62f, 0.75f, 0.8f), 0.55f, 5f, k.Lens, k);
        Practical(sewer, "Divider wash", new Vector3(44.8f, -3.2f, -1.3f), new Color(0.55f, 0.66f, 0.72f), 0.55f, 5.5f, k.Lens, k);
        Practical(sewer, "Platform work lamp", new Vector3(50.2f, -3.9f, 3.95f), new Color(0.9f, 0.85f, 0.7f), 1.1f, 5.5f, k.Lens, k);

        // ---------------------------------------------------------------- water
        var waterGo = new GameObject("Water");
        waterGo.transform.SetParent(sewer, false);
        var water = waterGo.AddComponent<WaterController>();
        var surfaceRig = Group("Surface rig", waterGo.transform, new Vector3(0f, BaseLevel, 0f));
        var surface = Primitive(PrimitiveType.Quad, surfaceRig, "Water surface", k.WaterSurface);
        surface.position = new Vector3((X0 + X1) * 0.5f, BaseLevel, (-1.2f + BackZ) * 0.5f);
        surface.rotation = Quaternion.Euler(90f, 0f, 0f);
        surface.localScale = new Vector3(X1 - X0 + 2f, BackZ + 1.2f, 1f);
        surface.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        var volume = Primitive(PrimitiveType.Quad, waterGo.transform, "Water front volume", k.WaterVolume);
        volume.position = new Vector3((X0 + X1) * 0.5f, (Floor + BaseLevel) * 0.5f, -1.2f);
        volume.localScale = new Vector3(X1 - X0 + 6f, BaseLevel - Floor, 1f);
        volume.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        Mist(surfaceRig, k);
        var causticsUp = Caustics(surfaceRig, "Caustics on the ceiling", new Vector3(37.5f, BaseLevel - 0.15f, 1.4f), Vector3.up, 1.3f, 0f, true);
        Caustics(surfaceRig, "Caustics on the floor", new Vector3(37.5f, BaseLevel + 0.3f, 1.6f), Vector3.down, 0.75f, 37f, false);
        var splashDrops = SplashDrops(waterGo.transform, k);
        var splashRing = SplashRing(waterGo.transform, k);
        var ripples = Ripples(waterGo.transform, k, "Ripples", 0.6f, 2.2f);
        var splashSound = Source(waterGo.transform, "Splash sound", false, 0.9f);

        // ---------------------------------------------------------------- logic + HUD
        var logic = Group("Sewer logic", root);
        var hud = BuildHud(k, out var meterFill, out var meterGroup);
        hud.transform.SetParent(root, false);
        var prompt = logic.gameObject.AddComponent<SewerPrompt>();
        Link(prompt, "hud", hud);

        var swimmer = logic.gameObject.AddComponent<SwimmingController>();
        var oxygen = logic.gameObject.AddComponent<OxygenController>();
        var effects = logic.gameObject.AddComponent<UnderwaterEffectsController>();
        var checkpoints = logic.gameObject.AddComponent<SewerCheckpointController>();
        var flood = logic.gameObject.AddComponent<FloodSequenceController>();
        var breakable = grate.gameObject.AddComponent<BreakableFloorController>();

        // Puzzle pieces.
        var valve = BuildValve(sewer, k, water, out var valveParts);
        var drain = BuildDrainControl(sewer, k, surfaceRig, out var drainParts, out var ledge);
        var ladder = BuildLadder(sewer, k, out var lowest, out var shaftTop);
        var exitPoint = Group("Hatch exit point", laundry, new Vector3(HatchR + 0.55f, 0f, 0f));
        var floats = BuildFloats(sewer, k, water);
        var burst = BuildBurstMain(sewer, k, out var jet, out var jetBubbles, out var ceilingDrips, waterGo.transform);
        BuildObstacles(sewer, k);
        var bubbleVents = BubbleVents(sewer, k, water);

        // Swimmer effects.
        var heroBubbles = Bubbles(logic, k, "Prisoner bubbles", 0f, 0.9f);
        var strokes = Source(logic, "Swim strokes", false, 0.5f);
        var bodyDrips = BodyDrips(logic, k);

        Link(water, "frontVolume", volume);
        LinkArray(water, "followers", new Object[] { surfaceRig });
        Link(water, "splashDrops", splashDrops);
        Link(water, "splashRing", splashRing);
        Link(water, "ripples", ripples);
        Link(water, "splashSound", splashSound);
        Set(water, "baseLevel", BaseLevel);
        Set(water, "maxLevel", MaxLevel);
        SetVector2(water, "extentX", new Vector2(X0, X1));
        Set(water, "floorY", Floor);
        Set(water, "ceilingY", Ceil);

        Link(swimmer, "player", player);
        Link(swimmer, "water", water);
        Link(swimmer, "oxygen", oxygen);
        LinkArray(swimmer, "ledges", new Object[] { ledge });
        Link(swimmer, "bubbles", heroBubbles);
        Link(swimmer, "strokes", strokes);

        Link(oxygen, "swimmer", swimmer);
        Link(oxygen, "checkpoints", checkpoints);
        Link(oxygen, "meterFill", meterFill);
        Link(oxygen, "meterGroup", meterGroup);
        Link(oxygen, "heartbeat", Source(logic, "Heartbeat", false, 0.8f));
        Link(oxygen, "gasp", Source(logic, "Gasp for air", false, 0.8f));
        Link(oxygen, "grade", grade);

        Link(effects, "player", player);
        Link(effects, "swimmer", swimmer);
        Link(effects, "water", water);
        Link(effects, "rig", rig);
        Link(effects, "grade", grade);
        Link(effects, "lowPass", lowPass);
        Link(effects, "atmosphere", zone);

        Link(breakable, "player", player);
        Link(breakable, "grateCollider", grateCollider);
        LinkArray(breakable, "pieces", grate.Cast<Transform>().Where(t => t.name.StartsWith("Grate half")).ToArray());
        SetVector2(breakable, "spanX", new Vector2(GrateL, GrateR));
        Link(breakable, "water", water);
        Link(breakable, "rig", rig);
        Link(breakable, "dust", grateDust);
        Link(breakable, "debris", grateDebris);
        Link(breakable, "creak", Source(grate, "Grate creak", false, 0.7f));
        Link(breakable, "snap", Source(grate, "Grate snap", false, 1f));

        Link(valve, "swimmer", swimmer);
        Link(valve, "oxygen", oxygen);
        Link(valve, "wheel", valveParts.wheel);
        Link(valve, "inflow", valveParts.inflow);
        Link(valve, "inflowBubbles", valveParts.inflowBubbles);
        Link(valve, "indicator", valveParts.indicator);
        Link(valve, "indicatorLight", valveParts.indicatorLight);
        Link(valve, "turnSound", Source(valve.transform, "Valve ratchet", false, 0.6f));
        Link(valve, "rushSound", Source(valve.transform, "Inlet rush", true, 0.35f));

        Link(drain, "player", player);
        Link(drain, "handle", drainParts.handle);
        Link(drain, "flap", drainParts.flap);
        Link(drain, "swirl", drainParts.swirl);
        Link(drain, "drainBubbles", drainParts.bubbles);
        Link(drain, "indicator", drainParts.indicator);
        Link(drain, "indicatorLight", drainParts.indicatorLight);
        Link(drain, "leverSound", Source(drain.transform, "Lever clunk", false, 0.8f));
        Link(drain, "drainSound", Source(drain.transform, "Drain gurgle", true, 0.3f));

        Link(flood, "water", water);
        Link(flood, "valve", valve);
        Link(flood, "drain", drain);
        Link(flood, "checkpoints", checkpoints);
        Link(flood, "swimmer", swimmer);
        Link(flood, "rig", rig);
        Link(flood, "view", view);
        Link(flood, "burstPipe", burst);
        Link(flood, "burstJet", jet);
        Link(flood, "burstBubbles", jetBubbles);
        Link(flood, "ceilingDrips", ceilingDrips);
        LinkArray(flood, "floodlights", floodlights.ToArray());
        LinkArray(flood, "floodlightLenses", lenses.ToArray());
        LinkArray(flood, "emergencyLamps", emergency.ToArray());
        LinkArray(flood, "emergencyLenses", emergencyLenses.ToArray());
        Link(flood, "bang", Source(logic, "Main burst bang", false, 1f));
        Link(flood, "groan", Source(logic, "Pipe groan", false, 0.7f));
        Link(flood, "siren", Source(logic, "Flood siren", true, 0f));
        Link(flood, "music", Source(logic, "Tense music", true, 0f));
        Link(flood, "burstRush", Source(logic, "Burst rush", true, 0f));

        Link(ladder, "player", player);
        Link(ladder, "swimmer", swimmer);
        Link(ladder, "water", water);
        Link(ladder, "flood", flood);
        Link(ladder, "oxygen", oxygen);
        Link(ladder, "lowestRung", lowest);
        Link(ladder, "shaftTop", shaftTop);
        Link(ladder, "exitPoint", exitPoint);
        Link(ladder, "hatchLid", hatchLid);
        Link(ladder, "hatchCollider", hatchCollider);
        Link(ladder, "bodyDrips", bodyDrips);
        Link(ladder, "climbSound", Source(ladder.transform, "Rung clank", false, 0.5f));
        Link(ladder, "hatchSound", Source(ladder.transform, "Hatch bang", false, 1f));
        Link(ladder, "breathing", Source(ladder.transform, "Heavy breathing", false, 0.8f));

        var cp1 = Group("Checkpoint 1 - after the fall", logic, new Vector3((GrateL + GrateR) * 0.5f + 0.4f, BaseLevel - 0.48f, 0f));
        var cp2 = Group("Checkpoint 2 - after the puzzle", logic, new Vector3(38.3f, BaseLevel - 0.48f, 0f));
        Link(checkpoints, "swimmer", swimmer);
        Link(checkpoints, "oxygen", oxygen);
        Link(checkpoints, "water", water);
        Link(checkpoints, "valve", valve);
        Link(checkpoints, "drain", drain);
        Link(checkpoints, "flood", flood);
        Link(checkpoints, "ladder", ladder);
        LinkArray(checkpoints, "floats", floats.ToArray());
        Link(checkpoints, "afterFall", cp1);
        Link(checkpoints, "afterPuzzle", cp2);

        foreach (var column in bubbleVents) Link(column, "water", water);

        // Sound bed.
        var ambience = Group("Sewer ambience", root).gameObject.AddComponent<SewerAmbience>();
        Link(ambience, "drone", Source(ambience.transform, "Drone", true, 0f));
        Link(ambience, "water", Source(ambience.transform, "Running water", true, 0f));
        Link(ambience, "drips", Source(ambience.transform, "Drips", false, 0.4f));
        Link(ambience, "underwaterHum", Source(ambience.transform, "Underwater hum", true, 0f));
        Link(ambience, "effects", effects);

        // Layers and light masks: sewer geometry only takes sewer lights; the laundry's lights skip it.
        SetLayer(sewer, sewerLayer);
        int sewerMask = 1 << sewerLayer;
        foreach (var light in sewer.GetComponentsInChildren<Light>(true))
            light.cullingMask = sewerMask | 1 | (1 << 2);
        foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!light.transform.IsChildOf(sewer))
                light.cullingMask &= ~sewerMask;
        _ = causticsUp;
        _ = hatch;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return states + "\n" + $"Sewer pass applied: {sewer.GetComponentsInChildren<Renderer>(true).Length} renderers, " +
               $"{sewer.GetComponentsInChildren<Light>(true).Length} lights, {sewer.GetComponentsInChildren<ParticleSystem>(true).Length} particle systems.";
    }

    // ======================================================================== laundry floor
    private static void CutLaundryFloor(Transform root)
    {
        var holes = new[]
        {
            new Rect(GrateL, -GrateZ, GrateR - GrateL, GrateZ * 2f),
            new Rect(HatchL, -HatchZ, HatchR - HatchL, HatchZ * 2f),
        };
        var originals = SceneObjects().Where(t =>
            (t.name == "Concrete subfloor" || t.name == "Quarry floor bay") && t.parent != null && t.parent.name == "Architecture").ToList();
        foreach (var original in originals)
        {
            var r = original.GetComponent<Renderer>();
            var box = original.GetComponent<Collider>();
            if (r == null && box == null) continue;
            bool wasActive = original.gameObject.activeSelf;
            original.gameObject.SetActive(true);
            Bounds b = r != null ? r.bounds : box.bounds;
            var cutting = holes.Where(h => h.xMax > b.min.x && h.xMin < b.max.x).ToList();
            if (cutting.Count == 0) { original.gameObject.SetActive(wasActive); continue; }
            bool solid = original.GetComponent<Collider>() != null;
            var parent = Group(original.name + " (cut)", root);
            var edges = new List<float> { b.min.x };
            foreach (var h in cutting) { edges.Add(Mathf.Max(b.min.x, h.xMin)); edges.Add(Mathf.Min(b.max.x, h.xMax)); }
            edges.Add(b.max.x);
            for (int i = 0; i < edges.Count - 1; i++)
            {
                float a = edges[i], c = edges[i + 1];
                if (c - a < 0.001f) continue;
                Rect? hole = cutting.Cast<Rect?>().FirstOrDefault(h => h.Value.xMin <= a + 0.001f && h.Value.xMax >= c - 0.001f);
                if (hole == null)
                    Piece(parent, original, r, solid, a, c, b.min.z, b.max.z, b);
                else
                {
                    Piece(parent, original, r, solid, a, c, b.min.z, hole.Value.yMin, b);
                    Piece(parent, original, r, solid, a, c, hole.Value.yMax, b.max.z, b);
                }
            }
            original.gameObject.SetActive(false);
        }

        // Floor decals over the holes would float in the air.
        foreach (var t in SceneObjects())
        {
            if (t.IsChildOf(root) || t.name == "Concrete subfloor" || t.name == "Quarry floor bay") continue;
            var rend = t.GetComponent<Renderer>();
            if (rend == null || t.GetComponent<Collider>() != null) continue;
            Bounds b = rend.bounds;
            if (b.min.y < -0.02f || b.max.y > 0.06f) continue;
            if (holes.Any(h => b.max.x > h.xMin && b.min.x < h.xMax && b.max.z > h.yMin && b.min.z < h.yMax))
                t.gameObject.SetActive(false);
        }
    }

    private static void Piece(Transform parent, Transform original, Renderer r, bool solid, float x0, float x1, float z0, float z1, Bounds b)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = original.name + " piece";
        if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3((x0 + x1) * 0.5f, b.center.y, (z0 + z1) * 0.5f);
        go.transform.localScale = new Vector3(x1 - x0, b.size.y, z1 - z0);
        go.layer = original.gameObject.layer;
        var pr = go.GetComponent<Renderer>();
        if (r == null)
        {
            Object.DestroyImmediate(pr);
            Object.DestroyImmediate(go.GetComponent<MeshFilter>());
        }
        else
        {
            pr.sharedMaterials = r.sharedMaterials;
            pr.shadowCastingMode = r.shadowCastingMode;
            pr.receiveShadows = r.receiveShadows;
        }
        GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(original.gameObject));
    }

    private static Transform BuildGrate(Transform root, Kit k, out Collider collider, out ParticleSystem dust, out ParticleSystem debris)
    {
        var grate = Group("Rusted drain grate", root, new Vector3((GrateL + GrateR) * 0.5f, 0f, 0f));
        var col = new GameObject("Grate collider").AddComponent<BoxCollider>();
        col.transform.SetParent(grate, false);
        col.center = new Vector3(0f, -0.06f, 0f);
        col.size = new Vector3(GrateR - GrateL, 0.12f, GrateZ * 2f);
        collider = col;
        float half = (GrateR - GrateL) * 0.5f;
        for (int i = 0; i < 2; i++)
        {
            var piece = Group("Grate half " + (i == 0 ? "left" : "right"), grate, new Vector3((i == 0 ? -0.5f : 0.5f) * half, -0.025f, 0f));
            Box(piece, "Grate", Vector3.zero, new Vector3(half - 0.02f, 0.04f, GrateZ * 2f - 0.04f), k.Grate, false, true);
            Box(piece, "Rusted frame", new Vector3(0f, -0.005f, GrateZ - 0.04f), new Vector3(half, 0.05f, 0.06f), k.Rust, false, true);
            Box(piece, "Rusted frame", new Vector3(0f, -0.005f, -GrateZ + 0.04f), new Vector3(half, 0.05f, 0.06f), k.Rust, false, true);
            for (int b = 0; b < 5; b++)
                Box(piece, "Bar", new Vector3(0f, -0.01f, -GrateZ + 0.25f + b * 0.42f), new Vector3(half - 0.04f, 0.035f, 0.05f), k.Rust, false, true);
        }
        // Dark shaft below the grate so the hole reads from above.
        Box(root, "Grate shaft lining", new Vector3((GrateL + GrateR) * 0.5f, SlabBottom * 0.5f - 0.03f, GrateZ + 0.03f), new Vector3(GrateR - GrateL, -SlabBottom, 0.06f), k.Black, false);
        // Warning: a puddle and staining around the grate, a "SLIPPERY" plate.
        foreach (float side in new[] { -1f, 1f })
        {
            Box(root, "Rust stain", new Vector3(side < 0f ? GrateL - 0.14f : GrateR + 0.14f, 0.003f, 0f), new Vector3(0.28f, 0.004f, GrateZ * 2f + 0.3f), k.Rust, false);
            Box(root, "Rust stain", new Vector3((GrateL + GrateR) * 0.5f, 0.003f, side * (GrateZ + 0.12f)), new Vector3(GrateR - GrateL, 0.004f, 0.24f), k.Rust, false);
        }
        dust = Dust(grate, k, "Grate dust", new Color(0.55f, 0.5f, 0.45f, 0.5f));
        debris = Debris(grate, k);
        return grate;
    }

    private static Transform BuildHatch(Transform root, Kit k, out Transform lid, out Collider collider)
    {
        var hatch = Group("Floor hatch", root, new Vector3(HatchL, 0f, 0f));
        // Frame flush with the floor.
        Box(hatch, "Hatch frame", new Vector3((HatchR - HatchL) * 0.5f, -0.01f, HatchZ + 0.05f), new Vector3(HatchR - HatchL + 0.16f, 0.03f, 0.1f), k.DarkSteel, false, true);
        Box(hatch, "Hatch frame", new Vector3((HatchR - HatchL) * 0.5f, -0.01f, -HatchZ - 0.05f), new Vector3(HatchR - HatchL + 0.16f, 0.03f, 0.1f), k.DarkSteel, false, true);
        Box(hatch, "Hatch frame", new Vector3(-0.04f, -0.01f, 0f), new Vector3(0.08f, 0.03f, HatchZ * 2f + 0.2f), k.DarkSteel, false, true);
        Box(hatch, "Hatch frame", new Vector3(HatchR - HatchL + 0.04f, -0.01f, 0f), new Vector3(0.08f, 0.03f, HatchZ * 2f + 0.2f), k.DarkSteel, false, true);
        Box(hatch, "Shaft lining", new Vector3((HatchR - HatchL) * 0.5f, SlabBottom * 0.5f, HatchZ), new Vector3(HatchR - HatchL, -SlabBottom, 0.04f), k.Black, false, true);
        lid = Group("Hatch lid hinge", hatch, Vector3.zero);
        var plate = Box(lid, "Hatch lid", new Vector3((HatchR - HatchL) * 0.5f, -0.03f, 0f), new Vector3(HatchR - HatchL, 0.06f, HatchZ * 2f), k.Steel, true, true);
        collider = plate.GetComponent<Collider>();
        Box(lid, "Lid handle", new Vector3(HatchR - HatchL - 0.12f, 0.012f, 0f), new Vector3(0.05f, 0.025f, 0.3f), k.Ochre, false, true);
        for (int i = 0; i < 3; i++)
            Box(lid, "Lid rib", new Vector3(0.15f + i * 0.25f, 0.004f, 0f), new Vector3(0.03f, 0.012f, HatchZ * 2f - 0.1f), k.DarkSteel, false, true);
        return hatch;
    }

    // Two linen racks fell across the lane: the only way on is down.
    private static void BuildBlocker(Transform root, Kit k)
    {
        var block = Group("Collapsed linen racks", root, new Vector3((BlockL + BlockR) * 0.5f, 0f, -0.2f));
        var col = block.gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 1.8f, 0f);
        col.size = new Vector3(BlockR - BlockL, 3.6f, 1.7f);
        for (int i = 0; i < 2; i++)
        {
            var rack = Group("Fallen rack", block, new Vector3(i == 0 ? -0.15f : 0.2f, 0f, i == 0 ? 0.15f : -0.2f));
            rack.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? -24f : 21f);
            foreach (float x in new[] { -0.42f, 0.42f })
            foreach (float z in new[] { -0.3f, 0.3f })
                Box(rack, "Upright", new Vector3(x, 1.2f, z), new Vector3(0.05f, 2.4f, 0.05f), k.Steel, false, true);
            foreach (float y in new[] { 0.35f, 1.0f, 1.65f, 2.3f })
                Box(rack, "Shelf", new Vector3(0f, y, 0f), new Vector3(0.9f, 0.04f, 0.64f), k.DarkSteel, false, true);
            foreach (float y in new[] { 0.5f, 1.15f })
                Box(rack, "Linen bundle", new Vector3(UnityEngine.Random.Range(-0.15f, 0.15f), y, 0f), new Vector3(0.7f, 0.24f, 0.5f), k.Linen, false, true);
        }
        for (int i = 0; i < 4; i++)
        {
            var heap = Box(block, "Spilled linen", new Vector3(-0.6f + i * 0.4f, 0.08f, 0.3f - i * 0.15f), new Vector3(0.6f, 0.16f, 0.5f), i % 2 == 0 ? k.Linen : k.Canvas, false, true);
            heap.transform.localRotation = Quaternion.Euler(0f, i * 23f, i * 3f);
        }
    }

    // ======================================================================== sewer shell
    private static void BuildShell(Transform root, Kit k)
    {
        var shell = Group("Shell", root);
        float depth = BackZ - FrontFace;
        float zc = (BackZ + FrontFace) * 0.5f;

        // Floor in tiles (each picks its own nearest lights).
        for (float x = X0 - 2f; x < X1 + 2f; x += 3f)
            Box(shell, "Pool floor", new Vector3(x + 1.5f, Floor - 0.5f, zc + 0.2f), new Vector3(3f, 1f, depth + 0.4f), k.Slime, true);
        Box(shell, "Below the floor", new Vector3((X0 + X1) * 0.5f, Floor - 3f, FrontFace - 0.02f), new Vector3(X1 - X0 + 10f, 4f, 0.1f), k.Black, false);

        // Back wall: wet concrete above, slime-dark below the old waterline.
        for (float x = X0 - 6f; x < X1 + 6f; x += 3f)
        for (float y = Floor; y < SlabBottom - 0.01f; y += 3.8f)
        {
            float top = Mathf.Min(SlabBottom, y + 3.8f);
            var mat = top < -6f ? k.Slime : k.Concrete;
            Box(shell, "Back wall", new Vector3(x + 1.5f, (y + top) * 0.5f, BackZ + 0.25f), new Vector3(3f, top - y, 0.5f), mat, false);
        }
        // Waterline stain bands.
        foreach (float y in new[] { -5.2f, -6.4f, -7.25f })
            Box(shell, "Waterline stain", new Vector3((X0 + X1) * 0.5f, y, BackZ - 0.01f), new Vector3(X1 - X0 + 6f, 0.12f, 0.02f), k.Rust, false)
                .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        // Side walls (thick, with front faces).
        foreach (var (x0, x1) in new[] { (X0 - 6f, X0), (X1, X1 + 6f) })
        for (float y = Floor; y < SlabBottom - 0.01f; y += 3.6f)
        {
            float top = Mathf.Min(SlabBottom, y + 3.6f);
            Box(shell, "Side wall", new Vector3((x0 + x1) * 0.5f, (y + top) * 0.5f, zc), new Vector3(x1 - x0, top - y, depth), top < -6f ? k.Slime : k.Concrete, true);
        }

        // Ceiling: thick concrete behind the cross-section line, with the grate and hatch shafts.
        var cuts = new[] { (GrateL, GrateR, -GrateZ, GrateZ), (HatchL, HatchR, -HatchZ, HatchZ) };
        var xs = new List<float> { X0 - 6f, GrateL, GrateR, HatchL, HatchR, X1 + 6f };
        for (int i = 0; i < xs.Count - 1; i++)
        {
            float a = xs[i], c = xs[i + 1];
            var cut = cuts.FirstOrDefault(h => Mathf.Approximately(h.Item1, a));
            if (cut.Item1 == 0f)
            {
                for (float x = a; x < c - 0.01f; x += 3f)
                {
                    float e = Mathf.Min(c, x + 3f);
                    Box(shell, "Ceiling", new Vector3((x + e) * 0.5f, (Ceil + SlabBottom) * 0.5f, zc), new Vector3(e - x, SlabBottom - Ceil, depth), k.Concrete, true);
                }
            }
            else
            {
                if (cut.Item3 > FrontFace + 0.01f)
                    Box(shell, "Ceiling", new Vector3((a + c) * 0.5f, (Ceil + SlabBottom) * 0.5f, (FrontFace + cut.Item3) * 0.5f), new Vector3(c - a, SlabBottom - Ceil, cut.Item3 - FrontFace), k.Concrete, true);
                Box(shell, "Ceiling", new Vector3((a + c) * 0.5f, (Ceil + SlabBottom) * 0.5f, (cut.Item4 + BackZ) * 0.5f), new Vector3(c - a, SlabBottom - Ceil, BackZ - cut.Item4), k.Concrete, true);
                Box(shell, "Shaft wall", new Vector3((a + c) * 0.5f, (Ceil + SlabBottom) * 0.5f, cut.Item4 + 0.02f), new Vector3(c - a, SlabBottom - Ceil, 0.04f), k.Black, false);
            }
        }
        // Earth above where the laundry floor ends, so the right chamber has a roof.
        Box(shell, "Rock above", new Vector3(48.65f, 0.71f, 1.9f), new Vector3(8.7f, 2.18f, 6.2f), k.Black, false);
        // Ceiling ribs behind the lane.
        for (float x = X0 + 1.5f; x < X1; x += 4.1f)
            if (x < DivL - 0.4f || x > DivR + 0.4f)
                Box(shell, "Ceiling rib", new Vector3(x, Ceil - 0.25f, (1.0f + BackZ) * 0.5f), new Vector3(0.42f, 0.5f, BackZ - 1.0f), k.Concrete, false);

        // Dividing wall and the flooded tunnel under it.
        for (float y = DivBottom; y < Ceil - 0.01f; y += 2.9f)
        {
            float top = Mathf.Min(Ceil, y + 2.9f);
            Box(shell, "Dividing wall", new Vector3((DivL + DivR) * 0.5f, (y + top) * 0.5f, zc), new Vector3(DivR - DivL, top - y, depth), top < -6f ? k.Slime : k.Concrete, true);
        }
        Box(shell, "Tunnel lintel", new Vector3((DivL + DivR) * 0.5f, DivBottom - 0.08f, zc), new Vector3(DivR - DivL + 0.3f, 0.16f, depth), k.Rust, false);
        Box(shell, "Pipe bundle bed", new Vector3((DivL + DivR) * 0.5f, (Floor + TunnelBottom) * 0.5f, zc), new Vector3(DivR - DivL, TunnelBottom - Floor, depth), k.Slime, true);
        foreach (var (y, r) in new[] { (TunnelBottom - 0.5f, 0.46f), (TunnelBottom - 1.5f, 0.4f), (TunnelBottom - 2.55f, 0.5f), (TunnelBottom - 3.55f, 0.36f) })
            Pipe(shell, "Bundle pipe", new Vector3(DivL - 2.3f, y, FrontFace + 0.55f), new Vector3(DivR + 2.1f, y, FrontFace + 0.55f), r, r > 0.45f ? k.Rust : k.Iron);
        foreach (float x in new[] { DivL - 2.2f, DivR + 2.0f })
        {
            Box(shell, "Bundle bracket", new Vector3(x, TunnelBottom - 2f, FrontFace + 0.6f), new Vector3(0.18f, 4.4f, 0.3f), k.DarkSteel, false);
        }

        // Platform in the right chamber.
        Box(shell, "Platform deck", new Vector3((PlatL + X1) * 0.5f, PlatTop - 0.15f, zc), new Vector3(X1 - PlatL, 0.3f, depth), k.Concrete, true);
        Box(shell, "Platform edge", new Vector3(PlatL + 0.05f, PlatTop - 0.01f, zc), new Vector3(0.12f, 0.04f, depth), k.Ochre, false);
        foreach (float x in new[] { PlatL + 0.3f, PlatL + 1.8f })
            Box(shell, "Platform pier", new Vector3(x, (Floor + PlatTop - 0.3f) * 0.5f, 3.2f), new Vector3(0.4f, PlatTop - 0.3f - Floor, 0.4f), k.Slime, false);
        for (float x = PlatL + 0.3f; x < X1; x += 0.9f)
            Box(shell, "Rail post", new Vector3(x, PlatTop + 0.55f, BackZ - 0.4f), new Vector3(0.05f, 1.1f, 0.05f), k.Steel, false);
        Box(shell, "Rail", new Vector3((PlatL + X1) * 0.5f, PlatTop + 1.08f, BackZ - 0.4f), new Vector3(X1 - PlatL, 0.05f, 0.05f), k.Steel, false);
    }

    private static void BuildDressing(Transform root, Kit k)
    {
        var d = Group("Dressing", root);
        // Big pipes along the back wall.
        Pipe(d, "Main sewer pipe", new Vector3(X0, -3.3f, BackZ - 0.4f), new Vector3(DivL, -3.3f, BackZ - 0.4f), 0.36f, k.Iron);
        Pipe(d, "Service pipe", new Vector3(X0, -4.15f, BackZ - 0.3f), new Vector3(X1, -4.15f, BackZ - 0.3f), 0.2f, k.Rust);
        Pipe(d, "Cable run", new Vector3(X0, -1.35f, BackZ - 0.15f), new Vector3(X1, -1.35f, BackZ - 0.15f), 0.05f, k.Dark);
        for (float x = X0 + 1f; x < X1; x += 2.6f)
        {
            Box(d, "Pipe clamp", new Vector3(x, -3.3f, BackZ - 0.25f), new Vector3(0.08f, 0.85f, 0.42f), k.DarkSteel, false);
            // Sagging cable loops.
            Pipe(d, "Cable", new Vector3(x, -1.35f, BackZ - 0.18f), new Vector3(x + 1.3f, -1.7f, BackZ - 0.2f), 0.025f, k.Dark);
            Pipe(d, "Cable", new Vector3(x + 1.3f, -1.7f, BackZ - 0.2f), new Vector3(x + 2.6f, -1.35f, BackZ - 0.18f), 0.025f, k.Dark);
        }
        foreach (float x in new[] { 28.6f, 33.9f, 37.3f, 47.6f })
            Pipe(d, "Standpipe", new Vector3(x, Floor, BackZ - 0.6f), new Vector3(x, Ceil, BackZ - 0.6f), x == 47.6f ? 0.3f : 0.22f, k.Iron);

        // Rusted catwalk along the back wall.
        Box(d, "Catwalk", new Vector3(34.8f, -5.35f, BackZ - 0.5f), new Vector3(16.5f, 0.06f, 0.95f), k.Grate, false);
        for (float x = 27f; x < 43.2f; x += 1.3f)
        {
            Box(d, "Catwalk bracket", new Vector3(x, -5.6f, BackZ - 0.5f), new Vector3(0.05f, 0.5f, 0.9f), k.Rust, false);
            Box(d, "Catwalk post", new Vector3(x, -4.85f, BackZ - 0.95f), new Vector3(0.04f, 1f, 0.04f), k.Rust, false);
        }
        Box(d, "Catwalk rail", new Vector3(34.8f, -4.36f, BackZ - 0.95f), new Vector3(16.5f, 0.04f, 0.04f), k.Rust, false);

        // Flooded stairs and a bricked-up door on the left wall (behind the lane).
        for (int i = 0; i < 12; i++)
        {
            float y = -9.2f + i * 0.42f;
            Box(d, "Flooded step", new Vector3(X0 + 0.4f + i * 0.33f, y, BackZ - 1.1f), new Vector3(0.36f, 0.42f, 1.6f), k.Concrete, false);
        }
        Box(d, "Landing", new Vector3(X0 + 4.4f, -4.3f, BackZ - 1.1f), new Vector3(1.2f, 0.25f, 1.6f), k.Concrete, false);
        Box(d, "Bricked door", new Vector3(X0 + 4.5f, -3.1f, BackZ - 0.05f), new Vector3(1.0f, 2.1f, 0.06f), k.Slime, false);
        Box(d, "Door frame", new Vector3(X0 + 4.5f, -2.02f, BackZ - 0.06f), new Vector3(1.2f, 0.1f, 0.08f), k.Rust, false);

        // Junk on the pool floor.
        Box(d, "Broken ladder section", new Vector3(37.3f, Floor + 0.35f, 1.9f), new Vector3(0.5f, 0.05f, 2.4f), k.Rust, false)
            .transform.rotation = Quaternion.Euler(0f, 18f, 14f);
        for (int i = 0; i < 9; i++)
        {
            float x = X0 + 1.5f + i * 2.7f + UnityEngine.Random.Range(-0.5f, 0.5f);
            if (x > DivL - 0.3f && x < DivR + 0.3f) continue;
            var lump = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(lump.GetComponent<Collider>());
            lump.name = "Silt heap";
            lump.transform.SetParent(d, false);
            lump.transform.position = new Vector3(x, Floor + 0.05f, UnityEngine.Random.Range(1.2f, 3.8f));
            lump.transform.localScale = new Vector3(UnityEngine.Random.Range(1.2f, 2.4f), 0.35f, UnityEngine.Random.Range(0.8f, 1.5f));
            lump.GetComponent<Renderer>().sharedMaterial = k.Slime;
        }
        foreach (var (x, z, s) in new[] { (29.4f, 2.6f, 0.6f), (39.1f, 3.3f, 0.5f), (49.4f, 1.8f, 0.55f) })
            Box(d, "Sunken crate", new Vector3(x, Floor + s * 0.5f, z), new Vector3(s, s, s), k.Canvas, false).transform.rotation = Quaternion.Euler(0f, x * 7f, 0f);
        Pipe(d, "Sunken drum", new Vector3(44.2f, Floor + 0.32f, 3.0f), new Vector3(44.9f, Floor + 0.32f, 3.3f), 0.32f, k.Rust);

        // Stencils.
        Label(d, "SEWER  L-2", new Vector3(30.5f, -2.25f, BackZ - 0.02f), 0.05f, k, new Color(0.62f, 0.6f, 0.5f));
        Label(d, "DANGER  FLOOD RISK", new Vector3(41.2f, -2.4f, BackZ - 0.02f), 0.035f, k, new Color(0.75f, 0.55f, 0.2f));
        Label(d, "HATCH", new Vector3(LadderX - 0.9f, -2.2f, 0.95f), 0.03f, k, new Color(0.85f, 0.6f, 0.25f));
    }

    // ======================================================================== lights
    private static Light Floodlight(Transform root, string name, Vector3 at, Vector3 aimAt, float intensity, float range,
        float angle, bool shadows, Kit k, List<Renderer> lenses, bool beam = true, bool small = false)
    {
        var g = Group(name, root, at);
        Vector3 dir = (aimAt - at).normalized;
        g.rotation = Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up);
        float s = small ? 0.6f : 1f;
        Box(g, "Housing", new Vector3(0f, 0f, -0.12f * s), new Vector3(0.55f, 0.4f, 0.3f) * s, k.DarkSteel, false, true);
        Box(g, "Hood", new Vector3(0f, 0.2f * s, 0.05f * s), new Vector3(0.6f, 0.04f, 0.2f) * s, k.DarkSteel, false, true);
        var lens = Box(g, "Lens", new Vector3(0f, 0f, 0.035f * s), new Vector3(0.46f, 0.32f, 0.02f) * s, k.Lens, false, true);
        lenses.Add(lens.GetComponent<Renderer>());
        if (!small)
        {
            Box(root, name + " stand", at + Vector3.down * 0.2f, new Vector3(0.12f, 0.4f, 0.12f), k.DarkSteel, false);
            Box(root, name + " base", new Vector3(at.x, Floor + 0.04f, at.z), new Vector3(0.6f, 0.08f, 0.45f), k.DarkSteel, false);
        }
        var light = new GameObject("Spot").AddComponent<Light>();
        light.transform.SetParent(g, false);
        light.transform.localPosition = new Vector3(0f, 0f, 0.06f);
        light.type = LightType.Spot;
        light.color = new Color(0.84f, 0.93f, 1f);
        light.intensity = intensity;
        light.range = range;
        light.spotAngle = angle;
        light.innerSpotAngle = angle * 0.45f;
        light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        light.shadowStrength = 0.85f;
        light.renderMode = LightRenderMode.Auto;

        // Glow on the lens, always facing the camera.
        var glow = Primitive(PrimitiveType.Quad, root, name + " glow", k.Glow);
        glow.position = at + dir * 0.08f + Vector3.back * 0.1f;
        glow.localScale = Vector3.one * (small ? 1.3f : beam ? 2.2f : 4.2f);
        glow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        if (beam)
        {
            Vector3 flat = new Vector3(dir.x, dir.y, 0f).normalized;
            BeamQuad(root, name + " beam", at, flat, 9.5f, 3.6f, k.Beam);
            BeamQuad(root, name + " beam haze", at, flat, 11.5f, 7.5f, k.BeamSoft);
            var dust = BeamDust(root, k, name + " motes", at + flat * 3.5f, flat);
            _ = dust;
        }
        return light;
    }

    private static void BeamQuad(Transform root, string name, Vector3 source, Vector3 dir, float length, float width, Material m)
    {
        var q = Primitive(PrimitiveType.Quad, root, name, m);
        q.position = source + dir * (length * 0.5f) + Vector3.back * 0.05f;
        q.rotation = Quaternion.LookRotation(Vector3.forward, -dir);
        q.localScale = new Vector3(width, length, 1f);
        q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    private static Light EmergencyLamp(Transform root, Vector3 at, Kit k, List<Renderer> lenses)
    {
        var g = Group("Emergency lamp", root, at);
        Box(g, "Bracket", new Vector3(0f, 0.12f, 0.06f), new Vector3(0.14f, 0.1f, 0.14f), k.DarkSteel, false, true);
        var lens = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(lens.GetComponent<Collider>());
        lens.name = "Red dome";
        lens.transform.SetParent(g, false);
        lens.transform.localScale = new Vector3(0.18f, 0.08f, 0.18f);
        lens.GetComponent<Renderer>().sharedMaterial = k.RedLens;
        lenses.Add(lens.GetComponent<Renderer>());
        var light = Point(g, "Red light", new Vector3(0f, -0.1f, -0.6f), new Color(1f, 0.1f, 0.05f), 3.6f, 11f);
        light.enabled = false;
        return light;
    }

    private static void Practical(Transform root, string name, Vector3 at, Color color, float intensity, float range, Material lensMat, Kit k)
    {
        var g = Group(name, root, at);
        var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(bulb.GetComponent<Collider>());
        bulb.name = "Bulb";
        bulb.transform.SetParent(g, false);
        bulb.transform.localScale = Vector3.one * 0.1f;
        bulb.GetComponent<Renderer>().sharedMaterial = lensMat;
        for (int i = 0; i < 4; i++)
        {
            var bar = Box(g, "Cage", Vector3.zero, new Vector3(0.012f, 0.2f, 0.012f), k.DarkSteel, false, true);
            bar.transform.localPosition = Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(0.08f, 0f, 0f);
        }
        Box(g, "Mount", new Vector3(0f, 0.13f, 0f), new Vector3(0.12f, 0.06f, 0.12f), k.DarkSteel, false, true);
        Point(g, "Light", Vector3.down * 0.05f, color, intensity, range);
        var glow = Primitive(PrimitiveType.Quad, g, "Glow", k.Glow);
        glow.localPosition = Vector3.back * 0.06f;
        glow.localScale = Vector3.one * 0.7f;
        glow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    private static Light Caustics(Transform root, string name, Vector3 at, Vector3 dir, float intensity, float seed, bool upward)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.transform.SetParent(root, false);
        light.transform.position = at;
        light.transform.rotation = Quaternion.LookRotation(dir, Vector3.forward);
        light.type = LightType.Spot;
        light.spotAngle = 150f;
        light.range = upward ? 7f : 12f;
        light.intensity = intensity;
        light.color = new Color(0.6f, 0.85f, 0.88f);
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.ForcePixel;
        var c = light.gameObject.AddComponent<CausticsLight>();
        Set(c, "seed", seed);
        Set(c, "scale", upward ? 4.5f : 3f);
        Set(c, "limitRange", upward);
        Set(c, "stopAtY", Ceil + 0.05f);
        return light;
    }

    // ======================================================================== puzzle
    private struct ValveParts { public Transform wheel; public ParticleSystem inflow, inflowBubbles; public Renderer indicator; public Light indicatorLight; }

    private static WaterInletValve BuildValve(Transform root, Kit k, WaterController water, out ValveParts parts)
    {
        var g = Group("WATER INLET valve", root, new Vector3(ValveX, ValveY, 0.55f));
        var valve = g.gameObject.AddComponent<WaterInletValve>();
        // Pipe from the floor through the valve body, up the wall to the inlet mouth.
        const float pipeZ = 0.95f;
        Pipe(root, "Inlet pipe", new Vector3(ValveX, Floor, pipeZ), new Vector3(ValveX, -2.6f, pipeZ), 0.2f, k.Iron);
        Pipe(root, "Inlet pipe", new Vector3(ValveX, -2.6f, pipeZ), new Vector3(X0, -2.6f, pipeZ), 0.2f, k.Iron);
        Box(root, "Pipe elbow", new Vector3(ValveX, -2.6f, pipeZ), new Vector3(0.46f, 0.46f, 0.46f), k.Iron, false);
        Pipe(root, "Inlet mouth", new Vector3(X0, -2.6f, pipeZ), new Vector3(X0 + 0.75f, -2.6f, pipeZ), 0.3f, k.Rust);
        Box(root, "Valve body", new Vector3(ValveX, ValveY, pipeZ), new Vector3(0.5f, 0.55f, 0.5f), k.ValveRed, false);
        Pipe(root, "Valve stem", new Vector3(ValveX, ValveY, pipeZ), new Vector3(ValveX, ValveY, 0.5f), 0.05f, k.Steel);
        var wheel = Group("Wheel", g, new Vector3(0f, 0f, -0.08f));
        var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(rim.GetComponent<Collider>());
        rim.name = "Wheel rim";
        rim.transform.SetParent(wheel, false);
        rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        rim.transform.localScale = new Vector3(0.62f, 0.025f, 0.62f);
        rim.GetComponent<Renderer>().sharedMaterial = k.ValveRed;
        var hole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(hole.GetComponent<Collider>());
        hole.name = "Wheel opening";
        hole.transform.SetParent(wheel, false);
        hole.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        hole.transform.localPosition = new Vector3(0f, 0f, -0.002f);
        hole.transform.localScale = new Vector3(0.48f, 0.03f, 0.48f);
        hole.GetComponent<Renderer>().sharedMaterial = k.Dark;
        for (int i = 0; i < 3; i++)
        {
            var spoke = Box(wheel, "Spoke", new Vector3(0f, 0f, -0.035f), new Vector3(0.5f, 0.05f, 0.04f), k.ValveRed, false, true);
            spoke.transform.localRotation = Quaternion.Euler(0f, 0f, i * 60f);
        }
        Box(wheel, "Hub", new Vector3(0f, 0f, -0.05f), new Vector3(0.1f, 0.1f, 0.06f), k.Steel, false, true);
        // Sign with flow arrows up the pipe.
        Sign(root, "WATER INLET", new Vector3(ValveX - 0.95f, ValveY + 0.75f, pipeZ + 0.1f), 1.1f, k);
        for (int i = 0; i < 5; i++)
            Chevron(root, new Vector3(ValveX, ValveY + 1.3f + i * 1.9f, pipeZ - 0.21f), Vector3.up, k.Ochre);
        Chevron(root, new Vector3(ValveX - 1.4f, -2.6f, pipeZ - 0.21f), Vector3.left, k.Ochre);
        Chevron(root, new Vector3(ValveX - 2.8f, -2.6f, pipeZ - 0.21f), Vector3.left, k.Ochre);
        var lamp = Box(g, "Indicator", new Vector3(0.55f, 0.4f, 0.35f), new Vector3(0.1f, 0.1f, 0.06f), k.Indicator, false, true);
        var lampLight = Point(g, "Indicator light", new Vector3(0.55f, 0.4f, 0.1f), Color.red, 0.9f, 2.6f);
        // Second indicator at the inlet mouth.
        Box(root, "Inlet indicator housing", new Vector3(X0 + 0.2f, -2.05f, pipeZ - 0.15f), new Vector3(0.16f, 0.16f, 0.1f), k.DarkSteel, false);

        var inflow = Particles(root, "Inflow stream", new Vector3(X0 + 0.78f, -2.62f, pipeZ - 0.05f), k.Splash, true, 70f, (0.9f, 1.3f), (2.2f, 2.8f), (0.25f, 0.45f), new Color(0.8f, 0.9f, 0.92f, 0.5f), 1f, 400);
        var shape = inflow.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 6f;
        shape.radius = 0.12f;
        inflow.transform.rotation = Quaternion.LookRotation(Vector3.right + Vector3.down * 0.15f);
        var rend = inflow.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.12f;
        rend.lengthScale = 1.2f;
        var sz = inflow.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
        var inflowBubbles = Bubbles(root, k, "Inflow churn", 40f, 1.4f);
        inflowBubbles.transform.position = new Vector3(X0 + 1.7f, -8f, 0.6f);
        var bshape = inflowBubbles.shape;
        bshape.shapeType = ParticleSystemShapeType.Box;
        bshape.scale = new Vector3(1.2f, 2.5f, 0.8f);
        parts = new ValveParts { wheel = wheel, inflow = inflow, inflowBubbles = inflowBubbles, indicator = lamp.GetComponent<Renderer>(), indicatorLight = lampLight };
        return valve;
    }

    private struct DrainParts { public Transform handle, flap; public ParticleSystem swirl, bubbles; public Renderer indicator; public Light indicatorLight; }

    private static DrainControlLever BuildDrainControl(Transform root, Kit k, Transform surfaceRig, out DrainParts parts, out Transform ledge)
    {
        var g = Group("DRAIN CONTROL lever", root, new Vector3(LeverX, PlatTop + 0.9f, 0.75f));
        var lever = g.gameObject.AddComponent<DrainControlLever>();
        Box(root, "Lever box", new Vector3(LeverX, PlatTop + 0.45f, 0.95f), new Vector3(0.5f, 0.9f, 0.4f), k.DarkSteel, false);
        Box(root, "Lever box stripe", new Vector3(LeverX, PlatTop + 0.75f, 0.74f), new Vector3(0.5f, 0.06f, 0.02f), k.Ochre, false);
        var handle = Group("Handle pivot", g, new Vector3(0f, 0.02f, 0f));
        Box(handle, "Handle", new Vector3(0f, 0.35f, 0f), new Vector3(0.05f, 0.7f, 0.05f), k.Steel, false, true);
        Box(handle, "Grip", new Vector3(0f, 0.72f, 0f), new Vector3(0.09f, 0.14f, 0.09f), k.ValveRed, false, true);
        Sign(root, "DRAIN CONTROL", new Vector3(LeverX, PlatTop + 1.7f, BackZ - 0.08f), 1.35f, k);
        Chevron(root, new Vector3(LeverX - 1.1f, PlatTop + 1.7f, BackZ - 0.1f), Vector3.left, k.Ochre);
        Chevron(root, new Vector3(LeverX - 1.6f, PlatTop + 1.7f, BackZ - 0.1f), Vector3.left, k.Ochre);
        Pipe(root, "Linkage", new Vector3(LeverX, PlatTop + 0.1f, 1.1f), new Vector3(DrainX, Floor + 0.4f, 1.1f), 0.04f, k.Steel);
        var lamp = Box(root, "Drain indicator", new Vector3(LeverX + 0.32f, PlatTop + 1.0f, 0.74f), new Vector3(0.1f, 0.1f, 0.05f), k.Indicator, false);
        var lampLight = Point(root, "Drain indicator light", new Vector3(LeverX + 0.32f, PlatTop + 1.0f, 0.5f), Color.red, 0.8f, 2.4f);

        // Drain on the floor of the right chamber.
        var drain = Group("Floor drain", root, new Vector3(DrainX, Floor + 0.02f, 0.9f));
        Box(drain, "Drain pit", Vector3.zero, new Vector3(1.1f, 0.02f, 1.1f), k.Black, false, true);
        Box(drain, "Drain grate", new Vector3(0f, 0.03f, 0f), new Vector3(1.0f, 0.03f, 1.0f), k.Grate, false, true);
        var flap = Group("Drain flap hinge", drain, new Vector3(0f, 0.08f, 0.5f));
        Box(flap, "Drain flap", new Vector3(0f, 0.45f, 0f), new Vector3(1.0f, 0.9f, 0.05f), k.Rust, false, true);
        flap.localRotation = Quaternion.identity;

        var swirl = Ripples(surfaceRig, k, "Drain whirl", 0.35f, 1.4f);
        swirl.transform.position = new Vector3(DrainX, BaseLevel + 0.02f, 0.9f);
        var main = swirl.main;
        main.loop = true;
        main.playOnAwake = true;
        var em = swirl.emission;
        em.rateOverTime = 7f;
        var shape = swirl.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.7f;
        shape.rotation = new Vector3(90f, 0f, 0f);
        var vel = swirl.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.orbitalX = vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
        vel.orbitalY = new ParticleSystem.MinMaxCurve(2.2f);
        vel.radial = new ParticleSystem.MinMaxCurve(-0.35f);
        vel.x = vel.y = vel.z = new ParticleSystem.MinMaxCurve(0f);
        var sz = swirl.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        var bubbles = Bubbles(root, k, "Drain suction", 25f, 1.2f);
        bubbles.transform.position = new Vector3(DrainX, Floor + 1.6f, 0.9f);
        var bmain = bubbles.main;
        bmain.gravityModifier = 0.25f;
        var bshape = bubbles.shape;
        bshape.shapeType = ParticleSystemShapeType.Box;
        bshape.scale = new Vector3(1.4f, 2f, 0.8f);

        ledge = Group("Platform ledge", root, new Vector3(PlatL + 0.4f, PlatTop, 0f));
        parts = new DrainParts { handle = handle, flap = flap, swirl = swirl, bubbles = bubbles, indicator = lamp.GetComponent<Renderer>(), indicatorLight = lampLight };
        return lever;
    }

    private static LadderClimbController BuildLadder(Transform root, Kit k, out Transform lowest, out Transform shaftTop)
    {
        var g = Group("Service ladder", root, new Vector3(LadderX, 0f, 0.62f));
        var ladder = g.gameObject.AddComponent<LadderClimbController>();
        foreach (float dx in new[] { -0.25f, 0.25f })
        {
            Box(g, "Rail", new Vector3(dx, (LowestRung - 0.25f + 0.05f) * 0.5f, 0f), new Vector3(0.05f, -(LowestRung - 0.25f) + 0.05f, 0.06f), k.Steel, false, true);
            // Torn-off stub, bent outwards.
            var stub = Box(g, "Bent stub", new Vector3(dx * 1.25f, LowestRung - 0.5f, 0f), new Vector3(0.05f, 0.55f, 0.06f), k.Rust, false, true);
            stub.transform.localRotation = Quaternion.Euler(0f, 0f, dx > 0f ? 24f : -31f);
        }
        for (float y = LowestRung; y < -0.25f; y += 0.3f)
            Box(g, "Rung", new Vector3(0f, y, 0f), new Vector3(0.5f, 0.035f, 0.035f), k.Steel, false, true);
        Box(g, "Hanging rung", new Vector3(-0.1f, LowestRung - 0.42f, 0.02f), new Vector3(0.36f, 0.035f, 0.035f), k.Rust, false, true)
            .transform.localRotation = Quaternion.Euler(0f, 0f, -38f);
        lowest = Group("Lowest rung", g, new Vector3(0f, LowestRung, -0.62f));
        shaftTop = Group("Shaft top", g, new Vector3(0f, -0.08f, -0.62f));
        return ladder;
    }

    private static List<FloatingObjectController> BuildFloats(Transform root, Kit k, WaterController water)
    {
        var list = new List<FloatingObjectController>();
        var g = Group("Floating debris", root);
        foreach (var (name, x, z, size, draft) in new[]
        {
            ("Floating crate", 33.0f, 0f, new Vector3(0.7f, 0.55f, 0.8f), 0.12f),
            ("Floating crate", 43.05f, 0f, new Vector3(0.72f, 0.6f, 0.8f), 0.14f),
            ("Floating pallet", 37.9f, 0f, new Vector3(1.1f, 0.14f, 0.9f), 0.03f),
            ("Floating crate", 49.9f, 2.2f, new Vector3(0.6f, 0.5f, 0.6f), 0.12f),
            ("Floating barrel", 29.6f, 0.4f, new Vector3(0.55f, 0.8f, 0.55f), 0.32f),
            ("Floating planks", 41.0f, 1.5f, new Vector3(1.6f, 0.06f, 0.25f), 0.0f),
        })
        {
            bool solid = z < 0.5f;
            var obj = new GameObject(name);
            obj.transform.SetParent(g, false);
            obj.transform.position = new Vector3(x, BaseLevel - draft, z);
            if (name.Contains("barrel"))
            {
                var drum = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(drum.GetComponent<Collider>());
                drum.name = "Drum";
                drum.transform.SetParent(obj.transform, false);
                drum.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                drum.transform.localScale = new Vector3(size.x, size.y * 0.5f, size.z);
                drum.GetComponent<Renderer>().sharedMaterial = k.Rust;
            }
            else
            {
                Box(obj.transform, "Body", new Vector3(0f, size.y * 0.5f - draft * 0.2f, 0f), size, name.Contains("crate") ? k.Canvas : k.Rust, false, true);
                if (name.Contains("crate"))
                {
                    Box(obj.transform, "Slat", new Vector3(0f, size.y * 0.5f, -size.z * 0.5f - 0.01f), new Vector3(size.x, 0.06f, 0.02f), k.Rust, false, true);
                    Box(obj.transform, "Slat", new Vector3(0f, size.y * 0.85f, -size.z * 0.5f - 0.01f), new Vector3(size.x, 0.06f, 0.02f), k.Rust, false, true);
                }
            }
            if (solid)
            {
                var col = obj.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, size.y * 0.5f - draft * 0.2f, 0f);
                col.size = name.Contains("barrel") ? new Vector3(size.y, size.x, size.z) : size;
                var body = obj.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.Interpolate;
            }
            var f = obj.AddComponent<FloatingObjectController>();
            Link(f, "water", water);
            Set(f, "draft", draft);
            Set(f, "drift", solid ? 0.12f : 0.35f);
            list.Add(f);
        }
        return list;
    }

    private static Transform BuildBurstMain(Transform root, Kit k, out ParticleSystem jet, out ParticleSystem bubbles, out ParticleSystem drips, Transform waterRoot)
    {
        const float y = -2.55f, z = BackZ - 0.75f;
        Pipe(root, "Water main", new Vector3(X0, y, z), new Vector3(DivL, y, z), 0.3f, k.Iron);
        var joint = Group("Water main joint", root, new Vector3(33.4f, y, z));
        foreach (float dx in new[] { -0.14f, 0.14f })
        {
            var flange = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(flange.GetComponent<Collider>());
            flange.name = "Flange";
            flange.transform.SetParent(joint, false);
            flange.transform.localPosition = new Vector3(dx, 0f, 0f);
            flange.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            flange.transform.localScale = new Vector3(0.82f, 0.05f, 0.82f);
            flange.GetComponent<Renderer>().sharedMaterial = k.Rust;
        }
        jet = Particles(joint, "Burst jet", new Vector3(0f, -0.05f, -0.3f), k.Splash, true, 120f, (0.6f, 1.0f), (5f, 8f), (0.25f, 0.6f), new Color(0.85f, 0.92f, 0.95f, 0.55f), 1.1f, 600);
        jet.transform.localRotation = Quaternion.LookRotation(new Vector3(0.25f, -0.45f, -1f));
        var shape = jet.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 14f;
        shape.radius = 0.08f;
        var jr = jet.GetComponent<ParticleSystemRenderer>();
        jr.renderMode = ParticleSystemRenderMode.Stretch;
        jr.velocityScale = 0.08f;
        jr.lengthScale = 1.4f;
        jet.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var jm = jet.main;
        jm.playOnAwake = false;
        bubbles = Bubbles(root, k, "Burst churn", 60f, 1.3f);
        bubbles.transform.position = new Vector3(33.4f, -5.5f, 1.5f);
        var bshape = bubbles.shape;
        bshape.shapeType = ParticleSystemShapeType.Box;
        bshape.scale = new Vector3(2f, 3f, 1.5f);
        var bm = bubbles.main;
        bm.playOnAwake = false;
        drips = Particles(root, "Ceiling leaks", new Vector3((X0 + DivL) * 0.5f, Ceil - 0.05f, 1.2f), k.Drop, true, 26f, (0.9f, 1.6f), (0f, 0.2f), (0.02f, 0.04f), new Color(0.75f, 0.85f, 0.9f, 0.7f), 1f, 200);
        var dshape = drips.shape;
        dshape.shapeType = ParticleSystemShapeType.Box;
        dshape.scale = new Vector3(DivL - X0, 0.05f, 2.5f);
        var dr = drips.GetComponent<ParticleSystemRenderer>();
        dr.renderMode = ParticleSystemRenderMode.Stretch;
        dr.velocityScale = 0.04f;
        dr.lengthScale = 2f;
        var dm = drips.main;
        dm.playOnAwake = false;
        // Always-on slow drips.
        var slow = Particles(root, "Drips", new Vector3((X0 + X1) * 0.5f, Ceil - 0.05f, 1.8f), k.Drop, true, 3f, (1.2f, 2.2f), (0f, 0.1f), (0.015f, 0.03f), new Color(0.7f, 0.82f, 0.88f, 0.6f), 1f, 40);
        var sshape = slow.shape;
        sshape.shapeType = ParticleSystemShapeType.Box;
        sshape.scale = new Vector3(X1 - X0, 0.05f, 3f);
        var sr = slow.GetComponent<ParticleSystemRenderer>();
        sr.renderMode = ParticleSystemRenderMode.Stretch;
        sr.velocityScale = 0.04f;
        sr.lengthScale = 2f;
        _ = waterRoot;
        return joint;
    }

    private static void BuildObstacles(Transform root, Kit k)
    {
        var g = Group("Obstacles", root);
        float zc = (BackZ + FrontFace) * 0.5f, depth = BackZ - FrontFace;
        // Low beam: once the water rises past -3.8 he has to dive under it.
        Box(g, "Low concrete beam", new Vector3(42f, (Ceil - 3.8f) * 0.5f, zc), new Vector3(1f, Ceil + 3.8f, depth), k.Concrete, true);
        Box(g, "Beam rust streak", new Vector3(42f, -3.6f, FrontFace - 0.01f), new Vector3(1f, 0.3f, 0.02f), k.Rust, false);
        // Narrow standpipes near the ladder (swim over them).
        foreach (float x in new[] { 40.45f, 40.95f })
        {
            Pipe(g, "Narrow standpipe", new Vector3(x, Floor, 0f), new Vector3(x, -8.6f, 0f), 0.16f, k.Iron);
            var col = new GameObject("Standpipe collider").AddComponent<BoxCollider>();
            col.transform.SetParent(g, false);
            col.transform.position = new Vector3(x, (Floor - 8.6f) * 0.5f, 0f);
            col.size = new Vector3(0.32f, -8.6f - Floor, 1.2f);
        }
        Pipe(g, "Standpipe cross", new Vector3(40.2f, -8.9f, 0f), new Vector3(41.2f, -8.9f, 0f), 0.12f, k.Rust);
        // Collapsed structure: a fallen beam on the pool floor between the valve and the tunnel.
        var fallen = Box(g, "Fallen girder", new Vector3(36.8f, Floor + 1.4f, 0.4f), new Vector3(4.2f, 0.45f, 0.5f), k.Rust, true);
        fallen.transform.rotation = Quaternion.Euler(0f, 0f, 38f);
        Box(g, "Rubble", new Vector3(35.4f, Floor + 0.3f, 0.3f), new Vector3(1.4f, 0.6f, 1.2f), k.Concrete, true).transform.rotation = Quaternion.Euler(0f, 0f, 12f);
        // Pipes narrowing the tunnel.
        Pipe(g, "Tunnel pipe", new Vector3(DivL - 0.4f, DivBottom - 0.25f, 0.9f), new Vector3(DivR + 0.4f, DivBottom - 0.25f, 0.9f), 0.17f, k.Iron);
        Pipe(g, "Tunnel pipe", new Vector3(DivL - 0.4f, TunnelBottom + 0.2f, 1.4f), new Vector3(DivR + 0.4f, TunnelBottom + 0.2f, 1.4f), 0.2f, k.Rust);
    }

    private static List<BubbleColumn> BubbleVents(Transform root, Kit k, WaterController water)
    {
        var list = new List<BubbleColumn>();
        foreach (var (x, z) in new[] { (29.0f, 2.4f), (35.9f, 3.2f), (41.2f, 2.0f), (50.4f, 3.4f) })
        {
            var ps = Bubbles(root, k, "Bubble vent", 4f, 1f);
            ps.transform.position = new Vector3(x, Floor + 0.1f, z);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.15f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = false;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.6f;
            list.Add(ps.gameObject.AddComponent<BubbleColumn>());
        }
        return list;
    }

    // ======================================================================== particles
    private static ParticleSystem Particles(Transform parent, string name, Vector3 localPosition, Material m, bool loop, float rate,
        (float, float) life, (float, float) speed, (float, float) size, Color color, float gravity, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = loop;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.Item1, life.Item2);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.Item1, speed.Item2);
        main.startSize = new ParticleSystem.MinMaxCurve(size.Item1, size.Item2);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.maxParticles = max;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var em = ps.emission;
        em.rateOverTime = rate;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    private static ParticleSystem Bubbles(Transform parent, Kit k, string name, float rate, float life)
    {
        var ps = Particles(parent, name, Vector3.zero, k.Bubble, true, rate, (life * 0.6f, life), (0.3f, 0.9f), (0.025f, 0.075f), new Color(0.75f, 0.9f, 0.95f, 0.8f), -0.12f, 150);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.08f;
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.3f;
        noise.frequency = 1.4f;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.6f, 0.9f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        return ps;
    }

    private static ParticleSystem BeamDust(Transform root, Kit k, string name, Vector3 at, Vector3 dir)
    {
        var ps = Particles(root, name, Vector3.zero, k.Dust, true, 9f, (5f, 8f), (0.02f, 0.08f), (0.02f, 0.05f), new Color(0.8f, 0.9f, 1f, 0.55f), 0f, 120);
        ps.transform.position = at;
        ps.transform.rotation = Quaternion.LookRotation(Vector3.forward, dir);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(1.6f, 6f, 1.2f);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.06f;
        noise.frequency = 0.3f;
        var main = ps.main;
        main.prewarm = true;
        return ps;
    }

    private static void Mist(Transform rig, Kit k)
    {
        var ps = Particles(rig, "Surface mist", new Vector3((X0 + X1) * 0.5f, BaseLevel + 0.25f, 1.5f), k.Smoke, true, 7f, (7f, 11f), (0.02f, 0.08f), (1.5f, 3f), new Color(0.55f, 0.65f, 0.68f, 0.18f), -0.002f, 90);
        ps.transform.position = new Vector3((X0 + X1) * 0.5f, BaseLevel + 0.25f, 1.5f);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(X1 - X0, 0.2f, 4f);
        var main = ps.main;
        main.prewarm = true;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
        UseSmokeSheet(ps);
    }

    private static ParticleSystem SplashDrops(Transform parent, Kit k)
    {
        var ps = Particles(parent, "Splash drops", Vector3.zero, k.Drop, false, 0f, (0.6f, 1.3f), (2.5f, 8f), (0.05f, 0.13f), new Color(0.85f, 0.93f, 0.96f, 0.9f), 1.2f, 300);
        var main = ps.main;
        main.playOnAwake = false;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 28f;
        shape.radius = 0.3f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.05f;
        r.lengthScale = 1.5f;
        return ps;
    }

    private static ParticleSystem SplashRing(Transform parent, Kit k)
    {
        var ps = Particles(parent, "Splash spray", Vector3.zero, k.Splash, false, 0f, (0.8f, 1.8f), (0.8f, 3.2f), (0.6f, 1.6f), new Color(0.82f, 0.9f, 0.93f, 0.45f), 0.25f, 200);
        var main = ps.main;
        main.playOnAwake = false;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 60f;
        shape.radius = 0.4f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.8f));
        UseSmokeSheet(ps);
        return ps;
    }

    private static ParticleSystem Ripples(Transform parent, Kit k, string name, float startSize, float endScale)
    {
        var ps = Particles(parent, name, Vector3.zero, k.Ripple, false, 0f, (1.1f, 1.7f), (0f, 0f), (startSize * 0.7f, startSize), new Color(0.75f, 0.85f, 0.88f, 0.55f), 0f, 120);
        var main = ps.main;
        main.playOnAwake = false;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.25f;
        shape.rotation = new Vector3(90f, 0f, 0f);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, endScale * 2.5f));
        return ps;
    }

    private static ParticleSystem Dust(Transform parent, Kit k, string name, Color color)
    {
        var ps = Particles(parent, name, Vector3.zero, k.Smoke, false, 0f, (1.2f, 2.4f), (0.2f, 0.9f), (0.3f, 0.8f), color, -0.02f, 80);
        var main = ps.main;
        main.playOnAwake = false;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(1.3f, 0.1f, 2f);
        UseSmokeSheet(ps);
        return ps;
    }

    private static ParticleSystem Debris(Transform parent, Kit k)
    {
        var ps = Particles(parent, "Grate debris", Vector3.zero, k.Drop, false, 0f, (1f, 1.6f), (0.5f, 2.2f), (0.03f, 0.07f), new Color(0.35f, 0.25f, 0.18f, 1f), 1.6f, 80);
        var main = ps.main;
        main.playOnAwake = false;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(1.3f, 0.05f, 2f);
        return ps;
    }

    private static ParticleSystem BodyDrips(Transform parent, Kit k)
    {
        var ps = Particles(parent, "Body drips", Vector3.zero, k.Drop, true, 22f, (0.4f, 0.7f), (0f, 0.3f), (0.02f, 0.04f), new Color(0.75f, 0.85f, 0.9f, 0.8f), 1.2f, 80);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(0.5f, 1.4f, 0.3f);
        var main = ps.main;
        main.playOnAwake = false;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.04f;
        r.lengthScale = 2f;
        return ps;
    }

    private const int SmokeTiles = 4;

    private static void UseSmokeSheet(ParticleSystem ps)
    {
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.numTilesX = SmokeTiles;
        sheet.numTilesY = SmokeTiles;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, SmokeTiles * SmokeTiles - 1);
        sheet.cycleCount = 1;
    }

    // ======================================================================== HUD
    private static VentilationHud BuildHud(Kit k, out Image meterFill, out CanvasGroup meterGroup)
    {
        var root = new GameObject("Sewer HUD", typeof(Canvas), typeof(CanvasScaler));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 22;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var plate = UiImage(root.transform, "Hint plate", new Color(0.02f, 0.025f, 0.03f, 0.62f));
        var plateRect = (RectTransform)plate.transform;
        plateRect.anchorMin = plateRect.anchorMax = new Vector2(0.5f, 0f);
        plateRect.pivot = new Vector2(0.5f, 0f);
        plateRect.anchoredPosition = new Vector2(0f, 48f);
        plateRect.sizeDelta = new Vector2(820f, 54f);
        var hint = MakeText(plate.transform, "Hint", 26, new Color(0.89f, 0.84f, 0.74f), k.Font);
        plate.gameObject.SetActive(false);

        // Air meter, bottom left.
        var meter = new GameObject("Air meter", typeof(RectTransform), typeof(CanvasGroup));
        meter.transform.SetParent(root.transform, false);
        var meterRect = (RectTransform)meter.transform;
        meterRect.anchorMin = meterRect.anchorMax = new Vector2(0f, 0f);
        meterRect.pivot = new Vector2(0f, 0f);
        meterRect.anchoredPosition = new Vector2(64f, 60f);
        meterRect.sizeDelta = new Vector2(340f, 46f);
        meterGroup = meter.GetComponent<CanvasGroup>();
        meterGroup.alpha = 0f;
        meterGroup.interactable = false;
        meterGroup.blocksRaycasts = false;
        var label = MakeText(meter.transform, "Label", 22, new Color(0.75f, 0.85f, 0.9f), k.Font);
        label.text = "AIR";
        label.alignment = TextAnchor.MiddleLeft;
        var back = UiImage(meter.transform, "Back", new Color(0.03f, 0.05f, 0.06f, 0.7f));
        var backRect = (RectTransform)back.transform;
        backRect.anchorMin = new Vector2(0f, 0.5f);
        backRect.anchorMax = new Vector2(1f, 0.5f);
        backRect.offsetMin = new Vector2(60f, -9f);
        backRect.offsetMax = new Vector2(0f, 9f);
        var fill = UiImage(back.transform, "Fill", new Color(0.62f, 0.86f, 0.95f, 1f));
        var fillRect = (RectTransform)fill.transform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(3f, 3f);
        fillRect.offsetMax = new Vector2(-3f, -3f);
        fill.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
        fill.fillAmount = 1f;
        meterFill = fill;

        var fade = UiImage(root.transform, "Fade", new Color(0f, 0f, 0f, 0f));
        var fadeRect = (RectTransform)fade.transform;
        fadeRect.anchorMin = Vector2.zero;
        fadeRect.anchorMax = Vector2.one;
        fadeRect.offsetMin = fadeRect.offsetMax = Vector2.zero;

        var centreHolder = new GameObject("Centre", typeof(RectTransform));
        centreHolder.transform.SetParent(root.transform, false);
        var centreRect = (RectTransform)centreHolder.transform;
        centreRect.anchorMin = centreRect.anchorMax = new Vector2(0.5f, 0.62f);
        centreRect.sizeDelta = new Vector2(1200f, 200f);
        var centre = MakeText(centreHolder.transform, "Centre text", 40, new Color(0.86f, 0.82f, 0.76f), k.Font);

        var hud = root.AddComponent<VentilationHud>();
        Link(hud, "hint", hint);
        Link(hud, "fade", fade);
        Link(hud, "centre", centre);
        return hud;
    }

    private static Image UiImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Text MakeText(Transform parent, string name, int size, Color color, Font font)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    // ======================================================================== kit
    private static Kit LoadKit()
    {
        if (!AssetDatabase.IsValidFolder(ArtFolder))
            AssetDatabase.CreateFolder("Assets/_Game/Art", "Sewer");
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var smokeSheet = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Art/KitchenVentilation/Vent smoke sheet.png");
        var softDot = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
        var k = new Kit
        {
            Concrete = Lit("Sewer wet concrete", new Color(0.21f, 0.23f, 0.22f), 0.55f),
            Slime = Lit("Sewer slimed concrete", new Color(0.11f, 0.14f, 0.12f), 0.72f),
            Floor = Mat("Kitchen/Wet quarry floor"),
            Rust = Lit("Sewer rust", new Color(0.27f, 0.14f, 0.075f), 0.28f),
            DarkSteel = Mat("Corridor/DarkMachineSteel"),
            Steel = Mat("Corridor/BrushedServiceSteel"),
            Iron = Mat("EnvironmentKit/Materials/Iron"),
            Grate = Mat("EnvironmentKit/Materials/GrateSteel"),
            Dark = Mat("EnvironmentKit/Materials/Dark"),
            Ochre = Mat("Corridor/SafetyOchre"),
            Canvas = Mat("Kitchen/Grey laundry canvas"),
            Linen = Lit("Sewer linen", new Color(0.62f, 0.62f, 0.58f), 0.1f),
            Black = Unlit("Sewer black", Color.black),
            ValveRed = Lit("Sewer valve red", new Color(0.62f, 0.06f, 0.035f), 0.45f),
            Lens = Emissive("Sewer floodlight lens", new Color(0.9f, 0.95f, 1f), new Color(0.85f, 0.95f, 1f) * 3.2f),
            RedLens = Emissive("Sewer red dome", new Color(0.4f, 0.04f, 0.03f), new Color(0.15f, 0.01f, 0.01f)),
            AmberLens = Emissive("Sewer amber bulb", new Color(1f, 0.7f, 0.3f), new Color(1f, 0.6f, 0.2f) * 2.4f),
            Indicator = Emissive("Sewer indicator", new Color(0.3f, 0.05f, 0.03f), new Color(1f, 0.1f, 0.05f) * 2f),
            SignPlate = Emissive("Sewer sign plate", new Color(0.78f, 0.62f, 0.12f), new Color(0.5f, 0.38f, 0.06f) * 0.55f),
            Text = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/KitchenVentilation/Vent world text.mat"),
            WaterVolume = ShaderMat("Sewer water volume", "Game Jam/Sewer Water Volume"),
            WaterSurface = ShaderMat("Sewer water surface", "Game Jam/Sewer Water Surface"),
            Beam = BeamMat("Sewer beam", new Color(0.8f, 0.9f, 0.97f, 0.55f), 0.75f, 0.6f),
            BeamSoft = BeamMat("Sewer beam haze", new Color(0.55f, 0.7f, 0.78f, 0.16f), 1f, 0.35f),
            Glow = ParticleMat("Sewer lens glow", "Legacy Shaders/Particles/Additive", softDot, new Color(0.75f, 0.85f, 0.95f, 0.85f)),
            Bubble = ParticleMat("Sewer bubble", "Legacy Shaders/Particles/Additive", BubbleTexture(), new Color(0.6f, 0.75f, 0.8f, 0.7f)),
            Dust = ParticleMat("Sewer motes", "Legacy Shaders/Particles/Additive", softDot, new Color(0.45f, 0.5f, 0.55f, 0.45f)),
            Splash = ParticleMat("Sewer splash", "Legacy Shaders/Particles/Alpha Blended", smokeSheet, new Color(0.7f, 0.78f, 0.8f, 0.6f)),
            Ripple = ParticleMat("Sewer ripple", "Legacy Shaders/Particles/Additive", RingTexture(), new Color(0.35f, 0.45f, 0.48f, 0.5f)),
            Drop = ParticleMat("Sewer drop", "Legacy Shaders/Particles/Alpha Blended", softDot, new Color(0.8f, 0.88f, 0.92f, 0.8f)),
            Smoke = ParticleMat("Sewer mist", "Legacy Shaders/Particles/Alpha Blended", smokeSheet, new Color(0.5f, 0.58f, 0.6f, 0.4f)),
            Font = font,
        };
        if (k.Text == null) throw new InvalidOperationException("Missing Vent world text material (run the ventilation builder once).");
        return k;
    }

    private static Material Mat(string path)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Art/{path}.mat");
        if (m == null) throw new InvalidOperationException($"Missing material Assets/_Game/Art/{path}.mat");
        return m;
    }

    private static Material Asset(string name, Shader shader)
    {
        string path = $"{ArtFolder}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else if (m.shader != shader)
            m.shader = shader;
        return m;
    }

    private static Material Lit(string name, Color albedo, float smoothness)
    {
        var m = Asset(name, Shader.Find("Standard"));
        m.SetColor("_Color", albedo);
        m.SetFloat("_Glossiness", smoothness);
        m.SetFloat("_Metallic", 0f);
        // No sky reflections down here: wet sheen comes from the lamps only.
        m.SetFloat("_GlossyReflections", 0f);
        m.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Unlit(string name, Color color)
    {
        var m = Asset(name, Shader.Find("Unlit/Color"));
        m.SetColor("_Color", color);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Emissive(string name, Color albedo, Color emission)
    {
        var m = Asset(name, Shader.Find("Standard"));
        m.SetColor("_Color", albedo);
        m.SetFloat("_Glossiness", 0.4f);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetColor("_EmissionColor", emission);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material ShaderMat(string name, string shader)
    {
        var s = Shader.Find(shader) ?? throw new InvalidOperationException("Missing shader " + shader);
        var m = Asset(name, s);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material BeamMat(string name, Color color, float spread, float shafts)
    {
        var m = ShaderMat(name, "Game Jam/Sewer Beam");
        m.SetColor("_Color", color);
        m.SetFloat("_Spread", spread);
        m.SetFloat("_Shafts", shafts);
        return m;
    }

    private static Material ParticleMat(string name, string shader, Texture texture, Color tint)
    {
        var m = Asset(name, Shader.Find(shader) ?? Shader.Find("Particles/Standard Unlit"));
        m.mainTexture = texture;
        if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", tint);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Texture2D RingTexture() => Generated("Sewer ripple ring.png", 128, (u, v) =>
    {
        float r = Mathf.Sqrt(u * u + v * v);
        float ring = Mathf.Exp(-Mathf.Pow((r - 0.78f) / 0.07f, 2f)) + 0.35f * Mathf.Exp(-Mathf.Pow((r - 0.6f) / 0.05f, 2f));
        return Mathf.Clamp01(ring) * (1f - Mathf.SmoothStep(0.92f, 1f, r));
    });

    private static Texture2D BubbleTexture() => Generated("Sewer bubble.png", 64, (u, v) =>
    {
        float r = Mathf.Sqrt(u * u + v * v);
        float rim = Mathf.Exp(-Mathf.Pow((r - 0.72f) / 0.12f, 2f));
        float spec = Mathf.Exp(-((u + 0.3f) * (u + 0.3f) + (v - 0.32f) * (v - 0.32f)) / 0.02f);
        return Mathf.Clamp01(rim * 0.85f + spec + 0.08f) * (1f - Mathf.SmoothStep(0.88f, 1f, r));
    });

    private static Texture2D Generated(string file, int size, Func<float, float, float> alpha)
    {
        string path = $"{ArtFolder}/{file}";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
            byte a = (byte)(Mathf.Clamp01(alpha(u, v)) * 255f);
            pixels[y * size + x] = new Color32(255, 255, 255, a);
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        texture.SetPixels32(pixels);
        texture.Apply();
        System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ======================================================================== helpers
    private static int EnsureLayer(string name)
    {
        int existing = LayerMask.NameToLayer(name);
        if (existing >= 0) return existing;
        var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tags.FindProperty("layers");
        for (int i = 8; i < layers.arraySize; i++)
        {
            var p = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(p.stringValue))
            {
                p.stringValue = name;
                tags.ApplyModifiedPropertiesWithoutUndo();
                return i;
            }
        }
        throw new InvalidOperationException("No free layer for " + name);
    }

    private static void SetLayer(Transform root, int layer)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = layer;
    }

    private static IEnumerable<Transform> SceneObjects() =>
        Resources.FindObjectsOfTypeAll<Transform>().Where(t => t.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(t));

    private static void Sign(Transform root, string text, Vector3 at, float width, Kit k)
    {
        var g = Group("Sign " + text, root, at);
        Box(g, "Plate", Vector3.zero, new Vector3(width, 0.32f, 0.03f), k.SignPlate, false, true);
        Box(g, "Border", new Vector3(0f, 0f, 0.005f), new Vector3(width + 0.06f, 0.38f, 0.02f), k.Dark, false, true);
        var label = Label(g, text, at + Vector3.back * 0.025f, 0.028f, k, new Color(0.08f, 0.07f, 0.05f));
        label.fontStyle = FontStyle.Bold;
    }

    private static void Chevron(Transform root, Vector3 at, Vector3 dir, Material m)
    {
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        var g = Group("Flow arrow", root, at);
        g.rotation = Quaternion.Euler(0f, 0f, angle);
        foreach (float s in new[] { 1f, -1f })
        {
            var bar = Box(g, "Stroke", new Vector3(-0.07f, s * 0.07f, 0f), new Vector3(0.24f, 0.05f, 0.015f), m, false, true);
            bar.transform.localRotation = Quaternion.Euler(0f, 0f, -s * 45f);
        }
    }

    private static TextMesh Label(Transform parent, string text, Vector3 at, float size, Kit k, Color color)
    {
        var go = new GameObject("Label " + text);
        go.transform.position = at;
        if (parent != null) go.transform.SetParent(parent, true);
        var label = go.AddComponent<TextMesh>();
        label.text = text;
        label.font = k.Font;
        label.fontSize = 64;
        label.characterSize = size;
        label.anchor = TextAnchor.MiddleCenter;
        label.color = color;
        go.GetComponent<MeshRenderer>().sharedMaterial = k.Text;
        return label;
    }

    private static AudioSource Source(Transform parent, string name, bool loop, float volume)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var s = go.AddComponent<AudioSource>();
        s.loop = loop;
        s.volume = volume;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        return s;
    }

    private static Transform Group(string name, Transform parent, Vector3 position = default)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = parent != null ? parent.TransformPoint(position) : position;
        return go.transform;
    }

    private static Transform Primitive(PrimitiveType type, Transform parent, string name, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go.transform;
    }

    private static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material m, bool solid, bool local = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
        if (local)
        {
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
        }
        else
        {
            go.transform.position = center;
            go.transform.localScale = size;
            if (parent != null) go.transform.SetParent(parent, true);
        }
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        if (!solid && Mathf.Min(size.x, Mathf.Min(size.y, size.z)) < 0.1f)
            r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    private static void Pipe(Transform parent, string name, Vector3 from, Vector3 to, float radius, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        Vector3 d = to - from;
        go.transform.position = (from + to) * 0.5f;
        go.transform.rotation = d.sqrMagnitude > 0f ? Quaternion.FromToRotation(Vector3.up, d.normalized) : Quaternion.identity;
        go.transform.localScale = new Vector3(radius * 2f, d.magnitude * 0.5f, radius * 2f);
        if (parent != null) go.transform.SetParent(parent, true);
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        if (radius < 0.06f) r.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static Light Point(Transform parent, string name, Vector3 at, Color color, float intensity, float range)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.transform.SetParent(parent, false);
        light.transform.localPosition = at;
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        return light;
    }

    private static void Link(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field) ?? throw new InvalidOperationException($"{target.GetType().Name}.{field} not found");
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void LinkArray(Object target, string field, Object[] values)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field) ?? throw new InvalidOperationException($"{target.GetType().Name}.{field} not found");
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Set(Object target, string field, float value) => Edit(target, field, p => p.floatValue = value);
    private static void Set(Object target, string field, bool value) => Edit(target, field, p => p.boolValue = value);
    private static void SetVector2(Object target, string field, Vector2 value) => Edit(target, field, p => p.vector2Value = value);

    private static void Edit(Object target, string field, Action<SerializedProperty> apply)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field) ?? throw new InvalidOperationException($"{target.GetType().Name}.{field} not found");
        apply(p);
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
