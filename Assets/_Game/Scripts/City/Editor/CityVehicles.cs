using System.Collections.Generic;
using UnityEngine;

namespace City.Building
{
    public enum CarKind { Sedan, Hatch, Van, Pickup }

    // Where the generated vehicle wants its moving parts and lights (local frame: front towards +X,
    // width across Z centred on 0, ground at y = 0).
    public sealed class VehicleParts
    {
        public readonly List<(Vector3 center, float radius, float width)> Wheels = new List<(Vector3, float, float)>();
        public readonly List<Vector3> Headlights = new List<Vector3>();
        public readonly List<Vector3> Taillights = new List<Vector3>();
        public Vector3 Searchlight;
        public Vector3 Beacon;
        public Vector3 Exhaust;
        public Vector3 CabDoor;
        public Vector3 RearDoor;
        public Vector3 Size;
    }

    public static class CityVehicles
    {
        // ------------------------------------------------------------------ cars

        public static void Car(MeshKit k, CarKind kind, Color paint, bool wrecked, int seed, VehicleParts parts)
        {
            var rng = new System.Random(seed);
            float L, W = 1.74f, wheelR = 0.31f;
            List<Vector2> body, glass;
            float frontAxle, rearAxle;
            switch (kind)
            {
                case CarKind.Hatch:
                    L = 3.9f; frontAxle = 1.25f; rearAxle = -1.2f;
                    body = Profile(L, new[] { (-1.95f, 0.3f), (1.92f, 0.3f), (1.97f, 0.55f), (1.9f, 0.76f), (0.95f, 0.9f), (-1.75f, 0.95f), (-1.95f, 0.8f) },
                        frontAxle, rearAxle, wheelR);
                    glass = new List<Vector2> { new Vector2(0.95f, 0.9f), new Vector2(0.2f, 1.4f), new Vector2(-1.55f, 1.42f), new Vector2(-1.82f, 0.95f) };
                    break;
                case CarKind.Van:
                    L = 4.7f; W = 1.9f; wheelR = 0.33f; frontAxle = 1.75f; rearAxle = -1.6f;
                    body = Profile(L, new[] { (-2.35f, 0.32f), (2.3f, 0.32f), (2.36f, 0.62f), (2.25f, 0.95f), (1.65f, 1.15f), (-2.3f, 1.2f), (-2.35f, 0.95f) },
                        frontAxle, rearAxle, wheelR);
                    glass = new List<Vector2> { new Vector2(1.65f, 1.15f), new Vector2(1.05f, 1.95f), new Vector2(-2.3f, 1.97f), new Vector2(-2.3f, 1.2f) };
                    break;
                case CarKind.Pickup:
                    L = 4.6f; W = 1.8f; wheelR = 0.34f; frontAxle = 1.55f; rearAxle = -1.45f;
                    body = Profile(L, new[] { (-2.3f, 0.36f), (2.25f, 0.36f), (2.3f, 0.62f), (2.2f, 0.9f), (0.9f, 1.0f), (-2.3f, 1.02f), (-2.32f, 0.7f) },
                        frontAxle, rearAxle, wheelR);
                    glass = new List<Vector2> { new Vector2(0.9f, 1.0f), new Vector2(0.35f, 1.55f), new Vector2(-0.55f, 1.56f), new Vector2(-0.6f, 1.0f) };
                    break;
                default:
                    L = 4.45f; frontAxle = 1.38f; rearAxle = -1.32f;
                    body = Profile(L, new[] { (-2.2f, 0.32f), (2.18f, 0.32f), (2.24f, 0.56f), (2.18f, 0.78f), (1.1f, 0.92f), (-1.45f, 0.95f), (-2.05f, 0.9f), (-2.22f, 0.72f) },
                        frontAxle, rearAxle, wheelR);
                    glass = new List<Vector2> { new Vector2(1.1f, 0.92f), new Vector2(0.4f, 1.4f), new Vector2(-0.75f, 1.42f), new Vector2(-1.45f, 0.95f) };
                    break;
            }
            parts.Size = new Vector3(L, glass[1].y, W);
            float hw = W * 0.5f;
            k.GroundY = 0f;
            k.GrimeHeight = 0.9f;
            k.Clean = wrecked ? 0.65f : 0.9f;
            k.Tint = paint;
            k.UvScale = 0.6f;
            k.Prism(body, -hw, hw, (int)Mat.Paint, (int)Mat.Paint);
            // Greenhouse: glass inset, painted pillars and roof on the outside.
            Mat glassMat = Mat.GlassDark;
            var inset = new List<Vector2>();
            foreach (Vector2 p in glass) inset.Add(p);
            k.Tint = Color.white;
            k.Prism(inset, -hw + 0.1f, hw - 0.1f, (int)glassMat, (int)glassMat);
            if (wrecked && rng.NextDouble() < 0.6)
            {
                // A smashed side window: the dark cabin shows.
                Vector2 a = glass[0], b = glass[1];
                k.Quad(new Vector3(Mathf.Lerp(a.x, b.x, 0.2f), a.y + 0.05f, -hw + 0.095f), new Vector3(Mathf.Lerp(a.x, b.x, 0.8f), b.y - 0.05f, -hw + 0.095f),
                    new Vector3(glass[2].x + 0.15f, glass[2].y - 0.05f, -hw + 0.095f), new Vector3(glass[3].x + 0.1f, glass[3].y + 0.05f, -hw + 0.095f),
                    Vector3.back, (int)Mat.Void);
            }
            k.Tint = paint;
            float roofY = Mathf.Max(glass[1].y, glass[2].y);
            k.BoxMinMax(new Vector3(glass[2].x - 0.05f, roofY - 0.04f, -hw + 0.06f), new Vector3(glass[1].x + 0.05f, roofY + 0.03f, hw - 0.06f),
                (int)Mat.Paint, MeshKit.Faces.All);
            foreach (float side in new[] { -1f, 1f })
            {
                float z = side * (hw - 0.07f);
                k.Beam(new Vector3(glass[0].x, glass[0].y, z), new Vector3(glass[1].x, glass[1].y, z), 0.07f, (int)Mat.Paint);
                k.Beam(new Vector3(glass[3].x, glass[3].y, z), new Vector3(glass[2].x, glass[2].y, z), 0.09f, (int)Mat.Paint);
                float bx = Mathf.Lerp(glass[0].x, glass[3].x, 0.48f);
                k.Beam(new Vector3(bx, (glass[0].y + glass[3].y) * 0.5f, z), new Vector3(bx, roofY, z), 0.07f, (int)Mat.Paint);
                // Mirror.
                k.BoxMinMax(new Vector3(glass[0].x - 0.1f, glass[0].y + 0.02f, side * hw - (side < 0 ? 0.16f : 0f)),
                    new Vector3(glass[0].x + 0.05f, glass[0].y + 0.15f, side * hw + (side > 0 ? 0.16f : 0f)), (int)Mat.Paint, MeshKit.Faces.All);
                // Handles and a door seam.
                k.BoxMinMax(new Vector3(bx + 0.25f, 0.78f, side * (hw + 0.01f) - 0.01f), new Vector3(bx + 0.42f, 0.81f, side * (hw + 0.01f) + 0.01f), (int)Mat.Chrome);
                k.BoxMinMax(new Vector3(bx - 0.01f, 0.36f, side * (hw + 0.004f) - 0.004f), new Vector3(bx + 0.01f, 0.9f, side * (hw + 0.004f) + 0.004f), (int)Mat.Void);
            }
            // Bumpers, lights, plate.
            k.Tint = Color.white;
            k.BoxMinMax(new Vector3(L * 0.5f - 0.08f, 0.3f, -hw + 0.02f), new Vector3(L * 0.5f + 0.06f, 0.48f, hw - 0.02f), (int)(wrecked ? Mat.Rust : Mat.Chrome));
            k.BoxMinMax(new Vector3(-L * 0.5f - 0.06f, 0.3f, -hw + 0.02f), new Vector3(-L * 0.5f + 0.08f, 0.48f, hw - 0.02f), (int)(wrecked ? Mat.Rust : Mat.Chrome));
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 head = new Vector3(L * 0.5f - 0.02f, 0.64f, side * (hw - 0.28f));
                k.BoxMinMax(head + new Vector3(-0.04f, -0.07f, -0.2f), head + new Vector3(0.04f, 0.07f, 0.2f), (int)(wrecked ? Mat.GlassDark : Mat.Headlight));
                Vector3 tail = new Vector3(-L * 0.5f + 0.02f, 0.68f, side * (hw - 0.22f));
                k.BoxMinMax(tail + new Vector3(-0.04f, -0.07f, -0.14f), tail + new Vector3(0.04f, 0.07f, 0.14f), (int)(wrecked ? Mat.Rust : Mat.Taillight));
                parts.Headlights.Add(head + Vector3.right * 0.06f);
                parts.Taillights.Add(tail - Vector3.right * 0.06f);
            }
            k.BoxMinMax(new Vector3(-L * 0.5f - 0.05f, 0.52f, -0.26f), new Vector3(-L * 0.5f, 0.64f, 0.26f), (int)Mat.Plaster);
            // Underside shadow slab so the car sits on the ground.
            k.BoxMinMax(new Vector3(-L * 0.5f + 0.2f, 0.12f, -hw + 0.12f), new Vector3(L * 0.5f - 0.2f, 0.3f, hw - 0.12f), (int)Mat.Void, MeshKit.Faces.All);
            if (kind == CarKind.Pickup)
            {
                // Open bed: a dark tub behind the cab.
                k.BoxMinMax(new Vector3(-2.25f, 0.62f, -hw + 0.08f), new Vector3(-0.65f, 1.02f, hw - 0.08f), (int)Mat.Void, MeshKit.Faces.Top);
            }
            foreach (float ax in new[] { frontAxle, rearAxle })
                foreach (float side in new[] { -1f, 1f })
                {
                    bool flat = wrecked && rng.NextDouble() < 0.35;
                    parts.Wheels.Add((new Vector3(ax, flat ? wheelR * 0.82f : wheelR, side * (hw - 0.13f)), wheelR, 0.21f));
                }
            k.UvScale = 0.35f;
            k.Clean = 1f;
            k.GrimeHeight = 2.2f;
        }

        private static int FrontIndex(List<Vector2> body)
        {
            int best = 0;
            for (int i = 1; i < body.Count; i++) if (body[i].x > body[best].x) best = i;
            return best;
        }

        // A side profile from its outline corners (rear-bottom first, counter-clockwise), with semicircular
        // wheel arches cut into the bottom edge.
        private static List<Vector2> Profile(float length, (float x, float y)[] outline, float frontAxle, float rearAxle, float wheelR)
        {
            var list = new List<Vector2>();
            Vector2 start = new Vector2(outline[0].x, outline[0].y);
            Vector2 end = new Vector2(outline[1].x, outline[1].y);
            list.Add(start);
            float archR = wheelR + 0.05f;
            foreach (float ax in new[] { rearAxle, frontAxle })
            {
                const int seg = 9;
                for (int i = 0; i <= seg; i++)
                {
                    float t = Mathf.PI - i / (float)seg * Mathf.PI;
                    list.Add(new Vector2(ax + Mathf.Cos(t) * archR, start.y + Mathf.Sin(t) * archR));
                }
            }
            list.Add(end);
            for (int i = 2; i < outline.Length; i++)
                list.Add(new Vector2(outline[i].x, outline[i].y));
            return list;
        }

        // ------------------------------------------------------------------ wheel

        // A tyre with tread blocks, sidewalls and a dished rim; axle along Z, centred on the origin.
        public static void Wheel(MeshKit k, float radius, float width, bool rusty, bool heavy)
        {
            int seg = heavy ? 22 : 16;
            float hw = width * 0.5f;
            k.Tint = Color.white;
            k.Clean = 1f;
            k.GroundY = -10f;
            k.Cylinder(new Vector3(0, 0, -hw), new Vector3(0, 0, hw), radius, radius, seg, (int)Mat.Rubber, false, false);
            k.Ring(new Vector3(0, 0, -hw), Vector3.back, radius * 0.62f, radius, seg, (int)Mat.Rubber);
            k.Ring(new Vector3(0, 0, hw), Vector3.forward, radius * 0.62f, radius, seg, (int)Mat.Rubber);
            // Tread lugs so the spin reads.
            int lugs = heavy ? 18 : 14;
            for (int i = 0; i < lugs; i++)
            {
                float a = i / (float)lugs * 360f;
                k.Push(Vector3.zero, Quaternion.Euler(0f, 0f, a));
                if (heavy)
                {
                    k.Box(new Vector3(radius + 0.012f, 0f, -hw * 0.5f), new Vector3(0.03f, radius * 0.14f, hw * 0.9f), Quaternion.Euler(0, 0, 18f), (int)Mat.Rubber, MeshKit.Faces.All);
                    k.Box(new Vector3(radius + 0.012f, 0f, hw * 0.5f), new Vector3(0.03f, radius * 0.14f, hw * 0.9f), Quaternion.Euler(0, 0, -18f), (int)Mat.Rubber, MeshKit.Faces.All);
                }
                else
                    k.Box(new Vector3(radius + 0.006f, 0f, 0f), new Vector3(0.014f, radius * 0.12f, width * 0.86f), (int)Mat.Rubber, MeshKit.Faces.All);
                k.Pop();
            }
            Mat rim = rusty ? Mat.Rust : heavy ? Mat.Metal : Mat.Chrome;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 n = side < 0 ? Vector3.back : Vector3.forward;
                float face = side * (hw - 0.03f);
                k.Cylinder(new Vector3(0, 0, face), new Vector3(0, 0, side * (hw + 0.002f)), radius * 0.62f, radius * 0.58f, seg, (int)rim, false, false);
                k.Disc(new Vector3(0, 0, face), n, Vector3.right, radius * 0.6f, seg, (int)rim);
                // Hub and nuts / spokes.
                k.Cylinder(new Vector3(0, 0, face), new Vector3(0, 0, face + side * 0.05f), radius * 0.2f, radius * 0.16f, 10, (int)Mat.Metal, false, true);
                int nuts = heavy ? 8 : 5;
                for (int i = 0; i < nuts; i++)
                {
                    float a = i / (float)nuts * Mathf.PI * 2f;
                    Vector3 p = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius * (heavy ? 0.3f : 0.36f);
                    if (heavy)
                        k.Cylinder(p + new Vector3(0, 0, face), p + new Vector3(0, 0, face + side * 0.035f), 0.022f, 6, (int)Mat.Chrome);
                    else
                        k.Box(p * 1.05f + new Vector3(0, 0, face + side * 0.012f), new Vector3(radius * 0.2f, 0.035f, 0.02f),
                            Quaternion.Euler(0, 0, a * Mathf.Rad2Deg), (int)Mat.Void, MeshKit.Faces.All);
                }
            }
            k.GroundY = 0f;
        }

        // ------------------------------------------------------------------ the patrol truck

        // A heavy cab-over-engine patrol truck: flat-fronted cab with a raked windscreen, big bumper with
        // round lamps, three axles (front + rear tandem), chassis rails, fuel tank, exhaust stack and a
        // box body. The roof carries a light bar and the searchlight turret (mounted by the scene builder).
        public static void PatrolTruck(MeshKit k, Color paint, VehicleParts parts)
        {
            float W = 2.5f, hw = W * 0.5f;
            float wheelR = 0.56f;
            float frontAxle = 2.95f, rear1 = -1.55f, rear2 = -2.95f;
            float cabRear = 1.95f, cabFront = 4.1f;
            k.GroundY = 0f;
            k.GrimeHeight = 1.6f;
            k.UvScale = 0.5f;
            k.Clean = 0.85f;
            Color dark = paint * 0.7f; dark.a = 1f;

            // Chassis rails, cross members.
            k.Tint = Color.white;
            foreach (float z in new[] { -0.45f, 0.45f })
                k.BoxMinMax(new Vector3(-4.1f, 0.72f, z - 0.08f), new Vector3(3.9f, 0.98f, z + 0.08f), (int)Mat.Metal, MeshKit.Faces.All);
            for (float x = -3.9f; x < 3.6f; x += 1.3f)
                k.BoxMinMax(new Vector3(x, 0.78f, -0.45f), new Vector3(x + 0.12f, 0.92f, 0.45f), (int)Mat.Metal);

            // Cab: side profile extruded across the width.
            var cab = new List<Vector2>
            {
                new Vector2(cabRear, 1.05f), new Vector2(cabFront, 1.05f), new Vector2(cabFront + 0.06f, 1.85f),
                new Vector2(cabFront - 0.12f, 2.95f), new Vector2(cabFront - 0.35f, 3.08f), new Vector2(cabRear, 3.1f)
            };
            k.Tint = paint;
            k.Prism(cab, -hw, hw, (int)Mat.Paint, (int)Mat.Paint);
            // Windscreen (split), side windows, door seams, sun visor.
            k.Tint = Color.white;
            Vector3 ws0 = new Vector3(cabFront + 0.065f, 1.95f, 0f), ws1 = new Vector3(cabFront - 0.1f, 2.85f, 0f);
            foreach (float side in new[] { -1f, 1f })
            {
                float z0 = side * 0.06f, z1 = side * (hw - 0.14f);
                k.Quad(new Vector3(ws0.x + 0.005f, ws0.y, z0), new Vector3(ws1.x + 0.005f, ws1.y, z0), new Vector3(ws1.x + 0.005f, ws1.y, z1),
                    new Vector3(ws0.x + 0.005f, ws0.y, z1), new Vector3(0.98f, 0.18f, 0f), (int)Mat.GlassDark);
                float sz = side * (hw + 0.004f);
                k.Quad(new Vector3(cabFront - 0.95f, 2.05f, sz), new Vector3(cabFront - 0.95f, 2.8f, sz), new Vector3(cabFront - 0.2f, 2.8f, sz),
                    new Vector3(cabFront - 0.12f, 2.05f, sz), side < 0 ? Vector3.back : Vector3.forward, (int)Mat.GlassDark);
                // Door outline.
                k.BoxMinMax(new Vector3(cabFront - 1.05f, 1.15f, sz - 0.005f), new Vector3(cabFront - 1.02f, 2.9f, sz + 0.005f), (int)Mat.Void);
                k.BoxMinMax(new Vector3(cabFront - 1.05f, 1.15f, sz - 0.005f), new Vector3(cabFront - 0.1f, 1.18f, sz + 0.005f), (int)Mat.Void);
                k.BoxMinMax(new Vector3(cabFront - 0.9f, 1.85f, sz - 0.02f), new Vector3(cabFront - 0.65f, 1.9f, sz + 0.02f), (int)Mat.Chrome);
                // Steps.
                k.BoxMinMax(new Vector3(cabFront - 0.95f, 0.55f, side * hw - 0.2f), new Vector3(cabFront - 0.25f, 0.6f, side * hw + 0.02f), (int)Mat.Metal, MeshKit.Faces.All);
                k.BoxMinMax(new Vector3(cabFront - 0.95f, 0.85f, side * hw - 0.2f), new Vector3(cabFront - 0.25f, 0.9f, side * hw + 0.02f), (int)Mat.Metal, MeshKit.Faces.All);
                // Mirror on its arm.
                Vector3 arm0 = new Vector3(cabFront - 0.1f, 2.5f, side * (hw - 0.05f)), arm1 = arm0 + new Vector3(0.15f, 0.1f, side * 0.35f);
                k.Beam(arm0, arm1, 0.035f, (int)Mat.Metal);
                k.BoxMinMax(arm1 + new Vector3(-0.04f, -0.25f, -0.1f), arm1 + new Vector3(0.04f, 0.2f, 0.1f), (int)Mat.Metal, MeshKit.Faces.All);
                parts.CabDoor = new Vector3(cabFront - 0.6f, 0f, side * (hw + 0.35f));
            }
            k.BoxMinMax(new Vector3(ws0.x - 0.03f, 1.9f, -0.03f), new Vector3(ws0.x + 0.08f, 2.9f, 0.03f), (int)Mat.Metal);   // centre post
            k.Tint = paint;
            k.Box(new Vector3(cabFront - 0.08f, 3.0f, 0f), new Vector3(0.45f, 0.06f, W - 0.1f), Quaternion.Euler(0, 0, -12f), (int)Mat.Paint, MeshKit.Faces.All);
            // Grille and the big bumper with round lamps.
            k.Tint = Color.white;
            for (float y = 1.2f; y < 1.8f; y += 0.12f)
                k.BoxMinMax(new Vector3(cabFront + 0.02f, y, -0.75f), new Vector3(cabFront + 0.09f, y + 0.06f, 0.75f), (int)Mat.Metal);
            k.Tint = dark;
            k.BoxMinMax(new Vector3(cabFront - 0.1f, 0.55f, -hw - 0.02f), new Vector3(cabFront + 0.32f, 1.02f, hw + 0.02f), (int)Mat.Paint, MeshKit.Faces.All);
            k.Tint = Color.white;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 lamp = new Vector3(cabFront + 0.32f, 0.8f, side * (hw - 0.38f));
                k.Cylinder(lamp - Vector3.right * 0.06f, lamp + Vector3.right * 0.02f, 0.16f, 14, (int)Mat.Chrome);
                k.Disc(lamp + Vector3.right * 0.021f, Vector3.right, Vector3.up, 0.13f, 14, (int)Mat.Headlight);
                parts.Headlights.Add(lamp + Vector3.right * 0.1f);
                // Indicator.
                k.BoxMinMax(lamp + new Vector3(0f, -0.05f, side * 0.22f - 0.06f), lamp + new Vector3(0.03f, 0.05f, side * 0.22f + 0.06f), (int)Mat.Taillight);
            }
            // Front mudguards over the front wheels.
            foreach (float side in new[] { -1f, 1f })
                MudGuard(k, new Vector3(frontAxle, 0f, side * (hw - 0.22f)), wheelR + 0.08f, 0.5f, dark);

            // Engine hump behind the cab, air filter and the exhaust stack.
            k.Tint = Color.white;
            k.BoxMinMax(new Vector3(cabRear - 0.55f, 1.0f, -0.6f), new Vector3(cabRear, 1.75f, 0.6f), (int)Mat.Metal);
            Vector3 stack = new Vector3(cabRear - 0.22f, 1.2f, hw - 0.25f);
            k.Cylinder(stack, stack + Vector3.up * 2.35f, 0.085f, 10, (int)Mat.Rust, false);
            k.Cylinder(stack + Vector3.up * 1.2f, stack + Vector3.up * 2.0f, 0.13f, 10, (int)Mat.Metal, true);
            parts.Exhaust = stack + Vector3.up * 2.4f;
            k.Cylinder(new Vector3(cabRear - 0.25f, 1.2f, -hw + 0.3f), new Vector3(cabRear - 0.25f, 2.3f, -hw + 0.3f), 0.2f, 12, (int)Mat.Metal);

            // Fuel tank and battery box on the rails.
            k.Cylinder(new Vector3(-0.2f, 0.75f, -hw + 0.25f), new Vector3(1.4f, 0.75f, -hw + 0.25f), 0.3f, 14, (int)Mat.Chrome);
            k.BoxMinMax(new Vector3(-0.3f, 0.45f, hw - 0.55f), new Vector3(0.9f, 1.0f, hw - 0.05f), (int)Mat.Metal, MeshKit.Faces.All);

            // Box body ("kung") with ribs, rear doors, a ladder and small barred windows.
            float bx0 = -4.15f, bx1 = 1.7f, by0 = 1.12f, by1 = 3.45f;
            k.Tint = paint;
            k.BoxMinMax(new Vector3(bx0, by0, -hw), new Vector3(bx1, by1, hw), (int)Mat.Paint, MeshKit.Faces.All);
            k.Tint = dark;
            k.BoxMinMax(new Vector3(bx0 - 0.04f, by1, -hw - 0.04f), new Vector3(bx1 + 0.04f, by1 + 0.08f, hw + 0.04f), (int)Mat.Paint, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(bx0 - 0.04f, by0 - 0.1f, -hw - 0.04f), new Vector3(bx1 + 0.04f, by0 + 0.05f, hw + 0.04f), (int)Mat.Paint, MeshKit.Faces.All);
            for (float x = bx0 + 0.45f; x < bx1 - 0.2f; x += 0.75f)
                foreach (float side in new[] { -1f, 1f })
                    k.BoxMinMax(new Vector3(x, by0, side * hw - 0.03f), new Vector3(x + 0.07f, by1, side * hw + 0.03f), (int)Mat.Paint);
            k.Tint = Color.white;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 win = new Vector3(0.6f, 2.55f, side * (hw + 0.005f));
                k.Quad(win + new Vector3(-0.35f, -0.25f, 0), win + new Vector3(-0.35f, 0.25f, 0), win + new Vector3(0.35f, 0.25f, 0), win + new Vector3(0.35f, -0.25f, 0),
                    side < 0 ? Vector3.back : Vector3.forward, (int)Mat.GlassDark);
                for (int i = 0; i < 4; i++)
                    k.BoxMinMax(win + new Vector3(-0.3f + i * 0.2f - 0.015f, -0.25f, -0.02f), win + new Vector3(-0.3f + i * 0.2f + 0.015f, 0.25f, 0.02f), (int)Mat.Metal);
            }
            // Rear: doors seam, hinges, handles, ladder, tail lights, bumper.
            k.BoxMinMax(new Vector3(bx0 - 0.02f, by0, -0.01f), new Vector3(bx0, by1, 0.01f), (int)Mat.Void);
            for (float y = by0 + 0.4f; y < by1; y += 0.8f)
                foreach (float z in new[] { -hw + 0.05f, hw - 0.05f })
                    k.BoxMinMax(new Vector3(bx0 - 0.05f, y, z - 0.04f), new Vector3(bx0, y + 0.12f, z + 0.04f), (int)Mat.Metal);
            k.BoxMinMax(new Vector3(bx0 - 0.08f, 2.0f, 0.1f), new Vector3(bx0, 2.05f, 0.45f), (int)Mat.Chrome);
            foreach (float z in new[] { -0.75f, -0.35f })
                k.Beam(new Vector3(bx0 - 0.06f, 0.5f, z), new Vector3(bx0 - 0.06f, by0, z), 0.04f, (int)Mat.Metal);
            for (float y = 0.6f; y < by0; y += 0.22f)
                k.Beam(new Vector3(bx0 - 0.06f, y, -0.75f), new Vector3(bx0 - 0.06f, y, -0.35f), 0.03f, (int)Mat.Metal);
            parts.RearDoor = new Vector3(bx0 - 0.6f, 0f, 0f);
            k.BoxMinMax(new Vector3(bx0 - 0.2f, 0.55f, -hw + 0.05f), new Vector3(bx0 + 0.15f, 0.72f, hw - 0.05f), (int)Mat.Metal, MeshKit.Faces.All);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 tail = new Vector3(bx0 - 0.21f, 0.64f, side * (hw - 0.25f));
                k.BoxMinMax(tail + new Vector3(-0.02f, -0.06f, -0.16f), tail + new Vector3(0.02f, 0.06f, 0.16f), (int)Mat.Taillight);
                parts.Taillights.Add(tail - Vector3.right * 0.05f);
                // Mud flaps and rear mudguards over the tandem.
                k.BoxMinMax(new Vector3(bx0 + 0.6f, 0.15f, side * (hw - 0.22f) - 0.25f), new Vector3(bx0 + 0.63f, 0.9f, side * (hw - 0.22f) + 0.25f), (int)Mat.Rubber, MeshKit.Faces.All);
                k.Tint = dark;
                k.BoxMinMax(new Vector3(rear2 - 0.75f, wheelR * 2f + 0.06f, side * (hw - 0.02f) - 0.55f), new Vector3(rear1 + 0.75f, wheelR * 2f + 0.12f, side * (hw - 0.02f) + 0.02f),
                    (int)Mat.Paint, MeshKit.Faces.All);
                k.Tint = Color.white;
            }

            // Roof: light bar, beacon, searchlight turret base (the lamp head is a separate pivot).
            k.Tint = Color.white;
            k.BoxMinMax(new Vector3(cabFront - 0.6f, 3.1f, -0.9f), new Vector3(cabFront - 0.35f, 3.22f, 0.9f), (int)Mat.Metal, MeshKit.Faces.All);
            for (int i = 0; i < 4; i++)
            {
                float z = -0.75f + i * 0.5f;
                k.BoxMinMax(new Vector3(cabFront - 0.36f, 3.12f, z - 0.15f), new Vector3(cabFront - 0.32f, 3.21f, z + 0.15f), (int)Mat.Headlight);
            }
            parts.Searchlight = new Vector3(cabRear + 0.55f, 3.1f, 0f);
            k.Cylinder(new Vector3(cabRear + 0.55f, 3.08f, 0f), new Vector3(cabRear + 0.55f, 3.3f, 0f), 0.26f, 0.22f, 14, (int)Mat.Metal);
            parts.Beacon = new Vector3(cabRear + 0.1f, 3.25f, -hw + 0.3f);
            k.Cylinder(new Vector3(cabRear + 0.1f, 3.1f, -hw + 0.3f), new Vector3(cabRear + 0.1f, 3.2f, -hw + 0.3f), 0.1f, 10, (int)Mat.Metal);
            k.Tint = new Color(0.8f, 0.1f, 0.06f);
            k.Cylinder(new Vector3(cabRear + 0.1f, 3.2f, -hw + 0.3f), new Vector3(cabRear + 0.1f, 3.38f, -hw + 0.3f), 0.085f, 0.07f, 10, (int)Mat.Taillight);
            k.Tint = Color.white;

            foreach (float ax in new[] { frontAxle, rear1, rear2 })
                foreach (float side in new[] { -1f, 1f })
                    parts.Wheels.Add((new Vector3(ax, wheelR, side * (hw - (ax == frontAxle ? 0.22f : 0.3f))), wheelR, ax == frontAxle ? 0.38f : 0.55f));
            parts.Size = new Vector3(8.6f, 3.45f, W);
            k.UvScale = 0.35f;
            k.Clean = 1f;
            k.GrimeHeight = 2.2f;
        }

        private static void MudGuard(MeshKit k, Vector3 axle, float radius, float width, Color tint)
        {
            k.Tint = tint;
            int seg = 7;
            for (int i = 0; i < seg; i++)
            {
                float a0 = Mathf.Lerp(20f, 160f, i / (float)seg) * Mathf.Deg2Rad, a1 = Mathf.Lerp(20f, 160f, (i + 1) / (float)seg) * Mathf.Deg2Rad;
                Vector3 p0 = axle + new Vector3(Mathf.Cos(a0) * radius, radius - 0.02f + Mathf.Sin(a0) * radius, 0f);
                Vector3 p1 = axle + new Vector3(Mathf.Cos(a1) * radius, radius - 0.02f + Mathf.Sin(a1) * radius, 0f);
                k.Beam(p0, p1, 0.04f, (int)Mat.Paint, width);
            }
            k.Tint = Color.white;
        }

        // The searchlight head: a drum with a lens at +Z (aim the transform's forward at the target).
        public static void SearchlightHead(MeshKit k)
        {
            k.Tint = Color.white;
            k.GroundY = -10f;
            // Yoke.
            k.BoxMinMax(new Vector3(-0.3f, -0.2f, -0.05f), new Vector3(-0.26f, 0.12f, 0.05f), (int)Mat.Metal, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(0.26f, -0.2f, -0.05f), new Vector3(0.3f, 0.12f, 0.05f), (int)Mat.Metal, MeshKit.Faces.All);
            k.Cylinder(new Vector3(0, 0, -0.28f), new Vector3(0, 0, 0.2f), 0.2f, 0.25f, 16, (int)Mat.Metal, true, false);
            k.Cylinder(new Vector3(0, 0, 0.2f), new Vector3(0, 0, 0.25f), 0.27f, 0.27f, 16, (int)Mat.Chrome, false, false);
            k.Disc(new Vector3(0, 0, 0.245f), Vector3.forward, Vector3.right, 0.24f, 16, (int)Mat.Headlight);
            for (int i = 0; i < 4; i++)
                k.Cylinder(new Vector3(0, 0, -0.25f + i * 0.08f), new Vector3(0, 0, -0.22f + i * 0.08f), 0.215f, 16, (int)Mat.Metal, false);
            k.GroundY = 0f;
        }

        // ------------------------------------------------------------------ bus

        public static void Bus(MeshKit k, Color paint, int seed, VehicleParts parts)
        {
            var rng = new System.Random(seed);
            float L = 11f, W = 2.5f, hw = W * 0.5f, wheelR = 0.5f;
            float frontAxle = 3.3f, rearAxle = -2.6f;
            k.GroundY = 0f; k.GrimeHeight = 1.4f; k.Clean = 0.6f; k.UvScale = 0.5f;
            var body = Profile(L, new[] { (-5.5f, 0.38f), (5.45f, 0.38f), (5.55f, 1.1f), (5.5f, 2.85f), (5.3f, 3.05f), (-5.4f, 3.05f), (-5.5f, 2.9f) },
                frontAxle, rearAxle, wheelR);
            k.Tint = paint;
            k.Prism(body, -hw, hw, (int)Mat.Paint, (int)Mat.Paint);
            k.Tint = Color.white;
            // Window band, some panes broken.
            foreach (float side in new[] { -1f, 1f })
            {
                float z = side * (hw + 0.005f);
                for (float x = -5.1f; x < 4.2f; x += 1.15f)
                {
                    bool broken = rng.NextDouble() < 0.35;
                    k.Quad(new Vector3(x, 1.75f, z), new Vector3(x, 2.75f, z), new Vector3(x + 1.0f, 2.75f, z), new Vector3(x + 1.0f, 1.75f, z),
                        side < 0 ? Vector3.back : Vector3.forward, broken ? (int)Mat.Void : (int)Mat.GlassDark);
                }
                // Doors.
                foreach (float dx in new[] { 4.3f, -0.4f })
                {
                    k.Quad(new Vector3(dx, 0.45f, z * 1.001f), new Vector3(dx, 2.75f, z * 1.001f), new Vector3(dx + 1.05f, 2.75f, z * 1.001f),
                        new Vector3(dx + 1.05f, 0.45f, z * 1.001f), side < 0 ? Vector3.back : Vector3.forward, (int)Mat.GlassDark);
                    k.BoxMinMax(new Vector3(dx + 0.5f, 0.45f, z - 0.01f), new Vector3(dx + 0.55f, 2.75f, z + 0.01f), (int)Mat.Metal);
                }
                k.Tint = paint * 0.6f; k.Tint.a = 1f;
                k.BoxMinMax(new Vector3(-5.5f, 1.15f, z - 0.01f), new Vector3(5.5f, 1.3f, z + 0.01f), (int)Mat.Paint);
                k.Tint = Color.white;
            }
            k.Quad(new Vector3(5.555f, 1.5f, -hw + 0.1f), new Vector3(5.5f, 2.8f, -hw + 0.1f), new Vector3(5.5f, 2.8f, hw - 0.1f), new Vector3(5.555f, 1.5f, hw - 0.1f),
                Vector3.right, (int)Mat.GlassDark);
            k.BoxMinMax(new Vector3(5.5f, 0.38f, -hw), new Vector3(5.65f, 0.7f, hw), (int)Mat.Rust);
            k.BoxMinMax(new Vector3(-5.65f, 0.38f, -hw), new Vector3(-5.5f, 0.7f, hw), (int)Mat.Rust);
            k.BoxMinMax(new Vector3(-L * 0.5f + 0.3f, 0.18f, -hw + 0.15f), new Vector3(L * 0.5f - 0.3f, 0.4f, hw - 0.15f), (int)Mat.Void, MeshKit.Faces.All);
            // Roof hatches.
            k.BoxMinMax(new Vector3(-2f, 3.05f, -0.4f), new Vector3(-1.2f, 3.15f, 0.4f), (int)Mat.Metal);
            k.BoxMinMax(new Vector3(1.5f, 3.05f, -0.4f), new Vector3(2.3f, 3.15f, 0.4f), (int)Mat.Metal);
            foreach (float ax in new[] { frontAxle, rearAxle })
                foreach (float side in new[] { -1f, 1f })
                    parts.Wheels.Add((new Vector3(ax, wheelR * (rng.NextDouble() < 0.5 ? 0.8f : 1f), side * (hw - 0.25f)), wheelR, 0.35f));
            parts.Size = new Vector3(L, 3.05f, W);
            k.Clean = 1f; k.UvScale = 0.35f; k.GrimeHeight = 2.2f;
        }
    }
}
