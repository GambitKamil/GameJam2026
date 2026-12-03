using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace City.Building
{
    public static partial class CityChapterBuilder
    {
        public const float DuctFloorY = 2.25f;
        private const float DuctStartX = -11.2f;
        private const float DuctMouthX = -4.4f;

        private static CityVentExit ventExit;
        private static Transform grate;
        private static Collider grateBlocker;

        // ------------------------------------------------------------------ ground

        private static void BuildGround()
        {
            Transform g = Group("Ground");
            // Alley floor: old asphalt, patched.
            var k = Kit();
            k.UvScale = 0.25f;
            k.BoxMinMax(new Vector3(-4.6f, -0.6f, -12f), new Vector3(17.5f, 0f, 2.7f), (int)Mat.Asphalt, MeshKit.Faces.Top);
            for (int i = 0; i < 4; i++)
            {
                float x = -2f + i * 4.7f;
                k.Tint = Color.white * (0.85f + 0.1f * i); k.Tint.a = 1f;
                k.BoxMinMax(new Vector3(x, 0f, -0.9f + i * 0.3f), new Vector3(x + 2.1f + i * 0.4f, 0.006f, 0.6f + i * 0.4f), (int)Mat.Asphalt, MeshKit.Faces.Top);
            }
            k.Tint = Color.white;
            Place("Alley floor", g, k, Vector3.zero);

            // Near pavement along the street.
            k = Kit();
            k.UvScale = 0.5f;
            k.BoxMinMax(new Vector3(17.5f, -0.6f, -12f), new Vector3(150f, 0f, 1.45f), (int)Mat.Sidewalk, MeshKit.Faces.Top);
            k.BoxMinMax(new Vector3(17.5f, -0.6f, 1.45f), new Vector3(150f, 0.02f, 1.62f), (int)Mat.ConcreteDark, MeshKit.Faces.Top | MeshKit.Faces.Back);
            Place("Near pavement", g, k, Vector3.zero);

            // Road and the far pavement.
            k = Kit();
            k.UvScale = 0.22f;
            k.BoxMinMax(new Vector3(-60f, RoadY - 0.5f, 1.62f), new Vector3(305f, RoadY, 11.5f), (int)Mat.Asphalt, MeshKit.Faces.Top);
            // Faded lane markings: dashed centre line, a stop line at the crossing.
            k.Tint = new Color(0.65f, 0.65f, 0.6f);
            for (float x = -58f; x < 168f; x += 6f)
                k.BoxMinMax(new Vector3(x, RoadY, 6.62f), new Vector3(x + 2.6f, RoadY + 0.004f, 6.78f), (int)Mat.Plaster, MeshKit.Faces.Top);
            for (float z = 2.2f; z < 11f; z += 0.9f)
                k.BoxMinMax(new Vector3(41.6f, RoadY, z), new Vector3(42.0f, RoadY + 0.004f, z + 0.5f), (int)Mat.Plaster, MeshKit.Faces.Top);
            k.Tint = Color.white;
            Place("Road", g, k, Vector3.zero, castShadows: false);
            k = Kit();
            k.UvScale = 0.5f;
            k.BoxMinMax(new Vector3(-60f, RoadY - 0.5f, 11.35f), new Vector3(170f, 0.02f, 11.5f), (int)Mat.ConcreteDark, MeshKit.Faces.Top | MeshKit.Faces.Front);
            k.BoxMinMax(new Vector3(-60f, -0.6f, 11.5f), new Vector3(170f, 0f, 15f), (int)Mat.Sidewalk, MeshKit.Faces.Top);
            Place("Far pavement", g, k, Vector3.zero, castShadows: false);

            // Walkable colliders: the hero's lane, and the road under it for anything that falls.
            SolidBox("Lane floor", g, new Vector3(56.5f, -0.5f, -0.5f), new Vector3(143f, 1f, 4f));
            SolidBox("Road floor", g, new Vector3(55f, RoadY - 0.5f, 6.5f), new Vector3(230f, 1f, 10f));

            // Puddles: mirror-dark irregular patches with rain rings on them.
            var rng = new System.Random(4);
            var spots = new[]
            {
                new Vector3(-1.5f, 0f, -0.5f), new Vector3(5.2f, 0f, 0.9f), new Vector3(11f, 0f, -0.9f), new Vector3(15.5f, 0f, 1.2f),
                new Vector3(24f, 0f, -0.6f), new Vector3(31.5f, 0f, 0.4f), new Vector3(38f, 0f, -1.1f), new Vector3(47f, 0f, 0.2f),
                new Vector3(55f, 0f, -0.7f), new Vector3(66f, 0f, 0.5f), new Vector3(73f, 0f, -0.4f),
                new Vector3(27f, RoadY, 3.2f), new Vector3(36f, RoadY, 9.4f), new Vector3(49f, RoadY, 4.4f), new Vector3(60f, RoadY, 7.6f),
                new Vector3(70f, RoadY, 3.4f), new Vector3(20f, RoadY, 8.1f), new Vector3(80f, RoadY, 5.6f)
            };
            k = Kit();
            foreach (Vector3 c in spots)
            {
                var poly = new List<Vector2>();
                float rx = 0.7f + 1.3f * (float)rng.NextDouble(), rz = 0.35f + 0.5f * (float)rng.NextDouble();
                for (int i = 0; i < 12; i++)
                {
                    float a = i / 12f * Mathf.PI * 2f;
                    float j = 0.75f + 0.35f * (float)rng.NextDouble();
                    poly.Add(new Vector2(c.x + Mathf.Cos(a) * rx * j, c.z + Mathf.Sin(a) * rz * j));
                }
                List<int> tris = MeshKit.Triangulate(poly);
                for (int i = 0; i < tris.Count; i += 3)
                {
                    Vector2 a = poly[tris[i]], b = poly[tris[i + 1]], d = poly[tris[i + 2]];
                    float y = c.y + 0.008f;
                    k.Triangle(new Vector3(a.x, y, a.y), new Vector3(b.x, y, b.y), new Vector3(d.x, y, d.y), Vector3.up, (int)Mat.Puddle);
                }
                puddles.Add(c + Vector3.up * 0.01f);
            }
            Place("Puddles", g, k, Vector3.zero, castShadows: false);
        }

        // ------------------------------------------------------------------ duct and alley

        private static void BuildVentAndAlley()
        {
            Transform a = Group("Alley");
            var rng = new System.Random(21);

            // Left block: the building the duct comes out of; its face is the alley's end wall.
            var left = new BuildingSpec
            {
                Name = "Block with the duct", Width = 22f, Depth = 14f, Floors = 9, Style = BuildingStyle.Panel, Seed = 3,
                Tint = new Color(0.82f, 0.84f, 0.86f), Balconies = true, ShopFront = false, Entrance = false, Lit = 0.03f, Clean = 0.85f
            };
            var extras = new BuildingExtras();
            var k = Kit();
            CityBuildings.Build(k, left, extras);
            Place("Block with the duct", a, k, new Vector3(-26.4f, 0f, 0.9f));
            SolidBox("End wall", a, new Vector3(-8f, 1.1f, 0f), new Vector3(7.2f, 2.2f, 3f));
            SolidBox("Duct back", a, new Vector3(DuctStartX - 0.3f, 2.8f, 0f), new Vector3(0.6f, 1.2f, 2f));

            BuildDuct(a);

            // Back wall of the alley: the rear of two buildings.
            var b = new BuildingSpec
            {
                Name = "Alley wall A", Width = 13.5f, Depth = 12f, Floors = 6, Style = BuildingStyle.Plaster, Seed = 8,
                Tint = new Color(0.78f, 0.76f, 0.72f), FireEscape = true, FireEscapeOnLeft = false, Entrance = false, Lit = 0.06f,
                Broken = 0.2f, Boarded = 0.15f, AirCon = true, Clean = 0.8f
            };
            k = Kit();
            extras = new BuildingExtras();
            CityBuildings.Build(k, b, extras);
            Place("Alley wall A", a, k, new Vector3(-4.6f, 0f, 2.45f));
            var c = new BuildingSpec
            {
                Name = "Alley wall B", Width = 8.6f, Depth = 12f, Floors = 5, Style = BuildingStyle.Brick, Seed = 12, Bay = 2.8f,
                Tint = new Color(0.9f, 0.85f, 0.82f), Entrance = true, Lit = 0.1f, Clean = 0.75f
            };
            k = Kit();
            var cx = new BuildingExtras();
            CityBuildings.Build(k, c, cx);
            Place("Alley wall B", a, k, new Vector3(8.9f, 0f, 2.7f));
            SolidBox("Alley back", a, new Vector3(6.5f, 3f, 2.9f), new Vector3(22.5f, 6f, 0.4f));

            // The back-door lamp: the only warm light in the alley.
            Vector3 door = new Vector3(8.9f, 0f, 2.7f) + cx.DoorCenter;
            k = Kit();
            Vector3 lens = CityProps.WallLamp(k);
            Vector3 lampAt = new Vector3(door.x, 3.05f, 2.7f);
            Place("Door lamp", a, k, lampAt, isStatic: true, castShadows: false);
            Light warm = PointLight("Door lamp light", a, lampAt + lens + Vector3.down * 0.1f, new Color(1f, 0.72f, 0.45f), 1.6f, 7.5f);
            var glowWarm = CityAssets.Glow("Lamp warm", "Glow", new Color(1f, 0.62f, 0.32f) * 0.9f);
            var pool = GlowCard("Door lamp pool", a, glowWarm, new Vector3(door.x, 0.02f, 1.2f), Quaternion.Euler(90f, 0f, 0f), new Vector2(5.5f, 3.4f),
                new Color(1f, 1f, 1f, 0.55f));
            var halo = GlowCard("Door lamp halo", a, glowWarm, lampAt + lens + new Vector3(0f, 0f, -0.15f), Quaternion.identity, new Vector2(1.2f, 1.2f),
                new Color(1f, 1f, 1f, 0.8f));
            var cone = GlowCone("Door lamp cone", a, CityAssets.Glow("Cone warm", "Beam", new Color(1f, 0.7f, 0.4f) * 0.35f, 1.6f),
                lampAt + lens, Quaternion.Euler(90f, 0f, 0f), 70f, 3f, Color.white);
            var flicker = warm.gameObject.AddComponent<LampFlicker>();
            flicker.Configure(warm, new Renderer[] { pool, halo, cone }, false);

            // A red emergency lamp high on the wall, blinking.
            var red = GlowCard("Alarm lamp", a, CityAssets.Glow("Red", "Glow", new Color(1f, 0.1f, 0.05f) * 1.4f), new Vector3(1.6f, 4.6f, 2.3f),
                Quaternion.identity, new Vector2(0.7f, 0.7f), Color.white);
            red.gameObject.AddComponent<Blinker>().Configure(red, null, 2.4f, 0.3f, 0.2f, new Color(1f, 0.1f, 0.05f) * 1.4f);
            k = Kit();
            k.Tint = Color.white;
            k.Cylinder(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, -0.14f), 0.09f, 10, (int)Mat.Metal);
            k.Tint = new Color(1f, 0.15f, 0.08f);
            k.Cylinder(new Vector3(0f, 0f, -0.14f), new Vector3(0f, 0f, -0.2f), 0.07f, 10, (int)Mat.Taillight);
            Place("Alarm lamp body", a, k, new Vector3(1.6f, 4.6f, 2.45f));

            // Dumpster, bags, pallets, the wreck at the mouth of the alley.
            k = Kit();
            CityProps.Dumpster(k, new Color(0.28f, 0.34f, 0.3f), true, 2);
            GameObject dumpster = Place("Dumpster", a, k, new Vector3(1.8f, 0f, 1.65f));
            Box(dumpster, new Vector3(0f, 0.65f, 0.02f), new Vector3(2.1f, 1.3f, 1.25f));
            for (int i = 0; i < 6; i++)
            {
                k = Kit();
                CityProps.TrashBag(k, 0.55f + 0.2f * (float)rng.NextDouble(), 30 + i);
                Place("Bag", a, k, new Vector3(0.2f + i * 0.75f + (float)rng.NextDouble() * 0.3f, 0f, 1.1f + (float)rng.NextDouble() * 0.6f),
                    (float)rng.NextDouble() * 360f);
            }
            for (int i = 0; i < 3; i++)
            {
                k = Kit();
                CityProps.Pallet(k, 40 + i);
                Place("Pallet", a, k, new Vector3(6.3f, 0.75f, 2.28f - i * 0.05f), Quaternion.Euler(-72f - i * 4f, 0f, 0f));
            }
            var hatchParts = new VehicleParts();
            k = Kit();
            CityVehicles.Car(k, CarKind.Hatch, new Color(0.42f, 0.47f, 0.52f), true, 9, hatchParts);
            GameObject wreck = Place("Wrecked hatchback", a, k, new Vector3(13.6f, 0f, 1.55f), 4f);
            Wheels(wreck.transform, hatchParts, true, false);
            Box(wreck, new Vector3(0f, 0.7f, 0f), new Vector3(3.9f, 1.4f, 1.7f));

            // Pipes along the back wall, a vertical drop with a valve.
            k = Kit();
            CityProps.Pipe(k, new Vector3(-4.5f, 3.4f, 2.22f), new Vector3(17.4f, 3.4f, 2.22f), 0.1f, Mat.Rust);
            CityProps.Pipe(k, new Vector3(-4.5f, 3.72f, 2.28f), new Vector3(17.4f, 3.72f, 2.28f), 0.055f, Mat.Metal);
            CityProps.Pipe(k, new Vector3(7.2f, 0f, 2.22f), new Vector3(7.2f, 3.4f, 2.22f), 0.1f, Mat.Rust);
            k.Cylinder(new Vector3(7.2f, 1.2f, 2.22f), new Vector3(7.2f, 1.2f, 1.95f), 0.03f, 6, (int)Mat.Metal);
            k.Ring(new Vector3(7.2f, 1.2f, 1.95f), Vector3.back, 0.12f, 0.16f, 12, (int)Mat.Rust);
            Place("Wall pipes", a, k, Vector3.zero);

            // Foreground: a bent fence and a pole, dark against the alley.
            k = Kit();
            CityProps.Fence(k, 4.8f, 1.35f, true, 5);
            Place("Foreground fence", a, k, new Vector3(9.4f, 0f, -3.4f), castShadows: false);
            k = Kit();
            CityProps.UtilityPole(k, 9f, out Vector3 poleL, out Vector3 poleR);
            Vector3 polePos = new Vector3(-1.2f, 0f, -3.4f);
            Place("Foreground pole", a, k, polePos, castShadows: false);

            // Cables across the alley (they sway in the wind).
            Transform cables = Group("Cables", a);
            CableSwing(cables, polePos + poleR, new Vector3(4f, 8.2f, 2.45f), 0.9f, 0.025f);
            CableSwing(cables, polePos + poleL, new Vector3(9.5f, 7.4f, 2.7f), 1.1f, 0.02f);
            CableSwing(cables, new Vector3(-4.6f, 6.5f, 2.45f), new Vector3(17.4f, 5.9f, 2.7f), 1.6f, 0.018f);
            CableSwing(cables, polePos + poleR + Vector3.down * 0.4f, new Vector3(-4.4f, 7.2f, 0.9f), 0.5f, 0.02f);

            k = Kit();
            CityProps.Debris(k, new Vector3(20f, 0f, 2.2f), 70, 17);
            Place("Alley debris", a, k, new Vector3(6.5f, 0f, 0.9f), castShadows: false);
            Grass(a, new[] { new Vector3(-3.6f, 0f, 2.2f), new Vector3(4.4f, 0f, 2.3f), new Vector3(10.5f, 0f, 2.5f), new Vector3(16.8f, 0f, 2.4f), new Vector3(0.8f, 0f, -1.5f) });
        }

        private static void BuildDuct(Transform parent)
        {
            Transform d = Group("Ventilation duct", parent);
            float x0 = DuctStartX, x1 = DuctMouthX, y0 = DuctFloorY - 0.05f, y1 = DuctFloorY + 1.25f, zb = 0.62f, zf = -0.62f;
            var k = Kit();
            k.GroundY = -2f;
            // Shell: floor, roof, back; the front is slatted so the hero shows through.
            k.BoxMinMax(new Vector3(x0, y0, zf), new Vector3(x1, y0 + 0.05f, zb), (int)Mat.Metal, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(x0, y1, zf), new Vector3(x1, y1 + 0.05f, zb), (int)Mat.Metal, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(x0, y0, zb), new Vector3(x1, y1 + 0.05f, zb + 0.05f), (int)Mat.Metal, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(x0, y0 - 0.02f, zf - 0.03f), new Vector3(x1, y0 + 0.14f, zf), (int)Mat.Rust, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(x0, y1 - 0.12f, zf - 0.03f), new Vector3(x1, y1 + 0.05f, zf), (int)Mat.Rust, MeshKit.Faces.All);
            for (float x = x0 + 0.2f; x < x1 - 0.1f; x += 0.38f)
                k.BoxMinMax(new Vector3(x, y0 + 0.14f, zf - 0.02f), new Vector3(x + 0.045f, y1 - 0.12f, zf + 0.01f), (int)Mat.Metal, MeshKit.Faces.All);
            // Joint bands and brackets to the wall.
            for (float x = x0 + 1.2f; x < x1; x += 1.6f)
            {
                k.BoxMinMax(new Vector3(x, y0 - 0.04f, zf - 0.05f), new Vector3(x + 0.08f, y1 + 0.09f, zb + 0.05f), (int)Mat.Rust, MeshKit.Faces.All);
                k.Beam(new Vector3(x + 0.04f, y0 - 0.04f, 0f), new Vector3(x + 0.04f, y0 - 0.7f, 0.9f), 0.06f, (int)Mat.Rust);
            }
            // Flange where it leaves the building.
            k.BoxMinMax(new Vector3(x0 - 0.12f, y0 - 0.12f, zf - 0.12f), new Vector3(x0, y1 + 0.17f, zb + 0.1f), (int)Mat.Rust, MeshKit.Faces.All);
            // Dust and a dead rat-sized lump inside, so the duct does not read empty.
            k.Tint = Color.white * 0.6f; k.Tint.a = 1f;
            k.BoxMinMax(new Vector3(x0 + 0.3f, y0 + 0.05f, -0.2f), new Vector3(x0 + 2.5f, y0 + 0.07f, 0.4f), (int)Mat.Concrete, MeshKit.Faces.Top);
            k.Tint = Color.white;
            Place("Duct", d, k, Vector3.zero);
            SolidBox("Duct floor", d, new Vector3((x0 + x1) * 0.5f, DuctFloorY - 0.25f, 0f), new Vector3(x1 - x0, 0.5f, 1.4f));

            // The grate at the mouth: its own object, it gets shoved out and falls.
            k = Kit();
            k.GroundY = -2f;
            float h = y1 - y0 - 0.02f, w = zb - zf - 0.04f;
            k.BoxMinMax(new Vector3(-0.03f, -h * 0.5f, -w * 0.5f), new Vector3(0.03f, -h * 0.5f + 0.06f, w * 0.5f), (int)Mat.Rust, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(-0.03f, h * 0.5f - 0.06f, -w * 0.5f), new Vector3(0.03f, h * 0.5f, w * 0.5f), (int)Mat.Rust, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(-0.03f, -h * 0.5f, -w * 0.5f), new Vector3(0.03f, h * 0.5f, -w * 0.5f + 0.06f), (int)Mat.Rust, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(-0.03f, -h * 0.5f, w * 0.5f - 0.06f), new Vector3(0.03f, h * 0.5f, w * 0.5f), (int)Mat.Rust, MeshKit.Faces.All);
            for (float y = -h * 0.5f + 0.12f; y < h * 0.5f - 0.08f; y += 0.1f)
                k.Box(new Vector3(0f, y, 0f), new Vector3(0.02f, 0.06f, w - 0.1f), Quaternion.Euler(0f, 0f, 35f), (int)Mat.Metal, MeshKit.Faces.All);
            GameObject g = Place("Duct grate", d, k, new Vector3(x1 + 0.02f, (y0 + y1) * 0.5f, 0f), isStatic: false);
            grate = g.transform;
            grateBlocker = SolidBox("Grate blocker", d, new Vector3(x1 - 0.05f, (y0 + y1) * 0.5f, 0f), new Vector3(0.1f, 1.2f, 1.3f));
            GameObjectUtility.SetStaticEditorFlags(grateBlocker.gameObject, 0);
            var src = Sound(g, null, 1f, 3f, 30f, false);
            src.spatialBlend = 0.6f;

            // Cold light through the grate onto the duct floor.
            SpotLight("Grate light", d, new Vector3(x1 + 0.8f, y1 + 0.2f, -0.4f), Quaternion.Euler(28f, -95f, 0f), new Color(0.62f, 0.72f, 0.86f), 2.2f,
                6f, 55f, LightShadows.None);

            ventExit = new GameObject("Vent exit").AddComponent<CityVentExit>();
            ventExit.transform.SetParent(d, false);
            SetRef(ventExit, "hero", hero);
            SetRef(ventExit, "grate", grate);
            SetRef(ventExit, "grateBlocker", grateBlocker);
            SetRef(ventExit, "grateSound", src);
            SetFloat(ventExit, "mouthX", x1);
        }

        private static void CableSwing(Transform parent, Vector3 a, Vector3 b, float sag, float thickness)
        {
            // Pivot on the chord so the sway is a swing around the line between the two anchors.
            var pivot = new GameObject("Cable").transform;
            pivot.SetParent(parent, false);
            pivot.position = a;
            pivot.rotation = Quaternion.LookRotation((b - a).normalized, Vector3.up);
            // Built in the pivot's frame with the sag pointing at world down.
            var k = Kit();
            Vector3 la = Vector3.zero, lb = pivot.InverseTransformPoint(b);
            Vector3 down = pivot.InverseTransformDirection(Vector3.down);
            Vector3 prev = la;
            for (int i = 1; i <= 14; i++)
            {
                float t = i / 14f;
                Vector3 p = Vector3.Lerp(la, lb, t) + down * (sag * 4f * t * (1f - t));
                k.Beam(prev, p, thickness, (int)Mat.Void);
                prev = p;
            }
            GameObject c = Place("Cable mesh", pivot, k, a, pivot.rotation, isStatic: false, castShadows: true);
            var sway = pivot.gameObject.AddComponent<WindSway>();
            sway.Configure(Vector3.forward, 2.2f + sag * 2f, 0.5f + 0.3f / Mathf.Max(0.3f, sag));
        }

        private static void Grass(Transform parent, IEnumerable<Vector3> spots)
        {
            var mat = GrassMaterial();
            int i = 0;
            foreach (Vector3 p in spots)
            {
                var k = new MeshKit(1);
                CityProps.GrassTuft(k, 0.45f + 0.1f * (i % 3), 60 + i);
                Mesh m = k.ToMesh("Grass", out _);
                AssetDatabase.AddObjectToAsset(m, bank);
                var go = new GameObject("Grass");
                go.transform.SetParent(parent, false);
                go.transform.position = p;
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.AddComponent<WindSway>().Configure(Vector3.forward, 7f, 1.1f);
                i++;
            }
        }

        private static Material GrassMaterial()
        {
            string path = CityAssets.MatDir + "/City Grass.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Legacy Shaders/Transparent/Cutout/Diffuse"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_MainTex", CityAssets.Texture("Grass"));
            m.SetColor("_Color", new Color(0.55f, 0.6f, 0.5f));
            m.SetFloat("_Cutoff", 0.4f);
            m.enableInstancing = true;
            return m;
        }

        // Wheels as their own objects (they turn on the moving vehicles; parked ones just sit on them).
        public static List<Transform> Wheels(Transform vehicle, VehicleParts parts, bool rusty, bool heavy)
        {
            var list = new List<Transform>();
            foreach (var w in parts.Wheels)
            {
                string key = $"wheel {w.radius:F2} {w.width:F2} {rusty} {heavy}";
                MeshKit k = null;
                if (!meshCache.ContainsKey(key))
                {
                    k = Kit();
                    CityVehicles.Wheel(k, w.radius, w.width, rusty, heavy);
                }
                GameObject g = Place("Wheel", vehicle, k, Vector3.zero, Quaternion.identity, vehicle.gameObject.isStatic, true, key);
                g.transform.localPosition = w.center;
                g.transform.localRotation = Quaternion.identity;
                if (w.center.y < w.radius * 0.95f)
                    g.transform.localScale = new Vector3(1f, w.center.y / w.radius, 1f);
                list.Add(g.transform);
            }
            return list;
        }
    }
}
