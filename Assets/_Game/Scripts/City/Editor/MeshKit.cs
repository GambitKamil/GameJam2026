using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace City.Building
{
    // A small mesh builder for the city's generated models: boxes, extruded side profiles (car bodies,
    // Jersey barriers, roofs), cylinders and frusta, each face planar-UV'd in metres so the detail maps
    // tile at the same scale everywhere. Every vertex carries a tint (rgb) and a cleanliness factor (a)
    // that "Game/City Surface" turns into tonal grime from the ground up.
    public sealed class MeshKit
    {
        private readonly List<Vector3> positions = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int>[] triangles;
        private readonly Stack<Matrix4x4> stack = new Stack<Matrix4x4>();
        private Matrix4x4 matrix = Matrix4x4.identity;

        // Tint for the next parts (multiplies the material colour).
        public Color Tint = Color.white;
        // 1 = clean; lower values darken towards the grime colour on top of the height gradient.
        public float Clean = 1f;
        // Metres of soiling from the ground: the bottom of a wall is dirtier than its top.
        public float GrimeHeight = 2.2f;
        // World height of "the ground" for the grime gradient (roofs set it to the roof level).
        public float GroundY;
        // UV tiles per metre.
        public float UvScale = 0.35f;
        // Extra per-axis UV scale and offset (window-grid towers need floors taller than columns are wide).
        public Vector2 UvAspect = Vector2.one;
        public Vector2 UvOffset = Vector2.zero;

        public int SubmeshCount => triangles.Length;
        public int VertexCount => positions.Count;

        public MeshKit(int submeshes)
        {
            triangles = new List<int>[Mathf.Max(1, submeshes)];
            for (int i = 0; i < triangles.Length; i++)
                triangles[i] = new List<int>();
        }

        // ------------------------------------------------------------------ transform stack

        public void Push(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            stack.Push(matrix);
            matrix = matrix * Matrix4x4.TRS(position, rotation, scale);
        }

        public void Push(Vector3 position, Quaternion rotation) => Push(position, rotation, Vector3.one);
        public void Push(Vector3 position) => Push(position, Quaternion.identity, Vector3.one);

        public void Pop() => matrix = stack.Count > 0 ? stack.Pop() : Matrix4x4.identity;

        private Vector3 P(Vector3 local) => matrix.MultiplyPoint3x4(local);
        private Vector3 N(Vector3 local) => matrix.MultiplyVector(local).normalized;

        private Color VertexColor(Vector3 world)
        {
            float height = Mathf.Clamp01((world.y - GroundY) / Mathf.Max(0.05f, GrimeHeight));
            float clean = Mathf.Lerp(0.25f, 1f, Mathf.SmoothStep(0f, 1f, height)) * Clean;
            // A little low-frequency variation so long walls do not read as one flat value.
            float n = Mathf.PerlinNoise(world.x * 0.13f + 17.3f, world.y * 0.21f + world.z * 0.11f);
            clean *= Mathf.Lerp(0.82f, 1.05f, n);
            Color c = Tint;
            c.a = Mathf.Clamp01(clean);
            return c;
        }

        // ------------------------------------------------------------------ primitives

        // a, b, c, d go round the quad; the winding is fixed so the face looks along `outward`.
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, int submesh)
        {
            Vector3 wa = P(a), wb = P(b), wc = P(c), wd = P(d);
            Vector3 n = N(outward);
            Vector3 face = Vector3.Cross(wb - wa, wc - wa);
            if (Vector3.Dot(face, n) < 0f)
            {
                (wb, wd) = (wd, wb);
            }
            Vector3 right = Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.Cross(Vector3.up, n).normalized;
            Vector3 up = Vector3.Cross(n, right).normalized;
            int i0 = positions.Count;
            foreach (Vector3 w in new[] { wa, wb, wc, wd })
            {
                positions.Add(w);
                normals.Add(n);
                uvs.Add(Vector2.Scale(new Vector2(Vector3.Dot(w, right), Vector3.Dot(w, up)) * UvScale, UvAspect) + UvOffset);
                colors.Add(VertexColor(w));
            }
            List<int> t = triangles[Mathf.Clamp(submesh, 0, triangles.Length - 1)];
            t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2);
            t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 3);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, int submesh)
        {
            Vector3 wa = P(a), wb = P(b), wc = P(c);
            Vector3 n = N(outward);
            if (Vector3.Dot(Vector3.Cross(wb - wa, wc - wa), n) < 0f)
                (wb, wc) = (wc, wb);
            Vector3 right = Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.Cross(Vector3.up, n).normalized;
            Vector3 up = Vector3.Cross(n, right).normalized;
            int i0 = positions.Count;
            foreach (Vector3 w in new[] { wa, wb, wc })
            {
                positions.Add(w);
                normals.Add(n);
                uvs.Add(Vector2.Scale(new Vector2(Vector3.Dot(w, right), Vector3.Dot(w, up)) * UvScale, UvAspect) + UvOffset);
                colors.Add(VertexColor(w));
            }
            List<int> t = triangles[Mathf.Clamp(submesh, 0, triangles.Length - 1)];
            t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2);
        }

        [Flags]
        public enum Faces { None = 0, Front = 1, Back = 2, Left = 4, Right = 8, Top = 16, Bottom = 32, All = 63, NoBottom = 31 }

        // Axis-aligned box in the current frame. Front is -Z (towards the camera).
        public void Box(Vector3 center, Vector3 size, int submesh, Faces faces = Faces.NoBottom)
        {
            Vector3 h = size * 0.5f;
            Vector3 c = center;
            Vector3 p000 = c + new Vector3(-h.x, -h.y, -h.z), p100 = c + new Vector3(h.x, -h.y, -h.z);
            Vector3 p010 = c + new Vector3(-h.x, h.y, -h.z), p110 = c + new Vector3(h.x, h.y, -h.z);
            Vector3 p001 = c + new Vector3(-h.x, -h.y, h.z), p101 = c + new Vector3(h.x, -h.y, h.z);
            Vector3 p011 = c + new Vector3(-h.x, h.y, h.z), p111 = c + new Vector3(h.x, h.y, h.z);
            if ((faces & Faces.Front) != 0) Quad(p000, p010, p110, p100, Vector3.back, submesh);
            if ((faces & Faces.Back) != 0) Quad(p101, p111, p011, p001, Vector3.forward, submesh);
            if ((faces & Faces.Left) != 0) Quad(p001, p011, p010, p000, Vector3.left, submesh);
            if ((faces & Faces.Right) != 0) Quad(p100, p110, p111, p101, Vector3.right, submesh);
            if ((faces & Faces.Top) != 0) Quad(p010, p011, p111, p110, Vector3.up, submesh);
            if ((faces & Faces.Bottom) != 0) Quad(p000, p100, p101, p001, Vector3.down, submesh);
        }

        // Box from min corner to max corner.
        public void BoxMinMax(Vector3 min, Vector3 max, int submesh, Faces faces = Faces.NoBottom) =>
            Box((min + max) * 0.5f, max - min, submesh, faces);

        // A box rotated in the current frame.
        public void Box(Vector3 center, Vector3 size, Quaternion rotation, int submesh, Faces faces = Faces.NoBottom)
        {
            Push(center, rotation);
            Box(Vector3.zero, size, submesh, faces);
            Pop();
        }

        // A beam between two points with a square section.
        public void Beam(Vector3 from, Vector3 to, float thickness, int submesh, float depth = -1f)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 1e-4f) return;
            Quaternion r = Quaternion.LookRotation(d / length, Mathf.Abs(d.normalized.y) > 0.95f ? Vector3.forward : Vector3.up);
            Push((from + to) * 0.5f, r);
            Box(Vector3.zero, new Vector3(thickness, depth > 0f ? depth : thickness, length), submesh, Faces.All);
            Pop();
        }

        // Side profile (x right, y up) extruded along Z from z0 to z1, with both caps.
        public void Prism(IList<Vector2> profile, float z0, float z1, int sideSubmesh, int capSubmesh, bool caps = true)
        {
            int count = profile.Count;
            if (count < 3) return;
            float area = 0f;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = profile[i], b = profile[(i + 1) % count];
                area += a.x * b.y - b.x * a.y;
            }
            float orient = area >= 0f ? 1f : -1f;   // counter-clockwise = +1
            for (int i = 0; i < count; i++)
            {
                Vector2 a = profile[i], b = profile[(i + 1) % count];
                Vector2 e = b - a;
                if (e.sqrMagnitude < 1e-8f) continue;
                Vector3 outward = new Vector3(e.y, -e.x, 0f) * orient;
                Quad(new Vector3(a.x, a.y, z0), new Vector3(b.x, b.y, z0), new Vector3(b.x, b.y, z1),
                    new Vector3(a.x, a.y, z1), outward, sideSubmesh);
            }
            if (!caps) return;
            List<int> tris = Triangulate(profile);
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector2 a = profile[tris[i]], b = profile[tris[i + 1]], c = profile[tris[i + 2]];
                Triangle(new Vector3(a.x, a.y, z0), new Vector3(b.x, b.y, z0), new Vector3(c.x, c.y, z0), Vector3.back, capSubmesh);
                Triangle(new Vector3(a.x, a.y, z1), new Vector3(b.x, b.y, z1), new Vector3(c.x, c.y, z1), Vector3.forward, capSubmesh);
            }
        }

        // A smooth-sided frustum from a to b (radii ra, rb), with flat caps.
        public void Cylinder(Vector3 a, Vector3 b, float ra, float rb, int segments, int submesh, bool capA = true, bool capB = true,
            int capSubmesh = -1)
        {
            Vector3 axis = b - a;
            float length = axis.magnitude;
            if (length < 1e-5f) return;
            Vector3 dir = axis / length;
            Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 side2 = Vector3.Cross(dir, side);
            segments = Mathf.Max(3, segments);
            int i0 = positions.Count;
            float slope = (ra - rb) / length;
            for (int s = 0; s <= segments; s++)
            {
                float t = s / (float)segments * Mathf.PI * 2f;
                Vector3 radial = side * Mathf.Cos(t) + side2 * Mathf.Sin(t);
                Vector3 n = (radial + dir * slope).normalized;
                foreach ((Vector3 p, float r) in new[] { (a, ra), (b, rb) })
                {
                    Vector3 w = P(p + radial * r);
                    positions.Add(w);
                    normals.Add(N(n));
                    uvs.Add(new Vector2(s / (float)segments * Mathf.Max(ra, rb) * 6.28f, p == a ? 0f : length) * UvScale);
                    colors.Add(VertexColor(w));
                }
            }
            List<int> tri = triangles[Mathf.Clamp(submesh, 0, triangles.Length - 1)];
            for (int s = 0; s < segments; s++)
            {
                int k = i0 + s * 2;
                // Winding checked against the outward normal of the first quad.
                tri.Add(k); tri.Add(k + 2); tri.Add(k + 1);
                tri.Add(k + 1); tri.Add(k + 2); tri.Add(k + 3);
            }
            FixWinding(tri, tri.Count - segments * 6, i0);
            int cap = capSubmesh >= 0 ? capSubmesh : submesh;
            if (capA && ra > 0f) Disc(a, -dir, side, ra, segments, cap);
            if (capB && rb > 0f) Disc(b, dir, side, rb, segments, cap);
        }

        public void Cylinder(Vector3 a, Vector3 b, float r, int segments, int submesh, bool caps = true) =>
            Cylinder(a, b, r, r, segments, submesh, caps, caps);

        public void Disc(Vector3 center, Vector3 normal, Vector3 side, float radius, int segments, int submesh)
        {
            Vector3 side2 = Vector3.Cross(normal, side).normalized;
            for (int s = 0; s < segments; s++)
            {
                float t0 = s / (float)segments * Mathf.PI * 2f, t1 = (s + 1) / (float)segments * Mathf.PI * 2f;
                Triangle(center, center + (side * Mathf.Cos(t0) + side2 * Mathf.Sin(t0)) * radius,
                    center + (side * Mathf.Cos(t1) + side2 * Mathf.Sin(t1)) * radius, normal, submesh);
            }
        }

        // An annulus (tyre sidewall, rim lip).
        public void Ring(Vector3 center, Vector3 normal, float inner, float outer, int segments, int submesh)
        {
            Vector3 side = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 side2 = Vector3.Cross(normal, side).normalized;
            for (int s = 0; s < segments; s++)
            {
                float t0 = s / (float)segments * Mathf.PI * 2f, t1 = (s + 1) / (float)segments * Mathf.PI * 2f;
                Vector3 d0 = side * Mathf.Cos(t0) + side2 * Mathf.Sin(t0), d1 = side * Mathf.Cos(t1) + side2 * Mathf.Sin(t1);
                Quad(center + d0 * inner, center + d0 * outer, center + d1 * outer, center + d1 * inner, normal, submesh);
            }
        }

        private void FixWinding(List<int> tri, int start, int firstVertex)
        {
            if (start < 0 || start + 2 >= tri.Count) return;
            Vector3 a = positions[tri[start]], b = positions[tri[start + 1]], c = positions[tri[start + 2]];
            Vector3 n = normals[tri[start]] + normals[tri[start + 1]] + normals[tri[start + 2]];
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) >= 0f) return;
            for (int i = start; i + 2 < tri.Count; i += 3)
                (tri[i + 1], tri[i + 2]) = (tri[i + 2], tri[i + 1]);
        }

        // Ear clipping for simple polygons (car and barrier profiles).
        public static List<int> Triangulate(IList<Vector2> poly)
        {
            var result = new List<int>();
            int n = poly.Count;
            if (n < 3) return result;
            var idx = new List<int>();
            float area = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % n];
                area += a.x * b.y - b.x * a.y;
            }
            for (int i = 0; i < n; i++) idx.Add(area > 0f ? i : n - 1 - i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < 5000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int i0 = idx[(i + idx.Count - 1) % idx.Count], i1 = idx[i], i2 = idx[(i + 1) % idx.Count];
                    Vector2 a = poly[i0], b = poly[i1], c = poly[i2];
                    if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) <= 1e-7f) continue;   // reflex
                    bool inside = false;
                    foreach (int j in idx)
                    {
                        if (j == i0 || j == i1 || j == i2) continue;
                        if (PointInTriangle(poly[j], a, b, c)) { inside = true; break; }
                    }
                    if (inside) continue;
                    result.Add(i0); result.Add(i1); result.Add(i2);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3) { result.Add(idx[0]); result.Add(idx[1]); result.Add(idx[2]); }
            return result;
        }

        private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        // ------------------------------------------------------------------ output

        public bool IsEmpty
        {
            get
            {
                foreach (List<int> t in triangles) if (t.Count > 0) return false;
                return true;
            }
        }

        public bool HasSubmesh(int i) => i >= 0 && i < triangles.Length && triangles[i].Count > 0;

        // Builds the mesh; empty submeshes are dropped and `used` maps the output slots back to the inputs.
        public Mesh ToMesh(string name, out int[] used)
        {
            var mesh = new Mesh { name = name };
            if (positions.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            var slots = new List<int>();
            for (int i = 0; i < triangles.Length; i++)
                if (triangles[i].Count > 0) slots.Add(i);
            mesh.subMeshCount = Mathf.Max(1, slots.Count);
            for (int s = 0; s < slots.Count; s++)
                mesh.SetTriangles(triangles[slots[s]], s, true);
            mesh.RecalculateBounds();
            used = slots.ToArray();
            return mesh;
        }
    }
}
