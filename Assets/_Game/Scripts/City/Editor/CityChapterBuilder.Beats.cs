using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace City.Building
{
    // The chapter after the patrol street (world X):
    //   77..100    the street check (truck stops, two guards, the scrap heap, the car)
    //   100..128   the apartment block: hall, stairs, flat with the TV, switch room, freight lift, roof hatch
    //   100..205   roofs: vista, gap, ladder, beam, low pipes, broken roof, ledge, collapsing walkway, ladder down
    //   205..253   the square: booth with the control panel, towers, cameras, the giant screen, the gate
    //   253..305   the chase; 305..348 the broken bridge; 348+ the far side and the end of the chapter
    public static partial class CityChapterBuilder
    {
        private static readonly float[] FloorYs = { 0f, 3.2f, 6.4f, 9.6f, 12.8f };
        private const float RoofY = 16f;
        private const float BlockX0 = 100f, BlockX1 = 128f, BlockZ0 = -2.2f, BlockZ1 = 4f;
        private const float ShaftX0 = 122.4f, ShaftX1 = 125.4f;
        private const string GuardPrefab = "Assets/_Game/Prefabs/Characters/CellGuard.prefab";

        private static StreetPatrol patrolRef;
        private static CityDetection detectionRef;
        private static PatrolTruck truckRef;
        private static SquareControl squareRef;
        private static CityChase chaseRef;
        private static readonly List<Searchlight> streetLookUp = new List<Searchlight>();

        private static void BuildBeats(PatrolTruck truck, StreetPatrol patrol, CityDetection detection, Transform level)
        {
            truckRef = truck; patrolRef = patrol; detectionRef = detection;
            streetLookUp.Clear();
            BuildStreetCheck(level);
            BuildApartment(level);
            BuildRoofs(level);
            BuildSquare(level);
            BuildChase(level);
            BuildBridge(level);
            BuildFarBeyond();
        }

        private static CellGuardController Guard(string name, Transform parent, float laneZ)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GuardPrefab);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, RoadY, laneZ);
            var g = go.GetComponent<CellGuardController>();
            SetFloat(g, "laneZ", laneZ);
            // The city police run with a motion-capture run (their own animator override: the guards in the
            // prison levels keep theirs).
            var model = go.GetComponentInChildren<Animator>(true);
            if (model != null) model.runtimeAnimatorController = PoliceAnimator();
            SetFloat(g, "runClipSpeed", PoliceRunSpeed);
            return g;
        }

        private const string PoliceAnimatorPath = "Assets/_Game/Art/City/Generated/CityPolice.overrideController";
        private const float PoliceRunSpeed = 3.28f;   // Mx_PoliceRun's ground speed, m/s at scale 1

        private static AnimatorOverrideController PoliceAnimator()
        {
            var o = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(PoliceAnimatorPath);
            if (o == null)
            {
                o = new AnimatorOverrideController(AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Game/Animations/Guard/Guard.controller"));
                AssetDatabase.CreateAsset(o, PoliceAnimatorPath);
            }
            AnimationClip run = null;
            foreach (Object a in AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art/Characters/Prisoner/Mixamo/Mixamo@Run.fbx"))
                if (a is AnimationClip c && c.name == "Mx_PoliceRun") run = c;
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            o.GetOverrides(pairs);
            for (int i = 0; i < pairs.Count; i++)
                if (pairs[i].Key.name == "Run_Loop")
                    pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, run);
            o.ApplyOverrides(pairs);
            EditorUtility.SetDirty(o);
            return o;
        }

        // ------------------------------------------------------------------ the street check

        private static void BuildStreetCheck(Transform level)
        {
            Transform s = Group("Street check");
            Car(s, "Check sedan", CarKind.Sedan, new Color(0.4f, 0.42f, 0.46f), new Vector3(84.8f, 0f, 1.45f), 4f, 120);
            StreetLamp(s, new Vector3(91f, 0f, 1.75f), false, false);
            foreach (float z in new[] { 2.6f, 4.7f, 6.8f, 8.9f, 11f })
            {
                var bk = Kit();
                CityProps.JerseyBarrier(bk, 2f, new Color(0.85f, 0.85f, 0.82f));
                Place("Road block", s, bk, new Vector3(99.3f, RoadY, z), 90f, key: "barrier");
            }

            // The scrap heap and the piece he throws.
            var k = Kit();
            var rng = new System.Random(5);
            k.Tint = Color.white;
            for (int i = 0; i < 9; i++)
            {
                Vector3 a = new Vector3((float)rng.NextDouble() * 0.9f - 0.45f, 0.05f + i * 0.02f, (float)rng.NextDouble() * 0.5f);
                k.Cylinder(a, a + new Vector3(0.5f + (float)rng.NextDouble() * 0.5f, 0.06f, (float)rng.NextDouble() * 0.3f - 0.15f), 0.03f + (float)rng.NextDouble() * 0.02f, 8, (int)Mat.Rust);
            }
            CityProps.Barrel(k, true);
            k.Tint = Color.white;
            k.Cylinder(new Vector3(0.6f, 0.05f, 0.3f), new Vector3(0.62f, 0.05f, 0.62f), 0.05f, 8, (int)Mat.Metal);
            GameObject heap = Place("Scrap heap", s, k, new Vector3(82.4f, 0f, 0.55f), isStatic: false);
            var pk = Kit();
            pk.Tint = Color.white;
            pk.Cylinder(new Vector3(-0.22f, 0f, 0f), new Vector3(0.22f, 0f, 0f), 0.028f, 8, (int)Mat.Rust);
            pk.Ring(new Vector3(0.22f, 0f, 0f), Vector3.right, 0.02f, 0.045f, 8, (int)Mat.Rust);
            GameObject piece = Place("Scrap piece", s, pk, new Vector3(0f, -50f, 0f), isStatic: false, castShadows: false);
            piece.SetActive(false);
            var thrower = heap.AddComponent<CityThrowable>();
            SetRef(thrower, "player", hero);
            SetRef(thrower, "pieceTemplate", piece);

            var gA = Guard("Street guard A", s, 3.3f);
            var gB = Guard("Street guard B", s, 3.5f);
            var check = level.gameObject.AddComponent<StreetCheck>();
            SetRef(check, "truck", truckRef);
            SetRef(check, "patrol", patrolRef);
            SetRef(check, "hero", hero);
            SetRef(check, "detection", detectionRef);
            SetRef(check, "guardA", gA);
            SetRef(check, "guardB", gB);
        }

        // ------------------------------------------------------------------ the apartment block

        private static void BuildApartment(Transform level)
        {
            Transform b = Group("Apartment block");
            var rng = new System.Random(88);
            // Street face (lifts away while he is inside).
            var spec = new BuildingSpec
            {
                Name = "Block face", Width = BlockX1 - BlockX0, Depth = BlockZ1 - BlockZ0, Floors = 4, GroundHeight = 3.2f, FloorHeight = 3.2f,
                Style = BuildingStyle.Panel, Seed = 140, Tint = new Color(0.8f, 0.79f, 0.76f), Balconies = true, Entrance = false, ShopFront = false,
                SidesAndTop = false, Lit = 0.02f, Broken = 0.25f, Boarded = 0.15f, Clean = 0.8f
            };
            var k = Kit();
            CityBuildings.Build(k, spec, new BuildingExtras());
            GameObject face = Place("Block face", b, k, new Vector3(BlockX0, 0f, BlockZ0 - 0.02f), castShadows: true);
            var cut = face.AddComponent<CutawayFacade>();
            cut.Configure(hero.transform, new Renderer[] { face.GetComponent<Renderer>() }, new Vector2(BlockX0, BlockX1), RoofY);

            Transform shell = Group("Shell", b);
            // Walls: west (with the entrance), east, back with windows.
            k = Kit();
            k.Tint = new Color(0.75f, 0.74f, 0.7f);
            k.BoxMinMax(new Vector3(BlockX0 - 0.3f, 2.5f, BlockZ0), new Vector3(BlockX0, RoofY + 0.9f, BlockZ1), (int)Mat.Concrete, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(BlockX0 - 0.3f, 0f, BlockZ0), new Vector3(BlockX0, 2.5f, -1.15f), (int)Mat.Concrete, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(BlockX0 - 0.3f, 0f, 1.15f), new Vector3(BlockX0, 2.5f, BlockZ1), (int)Mat.Concrete, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(BlockX1, 0f, BlockZ0), new Vector3(BlockX1 + 0.3f, RoofY, BlockZ1), (int)Mat.Concrete, MeshKit.Faces.All);
            k.Tint = new Color(0.62f, 0.6f, 0.55f);
            BackWall(k, rng);
            // Peeling paint: lighter patches on the plaster.
            for (int i = 0; i < 40; i++)
            {
                float x = BlockX0 + 0.5f + (float)rng.NextDouble() * (BlockX1 - BlockX0 - 1f);
                float y = (float)rng.NextDouble() * RoofY;
                k.Tint = new Color(0.78f, 0.76f, 0.7f) * (0.85f + 0.2f * (float)rng.NextDouble()); k.Tint.a = 1f;
                k.Box(new Vector3(x, y, BlockZ1 - 0.005f), new Vector3(0.3f + (float)rng.NextDouble(), 0.2f + (float)rng.NextDouble() * 0.6f, 0.004f),
                    Quaternion.Euler(0f, 0f, (float)rng.NextDouble() * 20f - 10f), (int)Mat.Plaster, MeshKit.Faces.Front);
            }
            Place("Walls", shell, k, Vector3.zero);
            SolidBox("West wall high", shell, new Vector3(BlockX0 - 0.15f, (2.5f + RoofY + 0.9f) * 0.5f, 1f), new Vector3(0.3f, RoofY + 0.9f - 2.5f, 6.2f));
            SolidBox("West wall front", shell, new Vector3(BlockX0 - 0.15f, 1.25f, -1.7f), new Vector3(0.3f, 2.5f, 1.1f));
            SolidBox("West wall back", shell, new Vector3(BlockX0 - 0.15f, 1.25f, 2.6f), new Vector3(0.3f, 2.5f, 2.9f));
            SolidBox("East wall", shell, new Vector3(BlockX1 + 0.15f, RoofY * 0.5f - 0.2f, 1f), new Vector3(0.3f, RoofY - 0.4f, 6.2f));

            // Floors in section: a dark cut edge at the front, the slab, the ceiling under it.
            Slab(shell, 1, new[] { new Vector2(BlockX0, 102.4f), new Vector2(110f, ShaftX0), new Vector2(ShaftX1, BlockX1) });
            Slab(shell, 2, new[] { new Vector2(BlockX0, 111f), new Vector2(116f, ShaftX0), new Vector2(ShaftX1, BlockX1) });
            Slab(shell, 3, new[] { new Vector2(BlockX0, ShaftX0), new Vector2(ShaftX1, BlockX1) });
            Slab(shell, 4, new[] { new Vector2(BlockX0, ShaftX0), new Vector2(ShaftX1, BlockX1) });
            RoofSlab(shell, new[] { new Vector2(BlockX0, 102.4f), new Vector2(103.6f, BlockX1) });

            // Ground floor: the hall with the mailboxes, the stairs up.
            Transform rooms = Group("Rooms", b);
            k = Kit();
            CityInteriorProps.Mailboxes(k, 4, 3, 3);
            Place("Mailboxes", rooms, k, new Vector3(100.4f, 1.1f, BlockZ1 - 0.28f));
            Stairs(rooms, new Vector3(102f, 0f, 0f), new Vector3(110f, 3.2f, 0f), true);
            k = Kit();
            CityProps.Debris(k, new Vector3(4f, 0f, 3f), 40, 31);
            Place("Hall debris", rooms, k, new Vector3(101.5f, 0f, 2.2f), castShadows: false);
            // A dead lift door at the ground floor (the cabin never comes this low any more).
            k = Kit();
            k.Tint = new Color(0.4f, 0.42f, 0.4f);
            k.BoxMinMax(new Vector3(ShaftX0, 0f, -1.4f), new Vector3(ShaftX0 + 0.1f, 2.4f, 1.4f), (int)Mat.Paint, MeshKit.Faces.All);
            Place("Ground lift door", rooms, k, Vector3.zero);

            // First floor: the flat.
            float f1 = FloorYs[1];
            k = Kit();
            CityInteriorProps.Sofa(k, new Color(0.42f, 0.36f, 0.3f), 2);
            Place("Sofa", rooms, k, new Vector3(112.9f, f1, BlockZ1 - 0.6f));
            k = Kit();
            CityInteriorProps.Photos(k, 4, 8);
            Place("Photos", rooms, k, new Vector3(112.3f, f1 + 1.7f, BlockZ1 - 0.01f));
            k = Kit();
            Vector3 screenLocal = CityInteriorProps.Television(k, out Vector2 screenSize);
            Vector3 tvAt = new Vector3(115.6f, f1, BlockZ1 - 0.45f);
            Place("Television", rooms, k, tvAt);
            k = Kit();
            CityInteriorProps.Table(k, new Vector2(1.1f, 0.75f), 0.74f, 4);
            Place("Table", rooms, k, new Vector3(117.1f, f1, 2.2f));
            k = Kit(); CityInteriorProps.Chair(k, false, 1); Place("Chair", rooms, k, new Vector3(116.4f, f1, 2.0f), 30f);
            k = Kit(); CityInteriorProps.Chair(k, true, 2); Place("Chair fallen", rooms, k, new Vector3(117.9f, f1, 1.3f), -60f);
            k = Kit(); CityInteriorProps.Shelf(k, 1.0f, 1.9f, 6); Place("Shelf", rooms, k, new Vector3(110.9f, f1, BlockZ1 - 0.2f));
            k = Kit(); CityInteriorProps.Toys(k, 9); Place("Toys", rooms, k, new Vector3(115.8f, f1, 1.1f), castShadows: false);
            k = Kit(); CityInteriorProps.Radio(k); Place("Radio", rooms, k, new Vector3(117.0f, f1 + 0.74f, 2.45f));
            k = Kit(); CityInteriorProps.ClothesPile(k, 3); Place("Clothes", rooms, k, new Vector3(111.6f, f1, 1.6f), castShadows: false);
            Curtain(rooms, new Vector3(114.2f, f1 + 2.55f, BlockZ1 - 0.12f), 1.1f, 1.7f);
            // Collapsed flight to the second floor: hangs from the slab edge, rubble below.
            k = Kit();
            k.Tint = new Color(0.7f, 0.7f, 0.68f);
            k.Push(new Vector3(116f, FloorYs[2] - 0.2f, 2.3f), Quaternion.Euler(0f, 0f, 38f));
            for (int i = 0; i < 6; i++)
                k.BoxMinMax(new Vector3(-0.3f * (i + 1), -0.05f, -0.6f), new Vector3(-0.3f * i, 0.12f, 0.6f), (int)Mat.Concrete, MeshKit.Faces.All);
            k.Pop();
            k.Tint = Color.white;
            for (int i = 0; i < 5; i++)
                k.Beam(new Vector3(116f, FloorYs[2] - 0.1f, 1.8f + i * 0.25f), new Vector3(114.9f + i * 0.1f, FloorYs[2] - 1.0f - i * 0.1f, 1.8f + i * 0.25f), 0.015f, (int)Mat.Rust);
            Place("Collapsed stairs", rooms, k, Vector3.zero);
            k = Kit();
            CityProps.Debris(k, new Vector3(3f, 0f, 1.6f), 50, 41);
            for (int i = 0; i < 8; i++)
                k.Box(new Vector3(112.3f + (float)rng.NextDouble() * 2f, f1 + 0.08f, 0.8f + (float)rng.NextDouble() * 1.2f), new Vector3(0.5f, 0.15f, 0.4f),
                    Quaternion.Euler((float)rng.NextDouble() * 20f, (float)rng.NextDouble() * 180f, 0f), (int)Mat.Concrete, MeshKit.Faces.All);
            Place("Stair rubble", rooms, k, new Vector3(0f, 0f, 0f), castShadows: false);

            // Partition between the flat and the switch room (doorway at the lane), the switch board.
            k = Kit();
            k.Tint = new Color(0.68f, 0.66f, 0.6f);
            k.BoxMinMax(new Vector3(118.2f, f1, 1.0f), new Vector3(118.35f, f1 + 3.2f, BlockZ1), (int)Mat.Plaster, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(118.2f, f1 + 2.4f, BlockZ0), new Vector3(118.35f, f1 + 2.9f, 1.0f), (int)Mat.Plaster, MeshKit.Faces.All);
            Place("Partition", rooms, k, Vector3.zero);

            // Second and third floors, seen on the way up: a bedroom, a kitchen.
            k = Kit(); CityInteriorProps.Bed(k, 5); Place("Bed", rooms, k, new Vector3(119.2f, FloorYs[2], BlockZ1 - 0.6f));
            k = Kit(); CityInteriorProps.Wardrobe(k, true, 7); Place("Wardrobe", rooms, k, new Vector3(117.0f, FloorYs[2], BlockZ1 - 0.4f));
            k = Kit(); CityInteriorProps.BrokenMirror(k, 2); Place("Mirror", rooms, k, new Vector3(121.0f, FloorYs[2] + 1.6f, BlockZ1 - 0.01f));
            k = Kit(); CityInteriorProps.Kitchen(k, 2.4f, 3); Place("Kitchen", rooms, k, new Vector3(117.4f, FloorYs[3], BlockZ1 - 0.35f));
            k = Kit(); CityInteriorProps.Table(k, new Vector2(0.9f, 0.7f), 0.74f, 9); Place("Kitchen table", rooms, k, new Vector3(114f, FloorYs[3], 2.2f));
            k = Kit(); CityInteriorProps.Chair(k, true, 4); Place("Kitchen chair", rooms, k, new Vector3(113f, FloorYs[3], 1.5f), 20f);
            k = Kit(); CityInteriorProps.Sofa(k, new Color(0.35f, 0.36f, 0.4f), 11); Place("Sofa 3", rooms, k, new Vector3(106f, FloorYs[3], BlockZ1 - 0.6f));
            k = Kit(); CityInteriorProps.Shelf(k, 1.2f, 1.6f, 12); Place("Shelf 3", rooms, k, new Vector3(108.4f, FloorYs[3], BlockZ1 - 0.2f));
            k = Kit(); CityInteriorProps.Wardrobe(k, false, 13); Place("Wardrobe 2", rooms, k, new Vector3(105f, FloorYs[2], BlockZ1 - 0.4f));
            // Top floor: a corridor of junk to the roof ladder.
            k = Kit(); CityInteriorProps.Bed(k, 21); Place("Mattress", rooms, k, new Vector3(116f, FloorYs[4], 2.8f), 8f);
            k = Kit(); CityProps.Crate(k, new Vector3(0.8f, 0.6f, 0.6f), 3); Place("Crate", rooms, k, new Vector3(108f, FloorYs[4], 2.6f));
            k = Kit(); CityProps.Crate(k, new Vector3(0.6f, 0.5f, 0.6f), 4); Place("Crate", rooms, k, new Vector3(108.1f, FloorYs[4] + 0.6f, 2.6f), 12f);
            k = Kit(); CityInteriorProps.ClothesPile(k, 9); Place("Clothes", rooms, k, new Vector3(112.5f, FloorYs[4], 1.2f), castShadows: false);
            Ladder(rooms, 103.0f, FloorYs[4], RoofY, 1, 0.45f, 1.35f);
            k = Kit();
            k.Tint = Color.white;
            k.Push(new Vector3(102.4f, RoofY, -0.6f), Quaternion.Euler(0f, 0f, 70f));
            k.BoxMinMax(new Vector3(0f, 0f, 0f), new Vector3(1.2f, 0.06f, 1.2f), (int)Mat.Rust, MeshKit.Faces.All);
            k.Pop();
            Place("Hatch lid", rooms, k, Vector3.zero);

            // Building lights: a bulb per floor on the stairs (dead until the main is on).
            var lights = new List<LampFlicker>();
            foreach (Vector3 at in new[] { new Vector3(101.2f, FloorYs[1] - 0.05f, 1.2f), new Vector3(108f, FloorYs[2] - 0.05f, 1.2f),
                         new Vector3(114f, FloorYs[2] - 0.05f, 0.6f), new Vector3(110f, FloorYs[4] + 3.15f, 1.0f), new Vector3(119f, FloorYs[4] + 3.15f, 1.0f) })
            {
                var bk = Kit();
                Vector3 bulb = CityInteriorProps.HangingBulb(bk, 0.6f);
                GameObject g = Place("Bulb", rooms, bk, at, isStatic: false, castShadows: false);
                Light l = PointLight("Bulb light", g.transform, at + bulb, new Color(1f, 0.78f, 0.5f), 1.4f, 6.5f);
                var halo = GlowCard("Bulb halo", g.transform, CityAssets.Glow("Bulb", "Glow", new Color(1f, 0.7f, 0.4f)), at + bulb + Vector3.back * 0.05f,
                    Quaternion.identity, new Vector2(0.9f, 0.9f), Color.white);
                var f = l.gameObject.AddComponent<LampFlicker>();
                f.Configure(l, new Renderer[] { halo }, false);
                f.Powered = false;
                g.AddComponent<WindSway>().Configure(Vector3.forward, 2f, 0.3f);
                lights.Add(f);
            }
            liftLights = lights;
            // Night through the broken back windows: a faint cold fill on each floor so the rooms read in the dark.
            for (int f = 0; f < 5; f++)
                PointLight($"Window fill {f}", rooms, new Vector3(113f, FloorYs[f] + 2.4f, 2.6f), new Color(0.55f, 0.65f, 0.8f), 0.8f, 13f);
            BuildLift(b, rooms, tvAt + screenLocal, screenSize);

            // The block's own sounds: rain on the roof heard inside handled by CityAmbience; a dripping leak.
            var drip = new GameObject("Leak");
            drip.transform.SetParent(rooms, false);
            drip.transform.position = new Vector3(113f, FloorYs[1] + 0.2f, 1f);
            Sound(drip, Resources.Load<AudioClip>("PrisonSfx/WaterDrops/Drop01"), 0.3f, 1f, 8f, true);

            var marker3 = checkpointMarkers[2];
            marker3.position = new Vector3(101.6f, HeroPivot + 0.02f, 0f);
            var marker4 = checkpointMarkers[3];
            marker4.position = new Vector3(104.4f, RoofY + HeroPivot + 0.02f, 0f);
        }

        private static List<LampFlicker> liftLights;

        private static void BackWall(MeshKit k, System.Random rng)
        {
            // Back wall with a window per bay and floor; the glass mostly gone (the yard behind is dark).
            float z = BlockZ1;
            var holes = new List<(float x0, float x1, float y0, float y1)>();
            for (int f = 0; f < 5; f++)
                for (float x = BlockX0 + 1.8f; x < BlockX1 - 1.5f; x += 4.2f)
                {
                    if (x > ShaftX0 - 1f && x < ShaftX1 + 0.5f) continue;
                    holes.Add((x, x + 1.3f, FloorYs[f] + 0.9f, FloorYs[f] + 2.4f));
                }
            // Strips around the holes.
            float yPrev = 0f;
            var rows = new SortedSet<float> { 0f, RoofY + 0.9f };
            foreach (var h in holes) { rows.Add(h.y0); rows.Add(h.y1); }
            var ys = new List<float>(rows);
            for (int i = 0; i + 1 < ys.Count; i++)
            {
                float y0 = ys[i], y1 = ys[i + 1];
                var cuts = holes.FindAll(h => h.y0 <= y0 && h.y1 >= y1);
                cuts.Sort((a, b) => a.x0.CompareTo(b.x0));
                float x = BlockX0;
                foreach (var c in cuts)
                {
                    if (c.x0 > x) k.Quad(new Vector3(x, y0, z), new Vector3(x, y1, z), new Vector3(c.x0, y1, z), new Vector3(c.x0, y0, z), Vector3.back, (int)Mat.Plaster);
                    x = c.x1;
                }
                if (x < BlockX1) k.Quad(new Vector3(x, y0, z), new Vector3(x, y1, z), new Vector3(BlockX1, y1, z), new Vector3(BlockX1, y0, z), Vector3.back, (int)Mat.Plaster);
                yPrev = y1;
            }
            k.Tint = Color.white;
            foreach (var h in holes)
            {
                // Reveal and a broken frame; some keep a dark pane.
                float d = 0.3f;
                k.Quad(new Vector3(h.x0, h.y0, z), new Vector3(h.x0, h.y1, z), new Vector3(h.x0, h.y1, z + d), new Vector3(h.x0, h.y0, z + d), Vector3.right, (int)Mat.ConcreteDark);
                k.Quad(new Vector3(h.x1, h.y0, z), new Vector3(h.x1, h.y1, z), new Vector3(h.x1, h.y1, z + d), new Vector3(h.x1, h.y0, z + d), Vector3.left, (int)Mat.ConcreteDark);
                k.Quad(new Vector3(h.x0, h.y0, z), new Vector3(h.x1, h.y0, z), new Vector3(h.x1, h.y0, z + d), new Vector3(h.x0, h.y0, z + d), Vector3.up, (int)Mat.ConcreteDark);
                k.BoxMinMax(new Vector3((h.x0 + h.x1) * 0.5f - 0.03f, h.y0, z + 0.12f), new Vector3((h.x0 + h.x1) * 0.5f + 0.03f, h.y1, z + 0.18f), (int)Mat.Wood);
                if (rng.NextDouble() < 0.35)
                    k.Quad(new Vector3(h.x0, h.y0, z + 0.2f), new Vector3(h.x0, h.y1, z + 0.2f), new Vector3(h.x1, h.y1, z + 0.2f), new Vector3(h.x1, h.y0, z + 0.2f),
                        Vector3.back, (int)Mat.GlassDark);
            }
        }

        // A floor slab in section: segments [x0, x1] with their top at the floor height.
        private static void Slab(Transform parent, int floor, Vector2[] segments)
        {
            float y = FloorYs[floor];
            var k = Kit();
            foreach (Vector2 s in segments)
            {
                k.Tint = new Color(0.6f, 0.58f, 0.55f);
                k.BoxMinMax(new Vector3(s.x, y - 0.3f, BlockZ0), new Vector3(s.y, y, BlockZ1), (int)Mat.Concrete, MeshKit.Faces.Top | MeshKit.Faces.Bottom | MeshKit.Faces.Left | MeshKit.Faces.Right);
                // The cut face: almost black, the INSIDE section line.
                k.Tint = new Color(0.12f, 0.12f, 0.12f);
                k.Quad(new Vector3(s.x, y - 0.3f, BlockZ0), new Vector3(s.x, y, BlockZ0), new Vector3(s.y, y, BlockZ0), new Vector3(s.y, y - 0.3f, BlockZ0), Vector3.back, (int)Mat.Void);
                // Worn floor: boards or lino strip along the lane.
                k.Tint = new Color(0.55f, 0.45f, 0.36f);
                k.BoxMinMax(new Vector3(s.x + 0.05f, y, -1.6f), new Vector3(s.y - 0.05f, y + 0.008f, 3.4f), (int)Mat.Wood, MeshKit.Faces.Top);
                SolidBox($"Floor {floor}", parent, new Vector3((s.x + s.y) * 0.5f, y - 0.15f, 1f), new Vector3(s.y - s.x, 0.3f, 6.2f));
            }
            Place($"Slab {floor}", parent, k, Vector3.zero);
        }

        private static void RoofSlab(Transform parent, Vector2[] segments)
        {
            var k = Kit();
            k.GroundY = RoofY;
            foreach (Vector2 s in segments)
            {
                k.Tint = new Color(0.5f, 0.5f, 0.5f);
                k.BoxMinMax(new Vector3(s.x, RoofY - 0.35f, BlockZ0), new Vector3(s.y, RoofY, BlockZ1), (int)Mat.ConcreteDark, MeshKit.Faces.Top | MeshKit.Faces.Bottom | MeshKit.Faces.Left | MeshKit.Faces.Right);
                k.Tint = new Color(0.12f, 0.12f, 0.12f);
                k.Quad(new Vector3(s.x, RoofY - 0.35f, BlockZ0), new Vector3(s.x, RoofY, BlockZ0), new Vector3(s.y, RoofY, BlockZ0), new Vector3(s.y, RoofY - 0.35f, BlockZ0), Vector3.back, (int)Mat.Void);
                SolidBox("Roof", parent, new Vector3((s.x + s.y) * 0.5f, RoofY - 0.175f, 1f), new Vector3(s.y - s.x, 0.35f, 6.2f));
            }
            // Back parapet only.
            k.Tint = new Color(0.6f, 0.6f, 0.58f);
            k.BoxMinMax(new Vector3(BlockX0, RoofY, BlockZ1 - 0.25f), new Vector3(BlockX1, RoofY + 0.9f, BlockZ1), (int)Mat.Concrete, MeshKit.Faces.All);
            k.GroundY = 0f;
            Place("Roof slab", parent, k, Vector3.zero);
        }

        private static void Stairs(Transform parent, Vector3 bottom, Vector3 top, bool rail)
        {
            var k = Kit();
            int steps = Mathf.RoundToInt((top.y - bottom.y) / 0.2f);
            float run = (top.x - bottom.x) / steps, rise = (top.y - bottom.y) / steps;
            k.Tint = new Color(0.66f, 0.65f, 0.62f);
            for (int i = 0; i < steps; i++)
            {
                float x = bottom.x + i * run;
                k.BoxMinMax(new Vector3(Mathf.Min(x, x + run), bottom.y + i * rise, -1.2f), new Vector3(Mathf.Max(x, x + run), bottom.y + (i + 1) * rise, 1.4f),
                    (int)Mat.Concrete, MeshKit.Faces.All);
            }
            k.Tint = new Color(0.12f, 0.12f, 0.12f);
            k.Quad(new Vector3(bottom.x, bottom.y - 0.3f, -1.21f), new Vector3(bottom.x, bottom.y, -1.21f), new Vector3(top.x, top.y, -1.21f), new Vector3(top.x, top.y - 0.3f, -1.21f), Vector3.back, (int)Mat.Void);
            if (rail)
            {
                k.Tint = Color.white;
                k.Beam(new Vector3(bottom.x, bottom.y + 0.95f, 1.35f), new Vector3(top.x, top.y + 0.95f, 1.35f), 0.04f, (int)Mat.Rust);
                for (int i = 0; i <= steps; i += 2)
                {
                    float x = bottom.x + i * run, y = bottom.y + i * rise;
                    k.Beam(new Vector3(x, y, 1.35f), new Vector3(x, y + 0.95f, 1.35f), 0.02f, (int)Mat.Rust);
                }
            }
            Place("Stairs", parent, k, Vector3.zero);
            // Walkable ramp.
            Vector3 d = top - bottom;
            var go = new GameObject("Stairs ramp");
            go.transform.SetParent(parent, false);
            go.transform.position = (bottom + top) * 0.5f + Vector3.down * 0.15f;
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            var c = go.AddComponent<BoxCollider>();
            c.size = new Vector3(d.magnitude + 0.2f, 0.3f, 2.6f);
            c.center = new Vector3(0f, 0f, 0.1f);
        }

        private static void Ladder(Transform parent, float x, float bottom, float top, int side, float depth, float speed)
        {
            var k = Kit();
            k.Tint = Color.white;
            float z = depth;
            k.Beam(new Vector3(x - 0.22f, bottom, z), new Vector3(x - 0.22f, top + 1f, z), 0.045f, (int)Mat.Rust);
            k.Beam(new Vector3(x + 0.22f, bottom, z), new Vector3(x + 0.22f, top + 1f, z), 0.045f, (int)Mat.Rust);
            for (float y = bottom + 0.25f; y < top + 0.9f; y += 0.3f)
                k.Beam(new Vector3(x - 0.22f, y, z), new Vector3(x + 0.22f, y, z), 0.025f, (int)Mat.Rust);
            GameObject g = Place("Ladder", parent, k, Vector3.zero, isStatic: false);
            var anchor = new GameObject("Ladder use");
            anchor.transform.SetParent(g.transform, false);
            anchor.transform.position = new Vector3(x, (bottom + top) * 0.5f, z);
            var col = anchor.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.6f, top - bottom + 1f, 0.2f);
            var climb = anchor.AddComponent<CityClimb>();
            climb.Configure(CityClimb.Kind.Ladder, hero, bottom, top, side, depth, speed);
        }

        private static void Ledge(Transform parent, float x, float top, int side)
        {
            var go = new GameObject("Ledge");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, top, 0f);
            go.AddComponent<CityClimb>().Configure(CityClimb.Kind.Ledge, hero, 0f, top, side, 0f);
        }

        private static void Curtain(Transform parent, Vector3 rail, float width, float drop)
        {
            var pivot = new GameObject("Curtain").transform;
            pivot.SetParent(parent, false);
            pivot.position = rail;
            var k = Kit();
            k.Tint = new Color(0.55f, 0.5f, 0.42f);
            k.GroundY = -50f;
            // Torn bottom edge.
            var rng = new System.Random(3);
            int n = 6;
            for (int i = 0; i < n; i++)
            {
                float x0 = -width * 0.5f + width * i / n, x1 = x0 + width / n;
                float len = drop * (0.7f + 0.3f * (float)rng.NextDouble());
                k.Quad(new Vector3(x0, 0f, 0f), new Vector3(x0, -len, 0f), new Vector3(x1, -len * 0.95f, 0.02f * (i % 2)), new Vector3(x1, 0f, 0f), Vector3.back, (int)Mat.Fabric);
                k.Quad(new Vector3(x0, 0f, 0.005f), new Vector3(x0, -len, 0.005f), new Vector3(x1, -len * 0.95f, 0.025f * (i % 2)), new Vector3(x1, 0f, 0.005f), Vector3.forward, (int)Mat.Fabric);
            }
            Place("Curtain cloth", pivot, k, rail, Quaternion.identity, isStatic: false, castShadows: false);
            pivot.gameObject.AddComponent<WindSway>().Configure(Vector3.right, 9f, 0.8f);
        }

        // ------------------------------------------------------------------ the lift and the switch room

        private static void BuildLift(Transform block, Transform rooms, Vector3 tvScreen, Vector2 tvSize)
        {
            float f1 = FloorYs[1];
            Transform l = Group("Lift and power", block);
            // Switch board on the back wall of the switch room.
            var k = Kit();
            CityInteriorProps.SwitchBoard(k, 2.2f);
            float boardX = 120.3f, boardZ = BlockZ1 - 0.3f, boardY = f1 + 0.5f;
            Place("Switch board", l, k, new Vector3(boardX, boardY, boardZ));
            var controls = new Transform[3];
            var lamps = new Renderer[3];
            float[] xs = { boardX - 0.6f, boardX, boardX + 0.6f };
            string[] names = { "MAIN", "LIGHTS", "LIFT" };
            var lampMat = CityAssets.Get(Mat.SignLight);
            for (int i = 0; i < 3; i++)
            {
                var lk = Kit();
                CityInteriorProps.Lever(lk, i == 0 ? 0.32f : 0.22f);
                GameObject lever = Place(names[i] + " lever", l, lk, new Vector3(xs[i], boardY + 0.55f, boardZ - 0.02f), isStatic: false);
                controls[i] = lever.transform;
                var lamp = LampBulb(l, new Vector3(xs[i], boardY + 0.92f, boardZ - 0.03f), 0.05f);
                lamps[i] = lamp;
                Label(l, names[i], new Vector3(xs[i], boardY + 0.25f, boardZ - 0.03f), 0.09f, new Color(0.85f, 0.85f, 0.8f));
            }
            var nk = Kit();
            nk.Tint = new Color(0.8f, 0.1f, 0.08f);
            nk.GroundY = -5f;
            nk.BoxMinMax(new Vector3(-0.006f, 0f, -0.004f), new Vector3(0.006f, 0.11f, 0f), (int)Mat.Paint, MeshKit.Faces.All);
            GameObject needle = Place("Needle", l, nk, new Vector3(boardX, boardY + 1.15f, boardZ - 0.035f), isStatic: false, castShadows: false);
            ParticleSystem sparks = Sparks(l, new Vector3(boardX, boardY + 0.9f, boardZ - 0.1f));

            // Shaft: rails, back, counterweight; landing gates on floors 1 and 4.
            k = Kit();
            k.Tint = new Color(0.3f, 0.3f, 0.3f);
            k.BoxMinMax(new Vector3(ShaftX0, 0f, 3.6f), new Vector3(ShaftX1, RoofY, 3.7f), (int)Mat.ConcreteDark, MeshKit.Faces.Front);
            k.Tint = Color.white;
            foreach (float x in new[] { ShaftX0 + 0.1f, ShaftX1 - 0.1f })
                k.BoxMinMax(new Vector3(x - 0.06f, 0f, 1.0f), new Vector3(x + 0.06f, RoofY + 0.8f, 1.12f), (int)Mat.Metal);
            k.BoxMinMax(new Vector3(ShaftX1 - 0.6f, 6f, 2.9f), new Vector3(ShaftX1 - 0.2f, 7.8f, 3.4f), (int)Mat.Rust, MeshKit.Faces.All);   // counterweight
            k.Beam(new Vector3(123.9f, RoofY + 0.6f, 0f), new Vector3(123.9f, 0f, 0f), 0.012f, (int)Mat.Void);
            k.Beam(new Vector3(ShaftX1 - 0.4f, RoofY + 0.6f, 3.1f), new Vector3(ShaftX1 - 0.4f, 7.8f, 3.1f), 0.012f, (int)Mat.Void);
            k.BoxMinMax(new Vector3(ShaftX0 - 0.2f, RoofY, -0.8f), new Vector3(ShaftX1 + 0.2f, RoofY + 0.9f, 1.5f), (int)Mat.Metal, MeshKit.Faces.All);        // winch house
            Place("Shaft", l, k, Vector3.zero);
            SolidBox("Shaft right wall", l, new Vector3(ShaftX1 + 0.1f, RoofY * 0.5f, 1f), new Vector3(0.2f, RoofY, 6.2f));
            k = Kit();
            k.Tint = new Color(0.55f, 0.55f, 0.53f);
            k.BoxMinMax(new Vector3(ShaftX1, 0f, BlockZ0), new Vector3(ShaftX1 + 0.2f, RoofY, BlockZ1), (int)Mat.Concrete, MeshKit.Faces.Left | MeshKit.Faces.Top);
            k.Tint = new Color(0.12f, 0.12f, 0.12f);
            k.Quad(new Vector3(ShaftX1, 0f, BlockZ0 - 0.01f), new Vector3(ShaftX1, RoofY, BlockZ0 - 0.01f), new Vector3(ShaftX1 + 0.2f, RoofY, BlockZ0 - 0.01f), new Vector3(ShaftX1 + 0.2f, 0f, BlockZ0 - 0.01f), Vector3.back, (int)Mat.Void);
            Place("Shaft wall", l, k, Vector3.zero);
            var gates = new List<Collider>();
            foreach (int f in new[] { 1, 4 })
            {
                var gk = Kit();
                gk.Tint = Color.white;
                float y = FloorYs[f];
                for (float z = -1.3f; z <= 1.31f; z += 0.26f)
                    gk.Beam(new Vector3(ShaftX0 + 0.05f, y, z), new Vector3(ShaftX0 + 0.05f, y + 2.2f, z), 0.02f, (int)Mat.Rust);
                for (float z = -1.3f; z < 1.3f; z += 0.26f)
                {
                    gk.Beam(new Vector3(ShaftX0 + 0.05f, y, z), new Vector3(ShaftX0 + 0.05f, y + 2.2f, z + 0.26f), 0.012f, (int)Mat.Rust);
                    gk.Beam(new Vector3(ShaftX0 + 0.05f, y + 2.2f, z), new Vector3(ShaftX0 + 0.05f, y, z + 0.26f), 0.012f, (int)Mat.Rust);
                }
                Place($"Landing gate {f}", l, gk, Vector3.zero);
                var gate = SolidBox($"Landing gate {f} block", l, new Vector3(ShaftX0 + 0.05f, y + 1.2f, 0f), new Vector3(0.12f, 2.4f, 2.8f));
                GameObjectUtility.SetStaticEditorFlags(gate.gameObject, 0);
                gates.Add(gate);
            }
            // Call button by the shaft on the first floor.
            var bk = Kit();
            bk.Tint = new Color(0.4f, 0.42f, 0.4f);
            bk.GroundY = -5f;
            bk.BoxMinMax(new Vector3(-0.1f, -0.15f, -0.05f), new Vector3(0.1f, 0.15f, 0f), (int)Mat.Paint, MeshKit.Faces.All);
            GameObject call = Place("Call button", l, bk, new Vector3(ShaftX0 - 0.25f, f1 + 1.25f, -1.5f), isStatic: false);
            var callLamp = LampBulb(l, new Vector3(ShaftX0 - 0.25f, f1 + 1.25f, -1.56f), 0.045f);

            // The cabin.
            var cabinGo = new GameObject("Lift cabin");
            cabinGo.transform.SetParent(l, false);
            cabinGo.transform.position = new Vector3(123.9f, FloorYs[4], 0.2f);
            var ck = Kit();
            CityInteriorProps.LiftCabin(ck, 2.8f, 2.6f, 2.4f);
            Place("Cabin cage", cabinGo.transform, ck, cabinGo.transform.position, Quaternion.identity, isStatic: false);
            var floorCol = new GameObject("Cabin floor");
            floorCol.transform.SetParent(cabinGo.transform, false);
            floorCol.transform.localPosition = new Vector3(0f, -0.15f, -0.2f);
            var fc = floorCol.AddComponent<BoxCollider>();
            fc.size = new Vector3(2.9f, 0.3f, 3f);
            var cbk = Kit();
            cbk.Tint = new Color(0.3f, 0.3f, 0.3f);
            cbk.GroundY = -50f;
            cbk.BoxMinMax(new Vector3(-0.1f, -0.2f, -0.05f), new Vector3(0.1f, 0.2f, 0.02f), (int)Mat.Paint, MeshKit.Faces.All);
            GameObject cabinButton = Place("Cabin button", cabinGo.transform, cbk, cabinGo.transform.position + new Vector3(1.25f, 1.25f, -1.05f), Quaternion.identity, isStatic: false);
            var cabinLight = PointLight("Cabin bulb", cabinGo.transform, cabinGo.transform.position + new Vector3(0f, 2.25f, 0f), new Color(1f, 0.82f, 0.55f), 0.9f, 4f);
            var motorGo = new GameObject("Lift motor");
            motorGo.transform.SetParent(cabinGo.transform, false);
            motorGo.transform.localPosition = new Vector3(0f, 2.6f, 0f);
            var motor = Sound(motorGo, null, 0.55f, 2f, 25f, false);
            var creak = Sound(motorGo, null, 0.4f, 2f, 20f, false);

            // TV: the wanted notice.
            var tvGo = new GameObject("TV screen");
            tvGo.transform.SetParent(rooms, false);
            tvGo.transform.position = tvScreen + new Vector3(0f, 0f, -0.012f);
            var tvLight = PointLight("TV glow", tvGo.transform, tvScreen + new Vector3(0f, 0.1f, -0.8f), new Color(0.6f, 0.75f, 1f), 1.4f, 5f);
            var screen = tvGo.AddComponent<SystemScreen>();
            var sso = new SerializedObject(screen);
            sso.FindProperty("size").vector2Value = tvSize;
            sso.FindProperty("pixelsPerMetre").floatValue = 900f;
            sso.FindProperty("glowIntensity").floatValue = 1.4f;
            sso.FindProperty("noise").floatValue = 0.5f;
            sso.FindProperty("glow").objectReferenceValue = tvLight;
            sso.ApplyModifiedPropertiesWithoutUndo();
            var hiss = Sound(tvGo, null, 0.18f, 1f, 9f, false);
            var voice = Sound(tvGo, null, 0.3f, 1f, 10f, false);
            var tv = tvGo.AddComponent<TvBroadcast>();
            SetRef(tv, "hero", hero);
            SetRef(tv, "screen", screen);
            SetRef(tv, "hiss", hiss);
            SetRef(tv, "voice", voice);
            SetFloat(tv, "triggerX", tvScreen.x - 0.4f);
            SetFloat(tv, "floorY", f1);

            // Cameras on the block opposite (seen through the back windows) wake when the power comes on.
            var blinkers = new List<Behaviour>();
            var lenses = new List<Renderer>();
            foreach (Vector3 at in new[] { new Vector3(108f, 5.2f, 15.2f), new Vector3(116f, 8.4f, 15.2f), new Vector3(124f, 5.6f, 15.2f) })
            {
                var cam = Kit();
                CityProps.SecurityCameraBody(cam);
                Place("Opposite camera", l, cam, at, Quaternion.Euler(20f, 180f, 0f), isStatic: false);
                var lens = LampBulb(l, at + new Vector3(0f, 0.06f, -0.38f), 0.05f);
                lenses.Add(lens);
                var red = GlowCard("Camera tally", l, CityAssets.Glow("Tally", "Glow", new Color(1f, 0.1f, 0.05f) * 1.5f), at + new Vector3(0.1f, 0.15f, -0.4f),
                    Quaternion.identity, new Vector2(0.5f, 0.5f), Color.white);
                var bl = red.gameObject.AddComponent<Blinker>();
                bl.Configure(red, null, 1.4f, 0.4f, Random.value, new Color(1f, 0.1f, 0.05f) * 1.5f);
                bl.enabled = false;
                blinkers.Add(bl);
            }

            var puzzle = l.gameObject.AddComponent<LiftPuzzle>();
            SetRef(puzzle, "hero", hero);
            SetRef(puzzle, "mainLever", controls[0]);
            SetRef(puzzle, "lightsBreaker", controls[1]);
            SetRef(puzzle, "liftBreaker", controls[2]);
            SetRef(puzzle, "mainLamp", lamps[0]);
            SetRef(puzzle, "lightsLamp", lamps[1]);
            SetRef(puzzle, "liftLamp", lamps[2]);
            SetRef(puzzle, "needle", needle.transform);
            SetRef(puzzle, "sparks", sparks);
            SetArray(puzzle, "stairLights", liftLights ?? new List<LampFlicker>());
            SetArray(puzzle, "cameraBlinkers", blinkers);
            SetArray(puzzle, "cameraLenses", lenses);
            SetRef(puzzle, "callButton", call.transform);
            SetRef(puzzle, "cabinButton", cabinButton.transform);
            SetRef(puzzle, "callLamp", callLamp);
            SetRef(puzzle, "cabin", cabinGo.transform);
            SetRef(puzzle, "cabinFloor", fc);
            SetArray(puzzle, "doorBlockers", gates);
            SetFloat(puzzle, "shaftX", 123.9f);
            SetRef(puzzle, "motor", motor);
            SetRef(puzzle, "creak", creak);
        }

        private static Renderer LampBulb(Transform parent, Vector3 at, float radius)
        {
            var k = Kit();
            k.GroundY = -50f;
            k.Tint = Color.white;
            k.Cylinder(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, -radius), radius, 10, (int)Mat.SignLight);
            GameObject g = Place("Lamp", parent, k, at, isStatic: false, castShadows: false, key: $"bulb {radius:F3}");
            return g.GetComponent<Renderer>();
        }

        private static ParticleSystem Sparks(Transform parent, Vector3 at)
        {
            var go = new GameObject("Sparks");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.3f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.startColor = new Color(1f, 0.8f, 0.4f);
            main.gravityModifier = 1.5f;
            main.maxParticles = 60;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.05f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.sharedMaterial = CityAssets.Particle("Spark", "Glow", true);
            return ps;
        }

        // World-space lettering (panel labels, signs): the game's own words, lit like a print.
        private static void Label(Transform parent, string text, Vector3 at, float height, Color color)
        {
            var go = new GameObject("Label " + text, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = go.GetComponent<RectTransform>();
            const float ppm = 400f;
            rt.sizeDelta = new Vector2(height * 8f * ppm, height * 1.4f * ppm);
            rt.localScale = Vector3.one / ppm;
            var t = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(go.transform, false);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = Mathf.RoundToInt(height * ppm);
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.color = color;
            t.text = text;
            t.raycastTarget = false;
        }

        // ------------------------------------------------------------------ roofs

        private static void BuildRoofs(Transform level)
        {
            Transform r = Group("Roofs");
            // Roof props on the block: water tank, aerials, washing on a line (in the wind), dishes, vents.
            var k = Kit();
            k.GroundY = RoofY;
            k.Tint = Color.white;
            float tx = 120f;
            foreach (Vector2 o in new[] { new Vector2(-0.8f, 1.8f), new Vector2(0.8f, 1.8f), new Vector2(-0.8f, 3.2f), new Vector2(0.8f, 3.2f) })
                k.Beam(new Vector3(tx + o.x, RoofY, o.y), new Vector3(tx + o.x * 0.8f, RoofY + 1.4f, o.y), 0.08f, (int)Mat.Rust);
            k.Cylinder(new Vector3(tx, RoofY + 1.4f, 2.5f), new Vector3(tx, RoofY + 3.6f, 2.5f), 1.1f, 14, (int)Mat.Rust);
            for (int i = 0; i < 3; i++)
            {
                float ax = 106f + i * 6f;
                float ah = 3f + i;
                k.Cylinder(new Vector3(ax, RoofY, 3.4f), new Vector3(ax, RoofY + ah, 3.4f), 0.03f, 6, (int)Mat.Metal, false);
                for (int j = 0; j < 3; j++)
                    k.Beam(new Vector3(ax - 0.4f, RoofY + ah * (0.6f + 0.13f * j), 3.4f), new Vector3(ax + 0.4f, RoofY + ah * (0.6f + 0.13f * j), 3.4f), 0.02f, (int)Mat.Metal);
            }
            k.BoxMinMax(new Vector3(124.5f, RoofY, 2.4f), new Vector3(126f, RoofY + 1f, 3.6f), (int)Mat.Metal);
            k.Beam(new Vector3(108f, RoofY, 2f), new Vector3(108f, RoofY + 2.1f, 2f), 0.04f, (int)Mat.Metal);
            k.Beam(new Vector3(115f, RoofY, 2f), new Vector3(115f, RoofY + 2.1f, 2f), 0.04f, (int)Mat.Metal);
            k.GroundY = 0f;
            Place("Block roof props", r, k, Vector3.zero);
            for (int i = 0; i < 4; i++)
                Sheet(r, new Vector3(108.8f + i * 1.6f, RoofY + 2.05f, 2f), 1.2f, 1.1f + (i % 2) * 0.3f, new Color(0.78f, 0.76f, 0.72f) * (0.8f + 0.1f * i));

            // The roof route.
            RoofBuilding(r, "Roof 2", 130f, 142f, 15.2f, 150, BuildingStyle.Panel);
            RoofBuilding(r, "Roof 3", 142f, 152f, 18.4f, 151, BuildingStyle.Brick);
            Ladder(r, 141.62f, 15.2f, 18.4f, 1, 0.4f, 1.35f);
            // Steel beam across the gap.
            k = Kit();
            k.Tint = Color.white;
            k.BoxMinMax(new Vector3(152f, 18.25f, -0.15f), new Vector3(158f, 18.4f, 0.15f), (int)Mat.Rust, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(152f, 17.75f, -0.03f), new Vector3(158f, 18.25f, 0.03f), (int)Mat.Rust, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(152f, 17.6f, -0.15f), new Vector3(158f, 17.75f, 0.15f), (int)Mat.Rust, MeshKit.Faces.All);
            Place("Beam", r, k, Vector3.zero);
            SolidBox("Beam top", r, new Vector3(155f, 18.15f, 0f), new Vector3(6f, 0.5f, 0.5f));
            RoofBuilding(r, "Roof 4", 158f, 166.6f, 18.4f, 152, BuildingStyle.Plaster);   // 1.4 m hole after it: a walking jump clears it
            // Pipes he has to duck under.
            k = Kit();
            k.Tint = Color.white;
            foreach (float z in new[] { -1.2f, 0.2f, 1.6f })
            {
                k.Cylinder(new Vector3(161f, 18.4f, z), new Vector3(161f, 19.85f, z), 0.06f, 8, (int)Mat.Metal);
                k.Cylinder(new Vector3(163f, 18.4f, z), new Vector3(163f, 19.85f, z), 0.06f, 8, (int)Mat.Metal);
            }
            k.Cylinder(new Vector3(159.5f, 19.75f, -2f), new Vector3(165f, 19.75f, 2.5f), 0.22f, 12, (int)Mat.Rust);
            k.Cylinder(new Vector3(159.5f, 19.62f, -2f), new Vector3(165f, 19.62f, 2.2f), 0.14f, 12, (int)Mat.Metal);
            Place("Low pipes", r, k, Vector3.zero);
            var low = new GameObject("Low pipes clearance").AddComponent<LowClearance>();
            low.transform.SetParent(r, false);
            low.Configure(hero, new Vector2(160.6f, 163.4f), 18.4f, 1.05f);
            // Flush against the next block: no gap to slip into, just a wall to jump at and grab.
            RoofBuilding(r, "Roof 4b", 168f, 173f, 18.4f, 153, BuildingStyle.Plaster);
            k = Kit();
            CityProps.Debris(k, new Vector3(2.6f, 0f, 2f), 30, 61);
            Place("Broken roof edge", r, k, new Vector3(167.3f, 18.4f, 0.5f), castShadows: false);
            RoofBuilding(r, "Roof 5", 173f, 182f, 20.2f, 154, BuildingStyle.Panel);
            Ledge(r, 173f, 20.2f, 1);
            BuildWalkway(r);
            RoofBuilding(r, "Roof 6", 191.5f, 205.5f, 19.4f, 155, BuildingStyle.Brick);
            Ladder(r, 205.8f, 0f, 19.4f, -1, 0.4f, 1.35f);
            var fall = new GameObject("Roof fall").AddComponent<CityFallZone>();
            fall.transform.SetParent(r, false);
            fall.Configure(hero, new Vector2(128.2f, 205.5f), 12.5f);

            // The street down below the roofs: a searchlight post combing it (it looks up at the crash).
            var post = SearchlightRig(r, "Street searchlight", new Vector3(186f, 6f, 9f), new Color(0.85f, 0.9f, 1f), 6f, 34f, 22f, false);
            post.transform.parent.gameObject.AddComponent<IdleSweep>().Configure(post, new Vector3(186f, 0f, 4f), new Vector3(9f, 0f, 3f), 11f);
            streetLookUp.Add(post);
            StreetLamp(r, new Vector3(150f, 0f, 1.75f), false, true);
            StreetLamp(r, new Vector3(176f, 0f, 1.75f), false, false);
            StreetLamp(r, new Vector3(198f, 0f, 1.75f), false, false);
            var ground = Kit();
            ground.UvScale = 0.5f;
            ground.BoxMinMax(new Vector3(150f, -0.6f, -12f), new Vector3(205f, 0f, 1.45f), (int)Mat.Sidewalk, MeshKit.Faces.Top);
            Place("Street below roofs", r, ground, Vector3.zero, castShadows: false);
            checkpointMarkers[4].position = new Vector3(207.2f, HeroPivot + 0.02f, 0f);
            var gate5 = new GameObject("Checkpoint 5 gate").AddComponent<CityCheckpointGate>();
            gate5.transform.SetParent(level, false);
            gate5.Configure(5, hero.transform, 206.6f);
        }

        private static void Sheet(Transform parent, Vector3 line, float width, float drop, Color c)
        {
            var pivot = new GameObject("Washing").transform;
            pivot.SetParent(parent, false);
            pivot.position = line;
            var k = Kit();
            k.Tint = c;
            k.GroundY = -50f;
            k.Quad(new Vector3(-width * 0.5f, 0f, 0f), new Vector3(-width * 0.5f, -drop, 0.04f), new Vector3(width * 0.5f, -drop * 0.92f, 0.04f), new Vector3(width * 0.5f, 0f, 0f), Vector3.back, (int)Mat.Fabric);
            k.Quad(new Vector3(-width * 0.5f, 0f, 0.005f), new Vector3(-width * 0.5f, -drop, 0.045f), new Vector3(width * 0.5f, -drop * 0.92f, 0.045f), new Vector3(width * 0.5f, 0f, 0.005f), Vector3.forward, (int)Mat.Fabric);
            Place("Sheet", pivot, k, line, Quaternion.identity, isStatic: false, castShadows: true);
            pivot.gameObject.AddComponent<WindSway>().Configure(Vector3.right, 16f, 0.9f);
        }

        // A building whose roof is part of the route: street face, plain roof (no parapet in the way).
        private static void RoofBuilding(Transform parent, string name, float x0, float x1, float top, int seed, BuildingStyle style)
        {
            int floors = Mathf.Max(2, Mathf.RoundToInt((top - 3.6f) / 3.1f));
            float fh = (top - 3.6f) / floors;
            var spec = new BuildingSpec
            {
                Name = name, Width = x1 - x0, Depth = 14f, Floors = floors, GroundHeight = 3.6f, FloorHeight = fh, Style = style, Seed = seed,
                Tint = Color.white * (0.75f + 0.05f * (seed % 4)), Parapet = false, RoofClutter = false, Balconies = seed % 2 == 0, ShopFront = true,
                FireEscape = seed % 3 == 0, Lit = 0.06f
            };
            spec.Tint.a = 1f;
            var k = Kit();
            CityBuildings.Build(k, spec, new BuildingExtras());
            Place(name, parent, k, new Vector3(x0, 0f, -2.2f));
            SolidBox(name + " roof", parent, new Vector3((x0 + x1) * 0.5f, top - 0.25f, 1f), new Vector3(x1 - x0, 0.5f, 6f));
            SolidBox(name + " walls", parent, new Vector3((x0 + x1) * 0.5f, (top - 0.5f) * 0.5f, 1f), new Vector3(x1 - x0, top - 0.5f, 6f));
            // Clutter behind the lane: a vent, a tank or an aerial.
            var ck = Kit();
            ck.GroundY = top;
            var rng = new System.Random(seed);
            ck.Tint = Color.white;
            float vx = x0 + (x1 - x0) * (0.2f + 0.6f * (float)rng.NextDouble());
            ck.BoxMinMax(new Vector3(vx, top, 2f), new Vector3(vx + 1.2f, top + 1f, 3.3f), (int)Mat.Metal);
            ck.Cylinder(new Vector3(x1 - 1.5f, top, 3f), new Vector3(x1 - 1.5f, top + 3f + (float)rng.NextDouble() * 3f, 3f), 0.03f, 6, (int)Mat.Metal, false);
            if (rng.NextDouble() < 0.5)
                ck.Cylinder(new Vector3(x0 + 1.2f, top, 3f), new Vector3(x0 + 1.2f, top + 1.6f, 3f), 0.25f, 0.2f, 10, (int)Mat.Rust);
            Place(name + " clutter", parent, ck, Vector3.zero);
        }

        private static void BuildWalkway(Transform parent)
        {
            Transform w = Group("Collapsing walkway", parent);
            float x0 = 182f, x1 = 190f, y = 20.2f;
            var pieces = new List<Transform>();
            int segments = 5;
            float len = (x1 - x0) / segments;
            for (int i = 0; i < segments; i++)
            {
                float a = x0 + i * len;
                var k = Kit();
                k.Tint = Color.white;
                k.BoxMinMax(new Vector3(0f, -0.08f, -0.6f), new Vector3(len - 0.02f, 0f, 0.6f), (int)Mat.Rust, MeshKit.Faces.All);
                for (float x = 0.1f; x < len; x += 0.18f)
                    k.BoxMinMax(new Vector3(x, -0.02f, -0.58f), new Vector3(x + 0.03f, 0.01f, 0.58f), (int)Mat.Metal);
                k.Beam(new Vector3(0f, 1f, -0.6f), new Vector3(len, 1f, -0.6f), 0.035f, (int)Mat.Rust);
                k.Beam(new Vector3(0f, 1f, 0.6f), new Vector3(len, 1f, 0.6f), 0.035f, (int)Mat.Rust);
                k.Beam(new Vector3(0f, 0f, -0.6f), new Vector3(0f, 1f, -0.6f), 0.03f, (int)Mat.Rust);
                k.Beam(new Vector3(0f, 0f, 0.6f), new Vector3(0f, 1f, 0.6f), 0.03f, (int)Mat.Rust);
                // Truss under the deck.
                k.Beam(new Vector3(0f, -0.08f, 0f), new Vector3(len * 0.5f, -0.7f, 0f), 0.05f, (int)Mat.Rust);
                k.Beam(new Vector3(len * 0.5f, -0.7f, 0f), new Vector3(len, -0.08f, 0f), 0.05f, (int)Mat.Rust);
                GameObject p = Place("Walkway section", w, k, new Vector3(a, y, 0f), isStatic: false);
                var c = p.AddComponent<BoxCollider>();
                c.center = new Vector3(len * 0.5f, -0.25f, 0f);
                c.size = new Vector3(len, 0.5f, 1.3f);
                pieces.Add(p.transform);
            }
            var dust = DustBurst(w);
            var groanGo = new GameObject("Groan");
            groanGo.transform.SetParent(w, false);
            groanGo.transform.position = new Vector3(186f, y, 0f);
            var groan = Sound(groanGo, CitySfx.Load("LiftCreak"), 0.8f, 3f, 40f, false);
            var cw = w.gameObject.AddComponent<CollapsingWalkway>();
            SetRef(cw, "hero", hero);
            SetArray(cw, "pieces", pieces);
            var so = new SerializedObject(cw);
            so.FindProperty("spanX").vector2Value = new Vector2(x0, x1);
            so.FindProperty("deckY").floatValue = y;
            so.ApplyModifiedPropertiesWithoutUndo();
            SetRef(cw, "dust", dust);
            SetRef(cw, "groan", groan);
            SetArray(cw, "lookUp", streetLookUp);
        }

        private static ParticleSystem DustBurst(Transform parent)
        {
            var go = new GameObject("Dust");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(1f, 2.6f);
            main.startColor = new Color(0.45f, 0.44f, 0.42f, 0.45f);
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.gravityModifier = -0.02f;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 60) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3f, 0.5f, 1.5f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = CityAssets.Particle("Dust", "Smoke", false);
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        // A searchlight on its own mast head (towers, street posts, the cameras): returns the Searchlight.
        private static Searchlight SearchlightRig(Transform parent, string name, Vector3 at, Color color, float intensity, float range, float angle,
            bool important, float beamStrength = 0.8f, bool camera = false)
        {
            var rig = new GameObject(name);
            rig.transform.SetParent(parent, false);
            rig.transform.position = at;
            var hk = Kit();
            if (camera) CityProps.SecurityCameraBody(hk);
            else CityVehicles.SearchlightHead(hk);
            GameObject head = Place(name + " head", rig.transform, hk, at, Quaternion.identity, isStatic: false, key: camera ? "camera head" : "searchlight head");
            Light spot = SpotLight(name + " lamp", head.transform, at + Vector3.forward * 0.3f, Quaternion.identity, color, intensity, range, angle,
                LightShadows.None, important ? LightRenderMode.ForcePixel : LightRenderMode.Auto);
            var beamGo = new GameObject("Beam");
            beamGo.transform.SetParent(head.transform, false);
            beamGo.transform.localPosition = new Vector3(0f, 0f, 0.3f);
            beamGo.AddComponent<MeshFilter>();
            var beam = beamGo.AddComponent<MeshRenderer>();
            beam.sharedMaterial = CityAssets.Glow(camera ? "Camera cone" : "Tower beam", "Beam", (camera ? new Color(1f, 0.25f, 0.2f) : color) * beamStrength, 0.8f);
            beam.shadowCastingMode = ShadowCastingMode.Off;
            var sl = rig.AddComponent<Searchlight>();
            SetRef(sl, "head", head.transform);
            SetRef(sl, "lamp", spot);
            SetRef(sl, "beam", beam);
            SetFloat(sl, "beamLength", range * 0.8f);
            SetFloat(sl, "turnSpeed", camera ? 30f : 40f);
            return sl;
        }
    }
}
