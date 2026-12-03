using System.Collections.Generic;
using UnityEngine;

namespace City.Building
{
    // Street furniture and clutter, each in its own local frame (origin on the ground, front towards -Z).
    public static class CityProps
    {
        public static void Dumpster(MeshKit k, Color paint, bool lidOpen, int seed)
        {
            var rng = new System.Random(seed);
            k.GroundY = 0f; k.GrimeHeight = 0.8f; k.Clean = 0.75f;
            k.Tint = paint;
            // Slightly tapered bin: wider at the top.
            var side = new List<Vector2> { new Vector2(-0.95f, 0.18f), new Vector2(0.95f, 0.18f), new Vector2(1.0f, 1.25f), new Vector2(-1.0f, 1.25f) };
            k.Prism(side, -0.55f, 0.6f, (int)Mat.Paint, (int)Mat.Paint);
            k.Tint = paint * 0.7f; k.Tint.a = 1f;
            for (float x = -0.7f; x <= 0.71f; x += 0.7f)
                k.BoxMinMax(new Vector3(x - 0.04f, 0.2f, -0.6f), new Vector3(x + 0.04f, 1.22f, -0.55f), (int)Mat.Paint);
            k.BoxMinMax(new Vector3(-1.05f, 1.18f, -0.62f), new Vector3(1.05f, 1.28f, 0.66f), (int)Mat.Paint, MeshKit.Faces.All);
            // Lid.
            k.Tint = Color.white;
            if (lidOpen)
            {
                k.Push(new Vector3(0f, 1.28f, 0.66f), Quaternion.Euler(-100f + (float)rng.NextDouble() * 20f, 0f, 0f));
                k.BoxMinMax(new Vector3(-1.0f, 0f, -1.25f), new Vector3(1.0f, 0.05f, 0f), (int)Mat.Rubber, MeshKit.Faces.All);
                k.Pop();
                k.Quad(new Vector3(-0.95f, 1.15f, -0.5f), new Vector3(-0.95f, 1.15f, 0.55f), new Vector3(0.95f, 1.15f, 0.55f), new Vector3(0.95f, 1.15f, -0.5f), Vector3.up, (int)Mat.Void);
            }
            else
                k.BoxMinMax(new Vector3(-1.0f, 1.28f, -0.6f), new Vector3(1.0f, 1.34f, 0.62f), (int)Mat.Rubber, MeshKit.Faces.All);
            // Castors.
            foreach (float x in new[] { -0.8f, 0.8f })
                foreach (float z in new[] { -0.4f, 0.45f })
                    k.Cylinder(new Vector3(x, 0.09f, z - 0.04f), new Vector3(x, 0.09f, z + 0.04f), 0.09f, 8, (int)Mat.Rubber);
            k.Clean = 1f; k.GrimeHeight = 2.2f;
        }

        public static void TrashBag(MeshKit k, float size, int seed)
        {
            var rng = new System.Random(seed);
            k.Tint = Color.white * (0.6f + 0.4f * (float)rng.NextDouble()); k.Tint.a = 1f;
            k.GroundY = 0f;
            float h = size * (0.7f + 0.3f * (float)rng.NextDouble());
            Lump(k, new Vector3(0f, 0f, 0f), size * 0.5f, h, (int)Mat.Rubber, rng);
            k.Cylinder(new Vector3(0, h, 0), new Vector3(0.03f, h + 0.12f, 0.02f), 0.05f, 0.02f, 6, (int)Mat.Rubber);
        }

        // A soft irregular blob (bags, sandbags, rubble): stacked frusta with jittered radii.
        public static void Lump(MeshKit k, Vector3 bottom, float radius, float height, int mat, System.Random rng)
        {
            int rings = 5;
            float prevR = radius * 0.7f, prevY = 0f;
            for (int i = 1; i <= rings; i++)
            {
                float t = i / (float)rings;
                float r = radius * Mathf.Sin(Mathf.Lerp(0.35f, 1f, t) * Mathf.PI) * (0.9f + 0.2f * (float)rng.NextDouble());
                if (i == rings) r = radius * 0.15f;
                float y = height * t;
                k.Cylinder(bottom + Vector3.up * prevY, bottom + Vector3.up * y, prevR, Mathf.Max(0.01f, r), 9, mat, i == 1, i == rings);
                prevR = r; prevY = y;
            }
        }

        public static void JerseyBarrier(MeshKit k, float length, Color tint)
        {
            k.Tint = tint; k.GroundY = 0f; k.GrimeHeight = 0.6f;
            var profile = new List<Vector2>
            {
                new Vector2(-0.3f, 0f), new Vector2(0.3f, 0f), new Vector2(0.3f, 0.08f), new Vector2(0.2f, 0.3f), new Vector2(0.09f, 0.8f),
                new Vector2(-0.09f, 0.8f), new Vector2(-0.2f, 0.3f), new Vector2(-0.3f, 0.08f)
            };
            // Profile is across Z; extrude along X by building it in a rotated frame.
            k.Push(Vector3.zero, Quaternion.Euler(0f, 90f, 0f));
            k.Prism(profile, -length * 0.5f, length * 0.5f, (int)Mat.Concrete, (int)Mat.Concrete);
            k.Pop();
            // Lifting slots and a chipped stripe.
            k.Tint = Color.white;
            k.BoxMinMax(new Vector3(-length * 0.5f + 0.2f, 0.04f, -0.31f), new Vector3(-length * 0.5f + 0.45f, 0.12f, 0.31f), (int)Mat.Void);
            k.BoxMinMax(new Vector3(length * 0.5f - 0.45f, 0.04f, -0.31f), new Vector3(length * 0.5f - 0.2f, 0.12f, 0.31f), (int)Mat.Void);
            k.Tint = new Color(0.85f, 0.85f, 0.8f);
            k.Box(new Vector3(0f, 0.55f, -0.145f), new Vector3(length * 0.6f, 0.08f, 0.01f), Quaternion.Euler(-12f, 0f, 0f), (int)Mat.Plaster);
            k.GrimeHeight = 2.2f;
        }

        // A stub of a demolished brick wall: jagged top, exposed rebar, rubble heaped at its foot.
        public static void BrokenWall(MeshKit k, float length, float height, int seed)
        {
            var rng = new System.Random(seed);
            k.GroundY = 0f; k.GrimeHeight = 1.2f; k.Tint = new Color(0.92f, 0.86f, 0.82f);
            float t = 0.38f;
            int steps = Mathf.Max(4, Mathf.RoundToInt(length / 0.35f));
            float w = length / steps;
            for (int i = 0; i < steps; i++)
            {
                float edge = Mathf.Min(i, steps - 1 - i) / (float)steps;
                float h = height * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(edge * 3f)) * (0.82f + 0.25f * (float)rng.NextDouble());
                k.BoxMinMax(new Vector3(-length * 0.5f + i * w, 0f, -t * 0.5f), new Vector3(-length * 0.5f + (i + 1) * w, h, t * 0.5f), (int)Mat.Brick,
                    MeshKit.Faces.All);
            }
            k.Tint = Color.white;
            for (int i = 0; i < 5; i++)
            {
                float x = -length * 0.4f + (float)rng.NextDouble() * length * 0.8f;
                k.Beam(new Vector3(x, height * 0.7f, 0f), new Vector3(x + 0.1f, height + 0.35f, 0.08f), 0.02f, (int)Mat.Rust);
            }
            for (int i = 0; i < 14; i++)
            {
                float x = -length * 0.6f + (float)rng.NextDouble() * length * 1.2f;
                float s = 0.12f + 0.28f * (float)rng.NextDouble();
                k.Tint = new Color(0.9f, 0.84f, 0.8f) * (0.7f + 0.3f * (float)rng.NextDouble()); k.Tint.a = 1f;
                k.Box(new Vector3(x, s * 0.35f, ((float)rng.NextDouble() - 0.3f) * 0.9f), new Vector3(s * 1.4f, s * 0.7f, s),
                    Quaternion.Euler((float)rng.NextDouble() * 30f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 30f), (int)Mat.Brick, MeshKit.Faces.All);
            }
            k.Tint = Color.white; k.GrimeHeight = 2.2f;
        }

        public static void ConcreteBlock(MeshKit k, Vector3 size, int seed)
        {
            var rng = new System.Random(seed);
            k.Tint = Color.white * (0.85f + 0.2f * (float)rng.NextDouble()); k.Tint.a = 1f;
            k.GroundY = 0f; k.GrimeHeight = 0.7f;
            k.Box(new Vector3(0f, size.y * 0.5f, 0f), size, Quaternion.Euler(0f, ((float)rng.NextDouble() - 0.5f) * 6f, 0f), (int)Mat.Concrete);
            // Rebar loops on top.
            k.Tint = Color.white;
            k.Beam(new Vector3(-size.x * 0.3f, size.y, 0f), new Vector3(-size.x * 0.3f, size.y + 0.12f, 0f), 0.02f, (int)Mat.Rust);
            k.Beam(new Vector3(size.x * 0.3f, size.y, 0f), new Vector3(size.x * 0.3f, size.y + 0.12f, 0f), 0.02f, (int)Mat.Rust);
            k.Beam(new Vector3(-size.x * 0.3f, size.y + 0.12f, 0f), new Vector3(size.x * 0.3f, size.y + 0.12f, 0f), 0.02f, (int)Mat.Rust);
            k.GrimeHeight = 2.2f;
        }

        // Street lamp: concrete post, curved arm, lamp head with a glowing lens (the light is added separately).
        public static Vector3 StreetLamp(MeshKit k, float height, bool armToBack)
        {
            k.Tint = Color.white; k.GroundY = 0f;
            k.Cylinder(new Vector3(0, 0, 0), new Vector3(0, height, 0), 0.13f, 0.08f, 10, (int)Mat.ConcreteDark);
            k.Cylinder(new Vector3(0, 0, 0), new Vector3(0, 0.9f, 0), 0.17f, 0.15f, 10, (int)Mat.ConcreteDark);
            float dir = armToBack ? 1f : -1f;
            Vector3 prev = new Vector3(0, height, 0);
            for (int i = 1; i <= 5; i++)
            {
                float t = i / 5f;
                Vector3 p = new Vector3(0, height + Mathf.Sin(t * Mathf.PI * 0.5f) * 0.45f, dir * t * 1.5f);
                k.Beam(prev, p, 0.07f, (int)Mat.Metal);
                prev = p;
            }
            Vector3 head = prev + new Vector3(0, -0.05f, dir * 0.25f);
            k.Box(head, new Vector3(0.32f, 0.16f, 0.7f), (int)Mat.Metal, MeshKit.Faces.All);
            k.Tint = new Color(1f, 0.75f, 0.45f);
            k.BoxMinMax(head + new Vector3(-0.12f, -0.1f, -0.28f), head + new Vector3(0.12f, -0.07f, 0.28f), (int)Mat.Headlight, MeshKit.Faces.All);
            k.Tint = Color.white;
            return head + Vector3.down * 0.15f;
        }

        public static Vector3 WallLamp(MeshKit k)
        {
            k.Tint = Color.white; k.GroundY = -10f;
            k.BoxMinMax(new Vector3(-0.08f, -0.08f, -0.06f), new Vector3(0.08f, 0.08f, 0f), (int)Mat.Metal);
            k.Beam(new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0.12f, -0.45f), 0.035f, (int)Mat.Metal);
            k.Cylinder(new Vector3(0f, 0.18f, -0.5f), new Vector3(0f, 0.02f, -0.5f), 0.05f, 0.2f, 12, (int)Mat.Metal, true, false);
            k.Tint = new Color(1f, 0.8f, 0.55f);
            k.Disc(new Vector3(0f, 0.02f, -0.5f), Vector3.down, Vector3.right, 0.16f, 12, (int)Mat.Headlight);
            k.Tint = Color.white;
            k.GroundY = 0f;
            return new Vector3(0f, -0.05f, -0.5f);
        }

        public static void UtilityPole(MeshKit k, float height, out Vector3 left, out Vector3 right)
        {
            k.Tint = new Color(0.8f, 0.78f, 0.75f); k.GroundY = 0f;
            k.Cylinder(Vector3.zero, new Vector3(0, height, 0), 0.16f, 0.12f, 10, (int)Mat.ConcreteDark);
            k.Tint = Color.white;
            float y = height - 0.5f;
            k.BoxMinMax(new Vector3(-0.06f, y - 0.06f, -1.1f), new Vector3(0.06f, y + 0.06f, 1.1f), (int)Mat.Metal, MeshKit.Faces.All);
            foreach (float z in new[] { -0.95f, -0.35f, 0.35f, 0.95f })
                k.Cylinder(new Vector3(0, y + 0.06f, z), new Vector3(0, y + 0.22f, z), 0.045f, 0.03f, 6, (int)Mat.Plaster);
            // Transformer can and a junction box.
            k.Cylinder(new Vector3(0.28f, y - 2.1f, 0f), new Vector3(0.28f, y - 1.2f, 0f), 0.24f, 10, (int)Mat.Metal);
            k.BoxMinMax(new Vector3(-0.15f, 1.6f, -0.32f), new Vector3(0.15f, 2.2f, -0.12f), (int)Mat.Metal, MeshKit.Faces.All);
            left = new Vector3(0f, y + 0.2f, -0.95f);
            right = new Vector3(0f, y + 0.2f, 0.95f);
        }

        // A hanging cable between two points, as a thin tube along a catenary.
        public static void Cable(MeshKit k, Vector3 a, Vector3 b, float sag, float thickness, int segments = 14)
        {
            k.Tint = Color.white;
            Vector3 prev = a;
            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
                k.Beam(prev, p, thickness, (int)Mat.Void);
                prev = p;
            }
        }

        public static void TrafficLight(MeshKit k, bool hanging)
        {
            k.Tint = Color.white; k.GroundY = 0f;
            if (!hanging)
                k.Cylinder(Vector3.zero, new Vector3(0, 3.2f, 0), 0.07f, 8, (int)Mat.Metal);
            Vector3 box = new Vector3(0, hanging ? 0f : 3.2f, -0.05f);
            k.BoxMinMax(box + new Vector3(-0.17f, 0f, -0.15f), box + new Vector3(0.17f, 0.95f, 0.15f), (int)Mat.Metal, MeshKit.Faces.All);
            for (int i = 0; i < 3; i++)
            {
                Vector3 c = box + new Vector3(0, 0.17f + i * 0.3f, -0.16f);
                k.Cylinder(c, c + new Vector3(0, 0.03f, -0.14f), 0.13f, 0.13f, 10, (int)Mat.Metal, false, false);
                // Dead lamps except a blinking amber added at runtime: lenses dark here.
                k.Disc(c, Vector3.back, Vector3.right, 0.1f, 10, (int)Mat.GlassDark);
            }
        }

        public static void BusStop(MeshKit k, int seed)
        {
            var rng = new System.Random(seed);
            k.Tint = Color.white; k.GroundY = 0f; k.Clean = 0.8f;
            float L = 3.6f, D = 1.4f, H = 2.4f;
            // Posts, roof, back panel (glass, half smashed), ad box, bench.
            foreach (float x in new[] { -L * 0.5f, L * 0.5f })
            {
                k.BoxMinMax(new Vector3(x - 0.05f, 0f, D - 0.1f), new Vector3(x + 0.05f, H, D), (int)Mat.Metal);
                k.BoxMinMax(new Vector3(x - 0.05f, 0f, 0f), new Vector3(x + 0.05f, H, 0.1f), (int)Mat.Metal);
            }
            k.Box(new Vector3(0f, H + 0.05f, D * 0.5f - 0.2f), new Vector3(L + 0.4f, 0.1f, D + 0.5f), Quaternion.Euler(4f, 0f, 0f), (int)Mat.Metal, MeshKit.Faces.All);
            // Back panel (towards the road): solid lower, glass upper with a hole.
            k.BoxMinMax(new Vector3(-L * 0.5f, 0.1f, D - 0.06f), new Vector3(L * 0.5f, 0.9f, D - 0.02f), (int)Mat.Metal, MeshKit.Faces.All);
            k.Quad(new Vector3(-L * 0.5f, 0.9f, D - 0.04f), new Vector3(-L * 0.5f, H, D - 0.04f), new Vector3(-1.2f, H, D - 0.04f), new Vector3(-1.2f, 0.9f, D - 0.04f),
                Vector3.back, (int)Mat.GlassDark);
            k.Quad(new Vector3(-L * 0.5f, 0.9f, D - 0.04f), new Vector3(-L * 0.5f, H, D - 0.04f), new Vector3(-1.2f, H, D - 0.04f), new Vector3(-1.2f, 0.9f, D - 0.04f),
                Vector3.forward, (int)Mat.GlassDark);
            // Double-sided ad box at the right end with a dim panel.
            k.BoxMinMax(new Vector3(-1.2f, 0.2f, D - 0.2f), new Vector3(L * 0.5f, H - 0.1f, D), (int)Mat.Metal, MeshKit.Faces.All);
            k.Tint = new Color(0.35f, 0.45f, 0.5f) * (0.18f + 0.12f * (float)rng.NextDouble());
            k.Quad(new Vector3(-1.1f, 0.35f, D - 0.205f), new Vector3(-1.1f, H - 0.25f, D - 0.205f), new Vector3(L * 0.5f - 0.1f, H - 0.25f, D - 0.205f),
                new Vector3(L * 0.5f - 0.1f, 0.35f, D - 0.205f), Vector3.back, (int)Mat.SignLight);
            k.Tint = Color.white;
            k.BoxMinMax(new Vector3(-1.6f, 0.45f, D - 0.55f), new Vector3(-0.1f, 0.5f, D - 0.25f), (int)Mat.Wood, MeshKit.Faces.All);
            foreach (float x in new[] { -1.4f, 0.1f })
                k.BoxMinMax(new Vector3(x - 0.03f, 0f, D - 0.4f), new Vector3(x + 0.03f, 0.45f, D - 0.3f), (int)Mat.Metal);
            // Sign pole at the kerb.
            k.Cylinder(new Vector3(-L * 0.5f - 0.6f, 0f, D + 0.3f), new Vector3(-L * 0.5f - 0.6f, 2.8f, D + 0.3f), 0.035f, 6, (int)Mat.Metal);
            k.Tint = new Color(0.7f, 0.72f, 0.7f);
            k.Cylinder(new Vector3(-L * 0.5f - 0.6f, 2.5f, D + 0.27f), new Vector3(-L * 0.5f - 0.6f, 2.5f, D + 0.33f), 0.25f, 14, (int)Mat.Plaster);
            k.Tint = Color.white;
            k.Clean = 1f;
        }

        public static void Fence(MeshKit k, float length, float height, bool bent, int seed)
        {
            var rng = new System.Random(seed);
            k.Tint = Color.white; k.GroundY = 0f;
            for (float x = 0f; x <= length + 0.01f; x += 2.4f)
                k.Cylinder(new Vector3(x, 0f, 0f), new Vector3(x, height, 0f), 0.04f, 6, (int)Mat.Rust);
            k.Beam(new Vector3(0f, height - 0.05f, 0f), new Vector3(length, height - 0.05f, 0f), 0.04f, (int)Mat.Rust);
            k.Beam(new Vector3(0f, 0.15f, 0f), new Vector3(length, 0.15f, 0f), 0.035f, (int)Mat.Rust);
            for (float x = 0.1f; x < length; x += 0.16f)
            {
                float lean = bent ? Mathf.Sin(x * 0.8f) * 0.15f * (float)rng.NextDouble() : 0f;
                k.Beam(new Vector3(x, 0.15f, 0f), new Vector3(x + lean * 0.3f, height - 0.05f, lean), 0.014f, (int)Mat.Rust);
            }
            // Razor wire coil on top: a chain of small loops.
            for (float x = 0f; x < length; x += 0.25f)
            {
                Vector3 c = new Vector3(x, height + 0.18f, 0f);
                k.Beam(c + new Vector3(0f, -0.15f, 0f), c + new Vector3(0.12f, 0f, -0.15f), 0.01f, (int)Mat.Metal);
                k.Beam(c + new Vector3(0.12f, 0f, -0.15f), c + new Vector3(0.25f, 0.12f, 0f), 0.01f, (int)Mat.Metal);
                k.Beam(c + new Vector3(0.25f, 0.12f, 0f), c + new Vector3(0.12f, 0f, 0.15f), 0.01f, (int)Mat.Metal);
            }
        }

        public static void Pipe(MeshKit k, Vector3 a, Vector3 b, float radius, Mat mat)
        {
            k.Tint = Color.white;
            k.Cylinder(a, b, radius, 12, (int)mat);
            Vector3 d = (b - a);
            float len = d.magnitude;
            for (float t = 0f; t <= len; t += 2.5f)
            {
                Vector3 p = a + d / len * t;
                k.Cylinder(p - d / len * 0.04f, p + d / len * 0.04f, radius * 1.18f, 12, (int)mat);
            }
        }

        public static void SecurityCameraBody(MeshKit k)
        {
            k.Tint = new Color(0.75f, 0.76f, 0.75f); k.GroundY = -10f;
            k.BoxMinMax(new Vector3(-0.09f, -0.09f, -0.05f), new Vector3(0.09f, 0.09f, 0.32f), (int)Mat.Plaster, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(-0.11f, 0.09f, -0.09f), new Vector3(0.11f, 0.12f, 0.35f), (int)Mat.Plaster, MeshKit.Faces.All);
            k.Tint = Color.white;
            k.Disc(new Vector3(0f, 0f, 0.322f), Vector3.forward, Vector3.right, 0.06f, 10, (int)Mat.GlassDark);
            k.GroundY = 0f;
        }

        public static void Loudspeaker(MeshKit k)
        {
            k.Tint = new Color(0.7f, 0.72f, 0.7f); k.GroundY = -10f;
            k.Cylinder(new Vector3(0, 0, 0), new Vector3(0, 0, 0.55f), 0.08f, 0.32f, 12, (int)Mat.Plaster, true, false);
            k.Tint = Color.white;
            k.Disc(new Vector3(0, 0, 0.5f), Vector3.back, Vector3.right, 0.3f, 12, (int)Mat.Void);
            k.Beam(new Vector3(0, 0.05f, 0.1f), new Vector3(0, 0.3f, -0.2f), 0.03f, (int)Mat.Metal);
            k.GroundY = 0f;
        }

        public static void Pallet(MeshKit k, int seed)
        {
            var rng = new System.Random(seed);
            k.Tint = Color.white * (0.8f + 0.3f * (float)rng.NextDouble()); k.Tint.a = 1f;
            for (int i = 0; i < 5; i++)
                k.BoxMinMax(new Vector3(-0.6f, 0.11f, -0.4f + i * 0.19f), new Vector3(0.6f, 0.13f, -0.31f + i * 0.19f), (int)Mat.Wood, MeshKit.Faces.All);
            foreach (float x in new[] { -0.55f, 0f, 0.55f })
                k.BoxMinMax(new Vector3(x - 0.05f, 0f, -0.4f), new Vector3(x + 0.05f, 0.11f, 0.4f), (int)Mat.Wood, MeshKit.Faces.All);
        }

        public static void Crate(MeshKit k, Vector3 size, int seed)
        {
            var rng = new System.Random(seed);
            k.Tint = Color.white * (0.75f + 0.3f * (float)rng.NextDouble()); k.Tint.a = 1f;
            k.Box(new Vector3(0, size.y * 0.5f, 0), size, (int)Mat.Wood, MeshKit.Faces.All);
            k.Tint *= 0.8f; k.Tint.a = 1f;
            foreach (float s in new[] { -1f, 1f })
                k.BoxMinMax(new Vector3(-size.x * 0.5f - 0.01f, size.y * 0.5f - 0.04f + s * size.y * 0.32f, -size.z * 0.5f - 0.01f),
                    new Vector3(size.x * 0.5f + 0.01f, size.y * 0.5f + 0.04f + s * size.y * 0.32f, size.z * 0.5f + 0.01f), (int)Mat.Wood);
        }

        public static void Barrel(MeshKit k, bool rusty)
        {
            k.Tint = rusty ? Color.white : new Color(0.35f, 0.4f, 0.45f); k.GroundY = 0f;
            Mat m = rusty ? Mat.Rust : Mat.Paint;
            k.Cylinder(Vector3.zero, new Vector3(0, 0.88f, 0), 0.29f, 14, (int)m);
            foreach (float y in new[] { 0.3f, 0.6f })
                k.Cylinder(new Vector3(0, y, 0), new Vector3(0, y + 0.03f, 0), 0.305f, 14, (int)m, false);
            k.Tint = Color.white;
        }

        public static void TyreStack(MeshKit k, int count, int seed)
        {
            var rng = new System.Random(seed);
            k.GroundY = 0f;
            for (int i = 0; i < count; i++)
            {
                Vector3 c = new Vector3(((float)rng.NextDouble() - 0.5f) * 0.12f, i * 0.2f, ((float)rng.NextDouble() - 0.5f) * 0.12f);
                k.Tint = Color.white;
                k.Cylinder(c, c + Vector3.up * 0.2f, 0.33f, 14, (int)Mat.Rubber, false);
                k.Cylinder(c + Vector3.up * 0.2f, c, 0.18f, 14, (int)Mat.Rubber, false);
                k.Ring(c + Vector3.up * 0.2f, Vector3.up, 0.18f, 0.33f, 14, (int)Mat.Rubber);
            }
        }

        public static void Debris(MeshKit k, Vector3 area, int pieces, int seed)
        {
            var rng = new System.Random(seed);
            k.GroundY = -1f;
            for (int i = 0; i < pieces; i++)
            {
                Vector3 p = new Vector3(((float)rng.NextDouble() - 0.5f) * area.x, 0f, ((float)rng.NextDouble() - 0.5f) * area.z);
                double kind = rng.NextDouble();
                k.Tint = Color.white * (0.6f + 0.5f * (float)rng.NextDouble()); k.Tint.a = 1f;
                if (kind < 0.45)
                {
                    // Concrete chunk.
                    float s = 0.08f + 0.22f * (float)rng.NextDouble();
                    k.Box(p + Vector3.up * s * 0.4f, new Vector3(s, s * 0.7f, s * 0.9f),
                        Quaternion.Euler((float)rng.NextDouble() * 40f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 40f), (int)Mat.Concrete, MeshKit.Faces.All);
                }
                else if (kind < 0.75)
                {
                    // Paper / cardboard sheet lying flat.
                    float s = 0.15f + 0.3f * (float)rng.NextDouble();
                    k.Tint = new Color(0.75f, 0.73f, 0.68f) * (0.6f + 0.4f * (float)rng.NextDouble()); k.Tint.a = 0.9f;
                    k.Box(p + Vector3.up * 0.006f, new Vector3(s, 0.006f, s * 0.75f), Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0), (int)Mat.Plaster, MeshKit.Faces.Top);
                }
                else if (kind < 0.88)
                {
                    // Bottle / can.
                    k.Cylinder(p + Vector3.up * 0.04f, p + new Vector3(0.18f, 0.04f, 0.05f), 0.035f, 6, (int)Mat.Metal);
                }
                else
                {
                    // Bent rebar / pipe offcut.
                    k.Beam(p + Vector3.up * 0.02f, p + new Vector3(0.6f * (float)rng.NextDouble() + 0.3f, 0.02f, 0.3f * ((float)rng.NextDouble() - 0.5f)), 0.02f, (int)Mat.Rust);
                }
            }
            k.GroundY = 0f;
            k.Tint = Color.white;
        }

        // Scaffolding against a facade: tubes, ledgers, planks, a net.
        public static void Scaffold(MeshKit k, float length, int levels, float levelHeight, int seed)
        {
            var rng = new System.Random(seed);
            k.Tint = Color.white; k.GroundY = 0f;
            float d = 1.1f;
            for (float x = 0f; x <= length + 0.01f; x += 2.0f)
                foreach (float z in new[] { -d, -0.1f })
                    k.Cylinder(new Vector3(x, 0f, z), new Vector3(x, levels * levelHeight + 1f, z), 0.025f, 6, (int)Mat.Metal, false);
            for (int l = 1; l <= levels; l++)
            {
                float y = l * levelHeight;
                foreach (float z in new[] { -d, -0.1f })
                {
                    k.Beam(new Vector3(0f, y, z), new Vector3(length, y, z), 0.05f, (int)Mat.Metal);
                    k.Beam(new Vector3(0f, y + 1f, z), new Vector3(length, y + 1f, z), 0.04f, (int)Mat.Metal);
                }
                for (float x = 0f; x < length - 0.1f; x += 2.0f)
                {
                    if (rng.NextDouble() < 0.15) continue;   // missing planks
                    k.Tint = Color.white * (0.7f + 0.4f * (float)rng.NextDouble()); k.Tint.a = 1f;
                    k.BoxMinMax(new Vector3(x + 0.02f, y + 0.02f, -d + 0.05f), new Vector3(x + 1.98f, y + 0.07f, -0.15f), (int)Mat.Wood, MeshKit.Faces.All);
                    k.Tint = Color.white;
                }
                // Diagonal braces.
                k.Beam(new Vector3(0f, y - levelHeight, -d), new Vector3(Mathf.Min(length, 2f), y, -d), 0.035f, (int)Mat.Metal);
            }
            k.Tint = Color.white;
        }

        public static void GrassTuft(MeshKit k, float size, int seed)
        {
            var rng = new System.Random(seed);
            k.Tint = Color.white;
            for (int i = 0; i < 3; i++)
            {
                float a = i * 60f + (float)rng.NextDouble() * 20f;
                k.Push(Vector3.zero, Quaternion.Euler(0f, a, 0f));
                k.Quad(new Vector3(-size * 0.5f, 0f, 0f), new Vector3(-size * 0.5f, size, 0f), new Vector3(size * 0.5f, size, 0f), new Vector3(size * 0.5f, 0f, 0f),
                    Vector3.back, 0);
                k.Quad(new Vector3(-size * 0.5f, 0f, 0f), new Vector3(-size * 0.5f, size, 0f), new Vector3(size * 0.5f, size, 0f), new Vector3(size * 0.5f, 0f, 0f),
                    Vector3.forward, 0);
                k.Pop();
            }
        }

        // Far city: a tower as a box with an emissive window-grid facade (unlit material, one draw). The
        // window grid tile is 8 columns × 32 floors: 24 m wide and ~102 m tall at 3 m bays and 3.2 m floors.
        public static void Tower(MeshKit k, Vector3 size, int seed)
        {
            var rng = new System.Random(seed);
            float w = size.x, h = size.y, d = size.z;
            k.Tint = Color.white * (0.7f + 0.35f * (float)rng.NextDouble()); k.Tint.a = 1f;
            k.UvScale = 1f / 24f;
            k.UvAspect = new Vector2(1f, 24f / 102.4f);
            k.UvOffset = new Vector2(Mathf.Round((float)rng.NextDouble() * 8f) / 8f, Mathf.Round((float)rng.NextDouble() * 32f) / 32f);
            k.Box(new Vector3(0f, h * 0.5f, 0f), size, 0, MeshKit.Faces.Front | MeshKit.Faces.Left | MeshKit.Faces.Right | MeshKit.Faces.Top);
            // Crown: a plant room and a mast with an aviation light point.
            k.UvOffset = new Vector2(0.01f, 0.99f);
            k.Box(new Vector3(0f, h + 1.5f, 0f), new Vector3(w * 0.5f, 3f, d * 0.5f), 0, MeshKit.Faces.NoBottom);
            k.UvScale = 0.35f;
            k.UvAspect = Vector2.one;
            k.UvOffset = Vector2.zero;
            k.Tint = Color.white;
        }
    }
}
