using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace City.Building
{
    public static partial class CityChapterBuilder
    {
        private const float GateX = 251.5f;
        private const float BridgeX0 = 305f, BridgeLanding = 347.6f;
        private const float FarSideY = 0.6f;

        // ------------------------------------------------------------------ the square

        private static void BuildSquare(Transform level)
        {
            Transform s = Group("Square");
            var rng = new System.Random(500);
            // Ground: the plaza in front of the screen, the road crossing it.
            var k = Kit();
            k.UvScale = 0.4f;
            k.BoxMinMax(new Vector3(205.5f, -0.6f, -12f), new Vector3(306f, 0f, 2.2f), (int)Mat.Sidewalk, MeshKit.Faces.Top);
            k.BoxMinMax(new Vector3(205.5f, -0.6f, 9.2f), new Vector3(306f, 0f, 46f), (int)Mat.Sidewalk, MeshKit.Faces.Top);
            Place("Plaza", s, k, Vector3.zero, castShadows: false);
            SolidBox("Plaza floor", s, new Vector3(255f, -0.5f, -0.5f), new Vector3(100f, 1f, 4f));

            // The booth with the control panel (cut away: its street wall is not there).
            float bx0 = 208f, bx1 = 213.5f, bz = 1.45f, by = 2.9f;
            k = Kit();
            k.Tint = new Color(0.7f, 0.7f, 0.66f);
            k.BoxMinMax(new Vector3(bx0, 0f, bz), new Vector3(bx1, by, bz + 0.15f), (int)Mat.Plaster, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(bx0 - 0.15f, 2.3f, -1.6f), new Vector3(bx0, by, bz), (int)Mat.Plaster, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(bx1, 2.3f, -1.6f), new Vector3(bx1 + 0.15f, by, bz), (int)Mat.Plaster, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(bx0 - 0.2f, by, -1.7f), new Vector3(bx1 + 0.2f, by + 0.2f, bz + 0.2f), (int)Mat.ConcreteDark, MeshKit.Faces.All);
            k.Tint = new Color(0.12f, 0.12f, 0.12f);
            k.Quad(new Vector3(bx0 - 0.2f, by, -1.71f), new Vector3(bx0 - 0.2f, by + 0.2f, -1.71f), new Vector3(bx1 + 0.2f, by + 0.2f, -1.71f), new Vector3(bx1 + 0.2f, by, -1.71f), Vector3.back, (int)Mat.Void);
            Place("Booth", s, k, Vector3.zero);
            k = Kit();
            CityInteriorProps.SwitchBoard(k, 2.6f);
            float px = 210.75f, py = 1.05f, pz = bz - 0.25f;   // high on the wall: the levers sit above his head
            Place("Control panel", s, k, new Vector3(px, py, pz));
            var levers = new Transform[3];
            var cells = new List<Renderer>();
            string[] names = { "LIGHTS", "CAMERAS", "GATES" };
            for (int c = 0; c < 3; c++)
            {
                float x = px - 0.8f + c * 0.8f;
                var lk = Kit();
                CityInteriorProps.Lever(lk, 0.26f);
                levers[c] = Place(names[c] + " lever", s, lk, new Vector3(x, py + 0.45f, pz - 0.02f), isStatic: false).transform;
                for (int i = 0; i < 3; i++)
                    cells.Add(LampBulb(s, new Vector3(x + 0.2f, py + 0.4f + i * 0.13f, pz - 0.03f), 0.04f));
                Label(s, names[c], new Vector3(x, py + 0.15f, pz - 0.03f), 0.08f, new Color(0.85f, 0.85f, 0.8f));
            }
            var supply = new List<Renderer>();
            for (int i = 0; i < 4; i++)
                supply.Add(LampBulb(s, new Vector3(px - 0.45f + i * 0.3f, py + 1.15f, pz - 0.03f), 0.05f));
            Label(s, "SUPPLY", new Vector3(px, py + 1.3f, pz - 0.03f), 0.07f, new Color(0.7f, 0.85f, 0.7f));
            var boothLight = PointLight("Booth lamp", s, new Vector3(px, by - 0.3f, 0.4f), new Color(0.75f, 0.85f, 0.9f), 1.1f, 5f);

            // Floodlight towers and cameras.
            var towers = new List<Searchlight>();
            var centres = new List<Transform>();
            foreach (float tx in new[] { 226f, 242f })
            {
                k = Kit();
                k.Tint = Color.white;
                k.Cylinder(new Vector3(0f, 0f, 0f), new Vector3(0f, 12.5f, 0f), 0.35f, 0.2f, 10, (int)Mat.Metal);
                for (float y = 1f; y < 12f; y += 1.2f)
                    k.Beam(new Vector3(-0.3f, y, 0f), new Vector3(0.3f, y + 0.6f, 0f), 0.03f, (int)Mat.Metal);
                k.BoxMinMax(new Vector3(-0.9f, 12.5f, -0.6f), new Vector3(0.9f, 12.7f, 0.6f), (int)Mat.Metal, MeshKit.Faces.All);
                Place("Floodlight mast", s, k, new Vector3(tx, 0f, 15f), key: "mast");
                towers.Add(SearchlightRig(s, "Floodlight", new Vector3(tx, 13.1f, 15f), new Color(0.88f, 0.93f, 1f), 7f, 42f, 24f, false, 0.7f));
                var c = new GameObject("Sweep centre").transform;
                c.SetParent(s, false);
                c.position = new Vector3(tx, 0.3f, 0.4f);
                centres.Add(c);
            }
            var cams = new List<Searchlight>();
            foreach (float cx in new[] { 221f, 233.5f, 246f })
            {
                k = Kit();
                k.Tint = Color.white;
                k.Cylinder(Vector3.zero, new Vector3(0f, 4.6f, 0f), 0.08f, 8, (int)Mat.Metal);
                k.Beam(new Vector3(0f, 4.5f, 0f), new Vector3(0f, 4.6f, -0.5f), 0.05f, (int)Mat.Metal);
                Place("Camera pole", s, k, new Vector3(cx, 0f, 2.6f), key: "camera pole");
                cams.Add(SearchlightRig(s, "Camera", new Vector3(cx, 4.75f, 2.1f), new Color(1f, 0.6f, 0.55f), 0.9f, 13f, 30f, false, 0.35f, true));
            }

            // Lamps around the square, the screen building, the screen.
            var lamps = new List<LampFlicker>();
            foreach (float lx in new[] { 218f, 230f, 240f, 249f })
            {
                StreetLamp(s, new Vector3(lx, 0f, 2.4f), false, false);
            }
            foreach (Transform t in s.GetComponentsInChildren<Transform>())
            {
                var f = t.GetComponent<LampFlicker>();
                if (f != null && t.position.x > 215f) lamps.Add(f);
            }
            var screenSpec = new BuildingSpec { Width = 34f, Depth = 18f, Floors = 9, Style = BuildingStyle.Panel, Seed = 520, Tint = new Color(0.7f, 0.72f, 0.75f), ShopFront = true, Lit = 0.05f };
            k = Kit();
            CityBuildings.Build(k, screenSpec, new BuildingExtras());
            Place("Screen building", s, k, new Vector3(223f, 0f, 44f));
            k = Kit();
            k.Tint = Color.white;
            k.BoxMinMax(new Vector3(225.6f, 7.4f, 43.6f), new Vector3(254.4f, 22.6f, 44f), (int)Mat.Metal, MeshKit.Faces.All);
            for (float x = 226f; x < 254f; x += 3.5f) k.Beam(new Vector3(x, 7.4f, 43.55f), new Vector3(x + 3.5f, 22.6f, 43.55f), 0.06f, (int)Mat.Rust);
            Place("Screen frame", s, k, Vector3.zero);
            var screenGo = new GameObject("Giant screen");
            screenGo.transform.SetParent(s, false);
            screenGo.transform.position = new Vector3(240f, 15f, 43.5f);
            var screenLight = SpotLight("Screen glow", screenGo.transform, new Vector3(240f, 14f, 41f), Quaternion.LookRotation(new Vector3(0f, -14f, -41f)),
                new Color(0.7f, 0.85f, 1f), 3f, 70f, 80f, LightShadows.None);
            var refl = GlowCard("Screen reflection", screenGo.transform, CityAssets.Glow("Screen reflection", "Glow", new Color(0.5f, 0.6f, 0.7f) * 0.7f),
                new Vector3(240f, 0.03f, 18f), Quaternion.Euler(90f, 0f, 0f), new Vector2(30f, 44f), new Color(1f, 1f, 1f, 0.5f));
            var screen = screenGo.AddComponent<SystemScreen>();
            var sso = new SerializedObject(screen);
            sso.FindProperty("size").vector2Value = new Vector2(28f, 14.6f);
            sso.FindProperty("pixelsPerMetre").floatValue = 40f;
            sso.FindProperty("glowIntensity").floatValue = 3f;
            sso.FindProperty("noise").floatValue = 0.15f;
            sso.FindProperty("glow").objectReferenceValue = screenLight;
            sso.FindProperty("reflection").objectReferenceValue = refl;
            sso.ApplyModifiedPropertiesWithoutUndo();
            // Loudspeakers repeating the announcer.
            foreach (float lx in new[] { 224f, 238f })
            {
                k = Kit();
                k.Tint = Color.white;
                k.Cylinder(Vector3.zero, new Vector3(0f, 6f, 0f), 0.07f, 8, (int)Mat.Metal);
                Place("Speaker pole", s, k, new Vector3(lx, 0f, 9.8f), key: "speaker pole");
                var sk = Kit();
                CityProps.Loudspeaker(sk);
                GameObject sp = Place("Loudspeaker", s, sk, new Vector3(lx, 5.8f, 9.8f), Quaternion.Euler(10f, 180f, 0f), isStatic: true, key: "speaker");
                var a = Sound(sp, CitySfx.Load("Announcer"), 0.35f, 4f, 45f, true);
                a.time = (float)rng.NextDouble() * 5f;
            }
            // Abandoned traffic and barriers on the plaza.
            var busParts = new VehicleParts();
            k = Kit();
            CityVehicles.Bus(k, new Color(0.45f, 0.5f, 0.55f), 8, busParts);
            GameObject bus = Place("Square bus", s, k, new Vector3(232f, 0f, 24f), 20f);
            Wheels(bus.transform, busParts, true, true);
            Car(s, "Square car", CarKind.Sedan, new Color(0.5f, 0.45f, 0.4f), new Vector3(219f, 0f, 14f), 160f, 130);
            Car(s, "Square van", CarKind.Van, new Color(0.6f, 0.6f, 0.58f), new Vector3(247f, 0f, 30f), -30f, 131);
            var parked = new VehicleParts();
            k = Kit();
            CityVehicles.PatrolTruck(k, new Color(0.2f, 0.22f, 0.19f), parked);
            GameObject pt = Place("Parked patrol truck", s, k, new Vector3(250f, 0f, 20f), -70f);
            Wheels(pt.transform, parked, false, true);
            for (int i = 0; i < 6; i++)
            {
                var bk = Kit();
                CityProps.JerseyBarrier(bk, 2f, new Color(0.85f, 0.85f, 0.82f));
                Place("Plaza barrier", s, bk, new Vector3(214f + i * 2.1f, 0f, 10.5f + (i % 2) * 0.2f), (float)rng.NextDouble() * 8f - 4f, key: "barrier");
            }

            // The gate across the path, fences either side.
            k = Kit();
            k.Tint = Color.white;
            foreach (float z in new[] { -1.65f, 1.65f })
                k.BoxMinMax(new Vector3(GateX - 0.15f, 0f, z - 0.15f), new Vector3(GateX + 0.15f, 3.4f, z + 0.15f), (int)Mat.Metal, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(GateX - 0.15f, 3.4f, -1.8f), new Vector3(GateX + 0.15f, 3.6f, 1.8f), (int)Mat.Metal, MeshKit.Faces.All);
            Place("Gate frame", s, k, Vector3.zero);
            var fk = Kit();
            CityProps.Fence(fk, 10f, 3f, false, 7);
            Place("Gate fence back", s, fk, new Vector3(GateX, 0f, 1.8f), -90f);
            fk = Kit();
            CityProps.Fence(fk, 5f, 3f, false, 8);
            Place("Gate fence front", s, fk, new Vector3(GateX, 0f, -6.8f), -90f, castShadows: false);
            var gk = Kit();
            gk.Tint = Color.white;
            gk.BoxMinMax(new Vector3(-0.06f, 0.05f, -1.5f), new Vector3(0.06f, 3.2f, -1.42f), (int)Mat.Metal, MeshKit.Faces.All);
            gk.BoxMinMax(new Vector3(-0.06f, 0.05f, 1.42f), new Vector3(0.06f, 3.2f, 1.5f), (int)Mat.Metal, MeshKit.Faces.All);
            gk.BoxMinMax(new Vector3(-0.06f, 3.1f, -1.5f), new Vector3(0.06f, 3.2f, 1.5f), (int)Mat.Metal, MeshKit.Faces.All);
            gk.BoxMinMax(new Vector3(-0.06f, 0.05f, -1.5f), new Vector3(0.06f, 0.15f, 1.5f), (int)Mat.Metal, MeshKit.Faces.All);
            for (float z = -1.35f; z < 1.4f; z += 0.15f) gk.Beam(new Vector3(0f, 0.1f, z), new Vector3(0f, 3.15f, z), 0.025f, (int)Mat.Metal);
            gk.Tint = new Color(0.9f, 0.75f, 0.1f);
            for (float z = -1.4f; z < 1.4f; z += 0.5f) gk.Box(new Vector3(-0.08f, 1.6f, z + 0.12f), new Vector3(0.01f, 0.2f, 0.24f), Quaternion.Euler(45f, 0f, 0f), (int)Mat.Paint, MeshKit.Faces.All);
            GameObject gate = Place("Gate", s, gk, new Vector3(GateX, 0f, 0f), isStatic: false);
            var blocker = SolidBox("Gate blocker", s, new Vector3(GateX, 1.6f, 0f), new Vector3(0.3f, 3.2f, 3f));
            GameObjectUtility.SetStaticEditorFlags(blocker.gameObject, 0);
            var alarmGo = new GameObject("Alarm");
            alarmGo.transform.SetParent(s, false);
            alarmGo.transform.position = new Vector3(240f, 8f, 20f);
            var alarm = Sound(alarmGo, null, 0.55f, 20f, 120f, false);
            alarm.spatialBlend = 0.3f;
            var motor = Sound(gate, null, 0.6f, 3f, 25f, false);

            var sq = level.gameObject.AddComponent<SquareControl>();
            squareRef = sq;
            SetRef(sq, "hero", hero);
            SetRef(sq, "detection", detectionRef);
            SetArray(sq, "levers", levers);
            SetArray(sq, "channelCells", cells);
            SetArray(sq, "supplyCells", supply);
            SetArray(sq, "towers", towers);
            SetArray(sq, "towerSweepCentres", centres);
            SetArray(sq, "cameras", cams);
            SetArray(sq, "lamps", lamps);
            SetRef(sq, "gate", gate.transform);
            SetRef(sq, "gateBlocker", blocker);
            SetRef(sq, "screen", screen);
            SetRef(sq, "alarm", alarm);
            SetRef(sq, "gateMotor", motor);
            checkpointMarkers[5].position = new Vector3(254f, HeroPivot + 0.02f, 0f);

            // Buildings around the plaza.
            float x0 = 196f;
            int seed = 540;
            foreach (float w in new[] { 16f, 12f, 0f, 14f, 18f, 12f })
            {
                if (w <= 0f) { x0 = 257f; continue; }
                var spec = new BuildingSpec { Width = w, Depth = 14f, Floors = 6 + seed % 5, Style = (BuildingStyle)(seed % 4), Seed = seed++, Tint = new Color(0.78f, 0.77f, 0.74f), ShopFront = true, Balconies = seed % 2 == 0 };
                var bk = Kit();
                CityBuildings.Build(bk, spec, new BuildingExtras());
                Place("Plaza building", s, bk, new Vector3(x0, 0f, 48f));
                x0 += w + 1f;
            }
        }

        // ------------------------------------------------------------------ the chase

        private static void BuildChase(Transform level)
        {
            Transform c = Group("Chase");
            // Barrier to vault.
            // A toppled barrier lying across the path: low enough to vault at a run.
            var k = Kit();
            CityProps.JerseyBarrier(k, 2.4f, new Color(0.85f, 0.85f, 0.82f));
            GameObject bar = Place("Chase barrier", c, k, new Vector3(262f, 0.3f, 0f), Quaternion.Euler(0f, 90f, 90f));
            SolidBox("Chase barrier block", c, new Vector3(262f, 0.24f, 0f), new Vector3(0.75f, 0.48f, 2.4f));
            // A fallen gantry to duck under.
            k = Kit();
            k.Tint = Color.white;
            // Its legs stand off the path; the girder lies across it at chest height.
            k.Beam(new Vector3(268.2f, 0f, -2.6f), new Vector3(268.4f, 1.3f, -1.4f), 0.25f, (int)Mat.Rust);
            k.Beam(new Vector3(269.2f, 0f, 2.8f), new Vector3(269.0f, 1.3f, 1.4f), 0.25f, (int)Mat.Rust);
            k.Beam(new Vector3(268.3f, 1.3f, -2.6f), new Vector3(268.7f, 1.22f, 2.8f), 0.3f, (int)Mat.Rust, 0.35f);
            k.Beam(new Vector3(269.0f, 1.36f, -2f), new Vector3(269.2f, 1.25f, 2.4f), 0.22f, (int)Mat.Rust);
            k.BoxMinMax(new Vector3(268.1f, 1.42f, -2f), new Vector3(269.3f, 1.55f, 2.2f), (int)Mat.Metal, MeshKit.Faces.All);
            Place("Fallen gantry", c, k, Vector3.zero);
            var low = new GameObject("Gantry clearance").AddComponent<LowClearance>();
            low.transform.SetParent(c, false);
            low.Configure(hero, new Vector2(268f, 269.4f), 0f, 1.2f);

            // The gutted building: cut away, crates and chairs he knocks flying.
            var spec = new BuildingSpec { Name = "Gutted", Width = 16f, Depth = 6.2f, Floors = 3, GroundHeight = 3.6f, FloorHeight = 3.1f, Style = BuildingStyle.Brick, Seed = 600,
                Tint = new Color(0.75f, 0.68f, 0.64f), SidesAndTop = false, Broken = 0.5f, Entrance = false };
            k = Kit();
            CityBuildings.Build(k, spec, new BuildingExtras());
            GameObject face = Place("Gutted face", c, k, new Vector3(274f, 0f, -2.22f));
            face.AddComponent<CutawayFacade>().Configure(hero.transform, new Renderer[] { face.GetComponent<Renderer>() }, new Vector2(274f, 290f), 3.6f);
            k = Kit();
            k.Tint = new Color(0.6f, 0.56f, 0.52f);
            k.BoxMinMax(new Vector3(273.7f, 2.5f, -2.2f), new Vector3(274f, 12.9f, 4f), (int)Mat.Brick, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(290f, 2.5f, -2.2f), new Vector3(290.3f, 12.9f, 4f), (int)Mat.Brick, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(273.7f, 0f, 1.2f), new Vector3(290.3f, 12.9f, 4.2f), (int)Mat.Brick, MeshKit.Faces.Front);
            k.BoxMinMax(new Vector3(274f, 3.3f, -2.2f), new Vector3(290f, 3.6f, 4f), (int)Mat.Concrete, MeshKit.Faces.All);
            k.Tint = new Color(0.12f, 0.12f, 0.12f);
            k.Quad(new Vector3(274f, 3.3f, -2.21f), new Vector3(274f, 3.6f, -2.21f), new Vector3(290f, 3.6f, -2.21f), new Vector3(290f, 3.3f, -2.21f), Vector3.back, (int)Mat.Void);
            Place("Gutted shell", c, k, Vector3.zero);
            // A fallen ceiling beam to jump.
            k = Kit();
            k.Tint = Color.white;
            k.Box(new Vector3(283.5f, 0.22f, 0f), new Vector3(0.4f, 0.44f, 4f), Quaternion.Euler(0f, 10f, 4f), (int)Mat.Concrete, MeshKit.Faces.All);
            k.Beam(new Vector3(283.5f, 0.55f, -1.5f), new Vector3(284f, 3.3f, 2.5f), 0.05f, (int)Mat.Rust);
            GameObject beam = Place("Fallen beam", c, k, Vector3.zero);
            SolidBox("Fallen beam block", c, new Vector3(283.5f, 0.22f, 0f), new Vector3(0.45f, 0.44f, 3f));
            var rng = new System.Random(77);
            for (int i = 0; i < 6; i++)
            {
                var ck = Kit();
                if (i % 3 == 2) CityInteriorProps.Chair(ck, false, i);
                else CityProps.Crate(ck, new Vector3(0.6f, 0.5f, 0.6f), i);
                Vector3 at = new Vector3(277f + i * 1.1f + (float)rng.NextDouble() * 0.3f, i % 4 == 1 ? 0.5f : 0f, (float)rng.NextDouble() * 0.6f - 0.1f);
                if (at.x > 282.8f && at.x < 284.2f) at.x += 1.6f;
                GameObject p = Place("Knock-over", c, ck, at, (float)rng.NextDouble() * 40f, isStatic: false);
                var bc = p.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, i % 3 == 2 ? 0.45f : 0.25f, 0f);
                bc.size = i % 3 == 2 ? new Vector3(0.45f, 0.9f, 0.45f) : new Vector3(0.6f, 0.5f, 0.6f);
                var rb = p.AddComponent<Rigidbody>();
                rb.mass = 0.6f;
                rb.linearDamping = 0.4f;
                rb.angularDamping = 0.3f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                p.AddComponent<Knockable>();
            }
            var sign = new GameObject("Hanging sign clearance").AddComponent<LowClearance>();
            sign.transform.SetParent(c, false);
            sign.Configure(hero, new Vector2(287f, 288.2f), 0f, 1.2f);
            k = Kit();
            k.Tint = new Color(0.6f, 0.62f, 0.6f);
            k.Box(new Vector3(287.6f, 1.45f, 0f), new Vector3(1.4f, 0.5f, 0.05f), Quaternion.Euler(0f, 90f, 14f), (int)Mat.Plaster, MeshKit.Faces.All);
            k.Tint = Color.white;
            k.Beam(new Vector3(287.6f, 1.7f, 0f), new Vector3(287.6f, 3.3f, 0f), 0.01f, (int)Mat.Void);
            Place("Hanging sign", c, k, Vector3.zero);
            // Rubble to jump.
            k = Kit();
            for (int i = 0; i < 12; i++)
                k.Box(new Vector3(296f + (float)rng.NextDouble() * 1.4f - 0.7f, 0.15f + (float)rng.NextDouble() * 0.2f, (float)rng.NextDouble() * 2f - 1f),
                    new Vector3(0.6f, 0.4f, 0.5f), Quaternion.Euler((float)rng.NextDouble() * 30f, (float)rng.NextDouble() * 180f, (float)rng.NextDouble() * 30f), (int)Mat.Concrete, MeshKit.Faces.All);
            Place("Rubble", c, k, Vector3.zero);
            var ramp = new GameObject("Rubble mound");
            ramp.transform.SetParent(c, false);
            ramp.transform.position = new Vector3(296f, 0.22f, 0f);
            ramp.AddComponent<BoxCollider>().size = new Vector3(1.4f, 0.44f, 3f);
            // Cars along the road for the truck to roar past.
            Car(c, "Chase wreck", CarKind.Hatch, new Color(0.45f, 0.4f, 0.35f), new Vector3(275f, RoadY, 10.6f), 180f, 140);
            Car(c, "Chase wreck 2", CarKind.Sedan, new Color(0.3f, 0.35f, 0.4f), new Vector3(292f, RoadY, 2.6f), 4f, 141);
            StreetLamp(c, new Vector3(258f, 0f, 2.4f), false, false);
            StreetLamp(c, new Vector3(280f, 0f, 1.75f), false, true);
            StreetLamp(c, new Vector3(300f, 0f, 1.75f), false, false);

            var guards = new List<CellGuardController> { Guard("Chase guard A", c, 0.9f), Guard("Chase guard B", c, 1.4f) };
            var chase = level.gameObject.AddComponent<CityChase>();
            chaseRef = chase;
            SetRef(chase, "hero", hero);
            SetRef(chase, "square", squareRef);
            SetArray(chase, "guards", guards);
            SetRef(chase, "truck", truckRef);
        }

        // ------------------------------------------------------------------ the bridge

        private static void BuildBridge(Transform level)
        {
            Transform b = Group("Bridge");
            var falling = new List<Transform>();
            var fallingCols = new List<Collider>();
            // Intact deck and its abutment.
            BridgeDeck(b, BridgeX0, 320f, 0f, 0f, false, falling, fallingCols);
            // Bare girders: only the beam to walk.
            var k = Kit();
            k.Tint = Color.white;
            foreach (float z in new[] { 0f, 2f })
            {
                k.BoxMinMax(new Vector3(320f, -0.15f, z - 0.15f), new Vector3(330f, 0f, z + 0.15f), (int)Mat.Rust, MeshKit.Faces.All);
                k.BoxMinMax(new Vector3(320f, -0.7f, z - 0.03f), new Vector3(330f, -0.15f, z + 0.03f), (int)Mat.Rust, MeshKit.Faces.All);
                k.BoxMinMax(new Vector3(320f, -0.85f, z - 0.15f), new Vector3(330f, -0.7f, z + 0.15f), (int)Mat.Rust, MeshKit.Faces.All);
            }
            for (float x = 320.5f; x < 330f; x += 1.5f) k.Beam(new Vector3(x, -0.5f, 0f), new Vector3(x, -0.5f, 2f), 0.05f, (int)Mat.Rust);
            GameObject girders = Place("Girders", b, k, Vector3.zero, isStatic: false);
            var gc = girders.AddComponent<BoxCollider>();
            gc.center = new Vector3(325f, -0.25f, 0f);
            gc.size = new Vector3(10f, 0.5f, 0.4f);
            falling.Add(girders.transform); fallingCols.Add(gc);
            // Gap 330..332.2, then a tilted slab.
            k = Kit();
            k.Tint = new Color(0.7f, 0.7f, 0.68f);
            k.BoxMinMax(new Vector3(0f, -0.45f, -2.6f), new Vector3(7.8f, 0f, 2.6f), (int)Mat.Concrete, MeshKit.Faces.All);
            k.Tint = Color.white;
            k.UvScale = 0.25f;
            k.BoxMinMax(new Vector3(0f, 0f, -2.2f), new Vector3(7.8f, 0.01f, 2.2f), (int)Mat.Asphalt, MeshKit.Faces.Top);
            k.UvScale = 0.35f;
            for (float x = 0.3f; x < 7.8f; x += 1.6f) k.Beam(new Vector3(x, 0f, -2.6f), new Vector3(x, 1f, -2.6f), 0.04f, (int)Mat.Rust);
            k.Beam(new Vector3(0f, 1f, -2.6f), new Vector3(7.8f, 1f, -2.6f), 0.05f, (int)Mat.Rust);
            GameObject slab = Place("Tilted slab", b, k, new Vector3(332.2f, -0.2f, 0f), Quaternion.Euler(0f, 0f, -5.5f), isStatic: false);
            var sc = slab.AddComponent<BoxCollider>();
            sc.center = new Vector3(3.9f, -0.25f, 0f);
            sc.size = new Vector3(7.8f, 0.5f, 5f);
            falling.Add(slab.transform); fallingCols.Add(sc);
            // The higher part beyond: grab its edge and haul up.
            BridgeDeck(b, 340f, 345f, 0.6f, -1.6f, true, falling, fallingCols);
            Ledge(b, 340f, 0.6f, 1);
            // The far side.
            BridgeDeck(b, BridgeLanding, 430f, FarSideY, 0f, false, null, null);
            var fall = new GameObject("Ravine fall").AddComponent<CityFallZone>();
            fall.transform.SetParent(b, false);
            fall.Configure(hero, new Vector2(BridgeX0, BridgeLanding), -4f);

            // The ravine: retaining walls, rail tracks, a road, pipes, a few lights deep down.
            k = Kit();
            k.Tint = new Color(0.55f, 0.55f, 0.55f);
            k.BoxMinMax(new Vector3(300f, -40f, -12f), new Vector3(305f, 0f, 60f), (int)Mat.Concrete, MeshKit.Faces.Right | MeshKit.Faces.Front);
            k.BoxMinMax(new Vector3(BridgeLanding, -40f, -12f), new Vector3(BridgeLanding + 5f, FarSideY, 60f), (int)Mat.Concrete, MeshKit.Faces.Left | MeshKit.Faces.Front);
            k.UvScale = 0.15f;
            k.BoxMinMax(new Vector3(305f, -40.5f, -12f), new Vector3(BridgeLanding, -40f, 80f), (int)Mat.Asphalt, MeshKit.Faces.Top);
            k.UvScale = 0.35f;
            k.Tint = Color.white;
            foreach (float x in new[] { 314f, 316f, 330f, 332f })
            {
                k.BoxMinMax(new Vector3(x, -40f, -12f), new Vector3(x + 0.12f, -39.85f, 80f), (int)Mat.Chrome, MeshKit.Faces.Top | MeshKit.Faces.Left | MeshKit.Faces.Right);
                for (float z = -12f; z < 80f; z += 0.8f)
                    k.BoxMinMax(new Vector3(x - 0.4f, -40f, z), new Vector3(x + 0.5f, -39.92f, z + 0.25f), (int)Mat.Wood, MeshKit.Faces.Top);
            }
            foreach (float y in new[] { -12f, -18f })
                k.Cylinder(new Vector3(BridgeLanding + 0.6f, y, -12f), new Vector3(BridgeLanding + 0.6f, y, 70f), 0.6f, 14, (int)Mat.Rust);
            Place("Ravine", b, k, Vector3.zero, castShadows: false);
            foreach (Vector3 at in new[] { new Vector3(322f, -38f, 12f), new Vector3(338f, -38f, 30f), new Vector3(318f, -38f, 50f) })
            {
                var lamp = GlowCard("Ravine light", b, CityAssets.Glow("Ravine light", "Glow", new Color(1f, 0.65f, 0.35f) * 1.5f), at, Quaternion.identity,
                    new Vector2(3f, 3f), Color.white);
            }
            var deepBeam = SearchlightRig(b, "Ravine searchlight", new Vector3(312f, -30f, 40f), new Color(0.8f, 0.85f, 1f), 3f, 50f, 18f, false, 0.6f);
            deepBeam.transform.parent.gameObject.AddComponent<IdleSweep>().Configure(deepBeam, new Vector3(325f, 5f, 0f), new Vector3(15f, 12f, 2f), 14f);
            // Rising fog in the ravine.
            var haze = CityAssets.Glow("Ravine haze", "Smoke", new Color(0.22f, 0.23f, 0.25f));
            for (int i = 0; i < 4; i++)
                GlowCard("Ravine haze", b, haze, new Vector3(326f, -22f + i * 6f, 6f + i * 8f), Quaternion.identity, new Vector2(70f, 18f), new Color(1f, 1f, 1f, 0.7f));

            var dust = DustBurst(b);
            dust.transform.position = new Vector3(333f, 0f, 0.5f);
            var dm = dust.main;
            dm.maxParticles = 300;
            var em = dust.emission;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 120), new ParticleSystem.Burst(0.6f, 80) });
            var sh = dust.shape;
            sh.scale = new Vector3(20f, 1f, 4f);
            var fin = level.gameObject.AddComponent<BridgeFinale>();
            SetRef(fin, "hero", hero);
            SetRef(fin, "chase", chaseRef);
            SetArray(fin, "fallingPieces", falling);
            SetArray(fin, "fallingColliders", fallingCols);
            SetFloat(fin, "landingX", BridgeLanding + 0.9f);
            SetRef(fin, "dust", dust);
            SetRef(fin, "square", squareRef);
            var so = new SerializedObject(fin);
            var shot = so.FindProperty("finalShot");
            shot.FindPropertyRelative("fromX").floatValue = 346f;
            shot.FindPropertyRelative("distance").floatValue = 34f;
            shot.FindPropertyRelative("height").floatValue = 9f;
            shot.FindPropertyRelative("lookHeight").floatValue = 5f;
            shot.FindPropertyRelative("lookDepth").floatValue = 70f;
            shot.FindPropertyRelative("fov").floatValue = 42f;
            shot.FindPropertyRelative("followHeight").floatValue = 0f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BridgeDeck(Transform parent, float x0, float x1, float top, float tilt, bool falls, List<Transform> falling, List<Collider> cols)
        {
            var k = Kit();
            k.Tint = new Color(0.7f, 0.7f, 0.68f);
            float len = x1 - x0;
            k.BoxMinMax(new Vector3(0f, -0.6f, -2.8f), new Vector3(len, 0f, 2.8f), (int)Mat.Concrete, MeshKit.Faces.All);
            k.Tint = Color.white;
            k.UvScale = 0.25f;
            k.BoxMinMax(new Vector3(0f, 0f, -2.3f), new Vector3(len, 0.01f, 2.3f), (int)Mat.Asphalt, MeshKit.Faces.Top);
            k.UvScale = 0.35f;
            for (float x = 0.4f; x < len; x += 2f)
                foreach (float z in new[] { -2.6f, 2.6f })
                    k.Beam(new Vector3(x, 0f, z), new Vector3(x, 1.05f, z), 0.045f, (int)Mat.Rust);
            foreach (float z in new[] { -2.6f, 2.6f })
                k.Beam(new Vector3(0f, 1.05f, z), new Vector3(len, 1.05f, z), 0.06f, (int)Mat.Rust);
            // Girders under the deck.
            k.BoxMinMax(new Vector3(0f, -1.6f, -1.8f), new Vector3(len, -0.6f, -1.6f), (int)Mat.Rust, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(0f, -1.6f, 1.6f), new Vector3(len, -0.6f, 1.8f), (int)Mat.Rust, MeshKit.Faces.All);
            GameObject deck = Place("Bridge deck", parent, k, new Vector3(x0, top, 0f), isStatic: !falls);
            var c = deck.AddComponent<BoxCollider>();
            c.center = new Vector3(len * 0.5f, -0.3f, 0f);
            c.size = new Vector3(len, 0.6f, 5.6f);
            if (falls && falling != null) { falling.Add(deck.transform); cols.Add(c); }
        }

        // ------------------------------------------------------------------ the far city beyond the bridge

        private static void BuildFarBeyond()
        {
            Transform f = Group("Beyond");
            var rng = new System.Random(900);
            // More far-side blocks along the route (behind the roofs, the square and the bridge).
            float x = 128f;
            int seed = 700;
            while (x < 440f)
            {
                if (x > 200f && x < 300f) { x = 300f; continue; }
                float w = 12f + (float)rng.NextDouble() * 10f;
                // Low blocks behind the roofs so the city opens out from up there; taller ones elsewhere.
                int floors = x < 210f ? 2 + rng.Next(3) : 7 + rng.Next(8);
                var spec = new BuildingSpec { Width = w, Depth = 16f, Floors = floors, Style = (BuildingStyle)(seed % 4), Seed = seed++, Tint = Color.white * (0.7f + 0.15f * (float)rng.NextDouble()), Balconies = rng.NextDouble() < 0.5, ShopFront = true, Lit = 0.06f };
                spec.Tint.a = 1f;
                var k = Kit();
                CityBuildings.Build(k, spec, new BuildingExtras());
                Place("Far block", f, k, new Vector3(x, x > BridgeLanding ? FarSideY : 0f, x > 300f && x < BridgeLanding ? 70f : 30f));
                x += w + 2f + (float)rng.NextDouble() * 4f;
            }
            // The complex on the horizon: the next chapter.
            var tower = CityAssets.Unlit("Complex", "TowerAlbedo", new Color(0.25f, 0.27f, 0.3f), "WindowGrid", new Color(1.6f, 1.5f, 1.3f), 0.55f);
            Vector3 c0 = new Vector3(470f, 0f, 260f);
            for (int i = 0; i < 7; i++)
            {
                var mk = new MeshKit(1);
                Vector3 size = new Vector3(30f + i % 3 * 12f, 50f + (i % 4) * 28f, 30f);
                CityProps.Tower(mk, size, 1300 + i);
                Mesh m = mk.ToMesh("Complex block", out _);
                AssetDatabase.AddObjectToAsset(m, bank);
                var go = new GameObject("Complex block");
                go.transform.SetParent(f, false);
                go.transform.position = c0 + new Vector3((i - 3) * 34f, 0f, (i % 2) * 20f);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = tower;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            // Its searchlights fanning up into the cloud.
            var beam = CityAssets.Glow("Complex beam", "Beam", new Color(0.7f, 0.78f, 0.9f) * 0.6f, 0.6f);
            for (int i = 0; i < 5; i++)
            {
                var cone = GlowCone("Complex beam", f, beam, c0 + new Vector3((i - 2) * 40f, 140f, 0f), Quaternion.Euler(-80f + (i - 2) * 6f, 0f, (i - 2) * 9f), 9f, 160f, Color.white);
                cone.gameObject.AddComponent<WindSway>().Configure(Vector3.up, 6f, 0.15f);
            }
            var red = CityAssets.Glow("Aviation", "Glow", new Color(1f, 0.12f, 0.06f) * 2f);
            for (int i = 0; i < 6; i++)
            {
                var card = GlowCard("Complex light", f, red, c0 + new Vector3((i - 3) * 30f, 120f + (i % 3) * 25f, -16f), Quaternion.identity, new Vector2(5f, 5f), Color.white);
                card.gameObject.AddComponent<Blinker>().Configure(card, null, 2.4f, 0.35f, i * 0.17f, new Color(1f, 0.12f, 0.06f) * 2f);
            }
        }
    }
}
