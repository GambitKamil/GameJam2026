using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Art pass on the Kitchen scene (kitchen x 0-13, laundry x 29-42). Everything it adds lives under
// one root, "Atmosphere pass", and has no colliders, so the route, the freezer puzzle, the power cut
// and the cook's chase are untouched. Safe to run again: the root is rebuilt each time.
//   Laundry: running washers (drum + clothes, shake, LEDs, motor), a tumble dryer, two washing lines,
//            carts, shelving, detergent, mop and drip, puddles, vapour, cold tube lights, signs, sound.
//   Kitchen: gas flames under the pots, a frying pan with smoke, pot rack, wall shelf, sacks and
//            crates, warm flickering burner light, boiling / sizzle / clink / vent sound.
public static class KitchenAtmospherePass
{
    private const string KitchenScene = "Assets/_Game/Scenes/Levels/Kitchen.unity";
    private const string ArtFolder = "Assets/_Game/Art/KitchenAtmosphere";
    private const string RootName = "Atmosphere pass";

    private sealed class Kit
    {
        public Material Orange, Grey, OffWhite, Blue, Rag, Cardboard, Label, Flame, Tube, Wet,
            Steel, DarkSteel, Iron, Enamel, Canvas, Pine, GreenLed, AmberLed, Smoke, Text, Food;
        public Font Font;
    }

    [MenuItem("Game Jam/Kitchen atmosphere pass")]
    public static void RunFromMenu() => Debug.Log(Run());

    public static string Run()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play Mode first.");
        var scene = EditorSceneManager.OpenScene(KitchenScene, OpenSceneMode.Single);
        var k = LoadKit();

        var old = GameObject.Find(RootName);
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject(RootName).transform;

        var laundry = Group("Laundry life", root);
        Washers(laundry, k);
        Dryer(laundry, k, new Vector3(30.8f, 0f, 2.25f));
        WashingLine(laundry, k, "Washing line - back", new Vector3(31.2f, 2.55f, 1.0f), new Vector3(40.6f, 2.55f, 1.0f), 0.14f, true,
            // Sheets hang clear of the washer portholes (x 34.0 and 36.2); small things over the machines.
            new (float, string, Material)[] {
                (0.06f, "shirt", k.Orange), (0.135f, "sheet", k.OffWhite), (0.28f, "towel", k.Blue), (0.33f, "shirt", k.Grey),
                (0.415f, "pants", k.Orange), (0.5f, "socks", k.Grey), (0.535f, "towel", k.OffWhite), (0.6f, "shirt", k.Orange),
                (0.715f, "sheet", k.Grey), (0.82f, "pants", k.Grey), (0.9f, "rag", k.Rag), (0.95f, "towel", k.Blue) });
        WashingLine(laundry, k, "Washing line - front", new Vector3(32.8f, 2.95f, -1.45f), new Vector3(38.8f, 2.95f, -1.45f), 0.12f, false,
            new (float, string, Material)[] {
                (0.13f, "sheet", k.Grey), (0.38f, "shirt", k.Orange), (0.62f, "towel", k.OffWhite), (0.84f, "pants", k.Grey) });
        LaundryDressing(laundry, k);
        LaundryLight(laundry, k);
        FrontFill(laundry);
        LaundrySound(laundry);

        var kitchen = Group("Kitchen life", root);
        Stove(kitchen, k);
        KitchenDressing(kitchen, k);
        KitchenSound(kitchen);
        KitchenWarmth(kitchen);

        // Washers are driven by WasherRunner now (speed in the Inspector); keep the old spinner off.
        foreach (var drums in Object.FindObjectsByType<LaundryDrums>(FindObjectsSortMode.None))
            drums.enabled = false;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "Kitchen atmosphere pass applied.";
    }

    // =================================================================== laundry
    private static void Washers(Transform root, Kit k)
    {
        var washers = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
            .Where(t => t.name == "Industrial washer" && t.parent != null && t.parent.name == "Laundry hall")
            .OrderBy(t => t.position.x).ToArray();
        int index = 0;
        foreach (var washer in washers)
        {
            var drum = washer.Find("Linen tumbling inside drum");
            var indicator = washer.Find("Small operational indicator");
            var body = washer.Find("Washer body");
            // Extra garments tumbling with the linen.
            if (drum != null)
            {
                Material[] colours = { k.Orange, k.Grey, k.Blue, k.OffWhite };
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f + index;
                    var piece = Primitive(PrimitiveType.Sphere, null, "Garment in drum", colours[(i + index) % colours.Length]);
                    piece.position = drum.position + new Vector3(Mathf.Cos(a) * 0.17f, Mathf.Sin(a) * 0.17f, -0.015f);
                    piece.rotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
                    piece.localScale = new Vector3(0.26f, 0.13f, 0.05f);
                    piece.SetParent(drum, true);
                    piece.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            Vector3 ledAt = indicator != null ? indicator.position : washer.position + new Vector3(0.5f, 1.8f, -0.57f);
            var run = Primitive(PrimitiveType.Cube, washer, "Running LED", k.GreenLed);
            run.position = ledAt + new Vector3(0f, 0f, -0.025f);
            run.localScale = Inverse(washer, new Vector3(0.035f, 0.035f, 0.01f));
            var spin = Primitive(PrimitiveType.Cube, washer, "Spin LED", k.AmberLed);
            spin.position = ledAt + new Vector3(-0.08f, 0f, -0.025f);
            spin.localScale = Inverse(washer, new Vector3(0.035f, 0.035f, 0.01f));

            var motor = Source(root, "Washer motor " + (index + 1), Clip("Kitchen/LaundryMotor"), true, 0.25f, 0.85f);
            motor.transform.position = washer.position + Vector3.up;

            var runner = washer.gameObject.GetComponent<WasherRunner>() ?? washer.gameObject.AddComponent<WasherRunner>();
            var so = new SerializedObject(runner);
            so.FindProperty("drum").objectReferenceValue = drum;
            so.FindProperty("cabinet").objectReferenceValue = washer;
            so.FindProperty("runningLed").objectReferenceValue = run.GetComponent<Renderer>();
            so.FindProperty("spinLed").objectReferenceValue = spin.GetComponent<Renderer>();
            so.FindProperty("motor").objectReferenceValue = motor;
            so.FindProperty("cycleOffset").floatValue = index * 0.43f;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Detergent box on top.
            if (body != null)
            {
                float top = body.GetComponent<Renderer>().bounds.max.y;
                Detergent(root, k, new Vector3(washer.position.x - 0.3f + index * 0.5f, top, washer.position.z + 0.1f), index * 17f);
            }
            index++;
        }
    }

    private static void Dryer(Transform root, Kit k, Vector3 at)
    {
        var dryer = Group("Tumble dryer", root, at);
        var cabinet = Group("Cabinet", dryer, at);
        Box(cabinet, "Dryer body", new Vector3(0f, 0.9f, 0f), new Vector3(1.05f, 1.8f, 0.95f), k.Enamel);
        Box(cabinet, "Dryer plinth", new Vector3(0f, 0.06f, 0f), new Vector3(1.08f, 0.12f, 0.98f), k.DarkSteel);
        Box(cabinet, "Control strip", new Vector3(0f, 1.66f, -0.49f), new Vector3(0.95f, 0.18f, 0.03f), k.DarkSteel);
        var rim = Cylinder(cabinet, "Porthole rim", new Vector3(0f, 1.02f, -0.48f), 0.36f, 0.04f, k.Steel);
        rim.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var back = Cylinder(cabinet, "Drum backing", new Vector3(0f, 1.02f, -0.44f), 0.31f, 0.01f, k.DarkSteel);
        back.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var drum = Group("Dryer drum", cabinet, at + new Vector3(0f, 1.02f, -0.455f));
        Material[] colours = { k.OffWhite, k.Orange, k.Grey, k.Blue, k.Rag };
        for (int i = 0; i < 5; i++)
        {
            float a = i * Mathf.PI * 2f / 5f;
            var piece = Primitive(PrimitiveType.Sphere, drum, "Tumbling cloth", colours[i]);
            piece.localPosition = new Vector3(Mathf.Cos(a) * 0.16f, Mathf.Sin(a) * 0.16f - 0.05f, 0f);
            piece.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg + 30f);
            piece.localScale = new Vector3(0.24f, 0.12f, 0.05f);
        }
        var led = Box(cabinet, "Dryer LED", new Vector3(0.36f, 1.66f, -0.51f), new Vector3(0.035f, 0.035f, 0.01f), k.GreenLed);
        var spinLed = Box(cabinet, "Heat LED", new Vector3(0.28f, 1.66f, -0.51f), new Vector3(0.035f, 0.035f, 0.01f), k.AmberLed);
        Pipe(dryer, "Exhaust duct", new Vector3(0.25f, 1.8f, 0.2f), new Vector3(0.25f, 3.8f, 0.2f), 0.09f, k.Steel, true);

        var motor = Source(root, "Dryer motor", Clip("Kitchen/LaundryMotor"), true, 0.18f, 0.85f);
        motor.transform.position = at + Vector3.up;
        var runner = dryer.gameObject.AddComponent<WasherRunner>();
        var so = new SerializedObject(runner);
        so.FindProperty("drum").objectReferenceValue = drum;
        so.FindProperty("cabinet").objectReferenceValue = cabinet;
        so.FindProperty("runningLed").objectReferenceValue = led.GetComponent<Renderer>();
        so.FindProperty("spinLed").objectReferenceValue = spinLed.GetComponent<Renderer>();
        so.FindProperty("motor").objectReferenceValue = motor;
        so.FindProperty("washSpeed").floatValue = 110f;
        so.FindProperty("spinSpeed").floatValue = 170f;
        so.FindProperty("cycleSeconds").floatValue = 22f;
        so.FindProperty("vibration").floatValue = 0.003f;
        so.ApplyModifiedPropertiesWithoutUndo();

        // Thump of the drum, and a puff of steam out of the exhaust now and then.
        var thump = Group("Dryer thump", root, at + Vector3.up);
        Zone(thump, VentilationAudio.Cue.Thump, 0f, true, VentilationAudio.Cue.Thump, new Vector2(1.5f, 4f), 0.35f, 0.75f);
        Steam(root, k, "Dryer exhaust steam", at + new Vector3(0.25f, 3.8f, 0.2f), Quaternion.Euler(-90f, 0f, 0f), 6, true);
    }

    private static void WashingLine(Transform root, Kit k, string name, Vector3 a, Vector3 b, float sag, bool posts,
        (float t, string kind, Material material)[] items)
    {
        var line = Group(name, root);
        Vector3 At(float t) => Vector3.Lerp(a, b, t) + Vector3.down * sag * 4f * t * (1f - t);
        const int segments = 14;
        for (int i = 0; i < segments; i++)
            Pipe(line, "Line", At(i / (float)segments), At((i + 1) / (float)segments), 0.008f, k.Rag);
        if (posts)
        {
            foreach (Vector3 end in new[] { a, b })
            {
                Pipe(line, "Line post", new Vector3(end.x, 0f, end.z), end + Vector3.up * 0.08f, 0.025f, k.Iron);
                Box(line, "Post foot", new Vector3(end.x, 0.02f, end.z), new Vector3(0.2f, 0.04f, 0.2f), k.Iron);
            }
        }
        else
        {
            foreach (Vector3 end in new[] { a, b })
                Pipe(line, "Ceiling wire", end, new Vector3(end.x, 3.92f, end.z), 0.006f, k.Iron);
        }

        foreach (var (t, kind, material) in items)
        {
            Vector3 p = At(t);
            var item = Group(kind, line, p);
            item.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(-6f, 6f), 0f);
            switch (kind)
            {
                case "shirt": Shirt(item, material, k); break;
                case "pants": Pants(item, material, k); break;
                case "sheet": Sheet(item, material, k); break;
                case "towel": Towel(item, material, k); break;
                case "socks":
                    Box(item, "Sock", new Vector3(-0.05f, -0.12f, 0f), new Vector3(0.07f, 0.22f, 0.02f), material, true);
                    Box(item, "Sock", new Vector3(0.06f, -0.11f, 0f), new Vector3(0.07f, 0.2f, 0.02f), material, true);
                    break;
                default:
                    Box(item, "Rag", new Vector3(0f, -0.15f, 0f), new Vector3(0.24f, 0.3f, 0.015f), material, true).localRotation = Quaternion.Euler(0f, 0f, 8f);
                    break;
            }
            var sway = item.gameObject.AddComponent<ClothSway>();
            var so = new SerializedObject(sway);
            so.FindProperty("amplitude").floatValue = kind == "sheet" ? 3.5f : kind == "socks" || kind == "rag" ? 7f : 5f;
            so.FindProperty("speed").floatValue = UnityEngine.Random.Range(0.4f, 0.7f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach (Renderer r in line.GetComponentsInChildren<Renderer>())
            if (r.bounds.size.magnitude < 0.15f) r.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static void Pins(Transform item, Kit k, float half)
    {
        foreach (float x in new[] { -half, half })
            Box(item, "Peg", new Vector3(x, 0.01f, -0.012f), new Vector3(0.018f, 0.06f, 0.025f), k.Pine, true);
    }

    private static void Shirt(Transform item, Material m, Kit k)
    {
        Box(item, "Shirt body", new Vector3(0f, -0.34f, 0f), new Vector3(0.46f, 0.62f, 0.025f), m, true);
        Box(item, "Sleeve", new Vector3(-0.29f, -0.22f, 0f), new Vector3(0.15f, 0.38f, 0.022f), m, true).localRotation = Quaternion.Euler(0f, 0f, -14f);
        Box(item, "Sleeve", new Vector3(0.29f, -0.22f, 0f), new Vector3(0.15f, 0.38f, 0.022f), m, true).localRotation = Quaternion.Euler(0f, 0f, 14f);
        Box(item, "Collar", new Vector3(0f, -0.03f, -0.012f), new Vector3(0.16f, 0.05f, 0.03f), m, true);
        Box(item, "Number patch", new Vector3(0.1f, -0.25f, -0.014f), new Vector3(0.09f, 0.05f, 0.004f), k.OffWhite, true);
        Pins(item, k, 0.17f);
    }

    private static void Pants(Transform item, Material m, Kit k)
    {
        Box(item, "Waistband", new Vector3(0f, -0.04f, 0f), new Vector3(0.42f, 0.08f, 0.03f), m, true);
        Box(item, "Leg", new Vector3(-0.11f, -0.46f, 0f), new Vector3(0.19f, 0.82f, 0.025f), m, true).localRotation = Quaternion.Euler(0f, 0f, 3f);
        Box(item, "Leg", new Vector3(0.11f, -0.46f, 0f), new Vector3(0.19f, 0.82f, 0.025f), m, true).localRotation = Quaternion.Euler(0f, 0f, -3f);
        Pins(item, k, 0.18f);
    }

    private static void Sheet(Transform item, Material m, Kit k)
    {
        Box(item, "Sheet front", new Vector3(0f, -0.5f, -0.012f), new Vector3(1.0f, 1.0f, 0.012f), m, true);
        Box(item, "Sheet back", new Vector3(0.04f, -0.36f, 0.014f), new Vector3(1.0f, 0.72f, 0.012f), m, true);
        Box(item, "Sheet hem", new Vector3(0f, -0.99f, -0.014f), new Vector3(1.0f, 0.03f, 0.014f), k.Rag, true);
        Pins(item, k, 0.42f);
    }

    private static void Towel(Transform item, Material m, Kit k)
    {
        Box(item, "Towel", new Vector3(0f, -0.35f, 0f), new Vector3(0.42f, 0.7f, 0.02f), m, true);
        Box(item, "Towel stripe", new Vector3(0f, -0.56f, -0.012f), new Vector3(0.42f, 0.05f, 0.004f), k.OffWhite, true);
        Pins(item, k, 0.16f);
    }

    private static void Detergent(Transform root, Kit k, Vector3 at, float yaw)
    {
        var box = Group("Detergent box", root, at);
        box.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Box(box, "Carton", new Vector3(0f, 0.17f, 0f), new Vector3(0.26f, 0.34f, 0.16f), k.Cardboard, true);
        Box(box, "Carton label", new Vector3(0f, 0.18f, -0.082f), new Vector3(0.2f, 0.14f, 0.004f), k.Label, true);
        Box(box, "Scoop", new Vector3(0.05f, 0.35f, 0f), new Vector3(0.08f, 0.03f, 0.08f), k.OffWhite, true);
    }

    private static void LaundryDressing(Transform root, Kit k)
    {
        // Canvas bin cart full of linen.
        var cart = Group("Linen cart", root, new Vector3(32.75f, 0f, 1.25f));
        Box(cart, "Cart frame", new Vector3(0f, 0.55f, 0f), new Vector3(0.9f, 0.04f, 0.6f), k.Iron, true);
        foreach (float x in new[] { -0.42f, 0.42f })
        foreach (float z in new[] { -0.27f, 0.27f })
        {
            Pipe(cart, "Cart upright", new Vector3(x, 0.12f, z), new Vector3(x, 0.95f, z), 0.015f, k.Iron, true);
            var wheel = Cylinder(cart, "Caster", new Vector3(x, 0.06f, z), 0.05f, 0.02f, k.DarkSteel);
            wheel.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
        Box(cart, "Canvas bag", new Vector3(0f, 0.75f, 0f), new Vector3(0.86f, 0.42f, 0.56f), k.Canvas, true);
        for (int i = 0; i < 5; i++)
        {
            var heap = Primitive(PrimitiveType.Sphere, cart, "Linen heap", i % 2 == 0 ? k.OffWhite : k.Grey);
            heap.localPosition = new Vector3(-0.3f + i * 0.15f, 0.98f, (i % 2 - 0.5f) * 0.2f);
            heap.localScale = new Vector3(0.32f, 0.14f, 0.28f);
        }

        // Steel shelving with detergent, bottles and folded stacks.
        var shelf = Group("Laundry shelving", root, new Vector3(41.15f, 0f, 2.75f));
        foreach (float x in new[] { -0.6f, 0.6f })
        foreach (float z in new[] { -0.22f, 0.22f })
            Box(shelf, "Shelf upright", new Vector3(x, 1.1f, z), new Vector3(0.035f, 2.2f, 0.035f), k.Iron, true);
        for (int level = 0; level < 4; level++)
        {
            float y = 0.15f + level * 0.6f;
            Box(shelf, "Shelf deck", new Vector3(0f, y, 0f), new Vector3(1.24f, 0.03f, 0.48f), k.Steel, true);
            for (int i = 0; i < 3; i++)
            {
                float x = -0.4f + i * 0.4f + (level % 2) * 0.08f;
                switch ((level + i) % 3)
                {
                    case 0:
                        Box(shelf, "Detergent carton", new Vector3(x, y + 0.17f, -0.02f), new Vector3(0.26f, 0.32f, 0.18f), k.Cardboard, true);
                        Box(shelf, "Carton label", new Vector3(x, y + 0.18f, -0.112f), new Vector3(0.2f, 0.12f, 0.004f), k.Label, true);
                        break;
                    case 1:
                        for (int f = 0; f < 4; f++)
                            Box(shelf, "Folded linen", new Vector3(x, y + 0.04f + f * 0.055f, 0f), new Vector3(0.3f, 0.05f, 0.3f), f % 2 == 0 ? k.OffWhite : k.Grey, true);
                        break;
                    default:
                        var bottle = Cylinder(shelf, "Bleach bottle", new Vector3(x, y + 0.15f, 0f), 0.07f, 0.13f, k.Enamel);
                        Cylinder(shelf, "Bottle cap", new Vector3(x, y + 0.3f, 0f), 0.025f, 0.02f, k.Label);
                        break;
                }
            }
        }

        // Mop and bucket under a leaking overhead pipe, with the drip landing in it.
        var bucket = Cylinder(root, "Mop bucket", new Vector3(37.45f, 0.18f, 1.05f), 0.18f, 0.18f, k.Enamel);
        Cylinder(root, "Bucket water", new Vector3(37.45f, 0.33f, 1.05f), 0.16f, 0.005f, k.Wet);
        var mop = Pipe(root, "Mop handle", new Vector3(37.5f, 0.3f, 1.05f), new Vector3(37.2f, 1.6f, 1.25f), 0.014f, k.Pine);
        Pipe(root, "Leaking pipe", new Vector3(36.6f, 3.55f, 1.05f), new Vector3(38.4f, 3.55f, 1.05f), 0.06f, k.Iron);
        Drips(root, k, new Vector3(37.45f, 3.5f, 1.05f));

        // Crates by the loading portal.
        Box(root, "Laundry crate", new Vector3(40.2f, 0.25f, 1.55f), new Vector3(0.6f, 0.5f, 0.5f), k.Pine, true);
        Box(root, "Laundry crate", new Vector3(40.25f, 0.71f, 1.55f), new Vector3(0.52f, 0.42f, 0.45f), k.Pine, true).localRotation = Quaternion.Euler(0f, 9f, 0f);
        // A shirt dropped on the floor and a basket on its side.
        Box(root, "Dropped shirt", new Vector3(31.75f, 0.015f, 1.35f), new Vector3(0.45f, 0.02f, 0.35f), k.Orange, true).localRotation = Quaternion.Euler(0f, 24f, 0f);
        Box(root, "Basket", new Vector3(39.6f, 0.2f, 0.95f), new Vector3(0.5f, 0.32f, 0.36f), k.Canvas, true).localRotation = Quaternion.Euler(0f, -12f, 72f);

        // Hooks with laundry bags and aprons over the packing table.
        Pipe(root, "Hook rail", new Vector3(38.4f, 2.3f, 3.02f), new Vector3(40.2f, 2.3f, 3.02f), 0.02f, k.Iron);
        for (int i = 0; i < 4; i++)
        {
            var bag = Group("Hanging bag", root, new Vector3(38.6f + i * 0.45f, 2.28f, 2.96f));
            Box(bag, "Bag", new Vector3(0f, -0.3f, 0f), new Vector3(0.28f, 0.55f, 0.12f), i % 2 == 0 ? k.Canvas : k.Grey, true);
            var sway = bag.gameObject.AddComponent<ClothSway>();
            var so = new SerializedObject(sway);
            so.FindProperty("amplitude").floatValue = 1.5f;
            so.FindProperty("nudge").floatValue = 0f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Ceiling duct with grilles.
        Box(root, "Laundry duct", new Vector3(36.2f, 3.55f, 2.45f), new Vector3(13.2f, 0.42f, 0.5f), k.Steel, true);
        foreach (float x in new[] { 31.4f, 35.1f, 39.0f })
            Box(root, "Duct grille", new Vector3(x, 3.33f, 2.45f), new Vector3(0.6f, 0.02f, 0.42f), k.DarkSteel, true);

        // Wet floor that catches the lamp light.
        foreach (var (x, z, sx, sz) in new[] { (31.5f, 0.55f, 1.2f, 0.6f), (33.2f, 0.35f, 1.4f, 0.8f), (36.6f, 0.85f, 0.9f, 0.6f), (40.9f, 0.2f, 1f, 0.5f) })
        {
            var puddle = Primitive(PrimitiveType.Quad, root, "Wet floor", k.Wet);
            puddle.position = new Vector3(x, 0.006f, z);
            puddle.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(-15f, 15f), 0f);
            puddle.localScale = new Vector3(sx, sz, 1f);
            puddle.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // Low humid vapour drifting across the laundry floor.
        Vapour(root, k);

        // Old stencilled signs.
        Label(root, k, "LAUNDRY  2", new Vector3(30.7f, 3.05f, 3.04f), 0.05f, 0.32f);
        Label(root, k, "WASH 60° / SPIN", new Vector3(35.1f, 2.45f, 3.04f), 0.03f, 0.28f);
        Label(root, k, "KEEP SHUTTER CLEAR", new Vector3(29.9f, 2.62f, 2.2f), 0.022f, 0.26f);
        Label(root, k, "NO SMOKING", new Vector3(41.15f, 2.55f, 3.04f), 0.025f, 0.26f);
    }

    private static void LaundryLight(Transform root, Kit k)
    {
        // Cold fluorescent tubes: technical light, one of them tired.
        foreach (var (x, tired) in new[] { (32.4f, true), (40.4f, false) })
        {
            var fixture = Group("Fluorescent fixture", root, new Vector3(x, 3.6f, 0.7f));
            Pipe(fixture, "Hanging chain", new Vector3(-0.4f, 0f, 0f), new Vector3(-0.4f, 0.3f, 0f), 0.008f, k.Iron, true);
            Pipe(fixture, "Hanging chain", new Vector3(0.4f, 0f, 0f), new Vector3(0.4f, 0.3f, 0f), 0.008f, k.Iron, true);
            Box(fixture, "Tube housing", new Vector3(0f, 0.02f, 0f), new Vector3(1.2f, 0.06f, 0.18f), k.DarkSteel, true);
            var tube = Pipe(fixture, "Tube", new Vector3(-0.55f, -0.03f, 0f), new Vector3(0.55f, -0.03f, 0f), 0.022f, k.Tube, true);
            var light = new GameObject("Tube light").AddComponent<Light>();
            light.transform.SetParent(fixture, false);
            light.transform.localPosition = new Vector3(0f, -0.06f, 0f);
            light.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            light.type = LightType.Spot;
            light.color = new Color(0.72f, 0.82f, 0.92f);
            light.intensity = 1.5f;
            light.range = 5.5f;
            light.spotAngle = 95f;
            light.innerSpotAngle = 40f;
            light.shadows = tired ? LightShadows.Soft : LightShadows.None;
            var flicker = fixture.gameObject.AddComponent<LightFlicker>();
            var so = new SerializedObject(flicker);
            so.FindProperty("target").objectReferenceValue = light;
            so.FindProperty("kind").enumValueIndex = (int)LightFlicker.Kind.TiredTube;
            so.FindProperty("flicker").floatValue = tired ? 0.8f : 0.25f;
            so.FindProperty("glowColor").colorValue = new Color(0.75f, 0.85f, 1f);
            so.FindProperty("glowStrength").floatValue = 1.6f;
            var glows = so.FindProperty("glows");
            glows.arraySize = 1;
            glows.GetArrayElementAtIndex(0).objectReferenceValue = tube.GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // Soft cold fill on the camera side so the front washing line reads against the dark.
    private static void FrontFill(Transform root)
    {
        var light = new GameObject("Front laundry fill").AddComponent<Light>();
        light.transform.SetParent(root, false);
        light.transform.position = new Vector3(35.8f, 2.7f, -2.4f);
        light.type = LightType.Point;
        light.color = new Color(0.62f, 0.72f, 0.85f);
        light.intensity = 0.7f;
        light.range = 4.2f;
        light.shadows = LightShadows.None;
    }

    private static void LaundrySound(Transform root)
    {
        var vent = Group("Laundry vent hum", root, new Vector3(36.2f, 3.5f, 2.4f));
        Zone(vent, VentilationAudio.Cue.VentDrone, 0.05f, false, VentilationAudio.Cue.Drip, Vector2.one, 0f, 0.6f).SetHeroRange(8f, 13f);
        var drip = Group("Laundry drips", root, new Vector3(37.45f, 0.5f, 1.05f));
        Zone(drip, VentilationAudio.Cue.SteamLoop, 0f, true, VentilationAudio.Cue.Drip, new Vector2(1.2f, 3.5f), 0.4f, 0.85f);
    }

    private static void Drips(Transform root, Kit k, Vector3 at)
    {
        var ps = new GameObject("Water drips").AddComponent<ParticleSystem>();
        ps.transform.SetParent(root, false);
        ps.transform.position = at;
        ps.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        var main = ps.main;
        main.startLifetime = 0.85f;
        main.startSpeed = 0.2f;
        main.startSize = 0.025f;
        main.startColor = new Color(0.7f, 0.78f, 0.85f, 0.7f);
        main.gravityModifier = 1f;
        main.maxParticles = 10;
        var emission = ps.emission;
        emission.rateOverTime = 0.8f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.01f;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.04f;
        renderer.lengthScale = 1.2f;
        renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static void Vapour(Transform root, Kit k)
    {
        var ps = new GameObject("Humid floor vapour").AddComponent<ParticleSystem>();
        ps.transform.SetParent(root, false);
        ps.transform.position = new Vector3(35.8f, 0.35f, 1.3f);
        var main = ps.main;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.6f, 0.66f, 0.72f, 0.07f);
        main.maxParticles = 14;
        var emission = ps.emission;
        emission.rateOverTime = 1.1f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(9f, 0.3f, 1.6f);
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = k.Smoke;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        SmokeSheet(ps);
    }

    // =================================================================== kitchen
    private static void Stove(Transform root, Kit k)
    {
        var range = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Steam range");
        var top = range != null ? range.Find("Dark range top") : null;
        if (top == null) return;
        Bounds b = top.GetComponent<Renderer>().bounds;
        float y = b.max.y + 0.004f;
        var pots = range.Cast<Transform>().Where(t => t.name == "Stock pot").OrderBy(t => t.position.x).ToList();

        var flames = new List<Renderer>();
        foreach (var pot in pots)
            flames.Add(Burner(root, k, new Vector3(pot.position.x, y, pot.position.z)));
        // Frying pan on the last burner, smoking and sizzling.
        Vector3 panAt = new Vector3(b.max.x - 0.3f, y, b.center.z - 0.18f);
        var panFlame = Burner(root, k, panAt);
        var pan = Group("Frying pan", root, panAt + Vector3.up * 0.03f);
        Cylinder(pan, "Pan base", Vector3.zero, 0.17f, 0.02f, k.DarkSteel);
        Cylinder(pan, "Pan wall", new Vector3(0f, 0.025f, 0f), 0.18f, 0.012f, k.Iron);
        Box(pan, "Pan handle", new Vector3(0.3f, 0.03f, -0.06f), new Vector3(0.26f, 0.025f, 0.035f), k.Iron, true).localRotation = Quaternion.Euler(0f, 20f, 0f);
        for (int i = 0; i < 5; i++)
        {
            var food = Primitive(PrimitiveType.Sphere, pan, "Frying potato", k.Food);
            food.localPosition = new Vector3(Mathf.Cos(i * 1.3f) * 0.09f, 0.035f, Mathf.Sin(i * 1.3f) * 0.08f);
            food.localScale = new Vector3(0.07f, 0.04f, 0.06f);
        }
        Steam(root, k, "Pan smoke", panAt + Vector3.up * 0.08f, Quaternion.Euler(-90f, 0f, 0f), 0, false);

        // Warm restless burner light under the pots and under the pan.
        BurnerLight(root, new Vector3((pots.Count > 0 ? pots.Average(p => p.position.x) : b.center.x), y + 0.12f, b.center.z - 0.45f), flames.ToArray(), 1.0f);
        BurnerLight(root, panAt + new Vector3(0f, 0.12f, -0.35f), new[] { panFlame }, 0.7f);

        Label(root, k, "HOT", new Vector3(b.center.x, 2.0f, 3.1f), 0.03f, 0.3f);
    }

    private static Renderer Burner(Transform root, Kit k, Vector3 at)
    {
        var ring = Cylinder(root, "Gas flame ring", at, 0.2f, 0.004f, k.Flame);
        ring.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        Cylinder(root, "Burner cap", at + Vector3.up * 0.004f, 0.12f, 0.006f, k.DarkSteel);
        return ring.GetComponent<Renderer>();
    }

    private static void BurnerLight(Transform root, Vector3 at, Renderer[] flames, float brightness)
    {
        var light = new GameObject("Burner glow").AddComponent<Light>();
        light.transform.SetParent(root, false);
        light.transform.position = at;
        light.type = LightType.Point;
        light.color = new Color(1f, 0.52f, 0.2f);
        light.intensity = 1.1f;
        light.range = 2.2f;
        light.shadows = LightShadows.None;
        var flicker = light.gameObject.AddComponent<LightFlicker>();
        var so = new SerializedObject(flicker);
        so.FindProperty("target").objectReferenceValue = light;
        so.FindProperty("brightness").floatValue = brightness;
        so.FindProperty("flicker").floatValue = 0.35f;
        var glows = so.FindProperty("glows");
        glows.arraySize = flames.Length;
        for (int i = 0; i < flames.Length; i++) glows.GetArrayElementAtIndex(i).objectReferenceValue = flames[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void KitchenDressing(Transform root, Kit k)
    {
        // Pot rack over the prep table.
        var rack = Group("Pot rack", root, new Vector3(2.5f, 2.55f, 1.6f));
        Pipe(rack, "Rack bar", new Vector3(-0.9f, 0f, 0f), new Vector3(0.9f, 0f, 0f), 0.02f, k.Iron, true);
        foreach (float x in new[] { -0.85f, 0.85f })
            Pipe(rack, "Rack chain", new Vector3(x, 0f, 0f), new Vector3(x, 1.38f, 0f), 0.006f, k.Iron, true);
        for (int i = 0; i < 4; i++)
        {
            var hook = Group("Hanging pan", rack, rack.TransformPoint(new Vector3(-0.6f + i * 0.4f, 0f, 0f)));
            Pipe(hook, "Hook", Vector3.zero, new Vector3(0f, -0.08f, 0f), 0.006f, k.Iron, true);
            if (i % 2 == 0)
            {
                var face = Cylinder(hook, "Pan face", new Vector3(0f, -0.3f, 0f), 0.15f + i * 0.01f, 0.015f, k.DarkSteel);
                face.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Box(hook, "Pan handle", new Vector3(0f, -0.1f, 0f), new Vector3(0.03f, 0.18f, 0.02f), k.Iron, true);
            }
            else
            {
                Cylinder(hook, "Saucepan", new Vector3(0f, -0.25f, 0f), 0.1f, 0.09f, k.Steel);
                Box(hook, "Saucepan handle", new Vector3(0f, -0.11f, 0f), new Vector3(0.025f, 0.12f, 0.02f), k.Iron, true);
            }
            var sway = hook.gameObject.AddComponent<ClothSway>();
            var so = new SerializedObject(sway);
            so.FindProperty("amplitude").floatValue = 1.2f;
            so.FindProperty("twist").floatValue = 3f;
            so.FindProperty("nudge").floatValue = 0f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Wall shelf over the prep table: tins, jars, containers.
        var shelf = Group("Provisions shelf", root, new Vector3(2.5f, 0f, 2.95f));
        foreach (float y in new[] { 1.72f, 2.18f })
        {
            Box(shelf, "Shelf board", new Vector3(0f, y, 0f), new Vector3(2.2f, 0.035f, 0.3f), k.Steel, true);
            for (int i = 0; i < 7; i++)
            {
                float x = -0.95f + i * 0.31f;
                if ((i + (int)(y * 10)) % 3 == 0)
                    Cylinder(shelf, "Tin", new Vector3(x, y + 0.08f, 0f), 0.06f, 0.07f, k.Iron);
                else if ((i + (int)(y * 10)) % 3 == 1)
                    Box(shelf, "Food container", new Vector3(x, y + 0.09f, 0f), new Vector3(0.22f, 0.16f, 0.2f), k.Enamel, true);
                else
                    Cylinder(shelf, "Jar", new Vector3(x, y + 0.1f, 0f), 0.055f, 0.09f, k.Food);
            }
        }
        foreach (float x in new[] { -0.9f, 0.9f })
            Box(shelf, "Shelf bracket", new Vector3(x, 1.95f, 0.05f), new Vector3(0.03f, 0.5f, 0.2f), k.Iron, true);

        // Sacks and crates by the cold-store door, out of the cook's way.
        foreach (var (x, z, s) in new[] { (12.05f, 2.8f, 1f), (12.5f, 2.72f, 0.9f), (12.27f, 2.9f, 0.85f) })
        {
            var sack = Primitive(PrimitiveType.Sphere, root, "Flour sack", k.Canvas);
            sack.position = new Vector3(x, 0.3f * s, z);
            sack.localScale = new Vector3(0.45f, 0.6f, 0.4f) * s;
        }
        Box(root, "Vegetable crate", new Vector3(11.55f, 0.2f, 2.8f), new Vector3(0.5f, 0.4f, 0.4f), k.Pine, false);
        for (int i = 0; i < 4; i++)
        {
            var veg = Primitive(PrimitiveType.Sphere, root, "Potato", k.Food);
            veg.position = new Vector3(11.44f + (i % 2) * 0.22f, 0.43f, 2.73f + (i / 2) * 0.14f);
            veg.localScale = new Vector3(0.1f, 0.08f, 0.09f);
        }
    }

    // Warm, yellowish kitchen; the freezer and laundry keep the cold palette (see ZoneAtmosphere).
    private static void KitchenWarmth(Transform root)
    {
        Color warm = new Color(1f, 0.79f, 0.54f);
        foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool entry = light.name == "Spot light" && light.transform.parent != null && light.transform.parent.name == "Entry work lamp";
            bool wash = light.name == "Wash station lamp";
            if (!entry && !wash) continue;
            light.enabled = true;
            light.color = warm;
            light.intensity = 1.7f;
        }
        foreach (float x in new[] { 2.2f, 9.8f })
        {
            var fill = new GameObject("Warm kitchen fill").AddComponent<Light>();
            fill.transform.SetParent(root, false);
            fill.transform.position = new Vector3(x, 2.5f, 1.0f);
            fill.type = LightType.Point;
            fill.color = new Color(1f, 0.74f, 0.45f);
            fill.intensity = 0.6f;
            fill.range = 4.8f;
            fill.shadows = LightShadows.None;
        }

        var zone = new GameObject("Zone atmosphere").AddComponent<ZoneAtmosphere>();
        zone.transform.SetParent(root.parent, false);
        var so = new SerializedObject(zone);
        so.FindProperty("player").objectReferenceValue = Object.FindFirstObjectByType<SideViewPlayer>()?.transform;
        so.FindProperty("backLight").objectReferenceValue = Object.FindObjectsByType<Light>(FindObjectsSortMode.None)
            .FirstOrDefault(l => l.type == LightType.Directional);
        so.FindProperty("grade").objectReferenceValue = Object.FindFirstObjectByType<KitchenGrade>();
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void KitchenSound(Transform root)
    {
        var range = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Steam range");
        Vector3 at = range != null ? range.position + Vector3.up : new Vector3(5.5f, 1f, 1.6f);
        // A quiet simmer only: the pan sizzle and the burner hiss were too harsh for the mood.
        // The camera (listener) is ~12 m out, so the simmer is mostly 2D: quiet everywhere in the kitchen.
        Zone(Group("Boiling pots", root, at), VentilationAudio.Cue.Boil, 0.22f, false, VentilationAudio.Cue.Clink, Vector2.one, 0f, 0.35f).SetHeroRange(7f, 12f);
        Zone(Group("Pans and utensils", root, new Vector3(7.7f, 1.8f, 2.8f)), VentilationAudio.Cue.SteamLoop, 0f, true, VentilationAudio.Cue.Clink, new Vector2(4f, 10f), 0.22f, 0.8f);
        Zone(Group("Extractor hum", root, at + new Vector3(0f, 2f, 0.4f)), VentilationAudio.Cue.VentDrone, 0.04f, false, VentilationAudio.Cue.Clink, Vector2.one, 0f, 0.7f).SetHeroRange(8f, 13f);
    }

    // =================================================================== shared pieces
    private static void Steam(Transform root, Kit k, string name, Vector3 at, Quaternion facing, int bursts, bool vent)
    {
        var ps = new GameObject(name).AddComponent<ParticleSystem>();
        ps.transform.SetParent(root, false);
        ps.transform.position = at;
        ps.transform.rotation = facing;
        var main = ps.main;
        main.prewarm = !vent;
        main.loop = true;
        main.playOnAwake = !vent;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = vent ? new Color(0.72f, 0.76f, 0.8f, 0.35f) : new Color(0.55f, 0.52f, 0.5f, 0.28f);
        main.gravityModifier = -0.03f;
        main.maxParticles = 30;
        var emission = ps.emission;
        emission.rateOverTime = vent ? 0f : 4f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 14f;
        shape.radius = 0.08f;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.4f));
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = k.Smoke;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        SmokeSheet(ps);
        if (vent)
        {
            var steamVent = ps.gameObject.AddComponent<SteamVent>();
            var so = new SerializedObject(steamVent);
            so.FindProperty("puff").objectReferenceValue = ps;
            so.FindProperty("particles").intValue = 10;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void SmokeSheet(ParticleSystem ps)
    {
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.numTilesX = 4;
        sheet.numTilesY = 4;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 15f);
    }

    private static AmbientAudioZone Zone(Transform at, VentilationAudio.Cue loopCue, float loopVolume, bool oneShots,
        VentilationAudio.Cue oneShotCue, Vector2 interval, float oneShotVolume, float spatial)
    {
        var zone = at.gameObject.AddComponent<AmbientAudioZone>();
        var loop = at.gameObject.AddComponent<AudioSource>();
        loop.playOnAwake = false;
        loop.spatialBlend = spatial;
        loop.rolloffMode = AudioRolloffMode.Linear;
        loop.minDistance = 1.5f;
        loop.maxDistance = 14f;
        AudioSource shots = null;
        if (oneShots)
        {
            var child = new GameObject("One shots");
            child.transform.SetParent(at, false);
            shots = child.AddComponent<AudioSource>();
            shots.playOnAwake = false;
            shots.spatialBlend = spatial;
            shots.rolloffMode = AudioRolloffMode.Linear;
            shots.minDistance = 1.5f;
            shots.maxDistance = 14f;
        }
        var so = new SerializedObject(zone);
        so.FindProperty("loop").objectReferenceValue = loopVolume > 0f ? loop : null;
        so.FindProperty("loopCue").enumValueIndex = (int)loopCue;
        so.FindProperty("loopVolume").floatValue = loopVolume;
        so.FindProperty("oneShots").objectReferenceValue = shots;
        so.FindProperty("oneShotCue").enumValueIndex = (int)oneShotCue;
        so.FindProperty("useOneShots").boolValue = oneShots;
        so.FindProperty("intervalSeconds").vector2Value = interval;
        so.FindProperty("oneShotVolume").floatValue = oneShotVolume;
        so.ApplyModifiedPropertiesWithoutUndo();
        if (loopVolume <= 0f) Object.DestroyImmediate(loop);
        return zone;
    }

    private static AudioSource Source(Transform root, string name, AudioClip clip, bool loop, float volume, float spatial)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        var s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = loop;
        s.volume = volume;
        s.playOnAwake = false;
        s.spatialBlend = spatial;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = 1.5f;
        s.maxDistance = 12f;
        return s;
    }

    private static void Label(Transform root, Kit k, string text, Vector3 at, float size, float alpha)
    {
        var go = new GameObject("Sign " + text);
        go.transform.SetParent(root, false);
        go.transform.position = at;
        var label = go.AddComponent<TextMesh>();
        label.text = text;
        label.font = k.Font;
        label.fontSize = 64;
        label.characterSize = size;
        label.anchor = TextAnchor.MiddleCenter;
        label.color = new Color(0.58f, 0.62f, 0.66f, alpha);
        go.GetComponent<MeshRenderer>().sharedMaterial = k.Text;
    }

    // world: WORLD position (not local). Children placed relative to a parent pass parent.TransformPoint(...).
    private static Transform Group(string name, Transform parent, Vector3 world = default)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.position = world;
        return t;
    }

    private static Transform Primitive(PrimitiveType type, Transform parent, string name, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        if (parent != null) go.transform.SetParent(parent, false);
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go.transform;
    }

    // local = true: position in parent space; otherwise world.
    private static Transform Box(Transform parent, string name, Vector3 at, Vector3 size, Material m, bool local = true)
    {
        var t = Primitive(PrimitiveType.Cube, parent, name, m);
        if (local) t.localPosition = at; else t.position = at;
        t.localScale = size;
        if (Mathf.Min(size.x, Mathf.Min(size.y, size.z)) < 0.05f && size.magnitude < 0.4f)
            t.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        return t;
    }

    private static Transform Cylinder(Transform parent, string name, Vector3 localAt, float radius, float halfHeight, Material m)
    {
        var t = Primitive(PrimitiveType.Cylinder, parent, name, m);
        t.localPosition = localAt;
        t.localScale = new Vector3(radius * 2f, halfHeight, radius * 2f);
        return t;
    }

    private static Transform Pipe(Transform parent, string name, Vector3 from, Vector3 to, float radius, Material m, bool local = false)
    {
        var t = Primitive(PrimitiveType.Cylinder, null, name, m);
        Vector3 a = local && parent != null ? parent.TransformPoint(from) : from;
        Vector3 b = local && parent != null ? parent.TransformPoint(to) : to;
        Vector3 d = b - a;
        t.position = (a + b) * 0.5f;
        t.rotation = d.sqrMagnitude > 0f ? Quaternion.FromToRotation(Vector3.up, d.normalized) : Quaternion.identity;
        t.localScale = new Vector3(radius * 2f, d.magnitude * 0.5f, radius * 2f);
        if (parent != null) t.SetParent(parent, true);
        if (radius < 0.03f) t.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        return t;
    }

    private static Vector3 Inverse(Transform parent, Vector3 worldSize)
    {
        Vector3 s = parent.lossyScale;
        return new Vector3(worldSize.x / s.x, worldSize.y / s.y, worldSize.z / s.z);
    }

    // =================================================================== materials
    private static Kit LoadKit()
    {
        if (!AssetDatabase.IsValidFolder(ArtFolder))
            AssetDatabase.CreateFolder("Assets/_Game/Art", "KitchenAtmosphere");
        return new Kit
        {
            Orange = Cloth("Faded prison orange", new Color(0.62f, 0.33f, 0.15f)),
            Grey = Cloth("Worn grey cotton", new Color(0.5f, 0.51f, 0.5f)),
            OffWhite = Cloth("Yellowed sheet", new Color(0.74f, 0.71f, 0.63f)),
            Blue = Cloth("Washed-out blue towel", new Color(0.34f, 0.42f, 0.48f)),
            Rag = Cloth("Dirty rag", new Color(0.4f, 0.35f, 0.28f)),
            Cardboard = Cloth("Damp cardboard", new Color(0.4f, 0.33f, 0.23f)),
            Label = Cloth("Faded detergent print", new Color(0.24f, 0.34f, 0.42f)),
            Food = Cloth("Cooked food", new Color(0.45f, 0.3f, 0.14f)),
            Flame = Glow("Gas flame", new Color(0.2f, 0.18f, 0.25f), new Color(1f, 0.45f, 0.15f) * 2.2f),
            Tube = Glow("Fluorescent tube", new Color(0.7f, 0.75f, 0.8f), new Color(0.75f, 0.85f, 1f) * 1.6f),
            Wet = Existing("Kitchen/Standing water"),
            Steel = Existing("Kitchen/Brushed kitchen steel"),
            DarkSteel = Existing("Corridor/DarkMachineSteel"),
            Iron = Existing("EnvironmentKit/Materials/Iron"),
            Enamel = Existing("Kitchen/Laundry enamel"),
            Canvas = Existing("Kitchen/Grey laundry canvas"),
            Pine = Existing("ServicePassage/Pine plank"),
            GreenLed = Existing("KitchenVentilation/Vent green lens"),
            AmberLed = Existing("KitchenVentilation/Vent amber lens"),
            Smoke = Existing("KitchenVentilation/Vent smoke"),
            Text = Existing("KitchenVentilation/Vent world text"),
            Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
        };
    }

    private static AudioClip Clip(string path)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/_Game/Audio/SFX/{path}.wav");
        if (clip == null) throw new InvalidOperationException($"Missing audio {path}");
        return clip;
    }

    private static Material Existing(string path)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Art/{path}.mat");
        if (m == null) throw new InvalidOperationException($"Missing material {path}");
        return m;
    }

    private static Material Cloth(string name, Color color)
    {
        string path = $"{ArtFolder}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_Color", color);
        m.SetFloat("_Glossiness", 0.08f);
        m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Glow(string name, Color color, Color emission)
    {
        var m = Cloth(name, color);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetColor("_EmissionColor", emission);
        EditorUtility.SetDirty(m);
        return m;
    }
}
