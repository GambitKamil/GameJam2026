using System.Collections.Generic;
using UnityEngine;

namespace City.Building
{
    public enum BuildingStyle { Panel, Brick, Industrial, Plaster }

    public enum WindowState { Dark, Lit, Broken, Boarded, Open }

    // One generated building. Local frame: x along the street from the left edge, y up from its base,
    // z from the front face (z = 0, facing the camera) into the block.
    public sealed class BuildingSpec
    {
        public string Name = "Building";
        public float Width = 14f;
        public float Depth = 12f;
        public int Floors = 6;            // upper floors over the ground floor
        public float FloorHeight = 3f;
        public float GroundHeight = 3.6f;
        public BuildingStyle Style = BuildingStyle.Panel;
        public int Seed = 1;
        public Color Tint = Color.white;
        public float Bay = 2.7f;
        public float WindowWidth = 1.35f;
        public float WindowHeight = 1.55f;
        public float Lit = 0.05f;
        public float Broken = 0.14f;
        public float Boarded = 0.08f;
        public float OpenWindows = 0.04f;
        public bool ShopFront;
        public bool Entrance = true;
        public bool Balconies;
        public bool AirCon = true;
        public bool DrainPipes = true;
        public bool FireEscape;
        public bool FireEscapeOnLeft;
        public bool RoofClutter = true;
        public bool SideWindows = true;
        public bool BackFace;
        public bool Front = true;          // false: a blank party wall (cut-away interiors, alley ends)
        public bool Parapet = true;
        public bool SidesAndTop = true;    // false: only the street face (an interior is built behind it)        // false: a walkable roof edge (the hero's roofs)
        public float Clean = 1f;

        public float Height => GroundHeight + Floors * FloorHeight;
    }

    // Output of the generator besides the mesh: points that later get lights or animated parts.
    public sealed class BuildingExtras
    {
        public readonly List<Vector3> LitWindows = new List<Vector3>();
        public readonly List<(Vector3 center, Vector2 size)> OpenWindows = new List<(Vector3, Vector2)>();
        public readonly List<Vector3> SignLights = new List<Vector3>();
        public readonly List<Vector3> RoofTops = new List<Vector3>();
        public Vector3 DoorCenter;
    }

    public static class CityBuildings
    {
        private const float Reveal = 0.24f;

        public static void Build(MeshKit k, BuildingSpec s, BuildingExtras extras)
        {
            var rng = new System.Random(s.Seed);
            float W = s.Width, D = s.Depth, H = s.Height;
            k.GroundY = 0f;
            k.Clean = s.Clean;
            k.GrimeHeight = 3.2f;
            k.Tint = s.Tint;
            Mat wall = s.Style == BuildingStyle.Brick ? Mat.Brick : s.Style == BuildingStyle.Plaster ? Mat.Plaster : Mat.Concrete;
            Mat trim = Mat.ConcreteDark;

            int columns = Mathf.Max(1, Mathf.FloorToInt((W - 0.8f) / s.Bay));
            float margin = (W - columns * s.Bay) * 0.5f;

            // ---------------- front face, floor by floor
            if (s.Front)
            {
                GroundFloor(k, s, rng, extras, columns, margin, wall, trim);
                var balconyBays = new HashSet<int>();
                if (s.Balconies)
                    for (int c = 0; c < columns; c++)
                        if ((c % 3 == 1) || rng.NextDouble() < 0.25) balconyBays.Add(c);
                for (int f = 0; f < s.Floors; f++)
                {
                    float yb = s.GroundHeight + f * s.FloorHeight;
                    UpperFloor(k, s, rng, extras, columns, margin, yb, wall, balconyBays, f);
                    // Floor slab band / panel seam.
                    k.Tint = s.Tint * 0.92f; k.Tint.a = 1f;
                    if (s.Style == BuildingStyle.Panel)
                        k.BoxMinMax(new Vector3(0f, yb - 0.07f, -0.05f), new Vector3(W, yb + 0.07f, 0f), (int)trim, MeshKit.Faces.Front | MeshKit.Faces.Top | MeshKit.Faces.Bottom);
                    else if (s.Style == BuildingStyle.Brick && f == 0)
                        k.BoxMinMax(new Vector3(0f, yb - 0.18f, -0.12f), new Vector3(W, yb + 0.08f, 0f), (int)trim);
                    k.Tint = s.Tint;
                }
                if (s.Style == BuildingStyle.Panel)
                    for (int c = 0; c <= columns; c++)
                    {
                        float x = margin + c * s.Bay;
                        k.BoxMinMax(new Vector3(x - 0.025f, s.GroundHeight, -0.012f), new Vector3(x + 0.025f, H, 0f), (int)trim, MeshKit.Faces.Front);
                    }
                // Cornice / parapet edge.
                if (s.SidesAndTop) CorniceAndParapet(k, s, wall, trim);
                else k.BoxMinMax(new Vector3(-0.08f, s.Height - 0.3f, -0.2f), new Vector3(s.Width + 0.08f, s.Height + 0.05f, 0f), (int)trim, MeshKit.Faces.All);
                if (s.DrainPipes)
                {
                    DrainPipe(k, new Vector3(0.22f, 0f, -0.14f), H);
                    DrainPipe(k, new Vector3(W - 0.22f, 0f, -0.14f), H);
                }
                if (s.FireEscape)
                    FireEscape(k, s, s.FireEscapeOnLeft ? margin + 0.2f : W - margin - s.Bay * 1.9f, rng);
            }
            else
            {
                k.Quad(new Vector3(0, 0, 0), new Vector3(0, H, 0), new Vector3(W, H, 0), new Vector3(W, 0, 0), Vector3.back, (int)wall);
                Parapet(k, s, trim);
            }

            if (!s.SidesAndTop) return;
            // ---------------- sides, top, back
            SideWall(k, s, rng, 0f, Vector3.left, wall);
            SideWall(k, s, rng, W, Vector3.right, wall);
            k.Tint = s.Tint * 0.8f; k.Tint.a = 1f;
            k.GroundY = H;
            k.Quad(new Vector3(0, H, 0), new Vector3(0, H, D), new Vector3(W, H, D), new Vector3(W, H, 0), Vector3.up, (int)trim);
            k.GroundY = 0f;
            k.Tint = s.Tint;
            if (s.BackFace)
                k.Quad(new Vector3(0, 0, D), new Vector3(0, H, D), new Vector3(W, H, D), new Vector3(W, 0, D), Vector3.forward, (int)wall);
            if (s.RoofClutter)
                RoofClutter(k, s, rng, extras);
        }

        // ------------------------------------------------------------------ ground floor

        private static void GroundFloor(MeshKit k, BuildingSpec s, System.Random rng, BuildingExtras extras, int columns, float margin,
            Mat wall, Mat trim)
        {
            float W = s.Width, G = s.GroundHeight;
            // Openings on the ground floor: shop bays (two bays wide), one entrance, the rest small windows.
            var openings = new List<(float x0, float x1, float y0, float y1, int kind)>();   // 0 window, 1 shop, 2 door
            int c = 0;
            int doorBay = s.Entrance ? Mathf.Clamp(columns / 2 + (rng.NextDouble() < 0.5 ? 0 : -1), 0, columns - 1) : -1;
            while (c < columns)
            {
                float x = margin + c * s.Bay;
                if (c == doorBay)
                {
                    openings.Add((x + s.Bay * 0.5f - 0.7f, x + s.Bay * 0.5f + 0.7f, 0.15f, 2.45f, 2));
                    c++;
                }
                else if (s.ShopFront && c + 1 < columns && c + 1 != doorBay)
                {
                    openings.Add((x + 0.25f, x + s.Bay * 2f - 0.25f, 0.45f, G - 0.75f, 1));
                    c += 2;
                }
                else
                {
                    openings.Add((x + s.Bay * 0.5f - s.WindowWidth * 0.45f, x + s.Bay * 0.5f + s.WindowWidth * 0.45f, 1.1f, 2.5f, 0));
                    c++;
                }
            }
            WallWithOpenings(k, 0f, W, 0f, G, openings, (int)wall);
            // Plinth.
            k.Tint = s.Tint * 0.7f; k.Tint.a = 1f;
            k.BoxMinMax(new Vector3(0f, 0f, -0.05f), new Vector3(W, 0.45f, 0f), (int)trim);
            k.Tint = s.Tint;
            foreach (var o in openings)
            {
                var size = new Vector2(o.x1 - o.x0, o.y1 - o.y0);
                var center = new Vector3((o.x0 + o.x1) * 0.5f, (o.y0 + o.y1) * 0.5f, 0f);
                if (o.kind == 2)
                {
                    Door(k, center, size, rng);
                    extras.DoorCenter = new Vector3(center.x, 0f, 0f);
                    // Canopy and step.
                    k.BoxMinMax(new Vector3(o.x0 - 0.45f, o.y1 + 0.2f, -0.95f), new Vector3(o.x1 + 0.45f, o.y1 + 0.34f, 0f), (int)trim, MeshKit.Faces.All);
                    k.BoxMinMax(new Vector3(o.x0 - 0.3f, 0f, -0.55f), new Vector3(o.x1 + 0.3f, 0.15f, 0f), (int)trim);
                }
                else if (o.kind == 1)
                    ShopWindow(k, s, center, size, rng, extras);
                else
                    Window(k, s, center, size, Pick(s, rng, true), rng, extras, false);
            }
        }

        private static void ShopWindow(MeshKit k, BuildingSpec s, Vector3 center, Vector2 size, System.Random rng, BuildingExtras extras)
        {
            float hw = size.x * 0.5f, hh = size.y * 0.5f;
            Reveals(k, center, size, Reveal, Mat.ConcreteDark);
            double roll = rng.NextDouble();
            float z = Reveal;
            if (roll < 0.45)
            {
                // Rolling shutter, down or half up, corrugated.
                float down = roll < 0.25 ? 1f : 0.55f + 0.3f * (float)rng.NextDouble();
                float top = center.y + hh, bottom = top - size.y * down;
                for (float y = bottom; y < top - 0.01f; y += 0.11f)
                    k.BoxMinMax(new Vector3(center.x - hw, y, z - 0.06f), new Vector3(center.x + hw, Mathf.Min(top, y + 0.09f), z - 0.02f), (int)Mat.Metal,
                        MeshKit.Faces.Front | MeshKit.Faces.Bottom | MeshKit.Faces.Top);
                k.BoxMinMax(new Vector3(center.x - hw, top - 0.02f, z - 0.2f), new Vector3(center.x + hw, top + 0.3f, z), (int)Mat.Metal, MeshKit.Faces.All);
                if (bottom > center.y - hh + 0.05f)
                    k.Quad(new Vector3(center.x - hw, center.y - hh, z + 0.6f), new Vector3(center.x - hw, bottom, z + 0.6f),
                        new Vector3(center.x + hw, bottom, z + 0.6f), new Vector3(center.x + hw, center.y - hh, z + 0.6f), Vector3.back, (int)Mat.Void);
                k.Quad(new Vector3(center.x - hw, center.y - hh, z), new Vector3(center.x - hw, center.y + hh, z),
                    new Vector3(center.x + hw, center.y + hh, z), new Vector3(center.x + hw, center.y - hh, z), Vector3.back, (int)Mat.Void);
            }
            else
            {
                // Display glass, mostly broken: a dark shop inside, shards in the frame.
                InteriorBox(k, center, size, z, 2.5f);
                bool broken = roll < 0.85;
                if (!broken)
                    k.Quad(new Vector3(center.x - hw, center.y - hh, z - 0.02f), new Vector3(center.x - hw, center.y + hh, z - 0.02f),
                        new Vector3(center.x + hw, center.y + hh, z - 0.02f), new Vector3(center.x + hw, center.y - hh, z - 0.02f), Vector3.back, (int)Mat.GlassDark);
                else
                    Shards(k, center, size, z - 0.02f, rng);
                // Mullions.
                for (int i = 1; i < 3; i++)
                {
                    float x = center.x - hw + size.x * i / 3f;
                    k.BoxMinMax(new Vector3(x - 0.04f, center.y - hh, z - 0.06f), new Vector3(x + 0.04f, center.y + hh, z), (int)Mat.Metal);
                }
                k.BoxMinMax(new Vector3(center.x - hw, center.y - hh - 0.05f, z - 0.08f), new Vector3(center.x + hw, center.y - hh + 0.06f, z), (int)Mat.Metal);
            }
            // Sign band above, dead lettering boxes; sometimes one lit tube.
            float sy = center.y + hh + 0.18f;
            k.BoxMinMax(new Vector3(center.x - hw - 0.1f, sy, -0.22f), new Vector3(center.x + hw + 0.1f, sy + 0.5f, 0f), (int)Mat.ConcreteDark, MeshKit.Faces.All);
            int letters = 4 + rng.Next(5);
            float lw = (size.x - 0.6f) / letters;
            bool lit = rng.NextDouble() < 0.3;
            for (int i = 0; i < letters; i++)
            {
                if (rng.NextDouble() < 0.2) continue;   // fallen letter
                float x = center.x - hw + 0.3f + lw * i;
                float h = 0.26f + 0.06f * (float)rng.NextDouble();
                k.Tint = lit ? new Color(0.55f, 0.85f, 0.8f) * (0.6f + 0.4f * (float)rng.NextDouble()) : Color.white;
                k.BoxMinMax(new Vector3(x + lw * 0.15f, sy + 0.12f, -0.3f), new Vector3(x + lw * 0.85f, sy + 0.12f + h, -0.22f),
                    lit ? (int)Mat.SignLight : (int)Mat.Metal);
            }
            k.Tint = s.Tint;
            if (lit) extras.SignLights.Add(new Vector3(center.x, sy + 0.25f, -0.4f));
        }

        private static void Door(MeshKit k, Vector3 center, Vector2 size, System.Random rng)
        {
            float hw = size.x * 0.5f, hh = size.y * 0.5f;
            Reveals(k, center, size, 0.35f, Mat.ConcreteDark);
            // A dark stairwell behind, the door ajar.
            InteriorBox(k, center, size, 0.35f, 3f);
            float open = (float)rng.NextDouble() * 0.6f;
            k.Push(new Vector3(center.x - hw, center.y - hh, 0.35f), Quaternion.Euler(0f, -open * 70f, 0f));
            k.BoxMinMax(new Vector3(0f, 0f, -0.05f), new Vector3(size.x * 0.5f, size.y, 0f), (int)Mat.Metal, MeshKit.Faces.All);
            k.Pop();
            k.Push(new Vector3(center.x + hw, center.y - hh, 0.35f), Quaternion.Euler(0f, 4f, 0f));
            k.BoxMinMax(new Vector3(-size.x * 0.5f, 0f, -0.05f), new Vector3(0f, size.y, 0f), (int)Mat.Metal, MeshKit.Faces.All);
            k.Pop();
            k.BoxMinMax(new Vector3(center.x - hw - 0.08f, center.y + hh, -0.04f), new Vector3(center.x + hw + 0.08f, center.y + hh + 0.12f, 0f), (int)Mat.Metal);
        }

        // ------------------------------------------------------------------ upper floors

        private static void UpperFloor(MeshKit k, BuildingSpec s, System.Random rng, BuildingExtras extras, int columns, float margin, float yb,
            Mat wall, HashSet<int> balconyBays, int floor)
        {
            var openings = new List<(float, float, float, float, int)>();
            float sill = s.Style == BuildingStyle.Industrial ? 0.7f : 0.9f;
            float wh = Mathf.Min(s.WindowHeight, s.FloorHeight - sill - 0.35f);
            for (int c = 0; c < columns; c++)
            {
                float cx = margin + (c + 0.5f) * s.Bay;
                bool balcony = balconyBays.Contains(c);
                float hw = s.WindowWidth * 0.5f;
                if (balcony)
                    openings.Add((cx - hw, cx + hw, 0.05f, sill + wh, 3));   // balcony door + window
                else
                    openings.Add((cx - hw, cx + hw, sill, sill + wh, 0));
            }
            var shifted = new List<(float x0, float x1, float y0, float y1, int kind)>();
            foreach (var o in openings) shifted.Add((o.Item1, o.Item2, o.Item3, o.Item4, o.Item5));
            WallWithOpenings(k, 0f, s.Width, yb, yb + s.FloorHeight, shifted, (int)wall, yb);
            foreach (var o in shifted)
            {
                var size = new Vector2(o.x1 - o.x0, o.y1 - o.y0);
                var center = new Vector3((o.x0 + o.x1) * 0.5f, yb + (o.y0 + o.y1) * 0.5f, 0f);
                WindowState state = Pick(s, rng, false);
                Window(k, s, center, size, state, rng, extras, true);
                if (o.kind == 3)
                    Balcony(k, s, new Vector3(center.x, yb, 0f), s.Bay - 0.35f, rng);
                else if (s.AirCon && rng.NextDouble() < 0.16)
                    AirCon(k, new Vector3(center.x + (rng.NextDouble() < 0.5 ? -0.35f : 0.35f), yb + 0.35f, 0f), rng);
            }
        }

        private static WindowState Pick(BuildingSpec s, System.Random rng, bool ground)
        {
            double r = rng.NextDouble();
            if (ground) return r < 0.5 ? WindowState.Boarded : r < 0.8 ? WindowState.Broken : WindowState.Dark;
            if ((r -= s.Lit) < 0) return WindowState.Lit;
            if ((r -= s.Broken) < 0) return WindowState.Broken;
            if ((r -= s.Boarded) < 0) return WindowState.Boarded;
            if ((r -= s.OpenWindows) < 0) return WindowState.Open;
            return WindowState.Dark;
        }

        public static void Window(MeshKit k, BuildingSpec s, Vector3 center, Vector2 size, WindowState state, System.Random rng,
            BuildingExtras extras, bool sill)
        {
            float hw = size.x * 0.5f, hh = size.y * 0.5f;
            Reveals(k, center, size, Reveal, Mat.ConcreteDark);
            float z = Reveal;
            Vector3 a = new Vector3(center.x - hw, center.y - hh, z), b = new Vector3(center.x - hw, center.y + hh, z),
                c = new Vector3(center.x + hw, center.y + hh, z), d = new Vector3(center.x + hw, center.y - hh, z);
            switch (state)
            {
                case WindowState.Lit:
                    k.Tint = Color.Lerp(new Color(1f, 0.85f, 0.65f), new Color(0.7f, 0.8f, 1f), (float)rng.NextDouble() < 0.2 ? 1f : 0f)
                        * (0.45f + 0.55f * (float)rng.NextDouble());
                    k.Quad(a, b, c, d, Vector3.back, (int)Mat.WindowLit);
                    k.Tint = s.Tint;
                    // Curtain half drawn: a darker cloth over one side.
                    float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                    float cw = size.x * (0.3f + 0.25f * (float)rng.NextDouble());
                    float x0 = side < 0 ? center.x - hw : center.x + hw - cw;
                    k.BoxMinMax(new Vector3(x0, center.y - hh, z - 0.03f), new Vector3(x0 + cw, center.y + hh, z - 0.02f), (int)Mat.Fabric, MeshKit.Faces.Front);
                    extras.LitWindows.Add(new Vector3(center.x, center.y, 0f));
                    break;
                case WindowState.Broken:
                    InteriorBox(k, center, size, z, 1.6f);
                    Shards(k, center, size, z - 0.01f, rng);
                    break;
                case WindowState.Open:
                    InteriorBox(k, center, size, z, 1.6f);
                    extras.OpenWindows.Add((new Vector3(center.x, center.y, z - 0.05f), size));
                    break;
                case WindowState.Boarded:
                    InteriorBox(k, center, size, z, 0.6f);
                    int planks = 3 + rng.Next(2);
                    for (int i = 0; i < planks; i++)
                    {
                        float y = center.y - hh + (i + 0.5f) * size.y / planks + ((float)rng.NextDouble() - 0.5f) * 0.1f;
                        float tilt = ((float)rng.NextDouble() - 0.5f) * 14f;
                        k.Tint = Color.white * (0.75f + 0.35f * (float)rng.NextDouble()); k.Tint.a = 1f;
                        k.Box(new Vector3(center.x, y, -0.03f), new Vector3(size.x + 0.3f, size.y / planks * 0.62f, 0.04f),
                            Quaternion.Euler(0f, 0f, tilt), (int)Mat.Wood, MeshKit.Faces.All);
                    }
                    k.Tint = s.Tint;
                    break;
                default:
                    k.Quad(a, b, c, d, Vector3.back, (int)Mat.GlassDark);
                    break;
            }
            if (state == WindowState.Dark || state == WindowState.Lit)
            {
                // Frame: a mullion and a transom.
                float t = 0.045f;
                k.BoxMinMax(new Vector3(center.x - t, center.y - hh, z - 0.05f), new Vector3(center.x + t, center.y + hh, z), (int)Mat.Metal);
                float ty = center.y + hh - size.y * 0.3f;
                k.BoxMinMax(new Vector3(center.x - hw, ty - t, z - 0.05f), new Vector3(center.x + hw, ty + t, z), (int)Mat.Metal);
            }
            if (sill)
                k.BoxMinMax(new Vector3(center.x - hw - 0.08f, center.y - hh - 0.07f, -0.1f), new Vector3(center.x + hw + 0.08f, center.y - hh, z),
                    (int)Mat.ConcreteDark);
        }

        private static void Reveals(MeshKit k, Vector3 center, Vector2 size, float depth, Mat mat)
        {
            float hw = size.x * 0.5f, hh = size.y * 0.5f;
            float x0 = center.x - hw, x1 = center.x + hw, y0 = center.y - hh, y1 = center.y + hh;
            k.Quad(new Vector3(x0, y0, 0f), new Vector3(x0, y1, 0f), new Vector3(x0, y1, depth), new Vector3(x0, y0, depth), Vector3.right, (int)mat);
            k.Quad(new Vector3(x1, y0, 0f), new Vector3(x1, y1, 0f), new Vector3(x1, y1, depth), new Vector3(x1, y0, depth), Vector3.left, (int)mat);
            k.Quad(new Vector3(x0, y1, 0f), new Vector3(x1, y1, 0f), new Vector3(x1, y1, depth), new Vector3(x0, y1, depth), Vector3.down, (int)mat);
            k.Quad(new Vector3(x0, y0, 0f), new Vector3(x1, y0, 0f), new Vector3(x1, y0, depth), new Vector3(x0, y0, depth), Vector3.up, (int)mat);
        }

        // A dark room seen through a hole: back wall and floor, no lighting worth computing.
        private static void InteriorBox(MeshKit k, Vector3 center, Vector2 size, float z, float depth)
        {
            float hw = size.x * 0.5f + 0.4f, hh = size.y * 0.5f;
            float zb = z + depth;
            k.Quad(new Vector3(center.x - hw, center.y - hh - 0.6f, zb), new Vector3(center.x - hw, center.y + hh + 0.4f, zb),
                new Vector3(center.x + hw, center.y + hh + 0.4f, zb), new Vector3(center.x + hw, center.y - hh - 0.6f, zb), Vector3.back, (int)Mat.Void);
            k.Quad(new Vector3(center.x - hw, center.y - hh - 0.6f, z), new Vector3(center.x - hw, center.y - hh - 0.6f, zb),
                new Vector3(center.x + hw, center.y - hh - 0.6f, zb), new Vector3(center.x + hw, center.y - hh - 0.6f, z), Vector3.up, (int)Mat.Void);
            k.Quad(new Vector3(center.x - hw, center.y + hh + 0.4f, z), new Vector3(center.x - hw, center.y + hh + 0.4f, zb),
                new Vector3(center.x + hw, center.y + hh + 0.4f, zb), new Vector3(center.x + hw, center.y + hh + 0.4f, z), Vector3.down, (int)Mat.Void);
            k.Quad(new Vector3(center.x - hw, center.y - hh - 0.6f, z), new Vector3(center.x - hw, center.y + hh + 0.4f, z),
                new Vector3(center.x - hw, center.y + hh + 0.4f, zb), new Vector3(center.x - hw, center.y - hh - 0.6f, zb), Vector3.right, (int)Mat.Void);
            k.Quad(new Vector3(center.x + hw, center.y - hh - 0.6f, z), new Vector3(center.x + hw, center.y + hh + 0.4f, z),
                new Vector3(center.x + hw, center.y + hh + 0.4f, zb), new Vector3(center.x + hw, center.y - hh - 0.6f, zb), Vector3.left, (int)Mat.Void);
        }

        private static void Shards(MeshKit k, Vector3 center, Vector2 size, float z, System.Random rng)
        {
            float hw = size.x * 0.5f, hh = size.y * 0.5f;
            // Jagged teeth left in the frame along its edges.
            int n = 3 + rng.Next(4);
            for (int i = 0; i < n; i++)
            {
                int edge = rng.Next(4);
                float t = (float)rng.NextDouble();
                float len = 0.15f + 0.35f * (float)rng.NextDouble();
                float w = 0.12f + 0.25f * (float)rng.NextDouble();
                Vector3 a, b, tip;
                switch (edge)
                {
                    case 0: a = new Vector3(center.x - hw + t * size.x, center.y + hh, z); b = a + Vector3.right * w; tip = a + new Vector3(w * 0.4f, -len, 0); break;
                    case 1: a = new Vector3(center.x - hw + t * size.x, center.y - hh, z); b = a + Vector3.right * w; tip = a + new Vector3(w * 0.6f, len, 0); break;
                    case 2: a = new Vector3(center.x - hw, center.y - hh + t * size.y, z); b = a + Vector3.up * w; tip = a + new Vector3(len, w * 0.5f, 0); break;
                    default: a = new Vector3(center.x + hw, center.y - hh + t * size.y, z); b = a + Vector3.up * w; tip = a + new Vector3(-len, w * 0.5f, 0); break;
                }
                tip.x = Mathf.Clamp(tip.x, center.x - hw, center.x + hw);
                tip.y = Mathf.Clamp(tip.y, center.y - hh, center.y + hh);
                k.Triangle(a, b, tip, Vector3.back, (int)Mat.GlassDark);
            }
        }

        // A wall rectangle with rectangular holes, split into strips around the openings.
        private static void WallWithOpenings(MeshKit k, float x0, float x1, float y0, float y1,
            List<(float x0, float x1, float y0, float y1, int kind)> holes, int mat, float yOffset = 0f)
        {
            var cuts = new List<(float a, float b, float lo, float hi)>();
            foreach (var h in holes) cuts.Add((h.x0, h.x1, h.y0 + yOffset, h.y1 + yOffset));
            cuts.Sort((p, q) => p.a.CompareTo(q.a));
            float x = x0;
            foreach (var c in cuts)
            {
                if (c.a > x) FrontRect(k, x, c.a, y0, y1, mat);
                if (c.lo > y0) FrontRect(k, c.a, c.b, y0, c.lo, mat);
                if (c.hi < y1) FrontRect(k, c.a, c.b, c.hi, y1, mat);
                x = Mathf.Max(x, c.b);
            }
            if (x < x1) FrontRect(k, x, x1, y0, y1, mat);
        }

        private static void FrontRect(MeshKit k, float x0, float x1, float y0, float y1, int mat)
        {
            if (x1 - x0 < 1e-3f || y1 - y0 < 1e-3f) return;
            k.Quad(new Vector3(x0, y0, 0f), new Vector3(x0, y1, 0f), new Vector3(x1, y1, 0f), new Vector3(x1, y0, 0f), Vector3.back, mat);
        }

        // ------------------------------------------------------------------ attachments

        private static void Balcony(MeshKit k, BuildingSpec s, Vector3 floorAt, float width, System.Random rng)
        {
            float x0 = floorAt.x - width * 0.5f, x1 = floorAt.x + width * 0.5f, y = floorAt.y, d = 1.05f;
            k.Tint = s.Tint * 0.85f; k.Tint.a = 1f;
            k.BoxMinMax(new Vector3(x0, y - 0.16f, -d), new Vector3(x1, y + 0.02f, 0f), (int)Mat.ConcreteDark, MeshKit.Faces.All);
            k.Tint = s.Tint;
            double kind = rng.NextDouble();
            if (kind < 0.4)
            {
                // Solid parapet panel, sometimes enclosed with old glazing above.
                k.BoxMinMax(new Vector3(x0, y, -d), new Vector3(x1, y + 1.0f, -d + 0.07f), (int)Mat.Concrete, MeshKit.Faces.All);
                k.BoxMinMax(new Vector3(x0, y, -d), new Vector3(x0 + 0.07f, y + 1.0f, 0f), (int)Mat.Concrete, MeshKit.Faces.All);
                k.BoxMinMax(new Vector3(x1 - 0.07f, y, -d), new Vector3(x1, y + 1.0f, 0f), (int)Mat.Concrete, MeshKit.Faces.All);
                if (rng.NextDouble() < 0.45)
                {
                    float top = y + s.FloorHeight - 0.2f;
                    k.Quad(new Vector3(x0, y + 1f, -d + 0.03f), new Vector3(x0, top, -d + 0.03f), new Vector3(x1, top, -d + 0.03f),
                        new Vector3(x1, y + 1f, -d + 0.03f), Vector3.back, (int)Mat.GlassDark);
                    for (int i = 0; i <= 4; i++)
                    {
                        float x = Mathf.Lerp(x0, x1, i / 4f);
                        k.BoxMinMax(new Vector3(x - 0.03f, y + 1f, -d), new Vector3(x + 0.03f, top, -d + 0.05f), (int)Mat.Wood);
                    }
                    k.BoxMinMax(new Vector3(x0, top, -d), new Vector3(x1, top + 0.1f, 0f), (int)Mat.Metal, MeshKit.Faces.All);
                }
            }
            else
            {
                // Railing: a top rail and bars; laundry or a box behind it.
                k.BoxMinMax(new Vector3(x0, y + 0.95f, -d), new Vector3(x1, y + 1.0f, -d + 0.05f), (int)Mat.Rust, MeshKit.Faces.All);
                for (float x = x0 + 0.05f; x < x1; x += 0.14f)
                    k.BoxMinMax(new Vector3(x, y, -d + 0.01f), new Vector3(x + 0.02f, y + 0.95f, -d + 0.03f), (int)Mat.Rust);
                if (rng.NextDouble() < 0.5)
                    k.BoxMinMax(new Vector3(x0 + 0.2f, y, -0.6f), new Vector3(x0 + 0.75f, y + 0.55f, -0.1f), (int)Mat.Wood, MeshKit.Faces.All);
            }
        }

        private static void AirCon(MeshKit k, Vector3 at, System.Random rng)
        {
            Color keep = k.Tint;
            k.Tint = Color.white * (0.85f + 0.3f * (float)rng.NextDouble()); k.Tint.a = 1f;
            k.BoxMinMax(at + new Vector3(-0.42f, 0f, -0.34f), at + new Vector3(0.42f, 0.56f, 0f), (int)Mat.Metal, MeshKit.Faces.All);
            k.Disc(at + new Vector3(0.1f, 0.28f, -0.345f), Vector3.back, Vector3.right, 0.2f, 10, (int)Mat.Void);
            for (int i = 0; i < 4; i++)
                k.BoxMinMax(at + new Vector3(-0.38f, 0.1f + i * 0.11f, -0.35f), at + new Vector3(-0.15f, 0.13f + i * 0.11f, -0.34f), (int)Mat.Void);
            // Bracket and drip pipe.
            k.Beam(at + new Vector3(-0.35f, 0f, -0.3f), at + new Vector3(-0.35f, -0.35f, 0f), 0.04f, (int)Mat.Rust);
            k.Beam(at + new Vector3(0.35f, 0f, -0.3f), at + new Vector3(0.35f, -0.35f, 0f), 0.04f, (int)Mat.Rust);
            k.Tint = keep;
        }

        private static void DrainPipe(MeshKit k, Vector3 at, float height)
        {
            Color keep = k.Tint;
            k.Tint = Color.white;
            k.Cylinder(at, at + Vector3.up * (height - 0.3f), 0.065f, 8, (int)Mat.Rust, false);
            for (float y = 1.5f; y < height - 0.3f; y += 2.4f)
                k.BoxMinMax(at + new Vector3(-0.09f, y, -0.02f), at + new Vector3(0.09f, y + 0.06f, 0.14f), (int)Mat.Rust);
            // Hopper at the top and a kick-out at the bottom.
            k.Cylinder(at + Vector3.up * (height - 0.55f), at + Vector3.up * (height - 0.25f), 0.07f, 0.16f, 8, (int)Mat.Rust, false, true);
            k.Beam(at + Vector3.up * 0.25f, at + new Vector3(0f, 0.05f, -0.18f), 0.11f, (int)Mat.Rust);
            k.Tint = keep;
        }

        private static void CorniceAndParapet(MeshKit k, BuildingSpec s, Mat wall, Mat trim)
        {
            float W = s.Width, H = s.Height;
            if (s.Style == BuildingStyle.Brick || s.Style == BuildingStyle.Plaster)
            {
                k.BoxMinMax(new Vector3(-0.1f, H - 0.4f, -0.28f), new Vector3(W + 0.1f, H - 0.2f, 0f), (int)trim, MeshKit.Faces.All);
                k.BoxMinMax(new Vector3(-0.05f, H - 0.6f, -0.16f), new Vector3(W + 0.05f, H - 0.4f, 0f), (int)trim, MeshKit.Faces.All);
                for (float x = 0.4f; x < W; x += 0.55f)
                    k.BoxMinMax(new Vector3(x, H - 0.75f, -0.12f), new Vector3(x + 0.18f, H - 0.6f, 0f), (int)trim);
            }
            // The hero's walkable roofs have none: a rim with no collider hid him and he climbed through it.
            if (s.Parapet) Parapet(k, s, trim);
        }

        private static void Parapet(MeshKit k, BuildingSpec s, Mat trim)
        {
            float W = s.Width, H = s.Height, D = s.Depth;
            float ph = s.Style == BuildingStyle.Industrial ? 0.5f : 0.9f;
            Mat mat = s.Style == BuildingStyle.Brick ? Mat.Brick : s.Style == BuildingStyle.Plaster ? Mat.Plaster : Mat.Concrete;
            k.BoxMinMax(new Vector3(0f, H, 0f), new Vector3(W, H + ph, 0.25f), (int)mat, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(0f, H, 0.25f), new Vector3(0.25f, H + ph, D), (int)mat, MeshKit.Faces.NoBottom);
            k.BoxMinMax(new Vector3(W - 0.25f, H, 0.25f), new Vector3(W, H + ph, D), (int)mat, MeshKit.Faces.NoBottom);
            k.BoxMinMax(new Vector3(-0.04f, H + ph, -0.04f), new Vector3(W + 0.04f, H + ph + 0.06f, 0.29f), (int)Mat.Metal, MeshKit.Faces.All);
        }

        private static void SideWall(MeshKit k, BuildingSpec s, System.Random rng, float x, Vector3 outward, Mat wall)
        {
            float H = s.Height, D = s.Depth;
            k.Quad(new Vector3(x, 0f, 0f), new Vector3(x, H, 0f), new Vector3(x, H, D), new Vector3(x, 0f, D), outward, (int)wall);
            if (!s.SideWindows) return;
            // A narrow column of stairwell windows near the front.
            float z = Mathf.Min(2.2f, D * 0.3f);
            for (int f = 0; f < s.Floors; f++)
            {
                float y = s.GroundHeight + f * s.FloorHeight + 1.2f;
                Vector3 c = new Vector3(x + outward.x * 0.01f, y, z);
                bool lit = rng.NextDouble() < s.Lit * 0.5f;
                k.Tint = lit ? new Color(0.9f, 0.85f, 0.7f) * 0.5f : Color.white;
                k.Quad(c + new Vector3(0f, -0.6f, -0.4f), c + new Vector3(0f, 0.6f, -0.4f), c + new Vector3(0f, 0.6f, 0.4f),
                    c + new Vector3(0f, -0.6f, 0.4f), outward, lit ? (int)Mat.WindowLit : (int)Mat.GlassDark);
                k.Tint = s.Tint;
            }
        }

        // ------------------------------------------------------------------ fire escape

        private static void FireEscape(MeshKit k, BuildingSpec s, float x0, System.Random rng)
        {
            float w = s.Bay * 1.7f, d = 1.25f;
            Color keep = k.Tint;
            k.Tint = Color.white;
            for (int f = 0; f < s.Floors; f++)
            {
                float y = s.GroundHeight + f * s.FloorHeight;
                // Grated platform: frame plus slats.
                k.BoxMinMax(new Vector3(x0, y - 0.06f, -d), new Vector3(x0 + w, y, 0f), (int)Mat.Rust, MeshKit.Faces.All);
                for (float x = x0; x <= x0 + w; x += w / 8f)
                    k.Beam(new Vector3(x, y + 0.9f, -d), new Vector3(x, y, -d), 0.035f, (int)Mat.Rust);
                k.Beam(new Vector3(x0, y + 0.95f, -d), new Vector3(x0 + w, y + 0.95f, -d), 0.045f, (int)Mat.Rust);
                k.Beam(new Vector3(x0, y + 0.95f, -d), new Vector3(x0, y + 0.95f, 0f), 0.045f, (int)Mat.Rust);
                k.Beam(new Vector3(x0 + w, y + 0.95f, -d), new Vector3(x0 + w, y + 0.95f, 0f), 0.045f, (int)Mat.Rust);
                // Brackets under it.
                k.Beam(new Vector3(x0 + 0.1f, y - 0.06f, -d + 0.05f), new Vector3(x0 + 0.1f, y - 0.9f, 0f), 0.05f, (int)Mat.Rust);
                k.Beam(new Vector3(x0 + w - 0.1f, y - 0.06f, -d + 0.05f), new Vector3(x0 + w - 0.1f, y - 0.9f, 0f), 0.05f, (int)Mat.Rust);
                if (f + 1 < s.Floors)
                {
                    // Stair flight up to the next platform, alternating direction.
                    bool rightUp = f % 2 == 0;
                    float sx = rightUp ? x0 + 0.25f : x0 + w - 0.25f;
                    float ex = rightUp ? x0 + w - 0.55f : x0 + 0.55f;
                    float ny = y + s.FloorHeight;
                    k.Beam(new Vector3(sx, y, -d + 0.12f), new Vector3(ex, ny, -d + 0.12f), 0.05f, (int)Mat.Rust, 0.16f);
                    k.Beam(new Vector3(sx, y, -0.5f), new Vector3(ex, ny, -0.5f), 0.05f, (int)Mat.Rust, 0.16f);
                    int steps = 11;
                    for (int i = 1; i < steps; i++)
                    {
                        float t = i / (float)steps;
                        Vector3 p = new Vector3(Mathf.Lerp(sx, ex, t), Mathf.Lerp(y, ny, t), -d * 0.5f - 0.1f);
                        k.BoxMinMax(p + new Vector3(-0.1f, -0.02f, -0.35f), p + new Vector3(0.1f, 0.02f, 0.35f), (int)Mat.Rust);
                    }
                    k.Beam(new Vector3(sx, y + 0.9f, -d + 0.08f), new Vector3(ex, ny + 0.9f, -d + 0.08f), 0.035f, (int)Mat.Rust);
                }
            }
            // The drop ladder from the first platform, pulled up out of reach.
            float ly = s.GroundHeight - 0.2f;
            float lx = x0 + w * 0.5f;
            k.Beam(new Vector3(lx - 0.22f, ly - 2.0f, -d + 0.05f), new Vector3(lx - 0.22f, ly + 0.9f, -d + 0.05f), 0.04f, (int)Mat.Rust);
            k.Beam(new Vector3(lx + 0.22f, ly - 2.0f, -d + 0.05f), new Vector3(lx + 0.22f, ly + 0.9f, -d + 0.05f), 0.04f, (int)Mat.Rust);
            for (float y = ly - 1.9f; y < ly + 0.9f; y += 0.3f)
                k.Beam(new Vector3(lx - 0.22f, y, -d + 0.05f), new Vector3(lx + 0.22f, y, -d + 0.05f), 0.025f, (int)Mat.Rust);
            k.Tint = keep;
        }

        // ------------------------------------------------------------------ roof

        private static void RoofClutter(MeshKit k, BuildingSpec s, System.Random rng, BuildingExtras extras)
        {
            float W = s.Width, D = s.Depth, H = s.Height;
            k.GroundY = H;
            k.GrimeHeight = 1.5f;
            Color keep = k.Tint;
            // Stair head with a door.
            float sx = W * (0.2f + 0.5f * (float)rng.NextDouble());
            float sz = D * 0.45f;
            k.Tint = s.Tint * 0.9f; k.Tint.a = 1f;
            k.BoxMinMax(new Vector3(sx, H, sz), new Vector3(sx + 2.6f, H + 2.8f, sz + 3f), (int)Mat.Concrete);
            k.BoxMinMax(new Vector3(sx - 0.1f, H + 2.8f, sz - 0.1f), new Vector3(sx + 2.7f, H + 2.95f, sz + 3.1f), (int)Mat.ConcreteDark, MeshKit.Faces.All);
            k.BoxMinMax(new Vector3(sx + 0.8f, H, sz - 0.02f), new Vector3(sx + 1.75f, H + 2.1f, sz), (int)Mat.Metal, MeshKit.Faces.Front);
            extras.RoofTops.Add(new Vector3(sx + 1.3f, H + 2.95f, sz + 1.5f));
            k.Tint = Color.white;
            // Water tank on legs.
            if (rng.NextDouble() < 0.7)
            {
                float tx = sx > W * 0.5f ? W * 0.18f + 1.2f : W * 0.78f - 1.2f;
                float tz = D * 0.55f;
                float legs = 1.6f, r = 1.15f, h = 2.3f;
                foreach (Vector2 o in new[] { new Vector2(-0.8f, -0.8f), new Vector2(0.8f, -0.8f), new Vector2(-0.8f, 0.8f), new Vector2(0.8f, 0.8f) })
                    k.Beam(new Vector3(tx + o.x, H, tz + o.y), new Vector3(tx + o.x * 0.8f, H + legs, tz + o.y * 0.8f), 0.08f, (int)Mat.Rust);
                k.Cylinder(new Vector3(tx, H + legs, tz), new Vector3(tx, H + legs + h, tz), r, 14, (int)Mat.Rust);
                k.Cylinder(new Vector3(tx, H + legs + h, tz), new Vector3(tx, H + legs + h + 0.6f, tz), r * 1.02f, 0.05f, 14, (int)Mat.Rust, false, false);
                for (float y = 0.4f; y < h; y += 0.6f)
                    k.Cylinder(new Vector3(tx, H + legs + y, tz), new Vector3(tx, H + legs + y + 0.05f, tz), r + 0.025f, 14, (int)Mat.Metal, false);
                extras.RoofTops.Add(new Vector3(tx, H + legs + h + 0.6f, tz));
            }
            // Antennas and dishes.
            int antennas = 1 + rng.Next(3);
            for (int i = 0; i < antennas; i++)
            {
                float ax = W * (0.1f + 0.8f * (float)rng.NextDouble()), az = 0.6f + (float)rng.NextDouble() * 2f;
                float ah = 2.5f + 3.5f * (float)rng.NextDouble();
                k.Cylinder(new Vector3(ax, H, az), new Vector3(ax, H + ah, az), 0.03f, 6, (int)Mat.Metal, false);
                for (int j = 0; j < 3; j++)
                {
                    float y = H + ah * (0.6f + 0.13f * j);
                    float l = 0.9f - j * 0.2f;
                    k.Beam(new Vector3(ax - l * 0.5f, y, az), new Vector3(ax + l * 0.5f, y, az), 0.02f, (int)Mat.Metal);
                }
                // Guy wires.
                k.Beam(new Vector3(ax, H + ah * 0.7f, az), new Vector3(ax - 1.4f, H, az + 1f), 0.008f, (int)Mat.Metal);
                k.Beam(new Vector3(ax, H + ah * 0.7f, az), new Vector3(ax + 1.4f, H, az + 1f), 0.008f, (int)Mat.Metal);
                extras.RoofTops.Add(new Vector3(ax, H + ah, az));
            }
            int dishes = rng.Next(3);
            for (int i = 0; i < dishes; i++)
            {
                float dx = W * (0.1f + 0.8f * (float)rng.NextDouble());
                Vector3 c = new Vector3(dx, H + 1.2f, 0.45f);
                k.Beam(c + Vector3.down * 1.2f, c, 0.05f, (int)Mat.Metal);
                Quaternion face = Quaternion.Euler(-25f, -20f + 40f * (float)rng.NextDouble(), 0f);
                Vector3 n = face * Vector3.back;
                k.Tint = new Color(0.8f, 0.8f, 0.78f);
                k.Cylinder(c, c + n * 0.18f, 0.08f, 0.45f, 12, (int)Mat.Plaster, false, false);
                k.Disc(c + n * 0.18f, n, Vector3.Cross(n, Vector3.up).normalized, 0.45f, 12, (int)Mat.Plaster);
                k.Beam(c + n * 0.18f, c + n * 0.6f, 0.02f, (int)Mat.Metal);
                k.Tint = Color.white;
            }
            // Vent boxes and pipes.
            int vents = 2 + rng.Next(3);
            for (int i = 0; i < vents; i++)
            {
                float vx = W * (0.08f + 0.84f * (float)rng.NextDouble()), vz = D * (0.25f + 0.6f * (float)rng.NextDouble());
                if (rng.NextDouble() < 0.5)
                    k.BoxMinMax(new Vector3(vx, H, vz), new Vector3(vx + 1.1f, H + 0.9f, vz + 1.1f), (int)Mat.Metal);
                else
                {
                    k.Cylinder(new Vector3(vx, H, vz), new Vector3(vx, H + 1.4f, vz), 0.18f, 10, (int)Mat.Rust, false);
                    k.Cylinder(new Vector3(vx, H + 1.4f, vz), new Vector3(vx, H + 1.55f, vz), 0.3f, 0.05f, 10, (int)Mat.Rust, true, false);
                }
            }
            k.Tint = keep;
            k.GroundY = 0f;
            k.GrimeHeight = 3.2f;
        }
    }
}
