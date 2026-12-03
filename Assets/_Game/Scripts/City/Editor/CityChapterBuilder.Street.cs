using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace City.Building
{
    public static partial class CityChapterBuilder
    {
        private const float FarFrontZ = 15f;

        // ------------------------------------------------------------------ the patrolled street

        private static void BuildStreet()
        {
            Transform s = Group("Street");
            Transform covers = Group("Cover", s);
            var rng = new System.Random(77);

            // Cover along the pavement, ~6 m apart: wrecks, the bus stop, a dumpster, barriers, blocks, the bus.
            Car(covers, "Sedan wreck", CarKind.Sedan, new Color(0.55f, 0.52f, 0.46f), new Vector3(22.2f, 0f, 1.4f), 2f, 101);

            var k = Kit();
            CityProps.BusStop(k, 5);
            GameObject stop = Place("Bus stop", covers, k, new Vector3(28.6f, 0f, 0.6f));
            Box(stop, new Vector3(0.3f, 1.15f, 1.3f), new Vector3(3.0f, 2.3f, 0.3f));       // ad box
            Box(stop, new Vector3(-0.55f, 0.5f, 1.36f), new Vector3(2.5f, 1f, 0.1f));         // lower panel
            Box(stop, new Vector3(0f, 2.45f, 0.5f), new Vector3(4f, 0.12f, 1.9f));            // roof

            k = Kit();
            CityProps.Dumpster(k, new Color(0.3f, 0.3f, 0.26f), false, 7);
            GameObject dump = Place("Dumpster", covers, k, new Vector3(34.6f, 0f, 1.2f), 2f);
            Box(dump, new Vector3(0f, 0.68f, 0f), new Vector3(2.1f, 1.36f, 1.25f));

            k = Kit();
            CityProps.BrokenWall(k, 3.2f, 2.1f, 11);
            GameObject wall = Place("Broken wall", covers, k, new Vector3(40.6f, 0f, 1.05f), 3f);
            Box(wall, new Vector3(0f, 0.85f, 0f), new Vector3(3f, 1.7f, 0.4f));
            // Barriers left on the road edge (scenery).
            foreach (float x in new[] { 31.6f, 33.65f, 75.6f })
            {
                k = Kit();
                CityProps.JerseyBarrier(k, 2f, new Color(0.85f, 0.85f, 0.82f));
                GameObject bar = Place("Barrier", s, k, new Vector3(x, RoadY, 2.3f), (float)rng.NextDouble() * 10f - 5f, key: "barrier");
                Box(bar, new Vector3(0f, 0.42f, 0f), new Vector3(2f, 0.84f, 0.6f));
            }
            k = Kit();
            CityProps.TyreStack(k, 4, 3);
            Place("Tyres", covers, k, new Vector3(43.2f, 0f, 1.2f));

            Car(covers, "Van wreck", CarKind.Van, new Color(0.62f, 0.6f, 0.55f), new Vector3(46.4f, 0f, 1.55f), -3f, 102);

            k = Kit();
            CityProps.ConcreteBlock(k, new Vector3(1.6f, 1.25f, 0.9f), 1);
            GameObject b1 = Place("Block", covers, k, new Vector3(51.0f, 0f, 1.05f));
            Box(b1, new Vector3(0f, 0.62f, 0f), new Vector3(1.6f, 1.25f, 0.9f));
            k = Kit();
            CityProps.ConcreteBlock(k, new Vector3(1.6f, 1.25f, 0.9f), 2);
            GameObject b2 = Place("Block", covers, k, new Vector3(51.8f, 1.25f, 1.08f), 6f);
            Box(b2, new Vector3(0f, 0.62f, 0f), new Vector3(1.6f, 1.25f, 0.9f));
            k = Kit();
            CityProps.ConcreteBlock(k, new Vector3(1.6f, 1.25f, 0.9f), 3);
            GameObject b3 = Place("Block", covers, k, new Vector3(52.6f, 0f, 1.05f), -5f);
            Box(b3, new Vector3(0f, 0.62f, 0f), new Vector3(1.6f, 1.25f, 0.9f));

            // The dead bus, half on the pavement: long, tall cover.
            var busParts = new VehicleParts();
            k = Kit();
            CityVehicles.Bus(k, new Color(0.6f, 0.56f, 0.42f), 4, busParts);
            GameObject bus = Place("Bus wreck", covers, k, new Vector3(59.2f, RoadY + 0.05f, 2.7f), 1.5f);
            Wheels(bus.transform, busParts, true, true);
            Box(bus, new Vector3(0f, 1.55f, 0f), new Vector3(11f, 3.1f, 2.5f));

            Car(covers, "Pickup wreck", CarKind.Pickup, new Color(0.35f, 0.38f, 0.34f), new Vector3(67.4f, 0f, 1.5f), 178f, 103);

            k = Kit();
            Container(k, new Color(0.35f, 0.22f, 0.18f), 6);
            GameObject cont = Place("Container", covers, k, new Vector3(73.2f, 0f, 1.75f), -2f);
            Box(cont, new Vector3(0f, 1.3f, 0f), new Vector3(6.06f, 2.6f, 2.44f));

            // Parked wrecks on the far kerb (scenery; the truck's far lane clears them).
            Car(s, "Far sedan", CarKind.Sedan, new Color(0.3f, 0.32f, 0.36f), new Vector3(30.5f, RoadY, 10.55f), 181f, 104);
            Car(s, "Far hatch", CarKind.Hatch, new Color(0.5f, 0.36f, 0.3f), new Vector3(55.5f, RoadY, 10.6f), 179f, 105);
            Car(s, "Far van", CarKind.Van, new Color(0.55f, 0.55f, 0.52f), new Vector3(86f, RoadY, 10.5f), 182f, 106);

            // Street lamps: near kerb, arms over the road; one dying.
            int n = 0;
            foreach (float x in new[] { 20.5f, 35.8f, 49.3f, 63.5f, 78f })
                StreetLamp(s, new Vector3(x, 0f, 1.75f), false, n++ == 2);
            foreach (float x in new[] { 27f, 56.5f, 84f })
                StreetLamp(s, new Vector3(x, 0f, 11.9f), true, false);

            // Intersection: a traffic signal on a span wire, blinking amber.
            k = Kit();
            CityProps.TrafficLight(k, true);
            GameObject signal = Place("Traffic signal", s, k, new Vector3(45f, 6.1f, 6.6f), 90f, isStatic: false);
            CableSwing(s, new Vector3(45f, 7.4f, 1.9f), new Vector3(45f, 7.4f, 11.8f), 0.9f, 0.025f);
            signal.AddComponent<WindSway>().Configure(Vector3.right, 3f, 0.6f);
            var amber = GlowCard("Signal amber", signal.transform, CityAssets.Glow("Amber", "Glow", new Color(1f, 0.55f, 0.1f) * 1.6f),
                signal.transform.position + new Vector3(-0.18f, 0.47f, 0f), Quaternion.Euler(0f, -90f, 0f), new Vector2(0.6f, 0.6f), Color.white);
            amber.gameObject.AddComponent<Blinker>().Configure(amber, null, 1.2f, 0.5f, 0f, new Color(1f, 0.55f, 0.1f) * 1.6f);
            foreach (float z in new[] { 1.9f, 11.8f })
            {
                k = Kit();
                CityProps.UtilityPole(k, 8f, out _, out _);
                Place("Signal pole", s, k, new Vector3(45f, z > 5f ? 0f : 0f, z), 90f);
            }

            // Poles with sagging cables along the far pavement.
            Vector3 prevTop = Vector3.zero;
            for (float x = 16f; x < 110f; x += 19f)
            {
                k = Kit();
                CityProps.UtilityPole(k, 9f, out Vector3 l, out Vector3 r);
                Vector3 at = new Vector3(x, 0f, 12.4f);
                Place("Pole", s, k, at, 90f, key: "street pole");
                Vector3 top = at + new Vector3(0f, 8.7f, 0f);
                if (x > 16f)
                {
                    CableSwing(s, prevTop + new Vector3(0, 0, -0.9f), top + new Vector3(0, 0, -0.9f), 1.4f, 0.022f);
                    CableSwing(s, prevTop + new Vector3(0, 0, 0.9f), top + new Vector3(0, 0, 0.9f), 1.6f, 0.022f);
                }
                prevTop = top;
            }

            // Foreground silhouettes (between the camera and the hero): a bollard row, a sign, a bin.
            for (float x = 24f; x < 80f; x += 13.5f)
            {
                k = Kit();
                k.Tint = Color.white;
                k.Cylinder(Vector3.zero, new Vector3(0, 0.9f, 0), 0.11f, 10, (int)Mat.ConcreteDark);
                Place("Bollard", s, k, new Vector3(x, 0f, -2.4f), key: "bollard", castShadows: false);
            }
            k = Kit();
            k.Cylinder(Vector3.zero, new Vector3(0, 2.6f, 0), 0.04f, 6, (int)Mat.Metal);
            k.Tint = new Color(0.6f, 0.62f, 0.6f);
            k.BoxMinMax(new Vector3(-0.35f, 2.1f, -0.03f), new Vector3(0.35f, 2.65f, 0f), (int)Mat.Plaster, MeshKit.Faces.All);
            Place("Sign", s, k, new Vector3(41f, 0f, -2.8f), -8f, castShadows: false);

            k = Kit();
            CityProps.Debris(k, new Vector3(60f, 0f, 3f), 140, 23);
            Place("Street debris", s, k, new Vector3(48f, 0f, 0.2f), castShadows: false);
            k = Kit();
            CityProps.Debris(k, new Vector3(70f, 0f, 8f), 90, 24);
            Place("Road debris", s, k, new Vector3(48f, RoadY, 6.5f), castShadows: false);
            Grass(s, new[] { new Vector3(26f, 0f, 1.5f), new Vector3(33.4f, 0f, 1.45f), new Vector3(44.8f, 0f, 1.5f), new Vector3(57f, 0f, -0.2f),
                new Vector3(70.5f, 0f, 1.5f), new Vector3(38f, RoadY, 11.35f), new Vector3(64f, RoadY, 11.3f) });

        }

        private static void Car(Transform parent, string name, CarKind kind, Color paint, Vector3 position, float yaw, int seed)
        {
            var parts = new VehicleParts();
            var k = Kit();
            CityVehicles.Car(k, kind, paint, true, seed, parts);
            GameObject car = Place(name, parent, k, position, yaw);
            Wheels(car.transform, parts, true, false);
            Box(car, new Vector3(0f, parts.Size.y * 0.5f, 0f), new Vector3(parts.Size.x, parts.Size.y, parts.Size.z));
        }

        private static void Container(MeshKit k, Color paint, int seed)
        {
            k.Tint = paint; k.GroundY = 0f; k.GrimeHeight = 1.2f; k.Clean = 0.7f;
            float L = 6.06f, W = 2.44f, H = 2.6f;
            k.BoxMinMax(new Vector3(-L * 0.5f, 0.1f, -W * 0.5f), new Vector3(L * 0.5f, H, W * 0.5f), (int)Mat.Paint);
            // Corrugation.
            for (float x = -L * 0.5f + 0.1f; x < L * 0.5f; x += 0.28f)
                foreach (float z in new[] { -W * 0.5f - 0.04f, W * 0.5f })
                    k.BoxMinMax(new Vector3(x, 0.2f, z), new Vector3(x + 0.12f, H - 0.1f, z + 0.04f), (int)Mat.Paint);
            k.Tint = paint * 0.6f; k.Tint.a = 1f;
            k.BoxMinMax(new Vector3(-L * 0.5f - 0.02f, 0f, -W * 0.5f - 0.05f), new Vector3(L * 0.5f + 0.02f, 0.2f, W * 0.5f + 0.05f), (int)Mat.Paint, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(-L * 0.5f - 0.02f, H - 0.1f, -W * 0.5f - 0.05f), new Vector3(L * 0.5f + 0.02f, H + 0.02f, W * 0.5f + 0.05f), (int)Mat.Paint, MeshKit.Faces.All);
            // Door rods at one end.
            k.Tint = Color.white;
            foreach (float z in new[] { -0.8f, -0.3f, 0.3f, 0.8f })
                k.Cylinder(new Vector3(L * 0.5f + 0.04f, 0.25f, z), new Vector3(L * 0.5f + 0.04f, H - 0.15f, z), 0.025f, 6, (int)Mat.Rust);
            k.Clean = 1f; k.GrimeHeight = 2.2f;
        }

        private static void StreetLamp(Transform parent, Vector3 at, bool facingNear, bool dying)
        {
            var k = Kit();
            Vector3 head = CityProps.StreetLamp(k, 6.2f, !facingNear);
            GameObject lamp = Place("Street lamp", parent, k, at, facingNear ? 0f : 0f, key: facingNear ? "lamp far" : "lamp near");
            Vector3 headWorld = at + head;
            Color warm = new Color(1f, 0.66f, 0.36f);
            Light l = PointLight("Lamp light", lamp.transform, headWorld + Vector3.down * 0.3f, warm, 2.1f, 11f);
            var pool = GlowCard("Lamp pool", lamp.transform, CityAssets.Glow("Lamp pool", "Glow", warm * 0.55f),
                new Vector3(headWorld.x, (headWorld.z > 1.62f && headWorld.z < 11.5f ? RoadY : at.y) + 0.02f, headWorld.z), Quaternion.Euler(90f, 0f, 0f), new Vector2(7f, 6f),
                new Color(1f, 1f, 1f, 0.6f));
            var halo = GlowCard("Lamp halo", lamp.transform, CityAssets.Glow("Lamp halo", "Glow", warm * 1.2f), headWorld + new Vector3(0f, -0.1f, -0.1f),
                Quaternion.identity, new Vector2(1.6f, 1.2f), Color.white);
            var cone = GlowCone("Lamp cone", lamp.transform, CityAssets.Glow("Lamp cone", "Beam", warm * 0.45f, 1.1f), headWorld + Vector3.down * 0.1f,
                Quaternion.Euler(90f, 0f, 0f), 75f, 6f, Color.white);
            var f = l.gameObject.AddComponent<LampFlicker>();
            f.Configure(l, new Renderer[] { pool, halo, cone }, dying);
            if (dying)
            {
                var buzz = Sound(l.gameObject, CitySfx.Load("HumLoop"), 0.12f, 1.5f, 12f, true);
                SetRef(f, "buzz", buzz);
            }
        }

        // ------------------------------------------------------------------ the far side of the street

        private static void BuildFarSide()
        {
            Transform f = Group("Far side");
            var specs = new List<(float x, BuildingSpec spec)>
            {
                (-48f, new BuildingSpec { Width = 16f, Floors = 12, Style = BuildingStyle.Panel, Seed = 101, Tint = new Color(0.8f, 0.82f, 0.84f), Balconies = true }),
                (-31f, new BuildingSpec { Width = 13f, Floors = 6, Style = BuildingStyle.Brick, Seed = 102, Tint = new Color(0.85f, 0.8f, 0.78f), ShopFront = true }),
                (-17.5f, new BuildingSpec { Width = 15f, Floors = 9, Style = BuildingStyle.Plaster, Seed = 103, Tint = new Color(0.8f, 0.78f, 0.7f), Balconies = true }),
                (-2f, new BuildingSpec { Width = 18f, Floors = 10, Style = BuildingStyle.Panel, Seed = 104, Tint = new Color(0.76f, 0.79f, 0.8f) }),
                (16.5f, new BuildingSpec { Width = 14.5f, Floors = 9, Style = BuildingStyle.Panel, Seed = 105, Tint = new Color(0.84f, 0.84f, 0.8f), Balconies = true, ShopFront = true, Lit = 0.07f }),
                (31.5f, new BuildingSpec { Width = 10.5f, Floors = 5, Style = BuildingStyle.Plaster, Seed = 106, Tint = new Color(0.78f, 0.72f, 0.62f), ShopFront = true, FireEscape = true, FireEscapeOnLeft = true }),
                (48.5f, new BuildingSpec { Width = 14f, Floors = 7, Style = BuildingStyle.Brick, Seed = 107, Tint = new Color(0.8f, 0.74f, 0.7f), ShopFront = true, FireEscape = true }),
                (63f, new BuildingSpec { Width = 13f, Floors = 4, Style = BuildingStyle.Industrial, Seed = 108, Tint = new Color(0.7f, 0.72f, 0.72f), Bay = 3.8f, WindowWidth = 2.8f, WindowHeight = 2f, FloorHeight = 3.6f, Broken = 0.35f }),
                (76.5f, new BuildingSpec { Width = 16f, Floors = 12, Style = BuildingStyle.Panel, Seed = 109, Tint = new Color(0.82f, 0.8f, 0.78f), Balconies = true, ShopFront = true }),
                (93.5f, new BuildingSpec { Width = 15f, Floors = 3, Style = BuildingStyle.Plaster, Seed = 110, Tint = new Color(0.72f, 0.7f, 0.68f), ShopFront = true }),
                (109.5f, new BuildingSpec { Width = 18f, Floors = 3, Style = BuildingStyle.Panel, Seed = 111, Tint = new Color(0.78f, 0.8f, 0.82f), Balconies = true }),
            };
            foreach (var (x, spec) in specs)
            {
                spec.Depth = 16f;
                spec.Name = "Far building";
                var k = Kit();
                var extras = new BuildingExtras();
                CityBuildings.Build(k, spec, extras);
                GameObject b = Place("Far building", f, k, new Vector3(x, 0f, FarFrontZ));
                foreach (Vector3 sign in extras.SignLights)
                {
                    var card = GlowCard("Sign glow", b.transform, CityAssets.Glow("Sign", "Glow", new Color(0.4f, 0.8f, 0.75f) * 0.8f),
                        b.transform.TransformPoint(sign), Quaternion.identity, new Vector2(3.5f, 1.6f), new Color(1f, 1f, 1f, 0.5f));
                    card.gameObject.AddComponent<LampFlicker>().Configure(null, new Renderer[] { card }, true);
                }
            }
            // Scaffolding on the plaster block, a side street opening into depth at the crossing.
            var sk = Kit();
            CityProps.Scaffold(sk, 10f, 3, 3f, 4);
            Place("Scaffolding", f, sk, new Vector3(31.8f, 0f, FarFrontZ - 0.05f));
            var gap = Kit();
            gap.Tint = new Color(0.6f, 0.62f, 0.66f);
            gap.BoxMinMax(new Vector3(42f, RoadY - 0.3f, FarFrontZ), new Vector3(48.5f, RoadY, 70f), (int)Mat.Asphalt, MeshKit.Faces.Top);
            Place("Side street", f, gap, Vector3.zero, castShadows: false);
            StreetLamp(f, new Vector3(43f, 0f, 28f), true, false);
            StreetLamp(f, new Vector3(47.5f, 0f, 44f), true, false);
            var side = new BuildingSpec { Width = 26f, Depth = 6f, Floors = 8, Style = BuildingStyle.Panel, Seed = 120, Tint = new Color(0.75f, 0.77f, 0.8f), Name = "Side" };
            var k2 = Kit();
            CityBuildings.Build(k2, side, new BuildingExtras());
            Place("Side street end", f, k2, new Vector3(33f, 0f, 62f));
        }

        // ------------------------------------------------------------------ skyline

        private static void BuildSkyline()
        {
            Transform s = Group("Skyline");
            var rng = new System.Random(303);
            var tower = CityAssets.Unlit("Tower", "TowerAlbedo", new Color(0.21f, 0.23f, 0.27f), "WindowGrid", new Color(1.4f, 1.25f, 1.05f), 0.85f);
            var red = CityAssets.Glow("Aviation", "Glow", new Color(1f, 0.12f, 0.06f) * 2f);
            // Three rows of towers fading into the haze.
            for (int row = 0; row < 3; row++)
            {
                float z = 48f + row * 38f;
                for (float x = -70f; x < 540f;)
                {
                    float w = 14f + (float)rng.NextDouble() * 18f;
                    float h = 28f + (float)rng.NextDouble() * (40f + row * 35f);
                    float d = 14f + (float)rng.NextDouble() * 10f;
                    var k = new MeshKit(1);
                    CityProps.Tower(k, new Vector3(w, h, d), 900 + (int)x + row * 1000);
                    Mesh m = k.ToMesh("Tower", out _);
                    AssetDatabase.AddObjectToAsset(m, bank);
                    var go = new GameObject("Tower");
                    go.transform.SetParent(s, false);
                    go.transform.position = new Vector3(x + w * 0.5f, 0f, z + (float)rng.NextDouble() * 12f);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = tower;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                    if (h > 60f)
                    {
                        var card = GlowCard("Aviation light", go.transform, red, go.transform.position + new Vector3(0f, h + 3.2f, -d * 0.5f),
                            Quaternion.identity, new Vector2(2.2f, 2.2f), Color.white);
                        card.gameObject.AddComponent<Blinker>().Configure(card, null, 2.2f, 0.35f, (float)rng.NextDouble(), new Color(1f, 0.12f, 0.06f) * 2f);
                    }
                    x += w + 2f + (float)rng.NextDouble() * 10f;
                }
            }
            // Industry on the horizon: stacks with smoke, a gantry, the floodlit wall of a complex.
            for (int i = 0; i < 4; i++)
            {
                var k = Kit();
                float h = 55f + i * 9f;
                k.Tint = new Color(0.5f, 0.52f, 0.55f);
                k.Cylinder(Vector3.zero, new Vector3(0f, h, 0f), 3.2f, 2.1f, 14, (int)Mat.ConcreteDark);
                k.Tint = new Color(0.8f, 0.2f, 0.15f);
                for (float y = h - 8f; y < h; y += 4f)
                    k.Cylinder(new Vector3(0, y, 0), new Vector3(0, y + 1.6f, 0), 2.25f, 14, (int)Mat.Plaster, false);
                Vector3 at = new Vector3(-30f + i * 26f + (float)rng.NextDouble() * 8f, 0f, 150f + i * 6f);
                Place("Stack", s, k, at, castShadows: false);
                Smoke(s, at + new Vector3(0f, h + 1f, 0f), 2f + i * 0.4f);
                var card = GlowCard("Stack light", s, red, at + new Vector3(0f, h + 0.5f, -2.3f), Quaternion.identity, new Vector2(3f, 3f), Color.white);
                card.gameObject.AddComponent<Blinker>().Configure(card, null, 2.8f, 0.3f, i * 0.27f, new Color(1f, 0.12f, 0.06f) * 2f);
            }
            // Sky backdrop: haze lit from below by the city.
            var sky = CityAssets.Unlit("Sky", "SkyGradient", Color.white, null, Color.black, 0.05f);
            var sq = new GameObject("Sky");
            sq.transform.SetParent(s, false);
            sq.transform.position = new Vector3(70f, 70f, 240f);
            sq.transform.localScale = new Vector3(700f, 220f, 1f);
            sq.AddComponent<MeshFilter>().sharedMesh = QuadMesh(Vector2.one, Color.white);
            var sr = sq.AddComponent<MeshRenderer>();
            sr.sharedMaterial = sky;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Low haze bands between the rows (the city's own fog layers).
            var haze = CityAssets.Glow("Haze band", "Smoke", new Color(0.16f, 0.17f, 0.19f));
            for (int i = 0; i < 4; i++)
                GlowCard("Haze band", s, haze, new Vector3(70f, 6f + i * 3f, 40f + i * 30f), Quaternion.identity, new Vector2(420f, 30f),
                    new Color(1f, 1f, 1f, 0.6f));
        }

        private static void Smoke(Transform parent, Vector3 at, float scale)
        {
            var go = new GameObject("Smoke");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = 14f;
            main.startSpeed = 2.2f;
            main.startSize = new ParticleSystem.MinMaxCurve(6f * scale, 9f * scale);
            main.startColor = new Color(0.32f, 0.33f, 0.36f, 0.4f);
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var em = ps.emission;
            em.rateOverTime = 2.4f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 1.5f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-2.2f, -1.4f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = CityAssets.Particle("Smoke", "Smoke", false);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            main.prewarm = true;
            ps.Play();
        }
    }
}
