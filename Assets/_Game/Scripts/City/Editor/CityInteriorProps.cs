using UnityEngine;

namespace City.Building
{
    // Furniture and the things people left behind, for the abandoned apartment block. Local frames: origin on
    // the floor, front towards -Z (the camera).
    public static class CityInteriorProps
    {
        private static System.Random R(int seed) => new System.Random(seed);
        private static float F(System.Random r, float a, float b) => a + (b - a) * (float)r.NextDouble();

        public static void Sofa(MeshKit k, Color fabric, int seed)
        {
            var r = R(seed);
            k.Tint = fabric; k.GroundY = 0f; k.GrimeHeight = 0.5f; k.Clean = 0.8f;
            k.BoxMinMax(new Vector3(-1f, 0.12f, -0.42f), new Vector3(1f, 0.45f, 0.42f), (int)Mat.Fabric, MeshKit.Faces.All);       // base
            k.BoxMinMax(new Vector3(-1f, 0.45f, 0.18f), new Vector3(1f, 0.95f, 0.42f), (int)Mat.Fabric, MeshKit.Faces.All);       // back
            k.BoxMinMax(new Vector3(-1.12f, 0.12f, -0.42f), new Vector3(-0.95f, 0.68f, 0.42f), (int)Mat.Fabric, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(0.95f, 0.12f, -0.42f), new Vector3(1.12f, 0.68f, 0.42f), (int)Mat.Fabric, MeshKit.Faces.All);
            // Cushions, one tipped, a torn throw.
            k.Box(new Vector3(-0.48f, 0.52f, -0.08f), new Vector3(0.9f, 0.14f, 0.5f), Quaternion.Euler(0f, 0f, F(r, -3f, 3f)), (int)Mat.Fabric, MeshKit.Faces.All);
            k.Box(new Vector3(0.5f, 0.5f, -0.1f), new Vector3(0.88f, 0.14f, 0.5f), Quaternion.Euler(14f, F(r, -8f, 8f), 6f), (int)Mat.Fabric, MeshKit.Faces.All);
            k.Tint = fabric * 0.6f; k.Tint.a = 1f;
            k.Box(new Vector3(-0.3f, 0.78f, 0.12f), new Vector3(0.9f, 0.4f, 0.04f), Quaternion.Euler(20f, 0f, 8f), (int)Mat.Fabric, MeshKit.Faces.All);
            k.Tint = Color.white;
            foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -0.35f, 0.35f })
                    k.BoxMinMax(new Vector3(x - 0.04f, 0f, z - 0.04f), new Vector3(x + 0.04f, 0.12f, z + 0.04f), (int)Mat.Wood);
            k.Clean = 1f; k.GrimeHeight = 2.2f;
        }

        public static void Table(MeshKit k, Vector2 size, float height, int seed)
        {
            var r = R(seed);
            k.Tint = Color.white * F(r, 0.8f, 1.1f); k.Tint.a = 1f; k.GroundY = 0f;
            k.BoxMinMax(new Vector3(-size.x * 0.5f, height - 0.04f, -size.y * 0.5f), new Vector3(size.x * 0.5f, height, size.y * 0.5f), (int)Mat.Wood, MeshKit.Faces.All);
            foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f })
                    k.BoxMinMax(new Vector3(x * (size.x * 0.5f - 0.06f) - 0.025f, 0f, z * (size.y * 0.5f - 0.06f) - 0.025f),
                        new Vector3(x * (size.x * 0.5f - 0.06f) + 0.025f, height - 0.04f, z * (size.y * 0.5f - 0.06f) + 0.025f), (int)Mat.Wood);
            // Left in a hurry: a plate, cups, a newspaper.
            k.Tint = new Color(0.85f, 0.85f, 0.82f);
            k.Cylinder(new Vector3(-0.2f, height, 0.05f), new Vector3(-0.2f, height + 0.02f, 0.05f), 0.12f, 12, (int)Mat.Plaster);
            k.Cylinder(new Vector3(0.18f, height, -0.08f), new Vector3(0.18f, height + 0.09f, -0.08f), 0.04f, 10, (int)Mat.Plaster);
            k.Cylinder(new Vector3(0.32f, height + 0.04f, 0.12f), new Vector3(0.42f, height + 0.04f, 0.15f), 0.04f, 10, (int)Mat.Plaster);   // tipped cup
            k.Tint = new Color(0.7f, 0.68f, 0.62f);
            k.Box(new Vector3(0.05f, height + 0.005f, 0.15f), new Vector3(0.45f, 0.01f, 0.32f), Quaternion.Euler(0f, 18f, 0f), (int)Mat.Plaster, MeshKit.Faces.Top);
            k.Tint = Color.white;
        }

        public static void Chair(MeshKit k, bool fallen, int seed)
        {
            var r = R(seed);
            k.Tint = Color.white * F(r, 0.75f, 1.05f); k.Tint.a = 1f; k.GroundY = 0f;
            if (fallen) k.Push(new Vector3(0f, 0.22f, 0f), Quaternion.Euler(0f, F(r, 0f, 90f), 90f));
            k.BoxMinMax(new Vector3(-0.21f, 0.44f, -0.21f), new Vector3(0.21f, 0.48f, 0.21f), (int)Mat.Wood, MeshKit.Faces.All);
            foreach (float x in new[] { -0.18f, 0.18f }) foreach (float z in new[] { -0.18f, 0.18f })
                    k.BoxMinMax(new Vector3(x - 0.02f, 0f, z - 0.02f), new Vector3(x + 0.02f, 0.44f, z + 0.02f), (int)Mat.Wood);
            foreach (float x in new[] { -0.18f, 0.18f })
                k.BoxMinMax(new Vector3(x - 0.02f, 0.48f, 0.16f), new Vector3(x + 0.02f, 0.95f, 0.2f), (int)Mat.Wood);
            k.BoxMinMax(new Vector3(-0.2f, 0.75f, 0.16f), new Vector3(0.2f, 0.92f, 0.2f), (int)Mat.Wood, MeshKit.Faces.All);
            if (fallen) k.Pop();
            k.Tint = Color.white;
        }

        // An old CRT set on a low cabinet; returns the screen centre (local) — the screen faces -Z.
        public static Vector3 Television(MeshKit k, out Vector2 screen)
        {
            k.Tint = Color.white; k.GroundY = 0f;
            k.BoxMinMax(new Vector3(-0.55f, 0f, -0.25f), new Vector3(0.55f, 0.5f, 0.25f), (int)Mat.Wood, MeshKit.Faces.All);    // cabinet
            k.BoxMinMax(new Vector3(-0.5f, 0.06f, -0.255f), new Vector3(-0.02f, 0.44f, -0.25f), (int)Mat.Void, MeshKit.Faces.Front);
            k.Tint = new Color(0.32f, 0.3f, 0.28f);
            k.BoxMinMax(new Vector3(-0.36f, 0.5f, -0.24f), new Vector3(0.36f, 1.04f, 0.2f), (int)Mat.Plaster, MeshKit.Faces.All);   // case
            k.Cylinder(new Vector3(0f, 0.77f, 0.2f), new Vector3(0f, 0.77f, 0.42f), 0.24f, 0.12f, 10, (int)Mat.Plaster);             // tube back
            k.Tint = Color.white;
            k.BoxMinMax(new Vector3(-0.31f, 0.55f, -0.25f), new Vector3(0.21f, 0.98f, -0.24f), (int)Mat.Void, MeshKit.Faces.Front);
            for (int i = 0; i < 2; i++)
                k.Cylinder(new Vector3(0.27f, 0.85f - i * 0.12f, -0.24f), new Vector3(0.27f, 0.85f - i * 0.12f, -0.27f), 0.025f, 8, (int)Mat.Chrome);
            // Rabbit-ear aerial.
            k.Beam(new Vector3(0f, 1.04f, 0f), new Vector3(-0.25f, 1.45f, 0.05f), 0.008f, (int)Mat.Chrome);
            k.Beam(new Vector3(0f, 1.04f, 0f), new Vector3(0.22f, 1.5f, 0.02f), 0.008f, (int)Mat.Chrome);
            screen = new Vector2(0.44f, 0.36f);
            return new Vector3(-0.05f, 0.765f, -0.26f);
        }

        public static void Shelf(MeshKit k, float width, float height, int seed)
        {
            var r = R(seed);
            k.Tint = Color.white * 0.9f; k.Tint.a = 1f; k.GroundY = 0f;
            k.BoxMinMax(new Vector3(-width * 0.5f, 0f, 0.1f), new Vector3(width * 0.5f, height, 0.14f), (int)Mat.Wood, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(-width * 0.5f, 0f, -0.18f), new Vector3(-width * 0.5f + 0.03f, height, 0.14f), (int)Mat.Wood, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(width * 0.5f - 0.03f, 0f, -0.18f), new Vector3(width * 0.5f, height, 0.14f), (int)Mat.Wood, MeshKit.Faces.All);
            int shelves = Mathf.Max(2, Mathf.RoundToInt(height / 0.38f));
            for (int s = 0; s <= shelves; s++)
            {
                float y = s * height / shelves;
                k.BoxMinMax(new Vector3(-width * 0.5f, y, -0.18f), new Vector3(width * 0.5f, y + 0.025f, 0.1f), (int)Mat.Wood, MeshKit.Faces.All);
                if (s == shelves) break;
                // Books: some standing, some leaning, gaps where they were taken.
                float x = -width * 0.5f + 0.05f;
                while (x < width * 0.5f - 0.08f)
                {
                    float w = F(r, 0.025f, 0.06f), h = F(r, 0.18f, 0.3f);
                    if (r.NextDouble() < 0.2) { x += F(r, 0.08f, 0.2f); continue; }
                    Color c = new Color(F(r, 0.3f, 0.7f), F(r, 0.25f, 0.55f), F(r, 0.2f, 0.45f));
                    k.Tint = c;
                    float lean = r.NextDouble() < 0.15 ? 18f : 0f;
                    k.Box(new Vector3(x + w * 0.5f, y + 0.025f + h * 0.5f, -0.05f), new Vector3(w, h, 0.18f), Quaternion.Euler(0f, 0f, -lean), (int)Mat.Fabric, MeshKit.Faces.All);
                    x += w + 0.004f;
                }
                k.Tint = Color.white * 0.9f; k.Tint.a = 1f;
            }
            k.Tint = Color.white;
        }

        public static void Wardrobe(MeshKit k, bool open, int seed)
        {
            var r = R(seed);
            k.Tint = Color.white * F(r, 0.8f, 1f); k.Tint.a = 1f; k.GroundY = 0f;
            k.BoxMinMax(new Vector3(-0.6f, 0f, -0.3f), new Vector3(0.6f, 2f, 0.3f), (int)Mat.Wood, MeshKit.Faces.All);
            if (open)
            {
                k.BoxMinMax(new Vector3(-0.56f, 0.05f, -0.305f), new Vector3(0.56f, 1.95f, -0.3f), (int)Mat.Void, MeshKit.Faces.Front);
                k.Push(new Vector3(-0.6f, 0f, -0.3f), Quaternion.Euler(0f, 110f, 0f));
                k.BoxMinMax(new Vector3(0f, 0.02f, -0.02f), new Vector3(0.58f, 1.97f, 0f), (int)Mat.Wood, MeshKit.Faces.All);
                k.Pop();
                // Clothes hanging and fallen.
                for (int i = 0; i < 4; i++)
                {
                    k.Tint = new Color(F(r, 0.2f, 0.5f), F(r, 0.2f, 0.45f), F(r, 0.2f, 0.45f));
                    k.BoxMinMax(new Vector3(-0.4f + i * 0.22f, 0.9f + F(r, 0f, 0.3f), -0.12f), new Vector3(-0.25f + i * 0.22f, 1.8f, 0.12f), (int)Mat.Fabric, MeshKit.Faces.All);
                }
                k.Tint = new Color(0.35f, 0.3f, 0.3f);
                k.Box(new Vector3(-0.2f, 0.06f, -0.55f), new Vector3(0.7f, 0.1f, 0.45f), Quaternion.Euler(0f, 25f, 0f), (int)Mat.Fabric, MeshKit.Faces.All);
            }
            k.Tint = Color.white;
        }

        public static void Kitchen(MeshKit k, float length, int seed)
        {
            var r = R(seed);
            k.GroundY = 0f;
            k.Tint = new Color(0.78f, 0.78f, 0.74f);
            k.BoxMinMax(new Vector3(0f, 0f, -0.3f), new Vector3(length, 0.86f, 0.3f), (int)Mat.Plaster, MeshKit.Faces.All);
            k.Tint = new Color(0.4f, 0.38f, 0.36f);
            k.BoxMinMax(new Vector3(-0.02f, 0.86f, -0.32f), new Vector3(length + 0.02f, 0.9f, 0.32f), (int)Mat.Plaster, MeshKit.Faces.All);
            k.Tint = new Color(0.72f, 0.72f, 0.68f);
            k.BoxMinMax(new Vector3(0f, 1.45f, 0f), new Vector3(length, 2.1f, 0.3f), (int)Mat.Plaster, MeshKit.Faces.All);          // wall cupboards
            k.Tint = Color.white;
            for (float x = 0.05f; x < length - 0.3f; x += 0.6f)
            {
                k.BoxMinMax(new Vector3(x + 0.27f, 0.05f, -0.305f), new Vector3(x + 0.29f, 0.8f, -0.3f), (int)Mat.Void, MeshKit.Faces.Front);
                if (r.NextDouble() < 0.4)   // a door hanging open
                {
                    k.Push(new Vector3(x, 1.45f, 0f), Quaternion.Euler(0f, F(r, 40f, 100f), 0f));
                    k.BoxMinMax(new Vector3(0f, 0f, -0.02f), new Vector3(0.55f, 0.65f, 0f), (int)Mat.Plaster, MeshKit.Faces.All);
                    k.Pop();
                    k.BoxMinMax(new Vector3(x + 0.02f, 1.47f, -0.005f), new Vector3(x + 0.57f, 2.08f, 0f), (int)Mat.Void, MeshKit.Faces.Front);
                }
            }
            // Stove with a pot, a sink, a kettle on its side.
            k.Tint = new Color(0.85f, 0.85f, 0.82f);
            k.BoxMinMax(new Vector3(length + 0.02f, 0f, -0.3f), new Vector3(length + 0.62f, 0.88f, 0.3f), (int)Mat.Plaster, MeshKit.Faces.All);
            k.Tint = Color.white;
            k.BoxMinMax(new Vector3(length + 0.06f, 0.15f, -0.305f), new Vector3(length + 0.58f, 0.6f, -0.3f), (int)Mat.Void, MeshKit.Faces.Front);
            k.Cylinder(new Vector3(length + 0.2f, 0.88f, 0f), new Vector3(length + 0.2f, 1.04f, 0f), 0.12f, 12, (int)Mat.Chrome);
            k.BoxMinMax(new Vector3(0.6f, 0.82f, -0.2f), new Vector3(1.1f, 0.9f, 0.2f), (int)Mat.Void, MeshKit.Faces.Top);
            k.Cylinder(new Vector3(1.5f, 0.97f, 0f), new Vector3(1.68f, 0.92f, 0.03f), 0.08f, 0.06f, 10, (int)Mat.Chrome);
        }

        public static void Mailboxes(MeshKit k, int columns, int rows, int seed)
        {
            var r = R(seed);
            k.GroundY = -5f;
            k.Tint = new Color(0.5f, 0.55f, 0.52f);
            float w = 0.32f, h = 0.24f;
            k.BoxMinMax(new Vector3(-0.03f, -0.03f, 0f), new Vector3(columns * w + 0.03f, rows * h + 0.03f, 0.26f), (int)Mat.Paint, MeshKit.Faces.All);
            for (int c = 0; c < columns; c++)
                for (int y = 0; y < rows; y++)
                {
                    Vector3 o = new Vector3(c * w + 0.02f, y * h + 0.02f, -0.005f);
                    if (r.NextDouble() < 0.25)
                    {
                        // Prised open: a dark slot and the little door hanging.
                        k.Tint = Color.white;
                        k.BoxMinMax(o, o + new Vector3(w - 0.04f, h - 0.04f, 0.004f), (int)Mat.Void, MeshKit.Faces.Front);
                        k.Push(o, Quaternion.Euler(0f, 0f, -F(r, 30f, 80f)));
                        k.Tint = new Color(0.45f, 0.5f, 0.48f);
                        k.BoxMinMax(new Vector3(0f, -h + 0.04f, -0.02f), new Vector3(0.02f, 0f, 0f), (int)Mat.Paint, MeshKit.Faces.All);
                        k.Pop();
                        continue;
                    }
                    k.Tint = new Color(0.45f, 0.5f, 0.48f) * F(r, 0.9f, 1.1f); k.Tint.a = 1f;
                    k.BoxMinMax(o, o + new Vector3(w - 0.04f, h - 0.04f, 0.01f), (int)Mat.Paint, MeshKit.Faces.All);
                    k.Tint = Color.white;
                    k.BoxMinMax(o + new Vector3(0.06f, h - 0.1f, -0.004f), o + new Vector3(w - 0.1f, h - 0.08f, 0f), (int)Mat.Void, MeshKit.Faces.Front);
                    if (r.NextDouble() < 0.3)   // old letters sticking out
                    {
                        k.Tint = new Color(0.8f, 0.78f, 0.7f);
                        k.Box(o + new Vector3(w * 0.4f, h - 0.07f, -0.03f), new Vector3(0.12f, 0.06f, 0.005f), Quaternion.Euler(-30f, 0f, 8f), (int)Mat.Plaster, MeshKit.Faces.All);
                    }
                }
            k.Tint = Color.white;
            k.GroundY = 0f;
        }

        public static void Toys(MeshKit k, int seed)
        {
            var r = R(seed);
            k.GroundY = -5f;
            // A teddy bear slumped against the wall, a ball, scattered blocks, a toy car.
            k.Tint = new Color(0.55f, 0.42f, 0.3f);
            k.Push(new Vector3(0f, 0f, 0f), Quaternion.Euler(-15f, 20f, 0f));
            CityProps.Lump(k, Vector3.zero, 0.13f, 0.24f, (int)Mat.Fabric, r);
            CityProps.Lump(k, new Vector3(0f, 0.22f, 0f), 0.09f, 0.16f, (int)Mat.Fabric, r);
            k.Cylinder(new Vector3(-0.06f, 0.36f, 0f), new Vector3(-0.07f, 0.4f, 0f), 0.03f, 8, (int)Mat.Fabric);
            k.Cylinder(new Vector3(0.06f, 0.36f, 0f), new Vector3(0.07f, 0.4f, 0f), 0.03f, 8, (int)Mat.Fabric);
            k.Pop();
            k.Tint = new Color(0.7f, 0.25f, 0.2f);
            CityProps.Lump(k, new Vector3(0.6f, 0f, -0.3f), 0.1f, 0.19f, (int)Mat.Paint, r);
            for (int i = 0; i < 6; i++)
            {
                k.Tint = new Color(F(r, 0.3f, 0.8f), F(r, 0.3f, 0.7f), F(r, 0.2f, 0.6f));
                k.Box(new Vector3(F(r, 0.2f, 1.2f), 0.03f, F(r, -0.5f, 0.1f)), Vector3.one * 0.06f, Quaternion.Euler(0f, F(r, 0f, 90f), 0f), (int)Mat.Paint, MeshKit.Faces.All);
            }
            k.Tint = new Color(0.25f, 0.35f, 0.45f);
            k.BoxMinMax(new Vector3(1.4f, 0.03f, -0.1f), new Vector3(1.62f, 0.1f, 0f), (int)Mat.Paint, MeshKit.Faces.All);
            k.Tint = Color.white;
            k.GroundY = 0f;
        }

        // Family photos on the wall: frames with faded, dark-toned prints (no faces, just tones).
        public static void Photos(MeshKit k, int count, int seed)
        {
            var r = R(seed);
            k.GroundY = -5f;
            for (int i = 0; i < count; i++)
            {
                float w = F(r, 0.18f, 0.32f), h = F(r, 0.22f, 0.36f);
                Vector3 c = new Vector3(i * 0.42f + F(r, -0.05f, 0.05f), F(r, -0.15f, 0.15f), 0f);
                float tilt = r.NextDouble() < 0.3 ? F(r, -12f, 12f) : 0f;
                k.Push(c, Quaternion.Euler(0f, 0f, tilt));
                k.Tint = new Color(0.25f, 0.18f, 0.12f);
                k.BoxMinMax(new Vector3(-w * 0.5f, -h * 0.5f, -0.025f), new Vector3(w * 0.5f, h * 0.5f, 0f), (int)Mat.Wood, MeshKit.Faces.All);
                k.Tint = new Color(0.62f, 0.56f, 0.46f) * F(r, 0.6f, 1f); k.Tint.a = 1f;
                k.BoxMinMax(new Vector3(-w * 0.4f, -h * 0.4f, -0.03f), new Vector3(w * 0.4f, h * 0.4f, -0.025f), (int)Mat.Plaster, MeshKit.Faces.Front);
                // Two figures as darker shapes.
                k.Tint = new Color(0.3f, 0.26f, 0.22f);
                k.BoxMinMax(new Vector3(-w * 0.25f, -h * 0.4f, -0.032f), new Vector3(-w * 0.05f, h * 0.15f, -0.03f), (int)Mat.Plaster, MeshKit.Faces.Front);
                k.BoxMinMax(new Vector3(w * 0.05f, -h * 0.4f, -0.032f), new Vector3(w * 0.22f, h * 0.05f, -0.03f), (int)Mat.Plaster, MeshKit.Faces.Front);
                k.Pop();
            }
            k.Tint = Color.white;
            k.GroundY = 0f;
        }

        public static void BrokenMirror(MeshKit k, int seed)
        {
            var r = R(seed);
            k.GroundY = -5f;
            k.Tint = new Color(0.35f, 0.3f, 0.25f);
            k.BoxMinMax(new Vector3(-0.3f, -0.45f, -0.03f), new Vector3(0.3f, 0.45f, 0f), (int)Mat.Wood, MeshKit.Faces.All);
            k.Tint = Color.white;
            Vector3 hit = new Vector3(F(r, -0.1f, 0.1f), F(r, -0.1f, 0.15f), -0.032f);
            Vector3[] rim = { new Vector3(-0.26f, -0.41f, -0.032f), new Vector3(-0.26f, 0.41f, -0.032f), new Vector3(0.26f, 0.41f, -0.032f), new Vector3(0.26f, -0.41f, -0.032f) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = rim[i], b = rim[(i + 1) % 4];
                for (int s = 0; s < 3; s++)
                {
                    Vector3 p0 = Vector3.Lerp(a, b, s / 3f), p1 = Vector3.Lerp(a, b, (s + 1) / 3f);
                    if (r.NextDouble() < 0.2) continue;   // a missing shard shows the backing
                    k.Triangle(hit + new Vector3(F(r, -0.01f, 0.01f), F(r, -0.01f, 0.01f), F(r, -0.004f, 0f)), p0, p1, Vector3.back, (int)Mat.Chrome);
                }
            }
            k.GroundY = 0f;
        }

        public static void Radio(MeshKit k)
        {
            k.GroundY = -5f;
            k.Tint = new Color(0.4f, 0.3f, 0.22f);
            k.BoxMinMax(new Vector3(-0.22f, 0f, -0.1f), new Vector3(0.22f, 0.26f, 0.1f), (int)Mat.Wood, MeshKit.Faces.All);
            k.Tint = new Color(0.7f, 0.65f, 0.5f);
            k.BoxMinMax(new Vector3(-0.18f, 0.04f, -0.105f), new Vector3(0.05f, 0.22f, -0.1f), (int)Mat.Fabric, MeshKit.Faces.Front);
            k.Tint = Color.white;
            k.Cylinder(new Vector3(0.12f, 0.13f, -0.1f), new Vector3(0.12f, 0.13f, -0.13f), 0.035f, 10, (int)Mat.Chrome);
            k.Beam(new Vector3(0.15f, 0.26f, 0f), new Vector3(0.35f, 0.6f, 0f), 0.006f, (int)Mat.Chrome);
            k.GroundY = 0f;
        }

        public static void ClothesPile(MeshKit k, int seed)
        {
            var r = R(seed);
            for (int i = 0; i < 6; i++)
            {
                k.Tint = new Color(F(r, 0.2f, 0.55f), F(r, 0.2f, 0.5f), F(r, 0.2f, 0.5f));
                k.Box(new Vector3(F(r, -0.3f, 0.3f), 0.03f + i * 0.025f, F(r, -0.2f, 0.2f)), new Vector3(F(r, 0.3f, 0.6f), 0.04f, F(r, 0.25f, 0.45f)),
                    Quaternion.Euler(F(r, -8f, 8f), F(r, 0f, 180f), F(r, -8f, 8f)), (int)Mat.Fabric, MeshKit.Faces.All);
            }
            k.Tint = Color.white;
        }

        public static void Bed(MeshKit k, int seed)
        {
            var r = R(seed);
            k.GroundY = 0f;
            k.Tint = Color.white * 0.85f; k.Tint.a = 1f;
            k.BoxMinMax(new Vector3(-1f, 0.15f, -0.45f), new Vector3(1f, 0.32f, 0.45f), (int)Mat.Wood, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(-1.05f, 0f, -0.45f), new Vector3(-0.98f, 0.9f, 0.45f), (int)Mat.Wood, MeshKit.Faces.All);
            k.Tint = new Color(0.7f, 0.68f, 0.62f);
            k.Box(new Vector3(0f, 0.38f, 0f), new Vector3(1.9f, 0.12f, 0.85f), Quaternion.Euler(0f, 0f, 2f), (int)Mat.Fabric, MeshKit.Faces.All);
            k.Tint = new Color(0.45f, 0.42f, 0.5f);
            k.Box(new Vector3(0.3f, 0.47f, -0.05f), new Vector3(1.3f, 0.08f, 0.95f), Quaternion.Euler(4f, F(r, -10f, 10f), -3f), (int)Mat.Fabric, MeshKit.Faces.All);
            k.Tint = Color.white;
        }

        // The building's switch board: a steel cabinet with a gauge; levers and lamps are separate objects.
        public static void SwitchBoard(MeshKit k, float width)
        {
            k.GroundY = -5f;
            k.Tint = new Color(0.45f, 0.5f, 0.48f);
            k.BoxMinMax(new Vector3(-width * 0.5f, 0f, 0f), new Vector3(width * 0.5f, 1.4f, 0.25f), (int)Mat.Paint, MeshKit.Faces.All);
            k.Tint = Color.white;
            k.BoxMinMax(new Vector3(-width * 0.5f + 0.05f, 0.05f, -0.005f), new Vector3(width * 0.5f - 0.05f, 1.35f, 0f), (int)Mat.Metal, MeshKit.Faces.Front);
            // Gauge.
            k.Cylinder(new Vector3(0f, 1.15f, 0f), new Vector3(0f, 1.15f, -0.03f), 0.14f, 16, (int)Mat.Chrome);
            k.Tint = new Color(0.85f, 0.83f, 0.75f);
            k.Disc(new Vector3(0f, 1.15f, -0.031f), Vector3.back, Vector3.right, 0.12f, 16, (int)Mat.Plaster);
            k.Tint = new Color(0.8f, 0.15f, 0.1f);
            k.Box(new Vector3(-0.07f, 1.2f, -0.033f), new Vector3(0.06f, 0.015f, 0.002f), Quaternion.Euler(0f, 0f, -40f), (int)Mat.Plaster, MeshKit.Faces.Front);
            // Conduits up to the ceiling.
            k.Tint = Color.white;
            for (int i = 0; i < 3; i++)
                k.Cylinder(new Vector3(-0.3f + i * 0.3f, 1.4f, 0.12f), new Vector3(-0.3f + i * 0.3f, 3f, 0.12f), 0.03f, 8, (int)Mat.Metal);
            k.GroundY = 0f;
        }

        public static void Lever(MeshKit k, float length)
        {
            k.GroundY = -5f;
            k.Tint = Color.white;
            k.Cylinder(new Vector3(-0.06f, 0f, 0f), new Vector3(0.06f, 0f, 0f), 0.04f, 10, (int)Mat.Metal);
            k.Beam(Vector3.zero, new Vector3(0f, length, -0.04f), 0.035f, (int)Mat.Chrome);
            k.Tint = new Color(0.7f, 0.12f, 0.08f);
            k.Cylinder(new Vector3(0f, length, -0.04f), new Vector3(0f, length + 0.1f, -0.04f), 0.035f, 8, (int)Mat.Paint);
            k.Tint = Color.white;
            k.GroundY = 0f;
        }

        // The freight lift cabin: a steel cage with a floor plate, a folding gate and a button box.
        public static void LiftCabin(MeshKit k, float width, float depth, float height)
        {
            k.GroundY = -50f;
            k.Tint = Color.white;
            k.BoxMinMax(new Vector3(-width * 0.5f, -0.12f, -depth * 0.5f), new Vector3(width * 0.5f, 0f, depth * 0.5f), (int)Mat.Rust, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(-width * 0.5f, height, -depth * 0.5f), new Vector3(width * 0.5f, height + 0.1f, depth * 0.5f), (int)Mat.Rust, MeshKit.Faces.All);
            foreach (float x in new[] { -width * 0.5f, width * 0.5f })
                foreach (float z in new[] { -depth * 0.5f, depth * 0.5f })
                    k.BoxMinMax(new Vector3(x - 0.04f, 0f, z - 0.04f), new Vector3(x + 0.04f, height, z + 0.04f), (int)Mat.Rust, MeshKit.Faces.All);
            // Mesh sides (back and right): bars.
            for (float x = -width * 0.5f; x <= width * 0.5f; x += 0.15f)
                k.BoxMinMax(new Vector3(x - 0.01f, 0f, depth * 0.5f - 0.01f), new Vector3(x + 0.01f, height, depth * 0.5f + 0.01f), (int)Mat.Metal);
            for (float z = -depth * 0.5f; z <= depth * 0.5f; z += 0.15f)
                k.BoxMinMax(new Vector3(width * 0.5f - 0.01f, 0f, z - 0.01f), new Vector3(width * 0.5f + 0.01f, height, z + 0.01f), (int)Mat.Metal);
            foreach (float y in new[] { 1.0f, height * 0.5f + 0.9f })
                k.BoxMinMax(new Vector3(-width * 0.5f, y, depth * 0.5f - 0.03f), new Vector3(width * 0.5f, y + 0.05f, depth * 0.5f + 0.03f), (int)Mat.Rust);
            // Hoist rig on top.
            k.Beam(new Vector3(0f, height + 0.1f, 0f), new Vector3(0f, height + 0.6f, 0f), 0.08f, (int)Mat.Rust);
            k.Cylinder(new Vector3(0f, height + 0.6f, -0.2f), new Vector3(0f, height + 0.6f, 0.2f), 0.18f, 14, (int)Mat.Metal);
            k.GroundY = 0f;
        }

        // A bare bulb on its flex, with a tin shade.
        public static Vector3 HangingBulb(MeshKit k, float drop)
        {
            k.GroundY = -50f;
            k.Tint = Color.white;
            k.Beam(Vector3.zero, new Vector3(0f, -drop, 0f), 0.01f, (int)Mat.Void);
            k.Cylinder(new Vector3(0f, -drop, 0f), new Vector3(0f, -drop - 0.12f, 0f), 0.04f, 0.2f, 12, (int)Mat.Metal, true, false);
            k.Tint = new Color(1f, 0.8f, 0.55f);
            k.Cylinder(new Vector3(0f, -drop - 0.1f, 0f), new Vector3(0f, -drop - 0.2f, 0f), 0.04f, 0.03f, 8, (int)Mat.Headlight);
            k.Tint = Color.white;
            k.GroundY = 0f;
            return new Vector3(0f, -drop - 0.2f, 0f);
        }
    }
}
